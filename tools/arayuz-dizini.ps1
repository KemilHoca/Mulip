# Arayüz dizinini oluşturur: ekran dosyalarındaki (src/Mulip.Desktop/**/*.axaml) komuta bağlı düğme ve menüleri bulur;
# her biri için ekranda görünen Türkçe adı, düğmenin dosyadaki yerini ve tıklayınca çalışan kodu
# docs/Arayuz_Dizini.md dosyasına tıklanabilir bağlantılar olarak yazar.
# Kod değişip satırlar kayınca yeniden çalıştırmak yeter:  powershell -ExecutionPolicy Bypass -File tools/arayuz-dizini.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$desktop = Join-Path $root 'src\Mulip.Desktop'
$out = Join-Path $root 'docs\Arayuz_Dizini.md'

function Get-Rel([string]$path) { $path.Substring($root.Length + 1) -replace '\\', '/' }

# --- Ekranların Türkçe adları ve grupları --------------------------------------------------------------
$groups = [ordered]@{
    'Ana ekranlar'               = @('ShellView', 'HomeView', 'HomeSettingsView', 'LibraryView', 'SongListView', 'SearchView', 'CollectionView', 'SongPageView', 'CollectionPageView', 'ShelfPageView', 'ArtistView', 'FavoritesView', 'VideosView', 'HistoryView', 'TrashView', 'ImportView', 'MixView', 'StatisticsView', 'CollectionStatisticsView', 'YearSummaryView', 'SettingsView', 'HelpView', 'LicensesView')
    'Oynatıcı'                   = @('PlayerBar', 'NowPlayingView', 'PlayingArtistView', 'QueueView', 'LyricsView', 'FullScreenPlayerView', 'SleepTimerButton', 'SleepTimerView', 'VideoPlayerView', 'PictureInPictureWindow', 'TrayNoticeWindow', 'ImageViewerView')
    'Formlar'                    = @('SongFormView', 'BulkEditView', 'ArtistFormView', 'CollectionFormView', 'VideoFormView', 'CanvasFormView', 'LyricsEditorView', 'GoalFormView', 'StatisticsCardFormView', 'MusicExportView', 'ConfirmDialogView')
    'Hesaplar, açılış ve yedek'  = @('WelcomeView', 'ProfilePicker', 'CredentialView', 'AccountRunView', 'ChangePasswordView', 'DeleteAccountView', 'RecoveryKeyDisplayView', 'RenewMasterKeyView', 'RenewRecoveryKeyView', 'BackupDialogView', 'BackupRunView', 'OpenBackupView', 'RestoreDialogView', 'MergeRunView')
    'Bildirimler ve ipuçları'    = @('NotificationToast', 'HintOverlay')
}
$titles = @{
    ShellView = 'Ana pencere (sol menü ve üst çubuk)'; HomeView = 'Ana Ekran'; HomeSettingsView = 'Ana Ekranı düzenle'; LibraryView = 'Kütüphane'
    SongListView = 'Şarkı listesi (Kütüphane, albüm ve liste sayfalarındaki tablo)'; SearchView = 'Ara'; CollectionView = 'Albüm / çalma listesi sayfası'; SongPageView = 'Şarkı sayfası'
    CollectionPageView = 'Albümler ve Çalma Listeleri'; ShelfPageView = 'Tümü sayfası'; ArtistView = 'Sanatçı sayfası'; FavoritesView = 'Favoriler'
    VideosView = 'Videolar'; HistoryView = 'Dinleme Geçmişi'; TrashView = 'Çöp Kutusu'; ImportView = 'İçe Aktar'; MixView = 'Smart Mix'
    StatisticsView = 'İstatistikler'; CollectionStatisticsView = 'Albüm / liste istatistikleri'; YearSummaryView = 'Yıl özeti'; SettingsView = 'Ayarlar'
    HelpView = 'Yardım'; LicensesView = 'Lisanslar'
    PlayerBar = 'Alttaki oynatıcı çubuğu'; NowPlayingView = 'Şimdi Çalıyor paneli'; PlayingArtistView = 'Çalan sanatçı paneli'; QueueView = 'Sıradakiler (çalma sırası)'
    LyricsView = 'Şarkı sözleri paneli'; FullScreenPlayerView = 'Tam ekran oynatıcı'; SleepTimerButton = 'Uyku zamanlayıcısı düğmesi'; SleepTimerView = 'Uyku zamanlayıcısı'
    VideoPlayerView = 'Video oynatıcı'; PictureInPictureWindow = 'Küçük video penceresi'; TrayNoticeWindow = 'Tepsi bildirimi'; ImageViewerView = 'Görsel görüntüleyici'
    SongFormView = 'Şarkı ekle / düzenle'; BulkEditView = 'Toplu düzenleme'; ArtistFormView = 'Sanatçı düzenle'; CollectionFormView = 'Albüm / liste düzenle'
    VideoFormView = 'Video düzenle'; CanvasFormView = 'Canvas ekle'; LyricsEditorView = 'Söz düzenleyici'; GoalFormView = 'Dinleme hedefi'
    StatisticsCardFormView = 'İstatistik kartı'; MusicExportView = 'Müziği dışa aktar'; ConfirmDialogView = 'Onay penceresi'
    WelcomeView = 'Açılış ekranı (Hoş geldiniz)'; ProfilePicker = 'Hesap seçici'; CredentialView = 'Parola / kurtarma anahtarı girişi'; AccountRunView = 'Hesap işlemi sürüyor'
    ChangePasswordView = 'Parola değiştir'; DeleteAccountView = 'Hesabı sil'; RecoveryKeyDisplayView = 'Kurtarma anahtarını göster'; RenewMasterKeyView = 'Ana anahtarı yenile'
    RenewRecoveryKeyView = 'Kurtarma anahtarını yenile'; BackupDialogView = 'Yedek al'; BackupRunView = 'Yedekleme sürüyor'; OpenBackupView = 'Yedeği aç'
    RestoreDialogView = 'Yedekten geri yükle'; MergeRunView = 'Yedeği birleştir'
    NotificationToast = 'Bildirim balonu'; HintOverlay = 'İlk kullanım ipuçları'
}

