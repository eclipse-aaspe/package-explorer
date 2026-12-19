/********************************************************************************
* Copyright (c) {2019 - 2024} Contributors to the Eclipse Foundation
*
* See the NOTICE file(s) distributed with this work for additional
* information regarding copyright ownership.
*
* This program and the accompanying materials are made available under the
* terms of the Apache License Version 2.0 which is available at
* https://www.apache.org/licenses/LICENSE-2.0
*
* SPDX-License-Identifier: Apache-2.0
********************************************************************************/

using AasCore.Aas3_2;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using System.Xml.Serialization;

// AASPE-added content

namespace AdminShellNS.DiaryData
{
    public class TaintedDataDef
    {
        [XmlIgnore]
        [JsonIgnore]
        private DateTime? _tainted = null;

        [XmlIgnore]
        [JsonIgnore]
        public DateTime? Tainted
        {
            get { return _tainted; }
            set { _tainted = value; }
        }

        public static void TaintIdentifiable(IReferable element)
        {
            // trivial
            if (element == null)
                return;

            // find identifiable
            var el = element;
            while (el != null)
            {
                // found?
                if (el is IIdentifiable && el is ITaintedData itd)
                {
                    itd.TaintedData.Tainted = DateTime.UtcNow;
                    return;
                }

                // up
                el = (el as IReferable)?.Parent as IReferable;
            }
        }
    }
}
