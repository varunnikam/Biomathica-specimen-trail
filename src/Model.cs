using System;
using System.Collections.Generic;

namespace SpecimenTrail
{
    /// <summary>One record: a set of named text fields, stored as one CSV row.</summary>
    public class Record
    {
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);

        public string this[string field]
        {
            get { string v; return values.TryGetValue(field, out v) ? v : ""; }
            set { values[field] = value ?? ""; }
        }

        public string Get(string field) { return this[field].Trim(); }

        public IEnumerable<string> FieldNames { get { return values.Keys; } }
    }

    public static class Fields
    {
        public static readonly string[] Specimen = {
            "id", "collected", "collector", "country", "locality", "latitude", "longitude", "habitat", "method",
            "name", "identifiedBy", "identified", "preservation", "storage", "notes", "photo"
        };

        public static readonly string[] Tube = {
            "tube", "specimen", "tissue", "extracted", "marker", "accession", "sequence", "notes"
        };

        public static readonly string[] Markers = { "COI", "ITS", "rbcL", "matK", "trnH-psbA", "16S", "18S", "12S", "cytb" };

        public const string ObservedOnly = "Observed and released";

        public static readonly string[] Preservations = {
            "Ethanol", "Pinned", "Pressed and dried", "Dried", "Frozen", "Slide mount", "Culture", ObservedOnly
        };
    }
}
