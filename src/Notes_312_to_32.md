# Changes V3.2 vs. V3.1.2

## Major Changes:

CHANGED: attributes for creation and update date in AdministrationInformation (#484)
-- done

CHANGED: value to enumeration AssetKind: Batch to support Digital Product Passports (#483)
-- worked out of the box

NEW: section in the annex on metamodel and payload mapping for implementing the digital product passport (DPP) based on EN 18223

NEW: explanatory section added for Value-Only for Operations (#652)

CHANGED: Value-Only JSON Schema - add referredSemanticId to data type Reference (#651)

CHANGED: SubmodelElement "Range" - remove conditions "If the min value is missing, the value is assumed to be negative infinite." and "If the max value is missing, the value is assumed to be positive infinite." (#639)
-- no change, works

NEW: Constraint AASd-137 for References (#592)
-- implemented ALL constraints for Reference as a business check, but only for ReferenceElement, RelationshipElement

NEW: Constraint AASd-138 for SubmodelElementList for OperationVariable (#462)
-- no need

CHANGED: Constraint AASd-129, add exception if the SubmodelElement is part of an OperationVariable (#462)
-- no need

CHANGED: changed description of Constraint AASd-116, made more generic to avoid frequent updates (#674)
-- nothing done

ADDED: a minimum recursion depth of 32 for Container-Elements should be supported. Note: This means for certification a maximum of 32 recursion test cases should be tested. (#333)
-- no need

ADDED: explanatory text for handling of versions and dates in AdministrativeInformation
-- checked for UpdatedAt > CreatedAt

Minor Changes:

CHANGED: description of AASd-002, mention that idShort consists of at least two characters (as specified in regEx) (#641)
-- already given by the SDK

CHANGED: description of data type ContentType changed, some explanations with respect to mime types were removed (#604)
-- no need

CHANGED: rename submodel to Submodel and submodel element to SubmodelElement to be conformant to IEC 63278-1 and terms and definitions, this also leads to reformulation of some constraints
-- no need

ADDED: Annex UML - add information how to graphically depict attributes of type "Reference" (#601)
-- no need

CHANGED: definition of term "capability" (#649)
-- no need

ADDED: Note to data type "Identifier" to use existing standards (#658)
-- no need

ADDED: Example and Note for Value-Only for SubmodelElementLists in SubmodelElementList: empty lists included (#644)
-- no need

NEW: add new note for XML Schema data types compared to IEEE 754 definitions (#620)
-- no need

REMOVED: Note 3 to Operation since not possible due to Constraint AASd-134: even if the SubmodelElement as the value of an input and an output variable have the same idShort, this does not mean that they are identical or mapped to the same variable since OperationVariables are no referables. The same applies to two input variables or an input variable and an inoutputVariable a.s.o. (#462)
-- no need

ADDED: Handling of operations in Submodel with kind=Instance are handled identical to operation in Submodel Templates (Submodel with kind=Template) (#462)
-- no need

CHANGED: update bibliography
-- no need

CHANGED: editorial changes (including #600, #636, #637, #638 )
-- no need

NEW: add to Versioning that bugfix releases are not no necessarily backward compatible
-- no need

REMOVED: AdministrativeInformation: remove former Note 2
-- no need

ADDED: Note that AdministrativeInformation/templateId only applicable for Submodels so far
-- no need

REMOVED: Note for Property/valueId that it is recommended to use externa references (was removed already in last release for most similar cases)
-- no need

REMOVED: Annex UML - since packages not used any longer remove explanation for UML packages
-- no need

CHANGES: editorial
-- no need

## Minor Bugfixes:

correct ID for AasNonContainerSubmodelElements/Blob
-- no need

correct ID for Extension/name
-- no need

correct ID for HasSemantics/supplementalSemanticId
-- no need
