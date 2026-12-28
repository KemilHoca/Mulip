# MULIP — TASARIM SİSTEMİ ŞARTNAMESİ

**Belge:** 04 — Design System Specification (DSS)  
**Sürüm:** 1.0 — Birleştirilmiş çalışma sürümü

## 1. Tasarım ilkesi

Mulip iki ayrı görsel atmosfere sahiptir: açılış/hesap ekranları sinematik ve atmosferik; günlük ana uygulama ise sade, okunabilir ve işlevseldir. Görsel etki kullanılabilirlik, performans, erişilebilirlik veya veri açıklığının önüne geçemez. Estetik referanslardan yararlanılabilir ancak başka ürünlerin özgün tasarımları kopyalanamaz.

## 2. Marka ve renk

- Marka: Mulip; özgün M tabanlı sembol.
- Jade/turkuaz vurgu: `#00A878`.
- Koyu lacivert: `#111827`.
- Açık gri: `#F3F4F6`.
- Beyaz: `#FFFFFF`.
- Durum renkleri: başarı, bilgi, uyarı ve hata; uygun kontrastla tanımlanır.

Turkuaz yalnızca aktif navigasyon, seçili öğeler, oynatma kontrolleri, ilerleme göstergeleri ve sınırlı vurgu alanlarında kullanılır. Yüzeyler çoğunlukla nötr kalır. Logo PS logosuna veya başka bir markaya benzemez.

**[KARAR — 18.12.2026, "yüzeyler nötr" kuralının yanına]** "Renk teması" (Ayarlar > Görünüm, varsayılan açık): zemin, kart, düğme ve kenarlıklar vurgu rengine hafifçe çalar (koyu temada %10–20, açık temada %2–10 pay; çok açık vurgular koyu temada önce koyulaştırılır) ve pencerenin sol üst köşesinden ortaya doğru kaybolan yumuşak bir vurgu rengi geçişi gelir. Kapalıyken koyu tema simsiyahtır (zemin `#000000`, kart `#121212`, üzerine gelince `#1F1F1F`, yazı beyaz, soluk yazı `#B3B3B3`); açık tema bugünkü gri tonlarında kalır. Yüksek kontrast her ikisinin de önüne geçer. Her vurgu rengi, her iki durumda ve her iki temada kontrast testinden geçer.

## 3. Tipografi

Plus Jakarta Sans uygulamayla birlikte paketlenir; Türkçe ve İngilizce karakterleri test edilir. Başlıklar SemiBold/Bold; şarkı ve sanatçı adları Medium/SemiBold; menü ve gövde Regular/Medium; yardımcı metinler Regular kullanır. Merkezi hiyerarşi Display, H1–H3, Subtitle, Body, Label, Caption ve Helper stillerinden oluşur. Spotify'ın yuvarlak ve modern tipografik hissi yalnızca estetik referanstır; Spotify Mix yazı tipi kullanılmaz.

## 4. Köşe yuvarlama, boşluk ve yüzey

- Büyük kart/panel: 12–16 px.
- Buton/arama alanı: 8–10 px.
- Etiket: 6–8 px.
- Avatar: uygun yerde tam daire.
- Minimal tasarımla seçici premium glassmorphism birleştirilir; her panel cam yüzey olmaz.
- Gölge ve katman etkisi hafiftir; aşırı parlama, bulanıklık ve gereksiz kart çerçeveleri kullanılmaz.
- Boşluk, köşe yuvarlama, gölge ve kenarlık değerleri merkezi tasarım değişkenlerinden gelir; her sayfa keyfî değer üretmez.

## 5. Tema ve yoğunluk

Koyu (varsayılan), açık ve işletim sistemini takip et seçenekleri bulunur. Vurgu rengi varsayılan Jade'dir; hazır renk veya özel renk seçimi ve varsayılana dönme bulunur. Arayüz ölçeği küçük/normal/büyük; yoğunluk rahat/standart/kompakt; yazı boyutu ayrıdır. Tema, yoğunluk, arayüz ölçeği ve yazı boyutu birbirinden bağımsızdır. Tema uygulama çalışırken değişebilir; yeniden başlatma gerektirmez.

