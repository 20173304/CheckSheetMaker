using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    partial class MainForm
    {
        void ConfigureResults(Label origin)
        {
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            Theme.StyleGrid(grid);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(33, 42, 54);
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersHeight = 34;
            grid.RowTemplate.Height = 28;
            foreach (var name in Excel.Headers)
            {
                var col = grid.Columns[grid.Columns.Add(name, name)];
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                switch (name)
                {
                    case "Time":
                        col.Width = 138;
                        break;
                    case "seq":
                        col.Width = 48;
                        break;
                    case "비고":
                        col.Width = 60;
                        break;
                    case "검증결과":
                        col.Width = 82;
                        break;
                    case "from":
                    case "to":
                        col.Width = 99;
                        break;
                    default:
                        col.MinimumWidth = name == "메시지" ? 136 : 106;
                        col.FillWeight = name == "메시지" ? 150 : 100;
                        col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                        break;
                }
            }
            int statusColumn = grid.Columns["검증결과"].Index;
            grid.CellValueNeeded += (s, e) =>
            {
                if (e.RowIndex >= visibleRows.Count)
                    return;
                var r = visibleRows[e.RowIndex];
                switch (grid.Columns[e.ColumnIndex].Name)
                {
                    case "Time":
                        e.Value = r.Time;
                        break;
                    case "시나리오":
                        e.Value = r.Scenario;
                        break;
                    case "seq":
                        e.Value = e.RowIndex + 1;
                        break;
                    case "from":
                        e.Value = r.From;
                        break;
                    case "to":
                        e.Value = r.To;
                        break;
                    case "메시지":
                        e.Value = r.Name;
                        break;
                    case "테스트 로그":
                        e.Value = r.Raw;
                        break;
                    case "검증결과":
                        e.Value = r.Status;
                        break;
                    default:
                        e.Value = "";
                        break;
                }
            };
            grid.CellFormatting += (s, e) =>
            {
                if (e.ColumnIndex == statusColumn && Equals(e.Value, Log.Failure))
                {
                    e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = Color.FromArgb(155, 45, 58);
                    e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = Color.White;
                }
            };
            grid.CurrentCellChanged += (s, e) =>
            {
                int i = grid.CurrentCell == null ? -1 : grid.CurrentCell.RowIndex;
                origin.Text = i >= 0 && i < visibleRows.Count ? "원본 파일   " + visibleRows[i].SourceFile : "";
                detail.Text = i >= 0 && i < visibleRows.Count ? visibleRows[i].Raw.Replace("\n", "\r\n") : "";
            };
            InstallMenu();
        }

        void InstallMenu()
        {
            var menu = new ContextMenuStrip { BackColor = Theme.Surface, ForeColor = Theme.Ink, Font = Font };
            Disposed += (s, e) => menu.Dispose();
            grid.CellMouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex < 0)
                    return;
                grid.CurrentCell = grid[e.ColumnIndex, e.RowIndex];
                var row = visibleRows[e.RowIndex];
                var oldItems = menu.Items.Cast<ToolStripItem>().ToArray();
                menu.Items.Clear();
                foreach (var old in oldItems)
                    old.Dispose();
                var group = new ToolStripMenuItem("시나리오 지정") { ForeColor = Theme.Ink, Enabled = row.Name.Length > 0 };
                menu.Items.Add(group);
                group.DropDown.BackColor = Theme.Surface;
                Action<string> assign = value => Guard(this, () =>
                {
                    var rules = new Dictionary<string, string>(scenarios);
                    var names = new HashSet<string>(categories);
                    if (value == null)
                        rules.Remove(row.Name);
                    else
                    {
                        rules[row.Name] = value;
                        names.Add(value);
                    }
                    Commit(rules, names);
                });
                foreach (var category in categories.OrderBy(n => n))
                    MenuAction(group.DropDownItems, category, () => assign(category)).Checked = row.Scenario == category;
                group.DropDownItems.Add(new ToolStripSeparator());
                MenuAction(group.DropDownItems, "＋ 새 시나리오", () =>
                {
                    var name = AskName(this, null);
                    if (name != null)
                        assign(name);
                });
                MenuAction(group.DropDownItems, "지정 해제", () => assign(null)).Enabled = row.Scenario.Length > 0;
                MenuAction(menu.Items, "같은 메시지명 모두 제외", () =>
                {
                    for (int i = 0; i < exclusions.Items.Count; i++)
                        if (((MessageGroup)exclusions.Items[i]).Name == row.Name)
                            exclusions.SetItemChecked(i, true);
                });
                MenuAction(menu.Items, "메시지명 복사", () => Guard(this, () => Clipboard.SetText(row.Name))).Enabled = row.Name.Length > 0;
                MenuAction(menu.Items, "테스트 로그 복사", () => Guard(this, () => Clipboard.SetText(row.Raw)));
                menu.Show(Cursor.Position);
            };
        }
    }
}
