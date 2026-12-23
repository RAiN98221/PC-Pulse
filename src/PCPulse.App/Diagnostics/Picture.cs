using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace PCPulse.Diagnostics;

/// <summary>
/// Saves a picture of part of a window as a PNG file. The app draws it itself, so it also works
/// while the PC is locked or the display is off.
/// </summary>
internal static class Picture
{
    /// <param name="width">The picture's width in pixels, with <paramref name="height"/>; the element's own size if left out.</param>
    public static async Task SaveAsync(UIElement element, string path, int? width = null, int? height = null)
    {
        var picture = new RenderTargetBitmap();
        if (width is { } w && height is { } h)
        {
            // RenderAsync takes sizes in layout units and multiplies them by the display's scale.
            var scale = element.XamlRoot.RasterizationScale;
            await picture.RenderAsync(element, (int)Math.Round(w / scale), (int)Math.Round(h / scale));
        }
        else
        {
            await picture.RenderAsync(element);
        }

        var pixels = (await picture.GetPixelsAsync()).ToArray();
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)picture.PixelWidth, (uint)picture.PixelHeight, 96, 96, pixels);
        await encoder.FlushAsync();

        var bytes = new byte[stream.Size];
        await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, bytes);
    }
}