# --- Türkçe metinler ------------------------------------------------------------------------------------
$strings = @{}
[xml]$resx = [IO.File]::ReadAllText((Join-Path $desktop 'Resources\Strings.resx'))
foreach ($d in $resx.root.data) { $strings[$d.name] = [string]$d.value }

function Resolve-Text([string]$value) {
    if (-not $value) { return $null }
    if ($value -match '^\{(?:Dynamic|Static)Resource\s+Str\.([\w.]+)\}$') { if ($strings.ContainsKey($Matches[1])) { return $strings[$Matches[1]] } return $null }
    if ($value -match '^\{') { return $null }       # Binding vb.: metin koşula göre değişir
    $value
}

# --- Komutların kodu: [RelayCommand] ile işaretli metotlar ----------------------------------------------
$commands = @{}
foreach ($file in Get-ChildItem $desktop -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' }) {
    $lines = [IO.File]::ReadAllLines($file.FullName)
    $class = ''
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '\b(?:class|record)\s+(\w+)') { $class = $Matches[1] }
        if ($lines[$i] -notmatch '^\s*\[RelayCommand\b') { continue }
        $j = $i + 1
        while ($j -lt $lines.Count -and $lines[$j] -match '^\s*\[') { $j++ }
        if ($lines[$j] -notmatch '\b(?<name>\w+)\s*(?:<[^>]*>)?\s*\(') { continue }
        $method = $Matches.name
        # Metodun üstündeki Türkçe açıklama (varsa).
        $k = $i - 1; $doc = @()
        while ($k -ge 0 -and $lines[$k] -match '^\s*///(.*)$') { $doc = , $Matches[1] + $doc; $k-- }
        $summary = ''
        if (($doc -join ' ') -match '<summary>(.*?)</summary>') {
            $summary = [regex]::Replace($Matches[1], '<see\s+cref="(?:[^"]*\.)?([^".]+)"\s*/>', '$1')
            $summary = (([regex]::Replace($summary, '<[^>]+>', '')) -replace '\s+', ' ').Trim()
        }
        $cmd = ($method -replace 'Async$', '') + 'Command'
        if (-not $commands.ContainsKey($cmd)) { $commands[$cmd] = @() }
        $commands[$cmd] += [pscustomobject]@{ Class = $class; Method = $method; File = Get-Rel $file.FullName; Line = $j + 1; Summary = $summary }
        # IncludeCancelCommand: kütüphane, süren işlemi yarıda kesen ikinci bir "...CancelCommand" üretir.
        if ($lines[$i] -match 'IncludeCancelCommand\s*=\s*true') {
            $cancel = ($method -replace 'Async$', '') + 'CancelCommand'
            if (-not $commands.ContainsKey($cancel)) { $commands[$cancel] = @() }
            $commands[$cancel] += [pscustomobject]@{ Class = $class; Method = $method; File = Get-Rel $file.FullName; Line = $j + 1; Summary = "Süren ``$method`` işlemini yarıda keser (iptal komutunu kütüphane kendisi üretir)." }
        }
    }
}

