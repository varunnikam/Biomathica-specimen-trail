using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SpecimenTrail
{
    public class Problem
    {
        public string Specimen;
        public string Tube;
        public string Text;
        public Problem(string specimen, string tube, string text) { Specimen = specimen; Tube = tube; Text = text; }
    }

    public static class Checks
    {
        /// <summary>Accepts 51.1537 and also 51,1537.</summary>
        public static bool TryNumber(string s, out double value)
        {
            s = (s ?? "").Trim().Replace(',', '.').Replace('\u2212', '-');
            return double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>A date is YYYY-MM-DD, or YYYY-MM or YYYY when the day or month is not known.</summary>
        public static bool TryDate(string s, out DateTime value)
        {
            return DateTime.TryParseExact((s ?? "").Trim(), new string[] { "yyyy-MM-dd", "yyyy-MM", "yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
        }

        public static string CleanSequence(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (string line in (s ?? "").Split('\n'))
            {
                string l = line.Trim();
                if (l.StartsWith(">", StringComparison.Ordinal)) continue; // a pasted FASTA header
                foreach (char c in l)
                    if (!char.IsWhiteSpace(c) && !char.IsDigit(c)) b.Append(char.ToUpperInvariant(c));
            }
            return b.ToString();
        }

        // IUPAC nucleotide codes plus the gap sign.
        public static bool IsDna(string cleaned)
        {
            foreach (char c in cleaned) if ("ACGTURYSWKMBDHVN-".IndexOf(c) < 0) return false;
            return true;
        }

        public static List<Problem> Run(Project p, DateTime today)
        {
            List<Problem> list = new List<Problem>();
            Dictionary<string, int> ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Record r in p.Specimens)
            {
                string key = r.Get("id");
                ids[key] = ids.ContainsKey(key) ? ids[key] + 1 : 1;
            }

            foreach (Record r in p.Specimens)
            {
                string id = r.Get("id");
                Action<string> add = delegate(string text) { list.Add(new Problem(id, "", text)); };

                if (id.Length == 0) add("A specimen has no ID.");
                else if (ids[id] > 1) add("This ID is used by more than one specimen.");

                DateTime collected, identified;
                bool hasCollected = TryDate(r.Get("collected"), out collected);
                if (r.Get("collected").Length == 0) add("No collection date.");
                else if (!hasCollected) add("The collection date is not written as YYYY-MM-DD.");
                else if (collected > today) add("The collection date is in the future.");

                if (r.Get("collector").Length == 0) add("No collector.");
                if (r.Get("locality").Length == 0) add("No locality.");

                string lat = r.Get("latitude"), lon = r.Get("longitude");
                double la = 0, lo = 0;
                if (lat.Length == 0 && lon.Length == 0) add("No coordinates.");
                else if (lat.Length == 0 || lon.Length == 0) add("Only one of latitude and longitude is filled in.");
                else if (!TryNumber(lat, out la) || !TryNumber(lon, out lo)) add("Coordinates must be decimal degrees, for example 51.1537 and 14.9877.");
                else if (Math.Abs(la) > 90 && Math.Abs(la) <= 180 && Math.Abs(lo) <= 90) add("Latitude and longitude look swapped.");
                else if (Math.Abs(la) > 90 || Math.Abs(lo) > 180) add("The coordinates are outside the Earth's range.");
                else if (la == 0 && lo == 0) add("Coordinates 0, 0 usually mean they were never filled in.");

                string name = r.Get("name");
                if (name.Length == 0) add("Not identified yet.");
                else
                {
                    if (!char.IsUpper(name[0])) add("The scientific name should start with a capital letter.");
                    if (r.Get("identifiedBy").Length == 0) add("No name of who identified it.");
                }
                if (r.Get("identified").Length > 0)
                {
                    if (!TryDate(r.Get("identified"), out identified)) add("The identification date is not written as YYYY-MM-DD.");
                    else if (identified > today) add("The identification date is in the future.");
                    else if (hasCollected && r.Get("identified").Length == 10 && r.Get("collected").Length == 10 && identified < collected)
                        add("It was identified before it was collected.");
                }

                bool observed = r.Get("preservation") == Fields.ObservedOnly;
                if (r.Get("preservation").Length == 0) add("No preservation method.");
                else if (!observed && r.Get("storage").Length == 0) add("No storage place, so nobody can find it again.");

                string photo = r.Get("photo");
                if (observed && photo.Length == 0 && p.TubesOf(id).Count == 0)
                    add("Released with no photo and no DNA tube, so the identification cannot be checked later.");
                if (photo.Length > 0 && !File.Exists(p.PhotoPath(r))) add("The photo file is missing or is not a picture in the photos folder.");
            }

            Dictionary<string, int> tubeIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Record t in p.Tubes)
            {
                string key = t.Get("tube");
                tubeIds[key] = tubeIds.ContainsKey(key) ? tubeIds[key] + 1 : 1;
            }

            foreach (Record t in p.Tubes)
            {
                string tube = t.Get("tube"), specimen = t.Get("specimen");
                Action<string> add = delegate(string text) { list.Add(new Problem(specimen, tube, text)); };
                if (tube.Length == 0) add("A DNA tube has no tube label.");
                else if (tubeIds[tube] > 1) add("This tube label is used more than once.");

                Record owner = specimen.Length == 0 ? null : p.FindSpecimen(specimen);
                if (specimen.Length == 0) add("DNA tube with no specimen.");
                else if (owner == null) add("DNA tube points to a specimen that does not exist.");

                DateTime extracted, collected;
                if (t.Get("extracted").Length > 0)
                {
                    if (!TryDate(t.Get("extracted"), out extracted)) add("The extraction date is not written as YYYY-MM-DD.");
                    else if (extracted > today) add("The extraction date is in the future.");
                    else if (owner != null && t.Get("extracted").Length == 10 && owner.Get("collected").Length == 10
                        && TryDate(owner.Get("collected"), out collected) && extracted < collected)
                        add("DNA was extracted before the specimen was collected.");
                }

                string seq = CleanSequence(t["sequence"]);
                if (seq.Length > 0)
                {
                    if (!IsDna(seq)) add("The sequence has letters that are not DNA codes.");
                    if (t.Get("marker").Length == 0) add("A sequence with no marker name.");
                    if (owner != null && owner.Get("name").Length == 0) add("Sequenced, but the specimen is not identified.");
                }
            }
            return list;
        }
    }
}
