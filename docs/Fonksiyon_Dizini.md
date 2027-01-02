# Fonksiyon Dizini

Türkçe açıklaması olan önemli fonksiyonların listesi. Bu dosyayı VS Code'da önizlemeyle açın (**Ctrl+Shift+V**) ve bir fonksiyon adına tıklayın: kod dosyası o fonksiyonun satırında açılır.

> Bu dosya `tools/fonksiyon-dizini.ps1` ile otomatik oluşturulur; elle düzenlemeyin. Kod değişip bağlantılar birkaç satır kayarsa betiği yeniden çalıştırın:
> `powershell -ExecutionPolicy Bypass -File tools/fonksiyon-dizini.ps1`

Toplam **865** fonksiyon.

## İçindekiler

- [Mulip.Desktop](#mulipdesktop) — Arayüz (ekranlar ve düğmelerin arkasındaki işler) (315)
- [Mulip.Application](#mulipapplication) — Uygulama mantığı (kütüphane, oynatma, hesaplar, içe aktarma) (325)
- [Mulip.Core](#mulipcore) — Çekirdek (temel kurallar ve veri yapıları) (31)
- [Mulip.Infrastructure](#mulipinfrastructure) — Altyapı (dosyalar, şifreleme, ses ve video) (184)
- [Mulip.Platform](#mulipplatform) — İşletim sistemi (Windows, Linux ve macOS bağlantıları) (10)

## Mulip.Desktop

_Arayüz (ekranlar ve düğmelerin arkasındaki işler)_

### [App.axaml.cs](../src/Mulip.Desktop/App.axaml.cs)

- [**CreateMainWindow**](../src/Mulip.Desktop/App.axaml.cs#L32) — Dil ve temayı bağlar, pencereyi oluşturur ve başlangıç ekranını yükler.

### [Program.cs](../src/Mulip.Desktop/Program.cs)

- [**BuildAvaloniaApp**](../src/Mulip.Desktop/Program.cs#L59) — Visual Studio'nun XAML ön izleyicisi bu metodu adıyla arar.

### [Services/AccentPalette.cs](../src/Mulip.Desktop/Services/AccentPalette.cs)

- [**Away**](../src/Mulip.Desktop/Services/AccentPalette.cs#L37) — Koyu temada beyaza, açık temada siyaha doğru, istenen kontrasta ulaşana kadar.

### [Services/AccountFlow.cs](../src/Mulip.Desktop/Services/AccountFlow.cs)

- [**RunAsync**](../src/Mulip.Desktop/Services/AccountFlow.cs#L139) — Vazgeçilen iş hesabı değiştirmez; işlem geçmişine yazılmaz.
- [**WithDetails**](../src/Mulip.Desktop/Services/AccountFlow.cs#L183) — Yerinde bırakılan veya henüz silinemeyen dosyaları mesaja ekler.

### [Services/AppIcon.cs](../src/Mulip.Desktop/Services/AppIcon.cs)

- [**static**](../src/Mulip.Desktop/Services/AppIcon.cs#L25) — Son çizilen simge; aynı renk yeniden istenince baştan çizilmez.
- [**Create**](../src/Mulip.Desktop/Services/AppIcon.cs#L28) — Varsayılan renkte hazır dosya kullanılır; öteki renkler çizilir.
- [**Draw**](../src/Mulip.Desktop/Services/AppIcon.cs#L44) — Her boyu ayrı çizilmiş .ico; işletim sistemi küçük boyu büyüğünden küçültmez.

### [Services/BackupFlow.cs](../src/Mulip.Desktop/Services/BackupFlow.cs)

- [**RestoreAsync**](../src/Mulip.Desktop/Services/BackupFlow.cs#L64) — Açık hesapta: birleştir veya ayrı hesap kur.
- [**MergeAsync**](../src/Mulip.Desktop/Services/BackupFlow.cs#L91) — Yedeği hesapla birleştirir ve kapatır.
- [**LogAsync**](../src/Mulip.Desktop/Services/BackupFlow.cs#L106) — Vazgeçilen iş hesabı değiştirmez; işlem sayılmaz.

### [Services/BackupService.cs](../src/Mulip.Desktop/Services/BackupService.cs)

- [**ExtensionOf**](../src/Mulip.Desktop/Services/BackupService.cs#L19) — Yedeğin uzantısı; nokta olmadan.

### [Services/CountryNames.cs](../src/Mulip.Desktop/Services/CountryNames.cs)

- [**All**](../src/Mulip.Desktop/Services/CountryNames.cs#L17) — Seçili dilde ada göre sıralı.

### [Services/DialogService.cs](../src/Mulip.Desktop/Services/DialogService.cs)

- [**CloseCurrent**](../src/Mulip.Desktop/Services/DialogService.cs#L16) — Çalışma alanı kapanırken açık kutuyu vazgeçilmiş sayar.
- [**ShowAsync**](../src/Mulip.Desktop/Services/DialogService.cs#L19) — Kutuyu açar ve kapanmasını bekler. Onaylandıysa `true` döner.

### [Services/HelpGuide.cs](../src/Mulip.Desktop/Services/HelpGuide.cs)

- [**ReadNotes**](../src/Mulip.Desktop/Services/HelpGuide.cs#L33) — Uygulamada gösterilen kısa sürüm notları (`Resources/Notes.*.md`): her bölüm bir sürümdür, en yenisi en üsttedir. Yalnız son iki sürüm yazılır; ayrıntılısı kök dizindeki `Güncelleme Notları.md` dosyasındadır.

### [Services/LibraryRunner.cs](../src/Mulip.Desktop/Services/LibraryRunner.cs)

- [**SaveAsync**](../src/Mulip.Desktop/Services/LibraryRunner.cs#L24) — Dosya dışarıda değiştiyse güncel hâli yüklenir; işlem tekrarlanmaz, kullanıcıya bildirilir.

### [Services/LocalizationService.cs](../src/Mulip.Desktop/Services/LocalizationService.cs)

- [**NameOf**](../src/Mulip.Desktop/Services/LocalizationService.cs#L43) — Sanatçının ekranda görünecek adı; korumalı profil seçili dilde yazılır.
- [**NameOf**](../src/Mulip.Desktop/Services/LocalizationService.cs#L46) — İngilizce karşılığı girilmemiş tür, İngilizce arayüzde de Türkçe gösterilir.
- [**Duration**](../src/Mulip.Desktop/Services/LocalizationService.cs#L49) — Okunabilir süre: "2 sa 5 dk", "45 dk", "30 sn".
- [**Clock**](../src/Mulip.Desktop/Services/LocalizationService.cs#L59) — Saat gibi süre: 3:05 veya 1:02:03.

### [Services/LyricsActions.cs](../src/Mulip.Desktop/Services/LyricsActions.cs)

- [**EditSongAsync**](../src/Mulip.Desktop/Services/LyricsActions.cs#L24) — Şarkının seçili sürümünü düzenler; sözü yoksa yenisini açar.

### [Services/MergeReportText.cs](../src/Mulip.Desktop/Services/MergeReportText.cs)

- [**Conflicts**](../src/Mulip.Desktop/Services/MergeReportText.cs#L83) — Ayarların teknik adları kullanıcıya bir şey söylemez; yalnız sayıları yazılır.

### [Services/NavigationService.cs](../src/Mulip.Desktop/Services/NavigationService.cs)

- [**StartAt**](../src/Mulip.Desktop/Services/NavigationService.cs#L72) — Hesap açılırken ilk gösterilecek sayfa; geri yolu bununla başlar.
- [**GoBack**](../src/Mulip.Desktop/Services/NavigationService.cs#L84) — Gezilen yolda bir adım geri gider; yol boşsa ayrıntı sayfasından üst sayfasına döner.
- [**GoForward**](../src/Mulip.Desktop/Services/NavigationService.cs#L97) — Geri gelinen sayfaya yeniden gider; öyle bir sayfa yoksa bir şey yapmaz.
- [**LeaveMissing**](../src/Mulip.Desktop/Services/NavigationService.cs#L108) — Gösterilen kayıt silindi: sayfası gezilen yoldan da çıkarılır, yoksa geri ve ileri olmayan bir sayfayı açmaya çalışırdı.

### [Services/NotificationService.cs](../src/Mulip.Desktop/Services/NotificationService.cs)

- [**Use**](../src/Mulip.Desktop/Services/NotificationService.cs#L35) — Açılan alanın geçmişi ve tercihleri; alan kapanınca bırakılır.
- [**ShowUndo**](../src/Mulip.Desktop/Services/NotificationService.cs#L45) — Geri alınabilen işlemin sonucu.

### [Services/SongActions.cs](../src/Mulip.Desktop/Services/SongActions.cs)

- [**Play**](../src/Mulip.Desktop/Services/SongActions.cs#L50) — Kuyruğu verilen sırayla kurar ve seçilen şarkıdan başlar.
- [**PlayAll**](../src/Mulip.Desktop/Services/SongActions.cs#L58) — Koleksiyonu baştan çalar; dosyası olmayan şarkıları atlar.
- [**RememberPlaylist**](../src/Mulip.Desktop/Services/SongActions.cs#L78) — Ana ekrandaki "Son dinlenen çalma listeleri" bölümü için listeyi tercihlerin başına yazar.
- [**PlayNext**](../src/Mulip.Desktop/Services/SongActions.cs#L87) — Seçilen şarkıları çalan şarkının hemen arkasına ekler; ekrandaki sıraları korunur. Dosyası olmayanlar atlanır.
- [**Enqueue**](../src/Mulip.Desktop/Services/SongActions.cs#L97) — Seçilen şarkıları sıranın sonuna ekler. Dosyası olmayanlar atlanır.
- [**SetFavoriteAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L106) — Favorilere ekler veya çıkarır ve kısa bir bildirim gösterir.
- [**EditAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L114) — Tek şarkı seçiliyse düzenleme formunu, birden çok şarkı seçiliyse toplu düzenleme penceresini açar. Kaydedilince "Geri al" düğmeli bildirim gösterilir.
- [**TrashAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L141) — Onay sorduktan sonra seçilen şarkıları Çöp Kutusu'na taşır. Bildirimden geri alınabilir.
- [**AddToPlaylistAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L167) — Şarkıları seçilen listeye ekler; liste seçilmediyse yeni liste oluşturma penceresini açar. Listede zaten olanlar atlanır ve bildirilir.
- [**AreInPlaylist**](../src/Mulip.Desktop/Services/SongActions.cs#L189) — Şarkıların hepsi zaten bu çalma listesinde mi?
- [**AddToAlbumAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L196) — Şarkıları seçilen albüme ekler; albüm seçilmediyse yeni albüm oluşturma penceresini açar.
- [**RemoveFromAlbumAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L210) — Şarkıları albümlerinden çıkarır; şarkılar kütüphanede kalır.
- [**RemoveFromPlaylistAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L214) — Şarkıları listeden çıkarır; şarkılar kütüphanede kalır.
- [**CreateAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L220) — Yeni albüm veya liste formu; seçili şarkılar varsa içine eklenir.
- [**OpenSong**](../src/Mulip.Desktop/Services/SongActions.cs#L243) — Şarkının bütün bilgilerini gösteren sayfayı açar.
- [**OpenArtist**](../src/Mulip.Desktop/Services/SongActions.cs#L246) — Şarkının birincil sanatçısının sayfasını açar.
- [**RunAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L258) — Kütüphane değişikliğini çalıştırır; başarılıysa geri alınabilir bildirim, değilse anlaşılır hata mesajı gösterir.
- [**SaveAsync**](../src/Mulip.Desktop/Services/SongActions.cs#L261) — Form kaydı için kütüphane değişikliğini çalıştırır; sonucu forma döner, form hatayı kendi alanlarında gösterir.

### [Services/SystemIntegration.cs](../src/Mulip.Desktop/Services/SystemIntegration.cs)

- [**Handle**](../src/Mulip.Desktop/Services/SystemIntegration.cs#L101) — Video açıkken medya tuşları onu yönetir.
- [**OnClosing**](../src/Mulip.Desktop/Services/SystemIntegration.cs#L126) — X düğmesi, kullanıcı seçtiyse tepsiye küçültür. Bilgisayar kapanırken pencere her zaman kapanır.
- [**CloseToTrayItem**](../src/Mulip.Desktop/Services/SystemIntegration.cs#L277) — "X ile tepsiye küçült": işareti kaldırınca Ayarlar'daki seçenek kapanır, simge kalkar ve pencere açılır (23.12.2026, 10. madde).

### [Services/ThemeService.cs](../src/Mulip.Desktop/Services/ThemeService.cs)

- [**PreviewAccent**](../src/Mulip.Desktop/Services/ThemeService.cs#L111) — Renk kaydırıcısı oynarken rengi hemen gösterir. Kaynakları değiştirmek bütün ekranı yeniden hesaplattığı için (kaydırıcı takılır) burada yalnız kullanılan fırçaların rengi değişir. Kaydetmez; pencere simgesi kaydırıcı durunca değişir.
- [**ColorsOf**](../src/Mulip.Desktop/Services/ThemeService.cs#L219) — Bir temanın vurgu renginden türeyen bütün renkleri.
- [**SurfacesOf**](../src/Mulip.Desktop/Services/ThemeService.cs#L252) — Vurgu renginin üzerinde yazı olarak göründüğü zeminler.
- [**PaletteOf**](../src/Mulip.Desktop/Services/ThemeService.cs#L283) — Renk teması açıkken her zemin, nötr bir tonla vurgu renginin karışımıdır; zemin yükseldikçe vurgu payı artar. Kapalıyken koyu tema simsiyah (Spotify benzeri), açık tema bugünkü gridir (karar: 18.12.2026).
- [**AddSurfaces**](../src/Mulip.Desktop/Services/ThemeService.cs#L305) — Zemin, kenar, düğme ve yazı renklerini ve pencere köşesindeki renk geçişini yazar.
- [**StandardOf**](../src/Mulip.Desktop/Services/ThemeService.cs#L426) — Değişkenin Tokens.axaml içindeki değeri; önceki ayarın yazdığı değer değil.

### [Services/VideoActions.cs](../src/Mulip.Desktop/Services/VideoActions.cs)

- [**AddAsync**](../src/Mulip.Desktop/Services/VideoActions.cs#L49) — Dosya seçtirir ve dönüştürmeyi arka planda başlatır.
- [**AddCanvasAsync**](../src/Mulip.Desktop/Services/VideoActions.cs#L109) — Video seçtirir, istenen bölümü ayarlatır ve şarkının Canvas'ı yapar.
- [**OnImportChanged**](../src/Mulip.Desktop/Services/VideoActions.cs#L179) — Kullanıcı başka sayfadayken de sonuç bir kez bildirilir.
- [**DescribeVideoError**](../src/Mulip.Desktop/Services/VideoActions.cs#L198) — Müzik aktarımıyla aynı hatalar; yalnız "desteklenen ses yok" burada farklı anlama gelir.

### [Services/WindowPlacement.cs](../src/Mulip.Desktop/Services/WindowPlacement.cs)

- [**FitTo**](../src/Mulip.Desktop/Services/WindowPlacement.cs#L25) — Pencereyi bağlı ekranlardan birine sığdırır. Kayıtlı ekran artık yoksa ana ekranın ortasına alınır.
- [**CloseAsync**](../src/Mulip.Desktop/Services/WindowPlacement.cs#L134) — Alan kapanmadan önceki son kayıt. Arayüz iş parçacığı beklerken de bitebilir.
- [**Track**](../src/Mulip.Desktop/Services/WindowPlacement.cs#L190) — Büyütülürken yeni ölçü, "büyütüldü" bilgisinden önce gelebilir. İkisi de yerine otursun diye kayıt bir sonraki işe bırakılır.
- [**TrackPending**](../src/Mulip.Desktop/Services/WindowPlacement.cs#L200) — Ekranı kaplayan pencerenin eski yeri korunur; küçültünce oraya döner.

### [Services/WorkspaceData.cs](../src/Mulip.Desktop/Services/WorkspaceData.cs)

- [**LoadAsync**](../src/Mulip.Desktop/Services/WorkspaceData.cs#L21) — Oynatıcı, yarım kalan dinlemeyi geçmişe yazdığı için bundan sonra yüklenmelidir.

### [Services/WorkspaceHost.cs](../src/Mulip.Desktop/Services/WorkspaceHost.cs)

- [**ApplyWelcomePreferences**](../src/Mulip.Desktop/Services/WorkspaceHost.cs#L78) — Açılış ekranının görünümü; bir alan açıksa veya açılıyorsa onun görünümüne karışılmaz.
- [**ShareSavedAccentsAsync**](../src/Mulip.Desktop/Services/WorkspaceHost.cs#L147) — Kaydedilen renkler bu bilgisayarda ortaktır. Hesabın kendi tercihlerinde duranlar ortak listeye taşınır; yer kalmadıysa hesapta bekler.
- [**FollowWelcomeLanguageAsync**](../src/Mulip.Desktop/Services/WorkspaceHost.cs#L166) — Açılış ekranında seçilen dil bütün hesaplara geçer (karar: 22.12.2026). Hesabın içinden sonradan seçilen dil yalnız o hesapta kalır: hangisi daha yeniyse o geçerlidir. Açılış ekranında hiç dil seçilmediyse hesabın dili değişmez.
- [**CloseAsync**](../src/Mulip.Desktop/Services/WorkspaceHost.cs#L190) — Demo'dan çıkar veya hesabı kapatır.
- [**RunLockedAsync**](../src/Mulip.Desktop/Services/WorkspaceHost.cs#L215) — Kütüphaneyi ve oynatıcıyı kapatır, işi yalnız başına çalıştırır ve hesabı yeniden açar. Anahtar bu sırada bellekte kaldığı için parola yeniden sorulmaz.
- [**RunAndReplaceAsync**](../src/Mulip.Desktop/Services/WorkspaceHost.cs#L227) — `RunLockedAsync` gibidir; iş, hesabın oturumunu değiştirebilir veya hesabı silebilir.
- [**ShutDown**](../src/Mulip.Desktop/Services/WorkspaceHost.cs#L287) — Uygulama normal kapanırken: oturumu hatırla, süren kaydı bitir, anahtarı bellekten sil.

### [ViewModels/AccountSettingsViewModel.cs](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs)

- [**ChangePhotoAsync**](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L125) — Seçilen görselin küçültülmüş kopyası hesaba şifreli yazılır; kaynak dosya değişmez.

### [ViewModels/AppearanceViewModel.cs](../src/Mulip.Desktop/ViewModels/AppearanceViewModel.cs)

- [**Presets**](../src/Mulip.Desktop/ViewModels/AppearanceViewModel.cs#L15) — Hazır vurgu renkleri; Ayarlar'da ve açılış ekranında aynı liste kullanılır.
- [**DeleteAccent**](../src/Mulip.Desktop/ViewModels/AppearanceViewModel.cs#L223) — Kaydı siler; renk o an kullanılıyorsa uygulamanın rengi değişmez.
- [**UseMainAccent**](../src/Mulip.Desktop/ViewModels/AppearanceViewModel.cs#L228) — Hesabın rengini açılış ekranında seçilen ana renge çevirir.

### [ViewModels/BackupViewModels.cs](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs)

- [**ContinueAsync**](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L58) — Parola önce sınanır: açılamayacak bir yedek alınmaz.
- [**Use**](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L200) — Başka bir ekranda açılmış yedeği devralır.
- [**Take**](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L207) — Yedeğin sahipliğini bırakır; kapatmak artık çağırana aittir.
- [**Dispose**](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L267) — Vazgeçilirse yedek kapanır; onaylanırsa çağıran devralır.

### [ViewModels/CanvasViewModel.cs](../src/Mulip.Desktop/ViewModels/CanvasViewModel.cs)

- [**Show**](../src/Mulip.Desktop/ViewModels/CanvasViewModel.cs#L103) — Tam ekran açıldı veya kapandı.

### [ViewModels/CollectionPages.cs](../src/Mulip.Desktop/ViewModels/CollectionPages.cs)

- [**Update**](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L102) — Gösterilen değerleri kütüphaneden yeniden hesaplar.
- [**RefreshIfActive**](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L105) — Kütüphane dışındaki bir veri değiştiğinde de çağrılır.
- [**SongsOf**](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L161) — Kartın şarkıları, kendi sayfasındaki sırayla.
- [**AddArtistAsync**](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L197) — Yeni sanatçı formu; kaydedilirse sayfası açılır.

### [ViewModels/CollectionStatisticsViewModel.cs](../src/Mulip.Desktop/ViewModels/CollectionStatisticsViewModel.cs)

- [**RangeOf**](../src/Mulip.Desktop/ViewModels/CollectionStatisticsViewModel.cs#L123) — Son 30 gün, 26 hafta, 12 ay veya ilk dinlemeden beri bütün yıllar.

### [ViewModels/CreateAccountViewModel.cs](../src/Mulip.Desktop/ViewModels/CreateAccountViewModel.cs)

- [**CreatePlainAsync**](../src/Mulip.Desktop/ViewModels/CreateAccountViewModel.cs#L197) — Şifresiz hesabın kurtarma anahtarı yoktur; kurulunca doğrudan açılır.
- [**OnEncryptChanged**](../src/Mulip.Desktop/ViewModels/CreateAccountViewModel.cs#L241) — Yol değişince öbür yolun girilmiş parolaları bellekte bırakılmaz.

### [ViewModels/DetailPages.cs](../src/Mulip.Desktop/ViewModels/DetailPages.cs)

- [**TogglePlayback**](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L104) — Kapaktaki hoparlör: bu sayfanın listesi çalarken duraklatır veya sürdürür.
- [**ToString**](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L222) — Ekran okuyucu satırı bu adla okur.
- [**Reveal**](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L308) — Şarkının satırına gider; açık sekmede yoksa bütün şarkılara geçer.
- [**ChangePhotoAsync**](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L338) — Yeni ana fotoğraf; eskisi Çöp Kutusu'na gider.

### [ViewModels/DialogViewModel.cs](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs)

- [**Dismiss**](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L17) — Onay istemeden vazgeçer; çalışma alanı kapanırken de kullanılır.

### [ViewModels/ErrorReportsViewModel.cs](../src/Mulip.Desktop/ViewModels/ErrorReportsViewModel.cs)

- [**SendMailAsync**](../src/Mulip.Desktop/ViewModels/ErrorReportsViewModel.cs#L82) — E-posta uygulamasını açar; raporu kullanıcı kendisi ekler.

### [ViewModels/HintsViewModel.cs](../src/Mulip.Desktop/ViewModels/HintsViewModel.cs)

- [**SkipAsync**](../src/Mulip.Desktop/ViewModels/HintsViewModel.cs#L117) — Bu özelliğin balonlarını bir daha göstermez.

### [ViewModels/HistoryViewModel.cs](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs)

- [**ToString**](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L17) — Ekran okuyucu satırı bu adla okur.
- [**ToString**](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L26) — Ekran okuyucu satırı bu adla okur.
- [**DeleteAllAsync**](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L231) — Şarkılar, sanatçılar ve dosyalar etkilenmez; istatistikler yeniden hesaplanır.
- [**NameOf**](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L271) — Korumalı "Unknown Artist" adı seçili dilde yazılır.

### [ViewModels/HomeViewModel.cs](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs)

- [**RefreshProfile**](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L216) — Profil fotoğrafı veya adı değişti.
- [**OnPlaybackChanged**](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L304) — Konum ilerledikçe değil, yalnız şarkı değişince arka plan ve düğmeler yenilenir.
- [**Rows**](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L428) — Önce görünenler kendi sırasıyla, sonra gizlenenler.

### [ViewModels/ImportChoices.cs](../src/Mulip.Desktop/ViewModels/ImportChoices.cs)

- [**ArtistsOf**](../src/Mulip.Desktop/ViewModels/ImportChoices.cs#L38) — Aynı adlı birden çok sanatçı varsa ve kullanıcı seçmediyse yalnız ad gösterilir; seçim ona bırakılır.
- [**AlbumOf**](../src/Mulip.Desktop/ViewModels/ImportChoices.cs#L51) — Kütüphanede aynı adlı albüm olması yetmez; aynı albüm olduğuna aktarma sırasında sanatçıya bakılarak karar verilir.
- [**AlbumKeyOf**](../src/Mulip.Desktop/ViewModels/ImportChoices.cs#L61) — Listede bu albüme ait bir dosya varsa onun anahtarı; böylece ikisi aynı albüme girer.

### [ViewModels/ImportEditorViewModel.cs](../src/Mulip.Desktop/ViewModels/ImportEditorViewModel.cs)

- [**OnValueChanged**](../src/Mulip.Desktop/ViewModels/ImportEditorViewModel.cs#L54) — Yazmaya başlamak, alanı değiştirmek istendiği anlamına gelir.
- [**AlbumKeyOf**](../src/Mulip.Desktop/ViewModels/ImportEditorViewModel.cs#L231) — Kullanıcı birkaç şarkıya aynı albümü verdiyse farklı klasörlerde olsalar da tek albümdür; listedeki başka bir dosyanın albümünü seçtiyse onunla birleşir.

### [ViewModels/ImportRowViewModel.cs](../src/Mulip.Desktop/ViewModels/ImportRowViewModel.cs)

- [**ToString**](../src/Mulip.Desktop/ViewModels/ImportRowViewModel.cs#L15) — Ekran okuyucu satırı bu adla okur.

### [ViewModels/ImportViewModel.cs](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs)

- [**AddAsync**](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L159) — Seçilen veya pencereye bırakılan dosya ve klasörleri ön izlemeye ekler.
- [**Move**](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L215) — Aktarma sırasını değiştirir.

### [ViewModels/LibraryViewModel.cs](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs)

- [**ToString**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L22) — Ekran okuyucu satırı bu adla okur.
- [**LoadAsync**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L348) — Açılışta bir kez çağrılır: JSON dosyasını okur, gerekirse ilk demo verisini oluşturur.
- [**Add**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L403) — "Şarkı Ekle" İçe Aktar sayfasını açar. Elle, dosyasız kayıt oluşturma kaldırıldı (karar: 18.12.2026); şarkılar müzik dosyasıyla birlikte içe aktarılır.
- [**ShowGenre**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L415) — Başka sayfadan gelinince yalnız bu türün şarkılarını gösterir; önceki arama ve filtreler kalkar.
- [**Reveal**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L423) — Şarkının satırına gider; arama veya filtre onu gizliyorsa kaldırılır.
- [**StartEmptyAsync**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L441) — Önceki sürüm de yoksa son çare. Okunamayan dosyaların kopyası saklanır.
- [**ArrangeAsync**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L522) — Özel sıra yalnız bütün şarkılar görünürken değiştirilebilir; filtreli listede "nereye" belirsiz kalırdı.
- [**RemoveMissingFilters**](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L583) — Silinen sanatçı, albüm veya türün filtresi açık kalıp listeyi boş göstermesin.

### [ViewModels/LinkedText.cs](../src/Mulip.Desktop/ViewModels/LinkedText.cs)

- [**Of**](../src/Mulip.Desktop/ViewModels/LinkedText.cs#L30) — Tamamı bağlantı olan yazı.
- [**Join**](../src/Mulip.Desktop/ViewModels/LinkedText.cs#L33) — Parçaları araya `separator` koyarak birleştirir; boş parçalar atlanır.
- [**Join**](../src/Mulip.Desktop/ViewModels/LinkedText.cs#L52) — Bağlantılı yazıları birleştirir; bağlantılar yeni yerlerine kayar.
- [**Within**](../src/Mulip.Desktop/ViewModels/LinkedText.cs#L67) — Hazır bir cümlenin içinde geçen adı bağlantı yapar.

### [ViewModels/ListChanges.cs](../src/Mulip.Desktop/ViewModels/ListChanges.cs)

- [**Keep**](../src/Mulip.Desktop/ViewModels/ListChanges.cs#L9) — İçerik aynıysa eski liste kalır. Böylece arka planda yenilenen sayfada satırlar yeniden kurulmaz; kaydırma, seçim ve o anda yapılan tıklama kaybolmaz.

### [ViewModels/ListeningSettingsViewModel.cs](../src/Mulip.Desktop/ViewModels/ListeningSettingsViewModel.cs)

- [**ResetStatisticsAsync**](../src/Mulip.Desktop/ViewModels/ListeningSettingsViewModel.cs#L187) — Geçmiş silinmez; istatistik bu andan sonrasını sayar.

### [ViewModels/LockedOperationViewModel.cs](../src/Mulip.Desktop/ViewModels/LockedOperationViewModel.cs)

- [**RunAsync**](../src/Mulip.Desktop/ViewModels/LockedOperationViewModel.cs#L38) — İş bitince döner; hesap bundan sonra yeniden açılır.
- [**ReportProgress**](../src/Mulip.Desktop/ViewModels/LockedOperationViewModel.cs#L54) — Ekrana saniyede en çok 100 adım bildirir.

### [ViewModels/LyricsEditorViewModel.cs](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs)

- [**CommitTime**](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L136) — Yazılan zamanı uygular. Anlaşılmazsa eski değer geri gelir ve nedeni söylenir.
- [**TogglePlay**](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L225) — Şarkıyı çalar veya duraklatır. Başka şarkı çalıyorsa kuyruk bozulmadan bu şarkıya geçilir.
- [**Stamp**](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L243) — Çalma konumunu seçili satıra yazar ve sonraki satıra geçer.
- [**ClearTimes**](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L289) — Bütün zamanları siler ve baştan eşlemeye hazırlar.
- [**Show**](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L334) — Satır sayısı aynıysa satırlar yerinde güncellenir; yazılan kutu odağını kaybetmez.

### [ViewModels/LyricsViewModel.cs](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs)

- [**OnPreferencesChanged**](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L144) — "Hareketi azalt" değişince söz geçişleri hemen açılır veya kapanır.
- [**Watch**](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L147) — Görünmeyen sözler için zaman izlenmez.
- [**Follow**](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L157) — Testler zamanlayıcıyı beklemeden ilerletir.
- [**FadeAt**](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L207) — Aktif satırdan uzaklığa göre görünürlük; en uzak satırlar bile okunur kalır.
- [**Distance**](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L216) — Aktif satırla arasındaki dolu satır sayısı (satırın kendisi dahil); boş kıta satırları sayılmaz.

### [ViewModels/MainViewModel.cs](../src/Mulip.Desktop/ViewModels/MainViewModel.cs)

- [**StartAsync**](../src/Mulip.Desktop/ViewModels/MainViewModel.cs#L36) — Hesap listesini okur; uygulama normal kapatılmışsa son hesabı açar.

### [ViewModels/MixViewModel.cs](../src/Mulip.Desktop/ViewModels/MixViewModel.cs)

- [**Show**](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L43) — Kayıtlı değeri gösterir; yeniden kaydetmez.
- [**ChangeLink**](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L181) — Kaydırıcı sürüklenirken her adım değil, durduğu yer kaydedilir.
- [**ShowLinks**](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L317) — Aynı tür seçiliyken satırlar yeniden kurulmaz; sürüklenen kaydırıcı elden kaçmaz.

### [ViewModels/MusicExportViewModel.cs](../src/Mulip.Desktop/ViewModels/MusicExportViewModel.cs)

- [**Dispose**](../src/Mulip.Desktop/ViewModels/MusicExportViewModel.cs#L59) — Kutu kapanırsa (ör. hesap kilitlenirse) iş de durur.
- [**ConfirmCancel**](../src/Mulip.Desktop/ViewModels/MusicExportViewModel.cs#L62) — Süren işte önce dönüştürme durur ve geçici dosyalar silinir, sonra kutu kapanır.

### [ViewModels/PlaybackSources.cs](../src/Mulip.Desktop/ViewModels/PlaybackSources.cs)

- [**LinkTo**](../src/Mulip.Desktop/ViewModels/PlaybackSources.cs#L36) — Sanatçının sayfasını açan adı.

### [ViewModels/PlayerViewModel.cs](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs)

- [**Tick**](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L239) — Testler zamanlayıcıyı beklemeden ilerletir.
- [**Handle**](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L246) — Medya tuşları ve sistemin medya kutusu.
- [**RebuildMix**](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L284) — Çalan şarkı ve elle eklenenler yerinde kalır, gerisi yeniden seçilir.
- [**SeekBy**](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L300) — Klavyeyle ileri veya geri sarar.
- [**MoveQueueItem**](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L331) — Satır önce ekranda yerinde kaydırılır; liste yeniden kurulsaydı sürüklenen satır elden kaçardı. Çalan şarkı hep en başta kalır: kendisi taşınmaz, önüne de şarkı konmaz.
- [**OpenSong**](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L378) — Çalan şarkının sayfasını açar.

### [ViewModels/ProfilePickerViewModel.cs](../src/Mulip.Desktop/ViewModels/ProfilePickerViewModel.cs)

- [**PickFirst**](../src/Mulip.Desktop/ViewModels/ProfilePickerViewModel.cs#L119) — Enter: ilk öneriyi seçer.
- [**Commit**](../src/Mulip.Desktop/ViewModels/ProfilePickerViewModel.cs#L128) — Kutuda seçilmeden bırakılan metin kaybolmaz: tam eşleşen kayıt veya yeni ad olarak eklenir.
- [**Distinguish**](../src/Mulip.Desktop/ViewModels/ProfilePickerViewModel.cs#L163) — Aynı adlı kayıtlar şarkı sayısı ve kimliğin başıyla ayırt edilir.

### [ViewModels/RecoveryKeyViewModel.cs](../src/Mulip.Desktop/ViewModels/RecoveryKeyViewModel.cs)

- [**Back**](../src/Mulip.Desktop/ViewModels/RecoveryKeyViewModel.cs#L111) — Geri dönülürse bu anahtar atılır; devam edilince yenisi üretilir.

### [ViewModels/RestoreViewModel.cs](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs)

- [**Use**](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L120) — Ayarlar'da açılmış yedekle, ayrı hesap seçili olarak başlar.
- [**MergePlainAsync**](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L169) — Şifresiz hesabın parolası varsa önce o sorulur; yedeğin parolası yoktur.
- [**RestorePlainAsync**](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L185) — Şifresiz yedeği hesap olarak kurar ve açar.
- [**MergeAsync**](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L219) — Birleştirmeden önce hesabın kendi sırrı istenir; eski bir yedek, değişen ana parolanın yerine geçmez.

### [ViewModels/SearchViewModel.cs](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs)

- [**OnTextChanged**](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L140) — Yazma durunca aranır; yeni tuş bekleyen aramayı iptal eder.
- [**RememberAsync**](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L168) — Enter'a basınca veya sonuç açılınca arama hatırlanır; yazılan her harf değil.
- [**OpenLyrics**](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L208) — Şarkıyı çalar; eşleşen satıra atlanmaz (Belge 01 §13).

### [ViewModels/SecurityDialogs.cs](../src/Mulip.Desktop/ViewModels/SecurityDialogs.cs)

- [**CreateProof**](../src/Mulip.Desktop/ViewModels/SecurityDialogs.cs#L57) — Her parola için önce kendi eski değeri sorulur; diğer iki sır da kabul edilir.

### [ViewModels/ShellViewModel.cs](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs)

- [**OnWindowWidthChanged**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L291) — Pencere daraldığında sağ paneli gizler; böylece orta alan okunamayacak kadar daralmaz.
- [**ResizeSidePanel**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L294) — Sağ paneli sürükleyerek genişletir veya daraltır; izin verilen en küçük ve en büyük genişlik aşılmaz.
- [**SaveSidePanelWidthAsync**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L298) — Sürükleme bitince panel genişliğini hesabın tercihlerine kaydeder.
- [**RememberPlaylist**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L386) — Ana ekrandaki "son açılan liste" düğmesi için.
- [**Go**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L397) — Geri veya ileri gider. Tam ekrandayken geri, tarayıcıdaki gibi önce tam ekrandan çıkar; ileri bir şey yapmaz.
- [**GoBack**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L418) — Sayfanın sol üstündeki ‹ düğmesi.
- [**CanGoBack**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L421) — Gezilen yol boşken de ayrıntı sayfasından üst sayfasına dönülebilir.
- [**GoForward**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L425) — Sayfanın sol üstündeki › düğmesi.
- [**OpenLink**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L430) — Yazıdaki şarkı, sanatçı, albüm veya liste adına tıklandı (özellik turu 2, 12. madde).
- [**OpenPlayingSource**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L453) — "Nereden çalınıyor" adına tıklandı: o listeyi açar ve çalan şarkının satırına gider (özellik turu 2, 6. madde).
- [**StepPage**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L508) — Alt + Yukarı/Aşağı: sol menüdeki önceki veya sonraki sayfa.
- [**StepTab**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L518) — Ctrl + Tab: sağ panelin sonraki sekmesi; panel kapalıysa önce onu açar.
- [**OpenSearch**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L536) — Ctrl+F: arama sayfasını açar.
- [**OpenHelp**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L540) — F1: yardım sayfasını açar.
- [**LeaveAsync**](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L544) — Hesaptan veya demo'dan çıkar; ikisi de karşılama ekranına döner.

### [ViewModels/SidePanel.cs](../src/Mulip.Desktop/ViewModels/SidePanel.cs)

- [**SetVisibleAsync**](../src/Mulip.Desktop/ViewModels/SidePanel.cs#L128) — Son görünen sekme gizlenemez; paneli kapatmak için ayrı düğme vardır.

### [ViewModels/SleepTimerViewModel.cs](../src/Mulip.Desktop/ViewModels/SleepTimerViewModel.cs)

- [**Parse**](../src/Mulip.Desktop/ViewModels/SleepTimerViewModel.cs#L36) — Bugün geçmiş bir saat, yarının saati sayılır.

### [ViewModels/SongFormViewModel.cs](../src/Mulip.Desktop/ViewModels/SongFormViewModel.cs)

- [**ToString**](../src/Mulip.Desktop/ViewModels/SongFormViewModel.cs#L13) — Ekran okuyucu satırı bu adla okur.

### [ViewModels/SongListViewModel.cs](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs)

- [**Reveal**](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L243) — Şarkıyı seçer ve satırını görünür alana getirir. Şarkı listede yoksa bir şey yapmaz.
- [**ShowFromTop**](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L254) — Sıralama değişti: liste başından gösterilir; yoksa eski kaydırma yeri yeni sıranın ortasına denk gelirdi (1.1.2).
- [**TakeStartsAtTop**](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L261) — Liste başa dönmeli mi? Bir kez verilir.
- [**TakeRevealed**](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L269) — Gösterilmesi istenen satır; görünüm yeni açılıyorsa istek o hazır olana dek bekler. Bir kez verilir.
- [**MoveAsync**](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L278) — Seçili şarkıyı (veya sürüklenen satırı) başka bir satırın yerine taşır.
- [**PlayArtwork**](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L310) — Kapaktaki düğme: çalan şarkıda duraklatır veya sürdürür, ötekilerde baştan çalar.
- [**ExportAsync**](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L348) — Müzik dosyası olan en az bir şarkı seçiliyse görünür; dosyası olmayanlar raporda belirtilir.

### [ViewModels/SongRow.cs](../src/Mulip.Desktop/ViewModels/SongRow.cs)

- [**ToString**](../src/Mulip.Desktop/ViewModels/SongRow.cs#L19) — Ekran okuyucu listedeki satırı bu adla okur.

### [ViewModels/StatisticsViewModel.cs](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs)

- [**Open**](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L99) — Sıralamadaki öğeyi açar: sanatçı ve albüm sayfasını gösterir, şarkıyı çalar, türün şarkılarını listeler.

### [ViewModels/VideoPlayerViewModel.cs](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs)

- [**Handle**](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L215) — Medya tuşları, video açıkken videoyu yönetir.
- [**OnPageChanged**](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L235) — Başka sayfaya geçilince video küçük pencerede sürer; sayfayı örtmez.
- [**SeekBy**](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L289) — Klavyeyle ileri veya geri sarar.
- [**OpenTime**](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L293) — Nottaki zamana gider ve oynatır; bitiş sınırı oluşturmaz.
- [**SplitNote**](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L373) — Nottaki `1:23` biçimindeki zamanları ayırır.

### [ViewModels/WelcomeHomeViewModel.cs](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs)

- [**LockAsync**](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L119) — Kilidi açık bırakılan veya hatırlanan hesabı, sorduktan sonra kilitler; bir sonraki açılışta parola sorulur (1.1.2). "Tekrar gösterme" seçilen hesapta sorulmaz. Kilitli hesapta yapılacak iş yoktur.

### [ViewModels/WelcomeViewModel.cs](../src/Mulip.Desktop/ViewModels/WelcomeViewModel.cs)

- [**Update**](../src/Mulip.Desktop/ViewModels/WelcomeViewModel.cs#L148) — Tercih hemen uygulanır; dosyaya yazma arkadan sürer.
- [**StartAsync**](../src/Mulip.Desktop/ViewModels/WelcomeViewModel.cs#L158) — Açılışta hesap listesi her zaman gösterilir (Belge 01 §3.1, Aşama 13): bilgisayarda birden çok hesap olabilir ve hangisinin açılacağını kullanıcı seçer. Uygulama normal kapatıldıysa seçilen şifreli hesap parola sorulmadan açılır.
- [**ShowStart**](../src/Mulip.Desktop/ViewModels/WelcomeViewModel.cs#L173) — Hesaptan çıkılınca, hesap kilitlenince veya demo'dan çıkılınca hesap listesi gösterilir (karar: 21.12.2026); kullanıcı başka bir hesaba da geçmek isteyebilir.
- [**OpenAccountAsync**](../src/Mulip.Desktop/ViewModels/WelcomeViewModel.cs#L183) — Listeden seçilen hesabı açar. Hatırlanan hesap ("Beni hatırla") ve uygulama normal kapatıldıysa şifreli hesap parola sorulmadan açılır; değilse parola istenir. Parolasız şifresiz hesap doğrudan, parolalı olanı kilit ekranıyla açılır.
- [**RememberAsync**](../src/Mulip.Desktop/ViewModels/WelcomeViewModel.cs#L286) — Parola ekranındaki "Beni hatırla" seçimini uygular.

### [Views/AccentViews.axaml.cs](../src/Mulip.Desktop/Views/AccentViews.axaml.cs)

- [**OnSwatchPressed**](../src/Mulip.Desktop/Views/AccentViews.axaml.cs#L19) — Sağ tık yalnız menüyü açar; rengi seçip uygulamaz.

### [Views/ArtworkView.cs](../src/Mulip.Desktop/Views/ArtworkView.cs)

- [**ClearCache**](../src/Mulip.Desktop/Views/ArtworkView.cs#L148) — Hesap kilitlenince çözülmüş görseller bellekten bırakılır.

### [Views/AutoScroller.cs](../src/Mulip.Desktop/Views/AutoScroller.cs)

- [**Step**](../src/Mulip.Desktop/Views/AutoScroller.cs#L124) — Her ekran karesinde, geçen süre ve farenin uzaklığı kadar kaydırır.
- [**SetSmooth**](../src/Mulip.Desktop/Views/AutoScroller.cs#L144) — İçeriğin yer değiştirmesini çizim tarafında yumuşatır veya bunu kaldırır; tekerlek ve çubuk etkilenmez.
- [**ScrollerUnder**](../src/Mulip.Desktop/Views/AutoScroller.cs#L196) — Basılan yerin içindeki, gerçekten kayabilen en yakın kaydırma alanı.
- [**ShowMark**](../src/Mulip.Desktop/Views/AutoScroller.cs#L205) — Basılan yere, kayabilen yönleri gösteren yuvarlak işaret koyar.

### [Views/CardGridView.axaml.cs](../src/Mulip.Desktop/Views/CardGridView.axaml.cs)

- [**OnCardPlayClick**](../src/Mulip.Desktop/Views/CardGridView.axaml.cs#L107) — Kart çalıyorsa düğme duraklatır veya sürdürür; çalmıyorsa kartı baştan çalar.

### [Views/ChartView.cs](../src/Mulip.Desktop/Views/ChartView.cs)

- [**SeriesFor**](../src/Mulip.Desktop/Views/ChartView.cs#L161) — İlk renk vurgu rengidir; hazır renklerden ona en çok benzeyeni çıkar ki pastada iki dilim karışmasın.
- [**OnWindowPressed**](../src/Mulip.Desktop/Views/ChartView.cs#L296) — Grafiğin dışına tıklanınca seçili nokta bırakılır; ayrıntı kutusu ekranda takılı kalmaz.
- [**OpenableAt**](../src/Mulip.Desktop/Views/ChartView.cs#L326) — Açılabilecek nokta; boş alan, tarih noktası ve "Diğer" dilimi için boştur.
- [**TickStep**](../src/Mulip.Desktop/Views/ChartView.cs#L335) — Temiz aralıklar: sayıda 1-2-5, sürede dakika ve saat katları.
- [**Slices**](../src/Mulip.Desktop/Views/ChartView.cs#L496) — En büyük beş dilim; kalanlar nötr renkli "diğer" diliminde toplanır.
- [**HitTest**](../src/Mulip.Desktop/Views/ChartView.cs#L591) — Hedef, işaretin kendisinden geniştir: bütün sütun aralığı veya satır.

### [Views/ClickThrough.cs](../src/Mulip.Desktop/Views/ClickThrough.cs)

- [**SetToolTipDefaults**](../src/Mulip.Desktop/Views/ClickThrough.cs#L38) — Düğme ipuçlarının bekleme süresi ve yeri. Düğmelerin adı imlecin altında değil, düğmenin üstünde açılır. Bir ipucu kapandıktan hemen sonra yanındaki düğmede de süre baştan beklenir.

### [Views/DragReorder.cs](../src/Mulip.Desktop/Views/DragReorder.cs)

- [**MoveAsync**](../src/Mulip.Desktop/Views/DragReorder.cs#L125) — Satırlar taşınana dek kaymış görünür; yoksa bir an eski yerlerine dönerlerdi.
- [**MoveByKeyAsync**](../src/Mulip.Desktop/Views/DragReorder.cs#L156) — Tuş basılı tutulursa bir taşıma bitmeden ötekine başlanmaz; odak taşınan satırda kalır.

### [Views/FullScreenPlayerView.axaml.cs](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml.cs)

- [**OnPointerSeen**](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml.cs#L69) — Altındaki yazı değişince de "fare oynadı" bildirilir; yalnız yeri gerçekten değişen fare imleci gösterir.
- [**PlaceStage**](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml.cs#L109) — Sözler ve sıra hep aynı genişliktedir ve kapağa aynı uzaklıkta durur (22.12.2026, 11. madde); genişlikleri ekranla büyür. İki yana, panel kadar eşit boşluk verir: içerik ortada kalır, geniş ekranda hiçbir şey kaymaz. Dar ekranda önce paneller sınırlarına kadar daralır, ancak ondan sonra kapak küçülür (özellik turu 2, 1. madde); kapak ve yazılar panellerin altında kalmaz.

### [Views/GenreGraphView.cs](../src/Mulip.Desktop/Views/GenreGraphView.cs)

- [**At**](../src/Mulip.Desktop/Views/GenreGraphView.cs#L164) — Düğümün yeri; ilk tür tepededir, sıra saat yönündedir.

### [Views/HeartBurst.cs](../src/Mulip.Desktop/Views/HeartBurst.cs)

- [**readonly**](../src/Mulip.Desktop/Views/HeartBurst.cs#L25) — Yana açılma, yükselme, boy (piksel) ve gecikme (ms).

### [Views/HintOverlay.axaml.cs](../src/Mulip.Desktop/Views/HintOverlay.axaml.cs)

- [**OnFrame**](../src/Mulip.Desktop/Views/HintOverlay.axaml.cs#L86) — Sayfa geçişinde hedef denetim süzülerek yerine gelir; bu, yerleşimi değiştirmediği için LayoutUpdated gelmez. Çerçeve kaymasın diye balon açıkken her ekran karesinde yeniden yerleştirilir.
- [**Beside**](../src/Mulip.Desktop/Views/HintOverlay.axaml.cs#L151) — Yer varsa altına, yoksa üstüne; uzun denetimlerde yanına.

### [Views/HomeViews.axaml.cs](../src/Mulip.Desktop/Views/HomeViews.axaml.cs)

- [**OnShown**](../src/Mulip.Desktop/Views/HomeViews.axaml.cs#L11) — Sayfa kaldırılmaz, gizlenir (bkz. ShellView); yeniden açılınca baştan başlar.

### [Views/ImportView.axaml.cs](../src/Mulip.Desktop/Views/ImportView.axaml.cs)

- [**OnListKeyDown**](../src/Mulip.Desktop/Views/ImportView.axaml.cs#L70) — Fare kullanmadan sıralama: Ctrl + Shift + Yukarı/Aşağı.

### [Views/LinkedTextBlock.cs](../src/Mulip.Desktop/Views/LinkedTextBlock.cs)

- [**BoundsOf**](../src/Mulip.Desktop/Views/LinkedTextBlock.cs#L54) — Bağlantının denetim içindeki yeri; satıra bölünen ad birden çok dikdörtgendir.
- [**OnPointerPressed**](../src/Mulip.Desktop/Views/LinkedTextBlock.cs#L99) — Basış başka işe yaradıysa (ör. orta tuşla kaydırmayı durduran tıklama) bu denetime gelmez; o zaman ad da açılmaz.

### [Views/LogoArt.cs](../src/Mulip.Desktop/Views/LogoArt.cs)

- [**DrawMark**](../src/Mulip.Desktop/Views/LogoArt.cs#L85) — İşareti tasarımdaki yerine çizer; `angle` derece kadar kendi çevresinde döndürür.
- [**DrawWord**](../src/Mulip.Desktop/Views/LogoArt.cs#L99) — "Mulip" yazısı; i harfinin noktası vurgu rengindedir.
- [**DrawSubtitle**](../src/Mulip.Desktop/Views/LogoArt.cs#L107) — "MUSIC LIBRARY" alt yazısı.

### [Views/LyricsEditorView.axaml.cs](../src/Mulip.Desktop/Views/LyricsEditorView.axaml.cs)

- [**OnCellGotFocus**](../src/Mulip.Desktop/Views/LyricsEditorView.axaml.cs#L24) — Kutuya tıklamak satırı da seçer; düğmeler görünen satıra uygulanır.

### [Views/LyricsTone.cs](../src/Mulip.Desktop/Views/LyricsTone.cs)

- [**Contrast**](../src/Mulip.Desktop/Views/LyricsTone.cs#L77) — WCAG kontrast oranı.

### [Views/LyricsView.axaml.cs](../src/Mulip.Desktop/Views/LyricsView.axaml.cs)

- [**ScrollToActive**](../src/Mulip.Desktop/Views/LyricsView.axaml.cs#L116) — Satırların boyu değiştiği için yerleşim bittikten sonra kaydırılır.
- [**private**](../src/Mulip.Desktop/Views/LyricsView.axaml.cs#L146) — Süren kayma: başladığında kalan yol ve başlama anı.
- [**SlideTo**](../src/Mulip.Desktop/Views/LyricsView.axaml.cs#L156) — Listeyi yumuşakça kaydırır. Liste hemen yeni yerine konur, eski yerinden oraya kayışını ekran kartı çizer: arayüz o sırada başka iş yapsa da (satırların rengi, oynatıcının ilerlemesi) kayma takılmaz.
- [**Remaining**](../src/Mulip.Desktop/Views/LyricsView.axaml.cs#L174) — Önceki kaymanın daha gidilmemiş yolu; yeni kayma oradan sürer.
- [**FadeSmoothly**](../src/Mulip.Desktop/Views/LyricsView.axaml.cs#L195) — Satırın görünürlüğü değişince geçişi ekran kartı yapar; bütün satırlar her karede yeniden hesaplanmaz.
- [**OnScrollerLayoutUpdated**](../src/Mulip.Desktop/Views/LyricsView.axaml.cs#L220) — Satırların toplam boyu veya görünen alan değiştiyse (ör. panel genişliği) çalan satır yeniden ortalanır.

### [Views/NoteText.cs](../src/Mulip.Desktop/Views/NoteText.cs)

- [**Build**](../src/Mulip.Desktop/Views/NoteText.cs#L41) — Her satır kendi içinde kelime kelime kayar; düğme de bir kelime gibi davranır.
- [**SplitWords**](../src/Mulip.Desktop/Views/NoteText.cs#L81) — Boşluk, ardından geldiği kelimeyle kalır.

### [Views/PageEntrance.cs](../src/Mulip.Desktop/Views/PageEntrance.cs)

- [**Attach**](../src/Mulip.Desktop/Views/PageEntrance.cs#L40) — İçeriği değişince `host` denetimini girişle gösterir.
- [**Play**](../src/Mulip.Desktop/Views/PageEntrance.cs#L49) — Denetim aşağıdan hafifçe süzülerek belirir.
- [**Play**](../src/Mulip.Desktop/Views/PageEntrance.cs#L52) — Denetim, `from` kadar uzaktan yerine kayarak belirir.
- [**Return**](../src/Mulip.Desktop/Views/PageEntrance.cs#L83) — Bulunduğu yerden görünür hâline döner.
- [**Leave**](../src/Mulip.Desktop/Views/PageEntrance.cs#L91) — Girişin tersi: denetim solarak geldiği yöne süzülür. Gizlemek çağırana kalır; bkz. `Presence`.
- [**Reset**](../src/Mulip.Desktop/Views/PageEntrance.cs#L100) — Hareketi bırakır; denetim yerinde ve görünür olur.
- [**AddTransitions**](../src/Mulip.Desktop/Views/PageEntrance.cs#L108) — Geçişler zaten kuruluysa dokunulmaz; değiştirilirse süren hareket yarıda kesilir.

### [Views/ParticleField.cs](../src/Mulip.Desktop/Views/ParticleField.cs)

- [**Snapshot**](../src/Mulip.Desktop/Views/ParticleField.cs#L134) — Parçacıkların şu anki yeri ve görünümü.

### [Views/PictureInPictureWindow.axaml.cs](../src/Mulip.Desktop/Views/PictureInPictureWindow.axaml.cs)

- [**PlaceNear**](../src/Mulip.Desktop/Views/PictureInPictureWindow.axaml.cs#L16) — Verilen pencerenin bulunduğu ekranın sağ altında açılır.

### [Views/PlayerBarPanel.cs](../src/Mulip.Desktop/Views/PlayerBarPanel.cs)

- [**Plan**](../src/Mulip.Desktop/Views/PlayerBarPanel.cs#L53) — Yan genişlik: sağ düğmelerin istediği yer ile pencerenin dörtte biri arasında büyük olanı.

### [Views/PlayingIndicator.cs](../src/Mulip.Desktop/Views/PlayingIndicator.cs)

- [**public**](../src/Mulip.Desktop/Views/PlayingIndicator.cs#L70) — Yakın ve uzak dalganın o anki görünürlüğü (0–1); testler için.
- [**FollowSource**](../src/Mulip.Desktop/Views/PlayingIndicator.cs#L121) — Bu liste çalınıyor mu? Düğmeye sınıfı önce konur ki gösterge görünür olduğunda düğme de görünür olsun.
- [**Resume**](../src/Mulip.Desktop/Views/PlayingIndicator.cs#L163) — Gizli bekleyen sayfa yeniden gösterilince hareketi sürdürür.

### [Views/QueueRows.cs](../src/Mulip.Desktop/Views/QueueRows.cs)

- [**Show**](../src/Mulip.Desktop/Views/QueueRows.cs#L49) — Listeyi verilen satırlara getirir.
- [**Finish**](../src/Mulip.Desktop/Views/QueueRows.cs#L77) — Süren hareketi bekletmeden bitirir.
- [**VisibleRows**](../src/Mulip.Desktop/Views/QueueRows.cs#L91) — Görünen satırlar ve listenin üst kenarına uzaklıkları; süren hareket de sayılır.
- [**ShowLeaving**](../src/Mulip.Desktop/Views/QueueRows.cs#L102) — Giden satırların görüntüsü alınır; görüntü tam genişlikte sola kayarken solar.
- [**Cut**](../src/Mulip.Desktop/Views/QueueRows.cs#L151) — Görüntünün bir satırını ayrı resim yapar. `CroppedBitmap` kullanılmaz: ekran ölçeği %100 değilken satırı büyütülmüş çizer.
- [**KeepPlace**](../src/Mulip.Desktop/Views/QueueRows.cs#L163) — Liste baştaysa veya yeni ilk satır zaten görünüyorsa liste başta durur; önceki şarkıya dönünce o şarkı da görünür (23.12.2026). Kullanıcı aşağı kaydırdıysa baktığı satırlar yerinden oynamaz.
- [**Move**](../src/Mulip.Desktop/Views/QueueRows.cs#L190) — Kalan satırlar eski yerlerinden, gelenler soldan yerlerine kayar.
- [**Arrange**](../src/Mulip.Desktop/Views/QueueRows.cs#L232) — Satırları en az değişiklikle hedef sıraya koyar; seçim yerinde kalır.

### [Views/QueueView.axaml.cs](../src/Mulip.Desktop/Views/QueueView.axaml.cs)

- [**ShowRows**](../src/Mulip.Desktop/Views/QueueView.axaml.cs#L83) — Sürüklerken satırlar yerinde kalır; değişen sıra bırakınca gösterilir.
- [**OnTapped**](../src/Mulip.Desktop/Views/QueueView.axaml.cs#L95) — Tıklanan şarkıya geçer (karar: 22.12.2026). Çift tıklamanın ikinci basışı sayılmaz: satırlar kaydığı için imlecin altında artık başka bir şarkı vardır.
- [**OnDragMoved**](../src/Mulip.Desktop/Views/QueueView.axaml.cs#L119) — Sürüklerken satır taşınmaz; diğer satırlar yer açar (`RowShift`). Taşıma fare bırakılınca yapılır. Hedef, satırların asıl (kaymamış) yerine göre bulunur; yoksa kayan satır hedefi sürekli değiştirirdi.
- [**OnDragEnded**](../src/Mulip.Desktop/Views/QueueView.axaml.cs#L164) — Yalnız gerçekten sürükleme varsa biter: düz tıklama da buraya düşer. Yoksa tıklanan şarkıya geçerken fare bırakılınca satırların kayması yarıda silinirdi (22.12.2026, 10. madde).
- [**OnListKeyDown**](../src/Mulip.Desktop/Views/QueueView.axaml.cs#L181) — Enter çalar, Delete çıkarır, Ctrl + Shift + Yukarı/Aşağı sıralar.

### [Views/RelativeTime.cs](../src/Mulip.Desktop/Views/RelativeTime.cs)

- [**Describe**](../src/Mulip.Desktop/Views/RelativeTime.cs#L34) — Geçen süreyi okunur yazıya çevirir; `text` dildeki kalıbı verir. Bir dakikaya kadar saniye, bir saate kadar dakika, bir güne kadar saat, bir haftaya kadar gün yazar; daha eskiyse `null` döner ve tarih yazılır.

### [Views/RowFocus.cs](../src/Mulip.Desktop/Views/RowFocus.cs)

- [**Set**](../src/Mulip.Desktop/Views/RowFocus.cs#L17) — Satırı seçer, görünür yapar ve klavye odağını ona verir.
- [**Keep**](../src/Mulip.Desktop/Views/RowFocus.cs#L38) — Kitaplık yenilenince liste baştan kurulur, düzenleme kutusu açılınca liste kapanır; ikisinde de satırın odağı kaybolur ve oklar çalışmazdı. Odak bu listedeyse ve başka yere geçmediyse seçili satıra döner. Sayfa kaydırılmaz.
- [**MoveStep**](../src/Mulip.Desktop/Views/RowFocus.cs#L88) — Ctrl + Shift + ok (macOS'ta Cmd + Shift + ok) sıralanabilen listede öğeyi taşır.

### [Views/RowShift.cs](../src/Mulip.Desktop/Views/RowShift.cs)

- [**Show**](../src/Mulip.Desktop/Views/RowShift.cs#L22) — Sürüklenen `from` satırı `to` satırının yerine geçecekmiş gibi gösterir.
- [**Clear**](../src/Mulip.Desktop/Views/RowShift.cs#L42) — Satırları yerlerine döndürür; geri dönüş anında olur, çünkü taşıma hemen ardından (veya hemen öncesinde) yapılır. Liste taşırken satır kutularını yeniden kullanır; kayma, yedekte bekleyen kutularda da kalmasın diye hepsi temizlenir.

### [Views/SearchView.axaml.cs](../src/Mulip.Desktop/Views/SearchView.axaml.cs)

- [**OnSearchKeyDown**](../src/Mulip.Desktop/Views/SearchView.axaml.cs#L12) — Enter aramayı hatırlar, Esc kutuyu boşaltır.

### [Views/SettingsView.axaml.cs](../src/Mulip.Desktop/Views/SettingsView.axaml.cs)

- [**private**](../src/Mulip.Desktop/Views/SettingsView.axaml.cs#L26) — Tıklanan bölüm ve oraya gidince oluşan kaydırma yeri; sayfanın sonundaki kısa bölümler tepeye çıkamaz.
- [**ShowCurrent**](../src/Mulip.Desktop/Views/SettingsView.axaml.cs#L63) — Ekranın üst bölümündeki kartın adı vurgulanır.

### [Views/ShellView.axaml.cs](../src/Mulip.Desktop/Views/ShellView.axaml.cs)

- [**OnWindowKeyDown**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L118) — Hiçbir denetim seçili değilken tuşlar pencereye gider; kısayollar o zaman da çalışır.
- [**OnKeyDown**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L127) — Esc tam ekrandan çıkar; geri al, ara ve yardım kısayolları. Yazı alanları kendi tuşlarını önce kullanır.
- [**OnPreviewPointerPressed**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L172) — Farenin geri ve ileri tuşları, tarayıcıdaki gibi (özellik turu 2, 21. madde).
- [**OnPointerPressedAnywhere**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L186) — Boş bir yere tıklamak listelerdeki seçimi bırakır (1.1.1, 8. madde). Düğmeler, yazı alanları, satırlar, kaydırma çubukları, sütun başlığı ve oynatıcı çubuğu boş yer değildir. İçe aktarmada seçim düzenleme bölümünü belirlediği için korunur.
- [**OnNavigationKey**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L206) — Alt + Sol/Sağ (macOS'ta Cmd) ve klavyenin geri/ileri tuşları. macOS'ta Cmd + ok yazı alanının başına ve sonuna gider. Üstte bir kutu açıkken sayfa değişmez.
- [**OnPreviewKeyDown**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L230) — Boşluk her yerde yalnız oynatır/duraklatır (özellik turu 2, 10. madde): odaktaki düğmeye basmaz, düğmeler Enter ile çalışır. Yazı alanında boşluk yazılır; çoklu seçim yapılan içe aktarma listesinde satır seçer.
- [**UpdateFullScreen**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L309) — Video her zaman, müzik ise ayar açıkken bütün ekranı kaplar. Ayar kapalıyken oynatıcı pencerenin içinde açılır ve pencerenin durumu değişmez.
- [**FocusPlayButton**](../src/Mulip.Desktop/Views/ShellView.axaml.cs#L324) — Odak, ekrandaki karşılık gelen düğmeye geçer; klavye kullanan kişi yerini kaybetmez.

### [Views/ShellView.Shortcuts.cs](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs)

- [**AddMenuKey**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L36) — Sağ tık menüsünü menü tuşu gibi Shift + F10 da açar; Avalonia bunu her sistemde tanımlamaz.
- [**FullScreenShortcut**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L81) — Müzik tam ekrandayken tek tuşla çalışanlar.
- [**PlaybackShortcut**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L113) — Tam ekranda ve sayfalarda aynı olan müzik kısayolları.
- [**VideoShortcut**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L163) — Tam ekran video ve odak videodayken uygulama içi video.
- [**PageShortcut**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L188) — Sayfalar ve paneller arasında gezinme.
- [**OnWindowDeactivated**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L231) — Pencereden çıkınca tuşun bırakıldığı görülmez.
- [**VolumeOf**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L242) — On rakam sesi eşit böler: 0 sessiz, 9 yüzde 100.
- [**OpenMenu**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L268) — Tam ekranda Canvas ve uyku menüsü, açan harfle kapanır. Menü ayrı bir katmandadır; içindeyken basılan tuş ana pencereye ulaşmadığı için orada da dinlenir.
- [**ToggleFullScreenQueue**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L315) — Klavyeyle açılan kuyruğun ilk sıradaki şarkısı seçilir; kapanınca odak oynat düğmesine döner.
- [**FocusNextArea**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L339) — F6: menü, sayfa, sağ panel ve oynatıcı arasında gezer (Windows ve tarayıcılardaki gibi).
- [**FocusArea**](../src/Mulip.Desktop/Views/ShellView.Shortcuts.cs#L359) — Alanda liste varsa seçili (yoksa ilk) satırına, yoksa ilk denetime odaklanır.

### [Views/ShellWindow.axaml.cs](../src/Mulip.Desktop/Views/ShellWindow.axaml.cs)

- [**PlaySplash**](../src/Mulip.Desktop/Views/ShellWindow.axaml.cs#L88) — Giriş animasyonunu bütün pencerenin üstünde oynatır; hareket azaltma açıksa oynatmaz. Yalnız uygulama başlarken çağrılır: tepsiden geri gelen pencere zaten açıktır.
- [**OnTopPressed**](../src/Mulip.Desktop/Views/ShellWindow.axaml.cs#L138) — Üstteki boş alandan tutunca pencere taşınır, çift tıklayınca büyür veya eski boyuna döner. Düğme, liste ve yazı alanları basışı kendileri kullandığı için buraya gelmez.
- [**RefreshLayout**](../src/Mulip.Desktop/Views/ShellWindow.axaml.cs#L161) — Ölçek ve yazı boyutu aynı anda değişince (ör. hesap açılırken) Avalonia bazı yazıların yerini eski genişlikte bırakıyor ve yazı kesiliyor; bu yüzden yerleşim baştan hesaplanır.
- [**MoveFocusForDialog**](../src/Mulip.Desktop/Views/ShellWindow.axaml.cs#L171) — Kutu açılınca odağı içine, kapanınca önceki yerine taşır.

### [Views/SongColumnsPanel.cs](../src/Mulip.Desktop/Views/SongColumnsPanel.cs)

- [**FinishDrag**](../src/Mulip.Desktop/Views/SongColumnsPanel.cs#L258) — Sürüklemeyi bitirir. Çizgi hiç oynamadıysa bir şey kaydedilmez; gizli sütunlar eski kayıtlı genişliğini korur.
- [**DividerAt**](../src/Mulip.Desktop/Views/SongColumnsPanel.cs#L289) — Bu noktadaki çizginin sütunu; yoksa `null`.
- [**TextScale**](../src/Mulip.Desktop/Views/SongColumnsPanel.cs#L299) — Sabit sütunların yazı boyutuna göre büyüme oranı.

### [Views/SongListView.axaml.cs](../src/Mulip.Desktop/Views/SongListView.axaml.cs)

- [**Reveal**](../src/Mulip.Desktop/Views/SongListView.axaml.cs#L94) — İstenen satıra kaydırır. Görünüm ekranda değilse istek açılınca yerine getirilir.
- [**ApplySelection**](../src/Mulip.Desktop/Views/SongListView.axaml.cs#L121) — Liste yeniden kurulunca aynı şarkılar yeniden seçili gösterilir.
- [**OnColumnWidthsChanged**](../src/Mulip.Desktop/Views/SongListView.axaml.cs#L151) — Başlıktaki çizgi sürüklenirken genişlik anında uygulanır, bırakınca bütün listeler için kaydedilir.
- [**OnDoubleTapped**](../src/Mulip.Desktop/Views/SongListView.axaml.cs#L174) — Kapaktaki düğmeye art arda basmak çift tıklama sayılmaz; yoksa duraklatılan şarkı baştan başlardı.
- [**OnPreviewKeyDown**](../src/Mulip.Desktop/Views/SongListView.axaml.cs#L183) — Enter çalar, Shift + Enter sıradaki yapar, Ctrl + Enter kuyruğa ekler, F2 düzenler, Delete siler.

### [Views/SplashScreen.cs](../src/Mulip.Desktop/Views/SplashScreen.cs)

- [**Skip**](../src/Mulip.Desktop/Views/SplashScreen.cs#L58) — Beklemeden dağılma aşamasına geçer.
- [**Render**](../src/Mulip.Desktop/Views/SplashScreen.cs#L112) — Görüneni `SplashDrawing` çizer; buradaki saydam alan tıklamaların arkadaki ekrana geçmesini önler.
- [**Draw**](../src/Mulip.Desktop/Views/SplashScreen.cs#L134) — Logonun parçaları, ekranın gerçek çözünürlüğünde resme çevrilir; her karede yeniden çizilmez. Kenarlar tam piksele denk getirilir, böylece duran logoda resmin her pikseli ekranın bir pikselidir.
- [**WarmUp**](../src/Mulip.Desktop/Views/SplashScreen.cs#L303) — Ekran kartı bir şekli ilk çizişinde hazırlar ve bu sırada takılır; tam opak örtünün altındakini ise hiç çizmez. Logo dağılmadan önce kıpırdamadan dururken örtü gözle fark edilmeyecek kadar saydamlaşır, parçacıklar ve arkadaki ekran altında bir kez çizilir.
- [**CreateFlights**](../src/Mulip.Desktop/Views/SplashScreen.cs#L354) — Logonun üstünden çıkan parçacıklar bütün pencereye yayılır. Hedefleri bir ızgaranın gözlerindedir: her köşeye giden olur, hiçbir yerde yığılmaz. Arkadaki ekranın parçacıkları da aynı yerden çıkıp kendi yerlerine oturur.
- [**Smooth**](../src/Mulip.Desktop/Views/SplashScreen.cs#L410) — Yumuşak başlayıp yumuşak biter.

### [Views/TrayNoticeWindow.axaml.cs](../src/Mulip.Desktop/Views/TrayNoticeWindow.axaml.cs)

- [**PlaceIn**](../src/Mulip.Desktop/Views/TrayNoticeWindow.axaml.cs#L25) — Bildirimin sol üst köşesi. Tepsi, çalışma alanının dışında kalan çubuktadır: çubuk üstteyse (macOS, bazı Linux masaüstleri) sağ üst, değilse sağ alt köşe.

### [Views/VideoSurface.cs](../src/Mulip.Desktop/Views/VideoSurface.cs)

- [**MeasureOverride**](../src/Mulip.Desktop/Views/VideoSurface.cs#L72) — Videonun oranını korur; arka plan verilen alanı doldurur.
- [**Render**](../src/Mulip.Desktop/Views/VideoSurface.cs#L94) — Tıklama, boş görünen yüzeyde de algılanır.

### [Views/WindowButtons.axaml.cs](../src/Mulip.Desktop/Views/WindowButtons.axaml.cs)

- [**OnWindowMessage**](../src/Mulip.Desktop/Views/WindowButtons.axaml.cs#L64) — Pencerenin görünmez boyutlandırma kenarı (yaklaşık 8 piksel) düğmelerin üstünden geçer ve en köşedeki tıklamayı yutar. Windows "burası neresi?" diye sorduğunda düğmelerin tamamı düğme olarak bildirilir.
- [**ButtonAt**](../src/Mulip.Desktop/Views/WindowButtons.axaml.cs#L81) — Noktadaki düğme; üstünü başka bir şey (ör. giriş animasyonu) örtüyorsa boştur.

## Mulip.Application

_Uygulama mantığı (kütüphane, oynatma, hesaplar, içe aktarma)_

### [Accounts/AccountModel.cs](../src/Mulip.Application/Accounts/AccountModel.cs)

- [**Check**](../src/Mulip.Application/Accounts/AccountModel.cs#L145) — Belge 03 §2: yalnız uzunluk kuralı vardır; parola kırpılmaz veya dönüştürülmez.

### [Accounts/AccountService.cs](../src/Mulip.Application/Accounts/AccountService.cs)

- [**LoadAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L22) — Hesap listesini (kayıt defterini) okur, ardından önceki açılışta yarıda kalmış klasör silme işlerini tamamlar. Liste okunamazsa hata kaydedilir ve hesap işlemleri güvenli biçimde kapalı kalır.
- [**PrepareAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L45) — Alanları doğrular ve anahtarları üretir. Diske bir şey yazmaz.
- [**NewFolder**](../src/Mulip.Application/Accounts/AccountService.cs#L60) — Yedekten kurulacak hesabın klasörü.
- [**DraftOf**](../src/Mulip.Application/Accounts/AccountService.cs#L89) — Hesap, adı değiştirilmeden önce bu yan klasörde hazırlanır.
- [**CreatePlainAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L93) — Şifresiz hesabı alanlarını sınayıp kurar ve açar (Belge 01 §3.1, Aşama 13).
- [**RestorePlainAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L117) — Şifresiz yedeği yeni klasöre hesap olarak kurar. Klasör ve taslağı önce silinecekler listesine yazılır: kurulum yarıda kalırsa yarım klasör sonraki açılışta silinir. Tamamlanmış hesap (içinde `account.json` olan) bu yolla hiçbir zaman silinmez.
- [**ReadPlainAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L143) — Listedeki şifresiz hesabın açılmadan okunabilen bilgisi (ad, parola var mı, güvenlik sorusu).
- [**FindPhotoAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L158) — Hesap listesinde gösterilecek profil fotoğrafı. Şifreli hesabın fotoğrafı da şifrelidir ve hesap açılmadan okunamaz; kopyası dışarıda tutulmaz.
- [**OpenPlainAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L170) — Listedeki şifresiz hesabı açar; parolasız hesapta `password` boştur.
- [**ResetPlainPasswordAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L189) — Unutulan parolayı güvenlik sorusunun cevabıyla değiştirir; yeni parola boşsa parola kaldırılır.
- [**OpenAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L202) — Listedeki hesabı verilen sırla açar ve son açılan hesap olarak hatırlar.
- [**TryResumeAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L223) — Hesaptan kilitlemeden çıkıldıysa, hesap hatırlanıyorsa veya uygulama normal kapatılmışsa seçilen şifreli hesabı parola sormadan açar. Belirteç tek kullanımlıktır; başka bir hesabınsa harcanır ve o hesap da parola ister.
- [**TryResumePlainAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L243) — Hatırlanan parolalı şifresiz hesabı açar; hatırlanmıyorsa veya açılamıyorsa `null` ve parola gerekir.
- [**SetPasswordRememberedAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L268) — "Beni hatırla" seçimini uygular (Belge 03 §7, 1.1.2): seçilirse hesap bu bilgisayarda, uygulama veya bilgisayar kapansa da parola sormadan açılır. Kutunun işareti sonraki parola ekranı için kaydedilir.
- [**AsksBeforeLocking**](../src/Mulip.Application/Accounts/AccountService.cs#L282) — Hesap listesindeki kilit simgesi hesabı kilitlemeden önce sorar mı? Seçim hesaba özeldir (1.1.2).
- [**OpensWithoutPasswordAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L293) — Listedeki parolalı hesap şu an parola sormadan açılır mı?
- [**RequirePasswordAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L298) — Listedeki kilit simgesi: hesap hatırlansa da bir sonraki açılışta parola sorulur. "Beni hatırla" işareti korunur.
- [**SignOutAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L310) — Hesaptan kilitlemeden çıkar: Mulip açık kaldığı sürece listeden parola sorulmadan yeniden açılır. Anahtar yalnız bellekte tutulur; Mulip kapanınca, çökünce veya listedeki kilit simgesine basılınca yok olur (1.1.2).
- [**LockAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L325) — Hesabı kapatır; oturum belirteci bırakılmaz ve hesap hatırlanmıyorsa parola yeniden istenir.
- [**AddFolderAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L332) — Var olan hesap klasörünü listeye ekler. Klasörün kimliği doğrulanmadan eklenmez.
- [**RelocateAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L353) — Klasörü taşınmış hesabın yeni yerini kaydeder; başka hesabın klasörü kabul edilmez.
- [**RemoveFromListAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L367) — Hesabı yalnız listeden kaldırır; klasörüne ve verisine dokunmaz.
- [**MoveAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L382) — Hesabı başka bir yere taşır: kopyala, doğrula, aç, kayıt defterini tek yazmada çevir, en son eskisini sil. Kayıt defteri çevrilene kadar her hata ve kesinti eski klasörü geçerli bırakır.
- [**CheckTarget**](../src/Mulip.Application/Accounts/AccountService.cs#L393) — Taşıma başlamadan sınanabilen hatalar.
- [**PrepareRenewalAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L403) — Ana şifreleme anahtarını yenilemeye hazırlar: iki parolayı sınar, yeni anahtarları bellekte üretir; diske yazmaz.
- [**RenewKeyAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L407) — Hesabı yeni ana anahtarla yeniden şifreler. Eski klasörün yanına yazılır ve `MoveAsync` gibi etkinleşir.
- [**DeleteAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L427) — Hesabı kapatır ve bu bilgisayardan siler. Kayıt defterine yazıldığı anda silinmiştir; dosyaları silmek yarıda kalırsa sonraki açılışta tamamlanır.
- [**RememberAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L443) — Hesabın güncel adını ve son açılışını kayıt defterine yazar.
- [**UpdateAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L466) — Hesabın kayıttaki bir seçimini değiştirir. Yazılamazsa seçim bu oturumda geçerlidir.
- [**FinishRemovalsAsync**](../src/Mulip.Application/Accounts/AccountService.cs#L555) — Yarıda kalan silmeleri tamamlar. Hesabın yeni klasörü görülmeden eski klasörü silinmez.

### [Accounts/IAccountVaults.cs](../src/Mulip.Application/Accounts/IAccountVaults.cs)

- [**UpdateProfileAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L49) — Hesap adını ve açıklamasını değiştirir; ad boş olamaz.
- [**RememberForNextStart**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L58) — Normal kapanışta çağrılır. Şifreli hesap bir sonraki açılış için tek kullanımlık belirteç bırakır; şifresiz hesapta bir şey yapılmaz.
- [**VerifyAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L70) — Sırrın bu hesabı açıp açmadığı; hesapta bir şey değiştirmez.
- [**PrepareRecoveryKeyAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L76) — Yeni anahtarı üretir ve dener; eski anahtar etkinleştirmeye kadar geçerli kalır.
- [**ActivateRecoveryKeyAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L79) — Hazırlanan yeni kurtarma anahtarını geçerli yapar; bu andan sonra eski kurtarma anahtarı hesabı açamaz.
- [**RevokeDeviceAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L82) — Güvenilen bir bilgisayarı iptal eder. O bilgisayar bir sonraki açılışta parola ister; kayıt geçmiş için listede kalır.
- [**PrepareAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L91) — Yeni hesabın anahtarlarını bellekte üretir; kurtarma anahtarı kullanıcıya gösterilene kadar diske bir şey yazılmaz.
- [**OpenAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L98) — Hesabı parola, yedekleme parolası veya kurtarma anahtarıyla açar. Sır yanlışsa hesap açılmaz ve hata döner.
- [**TryResumeAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L101) — Oturum belirtecini tüketir; geçerli değilse `null` döner ve parola gerekir.
- [**Remember**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L108) — Hesabı bu bilgisayarda parola sormadan açacak sırrı güvenli depoya yazar (Belge 03 §7, 1.1.2).
- [**OpenRememberedAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L111) — Hatırlanan hesabı açar; sır yoksa, hesaba uymuyorsa veya cihazın yetkisi kaldırıldıysa `null`.
- [**KeepUnlocked**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L114) — Hesaptan kilitlemeden çıkılırken anahtarı, Mulip açık kaldığı sürece yalnız bellekte tutar (Belge 03 §7, 1.1.2).
- [**OpenUnlockedAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L117) — Kilidi açık bırakılan hesabı açar; bellekteki anahtar harcanır. Kilitliyse `null`.
- [**OpensWithoutPassword**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L120) — Kilidi açık bırakıldığı, hatırlandığı veya uygulama normal kapatıldığı için hesap şu an parolasız açılır mı?
- [**RequirePassword**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L124) — Hesabın bellekteki anahtarını, hatırlanan sırrını (şifresiz hesap dahil) ve bekleyen belirtecini siler.
- [**ForgetSession**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L127) — Bekleyen oturum belirtecini geçersiz kılar.
- [**ForgetDevice**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L130) — Silinen hesabın bu bilgisayardaki cihaz anahtarını ve hatırlanan sırrını siler.
- [**CopyAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L133) — Hesabın doğrulanmış kopyasını yeni klasöre yazar ve açar. Verilen oturum ve klasörü değişmez.
- [**PrepareRenewalAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L137) — İki parolayı sınar, yeni ana anahtarı ve kurtarma anahtarını üretir. Diske yazmaz.
- [**RenewAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L140) — `CopyAsync` gibidir; kopya yeni ana anahtarla şifrelenir.
- [**RemoveFolderAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L144) — Klasördeki yalnız Mulip'e ait dosyaları siler. Klasör başka bir hesabınsa dokunmaz.
- [**LoadAsync**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L150) — Kayıt defteri bozuksa kopyası saklanır ve varsayılan klasördeki hesaplardan yeniden kurulur.
- [**FolderForNewAccount**](../src/Mulip.Application/Accounts/IAccountVaults.cs#L157) — Yeni hesap için klasör; `parentFolder` boşsa uygulamanın veri klasöründe.

### [Accounts/IPlainAccounts.cs](../src/Mulip.Application/Accounts/IPlainAccounts.cs)

- [**NormalizeAnswer**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L22) — Cevap sınanmadan önce: Unicode biçimi birleştirilir, baştaki/sondaki boşluk atılır, aradaki boşluklar teke iner ve Türkçe kurala göre küçük harfe çevrilir. Böylece " Ankara " ile "ankara", "İzmir" ile "izmir" aynı sayılır.
- [**Check**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L27) — Parola varsa kural, soru ve cevap sınanır; parolasız kilit her zaman geçerlidir.
- [**SetPasswordAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L55) — Parola koyar veya değiştirir; parola varken önce eskisi sınanır.
- [**RemovePasswordAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L58) — Parolayı ve güvenlik sorusunu kaldırır.
- [**VerifyAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L61) — Parolayı doğrular; hesapta bir şey değiştirmez. Parolasız hesapta her zaman başarılıdır.
- [**ReadCardAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L67) — Klasördeki şifresiz hesabı açmadan tanır; şifresiz hesap değilse `NotAnAccount`.
- [**Remember**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L70) — Parolalı hesabın bu bilgisayarda parola sormadan açılacağını güvenli depoya yazar; parola değişince geçersizdir.
- [**KeepUnlocked**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L73) — Hesaptan kilitlemeden çıkıldı: Mulip açık kaldığı sürece parola sorulmaz. Parola değişince geçersizdir.
- [**ForgetUnlocked**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L76) — `KeepUnlocked` kaydını siler.
- [**OpensWithoutPasswordAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L79) — Parolalı hesap hatırlandığı veya kilidi açık bırakıldığı için şu an parolasız açılır mı?
- [**OpenRememberedAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L82) — Hatırlanan veya kilidi açık bırakılan hesabı açar; ikisi de değilse `WrongCredential`.
- [**ArtworkOf**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L85) — Hesap açılmadan profil fotoğrafını okumak için görsel klasörü.
- [**CreateAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L88) — Boş klasörde yeni şifresiz hesap kurar ve açar.
- [**ResetPasswordAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L94) — Güvenlik sorusunun cevabıyla yeni parola koyar; `newPassword` boşsa parola kaldırılır.
- [**CopyAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L97) — Hesabın doğrulanmış kopyasını yeni klasöre yazar ve açar. Verilen hesap ve klasörü değişmez.
- [**RemoveFolderAsync**](../src/Mulip.Application/Accounts/IPlainAccounts.cs#L101) — Klasördeki yalnız Mulip'e ait dosyaları siler. Klasör başka bir hesabınsa dokunmaz.

### [Backup/AccountMerge.cs](../src/Mulip.Application/Backup/AccountMerge.cs)

- [**MergeHistory**](../src/Mulip.Application/Backup/AccountMerge.cs#L74) — Olaylar değişmez; yalnız eklenir. Birinde silinen olay diğerinden geri gelmez.
- [**TakesOther**](../src/Mulip.Application/Backup/AccountMerge.cs#L212) — Zamanı bilinmeyen değer, zamanı bilinenden eskidir. İkisi de bilinmiyorsa veya eşitse hangisinin yeni olduğu tahmin edilmez: buradaki kalır ve bildirilir.

### [Backup/IAccountBackups.cs](../src/Mulip.Application/Backup/IAccountBackups.cs)

- [**CreateAsync**](../src/Mulip.Application/Backup/IAccountBackups.cs#L105) — Yedeği yazar, yeniden açıp doğrular ve ancak ondan sonra seçilen adı verir.
- [**OpenAsync**](../src/Mulip.Application/Backup/IAccountBackups.cs#L109) — Yedeği açar ve bütün dosyalarını denetler. Yedek dosyası değiştirilmez.
- [**PrepareMergeAsync**](../src/Mulip.Application/Backup/IAccountBackups.cs#L113) — Birleştirmenin sonucunu hesaplar; hesaba yazmaz.
- [**ApplyMergeAsync**](../src/Mulip.Application/Backup/IAccountBackups.cs#L117) — Hazırlanan birleştirmeyi bölünmez olarak uygular. Hata veya iptalde hesap önceki hâlinde kalır.
- [**PrepareRestoreAsync**](../src/Mulip.Application/Backup/IAccountBackups.cs#L121) — Yedekten kurulacak hesabın anahtarlarını hazırlar; diske yazmaz. Hesap `CreateAsync` ile oluşur.

### [Backup/IPlainBackups.cs](../src/Mulip.Application/Backup/IPlainBackups.cs)

- [**CreateAsync**](../src/Mulip.Application/Backup/IPlainBackups.cs#L29) — Yedeği yazar, yeniden açıp doğrular ve ancak ondan sonra seçilen adı verir.
- [**OpenAsync**](../src/Mulip.Application/Backup/IPlainBackups.cs#L33) — Yedeği açar ve bütün dosyalarını özetleriyle denetler. Yedek dosyası değiştirilmez.
- [**PrepareMergeAsync**](../src/Mulip.Application/Backup/IPlainBackups.cs#L37) — Birleştirmenin sonucunu hesaplar; hesaba yazmaz. Yalnız aynı hesabın yedeği birleştirilir.
- [**ApplyMergeAsync**](../src/Mulip.Application/Backup/IPlainBackups.cs#L41) — Hazırlanan birleştirmeyi bölünmez olarak uygular. Hata veya iptalde hesap önceki hâlinde kalır.
- [**RestoreAsync**](../src/Mulip.Application/Backup/IPlainBackups.cs#L45) — Yedeği verilen klasöre hesap olarak kurar ve açar. Klasör yoksa oluşturulur; hata olursa yarım klasör silinir.

### [Backup/LibraryMerge.cs](../src/Mulip.Application/Backup/LibraryMerge.cs)

- [**Decide**](../src/Mulip.Application/Backup/LibraryMerge.cs#L116) — Kaydın kütüphanede mi, çöpte mi kalacağı. İkisinde de yoksa kalıcı silinmiştir.
- [**Relations**](../src/Mulip.Application/Backup/LibraryMerge.cs#L186) — Çöp Kutusu'na girmeyen kayıtlar: yalnız silme izi ve değişme zamanı belirler.

### [Backup/LibraryMerge.Result.cs](../src/Mulip.Application/Backup/LibraryMerge.Result.cs)

- [**Unique**](../src/Mulip.Application/Backup/LibraryMerge.Result.cs#L32) — Aynı anlamdaki bağlardan yenisini bırakır. Kaldırılanın izi yazılır; aynı yedek yeniden birleştirilirse dönmez.
- [**LimitVersions**](../src/Mulip.Application/Backup/LibraryMerge.Result.cs#L70) — Üçten fazla Canvas olursa en yeniler kalır, diğerleri Çöp Kutusu'na gider. Her şarkıda tek söz ve tek Canvas etkindir.
- [**KeepReplacedCovers**](../src/Mulip.Application/Backup/LibraryMerge.Result.cs#L98) — Yedekteki kayıt kazanınca buradaki kapak kaybolmaz, Çöp Kutusu'na gider.
- [**FixPositions**](../src/Mulip.Application/Backup/LibraryMerge.Result.cs#L114) — İki kopyada ayrı ayrı eklenenler aynı sıraya düşerse yan yana dizilir.
- [**OrderedTombstones**](../src/Mulip.Application/Backup/LibraryMerge.Result.cs#L160) — Değişen iz yoksa liste sırası korunur; aynı yedeği yeniden birleştirmek dosyayı değiştirmez.

### [Backup/LibraryMerge.Trash.cs](../src/Mulip.Application/Backup/LibraryMerge.Trash.cs)

- [**SongIn**](../src/Mulip.Application/Backup/LibraryMerge.Trash.cs#L9) — Kaydın bir kopyadaki hâli: çöpteyse öğesi, kütüphanedeyse çöpe taşınmış gibi bağlarıyla.
- [**static**](../src/Mulip.Application/Backup/LibraryMerge.Trash.cs#L169) — Son silinen öğe esastır; eşitse buradaki.

### [Backup/MergeNotes.cs](../src/Mulip.Application/Backup/MergeNotes.cs)

- [**Newer**](../src/Mulip.Application/Backup/MergeNotes.cs#L21) — Yeni olan bütün kayıt kazanır; zaman eşit ama içerik farklıysa buradaki kalır ve bildirilir (Belge 03 §14).
- [**Count**](../src/Mulip.Application/Backup/MergeNotes.cs#L34) — Kütüphane dışındaki listeler için satır üretir.

### [Demo/DemoExtras.cs](../src/Mulip.Application/Demo/DemoExtras.cs)

- [**AddAsync**](../src/Mulip.Application/Demo/DemoExtras.cs#L56) — Yazılamazsa (disk dolu) yazılanlar silinir ve kütüphane olduğu gibi döner; demo yine açılır.

### [Demo/DemoSeed.cs](../src/Mulip.Application/Demo/DemoSeed.cs)

- [**Organize**](../src/Mulip.Application/Demo/DemoSeed.cs#L70) — Albüm, liste, favori ve profil örnekleri; uygulamanın kendi kurallarıyla kurulur.

### [Demo/DemoWorkspaceService.cs](../src/Mulip.Application/Demo/DemoWorkspaceService.cs)

- [**SeedAsync**](../src/Mulip.Application/Demo/DemoWorkspaceService.cs#L52) — Önce melodiler, sonra onları gösteren kayıtlar yazılır; kütüphanede dosyası olmayan şarkı oluşmaz.
- [**SeedListeningAsync**](../src/Mulip.Application/Demo/DemoWorkspaceService.cs#L71) — Eski geçmiş, silinen kütüphanenin şarkılarına ait olduğu için örnekle değiştirilir.
- [**EnsureDemo**](../src/Mulip.Application/Demo/DemoWorkspaceService.cs#L135) — Son savunma: örnek veri hiçbir koşulda gerçek hesaba yazılamaz.

### [Diagnostics/ErrorReports.cs](../src/Mulip.Application/Diagnostics/ErrorReports.cs)

- [**Read**](../src/Mulip.Application/Diagnostics/ErrorReports.cs#L18) — En yeni kayıt başta. Dosya okunamıyorsa boştur.
- [**Write**](../src/Mulip.Application/Diagnostics/ErrorReports.cs#L21) — Hiçbir durumda hata fırlatmaz; her iş parçacığından çağrılabilir.

### [Export/ExportNames.cs](../src/Mulip.Application/Export/ExportNames.cs)

- [**Clean**](../src/Mulip.Application/Export/ExportNames.cs#L18) — Geçersiz karakterleri çıkarır; Türkçe harfler kalır.
- [**Unique**](../src/Mulip.Application/Export/ExportNames.cs#L37) — Aynı klasörde ikinci kez geçen ada `(1)`, `(2)` ekler. Büyük ve küçük harf aynı dosya sayılır.

### [Export/MusicExportModel.cs](../src/Mulip.Application/Export/MusicExportModel.cs)

- [**ExportAsync**](../src/Mulip.Application/Export/MusicExportModel.cs#L76) — Mulip'in kopyasını istenen biçime çevirir ve etiketleri yazar. Kaynak dosya değişmez.

### [Export/MusicExportService.cs](../src/Mulip.Application/Export/MusicExportService.cs)

- [**NameOf**](../src/Mulip.Application/Export/MusicExportService.cs#L29) — Tek şarkının önerilen dosya adı (uzantısız).
- [**Stop**](../src/Mulip.Application/Export/MusicExportService.cs#L32) — Uygulama kapanırken süren işi durdurur ve geçici dosyaların silinmesini bekler.
- [**ConvertAsync**](../src/Mulip.Application/Export/MusicExportService.cs#L186) — Tek şarkının hatası diğerlerini durdurmaz; yalnız iptal ve dolu disk bütün işi bitirir.
- [**ReadArtwork**](../src/Mulip.Application/Export/MusicExportService.cs#L243) — Kapağı okunamayan şarkı kapaksız aktarılır.
- [**DeleteAsync**](../src/Mulip.Application/Export/MusicExportService.cs#L284) — Silinemeyen dosyanın adı geçici olduğu için bitmiş dosya sanılmaz.

### [Import/ImportScanner.cs](../src/Mulip.Application/Import/ImportScanner.cs)

- [**FilesIn**](../src/Mulip.Application/Import/ImportScanner.cs#L119) — Klasör düzenini korur: önce klasörün kendi dosyaları, sonra alt klasörler; ikisi de alfabetik.
- [**EstimateArchive**](../src/Mulip.Application/Import/ImportScanner.cs#L181) — MP3 ve AAC olduğu gibi kalır; FLAC'ın boyutu içeriğe bağlıdır. Bu yalnız yer ayırmak ve kullanıcıyı uyarmak için bir tahmindir.

### [Import/ImportService.cs](../src/Mulip.Application/Import/ImportService.cs)

- [**Dispose**](../src/Mulip.Application/Import/ImportService.cs#L84) — Uygulama kapanırken süren dönüştürmeler kesilir; oturum yarım kaldığı yerden devam edebilir.
- [**DisposeAsync**](../src/Mulip.Application/Import/ImportService.cs#L87) — Keser ve son kaydın bitmesini bekler; alan hemen yeniden açılırsa iki kayıt çakışmaz.
- [**LoadAsync**](../src/Mulip.Application/Import/ImportService.cs#L94) — Kütüphane yüklendikten sonra çağrılır; yarım kalan oturumu bulur ve artıklarını temizler.
- [**StartAsync**](../src/Mulip.Application/Import/ImportService.cs#L134) — Onaylanan dosyalarla oturumu başlatır. İşlem arka planda sürer.
- [**Resume**](../src/Mulip.Application/Import/ImportService.cs#L171) — Kaldığı yerden devam eder.
- [**RetryFailedAsync**](../src/Mulip.Application/Import/ImportService.cs#L180) — Başarısız dosyaları yeniden sıraya alır.
- [**RollBackAsync**](../src/Mulip.Application/Import/ImportService.cs#L199) — Oturumun eklediği her şeyi kaldırır. Kaynak dosyalara dokunmaz.
- [**FinishWithImportedAsync**](../src/Mulip.Application/Import/ImportService.cs#L218) — Aktarılanları korur, bekleyenlerden vazgeçer ve sonucu gösterir.
- [**CloseAsync**](../src/Mulip.Application/Import/ImportService.cs#L239) — Sonuç ekranını kapatır; yeni içe aktarma başlatılabilir.
- [**NextItem**](../src/Mulip.Application/Import/ImportService.cs#L306) — Sıradaki dosyayı seçer ve aynı anda "sürüyor" olarak işaretler; iki iş aynı dosyayı alamaz.
- [**SaveAsync**](../src/Mulip.Application/Import/ImportService.cs#L360) — Dosyaları yerine taşır ve kaydı yazar. Kayıt yazılamazsa taşınan dosyalar geri silinir.
- [**PrepareArtworkAsync**](../src/Mulip.Application/Import/ImportService.cs#L485) — Kapak hatası şarkıyı durdurmaz; varsayılan görsel kullanılır.
- [**UpdateAlbumGainsAsync**](../src/Mulip.Application/Import/ImportService.cs#L500) — Oturumda değişen albümlerin ortak ses düzeyini bütün parçalarıyla yeniden ölçer.
- [**Refresh**](../src/Mulip.Application/Import/ImportService.cs#L533) — Kullanıcı dosyayı düzelttiyse yeniden denemede güncel hâli kabul edilir.
- [**DeleteLeftovers**](../src/Mulip.Application/Import/ImportService.cs#L545) — Oturumun planladığı ama kütüphaneye girmemiş dosyaları siler; başka dosyaya dokunmaz.
- [**TrySaveSessionAsync**](../src/Mulip.Application/Import/ImportService.cs#L586) — Yazılamayan oturum içe aktarmayı durdurmaz: çökme sonrası doğru durum kütüphaneden çıkarılır.
- [**Mutate**](../src/Mulip.Application/Import/ImportService.cs#L611) — İki iş aynı anda biterse birinin sonucu diğerini ezmez.

### [Import/MediaContracts.cs](../src/Mulip.Application/Import/MediaContracts.cs)

- [**ConvertAsync**](../src/Mulip.Application/Import/MediaContracts.cs#L77) — Kaynağın etiketsiz kopyasını oluşturur ve baştan sona çözerek doğrular: MP3 ve AAC olduğu gibi kalır, diğerleri FLAC olur. Kaynağa yazmaz.
- [**AnalyzeAsync**](../src/Mulip.Application/Import/MediaContracts.cs#L89) — Tek dosya için Track Gain, birden çok dosya için Album Gain.
- [**ToJpeg**](../src/Mulip.Application/Import/MediaContracts.cs#L96) — Görseli JPG'ye dönüştürür: kalite 92, aynı çözünürlük, EXIF'siz, saydamlık siyah.
- [**PublicPathOf**](../src/Mulip.Application/Import/MediaContracts.cs#L124) — İşletim sisteminin okuyabileceği dosya yolu; şifreli dosyada `null`.
- [**CreateWork**](../src/Mulip.Application/Import/MediaContracts.cs#L141) — Dönüştürme için yeni bir geçici içerik.
- [**Commit**](../src/Mulip.Application/Import/MediaContracts.cs#L146) — Hazır içeriği kalıcı yerine koyar. Büyük dosyada uzun sürebilir; arayüz iş parçacığından çağrılmaz.
- [**OpenAudio**](../src/Mulip.Application/Import/MediaContracts.cs#L153) — Müziği ileri sarılabilir akış olarak açar.
- [**ClearWorkFiles**](../src/Mulip.Application/Import/MediaContracts.cs#L161) — Önceki çalışmadan kalan geçici dosyaları siler.

### [Import/MediaInput.cs](../src/Mulip.Application/Import/MediaInput.cs)

- [**Open**](../src/Mulip.Application/Import/MediaInput.cs#L44) — İleri sarılabilir yeni bir akış; çağıran kapatır.
- [**Write**](../src/Mulip.Application/Import/MediaInput.cs#L58) — Akışın tamamını yazar; önceki içerik gider.
- [**Patch**](../src/Mulip.Application/Import/MediaInput.cs#L61) — Yazılmış içeriğin küçük bir bölümünü değiştirir (ör. sonradan belli olan süre).

### [Integrity/IntegrityModel.cs](../src/Mulip.Application/Integrity/IntegrityModel.cs)

- [**NeedsAttention**](../src/Mulip.Application/Integrity/IntegrityModel.cs#L59) — Tanınmayan veya sahipsiz dosya zararsızdır, eksik kapak yerine varsayılan görsel gösterilir. Bildirilirler ama çözülmesi gereken bir sorun sayılmazlar.
- [**TakeStartupFindings**](../src/Mulip.Application/Integrity/IntegrityModel.cs#L95) — Açılışta yapılan hafif kontrolün bulguları. Okununca temizlenir.
- [**MeasureAsync**](../src/Mulip.Application/Integrity/IntegrityModel.cs#L103) — Mulip'in bu alana yazdığı dosyaların boyutunu türlerine göre toplar.
- [**LoadAsync**](../src/Mulip.Application/Integrity/IntegrityModel.cs#L109) — Kayıt yoksa veya okunamıyorsa boş geçmiş döner.

### [Integrity/IntegrityService.cs](../src/Mulip.Application/Integrity/IntegrityService.cs)

- [**StartAsync**](../src/Mulip.Application/Integrity/IntegrityService.cs#L27) — Kütüphane yüklendikten sonra çağrılır: açılış bulgularını kaydeder, zamanı geldiyse tam kontrol yapar.
- [**StopAsync**](../src/Mulip.Application/Integrity/IntegrityService.cs#L53) — Süren kontrolü durdurur ve bitmesini bekler. Yedekleme veya birleştirme sırasında yapılan kontrol, hazırlanan dosyaları sorun sanabilirdi. Hesap yeniden açılınca kontrol baştan yapılır.

### [Library/AlbumGainService.cs](../src/Mulip.Application/Library/AlbumGainService.cs)

- [**Stop**](../src/Mulip.Application/Library/AlbumGainService.cs#L40) — Uygulama kapanırken: yeni ölçüm başlamaz, süren ölçüm kesilir.

### [Library/ArtworkService.cs](../src/Mulip.Application/Library/ArtworkService.cs)

- [**ApplyAsync**](../src/Mulip.Application/Library/ArtworkService.cs#L38) — Görseli kaydeder ve onu kullanan kütüphane işlemini çalıştırır. İşlem başarısızsa görsel geri silinir; sahipsiz dosya kalmaz.

### [Library/ILibraryRepository.cs](../src/Mulip.Application/Library/ILibraryRepository.cs)

- [**LoadPreviousAsync**](../src/Mulip.Application/Library/ILibraryRepository.cs#L31) — Son kayıttan bir önceki sağlam sürüm; yoksa `null`.
- [**ReplaceCorruptAsync**](../src/Mulip.Application/Library/ILibraryRepository.cs#L34) — Bozuk dosyanın kopyasını sakladıktan sonra yerine verilen kütüphaneyi yazar.

### [Library/LibraryHistory.cs](../src/Mulip.Application/Library/LibraryHistory.cs)

- [**Files**](../src/Mulip.Application/Library/LibraryHistory.cs#L61) — Geri alma için saklanması gereken dosyalar.
- [**Apply**](../src/Mulip.Application/Library/LibraryHistory.cs#L104) — `from` → `to` farkını `current` üzerine uygular. Aradaki ilgisiz değişiklikler (ör. içe aktarılan şarkılar) korunur.
- [**WithTombstones**](../src/Mulip.Application/Library/LibraryHistory.cs#L137) — Artık ne kütüphanede ne de çöpte bulunan her kayıt ve bağ için iz bırakır; geri gelen kaydın izini kaldırır.

### [Library/LibraryIndex.cs](../src/Mulip.Application/Library/LibraryIndex.cs)

- [**TracksOfAlbum**](../src/Mulip.Application/Library/LibraryIndex.cs#L89) — Disk ve parça numarası sırasıyla.
- [**TracksOfPlaylist**](../src/Mulip.Application/Library/LibraryIndex.cs#L92) — Listenin özel sırasıyla.
- [**ActiveLyricsOf**](../src/Mulip.Application/Library/LibraryIndex.cs#L99) — Gösterilen sürüm; kullanıcı seçmediyse ilki.
- [**ArtistsOfAlbum**](../src/Mulip.Application/Library/LibraryIndex.cs#L127) — Albümdeki birincil ve konuk sanatçıların birleşimi, parça sırasıyla.
- [**ReleaseDateOfAlbum**](../src/Mulip.Application/Library/LibraryIndex.cs#L138) — Albümdeki tarihli şarkıların en yenisi (Belge 01 §8.2).
- [**FirstReleaseOfArtist**](../src/Mulip.Application/Library/LibraryIndex.cs#L142) — Birincil veya konuk olduğu tarihli şarkıların en eskisi (Belge 01 §8.1).

### [Library/LibraryQueries.cs](../src/Mulip.Application/Library/LibraryQueries.cs)

- [**FindSongs**](../src/Mulip.Application/Library/LibraryQueries.cs#L62) — Aramada önce adı tam eşleşen, sonra baştan eşleşen, sonra adında geçen şarkılar gelir; en sonda adı değil sanatçısı, konuk sanatçısı veya albümü eşleşen şarkılar. Bunların içinde ve arama yokken seçilen sıra geçerlidir. Varsayılan, en yeni eklenen şarkının üstte olmasıdır.
- [**Sort**](../src/Mulip.Application/Library/LibraryQueries.cs#L80) — Eşit kalan şarkılarda en yeni eklenen üsttedir.
- [**ArtistsWithSongs**](../src/Mulip.Application/Library/LibraryQueries.cs#L112) — Birincil sanatçısı olduğu şarkı sayısıyla, ada göre sıralı.
- [**FindArtistsByName**](../src/Mulip.Application/Library/LibraryQueries.cs#L124) — Boş ad ve "Unknown Artist" her zaman korumalı profili bulur.
- [**FindGenre**](../src/Mulip.Application/Library/LibraryQueries.cs#L136) — Türü Türkçe veya İngilizce adıyla bulur; `hip-hop` ile `Hip Hop` aynıdır.
- [**MatchGenre**](../src/Mulip.Application/Library/LibraryQueries.cs#L148) — Müzik dosyasındaki tür adını kütüphanedeki türe bağlar. Aynı adlı tür yoksa yerleşik türlerin başka adlarına da bakılır: `Hip-Hop/Rap` Hip Hop, `Soundtracks` Film Müziği olur. Kullanıcının elle yazdığı ad böyle değiştirilmez.
- [**ArtistOf**](../src/Mulip.Application/Library/LibraryQueries.cs#L153) — Çöpteki şarkının sanatçısı; profil artık yoksa Unknown Artist.
- [**NameContains**](../src/Mulip.Application/Library/LibraryQueries.cs#L160) — Adda aranan metin geçiyor mu? Boş arama her şeyle eşleşir.
- [**SearchRank**](../src/Mulip.Application/Library/LibraryQueries.cs#L195) — Şarkı adındaki eşleşme 0–2; ad değil de sanatçı veya albüm eşleşiyorsa 3; hiçbiri değilse boş.

### [Library/LibraryRepair.cs](../src/Mulip.Application/Library/LibraryRepair.cs)

- [**MergeGenres**](../src/Mulip.Application/Library/LibraryRepair.cs#L69) — Yerleşik türleri ekler; aynı adlı özel türün bağlarını yerleşik olana taşır.

### [Library/LibraryService.cs](../src/Mulip.Application/Library/LibraryService.cs)

- [**Dispose**](../src/Mulip.Application/Library/LibraryService.cs#L120) — Hesap kapanınca çözülmüş kayıtlar bellekte tutulmaz.
- [**LoadAsync**](../src/Mulip.Application/Library/LibraryService.cs#L135) — Kütüphane dosyasını okur ve servisi kullanıma hazırlar. Dosya bozuksa servis "bozuk" durumda açılır ve kurtarma için önceki geçerli sürüm de okunur; hiçbir şey sessizce silinmez. Sanatçısı kaybolmuş şarkılar Unknown Artist'e bağlanır, saklama süresi dolan çöp kutusu öğeleri kalıcı silinir. Örnek: açılışta bir kez çağrılır; dönen rapordaki sayılar kullanıcıya bildirim olarak gösterilir.
- [**ReplaceAllAsync**](../src/Mulip.Application/Library/LibraryService.cs#L173) — Bütün kütüphaneyi değiştirir. Dosya bozuksa önce onun kopyası saklanır. Geri alınamaz.
- [**RestorePreviousVersionAsync**](../src/Mulip.Application/Library/LibraryService.cs#L208) — Bozuk dosya yerine, kurtarma için saklanan önceki geçerli sürümü kütüphane yapar. Önceki sürüm yoksa NotFound döner.
- [**UndoAsync**](../src/Mulip.Application/Library/LibraryService.cs#L213) — Son işlemi geri alır; arada içe aktarılan şarkılar gibi ilgisiz değişiklikler korunur.
- [**RedoAsync**](../src/Mulip.Application/Library/LibraryService.cs#L216) — Geri alınan son işlemi yeniden uygular; arada yapılan ilgisiz değişiklikler korunur.
- [**AddOutsideStepAsync**](../src/Mulip.Application/Library/LibraryService.cs#L222) — Kütüphane dosyasının dışında yapılmış bir işlemi geri alma sırasına ekler; böylece Ctrl+Z bütün işlemleri yapılış sırasıyla geri alır. Örnek: dinleme geçmişinden silme.
- [**ChangeAsync**](../src/Mulip.Application/Library/LibraryService.cs#L291) — Geri alınabilen işlem.
- [**LogAsync**](../src/Mulip.Application/Library/LibraryService.cs#L360) — Kütüphane kaydını değiştirmeyen veya birçok kayıttan oluşan işi işlem geçmişine yazar.
- [**DeleteUnusedFiles**](../src/Mulip.Application/Library/LibraryService.cs#L384) — Kayıttan çıkan dosyaları siler. Yalnız kayıt diske yazıldıktan sonra çağrılır. Geri alınabilecek işlemlerin görsel, söz ve videoları bekletilir. Silinemeyen dosya bütünlük kontrolünde "sahipsiz" olarak bildirilir.

### [Library/LibraryService.Import.cs](../src/Mulip.Application/Library/LibraryService.Import.cs)

- [**RemoveImportedAsync**](../src/Mulip.Application/Library/LibraryService.Import.cs#L162) — Oturumu geri alır: eklediği şarkıları, kopyalarını ve başka yerde kullanılmayan profillerini kaldırır.

### [Library/LibraryService.Media.cs](../src/Mulip.Application/Library/LibraryService.Media.cs)

- [**SetActiveLyricsAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L29) — Şarkının söz sürümlerinden birini etkin yapar; oynatıcı ve söz görünümü bu sürümü gösterir.
- [**TrashLyricsAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L35) — Söz sürümünü Çöp Kutusu'na taşır. Silinen etkin sürümse, şarkının sıradaki sürümü etkin olur.
- [**AddVideoAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L55) — İçe aktarılmış video dosyasını kütüphaneye ekler ve verilen şarkılara bağlar. Başlık boşsa eklenmez. Video dosyası bu çağrıdan önce yönetilen klasöre kopyalanmış olmalıdır; burada yalnız kayıt oluşur.
- [**UnlinkVideoAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L113) — Yalnız bağı kaldırır; video ve diğer şarkılardaki notları kalır.
- [**SetVideoNoteAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L119) — Video ile şarkı arasındaki bağın notunu değiştirir (ör. "canlı performans").
- [**TrashVideosAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L129) — Videoları şarkı bağlarıyla birlikte Çöp Kutusu'na taşır; geri yüklenince bağlar da geri gelir.
- [**AddCanvasAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L149) — Şarkıya Canvas (sessiz kısa video) ekler. Bir şarkının en çok `MaxPerSong` Canvas'ı olabilir.
- [**SetActiveCanvasAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L177) — Şarkının Canvas'larından birini tam ekranda gösterilecek olarak seçer.
- [**TrashCanvasAsync**](../src/Mulip.Application/Library/LibraryService.Media.cs#L183) — Canvas'ı Çöp Kutusu'na taşır. Silinen etkin Canvas'sa sıradaki etkin olur.
- [**RestoreLyrics**](../src/Mulip.Application/Library/LibraryService.Media.cs#L247) — Geri gelen sürüm, o sırada seçili olanın yerine geçmez.

### [Library/LibraryService.Profiles.cs](../src/Mulip.Application/Library/LibraryService.Profiles.cs)

- [**AddArtistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L9) — Yeni sanatçı profili oluşturur. Aynı adlı başka sanatçı olabilir; kayıtlar kimlikle (UUID) ayrılır.
- [**UpdateArtistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L16) — Sanatçı profilinin bilgilerini değiştirir; Unknown Artist değiştirilemez.
- [**ResetArtistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L20) — Ad, kimlik ve şarkı bağları kalır; diğer profil bilgileri temizlenir, görseller Çöp Kutusu'na gider.
- [**SetArtistPhotoAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L73) — Galerideki bir görseli ana fotoğraf yapar; hiçbir görsel silinmez.
- [**RemoveArtistImageAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L80) — Sanatçı görselini profilden kaldırır ve Çöp Kutusu'na gönderir.
- [**ArrangeArtistImagesAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L96) — Sanatçı görsellerinin sırasını verilen kimlik sırasına göre kaydeder.
- [**AddAlbumAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L104) — Yeni albüm oluşturur; şarkı verilirse bunlar sırayla albüme eklenir.
- [**UpdateAlbumAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L113) — Albümün adını ve diğer bilgilerini değiştirir.
- [**AddToAlbumAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L117) — Şarkıları albümün sonuna ekler. Şarkı başka albümdeyse oradan çıkar; bir şarkı tek albümde durur.
- [**RemoveFromAlbumAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L123) — Şarkılar bağımsız Single olur; kalan numaralar boşluksuz yeniden verilir.
- [**ArrangeAlbumAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L128) — Albümdeki şarkıların sırasını ve disk numaralarını kaydeder; parça numaraları buna göre yeniden verilir.
- [**AddPlaylistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L134) — Yeni çalma listesi oluşturur; şarkı verilirse bunlar listeye eklenir.
- [**UpdatePlaylistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L143) — Çalma listesinin adını ve açıklamasını değiştirir.
- [**AddToPlaylistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L147) — Listenin sonuna ekler. Zaten listede olan şarkı yeniden eklenmez ve `Skipped` ile bildirilir.
- [**RemoveFromPlaylistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L161) — Şarkıları listeden çıkarır; şarkıların kendisi silinmez.
- [**ArrangePlaylistAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L168) — Listedeki şarkıların sırasını verilen sıraya göre kaydeder (sürükle-bırak).
- [**SetFavoriteAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L176) — Şarkı, albüm, sanatçı veya listeleri favorilere ekler ya da çıkarır.
- [**ArrangeFavoritesAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L181) — Favoriler sayfasındaki özel sırayı kaydeder.
- [**ArrangeAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L189) — Kütüphane veya sanatçılar sayfasının özel sırasını kaydeder. Boş liste varsayılan sıraya döner.
- [**DeleteGenreAsync**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L236) — Özel türü ve bağlarını kaldırır; şarkılar ve sanatçılar kalır.
- [**FindEditable**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L373) — Korumalı Unknown Artist düzenlenemez.
- [**Reorder**](../src/Mulip.Application/Library/LibraryService.Profiles.cs#L390) — Verilen sırada olmayan öğeler (ör. bu arada eklenenler) sona, kendi sıralarıyla gelir.

### [Library/LibraryService.Songs.cs](../src/Mulip.Application/Library/LibraryService.Songs.cs)

- [**EditSongsAsync**](../src/Mulip.Application/Library/LibraryService.Songs.cs#L66) — Yalnız verilen alanları, seçili bütün şarkılarda tek kayıtla değiştirir.
- [**ResolveArtist**](../src/Mulip.Application/Library/LibraryService.Songs.cs#L76) — Doğrulanmış taslağın sanatçısını bulur; yoksa yeni profil ekler.

### [Library/LibraryService.Trash.cs](../src/Mulip.Application/Library/LibraryService.Trash.cs)

- [**MoveToTrashAsync**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L9) — Tek şarkıyı Çöp Kutusu'na taşır; kısayol.
- [**MoveToTrashAsync**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L15) — Seçilen şarkıları, albümleri, sanatçıları veya listeleri Çöp Kutusu'na taşır; geri alınabilir. Unknown Artist silinemez. Albüm veya sanatçı silinince şarkılar silinmez, yalnız bağları kopar (ör. albümün şarkıları Single olur).
- [**RestoreAsync**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L35) — Tek öğeyi Çöp Kutusu'ndan geri getirir; kısayol.
- [**RestoreAsync**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L41) — Öğeleri eski yerlerine döndürür. Bu arada silinmiş veya başka yere bağlanmış yerlere zorla konmaz; böyle bağlar `Skipped` ile bildirilir.
- [**DeletePermanentlyAsync**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L120) — Tek öğeyi Çöp Kutusu'ndan kalıcı siler; kısayol. Geri alınamaz.
- [**DeletePermanentlyAsync**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L123) — Geri alınamaz; dosyalar silindiği için önceki işlemler de artık geri alınamaz.
- [**EmptyTrashAsync**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L134) — Çöp Kutusu'ndaki her şeyi kalıcı siler. Geri alınamaz ve geri alma geçmişi temizlenir.
- [**WithoutSongs**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L197) — Şarkıyı ve bağlarını kaldırır; albümde kalan parçaların numaraları boşluksuz yenilenir.
- [**RestoreImage**](../src/Mulip.Application/Library/LibraryService.Trash.cs#L359) — Sanatçı görseli galeriye, kapak kaydına döner. O sıradaki kapak onun yerine Çöp Kutusu'na gider.

### [Library/SongEditor.cs](../src/Mulip.Application/Library/SongEditor.cs)

- [**Apply**](../src/Mulip.Application/Library/SongEditor.cs#L12) — Toplu düzenleme: yalnız `changes` içinde dolu olan alanları seçilen şarkılara uygular. Yeni sanatçı adı yazılmışsa sanatçı profili de oluşturulur. Örnek: 5 şarkıda yalnız türü değiştirmek başlıkları bozmaz.
- [**Relink**](../src/Mulip.Application/Library/SongEditor.cs#L83) — Sahiplerin bağlarını istenen hedeflere getirir; değişmeyen bağ kendi kimliğini korur.
- [**Add**](../src/Mulip.Application/Library/SongEditor.cs#L199) — Şarkıları verilen sırayla son diskin sonuna ekler; başka albümdekiler oradan çıkar.
- [**Remove**](../src/Mulip.Application/Library/SongEditor.cs#L230) — Şarkıları albümlerinden çıkarır ve kalan parça numaralarındaki boşlukları kapatır.
- [**Reinsert**](../src/Mulip.Application/Library/SongEditor.cs#L242) — Silinmişken saklanan bağları yerine koyar: şarkı eski numarasına döner, sonrakiler kayar.
- [**Set**](../src/Mulip.Application/Library/SongEditor.cs#L288) — Favori işaretlerini ekler veya kaldırır. Yeni favoriler sıranın sonuna eklenir.
- [**Create**](../src/Mulip.Application/Library/SongEditor.cs#L327) — Çöp Kutusu'na giden görsel kaydını oluşturur; görselin kime ait olduğu geri yükleme için saklanır.

### [Listening/GoalService.cs](../src/Mulip.Application/Listening/GoalService.cs)

- [**RemoveAsync**](../src/Mulip.Application/Listening/GoalService.cs#L105) — Tamamlanmış dönemleri geçmişte kalır.

### [Listening/ListeningExport.cs](../src/Mulip.Application/Listening/ListeningExport.cs)

- [**Safe**](../src/Mulip.Application/Listening/ListeningExport.cs#L111) — Şarkı adı "=..." ile başlıyorsa hesap tablosu onu formül sanmasın.
- [**Encode**](../src/Mulip.Application/Listening/ListeningExport.cs#L117) — Baştaki işaret olmadan Excel Türkçe harfleri yanlış gösterir.

### [Listening/ListeningHistory.cs](../src/Mulip.Application/Listening/ListeningHistory.cs)

- [**AddAsync**](../src/Mulip.Application/Listening/ListeningHistory.cs#L77) — Aynı kimlikli olay ikinci kez eklenmez (çökmeden sonra kurtarılan kayıt gibi).
- [**ReplaceAllAsync**](../src/Mulip.Application/Listening/ListeningHistory.cs#L114) — Demo'nun örnek geçmişi; eskisinin yerine geçer.
- [**Describe**](../src/Mulip.Application/Listening/ListeningHistory.cs#L133) — Şarkının o anki bilgileri; şarkı kütüphanede yoksa `null`.
- [**ChangeAsync**](../src/Mulip.Application/Listening/ListeningHistory.cs#L184) — Değişiklik hemen görünür; yazılamazsa kaybolmaz, sonraki kayıtta yeniden denenir.

### [Listening/ListeningInsights.cs](../src/Mulip.Application/Listening/ListeningInsights.cs)

- [**Of**](../src/Mulip.Application/Listening/ListeningInsights.cs#L45) — Verilen şarkıların toplamı; sanatçı, albüm ve liste sayfalarında kullanılır.
- [**RecentSongs**](../src/Mulip.Application/Listening/ListeningInsights.cs#L54) — Son çalınanlar; her şarkı bir kez, en yenisi başta.

### [Listening/ListeningStatistics.cs](../src/Mulip.Application/Listening/ListeningStatistics.cs)

- [**PreviousOf**](../src/Mulip.Application/Listening/ListeningStatistics.cs#L91) — Önceki eşdeğer dönem: ay için önceki ay, diğerlerinde aynı uzunlukta hemen öncesi.
- [**TotalsOf**](../src/Mulip.Application/Listening/ListeningStatistics.cs#L113) — Süre bütün denemeleri, sayılar yalnız "dinlendi" sayılanları kapsar. Silinmiş şarkılar da dahildir.
- [**OverTime**](../src/Mulip.Application/Listening/ListeningStatistics.cs#L125) — Boş dilimler de 0 olarak döner; grafikte boşluk görünmez.
- [**Top**](../src/Mulip.Application/Listening/ListeningStatistics.cs#L160) — En çok dinlenenler, büyükten küçüğe. Çöpteki veya silinmiş şarkılar listede yer almaz. Sanatçı, albüm ve tür, şarkının bugünkü bilgisinden alınır; düzeltilen bilgi eski dinlemelere de yansır.
- [**StreakOf**](../src/Mulip.Application/Listening/ListeningStatistics.cs#L179) — En az bir sayılan dinleme olan günlerin kesintisiz dizisi.

### [Lyrics/LyricsService.cs](../src/Mulip.Application/Lyrics/LyricsService.cs)

- [**SaveAsync**](../src/Mulip.Application/Lyrics/LyricsService.cs#L26) — Yeni sürüm ekler veya var olanı günceller. Her kayıt yeni dosya yazar; eskisi geri alma için durur.
- [**ExportAsync**](../src/Mulip.Application/Lyrics/LyricsService.cs#L73) — Uzantı .lrc ise zamanlarıyla, değilse düz metin olarak yazar.
- [**Decode**](../src/Mulip.Application/Lyrics/LyricsService.cs#L110) — Önce UTF-8 denenir; olmuyorsa eski Türkçe Windows kodlaması kabul edilir.

### [Mix/GenreMap.cs](../src/Mulip.Application/Mix/GenreMap.cs)

- [**Key**](../src/Mulip.Application/Mix/GenreMap.cs#L62) — Yönsüz çift; sırası önemli değildir.

### [Mix/MixProfile.cs](../src/Mulip.Application/Mix/MixProfile.cs)

- [**Similarity**](../src/Mulip.Application/Mix/MixProfile.cs#L141) — Kullanıcının bağı varsa yalnız o geçerlidir; yoksa yerleşik harita ve birlikte dinleme alışkanlığı.
- [**Order**](../src/Mulip.Application/Mix/MixProfile.cs#L164) — Verilen şarkıları Smart Mix sırasına dizer. Dışlanan türler çıkar, hiçbir şarkı yinelenmez. Keşif payı araya eşit aralıkla dağılır.
- [**Explain**](../src/Mulip.Application/Mix/MixProfile.cs#L202) — Uygulama yeniden açılınca sıradaki şarkıların nedeni buradan bulunur.
- [**Discover**](../src/Mulip.Application/Mix/MixProfile.cs#L207) — Az veya hiç dinlenmemiş, zevke uygun şarkılar; en uygunu başta.
- [**SignatureOf**](../src/Mulip.Application/Mix/MixProfile.cs#L218) — Önerinin koşulları: dinlenme sayısı, türleri ve o anki en sevilen üç tür. Biri değişince gizleme kalkar.
- [**StaticScore**](../src/Mulip.Application/Mix/MixProfile.cs#L258) — Sıradan bağımsız puan.
- [**FitOf**](../src/Mulip.Application/Mix/MixProfile.cs#L273) — Şarkının türlerinin zevke uygunluğu; doğrudan sevilmeyen tür, sevilene yakınlığı kadar puan alır.

### [Mix/MixService.cs](../src/Mulip.Application/Mix/MixService.cs)

- [**ResetLinkAsync**](../src/Mulip.Application/Mix/MixService.cs#L131) — Kullanıcının bağını kaldırır; yerleşik harita ve alışkanlık yeniden geçerli olur.
- [**ResetAsync**](../src/Mulip.Application/Mix/MixService.cs#L148) — Bağları, dışlamaları ve keşif payını varsayılana döndürür; gizlenen öneriler kalır.
- [**ClearAsync**](../src/Mulip.Application/Mix/MixService.cs#L151) — Gizlenen öneriler dahil her şeyi varsayılana döndürür.
- [**UndoResetAsync**](../src/Mulip.Application/Mix/MixService.cs#L162) — Varsayılana dönmeyi geri alır; o zamandan beri kurulan bağlar, dışlamalar, keşif payı ve gizlenen öneriler korunur.
- [**WithMarks**](../src/Mulip.Application/Mix/MixService.cs#L170) — Kaldırılanlara iz bırakır, yeniden eklenenin izini siler.

### [Notifications/IInterfaceSounds.cs](../src/Mulip.Application/Notifications/IInterfaceSounds.cs)

- [**Play**](../src/Mulip.Application/Notifications/IInterfaceSounds.cs#L8) — Hemen döner; ses aygıtı yoksa sessizce vazgeçer.

### [Playback/IPlaybackEngine.cs](../src/Mulip.Application/Playback/IPlaybackEngine.cs)

- [**Play**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L45) — Parçaya geçer; crossfade açıksa çalan parça kısılırken yenisi açılır.
- [**Prepare**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L48) — Sıradaki parçayı önceden hazırlar; geçiş tam zamanında ve boşluksuz yapılır. `null` vazgeçer.
- [**Pause**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L51) — Sesi duraklatır; konum korunur.
- [**Resume**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L54) — Duraklatılan sesi kaldığı yerden sürdürür.
- [**Stop**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L57) — Çalmayı tamamen durdurur ve açık dosyaları bırakır.
- [**Seek**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L60) — Çalan parçada verilen konuma atlar.
- [**SetFade**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L66) — Uyku zamanlayıcısının geçici kısması; 1 normal, 0 sessiz.
- [**Apply**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L69) — Ekolayzer, crossfade ve ses dengeleme ayarlarını çalarken hemen uygular.
- [**TryTakeEvent**](../src/Mulip.Application/Playback/IPlaybackEngine.cs#L75) — Motorun bildirdiği sıradaki olayı (parça bitti, açılamadı vb.) alır; olay yoksa false döner. Olaylar ses iş parçacığında oluşur, uygulama bunları kendi zamanında bu yöntemle toplar.

### [Playback/PlaybackService.cs](../src/Mulip.Application/Playback/PlaybackService.cs)

- [**HasFile**](../src/Mulip.Application/Playback/PlaybackService.cs#L123) — Şarkının çalınabilir bir müzik dosyası var mı? Dosyası olmayan kayıtlar sıraya alınmaz ve soluk görünür.
- [**LoadAsync**](../src/Mulip.Application/Playback/PlaybackService.cs#L126) — Son oturumun kuyruğunu ve konumunu geri yükler; çalmaya başlamaz. Kütüphane önceden yüklenmiş olmalıdır.
- [**PlayFrom**](../src/Mulip.Application/Playback/PlaybackService.cs#L152) — Kuyruğu verilen listeyle değiştirir ve seçilen şarkıdan başlar. Dosyası olmayanlar atlanır.
- [**PlayItem**](../src/Mulip.Application/Playback/PlaybackService.cs#L180) — Sıradaki belirli öğeyi baştan çalar (ör. sıra listesinde çift tıklama).
- [**TogglePlay**](../src/Mulip.Application/Playback/PlaybackService.cs#L188) — Çalıyorsa duraklatır, duraklamışsa sürdürür (Boşluk tuşu).
- [**Pause**](../src/Mulip.Application/Playback/PlaybackService.cs#L201) — Duraklatır ve konumu kaydeder; uygulama kapanıp açılınca aynı yerden sürer.
- [**Resume**](../src/Mulip.Application/Playback/PlaybackService.cs#L212) — Kaldığı yerden sürdürür. Uygulama yeni açıldıysa son oturumdaki konumdan çalmaya başlar.
- [**Next**](../src/Mulip.Application/Playback/PlaybackService.cs#L232) — Sıradaki şarkıya geçer. Tekrar kapalıysa ve sıra bittiyse bir şey yapmaz.
- [**Previous**](../src/Mulip.Application/Playback/PlaybackService.cs#L241) — Şarkı 3 saniyeden uzun çaldıysa başa sarar; değilse önceki şarkıya geçer (müzik çalarlardaki alışılmış davranış).
- [**Seek**](../src/Mulip.Application/Playback/PlaybackService.cs#L254) — Şarkıda verilen konuma atlar; konum 0 ile şarkı süresi arasına sınırlanır.
- [**SetVolume**](../src/Mulip.Application/Playback/PlaybackService.cs#L272) — Ses düzeyini 0–100 arasında ayarlar ve sessizi kapatır.
- [**ToggleMute**](../src/Mulip.Application/Playback/PlaybackService.cs#L281) — Sesi kapatır veya açar; ses düzeyi değişmez.
- [**CycleShuffle**](../src/Mulip.Application/Playback/PlaybackService.cs#L289) — Kapalı → rastgele → Smart Mix → kapalı.
- [**SetShuffle**](../src/Mulip.Application/Playback/PlaybackService.cs#L297) — Karıştırmayı ayarlar: kapalı (özgün sıra), rastgele veya Smart Mix. Çalan şarkı yerinde kalır.
- [**RebuildMix**](../src/Mulip.Application/Playback/PlaybackService.cs#L302) — Smart Mix sırasını yeniler. Çalan şarkı, öncesi ve elle eklenenler yerinde kalır.
- [**Reshuffle**](../src/Mulip.Application/Playback/PlaybackService.cs#L311) — Rastgele karıştırılmış kuyruğu yeniden karıştırır (çalan şarkı, öncesi ve elle eklenenler yerinde kalır).
- [**StartMix**](../src/Mulip.Application/Playback/PlaybackService.cs#L321) — Verilen şarkılardan yeni bir Smart Mix başlatır.
- [**CycleRepeat**](../src/Mulip.Application/Playback/PlaybackService.cs#L337) — Tekrar düğmesi: kapalı → hepsini tekrarla → bu şarkıyı tekrarla → kapalı.
- [**PlayNext**](../src/Mulip.Application/Playback/PlaybackService.cs#L349) — Çalan şarkıdan sonra çalınacak. Kuyruk boşsa şarkı hazır bekler, kendiliğinden başlamaz.
- [**MoveInQueue**](../src/Mulip.Application/Playback/PlaybackService.cs#L355) — Sıradaki öğeyi yeni yerine taşır (sürükle-bırak veya Alt + ok).
- [**RemoveFromQueue**](../src/Mulip.Application/Playback/PlaybackService.cs#L358) — Öğeyi sıradan çıkarır; çalan şarkı çıkarılırsa sonraki şarkı onun yerini alır.
- [**ClearQueue**](../src/Mulip.Application/Playback/PlaybackService.cs#L361) — Çalan şarkı dışında sıradaki her şeyi temizler; müzik kesilmez.
- [**SetSleepTimer**](../src/Mulip.Application/Playback/PlaybackService.cs#L364) — Uyku zamanlayıcısını kurar veya kaldırır (boş verilirse). Süre dolarken ses yavaşça kısılır.
- [**Tick**](../src/Mulip.Application/Playback/PlaybackService.cs#L373) — Saniyede birkaç kez çağrılır: motor olaylarını işler, sıradakini hazırlar, zamanlayıcıyı yürütür.
- [**DisposeAsync**](../src/Mulip.Application/Playback/PlaybackService.cs#L409) — Durdurur ve durumu saklar: hesap kilitlenirken, alan değişirken ve uygulama kapanırken.
- [**MoveForward**](../src/Mulip.Application/Playback/PlaybackService.cs#L482) — Smart Mix'te bütün şarkılar bir kez çalınca yeni tur yeni sırayla başlar.
- [**HandleFailure**](../src/Mulip.Application/Playback/PlaybackService.cs#L493) — Bozuk dosya müziği durdurmaz; ama bütün kuyruk bozuksa sonsuza kadar denenmez.
- [**StopAt**](../src/Mulip.Application/Playback/PlaybackService.cs#L530) — Çalmayı bitirir; verilen şarkı baştan başlamaya hazır bekler.
- [**PrepareNext**](../src/Mulip.Application/Playback/PlaybackService.cs#L544) — Şarkının sonuna yaklaşınca sıradakini hazırlar; kuyruk veya tekrar değişirse hazırlığı yeniler.
- [**GainOf**](../src/Mulip.Application/Playback/PlaybackService.cs#L571) — ReplayGain çarpanı. Artış, parçanın en yüksek örneğini sınırın üstüne çıkaramaz.
- [**Observe**](../src/Mulip.Application/Playback/PlaybackService.cs#L711) — Duyulan süreyi motordan okur. Parça değişmişse okunmaz; yeni parçanın süresi eskisine yazılmasın.
- [**FinishAttempt**](../src/Mulip.Application/Playback/PlaybackService.cs#L729) — Şarkı kendi sonuna ulaştı. Son okumadan sonra çalan kısım da duyulmuştur; yumuşak geçişte sıradakinin üstüne binen son saniyeler sayılmaz.

### [Preferences/PreferencesService.cs](../src/Mulip.Application/Preferences/PreferencesService.cs)

- [**UpdateAsync**](../src/Mulip.Application/Preferences/PreferencesService.cs#L47) — Değişikliği hemen uygular, sonra kaydeder. Kayıt başarısız olursa değişiklik bu oturumda geçerli kalır ve `Problem` üzerinden bildirilir.
- [**WithNewDefaults**](../src/Mulip.Application/Preferences/PreferencesService.cs#L89) — Tepsiye küçültme eskiden kapalı, ses düzeyi eşitleme (1.1.1'den önce) açık başlıyordu ve dosyaya öyle yazıldı. Değişme zamanı yoksa bunu kullanıcı seçmemiştir ve yeni varsayılan geçerli olur; kullanıcının seçtiği ayar olduğu gibi kalır.

### [Preferences/SettingFields.cs](../src/Mulip.Application/Preferences/SettingFields.cs)

- [**Stamp**](../src/Mulip.Application/Preferences/SettingFields.cs#L26) — Değişen ayarlara zaman yazar.

### [Search/GlobalSearch.cs](../src/Mulip.Application/Search/GlobalSearch.cs)

- [**Find**](../src/Mulip.Application/Search/GlobalSearch.cs#L56) — Sıra: tam eşleşme, baştan, kelime başından, içinde geçen; eşitlikte ada göre. Şarkılarda önce adı eşleşenler, sonra eşleşen sanatçının (birincil veya konuk), albümün ve türün şarkıları gelir. Albümlerde de eşleşen sanatçının albümleri eklenir. Söz araması en az iki kelime ister ve zaten bulunan şarkıyı yinelemez.

### [Search/LyricsIndex.cs](../src/Mulip.Application/Search/LyricsIndex.cs)

- [**RefreshAsync**](../src/Mulip.Application/Search/LyricsIndex.cs#L33) — Kütüphane değiştikçe çağrılır; yalnız eksik metinler okunur.

### [Security/ISecureKeyStore.cs](../src/Mulip.Application/Security/ISecureKeyStore.cs)

- [**Load**](../src/Mulip.Application/Security/ISecureKeyStore.cs#L15) — Kayıt yoksa veya bu kullanıcıya ait değilse `null`.

### [Storage/IDocumentStore.cs](../src/Mulip.Application/Storage/IDocumentStore.cs)

- [**PreserveAsync**](../src/Mulip.Application/Storage/IDocumentStore.cs#L21) — Okunamayan belgeyi, üzerine yazılmadan önce kenara ayırır.
- [**List**](../src/Mulip.Application/Storage/IDocumentStore.cs#L24) — Adı verilen önekle başlayan belgeler.
- [**HistoryOf**](../src/Mulip.Application/Storage/IDocumentStore.cs#L46) — Ayın belgesi, ör. `history-2026-12`. Ay, UTC'ye göredir; saat dilimi değişse de yeri değişmez.

### [Storage/WorkFile.cs](../src/Mulip.Application/Storage/WorkFile.cs)

- [**DeleteAsync**](../src/Mulip.Application/Storage/WorkFile.cs#L15) — Geçici dosyayı siler. Windows, durdurulan FFmpeg'in dosyasını süreç bittikten sonra da kısa süre kilitli tutabilir (0,3 saniyeye kadar ölçüldü); bu yüzden silme birkaç kez denenir. Yine silinemezse hata kaydedilir.

### [Videos/IVideoConverter.cs](../src/Mulip.Application/Videos/IVideoConverter.cs)

- [**CanEncodeAsync**](../src/Mulip.Application/Videos/IVideoConverter.cs#L13) — Bu bilgisayarda H.264 kodlayıcısı var mı? Yalnız Linux'ta bulunmayabilir.
- [**EstimateBytesAsync**](../src/Mulip.Application/Videos/IVideoConverter.cs#L20) — Dönüşen dosyanın yaklaşık boyutu.
- [**ConvertAsync**](../src/Mulip.Application/Videos/IVideoConverter.cs#L24) — Videoyu MP4 (H.264 + AAC) yapar; çözünürlüğü gereksiz yere düşürmez, uygun görüntüyü yeniden sıkıştırmaz.
- [**ReadPosterAsync**](../src/Mulip.Application/Videos/IVideoConverter.cs#L28) — Mulip'in MP4'ünden liste için küçük bir kare alır.
- [**ConvertCanvasAsync**](../src/Mulip.Application/Videos/IVideoConverter.cs#L32) — Seçilen bölümü sessiz Canvas yapar.

### [Videos/IVideoPlayer.cs](../src/Mulip.Application/Videos/IVideoPlayer.cs)

- [**Update**](../src/Mulip.Application/Videos/IVideoPlayer.cs#L46) — Ses aygıtını denetler; saniyede birkaç kez çağrılır.
- [**TryCopyFrame**](../src/Mulip.Application/Videos/IVideoPlayer.cs#L51) — Zamanı gelmiş son kareyi (BGRA, satır arası boşluksuz) kopyalar.
- [**Open**](../src/Mulip.Application/Videos/IVideoPlayer.cs#L57) — Videoyu duraklatılmış olarak açar; karelerin boyutu verilen sınırı aşmaz.

### [Videos/IVideoStore.cs](../src/Mulip.Application/Videos/IVideoStore.cs)

- [**CreateWork**](../src/Mulip.Application/Videos/IVideoStore.cs#L17) — Dönüştürme için yeni bir geçici içerik.
- [**Commit**](../src/Mulip.Application/Videos/IVideoStore.cs#L21) — Hazır içeriği kalıcı yerine koyar. Uzun sürebilir; arayüz iş parçacığından çağrılmaz.
- [**ClearWorkFiles**](../src/Mulip.Application/Videos/IVideoStore.cs#L32) — Önceki çalışmadan kalan geçici dosyaları siler.

### [Videos/VideoImportService.cs](../src/Mulip.Application/Videos/VideoImportService.cs)

- [**AddCanvasAsync**](../src/Mulip.Application/Videos/VideoImportService.cs#L97) — Videonun seçilen bölümünü şarkının Canvas'ı yapar.
- [**SavePosterAsync**](../src/Mulip.Application/Videos/VideoImportService.cs#L185) — Kare alınamazsa video yine eklenir; listede varsayılan görsel görünür.
- [**PrepareAsync**](../src/Mulip.Application/Videos/VideoImportService.cs#L207) — Geçici dosyaya dönüştürür, yerine taşır ve kaydeder; herhangi bir adım başarısızsa dosyayı siler.

### [Workspaces/IWorkspace.cs](../src/Mulip.Application/Workspaces/IWorkspace.cs)

- [**Contains**](../src/Mulip.Application/Workspaces/IWorkspace.cs#L43) — Yol, hesabın kendi klasörünün içinde mi? Oraya şifresiz veya yabancı dosya konmaz.

## Mulip.Core

_Çekirdek (temel kurallar ve veri yapıları)_

### [Library/ArchiveFormat.cs](../src/Mulip.Core/Library/ArchiveFormat.cs)

- [**ExtensionOf**](../src/Mulip.Core/Library/ArchiveFormat.cs#L16) — Kaydın dosya uzantısı; kopyanın kodlamasından bulunur, ayrıca saklanmaz.

### [Library/GenreCatalog.cs](../src/Mulip.Core/Library/GenreCatalog.cs)

- [**readonly**](../src/Mulip.Core/Library/GenreCatalog.cs#L62) — Müzik dosyalarında aynı tür için kullanılan başka adlar. Yalnız gerçekten aynı anlama gelenler yazılır; "Indie Pop" gibi daha dar bir tür kendi adıyla kalır.

### [Library/LibraryData.cs](../src/Mulip.Core/Library/LibraryData.cs)

- [**AllMedia**](../src/Mulip.Core/Library/LibraryData.cs#L64) — Çöptekiler dahil bütün müzik kopyaları.
- [**AllArtworkIds**](../src/Mulip.Core/Library/LibraryData.cs#L67) — Çöptekiler dahil kullanılan bütün görseller.
- [**AllFiles**](../src/Mulip.Core/Library/LibraryData.cs#L77) — Çöptekiler dahil kullanılan görsel, söz, video ve Canvas dosyaları.
- [**NameOf**](../src/Mulip.Core/Library/LibraryData.cs#L98) — Şarkı, sanatçı, albüm, liste veya videonun adı; çöptekiler dahil.
- [**AreDistinct**](../src/Mulip.Core/Library/LibraryData.cs#L156) — Boş kimlik hiçbir zaman geçerli değildir.

### [Library/PartialDate.cs](../src/Mulip.Core/Library/PartialDate.cs)

- [**TryParse**](../src/Mulip.Core/Library/PartialDate.cs#L19) — `2019`, `2019-05`, `2019-05-03` veya bunlarla başlayan saatli değer.

### [Library/VideoInfo.cs](../src/Mulip.Core/Library/VideoInfo.cs)

- [**FitInto**](../src/Mulip.Core/Library/VideoInfo.cs#L7) — En boy oranını koruyarak sınıra sığdırır; büyütmez. Kenarlar çift sayıdır.

### [Listening/ListeningEvent.cs](../src/Mulip.Core/Listening/ListeningEvent.cs)

- [**DayIn**](../src/Mulip.Core/Listening/ListeningEvent.cs#L66) — Kullanıcının yerel saatine göre dinlemenin günü; başladığı gün geçerlidir.

### [Lyrics/LrcFormat.cs](../src/Mulip.Core/Lyrics/LrcFormat.cs)

- [**Parse**](../src/Mulip.Core/Lyrics/LrcFormat.cs#L16) — Zaman damgası olmayan metin düz söz olarak okunur.
- [**FormatTime**](../src/Mulip.Core/Lyrics/LrcFormat.cs#L91) — `dk:sn.ss`; binde birlik hassasiyet varsa üç basamak.
- [**TryParseTime**](../src/Mulip.Core/Lyrics/LrcFormat.cs#L102) — Kullanıcının yazdığı zamanı okur: `1:23`, `01:23.45`, `1:02:03`.

### [Lyrics/LyricsEditor.cs](../src/Mulip.Core/Lyrics/LyricsEditor.cs)

- [**Replace**](../src/Mulip.Core/Lyrics/LyricsEditor.cs#L39) — Başka bir dosyadan gelen sözü koyar; geri alınabilir.
- [**ReplaceText**](../src/Mulip.Core/Lyrics/LyricsEditor.cs#L47) — Metnin tamamını değiştirir. Aynı kalan satırlar zamanını korur; yalnız yazımı düzeltilen satır da (çevresi aynıysa) zamanını kaybetmez.

### [Playback/AudioSettings.cs](../src/Mulip.Core/Playback/AudioSettings.cs)

- [**WithGains**](../src/Mulip.Core/Playback/AudioSettings.cs#L72) — Kaydırıcı, seçili profili de değiştirir.

### [Playback/PlaybackQueue.cs](../src/Mulip.Core/Playback/PlaybackQueue.cs)

- [**Current**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L58) — Çalan (veya çalmak üzere seçili) öğe; sıra boşsa null.
- [**Start**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L67) — Verilen sırayla yeni kuyruk kurar; karıştırma açıksa seçilen şarkı başta kalır.
- [**Previous**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L100) — Önceki öğe. İlk şarkıdaysa ve "hepsini tekrarla" açıksa son şarkıya döner.
- [**MoveTo**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L109) — Çalan öğeyi değiştirir; öğe sırada yoksa sıra aynen kalır.
- [**PlayNext**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L112) — Çalan şarkıdan hemen sonraya ekler.
- [**Append**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L115) — Şarkıyı sıranın sonuna ekler; elle eklenmiş sayılır, Smart Mix yenilenince yerini korur.
- [**RemoveWhere**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L118) — Koşula uyan öğeleri çıkarır (ör. silinen veya dosyası kaybolan şarkılar).
- [**Move**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L140) — Öğeyi verilen sıra numarasına taşır; geçersiz numarada sıra değişmez.
- [**Clear**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L160) — Çalan şarkı dışındakileri kaldırır.
- [**SetSmart**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L167) — Çalan şarkıdan sonrasını Smart Mix sırasına koyar. Elle eklenen ve taşınanlar sıradaki yerini korur; dışlanan türdeki şarkılar ayrılır.
- [**Reshuffle**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L208) — Rastgele sırayı yeniden karıştırır. Çalan şarkı, öncesi ve elle eklenen veya taşınanlar yerinde kalır.
- [**SetShuffle**](../src/Mulip.Core/Playback/PlaybackQueue.cs#L223) — Rastgele karıştırmayı açar veya kapatır. Kapanınca özgün sıra geri gelir; açılınca çalan şarkı başa alınır.

### [Preferences/Appearance.cs](../src/Mulip.Core/Preferences/Appearance.cs)

- [**NormalizeSaved**](../src/Mulip.Core/Preferences/Appearance.cs#L58) — Kaydedilen renkler: hazır renkler ve aynı renk ikinci kez alınmaz, sınırdan sonrası atılır.

### [Preferences/StatisticsPanel.cs](../src/Mulip.Core/Preferences/StatisticsPanel.cs)

- [**WithPlayedPlaylist**](../src/Mulip.Core/Preferences/StatisticsPanel.cs#L117) — Çalınan listeyi başa alır; liste en çok `MaxItems` kayıt tutar.
- [**WithNewSections**](../src/Mulip.Core/Preferences/StatisticsPanel.cs#L124) — Düzen kaydedildikten sonra eklenen bölümleri varsayılan yerlerine koyar: önündeki bölümün hemen arkasına, o yoksa sona. Kullanıcının gizlediği bölümlere dokunmaz.

## Mulip.Infrastructure

_Altyapı (dosyalar, şifreleme, ses ve video)_

### [Accounts/AccountFiles.cs](../src/Mulip.Infrastructure/Accounts/AccountFiles.cs)

- [**RemoveAsync**](../src/Mulip.Infrastructure/Accounts/AccountFiles.cs#L30) — Önce anahtar zarflarını (başlığı) siler: bu andan sonra yarım kalsa bile geri kalan dosyaları kimse açamaz.

### [Accounts/AccountFileStores.cs](../src/Mulip.Infrastructure/Accounts/AccountFileStores.cs)

- [**UsedBy**](../src/Mulip.Infrastructure/Accounts/AccountFileStores.cs#L28) — Kütüphanenin kullandığı dosyalar; Çöp Kutusu'ndakiler dahil.
- [**Open**](../src/Mulip.Infrastructure/Accounts/AccountFileStores.cs#L57) — Çözülmüş içerik.
- [**OpenEncrypted**](../src/Mulip.Infrastructure/Accounts/AccountFileStores.cs#L62) — Dosyayı baştan sona doğrular ve diskteki şifreli hâlini açar.
- [**Save**](../src/Mulip.Infrastructure/Accounts/AccountFileStores.cs#L76) — İçeriği bu hesabın anahtarıyla şifreler ve diskten geri okuyup doğrular.
- [**TakeFrom**](../src/Mulip.Infrastructure/Accounts/AccountFileStores.cs#L93) — Aynı hesabın hazırlık klasöründe doğrulanmış dosyasını bu klasöre alır.
- [**Close**](../src/Mulip.Infrastructure/Accounts/AccountFileStores.cs#L108) — Anahtar silinmeden önce çağrılır.

### [Accounts/AccountSession.cs](../src/Mulip.Infrastructure/Accounts/AccountSession.cs)

- [**OpenStores**](../src/Mulip.Infrastructure/Accounts/AccountSession.cs#L69) — Aynı hesabın başka bir klasördeki (ör. birleştirme hazırlığı) dosyaları.
- [**OpenAsync**](../src/Mulip.Infrastructure/Accounts/AccountSession.cs#L108) — Anahtar oturuma geçer; hata olursa çağıran siler.
- [**EnsureCurrentDeviceAsync**](../src/Mulip.Infrastructure/Accounts/AccountSession.cs#L135) — Sırla açılan hesapta bu bilgisayarı kaydeder. Güvenli depo yoksa veya yazılamıyorsa cihaz hatırlanmaz.
- [**EnsureMediaFormat**](../src/Mulip.Infrastructure/Accounts/AccountSession.cs#L287) — İlk müzik veya video diske yazılmadan önce hesabı yeni biçime geçirir: onu tanımayan eski Mulip, dosyaları sessizce yok saymak yerine hesabın daha yeni olduğunu söyler (Belge 03 §5).
- [**ThrowIfUnavailable**](../src/Mulip.Infrastructure/Accounts/AccountSession.cs#L317) — Okunamayan bir dosyanın tek başına mı bozuk olduğunu, yoksa hesabın tamamının mı kaybolduğunu ayırır.
- [**ChangeHeaderAsync**](../src/Mulip.Infrastructure/Accounts/AccountSession.cs#L343) — Yeni zarfı önce bellekte sınar; sınav geçmeden eski başlık değişmez (Belge 03 §2 ve §6).

### [Accounts/AccountTransfer.cs](../src/Mulip.Infrastructure/Accounts/AccountTransfer.cs)

- [**RenewAsync**](../src/Mulip.Infrastructure/Accounts/AccountTransfer.cs#L48) — Bütün belge ve dosyaları çözüp yeni anahtarla yazar, sonra diskten yeniden okuyup karşılaştırır.
- [**NeedsRepairAsync**](../src/Mulip.Infrastructure/Accounts/AccountTransfer.cs#L104) — Bozuk dosyanın içeriği yeni anahtara taşınamaz. Hiç bulunmayan görsel engel değildir; kaybolacak bir şey yoktur.

### [Accounts/AccountVault.cs](../src/Mulip.Infrastructure/Accounts/AccountVault.cs)

- [**CreateAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L72) — Başlığı yazılmış boş klasörde ilk belgelerle yeni kasa oluşturur.
- [**OpenAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L83) — Kasayı açar, hafif kontrolü yapar ve yarım kalan işlemi geri alır. Anahtar kasaya geçer.
- [**ReadPreviousAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L115) — Kütüphanedeki son değişiklikten önceki sürüm.
- [**CommitAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L147) — Verilen belgeleri tek bölünmez işlem olarak kaydeder; diğer belgelerin dosyaları değişmez.
- [**VerifyAllAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L177) — Bütün dosyaları ve kopyalarını çözerek doğrular. Biri bozuksa diğerinden onarır; ikisi de bozuksa dokunmadan bildirir.
- [**PreserveDamagedAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L208) — İki kopyası da okunamayan dosyaları, üzerlerine yazılmadan önce ayrı klasörde saklar.
- [**PreserveLibraryVersionAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L231) — Biçim değişmeden önce kütüphanenin geçerli şifreli dosyalarını ve manifesti kopyalar.
- [**SnapshotAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L234) — Birleştirmeden önce bütün belgelerin anlık görüntüsünü alır. Önceki birleştirmenin görüntüsü bundan sonra silinir.
- [**CloseAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L282) — Süren kaydın bitmesini bekler, sonra anahtarı bellekten siler.
- [**SyncManifestCopiesAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L384) — Üç manifest dosyasını geçerli duruma getirir; yalnız okunamayanları sorun olarak bildirir.
- [**FinishInterruptedCommitAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L412) — Günlükteki dosyalardan hiçbir manifestte geçmeyenleri siler. Günlükte olmayan dosyaya dokunmaz.
- [**CheckFileAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L480) — Dosyayı ve kopyasını okur; biri bozuk veya eksikse sağlam olandan yeniden yazar.
- [**TryDeleteReplacedAsync**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L541) — Önceki sürümler, yenilenen geçmiş ve arama dizini dosyalarının eskisini silmiyordu. Yalnız bu hesabın anahtarıyla açılan ve yerine daha yenisi geçerli olan dosya silinir; ötekiler "tanınmayan dosya" olarak kalır.
- [**EnsureUsable**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L576) — Klasör yoksa yazmayı durdurur; boş bir hesap oluşturmaz (Belge 03 §18).
- [**DeleteAbandonedTemporaryFiles**](../src/Mulip.Infrastructure/Accounts/AccountVault.cs#L615) — Yalnız Mulip'in adlandırdığı geçici dosyaları siler; yenileri ancak yarım kayıt kanıtı varsa.

### [Accounts/AccountVaults.cs](../src/Mulip.Infrastructure/Accounts/AccountVaults.cs)

- [**OpenWithKeyAsync**](../src/Mulip.Infrastructure/Accounts/AccountVaults.cs#L261) — Parolasız açar: anahtar başlığın imzasını, bu cihaz da hesaptaki kaydını doğrulamalıdır.
- [**TransferAsync**](../src/Mulip.Infrastructure/Accounts/AccountVaults.cs#L365) — Kopyayı taslak klasörde hazırlatır, adını verir ve gerçekten açar. Artıkları çağıran siler.
- [**VerifySecrets**](../src/Mulip.Infrastructure/Accounts/AccountVaults.cs#L451) — Üç sırrın üçü de aynı ana anahtarı açmadan hesap diske yazılmaz.

### [Accounts/DeviceIdentity.cs](../src/Mulip.Infrastructure/Accounts/DeviceIdentity.cs)

- [**Forget**](../src/Mulip.Infrastructure/Accounts/DeviceIdentity.cs#L57) — Hesap silinince bu bilgisayardaki özel anahtarı da silinir.

### [Accounts/EncryptedFileStore.cs](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs)

- [**ForArtwork**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L24) — Hesabın kapak ve fotoğraf görselleri için şifreli depo.
- [**ForLyrics**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L28) — Hesabın şarkı sözü dosyaları için şifreli depo.
- [**Save**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L34) — İçeriği hesabın anahtarıyla şifreleyip geçici dosyaya yazar, sonra yerine taşır. Diske hiçbir zaman şifresiz yazılmaz.
- [**ReadEncrypted**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L68) — Dosyayı çözüp doğrular ve diskteki şifreli hâlini verir.
- [**TakeFrom**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L76) — Aynı hesabın hazırlık klasöründe doğrulanmış dosyasını bu klasöre alır.
- [**Open**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L85) — Dosyayı okur ve yalnız bellekte çözer. Dosya değiştirilmişse veya başka hesaba aitse açılmaz.
- [**Delete**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L105) — Şifreli dosyayı siler; dosya zaten yoksa da başarılı sayılır. Silinemezse false döner.
- [**List**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L123) — Depodaki dosyaların kimliklerini listeler; adı kimlik olmayan dosyalar yok sayılır.
- [**PublicPathOf**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L130) — Şifreli dosyanın başka programların okuyabileceği bir yolu yoktur.
- [**Close**](../src/Mulip.Infrastructure/Accounts/EncryptedFileStore.cs#L133) — Anahtar silinmeden önce çağrılır; süren okuma biter, yenisi başlamaz.

### [Accounts/EncryptedMediaFolder.cs](../src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs)

- [**Open**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs#L29) — İleri sarılabilir çözülmüş akış.
- [**Save**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs#L36) — İçeriği yeni bir dosya anahtarıyla şifreler, diskten geri okuyup karşılaştırır ve ancak ondan sonra yerine koyar.
- [**Verify**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs#L91) — Dosyanın bütün parçalarını çözerek doğrular.
- [**OpenEncrypted**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs#L106) — Diskteki şifreli dosya, olduğu gibi.
- [**TakeFrom**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs#L111) — Aynı hesabın hazırlık klasöründe doğrulanmış dosyasını bu klasöre alır.
- [**List**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaFolder.cs#L122) — Adı kimlik olmayan dosyalar yok sayılır.

### [Accounts/EncryptedMediaStores.cs](../src/Mulip.Infrastructure/Accounts/EncryptedMediaStores.cs)

- [**Close**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaStores.cs#L50) — Anahtar silinmeden önce çağrılır: açık akışlar kapanır, süren iş biter, yenisi başlamaz.
- [**DeleteAsync**](../src/Mulip.Infrastructure/Accounts/EncryptedMediaStores.cs#L131) — Kasada belge silinmez; içi boşaltılır.

### [Accounts/EncryptedWork.cs](../src/Mulip.Infrastructure/Accounts/EncryptedWork.cs)

- [**Clear**](../src/Mulip.Infrastructure/Accounts/EncryptedWork.cs#L40) — Önceki çalışmadan kalanları siler. Anahtarları kapanışta yok olduğu için onları zaten kimse açamaz.
- [**Patch**](../src/Mulip.Infrastructure/Accounts/EncryptedWork.cs#L106) — Şifreli dosya yerinde değiştirilemez; değişiklik bellekte tutulur ve okunurken uygulanır.

### [Accounts/HeaderStore.cs](../src/Mulip.Infrastructure/Accounts/HeaderStore.cs)

- [**UnlockAsync**](../src/Mulip.Infrastructure/Accounts/HeaderStore.cs#L23) — Sırrı önce başlıkta, başlık bozulmuşsa kopyasında dener.
- [**WriteAsync**](../src/Mulip.Infrastructure/Accounts/HeaderStore.cs#L56) — Yeni başlığı yazar. Kopya güncellenemezse eski parolayı tanıyan kopya bırakılmaz.
- [**VerifyAsync**](../src/Mulip.Infrastructure/Accounts/HeaderStore.cs#L71) — Tam kontrolde iki başlığı doğrular ve bozuk olanı onarır.

### [Accounts/JsonAccountRegistry.cs](../src/Mulip.Infrastructure/Accounts/JsonAccountRegistry.cs)

- [**FindInDefaultFolderAsync**](../src/Mulip.Infrastructure/Accounts/JsonAccountRegistry.cs#L45) — Kayıt defteri yoksa hesap verisi kaybolmuş değildir; varsayılan klasördeki hesaplar yeniden listelenir.

### [Accounts/MediaGate.cs](../src/Mulip.Infrastructure/Accounts/MediaGate.cs)

- [**Run**](../src/Mulip.Infrastructure/Accounts/MediaGate.cs#L20) — Anahtarı kullanan bir iş. Süren iş bitmeden `Close` dönmez.
- [**Open**](../src/Mulip.Infrastructure/Accounts/MediaGate.cs#L51) — Çözülmüş bir akış açar; hesap kilitlenince okuması durur.
- [**Add**](../src/Mulip.Infrastructure/Accounts/MediaGate.cs#L68) — Hesapla birlikte kapanacak bir kaynağı (ör. geçici dosyanın anahtarını) ekler.

### [Accounts/RememberedSecrets.cs](../src/Mulip.Infrastructure/Accounts/RememberedSecrets.cs)

- [**Load**](../src/Mulip.Infrastructure/Accounts/RememberedSecrets.cs#L50) — Çağıran, işi bitince diziyi siler.

### [Accounts/VaultManifest.cs](../src/Mulip.Infrastructure/Accounts/VaultManifest.cs)

- [**MirrorPath**](../src/Mulip.Infrastructure/Accounts/VaultManifest.cs#L25) — Aynı baytların ikinci kopyası; tek dosya bozulursa içerik buradan onarılır.

### [Audio/AacDecoder.cs](../src/Mulip.Infrastructure/Audio/AacDecoder.cs)

- [**Skip**](../src/Mulip.Infrastructure/Audio/AacDecoder.cs#L109) — Parçanın başı ile istenen yer arasındaki sesi atar.
- [**Stop**](../src/Mulip.Infrastructure/Audio/AacDecoder.cs#L122) — Akışı bırakır; okuyan iş parçacığı bitmeden akışa yeniden dokunulmaz.

### [Audio/AacIndex.cs](../src/Mulip.Infrastructure/Audio/AacIndex.cs)

- [**PrimingPatch**](../src/Mulip.Infrastructure/Audio/AacIndex.cs#L63) — Yeni yazılmış içerikte baştaki dolgunun uzunluğunu düzeltecek baytlar.
- [**FragmentFor**](../src/Mulip.Infrastructure/Audio/AacIndex.cs#L84) — Konumdan en az bir paket önce başlayan parça. AAC'de bir paket ancak öncekiyle birlikte doğru çözülür; ilk paket ısınmadır.
- [**ReadPriming**](../src/Mulip.Infrastructure/Audio/AacIndex.cs#L130) — Kodlayıcının başa eklediği, duyulmaması gereken örnek sayısı.
- [**ReadConfig**](../src/Mulip.Infrastructure/Audio/AacIndex.cs#L143) — MPEG-4 ses ayarı: 5 bit tür (2 = LC), 4 bit hız, 4 bit kanal, 1 bit paket uzunluğu.

### [Audio/AudioContracts.cs](../src/Mulip.Infrastructure/Audio/AudioContracts.cs)

- [**Render**](../src/Mulip.Infrastructure/Audio/AudioContracts.cs#L28) — Ses iş parçacığında çağrılır; beklemez ve hata fırlatmaz.

### [Audio/InterfaceSounds.cs](../src/Mulip.Infrastructure/Audio/InterfaceSounds.cs)

- [**Render**](../src/Mulip.Infrastructure/Audio/InterfaceSounds.cs#L57) — Bilgi tek yumuşak ton, uyarı iki eşit ton, hata alçalan iki tondur; düzeyler sesle de ayırt edilir.

### [Audio/Mp3Audio.cs](../src/Mulip.Infrastructure/Audio/Mp3Audio.cs)

- [**TailFilter**](../src/Mulip.Infrastructure/Audio/Mp3Audio.cs#L44) — FFmpeg borudan okuduğu MP3'ün başındaki dolguyu atar ama sonundakini bırakır; dosyadan okurken ikisini de atar. Aradaki fark bu süzgeçle giderilir.
- [**FindFrame**](../src/Mulip.Infrastructure/Audio/Mp3Audio.cs#L126) — Arka arkaya iki geçerli kare aranır; tek başına bir eşitleme işareti rastlantı olabilir.

### [Audio/Mp3Decoder.cs](../src/Mulip.Infrastructure/Audio/Mp3Decoder.cs)

- [**CountLost**](../src/Mulip.Infrastructure/Audio/Mp3Decoder.cs#L71) — Ortadan başlayınca ilk kareler, verileri önceki karelerde kaldığı için sessizce atlanır. Kısa bir bölüm sonuna kadar çözülür; eksik çıkan kare sayısı, atlananların sayısıdır.

### [Audio/PlaybackEngine.cs](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs)

- [**Render**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L219) — Ses kartı her yeni ses parçası istediğinde çağrılır: çalan, sıradaki ve kısılarak çıkan parçaları karıştırıp tampona yazar. Bu yöntem ses iş parçacığında çalışır; burada dosya açılmaz ve bekleme yapılmaz, yoksa ses kesilir.
- [**MixCurrent**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L247) — Çalan parçayı yazar; bitiş veya geçiş anı bloğun ortasına gelirse tam o karede sıradakine geçer.
- [**CrossfadeLength**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L308) — Geçiş süresi; sıradaki hazır değilse 0. Kısa parçalarda parçanın yarısını aşmaz.
- [**MeasureEnd**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L313) — Yumuşak geçiş yapılacaksa çalan parçanın sonundaki sessizlik önceden ölçülür.
- [**Leave**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L354) — Çalan parçayı kısarak bırakır; duyulmuyorsa hemen kapatır.
- [**ApplyEqualizer**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L406) — EQ değişince eski ve yeni ayar bir blok boyunca karıştırılır; tıkırtı duyulmaz.
- [**ApplyMono**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L429) — Mono seçiliyse iki kanala da ortalamalarını yazar.
- [**ApplyLevel**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L448) — Ses düzeyini ve duraklatma kısmasını kare kare yumuşatır.
- [**CheckOutput**](../src/Mulip.Infrastructure/Audio/PlaybackEngine.cs#L489) — Sessizlikte aygıtı serbest bırakır; çalarken aygıtın hâlâ var olduğunu denetler.

### [Audio/Resampler.cs](../src/Mulip.Infrastructure/Audio/Resampler.cs)

- [**Downmix**](../src/Mulip.Infrastructure/Audio/Resampler.cs#L155) — FLAC kanal sırası: sol, sağ, orta, bas, arka sol, arka sağ, yan sol, yan sağ (7 kanalda arka orta, yan sol, yan sağ).

### [Audio/SoundFlowAudio.cs](../src/Mulip.Infrastructure/Audio/SoundFlowAudio.cs)

- [**ReadFormat**](../src/Mulip.Infrastructure/Audio/SoundFlowAudio.cs#L155) — FLAC'ın zorunlu ilk bloğundan (STREAMINFO) veya MP3'ün ilk karesinden örnekleme hızını ve kanal sayısını okur.

### [Audio/Voice.cs](../src/Mulip.Infrastructure/Audio/Voice.cs)

- [**HasFrames**](../src/Mulip.Infrastructure/Audio/Voice.cs#L75) — İstenen kare sayısı beklemeden verilebilir mi?
- [**MeasureEnd**](../src/Mulip.Infrastructure/Audio/Voice.cs#L95) — Parçanın sonundaki sessizliği ayrı iş parçacığında ölçer. Şarkıların çoğu bir iki saniyelik sessizlikle biter; yumuşak geçiş dosyanın değil sesin sonuna göre başlamazsa yalnız sessizlik kısılır ve yeni şarkı birden başlamış gibi duyulur.

### [Backup/AccountBackups.cs](../src/Mulip.Infrastructure/Backup/AccountBackups.cs)

- [**Part**](../src/Mulip.Infrastructure/Backup/AccountBackups.cs#L326) — Yazma ve doğrulama, çubuğun birer yarısıdır. Doğrudan bildirir; sıra bozulmaz.

### [Backup/AccountContentReader.cs](../src/Mulip.Infrastructure/Backup/AccountContentReader.cs)

- [**ReadAsync**](../src/Mulip.Infrastructure/Backup/AccountContentReader.cs#L18) — Yeni bilgisayara taşınmayan veya birleştirilmeyen belgeler yedekte bulunsa da burada okunmaz.

### [Backup/BackupFormat.cs](../src/Mulip.Infrastructure/Backup/BackupFormat.cs)

- [**FileEntry**](../src/Mulip.Infrastructure/Backup/BackupFormat.cs#L35) — Dosyanın gerçek adı yalnız şifreli listededir.

### [Backup/BackupReader.cs](../src/Mulip.Infrastructure/Backup/BackupReader.cs)

- [**Open**](../src/Mulip.Infrastructure/Backup/BackupReader.cs#L48) — Açık kaldığı sürece dosya değiştirilemez.
- [**VerifyAsync**](../src/Mulip.Infrastructure/Backup/BackupReader.cs#L86) — Bütün parçaların boyutunu ve özetini şifreli listeyle karşılaştırır; ZIP'te fazladan parça olmadığını denetler.
- [**VerifyContent**](../src/Mulip.Infrastructure/Backup/BackupReader.cs#L115) — Her dosyanın bu hesabın anahtarıyla gerçekten açıldığını denetler.
- [**Open**](../src/Mulip.Infrastructure/Backup/BackupReader.cs#L134) — Çözülmüş dosya; büyük dosya belleğe alınmaz.
- [**KeyOf**](../src/Mulip.Infrastructure/Backup/BackupReader.cs#L296) — Belgeyi adı, öteki dosyaları kimliği belirler.
- [**SliceOf**](../src/Mulip.Infrastructure/Backup/BackupReader.cs#L318) — ZIP parçaları ileri sarılamaz. Parçalar sıkıştırılmadan durduğu için yeri, ilk baytı okununca belli olur ve oradan doğrudan okunur. Yer yanlış olsaydı şifreli içerik doğrulanamazdı.

### [Backup/BackupWriter.cs](../src/Mulip.Infrastructure/Backup/BackupWriter.cs)

- [**Finish**](../src/Mulip.Infrastructure/Backup/BackupWriter.cs#L48) — Listeyi yazar ve ZIP'i tamamlar. Çağrılmadan kapanan dosya geçerli bir yedek olmaz.

### [Backup/MergeTransaction.cs](../src/Mulip.Infrastructure/Backup/MergeTransaction.cs)

- [**RecoverAsync**](../src/Mulip.Infrastructure/Backup/MergeTransaction.cs#L83) — Hesap açılırken yarım kalan birleştirmenin artıklarını siler. Kasa, kayıtları zaten geçerli hâline getirmiştir.

### [Backup/RestoredAccountWriter.cs](../src/Mulip.Infrastructure/Backup/RestoredAccountWriter.cs)

- [**VerifyAsync**](../src/Mulip.Infrastructure/Backup/RestoredAccountWriter.cs#L57) — Klasör, hesap olarak görünmeden önce gerçekten açılıp okunur.

### [Diagnostics/ErrorLog.cs](../src/Mulip.Infrastructure/Diagnostics/ErrorLog.cs)

- [**FramesOf**](../src/Mulip.Infrastructure/Diagnostics/ErrorLog.cs#L106) — Yalnız sınıf ve metot adları; kaynak dosya yolu geliştiricinin klasör adını taşıyabileceği için alınmaz.

### [Library/JsonLibraryRepository.cs](../src/Mulip.Infrastructure/Library/JsonLibraryRepository.cs)

- [**LoadAsync**](../src/Mulip.Infrastructure/Library/JsonLibraryRepository.cs#L28) — Kütüphanenin library.json dosyasını okur. Okunan içerik hatırlanır; kaydederken dosyanın dışarıdan değişip değişmediği buna bakılarak anlaşılır.
- [**SaveAsync**](../src/Mulip.Infrastructure/Library/JsonLibraryRepository.cs#L57) — Kütüphaneyi kaydeder. Dosya bu arada başka bir program tarafından değiştirildiyse üzerine yazmaz, hata verir. Kaydetmeden önce mevcut dosya önceki sürüm olarak saklanır.
- [**LoadPreviousAsync**](../src/Mulip.Infrastructure/Library/JsonLibraryRepository.cs#L82) — Kurtarma için saklanan önceki geçerli sürümü okur; yoksa veya o da bozuksa null döner.
- [**ReplaceCorruptAsync**](../src/Mulip.Infrastructure/Library/JsonLibraryRepository.cs#L96) — Bozuk dosyanın tarihli kopyasını alır, sonra yeni veriyi yazar. Kopya alınamazsa bozuk dosyaya dokunulmaz.

### [Media/ArtworkProcessor.cs](../src/Mulip.Infrastructure/Media/ArtworkProcessor.cs)

- [**Shrink**](../src/Mulip.Infrastructure/Media/ArtworkProcessor.cs#L60) — Önce tam yarıya indirerek yaklaşır, kalanını keskin süzgeçle küçültür; tek adımda ince çizgiler kırılırdı.

### [Media/AsfHeader.cs](../src/Mulip.Infrastructure/Media/AsfHeader.cs)

- [**UpdateFileSize**](../src/Mulip.Infrastructure/Media/AsfHeader.cs#L23) — Etiketler yazıldıktan sonra WMA başlığındaki dosya boyutunu düzeltir; sese ve etiketlere dokunmaz.

### [Media/AudioConverter.cs](../src/Mulip.Infrastructure/Media/AudioConverter.cs)

- [**CopiesOf**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L98) — Kaynağın denenecek kopyalama yolları; yeniden kodlanması gereken biçimde `null`. AAC'nin yalnız yaygın türü (LC) kopyalanır: HE-AAC'de paket uzunluğu ve hız farklıdır, onlar FLAC olur.
- [**WriteAsync**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L190) — Kaynağın ilk ses akışını hedefe yazar. Düz dosyaya FFmpeg kendisi yazar; şifreli hedefe baytları Mulip alır ve yazmadan önce şifreler.
- [**WithBitRate**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L206) — Borudan okunan dosyanın boyu bilinmediği için FFmpeg bit hızını yazmaz veya tahmin eder.
- [**MeasureAsync**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L241) — Çözülen sesin özeti ve gerçek uzunluğu. Dosya bozuksa kaynakta da kopyada da aynı yerde aynı sonuç çıkar.
- [**VerifyAsync**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L272) — FLAC'ı hata toleranssız çözer. Kayıpsız kaynakta çözülmüş sesin kaynakla aynı olduğunu, kayıplıda sürenin eksilmediğini doğrular.
- [**ExpectedDurationAsync**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L304) — Bazı videolar yalnız dosyanın toplam süresini yazar; ses görüntüden kısaysa sağlam kopya eksik sanılırdı. Bazı seslerde de süre yalnız tahmindir. Onlarda sesin gerçek uzunluğu baştan sona çözülerek ölçülür.
- [**CompleteFlacAsync**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L340) — Boruya yazılmış FLAC'ı baştan sona çözer; başlığa yazılamamış uzunluğu ve ses özetini tamamlar.
- [**AnalyzeStreamsAsync**](../src/Mulip.Infrastructure/Media/AudioConverter.cs#L427) — FFmpeg'in tek standart girdisi olduğu için yolu olmayan parçalar sırayla çözülür ve tek bir ses gibi ölçen sürece verilir.

### [Media/AudioExporter.cs](../src/Mulip.Infrastructure/Media/AudioExporter.cs)

- [**WriteAdditional**](../src/Mulip.Infrastructure/Media/AudioExporter.cs#L221) — `MediaReader` bu adları ATL'nin kendi alanlarından üretir; geri yazarken de oraya gider.
- [**FindMissing**](../src/Mulip.Infrastructure/Media/AudioExporter.cs#L241) — Desteklenen alanlar varsayılmaz: dosya yeniden okunur ve eksikler bulunur.

### [Media/AudioProbe.cs](../src/Mulip.Infrastructure/Media/AudioProbe.cs)

- [**ReadTags**](../src/Mulip.Infrastructure/Media/AudioProbe.cs#L89) — OGG etiketleri akışta, diğerleri dosya düzeyinde bulunur.

### [Media/FfmpegRunner.cs](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs)

- [**Find**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L27) — Yayında uygulamanın yanındaki `ffmpeg`, geliştirmede depodaki `tools/ffmpeg` klasörü.
- [**ProgressLine**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L215) — İlerleme bildiriminin öteki satırları (ör. `bitrate= 192.0kbits/s`); hata iletisi sanılmamalıdır.
- [**Start**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L223) — Çıktısı oynatılırken okunacak süreci başlatır. Çağıran okumayı bırakınca süreç bekler; işi bitince `Release` çağrılmalıdır.
- [**Kill**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L262) — Süreci durdurur ama boruları açık bırakır; onlara yazan iş parçacığı önce kendini bitirebilsin.
- [**Dispose**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L275) — Uygulama kapanırken arkada çalışan FFmpeg süreci bırakmaz.
- [**ThrowIfDisposed**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L318) — Uygulama kapandığı için kesilen iş, dosyanın hatası değildir.
- [**StopAsync**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L341) — Yarım bırakılan süreç çıktı dosyasını tutmaya devam etmesin.
- [**LastLine**](../src/Mulip.Infrastructure/Media/FfmpegRunner.cs#L358) — Hata iletisinden dosya yolunu taşımayan son satır.

### [Media/FileInspector.cs](../src/Mulip.Infrastructure/Media/FileInspector.cs)

- [**VerifyMedia**](../src/Mulip.Infrastructure/Media/FileInspector.cs#L31) — Şifreli medyanın her parçasını çözerek doğrular. Denetim oynatmayı bozmasın diye diski sürekli meşgul etmez.

### [Media/ManagedFolder.cs](../src/Mulip.Infrastructure/Media/ManagedFolder.cs)

- [**Commit**](../src/Mulip.Infrastructure/Media/ManagedFolder.cs#L9) — Hazır dosyayı önce diske indirir, sonra kalıcı adına taşır.

### [Media/MediaReader.cs](../src/Mulip.Infrastructure/Media/MediaReader.cs)

- [**TryReadTrack**](../src/Mulip.Infrastructure/Media/MediaReader.cs#L82) — ATL bozuk etikette beklenmedik hatalar atabilir; hiçbiri içe aktarmayı durdurmamalıdır.
- [**ReadAdditional**](../src/Mulip.Infrastructure/Media/MediaReader.cs#L108) — Modelde karşılığı olmayan etiketleri özgün adlarıyla saklar.
- [**Split**](../src/Mulip.Infrastructure/Media/MediaReader.cs#L144) — Yalnız etiketin kendi çoklu değer ayırıcısı bölünür; "A &amp; B" gibi adlar tahminle ayrılmaz.

### [Media/Mp4Box.cs](../src/Mulip.Infrastructure/Media/Mp4Box.cs)

- [**Parse**](../src/Mulip.Infrastructure/Media/Mp4Box.cs#L47) — Beklenenden kısa kutular da "dosya bozuk" sayılır; hazırlanmış bir dosya uygulamayı kapatamaz.

### [Media/PipeFeeder.cs](../src/Mulip.Infrastructure/Media/PipeFeeder.cs)

- [**WaitForFailure**](../src/Mulip.Infrastructure/Media/PipeFeeder.cs#L35) — Süreç çıktısını bitirdikten sonra çağrılır; hatanın yazılmasını bekler.
- [**Stop**](../src/Mulip.Infrastructure/Media/PipeFeeder.cs#L43) — Süreç durdurulduktan sonra çağrılır; dönünce kaynağa artık dokunulmaz.
- [**Copy**](../src/Mulip.Infrastructure/Media/PipeFeeder.cs#L52) — Kaynağı sonuna kadar yazar ve girdiyi kapatır.

### [Media/VideoConverter.cs](../src/Mulip.Infrastructure/Media/VideoConverter.cs)

- [**BitRateOf**](../src/Mulip.Infrastructure/Media/VideoConverter.cs#L95) — Kaynağın taşımadığı ayrıntı için yer harcanmaz; yeni kuşak biçimler H.264'te daha çok yer ister.
- [**CopyAsync**](../src/Mulip.Infrastructure/Media/VideoConverter.cs#L105) — Zaten uygun olan MP4'ün görüntüsü yeniden sıkıştırılmaz: kalite kaybı olmaz ve saniyeler sürer.
- [**WriteAsync**](../src/Mulip.Infrastructure/Media/VideoConverter.cs#L155) — Düz dosyaya FFmpeg kendisi yazar. Şifreli hedefte baytları Mulip alıp şifreler; boruda başa dönülemediği için MP4, her biri anahtar kareyle başlayan parçalardan oluşur (bkz. `FragmentedVideo`).
- [**FiltersOf**](../src/Mulip.Infrastructure/Media/VideoConverter.cs#L208) — Telefon videosunun dönüklüğünü FFmpeg kendisi uygular. Burada satır aralığı, piksel oranı, HDR ve renk düzeni tek biçime getirilir; böylece oynatıcı dosyaya göre karar vermez.
- [**FitInto**](../src/Mulip.Infrastructure/Media/VideoConverter.cs#L319) — H.264 çift sayılı kenar ister. Sınırı aşmayan video küçültülmez; tek sayılı kenar bir piksel büyür.

### [Media/VideoEncoder.cs](../src/Mulip.Infrastructure/Media/VideoEncoder.cs)

- [**FindAsync**](../src/Mulip.Infrastructure/Media/VideoEncoder.cs#L18) — Windows ve macOS'ta işletim sisteminin kendi kodlayıcısı. Linux'ta böyle ortak bir kodlayıcı yoktur; ekran kartınınki kısa bir denemeyle aranır. GPL lisanslı libx264 ve patent lisansı kapsamayan OpenH264 kullanılmaz.
- [**Candidates**](../src/Mulip.Infrastructure/Media/VideoEncoder.cs#L43) — NVIDIA kartlar, ardından AMD ve Intel'in ortak arayüzü (VA-API).
- [**WorksAsync**](../src/Mulip.Infrastructure/Media/VideoEncoder.cs#L57) — Kodlayıcının listede olması sürücünün çalıştığını göstermez; birkaç kare gerçekten kodlanır.

### [Media/WavChunks.cs](../src/Mulip.Infrastructure/Media/WavChunks.cs)

- [**MoveTagsAfterAudio**](../src/Mulip.Infrastructure/Media/WavChunks.cs#L20) — Bilgi ve etiket bölümlerini sona taşır; Windows'ta bilgi metnini sistem kod sayfasına çevirir.
- [**ToSystemCodePage**](../src/Mulip.Infrastructure/Media/WavChunks.cs#L153) — UTF-8 yazılmış bilgi metinlerini Windows'un sistem kod sayfasına çevirir. Bu kod sayfasında karşılığı olmayan harf "?" olur; tam metin `id3 ` bölümünde durur. Windows dışındaki sistemlerde UTF-8 olduğu gibi kalır.
- [**SystemEncoding**](../src/Mulip.Infrastructure/Media/WavChunks.cs#L185) — Windows'un etkin ANSI kod sayfası (0 numarası onu verir); bilinmiyorsa boş.

### [PlainAccounts/Backup/PlainBackupFormat.cs](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackupFormat.cs)

- [**Finish**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackupFormat.cs#L87) — Listeyi yazar ve ZIP'i tamamlar. Çağrılmadan kapanan dosya geçerli bir yedek olmaz.
- [**Open**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackupFormat.cs#L159) — Açık kaldığı sürece dosya değiştirilemez.
- [**VerifyAsync**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackupFormat.cs#L231) — Bütün parçaların boyutunu ve özetini listeyle karşılaştırır; ZIP'te fazladan parça olmadığını denetler.
- [**ExtractAsync**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackupFormat.cs#L251) — Dosyayı hesap klasöründeki aynı göreli yerine yazar ve özetini denetler.
- [**ReadAllAsync**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackupFormat.cs#L263) — Küçük bir dosyayı (ör. `account.json`) özetini denetleyerek belleğe okur.
- [**SafePath**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackupFormat.cs#L283) — Göreli ad, kökün dışına çıkamaz; ZIP'teki ad hiçbir zaman yol olarak kullanılmaz.

### [PlainAccounts/Backup/PlainBackups.cs](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackups.cs)

- [**ReadContentAsync**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackups.cs#L323) — Yedeğin belgelerini boş bir klasöre çıkarır ve okur.
- [**FilesOf**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainBackups.cs#L346) — Yedeğe girecek dosyalar; hesap klasörüne göreli (`/` ile) ve boyutlarıyla.

### [PlainAccounts/Backup/PlainMergeTransaction.cs](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainMergeTransaction.cs)

- [**RecoverAsync**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainMergeTransaction.cs#L79) — Hesap açılırken yarım kalan birleştirmeyi tamamlar (günlük varsa) veya artıklarını siler (yoksa).
- [**RollForward**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainMergeTransaction.cs#L117) — Hazırlanan dosyaları yerine taşır. Tekrar çağrılabilir: önceden taşınmış dosya atlanır.
- [**Snapshot**](../src/Mulip.Infrastructure/PlainAccounts/Backup/PlainMergeTransaction.cs#L162) — Değişecek belgelerin şimdiki hâli kenara kopyalanır; birleştirme beğenilmezse elle geri dönülebilir.

### [PlainAccounts/PlainAccount.cs](../src/Mulip.Infrastructure/PlainAccounts/PlainAccount.cs)

- [**OpenAsync**](../src/Mulip.Infrastructure/PlainAccounts/PlainAccount.cs#L112) — Klasörü kilitler ve yarım kalan birleştirmeyi tamamlar veya geri alır. Parolayı çağıran sınar.
- [**RememberForNextStart**](../src/Mulip.Infrastructure/PlainAccounts/PlainAccount.cs#L208) — Şifresiz hesapta parola sormadan devam belirteci yoktur; parolalı hesap her açılışta parola ister.
- [**ReloadDocumentAsync**](../src/Mulip.Infrastructure/PlainAccounts/PlainAccount.cs#L219) — Birleştirme `account.json` dosyasını değiştirdikten sonra profil yeniden okunur.

### [PlainAccounts/PlainAccountFile.cs](../src/Mulip.Infrastructure/PlainAccounts/PlainAccountFile.cs)

- [**WithPassword**](../src/Mulip.Infrastructure/PlainAccounts/PlainAccountFile.cs#L32) — Soru ve cevap değişmeden yalnız parola yenilenir.
- [**Fingerprint**](../src/Mulip.Infrastructure/PlainAccounts/PlainAccountFile.cs#L39) — "Beni hatırla" bununla eşleşir; her yeni parolada zarf da değiştiği için eski kayıt geçersiz kalır.

### [PlainAccounts/PlainAccountFiles.cs](../src/Mulip.Infrastructure/PlainAccounts/PlainAccountFiles.cs)

- [**RemoveAsync**](../src/Mulip.Infrastructure/PlainAccounts/PlainAccountFiles.cs#L29) — Önce `account.json` silinir: bu andan sonra klasör hesap sayılmaz, yarım kalsa da açılmaz. Boş kimlik, tamamlanmamış bir kurulum taslağıdır; klasörde tamamlanmış bir hesap varsa ona dokunulmaz.

### [PlainAccounts/PlainContent.cs](../src/Mulip.Infrastructure/PlainAccounts/PlainContent.cs)

- [**WriteAsync**](../src/Mulip.Infrastructure/PlainAccounts/PlainContent.cs#L70) — Kayıtları boş bir hazırlık klasörüne yazar; `account.json` verilen kilitle yazılır.
- [**MediaOf**](../src/Mulip.Infrastructure/PlainAccounts/PlainContent.cs#L88) — Kayıtların kullandığı medya dosyaları, hesap klasörüne göreli adlarıyla (`/` ile).

### [Preferences/JsonPreferencesStore.cs](../src/Mulip.Infrastructure/Preferences/JsonPreferencesStore.cs)

- [**PreserveCorruptFile**](../src/Mulip.Infrastructure/Preferences/JsonPreferencesStore.cs#L59) — Bozuk dosyanın kopyasını alır. Kopya alınamazsa dosyanın üzerine yazılmasına izin verilmez.

### [Security/AccountHeader.cs](../src/Mulip.Infrastructure/Security/AccountHeader.cs)

- [**Restore**](../src/Mulip.Infrastructure/Security/AccountHeader.cs#L61) — Yedekten kurulan aynı hesap: ana anahtar ve yedekleme parolası aynı kalır, diğer iki sır yenilenir.
- [**WithMedia**](../src/Mulip.Infrastructure/Security/AccountHeader.cs#L79) — Hesabı müzik ve video saklayan biçime geçirir. Anahtarlar ve parolalar değişmez.

### [Security/EncryptedMedia.cs](../src/Mulip.Infrastructure/Security/EncryptedMedia.cs)

- [**OpenRead**](../src/Mulip.Infrastructure/Security/EncryptedMedia.cs#L46) — Çözülmüş içeriği diske yazmadan, ileri sarılabilir akış olarak açar.
- [**ContentTypeOf**](../src/Mulip.Infrastructure/Security/EncryptedMedia.cs#L73) — Diskteki biçimin parçasıdır; değiştirilirse eski dosyalar açılmaz.

### [Security/KeyEnvelope.cs](../src/Mulip.Infrastructure/Security/KeyEnvelope.cs)

- [**AssociatedData**](../src/Mulip.Infrastructure/Security/KeyEnvelope.cs#L143) — Zarfı hesabına ve türüne bağlar: başka hesabın veya başka türün zarfı yerine konamaz.

### [Storage/JsonDocumentStore.cs](../src/Mulip.Infrastructure/Storage/JsonDocumentStore.cs)

- [**ReadAsync**](../src/Mulip.Infrastructure/Storage/JsonDocumentStore.cs#L14) — Adı verilen JSON belgesini okur. Dosya yoksa null döner; bozuksa veya daha yeni sürümle yazılmışsa hata fırlatır, böylece çağıran üzerine yazmaz.
- [**SaveAsync**](../src/Mulip.Infrastructure/Storage/JsonDocumentStore.cs#L32) — Belgeyi `AtomicFileWriter` ile güvenli yazar: kesinti olursa eski geçerli dosya yerinde kalır.
- [**PreserveAsync**](../src/Mulip.Infrastructure/Storage/JsonDocumentStore.cs#L47) — Bozuk belgeyi silmek yerine tarihli bir adla kenara ayırır; kullanıcı verisi kaybolmaz.

### [Storage/MulipDataPaths.cs](../src/Mulip.Infrastructure/Storage/MulipDataPaths.cs)

- [**DemoOldLibraryFile**](../src/Mulip.Infrastructure/Storage/MulipDataPaths.cs#L51) — Yeni kayıt biçimine geçmeden önceki kütüphanenin kalıcı kopyası.
- [**ForCurrentUser**](../src/Mulip.Infrastructure/Storage/MulipDataPaths.cs#L63) — Windows'ta `%LOCALAPPDATA%\Mulip\MulipData`, Linux'ta `~/.local/share/Mulip/MulipData`, macOS'ta `~/Library/Application Support/Mulip/MulipData`.

### [Storage/PlainFolderLayout.cs](../src/Mulip.Infrastructure/Storage/PlainFolderLayout.cs)

- [**OldLibraryFile**](../src/Mulip.Infrastructure/Storage/PlainFolderLayout.cs#L36) — Yeni kayıt biçimine geçmeden önceki kütüphanenin kalıcı kopyası.

### [Videos/FragmentedVideo.cs](../src/Mulip.Infrastructure/Videos/FragmentedVideo.cs)

- [**OffsetFor**](../src/Mulip.Infrastructure/Videos/FragmentedVideo.cs#L54) — İstenen anı içeren veya ondan önce başlayan parçanın yeri.
- [**ReadLength**](../src/Mulip.Infrastructure/Videos/FragmentedVideo.cs#L69) — Görüntünün gerçek uzunluğu: son parçanın başlangıcı ve içindeki karelerin süreleri.
- [**ReadTiming**](../src/Mulip.Infrastructure/Videos/FragmentedVideo.cs#L201) — Parçadaki görüntünün başlangıcı ve toplam süresi.
- [**FindTimes**](../src/Mulip.Infrastructure/Videos/FragmentedVideo.cs#L384) — Kutuların yerleri boylarıyla izlenir; "tfdt" baytları başka bir verinin içinde de geçebilir.

### [Videos/FrameReader.cs](../src/Mulip.Infrastructure/Videos/FrameReader.cs)

- [**TryCopy**](../src/Mulip.Infrastructure/Videos/FrameReader.cs#L124) — Zamanı gelmiş en yeni kareyi seçer; geç kalan eskiler atlanır. Kare yenilendiyse kopyalar.

### [Videos/SoundReader.cs](../src/Mulip.Infrastructure/Videos/SoundReader.cs)

- [**Take**](../src/Mulip.Infrastructure/Videos/SoundReader.cs#L67) — Ses iş parçacığında çağrılır; beklemez.

### [Videos/VideoPlayer.cs](../src/Mulip.Infrastructure/Videos/VideoPlayer.cs)

- [**Open**](../src/Mulip.Infrastructure/Videos/VideoPlayer.cs#L279) — Kilit altında çağrılır: süreçleri yeni konumdan başlatır.
- [**Advance**](../src/Mulip.Infrastructure/Videos/VideoPlayer.cs#L308) — Hazır olunca başlatır, sona gelince bitirir. Ses yokken saati de ilerletir.

## Mulip.Platform

_İşletim sistemi (Windows, Linux ve macOS bağlantıları)_

### [DBus.cs](../src/Mulip.Platform/DBus.cs)

- [**TryWait**](../src/Mulip.Platform/DBus.cs#L37) — Arka planda çalıştırıp bekler; arayüz iş parçacığından çağrılınca kilitlenmez.

### [LinuxSecureKeyStore.cs](../src/Mulip.Platform/LinuxSecureKeyStore.cs)

- [**Delete**](../src/Mulip.Platform/LinuxSecureKeyStore.cs#L52) — Silindiği yeniden aranarak doğrulanır; tek kullanımlık belirteç kalırsa kullanılmamalıdır.
- [**OpenSessionAsync**](../src/Mulip.Platform/LinuxSecureKeyStore.cs#L174) — "plain": sır, kullanıcının kendi oturum veri yolundan geçer. Bu yola erişebilen bir program aynı sırrı depodan zaten isteyebilir; aktarımı ayrıca şifrelemek koruma eklemez.

### [MacMediaControls.cs](../src/Mulip.Platform/MacMediaControls.cs)

- [**CreateTarget**](../src/Mulip.Platform/MacMediaControls.cs#L103) — Komutların çağırdığı küçük Objective-C sınıfı; uygulama boyunca yaşar.

### [MacSecureKeyStore.cs](../src/Mulip.Platform/MacSecureKeyStore.cs)

- [**SecKeychainFindGenericPassword**](../src/Mulip.Platform/MacSecureKeyStore.cs#L101) — Parolayı istemeden yalnız kaydı bulur.

### [PlatformServices.cs](../src/Mulip.Platform/PlatformServices.cs)

- [**ShowWindowIconInTaskbar**](../src/Mulip.Platform/PlatformServices.cs#L69) — Windows'un görev çubuğunda pencerenin kendi simgesi görünür. Öteki sistemlerde gerekmez.

### [UnixSingleInstance.cs](../src/Mulip.Platform/UnixSingleInstance.cs)

- [**TrySignal**](../src/Mulip.Platform/UnixSingleInstance.cs#L73) — Bağlantı kurulması yetmez: kanal tam o anda yenileniyorsa haber kaybolur. Yanıt gelene kadar yeniden denenir.

### [WindowsMediaControls.cs](../src/Mulip.Platform/WindowsMediaControls.cs)

- [**CreateWindow**](../src/Mulip.Platform/WindowsMediaControls.cs#L53) — Pencere hiç gösterilmez; Mulip kapanınca Windows onu da kaldırır.

### [WindowsSecureKeyStore.cs](../src/Mulip.Platform/WindowsSecureKeyStore.cs)

- [**Entropy**](../src/Mulip.Platform/WindowsSecureKeyStore.cs#L67) — Bir sırrın dosyası başka bir sırrın adıyla kullanılamasın.

### [WindowsTaskbar.cs](../src/Mulip.Platform/WindowsTaskbar.cs)

- [**ShowWindowIcon**](../src/Mulip.Platform/WindowsTaskbar.cs#L21) — Başarısız olursa yalnız simge eskisi gibi kalır.
