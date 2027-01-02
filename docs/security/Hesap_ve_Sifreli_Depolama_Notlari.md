# Hesap ve Şifreli Depolama: Uygulama Notları

**Kapsam:** Aşama 4 ve 5 (16 Aralık 2026). Belge 03'ün nasıl uygulandığını ve incelemede bakılacak yerleri anlatır.

> **İnceleme durumu:** Kod otomatik testlerden geçti. İncelemeyi Claude yapar (Belge 03 §5). Tek kopyası Mulip'te olan önemli veri saklanmamalıdır.

## Anahtarlar

| Sır | Türetme | Koruduğu |
|---|---|---|
| Ana parola | Argon2id, 64 MiB, 3 tur, p=1, 16 bayt rastgele salt | Master Key zarfı |
| Yedekleme parolası | Aynı ayar, bağımsız salt | Master Key zarfı |
| Kurtarma anahtarı (256 bit rastgele) | HKDF-SHA-256 | Master Key zarfı |
| Master Key (256 bit rastgele) | Türetilmez | Dosya anahtarlarını (DEK) sarar |

- Zarflar ve dosyalar AES-256-GCM ile şifrelenir; nonce 96 bit, etiket 128 bittir.
- Zarf; hesap UUID'sine, türüne ve KDF ayarlarına AAD ile bağlıdır. Aşırı KDF ayarları çalıştırılmadan reddedilir.
- `header` dosyası Master Key'den türetilen anahtarla HMAC-SHA-256 imzası taşır. Üç zarftan biri bile değişirse fark edilir.
- Parola değişince yalnız zarf yenilenir. Yeni zarf denenmeden eskisi değiştirilmez.

## Hesap klasörü

```text
header                         kimlik ve anahtar zarfları (şifresiz, sır içermez)
manifest.json.enc              geçerli dosyaların listesi
manifest.previous.json.enc     kütüphanedeki son değişiklikten önceki liste
account.<uuid>.json.enc        hesap adı, açıklama
Data/                          songs, artists, song-artists, settings, devices, former-keys
Trash/  Tombstones/            Çöp Kutusu ve kalıcı silme izleri
Music/  Videos/  Canvas/      şifreli müzik ve video: {UUID}.<uzantı>.enc
Operations/                    işlem günlüğü, işlem geçmişi, içe aktarma oturumu, bütünlük raporları, açık hesap kilidi, geçici şifreli medya (work/)
Recovery/                      her dosyanın ikinci kopyası, saklanan bozuk dosyalar, son birleştirmeden önceki belgeler
```

Hesabın görünen adı ve klasörü, parola girmeden listelenebilmesi için `AccountRegistry/registry.json` içinde şifresizdir.

## Teknik kararlar

1. **Her kayıtta yeni DEK.** Belge 03 §10 yalnız yeni nonce ister. Yeni anahtar, aynı anahtarla nonce tekrarı olasılığını tamamen kaldırır.
2. **Sarılı DEK dosyanın içindedir**, manifestte tekrarlanmaz. Manifest her dosyanın UUID'sini, boyutunu ve SHA-256 özetini tutar; özet sarılı DEK'i de kapsar.
3. **Dosyalar yerinde değiştirilmez.** Yeni dosyalar yazılır, kayıt manifest değişince geçerli olur. Günlük yalnız yarım kalan işlemin artıklarını bulmak içindir.
4. **Her dosyanın ikinci kopyası vardır.** Otomatik onarım yalnız bu doğrulanmış kopyadan yapılır. İkisi de bozuksa dosyaya dokunulmaz, kullanıcıya sorulur.
5. **Aynı hesap iki pencerede açılamaz.** İkinci pencere, süren bir kaydı yarım kalmış sanıp geri alabilirdi.

## Oturum ve cihaz

- Windows'ta cihazın özel anahtarı ve tek kullanımlık oturum belirteci DPAPI ile, hesap klasörünün dışında (`Device/`) saklanır.
- Belirteç yalnız normal kapanışta yazılır ve okunduktan sonra kullanılmadan önce silinir. Windows açılış sayacına ve oturum kimliğine bağlıdır; yeniden başlatma, çökme, hesaptan çıktıktan sonra kapatma ve elle kilitleme sonrasında parola istenir.
- "Hesaptan çık" kilitlemez (1.1.2): anahtar Mulip açık kaldıkça yalnız bellekte durur. Kilitleme hesap listesindeki simgeyle yapılır (Belge 03 §7).
- "Beni hatırla" seçilirse (1.1.2) Master Key aynı depoda `remember-{UUID}` kaydında kalıcı durur; yeniden başlatma ve çökme sonrasında da parola istenmez. Seçim isteğe bağlıdır, listedeki kilit simgesiyle veya Ayarlar'dan silinir (Belge 03 §7).
- Cihaz, hesaptaki Ed25519 açık anahtarına karşı imza sınavını geçemezse oturum sürdürülmez.
- Linux'ta aynı sırlar parola deposundadır (GNOME Keyring veya KWallet). Depo yoksa veya kilitliyse hiçbir sır yazılmaz, parola her açılışta sorulur. macOS'ta Anahtar Zinciri kullanılır; **denenmedi**.

