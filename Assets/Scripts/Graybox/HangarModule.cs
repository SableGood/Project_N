using UnityEngine;

namespace ProjectN
{
    // v054 격납고 + 주인공 기체 HERO01 (결합 상태 그대로 한 대)
    //  격납(충전) → 발진(바닥 유도등이 앞으로 흐르고 입구로 미끄러져 나감) → 호위(정거장 둘레 궤도를 기수 방향으로 날며 사거리 안 적을 쏨)
    //  → 에너지가 바닥나거나 '귀환'이면 입구 앞으로 와서 미끄러져 들어감 → 다시 충전
    //  - 에너지: 출격 60초 · 충전 20초. 자동 출격(기본 켜짐): 충전이 다 됐고 적이 150m 안에 있으면 나감
    //  - 사격: 적 먼저(없으면 트리톤 덩어리) · 초당 피해 = 격납고 Lv Stat (0.18초마다 좌우 번갈아)
    //  - 격납고가 잔해·동력 부족이면 돌아옴, 떨어져 나가면 기체도 터짐
    public class HangarModule : MonoBehaviour
    {
        public enum Mode { Docked, Launching, Escort, Returning, Landing }
        public const float SortieTime = 60f, RechargeTime = 20f, SlideTime = 2.8f, Speed = 24f, Turn = 75f, ShotGap = 0.18f, AutoRange = 150f;
        private static readonly Color Tracer = new Color(1f, 0.72f, 0.35f);
        private static Material guideHot;

        public Mode State { get; private set; } = Mode.Docked;
        public float Energy01 { get; private set; } = 1f;
        public bool AutoLaunch { get; set; } = true;
        public HeroShip Ship => ship;

        private StationSection sec;
        private ModuleFactory.HangarRig rig;
        private HeroShip ship;
        private Material guideDim;
        private float t, nextShot, bank;
        private int gun;
        private Vector3 heading, slideFrom;
        private Quaternion slideFromRot;
        private Debris target;
        private float nextScan;

        public void Init(StationSection s, ModuleFactory.HangarRig r)
        {
            sec = s; rig = r;
            if (guideHot == null) guideHot = GB.Unlit(new Color(1f, 0.8f, 0.4f));
            guideDim = rig.guide != null && rig.guide.Length > 0 ? rig.guide[0].sharedMaterial : null;
            ship = HeroShip.Spawn(rig.dock.position, rig.root.rotation, true);
        }

        public string StatusText => State switch
        {
            Mode.Docked => Energy01 >= 0.999f ? "격납 · 출격 준비 완료" : $"격납 · 충전 {Energy01 * 100f:0}%",
            Mode.Launching => "발진 중",
            Mode.Escort => $"호위 비행 · 에너지 {Energy01 * 100f:0}%",
            _ => "귀환 중",
        };

        public bool CanLaunch => ship != null && State == Mode.Docked && Energy01 > 0.25f && sec != null && sec.Operational;
        public void Launch() { if (CanLaunch) { State = Mode.Launching; t = 0f; Sfx.At("hero.launch", rig.root.TransformPoint(rig.mouth)); } }
        public void Recall() { if (State == Mode.Escort || State == Mode.Launching) State = Mode.Returning; }

        void Update()
        {
            if (sec == null || ship == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (sec.State == SectionState.Lost || sec.Station == null) { Explode(); return; }
            Station st = sec.Station;
            Vector3 fwd = rig.root.forward, mouth = rig.root.TransformPoint(rig.mouth);
            switch (State)
            {
                case Mode.Docked:
                    ship.transform.SetPositionAndRotation(rig.dock.position, rig.root.rotation);
                    if (sec.Operational) Energy01 = Mathf.Min(1f, Energy01 + dt / RechargeTime);
                    Guide(-1f);
                    if (AutoLaunch && Energy01 >= 0.999f && !st.Dead && ThreatNear(st)) Launch();
                    break;

                case Mode.Launching:
                {
                    t += dt / SlideTime;
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    Vector3 exit = mouth + fwd * 10f;
                    ship.transform.SetPositionAndRotation(Vector3.Lerp(rig.dock.position, exit, e * e), rig.root.rotation);
                    Guide(t);
                    if (t >= 1f) { State = Mode.Escort; heading = fwd; }
                    break;
                }

                case Mode.Escort:
                    Energy01 = Mathf.Max(0f, Energy01 - dt / SortieTime);
                    if (Energy01 <= 0f || !sec.Operational || st.Dead) { State = Mode.Returning; break; }
                    Fly(OrbitPoint(st), dt);
                    Shoot(st);
                    Guide(-1f);
                    break;

                case Mode.Returning:
                {
                    Vector3 approach = mouth + fwd * 26f;
                    Fly(approach, dt);
                    if ((ship.transform.position - approach).sqrMagnitude < 16f)
                    {
                        State = Mode.Landing;
                        t = 0f;
                        slideFrom = ship.transform.position;
                        slideFromRot = ship.transform.rotation;
                    }
                    break;
                }

                case Mode.Landing:
                {
                    t += dt / (SlideTime * 1.3f);
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    ship.transform.SetPositionAndRotation(Vector3.Lerp(slideFrom, rig.dock.position, e), Quaternion.Slerp(slideFromRot, rig.root.rotation, Mathf.Clamp01(t * 2f)));
                    Guide(1f - t);
                    if (t >= 1f) State = Mode.Docked;
                    break;
                }
            }
        }

        // 정거장 둘레 원 (반지름 = 정거장 크기 + 24m, 사령부보다 8m 위) 위에서 조금 앞선 점
        private Vector3 OrbitPoint(Station st)
        {
            Vector3 c = st.transform.position, p = ship.transform.position;
            Vector3 flat = p - c;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1e-3f) flat = rig.root.forward;
            float r = Mathf.Max(45f, st.Extent + 24f);
            Vector3 ahead = Quaternion.AngleAxis(30f, Vector3.up) * flat.normalized * r;
            return c + ahead + Vector3.up * 8f;
        }

