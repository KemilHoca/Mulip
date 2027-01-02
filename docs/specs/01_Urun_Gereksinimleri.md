# MULIP — ÜRÜN GEREKSİNİMLERİ ŞARTNAMESİ

**Belge:** 01 — Product Requirements Specification (PRS)  
**Sürüm:** 1.0 — Birleştirilmiş çalışma sürümü  
**Durum:** Ürün davranışları esas alınmıştır; teknik uygulama Belge 02 ve 03'e tabidir.

## 1. Ürün amacı ve sınırlar

**[ONAYLANDI]** Mulip (Music Library), kullanıcının kendi müzik, sanatçı, albüm, çalma listesi, şarkı sözü, video ve görsel koleksiyonunu yerel olarak düzenlemesini, oynatmasını, analiz etmesini ve yedeklemesini sağlayan masaüstü uygulamasıdır. Çevrimiçi müzik yayını, sosyal ağ veya bulut senkronizasyon servisi değildir.

- İlk masaüstü hedefleri Windows, Linux ve macOS'tur.
- İlk sürümde Android, Android TV ve iOS istemcisi yoktur; gelecekte bağımsız istemciler geliştirilebilir.
- Temel özellikler internet olmadan çalışır.
- Google/Apple hesabıyla giriş, çevrimiçi kayıt, sosyal özellik ve bulut senkronizasyonu yoktur.
- Otomatik güncelleme kontrolü/bildirimi yoktur; kullanıcı sürümleri GitHub'dan manuel indirir.

## 2. Ürün kimliği

- Ürün adı Mulip; açılım esin kaynağı “Music Library”.
- Ana vurgu rengi Jade/turkuaz `#00A878`; ek renkler `#111827`, `#F3F4F6`, `#FFFFFF`.
- Özgün logo; başka markanın logosu veya arayüzü kopyalanmaz. **[ONAYLANDI — 22.12.2026]** M harfinin yerine kullanıcının tasarımı geçti: birbirine geçen üç halkanın ortasında oynat üçgeni, yanında "Mulip" ve "MUSIC LIBRARY". Kaynak görseller `docs/logolar/`; harfler bir yazı tipiyle yazılmaz, tasarımın kendisinden çizilir.
- Plus Jakarta Sans yazı tipi uygulamayla paketlenir.
- İlk arayüz dilleri Türkçe ve İngilizce; ilk açılışta OS dili algılanır, kullanıcı değiştirebilir. **[ONAYLANDI — 22.12.2026]** Açılış ekranında seçilen dil bütün hesaplara uygulanır; her hesap bir sonraki açılışında bu dile geçer. Hesabın içinden değiştirilen dil yalnız o hesapta kalır.

## 3. Hesaplar ve ilk açılış

### 3.1 Gerçek yerel hesaplar

**[ONAYLANDI]** Birden fazla yerel hesap oluşturulabilir; her hesabın ayrı veri klasörü, kütüphanesi, ayarları ve güvenlik anahtarları vardır. Aynı anda yalnızca bir gerçek hesap etkin olur. Hesap kimliği UUID'dir; görünen hesap adı değiştirilebilir. Profil fotoğrafı ve açıklama isteğe bağlıdır; istatistikler otomatik türetilir.

**[KARAR — 18.12.2026]** Yeni hesap formu dört adımdır (ad, ana parola, yedekleme parolası, görünüm ve konum); her adım yalnız kendi alanlarını sınar (Belge 04 §14). Kurallar ve kurtarma anahtarı adımı değişmedi.

İlk kullanım seçenekleri: yeni hesap oluştur, mevcut hesap klasörünü aç, `.mylibrary` yedeğinden geri yükle. Yedekten geri yükleme yeni/var olan hesap akışıdır; ayrıca boş bir hesap oluşturmaya zorlamaz.

**[ONAYLANDI — 17.12.2026, Aşama 12]** Ayarlar'da hesap klasörü taşınabilir, hesap silinebilir ve ana şifreleme anahtarı yenilenebilir.
- Silme iki yolludur. "Başka cihazda devam edeceğim": yedek alınır, denetlenir, son kez sorulur, hesap silinir. "Bir daha kullanmayacağım": ana parola ve hesap adı yazılarak onaylanır; geri alınamaz.
- Hesap klasöründeki yabancı dosyalar silinmez ve taşınmaz; kullanıcıya adlarıyla bildirilir.
- Anahtar yenilenince parolalar aynı kalır, kurtarma anahtarı değişir. Eski yedekler açılmaya ve hesapla birleşmeye devam eder.

**[ONAYLANDI — 18.12.2026, Aşama 13] Şifresiz hesap.**
- Yeni hesap formunun ilk adımında "Hesabı şifrele" kutusu vardır. 1.1.1'den beri işaretli gelir; asıl dosyaların silinmemesi gerektiğini yazar. (1.0'da şifreli hesaba müzik eklenemediği için kutu işaretsiz geliyordu; 24.12.2026 kararı.) Şifresiz yol: ad → parola (isteğe bağlı) → görünüm ve konum; kurtarma anahtarı ve yedekleme parolası yoktur.
- Şifresiz hesapta müzik, video, görsel, söz ve kayıtlar diskte şifresiz durur; içe aktarma, oynatma ve dışa aktarma tam çalışır.
- Parola konursa yalnız uygulamada hesabı açarken sorulur, dosyaları korumaz; ekran bunu yazar. Parola koyan bir güvenlik sorusu ve cevabı da girer. "Parolamı unuttum" soruyu gösterir; doğru cevaptan sonra yeni parola konur veya parola kaldırılır. Cevapta büyük/küçük harf ve baştaki/sondaki boşluk fark etmez.
- Ayarlar'da parola konur, değiştirilir veya kaldırılır; güvenlik sorusu değiştirilir. Yedekleme parolası, kurtarma anahtarı, güvenilir cihazlar ve anahtar yenileme şifresiz hesapta yoktur. Taşıma ve silme şifreli hesapla aynıdır; "Bir daha kullanmayacağım" onayı hesap adıyla, parola varsa parolayla da verilir.
- Şifreli ve şifresiz hesap birbirine dönüştürülmez, yedekleri birbirine birleştirilmez; ekran nedenini söyler.
- Açılışta ve bir hesaptan çıkınca hesap listesi gösterilir (çıkış kısmı: 21.12.2026). Şifresiz hesabın yanında klasör simgesi (22.12.2026) ve "Şifresiz" etiketi durur. **[ONAYLANDI — 24.12.2026]** Her satırın solunda profil resmi bulunur; şifreli hesabın fotoğrafı da şifreli olduğu ve dışarıda kopyası tutulmadığı için onda, fotoğrafsız hesaptaki gibi adın baş harfi görünür. Parolasız şifresiz hesap tıklanınca açılır. Şifreli hesap seçilince, uygulama normal kapatıldıysa parola sorulmadan açılır (Belge 03 §7).

**[ONAYLANDI — 02.01.2027, 1.1.2] Beni hatırla.**
- Parola ekranında (şifreli hesap ve parolalı şifresiz hesap) "Beni hatırla" kutusu vardır ve işaretsiz gelir. İşaretlenip doğru parola girilirse hesap, uygulama veya bilgisayar kapansa da bu bilgisayarda parola sormadan açılır. İşaretlenmezse eski davranış sürer. Ekran, bu bilgisayarı kullanan herkesin hesabı açabileceğini yazar.
- Sol alttaki düğme hesaptan kilitlemeden çıkar: Mulip açık kaldıkça hesap, hatırlanmasa da listeden parolasız açılır. Çıkıştan sonra Mulip kapanır veya çökerse hatırlanmayan hesap parola sorar.
- Hesap listesinde "Aç" düğmesinin solunda kilit simgesi vardır. Basılınca hesap bir sonraki açılışta her koşulda parola sorar; kutu o ekranda işaretli gelir. Hesap şu an parolasız açılacaksa simgenin halkası açıktır. Üstüne gelince "Hesabın kilidi açık. Kilitlemek için tıklayın." veya "Bu hesap kilitli. Açarken parola sorulur." yazar.
- Simgeye basınca önce uyarı penceresi çıkar: "Tamam" kilitler, "Vazgeç" kilitlemez. "Tekrar gösterme" yalnız "Tamam" ile birlikte geçerlidir ve hesaba özeldir; Ayarlar > Güvenlik'teki "Hesabı kilitlemeden önce sor" kutusuyla geri alınır. Kilitli hesapta simge bir şey yapmaz.
- Ayarlar > Güvenlik'ten kapatılır. Güvenli depo olmayan bilgisayarda kutu görünmez. Ayrıntı: Belge 03 §7.

**[ONAYLANDI — 28.12.2026] Şifreli hesapta müzik ve video.**
- Şifreli hesap, şifresiz hesabın yaptığı her şeyi yapar: içe aktarma, oynatma, video, Canvas, dışa aktarma, yedekleme, birleştirme, taşıma ve silme. Müzik ve video diske hiçbir zaman şifresiz yazılmaz.
- İlk müzik veya video eklenince hesap yeni biçime geçer ve Mulip 1.0.1 ile daha eski sürümler onu açmaz. Ekran bunu ilk eklemeden önce bir kez söyler; vazgeçilirse hiçbir şey değişmez. Müzik eklenmeyen hesap eski biçimde kalır.
- İçinde müzik olan yedekle birleştirilen hesap da yeni biçime geçer.
- Şifresiz hesaptaki müzik şifreli hesaba dönüştürülmez; dosyalar yeniden içe aktarılır.
- Windows medya kutusunda şarkı adı ve sanatçı görünür, kapak görünmez.

### 3.2 Şifresiz Demo hesabı — nihai ürün özelliği

**[ONAYLANDI]** Demo hesabı geçici test aracı değildir; nihai ürünün parçasıdır ve öğretmene ürün sunumunda kullanılacaktır.

