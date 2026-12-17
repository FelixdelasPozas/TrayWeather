using Microsoft.UI.Xaml;
namespace BvTrayWeather;

public partial class App : Application
{
    static Mutex mutex;
    MainWindow window;
    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        mutex = new Mutex(true, "bvTrayWeather.WinUI", out var first);
        if (!first) { Environment.Exit(0); return; }
        window = new MainWindow();
    }
}
