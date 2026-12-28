# Mulip — Claude Code Project Instructions

Bu dosya Mulip deposu için kalıcı proje talimatıdır. Her oturumda önce bu dosyayı, ardından görevle ilgili şartname bölümlerini uygula.

## 1. Kaynak ve belge önceliği

- Ana şartname dizini: `docs/specs/`.
- Önce `docs/specs/00_OKU_BENI.md` dosyasını oku.
- Kullanıcıya sunulan özellik ve davranışlarda `01_Urun_Gereksinimleri.md` esastır.
- Katmanlar, proje yapısı ve teknik sorumluluklarda `02_Teknik_Mimari.md` esastır.
- Hesap, parola, anahtar, şifreleme, depolama, yedekleme ve kurtarmada `03_Guvenlik_ve_Veri_Yonetimi.md` esastır.
- Görsel dil ve etkileşimde `04_Tasarim_Sistemi.md` esastır.
- Aşamalar, test, teslim ve dağıtımda `05_Gelistirme_ve_Test_Plani.md` esastır.
- Akademik puanlama için `docs/academic/BPR213_Degerlendirme_ve_Teslim.md` dosyasını kullan.
- Belgeler çatışırsa sessizce seçim yapma. Çatışmayı, etkisini ve güvenli varsayılanı raporla. Kullanıcı onaylı ürün davranışını teknik kolaylık nedeniyle değiştirme.

Gereksinim etiketleri:
- `[ONAYLANDI]`: Kullanıcı kararıdır; sessizce değiştirilemez veya çıkarılamaz.
- `[TEKNİK KARAR]`: Mimari uygulama kararıdır; şartnamelerle tutarlı uygulanır.
- `[DOĞRULAMA]`: Prototip, lisans, güvenlik incelemesi veya gerçek cihaz testi gerektirir.
- `[AÇIK]`: Davranışı henüz tanımlanmamıştır; veri kaybı veya güvenlik etkisi olan konularda tahmin yürütme.

## 2. Ürün kimliği ve değiştirilemez ilkeler

- Ürün adı Mulip. C# ve Avalonia ile geliştirilen yerel, çevrimdışı öncelikli masaüstü müzik kütüphanesidir.
- İlk hedefler Windows, Linux ve macOS'tur. Bulut senkronizasyonu, çevrimiçi müzik yayını, çevrimiçi kayıt ve otomatik güncelleme yoktur.
- Kaynak müzik/görsel/video dosyaları değiştirilmez, taşınmaz veya silinmez. Uygulama kendi yönetilen kopyasını oluşturur.
- Kimliklerde isim veya liste indeksi kullanma; UUID kullan.
- Veri bütünlüğü doğrulanamıyorsa kullanıcı verisini sessizce silme veya üzerine yazma.
- Bir özellik henüz uygulanmadıysa sahte çalışan kontrol gibi sunma. Görünür kontrol ya gerçek işlev yapmalı ya da ilgili aşamada açıkça kapsam dışında kalmalıdır.
- Kullanıcının teknik seviyesi başlangıç düzeyindedir. Teknik açıklamaları Türkçe, anlaşılır ve örnekli ver; gereksiz jargon kullanma.

## 3. Demo hesabı — kritik ürün gereksinimi

Demo hesabı Mulip'in nihai ürününde bulunacak, öğretmene ve ürün incelemesine sunulacak yerleşik özelliktir; geçici geliştirme modu değildir.

- Parolasız ve şifrelenmemiş örnek veri alanıdır.
- Yalnız sahte/demo içerik kullanır; kişisel kullanıcı verisi içermez.
- Gerçek hesaplardan, hesap kayıtlarından, Master Key'lerden ve gerçek hesap klasörlerinden ayrı tutulur.
- Gerçek hesapları okuyamaz veya değiştiremez; gerçek hesap güvenliğinin arka kapısı olamaz.
- CRUD, arama, filtreleme ve uygulanmış diğer özellikler demo verisi üzerinde gerçekten çalışır.
- Kullanıcı değişiklikleri uygulama güncellemeleri arasında korunur.
- Varsayılan demo verisi yalnız kullanıcının açık sıfırlama komutuyla geri yüklenir.
- Demo normal hesap silme işlemine tabi değildir; gerçek hesaba dönüştürülemez ve gerçek hesaba aktarılmaz.
- Normal ilk kurulumda reklam gibi öne çıkarılmaz; öğretmen sunumu için kolay erişilebilir giriş yolu bulunur.
- Demo medyası ve görselleri dağıtım/telif koşullarına uygun olmalıdır.

Akademik çekirdek aşamasında tam gerçek hesap sistemi henüz yoksa uygulama demo çalışma alanıyla açılabilir. Sonraki hesap aşamasında demo erişimi ürün kararına uygun giriş yoluna taşınır; demo verileri kaybolmaz.

## 4. Mimari kurallar

- Mimari: Modular Monolith; mikroservis kurma.
- Temel katmanlar: `Mulip.Desktop`, `Mulip.Application`, `Mulip.Core`, `Mulip.Infrastructure`; işletim sistemi entegrasyonları gerektiğinde `Mulip.Platform`.
- Bağımlılık yönü: Desktop → Application → Core. Infrastructure ve Platform, Application/Core sözleşmelerini uygular; somut implementasyonlar Desktop composition root içinde DI ile bağlanır.
- Core, UI/OS/Infrastructure bağımlılığı taşımaz.
- UI/ViewModel doğrudan JSON, şifreleme, dosya sistemi veya medya kütüphanesi çağırmaz.
- Gereksiz boş projeler, kullanılmayan arayüzler ve gelecekteki tüm özellikler için sahte sınıflar oluşturma. Yalnız güncel aşama için gereken modülleri uygula; mimari genişletilebilir kalsın.
- JSON kaynak veridir. Türetilmiş arama indeksi kaynak veri değildir; yeniden oluşturulabilmelidir.
- İlişkiler bağımsız UUID'li kayıtlar olarak modellenir; playlist/album/favorite üyelik dizileri bütün kayıt gibi LWW merge edilmez.
- Türetilen alanlar (albüm sanatçıları/türleri/tarihi, istatistikler vb.) kaynak verilerden yeniden hesaplanır.
- Zaman damgaları UTC ve ISO 8601 kullanır.

