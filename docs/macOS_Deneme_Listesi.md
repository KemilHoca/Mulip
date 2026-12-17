# macOS Deneme Listesi

Mulip'in macOS kodu yazıldı ve derleniyor, ama **hiçbir Mac'te çalıştırılmadı.** Bu liste ilk deneme içindir. macOS 14 veya yenisi gerekir.

## 1. Paketi elde etme

**Kolay yol (GitHub):** Kodu GitHub'a gönderin. Depo sayfasında **Actions > Paketleri yap > Run workflow** deyin. Bitince Apple Silicon (M1 ve sonrası) için `Mulip-macos-arm64`, Intel için `Mulip-macos-x64` ekini indirin; içinden DMG çıkar.

**Mac'te derleme:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) kurun, sonra Terminal'de proje klasöründe:

```bash
xcode-select --install
bash tools/package/build-macos.sh
```

İlk seferde FFmpeg kaynak koddan derlenir; 10–20 dakika sürebilir. DMG, `artifacts` klasöründe oluşur. Hata çıkarsa ekrana yazılanların tamamını saklayın.

## 2. Kurma

1. DMG'yi açıp Mulip'i **Applications** klasörüne sürükleyin.
2. Mulip'i açın. Paket Apple tarafından onaylı olmadığı için macOS uyarı verir; pencereyi kapatın.
3. **Sistem Ayarları > Gizlilik ve Güvenlik** sayfasının altında Mulip için **Yine de Aç** deyin.

## 3. Denenecekler

Her satıra sonucu yazın: oldu, olmadı veya denenmedi.

| # | Deneme | Beklenen | Sonuç |
|---|---|---|---|
| 1 | Uygulamayı açma | Karşılama ekranı görünür; Dock'ta Mulip simgesi vardır | |
| 2 | Demo'yu açıp şarkı çalma | Ses duyulur, ilerleme çubuğu ilerler | |
| 3 | Medya tuşları (F7, F8, F9) | Önceki, oynat/duraklat, sonraki çalışır | |
| 4 | Denetim Merkezi > Şu An Çalan | Şarkı adı ve sanatçı görünür (kapak görünmez) | |
| 5 | Kısayollar: Cmd+F, Cmd+Z, Cmd+Shift+Z, Cmd+A | Arama, geri al, yinele, hepsini seç | |
| 6 | İçe Aktar: MP3 ve M4A dosyası | Dönüştürülür ve çalınır | |
| 7 | Video ekleme ve oynatma | Dönüştürülür, görüntü ve ses eş gider | |
| 8 | Dışa aktarma: MP3, OGG | Dosya başka bir programda çalar | |
| 9 | Yeni hesap oluşturma, Cmd+Q ile kapatıp açma | Hesap parola sorulmadan açılır | |
| 10 | Mac'i yeniden başlatıp açma | Parola sorulur | |
| 11 | Müzik çalarken Mac'i uyutma ve uyandırma | Müzik durmuştur, kendiliğinden başlamaz | |
| 12 | Uygulama açıkken simgesine yeniden tıklama | Aynı pencere öne gelir | |
| 13 | Ayarlar > X düğmesi tepsiye küçültsün | Menü çubuğunda Mulip simgesi görünür ve menüsü çalışır | |
| 14 | Hesap klasörünü harici diske taşıma | Hesap yeni yerden açılır | |
| 15 | Açık tema, büyük yazı, tam ekran | Yazılar kesilmez | |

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
