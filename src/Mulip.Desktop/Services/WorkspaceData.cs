using Avalonia.Threading;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Notifications;
using Mulip.Application.Search;

namespace Mulip.Desktop.Services;

/// <summary>Kütüphanenin yanındaki belgeleri doğru sırayla açar ve söz dizinini kütüphaneyle birlikte güncel tutar.</summary>
public sealed class WorkspaceData(
    ListeningHistory history, GoalService goals, MixService mix, LyricsIndex index, LibraryService library,
    OperationLog operations, NotificationLog notifications) : IDisposable
{
    /// <summary>Art arda gelen değişiklikler tek seferde dizine yazılır.</summary>
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromSeconds(1) };

    public int DamagedMonths => history.DamagedMonths;

    /// <summary>Oynatıcı, yarım kalan dinlemeyi geçmişe yazdığı için bundan sonra yüklenmelidir.</summary>
    public async Task LoadAsync()
    {
        await history.LoadAsync();
        await goals.LoadAsync();
        await mix.LoadAsync();
        await operations.LoadAsync();
        await notifications.LoadAsync();
        _refresh.Tick += (_, _) =>
        {
            _refresh.Stop();
            _ = index.RefreshAsync();
        };
        library.Changed += OnLibraryChanged;
        _ = index.RefreshAsync();
    }

    public void Dispose()
    {
        library.Changed -= OnLibraryChanged;
        _refresh.Stop();
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        _refresh.Stop();
        _refresh.Start();
    }
}
