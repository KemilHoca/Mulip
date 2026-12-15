# Mulip

Mulip (Music Library), kendi müzik koleksiyonunu bilgisayarında düzenlemek isteyenler için C# ve Avalonia ile geliştirilen, internetsiz çalışan bir masaüstü müzik kütüphanesidir.

> **Durum:** Şarkı kütüphanesi çalışıyor. Uygulama şimdilik şarkı **bilgilerini** yönetir; müzik dosyası içe aktarmaz ve çalmaz.

## Özellikler

**Çalışanlar**
- Şarkı ekleme, listeleme, ayrıntı görme, güncelleme ve onaylı silme
- Alan yanında hata mesajları: zorunlu şarkı adı, geçerli süre (`3:45` veya `1:02:30`)
- Türkçe karaktere duyarsız arama (`sarki` → `Şarkı`), sanatçı filtresi ve tek düğmeyle temizleme
- Çöp Kutusu: geri yükleme, kalıcı silme, 30 gün sonra kendiliğinden temizleme
- Her değişikliğin JSON dosyasına kaydı ve yeniden açılışta yüklenmesi
- Koyu/açık/sistem teması, Türkçe ve İngilizce arayüz

**Planlananlar**
- Çöp Kutusu'nda arama, toplu seçim ve saklama süresi ayarı; geri al/yinele
- Albüm, çalma listesi ve favoriler
- Hesaplar ve şifreleme, medya içe aktarma, oynatıcı ve `docs/specs` içindeki diğer özellikler

### Kısa kullanım örneği

1. **Şarkı Ekle** düğmesine basın; ad olarak `Deneme`, süre olarak `3:45` yazıp kaydedin.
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

İlk çalıştırmada paketler NuGet'ten indirilir; bunun için internet gerekir. Visual Studio ile çalışmak için `Mulip.sln` dosyasını açıp başlangıç projesi olarak `Mulip.Desktop` seçin.

Testler:

```powershell
dotnet test Mulip.sln
```

Uygulama şimdiye kadar yalnız Windows 11 üzerinde denendi. Linux ve macOS hedeflenir, henüz doğrulanmadı.

## Demo hesabı

Hesap sistemi gelene kadar uygulama doğrudan parolasız demo alanında açılır; giriş gerekmez. İlk açılışta 12 uydurma örnek şarkı oluşturulur. Yaptığınız değişiklikler kalıcıdır; örnekler yalnız **Ayarlar > Demo Verilerini Sıfırla** ile geri gelir.

## Veriler nerede?

Klasör: `%LOCALAPPDATA%\Mulip\MulipData\Demo`

| Dosya | İçerik |
|---|---|
| `library.json` | **Şarkılar**, sanatçılar, aralarındaki bağlar ve Çöp Kutusu |
| `library.previous.json` | Son kayıttan bir önceki sağlam sürüm |
| `demo.json` | Örnek verinin bir kez oluşturulduğunu belirten işaret |
| `settings.json` | Tema, dil, menü ve panel tercihleri |

- **İlk açılış:** Demo alanı hiç kurulmamışsa örnek şarkılar yazılır.
- **Sonraki açılışlar:** `library.json` okunur. Yalnız bu dosya silinmişse liste boş açılır.
- **Kaydetme:** Geçici dosyaya yazılır, geri okunup doğrulanır, sonra asıl dosyayla değiştirilir. Kayıt başarısızsa ekrandaki liste de değişmez.
- **Bozuk dosya:** Üzerine yazılmaz. Uygulama önceki sürüme dönmeyi, yeniden denemeyi veya demoyu sıfırlamayı önerir ve bozuk dosyanın kopyasını saklar.

## Kod akışı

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

Bağımlılık yönü: `Desktop → Application → Core`. `Infrastructure`, Application'daki sözleşmeleri uygular.

| Proje | Görevi |
|---|---|
| `src/Mulip.Core` | Temel kavramlar ve kurallar |
| `src/Mulip.Application` | Kullanım senaryoları ve sözleşmeler |
| `src/Mulip.Infrastructure` | JSON ve dosya işlemleri |
| `src/Mulip.Desktop` | Pencereler, sayfalar, tema ve dil |
| `tests/Mulip.UnitTests` | Kural, arama, Çöp Kutusu ve katman testleri |
| `tests/Mulip.IntegrationTests` | Gerçek JSON dosyalarıyla kayıt ve kurtarma testleri |
| `tests/Mulip.UI.Tests` | Ekransız (headless) arayüz testleri |

Önemli dosyalar:

| Dosya | Görevi |
|---|---|
| `src/Mulip.Desktop/Program.cs` | Başlangıç noktası; tercihleri yükler |
| `src/Mulip.Desktop/Composition/ServiceRegistration.cs` | Hangi sözleşmenin hangi sınıfla çalışacağını belirler |
| `src/Mulip.Desktop/Views/ShellWindow.axaml` | Ana pencere yerleşimi |
| `src/Mulip.Desktop/ViewModels/ShellViewModel.cs` | Ana pencerenin durumu ve komutları |
| `src/Mulip.Desktop/Views/LibraryView.axaml` | Şarkı listesi ekranı |
| `src/Mulip.Desktop/ViewModels/LibraryViewModel.cs` | Ekle, güncelle, sil, ara ve filtrele komutları |
| `src/Mulip.Application/Library/LibraryService.cs` | Şarkı işlemleri |
| `src/Mulip.Application/Library/SongValidator.cs` | Girdi doğrulama |
| `src/Mulip.Application/Library/LibraryQueries.cs` | Arama, filtre ve sıralama |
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
| Avalonia.Headless.XUnit (test) | 12.2.2 | MIT |
| xunit.v3 (test) | 3.2.2 | Apache-2.0 |
| xunit.runner.visualstudio (test) | 3.1.5 | Apache-2.0 |
| Microsoft.NET.Test.Sdk (test) | 18.13.0 | MIT |

`Avalonia.Headless.XUnit` 12.2.2, xUnit v3'ün 4.0 altındaki sürümlerini istediği için xUnit 3.2.2'de tutulur.

Yazı tipi: [Plus Jakarta Sans](https://github.com/tokotype/PlusJakartaSans), SIL Open Font License 1.1 (`src/Mulip.Desktop/Assets/Fonts/OFL.txt`).
