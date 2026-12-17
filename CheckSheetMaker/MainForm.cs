using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    partial class MainForm : Form
    {
        // 마지막 분석 원본과 실제 저장 대상은 분리한다. 체크 변경만으로 원본을 덮어쓰지 않는다.
        Log log = new Log();
        List<Entry> visibleRows = new List<Entry>();
        string[] analyzedPaths = Array.Empty<string>();

        bool refreshPending;
        bool isFirstSelection = true;
        bool loadingFromDialog;
        string analyzedPeer;
        bool selectionChangedSinceAnalysis;

        public MainForm()
        {
            InitializeWindow();
            BuildWorkspace();
            ConnectEvents();
            LoadScenarioSettings();
        }

        // 폴더 변경과 최초 선택만 자동 분석한다. 체크 변경은 결과를 유지한다.
        void ConnectEvents()
        {
            picker.SelectionChanged += SelectionChanged;
            target.SelectedIndexChanged += SelectionChanged;
            analyze.Click += async (s, e) => await AnalyzeAsync(target.Text, picker.SelectedPaths);
            edit.Click += async (s, e) => await EditRulesAsync(target.Text, picker.SelectedPaths);
            save.Click += async (s, e) => await SaveWorkbookAsync();
            exclusions.ItemCheck += (s, e) => ScheduleRefresh();
            AllowDrop = true;
            DragEnter += CheckDrop;
            DragDrop += LoadDroppedFiles;
        }

        async void SelectionChanged(object sender, EventArgs args)
        {
            if (!workspace.Visible && picker.Folder != null)
            {
                Text = "CheckSheet Maker";
                welcome.Visible = false;
                workspace.Visible = true;
                AcceptButton = null;
            }
            location.Text = picker.MultipleFolders ? "여러 폴더의 로그 파일" : picker.Folder;
            analyze.Enabled = edit.Enabled = picker.SelectedCount > 0;
            save.Enabled = false;
            selectionChangedSinceAnalysis = true;
            if (picker.SelectedCount == 0)
            {
                stats.Text = picker.FileCount == 0 ? "이 폴더에 .log 파일이 없습니다." :
                    "분석할 파일을 선택하세요.";
                if (visibleRows.Count > 0)
                    stats.Text += "  ·  이전 결과 표시 중";
                return;
            }
            if (isFirstSelection || loadingFromDialog)
            {
                isFirstSelection = false;
                await AnalyzeAsync(target.Text, picker.SelectedPaths);
                return;
            }
            // 체크 상태는 ItemCheck 이벤트가 끝난 뒤에 반영된다.
            BeginInvoke(new Action(() =>
            {
                if (picker.SelectedCount == 0 || !Enabled)
                    return;
                selectionChangedSinceAnalysis = !MatchesAnalysis(target.Text, picker.SelectedPaths);
                UpdateStatus();
            }));
        }

        bool MatchesAnalysis(string peer, string[] paths)
        {
            return peer == analyzedPeer && analyzedPaths.SequenceEqual(paths, StringComparer.OrdinalIgnoreCase);
        }

        void CheckDrop(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            e.Effect = Enabled && paths != null && paths.Any(LogPicker.IsLogPath) &&
                (e.AllowedEffect & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None;
        }

        void LoadDroppedFiles(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (!Enabled || paths == null)
                return;
            try
            {
                var logs = paths.Where(LogPicker.IsLogPath).Where(File.Exists).ToArray();
                if (logs.Length == 0)
                    return;
                if (isFirstSelection)
                    target.SelectedItem = Log.AllPeers;
                picker.LoadDropped(logs);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "로그 파일 열기 실패"); }
        }

        void ChooseFolder()
        {
            try
            {
                var path = ExplorerFolderDialog.Choose(Handle, picker.Folder);
                if (path != null)
                    LoadFromDialog(path);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "폴더 선택 실패"); }
        }

        void LoadFromDialog(string path)
        {
            loadingFromDialog = true;
            try
            {
                picker.LoadSelection(path);
            }
            finally { loadingFromDialog = false; }
        }

        void ScheduleRefresh()
        {
            if (refreshPending)
                return;
            refreshPending = true;
            BeginInvoke(new Action(() =>
            {
                refreshPending = false;
                if (analyzedPaths.Length > 0)
                    UpdateRows();
            }));
        }

        async Task AnalyzeAsync(string peer, string[] paths)
        {
            Enabled = false;
            stats.Text = "로그 분석 중…";
            try
            {
                var previous = peer == analyzedPeer ? ExcludedNames() : new HashSet<string>();
                var progress = new Progress<string>(text => stats.Text = text);
                log = await Task.Run(() => Log.ReadMany(paths, progress, peer));
                analyzedPaths = paths;
                analyzedPeer = peer;
                selectionChangedSinceAnalysis = false;
                ShowResults(log.Rows.Count > 0 || !split.Panel2Collapsed);
                ApplyRules();
                exclusions.Items.Clear();
                foreach (var g in log.Rows.GroupBy(r => r.Name).OrderBy(g => g.Key))
                    exclusions.Items.Add(new MessageGroup { Name = g.Key, Count = g.Count() }, previous.Contains(g.Key));
                UpdateRows();
                if (log.Errors.Count > 0)
                    MessageBox.Show(this, $"메시지 {log.Errors.Count}건 제외 (헤더 기준, 처음 {log.ErrorDetails.Count}건 표시)\n\n" +
                        string.Join(Environment.NewLine, log.ErrorDetails), "로그 분석 결과", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else if (log.Rows.Count == 0)
                    stats.Text = "TC ↔ " + peer + " 메시지가 없습니다. 분석 대상과 로그 형식을 확인하세요.";
            }
            catch (Exception ex)
            {
                UpdateStatus();
                MessageBox.Show(ex.Message, "분석 실패");
            }
            finally { Enabled = true; }
        }

        class MessageGroup
        {
            public string Name;
            public int Count;
            public override string ToString()
            {
                return (Name == "" ? "(이름 없음)" : Name) + "  ·  " + Count;
            }
        }

        HashSet<string> ExcludedNames()
        {
            return new HashSet<string>(exclusions.CheckedItems.Cast<MessageGroup>().Select(g => g.Name));
        }

        void UpdateRows()
        {
            var skip = ExcludedNames();
            grid.RowCount = 0;
            visibleRows = log.Rows.Where(r => !skip.Contains(r.Name)).ToList();
            grid.RowCount = visibleRows.Count;
            UpdateStatus();
        }

        void UpdateStatus()
        {
            save.Enabled = visibleRows.Count > 0 && !selectionChangedSinceAnalysis;
            if (selectionChangedSinceAnalysis)
            {
                stats.Text = "선택이 변경되었습니다. 새 결과를 보려면 선택 파일 분석을 누르세요.";
                return;
            }
            string label = analyzedPaths.Length == 1 ? Path.GetFileName(analyzedPaths[0]) : analyzedPaths.Length + "개 파일";
            int excluded = log.Rows.Count - visibleRows.Count;
            int failed = visibleRows.Count(row => row.Status == Log.Failure);
            stats.Text = $"저장 대상 {visibleRows.Count}건    제외 {excluded}건    FAIL {failed}건    로그 오류 {log.Errors.Count}건     |     {label}";
        }

        async Task SaveWorkbookAsync()
        {
            string prefix = analyzedPaths.Length == 1
            ? Path.GetFileNameWithoutExtension(analyzedPaths[0])
            : "Merged_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            using (var d = new SaveFileDialog { Filter = "Excel|*.xlsx", FileName = prefix + "_CheckSheet.xlsx" })
            {
                if (d.ShowDialog(this) != DialogResult.OK)
                    return;
                if (!d.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("xlsx 확장자를 사용하세요.");
                    return;
                }
                Enabled = false;
                try
                {
                    var rows = visibleRows;
                    await Task.Run(() => Excel.Save(d.FileName, rows));
                    MessageBox.Show(rows.Count + "건 저장 완료\n" + d.FileName);
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "저장 실패"); }
                finally { Enabled = true; }
            }
        }
    }
}
