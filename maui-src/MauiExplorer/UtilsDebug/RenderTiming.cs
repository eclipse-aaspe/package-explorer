// CLAUDE: whole file
using System.Diagnostics;
using System.Globalization;
using AasxPackageExplorer;
using AasxPackageLogic;

namespace MauiTestTree;

/// <summary>
/// Measures one display pass of the element panel: building the AnyUI tree, creating
/// the MAUI controls and the layout until visible. One instance per pass.
/// All methods are to be called on the UI thread.
/// </summary>
public class RenderTiming
{
    /// <summary>
    /// Single switch to turn the measurement off.
    /// </summary>
    public static bool Enabled = true;

    /// <summary>
    /// End points of the consecutive phases.
    /// </summary>
    public enum Phase { Prep, Build, Create, Attach }

    // after the first frame, watch for late size changes (fonts, images)
    private const int SettleMs = 500;

    // give up, if no frame was seen
    private const int TimeoutMs = 10000;

    // an older click does not belong to the selection
    private const int MaxClickMs = 5000;

    private const string CsvFileName = "render-timing-6.csv";

    private const string CsvHeader =
        "time;pass;config;debugger;status;element;caption;edit;rows;mauiElements;"
        + "rowsInView;elementsInView;maxRow;maxRowElements;"
        + "click;wait;prep;build;create;visible;attach;layout;settled;total;totalFromClick;"
        + "mode;kept;created;complete;measureMax;scrollError;differences;keptPages;memoryMB";

    private static long? _pointerTs = null;
    private static long? _clickTs = null;
    private static long? _selectionTs = null;
    private static int _passCounter = 0;
    private static bool _pathLogged = false;

    private readonly int _pass;
    private readonly DateTime _time = DateTime.Now;
    private readonly long? _clickedTs;
    private readonly long? _selectedTs;
    private readonly long _beginTs;
    private readonly long?[] _marks = new long?[Enum.GetValues<Phase>().Length];

    private string _element = "";
    private string _caption = "";
    private bool _editMode = false;
    private int _rows = 0;

    private View? _layout = null;
    private bool _keepMode = false;
    private int _kept = 0;
    private List<VisualElement>? _created = null;
    private double? _wantedScroll = null;
    private string _differences = "";
    private bool _frameExpected = true;
    private string _mode = "old";
    private int _keptPages = 0;
    private string _scrollError = "";
    private long? _completeTs = null;
    private bool _finished = false;
    private bool _approximate = false;
    private bool _superseded = false;
    private bool _sizeChanged = false;
    private long? _frameTs = null;
    private long? _settledTs = null;

#if WINDOWS
    private Microsoft.UI.Xaml.FrameworkElement? _native = null;
    private bool _layoutUpdated = false;
#endif

    private RenderTiming(long beginTs)
    {
        _beginTs = beginTs;
        _pass = ++_passCounter;
        _clickedTs = _clickTs;
        _selectedTs = _selectionTs;
        _clickTs = null;
        _selectionTs = null;
    }

    /// <summary>
    /// A tree item was selected. The next pass will take this as its start.
    /// If a click on the tree caused it, the time of the click is taken as well.
    /// </summary>
    public static void MarkSelection()
    {
        if (!Enabled)
            return;
        _selectionTs = Stopwatch.GetTimestamp();

        var pointer = _pointerTs;
        _pointerTs = null;
        if (pointer != null
            && Stopwatch.GetElapsedTime(pointer.Value, _selectionTs.Value).TotalMilliseconds < MaxClickMs)
            _clickTs = pointer;
    }

    /// <summary>
    /// Remembers the time of each click (pointer released) on the given view.
    /// To be called once, when the view is already loaded. Windows only.
    /// </summary>
    public static void WatchClicks(View view)
    {
#if WINDOWS
        if (Enabled && view.Handler?.PlatformView is Microsoft.UI.Xaml.UIElement native)
            native.AddHandler(
                Microsoft.UI.Xaml.UIElement.PointerReleasedEvent,
                new Microsoft.UI.Xaml.Input.PointerEventHandler(
                    (s, e) => _pointerTs = Stopwatch.GetTimestamp()),
                handledEventsToo: true);
#endif
    }

    /// <summary>
    /// Starts a pass. Returns <c>null</c>, if disabled.
    /// </summary>
    public static RenderTiming? Begin()
    {
        return Enabled ? new RenderTiming(Stopwatch.GetTimestamp()) : null;
    }

