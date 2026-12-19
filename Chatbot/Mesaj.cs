namespace Chatbot
{
    // Sohbetteki tek bir mesaj.
    // Rol: "system", "user" veya "assistant" (Ollama'nın beklediği değerler)
    public record Mesaj(string Rol, string Icerik, DateTime Zaman)
    {
        public const string Sistem = "system";
        public const string Kullanici = "user";
        public const string Asistan = "assistant";
    }

    // Sohbeti dosyaya kaydederken kullanılan yapı
    public record SohbetDosyasi(string Model, string SistemTalimati, List<Mesaj> Mesajlar);
}