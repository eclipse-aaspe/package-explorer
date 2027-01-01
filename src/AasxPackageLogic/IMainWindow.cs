/*
Copyright (c) 2019 Festo SE & Co. KG <https://www.festo.com/net/de_de/Forms/web/contact_international>
Author: Michael Hoffmeister

Copyright (c) 2019 Phoenix Contact GmbH & Co. KG <>
Author: Andreas Orzelski

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/


using AasxIntegrationBase;
using AasxPackageLogic;
using AasxPackageLogic.PackageCentral;
using AdminShellNS;
using AnyUi;
using System.Threading.Tasks;
using Aas = AasCore.Aas3_1;

namespace AasxPackageExplorer
{
    /// <summary>
    /// An 'real' main window needs to implement these interfaces, to allow underlying
    /// business logic to trigger important state changes visible to the user, 
    /// e.g. loading / switching.
    /// </summary>
    public interface IMainWindow
    {
        /// <summary>
        /// Gets the interface to the components which manages the AAS tree elements (middle section)
        /// </summary>
        IDisplayElements GetDisplayElements();

        /// <summary>
        /// Triggers update of display
        /// </summary>
        void UpdateDisplay();

        /// <summary>
        /// Clear AAS info, tree section, browser window
        /// </summary>
        void ClearAllViews();

        /// <summary>
        /// Clears the status line and pending errors.
        /// </summary>
        void StatusLineClear();

        /// <summary>
        /// Show log in a window / list perceivable for the user.
        /// </summary>
        void LogShow();

        /// <summary>
        /// Take a screenshot and save to file
        /// </summary>
        void SaveScreenshot(string filename = "noname");

        // CLAUDE
        /// <summary>
        /// Take a picture of the complete content panel (right side) and copy it to the system clipboard.
        /// </summary>
        /// <returns><c>false</c>, if not available for the application or not successful</returns>
        public Task<bool> ScreenshotContentToClipboardAsync()
        {
            return Task.FromResult(false);
        }

        /// <summary>
        /// Make sure the file repo is visible
        /// </summary>
		void UiShowRepositories(bool visible);

        /// <summary>
        /// Give a signal to redraw the repositories (because something has changed)
        /// </summary>
        public void RedrawRepositories();

        /// <summary>
        /// Redraw tree elements (middle), AAS entitty (right side)
        /// </summary>
        Task CommandExecution_RedrawAllAsync();

        /// <summary>
        /// Redraw window title, AAS info?, entity view (right), element tree (middle)
        /// </summary>
        /// <param name="keepFocus">Try remember which element was focussed and focus it after redrawing.</param>
        /// <param name="nextFocusMdo">Focus a new main data object attached to an tree element.</param>
        /// <param name="wishExpanded">If focussing, expand this item.</param>
        Task RedrawAllAasxElementsAsync(
            bool keepFocus = false,
            object nextFocusMdo = null,
            bool wishExpanded = true);

        /// <summary>
        /// Based on save information, will redraw the AAS entity (element) view (right).
        /// </summary>
        /// <param name="hightlightField">Highlight field (for find/ replace)</param>
        Task RedrawElementViewAsync(DispEditHighlight.HighlightFieldInfo hightlightField = null);

        // REFACTOR: for later refactoring
        /// <summary>
        /// Signal a redrawing and execute focussing afterwards.
        /// </summary>
        public void RedrawAllElementsAndFocus(object nextFocus = null, bool isExpanded = true);

        /// <summary>
        /// Checks, if any identifiable is tainted (modified). Helps asking the user if to save
        /// data before losing it.
        /// </summary>
        bool CheckIsAnyTaintedIdentifiableInMain();

        /// <summary>
        /// Large extend. Basially redraws everything after new package has been loaded.
        /// </summary>
        /// <param name="onlyAuxiliary">Only tghe AUX package has been altered.</param>
        Task RestartUIafterNewPackage(bool onlyAuxiliary = false, bool? nextEditMode = null);

        /// <summary>
        /// This function serve as a kind of unified contact point for all kind
        /// of business functions to trigger loading an item to PackageExplorer data 
        /// represented by an item of PackageCentral. This function triggers UI procedures.
        /// </summary>
        /// <param name="packItem">PackageCentral item to load to</param>
        /// <param name="takeOverEnv">Already loaded environment to take over (alternative 1)</param>
        /// <param name="loadLocalFilename">Local filename to read (alternative 2)</param>
        /// <param name="info">Human information what is loaded</param>
        /// <param name="onlyAuxiliary">Treat as auxiliary load, not main item load</param>
        /// <param name="doNotNavigateAfterLoaded">Disable automatic navigate to behaviour</param>
        /// <param name="takeOverContainer">Already loaded container to take over (alternative 3)</param>
        /// <param name="storeFnToLRU">Store this filename into last recently used list</param>
        /// <param name="indexItems">Index loaded contents, e.g. for animate of event sending</param>
        Task UiLoadPackageWithNew(
            PackageCentralItem packItem,
            AdminShellPackageEnvBase takeOverEnv = null,
            string loadLocalFilename = null,
            string info = null,
            bool onlyAuxiliary = false,
            bool doNotNavigateAfterLoaded = false,
            PackageContainerBase takeOverContainer = null,
            string storeFnToLRU = null,
            bool indexItems = false,
            bool preserveEditMode = false,
            bool? nextEditMode = null,
            bool autoFocusFirstRelevant = false);

        public Task<Aas.IIdentifiable> UiSearchRepoAndExtendEnvironmentAsync(
            AdminShellPackageEnvBase packEnv,
            Aas.IReference workRef = null,
            string fullItemLocation = null,
            bool trySelect = false);

        /// <summary>
        /// Check for menu switch and flush events, if required.
        /// </summary>
        public void CheckIfToFlushEvents();

        /// <summary>
        /// Returns the <c>AasxMenu</c> of the main menu of the application.
        /// Purpose: script automation
        /// </summary>
        public AasxMenu GetMainMenu();

        /// <summary>
        /// Returns the <c>AasxMenu</c> of the dynmaically built menu of the application.
        /// Purpose: script automation
        /// </summary>
        public AasxMenu GetDynamicMenu();

        /// <summary>
        /// Returns the quite concise script interface of the application
        /// to allow script automation.
        /// </summary>
        public IAasxScriptRemoteInterface GetRemoteInterface();

        /// <summary>
        /// Allows an other class to inject a lambda action.
        /// This will be perceived by the main window, most likely.
        /// </summary>
        void AddWishForToplevelAction(AnyUiLambdaActionBase action);

        /// <summary>
        /// If a button is provided to take over just edited fields, enable/ disable it.
        /// </summary>
        void TakeOverContentEnable(bool enabled);

        /// <summary>
        /// Will check, if <c>control</c> could be displayed in the display context on 
        /// right hand side.
        /// </summary>
        /// <param name="o"></param>
        public void DisplayExternalEntity(object control)
        {
        }

        /// <summary>
        /// Get the master widget for UI rendering in the entity area.
        /// </summary>
        /// <returns></returns>
        public object GetEntityMasterPanel()
        {
            return null;
        }

        /// <summary>
        /// Get the path, where to store app-related specific configuration/ data files.
        /// </summary>
        public string GetAppDataDirectory()
        {
            return null;
        }
    }
}