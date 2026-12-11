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
    //  v059 3단계(Lv5): 포인트 색 파랑 + 보조 모듈 두 개 (TurretAux, Q·E) · 명중 표시·소리·피격 불꽃 (선외 활동 무장처럼)
    //       개틀링 탄이 조준 원 안에 고르게 퍼짐 · 과열 약 8초 · 레일건 이펙트 2배
    //       우클릭: 개틀링 = 집중 사격(탄 퍼짐 35% · 열 1.5배, v060 화면 확대 없음)
    //  v060 3단계까지 (Lv2 강화판 모델 · Lv3 파랑 + 보조 모듈) · 우클릭 미사일 = 조준점으로 무유도 로켓 한 발씩 (포드 18발에서 깎임)
    //       우클릭 레일건 = 급속 3연사 스킬 (한 발 45%, 재사용 12초) · 레일건 이펙트: 레이저 같던 굵은 빔 → 탄자 + 나선 궤적 + 충격파 고리
    //       개틀링: 열이 오를수록 포신이 달아오름 (주황 → 노랑 발광) · 캐노피 = 헬멧 바이저 금박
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
        public int MaxLocks => 5 + Lv * 2;   // v060 3단계: 5 · 7 · 9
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
        private const float HeatSeconds = 6.2f, CoolPerSec = 0.42f, CoolDelay = 0.3f, HeatRecover = 0.35f;   // v059 3.8 → 6.2 (연사 약 8초)
        // v059 우클릭 (OrbitCamera 사수 시점이 넣음) · 보조 모듈 키 Q·E
        public bool Focus { get; set; }
        public bool AuxHeldA { get; set; }
        public bool AuxHeldB { get; set; }
        public float SpreadDeg => Kind == ModuleType.MannedGatling ? (Focus ? GatlingSpread * 0.35f : GatlingSpread) : 0f;
        public const float GatlingSpread = 1.7f;   // 탄 퍼짐 반각 (조준 원 크기와 같음)
        // v060 미사일: 포드 남은 발 (우클릭 로켓·일제 사격이 같이 씀) · 레일건 급속 3연사
        public int PodLeft => pod;
        public const float RocketGap = 0.16f, BurstCd = 12f, BurstGap = 0.2f, BurstMul = 0.45f;
        public float Burst01 => burstLeft > 0 ? 0f : Mathf.Clamp01(1f - (burstReadyAt - Time.time) / BurstCd);
        public bool Bursting => burstLeft > 0;
        public int BurstShots => burstLeft;                                        // v061 HUD: 급속 3연사 남은 발
        public float BurstWait => Mathf.Max(0f, burstReadyAt - Time.time);         // v061 HUD: 다시 쓸 수 있을 때까지 (초)
        private int pod = SalvoSize, burstLeft;
        private float nextRocket, burstReadyAt, nextBurstShot;
        private bool focusPrev;
        private Material[] heatMats;
        private float heatShown = -1f;
        public Station Station => sec != null ? sec.Station : null;
        // v059 명중 표시 (사수 HUD)
        public static float HitTime { get; private set; } = -99f;
        public static float KillTime { get; private set; } = -99f;
        public static float WeakTime { get; private set; } = -99f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHitStatics() { HitTime = KillTime = WeakTime = streakStart = -99f; }
        // v060 계속 맞히는 중 (명중 표시 깜빡임): 0.2초 안에 다시 맞히면 이어짐
        private static float streakStart = -99f;
        public static bool Streaking => Time.time - HitTime < 0.15f && HitTime - streakStart > 0.12f;
        public static void MarkHit(bool kill, bool weak)
        {
            if (Time.time - HitTime > 0.2f) streakStart = Time.time;
            HitTime = Time.time;
            if (kill) KillTime = Time.time;
            if (weak) WeakTime = Time.time;
        }
        // 방향 dir 둘레 반각 deg 원뿔 안에 고르게
        public static Vector3 Spread(Vector3 dir, float deg)
        {
            if (deg <= 0f) return dir;
            Vector2 d = Random.insideUnitCircle * Mathf.Tan(deg * Mathf.Deg2Rad);
            Vector3 a = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(dir, a);
            return (dir + a * d.x + b * d.y).normalized;
        }
        // 맞힘: 명중 표시 · 소리(경장갑) · 표면 불꽃 (멀수록 크게 — 화면에서 보이게)
        public static void Feedback(Debris d, bool kill, bool weak, Vector3 p, Vector3 dir, float dist)
        {
            MarkHit(kill, weak);
            Sfx.Play(weak ? "mt.hitweak" : d != null && d.Kind == TargetKind.Enemy ? "mt.hit" : "mt.hitrock");   // v060 유인 포탑 전용 (더 크게)
            float far = Mathf.Clamp(dist / 30f, 1f, 8f);
            PixelFx.Play(PixelFx.Hit, p, dir, 0.7f * WeaponFx.Scale / 80f * far, null, 1f, 1f);
        }
        public void ReportHit(Debris d, bool kill, RaycastHit h, Vector3 dir)
        {
            if (kill && sec != null && sec.Station != null) sec.Station.AddModuleKill();
            Feedback(d, kill, h.collider != null && h.collider.GetComponent<Weakpoint>() != null, h.point, dir, h.distance);
        }
        public void MissileHit(Debris d, bool kill)
        {
            MarkHit(kill, false);
            Sfx.Play(d != null && d.Kind == TargetKind.Enemy ? "mt.hit" : "mt.hitrock", 1f, 0.9f);
        }
        // v059 보조 모듈 (Lv5 · 두 자리)
        private readonly AuxType[] auxType = new AuxType[2];
        private readonly TurretAux[] aux = new TurretAux[2];
        public bool AuxUnlocked => sec != null && sec.Level >= AuxDefs.NeedLevel && rig.model != null && rig.auxMounts != null && rig.auxMounts.Length >= 2;
        public AuxType AuxOf(int i) => auxType[i];
        public TurretAux AuxUnit(int i) => aux[i];
        public void SetAux(int i, AuxType t)
        {
            auxType[i] = t;   // v061 같은 종류 두 개도 됨 (예전엔 다른 자리에서 옮겨 옴)
            RebuildAux();
        }
        // v057 선외 활동에서 F로 탈 때 · 내릴 때 설 자리 (캐노피 옆)
        public Vector3 ExitPoint => rig.yaw != null ? rig.yaw.position + rig.yaw.right * 3.2f + transform.up * 2.2f : transform.position + transform.up * 3f;
        public StationSection Section => sec;
        // v060 사수 시점: 끝까지 당기면 조종석 눈높이 · 포탑 모델 숨김(이 화면만) · 사령부가 카메라와 포탑 사이를 가리면 사령부를 숨겨 투시(이 화면만)
        public Vector3 EyePoint => rig.canopy != null ? rig.canopy.position + transform.up * 0.6f : Pivot.position + transform.up * 1.6f;
        private bool localHidden;
        public void SetLocalHidden(bool on)
        {
            if (on == localHidden) return;
            localHidden = on;
            if (sec == null) return;
            foreach (Renderer r in sec.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = on;
        }
        private Renderer[] cmdRenderers;
        private bool xray;
        public void SetCommandXray(bool on)
        {
            if (on == xray) return;
            xray = on;
            StationSection cmd = sec != null && sec.Station != null ? sec.Station.Command : null;
            if (cmd == null) return;
            if (cmdRenderers == null || on) cmdRenderers = cmd.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in cmdRenderers) if (r != null) r.forceRenderingOff = on;
        }
        // 카메라 → 포탑 회전축 사이에 사령부가 있나
        private readonly RaycastHit[] blockHits = new RaycastHit[16];
        public bool CommandBlocks(Vector3 cam)
        {
            StationSection cmd = sec != null && sec.Station != null ? sec.Station.Command : null;
            if (cmd == null || rig.pitch == null) return false;
            Vector3 to = rig.pitch.position - cam;
            float d = to.magnitude;
            if (d < 0.1f) return false;
            int n = Physics.RaycastNonAlloc(cam, to / d, blockHits, d, GB.StationMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (blockHits[i].collider != null && blockHits[i].collider.GetComponentInParent<StationSection>() == cmd) return true;
            // 카메라가 사령부 몸 속에 들어가 있어도
            Vector3 lp = cmd.transform.InverseTransformPoint(cam);
            return new Vector2(lp.x, lp.z).magnitude < ModuleSlot.CmdApothem + 0.8f && Mathf.Abs(lp.y) < ModuleSlot.CmdLength * 0.5f + 1f;
        }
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

        private int Lv => Mathf.Clamp(sec.Level, 1, ModuleDefs.MannedMaxLevel) - 1;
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
            GlossProbe.Attach(transform, rig.canopy != null ? rig.canopy.position : transform.position + transform.up * 1.6f);   // v071 캐노피가 주변을 비추게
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
            // v060 개틀링 포신 달아오름: 포신 묶음 재질 복사본에 발광을 켜 둠
            var hm = new List<Material>();
            foreach (Transform sp in new[] { rig.spinL, rig.spinR, rig.spinL2, rig.spinR2 })
                if (sp != null)
                    foreach (MeshRenderer mr in sp.GetComponentsInChildren<MeshRenderer>())
                    {
                        Material[] inst = mr.materials;
                        owned.AddRange(inst);
                        foreach (Material m in inst)
                        {
                            if (m == null || !m.HasProperty("_EmissionColor")) continue;
                            m.EnableKeyword("_EMISSION");
                            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                            m.SetColor("_EmissionColor", Color.black);
                            hm.Add(m);
                        }
                        if (mr.GetComponent<NoTint>() == null) mr.gameObject.AddComponent<NoTint>();
                    }
            heatMats = hm.ToArray();
            heatShown = -1f;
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
            int tier = sec.Level >= ModuleDefs.MannedMaxLevel ? 3 : 0;   // v059 3단계: 노랑 포인트 → 파랑 (발광 포함) · v060 Lv3이 3단계
            if (!ModuleFactory.SwapMannedModel(Kind, TurretModel.CodeOf(Kind, sec.Level), ref rig, tier)) { RebuildAux(); return; }
            Bind();
            Animate(0f);
            RebuildAux();
            sec.RefreshParts();
        }

        // v059 보조 모듈을 지금 고른 대로 다시 닮 (선회 동체 auxMounts 두 곳)
        private void RebuildAux()
        {
            for (int i = 0; i < 2; i++)
            {
                if (aux[i] != null) aux[i].Remove();
                aux[i] = null;
                if (!AuxUnlocked || wrecked || auxType[i] == AuxType.None || rig.yaw == null) continue;
                Transform ap = rig.auxParents != null && i < rig.auxParents.Length && rig.auxParents[i] != null ? rig.auxParents[i] : rig.yaw;   // v060 미사일·개틀링 = 포드 위
                TurretModel.Rig ar = TurretModel.Build(AuxDefs.Code(auxType[i]), ap, rig.auxMounts[i], AuxDefs.Scale, false, 3);
                if (ar == null) continue;
                aux[i] = ar.root.gameObject.AddComponent<TurretAux>();
                aux[i].Init(this, auxType[i], ar, i);
            }
            if (sec != null) sec.RefreshParts();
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
            if (!missilesHidden || rig.missiles == null || wrecked || mState == Salvo.Firing || mState == Salvo.Complete || now < nextFire || pod < SalvoSize) return;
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
            if (mState == Salvo.Reload && now >= nextFire) { mState = Salvo.Ready; pod = SalvoSize; }
            HeatGlow();
            if (now - lastHeatShot > CoolDelay) heat = Mathf.Max(0f, heat - CoolPerSec * Time.deltaTime);   // v057 식음
            if (overheated && heat <= HeatRecover) overheated = false;
            bool auxLive = live && Manned && deploy >= 1f;   // v059 보조 모듈 (Q·E, 주무기와 동시에)
            for (int i = 0; i < 2; i++) if (aux[i] != null) aux[i].Tick(i == 0 ? AuxHeldA : AuxHeldB, auxLive);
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
                default:
                    // v060 우클릭 = 급속 3연사 (재사용 12초, 충전 중이면 취소)
                    if (Manned && Focus && !focusPrev && burstLeft == 0)
                    {
                        if (now >= burstReadyAt) { burstLeft = 3; nextBurstShot = now; charging = false; Sfx.At("mt.charge", rig.pitch.position, 0.8f, 1.8f); }
                        else Sfx.Play("ui.deny");
                    }
                    if (burstLeft > 0)
                    {
                        Glow(1.2f);
                        if (now >= nextBurstShot)
                        {
                            nextBurstShot = now + BurstGap;
                            FireRail(BurstMul, 0.55f);
                            if (--burstLeft == 0) { burstReadyAt = now + BurstCd; Glow(0f); }
                        }
                    }
                    else Rail(now, has && err < 3f && (!Manned || Trigger));
                    break;
            }
            focusPrev = Focus;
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
            // v060 우클릭: 조준점으로 무유도 로켓 한 발씩 (잠금·일제 사격 중이 아닐 때) · 포드가 비면 재장전
            if (Focus && (mState == Salvo.Ready || mState == Salvo.Locking))
            {
                if (now >= nextRocket && pod > 0)
                {
                    nextRocket = now + RocketGap;
                    FireRocket();
                    if (--pod <= 0) { locks.Clear(); acquiring.Clear(); mState = Salvo.Reload; nextFire = now + Interval; }
                }
                return;
            }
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
                        for (int i = 0; i < pod; i++) salvoPlan.Add(locks[i % locks.Count]);   // v060 남은 발만큼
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
                        Missile ms = Missile.Launch(mz.position, d, Damage * MissileDmgMul * RangeMul(dist), 3.5f, 0.6f, sec.Station, missileMesh, missileMats, 1.3f, mz.forward, dist / 60f + 2f);
                        if (ms != null) ms.OnHit = MissileHit;   // v059 명중 표시
                        pod = Mathf.Max(0, pod - 1);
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
            heat = Mathf.Min(1f, heat + Interval / HeatSeconds * (Focus ? 1.5f : 1f));   // v059 집중 사격은 열 1.5배
            if (heat >= 1f && !overheated) { overheated = true; Sfx.At("ui.deny", rig.pitch.position); }
            Transform mz = rig.muzzles[barrel++ % rig.muzzles.Length];
            Vector3 from = mz.position;
            Vector3 aimAt = Manned ? AimPoint : target != null ? target.transform.position : from + mz.forward * Range;
            Vector3 dir = Spread((aimAt - from).normalized, Manned ? SpreadDeg : 0.4f);   // v059 조준 원 안에 고르게 퍼짐
            Vector3 to = from + dir * FarRange;
            if (Physics.Raycast(from, dir, out RaycastHit h, FarRange, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                to = h.point;
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d != null)
                {
                    bool kill = d.HitFrom(Damage * RangeMul(h.distance), from, null);
                    if (!kill) d.Knock(dir * 0.4f);
                    ReportHit(d, kill, h, dir);   // v059 명중 표시·소리·불꽃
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
            FireRail(1f, 1f);
            Glow(0f);
        }

        // 한 발 (일반 = 1 · 급속 3연사 = BurstMul). fx = 이펙트 크기
        private void FireRail(float dmgMul, float fx)
        {
            Transform mz = rig.muzzles[0];
            Vector3 from = mz.position, dir = mz.forward, end = from + dir * FarRange;   // v057 사거리 제한 없음
            // 정거장에 막히면 그 자리까지
            if (Physics.Raycast(from, dir, out RaycastHit wall, FarRange, GB.StationMask, QueryTriggerInteraction.Ignore)) end = wall.point;
            float len = Vector3.Distance(from, end), dmg = Damage * dmgMul;
            tmp.Clear();
            tmp.AddRange(Debris.All);
            tmp.Sort((a, b) => (a == null ? 0f : Vector3.Dot(a.transform.position - from, dir)).CompareTo(b == null ? 0f : Vector3.Dot(b.transform.position - from, dir)));
            foreach (Debris o in tmp)
            {
                if (o == null || o.Hp01 <= 0f) continue;
                Vector3 rel = o.transform.position - from;
                float along = Vector3.Dot(rel, dir), rad = o.Size * 0.6f + 0.6f;
                if (along < 0f || along > len || (rel - dir * along).sqrMagnitude > rad * rad) continue;
                bool kill = o.HitFrom(dmg * RangeMul(along), from, RailNode);
                if (kill) sec.Station.AddModuleKill();
                if (Manned) Feedback(o, kill, false, from + dir * along, dir, along);   // v059 명중 표시·소리·불꽃
                dmg *= 1f - RailFalloff;
            }
            // v060 레이저 같던 굵은 빔 → 탄자 + 나선 궤적 + 충격파 고리 (RailFx)
            RailFx.Play(from, end, 2f * fx, Cyan);
            Sfx.At("tur.rail", from, fx >= 1f ? 1.4f : 1f, fx >= 1f ? 0.65f : 0.85f);
        }

        // v060 개틀링 포신 달아오름 (열 0.25부터 짙은 주황 → 밝은 노랑)
        private void HeatGlow()
        {
            if (heatMats == null || heatMats.Length == 0) return;
            // v061 과했음 → 열 50% 아래는 꺼짐 · 100%에서 예전 50% 때 밝기·색(검붉은 쪽)이 최대
            float h = Mathf.Clamp01((heat - 0.5f) / 0.5f);
            if (Mathf.Abs(h - heatShown) < 0.01f) return;
            heatShown = h;
            Color c = Color.Lerp(new Color(0.8f, 0.12f, 0.02f), new Color(0.87f, 0.29f, 0.08f), h) * (Mathf.Pow(h, 1.5f) * 0.36f);
            foreach (Material m in heatMats) if (m != null) m.SetColor("_EmissionColor", c);
        }

        // v060 무유도 로켓 (우클릭)
        private void FireRocket()
        {
            if (rig.muzzles == null || rig.muzzles.Length == 0) return;
            int mi = muzzleIx++ % rig.muzzles.Length;
            Transform mz = rig.muzzles[mi];
            Vector3 dir = (AimPoint - mz.position).normalized;
            Missile.Rocket(mz.position, dir, Damage * MissileDmgMul * 1.3f, 3.5f, 0.6f, sec.Station, missileMesh, missileMats, 1.3f, FarRange / 100f + 1f).OnHit = MissileHit;
            if (rig.missiles != null && rig.missiles.Length > 0 && rig.missiles == rig.muzzles) { mz.gameObject.SetActive(false); missilesHidden = true; }
            PixelFx.Play(PixelFx.MuzzleFlash, mz.position, dir, 0.7f / 22f * WeaponFx.Scale, null);
            Sfx.At("mt.missile", mz.position, 0.8f, 1.1f);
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
            for (int i = 0; i < 2; i++) if (aux[i] != null) aux[i].Halt();   // v059 보조 모듈도 멈춤 (수리되면 새로 닮)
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
            RebuildAux();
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
            for (int i = 0; i < 2; i++) if (aux[i] != null) { aux[i].Halt(); Fling(aux[i].transform, c, drift, 1.2f); aux[i] = null; }   // v059 보조 모듈도 떨어져 나감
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
            SetCommandXray(false);
            if (Active == this) Active = null;
            foreach (Material m in owned) if (m != null) Destroy(m);
        }
    }
}
