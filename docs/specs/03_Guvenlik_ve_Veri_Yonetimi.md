# MULIP — GÜVENLİK VE VERİ YÖNETİMİ ŞARTNAMESİ

**Belge:** 03 — Security and Data Management Specification (SDMS)  
**Sürüm:** 1.0 — Birleştirilmiş çalışma sürümü

## 1. Güvenlik hedefi ve sınırlar

Gerçek kullanıcı hesapları disk üzerinde şifreli tutulur. Hesaplar birbirinden ayrılır; parola, kurtarma anahtarı, Master Key ve DEK düz metin olarak kalıcı yazılmaz. Bütünlük doğrulanamayan dosya sessizce onarılmaz veya silinmez.

**[ONAYLANDI — 18.12.2026, Aşama 13]** İstisna: kullanıcı kurulumda "Hesabı şifrele" kutusunu işaretsiz bırakırsa hesap **şifresiz** olur (Belge 01 §3.1). Bu hesabın dosyaları diskte düz metindir ve bilgisayara erişen herkes okuyabilir; ekran bunu söyler.
- Şifresiz hesabın isteğe bağlı parolası ve güvenlik sorusu cevabı da düz metin yazılmaz ve loglanmaz. İkisi de §4'teki Argon2id parametreleriyle mevcut anahtar zarfı (`KeyEnvelope`) ile saklanır: rastgele bir sınama değeri mühürlenir, doğrulama zarfı açabilmektir. Yeni kriptografi yoktur.
- Bu parola yalnız uygulamanın kapısıdır, veriyi korumaz. Güvenlik sorusuyla sıfırlanabilmesi bu yüzden kabul edildi; yanlış cevap sınırı yoktur.
- Şifresiz hesap şifreli hesabın klasörünü, anahtarlarını, cihaz kayıtlarını ve Demo'yu açamaz; şifreli hesap da şifresiz hesaba yazmaz. İki tür birbirine dönüştürülmez ve birleştirilmez.

Yerel şifreleme; işletim sistemi veya kullanıcı hesabı ele geçirilmişse, uygulama açıkken süreç/bellek saldırganın kontrolündeyse, parola/kurtarma anahtarı ele geçirilmişse ya da kullanıcı dışa şifresiz dosya aktarmışsa mutlak koruma garantisi vermez. Tehdit modeli bu sınırları açıkça belirtir.

## 2. Hesap kimliği ve parolalar

- Her hesap UUID; görünen ad değişebilir.
- Ana parola ve yedekleme parolası: min 8, max 128 karakter; zorunlu büyük/küçük harf/rakam/sembol kompozisyonu yok. Parola sessizce trim/normalize edilmez; doğrulama ve KDF girdisi tutarlı UTF-8/karakter politikasına sahip olur.
- Parola düz metin saklanmaz/loglanmaz.
- Ana parola değişikliği mevcut ana parolayla yapılır; gerektiğinde yedekleme parolası veya kurtarma anahtarı alternatif doğrulama olabilir. Yeni salt/KDF parametresi ve KEK ile aynı Master Key yeniden sarılır. Yeni zarf doğrulanmadan eski zarf silinmez.
- Yedekleme parolası değişikliği mevcut yedekleme parolasıyla yapılır; gerektiğinde ana parola veya kurtarma anahtarı alternatif doğrulama olabilir. Eski `.mylibrary` dosyaları eski yedekleme parolasıyla açılmaya devam eder.
- Üç kurtarma yöntemi de kaybedilirse hesap verisinin kurtarılamayabileceği kullanıcıya açıkça bildirilir.

## 3. Anahtar hiyerarşisi

Hesap oluşturulurken kriptografik olarak güvenli rastgele sayı üreteci (CSPRNG) ile 256 bit Master Key üretilir. Master Key ana parola, yedekleme parolası veya kurtarma anahtarından doğrudan türetilmez; bu sırlar Master Key'i koruyan ayrı Anahtar Şifreleme Anahtarları (KEK) üretir.

- Ana parola -> Argon2id + hesaba özel rastgele salt -> ana KEK -> AES-256-GCM ile korunan Master Key zarfı.
- Yedekleme parolası -> bağımsız Argon2id + salt -> yedek KEK -> yedek zarfı.
- Kurtarma anahtarı -> HKDF-SHA-256 ile kurtarma KEK -> kurtarma zarfı.
- Master Key -> her dosya için rastgele 256 bit DEK oluşturma ve bu anahtarı sarma.
- Her dosyanın DEK'i Master Key ile sarılır. Parola değişikliği yalnız Master Key zarfını değiştirir; medya yeniden şifrelenmez.

HKDF, parola saklama veya parola tabanlı anahtar türetme işlevi olan Argon2id'nin yerine kullanılmaz. Salt, nonce, algoritma kimliği, parametre kümesi, anahtar sürümü ve zarf sürümü kaydedilir.

## 4. Argon2id ve kriptografi kütüphanesi

Başlangıç adayı NSec.Cryptography 26.4.0 (MIT lisanslı) olup Argon2id, XChaCha20-Poly1305, AES-256-GCM, HKDF, Ed25519 ve X25519 API'lerini sunar. NuGet uyumluluk bilgisi .NET 9 ve üzerini belirtir; .NET 10 ile derleme ve test yapılmalıdır. NSec'in mevcut Argon2id API'si paralellik değerini p=1 ile sınırlar; p=4 varsayılmamalıdır.

