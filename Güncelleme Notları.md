# Güncelleme Notları

Mulip'in sürümlerinde kullanıcı için neyin değiştiğini anlatır. En yeni sürüm en üsttedir. Sürüm numarası uygulamada **Yardım > Mulip hakkında** bölümünde yazar.

Mulip kendini güncellemez. Yeni sürümü GitHub sayfasından indirip eskisinin üzerine kurarsınız; hesaplarınız ve demo verileriniz yerinde kalır.

## Hazırlanan sürüm (henüz yayımlanmadı)

### Yenilikler

- **Şifresiz hesaplar:** Yeni hesap açarken "Hesabı şifrele" işaretini kaldırırsanız kendi müziğinizi ve videolarınızı ekleyebilirsiniz. Parola isteğe bağlıdır ve güvenlik sorusuyla kurtarılır. Yedek tek bir `.mylibrary-open` dosyasıdır.
- **Daha küçük kütüphane:** Eklenen MP3 ve AAC (M4A) şarkılar olduğu gibi saklanır, artık büyümez. Diğer biçimler FLAC olur. Önceden eklenen şarkılar değişmez.
- **Kullanılan alan:** Ayarlar'da şarkıların, videoların, görsellerin ve toplamın diskte ne kadar yer kapladığı yazar.
- **İçe aktarma:** Sanatçı, albüm ve tür listeden seçilebilir. Bir videonun yalnız sesi şarkı olarak eklenebilir.
- **Gezinme:** Sayfalarda önceki ve sonraki düğmeleri var; farenin yan tuşları da çalışır. Sanatçı, albüm ve şarkı adlarına tıklayınca sayfaları açılır.
- **Şarkı sayfası:** Şarkının kaç kez dinlendiğini ve bütün bilgilerini gösterir.
- **Kuyruk:** Çalan şarkı en üstte durur, tek tıkla başka şarkıya geçilir. Şarkının nereden çalındığı yazar.
- **Görünüm:** Yeni logo ve açılış animasyonu, özel renk paleti, kaydedilen renkler. Windows'ta pencere çubuğu kalktı.
- **Stereo ses:** Tek kulaklıkla dinleyenler için kapatılabilir.
- **Kurulum ekranı:** Windows kurulum programı Mulip'in renklerini ve logosunu kullanır.
- **Yardım:** Mulip'in lisans durumu ve geliştiricisi yazar.

### Değişenler

- Uygulama açılınca ve hesaptan çıkınca hesap listesi gelir.
- Pencerenin X düğmesi Mulip'i sistem tepsisine küçültür. Ayarlar'dan kapatılabilir.
- Bildirimler oynatıcının üstünde çıkar ve 2 saniye sonra kaybolur; hatalar siz kapatana kadar kalır.
- Boşluk tuşu her yerde oynatır ve duraklatır. Düğmelere Enter ile basılır.
- Geçmişten silme ile Smart Mix'te gizleme ve sıfırlama Ctrl+Z ile geri alınır.

### Düzeltilenler

- Yumuşak geçiş, şarkı kendiliğinden bitince de duyuluyor.
- Şarkı çalarken animasyonlar ve tam ekrandaki sözler takılmıyor.
- Tam ekranda pencere daralınca önce paneller, en son kapak küçülür.
- Dosyalar İçe Aktar sayfasının her yerine bırakılabiliyor.
- WMA olarak dışa aktarılan büyük kapaklı şarkının süresi başka programlarda doğru görünüyor.

### Bilmeniz gerekenler

- Bu sürümle değiştirilen kütüphane eski sürümlerle açılmaz.
- Şifresiz bir hesabı 0.12.0 ile açmayın. Eski sürüm bu hesap türünü tanımaz ve hesabı kullanılamaz duruma getirebilir.
- Şifreli hesaplara henüz müzik ve video eklenemez.
- macOS sürümü gerçek bir Mac'te denenmedi.

## 0.12.0 (18 Aralık 2026)

İlk kurulum paketi; yalnız deneme için yapıldı.

- Şarkı, sanatçı, albüm ve çalma listesi yönetimi; arama, filtreler, çöp kutusu, geri al ve yinele
- Parolayla korunan şifreli hesaplar, yedekleme, geri yükleme ve birleştirme
- Demo'da müzik ve video içe aktarma, oynatıcı, şarkı sözleri, Canvas
- Dinleme geçmişi, istatistikler, hedefler, Smart Mix
- Müziği ve istatistikleri dışa aktarma
- Türkçe ve İngilizce arayüz, koyu ve açık tema, internetsiz yardım
