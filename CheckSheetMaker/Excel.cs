using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Security;
using System.Text.RegularExpressions;

namespace CheckSheetMaker
{
    public static class Excel
    {
        const string Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string Relations = "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>";
        const string Mime = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        static void Part(ZipArchive zip,string name,string content)
        {
            using (var w = new StreamWriter(zip.CreateEntry(name).Open())) w.Write(content);
        }
        public static void Save(string path,List<Entry> rows)
        {
            if (rows.Count > 1048575) throw new InvalidDataException("Excel 행 제한을 초과했습니다.");
            string tmp = path + "." + Guid.NewGuid() + ".tmp";
            try
            {
                using (var stream = File.Create(tmp))
                using (var zip = new ZipArchive(stream,ZipArchiveMode.Create))
                {
                    Part(zip,"[Content_Types].xml",
                        "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'>" +
                        "<Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/>" +
                        "<Override PartName='/xl/workbook.xml' ContentType='"+Mime+"sheet.main+xml'/>" +
                        "<Override PartName='/xl/styles.xml' ContentType='"+Mime+"styles+xml'/>" +
                        "<Override PartName='/xl/worksheets/sheet1.xml' ContentType='"+Mime+"worksheet+xml'/></Types>");
                    Part(zip,"_rels/.rels",Relations+"<Relationship Id='rId1' Type='"+Rel+"/officeDocument' Target='xl/workbook.xml'/></Relationships>");
                    Part(zip,"xl/_rels/workbook.xml.rels",Relations+
                        "<Relationship Id='rId1' Type='"+Rel+"/worksheet' Target='worksheets/sheet1.xml'/>"+
                        "<Relationship Id='rId2' Type='"+Rel+"/styles' Target='styles.xml'/></Relationships>");
                    Part(zip,"xl/workbook.xml","<workbook xmlns='"+Ns+"' xmlns:r='"+Rel+"'><sheets><sheet name='체크시트' sheetId='1' r:id='rId1'/></sheets></workbook>");
                    Part(zip,"xl/styles.xml","<styleSheet xmlns='"+Ns+@"'>
<fonts count='2'><font><sz val='10'/><name val='맑은 고딕'/></font><font><b/><color rgb='FFFFFFFF'/><sz val='10'/><name val='맑은 고딕'/></font></fonts>
<fills count='4'><fill><patternFill patternType='none'/></fill><fill><patternFill patternType='gray125'/></fill>
<fill><patternFill patternType='solid'><fgColor rgb='FF183452'/></patternFill></fill>
<fill><patternFill patternType='solid'><fgColor rgb='FFFF0000'/></patternFill></fill></fills>
<borders count='1'><border/></borders>
<cellStyleXfs count='1'><xf numFmtId='0' fontId='0' fillId='0' borderId='0'/></cellStyleXfs>
<cellXfs count='4'>
<xf xfId='0' applyAlignment='1'><alignment horizontal='center' vertical='center'/></xf>
<xf xfId='0' fontId='1' fillId='2' applyFont='1' applyFill='1' applyAlignment='1'><alignment horizontal='center' vertical='center'/></xf>
<xf xfId='0' fontId='1' fillId='3' applyFont='1' applyFill='1' applyAlignment='1'><alignment horizontal='center' vertical='center'/></xf>
<xf xfId='0' applyAlignment='1'><alignment vertical='top' wrapText='1'/></xf>
</cellXfs><cellStyles count='1'><cellStyle name='Normal' xfId='0' builtinId='0'/></cellStyles></styleSheet>");
                    using (var w = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml").Open()))
                    {
                        w.Write("<worksheet xmlns='"+Ns+"'><sheetViews><sheetView workbookViewId='0'><pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews><cols>");
                        int col = 0;
                        foreach (int width in new[]{32,24,9,10,10,38,84,15,25})
                            w.Write("<col min='{0}' max='{0}' width='{1}' customWidth='1'/>",++col,width);
                        w.Write("</cols><sheetData>");
                        Row(w,1,"Time","시나리오","seq","from","to","메시지","테스트 로그","검증결과","비고");
                        var merges = new List<string>();
                        int start = 0;
                        for (int i = 0; i < rows.Count; i++)
                        {
                            var r = rows[i];
                            Row(w,i+2,r.Time,i == start ? r.Scenario : "","",r.From,r.To,r.Name,r.Raw,r.Status,"");
                            if (i+1 < rows.Count && rows[i+1].Scenario == r.Scenario) continue;
                            if (i > start && !string.IsNullOrWhiteSpace(r.Scenario))
                                merges.Add("B"+(start+2)+":B"+(i+2));
                            start = i+1;
                        }
                        w.Write("</sheetData><autoFilter ref='A1:I"+(rows.Count+1)+"'/>");
                        if (merges.Count > 0)
                        {
                            w.Write("<mergeCells count='{0}'>",merges.Count);
                            foreach (var range in merges) w.Write("<mergeCell ref='{0}'/>",range);
                            w.Write("</mergeCells>");
                        }
                        w.Write("</worksheet>");
                    }
                }
                if (File.Exists(path)) File.Replace(tmp,path,null);
                else File.Move(tmp,path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        static void Row(TextWriter w,int n,params string[] values)
        {
            w.Write("<row r='{0}' ht='24' customHeight='1'>",n);
            for(int i=0;i<values.Length;i++)
            {
                string address = ((char)('A'+i)).ToString()+n;
                if (n>1 && i==2) { w.Write("<c r='{0}'><v>{1}</v></c>",address,n-1); continue; }
                int style = n==1 ? 1 : i==7 && values[i]=="FAIL" ? 2 : i==6 ? 3 : 0;
                if (values[i]=="") continue;
                string safe = Regex.Replace(SecurityElement.Escape(values[i]),"_(?=x[0-9a-fA-F]{4}_)","_x005F_");
                w.Write("<c r='{0}' s='{1}' t='inlineStr'><is><t xml:space='preserve'>{2}</t></is></c>",address,style,safe);
            }
            w.Write("</row>");
        }
    }
}