Başlangıç parametre adayı 64 MiB, 3 tur, p=1'dir. Bu değerler kesin güvenlik profili değildir; OWASP/RFC 9106 rehberliği ve performans ölçümleriyle hedeflenen en düşük donanımda ayarlanmalıdır. Salt en az 16 bayt rastgele olmalı ve her parola zarfı için bağımsız üretilmelidir. Parametreler hesap başlığında saklanmalı ve gelecekte yükseltilebilmelidir.

CSPRNG için işletim sisteminin güvenli rastgele sayı kaynağı veya .NET `RandomNumberGenerator` kullanılmalıdır. .NET `AesGcm`, küçük dosya ve anahtar zarfı işlemleri için değerlendirilebilir; nonce 96 bit, doğrulama etiketi 128 bit olmalıdır. Aynı anahtar altında nonce asla yeniden kullanılmamalıdır. AAD; dosya UUID'si, veri türü ve biçim/şema sürümü gibi şifrelenmeyen bağlamı doğrulamalıdır.

## 5. Büyük medya dosyası şifreleme

Müzik/video büyük olduğundan komple RAM'e alınmaz. Medya oynatıcı random seek gerektirir; sırf sıralı akış şifreleme bu kullanım için yeterli değildir.

**[TEKNİK KARAR] (Aşama 7, kullanıcı onaylı):** Müzik dosyaları için Google Tink'in yayımlanmış ve akademik olarak incelenmiş `AES256_GCM_HKDF_1MB` akış şifrelemesi uygulandı. Video ve Canvas aynı biçimi kullanır. Dosya anahtarı Master Key ile sarılır; dosya, hesap UUID'sine, dosya UUID'sine ve türüne bağlanır. Parça değişikliği, sıra değişimi ve eksik son saptanır. **[DOĞRULAMA]** Aşağıdaki yayın koşulları tamamlanmadan şifreli hesaplarda müzik yayımlanmaz. Biçim, sınırlar ve inceleme listesi: `docs/security/Sifreli_Muzik_Bicimi.md`.

**[ONAYLANDI — 23.12.2026] Şifreli medyanın yayın koşulları.** Önceki "bağımsız inceleme şarttır" kuralının yerine geçer. Mulip'in çevresinde incelemeyi yapabilecek bağımsız bir uzman olmadığı için kullanıcı bu kararı riskini bilerek verdi.

1. Önce şifreli müzik içermeyen, dağıtılabilir bir sürüm (belki 1.0) yayımlanır. Şifreleme çalışması sürerken yeni özellik eklenmez.
2. Yeni kriptografik protokol icat edilmez; yalnız yayımlanmış ve incelenmiş yöntemler kullanılır.
3. Kodu Claude yazar ve `docs/security/` altındaki listelerle inceler. Kod ayrıca, yazıldığı konuşmayı bilmeyen ayrı bir oturumda incelenir. Bulgular ve sonuçları yazılır.
4. Google Tink ile iki yönlü uyumluluk, bozma, kesme, yer değiştirme, başka hesaba taşıma, yanlış parola, ani kapanma, dolu disk, ileri sarma ve hız testleri geçer.
5. Kullanıcı şifreli hesabın bütün davranışlarını yaklaşık 1 hafta dener; kusur kalmaz ve hız kabul edilir.
6. Uygulama, README ve sürüm açıklaması asıl dosyaların saklanmasını önerir. Bağımsız inceleme yapılmadığı uyarısı yazılmaz; yapıldığı da iddia edilmez (28.12.2026 kullanıcı kararı).

**Bırakılan aday:** dosya başına DEK ile XChaCha20-Poly1305 kullanılarak bağımsız authenticated chunks. Her blok için 24-byte nonce benzersiz olmalı; AAD en az file UUID, format version, chunk index ve plaintext length'i bağlamalıdır. Beklenen chunk count/total length, authenticated footer veya encrypted/authenticated manifest ile doğrulanmalıdır. Böylece chunk swap/reorder, modify, missing/truncation saptanabilir ve gerekli blok random-access decrypt edilebilir.

Bu bir dosya formatı/protokol tasarımıdır; kodlama aracı kendi başına kriptografik protokol icat edip üretime alamaz. Üretim öncesi prototype ve yukarıdaki yayın koşulları şarttır. LibVLCSharp custom Stream: read/seek/length/dispose/concurrent access gerçek dosyayla test edilir. Şifresiz kalıcı medya dosyası oluşturulmaz. Motor dosya yolu şart koşarsa yalnız restricted temporary directory, kısa ömür ve lock/startup cleanup uygulanır; bu yol tercih değil fallback ve güvenlik incelemesi gerektirir.

Libsodium SecretStream, sıralı ve doğrulanmış yedekleme akışı için adaydır; rastgele erişimli müzik/video kapsayıcısı yerine kullanılmaz. Her mesaj/parça doğrulanır; yedekleme biçiminde son etiket ve akışın kesilme kontrolü kullanılır.

