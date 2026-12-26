using UnityEngine;

namespace ProjectN
{
    // v109 싱글 보완 — 혼자서 정거장 운용 · 선외 활동 · 유인 포탑 · 함재기를 다 해야 하는 싱글 플레이를 위한 것
    //  - 전술 감속: 전술 뷰(탑승 콘솔 · 지휘 링크) 동안 게임 시간 Tuning.TacticalSlow (기본 75% · v132, 예전 50%) · 난이도와 무관 · 멀티에선 꺼짐
    //    Time.timeScale + fixedDeltaTime을 같이 맞춤 (물리 걸음이 실제 시간으로 같은 간격). 일시정지·컷씬(timeScale 0)은 건드리지 않음
    //    카메라 이동(OrbitCamera 탑승 · TetherPlayer 탑승 공전)은 실제 시간으로 움직여 감속 중에도 같은 빠르기
    //  - 지휘 링크(T) = OrbitCamera.StartLink · 유인 포탑 AI 사수 = MannedTurret · 함재기 AI 호위 = HangarModule.LinkAuto
    public static class SingleAssist
    {
        public static bool Multiplayer => Net.Shared;   // 세계를 함께 쓰는 멀티 (감속은 싱글만)
        public static float Scale { get; private set; } = 1f;   // 지금 감속 배율 (HUD)
        public static bool Slowing => Scale < 0.999f;
        private static float baseFixed = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Scale = 1f; }

        // GrayboxHUD.Update가 매 프레임 (게임 중 · 컷씬이 아닐 때)
        public static void Tick(OrbitCamera orbit, Station st, bool paused)
        {
            if (baseFixed <= 0f) baseFixed = Time.timeScale > 0f ? Time.fixedDeltaTime / Time.timeScale : 0.02f;
            if (paused || Time.timeScale <= 0f) return;   // 일시정지·컷씬은 그쪽이 시간을 쥠
            bool want = !Multiplayer && orbit != null && orbit.Boarded && st != null && !st.Dead && Tuning.TacticalSlow < 0.999f;
            float target = want ? Mathf.Clamp(Tuning.TacticalSlow, 0.1f, 1f) : 1f;
            Scale = Mathf.MoveTowards(Scale, target, Time.unscaledDeltaTime * 4f);   // 0.12초쯤에 걸쳐 바뀜
            Apply(Scale);
        }

        // 판이 끝나거나 씬을 떠날 때 (GrayboxHUD.OnDestroy · Restart)
        public static void Release()
        {
            if (Slowing && Time.timeScale > 0f) GameClock.Set(1f);
            Scale = 1f;
            if (baseFixed > 0f) Time.fixedDeltaTime = baseFixed;
        }

        private static void Apply(float s)
        {
            if (Mathf.Abs(Time.timeScale - s) > 1e-4f) GameClock.Set(s);
            if (baseFixed > 0f) Time.fixedDeltaTime = baseFixed * s;
        }
    }
}
