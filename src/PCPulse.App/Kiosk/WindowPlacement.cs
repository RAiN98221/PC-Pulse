using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace PCPulse.Kiosk;

/// <summary>Puts PC Pulse's ordinary windows on the main display. Sizes are given as XAML measures them.</summary>
internal static class WindowPlacement
{
    /// <summary>Sizes a window and centres it on the main display, no larger than the room there.</summary>
    public static void Centre(Window window, int width, int height) => Place(window, width, height, static (area, size) =>
        new PointInt32(area.X + ((area.Width - size.Width) / 2), area.Y + ((area.Height - size.Height) / 2)));

    /// <summary>Sizes a window and puts it in the top right corner of the main display.</summary>
    public static void TopRight(Window window, int width, int height, int margin) => Place(window, width, height, (area, size) =>
    {
        var gap = (int)(margin * ScaleOf(window));
        return new PointInt32(area.X + Math.Max(0, area.Width - size.Width - gap), area.Y + gap);
    });

    /// <summary>How many physical pixels one XAML unit is on the display the window is on.</summary>
    public static double ScaleOf(Window window) => GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(window)) / 96.0;

    private static void Place(Window window, int width, int height, Func<RectInt32, SizeInt32, PointInt32> position)
    {
        // The scale is the display's, so the window goes there before it is sized.
        var area = DisplayArea.Primary.WorkArea;
        var app = window.AppWindow;
        app.Move(new PointInt32(area.X, area.Y));
        var scale = ScaleOf(window);
        app.Resize(new SizeInt32(Math.Min(area.Width, (int)(width * scale)), Math.Min(area.Height, (int)(height * scale))));
        app.Move(position(area, app.Size));
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
