# Yayın Kontrol Listesi

Her sürümde baştan uygulanır. Sürümü GitHub'da yayımlamak size aittir; hiçbir araç bunu kendiliğinden yapmaz.

## 1. Sürümü hazırlama

- [ ] `Directory.Build.props` içindeki `Version` artırıldı. Sürüm yalnız orada yazar.
- [ ] Paket eklendiyse veya yükseltildiyse: `dotnet run tools/licenses/Generate.cs`
- [ ] `dotnet test Mulip.sln -m:1` geçti.
- [ ] `dotnet list Mulip.sln package --vulnerable --include-transitive` açık bildirmedi.
- [ ] Performans ölçüldü: `MULIP_PERFORMANCE=1` ile Release derlemede `PerformanceTests`.
- [ ] README'deki özellik listesi ve bilinen sınırlar güncel.
- [ ] `Güncelleme Notları.md` içinde "Hazırlanan sürüm" başlığına sürüm numarası ve tarih yazıldı. Hakkında sayfasının kısa notlarında da (`src/Mulip.Desktop/Resources/Notes.tr.md`, `Notes.en.md`) aynısı yapıldı ve iki sürüm bırakıldı: en yeni sürüm ve ondan önceki son özellik sürümü (a.b.c numarasında a veya b değerinin ilk kez yayımlandığı sürüm). Aradaki düzeltme sürümleri çıkarılır (1.1.2 ve 1.1.1, sonra 1.1.3 ve 1.1.1; karar: 02.01.2027). Ayrıntılı notların İngilizcesi (`Resources/Changes.en.md`) Türkçesiyle aynı düzende.

## 2. Paketleri yapma

İki yol vardır:

- **GitHub:** Actions > Paketleri yap > Run workflow. Dört sistemin paketleri iş sayfasına eklenir.
- **Bilgisayarda (Windows):** PowerShell'de, proje klasöründe:

```powershell
powershell -ExecutionPolicy Bypass -File tools/ffmpeg/Get-FFmpeg.ps1
powershell -ExecutionPolicy Bypass -File tools/package/Get-Tools.ps1
powershell -ExecutionPolicy Bypass -File tools/package/build-windows.ps1
```

Linux paketleri Linux'ta (veya WSL'de) `tools/ffmpeg/get-ffmpeg-linux.sh` ve `tools/package/build-linux.sh` ile, macOS paketi Mac'te `tools/package/build-macos.sh` ile yapılır. Paketler `artifacts` klasöründedir ve Git'e girmez.

## 3. Paketleri deneme

Asıl verinize dokunmadan denemek için önce `MULIP_DATA_DIRECTORY` değişkenine boş bir klasörün tam yolunu yazın.

| Deneme | 0.12.0 sonucu (17.12.2026) |
|---|---|
| Windows ZIP: Türkçe harfli klasörde açma, demo | Geçti |
| Windows kurulum: kurma, açma, üzerine kurma, kaldırma; hesap verisinin kalması | Geçti (sessiz kurulumla). Yeni kurulum ekranı 23.12.2026'da küçük deneme içeriğiyle gezildi; asıl paketle **denenmedi** |
| Linux DEB: kurma, açma, şarkı çalma, medya kutusu, yeniden kurma, kaldırma; verinin kalması | Geçti (Ubuntu 24.04, WSL) |
| Linux AppImage: açma | Geçti (aynı sistem) |
| Linux: gerçek bilgisayarda ses, uyku, tepsi simgesi, ekran kartıyla video ekleme | **Denenmedi** |
| macOS, Apple işlemci ([liste](macOS_Deneme_Listesi.md)) | Geçti (1.0.1, 28.12.2026, birden fazla Mac); dışa aktarma ve listede boş kalanlar denenmedi |
| macOS, Intel işlemci | Otomatik testler geçti (1.1.2, 02.01.2027); gerçek Mac'te **doğrulanmadı** |
| Eski sürümden yeni sürüme gerçek güncelleme | **Denenmedi**; yayımlanmış eski sürüm yok |
| 1.1.1: şifreli hesapta müzik ve video | Otomatik testler Windows'ta geçti (28.12.2026). Linux'ta (WSL) birim, entegrasyon ve güvenlik testleri geçti; video ekleme orada ekran kartı olmadığı için atlandı. GitHub'da Windows, Linux, Apple ve Intel işlemcili Mac testleri geçti (30.12.2026). Kullanıcı güçlü bir Windows bilgisayarda birkaç gün denedi, sorun bulmadı (02.01.2027); yavaş bilgisayarda, gerçek Mac ve Linux bilgisayarda **denenmedi** |
| 1.1.1: gerçek elektrik kesintisi, gerçekten dolan veya çıkarılan disk | **Denenmedi**; testler yazılımla canlandırır |
| 1.1.2: "Beni hatırla", kilitlemeden çıkış, kilit simgesi | Otomatik testler Windows, Linux, Apple ve Intel işlemcili Mac'te geçti. Kullanıcı Windows'ta denedi (02.01.2027); gerçek Mac ve Linux bilgisayarda **denenmedi** |
| 1.1.2: bellek kullanımı | Aynı gezinmede bellekte tutulan veri 228 MB'tan 70 MB'a indi. Kullanıcı uzun kullanımda artışı kabul edilebilir buldu (02.01.2027); saatlerce süren ölçüm yapılmadı |
| İki monitör, ekran okuyucuyla (Narrator, Orca, VoiceOver) kullanım | **Denenmedi** |

