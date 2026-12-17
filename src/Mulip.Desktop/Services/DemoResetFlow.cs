using Mulip.Application.Library;
using Mulip.Application.Demo;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>"Demo Verilerini Sıfırla" akışı: onay iste, sıfırla, sonucu bildir.</summary>
public sealed class DemoResetFlow(
    DemoWorkspaceService demo,
    DialogService dialogs,
    NotificationService notifications,
    LocalizationService localization)
{
    public async Task RunAsync()
    {
        var confirmed = await dialogs.ShowAsync(new ConfirmDialogViewModel(
            localization["Confirm_ResetTitle"],
            localization["Confirm_ResetText"],
            localization["Confirm_ResetAction"]));
        if (!confirmed)
        {
            return;
        }

        var result = await demo.ResetAsync();
        if (result.Succeeded)
        {
            notifications.ShowInfo(localization["Message_DemoReset"]);
        }
        else
        {
            notifications.ShowError(localization[$"Error_{result.Error}"], isImportant: result.Error is LibraryError.SaveFailed or LibraryError.ChangedOutside);
        }
    }
}