**[TEKNİK KARAR] (Aşama 8, kullanıcı onaylı):** Gerçek hesaplardaki kapak ve fotoğraflar, hesap kayıtlarını koruyan mevcut `EncryptedBlob` biçimiyle `Artwork/{UUID}.jpg.enc` dosyalarında saklanır; hesaba ve görselin kimliğine bağlıdır. Çözülmüş görsel diske yazılmaz, hesap kilitlenince önbellekten bırakılır ve Windows medya kutusuna verilmez. Görsellerin ikinci kopyası tutulmaz; bozulan görsel onarılamaz, yalnız bildirilir. Müzik ve video ayrı biçimdedir (yukarıdaki Tink kararı).

**[TEKNİK KARAR] (Aşama 9, kullanıcı onaylı):** Gerçek hesaplarda söz metinleri, görsellerle aynı `EncryptedBlob` biçimiyle `Lyrics/{UUID}.json.enc` dosyalarındadır.

## 6. Kurtarma anahtarı

Hesap oluşturulurken yüksek entropili rastgele kurtarma anahtarı zorunlu olarak üretilir ve kullanıcıya bir kez gösterilir. İsteğe bağlı olarak ayrı bir kurtarma dosyasına aktarılabilir. Anahtar hesap klasöründe düz metin tutulmaz. Anahtar yenilenirken yeni anahtarın çalıştığı doğrulanmadan eski anahtar geçersiz kılınmaz. Kurtarma anahtarının kaybedilmesinin sonuçları kullanıcıya açıkça anlatılır.

## 7. Güvenilir cihazlar ve oturum

- Sınırsız sayıda güvenilir cihaz kaydı desteklenir.
- Her cihazın UUID'si ve anahtar çifti bulunur. Özel anahtar Windows DPAPI/Credential Manager, macOS Keychain veya Linux Secret Service/libsecret gibi işletim sistemi güvenli deposunda tutulur. Genel anahtar hesap kayıtlarında saklanır.
- Cihaz imzalama ve kimlik kanıtlama için Ed25519; anahtar anlaşması gerekiyorsa X25519 değerlendirilir. Bir algoritmanın kütüphanede bulunması tek başına güvenli cihaz protokolü oluşturmaz; cihaz kaydı ve anahtar sarma akışı ayrıca tehdit modellemesine tabi tutulur.
- Linux'ta güvenli anahtar deposu yoksa özel anahtar düz metin saklanmaz; güvenilir cihaz kalıcılığı devre dışı bırakılır veya güvenli kurulum sağlanır.
- Yeni cihaz ana parola, yedekleme parolası veya kurtarma anahtarıyla eklenebilir; eski cihaz onayı gerekmez.
- Cihaz iptali, erişilen güncel hesap kopyasında cihaz kaydını geçersiz kılar. Bağımsız eski `.mylibrary` kopyalarında iptal otomatik senkronize olmaz; eski bir kopya üzerinden önceden kopyalanmış veriler uzaktan silinemez.
- Güvenilir cihaz kaydı “bu cihaz daha önce yetkilendirildi” anlamına gelir; oturum devamlılığı politikasından ayrıdır. Normal uygulama kapanışından sonra tek kullanımlık oturum devamlılık belirteci kullanılabilir. İşletim sistemi yeniden başlatılırsa, uygulama zorla sonlandırılırsa veya çökerse ana parola istenir. Güvenilir cihazın yeniden kaydedilmesi gerekmez; ancak cihazın tanınması parola gereksinimini kaldırmaz. Bu kural, önceden belirlenen “normal kapanışta oturumu sürdür; yeniden başlatma/zorla kapatma/çökme sonrasında parola iste” davranışını korur.
- Manuel kilit parola ister; önceki sayfa ve kuyruk konumu saklanır; oynatma durur ve otomatik başlamaz. Etkinlik zaman aşımıyla otomatik kilit yoktur. Ekran kapanması/uyku/hibernation kendi başına hesap kilidi değildir; uyku/hibernation sırasında ses durur ve uyanınca otomatik başlamaz.
- Hesap değiştirme sırasında mevcut durum kaydedilir, oynatma durdurulur, anahtarlar bellekten temizlenmeye çalışılır, hedef hesap doğrulanır ve etkin olmayan hesap bellekten çıkarılır.

Oturum belirteci önerisi: tek kullanımlık olmalı, işletim sisteminin güvenli deposuyla korunmalı ve mümkünse mevcut OS açılış kimliğine bağlanmalıdır; normal kapanış sonrasında yalnız bir kez tüketilmelidir. Açılış kimliği veya tek kullanımlık belirteç yaklaşımı işletim sistemleri arasında güvenilir biçimde uygulanamıyorsa platforma özgü güvenli geri dönüş tanımlanmalıdır. Oturum sırrı düz metin dosyada tutulamaz.

**[TEKNİK KARAR — 17.12.2026, Aşama 12]** Linux'ta Secret Service deposu yoksa veya kilitliyse kullanılmaz sayılır: fazladan parola penceresi açılmaz, hesap parolası her açılışta sorulur. Sır, kullanıcının kendi D-Bus oturumundan "plain" aktarımla geçer; o oturuma erişen program aynı sırrı depodan zaten isteyebilir. macOS'ta imzasız uygulamanın kullanabildiği dosya tabanlı Anahtar Zinciri seçildi. **[DOĞRULAMA]** macOS bölümü hiçbir Mac'te denenmedi.

