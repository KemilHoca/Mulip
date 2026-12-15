# MULIP MASTER SPECIFICATION
## Ana şartname seti ve kullanım kılavuzu

**Sürüm:** 1.0 — Birleştirilmiş ve düzeltilmiş çalışma sürümü  
**Referans tarihi:** 15 Aralık 2026  
**Durum:** Ürün gereksinimleri ve mimari temel kararları birleştirilmiştir; güvenlik ve medya prototipleri üretim öncesi doğrulama bekler.

## Bu paketin amacı

Bu paket, Mulip için şimdiye kadar onaylanan ürün davranışlarını, mimari kararları, güvenlik ve veri yönetimi kurallarını, tasarım sistemini ve geliştirme/test planını tek bir tutarlı şartname setinde toplar. Bu belgeler birbirinin kopyası değildir; her biri kendi sorumluluk alanında tek referanstır.

## Belgeler

1. **01_Urun_Gereksinimleri.md / .docx** — Kullanıcının göreceği özellikler ve davranışlar.
2. **02_Teknik_Mimari.md / .docx** — Proje organizasyonu, katmanlar, veri modelleri, servisler ve teknoloji seçimi.
3. **03_Guvenlik_ve_Veri_Yonetimi.md / .docx** — Hesaplar, anahtarlar, şifreleme, depolama, yedekleme, birleştirme ve kurtarma.
4. **04_Tasarim_Sistemi.md / .docx** — Marka, renkler, tipografi, bileşenler, sayfalar ve etkileşim dili.
5. **05_Gelistirme_ve_Test_Plani.md / .docx** — Akademik teslim, geliştirme sırası, testler, Git ve dağıtım.

## Gereksinim durum etiketleri

- **[ONAYLANDI]** Kullanıcının daha önce açıkça kabul ettiği ürün veya davranış gereksinimi. Claude Code bu özelliği sessizce değiştiremez veya çıkaramaz.
- **[TEKNİK KARAR]** Mimari/uygulama için seçilmiş öneri. Kodlamadan önce diğer belgelerle uyumlu olmalıdır.
- **[DOĞRULAMA]** Kaynak, prototip, lisans, güvenlik incelemesi veya gerçek cihaz testi gerektiren konu. Doğrulanmadan üretim başarısı iddia edilemez.
- **[AÇIK]** Kullanıcı davranışı henüz kesin tanımlanmamış konu. Kritikse tahminle veri değiştiren davranış oluşturulamaz.

## Belgeler arası öncelik

- Ürün davranışı için Belge 01 esastır.
- Kod organizasyonu ve teknoloji sınırları için Belge 02 esastır.
- Kimlik doğrulama, şifreleme, veri kaybı, yedekleme ve kurtarma için Belge 03 esastır.
- Görsel tasarım ve etkileşim standardı için Belge 04 esastır.
- Geliştirme sırası, test ve teslim için Belge 05 esastır.
- Belgeler çatışırsa Claude Code kendi başına yorumlayıp özellik değiştiremez; çatışmayı açıkça raporlar ve güvenli varsayılanı uygular.

## Değiştirilemez genel ilkeler

1. Mulip yerel, çevrimdışı öncelikli bir masaüstü müzik kütüphanesidir; çevrimiçi müzik yayını veya bulut senkronizasyon servisi değildir.
2. Kullanıcının kaynak medya dosyaları değiştirilmez, taşınmaz veya silinmez. Uygulama kendi yönetilen kopyasını oluşturur.
3. Gerçek hesaplar şifreli ve birbirinden yalıtılmıştır.
4. Şifresiz demo hesabı nihai ürünün yerleşik parçasıdır; öğretmen ve ürün gösterimleri için kullanılacaktır. Gerçek hesaplardan ayrı, sahte örnek veriler içeren ve arka kapı oluşturmayan bir ortamdır.
5. Kullanıcı Git işlemlerinin sahibidir. Otomatik araç commit, push, merge, branch oluşturma/değiştirme veya kullanıcı değişikliklerini geri alma işlemi yapamaz.
6. Kullanıcı tarafından onaylanan özellikler teknik kolaylık gerekçesiyle sessizce kapsamdan çıkarılamaz.
7. Veri bütünlüğü doğrulanamıyorsa veri otomatik olarak silinmez veya ezilmez.
8. Şifreli medya için rastgele erişim/seek, prototip ve güvenlik incelemesi olmadan üretime alınamaz.
9. Otomatik güncelleme ve otomatik bulut aktarımı yoktur. Sürümler kullanıcı tarafından GitHub üzerinden manuel edinilir.
10. Akademik teslim kapsamı, nihai Mulip ürününün tamamı değildir; ürünün ilk çalışan çekirdeğidir.

