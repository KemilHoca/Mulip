using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Application.Playback;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed partial class LyricsEditorRow : ObservableObject
{
    /// <summary>Yazılırken değişir; satırdan çıkınca veya Enter'a basınca uygulanır.</summary>
    [ObservableProperty]
    public partial string? TimeText { get; set; }

    [ObservableProperty]
    public partial string? Text { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    public void Show(LyricsLine line)
    {
        TimeText = line.Start is { } start ? LrcFormat.FormatTime(start) : "";
        Text = line.Text;
    }
}

/// <summary>
/// Söz sürümünü yazma ve şarkı çalarken eşleme. Değişiklikler yalnız kaydedince kütüphaneye geçer; düzenleyicinin geri
/// alması kendine aittir.
/// </summary>
public sealed partial class LyricsEditorViewModel : DialogViewModel, IDisposable
{
    private static readonly TimeSpan NudgeStep = TimeSpan.FromMilliseconds(100);

    private readonly Song _song;
    private readonly LyricsVersion? _existing;
    private readonly LyricsEditor _editor;
    private readonly LyricsService _lyrics;
    private readonly PlaybackService _playback;
    private readonly IFilePicker _files;
    private readonly LocalizationService _localization;
    private readonly Func<LyricsDraft, Task<LibraryResult>> _save;
    private readonly DispatcherTimer _timer;

    public LyricsEditorViewModel(
        Song song, LyricsVersion? existing, LyricsText text, LyricsService lyrics, PlaybackService playback, IFilePicker files,
        LocalizationService localization, Func<LyricsDraft, Task<LibraryResult>> save)
        : base(localization.Format(existing is null ? "Lyrics_NewTitle" : "Lyrics_EditTitle", song.Title))
    {
        _song = song;
        _existing = existing;
        _editor = new LyricsEditor(text);
        _lyrics = lyrics;
        _playback = playback;
        _files = files;
        _localization = localization;
        _save = save;
        Name = existing?.Name ?? "";
        Language = existing?.Language ?? "";
        Description = existing?.Description ?? "";
        IsTiming = text.IsSynced;
        Show();
        _playback.Changed += OnPlaybackChanged;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal, (_, _) => Follow());
        _timer.Start();
    }

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial string? Language { get; set; }

    [ObservableProperty]
    public partial string? Description { get; set; }

    /// <summary>Zamanlar görünümü; değilse metnin tamamı tek kutuda yazılır.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWriting))]
    public partial bool IsTiming { get; set; }

    public bool IsWriting
    {
        get => !IsTiming;
        set => IsTiming = !value;
    }

    [ObservableProperty]
    public partial string? PlainText { get; set; }

    public ObservableCollection<LyricsEditorRow> Rows { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StampCommand), nameof(PlayLineCommand), nameof(NudgeCommand), nameof(ClearTimeCommand),
        nameof(InsertLineCommand), nameof(RemoveLineCommand))]
    public partial int SelectedIndex { get; set; } = -1;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>Kaydetmeden çıkılmak istendi; onay bekleniyor.</summary>
    [ObservableProperty]
    public partial bool IsConfirmingExit { get; private set; }

    [ObservableProperty]
    public partial string PositionText { get; private set; } = "";

    public bool HasRows => Rows.Count > 0;

    public bool HasMusic => _playback.HasFile(_song.Id);

    private bool IsThisSongCurrent => _playback.CurrentSong?.Song.Id == _song.Id;

    public bool IsPlaying => IsThisSongCurrent && _playback.IsActive;

    public string PlayText => _localization[IsPlaying ? "Player_Pause" : "Player_Play"];

    private bool HasSelection => SelectedIndex >= 0 && SelectedIndex < Rows.Count;

    private bool IsChanged => _editor.IsChanged || (Name ?? "").Trim() != (_existing?.Name ?? "")
        || (Language ?? "").Trim() != (_existing?.Language ?? "") || (Description ?? "").Trim() != (_existing?.Description ?? "");

    public void Dispose()
    {
        _timer.Stop();
        _playback.Changed -= OnPlaybackChanged;
    }

    /// <summary>Yazılan zamanı uygular. Anlaşılmazsa eski değer geri gelir ve nedeni söylenir.</summary>
    public void CommitTime(LyricsEditorRow row)
    {
        var text = (row.TimeText ?? "").Trim();
        if (text.Length == 0)
        {
            Apply(() => _editor.SetTime(Rows.IndexOf(row), null));
        }
        else if (LrcFormat.TryParseTime(text, out var time))
        {
            Apply(() => _editor.SetTime(Rows.IndexOf(row), time));
        }
        else
        {
            Show();
            Error = _localization["Lyrics_InvalidTime"];
        }
    }

    public void CommitText(LyricsEditorRow row) => Apply(() => _editor.SetText(Rows.IndexOf(row), row.Text ?? ""));

    public void CommitPlainText()
    {
        if (IsWriting)
        {
            Apply(() => _editor.ReplaceText(PlainText ?? ""));
        }
    }

    protected override bool ConfirmCancel()
    {
        CommitPlainText();
        IsConfirmingExit = IsChanged;
        return !IsConfirmingExit;
    }

    partial void OnIsTimingChanged(bool oldValue, bool newValue)
    {
        // Metin kutusundan çıkarken yazılanlar satırlara geçer.
        if (newValue && !oldValue && PlainText is not null)
        {
            Apply(() => _editor.ReplaceText(PlainText));
        }
    }

    [RelayCommand]
    private void Discard() => Dismiss();

    [RelayCommand]
    private void KeepEditing() => IsConfirmingExit = false;

    [RelayCommand]
    private async Task SaveAsync()
    {
        CommitPlainText();
        if (_editor.Current.IsEmpty)
        {
            Error = _localization["Lyrics_Empty"];
            return;
        }

        var result = await _save(new LyricsDraft(Name ?? "", Language ?? "", Description ?? "", _editor.Current));
        Error = result.Succeeded ? null : _localization[$"Error_{result.Error}"];
        if (result.Succeeded)
        {
            Close(accepted: true);
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (await _files.PickLyricsAsync(_localization["Lyrics_Import"]) is not { } path)
        {
            return;
        }

        if (await _lyrics.ImportAsync(path) is not { } text)
        {
            Error = _localization["Lyrics_ImportFailed"];
            return;
        }

        CommitPlainText();
        Apply(() => _editor.Replace(text));
        IsTiming = text.IsSynced;
    }

    /// <summary>Şarkıyı çalar veya duraklatır. Başka şarkı çalıyorsa kuyruk bozulmadan bu şarkıya geçilir.</summary>
    [RelayCommand(CanExecute = nameof(HasMusic))]
    private void TogglePlay()
    {
        if (IsThisSongCurrent)
        {
            _playback.TogglePlay();
        }
        else if (_playback.Queue.Items.Count > 0 && _playback.PlayNext(_song.Id))
        {
            _playback.Next();
        }
        else
        {
            _playback.PlayFrom([_song.Id], _song.Id);
        }
    }

    /// <summary>Çalma konumunu seçili satıra yazar ve sonraki satıra geçer.</summary>
    [RelayCommand(CanExecute = nameof(CanStamp))]
    private void Stamp()
    {
        var index = SelectedIndex;
        Apply(() => _editor.SetTime(index, _playback.Position));

        // Boş satırlar kıta arasıdır; zaman istemez.
        var next = index + 1;
        while (next < Rows.Count - 1 && string.IsNullOrWhiteSpace(Rows[next].Text))
        {
            next++;
        }

        SelectedIndex = Math.Min(next, Rows.Count - 1);
    }

    [RelayCommand(CanExecute = nameof(CanPlayLine))]
    private void PlayLine()
    {
        if (_editor.Current.Lines[SelectedIndex].Start is not { } start)
        {
            return;
        }

        if (!IsThisSongCurrent)
        {
            TogglePlay();
        }

        _playback.Seek(start);
        _playback.Resume();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Nudge(string direction)
    {
        if (_editor.Current.Lines[SelectedIndex].Start is { } start)
        {
            Apply(() => _editor.SetTime(SelectedIndex, start + (direction == "-" ? -NudgeStep : NudgeStep)));
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void ClearTime() => Apply(() => _editor.SetTime(SelectedIndex, null));

    /// <summary>Bütün zamanları siler ve baştan eşlemeye hazırlar.</summary>
    [RelayCommand]
    private void ClearTimes()
    {
        Apply(_editor.ClearTimes);
        SelectedIndex = HasRows ? 0 : -1;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void InsertLine()
    {
        var index = SelectedIndex + 1;
        Apply(() => _editor.InsertLine(index));
        SelectedIndex = index;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RemoveLine()
    {
        var index = SelectedIndex;
        Apply(() => _editor.RemoveLine(index));
        SelectedIndex = Math.Min(index, Rows.Count - 1);
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Apply(_editor.Undo);

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Apply(_editor.Redo);

    private bool CanUndo() => _editor.CanUndo;

    private bool CanRedo() => _editor.CanRedo;

    private bool CanStamp() => HasSelection && IsThisSongCurrent;

    private bool CanPlayLine() => HasSelection && HasMusic;

    private void Apply(Action change)
    {
        Error = null;
        IsConfirmingExit = false;
        change();
        Show();
    }

    /// <summary>Satır sayısı aynıysa satırlar yerinde güncellenir; yazılan kutu odağını kaybetmez.</summary>
    private void Show()
    {
        var selected = SelectedIndex;
        var lines = _editor.Current.Lines;
        while (Rows.Count > lines.Count)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }

        while (Rows.Count < lines.Count)
        {
            Rows.Add(new LyricsEditorRow());
        }

        for (var i = 0; i < lines.Count; i++)
        {
            Rows[i].Show(lines[i]);
        }

        PlainText = string.Join('\n', lines.Select(line => line.Text));
        SelectedIndex = selected < 0 && lines.Count > 0 ? 0 : Math.Min(selected, lines.Count - 1);
        OnPropertyChanged(nameof(HasRows));
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        NotifySelectionCommands();
    }

    private void NotifySelectionCommands()
    {
        StampCommand.NotifyCanExecuteChanged();
        PlayLineCommand.NotifyCanExecuteChanged();
        NudgeCommand.NotifyCanExecuteChanged();
        ClearTimeCommand.NotifyCanExecuteChanged();
        InsertLineCommand.NotifyCanExecuteChanged();
        RemoveLineCommand.NotifyCanExecuteChanged();
    }

    private void OnPlaybackChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(PlayText));
        NotifySelectionCommands();
        Follow();
    }

    private void Follow()
    {
        PositionText = IsThisSongCurrent ? LrcFormat.FormatTime(_playback.Position) : "";
        var active = IsThisSongCurrent ? _editor.Current.ActiveLineAt(_playback.Position) : -1;
        for (var i = 0; i < Rows.Count; i++)
        {
            Rows[i].IsActive = i == active;
        }
    }
}
