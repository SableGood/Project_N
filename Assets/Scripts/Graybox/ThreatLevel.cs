using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v193 위협 단계: 이미 끝낸 작전을 더 어려운 규칙으로 다시 · 모함으로 가져가는 He-3이 늘어남 ──
    //  단계가 오르면 규칙이 하나씩 더해짐 (앞 단계 것도 그대로) · 그 단계를 끝내야 다음 단계가 열림 · 작전마다 따로 기록 ("Threat.작전")
    //  멀티: 방장이 고른 단계로 모두 (출격 묶음에 같이) · 끝내면 저마다 자기 기록에
    //  쓰는 쪽: DebrisSpawner (체력 · 피해 · 예고 · 수) · Station (비용) · GameFlow.Deposit (보상) — 이 배수만 곱하고 단계 숫자를 직접 보지 말 것
    public static class ThreatLevel
    {
        public const int Max = 5;
        public static readonly string[] Rule = { "", "적과 데브리 체력 +20%", "습격 예고 시간 절반", "작은 적과 데브리 +30%", "건설 · 강화 비용 +20%", "적 피해 +35% · 체력 더" };
        public static readonly string[] Name = { "보통", "장갑 보강", "기습", "증원", "보급난", "정예 부대" };
        private static readonly float[] GainMul = { 1f, 1.2f, 1.4f, 1.7f, 2f, 2.5f };

        private static int now;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { now = 0; want.Clear(); Raised = 0; }

        public static int Now => GameFlow.InMenu ? 0 : now;
        public static float Hp => Now >= 5 ? 1.44f : Now >= 1 ? 1.2f : 1f;
        public static float Dmg => Now >= 5 ? 1.35f : 1f;
        public static float Warn => Now >= 2 ? 0.5f : 1f;
        public static float More => Now >= 3 ? 1.3f : 1f;
        public static float Cost => Now >= 4 ? 1.2f : 1f;
        public static float Gain(int level) => GainMul[Mathf.Clamp(level, 0, Max)];

        // ── 기록 · 고르기 ──
        public static string Key(string id) => "Threat." + id;
        public static int Best(string id) => Mathf.Clamp(Save.GetInt(Key(id), 0), 0, Max);
        public static int Open(string id) => NodeStars.OpenAll ? Max : NodeStars.Done(id) ? Mathf.Min(Max, Best(id) + 1) : 0;   // 고를 수 있는 가장 높은 단계
        private static readonly Dictionary<string, int> want = new Dictionary<string, int>();
        public static int Want(string id) => want.TryGetValue(id, out int v) ? Mathf.Clamp(v, 0, Open(id)) : 0;
        public static void Pick(string id, int level) { want[id] = Mathf.Clamp(level, 0, Open(id)); }
        public static void Set(int level) { now = Mathf.Clamp(level, 0, Max); Raised = 0; }   // 출격할 때

        // 작은 적의 수 (큰 적은 그대로 두고 둘 이상일 때만 하나 더)
        public static int Count(int n, bool big) => More <= 1f || n <= 0 ? n : big ? n >= 2 ? n + 1 : n : Mathf.CeilToInt(n * More);

        public static int Raised { get; private set; }   // 이번에 새로 끝낸 단계 (결과 화면)
        public static void Begin() { Raised = 0; }       // 판이 새로 시작할 때 (같은 작전을 다시 할 때도)
        public static void Finish(string id)
        {
            if (Now <= Best(id)) return;
            Raised = Now;
            Save.SetInt(Key(id), Now);
            Save.Flush();
        }
        public static int Total { get { int n = 0; foreach (StageDef d in Stages.All) n += Best(d.Id); return n; } }
        public static int Highest { get { int n = 0; foreach (StageDef d in Stages.All) n = Mathf.Max(n, Best(d.Id)); return n; } }
    }
}
