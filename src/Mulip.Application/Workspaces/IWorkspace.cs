using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Application.Videos;

namespace Mulip.Application.Workspaces;

/// <summary>Açık olan veri alanı: şifresiz demo veya kilidi açılmış gerçek hesap. Aynı anda yalnız biri açıktır.</summary>
public interface IWorkspace
{
    bool IsDemo { get; }

    ILibraryRepository Library { get; }

    IPreferencesStore Preferences { get; }

    /// <summary>Müzik dosyaları. Gerçek hesaplarda şifreli medya biçimi gelene kadar <c>null</c>.</summary>
    IMediaStore? Media { get; }

    /// <summary>Kapak ve fotoğraflar; hesaplarda şifrelidir.</summary>
    IFileStore Artwork { get; }

    /// <summary>Söz metinleri; hesaplarda şifrelidir.</summary>
    IFileStore Lyrics { get; }

    /// <summary>Video ve Canvas dosyaları. Gerçek hesaplarda şifreli medya biçimi gelene kadar <c>null</c>.</summary>
    IVideoStore? Videos { get; }

    /// <summary>Son kuyruk, konum ve ses düzeyi.</summary>
    IPlaybackStateStore PlaybackState { get; }

    /// <summary>Dinleme geçmişi, hedefler, Smart Mix ayarı ve arama dizini.</summary>
    IDocumentStore Documents { get; }

    IWorkspaceInspector Inspector { get; }

    IIntegrityStore IntegrityHistory { get; }
}
