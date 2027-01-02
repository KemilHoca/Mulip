# Sunum Sonrası Değişiklikler

Bu dosya, son Windows kurulum paketinden (`Mulip-0.12.0-windows-x64-kurulum.exe`, 18 Aralık 2026) sonra eklenenleri listeler. Buradaki yenilikler o .exe dosyasında **yoktur**; kaynak koddadır ve `dotnet run --project src/Mulip.Desktop` ile denenebilir.

## Yeni özellik: Şifreli hesaplarda müzik ve video

- Şifreli hesaplara artık müzik, video ve Canvas eklenir; oynatma, ileri sarma, dışa aktarma, yedekleme, birleştirme, taşıma ve silme çalışır.
- Müzik ve video diske hiçbir zaman şifresiz yazılmaz. Google'ın yayımlanmış Tink biçimi (AES-256-GCM) kullanılır; dosya parça parça bellekte çözülür.
- İlk müzik eklenince hesap yeni biçime geçer ve eski sürümler onu açmaz. Ekran bunu önceden söyler.
- Ekran, eklenen müzik ve videoların asıl dosyalarının silinmemesi gerektiğini yazar.
- 1.1.1 sürümüyle geldi.
- Düzeltme: yedek alınırken hesabın diski çıkarsa eksik yedek başarılı görünmez, işlem başarısız olur.

## 1.1.2'deki değişiklikler (hazırlanıyor)

- Yeni: parola ekranına "Beni hatırla" kutusu geldi. İşaretlenirse hesap, bilgisayar yeniden başlasa da parola sormaz. Anahtar işletim sisteminin güvenli deposunda durur, parola yazılmaz.
- Yeni: sol alttaki düğme hesabı kilitlemeden çıkar; Mulip açık kaldıkça parola yeniden sorulmaz. Kilitlemek için hesap listesindeki kilit simgesi kullanılır; önce bir uyarı çıkar.
- Düzeltme: sayfalar arasında gezdikçe artan bellek (RAM) kullanımı durduruldu. Aynı gezinme denemesinde uygulamanın bellekte tuttuğu veri 228 MB yerine 70 MB oldu.
- Sanatçı sayfasında şarkılar sıralanabilir; sıralama değişince listeler başa döner.
- Çalma listesine ekleme menüsünde şarkının zaten bulunduğu listeler işaretlidir; yeniden eklenirse uyarı çıkar.
- Düzeltme: yumuşak geçiş şarkının kısılan son notalarını atlamaz; açılış animasyonunda arkadaki yazı görünmez.

## 1.1.1'deki küçük değişiklikler

