using BreatheGuard.Services;

namespace BreatheGuard.Views;

public partial class LoginPage : ContentPage
{
    public LoginPage()
    {
        InitializeComponent();
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        string username = UsernameEntry.Text?.ToLower() ?? "";
        string password = PasswordEntry.Text ?? "";
        
        var db = new DatabaseService();
        var user = await db.AuthenticateUserAsync(username, password);
        
        if (user != null)
        {
            await Navigation.PushAsync(new VerificationPage(user.Username, user.Role));
        }
        else
        {
            await DisplayAlert("Login Gagal", "Username atau Password salah.", "OK");
        }
    }
}
