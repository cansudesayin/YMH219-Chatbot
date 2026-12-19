using System.Text.Json;

namespace Chatbot
{
    public partial class Form1 : Form
    {
        // Bota verilebilecek hazır roller (sistem talimatları)
        private record BotRolu(string Ad, string Talimat)
        {
            public override string ToString() => Ad;
        }

        private static readonly BotRolu[] Roller =
        {
            new BotRolu("Genel asistan",
                "Sen yardımsever bir asistansın. Kullanıcıya Türkçe, açık ve doğru yanıtlar ver."),
            new BotRolu("NTP ders asistanı (C#)",
                "Sen bir üniversitede Nesne Tabanlı Programlama (C#) dersinin asistanısın. Kavramları öğrenciye Türkçe, kısa kod örnekleriyle ve adım adım açıkla."),
            new BotRolu("Kısa cevap veren asistan",
                "Sorulara Türkçe olarak en fazla 2-3 cümleyle kısa ve net cevap ver."),
            new BotRolu("Rol yok (sistem talimatı gönderilmez)", "")
        };

        private const string OnerilenModel = "qwen2.5:3b";

        private readonly ChatServisi servis = new ChatServisi();

        private readonly ComboBox cmbModel = new ComboBox();
        private readonly Button btnYenile = new Button();
        private readonly ComboBox cmbRol = new ComboBox();
        private readonly RichTextBox rtbSohbet = new RichTextBox();
        private readonly TextBox txtMesaj = new TextBox();
        private readonly Button btnGonder = new Button();
        private readonly Button btnTemizle = new Button();
        private readonly Button btnKaydet = new Button();
        private readonly Button btnYukle = new Button();

        private readonly StatusStrip durumCubugu = new StatusStrip();
        private readonly ToolStripStatusLabel lblDurum = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel lblBaglam = new ToolStripStatusLabel();
        private readonly ToolStripProgressBar prgBekleme = new ToolStripProgressBar();

        public Form1()
        {
            InitializeComponent();
            ArayuzuOlustur();

            FormClosing += (s, e) => servis.Dispose();
            Shown += async (s, e) => await ModelleriYukleAsync();

            BaglamBilgisiniGuncelle();
        }

        // ---------- Arayüz ----------

        private void ArayuzuOlustur()
        {
            Text = "LLM Sohbet Botu (Ollama) - YMH219";
            ClientSize = new Size(900, 680);
            MinimumSize = new Size(700, 500);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10F);

            // Üst satır: model ve rol seçimi
            cmbModel.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbModel.Width = 200;
            cmbModel.SelectedIndexChanged += (s, e) =>
            {
                if (cmbModel.SelectedItem is string model)
                {
                    servis.Model = model;
                    DurumYaz($"Seçili model: {model}");
                }
            };

            Buton(btnYenile, "Yenile", 80);
            btnYenile.Click += async (s, e) => await ModelleriYukleAsync();

            cmbRol.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRol.Width = 280;
            cmbRol.Items.AddRange(Roller);
            cmbRol.SelectedIndexChanged += CmbRol_SelectedIndexChanged;

            FlowLayoutPanel ustSatir = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(2) };
            ustSatir.Controls.AddRange(new Control[] { Etiket("Model:"), cmbModel, btnYenile, Etiket("Bot rolü:"), cmbRol });

            // Sohbet alanı
            rtbSohbet.Dock = DockStyle.Fill;
            rtbSohbet.ReadOnly = true;
            rtbSohbet.BackColor = Color.White;
            rtbSohbet.Font = new Font("Segoe UI", 11F);
            rtbSohbet.BorderStyle = BorderStyle.FixedSingle;

            // Mesaj yazma alanı
            txtMesaj.Multiline = true;
            txtMesaj.Dock = DockStyle.Fill;
            txtMesaj.ScrollBars = ScrollBars.Vertical;
            txtMesaj.Font = new Font("Segoe UI", 11F);
            txtMesaj.KeyDown += TxtMesaj_KeyDown;

            btnGonder.Text = "Gönder";
            btnGonder.Dock = DockStyle.Fill;
            btnGonder.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnGonder.Click += async (s, e) => await GonderAsync();