**[ONAYLANDI — 02.01.2027, 1.1.2] "Beni hatırla"** yukarıdaki "yeniden başlatma/zorla kapatma/çökme sonrasında parola iste" kuralının kullanıcı seçimine bağlı istisnasıdır; seçilmezse kural aynen sürer.
- Şifreli hesapta Master Key, parolalı şifresiz hesapta parola zarfının SHA-256 özeti işletim sisteminin güvenli deposunda hesap başına ayrı kayıtta (`remember-{UUID}`) durur. Parola yazılmaz. Kayıt hesap klasörüne ve yedeğe girmez; düz metin dosyada tutulmaz.
- Kayıt tek kullanımlık değildir ve açılış kimliğine bağlı değildir. Açılışta başlık imzası ve cihazın Ed25519 kaydı yine sınanır; yetkisi kaldırılmış veya başka cihazda parola istenir.
- Kayıt şu durumlarda silinir: listedeki kilit simgesi, Ayarlar'dan kapatma, ana parola değişikliği, bu cihazın yetkisinin kaldırılması, Master Key yenileme, hesabı silme veya listeden kaldırma. Şifresiz hesapta parola değişince özet eşleşmez. Silinemezse kullanıcıya söylenir.
- Kabul edilen risk: aynı işletim sistemi oturumunu kullanan kişi veya program hesabı açabilir; ekran bunu yazar.

**[ONAYLANDI — 02.01.2027, 1.1.2] Kilitlemeden çıkış.** "Hesaptan çık" düğmesi hesabı kapatır ama anahtarını (şifresiz hesapta parola zarfının özetini) yalnız bellekte tutar; diske veya güvenli depoya yazmaz. Bu, yukarıdaki "hesap değiştirirken anahtarlar bellekten temizlenir" kuralının istisnasıdır. Anahtar; hesap yeniden açılınca, listedeki kilit simgesine basılınca, hesap silinince ve Mulip kapanınca veya çökünce yok olur. Bu cihazın yetkisi kaldırılmışsa tutulmaz. Hesabın diski çıkınca ve başka hesap yedekten kurulurken hesap kilitlenir. Kabul edilen risk: Mulip açıkken bilgisayarı kullanan kişi, çıkılmış ama kilitlenmemiş hesabı açabilir.

## 8. Demo hesabı izolasyonu

Demo hesabı şifresiz, şifrelenmemiş ve sahte örnek veriler içeren yerleşik bir çalışma alanıdır. Nihai ürünün parçasıdır ve öğretmen sunumu için hızlı erişim yolu bulunmalıdır; normal ilk kurulumda öne çıkarılmaz. Demo veri alanı gerçek hesap depolamasından ayrıdır ve gerçek Master Key'lere ya da gerçek hesap klasörlerine erişemez. Demo verisi değiştirilebilir; yalnızca kullanıcının açık “Demo Verilerini Sıfırla” komutuyla başlangıç paketine döner. Uygulama güncellemesi kullanıcının demo değişikliklerini silmez. Demo hesabı silinemez, başka hesaba aktarılamaz ve gerçek kullanıcı hesabına dönüştürülemez. İzolasyon testleri zorunludur. Demo içerikleri sahte ve dağıtım/telif koşulları uygun örnek medyadan oluşur.

## 9. Dosya yapısı, kayıt defteri ve header

Mantıksal yapı:

```text
MulipData/
  AccountRegistry/registry.json
  Accounts/{AccountFolder}/
    header
    account.json.enc
    manifest.json.enc
    Music/{UUID}.flac.enc   (MP3 ve AAC için .mp3.enc, .m4a.enc)
    Artwork/{UUID}.jpg.enc
    Videos/{UUID}.mp4.enc
    Canvas/{UUID}.mp4.enc
    Lyrics/{UUID}.json.enc
    Data/*.json.enc
    History/YYYY/MM/*.enc
    Trash/*
    Operations/*
    Tombstones/*
    Recovery/*
```

Hesap kayıt defteri yalnızca hesap UUID'si, görünen ad, bilinen son klasör konumu ve son erişim zamanı gibi yönlendirme bilgilerini tutar; parola, anahtar veya kurtarma bilgisi içermez. Header; hesap UUID'si, biçim/şema sürümü, şifreleme ve KDF kimlikleri, salt/parametreler ve anahtar zarfı metadata'sını içerir; düz metin sır içermez. Dosya yolları göreli, medya dosya adları UUID temelli olmalıdır.

Manifest encrypted/authenticated; file UUID/type/expected size/chunk count/version/wrapped DEK/metadata. AES-GCM/AEAD tag gerçek içerik integrity'sidir; boyut/hash yalnız ön kontrol değil, tam kriptografik doğrulamanın yerine geçmez. En az iki geçerli manifest sürümü korunur; yeni manifest doğrulanıp atomik aktif edilmeden eskisi silinmez.

