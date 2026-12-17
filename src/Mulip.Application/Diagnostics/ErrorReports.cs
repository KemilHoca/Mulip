namespace Mulip.Application.Diagnostics;

/// <summary>
/// Teknik hata kaydı. Dosya şifresiz olduğu için hata metni, dosya yolu ve kullanıcı içeriği <b>bulunmaz</b>; yalnız hatanın
/// türü, kodu ve kaynak kodda geçtiği yer vardır (Belge 03 §17).
/// </summary>
/// <param name="Place">Hatanın yakalandığı iş, ör. <c>library-save</c>.</param>
/// <param name="Types">En dıştaki hatadan içtekine doğru tür adları.</param>
/// <param name="Frames">Çağrı zinciri: yalnız sınıf ve metot adları.</param>
/// <param name="Count">Aynı hata art arda kaç kez oldu.</param>
public sealed record ErrorReport(
    DateTimeOffset At, string Version, string System, string Place, IReadOnlyList<string> Types, string Code,
    IReadOnlyList<string> Frames, int Count = 1);

public interface IErrorLog
{
    /// <summary>En yeni kayıt başta. Dosya okunamıyorsa boştur.</summary>
    IReadOnlyList<ErrorReport> Read();

    /// <summary>Hiçbir durumda hata fırlatmaz; her iş parçacığından çağrılabilir.</summary>
    void Write(string place, Exception exception);

    /// <returns>Silinemediyse <c>false</c>.</returns>
    bool Clear();

    event EventHandler? Changed;
}

/// <summary>
/// Yakalanıp kullanıcıya sade dille anlatılan hataların teknik karşılığını günlüğe iletir. Uygulama açılışta günlüğü bağlar;
/// bağlanmamışsa (testler) hiçbir şey olmaz.
/// </summary>
public static class Errors
{
    private static IErrorLog? _log;

    public static void Use(IErrorLog? log) => _log = log;

    public static void Report(string place, Exception exception) => _log?.Write(place, exception);
}
