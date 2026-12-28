# MULIP — GELİŞTİRME VE TEST PLANI ŞARTNAMESİ

**Belge:** 05 — Development and Testing Plan (DTP)  
**Sürüm:** 1.0 — Birleştirilmiş çalışma sürümü  
**Referans tarihi:** 15 Aralık 2026

## 1. Yaklaşım ve teslim ayrımı

Mulip kapsamı geniştir; bütün özellikler tek seferde geliştirilmez. İki hedef aynı ürün kapsamında ancak farklı teslim kapılarıyla yürütülür:

1. **Akademik çekirdek:** 29 Aralık 2026 teslimine yönelik, öğretmen değerlendirme ölçütlerini karşılayan, çalışan, test edilmiş ve öğrencinin açıklayabildiği C# + Avalonia uygulaması.
2. **Nihai Mulip:** Akademik çekirdeğin üzerine hesap güvenliği, medya, oynatıcı, kütüphane organizasyonu, şarkı sözleri/video/Canvas, istatistik, Smart Mix, yedekleme ve dağıtımın aşamalı eklenmesi.

Akademik çekirdek, nihai ürünün atılacak bir demosu değil; aynı mimari ve veri modelinin ilk çalışan dilimidir. Bu dönemde şifreleme, video ve gelişmiş özelliklerin tamamlanması akademik teslim için ön koşul değildir. Sunum tarihleri 15 ve 17 Aralık 2026, nihai teslim tarihi 29 Aralık 2026'dır. Sunumdan sonra teslim sürümünde eksik kalan değerlendirme maddeleri önceliklendirilir.

## 2. Öncelik ve geliştirme sırası

### Aşama 1 — Proje temeli

- .NET/Avalonia çözümü; başlangıçta yalnızca gerekli projeler.
- MVVM, Dependency Injection, ana pencere iskeleti, navigasyon, tema ve yerelleştirme temelleri.
- Derleme ve test hattı.
- Kabul: `dotnet run`, ana pencerenin açılması, temel navigasyon ve doğru katman bağımlılıkları.

### Aşama 2 — Akademik kütüphane dikey dilimi

- Song varlığı ve UUID.
- CRUD: ekle, listele, ayrıntı görüntüle, seçili kaydı güncelle, seçili kaydı sil.
- Zorunlu alan/tür/aralık doğrulaması.
- Şarkı adına göre arama ve ilgili filtre + temizleme.
- Ekleme/güncelleme/silme sırasında JSON kaydı; yeniden açılışta yükleme; dosya yoksa boş liste.
- İşlem sonucu mesajları, silme onayı, seçim olmadan güncelleme/silmenin engellenmesi.
- Yinelenen isimlerin UUID ile ayırt edilmesi.
- Üniversite ödevinin bütün değerlendirme ölçütlerine göre kabul testi.

### Aşama 3 — Akademik teslim ve demo

- CRUD, JSON, arama ve doğrulama için birim/entegrasyon testleri.
- README: amaç, özellikler, .NET/Avalonia/paket sürümleri, önemli dosyalar, JSON kalıcılığı/yükleme, ön koşullar/kurulum/çalıştırma.
- Temiz bilgisayar/klasörde çalıştırma.
- Öğretmen sorularına prova: düğmeden C# metoduna akış, kayıt ve yükleme hatasını ayırma, yinelenen isimlerde UUID ile seçim.
- Gerçekçi örnek veriler içeren yerleşik şifresiz demo hesabı hazırlama; demo etkileşimleri gerçek çalışmalı, statik maket olmamalı.
- Sunum ve Git işlemleri kullanıcı kontrolündedir.

### Aşama 4 — Hesap ve güvenlik temeli

- Birden fazla yerel hesap, hesap kayıt defteri, ilk kullanımda oluştur/aç/geri yükle.
- Demo hesabı izolasyonu ve güncelleme sonrası veri devamlılığı.
- Master Key ve parola/kurtarma anahtarı zarfları.
- İşletim sistemi güvenli anahtar depoları ve cihaz kaydı.
- Hesap değiştirme/kilitleme/oturum yaşam döngüsü.
- Kabul: hesap izolasyonu, yanlış kimlik bilgileri, demo izolasyonu ve kurtarma senaryoları.

