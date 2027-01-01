---
paths:
  - "src/AasxPlugin*/**"
  - "src/AasxIntegrationEmptySample/**"
---

# Plugins

Plugins: Projects defining a .NET DLL based plugin interface (based on AasxIntegrationBase.IAasxPluginInterface). Each plugin shall only access projects from base code, data store and functional libaries.

Note: The references in this sections are only for reference. Inspect only, if working on particular Submodel/ Plugin is required.
-- AasxIntegrationEmptySample: Best practice example. To be copied and modified.
-- AasxPluginAdvancedTextEditor: Wrapping AvalonEdit based on SharpDevelop. Idea is to provide support in editing AAS Blobs in XML/ JSON/ script code with syntax highlighting.
-- AasxPluginAssetInterfaceDesc: SMT AssetInterfaceDescription, including data access via OPC UA/ MQTT/ REST/ MODBUS/ BACnet. See: https://industrialdigitaltwin.org/en/wp-content/uploads/sites/2/2026/10/IDTA-02017_Submodel_Asset-Interfaces-Description.pdf
-- AasxPluginBomStructure: Editing and visualization (see MSAGL) of bill-of-material structures, see: https://industrialdigitaltwin.org/wp-content/uploads/2023/04/IDTA-02011-1-0_Submodel_HierarchicalStructuresEnablingBoM.pdf
-- AasxPluginContactInformation: Editing and visualization of contact information, see: https://industrialdigitaltwin.org/en/wp-content/uploads/sites/2/2022/10/IDTA-02002-1-0_Submodel_ContactInformation.pdf
-- AasxPluginDigitalNameplate: Visualization of the contents of SMT digital nameplate, see: https://industrialdigitaltwin.org/en/wp-content/uploads/sites/2/2026/12/IDTA-02006-4-0_Submodel_Digital-Nameplate.pdf
-- AasxPluginDocumentShelf: Editing and visualization of SMT Handover documentation, see: https://industrialdigitaltwin.org/en/wp-content/uploads/sites/2/2025/07/IDTA-02004-2-0_Submodel_Handover-Documentation.pdf
-- AasxPluginExportTable: Import and export of table data in text/ LaTex/ Word/ Excel formats. Export of UML class diagrams in PlantUml. Export of SMT specifications in AsciiDoc.
-- AasxPluginGenericForms: Arbitrary Submodel (templates) could be used to generate a JSON based form description. This form description could be looked up by semanticIds and used to edit the Submodels based on these semanticIds.
-- AasxPluginImageMap: Will look for a especially annotated image file. Will provide a graphical view on that image and will allow editing certain region of interest (polygons!, circles!) to automate navigation within AASPE.
-- AasxPluginKnownSubmodels: Maintains an options file with semanticId definitions in order to recognize known Submodel templpates (SMT). Will provide a visual info screen for these.
-- AasxPluginMtpViewer: Wrapper for WpfMtpControl to show MTP files, see: https://industrialdigitaltwin.org/wp-content/uploads/2022/10/IDTA-02001-1-0_Submodel_MTP.pdf
-- AasxPluginPlotting: Plotting of line charts according to stored time series data; also: event treggered update of those charts. See: https://industrialdigitaltwin.org/wp-content/uploads/2023/03/IDTA-02008-1-1_Submodel_TimeSeriesData.pdf
-- AasxPluginProductChangeNotifications: UI presentation of the contents of SMT product change notifications, see: https://industrialdigitaltwin.org/en/wp-content/uploads/sites/2/2026/04/IDTA_02036_Submodel_ProductChangeNotifications.pdf
-- AasxPluginSmdExporter: Export of simulation model related data
-- AasxPluginTechnicalData: UI presentation of technical data items, see: https://industrialdigitaltwin.org/wp-content/uploads/2025/03/IDTA-02003_Generic-Frame-for-Technical-Data.pdf
-- AasxPluginUaNetClient: Interface to AasxOpcUa2Client, allowing other plug-ins to access OPC UA online data
-- AasxPluginWebBrowser: Plug-in wrapping the Chromium browser and rendering it to WPF; allowing to exclude ~100 MB of binary data from the AASPE core functionality
