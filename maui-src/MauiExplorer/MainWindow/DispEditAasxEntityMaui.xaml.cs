using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using AasxIntegrationBase;
using AasxPackageExplorer;
using AasxPackageLogic;
using AasxPackageLogic.PackageCentral;
using AdminShellNS;
using AnyUi;
using Extensions;
using static AasxPackageLogic.DispEditHelperBasics;
using Aas = AasCore.Aas3_1;

namespace MauiTestTree;

public partial class DispEditAasxEntityMaui : ContentView
{
    //
    // Members
    // 

    protected AnyUiDisplayContextMaui.RenderDefaults _renderDefaults;

    //
    // Component
    //

    //    static void DumpVisualTree(Microsoft.UI.Xaml.DependencyObject obj, int level = 0)
    //    {
    //#if WINDOWS
    //        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(obj); i++)
    //        {
    //            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(obj, i);
    //            System.Diagnostics.Debug.WriteLine(
    //                new string(' ', level * 2) + child.GetType().Name);

    //            DumpVisualTree(child, level + 1);
    //        }
    //#endif
    //    }

    public class ViewWrapper
    {
        public VisualElement? Content { get; set; }

        // CLAUDE
        public Thickness Margin { get; set; } = new();
        public Thickness Padding { get; set; } = PanelRow.DefaultPadding;
        public Color? BackgroundColor { get; set; } = null;
    }

    // CLAUDE
    /// <summary>
    /// Hint texts are to be placed below the headlines, as the screen is small.
    /// </summary>
    public bool HintsBelowHeadlines { get; set; } = false;

    public class DispMauiRows : ObservableCollection<ViewWrapper>
    {
    }

    protected DispMauiRows _collectionRows = new();

    // CLAUDE
    // only set, if enabled by the options
    protected KeptRowsPresenter? _keptRows = null;
    protected (object? main, object? aux) _keptRowsEnvironments = (null, null);

    public DispEditAasxEntityMaui()
	{
		InitializeComponent();

        // RootScrollLayout.ItemsLayout = LinearItemsLayout.Vertical;
        // RootScrollLayout.ItemsSource = _collectionRows;

        BindableLayout.SetItemsSource(RootScrollLayout, _collectionRows);

        //RootCollection.ItemTemplate = new DataTemplate(() =>
        //{
        //    var rowLayout = BuildYourExistingRowLayout();
        //    return rowLayout;
        //});

        //RootCollection.ItemTemplate = new DataTemplate(() =>
        //{
        //    var content = new ContentView();
        //    content.SetBinding(ContentView.ContentProperty, ".");
        //    return content;
        //});

        //RootCollection.ItemTemplate = new DataTemplate(() =>
        //{
        //    var content = new Label() { Text = "BBB" };
        //    return content;
        //});

        // built up render defaults
        _renderDefaults = new AnyUiDisplayContextMaui.RenderDefaults()
        {
            FontSizeNormal = 12,
        };

        // Outer life cycle for correct timer
        Loaded += (s1, e1) => { 
            StartTimer(); 
        };
        Unloaded += (s2, e2) =>
        {
            StopTimer();
        };

//        RootScrollView.HandlerChanged += (s, e) =>
//        {
////#if WINDOWS
////            if (RootScrollView.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.ScrollViewer sv)
////            {
////                sv.BringIntoViewOnFocusChange = false;
////                sv.IsTabStop = false;
////            }
////#endif
//        };

//        RootScrollView.Loaded += (s, e) =>
//        {
//#if WINDOWS
//            //var native = RootScrollView.Handler?.PlatformView;

//            //System.Diagnostics.Debug.WriteLine("ROOT: " + native!.GetType().Name);

//            //DumpVisualTree((Microsoft.UI.Xaml.DependencyObject)native);

//            //if (RootScrollView.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.ScrollViewer sv)
//            //{
//            //    sv.BringIntoViewOnFocusChange = false;

//            //    sv.BringIntoViewRequested += (sender, args) =>
//            //    {
//            //        args.Handled = true;
//            //    };

//            //    sv.HorizontalAnchorRatio = 0;
//            //    sv.VerticalAnchorRatio = 0;
//            //}
//#endif
//        };
    }

    //
    // Timer + Events to the outside
    //

    protected bool _timerRunning = false;
    protected bool _timerAlreadyBusy = false;

    protected void StartTimer()
    {
        _timerRunning = true;
        Dispatcher.StartTimer(TimeSpan.FromMilliseconds(50), () =>
        {
            // Update UI here
            //  MyLabel.Text = DateTime.Now.ToString("HH:mm:ss");

            if (_timerAlreadyBusy)
                return true;

            // guarded!
            _timerAlreadyBusy = true;
            _ = dispatcherTimer_Tick(null, null);
            _timerAlreadyBusy = false;

            return _timerRunning; // true = keep running, false = stop
        });
    }

    public List<AnyUiLambdaActionBase> WishForOutsideAction = new List<AnyUiLambdaActionBase>();

    public event Func<AnyUiLambdaActionBase, Task> OutsideAction;

    protected void StopTimer()
    {
        _timerRunning = false;
    }

