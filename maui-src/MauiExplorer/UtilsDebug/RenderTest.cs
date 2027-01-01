// CLAUDE: whole file
using System.Text;
using AasxIntegrationBase;
using AasxPackageLogic;
using AdminShellNS;
using AnyUi;
using Aas = AasCore.Aas3_1;

namespace MauiTestTree;

/// <summary>
/// Render test, activated by option <c>MauiRenderTest</c> = folder. Displays all kinds of elements
/// of a test environment in memory and saves for each page a picture (.png) and the visible texts (.txt).
/// If the folder has a sub folder "reference" (copy of a former run), the pages are compared with it.
/// The result is in "report.txt". The application stays open.
/// </summary>
public partial class MainPage
{
    private const string RenderTestReference = "reference";
    private const string RenderTestReport = "report.txt";

    // same size for all runs, in order to have comparable pictures
    private const double RenderTestWidth = 1100;
    private const double RenderTestHeight = 900;

    // a page is complete, if nothing changed for some polls
    private const int RenderTestPollMs = 60;
    private const int RenderTestStablePolls = 4;
    private const int RenderTestMaxPolls = 120;

    private async Task RunRenderTestAsync(string folder)
    {
        var report = new List<string>();
        int numOk = 0, numDiff = 0, numPicture = 0, numError = 0, numNoReference = 0;
        var timingEnabled = RenderTiming.Enabled;
        try
        {
            Directory.CreateDirectory(folder);
            var refFolder = Path.Combine(folder, RenderTestReference);
            var hasReference = Directory.Exists(refFolder);

            RenderTiming.Enabled = false;
            if (Window != null)
            {
                Window.Width = RenderTestWidth;
                Window.Height = RenderTestHeight;
            }

            var (env, pages) = RenderTestCreateEnvironment();
            PackageCentral.MainItem.TakeOver(new AdminShellPackageFileBasedEnv(env));
            await RedrawAllAasxElementsAsync();
            await Task.Delay(1500);

            foreach (var edit in new[] { true, false })
                foreach (var floating in new[] { true, false })
                {
                    _viewModel.MainMenu?.SetChecked("EditMenu", edit);
                    _viewModel.MainMenu?.SetChecked("HintsMenu", edit);
                    _viewModel.MainMenu?.SetChecked("FloatingLabelsOption", floating);

                    foreach (var (name, obj) in pages)
                    {
                        var page = $"{(edit ? "edit" : "view")}{(floating ? "-float" : "")}-{name}";
                        string result;
                        try
                        {
                            var text = await RenderTestShowAsync(obj);
                            await File.WriteAllTextAsync(Path.Combine(folder, page + ".txt"), text);
                            var fnPicture = Path.Combine(folder, page + ".png");
                            await RenderTestSavePictureAsync(fnPicture);

                            if (!hasReference || !File.Exists(Path.Combine(refFolder, page + ".txt")))
                            {
                                result = hasReference ? "NO REFERENCE" : "OK";
                                if (hasReference) numNoReference++; else numOk++;
                            }
                            else
                            {
                                var diff = RenderTestCompareTexts(
                                    await File.ReadAllTextAsync(Path.Combine(refFolder, page + ".txt")), text);
                                if (diff != null)
                                {
                                    result = "DIFFERENT TEXT" + diff;
                                    numDiff++;
                                }
                                else if (!await RenderTestSamePictureAsync(
                                    fnPicture, Path.Combine(refFolder, page + ".png")))
                                {
                                    result = "OK, but picture differs - please look at it";
                                    numPicture++;
                                }
                                else
                                {
                                    result = "OK";
                                    numOk++;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            numError++;
                            result = $"ERROR {ex.GetType().Name}: {ex.Message} {ex.StackTrace?.Split('\n')[0].Trim()}";
                        }
                        report.Add($"{page}: {result}");
                    }
                }
        }
        catch (Exception ex)
        {
            numError++;
            report.Add($"ERROR, test stopped: {ex}");
        }
        finally
        {
            RenderTiming.Enabled = timingEnabled;
        }

        var summary = $"ok {numOk}, different text {numDiff}, only picture differs {numPicture}, "
            + $"without reference {numNoReference}, errors {numError}";
        report.Insert(0, summary);
        report.Insert(1, "");
        try
        {
            File.WriteAllLines(Path.Combine(folder, RenderTestReport), report);
        }
        catch (Exception ex)
        {
            Log.Singleton.Error(ex, "writing report of render test");
        }
        Log.Singleton.Info(StoredPrint.Color.Blue, $"Render test finished: {summary}. See: {folder}");
    }

    /// <summary>
    /// Select and display the element, wait until complete. Returns the visible texts.
    /// </summary>
    private async Task<string> RenderTestShowAsync(object obj)
    {
        // branches of the tree might be loaded late
        bool isSelected() => ReferenceEquals(
            (DisplayElements.SelectedItem as VisualElementGeneric)?.GetMainDataObject(), obj);
        for (int i = 0; i < 8; i++)
        {
            DisplayElements.TrySelectMainDataObject(obj, wishExpanded: true);
            await Task.Delay(i == 0 ? 60 : 300);
            if (isSelected())
                break;
        }
        if (!isSelected())
            throw new InvalidOperationException("Element could not be selected in the tree.");

        DisplayElements.SelectedItems?.Clear();
        DisplayElements.SelectedItems?.Add(DisplayElements.SelectedItem);
        await RedrawElementViewAsync();

        // rows might be created step by step
        string last = "";
        int stable = 0;
        for (int i = 0; i < RenderTestMaxPolls && stable < RenderTestStablePolls; i++)
        {
            await Task.Delay(RenderTestPollMs);
            var text = new StringBuilder();
            RenderTestCollectTexts(DispEditEntityPanel, 0, text);
            var state = text.ToString() + ContentPanelScrollView().ContentSize;
            stable = (state == last && text.Length > 0) ? stable + 1 : 0;
            last = state;
            if (stable >= RenderTestStablePolls)
                return text.ToString();
        }
        throw new TimeoutException("Page did not get complete.");
    }

    private static void RenderTestCollectTexts(IVisualTreeElement element, int depth, StringBuilder res)
    {
        if (element is VisualElement { IsVisible: false })
            return;

        static string? glyph(ImageSource? source) => (source as FontImageSource)?.Glyph;
        var text = element switch
        {
            Label x => x.Text ?? x.FormattedText?.ToString(),
            Button x => $"[{x.Text}] {glyph(x.ImageSource)}",
            InputView x => $"<{x.Text}>",
            Picker x => $"<{x.SelectedItem}>",
            CheckBox x => x.IsChecked ? "checked" : "not checked",
            Image x => glyph(x.Source),
            ImageButton x => $"[] {glyph(x.Source)}",
            _ => null
        };
        if (!string.IsNullOrEmpty(text))
        {
            res.Append(' ', depth).Append(element.GetType().Name).Append(": ");
            // icons and line breaks readable
            foreach (var c in text)
                if (c < ' ' || (c >= '\ue000' && c <= '\uf8ff'))
                    res.Append($"\\u{(int)c:x4}");
                else
                    res.Append(c);
            res.Append('\n');
        }

        foreach (var child in element.GetVisualChildren())
            RenderTestCollectTexts(child, depth + 1, res);
    }

    /// <summary>
    /// Returns <c>null</c>, if the same; else the lines, which are only on one side.
    /// </summary>
    private static string? RenderTestCompareTexts(string reference, string text)
    {
        var a = reference.Replace("\r", "").Split('\n');
        var b = text.Replace("\r", "").Split('\n');
        if (a.SequenceEqual(b))
            return null;

        // compare without indentation, each line as often as it occurs
        static List<string> without(string[] lines, string[] others)
        {
            var rest = others.Select(s => s.Trim()).ToList();
            return lines.Select(s => s.Trim()).Where(s => !rest.Remove(s)).ToList();
        }
        var res = string.Concat(
            without(a, b).Select(s => "\n    - " + s).Concat(without(b, a).Select(s => "\n    + " + s)));
        return res == "" ? "\n    same texts, but other order or nesting" : res;
    }

    private async Task RenderTestSavePictureAsync(string fn)
    {
        // no outdated picture
        File.Delete(fn);

        await ContentPanelScrollView().ScrollToAsync(0, 0, false);
        using var png = await CaptureContentPanelAsync()
            ?? throw new InvalidOperationException("Picture could not be taken.");
        using var file = File.Create(fn);
        await png.CopyToAsync(file);
    }

    private static async Task<bool> RenderTestSamePictureAsync(string fn1, string fn2)
    {
        if (!File.Exists(fn2))
            return false;
        return File.ReadAllBytes(fn1).AsSpan().SequenceEqual(File.ReadAllBytes(fn2))
            || await RenderTestSimilarPictureAsync(fn1, fn2);
    }

    /// <summary>
    /// The edges of letters are slightly different in each run (measured: up to 58 of 256 pixels of a tile).
    /// Therefore, a picture only differs, if at least half of the pixels of a tile are different. This finds
    /// also slight changes of color, but no change of thin lines only.
    /// </summary>
    private static async Task<bool> RenderTestSimilarPictureAsync(string fn1, string fn2)
    {
#if WINDOWS
        const int tile = 16;
        const int colorTolerance = 2;

        static async Task<(uint width, uint height, byte[] pixels)> load(string fn)
        {
            using var stream = File.OpenRead(fn);
            var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream.AsRandomAccessStream());
            var data = await decoder.GetPixelDataAsync();
            return (decoder.PixelWidth, decoder.PixelHeight, data.DetachPixelData());
        }

        var a = await load(fn1);
        var b = await load(fn2);
        if (a.width != b.width || a.height != b.height || a.pixels.Length != b.pixels.Length)
            return false;

        // 4 bytes per pixel
        var tilesPerRow = ((int)a.width + tile - 1) / tile;
        var counts = new int[tilesPerRow * (((int)a.height + tile - 1) / tile)];
        for (int i = 0; i + 3 < a.pixels.Length; i += 4)
        {
            if (Math.Abs(a.pixels[i] - b.pixels[i]) <= colorTolerance
                && Math.Abs(a.pixels[i + 1] - b.pixels[i + 1]) <= colorTolerance
                && Math.Abs(a.pixels[i + 2] - b.pixels[i + 2]) <= colorTolerance)
                continue;
            var x = i / 4 % (int)a.width;
            var y = i / 4 / (int)a.width;
            if (++counts[y / tile * tilesPerRow + x / tile] >= tile * tile / 2)
                return false;
        }
        return true;
#else
        // only same files are taken as same pictures
        await Task.Yield();
        return false;
#endif
    }

    /// <summary>
    /// Environment with each kind of element; for some also a variant without values.
    /// </summary>
    private static (Aas.Environment, List<(string name, object obj)>) RenderTestCreateEnvironment()
    {
        static Aas.IReference modelRef(string id) => new Aas.Reference(
            Aas.ReferenceTypes.ModelReference, new() { new Aas.Key(Aas.KeyTypes.Submodel, id) });
        static Aas.IReference globalRef(string id) => new Aas.Reference(
            Aas.ReferenceTypes.ExternalReference, new() { new Aas.Key(Aas.KeyTypes.GlobalReference, id) });
        const string idSm = "https://example.com/rendertest/sm";
        const string idCd = "https://example.com/rendertest/cd";
        const string idOther = "https://example.com/rendertest/other";

        var opVar = new Aas.OperationVariable(
            new Aas.Property(Aas.DataTypeDefXsd.String, idShort: "Input1", value: "abc"));
        var relEmpty = new Aas.RelationshipElement(
            modelRef(idOther), modelRef(idOther), idShort: "RelationshipElementEmpty");
        relEmpty.First = null!;
        relEmpty.Second = null!;

        var smes = new List<Aas.ISubmodelElement>()
        {
            new Aas.Property(Aas.DataTypeDefXsd.String, idShort: "Property", value: "abc",
                semanticId: globalRef(idCd), valueId: globalRef(idOther)),
            new Aas.Property(Aas.DataTypeDefXsd.String, idShort: "PropertyEmpty"),
            new Aas.MultiLanguageProperty(idShort: "MultiLanguageProperty",
                value: new() { new Aas.LangStringTextType("en", "Hello"), new Aas.LangStringTextType("de", "Hallo") },
                valueId: globalRef(idOther)),
            new Aas.MultiLanguageProperty(idShort: "MultiLanguagePropertyEmpty"),
            new Aas.Range(Aas.DataTypeDefXsd.Double, idShort: "Range", min: "1.0", max: "2.0"),
            new Aas.File(idShort: "File", contentType: "text/plain", value: "/aasx/files/test.txt"),
            new Aas.Blob(idShort: "BlobText", contentType: "text/plain",
                value: System.Text.Encoding.ASCII.GetBytes("Hello World")),
            new Aas.Blob(idShort: "BlobBinary", contentType: "application/pdf", value: new byte[] { 0, 200, 255, 1 }),
            new Aas.ReferenceElement(idShort: "ReferenceElement", value: modelRef(idOther)),
            new Aas.ReferenceElement(idShort: "ReferenceElementEmpty"),
            new Aas.RelationshipElement(modelRef(idOther), modelRef(idOther), idShort: "RelationshipElement"),
            relEmpty,
            new Aas.AnnotatedRelationshipElement(modelRef(idOther), modelRef(idOther),
                idShort: "AnnotatedRelationshipElement"),
            new Aas.Capability(idShort: "Capability"),
            new Aas.SubmodelElementCollection(idShort: "SubmodelElementCollection",
                value: new() { new Aas.Property(Aas.DataTypeDefXsd.Int, idShort: "Child1", value: "1") }),
            new Aas.SubmodelElementList(Aas.AasSubmodelElements.Property, idShort: "SubmodelElementList",
                semanticIdListElement: globalRef(idOther)),
            new Aas.Operation(idShort: "Operation", inputVariables: new() { opVar }),
            new Aas.Entity(Aas.EntityType.SelfManagedEntity, idShort: "Entity", globalAssetId: idOther,
                specificAssetIds: new() { new Aas.SpecificAssetId("serial", "123",
                    externalSubjectId: globalRef(idOther)) }),
            new Aas.Entity(Aas.EntityType.CoManagedEntity, idShort: "EntityEmpty"),
            new Aas.BasicEventElement(modelRef(idOther), Aas.Direction.Output, Aas.StateOfEvent.On,
                idShort: "BasicEventElement")
        };

        var sm = new Aas.Submodel(idSm, idShort: "RenderTest", submodelElements: smes);
        foreach (var sme in smes)
            sme.Parent = sm;
        var cd = new Aas.ConceptDescription(idCd, idShort: "ConceptDescription");
        var asset = new Aas.AssetInformation(Aas.AssetKind.Instance, globalAssetId: idOther);
        var aas = new Aas.AssetAdministrationShell("https://example.com/rendertest/aas", asset,
            idShort: "AAS", submodels: new() { modelRef(idSm) });

        var pages = smes.Select(sme => (sme.IdShort!, (object)sme)).ToList();
        pages.Add(("OperationVariable", opVar));
        pages.Add(("ConceptDescription", cd));
        pages.Add(("Submodel", sm));
        pages.Add(("AAS", aas));
        pages.Add(("AssetInformation", asset));
        return (new Aas.Environment(
            new List<Aas.IAssetAdministrationShell>() { aas },
            new List<Aas.ISubmodel>() { sm },
            new List<Aas.IConceptDescription>() { cd }), pages);
    }
}