**[TEKNİK KARAR — 17.12.2026, Aşama 10]** Dinleme geçmişi, hedefler, Smart Mix ayarı ve söz dizini, diğer hesap belgeleriyle aynı şifreli kasada ve manifest'te tutulur. Klasöre sonradan konan veya başka adla kopyalanan belge açılmaz. Profil fotoğrafı küçültülmüş JPG olarak `Artwork` içinde şifrelidir; değişince eskisi silinir. Dosya adlarından yalnız hangi ayda dinleme olduğu anlaşılır, içeriği anlaşılmaz. Dışa aktarılan CSV, JSON, PDF ve PNG dosyaları kullanıcının seçtiği yere **şifresiz** yazılır; ekran bunu söyler. CSV'de formül gibi başlayan metinlerin önüne kesme işareti konur.

## 10. Güvenli yazma ve kurtarma

Tek JSON dosyası değiştiğinde yalnızca o dosya yeniden şifrelenir. İşlem sırası: serileştirme, yeni nonce ile şifreleme, geçici dosyaya yazma, diske aktarmayı tamamlama, şifre çözerek doğrulama, atomik değiştirme ve manifest/işlem günlüğünü güncellemedir. Birden fazla dosyayı etkileyen işlemler işlem günlüğü ve kurtarma durumuyla yönetilir. İşlem ortasında eski geçerli veri korunur. Açılışta geçici dosyalar kontrollü incelenir; tanınmayan dosyalar otomatik silinmez.

Medya ve kayıt tutarlılığı: medya dosyası güvenli şekilde hazır olmadan şarkı kaydı tamamlanmış sayılmaz. Sahipsiz medya veya medya dosyası eksik kayıt kurtarma raporuna girer. İçe aktarma oturumu durumu kalıcı kaydedilir; başarılı kayıtlar korunur, yarım kalan işler kurtarılabilir olmalıdır.

**[TEKNİK KARAR — 16.12.2026]** Şifreli JSON dosyaları yerinde değiştirilmez: yeni dosyalar ve ikinci kopyaları yazılır, kayıt manifest değişince geçerli olur, işlem günlüğü yarım kalan artıkları bulur. Her yazımda yeni DEK üretilir; sarılı DEK manifestte değil dosyanın içindedir. Ayrıntılar ve inceleme listesi: `docs/security/Hesap_ve_Sifreli_Depolama_Notlari.md`. Bu karar müzik/video kapsayıcısını kapsamaz.

**[TEKNİK KARAR — 28.12.2026, kullanıcı onaylı] Müzik ve video dosyalarının yazılması.**
- Sıra: geçici şifreli dosya → diske aktarma → dosyayı diskten çözüp SHA-256 özetini kaynakla karşılaştırma → asıl ad → kütüphane kaydı. Kayıt başarısız olursa dosya silinir. İkinci kopya tutulmaz.
- `header` biçim sürümü 1 veya 2'dir. İlk medya dosyasından **önce** 2 yazılır ve imzası yenilenir. Sürüm 2'yi tanımayan Mulip 1.0.1 ve öncesi hesabı açmaz; böylece müziği kayıp sanıp kaydı bozamaz.
- Tam kontrol bütün medya parçalarını çözerek doğrular; eksik, bozuk ve sahipsiz dosyayı bildirir, hiçbirini kendiliğinden silmez.

## 11. Veri bütünlüğü kontrolü ve onarım

- Her açılışta hafif kontrol; haftalık kapsamlı kontrol; kullanıcı tarafından başlatılan tam kontrol; çökme/disk sorunu sonrasında etkilenen dosyalar öncelikli kontrol edilir.
- Kontrol oynatmayı engellemez; kaynak tüketimi sınırlandırılır.
- Sorunlar: bozuk ilişkiler, eksik medya, yinelenen UUID, bozuk JSON, AEAD doğrulama hatası, manifest girdisi eksikliği ve dosya boyutu uyuşmazlığı.
- Güvenli otomatik onarım örnekleri: eksik sanatçı -> Unknown Artist; eksik albüm -> bağımsız Single; çalma listesindeki geçersiz ilişki -> yalnız geçersiz ilişkiyi temizle, diğerlerini koru; eksik artwork -> varsayılan görsel. Yinelenen UUID otomatik birleştirilmez. Bozuk JSON silinmez; önce önceki sürüm/kurtarma denenir, yoksa kullanıcı onayı beklenir. Belirsiz onarım otomatik yapılmaz.
- Onarım öncesinde yalnız etkilenen JSON dosyalarının geçici yedeği alınır; yedek alınamazsa riskli onarım başlatılmaz. Onarım başarısız olursa geri alma uygulanır.
- Rapor; sorun, otomatik onarım, varsayılanla değiştirme, çözülmemiş durum, kullanıcı eylemi, zaman, işlemi yapan (otomatik/kullanıcı), sonuç ve veri değişikliğini içerir. Çözülmemiş sorunlar Ayarlar > Veri Bütünlüğü ve Otomatik Onarım yanında kırmızı sayaçla gösterilir. Sorun çözülünce sayaç azalır; geçmiş raporu korunur.
- **[AÇIK]** Güvenli otomatik onarımı tamamen kapatma veya davranış seviyesini seçme arayüzü henüz tasarım kararıdır. Varsayılan yalnızca güvenli onarımlardır; güvensiz/belirsiz onarım hiçbir ayarda otomatik yapılmaz.

## 12. Çöp Kutusu ve tombstone