## Korumanın sınırları

- Uygulama açıkken bilgisayarı veya Windows hesabını ele geçiren biri veriyi okuyabilir.
- Oturum belirteci veya "Beni hatırla" kaydı dururken aynı Windows kullanıcısıyla çalışan bir program onu çözebilir.
- Hesap klasörünün bütününü eski bir kopyasıyla değiştiren biri fark edilmez; eski parola da o kopyada geçerlidir.
- .NET'te yazılan parola metninin bellekteki her kopyası silinemez. Master Key tek yerde tutulur ve kapanınca sıfırlanır.
- Zayıf bir parola Argon2id ile bile tahmin edilebilir.

## İncelemede bakılacaklar

İşaretler, 28.12.2026'da ayrı bir Claude oturumunda **kod okunarak** yapılan incelemeyi gösterir. İşaretsiz maddeler açıktır. Bulgular: [Sifreli_Muzik_Bicimi.md](Sifreli_Muzik_Bicimi.md#kod-incelemesi-28122026).

- [x] `Security/KeyEnvelope.cs`: KDF ayarları, AAD kapsamı, sınır değerleri
- [x] `Security/EncryptedBlob.cs`: dosya düzeni, DEK sarma, AAD
- [x] `Security/AccountHeader.cs`: HMAC kapsamı ve JSON'un her seferinde aynı baytları üretmesi
- [x] `Accounts/AccountVault.cs`: kayıt sırası, günlük ve onarım kuralları
- [x] `Accounts/SessionTicket.cs` ve `Mulip.Platform/WindowsBootIdentity.cs`: yeniden başlatma, hızlı başlatma ve oturum kapatma
- [x] `Backup/`: yedek biçimi ve birleştirme ([Yedek_Bicimi.md](Yedek_Bicimi.md))
- [x] `Accounts/AccountTransfer.cs`, `AccountFiles.cs`, `KeyLineage.cs` ve `AccountService.ReplaceAsync`: taşıma, anahtar yenileme ve silmenin sırası
- [ ] `Mulip.Platform/LinuxSecureKeyStore.cs`, `MacSecureKeyStore.cs`, `UnixBootIdentity.cs`: güvenli depo ve açılış kimliği (kod okundu; gerçek Mac ve Linux bilgisayarda şifreli hesapla denenmedi)
- [ ] **Yapılmadı:** gerçek elektrik kesintisi ve çıkarılabilir diskte deneme (testler adımları yazılımla keser)

## Ölçüm

Geliştirme bilgisayarında, 10.000 şarkıyla, Release derlemede tek çalıştırma: parolayla açma 105–141 ms, kütüphaneyi yükleme 138–159 ms, şarkı ekleme 208–217 ms, arama 16–56 ms, tam kontrol 73 ms. Yalnız fikir verir; referans donanımda ölçülmedi.

## Görseller (Aşama 8)

- `Artwork/{UUID}.jpg.enc`, JSON dosyalarıyla aynı `EncryptedBlob` biçimindedir (tür: `artwork`). Hesabın ve görselin kimliğine bağlıdır; dosyalar birbirinin veya başka hesabın yerine geçemez.
- Görsel sayısı, yaklaşık boyutu ve değişme zamanı görünür.
- Manifestte yer almaz ve yedek kopyası yoktur. Eksik, bozuk veya sahipsiz görseli haftalık kontrol bildirir.
- Geri alma için bekletilen görsel, hesap kapanırken silinir. Uygulama çökerse dosya "sahipsiz" olarak bildirilir; kendiliğinden silinmez.

## Şarkı sözleri (Aşama 9)

- `Lyrics/{UUID}.json.enc`, görsellerle aynı biçimdedir (tür: `lyrics`); görsel dosyası söz yerine geçemez. Sürümün adı, dili ve açıklaması şifreli `lyrics` belgesindedir.
- Görünen: söz dosyası sayısı, yaklaşık boyutu ve değişme zamanı. İkinci kopyası yoktur; bozuk metin açılmaz ve bildirilir, boş söz gibi gösterilmez.
- Kullanıcının dışa aktardığı TXT/LRC dosyası şifresizdir.
- Müzik, video ve Canvas için: [Sifreli_Muzik_Bicimi.md](Sifreli_Muzik_Bicimi.md).

