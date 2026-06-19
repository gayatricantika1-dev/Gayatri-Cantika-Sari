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
        string role = username == "admin" ? "Admin" : "User";
        
        await Navigation.PushAsync(new VerificationPage(role));
    }
}
