using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SpecimenTrail
{
    public static class Export
    {
        public static readonly string[] DarwinCoreTerms = {
            "occurrenceID", "basisOfRecord", "catalogNumber", "recordedBy", "eventDate", "country", "locality",
            "decimalLatitude", "decimalLongitude", "geodeticDatum", "habitat", "samplingProtocol", "scientificName",
            "identifiedBy", "dateIdentified", "preparations", "associatedSequences", "occurrenceRemarks"
        };

        /// <summary>One row per specimen. Dates and coordinates that do not pass the checks are left empty.</summary>
        public static string DarwinCore(Project p)
        {
            StringBuilder b = new StringBuilder();
            b.Append(Csv.Line(DarwinCoreTerms)).Append("\r\n");
            foreach (Record r in p.Specimens)
            {
                System.DateTime d;
                double lat, lon;
                bool coords = Checks.TryNumber(r.Get("latitude"), out lat) && Checks.TryNumber(r.Get("longitude"), out lon)
                    && System.Math.Abs(lat) <= 90;
                Checks.TryNumber(r.Get("longitude"), out lon);
                coords = coords && System.Math.Abs(lon) <= 180;
                bool observed = r.Get("preservation") == Fields.ObservedOnly;

                List<string> accessions = new List<string>();
                foreach (Record t in p.TubesOf(r.Get("id")))
                    if (t.Get("accession").Length > 0) accessions.Add(t.Get("accession"));

                b.Append(Csv.Line(new string[] {
                    r.Get("id"),
                    observed ? "HumanObservation" : "PreservedSpecimen",
                    r.Get("id"),
                    r.Get("collector"),
                    Checks.TryDate(r.Get("collected"), out d) ? r.Get("collected") : "",
                    r.Get("country"),
                    r.Get("locality"),
                    coords ? lat.ToString("0.########", CultureInfo.InvariantCulture) : "",
                    coords ? lon.ToString("0.########", CultureInfo.InvariantCulture) : "",
                    coords ? "WGS84" : "",
                    r.Get("habitat"),
                    r.Get("method"),
                    r.Get("name"),
                    r.Get("identifiedBy"),
                    Checks.TryDate(r.Get("identified"), out d) ? r.Get("identified") : "",
                    observed ? "" : r.Get("preservation"),
                    string.Join(" | ", accessions.ToArray()),
                    r.Get("notes")
                })).Append("\r\n");
            }
            return b.ToString();
        }

        /// <summary>Every usable sequence, with the specimen ID first in the header.</summary>
        public static string Fasta(Project p, out int count, out int skipped)
        {
            StringBuilder b = new StringBuilder();
            count = 0;
            skipped = 0;
            foreach (Record t in p.Tubes)
            {
                string seq = Checks.CleanSequence(t["sequence"]);
                if (seq.Length == 0) continue;
                if (!Checks.IsDna(seq)) { skipped++; continue; }
                Record owner = p.FindSpecimen(t.Get("specimen"));
                List<string> head = new List<string>();
                foreach (string part in new string[] { t.Get("specimen"), t.Get("tube"), t.Get("marker"), owner == null ? "" : owner.Get("name") })
                {
                    string s = part.Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ').Trim().Replace(' ', '_');
                    head.Add(s.Length == 0 ? "unknown" : s);
                }
                b.Append('>').Append(string.Join("|", head.ToArray())).Append('\n');
                for (int i = 0; i < seq.Length; i += 70)
                    b.Append(seq.Substring(i, System.Math.Min(70, seq.Length - i))).Append('\n');
                count++;
            }
            return b.ToString();
        }
    }
}
