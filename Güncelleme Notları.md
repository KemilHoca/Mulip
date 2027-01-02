# Güncelleme Notları

Mulip'in sürümlerinde kullanıcı için neyin değiştiğini ayrıntılı anlatır. En yeni sürüm en üsttedir. Sürüm numarası ve son iki sürümün kısa özeti uygulamada **Hakkında** sayfasında yazar.

Mulip kendini güncellemez. Yeni sürümü GitHub sayfasından indirip eskisinin üzerine kurarsınız; hesaplarınız ve demo verileriniz yerinde kalır.

**Sürümler:** [1.1.2](#112-hazırlanıyor) · [1.1.1](#111-2-ocak-2027) · [1.0.1](#101-24-aralık-2026) · [1.0.0](#100-24-aralık-2026) · [0.12.0](#0120-18-aralık-2026)

## 1.1.2 (hazırlanıyor)

### Yeni özellik: Beni hatırla

- Parola ekranında **Beni hatırla** kutusunu işaretlerseniz hesap, uygulama veya bilgisayar kapansa da parola sormadan açılır. Hem şifreli hesapta hem parolalı şifresiz hesapta çalışır. Kutu işaretsiz gelir; işaretlemezseniz hiçbir şey değişmez.
- Hesap listesinde **Aç** düğmesinin solundaki kilit simgesine basınca hesap kilitlenir ve bir sonraki açılışta mutlaka parola sorar. Kilitlemeden önce bir uyarı çıkar; **Tekrar gösterme** ile kapatabilir, **Ayarlar > Güvenlik** bölümündeki **Hesabı kilitlemeden önce sor** kutusuyla geri açabilirsiniz. Halkası açık kilit, hesabın şu an parolasız açılacağını gösterir.
- Ayarlar > Güvenlik bölümünden kapatılır. Ana parolayı değiştirince, cihazın yetkisini kaldırınca veya ana şifreleme anahtarını yenileyince parola yeniden sorulur.
- Parolanız hiçbir yere yazılmaz. Hesabı açan anahtar işletim sisteminin güvenli deposunda durur; hesap klasörüne ve yedeğe girmez.
- **Dikkat:** Kutu işaretliyken bilgisayarınızdaki oturumu kullanan herkes hesabınızı açabilir. Ortak bilgisayarda işaretlemeyin.

### Değişiklikler

- Sol alttaki kilit düğmesi artık **Hesaptan çık** düğmesidir ve hesabı kilitlemez. Mulip açık kaldıkça hesap listeden parolasız yeniden açılır. Kilitlemek için listedeki kilit simgesine basın; hesaptan çıktıktan sonra Mulip kapanırsa hesap kendiliğinden kilitlenir.
- Sanatçı sayfasında şarkılar eklenme tarihine, ada, albüme, yayın tarihine, süreye veya dinlenme sayısına göre sıralanabilir.
- Şarkı listelerinde sıralama değişince liste başa döner.
- **Çalma listesine ekle** menüsünde, seçtiğiniz şarkıların zaten bulunduğu listeler işaretlidir. Böyle bir listeye yeniden eklemek isterseniz "zaten listede" uyarısı çıkar.

### Düzeltmeler

- Mulip, sayfalar arasında gezdikçe giderek daha çok bellek (RAM) kullanıyordu; kapanan sayfalar artık bellekten silinir.
- Yumuşak geçiş açıkken şarkının yavaşça kısılan son notaları atlanabiliyor ve geçiş erken başlıyordu. Artık yalnız duyulmayan sessizlik atlanır.
- Açılış animasyonu bitmeden arkadaki ekranın yazısı belli belirsiz görünüyordu.

## 1.1.1 (2 Ocak 2027)

### Yeni özellik: Şifreli hesaplarda müzik ve video

Şifreli hesaplar artık şifresiz hesapların yaptığı her şeyi yapar. Müzik, video ve Canvas diske hiçbir zaman şifresiz yazılmaz.

**Ekleme ve oynatma**
- Şifreli hesaba müzik ve video eklenir, oynatılır, ileri sarılır ve dışa aktarılır. Dışa aktarılan dosya şifresizdir.
- Yeni hesap ekranında **Hesabı şifrele** kutusu yeniden işaretli gelir.
- Şifresiz hesaptaki müzik şifreli hesaba dönüştürülmez; dosyaları yeniden içe aktarın.

**Yedek ve hesap işlemleri**
- `.mylibrary` yedeği müzik ve videoları da taşır. Eski yedekler açılmaya devam eder.
- Birleştirme, hesap klasörünü taşıma, silme ve bütünlük kontrolü müzik ve videoyu da kapsar.
- Ana şifreleme anahtarını yenilemek müzikleri de yeniden şifreler. Büyük kütüphanede uzun sürer ve hesabın boyu kadar boş yer gerekir.

**Bilmeniz gerekenler**
- Eklediğiniz müzik ve videoların asıl dosyalarını silmeyin.
- Şifreli hesaba ilk müzik veya video eklenince hesap yeni biçime geçer. Mulip 1.0.1 ve daha eski sürümler bu hesabı ve yedeğini açmaz. Ekran bunu eklemeden önce söyler.
- Parola, yedekleme parolası ve kurtarma anahtarının üçü de kaybolursa müzikler geri getirilemez.
- Hesap açıkken bilgisayarı ele geçiren biri çalan müziği okuyabilir. Dosya sayısı, yaklaşık boyutları ve tarihleri görünür.

### Değişiklikler

- Boş bir yere tıklayınca listedeki seçim kalkar. Düğmelere, yazı alanlarına ve oynatıcı çubuğuna tıklamak seçimi bırakmaz.
- Albüm sayfasında şarkılar ada, sanatçıya, süreye veya eklenme tarihine göre sıralanabilir. Albümün kendi sırası saklı kalır.
- Tam ekran oynatıcıda fare 3 saniye durunca imleç gizlenir, oynayınca geri gelir. Ayarlar > Oynatıcı bölümünden kapatılabilir.
- Ayarlar > Oynatıcı bölümüne **Tam ekran oynatıcıya izin ver** ayarı geldi. Kapatırsanız oynatıcı bütün ekranı değil, yalnız Mulip penceresini kaplar.
- Tam ekran oynatıcının sağ üstündeki çarpı kalktı; sol altta, uyku zamanlayıcısının yanındaki düğmeyle çıkılır. Esc de çalışır.
- **Ses düzeyi eşitleme** kapalı başlar. Bu ayarı hiç değiştirmediyseniz mevcut hesabınızda da kapanır; Ayarlar > Oynatıcı bölümünden açabilirsiniz.
- Eklenen büyük görseller uzun kenarı 1200 piksel olacak kadar küçültülür ve daha az yer kaplar. Asıl dosyanıza ve daha önce eklediklerinize dokunulmaz.
- Uygulama simgesi, büyütülmüş ekranlarda daha net görünmesi için ek boylarda çizilir.

### Düzeltmeler

- Görev çubuğundaki simge kurulu Mulip'te seçilen renge uymuyordu. Windows'ta Mulip'i görev çubuğuna daha önce sabitlediyseniz ikinci bir simge çıkabilir; eskisini kaldırıp yeniden sabitleyin.
- Orta fare tuşuyla kaydırma kesik kesik ilerliyordu; daha akıcı oldu.
- Ekran okuyucu şarkı listelerinde şarkının adı yerine uzun bir teknik metin okuyordu; artık şarkının ve sanatçının adını okur.
- Video donanımı olmayan Mac'lerde video eklenemiyordu; artık video işlemciyle dönüştürülür. Bu daha uzun sürer.
- Ayarlar, hesaplarda sayfanın ortasından açılıyordu; artık en üstten açılır.
- Yedek alınırken hesabın diski çıkarsa eksik yedek başarılı görünebiliyordu. Artık yedek başarısız olur. Bu kusur 1.0.1'in şifresiz hesaplarında da vardı.
- Müzik artık hesabın kendi klasörüne dışa aktarılamaz.

## 1.0.1 (24 Aralık 2026)

### Düzeltmeler

- Mac'te Demo veya bir hesap açılırken Mulip kapanıyordu; düzeltildi.
- Açılış ekranı bütün hesapların şifreli olduğunu söylüyordu; yazı düzeltildi.

## 1.0.0 (24 Aralık 2026)

### Yeni özellik: Şifresiz hesaplar

0.12.0'da bütün gerçek hesaplar şifreliydi ve içlerine müzik eklenemiyordu; müzik yalnız Demo'da çalıyordu. Artık isterseniz şifresiz bir hesap açıp kendi müziğinizi ve videolarınızı orada tutabilirsiniz.

**Hesap oluşturma**
- Yeni hesap ekranında **Hesabı şifrele** kutusu var. Şifreli hesaplara henüz müzik eklenemediği için kutu şimdilik işaretsiz gelir.
- Kutuyu işaretlerseniz ekran, şifreli hesaba şimdilik şarkı ve video ekleyemeyeceğinizi yazar.
- Hesap listesinde şifresiz hesabın yanında klasör simgesi ve **Şifresiz** etiketi bulunur.
- Hesap listesinde her hesabın solunda profil resmi durur. Fotoğrafı olmayan ve şifreli hesaplarda adın baş harfi görünür.

**Müzik ve video**
- Şifresiz hesapta müzik ve video ekleme, oynatma ve dışa aktarma çalışır.
- Şifreli hesaplara müzik ve video henüz eklenemez; bu, sonraki sürüm için hazırlanıyor.

**Parola ve güvenlik sorusu**
- Parola isteğe bağlıdır. Yalnız Mulip'te hesabı açarken sorulur, dosyaları şifrelemez.
- Parola koyarsanız bir güvenlik sorusu ve cevabı da yazarsınız. Parolanızı unutursanız **Parolamı unuttum** deyip soruyu cevaplayarak yeni parola koyabilir veya parolayı kaldırabilirsiniz.
- Parola ve cevap düz metin olarak saklanmaz.
- Parolayı ve güvenlik sorusunu sonradan Ayarlar'dan ekleyebilir, değiştirebilir veya kaldırabilirsiniz.

**Yedekleme**
- Hesap; müzik, video ve kapaklarla birlikte tek bir `.mylibrary-open` dosyasına yedeklenir. Yedek parolasızdır, ekran bunu önceden söyler.
- Yedeği başka bir bilgisayarda geri yükleyebilir veya başka bir şifresiz hesapla birleştirebilirsiniz.
- Yedekteki her dosya denetlenir; bozulmuş yedek kabul edilmez.
- Birleştirme yarıda kesilirse hesap ya eski ya da yeni hâliyle bütün kalır.

**Şifreli hesaplardan ayrım**
- Şifreli ve şifresiz hesap birbirine dönüştürülemez ve birleştirilemez.
- Şifreli hesapların saklama ve yedekleme biçimi değişmedi.

### Yeni özellik: MP3 ve AAC olduğu gibi saklanır

- Eklediğiniz MP3 ve AAC (M4A) şarkılar artık FLAC'a çevrilmez. Ses aynı kalır ve dosya büyümez; önceden kopya yaklaşık dört kat büyük oluyordu.
- WAV, FLAC, OGG, WMA ve diğer biçimler yine FLAC olarak saklanır.
- Mulip her kopyanın sesini kaynakla karşılaştırır. Birebir aynı değilse o şarkıyı FLAC olarak saklar.
- MP3 veya M4A olarak saklanan bir şarkıyı aynı biçimde dışa aktarırsanız sesi yeniden sıkıştırılmaz.
- Önceden eklediğiniz şarkılara dokunulmaz; iki tür aynı kütüphanede birlikte çalışır.

### Yeni özellik: Daha kolay müzik ekleme

- İçe aktarırken sanatçı, konuk sanatçı, albüm ve türü kütüphanenizdeki listeden seçebilirsiniz. Yazdıkça liste süzülür; kutudaki ok bütün listeyi açar. Yeni ad da yazabilirsiniz.
- Aynı ok; şarkı, sanatçı ve video düzenleme formlarında da var.
- Bir video dosyası seçerseniz yalnız sesi şarkı olarak eklenir. Video dosyanız değişmez. Klasör seçtiğinizde içindeki videolar atlanır.
- Dosyaları İçe Aktar sayfasının her yerine bırakabilirsiniz.
- Dosyadaki yaygın tür adları hazır türlere bağlanır. Örneğin "Hip-Hop/Rap" ayrı bir tür açmaz, **Hip Hop** olur.

### Yeni özellik: Şarkı sayfası

- Şarkının adına tıklayınca (veya sağ tık > **Şarkı bilgileri**) şarkının kendi sayfası açılır. Şarkı adına listeden, karttan, geçmişten, sağ panelden, alt çubuktan ve tam ekrandan tıklanabilir.
- Kaç kez dinlediğiniz, toplam dinleme süreniz ve son dinlemeniz görünür.
- Sanatçı, albüm, tür, tarih, süre ve dosya biçimi gibi bütün bilgiler aynı sayfadadır.
- Oynatma, favoriye ekleme, güncelleme, söz düzenleme, listeye veya albüme ekleme, dışa aktarma ve silme de buradan yapılır.

### Yeni özellik: Gezinme

- Her sayfanın sol üstünde önceki ve sonraki sayfa düğmeleri (‹ ›) var. Farenin yan tuşları ve **Alt + Sol/Sağ** da aynı işi yapar.
- Listelerde, kartlarda, geçmişte ve oynatıcıda sanatçı veya albüm adına tıklayınca o sayfa açılır.
- İstatistiklerde sanatçı ve albüme tıklayınca sayfası açılır, şarkıya tıklayınca şarkı çalar, türe tıklayınca o türün şarkıları listelenir.
- Şarkı listelerinin başlığındaki ince çizgiyi sürükleyince iki yanındaki sütunlardan biri genişler, öteki daralır. Çift tıklayınca sütunlar eski hâline döner. Ayar bütün listelerde geçerlidir ve saklanır.
- Çalma listesinde her şarkının ne zaman eklendiği yazar: bir haftaya kadar "3 gün önce" gibi, daha eskiyse tarih olarak.

### Yeni özellik: Kuyruk ve oynatıcı

**Kuyruk**
- Çalan şarkı en üstte durur. Çalınan şarkı sola kayarak listeden çıkar, önceki şarkıya dönünce geri gelir.
- Bir şarkıya **tek tıklayınca** o şarkıya geçilir.
- Kuyruk sağ paneldeki **Kuyruk** sekmesindedir; alt çubuktaki ayrı düğme kalktı.
- Karıştırma açıkken **Yeniden karıştır**, Smart Mix açıkken **Yeniden oluştur** düğmesi sıradakileri yeniler.

**Oynatıcı**
- Sağ panelde şarkının nereden çalındığı yazar (örneğin Favoriler veya bir liste). Tıklayınca o liste, şarkının satırında açılır.
- Çalan şarkının kapağında hareketli hoparlör durur. Üstüne basınca şarkı duraklar, yeniden basınca sürer. Çalan liste, albüm ve sanatçının kapağında da aynı hoparlör var.
- **Ayarlar > Oynatıcı > Stereo ses** kapatılırsa sol ve sağ kanal birleşir; tek kulaklıkla dinleyenler içindir.
- Tam ekranda kuyruk düğmesi en sola, favori düğmesi karıştırmanın soluna taşındı; ses, tekrar ile Canvas düğmelerinin ortasında durur.
- Şarkı sözlerinin simgesi mikrofon yerine satırlar ve nota oldu.

### Yeni özellik: Görünüm

**Logo ve açılış**
- Yeni logo: birbirine geçen üç halkanın ortasında oynat üçgeni. Rengi seçtiğiniz vurgu rengine uyar.
- Uygulama simgesinin zemini yoktur; üçgenin içi ve halkaların arası saydamdır.
- Açılışta kısa bir animasyon oynar. Tıklayınca veya bir tuşa basınca geçilir.

**Renkler**
- Açılış ekranının altındaki **Ana Renk Paleti** düğmesinde tema, hazır renkler, kaydedilenler ve özel renk bulunur. Özel renk seçerken bütün ekran anında değişir.
- **Rengi kaydet** ile en çok 12 özel renk saklanır. Bu renkler bütün hesaplarda ortaktır; sağ tıklayınca silinir.
- Açılış ekranında seçilen renk ana renktir; yeni hesap bu renkle açılır. Var olan hesapta **Ana rengi kullan** aynı rengi uygular.

**Pencere ve kaydırma**
- Windows'ta üstteki pencere çubuğu kalktı; sayfa en üste kadar uzanır. Pencereyi üstteki boşluktan tutup taşıyabilirsiniz.
- Kaydırma çubukları ince ve yuvarlak uçludur; üzerine gelince kalınlaşır.

**Animasyonlar**
- Sağ panelde sekme değişince içerik, seçilen sekmenin yönünden kayarak gelir.
- Tam ekrandaki kuyruk ve sözler panelleri yumuşakça açılıp kapanır.
- Şarkıyı favoriye ekleyince kalbin içi dolar ve küçük kalpler yukarı süzülür.
- **Hareketi azalt** ayarı açıksa bunların hiçbiri oynamaz.

### Yeni özellik: Klavyeyle kullanım

- Mulip artık baştan sona klavyeyle kullanılabilir. Bütün tuşlar **Yardım > Klavye kısayolları** bölümündedir.
- Tam ekranda tek tuş yeter: **← →** sarar, **↑ ↓** sesi değiştirir, **N** ve **P** şarkı değiştirir, **F** favoriye ekler, **S** karıştırır, **R** tekrarlar, **M** sesi kapatır, **L** sözleri, **Q** kuyruğu, **C** Canvas'ı, **Z** uyku zamanlayıcısını açar.
- **Alt+0…9** sesi doğrudan ayarlar: 0 kapatır, 9 sonuna kadar açar, aradakiler eşit aralıklıdır.
- Sayfalarda **Ctrl+← →** şarkı değiştirir, **Shift+← →** sarar, **Ctrl+↑ ↓** sesi değiştirir.
- **Alt+↑ ↓** sol menüdeki sayfalar arasında gezer, **Ctrl+1…9** sayfayı doğrudan açar, **F6** menü, sayfa, sağ panel ve oynatıcı arasında geçer.
- Listede **F2** düzenler, **Shift+Enter** sıradaki yapar, **Ctrl+Enter** kuyruğa ekler, **Shift+F10** sağ tık menüsünü açar.

### Yeni özellik: Ayarlar ve Hakkında

- **Ayarlar** sayfasının sağında bölüm adları durur. Bulunduğunuz bölüm vurgulanır, ada tıklayınca oraya gidilir. Pencere darsa gizlenir.
- **Ayarlar > Kullanılan alan** şarkıların, videoların, görsellerin ve toplamın diskte kapladığı yeri gösterir.
- Menüde Yardım'ın altına **Hakkında** sayfası eklendi: sürüm, son iki sürümün notları, Mulip'in lisans durumu ve kullanılan bileşenlerin lisansları.
- Hakkında sayfasındaki **Daha fazla detay görüntüle** düğmesi bu listeyi açar; sürümü seçip o sürümde değişen her şeyi okuyabilirsiniz.
- Tepsi simgesinin sağ tık menüsünde **X ile tepsiye küçült** işareti var. Kaldırınca ayar kapanır ve pencere açılır.
- Windows kurulum programı Mulip'in renklerini ve logosunu kullanır; metinleri sadeleşti.

### Değişen davranış

- Listede ve kuyrukta klavyeyle sıralama **Alt + ok** yerine **Ctrl+Shift + ok** ile yapılır.
- Arama kutusu, sözlerde aramak için en az iki kelime gerektiğini yazar.
- Uygulama açılınca her zaman hesap listesi gelir. Hesaptan çıkınca da parola ekranı yerine bu liste açılır.
- Uygulamayı normal kapattıysanız listeden seçtiğiniz son şifreli hesap parola sorulmadan açılır.
- Pencerenin **X** düğmesi Mulip'i kapatmaz, sistem tepsisine küçültür. Tepsinin yanında 2 saniyelik bir bildirim çıkar. Ayarlar'dan veya tepsi menüsünden kapatılabilir.
- Bildirimler oynatıcının hemen üstünde, yarı saydam çıkar. Bilgi ve uyarılar 2 saniye sonra kaybolur, hatalar siz kapatana kadar kalır.
- **Boşluk** her yerde oynatır ve duraklatır; seçili düğmeye basmaz. Düğmelere **Enter** ile basılır.
- Dinleme geçmişinden silme, Smart Mix'te öneri gizleme ve Smart Mix'i sıfırlama **Ctrl+Z** ile geri alınır, **Ctrl+Y** ile yinelenir.
- Açılış ekranında seçtiğiniz dil bütün hesaplarda geçerli olur. Hesabın içinden değiştirdiğiniz dil yalnız o hesapta kalır.
- Düğmelerin adını gösteren ipuçları biraz daha geç açılır; açıkken de düğmeye tıklanabilir.

### Düzeltilen hatalar

**Pencere ve sayfalar**
- Büyütülmüş pencere, hesap veya Demo açılırken küçülüp yeniden büyüyordu; artık olduğu gibi kalıyor.
- Ana Ekran'a her dönüşte yaklaşık yarım saniye bekleniyordu; artık hemen açılıyor.
- Büyütülmüş pencere küçültülünce bazen ekrandan taşıyordu.
- Hesap daha yüklenirken uygulama kapatılırsa hata verebiliyordu.
- Büyük kütüphanede bazı sayfaların geçiş animasyonu görünmüyordu.
- Sayfaların altında, oynatıcının üstünde boş bir şerit kalıyordu.
- Ana Ekran'da kapaktan gelen renk keskin bir çizgiyle bitiyor, kaydırma çubuğu kartların yazısını örtüyordu.
- Açık temada bazı yerler seçilen renk yerine yeşil kalıyordu.

**Oynatıcı ve kuyruk**
- Kuyrukta klavyeyle sıralarken şarkı yalnız bir kez taşınıyordu; artık her basışta taşınır.
- Şarkı düzenlenince veya kitaplık yenilenince klavye listedeki yerini kaybediyordu; artık aynı satırdan devam eder.
- Şarkı çalarken animasyonlar ve tam ekrandaki sözler yaklaşık 2 saniyede bir takılıyordu.
- Yumuşak geçiş, şarkı kendiliğinden bitince duyulmuyordu. Artık sesin gerçekten bittiği yere göre başlar.
- Kuyruğun en üstündeyken önceki şarkıya dönünce liste aşağıda kalıyordu.
- Kuyruktan şarkı seçilince satırlar titriyor, sürüklerken bazen yerine zıplıyordu.

**Tam ekran**
- Pencere daralınca önce kapak küçülüyordu; artık önce sözler ve sıra paneli daralır.
- Sözler paneli çok geniş, kuyruk çok dardı; artık ikisi aynı genişlikte.
- Bildirim gelince kapak yukarı kayıyordu; imleç üste gelince gri bir şerit çıkıyordu.

**Dosyalar**
- Büyük kapaklı bir şarkı WMA olarak dışa aktarılınca bazı programlar süresini yanlış gösteriyordu.
- Müzik veya video dönüştürme iptal edilince geride bazen geçici dosya kalıyordu.

### Bilmeniz gerekenler

- Bu sürümle değiştirilen kütüphane ve yeni şifresiz yedekler 0.12.0 ile açılmaz. Eski kütüphaneler ve yedekler bu sürümde açılır.
- Şifresiz bir hesabı 0.12.0 ile açmayın. Eski sürüm onu şifreli sanıp parola ister ve hesabı kullanılamaz duruma getirebilir.
- Önemli verinin tek kopyasını Mulip'te tutmayın.
- Paketler imzasızdır; Windows ve macOS ilk açılışta uyarı verir.
- macOS sürümü gerçek bir Mac'te denenmedi.

## 0.12.0 (18 Aralık 2026)

İlk kurulum paketi; yalnız deneme için yapıldı.

### Kütüphane

- Şarkı ekleme, güncelleme ve onaylı silme; sanatçı, albüm, çalma listesi ve favori sayfaları
- Türkçe karaktere duyarsız arama (`sarki` yazınca `Şarkı` bulunur) ve birleşik filtreler
- Çoklu seçim, toplu düzenleme ve sürükleyerek sıralama
- 48 hazır tür ve kendi türleriniz
- Çöp Kutusu; son 20 işlem için geri al ve yinele

### Hesaplar ve yedekleme

- Parolayla korunan şifreli hesaplar, kurtarma anahtarı ve parolasız Demo
- Şifreli `.mylibrary` yedeği, geri yükleme ve ön izlemeli birleştirme
- Hesap klasörünü taşıma, ana şifreleme anahtarını yenileme ve hesabı silme

### Müzik, söz ve video (yalnız Demo'da)

- MP3, WAV, FLAC, M4A, OGG ve WMA içe aktarma; yarım kalan aktarmaya devam etme
- Kuyruk, karıştırma, tekrar, tam ekran, EQ, yumuşak geçiş, ses düzeyi eşitleme ve uyku zamanlayıcısı
- Çalarken eşlenebilen şarkı sözleri, TXT ve LRC desteği
- Video oynatma, küçük pencere ve tam ekranda dönen Canvas
- Müziği MP3, WAV, FLAC, M4A, OGG veya WMA olarak dışa aktarma

### İstatistik ve öneriler

- Dinleme geçmişi, düzenlenebilir grafikler, hedefler ve yıl özeti
- İstatistikleri PDF, PNG, CSV veya JSON olarak dışa aktarma
- Smart Mix: nedenini yazan, internetsiz öneriler

### Görünüm ve yardım

- Koyu, açık ve sistem teması; vurgu rengi, arayüz ölçeği, yazı boyutu ve yüksek kontrast
- Türkçe ve İngilizce arayüz
- İnternetsiz kılavuz, yardım balonları ve hata raporları
