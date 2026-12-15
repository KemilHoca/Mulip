# İlk Oturum — Depo İncelemesi ve Yol Haritası (SADECE OKU)

Bu görevde hiçbir dosyayı değiştirme. Plan Mode'da kal. Amaç, mevcut Mulip proje klasörünün durumunu anlamak ve ilk geliştirme görevini kesinleştirmektir.

## Okunacak belgeler

Önce `CLAUDE.md` dosyasını oku. Ardından şu belgelerin tamamını oku:

- `docs/specs/00_OKU_BENI.md`
- `docs/specs/01_Urun_Gereksinimleri.md`
- `docs/specs/02_Teknik_Mimari.md`
- `docs/specs/03_Guvenlik_ve_Veri_Yonetimi.md`
- `docs/specs/04_Tasarim_Sistemi.md`
- `docs/specs/05_Gelistirme_ve_Test_Plani.md`
- `docs/academic/BPR213_Degerlendirme_ve_Teslim.md`

## İnceleme sınırları

- Yalnızca oku ve raporla. Hiçbir dosya oluşturma, silme, taşıma veya değiştirme.
- `dotnet new`, `dotnet add`, `dotnet restore`, paket kurma, formatter veya kod üretimi çalıştırma.
- Git üzerinde hiçbir değişiklik yapma. Salt okunur durum incelemesi gerekiyorsa yalnızca `git status --short` ve `git diff --stat` gibi komutları kullan.
- `.env`, parola dosyaları, özel anahtarlar, kurtarma anahtarları, kişisel medya veya kullanıcı verisi dosyalarının içeriğini açma. Varlıklarını ve yolunu raporlamak gerekiyorsa sırları göstermeden raporla.
- Mevcut kullanıcı değişikliklerini koru; dosyaların üzerine yazma.
- Bir şartname belirsizliği görürsen not et; kendi kendine ürün davranışı değiştirme.

## İnceleme adımları

1. Çalışma dizinini ve mevcut dosya ağacını incele.
2. Var olan `.sln`, `.csproj`, `Directory.Build.*`, `Directory.Packages.props`, `global.json`, README ve test projelerini bul.
3. `dotnet --info` ve `dotnet --list-sdks` ile yüklü SDK'ları salt okunur biçimde kontrol et.
4. Mevcut kod varsa başlangıç noktası, katmanlar, veri modelleri ve test durumunu incele.
5. Mevcut Git durumunu yalnızca oku; değişiklik yapma.
6. Master Specification ve akademik rubrik arasında ilk uygulama için gereken dosya/işlev eşleşmesini çıkar.
7. İleriki aşamalara ait kriptografi, gerçek hesap sistemi, medya dönüştürme veya oynatıcıyı bu ilk göreve dahil etme.

## Rapor biçimi

Aşağıdaki başlıklarla Türkçe rapor ver:

1. **Depo durumu:** Boş mu, mevcut bir proje mi, yarım kalmış çalışma var mı?
2. **Mevcut değişiklikler:** Kullanıcıya ait, korunması gereken dosyalar/değişiklikler.
3. **Ortam:** Yüklü .NET SDK'ları ve mevcut proje hedefleri.
4. **Şartname özeti:** İlk aşamada uygulanacak bağlayıcı gereksinimler.
5. **Çakışma/engel:** Yalnızca gerçekten bulunan çelişkiler veya teknik engeller.
6. **Önerilen ilk görev:** Proje temeli için oluşturulacak/değiştirilecek dosyalar ve nedenleri.
7. **İkinci görev:** Akademik CRUD/JSON dikey dilimi için önerilen dosyalar ve testler.
8. **Doğrulama komutları:** İlk iki görev sonunda çalıştırılacak build/test komutları.
9. **Kullanıcı kararı gereken noktalar:** Yalnız gerçekten zorunlu, ürün davranışını etkileyen kararlar.

En sonda açıkça belirt: **“Bu oturumda hiçbir dosyayı değiştirmedim.”**

Raporu verdikten sonra dur. Kullanıcı onayı gelmeden uygulamaya başlama.