### Aşama 5 — Şifreli depolama ve bütünlük

- Dosya DEK'leri, JSON şifreleme, header, manifest ve sürümler.
- Atomik yazma/işlem günlüğü/kurtarma.
- Bütünlük taraması, güvenli onarım, raporlar, Çöp Kutusu/tombstone.
- Güvenlik incelemesi ve çökme testleri.
- Rastgele erişimli şifreli medya biçimi tasarımı onaylanmadan büyük medya dosyalarının üretim şifrelemesine geçilmez.

### Aşama 6 — Medya içe aktarma ve dönüştürme

- Metadata okuyucu, klasör tarama, üç aşamalı içe aktarma onayı, kaynak önceliği, toplu düzenleme.
- MP3 ve AAC -> olduğu gibi (23.12.2026), diğer ses -> FLAC, artwork -> JPG, video -> MP4, isteğe bağlı ReplayGain.
- En fazla iki eşzamanlı dönüştürme; ilerleme, durdurma/devam/iptal/aktarılanlarla bitir ve çökme kurtarma.
- Yalnız medya + kayıt tutarlılığı doğrulanmış dosya işlemi başarılı kabul edilir.

### Aşama 7 — Oynatıcı ve ses

- SoundFlow temel motoru (karar: Belge 02 §10.3), şifreli müzik biçimi prototipi, seek, oynatma durumu, kuyruk, sistem kontrolleri, EQ, crossfade, uyku zamanlayıcısı ve tam ekran.
- Kabul kapısı: Windows/Linux/macOS üzerinde şifreli sesin rastgele konumdan oynatılması, bütünlük, bellek ve performans testleri.

### Aşama 8 — Kütüphane organizasyonu

- Sanatçı, albüm, çalma listesi, favoriler, tür/ülke, parça/disk numaralandırması, toplu düzenleme, özel sıralama ve Çöp Kutusu entegrasyonu.
- İlişki kayıtları bağımsız yönetilir.
- Geri al / yinele (son 20 işlem).

### Aşama 9 — Şarkı sözleri, video ve Canvas

- TXT/LRC sürümleri ve senkronizasyon düzenleyicisi.
- Şarkı ilişkisine özel not/zaman damgaları olan paylaşımlı video varlığı.
- PiP/tam ekran/uygulama içi video, şarkı başına en fazla üç Canvas.
- Sağ panelin dört sekmesi; sırası ve görünürlüğü ayarlanır (Belge 01 §4).
- Kabul kapısı: Avalonia video yüzeyi katmanları, yerel bağımlılıklar, ses/oturum kuralları ve kaynak kullanımı.

### Aşama 10 — Arama, geçmiş, istatistik, keşif ve Smart Mix

- Şifreli arama indeksi ve yeniden oluşturma.
- Dinleme olayı modeli ve anlık metadata görüntüsü.
- İstatistikler, pano, hedefler, streak, yıllık özet ve dışa aktarma.
- Yerel kural tabanlı Kişisel Keşif ve Smart Mix.
- Ana ekran (Belge 01 §4): bölümlerinin çoğu dinleme geçmişine dayandığı için bu aşamadadır.
- Dinlenme sayısına göre sıralama; sanatçı, albüm ve liste istatistikleri.
- Hesaplara şifreli profil fotoğrafı (Belge 04 §7).
- Kabul kapısı: tekrar/seek süre hesabı, saat dilimi davranışı, indeks kurtarma ve manuel kuyruk önceliği.
- Dinleme, istatistik ve öneri yapıları gerçek hesaplarda şifreli ve testlidir.

### Aşama 11 — Yedekleme ve birleştirme

- Sürümlü `.mylibrary` kapsayıcısı, yedekleme parolası zarfı, akış tabanlı paketleme.
- Geri yükleme hazırlık alanı, anlık görüntü, kayıt/ilişki/tombstone birleştirme, yeni hesap olarak geri yükleme ve rapor.
- Kabul kapısı: güç kesilmesi/iptal/düşük disk alanı/bozuk yedek testleri; mevcut hesaba zarar verilmemesi.

### Aşama 11'e eklenen — Müziği dışa aktarma

