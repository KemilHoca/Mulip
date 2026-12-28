using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mulip.Infrastructure.Security;

namespace Mulip.SecurityTests;

public sealed class EncryptedMediaTests : IDisposable
{
    /// <summary>Küçük parçalarda bütün sınırlar ve her bayt denenebilir: ilk parça 200, diğerleri 240 bayt taşır.</summary>
    private const int SmallSegment = 256;

    private static readonly byte[] StreamKey = RandomNumberGenerator.GetBytes(32);
    private static readonly byte[] Context = [1, 2, 3];

    private readonly MasterKey _key = MasterKey.Generate();
    private readonly Guid _account = Guid.NewGuid();
    private readonly Guid _song = Guid.NewGuid();

    public void Dispose() => _key.Dispose();

    [Fact]
    public void Files_written_by_google_tink_are_read()
    {
        var samples = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "tink-aes256-gcm-hkdf.json")))!.AsArray();
        Assert.Equal(8, samples.Count);
        foreach (var sample in samples)
        {
            using var reader = new AesGcmHkdfStreamingReader(
                new MemoryStream(Bytes("ciphertext")), Bytes("key"), Bytes("associatedData"), (int)sample!["segmentSize"]!);
            Assert.Equal(Content((int)sample["length"]!), ReadAll(reader));

            byte[] Bytes(string name) => Convert.FromBase64String((string)sample![name]!);
        }
    }

    /// <summary>MULIP_TINK_OUTPUT tanımlıysa <c>tools/tink-check</c> için dosya bırakır.</summary>
    [Fact]
    public void Written_sizes_follow_the_published_layout()
    {
        var written = new List<object>();
        foreach (var (length, segmentSize, expected) in ((int, int, int)[])
            [
                (0, SmallSegment, 56), (1, SmallSegment, 57), (199, SmallSegment, 255), (200, SmallSegment, 256), (201, SmallSegment, 273),
                (440, SmallSegment, 512), (441, SmallSegment, 529), (1000, SmallSegment, 1120), (3_000_000, 1 << 20, 3_000_088),
            ])
        {
            var encrypted = Encrypt(Content(length), segmentSize);
            Assert.Equal(expected, encrypted.Length);
            using var reader = new AesGcmHkdfStreamingReader(new MemoryStream(encrypted), StreamKey, Context, segmentSize);
            Assert.Equal(length, reader.Length);
            Assert.Equal(Content(length), ReadAll(reader));
            written.Add(new { segmentSize, length, key = StreamKey, associatedData = Context, ciphertext = encrypted });
        }

        // Bütün dosya: sarılı anahtar, bağlam ve akış. Tink bunları yalnız aşağıdaki kimliklerden yeniden kurar.
        foreach (var kind in Enum.GetValues<EncryptedMediaKind>())
        {
            const int length = 2_500_000;
            using var file = new MemoryStream();
            EncryptedMedia.Encrypt(_key, _account, _song, new MemoryStream(Content(length)), file, kind);
            Assert.Equal(EncryptedMedia.KeyBlobSize + length + 40 + (3 * 16), file.Length);
            written.Add(new { segmentSize = 1 << 20, length, masterKey = _key.Bytes.ToArray(), account = _account, file = _song, kind = kind.ToString().ToLowerInvariant(), ciphertext = file.ToArray() });
        }

        if (Environment.GetEnvironmentVariable("MULIP_TINK_OUTPUT") is { Length: > 0 } path)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(written));
        }
    }

    [Fact]
    public void Any_position_is_read_like_the_original_file()
    {
        var content = Content(5000);
        using var reader = new AesGcmHkdfStreamingReader(new MemoryStream(Encrypt(content, SmallSegment)), StreamKey, Context, SmallSegment);
        var random = new Random(3);
        for (var attempt = 0; attempt < 2000; attempt++)
        {
            var position = random.Next(content.Length + 10);
            var buffer = new byte[random.Next(1, 700)];
            reader.Position = position;
            var read = reader.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            var expected = content.AsSpan(Math.Min(position, content.Length));
            Assert.Equal(expected[..Math.Min(buffer.Length, expected.Length)], buffer.AsSpan(0, read));
        }

        Assert.Equal(4990, reader.Seek(-10, SeekOrigin.End));
        Assert.Equal(4995, reader.Seek(5, SeekOrigin.Current));
    }

    [Fact]
    public void Changing_any_byte_is_detected()
    {
        var encrypted = Encrypt(Content(1000), SmallSegment);
        for (var index = 0; index < encrypted.Length; index++)
        {
            var damaged = encrypted.ToArray();
            damaged[index] ^= 0x10;
            AssertRejected(damaged);
        }
    }

    [Fact]
    public void Cutting_extending_or_reordering_is_detected_when_opening_or_reading()
    {
        var encrypted = Encrypt(Content(1000), SmallSegment);
        for (var length = 0; length < encrypted.Length; length++)
        {
            // Kesik dosya açılırken reddedilir; yarısı çalıp sonra durmaz.
            Assert.ThrowsAny<CryptographicException>(() =>
                new AesGcmHkdfStreamingReader(new MemoryStream(encrypted[..length]), StreamKey, Context, SmallSegment));
        }

        AssertRejected([.. encrypted, 0]);
        AssertRejected([.. encrypted, .. encrypted[^96..]]);

        var parts = encrypted.Chunk(SmallSegment).ToArray();
        AssertRejected([.. parts[0], .. parts[2], .. parts[1], .. parts[3], .. parts[4]]);
        AssertRejected([.. parts[0], .. parts[1], .. parts[1], .. parts[3], .. parts[4]]);
        AssertRejected([.. parts[0], .. parts[2], .. parts[3], .. parts[4]]);

        // Aynı anahtarla yazılmış başka dosyanın parçası da kabul edilmez.
        var other = Encrypt(Content(1000), SmallSegment).Chunk(SmallSegment).ToArray();
        AssertRejected([.. parts[0], .. other[1], .. parts[2], .. parts[3], .. parts[4]]);
    }

    [Fact]
    public void Unverified_data_is_never_returned_after_a_failure()
    {
        var encrypted = Encrypt(Content(1000), SmallSegment);
        encrypted[300] ^= 1;
        using var reader = new AesGcmHkdfStreamingReader(new MemoryStream(encrypted), StreamKey, Context, SmallSegment);
        var buffer = new byte[200];
        reader.ReadExactly(buffer);
        Array.Clear(buffer);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.ThrowsAny<CryptographicException>(() => reader.Read(buffer));
            Assert.All(buffer, value => Assert.Equal(0, value));
        }

        // Sağlam parçalar hâlâ okunabilir.
        reader.Position = 0;
        reader.ReadExactly(buffer);
        Assert.Equal(Content(1000)[..200], buffer);
    }

    [Fact]
    public void File_belongs_to_one_account_and_one_song()
    {
        var content = Content(5000);
        var file = EncryptFile(content);
        Assert.Equal(content, ReadAll(EncryptedMedia.OpenRead(_key, _account, _song, new MemoryStream(file))));
        Assert.False(file.AsSpan().IndexOf(content.AsSpan(0, 16)) >= 0);

        using var otherKey = MasterKey.Generate();
        AssertFileRejected(file, otherKey, _account, _song);
        AssertFileRejected(file, _key, Guid.NewGuid(), _song);
        AssertFileRejected(file, _key, _account, Guid.NewGuid());

        // Bir dosyanın anahtar bölümü diğerinin müziğiyle birleştirilemez.
        var other = EncryptFile(content);
        AssertFileRejected([.. file[..EncryptedMedia.KeyBlobSize], .. other[EncryptedMedia.KeyBlobSize..]], _key, _account, _song);
        for (var index = 0; index < EncryptedMedia.KeyBlobSize; index++)
        {
            var damaged = file.ToArray();
            damaged[index] ^= 1;
            Assert.ThrowsAny<Exception>(() => EncryptedMedia.OpenRead(_key, _account, _song, new MemoryStream(damaged)));
        }

        for (var length = 0; length < EncryptedMedia.KeyBlobSize + 60; length++)
        {
            AssertFileRejected(file[..length], _key, _account, _song);
        }
    }

    [Fact]
    public void Same_song_never_encrypts_to_the_same_bytes()
    {
        var (first, second) = (EncryptFile(Content(1000)), EncryptFile(Content(1000)));

        Assert.Equal(first.Length, second.Length);
        Assert.NotEqual(first[EncryptedMedia.KeyBlobSize..], second[EncryptedMedia.KeyBlobSize..]);
    }

    [Fact]
    public void Large_file_is_processed_without_loading_it_into_memory()
    {
        // Toplam ayrılan bellek, dosyanın küçük bir bölümünü aşmamalıdır.
        const long Size = 600L << 20;
        var path = Path.GetTempFileName();
        try
        {
            using (var target = File.Create(path))
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                EncryptedMedia.Encrypt(_key, _account, _song, new ZeroStream(Size), target);
                Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 32 << 20);
            }

            var start = GC.GetAllocatedBytesForCurrentThread();
            using var reader = EncryptedMedia.OpenRead(_key, _account, _song, File.OpenRead(path));
            Assert.Equal(Size, reader.Length);
            var buffer = new byte[4096];
            foreach (var position in (long[])[Size - 4096, Size / 2, 0, Size / 3])
            {
                reader.Position = position;
                reader.ReadExactly(buffer);
                Assert.All(buffer, value => Assert.Equal(0, value));
            }

            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - start, 0, 32 << 20);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Anahtarla medya açan veya yazan yerler azdır ve bilinir. Listeye yeni bir dosya eklemek, orada da hesap kilidinin ve
    /// doğrulamanın korunduğunun incelendiği anlamına gelir.
    /// </summary>
    [Fact]
    public void Only_reviewed_code_uses_the_format()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Mulip.sln")))
        {
            root = root.Parent!;
        }

        var users = Directory.EnumerateFiles(Path.Combine(root.FullName, "src", "Mulip.Infrastructure"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(file => File.ReadAllText(file) is var text
                && (text.Contains("EncryptedMedia.Encrypt(", StringComparison.Ordinal) || text.Contains("EncryptedMedia.OpenRead(", StringComparison.Ordinal)))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal);

        Assert.Equal(["BackupReader.cs", "EncryptedMediaFolder.cs", "EncryptedWork.cs"], users);
    }

    private static byte[] Content(int length)
    {
        var content = new byte[length];
        for (var index = 0; index < length; index++)
        {
            content[index] = (byte)((index * 31) + (index >> 8));
        }

        return content;
    }

    private static byte[] Encrypt(byte[] content, int segmentSize)
    {
        var target = new MemoryStream();
        Assert.Equal(content.Length, AesGcmHkdfStreaming.Encrypt(StreamKey, Context, new MemoryStream(content), target, segmentSize));
        return target.ToArray();
    }

    private byte[] EncryptFile(byte[] content)
    {
        var target = new MemoryStream();
        EncryptedMedia.Encrypt(_key, _account, _song, new MemoryStream(content), target);
        return target.ToArray();
    }

    private static byte[] ReadAll(Stream stream)
    {
        var target = new MemoryStream();
        stream.CopyTo(target);
        return target.ToArray();
    }

    private static void AssertRejected(byte[] encrypted) => Assert.ThrowsAny<CryptographicException>(() =>
    {
        using var reader = new AesGcmHkdfStreamingReader(new MemoryStream(encrypted), StreamKey, Context, SmallSegment);
        ReadAll(reader);
    });

    private static void AssertFileRejected(byte[] file, MasterKey key, Guid account, Guid song) =>
        Assert.ThrowsAny<CryptographicException>(() => EncryptedMedia.OpenRead(key, account, song, new MemoryStream(file)));

    /// <summary>Bellek ölçümünü etkilemeyen, istenen uzunlukta sıfır akışı.</summary>
    private sealed class ZeroStream(long length) : Stream
    {
        private long _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => length;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(Span<byte> buffer)
        {
            var count = (int)Math.Min(buffer.Length, length - _position);
            buffer[..count].Clear();
            _position += count;
            return count;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
