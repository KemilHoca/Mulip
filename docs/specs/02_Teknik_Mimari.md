# MULIP — TEKNİK MİMARİ ŞARTNAMESİ

**Belge:** 02 — Technical Architecture Specification (TAS)  
**Sürüm:** 1.0 — Birleştirilmiş çalışma sürümü

## 1. Mimari yaklaşım

**[ONAYLANDI]** Mulip, mikroservis değil **Modular Monolith** olacaktır. Tek masaüstü uygulaması ve tek süreçte çalışan, sorumlulukları ayrılmış modüller kullanılır. UI, iş kuralları, veri erişimi, medya ve OS entegrasyonları ayrıdır. Gereksiz servis süreçleri veya dağıtık altyapı kurulmaz.

## 2. Teknoloji tabanı ve sürüm yönetimi

| Katman | Seçim | Durum / not |
|---|---|---|
| Dil | C# | Onaylı |
| Runtime | .NET 10 LTS (başlangıç referansı 10.0.16) | 8 Aralık 2026 Microsoft destek listesinde 10.0.16; destek sonu 14 Kasım 2028 |
| UI | Avalonia 12.2.2 | 12.2.1 referansının yaması; sürüm `Directory.Packages.props` içinde sabit |
| UI pattern | MVVM | Onaylı |
| MVVM toolkit | CommunityToolkit.Mvvm 8.4.2 | Başlangıç adayı |
| Theme | Avalonia FluentTheme + Mulip design tokens | Teknik karar |
| Metadata | `z440.atl.core` / ATL.NET 7.22.0 adayı | NuGet paket kimliği; sürüm/format uyumu restore ve fixture testleriyle sabitlenir |
| Müzik oynatma | SoundFlow 1.4.2 (MIT, miniaudio) | Aşama 7'de seçildi; bkz. 10.3 |
| Video | FFmpeg (ayrı süreç) + SoundFlow | Aşama 9'da LibVLCSharp yerine seçildi; bkz. §10.3 |
| Conversion | FFmpeg | Tam derleme/codec seçimi lisans kontrolüne tabi |
| Crypto | .NET AesGcm + NSec.Cryptography 26.4.0 | API ve sürüm testleri zorunlu |
| Tests | xUnit, Avalonia.Headless, BenchmarkDotNet | Teknik tercih |
| CI | GitHub Actions | Test/derleme; otomatik Git yazma işlemi yok |

Sürümler 15.12.2026 başlangıç referansıdır; geliştirme anında güvenlik yamaları, hedef framework uyumu ve lisans yeniden kontrol edilir. Tüm doğrudan/aktarılan bağımlılıklar lock/central package management ile izlenir.

## 3. Çözüm yapısı

```text
src/
  Mulip.Desktop/          # Avalonia shell, Views, ViewModels, resources
  Mulip.Core/             # Entities, value objects, rules, contracts
  Mulip.Application/      # Use cases, orchestration, DTOs, validators
  Mulip.Infrastructure/   # JSON, encrypted storage, media, backup, search, logs
  Mulip.Platform/         # Windows/Linux/macOS services

tests/
  Mulip.UnitTests/
  Mulip.IntegrationTests/
  Mulip.SecurityTests/
  Mulip.PerformanceTests/
  Mulip.UI.Tests/
docs/
README.md
LICENSE
Mulip.sln
```

Başlangıçta yalnız gerekli projeler oluşturulur; gelecekteki her modül için boş sınıf/proje şişkinliği yapılmaz. İlk akademik teslimde aynı bağımlılık kuralları korunarak yalnız kullanılan modüller uygulanabilir.

## 4. Bağımlılık yönü

```text
Desktop  --->  Application  --->  Core
    |                 ^
    |                 |
    +---- composition root binds implementations
                      |
Infrastructure -------+  (implements Application/Core interfaces)
Platform --------------+  (implements OS/platform interfaces)
```

- Core dış katmana bağımlı değildir.
- Application Core'a bağımlıdır; Infrastructure veya Desktop'a bağımlı olamaz.
- Infrastructure ve Platform, Application/Core sözleşmelerinin somut uygulamasıdır.
- Desktop, Application use case'lerini çağırır; başlangıç noktasında Dependency Injection ile somut implementasyonlar bağlanır.
- UI'da doğrudan JSON, dosya sistemi, şifreleme veya medya kütüphanesi çağrısı yapılmaz.
- Döngüsel proje referansı yasaktır.

## 5. Modüller ve ana servisler

### 5.1 Uygulama kullanım senaryoları

