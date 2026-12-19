# YMH219 - LLM ile Sohbet Botu (Chatbot)

Windows Forms ile geliştirilmiş, bilgisayarda yerel olarak çalışan bir büyük dil modeline (LLM) bağlanıp kullanıcıyla sohbet eden bir uygulama. Mesajlar **Ollama** servisine `HttpClient` ile **asenkron POST isteği** olarak gönderilir; istek gövdesi ve cevap **JSON** olarak `System.Text.Json` ile hazırlanır/çözümlenir. Konuşma geçmişi bir koleksiyonda tutulup her istekte modele gönderildiği için bot önceki mesajların **bağlamını korur**.

Bu proje **Nesne Tabanlı Programlama (YMH 219)** dersi ek uygulama ödevi kapsamında hazırlanmıştır.

## Kullanılan Teknolojiler

- **Dil:** C#
- **Platform:** .NET 10 (Windows Forms)
- **Geliştirme ortamı:** Visual Studio Community 2026
- **LLM servisi:** [Ollama](https://ollama.com) (yerel, ücretsiz) — model: **Qwen 2.5 3B** (`qwen2.5:3b`)
- **Web isteği:** `HttpClient` (`GET /api/tags`, `POST /api/chat`) + `async/await`
- **JSON:** `System.Text.Json` (`JsonSerializer`, `JsonDocument`)
- **NuGet paketleri:** Yok (yalnızca .NET'in yerleşik kütüphaneleri)

### Model tercihi

Bulut API yerine **yerel model** tercih edildi:

- Ücretsizdir, internet ve **API anahtarı gerektirmez**; depoda gizli tutulması gereken bir anahtar yoktur.
- Mesajlar bilgisayardan dışarı çıkmaz (gizlilik).
- Geliştirme sırasında Ollama, **WSL 2 (Ubuntu 24.04)** içinde çalıştırıldı; WSL 2 portları Windows'a aktardığı için uygulama servise `http://localhost:11434` adresinden ulaşır. Ollama'nın Windows sürümü de aynı adresi kullanır.

## Kurulum ve Çalıştırma

**Gereksinimler:** Windows, Visual Studio 2026 (".NET masaüstü geliştirme" iş yükü ile) ya da .NET 10 SDK ve **Ollama**.

1. **Ollama'yı kurun** (Windows sürümü veya WSL içinde) ve modeli indirin:
   ```bash
   ollama pull qwen2.5:3b
   ```
2. **Ollama'yı başlatın** (Windows sürümü arka planda kendiliğinden çalışır; WSL'de):
   ```bash
   ollama serve
   ```
3. Depoyu klonlayın ve çalıştırın:
   ```bash
   git clone https://github.com/cansudesayin/YMH219-Chatbot.git
   cd YMH219-Chatbot
   dotnet run --project Chatbot
   ```
   veya `YMH219-Chatbot.slnx` dosyasını Visual Studio ile açıp **F5**.

Uygulama açılışta Ollama'daki indirilmiş modelleri listeler ve `qwen2.5:3b` varsa onu seçer (yoksa listedeki ilk modeli).

## Temel Özellikler

- **Sohbet:** Mesaj yazılıp **Gönder** (veya **Enter**; **Shift+Enter** yeni satır) ile gönderilir; kullanıcı ve bot mesajları saatleriyle, renkli olarak gösterilir.
- **Bağlam yönetimi:** Konuşma geçmişi `List<Mesaj>` içinde tutulur ve her istekte modele gönderilir; bot önceki mesajları hatırlar. Durum çubuğunda bağlamdaki mesaj sayısı görünür.
- **Asenkron çalışma:** Yanıt beklenirken arayüz donmaz; buton "Bekleniyor..." olur, ilerleme göstergesi döner, model/rol seçimi geçici olarak kilitlenir.
- **Model seçimi:** Ollama'da kurulu modeller açılır listede gösterilir; **Yenile** ile liste güncellenir.
- **Bot rolü (sistem talimatı):** Genel asistan, **NTP ders asistanı (C#)**, kısa cevap veren asistan veya rolsüz. Seçilen rolün talimatı her istekte `system` mesajı olarak gönderilir.
- **Geçmişi temizleme:** **Geçmişi Temizle** butonu (onay sorulur) veya mesaj kutusuna `/temizle` komutu.
- **Sohbeti kaydetme / yükleme:** Sohbet; model, sistem talimatı ve mesajlarla birlikte JSON dosyasına kaydedilir. Yüklenen sohbet ekrana yeniden çizilir ve bot o bağlamla devam eder.
- **Hata yönetimi:** Uygulama çökmez, anlaşılır mesaj gösterir:
  - Ollama kapalı / erişilemiyor, zaman aşımı (3 dk), model bulunamadı (Ollama'nın hata mesajıyla), beklenmeyen veya boş cevap,
  - model seçilmemişken gönderme, kayıt dosyasının okunamaması/yazılamaması.
  - Yanıt alınamayan mesaj bağlamdan çıkarılır ve mesaj kutusuna geri yazılır, böylece tekrar gönderilebilir.

## Sınıf Tasarımı

| Sınıf | Görevi |
|---|---|
| `ChatServisi` | Sohbet mantığını kapsüller: konuşma geçmişi (bağlam), model ve sistem talimatı, `GET /api/tags` ile model listesi, `POST /api/chat` ile mesaj gönderme, JSON gövde hazırlama ve cevap çözümleme, ağ hatalarını `ChatHatasi`'na çevirme, sohbeti dosyaya kaydetme/yükleme (`IDisposable`) |
| `Mesaj` (record) | Tek bir mesaj: rol (`system` / `user` / `assistant`), içerik, zaman |
| `SohbetDosyasi` (record) | Kaydedilen sohbetin yapısı: model, sistem talimatı, mesajlar |
| `ChatHatasi` | Kullanıcıya gösterilecek sohbet hataları için özel istisna sınıfı |
| `Form1` | Arayüz: model ve rol seçimi, sohbet alanı, mesaj kutusu, geçmiş işlemleri ve durum çubuğu |

İstek gövdesi örneği (`POST /api/chat`):

```json
{
  "model": "qwen2.5:3b",
  "messages": [
    { "role": "system", "content": "Sen bir üniversitede Nesne Tabanlı Programlama (C#) dersinin asistanısın..." },
    { "role": "user", "content": "Merhaba, benim adım Cans." },
    { "role": "assistant", "content": "Merhaba Cans, nasıl yardımcı olabilirim?" },
    { "role": "user", "content": "Benim adım neydi?" }
  ],
  "stream": false
}
```

## Ekran Görüntüleri

**Bağlamın korunması: bot, önceki mesajda söylenen adı hatırlıyor**

![Bağlam](ekran-goruntuleri/ekran1.png)

**Bot rolü "NTP ders asistanı (C#)": kapsülleme açıklaması ve C# örneği**

![Ders asistanı](ekran-goruntuleri/ekran2.png)

**Ollama kapalıyken: anlaşılır hata mesajı, mesaj kutuya geri yazılıyor, uygulama çökmüyor**

![Hata mesajı](ekran-goruntuleri/ekran3.png)

**Sınırlama örneği: rol verilmeden sorulan soruya küçük modelin uydurduğu yanlış cevap, bağlamda kaldığı için rol değiştirildikten sonra da tekrarlanıyor**

![Yanlış cevap örneği](ekran-goruntuleri/ekran4.png)

## Bilinen Sınırlamalar ve Geliştirme Notları

- **Küçük model, sınırlı doğruluk:** `qwen2.5:3b` küçük bir modeldir; özellikle Türkçede bazen yanlış veya uydurma cevaplar verebilir. Testte rol verilmeden sorulan "Kapsülleme nedir?" sorusuna alakasız bir cevap verdi (ekran 4). Bu yanlış cevap geçmişte kaldığı için sonraki cevaplar da etkilendi; `/temizle` ile geçmiş silinip rol seçilerek ve soru netleştirilerek doğru cevap alındı (ekran 2). Daha büyük bir model seçilerek doğruluk artırılabilir.
- **Hız:** Model işlemcide çalıştığı için bir yanıt birkaç saniye ile 45 saniye arasında sürebilir (yanıtlar akış/stream olarak değil, tek parça alınır).
- **Bağlam büyüdükçe** her istekte tüm geçmiş gönderildiği için yanıt süresi uzar; çok uzun sohbetlerde modelin bağlam penceresi dolabilir.
- Ollama'nın kurulu ve çalışır olması gerekir; değilse uygulama uyarı verir.
- İleride eklenebilecekler: yanıtı kelime kelime gösterme (stream), Ollama adresini ayarlardan değiştirme, kod bloklarını renklendirme, uzun sohbetlerde eski mesajları özetleme.
- Uygulama yalnızca eğitsel amaçla hazırlanmıştır.

## Öğrenci Bilgileri

- **Ad Soyad:** Cansude Sayın
- **Öğrenci No:** 250541096
- **Ders:** Nesne Tabanlı Programlama (YMH 219)