    /// <summary>
    /// The given phase ends now.
    /// </summary>
    public void Mark(Phase phase)
    {
        _marks[(int)phase] = Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// To be called directly after attaching the controls to <c>layout</c>. Waits for the
    /// first rendered frame and reports the pass.
    /// </summary>
    /// <param name="layoutDone">Controls are kept, the layout is already updated and the pass
    /// is reported after <c>MarkComplete</c></param>
    public void WatchUntilVisible(
        View layout, ListOfVisualElementBasic? entities, bool editMode, int rows, bool layoutDone = false)
    {
        _layout = layout;
        _editMode = editMode;
        _rows = rows;
        if (entities?.ExactlyOne == true)
        {
            var entity = entities.First();
            _element = entity.GetType().Name;
            _caption = (entity as VisualElementGeneric)?.Caption ?? "";
        }
        else
            _element = $"{entities?.Count ?? 0} elements";

        _keepMode = layoutDone;

        layout.SizeChanged += Layout_SizeChanged;

#if WINDOWS
        _native = layout.Handler?.PlatformView as Microsoft.UI.Xaml.FrameworkElement;
        if (_native != null)
        {
            _native.LayoutUpdated += Native_LayoutUpdated;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendered += CompositionTarget_Rendered;
            if (layoutDone)
            {
                // without any change there would be no frame to wait for
                _layoutUpdated = true;
                Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += CompositionTarget_Rendering;
            }
        }
        else
            _approximate = true;
#else
        _approximate = true;
#endif

        layout.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(TimeoutMs), () =>
        {
            if (_frameTs == null)
                Finish();
        });
    }

    /// <summary>
    /// For kept controls: number of kept AnyUI elements and the newly created controls.
    /// </summary>
    public void SetCounts(int kept, IEnumerable<VisualElement> created, IEnumerable<string> differences,
        bool frameExpected)
    {
        _frameExpected = frameExpected;
        _differences = string.Join(" ", differences.Distinct());
        _kept = kept;
        _created = created.ToList();
    }

    /// <summary>
    /// For kept controls: how the content was displayed and the number of hidden pages.
    /// </summary>
    public void SetMode(string mode, int keptPages)
    {
        _mode = mode;
        _keptPages = keptPages;
    }

    /// <summary>
    /// The scroll position, which shall be reached.
    /// </summary>
    public void SetWantedScroll(double position)
    {
        _wantedScroll = position;
    }

    /// <summary>
    /// All rows are created.
    /// </summary>
    public void MarkComplete()
    {
        _completeTs = Stopwatch.GetTimestamp();
    }

    private void Layout_SizeChanged(object? sender, EventArgs e)
    {
        _sizeChanged = true;

        // without a frame event, take the next turn of the dispatcher
        if (_approximate)
            _layout?.Dispatcher.Dispatch(FrameSeen);
    }

#if WINDOWS
    private void Native_LayoutUpdated(object? sender, object e)
    {
        _layoutUpdated = true;
    }

    private void CompositionTarget_Rendering(object? sender, object e)
    {
        // without any new control, no frame is rendered. Then the next turn is the end.
        if (!_frameExpected)
            FrameSeen();
    }

    private void CompositionTarget_Rendered(object? sender, Microsoft.UI.Xaml.Media.RenderedEventArgs e)
    {
        // a frame before the layout pass does not show the new controls
        if (_layoutUpdated)
            FrameSeen();
    }
#endif

    private void FrameSeen()
    {
        if (_finished)
            return;

        var now = Stopwatch.GetTimestamp();
        if (_frameTs == null)
        {
            _frameTs = now;
            _settledTs = now;
            _superseded = _pass != _passCounter;
            _scrollError = GetScrollError();
#if WINDOWS
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= CompositionTarget_Rendering;
#endif
            _layout?.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(SettleMs), Finish);
        }
        else if (_sizeChanged)
            _settledTs = now;
        _sizeChanged = false;
    }

    private void Finish()
    {
        if (_finished || _layout == null)
            return;

        // remaining rows are still being created?
        if (_keepMode && _completeTs == null && _pass == _passCounter
            && Stopwatch.GetElapsedTime(_beginTs).TotalMilliseconds < TimeoutMs)
        {
            _layout.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(SettleMs), Finish);
            return;
        }
        _finished = true;

        _layout.SizeChanged -= Layout_SizeChanged;
#if WINDOWS
        if (_native != null)
        {
            _native.LayoutUpdated -= Native_LayoutUpdated;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendered -= CompositionTarget_Rendered;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= CompositionTarget_Rendering;
        }
