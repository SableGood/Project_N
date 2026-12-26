using UnityEngine;

namespace ProjectN
{
    // ── v163 OR-10N 맡기기 (사용자 12-25: 어려울 때 수리 말고는 뭔가 하기 껄끄러움 · 직접 쏘는 것보다 수리가 효율이 좋음 → 유저가 고르게) ──
    //  O 키 = 둘 중 하나를 OR-10N에게: 어느 화면(콘솔 · 선외 · 사수석 · 조종)에서나
    //   수리 담당: 가장 급한 모듈을 저절로 수리 (초당 22 · 정비형·수리 숙련 배율 같이 받음) → 나는 쏘거나 날면 됨
    //   화력 담당: 요격 모듈 연사 +20% · 대형 포탑 AI 화력 50 → 80% → 나는 수리·건설을 맡으면 됨
    public static class OrionDuty
    {
        public enum Kind { Repair, Fire }
        public static Kind Now { get; private set; } = Kind.Repair;
        public static float ChangedAt { get; private set; } = -99f;
        public static StationSection Target { get; private set; }
        public static bool Working { get; private set; }
        public static Vector3 Point { get; private set; }
        public static float FireMul(StationSection m) => Now == Kind.Fire && m != null && m.Type == ModuleType.Interceptor ? Tuning.OrionFireMul : 1f;   // v187 지휘 헬멧은 InterceptorFire에서 따로 곱함
        public static float TurretAi => Now == Kind.Fire ? Mathf.Max(Tuning.TurretAiMul, Tuning.OrionTurretAi) : Tuning.TurretAiMul;
        public static string Label => Now == Kind.Repair ? "수리" : "화력";
        private static float nextPick, holdUntil, nextFx;
        private static LineRenderer beam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Reset(); }
        public static void Reset() { Now = Kind.Repair; ChangedAt = -99f; Target = null; Working = false; beam = null; nextPick = holdUntil = 0f; }

        public static void Toggle()
        {
            Now = Now == Kind.Repair ? Kind.Fire : Kind.Repair;
            ChangedAt = Time.unscaledTime;
            Target = null;
            Sfx.Play("ui.select", 1f, Now == Kind.Repair ? 0.95f : 1.15f);
            Comms.Say(Now == Kind.Repair ? "수리를 맡겠습니다. 사격은 소유주에게 넘깁니다." : "화력을 맡겠습니다. 수리는 소유주에게 넘깁니다.", CommsKind.Info, 3.5f);
        }

        public static void Tick(Station st, TetherPlayer pl)
        {
            Working = false;
            if (st == null || st.Dead || GrayboxHUD.Frozen || Cine.Active || GameFlow.InMenu) { if (beam != null) beam.enabled = false; return; }
            if (!GrayboxHUD.Paused && GB.Pressed(UnityEngine.InputSystem.Key.O)) Toggle();
            if (Now == Kind.Repair) using (NetWorld.Me()) Repair(st, pl);
            if (beam != null) beam.enabled = Working;
        }

        private static void Repair(Station st, TetherPlayer pl)
        {
            float now = Time.time;
            StationSection mine = pl != null && pl.Repairing ? pl.RepairTarget : null;   // 사람이 고치는 곳은 겹치지 않게
            if (Target == null || !Target.Damaged || Target.State == SectionState.Lost || Target == mine || now >= nextPick && now >= holdUntil)
            {
                nextPick = now + 0.4f;
                StationSection best = null;
                float bs = float.MaxValue;
                foreach (StationSection s in st.Sections)
                {
                    if (s == null || s == mine || s.State == SectionState.Lost || !s.Damaged) continue;
                    // 작을수록 급함: 사령부 · 추진기 · 부서진 것 먼저
                    float score = s.Hp01 - (s.IsHub ? 0.45f : s.Type == ModuleType.Thruster ? 0.2f : 0f) - (s.State == SectionState.Wrecked ? 0.15f : 0f);
                    if (s == Target) score -= 0.12f;
                    if (score < bs) { bs = score; best = s; }
                }
                if (best != Target) { Target = best; holdUntil = now + 1.5f; if (best != null) Point = Hit(st, best); }
            }
            if (Target == null || !Target.Repair(Tuning.OrionRepair * Upgrades.RepairMul * Time.deltaTime)) return;
            Working = true;
            if (beam == null)
            {
                beam = new GameObject("OrionBeam").AddComponent<LineRenderer>();
                beam.useWorldSpace = true;
                beam.positionCount = 2;
                beam.startWidth = 0.07f;
                beam.endWidth = 0.13f;
                BeamTex.Apply(beam, BeamTex.Style.Beam, new Color(0.5f, 0.95f, 1f), 1.2f, 3f);
                beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                beam.receiveShadows = false;
                beam.gameObject.AddComponent<MinLine>();
            }
            Vector3 q = Point + Random.insideUnitSphere * 0.12f;
            beam.SetPosition(0, Origin(st));
            beam.SetPosition(1, q);
            if (now >= nextFx) { nextFx = now + 0.18f; DotFx.Spark(q, Origin(st) - q, 0.5f, new Color(0.55f, 0.95f, 1f), 2); }
        }

        private static Vector3 Origin(Station st) => st.Command != null ? st.Command.Center + st.transform.up * 4.9f : st.transform.position;
        private static Vector3 Hit(Station st, StationSection s)
        {
            Vector3 o = Origin(st), d = s.Center - o;
            foreach (RaycastHit h in Physics.RaycastAll(o, d.normalized, d.magnitude + 4f, GB.StationMask, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<StationSection>() == s) return h.point;
            return s.WorldBounds.ClosestPoint(o);
        }
    }

    // 화면: 레이더 밑 한 줄 — [O] OR-10N 수리 · (바꾼 뒤 4초는 하는 일을 같이 적음)
    public partial class GrayboxHUD
    {
        private void DrawDuty(float x, float y)
        {
            if (Event.current.type != EventType.Repaint || station == null || station.Dead) return;
            bool fix = OrionDuty.Now == OrionDuty.Kind.Repair, fresh = Time.unscaledTime - OrionDuty.ChangedAt < 4f;
            KeyCap(x, y, "O", true);
            float w = T(x + 15f, y, "OR-10N " + OrionDuty.Label, p9, fresh ? Act : Ivory);
            string s = fix ? OrionDuty.Working && OrionDuty.Target != null ? ModuleName(OrionDuty.Target) : "" : "연사 +20%";
            if (s.Length > 0) T(x + 15f + w + 5f, y + 1f, s, p7, Soft);
        }
    }
}
