/*
Copyright (c) 2018-2026 Hochschule Karlsruhe
Author: Michael Hoffmeister

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aas = AasCore.Aas3_2;

namespace AasxSchemaExport.JsonValueOnly;

public class ExportJsonValueOnly
{
    public string Export(Aas.IClass elem)
    {
        if (elem is Aas.ISubmodel submodel)
        {

            var root = new JsonObject();
            if (submodel.SubmodelElements != null)
            {
                foreach (var element in submodel.SubmodelElements)
                {
                    if (!string.IsNullOrEmpty(element.IdShort))
                    {
                        root[element.IdShort] = ToValueOnlyNode(element);
                    }
                }
            }
            return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }

        return "";
    }

    public static JsonNode ToValueOnlyNode(Aas.ISubmodelElement element)
    {
        switch (element)
        {
            case Aas.IProperty prop:
                return ParsePrimitiveValue(prop.Value, prop.ValueType);

            case Aas.IMultiLanguageProperty mlp:
                var langArray = new JsonArray();
                if (mlp.Value != null)
                {
                    foreach (var entry in mlp.Value)
                    {
                        langArray.Add(new JsonObject { [entry.Language] = entry.Text });
                    }
                }
                return langArray;

            case Aas.IRange range:
                return new JsonObject
                {
                    ["min"] = ParsePrimitiveValue(range.Min, range.ValueType),
                    ["max"] = ParsePrimitiveValue(range.Max, range.ValueType)
                };

            case Aas.ISubmodelElementCollection smc:
                var obj = new JsonObject();
                if (smc.Value != null)
                {
                    foreach (var child in smc.Value)
                    {
                        if (!string.IsNullOrEmpty(child.IdShort))
                        {
                            obj[child.IdShort] = ToValueOnlyNode(child);
                        }
                    }
                }
                return obj;

            case Aas.ISubmodelElementList sml:
                var listArray = new JsonArray();
                if (sml.Value != null)
                {
                    foreach (var item in sml.Value)
                    {
                        listArray.Add(ToValueOnlyNode(item));
                    }
                }
                return listArray;

            case Aas.IFile file:
                return new JsonObject
                {
                    ["contentType"] = file.ContentType,
                    ["value"] = file.Value
                };

            case Aas.IBlob blob:
                return new JsonObject
                {
                    ["contentType"] = blob.ContentType,
                    ["value"] = blob.Value != null ? Convert.ToBase64String(blob.Value) : null
                };

            case Aas.IReferenceElement refEl:
                return refEl.Value != null
                    ? Aas.Jsonization.Serialize.ToJsonObject(refEl.Value)
                    : null;

            case Aas.IRelationshipElement rel:
                return new JsonObject
                {
                    ["first"] = Aas.Jsonization.Serialize.ToJsonObject(rel.First),
                    ["second"] = Aas.Jsonization.Serialize.ToJsonObject(rel.Second)
                };

            case Aas.IEntity entity:
                var entityObj = new JsonObject
                {
                    ["entityType"] = Aas.Jsonization.Serialize.EntityTypeToJsonValue(entity.EntityType ?? Aas.EntityType.CoManagedEntity)
                };
                if (!string.IsNullOrEmpty(entity.GlobalAssetId))
                    entityObj["globalAssetId"] = entity.GlobalAssetId;
                if (entity.Statements != null)
                {
                    var statements = new JsonObject();
                    foreach (var st in entity.Statements)
                    {
                        if (!string.IsNullOrEmpty(st.IdShort))
                            statements[st.IdShort] = ToValueOnlyNode(st);
                    }
                    entityObj["statements"] = statements;
                }
                return entityObj;

            default:
                // Operations, Capabilities, and BasicEventElements do not carry runtime values in Value-Only format
                return null;
        }
    }

    private static JsonNode? ParsePrimitiveValue(string? rawValue, Aas.DataTypeDefXsd valueType)
    {
        if (rawValue == null) return null;

        switch (valueType)
        {
            case Aas.DataTypeDefXsd.Boolean:
                if (bool.TryParse(rawValue, out var b)) return JsonValue.Create(b);
                if (rawValue == "1") return JsonValue.Create(true);
                if (rawValue == "0") return JsonValue.Create(false);
                break;

            case Aas.DataTypeDefXsd.Int:
            case Aas.DataTypeDefXsd.Integer:
            case Aas.DataTypeDefXsd.Long:
            case Aas.DataTypeDefXsd.Short:
            case Aas.DataTypeDefXsd.Byte:
            case Aas.DataTypeDefXsd.UnsignedInt:
            case Aas.DataTypeDefXsd.UnsignedLong:
            case Aas.DataTypeDefXsd.UnsignedShort:
            case Aas.DataTypeDefXsd.UnsignedByte:
            case Aas.DataTypeDefXsd.PositiveInteger:
            case Aas.DataTypeDefXsd.NegativeInteger:
            case Aas.DataTypeDefXsd.NonPositiveInteger:
            case Aas.DataTypeDefXsd.NonNegativeInteger:
                if (long.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l))
                    return JsonValue.Create(l);
                break;

            case Aas.DataTypeDefXsd.Double:
            case Aas.DataTypeDefXsd.Float:
            case Aas.DataTypeDefXsd.Decimal:
                if (double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    return JsonValue.Create(d);
                break;
        }

        return JsonValue.Create(rawValue);
    }
}
