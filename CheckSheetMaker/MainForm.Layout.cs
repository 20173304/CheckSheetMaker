using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    partial class MainForm
    {
        readonly CheckedListBox exclusions = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, HorizontalScrollbar = true };
        Control resultsView;
        readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            VirtualMode = true,
            BackgroundColor = Theme.Surface,
            BorderStyle = BorderStyle.None,
            EnableHeadersVisualStyles = false
        };
        readonly TextBox detail = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, BackColor = Theme.Surface };
        readonly Label stats = new Label { Dock = DockStyle.Top, Height = 40, TextAlign = ContentAlignment.MiddleLeft, Text = "폴더를 선택해 주세요." };
        readonly Button save = ActionButton("엑셀 저장", Theme.Accent);
        readonly Panel workspace = new Panel { Dock = DockStyle.Fill, Visible = false };
        readonly SplitContainer sidebar = new SplitContainer
        {
            Dock = DockStyle.Left,
            Orientation = Orientation.Horizontal,
            Height = 600,
            Width = 300,
            SplitterDistance = 332,
            SplitterWidth = 10,
            Panel1MinSize = 240,
            Panel2MinSize = 124
        };
        readonly SplitContainer split = new SplitContainer
        {
            Orientation = Orientation.Horizontal,
            Dock = DockStyle.Fill,
            Height = 600,
            SplitterDistance = 360,
            SplitterWidth = 10,
            Panel1MinSize = 144,
            Panel2MinSize = 105
        };

        readonly ComboBox target = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 108, Margin = new Padding(6, 6, 0, 0) };
        readonly LogPicker picker = new LogPicker { Dock = DockStyle.Fill };
        readonly Button edit = ActionButton("시나리오 컬럼명 설정", Theme.Raised);
        readonly Button analyze = ActionButton("선택 파일 분석", Theme.Accent);
        readonly Label location = new Label { Dock = DockStyle.Fill, Padding = new Padding(12, 0, 12, 0), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false };

        Control welcome;

        static Button ActionButton(string text, Color color)
        {
            var b = new Button { Text = text, Width = 140, Height = 38, FlatStyle = FlatStyle.Flat, BackColor = color, ForeColor = Color.White };
            b.FlatAppearance.BorderSize = 0;
            b.UseVisualStyleBackColor = false;
            b.EnabledChanged += (sender, args) => b.BackColor = b.Enabled ? color : Theme.Raised;
            return b;
        }

        Control Welcome(Button start)
        {
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1 };
            var card = new Panel { Width = 520, Height = 166, Anchor = AnchorStyles.None, BackColor = Theme.Surface, Padding = new Padding(30) };
            var help = new Label
            {
                Text = "체크 시트에 정리할 Log 파일이나 폴더를 선택하세요.",
                Dock = DockStyle.Top,
                Height = 42,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.Muted
            };
            start.SetBounds(166, 88, 188, 46);
            card.Controls.AddRange(new Control[] { start, help });
            page.Controls.Add(card, 0, 0);
            return page;
        }

        void ShowResults(bool ready)
        {
            bool expanding = ready && sidebar.Panel2Collapsed;
            sidebar.Panel2Collapsed = !ready;
            split.Panel2Collapsed = !ready;
            if (expanding)
            {
                sidebar.SplitterDistance = Math.Max(sidebar.Panel1MinSize, sidebar.Height * 56 / 100);
                split.SplitterDistance = split.Height * 60 / 100;
            }
            resultsView.Visible = ready;
            save.Visible = ready;
            if (!ready)
            {
                detail.Clear();
                stats.TextAlign = ContentAlignment.MiddleCenter;
                stats.Dock = DockStyle.Fill;
            }
            else
            {
                stats.Dock = DockStyle.Top;
                stats.Height = 42;
                stats.TextAlign = ContentAlignment.MiddleLeft;
            }
        }

        void InitializeWindow()
        {
            Text = "로그 폴더 선택";
            Font = new Font("맑은 고딕", 10);
            ClientSize = new Size(1280, 760);
            MinimumSize = new Size(860, 540);
            StartPosition = FormStartPosition.CenterScreen;
            Padding = new Padding(16);
            Theme.StyleWindow(this);

            exclusions.BackColor = detail.BackColor = Theme.Surface;
            exclusions.ForeColor = detail.ForeColor = Theme.Ink;
            var start = ActionButton("폴더 선택", Theme.Accent);
            welcome = Welcome(start);
            Controls.Add(workspace);
            Controls.Add(welcome);
            AcceptButton = start;

            start.Click += (s, e) => ChooseFolder();
            save.Enabled = false;
            analyze.Enabled = false;
        }

        Panel BuildToolbar()
        {
            var bar = new Panel { Dock = DockStyle.Top, Height = 56, Padding = new Padding(0, 2, 0, 14) };
            edit.Width = 190;
            var folder = ActionButton("폴더 변경", Theme.Raised);
            folder.Click += (s, e) => ChooseFolder();
            folder.Dock = DockStyle.Left;
            folder.Width = 116;
            edit.Dock = DockStyle.Right;
            edit.BackColor = Theme.Surface;
            edit.ForeColor = Theme.Ink;
            save.Dock = DockStyle.Right;
            save.Width = 118;
            bar.Controls.AddRange(new Control[] { location, folder, edit, save });

            return bar;
        }

        void BuildSidebar()
        {
            Theme.StyleChoice(target, center: true);
            target.Items.AddRange(new object[] { Log.Equipment, "EES", "MES", Log.AllPeers });
            target.SelectedItem = "MES";
            var targetLabel = new Label { Text = "분석 대상   TC ↔", Width = 120, Height = 38, TextAlign = ContentAlignment.MiddleRight };
            var options = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, WrapContents = false };
            options.Controls.AddRange(new Control[] { targetLabel, target });
            sidebar.Panel1.Controls.Add(picker);
            sidebar.Panel1.Controls.Add(options);
            analyze.Dock = DockStyle.Bottom;
            sidebar.Panel1.Controls.Add(analyze);

            var left = sidebar.Panel2;
            var clear = ActionButton("제외 선택 해제", Theme.Raised);
            clear.ForeColor = Theme.Ink;
            clear.Dock = DockStyle.Bottom;
            clear.Height = 32;
            exclusions.BorderStyle = BorderStyle.None;
            exclusions.IntegralHeight = false;
            left.Controls.Add(ScrollSurface.Wrap(exclusions));
            left.Controls.Add(clear);
            left.Controls.Add(new Label { Text = "제외할 메시지명 · 건수", Font = new Font(Font, FontStyle.Bold), Dock = DockStyle.Top, Height = 30 });
            clear.Click += (s, e) => { foreach (int i in exclusions.CheckedIndices.Cast<int>().ToArray()) exclusions.SetItemChecked(i, false); };

        }

        void BuildWorkspace()
        {
            foreach (var panel in new[] { sidebar.Panel1, sidebar.Panel2, split.Panel1, split.Panel2 })
            {
                panel.BackColor = Theme.Surface;
                panel.Padding = new Padding(12);
            }
            BuildSidebar();
            resultsView = ScrollSurface.Wrap(grid);
            split.Panel1.Controls.Add(resultsView);
            stats.AutoEllipsis = true;
            stats.UseMnemonic = false;
            stats.ForeColor = Theme.Muted;
            split.Panel1.Controls.Add(stats);
            var origin = new Label { Dock = DockStyle.Top, Height = 30, AutoEllipsis = true, UseMnemonic = false };
            detail.BorderStyle = BorderStyle.None;
            detail.Font = new Font("Consolas", 10);
            split.Panel2.Controls.Add(ScrollSurface.Wrap(detail));
            split.Panel2.Controls.Add(origin);
            workspace.Controls.Add(split);
            workspace.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 12 });
            workspace.Controls.Add(sidebar);
            workspace.Controls.Add(BuildToolbar());
            ShowResults(false);
            ConfigureResults(origin);
        }
    }
}
