// CLAUDE: whole file
using System.Collections;
using System.Reflection;
using AnyUi;

namespace MauiTestTree;

/// <summary>
/// Compares a displayed AnyUI tree with a newly built one for the same content and keeps the
/// MAUI controls of all parts, which look the same. Terms:
/// "live" is the element, which the event handlers of the MAUI controls are bound to;
/// "update" is the newly built element.
/// Kept controls get the callbacks of the update, because these know the actual data.
/// </summary>
public class AnyUiMauiReconciler
{
    private readonly Func<AnyUiUIElement, VisualElement?> _create;

    // these do not influence the look. Callbacks are excluded by their type.
    private static readonly HashSet<string> _notCompared = new()
    {
        nameof(AnyUiUIElement.DisplayData), nameof(AnyUiUIElement.Touched),
        nameof(AnyUiUIElement.originalValue), nameof(AnyUiUIElement.DebugTag),
        // new for each instance
        nameof(AnyUiImage.ImageGuid),
        // has an own comparison
        nameof(AnyUiComboBox.SelectedIndex)
    };

    // protects against cycles
    private const int MaxValueDepth = 6;

    private record TypeInfo(List<(string name, Func<object, object?> get)> Values, List<FieldInfo> Callbacks);

    private static readonly Dictionary<Type, TypeInfo> _typeInfos = new();

    /// <summary>
    /// Controls, which were changed without the live element knowing it. Not to be kept.
    /// </summary>
    public HashSet<AnyUiDisplayDataBase> Outdated { get; } = new();

    /// <summary>
    /// Number of AnyUI elements, which kept their control.
    /// </summary>
    public int Kept { get; private set; } = 0;

    /// <summary>
    /// The members, which made a difference. For diagnosis.
    /// </summary>
    public List<string> Differences { get; } = new();

    /// <summary>
    /// The top controls, which were newly created.
    /// </summary>
    public List<VisualElement> Created { get; } = new();

    public AnyUiMauiReconciler(Func<AnyUiUIElement, VisualElement?> create)
    {
        _create = create;
    }

    /// <summary>
    /// To be called before each comparison.
    /// </summary>
    public void ResetCounters()
    {
        Kept = 0;
        Created.Clear();
        Differences.Clear();
    }

    //
    // Compare. Changes nothing, so that a negative result has no side effects.
    //

    /// <summary>
    /// Checks, if the control can stay. The children of stacks are not checked, as they can be
    /// replaced individually.
    /// </summary>
    public bool CanKeep(AnyUiUIElement? live, AnyUiUIElement? update)
    {
        if (live == null || update == null || live.GetType() != update.GetType())
            return Differs(update, "type");
        if (live.DisplayData is not AnyUiDisplayDataMaui { MauiElement: not null } data
            || Outdated.Contains(data))
            return Differs(update, "outdated");
        foreach (var (name, get) in GetTypeInfo(live.GetType()).Values)
            if (!SameValue(get(live), get(update), 1))
                return Differs(update, name);
        if (live is AnyUiComboBox liveBox && update is AnyUiComboBox updateBox
            && EffectiveIndex(liveBox) != EffectiveIndex(updateBox))
            return Differs(update, nameof(AnyUiComboBox.SelectedIndex));

        if (live is AnyUiStackPanel stack)
            return (data.MauiElement is Layout layout
                && layout.Children.Count == (stack.Children?.Count ?? 0))
                || Differs(update, "controls");

        var liveChildren = ChildrenOf(live);
        var updateChildren = ChildrenOf(update);
        if (liveChildren.Count != updateChildren.Count)
            return Differs(update, "children");
        for (int i = 0; i < liveChildren.Count; i++)
            if (!CanKeep(liveChildren[i], updateChildren[i]))
                return false;
        return true;
    }

    private bool Differs(AnyUiUIElement? el, string what)
    {
        Differences.Add($"{el?.GetType().Name}.{what}");
        return false;
    }

    /// <summary>
    /// The render record finds the index by the text and writes it to the live element.
    /// Therefore, an update without index needs to be evaluated the same way.
    /// </summary>
    private static int EffectiveIndex(AnyUiComboBox box)
    {
        if (box.SelectedIndex.HasValue)
            return box.SelectedIndex.Value;
        if (string.IsNullOrEmpty(box.Text) || box.Items == null)
            return -1;
        return box.Items.FindLastIndex((i) => box.Text.Trim().Equals(
            i?.ToString()?.Trim(), StringComparison.InvariantCultureIgnoreCase));
    }

    /// <summary>
    /// For each new index gives the old index to be kept or -1. The order is maintained.
    /// </summary>
    public static int[] Match(int oldCount, int newCount, Func<int, int, bool> canKeep)
    {
        var res = new int[newCount];
        Array.Fill(res, -1);

        if (oldCount == newCount)
        {
            for (int i = 0; i < newCount; i++)
                if (canKeep(i, i))
                    res[i] = i;
            return res;
        }

        // typically, one entry was added or deleted
        var common = Math.Min(oldCount, newCount);
        var first = 0;
        while (first < common && canKeep(first, first))
        {
            res[first] = first;
            first++;
        }
        for (int k = 1; k <= common - first && canKeep(oldCount - k, newCount - k); k++)
            res[newCount - k] = oldCount - k;
        return res;
    }

