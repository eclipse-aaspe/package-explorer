/*
Copyright (c) 2018-2023 Festo SE & Co. KG <https://www.festo.com/net/de_de/Forms/web/contact_international>
Author: Michael Hoffmeister

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/

using System;
using System.Collections.Generic;
using AasxIntegrationBase;
using AasxIntegrationBaseGdi;
using AasxPredefinedConcepts;
using Aas = AasCore.Aas3_2;
using AdminShellNS;
using Extensions;
using AnyUi;
using System.Threading.Tasks;
using System.Reflection;
using System.Linq;

namespace AasxPluginDocumentShelf
{
    /// <summary>
    /// Representation of a VDI2770 Document or so ..
    /// </summary>
    public class DocumentEntity
    {
        public delegate void DocumentEntityEvent(DocumentEntity e);
        public Func<DocumentEntity, Task> DoubleClick = null;

        public delegate Task MenuClickDelegate(DocumentEntity e, string menuItemHeader, object tag);
        public event MenuClickDelegate MenuClick = null;

        public event DocumentEntityEvent DragStart = null;

        public enum SubmodelVersion { Default = 0, V10 = 1, V11 = 2, V12 = 3, V20 = 4 }

        public SubmodelVersion SmVersion = SubmodelVersion.Default;

        public string Title = "";
        public string Organization = "";
        public string FurtherInfo = "";
        public string[] CountryCodes;
        public FileInfo DigitalFile, PreviewFile;

#if USE_WPF
        public System.Windows.Controls.Viewbox ImgContainerWpf = null;
#endif
        public AnyUiImage ImgContainerAnyUi = null;
        public string ReferableHash = null;

        public List<Aas.ISubmodelElement> SourceElementsDocument = null;
        public List<Aas.ISubmodelElement> SourceElementsDocumentVersion = null;

        public string ImageReadyToBeLoaded = null; // adding Image to ImgContainer needs to be done by the GUI thread!!
        public string[] DeleteFilesAfterLoading = null;

        public enum DocRelationType { DocumentedEntity, RefersTo, BasedOn, Affecting, TranslationOf };
        public List<Tuple<DocRelationType, Aas.IReference>> Relations =
            new List<Tuple<DocRelationType, Aas.IReference>>();

        /// <summary>
        /// The parsing might add a dedicated, version-specific action to add.
        /// </summary>        
        public delegate bool AddPreviewFileDelegate(DocumentEntity e, string path, string contentType);

        public AddPreviewFileDelegate AddPreviewFile;

        public class FileInfo
        {
            public string Path = "";
            public string MimeType = "";

            public string AasId = "";
            public string SmId = "";
            public string IdShortPath = "";

            public FileInfo() { }

            public FileInfo(string aasId, string smId, Aas.IFile file)
            {
                Path = file?.Value;
                MimeType = file?.ContentType;
                AasId = aasId;
                SmId = smId;
                IdShortPath = file?.CollectIdShortPathByParent(separatorChar: '.', excludeIdentifiable: true);
            }
        }

        public DocumentEntity() { }

        public DocumentEntity(string Title, string Organization, string FurtherInfo, string[] LangCodes = null)
        {
            this.Title = Title;
            this.Organization = Organization;
            this.FurtherInfo = FurtherInfo;
            this.CountryCodes = LangCodes;
        }

        public async Task RaiseDoubleClick()
        {
            if (DoubleClick != null)
                await DoubleClick(this);
        }

        public async Task RaiseMenuClick(string menuItemHeader, object tag)
        {
            await MenuClick?.Invoke(this, menuItemHeader, tag);
        }

        public void RaiseDragStart()
        {
            DragStart?.Invoke(this);
        }

        /// <summary>
        /// This function needs to be called as part of tick-Thread in STA / UI thread
        /// </summary>
        public AnyUiBitmapInfo LoadImageFromPath(string fn)
        {
            // be a bit suspicous ..
            if (!System.IO.File.Exists(fn))
                return null;

            // convert here, as the tick-Thread in STA / UI thread
            try
            {
#if USE_WPF
                var bi = new BitmapImage(new Uri(fn, UriKind.RelativeOrAbsolute));

                if (ImgContainerWpf != null)
                {
                    var img = new Image();
                    img.Source = bi;
                    ImgContainerWpf.Child = img;
                }

                if (ImgContainerAnyUi != null)
                {
                    ImgContainerAnyUi.BitmapInfo = AnyUiHelper.CreateAnyUiBitmapInfo(bi);
                }
                return bi;
#else
                if (OperatingSystem.IsWindows())
                {
                    ImgContainerAnyUi.BitmapInfo = AnyUiGdiHelper.CreateAnyUiBitmapInfo(fn);
                }
#endif
            }
            catch (Exception ex)
            {
                LogInternally.That.SilentlyIgnoredError(ex);
            }
            return null;
        }

		/// <summary>
		/// This function needs to be called as part of tick-Thread in STA / UI thread
		/// </summary>
		public AnyUiBitmapInfo LoadImageFromResource(string path)
		{
			// convert here, as the tick-Thread in STA / UI thread
			try
			{
                if (OperatingSystem.IsWindows())
                {
                    ImgContainerAnyUi.BitmapInfo = AnyUiGdiHelper.CreateAnyUiBitmapFromResource(path,
                        assembly: Assembly.GetExecutingAssembly());
                }
			}
			catch (Exception ex)
			{
				LogInternally.That.SilentlyIgnoredError(ex);
			}
			return null;
		}
	}

    public class ListOfDocumentEntity : List<DocumentEntity>
    {
        private static DocuShelfSemanticConfig _semConfigV10 = DocuShelfSemanticConfig.Singleton;

        //
        // Default
        //

        public static ListOfDocumentEntity ParseSubmodelForV10(
            AdminShellPackageEnvBase thePackage,
            Aas.IAssetAdministrationShell aas,
            Aas.ISubmodel subModel, AasxPluginDocumentShelf.DocumentShelfOptions options,
            string defaultLang,
            int selectedDocClass, AasxLanguageTuple selectedLanguage)
        {
            // set a new list
            var its = new ListOfDocumentEntity();

            // look for Documents
            if (subModel?.SubmodelElements != null)
                foreach (var smcDoc in
                    subModel.SubmodelElements.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                        _semConfigV10.SemIdDocument, MatchMode.Relaxed))
                {
                    // access
                    if (smcDoc == null || smcDoc.Value == null)
                        continue;

                    // look immediately for DocumentVersion, as only with this there is a valid List item
                    foreach (var smcVer in
                        smcDoc.Value.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                            _semConfigV10.SemIdDocumentVersion, MatchMode.Relaxed))
                    {
                        // access
                        if (smcVer == null || smcVer.Value == null)
                            continue;

                        //
                        // try to lookup info in smcDoc and smcVer
                        //

                        // take the 1st title
                        var title =
                            "" +
                            smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(_semConfigV10.SemIdTitle,
                            MatchMode.Relaxed)?.Value;

                        // could be also a multi-language title
                        foreach (var mlp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.MultiLanguageProperty>(
                                _semConfigV10.SemIdTitle, MatchMode.Relaxed))
                            if (mlp.Value != null)
                                title = mlp.Value.GetDefaultString(defaultLang);

                        // have multiple opportunities for orga
                        var orga =
                            "" +
                            smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                _semConfigV10.SemIdOrganizationOfficialName, MatchMode.Relaxed)?
                                .Value;
                        if (orga.Trim().Length < 1)
                            orga =
                                "" +
                                smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                    _semConfigV10.SemIdOrganizationName, MatchMode.Relaxed)?
                                    .Value;

                        // class infos
                        var classId =
                            "" +
                            smcDoc.Value.FindFirstSemanticIdAs<Aas.Property>(
                                _semConfigV10.SemIdDocumentClassId, MatchMode.Relaxed)?.Value;

                        // collect country codes
                        var countryCodesStr = new List<string>();
                        var countryCodesEnum = new List<AasxLanguageTuple>();
                        foreach (var cclp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(_semConfigV10.SemIdLanguage,
                            MatchMode.Relaxed))
                        {
                            // language code
                            var candidate = "" + cclp.Value;
                            if (candidate.Length < 1)
                                continue;

                            // convert to country codes and add
                            var le = AasxLanguageHelper.Languages.FindByLang(candidate).FirstOrDefault();
                            if (le != null)
                            {
                                countryCodesEnum.Add(le);
                                countryCodesStr.Add(le.CountryCode);
                            }
                        }

                        // evaluate, if in selection
                        var okDocClass =
                            selectedDocClass < 1 || classId.Trim().Length < 1 ||
                            classId.Trim()
                                .StartsWith(
                                    DefinitionsVDI2770.GetDocClass(
                                        (DefinitionsVDI2770.Vdi2770DocClass)selectedDocClass));

                        var okLanguage =
                            selectedLanguage == null
                            || (selectedLanguage.IsAny() == true
                                // make only exception, if no language not all (not only the preferred
                                // of LanguageSelectionToISO639String) are in the property
                                || countryCodesStr.Count < 1
                                || countryCodesEnum.Count((cc) => cc.LangCode?.ToLower().Trim()
                                    == selectedLanguage.LangCode?.ToLower().Trim()) > 0);

                        if (!okDocClass || !okLanguage)
                            continue;

                        // further info
                        var further = "";
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                                _semConfigV10.SemIdDocumentVersionIdValue))
                            further += "\u00b7 version: " + fi.Value;
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(_semConfigV10.SemIdDate,
                            MatchMode.Relaxed))
                            further += "\u00b7 date: " + fi.Value;
                        if (further.Length > 0)
                            further = further.Substring(2);

                        // construct entity
                        var ent = new DocumentEntity(title, orga, further, countryCodesStr.ToArray());
                        ent.ReferableHash = String.Format(
                            "{0:X14} {1:X14}", thePackage.GetHashCode(), smcDoc.GetHashCode());

                        // for updating data, set the source elements of this document entity
                        ent.SourceElementsDocument = smcDoc.Value;
                        ent.SourceElementsDocumentVersion = smcVer.Value;

                        // filename
                        var fl = smcVer.Value.FindFirstSemanticIdAs<Aas.File>(
                            _semConfigV10.SemIdDigitalFile, MatchMode.Relaxed);

                        ent.DigitalFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);

                        // add
                        ent.SmVersion = DocumentEntity.SubmodelVersion.Default;
                        its.Add(ent);
                    }
                }

            // ok
            return its;
        }

        //
        // V11
        //

        private static void SearchForRelations(
            List<Aas.ISubmodelElement> smwc,
            DocumentEntity.DocRelationType drt,
            Aas.IReference semId,
            DocumentEntity intoDoc)
        {
            // access
            if (smwc == null || semId == null || intoDoc == null)
                return;

            foreach (var re in smwc.FindAllSemanticIdAs<Aas.ReferenceElement>(semId,
                MatchMode.Relaxed))
            {
                // access 
                if (re.Value == null || re.Value.Count() < 1)
                    continue;

                // be a bit picky
                if (re.Value.Last().Type != Aas.KeyTypes.Entity)
                    continue;

                // add
                intoDoc.Relations.Add(new Tuple<DocumentEntity.DocRelationType, Aas.IReference>(
                    drt, re.Value));
            }
        }

        public static ListOfDocumentEntity ParseSubmodelForV11(
            AdminShellPackageEnvBase thePackage,
            Aas.IAssetAdministrationShell aas,
            Aas.ISubmodel subModel, 
            AasxPredefinedConcepts.VDI2770v11 defs11,
            string defaultLang,
            int selectedDocClass, AasxLanguageTuple selectedLanguage)
        {
            // set a new list
            var its = new ListOfDocumentEntity();
            if (thePackage == null || subModel == null || defs11 == null)
                return its;

            // look for Documents
            if (subModel.SubmodelElements != null)
                foreach (var smcDoc in
                    subModel.SubmodelElements.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                        defs11.CD_Document?.GetReference(), MatchMode.Relaxed))
                {
                    // access
                    if (smcDoc == null || smcDoc.Value == null)
                        continue;

                    // look immediately for DocumentVersion, as only with this there is a valid List item
                    foreach (var smcVer in
                        smcDoc.Value.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                            defs11.CD_DocumentVersion?.GetReference(), MatchMode.Relaxed))
                    {
                        // access
                        if (smcVer == null || smcVer.Value == null)
                            continue;

                        //
                        // try to lookup info in smcDoc and smcVer
                        //

                        // take the 1st title
                        var title = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.IProperty>(
                                defs11.CD_Title?.GetReference(), MatchMode.Relaxed)?.Value;

                        // could be also a multi-language title
                        foreach (var mlp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.MultiLanguageProperty>(
                                defs11.CD_Title?.GetReference(), MatchMode.Relaxed))
                            if (mlp.Value != null)
                                title = mlp.Value.GetDefaultString(defaultLang);

                        // some with sub title
                        var subTitle = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                defs11.CD_SubTitle?.GetReference(), MatchMode.Relaxed)?.Value;
                        foreach (var mlp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.MultiLanguageProperty>(
                                defs11.CD_SubTitle?.GetReference(), MatchMode.Relaxed))
                            if (mlp.Value != null)
                                subTitle = mlp.Value.GetDefaultString(defaultLang);

                        if (subTitle.HasContent())
                            title += " \u2012 " + subTitle;

                        // have multiple opportunities for orga
                        var orga = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                defs11.CD_OrganizationOfficialName?.GetReference(),
                                MatchMode.Relaxed)?.Value;
                        if (orga.Trim().Length < 1)
                            orga = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                    defs11.CD_OrganizationName?.GetReference(),
                                    MatchMode.Relaxed)?.Value;

                        // try find language
                        // collect country codes
                        var countryCodesStr = new List<string>();
                        var countryCodesEnum = new List<AasxLanguageTuple>();
                        foreach (var cclp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(defs11.CD_Language?.GetReference(),
                            MatchMode.Relaxed))
                        {
                            // language code
                            var candidate = "" + cclp.Value;
                            if (candidate.Length < 1)
                                continue;

                            // convert to country codes and add
                            var le = AasxLanguageHelper.Languages.FindByLang(candidate).FirstOrDefault();
                            if (le != null)
                            {
                                countryCodesEnum.Add(le);
                                countryCodesStr.Add(le.CountryCode);
                            }
                        }

                        var okLanguage =
                            selectedLanguage == null
                            || (selectedLanguage.IsAny() == true
                                // make only exception, if no language not all (not only the preferred
                                // of LanguageSelectionToISO639String) are in the property
                                || countryCodesStr.Count < 1
                                || countryCodesEnum.Count((cc) => cc.LangCode?.ToLower().Trim()
                                    == selectedLanguage.LangCode?.ToLower().Trim()) > 0);

                        // try find a 2770 classification
                        var okDocClass = false;
                        foreach (var smcClass in
                            smcDoc.Value.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                                defs11.CD_DocumentClassification?.GetReference(), MatchMode.Relaxed))
                        {
                            // access
                            if (smcClass?.Value == null)
                                continue;

                            // shall be a 2770 classification
                            var classSys = "" + smcClass.Value.FindFirstSemanticIdAs<Aas.Property>(
                                    defs11.CD_ClassificationSystem?.GetReference(),
                                    MatchMode.Relaxed)?.Value;
                            if (classSys.ToLower().Trim() != VDI2770v11.Vdi2770Sys.ToLower())
                                continue;

                            // class id
                            var classId = "" + smcClass.Value.FindFirstSemanticIdAs<Aas.Property>(
                                    defs11.CD_ClassId?.GetReference(),
                                    MatchMode.Relaxed)?.Value;

                            // evaluate, if in selection
                            okDocClass = okDocClass ||
                                (classId.Trim().Length < 1 ||
                                classId.Trim()
                                    .StartsWith(
                                        DefinitionsVDI2770.GetDocClass(
                                            (DefinitionsVDI2770.Vdi2770DocClass)selectedDocClass)));

                        }

                        // success for selections?
                        if (!(selectedDocClass < 1 || okDocClass) || !okLanguage)
                            continue;

                        // further info
                        var further = "";
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                                defs11.CD_DocumentVersionId?.GetReference()))
                            further += " \u00b7 version: " + fi.Value;
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                                defs11.CD_DocumentIdValue?.GetReference()))
                            further += " \u00b7 id: " + fi.Value;
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(defs11.CD_SetDate?.GetReference(),
                            MatchMode.Relaxed))
                            further += " \u00b7 date: " + fi.Value;
                        if (further.Length > 0)
                            further = further.Substring(2);

                        // construct entity
                        var ent = new DocumentEntity(title, orga, further, countryCodesStr.ToArray());
                        ent.ReferableHash = String.Format(
                            "{0:X14} {1:X14}", thePackage.GetHashCode(), smcDoc.GetHashCode());

                        // for updating data, set the source elements of this document entity
                        ent.SourceElementsDocument = smcDoc.Value;
                        ent.SourceElementsDocumentVersion = smcVer.Value;

                        // file informations
                        var fl = smcVer.Value.FindFirstSemanticIdAs<Aas.File>(
                            defs11.CD_DigitalFile?.GetReference(), MatchMode.Relaxed);
                        if (fl != null)
                            ent.DigitalFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);

                        fl = smcVer.Value.FindFirstSemanticIdAs<Aas.File>(
                            defs11.CD_PreviewFile?.GetReference(), MatchMode.Relaxed);
                        if (fl != null)
                            ent.PreviewFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);

                        // relations
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.DocumentedEntity,
                            defs11.CD_DocumentedEntity?.GetReference(), ent);
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.RefersTo,
                            defs11.CD_RefersTo?.GetReference(), ent);
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.BasedOn,
                            defs11.CD_BasedOn?.GetReference(), ent);
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.TranslationOf,
                            defs11.CD_TranslationOf?.GetReference(), ent);

                        // add
                        ent.SmVersion = DocumentEntity.SubmodelVersion.V11;
                        its.Add(ent);

                        //
                        // add actions?
                        //

                        ent.AddPreviewFile = (ent2, path2, contentType2) =>
                        {
                            var fl2 = new Aas.File(contentType: contentType2,
                                idShort: "PreviewFile",
                                semanticId: defs11.CD_PreviewFile?.GetReference(),
                                value: path2);
                            smcVer.Add(fl2);
                            ent.PreviewFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);
                            return true;
                        };
                    }
                }

            // ok
            return its;
        }

        public static ListOfDocumentEntity ParseSubmodelForV12(
            AdminShellPackageEnvBase thePackage,
            Aas.IAssetAdministrationShell aas,
            Aas.ISubmodel subModel, 
            AasxPredefinedConcepts.IdtaHandoverDocumentationV12 defs12,
            string defaultLang,
            int selectedDocClass, AasxLanguageTuple selectedLanguage)
        {
            // set a new list
            var its = new ListOfDocumentEntity();
            if (thePackage == null || subModel == null || defs12 == null)
                return its;

            // look for Documents
            if (subModel.SubmodelElements != null)
                foreach (var smcDoc in
                    subModel.SubmodelElements.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                        defs12.CD_Document?.GetReference(), MatchMode.Relaxed))
                {
                    // access
                    if (smcDoc == null || smcDoc.Value == null)
                        continue;

                    // look immediately for DocumentVersion, as only with this there is a valid List item
                    foreach (var smcVer in
                        smcDoc.Value.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                            defs12.CD_DocumentVersion?.GetReference(), MatchMode.Relaxed))
                    {
                        // access
                        if (smcVer == null || smcVer.Value == null)
                            continue;

                        //
                        // try to lookup info in smcDoc and smcVer
                        //

                        // take the 1st title
                        var title = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.IProperty>(
                                defs12.CD_Title?.GetReference(), MatchMode.Relaxed)?.Value;

                        // could be also a multi-language title
                        foreach (var mlp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.MultiLanguageProperty>(
                                defs12.CD_Title?.GetReference(), MatchMode.Relaxed))
                            if (mlp.Value != null)
                                title = mlp.Value.GetDefaultString(defaultLang);

                        // some with sub title
                        var subTitle = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                defs12.CD_SubTitle?.GetReference(), MatchMode.Relaxed)?.Value;
                        foreach (var mlp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.MultiLanguageProperty>(
                                defs12.CD_SubTitle?.GetReference(), MatchMode.Relaxed))
                            if (mlp.Value != null)
                                subTitle = mlp.Value.GetDefaultString(defaultLang);

                        if (subTitle.HasContent())
                            title += System.Environment.NewLine + subTitle;

                        // have multiple opportunities for orga
                        var orga = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                defs12.CD_OrganizationOfficialName?.GetReference(),
                                MatchMode.Relaxed)?.Value;
                        if (orga.Trim().Length < 1)
                            orga = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                    defs12.CD_OrganizationName?.GetReference(),
                                    MatchMode.Relaxed)?.Value;

                        // try find language
                        // collect country codes
                        var countryCodesStr = new List<string>();
                        var countryCodesEnum = new List<AasxLanguageTuple>();
                        foreach (var cclp in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(defs12.CD_Language?.GetReference(),
                            MatchMode.Relaxed))
                        {
                            // language code
                            var candidate = "" + cclp.Value;
                            if (candidate.Length < 1)
                                continue;

                            // convert to country codes and add
                            var le = AasxLanguageHelper.Languages.FindByLang(candidate).FirstOrDefault();
                            if (le != null)
                            {
                                countryCodesEnum.Add(le);
                                countryCodesStr.Add(le.CountryCode);
                            }
                        }

                        var okLanguage =
                            selectedLanguage == null
                            || (selectedLanguage.IsAny() == true
                                // make only exception, if no language not all (not only the preferred
                                // of LanguageSelectionToISO639String) are in the property
                                || countryCodesStr.Count < 1
                                || countryCodesEnum.Count((cc) => cc.LangCode?.ToLower().Trim()
                                    == selectedLanguage.LangCode?.ToLower().Trim()) > 0);

                        // try find a 2770 classification
                        var okDocClass = false;
                        foreach (var smcClass in
                            smcDoc.Value.FindAllSemanticIdAs<Aas.SubmodelElementCollection>(
                                defs12.CD_DocumentClassification?.GetReference(), MatchMode.Relaxed))
                        {
                            // access
                            if (smcClass?.Value == null)
                                continue;

                            // shall be a 2770 classification
                            var classSys = "" + smcClass.Value.FindFirstSemanticIdAs<Aas.Property>(
                                    defs12.CD_ClassificationSystem?.GetReference(),
                                    MatchMode.Relaxed)?.Value;
                            if (classSys.ToLower().Trim() != VDI2770v11.Vdi2770Sys.ToLower())
                                continue;

                            // class id
                            var classId = "" + smcClass.Value.FindFirstSemanticIdAs<Aas.Property>(
                                    defs12.CD_ClassId?.GetReference(),
                                    MatchMode.Relaxed)?.Value;

                            // evaluate, if in selection
                            okDocClass = okDocClass ||
                                (classId.Trim().Length < 1 ||
                                classId.Trim()
                                    .StartsWith(
                                        DefinitionsVDI2770.GetDocClass(
                                            (DefinitionsVDI2770.Vdi2770DocClass)selectedDocClass)));

                        }

                        // success for selections?
                        if (!(selectedDocClass < 1 || okDocClass) || !okLanguage)
                            continue;

                        // further info
                        var further = "";
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                                defs12.CD_DocumentVersionId?.GetReference(), MatchMode.Relaxed))
                            further += " \u00b7 version: " + fi.Value;
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                                defs12.CD_ValueId?.GetReference(), MatchMode.Relaxed))
                            further += " \u00b7 id: " + fi.Value;
                        foreach (var fi in
                            smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                                defs12.CD_StatusSetDate?.GetReference(),
                                MatchMode.Relaxed))
                            further += " \u00b7 date: " + fi.Value;
                        if (further.Length > 0)
                            further = further.Substring(2);

                        // construct entity
                        var ent = new DocumentEntity(title, orga, further, countryCodesStr.ToArray());
                        ent.ReferableHash = String.Format(
                            "{0:X14} {1:X14}", thePackage.GetHashCode(), smcDoc.GetHashCode());

                        // for updating data, set the source elements of this document entity
                        ent.SourceElementsDocument = smcDoc.Value;
                        ent.SourceElementsDocumentVersion = smcVer.Value;

                        // file informations
                        var fl = smcVer.Value.FindFirstSemanticIdAs<Aas.File>(
                            defs12.CD_DigitalFile?.GetReference(), MatchMode.Relaxed);
                        if (fl != null)
                            ent.DigitalFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);

                        fl = smcVer.Value.FindFirstSemanticIdAs<Aas.File>(
                            defs12.CD_PreviewFile?.GetReference(), MatchMode.Relaxed);
                        if (fl != null)
                            ent.PreviewFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);

                        // relations
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.DocumentedEntity,
                            defs12.CD_DocumentedEntity?.GetReference(), ent);
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.RefersTo,
                            defs12.CD_RefersTo?.GetReference(), ent);
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.BasedOn,
                            defs12.CD_BasedOn?.GetReference(), ent);
                        SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.TranslationOf,
                            defs12.CD_TranslationOf?.GetReference(), ent);

                        // add
                        ent.SmVersion = DocumentEntity.SubmodelVersion.V12;
                        its.Add(ent);

                        //
                        // add actions?
                        //

                        var thisSmcVer = smcVer;
                        ent.AddPreviewFile = (ent2, path2, contentType2) =>
                        {
                            var fl2 = new Aas.File(contentType: contentType2,
                                idShort: "PreviewFile",
                                semanticId: defs12.CD_PreviewFile?.GetReference(),
                                value: path2);
                            thisSmcVer.Add(fl2);
                            ent.PreviewFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl2);
                            return true;
                        };
                    }
                }

            // ok
            return its;
        }

        public static ListOfDocumentEntity ParseSubmodelForV20(
            AdminShellPackageEnvBase thePackage,
            Aas.IAssetAdministrationShell aas,
            Aas.ISubmodel subModel,
            AasxPredefinedConcepts.IdtaHandoverDocumentationV20 defs20,
            string defaultLang,
            int selectedDocClass, AasxLanguageTuple selectedLanguage)
        {
            // set a new list
            var its = new ListOfDocumentEntity();
            if (thePackage == null || subModel == null || defs20 == null)
                return its;

            // look for Documents
            foreach (var smcDoc in
                subModel.SubmodelElements.FindAllSemanticIdInAListAs<Aas.SubmodelElementCollection>(
                    defs20.CD_Documents?.GetReference(),
                    defs20.CD_Document?.GetReference(),
                    MatchMode.Relaxed))
            {
                // access
                if (smcDoc == null || smcDoc.Value == null)
                    continue;

                // look immediately for DocumentVersion, as only with this there is a valid List item
                foreach (var smcVer in
                    smcDoc.Value.FindAllSemanticIdInAListAs<Aas.SubmodelElementCollection>(
                        defs20.CD_DocumentVersions?.GetReference(),
                        defs20.CD_DocumentVersion?.GetReference(),
                        MatchMode.Relaxed))
                {
                    // access
                    if (smcVer == null || smcVer.Value == null)
                        continue;

                    //
                    // try to lookup info in smcDoc and smcVer
                    //

                    // take the 1st title
                    var title = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.IProperty>(
                            defs20.CD_Title?.GetReference(), MatchMode.Relaxed)?.Value;

                    // could be also a multi-language title
                    foreach (var mlp in
                        smcVer.Value.FindAllSemanticIdAs<Aas.MultiLanguageProperty>(
                            defs20.CD_Title?.GetReference(), MatchMode.Relaxed))
                        if (mlp.Value != null)
                            title = mlp.Value.GetDefaultString(defaultLang);

                    // some with sub title
                    var subTitle = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                            defs20.CD_Subtitle?.GetReference(), MatchMode.Relaxed)?.Value;
                    foreach (var mlp in
                        smcVer.Value.FindAllSemanticIdAs<Aas.MultiLanguageProperty>(
                            defs20.CD_Subtitle?.GetReference(), MatchMode.Relaxed))
                        if (mlp.Value != null)
                            subTitle = mlp.Value.GetDefaultString(defaultLang);

                    if (subTitle.HasContent())
                        title += System.Environment.NewLine + subTitle;

                    // have multiple opportunities for orga
                    var orga = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                            defs20.CD_OrganizationOfficialName?.GetReference(),
                            MatchMode.Relaxed)?.Value;
                    if (orga.Trim().Length < 1)
                        orga = "" + smcVer.Value.FindFirstSemanticIdAs<Aas.Property>(
                                defs20.CD_OrganizationShortName?.GetReference(),
                                MatchMode.Relaxed)?.Value;

                    // try find language
                    // collect country codes
                    var countryCodesStr = new List<string>();
                    var countryCodesEnum = new List<AasxLanguageTuple>();

                    // NOTE (MIHO, 2026-07-17): There is a quirk in the SMT spec.
                    // Try to solve the issue
                    foreach (var cclp in smcVer.Value.FindAllSemanticIdInAListAs<Aas.IProperty>(
                        defs20.CD_Language?.GetReference(),     // should be: Languages
                        null,                                   // should be: language
                        MatchMode.Relaxed,
                        byPassSemIdElem: true))
                    { 
                        // language code
                        var candidate = "" + cclp.Value;
                        if (candidate.Length < 1)
                            continue;

                        // convert to country codes and add
                        var le = AasxLanguageHelper.Languages.FindByLang(candidate).FirstOrDefault();
                        if (le != null)
                        {
                            countryCodesEnum.Add(le);
                            countryCodesStr.Add(le.CountryCode);
                        }
                    }

                    var okLanguage =
                        selectedLanguage == null
                        || (selectedLanguage.IsAny() == true
                            // make only exception, if no language not all (not only the preferred
                            // of LanguageSelectionToISO639String) are in the property
                            || countryCodesStr.Count < 1
                            || countryCodesEnum.Count((cc) => cc.LangCode?.ToLower().Trim()
                                == selectedLanguage.LangCode?.ToLower().Trim()) > 0);

                    // try find a 2770 classification
                    var okDocClass = false;
                    foreach (var smcClass in
                        smcDoc.Value.FindAllSemanticIdInAListAs<Aas.SubmodelElementCollection>(
                            defs20.CD_DocumentClassifications?.GetReference(),
                            defs20.CD_DocumentClassification?.GetReference(),
                            MatchMode.Relaxed))
                    {
                        // access
                        if (smcClass?.Value == null)
                            continue;

                        // shall be a 2770 classification
                        var classSys = "" + smcClass.Value.FindFirstSemanticIdAs<Aas.Property>(
                                defs20.CD_ClassificationSystem?.GetReference(),
                                MatchMode.Relaxed)?.Value;
                        if (classSys.ToLower().Trim() != VDI2770v11.Vdi2770Sys.ToLower())
                            continue;

                        // class id
                        var classId = "" + smcClass.Value.FindFirstSemanticIdAs<Aas.Property>(
                                defs20.CD_ClassId?.GetReference(),
                                MatchMode.Relaxed)?.Value;

                        // evaluate, if in selection
                        okDocClass = okDocClass ||
                            (classId.Trim().Length < 1 ||
                            classId.Trim()
                                .StartsWith(
                                    DefinitionsVDI2770.GetDocClass(
                                        (DefinitionsVDI2770.Vdi2770DocClass)selectedDocClass)));

                    }

                    // success for selections?
                    if (!(selectedDocClass < 1 || okDocClass) || !okLanguage)
                        continue;

                    // further info
                    var further = "";
                    foreach (var fi in
                        smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                            defs20.CD_Version?.GetReference(), MatchMode.Relaxed))
                        further += " \u00b7 version: " + fi.Value;
                    foreach (var fi in
                        smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                            defs20.CD_DocumentIdentifier?.GetReference(), MatchMode.Relaxed))
                        further += " \u00b7 id: " + fi.Value;
                    foreach (var fi in
                        smcVer.Value.FindAllSemanticIdAs<Aas.Property>(
                            defs20.CD_StatusSetDate?.GetReference(),
                            MatchMode.Relaxed))
                        further += " \u00b7 date: " + fi.Value;
                    if (further.Length > 0)
                        further = further.Substring(2);

                    // construct entity
                    var ent = new DocumentEntity(title, orga, further, countryCodesStr.ToArray());
                    ent.ReferableHash = String.Format(
                        "{0:X14} {1:X14}", thePackage.GetHashCode(), smcDoc.GetHashCode());

                    // for updating data, set the source elements of this document entity
                    ent.SourceElementsDocument = smcDoc.Value;
                    ent.SourceElementsDocumentVersion = smcVer.Value;

                    // file informations
                    foreach (var fl in smcVer.Value.FindAllSemanticIdInAListAs<Aas.IFile>(
                        defs20.CD_DigitalFile?.GetReference(),  // should be: Languages
                        null,                                   // should be: language
                        MatchMode.Relaxed,
                        byPassSemIdElem: true))
                    {
                        if (fl == null)
                            continue;
                        ent.DigitalFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);
                        break;
                    }

                    foreach (var fl in smcVer.Value.FindAllSemanticIdInAListAs<Aas.IFile>(
                        defs20.CD_PreviewFile?.GetReference(),     // should be: Languages
                        null,                                   // should be: language
                        MatchMode.Relaxed,
                        byPassSemIdElem: true))
                    {
                        if (fl == null)
                            continue;
                        ent.PreviewFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl);
                        break;
                    }

                    // relations
                    SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.DocumentedEntity,
                        defs20.CD_DocumentedEntity?.GetReference(), ent);
                    SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.RefersTo,
                        defs20.CD_RefersToEntities?.GetReference(), ent);
                    SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.BasedOn,
                        defs20.CD_BasedOn?.GetReference(), ent);
                    SearchForRelations(smcVer.Value, DocumentEntity.DocRelationType.TranslationOf,
                        defs20.CD_TranslationOfEntities?.GetReference(), ent);

                    // add
                    ent.SmVersion = DocumentEntity.SubmodelVersion.V20;
                    its.Add(ent);

                    //
                    // add actions?
                    //

                    var thisSmcVer = smcVer;
                    ent.AddPreviewFile = (ent2, path2, contentType2) =>
                    {
                        var fl2 = new Aas.File(contentType: contentType2,
                            idShort: "PreviewFile",
                            semanticId: defs20.CD_PreviewFile?.GetReference(),
                            value: path2);
                        thisSmcVer.Add(fl2);
                        ent.PreviewFile = new DocumentEntity.FileInfo("" + aas?.Id, "" + subModel?.Id, fl2);
                        return true;
                    };
                }
            }

            // ok
            return its;
        }
    }
}
