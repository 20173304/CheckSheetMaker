using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    internal sealed class LogPicker : Panel
    {
        readonly CheckedListBox files = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            HorizontalScrollbar = true,
            IntegralHeight = false
        };
        readonly Label countLabel = new Label { Dock = DockStyle.Top, Height = 28 };
        public bool MultipleFolders
        {
            get; private set;
        }
        public string Folder
        {
            get; private set;
        }
        public event EventHandler SelectionChanged;
        public int FileCount
        {
            get
            {
                return files.Items.Count;
            }
        }
        public int SelectedCount
        {
            get; private set;
        }
        public string[] SelectedPaths
        {
            get
            {
                return files.CheckedItems.Cast<string>().Select(name => MultipleFolders ? name : Path.Combine(Folder, name)).ToArray();
            }
        }

        public LogPicker()
        {
            files.BorderStyle = BorderStyle.None;
            files.BackColor = Theme.Surface;
            files.ForeColor = Theme.Ink;
            countLabel.Font = new Font("맑은 고딕", 10, FontStyle.Bold);
            var bar = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 43, ColumnCount = 2, RowCount = 1 };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var all = new Button { Text = "전체 선택", Width = 108, Height = 34 };
            var none = new Button { Text = "전체 해제", Width = 108, Height = 34 };
            foreach (var button in new[] { all, none })
            {
                button.Dock = DockStyle.Fill;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.BackColor = Theme.Raised;
                button.ForeColor = Theme.Ink;
                button.Margin = new Padding(1, 3, 1, 6);
            }
            bar.Controls.AddRange(new Control[] { all, none });
            Controls.Add(ScrollSurface.Wrap(files));
            Controls.Add(countLabel);
            Controls.Add(bar);
            all.Click += (s, e) => CheckAll(true);
            none.Click += (s, e) => CheckAll(false);
            files.ItemCheck += OnCheck;
            UpdateCount(0);
        }

        internal static bool IsLogPath(string path)
        {
            return string.Equals(Path.GetExtension(path), ".log", StringComparison.OrdinalIgnoreCase);
        }

        public void LoadSelection(string path)
        {
            if (File.Exists(path))
            {
                LoadDropped(new[] { path });
                return;
            }
            var logs = Directory.EnumerateFiles(path)
                .Where(IsLogPath);
            Populate(path, logs, false);
        }

        public void LoadDropped(string[] paths)
        {
            string directory = Path.GetDirectoryName(paths[0]);
            bool multiple = paths.Any(p => !string.Equals(Path.GetDirectoryName(p), directory, StringComparison.OrdinalIgnoreCase));
            Populate(directory, paths.Distinct(StringComparer.OrdinalIgnoreCase), multiple);
        }

        void Populate(string directory, System.Collections.Generic.IEnumerable<string> paths, bool multiple)
        {
            var names = paths.Select(path => multiple ? path : Path.GetFileName(path))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
            files.BeginUpdate();
            files.ItemCheck -= OnCheck;
            try
            {
                Folder = directory;
                MultipleFolders = multiple;
                files.Items.Clear();
                foreach (var name in names)
                    files.Items.Add(name, true);
            }
            finally { files.ItemCheck += OnCheck; files.EndUpdate(); }
            UpdateCount(files.CheckedItems.Count);
        }

        void OnCheck(object sender, ItemCheckEventArgs e)
        {
            UpdateCount(files.CheckedItems.Count + (e.NewValue == CheckState.Checked ? 1 : -1));
        }

        void UpdateCount(int count)
        {
            SelectedCount = count;
            countLabel.Text = string.Format("로그 파일   {0} / {1} 선택", count, FileCount);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        void CheckAll(bool value)
        {
            if (SelectedCount == (value ? FileCount : 0))
                return;
            files.BeginUpdate();
            files.ItemCheck -= OnCheck;
            try
            {
                for (int i = 0; i < files.Items.Count; i++)
                    files.SetItemChecked(i, value);
            }
            finally { files.ItemCheck += OnCheck; files.EndUpdate(); }
            UpdateCount(files.CheckedItems.Count);
        }
    }
}
