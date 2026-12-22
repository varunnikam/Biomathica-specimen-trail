using System;
using System.Collections.Generic;
using System.Drawing;

namespace SpecimenTrail
{
    /// <summary>Draws labels, 3 across and 8 down. Units are hundredths of an inch, as printers use them.</summary>
    public static class Labels
    {
        public const int Columns = 3, Rows = 8, PerPage = Columns * Rows;

        public static void DrawPage(Graphics g, RectangleF area, IList<Record> specimens, int start)
        {
            float w = area.Width / Columns, h = area.Height / Rows;
            for (int i = 0; i < PerPage && start + i < specimens.Count; i++)
                Draw(g, new RectangleF(area.X + (i % Columns) * w, area.Y + (i / Columns) * h, w, h), specimens[start + i]);
        }

        public static void Draw(Graphics g, RectangleF box, Record r)
        {
            using (Pen cut = new Pen(Color.Silver, 0.5f))
                g.DrawRectangle(cut, box.X, box.Y, box.Width, box.Height);

            bool[,] code = Qr.Encode(r.Get("id"));
            int n = code.GetLength(0);
            float side = Math.Min(box.Height - 8, box.Width * 0.36f);
            float cell = side / (n + 8); // 4 modules of white on every side
            float left = box.X + 4, top = box.Y + (box.Height - side) / 2;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    if (code[y, x])
                        g.FillRectangle(Brushes.Black, left + (x + 4) * cell, top + (y + 4) * cell, cell + 0.05f, cell + 0.05f);

            float textLeft = left + side + 2, textWidth = box.Right - textLeft - 4;
            // Sizes are in 1/100 inch, the page unit: 12.5 is 9 point.
            using (StringFormat oneLine = new StringFormat(StringFormatFlags.NoWrap))
            using (Font bold = new Font("Arial", 12.5f, FontStyle.Bold, GraphicsUnit.World))
            using (Font italic = new Font("Arial", 10f, FontStyle.Italic, GraphicsUnit.World))
            using (Font plain = new Font("Arial", 9f, FontStyle.Regular, GraphicsUnit.World))
            {
                oneLine.Trimming = StringTrimming.EllipsisCharacter;
                float y = box.Y + 8;
                string[] lines = {
                    r.Get("id"), r.Get("name"), r.Get("locality"),
                    (r.Get("country") + "  " + r.Get("collected")).Trim(),
                    r.Get("collector").Length > 0 ? "leg. " + r.Get("collector") : "",
                    r.Get("identifiedBy").Length > 0 ? "det. " + r.Get("identifiedBy") : ""
                };
                Font[] fonts = { bold, italic, plain, plain, plain, plain };
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Length == 0) continue;
                    float lineHeight = fonts[i].Size * 1.22f;
                    if (y + lineHeight > box.Bottom - 2) break;
                    g.DrawString(lines[i], fonts[i], Brushes.Black, new RectangleF(textLeft, y, textWidth, lineHeight + 1), oneLine);
                    y += lineHeight;
                }
            }
        }
    }
}
