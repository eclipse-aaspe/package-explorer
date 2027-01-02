// CLAUDE: whole file
using Microsoft.Maui.Layouts;

namespace MauiTestTree;

/// <summary>
/// Container for a combo box with border. The children fill the whole layout (proportional size). A normal
/// <c>AbsoluteLayout</c> does not report the width of such children. A grid column with automatic width
/// then only gets the minimum width and the arrow of the combo box is cut off.
/// </summary>
public class ComboBoxLayout : AbsoluteLayout
{
    protected override ILayoutManager CreateLayoutManager() => new ContentWidthLayoutManager(this);

    private class ContentWidthLayoutManager(ComboBoxLayout layout) : AbsoluteLayoutManager(layout)
    {
        public override Size Measure(double widthConstraint, double heightConstraint)
        {
            var size = base.Measure(widthConstraint, heightConstraint);

            // the border with the combo box, but not the label
            var width = layout.Children.OfType<Border>()
                .Select(b => b.DesiredSize.Width).DefaultIfEmpty(0).Max();
            return new Size(Math.Max(size.Width, Math.Min(width, widthConstraint)), size.Height);
        }
    }
}
