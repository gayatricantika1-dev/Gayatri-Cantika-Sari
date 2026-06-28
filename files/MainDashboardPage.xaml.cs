using BreatheGuard.Services;

namespace BreatheGuard.files;

public partial class MainDashboardPage : ContentPage
{
    private NlpService _nlpService = new NlpService();
    private NeuralNetworkService _nnService = new NeuralNetworkService();
    private int _currentAqi = 75; 
    private string _role;

    public MainDashboardPage(string role)
    {
        InitializeComponent();
        _role = role;
        WelcomeLabel.Text = $"Selamat Datang, {role}";

        if (role == "Admin")
        {
            AdminPanelButton.IsVisible = true;
            ChatBoxContainer.IsVisible = false; // Sembunyikan chatbox
        }
        else if (role == "Operator")
        {
            OperatorPanelButton.IsVisible = true;
            ChatBoxContainer.IsVisible = false; // Sembunyikan chatbox
        }
        else
        {
            ChatBoxContainer.IsVisible = true;
        }
        
        LoadMapAsync();
        
        RegionPicker.SelectedIndex = 0; // Default Gresik
    }

    private void LoadMapAsync()
    {
        try
        {
            // Menampilkan langsung peta live dari IQAir agar persis seperti yang diinginkan (Peta + Heatmap + Ranking)
            MapWebView.Source = "https://www.iqair.com/id/air-quality-map";
        }
        catch (Exception ex)
        {
            DisplayAlert("Error", "Gagal memuat peta: " + ex.Message, "OK");
        }
    }

    private void OnRegionChanged(object sender, EventArgs e)
    {
        string selected = RegionPicker.SelectedItem?.ToString();
        Random rnd = new Random();
        
        // Simulasi input sensor berdasarkan daerah
        double pm25 = rnd.Next(20, 150);
        double temp = rnd.Next(28, 35);
        double hum = rnd.Next(50, 80);
        
        // Prediksi AQI menggunakan AI Neural Network
        _currentAqi = _nnService.PredictAqi(pm25, temp, hum);
        
        string status = _currentAqi < 50 ? "Baik" : (_currentAqi < 100 ? "Sedang" : "Buruk");
        Color statusColor = _currentAqi < 50 ? Colors.LimeGreen : (_currentAqi < 100 ? Color.FromArgb("#F39C12") : Colors.Red);
        
        AqiTitleLabel.Text = $"Kualitas Udara - {selected}";
        AqiValueLabel.Text = $"{_currentAqi} - {status}";
        AqiValueLabel.TextColor = statusColor;
        AqiMovingAverageLabel.Text = $"Moving Average (24h): {_currentAqi - 3}";
    }

    private async void OnSendChatClicked(object sender, EventArgs e)
    {
        string userInput = ChatInput.Text ?? "";
        if (string.IsNullOrWhiteSpace(userInput)) return;

        AddChatBubble($"Anda: {userInput}", true);
        ChatInput.Text = "";

        // Panggil NLP API Gemini
        string result = await _nlpService.AnalyzeWithGeminiAsync(userInput, _currentAqi);
        
        // Bersihkan formatting aneh
        result = result.Replace("*🤖 Diagnosis oleh AI Gemini:*\n\n", "");

        AddChatBubble($"🤖 Bot: {result}", false);
        
        await ChatScrollView.ScrollToAsync(ChatContainer, ScrollToPosition.End, true);

        // Simpan log ke Database SQLite
        var db = new DatabaseService();
        await db.SaveDiagnosisAsync(new NlpDiagnosisLog
        {
            Role = _role,
            Tanggal = DateTime.Now,
            Keluhan = userInput,
            AqiSaatIni = _currentAqi,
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

    private async void OnViewDatabaseClicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(new HistoryPage(_role));
    }
}