Her tema navigasyonu, kartları, tabloları, formları, diyalogları, bildirimleri, oynatıcıyı, sağ paneli, şarkı sözlerini, ayarları ve tam ekran görünümü kapsar. Durum yalnızca renkle anlatılmaz; ikon, metin veya şekil gibi ek göstergeler kullanılır.

## 6. Ana pencere iskeleti

- Sol navigasyon varsayılan olarak geniştir (ikon + metin); daraltılabilir (ikon + araç ipucu). Son tercih hesap bazında saklanır.
- Orta içerik alanı pencere boyutuna uyum sağlar.
- Alt oynatıcı normal sayfalarda sürekli görünür.
- Sağ “Şu An Çalıyor” paneli varsayılan açık, yeniden boyutlandırılabilir ve tek hareketle açılıp kapanabilir. Dar pencerede otomatik gizlenir; son durumu saklanır. Sekmeler: Şimdi Çalıyor, Kuyruk, Şarkı Sözleri, Sanatçı. Sıra ve görünürlük özelleştirilebilir.
- Pencere boyutu/konumu, kullanılan ekran, normal/tam ekran durumu ve çoklu monitör tercihi saklanır. Önceki monitör yoksa ana ekranda güvenli sınırlar içinde açılır.

## 7. Ana ekran

Karşılama alanında saat bazlı selamlama, hesap fotoğrafı/adı, şarkı-albüm-sanatçı sayıları ve son çalınanlara hızlı erişim bulunur; alan gizlenebilir. Bölümler: hızlı erişim, favori şarkılar/sanatçılar/albümler/çalma listeleri, son eklenenler, son çalınanlar, en çok çalınanlar, sık dinlenen sanatçılar, son dinlenen albümler ve Kişisel Keşif. Bölümler hesap bazında sıralanabilir, gizlenebilir ve gösterilebilir. Varsayılan olarak 10 öğe gösterilir; yatay kaydırma ve “Tümünü Gör” bulunur; sayı değiştirilebilir.

Hızlı erişim rastgele şarkı, son dinlemeye devam, favorileri oynat, karıştır ve son açılan çalma listesini açma seçeneklerini içerir; kullanıcı sıralayabilir/gizleyebilir.

Ana ekran arka planı varsayılan olarak geçerli/seçili kapaktan türetilen hafif renkleri yumuşak geçişle kullanabilir. Düz arka plan ve efekt yoğunluğunu değiştirme/tamamen kapatma seçeneği bulunur. Efekt tam ekran oynatıcıda daha belirgin, ana ekranda hafif, diğer sayfalarda sade olmalıdır.

## 8. Kart ve liste dili

### 8.1 Şarkı/kütüphane satırı

Varsayılan kapaklı listede 1:1 görsel solda; şarkı adı, birincil sanatçı, albüm, süre ve isteğe bağlı sütunlar sağda yer alır. Boyut ve aralık çok sayıda şarkıyı gösterecek dengede olmalıdır. Hover durumunda hızlı işlemler gereksiz kalabalık yaratmadan görünür. Çoklu seçim açıkça ayırt edilir; sağ tık bağlam menüsü açar. Çöp Kutusu öğeleri gri görünür ve oynatılamaz. Izgara ve kompakt liste alternatifleri bulunur. Sütun görünürlüğü/sırası/genişliği uygulandığı ölçüde saklanabilir.

**[KARAR — 18.12.2026]** Çalan şarkının satırı ve kartı vurgu rengiyle işaretlenir, ama üzerindeki oynat düğmesinin üçgeni kendi rengini korur (ızgarada vurgu rengi düğme üzerinde açık renk üçgen); üçgen düğmenin içinde kaybolmaz.

### 8.2 Albüm ve çalma listesi kartları

Varsayılan kart yataydır: kapak solda, metadata sağdadır. Orta yoğunlukta ve kompakt olmalıdır. Kartın tamamı ilgili sayfayı açar; hover oynat düğmesini gösterir; oynat düğmesi anında başlatır. Varsayılan olarak uzun, dikey kare kart kullanılmaz.

### 8.3 Sanatçı kartları

Ekrana uygun kare veya dairesel görsel kullanılabilir. Sanatçı adı ve kısa özet gösterilir; kütüphanenin aynı görsel dili korunur.

### 8.4 Kapak ve görseller