- Belge 01 §16: tek şarkı ses dosyası, toplu işlem ZIP ve rapor.
- Kalıcı işlem geçmişi (Belge 03 §17).
- Yedek; kayıtları, görselleri, sözleri, geçmişi ve Aşama 14'ten beri müzik, video ve Canvas'ı taşır.

### Aşama 12 — Yayın kalitesi ve dağıtım

- Daha önce hiçbir aşamada yazmayan özellikler: vurgu rengi, arayüz ölçeği, yoğunluk ve yazı boyutu, pencere konumunu hatırlama, bildirim düzeyleri, geçmişi ve sesleri, yardım balonları (Belge 01 §5); uygulama içi kılavuz ve hata raporları (Belge 01 §18).
  - **Tamamlandı (Bölüm 1, 17.12.2026):** bu maddedekilerin hepsi. Yalnız Windows'ta denendi.
- Hesaplarla ilgili kalan işler: hesap silme ("başka cihazda devam et" ve "bir daha kullanmayacağım", Belge 03 §15), hesap klasörünü uygulama içinden taşıma (Belge 03 §18), Master Key yenileme (Belge 03 §15).
  - **Tamamlandı (Bölüm 2, 17.12.2026).** Kesinti, iptal, dolu disk ve çıkarılan disk testlerde yazılımla canlandırıldı; gerçek elektrik kesintisi ve gerçek harici diskle denenmedi.
- Erişilebilirlik, yerelleştirme, performans, güvenlik, lisans denetimi, kurulum paketleri, taşınabilir paket ve kullanıcı kılavuzu.
- Windows Portable ZIP/EXE + Installer; macOS DMG; Linux AppImage/DEB.
- .NET çalışma zamanı uygulamayla birlikte dağıtılır; yerel FFmpeg ve işletim sistemi bağımlılıkları ayrıca belgelenip paketlenir/kurulur.
- GitHub sürümleri manuel yayımlanır; otomatik güncelleme yoktur.
  - **Yazıldı (Bölüm 3, 17.12.2026):** platform servisleri, erişilebilirlik ve taşma testleri, performans ölçümü, lisans metinleri, paketler ve GitHub iş akışları. Windows ve Ubuntu (WSL) paketleri denendi. **Açık kalanlar:** macOS'un tamamı, gerçek Linux bilgisayarda uyku, tepsi ve video ekleme, ekran okuyucuyla kullanım, GitHub iş akışlarının ilk çalışması. Ayrıntı: `docs/Yayin_Kontrol_Listesi.md`.

### Aşama 13 — Şifresiz hesaplar

- Belge 01 §3.1 ve §17'deki 18.12.2026 kararları: sihirbazda "Hesabı şifrele", isteğe bağlı parola ve güvenlik sorusu, açılışta hesap listesi, şifresiz hesapta müzik/video ve dışa aktarma, `.mylibrary-open` yedeği, birleştirme ve geri yükleme.
- Şifreli hesabın kodu değişmez; şifreli hesapların hiç düz metin dosya yazmadığı güvenlik testleri sürer.
- Kabul kapısı: şifresiz hesapta içe aktarma ve oynatma; yedeğin kurcalanınca "bozuk" sayılması; birleştirmenin her adımında kesintide eski veya yeni hesabın bütün kalması; şifreli ↔ şifresiz birleştirmenin reddedilmesi; Demo ve şifreli hesap izolasyonu.

### Aşama 14 — Şifreli hesaplarda müzik ve video

- Belge 01 §3.1'deki 28.12.2026 kararı; teknik yol Belge 02 §10.4, koşullar Belge 03 §5.
- Bu aşama sürerken başka yeni özellik eklenmez. 1.1.0 yalnız deneme sürümüdür ve yayımlanmaz; bu aşama, kullanıcının istediği küçük değişikliklerle birlikte 1.1.1'de yayımlanır (28.12.2026 kararı). Yayından önce son 1.1.1 paketi yeniden denenir.
- Kabul kapısı: Tink ile iki yönlü uyumluluk; bozma, kesme, yer değiştirme ve başka hesaba taşıma; her yazma adımında ani kapanma; diskte tanınabilir şifresiz içerik bulunmaması; çözülen sesin ve görüntünün şifresiz hesaptakiyle aynı olması; 1.0.1'in yeni hesabı açmaması; ayrı oturumda kod incelemesi; kullanıcının yaklaşık 1 haftalık denemesi.
  - **Yazıldı ve ayrı oturumda incelendi (28.12.2026).** Bulgular, ölçümler ve sınırlar: `docs/security/Sifreli_Muzik_Bicimi.md`. **Açık kalanlar:** kullanıcının denemesi, gerçek elektrik kesintisi ve çıkarılan disk, gerçek Mac ve Linux bilgisayar.

