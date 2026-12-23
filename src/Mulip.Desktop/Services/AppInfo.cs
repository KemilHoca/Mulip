using System.Reflection;
using Avalonia.Controls.ApplicationLifetimes;

namespace Mulip.Desktop.Services;

/// <summary>Uygulamanın kendisiyle ilgili sabitler. İletişim adresi ve bağlantılar yalnız burada yazılıdır.</summary>
public static class AppInfo
{
    /// <summary>
    /// Geliştirici iletişim adresi, ör. <c>"destek@ornek.com"</c>. Boşken Hakkında sayfasındaki ve hata raporlarındaki e-posta
    /// düğmeleri görünmez. Buraya yazılan adres herkese açık olur.
    /// </summary>
    public static string? ContactEmail => null;

    public static Uri Repository { get; } = new("https://github.com/KemilHoca/Mulip");

    public static Uri ReleaseNotes { get; } = new($"{Repository}/blob/main/Güncelleme Notları.md");

    public static Uri DeveloperPage { get; } = new("https://github.com/KemilHoca");

    /// <summary>Sürüm <c>Directory.Build.props</c> dosyasında belirlenir.</summary>
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0";
}

/// <summary>Tarayıcıyı veya e-posta uygulamasını açar; yalnız kullanıcı düğmeye basınca çağrılır.</summary>
public interface IExternalLinks
{
    Task<bool> OpenAsync(Uri address);
}

public sealed class ExternalLinks : IExternalLinks
{
    public async Task<bool> OpenAsync(Uri address) =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is { } window
        && await window.Launcher.LaunchUriAsync(address);
}
