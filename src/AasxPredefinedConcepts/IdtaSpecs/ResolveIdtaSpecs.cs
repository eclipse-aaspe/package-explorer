using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Aas = AasCore.Aas3_1;

namespace AasxPredefinedConcepts.IdtaSpecs
{
    public enum Concept
    {
        AssetInformation,
        Resource,
        AssetKind,
        SpecificAssetId,
        Submodel,
        SmeGeneral,
        Property,
        MultiLanguageProperty,
        SubmodelElementList,
        SubmodelElementCollection,
        SubmodelElement,
        AnnotatedRelationshipElement,
        BasicEventElement,
        Blob,
        Capability,
        Entity,
        EventElement,
        File,
        Operation,
        Range,
        ReferenceElement,
        RelationshipElement,
        AdministrativeInformation,
        HasDataSpecification,
        HasExtensions,
        SammExtensions,
        HasKind,
        HasSemantics,
        Identifiable,
        Qualifiable,
        Qualifier,
        Referable,
        CD,
        DataSpecs,
        IEC61360,
        ValueListAttributes,
        OperationAttributes
    };

    public enum Version
    {
        V3_1_1,
        V3_2,
        NotSpecified
    }

    public enum Part
    {
        Part1,
        Part3a,
        GuidelineSAMM
    };

    public class IdtaSpecRecord
    {
        public Concept Concept;
        public Part Part;
        public Version Version;
        public string Uri;

        public IdtaSpecRecord(Part part, Version version, Concept concept, params string[] uris)
        {
            Concept = concept;
            Part = part;
            Version = version;
            Uri = string.Join("", uris);
        }
    }

    public class IdtaSpecRecordList : List<IdtaSpecRecord>
    {
        public Part GeneralPart;
        public Version GeneralVersion;

        public IdtaSpecRecordList() { }

        public IdtaSpecRecordList(IEnumerable<IdtaSpecRecord> items) : base(items) { }

        public IdtaSpecRecordList(Part part, Version version) 
        {
            GeneralPart = part;
            GeneralVersion = version;
        }

        public void Add(Part part, Version version, Concept concept, params string[] uris)
        {
            Add(new IdtaSpecRecord(part, version, concept, uris));
        }

        public void Add(Concept concept, params string[] uris)
        {
            Add(new IdtaSpecRecord(GeneralPart, GeneralVersion, concept, uris));
        }

        public void Add(IdtaSpecRecordList list)
        {
            foreach (var item in list)
                Add(item);
        }
    }

    /// <summary>
    /// This class keeps all URIs to IDTA technical specs together
    /// </summary>
    public class ResolveIdtaSpecs
    {
        public static ResolveIdtaSpecs Static = new ResolveIdtaSpecs();

        public IdtaSpecRecordList Records = new IdtaSpecRecordList();