## 3. Üniversite değerlendirme ölçütleriyle eşleştirme

- **CRUD — 20 puan:** ekle/listele/ayrıntı/seçili kaydı güncelle/seçili kaydı sil. Kanıt: CRUD ekranı ve testler. Ekleme, 18.12.2026'dan beri "Şarkı Ekle" → İçe Aktar ile yapılır (elle, dosyasız kayıt kaldırıldı; Belge 01 §6). Kod yolu: `LibraryViewModel.Add` → İçe Aktar sayfası → `ImportService` → `LibraryService`.
- **Doğrulama — 10 puan:** zorunlu alanlar, geçersiz tür/değer, açık hata mesajı. Kanıt: geçersiz giriş senaryoları; şarkı güncelleme formunda (`SongValidator`).
- **Arama/filtre — 10 puan:** başlık arama, ilgili filtre ve temizleme. Kanıt: sorgu/filtre gösterimi.
- **JSON kalıcılığı — 20 puan:** ekle/güncelle/sil kaydı, açılışta yükleme, dosya yoksa boş liste. Kanıt: kapat/aç testi.
- **Arayüz geri bildirimi — 10 puan:** düğmeler, sonuç mesajları, silme onayı, seçim olmadan güncelleme/silme engeli. Kanıt: arayüz testi/gösterimi.
- **Teknik soru-cevap — 30 puan:** metotları bulma/açıklama, kayıt-yükleme ayrımı, UUID ile seçim. Kanıt: kod üzerinden anlatım.

Akademik sürüm toplam 100 puanlık ölçütlerin tamamını görünür biçimde göstermelidir. Temel rubrik davranışlarını kanıtlamak için harici müzik motoru, şifreleme veya gelişmiş medya özellikleri gerekli değildir.

## 4. Görevleri yürütme kuralları

- Her aşama küçük görevlere bölünür; bir görev tek bir tutarlı yeteneği tamamlar.
- Düzenleme öncesinde mevcut depo durumu ve kullanıcı değişiklikleri incelenir.
- Değiştirilecek dosyalar belirtilir; ilgisiz dosyalar yeniden yazılmaz.
- Uygulama, derleme, test, değişiklik farkını inceleme ve sonuç açıklaması birlikte yapılır.
- Onaylanmış bir gerekçe olmadan başarısız testler gizlenmez/devre dışı bırakılmaz/atlanmaz.
- Özellik sessizce çıkarılmaz ve işlevsiz sahte düğme bırakılmaz.
- Görünen bir düğme işlevsel olarak sunuluyorsa açıklanan eylemi yapar; henüz hazır değilse teslim edilmeyen geliştirme aşamasında kalır veya açıkça kullanılamaz olarak belirtilir.
- Kararlar, veri geçişleri, paket sürümleri ve lisans değişiklikleri belgelenir.
- Kod kullanıcı seviyesine uygun açıklanır: amacı, akışı, önemli sınıf/metodu, tasarım gerekçesi ve testi.

## 5. Test stratejisi

### 5.1 Birim testleri (xUnit)

Core/Application kuralları, doğrulayıcılar, kimlikler, sıralama/filtre, istatistik hesapları, Smart Mix puanlama, ilişki kısıtları, birleştirme algoritması ve biçim ayrıştırma.

### 5.2 Entegrasyon testleri

JSON depoları, atomik dosya yazımı, şifreli depo, manifest, medya dönüştürme, metadata etiketleri, arama indeksi, yedekleme/geri yükleme, Çöp Kutusu/kurtarma ve dosya sistemi etkileşimleri.

### 5.3 Arayüz testleri

Avalonia.Headless test edilebilir arayüz mantığı için kullanılır. GPU, oynatma, video, sistem tepsisi, aygıt kontrolü ve işletim sistemi güvenli deposu gerçek platform testleriyle doğrulanır.

