<h1 align="center">
  <img src="docs/ekranlar/logo.png" alt="Mulip" width="420">
</h1>

Mulip (Music Library), kendi müzik koleksiyonunu bilgisayarında düzenlemek isteyenler için C# ve Avalonia ile geliştirilen, internetsiz çalışan bir masaüstü müzik kütüphanesidir.

> **Durum:** Şarkı, sanatçı, albüm ve çalma listesi yönetimi, şifreli hesaplar, müzik içe aktarma, oynatıcı, şarkı sözleri, video, arama, istatistikler, Smart Mix, hesap yedekleme ve müzik dışa aktarma çalışıyor. Müzik ve video demo alanına, şifresiz ve şifreli hesaplara eklenir.
>
> Mulip'e eklediğiniz müzik ve videoların asıl dosyalarını saklayın.

![Mulip'in ana ekranı](docs/ekranlar/ana-ekran.png)

## İçindekiler

| Kullanım | Geliştirme |
|---|---|
| [Özellikler](#özellikler) | [Kurulum ve çalıştırma](#kurulum-ve-çalıştırma) |
| [Ekran görüntüleri](#ekran-görüntüleri) | [Paketler](#paketler) |
| [Demo hesabı](#demo-hesabı) | [Veriler nerede?](#veriler-nerede) |
| [Hesaplar](#hesaplar) | [Kod akışı](#kod-akışı) |
| [Müzik içe aktarma](#müzik-içe-aktarma) | [Proje yapısı](#proje-yapısı) |
| [Kütüphaneyi düzenleme](#kütüphaneyi-düzenleme) | [Lisans ve katkı](#mulipin-lisansı-ve-katkı) |
| [Müzik dinleme](#müzik-dinleme) | [Sürümler ve lisanslar](#sürümler-ve-lisanslar) |
| [Şarkı sözleri](#şarkı-sözleri) | |
| [Video ve Canvas](#video-ve-canvas) | |
| [Geçmiş, istatistik ve Smart Mix](#geçmiş-istatistik-ve-smart-mix) | |
| [Yedekleme ve geri yükleme](#yedekleme-ve-geri-yükleme) | |
| [Müziği dışa aktarma](#müziği-dışa-aktarma) | |
| [Görünüm, bildirimler ve yardım](#görünüm-bildirimler-ve-yardım) | |

## Özellikler

**Çalışanlar**
- Parolayla korunan, birbirinden ayrı şifreli hesaplar ve parolasız demo; müzik ve video da diskte şifreli durur
- İsteğe bağlı şifresiz hesaplar: kendi müziğiniz ve videolarınız, isteğe bağlı parola ve güvenlik sorusu, parolasız `.mylibrary-open` yedeği
- Ana parola, yedekleme parolası ve kurtarma anahtarı; parola değiştirme, kilitleme, güvenilir cihazlar
- Hesap verisinin şifreli saklanması, bozulan dosyanın kopyasından onarılması, bütünlük raporları
- Şarkı ekleme, listeleme, ayrıntı görme, güncelleme ve onaylı silme
- Alan yanında hata mesajları: zorunlu şarkı adı, geçerli süre (`3:45` veya `1:02:30`)
- Türkçe karaktere duyarsız arama (`sarki` → `Şarkı`), sanatçı filtresi ve tek düğmeyle temizleme
- Sanatçı, albüm, çalma listesi ve favori sayfaları; konuk sanatçı, 48 yerleşik tür ve özel türler
- Çoklu seçim ve toplu düzenleme (önce etki ön izlemesi), birleşik filtreler, ızgara ve kompakt görünüm, gruplama, sürükleyerek sıralama, başlıktaki çizgiyi sürükleyerek sütun genişliği
- Geri al ve yinele: son 20 işlem (Ctrl+Z, Ctrl+Y)
- Vurgu rengi, arayüz ölçeği, yoğunluk, yazı boyutu ve yüksek kontrast
- Bildirim düzeyleri, sesleri ve geçmişi; uygulama içi kılavuz, yardım balonları ve hata raporları
- Çöp Kutusu: her tür için geri yükleme ve kalıcı silme, arama, ayarlanabilir saklama süresi
- Müzik dosyası veya klasörü içe aktarma (MP3, WAV, FLAC, M4A, OGG, WMA) ve videodan ses alma: ön izleme, toplu düzenleme, durdurma, devam ve geri alma
- Kapak, albüm, tür ve teknik dosya bilgisi
- Oynatıcı: kuyruk, rastgele veya Smart Mix karıştırma, tekrar, tam ekran, uyku zamanlayıcısı, EQ, yumuşak geçiş ve ses düzeyi eşitleme
- Şarkı sözleri: birden çok sürüm, çalarken eşleme, TXT/LRC alma ve verme, çalan satırı izleme
- Video: MP4, MOV, MKV, AVI, WebM, WMV, MPEG, FLV, 3GP ekleme; uygulama içi, tam ekran ve küçük pencere; şarkıya özel, tıklanabilir zamanlı not
- Canvas: tam ekranda dönen 3–10 saniyelik sessiz video, şarkı başına en çok üç
- Sağ panelde sırası ve görünürlüğü değişen sekmeler
- Ana ekran: son çalınanlar, favoriler, öneriler ve hızlı erişim; bölümleri sıralanır ve gizlenir
- Tek kutudan şarkı, sanatçı, albüm, liste ve söz arama (Ctrl+F)
- Dinleme geçmişi, düzenlenebilir grafik panosu, hedefler, kesintisiz gün sayısı ve yıl özeti
- İstatistikleri PDF, PNG, CSV, JSON; geçmişi CSV, JSON olarak dışa aktarma
- Smart Mix ve Kişisel Keşif: nedenini yazan, internetsiz öneriler ve düzenlenebilir tür ilişkileri
- Hesap klasörünü taşıma, ana şifreleme anahtarını yenileme ve hesabı (isterseniz önce yedekleyerek) silme
- Hesap yedeği: tek şifreli `.mylibrary` dosyası, denetimli geri yükleme, ön izlemeli birleştirme ve rapor
- Müziği MP3, WAV, FLAC, M4A, OGG veya WMA olarak dışa aktarma; birden çok şarkı ZIP ve raporla
- İşlem geçmişi: son 20 işlem
- Kullanılan alan: şarkı, video, görsel ve toplam boyutu
- macOS desteği: birden fazla Mac'te denendi; Intel işlemcide otomatik testler geçti, gerçek kullanım ve dışa aktarma henüz doğrulanmadı ([sonuçlar](docs/macOS_Deneme_Listesi.md))
- Windows ve Linux medya tuşları, medya kutusu ve isteğe bağlı sistem tepsisi
- Her değişikliğin JSON dosyasına kaydı ve yeniden açılışta yüklenmesi
- Koyu/açık/sistem teması, Türkçe ve İngilizce arayüz

## Ekran görüntüleri

Görüntülerde Mulip'in örnek demo verileri vardır.

| | |
|---|---|
| ![Kütüphane](docs/ekranlar/kutuphane.png)<br>Kütüphane | ![Tam ekran oynatıcı](docs/ekranlar/tam-ekran.png)<br>Tam ekran oynatıcı ve sözler |
| ![İstatistikler](docs/ekranlar/istatistikler.png)<br>İstatistikler | ![Açık tema](docs/ekranlar/acik-tema.png)<br>Açık tema ve başka bir vurgu rengi |

### Kısa kullanım örneği

1. Karşılama ekranında **Demo'yu aç** deyin. **Kütüphane** sayfasında **Şarkı Ekle** düğmesine basın; İçe Aktar sayfası açılır. Bir müzik dosyası seçip onaylayın.
2. Listeden şarkıyı seçin; ayrıntıları altta görünür. **Güncelle** ile değiştirin.
3. Arama kutusuna `gece` yazın; aynı adlı iki "Gece Yolu" şarkısı listelenir.
4. Birini seçip **Sil** deyin ve onaylayın. Yalnız o kayıt Çöp Kutusu'na gider.
5. Uygulamayı kapatıp açın; son hâli korunur.

## Kurulum ve çalıştırma

1. [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) kurun. `global.json`, yüklü SDK'lar arasından 10.0 sürümünü seçer.
2. `Mulip.sln` dosyasının bulunduğu klasörde terminal açın.
3. Uygulamayı çalıştırın:

```powershell
dotnet run --project src/Mulip.Desktop
```

4. Müzik ve video eklemek, video izlemek için FFmpeg'i bir kez indirin (Windows, yaklaşık 82 MB; proje klasöründe kalır, sisteme kurulmaz):

```powershell
powershell -ExecutionPolicy Bypass -File tools/ffmpeg/Get-FFmpeg.ps1
```

Bu adımı atlarsanız uygulama yine çalışır; yalnız içe aktarma ve video kullanılamaz ve ona ait testler atlanır.

İlk çalıştırmada paketler NuGet'ten indirilir; bunun için internet gerekir. Visual Studio ile çalışmak için `Mulip.sln` dosyasını açıp başlangıç projesi olarak `Mulip.Desktop` seçin.

Testler:

```powershell
dotnet test Mulip.sln -m:1
```

`-m:1`, test projelerini sırayla çalıştırır; hız ölçen testler aynı anda çalışınca yanılabilir.

Uygulama Windows 11'de ve Ubuntu 24.04'te (WSL) denendi. macOS'ta 1.0.1 sürümü birden fazla Mac'te denendi. 1.1.2'nin otomatik testleri Apple ve Intel işlemcili Mac'lerde geçti; gerçek bir Mac'te kullanımı ve dışa aktarma henüz doğrulanmadı.

Linux'ta geliştirmek için FFmpeg'i `bash tools/ffmpeg/get-ffmpeg-linux.sh` indirir; Mac'te `bash tools/ffmpeg/build-macos.sh` kaynaktan derler.

## Paketler

.NET kurmadan çalışan paketler `tools/package` içindeki betiklerle yapılır ve `artifacts` klasöründe oluşur:

| Sistem | Paket |
|---|---|
| Windows 10 (2004) ve sonrası | Taşınabilir ZIP ve kurulum programı; yönetici izni istemez |
| Linux (x64) | DEB (Debian, Ubuntu) ve AppImage |
| macOS 14 ve sonrası | DMG; yalnız Mac'te yapılır |

Sürümlerde neyin değiştiği: [Güncelleme Notları](G%C3%BCncelleme%20Notlar%C4%B1.md). Adımlar ve yayın öncesi denetimler: [Yayin_Kontrol_Listesi.md](docs/Yayin_Kontrol_Listesi.md). Mulip'i kaldırmak hesaplarınızı ve demo verilerinizi silmez. Paketler imzasızdır; Windows ve macOS ilk açılışta uyarı verir.

Linux'ta video ve Canvas eklemek ekran kartının H.264 kodlayıcısını (VA-API veya NVIDIA) ister. Yoksa ekleme kapalıdır, ekli videolar oynar.

## Demo hesabı

Karşılama ekranının altındaki **Demo'yu aç** bağlantısına tıklayın; parola gerekmez. Bir hesabın parola ekranındaysanız önce **Hesaplara dön** deyin. İlk girişte 12 uydurma örnek şarkı oluşturulur; ilk dördü Mulip'in kendi ürettiği kısa melodilerdir ve çalınabilir. Örnek albümler, bir çalma listesi, favoriler, sözler, bir video, iki Canvas, 90 günlük dinleme geçmişi ve iki hedef de vardır. Demo'yu eski bir sürümde açtıysanız yeni örnekler **Demo Verilerini Sıfırla** ile gelir. Yaptığınız değişiklikler kalıcıdır; örnekler yalnız **Ayarlar > Demo Verilerini Sıfırla** ile geri gelir.

## Kütüphaneyi düzenleme

1. Ctrl veya Shift ile birden çok şarkı seçin. Sağ tık menüsünden albüme veya çalma listesine ekleyin, **Güncelle** ile birlikte düzenleyin. Toplu düzenlemede yalnız işaretlediğiniz alanlar değişir.
2. **Sanatçılar, Albümler, Çalma Listeleri** ve **Favoriler** sayfalarında bir karta tıklayınca kendi sayfası açılır. Albüm ve listelerde şarkıları sürükleyerek sıralayın.
3. Albümün sanatçıları, türleri ve çıkış tarihi şarkılarından hesaplanır; elle yazılmaz.
4. Sanatçı, albüm veya liste silmek şarkıları silmez. Yanlış bir işlemi mesajdaki **Geri al** düğmesiyle veya Ctrl+Z ile geri alın.

## Müzik dinleme

1. Kütüphanede bir şarkıya çift tıklayın, seçip **Enter**'a basın veya kapağının üzerindeki oynat düğmesini kullanın. Kuyruk, ekranda gördüğünüz listenin sırasıyla kurulur.
2. Sağ tık menüsünden **Sıradaki çalsın** veya **Kuyruğa ekle** deyin. Alt çubuktaki kuyruk düğmesiyle listeyi açıp sürükleyerek sıralayın. Çalan şarkı en üstte durur ve kapağında hareketli hoparlör görünür (çalan liste, albüm veya sanatçının kartında da); çalınanlar listeden çıkar ve **Önceki** ile geri gelir. Karıştırma açıkken kuyruktaki **Yeniden karıştır** sıradakileri yeniden karıştırır.
3. **Boşluk** her yerde oynatır ve duraklatır (düğmelere **Enter** ile basılır), **Esc** tam ekrandan çıkar. Klavyenin medya tuşları da çalışır. Tam ekranda **oklar** sarar ve sesi değiştirir, **F** favoriye ekler, **Q** kuyruğu açar; bütün kısayollar **Yardım**'dadır. Sayfanın sol üstündeki **‹ ›** düğmeleri, farenin yan tuşları ve **Alt + Sol/Sağ** önceki ve sonraki sayfaya gider.
4. Ay simgesi uyku zamanlayıcısıdır. EQ, yumuşak geçiş, ses düzeyi eşitleme ve tepsiye küçültme **Ayarlar > Oynatıcı** bölümündedir. Tepsiye küçültme, tepsi simgesinin sağ tık menüsünden de kapatılır. Tek kulaklık için oradaki **Stereo ses** kutusunu kapatın.
5. Sağ panelde şarkının nereden çalındığı yazar; tıklayınca o liste açılır. Sanatçı ve albüm adlarına da her yerden tıklanır.

Soluk görünen kayıtların müzik dosyası yoktur. Uygulama açılınca son şarkı ve konum geri gelir, ama müzik kendiliğinden başlamaz.

## Şarkı sözleri

1. Şarkıyı çalın, sağ panelde **Şarkı Sözleri** sekmesini açıp **Şarkı Sözü Ekle** deyin. Elle yazın veya **Dosyadan Al** ile TXT/LRC seçin. Müzik dosyası seçerseniz içine gömülü söz alınır.
2. **Zamanlar** görünümünde şarkı çalarken her satır başladığında **Enter**'a basın. Zamanı kutuya elle de yazabilirsiniz; bir satırı değiştirmek diğerlerini kaydırmaz.
3. Satıra tıklayınca şarkı o ana gider. Elle kaydırırsanız takip durur, **Aktif Satıra Dön** yeniden başlatır.
4. Çeviri gibi ikinci bir metin için üç nokta menüsünden **Yeni sürüm ekle** deyin.

## Video ve Canvas

1. **Videolar** sayfasından veya şarkının sağ tık menüsünden video ekleyin. Dönüştürme arka planda sürer. Aynı video birden çok şarkıya bağlanabilir, dosya bir kez saklanır.
2. Video açılınca müzik durur; kapatınca yalnız önceden çalıyorsa devam eder. Başka sayfaya geçerseniz video küçük pencerede sürer.
3. Nota `1:23` gibi bir zaman yazarsanız tıklanabilir olur.
4. Canvas için tam ekran oynatıcıyı açıp Canvas düğmesine basın, videonun 3–10 saniyelik bölümünü seçin. Canvas'ın önde mi arkada mı duracağı aynı menüdedir.

## Geçmiş, istatistik ve Smart Mix

1. Şarkı en az 30 saniye dinlenince sayılır; 60 saniyeden kısa şarkıda yarısı yeter. Duraklattığınız ve atladığınız bölümler süreye girmez.
2. **İstatistikler** sayfasında dönemi seçin. Grafiğin üç nokta menüsünden sırasını değiştirin, tablo olarak gösterin veya kaldırın. Bir sütuna tıklayınca ayrıntısı açılır; klavyede ok tuşlarıyla gezin.
3. **Dinleme geçmişi** aynı sayfadadır. Sildiğiniz dinlemeleri yalnız hemen çıkan mesajdan geri alabilirsiniz.
4. Alt çubuktaki karıştırma düğmesi üç durumludur: kapalı, rastgele, Smart Mix. Smart Mix'in her şarkıyı neden seçtiği kuyrukta yazar.
5. **Smart Mix** sayfasında bir türe tıklayıp diğer türlere yakınlığını değiştirin veya o türü hiç önerilmeyecek yapın. Kuralların tamamı: [docs/Smart_Mix.md](docs/Smart_Mix.md).
6. **Ayarlar > Dinleme verilerini dışa aktar** ile dosya oluşturun. Bu dosyalar şifresizdir.

Geçmiş, bu özelliğin eklendiği sürümü ilk açtığınızda başlar. Demo'yu daha önce kurduysanız örnek geçmiş gelmez; kendi dinlemelerinizle dolar.

## Hesaplar

1. **Yeni Hesap Oluştur** deyin; ad, ana parola ve yedekleme parolası belirleyin.
2. Gösterilen kurtarma anahtarını bilgisayardan ayrı bir yerde saklayın. Yalnız bir kez gösterilir.
3. Ana parolanızı unutursanız parola ekranında **Başka yolla doğrula** bölümünden yedekleme parolasını veya kurtarma anahtarını kullanın, sonra Ayarlar'dan yeni parola belirleyin.

**Üç sırrın üçü de kaybolursa hesabı kimse açamaz.** Uygulamayı normal kapatıp açınca parola sorulmaz; bilgisayar yeniden başlarsa, uygulama çökerse veya hesabı hesap listesindeki kilit simgesiyle kilitlerseniz sorulur. Parola ekranında **Beni hatırla** seçilirse hiç sorulmaz; o zaman bu bilgisayarı kullanan herkes hesabı açabilir.

### Hesabı taşıma, anahtar yenileme ve silme

- **Ayarlar > Hesap klasörü ve silme > Hesap Klasörünü Taşı:** hesabı başka bir klasöre veya diske taşır. Kopya denetlenmeden eskisi silinmez.
- **Ayarlar > Güvenlik > Ana Şifreleme Anahtarını Yenile:** eski bir yedeğiniz ve parolası ya da kurtarma anahtarınız başkasının eline geçtiyse kullanın. Yeni kurtarma anahtarını saklayın.
- **Hesabı Sil:** "Başka cihazda devam edeceğim" önce yedek alır ve son kez sorar. "Bir daha kullanmayacağım" ana parolayı ve hesap adını ister, geri alınamaz.

## Yedekleme ve geri yükleme

Yalnız gerçek hesaplarda bulunur; demo yedeklenmez. Otomatik yedek alınmaz.

1. **Ayarlar > Yedekleme > Yedekle** deyin. Yedekleme parolanızı yazın ve dosyanın yerini seçin. Dosya yazıldıktan sonra baştan sona denetlenir.
2. Yeni bilgisayarda karşılama ekranından **Yedekten Geri Yükle** deyin. Dosyayı seçip yedeğin alındığı günkü yedekleme parolasını yazın.
3. Hesap o bilgisayarda yoksa aynı hesabı kurabilir, varsa yedeği onunla **birleştirebilirsiniz**. İki durumda da ayrı bir hesap oluşturmak mümkündür.
4. Birleştirmeden önce nelerin ekleneceği, değişeceği ve silineceği gösterilir. Onaylamadan hiçbir şey değişmez. Sonundaki raporu metin dosyası olarak kaydedebilirsiniz.

Aynı kayıt iki yerde değiştiyse yeni olan kalır. Bu, bilgisayarların saatine göre belirlenir; saatleri doğru olmalıdır.

## Müziği dışa aktarma

Şarkının sağ tık menüsünden veya albüm, liste ve sanatçı sayfasından **Dışa aktar** deyin ve biçimi seçin. Tek şarkı tek dosya, birden çok şarkı ZIP olur. Şarkı bilgileri, kapak ve söz dosyaya yazılır; yazılamayanlar ZIP içindeki raporda belirtilir. Oluşan dosyalar şifresizdir. Mulip'teki kopya zaten istediğiniz biçimdeyse ses yeniden sıkıştırılmaz. Dönüştürme gerektiren biçimler FFmpeg ister.

## Müzik içe aktarma

1. **İçe Aktar** sayfasını açın; dosya veya klasör seçin ya da sürükleyip bırakın.
2. Listeden şarkı seçip bilgilerini düzenleyin. Birden çok şarkı seçerseniz yalnız işaretlediğiniz alanlar değişir. Sanatçı, albüm ve türü yazarak bulabilir veya kutudaki oka basıp listeden seçebilirsiniz.
3. Aktarmak istediklerinizi onaylayın ve başlatın. En çok iki dosya aynı anda dönüştürülür.
4. Durdurursanız veya uygulama kapanırsa kaldığınız yerden devam edebilir, aktarılanlarla bitirebilir ya da oturumu geri alabilirsiniz.

Bir videonun yalnız sesini eklemek için videoyu **Dosya Seç** ile seçin veya pencereye bırakın. Klasör seçtiğinizde içindeki videolar atlanır.

Mulip kendi kopyasını oluşturur; **kaynak dosyalarınız değişmez, taşınmaz ve silinmez.** MP3 ve AAC (M4A) olduğu gibi kopyalanır, diğer biçimler kayıpsız FLAC olur. OGG ve WMA'yı FLAC yapmak kaliteyi artırmaz, kopya kaynaktan büyük olur.

## Görünüm, bildirimler ve yardım

- **Ayarlar > Görünüm:** tema, vurgu rengi (hazır veya özel), arayüz ölçeği, yoğunluk, yazı boyutu ve yüksek kontrast. Değişiklik hemen uygulanır. Sayfanın sağındaki bölüm adlarına tıklayınca o ayara gidilir. Pencerenin yeri ve boyutu her hesapta ayrı hatırlanır.
- **Ayarlar > Bildirimler:** hangi düzeylerin görüneceği, bildirim sesi ve son 7 günün geçmişi.
- **Hakkında:** sürüm, lisanslar ve son iki sürümün notları; **Daha fazla detay görüntüle** seçilen sürümün bütün değişikliklerini açar.
- **Yardım (F1):** internetsiz kılavuz, klavye kısayolları ve sık sorulanlar. Bir özelliği ilk açtığınızda çıkan balonlar da buradan yeniden başlatılır.
- **Ayarlar > Hata raporları:** teknik hata kayıtlarını görün, dosyaya aktarın veya silin. Hiçbir şey kendiliğinden gönderilmez.

## Veriler nerede?

Linux'ta veri klasörü `~/.local/share/Mulip/MulipData`, macOS'ta `~/Library/Application Support/Mulip/MulipData` yoludur. Aşağıda Windows yolları yazar. `MULIP_DATA_DIRECTORY` değişkeni tanımlıysa o klasör kullanılır; denemeler içindir.

Gerçek hesaplar `%LOCALAPPDATA%\Mulip\MulipData\Accounts` altında veya sizin seçtiğiniz klasörde, şifreli dosyalardadır. Dosya düzeni ve korumanın sınırları: [docs/security](docs/security/Hesap_ve_Sifreli_Depolama_Notlari.md). Şifreli müzik ve video biçimi: [Sifreli_Muzik_Bicimi.md](docs/security/Sifreli_Muzik_Bicimi.md).

`MulipData\Logs` teknik hata günlüğüdür; şarkı adı, dosya yolu veya parola içermez. `MulipData\window.json` yalnız pencerenin son yerini tutar.

Aşağıdaki JSON dosyaları demo alanınındır ve şifresizdir.

Klasör: `%LOCALAPPDATA%\Mulip\MulipData\Demo`

| Dosya | İçerik |
|---|---|
| `library.json` | **Şarkılar**, sanatçılar, aralarındaki bağlar ve Çöp Kutusu |
| `library.v1.json` … `library.v4.json` | Eski biçimli kütüphanenin kopyası (varsa) |
| `Music/`, `Artwork/` | Mulip'in müzik (FLAC, MP3, M4A) ve kapak kopyaları |
| `Lyrics/`, `Videos/`, `Canvas/` | Söz metinleri (JSON), videolar ve Canvas (MP4) |
| `Import/` | Yarım kalan içe aktarmanın durumu |
| `library.previous.json` | Son kayıttan bir önceki sağlam sürüm |
| `demo.json` | Örnek verinin bir kez oluşturulduğunu belirten işaret |
| `settings.json` | Tema, dil, menü ve panel tercihleri |
| `playback.json` | Son kuyruk, konum ve ses düzeyi |
| `integrity.json` | Veri bütünlüğü kontrollerinin geçmişi |
| `History/2026/12.json` | O ayın dinlemeleri |
| `goals.json`, `smart-mix.json` | Hedefler; tür ilişkileri ve gizlenen öneriler |
| `search-index.json` | Söz arama dizini; silinirse yeniden oluşur |
| `operations.json` | Son 20 işlem |
| `notifications.json`, `window.json` | Son 7 günün bildirimleri; pencerenin yeri |

- **İlk açılış:** Demo alanı hiç kurulmamışsa örnek şarkılar yazılır.
- **Sonraki açılışlar:** `library.json` okunur. Yalnız bu dosya silinmişse liste boş açılır.
- **Kaydetme:** Geçici dosyaya yazılır, geri okunup doğrulanır, sonra asıl dosyayla değiştirilir. Kayıt başarısızsa ekrandaki liste de değişmez.
- **Bozuk dosya:** Üzerine yazılmaz. Uygulama önceki sürüme dönmeyi, yeniden denemeyi veya demoyu sıfırlamayı önerir ve bozuk dosyanın kopyasını saklar.

## Kod akışı

### Demo ve hesap nasıl ayrılıyor?

`WorkspaceHost.OpenAsync`, açılan alanı (`DemoWorkspace` veya `AccountSession`) `IWorkspace` olarak tanıtır. `LibraryService` yalnız `ILibraryRepository` sözleşmesini bilir: demo'da `JsonLibraryRepository`, hesapta `EncryptedLibraryRepository` çalışır. Ekranlar ve şarkı kuralları ikisinde aynıdır.

### "Ekle" düğmesinden JSON dosyasına

1. `Views/LibraryView.axaml`: düğme `Command="{Binding AddCommand}"` ile bağlıdır.
2. `ViewModels/LibraryViewModel.cs`, `AddAsync`: `Services/SongActions.cs` üzerinden formu açar. `AddCommand`, bu metottan `[RelayCommand]` ile üretilir.
3. `ViewModels/SongFormViewModel.cs`, `SaveAsync`: formdaki metinleri `SongDraft` olarak gönderir.
4. `Mulip.Application/Library/LibraryService.cs`, `LibraryService.Songs.cs` içindeki `AddSongAsync`: `SongValidator` ile doğrular, yeni UUID verir ve **kaydı listeye ekler** (`Songs = [.. library.Songs, song]`).
5. `Mulip.Infrastructure/Library/JsonLibraryRepository.cs`, `SaveAsync`: JSON dosyasına yazar.
6. Kayıt başarılıysa `Changed` olayı yayılır; `LibraryViewModel.Refresh` ekrandaki listeyi yeniler.

### Çift tıklamadan hoparlöre

1. `Views/LibraryView.axaml.cs`: çift tıklama `PlayRowCommand` komutunu çağırır.
2. `Mulip.Application/Playback/PlaybackService.cs`, `PlayFrom`: kuyruğu kurar ve motora "bu parçayı çal" der. Kuyruk kuralları `Mulip.Core/Playback/PlaybackQueue.cs` içindedir.
3. `Mulip.Infrastructure/Audio/Voice.cs`: dosyayı kendi iş parçacığında çözer ve iki saniyelik tampona yazar.
4. `Mulip.Infrastructure/Audio/PlaybackEngine.cs`, `Render`: ses kartı her istediğinde parçaları karıştırır; geçiş, EQ ve ses düzeyini uygular.
5. `PlayerViewModel`, saniyede dört kez konumu okuyup ekranı yeniler.

### Video nasıl oynuyor?

1. `ViewModels/VideoPlayerViewModel.cs`, `Open`: müziği duraklatır ve videoyu açar. Üç mod aynı `VideoSession` nesnesini gösterir; bu yüzden mod değişince video baştan başlamaz.
2. `Mulip.Infrastructure/Videos/FrameReader.cs` ve `SoundReader.cs`: görüntüyü ve sesi iki ayrı FFmpeg sürecinde çözer.
3. `Mulip.Infrastructure/Videos/VideoPlayer.cs`: saat olarak ses kartına verilen örnekleri sayar; görüntü sese uyar.
4. `Views/VideoSurface.cs`: ekran yenilendikçe zamanı gelmiş kareyi alıp çizer.

### Dinlemeden istatistiğe

1. `Mulip.Application/Playback/ListeningAttempt.cs`: şarkı çalarken yalnız gerçekten duyulan süreyi toplar.
2. `PlaybackService`, şarkı bitince veya değişince bunu `ListeningEvent` olarak `Listening/ListeningHistory.cs` içine ekler; o ayın dosyası yazılır.
3. `Listening/ListeningStatistics.cs`: geçmişten toplam, sıralama, seri ve zaman dağılımını hesaplar. Sonuç saklanmaz, her seferinde yeniden hesaplanır.
4. `ViewModels/StatisticsViewModel.cs` sonucu kartlara dağıtır, `Views/ChartView.cs` çizer.

### Yedek nasıl alınıyor ve birleştiriliyor?

1. `Services/BackupFlow.cs`: parolayı ve yeri sorar, `WorkspaceHost.RunLockedAsync` ile kütüphaneyi kapatıp işi başlatır.
2. `Mulip.Infrastructure/Backup/AccountBackups.cs`: geçici dosyaya yazar, yeniden açıp denetler, sonra asıl adı verir.
3. `Mulip.Application/Backup/AccountMerge.cs` ve `LibraryMerge.cs`: iki kopyanın kayıtlarını karşılaştırır ve raporu üretir. Dosyaya dokunmaz; bu yüzden ön izleme hesabı değiştirmez.
4. `Mulip.Infrastructure/Backup/MergeTransaction.cs`: onaydan sonra sonucu tek kayıtla etkinleştirir. Yarıda kalırsa eski hesap geçerlidir.

### Kayıt kayboluyorsa: yazma mı, okuma mı?

Şarkı ekledikten sonra uygulamayı kapatmadan `library.json` dosyasını açın.
- Şarkı dosyada **yoksa** sorun yazmadadır: `JsonLibraryRepository.SaveAsync` ve `AtomicFileWriter.WriteAsync`.
- Şarkı dosyada **varsa** sorun okumadadır: `JsonLibraryRepository.LoadAsync` ve `LibraryService.LoadAsync`.

Testi: `DemoLibraryFileTests.Add_update_and_delete_are_written_and_survive_reopening`.

### Filtre açıkken yanlış kayıt neden silinmez?

`SongListViewModel` seçimi satır numarasıyla değil UUID ile tutar (`_selectedIds`). `SongActions.TrashAsync`, seçili kimlikleri onaydan önce alır ve `MoveToTrashAsync` ile yalnız onları siler. Seçili şarkı filtre yüzünden görünmez olursa seçim kalkar ve **Sil** kapanır.

Elle denemek için `gece yolu` arayıp iki kayıttan birini silin. Testi: `LibraryTests.Delete_with_filter_open_removes_exactly_the_selected_song`.

## Proje yapısı

Bağımlılık yönü: `Desktop → Application → Core`. `Infrastructure` ve `Platform`, Application'daki sözleşmeleri uygular.

| Proje | Görevi |
|---|---|
| `src/Mulip.Core` | Temel kavramlar ve kurallar |
| `src/Mulip.Application` | Kullanım senaryoları ve sözleşmeler |
| `src/Mulip.Infrastructure` | JSON, şifreleme, ses ve dosya işlemleri |
| `src/Mulip.Platform` | Windows güvenli deposu (DPAPI), oturum kimliği, medya tuşları ve uyku bildirimi |
| `src/Mulip.Desktop` | Pencereler, sayfalar, tema ve dil |
| `tests/Mulip.UnitTests` | Kural, arama, Çöp Kutusu ve katman testleri |
| `tests/Mulip.IntegrationTests` | Gerçek JSON dosyalarıyla kayıt ve kurtarma testleri |
| `tests/Mulip.SecurityTests` | Şifreleme, hesap, çökme ve yalıtım testleri |
| `tests/Mulip.UI.Tests` | Ekransız (headless) arayüz testleri |

Önemli dosyalar:

| Dosya | Görevi |
|---|---|
| `src/Mulip.Desktop/Program.cs` | Başlangıç noktası; normal kapanışta oturumu hatırlatır |
| `src/Mulip.Desktop/Composition/ServiceRegistration.cs` | Hangi sözleşmenin hangi sınıfla çalışacağını belirler |
| `src/Mulip.Desktop/Services/WorkspaceHost.cs` | Demo'yu veya hesabı açar ve kapatır |
| `src/Mulip.Desktop/Views/WelcomeView.axaml` | Karşılama, parola ve yeni hesap ekranları |
| `src/Mulip.Desktop/Views/ShellView.axaml` | Ana ekran yerleşimi |
| `src/Mulip.Desktop/ViewModels/ShellViewModel.cs` | Ana pencerenin durumu ve komutları |
| `src/Mulip.Desktop/Views/LibraryView.axaml` | Şarkı listesi ekranı |
| `src/Mulip.Desktop/ViewModels/LibraryViewModel.cs` | Ekleme, arama, filtre, sıralama ve görünüm |
| `src/Mulip.Desktop/ViewModels/SongListViewModel.cs` | Bütün sayfaların ortak şarkı listesi ve seçimi |
| `src/Mulip.Desktop/Services/SongActions.cs` | Güncelle, sil, listeye ve albüme ekle işlemleri |
| `src/Mulip.Application/Library/LibraryService.cs` | Kayıt, geri al ve yinele; işlemler `.Songs`, `.Profiles` ve `.Trash` dosyalarında |
| `src/Mulip.Application/Library/LibraryIndex.cs` | Bağlar ve hesaplanan albüm/sanatçı bilgileri |
| `src/Mulip.Application/Library/SongValidator.cs` | Girdi doğrulama |
| `src/Mulip.Application/Library/LibraryQueries.cs` | Arama, filtre ve sıralama |
| `src/Mulip.Application/Accounts/AccountService.cs` | Hesap listesi, oluşturma ve açma |
| `src/Mulip.Infrastructure/Accounts/AccountTransfer.cs` | Hesabı taşıma ve yeni anahtarla yeniden şifreleme |
| `src/Mulip.Application/Backup/LibraryMerge.cs` | Yedekle birleştirme kuralları |
| `src/Mulip.Infrastructure/Backup/AccountBackups.cs` | Yedek alma, açma ve geri yükleme |
| `src/Mulip.Application/Export/MusicExportService.cs` | Müziği dışa aktarma |
| `src/Mulip.Application/Import/ImportService.cs` | İçe aktarma oturumu, durdurma ve çökme kurtarma |
| `src/Mulip.Application/Playback/PlaybackService.cs` | Oynatmanın merkezî durumu |
| `src/Mulip.Infrastructure/Audio/PlaybackEngine.cs` | Ses karıştırma, geçiş ve EQ |
| `src/Mulip.Application/Listening/ListeningHistory.cs` | Dinleme geçmişi ve aylık dosyaları |
| `src/Mulip.Application/Listening/ListeningStatistics.cs` | İstatistik hesapları |
| `src/Mulip.Application/Mix/MixProfile.cs` | Smart Mix puanlaması |
| `src/Mulip.Application/Search/GlobalSearch.cs` | Bütün kütüphanede arama |
| `src/Mulip.Desktop/ViewModels/HomeViewModel.cs` | Ana ekran ve rafları |
| `src/Mulip.Desktop/Views/ChartView.cs` | Grafik çizimi |
| `src/Mulip.Infrastructure/Media/ReportRenderer.cs` | PDF ve PNG raporu |
| `src/Mulip.Core/Lyrics/LrcFormat.cs` | LRC okuma ve yazma |
| `src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs` | Söz yazma ve eşleme |
| `src/Mulip.Application/Library/LibraryService.Media.cs` | Söz, video ve Canvas kayıtları |
| `src/Mulip.Infrastructure/Media/VideoConverter.cs` | Videoyu MP4 yapma |
| `src/Mulip.Infrastructure/Videos/VideoPlayer.cs` | Görüntü ve sesi eşleme |
| `src/Mulip.Desktop/Services/SystemIntegration.cs` | Medya tuşları, tepsi ve uyku |
| `src/Mulip.Infrastructure/Media/AudioConverter.cs` | MP3/AAC'yi olduğu gibi alma, diğerlerini FLAC yapma ve doğrulama |
| `src/Mulip.Infrastructure/Security/KeyEnvelope.cs` | Parolayla korunan anahtar zarfı |
| `src/Mulip.Infrastructure/Accounts/AccountVault.cs` | Çökmeye dayanıklı şifreli dosyalar |
| `src/Mulip.Application/Demo/DemoSeed.cs`, `DemoExtras.cs` | Örnek şarkılar, sözler ve video |
| `src/Mulip.Infrastructure/Library/JsonLibraryRepository.cs` | `library.json` okuma ve yazma |
| `src/Mulip.Desktop/Styles/Tokens.axaml` | Renk, yazı, boşluk ve simge tanımları |
| `src/Mulip.Desktop/Resources/Strings*.resx` | Türkçe ve İngilizce metinler |
| `src/Mulip.Desktop/Resources/Guide.*.md` | Yardım sayfasındaki kılavuz |
| `src/Mulip.Desktop/Resources/Notes.*.md` | Hakkında sayfasındaki kısa sürüm notları |
| `Güncelleme Notları.md`, `src/Mulip.Desktop/Resources/Changes.en.md` | Uygulamada da açılan ayrıntılı sürüm notları |
| `src/Mulip.Desktop/Services/ThemeService.cs` | Renk, ölçek, yoğunluk ve yazı boyutunu uygular |
| `src/Mulip.Desktop/Services/NotificationService.cs` | Bildirimlerin gösterilmesi |
| `src/Mulip.Desktop/Services/WindowPlacement.cs` | Pencerenin yerini hatırlar |
| `src/Mulip.Infrastructure/Diagnostics/ErrorLog.cs` | Teknik hata günlüğü |
| `src/Mulip.Desktop/Services/AppInfo.cs` | GitHub bağlantısı ve iletişim adresi |
| `src/Mulip.Application/Preferences/PreferencesService.cs` | Tercihleri uygular ve kaydettirir |
| `src/Mulip.Infrastructure/Storage/AtomicFileWriter.cs` | Güvenli dosya yazma |

## Mulip'in lisansı ve katkı

Telif hakkı © 2026 KemilHoca. Tüm hakları saklıdır. Kişisel kullanım ücretsizdir; kaynak kodu görülebilir ve kendi kullanımınız için değiştirilebilir. Mulip'i dağıtmak, satmak veya kodunu başka bir projede kullanmak yazılı izin ister. Tam metin: [LICENSE](LICENSE).

Hata bildirmek, fikir veya kod önermek için: [CONTRIBUTING.md](CONTRIBUTING.md).

## Sürümler ve lisanslar

Hedef: .NET 10 (`net10.0`; Windows'ta masaüstü projeleri `net10.0-windows10.0.19041.0`), geliştirmede SDK 10.0.401. Sürümler `Directory.Packages.props` içinde sabittir.

| Paket | Sürüm | Lisans |
|---|---|---|
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | 12.2.2 | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | MIT |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT |
| NSec.Cryptography (libsodium ile) | 26.4.0 | MIT (libsodium: ISC) |
| System.Security.Cryptography.ProtectedData | 10.0.16 | MIT |
| z440.atl.core (Ude.NetStandard ile) | 7.23.0 | MIT (Ude: MPL 1.1) |
| SoundFlow (miniaudio ile) | 1.4.2 | MIT (miniaudio: MIT veya Unlicense) |
| SkiaSharp | 3.119.4 | MIT |
| FFmpeg (ayrı program) | n8.1.3-1018 | LGPL 3.0 |
| Avalonia.Headless.XUnit (test) | 12.2.2 | MIT |
| xunit.v3 (test) | 3.2.2 | Apache-2.0 |
| xunit.runner.visualstudio (test) | 3.1.5 | Apache-2.0 |
| Microsoft.NET.Test.Sdk (test) | 18.13.0 | MIT |

`Avalonia.Headless.XUnit` 12.2.2, xUnit v3'ün 4.0 altındaki sürümlerini istediği için xUnit 3.2.2'de tutulur.

Bütün bileşenler ve dağıtım öncesi yapılacaklar: [docs/licenses/THIRD_PARTY.md](docs/licenses/THIRD_PARTY.md).

Yazı tipi: [Plus Jakarta Sans](https://github.com/tokotype/PlusJakartaSans), SIL Open Font License 1.1 (`src/Mulip.Desktop/Assets/Fonts/OFL.txt`).
