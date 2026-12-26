using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace ProjectN
{
    // v108 밸런스 CSV → 게임: Assets/Resources/Data/ 안의 CSV를 읽어 코드에 박힌 수치를 덮어씀 (게임 시작 때 한 번 · F1 시험 창 '밸런스 CSV 다시 읽기')
    //  - 파일 이름에 표 이름이 들어 있으면 됨: csv_fighters · csv_craft_guns · csv_enemies · csv_weapons · csv_modules · csv_tech_tree · csv_tuning
    //    (시트에서 내려받은 'Project_N 밸런스 데이터 (v105) - csv_fighters.csv' 같은 이름도 그대로 넣으면 읽음)
    //  - 첫 줄 = 열 이름 (코드 필드 이름 그대로) · 첫 칸이 #으로 시작하는 줄은 건너뜀 · 빈 칸 = 코드 값 그대로
    //  - 없는 파일·모르는 열·잘못된 숫자는 건너뛰고 콘솔에 경고 (게임은 코드 값으로 돌아감)
    //  - 다시 읽기는 새로 생기는 것(적·모듈·탄)부터 반영 · 이미 있는 것은 그대로일 수 있음
    public static class BalanceData
    {
        public static string Report { get; private set; } = "아직 안 읽음";
        private static readonly List<string> warn = new List<string>();
        private static int applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot() => Load();

        public static string Load()
        {
            warn.Clear();
            applied = 0;
            var files = new Dictionary<string, TextAsset>();
            foreach (TextAsset t in Resources.LoadAll<TextAsset>("Data"))
            {
                string key = TableOf(t.name);
                if (key != null) files[key] = t;
            }
            var done = new List<string>();
            Run(files, "tuning", Tuning_, done);
            Run(files, "fighters", Fighters_, done);
            Run(files, "craft_guns", CraftGuns, done);
            Run(files, "enemies", Enemies_, done);
            Run(files, "weapons", Weapons_, done);
            Run(files, "modules", Modules, done);
            Run(files, "tech_tree", Tech, done);
            Run(files, "suit_parts", Parts, done);
            SuitParts.Refresh();
            Report = done.Count == 0 ? "Resources/Data에 CSV 없음 (코드 값 그대로)" : $"CSV {done.Count}개 ({string.Join(" · ", done)}) · 값 {applied}개" + (warn.Count > 0 ? $" · 경고 {warn.Count}" : "");
            var sb = new StringBuilder("[밸런스 CSV] " + Report);
            for (int i = 0; i < warn.Count && i < 30; i++) sb.Append("\n  · ").Append(warn[i]);
            if (warn.Count > 0) Debug.LogWarning(sb.ToString()); else Debug.Log(sb.ToString());
            return Report;
        }

        // 'csv_fighters' · '… - csv_fighters' → fighters
        private static readonly string[] Tables = { "craft_guns", "tech_tree", "fighters", "enemies", "weapons", "modules", "tuning", "suit_parts" };
        private static string TableOf(string name)
        {
            string n = name.ToLowerInvariant();
            foreach (string t in Tables) if (n.EndsWith("csv_" + t) || n == t) return t;
            return null;
        }

        private delegate void RowFn(Dictionary<string, string> row, int line);
        private static void Run(Dictionary<string, TextAsset> files, string table, RowFn fn, List<string> done)
        {
            if (!files.TryGetValue(table, out TextAsset t)) return;
            List<string[]> rows = Parse(t.text);
            if (rows.Count < 2) { warn.Add($"{table}: 줄이 없음"); return; }
            string[] head = rows[0];
            for (int i = 1; i < rows.Count; i++)
            {
                var row = new Dictionary<string, string>();
                for (int c = 0; c < head.Length && c < rows[i].Length; c++)
                {
                    string h = head[c].Trim();
                    if (h.Length == 0 || h.StartsWith("#")) continue;
                    row[h] = rows[i][c].Trim();
                }
                try { fn(row, i + 1); }
                catch (System.Exception e) { warn.Add($"{table} {i + 1}줄: {e.Message}"); }
            }
            done.Add(table);
        }

        // ── 표마다 ──
        private static void Tuning_(Dictionary<string, string> row, int line)
        {
            if (!row.TryGetValue("Key", out string key) || key.Length == 0 || !row.TryGetValue("Value", out string val)) return;
            FieldInfo f = typeof(Tuning).GetField(key, BindingFlags.Public | BindingFlags.Static);
            if (f == null) { warn.Add($"tuning {line}줄: 모르는 Key '{key}'"); return; }
            SetValue(null, f, val, "tuning", line);
        }

        private static void Fighters_(Dictionary<string, string> row, int line)
        {
            FighterDef d = Fighters.Of(Get(row, "Code"));
            if (d == null) { warn.Add($"fighters {line}줄: 모르는 Code '{Get(row, "Code")}'"); return; }
            SetFields(d, row, "fighters", line, "Code");
        }

        private static void CraftGuns(Dictionary<string, string> row, int line)
        {
            string code = Get(row, "Code");
            if (!HangarModule.Specs.TryGetValue(code, out GunSpec g)) { warn.Add($"craft_guns {line}줄: 모르는 Code '{code}'"); return; }
            SetFields(g, row, "craft_guns", line, "Code");
        }

        private static void Enemies_(Dictionary<string, string> row, int line)
        {
            string code = Get(row, "Code");
            EnemyDef d = code == EnemyDefs.Fighter.Code ? EnemyDefs.Fighter : System.Array.Find(EnemyDefs.All, e => e.Code == code);
            if (d == null) { warn.Add($"enemies {line}줄: 모르는 Code '{code}'"); return; }
            SetFields(d, row, "enemies", line, "Code");
        }

        private static void Weapons_(Dictionary<string, string> row, int line)
        {
            string code = Get(row, "Code");
            WeaponDef d = System.Array.Find(WeaponDefs.All, w => w.Code == code);
            if (d == null) { warn.Add($"weapons {line}줄: 모르는 Code '{code}'"); return; }
            SetFields(d, row, "weapons", line, "Code");
        }

        private static void Parts(Dictionary<string, string> row, int line)   // v187
        {
            SuitPart p = SuitParts.Of(Get(row, "Code"));
            if (p == null) { warn.Add($"suit_parts {line}줄: 모르는 Code '{Get(row, "Code")}'"); return; }
            SetFields(p, row, "suit_parts", line, "Code");
        }

        private static void Tech(Dictionary<string, string> row, int line)
        {
            TechNode n = TechTree.Get(Get(row, "Code"));
            if (n == null) { warn.Add($"tech_tree {line}줄: 모르는 Code '{Get(row, "Code")}'"); return; }
            SetFields(n, row, "tech_tree", line, "Code");
        }

        // 모듈: 한 줄 = 한 모듈의 한 레벨 (Type · Lv · Cost · Hp · Power · Stat · Rate · Range) · Cost: Lv1 = 건설, Lv2부터 = 그 레벨로 올리는 비용
        private static void Modules(Dictionary<string, string> row, int line)
        {
            if (!System.Enum.TryParse(Get(row, "Type"), out ModuleType t)) { warn.Add($"modules {line}줄: 모르는 Type '{Get(row, "Type")}'"); return; }
            if (!int.TryParse(Get(row, "Lv"), out int lv) || lv < 1 || lv > 5) { warn.Add($"modules {line}줄: Lv"); return; }
            ModuleDef d = ModuleDefs.Get(t);
            int i = lv - 1;
            if (Num(row, "Cost", out double c))
            {
                if (lv == 1) d.Build = (int)System.Math.Round(c);
                else if (d.Upgrade != null && lv - 2 < d.Upgrade.Length) d.Upgrade[lv - 2] = (int)System.Math.Round(c);
                applied++;
            }
            Arr(ref d.Hp, row, "Hp", i);
            Arr(ref d.Power, row, "Power", i);
            Arr(ref d.Stat, row, "Stat", i);
            Arr(ref d.Rate, row, "Rate", i);
            Arr(ref d.Range, row, "Range", i);
        }

        private static void Arr(ref float[] a, Dictionary<string, string> row, string col, int i)
        {
            if (!Num(row, col, out double v)) return;
            if (a == null) a = new float[ModuleDefs.MaxLevel];
            if (i < a.Length) { a[i] = (float)v; applied++; }
        }

        // ── 공통 ──
        private static string Get(Dictionary<string, string> row, string col) => row.TryGetValue(col, out string s) ? s : "";

        private static bool Num(Dictionary<string, string> row, string col, out double v)
        {
            v = 0;
            return row.TryGetValue(col, out string s) && TryNum(s, out v);
        }

        private static bool TryNum(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().Replace(",", "");
            bool pct = s.EndsWith("%");
            if (pct) s = s.Substring(0, s.Length - 1);
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return false;
            if (pct) v /= 100.0;
            return true;
        }

        private static void SetFields(object o, Dictionary<string, string> row, string table, int line, string keyCol)
        {
            System.Type tp = o.GetType();
            foreach (KeyValuePair<string, string> kv in row)
            {
                if (kv.Key == keyCol || kv.Value.Length == 0) continue;
                FieldInfo f = tp.GetField(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                if (f == null) { warn.Add($"{table} {line}줄: 모르는 열 '{kv.Key}'"); continue; }
                SetValue(o, f, kv.Value, table, line);
            }
        }

        private static void SetValue(object o, FieldInfo f, string raw, string table, int line)
        {
            if (raw.Length == 0) return;
            if (f.FieldType == typeof(bool))
            {
                string r = raw.Trim().ToLowerInvariant();
                f.SetValue(o, r == "true" || r == "1" || r == "예" || r == "yes");
                applied++;
                return;
            }
            if (!TryNum(raw, out double v)) { warn.Add($"{table} {line}줄: '{f.Name}' 숫자가 아님 ({raw})"); return; }
            if (f.FieldType == typeof(float)) f.SetValue(o, (float)v);
            else if (f.FieldType == typeof(int)) f.SetValue(o, (int)System.Math.Round(v));
            else { warn.Add($"{table} {line}줄: '{f.Name}'은 숫자 칸이 아님"); return; }
            applied++;
        }

        // CSV 한 파일 → 줄마다 칸 (따옴표 안의 쉼표·줄바꿈 허용)
        public static List<string[]> Parse(string text)
        {
            var rows = new List<string[]>();
            var cells = new List<string>();
            var cur = new StringBuilder();
            bool q = false;
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (q)
                {
                    if (ch == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cur.Append('"'); i++; } else q = false; }
                    else cur.Append(ch);
                    continue;
                }
                if (ch == '"') q = true;
                else if (ch == ',') { cells.Add(cur.ToString()); cur.Clear(); }
                else if (ch == '\n' || ch == '\r')
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    cells.Add(cur.ToString()); cur.Clear();
                    AddRow(rows, cells);
                    cells = new List<string>();
                }
                else cur.Append(ch);
            }
            if (cur.Length > 0 || cells.Count > 0) { cells.Add(cur.ToString()); AddRow(rows, cells); }
            return rows;
        }

        private static void AddRow(List<string[]> rows, List<string> cells)
        {
            bool empty = true;
            foreach (string c in cells) if (c.Trim().Length > 0) { empty = false; break; }
            if (empty) return;
            if (cells[0].TrimStart().StartsWith("#") && rows.Count > 0) return;   // 설명 줄 (머리줄 다음)
            rows.Add(cells.ToArray());
        }
    }
}
