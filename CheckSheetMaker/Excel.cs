using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Security;
using System.Text.RegularExpressions;

namespace CheckSheetMaker
{
    public static partial class Excel
    {
        internal const int MaxCellLength = 32767;
        const int MaxDataRows = 1048575; // 첫 행은 제목
        const int SequenceColumn = 2;
        const int XmlColumn = 6;
        const int StatusColumn = 7;
        static readonly int[] ColumnWidths = { 32, 24, 9, 24, 24, 38, 84, 15, 25 };

        // Excel.Package.cs의 cellXfs 순서와 일치해야 한다.
        enum CellStyle
        {
            Normal, Header, Failure, Xml
        }

        internal static readonly string[] Headers = { "Time", "시나리오", "seq", "from", "to", "메시지", "테스트 로그", "검증결과", "비고" };

        public static void Save(string path, List<Entry> rows)
        {
            if (rows.Count > MaxDataRows)
                throw new InvalidDataException("Excel 행 제한을 초과했습니다.");
            FileWriter.Save(path, tmp =>
            {
                using (var stream = File.Create(tmp))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    WriteWorkbookParts(zip);
                    using (var writer = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml").Open()))
                        WriteSheet(writer, rows);
                }
            });
        }

        static void WriteSheet(TextWriter w, List<Entry> rows)
        {
            w.Write("<worksheet xmlns='" + Ns + "'><sheetViews><sheetView workbookViewId='0'><pane ySplit='1' topLeftCell='A2' activePane='bottomLeft' state='frozen'/></sheetView></sheetViews><cols>");
            int col = 0;
            foreach (int width in ColumnWidths)
                w.Write("<col min='{0}' max='{0}' width='{1}' customWidth='1'/>", ++col, width);
            w.Write("</cols><sheetData>");
            Row(w, 1, Headers);
            // 연속한 시나리오의 첫 셀만 채우고 마지막 행에서 병합 범위를 기록한다.
            var merges = new List<string>();
            int start = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                Row(w, i + 2, r.Time, i == start ? r.Scenario : "", "", r.From, r.To, r.Name, r.Raw, r.Status, "");
                if (i + 1 < rows.Count && rows[i + 1].Scenario == r.Scenario)
                    continue;
                if (i > start && !string.IsNullOrWhiteSpace(r.Scenario))
                    merges.Add("B" + (start + 2) + ":B" + (i + 2));
                start = i + 1;
            }
            w.Write("</sheetData><autoFilter ref='A1:I" + (rows.Count + 1) + "'/>");
            if (merges.Count > 0)
            {
                w.Write("<mergeCells count='{0}'>", merges.Count);
                foreach (var range in merges)
                    w.Write("<mergeCell ref='{0}'/>", range);
                w.Write("</mergeCells>");
            }
            w.Write("</worksheet>");
        }

        static CellStyle GetStyle(int row, int column, string value)
        {
            if (row == 1)
                return CellStyle.Header;
            if (column == StatusColumn && value == Log.Failure)
                return CellStyle.Failure;
            return column == XmlColumn ? CellStyle.Xml : CellStyle.Normal;
        }

        static void Row(TextWriter w, int n, params string[] values)
        {
            w.Write("<row r='{0}' ht='24' customHeight='1'>", n);
            for (int i = 0; i < values.Length; i++)
            {
                string address = ((char)('A' + i)).ToString() + n;
                if (n > 1 && i == SequenceColumn)
                {
                    w.Write("<c r='{0}'><v>{1}</v></c>", address, n - 1);
                    continue;
                }
                int style = (int)GetStyle(n, i, values[i]);
                if (values[i] == "")
                    continue;
                string safe = Regex.Replace(SecurityElement.Escape(values[i]), "_(?=x[0-9a-fA-F]{4}_)", "_x005F_");
                w.Write("<c r='{0}' s='{1}' t='inlineStr'><is><t xml:space='preserve'>{2}</t></is></c>", address, style, safe);
            }
            w.Write("</row>");
        }
    }
}
