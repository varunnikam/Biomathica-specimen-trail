using System;
using System.Drawing;
using System.Windows.Forms;

namespace SpecimenTrail
{
    /// <summary>Small helpers so every window is built the same way, with standard Windows controls.</summary>
    public static class Ui
    {
        public static Button Button(string text, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = new Size(80, 26);
            b.UseVisualStyleBackColor = true;
            b.Click += click;
            return b;
        }

        public static string Lines(string s) { return s.Replace("\r\n", "\n").Replace("\n", "\r\n"); }

        /// <summary>Shows a stored value. A drop-down list selects the matching entry, or shows the text as typed.</summary>
        public static void SetValue(Control c, string value)
        {
            ComboBox box = c as ComboBox;
            if (box != null)
            {
                box.SelectedIndex = box.Items.IndexOf(value);
                if (box.SelectedIndex < 0) box.Text = value;
            }
            else c.Text = Lines(value);
        }

        public static FlowLayoutPanel Bar(params Control[] controls)
        {
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.AutoSize = true;
            p.Dock = DockStyle.Bottom;
            p.Padding = new Padding(3);
            p.Controls.AddRange(controls);
            return p;
        }

        public static ListView List(params object[] columnsAndWidths)
        {
            ListView v = new ListView();
            v.View = View.Details;
            v.FullRowSelect = true;
            v.HideSelection = false;
            v.MultiSelect = false;
            v.Dock = DockStyle.Fill;
            for (int i = 0; i < columnsAndWidths.Length; i += 2)
                v.Columns.Add((string)columnsAndWidths[i], (int)columnsAndWidths[i + 1]);
            return v;
        }

        public static TableLayoutPanel Form()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.ColumnCount = 2;
            t.AutoSize = true;
            t.Dock = DockStyle.Top;
            t.Padding = new Padding(6);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        public static void Heading(TableLayoutPanel t, string text)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold);
            l.AutoSize = true;
            l.Margin = new Padding(3, 10, 3, 4);
            t.Controls.Add(l);
            t.SetColumnSpan(l, 2);
        }

        public static void Row(TableLayoutPanel t, string label, Control input)
        {
            Label l = new Label();
            l.Text = label;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            t.Controls.Add(l);
            t.Controls.Add(input);
        }

        public static bool Confirm(IWin32Window owner, string text)
        {
            return MessageBox.Show(owner, text, "Specimen Trail", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.OK;
        }

        public static void Say(IWin32Window owner, string text)
        {
            MessageBox.Show(owner, text, "Specimen Trail", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static Form Dialog(string title, int width, int height)
        {
            Form f = new Form();
            f.Text = title;
            f.Font = SystemFonts.MessageBoxFont;
            f.AutoScaleDimensions = new SizeF(96f, 96f);
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ClientSize = new Size(width, height);
            f.StartPosition = FormStartPosition.CenterParent;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ShowInTaskbar = false;
            return f;
        }

        public static void OkCancel(Form f, string okText)
        {
            Button cancel = Button("Cancel", delegate { });
            cancel.DialogResult = DialogResult.Cancel;
            Button ok = Button(okText, delegate { });
            ok.DialogResult = DialogResult.OK;
            FlowLayoutPanel bar = Bar(cancel, ok);
            bar.FlowDirection = FlowDirection.RightToLeft;
            f.Controls.Add(bar);
            f.AcceptButton = ok;
            f.CancelButton = cancel;
        }
    }
}
