using Mulip.Application.Workspaces;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>
/// Şifreli hesaba ilk müzik veya video eklenmeden önce, eski Mulip sürümlerinin hesabı artık açamayacağını söyler (Belge 01 §3.1).
/// </summary>
public sealed class FirstMediaNotice(IWorkspace workspace, DialogService dialogs, LocalizationService localization)
{
    /// <returns>Eklemeye devam edilsin mi?</returns>
    public async Task<bool> ConfirmAsync() => !workspace.Media.ChangesAccountFormat || await dialogs.ShowAsync(new ConfirmDialogViewModel(
        localization["Confirm_FirstMediaTitle"], localization["Confirm_FirstMediaText"], localization["Create_Continue"], isDanger: false));
}