# --- Sınıfların üst sınıfları ve özellik türleri: "Player.OpenAlbumCommand" gibi yolları izlemek için ------
$bases = @{}; $props = @{}
foreach ($file in Get-ChildItem $desktop -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' }) {
    $lines = [IO.File]::ReadAllLines($file.FullName)
    $class = ''
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $l = $lines[$i]
        if ($l -match '\b(?:class|record)\s+(?<c>\w+)') {
            $class = $Matches.c
            if (-not $props.ContainsKey($class)) { $props[$class] = @{} }
            # Üst sınıf aynı satırda ya da (birincil kurucudan sonra) birkaç satır içinde gelir.
            $head = ($lines[$i..([Math]::Min($i + 6, $lines.Count - 1))] -join ' ')
            $head = $head.Substring($head.IndexOf($class))
            $depth = 0; $k = 0
            for (; $k -lt $head.Length; $k++) { $ch = $head[$k]; if ($ch -eq '(') { $depth++ } elseif ($ch -eq ')') { $depth-- } elseif ($depth -eq 0 -and ($ch -eq ':' -or $ch -eq '{' -or $ch -eq ';')) { break } }
            if ($k -lt $head.Length -and $head[$k] -eq ':' -and $head.Substring($k + 1) -match '^\s*(?:[\w.]+\.)?(?<b>\w+)') { $bases[$class] = $Matches.b }
            continue
        }
        if (-not $class) { continue }
        if ($l -match '^\s*public\s+(?:(?:required|virtual|override|static|partial|new|abstract|sealed|readonly)\s+)*(?:[\w]+\.)*(?<t>\w+)(?:<[^>]*>)?\??\s+(?<n>\w+)\s*(?:\{|=>|=|;)') {
            $props[$class][$Matches.n] = $Matches.t
        }
        elseif ($l -match '^\s*\[ObservableProperty\]' -and $i + 1 -lt $lines.Count -and $lines[$i + 1] -match '^\s*(?:private|public|protected)\s+(?:partial\s+)?(?:[\w]+\.)*(?<t>\w+)(?:<[^>]*>)?\??\s+_?(?<n>\w+)') {
            $n = $Matches.n; $props[$class][$n.Substring(0, 1).ToUpperInvariant() + $n.Substring(1)] = $Matches.t
        }
    }
}

function Get-Chain([string]$class) { $c = $class; $seen = @(); while ($c -and $seen -notcontains $c) { $seen += $c; $c = $bases[$c] }; $seen }

function Get-PropType([string]$class, [string]$name) {
    foreach ($c in Get-Chain $class) { if ($props[$c] -and $props[$c].ContainsKey($name)) { return $props[$c][$name] } }
    $null
}

# Bir bağlama yolunu ("A.B.C") verilen türden başlayarak izler; son parçanın sahibi olan türü döndürür.
function Resolve-Owner([string]$class, [string[]]$segments) {
    $c = $class
    foreach ($s in $segments) { if (-not $c) { return $null }; $c = Get-PropType $c $s }
    $c
}

