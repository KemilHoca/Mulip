# Mulip

Mulip (Music Library), kendi müzik koleksiyonunu bilgisayarında düzenlemek isteyenler için C# ve Avalonia ile geliştirilen, internetsiz çalışan bir masaüstü müzik kütüphanesidir.

> **Durum:** Şarkı kütüphanesi, şifreli hesaplar ve müzik içe aktarma çalışıyor. Müzik dosyası şimdilik yalnız demo alanına eklenir. Uygulama henüz müzik **çalmaz.**
>
> Şifreleme bağımsız bir güvenlik incelemesinden geçmedi. Tek kopyası Mulip'te olan önemli veri saklamayın.

## Özellikler

**Çalışanlar**
- Parolayla korunan, birbirinden ayrı yerel hesaplar ve parolasız demo
- Ana parola, yedekleme parolası ve kurtarma anahtarı; parola değiştirme, kilitleme, güvenilir cihazlar
- Hesap verisinin şifreli saklanması, bozulan dosyanın kopyasından onarılması, bütünlük raporları
- Şarkı ekleme, listeleme, ayrıntı görme, güncelleme ve onaylı silme
- Alan yanında hata mesajları: zorunlu şarkı adı, geçerli süre (`3:45` veya `1:02:30`)
- Türkçe karaktere duyarsız arama (`sarki` → `Şarkı`), sanatçı filtresi ve tek düğmeyle temizleme
- Çöp Kutusu: geri yükleme, kalıcı silme, 30 gün sonra kendiliğinden temizleme
- Müzik dosyası veya klasörü içe aktarma (MP3, WAV, FLAC, M4A, OGG, WMA): ön izleme, toplu düzenleme, durdurma, devam ve geri alma
- Kapak, albüm, tür ve teknik dosya bilgisi
- Her değişikliğin JSON dosyasına kaydı ve yeniden açılışta yüklenmesi
- Koyu/açık/sistem teması, Türkçe ve İngilizce arayüz

**Planlananlar**
- Çöp Kutusu'nda arama, toplu seçim ve saklama süresi ayarı; geri al/yinele
- Albüm, çalma listesi ve favoriler
- Oynatıcı, gerçek hesaplarda şifreli müzik, yedekleme ve `docs/specs` içindeki diğer özellikler

### Kısa kullanım örneği

1. Karşılama ekranında **Demo'yu aç** deyin. **Şarkı Ekle** düğmesine basın; ad olarak `Deneme`, süre olarak `3:45` yazıp kaydedin.
2. Listeden şarkıyı seçin; ayrıntıları altta görünür. **Güncelle** ile değiştirin.
3. Arama kutusuna `gece` yazın; aynı adlı iki "Gece Yolu" şarkısı listelenir.
4. Birini seçip **Sil** deyin ve onaylayın. Yalnız o kayıt Çöp Kutusu'na gider.
5. Uygulamayı kapatıp açın; son hâli korunur.

## Kurulum ve çalıştırma

1. [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) kurun. `global.json`, yüklü SDK'lar arasından 10.0 sürümünü seçer.
2. `Mulip.sln` dosyasının bulunduğu klasörde terminal açın.
3. Uygulamayı çalıştırın:

```powershell
dotnet run --project src/Mulip.Desktop
```

4. Müzik içe aktarmak için FFmpeg'i bir kez indirin (Windows, yaklaşık 82 MB; proje klasöründe kalır, sisteme kurulmaz):

```powershell
powershell -ExecutionPolicy Bypass -File tools/ffmpeg/Get-FFmpeg.ps1
```

Bu adımı atlarsanız uygulama yine çalışır; yalnız içe aktarma kullanılamaz ve ona ait testler atlanır.

İlk çalıştırmada paketler NuGet'ten indirilir; bunun için internet gerekir. Visual Studio ile çalışmak için `Mulip.sln` dosyasını açıp başlangıç projesi olarak `Mulip.Desktop` seçin.

Testler:

```powershell
dotnet test Mulip.sln
```

Uygulama şimdiye kadar yalnız Windows 11 üzerinde denendi. Linux ve macOS hedeflenir, henüz doğrulanmadı.

