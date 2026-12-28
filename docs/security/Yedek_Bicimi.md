# Yedek Biçimi (`.mylibrary`)

**Durum:** Uygulamada kullanılıyor, otomatik testlerden geçti. **Bağımsız güvenlik incelemesi yapılmadı;** 23.12.2026 kararıyla şart değildir, incelemeyi Claude yapar (Belge 03 §5). Bu belge, incelemede ve ileride bakmak isteyen bir uzman için kullanılır.

Kod: `src/Mulip.Infrastructure/Backup/`, `src/Mulip.Application/Backup/`
Testler: `tests/Mulip.SecurityTests/BackupTests.cs`, `tests/Mulip.UnitTests/LibraryMergeTests.cs`, `AccountMergeTests.cs`

## Neden bu biçim?

Hesabın dosyaları zaten şifrelidir. Yedek, bu dosyaları olduğu gibi standart bir ZIP (ZIP64) kabına koyar; yeni bir şifreleme yöntemi eklenmez. Şartnamedeki aday libsodium SecretStream kullanılmadı: NSec bunu sunmuyor ve ikinci bir şifreleme katmanı gerekmiyor.

## Dosya düzeni

| ZIP parçası | İçerik |
|---|---|
| `mulip-backup.json` | Şifresiz: biçim sürümü, hesap UUID'si, tarih ve yedekleme parolası zarfı |
| `files/000000`, `files/000001`, … | Hesabın şifreli belgeleri, görselleri, sözleri, müzikleri, videoları ve Canvas dosyaları |
| `manifest.enc` | Şifreli liste (`EncryptedBlob`, tür `backup-manifest`): hesap adı ve her dosyanın türü, adı, kimliği, boyutu, SHA-256 özeti |

- Biçim sürümü medya içeren yedekte 2, içermeyende 1'dir. Sürüm 1 yedekler açılmaya devam eder; Mulip 1.0.1 sürüm 2'yi açmaz ve güncelleme ister (gerçek 1.0.1 koduyla denendi, 28.12.2026).
- Medya dosyası yedeğe diskteki şifreli hâliyle, bütün parçaları doğrulandıktan sonra kopyalanır. Listede uzantısı da yazar ve yalnız tanınan uzantılar kabul edilir.
- Zarf, hesabın o günkü yedekleme parolası zarfının kopyasıdır. Ana parola ve kurtarma anahtarı zarfları **yedeğe girmez**.
- Parçalar sıkıştırılmaz; şifreli veri küçülmez.
- Kullanıcı parolası değişince eski yedek, eski yedekleme parolasıyla açılır.

## Yedek alma

1. Yedekleme parolası zarfı açarak sınanır. Boş alan ve FAT32 sınırı denetlenir.
2. Kütüphane ve oynatıcı kapanır, süren bütünlük kontrolü durur. Hesaba başka bir şey yazmaz.
3. Hedefin yanındaki geçici dosyaya yazılır ve diske indirilir.
4. Dosya yeniden açılır: her parçanın özeti karşılaştırılır, her parça çözülür, kütüphane okunur.
5. Ancak bundan sonra seçilen ad verilir. Eski yedek o ana kadar durur.

Hesapta zaten eksik veya bozuk olan görsel, söz, müzik ve videolar atlanır, sayısı kullanıcıya bildirilir. Kütüphanesi okunamayan hesabın yedeği alınmaz.

## Geri yükleme

Bir yedek **açılırken** her baytın SHA-256 özeti karşılaştırılır, ama medyanın yalnız son parçası çözülerek denenir. Medyanın tamamı yedek alınırken ve geri yüklenirken çözülür.

| Yol | Kimlik ve Master Key | Sırlar |
|---|---|---|
| Birleştirme | Değişmez; yalnız aynı hesap kabul edilir (anahtarı yenilenmişse eski anahtarın özetinden tanınır) | Değişmez |
| Aynı hesabı kurma | Yedektekiyle aynı | Ana parola ve kurtarma anahtarı yeni, yedekleme parolası aynı |
| Ayrı hesap | İkisi de yeni | Hepsi yeni; cihaz kayıtları taşınmaz |

