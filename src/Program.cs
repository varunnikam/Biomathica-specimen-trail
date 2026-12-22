using System;
using System.Windows.Forms;

namespace SpecimenTrail
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MainForm form = new MainForm();
            // A project folder can be dropped onto the program's icon.
            if (args.Length == 1 && Project.Exists(args[0]))
            {
                try { form.ShowProject(Project.Open(args[0])); }
                catch (Exception e) { MessageBox.Show(e.Message, "Specimen Trail"); }
            }
            Application.Run(form);
        }
    }
}
