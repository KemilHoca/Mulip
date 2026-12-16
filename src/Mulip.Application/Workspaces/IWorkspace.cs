using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Preferences;

namespace Mulip.Application.Workspaces;

/// <summary>Açık olan veri alanı: şifresiz demo veya kilidi açılmış gerçek hesap. Aynı anda yalnız biri açıktır.</summary>
public interface IWorkspace
{
    bool IsDemo { get; }

    ILibraryRepository Library { get; }

    IPreferencesStore Preferences { get; }

    IWorkspaceInspector Inspector { get; }

    IIntegrityStore IntegrityHistory { get; }
}