- Account: hesap oluştur/aç/değiştir/kilitle.
- Library: şarkı, sanatçı, albüm, playlist CRUD.
- Import: tarama, önizleme, metadata, onay, dönüşüm, kurtarma.
- Playback: kuyruk, aktif kaynak, playback state.
- Lyrics: sürüm, LRC, zaman damgası, senkronizasyon.
- Video/Canvas: ilişki, oynatma oturumu, seçim.
- Search: index sorgusu, fallback, rebuild.
- History/Statistics: event kaydı ve türetilmiş metrikler.
- Backup/Merge: export, validate, staging, merge, rollback.
- Trash/Undo: soft delete, restore, undo stack.
- Integrity: tarama, raporlama, güvenli onarım.

### 5.2 Infrastructure servisleri

- IAccountStore, IJsonRepository, IEncryptedFileStore.
- IKeyEnvelopeStore, IManifestStore, IAtomicFileWriter.
- IAudioMetadataReader/Writer.
- IAudioConverter, IVideoConverter, IArtworkProcessor, IAudioAnalyzer.
- IPlaybackEngine, IVideoPlaybackEngine, IEncryptedMediaStream.
- ISearchIndex, IBackupContainer, IMergeJournal.
- IIntegrityScanner, IRecoveryService, ILocalLogStore.

### 5.3 Platform servisleri

- ISecureKeyStore (Windows DPAPI/Credential Manager, macOS Keychain, Linux Secret Service/libsecret). Cihaz imzalama/kimlik kanıtlama için Ed25519, anahtar anlaşması gerekiyorsa X25519 değerlendirilir; özel anahtar yalnızca işletim sistemi güvenli deposunda tutulur.
- ISystemTray, IAudioDeviceService, IMediaKeyService.
- IPlatformFileSystem, IWindowPlacementService, IStartupIdentityService.
- IAccountLocationService: hesap klasörünü yeni konuma kopyalar, header/hesap UUID'si/manifest bütünlüğünü doğrular, registry yolunu günceller ve ancak bundan sonra yeni konumu etkinleştirir. Doğrulama tamamlanmadan eski klasör silinmez.

Linux'ta güvenli anahtar deposu yoksa özel anahtar düz metin olarak saklanmaz; güvenilir cihaz kalıcılığı devre dışı bırakılır veya güvenli alternatif olmadan özellik kullanılmaz.

## 6. MVVM ve UI iskeleti

Ana Shell sol nav + orta content + bottom player + opsiyonel right panel bileşenlerini kalıcı tutar. Sayfa değişimi merkezi PlaybackService durumunu sıfırlamaz. CommunityToolkit.Mvvm; observable property/command için kullanılır. Compiled bindings, async komutlar, UI virtualization, merkezi NavigationService, NotificationService, ThemeService, LocalizationService ve ArtworkCache uygulanır.

ViewModel, use case çağrısı yapar; doğrudan JSON/crypto/media implementasyonuna erişmez. UI thread bloklanmaz. Büyük koleksiyonlarda sanal listeleme, görsel boyutlarına göre cache ve kontrollü paralellik kullanılır.

## 7. Veri modeli mimarisi

### 7.1 İlk sınıf kayıtlar

- Account, Song, Artist, Album, Playlist, Genre, MediaAsset, Video, CanvasAsset, LyricsVersion, ListeningEvent, SettingsEntry, TrashItem, Tombstone, OperationRecord.
- Her kayıt UUID taşır; isim benzersiz anahtar değildir.
- Tanınmayan kaynak tag alanları `AdditionalMetadata` benzeri anahtar/değer bag içinde özgün anahtar/değerle korunur; UI'da gösterilmemesi veri kaybına yol açmaz.
- Düzenlenebilir kaynak kayıtlarında UTC ISO-8601 `LastModifiedAt` bulunur.
- Dosya yolları göreli; medya dosya adı UUID temellidir.

### 7.2 İlişki kayıtları

İlişkiler ayrı UUID kayıtlarıdır; bir büyük kaydın içindeki dizi olarak merge edilmez:

- SongArtistRelation: song, artist, role(primary/guest), order. Unknown Artist sistem profili korumalıdır ve kullanıcı tarafından silinemez.
- AlbumTrack: album, song, discNumber, trackNumber, customOrder.
- PlaylistTrack: playlist, song, customOrder, addedAt.
- FavoriteRelation: targetType, targetUUID, addedAt, customOrder.
- SongVideoRelation: song, video, note, timestamp markers.
- SongCanvasRelation: song, canvasAsset, active flag/order.
- ArtistGenre/AlbumGenre/SongGenre relation or equivalent normalized records.

