using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace SpecimenTrail
{
    public static class Tests
    {
        private static int passed, failed;

        private static void Check(bool ok, string name)
        {
            if (ok) passed++;
            else { failed++; Console.WriteLine("FAIL: " + name); }
        }

        private static bool Has(List<Problem> list, string specimen, string part)
        {
            return list.Exists(delegate(Problem p) { return p.Specimen == specimen && p.Text.IndexOf(part, StringComparison.Ordinal) >= 0; });
        }

        public static int Main(string[] args)
        {
            string dir = Path.Combine(Path.GetTempPath(), "specimen-trail-test-" + Guid.NewGuid().ToString("N"));
            DateTime today = new DateTime(2026, 6, 1);

            // CSV keeps commas, quotes, line breaks and non-English letters.
            string[] odd = { "a,b", "say \"hi\"", "two\r\nlines", "Görlitz; Neiße", "", " spaced " };
            List<List<string>> back = Csv.Parse(Csv.Line(odd) + "\r\n");
            Check(back.Count == 1 && string.Join("|", back[0].ToArray()) == string.Join("|", odd), "CSV round trip");
            Check(Csv.Parse("\uFEFFid;name\r\nST-1;x\r\n")[1][1] == "x", "CSV with semicolons");

            // New project, save, open again.
            Project p = Project.Create(dir, "v n!");
            Check(p.Prefix == "VN", "prefix is cleaned");
            Record a = p.AddSpecimen();
            Check(a["id"] == "VN-0001", "first ID");
            a["collected"] = "2026-05-02"; a["collector"] = "A. Student"; a["country"] = "Germany";
            a["locality"] = "Görlitz, \"old\" quarry"; a["latitude"] = "51,1537"; a["longitude"] = "14.9877";
            a["name"] = "Lumbricus terrestris"; a["identifiedBy"] = "A. Student"; a["identified"] = "2026-05-03";
            a["preservation"] = "Ethanol"; a["storage"] = "Shelf 2"; a["notes"] = "line one\r\nline two";
            Record tube = new Record();
            tube["tube"] = "T1"; tube["specimen"] = "vn-0001"; tube["marker"] = "COI"; tube["accession"] = "AB123456";
            tube["sequence"] = Checks.CleanSequence(">header\r\n acgt 10\r\nNNRY\r\n"); tube["extracted"] = "2026-05-10";
            p.Tubes.Add(tube);
            Check(tube["sequence"] == "ACGTNNRY", "sequence is cleaned");
            p.Save();
            p.Save();
            Check(File.Exists(Path.Combine(dir, "specimens.csv.bak")), "backup is kept");
            Project q = Project.Open(dir);
            Check(q.Specimens.Count == 1 && q.Tubes.Count == 1, "reopen");
            Check(q.Specimens[0]["locality"] == a["locality"] && q.Specimens[0]["notes"] == a["notes"], "text survives");
            Check(Checks.Run(q, today).Count == 0, "a complete specimen has no gaps");

            bool refused = false;
            try { Project.Create(dir, "X"); } catch (IOException) { refused = true; }
            Check(refused, "does not overwrite a project");

            // A column added in a spreadsheet is kept.
            string file = Path.Combine(dir, "specimens.csv");
            File.WriteAllText(file, "id,collected,myColumn\r\nVN-0001,2026-05-02,keep me\r\n");
            Project extra = Project.Open(dir);
            extra.Save();
            Check(File.ReadAllText(file).Contains("myColumn") && File.ReadAllText(file).Contains("keep me"), "extra column kept");
            File.WriteAllText(file, "wrong,header\r\n1,2\r\n");
            refused = false;
            try { Project.Open(dir); } catch (IOException) { refused = true; }
            Check(refused, "refuses a file without an id column");
            q.Save();

            // IDs are never reused, also after deleting.
            Record b = q.AddSpecimen();
            Check(b["id"] == "VN-0002" && b["locality"] == a["locality"], "site is copied to the next specimen");
            q.Specimens.Remove(b);
            q.Save();
            Check(Project.Open(dir).NewId() == "VN-0003", "deleted ID is not reused");

            // Gaps.
            Record c = new Record();
            c["id"] = "VN-0009"; c["collected"] = "2027-01-01"; c["latitude"] = "114.9"; c["longitude"] = "51.1";
            c["preservation"] = Fields.ObservedOnly; c["photo"] = "";
            q.Specimens.Add(c);
            Record orphan = new Record(); orphan["tube"] = "T1"; orphan["sequence"] = "HELLO";
            q.Tubes.Add(orphan);
            Record lost = new Record(); lost["tube"] = "T9"; lost["specimen"] = "VN-7777";
            q.Tubes.Add(lost);
            List<Problem> g = Checks.Run(q, today);
            Check(Has(g, "VN-0009", "future"), "future date");
            Check(Has(g, "VN-0009", "swapped"), "swapped coordinates");
            Check(Has(g, "VN-0009", "No collector"), "no collector");
            Check(Has(g, "VN-0009", "Not identified"), "not identified");
            Check(Has(g, "VN-0009", "cannot be checked later"), "released without evidence");
            Check(Has(g, "", "with no specimen"), "tube without specimen");
            Check(Has(g, "", "not DNA codes"), "bad sequence");
            Check(Has(g, "", "used more than once"), "repeated tube label");
            Check(Has(g, "VN-7777", "does not exist"), "tube pointing nowhere");

            // A table from someone else must not be able to point outside the photos folder.
            Record evil = new Record();
            foreach (string bad in new string[] { "photos/../../x.jpg", "/etc/passwd", "photos/run.exe", "project.txt", "photos/a\0.jpg" })
            {
                evil["photo"] = bad;
                Check(q.PhotoPath(evil) == "", "photo path refused: " + bad.Replace('\0', '?'));
            }
            evil["photo"] = "photos/ok.JPG";
            Check(q.PhotoPath(evil).EndsWith("ok.JPG", StringComparison.Ordinal), "a normal photo path works");

            // Darwin Core.
            List<List<string>> dwc = Csv.Parse(Export.DarwinCore(q));
            Check(dwc.Count == 3 && dwc[0].Count == 18 && dwc[1].Count == 18, "Darwin Core shape");
            Func<int, string, string> cell = delegate(int row, string term) { return dwc[row][dwc[0].IndexOf(term)]; };
            Check(cell(1, "decimalLatitude") == "51.1537" && cell(1, "geodeticDatum") == "WGS84", "comma decimal becomes a point");
            Check(cell(1, "basisOfRecord") == "PreservedSpecimen" && cell(2, "basisOfRecord") == "HumanObservation", "basis of record");
            Check(cell(1, "associatedSequences") == "AB123456", "accession");
            Check(cell(2, "decimalLatitude") == "" && cell(2, "geodeticDatum") == "", "bad coordinates are left empty");

            int count, skipped;
            string fasta = Export.Fasta(q, out count, out skipped);
            Check(count == 1 && skipped == 1, "FASTA counts");
            Check(fasta == ">vn-0001|T1|COI|Lumbricus_terrestris\nACGTNNRY\n", "FASTA text");

            // Label codes and one label page, saved so that a QR reader can check them.
            if (args.Length > 0)
            {
                Directory.CreateDirectory(args[0]);
                int[] sizes = { 1, 7, 14, 15, 26, 27, 42, 43, 62, 63, 84, 85, 106 };
                foreach (int size in sizes)
                {
                    string text = "VN-0001-abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-the-quick-brown-fox-jumps-over-the-lazy-dog";
                    text = text.Substring(0, size);
                    bool[,] m = Qr.Encode(text);
                    int n = m.GetLength(0);
                    using (Bitmap img = new Bitmap((n + 8) * 6, (n + 8) * 6))
                    using (Graphics gr = Graphics.FromImage(img))
                    {
                        gr.Clear(Color.White);
                        for (int y = 0; y < n; y++)
                            for (int x = 0; x < n; x++)
                                if (m[y, x]) gr.FillRectangle(Brushes.Black, (x + 4) * 6, (y + 4) * 6, 6, 6);
                        img.Save(Path.Combine(args[0], "qr-" + size + ".png"), ImageFormat.Png);
                    }
                    File.WriteAllText(Path.Combine(args[0], "qr-" + size + ".txt"), text);
                }
                using (Bitmap page = new Bitmap(2481, 3507))
                using (Graphics gr = Graphics.FromImage(page))
                {
                    page.SetResolution(300, 300);
                    gr.Clear(Color.White);
                    gr.ScaleTransform(3, 3);
                    Labels.DrawPage(gr, new RectangleF(30, 40, 767, 1089), new List<Record> { a, c }, 0);
                    page.Save(Path.Combine(args[0], "labels.png"), ImageFormat.Png);
                }
            }
            bool tooLong = false;
            try { Qr.Encode(new string('x', 107)); } catch (ArgumentException) { tooLong = true; }
            Check(tooLong, "too long for a label");

            Directory.Delete(dir, true);
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
