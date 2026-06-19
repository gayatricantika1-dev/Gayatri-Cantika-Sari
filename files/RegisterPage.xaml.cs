namespace BreatheGuard.files;

public partial class RegisterPage : ContentPage
{
    public RegisterPage()
    {
        InitializeComponent();
        RolePicker.SelectedIndex = 0; // Default
    }

    private async void OnRegisterClicked(object sender, EventArgs e)
    {
        string user = RegUsernameEntry.Text?.Trim();
        string pass = RegPasswordEntry.Text;
        string confPass = RegConfirmPasswordEntry.Text;
        string role = RolePicker.SelectedItem?.ToString();

        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass) || string.IsNullOrEmpty(role))
        {
            ShowNlpError("Harap lengkapi semua data pendaftaran Anda. Data yang tidak valid tidak dapat diproses.");
            return;
        }

        if (pass != confPass)
        {
            ShowNlpError("Password dan Konfirmasi Password tidak sama. Silakan periksa kembali ketikan Anda.");
            return;
        }

        // Simpan data di Preferences (Mock DB)
        Preferences.Set($"user_{user}", pass);
        Preferences.Set($"role_{user}", role);

        // Lanjut ke halaman registrasi wajah (Registration flow)
        await Navigation.PushAsync(new FaceVerificationPage(user, role, isRegistration: true));
    }

    private void ShowNlpError(string nlpMessage)
    {
        NlpErrorLabel.Text = $"🤖 [Bantuan NLP]: {nlpMessage}";
        NlpErrorLabel.IsVisible = true;
    }
}
