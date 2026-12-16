using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Mulip.Infrastructure.Security;

/// <summary>
/// Google Tink'in yayımlanmış <c>AES-GCM-HKDF Streaming AEAD</c> biçimi: AES-256-GCM, HKDF-SHA256.
/// Mulip'e özgü bir ekleme yoktur; Tink'in ürettiği dosyalarla karşılıklı açılır.
/// </summary>
/// <remarks>
/// Belge: https://developers.google.com/tink/streaming-aead/aes_gcm_hkdf_streaming
/// Düzen: başlık uzunluğu(1) tuz(32) nonce öneki(7) | parça 0 | parça 1 | … Her parçanın sonunda 16 bayt etiket vardır.
/// Nonce: önek(7) parça sırası(4, big-endian) son parça mı(1). İlk parça, başlıkla birlikte bir parça boyunu doldurur.
/// </remarks>
internal static class AesGcmHkdfStreaming
{
    public const int DefaultSegmentSize = 1 << 20;
    public const int HeaderSize = 1 + KeySize + PrefixSize;
    public const int TagSize = 16;

    private const int KeySize = 32;
    private const int PrefixSize = 7;
    private const int NonceSize = 12;

    /// <returns>Şifrelenen bayt sayısı.</returns>
    public static long Encrypt(
        ReadOnlySpan<byte> key, ReadOnlySpan<byte> associatedData, Stream source, Stream target, int segmentSize = DefaultSegmentSize)
    {
        Span<byte> header = stackalloc byte[HeaderSize];
        header[0] = HeaderSize;
        RandomNumberGenerator.Fill(header[1..]);
        target.Write(header);

        using var cipher = CreateCipher(key, associatedData, header);
        var plain = new byte[segmentSize - TagSize];
        var encrypted = new byte[segmentSize];
        Span<byte> nonce = stackalloc byte[NonceSize];
        var total = 0L;
        try
        {
            var filled = source.ReadAtLeast(plain.AsSpan(0, plain.Length - HeaderSize), plain.Length - HeaderSize, throwOnEndOfStream: false);
            var capacity = plain.Length - HeaderSize;
            for (uint index = 0; ; index++)
            {
                // Dolu bir parçanın son olup olmadığı, ardından veri gelip gelmediğine bakılarak anlaşılır.
                var following = filled < capacity ? -1 : source.ReadByte();
                var isLast = following < 0;
                WriteNonce(nonce, header, index, isLast);
                cipher.Encrypt(nonce, plain.AsSpan(0, filled), encrypted.AsSpan(0, filled), encrypted.AsSpan(filled, TagSize));
                target.Write(encrypted, 0, filled + TagSize);
                total += filled;
                if (isLast)
                {
                    return total;
                }

                // Sayaç başa dönerse aynı nonce yinelenir; bu hiçbir koşulda olmamalıdır.
                if (index == uint.MaxValue)
                {
                    throw new CryptographicException("Dosya bu biçim için çok büyük.");
                }

                plain[0] = (byte)following;
                capacity = plain.Length;
                filled = 1 + source.ReadAtLeast(plain.AsSpan(1), plain.Length - 1, throwOnEndOfStream: false);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public static AesGcm CreateCipher(ReadOnlySpan<byte> key, ReadOnlySpan<byte> associatedData, ReadOnlySpan<byte> header)
    {
        if (key.Length != KeySize || header.Length != HeaderSize || header[0] != HeaderSize)
        {
            throw new CryptographicException("Şifreli akışın başlığı geçersiz.");
        }

        Span<byte> derived = stackalloc byte[KeySize];
        try
        {
            HKDF.DeriveKey(HashAlgorithmName.SHA256, key, derived, salt: header.Slice(1, KeySize), info: associatedData);
            return new AesGcm(derived, TagSize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(derived);
        }
    }

    public static void WriteNonce(Span<byte> nonce, ReadOnlySpan<byte> header, uint index, bool isLast)
    {
        header[^PrefixSize..].CopyTo(nonce);
        BinaryPrimitives.WriteUInt32BigEndian(nonce[PrefixSize..], index);
        nonce[^1] = isLast ? (byte)1 : (byte)0;
    }
}

/// <summary>
/// <see cref="AesGcmHkdfStreaming"/> dosyasını rastgele erişimle okur. Bellekte yalnız bir çözülmüş parça tutulur;
/// hiçbir bayt, parçası doğrulanmadan verilmez.
/// </summary>
/// <remarks>Aynı anda tek iş parçacığından kullanılır. Kapanınca çözülmüş parça bellekten silinir.</remarks>
internal sealed class AesGcmHkdfStreamingReader : Stream
{
    private readonly Stream _source;
    private readonly long _start;
    private readonly int _segmentSize;
    private readonly long _lastSegment;
    private readonly long _cipherLength;
    private readonly byte[] _header = new byte[AesGcmHkdfStreaming.HeaderSize];
    private readonly byte[] _encrypted;
    private readonly byte[] _plain;
    private readonly AesGcm _cipher;
    private long _segment = -1;
    private int _segmentLength;
    private long _position;
    private bool _isDisposed;

    /// <param name="source">İleri sarılabilir akış. Şifreli bölüm, akışın o anki konumundan sonuna kadardır. Okuyucuyla birlikte kapanır.</param>
    /// <exception cref="CryptographicException">Yanlış anahtar, yanlış bağlam veya sonu eksik dosya.</exception>
    public AesGcmHkdfStreamingReader(
        Stream source, ReadOnlySpan<byte> key, ReadOnlySpan<byte> associatedData, int segmentSize = AesGcmHkdfStreaming.DefaultSegmentSize)
    {
        _source = source;
        _segmentSize = segmentSize;
        _start = source.Position;
        _cipherLength = source.Length - _start;
        if (_cipherLength < AesGcmHkdfStreaming.HeaderSize + AesGcmHkdfStreaming.TagSize)
        {
            throw new CryptographicException("Şifreli akış eksik.");
        }

        source.ReadExactly(_header);
        _cipher = AesGcmHkdfStreaming.CreateCipher(key, associatedData, _header);
        _encrypted = new byte[segmentSize];
        _plain = GC.AllocateArray<byte>(segmentSize, pinned: true);
        _lastSegment = (_cipherLength - 1) / segmentSize;
        Length = _cipherLength - AesGcmHkdfStreaming.HeaderSize - ((_lastSegment + 1) * AesGcmHkdfStreaming.TagSize);
        try
        {
            // Son parça hemen doğrulanır: sonu kesilmiş dosya çalmaya hiç başlamaz.
            Load(_lastSegment);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public override bool CanRead => !_isDisposed;

    public override bool CanSeek => !_isDisposed;

    public override bool CanWrite => false;

    public override long Length { get; }

    public override long Position
    {
        get => _position;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    /// <exception cref="CryptographicException">Okunan parça bozulmuş veya değiştirilmiş.</exception>
    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_position >= Length || buffer.IsEmpty)
        {
            return 0;
        }

        // Başlık, ilk parçada açık verinin yerini kaplar; bu kayma ile bütün parçalar eşit boyda sayılır.
        var plainSize = _segmentSize - AesGcmHkdfStreaming.TagSize;
        var shifted = _position + AesGcmHkdfStreaming.HeaderSize;
        var segment = shifted / plainSize;
        var offset = (int)(shifted % plainSize) - (segment == 0 ? AesGcmHkdfStreaming.HeaderSize : 0);
        Load(segment);
        var count = Math.Min(buffer.Length, _segmentLength - offset);
        _plain.AsSpan(offset, count).CopyTo(buffer);
        _position += count;
        return count;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            _ => Length + offset,
        };
        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed)
        {
            _isDisposed = true;
            CryptographicOperations.ZeroMemory(_plain);
            _cipher.Dispose();
            _source.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Load(long segment)
    {
        if (segment == _segment)
        {
            return;
        }

        // Doğrulama başarısız olursa önceki parçanın verisi yeni konumdaymış gibi okunamaz.
        _segment = -1;
        var first = segment == 0 ? AesGcmHkdfStreaming.HeaderSize : 0;
        var from = (segment * _segmentSize) + first;
        var encrypted = _encrypted.AsSpan(0, (int)(Math.Min((segment + 1) * _segmentSize, _cipherLength) - from));
        if (encrypted.Length < AesGcmHkdfStreaming.TagSize)
        {
            throw new CryptographicException("Şifreli akış eksik.");
        }

        _source.Position = _start + from;
        _source.ReadExactly(encrypted);
        Span<byte> nonce = stackalloc byte[12];
        AesGcmHkdfStreaming.WriteNonce(nonce, _header, checked((uint)segment), segment == _lastSegment);
        _segmentLength = encrypted.Length - AesGcmHkdfStreaming.TagSize;
        _cipher.Decrypt(
            nonce, encrypted[.._segmentLength], encrypted[_segmentLength..], _plain.AsSpan(0, _segmentLength));
        _segment = segment;
    }
}
