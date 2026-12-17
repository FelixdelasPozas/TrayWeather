using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace BvTrayWeather;

public sealed partial class FlyoutWindow : Window
{
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    DateTime hiddenAt;

    public FlyoutWindow(Action openApp)
    {
        InitializeComponent();
        SystemBackdrop = new DesktopAcrylicBackdrop();
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.SetBorderAndTitleBar(true, false);
        presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.IsShownInSwitchers = false;
        More.Click += (_, _) => { Dismiss(); openApp(); };
        Activated += (_, e) => { if (e.WindowActivationState == WindowActivationState.Deactivated) Dismiss(); };
    }

    public void Toggle(ElementTheme theme)
    {
        // Clicking the tray icon deactivates the flyout first; do not reopen it right away.
        if (AppWindow.IsVisible || DateTime.Now - hiddenAt < TimeSpan.FromMilliseconds(300)) { Dismiss(); return; }
        Root.RequestedTheme = theme;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var scale = GetDpiForWindow(hwnd) / 96.0;
        int w = (int)(360 * scale), h = (int)(360 * scale), gap = (int)(12 * scale);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(area.X + area.Width - w - gap, area.Y + area.Height - h - gap, w, h));
        AppWindow.Show();
        Activate();
        SetForegroundWindow(hwnd);
    }

    void Dismiss()
    {
        if (!AppWindow.IsVisible) return;
        hiddenAt = DateTime.Now;
        AppWindow.Hide();
    }

    public void Update(string city, Report r)
    {
        Place.Text = city; Emoji.Text = r.Icon; Temp.Text = r.Temp; Condition.Text = r.Condition; Feels.Text = r.Feels;
        // humidity, wind and UV
        Info.Text = string.Join("   ·   ", new[] { 0, 1, 4 }.Select(i => $"{r.Details[i].Label}: {r.Details[i].Value}"));
        Hours.ItemsSource = r.Hours.Take(6).ToList();
    }
}
