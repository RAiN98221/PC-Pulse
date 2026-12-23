using System.Text.Json.Serialization;

namespace PCPulse.Kiosk;

/// <summary>A point of the virtual desktop, in physical pixels: the corner of a display.</summary>
public sealed record ScreenPoint(int X, int Y);

/// <summary>
/// Where the dashboard's ordinary window is: its corner and size in physical pixels of the
/// virtual desktop. Remembered between runs, so the window reopens where it was left.
/// </summary>
public sealed record WindowBounds(int X, int Y, int Width, int Height)
{
    /// <summary>The smallest window that is still worth remembering.</summary>
    public const int MinimumWidth = 320;

    /// <summary>The smallest window that is still worth remembering.</summary>
    public const int MinimumHeight = 180;

    // The strip along the window's top that it is moved by, and how much of it has to show.
    private const int GripHeight = 40;
    private const int GripWidthShowing = 120;
    private const int GripHeightShowing = 20;

    /// <summary>Gets the middle of the window.</summary>
    [JsonIgnore]
    public ScreenPoint Centre => new(X + (Width / 2), Y + (Height / 2));

    /// <summary>Gets whether the size is one a window can have.</summary>
    [JsonIgnore]
    public bool IsUsable => Width >= MinimumWidth && Height >= MinimumHeight;

    /// <summary>
    /// Whether a window here could be seen and moved: enough of its top edge lies on one of the
    /// displays. False once the display it was on has been unplugged or rearranged away.
    /// </summary>
    public bool IsReachableOn(IReadOnlyList<DisplayInfo> displays)
    {
        if (!IsUsable)
        {
            return false;
        }

        foreach (var display in displays)
        {
            var width = Math.Min(X + Width, display.X + display.Width) - Math.Max(X, display.X);
            var height = Math.Min(Y + GripHeight, display.Y + display.Height) - Math.Max(Y, display.Y);
            if (width >= GripWidthShowing && height >= GripHeightShowing)
            {
                return true;
            }
        }

        return false;
    }
}