Her ilişki kendi UUID, LastModifiedAt ve soft-delete/tombstone davranışını taşır. Aynı şarkı aynı playlist içinde bir kez; v1'de şarkı en fazla bir albüme bağlıdır.

### 7.3 Türetilen veri

Album artists, album genres, album release date, artist first-release date, stats ve home sections kaynak kayıtlardan hesaplanır. Türetilen değerler bağımsız kullanıcı düzenlemesi gibi merge edilmez; migration/merge sonrası yeniden hesaplanır.

### 7.4 Kayıt güncelleme

Whole-record LastModifiedAt LWW yalnız aynı kaynak kayıt için kullanılır. İlişkiler bağımsızdır. Dinleme geçmişi append/event modelidir ve event UUID ile dedupe edilir. Ayarlar ayrı key/value veya ayrı setting record olarak merge edilir.

## 8. JSON, dosya saklama ve indeks

JSON kaynak veri formatıdır; dosya bazında ayrılır. Akademik çekirdekte başlangıçta şifrelenmemiş yerel JSON repository kullanılabilir; gerçek hesap mimarisinde aynı repository sözleşmesi encrypted store arkasında çalışır. Bu iki mod aynı domain/application modelini kullanır; geçici akademik veri katmanı daha sonra çöpe atılmamalıdır.

JSON yazımı: serialize -> temp write -> flush/verify -> atomic replace. Önceki geçerli kayıt, yeni kayıt doğrulanmadan kaybedilmez. **[TEKNİK KARAR — 16.12.2026]** Akademik çekirdekte şarkı, sanatçı, ilişki, Çöp Kutusu ve tombstone kayıtları tek `library.json` dosyasının ayrı bölümleridir; böylece birden çok kaydı değiştiren işlem journal olmadan tek dosya değişimiyle bölünmeden yazılır. Gerçek hesaplarda aynı `ILibraryRepository` sözleşmesinin arkasında her kayıt türü ayrı şifreli dosyadadır. Birden fazla dosyayı etkileyen işlemler işlem günlüğü/journal ile recover edilir.

Search index şifreli türetilmiş veridir; source of truth değildir. Index update başarısızsa JSON kaydı geçerlidir; index stale işaretlenir ve JSON fallback veya rebuild kullanılır. Arama 250–300 ms debounce; eski istek iptal edilir.

**[TEKNİK KARAR — 17.12.2026, Aşama 10]**
- Dinleme geçmişi, hedefler, Smart Mix ayarı ve söz dizini kütüphaneden ayrı belgelerdir ve `IDocumentStore` sözleşmesiyle okunur: demo'da düz JSON, hesapta şifreli. Kütüphane şeması 4'te kalır.
- Geçmiş UTC aya göre dosyalara bölünür (`History/YYYY/MM`). Bozuk ay kenara ayrılır, diğer aylar açılır; o an okunamayan ayın üzerine yazılmaz.
- Süren dinleme oynatma durumuyla birlikte 30 saniyede bir saklanır. Çökmeden sonra aynı UUID ile geçmişe yazılır; iki kez eklenmez.
- Adlar bellekte arandığı için dizin yalnız söz metinlerini tutar. Bozuk veya eksik dizin söz dosyalarından yeniden kurulur; bu sırada ad araması çalışır.
- Grafikler `ChartView`, tür halkası `GenreGraphView` ile çizilir; PDF ve PNG raporu SkiaSharp ile üretilir. Yeni paket eklenmedi.
- Sayfa yenilenirken değişmeyen listeler aynı kalır (`ListChanges.Keep`); kaydırma, seçim ve o andaki tıklama kaybolmaz.

## 9. İçe aktarma hattı

1. Kaynak dosya seçimi/tarama.
2. Metadata ve embedded artwork okuma.
3. Import preview ve bulk editing.
4. Kullanıcı onayı.
5. Conversion pipeline (en fazla 2 job).
6. Ses (MP3/AAC olduğu gibi, diğerleri FLAC), MP4 ve JPG işleme ve şifreli yazma.
7. JSON record + relation yazımı.
8. Manifest/index güncelleme.
9. Per-file result ve session recovery.

Başarılı media ve record birlikte commit edilmiş sayılır. Media oluştu ama JSON/manifest commit başarısızsa orphan recovery kaydı oluşturulur; yarım kayıt kütüphanede tamamlanmış gibi gösterilmez. İçe aktarma durdurma seçenekleri Belge 01'deki üç durumla aynıdır.

