# Mulip

Mulip (Music Library), kendi müzik koleksiyonunu bilgisayarında düzenlemek isteyenler için C# ve Avalonia ile geliştirilen, internetsiz çalışan bir masaüstü müzik kütüphanesidir.

> **Durum:** Proje temeli hazır. Şarkı ekleme, listeleme, güncelleme, silme, arama ve JSON kaydı bir sonraki adımda eklenecek.

## Özellikler

**Çalışanlar**
- Daraltılabilir sol menü; Kütüphane ve Ayarlar sayfaları arasında geçiş
- Açılıp kapanan, boyutlandırılabilen ve dar pencerede gizlenen sağ panel
- Koyu, açık ve sistemi izleyen tema; yeniden başlatmadan değişir
- Türkçe ve İngilizce arayüz; ilk açılışta işletim sisteminin dili kullanılır
- Tercihlerin JSON dosyasında saklanması

**Planlananlar**
- Şarkı kayıtları, doğrulama, arama ve filtre, Çöp Kutusu, örnek demo verisi
- Hesaplar ve şifreleme, medya içe aktarma, oynatıcı ve `docs/specs` içindeki diğer özellikler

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

## Demo çalışma alanı

Hesap sistemi gelene kadar uygulama doğrudan parolasız demo alanında açılır; ayrıca giriş gerekmez. Örnek şarkılar kütüphaneyle birlikte eklenecek.

## Veriler nerede?

| Dosya | İçerik |
|---|---|
| `%LOCALAPPDATA%\Mulip\MulipData\Demo\settings.json` | Tema, dil, menü ve panel tercihleri |

- **Yükleme:** Tercihler pencere açılmadan önce okunur. Dosya yoksa varsayılanlar kullanılır; dosya ilk değişiklikte oluşur.
- **Kaydetme:** Önce geçici dosyaya yazılır, geri okunup doğrulanır, sonra asıl dosyayla değiştirilir.
- **Bozuk dosya:** Silinmez. `settings.corrupt-….json` adıyla kopyası saklanır ve uygulama uyarı gösterir.

## Proje yapısı

Bağımlılık yönü: `Desktop → Application → Core`. `Infrastructure`, Application'daki sözleşmeleri uygular.

| Proje | Görevi |
|---|---|
| `src/Mulip.Core` | Temel kavramlar ve kurallar |
| `src/Mulip.Application` | Kullanım senaryoları ve sözleşmeler |
| `src/Mulip.Infrastructure` | JSON ve dosya işlemleri |
| `src/Mulip.Desktop` | Pencereler, sayfalar, tema ve dil |
| `tests/Mulip.UnitTests` | Katman, dosya yazma ve tercih testleri |
| `tests/Mulip.UI.Tests` | Ekransız (headless) arayüz testleri |

Önemli dosyalar:

| Dosya | Görevi |
|---|---|
| `src/Mulip.Desktop/Program.cs` | Başlangıç noktası; tercihleri yükler |
| `src/Mulip.Desktop/Composition/ServiceRegistration.cs` | Hangi sözleşmenin hangi sınıfla çalışacağını belirler |
| `src/Mulip.Desktop/Views/ShellWindow.axaml` | Ana pencere yerleşimi |
| `src/Mulip.Desktop/ViewModels/ShellViewModel.cs` | Ana pencerenin durumu ve komutları |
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
