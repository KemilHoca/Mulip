using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Not metni; içindeki zamanlar düğmedir ve klavyeyle de seçilir.</summary>
public sealed class NoteText : StackPanel
{
    public static readonly StyledProperty<IReadOnlyList<NotePart>> PartsProperty =
        AvaloniaProperty.Register<NoteText, IReadOnlyList<NotePart>>(nameof(Parts), []);

    public static readonly StyledProperty<ICommand?> TimeCommandProperty =
        AvaloniaProperty.Register<NoteText, ICommand?>(nameof(TimeCommand));

    public IReadOnlyList<NotePart> Parts
    {
        get => GetValue(PartsProperty);
        set => SetValue(PartsProperty, value);
    }

    public ICommand? TimeCommand
    {
        get => GetValue(TimeCommandProperty);
        set => SetValue(TimeCommandProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PartsProperty || change.Property == TimeCommandProperty)
        {
            Build();
        }
    }

    /// <summary>Her satır kendi içinde kelime kelime kayar; düğme de bir kelime gibi davranır.</summary>
    private void Build()
    {
        Children.Clear();
        var line = NewLine();
        foreach (var part in Parts)
        {
            if (part.IsTime)
            {
                var button = new Button
                {
                    Content = new TextBlock { Text = part.Text },
                    Command = TimeCommand,
                    CommandParameter = part,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                button.Classes.Add("link");
                line.Children.Add(button);
                continue;
            }

            var lines = part.Text.ReplaceLineEndings("\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                line = i > 0 ? NewLine() : line;
                foreach (var word in SplitWords(lines[i]))
                {
                    line.Children.Add(new TextBlock { Text = word, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
                }
            }
        }
    }

    private WrapPanel NewLine()
    {
        var panel = new WrapPanel { MinHeight = 20 };
        Children.Add(panel);
        return panel;
    }

    /// <summary>Boşluk, ardından geldiği kelimeyle kalır.</summary>
    private static IEnumerable<string> SplitWords(string text)
    {
        var start = 0;
        for (var i = 1; i <= text.Length; i++)
        {
            if (i == text.Length || (text[i - 1] == ' ' && text[i] != ' '))
            {
                yield return text[start..i];
                start = i;
            }
        }
    }
}
