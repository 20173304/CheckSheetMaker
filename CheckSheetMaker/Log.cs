using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace CheckSheetMaker
{
    public class Entry
    {
        public string Time, From, To, Name, Raw, Status, SourceFile;
        public string Scenario = "";
    }

    public class Log
    {
        internal const string AllPeers = "전체";
        internal const string Failure = "FAIL";
        internal const int ErrorPreviewLimit = 20;
        internal const string Equipment = "EQP";
        const int KoreanCodePage = 949;

        public readonly List<Entry> Rows = new List<Entry>();
        public readonly List<int> Errors = new List<int>();
        static readonly Regex Clock = new Regex(@"^\s*(\[[^\]\r\n]*?\d{1,2}:\d{2}:\d{2}[^\]\r\n]*\])");
        static readonly Regex Direction = new Regex(@"\[\s*(?:(?<sent>TC)\s*[-=]>\s*(?<peer>MES|EES|EQP)|(?<peer>MES|EES|EQP)\s*[-=]>\s*TC)\s*\]");
        static readonly Regex EquipmentStart = new Regex(@"<(?<code>S[0-9]+F[0-9]+)(?=[\s>/]|$)|<Message(?=[\s>/])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex ClosingTag = new Regex(@"<\s*/\s*(?<tag>S[0-9]+F[0-9]+|Message)\s*>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex EmptyTag = new Regex(@"^<[^<>]*?/\s*>");
        static readonly Regex EquipmentStatus = new Regex(@"<ReturnStatus\s*>\s*(Pass|Fail)\s*</ReturnStatus\s*>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Start = new Regex(@"<Message(?=[\s>/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public readonly List<string> ErrorDetails = new List<string>();

        public static Log ReadMany(string[] paths, IProgress<string> progress, string peer = "MES")
        {
            var combined = new Log();
            for (int i = 0; i < paths.Length; i++)
            {
                string name = Path.GetFileName(paths[i]);
                if (progress != null)
                    progress.Report(string.Format("분석 중 ({0}/{1})  {2}", i + 1, paths.Length, name));
                Log part;
                try
                {
                    part = Read(paths[i], peer);
                }
                catch (Exception ex) { throw new IOException(name + " 분석 실패. 새 결과를 적용하지 않았습니다.\n" + ex.Message, ex); }
                foreach (var row in part.Rows)
                    row.SourceFile = name;
                combined.Rows.AddRange(part.Rows);
                combined.Errors.AddRange(part.Errors);
                combined.ErrorDetails.AddRange(part.ErrorDetails.Take(ErrorPreviewLimit - combined.ErrorDetails.Count));
            }
            if (paths.Length > 1)
                combined.SortByTime();
            return combined;
        }

        static readonly Regex Timestamp = new Regex(
            @"(?:(?<date>\d{4}[-/.]?\d{2}[-/.]?\d{2})[ T]+)?(?<clock>\d{1,2}:\d{2}:\d{2})(?:[.,:](?<fraction>\d+))?");

        static long TimeKey(Entry row)
        {
            var match = Timestamp.Match(row.Time);
            string date = match.Groups["date"].Value.Replace("-", "").Replace("/", "").Replace(".", "");
            var clock = match.Groups["clock"].Value.Split(':');
            string fraction = match.Groups["fraction"].Value.PadRight(7, '0').Substring(0, 7);
            long time = ((int.Parse(clock[0]) * 60L + int.Parse(clock[1])) * 60 + int.Parse(clock[2])) * TimeSpan.TicksPerSecond + int.Parse(fraction);
            DateTime day;
            if (DateTime.TryParseExact(date, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out day))
                time += day.Ticks;
            return time;
        }

        void SortByTime()
        {
            var timed = Rows.Select(row => new { Row = row, Key = TimeKey(row) }).ToArray();
            // 날짜가 하나라도 없으면 시각만 비교한다. 같은 시각은 파일 및 줄 순서를 유지한다.
            bool dated = timed.All(x => x.Key >= TimeSpan.TicksPerDay);
            int index = 0;
            foreach (var item in timed.OrderBy(x => dated ? x.Key : x.Key % TimeSpan.TicksPerDay))
                Rows[index++] = item.Row;
        }

        public static Log Read(string path, string peer = "MES")
        {
            try
            {
                return Parse(path, peer, new UTF8Encoding(false, true));
            }
            catch (DecoderFallbackException)
            {
                return Parse(path, peer, Encoding.GetEncoding(KoreanCodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback));
            }
        }

        void ReportError(string path, int header, string tag, string reason)
        {
            Errors.Add(header);
            if (ErrorDetails.Count < ErrorPreviewLimit)
                ErrorDetails.Add($"{Path.GetFileName(path)}  ·  {header}행  ·  {tag}  ·  {reason}");
        }

        // 시작 줄의 빈 태그 또는 현재 메시지와 코드가 일치하는 종료 태그까지만 보존한다.
        static int MessageLength(string part, string tag, bool firstLine)
        {
            if (firstLine)
            {
                var empty = EmptyTag.Match(part);
                if (empty.Success) return empty.Length;
            }
            for (var end = ClosingTag.Match(part); end.Success; end = end.NextMatch())
                if (string.Equals(end.Groups["tag"].Value, tag, StringComparison.OrdinalIgnoreCase))
                    return end.Index + end.Length;
            return -1;
        }

        static Log Parse(string path, string peer, Encoding encoding)
        {
            var log = new Log();
            var xml = new StringBuilder();
            string tag = null;
            Entry current = null;
            int number = 0, header = 0;
            foreach (var line in File.ReadLines(path, encoding))
            {
                number++;
                string part = line;
                var clock = Clock.Match(line);
                // 새 시간 헤더에서 이전 블록을 닫는다. XML이 시작되지 않은 일반 로그는 무시한다.
                if (clock.Success)
                {
                    if (current != null && xml.Length > 0)
                        log.ReportError(path, header, tag, $"</{tag}> 누락 (새 로그 {number}행 시작)");
                    current = null;
                    xml.Clear();
                    var dir = Direction.Match(line, clock.Index + clock.Length);
                    if (!dir.Success)
                        continue;
                    string endpoint = dir.Groups["peer"].Value;
                    if (peer != AllPeers && endpoint != peer)
                        continue;
                    header = number;
                    bool sent = dir.Groups["sent"].Success;
                    current = new Entry { Time = clock.Groups[1].Value, From = sent ? "TC" : endpoint, To = sent ? endpoint : "TC" };
                    part = line.Substring(dir.Index + dir.Length);
                }
                if (current == null)
                    continue;
                bool firstLine = xml.Length == 0;
                if (firstLine)
                {
                    bool equipment = current.From == Equipment || current.To == Equipment;
                    var start = (equipment ? EquipmentStart : Start).Match(part);
                    if (!start.Success)
                        continue;
                    // EQP의 SxFy 블록은 속성에 따옴표나 닫는 괄호가 없어도 같은 코드의 종료 태그까지 읽는다.
                    string code = equipment ? start.Groups["code"].Value : "";
                    if (code.Length > 0)
                        current.Name = code.ToUpperInvariant();
                    tag = code.Length == 0 ? "Message" : current.Name;
                    part = part.Substring(start.Index);
                }
                else
                    xml.Append('\n');
                int length = MessageLength(part, tag, firstLine);
                int count = length < 0 ? part.Length : length;
                if (count > Excel.MaxCellLength - xml.Length)
                {
                    log.ReportError(path, header, tag, $"Excel 셀 한도 {Excel.MaxCellLength:N0}자 초과");
                    current = null;
                    continue;
                }
                xml.Append(part, 0, count);
                if (length < 0)
                    continue;
                current.Raw = xml.ToString();
                try
                {
                    if (tag == "Message")
                        ReadMessageFields(current);
                    else
                    {
                        XmlConvert.VerifyXmlChars(current.Raw);
                        current.Status = EquipmentStatus.Match(current.Raw).Groups[1].Value.ToUpperInvariant();
                    }
                    log.Rows.Add(current);
                }
                catch (XmlException ex)
                {
                    string reason = tag == "Message"
                        ? $"XML 형식 오류 (메시지 내 {ex.LineNumber}행 {ex.LinePosition}열)"
                        : "Excel에 저장할 수 없는 제어 문자";
                    log.ReportError(path, header, tag, reason);
                }
                current = null;
            }
            if (current != null && xml.Length > 0)
                log.ReportError(path, header, tag, $"</{tag}> 누락 (파일 끝)");
            return log;
        }

        // 원본 XML은 보존하고, MES 쪽만 Subject의 마지막 경로명으로 표시한다.
        static void ReadMessageFields(Entry current)
        {
            var root = XElement.Parse(current.Raw);
            current.Name = Value(root, "MessageName");
            current.Status = Value(root, "ReturnStatus").ToUpperInvariant();
            if (current.From == "MES")
                current.From = SubjectName(root, "SourceSubject");
            else if (current.To == "MES")
                current.To = SubjectName(root, "TargetSubject");
        }

        static string SubjectName(XElement root, string tag)
        {
            string path = Value(root, tag);
            int slash = path.LastIndexOf('/');
            if (slash < 0 || slash == path.Length - 1)
                return "MES";
            return path.Substring(slash + 1).Trim();
        }

        static string Value(XElement root, string tag)
        {
            var item = root.Descendants().FirstOrDefault(x => string.Equals(x.Name.LocalName, tag, StringComparison.OrdinalIgnoreCase));
            return item == null ? "" : item.Value.Trim();
        }
    }
}
