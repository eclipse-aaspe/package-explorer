// CLAUDE: whole file
using AnyUi;

namespace MauiTestTree;

/// <summary>
/// One row of the element panel. This is either a child of the page or a child of an outer region.
/// A region is not created as a single control, as this would take too long. Instead, each of its rows
/// shows the background of the region.
/// </summary>
/// <param name="FollowsRegion">First row of a region, which directly follows another region</param>
public record PanelRow(
    AnyUiUIElement Element, AnyUiStackPanel? Region, bool IsFirst, bool IsLast, bool FollowsRegion = false)
{
    // space for the scroll bar
    private const double RightSpace = 16;

    // Rows do not start at full pixels. Without overlap, thin light lines are visible between them.
    private const double Overlap = 2;

    private double TopOverlap => !IsFirst || FollowsRegion ? Overlap : 0;

    public static readonly Thickness DefaultPadding = new(0, 0, RightSpace, 0);

    /// <summary>
    /// The background shall not reach into the space for the scroll bar.
    /// </summary>
    public Thickness Margin => Region == null ? new Thickness() : new Thickness(
        Region.Margin?.Left ?? 0,
        (IsFirst ? Region.Margin?.Top ?? 0 : 0) - TopOverlap,
        RightSpace + (Region.Margin?.Right ?? 0),
        IsLast ? Region.Margin?.Bottom ?? 0 : 0);

    public Thickness Padding => Region == null ? DefaultPadding : new Thickness(
        Region.Padding?.Left ?? 0, TopOverlap, Region.Padding?.Right ?? 0, 0);

    public Color? BackgroundColor => Region?.Background == null
        ? null : AnyUiDisplayContextMaui.GetMauiColor(Region.Background.Color);

    /// <summary>
    /// The rows of a page. Regions are not nested.
    /// </summary>
    public static List<PanelRow> AllOf(AnyUiStackPanel root)
    {
        var rows = new List<PanelRow>();
        foreach (var el in root.Children)
        {
            if (el is AnyUiStackPanel { ChildrenAreRows: true } region)
            {
                var last = region.Children.Count - 1;
                var follows = rows.LastOrDefault()?.Region != null;
                rows.AddRange(region.Children.Select((child, i) => new PanelRow(
                    child, region, i == 0, i == last, FollowsRegion: i == 0 && follows)));
            }
            else
                rows.Add(new PanelRow(el, null, false, false));
        }
        return rows;
    }

    /// <summary>
    /// Sets the look of the row. To be repeated, if rows before or after have changed.
    /// </summary>
    public void ApplyTo(MeasuredRowView view)
    {
        view.Margin = Margin;
        view.Padding = Padding;
        view.BackgroundColor = BackgroundColor;
    }
}