- Şifresiz açılır; normal ilk kurulum akışında reklam gibi öne çıkarılmaz, sunum/inceleme için erişilebilir bir demo giriş yolu bulunur.
- Gerçek hesaptan ayrı, şifrelenmemiş ve yalnızca sahte örnek içerik taşıyan bir çalışma alanıdır.
- Gerçek kullanıcı anahtarlarına veya klasörlerine erişemez; gerçek hesaba yazamaz.
- Şarkı, sanatçı, albüm, liste, favori, söz, geçmiş ve arayüz özelliklerini gösterecek yeterli örnek veri içerir.
- Demo verileri üzerinde desteklenen ürün işlemleri gerçekten çalışır; salt görsel maket değildir.
- Kullanıcı demo verisini değiştirebilir. Yalnızca açık sıfırlama komutuyla varsayılan demo durumuna döner.
- Normal hesap silme, dışa aktarıp başka hesaba dönüştürme veya gerçek hesaba aktarım yoktur.
- Uygulama güncellemesi demo hesabındaki kullanıcı değişikliklerini silmez.
- Demo ortamı gerçek hesap güvenliğini atlayan arka kapı oluşturmaz.
- Demo örnek medyası/kapakları dağıtım ve telif koşulları uygun içerikten seçilir.

## 4. Arayüz iskeleti ve ana ekran

Ana pencere: solda sabit/daraltılabilir navigasyon, ortada içerik, altta kalıcı mini oynatıcı, isteğe bağlı sağ “Şu An Çalıyor” paneli.

- Sol menü varsayılan geniştir; daraltılmış durumda ikon ve tooltip kullanır. Tercih hesap bazında saklanır.
- Sağ panel varsayılan açık; yeniden boyutlandırılabilir, tek hareketle kapanır/açılır, pencere daralınca gizlenir. Sekmeler: Şimdi Çalıyor, Kuyruk, Şarkı Sözleri, Sanatçı. Sekme sırası/görünürlüğü kullanıcı tarafından düzenlenebilir.
- Ana ekran: zaman bazlı karşılama, profil, şarkı/albüm/sanatçı sayıları, hızlı erişim, favori şarkılar/sanatçılar/albümler/listeler, son eklenenler, son çalınanlar, son dinlenen çalma listeleri, en çok çalınanlar, sık dinlenen sanatçılar, son dinlenen albümler, Kişisel Keşif.
- **[KARAR — 18.12.2026]** "Son dinlenen çalma listeleri": bir çalma listesinden şarkı çalınınca (liste sayfasındaki Çal/Karıştır, liste kartındaki oynat düğmesi veya listedeki bir şarkıya çift tıklama) liste bu bölümün başına geçer; en çok 30 liste tutulur. Kayıt bu tarihten sonra başlar; geçmiş dinlemelerden türetilmez, çünkü geçmiş şarkının hangi listeden çalındığını saklamaz. Önceden düzenlenmiş ana ekranlarda bölüm "Son çalınanlar"ın arkasına kendiliğinden eklenir.
- Ana ekran bölümleri gizlenebilir, gösterilebilir ve sıralanabilir. Koleksiyon rafları varsayılan 10 öğe gösterir; sayı ayarlanır, yatay kaydırma ve “Tümünü Gör” bulunur. “Son çalınanlar” listesinde her şarkı yalnızca bir kez görünür; tekrar dinleme onu en üste taşır. Son eklenenler silindiğinde listeden çıkar; geri yüklenen kayıt tekrar eklenme tarihine göre yerini alır.
- Hızlı erişim: rastgele şarkı, son dinlemeye devam, favorileri oynat, karıştır, son açılan liste. Öğeler sıralanabilir/gizlenebilir.
- Arka plan varsayılan olarak kapaklardan türetilen yumuşak renk geçişleri kullanabilir; düz arka plan seçeneği ve efekt kapatma/yoğunluk ayarı bulunur. Ana ekran hafif, tam ekran oynatıcı daha belirgin; diğer sayfalar sade kalır.

## 5. Görünüm ve erişilebilirlik

