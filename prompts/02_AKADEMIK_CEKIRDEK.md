# Görev 02 — Akademik Müzik Kütüphanesi Dikey Dilimi

Bu görev, Görev 01 tamamlanıp solution derleniyor ve kullanıcı proje temelini onayladıktan sonra uygulanır.

## Amaç

BPR213 Görsel Programlama I değerlendirme belgesindeki 100 puanlık ölçütleri karşılayan çalışan şarkı kütüphanesi çekirdeğini oluştur. Bu çekirdek Mulip'in nihai mimarisinin ilk gerçek parçası olmalı; daha sonra atılacak ayrı bir örnek uygulama oluşturma.

Önce `docs/academic/BPR213_Degerlendirme_ve_Teslim.md` dosyasını ve Master Specification 01, 02, 03, 04, 05'i oku.

## Kapsam

### 1. Veri modeli ve kimlik

- Şarkı kaydında UUID kullanılmalı; isim veya liste indeksi kimlik olarak kullanılmamalı.
- Minimum kullanıcı alanları: şarkı adı, birincil sanatçı, süre; albüm/ek metadata mevcut mimari için gerekli değilse bu akademik dilime eklenmek zorunda değildir.
- Şarkı adı zorunludur.
- Birincil sanatçı alanı kullanıcı tarafından girilebilir/seçilebilir. Boş bırakılırsa şartnameyle uyumlu `Unknown Artist` profiline bağlanabilir.
- Süre geçerli bir değer olmalı; negatif, hatalı biçim veya geçersiz sayısal değer reddedilmeli.
- Aynı isimde birden fazla şarkı ve sanatçı bulunabilir.
- Kalıcı modelin UUID ve LastModifiedAt yaklaşımını koru. Artist ilişkisini nihai mimariyle uyumlu kur; ilişkiyi yalnız görüntü adı veya liste sırası üzerinden bağlama.

### 2. CRUD

- Şarkı ekleme.
- Şarkı listeleme.
- Seçili şarkının ayrıntısını görüntüleme.
- Seçili şarkıyı güncelleme.
- Seçili şarkıyı silme veya akademik aşama için şartnameye uyumlu soft-delete/Trash akışı.
- Silmeden önce onay.
- Seçim olmadan güncelleme/silme komutları çalışmamalı; kullanıcıya anlaşılır geri bildirim verilmeli.

### 3. Doğrulama

- Şarkı adı boş olamaz.
- Süre parse edilebilir ve izin verilen aralıkta olmalıdır.
- Hatalı tür/değerler reddedilmelidir.
- Hata mesajları ilgili alana yakın ve anlaşılır gösterilmelidir.
- Geçersiz kayıt repository'ye gönderilmemelidir.

### 4. Arama ve filtreleme

- Şarkı adına göre arama yapılmalıdır (öğretmenin “ada göre arama” kriteri).
- En az bir konuya uygun filtre uygulanmalıdır; sanatçı filtresi önerilir.
- Filtre temizlendiğinde tüm aktif şarkılar yeniden görünmelidir.
- Arama ve filtre aynı anda uygulanırken seçili satırın kimliği kaymamalıdır.
- Aynı isimli iki şarkı test edilmelidir.

### 5. JSON kalıcılığı

- Demo kütüphanesi için JSON repository.
- Uygulama açılışında kayıtları yükleme.
- Dosya yoksa boş koleksiyonla başlama (demo seed işlemi ayrı, yalnız ilk oluşturma koşulunda çalışır).
- Ekleme/güncelleme/silme kalıcı olarak kaydedilmeli.
- JSON bozuksa mevcut dosyayı silme veya boş veriyle üzerine yazma; hata raporla ve güvenli kurtarma yolu sun.
- Yazım sırasında temp + doğrulama + güvenli replace yaklaşımını kullan.
- Repository arayüzü Application katmanında; JSON implementasyonu Infrastructure katmanında olmalı.

### 6. Demo hesabı/çalışma alanı

Demo, nihai ürünün yerleşik ve öğretmene gösterilecek şifresiz hesabıdır; yalnızca maket değildir.

