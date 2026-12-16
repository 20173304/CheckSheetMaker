using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    partial class MainForm
    {
        static readonly string RulesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CheckSheetMaker", "scenarios.txt");
        Dictionary<string, string> scenarios = new Dictionary<string, string>();

        void ApplyRules()
        {
            foreach (var row in log.Rows)
            {
                string category;
                row.Scenario = scenarios.TryGetValue(row.Name, out category) ? category : "";
            }
            grid.Invalidate();
        }

        HashSet<string> categories = new HashSet<string>();

        // 메시지명 = 시나리오 형식. 메시지명이 비면 아직 배정되지 않은 시나리오다.
        static Dictionary<string, string> ReadSettings(string file, HashSet<string> names)
        {
            var rules = new Dictionary<string, string>();
            var categoriesInFile = new HashSet<string>();
            int number = 0;
            foreach (var line in File.ReadLines(file))
            {
                number++;
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("<ItemRule ", StringComparison.Ordinal))
                    continue;
                int split = line.IndexOf('=');
                if (split < 0)
                    throw new FormatException(number + "행을 메시지명 = 시나리오 형식으로 입력하세요.");
                string key = line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();
                if (value.Length == 0)
                    continue;
                if (value.Length > Excel.MaxCellLength)
                    throw new FormatException(number + "행의 시나리오가 Excel 셀 한도를 초과합니다.");
                System.Xml.XmlConvert.VerifyXmlChars(value);
                categoriesInFile.Add(value);
                if (key.Length == 0)
                    continue;
                if (rules.ContainsKey(key))
                    throw new FormatException(number + "행에 메시지명이 중복됩니다. " + key);
                rules.Add(key, value);
            }
            names.UnionWith(categoriesInFile);
            return rules;
        }

        static void WriteSettings(string file, Dictionary<string, string> rules, HashSet<string> names)
        {
            foreach (var key in rules.Keys)
                if (key.IndexOfAny(new[] { '=', '\r', '\n' }) >= 0)
                    throw new FormatException("저장할 수 없는 메시지명입니다. " + key);
            foreach (var name in names.Union(rules.Values))
            {
                if (name.Length > Excel.MaxCellLength)
                    throw new FormatException("시나리오 이름이 너무 깁니다.");
                System.Xml.XmlConvert.VerifyXmlChars(name);
            }
            var lines = names.Except(rules.Values).OrderBy(n => n).Select(n => "= " + n)
                .Concat(rules.OrderBy(r => r.Key).Select(r => r.Key + " = " + r.Value));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            // 이전 버전의 조합 설정은 적용하지 않고 로컬 설정 파일에만 보존한다.
            if (file == RulesPath && File.Exists(file))
                lines = lines.Concat(File.ReadLines(file).Where(line => line.StartsWith("<ItemRule ", StringComparison.Ordinal)).ToArray());
            FileWriter.Save(file, temp => File.WriteAllLines(temp, lines, System.Text.Encoding.UTF8));
        }

        void Commit(Dictionary<string, string> rules, HashSet<string> names)
        {
            WriteSettings(RulesPath, rules, names);
            scenarios = rules;
            categories = names;
            ApplyRules();
        }

        static string AskName(Form owner, string current)
        {
            using (var box = new Form
            {
                Text = current == null ? "새 시나리오" : "시나리오 이름 변경",
                Font = owner.Font,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ClientSize = new Size(390, 118),
                Padding = new Padding(16)
            })
            {
                Theme.StyleWindow(box);
                var input = new TextBox { Text = current ?? "", Dock = DockStyle.Top, BackColor = Theme.Surface, ForeColor = Theme.Ink };
                var ok = ActionButton("확인", Theme.Accent);
                ok.Dock = DockStyle.Bottom;
                ok.DialogResult = DialogResult.OK;
                ok.Enabled = input.Text.Trim().Length > 0;
                input.TextChanged += (s, e) => ok.Enabled = input.Text.Trim().Length > 0;
                box.Controls.AddRange(new Control[] { input, ok });
                box.AcceptButton = ok;
                box.Shown += (s, e) => { input.Focus(); input.SelectAll(); };
                box.KeyPreview = true;
                box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) box.Close(); };
                return box.ShowDialog(owner) == DialogResult.OK ? input.Text.Trim() : null;
            }
        }

        static void Guard(Form owner, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) { MessageBox.Show(owner, ex.Message, "작업 실패"); }
        }

        static ToolStripMenuItem MenuAction(ToolStripItemCollection items, string label, Action action)
        {
            var item = new ToolStripMenuItem(label.Replace("&", "&&")) { BackColor = Theme.Surface, ForeColor = Theme.Ink };
            item.Click += (s, e) => action();
            items.Add(item);
            return item;
        }

        async Task EditRulesAsync(string peer, string[] paths)
        {
            if (paths.Length == 0)
            {
                MessageBox.Show(this, "분류할 로그 파일을 먼저 체크해 주세요.");
                return;
            }
            string[] messages;
            Enabled = false;
            UseWaitCursor = true;
            try
            {
                bool reuse = MatchesAnalysis(peer, paths);
                messages = await Task.Run(() =>
                    (reuse ? log.Rows : paths.SelectMany(path => Log.Read(path, peer).Rows))
                    .Select(r => r.Name).Where(n => n.Length > 0).Distinct().OrderBy(n => n).ToArray());
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "메시지 목록 읽기 실패"); return; }
            finally { Enabled = true; UseWaitCursor = false; }
            using (var editor = new QuickEditor(this, messages))
                editor.ShowDialog(this);
        }

        void LoadScenarioSettings()
        {
            try
            {
                if (File.Exists(RulesPath))
                    scenarios = ReadSettings(RulesPath, categories);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message + Environment.NewLine + RulesPath, "시나리오 불러오기 실패"); }
        }
    }
}