#endif

        try
        {
            Report();
        }
        catch (Exception ex)
        {
            // e.g. file is opened by Excel
            Log.Singleton.Error(ex, "writing render timing");
        }
    }

    private long? MarkOf(Phase phase) => _marks[(int)phase];

    /// <summary>
    /// Whole milliseconds, to be independent of decimal separators. Empty, if not available.
    /// </summary>
    private static string Ms(long? from, long? to)
    {
        if (from == null || to == null)
            return "";
        return Math.Round(Stopwatch.GetElapsedTime(from.Value, to.Value).TotalMilliseconds)
            .ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The rows with their (one based) number.
    /// </summary>
    private IEnumerable<(int row, VisualElement view)> Rows()
    {
        if (_layout is Layout layout)
            for (int i = 0; i < layout.Children.Count; i++)
                if (layout.Children[i] is VisualElement view)
                    yield return (i + 1, view);
    }

    private ScrollView? FindScroll()
    {
        var element = _layout?.Parent;
        while (element != null && element is not ScrollView)
            element = element.Parent;
        return element as ScrollView;
    }

    private static long GetMemoryMB()
    {
        using var process = Process.GetCurrentProcess();
        return process.PrivateMemorySize64 / (1024 * 1024);
    }

    private string GetScrollError()
    {
        if (_wantedScroll == null || FindScroll() is not ScrollView scroll)
            return "";
        var position = scroll.ScrollY;
#if WINDOWS
        if (scroll.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.ScrollViewer viewer)
            position = viewer.VerticalOffset;
#endif
        return Math.Round(position - _wantedScroll.Value).ToString(CultureInfo.InvariantCulture);
    }

    private static int CountElements(IVisualTreeElement element)
        => element.GetVisualTreeDescendants().Count;

    /// <summary>
    /// Finds the row with the most elements and what is in the visible part of the scroll view.
    /// </summary>
    private (int rowsInView, int elementsInView, int maxRow, int maxRowElements) AnalyzeRows()
    {
        var rowsInView = 0;
        var elementsInView = 0;
        var maxRow = 0;
        var maxRowElements = 0;

        var scroll = FindScroll();
        var top = scroll?.ScrollY ?? 0;
        var bottom = top + (scroll?.Height ?? 0);

        foreach (var (number, row) in Rows())
        {
            var count = CountElements(row);
            if (count > maxRowElements)
            {
                maxRow = number;
                maxRowElements = count;
            }
            if (row.Y < bottom && row.Y + row.Height > top)
            {
                rowsInView++;
                elementsInView += count;
            }
        }

        return (rowsInView, elementsInView, maxRow, maxRowElements);
    }

    private void Report()
    {
#if DEBUG
        var config = "Debug";
#else
        var config = "Release";
#endif
        var status = _frameTs == null ? "incomplete"
            : _superseded ? "superseded"
            : _approximate ? "approximate"
            : "ok";

        // count only now, outside of the measured time
        var mauiElements = Rows().Sum(r => CountElements(r.view));
        var rowInfo = AnalyzeRows();
        var caption = _caption.Replace(';', ',').Replace('\r', ' ').Replace('\n', ' ').Replace('"', '\'');

        var click = Ms(_clickedTs, _selectedTs);
        var wait = Ms(_selectedTs, _beginTs);
        var prep = Ms(_beginTs, MarkOf(Phase.Prep));
        var build = Ms(MarkOf(Phase.Prep), MarkOf(Phase.Build));
        var create = Ms(MarkOf(Phase.Build), MarkOf(Phase.Create));
        var visible = Ms(MarkOf(Phase.Create), _frameTs);
        var attach = Ms(MarkOf(Phase.Create), MarkOf(Phase.Attach));
        var layout = Ms(MarkOf(Phase.Attach), _frameTs);
        var settled = Ms(_frameTs, _settledTs);
        var total = Ms(_selectedTs ?? _beginTs, _frameTs);
        var totalFromClick = Ms(_clickedTs, _frameTs);

        Log.Singleton.Info("{0}",
            $"Render timing #{_pass} {config} ({status}) {_element} '{caption}': "
            + $"build {build}, create {create}, visible {visible} (attach {attach}, layout {layout}), "
            + $"total {total}, from click {totalFromClick} ms; {mauiElements} MAUI elements, "
            + $"{rowInfo.elementsInView} in visible rows, {rowInfo.maxRowElements} in largest row");

        var path = System.IO.Path.Combine(FileSystem.AppDataDirectory, CsvFileName);
        if (!_pathLogged)
        {
            _pathLogged = true;
            Log.Singleton.Info("Render timing is appended to: {0}", path);
        }

        var line = string.Join(";",
            _time.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
            _pass, config, Debugger.IsAttached ? "yes" : "no", status,
            _element, caption, _editMode ? "yes" : "no", _rows, mauiElements,
            rowInfo.rowsInView, rowInfo.elementsInView, rowInfo.maxRow, rowInfo.maxRowElements,
            click, wait, prep, build, create, visible, attach, layout, settled, total, totalFromClick,
            _mode, _kept,
            _created != null ? _created.Sum(CountElements) : mauiElements,
            _keepMode ? Ms(_selectedTs ?? _beginTs, _completeTs) : "",
            Rows().Select(r => (r.view as MeasuredRowView)?.MeasureCalls ?? 0).DefaultIfEmpty(0).Max(),
            _scrollError, _differences, _keptPages, GetMemoryMB());
        if (!File.Exists(path))
            line = CsvHeader + Environment.NewLine + line;
        File.AppendAllText(path, line + Environment.NewLine);
    }
}