### 5.4 Güvenlik testleri

Yanlış parola/kurtarma anahtarı, anahtar zarfı rotasyonu, değiştirilmiş şifreli metin/doğrulama etiketi, eksik/yeniden sıralanmış parça, bozuk header/manifest, demo izolasyonu, hesap izolasyonu, cihaz iptali, geçici dosya temizliği, günlüklerde sır bulunmaması ve yedek birleştirmede tombstone davranışı.

### 5.5 Dayanıklılık testleri

JSON yazma/içe aktarma/yedekleme/geri yükleme/parola değiştirme sırasında çökme; harici disk çıkarılması; disk dolması; bozuk dosya; eski arama indeksi; yarım medya; başarısız onarım ve güvenli geri alma.

### 5.6 Performans testleri

1.000/5.000/10.000 öğe; kapak önbelleği; arama; filtreleme; kütüphane açılışı; içe aktarma; oynatma; uzun süreli çalışma; 20 GB sınıfına kadar yedek testi. BenchmarkDotNet yalnız izole kod yolları için; uçtan uca süreler belgelenmiş donanım/işletim sistemi/veri üzerinde uygulama test düzeneğiyle ölçülür.

## 6. Performans hedefleri

10.000 şarkılık kütüphanede hedefler:

- Kullanılabilir açılış: en fazla 5 saniye.
- Kütüphane ekranı: en fazla 2 saniye.
- Normal arama: en fazla 500 ms.
- Filtreleme: en fazla 300 ms.
- Şarkı değiştirme: 1 saniyeden az.

Bunlar kabul hedefidir, gerçekleşmiş başarı iddiası değildir. Referans test sınıfı: en az 4 çekirdekli CPU, 8 GB RAM ve SSD; kesin CPU/depolama/işletim sistemi ile sıcak/soğuk önbellek koşulları kaydedilir. Bütünlük/indeks kontrolü bitmeden arayüz kullanılabilir olmalı; arka plan işleri oynatmayı takılmaya zorlamamalıdır.

**Ölçüm (17.12.2026, `PerformanceTests`):** Ryzen AI 7 350, 20 GB RAM, NVMe SSD, Windows 11, Release, sıcak önbellek, 10.000 şarkı, 800 sanatçı, 1.000 albüm; üç çalıştırmanın en yavaşı.

| İş | Süre | Hedef |
|---|---|---|
| Paketlenmiş uygulamanın penceresi (ilk / sonraki açılış) | 2,9 sn / 1,5 sn | - |
| Kütüphaneyi açma | 0,3–0,8 sn | toplam açılış 5 sn |
| Kütüphane ekranı | 74 ms | 2 sn |
| Kütüphanede arama (250 ms yazma beklemesi dahil) | 352 ms | 500 ms |
| Genel arama (275 ms yazma beklemesi dahil) | 401 ms | 500 ms |
| Filtre | 86 ms | 300 ms |
| Şarkı ekleme ve kaydetme | 540 ms | - |

Bilgisayar referans sınıftan (4 çekirdek, 8 GB RAM) hızlıdır; hedefler referans donanımda doğrulanmadı. Şarkı değiştirme süresi ayrıca ölçülmedi.

## 7. Platform test matrisi

Her sürüm adayı Windows, Linux ve macOS üzerinde test edilir: uygulama açılışı, JSON, hesap/güvenlik, OS anahtar deposu, ses/video, seek, tepsi/medya tuşları, yedekleme, kurulum/güncelleme/kaldırma, çoklu monitör ve dosya sistemi. Desteklenmeyen yerel bağımlılık/özellik açıkça belgelenir; yalnız derleme başarılı diye platform desteği iddia edilmez.

## 8. Demo hesabı test kapısı

Demo hesabı normal ilk kullanımda öne çıkarılmaz ancak sunum için erişilebilir, parolasız ve yalnızca sahte örnek veriler içeren şifrelenmemiş ayrı bir depoda bulunur. CRUD, arama, filtre ve uygulanmış ürün özellikleri gerçekten çalışır. Kullanıcı değişiklikleri uygulama güncellemeleri arasında korunur; varsayılan veri yalnız açık sıfırlama komutuyla yüklenir. Demo silinemez, gerçek hesap olarak dışa aktarılamaz veya dönüştürülemez; gerçek dosya/anahtarlara erişemez ve gerçek hesap demo deposunu devralamaz. Bu izolasyon her hesap/güvenlik değişikliğinde ve sürüm adayında test edilir.