# Komut yolundan kodu bulur: önce yolu türler üzerinden izler, olmazsa ipuçlarına bakar.
function Find-Command([string]$path, [string]$dataType) {
    $ctx = $dataType; $rest = $path
    if ($path -match '\(vm:(\w+)\)DataContext\)\.(.+)$') { $ctx = $Matches[1]; $rest = $Matches[2] }
    $segments = @($rest -split '\.')
    $name = $segments[-1]
    if (-not $commands.ContainsKey($name)) { return @() }
    $all = @($commands[$name])
    $owner = if ($segments.Count -gt 1) { Resolve-Owner $ctx $segments[0..($segments.Count - 2)] } else { $ctx }
    if ($owner) {
        foreach ($c in Get-Chain $owner) { $hit = @($all | Where-Object Class -eq $c); if ($hit.Count) { return $hit } }
    }
    if ($segments.Count -gt 1) {
        $hint = $segments[-2]
        $hit = @($all | Where-Object { $_.Class -like "$hint*" -or $_.Class -like "*$hint" })
        if ($hit.Count) { return $hit }
    }
    $all
}

# --- Ekran dosyalarını tara ----------------------------------------------------------------------------
$kinds = @{ Button = 'düğme'; MenuItem = 'menü'; ToggleButton = 'aç/kapa düğmesi'; RadioButton = 'seçenek'; SeekSlider = 'ilerleme çubuğu'; GenreGraphView = 'grafik'; NoteText = 'bağlantılı not' }

