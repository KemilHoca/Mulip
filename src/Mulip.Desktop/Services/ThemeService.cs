using Avalonia.Styling;
using Mulip.Core.Preferences;

namespace Mulip.Desktop.Services;

public sealed class ThemeService
{
    public void Apply(Avalonia.Application application, ThemeMode mode) =>
        application.RequestedThemeVariant = mode switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.System => ThemeVariant.Default,
            _ => ThemeVariant.Dark,
        };
}
