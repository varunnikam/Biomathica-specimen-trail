using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SpecimenTrail
{
    /// <summary>A project is an ordinary folder: specimens.csv, tubes.csv, project.txt and photos.</summary>
    public class Project
    {
        public string Folder { get; private set; }
        public string Prefix { get; private set; }
        public int NextNumber { get; private set; }
        public readonly List<Record> Specimens = new List<Record>();
        public readonly List<Record> Tubes = new List<Record>();

        // Columns somebody added by hand in a spreadsheet are kept when we save.
        private readonly List<string> specimenColumns = new List<string>(Fields.Specimen);
        private readonly List<string> tubeColumns = new List<string>(Fields.Tube);

        private string SettingsFile { get { return Path.Combine(Folder, "project.txt"); } }
        private string SpecimenFile { get { return Path.Combine(Folder, "specimens.csv"); } }
        private string TubeFile { get { return Path.Combine(Folder, "tubes.csv"); } }

        public static bool Exists(string folder) { return File.Exists(Path.Combine(folder, "project.txt")); }

        public static Project Create(string folder, string prefix)
        {
            if (Exists(folder) || File.Exists(Path.Combine(folder, "specimens.csv")) || File.Exists(Path.Combine(folder, "tubes.csv")))
                throw new IOException("This folder already holds a project. Use Open project instead.");
            Directory.CreateDirectory(folder);
            Project p = new Project();
            p.Folder = folder;
            p.Prefix = CleanPrefix(prefix);
            p.NextNumber = 1;
            p.Save();
            return p;
        }

        public static string CleanPrefix(string prefix)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in (prefix ?? "").ToUpperInvariant())
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) b.Append(c);
            string s = b.ToString();
            if (s.Length > 8) s = s.Substring(0, 8);
            return s.Length == 0 ? "ST" : s;
        }

        public static Project Open(string folder)
        {
            if (!Exists(folder)) throw new IOException("There is no project.txt in this folder.");
            Project p = new Project();
            p.Folder = folder;
            p.Prefix = "ST";
            p.NextNumber = 1;
            foreach (string line in File.ReadAllLines(p.SettingsFile, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                int n;
                if (key == "prefix") p.Prefix = CleanPrefix(value);
                if (key == "next" && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) p.NextNumber = Math.Max(1, n);
            }
            Load(p.SpecimenFile, p.Specimens, p.specimenColumns);
            Load(p.TubeFile, p.Tubes, p.tubeColumns);
            return p;
        }

        private static void Load(string file, List<Record> into, List<string> columns)
        {
            if (!File.Exists(file)) return;
            List<List<string>> rows = Csv.Parse(ReadShared(file));
            if (rows.Count == 0) return;
            List<string> header = rows[0];
            if (!header.Contains(columns[0]))
                throw new IOException(Path.GetFileName(file) + " has no column called \"" + columns[0] + "\", so it was not loaded.");
            foreach (string h in header) if (h.Length > 0 && !columns.Contains(h)) columns.Add(h);
            for (int i = 1; i < rows.Count; i++)
            {
                Record r = new Record();
                bool any = false;
                for (int c = 0; c < header.Count && c < rows[i].Count; c++)
                {
                    if (header[c].Length == 0) continue;
                    r[header[c]] = rows[i][c];
                    if (rows[i][c].Length > 0) any = true;
                }
                if (any) into.Add(r);
            }
        }

        // Lets a file be read while a spreadsheet program has it open. Falls back to the
        // Windows code page if the file was saved again in something other than UTF-8.
        private static string ReadShared(string file)
        {
            byte[] bytes;
            using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (MemoryStream m = new MemoryStream())
            {
                s.CopyTo(m);
                bytes = m.ToArray();
            }
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { return Encoding.Default.GetString(bytes); }
        }

        public string NewId()
        {
            string id;
            do
            {
                id = Prefix + "-" + NextNumber.ToString("0000", CultureInfo.InvariantCulture);
                NextNumber++;
            }
            while (FindSpecimen(id) != null || Tubes.Exists(delegate(Record t) { return Same(t.Get("specimen"), id); }));
            return id;
        }

        public Record AddSpecimen()
        {
            Record r = new Record();
            r["id"] = NewId();
            r["collected"] = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            // A day of field work usually shares these, so copy them from the last specimen.
            if (Specimens.Count > 0)
                foreach (string f in new string[] { "collector", "country", "locality", "latitude", "longitude", "habitat", "method" })
                    r[f] = Specimens[Specimens.Count - 1][f];
            Specimens.Add(r);
            return r;
        }

        public static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        public Record FindSpecimen(string id)
        {
            foreach (Record r in Specimens) if (Same(r.Get("id"), (id ?? "").Trim())) return r;
            return null;
        }

        public List<Record> TubesOf(string id)
        {
            return Tubes.FindAll(delegate(Record t) { return Same(t.Get("specimen"), id); });
        }

        private static readonly string[] PictureTypes = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff" };

        /// <summary>The full path of a specimen's photo, or "" when there is none or the entry is not a picture
        /// inside the project's photos folder. A project can come from someone else, and opening whatever
        /// its table names could start a program.</summary>
        public string PhotoPath(Record r)
        {
            string name = r.Get("photo");
            if (name.Length == 0) return "";
            try
            {
                string full = Path.GetFullPath(Path.Combine(Folder, name));
                string photos = Path.GetFullPath(Path.Combine(Folder, "photos")) + Path.DirectorySeparatorChar;
                if (!full.StartsWith(photos, StringComparison.OrdinalIgnoreCase)) return "";
                if (Array.IndexOf(PictureTypes, Path.GetExtension(full).ToLowerInvariant()) < 0) return "";
                return full;
            }
            catch (ArgumentException) { return ""; }
            catch (NotSupportedException) { return ""; }
        }

        /// <summary>Copies a photo into the project and returns its path inside the project.</summary>
        public string ImportPhoto(string source, string id)
        {
            string photos = Path.Combine(Folder, "photos");
            Directory.CreateDirectory(photos);
            StringBuilder safe = new StringBuilder();
            foreach (char c in id) safe.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
            string ext = Path.GetExtension(source).ToLowerInvariant();
            string name = safe + ext;
            for (int i = 2; File.Exists(Path.Combine(photos, name)); i++) name = safe + "-" + i + ext;
            File.Copy(source, Path.Combine(photos, name));
            return "photos/" + name;
        }

        public void Save()
        {
            Write(SettingsFile, "prefix=" + Prefix + "\r\nnext=" + NextNumber.ToString(CultureInfo.InvariantCulture) + "\r\n", false);
            Write(SpecimenFile, Table(Specimens, specimenColumns), true);
            Write(TubeFile, Table(Tubes, tubeColumns), true);
        }

        private static string Table(List<Record> records, List<string> columns)
        {
            StringBuilder b = new StringBuilder();
            b.Append(Csv.Line(columns)).Append("\r\n");
            foreach (Record r in records)
            {
                List<string> cells = new List<string>();
                foreach (string c in columns) cells.Add(r[c]);
                b.Append(Csv.Line(cells)).Append("\r\n");
            }
            return b.ToString();
        }

        /// <summary>Writes a new file first and then swaps it in, so a crash cannot leave half a file.
        /// The previous version stays next to it as .bak.</summary>
        public static void Write(string file, string text, bool bom)
        {
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(bom));
            if (!File.Exists(file)) { File.Move(tmp, file); return; }
            try { File.Replace(tmp, file, file + ".bak"); }
            catch (Exception e)
            {
                if (!(e is IOException || e is PlatformNotSupportedException)) throw;
                // Some drives, such as some memory sticks, cannot swap files. Copy instead.
                File.Copy(file, file + ".bak", true);
                File.Copy(tmp, file, true);
                File.Delete(tmp);
            }
        }
    }
}
