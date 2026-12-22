// Opens the real window on a small project and checks what it shows. Used by the build on GitHub.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace SpecimenTrail
{
    public static class UiCheck
    {
        private static int failed;

        private static void Check(bool ok, string name)
        {
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + name);
            if (!ok) failed++;
        }

        private static T Part<T>(object o, string name)
        {
            return (T)o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        }

        [STAThread]
        public static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string dir = Path.Combine(Path.GetTempPath(), "specimen-trail-ui-" + Guid.NewGuid().ToString("N"));
            Project p = Project.Create(dir, "UI");
            Record a = p.AddSpecimen();
            a["name"] = "Lumbricus terrestris";
            a["preservation"] = "Ethanol";
            Record b = p.AddSpecimen();
            b["preservation"] = "my own method";
            Record t = new Record();
            t["tube"] = "D01";
            t["specimen"] = a["id"];
            p.Tubes.Add(t);
            p.Save();

            using (MainForm form = new MainForm())
            {
                form.Show();
                form.ShowProject(Project.Open(dir));
                Application.DoEvents();
                Dictionary<string, Control> inputs = Part<Dictionary<string, Control>>(form, "inputs");
                ListView list = Part<ListView>(form, "specimenList");
                Check(list.Items.Count == 2, "both specimens are listed");
                Check(inputs["name"].Text == "Lumbricus terrestris", "the first specimen is shown");
                Check(inputs["preservation"].Text == "Ethanol", "the drop-down shows a listed value");
                Check(Part<ListView>(form, "ownTubes").Items.Count == 1, "its tube is listed");

                list.Items[1].Selected = true;
                Application.DoEvents();
                Check(inputs["preservation"].Text == "my own method", "the drop-down shows a typed value");
                inputs["name"].Text = "Apis mellifera";
                ((ComboBox)inputs["preservation"]).SelectedIndex = 1;
                form.SelectTab(1);
                Check(Part<ListView>(form, "tubeList").Items.Count == 1, "tube tab");
                form.SelectTab(2);
                Check(Part<ListView>(form, "problemList").Items.Count > 0, "check tab lists gaps");
                form.Close();
            }

            Project again = Project.Open(dir);
            Check(again.Specimens[1]["name"] == "Apis mellifera", "typing is saved");
            Check(again.Specimens[1]["preservation"] == Fields.Preservations[1], "a drop-down choice is saved");
            Check(again.Specimens[0]["name"] == "Lumbricus terrestris", "the other specimen is untouched");
            Directory.Delete(dir, true);
            return failed == 0 ? 0 : 1;
        }
    }
}
