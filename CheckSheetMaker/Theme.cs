using System;
using System.Drawing;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    internal static class Theme
    {
        public static readonly Color Thumb = Color.FromArgb(94, 116, 140);
        public static readonly Color ThumbHover = Color.FromArgb(94, 175, 178);
        public static readonly Color ThumbActive = Color.FromArgb(68, 204, 190);
        public static readonly Color Canvas = Color.FromArgb(18, 23, 31);
        public static readonly Color Surface = Color.FromArgb(29, 36, 47);
        public static readonly Color Raised = Color.FromArgb(48, 61, 78);
        public static readonly Color Ink = Color.FromArgb(225, 232, 241);
        public static readonly Color Muted = Color.FromArgb(171, 189, 207);
        public static readonly Color Accent = Color.FromArgb(14, 112, 110);
        public static readonly Color Selection = Color.FromArgb(30, 80, 88);

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);

        public static void StyleWindow(Form form)
        {
            form.BackColor = Canvas;
            form.ForeColor = Ink;
            form.HandleCreated += (sender, args) =>
            {
                int enabled = 1;
                if (DwmSetWindowAttribute(form.Handle, 20, ref enabled, 4) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref enabled, 4);
            };
        }

        public static void StyleGrid(DataGridView table)
        {
            table.DefaultCellStyle.BackColor = Surface;
            table.DefaultCellStyle.ForeColor = Ink;
            table.DefaultCellStyle.SelectionBackColor = Selection;
            table.DefaultCellStyle.SelectionForeColor = Ink;
            table.ColumnHeadersDefaultCellStyle.BackColor = Raised;
            table.ColumnHeadersDefaultCellStyle.SelectionBackColor = Raised;
            table.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
            table.GridColor = Raised;
        }

        public static void StyleChoice(ComboBox box, string placeholder = "", bool center = false)
        {
            box.FlatStyle = FlatStyle.Flat;
            box.BackColor = Raised;
            box.ForeColor = Ink;
            box.DrawMode = DrawMode.OwnerDrawFixed;
            box.ItemHeight = 24;
            box.DrawItem += (sender, e) =>
            {
                int index = e.Index < 0 ? box.SelectedIndex : e.Index;
                var color = (e.State & DrawItemState.Selected) != 0 ? Selection : Raised;
                using (var brush = new SolidBrush(color))
                    e.Graphics.FillRectangle(brush, e.Bounds);
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                if (center)
                    flags |= TextFormatFlags.HorizontalCenter;
                TextRenderer.DrawText(e.Graphics, index < 0 ? placeholder : box.Items[index].ToString(),
                    box.Font, e.Bounds, Ink, flags);
                e.DrawFocusRectangle();
            };
        }
    }
}