        // 기수 방향으로만 날고 기수는 초당 Turn°까지 (적 요격기와 같은 방식) · 도는 쪽으로 기울임
        private void Fly(Vector3 goal, float dt)
        {
            Vector3 p = ship.transform.position;
            Vector3 want = goal - p;
            if (want.sqrMagnitude < 1e-3f) want = heading;
            if (heading.sqrMagnitude < 1e-4f) heading = ship.transform.forward;
            Vector3 before = heading;
            heading = Vector3.RotateTowards(heading, want.normalized, Turn * Mathf.Deg2Rad * dt, 0f).normalized;
            float yawRate = Vector3.SignedAngle(Vector3.ProjectOnPlane(before, Vector3.up), Vector3.ProjectOnPlane(heading, Vector3.up), Vector3.up) / dt;
            bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 0.6f, -40f, 40f), 1f - Mathf.Exp(-3f * dt));
            float spd = State == Mode.Returning ? Mathf.Lerp(8f, Speed, Mathf.Clamp01(want.magnitude / 40f)) : Speed;
            ship.transform.position = p + heading * spd * dt;
            ship.transform.rotation = Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
        }

        private void Shoot(Station st)
        {
            float now = Time.time;
            int lv = Mathf.Clamp(sec.Level, 1, ModuleDefs.MaxLevel) - 1;
            float range = sec.Def.Range[lv];
            if (now >= nextScan)
            {
                nextScan = now + 0.3f;
                target = null;
                float best = float.MaxValue;
                Vector3 p = ship.transform.position;
                foreach (Debris d in Debris.All)
                {
                    if (d == null || !d.Threat || d.Kind == TargetKind.Projectile) continue;
                    float dist = (d.transform.position - p).sqrMagnitude;
                    if (dist > range * range) continue;
                    float score = dist + (d.Kind == TargetKind.Enemy ? 0f : d.IsChunk ? 4000f : 1e5f);
                    if (score < best) { best = score; target = d; }
                }
            }
            if (target == null || !target.Threat || now < nextShot) return;
            nextShot = now + ShotGap;
            Transform s = ship.transform;
            Vector3 from = s.position + s.forward * 6f + s.right * (gun++ % 2 == 0 ? 1.6f : -1.6f);
            Vector3 to = target.transform.position + Random.insideUnitSphere * 0.4f;
            GrayboxFx.Line(from, to, Tracer, 0.18f, 0.07f);
            WeaponFx.HitSpark(to, to - from, 0.9f);
            Sfx.At("hero.fire", from);
            if (target.HitFrom(sec.Def.Stat[lv] * ShotGap, from, null)) { st.AddModuleKill(); target = null; }
        }

        private bool ThreatNear(Station st)
        {
            Vector3 c = st.transform.position;
            foreach (Debris d in Debris.All)
                if (d != null && d.Kind == TargetKind.Enemy && d.Threat && (d.transform.position - c).sqrMagnitude < AutoRange * AutoRange) return true;
            return false;
        }

        // 바닥 유도등: u < 0 꺼짐(어둡게) · 0~1 앞으로 흐름 (발진·회수)
        private void Guide(float u)
        {
            if (rig.guide == null || guideDim == null) return;
            int n = rig.guide.Length;   // v058 가운데 한 줄 (예전 두 줄)
            for (int i = 0; i < n; i++)
            {
                Renderer r = rig.guide[i];
                if (r == null) continue;
                float k = n > 1 ? i / (n - 1f) : 0f;
                bool hot = u >= 0f && (Mathf.Repeat(Time.time * 2f - k, 1f) < 0.35f || Mathf.Abs(k - u) < 0.12f);
                Material want = hot ? guideHot : guideDim;
                if (r.sharedMaterial != want) r.sharedMaterial = want;
            }
        }

        private void Explode()
        {
            if (ship == null) return;
            Vector3 p = ship.transform.position;
            GrayboxFx.Burst(p, 6f, new Color(1f, 0.7f, 0.4f));
            PixelFx.Play(PixelFx.Explosion, p, Vector3.zero, 0.16f, null, 1f, 1f, Color.white);
            Sfx.Explode(p, 12f);
            Destroy(ship.gameObject);
            ship = null;
        }

        void OnDestroy()
        {
            if (ship != null) Destroy(ship.gameObject);
        }
    }
}
