using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v055 시점 네 가지 (탑승 = 운용 / 선외 활동 1인칭·3인칭 = 전투 / 유인 포탑 사수)
    //  - 탑승(Board): 플레이어는 사령부 안. 정거장 중심을 도는 RTS 카메라 (WASD·허공 끌기로 돌기, 휠 확대·축소), 커서 보임
    //  - 선외 1인칭(Fp)·3인칭(Tp): V로 바꿈. 3인칭은 어깨 너머 (1인칭과 같은 조준·사격, 멀미 대안). B = 탑승(에어록 25m 밖이면 생명선 회수)
    //  - 사수(Gun): 탑승 중 G. 유인 포탑 뒤 위에서 마우스로 겨누고 좌클릭 사격 (우클릭 확대)
    //  - v061 조종(Pilot): 주인공 기체 HERO01. 기체 뒤 위를 마우스로 돌며 봄(기체가 그쪽으로 돎) · 휠 = 거리 (끝까지 당기면 조종석 1인칭) · V = 3인칭 ↔ 1인칭
    //         발진·착함 동안은 격납고 정면으로 고정 · 가깝게 (격납고 안)
    // v003 시점 두 가지 (V로 전환, 0.3초 부드럽게 넘어감) — 아래 설명은 예전 (전술 뷰 → v055 탑승)
    //  - 전술 뷰: 플레이어 뒤 바깥쪽 멀리에서 플레이어 너머 정거장을 봄. 플레이어는 늘 화면 가운데
    //            (플레이어가 WASD로 정거장 주위를 돌면 정거장이 돌아가 보임). 마우스 커서 보임. 휠로 확대·축소
    //  - 1인칭: 플레이어 눈. 처음엔 바깥(데브리 오는 쪽)을 봄. 마우스 잠금, 마우스로 시점 (Esc는 일시정지 메뉴, 메뉴를 닫으면 다시 잠금)
    [DefaultExecutionOrder(-50)]   // v024: 카메라·1인칭 총이 먼저 자리를 잡고, 총구를 따라가는 이펙트(PixelFx·FpTracer)가 그 뒤에
    public class OrbitCamera : MonoBehaviour
    {
        [Header("전술 뷰")]
        public float viewDistance = 120f;   // v055 탑승: 정거장 중심에서 카메라까지 (시작값)
        public float minDistance = 45f, maxDistance = 280f;   // 정거장이 커질 걸 생각해 멀리까지
        public float zoomStep = 0.85f;      // 휠 한 칸에 거리 ×0.85 (확대) / ÷0.85 (축소)
        [Header("픽셀화 자동 (시점·거리가 바뀔 때만 맞춤, 그 사이엔 [ ]로 직접 바꿔도 됨)")]
        public int fpHeight = 360;   // v038 270 → 360
        public int[] zoomHeights = { 480, 540, 600 };   // 전술 뷰: 가까이 · 중간 · 멀리
        public float[] bandFrom = { 110f, 180f };       // 이 거리보다 멀어지면 다음 단계 (v055 정거장 중심 기준)
        public float bandGap = 8f;                      // 돌아올 땐 이만큼 더 가까워져야 (경계에서 왔다 갔다 안 하게)
        public float viewLift = 0.12f;      // 살짝 위에서 (거리 대비)
        [Header("1인칭")]
        public float sensitivity = 0.1f;
        [Header("전환")]
        public float blendTime = 0.3f;

        public static OrbitCamera Main { get; private set; }   // v052 (ShipFade 등)
        public enum View { Board, Fp, Tp, Gun, Pilot }   // v055 탑승(운용) · 선외 1인칭 · 선외 3인칭 · 유인 포탑 사수 · v061 주인공 기체 조종
        public View Mode { get; private set; } = View.Board;
        public bool FirstPerson => Mode == View.Fp;
        public bool Eva => Mode == View.Fp || Mode == View.Tp;
        public bool Boarded => Mode == View.Board;
        public bool Gunner => Mode == View.Gun;
        public bool Piloting => Mode == View.Pilot;
        // ── v109 지휘 링크 (싱글 보완): 선외 활동·사수석·조종 중 T → 전술 뷰(탑승 콘솔). 몸·기체는 그 자리 (유인 포탑·함재기는 AI가 싸움) · 다시 T = 돌아감
        //  Mode는 Board (콘솔이 그대로 동작) · LinkFrom = 돌아갈 시점 · 선외 활동에서 왔으면 몸은 밖에 남음 (적이 노리고 슈트가 맞음 → TetherPlayer.Eva)
        public bool Linked { get; private set; }
        public View LinkFrom { get; private set; }
        public bool LinkedEva => Linked && (LinkFrom == View.Fp || LinkFrom == View.Tp);
        public bool LinkSwitch { get; private set; }   // SetMode가 링크로 바꾸는 중 (TetherPlayer.OnViewChanged가 몸을 옮기지 않게)
        private int linkReq;                            // 1 = 링크 시작 · 2 = 링크 끝 (가림막 가운데의 SetMode에서 반영)
        private float linkYaw, linkPitch;               // 선외 활동으로 돌아갈 때 보던 방향
        // 링크할 수 없는 까닭 (null = 됨)
        public string LinkBlock
        {
            get
            {
                if (Mode == View.Board) return "이미 전술 뷰";
                if (player != null && player.Reeling) return "생명선 회수 중";
                if (Mode == View.Pilot)
                {
                    HangarModule hg = HangarModule.Piloted;
                    if (hg == null || hg.Ship == null) return "기체 없음";
                    if (hg.LockLook) return "발진·착함 중";
                    if (hg.Guiding) return "미사일 유도 중";
                }
                return null;
            }
        }
        // T: 링크 시작 (선외 활동·사수석·조종 → 전술 뷰)
        public bool StartLink()
        {
            if (Linked || cutPhase != 0 || Mode == View.Board) return false;
            string why = LinkBlock;
            if (why != null) { Alerts.Push("지휘 링크 불가 · " + why, new Color(1f, 0.7f, 0.35f), 1.6f); Sfx.Play("ui.deny"); return false; }
            if (TetherPlayer.PanelOpen) TetherPlayer.ClosePanels();   // 무기고 상점·원격 건설 창
            linkYaw = fpYaw; linkPitch = fpPitch;
            linkReq = 1;
            if (!RequestMode(View.Board)) { linkReq = 0; return false; }
            if (Mode == View.Pilot) HangarModule.Piloted?.LinkAuto();   // 기체 = AI 호위 비행
            Sfx.Play("ui.open", 0.8f, 1.2f);
            return true;
        }
        // T (또는 콘솔 '선외 활동'): 링크 끝 → 링크한 자리로 돌아감. 돌아갈 곳이 없어졌으면 링크만 풀림 (사령부 안)
        public bool EndLink()
        {
            if (!Linked || cutPhase != 0 || Mode != View.Board) return false;
            View back = LinkFrom;
            string lost = back == View.Gun && (MannedTurret.Active == null || !MannedTurret.Active.Live) ? "대형 포탑 작동 불가"
                : back == View.Pilot && (HangarModule.Piloted == null || HangarModule.Piloted.Ship == null) ? "기체 없음" : null;
            if (lost != null) { DropLink(false); Alerts.Push("지휘 링크 끝 · " + lost + " → 사령부", new Color(1f, 0.7f, 0.35f), 2f); return false; }
            if (back == View.Pilot) HangarModule.Piloted.ResumeFromLink();   // AI 호위 → 수동 조종
            linkReq = 2;
            if (!RequestMode(back)) { linkReq = 0; return false; }
            return true;
        }
        // 링크만 풀고 사령부 안으로 (선외 활동 몸은 사령부로 · forced = 슈트 한계 강제 회수)
        public void DropLink(bool forced)
        {
            if (!Linked) return;
            View from = LinkFrom;
            Linked = false;
            ShowBody(false);
            if (player != null) player.OnLinkDropped(from, forced);
        }
        // v061 조종 시점 휠 (0 = 멀리 뒤 · 0.75 = 가까이 뒤 · 1 = 조종석). V는 1인칭 ↔ 마지막 3인칭 거리
        private float heroZoom, heroZoomTarget, heroChase = 0.25f, heroCamDist = -1f, heroFov = -1f;
        private Craft pilotShip;
        private Quaternion pilotAim = Quaternion.identity;   // v100 마우스 에임 (조종) · 오일러가 아니라 돌림 그대로 → 위아래로 한 바퀴 돌 수 있음
        private Vector3 pilotUp = Vector3.up;                // v100 카메라 위 = 기체 위를 천천히 따라감
        public float HeroZoom => heroZoom;
        private float launchFp;      // v122 발진 1인칭 (격납고 안 = 1 → 나오면 0.45초에 걸쳐 0)
        private float pilotFp;       // v122 실제 조종석 정도 (휠 · 발진 연출 합친 것) — HUD가 읽음
        public bool PilotCockpit => pilotFp > 0.9f;
        public bool PilotInside => pilotFp > 0.05f;   // v167 조종석으로 들어가는 중 (조종사 모델을 숨김)
        // v057 탑승 중 V: 다음 선외 활동 시점(1인칭/3인칭)을 바꿔 둠
        public void ToggleEvaView()
        {
            LastEva = LastEva == View.Tp ? View.Fp : View.Tp;
            PlayerPrefs.SetInt("pn.evaview", LastEva == View.Tp ? 1 : 0);
            Sfx.Play("ui.click");
        }
        public bool Switching => cutPhase != 0;
        // v060 사수 시점 휠 확대 (0 = 포탑 뒤 · 1 = 1인칭처럼 조종석)
        private float gunZoom, gunZoomTarget;
        private Vector3 boardPan;   // v060 탑승: 고른 모듈 쪽으로 옮긴 시점 가운데
        public float GunZoom => gunZoom;
        public View LastEva { get; private set; } = View.Fp;      // 선외로 나갈 때 쓸 시점 (V로 바꾼 것 기억)
        public float EvaLockUntil { get; private set; } = -99f;   // 슈트 한계로 생명선 회수 뒤 선외 활동 불가
        public bool EvaLocked => Time.time < EvaLockUntil;
        public float Distance => dist;   // v055 탑승 카메라 거리 (정거장 중심 기준, 공전 속도가 따라감)
        public Vector3 BoardCenter => focus != null ? focus.position - focus.up * 6f : Vector3.zero;   // 사령부(원점) ~ 테더(-17.6) 가운데쯤
        // v055 3인칭 사격: 레이를 플레이어 깊이에서 시작 (카메라와 플레이어 사이 물체에 막히지 않게)
        public Vector3 AimOrigin
        {
            get
            {
                if (Mode != View.Tp || player == null) return transform.position;
                Vector3 f = transform.forward;
                return transform.position + f * Mathf.Max(0f, Vector3.Dot(player.transform.position + Vector3.up * 0.55f - transform.position, f));
            }
        }

        // v044 시점 전환 (멀미 방지, GameSettings.SmoothSwitch)
        //  즉시(기본): 0.08초 어두워짐(바이저 링크 전환 가림막) → 가장 어두울 때 자리·시야각을 한 번에 → 0.08초 걷힘. 공간을 날아가는 걸 안 보여 줌
        //  부드럽게: 0.3초 이동 + 가장자리 비네팅, 시야각은 이동 가운데에서 한 번에 (이동 내내 화각이 변하지 않게)
        //  1인칭 시작 방향 = 전술 뷰 카메라가 보던 방향 (예전: 바깥 → 180° 뒤집혀 어지러움)
        public const float CutTime = 0.08f;
        public const float TacShadow = 0.35f, FpShadow = 0.85f;   // v047 햇빛 그림자 진하기: 전술 뷰는 옅게(밝은 느낌, v044 이전처럼) · 1인칭은 진하게
        public float SwitchCover { get; private set; }   // HUD 가림막 0~1
        public float SwitchVignette => GameSettings.Vignette && blendT < 1f ? Mathf.Sin(Mathf.Clamp01(blendT) * Mathf.PI) : 0f;
        private int cutPhase;    // 0 없음 · 1 어두워짐 · 2 걷힘
        private float cutT;

        // v055 슈트 한계: 생명선으로 끌려 들어온 뒤 time초 동안 선외 활동 불가
        public void LockEva(float time) { EvaLockUntil = Time.time + time; }

        // v055 시점 바꾸기 요청 (즉시 전환 = 가림막 가운데에서 · 부드럽게 = 0.3초 이동). 바꾸는 중이면 무시
        public bool RequestMode(View v)
        {
            if (cutPhase != 0 || v == Mode) return false;
            if (GameSettings.SmoothSwitch) { SetMode(v, true); return true; }
            pendingMode = v;
            cutPhase = 1;
            cutT = 0f;
            return true;
        }
        public Camera Cam => cam;
        private float zoom01;   // v143 우클릭 조준 0~1
        private int aimIdx;     // v144 조준을 시작한 무기 (바꿔 들면 풀렸다가 다시)
        public float Aim01 => Eva ? Ease(zoom01) : 0f;
        public float ScopeTan => Mode == View.Fp && fpCur != null && Aim01 > 0.6f ? fpCur.ScopeTan : 0f;   // v145 조준경 원 (0 = 조준경 아님)
        private const float AimGap = 0.01f;   // 총 윗면 ↔ 조준점 (m · 눈앞 0.2~0.3m라 약 2.5°)
        private float AimZoom => Mathf.Clamp(WeaponDefs.All[aimIdx].Zoom, 0.1f, 1f);

        // v144 우클릭 조준 (1·3인칭): 재장전·창이 열려 있으면 풀림 → 시야각 배율
        private float AimFov(bool paused)
        {
            bool on = !paused && GB.Locked && GB.RMB && !player.Reloading && !player.Bolting && !TetherPlayer.PanelOpen;
            if (aimIdx != player.WeaponIndex) { on = false; if (zoom01 <= 0f) aimIdx = player.WeaponIndex; }
            on &= WeaponDefs.All[aimIdx].Zoom > 0f;
            zoom01 = Mathf.MoveTowards(zoom01, on ? 1f : 0f, Time.deltaTime * 6f);
            return zoom01 > 0f ? Mathf.Lerp(1f, AimZoom, Ease(zoom01)) : 1f;
        }
        public Vector3 GunTip => Mode == View.Fp && fpTip != null ? fpTip.position
            : (player != null ? player.HandTip : transform.position);   // v041 3인칭: 움직이는 오른손 끝

        private TetherPlayer player;
        private Transform focus;
        private Renderer[] body;
        private float fpYaw, fpPitch;
        private Camera cam;
        private GameObject fpGun;          // 모델 없는 무기용 예전 상자
        private Transform fpTip, fpRoot, fpAnim;   // fpTip = 총구 끝 (지금 총을 따라감) · fpAnim = 쥐는 자리 (반동·흔들림·재장전이 여기를 움직임)
        private readonly Dictionary<int, VmInfo> fpModels = new Dictionary<int, VmInfo>();   // v020 무기별 1인칭 모델 (ViewModels)
        private VmInfo fpCur;
        private int fpShown = -2;
        private float popWas;   // v212
        private Vector3 boxTipLocal;
        private static readonly Vector3 BoxTip = new Vector3(0.2f, -0.18f, 0.72f), BoxPos = new Vector3(0.2f, -0.19f, 0.5f);
        // v025 발로란트식 자세: 손잡이 위(쥐는 자리)를 카메라 오른쪽 아래 가까이, 총구는 거의 정면(옆으로 틀지 않음)·살짝 들고 기울임
        //  → 총이 화면 오른쪽 아래에서 가운데 쪽으로 가파르게 뻗고, 개머리는 화면 밖 (v024는 18° 틀어 옆을 보는 것처럼 보였음)
        // v038 개머리 끝을 축으로 총구를 오른쪽 아래로 조금 당기고(위 4°→1°, 옆 1°→5.5°), 총 전체를 왼쪽 위로 조금 (≈1.8cm, 1.4cm)
        private static readonly Vector3 HoldPos = new Vector3(0.19f, -0.179f, 0.168f);
        private static readonly Quaternion HoldRot = Quaternion.Euler(-1f, 5.5f, -4f);
        private static readonly Vector3 BarrelAxis = HoldRot * Vector3.forward;   // v041 총열 방향 (카메라 기준) — 반동은 이 반대로 밀림
        // v038 1인칭 팔: 팔꿈치 자리 (카메라 기준, 화면 밖) · 손 자리 (총 모델 기준: 손잡이 위 / 왼손 받침에서 조금 아래)
        private static readonly Vector3 ElbowR = new Vector3(0.34f, -0.4f, -0.12f), ElbowL = new Vector3(-0.1f, -0.46f, 0.06f);
        private static readonly Vector3 ShoulderFp = new Vector3(-0.26f, -0.25f, 0.02f);   // v201 뻗는 왼팔의 어깨 (카메라 기준)
        private float reach01;
        private static readonly Vector3 HandROff = new Vector3(0.004f, -0.038f, -0.012f), HandLOff = new Vector3(-0.008f, -0.02f, 0f);
        private FpArms arms;
        // v038 반동 스프링 (쏠 때 속도를 줘서 튀었다가 살짝 넘치며 돌아옴) · 화면 튐(옆) · 시야각 튐
        private Vector3 springPos, springPosV, springRot, springRotV;
        private float punchYaw, fovKick;
        private const float SpringK = 600f, SpringC = 26f, SpringKick = 55f;
        // v041 몸이 밀림: 쏠 때 화면(카메라)이 보는 방향 뒤로 밀렸다 돌아옴 (총은 카메라에 붙어 있어 같이 밀리고, 총만의 반동이 그 위에)
        private float shove, shoveV;
        private const float ShoveK = 180f, ShoveC = 16f, ShoveKick = 12f;
        // v041 레일건 차지 연출 (빛 조각·번개·총구 고리 간격)
        private float nextRailFx, nextRailRing;
        private static readonly Color RailCyan = new Color(0.55f, 0.95f, 1f);
        // v039 부품 움직임 (노리쇠·드럼·회전 척·발광) · 재장전 사건(지난 프레임 진행도) · 절단기 과열 자세
        // v229 총 동작 (GunMoves): 재장전 · 볼트 · 살펴보기. 도중에 끊기면 있던 자세에서 짧게 섞어 넘어감
        private GunPose gp, gpFrom;
        private int gpAct;                 // 0 없음 · 1 재장전 · 2 장전손잡이(랜서) · 3 살펴보기
        private float gpMix = 1f, gpT = -1f;
        private Vector3 mixPos;
        private Quaternion mixRot;
        private float gpTail;              // v233 재장전이 끝난 뒤 제자리로 마저 돌아오는 시간 (쏘거나 조준하면 빨라짐)
        private static readonly Vector3 ElbowRack = new Vector3(0.4f, -0.44f, 0.1f);   // 오른손으로 장전손잡이를 당길 때 팔꿈치 (아래에서 올라와 총을 안 가림)
        private float boltKick, drumAngle, drumTarget, spinAngle, spinSpeed, glowFlash, ventT, nextSteam, nextArc;
        private float pumpT = 9f;   // v057 회전 산탄총: 쏜 뒤 시간 (총열 주황 블록이 펌프처럼 뒤로 → 앞으로)
        private float lastFireTime = -99f, prevReload = -1f;
        private const float JoltMul = 2.5f;   // 재장전 충격 배율
        // v024 반동·흔들림·꺼내기
        private Vector3 kickPos, kickRot;
        private float punch, switchT = 1f, bobT;
        private Vector2 sway, mouseDelta;
        private Vector3 blendFromPos;
        private Quaternion blendFromRot;
        private float blendFromFov, blendT = 1f;
        private float dist, distTarget;
        private PixelRender pixel;
        private int zoomBand = -1;   // zoomHeights 번호 · -1 아직 안 정함
        public bool FarZoom => Mode == View.Board && zoomBand >= zoomHeights.Length - 1;   // v057 멀리(600) — 선택 테두리를 조금 얇게
        private View pendingMode;
        private bool bodyInit;
        private float tpDist = 4.2f;   // v055 3인칭 카메라 거리 (정거장에 막히면 당겨짐)
        private static readonly Vector3 TpOffset = new Vector3(0.85f, 0.45f, -4.2f), TpAim = new Vector3(0.52f, 0.34f, -1.8f);   // v145 조준 = 어깨 바로 뒤

        public void Init(TetherPlayer p, Transform stationRoot)
        {
            player = p;
            focus = stationRoot;
            body = p.GetComponentsInChildren<Renderer>();
            LastEva = PlayerPrefs.GetInt("pn.evaview", 0) == 1 ? View.Tp : View.Fp;   // v055 마지막 선외 시점 기억
        }

        void Awake()
        {
            Main = this;
            cam = GetComponent<Camera>();
            dist = distTarget = viewDistance;
            fpRoot = new GameObject("FPWeapon").transform;
            fpRoot.SetParent(transform, false);
            fpAnim = new GameObject("FPHold").transform;
            fpAnim.SetParent(fpRoot, false);
            fpAnim.localPosition = HoldPos;
            fpAnim.localRotation = HoldRot;
            // 예전 상자(모델 없는 무기)는 카메라 기준 자리 그대로 두고 쥐는 자리 아래로 (같이 반동)
            fpGun = GB.Prim(PrimitiveType.Cube, "FPGun", fpRoot, BoxPos, new Vector3(0.07f, 0.09f, 0.4f), GB.Lit(new Color(0.25f, 0.27f, 0.3f)), default, false);
            GB.Prim(PrimitiveType.Cube, "FPGunStripe", fpGun.transform, new Vector3(0f, 0.55f, 0.1f), new Vector3(0.6f, 0.15f, 0.5f), GB.Lit(new Color(0.95f, 0.55f, 0.15f)), default, false);
            fpGun.transform.SetParent(fpAnim, true);
            fpTip = new GameObject("FPGunTip").transform;
            fpTip.SetParent(fpRoot, false);
            fpTip.localPosition = BoxTip;
            fpTip.SetParent(fpAnim, true);
            boxTipLocal = fpTip.localPosition;
            arms = new FpArms(fpRoot);
            fpRoot.gameObject.SetActive(false);
        }

        void Start() { SetLock(false); }
        void OnDestroy() { if (Main == this) Main = null; }

        public static void SetLock(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void LateUpdate()
        {
            // v077 로슈 컷씬 동안 1인칭 무기·팔(카메라에 붙어 있음)을 숨김 → 끝나면 다시
            bool fpShow = Mode == View.Fp && !Cine.CamOn;
            if (fpRoot.gameObject.activeSelf != fpShow) fpRoot.gameObject.SetActive(fpShow);
            bool paused = GrayboxHUD.Paused;
            if (!paused && cutPhase == 0 && Eva && GB.Pressed(Key.V)) RequestMode(Mode == View.Fp ? View.Tp : View.Fp);   // v055 V = 1인칭 ↔ 3인칭 (선외 활동 중)
            if (!paused && cutPhase == 0 && Mode == View.Pilot && GB.Pressed(Key.V)) TogglePilotView();   // v061
            if (!paused && cutPhase == 0 && GB.Pressed(Key.T) && !Cine.CamOn && player != null)   // v109 지휘 링크
            {
                if (Linked) EndLink();
                else if (Mode != View.Board) StartLink();
            }
            if (cutPhase != 0)
            {
                cutT += Time.unscaledDeltaTime / CutTime;
                if (cutPhase == 1 && cutT >= 1f)
                {
                    SetMode(pendingMode, false);
                    cutPhase = 2;
                    cutT = 0f;
                }
                else if (cutPhase == 2 && cutT >= 1f) cutPhase = 0;
            }
            SwitchCover = cutPhase == 1 ? Mathf.Clamp01(cutT) : cutPhase == 2 ? 1f - Mathf.Clamp01(cutT) : 0f;
            if (player == null || focus == null) return;
            if (!bodyInit) { bodyInit = true; ShowBody(Mode == View.Tp); }   // 첫 프레임: 탑승 중이면 몸 숨김 (등의 보조 AI 부품까지)
            if (FirstPerson && player.WeaponIndex != fpShown) ShowWeapon(player.WeaponIndex);

            Vector3 p = player.transform.position;
            Vector3 pos;
            Quaternion rot;
            float fov;
            if (Mode != View.Board)
            {
                if (!paused && !GrayboxHUD.TestOpen && ArmoryModule.Open == null && !GB.Locked && GB.LMBDown) SetLock(true);   // v069 무기고 상점 중엔 커서 그대로   // Esc는 일시정지 메뉴, F1 시험 창이 열려 있으면 커서 그대로
                mouseDelta = Vector2.zero;
                if (!paused && GB.Locked)
                {
                    Vector2 d = GB.MouseDelta;
                    mouseDelta = d;
                    float sens = sensitivity * (Mode == View.Gun ? 1f - Mathf.Max(0f, gunZoom) * 0.35f : Mode == View.Pilot ? 1f - Mathf.Max(0f, heroZoom - 0.75f) * 0.8f : zoom01 > 0f ? Mathf.Lerp(1f, AimZoom, zoom01) : 1f);   // v060 사수: 휠로 당기면 조금 느리게
                    if (Mode == View.Pilot) HangarModule.Piloted?.AddSteer(d * sens);   // v104 조종: 마우스 = 조준을 돌림 → 기체가 따라 돎
                    else
                    {
                        fpYaw += d.x * sens;
                        fpPitch = Mathf.Clamp(fpPitch - d.y * sens, -85f, Mode == View.Gun ? (MannedTurret.Active != null ? MannedTurret.Active.DownLimit : MannedTurret.MaxDown) : 85f);   // v058 사수: 아래로 30°까지 (개틀링 22°)
                    }
                }
                float pk = 1f - Mathf.Exp(-9f * Time.deltaTime);
                punch = Mathf.Lerp(punch, 0f, pk);   // 시점 튐은 곧 돌아옴
                punchYaw = Mathf.Lerp(punchYaw, 0f, pk);
                fovKick = Mathf.Lerp(fovKick, 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
                rot = Quaternion.Euler(fpPitch - punch, fpYaw + punchYaw, 0f);
                if (Mode == View.Fp)
                {
                    float sdt = Mathf.Min(Time.deltaTime, 1f / 30f) * 0.5f;
                    for (int s = 0; s < 2; s++)
                    {
                        shoveV += (-ShoveK * shove - ShoveC * shoveV) * sdt;
                        shove += shoveV * sdt;
                    }
                    shove = Mathf.Clamp(shove, -0.02f, 0.08f);
                    pos = p + Vector3.up * 0.55f - rot * Vector3.forward * shove;   // 머리 높이 (1인칭은 세상 위 기준 자유 이동) · 반동에 뒤로 밀림
                    // v041 레일건 차지: 찰수록 시야가 좁아져(집중) 쏘는 순간 확 풀림
                    float focus = player.Weapon.Kind == WeaponKind.Rail ? Ease(player.Charge01) : 0f;
                    fov = (GameSettings.FpFov + fovKick - focus * 5f) * AimFov(paused);   // v044 설정 (기본 65°, 예전 75°)
                }
                else if (Mode == View.Tp)
                {
                    // v055 3인칭: 오른쪽 어깨 너머. 정거장에 막히면 카메라를 당김 (벽 속을 보지 않게)
                    Vector3 head = p + Vector3.up * 0.55f;
                    Vector3 off = rot * Vector3.Lerp(TpOffset, TpAim, Aim01);
                    float want = off.magnitude;
                    if (Physics.SphereCast(head, 0.35f, off / want, out RaycastHit ch, want, GB.StationMask, QueryTriggerInteraction.Ignore))
                        want = Mathf.Max(0.6f, ch.distance - 0.1f);
                    tpDist = want < tpDist ? want : Mathf.MoveTowards(tpDist, want, Time.deltaTime * 6f);
                    pos = head + off.normalized * tpDist;
                    fov = (GameSettings.FpFov + 5f + fovKick) * AimFov(paused);   // v144 3인칭도 우클릭 조준
                }
                else if (Mode == View.Pilot) pos = PilotCam(ref rot, paused, out fov);
                else pos = GunCam(rot, paused, out fov);
            }
            else
            {
                float s = paused || GrayboxHUD.PointerOverUi ? 0f : GB.Scroll;
                if (s != 0f) distTarget = Mathf.Clamp(distTarget * (s > 0f ? zoomStep : 1f / zoomStep), minDistance, maxDistance);
                dist = Mathf.Lerp(dist, distTarget, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));   // 짧게 따라감 (관성 없음) · v109 실제 시간 (전술 감속에도 같은 빠르기)
                int band = Mathf.Max(0, zoomBand);
                while (band < bandFrom.Length && distTarget > bandFrom[band]) band++;
                while (band > 0 && distTarget < bandFrom[band - 1] - bandGap) band--;
                if (band != zoomBand)
                {
                    zoomBand = band;
                    Pixel()?.SetHeight(zoomHeights[Mathf.Min(band, zoomHeights.Length - 1)]);
                }

                // v055 탑승: 정거장 중심을 도는 카메라 (플레이어는 사령부 안). 아래 콘솔에 가리지 않게 정거장을 화면 위쪽으로
                Quaternion fr = player.Frame;
                // v060 고른 모듈(또는 적) 쪽으로 시점 가운데를 조금 옮김 (거리의 30%, 최대 16m · 화면 평면 방향만)
                Vector3 want = Vector3.zero;
                if (player.Selected != null) want = player.Selected.WorldBounds.center - BoardCenter;
                else if (player.SelectedTarget != null) want = (player.SelectedTarget.transform.position - BoardCenter) * 0.6f;
                want = Vector3.ProjectOnPlane(want, fr * Vector3.forward) * 0.3f;
                want = Vector3.ClampMagnitude(want, 16f);
                boardPan = Vector3.Lerp(boardPan, want, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
                Vector3 up = fr * Vector3.up, c = BoardCenter + boardPan;
                Vector3 n = -(fr * Vector3.forward);
                pos = c + n * dist + up * (dist * viewLift);
                rot = Quaternion.LookRotation(c - up * (dist * 0.1f) - pos, up);
                fov = GameSettings.TacticalFov;   // v044 55° (예전 50°, 1인칭과 차이를 줄임)
            }

            if (blendT < 1f)
            {
                blendT = Mathf.Min(1f, blendT + Time.unscaledDeltaTime / Mathf.Max(0.01f, blendTime));   // v109 실제 시간 (전술 감속)
                float e = Mathf.SmoothStep(0f, 1f, blendT);
                transform.SetPositionAndRotation(Vector3.Lerp(blendFromPos, pos, e), Quaternion.Slerp(blendFromRot, rot, e));
                cam.fieldOfView = blendT < 0.5f ? blendFromFov : fov;   // v044 가운데에서 한 번에
            }
            else
            {
                transform.SetPositionAndRotation(pos, rot);
                cam.fieldOfView = fov;
            }
            ApplyRumble();
            if (FirstPerson) AnimateWeapon(paused ? 0f : Time.deltaTime);
            // v047 그림자 진하기는 시점에 맞춰 (시점 전환 가림막 안에서 거의 다 바뀜)
            Light sun = RenderSettings.sun;
            if (sun != null) sun.shadowStrength = Mathf.MoveTowards(sun.shadowStrength, Mode != View.Board ? FpShadow : TacShadow, Time.unscaledDeltaTime * 4f);
        }

        // ── v055 사수 시점: 유인 포탑 회전축 뒤 위에서 마우스 방향을 봄. 포탑은 그쪽으로 돎 (자기 속도로), 좌클릭 = 방아쇠 ──
        // v110 사수석 반동: 화면이 들리고(punch) · 확대되고(fov) · 흔들림(shake, 펄린 잡음) — Esc 설정 '화면 반동'을 따름 (끄면 없음)
        // v162 낮게 울림: 거대한 배가 머리 위를 지나는 동안 (0~1 · 매 프레임 부름 · '화면 반동' 설정을 끄면 없음)
        private float rumble;
        public void Rumble(float k) { if (GameSettings.RecoilMul > 0f) rumble = Mathf.Max(rumble, Mathf.Clamp01(k)); }
        private void ApplyRumble()
        {
            if (rumble <= 0.01f) return;
            float t = Time.time * 7f, a = rumble * (Mode == View.Board ? 0.22f : 0.035f);
            transform.position += transform.right * ((Mathf.PerlinNoise(t, 1.7f) - 0.5f) * a) + transform.up * ((Mathf.PerlinNoise(2.3f, t) - 0.5f) * a);
            rumble = Mathf.MoveTowards(rumble, 0f, Time.deltaTime * 2f);
        }

        private float gunFovKick, gunShake;
        public void GunKick(float punchDeg, float fovAdd, float shake)
        {
            if (Mode != View.Gun) return;
            float cm = GameSettings.RecoilMul <= 0f ? 0f : Mathf.Lerp(0.6f, 1f, GameSettings.RecoilMul);
            if (gunZoom > 0.8f) cm *= 0.6f;   // v115 1인칭(조종석)은 더 약하게 — 화면이 눈앞이라 같은 반동도 훨씬 세게 느껴짐 (멀미)
            punch = Mathf.Min(punch + punchDeg * cm, 6f);
            gunFovKick = Mathf.Min(gunFovKick + fovAdd * cm, 10f);
            gunShake = Mathf.Min(Mathf.Max(gunShake, shake * cm), 1.2f);
        }

        private Vector3 GunCam(Quaternion rot, bool paused, out float fov)
        {
            MannedTurret t = MannedTurret.Active;
            bool rmb = GB.RMB && !paused && cutPhase == 0;
            // v060 우클릭 기믹은 확대 없음 (개틀링 집중 사격 · 미사일 로켓 · 레일건 급속 3연사) · 휠 = 카메라 거리 (끝까지 당기면 1인칭처럼 포탑 모델을 숨김)
            fov = 55f - Mathf.Max(0f, gunZoom) * 5f;
            if (t == null || !t.Live || t.RemoteBy >= 0) { t?.SetLocalHidden(false); RequestMode(LastEva); return transform.position; }   // v057 선외 활동으로 돌아감
            float sc = paused ? 0f : GB.Scroll;
            // v061 휠: -1 (멀리, 포탑 전체가 보이는 3인칭) ~ 0 (기본) ~ 1 (조종석 1인칭)
            if (sc != 0f) gunZoomTarget = Mathf.Clamp(gunZoomTarget + (sc > 0f ? 0.25f : -0.25f), -1f, 1f);
            gunZoom = Mathf.MoveTowards(gunZoom, gunZoomTarget, Time.deltaTime * 3f);
            float zi = Mathf.Clamp01(gunZoom), zo = Mathf.Clamp01(-gunZoom);
            float z = zi * zi * (3f - 2f * zi);
            zo = zo * zo * (3f - 2f * zo);
            Vector3 up = t.transform.up;
            Vector3 dir = rot * Vector3.forward;
            // 포탑 회전축 뒤 위 (v060 예전처럼 위를 보면 뒤 아래로 내려감 — 포탑이 화면에 남게. 대신 사령부가 가리면 사령부를 숨겨 투시)
            //  v061 멀리 당기면 뒤로 최대 2.1배 · 위로 1.7배
            Vector3 orbitPos = t.Pivot.position + up * (t.CamUp * (1f + 0.7f * zo)) - dir * (t.CamBack * (1f + 1.1f * zo));
            Vector3 pos = Vector3.Lerp(orbitPos, t.EyePoint, z);
            string layout = t.CockpitLayout;
            t.SetLocalHidden(z > 0.8f, layout != null);   // 1인칭처럼: 포탑 모델 숨김 (이 화면에서만) · v118 새 조종석이면 무장(포드·포신)은 창 밖으로 보이게 남김
            if (z > 0.8f)
            {
                // v118 새 조종석 (실제 캐노피 모양 · 양손 조종간): 실제 포신 방향을 따르되 조준보다 최대 8° 늦음 (무거운 포탑을 끌고 도는 느낌 · 조준점은 늘 앞 유리 안)
                Quaternion aimRot = Quaternion.LookRotation(dir, up);
                Quaternion cabin = Quaternion.RotateTowards(aimRot, t.CabinAimRot, 8f);
                if (layout == null || !Cockpit.PlaceTurret(layout, t.EyePoint, cabin, aimRot, HangarModule.HeroCol, t.CabinWarn, t.Trigger))
                    Cockpit.Place(Cockpit.Kind.Turret, t.EyePoint, t.CabinRot, HangarModule.HeroCol, t.CabinWarn);   // v111 조종석 안 (금빛 바이저 틀 · 콘솔)
            }
            t.SetCommandXray(z < 0.8f && t.CommandBlocks(pos));
            float range = MannedTurret.FarRange;   // v057 사거리 제한 없음
            Vector3 aim = Physics.Raycast(pos, dir, out RaycastHit h, range, 1 << GB.DebrisLayer, QueryTriggerInteraction.Ignore) ? h.point : pos + dir * range;
            t.Manned = true;
            t.AimPoint = aim;
            t.AimFrom = pos;   // v058 미사일 잠금 원 (카메라 기준)
            t.AimDir = dir;
            t.AimFov = fov;
            t.Trigger = !paused && GB.Locked && GB.LMB && cutPhase == 0;
            t.Focus = rmb && GB.Locked;
            t.AuxHeldA = !paused && GB.Locked && cutPhase == 0 && GB.Held(UnityEngine.InputSystem.Key.Q);   // v059 보조 모듈
            t.AuxHeldB = !paused && GB.Locked && cutPhase == 0 && GB.Held(UnityEngine.InputSystem.Key.E);
            // v110 반동: 확대는 곧 돌아오고, 흔들림은 펄린 잡음으로 (매 프레임 무작위면 지글거림)
            float gdt = paused ? 0f : Time.unscaledDeltaTime;
            gunFovKick = Mathf.Lerp(gunFovKick, 0f, 1f - Mathf.Exp(-7f * gdt));
            gunShake = Mathf.MoveTowards(gunShake, 0f, gdt * 2.2f);
            fov += gunFovKick;
            if (gunShake > 0.001f)
            {
                float st = Time.unscaledTime * 32f;
                Vector3 j = new Vector3(Mathf.PerlinNoise(st, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, st) - 0.5f, 0f) * (2f * gunShake);
                pos += rot * j;
            }
            return pos;
        }

        // ── v061 조종 시점: 기체 뒤 위 (마우스로 돌며 봄 · 기체가 그쪽으로 돎) · 휠·V로 조종석 1인칭까지 ──
        private Vector3 PilotCam(ref Quaternion rot, bool paused, out float fov)
        {
            HangarModule hg = HangarModule.Piloted;
            fov = heroFov > 0f ? heroFov : GameSettings.FpFov;
            if (hg == null || hg.Ship == null) return transform.position;   // 내리는 중 (TetherPlayer가 시점을 돌려놓음)
            float dt = Time.deltaTime;
            Transform s = hg.Ship.transform;
            // v103 Delta 크루즈 미사일 유도: 카메라가 미사일 뒤로 (마우스 = 미사일을 돌림)
            if (hg.Guided != null)
            {
                Transform gm = hg.Guided.transform;
                pilotAim = Quaternion.Slerp(pilotAim, gm.rotation, 1f - Mathf.Exp(-10f * dt));
                rot = pilotAim;
                hg.Ship.SetHidden(false);
                hg.Trigger = false;
                hg.PilotLook = rot * Vector3.forward;
                fov = GameSettings.FpFov + 8f;
                heroFov = fov;
                Vector3 gp = gm.position - rot * Vector3.forward * 10f + rot * Vector3.up * 2.6f;
                if (hg.Shake > 0f && !paused) gp += Random.insideUnitSphere * (hg.Shake * 0.2f);
                return gp;
            }
            // 카메라 = 기체 뒤 · 기울임(roll)은 ←→로만 생기므로 (v124 Q/E = 선회) 화면이 혼자 돌지 않음 (v102)
            // v104 수동 조종 = 카메라가 조준을 그대로 봄 (화면 가운데 = 조준 · 기체가 그쪽으로 따라 돎) · 발진·귀환 = 기체를 부드럽게 따라감
            if (hg.State == HangarModule.Mode.Manual) pilotAim = hg.PilotAimRot;
            else pilotAim = Quaternion.Slerp(pilotAim, hg.PilotAimRot, 1f - Mathf.Exp(-12f * dt));
            pilotUp = pilotAim * Vector3.up;
            rot = pilotAim;
            float sc = paused ? 0f : GB.Scroll;
            if (sc != 0f)
            {
                heroZoomTarget = Mathf.Clamp01(heroZoomTarget + (sc > 0f ? 0.25f : -0.25f));
                if (heroZoomTarget < 0.99f) heroChase = heroZoomTarget;
                SavePilotView();
            }
            heroZoom = Mathf.MoveTowards(heroZoom, heroZoomTarget, dt * 3f);
            float zc = Mathf.Clamp01(heroZoom / 0.75f), z1 = Mathf.Clamp01((heroZoom - 0.75f) / 0.25f);
            zc = zc * zc * (3f - 2f * zc);
            z1 = z1 * z1 * (3f - 2f * z1);
            // v122 발진 연출 (사용자): 격납고 안에서는 1인칭 조종석 → 입구를 나오는 순간 3인칭(기체 뒤)으로 빠져나옴 · 그 뒤는 평소 시점
            bool inside = hg.LaunchInside;
            launchFp = inside ? 1f : Mathf.MoveTowards(launchFp, 0f, dt / 0.45f);
            float lf = launchFp * launchFp * (3f - 2f * launchFp);
            z1 = Mathf.Max(z1, lf);
            pilotFp = z1;
            float lc = hg.LaunchCam01;
            float back = Mathf.Lerp(Mathf.Lerp(36f, 14f, zc), 9f, lc), lift = Mathf.Lerp(Mathf.Lerp(8.5f, 3.8f, zc), 3.4f, lc);
            Vector3 dir = rot * Vector3.forward;
            Vector3 pivot = s.position + s.up * 1.2f;
            Vector3 off = -dir * back + (rot * Vector3.up) * lift;
            float want = off.magnitude;
            if (lc < 0.5f && Physics.SphereCast(pivot, 0.6f, off / want, out RaycastHit ch, want, GB.StationMask, QueryTriggerInteraction.Ignore))
                want = Mathf.Max(3f, ch.distance - 0.3f);   // 정거장에 막히면 당김
            heroCamDist = heroCamDist < 0f || want < heroCamDist ? want : Mathf.MoveTowards(heroCamDist, want, dt * 25f);
            Vector3 pos = Vector3.Lerp(pivot + off.normalized * heroCamDist, hg.Ship.Eye, z1);
            if (hg.Shake > 0f && !paused) pos += Random.insideUnitSphere * (hg.Shake * 0.22f);
            hg.Ship.SetHidden(z1 > 0.8f);   // 조종석: 기체 숨김 (이 화면에서만)
            if (z1 > 0.8f) Cockpit.Place(Cockpit.Kind.Fighter, hg.Ship.Eye, s.rotation, HangarModule.HeroCol, hg.Hull01 < 0.3f || hg.Overheated);   // v111 조종석 안 (앞 유리 틀 · 계기판 · 화면)
            // 시야각: 빠를수록·부스트면 넓게
            float sp01 = Mathf.Clamp01(hg.SpeedNow / hg.BoostMax);
            float goalFov = GameSettings.FpFov + 2f + sp01 * 3f + (hg.Boosting ? 8f : 0f) + (hg.Catapult ? 4f : 0f);   // v102 멀미: 속도에 따라 넓어지는 폭을 절반으로 · v120 부스트 +4 → +8 (속도 차이가 극적이게)
            heroFov = heroFov < 0f ? goalFov : Mathf.Lerp(heroFov, goalFov, 1f - Mathf.Exp(-4f * dt));
            // v120 점화 펀치: 부스트를 켜는 순간 시야각이 확 벌어졌다가 0.4초에 걸쳐 돌아옴
            float kick = Time.time - hg.BoostStartTime;
            fov = heroFov + (kick >= 0f && kick < 0.6f ? 5f * Mathf.Exp(-kick / 0.15f) : 0f);
            // 조준: 화면 가운데 (적·데브리·정거장)
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            Vector3 aim = pos + dir * HangarModule.PilotRange;
            Debris ad = null;
            float adist = 999f;
            if (Physics.Raycast(pos, dir, out RaycastHit h, HangarModule.PilotRange + 40f, mask, QueryTriggerInteraction.Ignore))
            {
                aim = h.point;
                ad = h.collider.GetComponentInParent<Debris>();
                adist = Vector3.Distance(s.position, h.point);
            }
            hg.PilotLook = dir;
            hg.PilotEye = pos;   // v123 고정 무장이 모이는 점 = 카메라에서 기수 방향 줄 (HangarModule.GunPoint)
            hg.PilotUp = pilotUp;
            hg.AimPoint = aim;
            hg.AimDebris = ad;
            hg.AimDist = adist;
            hg.Trigger = !paused && GB.Locked && (GB.LMB || GB.Held(UnityEngine.InputSystem.Key.Numpad0)) && cutPhase == 0 && !hg.LockLook;   // v116 숫자패드 0 = 사격
            return pos;
        }

        private void TogglePilotView()
        {
            if (heroZoomTarget >= 0.99f) heroZoomTarget = heroChase;
            else { heroChase = heroZoomTarget; heroZoomTarget = 1f; }
            SavePilotView();
            Sfx.Play("ui.view");
        }

        private void SavePilotView()
        {
            PlayerPrefs.SetInt("pn.heroview", heroZoomTarget >= 0.99f ? 1 : 0);
            PlayerPrefs.SetFloat("pn.herochase", heroChase);
        }

        // 무기마다 1인칭 모델 (처음 고를 때 만들어 둠). 모델이 없으면 예전 상자. 총구 끝(fpTip)은 지금 총에 붙어 반동을 따라감
        private void ShowWeapon(int i)
        {
            fpShown = i;
            string code = i >= 0 && i < WeaponDefs.All.Length ? WeaponDefs.All[i].Code : null;
            VmInfo vm = null;
            if (ViewModels.Has(code) && (!fpModels.TryGetValue(i, out vm) || vm == null || vm.Root == null))
            {
                vm = ViewModels.Build(code, fpAnim);
                if (vm != null)
                {
                    vm.Root.transform.localPosition = -vm.Grip;   // 손잡이 위가 쥐는 자리(fpAnim)에 오게
                    vm.Root.transform.localRotation = Quaternion.identity;
                    fpModels[i] = vm;
                }
            }
            foreach (KeyValuePair<int, VmInfo> kv in fpModels) if (kv.Value != null && kv.Value.Root != null) kv.Value.Root.SetActive(kv.Value == vm);
            fpGun.SetActive(vm == null);
            fpCur = vm;
            ToonShading.Apply(fpRoot);   // v045 1인칭 무기·팔 툰 셰이딩 (설정)
            boltKick = glowFlash = spinSpeed = ventT = 0f;
            drumAngle = drumTarget = Mathf.Round(drumTarget / 60f) * 60f % 360f;
            prevReload = -1f;
            gp = gpFrom = default; gpAct = 0; gpMix = 1f; gpT = -1f;   // v229
            gpTail = 0f;
            if (vm != null && vm.Bolt != null) vm.Bolt.localPosition = Vector3.zero;
            if (vm != null && vm.Knob != null) vm.Knob.localPosition = Vector3.zero;
            if (vm != null)
            {
                fpTip.SetParent(vm.Root.transform, false);
                fpTip.localPosition = vm.Muzzle;
                fpTip.localRotation = Quaternion.identity;
                if (vm.Mag != null) { vm.Mag.gameObject.SetActive(true); vm.Mag.localPosition = vm.MagRest; vm.Mag.localRotation = Quaternion.identity; }
            }
            else
            {
                fpTip.SetParent(fpAnim, false);
                fpTip.localPosition = boxTipLocal;
                fpTip.localRotation = Quaternion.Inverse(HoldRot);
            }
            switchT = 0f;   // 아래에서 올라오며 꺼냄
        }

        // ── v024 1인칭 총 움직임: 반동(뒤로 차이고 총구 들림) · 시점을 돌린 반대쪽으로 살짝 늦게 · 움직이면 출렁 · 꺼내기 · 재장전(탄창 교체) ──
        // v041 반동: 총구가 위로 들리는 몫을 크게 줄이고(약 1/3) 총열 축 반대쪽(총구 반대)으로 밀리는 몫을 키움 + 몸(화면)도 뒤로 밀림
        public void Recoil(WeaponDef w)
        {
            if (w == null) return;
            lastFireTime = Time.time;
            float q = SuitParts.Kick;   // v187 완충 장갑
            Vector3 back = -BarrelAxis * (w.KickBack * q);
            // 천천히 돌아오는 몫 (연사하면 쌓여 어깨 쪽으로 밀려 들어옴, 총구는 조금만 들림)
            kickPos += (back + Vector3.up * (w.KickBack * 0.04f)) * 0.6f;
            kickRot += new Vector3(-w.KickPitch * 0.2f, Random.Range(-0.3f, 0.3f) * w.KickPitch * 0.5f, 0f) * (0.5f * q);
            kickPos = Vector3.ClampMagnitude(kickPos, 0.08f);
            kickRot.x = Mathf.Max(kickRot.x, -6f);
            // 튀는 몫 (스프링): 총열 축 뒤로 크게 · 들림은 작게 · 옆·비틀림은 발마다 다르게
            springPosV += (back * 1.15f + new Vector3(Random.Range(-0.12f, 0.12f), 0.08f, 0f) * w.KickBack) * SpringKick;
            springRotV += new Vector3(-w.KickPitch * 0.35f, Random.Range(-0.4f, 0.4f) * w.KickPitch, Random.Range(-0.7f, 0.7f) * w.KickPitch) * (SpringKick * q);
            shoveV += w.KickBack * ShoveKick * q;
            // v044 화면이 들리고 확대되는 몫은 설정 배율 (기본 30%, 멀미 방지). 총 모델 반동·몸 밀림은 그대로
            float cm = GameSettings.RecoilMul * (1f - 0.35f * Aim01) * q;   // v144 조준하면 화면이 덜 튐
            punch = Mathf.Min(punch + w.Punch * 0.55f * cm, 4f);
            punchYaw = Mathf.Clamp(punchYaw + Random.Range(-0.35f, 0.35f) * w.Punch * cm, -2f, 2f);
            fovKick = Mathf.Min(fovKick + w.KickBack * 30f * cm, 3f);
            if (w.Kind == WeaponKind.Rail) { shoveV += w.KickBack * ShoveKick * 0.8f; fovKick = Mathf.Min(fovKick + 2f * cm, 5f); }   // 레일건: 한 번 더 크게
        }

        private static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        // c를 가운데로 ±w 동안 0 → 1 → 0
        private static float Bump(float r, float c, float w)
        {
            float b = 1f - Mathf.Abs(r - c) / w;
            return b > 0f ? b * b * (3f - 2f * b) : 0f;
        }

        private void AnimateWeapon(float dt)
        {
            if (player == null || fpAnim == null) return;
            kickPos = Vector3.Lerp(kickPos, Vector3.zero, 1f - Mathf.Exp(-16f * dt));
            kickRot = Vector3.Lerp(kickRot, Vector3.zero, 1f - Mathf.Exp(-12f * dt));
            float sdt = Mathf.Min(dt, 1f / 30f) * 0.5f;
            for (int s = 0; s < 2; s++)   // 반 걸음씩 두 번 (프레임이 늘어져도 안정)
            {
                springPosV += (-SpringK * springPos - SpringC * springPosV) * sdt;
                springRotV += (-SpringK * springRot - SpringC * springRotV) * sdt;
                springPos += springPosV * sdt;
                springRot += springRotV * sdt;
            }
            springPos = Vector3.ClampMagnitude(springPos, 0.12f);   // v041 뒤로 많이 밀려도 총 뒤쪽이 카메라를 뚫지 않게
            springRot = Vector3.ClampMagnitude(springRot, 20f);
            Vector2 sw = Vector2.ClampMagnitude(-mouseDelta * 0.0004f, 0.025f);
            sway = Vector2.Lerp(sway, sw, 1f - Mathf.Exp(-10f * dt));
            float spd = Mathf.Clamp01(player.Speed / 6f);
            bobT += dt * (1.6f + 6f * spd);
            switchT = Mathf.Min(1f, switchT + dt / (0.28f * Mathf.Clamp(player.SwitchDelay / 0.25f, 0.4f, 1f)));   // v042 플레어는 0.15초
            float raise = 1f - Ease(switchT);

            // v144 우클릭 조준: 총을 눈앞 가운데로 (윗면이 조준점 바로 아래) · 크게 확대하는 총은 아래로 내려 시야를 비움 · 흔들림·출렁임은 줄임
            float ads = Mode == View.Fp && fpCur != null ? Ease(zoom01) : 0f, still = 1f - 0.75f * ads, adsC = 0f;
            Vector3 hold = HoldPos;
            if (ads > 0f)
            {
                WeaponDef aw = WeaponDefs.All[aimIdx];
                Vector3 to = HoldPos;
                if (aw.AimCenter)
                {
                    adsC = ads;
                    if (fpCur.HasSight)   // v145 조준기 창 가운데 = 화면 가운데 · 창이 화면 높이의 4분의 1쯤 되는 거리
                    {
                        float eye = fpCur.EyeDist > 0f ? fpCur.EyeDist : Mathf.Clamp(fpCur.SightHalf / (fpCur.SightFill * Mathf.Tan(GameSettings.FpFov * AimZoom * 0.5f * Mathf.Deg2Rad)), fpCur.EyeMin, 0.2f);
                        to = new Vector3(fpCur.Grip.x - fpCur.Sight.x, fpCur.Grip.y - fpCur.Sight.y, eye - (fpCur.Sight.z - fpCur.Grip.z)) - fpCur.HoldOff;   // HoldOff는 아래에서 더해짐
                    }
                    else to = new Vector3(fpCur.Grip.x - fpCur.Sight.x, fpCur.Grip.y - fpCur.Sight.y - AimGap, HoldPos.z + 0.04f) - new Vector3(fpCur.HoldOff.x, fpCur.HoldOff.y, 0f);
                }
                hold = Vector3.Lerp(HoldPos, to, ads);
            }
            if (fpCur != null) fpCur.GlassAlpha(0.16f * (1f - ads));
            if (fpCur != null && fpCur.Pop != null)   // v212 경쟁 기업의 팝업 조준기: 평소엔 앞으로 접혀 있다가 조준하면 튕기듯 일어섬
            {
                float up = Mathf.Clamp01(ads * 1.6f), over = Mathf.Sin(up * Mathf.PI) * 9f * (ads > popWas ? 1f : 0f);
                popWas = ads;
                fpCur.Pop.localRotation = Quaternion.Euler(Mathf.Lerp(86f, 0f, Ease(up)) - over, 0f, 0f);
            }
            float kz = 1f - 0.65f * adsC, kr = 1f - 0.8f * adsC;   // v145 조준 중엔 총이 덜 돌아 창이 조준점에서 안 벗어남
            Vector3 pos = hold + (kickPos + springPos) * kz + new Vector3(sway.x, sway.y, 0f) * still
                + new Vector3(Mathf.Sin(bobT) * 0.006f * spd, -Mathf.Abs(Mathf.Cos(bobT)) * 0.005f * spd + Mathf.Sin(Time.time * 1.3f) * 0.0012f, 0f) * still
                + new Vector3(0.02f, -0.12f, -0.03f) * raise;
            Vector3 eul = (kickRot + new Vector3(springRot.x, springRot.y, 0f)) * kr + new Vector3(-sway.y * 60f, sway.x * 60f, 0f) * still + new Vector3(25f, 0f, 0f) * raise;
            float roll = springRot.z * kr;

            // v229 재장전 · 볼트 · 살펴보기 = GunMoves (사용자 12-26: 총 옆면이 보이게 들어서 · 절도 있게). P-12만 예전 동작 그대로
            float r = player.Reloading ? player.Reload01 : -1f;
            VmStyle style = fpCur != null ? fpCur.Style : VmStyle.Mag;
            if (fpCur != null) pos += fpCur.HoldOff;
            Vector3 mp = fpCur != null ? fpCur.MagRest : Vector3.zero;
            Quaternion mr = Quaternion.identity;
            bool show = true, oldWay = fpCur != null && fpCur.Spec.Act == GunAct.Old;
            Vector3 handMag = mp;
            float handW = 0f, boltHold = 0f, drumSpin = 0f, glowBoost = 0f, absHold = 0f;
            if (r >= 0f && oldWay)
            {
                // P-12 플라즈마 (사용자: 그대로 둘 것): 개머리 밑 셀이 보이게 앞으로 내밀어 크게 돌림 → 셀이 증기를 뿜으며 떠감 → 새 셀 → 철컥 → 차례로 밝아짐
                float tilt = Ease(r / 0.14f) * (1f - Ease((r - 0.84f) / 0.16f));
                Vector3 down = fpCur.MagDown;
                eul += new Vector3(-10f, -34f, 0f) * tilt; roll -= 38f * tilt; pos += new Vector3(-0.07f, 0.035f, 0.17f) * tilt;
                if (r >= 0.15f && r < 0.24f) mp += down * (0.07f * Ease((r - 0.15f) / 0.09f));
                else if (r >= 0.24f && r < 0.44f) show = false;
                else if (r >= 0.44f && r < 0.66f) mp += down * (0.2f * (1f - Ease((r - 0.44f) / 0.2f)));
                handMag = show ? mp : fpCur.MagRest + down * 0.3f;
                handMag += new Vector3(-0.03f, -0.02f, 0f);
                handW = Ease((r - 0.08f) / 0.1f) * (1f - Ease((r - 0.72f) / 0.1f));
                glowBoost = Bump(r, 0.78f, 0.08f) * 4f;
                if (Cross(r, 0.15f)) Jolt(new Vector3(0f, 0.1f, 0.1f), new Vector3(-20f, 0f, 20f));
                if (Cross(r, 0.24f)) DropMag(down * 0.9f + new Vector3(0f, 0f, -0.6f), true);
                if (Cross(r, 0.66f)) { Jolt(new Vector3(0f, 0.15f, 0.35f), new Vector3(-40f, -10f, 30f)); punch += 0.4f; }
            }
            GunPose g = MoveNow(dt, r, oldWay);
            if (gpAct != 0 || gpMix < 1f)
            {
                if (g.Abs > 0f)
                {
                    absHold = Mathf.Clamp01(g.Abs);
                    pos = Vector3.LerpUnclamped(pos, g.P, g.Abs); eul = Vector3.LerpUnclamped(eul, g.E, g.Abs); roll = Mathf.LerpUnclamped(roll, g.Roll, g.Abs);
                }
                else { pos += g.P; eul += g.E; roll += g.Roll; }
                mp += g.MagO;
                mr = Quaternion.Euler(g.MagE);
                show = !g.MagHide;
                boltHold = g.Bolt; drumSpin = g.Spin; glowBoost = g.Glow;
            }
            // 절단기 과열: 전극을 위로 들어 식힘 (김이 남)
            ventT = Mathf.Lerp(ventT, fpCur != null && style == VmStyle.None && player.Overheated ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
            eul += new Vector3(-18f, -10f, 0f) * ventT;
            roll += 14f * ventT;
            pos += new Vector3(-0.01f, 0.015f, -0.02f) * ventT;
            // v041 레일건 차지: 총을 몸 쪽으로 끌어당기며 총구를 살짝 낮춰 힘을 모음 → 찰수록 떨림이 커지고 가득 차면 잘게 진동
            float rch = player.Weapon.Kind == WeaponKind.Rail && dt > 0f ? player.Charge01 : 0f;
            if (rch > 0f)
            {
                float e = Ease(rch) * (1f - 0.9f * adsC);
                pos += new Vector3(-0.004f, -0.006f, -0.025f) * e;
                eul += new Vector3(1.5f, 0f, 0f) * e;
                roll -= 4f * e;
                float sh = rch >= 1f ? 0.0022f : 0.0012f * e * e;
                pos += new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * sh;
                eul += new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * (sh * 250f);
                RailChargeFx(rch);
            }
            // v201 왼손을 뻗는 동안 총은 오른손으로 쥔 채 내리고 조금 눕힘
            reach01 = Mathf.MoveTowards(reach01, player.Reaching ? 1f : 0f, dt / 0.17f);
            float rh = Ease(reach01);
            pos += new Vector3(0.035f, -0.055f, -0.02f) * rh;
            eul += new Vector3(16f, 12f, 0f) * rh;
            roll -= 10f * rh;
            prevReload = r;
            Quaternion hr = Quaternion.Euler(eul) * Quaternion.Slerp(HoldRot, Quaternion.identity, Mathf.Max(adsC, absHold)) * Quaternion.Euler(0f, 0f, roll);
            if (gpMix < 1f)   // 끊긴 동작에서 넘어오는 동안
            {
                float mk = GunMoves.Cut(gpMix);
                pos = Vector3.Lerp(mixPos, pos, mk);
                hr = Quaternion.Slerp(mixRot, hr, mk);
            }
            fpAnim.localPosition = pos;
            fpAnim.localRotation = hr;
            if (fpCur != null && fpCur.Pop != null && g.Pop > 0f) fpCur.Pop.localRotation = Quaternion.Euler(86f * (1f - g.Pop), 0f, 0f);   // 살펴볼 때 조준기를 세워 봄

            if (fpCur == null) { arms.SetActive(false); return; }
            AnimateParts(dt, style, boltHold, glowBoost);
            if (fpCur.Knob != null) { fpCur.Knob.localPosition = new Vector3(0f, 0f, -GunMoves.BoltTravel * g.Bolt); }   // v234 장전손잡이는 노리쇠와 같이 앞뒤로만
            Transform mg = fpCur.Mag;
            if (mg != null)
            {
                mg.localPosition = mp;
                mg.localRotation = style == VmStyle.Drum ? mr * Quaternion.Euler(0f, 0f, drumAngle + drumSpin) : mr;
                if (mg.gameObject.activeSelf != show) mg.gameObject.SetActive(show);
            }
            PoseArms(handW, handMag, g, absHold);
        }

        // ── v229 총 동작 ──
        // 지금 할 동작의 자세 + 박자마다 충격 (소리는 TetherPlayer가 같은 박자표로)
        private GunPose MoveNow(float dt, float r, bool oldWay)
        {
            GunPose g = default;
            int act = 0;
            float t = -1f;
            GunBeat[] beats = null;
            if (fpCur != null && !oldWay && r >= 0f && fpCur.Spec.Act != GunAct.None) { act = 1; t = r; g = GunMoves.Reload(fpCur.Spec, r, player.ReloadTime); beats = GunMoves.Beats(fpCur.Spec.Act); }
            else if (fpCur != null && r < 0f && player.BoltT >= 0f && fpCur.Knob != null) { act = 2; t = player.BoltT / player.BoltK; g = GunMoves.BoltCycle(player.BoltT, player.BoltK); beats = GunMoves.Cycle; }
            else if (fpCur != null && r < 0f && player.InspectT >= 0f) { act = 3; t = player.InspectT; g = GunMoves.Inspect(fpCur.Spec, t); beats = GunMoves.InspectBeats(fpCur.Spec.Act); }
            if (act == 0 && gpAct == 1 && gpT > 0.9f && fpCur != null)   // v233 재장전은 끝났고 자세만 마저 돌아옴
            {
                gpTail += dt * (Time.time - lastFireTime < 0.2f || zoom01 > 0.05f ? 2.4f : 1f);
                if (gpTail < GunMoves.Tail) { act = 1; t = 1f + gpTail / Mathf.Max(0.1f, player.ReloadTime); g = GunMoves.Reload(fpCur.Spec, t, player.ReloadTime); }
            }
            else gpTail = 0f;
            if (act != gpAct || act == 1 && t < gpT - 0.3f)   // 뒤쪽 = 돌아오는 사이에 다시 재장전
            {
                if (gp.Abs > 0.02f || gp.P.sqrMagnitude > 1e-5f || Mathf.Abs(gp.Roll) > 1f) { gpFrom = gp; mixPos = fpAnim.localPosition; mixRot = fpAnim.localRotation; gpMix = 0f; }
                gpAct = act;
                gpT = -1f;
            }
            if (gpMix < 1f) gpMix = Mathf.Min(1f, gpMix + dt / 0.13f);
            if (beats != null)
                foreach (GunBeat b in beats) if (gpT < b.T && t >= b.T) CueFx(b.C, act);
            if (fpCur != null && fpCur.Knob != null && act != 3 && g.Bolt >= 0.8f && gp.Bolt < 0.8f) EjectBig();   // 랜서: 장전손잡이가 거의 다 당겨졌을 때 탄피가 튐
            bool was = gp.MagHide;
            gpT = t;
            gp = g;
            if (act == 1 && g.MagHide && !was)
                DropMag(fpCur.Spec.Act == GunAct.Pod ? new Vector3(-0.8f, -1.1f, 0.15f) : fpCur.MagDown * 0.75f + new Vector3(-1.25f, 0f, fpCur.Spec.Act == GunAct.Cell ? -0.1f : 0.25f), fpCur.Spec.Act == GunAct.Cell);
            return gpMix < 1f ? GunPose.Lerp(gpFrom, g, GunMoves.Cut(gpMix)) : g;
        }

        // 박자마다: 스프링에 짧은 충격 (툭 · 철컥 · 쾅) · 탄피 · 김
        private void CueFx(GunCue c, int act)
        {
            bool pod = fpCur.Spec.Act == GunAct.Pod, live = act == 1 && !pod;   // v234 닿는 순간만 살림 (살보는 v233 그대로)
            float k = act == 3 ? 0.55f : act == 1 ? (pod ? 0.5f : 0.65f) : 0.8f;
            bool sniper = fpCur.Spec.Act == GunAct.Sniper;
            float cam = GameSettings.RecoilMul;
            switch (c)
            {
                case GunCue.Grab: Jolt(new Vector3(0.02f, 0.05f, 0f) * k, new Vector3(-6f, 3f, 6f) * k); break;
                case GunCue.Touch: Jolt(new Vector3(0f, 0.06f, 0f) * k, new Vector3(-8f, 0f, 6f) * k); break;
                case GunCue.Out: Jolt(new Vector3(0f, -0.1f, 0f) * k, new Vector3(10f, 0f, -16f) * k); if (live) punch -= 0.16f * cam; break;
                case GunCue.In: Jolt(new Vector3(0f, 0.24f, 0.04f) * k, new Vector3(-34f, 6f, 24f) * k); if (act == 1) punch += (pod ? 0.22f : 0.38f) * cam; if (live) SeatFx(); break;
                case GunCue.Push: Jolt(new Vector3(0.12f, 0f, 0.05f) * k, new Vector3(0f, 22f, -12f) * k); break;
                case GunCue.Slap: Jolt(new Vector3(0.22f, 0.02f, 0.04f) * k, new Vector3(-8f, 34f, -26f) * k); if (live) { punchYaw += 0.2f * cam; ChamberFx(); } break;
                case GunCue.Open: Jolt(new Vector3(-0.12f, 0.04f, 0f) * k, new Vector3(0f, -20f, -34f) * k); break;
                case GunCue.Dump: Jolt(new Vector3(0f, -0.16f, 0f) * k, new Vector3(20f, 0f, 0f) * k); if (act == 1) DumpShells(fpCur.Spec.Act == GunAct.Wheel ? 6 : 8); break;
                case GunCue.Close: Jolt(new Vector3(0.22f, 0.14f, 0f) * k, new Vector3(-26f, 22f, 60f) * k); if (act == 1) punch += 0.18f * cam; if (live) punchYaw += 0.18f * cam; break;
                case GunCue.Pull:
                    if (!sniper) Jolt(new Vector3(0f, 0f, -0.16f) * k, new Vector3(-16f, 0f, 0f) * k);
                    break;
                case GunCue.Release:
                    if (sniper) { if (act != 3) punch -= 0.45f * cam; }   // 노리쇠가 앞에 박힘 → 시선도 앞으로 툭
                    else { Jolt(new Vector3(0f, 0.04f, 0.3f) * k, new Vector3(24f, -8f, -18f) * k); if (live) { punch -= 0.2f * cam; ChamberFx(); } }
                    break;
                case GunCue.Charge: glowFlash = Mathf.Max(glowFlash, 0.6f); Jolt(new Vector3(0f, 0.05f, 0f) * k, new Vector3(-8f, 0f, 8f) * k); break;
            }
        }

        // v234 탄창이 박히는 순간: 탄창 입구 양옆으로 먼지 조금 (에너지 총은 그 색 불티)
        private void SeatFx()
        {
            if (fpCur.Mag == null) return;
            Transform gt = fpCur.Root.transform;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero, at = gt.TransformPoint(fpCur.Spec.Mag - fpCur.Spec.Down * 0.01f);
            WeaponDef w = player.Weapon;
            bool energy = fpCur.Spec.Act == GunAct.Cell || w.Kind == WeaponKind.Arc || w.Code == "WP28" || w.Code == "WP13";
            Color c = energy ? w.Tracer : new Color(1f, 0.74f, 0.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                DotFx.Smoke(at + gt.right * (0.03f * s), pv + gt.right * (s * Random.Range(0.25f, 0.4f)) + gt.up * 0.05f, Random.Range(0.035f, 0.05f), new Color(0.72f, 0.73f, 0.75f, 0.5f), 0.7f, Random.Range(0.28f, 0.42f));
                DotFx.Spark(at + gt.right * (0.034f * s), gt.right * s, energy ? 0.05f : 0.035f, c, energy ? 3 : 1);
            }
        }
        // v234 노리쇠가 닫히는 순간: 약실에서 김이 폭 새어 나옴
        private void ChamberFx()
        {
            Transform gt = fpCur.Root.transform;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero, at = gt.TransformPoint(fpCur.Eject), rt = gt.right;
            for (int i = 0; i < 2; i++)
                DotFx.Smoke(at + rt * (0.01f + 0.015f * i), pv + rt * Random.Range(0.3f, 0.55f) + fpRoot.up * Random.Range(0.1f, 0.25f), Random.Range(0.035f, 0.055f), new Color(0.8f, 0.81f, 0.82f, 0.5f), 0.7f, Random.Range(0.3f, 0.45f));
            DotFx.Spark(at + rt * 0.01f, rt, 0.04f, new Color(1f, 0.74f, 0.4f), 2);
        }

        // v225 랜서: 장전손잡이를 당기는 순간 손가락만 한 탄피가 튀어나오고 약실에서 김
        private void EjectBig()
        {
            Transform gt = fpCur.Root.transform;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero, at = gt.TransformPoint(fpCur.Eject), rt = gt.right;
            CasingFx.Spawn(CasingFx.Kind.Rifle, at + rt * 0.02f, rt * Random.Range(1.5f, 1.9f) + fpRoot.up * Random.Range(0.7f, 1f) - fpRoot.forward * 0.25f + pv, 0.085f);
            for (int i = 0; i < 3; i++)
                DotFx.Smoke(at + rt * (0.015f + 0.02f * i), pv + rt * Random.Range(0.25f, 0.5f) + fpRoot.up * Random.Range(0.15f, 0.35f), Random.Range(0.05f, 0.085f), new Color(0.78f, 0.79f, 0.8f, 0.55f), 0.7f, Random.Range(0.45f, 0.75f));
            DotFx.Spark(at + rt * 0.01f, rt, 0.06f, new Color(1f, 0.72f, 0.35f), 2);
        }

        // ── v039 재장전·부품 도우미 ──
        private bool Cross(float r, float c) => prevReload < c && r >= c;

        private void Jolt(Vector3 posV, Vector3 rotV)
        {
            springPosV += posV * JoltMul;
            springRotV += rotV * JoltMul;
        }

        // 빈 탄창·셀: 지금 자리에서 떼어 내 무중력으로 떠나보냄 (손에 든 것은 잠깐 숨김)
        private void DropMag(Vector3 localVel, bool steam)
        {
            if (fpCur == null || fpCur.Mag == null) return;
            Transform gt = fpCur.Root.transform;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero;
            Vector3 v = gt.TransformDirection(localVel) + pv;
            DriftFx.Spawn(fpCur.Mag, v, fpCur.Spec.Act == GunAct.Pod || fpCur.Spec.Act == GunAct.Old ? Random.onUnitSphere * Random.Range(90f, 220f) : gt.forward * Random.Range(380f, 520f) + Random.onUnitSphere * 120f, 3f);   // v234 탄창은 손목으로 휙 던져 빙글 돎
            if (steam)
                for (int i = 0; i < 4; i++)
                    GrayboxFx.Puff(fpCur.Mag.position, pv + Random.insideUnitSphere * 0.4f + v * 0.3f, Random.Range(0.06f, 0.1f), new Color(0.85f, 0.95f, 1f, 0.6f), Random.Range(0.5f, 0.9f));
        }

        // 회전 산탄총: 드럼에서 빈 탄피를 쏟음
        private void DumpShells(int n)
        {
            if (fpCur == null || fpCur.Mag == null) return;
            Transform gt = fpCur.Root.transform;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 at = fpCur.Mag.TransformPoint(new Vector3(Mathf.Cos(a) * 0.025f, Mathf.Sin(a) * 0.025f, 0.03f));
                Vector3 v = gt.TransformDirection(new Vector3(-0.3f, -0.4f, -1.4f) + Random.insideUnitSphere * 0.35f) + pv;
                CasingFx.Spawn(CasingFx.Kind.Shotgun, at, v, 0.06f);
            }
        }

        // 노리쇠·슬라이드 · 드럼 회전 · 회전 척 · 발광 (레일건 차지 · 마커 LED · 절단기 전극 열)
        private void AnimateParts(float dt, VmStyle style, float boltHold, float glowBoost)
        {
            WeaponDef w = player.Weapon;
            boltKick = Mathf.Lerp(boltKick, 0f, 1f - Mathf.Exp(-22f * dt));
            glowFlash = Mathf.Lerp(glowFlash, 0f, 1f - Mathf.Exp(-6f * dt));
            drumAngle = Mathf.Lerp(drumAngle, drumTarget, 1f - Mathf.Exp(-28f * dt));
            pumpT += dt;
            if (fpCur.Bolt != null)
            {
                bool heavy = fpCur.Knob != null;   // 랜서: 쏠 때는 안 움직이고 손으로 당김
                float travel = heavy ? GunMoves.BoltTravel : style == VmStyle.Pistol ? 0.018f : style == VmStyle.Rock ? 0.035f : style == VmStyle.Drum ? 0.055f : 0.022f;
                bool empty = w.Mag > 0 && player.Ammo(player.WeaponIndex) <= 0 && !player.Reloading;   // 다 쏘면 뒤로 젖혀진 채
                float kick = heavy ? 0f : boltKick;
                if (style == VmStyle.Drum)   // v057 펌프: 쏘고 잠깐 뒤 → 뒤로 당김 → 앞으로 밀어 넣음 (다 쏘면 뒤에 걸림)
                    kick = pumpT < 0.05f ? 0f : pumpT < 0.17f ? Ease((pumpT - 0.05f) / 0.12f) : pumpT < 0.31f ? 1f - Ease((pumpT - 0.17f) / 0.14f) : 0f;
                float b = Mathf.Max(kick, boltHold, empty && (style == VmStyle.Pistol || style == VmStyle.Drum) ? 1f : 0f);
                fpCur.Bolt.localPosition = new Vector3(0f, 0f, -travel * b);
            }
            bool firing = Time.time - lastFireTime < 0.25f;
            if (fpCur.Spin != null)
            {
                float target = w.Kind == WeaponKind.Cutter && (firing || gpAct == 3 && gpT > 2.7f && gpT < 3.35f) ? 1080f : 0f;   // v230 살펴볼 때 척을 한번 돌려 봄
                spinSpeed = Mathf.Lerp(spinSpeed, target, 1f - Mathf.Exp(-(target > spinSpeed ? 8f : 2.5f) * dt));
                spinAngle = (spinAngle + spinSpeed * dt) % 360f;
                fpCur.Spin.localRotation = Quaternion.Euler(0f, 0f, spinAngle);
            }
            if (fpCur.Heat.Count > 0)
            {
                WeaponDef cutter = WeaponDefs.Cutter;
                float heat = 1f - Mathf.Clamp01(player.Gauge / Mathf.Max(1f, cutter.Gauge));
                float k = Mathf.Pow(heat, 1.4f) * 2.4f + (firing ? 0.35f : 0f);
                if (player.Overheated) k = 2.2f + Mathf.Sin(Time.time * 30f) * 0.6f;
                foreach (Emitter e in fpCur.Heat) e.Set(e.Base * k);
            }
            if (fpCur.Glow.Count > 0)
            {
                float k = 1f + glowFlash * 2f + glowBoost;
                if (w.Kind == WeaponKind.Rail)
                {
                    float ch = player.Charge01;
                    k = 0.35f + ch * 2.6f + (ch >= 1f ? Mathf.Sin(Time.time * 50f) * 0.4f : 0f) + glowFlash * 3f + glowBoost;
                }
                bool alarm = w.Kind == WeaponKind.Cutter && player.Overheated;   // 과열: 상태등 붉게 깜빡
                Color red = new Color(2f, 0.2f, 0.15f) * (Mathf.Sin(Time.time * 12f) > 0f ? 1f : 0.3f);
                foreach (Emitter e in fpCur.Glow) e.Set(alarm ? red : e.Base * k);
            }
            // 절단기: 쓰는 동안 세 전극 끝 사이로 불꽃이 튐 (수리 중이면 초록)
            if (w.Kind == WeaponKind.Cutter && firing && !player.Overheated && Time.time >= nextArc)
            {
                nextArc = Time.time + 0.05f;
                Color ac = Time.time - player.LastRepairShotTime < 0.3f ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.6f, 0.25f);
                Vector3 c = fpTip.position, upv = fpRoot.up * 0.012f;
                Vector3 a = c + Quaternion.AngleAxis(spinAngle, fpTip.forward) * upv;
                Vector3 b = c + Quaternion.AngleAxis(spinAngle + 120f, fpTip.forward) * upv;
                GrayboxFx.Zap(a, b, ac, 0.003f, 0.05f);
                if (Random.value < 0.5f) GrayboxFx.Zap(b, c + Quaternion.AngleAxis(spinAngle + 240f, fpTip.forward) * upv, ac, 0.003f, 0.05f);
            }
            // 절단기 과열: 전극에서 김
            if (w.Kind == WeaponKind.Cutter && player.Overheated && Time.time >= nextSteam)
            {
                nextSteam = Time.time + 0.12f;
                Vector3 pv = player != null ? player.Velocity : Vector3.zero;
                GrayboxFx.Puff(fpTip.position, pv + fpTip.forward * 0.3f + Random.insideUnitSphere * 0.15f + fpRoot.up * 0.2f, Random.Range(0.03f, 0.06f), new Color(0.9f, 0.9f, 0.95f, 0.5f), Random.Range(0.4f, 0.7f));
            }
        }

        // v038 1인칭 팔: 오른손은 손잡이, 왼손은 앞 손잡이(모델이 정함)·총열 덮개 밑·권총은 손잡이 밑을 감쌈. 재장전 땐 왼손이 탄창·드럼·셀을 잡고 따라감
        private void PoseArms(float handW, Vector3 handMag, in GunPose g, float abs)
        {
            Transform gt = fpCur.Root.transform;
            arms.SetActive(fpCur.Root.activeInHierarchy);
            Vector3 up = fpRoot.up;
            Vector3 left = Vector3.Lerp(fpCur.Spec.Hand, handMag, handW);
            left = Vector3.Lerp(left, g.L, g.LW);
            // 오른손: 손잡이 · 장전손잡이(손끝으로) · 살펴볼 때는 팔이 아래에서 올라와 총을 안 가림
            Vector3 right = fpCur.Grip + HandROff + new Vector3(0.012f * abs * (g.E.y < 0f ? 1f : 0f), 0f, 0f);
            right = Vector3.Lerp(right, g.R, g.RW);
            float ab = abs * (1f - g.RW);
            Vector3 rh = gt.TransformPoint(right), rl = fpRoot.InverseTransformPoint(rh);
            Vector3 re = fpRoot.TransformPoint(Vector3.Lerp(Vector3.Lerp(ElbowR, new Vector3(0.3f, -0.72f, rl.z + 0.02f), abs), ElbowRack, g.RW));
            if (g.RW > 0f) rh -= (rh - re).normalized * (0.07f * g.RW);
            arms.Pose(0, rh, re, (up * (1f - ab) - fpRoot.forward * ab).normalized);
            Vector3 lh = Vector3.Lerp(gt.TransformPoint(left), fpRoot.TransformPoint(g.LV), g.LVW), le = fpRoot.TransformPoint(ElbowL);
            if (g.Tip > 0f) lh -= (lh - le).normalized * (0.055f * g.Tip);
            if (reach01 > 0f)   // v201 왼손: 화면 왼쪽 아래 어깨에서 그 자리로 곧게 · 잡고 당기는 작은 움직임
            {
                float e = Ease(reach01);
                Vector3 p = fpRoot.InverseTransformPoint(player.ReachAim);
                Vector3 d = p.normalized * Mathf.Min(p.magnitude, 0.75f) + new Vector3(-0.1f, -0.09f, 0f) - ShoulderFp;   // 조준점 바로 왼쪽 아래를 짚음 (가리지 않게)
                d.z = Mathf.Max(d.z, 0.35f * d.magnitude);   // 어깨 뒤로는 안 꺾임
                float len = Mathf.Min(Mathf.Max(0.3f, d.magnitude - 0.04f), 0.6f) - 0.035f * (0.5f + 0.5f * Mathf.Sin(Time.time * 8.5f));
                lh = Vector3.Lerp(lh, fpRoot.TransformPoint(ShoulderFp + d.normalized * len), e);
                le = Vector3.Lerp(le, fpRoot.TransformPoint(ShoulderFp), e);
            }
            arms.Pose(1, lh, le, up);
        }

        // ── v024 1인칭 사격 이펙트: 총구 화염·연기 (총구를 따라감) · 탄피 (배출구에서 오른쪽으로) · 예광탄(총구에서 시작) ──
        public void FireFx(WeaponDef w)
        {
            if (Mode == View.Tp && w != null && w.FlashSize > 0f && player != null)   // v055 3인칭: 손끝 총구 화염만
            {
                Vector3 d3 = transform.forward;
                PixelFx.Play(w.Kind == WeaponKind.Pellets ? PixelFx.ShotgunFlash : PixelFx.MuzzleFlash, player.HandTip + d3 * 0.1f, d3, 0.5f / 22f * WeaponFx.Scale, null, 1f, 1f, w.FlashTint);
            }
            if (!FirstPerson || fpTip == null || w == null) return;
            // v039 부품: 노리쇠·슬라이드 뒤로 · 발광 번쩍 · 회전 산탄총 드럼 한 칸 (6약실)
            boltKick = w.Code == "WP09" ? 1.6f : 1f;   // v143 볼트액션은 더 오래 뒤에
            glowFlash = 1f;
            if (fpCur != null && fpCur.Style == VmStyle.Drum) { drumTarget -= 60f; pumpT = 0f; }
            Vector3 dir = fpTip.forward, tip = fpTip.position;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero;
            if (w.Kind == WeaponKind.Rail) RailFireFx(tip, dir);
            if (w.BoltAction) { LanceFx.Muzzle(tip, dir, fpTip.right, fpTip.up, fpTip, pv, Mathf.Lerp(1f, 0.3f, Aim01)); return; }   // v225 (탄피는 장전손잡이를 당길 때)
            if (DotFx.IsRed(w.FlashTint))   // v227 호넷: 총구에 붉은 빛 고리 (연기 · 탄피 없음)
            {
                DotFx.Muzzle(tip + dir * 0.01f, dir, w.FlashSize * Mathf.Lerp(1.7f, 0.9f, Aim01), w.FlashTint, fpTip);
                float rr = Mathf.Lerp(0.05f, 0.028f, Aim01) * Random.Range(0.85f, 1.2f);
                FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, tip + dir * 0.015f, Quaternion.LookRotation(dir), Vector3.one * rr * 0.5f, Vector3.one * rr * 2f, new Color(1f, 0.55f, 0.55f), new Color(1f, 0.05f, 0.1f, 0f), 0.09f)?.Ease(2f).Follow(fpTip);
                if (!FxLight.Busy && Random.value < 0.5f) FxLight.Pulse(tip + dir * 0.1f, new Color(1f, 0.12f, 0.14f), 2.2f, 5f, 0.05f);
                return;
            }
            if (w.FlashSize > 0f)
            {
                bool sg = w.Kind == WeaponKind.Pellets;
                float px = sg ? 30f : 22f;
                PixelFx.Play(sg ? PixelFx.ShotgunFlash : PixelFx.MuzzleFlash, tip + dir * 0.01f, dir, w.FlashSize / px, fpTip, 1.3f, 1f, w.FlashTint);
                if (Random.value < w.SmokeChance)
                    PixelFx.Play(sg ? PixelFx.ShotgunSmoke : PixelFx.MuzzleSmoke, tip + dir * 0.03f, dir, w.FlashSize * 0.8f / px, null, 0.8f, 0.55f, null, pv * 0.85f + dir * 0.3f);
            }
            if (w.Casing > 0)
            {
                Vector3 ej = fpCur != null && fpCur.Root != null && fpCur.Root.activeInHierarchy
                    ? fpCur.Root.transform.TransformPoint(fpCur.Eject)
                    : tip - transform.forward * 0.3f + transform.right * 0.02f;
                // v042 탄피: 작게(소총 5 → 3cm), 오른쪽 뒤 아래로 빠르게 빠져 화면에 오래 안 남게 (예전엔 오른쪽 위로 떠서 화면을 가로지름)
                Vector3 v = transform.right * Random.Range(2.0f, 2.6f) - transform.up * Random.Range(0.3f, 0.7f) - transform.forward * Random.Range(0.8f, 1.2f) + pv;
                CasingFx.Spawn(w.Casing == 2 ? CasingFx.Kind.Shotgun : CasingFx.Kind.Rifle, ej, v, w.Casing == 2 ? 0.05f : 0.03f);
            }
        }

        // v041 레일건 차지 이펙트: 총구 둘레에서 빛 조각이 빨려 들어가고 가속관을 따라 번개가 튐 (찰수록 잦게) · 가득 차면 총구 고리가 맥동
        private void RailChargeFx(float ch)
        {
            if (fpTip == null) return;
            float now = Time.time;
            Vector3 tip = fpTip.position, fwd = fpTip.forward, up = fpRoot.up, right = fpRoot.right;
            if (now >= nextRailFx)
            {
                nextRailFx = now + Mathf.Lerp(0.09f, 0.025f, ch);
                float rr = Mathf.Lerp(0.09f, 0.05f, ch), a = Random.Range(0f, Mathf.PI * 2f);
                Vector3 o = tip + (up * Mathf.Cos(a) + right * Mathf.Sin(a)) * rr + fwd * Random.Range(-0.02f, 0.06f);
                GrayboxFx.Line(o, Vector3.Lerp(o, tip, 0.55f), Color.Lerp(RailCyan, Color.white, ch * 0.5f), 0.0025f, 0.04f);
                if (Random.value < 0.3f + ch * 0.6f)
                {
                    Vector3 z0 = tip - fwd * Random.Range(0.02f, 0.25f) + Random.insideUnitSphere * 0.012f;
                    GrayboxFx.Zap(z0, z0 - fwd * Random.Range(0.04f, 0.1f) + Random.insideUnitSphere * 0.015f, RailCyan, 0.002f, 0.04f);
                }
            }
            if (ch >= 1f && now >= nextRailRing)
            {
                nextRailRing = now + 0.12f;
                GrayboxFx.Ring(tip + fwd * 0.01f, fwd, 0.022f + Mathf.PingPong(now * 0.3f, 0.012f), RailCyan, 0.0025f, 0.08f);
            }
        }

        // v041 레일건 발사: 총구 충격파(별빛 고리) · 겹 고리가 앞으로 차례로 · 가속관 발광 크게 번쩍
        //  v042 총구 앞 번개 가지(꺾인 선) → 총열과 나란히 곧게 뻗는 플라즈마 줄기 몇 가닥
        private void RailFireFx(Vector3 tip, Vector3 dir)
        {
            Color hot = Color.Lerp(RailCyan, Color.white, 0.5f);
            DotFx.Flash(tip + dir * 0.03f, 0.055f, RailCyan, fpTip);
            DotFx.Muzzle(tip + dir * 0.02f, dir, 0.3f, RailCyan, fpTip);   // v157 앞으로 뻗는 청백 화염
            for (int i = 0; i < 3; i++)
                GrayboxFx.Ring(tip + dir * (0.03f + i * 0.06f), dir, 0.02f + i * 0.02f, hot, 0.003f, 0.05f + i * 0.03f);
            Vector3 up = fpRoot.up, right = fpRoot.right;
            for (int i = 0; i < 4; i++)
            {
                float a = (i + Random.value * 0.5f) * Mathf.PI * 0.5f;
                Vector3 a0 = tip + (up * Mathf.Cos(a) + right * Mathf.Sin(a)) * 0.012f + dir * 0.02f;
                GrayboxFx.Line(a0, a0 + dir * Random.Range(0.25f, 0.45f), RailCyan, 0.0025f, 0.06f);
            }
            glowFlash = 1.6f;
        }

        // v157 손에 든 총의 탄: 대형 포탑과 같은 날아가는 예광탄 (예전 = 총구에서 맞은 곳까지 한 번에 그은 선 → 레이저처럼 보였음)
        public void Bullet(Vector3 end, Color c, bool bright, float k = 1f)
        {
            Vector3 from = FirstPerson && fpTip != null ? fpTip.position : GunTip;
            DotFx.Pal p = DotFx.Of(c);
            if (DotFx.IsRed(c))   // v227 호넷: 실탄 줄기가 아니라 짧고 굵은 빛 토막 — 흰 분홍 심 + 진홍 겉빛
            {
                var sp = new TracerFx.Spec { From = from, To = end, Bright = true, Fp = true, K = k, KP = 0.7f };
                TracerFx.Fire(sp, 300f, 4.2f, 0.17f, p.Mid, p.Mid);
                TracerFx.Fire(sp, 300f, 3.4f, 0.07f, p.Hot, p.Mid);
                return;
            }
            TracerFx.Fire(new TracerFx.Spec { From = from, To = end, Bright = bright, Fp = true, K = k, KP = 0.55f }, 620f, (bright ? 11f : 7f) * k, (bright ? 0.075f : 0.05f) * k, Color.Lerp(p.Hot, Color.white, 0.4f), p.Mid);
        }

        // 탄도 선: 1인칭은 총구에 붙어서 시작 (가늘게 시작해 끝으로 굵어짐), 전술 뷰는 예전 선
        public void Tracer(Vector3 end, Color c, float startWidth, float endWidth, float life)
        {
            if (FirstPerson && fpTip != null) FpTracer.Spawn(fpTip, end, c, startWidth, endWidth, life);
            else GrayboxFx.Line(GunTip, end, c, endWidth, life);
        }

        // v055 시점 바꾸기 (가림막 가운데 또는 부드러운 이동 시작). 플레이어 몸·커서·1인칭 총·사수 포탑을 맞춤
        private void SetMode(View v, bool blend)
        {
            View old = Mode;
            int lr = linkReq;   // v109 지휘 링크
            linkReq = 0;
            if (v == old) return;
            if (v == View.Gun && (MannedTurret.Active == null || !MannedTurret.Active.Live || MannedTurret.Active.RemoteBy >= 0)) return;
            if (v == View.Pilot && (HangarModule.Piloted == null || HangarModule.Piloted.Ship == null)) return;   // v061
            blendFromPos = transform.position;
            blendFromRot = transform.rotation;
            blendFromFov = cam.fieldOfView;
            blendT = blend ? 0f : 1f;   // v044 즉시 전환이면 이동 없이 바로
            Sfx.Play("ui.view");   // v052
            Mode = v;
            // v109 지휘 링크: 시작 = 돌아갈 시점 기억 · 끝 = 풀림. 그 밖의 길로 탑승 콘솔을 떠나면 링크도 풀림
            LinkSwitch = lr != 0;
            if (lr == 1 && v == View.Board) { Linked = true; LinkFrom = old; }
            else if (Linked && v != View.Board) Linked = false;
            if (v == View.Fp || v == View.Tp)
            {
                if (LastEva != v) PlayerPrefs.SetInt("pn.evaview", v == View.Tp ? 1 : 0);
                LastEva = v;
            }
            if (player != null) player.OnViewChanged(old, v);   // 몸 옮기기 (탑승 → 에어록 밖 · 선외 → 사령부 안) · v109 링크면 그 자리
            LinkSwitch = false;
            if (v == View.Gun)
            {
                Vector3 f = MannedTurret.Active.Pivot.forward;
                fpYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                fpPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg - 8f, -85f, MannedTurret.Active.DownLimit);
            }
            else if (v == View.Pilot)
            {
                // v061 기체 정면에서 시작 · 지난번 시점 (조종석 / 3인칭 거리)
                pilotShip = HangarModule.Piloted.Ship;
                Vector3 f = pilotShip.transform.forward;
                pilotAim = pilotShip.transform.rotation;   // v100
                pilotUp = pilotShip.transform.up;
                fpYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                fpPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);
                heroChase = Mathf.Clamp(PlayerPrefs.GetFloat("pn.herochase", 0.25f), 0f, 0.75f);
                heroZoom = heroZoomTarget = PlayerPrefs.GetInt("pn.heroview", 0) == 1 ? 1f : heroChase;
                heroCamDist = heroFov = -1f;
            }
            else if (old == View.Pilot)
            {
                // v100 조종에서 내림: 마지막 조준 방향 그대로
                Vector3 f = pilotAim * Vector3.forward;
                fpYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                fpPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);
            }
            else if (old == View.Gun) fpPitch = Mathf.Clamp(fpPitch, -85f, 85f);   // v057 포탑에서 내림: 보던 쪽 그대로
            else if (old == View.Board && lr == 2)
            {
                // v109 링크에서 돌아옴: 링크 전에 보던 방향
                fpYaw = linkYaw;
                fpPitch = linkPitch;
            }
            else if (old == View.Board)
            {
                // 에어록을 나서며 바깥을 봄
                Vector3 f = player != null ? player.EvaStartDir : transform.forward;
                fpYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                fpPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);
            }
            if (old == View.Gun && MannedTurret.Active != null)
            {
                if (MannedTurret.Active.RemoteBy < 0) { MannedTurret.Active.Manned = false; MannedTurret.Active.Trigger = false; MannedTurret.Active.Focus = MannedTurret.Active.AuxHeldA = MannedTurret.Active.AuxHeldB = false; }
                MannedTurret.Active.SetLocalHidden(false);   // v060
                MannedTurret.Active.SetCommandXray(false);
            }
            if (v == View.Gun) gunZoom = gunZoomTarget;   // v061 지난번 휠 거리 그대로
            if (old == View.Pilot && pilotShip != null) { pilotShip.SetHidden(false); pilotShip = null; }
            SetLock(v != View.Board && !GrayboxHUD.TestOpen);
            fpRoot.gameObject.SetActive(v == View.Fp);
            fpShown = -2;   // 1인칭에 들어오면 지금 무기 모델로
            ShowBody(v == View.Tp || (v == View.Board && LinkedEva));   // v109 링크 중엔 밖에 남은 몸이 보임
            tpDist = TpOffset.magnitude;
            if (v != View.Board) Pixel()?.SetHeight(fpHeight);
            zoomBand = -1;   // 탑승으로 돌아오면 거리에 맞춰 다시 정함
        }

        // 플레이어 몸 (등의 보조 AI 부품 포함)을 보이거나 숨김 — 3인칭에서만 보임
        private void ShowBody(bool on)
        {
            if (player == null) return;
            body = player.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in body) if (r != null) r.enabled = on;
        }

        private PixelRender Pixel()
        {
            if (pixel == null) pixel = GetComponent<PixelRender>();
            return pixel;
        }
    }

    // v024 1인칭 탄도 선: 시작점이 매 프레임 총구(반동·흔들림 포함)를 따라감 → 몸이 아니라 총구에서 나가 보임.
    //  총구 쪽은 가늘고 맞은 쪽으로 굵어짐 (눈앞에서 선이 두껍게 번지지 않게). 카메라 뒤에 돌도록 실행 순서를 늦춤
    //  v040 풀링: 다 쓴 선은 꺼 두었다가 다시 씀 (연사할 때마다 오브젝트를 만들지 않음)
    [DefaultExecutionOrder(500)]
    public class FpTracer : MonoBehaviour
    {
        private LineRenderer lr;
        private Transform from;
        private Vector3 end;
        private float life, max, w0, w1;
        private Color col;
        private static readonly System.Collections.Generic.Stack<FpTracer> pool = new System.Collections.Generic.Stack<FpTracer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { pool.Clear(); }

        public static void Spawn(Transform from, Vector3 end, Color c, float startWidth, float endWidth, float life)
        {
            FpTracer t = null;
            while (t == null && pool.Count > 0) t = pool.Pop();   // 장면이 바뀌어 지워진 것은 건너뜀
            if (t == null)
            {
                var go = new GameObject("FpTracer");
                t = go.AddComponent<FpTracer>();
                t.lr = go.AddComponent<LineRenderer>();
                t.lr.useWorldSpace = true;
                t.lr.positionCount = 2;
                t.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.lr.receiveShadows = false;
            }
            else t.gameObject.SetActive(true);
            t.lr.sharedMaterial = FxKit.AddLine;   // v156 대형 포탑 빛줄기와 같은 점 디더 선
            t.lr.textureMode = LineTextureMode.Stretch;
            t.col = c;
            t.from = from;
            t.end = end;
            t.w0 = startWidth;
            t.w1 = endWidth;
            t.life = t.max = Mathf.Max(0.01f, life);
            t.Apply();
        }

        void LateUpdate()
        {
            life -= Time.deltaTime;
            if (life <= 0f)
            {
                if (pool.Count >= 64) { Destroy(gameObject); return; }
                gameObject.SetActive(false);
                pool.Push(this);
                return;
            }
            Apply();
        }

        private void Apply()
        {
            Vector3 a = from != null ? from.position : end;
            lr.SetPosition(0, a);
            lr.SetPosition(1, end);
            float k = 0.5f + 0.5f * life / max;   // 사라지며 가늘어지고 점점이
            lr.startWidth = w0 * k;
            lr.endWidth = Mathf.Max(w1 * k, 1.15f * FxKit.Px(end));
            Color c = col;
            c.a = Mathf.Clamp01(col.a * Mathf.Min(1f, life / max * 1.8f));
            lr.startColor = lr.endColor = c;
        }
    }
}