Bu akademik görevde:
- Gerçek kullanıcı hesap sistemi henüz uygulanmadıysa uygulama demo çalışma alanına doğrudan girebilir veya sade bir demo giriş yolu sunabilir.
- Demo verileri şifrelenmez ve yalnız sahte örnek içerikten oluşur.
- Demo JSON dosyaları gerçek hesap klasörlerinden ve gelecekteki gerçek hesap anahtarlarından ayrı konumda tutulur.
- İlk örnek veri yalnız demo deposu ilk defa oluşturulurken seed edilir.
- Uygulama her açıldığında seed verisi tekrar yüklenerek kullanıcı değişiklikleri ezilmez.
- Kullanıcının CRUD değişiklikleri uygulama kapatılıp açıldığında korunur.
- “Demo Verilerini Sıfırla” işlemi ayrı ve açık onaylı olmalı; normal açılış/güncelleme otomatik sıfırlama yapmamalıdır.
- Demo ortamı gerçek hesap oluşturma veya hesap güvenliğini atlama mekanizması gibi davranmamalıdır.
- Demo hesabı silme veya gerçek hesaba dönüştürme işlevi ekleme.

### 7. Arayüz ve tasarım

- Belge 04'teki renk, tipografi, boşluk ve hiyerarşi temelini kullan.
- Liste anlaşılır; ekle/güncelle/sil düğmeleri belirgin olmalı.
- Boş kütüphane, arama sonucu yok, yükleniyor ve hata durumları düşünülmeli.
- Tasarım süsü yerine öğretmenin çalışır işlev beklentisini karşıla.
- Henüz çalışmayan medya oynatıcı, şifreleme, playlist veya başka özellikleri çalışıyormuş gibi gösterme.

## Mimari sınırlar

- Desktop/ViewModel yalnız Application use case'lerini çağırır.
- JSON dosya erişimi yalnız Infrastructure içindedir.
- İş kuralları Core/Application'dadır.
- UI'da iş mantığı veya JSON parse işlemi bulunmaz.
- Şarkı kimliği her zaman UUID'dir.
- Filtered/sorted view model seçimi indeksle değil UUID ile saklar.
- Kullanıcı kaynak medya dosyası seçmedikçe bu akademik aşama müzik dosyası import etmez; kayıt yönetimi metadata CRUD'dur.
- Gelecek özellikler için gereksiz boş modül oluşturma.

## Testler

En az şu senaryoları otomatikleştir:

1. Şarkı eklenir ve listede görünür.
2. Şarkı ayrıntısı açılır.
3. Seçili şarkı güncellenir.
4. Silme onayı verildiğinde doğru UUID silinir/Trash'e taşınır.
5. Aynı isimde iki şarkıdan seçilen doğru kayıt güncellenir ve silinir.
6. Boş şarkı adı reddedilir.
7. Hatalı/negatif süre reddedilir.
8. Arama başlığa göre eşleşir.
9. Sanatçı filtresi çalışır.
10. Filtre temizlenince tüm aktif kayıtlar görünür.
11. Ekleme/güncelleme/silme sonrasında JSON güncellenir.
12. Uygulama yeniden açıldığında son kayıt durumu yüklenir.
13. JSON dosyası yoksa boş depo oluşturulur; demo seed yalnız ilk başlangıçta yapılır.
14. Bozuk JSON mevcut dosyayı ezmez.
15. Demo değişiklikleri uygulama kapatılıp açıldığında korunur.
16. Demo sıfırlaması açık kullanıcı işlemiyle çalışır.
17. Demo işlemleri gelecekteki gerçek hesap deposuna yazmaz.

## Öğretmen sunumu için kanıt

README ve uygulama içinde gösterilebilir bir demo hazırla. Kullanıcı aşağıdaki akışı kod üzerinden açıklayabilmelidir:

- XAML/Binding/Command üzerinden Ekle düğmesinin hangi ViewModel komutuna gittiği.
- Komutun hangi Application use case/repository çağrısını yaptığı.
- JSON yazma metodunun nerede bulunduğu.
- Açılışta JSON yüklemenin nerede yapıldığı.
- UUID'nin filtrelenmiş listede doğru kaydı seçmeyi nasıl güvenceye aldığı.

## Bu görevde yapılmayacaklar

- Gerçek hesap/parola ve Master Key sistemi.
- Üretim kriptografisi.
- Şifreli medya formatı.
- FFmpeg/LibVLC playback/import.
- Smart Mix, Canvas, lyrics ve gelişmiş istatistik.
- Otomatik yedekleme.
- Git commit/push/merge/branch ve diğer Git yazma işlemleri.

## Kabul ve kapanış

Build ve ilgili testleri çalıştır. Gerçek sonuçları raporla. Başarısız testleri gizleme. README'yi güncelle. Kullanıcıya önemli sınıf/metot akışını sade Türkçe ile açıkla. Değişen dosya listesini ve sonraki aşamaya kalan işleri ver. Bu görev bittiğinde dur; sonraki aşamaya kendiliğinden geçme.