## 5. Geliştirme önceliği

Öncelik akademik teslim için çalışan çekirdektir: proje temeli, şarkı CRUD, doğrulama, ada göre arama, konuya uygun en az bir filtre, JSON kalıcılığı ve UI geri bildirimi. Ardından hesap/güvenlik, şifreli depolama, medya, oynatıcı ve diğer ürün modülleri şartnamedeki sırayla geliştirilir.

Akademik çekirdeği nihai mimariden koparan veya sonradan çöpe atılacak bir prototip hâline getirme. Ancak ileri seviye kriptografi, gerçek medya motoru ve diğer henüz sırası gelmemiş özellikleri akademik teslimi bloke edecek şekilde erken ekleme.

## 6. Güvenlik ve veri koruma

- Kriptografik protokolü kendin icat etme. Yayımlanmış ve incelenmiş yöntemleri kullan. Şifreli müzik ve video, Belge 03 §5'teki yayın koşulları (23.12.2026 kararı) tamamlanmadan yayımlanmaz.
- Şifrelemeyi Claude yazar, inceler ve test eder; kullanıcı yaklaşık 1 hafta dener. Bağımsız inceleme şart değildir ve yapılmadığına dair uyarı yazılmaz (28.12.2026 kullanıcı kararı); yapılmış gibi de gösterilmez.
- Paket, codec, lisans ve platform uyumluluğunu güncel resmî kaynaklardan doğrula; doğrulanmayan uyumluluk iddiasında bulunma.
- Parola, kurtarma anahtarı, Master Key, DEK, özel anahtar veya çözülmüş medya içeriğini loglama.
- Şifreli hesaplar için plaintext medya kalıcı depolama oluşturma. Şifresiz hesap kullanıcının kurulumda bilerek seçtiği ayrı bir hesap türüdür (Belge 01 §3.1, 18.12.2026); şifreli hesabın kod yollarına karışmaz, birbirine dönüştürülmez ve birleştirilmez.
- Dosya yazmada temp + flush/doğrulama + güvenli replace ve kurtarma mantığını uygula. Çok dosyalı işlemleri journal/işlem durumu ile koru.
- Harici disk yoksa hesabı boş kütüphane olarak açma; yazmayı güvenli durdur ve yeniden bağlama iste.
- Yedekleme/geri yükleme/merge başarısız olursa önceki geçerli hesabı koru.
- Demo hesabının şifresiz olması gerçek hesapların güvenlik mekanizmalarını etkilemez.

## 7. Kod, test ve doğrulama

- Önce mevcut kodu ve kullanıcı değişikliklerini incele; dosyaları körlemesine yeniden yazma.
- Küçük, tek amaçlı değişiklikler yap.
- Kullanılan paketleri ve sürümleri merkezi/sabit yönet; paket eklemeden önce gerekçeyi ve lisansı doğrula.
- Nullable reference types, async I/O ve UI thread güvenliğini gözet.
- Kullanıcı verisini etkileyen işlemlerde UUID kullan; aynı isimli kayıtları ayrı tut.
- İlgili birim/entegrasyon/UI testlerini yaz ve çalıştır.
- Çalıştırmadığın testi geçmiş gibi raporlama. Başarısız testleri gizleme veya sırf derleme geçsin diye devre dışı bırakma.
- Gereksinim veya teknik karar değişirse ilgili belgeyi ve karar kaydını güncelle; önce kullanıcıya etkisini açıkla.
- Her görev sonunda değişen dosyaları, yapılan işlevleri, çalıştırılan komutları/testleri, sonuçları, açık riskleri ve kullanıcıya açıklanması gereken kod akışını özetle.

## 8. Git ve kullanıcı kontrolü — kesin yasak

Bütün Git işlemleri kullanıcıya aittir. Hiçbir koşulda:
- commit, push, pull, fetch, merge, rebase, cherry-pick, stash veya amend yapma;
- branch oluşturma, silme veya değiştirme;
- reset, revert, clean veya kullanıcı değişikliklerini geri alan işlem yapma;
- Git geçmişini yeniden yazma;
- kullanıcı onayı olmadan dosya/klasör silme veya üzerine yazma.

`git status` ve `git diff` gibi salt okunur incelemeler yalnızca mevcut durumu anlamak için kullanılabilir. Git'te değişiklik yapman gereken noktada DUR: kullanıcıya mevcut durumu, çalıştıracağı komutları ve önerilen commit mesajını ver; işlemi kullanıcıya bırak.

## 9. Görev yürütme protokolü

Her görevde:
1. İlgili şartname bölümlerini oku.
2. Mevcut repo ve kullanıcı değişikliklerini incele.
3. Kapsamı, dosyaları, riskleri ve testleri kısa planla.
4. Görev sınırını aşmadan uygula.
5. Build ve ilgili testleri çalıştır.
6. Diff'i incele; ilgisiz değişiklikleri bırakma.
7. Sonucu ve açık noktaları Türkçe raporla.

Kritik veri silme, şema migrasyonu, şifreleme, lisans veya belirsiz ürün davranışı söz konusuysa uygulamadan önce kullanıcıya sor. Diğer durumlarda en güvenli ve şartnameyle tutarlı teknik tercihi yap; gereksiz mikro-onay soruları sorma.