## Dinleme verileri ve profil fotoğrafı (Aşama 10)

- Dinleme geçmişi (`History/YYYY/MM`), hedefler, Smart Mix ayarı ve söz dizini, hesabın diğer belgeleriyle aynı kasada ve manifesttedir. Manifestte olmayan dosya açılmaz; başka aya kopyalanan dosya geçmişe karışmaz.
- Görünen: hangi aylarda dinleme olduğu, dosyaların yaklaşık boyutu ve değişme zamanı. Şarkı adları, saatler ve söz metni görünmez.
- Bozuk ay kenara ayrılır ve kullanıcıya bildirilir; diğer aylar açılır. Bozuk söz dizini yeniden kurulur.
- Profil fotoğrafı `Artwork` içindedir; kimliği şifreli profil belgesindedir. Değiştirilince eskisi silinir.
- Kullanıcının dışa aktardığı PDF, PNG, CSV ve JSON dosyaları şifresizdir.

## Yedek ve işlem geçmişi (Aşama 11)

- Yedeğin biçimi, korudukları ve korumadıkları ayrı belgededir: [Yedek_Bicimi.md](Yedek_Bicimi.md).
- İşlem geçmişi (son 20 işlem) şifreli kasadadır; kayıt adlarını içerebilir. Parola, anahtar veya dosya içeriği içermez.
- Dışa aktarılan müzik dosyaları ve birleştirme raporunun metin dosyası şifresizdir.

## Taşıma, anahtar yenileme ve silme (Aşama 12)

| Adım | Kesilirse geçerli olan |
|---|---|
| 1. Taslak klasörün yeri kayıt defterine yazılır | Eski klasör |
| 2. Dosyalar taslağa yazılır, diskten yeniden okunup karşılaştırılır | Eski klasör; taslak açılışta silinir |
| 3. Taslak asıl adını alır ve gerçekten açılır | Eski klasör |
| 4. `registry.json` tek yazmada yeni klasörü gösterir | Yeni klasör |
| 5. Eski klasör silinir (önce `header`) | Yeni klasör; silme açılışta tamamlanır |

- Yeni klasör 4. adımdan sonra okunamıyorsa (disk çıkarıldıysa) eskisine dönülür.
- Anahtar yenilemede bütün dosyalar yeni Master Key ve yeni DEK'lerle yazılır. Eski kurtarma anahtarı, eski zarflar ve eski oturum belirteci yeni klasörü açmaz.
- Yenileme geçmişe işlemez: eski yedeği veya eski klasörün kopyasını elinde tutan ve onun sırrını bilen biri o günkü veriyi okuyabilir.
- Eski anahtarı bilen biri, aynı hesaba aitmiş gibi görünen sahte bir yedek üretebilir. Kullanıcı onu açıp ön izlemeyi onaylamadıkça hesaba girmez.
- `registry.json` şifresizdir; `foldersToRemove` yalnız hesap kimliği ve klasör yolu içerir.
- Silinen dosyaların SSD'den veya sistem anlık görüntülerinden kurtarılamayacağı garanti edilmez. Anahtar zarfları da aynı diskte olduğu için bu sınır onları da kapsar.

**Düzeltilen hata:** Yenilenen dinleme geçmişi ve arama dizini dosyalarının eski sürümleri silinmiyor, "tanınmayan dosya" olarak bildiriliyordu. Artık siliniyor. Eski birikenleri tam kontrol temizler; yalnız hesabın anahtarıyla açılan ve yerine daha yenisi geçerli olan dosya silinir.

## Yayın öncesi gözden geçirme (17 Aralık 2026)

Kod taramasıyla bakıldı.

- Uygulama ağ bağlantısı kurmaz. Tek dış bağlantı, kullanıcının tıkladığı GitHub adresidir.
- Sistemin geçici klasörü kullanılmaz; geçici dosyalar hedefin yanındadır ve şifreli hesapta şifrelidir.
- Hata günlüğüne yalnız hata türü, kodu ve metot adları yazılır. Parola ve dosya yolu sızmadığını testler denetler.
- Bilinen güvenlik açığı olan NuGet paketi yoktur (`dotnet list package --vulnerable`).
- Windows bir çökmede bellek dökümü alırsa, açık hesabın anahtarı o dökümde bulunabilir. Mulip döküm oluşturmaz veya göndermez.