Çöp Kutusu kullanıcı tarafından geri alınabilen yumuşak silme mekanizmasıdır. Varsayılan saklama 30 gündür; seçenekler 7/14/30/60/90/180 gün ve sınırsızdır. Süre her öğenin kendi silinme tarihinden hesaplanır; süre dolan öğeler sonraki açılışta temizlenir ve kullanıcı bilgilendirilir. Tombstone yalnızca Çöp Kutusu süresi dolduğunda veya kullanıcı kalıcı silme yaptığında oluşturulur. Kayıt; varlık UUID'si, türü, silme sürümü/zamanı/kapsamını içerir ve eski yedekten yeniden ortaya çıkmasını engeller. Tombstone'lar gelişigüzel süresi dolan kayıtlar değildir; desteklenen bağımsız yedek kopyalarının eski kaydı yeniden getiremeyeceği güvenle kanıtlanana kadar saklanır. Bağımsız yedekler süresiz bulunabileceğinden küçük tombstone metadata'sının varsayılan saklama süresi fiilen süresizdir. Albüm/sanatçı/liste silme davranışları Belge 01'deki varlık bazlı kurallara uyar.

## 13. Yedekleme: `.mylibrary`

Yedekleme yalnızca manueldir; otomatik yedekleme yoktur. Tek taşınabilir dosya hesap profili, bütün JSON/veri dosyaları, müzik, görsel, video, Canvas, söz, geçmiş, istatistik, favori, liste, ayar, Çöp Kutusu, işlem geçmişi ve tombstone kayıtlarını içerir. Varsayılan ad `account_name.mylibrary`; kullanıcı Farklı Kaydet ile ad ve konum seçer. İşlem akış tabanlıdır; 20 GB sınıfındaki kütüphanelerle test edilir, kanıtlanmış bir kapsayıcı veya dosya sistemi sınırı yoksa ürüne keyfî 20 GB sınırı konmaz. JSON sıkıştırılabilir; ses/video yeniden sıkıştırılmaz. Yedek yedekleme parolasıyla korunur; şifreli hesap verisini ve bu parola için korunan Master Key zarfını içerir. Ana parola değişikliği eski yedekleri geçersiz kılmaz; eski yedekler eski yedekleme parolasıyla açılabilir.

Yedekleme sırasında hesabın tamamı kilitlenir ve oynatma durur; hesaba veri yazılmaz. İşlem iptal edilebilir; tahmini boyut ve boş alan gösterilir. Başarı yalnız bütünlük doğrulamasından sonra bildirilir. İptal/başarısızlıkta kısmi yedek silinir; temizleme başarısızlığı raporlanır ve dosya geçerli yedek olarak işaretlenmez. Geri yükleme hesabı kilitler, ayrı hazırlık alanında çalışır ve etkinleştirmeden önce doğrulama yapar; hata mevcut hesabı değiştirmez.

Kapsayıcı sürümlüdür. Yeni yazılım eski yedeği kopya üzerinde okuyup taşıyabilir; kaynak yedek değiştirilmez. Eski yazılım ileri sürüm yedeği açamaz ve kullanıcıya açıklama gösterir. Aynı hesaba geri yükleme Account UUID'yi korur. Yeni hesap olarak içe aktarma yeni Account UUID ve yeni güvenlik bilgileri/anahtar hiyerarşisi oluşturur; şarkı/sanatçı/albüm/medya UUID'leri korunabilir, DEK'ler yeni Master Key altında yeniden sarılır; eski cihaz özel anahtarları aktarılmaz.

**[TEKNİK KARAR — 17.12.2026, Aşama 11]**
- Yedek için SecretStream kullanılmadı: hesabın dosyaları zaten şifrelidir, ikinci bir şifreleme katmanı eklenmez. JSON bu yüzden sıkıştırılmaz.
- Yeni hesaba yalnız DEK'i yeniden sarmak yetmez; dosyaların içeriği de hesap UUID'sine bağlıdır. Dosyalar bellekte çözülüp yeni hesap için yeniden şifrelenir. Müzik ve video da aynı yoldan parça parça geçer; çözülmüş hâli diske yazılmaz ve büyük kütüphanede süre alır.
- Medya içeren yedeğin biçim sürümü 2'dir; içermeyen yedek sürüm 1 kalır ve eski Mulip de onu açar. Bozuk medya yedeğe girmez, sayısı bildirilir (28.12.2026).
- Yedekte yalnız yedekleme parolası zarfı bulunur. Ayrıntılar ve inceleme listesi: `docs/security/Yedek_Bicimi.md`.

**[TEKNİK KARAR — 18.12.2026, Aşama 13] Şifresiz hesap dosyaları ve `.mylibrary-open`.**
- Şifresiz hesap klasörü: `account.json` (biçim, sürüm, kimlik, profil, parola ve cevap zarfları), `library.json` ve `library.previous.json`, `settings.json`, `playback.json`, geçmiş/hedef/Mix belgeleri, `Music/{UUID}.flac|.mp3|.m4a`, `Videos/`, `Canvas/`, `Artwork/`, `Lyrics/`, `Operations/`, `Recovery/`. Yazma yine geçici dosya + doğrulama + güvenli değiştirme ile yapılır.
- `.mylibrary-open` sıkıştırmasız ZIP64'tür: `mulip-open-backup.json` (biçim, sürüm, hesap kimliği, ad, tarih), `files/NNNNNN` parçaları ve sonda `manifest.json` (göreli ad, boyut, SHA-256). Okuyucu her parçayı özetiyle karşılaştırır; biçim adı, sürümü veya özet tutmazsa yedek "bozuk" veya "daha yeni sürüm" sayılır. Parola ve cevap zarfları yedeğe girmez.
- Birleştirme: yeni medya `Operations/merge-*` hazırlık klasörüne yazılıp doğrulanır → değişecek JSON'ların kopyası `Recovery/before-merge-*` içine alınır → `Operations/merge.json` günlüğüne "uygulandı" yazılır (geri dönülmez nokta) → dosyalar yerine konur → temizlik. Açılışta günlük "uygulandı" diyorsa iş tamamlanır, demiyorsa hazırlık silinir.

