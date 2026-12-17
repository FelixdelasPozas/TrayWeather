using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Input;
using H.NotifyIcon;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace BvTrayWeather;

public sealed partial class MainWindow : Window
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Settings settings = Settings.Load();
    readonly DispatcherTimer timer = new();
    bool loading = true, quitting;
    readonly FlyoutWindow flyout;
    Report report;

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

        flyout = new FlyoutWindow(() => Open(false));
        var menu = new MenuFlyout();
        void Item(string text, Action action) => menu.Items.Add(new MenuFlyoutItem { Text = text, Command = new Command(action) });
        Item("Abrir", () => Open(false));
        Item("Atualizar", async () => await Refresh());
        Item("Configurações", () => Open(true));
        menu.Items.Add(new MenuFlyoutSeparator());
        Item("Sair", () => { quitting = true; Tray.Dispose(); Close(); Environment.Exit(0); });
        Tray.ContextFlyout = menu;
        Tray.LeftClickCommand = new Command(() => flyout.Toggle(Root.RequestedTheme));
        SetTrayIcon("…");
        Tray.ForceCreate();

        Unit.SelectedIndex = settings.Fahrenheit ? 1 : 0;
        ThemeBox.SelectedIndex = settings.Theme;
        Interval.Value = settings.Minutes;
        WindBox.SelectedIndex = settings.Wind;
        TrayBox.SelectedIndex = settings.TrayShowsIcon ? 1 : 0;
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

    void OnMap(object sender, RoutedEventArgs e) => _ = Windows.System.Launcher.LaunchUriAsync(new Uri(
        string.Format(CultureInfo.InvariantCulture, "https://www.windy.com/{0}/{1}?{0},{1},8", settings.Latitude, settings.Longitude)));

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
            flyout.Update(settings.City, w);
            SetTrayIcon(settings.TrayShowsIcon ? w.Icon.Replace("\uFE0F", "") : w.Temp);
            report = w;
            DrawChart();
            Tray.ToolTipText = $"{settings.City}\n{w.Temp} · {w.Condition}\n{w.Feels}";
        }
        catch (Exception ex) { Error.Message = ex.Message; Error.IsOpen = true; }
    }

    void SetTrayIcon(string text) => Tray.Icon = TrayIcon.Create(text.TrimEnd('C', 'F'));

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

    async void OnLocate(object sender, RoutedEventArgs e)
    {
        try
        {
            var city = await Weather.Locate();
            (settings.City, settings.Latitude, settings.Longitude) = (city.Name, city.Latitude, city.Longitude);
            settings.Save();
            Nav.SelectedItem = HomeItem;
            await Refresh();
        }
        catch (Exception ex) { Error.Message = ex.Message; Error.IsOpen = true; Nav.SelectedItem = HomeItem; }
    }

    void OnChartSize(object sender, SizeChangedEventArgs e) => DrawChart();

    void DrawChart()
    {
        Chart.Children.Clear();
        double width = Chart.ActualWidth, height = Chart.Height;
        if (report == null || report.Temps.Count < 2 || width <= 0) return;
        var accent = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
        double min = report.Temps.Min(), range = Math.Max(1, report.Temps.Max() - min), step = width / report.Temps.Count;
        var line = new Polyline { Stroke = accent, StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round };
        for (var i = 0; i < report.Temps.Count; i++)
        {
            var bar = new Rectangle { Width = step * 0.6, Height = report.Rain[i] / 100 * 60, Fill = accent, Opacity = 0.3 };
            Canvas.SetLeft(bar, i * step + step * 0.2);
            Canvas.SetTop(bar, height - 20 - bar.Height);
            Chart.Children.Add(bar);
            var y = 20 + (1 - (report.Temps[i] - min) / range) * 60;
            line.Points.Add(new Windows.Foundation.Point(i * step + step / 2, y));
            if (i % 3 != 0) continue;
            void Label(string text, double top)
            {
                var block = new TextBlock { Text = text, FontSize = 12 };
                Canvas.SetLeft(block, i * step);
                Canvas.SetTop(block, top);
                Chart.Children.Add(block);
            }
            Label($"{Math.Round(report.Temps[i])}°", y - 20);
            Label(report.Hours[i].Label, height - 16);
        }
        Chart.Children.Add(line);
    }

    void OnInterval(NumberBox sender, NumberBoxValueChangedEventArgs e) => Apply();
    void OnSetting(object sender, object e) => Apply();

    async void Apply()
    {
        if (loading) return;
        var changed = settings.Fahrenheit != (Unit.SelectedIndex == 1) || settings.Wind != WindBox.SelectedIndex
            || settings.TrayShowsIcon != (TrayBox.SelectedIndex == 1);
        settings.Wind = WindBox.SelectedIndex;
        settings.TrayShowsIcon = TrayBox.SelectedIndex == 1;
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
        if (changed) await Refresh();
    }

    sealed class Command(Action action) : ICommand
    {
        public event EventHandler CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) => action();
    }
}
