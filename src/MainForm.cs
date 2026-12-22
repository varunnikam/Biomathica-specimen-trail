using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace SpecimenTrail
{
    public class MainForm : Form
    {
        private Project project;
        private Record current;
        private bool dirty, loading;

        private readonly TabControl tabs = new TabControl();
        private readonly TabPage specimenPage = new TabPage("Specimens");
        private readonly TabPage tubePage = new TabPage("DNA tubes");
        private readonly TabPage checkPage = new TabPage("Check for gaps");
        private readonly TextBox search = new TextBox();
        private readonly ListView specimenList = Ui.List("ID", 80, "Scientific name", 140, "Collected", 90);
        private readonly ListView ownTubes = Ui.List("Tube", 90, "Marker", 70, "Accession", 100, "Bases", 60);
        private readonly ListView tubeList = Ui.List("Tube", 100, "Specimen", 90, "Tissue", 110, "Extracted", 90, "Marker", 70, "Accession", 100, "Bases", 60);
        private readonly ListView problemList = Ui.List("Specimen", 100, "Tube", 90, "What is missing or wrong", 560);
        private readonly Panel editor = new Panel();
        private readonly PictureBox photo = new PictureBox();
        private readonly ToolStripStatusLabel status = new ToolStripStatusLabel();
        private readonly Label welcome = new Label();
        private readonly Dictionary<string, Control> inputs = new Dictionary<string, Control>();
        private readonly Timer saver = new Timer();

        public MainForm()
        {
            Text = "Specimen Trail";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(960, 640);
            MinimumSize = new Size(760, 480);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { /* keep the standard icon, for example when run from a network share */ }

            BuildSpecimenPage();
            BuildTubePage();
            BuildCheckPage();
            tabs.Dock = DockStyle.Fill;
            tabs.TabPages.AddRange(new TabPage[] { specimenPage, tubePage, checkPage });
            tabs.SelectedIndexChanged += delegate { Save(); RefreshTabs(); };
            Controls.Add(tabs);

            welcome.Dock = DockStyle.Fill;
            welcome.TextAlign = ContentAlignment.MiddleCenter;
            welcome.Text = "Start with File > New project (an empty folder for one study or field trip),\r\nor File > Open project.";
            Controls.Add(welcome);

            StatusStrip bar = new StatusStrip();
            bar.Items.Add(status);
            Controls.Add(bar);
            BuildMenu();

            saver.Interval = 2000;
            saver.Tick += delegate { Save(); };
            saver.Start();
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Control && e.KeyCode == Keys.S) { Save(); e.SuppressKeyPress = true; } };
            FormClosing += OnClosingSave;
            ShowProject(null);
        }

        // ---------- layout ----------

        private void BuildMenu()
        {
            MenuStrip menu = new MenuStrip();
            ToolStripMenuItem file = new ToolStripMenuItem("&File");
            file.DropDownItems.Add("&New project...", null, delegate { NewProject(); });
            file.DropDownItems.Add("&Open project...", null, delegate { OpenProject(); });
            file.DropDownItems.Add("Show project &folder", null, delegate { if (project != null) OpenPath(project.Folder); });
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("E&xit", null, delegate { Close(); });

            ToolStripMenuItem export = new ToolStripMenuItem("&Export");
            export.DropDownItems.Add("&Darwin Core table (CSV)...", null, delegate { ExportDarwinCore(); });
            export.DropDownItems.Add("&Sequences (FASTA)...", null, delegate { ExportFasta(); });
            export.DropDownItems.Add("Print &labels...", null, delegate { PrintLabels(); });

            ToolStripMenuItem help = new ToolStripMenuItem("&Help");
            help.DropDownItems.Add("&Contact us", null, delegate
            {
                Clipboard.SetText("contact@biomathica.com");
                if (Ui.Confirm(this, "Write to contact@biomathica.com\r\n\r\nThe address has been copied. Press OK to open your mail program."))
                    OpenPath("mailto:contact@biomathica.com?subject=Specimen%20Trail");
            });
            help.DropDownItems.Add("&About", null, delegate
            {
                Ui.Say(this, "Specimen Trail " + Application.ProductVersion.Substring(0, 5) + "\r\nBy Biomathica. Open source, Apache License 2.0.\r\ncontact@biomathica.com\r\n\r\nYour data stays in your project folder. Nothing is sent anywhere.");
            });

            menu.Items.AddRange(new ToolStripItem[] { file, export, help });
            MainMenuStrip = menu;
            Controls.Add(menu);
        }

        private void BuildSpecimenPage()
        {
            SplitContainer split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.Size = new Size(940, 580);
            split.SplitterDistance = 330;
            split.FixedPanel = FixedPanel.Panel1;

            search.Dock = DockStyle.Top;
            search.TextChanged += delegate { FillSpecimenList(); };
            Label find = new Label();
            find.Text = "Find by ID, name or locality";
            find.AutoSize = true;
            find.Dock = DockStyle.Top;
            specimenList.SelectedIndexChanged += delegate
            {
                if (loading || specimenList.SelectedItems.Count == 0) return;
                Save();
                ShowSpecimen((Record)specimenList.SelectedItems[0].Tag);
            };
            split.Panel1.Controls.Add(specimenList);
            split.Panel1.Controls.Add(search);
            split.Panel1.Controls.Add(find);
            split.Panel1.Controls.Add(Ui.Bar(Ui.Button("New specimen", delegate { NewSpecimen(); }),
                Ui.Button("Delete", delegate { DeleteSpecimen(); })));

            editor.Dock = DockStyle.Fill;
            editor.AutoScroll = true;
            TableLayoutPanel t = Ui.Form();

            Ui.Heading(t, "Field");
            TextBox id = new TextBox();
            id.ReadOnly = true;
            inputs["id"] = id;
            Ui.Row(t, "Specimen ID", id);
            Input(t, "Collected (YYYY-MM-DD)", "collected", new TextBox());
            Input(t, "Collector", "collector", new TextBox());
            Input(t, "Country", "country", new TextBox());
            Input(t, "Locality", "locality", new TextBox());
            Input(t, "Latitude (decimal, WGS84)", "latitude", new TextBox());
            Input(t, "Longitude (decimal, WGS84)", "longitude", new TextBox());
            Input(t, "Habitat", "habitat", new TextBox());
            Input(t, "Collecting method", "method", new TextBox());

            Ui.Heading(t, "Identification");
            Input(t, "Scientific name", "name", new TextBox());
            Input(t, "Identified by", "identifiedBy", new TextBox());
            Input(t, "Identified on", "identified", new TextBox());

            Ui.Heading(t, "Collection");
            ComboBox keep = new ComboBox();
            keep.Items.AddRange(Fields.Preservations);
            Input(t, "Preservation", "preservation", keep);
            Input(t, "Storage place", "storage", new TextBox());
            TextBox notes = new TextBox();
            notes.Multiline = true;
            notes.AcceptsReturn = true;
            notes.ScrollBars = ScrollBars.Vertical;
            notes.Height = 60;
            Input(t, "Notes", "notes", notes);

            Ui.Heading(t, "Photo");
            photo.Size = new Size(240, 160);
            photo.SizeMode = PictureBoxSizeMode.Zoom;
            photo.BorderStyle = BorderStyle.FixedSingle;
            t.Controls.Add(photo);
            t.SetColumnSpan(photo, 2);
            FlowLayoutPanel photoBar = Ui.Bar(Ui.Button("Add photo...", delegate { AddPhoto(); }),
                Ui.Button("Open", delegate { if (current != null && File.Exists(project.PhotoPath(current))) OpenPath(project.PhotoPath(current)); }),
                Ui.Button("Remove", delegate { if (current != null) { current["photo"] = ""; dirty = true; ShowPhoto(); } }));
            photoBar.Dock = DockStyle.None;
            t.Controls.Add(photoBar);
            t.SetColumnSpan(photoBar, 2);

            Ui.Heading(t, "DNA tubes from this specimen");
            ownTubes.Dock = DockStyle.None;
            ownTubes.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            ownTubes.Height = 100;
            ownTubes.DoubleClick += delegate { EditTube(Selected(ownTubes)); };
            t.Controls.Add(ownTubes);
            t.SetColumnSpan(ownTubes, 2);
            FlowLayoutPanel tubeBar = Ui.Bar(Ui.Button("Add tube...", delegate { AddTube(current == null ? "" : current.Get("id")); }),
                Ui.Button("Edit...", delegate { EditTube(Selected(ownTubes)); }));
            tubeBar.Dock = DockStyle.None;
            t.Controls.Add(tubeBar);
            t.SetColumnSpan(tubeBar, 2);

            editor.Controls.Add(t);
            split.Panel2.Controls.Add(editor);
            specimenPage.Controls.Add(split);
        }

        private void Input(TableLayoutPanel t, string label, string field, Control c)
        {
            inputs[field] = c;
            EventHandler changed = delegate
            {
                if (loading || current == null) return;
                current[field] = c.Text;
                dirty = true;
                if (field == "name" || field == "collected" || field == "locality") UpdateRow(current);
            };
            c.TextChanged += changed;
            ComboBox box = c as ComboBox;
            if (box != null) box.SelectedIndexChanged += changed;
            Ui.Row(t, label, c);
        }

        private void BuildTubePage()
        {
            tubeList.DoubleClick += delegate { EditTube(Selected(tubeList)); };
            tubePage.Controls.Add(tubeList);
            tubePage.Controls.Add(Ui.Bar(Ui.Button("Add tube...", delegate { AddTube(""); }),
                Ui.Button("Edit...", delegate { EditTube(Selected(tubeList)); }),
                Ui.Button("Delete", delegate { DeleteTube(Selected(tubeList)); })));
        }

        private void BuildCheckPage()
        {
            problemList.DoubleClick += delegate
            {
                if (problemList.SelectedItems.Count == 0) return;
                Problem p = (Problem)problemList.SelectedItems[0].Tag;
                Record s = project.FindSpecimen(p.Specimen);
                if (p.Tube.Length > 0)
                {
                    EditTube(project.Tubes.Find(delegate(Record t) { return t.Get("tube") == p.Tube && t.Get("specimen") == p.Specimen; }));
                }
                else if (s != null)
                {
                    search.Text = "";
                    tabs.SelectedTab = specimenPage;
                    ShowSpecimen(s);
                    FillSpecimenList();
                }
            };
            Label hint = new Label();
            hint.Text = "Double-click a line to go there and fix it.";
            hint.Dock = DockStyle.Top;
            hint.AutoSize = true;
            checkPage.Controls.Add(problemList);
            checkPage.Controls.Add(hint);
        }

        // ---------- project ----------

        private void NewProject()
        {
            using (FolderBrowserDialog folder = new FolderBrowserDialog())
            {
                folder.Description = "Choose or make an empty folder for the new project.";
                folder.ShowNewFolderButton = true;
                if (folder.ShowDialog(this) != DialogResult.OK) return;
                using (Form f = Ui.Dialog("New project", 360, 130))
                {
                    TableLayoutPanel t = Ui.Form();
                    TextBox prefix = new TextBox();
                    prefix.Text = "ST";
                    prefix.MaxLength = 8;
                    Ui.Row(t, "Start specimen IDs with", prefix);
                    Label l = new Label();
                    l.Text = "For example your initials. IDs look like ST-0001.";
                    l.AutoSize = true;
                    t.Controls.Add(l);
                    t.SetColumnSpan(l, 2);
                    f.Controls.Add(t);
                    Ui.OkCancel(f, "Create");
                    if (f.ShowDialog(this) != DialogResult.OK) return;
                    if (!SavedOrGiveUp()) return;
                    Try(delegate { ShowProject(Project.Create(folder.SelectedPath, prefix.Text)); });
                }
            }
        }

        private void OpenProject()
        {
            using (FolderBrowserDialog folder = new FolderBrowserDialog())
            {
                folder.Description = "Choose a project folder.";
                folder.ShowNewFolderButton = false;
                if (folder.ShowDialog(this) != DialogResult.OK) return;
                if (!SavedOrGiveUp()) return;
                Try(delegate { ShowProject(Project.Open(folder.SelectedPath)); });
            }
        }

        public void ShowProject(Project p)
        {
            project = p;
            current = null;
            dirty = false;
            tabs.Visible = p != null;
            welcome.Visible = p == null;
            Text = p == null ? "Specimen Trail" : Path.GetFileName(p.Folder.TrimEnd(Path.DirectorySeparatorChar)) + " - Specimen Trail";
            status.Text = p == null ? "" : p.Folder;
            tabs.SelectedTab = specimenPage;
            search.Text = "";
            ShowSpecimen(p != null && p.Specimens.Count > 0 ? p.Specimens[0] : null);
            FillSpecimenList();
            RefreshTabs();
        }

        private void Save()
        {
            if (!dirty || project == null) return;
            try
            {
                project.Save();
                dirty = false;
                status.Text = "Saved " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "   " + project.Folder;
            }
            catch (Exception e)
            {
                // Keep the changes in memory and try again on the next tick.
                status.Text = "NOT SAVED. Close the file if a spreadsheet has it open. (" + e.Message + ")";
            }
        }

        private bool SavedOrGiveUp()
        {
            Save();
            return !dirty || Ui.Confirm(this, "Your last changes could not be saved. Go on anyway and lose them?");
        }

        private void OnClosingSave(object sender, FormClosingEventArgs e)
        {
            if (!SavedOrGiveUp()) e.Cancel = true;
        }

        // ---------- specimens ----------

        private void NewSpecimen()
        {
            if (project == null) return;
            Record r = project.AddSpecimen();
            dirty = true;
            Save();
            search.Text = "";
            ShowSpecimen(r);
            FillSpecimenList();
            inputs["name"].Focus();
        }

        private void DeleteSpecimen()
        {
            if (current == null) return;
            int tubes = project.TubesOf(current.Get("id")).Count;
            string more = tubes > 0 ? "\r\n\r\nIts " + tubes + " DNA tube(s) stay in the list and will show up as gaps." : "";
            if (!Ui.Confirm(this, "Delete specimen " + current.Get("id") + "?" + more)) return;
            project.Specimens.Remove(current);
            dirty = true;
            Save();
            ShowSpecimen(null);
            FillSpecimenList();
        }

        private void FillSpecimenList()
        {
            bool was = loading;
            loading = true;
            specimenList.BeginUpdate();
            specimenList.Items.Clear();
            if (project != null)
            {
                string q = search.Text.Trim();
                foreach (Record r in project.Specimens)
                {
                    if (q.Length > 0 && !Contains(r.Get("id"), q) && !Contains(r.Get("name"), q) && !Contains(r.Get("locality"), q)) continue;
                    ListViewItem item = new ListViewItem(new string[] { r.Get("id"), r.Get("name"), r.Get("collected") });
                    item.Tag = r;
                    item.Selected = r == current;
                    specimenList.Items.Add(item);
                }
            }
            specimenList.EndUpdate();
            if (specimenList.SelectedItems.Count > 0) specimenList.SelectedItems[0].EnsureVisible();
            loading = was;
        }

        private static bool Contains(string text, string part)
        {
            return text.IndexOf(part, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void UpdateRow(Record r)
        {
            foreach (ListViewItem item in specimenList.Items)
                if (item.Tag == r)
                {
                    item.SubItems[1].Text = r.Get("name");
                    item.SubItems[2].Text = r.Get("collected");
                }
        }

        private void ShowSpecimen(Record r)
        {
            loading = true;
            current = r;
            editor.Visible = r != null;
            foreach (KeyValuePair<string, Control> pair in inputs) Ui.SetValue(pair.Value, r == null ? "" : r[pair.Key]);
            ShowPhoto();
            FillOwnTubes();
            editor.AutoScrollPosition = new Point(0, 0);
            loading = false;
        }

        private void AddPhoto()
        {
            if (current == null) return;
            using (OpenFileDialog open = new OpenFileDialog())
            {
                open.Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff";
                if (open.ShowDialog(this) != DialogResult.OK) return;
                Try(delegate
                {
                    current["photo"] = project.ImportPhoto(open.FileName, current.Get("id"));
                    dirty = true;
                    Save();
                    ShowPhoto();
                });
            }
        }

        private void ShowPhoto()
        {
            if (photo.Image != null) { photo.Image.Dispose(); photo.Image = null; }
            if (current == null || current.Get("photo").Length == 0) return;
            string file = project.PhotoPath(current);
            if (file.Length == 0) return;
            try
            {
                // Copy the picture into memory so the file is not held open.
                using (FileStream s = File.OpenRead(file))
                using (Image img = Image.FromStream(s))
                {
                    double scale = Math.Min(1.0, 480.0 / Math.Max(img.Width, img.Height));
                    photo.Image = new Bitmap(img, Math.Max(1, (int)(img.Width * scale)), Math.Max(1, (int)(img.Height * scale)));
                }
            }
            catch (Exception) { /* a missing or damaged picture is reported on the Check tab */ }
        }

        // ---------- DNA tubes ----------

        private static Record Selected(ListView list)
        {
            return list.SelectedItems.Count == 0 ? null : (Record)list.SelectedItems[0].Tag;
        }

        private void AddTube(string specimen)
        {
            if (project == null) return;
            Record t = new Record();
            t["specimen"] = specimen;
            t["extracted"] = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (!TubeDialog(t, "New DNA tube")) return;
            project.Tubes.Add(t);
            TubesChanged();
        }

        private void EditTube(Record t)
        {
            if (t == null || !TubeDialog(t, "DNA tube")) return;
            TubesChanged();
        }

        private void DeleteTube(Record t)
        {
            if (t == null || !Ui.Confirm(this, "Delete tube " + t.Get("tube") + " and its sequence?")) return;
            project.Tubes.Remove(t);
            TubesChanged();
        }

        private void TubesChanged()
        {
            dirty = true;
            Save();
            RefreshTabs();
        }

        private bool TubeDialog(Record t, string title)
        {
            using (Form f = Ui.Dialog(title, 520, 420))
            {
                Dictionary<string, Control> c = new Dictionary<string, Control>();
                TableLayoutPanel table = Ui.Form();
                table.Dock = DockStyle.Fill;
                table.AutoSize = false;
                c["tube"] = new TextBox();
                ComboBox specimen = new ComboBox();
                foreach (Record r in project.Specimens) specimen.Items.Add(r.Get("id"));
                c["specimen"] = specimen;
                c["tissue"] = new TextBox();
                c["extracted"] = new TextBox();
                ComboBox marker = new ComboBox();
                marker.Items.AddRange(Fields.Markers);
                c["marker"] = marker;
                c["accession"] = new TextBox();
                TextBox seq = new TextBox();
                seq.Multiline = true;
                seq.AcceptsReturn = true;
                seq.ScrollBars = ScrollBars.Vertical;
                seq.MaxLength = 0;
                seq.Font = new Font(FontFamily.GenericMonospace, 9f);
                seq.Height = 110;
                c["sequence"] = seq;
                c["notes"] = new TextBox();
                Ui.Row(table, "Tube label", c["tube"]);
                Ui.Row(table, "From specimen", c["specimen"]);
                Ui.Row(table, "Tissue", c["tissue"]);
                Ui.Row(table, "Extracted (YYYY-MM-DD)", c["extracted"]);
                Ui.Row(table, "Marker", c["marker"]);
                Ui.Row(table, "GenBank or BOLD number", c["accession"]);
                Ui.Row(table, "Sequence (paste)", c["sequence"]);
                Ui.Row(table, "Notes", c["notes"]);
                foreach (KeyValuePair<string, Control> pair in c) Ui.SetValue(pair.Value, t[pair.Key]);
                f.Controls.Add(table);
                Ui.OkCancel(f, "Save");
                f.ActiveControl = c["tube"];
                if (f.ShowDialog(this) != DialogResult.OK) return false;
                foreach (KeyValuePair<string, Control> pair in c) t[pair.Key] = pair.Value.Text.Trim();
                t["sequence"] = Checks.CleanSequence(t["sequence"]);
                return true;
            }
        }

        private static string Bases(Record t)
        {
            int n = Checks.CleanSequence(t["sequence"]).Replace("-", "").Length;
            return n == 0 ? "" : n.ToString(CultureInfo.InvariantCulture);
        }

        private void FillOwnTubes()
        {
            ownTubes.Items.Clear();
            if (current == null || project == null) return;
            foreach (Record t in project.TubesOf(current.Get("id")))
            {
                ListViewItem item = new ListViewItem(new string[] { t.Get("tube"), t.Get("marker"), t.Get("accession"), Bases(t) });
                item.Tag = t;
                ownTubes.Items.Add(item);
            }
        }

        private void RefreshTabs()
        {
            tubeList.Items.Clear();
            problemList.Items.Clear();
            FillOwnTubes();
            if (project == null) return;
            foreach (Record t in project.Tubes)
            {
                ListViewItem item = new ListViewItem(new string[] { t.Get("tube"), t.Get("specimen"), t.Get("tissue"), t.Get("extracted"), t.Get("marker"), t.Get("accession"), Bases(t) });
                item.Tag = t;
                tubeList.Items.Add(item);
            }
            List<Problem> problems = Checks.Run(project, DateTime.Today);
            foreach (Problem p in problems)
            {
                ListViewItem item = new ListViewItem(new string[] { p.Specimen, p.Tube, p.Text });
                item.Tag = p;
                problemList.Items.Add(item);
            }
            checkPage.Text = "Check for gaps (" + problems.Count + ")";
        }

        public void SelectTab(int index) { tabs.SelectedIndex = index; }

        // ---------- export ----------

        private void ExportDarwinCore()
        {
            if (project == null) return;
            Save();
            SaveText("occurrences.csv", "CSV table|*.csv", delegate(string file)
            {
                Project.Write(file, Export.DarwinCore(project), true);
                int gaps = Checks.Run(project, DateTime.Today).Count;
                Ui.Say(this, project.Specimens.Count + " specimen(s) written." + (gaps > 0 ? "\r\n\r\nThere are still " + gaps + " gap(s) on the Check tab. Unreadable dates and coordinates were left empty." : ""));
            });
        }

        private void ExportFasta()
        {
            if (project == null) return;
            Save();
            int count, skipped;
            string text = Export.Fasta(project, out count, out skipped);
            if (count == 0) { Ui.Say(this, "There are no usable sequences yet."); return; }
            SaveText("sequences.fasta", "FASTA|*.fasta;*.fas;*.fa", delegate(string file)
            {
                Project.Write(file, text, false);
                Ui.Say(this, count + " sequence(s) written." + (skipped > 0 ? "\r\n" + skipped + " skipped because they have letters that are not DNA codes." : ""));
            });
        }

        private void SaveText(string name, string filter, Action<string> write)
        {
            using (SaveFileDialog save = new SaveFileDialog())
            {
                save.FileName = name;
                save.Filter = filter;
                save.InitialDirectory = project.Folder;
                if (save.ShowDialog(this) != DialogResult.OK) return;
                string file = Path.GetFullPath(save.FileName);
                foreach (string own in new string[] { "specimens.csv", "tubes.csv", "project.txt" })
                    if (string.Equals(file, Path.GetFullPath(Path.Combine(project.Folder, own)), StringComparison.OrdinalIgnoreCase))
                    {
                        Ui.Say(this, own + " holds your project. Please choose another name.");
                        return;
                    }
                Try(delegate { write(file); });
            }
        }

        private void PrintLabels()
        {
            if (project == null || project.Specimens.Count == 0) return;
            List<Record> chosen = new List<Record>();
            using (Form f = Ui.Dialog("Print labels", 380, 420))
            {
                CheckedListBox box = new CheckedListBox();
                box.Dock = DockStyle.Fill;
                box.CheckOnClick = true;
                foreach (Record r in project.Specimens)
                    box.Items.Add(r.Get("id") + "   " + r.Get("name"), true);
                f.Controls.Add(box);
                f.Controls.Add(Ui.Bar(
                    Ui.Button("All", delegate { for (int i = 0; i < box.Items.Count; i++) box.SetItemChecked(i, true); }),
                    Ui.Button("None", delegate { for (int i = 0; i < box.Items.Count; i++) box.SetItemChecked(i, false); })));
                Ui.OkCancel(f, "Preview");
                if (f.ShowDialog(this) != DialogResult.OK) return;
                foreach (int i in box.CheckedIndices) chosen.Add(project.Specimens[i]);
            }
            if (chosen.Count == 0) return;
            Try(delegate
            {
                using (PrintDocument doc = new PrintDocument())
                using (PrintPreviewDialog preview = new PrintPreviewDialog())
                {
                    if (!doc.PrinterSettings.IsValid) { Ui.Say(this, "Windows has no printer set up. Add one (\"Microsoft Print to PDF\" works too) and try again."); return; }
                    int next = 0;
                    doc.DocumentName = "Specimen labels";
                    doc.DefaultPageSettings.Margins = new Margins(30, 30, 40, 40);
                    doc.BeginPrint += delegate { next = 0; };
                    doc.PrintPage += delegate(object s, PrintPageEventArgs e)
                    {
                        Labels.DrawPage(e.Graphics, e.MarginBounds, chosen, next);
                        next += Labels.PerPage;
                        e.HasMorePages = next < chosen.Count;
                    };
                    using (PrintDialog choose = new PrintDialog())
                    {
                        choose.Document = doc;
                        choose.UseEXDialog = true;
                        if (choose.ShowDialog(this) != DialogResult.OK) return;
                    }
                    preview.Document = doc;
                    preview.Width = 800;
                    preview.Height = 700;
                    preview.ShowDialog(this);
                }
            });
        }

        // ---------- helpers ----------

        private void Try(MethodInvoker action)
        {
            try { action(); }
            catch (Exception e) { MessageBox.Show(this, e.Message, "Specimen Trail", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void OpenPath(string path) { Try(delegate { Process.Start(path); }); }
    }
}