## 14. Birleştirme algoritması

Aynı UUID'li kaynak kayıtta `LastModifiedAt` değeri daha yeni olan bütün kayıt kazanır. Zaman damgaları eşit ve içerikler farklıysa çakışma raporlanır; mevcut kayıt korunur, tahmin yapılmaz. Yedekte kaydın bulunmaması silindiği anlamına gelmez. Kalıcı silme bilgisi tombstone üzerinden anlaşılır. İlişki kayıtları ayrı ayrı birleştirilir; böylece farklı kopyalarda yapılan bağımsız eklemeler korunur. Dinleme olayları event UUID ile eklenir ve yinelenenler ayıklanır; mevcut olay ezilmez. Albüm/sanatçı türetilmiş alanları ve istatistikler yeniden hesaplanır. Ayarlar anahtar/kayıt bazında en yeni zaman damgasıyla birleştirilir; eşit zaman damgasında farklı değer varsa çakışma raporu oluşturulur. Birleştirme öncesinde mevcut hesabın anlık görüntüsü alınır; işlem hazırlık alanında yürütülür, dosya/ilişki/bütünlük doğrulaması yapılır, sonra atomik olarak etkinleştirilir. Hata olursa geri alma uygulanır. Rapor eklenen, güncellenen, değişmeyen, silinmesi korunan, çakışan ve başarısız kayıtlarla önce/sonra sayılarını içerir.

**[TEKNİK KARAR — 17.12.2026, Aşama 11]**
- Çöpteki kayıtta silinme zamanı değişme zamanı sayılır; son işlem geçerlidir. Çöpte kalan şarkının diğer kopyadaki sözleri ve görselleri çöpteki kayda eklenir.
- Birlikte duramayan bağlardan (ikinci albüm, aynı şarkının listede ikinci kez bulunması) yenisi kalır ve bildirilir. Dördüncü Canvas ve yedekteki kayıt kazanınca değişen kapak Çöp Kutusu'na gider.
- Oynatma kuyruğu, cihaz kayıtları, bütünlük raporları ve arama dizini birleştirilmez.

## 15. Anahtar rotasyonu ve hesap silme

Parola değişikliği yalnızca Master Key zarfını yeniden oluşturur. Master Key rotasyonunda her dosyanın DEK'i yeni Master Key altında yeniden sarılır; DEK değişmiyorsa medya içeriğinin yeniden şifrelenmesi gerekmez. Yeni zarflar ve manifest doğrulanmadan eski sürüm kaldırılmaz. Algoritma geçişi sürümlü ve geri alınabilir olmalıdır.

“Başka cihazda devam et” hesap silme seçeneğinde önce `.mylibrary` oluşturulur ve bütünlüğü doğrulanır. Yedekleme başarısızsa yerel hesap korunur; başarılı olursa kullanıcıdan son onay alınır ve yerel hesap kaldırılır. “Bir daha kullanmayacağım” seçeneğinde kullanıcı doğrulanır, geri alınamaz işlem onayı alınır ve yerel hesap/kayıt defteri girdisi kaldırılır. SSD veya dosya sistemi anlık görüntülerinden adli düzeyde kesin silme garantisi verilmez.

**[TEKNİK KARAR — 17.12.2026, Aşama 12, kullanıcı onaylı]**
- **Anahtar yenilemede DEK'ler yeniden sarılmaz; dosyalar yeni DEK ile baştan şifrelenir.** Eski Master Key'i bilen biri eski DEK'leri de bilir; yalnız yeniden sarmak eski dosyaları ona açık bırakırdı. Müzik ve video için de aynı karar geçerlidir (28.12.2026): dosyalar baştan şifrelenir. Bu uzun sürer ve hesabın boyu kadar boş yer ister; ekran bunu önceden söyler. Medya içindeki bozukluk da yenilemeyi durdurur.
- Ana parola ve yedekleme parolası sorulur, ikisi de aynı kalır. Kurtarma anahtarı yenilenir; kullanıcı onu sakladığını onaylamadan iş başlamaz.
- Bozuk dosya varsa yenileme başlamaz. `Recovery` içindeki eski kopyalar yeni anahtara taşınmaz ve silinir; kullanıcıya önceden söylenir.
- Eski yedekler tanınsın diye hesabın şifreli `former-keys` belgesinde eski anahtarın HKDF-SHA-256 özeti durur; özetten anahtar elde edilemez.
- Silme kayıt defterine yazıldığı anda geçerlidir. Önce anahtar zarflarını taşıyan `header` silinir; geri kalan dosyalar yarım kalsa da açılamaz. Cihazın özel anahtarı ve oturum belirteci de silinir.
- Yalnız Mulip'in yazdığı adlar silinir. Klasörde bağlantı (junction) varsa içine girilmez.

