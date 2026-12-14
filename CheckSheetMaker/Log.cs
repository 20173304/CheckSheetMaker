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
        public string Time, From, To, Name, Raw, Status;
        public string Scenario = "";
    }

    public class Log
    {
        public readonly List<Entry> Rows = new List<Entry>();
        public readonly List<int> Errors = new List<int>();
        static readonly Regex Clock = new Regex(@"^\s*(\[[^\]\r\n]*?\d{1,2}:\d{2}:\d{2}[^\]\r\n]*\])");
        static readonly Regex Direction = new Regex(@"\[(TC->MES|MES->TC)\]");
        static readonly Regex Start = new Regex(@"<Message(?=[\s>])");

        public static Log Read(string path)
        {
            try { return Parse(path, new UTF8Encoding(false,true)); }
            catch (DecoderFallbackException)
            {
                return Parse(path, Encoding.GetEncoding(949, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback));
            }
        }

        static Log Parse(string path, Encoding encoding)
        {
            var log = new Log();
            var xml = new StringBuilder();
            Entry current = null;
            int number = 0, header = 0;
            foreach (var line in File.ReadLines(path, encoding))
            {
                number++;
                string part = line;
                var clock = Clock.Match(line);
                if (clock.Success)
                {
                    if (current != null && xml.Length > 0) log.Errors.Add(header);
                    current = null;
                    xml.Clear();
                    var dir = Direction.Match(line,clock.Index + clock.Length);
                    if (!dir.Success) continue;
                    header = number;
                    bool sent = dir.Groups[1].Value == "TC->MES";
                    current = new Entry { Time = clock.Groups[1].Value, From = sent ? "TC" : "MES", To = sent ? "MES" : "TC" };
                    part = line.Substring(dir.Index + dir.Length);
                }
                if (current == null) continue;
                if (xml.Length == 0)
                {
                    var start = Start.Match(part);
                    if (!start.Success) continue;
                    part = part.Substring(start.Index);
                }
                else xml.Append('\n');
                int end = part.IndexOf("</Message>",StringComparison.Ordinal);
                xml.Append(end < 0 ? part : part.Substring(0,end+10));
                if (xml.Length > 32767)
                    throw new InvalidDataException(header + "행의 XML이 Excel 셀 한도(32,767자)를 초과합니다.");
                if (end < 0) continue;
                current.Raw = xml.ToString();
                try
                {
                    var root = XElement.Parse(current.Raw);
                    current.Name = Value(root,"MessageName");
                    current.Status = Value(root,"ReturnStatus").ToUpperInvariant();
                    log.Rows.Add(current);
                }
                catch (XmlException) { log.Errors.Add(header); }
                current = null;
            }
            if (current != null && xml.Length > 0) log.Errors.Add(header);
            return log;
        }

        static string Value(XElement root,string tag)
        {
            var item = root.Descendants().FirstOrDefault(x => x.Name.LocalName == tag);
            return item == null ? "" : item.Value.Trim();
        }
    }
}