    private static List<AnyUiUIElement> ChildrenOf(AnyUiUIElement el)
        => (el as AnyUi.IEnumerateChildren)?.GetChildren().ToList() ?? new List<AnyUiUIElement>();

    private static bool SameValues(object a, object b, int depth)
    {
        foreach (var (_, get) in GetTypeInfo(a.GetType()).Values)
            if (!SameValue(get(a), get(b), depth + 1))
                return false;
        return true;
    }

    private static bool SameValue(object? a, object? b, int depth)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a == null || b == null || a.GetType() != b.GetType() || depth > MaxValueDepth)
            return false;

        var type = a.GetType();
        if (type.IsValueType || a is string)
            return a.Equals(b);
        if (a is byte[] bytes)
            return bytes.AsSpan().SequenceEqual((byte[])b);

        if (a is IList listA && b is IList listB)
        {
            if (listA.Count != listB.Count)
                return false;
            for (int i = 0; i < listA.Count; i++)
                if (!SameValue(listA[i], listB[i], depth + 1))
                    return false;
            return true;
        }

        // brushes, thicknesses and such are classes without own comparison
        if (type.Namespace == typeof(AnyUiUIElement).Namespace)
            return SameValues(a, b, depth);

        // unknown, therefore only equal by its own definition
        return a.Equals(b);
    }

    private static TypeInfo GetTypeInfo(Type type)
    {
        if (_typeInfos.TryGetValue(type, out var info))
            return info;

        info = new TypeInfo(new(), new());

        // go through each level, because some members are hidden by "new"
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        for (var t = type; t != null && t != typeof(object); t = t.BaseType)
        {
            foreach (var field in t.GetFields(flags))
            {
                if (IsCallback(field.FieldType))
                    info.Callbacks.Add(field);
                else if (IsCompared(field.Name, field.FieldType))
                    info.Values.Add((field.Name, field.GetValue));
            }

            foreach (var prop in t.GetProperties(flags))
                if (prop.CanRead && prop.GetIndexParameters().Length == 0
                    && !IsCallback(prop.PropertyType) && IsCompared(prop.Name, prop.PropertyType))
                    info.Values.Add((prop.Name, prop.GetValue));
        }

        _typeInfos.Add(type, info);
        return info;
    }

    private static bool IsCallback(Type type)
        => typeof(Delegate).IsAssignableFrom(type)
        || typeof(AnyUiLambdaActionBase).IsAssignableFrom(type)
        || typeof(AnyUiSpecialActionBase).IsAssignableFrom(type);

    // child elements are handled by the tree comparison
    private static bool IsCompared(string name, Type type)
        => !_notCompared.Contains(name)
        && !typeof(AnyUiUIElement).IsAssignableFrom(type)
        && !typeof(IEnumerable<AnyUiUIElement>).IsAssignableFrom(type);

    //
    // Apply
    //

    /// <summary>
    /// Keeps the control. Only to be called, if <c>CanKeep</c> was positive.
    /// </summary>
    public void Keep(AnyUiUIElement live, AnyUiUIElement update)
    {
        Kept++;
        foreach (var field in GetTypeInfo(live.GetType()).Callbacks)
            field.SetValue(live, field.GetValue(update));

        // later status updates are done with the elements of the update
        update.DisplayData = live.DisplayData;

        if (live is AnyUiStackPanel liveStack && update is AnyUiStackPanel updateStack)
        {
            KeepStack(liveStack, updateStack);
            return;
        }

        var liveChildren = ChildrenOf(live);
        var updateChildren = ChildrenOf(update);
        for (int i = 0; i < liveChildren.Count; i++)
            Keep(liveChildren[i], updateChildren[i]);
    }

    private void KeepStack(AnyUiStackPanel live, AnyUiStackPanel update)
    {
        var liveChildren = live.Children ?? new List<AnyUiUIElement>();
        var updateChildren = update.Children ?? new List<AnyUiUIElement>();
        var layout = (Layout)((AnyUiDisplayDataMaui)live.DisplayData).MauiElement!;

        var match = Match(liveChildren.Count, updateChildren.Count,
            (o, n) => CanKeep(liveChildren[o], updateChildren[n]));

        for (int o = liveChildren.Count - 1; o >= 0; o--)
            if (!match.Contains(o))
                layout.Children.RemoveAt(o);

        var children = new List<AnyUiUIElement>();
        for (int n = 0; n < updateChildren.Count; n++)
        {
            if (match[n] >= 0)
            {
                Keep(liveChildren[match[n]], updateChildren[n]);
                children.Add(liveChildren[match[n]]);
                continue;
            }

            // an empty view keeps the indexes of both sides in line
            var view = Create(updateChildren[n]) as View ?? new ContentView();
            if (update.Padding is AnyUiThickness pad)
                // same as in the render record of the panel
                view.Margin = new Thickness(
                    view.Margin.Left + pad.Left, view.Margin.Top + pad.Top,
                    view.Margin.Right + pad.Right, view.Margin.Bottom + pad.Bottom);
            layout.Children.Insert(n, view);
            children.Add(updateChildren[n]);
        }
        live.Children = children;
    }

    public VisualElement? Create(AnyUiUIElement el)
    {
        var view = _create(el);
        if (view != null)
            Created.Add(view);
        return view;
    }
}
