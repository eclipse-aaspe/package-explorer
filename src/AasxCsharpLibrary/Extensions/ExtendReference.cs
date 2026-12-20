/*
Copyright (c) 2018-2023 Festo SE & Co. KG <https://www.festo.com/net/de_de/Forms/web/contact_international>
Author: Michael Hoffmeister

This source code is licensed under the Apache License 2.0 (see LICENSE.txt).

This source code may use other Open Source software components (see LICENSE.txt).
*/
using AdminShellNS;
using AdminShellNS.Exceptions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Extensions
{
    public static class ExtendReference
    {
        #region AasxPackageExplorer

        public static AasElementSelfDescription GetSelfDescription(this Reference reference)
        {
            return new AasElementSelfDescription("Reference", "Rfc", null, null);
        }

        public static bool IsInKeyTypes(KeyTypes kt, HashSet<KeyTypes> hs)
        {
            if (hs == null || hs.Count < 1)
                return false;
            return hs.Contains(kt);
        }

        public static bool IsValid(this IReference reference, bool checkConstraints = false)
        {
            if (reference?.Keys == null || reference.Keys.Count < 1)
                return false;
            foreach (var k in reference.Keys)
                if (k.Value == null || k.Value.Trim().Length < 1)
                    return false;

            if (checkConstraints)
            {
                // TODO: Check if the could be done by Verify!

                try
                {

                    // AASd-121
                    if (!IsInKeyTypes(reference.Keys.First().Type, Constants.GloballyIdentifiables))
                        return false;

                    // AASd-122
                    if (reference.Type == ReferenceTypes.ExternalReference
                        && !IsInKeyTypes(reference.Keys.First().Type, Constants.GenericGloballyIdentifiables))
                        return false;

                    // AASd-123
                    if (reference.Type == ReferenceTypes.ModelReference
                        && !IsInKeyTypes(reference.Keys.First().Type, Constants.AasIdentifiables))
                        return false;

                    // AASd-124
                    if (reference.Type == ReferenceTypes.ExternalReference
                        && !IsInKeyTypes(reference.Keys.Last().Type, Constants.GenericGloballyIdentifiables)
                        && !IsInKeyTypes(reference.Keys.Last().Type, Constants.GenericFragmentKeys))
                        return false;

                    // AASd-125
                    if (reference.Type == ReferenceTypes.ModelReference
                        && reference.Keys.Count > 1)
                        for (int i = 1; i < reference.Keys.Count; i++)
                            if (!IsInKeyTypes(reference.Keys[i].Type, Constants.FragmentKeys))
                                return false;

                    // AASd - 126
                    if (reference.Type == ReferenceTypes.ModelReference
                        && reference.Keys.Count > 1
                        && !IsInKeyTypes(reference.Keys.Last().Type, Constants.GenericFragmentKeys))
                        for (int i = 1; i < reference.Keys.Count - 1; i++)
                            if (IsInKeyTypes(reference.Keys[i].Type, Constants.GenericFragmentKeys))
                                return false;

                    // AASd - 127
                    if (reference.Type == ReferenceTypes.ModelReference
                        && reference.Keys.Count > 1)
                        for (int i = 1; i < reference.Keys.Count; i++)
                            if (reference.Keys[i].Type == KeyTypes.FragmentReference
                                && reference.Keys[i - 1].Type != KeyTypes.File
                                && reference.Keys[i - 1].Type != KeyTypes.Blob)
                                return false;

                    // AASd - 128
                    if (reference.Type == ReferenceTypes.ModelReference
                        && reference.Keys.Count > 1)
                        for (int i = 0; i < reference.Keys.Count - 1; i++)
                            if (reference.Keys[i].Type == KeyTypes.SubmodelElementList)
                                if (!int.TryParse(reference.Keys[i+1].Value?.Trim(), CultureInfo.InvariantCulture, out int testInt))
                                    return false;

                    // AASd-137
                    if (reference.Type == ReferenceTypes.ExternalReference)
                        foreach (var k in reference.Keys)
                            if (IsInKeyTypes(k.Type, Constants.AasReferables))
                                return false;

                } catch (Exception)
                {
                    throw new FormatException("Reference.IsValid(checkConstraints: true)");
                }
            }

            return true;
        }

        public static bool IsOneBlank(this IReference reference)
        {
            return reference != null 
                && reference.Type == ReferenceTypes.ExternalReference
                && reference.Keys?.IsOneBlank() == true;
        }

        public static bool IsValid(this List<IReference> references)
        {
            bool isValid = false;
            foreach (var reference in references)
            {
                isValid = IsValid(reference);
                if (!isValid)
                {
                    return false;
                }
            }
            return isValid;
        }

        public static bool HasSuspicousWhiteSpace(this IReference reference)
        {
            if (reference == null || reference.Count() < 1)
                return false;
            foreach (var key in reference.Keys)
                if (key.HasSuspicousWhiteSpace())
                    return true;
            return false;
        }

        public static bool HasSuspicousWhiteSpace(this List<IReference> references)
        {
            if (references == null || references.Count() < 1)
                return false;
            foreach (var rf in references)
                if (rf?.HasSuspicousWhiteSpace() == true)
                    return true;
            return false;
        }

        /// <summary>
        /// Formaly a static constructor.
        /// Creates a Reference from a key, guessing Reference.Type.
        /// </summary>
        /// <param name="k">Given single Key</param>
        /// <returns>Reference with guessed type</returns>
        public static Reference CreateFromKey(IKey k)
        {
            var res = new Reference(ReferenceTypes.ExternalReference, new List<IKey> { k });
            res.Type = res.GuessType();
            return res;
        }

        /// <summary>
        /// Formaly a static constructor.
        /// Creates a Reference from a key, guessing Reference.Type.
        /// </summary>
        public static Reference CreateFromKey(KeyTypes type,
            string value)
        {
            var res = new Reference(ReferenceTypes.ExternalReference,
                        new List<IKey> { new Key(type, value) });
            res.Type = res.GuessType();
            return res;
        }

        //This method has ben added to make Event.Observed as model reference
        public static Reference CreateFromKey(ReferenceTypes referenceType, KeyTypes type,
            string value)
        {
            var res = new Reference(referenceType,
                        new List<IKey> { new Key(type, value) });
            res.Type = res.GuessType();
            return res;
        }

        /// <summary>
        /// Formaly a static constructor.
        /// Creates a Reference from a list of keys, guessing Reference.Type.
        /// </summary>
        /// <param name="lk"></param>
        /// <returns></returns>
        public static Reference CreateNew(List<IKey> lk)
        {
            var res = new Reference(ReferenceTypes.ExternalReference, new List<IKey>());
            if (lk == null)
                return res;
            res.Keys.AddRange(lk.Copy());
            res.Type = res.GuessType();
            return res;
        }

        public static Reference CreateFromString(string id, KeyTypes keyType = KeyTypes.GlobalReference)
        {
            var k = new Key(keyType, id);
            return new Reference(ReferenceTypes.ExternalReference, new List<IKey>(new IKey[] { k }));
        }

        // TODO (Jui, 2023-01-05): Check why the generic Copy<T> does not apply here?!
        public static Reference Copy(this Reference original)
        {
            var res = new Reference(original.Type, new List<IKey>());
            if (original != null)
                foreach (var o in original.Keys)
                    res.Add(o.Copy());
            return res;
        }


        public static Reference Parse(string input)
        {
            var res = new Reference(ReferenceTypes.ExternalReference, new List<IKey>());
            if (input == null)
                return res;

            res.Keys = ExtendKeyList.Parse(input);
            res.Type = res.GuessType();
            return res;
        }

        //This is alternative for operator overloding method +, as operator overloading cannot be done in extension classes
        public static IReference Add(this IReference a, IReference b)
        {
            a.Keys?.AddRange(b?.Keys);
            return a;
        }

        public static IReference Add(this IReference a, IKey k)
        {
            if (k != null)
                a.Keys?.Add(k);
            return a;
        }

        public static bool IsEmpty(this IReference reference)
        {
            if (reference == null || reference.Keys == null || reference.Keys.Count < 1)
            {
                return true;
            }

            return false;
        }        

        #endregion

        public static bool Matches(this IReference reference, KeyTypes keyType, string id, MatchMode matchMode = MatchMode.Strict)
        {
            if (reference.IsEmpty())
            {
                return false;
            }

            if (reference.Keys.Count == 1)
            {
                var key = reference.Keys[0];
                return key.Matches(new Key(keyType, id), matchMode);
            }

            return false;
        }

        public static bool Matches(this IReference reference, string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            if (reference.Keys.Count == 1) // As per old implementation
            {
                if (reference.Keys[0].Value == id)
                    return true;
            }

            return false;
        }

        public static bool Matches(this IReference reference, IReference otherReference, MatchMode matchMode = MatchMode.Strict)
        {
            if (reference.Keys == null || reference.Keys.Count == 0
                || otherReference?.Keys == null || otherReference.Keys.Count == 0
                || reference.Keys.Count != otherReference.Keys.Count)
            {
                return false;
            }

            bool match = true;
            for (int i = 0; i < reference.Keys.Count; i++)
            {
                match = match && reference.Keys[i].Matches(otherReference.Keys[i], matchMode);
            }

            return match;
        }

        /// <summary>
        /// Checks, if there is a partial match from <c>reference</c> to <c>findReference</c>
        /// (starting from key[0]) and replaces those sequence
        /// </summary>
        /// <returns><c>True</c>, if a replacement was done</returns>
        public static bool ReplacePartialHead(
            this IReference reference, 
            IReference findReference, 
            IReference replaceReference,
            MatchMode matchMode = MatchMode.Strict)
        {
            // access
            if (reference.Keys == null || reference.Keys.Count == 0
                || findReference?.Keys == null || findReference.Keys.Count == 0
                || replaceReference?.Keys == null)
            {
                return false;
            }

            // match?
            bool match = true;
            var matchLen = Math.Min(reference.Keys.Count, findReference.Keys.Count);
            for (int i = 0; i < matchLen; i++)
            {
                match = match && reference.Keys[i].Matches(findReference.Keys[i], matchMode);
            }
            if (!match)
                return false;

            // execute replacement
            for (int i = 0; i < matchLen; i++)
                reference.Keys.RemoveAt(0);
            for (int i = Math.Min(matchLen - 1, replaceReference.Count() - 1); i >= 0; i--)
                reference.Keys.Insert(0, replaceReference.Keys[i].Copy());

            return true;
        }

        /// <summary>
        /// Useful, if the searched reference will have only one key (e.g. ECLASS properties)
        /// </summary>
        public static bool MatchesExactlyOneKey(this IReference reference, IKey key, MatchMode matchMode = MatchMode.Strict)
        {
            if (key == null || reference.Keys == null || reference.Keys.Count != 1)
            {
                return false;
            }

            var referenceKey = reference.Keys[0];
            return referenceKey.Matches(key, matchMode);
        }

        public static string GetAsIdentifier(this IReference reference)
        {

            if (reference != null && reference.Type == ReferenceTypes.ExternalReference) // Applying only to Global Reference, based on older implementation, TODO:Make it Generic
            {
                if (reference.Keys == null || reference.Keys.Count < 1)
                {
                    return null;
                }

                return reference.Keys[0].Value;
            }

            //TODO (jtikekar, 2024-03-06): Refactor, added w.r.t. GitHub issue 11
            if(reference.Type == ReferenceTypes.ModelReference)
            {
                if (reference.Keys == null || reference.Keys.Count < 1)
                {
                    return null;
                }

                return reference.Keys[0].Value;
            }

            return null;
        }

        public static string MostSignificantInfo(this IReference reference)
        {
            if (reference.Keys.Count < 1)
            {
                return "-";
            }

            var i = reference.Keys.Count - 1;
            var output = reference.Keys[i].Value;
            if (reference.Keys[i].Type == KeyTypes.FragmentReference && i > 0)
                output += reference.Keys[i - 1].Value;
            return output;
        }

        public static Key GetAsExactlyOneKey(this IReference reference)
        {
            if (reference?.Keys == null || reference.Keys.Count != 1)
            {
                return null;
            }

            var key = reference.Keys[0];
            return new Key(key.Type, key.Value);
        }

        /// <summary>
        /// Formats: 1 = [key, value] 2 = value
        /// </summary>
        public static string ToStringExtended(this IReference reference, int format = 1, string delimiter = ",")
        {
            if (reference.Keys == null)
                return "";

            return reference.Keys.ToStringExtended(format, delimiter);
        }

        public static ReferenceTypes GuessType(this IReference reference)
        {
            var setAasRefs = Constants.AasReferables.ToArray();
            var allAasRefs = true;
            foreach (var k in reference.Keys)
                if (!k.MatchesSetOfTypes(setAasRefs) && k.Type != KeyTypes.FragmentReference)
                    allAasRefs = false;
            if (allAasRefs)
                return ReferenceTypes.ModelReference;
            else
                return ReferenceTypes.ExternalReference;
        }

        public static int Count(this IReference rf)
        {
            return rf.Keys.Count;
        }
        // dead-csharp off
        //TODO (??, 0000-00-00): check if required
        //public static int Count(this Reference rf)
        //{
        //    return rf.Keys.Count;
        //}
        // dead-csharp on
        public static IKey Last(this IReference rf)
        {
            return rf.Keys.Last();
        }
        // dead-csharp off
        //TODO (??, 0000-00-00): check if required
        //public static IKey Last(this Reference rf)
        //{
        //    return rf.Keys.Last();
        //}
        // dead-csharp on
        public static string ListOfValues(this Reference rf, string delim)
        {
            string res = "";
            if (rf.Keys != null)
                foreach (var x in rf.Keys)
                {
                    if (x == null)
                        continue;
                    if (res != "") res += delim;
                    res += x.Value;
                }
            return res;
        }
    }

}
