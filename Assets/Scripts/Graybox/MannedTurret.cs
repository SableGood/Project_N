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
    //  v110 연출 개편 (게임 최대 화력답게): 개틀링 = 초당 40~60발 굵은 예광탄 탄막 + 3D 총구 화염·탄피·착탄 불꽃 + 연사 소리(BRRRT 반복 · 예열 · 꼬리)
    //       미사일 = 좌클릭으로 직접 일제 사격 · 발사마다 후폭풍 연기·섬광 · 굵은 연기 꼬리 · 3D 폭발 (예전 2D 도트 그림 대신)
    //       레일건 = 단발 에너지포: 충전 중 빛이 빨려 듦 → 굵은 빛줄기 + 충격파 고리 + 포신 반동·열 배출 · 관통한 적마다 큰 섬광 (HUD에도 표시)
    //       사수석 화면 흔들림·확대 (OrbitCamera.GunKick, 화면 반동 설정을 따름) · 소리는 Resources/Sound/MT (합성한 임시 소리)
    //  v109 AI 사수 (싱글 보완): 사람이 안 타도 늘 전개해 스스로 쏨 — 피해 Tuning.TurretAiMul(50%) · 느리게 돎 · 보조 모듈·우클릭 기믹 없음
    //       미사일 AI는 잠금 창(1.4초)이 끝나거나 다 차면 저절로 쏨 (사람은 좌클릭으로 직접 발사, v110)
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
        // ── v184 멀티: 다른 사람이 탐 (겨눈 곳 · 방아쇠를 받아 같은 모습으로 · 피해는 그 사람 것) ──
        public int RemoteBy { get; private set; } = -1;
        public bool Local => Manned && RemoteBy < 0;
        private float netAt = -9f;
        public byte NetFlags => (byte)(1 | (Trigger ? 2 : 0) | (Focus ? 4 : 0) | (AuxHeldA ? 8 : 0) | (AuxHeldB ? 16 : 0));
        public void NetAim(int who, byte f, Vector3 aim)
        {
            if ((f & 1) == 0) { if (RemoteBy == who) NetFree(); return; }
            RemoteBy = who;
            Manned = true;
            netAt = Time.unscaledTime;
            AimPoint = aim;
            if (rig.pitch != null) { AimFrom = rig.pitch.position; Vector3 d = aim - AimFrom; if (d.sqrMagnitude > 0.01f) AimDir = d.normalized; }
            AimFov = 55f;
            Trigger = (f & 2) != 0; Focus = (f & 4) != 0; AuxHeldA = (f & 8) != 0; AuxHeldB = (f & 16) != 0;
        }
        private void NetFree() { RemoteBy = -1; Manned = Trigger = Focus = AuxHeldA = AuxHeldB = false; }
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
        public float CompleteT => mState == Salvo.Complete ? Mathf.Clamp01(1f - (completeAt - Time.time) / Mathf.Max(0.05f, completeDur)) : mState == Salvo.Firing ? 1f : 0f;
        private float completeDur = CompleteDelay;
        // v110 레일건 관통 표시 (사수 HUD: 맞은 자리에 0.9초 동안 표식)
        public struct RailMark { public Vector3 Pos; public float Time; public bool Kill; public float Size; public float Dmg; public Debris Target; public Vector3 Local;   // v112 피해 숫자 · 맞은 적을 따라감 (Target 기준 자리)
            public Vector3 Now => Target != null ? Target.transform.TransformPoint(Local) : Pos; }
        public static readonly List<RailMark> RailMarks = new List<RailMark>();
        public static int LastRailHits { get; private set; }
        public static float LastRailTime { get; private set; } = -99f;
        // v110 개틀링 연사 소리 (반복) · 레일건 포신 반동 · 열 배출
        private AudioSource gatLoop;
        private float gatVol, lastGatShot = -99f, railKick, ventUntil, nextVent;
        private bool gatWasFiring;
        public float LockWindow01 => mState == Salvo.Locking ? Mathf.Clamp01(1f - (lockEnd - Time.time) / LockWindow) : 0f;
        public int ShotsAt(Debris d) { int n = 0; foreach (Debris x in salvoPlan) if (x == d) n++; return n; }
        public const float LockK = 0.42f;   // 잠금 원 반지름 = 화면 세로 절반 × LockK (시야각과 무관하게 같은 크기)
        public const float LockTime = 0.3f, LockWindow = 1.4f, CompleteDelay = 0.45f, ManualDelay = 0.15f, SalvoGap = 0.05f, MissileDmgMul = 0.4f;   // v110 사람이 쏘면 클릭 뒤 0.15초
        public const int SalvoSize = 18;
        // OrbitCamera(사수 시점)가 매 프레임 넣음: 카메라 자리·방향·세로 시야각
        public Vector3 AimFrom { get; set; }
        public Vector3 AimDir { get; set; }
        public float AimFov { get; set; } = 55f;
        public bool Wrecked => wrecked;
        // v055 사수 시점 (OrbitCamera.View.Gun)
        public static MannedTurret Active { get; private set; }
        public void Take() { Active = this; }   // v206 포탑이 여럿일 때 고른 것에 탐 (예전엔 늘 마지막에 지은 것에 탔음)
        public Transform Pivot => rig.pitch;
        public Transform Body => rig.root != null ? rig.root : rig.yaw;   // v208 모델 뿌리 (동료 테두리)
        public float RangeM => Range;
        public bool Live => sec != null && sec.Station != null && !sec.Station.Dead && sec.Operational;
        public string Name => sec != null ? sec.Def.Name : "";
        public float CamUp => rig.model != null ? (Kind == ModuleType.MannedRail ? 6.2f : 5.4f) : Kind == ModuleType.MannedRail ? 4.8f : 3.8f;   // v057 모델 1.5배
        public float CamBack => rig.model != null ? (Kind == ModuleType.MannedRail ? 18.3f : 12.5f) : Kind == ModuleType.MannedRail ? 12.5f : 9f;   // v058 레일건 포신 축이 약실(2.3m 앞)로 옮겨 그만큼 뒤로
        // v057 사거리 제한 없음: 유효 사거리(Range)를 넘으면 피해가 줄어듦 (3배 거리에서 40%) · 표적은 FarRange까지
        public const float FarRange = 600f;
        //  v159 사람이 타면 거리와 상관없이 제 피해 (사용자 12-25)
        public float RangeMul(float dist) => Manned || dist <= Range ? 1f : Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(Range, Range * 3f, dist));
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
        private static void ResetHitStatics() { HitTime = KillTime = WeakTime = streakStart = -99f; RailMarks.Clear(); LastRailHits = 0; LastRailTime = -99f; }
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
            bool enemy = d != null && d.Kind == TargetKind.Enemy;
            Sfx.Play(weak ? "mt.hitweak" : enemy ? "mt.hit.metal" : "mt.hitrock");   // v060 유인 포탑 전용 (더 크게) · v112 철판 소리
            if (kill && enemy) Sfx.Play("mt.kill");
            HitFlash.Ping(d, 0.5f);   // v112 맞은 적 하얗게 번쩍
            float far = Mathf.Clamp(dist / 30f, 1f, 8f);
            DotFx.Spark(p, -dir, 0.7f * far, null, 4, d != null ? d.transform : null);   // v156 2D 그림 → 3D 불티 (맞은 적을 따라감)
        }
        public void ReportHit(Debris d, bool kill, RaycastHit h, Vector3 dir, bool sprite = true)
        {
            if (kill && sec != null && sec.Station != null) sec.Station.AddModuleKill();
            if (!Local) return;   // v109 AI 사수: 명중 표시·소리 없음 (탄 이펙트만)
            bool weak = h.collider != null && h.collider.GetComponent<Weakpoint>() != null;
            if (!sprite) return;   // v110 개틀링: 불꽃은 예광탄이 닿을 때 (3D) · v112 명중 표시·소리도 닿을 때 (TurretFx.BulletImpact)
            Feedback(d, kill, weak, h.point, dir, h.distance);
        }
        public void MissileHit(Debris d, bool kill)
        {
            MarkHit(kill, false);
            bool enemy = d != null && d.Kind == TargetKind.Enemy;
            Sfx.Play(enemy ? "mt.hit.heavy" : "mt.hitrock", 1f);   // v112 철판 소리 (낮게)
            if (kill && enemy) Sfx.Play("mt.kill");
        }
        // v059 보조 모듈 (Lv5 · 두 자리)
        private readonly AuxType[] auxType = new AuxType[2];
        private readonly TurretAux[] aux = new TurretAux[2];
        public bool AuxUnlocked => sec != null && sec.Level >= AuxDefs.NeedLevel && rig.model != null && rig.auxMounts != null && rig.auxMounts.Length >= 2;
        public AuxType AuxOf(int i) => auxType[i];
        public TurretAux AuxUnit(int i) => aux[i];
        // v183 장착 주문 (콘솔): 값을 치르고 건설 모듈이 6초 동안 닮 · 손님이면 방장에게
        public bool OrderAux(int i, AuxType t)
        {
            if (sec == null || sec.Station == null) return false;
            if (Net.Ask(NetCmd.Aux, sec.Slot, i + ":" + t)) return true;
            if (t == AuxType.None) { SetAux(i, t); return true; }
            Station st = sec.Station;
            AuxDef d = AuxDefs.Of(t);
            if (st.UpgradeBlock(sec, d.Cost) != null || !st.SpendHe3(d.Cost)) return false;
            string key = i == 0 ? "Q" : "E";
            st.Construction.Add(Construction.Kind.Aux, sec, ModuleDefs.AuxAttachTime, d.Cost, $"{d.Name} ({key})", () =>
            {
                SetAux(i, t);
                Comms.Say($"보조 모듈 장착: {d.Name} ({key}). {d.Role}.", CommsKind.Info, 3.5f);
            });
            return true;
        }
        public void SetAux(int i, AuxType t)
        {
            auxType[i] = t;   // v061 같은 종류 두 개도 됨 (예전엔 다른 자리에서 옮겨 옴)
            RebuildAux();
        }
        // v057 선외 활동에서 F로 탈 때 · 내릴 때 설 자리 (캐노피 옆)
        public Vector3 ExitPoint => rig.yaw != null ? rig.yaw.position + rig.yaw.right * 3.2f + transform.up * 2.2f : transform.position + transform.up * 3f;
        public StationSection Section => sec;
        // v060 사수 시점: 끝까지 당기면 조종석 눈높이 · 포탑 모델 숨김(이 화면만) · 사령부가 카메라와 포탑 사이를 가리면 사령부를 숨겨 투시(이 화면만)
        //  v118 조종석 배치 파일이 있으면 캐노피 안 (예전엔 경첩 0.6m 위 = 캐노피 밖이라 안팎이 안 맞았음) · 캐노피 열림 회전은 무시 (동체 기준)
        public Vector3 EyePoint
        {
            get
            {
                if (rig.canopy != null && rig.canopy.parent != null && Cockpit.TurretEye(CockpitLayout, out Vector3 e))
                    return rig.canopy.parent.TransformPoint(rig.canopy.localPosition + e);
                return rig.canopy != null ? rig.canopy.position + transform.up * 0.6f : Pivot.position + transform.up * 1.6f;
            }
        }
        // v204 탄 사람의 눈 자리 (모델): 의자에 기대앉은 높이 — 사수 화면의 눈(EyePoint)은 조준선에 맞춰 더 낮고 앞이라 헬멧이 계기판에 묻혔음
        private static readonly Vector3 RiderA = new Vector3(0f, -0.44f, 0.47f), RiderB = new Vector3(0f, -0.42f, 0.45f), RiderC = new Vector3(0f, -0.36f, 0.37f);
        public Vector3 RiderPoint => rig.canopy != null && rig.canopy.parent != null && rig.model != null
            ? rig.canopy.parent.TransformPoint(rig.canopy.localPosition + (Kind == ModuleType.MannedMissile ? RiderA : Kind == ModuleType.MannedGatling ? RiderB : RiderC)) : EyePoint;
        public Quaternion SeatRot => rig.canopy != null && rig.canopy.parent != null ? rig.canopy.parent.rotation : transform.rotation;   // v167 앉은 방향
        // v118 조종석 배치 (MT_A·A2 → "A" …) · 회색 상자 포탑이거나 파일이 없으면 null (예전 조종석)
        public string CockpitLayout
        {
            get
            {
                string m = rig.model;
                if (rig.canopy == null || string.IsNullOrEmpty(m) || m.Length < 4 || !m.StartsWith("MT_")) return null;
                string c = m.Substring(3, 1);
                return Cockpit.HasLayout(c) ? c : null;
            }
        }
        // v111 1인칭 조종석 방향 = 선회 동체 (좌우로만 돎) · 경고등 = 과열 · 포탑 내구 30% 아래
        public Quaternion CabinRot => rig.yaw != null ? Quaternion.LookRotation(rig.yaw.forward, transform.up) : transform.rotation;
        // v118 실제 포신 방향 (선회 + 고각) — 새 조종석은 포신과 같이 위아래로도 움직임 (조준점이 늘 앞 유리 안)
        public Quaternion CabinAimRot => rig.pitch != null ? Quaternion.LookRotation(rig.pitch.forward, rig.yaw != null ? rig.yaw.up : transform.up) : CabinRot;
        public bool CabinWarn => overheated || (sec != null && sec.Hp01 < 0.3f);
        // 0 보임 · 1 다 숨김 · 2 v118 무장(포신 묶음)만 보임 — 새 조종석 창 밖으로 포드·포신이 같이 움직이는 게 보이게
        private int hiddenMode;
        public void SetLocalHidden(bool on, bool keepWeapons = false)
        {
            int mode = !on ? 0 : keepWeapons && rig.pitch != null ? 2 : 1;
            if (mode == hiddenMode) return;
            hiddenMode = mode;
            if (sec == null) return;
            foreach (Renderer r in sec.GetComponentsInChildren<Renderer>(true))
                r.forceRenderingOff = mode == 1 || (mode == 2 && !r.transform.IsChildOf(rig.pitch));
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
        private readonly List<TurretFx.RailHit> railHits = new List<TurretFx.RailHit>();   // v110
        private readonly Dictionary<Debris, RaycastHit> railSurf = new Dictionary<Debris, RaycastHit>();   // v112 표적마다 빛줄기가 처음 닿은 표면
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
        //  v204 캐노피는 전개와 따로: 사람이 타면 닫히고(안에 그 사람이 보임) AI가 쏘는 동안은 열린 채 빈 의자가 보임 (사용자 12-26)
        public const float CanopyOpen = 65f, DeployTime = 0.8f, HatchTime = 0.55f;
        public float Deploy01 => deploy;
        private float deploy, hatchK;
        // v204 캐노피 뒤 표시등: 사람이 탐 = 그 사람 색으로 켜짐 (혼자면 옅은 하늘색) · 비어 있음 = 주황이 천천히 깜빡임 · 꺼진 포탑 = 꺼짐
        private Material lampMat;
        private Color lampNow;
        private static readonly Color LampFree = new Color(1f, 0.62f, 0.2f), LampSolo = new Color(0.62f, 0.92f, 1f), LampOff = new Color(0.1f, 0.1f, 0.12f);
        private void BuildLamp()
        {
            if (rig.canopy == null || rig.canopy.parent == null) return;
            lampMat = GB.Unlit(LampOff);
            lampMat = new Material(lampMat);
            owned.Add(lampMat);
            lampNow = LampOff;
            GameObject g = GB.Prim(PrimitiveType.Cube, "SeatLamp", rig.canopy.parent, rig.canopy.localPosition + new Vector3(0f, 0.055f, -0.03f), new Vector3(0.62f, 0.05f, 0.05f), lampMat, default, false);
            g.AddComponent<NoTint>();
            foreach (Renderer q in rig.canopy.GetComponentsInChildren<Renderer>(true)) if (q.GetComponent<NoTint>() == null) q.gameObject.AddComponent<NoTint>();   // 피해 색이 유리를 불투명하게 덮지 않게
        }
        private void Lamp(bool live)
        {
            if (lampMat == null) return;
            Color c = LampOff;
            if (live && Manned) c = RiderColor;
            else if (live) c = Color.Lerp(LampFree * 0.22f, LampFree, Mathf.SmoothStep(0f, 1f, Mathf.PingPong(Time.time * 1.1f, 1f)));
            if (c == lampNow) return;
            lampNow = c;
            lampMat.SetColor("_BaseColor", c);
        }
        private Color RiderColor
        {
            get
            {
                NetSession s = NetSession.Now;
                if (s == null || s.Players.Count < 2) return LampSolo;
                NetPlayer p = RemoteBy >= 0 ? s.Players.Find(q => q.Id == RemoteBy) : s.Me;
                return p != null ? p.Color : LampSolo;
            }
        }
        private Vector3 podLRest, podRRest, barrelRest;
        private readonly List<Material> owned = new List<Material>();   // v057 이 포탑만의 재질 복사본 (발광 조절)
        private int shownLevel;
        private bool missilesHidden;
        private Mesh missileMesh;
        private Material[] missileMats;

        private int Lv => Mathf.Clamp(sec.Level, 1, ModuleDefs.MannedMaxLevel) - 1;
        private float Range => sec.Def.Range[Lv];
        private float Damage => sec.Def.Stat[Lv] * (Manned ? 1f : OrionDuty.TurretAi);   // v109 AI 사수는 50%
        public bool AiGunner => !Manned && !wrecked && Live;   // v109
        private float Interval => Kind == ModuleType.MannedGatling ? 1f / Mathf.Max(1f, sec.Def.Rate[Lv]) : sec.Def.Rate[Lv];

        public void Init(StationSection s, ModuleFactory.MannedRig r, ModuleType t)
        {
            sec = s; rig = r; Kind = t;
            if (Active == null || !Active.Manned) Active = this;   // v206 누가 다른 포탑을 짓는다고 내가 탄 포탑이 바뀌지 않게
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
            BuildLamp();   // v204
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

        // 포드 전개 · v204 캐노피는 사람이 탔는지에 따라 따로
        private void Animate(float dt)
        {
            if (wrecked) return;   // v058 잔해: 뒤틀린 자세 그대로 (OnWreck)
            bool want = sec != null && sec.Station != null && !sec.Station.Dead && sec.Operational;   // v109 AI 사수: 사람이 안 타도 전개
            deploy = Mathf.MoveTowards(deploy, want ? 1f : 0f, dt / DeployTime);
            float prev = hatchK;
            hatchK = Mathf.MoveTowards(hatchK, want && Manned ? 1f : 0f, dt / HatchTime);   // v204 사람이 탔을 때만 닫힘
            if (dt > 0f && rig.yaw != null && ((prev <= 0f && hatchK > 0f) || (prev >= 1f && hatchK < 1f))) Sfx.At("mt.hatch", rig.yaw.position);
            float pods = Smooth(deploy);
            if (rig.canopy != null) rig.canopy.localRotation = Quaternion.Euler(-CanopyOpen * (1f - Smooth(hatchK)), 0f, 0f);
            Lamp(want);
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
            if (RemoteBy >= 0 && Time.unscaledTime - netAt > 2f) NetFree();   // v184 끊김 → AI 사수
            using (NetWorld.Me(Local)) using (NetWorld.Mute(RemoteBy >= 0)) Step();
        }
        private void Step()
        {
            if (sec == null || sec.Station == null || rig.yaw == null) return;
            Station st = sec.Station;
            bool live = !st.Dead && sec.Operational;
            float now = Time.time;
            if (wrecked) { charging = false; Lamp(false); Glow(0f); SpinBarrels(false); WreckPose(); return; }   // v058 잔해: 기운 채로 멈춤
            Animate(Time.deltaTime);
            RailRecoil(now);    // v110 포신 반동·열 배출 (Animate가 정한 자리에 더함)
            GatlingAudio(now);  // v110 연사 소리
            RefillMissiles(now);
            if (mState == Salvo.Reload && now >= nextFire) { mState = Salvo.Ready; pod = SalvoSize; }
            HeatGlow();
            if (now - lastHeatShot > CoolDelay) heat = Mathf.Max(0f, heat - CoolPerSec * Time.deltaTime);   // v057 식음
            if (overheated && heat <= HeatRecover) overheated = false;
            bool auxLive = live && Manned && deploy >= 1f;   // v059 보조 모듈 (Q·E, 주무기와 동시에)
            for (int i = 0; i < 2; i++) if (aux[i] != null) aux[i].Tick(i == 0 ? AuxHeldA : AuxHeldB, auxLive);
            // v056 전개가 끝나야 사격 · v109 사람이 안 타면 AI 사수 (잠금 원 = 포신 방향)
            if (!live || deploy < 1f) { charging = false; AbortSalvo(now); Rest(); Glow(0f); SpinBarrels(false); return; }
            if (!Manned) { AimFrom = rig.pitch.position; AimDir = rig.pitch.forward; AimFov = 55f; Trigger = Focus = false; }

            if (now >= nextScan) { nextScan = now + 0.25f; target = Pick(); }
            // v121 AI 사수: 포신 ~ 표적 사이를 정거장(대형 모듈 등)이 가리면 안 쏨 (0.15초마다 확인)
            if (!Manned && target != null && now >= nextLos) { nextLos = now + 0.15f; losClear = LineClear(target.AimFrom(rig.pitch.position), target.Size >= 30f ? 8f : target.Size * 0.5f); }
            bool aiOk = Manned || losClear;
            Vector3 aim = Manned ? AimPoint : target != null ? target.AimFrom(rig.pitch.position) : Vector3.zero;
            bool has = Manned || target != null;
            float turn = Kind == ModuleType.MannedGatling ? 220f : Kind == ModuleType.MannedMissile ? 110f : 45f;
            if (Manned) turn *= 2f;   // v055 사람이 조종하면 더 빨리 돎
            float err = has ? AimAt(aim, turn) : Rest();

            switch (Kind)
            {
                case ModuleType.MannedMissile: Missiles(now); break;
                case ModuleType.MannedGatling: Gatling(now, has && err < 8f && (!Manned || Trigger) && aiOk); break;
                default:
                    // v060 우클릭 = 급속 3연사 (재사용 12초, 충전 중이면 취소)
                    if (Manned && Focus && !focusPrev && burstLeft == 0)
                    {
                        if (now >= burstReadyAt) { burstLeft = 3; nextBurstShot = now; charging = false; Sfx.At("mt.charge", rig.pitch.position, 0.8f, 1.8f); }
                        else if (Local) Sfx.Play("ui.deny");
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
                    else Rail(now, has && err < 3f && (!Manned || Trigger) && aiOk);
                    break;
            }
            focusPrev = Focus;
        }

        // ── 표적: 다가오는 위협 중 이 포탑 사거리 안. 미사일·개틀링 = 정거장에 가까운 것 먼저(적 미사일 포함) / 레일건 = 큰 적 먼저 ──
        //  v121 AI 사수: 점수 순으로 보며 정거장(대형 모듈 등)에 가리지 않은 것 (앞 6개까지 확인 · 다 가리면 없음) — 사용자: 대형 모듈 뒤 적을 쏘느라 모듈을 맞힘
        private readonly List<KeyValuePair<float, Debris>> cand = new List<KeyValuePair<float, Debris>>();
        private float nextLos;
        private bool losClear = true;
        private Debris Pick()
        {
            Vector3 c = sec.Station.transform.position, p = rig.pitch.position;
            float reach = Kind == ModuleType.MannedRail ? FarRange : Range * 1.5f;   // v109 AI 사수: 개틀링·미사일은 유효 사거리 1.5배 안만 (멀리 있는 것에 탄을 낭비하지 않게)
            cand.Clear();
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat) continue;
                bool proj = d.Kind == TargetKind.Projectile;
                if (proj && (Kind == ModuleType.MannedRail || !(d is EnemyShot es && es.Rocket))) continue;
                Vector3 dp = d.transform.position;
                if (d.Gap(p) > reach) continue;   // v057 FarRange · v159 겉면까지
                float score = (dp - c).sqrMagnitude;
                if (Kind == ModuleType.MannedRail) score = d.Kind == TargetKind.Enemy ? -d.Size * 1000f - (d.Elite ? 1e6f : 0f) : score + (d.IsChunk ? 0f : 1e5f);
                else if (proj) score *= 0.25f;   // 미사일은 급함
                cand.Add(new KeyValuePair<float, Debris>(score, d));
            }
            if (cand.Count == 0) return null;
            cand.Sort((a, b) => a.Key.CompareTo(b.Key));
            if (Manned) return cand[0].Value;
            for (int i = 0; i < cand.Count && i < 6; i++)
            {
                Debris d = cand[i].Value;
                if (LineClear(d.AimFrom(p), d.Size >= 30f ? 8f : d.Size * 0.5f)) { losClear = true; nextLos = Time.time + 0.15f; return d; }
            }
            return null;
        }

        // v121 포신 자리에서 to까지 정거장(이 포탑 빼고)이 가리지 않는지 (굵기 0.5m 구 · 포탑 몸 밖 5m부터 · 표적 겉 앞까지)
        private static readonly RaycastHit[] losHits = new RaycastHit[16];
        private bool LineClear(Vector3 to, float targetR)
        {
            Vector3 from = rig.pitch.position, d = to - from;
            float m = d.magnitude;
            const float Start = 5f;
            float len = m - Start - Mathf.Max(1f, targetR);
            if (len <= 0f) return true;
            d /= m;
            int n = Physics.SphereCastNonAlloc(from + d * Start, 0.5f, d, losHits, len, GB.StationMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = losHits[i].collider;
                if (col == null) continue;
                if (sec != null && col.transform.IsChildOf(sec.transform)) continue;   // 이 포탑 (받침 · 포드 · 포신 상자)
                return false;
            }
            return true;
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
            float a = d.AngleFrom(AimFrom, AimDir, out Vector3 to), m = to.magnitude;   // v217 큰 배는 겨눈 선체로
            return m > 1f && m <= FarRange && a <= Mathf.Acos(Mathf.Clamp(cosHalf, -1f, 1f)) * Mathf.Rad2Deg;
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
                            if (!Manned && !acquiring.ContainsKey(d) && !LineClear(d.AimFrom(AimFrom), d.Hollow ? 8f : d.Size * 0.5f)) continue;   // v121 AI: 모듈 뒤 표적은 안 잠금 (잠그기 시작할 때만 확인)
                            acquiring.TryGetValue(d, out float pr);
                            pr += dt / LockTime;
                            if (pr < 1f) { acquiring[d] = pr; continue; }
                            acquiring.Remove(d);
                            locks.Add(d);
                            if (Local) Sfx.Play("mt.lock", 1f, 1f + locks.Count * 0.05f);   // v110 잠금 삑 (잠글수록 높게)
                            if (mState == Salvo.Ready) { mState = Salvo.Locking; lockEnd = now + LockWindow; }
                            if (locks.Count >= MaxLocks) break;
                        }
                    if (click && Local && locks.Count == 0) Sfx.Play("ui.deny");   // v110 잠근 표적 없이 좌클릭
                    if (mState == Salvo.Locking && locks.Count == 0) { mState = Salvo.Ready; return; }
                    if (mState == Salvo.Locking && (click || (!Manned && (locks.Count >= MaxLocks || now >= lockEnd))))   // v110 사람은 좌클릭으로만 발사 · AI는 저절로
                    {
                        // 조준 완료: 18발을 표적마다 고르게 (돌려 가며) 나눔
                        mState = Salvo.Complete;
                        completeDur = Manned ? ManualDelay : CompleteDelay;   // v110 사람은 클릭 즉시에 가깝게
                        completeAt = now + completeDur;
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
                        float dist = Vector3.Distance(mz.position, d.AimFrom(mz.position));
                        Vector3 kick = FxKit.Cone(mz.forward, 18f);   // v110 떼 지어 퍼지며 나감
                        Missile ms = Missile.Launch(mz.position, d, Damage * MissileDmgMul * RangeMul(dist), 3.5f, 0.6f, sec.Station, missileMesh, missileMats, 1.3f, kick, dist / 60f + 2f);
                        if (ms != null) { ms.Heavy = true; if (Local) ms.OnHit = MissileHit; }   // v059 명중 표시 (v109 사람이 쏠 때만) · v110 3D 연기·폭발
                        pod = Mathf.Max(0, pod - 1);
                        if (rig.missiles != null && rig.missiles.Length > 0 && rig.missiles == rig.muzzles) { mz.gameObject.SetActive(false); missilesHidden = true; }
                        TurretFx.MissileLaunch(mz, mz.forward);   // v110 섬광 · 후폭풍 연기 · 불티 · 빛 · v112 발사관 앞뒤 끝에서 (예전엔 미사일 가운데 = 발사관 속)
                        LaunchSound(mz.position, salvo.Count == salvoPlan.Count - 1);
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
            if (fire && spinSpeed <= 0f) Snd("mt.gat.spin", rig.pitch.position, 1f);   // v110 예열 (돌기 시작)
            SpinBarrels(fire);
            if (!fire || now < nextFire || spinSpeed < 900f) return;
            nextFire = now + Interval;
            lastHeatShot = now;
            heat = Mathf.Min(1f, heat + Interval / HeatSeconds * (Focus ? 1.5f : 1f));   // v059 집중 사격은 열 1.5배
            if (heat >= 1f && !overheated) { overheated = true; Sfx.At("ui.deny", rig.pitch.position); }
            int bi = barrel++;
            Transform mz = rig.muzzles[bi % rig.muzzles.Length];
            Vector3 from = mz.position;
            Vector3 aimAt = Manned ? AimPoint : target != null ? target.AimFrom(from) : from + mz.forward * Range;
            Vector3 dir = Spread((aimAt - from).normalized, Manned ? SpreadDeg : 0.4f);   // v059 조준 원 안에 고르게 퍼짐
            Vector3 to = from + dir * FarRange;
            // v112 예광탄 그림 = 맞은 적의 맞은 자리를 따라감 · 닿는 순간 불꽃·번쩍·명중 표시·소리 (TurretFx.BulletImpact)
            var spec = new TracerFx.Spec { From = from, To = to, Bright = (bi & 1) == 0, Manned = Local };
            if (Physics.Raycast(from, dir, out RaycastHit h, FarRange, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                spec.To = h.point;
                spec.Hit = true;
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d != null)
                {
                    spec.Rock = d.Kind != TargetKind.Enemy;
                    spec.Weak = h.collider.GetComponent<Weakpoint>() != null;
                    spec.Kill = d.HitFrom(Damage * RangeMul(h.distance), from, null);
                    spec.Target = d;
                    spec.OnTarget = true;
                    ReportHit(d, spec.Kill, h, dir, false);   // v059 처치 셈 · v110 불꽃은 예광탄이 닿을 때 (3D)
                }
            }
            else if (!Manned && target != null && target.Gap(from) <= Range)
            {
                // 레이가 작은 표적을 비켜 가도 포탑 판정은 맞힘 (요격 포탑과 같음)
                spec.To = target.SkinAt(aimAt, dir);
                spec.Hit = true;
                spec.Rock = target.Kind != TargetKind.Enemy;
                spec.Target = target;
                spec.OnTarget = true;
                if (target.HitFrom(Damage, from, null)) { sec.Station.AddModuleKill(); target = null; }
            }
            // v110 굵고 밝은 예광탄 (두 발마다 더 밝게) · 3D 총구 화염 · 두 발마다 탄피 · 사수석 흔들림
            TurretFx.GatlingTracer(spec);
            TurretFx.GatlingMuzzle(mz, dir);   // v112 총구를 따라감
            // v115 탄피 배출 연출 없앰 (사용자)
            lastGatShot = now;
            if (Local) OrbitCamera.Main?.GunKick(0.015f, 0f, 0.02f);   // v115 1/4로 (연사라 쌓여 화면이 계속 들리고 출렁였음 · 확대 없음)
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
                Snd("mt.rail.charge", rig.pitch.position, 1f);   // v110 오르는 충전음
                return;
            }
            float c = Charge01;
            Glow(0.35f + c * 1.6f);
            TurretFx.RailCharge(rig.muzzles[0], c, Cyan);   // v110 빛이 총구로 빨려 듦
            if (Local) OrbitCamera.Main?.GunKick(0f, 0f, c * 0.06f);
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
            railHits.Clear();
            // v112 맞은 자리 = 선체 표면 (빛줄기가 처음 닿는 곳) — 예전엔 빛줄기 축의 중심 근처라 큰 적은 선체 속에 묻혀 안 보였음
            railSurf.Clear();
            foreach (RaycastHit rh in Physics.RaycastAll(from, dir, len, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                Debris od = rh.collider.GetComponentInParent<Debris>();
                if (od != null && (!railSurf.TryGetValue(od, out RaycastHit old) || rh.distance < old.distance)) railSurf[od] = rh;
            }
            int n = 0;
            bool anyKill = false;
            foreach (Debris o in tmp)
            {
                if (o == null || o.Hp01 <= 0f) continue;
                if (!o.LineHit(from, dir, len, 0.6f, out float along)) continue;
                float dealt = dmg * RangeMul(along);
                bool kill = o.HitFrom(dealt, from, RailNode);
                if (kill) { sec.Station.AddModuleKill(); anyKill = true; }
                Vector3 hp = railSurf.TryGetValue(o, out RaycastHit sh) ? sh.point : from + dir * Mathf.Max(0f, along - o.Size * 0.35f);
                railHits.Add(new TurretFx.RailHit { Pos = hp, Size = o.Size, Kill = kill, Target = kill ? null : o, Dmg = dealt });
                if (Local)
                {
                    MarkHit(kill, false);   // v059 명중 표시 · v110 맞은 자리마다 HUD 표식 + 소리 · v112 피해 숫자 + 화면 소리(첫 표적)
                    RailMarks.Add(new RailMark { Pos = hp, Time = Time.time, Kill = kill, Size = o.Size, Dmg = dealt, Target = kill ? null : o, Local = o.transform.InverseTransformPoint(hp) });
                    if (n == 0) Sfx.Play("mt.rail.hit", 1f, 1f);
                    else if (n < 4) Sfx.At("mt.rail.hit", hp, 1f, 1f + n * 0.08f);
                }
                n++;
                dmg *= 1f - RailFalloff;
            }
            if (Local) { LastRailHits = n; LastRailTime = Time.time; if (anyKill) Sfx.Play("mt.kill", 1f, 0.9f); }
            // v060 탄자 + 나선 궤적 → v110 단발 에너지포: 굵은 빛줄기 + 충격파 고리 + 관통한 자리마다 큰 섬광 (TurretFx)
            TurretFx.RailShot(from, end, fx, Cyan, railHits);
            Snd("mt.rail.fire", from, fx >= 1f ? 1f : 0.7f, fx >= 1f ? 1f : 1.15f);
            railKick = Mathf.Max(railKick, fx);
            ventUntil = Time.time + 0.9f * fx;
            if (Local) OrbitCamera.Main?.GunKick(2.4f * fx, 4.5f * fx, 0.4f * fx);   // v115 조금 약하게 (3.2 · 7 · 0.55)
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
            Missile rk = Missile.Rocket(mz.position, dir, Damage * MissileDmgMul * 1.3f, 3.5f, 0.6f, sec.Station, missileMesh, missileMats, 1.3f, FarRange / 100f + 1f);
            rk.OnHit = MissileHit;
            rk.Heavy = true;   // v110 3D 연기·폭발
            if (rig.missiles != null && rig.missiles.Length > 0 && rig.missiles == rig.muzzles) { mz.gameObject.SetActive(false); missilesHidden = true; }
            TurretFx.MissileLaunch(mz, dir);
            LaunchSound(mz.position, true);
        }

        // ── v110 소리·반동 도우미 ──
        // 사람이 타면 화면 소리(2D · 크게), AI면 포탑 자리 소리(3D)
        private void Snd(string key, Vector3 at, float vol, float pitch = 1f)
        {
            if (Local) Sfx.Play(key, vol, pitch);
            else Sfx.At(key, at, vol * 0.8f, pitch);
        }

        // 미사일 한 발 발사음 (일제 사격 첫 발 = 크게 + 화면이 크게 흔들림)
        private void LaunchSound(Vector3 at, bool first)
        {
            Snd("mt.msl.launch", at, first ? 1f : 0.72f, Random.Range(0.92f, 1.08f));
            if (Local) OrbitCamera.Main?.GunKick(first ? 0.45f : 0.04f, first ? 1f : 0.06f, first ? 0.14f : 0.035f);   // v115 약하게 (18발마다 쌓여 멀미 · 첫 발만 또렷이)
        }

        // 레일건: 쏘면 포신이 확 밀렸다 돌아옴 + 0.9초 동안 옆으로 흰 김
        private void RailRecoil(float now)
        {
            if (Kind != ModuleType.MannedRail || rig.barrel == null) return;
            if (railKick > 0f)
            {
                railKick = Mathf.MoveTowards(railKick, 0f, Time.deltaTime * 1.7f);
                float e = railKick * railKick;
                rig.barrel.localPosition -= Vector3.forward * (0.8f * e);
            }
            if (now < ventUntil && now >= nextVent)
            {
                nextVent = now + 0.09f;
                TurretFx.Vent(rig.barrel.position + rig.pitch.up * 0.6f, rig.pitch.right, rig.pitch.forward, 1f);
            }
        }

        // 개틀링 연사 소리: 쏘는 동안 BRRRT 반복 (발사 속도에 맞춰 높이) · 멈추면 꼬리(울림·회전음이 내려감)
        private bool gatLoopTried;
        private void GatlingAudio(float now)
        {
            if (Kind != ModuleType.MannedGatling) return;
            bool firing = now - lastGatShot < 0.09f;
            if (firing && gatLoop == null && !gatLoopTried)
            {
                gatLoopTried = true;
                AudioClip c = Resources.Load<AudioClip>("Sound/MT/gat_loop");
                if (c != null)
                {
                    gatLoop = gameObject.AddComponent<AudioSource>();
                    gatLoop.clip = c;
                    gatLoop.loop = true;
                    gatLoop.playOnAwake = false;
                    gatLoop.rolloffMode = AudioRolloffMode.Linear;
                    gatLoop.minDistance = 20f;
                    gatLoop.maxDistance = 220f;
                    gatLoop.dopplerLevel = 0f;
                    gatLoop.priority = 8;
                }
            }
            gatVol = Mathf.MoveTowards(gatVol, firing ? 1f : 0f, Time.unscaledDeltaTime * (firing ? 30f : 12f));
            if (gatLoop != null)
            {
                gatLoop.spatialBlend = Local ? 0f : 1f;
                gatLoop.volume = (Local ? 0.62f : 0.32f) * GameSettings.SfxVol * gatVol;
                gatLoop.pitch = Mathf.Clamp(sec.Def.Rate[Lv] / 60f, 0.6f, 1.3f);
                if (gatVol > 0.001f && !gatLoop.isPlaying) gatLoop.Play();
                else if (gatVol <= 0.001f && gatLoop.isPlaying) gatLoop.Stop();
            }
            if (gatWasFiring && !firing) Snd("mt.gat.tail", rig.pitch.position, 1f);
            gatWasFiring = firing;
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
