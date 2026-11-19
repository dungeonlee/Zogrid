using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Packaging;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace WorkstationStudio
{
    public static class Storage
    {
        // ---------- 存档 / 读档 ----------
        public static void Save(string path, AppData data)
        {
            var ser = new DataContractJsonSerializer(typeof(AppData));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                ser.WriteObject(fs, data);
            }
        }

        public static AppData Load(string path)
        {
            var ser = new DataContractJsonSerializer(typeof(AppData));
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            {
                return (AppData)ser.ReadObject(fs);
            }
        }

        // 旧存档升级：v1 的领导位是“固定竖在左列”，位置单位是“大格”
        // v2 起领导位有方向/位置，位置单位改为“小格”（半格）
        public static void Migrate(AppData d)
        {
            if (d == null) return;
            if (d.ModelColors == null) d.ModelColors = new List<ModelColorEntry>();
            if (d.Library == null) d.Library = new List<BlockTemplate>();

            // 老存档没有配色方案：按地板色猜一套，猜不到就用石墨夜
            if (d.Rooms != null)
                foreach (var r in d.Rooms)
                {
                    if (!string.IsNullOrEmpty(r.ThemeKey)) continue;
                    if (r.Blocks == null) r.Blocks = new List<BlockInstance>();
                    var t = ThemePreset.MatchByFloor(r.FloorColor);
                    r.ThemeKey = t != null ? t.Key : "graphite";
                }

            if (d.Version >= 2) return;

            if (d.Library != null)
                foreach (var t in d.Library)
                {
                    if (t.HasLeader)
                    {
                        t.LeaderVertical = true;
                        t.LeaderPos = 1;
                        t.Rows = 2;
                        t.Cols = Math.Max(2, t.LeaderCols + 1);
                    }
                }

            if (d.Rooms != null)
                foreach (var r in d.Rooms)
                {
                    if (r.Blocks == null) continue;
                    foreach (var b in r.Blocks)
                    {
                        if (b.HasLeader)
                        {
                            b.LeaderVertical = true;
                            b.LeaderPos = 1;
                            if (b.Rows <= 0) b.Rows = 2;
                            if (b.Cols <= 1 && b.Cells != null && b.Cells.Count > 2)
                                b.Cols = b.Cells.Count / b.Rows + 1;
                        }
                        if (b.Rows <= 0) b.Rows = 2;
                        if (b.Cols <= 0) b.Cols = 2;
                        b.Col *= 2;
                        b.Row *= 2;
                        b.RebuildCells();
                    }
                }
            d.Version = 2;
        }

        // ---------- 读 xlsx（标准库，无第三方依赖） ----------
        // 表头自动识别：姓名 / id(工号) / MAC / IP / 内外 / 财务 / 二维码 / 备注
        // 没有表头才退回老版固定列位：0人名 1工号 2MAC 3IP 4内外 5财务 6二维码 7备注
        private class ColMap
        {
            public int Name = 0, EmployeeId = 1, Mac = 2, Ip = 3, NetType = 4, Finance = 5, QrCode = 6, Note = 7;

            public static ColMap Legacy { get { return new ColMap(); } }

            public static ColMap FromHeader(Dictionary<int, string> row)
            {
                bool hasName = false;
                foreach (var kv in row)
                {
                    string t = (kv.Value ?? "").Trim();
                    if (t == "姓名" || t == "名字" || t == "人员" || t == "员工姓名" || t == "员工")
                    { hasName = true; break; }
                }
                if (!hasName) return null;

                var m = new ColMap { Name = -1, EmployeeId = -1, Mac = -1, Ip = -1, NetType = -1, Finance = -1, QrCode = -1, Note = -1 };
                foreach (var kv in row)
                {
                    string t = (kv.Value ?? "").Trim().ToLowerInvariant().Replace(" ", "");
                    if (t.Length == 0) continue;
                    int c = kv.Key;

                    if (t == "姓名" || t == "名字" || t == "人员" || t == "员工姓名" || t == "员工") { if (m.Name < 0) m.Name = c; }
                    else if (t.Contains("mac") || t.Contains("物理地址")) { if (m.Mac < 0) m.Mac = c; }
                    else if (t == "ip" || t.Contains("ip地址")) { if (m.Ip < 0) m.Ip = c; }
                    else if (t.Contains("二维码") || t.Contains("扫码") || t.Contains("条码") || t == "qr") { if (m.QrCode < 0) m.QrCode = c; }
                    else if (t.Contains("财务")) { if (m.Finance < 0) m.Finance = c; }
                    else if (t.Contains("备注") || t.Contains("说明") || t.Contains("机器") ||
                             t.Contains("型号") || t.Contains("配置") || t.Contains("描述")) { if (m.Note < 0) m.Note = c; }
                    else if (t.Contains("内外") || t.Contains("网络") || t.Contains("网别") || t.Contains("内网")) { if (m.NetType < 0) m.NetType = c; }
                    else if (t == "id" || t.Contains("工号") || t.Contains("员工号") || t.Contains("编号")) { if (m.EmployeeId < 0) m.EmployeeId = c; }
                }
                return m;
            }
        }

        public static Dictionary<string, List<MachineInfo>> ReadMachines(string path)
        {
            var result = new Dictionary<string, List<MachineInfo>>(StringComparer.OrdinalIgnoreCase);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

            using (Package pkg = Package.Open(path, FileMode.Open, FileAccess.Read))
            {
                List<string> sst = ReadSharedStrings(pkg, ns);
                PackagePart sheet = FindFirstSheet(pkg);
                if (sheet == null) return result;

                XDocument doc;
                using (Stream s = sheet.GetStream())
                    doc = XDocument.Load(s);

                // 整张表先读成 行 → (列号 → 文本)
                var rows = new List<Dictionary<int, string>>();
                foreach (XElement row in doc.Descendants(ns + "row"))
                {
                    var cells = new Dictionary<int, string>();
                    foreach (XElement c in row.Elements(ns + "c"))
                    {
                        int col = ColIndex((string)c.Attribute("r"));
                        string type = (string)c.Attribute("t");
                        string val = "";
                        if (type == "inlineStr")
                        {
                            var isEl = c.Element(ns + "is");
                            if (isEl != null)
                            {
                                var sb = new StringBuilder();
                                foreach (XElement t in isEl.Descendants(ns + "t")) sb.Append(t.Value);
                                val = sb.ToString();
                            }
                        }
                        else
                        {
                            XElement v = c.Element(ns + "v");
                            if (v != null)
                            {
                                val = v.Value;
                                if (type == "s")
                                {
                                    int idx;
                                    if (int.TryParse(val, out idx) && idx >= 0 && idx < sst.Count)
                                        val = sst[idx];
                                }
                            }
                        }
                        if (col >= 0) cells[col] = val;
                    }
                    rows.Add(cells);
                }

                // 前 5 行里找表头，按表头文字定位列
                ColMap map = null;
                int start = 0;
                for (int i = 0; i < rows.Count && i < 5; i++)
                {
                    var m = ColMap.FromHeader(rows[i]);
                    if (m != null) { map = m; start = i + 1; break; }
                }
                if (map == null) { map = ColMap.Legacy; start = 0; }
                if (map.Name < 0) map.Name = 0;

                for (int i = start; i < rows.Count; i++)
                {
                    var cells = rows[i];
                    string name = Get(cells, map.Name).Trim();
                    if (name.Length == 0) continue;
                    if (name == "姓名" || name == "名字" || name == "人员") continue;

                    var m = new MachineInfo();
                    m.EmployeeId = Get(cells, map.EmployeeId).Trim();
                    m.Mac = Get(cells, map.Mac).Trim();
                    m.Ip = Get(cells, map.Ip).Trim();
                    m.NetType = Get(cells, map.NetType).Trim();
                    m.Finance = Get(cells, map.Finance).Trim();
                    m.QrCode = Get(cells, map.QrCode).Trim();
                    m.Note = Get(cells, map.Note).Trim();
                    m.Model = ParseModel(m.Note);

                    // 整行几乎全空就跳过
                    if (m.EmployeeId.Length == 0 && m.Mac.Length == 0 && m.Ip.Length == 0 && m.Note.Length == 0) continue;

                    if (!result.ContainsKey(name)) result[name] = new List<MachineInfo>();
                    result[name].Add(m);
                }
            }
            return result;
        }

        // 从备注里抠型号：
        //   "3020  内网+480固态" → 3020
        //   "外网3080 9H1CD73"    → 3080
        //   "5080(固态)"          → 5080
        //   "内锐捷机 H1QPA..."   → 锐捷机（没有机型号时取第一个词）
        public static string ParseModel(string note)
        {
            if (string.IsNullOrEmpty(note)) return "";
            string s = note.Trim();

            Match mt = Regex.Match(s, @"(?<!\d)([3-7]\d{3})(?!\d)");
            if (mt.Success) return mt.Groups[1].Value;

            mt = Regex.Match(s, @"(?<!\d)(\d{3,4})(?!\d)");
            if (mt.Success) return mt.Groups[1].Value;

            string t = s.TrimStart('内', '外').Trim();
            int sp = t.IndexOfAny(new[] { ' ', '\t', '，', ',', '；', ';' });
            if (sp > 0) t = t.Substring(0, sp).Trim();
            if (t.Length > 14) t = t.Substring(0, 14);
            return t;
        }

        private static string Get(Dictionary<int, string> cells, int i)
        {
            string v;
            return cells.TryGetValue(i, out v) ? v : "";
        }

        private static int ColIndex(string refStr)
        {
            if (string.IsNullOrEmpty(refStr)) return -1;
            int n = 0;
            foreach (char ch in refStr)
            {
                if (ch >= 'A' && ch <= 'Z') n = n * 26 + (ch - 'A' + 1);
                else if (ch >= 'a' && ch <= 'z') n = n * 26 + (ch - 'a' + 1);
                else break;
            }
            return n - 1;
        }

        private static List<string> ReadSharedStrings(Package pkg, XNamespace ns)
        {
            var list = new List<string>();
            foreach (PackagePart part in pkg.GetParts())
            {
                if (!part.Uri.ToString().EndsWith("sharedStrings.xml", StringComparison.OrdinalIgnoreCase)) continue;
                using (Stream s = part.GetStream())
                {
                    XDocument doc = XDocument.Load(s);
                    foreach (XElement si in doc.Descendants(ns + "si"))
                    {
                        var sb = new StringBuilder();
                        foreach (XElement t in si.Descendants(ns + "t")) sb.Append(t.Value);
                        list.Add(sb.ToString());
                    }
                }
                break;
            }
            return list;
        }

        private static PackagePart FindFirstSheet(Package pkg)
        {
            foreach (PackagePart part in pkg.GetParts())
            {
                string u = part.Uri.ToString();
                if (u.StartsWith("/xl/worksheets/") && u.EndsWith(".xml") &&
                    !u.Contains("_rels"))
                    return part;
            }
            return null;
        }
    }
}
