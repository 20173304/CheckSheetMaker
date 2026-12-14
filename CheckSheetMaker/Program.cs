using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CheckSheetMaker
{
    class Program : Form
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new Program());
        }

        readonly CheckedListBox exclusions = new CheckedListBox { Dock=DockStyle.Fill, CheckOnClick=true, HorizontalScrollbar=true };
        readonly DataGridView grid = new DataGridView {
            Dock=DockStyle.Fill, ReadOnly=true, AllowUserToAddRows=false, RowHeadersVisible=false,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect, MultiSelect=false, VirtualMode=true,
            BackgroundColor=Color.White, BorderStyle=BorderStyle.None, EnableHeadersVisualStyles=false
        };
        readonly TextBox detail = new TextBox { Dock=DockStyle.Fill, Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Both, WordWrap=false, BackColor=Color.White };
        readonly Label stats = new Label { Dock=DockStyle.Top, Height=40, TextAlign=ContentAlignment.MiddleLeft, Text="LOG 파일 한 개를 열거나 이 창에 끌어다 놓으세요." };
        readonly Button save = ActionButton("엑셀 저장",Color.Teal);
        Log log = new Log();
        List<Entry> shown = new List<Entry>();
        string source;

        static Button ActionButton(string text,Color color)
        {
            var b = new Button { Text=text, Width=140, Height=38, FlatStyle=FlatStyle.Flat, BackColor=color, ForeColor=Color.White };
            b.FlatAppearance.BorderSize=0;
            return b;
        }

        Program()
        {
            Text="CheckSheet Maker   |   TC ↔ MES";
            Font=new Font("맑은 고딕",10);
            ClientSize=new Size(1130,720);
            MinimumSize=new Size(860,540);
            StartPosition=FormStartPosition.CenterScreen;
            Padding=new Padding(16);
            BackColor=Color.FromArgb(241,245,249);
            var navy=Color.FromArgb(24,52,82);
            var bar=new FlowLayoutPanel { Dock=DockStyle.Top, Height=48 };
            var open=ActionButton("LOG 열기",navy);
            save.Enabled=false;
            var edit=ActionButton("시나리오 설정",navy);
            edit.Click+=(s,e)=>EditRules();
            bar.Controls.AddRange(new Control[]{open,edit,save});
            try { if(File.Exists(RulesPath)) scenarios=ParseRules(File.ReadAllLines(RulesPath)); }
            catch(Exception ex) { MessageBox.Show(ex.Message+Environment.NewLine+RulesPath,"시나리오 불러오기 실패"); }
            var left=new Panel { Dock=DockStyle.Left, Width=255, Padding=new Padding(0,0,12,0) };
            var clear=ActionButton("제외 선택 해제",navy);
            clear.Dock=DockStyle.Bottom;
            left.Controls.Add(exclusions);
            left.Controls.Add(clear);
            left.Controls.Add(new Label { Text="제외할 메시지명 · 건수", Dock=DockStyle.Top, Height=30 });
            clear.Click+=(s,e)=>{ foreach(int i in exclusions.CheckedIndices.Cast<int>().ToArray()) exclusions.SetItemChecked(i,false); };
            exclusions.ItemCheck+=(s,e)=>ScheduleRefresh();
            var split=new SplitContainer { Orientation=Orientation.Horizontal, Dock=DockStyle.Fill, Height=600, SplitterDistance=360, SplitterWidth=9 };
            split.Panel1.Controls.Add(grid);
            split.Panel2.Controls.Add(detail);
            Controls.Add(split);
            Controls.Add(left);
            Controls.Add(stats);
            Controls.Add(bar);
            grid.ColumnHeadersDefaultCellStyle.BackColor=navy;
            grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
            grid.ColumnHeadersHeight=34;
            grid.RowTemplate.Height=28;
            foreach(var name in new[]{"seq","Time","from","to","메시지","시나리오","검증결과"})
            {
                var col=grid.Columns[grid.Columns.Add(name,name)];
                col.SortMode=DataGridViewColumnSortMode.NotSortable;
                col.Width=name=="Time" ? 210 : name=="검증결과" ? 95 : 62;
                if(name=="메시지" || name=="시나리오")
                {
                    col.MinimumWidth=135;
                    col.AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
                }
            }
            grid.CellValueNeeded+=(s,e)=>{
                if(e.RowIndex>=shown.Count) return;
                var r=shown[e.RowIndex];
                e.Value=new object[]{e.RowIndex+1,r.Time,r.From,r.To,r.Name,r.Scenario,r.Status}[e.ColumnIndex];
            };
            grid.CellFormatting+=(s,e)=>{
                if(e.ColumnIndex==6 && Equals(e.Value,"FAIL"))
                {
                    e.CellStyle.BackColor=e.CellStyle.SelectionBackColor=Color.Red;
                    e.CellStyle.ForeColor=Color.White;
                }
            };
            grid.SelectionChanged+=(s,e)=>{
                int i=grid.CurrentCell==null ? -1 : grid.CurrentCell.RowIndex;
                detail.Text=i>=0 && i<shown.Count ? shown[i].Raw.Replace("\n","\r\n") : "";
            };
            open.Click+=async (s,e)=>{
                using(var d=new OpenFileDialog { Filter="LOG 로그|*.log" })
                    if(d.ShowDialog(this)==DialogResult.OK) await Analyze(d.FileName);
            };
            AllowDrop=true;
            DragEnter+=(s,e)=>{
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null && files.Length==1 && files[0].EndsWith(".log",StringComparison.OrdinalIgnoreCase)) e.Effect=DragDropEffects.Copy;
            };
            DragDrop+=async (s,e)=>await Analyze(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);
            save.Click+=async (s,e)=>{
                using(var d=new SaveFileDialog { Filter="Excel|*.xlsx",FileName=Path.GetFileNameWithoutExtension(source)+"_CheckSheet.xlsx" })
                {
                    if(d.ShowDialog(this)!=DialogResult.OK) return;
                    if(!d.FileName.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase)) { MessageBox.Show("xlsx 확장자를 사용하세요."); return; }
                    Enabled=false;
                    try {
                        var rows=shown;
                        await Task.Run(()=>Excel.Save(d.FileName,rows));
                        MessageBox.Show(rows.Count+"건 저장 완료\n"+d.FileName);
                    }
                    catch(Exception ex) { MessageBox.Show(ex.Message,"저장 실패"); }
                    finally { Enabled=true; }
                }
            };
        }

        static readonly string RulesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CheckSheetMaker", "scenarios.txt");
        Dictionary<string,string> scenarios = new Dictionary<string,string>();

        public static Dictionary<string,string> ParseRules(string[] lines)
        {
            var result = new Dictionary<string,string>();
            for(int i=0; i<lines.Length; i++)
            {
                string line = lines[i].Trim();
                if(line.Length==0) continue;
                int split = line.IndexOf('=');
                if(split<=0) throw new FormatException((i+1)+"행을 메시지명 = 시나리오 형식으로 입력하세요.");
                string name = line.Substring(0,split).Trim();
                string value = line.Substring(split+1).Trim();
                if(value.Length==0) continue;
                if(value.Length>32767) throw new FormatException((i+1)+"행의 시나리오가 Excel 셀 한도를 초과합니다.");
                System.Xml.XmlConvert.VerifyXmlChars(value);
                if(result.ContainsKey(name)) throw new FormatException((i+1)+"행에 메시지명이 중복됩니다. "+name);
                result.Add(name,value);
            }
            return result;
        }

        void ApplyRules()
        {
            foreach(var row in log.Rows)
            {
                string category;
                row.Scenario=scenarios.TryGetValue(row.Name,out category) ? category : "";
            }
            grid.Invalidate();
        }

        void EditRules()
        {
            using(var dialog=new Form { Text="시나리오 설정", Font=Font, StartPosition=FormStartPosition.CenterParent,
                ClientSize=new Size(650,480), MinimumSize=new Size(500,350), Padding=new Padding(14) })
            {
                var input=new TextBox { Dock=DockStyle.Fill, Multiline=true, WordWrap=false, ScrollBars=ScrollBars.Both, MaxLength=0 };
                input.Lines=log.Rows.Select(r=>r.Name).Where(n=>n.Length>0).Union(scenarios.Keys)
                    .Select(n=>n+" = "+(scenarios.ContainsKey(n) ? scenarios[n] : "")).ToArray();
                input.Select(0,0);
                var hint=new Label { Dock=DockStyle.Top, Height=78,
                    Text="한 줄에 하나씩 입력하세요. 예) LotStartRequest = LOT 시작\r\n메시지명은 대소문자를 구분합니다. 값을 지우면 분류가 해제됩니다.\r\n현재 로그와 이전에 저장한 분류를 함께 표시합니다." };
                var apply=ActionButton("저장 및 적용",Color.Teal);
                var cancel=ActionButton("취소",Color.SlateGray);
                cancel.DialogResult=DialogResult.Cancel;
                dialog.CancelButton=cancel;
                var buttons=new FlowLayoutPanel { Dock=DockStyle.Bottom, Height=48, FlowDirection=FlowDirection.RightToLeft };
                buttons.Controls.AddRange(new Control[]{apply,cancel});
                dialog.Controls.Add(input);
                dialog.Controls.Add(hint);
                dialog.Controls.Add(buttons);
                apply.Click+=(s,e)=>{
                    try
                    {
                        var rules=ParseRules(input.Lines);
                        Directory.CreateDirectory(Path.GetDirectoryName(RulesPath));
                        string temp=RulesPath+"."+Guid.NewGuid()+".tmp";
                        try
                        {
                            File.WriteAllLines(temp,rules.Select(k=>k.Key+" = "+k.Value),System.Text.Encoding.UTF8);
                            if(File.Exists(RulesPath)) File.Replace(temp,RulesPath,null);
                            else File.Move(temp,RulesPath);
                        }
                        finally { if(File.Exists(temp)) File.Delete(temp); }
                        scenarios=rules;
                        ApplyRules();
                        dialog.Close();
                    }
                    catch(Exception ex) { MessageBox.Show(dialog,ex.Message,"시나리오 저장 실패"); }
                };
                dialog.ShowDialog(this);
            }
        }

        bool scheduled;
        void ScheduleRefresh()
        {
            if(scheduled) return;
            scheduled=true;
            BeginInvoke(new Action(()=>{ scheduled=false; UpdateRows(); }));
        }

        async Task Analyze(string path)
        {
            Enabled=false;
            stats.Text="로그 분석 중…";
            try
            {
                var previous=new HashSet<string>(exclusions.CheckedItems.Cast<Group>().Select(g=>g.Name));
                log=await Task.Run(()=>Log.Read(path));
                source=path;
                ApplyRules();
                exclusions.Items.Clear();
                foreach(var g in log.Rows.GroupBy(r=>r.Name).OrderBy(g=>g.Key))
                    exclusions.Items.Add(new Group { Name=g.Key, Count=g.Count() },previous.Contains(g.Key));
                UpdateRows();
                if(log.Errors.Count>0) MessageBox.Show("XML 잘림 또는 형식 오류로 제외된 헤더 줄 번호 (최대 20개)\n"+string.Join(", ",log.Errors.Take(20)));
                else if(log.Rows.Count==0) MessageBox.Show("메시지를 찾지 못했습니다. 시간 형식과 송수신 헤더를 확인하세요.");
            }
            catch(Exception ex) { UpdateRows(); MessageBox.Show(ex.Message,"분석 실패"); }
            finally { Enabled=true; }
        }

        class Group
        {
            public string Name;
            public int Count;
            public override string ToString() { return (Name=="" ? "(이름 없음)" : Name)+"  ·  "+Count; }
        }

        void UpdateRows()
        {
            var skip=new HashSet<string>(exclusions.CheckedItems.Cast<Group>().Select(g=>g.Name));
            grid.RowCount=0;
            shown=log.Rows.Where(r=>!skip.Contains(r.Name)).ToList();
            grid.RowCount=shown.Count;
            save.Enabled=shown.Count>0;
            stats.Text=string.Format("저장 {0}건    제외 {1}건    FAIL {2}건    XML 오류 {3}건     |     {4}",shown.Count,log.Rows.Count-shown.Count,shown.Count(r=>r.Status=="FAIL"),log.Errors.Count,Path.GetFileName(source));
        }
    }
}
