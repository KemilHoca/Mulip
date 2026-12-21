# Fonksiyon dizinini oluşturur: src altındaki Türkçe açıklamalı (/// <summary>) metotları bulur,
# docs/Fonksiyon_Dizini.md dosyasına tıklanabilir bağlantılar olarak yazar.
# Kod değişip satırlar kayınca yeniden çalıştırmak yeter:  powershell -File tools/fonksiyon-dizini.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src'
$out = Join-Path $root 'docs\Fonksiyon_Dizini.md'

$layers = [ordered]@{
    'Mulip.Desktop'        = 'Arayüz (ekranlar ve düğmelerin arkasındaki işler)'
    'Mulip.Application'    = 'Uygulama mantığı (kütüphane, oynatma, hesaplar, içe aktarma)'
    'Mulip.Core'           = 'Çekirdek (temel kurallar ve veri yapıları)'
    'Mulip.Infrastructure' = 'Altyapı (dosyalar, şifreleme, ses ve video)'
    'Mulip.Platform'       = 'İşletim sistemi (Windows, Linux ve macOS bağlantıları)'
}

# <c>x</c> -> x, <see cref="A.B"/> -> B, kalan etiketleri sil.
function Clean-Summary([string]$text) {
    $t = [regex]::Replace($text, '<see\s+(?:cref|langword)="(?:[^"]*\.)?([^".]+)"\s*/>', '`$1`')
    $t = [regex]::Replace($t, '<(?:c|paramref[^>]*)>([^<]*)</(?:c|paramref)>', '`$1`')
    $t = [regex]::Replace($t, '<paramref\s+name="([^"]+)"\s*/>', '`$1`')
    $t = [regex]::Replace($t, '<[^>]+>', '')
    ($t -replace '\s+', ' ').Trim()
}

# Bildirim bir metot mu? Ad ve parantez, '=>' ya da '{' den önce gelmeli; sınıf/kayıt/olay vb. değil.
$skip = '\b(class|record|struct|interface|enum|delegate|event)\b'
$method = '^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|private|protected|internal|static|async|override|virtual|abstract|sealed|partial|new|extern|unsafe)\s+)*[\w<>\[\],.?() ]+?\s+(?<name>[A-Za-z_]\w*)\s*(?:<[^>]*>)?\s*\('

$entries = @()
foreach ($file in Get-ChildItem $src -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' }) {
    $lines = [IO.File]::ReadAllLines($file.FullName)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch '^\s*///\s*<summary>') { continue }
        $doc = @()
        $j = $i
        while ($j -lt $lines.Count -and $lines[$j] -match '^\s*///(.*)$') { $doc += $Matches[1]; $j++ }
        while ($j -lt $lines.Count -and $lines[$j] -match '^\s*\[') { $j++ }   # öznitelikler
        if ($j -ge $lines.Count) { break }
        $decl = $lines[$j]
        $i = $j
        if ($decl -match $skip -or $decl -notmatch $method) { continue }
        $name = $Matches.name
        $joined = $doc -join ' '
        if ($joined -notmatch '<summary>(.*?)</summary>') { continue }
        $rel = $file.FullName.Substring($root.Length + 1) -replace '\\', '/'
        $entries += [pscustomobject]@{
            Layer = ($rel -split '/')[1]; File = $rel; Line = $j + 1; Name = $name; Text = Clean-Summary $Matches[1]
        }
    }
}

$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# Fonksiyon Dizini')
[void]$sb.AppendLine()
[void]$sb.AppendLine('Türkçe açıklaması olan önemli fonksiyonların listesi. Bu dosyayı VS Code''da önizlemeyle açın (**Ctrl+Shift+V**) ve bir fonksiyon adına tıklayın: kod dosyası o fonksiyonun satırında açılır.')
[void]$sb.AppendLine()
[void]$sb.AppendLine('> Bu dosya `tools/fonksiyon-dizini.ps1` ile otomatik oluşturulur; elle düzenlemeyin. Kod değişip bağlantılar birkaç satır kayarsa betiği yeniden çalıştırın:')
[void]$sb.AppendLine('> `powershell -ExecutionPolicy Bypass -File tools/fonksiyon-dizini.ps1`')
[void]$sb.AppendLine()
[void]$sb.AppendLine("Toplam **$($entries.Count)** fonksiyon.")
[void]$sb.AppendLine()
[void]$sb.AppendLine('## İçindekiler')
[void]$sb.AppendLine()
foreach ($layer in $layers.Keys) {
    $n = @($entries | Where-Object Layer -eq $layer).Count
    if ($n -eq 0) { continue }
    $anchor = ($layer.ToLowerInvariant() -replace '\.', '')
    [void]$sb.AppendLine("- [$layer](#$anchor) — $($layers[$layer]) ($n)")
}
foreach ($layer in $layers.Keys) {
    $inLayer = @($entries | Where-Object Layer -eq $layer)
    if ($inLayer.Count -eq 0) { continue }
    [void]$sb.AppendLine()
    [void]$sb.AppendLine("## $layer")
    [void]$sb.AppendLine()
    [void]$sb.AppendLine("_$($layers[$layer])_")
    foreach ($group in $inLayer | Group-Object File | Sort-Object Name) {
        $short = $group.Name -replace '^src/[^/]+/', ''
        [void]$sb.AppendLine()
        [void]$sb.AppendLine("### [$short](../$($group.Name))")
        [void]$sb.AppendLine()
        foreach ($e in $group.Group | Sort-Object Line) {
            [void]$sb.AppendLine("- [**$($e.Name)**](../$($e.File)#L$($e.Line)) — $($e.Text)")
        }
    }
}
[IO.File]::WriteAllText($out, $sb.ToString(), (New-Object System.Text.UTF8Encoding $false))
"Dizin yazıldı: $($entries.Count) fonksiyon -> docs/Fonksiyon_Dizini.md"
