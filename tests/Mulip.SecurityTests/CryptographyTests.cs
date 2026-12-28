using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Mulip.Application.Accounts;
using Mulip.Infrastructure.Security;

namespace Mulip.SecurityTests;

public sealed class CryptographyTests
{
    private const string Password = "doğru parola ğüşiöç 🎵";
    private const string Backup = "yedek parola 123";

    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly byte[] Recovery = RandomNumberGenerator.GetBytes(RecoveryKey.Size);

    [Fact]
    public void Each_of_the_three_secrets_opens_the_same_master_key()
    {
        using var key = MasterKey.Generate();
        var header = Reload(Create(key));

        foreach (var credential in new Credential[]
        {
            new(CredentialKind.Password, Password),
            new(CredentialKind.BackupPassword, Backup),
            new(CredentialKind.RecoveryKey, RecoveryKey.Format(Recovery)),
        })
        {
            using var opened = header.TryUnlock(credential);
            Assert.Equal(key.Bytes, opened!.Bytes);
        }
    }

    [Theory]
    [InlineData(CredentialKind.Password, "dogru parola ğüşiöç 🎵")]
    [InlineData(CredentialKind.Password, "doğru parola ğüşiöç 🎵 ")]
    [InlineData(CredentialKind.Password, "")]
    [InlineData(CredentialKind.Password, Backup)]
    [InlineData(CredentialKind.BackupPassword, Password)]
    [InlineData(CredentialKind.RecoveryKey, Password)]
    public void Wrong_secret_is_rejected(CredentialKind kind, string secret)
    {
        using var key = MasterKey.Generate();

        Assert.Null(Create(key).TryUnlock(new Credential(kind, secret)));
    }

    [Fact]
    public void Header_contains_no_secret_and_uses_independent_salts()
    {
        using var key = MasterKey.Generate();
        var header = Create(key);
        var text = Encoding.UTF8.GetString(header.Serialize());

        Assert.DoesNotContain(Convert.ToBase64String(key.Bytes), text);
        Assert.DoesNotContain(Convert.ToBase64String(Recovery), text);
        Assert.DoesNotContain("parola", text);
        Assert.Equal(3, new[] { header.Password, header.BackupPassword, header.Recovery }
            .Select(envelope => Convert.ToHexString(envelope.Salt)).Distinct().Count());
        Assert.Equal((65536, 3, 1),
            (header.Password.KdfSettings!.MemoryKiB, header.Password.KdfSettings.Passes, header.Password.KdfSettings.Parallelism));
    }

    [Fact]
    public void Envelope_cannot_be_moved_to_another_slot_or_account()
    {
        using var key = MasterKey.Generate();
        var header = Create(key);
        var secret = Encoding.UTF8.GetBytes(Password);

        Assert.Null(header.Password.TryOpen(AccountId, CredentialKind.BackupPassword, secret));
        Assert.Null(header.Password.TryOpen(Guid.NewGuid(), CredentialKind.Password, secret));
    }

    [Theory]
    [InlineData("recovery", "wrappedKey")]
    [InlineData("backupPassword", "salt")]
    [InlineData("password", "nonce")]
    public void Any_change_in_the_header_is_detected(string envelope, string field)
    {
        using var key = MasterKey.Generate();
        var json = JsonNode.Parse(Create(key).Serialize())!;
        var bytes = Convert.FromBase64String((string)json[envelope]![field]!);
        bytes[0] ^= 1;
        json[envelope]![field] = Convert.ToBase64String(bytes);

        var tampered = AccountHeader.TryParse(Encoding.UTF8.GetBytes(json.ToJsonString()))!;

        Assert.False(tampered.IsSignedBy(key));
        Assert.Null(tampered.TryUnlock(new Credential(CredentialKind.Password, Password)));
    }

    [Theory]
    [InlineData(int.MaxValue, 3, 1)]
    [InlineData(65536, 1000000, 1)]
    [InlineData(64, 1, 1)]
    [InlineData(65536, 3, 4)]
    public void Extreme_kdf_settings_are_refused_before_running(int memory, int passes, int parallelism)
    {
        using var key = MasterKey.Generate();
        var envelope = Create(key).Password with { KdfSettings = new KdfSettings(memory, passes, parallelism) };

        Assert.Null(envelope.TryOpen(AccountId, CredentialKind.Password, Encoding.UTF8.GetBytes(Password)));
    }

    [Fact]
    public void Header_from_a_newer_version_is_not_guessed()
    {
        using var key = MasterKey.Generate();
        var json = JsonNode.Parse(Create(key).Serialize())!;
        json["formatVersion"] = AccountHeader.MediaVersion + 1;

        Assert.Throws<NewerFormatException>(() => AccountHeader.TryParse(Encoding.UTF8.GetBytes(json.ToJsonString())));
    }

    [Fact]
    public void Recovery_key_survives_readable_formatting()
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var key = RandomNumberGenerator.GetBytes(RecoveryKey.Size);
            var text = RecoveryKey.Format(key);

