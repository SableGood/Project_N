using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v161 배틀크루저 3페이즈 (사용자 12-25: 패턴이 단조로움 → 페이즈를 나눔) ──
    //  1 원거리 견제 (체력 100~67%): 110m 둘레를 돌며 스윕 빔 · 부포 · 미사일 (예전 그대로 · 요격기 없음)
    //  2 요격기 사출 (67~33%): 캐터펄트에서 요격기 편대를 1초 간격으로 쏟아냄 · 7초마다 보충 · 포격은 조금 뜸하게
    //  3 상공 폭격 (33~0%): 반응로 노출 · 정거장 위를 가로질러 지나가며 미사일과 빔포를 쏟아부음 (Battlecruiser.Barrage.cs) → 멀리서 크게 돌아 다시 · 도는 동안 스윕 빔과 미사일
    //  - 넘어가는 4.5초는 피해를 안 받음 (체력이 경계에서 멈춤) · 쏟아지는 미사일은 쏘아 떨어뜨릴 수 있음 (방어 모듈의 일감)
    // ── v162 덩치 (사용자 12-25: 큰 덩치를 강조할 것이 없음) ──
    //  창문·항행등(모델) · 분사 불꽃 넷 · 배 밑 등 셋 (v172 훑는 원뿔 빛은 없앰) · 도는 동안 자세 제어 분사 · 머리 위에 오면 정거장이 어두워지고 화면이 낮게 울림
    public partial class EnemyBattlecruiser
    {
        public const float Phase2At = 0.67f, Phase3At = 0.33f, ShiftTime = 4.5f;
        public const float RunSpeed = 26f, RunTurn = 16f, RunFar = 230f, RunClear = 36f;   // 폭격 항로: 빠르기 · 도는 각속도 · 돌아서는 거리 · 정거장 꼭대기에서 배 밑까지 (v219 12 → 36m 쏟아지는 것이 보이게 · v220 배가 커져 멀리서 돎)
        public const float RunFrom = 90f, RunTo = -80f;   // 정거장 가운데가 배 가운데보다 이만큼 앞일 때 쏟기 시작해 이만큼 뒤일 때 멈춤 (배 반 길이 128m)
        private int phase = 1;
        private float shiftEnd = -1f;
        public int Phase => phase;
        public bool Shifting => Time.time < shiftEnd;
        public static readonly string[] PhaseNames = { "", "원거리 견제", "요격기 사출", "상공 폭격" };
        public string PhaseText => $"{phase}페이즈 {PhaseNames[phase]}";
        private float SweepGap => phase == 2 ? 20f : phase == 3 ? 12f : EnemyDefs.SweepEvery;

        // 체력은 경계에서 멈췄다가 다음 페이즈로 (한 번에 두 페이즈를 건너뛰지 않게)
        protected override float Soak(float dmg)
        {
            if (Shifting) return 0f;
            float floor = phase == 1 ? maxHp * Phase2At : phase == 2 ? maxHp * Phase3At : 0f;
            if (floor <= 0f || hp - dmg > floor) return dmg;
            NextPhase();
            return Mathf.Max(0f, hp - floor);
        }

        private void NextPhase()
        {
            phase++;
            NetWorld.SendEvent(this, EvPhase, phase);   // v182
            float now = Time.time;
            shiftEnd = now + ShiftTime;
            StopSweep();
            nextSweep = now + ShiftTime + (phase == 2 ? 9f : 5f);
            for (int k = 0; k < 2; k++) podLeft[k] = 0;
            for (int k = 0; k < 4; k++) secLeft[k] = 0;
            Color red = new Color(1f, 0.45f, 0.5f);
            Sfx.At("en.rail", Pos, 1f, 0.45f);
            Sfx.Play("alarm", 0.9f, 0.8f);
            Alerts.Push($"배틀크루저 {PhaseText}", red, 4f);
            if (phase == 2)
            {
                MaxFighters = Mathf.Min(9, MaxFighters + 3);
                nextLaunch = now + 1f;
                firstWaveDone = launching = false;
                refillAt = -1f;
                Comms.Say("적 모함이 요격기를 쏟아 냅니다. 대형 포탑이나 함재기로 요격기부터 정리하십시오.", CommsKind.Alert, 7f);
            }
            else
            {
                MaxFighters = 4;
                leg = Leg.Out;
                OpenReactor();
                Comms.Say("적 모함이 머리 위로 지나가며 미사일과 빔포를 쏟아붓습니다. 미사일은 쏘아 떨어뜨릴 수 있습니다. 반응로가 드러났습니다.", CommsKind.Alert, 8f);
            }
            // 선체 곳곳에서 김과 불꽃이 터져 나옴
            for (int i = 0; i < 9; i++)
            {
                Vector3 l = new Vector3(Random.Range(-0.8f, 0.8f) * model.extents.x * 0.7f, Random.value < 0.5f ? model.max.y * 0.05f : model.min.y * 0.6f, Mathf.Lerp(model.min.z, model.max.z, (i + 0.5f) / 9f));
                Vector3 p = transform.TransformPoint(l);
                FxPiece.BaseDelay = i * 0.14f;
                DotFx.Smoke(p, transform.up * Mathf.Sign(l.y + 1f) * 9f, 16f, new Color(0.82f, 0.84f, 0.88f), 0.8f, 2.4f);
                if (phase == 3) DotFx.Boom(p, 7f);
                FxPiece.BaseDelay = 0f;
            }
        }

        // ── 3페이즈 항로: Out 곧게 멀어짐 → Turn 정거장 쪽으로 크게 돎 → In 똑바로 위를 지나감 (폭격) ──
        private enum Leg { Out, Turn, In }
        private Leg leg = Leg.Out;
        private float topY, nextTop;
        public bool Bombing { get; private set; }
        public float BombIn { get; private set; } = -1f;   // 폭격 시작까지 (초 · 항로에 올랐을 때만)

        // 정거장 꼭대기 (정거장 가운데에서 위로)
        private float StationTop(Vector3 c)
        {
            if (Time.time < nextTop) return topY;
            nextTop = Time.time + 2f;
            topY = 8f;
            foreach (StationSection s in station.Sections) if (s != null && s.State != SectionState.Lost) topY = Mathf.Max(topY, s.WorldBounds.max.y - c.y);
            topY = Mathf.Min(topY, 40f);
            return topY;
        }

        private Vector3 RunThink(float dt)
        {
            if (Puppet) return NetRun();   // v182
            Vector3 c = station.transform.position, p = Pos, off = p - c, flat = Flat(off);
            float horiz = new Vector2(off.x, off.z).magnitude, now = Time.time;
            inRange = horiz < 300f && !Shifting;
            approaching = false;
            float dy = c.y + StationTop(c) + RunClear - model.min.y * Scale - p.y;
            Vector3 want = heading;
            Bombing = false;
            BombIn = -1f;
            switch (leg)
            {
                case Leg.Out:
                    if (horiz > RunFar && Vector3.Dot(heading, flat) > 0f) leg = Leg.Turn;
                    else if (horiz > 60f && Vector3.Dot(heading, flat) < 0.2f && Vector3.Dot(heading, flat) > -0.95f) want = Vector3.Slerp(heading, flat, 0.5f).normalized;   // 옆으로 돌던 중이면 먼저 바깥으로
                    break;
                case Leg.Turn:
                    want = Flat(c - p);
                    if (horiz > 150f && Vector3.Angle(heading, want) < 4f && Mathf.Abs(dy) < 14f)
                    {
                        leg = Leg.In;
                        Sfx.Play("alarm", 0.9f, 1.05f);
                        Alerts.Push("융단폭격 · 적 모함 머리 위", new Color(1f, 0.45f, 0.4f), 4f);
                    }
                    else if (horiz < 135f) leg = Leg.Out;
                    break;
                default:
                {
                    float ahead = Vector3.Dot(c - p, heading);   // 정거장 가운데가 배 기준 앞으로 몇 m
                    if (horiz > 60f && ahead > 0f) want = Flat(c - p);
                    float from = RunFrom, to = RunTo;
                    BombIn = ahead > from ? (ahead - from) / Mathf.Max(5f, flySpd) : 0f;
                    Bombing = ahead <= from && ahead >= to && !Stunned && !station.Dead;
                    if (Bombing) Barrage(c);   // v219
                    if (ahead < to - 25f) { leg = Leg.Out; nextPod[0] = Mathf.Min(nextPod[0], now + 1f); nextPod[1] = Mathf.Min(nextPod[1], now + 1.6f); }
                    break;
                }
            }
            Vector3 prev = heading;
            float engine = partHp[Engine] > 0f ? 1f : 0.7f;
            heading = Vector3.RotateTowards(heading, want, RunTurn * engine * Mathf.Deg2Rad * dt, 0f);
            heading.y = 0f;
            heading = heading.sqrMagnitude > 1e-6f ? heading.normalized : prev;
            flySpd = Mathf.MoveTowards(flySpd, RunSpeed * engine, 4.5f * dt);
            float yawRate = Vector3.SignedAngle(prev, heading, Vector3.up) / Mathf.Max(1e-4f, dt);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 0.7f, -11f, 11f), 1f - Mathf.Exp(-1.2f * dt));
            yawNow = yawRate;
            rb.MoveRotation(Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(0f, 0f, bank));
            if (inRange) Patterns();
            return heading * flySpd + Vector3.up * Mathf.Clamp(dy * 0.35f, -7f, 7f);
        }

        // ── 덩치 ──
        private readonly List<ShipFlame> jets = new List<ShipFlame>();
        private readonly List<Renderer> lamps = new List<Renderer>();
        private readonly List<Renderer> navs = new List<Renderer>();
        private float yawNow, nextRcs, shade;
        private static float sunBase = -1f;
        public static float Overhead { get; private set; }   // 0~1 배가 정거장 바로 위에 있는 정도 (어두워짐 · 울림 · 소리)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMassStatics() { sunBase = -1f; Overhead = 0f; }

        private void BuildMass()
        {
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "Nav_Glow") navs.Add(r);
            // 뒤 넓은 분사구 넷
            for (int s = -1; s <= 1; s += 2)
                for (int u = 0; u < 2; u++)
                    jets.Add(ShipFlame.Create(transform, new Vector3(s * 15.5f, u == 0 ? -2.8f : -8.2f, -56.6f), Vector3.back, 2.3f, 5f, 24f, new Color(1f, 0.62f, 0.3f), u == 0 && s == 1 ? 60f : 0f));
            // 배 밑 등 셋: 빛나는 점만 (v172 — 정거장을 훑던 원뿔 빛은 화면 절반을 흰 점으로 덮어서 없앰 · 사용자 12-26)
            float[] z = { 34f, 0f, -34f };
            for (int i = 0; i < 3; i++)
            {
                Renderer r = ShipFlame.Lamp(transform, new Vector3((i - 1) * 6f, -13.6f, z[i]), 2.4f, new Color(0.8f, 0.9f, 1f));
                r.enabled = false;
                lamps.Add(r);
            }
        }

        private void MassUpdate(float dt)
        {
            float now = Time.time;
            bool live = hp > 0f, engine = partHp[Engine] > 0f;
            // 항행등: 1.4초마다 짧게
            bool nav = Mathf.Repeat(now, 1.4f) < 0.22f || Mathf.Repeat(now, 1.4f) > 0.36f && Mathf.Repeat(now, 1.4f) < 0.5f;
            foreach (Renderer r in navs) if (r != null) r.enabled = nav;
            float thrust = !engine ? 0f : parked ? (Time.time < arriveUntil ? 0.9f : Moving ? 0.55f : 0.08f) : Mathf.Clamp01(0.25f + flySpd / RunSpeed * 0.75f);
            foreach (ShipFlame j in jets) j.Set(thrust);
            Vector3 c = station.transform.position;
            Vector3 l = transform.InverseTransformPoint(c);
            // 배 밑 등: 정거장 가까이 오면 켜짐
            bool lit = live && !parked && !incoming && (c - transform.position).sqrMagnitude < 240f * 240f && l.y < 0f;
            foreach (Renderer r in lamps) if (r != null) r.enabled = lit;
            // 도는 동안 뱃머리·꼬리 옆에서 자세 제어 분사
            if (live && !parked && Mathf.Abs(yawNow) > 2.5f && now >= nextRcs)
            {
                nextRcs = now + 0.3f;
                float s = Mathf.Sign(yawNow);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 q = new Vector3((k == 0 ? -s : s) * 22f, -6f, k == 0 ? 50f : -46f);
                    Vector3 dir = transform.right * Mathf.Sign(q.x);
                    DotFx.Smoke(transform.TransformPoint(q), dir * 16f + vel, 11f, new Color(0.86f, 0.88f, 0.92f), 0.75f, 1.1f);
                }
            }
            yawNow = Mathf.MoveTowards(yawNow, 0f, 6f * dt);
            // 정거장이 배 그늘에 듦
            float dx = Mathf.Max(0f, Mathf.Abs(l.x) - 18f) * Scale, dz = Mathf.Max(0f, Mathf.Abs(l.z) - 48f) * Scale;
            float over = live && !parked && l.y < 0f ? 1f - Mathf.Clamp01(new Vector2(dx, dz).magnitude / 40f) : 0f;
            shade = Mathf.MoveTowards(shade, over, dt * 0.7f);
            Overhead = shade;
            Shade(shade);
            if (shade > 0.05f) OrbitCamera.Main?.Rumble(shade);
        }

        private static void Shade(float k)
        {
            Light sun = RenderSettings.sun;
            if (sun == null) return;
            if (sunBase < 0f) { if (k <= 0f) return; sunBase = sun.intensity; }
            sun.intensity = sunBase * (1f - 0.55f * k);
        }

        private void EndMass()
        {
            Overhead = 0f;
            if (sunBase >= 0f) Shade(0f);
        }
        void OnDestroy() { EndMass(); }
    }
}
