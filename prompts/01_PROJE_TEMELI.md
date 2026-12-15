# Görev 01 — Mulip Proje Temelini Oluştur

Bu görev, `prompts/00_REPO_INCELEME.md` inceleme raporu kullanıcı tarafından değerlendirildikten ve proje temeli planı onaylandıktan sonra uygulanır.

## Amaç

Mulip'in sürdürülebilir .NET/Avalonia çözüm temelini oluştur. Bu görev yalnızca proje altyapısı ve temel uygulama kabuğudur. Akademik CRUD işlevlerini bu görevde uygulama; onlar Görev 02'nin kapsamıdır.

## Ön kontrol

1. `CLAUDE.md` ve ilgili Master Specification belgelerini tekrar oku.
2. Repo durumunu ve kullanıcının mevcut değişikliklerini incele.
3. İnceleme raporunda onaylanmamış bir plan değişikliği varsa uygulamadan önce açıkla.
4. Mevcut dosyanın üzerine yazma. Gerekli değişiklikleri küçük ve kontrollü yap.
5. Yüklü SDK ve uyumlu Avalonia paket sürümünü doğrula. Paket sürümünü yalnızca mevcut yerel/resmî kaynakla doğrulayabildiğin kadar kesinleştir; uydurma sürüm kullanma.

## Kapsam

- .NET solution ve yalnız bu aşamada gerekli proje katmanları.
- `Mulip.Core`, `Mulip.Application`, `Mulip.Infrastructure`, `Mulip.Desktop`.
- `Mulip.Platform` projesini yalnız bu aşamada gerçek platform servisi kullanılacaksa oluştur; boş placeholder proje oluşturma. İhtiyaç ilk hesap/OS entegrasyonu aşamasında gelirse o aşamada ekle.
- Test projesi ve xUnit temel yapılandırması.
- Dependency Injection / composition root.
- MVVM temel yapılandırması.
- Avalonia ana pencere/Shell.
- Sol navigasyon, orta içerik alanı, kalıcı alt oynatıcı alanı ve isteğe bağlı sağ panelin yerleşim temeli.
- Koyu tema varsayılanı; açık tema ve OS temasını takip etmenin temel token/servis altyapısı.
- Türkçe ve İngilizce kaynakları olan merkezi localization altyapısı; ilk açılışta OS dili algılama ve sonradan değiştirme için temel mekanizma.
- Design token yapısının başlangıcı (renkler, tipografi, spacing, radius, yoğunluk).
- README'nin temel proje/çalıştırma bölümleri.

## Görsel sınırlar

- Marka vurgu rengi `#00A878`, koyu temel `#111827`, açık gri `#F3F4F6`, beyaz `#FFFFFF`.
- Ana yazı tipi Plus Jakarta Sans olacak şekilde tema altyapısını hazırla. Font dosyasını projeye ekleyeceksen kaynağını ve lisansını doğrula; doğrulayamıyorsan fontu uydurma/başka dosyayla değiştirme, eksik varlık olarak raporla.
- Ana uygulama sade/minimal olmalı. PS5 esintili parçacıklı sinematik açılış bu görev için zorunlu değildir; açılış animasyonunu sonraki görsel aşamaya bırak.
- Henüz işlevi olmayan Play, Search veya Settings butonları koyma. Shell alanları ve sayfa navigasyonu gerçek işlevli olsun; ileri özellikler için sahte kontrol oluşturma.
- Alt player alanı bu aşamada gerçek playback yapmaz. Bunu oynatıcı olarak işlevselmiş gibi gösterme; gerekirse sade bir “Oynatıcı sonraki aşamada etkinleştirilecek” durum satırı kullan.

## Mimari kurallar

- Bağımlılık yönü: Desktop → Application → Core.
- Infrastructure, Application/Core sözleşmelerini uygular; Desktop başlangıcında DI ile bağlanır.
- Application, Desktop veya Infrastructure'a bağımlı olamaz.
- Core, Avalonia veya işletim sistemi API'lerine bağımlı olamaz.
- Döngüsel proje referansı oluşturma.
- Boş servis ve sahte interface yığını oluşturma.
- Nullable reference types ve async kullanımını uygun şekilde yapılandır.
- Paket sürümlerini merkezi ve sabit yönet; gereksiz bağımlılık ekleme.

## Bu görevde yapılmayacaklar

- Gerçek hesap/parola sistemi.
- Kriptografi ve şifreli depolama.
- Gerçek medya import/conversion.
- LibVLC/FFmpeg entegrasyonu.
- Smart Mix, istatistik, lyrics, video/Canvas.
- Akademik CRUD; bu sonraki görevin kapsamı.
- Git commit/push/branch veya başka Git yazma işlemleri.

## Kabul kriterleri

1. Solution başarılı derlenir.
2. `dotnet run --project src/Mulip.Desktop` ile ana pencere açılır.
3. Shell yerleşimi farklı pencere boyutlarında kullanılabilir.
4. Sol menü daraltılıp genişletilebilir ve aktif sayfa navigasyonu çalışır.
5. Tema değişimi uygulama yeniden başlatılmadan çalışır.
6. Türkçe/İngilizce dil değiştirme temel örnek metinlerde çalışır.
7. Core/Application/Infrastructure/Desktop bağımlılık yönü test/derleme ile doğrulanır.
8. xUnit temel testi geçer.
9. README'de gerçek SDK/paket sürümleri ve çalıştırma komutu doğru yazılır.
10. Görev kapsamı dışındaki kullanıcı dosyaları korunmuş; Git metadata, branch ve geçmişi değiştirilmemiştir.

## Görev sonu raporu

- Oluşturulan/değiştirilen dosyalar.
- Proje ve katmanların görevleri.
- Kullanılan paketler ve doğrulanmış sürümleri/lisansları.
- Build/test komutları ve gerçek sonuçları.
- Henüz uygulanmayan özellikler.
- Kullanıcının anlaması gereken ana sınıflar ve veri/ekran akışı.
- Bir sonraki görev için önerilen dar kapsam.

Görev bittiğinde dur; sonraki aşamaya kendiliğinden geçme.