    private async Task dispatcherTimer_Tick(object? sender, EventArgs? e)
    {
        // check for wishes from the modify repo

        if (_helper?.context is AnyUiDisplayContextMaui dcmaui && dcmaui.WishForOutsideAction != null)
        {
            while (dcmaui!.WishForOutsideAction.Count > 0)
            {
                var temp = dcmaui.WishForOutsideAction[0];
                dcmaui.WishForOutsideAction.RemoveAt(0);

                // trivial?
                if (temp is AnyUiLambdaActionNone)
                    continue;

                // what?
                if (temp is AnyUiLambdaActionRedrawEntity)
                {
                    // redraw ourselves?
                    if (_packages != null && _theEntities != null && _helper != null)
                        await DisplayOrEditVisualAasxElement(
                            _packages, dcmaui, _theEntities, _helper.editMode, _helper.hintMode,
                            floatingLabelsMode: _helper.floatingLabelsMode, 
                            flyoutProvider: dcmaui?.FlyoutProvider,
                            appEventProvider: _helper?.appEventsProvider);

                    return;
                }

                // all other elements refer to superior functionality
                if (OutsideAction != null)
                    await OutsideAction.Invoke(temp);
            }
        }
    }

    public void AddWishForOutsideAction(AnyUiLambdaActionBase action)
    {
        //1// if (action != null && WishForOutsideAction != null)
        //1//     WishForOutsideAction.Add(action);
    }

    //
    // Members
    //

    private PackageCentral? _packages = null;
    private ListOfVisualElementBasic? _theEntities = null;
    private DispEditHelperMultiElement? _helper = new DispEditHelperMultiElement();
    private AnyUiUIElement? _lastRenderedRootElement = null;

    //
    // Undo
    //

    private void ContentUndo_Click(object sender, EventArgs e)
    {
        CallUndo();
    }

    public void CallUndo()
    {
        try
        {
            var changes = true == _helper?.context?.CallUndoChanges(_lastRenderedRootElement);
            if (changes)
                _helper?.context.EmitOutsideAction(new AnyUiLambdaActionContentsTakeOver());

        }
        catch (Exception ex)
        {
            Log.Singleton.Error(ex, "undoing last changes");
        }
    }

    //
    // Management of loaded plugin
    //

    protected VisualElementGeneric? LoadedPluginNode = null;
    protected Plugins.PluginInstance? LoadedPluginInstance = null;
    protected object? LoadedPluginSessionId = null;
    protected int LoadedPluginApproach = 0;

    /// <summary>
    /// Sends a dispose signal to the loaded plugin in order to properly
    /// release its resources before session might be disposed or plugin might
    /// be changed.
    /// </summary>
    public void DisposeLoadedPlugin()
    {
        // access
        if (LoadedPluginInstance == null || LoadedPluginSessionId == null || LoadedPluginApproach < 1)
        {
            LoadedPluginNode = null;
            LoadedPluginInstance = null;
            LoadedPluginSessionId = null;
            return;
        }

        // try release
        try
        {
            if (LoadedPluginApproach == 1)
                LoadedPluginInstance.InvokeAction("clear-panel-visual-extension",
                    LoadedPluginSessionId);

            if (LoadedPluginApproach == 2)
                LoadedPluginInstance.InvokeAction("dispose-anyui-visual-extension",
                    LoadedPluginSessionId);

            LoadedPluginNode = null;
            LoadedPluginApproach = 0;
            LoadedPluginInstance = null;
            LoadedPluginSessionId = null;
        }
        catch (Exception ex)
        {
            LogInternally.That.CompletelyIgnoredError(ex);
        }
    }

    // 
    // Main function: Maintain an place to attach editing controls
    //

    public IEnumerable<AnyUiDisplayContextMaui.KeyShortcutRecord> EnumerateShortcuts()
    {
        // access
        if (!(_helper?.context is AnyUiDisplayContextMaui dcmaui))
            yield break;

        if (dcmaui.KeyShortcuts != null)
            foreach (var sc in dcmaui.KeyShortcuts)
                yield return sc;
    }

    public StackBase ClearDisplayDefaultStack()
    {
        // MasterPanel.Content = null;
        _collectionRows = new();

        var sp = new VerticalStackLayout();
        sp.Add(new Label() { Text = "AAA" });
        // MasterPanel.Content = sp;
        _collectionRows.Add(new ViewWrapper() { Content = sp });
        _lastRenderedRootElement = null;
        return sp;
    }

    public ContentView GetMasterPanel()
    {
        // return MasterPanel;
        return new ContentView();
    }    

    public void SetDisplayExternalControl(View fe)
    {
        //MasterPanel.Content = null;
        //if (fe != null)
        //{
        //    MasterPanel.Content = fe;
        //    MasterPanel.Content.InvalidateMeasure();
        //}
        //_lastRenderedRootElement = null;
    }

    public void ClearHighlight()
    {
        if (_helper != null)
            _helper.ClearHighlights();
    }

    public void ClearPasteBuffer()
    {
        if (_helper?.theCopyPaste != null)
            _helper.theCopyPaste.Clear();
    }

    public void AddDiaryStructuralChange(Aas.IReferable rf)
    {
        // access
        if (rf == null || _helper == null)
            return;

        _helper.AddDiaryEntry(rf, new DiaryEntryStructChange(), new DiaryReference(rf));
    }

    public class DisplayRenderHints
    {
        public bool scrollingPanel = true;
        public bool showDataPanel = true;
        public bool useInnerGrid = false;
    }