Şarkı/albüm kapakları 1:1 oranındadır; doğal renkler korunur, hafif yuvarlatılmış köşeler kullanılır, gereksiz çerçeve/efekt eklenmez. Albüm özel kapağı ile şarkı kapağı birbirinden bağımsızdır. Otomatik kolaj yapılmaz. Varsayılan albüm görseli özel kapak olarak kaydedilmez. Galeriler büyük ana görsel ve küçük ön izlemeler gösterir; görüntüleyici önceki/sonraki gezinmeyi destekler.

## 9. Arama arayüzü

Spotify'ın kompakt birleşik arama yaklaşımından esinlenen tek arama alanı kullanılır; özgün tasarım korunur. Sonuçlar içerik türüne göre gruplanır. Şarkı sözü eşleşmeleri “Şarkı sözü eşleşmesi” etiketiyle görünür. İçerik türü için görsel filtreler, hover oynat/favori, bağlam menüsü ve çoklu seçim işlemleri bulunur. Boş durumda “Sonuç bulunamadı”, sorgu/filtre önerisi ve şarkı sorgusunda “Yeni Şarkı İçe Aktar” kısayolu gösterilir. v1'de `artist:` gibi metinsel sorgu sözdizimi kullanılmaz; görünür filtreler kullanılır.

## 10. Oynatıcı

### 10.1 Alt oynatıcı

Kapak, şarkı/sanatçı adı, favori, oynat/duraklat, önceki/sonraki, ilerleme, ses ve tam ekran girişini sürekli gösterir. Navigasyon değişiminde sıfırlanmaz.

### 10.2 Tam ekran

Büyük, merkezî kapak veya Canvas; altında şarkı/sanatçı/albüm; alt alanda ilerleme ve kontroller bulunur. Kapaktan türetilen ortam arka planı yumuşak geçiş yapar; efekt kapatılabilir veya yoğunluğu ayarlanabilir. Birincil kontroller önceki, belirgin merkezî oynat/duraklat ve sonraki; karıştır/tekrar daha küçük; ses/kuyruk ikincil kontrollerdir. Ek bilgiler gerektiğinde açılır.

**[KARAR — 18.12.2026]** Sözler paneli sağdan, sıra paneli soldan açılır; ikisi ayrı ayrı veya birlikte açılabilir. Kapak ve altındaki yazılar ortada kalır. İçeriğin iki yanına panel genişliği kadar eşit boşluk bırakılır: geniş ekranda hiçbir şey kaymaz, dar ekranda kapak küçülür. Pencere çok darsa kapağa en az 280 piksel kalır ve panel içeriğin kenarını örter. Kapağın küçülüp büyümesi 0,25 sn sürer; "Hareketi azalt" açıkken anında olur.

**[KARAR — 18.12.2026]** Alt sıradaki düğmeler panellerin açıldığı tarafa uyar: önce sıra düğmesi (sol panel), sonra sözler düğmesi (sağ panel). Sözler düğmesinin simgesi satırlar ve notadır (23.12.2026; önce mikrofondu); sıra simgesi değişmez. Açılan panel, sayfa geçişindeki gibi 0,2 sn'de belirir ve 10 pikselden yukarı süzülür (yandan değil, aşağıdan); "Hareketi azalt" açıkken anında görünür.

### 10.3 Canvas sunumu

Mod A: albüm kapağı önde, Canvas arka planda. **[KARAR — 18.12.2026]** Arka plandaki Canvas artık bulanık değildir: tam çözünürlükte, oranı korunarak alanı doldurur ve üstüne yarı saydam (%50) tema rengi gelir; yazılar okunur kalır. Mod B: Canvas önde, kapak arka planda. Mod değişimi aynı Canvas oturumunu/kareyi korur. Canvas sessizdir ve müzik duraklatılsa da sürer. Tam ekrandan çıkınca durur; tekrar girince önceki oturum/kare konumundan sürer. Mini oynatıcı her zaman kapak gösterir.

## 11. Şarkı sözleri görünümü

