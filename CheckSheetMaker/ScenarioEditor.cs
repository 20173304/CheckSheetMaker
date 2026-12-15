using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    partial class MainForm
    {
        sealed class ScenarioEditor : Form
        {
            readonly Dictionary<string, string> rules;
            readonly HashSet<string> names, messages, marked = new HashSet<string>();
            readonly ListBox groups = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Surface,
                ForeColor = Theme.Ink,
                BorderStyle = BorderStyle.None,
                IntegralHeight = false,
                AllowDrop = true,
                HorizontalScrollbar = true
            };
            readonly DataGridView table = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Theme.Surface,
                BorderStyle = BorderStyle.None,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                EnableHeadersVisualStyles = false
            };
            readonly TextBox search = new TextBox { Width = 248, BackColor = Theme.Surface, ForeColor = Theme.Ink };
            readonly ComboBox destination = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 194 };
            readonly Label status = new Label { AutoSize = true, Margin = new Padding(5, 12, 12, 0) };
            readonly Button rename = Small("이름 변경"), remove = Small("삭제"), apply = Small("적용", 78, true);
            string[] ordered, visibleNames;
            bool refreshing;
            string Current
            {
                get
                {
                    return groups.SelectedIndex < 2 ? null : ordered[groups.SelectedIndex - 2];
                }
            }

            static Button Small(string label, int width = 96, bool primary = false)
            {
                var button = ActionButton(label, primary ? Theme.Accent : Theme.Raised);
                button.Width = width;
                button.Height = 34;
                return button;
            }

            public ScenarioEditor(MainForm app, Dictionary<string, string> pending, string[] selectedNames)
            {
                Text = "시나리오 고급 설정";
                Font = app.Font;
                Theme.StyleWindow(this);
                StartPosition = FormStartPosition.CenterParent;
                ClientSize = new Size(1050, 638);
                MinimumSize = new Size(980, 490);
                Padding = new Padding(16);
                rules = new Dictionary<string, string>(pending);
                names = new HashSet<string>(app.categories);
                names.UnionWith(rules.Values);
                messages = new HashSet<string>(selectedNames);

                var left = new Panel { Dock = DockStyle.Left, Width = 235, Padding = new Padding(0, 0, 13, 0) };
                var right = new Panel { Dock = DockStyle.Fill };
                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(0, 8, 0, 0), FlowDirection = FlowDirection.RightToLeft };
                Controls.AddRange(new Control[] { right, left, footer });
                var add = Small("＋ 시나리오 추가", 206);
                var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 84 };
                actions.Controls.AddRange(new Control[] { add, rename, remove });
                left.Controls.AddRange(new Control[] { ScrollSurface.Wrap(groups), actions, new Label { Dock = DockStyle.Top, Height = 46, Text = "시나리오", Font = new Font(Font, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft } });
                var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46 };
                var all = Small("전체 선택");
                var noneButton = Small("선택 해제");
                search.Margin = new Padding(3, 7, 12, 0);
                top.Controls.AddRange(new Control[] { new Label { Text = "메시지 검색", Width = 84, Height = 34, TextAlign = ContentAlignment.MiddleLeft }, search, all, noneButton });
                var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(0, 8, 0, 0) };
                var unassign = Small("지정 해제");
                Theme.StyleChoice(destination, "시나리오 선택");
                destination.Margin = new Padding(3, 7, 4, 0);
                bottom.Controls.AddRange(new Control[] { destination, apply, unassign, status });
                right.Controls.AddRange(new Control[] { ScrollSurface.Wrap(table), bottom, top });
                var save = Small("저장", 102, true);
                var cancel = Small("취소");
                var export = Small("내보내기");
                var import = Small("가져오기");
                footer.Controls.AddRange(new Control[]{save,cancel,export,import,
                    new Label { Text="메시지를 왼쪽 시나리오로 끌어도 지정할 수 있습니다.", ForeColor=Theme.Muted,
                        Width=400, Height=34, TextAlign=ContentAlignment.MiddleLeft }});
                cancel.DialogResult = DialogResult.Cancel;
                CancelButton = cancel;
                save.Click += (s, e) => Guard(this, () => { app.Commit(rules, names); DialogResult = DialogResult.OK; });
                export.Click += (s, e) => Guard(this, () => Export());
                import.Click += (s, e) => Guard(this, () => Import());
                add.Click += (s, e) => ChangeName(null);
                rename.Click += (s, e) => ChangeName(Current);
                remove.Click += (s, e) => DeleteCategory();
                apply.Click += (s, e) => Assign((string)destination.SelectedItem);
                unassign.Click += (s, e) => Assign(null);
                groups.SelectedIndexChanged += (s, e) => { if (!refreshing) ShowMessages(); };
                search.TextChanged += (s, e) => ShowMessages();
                all.Click += (s, e) => { marked.UnionWith(visibleNames); ShowChecks(); };
                noneButton.Click += (s, e) => { marked.Clear(); ShowChecks(); };
                destination.SelectedIndexChanged += (s, e) => UpdateStatus();
                SetupTable();
                RefreshGroups();
            }

            void SetupTable()
            {
                Theme.StyleGrid(table);
                table.ColumnHeadersHeight = 36;
                table.RowTemplate.Height = 32;

                table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
                table.Columns.Add(new DataGridViewCheckBoxColumn { Width = 46, Name = "선택" });
                table.Columns.Add("name", "메시지명");
                table.Columns.Add("category", "시나리오  ·  더블클릭으로 변경");
                foreach (DataGridViewColumn col in table.Columns)
                {
                    col.SortMode = DataGridViewColumnSortMode.NotSortable;
                    if (col.Index > 0)
                        col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                }
                table.CellClick += (s, e) =>
                {
                    if (e.RowIndex < 0 || e.ColumnIndex != 0)
                        return;
                    var key = visibleNames[e.RowIndex];
                    if (!marked.Add(key))
                        marked.Remove(key);
                    ShowChecks();
                };
                table.CellDoubleClick += (s, e) =>
                {
                    if (e.RowIndex < 0 || e.ColumnIndex <= 0)
                        return;
                    var key = visibleNames[e.RowIndex];
                    var menu = new ContextMenuStrip { BackColor = Theme.Surface, ForeColor = Theme.Ink };
                    foreach (var name in ordered)
                        MenuAction(menu.Items, name, () => { rules[key] = name; RefreshGroups(); });
                    MenuAction(menu.Items, "＋ 새 시나리오", () =>
                    {
                        var name = AskName(this, null);
                        if (name != null)
                        {
                            names.Add(name);
                            rules[key] = name;
                            RefreshGroups(name);
                        }
                    });
                    MenuAction(menu.Items, "지정 해제", () => { rules.Remove(key); RefreshGroups(); });
                    menu.Closed += (sender, args) => BeginInvoke(new Action(menu.Dispose));
                    menu.Show(Cursor.Position);
                };
                Point down = Point.Empty;
                string dragged = null;
                table.CellMouseDown += (s, e) =>
                {
                    dragged = e.Button == MouseButtons.Left && e.RowIndex >= 0 && e.ColumnIndex > 0 ? visibleNames[e.RowIndex] : null;
                    down = Cursor.Position;
                };
                table.MouseMove += (s, e) =>
                {
                    if (dragged == null || e.Button != MouseButtons.Left ||
                        (Math.Abs(Cursor.Position.X - down.X) < 6 && Math.Abs(Cursor.Position.Y - down.Y) < 6))
                        return;
                    string key = dragged;
                    dragged = null;
                    table.DoDragDrop(new DataObject("CheckSheetMaker.Message", key), DragDropEffects.Move);
                };
                groups.DragOver += (s, e) =>
                {
                    int index = groups.IndexFromPoint(groups.PointToClient(new Point(e.X, e.Y)));
                    e.Effect = index >= 1 && e.Data.GetDataPresent("CheckSheetMaker.Message") ? DragDropEffects.Move : DragDropEffects.None;
                };
                groups.DragDrop += (s, e) =>
                {
                    int index = groups.IndexFromPoint(groups.PointToClient(new Point(e.X, e.Y)));
                    string key = e.Data.GetData("CheckSheetMaker.Message") as string;
                    if (index < 1 || !messages.Contains(key))
                        return;
                    if (!marked.Contains(key))
                    {
                        marked.Clear();
                        marked.Add(key);
                    }
                    Assign(index == 1 ? null : ordered[index - 2]);
                };
            }

            void RefreshGroups(string preferred = null)
            {
                string filter = Current;
                bool unassigned = groups.SelectedIndex == 1;
                string last = preferred ?? (string)destination.SelectedItem;
                ordered = names.OrderBy(n => n).ToArray();
                var counts = messages.Where(rules.ContainsKey).Select(n => rules[n]).GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
                refreshing = true;
                groups.BeginUpdate();
                groups.Items.Clear();
                groups.Items.Add("전체   " + messages.Count);
                groups.Items.Add("미지정   " + (messages.Count - counts.Values.Sum()));
                foreach (string name in ordered)
                    groups.Items.Add(name + "   " + (counts.ContainsKey(name) ? counts[name] : 0));
                groups.SelectedIndex = unassigned ? 1 : filter != null && names.Contains(filter) ? Array.IndexOf(ordered, filter) + 2 : 0;
                groups.EndUpdate();
                destination.Items.Clear();
                destination.Items.AddRange(ordered);
                destination.SelectedIndex = names.Contains(last) ? Array.IndexOf(ordered, last) : ordered.Length > 0 ? 0 : -1;
                refreshing = false;
                ShowMessages();
            }

            void ShowMessages()
            {
                marked.Clear();
                string filter = Current;
                rename.Enabled = remove.Enabled = filter != null;
                string query = search.Text.Trim();
                visibleNames = messages.Where(n => n.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    (groups.SelectedIndex == 0 || (rules.ContainsKey(n) ? rules[n] == filter : groups.SelectedIndex == 1)))
                    .OrderBy(n => n).ToArray();
                table.Rows.Clear();
                foreach (var key in visibleNames)
                    table.Rows.Add(false, key, rules.ContainsKey(key) ? rules[key] : "미지정");
                UpdateStatus();
            }

            void ShowChecks()
            {
                for (int i = 0; i < visibleNames.Length; i++)
                    table[0, i].Value = marked.Contains(visibleNames[i]);
                UpdateStatus();
            }

            void UpdateStatus()
            {
                apply.Enabled = marked.Count > 0 && destination.SelectedIndex >= 0;
                status.Text = string.Format("선택 {0}개   ·   지정 {1} / {2}", marked.Count, messages.Count(rules.ContainsKey), messages.Count);
            }

            void Assign(string name)
            {
                if (marked.Count == 0)
                    return;
                foreach (string key in marked)
                    if (name == null)
                        rules.Remove(key);
                    else
                        rules[key] = name;
                RefreshGroups(name);
            }

            void ChangeName(string old)
            {
                string name = AskName(this, old);
                if (name == null || name == old)
                    return;
                if (!names.Add(name))
                {
                    MessageBox.Show(this, "이미 있는 이름입니다.");
                    return;
                }
                if (old != null)
                {
                    names.Remove(old);
                    foreach (string key in rules.Keys.Where(k => rules[k] == old).ToArray())
                        rules[key] = name;
                }
                var selected = marked.ToArray();
                RefreshGroups(name);
                if (old != null)
                    groups.SelectedIndex = Array.IndexOf(ordered, name) + 2;
                marked.UnionWith(selected.Intersect(visibleNames));
                ShowChecks();
            }

            void DeleteCategory()
            {
                string name = Current;
                if (name == null || MessageBox.Show(this, "‘" + name + "’ 시나리오를 삭제하고 해당 메시지를 미지정으로 돌릴까요?",
                    "시나리오 삭제", MessageBoxButtons.YesNo) != DialogResult.Yes)
                    return;
                foreach (string key in rules.Keys.Where(k => rules[k] == name).ToArray())
                    rules.Remove(key);
                names.Remove(name);
                RefreshGroups();
            }

            void Export()
            {
                using (var file = new SaveFileDialog { Filter = "시나리오 설정|*.txt", FileName = "CheckSheet_Scenarios.txt" })
                {
                    if (file.ShowDialog(this) != DialogResult.OK)
                        return;
                    if (string.Equals(file.FileName, RulesPath, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("내보내기 파일은 기본 설정과 다른 위치에 저장하세요.");
                    WriteSettings(file.FileName, rules, names);
                }
            }

            void Import()
            {
                using (var file = new OpenFileDialog { Filter = "시나리오 설정|*.txt" })
                {
                    if (file.ShowDialog(this) != DialogResult.OK)
                        return;
                    var incoming = new HashSet<string>();
                    var imported = ReadSettings(file.FileName, incoming);
                    int changes = imported.Count(p => rules.ContainsKey(p.Key) && rules[p.Key] != p.Value);
                    if (changes > 0 && MessageBox.Show(this, changes + "개 메시지의 기존 분류를 가져온 값으로 변경할까요?",
                        "분류 변경", MessageBoxButtons.YesNo) != DialogResult.Yes)
                        return;
                    names.UnionWith(incoming);

                    foreach (var pair in imported)
                        rules[pair.Key] = pair.Value;
                    RefreshGroups();
                }
            }
        }
    }
}
