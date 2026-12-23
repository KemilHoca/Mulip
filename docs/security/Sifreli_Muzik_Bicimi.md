# Şifreli Müzik Biçimi

**Durum:** Yazıldı ve test edildi, **uygulamaya bağlı değil.** Belge 03 §5'teki yayın koşulları (23.12.2026) tamamlanana kadar şifreli hesaplara müzik dosyası eklenemez. Bağımsız güvenlik incelemesi yapılmadı ve artık şart değildir; incelemeyi Claude yapar. Bu belge, incelemede ve ileride bakmak isteyen bir uzman için kullanılır.

Kod: `src/Mulip.Infrastructure/Security/AesGcmHkdfStreaming.cs`, `EncryptedMedia.cs`, `EncryptedBlob.cs`
Testler: `tests/Mulip.SecurityTests/EncryptedMediaTests.cs`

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
- Bağlam (associated data): hesap UUID'si (16) + dosya UUID'si (16) + `music`. Anahtar bölümü de aynı iki UUID'ye ve `music-key` türüne bağlıdır.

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
| Aynı şarkının iki kez eklenmesi | Anahtar, tuz ve önek yeniden üretilir; şifreli içerikler benzemez |

## Korumadıkları

- Dosya sayısı, yaklaşık boyut ve değişme zamanı görünür. Boyut, bilinen bir şarkıyı tahmin etmeye yarayabilir.
- Aynı dosyanın **eski** şifreli hâlinin geri konması bu biçimde anlaşılmaz. Müzik dosyası eklendikten sonra değişmediği için etkisi sınırlıdır; kayıtlı SHA-256 ile ayrıca karşılaştırılabilir.
- Ortadaki bozuk bir parça, o noktaya gelinene kadar fark edilmez. Haftalık tam kontrol bütün parçaları okumalıdır (bağlanırken yapılacak).
- Hesap açıkken bilgisayarı ele geçiren bir yazılım çözülmüş sesi bellekten okuyabilir.
- Çalarken 1 MiB'lık çözülmüş parça ve birkaç saniyelik ses bellekte durur. Çözülmüş parça kapanışta silinir; ses tamponlarının işletim sistemi tarafından diske alınmayacağı garanti değildir.

## Yapılan denemeler

- Google'ın `tink` 1.16.1 paketinin ürettiği 8 dosya Mulip ile açıldı (otomatik test).
- Mulip'in ürettiği 9 dosya aynı paketle açıldı (`tools/tink-check/tink_check.py`, 16 Aralık 2026, elle çalıştırıldı).
- Küçük parçalı bir dosyanın her baytı tek tek değiştirildi, her uzunlukta kesildi; hepsi reddedildi.
- 2000 rastgele konumdan okuma özgün veriyle karşılaştırıldı.
- 600 MB'lık dosya belleğe alınmadan işlendi.
- Şifreli FLAC, Mulip'in oynatıcı çözücüsüyle ileri geri sarılarak aynı örnekleri verdi.
- Olduğu gibi saklanan AAC de şifreli akıştan, diske çözülmeden ileri geri sarılarak aynı örnekleri verdi (23.12.2026, otomatik test).

## İnceleyici için kontrol listesi

- [ ] Kod, Tink belgesiyle birebir uyuşuyor: başlık, HKDF girdileri, nonce, son parça işareti, parça sınırları.
- [ ] Aynı anahtar ve nonce ikilisi hiçbir yolda yinelenmiyor (sayaç sınırı, yarım kalan yazma).
- [ ] Doğrulanmamış veri hiçbir hata yolunda dışarı çıkmıyor.
- [ ] Dosya anahtarının `EncryptedBlob` ile sarılması ve bağlam seçimi uygun.
- [ ] Master Key'in rastgele 96 bit nonce ile kullanım sayısı kabul edilebilir (dosya başına bir kez).
- [ ] Anahtarlar ve çözülmüş parça için bellek temizliği yeterli.
- [ ] "Korumadıkları" bölümü ürün için kabul edilebilir.

## Uygulamaya bağlanırken

`AccountSession.Media` bu biçimi kullanan bir depoya bağlanır, kapaklar için aynı koruma eklenir, içe aktarma sırasında hiçbir şifresiz kalıcı kopya oluşmadığı ayrıca test edilir. `Format_is_not_used_by_the_application_yet` testi o gün bilinçli olarak değiştirilir.