    public static AnyUiDisplayContextMaui.IconSourceResolveResult? ResolveImageSourceFont(
        AnyUiDisplayContextMaui dc, 
        AnyUiImageSourceFont isf)
    {
        var res = new AnyUiDisplayContextMaui.IconSourceResolveResult();
        res.FontAlias = dc.FindIconFontByShort(isf.FontId)?.FontAlias ?? "";

        var col = Colors.Transparent;
        if (Application.Current?.RequestedTheme == AppTheme.Light)
        {
            if (isf.Color == AnyUiIconColor.Normal)
                col = XamlHelpers.GetDynamicRessource("Gray900", Color.FromRgb(0x40, 0x40, 0x40));
            if (isf.Color == AnyUiIconColor.Intense)
                col = XamlHelpers.GetDynamicRessource("Primary", Color.FromRgb(0x70, 0x70, 0x70));
            if (isf.Color == AnyUiIconColor.Delete)
                col = XamlHelpers.GetDynamicRessource("ErrorDark", Color.FromRgb(0xd6, 0x2b, 0x00));
        }
        else
        {
            if (isf.Color == AnyUiIconColor.Normal)
                col = XamlHelpers.GetDynamicRessource("Gray100", Color.FromRgb(0xe0, 0xe0, 0xe0));
            if (isf.Color == AnyUiIconColor.Intense)
                col = XamlHelpers.GetDynamicRessource("PrimaryLight", Color.FromRgb(0x70, 0x70, 0x70));
            if (isf.Color == AnyUiIconColor.Delete)
                col = XamlHelpers.GetDynamicRessource("ErrorLight", Color.FromRgb(0xd6, 0x2b, 0x00));
        }
        res.IconColor = AnyUiDisplayContextMaui.GetAnyUiColor(col);

        return res;
    }

