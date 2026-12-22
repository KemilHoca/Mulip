# Mulip'e katkı

[English](#contributing-to-mulip)

Mulip'in kaynak kodu görülebilir, ama Mulip açık kaynak değildir; koşulları [LICENSE](LICENSE) dosyasındadır. Hata bildirimleri, fikirler ve kod önerileri memnuniyetle okunur.

## Hata bildirme ve fikir önerme

[Issues](https://github.com/KemilHoca/Mulip/issues) sayfasında yeni bir kayıt açın.

- **Hata için:** Mulip'in sürümü (Yardım > Mulip hakkında), işletim sisteminiz, ne yaptığınız, ne beklediğiniz ve ne olduğu.
- **Fikir için:** Neye ihtiyaç duyduğunuz ve nerede kullanacağınız.
- **Güvenlik sorunu için:** Ayrıntıyı herkese açık yazmayın. Yalnız "güvenlik sorunu buldum" diyen bir kayıt açın; size nasıl ileteceğiniz yazılır.

Parola, kurtarma anahtarı, hesap dosyası veya kişisel müzik eklemeyin. Issues herkese açıktır.

## Kod önerme

1. Büyük bir değişiklikse önce Issues'ta konuşalım; boşuna emek vermeyin.
2. Depoyu GitHub'da çatallayın (fork) ve değişikliği kendi kopyanızda yapın. Tek öneride tek konu olsun.
3. Testleri çalıştırın: `dotnet test Mulip.sln -m:1`. Yeni davranış için test ekleyin.
4. Görünen her metni hem Türkçe hem İngilizce yazın (`Strings.resx` ve `Strings.en.resx`).
5. Yeni bir paket ekleyecekseniz nedenini ve lisansını yazın.
6. GitHub'dan pull request açın ve neyi neden değiştirdiğinizi anlatın.

Her öneri kabul edilmeyebilir. Kabul edilenler düzenlenerek eklenebilir.

Kurulum ve proje yapısı [README](README.md) dosyasında, kuralların tamamı `docs/specs` klasöründedir.

## Gönderdiğiniz kodun hakları

Pull request açarak şunları kabul edersiniz:

- Gönderdiğiniz kodu, metni veya görseli siz hazırladınız ya da paylaşma hakkınız var.
- KemilHoca'ya, katkınızı Mulip'in içinde kullanmak, değiştirmek ve Mulip'le birlikte dağıtmak için kalıcı, geri alınamaz, dünya çapında geçerli ve ücretsiz izin verirsiniz. Bu izin, Mulip'in lisansı ileride değişse de sürer.
- Katkınızın telif hakkı sizde kalır; onu başka yerlerde de kullanabilirsiniz.
- Katkı için ücret ödenmez ve Mulip'in geri kalanı üzerinde hak doğmaz.

---

# Contributing to Mulip

Mulip's source code can be viewed, but Mulip is not open source; the terms are in [LICENSE](LICENSE). Bug reports, ideas and code proposals are welcome.

## Reporting a bug or suggesting an idea

Open a new entry on the [Issues](https://github.com/KemilHoca/Mulip/issues) page.

- **For a bug:** the Mulip version (Help > About Mulip), your operating system, what you did, what you expected and what happened.
- **For an idea:** what you need and where you would use it.
- **For a security problem:** do not post the details publicly. Open an entry that only says you found a security problem; you will be told how to send it.

Do not attach passwords, recovery keys, account files or personal music. Issues are public.

## Proposing code

1. For a large change, let's talk in Issues first so your effort is not wasted.
2. Fork the repository on GitHub and make the change in your own copy. Keep one topic per proposal.
3. Run the tests: `dotnet test Mulip.sln -m:1`. Add tests for new behavior.
4. Write every visible text in both Turkish and English (`Strings.resx` and `Strings.en.resx`).
5. If you add a package, state why and under which license.
6. Open a pull request on GitHub and explain what you changed and why.

Not every proposal is accepted. Accepted ones may be edited before they are added.

Setup and project structure are in the [README](README.md); the full rules are in `docs/specs`. Both are in Turkish.

## Rights to the code you send

By opening a pull request you agree that:

- You made the code, text or image you send, or you have the right to share it.
- You give KemilHoca a permanent, irrevocable, worldwide, royalty-free permission to use and change your contribution within Mulip and to distribute it as part of Mulip. This permission continues even if Mulip's license changes later.
- You keep the copyright to your contribution and may use it elsewhere.
- Contributions are unpaid and give no rights over the rest of Mulip.

If the Turkish and English texts differ, the Turkish text applies.