# Üzerindeki yazı duruma göre değişen ya da yalnız simgesi olan düğmelerin Türkçe adları.
$manual = @{
    LockAccount = 'Hesabı kilitle (simge)'; LeaveWorkspace = 'Hesaptan çık / Demo''dan çık (simge)'; Undo = 'Geri al (simge)'; Redo = 'Yinele (simge)'; SidePanelToggle = 'Sağ paneli aç/kapat (simge)'
    HomeImport = 'Müzik ekle'; RestorePrevious = 'Önceki görünüme dön'; AddCollection = 'Yeni albüm / liste ekle'; FavoriteDetail = 'Favorilere ekle / çıkar (kalp)'
    ApproveAll = 'Tümünü onayla / onayı kaldır'; CheckIntegrity = 'Bütünlüğü denetle'; ConfirmDialog = 'Onayla (metni duruma göre değişir)'
    PlaySongPage = 'Oynat / duraklat'; OpenPlayingSong = 'Çalan şarkının adı (şarkı sayfasına gider)'; OpenPlayingArtist = 'Çalan şarkının sanatçısı (sanatçıya gider)'; PlayerFavorite = 'Favori (kalp)'
    Shuffle = 'Karıştır'; Repeat = 'Tekrarla'; PlayPause = 'Oynat / duraklat'; Mute = 'Sesi kapat / aç'; SeekBar = 'Şarkıda ileri-geri sarma çubuğu'
    FullScreenFavorite = 'Favori (kalp)'; FullScreenPlayPause = 'Oynat / duraklat'; EditorPlay = 'Oynat / duraklat (söz düzenleyicide)'
    PipPlay = 'Oynat / duraklat'; VideoPlayPause = 'Oynat / duraklat'; VideoMute = 'Sesi kapat / aç'; VideoSeek = 'Videoda ileri-geri sarma çubuğu'
    NextHint = 'Sonraki ipucu / Bitti'; FinishCreate = 'Hesabı oluştur / geri yükle'; GenreGraph = 'Tür grafiği (bir türe tıklayınca seçer)'
    CycleShuffleCommand = 'Karıştır'; CycleRepeatCommand = 'Tekrarla'; ToggleMuteCommand = 'Sesi kapat / aç'; ToggleFavoriteCommand = 'Favorilere ekle / çıkar'
    ToggleRowFavoriteCommand = 'Satırdaki kalp (favori)'; RunCommand = 'Kısa yol kartı (Ana Ekran)'; OpenLyricsCommand = 'Söz sonucu (şarkıyı sözlerle açar)'
    NoteView = 'Video notundaki zaman bağlantısı'; UseRecentCommand = 'Son aramalardan biri'; OpenSongVideoCommand = 'Şarkının videosu'; SelectCommand = 'Canvas seç'
    'LyricsView:SeekCommand' = 'Söz satırı (şarkıyı o satıra sarar)'; 'CollectionStatisticsView:PlayCommand' = 'Listedeki şarkı (oynatır)'
    'PlayerBar:SeekCommand' = 'Şarkıda ileri-geri sarma çubuğu'; 'FullScreenPlayerView:SeekCommand' = 'Şarkıda ileri-geri sarma çubuğu'
    'VideoPlayerView:SeekCommand' = 'Videoda ileri-geri sarma çubuğu'; 'PictureInPictureWindow:SeekCommand' = 'Videoda ileri-geri sarma çubuğu'
}
$entries = @()
foreach ($file in Get-ChildItem $desktop -Recurse -Filter *.axaml | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' }) {
    $settings = New-Object System.Xml.XmlReaderSettings
    $reader = [System.Xml.XmlReader]::Create($file.FullName, $settings)
    $stack = New-Object System.Collections.ArrayList
    try {
        while ($reader.Read()) {
            if ($reader.NodeType -ne 'Element') { continue }
            $depth = $reader.Depth; $line = ([System.Xml.IXmlLineInfo]$reader).LineNumber; $elem = $reader.LocalName
            while ($stack.Count -and $stack[$stack.Count - 1].Depth -ge $depth) { $stack.RemoveAt($stack.Count - 1) }
            $attrs = @{}
            if ($reader.MoveToFirstAttribute()) {
                do { $attrs[$reader.Name] = $reader.Value } while ($reader.MoveToNextAttribute())
                $reader.MoveToElement() | Out-Null
            }
            $current = if ($stack.Count) { $stack[$stack.Count - 1].Type } else { $null }
            $declared = if ($attrs['x:DataType']) { $attrs['x:DataType'] } elseif ($elem -eq 'DataTemplate' -and $attrs['DataType']) { $attrs['DataType'] } else { $null }
            if ($declared) { [void]$stack.Add([pscustomobject]@{ Depth = $depth; Type = ($declared -replace '^\w+:', '') }) }
            elseif ($attrs['DataContext'] -match '^\{(?:Compiled)?Binding\s+(?:Path=)?([\w.]+)\s*\}$' -and $current) {
                [void]$stack.Add([pscustomobject]@{ Depth = $depth; Type = (Resolve-Owner $current @($Matches[1] -split '\.')) })
            }
            # "Command" ya da "SeekCommand" gibi adı Command ile biten bir bağlama.
            $command = $null
            foreach ($k in $attrs.Keys) { if ($k -match '^(\w+\.)?\w*Command$' -and $attrs[$k] -match '^\{') { $command = $attrs[$k]; break } }
            if (-not $command -or $command -notmatch '^\{(?:Compiled|Reflection)?Binding\s+(?:Path=)?([^,}]+)') { continue }
            $path = $Matches[1].Trim()
            $dataType = if ($stack.Count) { $stack[$stack.Count - 1].Type } else { $null }
            $label = $null
            foreach ($a in 'Content', 'Header', 'ToolTip.Tip', 'AutomationProperties.Name') { $label = Resolve-Text $attrs[$a]; if ($label) { break } }
            $named = if ($attrs['x:Name']) { $attrs['x:Name'] } elseif ($attrs['Name']) { $attrs['Name'] } else { $null }
            # Yazısı duruma göre değişen düğmeler için elle verilmiş ad (önce düğmenin adı, sonra komutun adı).
            $cmdName = ($path -split '\.')[-1]
            if (-not $label -and $named -and $manual.ContainsKey($named)) { $label = $manual[$named] }
            if (-not $label -and $manual.ContainsKey("$($file.BaseName):$cmdName")) { $label = $manual["$($file.BaseName):$cmdName"] }
            if (-not $label -and $manual.ContainsKey($cmdName)) { $label = $manual[$cmdName] }
            $entries += [pscustomobject]@{
                View = $file.BaseName; File = Get-Rel $file.FullName; Line = $line
                Kind = $(if ($kinds.ContainsKey($elem)) { $kinds[$elem] } else { 'öğe' })
                Label = $label; Name = $named; Path = $path; Targets = @(Find-Command $path $dataType)
            }
        }
    } finally { $reader.Dispose() }
}

