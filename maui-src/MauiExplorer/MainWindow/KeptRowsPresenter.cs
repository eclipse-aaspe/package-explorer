// CLAUDE: whole file
using System.Diagnostics;
using System.Runtime.CompilerServices;
using AasxIntegrationBase;
using AasxPackageExplorer;
using AasxPackageLogic;
using AdminShellNS;
using AnyUi;

namespace MauiTestTree;

/// <summary>
/// Shows the rows of the element panel. For the same content, only changed controls are
/// created again. For another content, the rows in view are shown first, the others follow.
/// Some of the last contents are kept as hidden pages. The scroll position is carried over.
/// All methods are to be called on the UI thread.
/// </summary>
public class KeptRowsPresenter
{
    /// <summary>
    /// Identifies the displayed content. <c>Kind</c> distinguishes different views on the same
    /// object, <c>Options</c> holds the display options.
    /// </summary>
    public record PageKey(object Content, string Kind, string Options)
    {
        public bool IsSame(PageKey? other)
            => other != null && ReferenceEquals(Content, other.Content)
            && Kind == other.Kind && Options == other.Options;
    }

    private class Row
    {
        public required AnyUiUIElement Element;
        public required MeasuredRowView View;
        public bool Filled = false;
    }

    /// <summary>
    /// The controls of one content.
    /// </summary>
    private class Page
    {
        public required PageKey? Key;
        public required AnyUiMauiReconciler Reconciler;
        public readonly VerticalStackLayout Layout = new();
        public List<Row> Rows = new();
        public AnyUiUIElement? Root = null;
        public bool CanReuse = true;

        // rows, which are not created yet, have the right height
        public bool HeightsKnown = false;
    }

    /// <summary>
    /// Row heights of a content, also if its controls are not kept.
    /// </summary>
    private class PageHeights
    {
        public required string Options;
        public required double Width;
        public required List<double> Heights;
    }

    // rows, which were not displayed, yet
    private const double EstimatedRowHeight = 40;

    // work between two frames. A single large row can take longer.
    private const int FillStepMs = 20;

    // if the platform does not give the positions immediately
    private const int FirstRowsWithoutLayout = 6;

    private readonly ScrollView _scroll;
    private readonly VerticalStackLayout _layout;

    private readonly ConditionalWeakTable<object, Dictionary<string, PageHeights>> _heights = new();

    private Page? _page = null;

    // hidden pages, the last displayed one first
    private readonly List<Page> _keptPages = new();
    private readonly int _maxKeptPages;

    // The position chosen by the user. A short page may not reach it, but does not change it.
    private double _wantedPosition = 0;
    private double _reachedPosition = 0;

    // rows or pages are being exchanged, scroll events are not caused by the user
    private bool _adjusting = false;

    /// <summary>
    /// Number of hidden pages.
    /// </summary>
    public int KeptPages => _keptPages.Count;

    /// <summary>
    /// The layout, which holds the rows of the displayed page.
    /// </summary>
    public Layout CurrentLayout => _page?.Layout ?? _layout;

    // a new number stops the filling of the previous content
    private int _generation = 0;

    public KeptRowsPresenter(ScrollView scroll, VerticalStackLayout layout, int maxKeptPages)
    {
        _maxKeptPages = Math.Max(0, maxKeptPages);
        _scroll = scroll;
        _layout = layout;
        _scroll.Scrolled += (s, e) => NotePosition();
    }

    /// <summary>
    /// Shows the children of <c>root</c> and of its outer regions as rows.
    /// </summary>
    /// <param name="key">If <c>null</c>, the controls are not kept</param>
    public void Show(
        AnyUiStackPanel root, PageKey? key, Func<AnyUiUIElement, VisualElement?> create, RenderTiming? timing)
    {
        _generation++;
        NotePosition();
        _adjusting = true;
        try
        {
            ShowPage(root, key, create, timing);
        }
        finally
        {
            _adjusting = false;
        }

        // an edit may have made the page shorter
        NotePosition();
    }

