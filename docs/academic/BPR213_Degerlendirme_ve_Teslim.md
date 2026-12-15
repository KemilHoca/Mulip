# BPR213 — Proje Değerlendirmesi ve Teslim Gereksinimleri

**Ders:** BPR213 Görsel Programlama I  
**Üniversite:** İzmir Tınaztepe Üniversitesi — Bilgisayar Programcılığı  
**Proje:** C# ve Avalonia ile bireysel uygulama  
**Son teslim:** 29 Aralık 2026 Salı  
**Sunum takvimi:** 15 Aralık Salı ve 17 Aralık Perşembe 2026

Bu dosya, öğretmenin paylaştığı değerlendirme belgesinin gereksinimlerini korumak için hazırlanmıştır.

## Puanlama

| Kriter | Öğretmenin değerlendirdiği işlem | Puan |
|---|---|---:|
| Kayıt işlemleri (CRUD) | Ekleme (5), listeleme ve ayrıntı görme (5), seçili kaydı güncelleme (5), silme (5) | 20 |
| Girdi doğrulama | Zorunlu alan kontrolü (3), hatalı tür/değeri reddetme (4), anlaşılır uyarı (3) | 10 |
| Arama ve filtreleme | Ada göre arama (4), konuya uygun en az bir filtre (4), filtreyi temizleyince tüm kayıtları gösterme (2) | 10 |
| JSON ile saklama | Ekleme/güncelleme/silmeyi dosyaya yazma (8), yeniden açılışta son hâli yükleme (8), dosya yoksa boş liste (4) | 20 |
| Arayüz ve geri bildirim | Anlaşılır alan ve butonlar (3), işlem sonucu mesajları (3), silme onayı (2), seçim yokken güncelleme/silmeyi engelleme (2) | 10 |
| Teknik soru-cevap | İlgili kodu bulup gösterme (10), nasıl/neden çalıştığını açıklama (10), örnek veya testle destekleme (10) | 30 |
| **Toplam** |  | **100** |

## Öğretmenin örnek teknik soruları

1. **Butondan C# koduna:** Ekle'ye tıkladığımda yeni kayıt listede görünüyor. Bu tıklama XAML'den hangi C# metodu veya komuta gidiyor? Kaydın listeye eklendiği yeri gösterin ve bir kayıtla deneyin.
2. **JSON'da kaybolan kayıt:** Kayıt ekranda görünüyor ama uygulamayı kapatıp açınca kayboluyor. Sorunun dosyaya yazarken mi, açılışta okurken mi oluştuğunu nasıl ayırırsınız? Kodunuzda nereye bakacağınızı gösterin.
3. **Filtre açıkken yanlış kayıt:** Filtre açıkken seçtiğim kaydı silmek istiyorum ama başka bir kayıt siliniyor. Seçilen kayıtla silinen kaydın aynı olduğunu kodda nasıl güvenceye alırsınız? Çözümünüzü benzer adlı iki kayıtla nasıl denersiniz?

## README gereksinimleri

README.md şu bilgileri içermelidir:

- Projenin konusu ve özeti: uygulama ne işe yarar, kimin için ve hangi ihtiyacı karşılar?
- Temel özellikler ve kısa kullanım örneği.
- Kullanılan .NET SDK ve Avalonia sürümleri.
- Ek paketler ve önemli dosyaların görevleri.
- Kayıtların hangi JSON dosyasına kaydedildiği.
- İlk açılışta verilerin nasıl yüklendiği.
- İlk kez indiren kişinin hangi klasörü/proje dosyasını açacağı, hangi SDK'yı kuracağı ve uygulamayı nasıl çalıştıracağı.
- Geçerli terminal komutları.
- Demo hesabının nasıl açılacağı.

## Sunum kanıtları

Sunumda uygulama çalıştırılmalı; ekleme, listeleme/ayrıntı, güncelleme, silme, doğrulama, arama, filtre temizleme ve uygulamayı kapatıp yeniden açınca verilerin korunması gösterilmelidir. Teknik sorular kod üzerinden yanıtlanmalıdır.

**Not:** Öğretmen belgesinde kayıt alanlarının tam listesi belirtilmemiştir. Alanlar Mulip'in şarkı kütüphanesi konusuna göre minimum ve tutarlı seçilmeli; görsel süsleme yerine çalışan işlemler ve kod açıklaması önceliklendirilmelidir.
