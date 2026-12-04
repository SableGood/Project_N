using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v057 슈트 · OR-10N 강화 (스타크래프트 일꾼의 B·V 건설 창처럼 사령부 명령판에서 따로 여는 창)
    //  - He-3로 삼. 단계마다 사령부 레벨이 필요 (NeedCmd) → 사령부 강화 = 이 강화들의 해금
    //  - 예전 사령부 레벨에 묶여 있던 효과(장갑·생명선·추진·재장전·약점 표시·위협 예측)를 여기로 옮김
    //  - 한 판 동안만 (다시 시작하면 처음부터)
    public enum UpTrack { Suit, Orion }

    public class UpgradeDef
    {
        public string Code, Name, Desc;
        public UpTrack Track;
        public int Icon;
        public int[] Cost, NeedCmd;
        public string[] Effect;
        public int Max => Cost.Length;
    }

    public static class Upgrades
    {
        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef { Code = "SU_ARMOR", Track = UpTrack.Suit, Name = "슈트 장갑", Icon = 0, Desc = "선외 활동 중 받는 피해를 줄임",
                Cost = new[] { 90, 170, 280 }, NeedCmd = new[] { 1, 3, 5 }, Effect = new[] { "받는 피해 -20%", "받는 피해 -33%", "받는 피해 -43%" } },
            new UpgradeDef { Code = "SU_LINE", Track = UpTrack.Suit, Name = "생명선", Icon = 8, Desc = "생명선이 길어져 더 멀리 나갈 수 있음",
                Cost = new[] { 70, 130, 220 }, NeedCmd = new[] { 1, 2, 4 }, Effect = new[] { "생명선 +12m", "생명선 +24m", "생명선 +36m" } },
            new UpgradeDef { Code = "SU_THRUST", Track = UpTrack.Suit, Name = "추진기", Icon = 3, Desc = "선외 활동 이동 속도",
                Cost = new[] { 80, 150, 240 }, NeedCmd = new[] { 1, 3, 5 }, Effect = new[] { "이동 +12%", "이동 +24%", "이동 +36%" } },
            new UpgradeDef { Code = "SU_RELOAD", Track = UpTrack.Suit, Name = "장비 숙련", Icon = 5, Desc = "재장전이 빨라짐",
                Cost = new[] { 120, 220 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "재장전 -15%", "재장전 -30%" } },
            new UpgradeDef { Code = "SU_MAINT", Track = UpTrack.Suit, Name = "슈트 정비", Icon = 1, Desc = "슈트 회복과 강제 회수 뒤 정비 시간",
                Cost = new[] { 90, 180 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "회복 +50% · 정비 -2초", "회복 +100% · 정비 -4초" } },

            new UpgradeDef { Code = "OR_SCAN", Track = UpTrack.Orion, Name = "표적 분석", Icon = 11, Desc = "락온한 적의 약점을 찾아 표시",
                Cost = new[] { 110, 220 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "락온한 적의 약점 표시", "약점 피해 +15%" } },
            new UpgradeDef { Code = "OR_LOCK", Track = UpTrack.Orion, Name = "락온 보조", Icon = 7, Desc = "락온 거리와 락온 표적 피해",
                Cost = new[] { 100, 190 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "락온 거리 +30%", "락온 표적 피해 +10%" } },
            new UpgradeDef { Code = "OR_RADAR", Track = UpTrack.Orion, Name = "센서 확장", Icon = 6, Desc = "선외 활동 레이더 범위",
                Cost = new[] { 80, 160 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "선외 레이더 160m", "선외 레이더 200m" } },
            new UpgradeDef { Code = "OR_FORE", Track = UpTrack.Orion, Name = "위협 예측", Icon = 9, Desc = "다가오는 습격을 미리 알려 줌",
                Cost = new[] { 160 }, NeedCmd = new[] { 2 }, Effect = new[] { "다음 습격 예고 · 보스 60초 전 경고" } },
        };

        private static readonly Dictionary<string, int> levels = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { levels.Clear(); }

        public static void ResetAll() => levels.Clear();

        public static int Lv(string code) => levels.TryGetValue(code, out int v) ? v : 0;

        public static UpgradeDef Get(string code) => System.Array.Find(All, u => u.Code == code);

        public static IEnumerable<UpgradeDef> Track(UpTrack t)
        {
            foreach (UpgradeDef u in All) if (u.Track == t) yield return u;
        }

        // 다음 단계를 살 수 있나 (안 되면 이유)
        public static bool CanBuy(Station st, UpgradeDef u, out string why)
        {
            int lv = Lv(u.Code);
            why = null;
            if (lv >= u.Max) { why = "최고 단계"; return false; }
            if (st == null || st.Dead) { why = "정거장 없음"; return false; }
            if (st.CommandLevel < u.NeedCmd[lv]) { why = $"사령부 Lv{u.NeedCmd[lv]} 필요"; return false; }
            if (st.He3 < u.Cost[lv]) { why = $"He-3 {u.Cost[lv]} 필요"; return false; }
            return true;
        }

        public static bool Buy(Station st, UpgradeDef u)
        {
            if (!CanBuy(st, u, out _)) return false;
            int lv = Lv(u.Code);
            if (!st.SpendHe3(u.Cost[lv])) return false;
            levels[u.Code] = lv + 1;
            Sfx.Play("st.upgrade");
            Comms.Say($"{(u.Track == UpTrack.Suit ? "슈트" : "본 유닛")} 강화 완료: {u.Name} {lv + 1}단계. {u.Effect[lv]}.", CommsKind.Info, 4.5f);
            return true;
        }

        // 사령부 레벨 lv에서 새로 열리는 강화 (사령부 강화 설명)
        public static string UnlockText(int lv)
        {
            var names = new List<string>();
            foreach (UpgradeDef u in All)
                for (int i = 0; i < u.Max; i++)
                    if (u.NeedCmd[i] == lv) names.Add($"{u.Name} {i + 1}");
            return names.Count > 0 ? "강화 해금: " + string.Join(" · ", names) : "";
        }

        // ── 효과 ──
        public static float SuitArmorMul => 1f / (1f + 0.25f * Lv("SU_ARMOR"));
        public static float LifelineBonus => 12f * Lv("SU_LINE");
        public static float ThrustMul => 1f + 0.12f * Lv("SU_THRUST");
        public static float ReloadMul => 1f - 0.15f * Lv("SU_RELOAD");
        public static float SuitRegenMul => 1f + 0.5f * Lv("SU_MAINT");
        public static float RecallLockCut => 2f * Lv("SU_MAINT");
        public static bool WeakpointScan => Lv("OR_SCAN") >= 1;
        public static float WeakBonus => Lv("OR_SCAN") >= 2 ? 1.15f : 1f;
        public static float LockRangeMul => Lv("OR_LOCK") >= 1 ? 1.3f : 1f;
        public static float LockDamageMul => Lv("OR_LOCK") >= 2 ? 1.1f : 1f;
        public static float EvaRadar => Lv("OR_RADAR") >= 2 ? 200f : Lv("OR_RADAR") >= 1 ? 160f : 120f;
        public static bool Forecast => Lv("OR_FORE") >= 1;
    }
}
