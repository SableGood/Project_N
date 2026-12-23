using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // 플레이어 (생명선에 묶인 채 정거장 주위에서 움직임)
    //  v055 탑승(운용)이 기본: 몸은 사령부 안(숨김·충돌 끔), 탑승 카메라 방향(Frame)만 WASD·허공 끌기로 정거장 둘레를 돎.
    //       좌클릭 선택·끌기 회전·누르고 있으면 원격 수리 (사령부에서 빔). B = 선외 활동(에어록 밖으로), G = 유인 포탑 사수
    //  v059 탑승 카메라 이동 = 화살표 (WASD는 명령판) · 선외 활동 = F · 콘솔에서 유인 포탑 W(탑승) → 사수석, F로 내리면 콘솔로
    //       선외 활동(1인칭·3인칭): 자유 이동·사격. B = 탑승 (에어록 25m 안이면 바로, 밖이면 생명선 회수로 끌려 들어감)
    //       슈트 0 = 강제 회수 → 탑승, 6초 동안 선외 활동 불가 · 사령부 업그레이드: Lv3 슈트 장갑 +40%·생명선 +15m, Lv5 추진 +25%·재장전 -20%
    //  아래는 v054까지의 설명 (전술 뷰 = 지금의 탑승)
    //  - 전술 뷰: 정거장을 둘러싼 구면 위를 돎. 플레이어는 화면 가운데 고정, WASD로 돌면 정거장이 돌아가 보임
    //            좌클릭: 모듈(또는 빈 자리) 선택 → 선택 창에서 건설·업그레이드·해체. 누르고 있으면 수리. Esc: 선택 해제
    //  - 1인칭: 자유 이동. WASD 앞뒤좌우(보는 방향 기준 수평), Space 위·Ctrl 아래. 정거장은 뚫지 않고 미끄러짐. 좌클릭: 사격
    //            숫자 1~6: 무장 교체 (WP01~06, Weapons.cs), R: 재장전. 슈트 내구도 0이면 생명선 회수(전술 뷰로, 잠깐 1인칭 불가)
    //            전술 뷰로 돌아가면 구면 반지름으로 부드럽게 돌아감
    //  - 관성 없음 (0.1초 안에 멈춤). 생명선은 에어록에 묶인 연출
    [RequireComponent(typeof(Rigidbody))]
    public class TetherPlayer : MonoBehaviour
    {
        [Header("궤도 이동")]
        public float orbitRadius = 26f;
        public float orbitSpeed = 70f;   // 도/초
        [Header("1인칭 자유 이동")]
        public float fpSpeed = 10f;
        public float maxRange = 70f;     // 정거장 중심에서 이만큼까지 (생명선 길이)
        [Header("슈트 (1인칭 피격)")]
        public float suitRegen = 8f;          // 마지막 피격 4초 뒤부터 초당 회복
        public float recallLock = 6f;         // 생명선 회수 뒤 1인칭 불가 시간
        [Header("수리 (전술 뷰)")]
        public float repairRate = 45f;
        public float repairRange = 32f;   // 궤도 반지름 26m 기준: 그 구획 쪽으로 돌아가면 닿는 거리

        public Quaternion Frame => frame;   // 전술 뷰 기준: Frame*back = 정거장에서 플레이어 쪽(바깥), Frame*up = 화면 위
        public StationSection RepairTarget { get; private set; }
        public bool Repairing { get; private set; }
        public bool RepairTooFar { get; private set; }
        public int Kills { get; private set; }
        // v052 고르면 소리 (같은 자리를 다시 고르면 조용히)
        public ModuleSlot Selected
        {
            get => selected;
            set { if (value != null && value != selected) Sfx.Play("ui.select"); selected = value; if (value != null) SelectedTarget = null; }
        }
        // v057 전술 뷰에서 누른 적·데브리 (정보·초상화) — 모듈을 고르면 풀림
        public Debris SelectedTarget { get; set; }
        private ModuleSlot selected;
        public float LastHitTime { get; private set; } = -99f;    // 1인칭 명중 표시
        public float LastKillTime { get; private set; } = -99f;
        public float LastFriendlyHitTime { get; private set; } = -99f;   // 아군 모듈을 맞힘 (파괴 시험)
        public static bool FpAimValid { get; private set; }   // 1인칭 조준점 (요격 '공중 지원 요청'이 씀)
        public static Vector3 FpAim { get; private set; }
        public static TetherPlayer Main { get; private set; }   // 적(침투병·미사일)이 노리는 플레이어

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { FpAimValid = false; FpAim = Vector3.zero; Main = null; }

        // ── 무장 (1인칭) ──
        public WeaponDef Weapon => WeaponDefs.All[weaponIndex];
        public int WeaponIndex => weaponIndex;
        public int Ammo(int i) => ammo[i];
        public bool Reloading => reloading;
        public float Reload01 => reloading ? 1f - Mathf.Clamp01((reloadEnd - Time.time) / Mathf.Max(0.01f, reloadDur)) : 0f;
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / Mathf.Max(0.01f, Weapon.Charge)) : 0f;
        public float Gauge => gauge;
        public bool Overheated => overheat;
        public float LastWeakHitTime { get; private set; } = -99f;
        public float LastRepairShotTime { get; private set; } = -99f;
        // v024 탄 퍼짐(원뿔 반각, 도) — 조준점도 이 값으로 벌어짐 · 조준선에 걸린 것 (조준점 색·수리 표시·표식 대상)
        public float SpreadNow => Mathf.Max(Weapon.SpreadBase, bloom);
        public Debris AimDebris { get; private set; }
        public StationSection AimSection { get; private set; }
        // v057 선외 활동: 조준한 유인 포탑 (TurretBoardRange 안) → F 탑승 · 내리면 그 옆에서 다시 선외 활동
        public MannedTurret AimTurret { get; private set; }
        public const float TurretBoardRange = 18f;
        // v058 사령부도 같은 방식: 겨누면 테두리 + "F 탑승" (HubBoardRange 안) → 바로 탑승. B = 생명선 회수 (에어록으로)
        public StationSection AimHub { get; private set; }
        public const float HubBoardRange = 22f;
        public HangarModule AimHangar { get; private set; }   // v061 F = 탑승 출격 (격납고를 가까이에서 겨눔)
        public const float HangarBoardRange = 32f;
        public ArmoryModule AimArmory { get; private set; }   // v064 F = 무기고 보급·상점 (가까이에서 겨눔)
        public ModuleSlot AimBuild { get; private set; }      // v069 정비형 슈트: F = 원격 건설·강화 (겨눈 빈 자리·모듈, 하늘색 테두리)
        public static readonly Color BuildOutline = new Color(0.45f, 0.82f, 1f);
        public static bool PanelOpen => ArmoryModule.Open != null || RemoteBuild.Open != null;
        public static void ClosePanels() { ArmoryModule.Close(); RemoteBuild.Close(); }
        private bool rmbBlock;   // 패널을 우클릭으로 닫은 뒤 버튼을 뗄 때까지 보조 사격 막음
        // v065 OR-15N 광학 센서 증강: 조준점에서 AssistCone° 안의 표적 (직접 겨누고 있으면 없음) → 개인 화기 사격이 그쪽으로 휨
        public Debris AssistTarget { get; private set; }
        public float AimDist { get; private set; } = 999f;
        public Vector3 Velocity => tanVel;
        // ── 슈트 ──
        public static float SuitMax => 100f * Upgrades.SuitHpMul;   // v063 전투형 슈트 +40%
        public float SuitHp { get; private set; } = 100f;
        public float LastSuitHitTime { get; private set; } = -99f;
        public Vector3 LastSuitHitFrom { get; private set; }
        public int Recalls { get; private set; }
        // v064 무기고 개인 방어막: 슈트보다 먼저 피해를 받음 · 5초 안 맞으면 초당 10 회복
        public static float ShieldMax => Upgrades.PersonalShield;
        public float Shield { get; private set; }

        private int weaponIndex;
        private readonly int[] ammo = new int[WeaponDefs.All.Length];
        private int burst, shotCount;          // 연사 수(손을 떼면 처음부터) · 예광탄 세기
        private float lastShotTime = -99f, bloom;
        private bool reloading, charging, overheat;
        private int reloadPhase;   // v052 재장전 소리 단계
        private float reloadEnd, reloadDur = 1f, chargeStart, gauge = 100f, gaugeIdleAt;
        private bool forcedReel;
        private float reelStart;
        private Vector3 boardVel;   // v055 탑승 카메라 공전 (단위 구 위 속도)
        public float Speed => tanVel.magnitude;
        // v016 확장: 정거장이 커지면 궤도 반지름·생명선·수리 거리가 따라 늘어남
        private float OrbitR => station != null ? Mathf.Max(orbitRadius, station.Extent + 9f) : orbitRadius;
        private float RangeR => (station != null ? Mathf.Max(maxRange, station.Extent + 45f) : maxRange) + Upgrades.LifelineBonus;   // v057 슈트 강화: 생명선
        public Vector3 BackPoint => Anim != null ? Anim.BackPoint : transform.TransformPoint(new Vector3(0f, 0.05f, -0.3f));   // v036 배낭 아래 회색 받침 (생명선 연결) · v041 몸 움직임을 따라감
        public PlayerAnim Anim { get; set; }   // v041 3인칭 움직임 (PlayerAnim이 스스로 등록)
        public bool FirstPerson => cam != null && cam.FirstPerson;
        public bool Eva => cam != null && (cam.Eva || cam.LinkedEva);   // v055 선외 활동 중 (1인칭·3인칭) — 적이 노리고 슈트가 맞는 건 이때만 · v109 지휘 링크 중에도 몸은 밖
        public bool Reeling { get; private set; }    // v055 생명선 회수로 에어록에 끌려 들어가는 중
        public const float BoardRange = 25f, ReelSpeed = 28f;
        public float AirlockDist => station != null ? Vector3.Distance(transform.position, station.TetherAnchor.position) : 0f;
        public float LifelineMax => RangeR;
        public float LifelineNow => station != null ? (transform.position - station.transform.position).magnitude : 0f;
        // 에어록을 나설 때 보는 쪽 (정거장 중심에서 에어록 쪽 수평 바깥)
        public Vector3 EvaStartDir
        {
            get
            {
                if (station == null) return Vector3.forward;
                Vector3 o = Vector3.ProjectOnPlane(station.TetherAnchor.position - station.transform.position, station.transform.up);
                return o.sqrMagnitude > 1e-4f ? o.normalized : Vector3.forward;
            }
        }
        // v057 슈트 강화 (사령부 명령판 → 슈트 창). 예전엔 사령부 레벨에 묶여 있었음
        private float ArmorMul => Upgrades.SuitArmorMul;
        private float FpSpeedNow => fpSpeed * Upgrades.ThrustMul;
        private float ReloadMul => Upgrades.ReloadMul;
        public float MoveSpeedMax => Eva ? FpSpeedNow : OrbitSpeedNow * Mathf.Deg2Rad * OrbitR;   // 지금 시점의 최고 이동 속도 (m/s)
        // v044 공전 속도: 카메라를 가까이 당길수록 느리게 — v055 탑승 카메라 거리(정거장 중심 기준) 50m 40°/초 → 200m 이상 70°/초
        public float OrbitSpeedNow => cam != null ? orbitSpeed * Mathf.Lerp(40f / 70f, 1f, Mathf.InverseLerp(50f, 200f, cam.Distance)) : orbitSpeed;
        public Vector3 RepairPoint { get; private set; }   // 수리 빔이 닿은 곳 (3인칭 오른팔이 가리킴)
        public Vector3 HandTip => Anim != null && Anim.HasArms ? Anim.GunTip : transform.TransformPoint(new Vector3(0.38f, 0.1f, 0.65f));   // 3인칭 수리 빔·탄도 시작점 (v056 손에 든 무기 총구)

        private Rigidbody rb;
        private OrbitCamera cam;
        private Station station;
        private LineRenderer rope, beam;
        private float nextFire;
        private bool pressOnUi;
        // v027 전술 뷰: 허공 좌클릭 끌기 = 정거장 둘레로 시점 회전 (WASD 공전과 같은 길)
        private const float DragDegPerPx = 0.22f;
        private bool dragView;
        private float dragPx;
        private Vector3 dragMove;
        private Quaternion frame = Quaternion.identity;
        private Vector3 tanVel;
        private float radius;
        private const int RopePoints = 32;

        public void Init(OrbitCamera c, Station s)
        {
            cam = c;
            station = s;
            Main = this;
            for (int i = 0; i < ammo.Length && i < WeaponDefs.All.Length; i++) ammo[i] = WeaponDefs.All[i].Mag;
            Vector3 n = transform.position - s.transform.position;
            n = n.sqrMagnitude > 0.01f ? n.normalized : Vector3.back;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
            if (up.sqrMagnitude < 0.01f) up = Vector3.forward;
            frame = Quaternion.LookRotation(-n, up.normalized);
            radius = orbitRadius;
            transform.SetPositionAndRotation(s.transform.position + n * orbitRadius, frame);
            // v055 탑승으로 시작: 몸은 사령부 안 (충돌 끔)
            bodyCol = GetComponent<Collider>();
            if (bodyCol != null) bodyCol.enabled = false;
            transform.position = ParkPos;
        }

        private Vector3 ParkPos => station == null ? transform.position : station.Command != null ? station.Command.transform.position : station.transform.position;

        // ── v055 탑승 ↔ 선외 활동 · 사수 ──
        public void RequestEva()
        {
            if (cam == null || !cam.Boarded || cam.Switching || station == null || station.Dead) return;
            if (cam.Linked) { cam.EndLink(); return; }   // v109 지휘 링크 중: 콘솔 '선외 활동' = 돌아가기
            if (cam.EvaLocked)
            {
                Alerts.Push($"슈트 정비 중 · {cam.EvaLockUntil - Time.time:0}초 뒤 선외 활동 가능", new Color(1f, 0.7f, 0.35f), 1.6f);
                Sfx.Play("ui.deny");
                return;
            }
            cam.RequestMode(cam.LastEva);
        }

        public void RequestBoard()
        {
            if (cam == null || !cam.Eva || cam.Switching || Reeling) return;
            if (AirlockDist <= BoardRange) cam.RequestMode(OrbitCamera.View.Board);
            else StartReel(false);
        }

        // v057 유인 포탑은 선외 활동 중 가까이 가서 F로 탐 (사령부에서 바로 넘어가는 길은 없앰)
        public bool TryGunner(MannedTurret t)
        {
            if (cam == null || !cam.Eva || cam.Switching || Reeling) return false;
            string why = t == null ? "대형 포탑이 없음 · 사령부 윗면에 지을 수 있음" : !t.Live ? "대형 포탑 작동 불가 (손상·동력)" : null;
            if (why != null) { Alerts.Push(why, new Color(1f, 0.7f, 0.35f), 1.6f); Sfx.Play("ui.deny"); return false; }
            if (!cam.RequestMode(OrbitCamera.View.Gun)) return false;
            gunFromBoard = false;
            return true;
        }

        public void ExitTurret()
        {
            if (cam == null || !cam.Gunner || cam.Switching) return;
            cam.RequestMode(gunFromBoard ? OrbitCamera.View.Board : cam.LastEva);   // v059 탑승 콘솔에서 탔으면 콘솔로
        }

        // v059 탑승 콘솔(정거장 뷰)에서 유인 포탑을 고르고 W(탑승) → 사수석. 내리면(F) 다시 탑승 콘솔
        private bool gunFromBoard;

        // v061 주인공 기체 탑승 출격: 정거장 뷰(격납고 D) · 선외 활동(격납고를 겨누고 F). 착함하면 탔던 곳으로 (선외 활동은 격납고 옆)
        private bool heroFromBoard;
        private OrbitCamera.View heroExitTo = OrbitCamera.View.Board;
        public bool BoardHero(HangarModule hg)
        {
            if (cam == null || cam.Switching || Reeling || !(cam.Boarded || cam.Eva) || station == null || station.Dead) return false;
            string why = hg == null ? "격납고가 없음" : hg.BoardBlock;
            if (why != null) { Alerts.Push(why, new Color(1f, 0.7f, 0.35f), 1.6f); Sfx.Play("ui.deny"); return false; }
            if (cam.Linked) { LinkDeny(); return false; }   // v109
            heroFromBoard = cam.Boarded;
            if (!hg.Board()) return false;
            cam.RequestMode(OrbitCamera.View.Pilot);
            return true;
        }

        // HangarModule이 부름 (착함 끝 · 기체를 잃음). forced = 사령부로
        public void ExitHero(bool forced)
        {
            if (cam == null) return;
            heroExitTo = heroFromBoard || forced || station == null || station.Dead ? OrbitCamera.View.Board : cam.LastEva;
            if (cam.Linked && cam.LinkFrom == OrbitCamera.View.Pilot)
            {
                // v109 지휘 링크 중에 기체가 착함·손실 → 링크만 풀림 (사령부 안)
                cam.DropLink(false);
                Alerts.Push("지휘 링크 끝 · 기체 착함 → 사령부", new Color(0.45f, 0.9f, 1f), 2f);
                return;
            }
            if (cam.Piloting && !cam.Switching) cam.RequestMode(heroExitTo);   // 바뀌는 중이면 Update가 다시
        }
        public bool BoardTurret(MannedTurret t)
        {
            if (cam == null || !cam.Boarded || cam.Switching) return false;
            if (cam.Linked) { LinkDeny(); return false; }   // v109
            if (t == null || !t.Live) { Alerts.Push("대형 포탑 작동 불가 (손상·동력)", new Color(1f, 0.7f, 0.35f), 1.6f); Sfx.Play("ui.deny"); return false; }
            if (!cam.RequestMode(OrbitCamera.View.Gun)) return false;
            gunFromBoard = true;
            return true;
        }

        // v109 지휘 링크 중엔 콘솔에서 다른 자리(포탑·기체)로 못 감
        private static void LinkDeny()
        {
            Alerts.Push("지휘 링크 중 · T(또는 F)로 돌아간 뒤", new Color(1f, 0.7f, 0.35f), 1.6f);
            Sfx.Play("ui.deny");
        }

        // v109 지휘 링크가 풀림 (돌아갈 곳이 없어짐 · 슈트 한계): 밖에 남았던 몸은 사령부 안으로
        public void OnLinkDropped(OrbitCamera.View from, bool forced)
        {
            if (from != OrbitCamera.View.Fp && from != OrbitCamera.View.Tp) return;
            Reeling = false;
            charging = false;
            tanVel = Vector3.zero;
            if (bodyCol == null) bodyCol = GetComponent<Collider>();
            if (bodyCol != null) bodyCol.enabled = false;
            rb.position = ParkPos;
            transform.position = ParkPos;
            rp = null;
            if (forced) cam.LockEva(Mathf.Max(1f, recallLock - Upgrades.RecallLockCut));
        }

        private void StartReel(bool forced)
        {
            Reeling = true;
            forcedReel |= forced;
            reelStart = Time.time;
            charging = false;
            Sfx.Play("ui.select");
            if (forced) Comms.Say("경고: 슈트 한계. 생명선을 강제 회수합니다.", CommsKind.Alert, 4f);   // v057 OR-10N 교신
            else Alerts.Push("생명선 회수 · 에어록으로", new Color(0.45f, 0.9f, 1f), 2f);
        }

        // 생명선 회수: 에어록 쪽으로 끌려감 (정거장 겉면은 미끄러짐). 25m의 60% 안이거나 4초가 지나면 탑승
        private void Reel(float dt)
        {
            Vector3 a = station.TetherAnchor.position;
            Vector3 to = a - rb.position;
            float d = to.magnitude;
            if (d <= BoardRange * 0.6f || Time.time - reelStart > 4f)
            {
                tanVel = Vector3.zero;
                cam.RequestMode(OrbitCamera.View.Board);   // 바뀌는 중이면 다음 프레임에 다시 (OnViewChanged가 Reeling을 끔)
                return;
            }
            tanVel = Vector3.MoveTowards(tanVel, to / d * ReelSpeed, ReelSpeed * 6f * dt);
            Vector3 next = rb.position + Slide(rb.position, tanVel * dt);
            Vector3 fwd = Vector3.ProjectOnPlane(-to, Vector3.up);
            Quaternion rot = fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : rb.rotation;
            rb.MovePosition(Depenetrate(next, rot));
            rb.MoveRotation(rot);
        }

        // OrbitCamera가 시점을 바꿀 때 (가림막 가운데)
        public void OnViewChanged(OrbitCamera.View old, OrbitCamera.View v)
        {
            bool outNow = v == OrbitCamera.View.Fp || v == OrbitCamera.View.Tp;
            bool outBefore = old == OrbitCamera.View.Fp || old == OrbitCamera.View.Tp;
            if (bodyCol == null) bodyCol = GetComponent<Collider>();
            if (cam.LinkSwitch && (outNow || outBefore))
            {
                // v109 지휘 링크: 몸은 밖 그 자리 그대로 (충돌·생명선 유지) · 전술 뷰는 몸이 있는 쪽에서 시작
                charging = false;
                tanVel = Vector3.zero;
                if (v == OrbitCamera.View.Board) ResetFrame();
                return;
            }
            if (outNow && !outBefore)
            {
                // 에어록에서 나감: 에어록 앞 2.5m, 바깥을 봄 · v057 포탑에서 내림: 캐노피 옆, 보던 쪽
                bool fromGun = old == OrbitCamera.View.Gun && MannedTurret.Active != null;
                bool fromHero = old == OrbitCamera.View.Pilot && HangarModule.LastPiloted != null;   // v061 격납고 옆
                Vector3 o = fromGun ? cam.transform.forward : fromHero ? HangarModule.LastPiloted.ExitDir : EvaStartDir;
                if (Vector3.ProjectOnPlane(o, Vector3.up).sqrMagnitude < 1e-3f) o = Vector3.forward;
                Quaternion rot = Quaternion.LookRotation(o, Vector3.up);
                Vector3 p = fromGun ? MannedTurret.Active.ExitPoint : fromHero ? HangarModule.LastPiloted.ExitPoint : station.TetherAnchor.position + o * 2.5f;
                if (bodyCol != null) bodyCol.enabled = true;
                p = Depenetrate(p, rot);
                rb.position = p;
                rb.rotation = rot;
                transform.SetPositionAndRotation(p, rot);
                tanVel = Vector3.zero;
                rp = null;   // 생명선 다시 펼침
                Reeling = false;
            }
            else if (!outNow && outBefore)
            {
                if (v == OrbitCamera.View.Board) ResetFrame();   // 탑승 카메라는 플레이어가 있던 쪽에서 시작
                Reeling = false;
                if (forcedReel) { forcedReel = false; cam.LockEva(Mathf.Max(1f, recallLock - Upgrades.RecallLockCut)); }
                charging = false;
                tanVel = Vector3.zero;
                if (bodyCol != null) bodyCol.enabled = false;
                rb.position = ParkPos;
                transform.position = ParkPos;
            }
        }

        // 지금 자리 기준으로 전술 뷰 방향을 다시 잡음 (화면 위 = 세상 위에 가깝게)
        private void ResetFrame()
        {
            Vector3 n = rb.position - station.transform.position;
            n = n.sqrMagnitude > 0.01f ? n.normalized : Vector3.back;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
            if (up.sqrMagnitude < 0.01f) up = Vector3.forward;
            frame = Quaternion.LookRotation(-n, up.normalized);
            radius = (rb.position - station.transform.position).magnitude;
        }

        // v063 슈트 종류를 고르면: 모델을 그 슈트로 바꾸고 체력 최대치가 바뀌면 같은 비율로
        private void OnSuitChanged(SuitKind k)
        {
            float before = SuitHp;
            SuitHp = Mathf.Min(SuitMax, before * Upgrades.SuitHpMul);
            PlayerModel.ApplySuit(Upgrades.ModelOf(k));   // v092 기본형이면 처음 모델로 되돌림
        }

        void OnDestroy() { Upgrades.SuitChanged -= OnSuitChanged; }

        void Awake()
        {
            Upgrades.SuitChanged += OnSuitChanged;
            SuitHp = SuitMax;   // v088 모함에서 고른 슈트 (전투형 = 체력 +40%)로 시작
            rb = GetComponent<Rigidbody>();
            // v047 단색 선 → 꼬인 케이블 무늬(생명줄) · 앞으로 흐르는 빔(수리)
            rope = NewLine("Lifeline", 0.1f, null);
            BeamTex.Apply(rope, BeamTex.Style.Rope, new Color(1f, 0.62f, 0.2f), 0.35f);
            rope.positionCount = RopePoints;
            rope.enabled = true;
            beam = NewLine("RepairBeam", 0.1f, null);
            BeamTex.Apply(beam, BeamTex.Style.Beam, new Color(0.4f, 1f, 0.55f), 1.2f, 3f);
        }

        private static LineRenderer NewLine(string name, float width, Material m)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = lr.endWidth = width;
            lr.sharedMaterial = m;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void Update()
        {
            if (station == null || cam == null) return;
            Repairing = false;
            RepairTooFar = false;
            RepairTarget = null;
            FpAimValid = false;
            AimDebris = null;
            AimSection = null;
            AimTurret = null;
            AimHub = null;
            AimHangar = null;
            AimArmory = null;
            AimBuild = null;
            AimDist = 999f;
            if (station.Dead || GrayboxHUD.Paused) return;
            if (Time.time - LastSuitHitTime > 4f) SuitHp = Mathf.Min(SuitMax, SuitHp + suitRegen * Upgrades.SuitRegenMul * Time.deltaTime);
            Shield = ShieldMax > 0f && Time.time - LastSuitHitTime > 5f ? Mathf.Min(ShieldMax, Shield + 10f * Time.deltaTime) : Mathf.Min(Shield, ShieldMax);
            UpdateWeapon(cam.Eva && !Reeling && !cam.Switching);
            if (cam.Eva)
            {
                Transform ct = cam.transform;
                Vector3 ao = cam.AimOrigin;
                if (Physics.Raycast(ao, ct.forward, out RaycastHit ah, 200f, GB.ShootMask, QueryTriggerInteraction.Ignore))
                {
                    FpAim = ah.point;
                    AimDist = ah.distance;
                    AimDebris = ah.collider.GetComponentInParent<Debris>();
                    if (AimDebris == null) AimSection = SectionOf(ah.collider);
                    MannedTurret mt = AimSection != null ? AimSection.GetComponent<MannedTurret>() : null;   // v057 F 탑승
                    HangarModule hgm = AimSection != null ? AimSection.GetComponent<HangarModule>() : null;   // v061 격납고
                    ArmoryModule arm = AimSection != null ? AimSection.GetComponent<ArmoryModule>() : null;   // v064 무기고
                    if (mt != null && mt.Live && ah.distance <= TurretBoardRange) AimTurret = mt;
                    else if (hgm != null && AimSection.State != SectionState.Lost && ah.distance <= HangarBoardRange) AimHangar = hgm;
                    else if (arm != null && AimSection.State != SectionState.Lost && ah.distance <= ArmoryModule.UseRange) AimArmory = arm;
                    else if (AimSection != null && AimSection.IsHub && AimSection.State != SectionState.Lost && ah.distance <= HubBoardRange) AimHub = AimSection;
                }
                else FpAim = ao + ct.forward * 100f;
                FpAimValid = true;
                if (Upgrades.Suit == SuitKind.Engineer && AimTurret == null && AimHangar == null && AimArmory == null && AimHub == null) AimBuild = AimSlot(ao, ct.forward);   // v069
                FindAssist(ao, ct.forward);
                // v058 F = 탑승·상호작용: 겨눈 유인 포탑 → 사수석 · 겨눈 사령부 → 탑승 (아무것도 안 겨누면 안내만) · B = 생명선 회수
                if (!GB.RMB) rmbBlock = false;
                if (PanelOpen && GB.RMBDown) { ClosePanels(); rmbBlock = true; }   // v069 우클릭 = 패널 닫기
                if (!Reeling && !cam.Switching && GB.Pressed(Key.F))
                {
                    if (PanelOpen) ClosePanels();   // v064 무기고 상점 · v069 원격 건설 창: 무엇이 열려 있든 F = 닫기 (다른 창이 겹쳐 안 열림)
                    else if (AimTurret != null) TryGunner(AimTurret);
                    else if (AimHangar != null) BoardHero(AimHangar);
                    else if (AimArmory != null) AimArmory.Use(this);
                    else if (AimHub != null) cam.RequestMode(OrbitCamera.View.Board);
                    else if (AimBuild != null) RemoteBuild.Toggle(AimBuild);   // v069 정비형 원격 건설 (C → F)
                    else { Alerts.Push("F 탑승: 사령부·대형 포탑·격납고를 가까이에서 겨눔 · 무기고 = 보급·상점 · B = 생명선 회수", new Color(0.45f, 0.9f, 1f), 1.8f); Sfx.Play("ui.deny"); }
                }
                else if (!Reeling && !cam.Switching && GB.Pressed(Key.B)) RequestBoard();
                RemoteBuild.Tick(this, station);
            }
            else if (cam.Gunner)
            {
                if (!cam.Switching && GB.Pressed(Key.F)) ExitTurret();   // v057 내리면 포탑 옆에서 선외 활동 · v059 콘솔에서 탔으면 콘솔로 (B는 뺌)
            }
            else if (cam.Piloting)
            {
                // v061 기체 조종 (F = 자동 귀환은 HangarModule) · 내렸는데 시점이 남았으면 돌려놓음
                if (HangarModule.Piloted == null && !cam.Switching) cam.RequestMode(heroExitTo);
            }
            else
            {
                // v059 선외 활동 = F (GrayboxHUD.ConsoleHotkeys, B는 뺌)
                if (GB.LMBDown)
                {
                    pressOnUi = GrayboxHUD.PointerOverUi;   // 선택 창 위에서 누른 건 창 버튼 몫
                    dragView = false;
                    if (!pressOnUi && GrayboxHUD.HoverThreat != null)
                    {
                        // v057 적·데브리 네모를 누름 → 그 정보·초상화
                        Selected = null;
                        SelectedTarget = GrayboxHUD.HoverThreat;
                        Sfx.Play("ui.select");
                    }
                    else if (!pressOnUi && !Select()) { dragView = true; dragPx = 0f; }   // v027 허공을 누름 → 끌면 시점 회전, 그냥 떼면 선택 해제
                }
                if (GB.LMB && !pressOnUi)
                {
                    if (!dragView) TryRepair();
                    else
                    {
                        Vector2 d = GB.MouseDelta;
                        dragPx += d.magnitude;
                        if (dragPx > 4f)
                        {
                            // 세상을 잡아 끄는 느낌: 마우스를 오른쪽으로 끌면 정거장이 오른쪽으로 돎 (= 내가 왼쪽으로 돎)
                            float k = DragDegPerPx * Mathf.Deg2Rad;   // v055 단위 구 (탑승 카메라 방향)
                            dragMove += (frame * Vector3.right) * (-d.x * k) + (frame * Vector3.up) * (-d.y * k);
                        }
                    }
                }
                else if (dragView)
                {
                    if (dragPx <= 4f) { Selected = null; SelectedTarget = null; }
                    dragView = false;
                }
            }
        }

        void FixedUpdate()
        {
            if (cam == null || station == null) return;
            float dt = Time.fixedDeltaTime;
            Vector3 c = station.transform.position;

            float ix = (GB.Held(Key.D) ? 1f : 0f) - (GB.Held(Key.A) ? 1f : 0f);
            float iz = (GB.Held(Key.W) ? 1f : 0f) - (GB.Held(Key.S) ? 1f : 0f);
            if (ArmoryModule.Open != null) ix = iz = 0f;   // v069 무기고 상점(넓은 창·마우스) 동안 못 움직임
            if (!cam.Eva)
            {
                // v059 탑승 카메라 이동 = 화살표 (WASD는 명령판 단축키 Q W E / A S D / Z X F)
                ix = (GB.Held(Key.RightArrow) ? 1f : 0f) - (GB.Held(Key.LeftArrow) ? 1f : 0f);
                iz = (GB.Held(Key.UpArrow) ? 1f : 0f) - (GB.Held(Key.DownArrow) ? 1f : 0f);
            }
            if (cam.Eva)
            {
                if (Reeling) Reel(dt);
                else if (!GrayboxHUD.Paused) FreeMove(dt, c, ix, iz);
                dragMove = Vector3.zero;
                return;
            }
            // v055 탑승·사수: 몸은 사령부 안 (보이지 않음, 충돌 끔) · 탑승 카메라 방향만 정거장 둘레를 돎
            tanVel = Vector3.zero;
            if (!cam.LinkedEva) rb.MovePosition(ParkPos);   // v109 지휘 링크 중엔 몸이 밖 그 자리
            dt /= Mathf.Max(0.05f, Time.timeScale);   // v109 탑승 카메라 이동은 실제 시간 (전술 감속에도 같은 빠르기)
            if (!cam.Boarded || GrayboxHUD.Paused) { dragMove = Vector3.zero; boardVel = Vector3.zero; return; }
            Vector3 n = -(frame * Vector3.forward);
            Vector3 f = frame * Vector3.up, r = frame * Vector3.right;
            Vector3 want = f.normalized * iz + r.normalized * ix;
            if (want.sqrMagnitude > 1f) want.Normalize();
            float ang = OrbitSpeedNow * Mathf.Deg2Rad;   // 단위 구 위 속도 (rad/s)
            boardVel = Vector3.MoveTowards(boardVel, want * ang, ang * 12f * dt);
            Vector3 n2 = (n + boardVel * dt + dragMove).normalized;   // v027 허공 끌기 회전도 같이
            dragMove = Vector3.zero;
            Vector3 up = Vector3.ProjectOnPlane(frame * Vector3.up, n2);   // 화면 위 방향을 이어 받음 (극점을 지나도 뒤집히지 않게)
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(frame * Vector3.forward, n2);
            frame = Quaternion.LookRotation(-n2, up.normalized);
        }

        // 1인칭 자유 이동: 보는 방향 기준 수평 WASD + Space/Ctrl 위·아래, 관성 없음
        private void FreeMove(float dt, Vector3 c, float ix, float iz)
        {
            float iy = ArmoryModule.Open != null ? 0f : (GB.Held(Key.Space) ? 1f : 0f) - (GB.Held(Key.LeftCtrl) || GB.Held(Key.RightCtrl) ? 1f : 0f);
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);   // 똑바로 위·아래를 볼 때
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 want = fwd * iz + right * ix + Vector3.up * iy;
            if (want.sqrMagnitude > 1f) want.Normalize();
            float spd = FpSpeedNow;   // v057 슈트 강화: 추진기
            tanVel = Vector3.MoveTowards(tanVel, want * spd, spd * 12f * dt);

            Vector3 next = rb.position + Slide(rb.position, tanVel * dt);
            Vector3 off = next - c;
            if (off.magnitude > RangeR) next = c + off.normalized * RangeR;   // 생명선 길이까지
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            next = Depenetrate(next, rot);   // v031 흔들리는 모듈이 파고들거나 비벼도 통과하지 않게 밀어냄
            rb.MovePosition(next);
            rb.MoveRotation(rot);
        }

        // v031 몸(캡슐 충돌체)이 정거장 안에 들어가 있으면 바깥으로 밀어냄. 미끄러짐(Slide)은 이미 겹친 면을 못 봐서
        //  (대기권 진입 때 모듈이 흔들려 파고들거나, 면에 비비며 조금씩 들어가면) 통과해 버리던 것을 막음
        private static readonly Collider[] nearCols = new Collider[24];
        private Collider bodyCol;

        private Vector3 Depenetrate(Vector3 pos, Quaternion rot)
        {
            if (bodyCol == null) bodyCol = GetComponent<Collider>();
            if (bodyCol == null) return pos;
            for (int it = 0; it < 3; it++)
            {
                int n = Physics.OverlapSphereNonAlloc(pos, 1.4f, nearCols, GB.StationMask, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    Collider o = nearCols[i];
                    if (o == null || o == bodyCol || !o.enabled) continue;
                    if (Physics.ComputePenetration(bodyCol, pos, rot, o, o.transform.position, o.transform.rotation, out Vector3 d, out float dist) && dist > 0.001f)
                    {
                        pos += d * (dist + 0.01f);
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            return pos;
        }

        // 정거장에 부딪히면 그 면을 따라 미끄러짐 (운동학 몸체라 직접 막음)
        private static Vector3 Slide(Vector3 pos, Vector3 delta)
        {
            const float rad = 0.45f, skin = 0.05f;
            Vector3 moved = Vector3.zero;
            for (int i = 0; i < 2 && delta.sqrMagnitude > 1e-8f; i++)
            {
                float dist = delta.magnitude;
                Vector3 dir = delta / dist;
                if (!Physics.SphereCast(pos + moved, rad, dir, out RaycastHit hit, dist + skin, GB.StationMask, QueryTriggerInteraction.Ignore))
                    return moved + delta;
                float step = Mathf.Max(0f, hit.distance - skin);
                moved += dir * step;
                delta = Vector3.ProjectOnPlane(dir * (dist - step), hit.normal);
            }
            return moved;
        }

        void LateUpdate()
        {
            if (station == null) return;
            if (Eva) { rope.enabled = !RocheCinematic.CamOn && !DeployCinematic.CamOn; if (rope.enabled) DrawLifeline(); }   // v109 지휘 링크 중에도   // v055 생명선은 선외 활동 중에만 · v077 컷씬 동안은 숨김
            else { rope.enabled = false; rp = null; }
            beam.enabled = Repairing;
            if (cam.Boarded && Selected != null)
            {
                SelectOutline.WidthPx = cam.FarZoom ? 1.4f : 2.1f;   // v057 더 굵게 (멀리 600 단계에선 조금 얇게)
                SelectOutline.Draw(Selected, cam.Cam);   // v027 고른 모듈 연두 테두리
            }
            else if (cam.Eva && AimTurret != null && AimTurret.Section != null && AimTurret.Section.Slot != null)
            {
                SelectOutline.WidthPx = 2.1f;
                SelectOutline.Draw(AimTurret.Section.Slot, cam.Cam);   // v057 F로 탈 수 있는 유인 포탑
            }
            else if (cam.Eva && AimHangar != null && AimHangar.Section != null && AimHangar.Section.Slot != null)
            {
                SelectOutline.WidthPx = 2.1f;
                SelectOutline.Draw(AimHangar.Section.Slot, cam.Cam);   // v061 F로 탈 수 있는 격납고
            }
            else if (cam.Eva && AimArmory != null && AimArmory.Section != null && AimArmory.Section.Slot != null)
            {
                SelectOutline.WidthPx = 2.1f;
                SelectOutline.Draw(AimArmory.Section.Slot, cam.Cam);   // v064 F로 쓰는 무기고
            }
            else if (cam.Eva && AimHub != null && AimHub.Slot != null)
            {
                SelectOutline.WidthPx = 2.1f;
                SelectOutline.Draw(AimHub.Slot, cam.Cam);   // v058 F로 탈 수 있는 사령부
            }
            else if (cam.Eva && (RemoteBuild.Open != null || AimBuild != null))
            {
                SelectOutline.WidthPx = 2.1f;
                SelectOutline.Draw(RemoteBuild.Open ?? AimBuild, cam.Cam, BuildOutline);   // v069 정비형 원격 건설 (하늘색)
            }
        }

        // 천천히 흔들리며 휜 생명선 (2차 베지어)
        // v035 생명선: 마디 줄 물리 (베를레 적분, 무중력). 늘어나지 않고 느슨하면 휘어 떠다님, 플레이어가 움직이면 끌려가며 출렁임
        //  - 길이 = 거리 × 1.15 + 1.5m: 멀어지면 바로 풀리고, 가까워지면 초당 4m씩 감김 (감개)
        //  - 정거장 겉면에 걸리면 밀려나 면을 따라 감김 (마디마다 반지름 12cm)
        private Vector3[] rp, rpPrev, guide;
        private float ropeLen, guideW;
        private static readonly Collider[] ropeCols = new Collider[8];
        private const float RopeR = 0.12f;

        // v041 전술 뷰: 플레이어가 정거장 둘레를 빠르게(초당 30m 넘게) 돌아 줄이 채찍처럼 휘둘려 금방 엉킴 →
        //  줄이 갈 '모양'(v047: 에어록에서 조금 나와 플레이어까지 곧게, 정거장에 걸리는 곳만 바깥으로 돌아감)을 만들어 마디를 그쪽으로 천천히 당기고 더 빨리 멈추게.
        //  모양 위로 느린 출렁임을 얹어 살아 있게. 1인칭은 예전 그대로 (시점을 바꾸면 0.5초에 걸쳐 섞임)
        private float BuildGuide(Vector3 a, Vector3 b, int n)
        {
            // v047 갈 모양 = 에어록에서 바깥으로 조금 나온 뒤 플레이어까지 곧게 → 정거장 모듈과 겹치는 마디만 바깥으로 밀어내고 다듬음
            //  (v041~046: 정거장 중심 둘레 호(반지름 = 가장 먼 모듈 끝 + 2m)를 따라 돌아, 정거장이 길쭉하면 줄이 늘 C자로 크게 휘었음)
            if (guide == null || guide.Length != n) guide = new Vector3[n];
            Vector3 c = station.transform.position;
            Vector3 outA = Vector3.ProjectOnPlane(a - c, station.transform.up);
            outA = outA.sqrMagnitude > 1e-4f ? outA.normalized : (a - c).normalized;
            Vector3 a1 = a + outA * 2.5f;
            Vector3 chord = b - a1;
            Vector3 side = Vector3.Cross(chord, (a1 + b) * 0.5f - c);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.up;
            float tt = Time.time;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                guide[i] = i == 0 ? a : Vector3.Lerp(a1, b, (t - 1f / (n - 1f)) / (1f - 1f / (n - 1f)));
            }
            // 겹치는 마디 밀어내기 (정거장 중심 반대쪽으로 1.5m씩) → 이웃과 섞어 다듬기 → 다시 밀어내기
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 2; i < n - 1; i++)
                {
                    Vector3 g = guide[i];
                    Vector3 o = g - c;
                    o = o.sqrMagnitude > 1e-4f ? o.normalized : Vector3.up;
                    for (int k = 0; k < 14 && Physics.CheckSphere(g, 1.2f, GB.StationMask, QueryTriggerInteraction.Ignore); k++) g += o * 1.5f;
                    guide[i] = g;
                }
                if (pass == 1) break;
                for (int it = 0; it < 3; it++)
                    for (int i = 2; i < n - 1; i++) guide[i] = (guide[i - 1] + guide[i] * 2f + guide[i + 1]) * 0.25f;
            }
            // 느린 출렁임 (가운데가 가장 큼) · 길이
            float len = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float hump = i == 0 || i == n - 1 ? 0f : Mathf.Sin(t * Mathf.PI);
                guide[i] += side * (hump * 0.6f * Mathf.Sin(tt * 0.6f + t * 2.2f));
                if (i > 0) len += Vector3.Distance(guide[i - 1], guide[i]);
            }
            return len;
        }

        private void DrawLifeline()
        {
            Vector3 a = station.TetherAnchor.position, b = BackPoint;
            int n = RopePoints;
            float dist = Vector3.Distance(a, b);
            float want = Mathf.Max(3f, dist * 1.15f + 1.5f);
            float rawDt = Mathf.Min(Time.deltaTime, 1f / 30f);
            guideW = Mathf.MoveTowards(guideW, 0f, rawDt * 2f);   // v055 전술 뷰 공전이 없어져 늘 자유 줄
            if (guideW > 0f)
            {
                float gl = BuildGuide(a, b, n);
                want = Mathf.Lerp(want, Mathf.Max(want, gl * 1.06f + 0.8f), guideW);
            }
            if (rp == null)
            {
                rp = new Vector3[n];
                rpPrev = new Vector3[n];
                for (int i = 0; i < n; i++) rp[i] = rpPrev[i] = guideW > 0f ? guide[i] : Vector3.Lerp(a, b, i / (n - 1f));
                ropeLen = want;
            }
            float dt = rawDt;
            if (dt > 0f)
            {
                ropeLen = want > ropeLen ? want : Mathf.MoveTowards(ropeLen, want, Mathf.Lerp(4f, 30f, guideW) * dt);   // v047 전술 뷰는 빨리 감음 (남는 줄이 C자로 부풀지 않게)
                float seg = ropeLen / (n - 1);
                float keep = Mathf.Lerp(0.985f, 0.86f, guideW);   // 조금씩 멈춤 (전술 뷰는 더 빨리)
                float pull = guideW * (1f - Mathf.Exp(-4f * dt));
                for (int i = 1; i < n - 1; i++)
                {
                    Vector3 v = (rp[i] - rpPrev[i]) * keep;
                    rpPrev[i] = rp[i];
                    rp[i] += v;
                    if (pull > 0f)
                    {
                        Vector3 d = (guide[i] - rp[i]) * pull;   // 모양 쪽으로 (속도로 남지 않게 직전 자리도 같이 옮김)
                        rp[i] += d;
                        rpPrev[i] += d * 0.7f;
                    }
                }
                rp[0] = a;
                rp[n - 1] = b;
                for (int it = 0; it < 16; it++)
                {
                    for (int i = 0; i < n - 1; i++)
                    {
                        Vector3 d = rp[i + 1] - rp[i];
                        float len = d.magnitude;
                        if (len <= seg || len < 1e-5f) continue;   // 늘어나지만 않게 (느슨하면 그대로)
                        Vector3 fix = d * ((len - seg) / len);
                        if (i == 0) rp[i + 1] -= fix;
                        else if (i + 1 == n - 1) rp[i] += fix;
                        else { rp[i] += fix * 0.5f; rp[i + 1] -= fix * 0.5f; }
                    }
                    if ((it & 3) == 3) for (int i = 1; i < n - 1; i++) RopeCollide(i);
                }
            }
            // v052 1인칭: 카메라 3m 안 마디는 그리지 않음 (몸 뒤에서 나간 줄이 무장 칸·탄수를 덮던 문제, Q05) — 물리는 그대로
            int shown = n;
            if (cam.FirstPerson)
            {
                Vector3 eye = cam.transform.position;
                while (shown > 1 && (rp[shown - 1] - eye).sqrMagnitude < NearHide * NearHide) shown--;
            }
            if (rope.positionCount != shown) rope.positionCount = shown;
            for (int i = 0; i < shown; i++) rope.SetPosition(i, rp[i]);
        }

        private const float NearHide = 3f;

        private void RopeCollide(int i)
        {
            Vector3 p = rp[i];
            int c = Physics.OverlapSphereNonAlloc(p, RopeR, ropeCols, GB.StationMask, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < c; k++)
            {
                Collider col = ropeCols[k];
                if (col == null || (col is MeshCollider mc && !mc.convex)) continue;
                Vector3 cp = col.ClosestPoint(p);
                Vector3 d = p - cp;
                float m = d.magnitude;
                if (m < 1e-4f) { p = rpPrev[i]; continue; }   // 안으로 파고듦 → 직전 자리로
                if (m < RopeR) p = cp + d / m * RopeR;
            }
            rp[i] = p;
        }

        // 카메라가 낮은 해상도 텍스처에 그리므로 화면 좌표 대신 비율(뷰포트)로 레이를 만듦
        private bool MouseRay(out Ray ray)
        {
            ray = default;
            if (Mouse.current == null) return false;
            Vector2 mp = Mouse.current.position.ReadValue();
            ray = cam.Cam.ViewportPointToRay(new Vector3(mp.x / Screen.width, mp.y / Screen.height, 0f));
            return true;
        }

        // 모듈이나 빈 자리(트리거)를 누르면 선택, 빈 곳을 누르면 해제
        //  v027 정거장을 맞혔으면 true (빈 곳은 바로 해제하지 않고 끌기인지 볼 때까지 둠)
        private bool Select()
        {
            if (!MouseRay(out Ray ray)) return false;
            if (!Physics.Raycast(ray, out RaycastHit hit, 600f, GB.StationMask, QueryTriggerInteraction.Collide)) return false;
            Selected = hit.collider.GetComponentInParent<ModuleSlot>();
            return true;
        }

        // v066 겨눈 자리 (빈 자리 뼈대 포함, 원격 건설 사거리 안)
        private static ModuleSlot AimSlot(Vector3 o, Vector3 dir)
        {
            if (!Physics.Raycast(o, dir, out RaycastHit h, RemoteBuild.Range, GB.StationMask, QueryTriggerInteraction.Collide)) return null;
            StationSection s = h.collider.GetComponentInParent<StationSection>();
            if (s != null) return s.State != SectionState.Lost ? s.Slot : null;
            return h.collider.GetComponentInParent<ModuleSlot>();
        }

        private void TryRepair()
        {
            if (!MouseRay(out Ray ray)) return;
            if (!Physics.Raycast(ray, out RaycastHit hit, 600f, GB.StationMask, QueryTriggerInteraction.Ignore)) return;
            StationSection sec = hit.collider.GetComponentInParent<StationSection>();
            if (sec == null || sec.State == SectionState.Lost || !sec.Damaged) return;   // 멀쩡한 모듈은 선택만
            RepairTarget = sec;
            if (!sec.Repair(repairRate * Upgrades.RepairMul * Time.deltaTime)) return;   // v055 사령부에서 원격 수리 (거리 제한 없음) · v063 정비형 슈트
            Repairing = true;
            RepairPoint = hit.point;
            Vector3 up = station.transform.up;
            beam.SetPosition(0, station.Command != null ? station.Command.Center + up * 4.5f : station.TetherAnchor.position);
            beam.SetPosition(1, hit.point);
        }

        // v066 무기고 20m 안 자동 보충: 탄창·절단기 게이지 (뭔가 채웠으면 true)
        public bool RefillAmmo()
        {
            bool any = gauge < WeaponDefs.Cutter.Gauge - 0.5f;
            for (int i = 0; i < ammo.Length && i < WeaponDefs.All.Length; i++)
            {
                if (ammo[i] < WeaponDefs.All[i].Mag) any = true;
                if (!(reloading && i == weaponIndex)) ammo[i] = WeaponDefs.All[i].Mag;
            }
            gauge = WeaponDefs.Cutter.Gauge;
            overheat = false;
            return any;
        }

        // v066 소모품: 0 나노 수리 키트 · 1 관통 탄창 · 2 비상 실드 셀
        private void UseConsumable(int i)
        {
            if (Upgrades.ConsCount(i) <= 0) { Alerts.Push($"{Upgrades.ConsName[i]} 없음 · 무기고에서 삼", new Color(1f, 0.6f, 0.4f), 1.6f); Sfx.Play("ui.deny"); return; }
            Upgrades.UseCons(i);
            Sfx.Play("st.upgrade");
            Color c = i == 0 ? new Color(0.4f, 1f, 0.55f) : i == 1 ? new Color(1f, 0.7f, 0.3f) : new Color(0.5f, 0.85f, 1f);
            if (i == 0)
            {
                SuitHp = SuitMax;
                foreach (StationSection s in station.Sections)
                    if (s != null && s.State != SectionState.Lost && (s.Center - transform.position).sqrMagnitude < 30f * 30f) s.Repair(150f);
            }
            GrayboxFx.Burst(transform.position, 1.2f, c);
            Alerts.Push($"{Upgrades.ConsName[i]} 사용 · {Upgrades.ConsDesc[i]}", c, 2.5f);
        }

        // v064 무기고 보급: 슈트 체력·방어막 가득 (+ 모든 무기 탄창·절단기 게이지)
        public void Resupply(bool ammoToo = true)
        {
            SuitHp = SuitMax;
            Shield = ShieldMax;
            if (!ammoToo) return;
            for (int i = 0; i < ammo.Length && i < WeaponDefs.All.Length; i++) ammo[i] = WeaponDefs.All[i].Mag;
            reloading = false;
            gauge = WeaponDefs.Cutter.Gauge;
            overheat = false;
        }

        // ── 슈트 피격 (침투병 소총탄 PR01, 미사일 PR02 폭발) ──
        public void TakeHit(float dmg, Vector3 from)
        {
            if (station == null || station.Dead || GrayboxHUD.Paused || !Eva || Reeling) return;   // v055 사령부 안·회수 중엔 안 맞음
            float evade = tanVel.magnitude > MoveSpeedMax * 0.5f ? Upgrades.EvadeMul : 1f;   // v063 기동형: 빠르게 움직이는 중
            float take = dmg * ArmorMul * evade;
            if (Shield > 0f) { float a = Mathf.Min(Shield, take); Shield -= a; take -= a; }   // v064 개인 방어막 먼저
            SuitHp -= take;
            LastSuitHitTime = Time.time;
            LastSuitHitFrom = from;
            if (SuitHp > 0f) return;
            // 생명선 강제 회수: 에어록으로 끌려가 탑승, 잠깐 선외 활동 불가, 슈트는 다시 가득
            SuitHp = SuitMax;
            Recalls++;
            if (cam.LinkedEva)
            {
                // v109 지휘 링크 중: 이미 전술 뷰 → 몸만 사령부로 (링크 풀림)
                cam.DropLink(true);
                Comms.Say("경고: 슈트 한계. 생명선을 강제 회수했습니다. 지휘 링크 해제.", CommsKind.Alert, 4f);
                return;
            }
            StartReel(true);
        }

        // ── 무장: 교체·재장전·발사 (게이지는 늘 회복) ──
        private void UpdateWeapon(bool fp)
        {
            if (!Eva && RemoteBuild.Open != null) RemoteBuild.Close();   // v066
            float now = Time.time;
            WeaponDef cutter = WeaponDefs.Cutter;
            if (now >= gaugeIdleAt) gauge = Mathf.Min(cutter.Gauge, gauge + cutter.GaugeRegen * Time.deltaTime);
            if (overheat && gauge >= cutter.Gauge) overheat = false;
            WeaponDef w = Weapon;
            bloom = w.SpreadRecover > 0f ? Mathf.Max(w.SpreadBase, bloom - w.SpreadRecover * Time.deltaTime) : w.SpreadBase;
            if (reloading && reloadPhase == 0 && Reload01 >= 0.6f) { reloadPhase = 1; Sfx.Reload(w, 1); }   // v052 재장전 소리 (빼기 → 넣기 → 노리쇠)
            if (reloading && now >= reloadEnd) { reloading = false; ammo[weaponIndex] = w.Mag; Sfx.Reload(w, 2); }
            if (!fp) { charging = false; return; }

            if (ArmoryModule.Open == null && RemoteBuild.Open == null)   // v064 무기고 상점·v066 원격 건설 창이 열려 있으면 숫자 키 = 구매·건설
            {
                for (int i = 0; i < WeaponDefs.All.Length && i < 6; i++)
                {
                    if (i == weaponIndex || !GB.Pressed((Key)((int)Key.Digit1 + i))) continue;
                    if (Upgrades.Owns(i)) { Switch(i); w = Weapon; }   // v066 카빈·절단기 말고는 무기고에서 삼
                    else { Alerts.Push($"{WeaponDefs.All[i].Name}: 무기고에서 구입", new Color(1f, 0.6f, 0.4f), 1.6f); Sfx.Play("ui.deny"); }
                }
                for (int i = 0; i < 3; i++)   // v066 소모품 7·8·9
                    if (GB.Pressed((Key)((int)Key.Digit7 + i))) UseConsumable(i);
            }
            if (GB.Pressed(Key.R)) StartReload();
            // v039 우클릭 보조 사격 (WP06 공중 폭발탄): 누르고 있으면 AltRate로 연사, 한 발에 탄 AltCost발
            if (w.AltRate > 0f && GB.Locked && GB.RMB && !GB.LMB && !rmbBlock && !PanelOpen)
            {
                charging = false;
                if (reloading || now < nextFire) return;
                if (ammo[weaponIndex] < w.AltCost) { StartReload(); return; }
                nextFire = now + 1f / w.AltRate;
                FireAirburst(w);
                Sfx.Fire(w, true);   // v052
                cam.Recoil(w);
                cam.Recoil(w);   // 묵직하게 (반동 두 번 몫)
                cam.FireFx(w);
                for (int i = 0; i < w.AltCost; i++) Consume(w);
                return;
            }
            if (!GB.Locked || !GB.LMB) { charging = false; return; }

            switch (w.Kind)
            {
                case WeaponKind.Rail:   // 누르고 0.8초 차지 → 발사 (떼면 취소)
                    if (reloading || now < nextFire) break;
                    if (ammo[weaponIndex] <= 0) { StartReload(); break; }
                    if (!charging) { charging = true; chargeStart = now; }
                    if (now - chargeStart < w.Charge) break;
                    charging = false;
                    FireRail(w);
                    Sfx.Fire(w);   // v052
                    cam.Recoil(w);
                    cam.FireFx(w);
                    Consume(w);
                    nextFire = now + Mathf.Max(0f, w.Interval - w.Charge);
                    break;
                case WeaponKind.Cutter:   // 게이지 100 = 5초 연속, 바닥나면 가득 찰 때까지 과열
                {
                    if (overheat || now < nextFire) break;
                    nextFire = now + w.Interval;
                    float cost = w.Gauge / (w.GaugeTime * w.Rate);
                    FireCutter(w);
                    Sfx.Fire(w);   // v052
                    if (LastRepairShotTime >= now) cost *= 1f - w.RepairGaugeSave;   // v042 아군 수리 땐 게이지를 덜 씀 (10초 연속)
                    gauge -= cost;
                    gaugeIdleAt = now + 0.6f;
                    if (gauge <= 0f) { gauge = 0f; overheat = true; }
                    cam.Recoil(w);
                    break;
                }
                default:
                    if (reloading || now < nextFire) break;
                    if (ammo[weaponIndex] <= 0) { StartReload(); break; }
                    nextFire = now + w.Interval / Upgrades.FireRateMul;   // v066 과부하 탄창
                    if (w.Kind == WeaponKind.Pellets) FirePellets(w);
                    else FireHitscan(w);
                    Sfx.Fire(w);   // v052
                    cam.Recoil(w);
                    cam.FireFx(w);
                    Consume(w);
                    break;
            }
        }

        public float SwitchDelay { get; private set; } = 0.25f;   // v042 마지막 무기 교체 시간 (플레어가 끼면 0.15초)

        private void Switch(int i)
        {
            SwitchDelay = Mathf.Min(Weapon.SwitchTime, WeaponDefs.All[i].SwitchTime);
            weaponIndex = i;
            reloading = false;
            Sfx.Play("fp.draw");   // v052
            charging = false;
            bloom = WeaponDefs.All[i].SpreadBase;
            burst = 0;
            nextFire = Mathf.Max(nextFire, Time.time + SwitchDelay);
            if (Weapon.Mag > 0 && ammo[i] <= 0) StartReload();
        }

        private void StartReload()
        {
            WeaponDef w = Weapon;
            if (w.Mag <= 0 || reloading || ammo[weaponIndex] >= w.Mag) return;
            reloading = true;
            charging = false;
            reloadDur = w.Reload * ReloadMul;   // v057 슈트 강화: 장비 숙련
            reloadEnd = Time.time + reloadDur;
            reloadPhase = 0;
            Sfx.Reload(w, 0);   // v052
        }

        private void Consume(WeaponDef w)
        {
            if (w.Mag <= 0) return;
            ammo[weaponIndex] = Mathf.Max(0, ammo[weaponIndex] - 1);
            if (ammo[weaponIndex] == 0) StartReload();
        }

        // v024: 지금 퍼짐(원뿔 반각) 안에서 방향 하나 — 실제 탄과 조준점이 같은 값을 씀 · v065 조준 보정이면 가운데를 표적 쪽으로
        private Vector3 SpreadDir(float half)
        {
            Transform c = cam.transform;
            Vector3 f = AimFwd;
            if (half <= 0f) return f;
            Vector2 r = Random.insideUnitCircle * half;
            return Quaternion.FromToRotation(c.forward, f) * (Quaternion.AngleAxis(r.x, c.up) * Quaternion.AngleAxis(r.y, c.right) * c.forward);
        }

        // v065 OR-15N 조준 보정 방향 (표적이 없으면 카메라 앞)
        private Vector3 AimFwd => AssistTarget != null && AssistTarget.Alive ? (AssistTarget.transform.position - cam.AimOrigin).normalized : cam.transform.forward;

        private void FindAssist(Vector3 o, Vector3 f)
        {
            AssistTarget = null;
            float cone = Upgrades.AssistCone;
            if (cone <= 0f || AimDebris != null || Reeling || Weapon.Kind == WeaponKind.Cutter) return;
            float range = Mathf.Max(60f, Weapon.MaxRange), best = cone;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive) continue;
                Vector3 to = d.transform.position - o;
                float dist = to.magnitude;
                if (dist < 2f || dist > range) continue;
                float a = Vector3.Angle(f, to) - Mathf.Atan2(d.Size * 0.5f, dist) * Mathf.Rad2Deg;   // 표적 크기만큼 빼고
                if (a >= best) continue;
                if (Physics.Linecast(o, d.transform.position, GB.StationMask, QueryTriggerInteraction.Ignore)) continue;
                best = a;
                AssistTarget = d;
            }
        }

        // 한 발 쏜 뒤 퍼짐이 늘어남 (SpreadLateFrom발째부터 크게). 잠깐 멈추면 연사 수는 처음부터
        private void Bloom(WeaponDef w)
        {
            float now = Time.time;
            if (now - lastShotTime > w.Interval * 1.6f) burst = 0;
            lastShotTime = now;
            burst++;
            shotCount++;
            float step = w.SpreadLateFrom > 0 && burst >= w.SpreadLateFrom ? w.SpreadStepLate : w.SpreadStep;
            bloom = Mathf.Min(Mathf.Max(w.SpreadMax, w.SpreadBase), Mathf.Max(bloom, w.SpreadBase) + step);
        }

        private void FireHitscan(WeaponDef w)
        {
            Vector3 end = Shot(w, SpreadDir(SpreadNow), w.Damage, w.KnockSpeed);
            Bloom(w);
            bool flare = w.Kind == WeaponKind.Flare;
            if (w.TracerEvery > 0)
            {
                bool tr = shotCount % w.TracerEvery == 0;   // N발마다 예광탄
                cam.Tracer(end, tr ? w.TracerAlt : w.Tracer, 0.004f, tr ? 0.06f : 0.03f, tr ? 0.08f : 0.04f);
            }
            else cam.Tracer(end, w.Tracer, 0.004f, flare ? 0.09f : 0.05f, flare ? 0.14f : 0.05f);
            if (flare) PixelFx.Play(PixelFx.Pop, end, Vector3.zero, 0.03f, null, 1f, 1f, w.Tracer);
        }

        // 산탄: 지금 퍼짐(기본 반각 9° = 부채꼴 18°, 쏘면 +1.5°) 안 6발, 대상 하나가 다 맞으면 넉백 9 m/s
        private void FirePellets(WeaponDef w)
        {
            float half = SpreadNow;
            for (int i = 0; i < w.Pellets; i++)
            {
                Vector3 end = Shot(w, SpreadDir(half), w.Damage, w.KnockSpeed / Mathf.Max(1, w.Pellets));
                cam.Tracer(end, w.Tracer, 0.003f, 0.03f, 0.05f);
            }
            Bloom(w);
        }

        // 레일건: 일직선 관통 (지날 때마다 -20%), 정거장에 닿으면 멈춤
        private void FireRail(WeaponDef w)
        {
            Transform c = cam.transform;
            Vector3 from = cam.AimOrigin, dir = AimFwd, end = from + dir * w.MaxRange;   // v057 사거리 넘어도 (피해 감소) · v065 조준 보정
            RaycastHit[] hits = Physics.RaycastAll(from, dir, w.MaxRange, GB.ShootMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            float dmg = w.Damage;
            var done = new System.Collections.Generic.HashSet<Debris>();
            foreach (RaycastHit h in hits)
            {
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d == null) { Apply(w, h, dmg * w.RangeMul(h.distance), dir, 0f); end = h.point; break; }
                if (!done.Add(d)) continue;
                Apply(w, h, dmg * w.RangeMul(h.distance), dir, 0f);
                dmg *= 1f - w.PierceFalloff;
            }
            // v041 더 굵고 오래 남는 빔 + 맞은 곳 충격파
            //  v042 빔을 감던 번개(꺾인 선)는 뺌 → 직선 궤적을 따라 고리가 줄지어 생겼다 앞쪽부터 사라짐 (코일 가속의 흔적)
            cam.Tracer(end, w.Tracer, 0.014f, 0.42f, 0.34f);                                    // 빛 번짐
            cam.Tracer(end, Color.Lerp(w.Tracer, Color.white, 0.6f), 0.007f, 0.12f, 0.24f);     // 심
            Vector3 s0 = from + dir * 3f;   // 고리는 눈앞을 가리지 않게 3m 앞부터
            float bl = Vector3.Dot(end - s0, dir);
            if (bl > 1f)
            {
                int rings = Mathf.Clamp(Mathf.RoundToInt(bl / 4f), 2, 14);
                Color rc = Color.Lerp(w.Tracer, Color.white, 0.3f);
                for (int i = 0; i < rings; i++)
                {
                    float t = (i + 0.5f) / rings;
                    GrayboxFx.Ring(s0 + dir * (bl * t), dir, Mathf.Lerp(0.32f, 0.14f, t), rc, 0.03f, Mathf.Lerp(0.26f, 0.12f, t));
                }
            }
            PixelFx.Play(PixelFx.Starburst, end, Vector3.zero, 0.03f, null, 1.2f, 1f, w.Tracer);
            GrayboxFx.Ring(end, -dir, 0.9f, Color.Lerp(w.Tracer, Color.white, 0.4f), 0.06f, 0.14f);
        }

        // v039 WP06 우클릭: 스마트 시한 신관 공중 폭발탄 (거리측정기 연동)
        //  조준선을 따라가다 표적에 맞거나 가까이(반경의 80% + 크기 절반) 지나면 그 자리, 정거장 겉면이면 1m 앞, 아무것도 없으면 사거리 끝에서 터짐
        private void FireAirburst(WeaponDef w)
        {
            Transform c = cam.transform;
            Vector3 from = cam.AimOrigin, dir = c.forward;
            float burstT = w.MaxRange;   // v057
            Debris direct = null;
            if (Physics.Raycast(from, dir, out RaycastHit hit, w.MaxRange, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                direct = hit.collider.GetComponentInParent<Debris>();
                burstT = direct != null ? hit.distance : Mathf.Max(0.5f, hit.distance - 1f);
            }
            float near = w.AltRadius * 0.8f;
            foreach (Debris d in Debris.All)
            {
                if (d == null || d == direct || d.Hp01 <= 0f) continue;
                Vector3 o = d.transform.position - from;
                float t = Vector3.Dot(o, dir);
                if (t <= 1f || t >= burstT) continue;
                float rr = near + d.Size * 0.5f;
                if ((o - dir * t).sqrMagnitude > rr * rr) continue;
                burstT = t;
                direct = d;
            }
            Vector3 at = from + dir * burstT;
            Bloom(w);
            cam.Tracer(at, w.TracerAlt, 0.005f, 0.07f, 0.1f);
            AirburstShell.Launch(cam.GunTip, at, w, direct, this);
        }

        // 공중 폭발탄이 맞힘 (명중 표시 · 처치 수)
        public void AltHit(bool kill)
        {
            LastHitTime = Time.time;
            if (kill) { Kills++; LastKillTime = Time.time; }
        }

        private void FireCutter(WeaponDef w)
        {
            Vector3 end = Shot(w, cam.transform.forward, w.Damage, 0f);
            cam.Tracer(end, Time.time - LastRepairShotTime < 0.05f ? new Color(0.4f, 1f, 0.55f) : w.Tracer, 0.006f, 0.08f, w.Interval * 1.1f);
        }

        // 레이 하나. 맞은 곳 반환
        private Vector3 Shot(WeaponDef w, Vector3 dir, float dmg, float knock)
        {
            Vector3 from = cam.AimOrigin;   // v055 3인칭은 플레이어 깊이에서
            if (!Physics.Raycast(from, dir, out RaycastHit hit, w.MaxRange, GB.ShootMask, QueryTriggerInteraction.Ignore)) return from + dir * w.MaxRange;
            Apply(w, hit, dmg * w.Falloff(hit.distance) * w.RangeMul(hit.distance), dir, knock);   // v042 회전 산탄총 14~28m 감쇄 · v057 사거리 넘으면 감쇄
            return hit.point;
        }

        // 맞은 것: 데브리·적(약점·부위)·적 투사체 / 아군 모듈 (오사 배율, 절단기는 수리)
        private void Apply(WeaponDef w, RaycastHit hit, float dmg, Vector3 dir, float knock)
        {
            Debris d = hit.collider.GetComponentInParent<Debris>();
            if (d != null)
            {
                LastHitTime = Time.time;
                bool weakHit = hit.collider.GetComponent<Weakpoint>() != null;
                if (weakHit) LastWeakHitTime = Time.time;
                Sfx.Play(weakHit ? "hit.weak" : d.Kind == TargetKind.Enemy ? "hit.armor" : "hit.rock");   // v052 명중 확인
                WeaponFx.HitSpark(hit.point, dir, 0.6f);   // v027 Project_D 몹 피격 도트 (1인칭은 가까워 작게)
                Debris.FpHitting = true;   // v042 표식 보너스 1인칭 몫(+20%)
                if (weakHit) dmg *= Upgrades.WeakBonus;                       // v057 OR-10N 표적 분석 2단계
                if (d == GrayboxHUD.Locked) dmg *= Upgrades.LockDamageMul;   // v057 OR-10N 락온 보조 2단계
                dmg *= Upgrades.ArmoryDmgMul;                                 // v064 무기고 고급 탄약
                bool killed = d.HitFp(dmg, hit.collider, cam.AimOrigin, w);
                Debris.FpHitting = false;
                if (killed) { Kills++; LastKillTime = Time.time; return; }
                if (knock > 0f) d.Knock(dir * knock);
                if (w.SuppressSlow > 0f) d.SlowFor(w.SuppressSlow, w.SuppressTime);
                if (w.BurnDps > 0f && d.Kind == TargetKind.Enemy) d.Burn(w.BurnDps, w.BurnTime);
                if (w.MarkBonus > 0f) d.Mark(w.MarkBonus, w.MarkTime);
                if (d == AssistTarget && Upgrades.TrackMark > 0f) d.Mark(Upgrades.TrackMark, 4f);   // v065 OR-15N 추적 표식
                return;
            }
            // v028 큰 잔해: 맞으면 밀림 (물리 몸체) · v043 판재 잔해는 깎여 부서짐
            WreckBurn wreck = hit.collider.GetComponentInParent<WreckBurn>();
            if (wreck != null)
            {
                WeaponFx.HitSpark(hit.point, dir, 0.6f);
                if (wreck.IsPlate) { LastHitTime = Time.time; wreck.HitPlate(dmg, hit.point, dir); return; }
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                    hit.rigidbody.AddForceAtPosition(dir * Mathf.Clamp(dmg * 0.05f, 0.2f, 6f), hit.point, ForceMode.Impulse);
                return;
            }
            // 아군 정거장 (연결관·빈 자리 뼈대는 그 자리 모듈, 비었으면 코어)
            StationSection sec = SectionOf(hit.collider);
            if (sec == null || sec.State == SectionState.Lost) return;
            if (w.RepairHps > 0f)
            {
                if (station.Construction != null && station.Construction.Boost(sec)) LastRepairShotTime = Time.time;   // v066 공사 중인 모듈 = 공사 2배
                if (sec.Building) return;
                if (sec.Repair(w.RepairHps * w.Interval * Upgrades.RepairMul)) LastRepairShotTime = Time.time;   // v063 정비형 슈트
                return;
            }
            if (w.FriendlyMul <= 0f) return;
            sec.Damage(dmg * w.FriendlyMul, hit.point, dir, 0.5f);
            LastHitTime = LastFriendlyHitTime = Time.time;
        }

        // 맞은 콜라이더 → 아군 모듈 (연결관·빈 자리 뼈대는 그 자리 모듈, 비었으면 코어)
        private static StationSection SectionOf(Collider col)
        {
            StationSection sec = col.GetComponentInParent<StationSection>();
            if (sec != null) return sec.State == SectionState.Lost ? null : sec;   // v028 떨어져 나간 잔해는 아군 모듈 아님
            ModuleSlot slot = col.GetComponentInParent<ModuleSlot>();
            return slot != null ? (slot.Module != null ? slot.Module : slot.Station.Core) : null;
        }
    }

    // v027 고른 모듈 테두리 (Project_D 포탑 선택 TowerOutline의 X-Ray 외곽선): 연두색, 가려져도 보임.
    //  모듈 렌더러들을 매 프레임 그 자리 그대로 두 번 그림 (스텐실 표시 → 바깥 테두리). 오브젝트를 만들지 않아 정거장 실루엣(StationWire) 복제에 안 섞임
    //  멀리 뻗은 채집관·흡입구는 뺌 (480m 관에 테두리가 생기고 중심이 틀어짐)
    public static class SelectOutline
    {
        public static Color Color = new Color(198f / 255f, 231f / 255f, 167f / 255f, 1f);   // v028 #C6E7A7 (전술 뷰 선택 네모와 같은 색)
        public static float WidthPx = 1.5f;   // 도트 렌더 텍스처 픽셀
        private static Material mask, edge;
        private static bool tried;
        private static ModuleSlot lastSlot;
        private static StationSection lastModule;
        private static float nextScan;
        private static readonly List<MeshRenderer> rs = new List<MeshRenderer>();
        private static readonly List<Mesh> ms = new List<Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { tried = false; mask = edge = null; lastSlot = null; lastModule = null; rs.Clear(); ms.Clear(); }

        public static void Draw(ModuleSlot slot, Camera cam) => Draw(slot, cam, Color);

        public static void Draw(ModuleSlot slot, Camera cam, Color col)
        {
            if (slot == null || cam == null) return;
            if (!tried)
            {
                tried = true;
                Shader sm = Resources.Load<Shader>("Shaders/OutlineMask"), se = Resources.Load<Shader>("Shaders/OutlineEdge");
                if (sm != null && se != null && sm.isSupported && se.isSupported)
                {
                    mask = new Material(sm) { name = "OutlineMask (runtime)" };
                    edge = new Material(se) { name = "OutlineEdge (runtime)" };
                }
                else Debug.LogWarning("[SelectOutline] Resources/Shaders/OutlineMask·OutlineEdge 셰이더가 없거나 지원 안 됨");
            }
            if (mask == null) return;
            if (slot != lastSlot || slot.Module != lastModule || Time.time >= nextScan) Scan(slot);
            if (rs.Count == 0) return;

            Bounds b = default;
            bool any = false;
            for (int i = 0; i < rs.Count; i++)
            {
                if (rs[i] == null || !rs[i].enabled || !rs[i].gameObject.activeInHierarchy) continue;
                if (!any) { b = rs[i].bounds; any = true; } else b.Encapsulate(rs[i].bounds);
            }
            if (!any) return;
            edge.SetColor("_Color", col);
            edge.SetFloat("_Width", WidthPx);
            edge.SetVector("_Center", b.center);
            var pm = new RenderParams(mask) { camera = cam, layer = GB.StationLayer, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            var pe = new RenderParams(edge) { camera = cam, layer = GB.StationLayer, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            for (int i = 0; i < rs.Count; i++)
            {
                MeshRenderer r = rs[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || ms[i] == null) continue;
                Matrix4x4 m = r.localToWorldMatrix;
                for (int s = 0; s < ms[i].subMeshCount; s++)
                {
                    Graphics.RenderMesh(pm, ms[i], s, m);
                    Graphics.RenderMesh(pe, ms[i], s, m);
                }
            }
        }

        private static void Scan(ModuleSlot slot)
        {
            lastSlot = slot;
            lastModule = slot.Module;
            nextScan = Time.time + 0.5f;
            rs.Clear();
            ms.Clear();
            Transform root = slot.Module != null ? slot.Module.transform : slot.transform;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r == null || r.gameObject.layer != GB.StationLayer) continue;
                string n = r.name;
                if (n == "CollectorPipe" || n == "Scoop" || n == "Flame" || n.StartsWith("Crack") || n.StartsWith("Smoke")) continue;
                if (r.GetComponent<NoTint>() != null) continue;   // v028 추진기 화염 판 등 (모듈 몸이 아님)
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                rs.Add(r);
                ms.Add(f.sharedMesh);
            }
        }
    }
}
