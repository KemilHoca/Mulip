namespace Mulip.Application.Security;

/// <summary>
/// İşletim sisteminin güvenli deposu. Bulunmayan sistemde <see cref="IsAvailable"/> <c>false</c> olur ve
/// sır hiçbir yere yazılmaz; cihaz hatırlanmaz, parola her açılışta istenir.
/// </summary>
public interface ISecureKeyStore
{
    bool IsAvailable { get; }

    /// <exception cref="IOException">Sır saklanamadı.</exception>
    void Save(string name, ReadOnlySpan<byte> secret);

    /// <summary>Kayıt yoksa veya bu kullanıcıya ait değilse <c>null</c>.</summary>
    byte[]? Load(string name);

    /// <returns>Kayıt artık yoksa <c>true</c>.</returns>
    bool Delete(string name);
}

/// <summary>Bilgisayarın bu açılışını ve kullanıcı oturumunu tanımlar; yeniden başlatınca değişir.</summary>
public interface IBootIdentity
{
    /// <summary>Güvenilir biçimde belirlenemiyorsa <c>null</c>; bu durumda oturum hatırlanmaz.</summary>
    string? Current { get; }
}
