using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Mulip.Application.Security;
using Tmds.DBus.Protocol;

namespace Mulip.Platform;

/// <summary>
/// Sırları masaüstünün parola deposunda (Secret Service: GNOME Keyring, KWallet) saklar. Depo yoksa veya kilitliyse
/// kullanılamaz sayılır: kullanıcıya fazladan parola penceresi açılmaz, hesap parolası her açılışta sorulur.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxSecureKeyStore : ISecureKeyStore, IDisposable
{
    private const string Service = "org.freedesktop.secrets";
    private const string Root = "/org/freedesktop/secrets";
    private const string ServiceType = "org.freedesktop.Secret.Service";
    private const string CollectionType = "org.freedesktop.Secret.Collection";
    private const string ItemType = "org.freedesktop.Secret.Item";
    private const string NoObject = "/";

    private readonly Lazy<DBusConnection?> _connection = new(() => DBus.TryConnect(DBusAddress.Session));
    private readonly string _scope;

    /// <param name="folder">Farklı veri klasörü kullanan Mulip'lerin sırları karışmaz.</param>
    public LinuxSecureKeyStore(string folder) =>
        _scope = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(folder))), 0, 8);

    public bool IsAvailable => _connection.Value is { } connection && DBus.TryWait(() => FindCollectionAsync(connection)) is not null;

    public void Save(string name, ReadOnlySpan<byte> secret)
    {
        var value = secret.ToArray();
        try
        {
            if (_connection.Value is not { } connection || !DBus.TryWait(() => SaveAsync(connection, name, value)))
            {
                throw new IOException("Sır güvenli depoya yazılamadı.");
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(value);
        }
    }

    public byte[]? Load(string name) =>
        _connection.Value is { } connection ? DBus.TryWait(() => LoadAsync(connection, name)) : null;

    /// <summary>Silindiği yeniden aranarak doğrulanır; tek kullanımlık belirteç kalırsa kullanılmamalıdır.</summary>
    public bool Delete(string name) =>
        _connection.Value is not { } connection || DBus.TryWait(() => DeleteAsync(connection, name));

    public void Dispose()
    {
        if (_connection.IsValueCreated)
        {
            _connection.Value?.Dispose();
        }
    }

    /// <returns>Kilidi açık varsayılan depo; yoksa <c>null</c>.</returns>
    private static async Task<string?> FindCollectionAsync(DBusConnection connection)
    {
        var path = await connection.CallMethodAsync(
            DBus.Call(connection, Service, Root, ServiceType, "ReadAlias", "s", (ref MessageWriter writer) => writer.WriteString("default")),
            (message, _) => message.GetBodyReader().ReadObjectPathAsString(), null).ConfigureAwait(false);
        if (path == NoObject)
        {
            return null;
        }

        var isLocked = await connection.CallMethodAsync(
            DBus.Call(connection, Service, path, "org.freedesktop.DBus.Properties", "Get", "ss", (ref MessageWriter writer) =>
            {
                writer.WriteString(CollectionType);
                writer.WriteString("Locked");
            }),
            (message, _) => message.GetBodyReader().ReadVariantValue().GetBool(), null).ConfigureAwait(false);
        return isLocked ? null : path;
    }

    private async Task<bool> SaveAsync(DBusConnection connection, string name, byte[] secret)
    {
        if (await FindCollectionAsync(connection).ConfigureAwait(false) is not { } collection)
        {
            return false;
        }

        var session = await OpenSessionAsync(connection).ConfigureAwait(false);
        var (item, prompt) = await connection.CallMethodAsync(
            DBus.Call(connection, Service, collection, CollectionType, "CreateItem", "a{sv}(oayays)b", (ref MessageWriter writer) =>
            {
                writer.WriteDictionary(new Dictionary<string, VariantValue>
                {
                    [$"{ItemType}.Label"] = VariantValue.String($"Mulip: {name}"),
                    [$"{ItemType}.Attributes"] = new Dict<string, string>(AttributesOf(name)).AsVariantValue(),
                });
                writer.WriteStructureStart();
                writer.WriteObjectPath(session);
                writer.WriteArray(Array.Empty<byte>());
                writer.WriteArray(secret);
                writer.WriteString("application/octet-stream");
                writer.WriteBool(true);
            }),
            (message, _) =>
            {
                var reader = message.GetBodyReader();
                return (reader.ReadObjectPathAsString(), reader.ReadObjectPathAsString());
            },
            null).ConfigureAwait(false);
        return item != NoObject && prompt == NoObject;
    }

    private async Task<byte[]?> LoadAsync(DBusConnection connection, string name)
    {
        var (unlocked, _) = await SearchAsync(connection, name).ConfigureAwait(false);
        if (unlocked.Length == 0)
        {
            return null;
        }

        var session = await OpenSessionAsync(connection).ConfigureAwait(false);
        return await connection.CallMethodAsync(
            DBus.Call(connection, Service, unlocked[0].ToString(), ItemType, "GetSecret", "o", (ref MessageWriter writer) => writer.WriteObjectPath(session)),
            (message, _) =>
            {
                var reader = message.GetBodyReader();
                reader.AlignStruct();
                _ = reader.ReadObjectPathAsString();
                _ = reader.ReadArrayOfByte();
                return reader.ReadArrayOfByte();
            },
            null).ConfigureAwait(false);
    }

    private async Task<bool> DeleteAsync(DBusConnection connection, string name)
    {
        var (unlocked, _) = await SearchAsync(connection, name).ConfigureAwait(false);
        foreach (var item in unlocked)
        {
            await connection.CallMethodAsync(DBus.Call(connection, Service, item.ToString(), ItemType, "Delete")).ConfigureAwait(false);
        }

        var left = await SearchAsync(connection, name).ConfigureAwait(false);
        return left.Unlocked.Length == 0 && left.Locked.Length == 0;
    }

    private Task<(ObjectPath[] Unlocked, ObjectPath[] Locked)> SearchAsync(DBusConnection connection, string name) => connection.CallMethodAsync(
        DBus.Call(connection, Service, Root, ServiceType, "SearchItems", "a{ss}", (ref MessageWriter writer) =>
        {
            var attributes = writer.WriteDictionaryStart();
            foreach (var (key, value) in AttributesOf(name))
            {
                writer.WriteDictionaryEntryStart();
                writer.WriteString(key);
                writer.WriteString(value);
            }

            writer.WriteDictionaryEnd(attributes);
        }),
        (message, _) =>
        {
            var reader = message.GetBodyReader();
            return (reader.ReadArrayOfObjectPath(), reader.ReadArrayOfObjectPath());
        },
        null);

    /// <summary>
    /// "plain": sır, kullanıcının kendi oturum veri yolundan geçer. Bu yola erişebilen bir program aynı sırrı depodan
    /// zaten isteyebilir; aktarımı ayrıca şifrelemek koruma eklemez.
    /// </summary>
    private static Task<string> OpenSessionAsync(DBusConnection connection) => connection.CallMethodAsync(
        DBus.Call(connection, Service, Root, ServiceType, "OpenSession", "sv", (ref MessageWriter writer) =>
        {
            writer.WriteString("plain");
            writer.WriteVariantString("");
        }),
        (message, _) =>
        {
            var reader = message.GetBodyReader();
            _ = reader.ReadVariantValue();
            return reader.ReadObjectPathAsString();
        },
        null);

    private Dictionary<string, string> AttributesOf(string name) =>
        new() { ["application"] = "mulip", ["data"] = _scope, ["name"] = name };
}