**[TEKNİK KARAR — 16.12.2026, Aşama 6]**
- Kütüphane biçimi sürüm 2'dir. Sürüm 1 dosya açılırken değişmez; ilk kayıttan önce kopyası ayrılır (`library.v1.json`, hesaplarda `Recovery/version1`).
- Doğru durum kütüphanedir: oturum dosyası geride kalsa bile açılışta kütüphaneyle karşılaştırılır, kayda girmemiş kopyalar silinir.
- OGG ve WMA gibi kayıplı kaynak 16 bit FLAC olur. Kayıpsız kaynağın çözülmüş sesi kaynakla karşılaştırılır. FLAC en çok 24 bit sakladığı için 32 bit kaynak 24 bite iner ve kayıtta "bit bit aynı değil" diye işaretlenir.
- **MP3 ve AAC'nin olduğu gibi saklanması (23.12.2026):**
  - Dosya uzantısı `ArchiveFormat` ile kayıttaki codec'ten bulunur. Yalnız AAC'nin LC türü saklanır.
  - Kopya, çözülmüş sesinin özeti ve uzunluğu kaynağınkiyle aynıysa ve oynatıcı onu açabiliyorsa kabul edilir; yoksa FLAC'a dönüştürülür. Uzunluk başlığı olmayan MP3 ve zamanı milisaniyeye yuvarlanmış MKV için ikinci birer yol denenir.
  - AAC, yaklaşık 1 saniyelik parçalardan oluşan MP4'tür. Mulip dosyayı kendisi okur ve FFmpeg'e boru ile verir; bu yüzden çalan şarkı silinebilir ve ileride şifreli dosya diske çözülmeden çalınabilir.
  - `library.json` sürüm 5, `.mylibrary-open` sürüm 2'dir. Alanlar aynıdır; sürüm, bu dosyaları tanımayan eski Mulip'in müziği kayıp sanmasını önlemek için arttı. Eski kütüphane ve yedekler açılır.
- Şifreli hesapta müzik `EncryptedMediaStore` arkasındadır; şifresiz müzik yazan bir kod yolu yoktur (bkz. §10.4).
- FFmpeg yalnız yerel dosya ve beklenen kapsayıcıları açar; PATH'teki başka bir FFmpeg kullanılmaz. Lisans ayrıntıları: `docs/licenses/THIRD_PARTY.md`.

**[TEKNİK KARAR — 16.12.2026, Aşama 8]**
- Kütüphane biçimi sürüm 3'tür: çalma listesi, favori, sanatçı profili ve galerisi, özel sıra, bütün türler için Çöp Kutusu. Sürüm 1 ve 2 dosya açılırken değişmez; ilk kayıttan önce kopyası ayrılır (`library.v2.json`, hesaplarda `Recovery/version2`).
- Türetilen bilgiler (`LibraryIndex`) bellekte hesaplanır, dosyaya yazılmaz.
- Her kayıttan önce eski ve yeni kütüphane karşılaştırılır; artık hiçbir yerde bulunmayan kayıt ve bağlar için tombstone bırakılır (`LibraryDiff`). Aşama 11'deki birleştirme buna dayanır.
- Geri alma, işlemin kayıt düzeyindeki farkını tersine uygular; arada içe aktarılan şarkılar gibi ilgisiz değişiklikler korunur. Son 20 işlem yalnız bellektedir. Dinleme geçmişi ve Smart Mix işlemleri aynı yığına kendi geri alma ve yineleme eylemleriyle girer (`AddOutsideStepAsync`). Kalıcı silme yığını boşaltır.
- Görseller `IArtworkStore`, müzik `IMediaStore` arkasındadır. Ekranlar görseli dosya yolundan değil akıştan okur.
- Ülke adları uygulamayla gelir (Unicode CLDR); .NET adları seçilen dilde vermiyor.

**[TEKNİK KARAR — 17.12.2026, Aşama 9]**
- Kütüphane biçimi sürüm 4'tür: söz sürümü, video, şarkı-video bağı (not bağdadır), Canvas. Sürüm 1–3 dosya açılırken değişmez; ilk kayıttan önce kopyası ayrılır (`library.v3.json`, hesaplarda `Recovery/version3`).
- Söz metni `Lyrics/{UUID}.json` dosyasındadır, `library.json` yalnız bilgisini tutar. Her kayıt yeni dosya yazar; eskisi geri alma bitene kadar durur.
- Görsel, söz, video ve Canvas dosyaları, geri alınabilecek bir işlem onları kullandıkça silinmez (`ManagedFile`).

## 10. Medya mimarisi

### 10.1 ATL.NET