            Assert.Matches("^([0-9A-HJKMNP-TV-Z]{4}-){13}[0-9A-HJKMNP-TV-Z]{4}$", text);
            Assert.Equal(key, RecoveryKey.TryParse(text));
            Assert.Equal(key, RecoveryKey.TryParse(
                $" {text.ToLowerInvariant().Replace("-", " ").Replace('0', 'o').Replace('1', 'l')}\n"));
        }
    }

    [Fact]
    public void Single_typo_in_recovery_key_is_noticed()
    {
        var text = RecoveryKey.Format(Recovery);
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] != '-')
            {
                var typo = text.ToCharArray();
                typo[index] = typo[index] == 'A' ? 'B' : 'A';
                Assert.Null(RecoveryKey.TryParse(new string(typo)));
            }
        }

        Assert.Null(RecoveryKey.TryParse(""));
        Assert.Null(RecoveryKey.TryParse(text[..^1]));
        Assert.Null(RecoveryKey.TryParse(text + "0"));
    }

    [Fact]
    public void Every_byte_of_an_encrypted_file_is_authenticated()
    {
        using var key = MasterKey.Generate();
        var content = "gizli şarkı"u8.ToArray();
        var blob = EncryptedBlob.Encrypt(key, AccountId, "songs", Guid.NewGuid(), content);
        Assert.Equal(content, EncryptedBlob.Decrypt(key, AccountId, "songs", blob).Content);

        for (var index = 0; index < blob.Length; index++)
        {
            var tampered = blob.ToArray();
            tampered[index] ^= 0x80;
            var error = Record.Exception(() => EncryptedBlob.Decrypt(key, AccountId, "songs", tampered));
            Assert.True(error is CryptographicException or NewerFormatException, $"Bayt {index} fark edilmedi.");
        }

        for (var length = 0; length < blob.Length; length++)
        {
            Assert.ThrowsAny<CryptographicException>(() => EncryptedBlob.Decrypt(key, AccountId, "songs", blob.AsSpan(0, length)));
        }
    }

    [Fact]
    public void Encrypted_file_is_bound_to_its_key_account_and_type()
    {
        using var key = MasterKey.Generate();
        using var otherKey = MasterKey.Generate();
        var blob = EncryptedBlob.Encrypt(key, AccountId, "songs", Guid.NewGuid(), "içerik"u8);

        Assert.ThrowsAny<CryptographicException>(() => EncryptedBlob.Decrypt(otherKey, AccountId, "songs", blob));
        Assert.ThrowsAny<CryptographicException>(() => EncryptedBlob.Decrypt(key, Guid.NewGuid(), "songs", blob));
        Assert.ThrowsAny<CryptographicException>(() => EncryptedBlob.Decrypt(key, AccountId, "trash", blob));
    }

    [Fact]
    public void Same_content_never_produces_the_same_file()
    {
        using var key = MasterKey.Generate();
        var id = Guid.NewGuid();

        var blobs = Enumerable.Range(0, 100)
            .Select(_ => Convert.ToHexString(EncryptedBlob.Encrypt(key, AccountId, "songs", id, "aynı"u8).AsSpan(30)))
            .ToList();

        Assert.Equal(100, blobs.Distinct().Count());
        Assert.Equal(100, blobs.Select(blob => blob[..24]).Distinct().Count());
    }

    [Fact]
    public void Disposed_master_key_cannot_be_read()
    {
        var key = MasterKey.Generate();
        key.Dispose();

        Assert.Throws<ObjectDisposedException>(() => key.Bytes.Length);
    }

    [Theory]
    [InlineData("1234567", AccountError.PasswordTooShort)]
    [InlineData("        ", AccountError.None)]
    [InlineData("🎵🎵🎵🎵", AccountError.PasswordTooShort)]
    [InlineData("🎵🎵🎵🎵🎵🎵🎵🎵", AccountError.None)]
    [InlineData("1234567\ud800", AccountError.PasswordInvalidText)]
    public void Password_policy_checks_only_length(string password, AccountError expected) =>
        Assert.Equal(expected, PasswordPolicy.Check(password));

    [Fact]
    public void Password_policy_limits_length_to_128()
    {
        Assert.Equal(AccountError.None, PasswordPolicy.Check(new string('a', 128)));
        Assert.Equal(AccountError.PasswordTooLong, PasswordPolicy.Check(new string('a', 129)));
    }

    [Fact]
    public void Secrets_are_not_shown_by_ToString()
    {
        Assert.DoesNotContain("gizli", new Credential(CredentialKind.Password, "gizli").ToString());
        Assert.DoesNotContain("gizli", new NewAccount("Ad", "gizli1", "gizli2", "klasör").ToString());
    }

    private static AccountHeader Create(MasterKey key) =>
        AccountHeader.Create(key, AccountId, DateTimeOffset.UtcNow, Password, Backup, Recovery);

    private static AccountHeader Reload(AccountHeader header) => AccountHeader.TryParse(header.Serialize())!;
}
