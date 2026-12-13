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
        readonly Label stats = new Label { Dock=DockStyle.Top, Height=40, TextAlign=ContentAlignment.MiddleLeft, Text="TXT 파일 한 개를 열거나 이 창에 끌어다 놓으세요." };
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
            var open=ActionButton("TXT 열기",navy);
            save.Enabled=false;
            bar.Controls.AddRange(new Control[]{open,save});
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
            foreach(var name in new[]{"seq","Time","from","to","메시지","검증결과"})
            {
                var col=grid.Columns[grid.Columns.Add(name,name)];
                col.SortMode=DataGridViewColumnSortMode.NotSortable;
                col.Width=name=="Time" ? 210 : name=="검증결과" ? 95 : 62;
                if(name=="메시지") col.AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
            }
            grid.CellValueNeeded+=(s,e)=>{
                if(e.RowIndex>=shown.Count) return;
                var r=shown[e.RowIndex];
                e.Value=new object[]{e.RowIndex+1,r.Time,r.From,r.To,r.Name,r.Status}[e.ColumnIndex];
            };
            grid.CellFormatting+=(s,e)=>{
                if(e.ColumnIndex==5 && Equals(e.Value,"FAIL"))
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
                using(var d=new OpenFileDialog { Filter="TXT 로그|*.txt" })
                    if(d.ShowDialog(this)==DialogResult.OK) await Analyze(d.FileName);
            };
            AllowDrop=true;
            DragEnter+=(s,e)=>{
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null && files.Length==1 && files[0].EndsWith(".txt",StringComparison.OrdinalIgnoreCase)) e.Effect=DragDropEffects.Copy;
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
                exclusions.Items.Clear();
                foreach(var g in log.Rows.GroupBy(r=>r.Name).OrderBy(g=>g.Key))
                    exclusions.Items.Add(new Group { Name=g.Key, Count=g.Count() },previous.Contains(g.Key));
                UpdateRows();
                if(log.Errors.Count>0) MessageBox.Show("XML 누락 또는 형식 오류로 제외된 헤더 줄 번호 (최대 20개)\n"+string.Join(", ",log.Errors.Take(20)));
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
