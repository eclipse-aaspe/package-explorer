// CLAUDE: whole file
using Microsoft.Maui.Layouts;

namespace MauiTestTree;

/// <summary>
/// Row of the element panel, which counts how often its content is really measured by the platform.
/// </summary>
public class MeasuredRowView : ContentView, ICrossPlatformLayout
{
    public int MeasureCalls { get; private set; } = 0;

    Size ICrossPlatformLayout.CrossPlatformMeasure(double widthConstraint, double heightConstraint)
    {
        MeasureCalls++;
        return ((IContentView)this).MeasureContent(Padding, widthConstraint, heightConstraint);
    }

    Size ICrossPlatformLayout.CrossPlatformArrange(Rect bounds)
    {
        ((IContentView)this).ArrangeContent(bounds);
        return bounds.Size;
    }
}
