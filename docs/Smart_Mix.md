# Smart Mix nasıl çalışır?

Smart Mix, kütüphanenizdeki şarkıları dinleme alışkanlığınıza göre dizer. Her şey bu bilgisayarda, sabit kurallarla hesaplanır; internet, yapay zekâ veya makine öğrenmesi yoktur. Her şarkının neden seçildiği kuyrukta yazar.

Kod: `src/Mulip.Application/Mix/` (`GenreMap`, `MixProfile`, `MixService`). Testler: `tests/Mulip.UnitTests/SmartMixTests.cs`.

## 1. Zevkiniz

Sayılan her dinleme (en az 30 saniye; 60 saniyeden kısa şarkıda en az yarısı) şarkının türlerine ve sanatçısına puan ekler.

- Dinlemenin etkisi 60 günde yarıya iner, ama en az onda biri kalır. Yeni alışkanlıklar öne geçer, eskiler tamamen silinmez.
- Hiç dinleme yoksa favori şarkılarınızın türleri başlangıç sayılır.
- En çok dinlediğiniz tür ve sanatçı 1 puandır; diğerleri ona göre 0 ile 1 arasındadır.

## 2. Tür yakınlığı

İki türün yakınlığı 0 ile 1 arasındadır. Sırasıyla:

1. **Sizin ayarınız.** Verdiyseniz yalnız o geçerlidir.
2. **Yerleşik harita.** Örneğin Rock ile Hard Rock 0,8.
3. **Birlikte dinleme.** Aynı oturumda peş peşe dinlediğiniz türler en çok 0,4 yaklaşır. Aralarında 30 dakikadan uzun boşluk olan dinlemeler ayrı oturumdur.

**Dışladığınız türdeki şarkı hiç önerilmez.** Şarkının türlerinden biri dışlanmışsa yeterlidir. Elle kuyruğa eklerseniz çalar.

## 3. Puan

| Etken | Katkı |
|---|---|
| Türünün zevkinize uygunluğu | 0,45'e kadar artı |
| Önceki şarkının türüne yakınlık | 0,25'e kadar artı |
| Sanatçının zevkinizdeki yeri | 0,15'e kadar artı |
| Favori | 0,10 artı; iki kez veya daha az dinlediyseniz 0,08 daha |
| Küçük rastgelelik | 0,12'ye kadar; aynı liste her seferinde aynı çıkmasın |
| Yeni çalınmış olması | 0,40'a kadar eksi; 12 saatte yarılanır |
| Aynı sanatçının son üç şarkıda olması | Bir önceki 0,40, iki önceki 0,20, üç önceki 0,13 eksi |
| 30 saniye dolmadan geçilmesi | İlk iki atlama etkisiz; üçüncüden başlayarak her biri 0,10, en çok 0,50 eksi. Şarkıyı sonuna kadar dinlerseniz sayaç sıfırlanır |

Hiçbir eksi puan şarkıyı yasaklamaz; yalnız geriye düşürür. Türü olmayan şarkıların uygunluğu 0,3 sayılır.

## 4. Keşif payı

En çok bir kez dinlediğiniz şarkılar "keşif"tir. Varsayılan pay %20, yani yaklaşık her beş şarkıdan biridir; Smart Mix sayfasından %0 ile %50 arasında değiştirirsiniz. İki gruptan biri tükenirse sıra diğeriyle sürer.

## 5. Kuyruk kuralları

- Aynı turda hiçbir şarkı yinelenmez. Tekrar açıksa bütün şarkılar çaldıktan sonra yeni bir sıra hazırlanır.
- Çalan şarkı, ondan öncekiler, elle eklediğiniz ve taşıdığınız şarkılar yerinde kalır. **Yeniden oluştur** yalnız gerisini değiştirir.
- İlk 200 şarkı tek tek, öncekine bakılarak seçilir. Daha uzun kuyrukta gerisi yalnız genel puana göre dizilir.

## 6. Kişisel Keşif

Ana ekrandaki ve Smart Mix sayfasındaki öneriler aynı zevk hesabını kullanır: az dinlediğiniz, dosyası olan, dışlanmamış ve uygunluğu 0,15'in üstündeki şarkılar. Gizlediğiniz öneri; şarkının dinlenme sayısı, türleri veya en sevdiğiniz üç tür değişene kadar yeniden gösterilmez.

## 7. Sınırlar

- Şarkılarınıza tür eklemezseniz sıralama yalnız sanatçıya, favorilere ve atlamalara bakar.
- Yerleşik harita elle hazırlandı ve herkese uymaz; tür ilişkileri ekranı bunun içindir.
- Kendi eklediğiniz türün yerleşik yakınlığı yoktur; siz verene veya dinleme alışkanlığınızdan öğrenilene kadar diğer türlere uzak sayılır.