            TableLayoutPanel yazmaAlani = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Height = 80 };
            yazmaAlani.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            yazmaAlani.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
            yazmaAlani.Controls.Add(txtMesaj, 0, 0);
            yazmaAlani.Controls.Add(btnGonder, 1, 0);

            // Alt satır: geçmiş işlemleri
            Buton(btnTemizle, "Geçmişi Temizle", 140);
            btnTemizle.Click += (s, e) => GecmisiTemizle(onaySor: true);

            Buton(btnKaydet, "Sohbeti Kaydet", 130);
            btnKaydet.Click += BtnKaydet_Click;

            Buton(btnYukle, "Sohbet Yükle", 120);
            btnYukle.Click += BtnYukle_Click;

            Label lblIpucu = new Label
            {
                Text = "Enter: gönder · Shift+Enter: yeni satır · /temizle: geçmişi siler",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Margin = new Padding(12, 12, 3, 3)
            };

            FlowLayoutPanel altSatir = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(2) };
            altSatir.Controls.AddRange(new Control[] { btnTemizle, btnKaydet, btnYukle, lblIpucu });

            TableLayoutPanel ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            ana.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.Controls.Add(ustSatir, 0, 0);
            ana.Controls.Add(rtbSohbet, 0, 1);
            ana.Controls.Add(yazmaAlani, 0, 2);
            ana.Controls.Add(altSatir, 0, 3);

            lblDurum.Spring = false;
            lblBaglam.Margin = new Padding(20, 3, 0, 2);
            lblDurum.TextAlign = ContentAlignment.MiddleLeft;
            lblDurum.Text = "Hazır";
            prgBekleme.Style = ProgressBarStyle.Marquee;
            prgBekleme.Visible = false;
            durumCubugu.Items.Add(lblDurum);
            durumCubugu.Items.Add(lblBaglam);
            durumCubugu.Items.Add(prgBekleme);

            Controls.Add(ana);
            Controls.Add(durumCubugu);

            cmbRol.SelectedIndex = 0;
        }

        private static Label Etiket(string metin)
        {
            return new Label { Text = metin, AutoSize = true, Margin = new Padding(8, 8, 3, 3) };
        }

        // Buton yazıya göre genişler (ekran ölçeklendirmesinde yazı kesilmesin)
        private static void Buton(Button buton, string metin, int enAzGenislik)
        {
            buton.Text = metin;
            buton.AutoSize = true;
            buton.MinimumSize = new Size(enAzGenislik, 34);
        }

        // ---------- Model ve rol ----------

        private async Task ModelleriYukleAsync()
        {
            DurumYaz("Ollama'ya bağlanılıyor...");
            btnYenile.Enabled = false;
            try
            {
                List<string> modeller = await servis.ModelleriGetirAsync();

                cmbModel.Items.Clear();
                cmbModel.Items.AddRange(modeller.ToArray());

                if (modeller.Count == 0)
                {
                    servis.Model = "";
                    SistemMesajiYaz($"Ollama çalışıyor ama indirilmiş model yok. Terminalde şu komutla bir model indirin: ollama pull {OnerilenModel}");
                    DurumYaz("İndirilmiş model yok.");
                    return;
                }

                int onerilen = modeller.IndexOf(OnerilenModel);
                cmbModel.SelectedIndex = onerilen >= 0 ? onerilen : 0;
                SistemMesajiYaz($"Ollama'ya bağlanıldı. Model: {servis.Model}. Bir mesaj yazarak sohbete başlayabilirsiniz.");
            }
            catch (ChatHatasi ex)
            {
                SistemMesajiYaz(ex.Message);
                DurumYaz("Ollama'ya bağlanılamadı.");
                MessageBox.Show(ex.Message + "\n\nOllama'yı başlattıktan sonra 'Yenile' butonuna basın.",
                                "Bağlantı hatası", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                btnYenile.Enabled = true;
            }
        }

        private void CmbRol_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (cmbRol.SelectedItem is not BotRolu rol) return;
            servis.SistemTalimati = rol.Talimat;
            if (servis.Gecmis.Count > 0)
                SistemMesajiYaz($"Bot rolü değişti: {rol.Ad} (sonraki mesajlardan itibaren geçerli)");
        }

        // ---------- Sohbet ----------

        private async void TxtMesaj_KeyDown(object? sender, KeyEventArgs e)
        {
            // Enter gönderir, Shift+Enter yeni satır ekler
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                if (btnGonder.Enabled)
                    await GonderAsync();
            }
        }

        private async Task GonderAsync()
        {
            string metin = txtMesaj.Text.Trim();
            if (metin == "") return;

            // Komut: geçmişi temizle
            if (metin.Equals("/temizle", StringComparison.OrdinalIgnoreCase))
            {
                txtMesaj.Clear();
                GecmisiTemizle(onaySor: false);
                return;
            }

            if (servis.Model == "")
            {
                MessageBox.Show("Önce bir model seçin. Model listesi boşsa Ollama'yı başlatıp 'Yenile' butonuna basın.",
                                "Model seçilmedi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            txtMesaj.Clear();
            MesajYaz("Sen", metin, DateTime.Now, Color.SteelBlue);
            Bekleniyor(true);
            try
            {
                // Yanıt beklenirken arayüz donmaz (async/await)
                Mesaj cevap = await servis.GonderAsync(metin);
                MesajYaz("Bot", cevap.Icerik, cevap.Zaman, Color.SeaGreen);
                DurumYaz($"Yanıt alındı ({servis.Model})");
            }
            catch (ChatHatasi ex)   // Ollama kapalı, model yok, zaman aşımı, beklenmeyen cevap
            {
                SistemMesajiYaz($"Mesaj gönderilemedi: {ex.Message}");
                txtMesaj.Text = metin;   // yazılan mesaj kaybolmasın, tekrar gönderilebilsin
                DurumYaz("Mesaj gönderilemedi.");
                MessageBox.Show(ex.Message, "Bot yanıt veremedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (ArgumentException ex)
            {
                DurumYaz(ex.Message);
            }
            finally
            {
                Bekleniyor(false);
                BaglamBilgisiniGuncelle();
                txtMesaj.Focus();
            }
        }

        // ---------- Geçmiş ----------

        private void GecmisiTemizle(bool onaySor)
        {
            if (onaySor && servis.Gecmis.Count > 0 &&
                MessageBox.Show("Sohbet geçmişi silinsin mi? Bot önceki mesajları artık hatırlamayacak.", "Geçmişi temizle",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            servis.Temizle();
            rtbSohbet.Clear();
            SistemMesajiYaz("Sohbet geçmişi temizlendi. Bot önceki mesajları artık hatırlamaz.");
            BaglamBilgisiniGuncelle();
            DurumYaz("Geçmiş temizlendi.");
        }

        private void BtnKaydet_Click(object? sender, EventArgs e)
        {
            if (servis.Gecmis.Count == 0)
            {
                MessageBox.Show("Kaydedilecek bir sohbet yok.", "Sohbet boş", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using SaveFileDialog dlg = new SaveFileDialog
            {
                Filter = "Sohbet dosyası (*.json)|*.json",
                FileName = $"sohbet-{DateTime.Now:yyyyMMdd-HHmm}.json"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                servis.GecmisiKaydet(dlg.FileName);
                DurumYaz($"Sohbet kaydedildi: {Path.GetFileName(dlg.FileName)}");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show($"Sohbet kaydedilemedi.\n\nAyrıntı: {ex.Message}", "Kayıt hatası",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnYukle_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog dlg = new OpenFileDialog { Filter = "Sohbet dosyası (*.json)|*.json" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                servis.GecmisiYukle(dlg.FileName);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is ChatHatasi)
            {
                MessageBox.Show($"Sohbet dosyası okunamadı.\n\nAyrıntı: {ex.Message}", "Yükleme hatası",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // Kayıttaki sistem talimatına uyan rolü seç
            int rolIndeks = Array.FindIndex(Roller, r => r.Talimat == servis.SistemTalimati);
            if (rolIndeks >= 0)
                cmbRol.SelectedIndex = rolIndeks;

            // Sohbeti yeniden çiz
            rtbSohbet.Clear();
            SistemMesajiYaz($"Sohbet yüklendi: {Path.GetFileName(dlg.FileName)}. Bot bu mesajların bağlamıyla devam eder.");
            foreach (Mesaj m in servis.Gecmis)
            {
                if (m.Rol == Mesaj.Kullanici)
                    MesajYaz("Sen", m.Icerik, m.Zaman, Color.SteelBlue);
                else
                    MesajYaz("Bot", m.Icerik, m.Zaman, Color.SeaGreen);
            }
            BaglamBilgisiniGuncelle();
            DurumYaz("Sohbet yüklendi.");
        }

        // ---------- Görünüm yardımcıları ----------

        private void MesajYaz(string kim, string metin, DateTime zaman, Color renk)
        {
            rtbSohbet.SelectionStart = rtbSohbet.TextLength;
            rtbSohbet.SelectionLength = 0;
            rtbSohbet.SelectionColor = renk;
            rtbSohbet.SelectionFont = new Font(rtbSohbet.Font, FontStyle.Bold);
            rtbSohbet.AppendText($"{kim} ({zaman:HH:mm}):{Environment.NewLine}");

            rtbSohbet.SelectionColor = Color.Black;
            rtbSohbet.SelectionFont = rtbSohbet.Font;
            rtbSohbet.AppendText(metin + Environment.NewLine + Environment.NewLine);
            rtbSohbet.ScrollToCaret();
        }

        private void SistemMesajiYaz(string metin)
        {
            rtbSohbet.SelectionStart = rtbSohbet.TextLength;
            rtbSohbet.SelectionLength = 0;
            rtbSohbet.SelectionColor = Color.Gray;
            rtbSohbet.SelectionFont = new Font(rtbSohbet.Font.FontFamily, 9.5F, FontStyle.Italic);
            rtbSohbet.AppendText($"— {metin}{Environment.NewLine}{Environment.NewLine}");
            rtbSohbet.SelectionFont = rtbSohbet.Font;
            rtbSohbet.ScrollToCaret();
        }

        private void Bekleniyor(bool bekliyor)
        {
            prgBekleme.Visible = bekliyor;
            btnGonder.Enabled = !bekliyor;
            btnGonder.Text = bekliyor ? "Bekleniyor..." : "Gönder";
            cmbModel.Enabled = !bekliyor;
            cmbRol.Enabled = !bekliyor;
            btnYenile.Enabled = !bekliyor;
            btnTemizle.Enabled = !bekliyor;
            btnYukle.Enabled = !bekliyor;
            Cursor = bekliyor ? Cursors.AppStarting : Cursors.Default;
            if (bekliyor)
                DurumYaz("Bot yazıyor... (yerel model, birkaç saniye sürebilir)");
        }

        private void BaglamBilgisiniGuncelle()
        {
            lblBaglam.Text = $"Bağlamdaki mesaj: {servis.Gecmis.Count}";
        }

        private void DurumYaz(string mesaj)
        {
            lblDurum.Text = mesaj;
        }
    }
}