    private void ShowPage(
        AnyUiStackPanel root, PageKey? key, Func<AnyUiUIElement, VisualElement?> create, RenderTiming? timing)
    {
        timing?.Mark(RenderTiming.Phase.Create);
        var last = _page;
        var page = last?.CanReuse == true && key?.IsSame(last.Key) == true
            ? last
            : _keptPages.FirstOrDefault(p => key?.IsSame(p.Key) == true);
        var isUpdate = page != null;

        if (page != null)
            try
            {
                Update(page, root);
            }
            catch (Exception ex)
            {
                Log.Singleton.Error(ex, "updating the element panel, will be displayed anew");

                // some may already refer to old controls
                ClearDisplayData(root);
                page.CanReuse = false;
                if (page != last)
                    RemoveKept(page);
                page = null;
                isUpdate = false;
            }

        page ??= NewPage(root, key, create);
        page.Root = root;

        if (page != last)
        {
            if (last != null)
                Leave(last, key);
            _keptPages.Remove(page);
            _page = page;
            if (!_layout.Children.Contains(page.Layout))
                _layout.Children.Add(page.Layout);
            page.Layout.IsVisible = true;
            UpdateLayout();

            FillForPosition(page);
            ScrollTo(_wantedPosition);
            _reachedPosition = ScrollPosition;
            timing?.SetWantedScroll(
                Math.Min(_wantedPosition, Math.Max(0, page.Layout.Height - _scroll.Height)));
        }
        else
            UpdateLayout();

        if (isUpdate)
            timing?.SetCounts(page.Reconciler.Kept, page.Reconciler.Created, page.Reconciler.Differences,
                frameExpected: page != last || page.Reconciler.Created.Count > 0);
        timing?.SetMode(!isUpdate ? "new" : page == last ? "same" : "returned", _keptPages.Count);
        timing?.Mark(RenderTiming.Phase.Attach);
    }

    /// <summary>
    /// Forgets all pages, e.g. because another package was loaded.
    /// </summary>
    public void ClearKeptPages()
    {
        foreach (var page in _keptPages.ToList())
            RemoveKept(page);

        // the displayed one is removed with the next display
        if (_page != null)
            _page.CanReuse = false;
    }

    private void RemoveKept(Page page)
    {
        _keptPages.Remove(page);
        _layout.Children.Remove(page.Layout);
    }

    /// <summary>
    /// Hides the page or removes it, if it is not to be kept.
    /// </summary>
    private void Leave(Page page, PageKey? nextKey)
    {
        SaveHeights(page);

        // other display options for the same content make the old page useless
        bool IsOutdated(Page p) => nextKey != null && ReferenceEquals(p.Key?.Content, nextKey.Content)
            && p.Key?.Kind == nextKey.Kind && !nextKey.IsSame(p.Key);
        foreach (var kept in _keptPages.Where(IsOutdated).ToList())
            RemoveKept(kept);

        if (page.Key == null || !page.CanReuse || _maxKeptPages < 1 || IsOutdated(page))
        {
            _layout.Children.Remove(page.Layout);
            return;
        }

        page.Layout.IsVisible = false;
        _keptPages.Insert(0, page);

        // the page to be displayed next is possibly still in the list
        while (_keptPages.Count(p => nextKey?.IsSame(p.Key) != true) > _maxKeptPages)
            RemoveKept(_keptPages.Last(p => nextKey?.IsSame(p.Key) != true));
    }

