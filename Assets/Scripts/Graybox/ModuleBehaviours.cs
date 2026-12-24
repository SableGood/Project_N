using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 요격·방어 모듈 장치 (테크 트리 단계에 따라 모양·동작이 바뀜. 수치는 StationSection.Node)
    //  - 요격: Project_D 포탑 모델·강화 부품·발사 연출 (TurretArt · InterceptorFire · WeaponFx)
    //  - 방어 사격형(근접 방어·레이저·미사일): 사거리 안에서 정거장으로 다가오는 데브리를 골라 돌려 쏨
    //    머리는 좌우(pivot), 포신은 위아래(elev). 정거장에 가리면 안 쏨
    //  - 장형(감속장·시간 왜곡·전기장): 범위 안 데브리를 느리게 (전기장은 3초마다 번개)
    //  - 지원형(방어막·탄막 소거·연사 지원): 범위 안 모듈 보호·연사 (계산은 Station.DamageTakenMul / RateMul)
    public partial class TurretModule : MonoBehaviour   // 요격(Project_D 포탑) 사격은 InterceptorFire.cs
    {
        private StationSection sec;
        private Vector3 mount, mountUp, restFwd;
        private Transform device, pivot, elev, muzzle, spinner;
        private Color tracer, fieldCol;
        private float tracerWidth;
        private readonly Debris[] targets = new Debris[2];
        private float nextFire, nextScan, nextPulse;
        private static readonly List<Debris> tmp = new List<Debris>();

        public void Init(StationSection s, Vector3 mountPos, Vector3 up, Vector3 rest)
        {
            sec = s; mount = mountPos; mountUp = up; restFwd = rest;
        }

        // 테크 트리 아이콘용 (v019): 그 노드의 장치 모양만 parent 아래 만듦 (동작 없음, TechIcons가 찍고 지움)
        public static void BuildPreview(TechNode n, Transform parent)
        {
            var go = new GameObject("Preview_" + n.Code);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TurretModule>();
            tm.enabled = false;
            tm.mount = Vector3.zero;
            tm.mountUp = Vector3.up;
            tm.restFwd = Vector3.forward;
            tm.device = new GameObject("Device").transform;
            tm.device.SetParent(go.transform, false);
            switch (n.Device)
            {
                case DeviceKind.Rifle: tm.BuildPd(n); break;
                case DeviceKind.Gun: tm.BuildGun(n.Variant); break;
                default: tm.BuildEmitter(n); break;
            }
        }

        // 지금 노드에 맞는 장치를 새로 만듦 (처음·업그레이드). 뒤에 StationSection.RefreshParts가 부품을 다시 읽음
        public void Rebuild()
        {
            if (device != null) { device.SetParent(null, true); Destroy(device.gameObject); }
            pivot = elev = muzzle = spinner = null;
            rig = null;
            targets[0] = targets[1] = null;
            TechNode n = sec.Node;
            device = new GameObject("Device").transform;
            device.SetParent(transform, false);
            device.localPosition = mount;
            device.localRotation = Quaternion.LookRotation(restFwd, mountUp);
            if (n == null) return;
            switch (n.Device)
            {
                case DeviceKind.Rifle: BuildPd(n); break;
                case DeviceKind.Gun: BuildGun(n.Variant); break;
                default: BuildEmitter(n); break;
            }
        }

        // 방어 사격형: 팔각 받침 위 근접 방어 기관포. 1 레이저 · 2 요격 미사일
        private void BuildGun(int variant)
        {
            Pedestal();
            pivot = ModuleFactory.Point(device, "Pivot", new Vector3(0f, 1.0f, 0f));
            GB.Prim(PrimitiveType.Cube, "Mount", pivot, Vector3.zero, new Vector3(0.7f, 0.7f, 0.7f), Hull.Mat(Hull.Skin.PanelHatch), default, false);
            elev = ModuleFactory.Point(pivot, "Elev", Vector3.zero);
            if (variant == 2)
            {
                GB.Prim(PrimitiveType.Cube, "Launcher", elev, new Vector3(0f, 0.15f, 0.2f), new Vector3(1.1f, 0.7f, 1.0f), Hull.Mat(Hull.Skin.Locker), default, false);
                GB.Prim(PrimitiveType.Cube, "Cells", elev, new Vector3(0f, 0.15f, 0.71f), new Vector3(0.9f, 0.5f, 0.04f), Hull.Mat(Hull.Skin.PanelJunction), default, false);
                muzzle = ModuleFactory.Point(elev, "Muzzle", new Vector3(0f, 0.15f, 0.8f));
                tracer = new Color(1f, 0.6f, 0.25f);
                tracerWidth = 0.08f;
            }
            else if (variant == 1)
            {
                GB.Prim(PrimitiveType.Cube, "Emitter", elev, new Vector3(0f, 0f, 0.8f), new Vector3(0.3f, 0.3f, 1.2f), Hull.Mat(Hull.Skin.PanelXbrace), default, false);
                GB.Prim(PrimitiveType.Cube, "Lens", elev, new Vector3(0f, 0f, 1.45f), new Vector3(0.36f, 0.36f, 0.12f), GB.Unlit(new Color(0.55f, 0.92f, 1f)), default, false);
                muzzle = ModuleFactory.Point(elev, "Muzzle", new Vector3(0f, 0f, 1.55f));
                tracer = new Color(0.5f, 0.92f, 1f);
                tracerWidth = 0.07f;
            }
            else
            {
                GB.Prim(PrimitiveType.Cube, "Gatling", elev, new Vector3(0f, 0f, 0.9f), new Vector3(0.4f, 0.4f, 1.3f), Hull.Mat(Hull.Skin.ExtTruss), default, false);
                muzzle = ModuleFactory.Point(elev, "Muzzle", new Vector3(0f, 0f, 1.6f));
                tracer = new Color(1f, 1f, 0.85f);
                tracerWidth = 0.06f;
            }
        }

        // 장형·지원형: 받침 + 돌아가는 안테나 + 빛나는 발산기 (색으로 갈래 구분)
        private void BuildEmitter(TechNode n)
        {
            fieldCol = n.Gimmick == Gimmick.SlowField ? new Color(0.45f, 0.85f, 1f)
                : n.Gimmick == Gimmick.ShockField ? new Color(0.75f, 0.6f, 1f)
                : n.Gimmick == Gimmick.RateAura ? new Color(1f, 0.7f, 0.3f)
                : new Color(0.55f, 1f, 0.65f);   // 방어막·탄막 소거
            Pedestal();
            bool aura = n.Device == DeviceKind.Aura;
            GB.Prim(PrimitiveType.Cube, "Mast", device, new Vector3(0f, 1.2f, 0f), new Vector3(0.35f, aura ? 1.4f : 1.0f, 0.35f), Hull.Mat(Hull.Skin.PanelXbrace), default, false);
            spinner = ModuleFactory.Point(device, "Spinner", new Vector3(0f, aura ? 1.9f : 1.6f, 0f));
            int arms = aura ? 4 : 3;
            for (int i = 0; i < arms; i++)
            {
                Quaternion q = Quaternion.Euler(0f, i * 360f / arms, 0f);
                var arm = GB.Prim(PrimitiveType.Cube, "Arm", spinner, q * new Vector3(0f, 0f, 0.55f), new Vector3(0.14f, 0.14f, 1.1f), Hull.Mat(Hull.Skin.ExtTruss), q.eulerAngles, false);
                GB.Prim(PrimitiveType.Cube, "Fin", spinner, q * new Vector3(0f, aura ? 0f : 0.3f, 1.05f), new Vector3(0.3f, aura ? 0.3f : 0.8f, 0.1f), Hull.Mat(Hull.Skin.PanelHatch), q.eulerAngles, false);
            }
            GB.Prim(PrimitiveType.Cube, "Core", spinner, new Vector3(0f, 0.2f, 0f), Vector3.one * 0.4f, GB.Unlit(fieldCol), new Vector3(45f, 0f, 45f), false);
        }

        private void Pedestal()
        {
            var dm = new Material[10];
            for (int i = 0; i < 8; i++) dm[i] = Hull.Mat(Hull.Skin.PanelLouver);
            dm[8] = dm[9] = Hull.Mat(Hull.Skin.PanelJunction);
            Hull.Body("Pedestal", device, new Vector3(0f, 0.35f, 0f), Quaternion.identity, PrismSpec.Make(8, 0.9f, 0.7f), dm, false);
        }

        void Update()
        {
            Station st = sec != null ? sec.Station : null;
            if (st == null || sec.Node == null || device == null) return;
            if (st.Dead || !sec.Operational) { targets[0] = targets[1] = null; return; }
            TechNode n = sec.Node;
            if (spinner != null) spinner.Rotate(0f, 60f * Time.deltaTime, 0f, Space.Self);
            if (rig != null) { UpdatePd(n, st); return; }
            if (pivot == null) { Emit(n, st); return; }

            int count = n.Gimmick == Gimmick.Multi || (n.Type == ModuleType.Defense && n.V3 >= 2f) ? 2 : 1;   // v131 방어 4단계 다중 레이저·다탄두 = 둘
            if (Time.time >= nextScan || !Valid(targets[0], n.Range, st))
            {
                nextScan = Time.time + 0.2f;
                FindTargets(n, st, count);
            }
            Debris aim = targets[0];
            Quaternion yawWant = device.rotation, pitchWant = Quaternion.identity;
            if (aim != null)
            {
                Vector3 to = aim.transform.position - elev.position;
                Vector3 flat = Vector3.ProjectOnPlane(to, mountUp);
                if (flat.sqrMagnitude > 1e-4f) yawWant = Quaternion.LookRotation(flat, mountUp);
                else yawWant = pivot.rotation;
                float pitch = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(to, mountUp), flat.magnitude) * Mathf.Rad2Deg, -15f, 88f);
                pitchWant = Quaternion.Euler(-pitch, 0f, 0f);
            }
            float spd = (aim != null ? 540f : 90f) * Time.deltaTime;
            pivot.rotation = Quaternion.RotateTowards(pivot.rotation, yawWant, spd);
            elev.localRotation = Quaternion.RotateTowards(elev.localRotation, pitchWant, spd);
            if (aim == null || Time.time < nextFire) return;
            if (Vector3.Angle(elev.forward, aim.transform.position - elev.position) > 6f) return;

            nextFire = Time.time + 1f / Mathf.Max(0.05f, n.Rate * st.RateMul(sec));
            Debris second = targets[1];
            Shoot(aim, n, st);
            if (count > 1 && second != null && second != aim) Shoot(second, n, st);   // 개틀링: 두 번째 표적도 같이
        }

        private void Shoot(Debris d, TechNode n, Station st)
        {
            if (d == null) return;
            Vector3 from = muzzle.position, to = d.transform.position;
            switch (n.Gimmick)
            {
                case Gimmick.Missile:
                    Missile.Launch(from, d, n.Damage, n.V1, n.V2, st);
                    return;
                case Gimmick.Pierce:
                {
                    // 레일건: 사거리 끝까지 일직선 위 데브리를 모두 관통
                    Vector3 dir = (to - from).normalized;
                    GrayboxFx.Line(from, from + dir * n.Range, tracer, tracerWidth * 1.5f, 0.12f);
                    tmp.Clear();
                    tmp.AddRange(Debris.All);
                    foreach (Debris o in tmp)
                    {
                        if (o == null || o.Kind == TargetKind.Enemy) continue;   // 방어 모듈은 적 본체를 안 맞힘
                        Vector3 rel = o.transform.position - from;
                        float along = Vector3.Dot(rel, dir);
                        float rad = o.Size * 0.6f + 0.4f;
                        if (o != d && (along < 0f || along > n.Range || (rel - dir * along).sqrMagnitude > rad * rad)) continue;
                        if (o.Hit(n.Damage)) { st.AddModuleKill(); Forget(o); }
                    }
                    return;
                }
            }
            bool execute = n.Gimmick == Gimmick.Execute && d.Hp01 <= n.V1;
            GrayboxFx.Line(from, to, execute ? new Color(1f, 0.3f, 0.25f) : tracer, tracerWidth, n.Gimmick == Gimmick.Laser ? 0.08f : 0.05f);
            if (d.Hit(execute ? 1e6f : n.Damage)) { st.AddModuleKill(); Forget(d); }
            if (n.Gimmick == Gimmick.Splash) Blast(to, n.V1, n.Damage * n.V2, d, st);
        }

        // 폭발: 반경 안 데브리에 피해 (skip은 이미 맞은 것)
        //  v106 hitEnemies = 적 함선도 맞음 (함재기 무장 · 크루즈 미사일). 정거장 포탑 폭발은 예전처럼 데브리·적 탄만
        public static void Blast(Vector3 at, float radius, float dmg, Debris skip, Station st, bool hitEnemies = false, bool cubes = true)
        {
            if (cubes) GrayboxFx.Burst(at, radius * 0.4f, new Color(1f, 0.6f, 0.2f));   // v110 유인 포탑 폭발은 3D 폭발이 대신 (cubes = false)
            tmp.Clear();
            tmp.AddRange(Debris.All);
            foreach (Debris o in tmp)
            {
                if (o == null || o == skip || !o.Alive || (o.Kind == TargetKind.Enemy && !hitEnemies)) continue;
                float rr = radius + (o.Kind == TargetKind.Enemy ? o.Size * 0.5f : 0f);   // 큰 적 = 몸 가장자리까지
                if ((o.transform.position - at).sqrMagnitude > rr * rr) continue;
                if (o.Kind == TargetKind.Enemy ? o.HitFrom(dmg, at, null) : o.Hit(dmg)) st.AddModuleKill();
            }
        }

        private void Forget(Debris d)
        {
            if (targets[0] == d) targets[0] = null;
            if (targets[1] == d) targets[1] = null;
        }

        // 장형·지원형 동작 + 1.6초마다 범위 고리
        private void Emit(TechNode n, Station st)
        {
            Vector3 c = spinner != null ? spinner.position : device.position;
            float r2 = n.Range * n.Range;
            switch (n.Gimmick)
            {
                case Gimmick.SlowField:
                case Gimmick.ShockField:
                    foreach (Debris d in Debris.All)
                        if (d != null && d.Kind != TargetKind.Enemy && (d.transform.position - c).sqrMagnitude <= r2) d.Slow(n.V1);
                    if (n.Gimmick == Gimmick.ShockField && Time.time >= nextFire)
                    {
                        nextFire = Time.time + (n.V3 > 0f ? n.V3 : 3f);   // v131 뇌격장 2초
                        tmp.Clear();
                        tmp.AddRange(Debris.All);
                        foreach (Debris d in tmp)
                        {
                            if (d == null || d.Kind == TargetKind.Enemy || (d.transform.position - c).sqrMagnitude > r2) continue;
                            GrayboxFx.Zap(c, d.transform.position, fieldCol, 0.1f, 0.15f);
                            if (d.Hit(d.Kind == TargetKind.Projectile ? 1e6f : n.V2)) st.AddModuleKill();   // 적 투사체는 터뜨림
                        }
                    }
                    break;
                case Gimmick.Bubble:
                    if (Time.time >= nextFire)
                    {
                        // 가까이 다가온 작은 데브리 하나를 지움 (트리톤 덩어리는 못 지움)
                        Debris best = null;
                        float bd = r2;
                        foreach (Debris d in Debris.All)
                        {
                            if (d == null || d.IsChunk || d.Kind == TargetKind.Enemy || !d.Threat) continue;   // 작은 데브리·적 투사체(PR01·PR02)
                            float dd = (d.transform.position - c).sqrMagnitude;
                            if (dd < bd) { bd = dd; best = d; }
                        }
                        if (best != null)
                        {
                            nextFire = Time.time + n.V2;
                            GrayboxFx.Line(c, best.transform.position, fieldCol, 0.1f, 0.1f);
                            if (best.Hit(1e6f)) st.AddModuleKill();
                        }
                    }
                    break;
            }
            if (Time.time >= nextPulse)
            {
                nextPulse = Time.time + 1.6f;
                GrayboxFx.Ring(c, mountUp, n.Range, fieldCol, 0.12f, 0.3f);
            }
        }

        private bool Valid(Debris d, float range, Station st) => InRange(d, range) && Clear(d);

        // 싼 검사 (종류·위협·사거리) / 비싼 검사 (정거장에 가렸나)
        private bool InRange(Debris d, float range)
        {
            if (d == null) return false;
            if (d.Kind == TargetKind.Enemy || !d.Threat) return false;   // 방어 = 데브리·적 투사체만
            return (d.transform.position - pivot.position).sqrMagnitude <= range * range;
        }

        private bool Clear(Debris d) => !Physics.Linecast(pivot.position, d.transform.position, GB.StationMask, QueryTriggerInteraction.Ignore);

        // 정거장에 가까운 것 먼저 (저격·미사일은 트리톤 덩어리 먼저). count가 2면 두 번째 표적도
        private void FindTargets(TechNode n, Station st, int count)
        {
            targets[0] = targets[1] = null;
            float s0 = float.MaxValue, s1 = float.MaxValue;
            Vector3 c = st.transform.position;
            foreach (Debris d in Debris.All)
            {
                if (!InRange(d, n.Range)) continue;
                float score = (d.transform.position - c).magnitude - (n.ChunksFirst && d.IsChunk ? 1000f : 0f) - (d.Kind == TargetKind.Projectile ? 2000f : 0f);   // 적 미사일(PR02) 최우선
                if (score >= (count < 2 ? s0 : s1) || !Clear(d)) continue;   // v040 필요한 자리(1~2) 안에 못 들면 가림 검사(Linecast)도 안 함
                if (score < s0) { targets[1] = targets[0]; s1 = s0; targets[0] = d; s0 = score; }
                else if (score < s1) { targets[1] = d; s1 = score; }
            }
            if (count < 2) targets[1] = null;
        }
    }

    // 요격 미사일: 표적을 따라가 닿으면 터짐 (반경 피해). 표적이 먼저 없어지면 마지막 자리에서 터짐
    //  v059 OnHit = 맞힌 뒤 알림 (유인 포탑 명중 표시·소리)
    //  v060 Rocket: 유도 없는 로켓 (유인 미사일 포탑 우클릭) — 쏜 방향으로 곧게 날다 위협 3m(+크기) 옆이나 정거장에 닿으면 터짐
    public class Missile : MonoBehaviour
    {
        private Debris target;
        private Vector3 lastPos, vel;
        private float dmg, radius, splash, life = 4f;
        private Station st;
        public System.Action<Debris, bool> OnHit;
        public bool HitEnemies;   // v106 함재기 미사일·어뢰: 폭발이 적 함선도 맞힘
        public bool Heavy;        // v110 유인 포탑 미사일·로켓: 분사 불꽃 + 굵은 연기 꼬리 + 3D 폭발 (TurretFx)
        public float Speed = 70f, Agility = 160f;   // v120 유도 미사일 최고 속도 · 꺾는 가속 (ForwardSwept 요격 미사일 = 230 · 736)
        public float SmokeGap = 4f;                  // v120 Heavy 연기 뭉치 간격 (m) — 빠른 미사일은 넓게 (조각 한도)
        public void Inherit(Vector3 v) { vel += v; }   // v122 쏜 기체 속도를 더함 (함재기 미사일이 기체에 뒤처지지 않게)
        private bool rocket;
        private float age, smokeAt;

        private static GameObject Body(Vector3 from, Mesh mesh, Material[] mats, float scale)
        {
            if (mesh == null) return GB.Prim(PrimitiveType.Cube, "Missile", null, from, new Vector3(0.25f, 0.25f, 0.8f), GB.Unlit(new Color(1f, 0.85f, 0.6f)), default, false);
            var go = new GameObject("Missile");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        // v056 mesh가 있으면 그 모양 (유인 포탑 A의 미사일 모델, scale배) · dir이 있으면 발사관 방향으로 튀어나감
        public static Missile Launch(Vector3 from, Debris d, float damage, float blastRadius, float splashMul, Station station, Mesh mesh = null, Material[] mats = null, float scale = 1f, Vector3 dir = default, float life = 0f)
        {
            GameObject go = Body(from, mesh, mats, scale);
            var m = go.AddComponent<Missile>();
            m.target = d; m.lastPos = d.transform.position; m.dmg = damage; m.radius = blastRadius; m.splash = splashMul; m.st = station;
            if (life > 0f) m.life = life;   // v058 먼 표적 (유인 포탑 미사일: 거리 / 60 + 2초)
            m.vel = (dir.sqrMagnitude > 0.01f ? dir.normalized : (m.lastPos - from).normalized) * 25f;
            if (m.vel.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(m.vel);
            return m;
        }

        // v060 무유도 로켓
        public static Missile Rocket(Vector3 from, Vector3 dir, float damage, float blastRadius, float splashMul, Station station, Mesh mesh, Material[] mats, float scale, float life)
        {
            GameObject go = Body(from, mesh, mats, scale);
            var m = go.AddComponent<Missile>();
            m.rocket = true;
            m.dmg = damage; m.radius = blastRadius; m.splash = splashMul; m.st = station; m.life = life;
            m.vel = dir.normalized * 45f;
            m.lastPos = from + dir.normalized * 1000f;
            go.transform.rotation = Quaternion.LookRotation(dir);
            return m;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            age += dt;
            if (rocket) { RocketStep(dt); return; }
            if (target != null) lastPos = target.transform.position;
            Vector3 to = lastPos - transform.position;
            // v110 유인 포탑 미사일: 처음 0.25초는 튀어나간 방향으로 점화하며 가속 (떼 지어 퍼짐) → 그 뒤 표적으로 꺾음
            if (Heavy && age < 0.25f) vel = Vector3.MoveTowards(vel, vel.normalized * Speed, Agility * 1.375f * dt);
            else vel = Vector3.MoveTowards(vel, to.normalized * Speed, Agility * dt);
            Vector3 step = vel * dt;
            // v112 유인 포탑 미사일: 표적 선체 표면에 닿으면 그 자리에서 터짐 (예전엔 표적 중심까지 파고들어 큰 적은 선체 속에서 터져 안 보였음)
            if (Heavy && target != null && step.sqrMagnitude > 1e-6f
                && Physics.Raycast(transform.position, step.normalized, out RaycastHit sh, step.magnitude + 0.6f, GB.ShootMask, QueryTriggerInteraction.Ignore)
                && sh.collider.GetComponentInParent<Debris>() == target)
            {
                lastPos = sh.point - step.normalized * 0.3f;
                Detonate();
                return;
            }
            if (to.magnitude <= step.magnitude + 0.8f || life <= 0f)
            {
                if (Heavy) lastPos = Surface(target, transform.position, lastPos);
                Detonate();
                return;
            }
            transform.position += step;
            if (vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(vel);
            if (Heavy) HeavyTrail(step.magnitude);
            else if (Random.value < 0.5f) GrayboxFx.Puff(transform.position, -vel * 0.05f, 0.35f, new Color(0.7f, 0.7f, 0.72f), 0.4f);
        }

        private void RocketStep(float dt)
        {
            vel = Vector3.MoveTowards(vel, vel.normalized * 110f, 120f * dt);
            Vector3 p0 = transform.position, step = vel * dt;
            foreach (Debris o in Debris.All)
            {
                if (o == null || !o.Threat) continue;
                float rr = 3f + o.Size * 0.5f;
                Vector3 q = o.transform.position;
                Vector3 ab = step;
                float tt = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(q - p0, ab) / ab.sqrMagnitude) : 0f;
                if ((p0 + ab * tt - q).sqrMagnitude > rr * rr) continue;
                target = o;
                lastPos = Heavy ? Surface(o, p0, p0 + ab * tt) : q;   // v112 표면에서 (예전 = 표적 중심)
                Detonate();
                return;
            }
            if (life <= 0f || Physics.Raycast(p0, step.normalized, step.magnitude + 0.3f, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                lastPos = p0;
                Detonate();
                return;
            }
            transform.position = p0 + step;
            transform.rotation = Quaternion.LookRotation(vel);
            if (Heavy) HeavyTrail(step.magnitude);
            else if (Random.value < 0.7f) GrayboxFx.Puff(transform.position, -vel * 0.04f, 0.3f, new Color(0.75f, 0.72f, 0.7f), 0.35f);
        }

        // v110 분사 불꽃은 매 프레임 · 연기는 2.5m마다 한 뭉치 → v115 4m (붐비면 9m)
        private void HeavyTrail(float moved)
        {
            Vector3 back = vel.sqrMagnitude > 1e-4f ? -vel.normalized : -transform.forward;
            TurretFx.MissileFlame(transform.position + back * 1.45f * transform.localScale.z, 1f);   // v112 꼬리 끝 (모델 -1.0 × 크기 1.3 · 예전 0.8 = 몸통 속)
            smokeAt += moved;
            float gap = Mathf.Max(4f, SmokeGap);
            if (smokeAt < (FxPiece.Crowded ? gap * 2.25f : gap)) return;   // v115 2.5m → 4m (붐비면 9m) · 18발 연기만으로 이펙트 조각이 꽉 찼었음
            smokeAt = 0f;
            TurretFx.MissileSmoke(transform.position, back, 1f);
        }

        // v112 from에서 표적 중심 쪽으로 쏘아 처음 닿는 그 표적의 표면 (못 찾으면 fallback)
        private static Vector3 Surface(Debris d, Vector3 from, Vector3 fallback)
        {
            if (d == null) return fallback;
            Vector3 v = d.transform.position - from;
            float m = v.magnitude;
            if (m < 0.05f) return fallback;
            v /= m;
            Vector3 start = from - v * 2f;
            float best = float.MaxValue;
            Vector3 p = fallback;
            foreach (RaycastHit h in Physics.RaycastAll(start, v, m + 2f, GB.ShootMask, QueryTriggerInteraction.Ignore))
                if (h.distance < best && h.collider.GetComponentInParent<Debris>() == d) { best = h.distance; p = h.point - v * 0.3f; }
            return p;
        }

        private void Detonate()
        {
            bool kill = target != null && target.Hit(dmg);
            if (kill && st != null) st.AddModuleKill();
            if (st != null) TurretModule.Blast(lastPos, radius, dmg * splash, target, st, HitEnemies, !Heavy);
            if (Heavy)
            {
                // v110 3D 폭발 (불덩이 · 충격파 · 불티 · 연기 · 빛) + 큰 폭발음 (예전 2D 도트 폭발 그림 대신)
                TurretFx.Explosion(lastPos, radius * 1.35f, rocket ? 1.2f : 1f, target);   // v112 맞은 적 번쩍
                Sfx.At("mt.exp", lastPos, rocket ? 1f : 0.8f, Random.Range(0.9f, 1.1f));
            }
            else if (rocket) { GrayboxFx.Burst(lastPos, 1.4f, new Color(1f, 0.6f, 0.3f)); PixelFx.Play(PixelFx.Explosion, lastPos, Vector3.zero, 0.035f * WeaponFx.Scale, null, 1f, 1f, Color.white); }
            if (target != null) OnHit?.Invoke(target, kill);
            Destroy(gameObject);
        }
    }

    // 로봇팔: 가장 많이 다친 모듈(잔해 먼저)을 골라 팔을 돌리고 용접 빔으로 수리
    public class RobotArmModule : MonoBehaviour
    {
        // v027 포탑형 기중기 팔: 회전대는 좌우만, 아래 팔(어깨)은 늘 위로 35~75° 들고(가까우면 높이, 멀면 낮게 뻗음),
        //  위 팔(팔꿈치)만 표적 쪽으로 숙임 (-15°까지) → 예전처럼 팔이 모듈을 뚫고 들어가지 않음. 수리는 끝에서 쏘는 빔
        private const float ShoulderMin = 35f, ShoulderMax = 75f, ShoulderRest = 62f, ElbowMin = -15f, ElbowMax = 80f, ElbowRest = -8f;
        private const float SlideRange = 1.3f, SlideSpeed = 1.2f;   // v042 2단계 레일 받침대
        private StationSection sec;
        private Transform yaw, shoulder, elbow, tip;
        private Vector3 mountUp, restFwd, mount;
        // v042 단계별 장치 (ModuleFactory.ArmDevice): 1 기중기 · 2 레일 산업용(받침대가 미끄러짐) · 3 유압 중장비(세 손가락 집게)
        private ModuleFactory.ArmRig rig;
        private int style;
        private Vector3 slideHome;
        private float slidePos, clawOpen;
        private Quaternion[] clawBase;
        private LineRenderer beam;
        private StationSection target;
        private float nextScan, shoulderAng = ShoulderRest, elbowAng = ElbowRest;

        public void Init(StationSection s, ModuleFactory.ArmRig r, int st, Vector3 mountPos, Vector3 up, Vector3 rest)
        {
            sec = s; mountUp = up; restFwd = rest; mount = mountPos;
            UseRig(r, st);
            // 빔은 모듈 밖에 둠 (모듈 아래면 잔해 재질·색 입히기에 같이 걸림)
            beam = new GameObject("ArmBeam").AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.startWidth = beam.endWidth = 0.12f;
            BeamTex.Apply(beam, BeamTex.Style.Beam, new Color(0.4f, 1f, 0.55f), 1.2f, 3f);   // v047 단색 → 흐르는 빔
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.enabled = false;
        }

        private void UseRig(ModuleFactory.ArmRig r, int st)
        {
            rig = r; style = st;
            yaw = r.yaw; shoulder = r.shoulder; elbow = r.elbow; tip = r.tip;
            slideHome = r.slide != null ? r.slide.localPosition : Vector3.zero;
            slidePos = 0f;
            clawBase = null;
            if (r.claw != null)
            {
                clawBase = new Quaternion[r.claw.Length];
                for (int i = 0; i < r.claw.Length; i++) clawBase[i] = r.claw[i].localRotation;
            }
            shoulderAng = ShoulderRest;
            elbowAng = ElbowRest;
        }

        // v042 업그레이드 단계(텍스처 단계 1~3)가 바뀌면 장치를 통째로 새 모양으로 (StationSection.ApplyTier가 부름)
        public void Restyle(int tier)
        {
            tier = Mathf.Clamp(tier, 1, 3);
            if (tier == style || rig.root == null) return;
            Quaternion keepYaw = yaw != null ? yaw.rotation : Quaternion.identity;
            rig.root.SetParent(null, true);   // 이번 프레임 부품 목록(RefreshParts)에 안 잡히게 떼어 낸 뒤 지움
            rig.root.gameObject.SetActive(false);
            Destroy(rig.root.gameObject);
            UseRig(ModuleFactory.ArmDevice(transform, mount, mountUp, restFwd, tier), tier);
            yaw.rotation = keepYaw;
            if (sec != null && sec.Station != null) sec.RefreshParts();
        }

        void OnDisable() { if (beam != null) beam.enabled = false; arms.Remove(this); }
        void OnDestroy() { if (beam != null) Destroy(beam.gameObject); }

        void Update()
        {
            Station st = sec != null ? sec.Station : null;
            if (st == null || st.Dead || !sec.Operational) { beam.enabled = false; target = null; return; }
            // v069 한번 고른 모듈은 다 고칠 때까지 붙잡음 (예전: 0.5초마다 내구도 비율 최저로 갈아타 여러 모듈 사이를 오감)
            //  - 다른 로봇팔이 맡은 모듈은 덜 고름 → 여러 팔이 나눠서 고침 · 지금 것이 60% 넘었고 잔해가 생기면 그쪽으로 넘어감
            bool lostT = target == null || target.State == SectionState.Lost || !target.Damaged;
            if (lostT || Time.time >= nextScan)
            {
                nextScan = Time.time + 0.5f;
                if (lostT) target = FindTarget(st, this);
                else if (target.State != SectionState.Wrecked && target.Hp01 > 0.6f)
                {
                    StationSection urgent = FindTarget(st, this);
                    if (urgent != null && urgent != target && urgent.State == SectionState.Wrecked) target = urgent;
                }
            }
            float dt = Time.deltaTime;
            if (target == null)
            {
                beam.enabled = false;
                Pose(Quaternion.LookRotation(restFwd, mountUp), ShoulderRest, ElbowRest, dt, 90f);
                Slide(0f, dt);
                Claw(false, dt);
                return;
            }
            Vector3 aim = target.Center;
            // v042 2단계: 받침대가 레일을 따라 수리 대상 쪽으로
            if (rig.slide != null)
            {
                Vector3 axis = transform.TransformDirection(restFwd).normalized;
                Slide(Vector3.Dot(aim - transform.TransformPoint(slideHome), axis), dt);
            }
            Vector3 to = aim - yaw.position;
            Vector3 flat = Vector3.ProjectOnPlane(to, mountUp);
            Quaternion yawWant = flat.sqrMagnitude > 0.04f ? Quaternion.LookRotation(flat, mountUp) : yaw.rotation;
            float sh = Mathf.Lerp(ShoulderMax, ShoulderMin, Mathf.InverseLerp(3f, 16f, flat.magnitude));
            Vector3 fromElbow = aim - elbow.position;
            float el = Mathf.Atan2(Vector3.Dot(fromElbow, mountUp), Vector3.ProjectOnPlane(fromElbow, mountUp).magnitude) * Mathf.Rad2Deg;
            Pose(yawWant, sh, Mathf.Clamp(el, ElbowMin, ElbowMax), dt, 180f);
            bool on = Quaternion.Angle(yaw.rotation, yawWant) < 10f && target.Repair(sec.Def.Stat[sec.Level - 1] * Time.deltaTime);
            beam.enabled = on;
            Claw(on, dt);
            if (on)
            {
                beam.SetPosition(0, tip.position);
                beam.SetPosition(1, aim);
            }
        }

        private void Slide(float want, float dt)
        {
            if (rig.slide == null) return;
            slidePos = Mathf.MoveTowards(slidePos, Mathf.Clamp(want, -SlideRange, SlideRange), SlideSpeed * dt);
            rig.slide.localPosition = slideHome + restFwd * slidePos;
        }

        // v042 3단계 집게: 수리 중엔 벌어져 천천히 쥐었다 폈다
        private void Claw(bool working, float dt)
        {
            if (rig.claw == null || clawBase == null) return;
            float want = working ? 14f + Mathf.Sin(Time.time * 6f) * 6f : 2f;
            clawOpen = Mathf.MoveTowards(clawOpen, want, 60f * dt);
            for (int i = 0; i < rig.claw.Length; i++)
                if (rig.claw[i] != null) rig.claw[i].localRotation = clawBase[i] * Quaternion.Euler(-clawOpen, 0f, 0f);
        }

        // 회전대 좌우 → 어깨(위로 든 각) → 팔꿈치 (회전대 평면 기준 위아래 각, 어깨 각과 상관없이 세상 기준으로 맞춤)
        private void Pose(Quaternion yawWant, float sh, float el, float dt, float speed)
        {
            yaw.rotation = Quaternion.RotateTowards(yaw.rotation, yawWant, speed * dt);
            shoulderAng = Mathf.MoveTowards(shoulderAng, sh, speed * 0.4f * dt);
            elbowAng = Mathf.MoveTowards(elbowAng, el, speed * 0.6f * dt);
            shoulder.localRotation = Quaternion.Euler(-shoulderAng, 0f, 0f);
            elbow.localRotation = Quaternion.Euler(shoulderAng - elbowAng, 0f, 0f);
        }

        private static readonly List<RobotArmModule> arms = new List<RobotArmModule>();
        void OnEnable() { if (!arms.Contains(this)) arms.Add(this); }

        // 잔해 먼저 → 내구도 비율 낮은 것 · 다른 팔이 이미 맡은 모듈은 +0.5 · 먼 모듈은 조금 뒤로
        private static StationSection FindTarget(Station st, RobotArmModule me)
        {
            StationSection best = null;
            float bestScore = float.MaxValue;
            arms.RemoveAll(x => x == null);
            foreach (StationSection m in st.Sections)
            {
                if (m == null || m.State == SectionState.Lost || !m.Damaged) continue;
                float score = m.Hp01 - (m.State == SectionState.Wrecked ? 1f : 0f) + (m.Center - me.transform.position).magnitude * 0.004f;
                foreach (RobotArmModule a in arms) if (a != me && a.target == m) score += 0.5f;
                if (score < bestScore) { bestScore = score; best = m; }
            }
            return best;
        }
    }

    // 융합로 코어 발광 (v018): 단계 텍스처의 코일 고리(뚜껑)·상태등(옆)이 빛남 (재질은 Hull.Mat 단계 재질, 코어만 씀)
    //  밝기 = 내구도(50%~160%) × 느린 맥동, 40% 밑이면 가끔 꺼질 듯 깜빡, 정거장이 끝나면 꺼짐
    public class CoreGlow : MonoBehaviour
    {
        private StationSection sec;
        private Renderer body;
        private Material[] mats;
        private int shownLevel = -1;
        private float flick = 1f, nextFlick;

        public void Init(StationSection s, Renderer r) { sec = s; body = r; }

        // v027 코어 꾸밈 발광 (고리 띠·반응로 창·표시등): 같은 밝기 k로 색 그대로 맥동
        private readonly System.Collections.Generic.List<Material> extra = new System.Collections.Generic.List<Material>();
        private readonly System.Collections.Generic.List<Color> extraCol = new System.Collections.Generic.List<Color>();
        public void AddGlow(Material m, Color c) { extra.Add(m); extraCol.Add(c); }

        void Update()
        {
            if (sec == null || body == null) return;
            if (sec.Level != shownLevel || mats == null) { shownLevel = sec.Level; mats = null; }
            if (mats == null) mats = body.sharedMaterials;   // 업그레이드하면 단계 재질로 바뀜 → 다시 가져옴
            Station st = sec.Station;
            float h = sec.Hp01;
            if (h < 0.4f && Time.time >= nextFlick)
            {
                nextFlick = Time.time + Random.Range(0.05f, 0.35f);
                flick = Random.value < 0.3f ? 0.15f : 1f;
            }
            else if (h >= 0.4f) flick = 1f;
            float k = st == null || st.Dead ? 0f : Mathf.Lerp(0.5f, 1.6f, h) * (1f + 0.15f * Mathf.Sin(Time.time * 2.4f)) * flick;
            Color c = Color.white * k;
            foreach (Material m in mats)
                if (m != null && m.IsKeywordEnabled("_EMISSION")) m.SetColor("_EmissionColor", c);
            for (int i = 0; i < extra.Count; i++) if (extra[i] != null) extra[i].SetColor("_EmissionColor", extraCol[i] * k);
        }
    }

    // 궤도 추진기: 작동 중이면 노즐이 빛나고(깜빡임) 아래로 화염 스프라이트(4칸 애니메이션)를 뿜음 (궤도 유지 계산은 Station)
    //  - 온도 3단계: Lv1~2 주황 · Lv3~4 노랑 · Lv5 하늘색 (노즐 발광도 같은 색). v016부터 레벨 5단계
    //  - 레벨이 오를수록 화염이 굵고 길어짐. 판은 추진 축(아래)을 중심으로 카메라 쪽으로 돎
    //  - v047 화염은 불투명(반투명 80% → 알파 잘라내기) + 노즐 아래 하늘색 점광원 (켜지면 주변 선체·모듈을 비춤, 화염과 같이 깜빡임)
    public class ThrusterModule : MonoBehaviour
    {
        // v030 화염 = 민트·하늘색 6칸(64×64) 고정, 노즐 발광도 하늘색 고정. 레벨은 크기만 (예전 증가폭의 1.5배)
        private const float PixelSize = 0.08f;                       // 화염 1픽셀 = 8cm (칸 64px = 예전 32px 칸과 같은 5.12m, 화염 폭 32px ≈ 2.5m)
        private const int Frames = 6, FramePx = 64;
        private static readonly float[] WidthMul = { 1f, 1.105f, 1.21f, 1.315f, 1.42f };
        private static readonly float[] LengthMul = { 1f, 1.27f, 1.54f, 1.81f, 2.08f };
        private const float Fps = 12f;

        private StationSection sec;
        private Material nozzle;          // 이 추진기 전용 노즐 재질 (발광 맵 바꾸기·깜빡임)
        private Transform flame;
        private MeshRenderer flameR;
        private Material flameMat;        // 이 추진기 전용 화염 재질 (애니메이션 칸)
        private int shownLevel = -1, frame = -1;
        private float phase, flickW = 1f, flickL = 1f;
        private Light glow;
        private static readonly Color GlowCol = new Color(0.55f, 0.95f, 1f);

        public void Init(StationSection s, Material nozzleMat, Transform flameT, MeshRenderer flameRenderer)
        {
            sec = s;
            nozzle = nozzleMat;
            flame = flameT;
            flameR = flameRenderer;
            // v059 가장자리(짙은 청록 두 겹)만 반투명한 화염 (thruster_flame_mint_soft) — 잘라내기 불투명이라 바깥 짙은 띠가 검은 테두리처럼 보이던 것. 가운데 밝은 곳은 그대로 불투명
            Texture2D soft = Resources.Load<Texture2D>("Hull/thruster_flame_mint_soft");
            flameMat = soft != null ? GB.AlphaUnlit(soft, Color.white) : GB.CutoutUnlit(Hull.Tex(Hull.Skin.FlameMint), Color.white);
            flameMat.SetTextureScale("_BaseMap", new Vector2(1f / Frames, 1f));
            flameR.sharedMaterial = flameMat;
            phase = Random.value * Frames / Fps;   // 추진기마다 칸이 엇갈리게
            glow = new GameObject("FlameLight").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.position = flame.position + Vector3.down * 1.2f;
            glow.type = LightType.Point;
            glow.color = GlowCol;
            glow.range = 14f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
        }

        void OnDestroy()
        {
            if (nozzle != null) Destroy(nozzle);
            if (flameMat != null) Destroy(flameMat);
        }

        void Update()
        {
            if (sec == null || nozzle == null || flame == null) return;
            bool on = sec.Operational && sec.Station != null && !sec.Station.Dead;
            if (sec.Level != shownLevel)
            {
                shownLevel = sec.Level;
                nozzle.SetTexture("_EmissionMap", Hull.Tex(Hull.Skin.NozzleGlowBlue));
                nozzle.SetTexture("_BaseMap", Hull.Tex(Hull.Skin.HexNozzle, 3));   // v030 분사구는 하늘색 단계 텍스처로 고정
                frame = -1;
            }
            nozzle.SetColor("_EmissionColor", Color.white * (on ? Random.Range(1.5f, 2.2f) : 0f));
            flameR.enabled = on;
            if (glow != null) glow.enabled = on;
            if (!on) return;

            int f = Mathf.FloorToInt((Time.time + phase) * Fps) % Frames;
            if (f != frame)
            {
                frame = f;
                flameMat.SetTextureOffset("_BaseMap", new Vector2(f / (float)Frames, 0f));
                flickW = Random.Range(0.96f, 1.04f);
                flickL = Random.Range(0.93f, 1.07f);
            }
            int i = Mathf.Clamp(shownLevel, 1, WidthMul.Length) - 1;
            float size = FramePx * PixelSize;
            flame.localScale = new Vector3(size * WidthMul[i] * flickW, size * LengthMul[i] * flickL, 1f);
            if (glow != null)
            {
                glow.intensity = 4f * WidthMul[i] * flickL;
                glow.range = 10f + 3f * LengthMul[i];
            }
        }

        // 화염 판을 추진 축(세상 위아래) 둘레로 돌려 카메라를 보게
        void LateUpdate()
        {
            if (flame == null || !flameR.enabled) return;
            Camera c = Camera.main;
            if (c == null) return;
            Vector3 flat = Vector3.ProjectOnPlane(c.transform.position - flame.position, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f) flame.rotation = Quaternion.LookRotation(flat, Vector3.up);
        }
    }
}
