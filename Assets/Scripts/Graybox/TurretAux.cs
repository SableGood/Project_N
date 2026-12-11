using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v059 유인 포탑 3단계(Lv5) 보조 모듈: 공격 3종 · 방어 3종 중 두 개를 골라 포탑 선회 동체 뒤쪽 두 자리에 담 (Q · E, 주무기와 동시에)
    //  AUX_1 VLS 포드      : 고위력 미사일 2발 → 큰 적 하나 (단일 타격)
    //  AUX_2 마이크로 런처  : 소형 추적 미사일 16발 → 적 여럿에게 나눠 (집군 소탕)
    //   v060 둘 다 키를 누르고 있으면 조준점 둘레 ( ) 조준 선이 밝아지며 그 안 적을 잠그고, 떼면 발사
    //  AUX_3 증설 기관포    : 누르고 있으면 즉발 연사 (탄창 40 · 다 쓰면 3초 재장전) — 레일건·미사일 재장전 공백 메움
    //  AUX_4 능동 교란체    : 6초 동안 160m 안 적 유도탄을 빗나가게 하고 새로 쏘는 적 탄을 흐트러뜨림 (v060 모듈 대각 네 방향으로 채프·플레어 입자탄이 팡 터짐)
    //   v061 누르면 포탑 기준 대각 네 방향(앞오른 → 앞왼 → 뒤왼 → 뒤오른, 30° 위)으로 빠르게 돌아 겨누고 멈춰 한 발씩 (딱 4발)
    //        → 15m쯤에서 터진 채프 구름이 6초 동안 머물며 반짝임 (적 유도탄은 가까운 구름으로) · 4발을 다 쏘면 재장전 20초
    //  AUX_5 위상 방벽      : 누르고 있는 동안 정면에 방벽 (빔·레일·탄을 대신 막음, 에너지 4.5초 · 놓으면 다시 참)
    //   v060 각진 방벽: 모듈에서 조준 방향으로 푸른 레이저 네 줄 → 사거리 끝에서 사각형, 면은 반투명
    //   v061 포탑 회전축 앞 34m(예전 모듈 앞 24m) · 한 변 44m(예전 32m) — 포탑이 다 가려지게
    //  v060 모델은 정면 수평이 기본 (블렌더의 기운 축을 풀어 내보냄) · 재사용·재장전 중엔 위로 90° 꺾음
    //  AUX_6 EMP 방전기     : 0.6초 충전 뒤 50m 안 적을 4.5초 무력화 (대형 함선은 짧게) · 적 탄 소거 · 외벽에 붙은 적을 떨어뜨림
    //  자리·크기는 임시 (사용자 피드백 대기) — 모델 JSON의 auxMounts 두 곳에 1.35배
    public enum AuxType { None, Vls, Micro, Cannon, Jammer, Barrier, Emp }

    public struct AuxDef
    {
        public string Name, Short, Desc, Role;
        public bool Attack;
        public int Cost;
    }

    public static class AuxDefs
    {
        public const int NeedLevel = 3;          // 3단계 (v060 Lv3)
        public const float Scale = 1.35f;        // 선회 동체(모델 단위) 기준
        public static readonly AuxType[] Order = { AuxType.Vls, AuxType.Micro, AuxType.Cannon, AuxType.Jammer, AuxType.Barrier, AuxType.Emp };
        private static readonly AuxDef[] all =
        {
            new AuxDef { Name = "없음", Short = "비어 있음" },
            new AuxDef { Name = "VLS 포드", Short = "VLS", Attack = true, Cost = 220, Role = "단일 타격 보강",
                Desc = "누르고 있으면 ( ) 조준 선 안 큰 적 하나를 타겟팅하고, 떼면 고위력 미사일 2발 (재사용 9초)" },
            new AuxDef { Name = "마이크로 런처", Short = "마이크로", Attack = true, Cost = 200, Role = "다수 요격 보강",
                Desc = "누르고 있으면 ( ) 조준 선 안 적을 8까지 타겟팅하고, 떼면 소형 추적 미사일 16발을 나눠 쏨 (재사용 10초)" },
            new AuxDef { Name = "증설 기관포", Short = "기관포", Attack = true, Cost = 180, Role = "재장전 공백 대응",
                Desc = "누르고 있으면 즉발 연사 · 탄창 40발, 다 쓰면 3초 재장전 (중근거리 자기방어)" },
            new AuxDef { Name = "능동 교란체", Short = "교란", Attack = false, Cost = 200, Role = "탄막 방어",
                Desc = "포탑 대각 네 방향으로 채프탄 4발 · 6초 동안 160m 안 적 유도탄을 빗나가게 하고 적 조준을 흐트러뜨림 (재장전 20초)" },
            new AuxDef { Name = "위상 방벽", Short = "방벽", Attack = false, Cost = 240, Role = "정면 빔·레일 방어",
                Desc = "누르고 있는 동안 정면에 방벽 전개 · 빔·레일·탄을 대신 막음 (에너지 4.5초, 놓으면 다시 참)" },
            new AuxDef { Name = "EMP 방전기", Short = "EMP", Attack = false, Cost = 220, Role = "침투·정전 위기 대응",
                Desc = "50m 안 적을 4.5초 무력화 · 적 탄 소거 · 외벽에 붙은 적을 떨어뜨림 (재사용 25초)" },
        };
        public static AuxDef Of(AuxType t) => all[Mathf.Clamp((int)t, 0, all.Length - 1)];
        public static string Code(AuxType t) => TurretModel.AuxCode((int)t);
    }

    // ── 위상 방벽 판정 (적 레일·빔·탄이 지나는 선분이 방벽 사각형을 앞에서 뚫으면 막힘) ──
    public static class PhaseBarrier
    {
        private class Rect3 { public TurretAux owner; public Vector3 c, n, r, u; public float h; }
        private static readonly List<Rect3> rects = new List<Rect3>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { rects.Clear(); }

        // c = 가운데 · n = 앞(바깥) · r·u = 사각형 가로·세로 축 · h = 반 변
        public static void Set(TurretAux owner, bool on, Vector3 c, Vector3 n, Vector3 r, Vector3 u, float h)
        {
            Rect3 d = rects.Find(x => x.owner == owner);
            if (!on) { if (d != null) rects.Remove(d); return; }
            if (d == null) { d = new Rect3 { owner = owner }; rects.Add(d); }
            d.c = c; d.n = n; d.r = r; d.u = u; d.h = h;
        }

        // 막히는지만 (그림용, 에너지·불꽃 없음). v064 위쪽 반구 돔 실드(DomeShieldModule)도
        public static bool Test(Vector3 a, Vector3 b, out Vector3 at) => Hit(a, b, out at, out _) || (DomeShieldModule.Up != null && DomeShieldModule.Up.Segment(a, b, out at));

        private static bool Hit(Vector3 a, Vector3 b, out Vector3 at, out TurretAux who)
        {
            at = b;
            who = null;
            for (int i = rects.Count - 1; i >= 0; i--)
            {
                Rect3 d = rects[i];
                if (d.owner == null) { rects.RemoveAt(i); continue; }
                float da = Vector3.Dot(a - d.c, d.n), db = Vector3.Dot(b - d.c, d.n);
                if (da <= 0f || db > 0f) continue;
                Vector3 p = a + (b - a) * (da / (da - db));
                Vector3 q = p - d.c;
                if (Mathf.Abs(Vector3.Dot(q, d.r)) > d.h || Mathf.Abs(Vector3.Dot(q, d.u)) > d.h) continue;
                at = p;
                who = d.owner;
                return true;
            }
            return false;
        }

        // a(쏜 곳) → b(맞을 곳). 앞면(바깥)에서 들어오는 것만 · 막으면 방벽 에너지가 닳고 불꽃
        public static bool Cross(Vector3 a, Vector3 b, out Vector3 at, float dmg = 0f)
        {
            if (Hit(a, b, out at, out TurretAux who)) { who.Absorb(at, dmg); return true; }
            DomeShieldModule dome = DomeShieldModule.Up;   // v064 돔 실드: 돔 밖에서 안으로 들어오면 막음
            if (dome != null && dome.Segment(a, b, out at)) { dome.Absorb(at, dmg); return true; }
            return false;
        }

        public static bool Any => rects.Count > 0 || DomeShieldModule.Up != null;
    }

    public class TurretAux : MonoBehaviour
    {
        public AuxType Type { get; private set; }
        public int Slot { get; private set; }
        public bool Active => active;
        // HUD: 막대(0~1) · 상태 글 · 바로 쓸 수 있나
        public float Bar01 { get; private set; } = 1f;
        public string Status { get; private set; } = "";
        public bool Ready { get; private set; }
        // v060 VLS·마이크로: 누르고 있는 동안 ( ) 조준 선 안 적을 잠금 → 떼면 발사
        public bool LockType => Type == AuxType.Vls || Type == AuxType.Micro;
        public bool Locking => locking;
        public float ConeK => Type == AuxType.Vls ? 0.2f : 0.3f;   // ( ) 반지름 = 화면 세로 절반 × ConeK
        public IReadOnlyList<Debris> Locks => locks;
        public IReadOnlyDictionary<Debris, float> Acquiring => acquiring;
        public int MaxLocks => Type == AuxType.Vls ? 1 : MicroTargets;

        private MannedTurret owner;
        private TurretModel.Rig rig;
        private Transform yaw, pitch, hatchL, hatchR, cover, recoil, dish, wingT, wingB;
        private Vector3 recoilRest;
        private float readyAt, nextShot, energy = 1f, lastUse = -99f, hatch, chargeAt, recoilKick, stow;
        private bool active, prevHeld, charging, dead, locking;
        private int mag = CannonMag, muzzleIx;
        private readonly List<Debris> plan = new List<Debris>();
        private readonly List<Debris> tmp = new List<Debris>();
        private readonly List<Debris> locks = new List<Debris>();
        private readonly Dictionary<Debris, float> acquiring = new Dictionary<Debris, float>();
        private readonly List<Debris> drop = new List<Debris>();
        private Mesh mMesh;
        private Material[] mMats;
        private GameObject barrier;
        private Material barrierMat;
        private LineRenderer[] barrierLines;
        private GameObject barrierLineRoot;
        private static Texture2D barrierTex;
        private class Chaff { public Vector3 p, v; public float t; }
        private readonly List<Chaff> chaff = new List<Chaff>();
        // v061 채프 구름 (터진 자리에서 지속 시간 동안 머물며 반짝임)
        private class Cloud { public Vector3 p, v; public float born, until, next, nextFlare; }
        private readonly List<Cloud> clouds = new List<Cloud>();
        private int jamShot = -1;          // -1 쉼 · 0~3 네 방향 차례
        private float jamPause, jamSettle;

        // v066 너프: VLS 380 → 250 · 기관포 9발×24 → 6발×14 · EMP 반경 110 → 50m
        private const float VlsCd = 9f, VlsDmg = 250f, MicroCd = 10f, MicroDmg = 30f, CannonRate = 6f, CannonDmg = 14f, CannonReload = 3f, CannonRange = 140f;
        private const int CannonMag = 40, MicroCount = 16, MicroTargets = 8;
        private const float VlsLockTime = 0.5f, MicroLockTime = 0.15f;
        private const float JamTime = 6f, JamCd = 20f, JamRadius = 160f, JamElev = 30f, JamHold = 0.16f, JamShell = 36f, JamFuse = 0.42f;
        private const float BarrierTime = 4.5f, BarrierRegen = 12f, BarrierDist = 34f, BarrierHalf = 22f;
        private const float EmpCharge = 0.6f, EmpCd = 25f, EmpRadius = 50f, EmpStun = 4.5f, EmpDmg = 40f;
        private static readonly Color Blue = new Color(0.35f, 0.7f, 1f), Spark = new Color(1f, 0.82f, 0.45f);

        public void Init(MannedTurret t, AuxType type, TurretModel.Rig r, int slot)
        {
            owner = t; Type = type; rig = r; Slot = slot;
            r.groups.TryGetValue("Yaw", out yaw);
            r.groups.TryGetValue("Pitch", out pitch);
            r.groups.TryGetValue("HatchL", out hatchL);
            r.groups.TryGetValue("HatchR", out hatchR);
            r.groups.TryGetValue("Cover", out cover);
            r.groups.TryGetValue("Recoil", out recoil);
            r.groups.TryGetValue("Dish", out dish);
            r.groups.TryGetValue("WingT", out wingT);
            r.groups.TryGetValue("WingB", out wingB);
            if (recoil != null) recoilRest = recoil.localPosition;
            if (type == AuxType.Vls || type == AuxType.Micro) TurretModel.Missile("MT_A", out mMesh, out mMats);
            readyAt = Time.time + 1f;
        }

        // 떼어 냄 (바꾸거나 포탑이 사라질 때)
        public void Remove()
        {
            dead = true;
            Off();
            transform.SetParent(null, true);   // 이번 프레임 부품 목록(RefreshParts)에 안 잡히게
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        // 포탑이 잔해가 되면 멈춤 (수리되면 새로 닮)
        public void Halt() { dead = true; Off(); }

        private void Off()
        {
            active = false;
            charging = false;
            locking = false;
            locks.Clear();
            acquiring.Clear();
            PhaseBarrier.Set(this, false, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, 0f);
            if (barrier != null) barrier.SetActive(false);
            if (barrierLineRoot != null) barrierLineRoot.SetActive(false);
            open01 = 0f;
            jamShot = -1;
        }

        void OnDestroy()
        {
            PhaseBarrier.Set(this, false, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, 0f);
            if (barrier != null) Destroy(barrier);
            if (barrierLineRoot != null) Destroy(barrierLineRoot);
            if (barrierMat != null) Destroy(barrierMat);
        }

        // MannedTurret.Update가 매 프레임 (held = 키를 누르고 있음 · live = 사수가 타서 전개가 끝남)
        public void Tick(bool held, bool live)
        {
            if (dead || owner == null) return;
            float now = Time.time, dt = Time.deltaTime;
            if (!live) held = false;
            bool pressed = held && !prevHeld;
            prevHeld = held;
            if (!live && Type == AuxType.Barrier && active) Off();
            switch (Type)
            {
                case AuxType.Vls:
                case AuxType.Micro: Launcher(now, dt, held, pressed, live); break;
                case AuxType.Cannon: Cannon(now, held && live); break;
                case AuxType.Jammer: Jammer(now, dt, pressed && live); break;
                case AuxType.Barrier: Barrier(now, dt, held && live); break;
                case AuxType.Emp: Emp(now, pressed); break;
            }
            UpdateChaff(dt);
            UpdateClouds(now, dt);
            Aim(live, dt);
            Animate(dt);
        }

        // 조준점 쪽으로 · v060 재사용·재장전 중이면 위로 90° 꺾음 (한눈에 쓸 수 없음을 알게)
        private void Aim(bool live, float dt)
        {
            if (yaw == null || pitch == null) return;
            bool jam = jamShot >= 0;
            bool busy = charging || locking || plan.Count > 0 || jam || (active && Type != AuxType.Jammer);
            bool down = !Ready && !busy;
            stow = Mathf.MoveTowards(stow, down ? 1f : 0f, dt * (jam ? 8f : 2.5f));
            Vector3 up = transform.up;
            Vector3 to = jam ? JamDir(jamShot) : live ? owner.AimPoint - pitch.position : transform.forward;
            Vector3 flat = Vector3.ProjectOnPlane(to, up);
            Quaternion wantYaw = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat, up) : transform.rotation;
            yaw.rotation = Quaternion.RotateTowards(yaw.rotation, wantYaw, (jam ? 900f : 240f) * dt);   // v061 교란탄: 빠르게 돌아 겨눔
            float el = !live && !jam ? 0f : Mathf.Clamp(Mathf.Atan2(Vector3.Dot(to, up), flat.magnitude) * Mathf.Rad2Deg, -12f, 80f);
            float s = stow * stow * (3f - 2f * stow);
            el = Mathf.Lerp(el, 90f, s);
            pitch.localRotation = Quaternion.RotateTowards(pitch.localRotation, Quaternion.Euler(-el, 0f, 0f), (jam ? 700f : 200f) * dt);
        }

        // v061 교란탄 방향: 포탑 전체(선회 동체 정면) 기준 대각 네 방향 · 30° 위 (앞오른 → 앞왼 → 뒤왼 → 뒤오른, 한 바퀴 돌며)
        private Vector3 JamDir(int i)
        {
            Vector3 up = owner.transform.up;
            Vector3 f = Vector3.ProjectOnPlane(owner.Pivot != null ? owner.Pivot.forward : transform.forward, up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(transform.forward, up);
            f.Normalize();
            Vector3 r = Vector3.Cross(up, f);
            float sf = i < 2 ? 1f : -1f, sr = i == 0 || i == 3 ? 1f : -1f;
            Vector3 h = (f * sf + r * sr).normalized;
            float e = JamElev * Mathf.Deg2Rad;
            return h * Mathf.Cos(e) + up * Mathf.Sin(e);
        }

        private void Animate(float dt)
        {
            // 덮개: 발사하는 동안 열림 (VLS 앞 덮개 둘 · 소형 미사일 앞 덮개) — 블렌더의 열린 자세(-105°)
            bool open = (Type == AuxType.Vls || Type == AuxType.Micro) && (plan.Count > 0 || Time.time < lastUse + 0.9f || locking);
            hatch = Mathf.MoveTowards(hatch, open ? 1f : 0f, dt * 5f);
            float h = hatch * hatch * (3f - 2f * hatch);
            if (hatchL != null) hatchL.localRotation = Quaternion.Euler(-105f * h, 0f, 0f);
            if (hatchR != null) hatchR.localRotation = Quaternion.Euler(-105f * h, 0f, 0f);
            if (cover != null) cover.localRotation = Quaternion.Euler(-105f * h, 0f, 0f);
            recoilKick = Mathf.MoveTowards(recoilKick, 0f, dt * 1.2f);
            if (recoil != null) recoil.localPosition = recoilRest - Vector3.forward * recoilKick;
            if (dish != null) dish.Rotate(0f, 0f, (active ? 540f : 30f) * dt, Space.Self);
            float w = Type == AuxType.Barrier && active ? 1f : 0f;   // 방벽 날개: 위 -24° · 아래 +24° (블렌더의 펼친 자세)
            if (wingT != null) wingT.localRotation = Quaternion.Slerp(wingT.localRotation, Quaternion.Euler(-24f * w, 0f, 0f), dt * 10f);
            if (wingB != null) wingB.localRotation = Quaternion.Slerp(wingB.localRotation, Quaternion.Euler(24f * w, 0f, 0f), dt * 10f);
        }

        private Transform Muzzle(int i) => rig.muzzles.Count > 0 ? rig.muzzles[i % rig.muzzles.Count] : (pitch != null ? pitch : transform);

        private void Cooldown(float now, float cd, string ready)
        {
            Ready = now >= readyAt;
            Bar01 = Ready ? 1f : Mathf.Clamp01(1f - (readyAt - now) / cd);
            Status = Ready ? ready : $"재사용 {readyAt - now:0.0}초";
        }

        private void Deny() { Sfx.Play("ui.deny"); }

        // ── AUX_1 VLS · AUX_2 마이크로 런처: 누르고 있으면 ( ) 안 잠금 → 떼면 발사 ──
        private void Launcher(float now, float dt, bool held, bool pressed, bool live)
        {
            bool vls = Type == AuxType.Vls;
            float cd = vls ? VlsCd : MicroCd;
            // 발사 중 (계획된 발수)
            while (plan.Count > 0 && now >= nextShot)
            {
                Debris d = plan[0];
                plan.RemoveAt(0);
                nextShot += vls ? 0.2f : 0.05f;
                if (d == null || !d.Alive) continue;
                if (vls) Launch(Muzzle(muzzleIx++), d, VlsDmg, 5f, 0.35f, 1.7f);
                else Launch(Muzzle(muzzleIx++), d, MicroDmg, 2.5f, 0.5f, 0.6f);
            }
            if (plan.Count > 0) { Ready = false; Bar01 = 0f; Status = "발사 중"; return; }
            Cooldown(now, cd, vls ? "준비 · 누르고 타겟팅 → 떼면 발사" : "준비 · 누르고 타겟팅 → 떼면 16발");
            if (locking)
            {
                Status = $"타겟팅 {locks.Count}/{MaxLocks} · 떼면 발사";
                if (!held || !live)
                {
                    locking = false;
                    acquiring.Clear();
                    locks.RemoveAll(x => x == null || !x.Alive);
                    if (!live) { locks.Clear(); return; }
                    if (locks.Count == 0) { Deny(); return; }
                    int n = vls ? 2 : MicroCount;
                    for (int i = 0; i < n; i++) plan.Add(locks[i % locks.Count]);
                    locks.Clear();
                    nextShot = now + 0.12f;
                    lastUse = now;
                    readyAt = now + cd;
                    Sfx.At("mt.hatch", transform.position, 0.8f, vls ? 1.3f : 1.5f);
                    return;
                }
                Acquire(dt, vls ? VlsLockTime : MicroLockTime);
                return;
            }
            if (pressed && live)
            {
                if (!Ready) { Deny(); return; }
                locking = true;
                locks.Clear();
                acquiring.Clear();
                Sfx.Play("ui.hover", 0.8f, 0.9f);
            }
        }

        // ( ) 안에 머무는 적을 하나씩 잠금 (VLS는 큰 적 먼저 1 · 마이크로는 8까지)
        private void Acquire(float dt, float lockTime)
        {
            float half = Mathf.Atan(Mathf.Tan(owner.AimFov * 0.5f * Mathf.Deg2Rad) * ConeK);
            float cosHalf = Mathf.Cos(half);
            Vector3 eye = owner.AimFrom, f = owner.AimDir;
            drop.Clear();
            foreach (KeyValuePair<Debris, float> kv in acquiring) drop.Add(kv.Key);
            foreach (Debris d in drop)
                if (d == null || !d.Threat || !InCone(d, eye, f, cosHalf)) acquiring.Remove(d);
            locks.RemoveAll(x => x == null || !x.Alive);
            if (locks.Count >= MaxLocks) return;
            Debris best = null;
            float bestS = float.MaxValue;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat || locks.Contains(d)) continue;
                if (d.Kind == TargetKind.Projectile && (Type == AuxType.Vls || !(d is EnemyShot es && es.Rocket))) continue;
                if (!InCone(d, eye, f, cosHalf)) continue;
                if (Type == AuxType.Vls)
                {
                    float sc = Vector3.Angle(f, d.transform.position - eye) - Mathf.Min(10f, d.Size * 0.6f) - (d.Elite ? 4f : 0f);
                    if (sc < bestS) { bestS = sc; best = d; }
                    continue;
                }
                acquiring.TryGetValue(d, out float pr);
                pr += dt / lockTime;
                if (pr < 1f) { acquiring[d] = pr; continue; }
                acquiring.Remove(d);
                locks.Add(d);
                Sfx.Play("ui.hover", 0.8f, 1.3f + locks.Count * 0.05f);
                if (locks.Count >= MaxLocks) return;
            }
            if (best != null)
            {
                // VLS: 가장 큰 적 하나에만 시간을 들여 잠금 (다른 적으로 바뀌면 처음부터)
                foreach (Debris d in drop) if (d != best) acquiring.Remove(d);
                acquiring.TryGetValue(best, out float pr);
                pr += dt / lockTime;
                if (pr < 1f) acquiring[best] = pr;
                else { acquiring.Remove(best); locks.Add(best); Sfx.Play("ui.select", 1f, 1.2f); }
            }
        }

        private static bool InCone(Debris d, Vector3 eye, Vector3 f, float cosHalf)
        {
            Vector3 to = d.transform.position - eye;
            float m = to.magnitude;
            return m > 2f && m <= MannedTurret.FarRange && Vector3.Dot(to / m, f) >= cosHalf;
        }

        private void Launch(Transform mz, Debris d, float dmg, float radius, float splash, float scale)
        {
            Vector3 dir = mz.forward;   // v060 앞으로 쏨 (VLS도 앞 덮개를 열고 정면 발사)
            float dist = Vector3.Distance(mz.position, d.transform.position);
            Missile m = Missile.Launch(mz.position, d, dmg * owner.RangeMul(dist), radius, splash, owner.Station, mMesh, mMats, scale, dir, dist / 55f + 2.5f);
            if (m != null) m.OnHit = owner.MissileHit;
            bool vls = Type == AuxType.Vls;
            PixelFx.Play(PixelFx.MuzzleFlash, mz.position, dir, (vls ? 0.9f : 0.5f) / 22f * WeaponFx.Scale, null, 1f, 1f, Blue);
            Sfx.At("mt.missile", mz.position, vls ? 1f : 0.6f, vls ? 0.85f : 1.25f);
        }

        // ── AUX_3 증설 기관포 ──
        private void Cannon(float now, bool held)
        {
            if (mag <= 0 && now >= readyAt) mag = CannonMag;
            Ready = mag > 0;
            Bar01 = mag > 0 ? mag / (float)CannonMag : Mathf.Clamp01(1f - (readyAt - now) / CannonReload);
            Status = mag > 0 ? $"{mag} / {CannonMag}" : $"재장전 {readyAt - now:0.0}초";
            if (!held || mag <= 0 || now < nextShot) return;
            nextShot = now + 1f / CannonRate;
            mag--;
            if (mag <= 0) { readyAt = now + CannonReload; Sfx.At("fp.magout", transform.position, 0.8f); }
            Transform mz = Muzzle(0);
            Vector3 from = mz.position;
            Vector3 dir = MannedTurret.Spread((owner.AimPoint - from).normalized, 0.9f);
            Vector3 to = from + dir * MannedTurret.FarRange;
            if (Physics.Raycast(from, dir, out RaycastHit h, MannedTurret.FarRange, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                to = h.point;
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d != null)
                {
                    float k = h.distance <= CannonRange ? 1f : Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(CannonRange, CannonRange * 3f, h.distance));
                    bool kill = d.HitFrom(CannonDmg * k, from, null);
                    if (!kill) d.Knock(dir * 0.5f);
                    owner.ReportHit(d, kill, h, dir);
                }
            }
            recoilKick = 0.08f;
            WeaponFx.Bullet(FireStyle.Gatling, from, to, mag % 3 == 0);
            WeaponFx.Flash(FireStyle.Gatling, mz, dir, 1.1f);
        }

        // ── AUX_4 능동 교란체 (v061 네 방향 한 발씩 · 4발 뒤 재장전) ──
        private void Jammer(float now, float dt, bool pressed)
        {
            active = jamShot >= 0 || clouds.Count > 0;
            if (active)
            {
                // 교란: 포탑 둘레 적 탄 흐트러뜨림 · 유도탄은 가장 가까운 구름으로
                Vector3 c = owner.Pivot != null ? owner.Pivot.position : transform.position;
                EnemyShot.Jam(c, JamRadius + 60f);
                if (clouds.Count > 0)
                {
                    float r2 = JamRadius * JamRadius;
                    foreach (Debris d in Debris.All)
                        if (d is EnemyShot es && es.Rocket && es.Alive && (es.transform.position - c).sqrMagnitude < r2) es.Decoy(NearestCloud(es.transform.position));
                }
            }
            if (jamShot >= 0)
            {
                Ready = false;
                Bar01 = jamShot / 4f;
                Status = $"교란탄 {jamShot + 1}/4";
                if (jamPause > 0f)
                {
                    jamPause -= dt;
                    if (jamPause <= 0f && ++jamShot >= 4) { jamShot = -1; readyAt = now + JamCd; lastUse = now; }
                    return;
                }
                // 그 방향을 거의 겨누면 잠깐 멈췄다가 쏨
                Transform b = pitch != null ? pitch : transform;
                if (Vector3.Angle(b.forward, JamDir(jamShot)) < 4f) jamSettle += dt; else jamSettle = 0f;
                if (jamSettle >= 0.05f) { FireChaff(); jamSettle = 0f; jamPause = JamHold; }
                return;
            }
            Ready = now >= readyAt;
            Bar01 = Ready ? 1f : Mathf.Clamp01(1f - (readyAt - now) / JamCd);
            float left = 0f;
            foreach (Cloud cl in clouds) left = Mathf.Max(left, cl.until - now);
            Status = Ready ? "준비 · 누르면 네 방향 4발" : left > 0f ? $"교란 중 {left:0.0}초 · 재장전" : $"재장전 {readyAt - now:0.0}초";
            if (!pressed) return;
            if (!Ready) { Deny(); return; }
            jamShot = 0;
            jamPause = jamSettle = 0f;
            Sfx.At("mt.hatch", transform.position, 0.6f, 1.7f);
        }

        private Vector3 NearestCloud(Vector3 p)
        {
            Vector3 best = clouds[0].p;
            float bd = float.MaxValue;
            foreach (Cloud cl in clouds)
            {
                float d = (cl.p - p).sqrMagnitude;
                if (d < bd) { bd = d; best = cl.p; }
            }
            return best;
        }

        // 한 발: 총구에서 채프탄 → JamFuse초 뒤 팡 (구름이 됨)
        private void FireChaff()
        {
            Transform mz = Muzzle(0);
            Transform b = pitch != null ? pitch : transform;
            Vector3 o = mz.position, dir = b.forward;
            chaff.Add(new Chaff { p = o, v = dir * JamShell, t = 0f });
            recoilKick = 0.12f;
            PixelFx.Play(PixelFx.MuzzleFlash, o, dir, 0.55f / 22f * WeaponFx.Scale, null, 1f, 1f, Color.Lerp(Blue, Color.white, 0.5f));
            GrayboxFx.Puff(o, dir * 3f, 0.3f, new Color(0.85f, 0.9f, 0.95f, 0.6f), 0.5f);
            Sfx.At("tur.light", o, 0.9f, 1.5f);
        }

        private void UpdateChaff(float dt)
        {
            for (int i = chaff.Count - 1; i >= 0; i--)
            {
                Chaff c = chaff[i];
                Vector3 np = c.p + c.v * dt;
                GrayboxFx.Line(c.p, np, new Color(1f, 0.85f, 0.55f), 0.1f, 0.08f);
                c.p = np;
                c.v *= 1f - 1.2f * dt;
                c.t += dt;
                if (c.t < JamFuse) continue;
                // 팡: 밝은 섬광 + 사방으로 불티 → 구름
                GrayboxFx.Burst(c.p, 1.1f, new Color(1f, 0.9f, 0.6f));
                PixelFx.Play(PixelFx.Starburst, c.p, Vector3.zero, 0.05f, null, 1.4f, 1f, new Color(1f, 0.85f, 0.5f));
                GrayboxFx.Ring(c.p, c.v.sqrMagnitude > 0.01f ? c.v.normalized : Vector3.up, 3.5f, Spark, 0.12f, 0.25f);
                for (int k = 0; k < 10; k++)
                    GrayboxFx.Puff(c.p, Random.onUnitSphere * Random.Range(4f, 8f), 0.18f, k % 3 == 0 ? Blue : Spark, 0.8f);   // 색은 둘만 (색마다 재질이 생김)
                Sfx.At("en.burst", c.p, 0.55f, 1.6f);
                float now = Time.time;
                clouds.Add(new Cloud { p = c.p, v = c.v * 0.12f, born = now, until = now + JamTime, next = now, nextFlare = now + 0.2f });
                chaff.RemoveAt(i);
            }
        }

        // 채프 구름: 천천히 퍼지며 떠다니고, 작은 은박 조각이 반짝임 · 플레어 불꽃이 가끔 · 끝날 땐 성겨짐
        private void UpdateClouds(float now, float dt)
        {
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                Cloud cl = clouds[i];
                if (now >= cl.until || dead) { clouds.RemoveAt(i); continue; }
                cl.p += cl.v * dt;
                float age = now - cl.born, rad = 3f + age * 0.7f, fade = Mathf.Clamp01((cl.until - now) / 1.5f);
                if (now >= cl.next)
                {
                    cl.next = now + Mathf.Lerp(0.2f, 0.06f, fade);
                    Vector3 q = cl.p + Random.insideUnitSphere * rad;
                    GrayboxFx.Puff(q, Random.insideUnitSphere * 0.6f, Random.Range(0.1f, 0.2f), Random.value < 0.7f ? Spark : Blue, Random.Range(0.25f, 0.5f));
                }
                if (now >= cl.nextFlare && fade > 0.3f)
                {
                    cl.nextFlare = now + Random.Range(0.35f, 0.6f);
                    PixelFx.Play(PixelFx.Starburst, cl.p + Random.insideUnitSphere * rad * 0.6f, Vector3.zero, 0.02f, null, 1.2f, 1f, new Color(1f, 0.85f, 0.5f));
                }
            }
        }

        // ── AUX_5 위상 방벽 ──
        private void Barrier(float now, float dt, bool held)
        {
            if (active)
            {
                energy -= dt / BarrierTime;
                if (!held || energy <= 0f) { energy = Mathf.Max(0f, energy); Off(); lastUse = now; Sfx.At("mt.hatch", transform.position, 0.5f, 1.6f); }
            }
            else
            {
                if (now - lastUse > 1f) energy = Mathf.Min(1f, energy + dt / BarrierRegen);
                if (held && !prevActiveDeny && energy > 0.15f) { active = true; Sfx.At("mt.charge", transform.position, 0.8f, 1.6f); }
                else if (held && energy <= 0.15f && !prevActiveDeny) { Deny(); prevActiveDeny = true; }
            }
            if (!held) prevActiveDeny = false;
            Ready = energy > 0.15f;
            Bar01 = energy;
            Status = active ? $"전개 중 {energy * BarrierTime:0.0}초" : energy >= 1f ? "준비 · 누르고 있으면 전개" : $"충전 {energy * 100f:0}%";
            if (!active) { ShowBarrier(false, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero); return; }
            Vector3 n = owner.AimDir.sqrMagnitude > 0.5f ? owner.AimDir.normalized : transform.forward;
            Vector3 r = Vector3.Cross(transform.up, n);
            if (r.sqrMagnitude < 1e-4f) r = transform.right;
            r.Normalize();
            Vector3 u = Vector3.Cross(n, r).normalized;
            Vector3 src = Muzzle(0).position;
            Vector3 c = (owner.Pivot != null ? owner.Pivot.position : src) + n * BarrierDist;   // v061 포탑 회전축 앞 (모듈 쪽으로 치우치지 않게 · 포탑이 다 가려짐)
            PhaseBarrier.Set(this, true, c, n, r, u, BarrierHalf);
            ShowBarrier(true, src, c, n, r, u);
        }
        private bool prevActiveDeny;
        private float absorbFlash, nextAbsorbFx, open01;

        public void Absorb(Vector3 p, float dmg)
        {
            energy = Mathf.Max(0f, energy - Mathf.Clamp(dmg / 600f, 0.002f, 0.25f));
            absorbFlash = 1f;
            if (Time.time < nextAbsorbFx) return;
            nextAbsorbFx = Time.time + 0.06f;
            PixelFx.Play(PixelFx.Hit, p, owner.AimDir, 0.12f, null, 1f, 1f, Blue);
            GrayboxFx.Ring(p, owner.AimDir, Mathf.Clamp(dmg * 0.02f, 0.8f, 3.5f), Blue, 0.12f, 0.2f);
            Sfx.At("hit.weak", p, 0.7f, 1.6f);
        }

        // v060 각진 방벽: 모듈 → 사각형 네 꼭짓점 레이저 · 테두리 · 반투명 면 (펼치는 동안 길이가 늘어남)
        private void ShowBarrier(bool on, Vector3 src, Vector3 c, Vector3 n, Vector3 r, Vector3 u)
        {
            if (!on)
            {
                open01 = 0f;
                if (barrier != null) barrier.SetActive(false);
                if (barrierLineRoot != null) barrierLineRoot.SetActive(false);
                return;
            }
            if (barrier == null)
            {
                if (barrierTex == null) barrierTex = GridTex();
                barrier = new GameObject("PhaseBarrier");
                barrier.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
                barrierMat = GB.AlphaUnlit(barrierTex, new Color(Blue.r, Blue.g, Blue.b, 0.6f));
                var mr = barrier.AddComponent<MeshRenderer>();
                mr.sharedMaterial = barrierMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                barrierLines = new LineRenderer[5];
                barrierLineRoot = new GameObject("PhaseBarrierLines");
                for (int i = 0; i < 5; i++)
                {
                    var lg = new GameObject(i < 4 ? "BarrierLaser" : "BarrierEdge");
                    lg.transform.SetParent(barrierLineRoot.transform, false);
                    var lr = lg.AddComponent<LineRenderer>();
                    lr.useWorldSpace = true;
                    lr.positionCount = i < 4 ? 2 : 5;
                    lr.loop = false;
                    lr.startWidth = lr.endWidth = i < 4 ? 0.12f : 0.25f;
                    BeamTex.Apply(lr, i < 4 ? BeamTex.Style.Beam : BeamTex.Style.Soft, new Color(0.45f, 0.8f, 1f), 1.5f, 6f);
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    barrierLines[i] = lr;
                }
            }
            barrier.SetActive(true);
            barrierLineRoot.SetActive(true);
            open01 = Mathf.MoveTowards(open01, 1f, Time.deltaTime * 6f);
            float e = open01 * open01 * (3f - 2f * open01);
            Vector3 cc = Vector3.Lerp(src, c, e);
            float h = BarrierHalf * e;
            barrier.transform.SetPositionAndRotation(cc, Quaternion.LookRotation(n, u));
            barrier.transform.localScale = new Vector3(h * 2f, h * 2f, 1f);
            Vector3[] k = { cc + (r + u) * h, cc + (-r + u) * h, cc + (-r - u) * h, cc + (r - u) * h };
            for (int i = 0; i < 4; i++) { barrierLines[i].SetPosition(0, src); barrierLines[i].SetPosition(1, k[i]); }
            LineRenderer edge = barrierLines[4];
            for (int i = 0; i < 5; i++) edge.SetPosition(i, k[i % 4]);
            absorbFlash = Mathf.MoveTowards(absorbFlash, 0f, Time.deltaTime * 4f);
            float a = 0.42f + 0.08f * Mathf.Sin(Time.time * 9f) + 0.35f * absorbFlash;
            barrierMat.SetColor("_BaseColor", new Color(Blue.r + absorbFlash * 0.4f, Blue.g + absorbFlash * 0.2f, 1f, a * (energy < 0.25f ? 0.6f : 1f)));
        }

        private static Mesh QuadMesh()
        {
            var m = new Mesh { name = "BarrierQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // 각진 격자 + 밝은 테두리 (도트 128px)
        private static Texture2D GridTex()
        {
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PhaseBarrierGrid" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(N - 1 - x, N - 1 - y));
                    float a = 0.14f;
                    if (x % 16 == 0 || y % 16 == 0) a = 0.3f;
                    if (e < 3) a = 0.85f; else if (e < 6) a = 0.4f;
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ── AUX_6 EMP 방전기 ──
        private void Emp(float now, bool pressed)
        {
            if (charging)
            {
                Ready = false;
                Bar01 = Mathf.Clamp01(1f - (chargeAt - now) / EmpCharge);
                Status = "충전 중";
                if (Random.value < 0.5f)
                {
                    Vector3 p = Muzzle(0).position;
                    GrayboxFx.Zap(p, p + Random.onUnitSphere * Random.Range(0.6f, 1.6f), Random.value < 0.5f ? Blue : Color.white, 0.05f, 0.06f);
                }
                if (now < chargeAt) return;
                charging = false;
                Pulse();
                readyAt = now + EmpCd;
                return;
            }
            Cooldown(now, EmpCd, "준비 · 주변 적 무력화");
            if (!pressed) return;
            if (!Ready) { Deny(); return; }
            charging = true;
            chargeAt = now + EmpCharge;
            Sfx.At("mt.charge", transform.position, 1f, 1.4f);
        }

        private void Pulse()
        {
            Vector3 c = owner.Pivot.position;
            Vector3 up = transform.up;
            for (int i = 1; i <= 4; i++) GrayboxFx.Ring(c, up, EmpRadius * i / 4f, new Color(Blue.r, Blue.g, Blue.b, 1f - i * 0.18f), 0.6f, 0.25f + i * 0.08f);
            PixelFx.Play(PixelFx.Starburst, c, Vector3.zero, 0.12f, null, 1f, 1f, Blue);
            Sfx.At("exp.mid", c, 1f, 1.5f);
            Sfx.At("en.burst", c, 1f, 0.7f);
            float r2 = EmpRadius * EmpRadius;
            tmp.Clear();
            tmp.AddRange(Debris.All);
            int hit = 0;
            foreach (Debris d in tmp)
            {
                if (d == null || !d.Alive) continue;
                Vector3 to = d.transform.position - c;
                if (to.sqrMagnitude > r2) continue;
                if (d is EnemyShot es) { es.Fizzle(); continue; }
                if (!(d is Enemy e)) continue;
                hit++;
                e.Stun(EmpStun);
                GrayboxFx.Zap(c + up * 1.5f, d.transform.position, new Color(Blue.r, Blue.g, Blue.b, 0.8f), 0.08f, 0.15f);
                bool kill = d.HitFrom(EmpDmg, c, null);
                if (!kill) d.Knock(to.normalized * 5f);   // 외벽에 붙은 침투병·드론은 떨어져 나감
                else owner.Station.AddModuleKill();
            }
            if (hit > 0) MannedTurret.MarkHit(false, false);
        }
    }
}