Paket kimliği `z440.atl.core`. Kaynak metadata okuma, embedded artwork/lyrics çıkarma ve dışa aktarılan dosyaya desteklenen metadata alanlarını yazma için aday. MP3, FLAC, WMA, MP4/M4A, OGG ve WAV fixture setiyle okunma/yazılma doğrulanır. Kaynakta bulunan ve standart modele eşlenmeyen tag alanları anahtar/değer olarak korunur.

### 10.2 FFmpeg

Ses/video dönüştürme, analiz ve görsel/video yardımcı işlemleri FFmpeg üzerinden yürütülür. FFmpeg'in temel LGPL lisansı ile isteğe bağlı GPL bileşenleri birbirinden farklıdır. `--enable-gpl`, `--enable-nonfree`, libx264 veya başka codec'ler doğrulama yapılmadan varsayılan olarak kabul edilmez. Tam derleme yapılandırması, lisans listesi, karşılık gelen kaynak kodu, bildirimler ve dağıtım yükümlülükleri yayın öncesi kontrol edilir. H.264/AAC ürün gereksinimi yalnızca lisansı ve dağıtımı uygun derleme/codec ile gerçekleştirilir; aksi durumda gereksinim sessizce kaldırılmaz, yayın engeli olarak raporlanır.

### 10.3 Müzik ve video motoru

**[TEKNİK KARAR] (Aşama 7, kullanıcı onaylı):** Müziği VLC değil SoundFlow çalar. VLC'nin Windows çıkışında aynı uygulamadaki iki oynatıcı tek ses düzeyini paylaştığı için crossfade'de iki şarkı ayrı ayrı kısılamıyordu. SoundFlow'dan yalnız FLAC ve MP3 çözme ile ses aygıtına verme alınır; ikisi de `Mulip.Infrastructure/Audio/SoundFlowAudio.cs` içindedir. Karıştırma, crossfade, EQ, ses dengeleme ve örnekleme hızı dönüşümü Mulip'in kendi kodudur (48 kHz, stereo, 32 bit float). MP3'te ileri sarma da Mulip'indir (`Mp3Decoder`): kitaplığın sarması değişken bit hızlı dosyada 0,2 saniye sapıyordu. AAC'yi kitaplık çözmez, FFmpeg çözer (`AacDecoder`). SoundFlow'un geliştiricisi Şubat 2027'ye kadar ara verdiğini duyurdu; sorun çıkarsa yalnız o dosya değişir, Windows için yedek NAudio'dur (MIT).

Windows medya kutusu için `Mulip.Platform` ve `Mulip.Desktop`, Windows'ta `net10.0-windows10.0.19041.0` hedefiyle derlenir; diğer sistemlerde `net10.0` kalır.

**[TEKNİK KARAR] (Aşama 9, kullanıcı onaylı):** Videoyu LibVLC değil, dönüştürmede de kullanılan FFmpeg çözer. Nedenleri: yeni yerel kitaplık gerekmez; kare Avalonia'nın kendi görseli olduğu için denetimler üstünde durabilir ve Canvas bulanıklaştırılabilir; videonun ses düzeyi müzikten bağımsızdır.

- Görüntü ve ses iki ayrı FFmpeg sürecinde çözülür. Görüntü 16 MB tamponlu adlandırılmış borudan gelir; küçük tamponlu borular 1080p'yi saniyede 10 kareye düşürüyordu. Duraklatılınca okuma durur, süreçler işlemci harcamaz.
- Saat, ses kartına verilen örnek sayısıdır; geç kalan kare atlanır. Görüntü en çok 2560×1440 ve 60 kare/sn gösterilir, dosya tam çözünürlükte kalır.
- Kareler Avalonia'nın çizim iş parçacığında alınır. `RequestAnimationFrame` 144 Hz ekranda düzensizdi ve videoyu yaklaşık 42 kareye düşürüyordu.
- Ölçüm (Ryzen AI, 144 Hz): 1080p60 ekranda 60 kare/sn, ilk kare yaklaşık 0,2 sn, atlama 0,3–0,4 sn; 10 dakikada birikmeli ses kayması yok.
- Şifreli video diske çözülmeden oynatılır; bkz. §10.4.

### 10.4 Şifreli medya akışı

**[TEKNİK KARAR] (Aşama 7, kullanıcı onaylı):** Müzik için Google Tink'in yayımlanmış `AES256_GCM_HKDF_1MB` biçimi uygulandı; yayın koşulları Belge 03 §5'tedir. Ayrıntı: `docs/security/Sifreli_Muzik_Bicimi.md`. Aşağıdaki özel biçim adayı bu kararla bırakıldı.