**[KARAR — 18.12.2026, eski hiyerarşinin yerine]** Çalan satır beyaz, söylenmiş (önceki) satırlar gri, sıradaki satırlar siyahtır. Bütün satırlar aynı boydadır; çalan satır büyütülmez. Satırlar çalan satırdan uzaklaştıkça solar (2. satır %80, 3. satır %62, daha uzağı %45 görünürlük). Zamanı eşlenmemiş sözde çalan satır olmadığından bütün satırlar açık renkte, tam görünür kalır. Satır değişince renk ve görünürlük 0,3 sn'de yumuşakça değişir ve liste 0,4 sn'de kayar; "Hareketi azalt" açıkken geçişler yoktur. Bu hiyerarşi iki temada da korunur; arka plan okunabilir kontrastı sağlamak için uyarlanır. Manuel kaydırma otomatik takibi durdurur; “Aktif Satıra Dön” takibi başlatır. Söz yoksa basit ekleme seçeneği ve açıklama gösterilir. Gelişmiş düzenleyici aynı okunabilir hiyerarşiyi ve görünür zaman damgası kontrollerini kullanır.

## 12. Bağlam menüsü, sürükle-bırak ve toplu işlem geri bildirimi

Bağlam menüsü seçili öğeye göre davranır ve geçersiz komutları gizler. Sürükleme ön izlemesi imleci takip eder; geçerli hedef vurgulanır, geçersiz hedef belirtilir; çoklu seçim adedi gösterilir.

**[KARAR — 18.12.2026]** Tek satır sürüklenirken (çalma sırası, çalma listesi, albüm, ızgara kartları) diğer satırlar 0,18 sn'de yumuşakça kayarak yer açar; sürüklenen satır bırakılacağı yerde yarı saydam görünür. Taşıma fare bırakılınca yapılır; çalma sırası artık sürüklerken anında yer değiştirmez. Birden çok satır sürüklenirken hedef satır vurgulanır. "Hareketi azalt" açıkken satırlar beklemeden yerini alır.

**[KARAR — 18.12.2026]** Orta tuşla otomatik kaydırma (tarayıcılardaki gibi): kayabilen bir alanda orta tuşa basılan yere yön okları olan yuvarlak bir işaret çıkar; fare işaretten uzaklaştıkça sayfa o yöne daha hızlı kayar. Tıklayıp bırakınca kaydırma sürer; sonraki tıklama (altındaki düğmeye ulaşmadan), tekerlek veya Esc durdurur. Basılı tutup sürükleyince tuş bırakılınca durur. Her adım çizim tarafında 40 ms'ye yayılır; satır hazırlanırken oluşan takılma görünmez (28.12.2026). İşlem sonucu ve uygun olduğunda geri alma olanağı bildirilir. Toplu metadata değişiminde etkilenecek alanlar ve kayıtlar açıkça gösterilir. Silme onayı sonuçları açıklar; örneğin albüm silinince şarkıların Single olacağı, ancak şarkıların korunacağı belirtilir.

**[TEKNİK KARAR — 28.12.2026]** Uygulama simgesi 16–256 piksel arasında 16 boyda çizilir; Windows'un %100–%200 ölçekte istediği boylar hazırdır. Windows'ta pencerenin kendi görev çubuğu kimliği vardır; yoksa Başlat menüsündeki kısayolun simgesi vurgu rengini örter. Medya kutusu bu kimliği almaz, görünmeyen ayrı bir pencereye bağlanır; yoksa kutuda "Bilinmeyen uygulama" yazar.

**[ONAYLANDI — 23.12.2026]** Kaydırma çubuğu ince (4 piksel) ve yuvarlak uçludur, üzerine gelince 8 piksele kalınlaşır. Ok düğmesi ve zemin yoktur; tutulabilen alan 16 pikseldir.

## 13. Formlar ve diyaloglar

Alan etiketleri açık, zorunlu alanlar işaretli, doğrulama ilgili alanın yanında ve hata mesajları teknik olmayan dilde olmalıdır. Düğmeler tutarlı yerleşir. Uzun işlemler ilerleme, mevcut aşama, etkilenen öğe sayısı ve durdurma seçeneği gösterir. Geri alınamayan işlemler açık onay ister. Kritik olmayan bildirimler için engelleyici diyalog kullanılmaz.

## 14. Açılış ve giriş deneyimi

