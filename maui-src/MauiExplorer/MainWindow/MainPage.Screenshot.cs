// CLAUDE: whole file
using AasxPackageLogic;
using AdminShellNS;
using AnyUi;
using AasxIntegrationBase;

namespace MauiTestTree;

/// <summary>
/// Picture of the complete content panel (right side), also of the parts which are scrolled out of view.
/// Used by the menu command "ScreenshotContentToClipboard" and by the render test.
/// </summary>
public partial class MainPage
{
    // the panel is complete, if nothing changed for some polls
    private const int ScreenshotPollMs = 60;
    private const int ScreenshotStablePolls = 4;
    private const int ScreenshotMaxPolls = 160;

    private bool _screenshotActive = false;

    /// <summary>
    /// Copies a picture of the complete content panel to the system clipboard.
    /// </summary>
    /// <returns><c>false</c>, if not available or not successful</returns>
    public async Task<bool> ScreenshotContentToClipboardAsync()
    {
#if WINDOWS
        if (_screenshotActive)
            return false;
        _screenshotActive = true;
        try
        {
            await WaitForContentPanelAsync();
            using var png = await CaptureContentPanelAsync();
            if (png == null)
                return false;

            // the clipboard needs an own stream, which stays open
            var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            await png.CopyToAsync(stream.AsStreamForWrite());
            await stream.FlushAsync();
            stream.Seek(0);

            var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
            data.SetBitmap(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromStream(stream));
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);

            // keep the picture, when the application is closed
            Windows.ApplicationModel.DataTransfer.Clipboard.Flush();
            return true;
        }
        catch (Exception ex)
        {
            Log.Singleton.Error(ex, "copying content panel as bitmap to clipboard");
            return false;
        }
        finally
        {
            _screenshotActive = false;
        }
#else
        // MAUI itself supports only texts in the clipboard
        await Task.Yield();
        return false;
#endif
    }

    private ScrollView ContentPanelScrollView()
        => ((IVisualTreeElement)DispEditEntityPanel).GetVisualTreeDescendants().OfType<ScrollView>().First();

    /// <summary>
    /// Rows of the panel might be created step by step.
    /// </summary>
    private async Task WaitForContentPanelAsync()
    {
        (int, Size) last = (-1, Size.Zero);
        int stable = 0;
        for (int i = 0; i < ScreenshotMaxPolls && stable < ScreenshotStablePolls; i++)
        {
            await Task.Delay(ScreenshotPollMs);
            var state = (((IVisualTreeElement)DispEditEntityPanel).GetVisualTreeDescendants().Count,
                ContentPanelScrollView().ContentSize);
            stable = state == last ? stable + 1 : 0;
            last = state;
        }
    }

    /// <summary>
    /// Picture of the complete content panel in PNG format; <c>null</c> if not possible.
    /// </summary>
    private async Task<MemoryStream?> CaptureContentPanelAsync()
    {
        var sv = ContentPanelScrollView();
        if (sv.Content is not VisualElement content)
            return null;

        // picture shall not be transparent
        var back = Application.Current?.RequestedTheme == AppTheme.Dark ? Colors.Black : Colors.White;
        var formerContent = content.BackgroundColor;
        var formerScroll = sv.BackgroundColor;
        content.BackgroundColor = back;
        sv.BackgroundColor = back;
        try
        {
            await Task.Delay(50);

            // if too high, the picture is missing or scaled down
            var density = DeviceDisplay.Current.MainDisplayInfo.Density;
            var shot = await content.CaptureAsync();
            if (shot != null && Math.Abs(shot.Height - content.Height * density) <= 3)
            {
                var res = new MemoryStream();
                await shot.CopyToAsync(res, ScreenshotFormat.Png);
                res.Position = 0;
                return res;
            }

#if WINDOWS
            return await CaptureContentPanelInPartsAsync(sv, density);
#else
            return null;
#endif
        }
        finally
        {
            content.BackgroundColor = formerContent;
            sv.BackgroundColor = formerScroll;
        }
    }

#if WINDOWS
    /// <summary>
    /// Scrolls through the panel and joins the visible parts to one picture.
    /// </summary>
    private static async Task<MemoryStream?> CaptureContentPanelInPartsAsync(ScrollView sv, double density)
    {
        var formerX = sv.ScrollX;
        var formerY = sv.ScrollY;
        var formerBar = sv.VerticalScrollBarVisibility;
        sv.VerticalScrollBarVisibility = ScrollBarVisibility.Never;
        try
        {
            byte[]? joined = null;
            int width = 0;
            int height = (int)Math.Round(sv.ContentSize.Height * density);
            int done = 0;
            while (done < height)
            {
                // the last part might overlap with the one before
                var y = Math.Min(done / density, Math.Max(0, sv.ContentSize.Height - sv.Height));
                await sv.ScrollToAsync(0, y, false);
                await Task.Delay(150);

                var shot = await sv.CaptureAsync();
                if (shot == null)
                    return null;
                using var png = new MemoryStream();
                await shot.CopyToAsync(png, ScreenshotFormat.Png);
                png.Position = 0;
                var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(png.AsRandomAccessStream());
                var pixels = (await decoder.GetPixelDataAsync(
                    Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                    Windows.Graphics.Imaging.BitmapAlphaMode.Ignore,
                    new Windows.Graphics.Imaging.BitmapTransform(),
                    Windows.Graphics.Imaging.ExifOrientationMode.IgnoreExifOrientation,
                    Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage)).DetachPixelData();

                if (joined == null)
                {
                    width = (int)decoder.PixelWidth;
                    joined = new byte[(long)width * height * 4];
                }

                // take only rows, which are not there yet
                var top = (int)Math.Round(sv.ScrollY * density);
                var end = Math.Min(height, top + (int)decoder.PixelHeight);
                if (decoder.PixelWidth != width || top > done || end <= done)
                    return null;
                Array.Copy(pixels, (long)(done - top) * width * 4,
                    joined, (long)done * width * 4, (long)(end - done) * width * 4);
                done = end;
            }
            if (joined == null)
                return null;

            var res = new MemoryStream();
            var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(
                Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, res.AsRandomAccessStream());
            encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                Windows.Graphics.Imaging.BitmapAlphaMode.Ignore,
                (uint)width, (uint)height, 96 * density, 96 * density, joined);
            await encoder.FlushAsync();
            res.Position = 0;
            return res;
        }
        finally
        {
            sv.VerticalScrollBarVisibility = formerBar;
            await sv.ScrollToAsync(formerX, formerY, false);
        }
    }
#endif
}
