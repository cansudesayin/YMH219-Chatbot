using System.Text;
using System.Text.Json;

namespace Chatbot
{
    // Sohbet sırasında oluşan, kullanıcıya gösterilebilecek hatalar
    public class ChatHatasi : Exception
    {
        public ChatHatasi(string mesaj, Exception? icHata = null) : base(mesaj, icHata) { }
    }

    // Bilgisayarda yerel çalışan Ollama üzerinden bir dil modeliyle (LLM) sohbeti yöneten servis sınıfı.
    // Konuşma geçmişini bir listede tutar ve her istekte tamamını modele gönderir;
    // böylece bot önceki mesajların bağlamını korur.
    public class ChatServisi : IDisposable
    {
        public const string VarsayilanAdres = "http://localhost:11434";

        private readonly HttpClient istemci;
        private readonly List<Mesaj> gecmis = new List<Mesaj>();

        public string Model { get; set; } = "";
        public string SistemTalimati { get; set; } = "";
        public IReadOnlyList<Mesaj> Gecmis => gecmis;

        public ChatServisi(string adres = VarsayilanAdres)
        {
            // Yerel model işlemcide çalıştığı için uzun yanıtlar zaman alabilir
            istemci = new HttpClient { BaseAddress = new Uri(adres), Timeout = TimeSpan.FromMinutes(3) };
        }

        // Ollama'da indirilmiş modellerin listesi (GET /api/tags)
        public async Task<List<string>> ModelleriGetirAsync()
        {
            string json = await IstekGonderAsync(() => istemci.GetAsync("/api/tags"));
            try
            {
                using JsonDocument belge = JsonDocument.Parse(json);
                return belge.RootElement.GetProperty("models").EnumerateArray()
                            .Select(m => m.GetProperty("name").GetString() ?? "")
                            .Where(ad => ad != "")
                            .OrderBy(ad => ad)
                            .ToList();
            }
            catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException)
            {
                throw new ChatHatasi("Ollama'dan beklenmeyen bir cevap geldi.", ex);
            }
        }

        // Kullanıcı mesajını geçmişe ekler, tüm geçmişi modele gönderir (POST /api/chat),
        // gelen yanıtı da geçmişe ekleyip döndürür
        public async Task<Mesaj> GonderAsync(string metin)
        {
            metin = metin.Trim();
            if (metin == "")
                throw new ArgumentException("Boş mesaj gönderilemez.");
            if (Model == "")
                throw new ChatHatasi("Önce bir model seçin.");

            Mesaj kullaniciMesaji = new Mesaj(Mesaj.Kullanici, metin, DateTime.Now);
            gecmis.Add(kullaniciMesaji);

            try
            {
                // İstek gövdesi: sistem talimatı (varsa) + konuşma geçmişinin tamamı
                List<object> mesajlar = new List<object>();
                if (SistemTalimati.Trim() != "")
                    mesajlar.Add(new { role = Mesaj.Sistem, content = SistemTalimati });
                mesajlar.AddRange(gecmis.Select(m => new { role = m.Rol, content = m.Icerik }));

                string govde = JsonSerializer.Serialize(new { model = Model, messages = mesajlar, stream = false });

                string json = await IstekGonderAsync(() =>
                    istemci.PostAsync("/api/chat", new StringContent(govde, Encoding.UTF8, "application/json")));

                Mesaj botMesaji = new Mesaj(Mesaj.Asistan, CevabiCozumle(json), DateTime.Now);
                gecmis.Add(botMesaji);
                return botMesaji;
            }
            catch
            {
                gecmis.Remove(kullaniciMesaji);   // yanıt alınamayan mesaj bağlamda kalmasın
                throw;
            }
        }

        public void Temizle()
        {
            gecmis.Clear();
        }

        public void GecmisiKaydet(string dosya)
        {
            SohbetDosyasi veri = new SohbetDosyasi(Model, SistemTalimati, gecmis.ToList());
            string json = JsonSerializer.Serialize(veri, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dosya, json, Encoding.UTF8);
        }

        public void GecmisiYukle(string dosya)
        {
            SohbetDosyasi? veri = JsonSerializer.Deserialize<SohbetDosyasi>(File.ReadAllText(dosya));
            if (veri == null || veri.Mesajlar == null)
                throw new ChatHatasi("Sohbet dosyası boş veya geçersiz.");

            gecmis.Clear();
            gecmis.AddRange(veri.Mesajlar.Where(m => m.Rol == Mesaj.Kullanici || m.Rol == Mesaj.Asistan));
            SistemTalimati = veri.SistemTalimati ?? "";
        }

        // Ortak istek gönderme ve ağ hatalarını anlaşılır mesajlara çevirme
        private static async Task<string> IstekGonderAsync(Func<Task<HttpResponseMessage>> istek)
        {
            try
            {
                using HttpResponseMessage cevap = await istek();
                string icerik = await cevap.Content.ReadAsStringAsync();
                if (!cevap.IsSuccessStatusCode)
                    throw new ChatHatasi($"Ollama hata döndürdü (HTTP {(int)cevap.StatusCode}). {HataMesajiniOku(icerik)}".Trim());
                return icerik;
            }
            catch (HttpRequestException ex)
            {
                throw new ChatHatasi("Ollama servisine bağlanılamadı. Ollama'nın kurulu ve çalışır durumda olduğundan emin olun (http://localhost:11434).", ex);
            }
            catch (TaskCanceledException ex)
            {
                throw new ChatHatasi("Model zamanında yanıt vermedi (zaman aşımı). Daha kısa bir mesaj deneyin veya daha küçük bir model seçin.", ex);
            }
        }

        // Örnek cevap: {"model":"qwen2.5:3b","message":{"role":"assistant","content":"Merhaba!"},"done":true}
        private static string CevabiCozumle(string json)
        {
            try
            {
                using JsonDocument belge = JsonDocument.Parse(json);
                string icerik = belge.RootElement.GetProperty("message").GetProperty("content").GetString() ?? "";
                if (icerik.Trim() == "")
                    throw new ChatHatasi("Model boş bir yanıt döndürdü.");
                return icerik.Trim();
            }
            catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException)
            {
                throw new ChatHatasi("Modelden beklenmeyen bir cevap geldi.", ex);
            }
        }

        // Ollama hata cevabı: {"error":"model \"x\" not found, try pulling it first"}
        private static string HataMesajiniOku(string json)
        {
            try
            {
                using JsonDocument belge = JsonDocument.Parse(json);
                return belge.RootElement.TryGetProperty("error", out JsonElement hata) && hata.ValueKind == JsonValueKind.String
                     ? hata.GetString() ?? "" : "";
            }
            catch (JsonException)
            {
                return "";
            }
        }

        public void Dispose()
        {
            istemci.Dispose();
        }
    }
}