/*
Copyright (c) 2018-2026 Hochschule Karlsruhe
Author: Michael Hoffmeister

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aas = AasCore.Aas3_2;

namespace AasxSchemaExport.JsonSchemaValueOnly;

public class ExportJsonSchemaValueOnly
{
    public string Export(Aas.IClass elem)
    {
        if (elem is Aas.ISubmodel submodel)
        {
            var schema = new JsonObject
            {
                ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
                ["title"] = submodel.IdShort ?? "SubmodelValueOnly",
                ["type"] = "object",
                ["additionalProperties"] = false
            };

            var properties = new JsonObject();
            var required = new JsonArray();

            if (submodel.SubmodelElements != null)
            {
                foreach (var element in submodel.SubmodelElements)
                {
                    if (string.IsNullOrEmpty(element.IdShort)) continue;

                    properties[element.IdShort] = ElementToSchema(element);
                    if (IsRequired(element))
                    {
                        required.Add(element.IdShort);
                    }
                }
            }

            schema["properties"] = properties;
            if (required.Count > 0)
            {
                schema["required"] = required;
            }

            return schema.ToJsonString(new JsonSerializerOptions { WriteIndented = true });

        }

        return "";
    }

    public static JsonObject ElementToSchema(Aas.ISubmodelElement element)
    {
        switch (element)
        {
            case Aas.IProperty prop:
                return MapXsdTypeToJsonSchema(prop.ValueType);

            case Aas.IMultiLanguageProperty:
                return new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["minProperties"] = 1,
                        ["maxProperties"] = 1,
                        ["additionalProperties"] = new JsonObject { ["type"] = "string" }
                    }
                };

            case Aas.IRange range:
                var boundSchema = MapXsdTypeToJsonSchema(range.ValueType);
                return new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["min"] = boundSchema.DeepClone(),
                        ["max"] = boundSchema.DeepClone()
                    },
                    ["required"] = new JsonArray("min", "max"),
                    ["additionalProperties"] = false
                };

            case Aas.ISubmodelElementCollection smc:
                var props = new JsonObject();
                var req = new JsonArray();
                if (smc.Value != null)
                {
                    foreach (var child in smc.Value)
                    {
                        if (string.IsNullOrEmpty(child.IdShort)) continue;
                        props[child.IdShort] = ElementToSchema(child);
                        if (IsRequired(child)) req.Add(child.IdShort);
                    }
                }
                var objSchema = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = props,
                    ["additionalProperties"] = false
                };
                if (req.Count > 0) objSchema["required"] = req;
                return objSchema;

            case Aas.ISubmodelElementList sml:
                var listSchema = new JsonObject { ["type"] = "array" };
                if (sml.Value != null && sml.Value.Count > 0)
                {
                    // Uses the first element as the structural prototype for list items
                    listSchema["items"] = ElementToSchema(sml.Value[0]);
                }
                return listSchema;

            case Aas.IFile:
            case Aas.IBlob:
                return new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["contentType"] = new JsonObject { ["type"] = "string" },
                        ["value"] = new JsonObject { ["type"] = "string" }
                    },
                    ["required"] = new JsonArray("contentType", "value"),
                    ["additionalProperties"] = false
                };

            case Aas.IReferenceElement:
                return new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["type"] = new JsonObject { ["type"] = "string" },
                        ["keys"] = new JsonObject { ["type"] = "array" }
                    },
                    ["required"] = new JsonArray("type", "keys")
                };

            default:
                return new JsonObject();
        }
    }

    private static bool IsRequired(Aas.IReferable element)
    {
        // Checks standard IDTA SMT Cardinality qualifier if present
        if (element is Aas.IQualifiable qualifiable && qualifiable.Qualifiers != null)
        {
            var card = qualifiable.Qualifiers.FirstOrDefault(q =>
                q.Type == "SMT/Cardinality" || q.Type == "Multiplicity");
            if (card?.Value is "One" or "OneToMany") return true;
            if (card?.Value is "ZeroToOne" or "ZeroToMany") return false;
        }
        return true; // Default to required if no cardinality qualifier is defined
    }

    private static JsonObject MapXsdTypeToJsonSchema(Aas.DataTypeDefXsd valueType)
    {
        return valueType switch
        {
            Aas.DataTypeDefXsd.Boolean => new JsonObject { ["type"] = "boolean" },

            Aas.DataTypeDefXsd.Int or Aas.DataTypeDefXsd.Integer or Aas.DataTypeDefXsd.Long or
            Aas.DataTypeDefXsd.Short or Aas.DataTypeDefXsd.Byte or Aas.DataTypeDefXsd.UnsignedInt or
            Aas.DataTypeDefXsd.UnsignedLong or Aas.DataTypeDefXsd.UnsignedShort or
            Aas.DataTypeDefXsd.UnsignedByte or Aas.DataTypeDefXsd.PositiveInteger or
            Aas.DataTypeDefXsd.NegativeInteger or Aas.DataTypeDefXsd.NonPositiveInteger or
            Aas.DataTypeDefXsd.NonNegativeInteger => new JsonObject { ["type"] = "integer" },

            Aas.DataTypeDefXsd.Double or Aas.DataTypeDefXsd.Float or Aas.DataTypeDefXsd.Decimal
                => new JsonObject { ["type"] = "number" },

            Aas.DataTypeDefXsd.Date => new JsonObject { ["type"] = "string", ["format"] = "date" },
            Aas.DataTypeDefXsd.DateTime => new JsonObject { ["type"] = "string", ["format"] = "date-time" },
            Aas.DataTypeDefXsd.Time => new JsonObject { ["type"] = "string", ["format"] = "time" },
            Aas.DataTypeDefXsd.AnyUri => new JsonObject { ["type"] = "string", ["format"] = "uri" },

            _ => new JsonObject { ["type"] = "string" }
        };
    }
}
