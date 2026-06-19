namespace BreatheGuard.files;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        string username = UsernameEntry.Text?.Trim() ?? "";
        string password = PasswordEntry.Text?.Trim() ?? "";

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            await DisplayAlert("Error", "Username dan Password tidak boleh kosong.", "OK");
            return;
        }
        
        // Ambil role dari penyimpanan lokal (Mock DB)
        string savedRole = Preferences.Get($"role_{username}", "Pengguna Umum");
        
        // Lanjut ke verifikasi wajah (Login flow)
        await Navigation.PushAsync(new FaceVerificationPage(username, savedRole, isRegistration: false));
    }

    private async void OnRegisterClicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(new RegisterPage());
    }
}
