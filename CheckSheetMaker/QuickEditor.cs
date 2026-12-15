using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    partial class MainForm
    {
        sealed class QuickEditor : Form
        {
            readonly DataGridView table = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Theme.Surface,
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                MultiSelect = false,
                EnableHeadersVisualStyles = false,
                EditMode = DataGridViewEditMode.EditOnEnter
            };
            readonly TextBox search = new TextBox { Dock = DockStyle.Fill, BackColor = Theme.Surface, ForeColor = Theme.Ink };
            readonly Dictionary<string, string> draft;
            readonly string[] messages;

            public QuickEditor(MainForm app, string[] selectedNames)
            {
                Text = "시나리오 컬럼명 설정";
                Font = app.Font;
                Theme.StyleWindow(this);
                StartPosition = FormStartPosition.CenterParent;
                ClientSize = new Size(720, 520);
                MinimumSize = new Size(540, 360);
                Padding = new Padding(16);
                draft = new Dictionary<string, string>(app.scenarios);
                messages = selectedNames;

                var hint = new Label
                {
                    Dock = DockStyle.Top,
                    Height = 38,
                    ForeColor = Theme.Muted,
                    Text = messages.Length == 0 ? "선택한 파일과 분석 대상에 해당하는 메시지명이 없습니다."
                        : "오른쪽 칸에 시나리오를 입력하세요. 내용을 지우면 지정이 해제됩니다."
                };
                var filter = new Panel { Dock = DockStyle.Top, Height = 40 };
                filter.Controls.Add(search);
                filter.Controls.Add(new Label { Text = "메시지 검색", Dock = DockStyle.Left, Width = 100, Padding = new Padding(0, 3, 0, 0) });
                var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(0, 12, 0, 0) };
                var save = ActionButton("저장", Theme.Accent);
                var cancel = ActionButton("취소", Theme.Raised);
                var more = ActionButton("고급 설정", Theme.Canvas);
                more.ForeColor = Theme.Muted;
                more.Dock = DockStyle.Left;
                save.Dock = cancel.Dock = DockStyle.Right;
                save.Width = cancel.Width = 100;
                footer.Controls.AddRange(new Control[] { more, cancel, save });
                cancel.DialogResult = DialogResult.Cancel;
                CancelButton = cancel;
                Controls.AddRange(new Control[] { ScrollSurface.Wrap(table), filter, hint, footer });

                Theme.StyleGrid(table);
                table.DefaultCellStyle.Padding = new Padding(6, 0, 0, 0);

                table.ColumnHeadersHeight = 36;
                table.RowTemplate.Height = 34;
                table.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = "메시지명",
                    ReadOnly = true,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });
                table.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = "시나리오 컬럼명 설정",
                    MaxInputLength = Excel.MaxCellLength,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });
                table.Columns[0].DefaultCellStyle.ForeColor = Theme.Muted;
                table.CellValueChanged += (s, e) =>
                {
                    if (e.RowIndex < 0 || e.ColumnIndex != 1)
                        return;
                    string name = (string)table[0, e.RowIndex].Value;
                    if (name == null)
                        return;
                    string value = (table[1, e.RowIndex].Value as string ?? "").Trim();
                    if (value.Length == 0)
                        draft.Remove(name);
                    else
                        draft[name] = value;
                };
                table.EditingControlShowing += (s, e) =>
                {
                    var input = e.Control as TextBox;
                    if (input == null)
                        return;
                    var values = new AutoCompleteStringCollection();
                    values.AddRange(app.categories.Union(draft.Values).OrderBy(n => n).ToArray());
                    input.AutoCompleteMode = AutoCompleteMode.None;
                    input.AutoCompleteCustomSource = values;
                    input.AutoCompleteSource = AutoCompleteSource.CustomSource;
                    input.AutoCompleteMode = AutoCompleteMode.Suggest;
                };
                search.TextChanged += (s, e) => Filter();
                Filter();
                save.Click += (s, e) => Guard(this, () =>
                {
                    table.EndEdit();
                    var names = new HashSet<string>(app.categories);
                    names.UnionWith(draft.Values);
                    app.Commit(draft, names);
                    Close();
                });
                more.Click += (s, e) =>
                {
                    table.EndEdit();
                    using (var editor = new ScenarioEditor(app, draft, messages))
                        if (editor.ShowDialog(this) == DialogResult.OK)
                            Close();
                };
            }

            void Filter()
            {
                table.EndEdit();
                table.Rows.Clear();
                string query = search.Text.Trim();
                foreach (var name in messages.Where(n => n.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                    table.Rows.Add(name, draft.ContainsKey(name) ? draft[name] : "");
            }
        }
    }
}