- Dosyalar bellekte (medya en çok 1 MiB'lık parçalarla) çözülüp hedef hesap için yeniden şifrelenir, çünkü içerikleri hesabın UUID'sine bağlıdır. Şifresiz hâlleri diske yazılmaz.
- Yeni hesap yan klasörde hazırlanır, açılıp okunur, sonra adını alır.
- Karşılama ekranında birleştirme için hesabın **kendi** sırrı istenir. Eski bir yedeğin parolası, hesabın değişen parolasının yerine geçmez.

### Birleştirmenin sırası

hazırlık klasörü (`Operations/merge-…`) → bütün belgelerin anlık görüntüsü (`Recovery/before-merge-…`) → günlük (`Operations/merge.json`, yalnız UUID) → yeni dosyalar → tek kasa kaydı → temizlik

Kasa kaydından önceki her kesinti eski hesabı, sonrakiler yeni hesabı bırakır. Artıklar hesap açılırken, kütüphanenin hangi dosyaları kullandığına bakılarak silinir. Son birleştirmenin anlık görüntüsü bir sonraki birleştirmeye kadar saklanır; uygulamadan geri dönme düğmesi yoktur.

Yedekte medya varsa hesabın `header` dosyası, günlük yazılmadan önce sürüm 2'ye geçer.

## Tehditler ve karşılıkları

| Saldırı veya bozulma | Sonuç |
|---|---|
| Parçanın değişmesi, eksilmesi, yer değiştirmesi, eklenmesi, yinelenmesi | Reddedilir |
| Dosyanın sonunun kesilmesi | Reddedilir |
| ZIP içinde `../` gibi adlar | ZIP adları yalnız `files/NNNNNN` düzeninde kabul edilir. Listedeki belge adları dosya adına dönüştüğü için yalnız küçük harf, rakam ve tire kabul edilir; başka ad yedeği bozuk sayar |
| Çok büyük boyut bildiren parça | Tanıtım 64 KB, liste 512 MB ile sınırlıdır; dosya boyutları şifreli listeyle karşılaştırılır |
| Sıkıştırılmış parça | Reddedilir; Mulip parçaları sıkıştırmadan yazar |
| Daha yeni biçim | Açılmaz, "uygulamayı güncelleyin" denir |

## Korumadıkları

- Görünen: hesabın UUID'si, yedek tarihi, dosya sayısı ve boyutları. Hesap adı, şarkı adları ve belge adları görünmez.
- Yedek, yedekleme parolası kadar güçlüdür. Dosyayı ele geçiren biri parolayı çevrimdışı deneyebilir; Argon2id bunu yavaşlatır, engellemez.
- Yedek, hesabın Master Key'ini içerir. Eski yedeği ve onun parolasını bilen biri, hesap klasörüne de erişirse güncel hesabı çözebilir; hesabın parolalarını değiştirmek bunu engellemez. Bunun için Ayarlar > Güvenlik > Ana Şifreleme Anahtarını Yenile kullanılır; yedeğin kendisi yine açılabilir.
- ZIP'in tarih gibi alanlarındaki değişiklik fark edilmez; içeriği etkilemez.

## Ölçüm

20 GB'lık yapay yedek (biri 5 GB olan 16 dosya), geliştirme bilgisayarında tek çalıştırma, Debug derleme: yazma 1 dk 9 sn, özet doğrulama 28 sn, en yüksek bellek 137 MB. Yalnız fikir verir; yavaş harici diskte ölçülmedi.

## İnceleyici için kontrol listesi

İşaretler, 28.12.2026'da ayrı bir Claude oturumunda **kod okunarak** yapılan incelemeyi gösterir. Bu, bağımsız uzman incelemesi değildir. İşaretsiz maddeler açıktır. Bulgular: [Sifreli_Muzik_Bicimi.md](Sifreli_Muzik_Bicimi.md#kod-incelemesi-28122026).

- [x] `BackupReader.cs`: sınırlar, yinelenen ve fazla parçaların reddi, hata yolları
- [x] Şifresiz tanıtım bölümünün imzasız olması kabul edilebilir (zarf ve liste kendi AAD'leriyle hesaba bağlı, tarih listede yinelenir)
- [x] `MergeTransaction.cs`: adım sırası ve artık temizliği
- [ ] "Korumadıkları" bölümü ürün için kabul edilebilir (bölüm dürüst bulundu; kabul kararı kullanıcınındır)
- [ ] **Yapılmadı:** gerçek elektrik kesintisi ve çıkarılabilir diskte deneme (testler o anki klasörün kopyasını açar)

## Şifresiz hesabın yedeği (`.mylibrary-open`, Aşama 13)

Şifresiz hesabın yedeği **şifresizdir ve parolası yoktur**; dosyayı eline geçiren herkes içindeki müziği ve kayıtları okuyabilir. Kullanıcı bunu kurulumda ve yedekten önce ekranda görür.

- **Düzen:** sıkıştırmasız ZIP64. İlk parça `mulip-open-backup.json` (biçim `mulip-open-backup`, sürüm, hesap kimliği, hesap adı, tarih). Sürüm 2, içinde MP3 ve M4A müzik olabileceğini belirtir; sürüm 1 yedekler de açılır. Ardından `files/NNNNNN` parçaları. Son parça `manifest.json`: her dosyanın hesap klasörüne göreli adı, boyutu ve SHA-256 özeti.
- **Ne korur:** kazara bozulma, yarım kalan dosya, eksik/fazla/yinelenen parça ve kesik yedek yakalanır; yedek o zaman "bozuk" sayılır ve hiçbir şey yazılmaz.
- **Ne korumaz:** gizlilik ve kasıtlı değiştirme. Özetler yedeğin içinde durduğu için dosyayı değiştiren biri özetleri de değiştirebilir. Bu, şifresiz hesabın kendisiyle aynı sınırdır.
- Parola ve güvenlik sorusu zarfları yedeğe girmez; aynı hesap kurulurken parola yeniden sorulur (isteğe bağlı).
- Şifresiz yedek şifreli hesaba, şifreli yedek şifresiz hesaba birleştirilmez veya kurulmaz.
