using Tmds.DBus.Protocol;

namespace Mulip.Platform;

/// <summary>Linux masaüstünün servisleriyle (D-Bus) konuşmanın ortak bölümü.</summary>
internal static class DBus
{
    /// <summary>Yanıt vermeyen bir servis Mulip'i bu süreden uzun bekletemez.</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    public delegate void WriteArguments(ref MessageWriter writer);

    /// <returns>Bağlantı; D-Bus yoksa <c>null</c>.</returns>
    public static DBusConnection? TryConnect(string? address)
    {
        if (string.IsNullOrEmpty(address))
        {
            return null;
        }

        var connection = new DBusConnection(address);
        if (TryWait(async () =>
        {
            await connection.ConnectAsync().ConfigureAwait(false);
            return true;
        }))
        {
            return connection;
        }

        connection.Dispose();
        return null;
    }

    /// <summary>Arka planda çalıştırıp bekler; arayüz iş parçacığından çağrılınca kilitlenmez.</summary>
    /// <returns>Servis yoksa, hata verirse veya yanıt vermezse varsayılan değer.</returns>
    public static T? TryWait<T>(Func<Task<T>> work)
    {
        try
        {
            return Task.Run(work).WaitAsync(Limit).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            return default;
        }
    }

    public static bool IsExpected(Exception exception) =>
        exception is DBusExceptionBase or TimeoutException or IOException or InvalidOperationException or UnauthorizedAccessException
            or System.Net.Sockets.SocketException;

    public static MessageBuffer Call(
        DBusConnection connection, string service, string path, string type, string member, string? signature = null, WriteArguments? write = null)
    {
        var writer = connection.GetMessageWriter();
        try
        {
            writer.WriteMethodCallHeader(service, path, type, member, signature, MessageFlags.None);
            write?.Invoke(ref writer);
            return writer.CreateMessage();
        }
        finally
        {
            writer.Dispose();
        }
    }
}