## 4. Lisans yükümlülükleri

Hukuki görüş değildir.

- [ ] Paketlerde `LICENSE.txt`, `THIRD-PARTY-LICENSES.txt` ve `ffmpeg/FFMPEG-LICENSE.txt` var (betikler denetler).
- [ ] FFmpeg'in **tam karşılık gelen kaynak kodu** sürüm sayfasında sunuldu. En güvenli yol, kaynakları aynı GitHub sürümüne eklemektir:
  - FFmpeg kaynağı: `https://github.com/FFmpeg/FFmpeg/archive/945159fc5b.tar.gz`
  - Derleme betikleri ve içindeki kitaplıkların tam sürümleri: `https://github.com/FFmpeg-Builds/FFmpeg-Builds` deposunun `autobuild-2026-11-30-12-45` etiketi
  - macOS için: `tools/ffmpeg/build-macos.sh` içindeki kaynak arşivleri
- [ ] `docs/licenses/texts/FFMPEG-NOTICE.txt` içindeki kitaplık listesi, kullanılan derlemeyle karşılaştırıldı.
- [ ] H.264 ve AAC patent durumu, yayımlanacak ülkeler için değerlendirildi.
- [x] Mulip'in kendi lisansı yazıldı (`LICENSE`, telif sahibi KemilHoca, 23.12.2026).

## 5. Yayın öncesi kapılar

- [ ] Sürüm açıklamasında eklenen müzik ve videoların asıl dosyalarının saklanması gerektiği yazıyor.
- [ ] Şifreli müzik içeren sürümde (1.1.1 ve sonrası): Belge 03 §5'teki yayın koşulları tamamlandı ([Hesap notları](security/Hesap_ve_Sifreli_Depolama_Notlari.md), [Yedek biçimi](security/Yedek_Bicimi.md), [Müzik biçimi](security/Sifreli_Muzik_Bicimi.md)).
- [ ] Paketlerin imzasız olduğu sürüm açıklamasında yazıyor:
  - Windows "Bilinmeyen yayıncı" uyarısı verir: **Ek bilgi > Yine de çalıştır**.
  - macOS'ta **Sistem Ayarları > Gizlilik ve Güvenlik > Yine de Aç** gerekir.

## 6. Yayımlama

1. `main` dalı güncel ve GitHub'a gönderilmiş olmalıdır.
2. GitHub'da **Releases > Draft a new release** deyin, `v0.12.0` gibi bir etiket yazın.
3. Paketleri, SHA-256 özetlerini (betikler yazar) ve kaynak arşivlerini ekleyin.
4. `Güncelleme Notları.md` dosyasındaki yenilikleri, bilinen sınırları ve denenmeyenleri yazın; ilk sürüm için **Set as a pre-release** işaretleyin.
