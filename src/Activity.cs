using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NowKit;

namespace NoVRC
{
    /// <summary>
    /// 활동 기록: NoVRC 가 끄고 · 지우고 · 멈춘 일과 가드 · 잠시 허용 같은 바뀜을 한 줄씩 남긴다 (data\activity.tsv).
    /// 글은 한국어 원문으로 저장하고 보여 줄 때 번역한다. 5000줄을 넘으면 오래된 것부터 버린다.
    /// </summary>
    public static class Activity
    {
        public sealed class Entry { public DateTime At; public string Kind = "", Text = ""; }

        static readonly object Lock = new object();
        static string FilePath => Path.Combine(Kit.DataDir, "activity.tsv");
        const int Max = 5000;
        /// <summary>자체 시험 중에는 남기지 않음</summary>
        public static bool Off;

        /// <summary>kind: kill · delete · service · web · pause · resume · guard · pin · lock · allowance · lab</summary>
        public static void Add(string kind, string text)
        {
            if (Off) return;
            try
            {
                lock (Lock)
                {
                    var line = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) + "\t" + kind + "\t" + (text ?? "").Replace('\t', ' ').Replace("\r", " ").Replace('\n', ' ') + Environment.NewLine;
                    File.AppendAllText(FilePath, line, new UTF8Encoding(false));
                    var fi = new FileInfo(FilePath);
                    if (fi.Length > 600 * 1024)
                    {
                        var keep = File.ReadAllLines(FilePath, Encoding.UTF8);
                        if (keep.Length > Max) Safe.Write(FilePath, string.Join(Environment.NewLine, keep.Skip(keep.Length - Max)) + Environment.NewLine);
                    }
                }
            }
            catch (Exception ex) { Kit.Log("활동 기록 실패: " + ex.Message); }
        }

        /// <summary>최근 것이 앞에</summary>
        public static List<Entry> Read()
        {
            var r = new List<Entry>();
            try
            {
                string[] lines;
                lock (Lock) { if (!File.Exists(FilePath)) return r; lines = File.ReadAllLines(FilePath, Encoding.UTF8); }
                foreach (var l in lines)
                {
                    var p = l.Split('\t');
                    if (p.Length < 3 || !DateTime.TryParseExact(p[0], "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)) continue;
                    r.Add(new Entry { At = at, Kind = p[1], Text = p[2] });
                }
            }
            catch { }
            r.Reverse();
            return r;
        }

        public static void Clear() { try { lock (Lock) File.Delete(FilePath); } catch { } }

        /// <summary>막은 시도 (끈 것 · 닫은 탭)</summary>
        public static bool IsBlock(Entry e) => e.Kind == "kill" || e.Kind == "web";

        public static string KindName(string k)
        {
            switch (k)
            {
                case "kill": return I18n.T("끔");
                case "delete": return I18n.T("지움");
                case "service": return I18n.T("서비스");
                case "web": return I18n.T("웹");
                case "pause": return I18n.T("잠시 허용");
                case "resume": return I18n.T("다시 막음");
                case "guard": return I18n.T("가드");
                case "pin": return I18n.T("비밀번호");
                case "lock": return I18n.T("잠금 기간");
                case "allowance": return I18n.T("허용 시간");
                case "lab": return I18n.T("실험실");
                case "urge": return I18n.T("다짐");
                default: return k;
            }
        }

        /// <summary>CSV (엑셀에서 한글이 깨지지 않게 BOM)</summary>
        public static int Export(string path)
        {
            var list = Read();
            var sb = new StringBuilder();
            sb.AppendLine(I18n.T("시각") + "," + I18n.T("종류") + "," + I18n.T("내용"));
            // 표 프로그램이 식으로 읽는 첫 글자(= + - @)는 앞에 ' 를 붙여 글로 (앱 이름 · 파일 이름이 섞일 수 있음)
            string Q(string s) { s = s ?? ""; if (s.Length > 0 && "=+-@".IndexOf(s[0]) >= 0) s = "'" + s; return "\"" + s.Replace("\"", "\"\"") + "\""; }
            foreach (var e in list.AsEnumerable().Reverse())
                sb.AppendLine(e.At.ToString("yyyy-MM-dd HH:mm:ss") + "," + Q(KindName(e.Kind)) + "," + Q(I18n.T(e.Text)));
            Safe.Write(path, sb.ToString(), new UTF8Encoding(true));
            return list.Count;
        }
    }
}
