/*
Copyright (c) 2018-2023 Festo SE & Co. KG <https://www.festo.com/net/de_de/Forms/web/contact_international>
Author: Michael Hoffmeister

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/

using AasxCompatibilityModels;
using AasxIntegrationBase;
using AasxIntegrationBase.AdminShellEvents;
using AdminShellNS;
using AnyUi;
using Extensions;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Aas = AasCore.Aas3_1;
using Samm = AasCore.Samm2_2_0;

namespace AasxPackageLogic
{
    /// <summary>
    /// This class extends the basic helper functionalities of DispEditHelper by providing modules for display/
    /// editing disting modules of the GUI, such as the different (re-usable) Interfaces of the AAS entities
    /// </summary>
    public class DispEditHelperMiniModules : DispEditHelperCopyPaste
    {
        //
        // Inject a number of functions bigger than basics but smaller than modules
        //
        // In particular, some helper for lists of Qualifiers, IdentifierKeyValuePairs, Extensions
        // are provided.
        // Note: In theorey, these 3 functions have VERY SIMILARY structure, but are not unified to
        //       a generic one (yet), as the ratio between UI/glue logic and business logic per function
        //       is quite high.
        //

        //
        // Qualifiers
        //

        private bool PasteQualifierTextIntoExisting(
            string jsonInput,
            Aas.IQualifier qCurr)
        {
            var qIn = AdminShellSerializationHelper.DeserializeAdaptiveFromJSON<Aas.Qualifier>(jsonInput);
            if (qCurr != null && qIn != null)
            {
                qCurr.Type = qIn.Type;
                qCurr.Value = qIn.Value;
                qCurr.ValueType = qIn.ValueType;
                if (qIn.ValueId != null)
                    qCurr.ValueId = qIn.ValueId;
                if (qIn.SemanticId != null)
                    qCurr.SemanticId = qIn.SemanticId;
                Log.Singleton.Info("Qualifier data taken from clipboard.");
                return true;
            }
            return false;
        }

        // ReSharper Disable once ClassNeverInstantiated.Global

        public class QualifierPreset
        {
            public string name = "";
            public List<string> upgradeFrom;
            public Aas.Qualifier qualifier = new Aas.Qualifier("", Aas.DataTypeDefXsd.String);
        }

        public List<QualifierPreset> ReadQualiferPresets(string pfn)
        {
            // access options
            if (pfn == null || !System.IO.File.Exists(pfn))
                return null;

            // read file contents
            var init = System.IO.File.ReadAllText(pfn);

            // special read
            JsonTextReader reader = new JsonTextReader(new StringReader(init));
            JsonSerializer serializer = new JsonSerializer();
            serializer.Converters.Add(new AdminShellConverters.AdaptiveAasIClassConverter(
                AdminShellConverters.AdaptiveAasIClassConverter.ConversionMode.AasCore));
            var presets = serializer.Deserialize<List<QualifierPreset>>(reader);

            // give back
            return presets;
        }

        public QualifierPreset FindQualiferInPresets(List<QualifierPreset> presets, string name)
        {
            // access
            if (presets == null || name == null)
                return null;

            // iterate
            foreach (var qp in presets)
                if (true == qp.qualifier?.Type?.Trim().Equals(
                    name.Trim(), StringComparison.InvariantCultureIgnoreCase))
                    return qp;

            // :-( no 
            return null;
        }

        public void QualiferUpgradeReferable(List<QualifierPreset> presets, IReferable rf)
        {
            // access
            if (presets == null || rf == null)
                return;
            if (!(rf is IQualifiable qlf && qlf.Qualifiers != null))
                return;

            // over presets
            foreach (var prs in presets)
            {
                // find old updgrade type in list of Qualifiers of Referable
                if (prs.upgradeFrom == null)
                    continue;

                // cross match
                List<IQualifier> toReplace = new List<IQualifier>();
                foreach (var uf in prs.upgradeFrom)
                    foreach (var q in qlf.Qualifiers)
                        if (uf != null && uf.Trim().Equals(
                            q?.Type?.Trim(), StringComparison.InvariantCultureIgnoreCase))
                            toReplace.Add(q);

                // execute replace
                foreach (var tr in toReplace)
                {
                    qlf.Qualifiers.Remove(tr);
                    var nq = prs.qualifier.Copy();
                    nq.Value = tr.Value;
                    nq.ValueId = tr.ValueId;
                    qlf.Qualifiers.Add(nq);
                }
            }
        }

        public void QualifierHelper(
            AnyUiStackPanel stack, ModifyRepo repo,
            List<Aas.IQualifier> qualifiers,
            Action setQualifiersNull = null,
            Aas.IReferable relatedReferable = null,
            AasxMenu superMenu = null,
            StylePack stylePack = null,
            // CLAUDE
            AnyUiStackPanel entryStack = null)
            // *D* KeyLabelHandling keyHandling = KeyLabelHandling.FirstColumn)
        {
            // access
            if (qualifiers == null)
                return;

            if (editMode)
            {
                // some hints
                this.AddHintBubble(
                    stack, hintMode,
                    new[] {
                        new HintCheck(
                            () => qualifiers?.IsValid() != true,
                            "According to the specification, an existing list of elements shall contain " +
                            "at least one element and for each element all mandatory fields shall be " +
                            "not empty.")
                    });

                // let the user control the number of references
                AddActionPanel(
                    stack, "Qualifier entities:",
                    repo: repo,
                    superMenu: superMenu,
                    stylePack: stylePack?.With(buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Both)), // CLAUDE
                    // *D* keyHandling: keyHandling,
                    // *D* buttonOverStyle: LayoutHints.StyleButtonStandard,
                    ticketMenu: new AasxMenu()
                        .AddAction("qualifier-blank", "Add blank",
                            icon: IconPool.Add, help: "Adds an empty qualifier.")
                        .AddAction("qualifier-preset", "Add preset",
                            icon: IconPool.AddPreset, help: "Adds an qualifier given from the list of presets.")
                        .AddAction("qualifier-clipboard", "Add from clipboard",
                            icon: IconPool.Paste, help: "Adds an qualifier from parsed clipboard data (JSON).")
                        .AddAction("qualifier-del", "Delete last",
                            icon: IconPool.Delete, help: "Deletes last qualifier in the list."),
                    ticketActionAsync: async (buttonNdx, ticket) =>
                    {
                        if (buttonNdx == 0)
                        {
                            qualifiers.Add(new Aas.Qualifier("", Aas.DataTypeDefXsd.String));
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        }

                        if (buttonNdx == 1)
                        {
                            var pfn = Options.Curr.QualifiersFile;
                            try
                            {
                                // read
                                var presets = ReadQualiferPresets(pfn);
                                if (presets == null)
                                {
                                    Log.Singleton.Error(
                                        $"JSON file for Qualifier presets not defined nor existing ({pfn}).");
                                    return new AnyUiLambdaActionNone();
                                }

                                // define dialogue and map presets into dialogue items
                                var uc = new AnyUiDialogueDataSelectFromList();
                                uc.ListOfItems = new AnyUiDialogueListItemList(presets.Select((pr)
                                        => new AnyUiDialogueListItem() { Text = pr.name, Tag = pr }));

                                // perform dialogue
                                await context.StartFlyoverModalAsync(uc);
                                if (uc.Result && uc.ResultItem?.Tag is QualifierPreset preset
                                    && preset.qualifier != null)
                                {
                                    // if qualifiers is actually containing only one
                                    // "blank" qualifier, replace this
                                    if (qualifiers.IsOneBlank())
                                        qualifiers.RemoveAt(0);

                                    qualifiers.Add(preset.qualifier);
                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Singleton.Error(
                                    ex, $"While show Qualifier presets ({pfn})");
                            }
                        }

                        if (buttonNdx == 2)
                        {
                            try
                            {
                                var qNew = new Aas.Qualifier("", Aas.DataTypeDefXsd.String);
                                var jsonInput = (await context.ClipboardGetAsync())?.Text;
                                if (jsonInput?.HasContent() == true)
                                {
                                    if (PasteQualifierTextIntoExisting(jsonInput, qNew))
                                    {
                                        qualifiers.Add(qNew);
                                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                    }
                                }
                                else
                                {
                                    Log.Singleton.Error("Nothing found in the clipboard! Aborting.");
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Singleton.Error(ex, "while accessing Qualifier data in clipboard");
                            }
                        }

                        if (buttonNdx == 3)
                        {
                            if (qualifiers.Count > 0)
                                qualifiers.RemoveAt(qualifiers.Count - 1);
                            if (qualifiers.Count < 1)
                                setQualifiersNull?.Invoke();
                        }

                        return new AnyUiLambdaActionRedrawEntity();
                    });
            }

            for (int i = 0; i < qualifiers.Count; i++)
            {
                var qual = qualifiers[i];
                // CLAUDE
                var substack = HasCards(stylePack) ? (entryStack ?? stack) : AddSubStackPanel(stack, "", 
                        minWidthFirstCol: (stylePack?.HasKeyColumn() == false) ? 0 : GetWidth(FirstColumnWidth.Small));

                int storedI = i;
                // *D* var childStack = AddBorderedGroupForIdtaSpec(substack, keyHandling,
                var childStack = AddCard(substack, CardKind.Content,
                    $"Qualifier {1 + i}" + (qual.Type?.HasContent() == true
                        ? ": " + AdminShellUtil.ShortenWithEllipses(qual.Type, 30) : ""),
                    AasxPredefinedConcepts.IdtaSpecs.Part.Part1,
                    AasxPredefinedConcepts.IdtaSpecs.Concept.Qualifier,
                    // *D* LayoutHints.StyleHeadline2,
                    // *D* "Set of attributes towards this single Qualifier.", LayoutHints.StyleHeadlineHints,
                    // *D* borderStyle: LayoutHints.StyleBorderedBox2,
                    HasCards(stylePack) ? null : "Set of attributes towards this single Qualifier.",
                    headingStyle: LayoutHints.StyleHeadline2,
                    stylePack: stylePack,
                    // *D* buttonOverStyle: LayoutHints.StyleButtonBorderBoxTop.Modify(preference: AnyUiButtonPreference.Image),
                    auxContextButtonHeader: new AnyUiButtonHeader(IconPool.MoreVert, "More",
                        "More options in context menu."),
                    auxContextMenuHeaders: new AnyUiContextMenuHeaderList(new[] {
                        new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete"),
                        new AnyUiContextMenuHeaderIconSource(1, IconPool.MoveUp, "Move Up"),
                        new AnyUiContextMenuHeaderIconSource(2, IconPool.MoveDown, "Move Down"),
                        new AnyUiContextMenuHeaderIconSource(3, IconPool.CopyToClipboard, "Copy to clipboard"),
                        new AnyUiContextMenuHeaderIconSource(4, IconPool.Paste, "Paste from clipboard"),
                    }),
                    auxContextLambdaAsync: async (o) =>
                    {
                        var action = false;

                        if (o is int ti)
                            switch (ti)
                            {
                                case 0:
                                    qualifiers.Remove(qual);
                                    if (qualifiers.Count < 1)
                                    {
                                        qualifiers = null;
                                        setQualifiersNull?.Invoke();
                                    }
                                    action = true;
                                    break;
                                case 1:
                                    var resu = this.MoveElementInListUpwards<Aas.IQualifier>(
                                        qualifiers, qualifiers[storedI]);
                                    if (resu > -1)
                                    {
                                        action = true;
                                    }
                                    break;
                                case 2:
                                    var resd = this.MoveElementInListDownwards<Aas.IQualifier>(
                                        qualifiers, qualifiers[storedI]);
                                    if (resd > -1)
                                    {
                                        action = true;
                                    }
                                    break;
                                case 3:
                                    var jsonStr = Aas.Jsonization.Serialize.ToJsonObject(qualifiers[storedI])
                                            .ToJsonString(new System.Text.Json.JsonSerializerOptions()
                                            {
                                                WriteIndented = true
                                            });

                                    await context.ClipboardSetAsync(new AnyUiClipboardData(jsonStr));
                                    Log.Singleton.Info("Qualified serialized to clipboard.");
                                    break;
                                case 4:
                                    try
                                    {
                                        var jsonInput = (await context.ClipboardGetAsync())?.Text;
                                        if (jsonInput?.HasContent() == true)
                                        {
                                            action = PasteQualifierTextIntoExisting(jsonInput, qualifiers[storedI]);
                                            if (action)
                                                Log.Singleton.Info("Qualifier taken from clipboard.");
                                        }
                                        else
                                        {
                                            Log.Singleton.Error("Nothing found in the clipboard! Aborting.");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        Log.Singleton.Error(ex, "while accessing Qualifier data in clipboard");
                                    }
                                    break;

                            }

                        if (action)
                        {
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionRedrawEntity();
                        }
                        return new AnyUiLambdaActionNone();
                    });

                if (false) // WPF?
                {
                    childStack.Margin = new AnyUiThickness(2, 2, 2, 2);
                    childStack.Padding = new AnyUiThickness(5, 0, 5, 0);
                }

                //
                // Qualifier members
                //

                // Kind

                if (this.SafeguardAccess(
                    childStack, repo, qual.Kind, "kind:", // *D* keyHandling: keyHandling,
                    stylePack: stylePack?.With(buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Both)), // CLAUDE
                    actionStr: "Add kind attribute",
                    helpText: "Control if the qualifier information is towards the single value or the concept.",
                    actionAsync: async (v) =>
                    {
                        await Task.Yield();
                        qual.Kind = Aas.QualifierKind.ConceptQualifier;
                        return new AnyUiLambdaActionRedrawEntity();
                    }
                    ))
                {
                    AddKeyValue(
                        childStack, "kind", Aas.Stringification.ToString(qual.Kind), null, repo,
                        containingObject: qual,
                        stylePack: stylePack,
                        // *D* keyHandling: keyHandling,
                        // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                        bodyMargin: LayoutHints.BodyMarginOrdLarge,
                        setValueAsync: async (v) =>
                        {
                            await Task.Yield();
                            qual.Kind = Aas.Stringification.QualifierKindFromString((string)v);
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionNone();
                        },
                        comboBoxItems: Enum.GetNames(typeof(Aas.QualifierKind)),
                        keyVertCenter: true);
                }

                // SemanticId
                if (SafeguardAccess(
                    childStack, repo,
                    lambdaIsNone: () => qual.SemanticId == null || qual.SemanticId.IsEmpty(),
                    key: "semanticId:",
                    stylePack: stylePack?.With(buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Both)), // CLAUDE
                    // *D* keyHandling: keyHandling,
                    actionStr: "Add semanticId",
                    helpText: "Add worldwide unique sementic ID to the Qualifier.",
                    actionAsync: async (v) =>
                    {
                        await Task.Yield();
                        qual.SemanticId = Options.Curr.GetDefaultEmptyReference();
                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        return new AnyUiLambdaActionRedrawEntity();
                    }))
                {
                    AddKeyReference(
                            childStack, "semanticId",
                            qual.SemanticId, () => qual.SemanticId = null,
                            repo,
                            packages, PackageCentral.PackageCentral.Selector.MainAuxFileRepo,
                            firstColumnWidth: FirstColumnWidth.No,
                            addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing
                                       | AddKeyListKeys_Button.Eclass | AddKeyListKeys_Button.Known,
                            highlightButton: AddKeyListKeys_Button.Existing,
                            addExistingEntities: "All",
                            showRefSemId: false,
                            relatedReferable: relatedReferable,
                            stylePack: HasCards(stylePack) ? StyleForReference(stylePack) : stylePack, // CLAUDE
                            // *D* keyHandling: keyHandling,
                            // *D* buttonOverStyleHi: LayoutHints.StyleButtonAction,
                            // *D* buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                            // *D* buttonPreferenceLo: AnyUiButtonPreference.Image,
                            // *D* keyStyleLeft: LayoutHints.StyleLeftKey,
                            // *D* keyStyleAbove: LayoutHints.StyleHeadingItems,
                            // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                            // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                            bodyMargin: LayoutHints.BodyMarginOrdLarge,
                            auxContextHeader: new AnyUiContextMenuHeaderList(new[] {
                                new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete semanticId"),
                            }),
                            auxContextLambda: (i) =>
                            {
                                if (i == 0)
                                {
                                    qual.SemanticId = null;
                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                    return new AnyUiLambdaActionRedrawEntity();
                                }
                                return new AnyUiLambdaActionNone();
                            });
                }


                // Type

                AddHintBubble(
                    childStack, hintMode,
                    new[] {
                        new HintCheck(
                            () => {
                                return (qual.Type == null || qual.Type.Trim() == "");
                            },
                            "Type string specification shall be given!")
                    });

                AddKeyValue(
                    childStack, "type", qual.Type, null, repo,
                    containingObject: qual,
                    keyVertCenter: true,
                    stylePack: stylePack,
                    // *D* keyHandling: keyHandling,
                    // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                    bodyMargin: LayoutHints.BodyMarginOrdOrd,
                    setValueAsync: async (v) =>
                    {
                        await Task.Yield();
                        qual.Type = v as string;
                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        return new AnyUiLambdaActionNone();
                    });

                // ValueType

                AddKeyValue(
                    childStack, "valueType", Aas.Stringification.ToString(qual.ValueType), null, repo,
                    containingObject: qual,
                    keyVertCenter: true,
                    comboBoxIsEditable: editMode,
                    comboBoxItems: ExtendStringification.DataTypeXsdToStringArray().ToArray(),
                    comboBoxMinWidth: 190,
                    stylePack: stylePack,
                    // *D* keyHandling: keyHandling,
                    // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                    bodyMargin: LayoutHints.BodyMarginOrdOrd,
                    setValueAsync: async (v) =>
                    {
                        await Task.Yield();
                        var vt = Aas.Stringification.DataTypeDefXsdFromString((string)v);
                        if (vt.HasValue)
                            qual.ValueType = vt.Value;
                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        return new AnyUiLambdaActionNone();
                    });

                // Value

                AddKeyValue(
                    childStack, "value", qual.Value, null, repo,
                    containingObject: qual,
                    setValueAsync: async (v) =>
                    {
                        await Task.Yield();
                        qual.Value = v as string;
                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        return new AnyUiLambdaActionNone();
                    },
                    keyVertCenter: true,
                    limitToOneRowForNoEdit: true,
                    stylePack: stylePack?.ModifyButtonOverStyle((os) => os.Modify(preference: AnyUiButtonPreference.Image)), // CLAUDE
                    // *D* keyHandling: keyHandling,
                    // *D* buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Image),
                    // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                    bodyMargin: LayoutHints.BodyMarginOrdLarge,
                    auxButtons: new AnyUiButtonHeaderList(new[]
                    {
                        new AnyUiButtonHeader(IconPool.MultiLineEdit, "Edit multiline", "Edit in multiline editor")
                    }),
                    auxButtonLambdaAsync: async (buttonNdx) =>
                    {
                        if (buttonNdx == 0)
                        {
                            var qInfo = (qual.Type.HasContent() ? qual.Type : "<no type given>");
                            var uc = new AnyUiDialogueDataTextEditor(
                                caption: $"Edit Extension '{qInfo}'",
                                mimeType: Aas.Stringification.ToString(qual.ValueType),
                                text: qual.Value);
                            if (await context.StartFlyoverModalAsync(uc))
                            {
                                qual.Value = uc.Text;
                                this.AddDiaryEntry(relatedReferable, new DiaryEntryUpdateValue());
                                return new AnyUiLambdaActionRedrawEntity();
                            }
                        }
                        return new AnyUiLambdaActionNone();
                    });

                // ValueId

                if (SafeguardAccess(
                        childStack, repo, qual.ValueId, "valueId:", // *D* keyHandling: keyHandling,
                        stylePack: stylePack?.With(buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Both)), // CLAUDE
                        actionStr: "Add value ID",
                        helpText: "Add a worldwide unique ID to the value given by the Qualifier.",
                        actionAsync: async (v) =>
                        {
                            await Task.Yield();
                            qual.ValueId = Options.Curr.GetDefaultEmptyReference();
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionRedrawEntity();
                        }))
                {
                    AddKeyReference(childStack, "valueId",
                        qual.ValueId, () => qual.ValueId = null,
                        repo,
                        packages, PackageCentral.PackageCentral.Selector.MainAuxFileRepo,
                        addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing
                                   | AddKeyListKeys_Button.Eclass | AddKeyListKeys_Button.Known,
                        highlightButton: AddKeyListKeys_Button.Existing,
                        addExistingEntities: "All",
                        showRefSemId: false,
                        relatedReferable: relatedReferable,
                        stylePack: HasCards(stylePack) ? StyleForReference(stylePack) : stylePack?.With( // CLAUDE
                            buttonOverStyleHi: LayoutHints.StyleButtonAction.Modify(preference: AnyUiButtonPreference.Image),
                            buttonOverStyleLo: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Image),
                            buttonPreferenceLo: AnyUiButtonPreference.Image),
                        // *D* keyHandling: keyHandling,
                        // *D* buttonOverStyleHi: LayoutHints.StyleButtonAction.Modify(preference: AnyUiButtonPreference.Image),
                        // *D* buttonOverStyleLo: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Image),
                        // *D* buttonPreferenceLo: AnyUiButtonPreference.Image,
                        // *D* keyStyleLeft: LayoutHints.StyleLeftKey,
                        // *D* keyStyleAbove: LayoutHints.StyleHeadingItems,
                        // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                        // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                        bodyMargin: LayoutHints.BodyMarginLargeLarge,
                        auxContextHeader: new AnyUiContextMenuHeaderList(new[] {
                            new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete valueId"),
                        }),
                        auxContextLambda: (i) =>
                        {
                            if (i == 0)
                            {
                                qual.ValueId = null;
                                this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                return new AnyUiLambdaActionRedrawEntity();
                            }
                            return new AnyUiLambdaActionNone();
                        });
                }
            }
        }

        //
        // Key Value Pairs
        //

        private bool PasteIKVPTextIntoExisting(
            string jsonInput,
            Aas.ISpecificAssetId qCurr)
        {
            var qIn = JsonConvert.DeserializeObject<Aas.SpecificAssetId>(jsonInput);
            if (qCurr != null && qIn != null)
            {
                qCurr.Name = qIn.Name;
                qCurr.Value = qIn.Value;
                if (qIn.ExternalSubjectId != null)
                    qCurr.ExternalSubjectId = qIn.ExternalSubjectId;
                if (qIn.SemanticId != null)
                    qCurr.SemanticId = qIn.SemanticId;
                Log.Singleton.Info("SpecificAssetId data taken from clipboard.");
                return true;
            }
            return false;
        }

        // ReSharper Disable once ClassNeverInstantiated.Global

        /// <summary>
        /// This class defines the JSON format for presets.
        /// </summary>
        public class IdentifierKeyValuePairPreset
        {
            public string name = "";
            public Aas.SpecificAssetId pair = new("", "", null);
        }

        public void SpecificAssetIdSingleItemHelper(
            AnyUiStackPanel substack, ModifyRepo repo,
            Aas.ISpecificAssetId pair,
            Aas.IReferable relatedReferable = null,
            StylePack stylePack = null)
        {
            // access
            if (substack == null || pair == null)
                return;

            // semanticId

            AddHintBubble(
                substack, hintMode,
                new[] {
                        new HintCheck(
                            () => pair.SemanticId?.IsValid() != true,
                            "Check, if a semanticId can be given in addition the key!",
                            severityLevel: HintCheck.Severity.Notice)
                });
            if (SafeguardAccess(
                    substack, repo, pair.SemanticId, "semanticId:", "Create w/ default!",
                    stylePack: stylePack,
                    actionAsync: async (v) =>
                    {
                        await Task.Yield();
                        pair.SemanticId = Options.Curr.GetDefaultEmptyReference();
                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        return new AnyUiLambdaActionRedrawEntity();
                    }))
            {
                AddKeyReference(
                    substack, "semanticId",
                    pair.SemanticId, () => pair.SemanticId = null,
                    repo,
                    packages, PackageCentral.PackageCentral.Selector.MainAuxFileRepo,
                    addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing
                                       | AddKeyListKeys_Button.Eclass | AddKeyListKeys_Button.Known,
                    highlightButton: AddKeyListKeys_Button.Existing,
                    addExistingEntities: "All",
                    showRefSemId: false,
                    relatedReferable: relatedReferable,
                    // CLAUDE
                    stylePack: stylePack?.With(
                        buttonOverStyleHi: LayoutHints.StyleButtonAction,
                        buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                        buttonPreferenceLo: AnyUiButtonPreference.Image));
            }

            // Name

            AddHintBubble(
                substack, hintMode,
                new[] {
                        new HintCheck(
                            () => !pair.Name.HasContent(),
                            "A key string specification shall be given!")
                });
            AddKeyValueExRef(
                substack, "name", pair, pair.Name, null, repo,
                async (v) =>
                {
                    await Task.Yield();
                    pair.Name = v as string;
                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                    return new AnyUiLambdaActionNone();
                },
                // CLAUDE
                stylePack: stylePack);

            // Value

            AddKeyValueExRef(
                substack, "value", pair, pair.Value, null, repo,
                async (v) =>
                {
                    await Task.Yield();
                    pair.Value = v as string;
                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                    return new AnyUiLambdaActionNone();
                },
                // CLAUDE
                stylePack: stylePack);

            if (SafeguardAccess(
                    substack, repo, pair.ExternalSubjectId, "externalSubjectId:", "Create data element!",
                    stylePack: stylePack,
                    actionAsync: async (v) =>
                    {
                        await Task.Yield();
                        pair.ExternalSubjectId = new Aas.Reference(Aas.ReferenceTypes.ExternalReference, new List<Aas.IKey>());
                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        return new AnyUiLambdaActionRedrawEntity();
                    }))
            {
                AddKeyReference(substack, "externalSubjectId",
                    pair.ExternalSubjectId, () => pair.ExternalSubjectId = null,
                    repo,
                    packages, PackageCentral.PackageCentral.Selector.MainAuxFileRepo,
                    addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing
                               | AddKeyListKeys_Button.Known,
                    highlightButton: AddKeyListKeys_Button.Blank,
                    addExistingEntities: "All", 
                    showRefSemId: false,
                    relatedReferable: relatedReferable,
                    // CLAUDE
                    stylePack: stylePack?.With(
                        buttonOverStyleHi: LayoutHints.StyleButtonAction,
                        buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                        buttonPreferenceLo: AnyUiButtonPreference.Image));
            }

        }

        public void SpecificAssetIdHelper(
            AnyUiStackPanel stack, ModifyRepo repo,
            List<Aas.ISpecificAssetId> pairs,
            string key = "IdentifierKeyValuePairs",
            Aas.IReferable relatedReferable = null,
            bool constrainToOne = false,
            // CLAUDE
            StylePack stylePack = null)
        {
            if (editMode)
            {
                // let the user control the number of references
                AddActionPanel(
                    stack, $"{key}:",
                    new[] { "Add blank", "Add preset", "Add from clipboard", "Delete last" },
                    repo,
                    actionAsync: async (buttonNdx) =>
                    {
                        if (buttonNdx == 0 && (!constrainToOne || pairs.Count < 1))
                        {
                            pairs.Add(new Aas.SpecificAssetId("", "", null));
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        }

                        if (buttonNdx == 1 && (!constrainToOne || pairs.Count < 1))
                        {
                            var pfn = Options.Curr.IdentifierKeyValuePairsFile;
                            if (pfn == null || !System.IO.File.Exists(pfn))
                            {
                                Log.Singleton.Error(
                                    $"JSON file for SpecificAssetId presets not defined nor existing ({pfn}).");
                                return new AnyUiLambdaActionNone();
                            }
                            try
                            {
                                // read file contents
                                var init = System.IO.File.ReadAllText(pfn);
                                var presets = JsonConvert.DeserializeObject<List<IdentifierKeyValuePairPreset>>(init);

                                // define dialogue and map presets into dialogue items
                                var uc = new AnyUiDialogueDataSelectFromList();
                                uc.ListOfItems = new AnyUiDialogueListItemList(presets.Select((pr)
                                        => new AnyUiDialogueListItem() { Text = pr.name, Tag = pr }));

                                // perform dialogue
                                await context.StartFlyoverModalAsync(uc);
                                if (uc.Result && uc.ResultItem?.Tag is IdentifierKeyValuePairPreset preset
                                    && preset.pair != null)
                                {
                                    pairs.Add(preset.pair);
                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Singleton.Error(
                                    ex, $"While show SpecificAssetId presets ({pfn})");
                            }
                        }

                        if (buttonNdx == 2 && (!constrainToOne || pairs.Count < 1))
                        {
                            try
                            {
                                var pNew = new Aas.SpecificAssetId("", "", null);
                                var jsonInput = ( await context.ClipboardGetAsync())?.Text;
                                if (jsonInput?.HasContent() == true)
                                {
                                    if (PasteIKVPTextIntoExisting(jsonInput, pNew))
                                    {
                                        pairs.Add(pNew);
                                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                    }
                                }
                                else
                                {
                                    Log.Singleton.Error("Nothing found in the clipboard! Aborting.");
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Singleton.Error(ex, "while accessing SpecificAssetId data in clipboard");
                            }
                        }

                        if (buttonNdx == 3 && pairs.Count > 0)
                            pairs.RemoveAt(pairs.Count - 1);

                        return new AnyUiLambdaActionRedrawEntity();
                    },
                    // CLAUDE
                    stylePack: stylePack);
            }

            for (int i = 0; i < pairs.Count; i++)
            {
                var pair = pairs[i];
                var substack = AddSubStackPanel(stack, "  ", GetWidth(FirstColumnWidth.Small));

                int storedI = i;
                AddGroup(
                    substack, $"Element {1 + i}: {AdminShellUtil.ShortenWithEllipses(pairs[storedI].Name, 30)}",
                    levelColors.SubSubSection.Bg, levelColors.SubSubSection.Fg, requestContextMenu: repo != null,
                    contextMenuText: "\u22ee",
                    menuHeaders: new AnyUiContextMenuHeaderList(new[] {
                        new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete"),
                        new AnyUiContextMenuHeaderIconSource(1, IconPool.MoveUp, "Move Up"),
                        new AnyUiContextMenuHeaderIconSource(2, IconPool.MoveDown, "Move Down"),
                        new AnyUiContextMenuHeaderIconSource(3, IconPool.CopyToClipboard, "Copy to clipboard"),
                        new AnyUiContextMenuHeaderIconSource(4, IconPool.Paste, "Paste from clipboard"),
                    }),
                    menuItemLambdaAsync: async (o) =>
                    {
                        var action = false;

                        if (o is int ti)
                            switch (ti)
                            {
                                case 0:
                                    pairs.Remove(pair);
                                    action = true;
                                    break;
                                case 1:
                                    var resu = this.MoveElementInListUpwards<Aas.ISpecificAssetId>(
                                        pairs, pairs[storedI]);
                                    if (resu > -1)
                                    {
                                        action = true;
                                    }
                                    break;
                                case 2:
                                    var resd = this.MoveElementInListDownwards<Aas.ISpecificAssetId>(
                                        pairs, pairs[storedI]);
                                    if (resd > -1)
                                    {
                                        action = true;
                                    }
                                    break;
                                case 3:
                                    var jsonStr = JsonConvert.SerializeObject(pairs[storedI], Formatting.Indented);
                                    await context.ClipboardSetAsync(new AnyUiClipboardData(jsonStr));
                                    Log.Singleton.Info("SpecificAssetId serialized to clipboard.");
                                    break;
                                case 4:
                                    try
                                    {
                                        var jsonInput = (await context.ClipboardGetAsync())?.Text;
                                        if (jsonInput?.HasContent() == true)
                                        {
                                            action = PasteIKVPTextIntoExisting(jsonInput, pairs[storedI]);
                                        }
                                        else
                                        {
                                            Log.Singleton.Error("Nothing found in the clipboard! Aborting.");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        Log.Singleton.Error(ex,
                                            "while accessing SpecificAssetId data in clipboard");
                                    }
                                    break;

                            }

                        if (action)
                        {
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionRedrawEntity();
                        }
                        return new AnyUiLambdaActionNone();
                    },
                    margin: new AnyUiThickness(2, 2, 2, 2),
                    padding: new AnyUiThickness(5, 0, 5, 0));

                // extra function for single pair, because of special cases (sigh!)
                SpecificAssetIdSingleItemHelper(substack, repo, pair, relatedReferable,
                    // CLAUDE
                    stylePack: stylePack);
            }

        }

        //
        // Extensions
        //

        private bool PasteExtensionTextIntoExisting(
            string jsonInput,
            Aas.IExtension qCurr)
        {
            var qIn = AdminShellSerializationHelper.DeserializeAdaptiveFromJSON<Aas.Extension>(jsonInput);
            if (qCurr != null && qIn != null)
            {
                qCurr.Name = qIn.Name;
                qCurr.ValueType = qIn.ValueType;
                qCurr.Value = qIn.Value;
                if (qIn.RefersTo != null)
                    qCurr.RefersTo = qIn.RefersTo;
                if (qIn.SemanticId != null)
                    qCurr.SemanticId = qIn.SemanticId;
                Log.Singleton.Info("Extension data taken from clipboard.");
                return true;
            }
            return false;
        }

        // ReSharper Disable once ClassNeverInstantiated.Global
        public class ExtensionPreset
        {
            public string name = "";
            public Aas.Extension extension = new Aas.Extension("");
        }

        // ReSharper Disable once ClassNeverInstantiated.Global
        public class DataSpecPreset
        {
            public string name = "";
            public string value = "";
        }

        public void ExtensionHelper(
            AnyUiStackPanel stack, ModifyRepo repo,
            List<Aas.IExtension> extensions,
            Action<List<Aas.IExtension>> setOutput,
            Aas.IReferable relatedReferable = null,
            AasxMenu superMenu = null,
            StylePack stylePack = null,
            // CLAUDE
            AnyUiStackPanel entryStack = null)
            // *D* KeyLabelHandling keyHandling = KeyLabelHandling.FirstColumn)
        {
            // access
            if (extensions == null)
                return;

            // header
            if (editMode)
            {
                // some hints
                this.AddHintBubble(
                stack, hintMode,
                new[] {
                    new HintCheck(
                        () => extensions?.IsValid() != true,
                        "According to the specification, an existing list of elements shall contain " +
                        "at least one element and for each element all mandatory fields shall be " +
                        "not empty.")
                });

#if DOUBLE_IMPLEMENTED
                // let the user control the number of elements
                AddActionPanel(
                    stack, "Extension entities:",
                    repo: repo,
                    superMenu: superMenu,
                    // CLAUDE
                    stylePack: stylePack,
                    // *D* keyHandling: keyHandling,
                    // *D* buttonOverStyle: LayoutHints.StyleButtonStandard,
                    ticketMenu: new AasxMenu()
                        .AddAction("extension-blank", "Add blank",
                            icon: IconPool.Add,
                            help: "Adds an empty extension.")
                        .AddAction("extension-preset", "Add preset",
                            icon: IconPool.AddPreset,
                            help: "Adds an extension given from the list of presets.")
                        .AddAction("extension-clipboard", "Add from clipboard",
                            icon: IconPool.Paste,
                            help: "Adds an extension from parsed clipboard data (JSON).")
                        .AddAction("extension-del", "Delete last",
                            icon: IconPool.Delete,
                            help: "Deletes last extension in the list."),
                    ticketActionAsync: async (buttonNdx, ticket) =>
                    {
                        if (buttonNdx == 0)
                        {
                            extensions.Add(new Aas.Extension(""));
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        }

                        if (buttonNdx == 1)
                        {
                            var pfn = Options.Curr.ExtensionsPresetFile;
                            if (pfn == null || !System.IO.File.Exists(pfn))
                            {
                                Log.Singleton.Error(
                                    $"JSON file for IReferable.extension presets not defined nor existing ({pfn}).");
                                return new AnyUiLambdaActionNone();
                            }
                            try
                            {
                                // read file contents
                                var init = System.IO.File.ReadAllText(pfn);

                                // TODO (MIHO, 2024-01-024): refactor this                                
                                JsonTextReader reader = new JsonTextReader(new StringReader(init));
                                JsonSerializer serializer = new JsonSerializer();
                                serializer.Converters.Add(new AdminShellConverters.AdaptiveAasIClassConverter(
                                    AdminShellConverters.AdaptiveAasIClassConverter.ConversionMode.AasCore));
                                var presets = serializer.Deserialize<List<ExtensionPreset>>(reader);

                                // define dialogue and map presets into dialogue items
                                var uc = new AnyUiDialogueDataSelectFromList();
                                uc.ListOfItems = new AnyUiDialogueListItemList(presets.Select((pr)
                                        => new AnyUiDialogueListItem() { Text = pr.name, Tag = pr }));

                                // perform dialogue
                                await context.StartFlyoverModalAsync(uc);
                                if (uc.Result && uc.ResultItem?.Tag is ExtensionPreset preset
                                    && preset.extension != null)
                                {
                                    // if extensions is actually containing only one
                                    // "blank" extension, replace this
                                    if (extensions.IsOneBlank())
                                        extensions.RemoveAt(0);

                                    extensions.Add(preset.extension);
                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Singleton.Error(
                                    ex, $"While show Extension presets ({pfn})");
                            }
                        }

                        if (buttonNdx == 2)
                        {
                            try
                            {
                                var eNew = new Aas.Extension("");
                                var jsonInput = (await context.ClipboardGetAsync())?.Text;
                                if (PasteExtensionTextIntoExisting(jsonInput, eNew))
                                {
                                    extensions.Add(eNew);
                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                }
                            }
                            catch (Exception ex)
                            {
                                Log.Singleton.Error(ex, "while accessing Extension data in clipboard");
                            }
                        }

                        if (buttonNdx == 3)
                        {
                            if (extensions.Count > 0)
                                extensions.RemoveAt(extensions.Count - 1);
                            if (extensions.Count < 1)
                                setOutput?.Invoke(null);
                        }

                        return new AnyUiLambdaActionRedrawEntity();
                    });
#endif
            }

            for (int i = 0; i < extensions.Count; i++)
            {
                var extension = extensions[i];

                // var substack = AddSubStackPanel(stack, "  ", minWidthFirstCol: GetWidth(FirstColumnWidth.Small));
                int storedI = i;
                // *D* var substack = AddBorderedGroupForIdtaSpec(stack, keyHandling,
                // CLAUDE
                var substack = AddCard(entryStack ?? stack, CardKind.Content,
                    $"Extension {1 + i}: {AdminShellUtil.ShortenWithEllipses(extension.Name, 30)}",
                    AasxPredefinedConcepts.IdtaSpecs.Part.Part1,
                    AasxPredefinedConcepts.IdtaSpecs.Concept.HasExtensions,
                    // *D* LayoutHints.StyleHeadlineAboveHints,
                    // *D* "Single extention attributes data.", LayoutHints.StyleHeadlineHints,
                    // *D* hintMode: true,
                    // *D* borderStyle: LayoutHints.StyleBorderedBox2,
                    HasCards(stylePack) ? null : "Single extention attributes data.",
                    stylePack: stylePack,
                    // *D* buttonOverStyle: LayoutHints.StyleButtonBorderBoxTop,
                    auxContextButtonHeader: new AnyUiButtonHeader(IconPool.MoreVert, "More",
                        "More options in context menu."),
                    auxContextMenuHeaders: new AnyUiContextMenuHeaderList(new[] {
                        new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete"),
                        new AnyUiContextMenuHeaderIconSource(1, IconPool.MoveUp, "Move Up"),
                        new AnyUiContextMenuHeaderIconSource(2, IconPool.MoveDown, "Move Down"),
                        new AnyUiContextMenuHeaderIconSource(3, IconPool.CopyToClipboard, "Copy to clipboard"),
                        new AnyUiContextMenuHeaderIconSource(4, IconPool.Paste, "Paste from clipboard"),
                    }),
                    auxContextLambdaAsync: async (o) =>
                    {
                        var action = false;

                        if (o is int ti)
                            switch (ti)
                            {
                                case 0:
                                    extensions.Remove(extension);
                                    if (extensions.Count < 1)
                                    {
                                        extensions = null;
                                        setOutput?.Invoke(null);
                                    }
                                    action = true;
                                    break;
                                case 1:
                                    var resu = this.MoveElementInListUpwards<Aas.IExtension>(
                                        extensions, extensions[storedI]);
                                    if (resu > -1)
                                    {
                                        action = true;
                                    }
                                    break;
                                case 2:
                                    var resd = this.MoveElementInListDownwards<Aas.IExtension>(
                                        extensions, extensions[storedI]);
                                    if (resd > -1)
                                    {
                                        action = true;
                                    }
                                    break;
                                case 3:
                                    var jsonStr = Aas.Jsonization.Serialize.ToJsonObject(extensions[storedI])
                                            .ToJsonString(new System.Text.Json.JsonSerializerOptions()
                                            {
                                                WriteIndented = true
                                            });

                                    await context.ClipboardSetAsync(new AnyUiClipboardData(jsonStr));
                                    Log.Singleton.Info("Extension serialized to clipboard.");
                                    break;
                                case 4:
                                    try
                                    {
                                        var jsonInput = (await context.ClipboardGetAsync())?.Text;
                                        action = PasteExtensionTextIntoExisting(jsonInput, extensions[storedI]);
                                        if (action)
                                            Log.Singleton.Info("Extension taken from clipboard.");
                                    }
                                    catch (Exception ex)
                                    {
                                        Log.Singleton.Error(ex, "while accessing Extension data in clipboard");
                                    }
                                    break;

                            }

                        if (action)
                        {
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionRedrawEntity();
                        }
                        return new AnyUiLambdaActionNone();
                    });

                if (false) // WPF?
                {
                    substack.Margin = new AnyUiThickness(2, 2, 2, 2);
                    substack.Padding = new AnyUiThickness(5, 0, 5, 0);
                }

                // special case: SAMM extension
                // TODO: enable
                if (false && Samm.Util.HasSammSemanticId(extension))
                {
                    substack.Add(new AnyUiLabel()
                    {
                        Content = "(special extension; see below)"
                    });
                }
                else
                {
                    // SemanticId

                    AddHintBubble(
                        substack, hintMode,
                        new[] {
                        new HintCheck(
                            () => extension.SemanticId?.IsValid() != true,
                            "Check, if a semanticId can be given in addition the key!",
                            severityLevel: HintCheck.Severity.Notice)
                        });
                    if (SafeguardAccess(
                            substack, repo, extension.SemanticId, "semanticId:", // *D* keyHandling: keyHandling,
                            stylePack: stylePack,
                            actionStr: "Create semanticId element!",
                            actionAsync: async (v) =>
                            {
                                await Task.Yield();
                                extension.SemanticId = Options.Curr.GetDefaultEmptyReference();
                                this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                return new AnyUiLambdaActionRedrawEntity();
                            }))
                    {
                        // CLAUDE: with cards, part of the margins
                        if (!HasCards(stylePack))
                            AddVerticalSpace(substack);
                        AddKeyReference(
                            substack, "semanticId",
                            extension.SemanticId, () => extension.SemanticId = null,
                            repo,
                            packages, PackageCentral.PackageCentral.Selector.MainAux,
                            showRefSemId: false,
                            addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing
                                       | AddKeyListKeys_Button.Eclass | AddKeyListKeys_Button.Known,
                            highlightButton: AddKeyListKeys_Button.Existing,
                            addExistingEntities: "All", 
                            relatedReferable: relatedReferable,
                            stylePack: stylePack?.With( // CLAUDE
                                buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                                buttonOverStyleHi: LayoutHints.StyleButtonAction,
                                buttonPreferenceLo: AnyUiButtonPreference.Image),
                            // *D* keyHandling: keyHandling,
                            // *D* buttonOverStyleHi: LayoutHints.StyleButtonAction,
                            // *D* buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                            // *D* buttonPreferenceLo: AnyUiButtonPreference.Image,
                            // *D* keyStyleLeft: LayoutHints.StyleLeftKey,
                            // *D* keyStyleAbove: LayoutHints.StyleHeadingItems,
                            // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                            // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                            // CLAUDE
                            bodyMargin: HasCards(stylePack)
                                ? LayoutHints.BodyMarginLargeLarge : LayoutHints.BodyMarginLargeOrd,
                            auxContextHeader: new AnyUiContextMenuHeaderList(new[] {
                                new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete semanticId"),
                            }),
                            auxContextLambda: (i) =>
                            {
                                if (i == 0)
                                {
                                    extension.SemanticId = null;
                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                    return new AnyUiLambdaActionRedrawEntity();
                                }
                                return new AnyUiLambdaActionNone();
                            });
                        // CLAUDE
                        if (!HasCards(stylePack))
                            AddVerticalSpace(substack);
                    }

                    // Name 

                    AddHintBubble(
                        substack, hintMode,
                        new[] {
                        new HintCheck(
                            () => !extension.Name.HasContent(),
                            "A name specification shall be given and unique within this list!")
                        });
                    AddKeyValue(
                        substack, "name", extension.Name, null, repo,
                        containingObject: extension,
                        keyVertCenter: true,
                        stylePack: stylePack?.With(buttonPreference: LayoutHints.ButtonPrefLowClear), // CLAUDE
                        // *D* keyHandling: keyHandling,
                        // *D* buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: LayoutHints.ButtonPrefLowClear),
                        // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                        bodyMargin: LayoutHints.BodyMarginOrdLarge,
                        setValueAsync: async (v) =>
                        {
                            await Task.Yield();
                            extension.Name = v as string;
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionNone();
                        });

                    // valueType

                    AddKeyValue(
                        substack, "valueType", Aas.Stringification.ToString(extension.ValueType), null, repo,
                        containingObject: extension, 
                        comboBoxIsEditable: editMode,
                        //comboBoxItems: DataElement.ValueTypeItems,
                        //TODO (jtikekar, 0000-00-00): change
                        comboBoxItems: ExtendStringification.DataTypeXsdToStringArray().ToArray(),
                        comboBoxMinWidth: 190,
                        stylePack: stylePack?.With(buttonPreference: LayoutHints.ButtonPrefLowClear), // CLAUDE
                        // *D* keyHandling: keyHandling,
                        // *D* buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: LayoutHints.ButtonPrefLowClear),
                        // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                        bodyMargin: LayoutHints.BodyMarginOrdOrd,
                        setValueAsync: async (v) =>
                        {
                            await Task.Yield();
                            var vt = Aas.Stringification.DataTypeDefXsdFromString((string)v);
                            if (vt.HasValue)
                                extension.ValueType = vt.Value;
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionNone();
                        });

                    // value

                    AddKeyValue(
                        substack, "value", extension.Value, null, repo,
                        containingObject: extension,
                        setValueAsync: async (v) =>
                        {
                            await Task.Yield();
                            extension.Value = v as string;
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionNone();
                        },
                        limitToOneRowForNoEdit: true,
                        auxButtons: new AnyUiButtonHeaderList(IconPool.MultiLineEdit, "Edit multiline", "Edit in multiline editor"),
                        stylePack: stylePack?.With(buttonPreference: AnyUiButtonPreference.Image), // CLAUDE
                        // *D* keyHandling: keyHandling,
                        // *D* buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(preference: AnyUiButtonPreference.Image),
                        // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                        bodyMargin: LayoutHints.BodyMarginOrdOrd,
                        auxButtonLambdaAsync: async (buttonNdx) =>
                        {
                            if (buttonNdx == 0)
                            {
                                var uc = new AnyUiDialogueDataTextEditor(
                                                    caption: $"Edit Extension '{"" + extension.Name}'",
                                                    mimeType: Aas.Stringification.ToString(extension.ValueType),
                                                    text: extension.Value);
                                if (await context.StartFlyoverModalAsync(uc))
                                {
                                    extension.Value = uc.Text;
                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryUpdateValue());
                                    return new AnyUiLambdaActionRedrawEntity();
                                }
                            }
                            return new AnyUiLambdaActionNone();
                        });

                    // refersTo
                    
                    // refersTo are MULTIPLE ModelReference<IReferable>. That is: multiple x multiple keys!                
                    if (this.SafeguardAccess(
                            substack, this.repo, extension.RefersTo, "refersTo:", // *D* keyHandling: keyHandling,
                            actionStr: "Create refersTo Reference!",
                            // CLAUDE
                            stylePack: HasCards(stylePack) ? StyleForAddButton(stylePack) : null,
                            actionAsync: async (v) =>
                            {
                                await Task.Yield();
                                extension.RefersTo = new List<IReference>() {
                                    Options.Curr.GetDefaultEmptyReference(),
                                };
                                this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                return new AnyUiLambdaActionRedrawEntity();
                            }))
                    {
                        if (editMode)
                        {
                            // let the user control the number of references
                            this.AddActionPanel(
                                substack, "refersTo:",
                                repo: repo,
                                stylePack: stylePack,
                                // *D* keyHandling: keyHandling,
                                // *D* buttonOverStyle: LayoutHints.StyleButtonStandard,
                                ticketMenu: new AasxMenu()
                                    .AddAction("refers-to-add", HasCards(stylePack) ? "refersTo" : "Add refersTo", // CLAUDE
                                        icon: IconPool.Add,
                                        help: "Adds a further refersTo Reference.")
                                    .AddAction("refers-to-add-del", "Delete last",
                                        icon: IconPool.Delete,
                                        help: "Deletes last refersTo Reference in the list."),
                                actionAsync: async (buttonNdx) =>
                                {
                                    await Task.Yield();
                                    if (buttonNdx == 0)
                                    {
                                        if (extension.RefersTo == null)
                                            extension.RefersTo = new List<IReference>();
                                        extension.RefersTo.Add(Options.Curr.GetDefaultEmptyReference());
                                    }

                                    if (buttonNdx == 1 && extension.RefersTo != null)
                                    {
                                        if (extension.RefersTo.Count > 0)
                                            extension.RefersTo.Remove(extension.RefersTo.Last());
                                        else
                                            extension.RefersTo = null;
                                    }

                                    this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                    return new AnyUiLambdaActionRedrawEntity();
                                });
                        }

                        // now use the normal mechanism to deal with editMode or not..
                        if (extension.RefersTo != null && extension.RefersTo != null)
                        {
                            for (int ki = 0; ki < extension.RefersTo.Count; ki++)
                                if (extension.RefersTo[ki] != null)
                                {
                                    var localKi = ki;
                                    this.AddKeyReference(
                                        substack, String.Format("refersTo[{0}]", ki),
                                        extension.RefersTo[ki],
                                        () =>
                                        {
                                            extension.RefersTo.RemoveAt(localKi);
                                            if (extension.RefersTo.Count < 1)
                                                extension.RefersTo = null;
                                        },
                                        repo, packages, PackageCentral.PackageCentral.Selector.MainAux,
                                        addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing
                                                   | AddKeyListKeys_Button.Eclass | AddKeyListKeys_Button.Known,
                                        highlightButton: AddKeyListKeys_Button.Existing,
                                        addExistingEntities: "All", 
                                        showRefSemId: false,
                                        stylePack: stylePack?.With( // CLAUDE
                                            buttonOverStyleHi: LayoutHints.StyleButtonAction,
                                            buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                                            buttonPreferenceLo: AnyUiButtonPreference.Image),
                                        // *D* keyHandling: keyHandling,
                                        // *D* buttonOverStyleHi: LayoutHints.StyleButtonAction,
                                        // *D* buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                                        // *D* buttonPreferenceLo: AnyUiButtonPreference.Image,
                                        // *D* keyStyleLeft: LayoutHints.StyleLeftKey,
                                        // *D* keyStyleAbove: LayoutHints.StyleHeadingItems,
                                        // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                                        // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                                        bodyMargin: LayoutHints.BodyMarginLargeOrd);
                                }
                        }
                    }
                }
            }

        }

        //
        // References
        //

        public void AddKeyReference(
            AnyUiStackPanel view, string key,
            Aas.IReference refkeys,
            Action setReferenceNull = null,
            ModifyRepo repo = null,
            PackageCentral.PackageCentral packages = null,
            PackageCentral.PackageCentral.Selector selector = PackageCentral.PackageCentral.Selector.Main,
            AddKeyListKeys_Button addButton = AddKeyListKeys_Button.Existing,
            AddKeyListKeys_Button highlightButton = AddKeyListKeys_Button.None,
            string addExistingEntities = null,
            Func<Aas.IReference, Aas.IReference> modifyAddExistingKey = null,
            string[] addPresetNames = null, List<Aas.IKey>[] addPresetKeyLists = null,
            Func<List<Aas.IKey>, AnyUiLambdaActionBase> jumpLambda = null,
            AnyUiLambdaActionBase takeOverLambdaAction = null,
            Func<List<Aas.IKey>, AnyUiLambdaActionBase> noEditJumpLambda = null,
            Aas.IReferable relatedReferable = null,
            Action<Aas.IReferable> emitCustomEvent = null,
            bool showRefSemId = true,
            Func<int, AnyUiLambdaActionBase> auxButtonLambda = null,
            string[] auxButtonTitles = null, string[] auxButtonToolTips = null,
            AnyUiContextMenuHeaderList auxContextHeader = null, Func<int, AnyUiLambdaActionBase> auxContextLambda = null,
            // *D* KeyLabelHandling keyHandling = KeyLabelHandling.FirstColumn,
            FirstColumnWidth? firstColumnWidth = null,
            StylePack stylePack = null,
            // *D* AnyUiButtonOverStyle buttonOverStyleLo = null,
            // *D* AnyUiButtonOverStyle buttonOverStyleHi = null,
            // *D* AnyUiButtonPreference buttonPreferenceLo = AnyUiButtonPreference.None,
            // *D* AnyUiSelectableTextBlock keyStyleLeft = null,
            // *D* AnyUiSelectableTextBlock keyStyleAbove = null,
            // *D* AnyUiTextBox textBoxStyle = null,
            // *D* AnyUiComboBox comboBoxStyle = null,
            AnyUiThickness bodyMargin = null)
        {
            // default
            if (emitCustomEvent == null)
                emitCustomEvent = (rf) => { this.AddDiaryEntry(rf, new DiaryEntryStructChange()); };

            // some hints
            this.AddHintBubble(
                view, hintMode,
                new[] {
                    new HintCheck(
                        () => refkeys != null && refkeys.IsValid() != true,
                        "According to the specification, an existing list of elements shall contain " +
                        "at least one element and for each element all mandatory fields shall be " +
                        "not empty.")
                });

            //
            // extended Front panel
            //

            var frontPanel = AddSmallGrid(1, 3, new[] { "#", "#", "*" });

            AnyUiUIElement.RegisterControl(
                AddSmallComboBoxTo(
                    frontPanel, 0, 0,
                    margin: NormalOrCapa(
                        new AnyUiThickness(4, 2, 2, 2),
                        AnyUiContextCapability.Blazor, new AnyUiThickness(2, 1, 2, -1)),
                    padding: NormalOrCapa(
                        new AnyUiThickness(2, -1, 0, -1),
                        AnyUiContextCapability.Blazor, new AnyUiThickness(2, 1, 2, 3)),
                    text: "" + Aas.Stringification.ToString(refkeys.Type),
                    // CLAUDE
                    minWidth: HasCards(stylePack) ? MinWidthReferenceType : 120,
                    plateLabelText: HasCards(stylePack) ? "type" : null,
                    items: Enum.GetValues(typeof(Aas.ReferenceTypes)).OfType<Aas.ReferenceTypes>().Select((rt) => Aas.Stringification.ToString(rt)).ToArray(),
                    isEditable: false,
                    verticalContentAlignment: AnyUiVerticalAlignment.Center,
                    stylePack: stylePack),
                    // *D* comboBoxStyle: comboBoxStyle),
                async (o) =>
                {
                    await Task.Yield();
                    if (o is string os)
                        refkeys.Type = Aas.Stringification.ReferenceTypesFromString(os).Value;
                    return new AnyUiLambdaActionNone();
                },
                takeOverLambda: takeOverLambdaAction);

            AnyUiUIElement.RegisterControl(
                AddSmallButtonTo(
                    frontPanel, 0, 1,
                    margin: NormalOrCapa(
                        new AnyUiThickness(2, 2, 2, 2),
                        AnyUiContextCapability.Blazor, new AnyUiThickness(6, 0, 0, 0)),
                    padding: NormalOrCapa(
                        new AnyUiThickness(5, 0, 5, 0),
                        AnyUiContextCapability.Blazor, new AnyUiThickness(0, 0, 0, 0)),
                    header: new AnyUiButtonHeader(IconPool.Refresh, "Refresh", "Refresh the reference type based on given keys"),
                    stylePack: stylePack),
                    // *D* buttonOverStyle: buttonOverStyleLo?.Modify(preference: buttonPreferenceLo)),
                async (o) =>
                {
                    await Task.Yield();
                    refkeys.Type = refkeys.GuessType();
                    return new AnyUiLambdaActionRedrawEntity();
                });

            //
            // referredSemanticId?
            //

            AnyUiStackPanel footerPanel = null;
            if (showRefSemId)
            {
                footerPanel = new AnyUiStackPanel()
                {
                    Margin = new AnyUiThickness(2, 2, 0, 0),
                    Padding = new AnyUiThickness(2),
                    Background = AnyUiBrushes.LightGray
                };

                // CLAUDE: with cards, button and reference look like all others
                if (HasCards(stylePack))
                {
                    footerPanel.Background = null;
                    footerPanel.Margin = new AnyUiThickness(0);
                    footerPanel.Padding = null;
                }

                if (refkeys.ReferredSemanticId == null)
                {
                    // CLAUDE
                    if (HasCards(stylePack))
                        SafeguardAccess(footerPanel, repo, refkeys.ReferredSemanticId, "referredSemanticId:",
                            "Add referredSemanticId",
                            stylePack: StyleForAddButton(stylePack),
                            actionAsync: async (o) =>
                            {
                                await Task.Yield();
                                refkeys.ReferredSemanticId = Options.Curr.GetDefaultEmptyReference();
                                return new AnyUiLambdaActionRedrawEntity();
                            });
                    else
                    if (repo != null)
                    {
                        var gx = AddSmallGrid(1, 3, new[] { "*", "#", "*" }, margin: new AnyUiThickness(2, 2, 0, 0));
                        footerPanel.Add(gx);

                        AddSmallBasicLabelTo(gx, 0, 0, content: "referredSemanticId:", verticalAlignment: AnyUiVerticalAlignment.Center);

                        AnyUiUIElement.RegisterControl(
                            AddSmallButtonTo(gx, 0, 1, content: "+",  // content: "\u25be",
                            margin: new AnyUiThickness(1),
                            padding: new AnyUiThickness(2, -2, 2, -2)),
                            async (o) =>
                            {
                                await Task.Yield();
                                refkeys.ReferredSemanticId = Options.Curr.GetDefaultEmptyReference();
                                return new AnyUiLambdaActionRedrawEntity();
                            });
                    }
                }
                else
                {
                    // careful! Full recursion of edit function
                    AddKeyReference(
                        footerPanel, "referredSem.Id",
                        refkeys.ReferredSemanticId, () => refkeys.ReferredSemanticId = null,
                        repo,
                        packages, PackageCentral.PackageCentral.Selector.Main,
                        addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing | AddKeyListKeys_Button.Known,
                        highlightButton: AddKeyListKeys_Button.Existing,
                        addExistingEntities: "All",
                        showRefSemId: false,
                        relatedReferable: relatedReferable,
                        emitCustomEvent: emitCustomEvent,
                        stylePack: stylePack,
                        // *D* buttonOverStyleLo: buttonOverStyleLo,
                        // *D* buttonOverStyleHi: buttonOverStyleHi,
                        // *D* buttonPreferenceLo: buttonPreferenceLo,
                        // *D* keyStyleLeft: keyStyleLeft, keyStyleAbove: keyStyleAbove,
                        // *D* textBoxStyle: textBoxStyle,
                        // *D* comboBoxStyle: comboBoxStyle,
                        bodyMargin: bodyMargin,
                        auxContextHeader: new AnyUiContextMenuHeaderList(new[] {
                            new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete referredSemanticId"),
                        }),
                        auxContextLambda: (i) =>
                        {
                            if (i == 0)
                            {
                                refkeys.ReferredSemanticId = null;
                                return new AnyUiLambdaActionRedrawEntity();
                            }
                            return new AnyUiLambdaActionNone();
                        });
                }
            }

            //
            // refer further
            //

            AddKeyListKeys(
                view, key, refkeys.Keys,
                setReferenceNull,
                repo, packages, selector,
                addButton: addButton,
                highlightButton: highlightButton,
                addExistingEntities, modifyAddExistingKey,
                addPresetNames, addPresetKeyLists,
                jumpLambda, takeOverLambdaAction, noEditJumpLambda,
                relatedReferable,
                frontPanel: frontPanel,
                topContextMenu: true,
                footerPanel: footerPanel,
                auxButtonTitles: auxButtonTitles, auxButtonToolTips: auxButtonToolTips,
                auxButtonLambda: auxButtonLambda,
                auxContextHeader: auxContextHeader,
                auxContextLambda: auxContextLambda,
                stylePack: stylePack,
                // *D* keyHandling: keyHandling,
                // *D* buttonOverStyleLo: buttonOverStyleLo,
                // *D* buttonOverStyleHi: buttonOverStyleHi,
                // *D* buttonPreferenceLo: buttonPreferenceLo,
                // *D* keyStyleLeft: keyStyleLeft, keyStyleAbove: keyStyleAbove,
                // *D* textBoxStyle: textBoxStyle,
                // *D* comboBoxStyle: comboBoxStyle,
                bodyMargin: bodyMargin,
                emitCustomEvent: (o) =>
                {
                    // use the custom event as event for fired when changed keys
                    refkeys.Type = refkeys.GuessType();

                    // pass on
                    emitCustomEvent?.Invoke(o);
                },
                firstColumnWidth: firstColumnWidth);
        }

        //
        // ValueList of CD
        //

        private bool PasteValueReferencePairTextIntoExisting(
            string jsonInput,
            Aas.IValueReferencePair pCurr)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(jsonInput);
            var pIn = Aas.Jsonization.Deserialize.ValueReferencePairFrom(node);
            if (pCurr != null && pIn != null)
            {
                pCurr.Value = pIn.Value;
                if (pIn.ValueId != null)
                    pCurr.ValueId = pIn.ValueId.Copy();
                Log.Singleton.Info("ValueReferencePair data taken from clipboard.");
                return true;
            }
            return false;
        }

        private IEnumerable<Aas.IValueReferencePair> PasteValueReferencePairsTextToList(string jsonInput)
        {
            var res = new List<Aas.IValueReferencePair>();
            if (jsonInput == null)
                return res;
            jsonInput = jsonInput.Trim();

            // text or json
            if (!jsonInput.StartsWith('['))
            {
                // text based; multiple lines
                var lines = jsonInput.Split(new string[] { System.Environment.NewLine },
                    StringSplitOptions.RemoveEmptyEntries);
                foreach (var ln in lines)
                {
                    var pairs = ln.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                    if (pairs.Length < 2)
                        continue;
                    res.Add(new Aas.ValueReferencePair(
                        value: pairs[0],
                        new Aas.Reference(ReferenceTypes.ExternalReference,
                            (new Aas.IKey[] { new Aas.Key(KeyTypes.GlobalReference, pairs[1]) }).ToList())
                        ));
                }
            }
            else
            {
                // special read
                JsonTextReader reader = new JsonTextReader(new StringReader(jsonInput));
                JsonSerializer serializer = new JsonSerializer();
                serializer.Converters.Add(new AdminShellConverters.AdaptiveAasIClassConverter(
                    AdminShellConverters.AdaptiveAasIClassConverter.ConversionMode.AasCore));
                res = serializer.Deserialize<List<Aas.ValueReferencePair>>(reader)
                    .Cast<Aas.IValueReferencePair>().ToList();
            }

            // okay?
            return res.AsEnumerable();
        }


        public void ValueListHelper(
            Aas.IEnvironment env,
            AnyUiStackPanel stack, ModifyRepo repo, string key,
            List<Aas.IValueReferencePair> valuePairs,
            Action<IValueList> setValueList = null,
            Aas.IReferable relatedReferable = null,
            AasxMenu superMenu = null,
            StylePack stylePack = null)
            // *D* KeyLabelHandling keyHandling = KeyLabelHandling.FirstColumn)
        {
            if (editMode)
            {
                // let the user control the number of pairs
                AddKeyButtons(stack, $"{key}:",
                    stylePack: stylePack,
                    // *D* keyHandling: keyHandling,
                    buttons: GenerateActionButton(
                        new AnyUiButtonHeader(IconPool.ContextMenuDropDown, "Value list",
                                "Actions on value list items", AnyUiButtonPreference.Both, AnyUiHorizontalAlignment.Right),
                        repo: repo,
                        superMenu: superMenu,
                        ticketMenu: new AasxMenu()
                            .AddAction("value-list-item-add-blank", "Add blank",
                                icon: IconPool.AddBlank,
                                help: "Adds a blank value list item.")
                            .AddAction("value-list-item-paste-single", "Paste from clipboard",
                                icon: IconPool.Paste,
                                help: "Adds a single value list item from the clipboard.")
                            .AddAction("value-list-item-paste-multiple", "Paste multiple",
                                icon: IconPool.PasteMultiple,
                                help: "Adds a single value list item from the clipboard.")
                            .AddAction("delete-value-list-item", "Delete last",
                                icon: IconPool.Delete,
                                help: "Deletes the last value list item in the list.")
                            .AddAction("create-cds", "Items to CDs",
                                icon: IconPool.Migrate,
                                help: "For each Value /Reference pair, create a separate ConceptDescription."),
                        stylePack: stylePack?.With(buttonOverStyle: stylePack.ButtonOverStyleActionDropDown),
                        // *D* buttonOverStyle: LayoutHints.StyleButtonStandard.Modify(
                        // *D*                 preference: AnyUiButtonPreference.Both),
                        ticketActionAsync: async (buttonNdx, ticket) =>
                        {
                            if (buttonNdx == 0)
                            {
                                valuePairs.Add(new Aas.ValueReferencePair(
                                    "", Options.Curr.GetDefaultEmptyReference()));
                                this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            }

                            if (buttonNdx == 1)
                            {
                                try
                                {
                                    var pNew = new Aas.ValueReferencePair("", null);
                                    var jsonInput = (await context.ClipboardGetAsync())?.Text;
                                    if (PasteValueReferencePairTextIntoExisting(jsonInput, pNew))
                                    {
                                        valuePairs.Add(pNew);
                                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Log.Singleton.Error(ex, "while accessing ValueReferencePair data in clipboard");
                                }
                            }

                            if (buttonNdx == 2)
                            {
                                try
                                {
                                    var pNew = PasteValueReferencePairsTextToList((await context.ClipboardGetAsync())?.Text);
                                    if (pNew != null && pNew.Count() > 0)
                                    {
                                        valuePairs.AddRange(pNew);
                                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Log.Singleton.Error(ex, "while accessing ValueReferencePair data in clipboard");
                                }
                            }

                            if (buttonNdx == 3)
                            {
                                if (valuePairs.Count > 0)
                                    valuePairs.RemoveAt(valuePairs.Count - 1);
                                if (valuePairs.Count < 1)
                                    setValueList?.Invoke(null);
                            }

                            if (buttonNdx == 4)
                            {
                                // make sure
                                if (AnyUiMessageBoxResult.Yes != await context.MessageBoxFlyoutShowAsync(
                                        "This operation will create additional ConceptDescriptions for each " +
                                        "pair of Value and Reference. Do you want to proceed?",
                                        "Create CDs",
                                        AnyUiMessageBoxButton.YesNo, AnyUiMessageBoxImage.Warning))
                                    return new AnyUiLambdaActionNone();

                                // do it
                                for (int i = 0; i < valuePairs.Count; i++)
                                {
                                    var eds = new Aas.EmbeddedDataSpecification(
                                        ExtendIDataSpecificationContent.GetReferencForIec61360(),
                                        new Aas.DataSpecificationIec61360(
                                            preferredName: ExtendILangStringPreferredNameTypeIec61360
                                                .CreateFrom(
                                                    AdminShellUtil.GetDefaultLngIso639(), "" + valuePairs[i].Value),
                                            shortName: ExtendILangStringShortNameTypeIec61360
                                                .CreateFrom(
                                                    AdminShellUtil.GetDefaultLngIso639(), "" + valuePairs[i].Value),
                                            definition: ExtendILangStringDefinitionTypeIec61360
                                                .CreateFrom("" + valuePairs[i].Value,
                                                    lang: AdminShellUtil.GetDefaultLngIso639()),
                                            dataType: Aas.DataTypeIec61360.StringTranslatable));

                                    var cd = new Aas.ConceptDescription(
                                        id: valuePairs[i].ValueId?.GetAsIdentifier(),
                                        idShort: "" + valuePairs[i].Value,
                                        displayName: ExtendLangStringSet.CreateLangStringNameType(
                                            AdminShellUtil.GetDefaultLngIso639(), "" + valuePairs[i].Value),
                                        embeddedDataSpecifications: new List<Aas.IEmbeddedDataSpecification> { eds });

                                    env?.Add(cd);
                                }

                                // display
                                return new AnyUiLambdaActionRedrawAllElements(nextFocus: relatedReferable);
                            }

                            return new AnyUiLambdaActionRedrawEntity();
                        }));
            }

            for (int i = 0; i < valuePairs.Count; i++)
            {
                var vp = valuePairs[i];

                // *D* var substack = AddSubStackPanel(stack, "", minWidthFirstCol: GetWidth(FirstColumnWidth.Small));
                int storedI = i;
                var txt = AdminShellUtil.ShortenWithEllipses(valuePairs[i].Value, 30);
                // *D* var substack = AddBorderedGroup(stack, keyHandling,
                    // *D* $"Pair #{1+i}: {txt}", LayoutHints.StyleHeadlineAboveHints,
                    // *D* "Single value list pair consting of a value and (optionally) valueId.", LayoutHints.StyleHeadlineHints,
                    // *D* hintMode: true,
                // CLAUDE: no card within a card
                var substack = stack;
                AddCardHeadline(stack,
                    $"Pair #{1+i}: {txt}",
                    hint: HasCards(stylePack) ? null
                        : "Single value list pair consting of a value and (optionally) valueId.",
                    headingStyle: LayoutHints.StyleHeadlineAboveHints,
                    bodyMargin: LayoutHints.BodyMarginLargeLarge,
                    // *D* borderStyle: LayoutHints.StyleBorderedBox,
                    simpleHeadline: false,
                    stylePack: stylePack?.With(buttonOverStyle: LayoutHints.StyleButtonBorderBoxTop),
                    auxContextButtonHeader: new AnyUiButtonHeader(IconPool.MoreVert, "More",
                        "More options in context menu."),
                    auxContextMenuHeaders: new AnyUiContextMenuHeaderList(new[] {
                        new AnyUiContextMenuHeaderIconSource(0, IconPool.Delete, "Delete"),
                        new AnyUiContextMenuHeaderIconSource(1, IconPool.MoveUp, "Move Up"),
                        new AnyUiContextMenuHeaderIconSource(2, IconPool.MoveDown, "Move Down"),
                        new AnyUiContextMenuHeaderIconSource(3, IconPool.CopyToClipboard, "Copy to clipboard"),
                        new AnyUiContextMenuHeaderIconSource(4, IconPool.Paste, "Paste from clipboard"),
                    }),
                    auxContextLambdaAsync: async (o) =>
                    {
                    var action = false;

                    if (o is int ti)
                        switch (ti)
                        {
                            case 0:
                                valuePairs.Remove(vp);
                                if (valuePairs.Count < 1)
                                    setValueList?.Invoke(null);
                                action = true;
                                break;
                            case 1:
                                var resu = this.MoveElementInListUpwards<Aas.IValueReferencePair>(
                                    valuePairs, valuePairs[storedI]);
                                if (resu > -1)
                                {
                                    action = true;
                                }
                                break;
                            case 2:
                                var resd = this.MoveElementInListDownwards<Aas.IValueReferencePair>(
                                    valuePairs, valuePairs[storedI]);
                                if (resd > -1)
                                {
                                    action = true;
                                }
                                break;
                            case 3:
                                var jsonStr = Aas.Jsonization.Serialize.ToJsonObject(valuePairs[storedI])
                                        .ToJsonString(new System.Text.Json.JsonSerializerOptions()
                                        {
                                            WriteIndented = true
                                        });

                                await context.ClipboardSetAsync(new AnyUiClipboardData(jsonStr));
                                Log.Singleton.Info("Value pair serialized to clipboard.");
                                break;
                            case 4:
                                try
                                {
                                    var jsonInput = (await context.ClipboardGetAsync())?.Text;
                                    action = PasteValueReferencePairTextIntoExisting(jsonInput, valuePairs[storedI]);
                                    if (action)
                                        Log.Singleton.Info("Value pair taken from clipboard.");
                                }
                                catch (Exception ex)
                                {
                                    Log.Singleton.Error(ex, "while accessing ValueReferencePair data in clipboard");
                                }
                                break;

                        }

                        if (action)
                        {
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionRedrawEntity();
                        }
                        return new AnyUiLambdaActionNone();
                    });

                AddKeyValue(
                    substack, "value", vp.Value, null, repo,
                    containingObject: vp,
                    keyVertCenter: true,
                    stylePack: stylePack,
                    // *D* keyHandling: keyHandling,
                    // *D* buttonOverStyle: LayoutHints.StyleButtonStandard,
                    // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                    bodyMargin: LayoutHints.BodyMarginOrdOrd,
                    setValueAsync: async (v) =>
                    {
                        await Task.Yield();
                        vp.Value = v as string;
                        this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                        return new AnyUiLambdaActionNone();
                    });

                if (SafeguardAccess(
                        substack, repo, vp.ValueId, "valueId:", // *D* keyHandling: keyHandling,
                        actionStr: "Create data element!",
                        // CLAUDE
                        stylePack: HasCards(stylePack) ? StyleForAddButton(stylePack) : null,
                        actionAsync: async (v) =>
                        {
                            await Task.Yield();
                            vp.ValueId = new Aas.Reference(Aas.ReferenceTypes.ExternalReference, new List<Aas.IKey>());
                            this.AddDiaryEntry(relatedReferable, new DiaryEntryStructChange());
                            return new AnyUiLambdaActionRedrawEntity();
                        }))
                {
                    AddKeyReference(substack, "valueId",
                        vp.ValueId, () => vp.ValueId = null,
                        repo,
                        packages, PackageCentral.PackageCentral.Selector.MainAuxFileRepo,
                        addButton: AddKeyListKeys_Button.Blank | AddKeyListKeys_Button.Existing
                                   | AddKeyListKeys_Button.Known,
                        highlightButton: AddKeyListKeys_Button.Existing,
                        addExistingEntities: Aas.Stringification.ToString(Aas.KeyTypes.ConceptDescription),
                        showRefSemId: false,
                        relatedReferable: relatedReferable,
                        stylePack: HasCards(stylePack) ? StyleForReference(stylePack) : stylePack, // CLAUDE
                        // *D* keyHandling: keyHandling,
                        // *D* buttonOverStyleHi: LayoutHints.StyleButtonAction,
                        // *D* buttonOverStyleLo: LayoutHints.StyleButtonStandard,
                        // *D* buttonPreferenceLo: AnyUiButtonPreference.Image,
                        // *D* keyStyleLeft: LayoutHints.StyleLeftKey,
                        // *D* keyStyleAbove: LayoutHints.StyleHeadingItems,
                        // *D* comboBoxStyle: LayoutHints.StyleComboBoxFor(keyHandling),
                        // *D* textBoxStyle: LayoutHints.StyleTextBoxFor(keyHandling),
                        bodyMargin: LayoutHints.BodyMarginLargeLarge);
                }
            }
        }

        /// <summary>
        /// Item of the organized relations expressed by SMT or SAMM concepts
        /// </summary>
        public class ConceptOrganizedChildItem
        {
            public Aas.IConceptDescription Cd;
            public AasSmtQualifiers.SmtCardinality Card = AasSmtQualifiers.SmtCardinality.One;
            public bool SmlNoOrderRelevant = false;
            public SmtAttributeRecord SmtRec;
        }

        /// <summary>
        /// Information for the <c>Tag</c> of the data grid for new SMT guided elements
        /// </summary>
        protected class DispSmeListAddNewSmtItemRecord
        {
            public Aas.IConceptDescription Cd;
            public SmtAttributeRecord SmtRec;
            public Samm.ModelElement SammMe;
            public AasSubmodelElements? Sme;
        }

        protected static List<AnyUiDialogueDataGridRow> DispSmeListAddNewCheckForSmtItems(
            PackageCentral.PackageCentral packages,
            Aas.IReference basedOnSemanticId)
        {
            // access 
            var res = new List<AnyUiDialogueDataGridRow>();
            if (packages == null
                || basedOnSemanticId?.IsValid() != true
                || basedOnSemanticId.Count() != 1)
                return res;

            // check all ConceptDescriptions for the semanticId
            var cdId = basedOnSemanticId.Keys[0].Value;
            var candidates = new List<ConceptOrganizedChildItem>();
            foreach (var rftup in packages.QuickLookupAllIdent(cdId))
                if (rftup?.Item2 is Aas.ConceptDescription cd)
                {
                    // SMT extension
                    foreach (var smtRec in DispEditHelperExtensions
                        .CheckReferableForExtensionRecords<SmtAttributeRecord>(cd))
                    {
                        foreach (var item in SmtAttributeRecord.FindChildElementsForConcept(packages, cd, smtRec))
                            candidates.Add(item);
                    }

                    // SAMM extension
                    foreach (var me in DispEditHelperSammModules.CheckReferableForSammElements(cd))
                    {
                        foreach (var item in SammTransformation.FindChildElementsForConcept(packages, cd, me))
                            candidates.Add(item);
                    }
                }

            // check candidates further
            foreach (var cand in candidates)
            {
                // access
                if (cand.Cd == null || cand.SmtRec == null)
                    continue;

                // Submodel
                if (cand.SmtRec.IsSubmodel)
                {
                    // basically makes no sense
                    res.Add(new AnyUiDialogueDataGridRow()
                    {
                        // Text = $"{cd.IdShort} (Submodel) {cd.Id}",
                        Cells = (new[] { "-", SmtAttributeRecord.CardinalityShort(cand.Card), "SM",
                            cand.Cd.IdShort, cand.Cd.Id }).ToList(),
                        Tag = new DispSmeListAddNewSmtItemRecord()
                        {
                            Cd = cand.Cd,
                            SmtRec = cand.SmtRec,
                            Sme = null
                        }
                    });
                }
                else
                {
                    if (cand.SmtRec.SubmodelElements != null)
                        foreach (var smet in cand.SmtRec.SubmodelElements)
                            res.Add(new AnyUiDialogueDataGridRow()
                            {
                                // Text = $"{cd.IdShort} ({smet.ToString()}) {cd.Id}",
                                Cells = (new[] { "-", SmtAttributeRecord.CardinalityShort(cand.Card),
                                    ExtendISubmodelElement.ToString(smet),
                                    cand.Cd.IdShort, cand.Cd.Id }).ToList(),
                                Tag = new DispSmeListAddNewSmtItemRecord()
                                {
                                    Cd = cand.Cd,
                                    SmtRec = cand.SmtRec,
                                    Sme = smet
                                }
                            });
                }
            }

            // ok
            return res;
        }

        protected void DispSmeListAddNewDetailOnItems<T>(
            List<T> smeList,
            List<AnyUiDialogueDataGridRow> items) where T : class, ISubmodelElement
        {
            // access
            if (smeList == null || items == null)
                return;

            // for all items
            foreach (var item in items)
            {
                // access
                if (!(item.Tag is DispSmeListAddNewSmtItemRecord itrec)
                    || itrec.Cd?.Id == null)
                    continue;

                // search for sme's having the specific semantic id
                var cnt = smeList.Where((sme) => (sme?.SemanticId?
                            .Matches(KeyTypes.GlobalReference, itrec.Cd.Id, MatchMode.Relaxed) == true)).Count();
                if (cnt > 0)
                    // make sense to rework
                    item.Cells[0] = "" + cnt;
            }
        }

        /// <summary>
        /// Provides one or multiple buttons allowing to add SubmodelElements.
        /// Note: the stack is used to add hints!!
        /// </summary>
        public List<AnyUiControl> DispSmeListAddNewGenerateButtons<T>(
            Aas.IEnvironment env,
            ModifyRepo repo, 
            List<T> smeList,
            Action<List<T>> setOutput = null,
            AasxMenu superMenu = null,
            AnyUiButtonPreference preference = AnyUiButtonPreference.Both,
            Aas.IReference basedOnSemanticId = null,
            StylePack stylePack = null /*,
            AnyUiButtonOverStyle buttonOverStyle = null*/) where T : class, ISubmodelElement
        {
            // access
            var res = new List<AnyUiControl>();

            // gather potential SMT element items
            var smtElemItem = DispSmeListAddNewCheckForSmtItems(packages, basedOnSemanticId);

            // is data element only?
            var isDataElem = typeof(IDataElement).IsAssignableFrom(typeof(T));

            // normal way to add SME
            var but = RegisterSmallControl(
                AddSmallButton(
                    header: new AnyUiButtonHeader(IconPool.ContextMenuDropDown, "Add SME", "Add SubmodelElement", 
                        imagePosition: AnyUiHorizontalAlignment.Right, preference: preference),
                    // CLAUDE: may be null
                    stylePack: stylePack?.ModifyButtonOverStyle((os) => os.Modify(preference: AnyUiButtonPreference.Both)),
                    // *D* buttonOverStyle: (buttonOverStyle ?? LayoutHints.StyleButtonAction).Modify(preference: AnyUiButtonPreference.Both),
                    padding: new AnyUiThickness(5,0,5,0)),
                superMenu, 
                new AasxMenuItem(
                    "add-named", "Add other ..",
                    "Adds a selected kind of SubmodelElement to the containing collection.",
                    args: new AasxMenuListOfArgDefs()
                        .Add("Kind", "Name (not abbreviated) of kind of SubmodelElement.")),
                setValueWithTicketAsync: async (o, ticket) =>
                {
                    // select adequate type
                    Aas.AasSubmodelElements[] includes = null;
                    if (isDataElem) includes = new Aas.AasSubmodelElements[] {
                        Aas.AasSubmodelElements.Property,
                        Aas.AasSubmodelElements.MultiLanguageProperty,
                        Aas.AasSubmodelElements.Range,
                        Aas.AasSubmodelElements.File,
                        Aas.AasSubmodelElements.Blob,
                        Aas.AasSubmodelElements.ReferenceElement};

                    var en = await this.SelectAdequateEnum("Select SubmodelElement to create ..", ticket: ticket,
                            includeValues: includes,
                            excludeValues: new[] {
                        Aas.AasSubmodelElements.DataElement,
                        Aas.AasSubmodelElements.EventElement,
                        Aas.AasSubmodelElements.ContainerElement
                    });

                    // ok?
                    if (en != Aas.AasSubmodelElements.SubmodelElement)
                    {
                        T sme2 = (T)
                            AdminShellUtil.CreateSubmodelElementFromEnum(en,
                                defaultHelper: Options.Curr.GetCreateDefaultHelper());

                        // add
                        smeList = smeList ?? new List<T>();
                        smeList.Add(sme2);
                        setOutput?.Invoke(smeList);

                        // make some more adjustments
                        if (sme2 is IMultiLanguageProperty mlp)
                        {
                            // create
                            mlp.Value = new List<ILangStringTextType>();

                            // add defaults?
                            if (Options.Curr.DefaultLangs.HasContent())
                                foreach (var lng in Options.Curr.DefaultLangs.Split(',',
                                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                                    mlp.Value.Add(new LangStringTextType("" + lng, ""));
                        }

                        // emit event
                        this.AddDiaryEntry(sme2, new DiaryEntryStructChange(StructuralChangeReason.Create));

                        // redraw
                        return new AnyUiLambdaActionRedrawAllElements(nextFocus: sme2, isExpanded: true);
                    }

                    return new AnyUiLambdaActionNone();
                });
            res.Add(but);

            return res;
        }

        /// <summary>
        /// Provides a menu to add a new SubmodelElement to a list of these.
        /// </summary>
        public void DispSmeListAddNewHelper<T>(
            Aas.IEnvironment env,
            AnyUiStackPanel stack, ModifyRepo repo, string key,
            List<T> smeList,
            Action<List<T>> setOutput = null,
            AasxMenu superMenu = null,
            Aas.IReference basedOnSemanticId = null,
            // CLAUDE
            StylePack stylePack = null) where T : class, ISubmodelElement
        {
            // access
            if (stack == null)
                return;

            // gather potential SMT element items
            var smtElemItem = DispSmeListAddNewCheckForSmtItems(packages, basedOnSemanticId);

            // hint
            this.AddHintBubble(stack, hintMode, new[] {
                    new HintCheck(
                        () => { return smeList == null || smeList.Count < 1; },
                            "This element currently has no SubmodelElements, yet. " +
                            (smeList == null ? "List is null! " : "List is empty! ") +
                            "These are the actual carriers of information. " +
                            "You could create them by clicking the 'Add ..' buttons below. " +
                            "Subsequently, when having a SubmodelElement established, " +
                            "you could add meaning by relating it to a ConceptDefinition.",
                        severityLevel: HintCheck.Severity.Notice)
                });

            // menu
            var isDataElem = typeof(IDataElement).IsAssignableFrom(typeof(T));

            // 0 and 1
            var menu = new AasxMenu()
                    .AddAction("add-prop", "Add Property",
                        "Adds a new Property to the containing collection.")
                    .AddAction("add-mlp", "Add MultiLang.Prop.",
                        "Adds a new MultiLanguageProperty to the containing collection.");

            // 2
            if (!isDataElem)
                menu.AddAction("add-smc", "Add Collection",
                   "Adds a new SubmodelElementCollection to the containing collection.");
            else
                menu.AddAction("add-range", "Add Range",
                   "Adds a new Range to the containing collection.");

            // 3
            menu.AddAction("add-named", "Add other ..",
                "Adds a selected kind of SubmodelElement to the containing collection.",
                args: new AasxMenuListOfArgDefs()
                    .Add("Kind", "Name (not abbreviated) of kind of SubmodelElement."));

            // 4
            if (smtElemItem.Count > 0)
            {
                menu.AddAction("add-smt-guided", "Add SMT guided ..",
                    "Adds a element based on SMT organized elements given by semanticId.");
            }

            this.AddActionPanel(
                stack, key,
                repo: repo, superMenu: superMenu,
                ticketMenu: menu,
                ticketActionAsync: async (buttonNdx, ticket) =>
                {
                    if (buttonNdx >= 0 && buttonNdx <= 3)
                    {
                        // which adequate type?
                        var en = Aas.AasSubmodelElements.SubmodelElement;
                        if (buttonNdx == 0)
                            en = Aas.AasSubmodelElements.Property;
                        if (buttonNdx == 1)
                            en = Aas.AasSubmodelElements.MultiLanguageProperty;
                        if (buttonNdx == 2 && !isDataElem)
                            en = Aas.AasSubmodelElements.SubmodelElementCollection;
                        if (buttonNdx == 2 && isDataElem)
                            en = Aas.AasSubmodelElements.Range;
                        if (buttonNdx == 3)
                        {
                            Aas.AasSubmodelElements[] includes = null;
                            if (isDataElem) includes = new Aas.AasSubmodelElements[] {
                                        Aas.AasSubmodelElements.Property,
                                        Aas.AasSubmodelElements.MultiLanguageProperty,
                                        Aas.AasSubmodelElements.Range,
                                        Aas.AasSubmodelElements.File,
                                        Aas.AasSubmodelElements.Blob,
                                        Aas.AasSubmodelElements.ReferenceElement};

                            en = await this.SelectAdequateEnum("Select SubmodelElement to create ..", ticket: ticket,
                                includeValues: includes,
                                excludeValues: new[] {
                                    Aas.AasSubmodelElements.DataElement,
                                    Aas.AasSubmodelElements.EventElement,
                                    Aas.AasSubmodelElements.ContainerElement
                                } );
                        }

                        // ok?
                        if (en != Aas.AasSubmodelElements.SubmodelElement)
                        {
                            T sme2 = (T)
                                AdminShellUtil.CreateSubmodelElementFromEnum(en,
                                    defaultHelper: Options.Curr.GetCreateDefaultHelper());

                            // add
                            smeList = smeList ?? new List<T>();
                            smeList.Add(sme2);
                            setOutput?.Invoke(smeList);

                            // make some more adjustments
                            if (sme2 is IMultiLanguageProperty mlp)
                            {
                                // create
                                mlp.Value = new List<ILangStringTextType>();

                                // add defaults?
                                if (Options.Curr.DefaultLangs.HasContent())
                                    foreach (var lng in Options.Curr.DefaultLangs.Split(',',
                                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                                        mlp.Value.Add(new LangStringTextType("" + lng, ""));
                            }

                            // emit event
                            this.AddDiaryEntry(sme2, new DiaryEntryStructChange(StructuralChangeReason.Create));

                            // redraw
                            return new AnyUiLambdaActionRedrawAllElements(nextFocus: sme2, isExpanded: true);
                        }
                    }

                    if (buttonNdx == 4)
                    {
                        // new SMT

                        // rework list
                        DispSmeListAddNewDetailOnItems(smeList, smtElemItem);

                        // show list
                        var uc = new AnyUiDialogueDataSelectFromDataGrid(
                                    "Select element(s) to be created guided by SMT attributes ..",
                                    maxWidth: 1400);

                        uc.ColumnDefs = AnyUiListOfGridLength.Parse(new[] { "1*", "1*", "1*", "5*", "8*" });
                        uc.ColumnHeaders = new[] { "Present", "Card.", "Type", "IdShort", "Id" };
                        uc.Rows = smtElemItem;

                        await this.context.StartFlyoverModalAsync(uc);
                        var itemsAdded = 0;
                        ISubmodelElement lastSme = null;
                        if (uc.ResultItems != null)
                            foreach (var ucr in uc.ResultItems)
                                if (ucr?.Tag is DispSmeListAddNewSmtItemRecord item)
                                {
                                    // create from SMT and do NOT allow Submodels here
                                    if (item.SmtRec != null && item.Sme.HasValue && item.Cd != null)
                                    {
                                        // create a new SME
                                        var sme = AdminShellUtil.CreateSubmodelElementFromEnum(
                                            item.Sme.Value,
                                            defaultHelper: Options.Curr.GetCreateDefaultHelper());
                                        if (sme == null)
                                        {
                                            Log.Singleton.Error("Creating type provided by SMT attributes.");
                                            return new AnyUiLambdaActionNone();
                                        }

                                        // populate by SMT attributes
                                        item.SmtRec.PopulateReferable(sme, item.Cd);

                                        // add & confirm
                                        if (sme != null)
                                        {
                                            smeList = smeList ?? new List<T>();
                                            smeList.Add(sme);
                                            setOutput(smeList);

                                            this.AddDiaryEntry(sme, new DiaryEntryStructChange(
                                                StructuralChangeReason.Create));

                                            // statistics
                                            lastSme = sme;
                                            itemsAdded++;
                                        }
                                    }
                                }

                        // finalize
                        if (itemsAdded > 0)
                            Log.Singleton.Info($"{itemsAdded} elements guided by SMT were added.");

                        if (lastSme != null)
                            return new AnyUiLambdaActionRedrawAllElements(nextFocus: lastSme, isExpanded: true);
                    }

                    return new AnyUiLambdaActionNone();
                },
                // CLAUDE
                stylePack: stylePack);
        }

        public static Tuple<Aas.ISubmodel, Aas.IReference> DispEditHelperCreateSubmodelFromSmtSamm(
            PackageCentral.PackageCentral packages,
            Aas.IEnvironment env,
            Aas.IConceptDescription rootCd,
            bool createChilds)
        {
            // access
            if (packages == null || env == null || rootCd == null)
                return null;

            // create a Submodel and link it to the first AAS
            var submodel = new Aas.Submodel(
                idShort: rootCd.IdShort,
                id: "" + AdminShellUtil.GenerateIdAccordingTemplate(Options.Curr.TemplateIdSubmodelInstance),
                administration: rootCd.Administration?.Copy(),
                semanticId: rootCd.GetCdReference());
            env.Add(submodel);

            var aas1 = env?.AssetAdministrationShells?.FirstOrDefault();
            Aas.IReference smres = null;
            if (aas1 != null)
            {
                smres = submodel.GetReference();
                aas1.Add(smres);
            }

            // lambda to recurse
            int numAdded = 0;
            int numErrors = 0;
            Func<Aas.IConceptDescription, List<Aas.ISubmodelElement>> lambdaCreateSmes = null;
            lambdaCreateSmes = (parentCd) =>
            {
                // start
                var res = new List<Aas.ISubmodelElement>();
                if (parentCd?.Id == null)
                    return res;

                // childs?
                var childInfo = DispSmeListAddNewCheckForSmtItems(
                    packages, basedOnSemanticId: parentCd.GetCdReference());

                // try to create
                foreach (var ci in childInfo)
                {
                    // get item?
                    if (!(ci.Tag is DispSmeListAddNewSmtItemRecord item))
                        continue;

                    // create a new SME
                    var sme = AdminShellUtil.CreateSubmodelElementFromEnum(
                        item.Sme.Value,
                        defaultHelper: Options.Curr.GetCreateDefaultHelper());
                    if (sme == null)
                    {
                        Log.Singleton.Error("Creating type provided by SMT attributes.");
                        numErrors++;
                        continue;
                    }

                    // populate by SMT attributes
                    item.SmtRec.PopulateReferable(sme, item.Cd);

                    // add
                    res.Add(sme);
                    numAdded++;

                    // recurse
                    if (createChilds)
                    {
                        var childs2 = lambdaCreateSmes(item.Cd);
                        if (childs2 != null)
                            foreach (var c2 in childs2)
                                sme.Add(c2);
                    }
                }

                // result
                return res;
            };

            // into Submodel?
            submodel.SubmodelElements = new List<ISubmodelElement>();
            submodel.SubmodelElements.AddRange(lambdaCreateSmes(rootCd));

            // info
            Log.Singleton.Info($"Added {numAdded}. {numErrors} errors.");

            // ok 
            return new Tuple<ISubmodel, IReference>(submodel, smres);
        }

    }
}