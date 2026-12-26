using UnityEngine;

namespace ProjectN
{
    // ── v198 멀티 인원에 맞춘 적의 양 (사용자 12-26 승인: 2명 1.5배 · 3명 2배 · 4명 2.4배 · 5명 2.7배, 표는 8명까지 있음 · v200 방은 5명까지) ──
    //  양(Amount) = 수(More) × 체력(Hp). 먼저 수를 늘리고, 화면과 통신이 버거워지는 만큼만 체력으로 (사용자 12-25: 내구도는 낮추고 수를 늘리는 쪽)
    //   작은 적·데브리: 수를 양만큼 (1.5배를 넘는 몫은 절반만) · 나머지는 체력
    //   큰 적(제압정·수송선·포격함): 한 척이면 4명부터 두 척, 모자란 몫은 체력 · 보스: 수는 하나, 체력만 양의 70% (정거장 화력은 인원과 상관없으므로)
    //  쓰는 쪽: DebrisSpawner · Debris 뿐. 지금 작전에 함께 있는 사람을 그때그때 셈 → 누가 나가면 다음에 나오는 적부터 줄어듦
    //  싱글 · '저마다 따로' · 가상 동료 = 1명. 수치: csv_tuning.csv의 Crew2~Crew8 · CrewBoss
    public static class Crew
    {
        public static int Fake = 1;      // 시험 창: 혼자서 몇 명인 것처럼
        private static float unit;       // 지금 만드는 적 한 기의 체력 배수 (0 = 작은 적 기본)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Fake = 1; unit = 0f; }

        public static int N
        {
            get
            {
                if (!Net.Shared) return Net.Online ? 1 : Mathf.Clamp(Fake, 1, Net.MaxPlayers);
                int n = 0;
                NetSession s = NetSession.Now;
                if (s != null) foreach (NetPlayer p in s.Players) if (!p.Test && (p.Me || p.Away)) n++;
                return Mathf.Clamp(n, 1, Net.MaxPlayers);
            }
        }
        // ── v206 인원에 따라 넓어지는 정거장 (사용자 12-26) ── 떠날 때 정한 인원으로 고정 (도중에 누가 나가도 지은 자리는 그대로 · 모든 PC가 같은 자리)
        //  2명: 팔 한 칸 더 (자리 +12) · 작업 칸 +1 │ 3명: 대형 포탑 자리 하나 더 │ 4명: 팔 두 칸 더 (+24) · 작업 칸 +2 │ 5명: 대형 포탑 자리 둘 더
        //  사령부 동력과 추진기 추력도 한 사람마다 조금씩 (넓어진 만큼 지을 수 있게) — 수치: csv_tuning.csv의 CrewPower · CrewThrust
        public static int Start => !Net.Shared ? N : NetSession.Now != null ? NetSession.Now.CrewSize : 1;
        public static int Arms(int n) => n >= 4 ? 2 : n >= 2 ? 1 : 0;      // 팔마다 더 뻗는 칸
        public static int Guns(int n) => n >= 5 ? 2 : n >= 3 ? 1 : 0;      // 사령부 대각의 대형 포탑 자리
        public static int Jobs(int n) => n >= 4 ? 2 : n >= 2 ? 1 : 0;      // 함께 할 수 있는 공사
        public static string RoomText(int n, StageDef d)   // 대기실 · 작전 첫머리 (그 작전의 형태와 제약대로)
        {
            if (n < 2 || d == null) return "";
            if (d.No(Ban.Build)) return $"정거장 동력 +{Tuning.CrewPower * (n - 1) * 100f:0}%";
            string arms = d.No(Ban.Grow) ? "" : $"정거장 {(d.Form == StationForm.Line ? 5 : 3) + Arms(n)}칸 · ";
            return arms + $"대형 포탑 {(d.Form == StationForm.Guns ? 3 : 1) + Guns(n)} · 공사 +{Jobs(n)}";
        }

        public static float AmountOf(int n)
        {
            switch (n)
            {
                case 0: case 1: return 1f;
                case 2: return Tuning.Crew2; case 3: return Tuning.Crew3; case 4: return Tuning.Crew4; case 5: return Tuning.Crew5;
                case 6: return Tuning.Crew6; case 7: return Tuning.Crew7; default: return Tuning.Crew8;
            }
        }
        public static float Amount => AmountOf(N);
        public static float More { get { float a = Amount; return a <= 1.5f ? a : 1.5f + (a - 1.5f) * 0.5f; } }
        public static float Hp => Amount / More;
        public static float Boss => 1f + (Amount - 1f) * Tuning.CrewBoss;

        // n기로 짜인 한 묶음 → 실제 수 · 한 기의 체력 배수 (수 × 체력 = n × 양)
        public static int Count(int n, bool big, out float hp)
        {
            hp = 1f;
            float a = Amount;
            if (n <= 0 || a <= 1f) return n;
            int c = Mathf.Max(n, big ? Mathf.FloorToInt(n * a * 0.7f + 0.5f) : Mathf.FloorToInt(n * More + 0.5f));
            hp = n * a / c;
            return c;
        }
        public static int Count(int n, bool big = false) => Count(n, big, out _);

        // using (Crew.With(hp)) { 적 만들기 } — 그 안에서 만든 적만 이 체력 배수
        public static float Unit => unit > 0f ? unit : Hp;
        public static Scope With(float hp) { var s = new Scope(unit); unit = hp; return s; }
        public readonly struct Scope : System.IDisposable { private readonly float was; public Scope(float w) { was = w; } public void Dispose() { unit = was; } }
    }
}
