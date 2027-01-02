# Arayüz Dizini

Uygulamadaki düğme ve menülerin listesi: ekranda görünen adı, düğmenin tanımlandığı yer ve **tıklayınca çalışan kod**. Bu dosyayı VS Code'da önizlemeyle açın (**Ctrl+Shift+V**) ve bağlantılara tıklayın.

- **Ekrandaki yeri** → düğmenin `.axaml` dosyasındaki satırı (görünüşü, yeri, rengi burada).
- **Çalışan kod** → düğmeye basınca çalışan fonksiyon (ne yaptığı burada).

> Bu dosya `tools/arayuz-dizini.ps1` ile otomatik oluşturulur; elle düzenlemeyin. Kod değişip bağlantılar birkaç satır kayarsa betiği yeniden çalıştırın:
> `powershell -ExecutionPolicy Bypass -File tools/arayuz-dizini.ps1`

Toplam **358** düğme ve menü, **66** ekranda.

## İçindekiler

- **Ana ekranlar**
  - [Ana pencere (sol menü ve üst çubuk)](#shellview)
  - [Ana Ekran](#homeview)
  - [Ana Ekranı düzenle](#homesettingsview)
  - [Kütüphane](#libraryview)
  - [Şarkı listesi (Kütüphane, albüm ve liste sayfalarındaki tablo)](#songlistview)
  - [Ara](#searchview)
  - [Albüm / çalma listesi sayfası](#collectionview)
  - [Şarkı sayfası](#songpageview)
  - [Albümler ve Çalma Listeleri](#collectionpageview)
  - [Tümü sayfası](#shelfpageview)
  - [Sanatçı sayfası](#artistview)
  - [Favoriler](#favoritesview)
  - [Videolar](#videosview)
  - [Dinleme Geçmişi](#historyview)
  - [Çöp Kutusu](#trashview)
  - [İçe Aktar](#importview)
  - [Smart Mix](#mixview)
  - [İstatistikler](#statisticsview)
  - [Albüm / liste istatistikleri](#collectionstatisticsview)
  - [Yıl özeti](#yearsummaryview)
  - [Ayarlar](#settingsview)
  - [Yardım](#helpview)
  - [Lisanslar](#licensesview)
- **Oynatıcı**
  - [Alttaki oynatıcı çubuğu](#playerbar)
  - [Şimdi Çalıyor paneli](#nowplayingview)
  - [Çalan sanatçı paneli](#playingartistview)
  - [Sıradakiler (çalma sırası)](#queueview)
  - [Şarkı sözleri paneli](#lyricsview)
  - [Tam ekran oynatıcı](#fullscreenplayerview)
  - [Uyku zamanlayıcısı düğmesi](#sleeptimerbutton)
  - [Uyku zamanlayıcısı](#sleeptimerview)
  - [Video oynatıcı](#videoplayerview)
  - [Küçük video penceresi](#pictureinpicturewindow)
  - [Görsel görüntüleyici](#imageviewerview)
- **Formlar**
  - [Şarkı ekle / düzenle](#songformview)
  - [Toplu düzenleme](#bulkeditview)
  - [Sanatçı düzenle](#artistformview)
  - [Albüm / liste düzenle](#collectionformview)
  - [Video düzenle](#videoformview)
  - [Canvas ekle](#canvasformview)
  - [Söz düzenleyici](#lyricseditorview)
  - [Dinleme hedefi](#goalformview)
  - [İstatistik kartı](#statisticscardformview)
  - [Müziği dışa aktar](#musicexportview)
  - [Onay penceresi](#confirmdialogview)
- **Hesaplar, açılış ve yedek**
  - [Açılış ekranı (Hoş geldiniz)](#welcomeview)
  - [Hesap seçici](#profilepicker)
  - [Parola / kurtarma anahtarı girişi](#credentialview)
  - [Hesap işlemi sürüyor](#accountrunview)
  - [Parola değiştir](#changepasswordview)
  - [Hesabı sil](#deleteaccountview)
  - [Kurtarma anahtarını göster](#recoverykeydisplayview)
  - [Ana anahtarı yenile](#renewmasterkeyview)
  - [Kurtarma anahtarını yenile](#renewrecoverykeyview)
  - [Yedek al](#backupdialogview)
  - [Yedekleme sürüyor](#backuprunview)
  - [Yedeği aç](#openbackupview)
  - [Yedekten geri yükle](#restoredialogview)
  - [Yedeği birleştir](#mergerunview)
- **Bildirimler ve ipuçları**
  - [Bildirim balonu](#notificationtoast)
  - [İlk kullanım ipuçları](#hintoverlay)
- **Diğer**
  - [AboutView](#aboutview)
  - [AccentEditorView](#accenteditorview)
  - [PlainPasswordView](#plainpasswordview)
  - [ReleaseChangesView](#releasechangesview)
  - [RemovePlainPasswordView](#removeplainpasswordview)
- [Animasyonlar ve geçişler](#animasyonlar)

## Ana ekranlar

<a id="shellview"></a>

### Ana pencere (sol menü ve üst çubuk)

Dosya: [Views/ShellView.axaml](../src/Mulip.Desktop/Views/ShellView.axaml)

- **"Bildirimi kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShellView.axaml#L38) · çalışan kod: [`DismissNotice`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L581)
- **"Menüyü daralt veya genişlet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShellView.axaml#L55) · çalışan kod: [`ToggleNavigationAsync`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L547)
- **"Hesaptan çık / Demo'dan çık (simge)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShellView.axaml#L66) · çalışan kod: [`LeaveAsync`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L544) — Hesaptan veya demo'dan çıkar; ikisi de karşılama ekranına döner.
- **"Geri al (simge)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShellView.axaml#L75) · çalışan kod: [`UndoAsync`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L310)
- **"Yinele (simge)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShellView.axaml#L79) · çalışan kod: [`RedoAsync`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L313)
- **"Önceki sayfa"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShellView.axaml#L126) · çalışan kod: [`GoBack`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L418) — Sayfanın sol üstündeki ‹ düğmesi.
- **"Sonraki sayfa"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShellView.axaml#L130) · çalışan kod: [`GoForward`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L425) — Sayfanın sol üstündeki › düğmesi.

<a id="homeview"></a>

### Ana Ekran

Dosya: [Views/HomeView.axaml](../src/Mulip.Desktop/Views/HomeView.axaml)

- **"Ana ekranı düzenle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeView.axaml#L21) · çalışan kod: [`CustomizeAsync`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L240)
- **"Yeni şarkı içe aktar"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeView.axaml#L40) · çalışan kod: [`AddMusic`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L243)
- **"Kısa yol kartı (Ana Ekran)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeView.axaml#L51) · çalışan kod: [`Run`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L246)
- **"Tümünü Gör"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeView.axaml#L74) · çalışan kod: [`ShowAll`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L94)

<a id="homesettingsview"></a>

### Ana Ekranı düzenle

Dosya: [Views/HomeSettingsView.axaml](../src/Mulip.Desktop/Views/HomeSettingsView.axaml)

- **"Yukarı taşı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeSettingsView.axaml#L17) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L390)
- **"Aşağı taşı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeSettingsView.axaml#L21) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L390)
- **"Yukarı taşı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeSettingsView.axaml#L37) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L390)
- **"Aşağı taşı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeSettingsView.axaml#L41) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L390)
- **"Kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeSettingsView.axaml#L60) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Varsayılana dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HomeSettingsView.axaml#L61) · çalışan kod: [`ResetAsync`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L425)

<a id="libraryview"></a>

### Kütüphane

Dosya: [Views/LibraryView.axaml](../src/Mulip.Desktop/Views/LibraryView.axaml)

- **"Şarkı Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L21) · çalışan kod: [`Add`](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L403) — "Şarkı Ekle" İçe Aktar sayfasını açar. Elle, dosyasız kayıt oluşturma kaldırıldı (karar: 18.12.2026); şarkılar müzik dosyasıyla birlikte içe aktarılır.
- **"Önceki görünüme dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L36) · çalışan kod: [`RestorePreviousAsync`](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L459)
- **"Yeniden Dene"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L39) · çalışan kod: [`LoadAsync`](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L348) — Açılışta bir kez çağrılır: JSON dosyasını okur, gerekirse ilk demo verisini oluşturur.
- **"Demo Verilerini Sıfırla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L41) · çalışan kod: [`ResetDemoAsync`](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L437)
- **"Boş Kütüphaneyle Başla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L44) · çalışan kod: [`StartEmptyAsync`](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L441) — Önceki sürüm de yoksa son çare. Okunamayan dosyaların kopyası saklanır.
- **"Filtreleri Temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L110) · çalışan kod: [`ClearFilters`](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L406)
- **"Varsayılan sıraya dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L117) · çalışan kod: [`ResetOrderAsync`](../src/Mulip.Desktop/ViewModels/LibraryViewModel.cs#L434)
- **"Çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L170) · çalışan kod: [`Play`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L297)
- **"Güncelle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L173) · çalışan kod: [`EditAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L329)
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LibraryView.axaml#L176) · çalışan kod: [`TrashAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L332)

<a id="songlistview"></a>

### Şarkı listesi (Kütüphane, albüm ve liste sayfalarındaki tablo)

Dosya: [Views/SongListView.axaml](../src/Mulip.Desktop/Views/SongListView.axaml)

- **"Çal"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L41) · çalışan kod: [`Play`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L297)
- **"Sıradaki çalsın"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L42) · çalışan kod: [`PlayNext`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L323)
- **"Kuyruğa ekle"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L43) · çalışan kod: [`Enqueue`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L326)
- **"Favorilere ekle / çıkar"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L45) · çalışan kod: [`ToggleFavoriteAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L335)
- **"Bu listeden çıkar"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L49) · çalışan kod: [`RemoveFromPlaylistAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L344)
- **"Albümden çıkar"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L50) · çalışan kod: [`RemoveFromAlbumAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L341)
- **"Şarkı bilgileri"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L52) · çalışan kod: [`OpenSong`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L356)
- **"Sanatçıya git"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L53) · çalışan kod: [`OpenArtist`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L359)
- **"Albüme git"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L54) · çalışan kod: [`OpenAlbum`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L362)
- **"Güncelle"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L56) · çalışan kod: [`EditAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L329)
- **"Şarkı sözlerini düzenle"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L57) · çalışan kod: [`EditLyricsAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L353)
- **"Dışa aktar"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L60) · çalışan kod: [`ExportAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L348) — Müzik dosyası olan en az bir şarkı seçiliyse görünür; dosyası olmayanlar raporda belirtilir.
- **"Sil"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L61) · çalışan kod: [`TrashAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L332)
- **"Çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L98) · çalışan kod: [`PlayArtwork`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L310) — Kapaktaki düğme: çalan şarkıda duraklatır veya sürdürür, ötekilerde baştan çalar.
- **"Satırdaki kalp (favori)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L120) · çalışan kod: [`ToggleRowFavoriteAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L338)
- **"Çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongListView.axaml#L141) · çalışan kod: [`PlayArtwork`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L310) — Kapaktaki düğme: çalan şarkıda duraklatır veya sürdürür, ötekilerde baştan çalar.

<a id="searchview"></a>

### Ara

Dosya: [Views/SearchView.axaml](../src/Mulip.Desktop/Views/SearchView.axaml)

- **"Aramayı temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L15) · çalışan kod: [`ClearText`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L201)
- **"Tümünü gör"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L34) · çalışan kod: [`ShowKind`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L195)
- **"Tümünü gör"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L54) · çalışan kod: [`ShowKind`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L195)
- **"Söz sonucu (şarkıyı sözlerle açar)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L61) · çalışan kod: [`OpenLyrics`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L208) — Şarkıyı çalar; eşleşen satıra atlanmaz (Belge 01 §13).
- **"Bütün türleri göster"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L88) · çalışan kod: [`ClearFilter`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L198)
- **"Yeni şarkı içe aktar"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L90) · çalışan kod: [`OpenImport`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L204)
- **"Tümünü temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L98) · çalışan kod: [`ForgetAllAsync`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L188)
- **"Bu aramayı unut"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L105) · çalışan kod: [`ForgetAsync`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L181)
- **"Son aramalardan biri"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SearchView.axaml#L110) · çalışan kod: [`UseRecent`](../src/Mulip.Desktop/ViewModels/SearchViewModel.cs#L178)

<a id="collectionview"></a>

### Albüm / çalma listesi sayfası

Dosya: [Views/CollectionView.axaml](../src/Mulip.Desktop/Views/CollectionView.axaml)

- **"Bu liste çalıyor; duraklatmak veya sürdürmek için basın"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionView.axaml#L11) · çalışan kod: [`TogglePlayback`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L104) — Kapaktaki hoparlör: bu sayfanın listesi çalarken duraklatır veya sürdürür.
- **"Oynat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionView.axaml#L24) · çalışan kod: [`PlayAll`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L100)
- **"Karıştır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionView.axaml#L25) · çalışan kod: [`ShuffleAll`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L107)
- **"Favorilere ekle / çıkar (kalp)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionView.axaml#L26) · çalışan kod: [`ToggleFavoriteAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L178)
- **"Güncelle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionView.axaml#L31) · çalışan kod: [`EditAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L181)
- **"Dışa aktar"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionView.axaml#L33) · çalışan kod: [`ExportAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L175)
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionView.axaml#L35) · çalışan kod: [`DeleteAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L184)

<a id="songpageview"></a>

### Şarkı sayfası

Dosya: [Views/SongPageView.axaml](../src/Mulip.Desktop/Views/SongPageView.axaml)

- **"Oynat / duraklat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L25) · çalışan kod: [`PlayArtwork`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L310) — Kapaktaki düğme: çalan şarkıda duraklatır veya sürdürür, ötekilerde baştan çalar.
- **"Favorilere ekle / çıkar"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L28) · çalışan kod: [`ToggleFavoriteAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L335)
- **"Güncelle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L32) · çalışan kod: [`EditAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L329)
- **"Şarkı sözlerini düzenle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L33) · çalışan kod: [`EditLyricsAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L353)
- **"Sıradaki çalsın"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L37) · çalışan kod: [`PlayNext`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L323)
- **"Kuyruğa ekle"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L38) · çalışan kod: [`Enqueue`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L326)
- **"Albümden çıkar"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L41) · çalışan kod: [`RemoveFromAlbumAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L341)
- **"Dışa aktar"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L44) · çalışan kod: [`ExportAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L348) — Müzik dosyası olan en az bir şarkı seçiliyse görünür; dosyası olmayanlar raporda belirtilir.
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongPageView.axaml#L48) · çalışan kod: [`TrashAsync`](../src/Mulip.Desktop/ViewModels/SongListViewModel.cs#L332)

<a id="collectionpageview"></a>

### Albümler ve Çalma Listeleri

Dosya: [Views/CollectionPageView.axaml](../src/Mulip.Desktop/Views/CollectionPageView.axaml)

- **"Yeni albüm / liste ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionPageView.axaml#L9) · çalışan kod: [`AddAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L367)
- **"Varsayılan sıraya dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionPageView.axaml#L21) · çalışan kod: [`ResetOrderAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L383)

<a id="shelfpageview"></a>

### Tümü sayfası

Dosya: [Views/ShelfPageView.axaml](../src/Mulip.Desktop/Views/ShelfPageView.axaml)

- **"Tümünü çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ShelfPageView.axaml#L9) · çalışan kod: [`PlayAll`](../src/Mulip.Desktop/ViewModels/HomeViewModel.cs#L373)

<a id="artistview"></a>

### Sanatçı sayfası

Dosya: [Views/ArtistView.axaml](../src/Mulip.Desktop/Views/ArtistView.axaml)

- **"Fotoğrafı değiştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L11) · çalışan kod: [`ChangePhotoAsync`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L338) — Yeni ana fotoğraf; eskisi Çöp Kutusu'na gider.
- **"Bu liste çalıyor; duraklatmak veya sürdürmek için basın"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L15) · çalışan kod: [`TogglePlayback`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L104) — Kapaktaki hoparlör: bu sayfanın listesi çalarken duraklatır veya sürdürür.
- **"Oynat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L27) · çalışan kod: [`PlayAll`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L100)
- **"Karıştır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L28) · çalışan kod: [`ShuffleAll`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L107)
- **"Favorilere ekle / çıkar (kalp)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L29) · çalışan kod: [`ToggleFavoriteAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L178)
- **"Güncelle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L34) · çalışan kod: [`EditAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L181)
- **"Profili Sıfırla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L36) · çalışan kod: [`ResetAsync`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L356)
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L37) · çalışan kod: [`DeleteAsync`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L184)
- **"Görsel Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L52) · çalışan kod: [`AddGalleryImageAsync`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L341)
- **"Aç"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L64) · çalışan kod: [`OpenImageAsync`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L352)
- **"Ana fotoğraf yap"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L65) · çalışan kod: [`MakeMainAsync`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L344)
- **"Sil"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistView.axaml#L66) · çalışan kod: [`RemoveImageAsync`](../src/Mulip.Desktop/ViewModels/DetailPages.cs#L348)

<a id="favoritesview"></a>

### Favoriler

Dosya: [Views/FavoritesView.axaml](../src/Mulip.Desktop/Views/FavoritesView.axaml)

- **"Tümünü çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FavoritesView.axaml#L9) · çalışan kod: [`PlayAll`](../src/Mulip.Desktop/ViewModels/CollectionPages.cs#L497)

<a id="videosview"></a>

### Videolar

Dosya: [Views/VideosView.axaml](../src/Mulip.Desktop/Views/VideosView.axaml)

- **"Video Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideosView.axaml#L9) · çalışan kod: [`AddAsync`](../src/Mulip.Desktop/ViewModels/VideosViewModel.cs#L87)
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideosView.axaml#L29) · çalışan kod: [`CancelImport`](../src/Mulip.Desktop/ViewModels/VideosViewModel.cs#L99)
- **"Bitenleri Temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideosView.axaml#L38) · çalışan kod: [`ClearImports`](../src/Mulip.Desktop/ViewModels/VideosViewModel.cs#L102)
- **"Çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideosView.axaml#L62) · çalışan kod: [`Play`](../src/Mulip.Desktop/ViewModels/VideosViewModel.cs#L90)
- **"Güncelle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideosView.axaml#L66) · çalışan kod: [`EditAsync`](../src/Mulip.Desktop/ViewModels/VideosViewModel.cs#L93)
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideosView.axaml#L70) · çalışan kod: [`DeleteAsync`](../src/Mulip.Desktop/ViewModels/VideosViewModel.cs#L96)

<a id="historyview"></a>

### Dinleme Geçmişi

Dosya: [Views/HistoryView.axaml](../src/Mulip.Desktop/Views/HistoryView.axaml)

- **"Seçilenleri sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HistoryView.axaml#L20) · çalışan kod: [`DeleteSelectedAsync`](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L227)
- **"Tümünü sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HistoryView.axaml#L21) · çalışan kod: [`DeleteAllAsync`](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L231) — Şarkılar, sanatçılar ve dosyalar etkilenmez; istatistikler yeniden hesaplanır.
- **"Filtreleri temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HistoryView.axaml#L65) · çalışan kod: [`ClearFilters`](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L210)
- **"Daha eskileri göster"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HistoryView.axaml#L67) · çalışan kod: [`ShowMore`](../src/Mulip.Desktop/ViewModels/HistoryViewModel.cs#L203)

<a id="trashview"></a>

### Çöp Kutusu

Dosya: [Views/TrashView.axaml](../src/Mulip.Desktop/Views/TrashView.axaml)

- **"Çöp Kutusunu Boşalt"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/TrashView.axaml#L9) · çalışan kod: [`EmptyTrashAsync`](../src/Mulip.Desktop/ViewModels/TrashViewModel.cs#L176)
- **"Geri Yükle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/TrashView.axaml#L28) · çalışan kod: [`RestoreCheckedAsync`](../src/Mulip.Desktop/ViewModels/TrashViewModel.cs#L167)
- **"Kalıcı Olarak Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/TrashView.axaml#L29) · çalışan kod: [`DeleteCheckedAsync`](../src/Mulip.Desktop/ViewModels/TrashViewModel.cs#L173)
- **"Geri Yükle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/TrashView.axaml#L62) · çalışan kod: [`RestoreAsync`](../src/Mulip.Desktop/ViewModels/TrashViewModel.cs#L164)
- **"Kalıcı Olarak Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/TrashView.axaml#L64) · çalışan kod: [`DeletePermanentlyAsync`](../src/Mulip.Desktop/ViewModels/TrashViewModel.cs#L170)

<a id="importview"></a>

### İçe Aktar

Dosya: [Views/ImportView.axaml](../src/Mulip.Desktop/Views/ImportView.axaml)

- **"Dosya Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L26) · çalışan kod: [`PickFilesAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L224)
- **"Klasör Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L28) · çalışan kod: [`PickFolderAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L228)
- **"Tümünü onayla / onayı kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L30) · çalışan kod: [`ToggleAllApproved`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L237)
- **"Listeyi Temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L32) · çalışan kod: [`ClearRows`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L255)
- **"Listeden çıkar"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L72) · çalışan kod: [`RemoveRow`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L252)
- **"Kapak Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L108) · çalışan kod: [`ChooseArtworkAsync`](../src/Mulip.Desktop/ViewModels/ImportEditorViewModel.cs#L151)
- **"Uygula"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L110) · çalışan kod: [`Apply`](../src/Mulip.Desktop/ViewModels/ImportEditorViewModel.cs#L160)
- **"İçe Aktarmayı Başlat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L122) · çalışan kod: [`StartAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L262)
- **"Durdur"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L156) · çalışan kod: [`Stop`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L281)
- **"Kaldığı Yerden Devam Et"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L162) · çalışan kod: [`Resume`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L284)
- **"Aktarılanlarla Bitir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L163) · çalışan kod: [`FinishAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L306)
- **"Bütün Oturumu Geri Al"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L164) · çalışan kod: [`RollBackAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L287)
- **"Kütüphaneye Git"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L183) · çalışan kod: [`GoToLibraryAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L315)
- **"Başarısızları Yeniden Dene"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L184) · çalışan kod: [`RetryFailedAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L309)
- **"Yeni İçe Aktarma"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImportView.axaml#L186) · çalışan kod: [`NewImportAsync`](../src/Mulip.Desktop/ViewModels/ImportViewModel.cs#L312)

<a id="mixview"></a>

### Smart Mix

Dosya: [Views/MixView.axaml](../src/Mulip.Desktop/Views/MixView.axaml)

- **"Smart Mix başlat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MixView.axaml#L9) · çalışan kod: [`Start`](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L227)
- **"Çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MixView.axaml#L46) · çalışan kod: [`PlaySuggestion`](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L240)
- **"Kuyruğa ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MixView.axaml#L51) · çalışan kod: [`EnqueueSuggestion`](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L243)
- **"Bu öneriyi gizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MixView.axaml#L56) · çalışan kod: [`HideSuggestionAsync`](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L246)
- **"Varsayılana dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MixView.axaml#L70) · çalışan kod: [`ResetAsync`](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L257)
- **"Tür ilişkileri"** grafik — [ekrandaki yeri](../src/Mulip.Desktop/Views/MixView.axaml#L77) · çalışan kod: [`Select`](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L220)
- **"Mulip'in değerine dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MixView.axaml#L97) · çalışan kod: [`ResetAsync`](../src/Mulip.Desktop/ViewModels/MixViewModel.cs#L60)

<a id="statisticsview"></a>

### İstatistikler

Dosya: [Views/StatisticsView.axaml](../src/Mulip.Desktop/Views/StatisticsView.axaml)

- **"Dinleme geçmişi"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L22) · çalışan kod: [`OpenHistory`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L331)
- **"Yıl özeti"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L23) · çalışan kod: [`OpenYearAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L347)
- **"Hedef ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L66) · çalışan kod: [`AddGoalAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L350)
- **"Hedefi düzenle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L78) · çalışan kod: [`EditGoalAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L353)
- **"Hedefi sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L83) · çalışan kod: [`RemoveGoalAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L362)
- **"Tamamlananları temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L95) · çalışan kod: [`ClearCompletionsAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L372)
- **"Tablo olarak göster"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L118) · çalışan kod: [`ToggleTable`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L102)
- **"Yukarı taşı"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L119) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L105)
- **"Aşağı taşı"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L120) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L105)
- **"Grafiği kaldır"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L121) · çalışan kod: [`RemoveAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L108)
- **OpenCommand _(yazısız)_** öğe — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L130) · çalışan kod: [`Open`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L99) — Sıralamadaki öğeyi açar: sanatçı ve albüm sayfasını gösterir, şarkıyı çalar, türün şarkılarını listeler.
- **$parent[ItemsControl].((vm:StatisticsCardViewModel)DataContext).OpenCommand _(yazısız)_** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L137) · çalışan kod: [`Open`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L99) — Sıralamadaki öğeyi açar: sanatçı ve albüm sayfasını gösterir, şarkıyı çalar, türün şarkılarını listeler.
- **"Grafik ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L154) · çalışan kod: [`AddCardAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L337)
- **"Varsayılan düzen"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsView.axaml#L155) · çalışan kod: [`ResetBoardAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L334)

<a id="collectionstatisticsview"></a>

### Albüm / liste istatistikleri

Dosya: [Views/CollectionStatisticsView.axaml](../src/Mulip.Desktop/Views/CollectionStatisticsView.axaml)

- **"Listedeki şarkı (oynatır)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionStatisticsView.axaml#L17) · çalışan kod: [`Play`](../src/Mulip.Desktop/ViewModels/CollectionStatisticsViewModel.cs#L77)

<a id="yearsummaryview"></a>

### Yıl özeti

Dosya: [Views/YearSummaryView.axaml](../src/Mulip.Desktop/Views/YearSummaryView.axaml)

- **"Kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/YearSummaryView.axaml#L50) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)

<a id="settingsview"></a>

### Ayarlar

Dosya: [Views/SettingsView.axaml](../src/Mulip.Desktop/Views/SettingsView.axaml)

- **"Fotoğraf seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L21) · çalışan kod: [`ChangePhotoAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L125) — Seçilen görselin küçültülmüş kopyası hesaba şifreli yazılır; kaynak dosya değişmez.
- **"Fotoğrafı kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L22) · çalışan kod: [`RemovePhotoAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L145)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L32) · çalışan kod: [`SaveProfileAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L107)
- **"Parola koy"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L49) · çalışan kod: [`SetPlainPasswordAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L179)
- **"Parolayı değiştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L51) · çalışan kod: [`SetPlainPasswordAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L179)
- **"Parolayı kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L53) · çalışan kod: [`RemovePlainPasswordAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L195)
- **"Beni hatırlamayı kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L60) · çalışan kod: [`ForgetPasswordAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L205)
- **"Ana Parolayı Değiştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L70) · çalışan kod: [`ChangePasswordAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L224)
- **"Yedekleme Parolasını Değiştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L72) · çalışan kod: [`ChangeBackupPasswordAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L227)
- **"Kurtarma Anahtarını Yenile"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L74) · çalışan kod: [`RenewRecoveryKeyAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L230)
- **"Ana Şifreleme Anahtarını Yenile"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L76) · çalışan kod: [`RenewMasterKeyAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L173)
- **"Beni hatırlamayı kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L83) · çalışan kod: [`ForgetPasswordAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L205)
- **"Yetkiyi Kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L93) · çalışan kod: [`RevokeAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L239)
- **"Yedekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L113) · çalışan kod: [`BackUpAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L164)
- **"Yedekten Geri Yükle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L114) · çalışan kod: [`RestoreBackupAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L167)
- **"Hesap Klasörünü Taşı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L125) · çalışan kod: [`MoveFolderAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L170)
- **"Hesabı Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L126) · çalışan kod: [`DeleteAccountAsync`](../src/Mulip.Desktop/ViewModels/AccountSettingsViewModel.cs#L176)
- **"Açılış ekranında seçtiğiniz rengi bu hesaba uygular."** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L170) · çalışan kod: [`UseMainAccent`](../src/Mulip.Desktop/ViewModels/AppearanceViewModel.cs#L228) — Hesabın rengini açılış ekranında seçilen ana renge çevirir.
- **"Varsayılan renge dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L177) · çalışan kod: [`ResetAccent`](../src/Mulip.Desktop/ViewModels/AppearanceViewModel.cs#L235)
- **"Dinle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L220) · çalışan kod: [`TrySound`](../src/Mulip.Desktop/ViewModels/NotificationSettingsViewModel.cs#L90)
- **"Geçmişi temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L228) · çalışan kod: [`ClearAsync`](../src/Mulip.Desktop/ViewModels/NotificationSettingsViewModel.cs#L127)
- **"Yukarı taşı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L264) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/SidePanel.cs#L95)
- **"Aşağı taşı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L268) · çalışan kod: [`MoveAsync`](../src/Mulip.Desktop/ViewModels/SidePanel.cs#L95)
- **"İstatistikleri sıfırla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L286) · çalışan kod: [`ResetStatisticsAsync`](../src/Mulip.Desktop/ViewModels/ListeningSettingsViewModel.cs#L187) — Geçmiş silinmez; istatistik bu andan sonrasını sayar.
- **"Bütün geçmişi yeniden say"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L287) · çalışan kod: [`RestoreStatisticsAsync`](../src/Mulip.Desktop/ViewModels/ListeningSettingsViewModel.cs#L197)
- **"Dışa aktar…"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L316) · çalışan kod: [`ExportAsync`](../src/Mulip.Desktop/ViewModels/ListeningSettingsViewModel.cs#L200)
- **"Profil Olarak Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L342) · çalışan kod: [`SaveEqualizer`](../src/Mulip.Desktop/ViewModels/SettingsViewModel.cs#L183)
- **"Profili Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L346) · çalışan kod: [`DeleteEqualizer`](../src/Mulip.Desktop/ViewModels/SettingsViewModel.cs#L193)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L413) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/GenreSettingsViewModel.cs#L59)
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L415) · çalışan kod: [`DeleteAsync`](../src/Mulip.Desktop/ViewModels/GenreSettingsViewModel.cs#L63)
- **"Tür Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L424) · çalışan kod: [`AddAsync`](../src/Mulip.Desktop/ViewModels/GenreSettingsViewModel.cs#L49)
- **"Bütünlüğü denetle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L448) · çalışan kod: [`CheckAsync`](../src/Mulip.Desktop/ViewModels/IntegrityViewModel.cs#L62)
- **"Dışa aktar…"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L492) · çalışan kod: [`ExportAsync`](../src/Mulip.Desktop/ViewModels/ErrorReportsViewModel.cs#L54)
- **"E-posta ile bildir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L493) · çalışan kod: [`SendMailAsync`](../src/Mulip.Desktop/ViewModels/ErrorReportsViewModel.cs#L82) — E-posta uygulamasını açar; raporu kullanıcı kendisi ekler.
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L494) · çalışan kod: [`Clear`](../src/Mulip.Desktop/ViewModels/ErrorReportsViewModel.cs#L68)
- **"Demo Verilerini Sıfırla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SettingsView.axaml#L519) · çalışan kod: [`ResetDemoAsync`](../src/Mulip.Desktop/ViewModels/SettingsViewModel.cs#L104)

<a id="helpview"></a>

### Yardım

Dosya: [Views/HelpView.axaml](../src/Mulip.Desktop/Views/HelpView.axaml)

- **"Baştan göster"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HelpView.axaml#L53) · çalışan kod: [`RestartHintsAsync`](../src/Mulip.Desktop/ViewModels/HelpViewModel.cs#L69)

<a id="licensesview"></a>

### Lisanslar

Dosya: [Views/LicensesView.axaml](../src/Mulip.Desktop/Views/LicensesView.axaml)

- **"Kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LicensesView.axaml#L33) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)

## Oynatıcı

<a id="playerbar"></a>

### Alttaki oynatıcı çubuğu

Dosya: [Views/PlayerBar.axaml](../src/Mulip.Desktop/Views/PlayerBar.axaml)

- **"Çalan şarkının adı (şarkı sayfasına gider)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L16) · çalışan kod: [`OpenSong`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L378) — Çalan şarkının sayfasını açar.
- **"Çalan şarkının sanatçısı (sanatçıya gider)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L19) · çalışan kod: [`OpenArtist`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L370)
- **"Favori (kalp)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L24) · çalışan kod: [`ToggleFavoriteAsync`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L367)
- **"Karıştır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L39) · çalışan kod: [`CycleShuffle`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L280)
- **"Önceki şarkı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L46) · çalışan kod: [`Previous`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L274)
- **"Oynat / duraklat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L50) · çalışan kod: [`TogglePlay`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L268)
- **"Sonraki şarkı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L57) · çalışan kod: [`Next`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L271)
- **"Tekrarla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L61) · çalışan kod: [`CycleRepeat`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L290)
- **"Şarkıdaki konum"** ilerleme çubuğu — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L71) · çalışan kod: [`Seek`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L293)
- **"Sesi kapat / aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L80) · çalışan kod: [`ToggleMute`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L277)
- **"Tam ekran"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L90) · çalışan kod: [`EnterFullScreen`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L385)
- **"Sağ paneli aç/kapat (simge)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayerBar.axaml#L94) · çalışan kod: [`ToggleSidePanelAsync`](../src/Mulip.Desktop/ViewModels/ShellViewModel.cs#L555)

<a id="nowplayingview"></a>

### Şimdi Çalıyor paneli

Dosya: [Views/NowPlayingView.axaml](../src/Mulip.Desktop/Views/NowPlayingView.axaml)

- **"Listeyi açar ve şarkının satırına gider"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/NowPlayingView.axaml#L14) · çalışan kod: [`OpenSource`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L134)
- **"Şarkının videosu"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/NowPlayingView.axaml#L31) · çalışan kod: [`OpenSongVideo`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L319)
- **"Video Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/NowPlayingView.axaml#L42) · çalışan kod: [`AddVideoAsync`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L311)

<a id="playingartistview"></a>

### Çalan sanatçı paneli

Dosya: [Views/PlayingArtistView.axaml](../src/Mulip.Desktop/Views/PlayingArtistView.axaml)

- **"Sanatçıya git"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlayingArtistView.axaml#L17) · çalışan kod: [`Open`](../src/Mulip.Desktop/ViewModels/SidePanel.cs#L70)

<a id="queueview"></a>

### Sıradakiler (çalma sırası)

Dosya: [Views/QueueView.axaml](../src/Mulip.Desktop/Views/QueueView.axaml)

- **"Temizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/QueueView.axaml#L9) · çalışan kod: [`ClearQueue`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L324)
- **"Yeniden oluştur"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/QueueView.axaml#L14) · çalışan kod: [`RebuildMix`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L284) — Çalan şarkı ve elle eklenenler yerinde kalır, gerisi yeniden seçilir.
- **"Yeniden karıştır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/QueueView.axaml#L19) · çalışan kod: [`Reshuffle`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L287)
- **"Kuyruktan çıkar"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/QueueView.axaml#L58) · çalışan kod: [`RemoveQueueItem`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L317)

<a id="lyricsview"></a>

### Şarkı sözleri paneli

Dosya: [Views/LyricsView.axaml](../src/Mulip.Desktop/Views/LyricsView.axaml)

- **"Düzenle"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsView.axaml#L59) · çalışan kod: [`EditAsync`](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L198)
- **"Yeni sürüm ekle"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsView.axaml#L60) · çalışan kod: [`AddAsync`](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L195)
- **"Dışa aktar"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsView.axaml#L61) · çalışan kod: [`ExportAsync`](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L204)
- **"Sil"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsView.axaml#L62) · çalışan kod: [`DeleteAsync`](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L201)
- **"Şarkı Sözü Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsView.axaml#L79) · çalışan kod: [`AddAsync`](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L195)
- **"Söz satırı (şarkıyı o satıra sarar)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsView.axaml#L88) · çalışan kod: [`Seek`](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L184)
- **"Aktif Satıra Dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsView.axaml#L97) · çalışan kod: [`ReturnToActive`](../src/Mulip.Desktop/ViewModels/LyricsViewModel.cs#L177)

<a id="fullscreenplayerview"></a>

### Tam ekran oynatıcı

Dosya: [Views/FullScreenPlayerView.axaml](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml)

- **"Şarkıdaki konum"** ilerleme çubuğu — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L66) · çalışan kod: [`Seek`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L293)
- **"Kuyruğu göster veya gizle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L73) · çalışan kod: [`ToggleFullScreenQueue`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L391)
- **"Tam ekrandan çık (Esc)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L78) · çalışan kod: [`LeaveFullScreen`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L388)
- **"Favori (kalp)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L85) · çalışan kod: [`ToggleFavoriteAsync`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L367)
- **"Karıştır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L96) · çalışan kod: [`CycleShuffle`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L280)
- **"Önceki şarkı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L103) · çalışan kod: [`Previous`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L274)
- **"Oynat / duraklat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L107) · çalışan kod: [`TogglePlay`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L268)
- **"Sonraki şarkı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L114) · çalışan kod: [`Next`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L271)
- **"Tekrarla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L118) · çalışan kod: [`CycleRepeat`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L290)
- **"Sesi kapat / aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L129) · çalışan kod: [`ToggleMute`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L277)
- **"Canvas seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L150) · çalışan kod: [`SelectAsync`](../src/Mulip.Desktop/ViewModels/CanvasViewModel.cs#L113)
- **"Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L152) · çalışan kod: [`DeleteAsync`](../src/Mulip.Desktop/ViewModels/CanvasViewModel.cs#L116)
- **"Canvas Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L160) · çalışan kod: [`AddAsync`](../src/Mulip.Desktop/ViewModels/CanvasViewModel.cs#L110)
- **"Hareketi Oynat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L161) · çalışan kod: [`PlayByHand`](../src/Mulip.Desktop/ViewModels/CanvasViewModel.cs#L119)
- **"Şarkı Sözleri"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L168) · çalışan kod: [`ToggleFullScreenLyrics`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L394)

<a id="sleeptimerbutton"></a>

### Uyku zamanlayıcısı düğmesi

Dosya: [Views/SleepTimerButton.axaml](../src/Mulip.Desktop/Views/SleepTimerButton.axaml)

- **"15 dakika"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerButton.axaml#L11) · çalışan kod: [`SleepAfter`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L347)
- **"30 dakika"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerButton.axaml#L12) · çalışan kod: [`SleepAfter`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L347)
- **"45 dakika"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerButton.axaml#L13) · çalışan kod: [`SleepAfter`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L347)
- **"60 dakika"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerButton.axaml#L14) · çalışan kod: [`SleepAfter`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L347)
- **"Şarkı bitince"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerButton.axaml#L15) · çalışan kod: [`SleepAtEndOfTrack`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L351)
- **"Özel süre veya saat…"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerButton.axaml#L16) · çalışan kod: [`SleepCustomAsync`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L357)
- **"Zamanlayıcıyı kapat"** menü — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerButton.axaml#L18) · çalışan kod: [`CancelSleep`](../src/Mulip.Desktop/ViewModels/PlayerViewModel.cs#L354)

<a id="sleeptimerview"></a>

### Uyku zamanlayıcısı

Dosya: [Views/SleepTimerView.axaml](../src/Mulip.Desktop/Views/SleepTimerView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerView.axaml#L15) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Başlat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SleepTimerView.axaml#L16) · çalışan kod: [`Start`](../src/Mulip.Desktop/ViewModels/SleepTimerViewModel.cs#L23)

<a id="videoplayerview"></a>

### Video oynatıcı

Dosya: [Views/VideoPlayerView.axaml](../src/Mulip.Desktop/Views/VideoPlayerView.axaml)

- **"Küçük pencere"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L25) · çalışan kod: [`TogglePictureInPicture`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L315)
- **"Videonun tam ekranı"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L29) · çalışan kod: [`ToggleFullScreen`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L312)
- **"Videoyu kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L33) · çalışan kod: [`Close`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L346)
- **"Oynat / duraklat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L48) · çalışan kod: [`TogglePlay`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L267)
- **"Video konumu"** ilerleme çubuğu — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L55) · çalışan kod: [`Seek`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L281)
- **"Sesi kapat / aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L58) · çalışan kod: [`ToggleMute`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L305)
- **"Notu Düzenle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L73) · çalışan kod: [`EditNote`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L322)
- **"Video notundaki zaman bağlantısı"** bağlantılı not — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L77) · çalışan kod: [`OpenTime`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L293) — Nottaki zamana gider ve oynatır; bitiş sınırı oluşturmaz.
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L86) · çalışan kod: [`CancelNote`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L329)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L87) · çalışan kod: [`SaveNoteAsync`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L336)
- **"Şu Anki Zamanı Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoPlayerView.axaml#L89) · çalışan kod: [`InsertTime`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L333) — Videonun o anki zamanını nota ekler.

<a id="pictureinpicturewindow"></a>

### Küçük video penceresi

Dosya: [Views/PictureInPictureWindow.axaml](../src/Mulip.Desktop/Views/PictureInPictureWindow.axaml)

- **"Mulip'e dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PictureInPictureWindow.axaml#L17) · çalışan kod: [`TogglePictureInPicture`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L315)
- **"Videoyu kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PictureInPictureWindow.axaml#L21) · çalışan kod: [`Close`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L346)
- **"Oynat / duraklat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PictureInPictureWindow.axaml#L29) · çalışan kod: [`TogglePlay`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L267)
- **"Video konumu"** ilerleme çubuğu — [ekrandaki yeri](../src/Mulip.Desktop/Views/PictureInPictureWindow.axaml#L35) · çalışan kod: [`Seek`](../src/Mulip.Desktop/ViewModels/VideoPlayerViewModel.cs#L281)

<a id="imageviewerview"></a>

### Görsel görüntüleyici

Dosya: [Views/ImageViewerView.axaml](../src/Mulip.Desktop/Views/ImageViewerView.axaml)

- **"Bildirimi kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImageViewerView.axaml#L9) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Önceki görsel"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImageViewerView.axaml#L17) · çalışan kod: [`Previous`](../src/Mulip.Desktop/ViewModels/LibraryForms.cs#L286)
- **"Sonraki görsel"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ImageViewerView.axaml#L22) · çalışan kod: [`Next`](../src/Mulip.Desktop/ViewModels/LibraryForms.cs#L289)

## Formlar

<a id="songformview"></a>

### Şarkı ekle / düzenle

Dosya: [Views/SongFormView.axaml](../src/Mulip.Desktop/Views/SongFormView.axaml)

- **"Kapak Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongFormView.axaml#L84) · çalışan kod: [`ChooseAsync`](../src/Mulip.Desktop/ViewModels/SongFormViewModel.cs#L37)
- **"Kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongFormView.axaml#L85) · çalışan kod: [`Remove`](../src/Mulip.Desktop/ViewModels/SongFormViewModel.cs#L46)
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongFormView.axaml#L105) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/SongFormView.axaml#L107) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/SongFormViewModel.cs#L178)

<a id="bulkeditview"></a>

### Toplu düzenleme

Dosya: [Views/BulkEditView.axaml](../src/Mulip.Desktop/Views/BulkEditView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/BulkEditView.axaml#L31) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/BulkEditView.axaml#L32) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/LibraryForms.cs#L232)

<a id="artistformview"></a>

### Sanatçı düzenle

Dosya: [Views/ArtistFormView.axaml](../src/Mulip.Desktop/Views/ArtistFormView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistFormView.axaml#L40) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ArtistFormView.axaml#L41) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/LibraryForms.cs#L101)

<a id="collectionformview"></a>

### Albüm / liste düzenle

Dosya: [Views/CollectionFormView.axaml](../src/Mulip.Desktop/Views/CollectionFormView.axaml)

- **"Kapak Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionFormView.axaml#L27) · çalışan kod: [`ChooseAsync`](../src/Mulip.Desktop/ViewModels/SongFormViewModel.cs#L37)
- **"Kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionFormView.axaml#L28) · çalışan kod: [`Remove`](../src/Mulip.Desktop/ViewModels/SongFormViewModel.cs#L46)
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionFormView.axaml#L35) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CollectionFormView.axaml#L36) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/LibraryForms.cs#L40)

<a id="videoformview"></a>

### Video düzenle

Dosya: [Views/VideoFormView.axaml](../src/Mulip.Desktop/Views/VideoFormView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoFormView.axaml#L27) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/VideoFormView.axaml#L28) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/VideosViewModel.cs#L156)

<a id="canvasformview"></a>

### Canvas ekle

Dosya: [Views/CanvasFormView.axaml](../src/Mulip.Desktop/Views/CanvasFormView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CanvasFormView.axaml#L25) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Canvas Yap"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/CanvasFormView.axaml#L26) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/CanvasViewModel.cs#L251)

<a id="lyricseditorview"></a>

### Söz düzenleyici

Dosya: [Views/LyricsEditorView.axaml](../src/Mulip.Desktop/Views/LyricsEditorView.axaml)

- **"Geri al"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L22) · çalışan kod: [`Undo`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L312)
- **"Yinele"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L25) · çalışan kod: [`Redo`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L315)
- **"Dosyadan Al"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L28) · çalışan kod: [`ImportAsync`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L205)
- **"Oynat / duraklat (söz düzenleyicide)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L43) · çalışan kod: [`TogglePlay`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L225) — Şarkıyı çalar veya duraklatır. Başka şarkı çalıyorsa kuyruk bozulmadan bu şarkıya geçilir.
- **"Zaman Bas"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L50) · çalışan kod: [`Stamp`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L243) — Çalma konumunu seçili satıra yazar ve sonraki satıra geçer.
- **"Satırı Çal"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L51) · çalışan kod: [`PlayLine`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L259)
- **"−0,1"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L52) · çalışan kod: [`Nudge`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L276)
- **"+0,1"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L53) · çalışan kod: [`Nudge`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L276)
- **"Satır Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L76) · çalışan kod: [`InsertLine`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L296)
- **"Satırı Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L77) · çalışan kod: [`RemoveLine`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L304)
- **"Zamanı Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L78) · çalışan kod: [`ClearTime`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L285)
- **"Tüm Zamanları Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L79) · çalışan kod: [`ClearTimes`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L289) — Bütün zamanları siler ve baştan eşlemeye hazırlar.
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L85) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L86) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L187)
- **"Kaydetmeden Çık"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L91) · çalışan kod: [`Discard`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L181)
- **"Düzenlemeye Dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/LyricsEditorView.axaml#L92) · çalışan kod: [`KeepEditing`](../src/Mulip.Desktop/ViewModels/LyricsEditorViewModel.cs#L184)

<a id="goalformview"></a>

### Dinleme hedefi

Dosya: [Views/GoalFormView.axaml](../src/Mulip.Desktop/Views/GoalFormView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/GoalFormView.axaml#L16) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/GoalFormView.axaml#L17) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L539)

<a id="statisticscardformview"></a>

### İstatistik kartı

Dosya: [Views/StatisticsCardFormView.axaml](../src/Mulip.Desktop/Views/StatisticsCardFormView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsCardFormView.axaml#L18) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Ekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/StatisticsCardFormView.axaml#L19) · çalışan kod: [`Add`](../src/Mulip.Desktop/ViewModels/StatisticsViewModel.cs#L502)

<a id="musicexportview"></a>

### Müziği dışa aktar

Dosya: [Views/MusicExportView.axaml](../src/Mulip.Desktop/Views/MusicExportView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MusicExportView.axaml#L21) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Yer Seç ve Aktar"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MusicExportView.axaml#L22) · çalışan kod: [`StartAsync`](../src/Mulip.Desktop/ViewModels/MusicExportViewModel.cs#L69)

<a id="confirmdialogview"></a>

### Onay penceresi

Dosya: [Views/ConfirmDialogView.axaml](../src/Mulip.Desktop/Views/ConfirmDialogView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ConfirmDialogView.axaml#L13) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Onayla (metni duruma göre değişir)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ConfirmDialogView.axaml#L15) · çalışan kod: [`Confirm`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L50)

## Hesaplar, açılış ve yedek

<a id="welcomeview"></a>

### Açılış ekranı (Hoş geldiniz)

Dosya: [Views/WelcomeView.axaml](../src/Mulip.Desktop/Views/WelcomeView.axaml)

- **"English"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L20) · çalışan kod: [`SwitchLanguageAsync`](../src/Mulip.Desktop/ViewModels/WelcomeViewModel.cs#L294)
- **"Hesabı kilitle (simge)"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L99) · çalışan kod: [`LockAsync`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L119) — Kilidi açık bırakılan veya hatırlanan hesabı, sorduktan sonra kilitler; bir sonraki açılışta parola sorulur (1.1.2). "Tekrar gösterme" seçilen hesapta sorulmaz. Kilitli hesapta yapılacak iş yoktur.
- **"Aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L107) · çalışan kod: [`OpenAsync`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L112)
- **"Yerini Göster"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L110) · çalışan kod: [`LocateAsync`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L176)
- **"Listeden kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L113) · çalışan kod: [`RemoveAsync`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L189)
- **"Yeni Hesap Oluştur"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L149) · çalışan kod: [`Create`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L148)
- **"Mevcut Hesap Klasörünü Aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L152) · çalışan kod: [`AddFolderAsync`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L157)
- **"Yedekten Geri Yükle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L154) · çalışan kod: [`Restore`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L151)
- **"Demo'yu aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L156) · çalışan kod: [`OpenDemoAsync`](../src/Mulip.Desktop/ViewModels/WelcomeHomeViewModel.cs#L154)
- **"Parolamı unuttum"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L177) · çalışan kod: [`Forgot`](../src/Mulip.Desktop/ViewModels/PlainUnlockViewModel.cs#L81)
- **"Geri"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L198) · çalışan kod: [`Back`](../src/Mulip.Desktop/ViewModels/PlainUnlockViewModel.cs#L122)
- **"Hesabı Aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L200) · çalışan kod: [`OpenAsync`](../src/Mulip.Desktop/ViewModels/PlainUnlockViewModel.cs#L63)
- **"Parolayı sıfırla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L202) · çalışan kod: [`ResetAsync`](../src/Mulip.Desktop/ViewModels/PlainUnlockViewModel.cs#L87)
- **"Hesaplara dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L223) · çalışan kod: [`Back`](../src/Mulip.Desktop/ViewModels/UnlockViewModel.cs#L50)
- **"Hesabı Aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L225) · çalışan kod: [`OpenAsync`](../src/Mulip.Desktop/ViewModels/UnlockViewModel.cs#L30)
- **"Başka Yer Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L300) · çalışan kod: [`ChooseLocationAsync`](../src/Mulip.Desktop/ViewModels/CreateAccountViewModel.cs#L133)
- **"Geri"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L307) · çalışan kod: [`Back`](../src/Mulip.Desktop/ViewModels/CreateAccountViewModel.cs#L250)
- **"Devam"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L309) · çalışan kod: [`ContinueAsync`](../src/Mulip.Desktop/ViewModels/CreateAccountViewModel.cs#L143)
- **"Başka Yer Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L374) · çalışan kod: [`ChooseLocationAsync`](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L150)
- **"Geri"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L380) · çalışan kod: [`Back`](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L259)
- **"Devam"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L381) · çalışan kod: [`ContinueAsync`](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L160)
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L383) · çalışan kod: [`CancelRestore`](../src/Mulip.Desktop/ViewModels/RestoreViewModel.cs#L216)
- **"Geri"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L399) · çalışan kod: [`Back`](../src/Mulip.Desktop/ViewModels/RecoveryKeyViewModel.cs#L111) — Geri dönülürse bu anahtar atılır; devam edilince yenisi üretilir.
- **"Hesabı oluştur / geri yükle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L401) · çalışan kod: [`CreateAsync`](../src/Mulip.Desktop/ViewModels/RecoveryKeyViewModel.cs#L89)
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/WelcomeView.axaml#L403) · çalışan kod: [`CreateAsync`](../src/Mulip.Desktop/ViewModels/RecoveryKeyViewModel.cs#L89) — Süren `CreateAsync` işlemini yarıda keser (iptal komutunu kütüphane kendisi üretir).

<a id="profilepicker"></a>

### Hesap seçici

Dosya: [Views/ProfilePicker.axaml](../src/Mulip.Desktop/Views/ProfilePicker.axaml)

- **"Kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ProfilePicker.axaml#L19) · çalışan kod: [`Remove`](../src/Mulip.Desktop/ViewModels/ProfilePickerViewModel.cs#L115)

<a id="credentialview"></a>

### Parola / kurtarma anahtarı girişi

Dosya: [Views/CredentialView.axaml](../src/Mulip.Desktop/Views/CredentialView.axaml)

- **"Ana parola"** seçenek — [ekrandaki yeri](../src/Mulip.Desktop/Views/CredentialView.axaml#L16) · çalışan kod: [`Use`](../src/Mulip.Desktop/ViewModels/CredentialViewModel.cs#L46)
- **"Yedekleme parolası"** seçenek — [ekrandaki yeri](../src/Mulip.Desktop/Views/CredentialView.axaml#L19) · çalışan kod: [`Use`](../src/Mulip.Desktop/ViewModels/CredentialViewModel.cs#L46)
- **"Kurtarma anahtarı"** seçenek — [ekrandaki yeri](../src/Mulip.Desktop/Views/CredentialView.axaml#L22) · çalışan kod: [`Use`](../src/Mulip.Desktop/ViewModels/CredentialViewModel.cs#L46)

<a id="accountrunview"></a>

### Hesap işlemi sürüyor

Dosya: [Views/AccountRunView.axaml](../src/Mulip.Desktop/Views/AccountRunView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AccountRunView.axaml#L14) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/LockedOperationViewModel.cs#L41)
- **"Hesabı Koru"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AccountRunView.axaml#L19) · çalışan kod: [`Decline`](../src/Mulip.Desktop/ViewModels/AccountRunViewModels.cs#L43)
- **"Hesabı Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AccountRunView.axaml#L20) · çalışan kod: [`Accept`](../src/Mulip.Desktop/ViewModels/AccountRunViewModels.cs#L40)

<a id="changepasswordview"></a>

### Parola değiştir

Dosya: [Views/ChangePasswordView.axaml](../src/Mulip.Desktop/Views/ChangePasswordView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ChangePasswordView.axaml#L17) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Değiştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ChangePasswordView.axaml#L19) · çalışan kod: [`ApplyAsync`](../src/Mulip.Desktop/ViewModels/SecurityDialogs.cs#L28)

<a id="deleteaccountview"></a>

### Hesabı sil

Dosya: [Views/DeleteAccountView.axaml](../src/Mulip.Desktop/Views/DeleteAccountView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/DeleteAccountView.axaml#L37) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Devam"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/DeleteAccountView.axaml#L38) · çalışan kod: [`ContinueAsync`](../src/Mulip.Desktop/ViewModels/AccountDialogs.cs#L46)
- **"Hesabı Sil"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/DeleteAccountView.axaml#L39) · çalışan kod: [`ContinueAsync`](../src/Mulip.Desktop/ViewModels/AccountDialogs.cs#L46)

<a id="recoverykeydisplayview"></a>

### Kurtarma anahtarını göster

Dosya: [Views/RecoveryKeyDisplayView.axaml](../src/Mulip.Desktop/Views/RecoveryKeyDisplayView.axaml)

- **"Dosyaya Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RecoveryKeyDisplayView.axaml#L14) · çalışan kod: [`SaveAsync`](../src/Mulip.Desktop/ViewModels/RecoveryKeyViewModel.cs#L25)

<a id="renewmasterkeyview"></a>

### Ana anahtarı yenile

Dosya: [Views/RenewMasterKeyView.axaml](../src/Mulip.Desktop/Views/RenewMasterKeyView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RenewMasterKeyView.axaml#L32) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Devam"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RenewMasterKeyView.axaml#L33) · çalışan kod: [`ContinueAsync`](../src/Mulip.Desktop/ViewModels/AccountDialogs.cs#L120)
- **"Anahtarı Yenile"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RenewMasterKeyView.axaml#L34) · çalışan kod: [`Start`](../src/Mulip.Desktop/ViewModels/AccountDialogs.cs#L159)

<a id="renewrecoverykeyview"></a>

### Kurtarma anahtarını yenile

Dosya: [Views/RenewRecoveryKeyView.axaml](../src/Mulip.Desktop/Views/RenewRecoveryKeyView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RenewRecoveryKeyView.axaml#L28) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Yeni Anahtar Oluştur"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RenewRecoveryKeyView.axaml#L30) · çalışan kod: [`ShowKeyAsync`](../src/Mulip.Desktop/ViewModels/SecurityDialogs.cs#L94)
- **"Yeni Anahtarı Etkinleştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RenewRecoveryKeyView.axaml#L32) · çalışan kod: [`ActivateAsync`](../src/Mulip.Desktop/ViewModels/SecurityDialogs.cs#L113)

<a id="backupdialogview"></a>

### Yedek al

Dosya: [Views/BackupDialogView.axaml](../src/Mulip.Desktop/Views/BackupDialogView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/BackupDialogView.axaml#L25) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Yer Seç ve Yedekle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/BackupDialogView.axaml#L26) · çalışan kod: [`ContinueAsync`](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L58) — Parola önce sınanır: açılamayacak bir yedek alınmaz.

<a id="backuprunview"></a>

### Yedekleme sürüyor

Dosya: [Views/BackupRunView.axaml](../src/Mulip.Desktop/Views/BackupRunView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/BackupRunView.axaml#L13) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/LockedOperationViewModel.cs#L41)

<a id="openbackupview"></a>

### Yedeği aç

Dosya: [Views/OpenBackupView.axaml](../src/Mulip.Desktop/Views/OpenBackupView.axaml)

- **"Yedek Dosyası Seç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/OpenBackupView.axaml#L8) · çalışan kod: [`ChooseAsync`](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L163)
- **"Yedeği Aç ve Denetle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/OpenBackupView.axaml#L21) · çalışan kod: [`OpenAsync`](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L173)

<a id="restoredialogview"></a>

### Yedekten geri yükle

Dosya: [Views/RestoreDialogView.axaml](../src/Mulip.Desktop/Views/RestoreDialogView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RestoreDialogView.axaml#L22) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Devam"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RestoreDialogView.axaml#L23) · çalışan kod: [`Continue`](../src/Mulip.Desktop/ViewModels/BackupViewModels.cs#L276)

<a id="mergerunview"></a>

### Yedeği birleştir

Dosya: [Views/MergeRunView.axaml](../src/Mulip.Desktop/Views/MergeRunView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MergeRunView.axaml#L13) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/LockedOperationViewModel.cs#L41)
- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MergeRunView.axaml#L17) · çalışan kod: [`Decline`](../src/Mulip.Desktop/ViewModels/MergeRunViewModel.cs#L124)
- **"Birleştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MergeRunView.axaml#L18) · çalışan kod: [`Apply`](../src/Mulip.Desktop/ViewModels/MergeRunViewModel.cs#L121)
- **"Raporu Kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MergeRunView.axaml#L22) · çalışan kod: [`SaveReportAsync`](../src/Mulip.Desktop/ViewModels/MergeRunViewModel.cs#L130)
- **"Hesaba Dön"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/MergeRunView.axaml#L23) · çalışan kod: [`Finish`](../src/Mulip.Desktop/ViewModels/MergeRunViewModel.cs#L127)

## Bildirimler ve ipuçları

<a id="notificationtoast"></a>

### Bildirim balonu

Dosya: [Views/NotificationToast.axaml](../src/Mulip.Desktop/Views/NotificationToast.axaml)

- **"Geri al"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/NotificationToast.axaml#L38) · çalışan kod: [`Undo`](../src/Mulip.Desktop/Services/NotificationService.cs#L51)
- **"Bildirimi kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/NotificationToast.axaml#L40) · çalışan kod: [`Dismiss`](../src/Mulip.Desktop/Services/NotificationService.cs#L54)

<a id="hintoverlay"></a>

### İlk kullanım ipuçları

Dosya: [Views/HintOverlay.axaml](../src/Mulip.Desktop/Views/HintOverlay.axaml)

- **"Şimdilik kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HintOverlay.axaml#L13) · çalışan kod: [`Close`](../src/Mulip.Desktop/ViewModels/HintsViewModel.cs#L131)
- **"Atla"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HintOverlay.axaml#L23) · çalışan kod: [`SkipAsync`](../src/Mulip.Desktop/ViewModels/HintsViewModel.cs#L117) — Bu özelliğin balonlarını bir daha göstermez.
- **"Geri"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HintOverlay.axaml#L24) · çalışan kod: [`Back`](../src/Mulip.Desktop/ViewModels/HintsViewModel.cs#L107)
- **"Sonraki ipucu / Bitti"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/HintOverlay.axaml#L25) · çalışan kod: [`NextAsync`](../src/Mulip.Desktop/ViewModels/HintsViewModel.cs#L94)

## Diğer

<a id="aboutview"></a>

### AboutView

Dosya: [Views/AboutView.axaml](../src/Mulip.Desktop/Views/AboutView.axaml)

- **"GitHub sayfasını aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AboutView.axaml#L18) · çalışan kod: [`OpenRepositoryAsync`](../src/Mulip.Desktop/ViewModels/AboutViewModel.cs#L37)
- **"Geliştiriciye yaz"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AboutView.axaml#L19) · çalışan kod: [`SendMailAsync`](../src/Mulip.Desktop/ViewModels/AboutViewModel.cs#L52)
- **"KemilHoca'nın GitHub sayfasını aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AboutView.axaml#L22) · çalışan kod: [`OpenDeveloperPageAsync`](../src/Mulip.Desktop/ViewModels/AboutViewModel.cs#L43)
- **"Daha fazla detay görüntüle"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AboutView.axaml#L68) · çalışan kod: [`ShowChangesAsync`](../src/Mulip.Desktop/ViewModels/AboutViewModel.cs#L46)
- **"Bütün notları GitHub'da aç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AboutView.axaml#L69) · çalışan kod: [`OpenNotesAsync`](../src/Mulip.Desktop/ViewModels/AboutViewModel.cs#L40)
- **"Lisans metinlerini göster"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AboutView.axaml#L82) · çalışan kod: [`ShowLicensesAsync`](../src/Mulip.Desktop/ViewModels/AboutViewModel.cs#L49)

<a id="accenteditorview"></a>

### AccentEditorView

Dosya: [Views/AccentEditorView.axaml](../src/Mulip.Desktop/Views/AccentEditorView.axaml)

- **"Rengi kaydet"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/AccentEditorView.axaml#L19) · çalışan kod: [`SaveAccent`](../src/Mulip.Desktop/ViewModels/AppearanceViewModel.cs#L206)

<a id="plainpasswordview"></a>

### PlainPasswordView

Dosya: [Views/PlainPasswordView.axaml](../src/Mulip.Desktop/Views/PlainPasswordView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlainPasswordView.axaml#L22) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Değiştir"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/PlainPasswordView.axaml#L24) · çalışan kod: [`ApplyAsync`](../src/Mulip.Desktop/ViewModels/PlainAccountDialogs.cs#L112)

<a id="releasechangesview"></a>

### ReleaseChangesView

Dosya: [Views/ReleaseChangesView.axaml](../src/Mulip.Desktop/Views/ReleaseChangesView.axaml)

- **"Kapat"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/ReleaseChangesView.axaml#L40) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)

<a id="removeplainpasswordview"></a>

### RemovePlainPasswordView

Dosya: [Views/RemovePlainPasswordView.axaml](../src/Mulip.Desktop/Views/RemovePlainPasswordView.axaml)

- **"Vazgeç"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RemovePlainPasswordView.axaml#L17) · çalışan kod: [`Cancel`](../src/Mulip.Desktop/ViewModels/DialogViewModel.cs#L23)
- **"Parolayı kaldır"** düğme — [ekrandaki yeri](../src/Mulip.Desktop/Views/RemovePlainPasswordView.axaml#L19) · çalışan kod: [`ApplyAsync`](../src/Mulip.Desktop/ViewModels/PlainAccountDialogs.cs#L158)

<a id="animasyonlar"></a>

## Animasyonlar ve geçişler

Bunlar düğmelere bağlı olmadığı için elle listelendi; bağlantıların satırları yine her çalıştırmada yeniden bulunur.

- **Sayfa girişi** — yeni sayfa 0,2 saniyede belirir ve hafifçe yukarı süzülür. Süre ve kayma miktarı burada. → [PageEntrance.cs](../src/Mulip.Desktop/Views/PageEntrance.cs#L13)
- Sayfa girişinin kullanıldığı yerler: ana sayfa alanı, açılış ekranının adımları, tam ekrandaki sıra ve söz panelleri. → [ShellView.axaml](../src/Mulip.Desktop/Views/ShellView.axaml#L108), [WelcomeView.axaml](../src/Mulip.Desktop/Views/WelcomeView.axaml#L80), `src/Mulip.Desktop/Views/FullScreenPlayerView.axaml` _(bulunamadı)_
- **Açılır menülerin belirmesi** — sağ tık menüsü ve açılır kutular 0,16 saniyede belirir. → [Motion.axaml](../src/Mulip.Desktop/Styles/Motion.axaml#L9)
- **Sürüklerken satırların yer açması** — sürüklenen satırın yerine diğer satırlar kayar (0,18 sn). → [RowShift.cs](../src/Mulip.Desktop/Views/RowShift.cs#L15)
- **Tam ekranda kapağın küçülüp büyümesi** — panel açılıp kapanınca kapak yumuşakça yer değiştirir (0,25 sn). → [FullScreenPlayerView.axaml](../src/Mulip.Desktop/Views/FullScreenPlayerView.axaml#L19)
- **Şarkı sözü satırlarının renk değişimi** — söylenen satıra geçerken renk yumuşakça değişir (0,3 sn). → [LyricsView.axaml](../src/Mulip.Desktop/Views/LyricsView.axaml#L47)
- **Kapak arka planının geçişi** — şarkı değişince arkadaki bulanık kapak yavaşça yenisine döner (0,6 sn). → [ArtworkBackground.cs](../src/Mulip.Desktop/Views/ArtworkBackground.cs#L112)
- **"Hareketi azalt" ayarı** — açıkken yukarıdaki geçişlerin hepsi kapanır; menü animasyonu hiç eklenmez. → [ThemeService.cs](../src/Mulip.Desktop/Services/ThemeService.cs#L94), [RowShift.cs](../src/Mulip.Desktop/Views/RowShift.cs#L24)