## Demo hesabı

Karşılama ekranının altındaki **Demo'yu aç** bağlantısına tıklayın; parola gerekmez. Bir hesabın parola ekranındaysanız önce **Hesaplara dön** deyin. İlk girişte 12 uydurma örnek şarkı oluşturulur. Yaptığınız değişiklikler kalıcıdır; örnekler yalnız **Ayarlar > Demo Verilerini Sıfırla** ile geri gelir.

## Hesaplar

1. **Yeni Hesap Oluştur** deyin; ad, ana parola ve yedekleme parolası belirleyin.
2. Gösterilen kurtarma anahtarını bilgisayardan ayrı bir yerde saklayın. Yalnız bir kez gösterilir.
3. Ana parolanızı unutursanız parola ekranında **Başka yolla doğrula** bölümünden yedekleme parolasını veya kurtarma anahtarını kullanın, sonra Ayarlar'dan yeni parola belirleyin.

**Üç sırrın üçü de kaybolursa hesabı kimse açamaz.** Uygulamayı normal kapatıp açınca parola sorulmaz; bilgisayar yeniden başlarsa, uygulama çökerse veya hesabı siz kilitlerseniz sorulur.

## Müzik içe aktarma

1. Demo'da **İçe Aktar** sayfasını açın; dosya veya klasör seçin ya da sürükleyip bırakın.
2. Listeden şarkı seçip bilgilerini düzenleyin. Birden çok şarkı seçerseniz yalnız işaretlediğiniz alanlar değişir.
3. Aktarmak istediklerinizi onaylayın ve başlatın. En çok iki dosya aynı anda dönüştürülür.
4. Durdurursanız veya uygulama kapanırsa kaldığınız yerden devam edebilir, aktarılanlarla bitirebilir ya da oturumu geri alabilirsiniz.

Mulip kendi FLAC kopyasını oluşturur; **kaynak dosyalarınız değişmez, taşınmaz ve silinmez.** MP3 gibi kayıplı bir dosyayı FLAC yapmak kaliteyi artırmaz, kopya genelde kaynaktan büyük olur.

## Veriler nerede?

Gerçek hesaplar `%LOCALAPPDATA%\Mulip\MulipData\Accounts` altında veya sizin seçtiğiniz klasörde, şifreli dosyalardadır. Dosya düzeni ve korumanın sınırları: [docs/security](docs/security/Hesap_ve_Sifreli_Depolama_Notlari.md).

Aşağıdaki JSON dosyaları demo alanınındır ve şifresizdir.

Klasör: `%LOCALAPPDATA%\Mulip\MulipData\Demo`

| Dosya | İçerik |
|---|---|
| `library.json` | **Şarkılar**, sanatçılar, aralarındaki bağlar ve Çöp Kutusu |
| `library.v1.json` | Aşama 6'dan önceki kütüphanenin kopyası (varsa) |
| `Music/`, `Artwork/` | Mulip'in FLAC ve kapak kopyaları |
| `Import/` | Yarım kalan içe aktarmanın durumu |
| `library.previous.json` | Son kayıttan bir önceki sağlam sürüm |
| `demo.json` | Örnek verinin bir kez oluşturulduğunu belirten işaret |
| `settings.json` | Tema, dil, menü ve panel tercihleri |
| `integrity.json` | Veri bütünlüğü kontrollerinin geçmişi |

- **İlk açılış:** Demo alanı hiç kurulmamışsa örnek şarkılar yazılır.
- **Sonraki açılışlar:** `library.json` okunur. Yalnız bu dosya silinmişse liste boş açılır.
- **Kaydetme:** Geçici dosyaya yazılır, geri okunup doğrulanır, sonra asıl dosyayla değiştirilir. Kayıt başarısızsa ekrandaki liste de değişmez.
- **Bozuk dosya:** Üzerine yazılmaz. Uygulama önceki sürüme dönmeyi, yeniden denemeyi veya demoyu sıfırlamayı önerir ve bozuk dosyanın kopyasını saklar.

## Kod akışı