    public async Task<DisplayRenderHints> DisplayOrEditVisualAasxElement(
        PackageCentral packages,
        AnyUiDisplayContextMaui displayContext,
        ListOfVisualElementBasic? entities,
        bool editMode, bool hintMode = false, bool showIriMode = false, bool checkSmt = false,
        bool floatingLabelsMode = false,
        VisualElementEnvironmentItem.ConceptDescSortOrder? cdSortOrder = null,
        IFlyoutProvider? flyoutProvider = null,
        IMainWindow? mainWindow = null,
        IPushApplicationEvent? appEventProvider = null,
        DispEditHighlight.HighlightFieldInfo? hightlightField = null,
        AasxMenu? superMenu = null)
    {
        //
        // Start
        //

        // CLAUDE
        var timing = RenderTiming.Begin();

        await Task.Yield();

        // hint mode disable, when not edit
        hintMode = hintMode && editMode;

        // remember objects for UI thread / redrawing
        _packages = packages;
        _theEntities = entities;
        if (_helper != null)
        {
            _helper.packages = packages;
            _helper.highlightField = hightlightField;
            _helper.appEventsProvider = appEventProvider;
        }

        // CLAUDE: also, if nothing is to be displayed
        PrepareKeptRows();

        // primary access
        var renderHints = new DisplayRenderHints();
        if (/* MasterPanel */ _collectionRows == null || entities == null || entities.Count < 1)
        {
            renderHints.showDataPanel = false;
            return renderHints;
        }

        var stack = new AnyUiStackPanel();

        // create display context per standard
        _helper!.levelColors = DispLevelColors.GetLevelColorsFromOptions(Options.Curr);

        // .. alter for MAUI
        _helper!.levelColors.HintSeverityNotice.Fg = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("NoticeDark", Colors.Blue));
        _helper!.levelColors.HintSeverityNotice.Bg = AnyUiBrushes.Transparent;
        _helper!.levelColors.HintSeverityHigh.Fg = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("ErrorDark", Colors.Red));
        _helper!.levelColors.HintSeverityHigh.Bg = AnyUiBrushes.Transparent;

        // CLAUDE
        // new look only with floating labels. Other values as before.
        _renderDefaults.ControlSizeBordered = floatingLabelsMode ? 38 : 36;
        _helper.LayoutHints.HintsWithSymbol = floatingLabelsMode;
        IconPool.HintNotice
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Info);
        IconPool.HintHigh
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Offline_bolt);

        // layout for MAUI
        _helper.LayoutHints.PlacementAdd = UILayoutHints.PosOfControl.Bottom;
        _helper.LayoutHints.ExplicitMultiLineEdit = false;

        _helper.LayoutHints.ButtonPrefMediumClear = AnyUiButtonPreference.Image;
        _helper.LayoutHints.ButtonPrefLowClear = AnyUiButtonPreference.Both;

        // CLAUDE
        // button colors of the new look, only with floating labels
        static AnyUiBrush buttonBrush(string name) => AnyUiDisplayContextMaui.GetAnyUiBrush(
            XamlHelpers.GetDynamicRessource(name, Colors.Magenta));
        var buttonBackground = floatingLabelsMode
            ? buttonBrush("ButtonBackground") : new AnyUiBrush(0xfff8f8f8);
        var buttonActionBackground = floatingLabelsMode
            ? buttonBrush("ButtonActionBackground") : new AnyUiBrush(0xffF2F5FF);

        // Button Standard
        _helper.LayoutHints.StyleButtonStandard.Style = new()
        {
            Background = buttonBackground, // CLAUDE
            BorderColor = AnyUiBrushes.Transparent /* AnyUiDisplayContextMaui.GetAnyUiBrush(
                XamlHelpers.GetDynamicRessource("ThinCntlBorder", Colors.Blue)) */,
            BorderWidth = 0.0,
            BorderRadius = 8,
            Foreground = AnyUiBrushes.Black,
            MinHeight = _renderDefaults.ControlSizeBordered,
            MinWidth = _renderDefaults.ControlSizeBordered,
            HorizontalAlignment = AnyUiHorizontalAlignment.Center
        };

        // Button Action
        _helper.LayoutHints.StyleButtonAction.Style = new()
        {
            Background = buttonActionBackground, // CLAUDE
            BorderColor = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("Primary", Colors.Blue)),
            BorderWidth = 0.0,
            BorderRadius = 8,
            Foreground = AnyUiBrushes.Black,
            MinHeight = _renderDefaults.ControlSizeBordered,
            MinWidth = _renderDefaults.ControlSizeBordered,
            HorizontalAlignment = AnyUiHorizontalAlignment.Center
        };

        // Button Hero
        _helper.LayoutHints.StyleButtonHero.Style = new()
        {
            Background = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("Primary", Colors.Blue)),
            BorderColor = AnyUiBrushes.Transparent,
            BorderWidth = 0.0,
            BorderRadius = 8,
            Foreground = AnyUiBrushes.White,
            MinHeight = _renderDefaults.ControlSizeBordered,
            MinWidth = _renderDefaults.ControlSizeBordered,
            HorizontalAlignment = AnyUiHorizontalAlignment.Center
        };

        // Bordered Box Context Menu
        _helper.LayoutHints.StyleButtonBorderBoxTop.Style = new()
        {
            Background = buttonBackground, // CLAUDE
            BorderColor = AnyUiBrushes.Transparent,
            BorderWidth = 0.0,
            BorderRadius = 8,
            Foreground = AnyUiBrushes.Black,
            MinHeight = _renderDefaults.ControlSizeBordered,
            MinWidth = _renderDefaults.ControlSizeBordered,
            VerticalAlignment = AnyUiVerticalAlignment.Top,
            HorizontalAlignment = AnyUiHorizontalAlignment.Center, // there seems to be a bug, Right is not possible
            HorizontalContentAlignment = AnyUiHorizontalAlignment.Center,
            Preference = AnyUiButtonPreference.Image,
            Margin = new AnyUiThickness(0,4,4,0),
            Padding = new AnyUiThickness(4, 0, 4, 0)
        };

        // Text Boxes
        _helper.LayoutHints.StyleTextBox = new()
        {
            // enable outer Border
            BorderRadius = 8,
            BorderPadding = new AnyUiThickness(0,-4,0,0),
            BorderColor = AnyUiBrushes.MiddleGray,
            Background = AnyUiBrushes.White
        };
        _helper.LayoutHints.StyleTextBoxPlateLabel = new()
        {
            // enable outer Border
            BorderRadius = 8,
            BorderPadding = new AnyUiThickness(0,-4,0,0),
            // CLAUDE
            BorderColor = AnyUiDisplayContextMaui.GetAnyUiBrush(
                XamlHelpers.GetDynamicRessource("EditFieldBorder", Colors.LightGray)),
            BorderColorActive = AnyUiDisplayContextMaui.GetAnyUiBrush(
                XamlHelpers.GetDynamicRessource("EditFieldBorderActive", Colors.Blue)),
            BorderWidth = 1.0,
            Background = AnyUiDisplayContextMaui.GetAnyUiBrush(
                XamlHelpers.GetDynamicRessource("EditFieldBackground", Colors.White)),
            PlateLabel = new()
            {
                // CLAUDE
                Inside = true,
                Margin = new AnyUiThickness(11, 4, 11, 0),
                Foreground = AnyUiDisplayContextMaui.GetAnyUiBrush(
                    XamlHelpers.GetDynamicRessource("EditFieldLabel", Colors.Blue))
            }
        };
        
        // Text blocks
        _helper.LayoutHints.StyleLabelAboveComplexWidget = new()
        {
            // CLAUDE
            Margin = floatingLabelsMode ? new AnyUiThickness(0, 4, 0, 3) : new AnyUiThickness(0, 8, 0, 8),
            Background = AnyUiBrushes.Transparent,
            Foreground = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("Primary", Colors.Blue))
        };

        // Combo Boxes
        _helper.LayoutHints.StyleComboBox = new()
        {
            // enable outer Border
            BorderRadius = 8,
            BorderPadding = new AnyUiThickness(0, -4, 0, 0),
            BorderColor = AnyUiBrushes.LightGray,
            Background = AnyUiBrushes.White
        };
        _helper.LayoutHints.StyleComboBoxPlateLabel = new()
        {
            // enable outer Border
            BorderRadius = 8,
            BorderPadding = new AnyUiThickness(0, -4, 0, 0),
            // CLAUDE
            BorderColor = AnyUiDisplayContextMaui.GetAnyUiBrush(
                XamlHelpers.GetDynamicRessource("EditFieldBorder", Colors.LightGray)),
            BorderColorActive = AnyUiDisplayContextMaui.GetAnyUiBrush(
                XamlHelpers.GetDynamicRessource("EditFieldBorderActive", Colors.Blue)),
            Background = AnyUiDisplayContextMaui.GetAnyUiBrush(
                XamlHelpers.GetDynamicRessource("EditFieldBackground", Colors.White)),
            PlateLabel = new()
            {
                // CLAUDE
                Inside = true,
                Margin = new AnyUiThickness(11, 4, 11, 0),
                Foreground = AnyUiDisplayContextMaui.GetAnyUiBrush(
                    XamlHelpers.GetDynamicRessource("EditFieldLabel", Colors.Blue))
            }
        };

        // Label styles
        _helper.LayoutHints.StyleHeadline1 = new()
        {
            Margin = new AnyUiThickness(0, 18, 0, 10),
            FontSize = 1.2,
            FontWeight = AnyUiFontWeight.Bold
        };

        _helper.LayoutHints.StyleHeadlineAboveHints = new()
        {
            Margin = new AnyUiThickness(0, 9, 0, 0),
            FontSize = 1.2,
            FontWeight = AnyUiFontWeight.Bold
        };
        _helper.LayoutHints.StyleHeadlineHints = new()
        {
            Margin = new AnyUiThickness(0, 1, 0, 16),
            FontSize = 0.6,
            Foreground = AnyUiBrushes.DarkGray
        };

        _helper.LayoutHints.StyleHeadline2 = new()
        {
            Margin = new AnyUiThickness(0, 10, 0, 6),
            FontSize = 1.1,
            FontWeight = AnyUiFontWeight.Bold
        };

        _helper.LayoutHints.StyleHeadline2AboveHints = new()
        {
            Margin = new AnyUiThickness(0, 6, 0, 0),
            FontSize = 1.0,
            Foreground = new AnyUiBrush(0xff505050)
        };

        _helper.LayoutHints.StyleHeadingItems = new()
        {
            Margin = new AnyUiThickness(0, 10, 0, 6),
            FontSize = 1.0,
            Foreground = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("Primary", Colors.Blue))
        };

        // bordered boxes
        _helper.LayoutHints.StyleBorderedBox = new()
        {
            BorderBrush = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("Primary", Colors.Blue)),
            BorderThickness = new AnyUiThickness(1),
            CornerRadius = 8,
            Background = AnyUiBrushes.White,
            Padding = new AnyUiThickness(10, 0, 10, 8)
        };

        _helper.LayoutHints.StyleBorderedBox2 = new()
        {
            BorderBrush = AnyUiDisplayContextMaui.GetAnyUiBrush(XamlHelpers.GetDynamicRessource("PrimaryLight", Colors.Blue)),
            BorderThickness = new AnyUiThickness(1),
            CornerRadius = 8,
            Background = AnyUiBrushes.White,
            Padding = new AnyUiThickness(10, 8, 10, 8)
        };

        // CLAUDE
        SetStylesForRegionsAndCards(_helper.LayoutHints);

        _helper.NeedsReScroll = async () =>
        {
            await Task.Yield();
            // InvisibleFocusField.Focus();

            // try re-set the scroll position
            //if (_lastUsedScrollPosition.HasValue)
            //{
            //    this.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(500), async () =>
            //    {
            //        Debug.WriteLine(_lastUsedScrollPosition.Value);
            //        await RootScrollView.ScrollToAsync(0, 1533 /* _lastUsedScrollPosition.Value*/, false);
            //    });
            //}
        };

        // body margins
        _helper.LayoutHints.BodyMarginOrdOrd = new AnyUiThickness(0, 1, 0, 3);
        _helper.LayoutHints.BodyMarginOrdLarge = new AnyUiThickness(0, 1, 0, floatingLabelsMode ? 9 : 24); // CLAUDE
        _helper.LayoutHints.BodyMarginLargeOrd = new AnyUiThickness(0, 6, 0, 3);
        _helper.LayoutHints.BodyMarginLargeLarge = new AnyUiThickness(0, 3, 0, floatingLabelsMode ? 9 : 24); // CLAUDE

        // some more margins
        _helper.LayoutHints.BodyInfoText = new AnyUiThickness(10, 0, 0, 0);

        // for icon resolution
        displayContext.LambdaResolveImageSourceFont = ResolveImageSourceFont;

        IconPool.Delete
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Delete_forever);
        IconPool.Add
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Add);
        IconPool.ClearAll
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Clear_all);
        IconPool.AddExisting
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Fact_check);
        IconPool.AddRecursive
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Layers);
        IconPool.AddKnown
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Local_library);
        IconPool.AddEclass
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Dictionary);
        IconPool.AddPreset
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Ballot);
        IconPool.AddBlank
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Add_box);
        IconPool.Jump
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Jump_to_element);
        IconPool.Link
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Newsstand);

        IconPool.CopyToClipboard
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Content_copy);

        IconPool.MoreVert
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.More_vert);

        IconPool.MoveUp
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Arrow_upward_alt);
        IconPool.MoveDown
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Arrow_downward_alt);
        IconPool.MoveTop
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Arrow_warm_up);
        IconPool.MoveBottom
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Arrow_cool_down);

        IconPool.Cut
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Content_cut);
        IconPool.Copy
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Content_copy);
        IconPool.Paste
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Content_paste);
        IconPool.PasteMultiple
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Markdown_copy);
        IconPool.PasteAbove
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Text_select_move_up);
        IconPool.PasteBelow
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Text_select_move_down);
        IconPool.PasteInto
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Subdirectory_arrow_right);

        IconPool.ContextMenuDropDown
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Arrow_drop_down_circle);

        IconPool.FixText
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Rule);

        IconPool.Generate
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Handyman);
        IconPool.Migrate
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Moving);
        IconPool.Rename
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Edit);

        IconPool.LoadFresh
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Autorenew);
        IconPool.Save
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Save);
        IconPool.Close
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Tab_close_right);
        IconPool.Print
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Print);
        IconPool.Upload
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Upload);

        IconPool.FileOpen
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.File_open);

        IconPool.Query
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Category_search);

        IconPool.Refresh
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Refresh);

        IconPool.IecOrg
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Power);
        IconPool.EclassOrg
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Dictionary);
        IconPool.AutoDetect
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Radar);
        IconPool.CreateNew
                .Modify("mat-out", UraniumUI.Icons.MaterialSymbols.MaterialOutlined.Local_activity);

        // modify repository
        ModifyRepo? repo = null;
        if (editMode)
        {
            // some functionality still uses repo != null to detect editMode!!
            repo = new ModifyRepo();
        }
        _helper.editMode = editMode;
        _helper.hintMode = hintMode;
        _helper.floatingLabelsMode = floatingLabelsMode;
        _helper.repo = repo;
        _helper.showIriMode = showIriMode;
        _helper.context = displayContext;

        // inform plug that their potential panel might not shown anymore
        Plugins.AllPluginsInvoke("clear-panel-visual-extension");

        var inhibitRenderStackToPanel = false;

        // CLAUDE
        timing?.Mark(RenderTiming.Phase.Prep);

        if (entities.ExactlyOne)
        {
            //
            // Dispatch: ONE item
            //
            var entity = entities.First();

            // maintain parent. If in doubt, set null
            ListOfVisualElement.SetParentsBasedOnChildHierarchy(entity);

            //
            // Dispatch
            //               

            // try to delegate to common routine
            var common = _helper.DisplayOrEditCommonEntity(
                packages, stack, superMenu, 
                keyHandling: floatingLabelsMode ? KeyLabelHandling.Above_LabelPlate : KeyLabelHandling.FirstColumn,
                editMode, hintMode, checkSmt, cdSortOrder, entity,
                mainWindow: mainWindow);

            if (common)
            {
                // can reset plugin
                DisposeLoadedPlugin();
            }
            else
            {
                // some special cases
                if (entity is VisualElementPluginExtension vepe)
                {
                    // for the plugin, prepare secure access
                    ISecurityAccessHandler? secureAccess = null;
                    if (vepe.thePackage is AdminShellPackageDynamicFetchEnv aspdfe)
                    {
                        secureAccess = aspdfe.RuntimeOptions?.SecurityAccessHandler;
                    }

                    // may dispose old (other plugin)
                    if (LoadedPluginInstance == null
                        || LoadedPluginNode != entity
                        || LoadedPluginInstance != vepe.thePlugin)
                    {
                        // invalidate, fill new
                        DisposeLoadedPlugin();
                    }

                    // Use AnyUI as plug-in rendering approach
                    if (true)
                    {
                        //
                        // Render panel via ANY UI !!
                        //

                        try
                        {
                            var opContext = new PluginOperationContextBase()
                            {
                                DisplayMode = (editMode)
                                            ? PluginOperationDisplayMode.MayAddEdit
                                            : PluginOperationDisplayMode.JustDisplay
                            };

                            vepe.thePlugin?.InvokeAction(
                                "fill-anyui-visual-extension", vepe.thePackage, vepe.theReferable,
                                stack, _helper.context, AnyUiDisplayContextMaui.SessionSingletonMaui,
                                opContext, secureAccess);

                            // remember
                            LoadedPluginNode = entity;
                            LoadedPluginApproach = 2;
                            LoadedPluginInstance = vepe.thePlugin;
                            LoadedPluginSessionId = AnyUiDisplayContextMaui.SessionSingletonMaui;
                        }
                        catch (Exception ex)
                        {
                            Log.Singleton.Error(ex,
                                $"render AnyUI based visual extension for plugin {vepe.thePlugin.name}");
                        }

                        // show no panel nor scroll
                        renderHints.scrollingPanel = false;
                        renderHints.showDataPanel = false;
                        renderHints.useInnerGrid = true;
                    }

                }
                else
                    _helper.AddGroup(stack, "Entity is unknown!", _helper.levelColors.MainSection);
            }
        }
        else
        if (entities.Count > 1)
        {
            //
            // Dispatch: MULTIPLE items
            //
            _helper.DisplayOrEditAasEntityMultipleElements(packages, entities, editMode, stack, cdSortOrder,
                superMenu: superMenu);
        }

        // CLAUDE
        timing?.Mark(RenderTiming.Phase.Build);

        // now render master stack
        // render Any UI to MAUI
        if (!inhibitRenderStackToPanel)
        {
            // rendering
            // MasterPanel.Content = null;
            _collectionRows = new();
            
            VisualElement? spwpf = null;
            // CLAUDE
            if (_keptRows != null)
            {
                ShowKeptRows(displayContext, stack, entities, timing,
                    editMode, options: $"{editMode}|{hintMode}|{showIriMode}|{checkSmt}|{floatingLabelsMode}");
            }
            else
            if (renderHints.useInnerGrid
                && stack?.Children != null
                && stack.Children.Count == 1
                && stack.Children[0] is AnyUiGrid grid)
            {
                // accessing the already rendered version of display context!
                // spwpf = displayContext.GetOrCreateMauiElement(grid, renderDefaults: _renderDefaults);
            }
            else
            {
                // CLAUDE: was stack.Children
                foreach (var row in PanelRow.AllOf(stack))
                {
                    var x = displayContext.GetOrCreateMauiElement(row.Element, renderDefaults: _renderDefaults);
                    _collectionRows.Add(new ViewWrapper()
                    {
                        Content = x,
                        Margin = row.Margin,
                        Padding = row.Padding,
                        BackgroundColor = row.BackgroundColor
                    });
                }
                // spwpf = displayContext.GetOrCreateMauiElement(stack, renderDefaults: _renderDefaults);
            }
            _helper.ShowLastHighlights();

            //MasterPanel.Content = spwpf as View;
            //MasterPanel.Content?.InvalidateMeasure();

            // RootCollection.ItemsSource = null;
            // RootCollection.ItemsSource = _collectionRows;

            // CLAUDE: condition and timing
            if (_keptRows == null)
            {
                timing?.Mark(RenderTiming.Phase.Create);
                BindableLayout.SetItemsSource(RootScrollLayout, null);
                BindableLayout.SetItemsSource(RootScrollLayout, _collectionRows);
                timing?.Mark(RenderTiming.Phase.Attach);
                timing?.WatchUntilVisible(RootScrollLayout, entities, editMode, _collectionRows.Count);
            }
        }

        // keep the stack
        _lastRenderedRootElement = stack;

        // try re-set the scroll position
        // CLAUDE: not for kept rows
        if (_lastUsedScrollPosition != null && _keptRows == null)
        {
            // await rendering of the UI task
            await Task.Yield();
            // await RootScrollView.ScrollToAsync(0, _lastUsedScrollPosition.Value, false);

            //RootCollection.ScrollTo(
            //    index: _lastUsedScrollPosition.FirstVisibleIndex,
            //    position: ScrollToPosition.Start,
            //    animate: false);

            await RootScroll.ScrollToAsync(0, _lastUsedScrollPosition.Value, false);
        }

        // return render hints
        return renderHints;
    }

    // CLAUDE
    /// <summary>
    /// Colors are defined in Resources/Styles/Colors.xaml.
    /// </summary>
    private void SetStylesForRegionsAndCards(UILayoutHints hints)
    {
        static AnyUiBrush brush(string name) => AnyUiDisplayContextMaui.GetAnyUiBrush(
            XamlHelpers.GetDynamicRessource(name, Colors.Magenta));
        static RegionColors regionColors(string kind, string headline = "HeadlineText") => new()
        {
            OuterRegion = brush(kind + "OuterRegion"),
            OuterHeadline = brush(headline),
            TintedCard = brush(kind + "TintedCard"),
            ContentCard = brush("ContentCard")
        };

        hints.ColorsEnvironment = regionColors("Environment");
        hints.ColorsAas = regionColors("Aas");
        hints.ColorsSubmodel = regionColors("Submodel");
        hints.ColorsReferable = regionColors("Referable");
        hints.ColorsCd = regionColors("Cd", headline: "CdHeadlineText");

        hints.HintPlacement = HintsBelowHeadlines ? HeadlineHintPlacement.Below : HeadlineHintPlacement.Right;

        // no white stripe above and between regions
        hints.StyleOuterRegion = new()
        {
            Margin = new AnyUiThickness(0, 0, 0, 0),
            Padding = new AnyUiThickness(8, 0, 8, 0)
        };
        hints.StyleOuterHeadline = new()
        {
            Margin = new AnyUiThickness(2, 8, 0, 6),
            FontSize = 1.2,
            FontWeight = AnyUiFontWeight.Bold
        };
        hints.StyleCard = new()
        {
            BorderBrush = AnyUiBrushes.Transparent,
            BorderThickness = new AnyUiThickness(0),
            CornerRadius = 8,
            Margin = new AnyUiThickness(0, 0, 0, 6),
            Padding = new AnyUiThickness(10, 6, 10, 8)
        };
        hints.StyleCardHeadline = new()
        {
            Margin = new AnyUiThickness(0, 0, 0, 3),
            FontSize = 1.04,
            FontWeight = AnyUiFontWeight.Bold,
            Foreground = brush("HeadlineText")
        };
        hints.StyleCardHint = new()
        {
            Margin = new AnyUiThickness(0, 0, 0, 3),
            FontSize = 0.75,
            Foreground = brush("HeadlineHintText")
        };
        hints.MarginInnerHeadline = new AnyUiThickness(0, 14, 0, 0);

        // flat, in order not to make the headline higher
        hints.StyleButtonCardHeadline.Style = new()
        {
            Background = brush("ButtonBackground"),
            BorderColor = AnyUiBrushes.Transparent,
            BorderWidth = 0.0,
            BorderRadius = 8,
            Foreground = AnyUiBrushes.Black,
            MinHeight = 26,
            MinWidth = 38,
            VerticalAlignment = AnyUiVerticalAlignment.Top,
            HorizontalAlignment = AnyUiHorizontalAlignment.Center,
            HorizontalContentAlignment = AnyUiHorizontalAlignment.Center,
            Preference = AnyUiButtonPreference.Image,
            Margin = new AnyUiThickness(0, 0, 0, 3),
            Padding = new AnyUiThickness(4, 0, 4, 0)
        };

        // the white border belongs to the button, no further control
        hints.StyleButtonOuterRegion.Style = new()
        {
            Background = brush("ButtonBackground"),
            BorderColor = brush("ContentCard"),
            BorderWidth = 4.0,
            BorderRadius = 10,
            Foreground = AnyUiBrushes.Black,
            MinHeight = 38,
            HorizontalAlignment = AnyUiHorizontalAlignment.Center,
            Preference = AnyUiButtonPreference.Both,
            Margin = new AnyUiThickness(0, 0, 6, 0)
        };
    }

    // CLAUDE
    /// <summary>
    /// The options are not available before the first display.
    /// </summary>
    private void PrepareKeptRows()
    {
        if (_keptRows == null && Options.Curr.MauiKeepControls)
        {
            // rows are managed by the presenter
            BindableLayout.SetItemsSource(RootScrollLayout, null);
            _keptRows = new KeptRowsPresenter(RootScroll, RootScrollLayout, Options.Curr.MauiKeepPages);
        }

        // do not hold the data of a closed package
        (object? main, object? aux) environments = (_packages?.Main?.AasEnv, _packages?.Aux?.AasEnv);
        if (!ReferenceEquals(environments.main, _keptRowsEnvironments.main)
            || !ReferenceEquals(environments.aux, _keptRowsEnvironments.aux))
            _keptRows?.ClearKeptPages();
        _keptRowsEnvironments = environments;
    }

    // CLAUDE
    /// <summary>
    /// Shows the children of the stack as rows and keeps unchanged controls.
    /// </summary>
    private void ShowKeptRows(
        AnyUiDisplayContextMaui displayContext, AnyUiStackPanel stack,
        ListOfVisualElementBasic entities, RenderTiming? timing, bool editMode, string options)
    {
        // plugins manage their elements on their own, therefore always display anew
        KeptRowsPresenter.PageKey? key = null;
        if (entities.ExactlyOne && entities.First() is VisualElementGeneric entity
            && entity is not VisualElementPluginExtension
            && entity.GetMainDataObject() is object content)
        {
            var kind = entity.GetType().Name + (entity as VisualElementEnvironmentItem)?.theItemType;
            key = new KeptRowsPresenter.PageKey(content, kind, options);
        }

        _keptRows!.Show(stack, key,
            (el) => displayContext.GetOrCreateMauiElement(el, renderDefaults: _renderDefaults), timing);
        timing?.WatchUntilVisible(_keptRows.CurrentLayout, entities, editMode, PanelRow.AllOf(stack).Count, layoutDone: true);
        _ = _keptRows.FillRemainingAsync(timing);
    }

    public Tuple<AnyUiDisplayContextMaui, AnyUiUIElement?>? GetLastRenderedRoot()
    {
        if (!(_helper?.context is AnyUiDisplayContextMaui dcmaui))
            return null;

        return new Tuple<AnyUiDisplayContextMaui, AnyUiUIElement?>(
            dcmaui, _lastRenderedRootElement);
    }

    public void RedisplayRenderedRoot(
            AnyUiUIElement root,
            AnyUiRenderMode mode,
            bool useInnerGrid = false,
            Dictionary<AnyUiUIElement, bool>? updateElemsOnly = null)
    {
        // safe
        _lastRenderedRootElement = root;
        if (!(_helper?.context is AnyUiDisplayContextMaui dcmaui))
            return;

        // no plugin
        //// DisposeLoadedPlugin();

        // CLAUDE
        // update the displayed controls directly?
        if (_keptRows?.TryUpdateStatus(root, mode, (el) => dcmaui.GetOrCreateMauiElement(
                el, allowCreate: false, mode: mode,
                updateElemsOnly: updateElemsOnly, renderDefaults: _renderDefaults)) == true)
        {
            _helper.ShowLastHighlights();
            return;
        }

        // redisplay
        // MasterPanel.Content = null;
        VisualElement? spmaui = null;

        var allowReUse = mode == AnyUiRenderMode.StatusToUi;

        if (useInnerGrid
            && root is AnyUiStackPanel stack
            && stack?.Children != null
            && stack.Children.Count == 1
            && stack.Children[0] is AnyUiGrid grid)
        {
            spmaui = dcmaui.GetOrCreateMauiElement(grid, allowReUse: allowReUse, mode: mode,
                updateElemsOnly: updateElemsOnly, renderDefaults: _renderDefaults);
        }
        else
        {
            spmaui = dcmaui.GetOrCreateMauiElement(root, allowReUse: allowReUse, mode: mode,
                updateElemsOnly: updateElemsOnly, renderDefaults: _renderDefaults);
        }

        _helper.ShowLastHighlights();
        // MasterPanel.Content = spmaui as View;
    }

    //public class CapturedScrollPosition
    //{
    //    public int FirstVisibleIndex { get; set; }
    //    public double OffsetWithinItem { get; set; }
    //}

    /// <summary>
    /// Will try capture the last used scroll position of the panel, in order to 
    /// re-set this after re-drawing the panel
    /// </summary>
    protected double? _lastUsedScrollPosition = null;


    private void RootScrollView_Scrolled(object sender, ScrolledEventArgs e)
    {
        _lastUsedScrollPosition = e.ScrollY;
    }

    //private void RootCollection_Scrolled(object sender, ItemsViewScrolledEventArgs e)
    //{
    //    _lastUsedScrollPosition = new CapturedScrollPosition()
    //    {
    //        FirstVisibleIndex = e.FirstVisibleItemIndex,
    //        OffsetWithinItem = e.VerticalOffset
    //    };
    //}
}