**[TEKNİK KARAR — 28.12.2026, kullanıcı onaylı] Şifreli hesapta müzik ve video.**
- **Sözleşme:** `IMediaStore` ve `IVideoStore` dosya yolu vermez. `MediaInput` ya bir dosya yolu ya da bellekte çözülen bir akıştır; `IMediaWork` dönüştürme sürerken yazılan geçici içeriktir. Demo ve şifresiz hesap aynı sözleşmeyi düz dosyalarla uygular.
- **FFmpeg:** şifreli içerik FFmpeg'e boru ile verilir (`PipeFeeder`) ve çıktısı borudan alınır; hiçbir yol FFmpeg için şifresiz dosya yazmaz.
- **Geçici içerik:** `Operations/work/{ad}.enc`, anahtarı yalnız bellekte duran aynı Tink biçimiyle yazılır. FLAC'ın başlığındaki süre ve MP4'ün düzeltmeleri okunurken uygulanır.
- **MP3:** sesin sonundaki dolgu, FFmpeg borudan okurken kendiliğinden atılmadığı için LAME başlığından hesaplanıp kesilir (`Mp3Audio.TailFilter`).
- **Video:** parçalı MP4'tür (`frag_keyframe`). İleri sarınca Mulip doğru parçayı bulur ve FFmpeg'i oradan başlatır (`FragmentedVideo`). Kaynakta tek bir çok uzun anahtar kare aralığı varsa parça da o kadar büyük olur ve sarma yavaşlar.
- **Kilitleme:** açık akışlar `MediaGate` içinde izlenir. Hesap kilitlenince önce akışlar kapanır, süren iş biter, Master Key en son silinir.
- **Ortak yol:** `AccountFileStores` görsel, söz, müzik, video ve Canvas'ı tek yerden verir; yedekleme, birleştirme, taşıma, yenileme ve kontrol onu kullanır.
- **İçe aktarma oturumu** şifreli hesapta kasadaki bir belgedir; kaynak dosya yolları düz JSON'a yazılmaz.

Eski aday: dosya başına DEK; rastgele erişimli bağımsız AEAD blokları. XChaCha20-Poly1305 her blok için ayrı 24 bayt nonce ile kullanılabilir; AAD file UUID, format version, chunk index ve chunk length'e bağlanır. Dosyanın toplam boyutu/blok sayısı authenticated footer veya authenticated manifest ile bağlanır; eksik/yeniden sıralı blok saptanır. Bu özel format prototip ve güvenlik incelemesi olmadan üretim formatı sayılmaz. Sıralı SecretStream backup pipeline için adaydır; random-seek media container yerine geçmez.

## 11. Oynatma durumu modeli

Tek bir PlaybackService; state Stopped/Loading/Buffering/Playing/Paused/Error. Kuyruk context + selected track + position saklar. Sayfa değişimi state'i değiştirmez. OS sleep/hibernate'da audio stop; wake'de autoplay yok. Independent video kendi audio session'ına sahiptir ve music playback state'i ile birlikte koordine edilir: müzik daha önce Playing ise video kapanınca resume; önceden Paused/Stopped ise resume yok. Canvas sessiz, müzik paused olsa da devam eden ayrı session'dır; fullscreen'den çıkınca stop, geri gelince önceki frame/session konumu devam eder.

## 12. Şarkı sözleri, video, Canvas ve görseller

LyricsVersion her biri bağımsız language/version/text/sync data tutar. Tek satır timestamp değişikliği diğer satırlara dokunmaz. VideoAsset birden çok SongVideoRelation ile paylaşılabilir; not/time marker ilişki düzeyindedir. CanvasAsset en fazla üç ilişki/song, 3–10s silent loop. Görseller 1:1 kapaklarda ve merkezi cache'te; kaynağın rengi korunur.

## 13. Arama ve yerelleştirme

Türkçe karakter folding (I/İ/ı/i ve diakritik normalize etme) kültüre duyarlı/culture-invariant testlerle ele alınır; `sarki` → `şarkı`. UI dili ve arama normalizasyonu ayrıdır. RESX veya merkezi kaynak tabanlı LocalizationService; runtime language switch. Tarih/saat/sayı kullanıcı culture/OS formatına göre; arayüz dili sistemden farklıysa gün ve ay adları arayüz dilindedir (`LocalizationService.Culture`). İngilizce karşılığı olmayan özel genre İngilizce UI'da Türkçe gösterilir.

## 14. Yedekleme ve geri yükleme modülü

