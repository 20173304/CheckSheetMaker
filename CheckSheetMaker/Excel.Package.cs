using System.IO;
using System.IO.Compression;

namespace CheckSheetMaker
{
    // XLSX 파일의 내부 구성과 스타일 정의. 실제 데이터 행은 Excel.cs에서 작성한다.
    public static partial class Excel
    {
        const string Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string Relations = "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>";
        const string Mime = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        static void Part(ZipArchive zip, string name, string content)
        {
            using (var w = new StreamWriter(zip.CreateEntry(name).Open()))
                w.Write(content);
        }

        static void WriteWorkbookParts(ZipArchive zip)
        {
            Part(zip, "[Content_Types].xml",
                "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'>" +
                "<Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/>" +
                "<Override PartName='/xl/workbook.xml' ContentType='" + Mime + "sheet.main+xml'/>" +
                "<Override PartName='/xl/styles.xml' ContentType='" + Mime + "styles+xml'/>" +
                "<Override PartName='/xl/worksheets/sheet1.xml' ContentType='" + Mime + "worksheet+xml'/></Types>");
            Part(zip, "_rels/.rels", Relations + "<Relationship Id='rId1' Type='" + Rel + "/officeDocument' Target='xl/workbook.xml'/></Relationships>");
            Part(zip, "xl/_rels/workbook.xml.rels", Relations +
                "<Relationship Id='rId1' Type='" + Rel + "/worksheet' Target='worksheets/sheet1.xml'/>" +
                "<Relationship Id='rId2' Type='" + Rel + "/styles' Target='styles.xml'/></Relationships>");
            Part(zip, "xl/workbook.xml", "<workbook xmlns='" + Ns + "' xmlns:r='" + Rel + "'><sheets><sheet name='체크시트' sheetId='1' r:id='rId1'/></sheets></workbook>");
            Part(zip, "xl/styles.xml", "<styleSheet xmlns='" + Ns + @"'>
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

        }
    }
}
