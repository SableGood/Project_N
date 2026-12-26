using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v194 업적 (저장소마다) · 보상 = 우주복 도장 또는 모함 He-3 ──
    //  작전이 끝날 때 한 번 셈 (GrayboxHUD.Records → Report) · 예전 기록으로 이미 이룬 것은 모함에 들어올 때 (Check)
    //  진행 = 저장된 숫자에서 바로 계산하므로 업적을 더 넣어도 지금까지 한 것이 그대로 이어짐 · 받은 표시만 "Feat.<코드>"
    public class Feat { public string Code, Name, Desc; public int Need = 1, Paint, He3; public System.Func<int> Have; public bool Clock; }

    public static class Feats
    {
        private const string KillKey = "Sum.Kill", MineKey = "Sum.Mined", CargoKey = "Sum.Cargo", SweepKey = "Sum.Sweep", BuildKey = "Sum.Build", EndlessKey = "Sum.Endless", CleanKey = "Sum.Clean";

        private static int Stars(int planet) { int n = 0; foreach (string id in NodeStars.OfPlanet(planet)) n += NodeStars.Count(NodeStars.Get(id)); return n; }
        private static int Bosses() { int n = 0; foreach (StageDef d in Stages.Main) if (NodeStars.Done(d.Id)) n++; return n; }
        private static int PartsHad() { int n = 0; foreach (SuitPart p in SuitParts.All) if (NodeStars.Done(p.From)) n++; return n; }
        private static Feat F(string code, string name, string desc, int need, System.Func<int> have, int paint = 0, int he3 = 0, bool clock = false) => new Feat { Code = code, Name = name, Desc = desc, Need = need, Have = have, Paint = paint, He3 = he3, Clock = clock };

        public static readonly Feat[] All =
        {
            F("HOME", "첫 귀환", "작전을 한 번 성공", 1, () => Save.GetInt("Slot.Wins", 0), paint: 11),
            F("NEP", "해왕성의 주인", "해왕성 별을 모두 모음", 12, () => Stars(0), paint: 1),
            F("JUP", "폭풍 속의 포대", "목성 별을 모두 모음", 12, () => Stars(1), paint: 2),
            F("SAT", "고리를 건너", "토성 별을 모두 모음", 12, () => Stars(2), paint: 3),
            F("URA", "보이지 않는 전선", "천왕성 별을 모두 모음", 12, () => Stars(3), paint: 4),
            F("PLU", "가장 먼 곳", "명왕성 별을 모두 모음", 12, () => Stars(4), paint: 5),
            F("BOSS", "다섯 거함", "행성의 보스 작전을 모두 완료", 5, Bosses, he3: 1500),
            F("CLEAN", "빈틈없는 방어", "보스 작전을 모듈을 잃지 않고 완료", 1, () => Save.GetInt(CleanKey, 0), he3: 800),
            F("END", "무너지는 달 아래", "무한 모드에서 10분 버팀", 600, () => Save.GetInt(EndlessKey, 0), paint: 12, clock: true),
            F("KILL1", "사수", "적 500기 격추", 500, () => Save.GetInt(KillKey, 0), he3: 400),
            F("KILL2", "격추왕", "적 3,000기 격추", 3000, () => Save.GetInt(KillKey, 0), paint: 9),
            F("MINE", "깊은 시추", "He-3 20,000 채굴", 20000, () => Save.GetInt(MineKey, 0), he3: 600),
            F("CARGO1", "첫 인양", "난파선 화물 하나를 직접 떼어 냄", 1, () => Save.GetInt(CargoKey, 0), he3: 200),
            F("SWEEP", "빈손으로 보내지 않음", "난파선 하나에서 화물 넷을 모두 회수", 1, () => Save.GetInt(SweepKey, 0), paint: 6),
            F("CARGO2", "인양대", "난파선 화물 40개를 직접 떼어 냄", 40, () => Save.GetInt(CargoKey, 0), paint: 10),
            F("THR1", "한 걸음 더", "위협 1단계 완료", 1, () => ThreatLevel.Highest, he3: 300),
            F("THR3", "증원을 뚫고", "위협 3단계 완료", 3, () => ThreatLevel.Highest, paint: 8),
            F("THR5", "정예의 정예", "위협 5단계 완료", 5, () => ThreatLevel.Highest, paint: 7),
            F("BUILD", "건설 감독", "모듈 건설 · 강화 200회", 200, () => Save.GetInt(BuildKey, 0), he3: 300),
            F("PARTS", "맞춤 우주복", "우주복 부품을 모두 모음", 15, PartsHad, he3: 1000),
            F("TEAM", "함께 지킨 정거장", "동료와 함께 작전 5회 성공", 5, () => Save.GetInt("Team.Wins", 0), he3: 800),
        };

        public static string Key(string code) => "Feat." + code;
        public static bool Done(Feat f) => f != null && Save.GetInt(Key(f.Code), 0) == 1;
        public static Feat OfPaint(int paint) => System.Array.Find(All, f => f.Paint == paint && paint > 0);
        public static int DoneCount { get { int n = 0; foreach (Feat f in All) if (Done(f)) n++; return n; } }

        public static readonly List<Feat> Fresh = new List<Feat>();   // 이번 작전에서 새로 이룬 것 (결과 화면)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Fresh.Clear(); }

        // 이룬 것을 찾아 보상을 줌 → 새로 이룬 것들
        public static List<Feat> Check()
        {
            var now = new List<Feat>();
            if (!Save.Ready) return now;
            foreach (Feat f in All)
            {
                if (Done(f) || f.Have() < f.Need) continue;
                Save.SetInt(Key(f.Code), 1);
                if (f.He3 > 0) GameFlow.Give(f.He3);
                now.Add(f);
            }
            if (now.Count > 0) Save.Flush();
            return now;
        }

        // 작전 끝: 이번 판의 숫자를 더함
        public static void Report(Station st, float endless)
        {
            Fresh.Clear();
            if (st == null || GameFlow.TestCraft != null) return;
            Save.AddInt(KillKey, st.EnemyKills);
            Save.AddInt(MineKey, Mathf.FloorToInt(Mathf.Min(st.Mined, 100000f)));
            Save.AddInt(BuildKey, st.Builds + st.Upgrades);
            Save.AddInt(CargoKey, Salvage.MineCount);
            if (Salvage.AllHome) Save.AddInt(SweepKey, 1);
            int e = Mathf.FloorToInt(endless);
            if (e > Save.GetInt(EndlessKey, 0)) Save.SetInt(EndlessKey, e);
            if ((NodeStars.Won & 1) != 0 && NodeStars.LostNow == 0 && !Stages.Now.Sub) Save.AddInt(CleanKey, 1);
            Fresh.AddRange(Check());
        }
        public static string Reward(Feat f) => f.Paint > 0 ? "도장 · " + Paints.All[f.Paint].Name : $"모함 He-3 +{f.He3:N0}";
    }

    // ── v195 우주복 도장: 부위 재질(천 · 장갑판 · 띠 · 바이저 · 포인트)의 색만 바꿈 → 어느 슈트와 부품에나 · 멀티의 다른 사람 눈에도 ──
    //  색은 흰 텍스처에 곱하는 값 (1,1,1 = 원래 흰색) · 얻는 법 = Feats (paint 번호) · 순서를 바꾸지 말 것 (번호로 저장하고 보냄)
    public class PaintDef { public string Name; public Color Cloth, Shell, Band, Plate, Glove, Point, Visor; }
    public static class Paints
    {
        private static Color C(float r, float g, float b) => new Color(r, g, b);
        private static PaintDef P(string n, Color cloth, Color shell, Color band, Color plate, Color point, Color? visor = null) => new PaintDef { Name = n, Cloth = cloth, Shell = shell, Band = band, Plate = plate, Glove = Color.Lerp(cloth, plate, 0.5f), Point = point, Visor = visor ?? C(1f, 1f, 1f) };
        public static readonly PaintDef[] All =
        {
            new PaintDef { Name = "표준 백색" },
            P("해왕성 남색", C(0.34f, 0.44f, 0.74f), C(0.86f, 0.91f, 1f), C(0.3f, 0.37f, 0.58f), C(0.6f, 0.68f, 0.85f), C(0.4f, 0.8f, 1f)),
            P("목성 황토", C(0.82f, 0.6f, 0.41f), C(1f, 0.9f, 0.78f), C(0.62f, 0.38f, 0.27f), C(0.85f, 0.7f, 0.58f), C(0.86f, 0.34f, 0.2f)),
            P("토성 모래", C(0.86f, 0.77f, 0.56f), C(1f, 0.95f, 0.82f), C(0.66f, 0.56f, 0.4f), C(0.86f, 0.8f, 0.66f), C(0.72f, 0.52f, 0.26f)),
            P("천왕성 청록", C(0.46f, 0.72f, 0.75f), C(0.9f, 1f, 1f), C(0.32f, 0.52f, 0.57f), C(0.68f, 0.86f, 0.88f), C(0.2f, 0.62f, 0.66f)),
            P("명왕성 적갈", C(0.58f, 0.42f, 0.41f), C(0.92f, 0.84f, 0.8f), C(0.42f, 0.29f, 0.3f), C(0.72f, 0.62f, 0.6f), C(0.75f, 0.4f, 0.34f)),
            P("구조대 주황", C(1f, 0.5f, 0.16f), C(1f, 1f, 1f), C(0.42f, 0.44f, 0.5f), C(0.85f, 0.87f, 0.92f), C(0.95f, 0.95f, 0.9f)),
            P("야간 작전", C(0.23f, 0.25f, 0.3f), C(0.34f, 0.37f, 0.43f), C(0.2f, 0.21f, 0.25f), C(0.32f, 0.34f, 0.4f), C(0.62f, 0.16f, 0.13f), C(0.45f, 0.4f, 0.42f)),
            P("위험 표식", C(0.32f, 0.33f, 0.36f), C(1f, 0.78f, 0.2f), C(0.26f, 0.26f, 0.29f), C(0.5f, 0.51f, 0.55f), C(1f, 0.78f, 0.2f)),
            P("노획 적색", C(0.38f, 0.35f, 0.38f), C(0.72f, 0.24f, 0.2f), C(0.32f, 0.27f, 0.29f), C(0.52f, 0.46f, 0.48f), C(1f, 0.8f, 0.6f)),
            P("인양대 구리", C(0.52f, 0.45f, 0.4f), C(0.85f, 0.55f, 0.38f), C(0.4f, 0.34f, 0.31f), C(0.66f, 0.56f, 0.5f), C(0.35f, 0.72f, 0.66f)),
            P("함대 회색", C(0.52f, 0.57f, 0.64f), C(0.72f, 0.77f, 0.84f), C(0.42f, 0.46f, 0.53f), C(0.6f, 0.65f, 0.72f), C(0.93f, 0.47f, 0.13f)),
            P("심우주 은백", C(0.8f, 0.84f, 0.92f), C(1f, 1f, 1f), C(0.3f, 0.32f, 0.38f), C(0.95f, 0.97f, 1f), C(0.45f, 0.85f, 1f), C(0.25f, 0.5f, 2f)),
        };
        // 재질 이름 → 곱할 색 (null = 안 칠함: 렌즈 · 불빛 · 어두운 고무)
        public static Color? Of(int paint, string mat)
        {
            if (paint <= 0 || paint >= All.Length) return null;
            PaintDef d = All[paint];
            switch (mat)
            {
                case "fabric": return d.Cloth; case "shell": return d.Shell; case "band": return d.Band; case "plate": return d.Plate;
                case "silicone": return d.Glove; case "orange": return d.Point; case "gold": return d.Visor; default: return null;
            }
        }

        private const string Key = "pn.paint";
        public static bool Has(int i) => i == 0 || i > 0 && i < All.Length && (Feats.Done(Feats.OfPaint(i)) || NodeStars.OpenAll);
        private static int worn = -1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ReloadSave() { worn = -1; }
        public static int Worn { get { if (worn < 0) { worn = Save.GetInt(Key, 0); if (!Has(worn)) worn = 0; } return worn; } }
        public static void Wear(int i) { if (!Has(i) || i == Worn) return; worn = i; Save.SetInt(Key, i); Save.Flush(); }
    }
}