`.mylibrary` versioned container; stream processing, JSON sıkıştırma, compressed media re-compression yok. Backup password envelope, encrypted account content, manifest/integrity. Restore staging, validate, snapshot, merge, atomic activate. Backup sırasında account lock/playback stop. Security/device private keys normal backup merge'e dahil edilmez. Restore-as-new generates new account security identity.

**[TEKNİK KARAR — 17.12.2026, Aşama 11]**
- `.mylibrary`, sıkıştırmasız ZIP64'tür ve hesabın şifreli dosyalarını olduğu gibi taşır. Biçim ve tehditler: `docs/security/Yedek_Bicimi.md`.
- Birleştirme kuralları `Mulip.Application/Backup` içindeki saf koddur; dosya okumaz. Uygulaması `Mulip.Infrastructure/Backup` içindedir ve tek kasa kaydıyla etkinleşir.
- Her ayarın değişme zamanı ayar belgesindedir (`AppPreferences.ChangedAt`). Silinen hedefler ve Smart Mix bağları kendi belgelerinde iz bırakır. Kütüphane şeması 4'te kalır. Aşama 11'den önce değişen ayarın zamanı bilinmez; iki kopyada farklıysa buradaki kalır ve bildirilir.
- Yedekleme ve birleştirme sırasında kütüphane kapsamı kapatılır (`WorkspaceHost.RunLockedAsync`); hesaba yalnız o iş yazar.
- Dışa aktarma FFmpeg ve ATL ile yapılır, yeni paket eklenmedi. En çok iki dönüştürme aynı anda sürer.

**[TEKNİK KARAR — 17.12.2026, Aşama 12]**
- Taşıma ve anahtar yenileme aynı yolu kullanır (`AccountService.ReplaceAsync`): kopyayı taslak klasörde hazırla ve doğrula → aç → `registry.json` dosyasını tek yazmada çevir → eski klasörü sil.
- Silinecek klasörler `registry.json` içindeki `foldersToRemove` listesindedir. Yarıda kalan iş açılışta bu listeden tamamlanır. Taşınan hesabın yeni klasörü görülmeden eskisi silinmez.
- `AccountFiles`, Mulip'in hesap klasörüne yazdığı bütün adları tanır. Yeni bir dosya türü eklenirse oraya da eklenmelidir; yoksa taşımada geride kalır. Bunu denetleyen test vardır.

**[TEKNİK KARAR — 18.12.2026, Aşama 13] Şifresiz hesap.**
- Şifreli hesabın kasası, başlığı, yedeği ve birleştirmesi değişmedi. Şifresiz hesap `Mulip.Infrastructure/PlainAccounts` içindedir ve Demo'nun dosya düzenini (`PlainFolderLayout`: tek `library.json`, `Music/`, `Videos/`, `Canvas/`, `Artwork/`, `Lyrics/`) kendi klasöründe kullanır; Demo da aynı düzeni `Demo` klasöründe kullanır.
- Ortak hesap sözleşmesi `IAccount`'tur. Şifreli hesap `IAccountSession`, şifresiz hesap `IPlainAccount` olarak ondan türer. Taşıma, silme ve kayıt defteri iki türde aynı `AccountService` yolundan geçer; `AccountEntry.IsEncrypted` yoksa `true` sayılır.
- Hesabın türü klasöründen anlaşılır: `header` varsa şifreli, `account.json` varsa şifresizdir.
- Şifresiz yedek `.mylibrary-open`, `Mulip.Infrastructure/PlainAccounts/Backup` içindedir. Birleştirme kuralları yine `AccountMerge` saf kodudur; uygulaması hazırlık klasörü, anlık görüntü ve günlükle yapılır (Belge 03 §13).

## 15. Günlükleme, bildirimler ve geçmiş

Local technical logs, no secrets/content. Notification history 7d. Operation history max 20 / 30d. Undo stack last 20 eligible actions. ListeningEvent source of truth for listening stats; historical snapshot preserved when song deleted. These are separate repositories and lifecycle policies.

**[TEKNİK KARAR — 17.12.2026, Aşama 12]**
- Bildirim geçmişi `NotificationLog` (`notifications` belgesi), hata günlüğü `ErrorLog` (`Logs/errors-{sürüm}.json`) içindedir. Yakalanan hatalar `Errors.Report` ile günlüğe iletilir.
- Görünüm değişkenlerinin varsayılanı `Styles/Tokens.axaml` dosyasındadır; `ThemeService` yalnız farklı olanları ayrı bir kaynak sözlüğüne yazar. Ekranlar sabit yazı boyutu kullanmaz.
- Pencerenin yeri (`window` belgesi) her hesapta ayrıdır. Ayrıca `MulipData/window.json` içinde yalnız ölçü taşıyan bir kopyası bulunur; pencere hesap açılmadan doğru yerde belirsin diye.
- Kılavuz metni uygulamaya gömülü `Resources/Guide.tr.md` ve `Guide.en.md` dosyalarıdır.
- Uygulamanın sürümü yalnız `Directory.Build.props` içindedir.

