/*
Copyright (c) 2018-2023 Festo SE & Co. KG <https://www.festo.com/net/de_de/Forms/web/contact_international>
Author: Michael Hoffmeister

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/
using Aas = AasCore.Aas3_2;

namespace Extensions
{
    public static class ExtendRelationshipElement
    {
        public static Aas.RelationshipElement Set(this Aas.RelationshipElement elem,
            Aas.Reference first, Aas.Reference second)
        {
            elem.First = first;
            elem.Second = second;
            return elem;
        }

        public static Aas.RelationshipElement UpdateFrom(
            this Aas.RelationshipElement elem, Aas.ISubmodelElement source)
        {
            if (source == null)
                return elem;

            ((Aas.ISubmodelElement)elem).UpdateFrom(source);

            if (source is Aas.ReferenceElement srcRef)
            {
                if (srcRef.Value != null)
                    elem.First = srcRef.Value.Copy();
            }

            if (source is Aas.AnnotatedRelationshipElement srcRelA)
            {
                if (srcRelA.First != null)
                    elem.First = srcRelA.First.Copy();
            }

            return elem;
        }
    }
}
