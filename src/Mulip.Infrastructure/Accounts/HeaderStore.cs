using Mulip.Application.Accounts;
using Mulip.Application.Integrity;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Başlık dosyasını ve kopyasını yönetir. Başlık kaybolursa hesap açılamayacağı için iki yerde tutulur.</summary>
internal sealed class HeaderStore(string folder)
{
    private readonly string _path = Path.Combine(folder, AccountVault.HeaderFile);
    private readonly string _mirrorPath = Path.Combine(folder, AccountVault.RecoveryDirectory, AccountVault.HeaderFile);

    /// <exception cref="NewerFormatException">Hesap daha yeni bir sürüme ait.</exception>
    public async Task<AccountHeader?> ReadAsync() =>
        Parse(await ReadBytesAsync(_path).ConfigureAwait(false))
        ?? Parse(await ReadBytesAsync(_mirrorPath).ConfigureAwait(false));

    public bool Exists() => File.Exists(_path) || File.Exists(_mirrorPath);

    /// <summary>Sırrı önce başlıkta, başlık bozulmuşsa kopyasında dener.</summary>
    /// <returns>Anahtar sırrı yanlışsa <c>null</c>.</returns>
    public async Task<(AccountHeader Header, MasterKey Key, IntegrityFinding? Finding)?> UnlockAsync(Func<AccountHeader, MasterKey?> unlock)
    {
        var header = Parse(await ReadBytesAsync(_path).ConfigureAwait(false));
        var mirror = Parse(await ReadBytesAsync(_mirrorPath).ConfigureAwait(false));

        if (header is not null && unlock(header) is { } key)
        {
            var isMirrorValid = mirror?.IsSignedBy(key) == true;
            if (!isMirrorValid || mirror!.Serialize().AsSpan().SequenceEqual(header.Serialize()) is false)
            {
                await AtomicFileWriter.WriteAsync(_mirrorPath, header.Serialize()).ConfigureAwait(false);
            }

            return (header, key, isMirrorValid ? null : Repaired(_mirrorPath));
        }

        if (mirror is not null && mirror.Mac is not null && unlock(mirror) is { } mirrorKey)
        {
            // Asıl başlık geçerli imza taşıyorsa bozuk değildir; kopya yalnız eski parolayı biliyordur.
            if (header?.IsSignedBy(mirrorKey) == true)
            {
                mirrorKey.Dispose();
                return null;
            }

            await AtomicFileWriter.WriteAsync(_path, mirror.Serialize()).ConfigureAwait(false);
            return (mirror, mirrorKey, Repaired(_path));
        }

        return null;
    }

    /// <summary>Yeni başlığı yazar. Kopya güncellenemezse eski parolayı tanıyan kopya bırakılmaz.</summary>
    public async Task WriteAsync(AccountHeader header)
    {
        var content = header.Serialize();
        await AtomicFileWriter.WriteAsync(_path, content).ConfigureAwait(false);
        try
        {
            await AtomicFileWriter.WriteAsync(_mirrorPath, content).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            File.Delete(_mirrorPath);
        }
    }

    /// <summary>Tam kontrolde iki başlığı doğrular ve bozuk olanı onarır.</summary>
    public async Task<IntegrityFinding?> VerifyAsync(AccountHeader current, MasterKey key)
    {
        foreach (var path in new[] { _path, _mirrorPath })
        {
            if (Parse(await ReadBytesAsync(path).ConfigureAwait(false))?.IsSignedBy(key) != true)
            {
                await WriteAsync(current).ConfigureAwait(false);
                return Repaired(path);
            }
        }

        return null;
    }

    private static AccountHeader? Parse(byte[]? content) => content is null ? null : AccountHeader.TryParse(content);

    private IntegrityFinding Repaired(string path) => new(
        IntegrityProblem.DamagedHeader, IntegrityAction.RestoredFromCopy, Path.GetRelativePath(folder, path));

    private static async Task<byte[]?> ReadBytesAsync(string path)
    {
        try
        {
            return await File.ReadAllBytesAsync(path).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }
}