# --- Animasyonlar ve geçişler (elle yazılmış liste; satırlar her çalıştırmada yeniden bulunur) ----------
$animations = @(
    @('**Sayfa girişi** — yeni sayfa 0,2 saniyede belirir ve hafifçe yukarı süzülür. Süre ve kayma miktarı burada.', 'src/Mulip.Desktop/Views/PageEntrance.cs', 'public static class PageEntrance'),
    @('Sayfa girişinin kullanıldığı yerler: ana sayfa alanı, açılış ekranının adımları, tam ekrandaki sıra ve söz panelleri.', 'src/Mulip.Desktop/Views/ShellView.axaml', 'PageEntrance.Key'),
    @('', 'src/Mulip.Desktop/Views/WelcomeView.axaml', 'PageEntrance.Key'),
    @('', 'src/Mulip.Desktop/Views/FullScreenPlayerView.axaml', 'PageEntrance.Key'),
    @('**Açılır menülerin belirmesi** — sağ tık menüsü ve açılır kutular 0,16 saniyede belirir.', 'src/Mulip.Desktop/Styles/Motion.axaml', '<Animation'),
    @('**Sürüklerken satırların yer açması** — sürüklenen satırın yerine diğer satırlar kayar (0,18 sn).', 'src/Mulip.Desktop/Views/RowShift.cs', 'public static class RowShift'),
    @('**Tam ekranda kapağın küçülüp büyümesi** — panel açılıp kapanınca kapak yumuşakça yer değiştirir (0,25 sn).', 'src/Mulip.Desktop/Views/FullScreenPlayerView.axaml', 'ThicknessTransition'),
    @('**Şarkı sözü satırlarının renk değişimi** — söylenen satıra geçerken renk yumuşakça değişir (0,3 sn).', 'src/Mulip.Desktop/Views/LyricsView.axaml', 'BrushTransition'),
    @('**Kapak arka planının geçişi** — şarkı değişince arkadaki bulanık kapak yavaşça yenisine döner (0,6 sn).', 'src/Mulip.Desktop/Views/ArtworkBackground.cs', 'DoubleTransition'),
    @('**"Hareketi azalt" ayarı** — açıkken yukarıdaki geçişlerin hepsi kapanır; menü animasyonu hiç eklenmez.', 'src/Mulip.Desktop/Services/ThemeService.cs', 'ReduceMotion'),
    @('', 'src/Mulip.Desktop/Views/RowShift.cs', 'IsMotionReduced(')
)

# --- Yaz -----------------------------------------------------------------------------------------------
function Link-Target($t) {
    $text = "[``$($t.Method)``](../$($t.File)#L$($t.Line))"
    if ($t.Summary) { $text += " — $($t.Summary)" }
    $text
}