- Boş yere tıklayınca listedeki seçim kalkar; albüm sayfasında şarkılar sıralanabilir; tam ekranda duran imleç gizlenir (Ayarlar'dan kapatılabilir).
- Ayarlar'a "Tam ekran oynatıcıya izin ver" geldi; kapatılınca oynatıcı yalnız pencereyi kaplar. Tam ekrandan sol alttaki düğmeyle çıkılır.
- Ses düzeyi eşitleme kapalı başlar. Eklenen büyük görseller en fazla 1200 piksele küçültülür.
- Düzeltme: görev çubuğu simgesi seçilen renge uyar ve daha nettir, orta tuşla kaydırma daha akıcıdır, Ayarlar en üstten açılır.
- Düzeltme: ekran okuyucu şarkı listelerinde şarkının ve sanatçının adını okur; video donanımı olmayan Mac'lerde de video eklenebilmesi için işlemciyle dönüştürme açıldı.

## Yeni özellik: Şifresiz hesaplar

Önceden bütün gerçek hesaplar şifreliydi ve içlerine müzik eklenemiyordu. Artık kullanıcı isterse şifresiz bir hesap açıp kendi müziğini ve videolarını orada tutabilir.

**Hesap oluşturma**
- Yeni hesap ekranına **Hesabı şifrele** kutusu eklendi. Kutu işaretli gelir; işareti kaldırılırsa hesap şifresiz olur.
- Hesap listesinde her hesabın solunda profil resmi durur. Fotoğrafı olmayan ve şifreli hesaplarda adın baş harfi görünür.

**Müzik ve video**
- Şifresiz hesapta müzik ve video içe aktarma, oynatma ve dışa aktarma çalışır.

**Parola ve güvenlik sorusu**
- Şifresiz hesapta parola isteğe bağlıdır. Yalnız Mulip'te hesabı açarken sorulur, dosyaları şifrelemez.
- Parola koyan kişi bir güvenlik sorusu ve cevabı da yazar. **Parolamı unuttum** deyip soruyu doğru cevaplayan, yeni parola koyabilir veya parolayı kaldırabilir.
- Parola ve cevap düz metin olarak saklanmaz.
- Ayarlar'dan parola konur, değiştirilir veya kaldırılır; güvenlik sorusu değiştirilir.

**Yedekleme**
- Şifresiz hesap, müzik ve videolarla birlikte tek bir `.mylibrary-open` dosyasına yedeklenir. Bu yedek parolasızdır ve ekran bunu önceden söyler.
- Yedek geri yüklenebilir veya başka bir şifresiz hesapla birleştirilebilir.
- Yedekteki her dosya denetlenir; bozulmuş yedek kabul edilmez.
- Birleştirme yarıda kesilirse hesap ya eski ya da yeni hâliyle bütün kalır.

**Şifreli hesaplardan ayrım**
- Şifreli ve şifresiz hesap birbirine dönüştürülemez ve birleştirilemez. Ekran nedenini yazar.

## Yeni özellik: İçe aktarırken listeden seçme ve videodan ses alma

- İçe aktarma ekranında sanatçı, konuk sanatçı, albüm ve tür artık kütüphaneden seçilebilir. Yazdıkça liste süzülür; kutudaki ok bütün listeyi açar. Yeni ad da yazılabilir.
- Aynı ok, şarkı, sanatçı ve video düzenleme formlarındaki kutulara da eklendi.
- Bir video dosyası seçilirse yalnız sesi şarkı olarak eklenir. Video dosyası değişmez. Klasör seçilince içindeki videolar atlanır.

## Yeni özellik: MP3 ve AAC olduğu gibi saklanır

- Eklenen MP3 ve AAC (M4A) şarkılar artık FLAC'a çevrilmez. Ses aynı kalır ve dosya büyümez; önceden kopya yaklaşık dört kat büyük oluyordu.
- WAV, FLAC, OGG, WMA ve diğerleri yine FLAC olarak saklanır.
- Mulip her kopyanın sesini kaynakla karşılaştırır. Birebir aynı değilse o şarkıyı FLAC olarak saklar.
- Önceden eklenen şarkılara dokunulmaz; ikisi aynı kütüphanede birlikte çalışır.
- MP3 veya M4A olarak saklanan bir şarkı aynı biçimde dışa aktarılırsa sesi yeniden sıkıştırılmaz.
- Düzeltme: büyük kapaklı bir şarkı WMA olarak dışa aktarılınca bazı programlar süresini yanlış gösteriyordu.

## Yeni özellik: Şarkı sayfası

- Şarkının adına tıklayınca (veya sağ tık > **Şarkı bilgileri**) şarkının kendi sayfası açılır.
- Şarkı adına listeden, karttan, geçmişten, sağ panelden, alt çubuktan ve tam ekrandan tıklanabilir.
- Kaç kez dinlendiği, toplam dinleme süresi ve son dinleme görünür. Sanatçı, albüm, tür, tarih, süre ve dosya biçimi gibi bütün bilgiler aynı sayfadadır.
- Oynatma, favoriye ekleme, güncelleme, söz düzenleme, listeye veya albüme ekleme, dışa aktarma ve silme de buradan yapılır.

## Yeni özellik: Hakkında sayfası ve Ayarlar'da bölüm adları

- Sol menüde Yardım'ın altına **Hakkında** sayfası eklendi: sürüm, lisanslar, son iki sürümün notları ve **Built by KemilHoca**. **Daha fazla detay görüntüle** düğmesi, sürüm seçerek bütün değişikliklerin okunduğu ayrıntılı ekranı açar.
- **Ayarlar** sayfasının sağında bölüm adları durur. Bulunduğunuz bölüm vurgulanır, ada tıklayınca oraya gidilir. Pencere darsa gizlenir.
- Tepsi simgesinin sağ tık menüsünde **X ile tepsiye küçült** işareti var. Kaldırınca ayar kapanır ve pencere açılır.

## Yeni özellik: Gezinme ve kuyruk

- Her sayfanın sol üstünde önceki ve sonraki sayfa düğmeleri (‹ ›) var. Farenin yan tuşları ve **Alt + Sol/Sağ** da aynı işi yapar. Albüm ve sanatçı sayfalarındaki ayrı geri düğmesi kalktı. Düğmeler zeminsizdir; Ana Ekran'ın renkleri arkalarına kadar uzanır.
- Şarkı listelerinin başlığındaki sütun aralarında ince çizgi var. Çizgiyi sürükleyince iki yanındaki sütunlardan biri genişler, öteki daralır; çift tıklayınca sütunlar eski hâline döner. Ayar bütün listelerde geçerli ve saklanır.
- Sol alttaki geri al ve yinele düğmeleri, sayfa okuyla karışmasın diye kıvrık ok simgesi aldı.
- Listelerde, kartlarda, geçmişte ve oynatıcıda sanatçı veya albüm adına tıklayınca o sayfa açılır.
- Sağ panelde şarkının nereden çalındığı yazar (örneğin Favoriler veya bir liste). Tıklayınca o liste, şarkının satırında açılır.
- Çalan şarkı kuyruğun en üstünde durur. Çalınan şarkı sola kayarak listeden çıkar, önceki şarkıya dönünce geri gelir.
- Kuyrukta bir şarkıya **tek tıklayınca** o şarkıya geçilir. Alt çubuktaki kuyruk düğmesi kalktı; kuyruk sağ paneldeki **Kuyruk** sekmesindedir.
- Karıştırma açıkken kuyrukta **Yeniden karıştır**, Smart Mix açıkken **Yeniden oluştur** düğmesi bulunur.
- Çalan şarkının kapağında oynat üçgeni yerine hareketli hoparlör durur. Üstüne basınca şarkı duraklar ve hoparlörün yerine oynat simgesi gelir; yeniden basınca sürer. Çalan liste, albüm veya sanatçının kartında ve sayfasının kapağında da aynı hoparlör var.
- Çalma listesinde her şarkının listeye ne zaman eklendiği görünür: bir haftaya kadar "10 saniye önce", "3 gün önce" gibi, daha eskiyse tarih. Albümü olmayan şarkının Albüm sütununda kendi adı yazar.
- **Ayarlar > Oynatıcı** bölümüne **Stereo ses** kutusu eklendi. Kapatınca sol ve sağ kanal birleşir; tek kulaklıkla dinleyenler içindir.
- Tam ekranda kuyruk düğmesi en sola, favori düğmesi karıştırmanın soluna taşındı; ses, tekrar ile Canvas düğmelerinin ortasında durur.
- Şarkı sözlerinin simgesi mikrofon yerine satırlar ve nota oldu.

## Yeni özellik: Klavyeyle kullanım

- Mulip artık baştan sona klavyeyle kullanılabilir. Bütün tuşlar **Yardım > Klavye kısayolları** bölümündedir.
- Tam ekranda tek tuş yeter: oklar sarar ve sesi değiştirir; **N/P** şarkı, **F** favori, **S** karıştırma, **R** tekrar, **M** sessiz, **L** sözler, **Q** kuyruk, **C** Canvas, **Z** uyku zamanlayıcısı.
- **Alt+0…9** sesi doğrudan ayarlar. Sayfalarda **Ctrl+← →** şarkı değiştirir, **Shift+← →** sarar, **Ctrl+↑ ↓** sesi değiştirir.
- **Alt+↑ ↓** sol menüdeki sayfalar arasında gezer, **F6** menü, sayfa, sağ panel ve oynatıcı arasında geçer. Listede **F2** düzenler, **Ctrl+Enter** kuyruğa ekler.

## Yeni özellik: Animasyonlar

- Sağ panelde sekme değiştirince içerik, seçilen sekmenin yönünden kayarak gelir.
- Tam ekranda kuyruk ve sözler panelleri artık birden kaybolmaz, yumuşakça kapanır. Tam ekrandan çıkış da böyledir.
- Tam ekranda ve alt oynatıcı çubuğunda şarkıyı favoriye ekleyince kalbin içi dolar ve küçük kalpler yukarı süzülür.
- **Hareketi azalt** ayarı açıksa bunların hiçbiri oynamaz.

## Yeni özellik: Görünüm

- Yeni logo: birbirine geçen üç halkanın ortasında oynat üçgeni. Açılış ekranında, sol menüde ve uygulama simgesinde kullanılıyor; rengi seçilen vurgu rengine uyuyor.
- Uygulama simgesinin koyu zemini kalktı; yalnız logo görünür, üçgenin içi ve halkaların arası saydamdır.
- Kaydırma çubukları inceldi ve uçları yuvarlandı; üzerine gelince kalınlaşır.
- Uygulama açılırken kısa bir giriş animasyonu oynuyor: logo dönüyor, yazısı içinden çıkıyor ve bütün ekrana yayılan parçacıklara dağılıp hesap ekranını açıyor. Parçacıkların bir kısmı açılış ekranında süzülmeye devam ediyor. Tıklayınca veya bir tuşa basınca geçilir; **Hareketi azalt** açıksa oynamaz.
- Windows'ta üstteki pencere çubuğu kalktı. Sayfa en üste kadar uzanır; küçült, büyüt ve kapat düğmeleri sağ üstte temanın renkleriyle durur. Pencereyi üstteki boşluktan tutup taşıyabilirsin.
- Açılış ekranının altında tek bir **Ana Renk Paleti** düğmesi var; tema, hazır renkler, kaydedilenler ve özel renk onun içinde. Özel renk seçerken kaydırıcıyı oynattıkça renk bütün ekranda anında değişir.
- **Rengi kaydet** ile en çok 12 özel renk saklanır. Kaydedilen renkler açılış ekranında ve bütün hesapların **Ayarlar > Görünüm** bölümünde ortaktır; sağ tıklayınca silinir.
- Açılış ekranında seçilen renk ana renktir; yeni hesap bu renkle açılır. Var olan bir hesapta **Ana rengi kullan** düğmesi aynı rengi tek tuşla uygular.

## Yeni özellik: Kullanılan alan ve kurulum ekranı

- **Ayarlar > Kullanılan alan** bölümü şarkıların, videoların, görsellerin ve toplamın diskte kapladığı yeri gösterir. Hesapta da demoda da çalışır.
- Windows kurulum programının ekranı Mulip'in koyu zeminini, yeşil ışığını ve logosunu kullanıyor; metinleri sadeleşti.
- Mulip'in lisansı ve katkı kuralları Türkçe ve İngilizce yazıldı: [LICENSE](LICENSE), [CONTRIBUTING.md](CONTRIBUTING.md). Tüm hakları saklıdır; kişisel kullanım ücretsizdir.
- Sürümlerde neyin değiştiğini anlatan ayrı bir dosya eklendi: [Güncelleme Notları](G%C3%BCncelleme%20Notlar%C4%B1.md).

## Değişen davranış

- Listede ve kuyrukta klavyeyle sıralama **Alt + ok** yerine **Ctrl+Shift + ok** ile yapılır.
- Arama kutusu, sözlerde aramak için en az iki kelime gerektiğini yazar.
- Uygulama açılınca her zaman hesap listesi gelir. Şifresiz hesapların yanında klasör simgesi ve **Şifresiz** etiketi bulunur.
- Bir hesaptan çıkınca da parola ekranı yerine hesap listesi açılır.
- İstatistiklerde sıralamadaki bir sanatçıya veya albüme tıklayınca sayfası açılır, şarkıya tıklayınca şarkı çalar, türe tıklayınca o türün şarkıları listelenir.
- Açılış ekranında seçilen dil bütün hesaplarda geçerli olur. Hesabın içinden değiştirilen dil yalnız o hesapta kalır.
- Pencerenin **X** düğmesi artık Mulip'i kapatmaz, sistem tepsisine küçültür. Ayarlardan kapatılabilir; kapatılırsa öyle kalır. Küçülünce tepsinin yanında 2 saniyelik bir bildirim çıkar.
- Bilgi ve uyarı bildirimleri 2 saniye sonra kaybolur. Hata mesajları siz kapatana kadar kalır.
- Dinleme geçmişinden silme, Smart Mix'te öneri gizleme ve Smart Mix'i sıfırlama artık **Ctrl+Z** ile geri alınır, **Ctrl+Y** ile yinelenir. Önceden yalnız bildirimdeki düğmeyle geri alınabiliyordu.
- Düğmelerin adını gösteren ipuçları biraz daha geç ve düğmenin üstünde açılır; açıkken de düğmeye tıklanabilir.
- **Boşluk** tuşu uygulamanın her yerinde oynatır ve duraklatır; artık seçili düğmeye basmaz. Düğmelere **Enter** ile basılır.
- İçe aktarılan müziklerdeki yaygın tür adları hazır türlere bağlanır. Örneğin "Hip-Hop/Rap" artık ayrı bir tür açmaz, **Hip Hop** olur.
- Uygulama normal kapatıldıysa, listeden seçilen son şifreli hesap parola sorulmadan açılır.

## Düzeltilen hatalar

- Kuyrukta klavyeyle sıralarken şarkı yalnız bir kez taşınıyordu; artık her basışta taşınır.
- Şarkı düzenlenince veya kitaplık yenilenince klavye listedeki yerini kaybediyordu; artık aynı satırdan devam eder.
- Büyütülmüş pencere, hesap veya Demo açılırken küçülüp yeniden büyüyordu; artık olduğu gibi kalıyor.
- Ana Ekran'a her dönüşte yaklaşık yarım saniye bekleniyordu. Sayfa artık bir kez kurulup hazır tutuluyor ve hemen açılıyor.
- Kuyruğun en üstündeyken önceki şarkıya dönülünce liste aşağıda kalıyordu; artık en üstte duruyor.
- Yardım'da ve bazı uyarılarda müziğin yalnız demoya eklenebildiği yazıyordu; şifresiz hesaplar da eklendi.
- Şarkı çalarken bütün hareketler (en çok tam ekrandaki sözler) yaklaşık 2 saniyede bir takılıyordu. Mulip kulaklığın çıkarılıp çıkarılmadığına bakarken arayüzü bekletiyordu; bu denetim arka plana alındı.
- Açılış animasyonunda logo, pencere tam ekran boyutunda açılınca bulanık görünüyordu; artık net.
- Büyük kütüphanede Smart Mix'e, bazen de Ana Ekran, Ayarlar ve Favoriler'e geçerken sayfanın süzülerek gelme hareketi görünmüyordu; hareket artık sayfa hazır olunca başlıyor.
- Kuyruktan şarkı seçilince geçilen satırlar titriyor ve kayması yarıda kesiliyordu; artık tam kayarak gidiyorlar.
- Açık temada bazı yerler seçilen renk yerine yeşil kalıyordu; grafikler dahil düzeltildi.
- Tam ekranda bildirim gelince kapak yukarı kayıyordu; bildirim artık içeriğin önünde, yarı saydam olarak kayarak gelip gidiyor.
- Bildirimler artık oynatma panelinin hemen üstünde, ortada yarı saydam çıkar; altındaki düğmelere tıklamayı engellemez.
- Sayfaların altında, oynatıcının üstünde boş bir şerit kalıyor ve içerik orada kesiliyordu; sayfalar artık oynatıcıya kadar iniyor.
- Tam ekranda imleç en üste gelince çıkan gri şerit kaldırıldı.
- Tam ekranda sözler paneli çok geniş, kuyruk çok dardı; artık ikisi aynı ve kapağa orantılı genişlikte.
- Ana Ekran'da şarkı kapağından gelen renk keskin bir çizgiyle bitiyordu; artık yumuşakça kayboluyor.
- Hesap daha yüklenirken kapatılırsa uygulama hata verip kapanabiliyordu; düzeltildi.
- Hesaba girince görev çubuğundaki simge bazen önceki renkte kalıyordu; düzeltildi.
- Büyütülmüş pencere küçültülünce bazen ekrandan taşıyordu; düzeltildi.
- Yumuşak geçiş, şarkı kendiliğinden bitince duyulmuyordu. Şarkıların çoğu birkaç saniyelik sessizlikle bittiği için geçiş sessizliğin içinde kalıyordu. Artık geçiş sesin gerçekten bittiği yere göre başlar.
- İstatistik grafiklerine tıklayınca çıkan yeşil çerçeve kaldırıldı.
- Tam ekranda pencere daralınca artık önce sözler ve sıra paneli daralır, kapak en son küçülür.
- Ana ekrandaki raflarda kaydırma çubuğu kartların yazısını örtmüyor.
- Müzik veya video dönüştürme iptal edilince geride bazen geçici dosya kalabiliyordu. Windows dosyayı kısa süre kilitli tuttuğu için silme artık birkaç kez deneniyor.
- İçe Aktar sayfasında dosyalar yalnız yazıların üstüne bırakılabiliyordu; artık sayfanın her yerine bırakılabilir.
- Çalma sırasında bir şarkı sürüklenirken Mulip arka planda kayıt yaparsa satırlar yerine zıplıyordu; düzeltildi.
- Mac'te Demo veya bir hesap açılırken uygulama kapanıyordu (menü çubuğu simgesi yüzünden); 1.0.1'de düzeltildi.
- macOS için FFmpeg derleme betiği düzeltildi; GitHub'ın Mac bilgisayarında derleniyor (kullanıcı Mac'inde henüz denenmedi).