## 9. Git politikası — zorunlu

Bütün Git işlemleri kullanıcı kontrolünde kalır. Claude Code veya otomatik araç commit, push, merge yapamaz; branch oluşturamaz/değiştiremez; kullanıcı değişikliklerini revert/reset edemez, üzerine yazamaz veya silemez; geçmişi amend/rewrite edemez. Git aşamasında araç durur, mevcut durumu ve kesin komutları açıklar, önerilen commit mesajını verir ve kullanıcının işlemini bekler. Araç Git üzerinde değişiklik yapmaz.

## 10. Derleme ve dağıtım

Geliştirme: `dotnet run`. Yayın: .NET çalışma zamanı uygulamayla birlikte gelen paket. Yerel medya ve işletim sistemi bağımlılıkları her platform için değerlendirilir. Windows taşınabilir ZIP/EXE ve kurulum paketi; macOS DMG; Linux AppImage ve DEB hazırlanır. Hesap verileri çalıştırılabilir dosyadan ayrı saklanır. Uygulamanın harici diskten çalıştırılması hesap klasörünü otomatik taşımaz. Hesap klasörü harici diskte olabilir; disk çıkarılırsa yazma/oynatma durur ve yeniden bağlama istenir; uygulama boş kütüphane açmaz veya kayıt defterini silmez.

Uygulama otomatik güncellenmez. Kullanıcı sürümü GitHub'dan indirir. Güncelleme gerçek hesapları ve demo içerikleri/kullanıcı değişikliklerini korumalıdır. macOS imzalama/notarization, Windows imzalama (kullanılırsa), Linux bağımlılıkları ve üçüncü taraf lisans/bildirim/kaynak yükümlülükleri yayın kapısıdır.

## 11. README ve kullanıcı dokümantasyonu

README; amaç, varsa ekran görüntüleri, gerçekleşen/planlanan olarak ayrılmış özellik listesi, .NET/Avalonia sürümleri, NuGet paketleri/lisansları, kurulum, çalıştırma, testler, proje yapısı, JSON kalıcılığı, demo erişimi, depolama/yedekleme özeti, bilinen kısıtlar ve paketleme talimatlarını içerir. Yalnız tamamlanmış özellikler kullanılabilir olarak tanıtılır; yol haritası özellikleri planlandı şeklinde etiketlenir.

## 12. Risk kaydı

- **Kapsam ve akademik takvim:** Önce CRUD/JSON/arama/doğrulama dikey dilimi tamamlanır; ileri ürün özellikleri teslimi bloke etmez.
- **Kripto ve medya:** Rastgele erişimli şifreleme prototipi, seek testleri ve FFmpeg codec/lisans envanteri yayın ön koşuludur. Şifreli medya ayrıca Belge 03 §5'teki yayın koşullarına bağlıdır (23.12.2026). Kalan risk: gözden kaçan bir açık kalabilir; kullanıcıya asıl dosyalarını saklaması önerilir.
- **Veri kaybı ve birleştirme:** Atomik yazma, işlem günlüğü, snapshot/rollback, UUID ilişkileri, tombstone ve çakışma raporu zorunludur.
- **Demo ve platform:** Demo deposu gerçek hesaplardan izole edilir; Windows/Linux/macOS gerçek sistem testleri ve Git kullanıcı kontrolü korunur.

## 13. Tamamlanma tanımı

Bir görev ancak derleme ve ilgili testler başarılıysa, bilinen veri kaybı gerilemesi yoksa, arayüz durumu/hata davranışı çalışıyorsa, doküman/README güncellenmişse, paket/lisans etkisi değerlendirilmişse, kod kullanıcıya açıklanmışsa ve değişiklik farkı incelenmişse tamamlanır. Git kullanıcı kontrolünde kalır. Bir aşama yalnız kabul ölçütleri ve gerileme testleri geçildiğinde tamamlanmış sayılır.
