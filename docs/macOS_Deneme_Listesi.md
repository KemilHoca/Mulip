# macOS Deneme Listesi

1.0.1 sürümü 25–28.12.2026'da birden fazla Mac'te denendi ve deneyenler sorun bulmadı. **Dışa aktarma ve Intel işlemcili Mac henüz doğrulanmadı.** macOS 14 veya yenisi gerekir.

## 1. Paketi elde etme

**Kolay yol (GitHub):** Kodu GitHub'a gönderin. Depo sayfasında **Actions > Paketleri yap > Run workflow** deyin. Bitince Apple Silicon (M1 ve sonrası) için `Mulip-macos-arm64`, Intel için `Mulip-macos-x64` ekini indirin; içinden DMG çıkar.

**Mac'te derleme:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) kurun, sonra Terminal'de proje klasöründe:

```bash
xcode-select --install
bash tools/package/build-macos.sh
```

İlk seferde FFmpeg kaynak koddan derlenir; 10–20 dakika sürebilir. DMG, `artifacts` klasöründe oluşur. Hata çıkarsa ekrana yazılanların tamamını saklayın.

## 2. Kurma

DMG'yi tarayıcıdan (Safari, Chrome) indirin. WhatsApp ile gönderilen paketi macOS "can't be opened" diyerek açmaz ve **Yine de Aç** düğmesini de göstermez (macOS 26.5.2'de görüldü).

Mac'te eski bir Mulip varsa önce onu çöpe atın. İki kopya kalırsa macOS eskisini açabilir. Hesaplarınız ayrı klasörde durur, silinmez.

1. DMG'yi açıp Mulip'i **Applications** klasörüne sürükleyin.
2. Mulip'i açın. Paket Apple tarafından onaylı olmadığı için macOS uyarı verir; pencereyi kapatın.
3. **Sistem Ayarları > Gizlilik ve Güvenlik** sayfasının altında Mulip için **Yine de Aç** deyin.

## 3. Denenecekler

1–15. satırların sonuçları 1.0.1 içindir. Boş satırlar denenmedi. 16–18. satırlar 1.1.1, 19. satır 1.1.2 ile gelir; asıl müzik dosyalarınızı silmeyin.

| # | Deneme | Beklenen | Sonuç |
|---|---|---|---|
| 1 | Uygulamayı açma | Karşılama ekranı görünür; Dock'ta Mulip simgesi vardır | Oldu |
| 2 | Demo'yu açıp şarkı çalma | Ses duyulur, ilerleme çubuğu ilerler | Oldu |
| 3 | Medya tuşları (F7, F8, F9) | Önceki, oynat/duraklat, sonraki çalışır | Oldu |
| 4 | Denetim Merkezi > Şu An Çalan | Şarkı adı ve sanatçı görünür (kapak görünmez) | Oldu |
| 5 | Kısayollar: Cmd+F, Cmd+Z, Cmd+Shift+Z, Cmd+A | Arama, geri al, yinele, hepsini seç | Cmd+F oldu; diğerleri denenmedi |
| 6 | İçe Aktar: MP3 ve M4A dosyası | MP3 olduğu gibi, M4A gerekirse dönüştürülerek eklenir ve çalınır | MP3 oldu; M4A denenmedi |
| 7 | Video ekleme ve oynatma | Dönüştürülür, görüntü ve ses eş gider | Oldu |
| 8 | Dışa aktarma: MP3, OGG | Dosya başka bir programda çalar | Denenmedi |
| 9 | Yeni hesap oluşturma, Cmd+Q ile kapatıp açma | Hesap parola sorulmadan açılır | Şifresiz ve parolasız hesapta oldu; şifreli hesapta denenmedi |
| 10 | Mac'i yeniden başlatıp açma | Parola sorulur | |
| 11 | Müzik çalarken Mac'i uyutma ve uyandırma | Müzik durmuştur, kendiliğinden başlamaz | Oldu |
| 12 | Uygulama açıkken simgesine yeniden tıklama | Aynı pencere öne gelir | |
| 13 | Ayarlar > X düğmesi tepsiye küçültsün | Menü çubuğunda Mulip simgesi görünür ve menüsü çalışır | Oldu |
| 14 | Hesap klasörünü harici diske taşıma | Hesap yeni yerden açılır | |
| 15 | Açık tema, büyük yazı, tam ekran | Yazılar kesilmez | Tam ekran ve dar pencere oldu; açık tema ve büyük yazı denenmedi |
| 16 | Yeni hesap: **Hesabı şifrele** işaretliyken MP3 ve başka biçimde şarkı ekleyip çalma, ileri sarma | Ses beklemeden gelir ve bozulmaz | |
| 17 | Aynı hesaba video ekleme, oynatma, ileri sarma | Görüntü ve ses eş gider | |
| 18 | Şarkı çalarken hesaptan çıkma, listeden kilitleme, sonra parolayla açma | Ses hemen durur; açınca şarkılar yerindedir | |
| 19 | (1.1.2) Parola ekranında "Beni hatırla"yı işaretleme, Mac'i yeniden başlatma, hesabı açma | Parola sorulmaz; listedeki kilit simgesine basıp Tamam deyince yeniden sorulur | |

## Bilinen sınırlar

- HDR videolar ve AV1 biçimli videolar macOS'ta eklenemez; FFmpeg derlemesinde bunların kitaplığı yoktur.
- Uygulama güncellendikten sonra macOS, Anahtar Zinciri için bir kez izin isteyebilir. **Her Zaman İzin Ver** deyin.

## Uygulama açılmıyor veya kapanıyorsa

Terminal'de şunu çalıştırıp yazılanları saklayın:

```bash
/Applications/Mulip.app/Contents/MacOS/Mulip.Desktop
```

Şarkı çalınca kapanıyorsa medya tuşlarını devre dışı bırakıp yeniden deneyin. Böyle çalışırsa sorun medya tuşlarındadır:

```bash
MULIP_DISABLE_MEDIA_KEYS=1 /Applications/Mulip.app/Contents/MacOS/Mulip.Desktop
```
