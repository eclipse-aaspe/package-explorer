/*
Copyright (c) 2022 Festo SE & Co. KG <https://www.festo.com/net/de_de/Forms/web/contact_international>
Author: Michael Hoffmeister

Copyright (c) 2022 Phoenix Contact GmbH & Co. KG <>
Author: Andreas Orzelski

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/

using AasxIntegrationBase;
using AasxPackageExplorer;
using AnyUi;
using Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Aas = AasCore.Aas3_2;

// ReSharper disable MethodHasAsyncOverload

namespace AasxPackageLogic
{
    /// <summary>
    /// This class sits above the abstract dialogs and attaches scripting the abstract functions.
    /// </summary>
    public class MainWindowScripting : MainWindowAnyUiDialogs, IAasxScriptRemoteInterface
    {
        public enum ScriptSelectRefType { None = 0, This, AAS, SM, SME, CD, Plugin };

        public enum ScriptSelectAdressMode { None = 0, First, Next, Prev, idShort, semanticId };
        protected static string[] _allowedSelectAdressMode = {
            "First", "Next", "Prev", "idShort", "semanticId"
        };

        protected Aas.IAssetAdministrationShell _currentAas = null;
        protected Aas.ISubmodel _currentSm = null;
        protected Aas.IConceptDescription _currentCd = null;
        protected ScriptSelectRefType _lastRefType = ScriptSelectRefType.None;

        protected Tuple<Aas.IReferable, object> SelectEvalObjectDirect(
            ScriptSelectRefType refType, ScriptSelectAdressMode adrMode)
        {
            //
            // Try gather some selection states
            //

            // something to select
            var pm = PackageCentral?.Main?.AasEnv;
            if (pm == null)
            {
                Log.Singleton.Error("Script: Select: No main package AAS environment available!");
                return null;
            }

            if (refType == ScriptSelectRefType.This)
            {
                switch (_lastRefType)
                {
                    case ScriptSelectRefType.AAS:
                        return new Tuple<Aas.IReferable, object>(_currentAas, _currentAas);
                    case ScriptSelectRefType.SM:
                        return new Tuple<Aas.IReferable, object>(_currentSm, _currentSm);
                    case ScriptSelectRefType.CD:
                        return new Tuple<Aas.IReferable, object>(_currentCd, _currentCd);
                    default:
                        Log.Singleton.Error("Script: Select This: No prior Select() of Referable available. Aborting!");
                        return null;

                }
            }

            if (adrMode == ScriptSelectAdressMode.First)
            {
                if (refType == ScriptSelectRefType.AAS)
                {
                    _currentAas = pm.AllAssetAdministrationShells().FirstOrDefault();
                    if (_currentAas == null)
                    {
                        Log.Singleton.Error("Script: Select: No AssetAdministrationShells in Environment!");
                        return null;
                    }
                    _lastRefType = refType;
                    return new Tuple<Aas.IReferable, object>(_currentAas, _currentAas);
                }

                if (refType == ScriptSelectRefType.SM)
                {
                    if (_currentAas == null || _currentAas?.SubmodelCount() < 1)
                    {
                        Log.Singleton.Error("Script: Select: Current AAS does not have Submodels!");
                        return null;
                    }
                    _currentSm = pm.FindSubmodel(_currentAas.Submodels.FirstOrDefault());
                    _lastRefType = refType;
                    return new Tuple<Aas.IReferable, object>(_currentSm, _currentSm);
                }

                if (refType == ScriptSelectRefType.SME)
                {
                    if (_currentSm == null || _currentSm?.SubmodelElements == null || _currentSm.SubmodelElements.Count < 1)
                    {
                        Log.Singleton.Error("Script: Select: Current Submodel does not have SubmodelElements!");
                        return null;
                    }
                }

                if (refType == ScriptSelectRefType.CD)
                {
                    _currentCd = pm.AllConceptDescriptions().FirstOrDefault();
                    if (_currentCd == null)
                    {
                        Log.Singleton.Error("Script: Select: No ConceptDescriptions in Environment!");
                        return null;
                    }
                    _lastRefType = refType;
                    return new Tuple<Aas.IReferable, object>(_currentCd, _currentCd);
                }
            }

            //
            // Next
            //

            if (adrMode == ScriptSelectAdressMode.Next)
            {
                if (refType == ScriptSelectRefType.CD)
                {
                    var idx = pm?.ConceptDescriptions?.IndexOf(_currentCd);
                    if (_currentCd == null || idx == null
                        || pm.ConceptDescriptionCount() < 1
                        || idx.Value < 0 || idx.Value > pm.ConceptDescriptionCount() - 1)
                    {
                        Log.Singleton.Error("Script: For next CD, the selected CD is unknown " +
                            "or no next CD can be determined!");
                        return null;
                    }

                    if (idx.Value == pm.ConceptDescriptionCount() - 1)
                    {
                        // silently
                        return null;
                    }

                    _lastRefType = refType;
                    _currentCd = pm?.ConceptDescriptions[idx.Value + 1];
                    return new Tuple<Aas.IReferable, object>(_currentCd, _currentCd);
                }
            }

            // uups
            return null;
        }

        protected Tuple<Aas.IReferable, object> SelectEvalObjectIndirect(
            ScriptSelectRefType refType, ScriptSelectAdressMode adrMode)
        {
            //
            // Indirect mode: use and move the user selected item (slow, diffi
            // Try gather some selection states
            //

            // something to select
            var pm = PackageCentral?.Main?.AasEnv;
            if (pm == null)
            {
                Log.Singleton.Error("Script: Select: No main package AAS environment available!");
                return null;
            }

            // available elements in the environment
            var firstAas = pm.AllAssetAdministrationShells().FirstOrDefault();

            Aas.ISubmodel firstSm = null;
            if (firstAas != null)
                firstSm = pm.FindSubmodel(firstAas.AllSubmodels().FirstOrDefault());

            Aas.ISubmodelElement firstSme = null;
            if (firstSm != null && firstSm.SubmodelElements != null && firstSm.SubmodelElements.Count > 0)
                firstSme = firstSm.SubmodelElements[0];

			var firstCd = pm.AllConceptDescriptions().FirstOrDefault();

			// TODO (MIHO, 2022-12-16): Some cases are not implemented

			// selected items by user
			var siThis = MainWindow?.GetDisplayElements()?.GetSelectedItem();
            var siSM = siThis?.FindFirstParent(
                    (ve) => ve is VisualElementSubmodelRef, includeThis: true) as VisualElementSubmodelRef;
            var siAAS = siThis?.FindFirstParent(
                    (ve) => ve is VisualElementAdminShell, includeThis: true) as VisualElementAdminShell;
			var siCD = siThis?.FindFirstParent(
					(ve) => ve is VisualElementConceptDescription, includeThis: true) as VisualElementConceptDescription;
#if later
            var siSME = siThis?.FindFirstParent(
                    (ve) => ve is VisualElementSubmodelElement, includeThis: true);
#endif

			//
			// This
			//

			if (refType == ScriptSelectRefType.This)
            {
                // just return as Referable
                return new Tuple<Aas.IReferable, object>(
                    siThis?.GetDereferencedMainDataObject() as Aas.IReferable,
                    siThis?.GetMainDataObject()
                );
            }

            //
            // First
            //

            if (adrMode == ScriptSelectAdressMode.First)
            {
                if (refType == ScriptSelectRefType.AAS)
                {
                    if (firstAas == null)
                    {
                        Log.Singleton.Error("Script: Select: No AssetAdministrationShells available!");
                        return null;
                    }
                    return new Tuple<Aas.IReferable, object>(firstAas, firstAas);
                }

                if (refType == ScriptSelectRefType.SM)
                {
                    if (siAAS?.theAas != null)
                    {
                        var smr = siAAS.theAas.AllSubmodels().FirstOrDefault();
                        var sm = pm.FindSubmodel(smr);
                        if (sm == null)
                        {
                            Log.Singleton.Error("Script: AAS selected, but no Submodel found!");
                            return null;
                        }
                        return new Tuple<Aas.IReferable, object>(sm, smr);
                    }

                    if (firstAas != null)
                    {
                        var smr = firstAas.AllSubmodels().FirstOrDefault();
                        var sm = pm.FindSubmodel(smr);
                        if (sm == null)
                        {
                            Log.Singleton.Error("Script: first AAS taken, but no Submodel found!");
                            return null;
                        }
                        return new Tuple<Aas.IReferable, object>(sm, smr);
                    }
                }

                if (refType == ScriptSelectRefType.SME)
                {
                    if (siSM?.theSubmodel?.SubmodelElements != null
                        && siSM?.theSubmodel?.SubmodelElements.Count > 0)
                    {
                        var sme = siSM?.theSubmodel?.SubmodelElements.FirstOrDefault();
                        if (sme != null)
                            return new Tuple<Aas.IReferable, object>(sme, sme);
                    }

                    if (firstSme != null)
                    {
                        return new Tuple<Aas.IReferable, object>(firstSme, firstSme);
                    }
                }

                if (refType == ScriptSelectRefType.Plugin)
                {
                    // search the first plugin
                    var siPE = siSM?.Members?.FirstOrDefault((si) => si is VisualElementPluginExtension);
                    if (siPE != null && siPE is VisualElementPluginExtension siPEPE)
                    {
                        return new Tuple<Aas.IReferable, object>(siPEPE.theReferable, siPEPE.GetMainDataObject());
                    }
                }

				if (refType == ScriptSelectRefType.CD)
				{
					if (firstCd == null)
					{
						Log.Singleton.Error("Script: Select: No ConceptDescriptions available!");
						return null;
					}
					return new Tuple<Aas.IReferable, object>(firstCd, firstCd);
				}
			}

            //
            // Next
            //

            if (adrMode == ScriptSelectAdressMode.Next)
            {
                if (refType == ScriptSelectRefType.AAS)
                {
                    var idx = pm?.AssetAdministrationShells?.IndexOf(siAAS?.theAas);
                    if (siAAS?.theAas == null || idx == null
                        || idx.Value < 0 || idx.Value >= pm.AssetAdministrationShellCount() - 1)
                    {
                        Log.Singleton.Error("Script: For next AAS, the selected AAS is unknown " +
                            "or no next AAS can be determined!");
                        return null;
                    }
                    var aas = pm?.AssetAdministrationShells[idx.Value + 1];
                    return new Tuple<Aas.IReferable, object>(aas, aas);
                }

                if (refType == ScriptSelectRefType.SM)
                {
                    var idx = siAAS?.theAas?.Submodels?.IndexOf(siSM?.theSubmodelRef);
                    if (siAAS?.theAas?.Submodels == null
                        || siSM?.theSubmodel == null
                        || siSM?.theSubmodelRef == null
                        || idx == null
                        || idx.Value < 0 || idx.Value >= siAAS.theAas.SubmodelCount())
                    {
                        // complain
                        Log.Singleton.Error("Script: For next SM, the selected AAS/ SM is unknown " +
                            "or no next SM can be determined!");
                        return null;
                    }
                    if (idx.Value >= siAAS.theAas.SubmodelCount() - 1)
                    {
                        // return null without error, as this is "expected" behaviour
                        return null;
                    }

                    // make the step
                    var smr = siAAS.theAas.SubmodelByIndex(idx.Value + 1);
                    var sm = pm.FindSubmodel(smr);
                    if (sm == null)
                    {
                        Log.Singleton.Error("Script: For next SM, a SubmodelRef does not have a SM!");
                        return null;
                    }
                    return new Tuple<Aas.IReferable, object>(sm, smr);
                }

				if (refType == ScriptSelectRefType.CD)
				{
					var idx = pm?.ConceptDescriptions?.IndexOf(siCD?.theCD);
					if (siCD?.theCD == null || idx == null
						|| idx.Value < 0 || idx.Value >= pm.ConceptDescriptionCount() - 1)
					{
						Log.Singleton.Error("Script: For next CD, the selected CD is unknown " +
							"or no next CD can be determined!");
						return null;
					}
					var cd = pm?.ConceptDescriptions[idx.Value + 1];
					return new Tuple<Aas.IReferable, object>(cd, cd);
				}
			}

            //
            // Prev
            //

            if (adrMode == ScriptSelectAdressMode.Prev)
            {
                if (refType == ScriptSelectRefType.AAS)
                {
                    var idx = pm?.AssetAdministrationShells?.IndexOf(siAAS?.theAas);
                    if (siAAS?.theAas == null || idx == null
                        || idx.Value <= 0 || idx.Value >= pm.AssetAdministrationShellCount())
                    {
                        Log.Singleton.Error("Script: For previos AAS, the selected AAS is unknown " +
                            "or no previous AAS can be determined!");
                        return null;
                    }
                    var aas = pm?.AssetAdministrationShells[idx.Value - 1];
                    return new Tuple<Aas.IReferable, object>(aas, aas);
                }

                if (refType == ScriptSelectRefType.SM)
                {
                    var idx = siAAS?.theAas?.Submodels?.IndexOf(siSM?.theSubmodelRef);
                    if (siAAS?.theAas?.Submodels == null
                        || siSM?.theSubmodel == null
                        || siSM?.theSubmodelRef == null
                        || idx == null
                        || idx.Value < 0 || idx.Value >= siAAS.theAas.SubmodelCount())
                    {
                        // complain
                        Log.Singleton.Error("Script: For prev SM, the selected AAS/ SM is unknown " +
                            "or no prev SM can be determined!");
                        return null;
                    }
                    if (idx.Value <= 0)
                    {
                        // return null without error, as this is "expected" behaviour
                        return null;
                    }

                    // make the step
                    var smr = siAAS.theAas.SubmodelByIndex(idx.Value - 1);
                    var sm = pm.FindSubmodel(smr);
                    if (sm == null)
                    {
                        Log.Singleton.Error("Script: For prev SM, a SubmodelRef does not have a SM!");
                        return null;
                    }
                    return new Tuple<Aas.IReferable, object>(sm, smr);
                }

				if (refType == ScriptSelectRefType.CD)
				{
					var idx = pm?.ConceptDescriptions?.IndexOf(siCD?.theCD);
					if (siCD?.theCD == null || idx == null
						|| idx.Value < 1 || idx.Value >= pm.ConceptDescriptionCount())
					{
						Log.Singleton.Error("Script: For previous CD, the selected CD is unknown " +
							"or no previous CD can be determined!");
						return null;
					}
					var cd = pm?.ConceptDescriptions[idx.Value - 1];
					return new Tuple<Aas.IReferable, object>(cd, cd);
				}
			}

            // Oops!
            return null;
        }

        protected ScriptSelectRefType GetScriptRefType(string refTypeName)
        {
            ScriptSelectRefType res = ScriptSelectRefType.None;

            switch (refTypeName.Trim().ToLower())
            {
                case "this":
                    res = ScriptSelectRefType.This;
                    break;
                case "aas":
                case "assetadministrationshell":
                    res = ScriptSelectRefType.AAS;
                    break;
                case "sm":
                case "submodel":
                    res = ScriptSelectRefType.SM;
                    break;
                case "sme":
                case "submodelelement":
                    res = ScriptSelectRefType.SME;
                    break;
                case "cd":
                case "conceptdescription":
                    res = ScriptSelectRefType.CD;
                    break;
                case "plugin":
                    res = ScriptSelectRefType.Plugin;
                    break;
            }
            
            return res;
        }

        Aas.IReferable IAasxScriptRemoteInterface.Select(object[] args)
        {
            // access
            if (args == null || args.Length < 1
                || !(args[0] is string refTypeName))
            {
                Log.Singleton.Error("Script: Select: Referable type missing!");
                return null;
            }

            // start from the beginning of the args
            int argI = 0;

            // check if Referable Type is ok
            var refType = GetScriptRefType(refTypeName);

            if (refType == ScriptSelectRefType.None)
            {
                Log.Singleton.Error("Script: Select: Referable type invalid!");
                return null;
            }

            // next arguments
            argI++;

            // check adress mode is ok
            ScriptSelectAdressMode adrMode = ScriptSelectAdressMode.None;

            if (refType != ScriptSelectRefType.This)
            {
                if (argI >= args.Length
                    || !(args[argI] is string adrModeName))
                {
                    Log.Singleton.Error("Script: Select: Address mode missing!");
                    return null;
                }

                for (int i = 0; i < _allowedSelectAdressMode.Length; i++)
                    if (_allowedSelectAdressMode[i].ToLower().Trim() == adrModeName.Trim().ToLower())
                        adrMode = ScriptSelectAdressMode.First + i;
                if (adrMode == ScriptSelectAdressMode.None)
                {
                    Log.Singleton.Error("Script: Select: Adressing mode invalid!");
                    return null;
                }
                
                // next arguments
                argI++;
            }

            // still some options two go?
            var directMode = false;
            while (argI < args.Length)
            {
                var foundArg = false;
                if (argI < args.Length - 1 && args[argI] is string flag && args[argI+1] is bool bv)
                {
                    if (flag.Trim().ToLower() == "direct")
                    {
                        directMode = bv;
                        foundArg = true;
                        argI += 2;
                    }
                }

                if (!foundArg)
                {
                    Log.Singleton.Error("Script: Select: Unknown argument {0}. Aborting!", "" + args[argI]);
                    return null;
                }
            }

            // execute evaluation
            var selEval = (directMode) ? SelectEvalObjectDirect(refType, adrMode) : SelectEvalObjectIndirect(refType, adrMode);

            // well-defined result?
            if (directMode && selEval?.Item1 != null)
            {
                // directly return, no screen update!
                return selEval.Item1;
            }
            else
            if (selEval != null && selEval.Item1 != null && selEval.Item2 != null)
            {
                if (refType == ScriptSelectRefType.CD)
                    MainWindow?.GetDisplayElements()?.ExpandAllItems();

				MainWindow?.GetDisplayElements()?.ClearSelection();
                MainWindow?.GetDisplayElements()?.TrySelectMainDataObject(selEval.Item2, wishExpanded: true);
                return selEval.Item1;
            }

            // nothing found
            return null;
        }

        Aas.IReferable[] IAasxScriptRemoteInterface.SelectAll(object[] args)
        {
            // access
            if (args == null || args.Length < 1
                || !(args[0] is string refTypeName))
            {
                Log.Singleton.Error("Script: SelectAll: Referable type missing!");
                return new IReferable[0];
            }

            // check if Referable Type is ok
            var refType = GetScriptRefType(refTypeName);

            if (!(refType == ScriptSelectRefType.AAS
                  || refType == ScriptSelectRefType.SM
                  || refType == ScriptSelectRefType.CD))
            {
                Log.Singleton.Error("Script: SelectAll: Referable type invalid (no AAS, SM, CD)!");
                return new IReferable[0];
            }

            // something to select
            var pm = PackageCentral?.Main?.AasEnv;
            if (pm == null)
            {
                Log.Singleton.Error("Script: SelectAll: No main package AAS environment available!");
                return new IReferable[0];
            }

            // ok
            if (refType == ScriptSelectRefType.AAS)
                return pm.AllAssetAdministrationShells().ToArray();

            if (refType == ScriptSelectRefType.SM)
                return pm.AllSubmodels().ToArray();

            if (refType == ScriptSelectRefType.CD)
                return pm.AllConceptDescriptions().ToArray();

            return new IReferable[0];
        }

        public async Task<int> Tool(
            object[] args,
            Action<object> lambdaDone)
        {
            if (args == null || args.Length < 1 || !(args[0] is string toolName))
            {
                Log.Singleton.Error("Script: Invoke Tool: Toolname missing");
                return -1;
            }

            // name of tool, find it
            var foundMenu = MainWindow?.GetMainMenu();
            var mi = foundMenu.FindName(toolName);
            if (mi == null)
            {
                foundMenu = MainWindow?.GetDynamicMenu();
                mi = foundMenu.FindName(toolName);
            }
            if (mi == null)
            {
                Log.Singleton.Error($"Script: Invoke Tool: Toolname invalid: {toolName}");
                return -1;
            }

            // create a ticket
            var ticket = new AasxMenuActionTicket()
            {
                MenuItem = mi,
                ScriptMode = true,
                ArgValue = new AasxMenuArgDictionary()
            };

            // go thru the remaining arguments and find arg names and values
            var argi = 1;
            while (argi < args.Length)
            {
                // get arg name
                if (!(args[argi] is string argname))
                {
                    Log.Singleton.Error($"Script: Invoke Tool: Argument at index {argi} is " +
                        $"not string type for argument name.");
                    return -1;
                }

                // find argname?
                var ad = mi.ArgDefs?.Find(argname);
                if (ad == null)
                {
                    Log.Singleton.Error($"Script: Invoke Tool: Argument at index {argi} is " +
                        $"not valid argument name.");
                    return -1;
                }

                // create arg value (not available is okay)
                object av = null;
                if (argi + 1 < args.Length)
                    av = args[argi + 1];

                // into ticket
                ticket.ArgValue.Add(ad, av);

                // 2 forward!
                argi += 2;
            }

            // invoke action
            await foundMenu.ActivateAction(mi, ticket, lambdaDone: lambdaDone);

            // perform UI updates if required
            if (ticket.UiLambdaAction != null && !(ticket.UiLambdaAction is AnyUiLambdaActionNone))
            {
                // add to "normal" event queue
                MainWindow.AddWishForToplevelAction(ticket.UiLambdaAction);
            }

            return 0;
        }

        async Task<bool> IAasxScriptRemoteInterface.Location(object[] args)
        {
            // access
            if (args == null || args.Length < 1 || !(args[0] is string cmd))
                return false;

            // delegate
            await CommandBinding_GeneralDispatchAnyUiDialogs(
                "location" + cmd.Trim().ToLower(),
                null,
                ticket: new AasxMenuActionTicket());
            return true;
        }

        /// <summary>
        /// Take a screenshot and save to file
        /// </summary>
        public void TakeScreenshot(string filename = "noname")
        {
            // just pass on
            MainWindow?.SaveScreenshot(filename);
        }

    }
}
