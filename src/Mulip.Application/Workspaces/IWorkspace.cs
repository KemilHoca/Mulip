using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Application.Videos;

namespace Mulip.Application.Workspaces;

/// <summary>Açık olan veri alanı: şifresiz demo, şifresiz hesap veya kilidi açılmış şifreli hesap. Aynı anda yalnız biri açıktır.</summary>
public interface IWorkspace
{
    bool IsDemo { get; }

    ILibraryRepository Library { get; }

    IPreferencesStore Preferences { get; }

    /// <summary>Müzik dosyaları; şifreli hesaplarda şifrelidir.</summary>
    IMediaStore Media { get; }

    /// <summary>Kapak ve fotoğraflar; şifreli hesaplarda şifrelidir.</summary>
    IFileStore Artwork { get; }

    /// <summary>Söz metinleri; şifreli hesaplarda şifrelidir.</summary>
    IFileStore Lyrics { get; }

    /// <summary>Video ve Canvas dosyaları; şifreli hesaplarda şifrelidir.</summary>
    IVideoStore Videos { get; }

    /// <summary>Son kuyruk, konum ve ses düzeyi.</summary>
    IPlaybackStateStore PlaybackState { get; }

    /// <summary>Dinleme geçmişi, hedefler, Smart Mix ayarı ve arama dizini.</summary>
    IDocumentStore Documents { get; }

    IWorkspaceInspector Inspector { get; }

    IIntegrityStore IntegrityHistory { get; }

    /// <summary>Yol, hesabın kendi klasörünün içinde mi? Oraya şifresiz veya yabancı dosya konmaz.</summary>
    bool Contains(string path) => false;
}