        public ResolveIdtaSpecs()
        {
            // Part 1 - v3.2
            // TODO: pointless??
            var list = new IdtaSpecRecordList(Part.Part1, Version.V3_2);
            var prefix = "https://industrialdigitaltwin.io/aas-specifications/IDTA-01001/v3.2/spec-metamodel/";
            
            list.Add(Concept.AssetInformation,               prefix, "core.html#asset-information-attributes");
            list.Add(Concept.Resource,                       prefix, "core.html#resource-attributes");
            list.Add(Concept.AssetKind,                      prefix, "core.html#asset-kind-attributes");
            list.Add(Concept.SpecificAssetId,                prefix, "core.html#specific-asset-id-attributes");
            list.Add(Concept.Submodel,                       prefix, "core.html#submodel-attributes");
            list.Add(Concept.SubmodelElement,                prefix, "core.html#submodel-element-attributes");
            list.Add(Concept.SmeGeneral,                     prefix, "submodel-elements.html");
            list.Add(Concept.Property,                       prefix, "submodel-elements.html#property-attributes");
            list.Add(Concept.MultiLanguageProperty,          prefix, "submodel-elements.html#_multi_language_property_attributes");
            list.Add(Concept.Range,                          prefix, "submodel-elements.html#range-attributes");
            list.Add(Concept.SubmodelElementList,            prefix, "submodel-elements.html#submodel-element-list-attributes");
            list.Add(Concept.SubmodelElementCollection,      prefix, "submodel-elements.html#submodel-element-collection-attributes");
            list.Add(Concept.AdministrativeInformation,      prefix, "common.html#administrative-information-attributes");
            list.Add(Concept.HasDataSpecification,           prefix, "common.html#has-data-specification-attributes");
            list.Add(Concept.HasExtensions,                  prefix, "common.html#_has_extensions_attributes");
            list.Add(Concept.HasKind,                        prefix, "common.html#_has_kind_attributes");
            list.Add(Concept.HasSemantics,                   prefix, "common.html#has-semantics-attributes");
            list.Add(Concept.Identifiable,                   prefix, "common.html#identifiable-attributes");
            list.Add(Concept.Qualifiable,                    prefix, "common.html#qualifiable-attributes");
            list.Add(Concept.Qualifier,                      prefix, "common.html#qualifier-attributes");
            list.Add(Concept.Referable,                      prefix, "common.html#referable-attributes");
            list.Add(Concept.CD,                             prefix, "concept-description.html");
            list.Add(Concept.DataSpecs,                      "https://industrialdigitaltwin.io/aas-specifications/IDTA-01001/v3.2/data-specifications.html");
            list.Add(Concept.OperationAttributes,            prefix, "submodel-elements.html#_operation_attributes");

            Records.Add(list);

            Records.Add(Part.Part3a, Version.V3_1_1, Concept.IEC61360,
                "https://industrialdigitaltwin.io/aas-specifications/IDTA-01003-a/v3.1.1/specification.html");            
            Records.Add(Part.Part3a, Version.V3_1_1, Concept.ValueListAttributes,
                "https://industrialdigitaltwin.io/aas-specifications/IDTA-01003-a/v3.1.1/specification.html#value-list-attributes");            

            Records.Add(Part.GuidelineSAMM, Version.NotSpecified, Concept.ValueListAttributes,
                "https://industrialdigitaltwin.io/aas-guides-antora/AAS_SAMM_Guideline/1.0/aas-samm-concept-descriptions.html");            
        }

        public string Resolve(Concept concept, Part part, Version? version)
        {
            IdtaSpecRecord found = null;
            foreach (var rec in Records)
                if (rec.Concept == concept && rec.Part == part)
                {
                    // easy
                    if (version.HasValue && rec.Version == version)
                        return rec.Uri;

                    // maximum
                    if (found == null || (int)rec.Version > (int)found.Version)
                        found = rec;
                }
            return found?.Uri;
        }

        public static Concept? GetConcept(Aas.AasSubmodelElements elem)
        {
            switch (elem)
            {
                case Aas.AasSubmodelElements.AnnotatedRelationshipElement:
                    return Concept.AnnotatedRelationshipElement;
                case Aas.AasSubmodelElements.BasicEventElement:
                    return Concept.BasicEventElement;
                case Aas.AasSubmodelElements.Blob:
                    return Concept.Blob;
                case Aas.AasSubmodelElements.Capability:
                    return Concept.Capability;
                case Aas.AasSubmodelElements.Entity:
                    return Concept.Entity;
                case Aas.AasSubmodelElements.EventElement:
                    return Concept.EventElement;
                case Aas.AasSubmodelElements.File:
                    return Concept.File;
                case Aas.AasSubmodelElements.MultiLanguageProperty:
                    return Concept.MultiLanguageProperty;
                case Aas.AasSubmodelElements.Operation:
                    return Concept.Operation; ;
                case Aas.AasSubmodelElements.Property:
                    return Concept.Property;
                case Aas.AasSubmodelElements.Range:
                    return Concept.Range;
                case Aas.AasSubmodelElements.ReferenceElement:
                    return Concept.ReferenceElement;
                case Aas.AasSubmodelElements.RelationshipElement:
                    return Concept.RelationshipElement;
                case Aas.AasSubmodelElements.SubmodelElement:
                    return Concept.SubmodelElement;
                case Aas.AasSubmodelElements.SubmodelElementList:
                    return Concept.SubmodelElementList;
                case Aas.AasSubmodelElements.SubmodelElementCollection:
                    return Concept.SubmodelElementCollection;
            }
            return null;
        }

    }
}
