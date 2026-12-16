using System.Security.Cryptography;

namespace Mulip.Infrastructure.Security;

/// <summary>Hesabın 256 bitlik ana anahtarı. Bellekte tek yerde tutulur ve kapanınca sıfırlanır.</summary>
internal sealed class MasterKey : IDisposable
{
    public const int Size = 32;

    // Pinned: çöp toplayıcı diziyi taşırken arkada kopya bırakmaz.
    private readonly byte[] _bytes = GC.AllocateArray<byte>(Size, pinned: true);
    private bool _isDisposed;

    private MasterKey()
    {
    }

    public ReadOnlySpan<byte> Bytes
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            return _bytes;
        }
    }

    public static MasterKey Generate()
    {
        var key = new MasterKey();
        RandomNumberGenerator.Fill(key._bytes);
        return key;
    }

    public static MasterKey From(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Size)
        {
            throw new CryptographicException("Ana anahtar uzunluğu geçersiz.");
        }

        var key = new MasterKey();
        bytes.CopyTo(key._bytes);
        return key;
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_bytes);
        _isDisposed = true;
    }
}
