# Şifreli Müzik ve Video Biçimi

**Durum:** 28.12.2026'da uygulamaya bağlandı; 1.1.0 ile yayımlanacak. Müzik, video ve Canvas aynı biçimi kullanır. **Bağımsız güvenlik incelemesi yapılmadı** ve artık şart değildir (Belge 03 §5, 23.12.2026); incelemeyi Claude yapar. Bu belge, incelemede ve ileride bakmak isteyen bir uzman için kullanılır.

Kod: `src/Mulip.Infrastructure/Security/AesGcmHkdfStreaming.cs`, `EncryptedMedia.cs`, `EncryptedBlob.cs`; `src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs`, `EncryptedWork.cs`, `EncryptedMediaStores.cs`, `MediaGate.cs`
Testler: `tests/Mulip.SecurityTests/EncryptedMediaTests.cs`, `AccountMediaTests.cs`; `tests/Mulip.IntegrationTests/EncryptedPipelineTests.cs`

## Neden bu biçim?

Müzik çalarken dosyanın ortasına atlamak gerekir. Bütün dosyayı tek parça şifrelemek bunu engeller; parçalara bölmek ise sıra değiştirme ve sonu kesme gibi saldırıları düşünmeyi gerektirir. Bu sorunu çözen yeni bir biçim icat edilmedi. Google Tink'in yayımlanmış **AES256_GCM_HKDF_1MB** akış şifrelemesi aynen uygulandı.

- Belge: <https://developers.google.com/tink/streaming-aead/aes_gcm_hkdf_streaming>
- Güvenlik çözümlemesi: Hoang ve Shen, *Security of Streaming Encryption in Google's Tink Library*, <https://eprint.iacr.org/2020/1019>
- Kullanılan sınıflar: .NET'in `AesGcm`, `HKDF` ve `RandomNumberGenerator` sınıfları. Tink'in kodu kopyalanmadı.

## Dosya düzeni

| Bölüm | Boyut | İçerik |
|---|---|---|
| Anahtar bölümü | 150 bayt | `EncryptedBlob`: rastgele 256 bitlik dosya anahtarı, hesabın Master Key'i ile korunur |
| Tink başlığı | 40 bayt | başlık uzunluğu (1), tuz (32), nonce öneki (7) |
| Parçalar | en çok 1 MiB | şifreli veri ve 16 baytlık doğrulama etiketi; ilk parça, başlıkla birlikte 1 MiB |

- Parça anahtarı: `HKDF-SHA256(dosya anahtarı, tuz, bağlam)`, 32 bayt.
- Nonce: önek (7) + parça sırası (4, big-endian) + son parça ise 1, değilse 0 (1).
- Bağlam (associated data): hesap UUID'si (16) + dosya UUID'si (16) + tür. Tür `music`, `video`, `canvas` veya geçici dosyada `work` olur. Anahtar bölümü de aynı iki UUID'ye ve `music-key` gibi türün adına bağlıdır.
- Dosya adı `{UUID}.<uzantı>.enc`'dir. Uzantı şifreli değildir ve yalnız dosyanın nasıl okunacağını seçer.

## Yazma, okuma ve kilitleme

1. Dönüştürme çıktısı FFmpeg'den boru ile alınır ve `Operations/work/{ad}.enc` dosyasına yazılır. Bu dosyanın anahtarı yalnız bellektedir; uygulama çökerse dosyayı kimse açamaz ve sonraki kullanımda silinir.
2. Hesap ilk kez medya alıyorsa `header` sürüm 2'ye geçer.
3. İçerik yeni bir dosya anahtarıyla geçici ada şifrelenir, diske indirilir, diskten çözülüp SHA-256 özeti karşılaştırılır.
4. Dosya asıl adını alır, sonra kütüphane kaydı yazılır.

Çalarken ve videoda dosya 1 MiB'lık parçalarla bellekte çözülür. FFmpeg çözülmüş içeriği borudan alır. Hesap kilitlenince açık akışlar kapanır, süren iş biter, Master Key en son silinir (`MediaGate`).

## Mulip'in Tink'ten farkı

Akışın kendisinde fark yoktur. Mulip'e özgü olan iki karar incelenmelidir:
1. Dosya anahtarının `EncryptedBlob` ile sarılıp akışın önüne konması.
2. Bağlamın yukarıdaki içeriği.

## Tehditler ve karşılıkları