### Demo ve hesap nasıl ayrılıyor?

`WorkspaceHost.OpenAsync`, açılan alanı (`DemoWorkspace` veya `AccountSession`) `IWorkspace` olarak tanıtır. `LibraryService` yalnız `ILibraryRepository` sözleşmesini bilir: demo'da `JsonLibraryRepository`, hesapta `EncryptedLibraryRepository` çalışır. Ekranlar ve şarkı kuralları ikisinde aynıdır.

### "Ekle" düğmesinden JSON dosyasına

1. `Views/LibraryView.axaml`: düğme `Command="{Binding AddCommand}"` ile bağlıdır.
2. `ViewModels/LibraryViewModel.cs`, `AddAsync`: formu açar. `AddCommand`, bu metottan `[RelayCommand]` ile üretilir.
3. `ViewModels/SongFormViewModel.cs`, `SaveAsync`: formdaki metinleri `SongDraft` olarak gönderir.
4. `Mulip.Application/Library/LibraryService.cs`, `AddSongAsync`: `SongValidator` ile doğrular, yeni UUID verir ve **kaydı listeye ekler** (`Songs = [.. library.Songs, song]`).
5. `Mulip.Infrastructure/Library/JsonLibraryRepository.cs`, `SaveAsync`: JSON dosyasına yazar.
6. Kayıt başarılıysa `Changed` olayı yayılır; `LibraryViewModel.Refresh` ekrandaki listeyi yeniler.

### Kayıt kayboluyorsa: yazma mı, okuma mı?

Şarkı ekledikten sonra uygulamayı kapatmadan `library.json` dosyasını açın.
- Şarkı dosyada **yoksa** sorun yazmadadır: `JsonLibraryRepository.SaveAsync` ve `AtomicFileWriter.WriteAsync`.
- Şarkı dosyada **varsa** sorun okumadadır: `JsonLibraryRepository.LoadAsync` ve `LibraryService.LoadAsync`.

Testi: `DemoLibraryFileTests.Add_update_and_delete_are_written_and_survive_reopening`.

### Filtre açıkken yanlış kayıt neden silinmez?

`LibraryViewModel` seçimi satır numarasıyla değil UUID ile tutar (`_selectedSongId`). `DeleteAsync`, seçili satırı onaydan önce alır ve `MoveToTrashAsync(song.Id)` çağırır. Seçili şarkı filtre yüzünden görünmez olursa seçim kalkar ve **Sil** kapanır.

Elle denemek için `gece yolu` arayıp iki kayıttan birini silin. Testi: `LibraryTests.Delete_with_filter_open_removes_exactly_the_selected_song`.

## Proje yapısı

Bağımlılık yönü: `Desktop → Application → Core`. `Infrastructure` ve `Platform`, Application'daki sözleşmeleri uygular.

| Proje | Görevi |
|---|---|
| `src/Mulip.Core` | Temel kavramlar ve kurallar |
| `src/Mulip.Application` | Kullanım senaryoları ve sözleşmeler |
| `src/Mulip.Infrastructure` | JSON, şifreleme ve dosya işlemleri |
| `src/Mulip.Platform` | Windows güvenli deposu (DPAPI) ve oturum kimliği |
| `src/Mulip.Desktop` | Pencereler, sayfalar, tema ve dil |
| `tests/Mulip.UnitTests` | Kural, arama, Çöp Kutusu ve katman testleri |
| `tests/Mulip.IntegrationTests` | Gerçek JSON dosyalarıyla kayıt ve kurtarma testleri |
| `tests/Mulip.SecurityTests` | Şifreleme, hesap, çökme ve yalıtım testleri |
| `tests/Mulip.UI.Tests` | Ekransız (headless) arayüz testleri |

Önemli dosyalar:

