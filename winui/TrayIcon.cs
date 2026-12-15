using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BvTrayWeather;

public static class TrayIcon
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);

    public static Icon Create(string text)
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        var lightTaskbar = key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        using var bitmap = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var font = new Font(char.IsDigit(text[^1]) || text[^1] == '°' ? "Segoe UI" : "Segoe UI Emoji", char.IsDigit(text[^1]) || text[^1] == '°' ? (text.Length > 3 ? 30 : 42) : 52, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(lightTaskbar ? Color.Black : Color.White);
            using var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            g.DrawString(text, font, brush, new RectangleF(0, 0, 64, 64), format);
        }
        var handle = bitmap.GetHicon();
        var icon = (Icon)Icon.FromHandle(handle).Clone();
        DestroyIcon(handle);
        return icon;
    }
}