| Saldırı veya bozulma | Sonuç |
|---|---|
| Bir baytın değişmesi | O parça reddedilir, veri verilmez |
| Parçaların yer değiştirmesi, yinelenmesi, çıkarılması | Nonce sırayı taşıdığı için reddedilir |
| Dosyanın sonunun kesilmesi veya uzatılması | Son parça açılışta doğrulanır; dosya hiç açılmaz |
| Dosyanın başka şarkının veya hesabın yerine konması | Reddedilir |
| Canvas'ın veya geçici dosyanın video yerine konması | Reddedilir; tür bağlama girer |
| Aynı şarkının iki kez eklenmesi | Anahtar, tuz ve önek yeniden üretilir; şifreli içerikler benzemez |

## Korumadıkları

- Dosya sayısı, yaklaşık boyut ve değişme zamanı görünür. Boyut, bilinen bir şarkıyı tahmin etmeye yarayabilir.
- Aynı dosyanın **eski** şifreli hâlinin geri konması bu biçimde anlaşılmaz. Müzik dosyası eklendikten sonra değişmediği için etkisi sınırlıdır; kayıtlı SHA-256 ile ayrıca karşılaştırılabilir.
- Ortadaki bozuk bir parça, o noktaya gelinene kadar fark edilmez. Tam kontrol, yedekleme ve anahtar yenileme bütün parçaları doğrular.
- Dosyanın uzantısından müzik mi video mu olduğu ve sesin biçimi (MP3, AAC, FLAC) anlaşılır.
- Hesap açıkken bilgisayarı ele geçiren bir yazılım çözülmüş sesi ve görüntüyü bellekten veya FFmpeg'e giden borudan okuyabilir.
- Çalarken 1 MiB'lık çözülmüş parça ve birkaç saniyelik ses bellekte durur. Çözülmüş parça kapanışta silinir; ses ve görüntü tamponlarının işletim sistemi tarafından diske alınmayacağı (sayfa dosyası, hazırda bekletme) garanti değildir.
- Kullanıcının dışa aktardığı dosya şifresizdir. Dışa aktarma sürerken bilgisayar kapanırsa hedef klasörde adı `.tmp` içeren yarım ve şifresiz bir dosya kalabilir; Mulip onu sonradan silmez. Hesabın kendi klasörüne dışa aktarılamaz.
- Medyanın ikinci kopyası yoktur; bozulan dosya onarılamaz, yalnız bildirilir.

## Yapılan denemeler

- Google'ın `tink` 1.16.1 paketinin ürettiği 8 dosya Mulip ile açıldı (otomatik test).
- Mulip'in ürettiği 9 dosya aynı paketle açıldı (`tools/tink-check/tink_check.py`, 16 Aralık 2026, elle çalıştırıldı).
- Aynı araç 28 Aralık 2026'da genişletildi: müzik, video, Canvas ve geçici dosyanın **tamamı** (sarılı anahtar, bağlam ve akış) yalnız belgedeki düzene göre Tink ile açıldı; 13 dosyanın hepsi geçti.
- Gerçek Mulip 1.0.1 kodu, müzik eklenmiş hesabı ve yedeğini "daha yeni sürüm" diyerek açmadı ve dosyalarına dokunmadı. 1.0.1'in hesabı ve yedeği yeni sürümde açıldı (28.12.2026, elle).
- Küçük parçalı bir dosyanın her baytı tek tek değiştirildi, her uzunlukta kesildi; hepsi reddedildi.
- 2000 rastgele konumdan okuma özgün veriyle karşılaştırıldı.
- 600 MB'lık dosya belleğe alınmadan işlendi.
- Şifreli FLAC, Mulip'in oynatıcı çözücüsüyle ileri geri sarılarak aynı örnekleri verdi.
- Olduğu gibi saklanan AAC de şifreli akıştan, diske çözülmeden ileri geri sarılarak aynı örnekleri verdi (23.12.2026, otomatik test).

- Şifreli hesaba ekleme, çalma ve dışa aktarma testi sürerken geçici klasörler ve hesap klasörü sürekli tarandı (1539 tarama, 293 dosya); tanınabilir şifresiz ses, görüntü veya ad bulunmadı. Aynı izleyici Demo'daki şifresiz müziği yakaladı (28.12.2026, Windows, elle). Çok kısa ömürlü bir dosyanın iki tarama arasında kaçması olasıdır.
- Müzik ve video kutuları 8000 kez rastgele bozuldu; "bozuk dosya" dışında hata çıkmadı (otomatik test).

### Ölçüm

Geliştirme bilgisayarında tek çalıştırma, Release; yalnız fikir verir.

