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
    //            숫자 1·2: 무장 교체 (v142 두 칸 · Loadout) · 3·4·5: 소모품, R: 재장전. 슈트 내구도 0이면 생명선 회수(전술 뷰로, 잠깐 1인칭 불가)
    //            전술 뷰로 돌아가면 구면 반지름으로 부드럽게 돌아감
    //  - 관성 없음 (0.1초 안에 멈춤). 생명선은 에어록에 묶인 연출
    [RequireComponent(typeof(Rigidbody))]
    public class TetherPlayer : MonoBehaviour, IPlayerTarget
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
        // v225~v229 총 동작: 장전손잡이(랜서) · 살펴보기(I) — 자세는 OrbitCamera, 시간과 소리는 여기
        public float ReloadTime => reloadDur;
        private float boltAt = -99f, reloadLater, inspectAt = -1f;
        private int moveBeat;              // 지금 동작의 박자표에서 다음에 낼 소리
        public float BoltK { get; private set; } = 1f;     // 장전손잡이 한 번의 시간 배율 (연사 속도에 맞춤)
        public float BoltT { get { float t = Time.time - boltAt; return Weapon.BoltAction && !reloading && t < GunMoves.CycleBase * BoltK ? t : -1f; } }
        public bool Bolting { get { float t = BoltT; return t > GunMoves.CycleAimOut * BoltK && t < GunMoves.CycleAimIn * BoltK; } }   // 이 동안은 조준이 풀렸다가 다시 겨눔
        public float InspectT => inspectAt >= 0f ? Time.time - inspectAt : -1f;
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / Mathf.Max(0.01f, Weapon.Charge)) : 0f;
        public float Gauge => gauge;
        public bool Overheated => overheat;
        public float LastWeakHitTime { get; private set; } = -99f;
        public float LastRepairShotTime { get; private set; } = -99f;
        // v024 탄 퍼짐(원뿔 반각, 도) — 조준점도 이 값으로 벌어짐 · 조준선에 걸린 것 (조준점 색·수리 표시·표식 대상)
        public float SpreadNow => Mathf.Max(Weapon.SpreadBase, bloom) * (cam != null ? Mathf.Lerp(SuitParts.Hip, Weapon.AimSpread * SuitParts.Aim, cam.Aim01) : 1f);   // v144 우클릭 조준 = 덜 퍼짐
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
        public int AimCargo { get; private set; } = -1;   // v189 난파선 화물 (F를 누르고 있으면 떼어 냄)
        public bool Cutting { get; private set; }
        public ModuleSlot AimBuild { get; private set; }      // v069 정비형 슈트: F = 원격 건설·강화 (겨눈 빈 자리·모듈, 하늘색 테두리)
        public static readonly Color BuildOutline = new Color(0.45f, 0.82f, 1f);
        public static bool PanelOpen => ArmoryModule.Open != null || RemoteBuild.Open != null;
        public static void ClosePanels() { ArmoryModule.Close(); RemoteBuild.Close(); }
        private bool rmbBlock;   // 패널을 우클릭으로 닫은 뒤 버튼을 뗄 때까지 보조 사격 막음
        // v065 OR-10N 광학 센서 증강: 조준점에서 AssistCone° 안의 표적 (직접 겨누고 있으면 없음) → 개인 화기 사격이 그쪽으로 휨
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
        // v168 겉모습 상태를 채움 (모델·동작과 다른 사람에게 보낼 것은 모두 이것에서)
        private ushort shots;
        public bool SeatBodyVisible => cam != null && (cam.Gunner ? cam.GunZoom < 0.5f : cam.Piloting && !cam.PilotInside);
        public void Fill(ref AvatarState s)
        {
            s.Time = Net.Online ? Time.unscaledTime : Time.time;   // v171 이어져 있으면 실제 시간 (저마다 멈춤·감속이 달라도 어긋나지 않게)
            MannedTurret mt = cam != null && cam.Gunner ? MannedTurret.Active : null;
            HangarModule hg = cam != null && cam.Piloting ? HangarModule.Piloted : null;
            s.Mode = Reeling ? AvatarMode.Reel : Eva ? AvatarMode.Eva : mt != null ? AvatarMode.Gunner : hg != null ? AvatarMode.Pilot : AvatarMode.Hub;
            s.Seat = AvatarSeats.IdOf(mt != null ? mt.Section : hg != null ? hg.Section : null);
            s.Pos = transform.position;
            s.Rot = transform.rotation;
            s.Vel = Velocity;
            s.Repairing = Repairing && Eva;
            s.Aiming = Eva && !Reeling || s.Seated;
            s.Reaching = Reaching;   // v201
            s.Aim = s.Reaching ? ReachPoint : Repairing && Eva ? RepairPoint : mt != null ? mt.AimPoint : hg != null && hg.Ship != null ? hg.Ship.transform.position + hg.Ship.transform.forward * 200f : FpAim;
            s.Reloading = Reloading;
            s.Reload01 = Reload01;
            s.Weapon = (sbyte)WeaponIndex;
            s.Suit = (byte)Upgrades.Suit;
            s.Gear = (ushort)SuitParts.Gear;   // v187
            s.Paint = (byte)Paints.Worn;   // v195
            s.Hp = (byte)Mathf.RoundToInt(Mathf.Clamp01(SuitHp / Mathf.Max(1f, SuitMax)) * 100f);
            s.Shots = shots;
            Companion c = Companion.Main;
            if (c != null) { s.OrionDir = c.WatchDir; s.OrionLevel = (byte)c.WatchLevel; s.OrionTalk = Comms.Talking; }
            if (Anim != null) Anim.VelMax = MoveSpeedMax;
        }
        // v201 왼손 뻗기 (사용자 12-26: F로 떼어 낼 때 총에서 레이저가 나가는 것이 어색함 → 왼손을 뻗음 · 1·3인칭 · 다른 사람 화면 모두)
        //  누르고 있기(난파선 화물) = 손이 닿을 때까지 몸이 다가가 붙잡음 · 한 번 누르기(탑승 · 무기고 · 원격 건설) = 그쪽으로 잠깐 뻗음
        private float reachUntil = -1f;
        private Vector3 pullTo;                // 다가갈 자리 (겨눈 화물 겉면) · 1인칭 손은 이쪽으로 (조준점 조금 왼쪽 아래)
        public Vector3 ReachAim => pullTo;
        private const float ArmLen = 0.6f, EyeUp = 0.57f;
        public bool Reaching => cam != null && cam.Eva && !Reeling && Time.time < reachUntil;
        public Vector3 ReachPoint { get; private set; }
        private Vector3 EyeAt => transform.position + Vector3.up * EyeUp;
        private Vector3 ShoulderL => transform.position + Vector3.up * 0.25f - transform.right * 0.22f + transform.forward * 0.14f;   // 총을 쥐면 몸이 틀어져 왼 어깨가 앞으로 나옴
        private void Touch(Vector3 at) { ReachPoint = pullTo = at; reachUntil = Time.time + 0.45f; }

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
            PlayerTargets.All.Add(this);   // v169
            for (int i = 0; i < ammo.Length && i < WeaponDefs.All.Length; i++) ammo[i] = WeaponDefs.All[i].Mag;
            weaponIndex = Loadout.Now(0);   // v142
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
            string why = t == null ? "대형 포탑이 없음 · 사령부 윗면에 지을 수 있음" : !t.Live ? "대형 포탑 작동 불가 (손상·동력)" : t.RemoteBy >= 0 ? $"대형 포탑 · {NetWorld.NameOf(t.RemoteBy)} 탑승 중" : null;
            if (why != null) { Alerts.Push(why, new Color(1f, 0.7f, 0.35f), 1.6f); Sfx.Play("ui.deny"); return false; }
            t.Take();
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
            if (t.RemoteBy >= 0) { Alerts.Push($"대형 포탑 · {NetWorld.NameOf(t.RemoteBy)} 탑승 중", new Color(1f, 0.7f, 0.35f), 1.6f); Sfx.Play("ui.deny"); return false; }   // v184
            t.Take();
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

        void OnDestroy() { Upgrades.SuitChanged -= OnSuitChanged; PlayerTargets.All.Remove(this); }
        Vector3 IPlayerTarget.Pos => transform.position;
        bool IPlayerTarget.Exposed => Eva;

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

        void Update() { using (NetWorld.Me()) Step(); }   // v182 이 안에서 준 피해·수리 = 내 것 (손님이면 방장에게)
        private void Step()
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
            AimCargo = -1;
            bool wasCutting = Cutting;
            Cutting = false;
            AimDist = 999f;
            if (station.Dead || GrayboxHUD.Paused) return;
            if (Time.time - LastSuitHitTime > 4f) SuitHp = Mathf.Min(SuitMax, SuitHp + suitRegen * Upgrades.SuitRegenMul * Time.deltaTime);
            Shield = ShieldMax > 0f && Time.time - LastSuitHitTime > 5f ? Mathf.Min(ShieldMax, Shield + 10f * Time.deltaTime) : Mathf.Min(Shield, ShieldMax);
            UpdateWeapon(cam.Eva && !Reeling && !cam.Switching && !wasCutting);
            if (cam.Eva)
            {
                Transform ct = cam.transform;
                Vector3 ao = cam.AimOrigin;
                if (Physics.Raycast(ao, ct.forward, out RaycastHit ah, 900f, GB.ShootMask, QueryTriggerInteraction.Ignore))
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
                if (RemoteBuild.Allowed && AimTurret == null && AimHangar == null && AimArmory == null && AimHub == null) AimBuild = AimSlot(ao, ct.forward);   // v069
                FindAssist(ao, ct.forward);
                // v189 난파선 화물: 다가가 겨누고 F를 누르고 있기
                if (Salvage.Now != null && !Reeling && !cam.Switching && !PanelOpen)
                {
                    AimCargo = Salvage.Now.AimAt(ao, ct.forward, transform.position);
                    if (AimCargo >= 0) { AimTurret = null; AimHangar = null; AimArmory = null; AimHub = null; AimBuild = null; }
                    if (AimCargo >= 0 && GB.Held(Key.F))
                    {
                        Cutting = true;
                        pullTo = Salvage.Now.Grip(AimCargo, EyeAt, ct.forward);
                        ReachPoint = Salvage.Now.Nearest(AimCargo, ShoulderL);
                        reachUntil = Time.time + 0.15f;
                        bool near = (ReachPoint - ShoulderL).magnitude < 1.3f;
                        Salvage.Now.Cut(AimCargo, Time.deltaTime * (near ? 1f : 0.35f), ReachPoint, near);   // 손이 닿기 전에는 느림
                    }
                }
                // v058 F = 탑승·상호작용: 겨눈 유인 포탑 → 사수석 · 겨눈 사령부 → 탑승 (아무것도 안 겨누면 안내만) · B = 생명선 회수
                if (!GB.RMB) rmbBlock = false;
                if (PanelOpen && GB.RMBDown) { ClosePanels(); rmbBlock = true; }   // v069 우클릭 = 패널 닫기
                if (!Reeling && !cam.Switching && GB.Pressed(Key.F))
                {
                    if (AimCargo < 0 && !PanelOpen && (AimTurret != null || AimHangar != null || AimArmory != null || AimHub != null || AimBuild != null)) Touch(FpAim);   // v201
                    if (AimCargo >= 0) { }   // v189 누르고 있기
                    else if (PanelOpen) ClosePanels();   // v064 무기고 상점 · v069 원격 건설 창: 무엇이 열려 있든 F = 닫기 (다른 창이 겹쳐 안 열림)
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
            if (Cutting && want.sqrMagnitude < 0.01f)   // v201 화물을 붙잡으러 겨눈 쪽으로 다가감 (이동 키를 누르면 내 뜻대로)
            {
                Vector3 d = pullTo - EyeAt;
                float gap = Mathf.Min(d.magnitude - 0.72f, (ReachPoint - ShoulderL).magnitude - ArmLen);
                if (gap > 0.03f) want = d.normalized * Mathf.Min(1f, Mathf.Min(6.5f, gap * 4f) / Mathf.Max(1f, spd));
            }
            tanVel = Vector3.MoveTowards(tanVel, want * spd, spd * 12f * dt);

            Vector3 next = rb.position + Slide(rb.position, tanVel * dt);
            Vector3 off = next - c;
            if (off.magnitude > RangeR) next = c + off.normalized * RangeR;   // 생명선 길이까지
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            next = Salvage.Push(bodyCol, next, rot);   // v189 난파선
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
            if (Eva) { rope.enabled = !Cine.CamOn; if (rope.enabled) DrawLifeline(); }   // v109 지휘 링크 중에도   // v055 생명선은 선외 활동 중에만 · v077 컷씬 동안은 숨김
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
            if (station == null || station.Dead || GrayboxHUD.Frozen || !Eva || Reeling) return;   // v055 사령부 안·회수 중엔 안 맞음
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
            MoveSounds(w, now);   // v229
            if (reloading && now >= reloadEnd) { reloading = false; ammo[weaponIndex] = w.Mag; if (GunMoves.ActOf(w.Code) == GunAct.Old) Sfx.Reload(w, 2); }
            if (reloadLater > 0f && now >= reloadLater) { reloadLater = 0f; if (ammo[weaponIndex] <= 0) StartReload(); }
            UpdateGuide(w, fp);   // v226
            if (!fp) { charging = false; inspectAt = -1f; return; }
            UpdateInspect(w, now);

            if (ArmoryModule.Open == null && RemoteBuild.Open == null && !Support.Grab)   // v147 모함 지원 목록도 · v064 무기고 상점·v066 원격 건설 창이 열려 있으면 숫자 키 = 구매·건설
            {
                for (int i = 0; i < Loadout.Slots; i++)   // v142 1·2 = 든 두 정
                {
                    int wi = Loadout.Now(i);
                    if (wi == weaponIndex || !GB.Pressed((Key)((int)Key.Digit1 + i))) continue;
                    Switch(wi);
                    w = Weapon;
                }
                for (int i = 0; i < 3; i++)   // v066 소모품 (v142 7·8·9 → 3·4·5)
                    if (GB.Pressed((Key)((int)Key.Digit3 + i))) UseConsumable(i);
            }
            if (Loadout.SlotOf(weaponIndex) < 0) { Switch(Loadout.Now(0)); w = Weapon; }   // 무기고에서 든 총을 바꿨을 때
            if (GB.Pressed(Key.R)) StartReload();
            if (w.LineHalf > 0f && GB.Locked && GB.RMBDown && !rmbBlock && !PanelOpen) { LineVertical = !LineVertical; Sfx.Play("fp.toggle"); }   // v143 F-8 가로 ↔ 세로
            if (w.Kind == WeaponKind.Swarm) { UpdateSwarm(w, now); return; }
            // v039 우클릭 보조 사격 (WP06 공중 폭발탄): 누르고 있으면 AltRate로 연사, 한 발에 탄 AltCost발
            if (w.AltRate > 0f && GB.Locked && GB.RMB && !GB.LMB && !rmbBlock && !PanelOpen)
            {
                charging = false;
                if (reloading || now < nextFire) return;
                if (ammo[weaponIndex] < w.AltCost) { StartReload(); return; }
                nextFire = now + 1f / w.AltRate;
                FireAirburst(w);
                Sfx.Fire(w, true);   // v052
                cam.Recoil(w); shots++;
                cam.Recoil(w); shots++;   // 묵직하게 (반동 두 번 몫)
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
                    cam.Recoil(w); shots++;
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
                    cam.Recoil(w); shots++;
                    break;
                }
                default:
                    if (reloading || now < nextFire) break;
                    if (ammo[weaponIndex] <= 0) { StartReload(); break; }
                    nextFire = now + w.Interval / Upgrades.FireRateMul;   // v066 과부하 탄창
                    if (w.Kind == WeaponKind.Pellets) FirePellets(w);
                    else if (w.Kind == WeaponKind.Shot) FireShot(w);
                    else if (w.Kind == WeaponKind.Arc) FireArc(w);
                    else FireHitscan(w);
                    Sfx.Fire(w);   // v052
                    cam.Recoil(w); shots++;
                    cam.FireFx(w);
                    Consume(w);
                    if (w.BoltAction && ammo[weaponIndex] > 0) { boltAt = now; moveBeat = 0; BoltK = w.Interval / Upgrades.FireRateMul / GunMoves.CycleBase; }   // v225
                    break;
            }
        }

        public float SwitchDelay { get; private set; } = 0.25f;   // v042 마지막 무기 교체 시간 (플레어가 끼면 0.15초)

        private void Switch(int i)
        {
            SwitchDelay = Mathf.Min(Weapon.SwitchTime, WeaponDefs.All[i].SwitchTime);
            weaponIndex = i;
            reloading = false;
            boltAt = -99f; reloadLater = 0f; inspectAt = -1f;   // v229
            swarm.Clear(); swarmHold = false; volley = 0;   // v143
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
            moveBeat = 0;
            reloadLater = 0f; inspectAt = -1f; boltAt = -99f;
            if (GunMoves.ActOf(w.Code) == GunAct.Old) Sfx.Reload(w, 0);   // v052 (나머지는 박자표대로 MoveSounds)
        }

        private void Consume(WeaponDef w)
        {
            if (w.Mag <= 0) return;
            ammo[weaponIndex] = Mathf.Max(0, ammo[weaponIndex] - 1);
            if (ammo[weaponIndex] > 0) return;
            if (w.BoltAction) reloadLater = Time.time + 0.42f;   // v225 마지막 한 발의 반동을 다 보고 나서
            else StartReload();
        }

        // v229 재장전 · 볼트 · 살펴보기 소리: 자세와 같은 박자표
        private void MoveSounds(WeaponDef w, float now)
        {
            GunAct act = GunMoves.ActOf(w.Code);
            if (reloading)
            {
                if (act == GunAct.Old) { if (reloadPhase == 0 && Reload01 >= 0.6f) { reloadPhase = 1; Sfx.Reload(w, 1); } return; }
                PlayBeats(w, act, GunMoves.Beats(act), Reload01, 1f);
            }
            else if (BoltT >= 0f) PlayBeats(w, act, GunMoves.Cycle, BoltT / BoltK, 1f);
            else if (inspectAt >= 0f)
            {
                float t = now - inspectAt;
                if (t >= GunMoves.InspectTime(act)) { inspectAt = -1f; return; }
                PlayBeats(w, act, GunMoves.InspectBeats(act), t, 0.6f);
            }
        }
        private void PlayBeats(WeaponDef w, GunAct act, GunBeat[] beats, float t, float vol)
        {
            while (moveBeat < beats.Length && t >= beats[moveBeat].T) 
            {
                GunCue c = beats[moveBeat++].C;
                Sfx.Cue(w, act, c, (c == GunCue.Lift || c == GunCue.Down) && vol > 0.9f ? 0.4f : vol);   // v233 재장전은 총을 휘두르지 않으므로 바람 소리를 낮춤
            }
        }

        // v230 I = 무기 살펴보기 (1인칭). 쏘거나 조준하거나 재장전·교체하면 바로 끊김
        private void UpdateInspect(WeaponDef w, float now)
        {
            bool busy = reloading || charging || Bolting || swarmHold || volley > 0 || PanelOpen || Reaching || !cam.FirstPerson || overheat;
            if (inspectAt < 0f)
            {
                if (!busy && BoltT < 0f && GB.Locked && !GB.LMB && !GB.RMB && GB.Pressed(Key.I)) { inspectAt = now; moveBeat = 0; }
                return;
            }
            if (!busy && !GB.LMB && !GB.RMB && !GB.Pressed(Key.I)) return;
            inspectAt = -1f;
            nextFire = Mathf.Max(nextFire, now + 0.09f);   // 총이 제자리로 온 다음에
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

        // v065 OR-10N 조준 보정 방향 (표적이 없으면 카메라 앞)
        private Vector3 AimFwd { get { if (AssistTarget == null || !AssistTarget.Alive) return cam.transform.forward; AssistTarget.AngleFrom(cam.AimOrigin, cam.transform.forward, out Vector3 to); return to.normalized; } }   // v217

        private void FindAssist(Vector3 o, Vector3 f)
        {
            AssistTarget = null;
            float cone = Upgrades.AssistCone;
            if (cone <= 0f || AimDebris != null || Reeling || Weapon.Kind == WeaponKind.Cutter) return;
            float range = Mathf.Max(60f, Mathf.Min(Weapon.MaxRange, Weapon.Range * 2.5f)), best = cone;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive) continue;
                float a = d.AngleFrom(o, f, out Vector3 to), dist = to.magnitude;   // v217
                if (dist < 2f || dist > range) continue;
                if (!d.Hollow) a -= Mathf.Atan2(d.Size * 0.5f, dist) * Mathf.Rad2Deg;   // 표적 크기만큼 빼고
                if (a >= best) continue;
                if (Physics.Linecast(o, o + to, GB.StationMask, QueryTriggerInteraction.Ignore)) continue;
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
            if (w.BoltAction) { FireLance(w); return; }   // v225
            Vector3 end = Shot(w, SpreadDir(SpreadNow), w.Damage, w.KnockSpeed);
            Bloom(w);
            bool flare = w.Kind == WeaponKind.Flare;
            if (w.TracerEvery > 0)
            {
                bool tr = shotCount % w.TracerEvery == 0;   // N발마다 예광탄
                cam.Bullet(end, tr ? w.TracerAlt : w.Tracer, tr);
            }
            else cam.Bullet(end, w.Tracer, flare || w.Damage >= 40f, flare ? 1.5f : 1f);
            if (flare) DotFx.Flash(end, 1f, w.Tracer);
        }

        // 산탄: 지금 퍼짐(기본 반각 9° = 부채꼴 18°, 쏘면 +1.5°) 안 6발, 대상 하나가 다 맞으면 넉백 9 m/s
        private void FirePellets(WeaponDef w)
        {
            float half = SpreadNow;
            Transform ct = cam.transform;
            for (int i = 0; i < w.Pellets; i++)
            {
                Vector3 pd = SpreadDir(half);
                if (w.LineHalf > 0f)   // v143 F-8: 고르게 한 줄로 (우클릭으로 가로 ↔ 세로)
                    pd = Quaternion.AngleAxis(Mathf.Lerp(-w.LineHalf, w.LineHalf, (i + 0.5f) / w.Pellets), LineVertical ? ct.right : ct.up) * pd;
                Vector3 end = Shot(w, pd, w.Damage, w.KnockSpeed / Mathf.Max(1, w.Pellets));
                cam.Bullet(end, w.Tracer, false, 0.8f);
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
            // v157 빛줄기를 따라 빛 구슬 (정면으로 보면 선이 점으로 줄어드는 것을 메움) + 끝 = 빛 폭발과 뚫고 나가는 줄기
            int beads = Mathf.Clamp(Mathf.RoundToInt(bl / 5f), 0, 18);
            for (int i = 0; i < beads; i++)
            {
                Vector3 bp = s0 + dir * (bl * (i + 0.5f) / beads);
                float bs = FxKit.S(bp, 0.16f, 2.5f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, bp, Random.rotation, Vector3.one * bs, Vector3.one * bs * 0.3f, Color.white, new Color(w.Tracer.r, w.Tracer.g, w.Tracer.b, 0f), 0.28f)?.Hold(0.35f);
            }
            DotFx.Flash(end, 1f, w.Tracer);
            GrayboxFx.Ring(end, -dir, 1.1f, Color.Lerp(w.Tracer, Color.white, 0.4f), 0.06f, 0.2f);
        }

        // v225 랜서: 꿰뚫음 — 뚫을 때마다 3할씩 약해지며 최대 넷까지 · 들어간 자리와 나온 자리 둘 다 터짐 · 정거장이나 두꺼운 함체에서 멈춤
        private const float ThickStop = 26f;   // 이보다 두꺼운 함체는 못 뚫음 (m)
        public int LastPierce { get; private set; }   // 마지막 한 발이 꿰뚫은 수
        private void FireLance(WeaponDef w)
        {
            Vector3 from = cam.AimOrigin, dir = SpreadDir(SpreadNow), end = from + dir * w.MaxRange;
            RaycastHit[] hits = Physics.RaycastAll(from, dir, w.MaxRange, GB.ShootMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            float mul = 1f;
            int n = 0;
            var done = new HashSet<Debris>();
            foreach (RaycastHit h in hits)
            {
                Debris d = h.collider.GetComponentInParent<Debris>();
                float dmg = w.Damage * mul * w.DistMul(h.distance);
                if (d == null)
                {
                    Apply(w, h, dmg, dir, 0f);
                    LanceFx.Hit(h.point, h.normal, dir, mul, w.Tracer, false);
                    end = h.point;
                    break;
                }
                if (!done.Add(d)) continue;
                bool rock = d.Kind == TargetKind.Debris, thru = ExitPoint(h, dir, out Vector3 outAt, out float thick) && thick < ThickStop && n < 3;
                Color dust = d.DustColor;
                LanceFx.Hit(h.point, h.normal, dir, mul, w.Tracer, rock, dust);
                if (thru) LanceFx.Exit(outAt, dir, mul, w.Tracer, rock, dust, Mathf.Clamp(d.Size, 0.8f, 6f));
                Apply(w, h, dmg, dir, n == 0 ? w.KnockSpeed : w.KnockSpeed * 0.5f);
                n++;
                if (!thru) { end = h.point; break; }
                mul *= 1f - w.PierceFalloff;
            }
            LastPierce = n;
            if (n > 0) { Sfx.Later("fp.WP27.hit", 0.05f, n > 1 ? 1.1f : 1f); Sfx.Later("fp.WP27.crack", 0.075f, n > 1 ? 1.15f : 1f); }   // 격발음 바로 뒤에 (겹쳐 묻히지 않게) · v234 낮은 쾅 + 단단한 퍽
            Bloom(w);
            LanceFx.Trail(cam, from, end, dir);
        }

        // 뒤에서 되쏘아 그 몸의 나오는 자리를 찾음 · 두께
        private static bool ExitPoint(RaycastHit h, Vector3 dir, out Vector3 at, out float thick)
        {
            float L = h.collider.bounds.size.magnitude + 0.5f;
            if (h.collider.Raycast(new Ray(h.point + dir * L, -dir), out RaycastHit back, L)) { at = back.point; thick = Mathf.Max(0f, L - back.distance); return true; }
            at = h.point + dir * 0.5f; thick = 0.5f;
            return true;
        }

        // v039 WP06 우클릭: 스마트 시한 신관 공중 폭발탄 (거리측정기 연동)
        //  조준선을 따라가다 표적에 맞거나 가까이(반경의 80% + 크기 절반) 지나면 그 자리, 정거장 겉면이면 1m 앞, 아무것도 없으면 사거리 끝에서 터짐
        private void FireAirburst(WeaponDef w)
        {
            Transform c = cam.transform;
            Vector3 from = cam.AimOrigin, dir = c.forward;
            float burstT = w.Range * 2.5f;   // v057 · v145 빈 곳이면 여기서 터짐 (맞을 것이 있으면 더 멀리도)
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
                if (!d.Brush(from, dir, burstT, near, out _, out float t) || t <= 1f || t >= burstT) continue;   // v217
                burstT = t;
                direct = d;
            }
            Vector3 at = from + dir * burstT;
            Bloom(w);
            AirburstShell.Launch(cam.GunTip, at, w, direct, this);
        }

        // 공중 폭발탄이 맞힘 (명중 표시 · 처치 수)
        // v182 손님: 내가 맞힌 것이 방장 쪽에서 격파됨
        public void NetKill()
        {
            if (cam != null && (cam.Gunner || cam.Piloting)) { MannedTurret.MarkHit(true, false); Sfx.Play("mt.kill"); return; }
            Kills++;
            LastHitTime = LastKillTime = Time.time;
        }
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
            Apply(w, hit, dmg * w.DistMul(hit.distance), dir, knock);   // v042 회전 산탄총 14~28m 감쇄 · v057 사거리 넘으면 감쇄
            return hit.point;
        }

        // 데브리·적·적 투사체 하나에 (총알 · 날아가는 탄 · 전격이 같이 씀) → 처치하면 true
        private bool HitTarget(WeaponDef w, Debris d, Collider col, Vector3 at, float dmg, Vector3 dir, float knock)
        {
            LastHitTime = Time.time;
            bool weakHit = col != null && col.GetComponent<Weakpoint>() != null;
            if (weakHit) LastWeakHitTime = Time.time;
            bool red = DotFx.IsRed(w.Tracer);   // v227 호넷: 지져 드는 소리와 붉은 불티
            Sfx.Play(weakHit ? "hit.weak" : red && d.Kind == TargetKind.Enemy ? "hit.ember" : d.Kind == TargetKind.Enemy ? "hit.armor" : "hit.rock");   // v052 명중 확인
            // v157 표적에 맞춤: 적 = 불티 (탄 색 · 약점이면 크게) · 데브리 = 돌 부스러기와 먼지 + 맞은 것이 하얗게 번쩍 (대형 포탑과 같게)
            if (d.Kind == TargetKind.Debris) DotFx.Chip(at, -dir, 0.85f, d.DustColor);
            else DotFx.Spark(at, -dir, weakHit ? 1.15f : red ? 0.9f : 0.75f, w.Tracer, weakHit ? 6 : 4, d.transform);
            if (red && !FxPiece.Crowded) DotFx.Pop(at - dir * 0.05f, weakHit ? 0.8f : 0.55f, w.Tracer);
            HitFlash.Ping(d, weakHit ? 0.6f : 0.35f);
            Debris.FpHitting = true;   // v042 표식 보너스 1인칭 몫(+20%)
            if (weakHit) dmg *= Upgrades.WeakBonus;                       // v057 OR-10N 표적 분석 2단계
            if (d == GrayboxHUD.Locked) dmg *= Upgrades.LockDamageMul;   // v057 OR-10N 락온 보조 2단계
            dmg *= Upgrades.ArmoryDmgMul;                                 // v064 무기고 고급 탄약
            bool killed = d.HitFp(dmg, col, cam.AimOrigin, w);
            if (!killed && w.Execute > 0f && d.Kind == TargetKind.Enemy && !d.Elite && !(d is IBoss) && d.Hp01 <= w.Execute)   // v143 RH-357 처형
            {
                killed = d.Hit(99999f);
                if (killed) DotFx.Flash(at, 1.6f);
            }
            Debris.FpHitting = false;
            if (killed) { Kills++; LastKillTime = Time.time; return true; }
            if (knock > 0f) d.Knock(dir * knock);
            if (w.SuppressSlow > 0f) d.SlowFor(w.SuppressSlow, w.SuppressTime);
            if (w.HeavySlow > 0f && (d.IsChunk || d is EnemyCarrier)) d.SlowFor(w.HeavySlow, w.HeavySlowTime);   // v143 M99-N
            if (w.BoarderSlow > 0f && d is EnemyBoarder) d.SlowFor(w.BoarderSlow, w.BoarderSlowTime);               // v143 R-01
            if (w.BurnStack > 0f) { if (d.Kind != TargetKind.Projectile) d.BurnAdd(w.BurnStack, w.BurnDps, w.BurnTime); }   // v143 P-12
            else if (w.BurnDps > 0f && d.Kind == TargetKind.Enemy) d.Burn(w.BurnDps, w.BurnTime);
            if (w.MarkBonus > 0f) d.Mark(w.MarkBonus, w.MarkTime);
            if (d == AssistTarget && Upgrades.TrackMark > 0f) d.Mark(Upgrades.TrackMark, 4f);   // v065 OR-10N 추적 표식
            return false;
        }

        // ── v143 날아가는 탄 · 잠금 · 전격 ──
        public static bool LineVertical;   // F-8 산탄 줄 방향 (판이 바뀌어도 그대로)
        private readonly List<Debris> swarm = new List<Debris>();   // M-6 잠근 표적
        public List<Debris> SwarmLocks => swarm;
        public float SwarmNext01 => swarmHold && swarm.Count < SwarmMax(Weapon) ? 1f - Mathf.Clamp01((swarmAt - Time.time) / Mathf.Max(0.01f, Weapon.LockEach)) : 0f;
        private bool swarmHold;
        public bool SwarmHold => swarmHold;   // v213
        private float swarmAt, volleyAt;
        private int volley, volleyIx;
        private int SwarmMax(WeaponDef w) => Mathf.Min(w.LockMax, ammo[weaponIndex]);

        // 조준점에서 가장 가까운 적 (반각 cone 안 · range 안 · 정거장에 안 가림) · skip = 뺄 것
        private Debris Nearest(float cone, float range, List<Debris> skip = null)
        {
            Vector3 o = cam.AimOrigin, f = AimFwd;
            Debris best = null;
            float bs = cone;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || !d.Threat || (skip != null && skip.Contains(d))) continue;
                if (d is EnemyShot es && !es.Rocket) continue;
                bool hulk = d.Hollow;
                float a = d.AngleFrom(o, f, out Vector3 to), dist = to.magnitude;   // v217 큰 배는 겨눈 선체로
                if (dist < 1f || dist > range + (hulk ? 0f : d.Size * 0.5f)) continue;
                a = Mathf.Max(0f, a - (hulk ? 0f : Mathf.Atan2(d.Size * 0.5f, dist) * Mathf.Rad2Deg)) + (d.Kind == TargetKind.Enemy ? 0f : cone * 0.35f);   // 적 먼저
                if (a >= bs) continue;
                if (Physics.Linecast(o, o + to, GB.StationMask, QueryTriggerInteraction.Ignore)) continue;
                bs = a;
                best = d;
            }
            return best;
        }

        // ── v226 브레이커 유도 ── 들고 있으면 조준점 가까운 적을 저절로 추적 → 잠김 (잠근 뒤 쏜 로켓은 끝까지 따라감) / 우클릭 조준 = 쏜 로켓들이 지금 겨눈 곳으로
        public Debris SeekTarget { get; private set; }
        public float Seek01 { get; private set; }
        public bool SeekLocked => SeekTarget != null && Seek01 >= 1f;
        public bool LaserOn { get; private set; }
        public Vector3 LaserPoint { get; private set; }
        private int seekTick;
        private void UpdateGuide(WeaponDef w, bool fp)
        {
            bool on = w.Seeker && fp && !PanelOpen;
            LaserOn = on && cam.Aim01 > 0.5f;
            if (LaserOn)
            {
                Vector3 o = cam.AimOrigin, f = cam.transform.forward;
                LaserPoint = Physics.Raycast(o, f, out RaycastHit h, w.MaxRange, GB.ShootMask, QueryTriggerInteraction.Ignore) ? h.point : o + f * 300f;
            }
            if (!on || LaserOn) { SeekTarget = null; Seek01 = 0f; seekTick = 0; return; }
            float far = w.Range * 1.6f;
            if (SeekTarget != null)   // 한번 물면 조금 벗어나도 놓지 않음
            {
                float a = SeekTarget.Alive ? SeekTarget.AngleFrom(cam.AimOrigin, cam.transform.forward, out Vector3 to) - (SeekTarget.Hollow ? 0f : Mathf.Atan2(SeekTarget.Size * 0.5f, Mathf.Max(1f, to.magnitude)) * Mathf.Rad2Deg) : 999f;
                Vector3 at = SeekTarget.Alive ? SeekTarget.AimFrom(cam.AimOrigin) : cam.AimOrigin;
                if (a > w.SeekCone * 1.45f || (at - cam.AimOrigin).magnitude > far * 1.1f || Physics.Linecast(cam.AimOrigin, at, GB.StationMask, QueryTriggerInteraction.Ignore)) SeekTarget = null;
            }
            // 다른 적을 똑바로 겨누면 그쪽으로 바꿈
            Debris want = AimDebris != null && AimDebris.Alive && AimDebris.Threat && AimDist < far ? AimDebris : SeekTarget != null ? SeekTarget : Nearest(w.SeekCone, far);
            if (want != SeekTarget || want == null) { SeekTarget = want; Seek01 = 0f; seekTick = 0; }
            if (want == null || Seek01 >= 1f) return;
            Seek01 = Mathf.Min(1f, Seek01 + Time.deltaTime / Mathf.Max(0.05f, w.SeekTime));
            if (Seek01 >= 1f) { Sfx.Play("fp.WP26.lock"); return; }
            if (Seek01 * 3f >= seekTick) { Sfx.Play("fp.WP26.seek", 1f, 1f + seekTick * 0.09f); seekTick++; }
        }

        // G-12 · P-12: 한 발 (자이로젯은 조준점 가까운 적으로 조금 휨)
        private void FireShot(WeaponDef w)
        {
            Debris t = w.Seeker ? (SeekLocked ? SeekTarget : null) : w.Homing > 0f ? (AimDebris != null && AimDebris.Alive ? AimDebris : Nearest(w.HomeCone, w.MaxRange)) : null;
            PlayerShot.Launch(this, w, cam.AimOrigin, cam.GunTip, SpreadDir(SpreadNow), t);
            Bloom(w);
        }

        // M-6: 누르는 동안 하나씩 잠금 → 떼면 0.07초 간격으로 (잠근 표적에 고르게 · 하나뿐이면 다 거기로 · 없으면 곧게 한 발)
        private void UpdateSwarm(WeaponDef w, float now)
        {
            swarm.RemoveAll(d => d == null || !d.Alive);
            if (volley > 0)
            {
                if (now < volleyAt) return;
                volleyAt = now + 0.07f;
                Debris t = swarm.Count > 0 ? swarm[volleyIx % swarm.Count] : null;
                Transform c = cam.transform;
                Vector2 r = Random.insideUnitCircle.normalized * (t != null ? 14f : 1f);   // 흩어졌다가 모임
                Vector3 d0 = Quaternion.AngleAxis(r.x, c.up) * Quaternion.AngleAxis(r.y, c.right) * c.forward;
                PlayerShot.Launch(this, w, cam.AimOrigin, cam.GunTip, d0, t);
                Sfx.Fire(w);
                cam.Recoil(w); shots++;
                cam.FireFx(w);
                volley--;
                volleyIx++;
                Consume(w);
                if (volley == 0) swarm.Clear();
                nextFire = now + 0.3f;
                return;
            }
            if (reloading || now < nextFire && !swarmHold || PanelOpen) { swarmHold = false; return; }
            bool hold = w.LockRmb ? GB.RMB && !rmbBlock : GB.LMB;   // v213 살보 = 우클릭으로 잠금
            if (GB.Locked && hold)
            {
                if (ammo[weaponIndex] <= 0) { StartReload(); return; }
                if (!swarmHold) { swarmHold = true; swarm.Clear(); swarmAt = now + w.LockEach * 0.5f; }
                if (now < swarmAt || swarm.Count >= SwarmMax(w)) return;
                Debris t = Nearest(w.LockCone, w.Range * 1.5f, swarm);   // v145 유효 사거리 밖도 잠금 (피해는 절반)
                if (t == null) return;
                swarm.Add(t);
                swarmAt = now + w.LockEach;
                Sfx.Play("fp.WP11.lock", 1f, 1f + swarm.Count * 0.06f);
            }
            else if (swarmHold)
            {
                swarmHold = false;
                volley = swarm.Count > 0 ? SwarmMax(w) : w.LockRmb ? 0 : 1;   // v213 살보: 잠근 것이 없으면 안 쏨
                volleyIx = 0;
                volleyAt = now;
            }
            else if (w.LockRmb && GB.Locked && GB.LMB)   // v213 살보 좌클릭: 조준점으로 곧게 한 발씩
            {
                if (ammo[weaponIndex] <= 0) { StartReload(); return; }
                nextFire = now + w.Interval / Upgrades.FireRateMul;
                PlayerShot.Launch(this, w, cam.AimOrigin, cam.GunTip, SpreadDir(SpreadNow), null);
                Sfx.Fire(w);
                cam.Recoil(w); shots++;
                cam.FireFx(w);
                Consume(w);
            }
        }

        // E-5: 겨눈 것(없으면 조준점 7° 안에서 가장 가까운 적) → 12m 안 다른 적으로 셋까지 옮겨 붙음 · 아군 모듈이면 비상 급전
        private void FireArc(WeaponDef w)
        {
            Vector3 from = cam.AimOrigin, dir = cam.transform.forward, tip = cam.GunTip;
            Color c = w.Tracer;
            bool ray = Physics.Raycast(from, dir, out RaycastHit hit, w.MaxRange, GB.ShootMask, QueryTriggerInteraction.Ignore);
            Debris d = ray ? hit.collider.GetComponentInParent<Debris>() : null;
            if (d == null) d = Nearest(w.LockCone, w.MaxRange);
            if (d == null)
            {
                Vector3 end = ray ? hit.point : from + dir * (w.Beam ? w.MaxRange : w.Range * 0.45f) + (w.Beam ? Vector3.zero : Random.insideUnitSphere * 1.5f);
                if (w.Beam) BeamTo(end, c, ray); else Bolt(tip, end, c);
                StationSection sec = ray ? SectionOf(hit.collider) : null;
                if (sec == null || sec.State == SectionState.Lost || w.FeedTime <= 0f) return;
                if (!sec.Fed) Alerts.Push($"비상 급전 · {sec.DisplayName}", c, 1.4f);
                sec.Feed(w.FeedTime);
                LastRepairShotTime = Time.time;
                return;
            }
            float dmg = w.Damage * w.RangeMul(Vector3.Distance(from, d.AimFrom(from)));   // v145
            var done = new List<Debris>();
            Vector3 at = tip;
            Collider col = ray && hit.collider.GetComponentInParent<Debris>() == d ? hit.collider : null;
            for (int i = 0; i <= w.ChainN && d != null; i++)
            {
                Vector3 p = i == 0 && col != null ? hit.point : d.AimFrom(at);
                if (i == 0 && w.Beam) BeamTo(p, c, true); else Bolt(at, p, c);
                done.Add(d);
                HitTarget(w, d, i == 0 ? col : null, p, dmg, (p - at).normalized, 0f);
                dmg *= w.ChainMul;
                at = p;
                Debris next = null;
                float bd = w.ChainRange * w.ChainRange;
                foreach (Debris o in Debris.All)
                {
                    if (o == null || !o.Alive || !o.Threat || done.Contains(o)) continue;
                    float q = (o.AimFrom(p) - p).sqrMagnitude;
                    if (q < bd) { bd = q; next = o; }
                }
                d = next;
            }
        }

        // v213 릴레이: 총구 → 맞는 곳까지 곧은 빛줄기 (심 + 번짐) · 따라가는 빛 구슬 · 맞은 자리에 고리와 불티 (예전 = 꺾인 번개라 어디로 가는지 안 보였음)
        private void BeamTo(Vector3 end, Color c, bool hit)
        {
            Vector3 tip = cam.GunTip, d = end - tip;
            float len = d.magnitude;
            if (len < 0.1f) return;
            d /= len;
            cam.Tracer(end, c, 0.012f, 0.26f, 0.13f);
            cam.Tracer(end, Color.Lerp(c, Color.white, 0.75f), 0.005f, 0.09f, 0.09f);
            int n = Mathf.Clamp(Mathf.RoundToInt(len / 7f), 1, 12);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = tip + d * (len * (i + 0.7f) / n);
                float s = FxKit.S(p, 0.12f, 2.2f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddFlat, p, Random.rotation, Vector3.one * s, Vector3.one * s * 0.3f, Color.Lerp(c, Color.white, 0.5f), new Color(c.r, c.g, c.b, 0f), 0.14f)?.Move(d * 30f, 2f);
            }
            for (int i = 0; i < 2; i++) GrayboxFx.Zap(tip, tip + d * Random.Range(0.35f, 0.7f) + Random.insideUnitSphere * 0.05f, c, 0.006f, 0.05f);   // 두 갈래 레일 사이에서만 튐
            if (!hit) return;
            DotFx.Flash(end, 0.7f, c);
            DotFx.Spark(end, -d, 0.7f, c, 4);
            GrayboxFx.Ring(end, -d, 0.55f, Color.Lerp(c, Color.white, 0.4f), 0.05f, 0.16f);
        }

        private static void Bolt(Vector3 a, Vector3 b, Color c)
        {
            GrayboxFx.Zap(a, b, c, 0.045f, 0.1f);
            GrayboxFx.Zap(a, b, c, 0.02f, 0.06f);   // 가지 하나 더
        }

        // 날아간 탄이 맞음 (PlayerShot) · gone = 날아온 거리
        public void ShotHit(WeaponDef w, RaycastHit hit, Vector3 dir, float gone)
        {
            Debris d = hit.collider.GetComponentInParent<Debris>();
            Vector3 at = hit.point.sqrMagnitude > 1e-6f ? hit.point : hit.collider.bounds.center;   // 처음부터 닿아 있으면 hit.point가 0
            Apply(w, hit, w.Damage * w.DistMul(gone), dir, w.KnockSpeed);
            if (w.SplashR > 0f) ShotSplash(w, at, d);
            else DotFx.Boom(at, 0.55f, w.Tracer);
        }

        // 둘레 폭발 (아군 모듈은 안 깎음)
        public void ShotSplash(WeaponDef w, Vector3 at, Debris direct)
        {
            WeaponFx.Explosion(at, w.SplashR);
            bool any = false;
            foreach (Debris d in new List<Debris>(Debris.All))
            {
                if (d == null || d == direct || !d.Alive || (d.Hollow ? d.Gap(at) > w.SplashR : (d.transform.position - at).sqrMagnitude > (w.SplashR + d.Size * 0.5f) * (w.SplashR + d.Size * 0.5f))) continue;
                any = true;
                if (d.HitFrom(w.SplashDmg * Upgrades.ArmoryDmgMul, at, null)) AltHit(true);
            }
            if (any) AltHit(false);
        }

        // 맞은 것: 데브리·적(약점·부위)·적 투사체 / 아군 모듈 (오사 배율, 절단기는 수리)
        private void Apply(WeaponDef w, RaycastHit hit, float dmg, Vector3 dir, float knock)
        {
            Debris d = hit.collider.GetComponentInParent<Debris>();
            if (d != null) { HitTarget(w, d, hit.collider, hit.point, dmg, dir, knock); return; }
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
                if (sec.Repair(w.RepairHps * w.RangeMul(hit.distance) * w.Interval * Upgrades.RepairMul)) LastRepairShotTime = Time.time;   // v063 정비형 슈트
                return;
            }
            if (w.RepairShot > 0f)   // v143 R-01 응급 수리
            {
                if (!sec.Building && sec.Repair(w.RepairShot * Upgrades.RepairMul)) LastRepairShotTime = Time.time;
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

    // v027 고른 모듈 테두리 (Project_D 포탑 선택 TowerOutline의 X-Ray 외곽선): 주황, 가려져도 보임.
    //  모듈 렌더러들을 매 프레임 그 자리 그대로 두 번 그림 (스텐실 표시 → 바깥 테두리). 오브젝트를 만들지 않아 정거장 실루엣(StationWire) 복제에 안 섞임
    //  멀리 뻗은 채집관·흡입구는 뺌 (480m 관에 테두리가 생기고 중심이 틀어짐)
    public static class SelectOutline
    {
        public static Color Color = new Color32(0xFF, 0x7A, 0x2F, 0xFF);   // v138 주황 (전술 뷰 선택 꺾쇠와 같은 색)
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
