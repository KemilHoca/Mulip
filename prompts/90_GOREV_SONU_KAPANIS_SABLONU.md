# Görev Sonu Kontrol Listesi

Her Claude Code görevinin sonunda aşağıdaki soruları yanıtla:

1. Görev kapsamı tamamlandı mı? Tamamlanmadıysa hangi maddeler kaldı?
2. Hangi dosyalar oluşturuldu/değiştirildi?
3. Her değişiklik hangi gereksinimi karşılıyor?
4. Hangi build/test komutları gerçekten çalıştırıldı?
5. Testlerin gerçek sonucu ne? Çalıştırılmayan test var mı?
6. Kullanıcı değişiklikleri veya mevcut dosyalar etkilendi mi?
7. Veri kaybı, güvenlik, lisans veya platform riski kaldı mı?
8. Kullanıcının anlaması gereken sınıf/metot/akış hangisi?
9. README ve ilgili şartname güncellendi mi?
10. Git işlemi gerekiyor mu? Gerekiyorsa hiçbir Git işlemi yapma; kullanıcıya komutları ve önerilen commit mesajını sun.
11. Bir sonraki en küçük mantıklı görev ne? Kendiliğinden başlama; kullanıcı onayını bekle.

Raporu Türkçe ve sade yaz. Çalıştırılmamış testleri başarılı gibi gösterme.