- Koyu, açık ve OS temasını takip et seçenekleri; varsayılan koyu.
- Vurgu rengi varsayılan `#00A878`; hazır veya özel renk seçilebilir.
- **[KARAR — 18.12.2026]** "Renk teması" (varsayılan açık): yüzeyler vurgu rengine hafifçe çalar ve pencere köşesinden yumuşak bir renk geçişi gelir; kapalıyken koyu tema simsiyahtır (Belge 04 §2). Açılış ekranında da tema ve vurgu rengi seçilir; yeni hesap bu seçimle açılır (Belge 04 §14).
- **[KARAR — 18.12.2026]** Sayfa ve menü geçişleri, sürüklerken satırların yer açması ve orta tuşla otomatik kaydırma Belge 04 §12 ve §15'te tanımlıdır; "Hareketi azalt" bütün geçişleri kapatır.
- Arayüz ölçeği küçük/normal/büyük; yoğunluk rahat/standart/kompakt; yazı boyutu ayrıca ayarlanabilir.
- Pencere boyutu/konumu, monitör ve tam ekran tercihi hesap bazında saklanır; monitör yoksa ana ekranda güvenli konumda açılır. Pencere zaten büyütülmüşse ve hesap da büyütülmüş açılıyorsa pencere küçülüp yeniden büyümez; hesabın kendi ölçüsüne pencere küçültülünce geçilir (23.12.2026).
- **[ONAYLANDI — 22.12.2026]** Windows'ta ayrı başlık çubuğu yoktur: sayfa pencerenin en üstüne uzanır, küçült/büyüt/kapat düğmeleri sağ üstte temanın renkleriyle durur. Üstteki boşluktan tutunca pencere taşınır, çift tıklayınca büyür. Tam ekranda düğmeler gizlenir. Linux ve macOS'ta sistemin çubuğu kalır (Linux'ta çubuk kaldırılamadı; macOS denenmedi).
- **[ONAYLANDI — 22.12.2026]** Açılış ekranının altında renkler için tek düğme vardır: "Ana Renk Paleti". Koyu/açık tema, hazır renkler, kaydedilen renkler ve özel renk seçici onun içindedir. Seçicide kaydırıcı hareket ettikçe bütün ekranın rengi anında değişir. "Rengi kaydet" ile özel renk saklanır; kaydedilenler yuvarlak örnek olarak palette ve Ayarlar'da görünür, sağ tık veya Delete ile silinir. En çok 12 renk; hazır renk ve aynı renk ikinci kez kaydedilmez. Kaydedilen renkler bu bilgisayarda ortaktır: hangi hesapta veya ekranda kaydedilirse kaydedilsin açılış ekranında ve bütün hesapların ayarlarında görünür, birinden silinince hepsinden kalkar. Açılış ekranının şifresiz tercihlerinde yalnız renk kodu tutulur; hangi hesaptan geldiği yazılmaz.
- **[ONAYLANDI — 22.12.2026]** Açılış ekranında seçilen renk "ana renk"tir: yeni hesap bu renkle açılır. Var olan hesaplar kendi rengini korur; ana renk varsayılandan farklıysa Ayarlar > Görünüm'deki "Ana rengi kullan" düğmesi onu tek tuşla hesaba uygular.
- **[ONAYLANDI — 22.12.2026]** Logonun yeşil yerleri seçilen vurgu rengini, "Mulip" yazısı temanın yazı rengini alır. Açılış ekranında tamamı, sol menüde işaret ve "Mulip" bulunur. Uygulama simgesi yalnız işarettir, zemini yoktur; üçgenin içi ve halkaların arası saydamdır (23.12.2026); pencere, görev çubuğu ve tepsi simgesi vurgu rengine uyar, program dosyasındaki simge (masaüstü kısayolu) yeşil kalır. İşaret 32 piksel ve altında gölgesizdir.
- **[ONAYLANDI — 22.12.2026]** Uygulama ilk açılırken yaklaşık 3 saniyelik giriş oynar: siyah ekranda işaret döner, yazı içinden sağa çıkar, logo bütün pencereye yayılan parçacıklara dağılır, bir kısmı açılış ekranının süzülen parçacıklarına dönüşür ve hazır bekleyen hesap ekranı görünür. Tıklama veya herhangi bir tuş dağılmaya atlar. Pencere tepsiden geri gelince oynamaz; hareket azaltma açıkken hiç oynamaz.
- Klavye gezinme, ekran okuyucu etiketleri, yüksek kontrast, görünür odak, azaltılmış hareket ve yeterli metin kontrastı desteklenir.
- Bildirimler bilgi/uyarı/hata türündedir; kullanıcı hangi bildirim seviyelerini göreceğini ayarlayabilir. Bildirimler müziği kesmez. Önemli hatalar kullanıcı kapatana kadar kalabilir. Bildirim geçmişi en fazla 7 gün saklanır; geçmiş filtrelenebilir ve temizlenebilir. UI sesleri varsayılan kapalıdır; açılabilir ve ayrı ses seviyesi vardır.
- **[KARAR — 17.12.2026, Aşama 12]** Kapatılan bildirim düzeyi ekrana gelmez ama geçmişe yazılır. Veri kaybına yol açabilecek hatalar her durumda gösterilir. Seçilen vurgu renginin tonu, yazı okunsun diye temaya göre açılır veya koyulur. Yüksek kontrast varsayılan olarak sistem ayarını izler.
- Bağlamsal onboarding popover'ları ilgili özellik ilk kullanıldığında gösterilir; ileri/geri/atla/kapat, ilerleme ve yeniden başlatma bulunur; uzun zorunlu tur yoktur.

## 6. Müzik kütüphanesi ve şarkı kayıtları

**[KARAR — 18.12.2026]** Elle, müzik dosyası olmadan şarkı kaydı oluşturma kaldırıldı. Kütüphane'deki "Şarkı Ekle" düğmesi İçe Aktar sayfasını açar; şarkılar dosyasıyla birlikte eklenir. Şarkı formu yalnız güncellemede kullanılır; doğrulama kuralları (ad, süre, tarih) aynen geçerlidir. Akademik "Ekleme" ölçütü içe aktarmayla karşılanır (bkz. Belge 05 §3).

### 6.1 Görünüm ve sıralama

- Varsayılan kapaklı liste: kare kapak, şarkı adı, birincil sanatçı, albüm, süre ve isteğe bağlı sütunlar.
- Izgara ve kompakt liste alternatifleri; sütunlar ve yoğunluk kaydedilir.
- Varsayılan sıralama en yeni eklenen ilk; ayrıca başlık, sanatçı, albüm, süre, dinlenme sayısı, eklenme tarihi ve özel sürükle-bırak sırası.
- İsteğe bağlı global gruplama: düz liste (varsayılan), sanatçıya göre, albüme göre.
- Çoklu seçim: Ctrl, Shift, Ctrl+A; uygun toplu işlemler sunulur.

### 6.2 Filtreler ve toplu metadata

Birleşik filtreler: sanatçı, albüm, tür, favori, eklenme tarihi, süre, albümlü/bağımsız. Hepsi "Filtreler" düğmesinin altındadır; düğme etkin filtre sayısını gösterir. Sıralama kutusu kapalıyken "Sıralama: Son eklenen" biçiminde neyi seçtiğini yazar (karar: 18.12.2026). “Filtreleri temizle” bulunur. Filtre kaydetme özelliği **[AÇIK]**; varsayılan kapsamda kayıtlı filtreler garanti edilmez.

Toplu işlemler: favori, listeye ekle, albüme ekle/çıkar, Çöp Kutusu, metadata düzenleme, dışa aktarma. Toplu metadata yalnızca kullanıcı tarafından açıkça işaretlenen alanları değiştirir; önce etki ön izlemesi gösterilir. Ortak düzenlenebilir alanlar: birincil sanatçı, konuk sanatçılar, albüm, türler, çıkış tarihi, favori, açıklama/notlar. Şarkı adı, UUID, süre, teknik bilgi, bireysel kapak, söz ve video/Canvas ilişkileri bu toplu işlemle değiştirilmez. Birincil ve konuk sanatçı alanları birbirinden bağımsızdır.

### 6.3 İçe aktarılan şarkının varsayılan durumu

Her şarkı başlangıçta bağımsız **Single** durumundadır; bu durum otomatik bir Album profili yaratmaz. Albüm metadata'sı yoksa bağımsız yayın adı/ekranda görünen Single adı şarkı adıdır. Kullanıcı daha sonra albüm oluşturup şarkıları bağlayabilir. Bir şarkı aynı anda en fazla bir albüme bağlı olabilir. Albüme toplu şarkı atarken seçili sıra varsayılan parça sırasını belirler; kullanıcı sıralamayı ve parça/disk numarasını değiştirebilir. Mevcut albüme yeni şarkı eklenirse son sıraya eklenir; albümden çıkarılan şarkıdan sonra aynı diskte kalan numaralar boşluksuz yeniden düzenlenir.

## 7. İçe aktarma ve medya kaynağı

### 7.1 Ses formatları ve saklama

İçe alma: MP3, WAV, FLAC, M4A, OGG, WMA. Her kaynağın, uygulamanın yönettiği bir kopyası oluşturulur; kaynak dosya değiştirilmez, taşınmaz veya silinmez. İç kopyalarda açıklayıcı metadata etiketi/kapak tutulmaz; JSON kaynak kayıt kabul edilir. Dosya adı yalnız UUID'dir: `{UUID}.flac`, `{UUID}.mp3` veya `{UUID}.m4a` (şifreli hesapta sonuna `.enc` gelir).

**[ONAYLANDI — 23.12.2026] Kopyanın biçimi.** Yeni eklenen MP3 ve AAC (M4A) olduğu gibi kalır: ses yeniden sıkıştırılmaz, dosya büyümez. Diğer her şey (WAV, FLAC, OGG, WMA, ALAC) FLAC olur. Bu karardan önce eklenen şarkılara dokunulmaz; eski FLAC kopyalar ile yeni dosyalar yan yana çalışır. MP3 veya AAC kopyanın sesi kaynakla birebir aynı çıkmazsa ya da oynatıcı onu açamazsa o şarkı FLAC olarak saklanır. AAC'nin HE-AAC türü de FLAC olur.

Kayıplı kaynaktan FLAC'a dönüşüm (OGG, WMA) kaybolmuş ses bilgisini geri getirmez; çözümlenmiş sinyali FLAC kabında saklar.

- **[ONAYLANDI — 21.12.2026] Videodan ses alma.** İçe Aktar ekranında tek tek seçilen veya bırakılan videonun (MP4, MOV, MKV, AVI, WebM, WMV, MPEG/MPG, FLV, 3GP) ilk ses kanalı şarkı olarak eklenir; görüntüsü saklanmaz ve Videolar sayfasına girmez. Video dosyası değişmez. İçinde ses yoksa ekran bunu yazar.
- **[KARAR — 21.12.2026]** Klasör seçilince içindeki videolar atlanır ve sayısı yazılır; klip klasörleri istenmeden şarkı listesine karışmaz.

### 7.2 Kaynak taraması ve sıralama

- Tek bir kuyrukta birden fazla klasör ve sürükle-bırak girdisi desteklenir.
- Klasörler alt klasörlerle taranır; klasör hiyerarşisi korunur, dosyalar klasör içinde alfabetik sıralanır; kullanıcı içe aktarma sırasını sürükle-bırakla değiştirir.
- Klasör taramasında desteklenmeyen dosyalar, resimler, söz dosyaları ve diğer türler sessizce atlanır; tekil desteklenmeyen dosya seçilirse uyarı gösterilir.
- Aynı kaynak dosyanın aynı oturumda iki kez seçilmesi uyarılır; farklı oturumda tekrar içe aktarmaya izin verilir. İçerik/metadata eşitliği üzerinden küresel duplikasyon engeli yoktur.
- MP3 ve FLAC gibi aynı şarkının farklı kaynak formatları iki ayrı kayıt olur; otomatik birleştirme yapılmaz.

### 7.3 Metadata önceliği ve ön izleme

Gömülü metadata önceliklidir; alan yoksa şarkı başlığı için uzantısız dosya adı kullanılır. Gömülü tag mevcutsa dosya adı üzerine yazmaz. Eksik sanatçı Unknown Artist'e bağlanır; kullanıcı seçebilir/oluşturabilir. Unknown Artist korumalı özel profildir ve silinemez. Aynı isimli sanatçıların bulk import sırasında tek profil olarak eşleştirilmesi gerekir. Eksik albüm bağımsız Single'dır. Eksik çıkış tarihi boş kalır; bilgisayarın bugünkü tarihi atanmaz. Kaynak tag'lerinde ana modele eşlenmeyen metadata alanları özgün anahtar/değerleriyle korunur; UI'da gösterilmeseler bile kaybolmaz, hedef dışa aktarma formatı destekliyorsa dışa aktarılabilir.

İçe aktarma üç aşama: (1) dosya listesi ve metadata ön izlemesi, (2) toplu düzenleme, (3) onay ve başlatma. Her satır onay kutusuna sahiptir. Yalnız onaylananlar kuyruğa girer. Onaylı satırın metadata alanları kilitlenir; onay kaldırılırsa düzenlenebilir olur. Onaylanmamış kayıt o oturumdan çıkar ve aynı oturumda tekrar eklenemez; kaynak dosya değişmeden kalır ve yeni oturumda seçilebilir.

Bulk alanlar: başlık, birincil/konuk sanatçılar, albüm, tür(ler), yayın tarihi, parça/disk numarası, kapak, açıklama, kişisel not. Süre, örnekleme hızı, bit derinliği ve kanal gibi teknik bilgiler otomatik ve salt okunurdur. Yeni albüm oluşturulması albüm kapağını şarkı kapaklarına otomatik atamaz; şarkılar başlangıçta varsayılan kapak kullanır.

**[ONAYLANDI — 21.12.2026] Listeden seçme.** Ön izlemede sanatçı, konuk sanatçılar, albüm ve türler kütüphanedeki kayıtlardan seçilir: yazdıkça süzülür, kutudaki ok bütün listeyi açar. Listede olmayan ad yeni kayıt olarak yazılabilir. Aynı adlı iki sanatçı veya albümden hangisi seçildiyse şarkı ona bağlanır. Aynı ok, şarkı, toplu düzenleme, sanatçı ve video formlarındaki seçicilerde de vardır.

### 7.4 Görsel ve video içe aktarma

- Yaygın görsel formatları kabul edilir ve JPG'ye dönüştürülür; uzun kenarı 1200 pikselden büyükse 1200'e küçültülür, küçük görsel büyütülmez ve daha önce eklenenlere dokunulmaz (28.12.2026 kullanıcı kararı; önce kaynak çözünürlüğü korunuyordu), JPEG kalite hedefi 92, gereksiz EXIF temizlenir, saydamlık siyah `#000000` üzerine düzleştirilir. Animasyonlu GIF/APNG/WebP için ilk kare alınır.
- Kaynak ses dosyasındaki gömülü kapak otomatik çıkarılır, JPG kalite hedefi 92 ile dönüştürülür; kapak başarısızlığı şarkı aktarımını durdurmaz, varsayılan kapak kullanılır.
- Video kaynakları: MP4, MOV, MKV, AVI, WebM, WMV, MPEG/MPG, FLV, 3GP. Arşiv MP4 H.264 + AAC adayıdır; çözünürlük gereksiz yere düşürülmez, 4K kaynak otomatik 1080p'ye zorlanmaz. Codec/lisans yapılandırması Belge 02/05 doğrulamasına tabidir.
- Video dönüştürme başarısızsa yarım kayıt bırakılmaz; diğer dosyalar devam eder. Canvas videoları bağımsız videolardan daha küçük/uygun kaliteyle optimize edilebilir; FHD zorunluluğu yoktur, görünür pikselasyon kabul edilmez.

### 7.5 ReplayGain ve teknik bilgi

İçe aktarmada ses analizi yapılır; normalizasyon kapalı başlar, Track Gain veya Album Gain seçilebilir (28.12.2026 kullanıcı kararı; önce Track Gain varsayılandı). Ayara hiç dokunulmamış hesaplarda da kapanır, kullanıcının seçtiği kalır. Normalizasyon açılıp kapatılabilir; kaynak ve arşiv dosyası değişmez. Analiz hatası içe aktarmayı engellemez. Albüm üyeliği sonradan kurulduğunda album gain analizi gerektiğinde yeniden hesaplanır. Kaynak ve arşiv teknik bilgileri ayrı, salt okunur tutulur; şarkı ayrıntılarında görüntülenir.

### 7.6 Kuyruk ve hata kurtarma

En fazla iki dönüştürme işi eşzamanlı çalışır. Genel ilerleme, aşama, mevcut şarkı, başarılı/başarısız/bekleyen sayıları, güvenilir ETA varsa ETA ve durdurma seçeneği gösterilir. Durdurma seçenekleri: kaldığı yerden devam; bütün oturum işlemlerini geri al; aktarılanlarla bitir. İki aktif iş güvenli tamamlanabilir, yeni işler başlatılmaz. Uygulama kapanır/çökerse aynı üç kurtarma seçeneği sunulur. Sonuç ekranında özet, hata nedenleri, başarısızları yeniden dene, kütüphaneye git ve yeni içe aktarma başlat seçenekleri bulunur.

## 8. Sanatçı, albüm, tür, çalma listesi ve favoriler

### 8.1 Sanatçılar

Birincil sanatçı + sınırsız konuk sanatçı ilişkisi. Sanatçı profili şarkısız olabilir. Alanlar: zorunlu ad, isteğe bağlı profil fotoğrafı, biyografi, otomatik ilk yayın tarihi, isteğe bağlı doğum/kuruluş tarihi, ülke, çoklu türler, notlar, ek görsel galerisi ve UUID. Yinelenen adlar serbesttir. İlk yayın tarihi, birincil veya konuk sanatçı olduğu tarihli şarkıların en eskisinden türetilir; elle değiştirilemez, tarih yoksa boştur. İstatistikler birincil ve konuk ilişkileri eşit sayar.

Sanatçı sayfasında tüm şarkılar, birincil sanatçı olduğu şarkılar ve konuk sanatçı olduğu şarkılar ayrı sekmelerde gösterilir. Sanatçı silme onayında ilişkili şarkı sayısı belirtilir; birincil sanatçı ilişkileri Unknown Artist'e aktarılır, konuk ilişkileri kaldırılır; şarkılar korunur. Profil ve görseller Çöp Kutusu'na alınır. Profil sıfırlama adı, UUID ve şarkı ilişkilerini korur; fotoğraf/galeri, biyografi, kuruluş/doğum tarihi, ülke, tür ve notları temizler.

Biyografi çok satırlı ve sınırsızdır; paragraf yapısı korunur, açık kaydetme ve silme davranışı bulunur. Görsel galerisi sınırsızdır; öğeler sıralanabilir, ana fotoğraf seçilebilir, görüntüleyicide önceki/sonraki kullanılabilir, silme ve geri yükleme desteklenir. Profil fotoğrafı değişikliği bütün görünümleri günceller; eski görsel Çöp Kutusu'na gider.

Yerleşik tür kataloğu Türkçe/İngilizce, sabit ve silinemezdir. Kullanıcı özel tür ekleyebilir; Türkçe zorunlu, İngilizce isteğe bağlıdır. İngilizcesi yoksa İngilizce arayüzde Türkçe gösterilir. Türler UUID ile paylaşılır ve sanatçı/şarkı/albüm ile ilişkilendirilebilir. Ülke seçimi aranabilir; ISO 3166-1 alpha-2 saklanır ve yerelleştirilmiş gösterilir.

Sanatçı istatistikleri toplam dinlenme sayısı ve süresi, en çok/son dinlenen şarkılar ve günlük/haftalık/aylık/yıllık dinleme dağılımını kapsar. Birincil ve konuk sanatçı olduğu şarkıların dinlemeleri eşit ağırlıkla sayılır. Sanatçı sıralaması sürükle-bırak, alfabetik ve varsayılana dönme destekler; favoriler ve tüm sanatçılar ayrı sıralanabilir. Favori sanatçı koleksiyonu sanatçı profilinden bağımsızdır.

### 8.2 Albümler

Albüm profili boş olabilir. Alanlar: ad, isteğe bağlı özel kapak, otomatik çıkış tarihi, açıklama, otomatik tür birleşimi, düzenlenebilir parça sırası. Albüm sanatçısı alanı yoktur; şarkıların birincil ve konuk sanatçı birleşimi benzersiz şekilde gösterilir. Türler şarkılardan türetilir. Çıkış tarihi albümdeki tarihli şarkıların en yeni tarihidir; sonradan ekleme/çıkarma ile yeniden hesaplanır; elle düzenlenmez. EP/Compilation tipi v1'de yoktur.

Albüm kapağı seçilmemişse varsayılan albüm görseli gösterilir; otomatik kolaj yapılmaz. Özel kapak şarkı kapaklarını değiştirmez. Özel kapak değişince eski kapak Çöp Kutusu'na gider.

Albüm silindiğinde onay sonrası albüm profili Çöp Kutusu'na taşınır, şarkılar bağımsız Single olur; medya, şarkı, liste/favori ve geçmiş korunur. Geri yüklemede yalnız hâlâ bağımsız şarkılar yeniden bağlanır; başka albüme bağlanmış olanlar yerinde kalır ve raporlanır. Albümün kalıcı silinmesi şarkıları veya geçmişi silmez, yalnız profil ve özel kapağı kaldırır. Albüm favorisi silme/geri yükleme ile korunur. Albüm istatistikleri mevcut üyeliğe göre hesaplanır: toplam dinlenme sayısı/süresi, en çok ve son dinlenen şarkılar ile günlük/haftalık/aylık/yıllık dağılım. Şarkı albümden çıkarıldığında o albüm istatistiğinden çıkar; başka albüme eklenirse mevcut geçmiş dinlemeleri yeni albüm istatistiğine dahil olur. Global dinleme geçmişi değişmez. Albüm parça numarası: yeni atanan şarkılar listenin sonuna eklenir; disk numarası desteklenir. Albümden şarkı çıkarılınca aynı diskte kalan parça numaraları boşluksuz yeniden numaralandırılır; diğer diskler etkilenmez.

### 8.3 Çalma listeleri ve favoriler

Sınırsız liste: ad, açıklama, kapak, UUID, üyelikler, özel sıra. Aynı şarkı aynı listede bir kez; bir şarkı birden fazla listede olabilir. Yinelenen liste adı serbesttir. Özel sıra korunur; alfabetik/eklenme tarihi/sanatçı gibi sıralara geçilip özel sıraya dönülebilir. Her liste bağımsız sıraya sahiptir.

**[ONAYLANDI — 21.12.2026]** Listede her şarkının o listeye ne zaman eklendiği görünür ("Eklendi" sütunu). Bir dakikaya kadar saniye, bir saate kadar dakika, bir güne kadar saat, bir haftaya kadar gün olarak ("10 saniye önce") yazar ve ekranda kendiliğinden ilerler; bir haftadan eskiyse eklendiği tarih yazar (22.12.2026). Bütün şarkı listelerinde, albümü olmayan şarkının Albüm sütununda kendi adı yazar.

**[ONAYLANDI — 22.12.2026]** Şarkı listelerinin (kütüphane, çalma listesi, albüm, sanatçı…) başlığında sütun aralarında ince çizgi bulunur. Çizgi imleçle birlikte gider ve yalnız iki yanındaki sütunu değiştirir: biri genişlerken öteki o kadar daralır, öteki çizgiler yerinde kalır. Favori (kalp) ve süre sabittir; sürenin solunda çizgi yoktur, kalpler yerinden oynamaz. Şarkı adı 100, öteki sütunlar 48 pikselden dar olmaz. Çizgiye çift tıklamak bütün sütunları kendiliğinden genişliğe döndürür. Genişlikler bütün listelerde ortaktır ve tercihlerde saklanır; pencere daralınca orantılı küçülür.

Liste silme listeyi Çöp Kutusu'na taşır; şarkılar kalır. Geri yükleme ad, açıklama, üyelikler, sıra, kapak ve favori durumunu mümkün olduğunca geri getirir. Liste istatistikleri o anki üyeliğe bağlıdır; eklenen şarkının mevcut dinleme geçmişi liste istatistiğine dahil olur, çıkarılan şarkının sonraki dinlemeleri listeye yazılmaz. Dinlenme sayısı ve süresi, en çok/son dinlenen şarkılar ile dönemsel dağılım hesaplanabilir.

**[KARAR — 17.12.2026]** Sanatçı, albüm ve liste sayfasındaki "Dinleme istatistikleri" bölümü son 30 günü, 26 haftayı, 12 ayı veya bütün yılları gösterir. Çöp Kutusu sanatçıya göre sıralanınca tek sanatçısı olmayan öğeler (albüm, liste, video, görsel) sona kalır.

Favori şarkılar otomatik koleksiyonudur; favori sanatçı, albüm, liste koleksiyonları da bulunur. Her koleksiyon özel sürükle-bırak, alfabetik ve favoriye eklenme tarihi sıralaması destekler. Favoriden çıkarma kaydı silmez.

## 9. Çalma deneyimi, kuyruk ve sistem davranışları

- Sayfa değişimi çalmayı kesmez; tek merkezi oynatma durumu vardır.
- Şarkıya tıklanınca mevcut kuyruk, tıklanan kaynağın sırasıyla değiştirilir: albüm, liste, sanatçı, kütüphane veya favoriler. Seçilen şarkıdan başlar. Sanatçı kuyruğunda birincil/konuk şarkılar dahil edilir, duplikasyon önlenir.
- Kullanıcı kuyruğa ekleyebilir, çıkarabilir, sıralayabilir, temizleyebilir. “Play Next” mevcut şarkıdan sonraya ekler. Kuyruk düzenlemek çalan şarkıyı kesmez. Kuyruktan liste yaratma özelliği yoktur.
- Uygulama kapanırken aktif şarkı pozisyonu ve kuyruk saklanır; tekrar açıldığında otomatik çalma yoktur.
- **[ONAYLANDI — 22.12.2026]** X varsayılan olarak Mulip'i sistem tepsisine küçültür; ayar kapatılırsa X uygulamadan çıkar ve kapalı kalır. Ayara hiç dokunulmamış eski hesaplarda da açık başlar. **[ONAYLANDI — 23.12.2026]** Küçülünce tepsinin yanında 2 saniyelik "Mulip sistem tepsisinde çalışmaya devam ediyor" bildirimi çıkar; tıklanınca pencere açılır. Bilgi bildirimleri kapalıysa çıkmaz. Tepsi kontrolleri: oynat/duraklat, önceki/sonraki, ses, pencereyi aç, çıkış. Gerçek çıkışta çalma durur ve durum saklanır.
- OS medya tuşları, kulaklık/Bluetooth kontrolleri ve medya metadata'sı desteklenir.
- Uygulama ses seviyesi sistem sesinden bağımsızdır; kalıcıdır. Varsayılan EQ kapalı; Bass/Mid/Treble, Normal/Bass Boost/Rock/Pop/Classical/Vocal ve özel profiller bulunur.
- **[KARAR — 17.12.2026]** Özel EQ ayarı bir adla profil olarak saklanır (en çok 50). Profil seçiliyken kaydırıcılar o profili değiştirir. Profil silinince duyulan denge aynı kalır.
- Crossfade varsayılan kapalı, 1–12 saniye ayarlanabilir. Manuel geçiş uygulanır; dinleme süresi doğru hesaplanır.
- **[KARAR — 21.12.2026]** Kendiliğinden geçiş, dosyanın değil sesin bittiği yere göre başlar: crossfade açıkken şarkının sonundaki sessizlik (en çok 8 saniye) atlanır ve dinleme süresine sayılmaz. Crossfade kapalıyken hiçbir şey atlanmaz. 1.1.2'den beri yalnız duyulmayan son (-60 dB ve altı) sessizlik sayılır; kısılarak biten notalar atlanmaz.
- **[ONAYLANDI — 21.12.2026]** Boşluk tuşu uygulamanın her yerinde yalnız oynatır/duraklatır; odaktaki düğmeye basmaz, düğmeler Enter ile çalışır. Yazı alanında boşluk yazar, içe aktarma listesinde satır seçer.
- **[ONAYLANDI — 21.12.2026]** Kuyrukta çalan şarkı en üsttedir. Çalınan ve atlanan şarkı sola kayarak listeden çıkar, önceki şarkıya dönünce sağa kayarak geri gelir; kuyruğa ekleme de aynı harekettir. Şarkılar kuyruktan silinmez: "Hepsini tekrarla" açıkken yeniden geleceği yazar. Hareket azaltma açıksa liste doğrudan yenilenir.
- **[KARAR — 21.12.2026]** Çalan şarkının satırı sürüklenmez ve önüne şarkı konmaz; üstüne bırakılan şarkı onun hemen arkasına geçer.
- **[ONAYLANDI — 21.12.2026]** "Şimdi Çalıyor" panelinde kuyruğun nereden kurulduğu yazar (kütüphane, favoriler, sanatçı, albüm, liste vb.); tıklayınca o liste şarkının satırında açılır. Elle eklenen şarkıda "Kuyruğa elle eklendi" yazar. Kaynak kuyrukla birlikte saklanır.
- **[ONAYLANDI — 22.12.2026]** Kuyrukta bir şarkıya tek tıklayınca o şarkıya geçilir; imleç satırın üstünde el şeklini alır. Çift tıklamanın ikinci basışı sayılmaz, çalan şarkının satırı tıklanmaz. Alt çubukta ayrı kuyruk düğmesi yoktur; kuyruk sağ panelin Kuyruk sekmesinde ve tam ekrandaki düğmededir.
- **[ONAYLANDI — 22.12.2026]** Tam ekranda bildirim içeriğin önünde, üst ortada yarı saydam durur; kapağın ve düğmelerin yerini değiştirmez, yukarıdan kayarak gelir ve kayarak gider. İmleç ekranın üst kenarına gelince başlık şeridi açılmaz. Tam ekran dışında da sayfanın altında bildirime yer ayrılmaz: sayfa oynatıcıya kadar iner, bildirim pencerenin ortasında, oynatma panelinin hemen üstünde aynı biçimde yüzer. Bildirimin zemini ve yazısı tıklamayı altındaki sayfaya geçirir; yalnız "Geri al" ve kapatma düğmeleri tıklanır.
- **[ONAYLANDI — 21.12.2026]** Listelerde, kartlarda, geçmişte ve oynatıcıda sanatçı ve albüm adları kendi sayfasını açar; konuk sanatçılar ayrı ayrı tıklanır.
- **[ONAYLANDI — 22.12.2026]** **Şarkı sayfası.** Şarkının adına (listede, kartta, geçmişte, sağ panelde, alt çubukta ve tam ekranda) tıklayınca veya sağ tık menüsündeki "Şarkı bilgileri" ile açılır. Dinlenme sayısını, toplam dinleme süresini, son dinlemeyi ve şarkının bütün bilgilerini gösterir; oynatma, favori, güncelleme, söz düzenleme, listeye/albüme ekleme, dışa aktarma ve silme buradan yapılır. Dinlenme sayısı §14'teki kurala göredir ve şarkı dinlendikçe yenilenir. Şarkıyı çalmak için listede adın dışındaki bir yere çift tıklanır veya kapaktaki oynat düğmesine basılır.
- **[ONAYLANDI — 21.12.2026]** Geri/ileri tarayıcıdaki gibidir: menüden açılan sayfalar da yola girer. Farenin yan tuşları, Alt + Sol/Sağ (macOS'ta Cmd) ve klavyenin geri/ileri tuşları çalışır. Tam ekranda geri, önce tam ekrandan çıkar; açık kutu varken sayfa değişmez.
- **[ONAYLANDI — 24.12.2026] Klavye.** Uygulama yalnız klavyeyle kullanılabilir. Tam ekranda tek tuş (oklar, N, P, F, S, R, M, L, Q, C, Z), sayfalarda Ctrl/Shift/Alt birleşimleri çalışır; Alt + 0–9 sesi doğrudan ayarlar (0 = %0, 9 = %100, aradakiler eşit aralıklı). Alt + Yukarı/Aşağı sol menünün sayfalarında gezer; sıralama Ctrl + Shift + oktur (önce Alt + oktu). Yazı alanında harfler ve oklar yazıya aittir; açık kutu varken kısayollar çalışmaz; basılı tutulan tuş aç/kapa kısayollarını yinelemez. macOS'ta Ctrl yerine Cmd, Ctrl + Sol/Sağ yerine Option + Sol/Sağ kullanılır. Tam liste Yardım'dadır (`Resources/Guide.*.md`).
- **[ONAYLANDI — 22.12.2026]** Karıştırma açıkken kuyrukta "Yeniden karıştır", Smart Mix açıkken "Yeniden oluştur" bulunur. Çalan şarkı, öncesi ve elle eklenen/taşınan şarkılar yerinde kalır.
- **[ONAYLANDI — 22.12.2026]** Çalan şarkının kapağında oynat üçgeni yerine hoparlör durur; çalarken dalgaları açılıp kısılır, hareket azaltma açıkken durgundur. Duraklatılınca hoparlörün yerini oynat üçgeni alır. Hoparlöre basmak duraklatır veya sürdürür; şarkıyı baştan başlatmaz. Kuyruk bir çalma listesinden, albümden veya sanatçıdan kurulduysa o kartın oynat düğmesinde ve o sayfanın kapağında da aynı hoparlör durur; kuyruğa elle eklenen şarkıya geçilince kaybolur.
- **[ONAYLANDI — 22.12.2026]** Her sayfanın sol üstünde önceki/sonraki sayfa düğmeleri (‹ ›) vardır; ayrıntı sayfalarındaki ayrı geri düğmesi kaldırıldı. Düğmeler zeminsizdir, sayfa başlığıyla aynı hizada durur; sayfanın kendi zemini (ör. Ana Ekran renkleri) arkalarına kadar uzanır. Geri al/yinele düğmeleri sayfa okuna benzemesin diye kıvrık ok simgesi taşır.
- **[ONAYLANDI — 21.12.2026]** Ses stereo çalar; "Stereo ses" ayarı kapatılınca sol ve sağ kanal birleşir (mono). Videoya uygulanmaz.
- **[ONAYLANDI — 22.12.2026]** Sağ panelde sekme değişince içerik, seçilen sekmenin durduğu yönden kayarak gelir. Tam ekranda kuyruk ve sözler panelleri açıldıkları gibi solarak kapanır; tam ekrandan çıkış da solarak olur (yaklaşık 0,2 sn). Kapanan görünüm tıklama almaz. Tam ekranda ve alt oynatıcı çubuğunda favoriye ekleyince kalbin içi dolar ve küçük kalpler yukarı süzülür; favoriden çıkarmak veya başka bir favori şarkıya geçmek kalp çıkarmaz. Hareket azaltma hepsini kapatır.
- Oynatma hızı kontrolü yoktur.
- Uyku zamanlayıcısı 15/30/45/60/özel dakika, mevcut şarkı bitiminde durdur veya saat seçeneği sunar. Son 5–10 saniyede ses kısılır; uygulama kapanmaz. Bilgisayar uyku/hibernation durumunda ses durur, uyanınca otomatik başlamaz.

## 10. Smart Mix

Normal, Random ve Smart Mix modları bulunur. Smart Mix v1'de çevrimdışı, açıklanabilir, yerel kural tabanlıdır; makine öğrenmesi yoktur. Tür benzerliği/ilişki grafiği, sanatçı çeşitliliği, dinleme geçmişi, favoriler, alışkanlıklar ve keşif puanlamaya katılır. Kullanıcı tür ilişkilerini grafik üzerinde düzenler; sistem davranıştan öğrenebilir. Manuel tercihler ve dışlanan türler öğrenmenin üzerinde önceliklidir; dışlanan tür asla önerilmez. Yeni alışkanlıklar zamanla daha fazla ağırlık kazanır; eski alışkanlıklar tamamen silinmez. Kullanıcı öneriyi gizlediğinde, öneri koşulları değişene kadar tekrar gösterilmez. Kullanıcı Smart Mix kuyruğuna elle ekleme, silme, sıralama ve yeniden oluşturma komutlarını kontrol eder; yeni eklenen şarkılar mevcut manuel sırayı bozmadan sona eklenir. Bir kez atlamak beğenmeme sayılmaz; tekrar eden skip davranışı skoru yavaşça azaltır ama şarkıyı kalıcı engellemez. Az dinlenen favoriler araya eklenebilir, öncelik garantisi yoktur.

Mix ağırlıklı olarak kullanıcının sevdiği türlerden seçer, daha küçük bir kısmı ilişkili keşif içerir. Sabit 80/20 oranı kesinleşmiş değildir; oran ayarlanabilir olmalı ve nihai algoritma belgelenmelidir **[17.12.2026: varsayılan keşif payı %20, ayar %0–50; algoritma `docs/Smart_Mix.md`]**. Aynı sanatçının arka arkaya gelmesi kesin yasak değildir; müzikal uyum ve tekrar cezası birlikte değerlendirilir. Geçerli kuyrukta hiçbir şarkı tekrar etmez; tüm şarkılar bir kez çalındıktan sonra yeni tur başlar. Tek atlama beğenmeme sayılmaz; tekrarlanan atlamalar skoru kademeli azaltır ancak kalıcı engel oluşturmaz. Az dinlenen favoriler araya serpiştirilebilir; özel öncelik garantisi yoktur.

## 11. Şarkı sözleri

- TXT/LRC içe ve dışa aktarılır; elle yazma/düzenleme vardır.
- Bir şarkıda birden fazla sürüm (orijinal, sansürlü, çeviri vb.) bulunur. Her sürümün dili, açıklaması, metni, zaman damgaları ve senkronizasyonu bağımsızdır.
- Aktif satır otomatik izlenir. Kullanıcı kaydırırsa takip durur; “Aktif Satıra Dön” tekrar başlatır.
- Gelişmiş editör şarkı çalarken satır satır zaman atama, oynatma konumunu seçili satıra yazma, manuel zaman düzenleme, yeniden senkronlama ve Undo/Redo sunar. Tek satır zamanının değişmesi diğer satırları otomatik kaydırmaz.
- Söz yoksa “Şarkı Sözü Ekle” ve kısa bilgi gösterilir.
- LRC ayrıştırma/editleme kenar durumları uygulama testlerinde ayrıntılandırılır; metin düzenleme veri kaybettirmemelidir.

## 12. Video ve Canvas

### 12.1 Bağımsız video

Bir video UUID ile tek fiziksel dosya olarak saklanabilir ve birden fazla şarkıyla ilişkilendirilebilir. Ortak video alanları: kullanıcı tanımlı başlık (şarkı başlığından ayrı) ve isteğe bağlı açıklama. Şarkı-video ilişkisinde şarkıya özel not ve metin içindeki tıklanabilir zaman damgaları bulunabilir. Her video her şarkıdan 00:00'dan başlar; nottaki zaman damgası tıklanınca ilgili konuma seek eder, klip başlangıç/bitiş sınırı veya otomatik başlangıç yaratmaz.

Video modları tam ekran, uygulama içi pencere ve PiP'tir; mod değişiminde yeniden başlamaz. Videonun kendi sesi vardır; video açılırken müzik duraklatılır, kapanınca yalnız önceden çalıyorsa devam eder. Video ses seviyesi ve mute vardır. V1'de çoklu ses izi seçimi ve altyazı yönetimi yoktur.

### 12.2 Canvas

Şarkı başına en fazla 3 Canvas; her biri 3–10 saniye, sessiz ve döngülüdür. Kullanıcı aktif Canvas seçer. Tek kaynak biçim yükler; uygulama görüntüye uyarlar. FHD zorunlu değil, görünür pikselasyon kabul edilmez. Canvas yalnız tam ekran oynatıcıda bulunur; mini oynatıcı kapak gösterir. Müzik duraklatılsa bile Canvas devam eder. Şarkı değişince eski Canvas durur ve yenisi başlar. Tam ekrandan çıkınca Canvas durur; geri dönünce aynı oturum/kareden sürer. Kullanıcı Canvas arka plan oynatımını tamamen kapatabilir. Mod değişimi aynı Canvas oturumunu sürdürür. Silme/değiştirme eski Canvas'ı Çöp Kutusu'na alır; geri yükleme diğer Canvas ve aktif seçim durumunu gereksiz değiştirmez.

## 13. Arama

Tek arama alanı şarkı, sanatçı, albüm, tür, liste ve söz metnini arar. **[KARAR — 18.12.2026]** Sanatçı adı eşleşince sanatçı profilinin yanında onun birincil veya konuk olduğu şarkılar ve albümleri de gelir; albüm ve tür adı eşleşince o albümün ve türün şarkıları gelir. Adı eşleşen şarkılar bu ilişkili şarkılardan önce sıralanır. Kütüphane sayfasındaki arama kutusu da şarkı adından sonra sanatçı, konuk sanatçı ve albüm adına bakar. İsim araması tek kelimeyle çalışır; söz araması en az iki kelime ister. Söz sonucu “Şarkı sözü eşleşmesi” olarak etiketlenir; tıklama şarkıyı açar, otomatik eşleşme satırına atlamaz. Varsayılan tüm içerik tipleri; içerik tipi filtreleriyle daraltma. Sonuç sırası: tam eşleşme, baştan eşleşme, içerikte eşleşme, söz eşleşmesi; kendi içinde uygun alaka sırası. Türkçe aksan/diakritik duyarsız: `sarki` → `şarkı`, `cagri` → `çağrı`. `artist:`, `album:`, `genre:` sözdizimi v1'de yok; görsel filtre kullanılır. Debounce 250–300 ms; eski sorgular iptal edilir. Son 10 sorgu hesap bazında saklanır; tek tek/tümü temizlenir. Hover hızlı oynat/favori; sağ tık menü; çoklu seçim desteklenir. Sonuç yoksa açıklama, sorguyu değiştirme/filtre temizleme ve şarkı aramasında içe aktarma kısayolu gösterilir.

Arama indeksi ayrı, şifreli ve yeniden oluşturulabilir türetilmiş veridir; kaynak değildir. İndeks bozuk/yoksa JSON'dan yeniden kurulur. İndeks yazımı başarısızsa JSON kaydı korunur ve indeks bayat olarak işaretlenir; geçici JSON fallback kullanılabilir.

## 14. Dinleme geçmişi ve istatistikler

Her dinleme denemesi olay olarak kaydedilir: Song UUID, başlangıç/bitiş UTC, gerçek çalınan süre, başlangıç/bitiş pozisyonu, oturum durumu. Dinlenme sayısı eşiği: en az 30 saniye; 60 saniyeden kısa şarkıda en az yarısı. Gerçek çalma süresi sayılır; seek ile atlanan ve duraklatılan süre sayılmaz. Tekrar ayrı olaydır.

Geçmiş aylık dosyalara ayrılabilir (`History/YYYY/MM`). UI tek kronolojik liste sunar, en yeni ilk; alternatif ters sıralama yok. Gün bazında gruplama, kapak, şarkı, sanatçı, saat ve gerçek süre gösterilir. Filtreler şarkı/sanatçı/albüm/tarih ve birleşiktir. Toplu silme/tümünü silme vardır; Undo mümkündür (Ctrl+Z, son 20 işlem); uygulama kapanınca veya işlem listeden düşünce kalıcı silinmiş sayılır. Dinleme geçmişi günlük/haftalık/aylık/yıllık grafiklerde gösterilebilir; çizgi, sütun, yatay çubuk, pasta/halka ve alan grafik türleri desteklenir. Grafik türü ve tarih aralığı değiştirilebilir; veri noktası seçimi ayrıntı gösterir. Pano düzeni özelleştirilebilir ve varsayılana döndürülebilir. Şarkı/artist/album/medya etkilenmez. Şarkı silinirse geçmiş olayında o anki şarkı/sanatçı/albüm snapshot'ı korunur.

İstatistikler geçmişten yeniden üretilebilir; reset istatistikleri geçmişi silmez. Geçmiş silme ilgili istatistikleri yeniden hesaplar. Grafik paneli kullanıcı tarafından eklenebilir/kaldırılabilir/sıralanabilir; varsayılan görünüme dönme vardır. Günlük/haftalık/aylık/yıllık gösterim, grafik tipi değiştirme ve veri noktası/bar seçerek ayrıntı görme desteklenir. Animasyon kapatılabilir ve performans/azaltılmış hareket tercihine uyar. Günlük/haftalık/aylık/yıllık/tüm zamanlar ve özel tarih aralığı; önceki eşdeğer dönem karşılaştırması varsayılan kapalı. Toplam dinleme, sayım, en çok dinlenen şarkı/sanatçı/albüm/tür, eğilimler, yıllık özet ve streak bulunur. UTC saklanır; streak ve günlük gruplama kullanıcının yerel saat dilimine göre hesaplanır; saat dilimi değişirse orijinal UTC olayları korunur.

Grafikler: çizgi, sütun, yatay çubuk, pasta/halka, alan. Grafik tipi ve seçenekleri değişebilir; veri noktası seçilerek ayrıntı açılabilir; animasyon kapatılabilir. İstatistik panosu kart/graph ekleme-kaldırma/sıralama destekler; varsayılan düzene döner. Hedefler günlük/haftalık/aylık; dinleme süresi ve farklı sanatçı sayısı gibi ölçütler. Bir defalık tamamlama bildirimi, tekrarsız; kutlama kapatılabilir. Hedef alanı gizlenince hedefler korunur; hedef geçmişi ayrı sıfırlanabilir.

İstatistik dışa aktarma yalnız Ayarlar alanındaki ayrı dışa aktarma bölümünden PDF/görsel/CSV/JSON; dinleme geçmişi CSV/JSON ayrı. Tarih aralığı ve veri tipi seçilir. Hedefler günlük/haftalık/aylık dönemlerde birden fazla oluşturulabilir, düzenlenebilir ve silinebilir; tamamlanma bildirimi bir kez gösterilir, kutlama bildirimi ayrıca kapatılabilir. Hedef alanı gizlense hedefler korunur; hedef geçmişi ayrı sıfırlanır. Streak günleri kullanıcının yerel saat dilimine göre hesaplanır; ham olay zamanları UTC kalır.

**[ONAYLANDI — 17.12.2026, Aşama 10]**
- Dinleme, başladığı yerel güne yazılır. Bir saniyeden kısa denemeler kaydedilmez; eşiğe ulaşmayanlar geçmişte görünür, sayıya girmez.
- Çöpteki veya silinmiş şarkı toplam süre ve sayılarda kalır; "en çok dinlenenler" listelerinde ve önerilerde görünmez, geri yüklenince döner.
- **[ONAYLANDI — 23.12.2026]** Geçmişi silme, Smart Mix'te öneri gizleme ve Smart Mix'i sıfırlama ortak geri alma listesindedir: mesajdaki düğme, Ctrl+Z ve Ctrl+Y ile geri alınır ve yinelenir. Liste bellektedir; uygulama kapanınca silme kesindir; birleştirme (Aşama 11) için yalnız kimlikler saklanır.
- Geçmiş bu sürümle başlar; önceki dinlemeler kaydedilmediği için yoktur.
- Demo'nun ilk kurulumunda ve sıfırlanınca 90 günlük örnek geçmiş ve iki örnek hedef gelir; istatistik sayfasında örnek olduğu yazar.

## 15. Çöp Kutusu, geri alma ve silme

Varsayılan saklama 30 gün; 7/14/30/60/90/180/sınırsız. Süre her öğenin silinme anından başlar. Öğeler en yeni silinen ilk; kalan süre; ad/sanatçı/silme tarihi sıralaması; arama ve birleşik filtre. Tekli/toplu geri yükleme ve kalıcı silme; tümünü boşaltma onay gerektirir. Toplu işlem raporu başarı/başarısız öğeleri gösterir. Süre dolan kayıtlar sonraki açılışta temizlenir ve bildirim gösterilir.

Şarkı Çöp Kutusu'na taşınınca müzik dosyası ve ilişkili medya da birlikte tutulur; albüm/liste bağlantıları kaldırılır; history snapshot korunur; istatistikler yeniden hesaplanır. Geri yüklemede önceki albüm/liste ilişkileri doğrulanır; geçersizse güvenli varsayılanlara düşülür ve raporlanır: eksik kapak varsayılan, eksik artist Unknown Artist, eksik album bağımsız Single, mevcut olmayan listeye bağlanmama.

Albüm silme şarkıları bağımsızlaştırır; artist silme birincil ilişkiyi Unknown Artist'e taşır ve konuk ilişkiyi kaldırır; liste silme şarkıları tutar. İlgisiz kayıtlar silinmez. Undo/Redo son 20 uygun geri alınabilir işlemdir; toplu işlem tek işlem sayılır. Kalıcı silme, hesap silme ve yedekten geri yükleme Undo kapsamı dışındadır. İşlem geçmişi ayrıca son 20 işlem/30 gün saklanır.

## 16. Dışa aktarma

Desteklenen çıktı: MP3, WAV, FLAC, M4A, OGG, WMA. JSON dışa aktarılmaz; en son metadata JSON'dan okunur ve desteklenen alanlar dışa verilen ses dosyasının tag'lerine yazılır. Desteklenmeyen alanlar raporda belirtilir. Tek şarkı tek ses dosyası; toplu işlem ZIP. ZIP: `Müzik/<BirincilSanatçı>/<Dosya>` ve `Dışa_Aktarma_Raporu.txt`. Konuk sanatçılar tag içinde; klasör yalnız birincil sanatçıya göre. Çakışan dosya adları `(1)`, `(2)` ile benzersizleştirilir; Türkçe karakter korunur, geçersiz dosya sistemi karakterleri temizlenir.

Eksik metadata alanı boş kalır; dışa aktarma sürer. İptal edilirse final ZIP oluşturulmaz ve geçici dosyalar temizlenir. Tek şarkı dönüşüm hatası diğerlerini durdurmaz; ZIP raporunda başarısızlık listelenir. Rapor tarihi, seçilen/başarılı/başarısız sayısı, nedenler ve toplam süreyi içerir. ZIP yalnız tüm işleme sonrasında geçerli biçimde hazırlanır.

**[ONAYLANDI — 17.12.2026, Aşama 11]**
- "Dışa aktar" şarkı, albüm, liste ve sanatçı menülerindedir. MP3 320, M4A 256, WMA 192 kbit/s, OGG kalite 9. Mulip'teki kopya zaten istenen biçimdeyse (FLAC, MP3 veya AAC/M4A) ses yeniden kodlanmadan aktarılır; bit hızı kaynağınki kalır (23.12.2026).
- Şarkı kapağı yoksa albüm kapağı, birden çok söz varsa etkin olan yazılır. Hangi bilginin yazılamadığı, dosya yeniden okunarak bulunur. Kişisel notlar hiçbir biçimde yazılmaz ve raporda belirtilir.
- Hiçbir şarkı aktarılamazsa dosya oluşturulmaz. Oluşan dosyaların şifresiz olduğu ekranda yazar. Demo'da, şifresiz ve şifreli hesaplarda çalışır.

## 17. Yedekleme ve birleştirme

Yalnız manuel yedekleme; otomatik yedekleme yoktur. Tüm hesap içeriği tek `.mylibrary` dosyasında: profil, müzik, artwork, video, Canvas, lyrics, JSON metadata, geçmiş, istatistikler, favoriler, listeler, ayarlar, Trash, operasyon geçmişi ve tombstone'lar. Varsayılan dosya adı `account_name.mylibrary`; kullanıcı kaydetme konumu/adı seçer. Büyük dosya akış tabanlı işlenir; medya gereksiz tekrar sıkıştırılmaz, JSON sıkıştırılabilir. Yedek yedekleme parolasıyla korunur; ana parola değişimi eski yedeği etkilemez. Yedekleme sırasında hesap kilitlenir ve oynatma durur; işlem iptal edilebilir; başarısız/yarım yedek geçerli gösterilmez; bütünlük doğrulaması zorunludur.

Geri yükleme mevcut hesaba birleştirme veya yeni hesap olarak içe aktarma sunar. Mevcut hesaba birleştirme kuralları: yalnız yedekteki kayıt eklenir; yalnız mevcut kayıt korunur; aynı UUID değişmişse en yeni `LastModifiedAt` kayıt kazanır; aynıysa no-op; yokluk tek başına silme demek değildir; tombstone silmeyi belirtir. History event UUID ile dedupe; olaylar ezilmez. İlişkiler bağımsız UUID kayıtlardır. Ayarlar ayrı anahtarlar bazında birleştirilir. Güvenlik sırları/cihaz özel anahtarları normal merge'e dahil edilmez.

Merge öncesi mevcut hesap snapshot'ı alınır; staging alanında doğrulama yapılır; atomik etkinleştirme/rollback gerekir. Rapor eklenen/güncellenen/değişmeyen/silme korunan/çakışan/başarısız kayıtları, önce/sonra sayıları kapsar. Yeni hesap olarak içe aktarmada yeni Account UUID ve yeni Master Key/parolalar/kurtarma anahtarı oluşturulur; medya ve müzik kayıt UUID'leri korunabilir; dosya anahtarları yeni Master Key altında yeniden sarılır; cihaz özel anahtarları aktarılmaz.

`.mylibrary` sürümlüdür. Yeni uygulama eski yedeği okuyup migration yapabilir; eski uygulama ileri sürüm yedeği açamaz ve kullanıcıya açıklama gösterir. Kaynak yedek dosyası migration sırasında değiştirilmez. Aynı Account UUID ile geri yükleme aynı hesabın kopyasıdır; bağımsız kopyalar otomatik senkronize olmaz.

**[ONAYLANDI — 17.12.2026, Aşama 11]**
- Yedekten önce yedekleme parolası sorulur. Yedek bitince hesap kendiliğinden açılır. Demo yedeklenemez.
- Yedeğin hesabı bu bilgisayarda varsa "birleştir" veya "ayrı hesap", yoksa "aynı hesabı kur" veya "ayrı hesap" seçilir. Aynı hesap kurulurken ana parola ve kurtarma anahtarı yenilenir, yedekleme parolası aynı kalır.
- Yalnız aynı hesabın yedeği birleştirilir. Başka hesabın yedeği ayrı hesap olur.
- Birleştirmeden önce ön izleme gösterilir. Yedekte kalıcı silinmiş kayıtlar adlarıyla listelenir ve onaylanırsa burada da silinir. Silindikten sonra değiştirilmiş kayıt silinmez, bildirilir.
- İşlem geçmişi (son 20 işlem, 30 gün) Ayarlar'dadır; demo'da da çalışır.
- **[ONAYLANDI — 23.12.2026]** Ayarlar'da açık alanın (hesap veya demo) diskte kapladığı yer gösterilir: şarkılar, videolar (Canvas dahil), görseller, diğer ve toplam. Sayfa açılınca diskten ölçülür, kaydedilmez. Hesaplarda yalnız Mulip'in yazdığı dosyalar sayılır.

**[ONAYLANDI — 18.12.2026, Aşama 13] Şifresiz hesabın yedeği.**
- Uzantısı `.mylibrary-open`, varsayılan adı `account_name.mylibrary-open`. Parolası yoktur; dosyayı alan herkesin onu açabileceği yedekten önce ekranda yazar.
- Müzik, video, Canvas, görsel, söz ve bütün kayıtları içerir; medya yeniden sıkıştırılmaz. Her dosyanın SHA-256 özeti yedektedir; değişen veya eksik dosya yedeği "bozuk" yapar.
- Geri yükleme ve birleştirme kuralları yukarıdakilerle aynıdır. Aynı hesap kurulurken parola isteğe bağlı yeniden sorulur.
- Şifresiz yedek yalnız şifresiz hesaba, şifreli yedek yalnız şifreli hesaba birleştirilir veya kurulur.

**[ONAYLANDI — 23.12.2026]** Ayarlar sayfasının sağında görünen bölümlerin adları durur; bulunulan bölüm vurgulanır, ada tıklanınca oraya gidilir; sayfa 640 pikselden darsa gizlenir. Tepsi menüsündeki işaretli "X ile tepsiye küçült" satırı bu ayarı kapatır: simge kalkar ve pencere açılır.

**[ONAYLANDI — 23.12.2026]** Tam ekranda alt sıra: kuyruk, uyku zamanlayıcısı, tam ekrandan çık (29.12.2026) | favori, karıştırma, önceki, oynat, sonraki, tekrar | ses | Canvas, sözler. En dıştaki simgelerin kendisi üstteki sürelerin dış sınırında başlar ve biter; oynat ekranın ortasında, ses tekrar ile Canvas'ın tam ortasındadır.

**[ONAYLANDI — 28.12.2026, 1.1.1]** Boş yere sol tıklamak listelerdeki seçimi bırakır; düğme, yazı alanı, satır, kaydırma çubuğu, sütun başlığı ve oynatıcı çubuğu boş yer sayılmaz, içe aktarma listesinin seçimi korunur. Albüm sayfasındaki şarkılar albüm sırası, ad, sanatçı, süre veya eklenme tarihine göre gösterilir; albüm sırası dışında sürükleme ve disk başlığı yoktur. Tam ekran oynatıcıda fare 3 saniye durunca imleç gizlenir; Ayarlar'dan kapatılabilir (varsayılan açık), açılan menü ve panellerin içinde gizlenmez. "Tam ekran oynatıcıya izin ver" ayarı (varsayılan açık) kapatılınca müziğin tam ekran oynatıcısı bütün ekranı değil, yalnız Mulip penceresini kaplar ve pencerenin kendi düğmeleri görünür kalır. Tam ekranda çarpı yoktur; alt sıradaki düğme veya Esc ile çıkılır (29.12.2026). Tam ekran video bu ayardan etkilenmez. Ayarlar en üstten açılır.

**[ONAYLANDI — 02.01.2027, 1.1.2]** Sanatçı sayfasındaki şarkılar sıralanabilir. Şarkı listesinde sıralama, ters sıra veya gruplama değişince liste başa döner. "Çalma listesine ekle" menüsünde seçili şarkıların hepsinin bulunduğu listeler işaretlidir; böyle bir listeye yeniden eklemek değişiklik yapmaz ve uyarı gösterir.

**[ONAYLANDI — 23.12.2026]** Kuyruk listesi en üstteyken önceki şarkıya dönülürse liste en üstte kalır; aşağı kaydırıldıysa bakılan satırlar yerinden oynamaz. Ana Ekran bir kez kurulur ve hesap açık kaldıkça gizli bekler; her açılışta en üstten başlar.

## 18. Yardım, loglar ve hata raporları

Yardım/online olmadan: kullanıcı kılavuzu, kısayollar, SSS, sürüm/teknoloji, GitHub linki (yalnız tıklayınca açılır), geliştirici iletişim e-postası. E-posta adresi merkezi yapılandırmada sonradan belirlenir.

**[ONAYLANDI — 23.12.2026]** Menüde Yardım'ın altında ayrı bir **Hakkında** sayfası vardır: sürüm, lisanslar ve iki sürümün kısa notları: en yeni sürüm ve ondan önceki son özellik sürümü (ör. 1.1.2 ve 1.1.1; karar 02.01.2027). Özellik sürümü, a.b.c numarasında a veya b değerinin ilk kez yayımlandığı sürümdür (`Resources/Notes.*.md`); "Daha fazla detay görüntüle" sürüm seçilen ayrıntılı değişiklikler penceresini açar; metni `Güncelleme Notları.md` dosyasının kendisidir (İngilizcesi `Resources/Changes.en.md`). İstenirse aynı dosya GitHub'da da açılır. Ayarlar'daki lisans bölümü buraya taşındı. Bu sayfada Mulip'in lisans durumu (tüm hakları saklı; kişisel kullanım ücretsiz, kaynak kodu görülebilir) ve "Built by KemilHoca" yazar; GitHub işaretli bu satır tıklanınca geliştiricinin GitHub sayfasını açar. Sürümlerdeki değişiklikler depodaki `Güncelleme Notları.md` dosyasındadır.

**[KARAR — 17.12.2026, Aşama 12]** İletişim adresi henüz belirlenmedi; `Services/AppInfo.cs` içine yazılana kadar e-posta düğmeleri görünmez. Yardım balonu görünmekle değil, bitirilince veya atlanınca "görüldü" sayılır; kapatılan balon sonraki açılışta yeniden gelir.

Teknik hata logları parola, key, kurtarma anahtarı veya kullanıcı medya içeriği tutmaz. Ayarlar > Hata Raporları: görüntüle, dışa aktar, sil. Kullanıcı isterse mail istemcisini açar ve raporu kendisi ekler; otomatik e-posta gönderimi yoktur. Loglar sonraki uygulama sürüm güncellemesine kadar saklanır; kullanıcı istediği zaman silebilir; güncellemeden önce dışa aktarabilir. Bildirim geçmişiyle karıştırılmaz.

## 19. Açık/teknik doğrulama kayıtları

- **[DOĞRULAMA]** Şifreli medya için rastgele erişimli blok formatı; gerçek player seek, dosya bozulması, sıra/truncation ve RAM testleri.
- **[DOĞRULAMA]** FFmpeg derlemesi, H.264/AAC codec seçimi ve tüm dağıtım lisansları.
- **[DOĞRULAMA]** Video yüzeyi, PiP ve Canvas: Windows'ta doğrulandı (17.12.2026). Ubuntu'da (WSL) testler geçti, gerçek ekran kartıyla denenmedi; macOS bekliyor.
- **[KARAR — 17.12.2026, Aşama 12]** Linux'ta video ve Canvas ekleme yalnız ekran kartının H.264 kodlayıcısı varsa açıktır; yoksa düğme kapalıdır ve nedeni yazar.
- **[AÇIK]** Filtreleri kaydetme özelliğinin v1 kapsamı; onay gelene kadar zorunlu gereksinim değildir.
- **[AÇIK]** Smart Mix varsayılan tür/keşif ağırlığı; kullanıcı ayarlayabilir, sabit 80/20 şart değildir.
- **[AÇIK]** Otomatik onarım için tümüyle kapatma kontrolü veya yalnız güvenli onarım modu; güvenli onarım varsayılan davranıştır, kullanıcıya sunulacak ayar detayı ürün tasarımında netleştirilir.
- **[ONAYLANDI — 16.12.2026]** Yerleşik tür kataloğu 48 türdür; adları ve sabit kimlikleri `src/Mulip.Core/Library/GenreCatalog.cs` içindedir. Listeye yalnız sondan ekleme yapılır.
  - **[KARAR — 21.12.2026]** İçe aktarılan dosyadaki tür adı, yerleşik türün yaygın başka adıysa ona bağlanır (Hip-Hop/Rap → Hip Hop, Soundtracks → Film Müziği). Aynı adlı özel tür varsa o kullanılır. Kütüphanedeki özel türler ve elle yazılan adlar değiştirilmez.
  - Yerel: Türk Halk Müziği, Türk Sanat Müziği, Arabesk, Fantezi, Özgün Müzik, Anadolu Rock, Türkçe Pop, Türkçe Rap, Oyun Havası, İlahi
  - Genel: Pop, Rock, Alternatif, Indie, Metal, Hard Rock, Punk, Grunge, Progresif Rock, Blues, Caz, Soul, Funk, R&B, Hip Hop, Rap, Trap, Reggae, Country, Folk, Latin, Disko
  - Elektronik: Elektronik, House, Techno, Trance, Dubstep, Drum and Bass, Ambient, Lo-fi, Synthwave
  - Diğer: Klasik, Opera, Film Müziği, Oyun Müziği, Çocuk Şarkıları, Enstrümantal, Dünya Müziği
- **[DOĞRULAMA]** Dosya sistemi desteği ve atomic replace davranışı platformlara göre doğrulanır.