PS5 yalnızca atmosferik referanstır; logo, menü veya hareket kopyalanmaz. Çok koyu siyah/lacivert alan, farklı büyüklükte küçük parçacıklar, yavaş süzülme/parlama/sönme, hafif turkuaz/zümrüt yansımalar, sis/ışık huzmeleri ve merkezde özgün Mulip logosu kullanılır. Büyük gradient baloncuklar kullanılmaz. Hesap oluşturma adımlarında parçacık yönü/yoğunluğu/ışık dağılımı hafifçe değişir; geçişler kesintisizdir. Kullanıcı etkileşimdeyken parçacıklar sürer.

**[KARAR — 18.12.2026, "çok koyu alan" kuralının yerine]** Açılış ekranının altında tema (koyu/açık) ve hazır vurgu renkleri seçilir; ekranın zemini, üstten gelen ışık ve parçacıkların renkleri bu seçime uyar ve yeni hesap bu seçimle açılır. Parçacık sayısı 110'dan 150'ye çıktı. Yeni hesap dört adımdır: hesap adı → ana parola → yedekleme parolası → görünüm ve konum; ardından kurtarma anahtarı gelir. Her adımda yalnız o adımın alanları sınanır, Geri önceki adıma döner ve yazılanlar kalır. Kartın üstünde "Adım 2 / 4" yazısı ve ilerleme çubuğu bulunur; adım değişince içerik 0,2 sn'de belirir ve parçacık alanı her adımda bir parça sola ve yukarı kayar (yaklaşık 0,6 sn'de). "Hareketi azalt" açıkken içerik ve parçacıklar beklemeden yerini alır.

Başarılı girişte parçacıklar sinematik biçimde dağılır ve ana arayüz görünür; ani kesilme veya gereksiz bekleme olmaz. GPU hızlandırma ve kaynak kontrolü hedeflenir; azaltılmış hareket ve animasyonu kapatma tercihleri uygulanır. Ana arayüz sade kalır, sinematikleşmez.

## 15. Animasyon kuralları

Animasyonlar hafif, yumuşak, doğal, kısa ve engelleyici olmayan türde olmalıdır. Hover, navigasyon, panel açma/kapama, kart, oynatıcı geçişi, tema değişimi ve bildirimlerde kullanılabilir. Aşırı parlama, spring/bounce ve flaş efektlerinden kaçınılır. Azaltılmış hareket, gereksiz hareketi ve dekoratif parallax'ı kapatır.

**[KARAR — 18.12.2026]** Sayfa geçişi: yeni sayfa (ve açılış ekranından ana arayüze geçiş) 0,2 sn'de belirir ve 10 pikselden yukarı süzülür; eski sayfa hemen kaybolur, iki sayfa üst üste binmez. Açılır menüler, sağ tık menüleri ve açılır kutular 0,16 sn'de belirir. "Hareketi azalt" açıkken bu geçişlerin, satır kaymalarının ve sözlerin kaymasının hepsi kapalıdır.

**[KARAR — 18.12.2026]** Sayfa geçişi, sol menüdeki her sayfa değişiminde oynar; aynı görünümü paylaşan sayfalar (Sanatçılar/Albümler/Çalma Listeleri ile albüm/liste ayrıntısı) arasında geçişte de. Sağ paneldeki sekmeler (Sıra, Sözler vb.) değişince yeni sekmenin içeriği aynı kısa geçişle belirir.

## 16. Bildirim ve ses

Bilgi/uyarı/hata bildirimleri engelleyici olmaz ve müziği kesmez. Bilgi ve uyarı 2 saniye görünür (karar: 22.12.2026), hata kapatılana kadar kalır. Kritik hatalar kullanıcı kapatana kadar kalabilir. Bildirim geçmişi 7 gün saklanır. Arayüz sesleri varsayılan kapalıdır; bağımsız açma/kapama ve ses seviyesi bulunur. Bildirim sesi müziği kesmez.

## 17. İlk kullanım ve yardım balonları

İlk kurulum kısadır: karşılama, dil/tema, hesap oluştur/aç/geri yükle. Özellik ilk kullanıldığında isteğe bağlı bağlamsal yardım balonları gösterilir. Arka planı hafif karartır ve hedef kontrolü işaret eder; ileri/geri/atla/kapat seçenekleri vardır. İlerleme yalnız gerçek kullanıcı eyleminden sonra kaydedilir; keşfedilmiş ipuçları tekrar gösterilmez. Yardım bölümünden yeniden başlatılabilir. Uzun ve zorunlu eğitim turu yoktur.

