# Üçüncü Taraf Bileşenler

17 Aralık 2026 itibarıyla. Uygulamayla dağıtılan tam metinler `src/Mulip.Desktop/Resources/Licenses.txt` dosyasındadır; `tools/licenses/Generate.cs` üretir, Hakkında > Lisanslar'da görünür ve her pakete girer. Hukuki görüş değildir; uygulama dağıtılmadan önce yeniden kontrol edilmelidir.

| Bileşen | Sürüm | Lisans | Kullanım |
|---|---|---|---|
| Avalonia (Desktop, Fluent) | 12.2.2 | MIT | Arayüz |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | MVVM |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT | Bağımlılık yönetimi |
| System.Security.Cryptography.ProtectedData | 10.0.16 | MIT | Windows güvenli deposu |
| Tmds.DBus.Protocol | 0.94.1 | MIT | Linux masaüstü servisleri |
| .NET çalışma zamanı | 10.0 | MIT | Paketlerin içindedir |
| NSec.Cryptography / libsodium | 26.4.0 / 1.0.22 | MIT / ISC | Şifreleme |
| z440.atl.core (ATL) | 7.23.0 | MIT | Müzik etiketlerini okuma ve dışa aktarırken yazma |
| Ude.NetStandard (ATL'nin bağımlılığı) | 1.2.0 | MPL 1.1, GPL 2.0 veya LGPL 2.1; **MPL 1.1 seçildi** | Yazı kodlaması tanıma |
| SoundFlow / miniaudio | 1.4.2 / pakette gelen | MIT / MIT veya Unlicense (MIT seçildi) | FLAC çözme ve ses aygıtı |
| SkiaSharp / Skia | 3.119.4 | MIT / BSD 3-Clause | Kapakları JPG yapma |
| Ülke adları (Unicode CLDR) | Windows ICU ile üretildi | Unicode License v3 | Sanatçı ülkesi |
| Plus Jakarta Sans | - | SIL OFL 1.1 | Yazı tipi |
| FFmpeg | n8.1.3-1018-g945159fc5b | LGPL 3.0 | Ses ve video dönüştürme, video oynatma |

## Mulip'in kendi içeriği

Demo'daki dört melodi ve kapakları `tools/demo-music/Generate.cs`, uygulama simgesini `tools/app-icon/Generate.cs` üretir. Örnek video ve Canvas'ları `tools/demo-video/Generate.cs` çizer; örnek sözler Mulip için yazıldı. Bildirim seslerini uygulama çalışırken `InterfaceSounds` üretir. Hazır kayıt, örnekleme veya başka bir eser kullanılmaz.

## Yalnız geliştirmede

Google Tink 1.16.1 (Apache-2.0), şifreli müzik biçimini karşılaştırmak için kullanılır; uygulamayla dağıtılmaz.

## FFmpeg

- **Kaynak:** `FFmpeg-Builds/FFmpeg-Builds` deposunun 30 Kasım 2026 tarihli `win64-lgpl-shared` derlemesi. Adres ve SHA-256 özeti `tools/ffmpeg/Get-FFmpeg.ps1` içinde sabittir.
- **Doğrulanan:** `--enable-gpl` ve `--enable-nonfree` yok, `--enable-version3` var. libx264 ve libfdk_aac içermiyor.
- **Dışa aktarma kodlayıcıları:** libmp3lame (LGPL) ve libvorbis (BSD) bu derlemenin içindedir; AAC ve WMA için FFmpeg'in kendi kodlayıcıları kullanılır.
- **Kullanım biçimi:** Ayrı program olarak çalıştırılır, uygulamaya bağlanmaz. Lisans metni `FFMPEG-LICENSE.txt` adıyla yanında durur; Hakkında > Lisanslar bölümünde belirtilir.
- **Linux:** Aynı derlemenin `linux64-lgpl-shared` hâli (`tools/ffmpeg/get-ffmpeg-linux.sh`).
- **macOS:** Hazır LGPL derleme bulunamadı. `tools/ffmpeg/build-macos.sh`, FFmpeg 8.1.4'ü resmî kaynaktan libmp3lame ve libvorbis ile derler. **Denenmedi.** HDR ve AV1 video desteği yoktur.

### Dağıtımdan önce yapılacaklar

- [ ] Dağıtılan ikili dosyalara **tam karşılık gelen** FFmpeg ve LGPL bağımlılıklarının kaynak kodunu, derleme betikleriyle birlikte uygulamanın indirildiği yerde sunmak.
- [x] NuGet paketlerinin ve .NET'in lisans bildirimleri toplandı (17.12.2026).
- [ ] `docs/licenses/texts/FFMPEG-NOTICE.txt` içindeki kitaplık listesini derlemenin kaynaklarıyla karşılaştırmak. Liste derleme seçeneklerinden elle yazıldı.
- [ ] H.264 ve AAC patent durumunu hedef ülkeler için değerlendirmek.

## H.264

| Sistem | Kodlayıcı | Durum |
|---|---|---|
| Windows | `h264_mf` (Windows'un kendi kodlayıcısı) | Çalışıyor, test edildi |
| macOS | `h264_videotoolbox` (macOS'un kendi kodlayıcısı) | Apple işlemcili Mac'te otomatik testler geçti (29.12.2026). Video donanımı yoksa macOS'un işlemciyle çalışan kodlayıcısı kullanılır (`-allow_sw 1`, 30.12.2026); bu yol **henüz denenmedi** |
| Linux | Ekran kartınınki: `h264_nvenc` veya `h264_vaapi` | Kodda var, gerçek ekran kartıyla **denenmedi**. Yoksa ekleme kapalıdır |

Paketteki OpenH264 kullanılmaz: Cisco'nun patent lisansı yalnız kendi derlediği ve kullanıcının cihazına ayrıca indirilen dosyayı kapsar.

## Paketleme araçları

Yalnız paket yapılırken kullanılır. Inno Setup 6.7.4 (Inno Setup License) kurulum programının kendi bölümünü, AppImage type2-runtime 20251108 (MIT) AppImage'ın başlatıcısını pakete ekler. appimagetool 1.9.1 (MIT) dağıtılmaz.