## Testler ve belgeler

- Şifreli müzik ve video için testler eklendi: diskte açık içerik kalmaması, bozma, yer değiştirme, her adımda ani kapanma, yedek, anahtar yenileme ve sesin şifresiz hesaptakiyle aynı olması.
- Şifresiz hesaplar için otomatik testler eklendi: hesap açma, parola, güvenlik sorusu, yedek, birleştirme ve yarıda kesilme.
- Yumuşak geçiş, istatistik tıklamaları, Boşluk tuşu, tür adları, tam ekran yerleşimi, listeden seçme, dokuz video biçiminden ses alma, geri/ileri gezinme, kuyruk hareketleri ve mono ses için testler eklendi.
- MP3 ve AAC saklama için testler eklendi: sesin kaynakla aynı olması, doğru yere sarma, bozuk dosya, silme, yedek, dışa aktarma ve eski kütüphanenin açılması.
- Bazen gereksiz yere başarısız olan bir sürükleme testi düzeltildi.
- Kodda gezinmek için iki dizin eklendi: [Fonksiyon Dizini](docs/Fonksiyon_Dizini.md) ve [Arayüz Dizini](docs/Arayuz_Dizini.md).
- Ürün, mimari ve güvenlik belgeleri şifresiz hesaplara göre güncellendi.

## Bilinen uyumsuzluk

Yeni sürümle değiştirilen kütüphane ve yeni şifresiz yedekler eski sürümle (yukarıdaki .exe dahil) açılmaz; eski sürüm MP3 ve AAC kopyaları tanımaz. Eski kütüphaneler ve yedekler yeni sürümde açılır.

Şifresiz hesaplar yalnız yeni sürümle açılmalıdır. Şifresiz hesap, bu özelliği bilmeyen eski sürümle (yukarıdaki .exe dahil) açılmaya çalışılırsa eski sürüm onu şifreli sanıp parola ister. Ardından yeni sürüm de hesabı açmaz ve "Bu klasör bir Mulip hesabı değil" uyarısını gösterir. İki sürümü aynı verilerle kullanmayın.
