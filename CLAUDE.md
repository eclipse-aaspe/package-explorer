# Claude.md for AasxPackageExplorer

## Aim of the application

AasxPackageExplorer (AASPE) is a set of apps designed as a tool box to edit the Asset Administration Shell (AAS) as being specified by the IDTA.

Major design goals from user point of view:
* edit and demonstrate the structure and features of the AAS, following https://industrialdigitaltwin.io/aas-specifications/index/home/index.html
* provide un-biased access to each feature of the AAS to test it out
* edit AAS as proof-of-concept, before going into production of vast numbers of AASes
* demonstrate the structure and contents of important Submodel templates (SMT)
* particularily, provide (as plug-ins) a number of previews of SMT to demonstrate, which information/ business cases are covered by the SMTs
* access both file-based AAS as well as AAS repositories/ regstries, as specified in https://industrialdigitaltwin.io/aas-specifications/IDTA-01002/v3.2.1/index.html
* allow the editing of SMT specifications on basis of a AASX-to-AsciiDoc generation tool chain
* demonstrate the business logic approach to AAS contents, using object oriented mappers and provision of classes to manage predefined ConceptDescriptions and semanticIds.

## Plug-in approach

In order to demonstrate the extensibility of the framework, many functionalities are realized as plug-ins. 
The idea is, that only the main application, menu structure, editing of the meta-model etc. are in the main application.
Business related logic, like Submodel templates or importing/ exporting file formats are in the plugins.
Also servers shall be realized as plug-ins.

## Multi-platform approach by "AnyUI"

Following the demonstration and editing approach, the idea is to define editing and visualization of contents once and to render it to multiple platforms:
(1) AASPE shall be implemented by using Microsoft .NET. All main assets shall be "pure" .NET. In order to be open to contributors, a Visual Studion solution shall allow mainting large parts of the apps using the integrated tool chain in Visual Studio (always newest version).
(2) The historic main focus lies on the WPF (Windows presentation foundation) application. It shall provide all features, be stable and perfomant.
(3) The "BlazorExplorer" is a Blazor-based application which could be served centrally and be accessed by clients using web-browsers (preferably Chrome). It could also help people (locally) with macOS computers.
(4) The newest challenge is the "MAUI Explorer", which could longterm replace the WPF application, but in short/ medium term, it shall provide access to people with Android mobiles/ tablets, iOS mobiles/ tablets and mac OS computers. For these platform, a severe limitations of the feature set/ editing performance is accepted.

Technically, AnyUI is realized by having a technology-independent class hierarchy of UI widgets, which is strongly influenced by the defintions of the WPF framework elements.
Most of the UI code in AASPE creates these technology-independent widget hierarchies and a platform specific rendering transforms these to WPF, Blazor (HTML) and MAUI widget hierachies.
Callbacks are realized by using anonymous lambdas which are given directly when "declaring" (creating) the technology-independent widget. This is found to be very convenient, especially to realize "localized" business code (all aspects of a data entity are nearby the same piece of source-code). This principle shall be maintained.

## Organization of source-code tree

Everything is maintained in a Visual Studio (VS) solution.
Right now, the organization of the file-system tree is quite flat, the tree of hierarchy is maintained by the VS solution.

- Base code: Section holding basic libraries, to be used by all other pieces of software. Idea is, that also other applications could use these projects (nugets?).
-- AasCore.Aas3_1: source classes of the AAS meta-model V3.1 and serializations, as provided by: https://github.com/eclipse-aascw/aas-core3.1-csharp. Manually extended by required interfaces and attributes!
-- AasCore.Aas3_2: (newest branches, not on this branch) source classes of the AAS meta-model V3.1 and serializations, as provided by:  https://github.com/eclipse-aascw/aas-core3.2-csharp. Manually extended by some single attributes, where a source code generator generates partial classes to extend the aas core works.
-- AasxCore.Samm2_2_0: Provided classes to handle SAMM (semantic aspect meta model), as defined here: https://github.com/eclipse-esmf/esmf-semantic-aspect-meta-model
-- AasxCsharpLibrary: Library encapsulating Aas3.1 and Aas3.2 as well as older version and allow reading/ writing AASX package files and XML/ JSON formats. All other functionalitis shall use AasxCsharpLibrary.
-- AnyUI: technology-independent class hierarchy of UI widgets and definition of user dialogues.
-- AasxIntegrationBase: Definition of plug-in interfaces, general options handling, user forms based on AnyUI technology.
-- AasxIntegrationBaseGdi: Helper classes for WPF/ GDI image handling etc.
-- AasxIntegrationBaseMaui: Helper classes for MAUI image and windows handling etc.
-- AasxSourceGenerators: (not on this branch) Roslyn source generators for Aas3_2 partial classes.