    /// <summary>
    /// To be called after <c>Show</c>. Creates the remaining rows step by step.
    /// </summary>
    public async Task FillRemainingAsync(RenderTiming? timing)
    {
        var generation = _generation;
        if (_page is not Page page)
            return;
        try
        {
            while (page.Rows.Any(r => !r.Filled))
            {
                // let input and rendering go first
                await Task.Delay(1);
                if (generation != _generation)
                    return;

                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < FillStepMs && NextRemaining(page) is Row row)
                    FillKeepingPosition(page, row);
            }
            timing?.MarkComplete();
        }
        catch (Exception ex)
        {
            Log.Singleton.Error(ex, "filling the element panel");
            page.CanReuse = false;
        }
    }

    /// <summary>
    /// Updates the touched elements. Returns <c>false</c>, if <c>root</c> is not displayed here.
    /// </summary>
    public bool TryUpdateStatus(
        AnyUiUIElement root, AnyUiRenderMode mode, Action<AnyUiUIElement> updateStatus)
    {
        if (mode != AnyUiRenderMode.StatusToUi || _page == null || root != _page.Root
            || root is not AnyUiStackPanel stack)
        {
            // the controls may be exchanged by the caller
            if (_page != null)
                _page.CanReuse = false;
            return false;
        }

        foreach (var row in PanelRow.AllOf(stack))
        {
            CollectTouched(_page.Reconciler, row.Element);
            updateStatus(row.Element);
        }
        return true;
    }

    private static void ClearDisplayData(AnyUiUIElement? el)
    {
        if (el == null)
            return;
        el.DisplayData = null;
        if (el is AnyUi.IEnumerateChildren parent)
            foreach (var child in parent.GetChildren())
                ClearDisplayData(child);
    }

    private static void CollectTouched(AnyUiMauiReconciler reconciler, AnyUiUIElement? el)
    {
        if (el == null)
            return;
        if (el.Touched && el.DisplayData != null)
            reconciler.Outdated.Add(el.DisplayData);
        if (el is AnyUi.IEnumerateChildren parent)
            foreach (var child in parent.GetChildren())
                CollectTouched(reconciler, child);
    }

    //
    // Same content
    //

    private static void Update(Page page, AnyUiStackPanel root)
    {
        var rec = page.Reconciler;
        var old = page.Rows;
        rec.ResetCounters();

        var update = PanelRow.AllOf(root);
        var match = AnyUiMauiReconciler.Match(old.Count, update.Count,
            (o, n) => old[o].Filled
                ? rec.CanKeep(old[o].Element, update[n].Element)
                : old[o].Element.GetType() == update[n].Element.GetType());

        for (int o = old.Count - 1; o >= 0; o--)
            if (!match.Contains(o))
                page.Layout.Children.RemoveAt(o);

        var rows = new List<Row>();
        for (int n = 0; n < update.Count; n++)
        {
            if (match[n] < 0)
            {
                var added = NewRow(update[n], null);
                FillRow(page, added);
                page.Layout.Children.Insert(n, added.View);
                rows.Add(added);
                continue;
            }

            var row = old[match[n]];
            if (row.Filled)
                rec.Keep(row.Element, update[n].Element);
            else
                row.Element = update[n].Element;
            update[n].ApplyTo(row.View);
            rows.Add(row);
        }
        page.Rows = rows;
    }

    //
    // Other content
    //

    /// <summary>
    /// All rows are placeholders at first.
    /// </summary>
    private Page NewPage(AnyUiStackPanel root, PageKey? key, Func<AnyUiUIElement, VisualElement?> create)
    {
        var panelRows = PanelRow.AllOf(root);
        var known = FindHeights(key);
        if (known != null
            && (known.Heights.Count != panelRows.Count || known.Options != key!.Options
                || Math.Abs(known.Width - _scroll.Width) > 0.5))
            known = null;

        var page = new Page()
        {
            Key = key,
            Reconciler = new AnyUiMauiReconciler(create),
            CanReuse = key != null,
            HeightsKnown = known != null
        };
        page.Rows = panelRows
            .Select((row, i) => NewRow(row, known?.Heights[i] ?? EstimatedRowHeight)).ToList();
        foreach (var row in page.Rows)
            page.Layout.Children.Add(row.View);
        return page;
    }

    /// <summary>
    /// Creates the rows, which will be in view at the wanted position.
    /// </summary>
    private void FillForPosition(Page page)
    {
#if WINDOWS
        // without known heights, all rows above are needed for the right position
        var viewHeight = _scroll.Height > 0 ? _scroll.Height : 1000;
        while (true)
        {
            // a short page shows its end
            var position = page.HeightsKnown
                ? Math.Min(_wantedPosition, Math.Max(0, page.Layout.Height - viewHeight))
                : _wantedPosition;
            var top = page.HeightsKnown ? position : 0;
            var bottom = position + viewHeight;
            if (page.Rows.FirstOrDefault(r => !r.Filled
                && r.View.Y < bottom && r.View.Y + r.View.Height > top) is not Row next)
                break;
            FillRow(page, next);
            UpdateLayout();
        }
#else
        foreach (var row in page.Rows.Take(FirstRowsWithoutLayout).Where(r => !r.Filled))
            FillRow(page, row);
#endif
    }

    /// <summary>
    /// First the rows in and below the view, then upwards.
    /// </summary>
    private Row? NextRemaining(Page page)
    {
        var top = ScrollPosition;
        return page.Rows.FirstOrDefault(r => !r.Filled && r.View.Y + r.View.Height > top)
            ?? page.Rows.LastOrDefault(r => !r.Filled);
    }

    private void FillKeepingPosition(Page page, Row row)
    {
        NotePosition();
        _adjusting = true;
        try
        {
            FillAndCorrect(page, row);
        }
        finally
        {
            _adjusting = false;
        }
    }

    private void FillAndCorrect(Page page, Row row)
    {
        var position = ScrollPosition;
        var before = row.View.Height;
        var isAbove = row.View.Y + before <= position;
        FillRow(page, row);
        UpdateLayout();

        var delta = row.View.Height - before;
        if (isAbove && Math.Abs(delta) > 0.5)
        {
            // only a correction, not a scroll of the user
            ScrollTo(position + delta);
            _reachedPosition = ScrollPosition;
        }
    }

    private static Row NewRow(PanelRow row, double? height)
    {
        var view = new MeasuredRowView();
        row.ApplyTo(view);
        if (height.HasValue)
            view.HeightRequest = height.Value;
        return new Row() { Element = row.Element, View = view };
    }

    private static void FillRow(Page page, Row row)
    {
        row.View.Content = page.Reconciler.Create(row.Element) as View;
        row.View.HeightRequest = -1;
        row.Filled = true;
    }

    //
    // Heights and scroll position
    //

    private void SaveHeights(Page page)
    {
        if (page.Key != null && page.Rows.Count > 0 && page.Rows.All(r => r.Filled))
            _heights.GetOrCreateValue(page.Key.Content)[page.Key.Kind] = new PageHeights()
            {
                Options = page.Key.Options,
                Width = _scroll.Width,
                Heights = page.Rows.Select(r => r.View.Height).ToList()
            };
    }

    private PageHeights? FindHeights(PageKey? key)
        => key != null && _heights.TryGetValue(key.Content, out var kinds)
            && kinds.TryGetValue(key.Kind, out var heights) ? heights : null;

    /// <summary>
    /// Takes over the position, if scrolled by the user. If the page only is at its end, because it
    /// is too short for the wanted position (e.g. after resizing the window), this is kept.
    /// </summary>
    private void NotePosition()
    {
        var position = ScrollPosition;
        if (_adjusting || Math.Abs(position - _reachedPosition) <= 0.5)
            return;

        _reachedPosition = position;
        var isAtEnd = position >= EndPosition - 0.5;
        if (!isAtEnd || _wantedPosition < position)
            _wantedPosition = position;
    }

#if WINDOWS
    private Microsoft.UI.Xaml.Controls.ScrollViewer? Native
        => _scroll.Handler?.PlatformView as Microsoft.UI.Xaml.Controls.ScrollViewer;

    private double ScrollPosition => Native?.VerticalOffset ?? _scroll.ScrollY;

    private double EndPosition => Native?.ScrollableHeight ?? 0;

    private void UpdateLayout() => Native?.UpdateLayout();

    private void ScrollTo(double position)
    {
        if (Native is not Microsoft.UI.Xaml.Controls.ScrollViewer native)
            return;
        native.ChangeView(null, Math.Clamp(position, 0, native.ScrollableHeight), null, disableAnimation: true);
        UpdateLayout();
    }
#else
    private double ScrollPosition => _scroll.ScrollY;

    private double EndPosition => Math.Max(0, _scroll.ContentSize.Height - _scroll.Height);

    private void UpdateLayout() { }

    private void ScrollTo(double position)
        => _scroll.Dispatcher.Dispatch(async () => await _scroll.ScrollToAsync(0, position, false));
#endif
}
