using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v054 유인 포탑 (사령부 윗면 1기) — 3종. v055: 사령부에 탑승해 직접 조종하면 Manned
    //  v056 사람이 안 타면 수납 (캐노피 열림 · 무장 포드가 동체에 붙음 · 쏘지 않음). 타면 캐노피 닫힘 → 포드 전개 → 사격
    //       A 미사일·B 개틀링·C 레일건(v057) 모두 사용자 모델 (TurretModel). A·B는 Lv3부터 강화판(MK2, B는 4연 개틀링) · C는 수납 때 포신이 뒤로
    //  - 다중 추적 미사일 (v058): 조준점 둘레 넓은 원 안에 들어온 위협을 저절로 잠금 (하나에 0.3초, 최대 5 + Lv개)
    //      → 첫 잠금 뒤 1.4초가 지나거나 다 차거나 좌클릭하면 '조준 완료' → 포드 18발을 잠근 표적들에 나눠 쏟아부음 · 다 쏘면 Rate초 재장전
    //  - 실탄 탄막: 쌍열 개틀링, 초당 Rate발을 번갈아 · 가까운 위협(적 미사일 포함) 먼저 · 포신 묶음이 돎
    //  - 대구경 레일건: 큰 적(보스·엘리트) 먼저, 1.5초 충전(레일 발광이 밝아짐) → 일직선 위 모두 관통 (지날 때마다 -15%, 정면 장갑 무시)
    //  동력이 없거나 잔해면 쉼 (포신이 천천히 앞으로)
    //  v058 파손 외형: 중파(잔해) = 동체가 기울고 포드·포신·캐노피가 뒤틀림 · 대파(떨어져 나감) = 포드·포신·캐노피가 따로 날아감
    //  v058 아래로 30°까지 겨눔 (사령부 윗면 가장자리 위로 지나감) · 개틀링 총구 화염 1.5배
    public class MannedTurret : MonoBehaviour
    {
        public const float RailCharge = 1.5f, RailFalloff = 0.15f;
        public const float MaxDown = 30f;   // v058 수평 아래로 겨눌 수 있는 각 (사수 시점 카메라도 같음)
        // 개틀링은 포신이 길어 23°부터 사령부 윗면에 닿음 → 22°까지 (미사일·레일건은 30°에서도 윗면 위로 지나감)
        public float DownLimit => Kind == ModuleType.MannedGatling ? 22f : MaxDown;
        private static readonly TechNode RailNode = new TechNode { Code = "MT03", Fire = FireStyle.Rail };
        private static readonly Color Cyan = new Color(0.45f, 0.95f, 1f);

        public ModuleType Kind { get; private set; }
        public bool Manned { get; set; }          // v055 플레이어가 조종 중 (AimPoint · Trigger를 씀)
        public Vector3 AimPoint { get; set; }
        public bool Trigger { get; set; }
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / RailCharge) : 0f;
        public float Reload01 => Kind == ModuleType.MannedGatling ? 1f : Mathf.Clamp01(1f - (nextFire - Time.time) / Mathf.Max(0.1f, Interval));
        // v058 미사일 잠금 (HUD가 그림)
        public enum Salvo { Ready, Locking, Complete, Firing, Reload }
        public Salvo MissileState => mState;
        public IReadOnlyList<Debris> Locked => locks;
        public IReadOnlyDictionary<Debris, float> Acquiring => acquiring;
        public int MaxLocks => 5 + Lv;
        public int SalvoLeft => salvo.Count;
        public float CompleteT => mState == Salvo.Complete ? Mathf.Clamp01(1f - (completeAt - Time.time) / CompleteDelay) : mState == Salvo.Firing ? 1f : 0f;
        public float LockWindow01 => mState == Salvo.Locking ? Mathf.Clamp01(1f - (lockEnd - Time.time) / LockWindow) : 0f;
        public int ShotsAt(Debris d) { int n = 0; foreach (Debris x in salvoPlan) if (x == d) n++; return n; }
        public const float LockK = 0.42f;   // 잠금 원 반지름 = 화면 세로 절반 × LockK (시야각과 무관하게 같은 크기)
        public const float LockTime = 0.3f, LockWindow = 1.4f, CompleteDelay = 0.45f, SalvoGap = 0.05f, MissileDmgMul = 0.4f;
        public const int SalvoSize = 18;
        // OrbitCamera(사수 시점)가 매 프레임 넣음: 카메라 자리·방향·세로 시야각
        public Vector3 AimFrom { get; set; }
        public Vector3 AimDir { get; set; }
        public float AimFov { get; set; } = 55f;
        public bool Wrecked => wrecked;
        // v055 사수 시점 (OrbitCamera.View.Gun)
        public static MannedTurret Active { get; private set; }
        public Transform Pivot => rig.pitch;
        public float RangeM => Range;
        public bool Live => sec != null && sec.Station != null && !sec.Station.Dead && sec.Operational;
        public string Name => sec != null ? sec.Def.Name : "";
        public float CamUp => rig.model != null ? (Kind == ModuleType.MannedRail ? 6.2f : 5.4f) : Kind == ModuleType.MannedRail ? 4.8f : 3.8f;   // v057 모델 1.5배
        public float CamBack => rig.model != null ? (Kind == ModuleType.MannedRail ? 18.3f : 12.5f) : Kind == ModuleType.MannedRail ? 12.5f : 9f;   // v058 레일건 포신 축이 약실(2.3m 앞)로 옮겨 그만큼 뒤로
        // v057 사거리 제한 없음: 유효 사거리(Range)를 넘으면 피해가 줄어듦 (3배 거리에서 40%) · 표적은 FarRange까지
        public const float FarRange = 600f;
        public float RangeMul(float dist) => dist <= Range ? 1f : Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(Range, Range * 3f, dist));
        // v057 개틀링 과열: 쏠수록 열이 오름 (약 3.8초 연사면 과열) → 과열되면 35% 아래로 식을 때까지 못 쏨
        public float Heat01 => heat;
        public bool Overheated => overheated;
        private float heat, lastHeatShot = -99f;
        private bool overheated;
        private const float HeatSeconds = 3.8f, CoolPerSec = 0.42f, CoolDelay = 0.3f, HeatRecover = 0.35f;
        // v057 선외 활동에서 F로 탈 때 · 내릴 때 설 자리 (캐노피 옆)
        public Vector3 ExitPoint => rig.yaw != null ? rig.yaw.position + rig.yaw.right * 3.2f + transform.up * 2.2f : transform.position + transform.up * 3f;
        public StationSection Section => sec;
        public float Cooldown01 => Kind == ModuleType.MannedGatling ? 1f : Mathf.Clamp01(1f - (nextFire - Time.time) / Mathf.Max(0.1f, Interval));

        private StationSection sec;
        private ModuleFactory.MannedRig rig;
        private Debris target;
        private float nextFire, nextScan, chargeStart, spinSpeed, nextSalvoShot;
        private bool charging;
        private int barrel, muzzleIx;
        private readonly List<Debris> locks = new List<Debris>();
        private readonly Dictionary<Debris, float> acquiring = new Dictionary<Debris, float>();
        private readonly List<Debris> salvo = new List<Debris>(), salvoPlan = new List<Debris>(), drop = new List<Debris>();
        private Salvo mState = Salvo.Ready;
        private float lockEnd, completeAt;
        private bool trigPrev;
        // v058 파손
        private bool wrecked;
        private float wreckPitch, wreckYaw;
        private Quaternion wreckTilt = Quaternion.identity;
        private readonly List<Debris> tmp = new List<Debris>();
        private Material[] glowMats;
        private Color[] glowBase;
        // v056 수납: 사람이 안 타면 캐노피가 열리고 무장 포드가 동체 쪽으로 붙음 (쏘지 않음). 타면 캐노피 닫힘 → 포드 전개 → 사격
        public const float CanopyOpen = 65f, DeployTime = 1.4f;
        public float Deploy01 => deploy;
        private float deploy;
        private Vector3 podLRest, podRRest, barrelRest;
        private readonly List<Material> owned = new List<Material>();   // v057 이 포탑만의 재질 복사본 (발광 조절)
        private int shownLevel;
        private bool missilesHidden;
        private Mesh missileMesh;
        private Material[] missileMats;

        private int Lv => Mathf.Clamp(sec.Level, 1, ModuleDefs.MaxLevel) - 1;
        private float Range => sec.Def.Range[Lv];
        private float Damage => sec.Def.Stat[Lv];
        private float Interval => Kind == ModuleType.MannedGatling ? 1f / Mathf.Max(1f, sec.Def.Rate[Lv]) : sec.Def.Rate[Lv];

        public void Init(StationSection s, ModuleFactory.MannedRig r, ModuleType t)
        {
            sec = s; rig = r; Kind = t;
            Active = this;
            shownLevel = s.Level;
            nextFire = Time.time + 2f;
            Bind();
            Animate(0f);   // 처음엔 수납
        }

        // 모델에 맞춰 기억해 둘 것 (처음 · 강화판으로 바꾼 뒤)
        private void Bind()
        {
            foreach (Material m in owned) if (m != null) Destroy(m);
            owned.Clear();
            var gl = new List<Material>();
            if (rig.glow != null)
                foreach (Renderer g in rig.glow)
                {
                    if (g == null) continue;
                    Material m = g.material;   // 이 포탑만의 복사본 (레일 충전 발광)
                    owned.Add(m);
                    gl.Add(m);
                    if (g.GetComponent<NoTint>() == null) g.gameObject.AddComponent<NoTint>();
                }
            if (rig.barrel != null)   // v057 레일건 모델: 포신의 발광 재질(레일·아크)을 충전에 맞춰 밝힘
                foreach (MeshRenderer mr in rig.barrel.GetComponentsInChildren<MeshRenderer>())
                {
                    Material[] inst = mr.materials;
                    owned.AddRange(inst);
                    foreach (Material m in inst) if (m != null && m.IsKeywordEnabled("_EMISSION")) gl.Add(m);
                }
            glowMats = gl.ToArray();
            glowBase = new Color[glowMats.Length];
            for (int i = 0; i < glowMats.Length; i++) glowBase[i] = glowMats[i].HasProperty("_EmissionColor") ? glowMats[i].GetColor("_EmissionColor") : Color.white;
            if (rig.podL != null) podLRest = rig.podL.localPosition;
            if (rig.podR != null) podRRest = rig.podR.localPosition;
            if (rig.barrel != null) barrelRest = rig.barrel.localPosition;
            missileMesh = null; missileMats = null;
            if (rig.model != null) TurretModel.Missile(rig.model, out missileMesh, out missileMats);
            missilesHidden = false;
            ClearSalvo();
            muzzleIx = barrel = 0;
        }

        // v057 레벨이 오르면 (StationSection.ApplyTier) 강화판 모델로 (A·B는 Lv3부터)
        public void Restyle()
        {
            if (sec == null || sec.Level == shownLevel) return;
            shownLevel = sec.Level;
            if (rig.model == null) return;
            if (!ModuleFactory.SwapMannedModel(Kind, TurretModel.CodeOf(Kind, sec.Level), ref rig)) return;
            Bind();
            Animate(0f);
            sec.RefreshParts();
        }

        private static float Smooth(float x) => x * x * (3f - 2f * x);

        // 캐노피 → 포드 순서로 전개 (수납은 거꾸로)
        private void Animate(float dt)
        {
            if (wrecked) return;   // v058 잔해: 뒤틀린 자세 그대로 (OnWreck)
            bool want = Manned && sec != null && sec.Station != null && !sec.Station.Dead && sec.Operational;
            float prev = deploy;
            deploy = Mathf.MoveTowards(deploy, want ? 1f : 0f, dt / DeployTime);
            if (dt > 0f && rig.yaw != null && ((prev <= 0f && deploy > 0f) || (prev >= 1f && deploy < 1f))) Sfx.At("mt.hatch", rig.yaw.position);
            float hatch = Smooth(Mathf.Clamp01(deploy * 2f)), pods = Smooth(Mathf.Clamp01(deploy * 2f - 1f));
            if (rig.canopy != null) rig.canopy.localRotation = Quaternion.Euler(-CanopyOpen * (1f - hatch), 0f, 0f);
            if (rig.podL != null) rig.podL.localPosition = podLRest + Vector3.right * (rig.stowIn * (1f - pods));
            if (rig.podR != null) rig.podR.localPosition = podRRest - Vector3.right * (rig.stowIn * (1f - pods));
            if (rig.barrel != null) rig.barrel.localPosition = barrelRest - Vector3.forward * (rig.stowBack * (1f - pods));   // v057 레일건 포신
        }

        // 일제 사격이 끝나고 장전되면 포드 안 미사일을 다시 보임
        private void RefillMissiles(float now)
        {
            if (!missilesHidden || rig.missiles == null || wrecked || mState == Salvo.Firing || mState == Salvo.Complete || now < nextFire) return;
            foreach (Transform m in rig.missiles) if (m != null) m.gameObject.SetActive(true);
            missilesHidden = false;
        }

        void Update()
        {
            if (sec == null || sec.Station == null || rig.yaw == null) return;
            Station st = sec.Station;
            bool live = !st.Dead && sec.Operational;
            float now = Time.time;
            if (wrecked) { charging = false; Glow(0f); SpinBarrels(false); WreckPose(); return; }   // v058 잔해: 기운 채로 멈춤
            Animate(Time.deltaTime);
            RefillMissiles(now);
            if (mState == Salvo.Reload && now >= nextFire) mState = Salvo.Ready;
            if (now - lastHeatShot > CoolDelay) heat = Mathf.Max(0f, heat - CoolPerSec * Time.deltaTime);   // v057 식음
            if (overheated && heat <= HeatRecover) overheated = false;
            // v056 사람이 안 타면 수납 (쏘지 않음) · 전개가 끝나야 사격
            if (!live || !Manned || deploy < 1f) { charging = false; AbortSalvo(now); Rest(); Glow(0f); SpinBarrels(false); return; }

            if (now >= nextScan) { nextScan = now + 0.25f; target = Pick(); }
            Vector3 aim = Manned ? AimPoint : target != null ? target.transform.position : Vector3.zero;
            bool has = Manned || target != null;
            float turn = Kind == ModuleType.MannedGatling ? 220f : Kind == ModuleType.MannedMissile ? 110f : 45f;
            if (Manned) turn *= 2f;   // v055 사람이 조종하면 더 빨리 돎
            float err = has ? AimAt(aim, turn) : Rest();

            switch (Kind)
            {
                case ModuleType.MannedMissile: Missiles(now); break;
                case ModuleType.MannedGatling: Gatling(now, has && err < 8f && (!Manned || Trigger)); break;
                default: Rail(now, has && err < 3f && (!Manned || Trigger)); break;
            }
        }

        // ── 표적: 다가오는 위협 중 이 포탑 사거리 안. 미사일·개틀링 = 정거장에 가까운 것 먼저(적 미사일 포함) / 레일건 = 큰 적 먼저 ──
        private Debris Pick()
        {
            Vector3 c = sec.Station.transform.position, p = rig.pitch.position;
            float r2 = FarRange * FarRange, best = float.MaxValue;
            Debris pick = null;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat) continue;
                bool proj = d.Kind == TargetKind.Projectile;
                if (proj && (Kind == ModuleType.MannedRail || !(d is EnemyShot es && es.Rocket))) continue;
                Vector3 dp = d.transform.position;
                if ((dp - p).sqrMagnitude > r2) continue;   // v057 FarRange
                float score = (dp - c).sqrMagnitude;
                if (Kind == ModuleType.MannedRail) score = d.Kind == TargetKind.Enemy ? -d.Size * 1000f - (d.Elite ? 1e6f : 0f) : score + (d.IsChunk ? 0f : 1e5f);
                else if (proj) score *= 0.25f;   // 미사일은 급함
                if (score < best) { best = score; pick = d; }
            }
            return pick;
        }

        private float AimAt(Vector3 at, float degPerSec)
        {
            Vector3 up = sec.Station.transform.up;
            Vector3 to = at - rig.pitch.position;
            Vector3 flat = Vector3.ProjectOnPlane(to, up);
            if (flat.sqrMagnitude > 1e-4f)
                rig.yaw.rotation = Quaternion.RotateTowards(rig.yaw.rotation, Quaternion.LookRotation(flat, up), degPerSec * Time.deltaTime);
            float pitch = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(to, up), flat.magnitude) * Mathf.Rad2Deg, -DownLimit, 85f);   // v058 아래로 30°까지 (예전 8°, 개틀링 22°)
            rig.pitch.localRotation = Quaternion.RotateTowards(rig.pitch.localRotation, Quaternion.Euler(-pitch, 0f, 0f), degPerSec * Time.deltaTime);
            return Vector3.Angle(rig.pitch.forward, to);
        }

        private float Rest()
        {
            // v056 수납 자세: 포신 수평 · 동체는 앞(받침 기준)으로
            rig.pitch.localRotation = Quaternion.RotateTowards(rig.pitch.localRotation, Quaternion.Euler(rig.model != null ? 0f : -8f, 0f, 0f), 30f * Time.deltaTime);
            if (rig.model != null && rig.yaw.parent != null) rig.yaw.localRotation = Quaternion.RotateTowards(rig.yaw.localRotation, Quaternion.identity, 40f * Time.deltaTime);
            SpinBarrels(false);
            return 180f;
        }

        // ── 다중 추적 미사일 (v058): 원 안 위협 저절로 잠금 → 조준 완료 → 18발 나눠 쏨 → 재장전 ──
        private void ClearSalvo()
        {
            locks.Clear();
            acquiring.Clear();
            salvo.Clear();
            salvoPlan.Clear();
            if (mState != Salvo.Reload) mState = Salvo.Ready;
        }

        // 사람이 내리거나 멈추면: 쏘던 중이면 남은 발은 버리고 재장전 · 잠그던 중이면 처음부터
        private void AbortSalvo(float now)
        {
            if (mState == Salvo.Firing || mState == Salvo.Complete)
            {
                bool fired = mState == Salvo.Firing;
                locks.Clear(); acquiring.Clear(); salvo.Clear(); salvoPlan.Clear();
                mState = fired ? Salvo.Reload : Salvo.Ready;
                if (fired) nextFire = now + Interval;
                return;
            }
            if (mState != Salvo.Reload) ClearSalvo();
        }

        private bool InCone(Debris d, float cosHalf)
        {
            Vector3 to = d.transform.position - AimFrom;
            float m = to.magnitude;
            return m > 1f && m <= FarRange && Vector3.Dot(to / m, AimDir) >= cosHalf;
        }

        private void Missiles(float now)
        {
            bool click = Trigger && !trigPrev;
            trigPrev = Trigger;
            locks.RemoveAll(d => d == null || !d.Threat);
            switch (mState)
            {
                case Salvo.Reload:
                    return;
                case Salvo.Ready:
                case Salvo.Locking:
                {
                    float half = Mathf.Atan(Mathf.Tan(AimFov * 0.5f * Mathf.Deg2Rad) * LockK);
                    float cosHalf = Mathf.Cos(half), dt = Time.deltaTime;
                    // 원 안에 머무는 위협은 0.3초면 잠김 (여럿 동시에) · 원을 벗어나면 진행이 줄어듦
                    drop.Clear();
                    foreach (KeyValuePair<Debris, float> kv in acquiring) drop.Add(kv.Key);
                    foreach (Debris d in drop)
                    {
                        if (d == null || !d.Threat) { acquiring.Remove(d); continue; }
                        if (!InCone(d, cosHalf)) { float v = acquiring[d] - dt * 2f / LockTime; if (v <= 0f) acquiring.Remove(d); else acquiring[d] = v; }
                    }
                    if (locks.Count < MaxLocks)
                        foreach (Debris d in Debris.All)
                        {
                            if (d == null || !d.Threat || locks.Contains(d)) continue;
                            if (d.Kind == TargetKind.Projectile && !(d is EnemyShot es && es.Rocket)) continue;
                            if (!InCone(d, cosHalf)) continue;
                            acquiring.TryGetValue(d, out float pr);
                            pr += dt / LockTime;
                            if (pr < 1f) { acquiring[d] = pr; continue; }
                            acquiring.Remove(d);
                            locks.Add(d);
                            Sfx.Play("ui.hover", 0.9f, 1.25f + locks.Count * 0.06f);
                            if (mState == Salvo.Ready) { mState = Salvo.Locking; lockEnd = now + LockWindow; }
                            if (locks.Count >= MaxLocks) break;
                        }
                    if (mState == Salvo.Locking && locks.Count == 0) { mState = Salvo.Ready; return; }
                    if (mState == Salvo.Locking && (locks.Count >= MaxLocks || now >= lockEnd || click))
                    {
                        // 조준 완료: 18발을 표적마다 고르게 (돌려 가며) 나눔
                        mState = Salvo.Complete;
                        completeAt = now + CompleteDelay;
                        acquiring.Clear();
                        salvoPlan.Clear();
                        for (int i = 0; i < SalvoSize; i++) salvoPlan.Add(locks[i % locks.Count]);
                        Sfx.Play("ui.select", 1f, 1.3f);
                    }
                    return;
                }
                case Salvo.Complete:
                    if (now < completeAt) return;
                    mState = Salvo.Firing;
                    salvo.Clear();
                    salvo.AddRange(salvoPlan);
                    nextSalvoShot = now;
                    return;
                case Salvo.Firing:
                    while (salvo.Count > 0 && now >= nextSalvoShot)
                    {
                        nextSalvoShot += SalvoGap;
                        Debris d = salvo[0];
                        salvo.RemoveAt(0);
                        if (d == null || !d.Threat) d = locks.Count > 0 ? locks[muzzleIx % locks.Count] : null;   // 먼저 터진 표적 몫은 남은 표적에게
                        if (d == null) { salvo.Clear(); break; }
                        int mi = muzzleIx++ % rig.muzzles.Length;
                        Transform mz = rig.muzzles[mi];
                        float dist = Vector3.Distance(mz.position, d.transform.position);
                        Missile.Launch(mz.position, d, Damage * MissileDmgMul * RangeMul(dist), 3.5f, 0.6f, sec.Station, missileMesh, missileMats, 1.3f, mz.forward, dist / 60f + 2f);
                        if (rig.missiles != null && rig.missiles.Length > 0 && rig.missiles == rig.muzzles) { mz.gameObject.SetActive(false); missilesHidden = true; }
                        PixelFx.Play(PixelFx.MuzzleFlash, mz.position, mz.forward, 0.7f / 22f * WeaponFx.Scale, null);
                        Sfx.At("mt.missile", mz.position, 0.8f);
                    }
                    if (salvo.Count > 0) return;
                    locks.Clear();
                    salvoPlan.Clear();
                    mState = Salvo.Reload;
                    nextFire = now + Interval;
                    return;
            }
        }

        // ── 실탄 탄막 ──
        private void Gatling(float now, bool fire)
        {
            if (overheated) fire = false;   // v057 과열: 식을 때까지 못 쏨
            SpinBarrels(fire);
            if (!fire || now < nextFire || spinSpeed < 900f) return;
            nextFire = now + Interval;
            lastHeatShot = now;
            heat = Mathf.Min(1f, heat + Interval / HeatSeconds);
            if (heat >= 1f && !overheated) { overheated = true; Sfx.At("ui.deny", rig.pitch.position); }
            Transform mz = rig.muzzles[barrel++ % rig.muzzles.Length];
            Vector3 from = mz.position;
            Vector3 aimAt = Manned ? AimPoint : target != null ? target.transform.position : from + mz.forward * Range;
            Vector3 dir = (aimAt + Random.insideUnitSphere * 0.5f - from).normalized;
            Vector3 to = from + dir * FarRange;
            if (Physics.Raycast(from, dir, out RaycastHit h, FarRange, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                to = h.point;
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d != null)
                {
                    if (d.HitFrom(Damage * RangeMul(h.distance), from, null)) sec.Station.AddModuleKill();
                    else d.Knock(dir * 0.4f);
                    WeaponFx.HitSpark(h.point, dir, 0.8f);
                }
            }
            else if (!Manned && target != null && (target.transform.position - from).sqrMagnitude <= Range * Range)
            {
                // 레이가 작은 표적을 비켜 가도 포탑 판정은 맞힘 (요격 포탑과 같음)
                to = target.transform.position;
                if (target.HitFrom(Damage, from, null)) { sec.Station.AddModuleKill(); target = null; }
            }
            WeaponFx.Bullet(FireStyle.Gatling, from, to, barrel % 3 == 0);
            WeaponFx.Flash(FireStyle.Gatling, mz, dir, 1.5f);   // v058 화염 1.5배
        }

        private void SpinBarrels(bool fire)
        {
            spinSpeed = Mathf.MoveTowards(spinSpeed, fire ? 1440f : 0f, (fire ? 2400f : 900f) * Time.deltaTime);
            if (spinSpeed <= 0f) return;
            float a = spinSpeed * Time.deltaTime;
            if (rig.spinL != null) rig.spinL.Rotate(0f, 0f, a, Space.Self);
            if (rig.spinR != null) rig.spinR.Rotate(0f, 0f, -a, Space.Self);
            if (rig.spinL2 != null) rig.spinL2.Rotate(0f, 0f, -a, Space.Self);   // v057 4연: 위 묶음은 반대로
            if (rig.spinR2 != null) rig.spinR2.Rotate(0f, 0f, a, Space.Self);
        }

        // ── 대구경 레일건 ──
        private void Rail(float now, bool ready)
        {
            if (!charging)
            {
                Glow(Mathf.Clamp01(1f - (nextFire - now) / Mathf.Max(0.1f, Interval)) * 0.35f);
                if (!ready || now < nextFire) return;
                charging = true;
                chargeStart = now;
                Sfx.At("mt.charge", rig.pitch.position);
                return;
            }
            float c = Charge01;
            Glow(0.35f + c * 1.6f);
            if (c < 1f) return;
            charging = false;
            nextFire = now + Interval;
            Transform mz = rig.muzzles[0];
            Vector3 from = mz.position, dir = mz.forward, end = from + dir * FarRange;   // v057 사거리 제한 없음
            // 정거장에 막히면 그 자리까지
            if (Physics.Raycast(from, dir, out RaycastHit wall, FarRange, GB.StationMask, QueryTriggerInteraction.Ignore)) end = wall.point;
            float len = Vector3.Distance(from, end), dmg = Damage;
            tmp.Clear();
            tmp.AddRange(Debris.All);
            tmp.Sort((a, b) => (a == null ? 0f : Vector3.Dot(a.transform.position - from, dir)).CompareTo(b == null ? 0f : Vector3.Dot(b.transform.position - from, dir)));
            foreach (Debris o in tmp)
            {
                if (o == null || o.Hp01 <= 0f) continue;
                Vector3 rel = o.transform.position - from;
                float along = Vector3.Dot(rel, dir), rad = o.Size * 0.6f + 0.6f;
                if (along < 0f || along > len || (rel - dir * along).sqrMagnitude > rad * rad) continue;
                if (o.HitFrom(dmg * RangeMul(along), from, RailNode)) sec.Station.AddModuleKill();
                dmg *= 1f - RailFalloff;
            }
            WeaponFx.Beam(from, end, 1.1f, Cyan, 0.45f);
            WeaponFx.Beam(from, end, 0.35f, Color.white, 0.3f);
            GrayboxFx.Ring(end, -dir, 1.6f, Cyan, 0.08f, 0.3f);
            PixelFx.Play(PixelFx.Starburst, from, Vector3.zero, 0.06f, null, 1.2f, 1f, Cyan);
            Sfx.At("tur.rail", from, 1.4f, 0.65f);
            Glow(0f);
        }

        private void Glow(float k)
        {
            if (glowMats == null) return;
            for (int i = 0; i < glowMats.Length; i++)
                if (glowMats[i] != null && glowMats[i].HasProperty("_EmissionColor")) glowMats[i].SetColor("_EmissionColor", glowBase[i] * (0.6f + k));
        }

        // ── v058 파손 외형 (StationSection.Wreck·Restore·Detach가 부름) ──
        //  중파: 동체가 한쪽으로 기울고 포신이 처짐 · 포드 하나는 크게, 다른 하나는 조금 뒤틀림 · 개틀링 포신 휨 · 레일건 포신 휘고 반쯤 밀려 들어감
        //        캐노피는 반쯤 열린 채 걸림 · 미사일 몇 발이 빠져나감. 수리로 다 채우면 원래대로
        public void OnWreck()
        {
            if (wrecked || rig.yaw == null) return;
            wrecked = true;
            charging = false;
            ClearSalvo();
            int side = Random.value < 0.5f ? -1 : 1;
            wreckYaw = Random.Range(-35f, 35f);
            wreckTilt = Quaternion.Euler(Random.Range(-5f, 5f), 0f, side * Random.Range(5f, 9f));
            wreckPitch = Random.Range(10f, 18f);
            Transform big = side < 0 ? rig.podL : rig.podR, small = side < 0 ? rig.podR : rig.podL;
            if (big != null)
            {
                big.localRotation = Quaternion.Euler(Random.Range(14f, 26f), Random.Range(-10f, 10f), -side * Random.Range(16f, 30f));
                big.localPosition += new Vector3(side * 0.12f, -0.18f, -0.1f);
            }
            if (small != null) small.localRotation = Quaternion.Euler(Random.Range(4f, 9f), Random.Range(-5f, 5f), side * Random.Range(4f, 10f));
            foreach (Transform sp in new[] { rig.spinL, rig.spinR, rig.spinL2, rig.spinR2 })
                if (sp != null && Random.value < 0.6f) sp.localRotation = Quaternion.Euler(Random.Range(5f, 12f), Random.Range(-9f, 9f), Random.Range(0f, 360f));
            if (rig.barrel != null)
            {
                rig.barrel.localRotation = Quaternion.Euler(Random.Range(4f, 9f), Random.Range(-7f, 7f), Random.Range(-12f, 12f));
                rig.barrel.localPosition = barrelRest - Vector3.forward * (rig.stowBack * 0.45f);
            }
            if (rig.canopy != null) rig.canopy.localRotation = Quaternion.Euler(-Random.Range(22f, 40f), 0f, Random.Range(-7f, 7f));
            if (rig.missiles != null)
                foreach (Transform m in rig.missiles) if (m != null && Random.value < 0.4f) { m.gameObject.SetActive(false); missilesHidden = true; }
        }

        private void WreckPose()
        {
            float k = 1f - Mathf.Exp(-3f * Time.deltaTime);
            if (rig.yaw.parent != null) rig.yaw.localRotation = Quaternion.Slerp(rig.yaw.localRotation, Quaternion.Euler(0f, wreckYaw, 0f) * wreckTilt, k);
            rig.pitch.localRotation = Quaternion.Slerp(rig.pitch.localRotation, Quaternion.Euler(wreckPitch, 0f, 0f), k);
        }

        public void OnRestore()
        {
            if (!wrecked) return;
            wrecked = false;
            foreach (Transform t in new[] { rig.podL, rig.podR, rig.spinL, rig.spinR, rig.spinL2, rig.spinR2, rig.barrel, rig.canopy })
                if (t != null) t.localRotation = Quaternion.identity;
            if (rig.yaw != null && rig.yaw.parent != null) rig.yaw.localRotation = Quaternion.Euler(0f, rig.yaw.localEulerAngles.y, 0f);
            Animate(0f);   // 포드·포신 자리는 수납 자세로 다시
        }

        // 대파(떨어져 나감): 포드 하나는 꼭, 나머지 포드·캐노피는 확률로, 레일건 포신은 꼭 따로 날아감 (각자 잔해 → 연소)
        public void OnDetach(Vector3 drift)
        {
            enabled = false;
            Manned = false;
            Trigger = false;
            if (rig.yaw == null) return;
            Vector3 c = rig.yaw.position;
            int side = Random.value < 0.5f ? -1 : 1;
            Transform first = side < 0 ? rig.podL : rig.podR, second = side < 0 ? rig.podR : rig.podL;
            Fling(first, c, drift, 1f);
            if (Random.value < 0.5f) Fling(second, c, drift, 1f);
            Fling(rig.barrel, c, drift, 1f);
            if (Random.value < 0.65f) Fling(rig.canopy, c, drift, 0.8f);
            owned.Clear();   // 날아간 부품이 이 포탑의 재질을 계속 씀 (모듈이 사라져도 지우지 않음)
        }

        private static void Fling(Transform part, Vector3 from, Vector3 drift, float k)
        {
            if (part == null) return;
            part.SetParent(null, true);
            foreach (Collider col in part.GetComponentsInChildren<Collider>()) col.enabled = false;
            var wb = part.gameObject.AddComponent<WreckBurn>();
            Vector3 out1 = part.position - from;
            out1 = out1.sqrMagnitude > 0.01f ? out1.normalized : Random.onUnitSphere;
            wb.velocity = drift + (out1 * Random.Range(4f, 8f) + Random.insideUnitSphere * 2f) * k;
            wb.spin = Random.insideUnitSphere * Random.Range(80f, 200f);
            GrayboxFx.Burst(part.position, 1.6f, new Color(1f, 0.55f, 0.2f));
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            foreach (Material m in owned) if (m != null) Destroy(m);
        }
    }
}