## 15 Aralık 2026 itibarıyla teknik sürüm referansı

| Bileşen | Başlangıç referansı | Not |
|---|---|---|
| .NET | 10.0.16 LTS | Microsoft destek sayfası 8 Aralık 2026 güncellemesinde 10.0.16'yı listeliyor; LTS desteği 14 Kasım 2028'e kadar. |
| Avalonia | 12.2.2 | 12.2.1 referansının yaması; .NET 10 ile derleme ve testler 16 Aralık 2026 tarihinde Windows üzerinde doğrulandı. |
| CommunityToolkit.Mvvm | 8.4.2 | NuGet'te görülen kararlı sürüm; çözümde sürüm sabitlenmeli. |
| NSec.Cryptography | 26.4.0 | NuGet'te görülen sürüm; .NET 9 hedefi veya üzeriyle uyumluluk bilgisi mevcut. Argon2id paralelliği API sınırlaması nedeniyle p=1 olarak ele alınmalı. |
| LibVLCSharp | 3.10.2 | NuGet'te 13 Ekim 2026 güncellemesi; LGPL-2.1-or-later. |
| LibVLCSharp.Avalonia | 3.10.2 | Avalonia video yüzeyi için aynı sürüm ailesi; gerçek platform prototipi zorunlu. |
| ATL.NET | `z440.atl.core` 7.22.0 adayı | Paket kimliği doğrulandı; son sürüm numarası restore sırasında NuGet'ten yeniden kontrol edilip kilitlenmeli. |
| FFmpeg | Sabit sürüm/derleme daha sonra seçilecek | Derleme yapılandırması ve codec lisansları sürüm paketine özgü kontrol edilir. |

Bu sürümler 15 Aralık 2026 tarihli başlangıç referansıdır; geliştirme başladığında güvenlik yamaları ve uyumluluk yeniden kontrol edilmeden körlemesine sabitlenmemelidir. Sürüm yükseltmeleri kontrollü yapılır.

## Önemli doğrulama kaynakları

- .NET destek politikası: https://dotnet.microsoft.com/en-us/platform/support/policy
- Avalonia NuGet: https://www.nuget.org/packages/Avalonia
- CommunityToolkit.Mvvm NuGet: https://www.nuget.org/packages/CommunityToolkit.Mvvm
- NSec.Cryptography NuGet: https://www.nuget.org/packages/NSec.Cryptography
- LibVLCSharp NuGet: https://www.nuget.org/packages/LibVLCSharp
- LibVLCSharp.Avalonia NuGet: https://www.nuget.org/packages/LibVLCSharp.Avalonia
- ATL.NET NuGet: https://www.nuget.org/packages/z440.atl.core
- FFmpeg lisans bilgisi: https://ffmpeg.org/legal.html
- OWASP Password Storage: https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html
- RFC 9106 Argon2: https://www.rfc-editor.org/rfc/rfc9106.html
- .NET AesGcm: https://learn.microsoft.com/dotnet/api/system.security.cryptography.aesgcm
- Libsodium SecretStream: https://doc.libsodium.org/secret-key_cryptography/secretstream

## Kapsamı okuma

Bu paket ayrıntılıdır; ancak her unsur aynı kesinlik seviyesinde değildir. Ürün kararları korunur. Teknik adaylar prototiple doğrulanır. Açık konular işaretlidir. Nihai uygulama talimatı yazılırken bu ayrım kaybedilmemelidir.