| İş | Sonuç |
|---|---|
| 2000 dosya, 19 GB yazma ve doğrulama | 158 sn |
| Tam kontrol (19 GB) | 344 sn |
| Yedek alma ve doğrulama (19 GB) | 141 sn |
| Ana anahtarı yenileme (19 GB) | 148 sn |
| Hesabı yeniden açma (19 GB) | 0,14 sn |
| Bu işlerde en yüksek bellek | 165 MB |
| Şarkıda ileri sarma (ortanca) | 4,0 ms; şifresiz 1,8 ms |
| 1080p60 videonun ilk karesi | 0,22–0,31 sn; şifresiz 0,22–0,25 sn |
| 4K30 videonun ilk karesi | 0,37–0,53 sn; şifresiz 0,29–0,40 sn |
| 30 dakikalık 96 kHz/24 bit FLAC ekleme | 27,2 sn; şifresiz 19,6 sn |

## Kod incelemesi (28.12.2026)

Kod, yazıldığı konuşmayı bilmeyen ayrı bir Claude oturumunda okundu. **Bağımsız uzman incelemesi yapılmadı.** Şifreleme çekirdeğinde hata bulunmadı. Çevresindeki kodda 16 bulgu çıktı; hepsi için düzeltme veya belge değişikliği yapıldı:

1. Yedek sürerken hesabın diski çıkarsa eksik yedek başarılı görünebiliyordu; artık işlem başarısız olur. Aynı kusur şifresiz hesapta da vardı.
2. Yedekteki belge adları denetlenmeden dosya yolunda kullanılıyordu; artık yalnız Mulip'in ad düzeni kabul edilir.
3. Okunamayan şarkı ses ölçümünü durdurabiliyor, kapanışta hata olursa hesap kilitlenmeyebiliyordu.
4. Okunamayan tek dosya bütün denetimi durdurabiliyordu; artık bozuk sayılıp devam edilir.
5. Dışa aktarmada okuma hatası yanlış türde bildiriliyordu.
6. Yarıda kesilen geri yükleme sahipsiz klasör bırakabiliyordu; sonraki açılışta silinir.
7. Ortası bozuk video, bitmiş gibi görünüyordu; artık hata gösterilir.
8. Hazırlanmış kısa veya iç içe MP4 kutuları beklenmeyen hataya yol açabiliyordu.
9. Sıkıştırılmış yedek parçası belleği doldurabilirdi; reddedilir.
10. Video eklerken gereken boş alan eksik hesaplanıyordu.
11. Kapak yazılamazsa müzik dosyası sahipsiz kalıyordu.
12. Tanınmayan birleştirme günlüğü kaydı hesabın açılmasını engelleyebiliyordu.
13. Birleştirmenin hesabı yeni biçime geçireceği önceden söylenmiyordu.
14. Dışa aktarmanın geçici dosyası belgede yazmıyordu; hesap klasörüne aktarma da engellendi.
15. Yedek açılırken neyin çözüldüğü belgede fazla iddialıydı.
16. Kapanışta hata olursa anahtar bellekten silinmeyebiliyordu.

**İncelemenin kapsamadıkları:** gerçek elektrik kesintisi, gerçekten dolan veya çıkarılan disk, gerçek Mac ve Linux bilgisayar, FFmpeg ve .NET'in kendi kodu.

## İnceleyici için kontrol listesi

İşaretler, 28.12.2026'da ayrı bir Claude oturumunda **kod okunarak** yapılan incelemeyi gösterir. Bu, bağımsız uzman incelemesi değildir. İşaretsiz maddeler açıktır. Bulgular: yukarıda.

- [x] Kod, Tink belgesiyle birebir uyuşuyor: başlık, HKDF girdileri, nonce, son parça işareti, parça sınırları.
- [x] Aynı anahtar ve nonce ikilisi hiçbir yolda yinelenmiyor (sayaç sınırı, yarım kalan yazma).
- [x] Doğrulanmamış veri hiçbir hata yolunda dışarı çıkmıyor.
- [x] Dosya anahtarının `EncryptedBlob` ile sarılması ve bağlam seçimi uygun.
- [x] Master Key'in rastgele 96 bit nonce ile kullanım sayısı kabul edilebilir (dosya başına bir kez).
- [ ] Anahtarlar ve çözülmüş parça için bellek temizliği yeterli. **Kısmen:** anahtarlar ve çözülmüş parça silinir; ses ve görüntü tamponları ile FFmpeg'in belleği silinmez.
- [ ] "Korumadıkları" bölümü ürün için kabul edilebilir. (Bölüm dürüst bulundu; kabul kararı kullanıcınındır.)