**[KARAR — 18.12.2026]** Hedef kontrolün etrafındaki vurgu çerçevesi, balon açık kaldığı sürece kontrolü her ekran karesinde izler; sayfa geçişi veya kaydırma sırasında kayık ya da çift görünmez.

## 18. Erişilebilirlik ve yerelleştirme

**[ONAYLANDI — 21.12.2026]** İstatistik sıralamalarında tıklanan öğe açılır: sanatçı ve albüm kendi sayfasını, tür kütüphanedeki şarkılarını açar, şarkı çalmaya başlar (sıralamanın kalanıyla sürer). Tablo görünümündeki adlar ve klavyede Enter aynı işi yapar. Odak çerçevesi grafikte yalnız klavyeyle (Tab) gelince görünür, fareyle tıklayınca çıkmaz. Zaman grafiklerinde tıklama ayrıntıyı gösterir.

**[ONAYLANDI — 21.12.2026]** Tam ekranda yer daralınca önce söz ve sıra panelleri sınırlarına (260 piksel) kadar daralır, ancak ondan sonra kapak küçülür. **[KARAR — 22.12.2026]** İki panel her zaman aynı genişliktedir ve kapağın iki yanındaki boşluğa orantılıdır (yan boşluğun %85'i, en az 260, en çok 600 piksel). Ana ekran raflarında yatay kaydırma çubuğu kartların altındaki boşlukta durur.

Klavye gezinme, görünür odak, ekran okuyucu etiketleri, yüksek kontrast, azaltılmış hareket, yeterli hedef boyutu ve renk dışında anlamsal durum göstergeleri sağlanır. Türkçe/İngilizce çalışma anında değiştirilebilir. Görünüm dosyalarında metinler sabit yazılmaz; yerleşim metin uzamasına uyum sağlar; tarih/saat/sayı yerel biçime uyar. Ülke ve tür adları yerelleştirilir. İngilizce karşılığı olmayan özel tür İngilizce arayüzde Türkçe gösterilir.

**[KARAR — 22.12.2026]** Düğme ipuçları imleç düğmenin üstünde 0,7 sn durunca, düğmenin üst tarafında açılır; hiçbir ipucu tıklamayı engellemez, fare içinden geçer.

**[KARAR — 22.12.2026]** Seçilen vurgu rengi koyu ve açık temada bütün denetimlere, grafiklerin ilk serisine ve kapağı olmayan şarkının söz paneline uygulanır. Grafiklerdeki diğer seri renkleri sabittir; vurguya en yakın olanı kullanılmaz.

## 19. Tasarım değişkenleri ve tekrar kullanılabilir bileşenler

Merkezî değişken kategorileri: Colors, Typography, Spacing, Radius, Shadows, Borders, Animation, Iconography, Density ve Themes. Tekrar kullanılabilir bileşenler: birincil/ikincil/ikon/metin düğmeleri, SearchField, TextInput, Dropdown, ContextMenu, Modal/Confirmation Dialog, NotificationToast, SongRow/Cover, AlbumCard, ArtistCard, PlaylistCard, ProgressBar, PlayerControls, TabBar, Empty/Loading/Error State, SectionHeader, SettingsRow, Tooltip ve Popover. Bütün bileşenler merkezî tasarım değişkenlerini kullanır.

## 20. Kabul ve görsel kalite kontrolü

- Açık/koyu tema, kontrast, özgün logo ve Plus Jakarta Sans Türkçe karakterleri tutarlı olmalıdır.
- Navigasyon, kalıcı oynatıcı ve sağ panel dar pencereler/yüksek DPI dahil doğru yerleşmelidir.
- Kart/liste yoğunluğu, kare kapaklar ve her iki temadaki şarkı sözü hiyerarşisi korunmalıdır.
- Açılış parçacık animasyonu performans hedeflerini karşılamalı; azaltılmış hareket çalışmalıdır.
- Klavye gezinme, ekran okuyucu ve görünür odak test edilmelidir.
- Video yüzeyi/üst kontrol katmanları Windows, Linux ve macOS'ta kontrol edilmelidir; demo hesabı gerçek ürün arayüzünü ve çalışan davranışları göstermelidir.
