using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v181 작전 별: 노드마다 셋 (완료 · 사령부 70% 위로 · 노드마다 다른 것) → 행성과 보스 작전이 별로 열림 · 저장소마다 따로 ──
    //  예전 기록이 있는 보스 작전은 완료한 것으로 침 · 시험용 '모두 열기' = 에디터와 시험 빌드에서만 (처음엔 켜짐: 먼저 다 해 보며 맞추기)
    public static class NodeStars
    {
        public const float CoreGoal = 0.7f;
        public static readonly string[] Planet = { "neptune", "jupiter", "saturn", "uranus", "pluto" };
        private static readonly int[] PlanetNeed = { 0, 3, 6, 10, 15 };
        private static readonly string[][] Ids =
        {
            new[] { "nep1", "nep2", "nep3", "triton" }, new[] { "jup1", "jup2", "jup3", "io" }, new[] { "sat1", "sat2", "sat3", "rings" },
            new[] { "ura1", "ura2", "ura3", "miranda" }, new[] { "plu1", "plu2", "plu3", "charon" },
        };

        public static string[] OfPlanet(int i) => Ids[i];
        public static string Key(string id) => "Stars." + id;
        public static int Get(string id)
        {
            return Bits(Save.GetInt(Key(id), 0), Save.GetInt(Save.BestKey(id), 0), id);
        }
        public static int Bits(int stars, int best, string id) => (stars & 1) == 0 && best >= (id == "triton" ? 400 : 1) ? stars | 1 : stars;   // 별이 없던 때의 기록 (트리톤 기록 = 버틴 시간)
        public static bool Done(string id) => (Get(id) & 1) != 0;
        public static int Count(int bits) => (bits & 1) + (bits >> 1 & 1) + (bits >> 2 & 1);
        public static int Total { get { int n = 0; foreach (string[] p in Ids) foreach (string id in p) n += Count(Get(id)); return n; } }
        public static int Max { get { int n = 0; foreach (string[] p in Ids) n += p.Length * 3; return n; } }

        // 시험용: 모두 열기
        public static bool CanOpenAll => Application.isEditor || Debug.isDebugBuild;
        public static bool OpenAll
        {
            get => CanOpenAll && PlayerPrefs.GetInt("pn.openAll", 1) == 1;
            set { PlayerPrefs.SetInt("pn.openAll", value ? 1 : 0); PlayerPrefs.Save(); Paints.ReloadSave(); }
        }

        public static int NeedOf(string planet) { int i = System.Array.IndexOf(Planet, planet); return i >= 0 ? PlanetNeed[i] : 0; }
        public static bool PlanetOpen(string planet)
        {
            if (OpenAll || Total >= NeedOf(planet)) return true;
            int i = System.Array.IndexOf(Planet, planet);
            return i >= 0 && System.Array.Exists(Ids[i], Done);   // 예전에 깬 곳은 그대로
        }
        // 보스 작전 = 그 행성의 작은 작전 둘을 끝낸 뒤
        public static string Block(string planet, string id)
        {
            if (!PlanetOpen(planet)) return $"별 {NeedOf(planet)}개가 모이면 열림";
            int i = System.Array.IndexOf(Planet, planet);
            if (i < 0 || OpenAll || Ids[i][Ids[i].Length - 1] != id || Done(id)) return null;
            int n = 0;
            for (int j = 0; j < Ids[i].Length - 1; j++) if (Done(Ids[i][j])) n++;
            return n >= 2 ? null : $"작은 작전을 {2 - n}개 더 끝내면 열림";
        }

        public static string Goal(StageDef d, int star)
        {
            if (star == 0) return "작전 완료";
            if (star == 1) return "사령부 70% 위";
            string t = $"{Mathf.FloorToInt(d.StarVal / 60f)}:{Mathf.FloorToInt(d.StarVal % 60f):00}";
            return d.Star == StarRule.Fast ? t + " 안에 완료" : d.Star == StarRule.Endless ? $"무한 모드 {t}" : d.Star == StarRule.Ship ? "모함 50% 위" : "잃은 모듈 없음";
        }

        // ── 이번 작전 ── 목표를 이룬 순간의 상태로 별을 정함 (그 뒤에 터진 것은 세지 않음)
        private static bool cleared;
        private static float core, time, ship;
        private static int lost;
        public static int LostNow { get; private set; }
        public static int Won { get; private set; }     // 이번에 받은 별 (비트)
        public static int Fresh { get; private set; }   // 그중 처음 받은 것
        public static bool First { get; private set; }  // 이 작전을 처음 끝냄

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Begin();
        public static void Begin() { cleared = false; core = time = ship = 0f; lost = LostNow = Won = Fresh = 0; First = false; Salvage.ResetCount(); ThreatLevel.Begin(); }
        public static void ModuleLost() { LostNow++; }
        public static void Mark(Station st, float elapsed)
        {
            if (cleared || st == null) return;
            cleared = true;
            core = st.Core != null ? st.Core.Hp01 : 0f;
            time = elapsed;
            lost = LostNow;
            ship = EscortShip.Now != null ? EscortShip.Now.Hp01 : 1f;
        }
        public static void Finish(float endless)
        {
            if (!cleared || Won != 0) return;
            StageDef d = Stages.Now;
            bool third = d.Star == StarRule.Fast ? time <= d.StarVal : d.Star == StarRule.Endless ? endless >= d.StarVal : d.Star == StarRule.Ship ? ship >= 0.5f : lost == 0;
            Won = 1 | (core >= CoreGoal ? 2 : 0) | (third ? 4 : 0);
            int old = Get(d.Id);
            Fresh = Won & ~old;
            First = (old & 1) == 0;
            Save.SetInt(Key(d.Id), old | Won);
            ThreatLevel.Finish(d.Id);   // v193
            Save.Flush();
        }
    }
}
