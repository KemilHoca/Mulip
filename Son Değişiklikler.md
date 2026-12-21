# Son Değişiklikler

Bu dosya, son Windows kurulum paketinden (`Mulip-0.12.0-windows-x64-kurulum.exe`, 18 Aralık 2026) sonra eklenenleri listeler. Buradaki yenilikler o .exe dosyasında **yoktur**; kaynak koddadır ve `dotnet run --project src/Mulip.Desktop` ile denenebilir.

## Yeni özellik: Şifresiz hesaplar

Önceden bütün gerçek hesaplar şifreliydi ve içlerine müzik eklenemiyordu. Artık kullanıcı isterse şifresiz bir hesap açıp kendi müziğini ve videolarını orada tutabilir.

**Hesap oluşturma**
- Yeni hesap ekranına **Hesabı şifrele** kutusu eklendi. Kutu baştan işaretlidir.
- İşaret kaldırılınca ekran, dosyaların korunmayacağını açıkça yazar.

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
- Şifreli hesapların saklama ve yedekleme biçimi değişmedi.

## Değişen davranış

- Uygulama açılınca her zaman hesap listesi gelir. Şifresiz hesapların yanında açık kilit simgesi ve **Şifresiz** etiketi bulunur.
- Uygulama normal kapatıldıysa, listeden seçilen son şifreli hesap parola sorulmadan açılır.

## Düzeltilen hatalar

- Müzik veya video dönüştürme iptal edilince geride bazen geçici dosya kalabiliyordu. Windows dosyayı kısa süre kilitli tuttuğu için silme artık birkaç kez deneniyor.
- macOS için FFmpeg derleme betiği düzeltildi (henüz Mac üzerinde denenmedi).

## Testler ve belgeler

- Şifresiz hesaplar için otomatik testler eklendi: hesap açma, parola, güvenlik sorusu, yedek, birleştirme ve yarıda kesilme.
- Bazen gereksiz yere başarısız olan bir sürükleme testi düzeltildi.
- Kodda gezinmek için iki dizin eklendi: [Fonksiyon Dizini](docs/Fonksiyon_Dizini.md) ve [Arayüz Dizini](docs/Arayuz_Dizini.md).
- Ürün, mimari ve güvenlik belgeleri şifresiz hesaplara göre güncellendi.

## Bilinen uyumsuzluk

Şifresiz hesaplar yalnız yeni sürümle açılmalıdır. Şifresiz hesap, bu özelliği bilmeyen eski sürümle (yukarıdaki .exe dahil) açılmaya çalışılırsa eski sürüm onu şifreli sanıp parola ister. Ardından yeni sürüm de hesabı açmaz ve "Bu klasör bir Mulip hesabı değil" uyarısını gösterir. İki sürümü aynı verilerle kullanmayın.