- DataStore: Section holding libraries, which define storage of semanticId-related information. Idea is, that also other applications could use these projects (nugets?).
-- AasxPredefinedConcepts: Project providing many, many (!) classes and instances for storing mappings, semanticIds and ConceptDescriptions defined by multiple Submodel templates (SMT) in multiple versions. 

- FunctionalLibs: Libraries providing data access and functionalities with respect to furthers standards, technologies
-- AasxAmlImExport: Import and export of AAS structures defined in AutomationML standard.
-- AasxBammRdfImExport: Import and export of AAS structures defined in BAMM/ SAMM structures and RDF/Turtle (.ttl) file format.
-- AasxDictionaryImport: Import of AAS structures by accessing the ECLASS API: https://eclass.eu/support/technical-specification/data-model/-eclass-webservice
-- AasxDictionaryImport.Tests: some tests for it.
-- AasxFileServerRestLibrary: Forgotten remains of a REST server directly in AASPE. Not maintained anymore.
-- AasxFormatCst: Export of AAS structures for the import in Siemens team center.
-- AasxMqtt: MQTT server, not maintained.
-- AasxMqttClient: Provision and monitoring of AAS structures by subscribing to a broker. Working.
-- AasxOpcUa2Client: Access to OPC UA namespaces via OPC UA workstation UA client. Used by other code (AID and 
-- AasxOpenidClient: Functionalities related to IT security, JWT (java web token), keycloak, certificates, etc.
-- AasxSchemaExport: (old) JSON Schema export, export as value-only JSON and JSON schema files
-- AasxSignature: signing and validation of Submodels

- FunctionalUiLibs: Libraries with functionalities with respect to graphical visualizations
-- MsaglWpfControl: Visualization of (node) graphs, based on: https://www.microsoft.com/en-us/research/project/microsoft-automatic-graph-layout/
-- WpfMtpControl: WPF Rendering of MTP (module type package) for process industry: https://www.namur.net/de/arbeitsfelder-und-projektgruppen/fokusthemen/automatisierung-modularer-anlagen-mtp.html

- Plugins: Projects defining a .NET DLL based plugin interface (based on AasxIntegrationBase.IAasxPluginInterface). Each plugin shall only access projects from base code, data store and functional libaries.
Note: The list of plugins with links to the Submodel templates is in .claude/rules/plugins.md. Inspect only, if working on particular Submodel/ Plugin is required.

- ProgsCommandLine: Apps/ programs with command line interface
-- AasxToolkit: Outdated command line application to generate, import and export AASX file. Now substituted by the AASPE scripting functionalities.

- ProgsUserInterface: Apps/ programs with user interface
-- AasxPackageExplorer: Outer application frame for WPF application of AASPE; basically wrapping the UI logic of AasxWpfControlLibrary and the business logic of AasxPackageLogic
-- AasxPackageLogic: Definition of all functinality of the business logic of AASPE; intention is to always have the same business logic for WPF, MAUI, Blazor and even console applications. AasxPackageLogic also creates the technology-neutral AnyUI widget hierarchies for editing of AAS elements.
-- AasxWpfControlLibrary: WPF controls to render trees, windows, dialogues, etc.
-- WpfMtpVisuViewer: Development tool and wrapper of WpfMtpControl, to test rendering of MTP files.
-- WpfXamlTool: Development tool to play with XAML definitions
-- es6numberserializer, jsoncanonicalizer, SSIExtension: libraries used for the IT security functions. A liitle unclear.
-- BlazorExplorer: Outer application frame for the Blazor environment, wrapping the AasxPackageLogic but re-implementing the structures of AasxWpfControlLibrary. Most functions adhere to the variable/ function names in AasxWpfControlLibrary.
-- MauiExplorer: Outer application frame for MAUI environment for Android/ iOS/ macOS. 

## Exemplary walk thru of the functionalities

* An AAS content is loaded to the primary or secondary AAS package/ environment via command line, options file, "open file" dialogue or by retrieving contents from an AAS registry/ repository.
* User inspects/ browses the AAS element hierarchy, always activating a single element
* Element either triggers a plug-in to render contents specific to the semanticId of a Submodel, or
* Element triggers a view/ editing display of the AAS element data, depending on the "edit" flag in the workspace menu
* AasxPackageLogic builds an AnyUI widget hierarchy for view/ editing of the data, attaching lambda functions for data update and actions
* Platform specific code rendering the WPF, MAUI or Blazor widgets; contents presented to the user, callbacks attached/ re-routed to the lambda functions given by AasxPackageLogic
* AasxPackageLogic lambda function deciding how to store/ alter data structure and what to display next; causing re-rendering of tree and content panel
* Also: Modal window dialogues described first by AasxPackageLogic building AnyUI widget hierarchies, then presented via platform specific functinality, then giving back control to AasxPackageLogic sequence logic

## Architecture

- src/AasxPackageExplorer/UML/PackageExplorer-MainWindow_and_Menues.puml provides an overview on the architecture
- The architecture boundaries between BaseCode / DataStore / FunctionalLibs/ Plugins/ ProgsUserInterface shall be maintained
- particularly: Plugins shall only access BaseCode / DataStore / FunctionalLibs and normally shall not interconnect with other plugins
- particularly: Main applications shall be as lean as possible; larger libraries/ dependencies to be wrapped by a plugin
- Important: Maintain the AnyUI approach. Business logic shall be kept technology-neutral, platform specific rendering in the outside application frame

## Development roadmap for Claude assistence

The following development goals will be interesting to inspect/ help with Claude code assistence.

1. Make display of MAUI contents faster. When a AAS tree item is activated (e.g. Submodel), it takes 1-2 seconds until the contents are presented by MAUI. This is way too long for a vivid user experience. It will be the "go" or "no-go" for user acceptance of MAUI platform. About 100-200 UI elements are arranged by AnyUI in a quite complicated Grid widget hierarchy. Either break down to multiple pages. Or: find a faster way of rendering such complicated Grid widget hierarchy.
2. Complete MAUI style rendering in the call hierarchy of AasxPackageLogic. A "StylePack" entity is propagated along the call-tree, conveying UI styles down to the basic widget creation. Idea is to have different styles for mobile, tablet, PC application. This is implemented for Submodel and ConceptDescription, but also shall be implemented for SubmodelElement, AAS, .. pages.
3. Joining current branch of MAUI experimental rendering with the current 'normal' development branch, which already implements Aas3_2 meta model.
4. Review of the plug-in interface: It is homemade, but seems always to require that all plug-ins need to be recompiled very ofter. Are there alternatives? Is there best-practice or off-the-shelf?
5. Updating plug-ins to the latest versions of the corresponding Submodel template. This will require of adding new classes to the AasxPredefinedConcepts.
6. Also: Way to later/ lazy-load all the classes in AasxPredefinedConcepts?
7. Adding new Submodel template renderings as new plug-ins
8. Reviewing and restructuring the AAS Events handling and data flow and interfacing
9. Add a head-less, command line outer application frame to AasxPackageLogic. Allow some command line editing of AAS in console, think of: GNU debugger/ GDB. Extend the scripting language (AasxScript.cs) for this.
10. Implement test cases. Right now, unclear, how and which scope.

## Build and run

Run from the repository root. MAUI Explorer for Windows, Release:

    dotnet build maui-src/MauiExplorer/MauiExplorer.csproj -c Release -f net11.0-windows10.0.19041.0

* Expected result: 0 errors, but several hundred existing warnings. Report only new ones.
* Output: maui-src/MauiExplorer/bin/Release/net11.0-windows10.0.19041.0/win-x64/MauiExplorer.exe
* Solutions: maui-src/MauiExplorer.sln (MAUI) and src/AasxPackageExplorer.sln (WPF, Blazor, plugins)
* Most projects target .NET 11. The .NET 9 text in maui-src/Reame.MAUI.md is outdated.
* The only test project is src/AasxDictionaryImport.Tests. No tests cover MAUI or AnyUI.

## MAUI render path

Selecting a tree item runs through:
1. `MainPage.PrepareDispEditEntity` (maui-src/MauiExplorer/MainWindow/MainPage.xaml.cs)
2. `DispEditAasxEntityMaui.DisplayOrEditVisualAasxElement` (same folder): AasxPackageLogic builds the AnyUI stack, then one row is created per stack child
3. `AnyUiDisplayContextMaui.GetOrCreateMauiElement` (maui-src/MauiExplorer/AnyUi/AnyUiMaui.cs)
4. Render records per widget type (maui-src/MauiExplorer/AnyUi/AnyUiMaui_RenderRecs.cs)

## Working rules for Claude

* Plan first, get acknowledgement, then implement
* Maintain the architecture as given above
* Be aware of the upcoming development goals, but focus on the current one (see CLAUDE.local.md, if present).
* Do not read or edit unless asked: `obsolete/`, `src/AasxServer.DomainModelV3_0_RC02/`, and the very large `xmlization.cs`, `jsonization.cs`, `verification.cs` in `src/AasCore.Aas3_1/`. Search in them instead of reading them whole.