$sb = New-Object System.Text.StringBuilder
function W([string]$s = '') { [void]$sb.AppendLine($s) }
W '# Arayüz Dizini'
W
W 'Uygulamadaki düğme ve menülerin listesi: ekranda görünen adı, düğmenin tanımlandığı yer ve **tıklayınca çalışan kod**. Bu dosyayı VS Code''da önizlemeyle açın (**Ctrl+Shift+V**) ve bağlantılara tıklayın.'
W
W '- **Ekrandaki yeri** → düğmenin `.axaml` dosyasındaki satırı (görünüşü, yeri, rengi burada).'
W '- **Çalışan kod** → düğmeye basınca çalışan fonksiyon (ne yaptığı burada).'
W
W '> Bu dosya `tools/arayuz-dizini.ps1` ile otomatik oluşturulur; elle düzenlemeyin. Kod değişip bağlantılar birkaç satır kayarsa betiği yeniden çalıştırın:'
W '> `powershell -ExecutionPolicy Bypass -File tools/arayuz-dizini.ps1`'
W
$resolved = @($entries | Where-Object { $_.Targets.Count -gt 0 }).Count
W "Toplam **$($entries.Count)** düğme ve menü, **$(@($entries | Group-Object View).Count)** ekranda."
W
W '## İçindekiler'
W
$known = @($groups.Values | ForEach-Object { $_ })
$others = @($entries | Where-Object { $known -notcontains $_.View } | Select-Object -ExpandProperty View -Unique)
if ($others.Count) { $groups['Diğer'] = $others }
foreach ($g in $groups.Keys) {
    $views = @($groups[$g] | Where-Object { $v = $_; @($entries | Where-Object View -eq $v).Count -gt 0 })
    if (-not $views.Count) { continue }
    W "- **$g**"
    foreach ($v in $views) {
        $title = if ($titles[$v]) { $titles[$v] } else { $v }
        W "  - [$title](#$($v.ToLowerInvariant()))"
    }
}
W '- [Animasyonlar ve geçişler](#animasyonlar)'

foreach ($g in $groups.Keys) {
    $views = @($groups[$g] | Where-Object { $v = $_; @($entries | Where-Object View -eq $v).Count -gt 0 })
    if (-not $views.Count) { continue }
    W; W "## $g"
    foreach ($v in $views) {
        $items = @($entries | Where-Object View -eq $v | Sort-Object Line)
        $title = if ($titles[$v]) { $titles[$v] } else { $v }
        W; W "<a id=""$($v.ToLowerInvariant())""></a>"; W; W "### $title"; W
        W "Dosya: [$($items[0].File -replace '^src/Mulip.Desktop/', '')](../$($items[0].File))"
        W
        foreach ($e in $items) {
            $name = if ($e.Label) { """$($e.Label)""" } elseif ($e.Name) { "$($e.Name) _(yazısız)_" } else { "$($e.Path) _(yazısız)_" }
            $line = "- **$name** $($e.Kind) — [ekrandaki yeri](../$($e.File)#L$($e.Line))"
            if ($e.Targets.Count -eq 1) { $line += " · çalışan kod: $(Link-Target $e.Targets[0])" }
            elseif ($e.Targets.Count -gt 1) { $line += ' · çalışan kod (olası yerler): ' + (($e.Targets | ForEach-Object { "[``$($_.Class).$($_.Method)``](../$($_.File)#L$($_.Line))" }) -join ', ') }
            else { $line += " · çalışan kod: ``$($e.Path)`` _(kendiliğinden bulunamadı)_" }
            W $line
        }
    }
}

W; W '<a id="animasyonlar"></a>'; W; W '## Animasyonlar ve geçişler'; W
W 'Bunlar düğmelere bağlı olmadığı için elle listelendi; bağlantıların satırları yine her çalıştırmada yeniden bulunur.'
W
# Açıklaması boş olan satır, bir önceki maddeye ek bağlantı olarak eklenir.
$rows = New-Object System.Collections.ArrayList
foreach ($a in $animations) {
    $target = Join-Path $root ($a[1] -replace '/', '\')
    $link = "``$($a[1])`` _(bulunamadı)_"
    if (Test-Path $target) {
        $n = 0
        foreach ($l in [IO.File]::ReadAllLines($target)) { $n++; if ($l.Contains($a[2])) { $link = "[$(Split-Path $target -Leaf)](../$($a[1])#L$n)"; break } }
    }
    if ($a[0]) { [void]$rows.Add([pscustomobject]@{ Text = $a[0]; Links = @($link) }) }
    else { $rows[$rows.Count - 1].Links += $link }
}
foreach ($r in $rows) { W "- $($r.Text) → $($r.Links -join ', ')" }

[IO.File]::WriteAllText($out, $sb.ToString(), (New-Object System.Text.UTF8Encoding $false))
"Dizin yazıldı: $($entries.Count) düğme/menü ($resolved tanesinin kodu bulundu) -> docs/Arayuz_Dizini.md"