| Dosya | Görevi |
|---|---|
| `src/Mulip.Desktop/Program.cs` | Başlangıç noktası; normal kapanışta oturumu hatırlatır |
| `src/Mulip.Desktop/Composition/ServiceRegistration.cs` | Hangi sözleşmenin hangi sınıfla çalışacağını belirler |
| `src/Mulip.Desktop/Services/WorkspaceHost.cs` | Demo'yu veya hesabı açar ve kapatır |
| `src/Mulip.Desktop/Views/WelcomeView.axaml` | Karşılama, parola ve yeni hesap ekranları |
| `src/Mulip.Desktop/Views/ShellView.axaml` | Ana ekran yerleşimi |
| `src/Mulip.Desktop/ViewModels/ShellViewModel.cs` | Ana pencerenin durumu ve komutları |
| `src/Mulip.Desktop/Views/LibraryView.axaml` | Şarkı listesi ekranı |
| `src/Mulip.Desktop/ViewModels/LibraryViewModel.cs` | Ekle, güncelle, sil, ara ve filtrele komutları |
| `src/Mulip.Application/Library/LibraryService.cs` | Şarkı işlemleri |
| `src/Mulip.Application/Library/SongValidator.cs` | Girdi doğrulama |
| `src/Mulip.Application/Library/LibraryQueries.cs` | Arama, filtre ve sıralama |
| `src/Mulip.Application/Accounts/AccountService.cs` | Hesap listesi, oluşturma ve açma |
| `src/Mulip.Application/Import/ImportService.cs` | İçe aktarma oturumu, durdurma ve çökme kurtarma |
| `src/Mulip.Infrastructure/Media/AudioConverter.cs` | FLAC'a dönüştürme ve doğrulama |
| `src/Mulip.Infrastructure/Security/KeyEnvelope.cs` | Parolayla korunan anahtar zarfı |
| `src/Mulip.Infrastructure/Accounts/AccountVault.cs` | Çökmeye dayanıklı şifreli dosyalar |
| `src/Mulip.Application/Demo/DemoSeed.cs` | Örnek şarkılar |
| `src/Mulip.Infrastructure/Library/JsonLibraryRepository.cs` | `library.json` okuma ve yazma |
| `src/Mulip.Desktop/Styles/Tokens.axaml` | Renk, yazı, boşluk ve simge tanımları |
| `src/Mulip.Desktop/Resources/Strings*.resx` | Türkçe ve İngilizce metinler |
| `src/Mulip.Application/Preferences/PreferencesService.cs` | Tercihleri uygular ve kaydettirir |
| `src/Mulip.Infrastructure/Storage/AtomicFileWriter.cs` | Güvenli dosya yazma |

## Sürümler ve lisanslar

Hedef: .NET 10 (`net10.0`), geliştirmede SDK 10.0.401. Sürümler `Directory.Packages.props` içinde sabittir.

| Paket | Sürüm | Lisans |
|---|---|---|
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | 12.2.2 | MIT |
| CommunityToolkit.Mvvm | 8.4.2 | MIT |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT |
| NSec.Cryptography (libsodium ile) | 26.4.0 | MIT (libsodium: ISC) |
| System.Security.Cryptography.ProtectedData | 10.0.16 | MIT |
| z440.atl.core (Ude.NetStandard ile) | 7.23.0 | MIT (Ude: MPL 1.1) |
| SkiaSharp | 3.119.4 | MIT |
| FFmpeg (ayrı program) | n8.1.3-1018 | LGPL 3.0 |
| Avalonia.Headless.XUnit (test) | 12.2.2 | MIT |
| xunit.v3 (test) | 3.2.2 | Apache-2.0 |
| xunit.runner.visualstudio (test) | 3.1.5 | Apache-2.0 |
| Microsoft.NET.Test.Sdk (test) | 18.13.0 | MIT |

`Avalonia.Headless.XUnit` 12.2.2, xUnit v3'ün 4.0 altındaki sürümlerini istediği için xUnit 3.2.2'de tutulur.

Bütün bileşenler ve dağıtım öncesi yapılacaklar: [docs/licenses/THIRD_PARTY.md](docs/licenses/THIRD_PARTY.md).

Yazı tipi: [Plus Jakarta Sans](https://github.com/tokotype/PlusJakartaSans), SIL Open Font License 1.1 (`src/Mulip.Desktop/Assets/Fonts/OFL.txt`).