## 16. Geçici çözülmüş medya ve bellek

Öncelik, medya içeriğini kalıcı dosya oluşturmadan bellek akışı üzerinden çözmektir. Şifresiz medya kalıcı olarak saklanmamalıdır. Medya motoru mutlaka dosya yolu gerektirirse erişimi sınırlandırılmış, yalnız oturum boyunca kullanılan geçici dizin tercih edilir; hesap kilitlendiğinde/uygulama kapandığında dosyalar silinir, sonraki açılışta kalanlar kontrol edilir ve temizleme hatası raporlanır. .NET yönetilen belleğindeki her anahtar kopyasının adli düzeyde kesin silindiği iddia edilmemelidir; mümkün olduğunda `CryptographicOperations.ZeroMemory` kullanılmalı, bellek kopyaları ve anahtarların yaşam süresi azaltılmalıdır. Günlüklerde parola/anahtar/içerik bulunmaz.

## 17. Günlük, bildirim ve işlem geçmişi ayrımı

Bu üç kayıt sistemi birbirine karıştırılmaz:

- Bildirim geçmişi: kullanıcıya gösterilen info/warning/error bildirimleri; en fazla 7 gün, filtreleme ve temizleme.
- İşlem geçmişi: son 20 kullanıcı işlemi ve en fazla 30 gün; işlem açıklaması ve sonuç.
- Teknik hata logları: teknik tanılama; uygulama bir sonraki sürüme güncellendiğinde eski loglar temizlenir, kullanıcı dilediği zaman silebilir/dışa aktarabilir. Mail istemcisi yalnız kullanıcı isteğiyle açılır; otomatik gönderim yoktur.

Hiçbirinde parola, kurtarma anahtarı, Master Key, DEK veya çözülmüş medya içeriği tutulmaz.

**[TEKNİK KARAR — 17.12.2026, Aşama 12]** Hata günlüğü hesaplardan önce de yazılabilmesi için şifresizdir. Bu yüzden hata metni kaydedilmez; metinde dosya yolu, şarkı veya kişi adı bulunabilir. Yalnız hatanın türü, kodu, sürümü ve geçtiği metot adları yazılır. Bildirim geçmişi şarkı adı taşıdığı için hesapta şifreli kasadadır. Bildirim geçmişi ve pencere yeri bu bilgisayara aittir: yedeğe girmez, birleştirilmez.

## 18. Depolama konumu, taşıma ve disk alanı

- Kullanıcı hesap klasörünü dahili veya harici diskte tutabilir. Uygulama taşınabilir sürümünün harici diskten çalıştırılması, hesap klasörünü otomatik olarak o diske taşımaz.
- Hesap konumu değiştirilirken önce yeni konuma kopya hazırlanır; header/Account UUID, manifest ve dosya bütünlüğü doğrulanır; ardından registry yeni yolu gösterecek şekilde güncellenir ve yeni konum etkinleştirilir. Doğrulama ve etkinleştirme tamamlanmadan eski klasör silinmez.
- Kullanıcı klasörü işletim sistemi üzerinden elle taşımışsa uygulama yeni konumu seçtirir; header UUID ve manifest doğrulanmadan hesabı açmaz.
- Harici disk çıkarılırsa yazmalar güvenli biçimde durdurulur, oynatma kesilir ve hesap kilitlenir. Disk yeniden bağlandığında bütünlük kontrolü yapılır. Disk yok diye boş hesap/kütüphane oluşturulmaz ve kayıt defteri silinmez.
- Depolama alanı yetersizse işlem güvenli noktada durur; önceki geçerli dosyalar korunur. Geçici dosyalar kontrollü temizlenir. Alan açılamıyorsa uygulama kullanıcıya depolama konumunu değiştirme veya yer açma seçeneklerini bildirir.
- Dosya sisteminin atomik değiştirme, kilitleme ve büyük dosya davranışları Windows/Linux/macOS üzerinde ayrı test edilir. Desteklenmeyen veya güvenilir yazma davranışı vermeyen dosya sistemlerinde kullanıcı uyarılır.

## 19. Kaynaklar ve zorunlu teknik inceleme

- OWASP Password Storage Cheat Sheet: Argon2id rehberi.
- RFC 9106: Argon2 parametreleri.
- NSec.Cryptography 26.4.0 API belgeleri/NuGet: algoritmalar ve p=1 Argon2 uygulama sınırı.
- .NET AesGcm belgeleri: nonce ve doğrulama etiketi gereksinimleri.
- Libsodium SecretStream belgeleri: sıralı ve doğrulanmış akış; rastgele seek gereken dosya biçimi yerine geçmez.
- Platform anahtar deposu belgeleri: DPAPI/Keychain/Secret Service.

Rastgele erişimli şifreli medya kapsayıcısı bir **güvenlik inceleme kapısıdır**; koşulları §5'tedir. Geliştirme aracı tarafından doğaçlama oluşturulan bir biçim üretimde kullanılamaz.
