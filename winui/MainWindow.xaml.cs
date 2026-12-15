using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Input;
using H.NotifyIcon;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace BvTrayWeather;

public sealed partial class MainWindow : Window
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Settings settings = Settings.Load();
    readonly DispatcherTimer timer = new();
    bool loading = true, quitting;

    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);

    public MainWindow()
    {
        InitializeComponent();
        Title = "bvTrayWeather";
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(760 * scale), (int)(820 * scale)));
        AppWindow.Closing += (_, e) => { if (!quitting) { e.Cancel = true; this.Hide(); } };

        var menu = new MenuFlyout();
        void Item(string text, Action action) => menu.Items.Add(new MenuFlyoutItem { Text = text, Command = new Command(action) });
        Item("Abrir", () => Open(false));
        Item("Atualizar", async () => await Refresh());
        Item("Configurações", () => Open(true));
        menu.Items.Add(new MenuFlyoutSeparator());
        Item("Sair", () => { quitting = true; Tray.Dispose(); Close(); Environment.Exit(0); });
        Tray.ContextFlyout = menu;
        Tray.LeftClickCommand = new Command(() => Open(false));
        SetTrayIcon("…");
        Tray.ForceCreate();

        Unit.SelectedIndex = settings.Fahrenheit ? 1 : 0;
        ThemeBox.SelectedIndex = settings.Theme;
        Interval.Value = settings.Minutes;
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) Autostart.IsOn = key?.GetValue("bvTrayWeather") != null;
        Root.RequestedTheme = (ElementTheme)settings.Theme;
        loading = false;

        Nav.SelectedItem = HomeItem;
        timer.Interval = TimeSpan.FromMinutes(settings.Minutes);
        timer.Tick += async (_, _) => await Refresh();
        timer.Start();
        if (settings.City == null) Open(true); else _ = Refresh();
    }

    void Open(bool config)
    {
        Nav.SelectedItem = config ? Nav.SettingsItem : HomeItem;
        this.Show();
        Activate();
    }

    void OnNavigate(NavigationView sender, NavigationViewSelectionChangedEventArgs e)
    {
        SettingsPage.Visibility = e.IsSettingsSelected ? Visibility.Visible : Visibility.Collapsed;
        Home.Visibility = e.IsSettingsSelected ? Visibility.Collapsed : Visibility.Visible;
    }

    async void OnRefresh(object sender, RoutedEventArgs e) => await Refresh();

    async Task Refresh()
    {
        if (settings.City == null) return;
        try
        {
            var w = await Weather.Get(settings);
            Place.Text = settings.City;
            Updated.Text = "Atualizado às " + DateTime.Now.ToString("HH:mm");
            Emoji.Text = w.Icon; Temp.Text = w.Temp; Condition.Text = w.Condition; Feels.Text = w.Feels;
            Details.ItemsSource = w.Details; Hours.ItemsSource = w.Hours; Days.ItemsSource = w.Days;
            Error.IsOpen = false;
            SetTrayIcon(w.Temp);
            Tray.ToolTipText = $"{settings.City}\n{w.Temp} · {w.Condition}\n{w.Feels}";
        }
        catch (Exception ex) { Error.Message = ex.Message; Error.IsOpen = true; }
    }

    void SetTrayIcon(string text)
    {
        // The tray follows the taskbar color, which "system background" approximates.
        var dark = new UISettings().GetColorValue(UIColorType.Background).R < 128;
        Tray.IconSource = new GeneratedIconSource
        {
            Text = text.TrimEnd('C', 'F'),
            FontFamily = new FontFamily("Segoe UI Variable"),
            FontSize = 68,
            Foreground = new SolidColorBrush(dark ? Colors.White : Colors.Black),
        };
    }

    async void OnSearch(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs e)
    {
        if (e.ChosenSuggestion != null || string.IsNullOrWhiteSpace(e.QueryText)) return;
        try { sender.ItemsSource = await Weather.Search(e.QueryText); sender.IsSuggestionListOpen = true; }
        catch (Exception ex) { Error.Message = ex.Message; Error.IsOpen = true; Nav.SelectedItem = HomeItem; }
    }

    async void OnCity(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs e)
    {
        var city = (City)e.SelectedItem;
        (settings.City, settings.Latitude, settings.Longitude) = (city.Name, city.Latitude, city.Longitude);
        settings.Save();
        Nav.SelectedItem = HomeItem;
        await Refresh();
    }

    void OnInterval(NumberBox sender, NumberBoxValueChangedEventArgs e) => Apply();
    void OnSetting(object sender, object e) => Apply();

    async void Apply()
    {
        if (loading) return;
        var unitChanged = settings.Fahrenheit != (Unit.SelectedIndex == 1);
        settings.Fahrenheit = Unit.SelectedIndex == 1;
        settings.Theme = ThemeBox.SelectedIndex;
        if (!double.IsNaN(Interval.Value)) settings.Minutes = (int)Interval.Value;
        settings.Save();
        Root.RequestedTheme = (ElementTheme)settings.Theme;
        timer.Interval = TimeSpan.FromMinutes(settings.Minutes);
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (Autostart.IsOn) key.SetValue("bvTrayWeather", $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue("bvTrayWeather", false);
        }
        if (unitChanged) await Refresh();
    }

    sealed class Command(Action action) : ICommand
    {
        public event EventHandler CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) => action();
    }
}
