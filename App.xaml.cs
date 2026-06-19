using Microsoft.Extensions.DependencyInjection;

using BreatheGuard.files;

namespace BreatheGuard;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new NavigationPage(new files.MainPage()));
	}
}