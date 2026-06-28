using BreatheGuard.Services;

namespace BreatheGuard.Views;

public partial class DashboardPage : ContentPage
{
    private NlpService _nlpService = new NlpService();
    private NeuralNetworkService _nnService = new NeuralNetworkService();

    public DashboardPage(string role)
    {
        InitializeComponent();
        WelcomeLabel.Text = $"Selamat Datang, {role}";

        // Tampilkan peta dari Resources/Raw
        LoadMapAsync();

        // Diferensiasi UI berdasarkan role
        if (role == "Admin")
        {
            AdminPanelButton.IsVisible = true;
            ChatBoxContainer.IsVisible = false; // Sembunyikan chatbox dari Admin
        }
        else if (role == "Operator")
        {
            OperatorPanelButton.IsVisible = true;
            ChatBoxContainer.IsVisible = false; // Sembunyikan chatbox dari Operator
        }
        else
        {
            // Pengguna Umum
            ChatBoxContainer.IsVisible = true;
            AdminPanelButton.IsVisible = false;
            OperatorPanelButton.IsVisible = false;
        }
    }

    private async void LoadMapAsync()
    {
        try
        {
            // Gunakan OpenAppPackageFileAsync untuk membaca dari folder Raw
            using var stream = await FileSystem.OpenAppPackageFileAsync("map.html");
            using var reader = new StreamReader(stream);
            string html = await reader.ReadToEndAsync();
            
            MapWebView.Source = new HtmlWebViewSource { Html = html };
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", "Gagal memuat peta: " + ex.Message, "OK");
        }
    }

    private async void OnAnalyzeSymptomClicked(object sender, EventArgs e)
    {
        string userInput = SymptomEntry.Text ?? "";
        if (string.IsNullOrWhiteSpace(userInput)) return;

        // Tambah Bubble Chat User (Kanan)
        AddChatBubble($"{userInput}", true);
        SymptomEntry.Text = "";

        // Simulasi pembacaan sensor IoT lingkungan
        double sensorPm25 = 85.5; 
        double sensorTemp = 32.0; 
        double sensorHum = 65.0;  

        // Prediksi AQI menggunakan AI Neural Network
        int predictedAqi = _nnService.PredictAqi(sensorPm25, sensorTemp, sensorHum);
        
        // Panggil NLP API
        string result = await _nlpService.AnalyzeWithGeminiAsync(userInput, predictedAqi);
        
        // Bersihkan tanda bintang markdown ganda dari respons AI agar rapi
        result = result.Replace("*🤖 Diagnosis oleh AI Gemini:*\n\n", "");

        // Tambah Bubble Chat AI (Kiri)
        AddChatBubble($"🤖 Bot: {result}", false);
        
        // Auto scroll ke bawah
        await ChatScrollView.ScrollToAsync(ChatContainer, ScrollToPosition.End, true);

        // Simpan log ke Database SQLite
        var db = new DatabaseService();
        await db.SaveDiagnosisAsync(new NlpDiagnosisLog
        {
            Tanggal = DateTime.Now,
            Keluhan = userInput,
            AqiSaatIni = predictedAqi,
            SaranAi = result
        });
    }

    private void AddChatBubble(string message, bool isUser)
    {
        var frame = new Frame
        {
            BackgroundColor = isUser ? Color.FromArgb("#42C0FB") : Color.FromArgb("#002D40"),
            CornerRadius = 10,
            Padding = 10,
            HorizontalOptions = isUser ? LayoutOptions.End : LayoutOptions.Start,
            MaximumWidthRequest = 300
        };

        var label = new Label
        {
            Text = message,
            TextColor = isUser ? Colors.White : Colors.LightGray,
            FontSize = 14
        };

        frame.Content = label;
        ChatContainer.Children.Add(frame);
    }
}