**[TEKNİK KARAR — 17.12.2026, Aşama 12, Bölüm 3]** `Mulip.Platform`:

| Servis | Windows | Linux | macOS (25.12.2026'da kısmen denendi) |
|---|---|---|---|
| Güvenli depo | DPAPI | Secret Service (D-Bus) | Anahtar Zinciri |
| Açılış kimliği | Açılış sayacı ve oturum kimliği | `boot_id` ve `XDG_SESSION_ID` | `kern.bootsessionuuid` ve güvenlik oturumu |
| Medya tuşları | SMTC | MPRIS (D-Bus) | MediaPlayer çatısı |
| Uyku bildirimi | `powrprof` | systemd-logind | IOKit |
| Tek pencere | Adlandırılmış olay | Kilit dosyası ve adlandırılmış kanal | Linux ile aynı |

macOS'ta medya tuşları, medya kutusu ve uyku davranışı gerçek Mac'lerde denendi (28.12.2026); tablodaki diğer macOS satırları ayrıca denenmedi.

- D-Bus için `Tmds.DBus.Protocol` kullanılır; Avalonia.Desktop zaten getirdiği için yeni bağımlılık değildir.
- Kısayollar Avalonia'nın sistem ayarından gelir: macOS'ta Ctrl yerine Cmd. Metinleri `ShortcutText` uyarlar.
- Linux'ta H.264 kodlayıcısı (`VideoEncoder`) birkaç kare gerçekten kodlanarak seçilir: önce NVENC, sonra VA-API.
- `MULIP_DATA_DIRECTORY` veri klasörünü değiştirir; paket denemesi içindir.

## 16. Test araçları

- xUnit: Core/Application unit tests.
- Avalonia.Headless: supported UI logic tests; real GPU/media/device behavior için platform testleri ayrıca gerekir.
- BenchmarkDotNet: pure code hot paths; end-to-end timings app telemetry/stopwatch harness with controlled test data.
- GitHub Actions: build/test/analyzers and dependency audit; no Git write/commit/push by Claude Code.

## 17. Dağıtım

- `dotnet run` development.
- Windows Portable ZIP/EXE and Installer.
- macOS DMG.
- Linux AppImage and DEB.
- .NET çalışma zamanı kendi içinde bulunan yayın paketi kullanılır; yerel FFmpeg ve sistem kütüphaneleri platforma özgü bağımlılıklardır, ayrıca paketlenmeli veya belgelenmelidir.
- User account data is outside executable folder; running executable from external drive does not automatically move account data.
- App manual GitHub releases; no auto-update.
- **[TEKNİK KARAR — 17.12.2026, Aşama 12]** Paketleri `tools/package` betikleri yapar: Windows ZIP ve Inno Setup, Linux DEB ve AppImage, macOS DMG. İndirilen araçlar sürüm ve SHA-256 ile sabittir. `.github/workflows` içindeki iş akışları derler, test eder ve elle istenince paket yapar; depoya yazmaz, sürüm yayımlamaz.
- **[TEKNİK KARAR — 23.12.2026]** Windows kurulum ekranı Inno Setup'ın kendi görünüm ayarlarıyla Mulip'e uydurulur (koyu zemin, yeşil ışık, logo). Görselleri `tools/package/windows/Generate.cs` logodan üretir; logo değişirse yeniden çalıştırılır. Düğme renkleri Windows'un koyu görünümünden gelir.
- macOS signing/notarization and Linux system dependency requirements are release gates.

## 18. Teknik doğrulama listesi

- Actual package/framework compatibility; lock resolved versions.
- Argon2id API parameters and security tuning.
- Random-access encrypted media file format, seek, integrity and crash recovery.
- Video yüzeyi ve FFmpeg kare aktarımı: Windows'ta ölçüldü; Linux'ta testler geçti, macOS bekliyor.
- FFmpeg build/coding license compliance.
- ATL tag compatibility and malformed metadata resilience.
- OS secure storage availability and failure handling.
- Atomic file replacement and removable media behavior per filesystem.
- 10k library startup, search, filter, and playback targets.
