using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v054 격납고 + 주인공 기체 HERO01 (결합 상태 그대로 한 대)
    //  격납(충전) → 발진(바닥 유도등이 앞으로 흐르고 입구로 미끄러져 나감) → 호위(정거장 둘레 궤도를 기수 방향으로 날며 사거리 안 적을 쏨)
    //  → 에너지가 바닥나거나 '귀환'이면 입구 앞으로 와서 미끄러져 들어감 → 다시 충전
    //  - 에너지: 출격 60초 · 충전 20초. 자동 출격(기본 켜짐): 충전이 다 됐고 적이 150m 안에 있으면 나감
    //  - 사격: 적 먼저(없으면 트리톤 덩어리) · 초당 피해 = 격납고 Lv Stat (0.18초마다 좌우 번갈아)
    //  v060 기동 공격: 표적을 향해 돌입하며 링 앞 기관포 두 문으로 정면 사격 (기수 ±10° 안) → 35m 안으로 들어가면 옆으로 빠져나감 → 다시 돌입
    //       4초마다 링 옆 레일에서 유도 미사일 2발 · 궤도 반지름 정거장 + 70m · 46m/s (예전 위 포탑에서 사방으로 쏘던 것)
    //  - 격납고가 잔해·동력 부족이면 돌아옴, 떨어져 나가면 기체도 터짐
    //  v061 직접 조종 (탑승 출격): 정거장 뷰 격납고 D · 선외 활동에서 격납고를 겨누고 F
    //   발진 = 격납고 안에서 1.5초 준비(유도등·분사구 예열) → 1.25초 사출 (입구 밖 12m에서 약 35m/s로 손에 넘김)
    //   비행 = 선외 활동처럼: 보는 방향 기준 W·S 앞뒤 · A·D 옆 · Space·Ctrl 위아래 · 손을 떼면 제자리에 멈춤 (관성 보정)
    //          기수는 보는 쪽으로 돌고(초당 150°) 도는 쪽·옆으로 미는 쪽으로 기움 · Shift = 부스트 (게이지 3.5초, 순항 50 → 95m/s)
    //   무장 = 좌클릭 위 포탑 기관포 (조준점 쪽으로 돌며 좌우 번갈아 초당 12발 · 과열 약 6.5초) · 플레어·Tab 없음
    //   F = 자동 귀환 (오토 파일럿이 착함까지, 다시 F = 수동 조종) · 에너지 90초 · 선체는 충돌로 깎임 (격납 중 회복)
    //   작전 구역: 정거장에서 650m 경고 · 800m 넘지 못함 · 정거장 겉면은 부딪히면 미끄러지고 세게 부딪히면 선체 손상
    //  v100 조종 개편 · 격납고 기체 = 모함 우주선 탭에서 고른 기체 (HERO01 또는 함재기 FighterShip) · v102 조작은 아래 ManualFly 설명 (마우스 에임은 멀미로 뺌)
    //   마우스 = 조준 방향 (카메라가 그쪽을 봄) · 기수는 그쪽으로 기체 선회력만큼 돎 · 옆으로 돌면 저절로 그쪽으로 기울여 당겨 돎 (비행기처럼)
    //   W/S = 스로틀 올림·내림 (손 떼도 그대로 · S로 뒤로 25%까지) · X = 스로틀 0 · A/D = 기울이기(롤) · Q/E = 옆 · Space/Ctrl = 위아래 · Shift = 부스트
    //   비행 보조: 속도가 기수 쪽(스로틀 × 순항 속도)으로 모이고 옆 미끄러짐은 빨리 지움 · 손으로 기울이지 않으면 정거장 위쪽 기준으로 수평을 되찾음
    //   무장: 터렛 기체(HERO01 · Drift) = 조준점으로 돌며 쏨 · 고정 무장 기체 = 기수 방향 (300m에서 모임) → HUD 기수 십자 · 리드 조준점
    //   기체 스탯(우주선 탭 1~5칸): 속도 → 순항 26+8×(부스트 ×1.9) · 가속 → 15+10× · 선회 → 15+25×°/초 · 내구 → 충돌 피해 ÷
    public partial class HangarModule : MonoBehaviour   // v101 무장 = HangarModule.Guns.cs
    {
        public enum Mode { Docked, Launching, Escort, Returning, Landing, Manual }
        public const float SortieTime = 60f, RechargeTime = 20f, SlideTime = 2.8f, Speed = 46f, Turn = 115f, ShotGap = 0.09f, AutoRange = 200f;   // v060 더 빠르고 넓게 (24 → 46m/s · 75 → 115°/s)
        public const float MissileGap = 4f, BreakTime = 1.6f;
        // v061 직접 조종
        public const float CruiseSpeed = 50f, BoostSpeed = 95f, Accel = 45f, BoostAccel = 85f, Brake = 38f, NoseTurn = 150f;
        public const float BoostDelay = 0.8f;   // v120 다 쓰는 시간·차는 시간 = Tuning.CraftBoostTime · CraftBoostRegen (CSV)
        public const float PilotGap = 1f / 12f, HeatTime = 6.5f, CoolRate = 0.45f, CoolDelay = 0.25f, HeatRecover = 0.35f, PilotRange = 600f;
        public const float ShipRadius = 4.5f, ZoneWarn = 650f, ZoneMax = 800f, PrepTime = 1.5f, CatapultTime = 1.25f, PilotSortie = 90f;
        private static Material guideHot;

        public Mode State { get; private set; } = Mode.Docked;
        public float Energy01 { get; private set; } = 1f;
        public bool AutoLaunch { get; set; } = true;
        public Craft Ship => ship;
        public StationSection Section => sec;

        // ── v061 직접 조종: 탄 격납고 (한 번에 하나) · 카메라(OrbitCamera.PilotCam)가 매 프레임 넣는 값 · HUD가 읽는 값 ──
        public static HangarModule Piloted { get; private set; }
        public static HangarModule LastPiloted { get; private set; }
        // v129 함재기끼리 충돌용 목록
        public static readonly List<HangarModule> Live = new List<HangarModule>();
        void OnEnable() { if (!Live.Contains(this)) Live.Add(this); }
        void OnDisable() { Live.Remove(this); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Piloted = LastPiloted = null; Live.Clear(); }
        public bool OutFlying => ship != null && (State == Mode.Escort || State == Mode.Returning || State == Mode.Manual);
        public bool Aboard => Piloted == this;
        public Vector3 PilotLook { get; set; }
        public Vector3 AimPoint { get; set; }
        public bool Trigger { get; set; }
        public Debris AimDebris { get; set; }
        public float AimDist { get; set; } = 999f;
        public Vector3 Velocity => vel;
        public Vector3 SidePush { get; private set; }   // v166 옆·위로 미는 중 (소리 · 기체 상태)
        public float CruiseNow => Cruise;
        public float SpeedNow => vel.magnitude;
        public float Boost01 => boost;
        public bool Boosting => boosting;
        public float Heat01 => heat;
        public bool Overheated => overheated;
        public float Hull01 { get; private set; } = 1f;
        public float LastCrashTime { get; private set; } = -99f;
        public float Shake => shake;
        public float LaunchCam01 => launchCam;    // 격납고 안 카메라 (발진·착함)
        public bool LockLook => Aboard && (State == Mode.Launching || State == Mode.Landing);   // 정면 고정
        public Vector3 LockDir => rig.root.forward;
        public float Prep01 => State == Mode.Launching && Aboard ? Mathf.Clamp01(t / PrepTime) : 1f;
        public bool Catapult => State == Mode.Launching && Aboard && t >= PrepTime;
        // v122 발진 중 기체가 아직 격납고 안 (입구 면을 1.5m 넘기 전) → 카메라 = 1인칭 조종석 · 나오는 순간 3인칭으로 빠짐 (OrbitCamera)
        public bool LaunchInside => Aboard && State == Mode.Launching && ship != null && rig.root != null
            && Vector3.Dot(ship.transform.position - rig.root.TransformPoint(rig.mouth), rig.root.forward) < 1.5f;
        public float SortieLeft => Energy01 * PilotSortie;
        // v113 출격 시간 제한 없음 (Tuning.CraftSortieTime 0) — 에너지가 줄지 않음 · 귀환은 선체 0 · F · 콘솔 귀환
        public static bool Unlimited => Tuning.CraftSortieTime <= 0f;
        private float idleT;
        private static float PilotTime => Tuning.CraftSortieTime > 0f ? Tuning.CraftSortieTime : PilotSortie;
        private static float EscortTime => PilotTime * (SortieTime / PilotSortie);
        public float ZoneDist => sec != null && sec.Station != null && ship != null ? Vector3.Distance(ship.transform.position, sec.Station.transform.position) : 0f;
        public int Level => sec != null ? sec.Level : 1;
        public float EffRange => sec.Def.Range[Lv] * 1.5f;
        private int Lv => Mathf.Clamp(sec.Level, 1, ModuleDefs.MaxLevel) - 1;
        // 탈 수 없는 까닭 (null = 탈 수 있음)
        public string BoardBlock =>
            ship == null ? "주인공 기체 없음" :
            Piloted != null ? "이미 다른 기체를 조종 중" :
            RemotePilot >= 0 ? $"{NetWorld.NameOf(RemotePilot)} · 조종 중" :   // v184
            State != Mode.Docked ? "기체가 출격 중 · 돌아온 뒤 탑승" :
            sec == null || !sec.Operational ? "격납고 작동 불가 (손상·동력)" :
            Energy01 < 0.25f ? $"기체 충전 중 {Energy01 * 100f:0}%" : null;
        // 내려서 선외 활동할 자리 (격납고 옆 바깥)
        public Vector3 ExitPoint => rig.root.TransformPoint(new Vector3(ModuleFactory.HangarW * 0.5f + 2.5f, 0f, ModuleFactory.HangarPillar + ModuleFactory.HangarLen * 0.5f));
        public Vector3 ExitDir => rig.root.forward;

        private StationSection sec;
        private ModuleFactory.HangarRig rig;
        private Craft ship;
        private float dockLift;   // v100 함재기는 HERO01과 높이가 달라 격납 자리를 올리고 내림
        private Vector3 DockPos => rig.dock.position + rig.root.up * dockLift;
        // v100 기체 스탯 (FighterDef 1~5칸 · 없으면 HERO01 = 3)
        private int St(System.Func<FighterDef, int> f) => ship != null && ship.Def != null ? f(ship.Def) : 3;
        public float Cruise => Tuning.CraftCruiseA + St(d => d.Spd) * Tuning.CraftCruiseB;   // v108 계수 = CSV tuning
        public float BoostMax => Cruise * Tuning.CraftBoostMul;
        public float BoostStartTime { get; private set; } = -99f;   // v120 점화 순간 (카메라 시야각 펀치)
        public float AccelK => Tuning.CraftAccelA + St(d => d.Acc) * Tuning.CraftAccelB;
        public float TurnRate => Tuning.CraftTurnA + St(d => d.Turn) * Tuning.CraftTurnB;
        public float RollRate => Tuning.CraftRollA + St(d => d.Turn) * Tuning.CraftRollB;
        private float HullMul => Tuning.CraftCrashK / Mathf.Max(1, St(d => d.Hull));
        public float Throttle01 => throttle;
        public Vector3 PilotUp { get; set; } = Vector3.up;   // 카메라 위 (OrbitCamera가 넣음)
        public float Converge => 300f;                      // 고정 무장이 모이는 거리
        private float throttle;
        private Material guideDim;
        private float t, nextShot, bank;
        private int gun;
        private Vector3 heading, slideFrom;
        private Quaternion slideFromRot;
        private Debris target;
        private float nextScan, nextMissile, breakUntil;
        private Vector3 breakDir;
        // v061 직접 조종 상태
        private Vector3 vel;
        private Quaternion nose = Quaternion.identity;
        private float boost = 1f, lastBoost = -99f, heat, lastHeatShot = -99f, shake, launchCam, nextPuff;
        private bool boosting, boostLock, overheated, catapultStarted, zoneWarned, rcsInit, prepSnd, launchSnd;
        private Vector3 rcsPos, rcsVel, rcsAcc, rcsFwd;   // v061 자세 제어 분사 (움직임에서 가속·도는 빠르기를 읽음)
        private static readonly Collider[] near = new Collider[16];
        private static readonly Color Flame = new Color(1f, 0.62f, 0.25f);

        public void Init(StationSection s, ModuleFactory.HangarRig r)
        {
            sec = s; rig = r;
            if (guideHot == null) guideHot = GB.Unlit(new Color(1f, 0.8f, 0.4f));
            guideDim = rig.guide != null && rig.guide.Length > 0 ? rig.guide[0].sharedMaterial : null;
            // v100 모함 우주선 탭에서 고른 기체 (함재기는 바닥 기준으로 높이를 맞춤 · HERO01 가운데 높이 1.54m)
            MakeShip(GameFlow.TestCraft != null ? Fighters.Of(GameFlow.TestCraft) : Fighters.Selected);   // v102 테스트 비행 = 그 기체
        }
        private void MakeShip(FighterDef fd)
        {
            dockLift = 0f;
            if (fd != null && fd.Code != Fighters.Hero)
            {
                FighterShip f = FighterShip.Spawn(fd, rig.dock.position, rig.root.rotation);
                if (f != null) { dockLift = f.Size.y * 0.5f + 0.1f - 1.54f; f.transform.position = DockPos; ship = f; }
            }
            if (ship == null) ship = HeroShip.Spawn(rig.dock.position, rig.root.rotation, true);
        }

        public string StatusText => State switch
        {
            Mode.Docked => Energy01 >= 0.999f ? "격납 · 출격 준비 완료" : $"격납 · 충전 {Energy01 * 100f:0}%",
            _ when RemotePilot >= 0 => $"{NetWorld.NameOf(RemotePilot)} 조종 · 선체 {Hull01 * 100f:0}%",   // v184
            Mode.Launching => "발진 중",
            Mode.Escort => Unlimited ? $"호위 비행 · 선체 {Hull01 * 100f:0}%" : $"호위 비행 · 에너지 {Energy01 * 100f:0}%",
            Mode.Manual => Unlimited ? $"직접 조종 · 선체 {Hull01 * 100f:0}%" : $"직접 조종 · 에너지 {Energy01 * 100f:0}%",
            _ => "귀환 중",
        };

        public bool CanLaunch => ship != null && State == Mode.Docked && Energy01 > 0.25f && sec != null && sec.Operational && !Aboard;
        public void Launch() { if (CanLaunch && Puppet) { Net.Ask(NetCmd.Hangar, sec.Slot, "go"); return; } if (CanLaunch) { State = Mode.Launching; t = 0f; Sfx.At("hero.launch", rig.root.TransformPoint(rig.mouth)); } }
        public void Recall() { if (Puppet) { if (RemotePilot < 0) Net.Ask(NetCmd.Hangar, sec.Slot, "back"); return; } if ((!Aboard || Linked) && (State == Mode.Escort || State == Mode.Launching)) State = Mode.Returning; }   // v109 지휘 링크 중엔 탄 기체도 콘솔에서 귀환
        // ── v109 지휘 링크 (OrbitCamera.StartLink): 조종 중 T → AI 호위로 싸움 (정면 기관포 + 유도 미사일 · 직접 조종보다 약함) · 돌아오면 수동 조종 ──
        public static bool Linked => OrbitCamera.Main != null && OrbitCamera.Main.Linked && OrbitCamera.Main.LinkFrom == OrbitCamera.View.Pilot;
        public bool AiFlying => Aboard && State == Mode.Escort;
        public void LinkAuto()
        {
            if (State != Mode.Manual) return;
            ResetSkill();   // 스킬 끔 (앵커 · 드리프트 · 돌파)
            State = Mode.Escort;
            heading = ship.transform.forward;
            Trigger = false;
            boosting = false;
            target = null;
            Alerts.Push("지휘 링크 · 기체는 AI 호위 비행", HeroCol, 1.8f);
        }
        public void ResumeFromLink()
        {
            if (Aboard && State == Mode.Escort && Energy01 > 0.02f && Hull01 > 0f && sec.Operational) ResumeManual();
        }

        // v061 탑승 (TetherPlayer.BoardHero) → 격납고 안에서 발진 준비부터
        public bool Board()
        {
            if (BoardBlock != null) return false;
            if (Net.Shared) { string mine = Fighters.Selected != null ? Fighters.Selected.Code : Fighters.Hero; if (mine != ShipCode) Equip(mine); if (ship == null) return false; }   // v184 내 기체로
            Piloted = LastPiloted = this;
            State = Mode.Launching;
            t = 0f;
            catapultStarted = prepSnd = launchSnd = false;
            vel = Vector3.zero;
            boost = 1f;
            boostLock = boosting = false;
            heat = 0f;
            overheated = false;
            zoneWarned = false;
            launchCam = 1f;
            nose = rig.root.rotation;
            bank = 0f;
            Sfx.At("mt.hatch", DockPos, 0.8f, 0.8f);
            throttle = 0f;
            aimRot = nose;   // v104 조준 = 기수에서 시작
            keyRate = Vector3.zero;
            gunsReady = false;   // v101 무장 다시 읽음
            ResetSkill();        // v103
            return true;
        }

        // 내림 (착함 끝 · 기체를 잃음) → 플레이어는 탔던 곳으로 (TetherPlayer.ExitHero)
        private void Disembark(bool forced)
        {
            if (Piloted == this) { Piloted = null; NetWorld.LeaveCraft(this); if (NetWorld.Guest) netAt = -9f; }
            Trigger = false;
            boosting = false;
            if (ship != null) ship.SetHidden(false);
            TetherPlayer.Main?.ExitHero(forced);
        }

        void Update() { using (NetWorld.Me(Aboard)) Step(); }   // v184 내가 탄 기체의 피해 = 내 것
        private void Step()
        {
            if (sec == null || ship == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (sec.State == SectionState.Lost || sec.Station == null) { Explode(); return; }
            if (NetFrame(dt)) return;   // v184 다른 사람 · 방장이 모는 기체
            Station st = sec.Station;
            Vector3 fwd = rig.root.forward, mouth = rig.root.TransformPoint(rig.mouth);
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
            launchCam = Mathf.MoveTowards(launchCam, LockLook ? 1f : 0f, dt * (LockLook ? 1.2f : 0.9f));
            if (State != Mode.Manual) boosting = false;
            switch (State)
            {
                case Mode.Docked:
                    ship.transform.SetPositionAndRotation(DockPos, rig.root.rotation);
                    if (sec.Operational)
                    {
                        Energy01 = Mathf.Min(1f, Energy01 + dt / RechargeTime);
                        Hull01 = Mathf.Min(1f, Hull01 + dt / RechargeTime);
                    }
                    Guide(-1f);
                    ship.StowTurret(dt);
                    ship.Thrust(0.2f);
                    if (Aboard) { Disembark(false); break; }
                    if (AutoLaunch && Energy01 >= 0.999f && !st.Dead && ThreatNear(st)) Launch();
                    break;

                case Mode.Launching:
                    if (Aboard) { LaunchAboard(dt, fwd, mouth); break; }
                {
                    t += dt / SlideTime;
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    Vector3 exit = mouth + fwd * 10f;
                    ship.transform.SetPositionAndRotation(Vector3.Lerp(DockPos, exit, e * e), rig.root.rotation);
                    ship.Thrust(1f);
                    Guide(t);
                    if (t >= 1f) { State = Mode.Escort; heading = fwd; }
                    break;
                }

                case Mode.Escort:
                    if (!Unlimited) Energy01 = Mathf.Max(0f, Energy01 - dt / (Aboard ? PilotTime : EscortTime));   // v109 탄 채 AI 호위(지휘 링크) = 조종 에너지 그대로 · v113 제한 없으면 안 줄어듦
                    if (Aboard && Hull01 <= 0f) Alerts.Push("기체 손상 · 자동 귀환", new Color(1f, 0.55f, 0.35f), 2.5f);
                    if (Energy01 <= 0f || !sec.Operational || st.Dead || (Aboard && Hull01 <= 0f)) { State = Mode.Returning; break; }
                    // v113 시간 제한이 없으면: 오토 파일럿 출격은 근처에 위협이 12초 없을 때 스스로 귀환 (탄 채 AI 호위는 그대로)
                    if (Unlimited && !Aboard) { idleT = ThreatNear(st) ? 0f : idleT + dt; if (idleT > 12f) { idleT = 0f; State = Mode.Returning; break; } }
                    Fly(AttackPoint(st), dt);
                    Shoot(st);
                    ship.StowTurret(dt);
                    ship.Thrust(1f);
                    Guide(-1f);
                    break;

                case Mode.Manual:
                    if (!Unlimited) Energy01 = Mathf.Max(0f, Energy01 - dt / PilotTime);   // v113
                    SkillTick(st, dt);   // v103 고유 스킬 (R)
                    ManualFly(st, dt);
                    ImpactTick(st);   // v107 데브리·적 함선 충돌
                    if (ship is FighterShip) CraftGunsTick(st, dt);   // v101 함재기 = 단 무장대로
                    else ManualGun(st, dt);
                    Guide(-1f);
                    if (Energy01 <= 0f || Hull01 <= 0f || !sec.Operational || st.Dead)
                    {
                        string why = Hull01 <= 0f ? "기체 손상" : Energy01 <= 0f ? "에너지 고갈" : "격납고 작동 불가";
                        Alerts.Push($"{why} · 자동 귀환", new Color(1f, 0.55f, 0.35f), 2.5f);
                        StartReturn();
                    }
                    else if (!GrayboxHUD.Paused && GB.Pressed(Key.F)) { StartReturn(); Alerts.Push("자동 귀환 · F = 다시 수동 조종", HeroCol, 2f); Sfx.Play("ui.select"); }
                    break;

                case Mode.Returning:
                {
                    Vector3 approach = mouth + fwd * 26f;
                    Fly(approach, dt);
                    ship.StowTurret(dt);
                    ship.Thrust(0.8f);
                    if (Aboard && !Linked && !GrayboxHUD.Paused && GB.Pressed(Key.F))   // v109 지휘 링크 중 F는 콘솔 몫
                    {
                        if (Energy01 > 0.02f && Hull01 > 0f && sec.Operational) { ResumeManual(); Sfx.Play("ui.select"); break; }
                        Sfx.Play("ui.deny");
                    }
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
                    ship.transform.SetPositionAndRotation(Vector3.Lerp(slideFrom, DockPos, e), Quaternion.Slerp(slideFromRot, rig.root.rotation, Mathf.Clamp01(t * 2f)));
                    ship.Thrust(0.5f);
                    Guide(1f - t);
                    if (t >= 1f) State = Mode.Docked;
                    break;
                }
            }
            if (ship != null) RcsTick(dt);
        }

        // v061 링 대각 자세 제어 분사구: 기체가 실제로 움직인 것(자리 차이)에서 가속·속도·도는 빠르기를 읽어 그쪽 반대로 뿜음 (조종·호위·귀환 모두)
        private void RcsTick(float dt)
        {
            Transform s = ship.transform;
            Vector3 p = s.position;
            if (!rcsInit || State == Mode.Docked)
            {
                rcsInit = true;
                rcsPos = p; rcsVel = rcsAcc = Vector3.zero; rcsFwd = s.forward;
                ship.Rcs(Vector3.zero, 0f, dt);
                return;
            }
            Vector3 v = (p - rcsPos) / dt;
            rcsPos = p;
            rcsAcc = Vector3.Lerp(rcsAcc, (v - rcsVel) / dt, 1f - Mathf.Exp(-12f * dt));
            rcsVel = v;
            float yaw = Vector3.SignedAngle(rcsFwd, s.forward, s.up) / dt / 90f;
            rcsFwd = s.forward;
            Vector3 la = s.InverseTransformDirection(rcsAcc), lv = s.InverseTransformDirection(v);
            Vector3 push = la / (Cruise * 2.5f) + lv / Cruise * 0.15f;
            ship.Rcs(push, yaw, dt);
        }

        private void StartReturn()
        {
            ResetSkill();   // v103 스킬 끔 (미사일 · 앵커 · 무장창)
            State = Mode.Returning;
            heading = ship.transform.forward;
            Trigger = false;
        }

        private void ResumeManual()
        {
            State = Mode.Manual;
            vel = heading * Speed;
            nose = ship.transform.rotation;
            aimRot = nose;   // v104 조준 = 기수에서 시작
            keyRate = Vector3.zero;
            Alerts.Push("수동 조종", HeroCol, 1.4f);
        }

        // ── v061 탑승 발진: 준비(유도등이 흐르고 분사구가 달아오름) → 사출 (입구 밖에서 손에 넘김) ──
        private void LaunchAboard(float dt, Vector3 fwd, Vector3 mouth)
        {
            t += dt;
            Vector3 dock = DockPos, exit = mouth + fwd * 12f;
            if (t < PrepTime)
            {
                float p = t / PrepTime;
                if (!prepSnd) { prepSnd = true; Sfx.Play("fly.warmup", 1f, 1.1f); }
                if (!launchSnd && t >= PrepTime - 0.5f) { launchSnd = true; Sfx.Play("hero.launch", 1f); }   // v166 끌어당김 0.5초 뒤 사출
                ship.transform.SetPositionAndRotation(dock + Random.insideUnitSphere * 0.02f * p, rig.root.rotation);
                ship.Thrust(0.4f + 1.2f * p);
                ship.StowTurret(dt);
                Guide(Mathf.Repeat(t * 1.4f, 1f));
                shake = Mathf.Max(shake, 0.05f + 0.1f * p);
                return;
            }
            if (!catapultStarted)
            {
                catapultStarted = true;
                shake = 0.6f;
            }
            float u = Mathf.Clamp01((t - PrepTime) / CatapultTime);
            ship.transform.SetPositionAndRotation(Vector3.Lerp(dock, exit, u * u), rig.root.rotation);
            ship.Thrust(2f);
            Guide(u);
            Exhaust(0.03f);
            shake = Mathf.Max(shake, 0.25f);
            if (u < 1f) return;
            float exitSpeed = 2f * Vector3.Distance(dock, exit) / CatapultTime;
            State = Mode.Manual;
            vel = fwd * Mathf.Min(exitSpeed, Cruise);
            nose = rig.root.rotation;
            aimRot = nose;   // v104 조준 = 기수에서 시작
            keyRate = Vector3.zero;
            Alerts.Push($"{ship.Title} 발진 · 직접 조종", HeroCol, 2f);
        }

        // ── v102 직접 조종 비행 (사용자: v100 마우스 에임은 멀미 · 조작이 어려움) ──
        //  조준 = 늘 기수 (화면 가운데 · 카메라는 기체 뒤에 붙음) · 마우스 = 기체를 바로 돌림 (기체 선회력까지 · 남은 만큼은 다음 프레임)
        //  A/D = 좌우 선회(yaw) · Q/E = 기울이기(roll) · W = 전진 · S = 후진(40%) · 손 떼면 멈춤 (예전처럼) · X = 급정지 · Space/Ctrl 위아래 · Shift 부스트
        //  저절로 기울이기·수평 맞추기 없음 (화면이 혼자 돌지 않게)
        // v104 마우스 = 조준(화면 가운데)을 바로 돌림 → 기체가 선회력만큼 조준을 따라 돎 (예전 방식) · 조준은 기수에서 MaxLead°까지
        public const float MaxLead = 30f;
        // v116 Drift(포탑 기체) = 조준이 기수에서 더 멀리까지 (포탑이 빠르게 따라감 · 기체 선회와 따로)
        private float Lead => Code == "F11" ? Tuning.DriftAimLead : MaxLead;
        public void AddSteer(Vector2 deg)
        {
            if (guided != null) { guided.AddSteer(deg); return; }
            if (State != Mode.Manual) return;
            aimRot = Unit(aimRot * Quaternion.Euler(-deg.y, deg.x, 0f));   // 조준 자신의 축 (오일러 아님 → 위아래로 한 바퀴 가능)
            float lead = Lead;
            if (Quaternion.Angle(nose, aimRot) > lead) aimRot = Unit(Quaternion.RotateTowards(nose, aimRot, lead));
        }

        // v105 쿼터니언을 매번 길이 1로 (곱하기가 쌓이면 길이가 늘고 · Inverse = 켤레라 nose*q*Inverse(nose)에서 커지다가 NaN이 됨)
        public static Quaternion Unit(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (!(m > 1e-6f) || float.IsInfinity(m)) return Quaternion.identity;
            return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }

        private static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        private Quaternion aimRot = Quaternion.identity;
        // 카메라가 보는 방향: 수동 조종 = 조준 · 그 밖(발진·귀환·착함) = 기체
        public Quaternion PilotAimRot => State == Mode.Manual ? aimRot : ship != null ? ship.transform.rotation : aimRot;
        private Vector3 keyRate;    // ↑↓·Q/E·←→ 도는 빠르기 (부드럽게 붙고 풀림 · v116 A/D는 횡이동)

        private void ManualFly(Station st, float dt)
        {
            float now = Time.time;
            bool input = !GrayboxHUD.Paused;
            if (Guiding) input = false;   // v103 크루즈 미사일 유도 중 = 기체는 제자리 (은신)
            float fw = input ? (GB.Held(Key.W) ? 1f : 0f) - (GB.Held(Key.S) ? 1f : 0f) : 0f;
            // v116 A/D = 좌우 평행 이동 (격투 게임 횡이동처럼 · 예전 = 좌우 선회) · ↑↓ = 기수 (↓ = 올림 · ↑ = 내림, 비행 시뮬레이터처럼)
            // v124 Q/E = 좌우 선회(yaw) (v116~v123 = 기울이기) · 기울이기(roll)는 ←→만
            float strafe = input ? (GB.Held(Key.D) ? 1f : 0f) - (GB.Held(Key.A) ? 1f : 0f) : 0f;
            float yawKey = input ? (GB.Held(Key.E) ? 1f : 0f) - (GB.Held(Key.Q) ? 1f : 0f) : 0f;   // v124 E = 오른쪽 · Q = 왼쪽으로 선회 (Unity y+ = 오른쪽)
            float rollKey = input ? (GB.Held(Key.LeftArrow) ? 1f : 0f) - (GB.Held(Key.RightArrow) ? 1f : 0f) : 0f;   // ← = 왼쪽으로 기울임 (Unity z+)
            float pitchKey = input ? (GB.Held(Key.UpArrow) ? 1f : 0f) - (GB.Held(Key.DownArrow) ? 1f : 0f) : 0f;   // 기체 x축 + = 기수 내림
            float lift = input ? (GB.Held(Key.Space) ? 1f : 0f) - (GB.Held(Key.LeftCtrl) || GB.Held(Key.RightCtrl) ? 1f : 0f) : 0f;
            bool brake = input && GB.Held(Key.X) || Anchored || Stealthed;   // v103 앵커·은신 = 멈춤
            SidePush = brake ? Vector3.zero : new Vector3(strafe, lift, 0f);
            Transform s = ship.transform;

            // 부스트: Shift (앞으로 갈 때만) · 다 쓰면 30%까지 찰 때까지 못 씀
            bool wasBoost = boosting;
            boosting = input && fw > 0f && !brake && !boostLock && boost > 0f && (GB.Held(Key.LeftShift) || GB.Held(Key.RightShift));
            if (boosting) { boost = Mathf.Max(0f, boost - dt / Mathf.Max(0.5f, Tuning.CraftBoostTime)); lastBoost = now; if (boost <= 0f) boostLock = true; }
            else if (now - lastBoost > BoostDelay) boost = Mathf.Min(1f, boost + dt / Mathf.Max(0.5f, Tuning.CraftBoostRegen));
            if (boostLock && boost >= 0.3f) boostLock = false;
            if (boosting && !wasBoost) { shake = Mathf.Max(shake, 0.32f); BoostStartTime = now; }   // v117 점화 소리·연출은 Afterburner (예전 hero.launch를 높게 = 김빠짐) · v120 시야각 펀치 (OrbitCamera)

            // v104 선회: 키 = 기체와 조준을 함께 돌림 (부드럽게 붙고 풀림) → 기수가 선회력(초당)만큼 조준을 따라 돎 · 저절로 기울이기 없음
            //  v116 키 = ↑↓ 기수(pitch) · ←→ 기울이기(roll) · v124 Q/E 좌우 선회(yaw) (예전 A/D와 같은 빠르기)
            float tr = TurnRate * SkillTurnMul * (boosting ? 0.8f : 1f) * dt;
            Vector3 wantKey = new Vector3(pitchKey * TurnRate * SkillTurnMul * 0.7f, yawKey * TurnRate * SkillTurnMul * 0.7f, rollKey * RollRate);
            keyRate = Vector3.MoveTowards(keyRate, wantKey, (TurnRate + RollRate) * 3f * dt);
            nose = Unit(nose);
            aimRot = Unit(aimRot);
            Quaternion kd = Unit(nose * Quaternion.Euler(keyRate * dt) * Quaternion.Inverse(nose));   // 기체 축 기준 돌림을 세계 기준으로
            nose = Unit(kd * nose);
            aimRot = Unit(kd * aimRot);
            Quaternion r = Unit(Quaternion.RotateTowards(nose, aimRot, tr));
            nose = r;
            s.rotation = r;
            Vector3 fwd = r * Vector3.forward;
            throttle = Mathf.Clamp(Vector3.Dot(vel, fwd) / Cruise, -0.4f, 1.9f);   // HUD 막대 (앞 속도 / 순항)

            // 비행 보조 (예전처럼): 누르는 동안 그쪽으로 · 손 떼면 멈춤 · 옆 미끄러짐은 더 빨리 지움 · X = 세게 멈춤
            float spdWant = (brake ? 0f : boosting ? BoostMax : fw > 0f ? Cruise : fw < 0f ? -Cruise * 0.4f : 0f) * SkillSpeedMul;
            // v120 벡터 드리프트(ForwardSwept 관성 비행)는 요격 일제 사격으로 바뀌며 없어짐
            {
                Vector3 goal = fwd * spdWant + (r * Vector3.up) * (brake ? 0f : lift * Cruise * 0.5f) + (r * Vector3.right) * (brake ? 0f : strafe * Cruise * Tuning.CraftStrafe);   // v116 횡이동
                Vector3 off = vel - goal;
                Vector3 par = fwd * Vector3.Dot(off, fwd), perp = off - par;
                float acc = AccelK * SkillAccelMul * (boosting ? Tuning.CraftBoostAccel : brake ? 2.5f : fw == 0f && lift == 0f && strafe == 0f ? 0.85f : 1f);   // v120 부스트 가속 1.9 → 3 (확 치고 나감)
                off = Vector3.MoveTowards(par, Vector3.zero, acc * dt) + Vector3.MoveTowards(perp, Vector3.zero, acc * 1.4f * dt);
                vel = goal + off;
            }

            // 작전 구역
            Vector3 c = st.transform.position, rel = s.position - c;
            float d = rel.magnitude;
            if (d > ZoneWarn && !zoneWarned) { zoneWarned = true; Alerts.Push("작전 구역 경계 · 정거장 쪽으로 돌아가세요", new Color(1f, 0.7f, 0.35f), 2.5f); }
            if (d < ZoneWarn - 50f) zoneWarned = false;
            if (d > ZoneMax - 5f)
            {
                Vector3 n = rel / d;
                float outv = Vector3.Dot(vel, n);
                if (outv > 0f) vel -= n * outv;
            }

            if (!Finite(vel)) vel = Vector3.zero;   // v105 안전장치
            MoveShip(vel * dt);

            // 분사구: 앞 속도만큼 · 부스트 = 가장 밝게 + 불꽃
            ship.Thrust(Stealthed ? 0f : boosting || Breaking ? 2f : 0.3f + 0.9f * Mathf.Clamp01(Mathf.Abs(throttle)));   // v103 은신 = 분사구 끔
            Afterburner.For(ship)?.Run(boosting, true);   // v117 분사구마다 3D 도트 불꽃 · 점화 · 굉음 (예전 = 기체 뒤 가운데 주황 연기)
        }

        // 정거장에 부딪히면 그 면을 따라 미끄러짐 · 세게 부딪히면 선체 손상 (기체 둘레를 공 하나로)
        // v121 기체 모양 상자로 (Craft.HullBox · 예전 = 날개폭 기준 공 하나라 위아래로 3~5m 떠 있었음)
        //  살살 닿으면(LandSpeed 아래) 튕기지 않고 붙어 미끄러짐 → 정거장 갑판에 내려앉을 수 있음 (2인승 타고 내리기 준비) · 12m/s 넘게 박으면 예전처럼 손상
        public const float LandSpeed = 6f;
        public float LastContactTime { get; private set; } = -99f;   // 정거장에 닿은 마지막 때 (내려앉음 판단용)
        public Vector3 ContactNormal { get; private set; }
        private void MoveShip(Vector3 delta)
        {
            Transform s = ship.transform;
            Vector3 p = s.position;
            Quaternion rot = s.rotation;
            Vector3 sc = s.lossyScale;
            Vector3 half = Vector3.Scale(ship.HullHalf, sc), cOff = rot * Vector3.Scale(ship.HullCenter, sc);
            const float Skin = 0.06f;
            float d = delta.magnitude;
            if (d > 1e-5f && Physics.BoxCast(p + cOff, half, delta / d, out RaycastHit h, rot, d + Skin, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                p += delta / d * Mathf.Max(0f, h.distance - Skin);
                float into = -Vector3.Dot(vel, h.normal);
                if (into > 0f)
                {
                    if (into > 12f) Crash(h.point, into);
                    bool soft = into < LandSpeed;
                    float bounce = soft ? 0f : Mathf.Lerp(0.12f, 0.3f, Mathf.InverseLerp(LandSpeed, 12f, into));
                    vel = Vector3.ProjectOnPlane(vel, h.normal) * (soft ? 0.92f : 0.6f) + h.normal * (into * bounce);
                }
                LastContactTime = Time.time;
                ContactNormal = h.normal;
            }
            else p += delta;
            if (!Finite(p)) return;   // v105 안전장치 (NaN 위치는 넣지 않음)
            // 이미 겹쳤으면 밀어냄 (돌다가 상자 모서리가 파고든 것 · 상자·볼록 충돌체만) — 겹친 깊이만큼 정확히
            BoxCollider hb = ship.HullBox;
            int n = Physics.OverlapBoxNonAlloc(p + cOff, half, near, rot, GB.StationMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = near[i];
                if (col == null || !col.enabled || hb == null || (col is MeshCollider mc && !mc.convex)) continue;
                if (Physics.ComputePenetration(hb, p, rot, col, col.transform.position, col.transform.rotation, out Vector3 dir, out float dist) && dist > 1e-4f)
                {
                    p += dir * Mathf.Min(dist + 0.01f, 3f);
                    LastContactTime = Time.time;
                    ContactNormal = dir;
                }
            }
            // v129 아군 함재기와 충돌 (사용자: 플레이어와 아군 전투기 충돌 판정) — 겉 상자끼리 겹치면 밀어내고 서로 다가가는 속도는 지움 (살짝 튕김) · 세게 박으면 선체 손상
            if (hb != null)
            {
                float myR = half.magnitude;
                foreach (HangarModule o in Live)
                {
                    if (o == null || o == this || !o.OutFlying) continue;
                    BoxCollider ob = o.ship.HullBox;
                    if (ob == null) continue;
                    Transform ot = ob.transform;
                    float oR = Vector3.Scale(ob.size * 0.5f, ot.lossyScale).magnitude;
                    if ((ot.position - p).sqrMagnitude > (myR + oR + 2f) * (myR + oR + 2f)) continue;
                    if (!Physics.ComputePenetration(hb, p, rot, ob, ot.position, ot.rotation, out Vector3 dir, out float dist) || dist < 1e-4f) continue;
                    p += dir * Mathf.Min(dist + 0.02f, 4f);
                    float into = -Vector3.Dot(vel - o.Velocity, dir);
                    if (into > 0f)
                    {
                        if (into > 12f) Crash(p - dir * myR * 0.5f, into);
                        vel += dir * into * 1.2f;
                    }
                    LastContactTime = Time.time;
                }
            }
            s.position = p;
        }

        private void Crash(Vector3 at, float into)
        {
            if (Time.time - LastCrashTime < 0.3f) return;
            LastCrashTime = Time.time;
            Hull01 = Mathf.Max(0f, Hull01 - ((into - 12f) * 0.012f + 0.03f) * HullMul * ShieldMul(at));   // v100 내구 스탯 · v107 앵커 방어막 = 정면만
            shake = Mathf.Max(shake, Mathf.Clamp01(into / 40f) + 0.3f);
            WeaponFx.HitSpark(at, (ship.transform.position - at).normalized, 2.5f);
            GrayboxFx.Burst(at, 1.6f, Flame);
            Sfx.Play("craft.hit", 1.2f, 0.8f);
            Alerts.Push($"충돌 · 선체 {Hull01 * 100f:0}%", new Color(1f, 0.45f, 0.35f), 1.4f);
        }

        // 분사구 뒤 불꽃 (사출) · v117 부스트는 Afterburner
        private void Exhaust(float gap)
        {
            if (Time.time < nextPuff) return;
            nextPuff = Time.time + gap;
            // v117 실제 분사구 자리·방향·색 (예전: 함재기 = 뒤 가운데 · 모두 주황)
            Color ec = ship.EngineCol;
            foreach (Craft.NozzleMount m in ship.NozzleMounts)
            {
                if (m.T == null) continue;
                GrayboxFx.Puff(m.T.position, m.T.forward * Random.Range(10f, 16f) + vel * 0.6f + Random.insideUnitSphere * 1.5f, Random.Range(0.35f, 0.6f) * Mathf.Max(0.6f, Mathf.Max(m.R.x, m.R.y)), ec, Random.Range(0.15f, 0.3f));
            }
        }

        // ── v061 위 포탑 기관포: 조준점 쪽으로 돌며(실제 포신 방향으로 나감) 좌우 번갈아 · 과열 ──
        private void ManualGun(Station st, float dt)
        {
            float now = Time.time;
            bool turret = ship.HasTurret;   // v100 터렛 기체(HERO01 · Drift) = 조준점으로 · 아니면 기수 고정 무장
            if (turret) ship.AimTurret(AimPoint, dt);
            if (now - lastHeatShot > CoolDelay) heat = Mathf.Max(0f, heat - CoolRate * dt);
            if (overheated && heat <= HeatRecover) overheated = false;
            if (!Trigger || overheated || GrayboxHUD.Paused) return;
            if (now < nextShot) return;
            nextShot = Mathf.Max(nextShot + PilotGap, now - PilotGap);
            heat += PilotGap / HeatTime;
            lastHeatShot = now;
            if (heat >= 1f) { heat = 1f; overheated = true; Sfx.At("mt.hatch", ship.transform.position, 0.7f, 1.8f); }
            Transform mz = ship.Muzzle(gun++);
            Vector3 from = mz.position;
            Vector3 fixedDir = (GunPoint - from).normalized;   // v123 HUD 십자 밑에 보이는 것으로 모임 (예전 = 기수 300m)
            Vector3 dir = MannedTurret.Spread(turret ? ship.TurretForward : fixedDir, 0.45f);
            Vector3 to = from + dir * PilotRange;
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            // v123 함재기 무장과 같게: 굵은 구 판정 + 줄 가까이 보강 · 3D 착탄 불꽃 · 명중 표시 (예전 = 가는 선 · 2D 그림)
            float cast = Mathf.Max(0.05f, Tuning.CraftHitCast);
            RaycastHit h = default;
            Debris d = null;
            bool any = false;
            if (Physics.SphereCast(from, cast, dir, out h, PilotRange, mask, QueryTriggerInteraction.Ignore))
            {
                to = h.point;
                d = h.collider.GetComponentInParent<Debris>();
                any = true;
            }
            if (d == null && NearLine(from, dir, any ? h.distance : PilotRange, cast * 1.5f, null, lineHits) > 0)
            {
                d = lineHits[0];
                to = SurfaceOn(d, from, dir);
                h = default;
                any = true;
            }
            if (any) ShotHit(d, h, from, dir, sec.Def.Stat[Lv] * PilotGap * 1.3f, st, 1f, h.collider == null ? to : (Vector3?)null);
            WeaponFx.Bullet(FireStyle.MG, from, to, gun % 3 == 0);
            PixelFx.Play(PixelFx.MuzzleFlash, from + dir * 0.1f, dir, 0.4f / 22f * WeaponFx.Scale, mz);
            Sfx.At("hero.fire", from, 0.9f);
            shake = Mathf.Max(shake, 0.06f);
        }

        public static readonly Color HeroCol = new Color(0.3f, 1f, 0.82f);   // v061 기체 HUD 청록

        // 정거장 둘레 원 (v060 반지름 = 정거장 크기 + 70m, 사령부보다 15m 위) 위에서 조금 앞선 점
        private Vector3 OrbitPoint(Station st)
        {
            Vector3 c = st.transform.position, p = ship.transform.position;
            Vector3 flat = p - c;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1e-3f) flat = rig.root.forward;
            float r = Mathf.Max(80f, st.Extent + 70f);
            Vector3 ahead = Quaternion.AngleAxis(25f, Vector3.up) * flat.normalized * r;
            return c + ahead + Vector3.up * 15f;
        }

        // v060 돌입 지점: 표적 (조금 앞서) · 빠져나가는 중이면 옆 위로
        private Vector3 AttackPoint(Station st)
        {
            if (target == null || !target.Threat) return OrbitPoint(st);
            Vector3 p = ship.transform.position, tp = target.AimFrom(p);   // v217
            if (Time.time < breakUntil) return p + breakDir * 60f;
            if ((tp - p).sqrMagnitude < 35f * 35f)
            {
                breakUntil = Time.time + BreakTime;
                Vector3 side = Vector3.Cross(Vector3.up, heading).normalized * (Random.value < 0.5f ? -1f : 1f);
                breakDir = (side + Vector3.up * 0.4f + heading * 0.5f).normalized;
                return p + breakDir * 60f;
            }
            return tp;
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
            float range = sec.Def.Range[lv] * 1.6f;   // v060 돌입 공격이라 표적 고르는 거리는 넉넉히
            if (now >= nextScan)
            {
                nextScan = now + 0.3f;
                if (target == null || !target.Threat || (target.AimFrom(ship.transform.position) - ship.transform.position).sqrMagnitude > range * range * 1.5f || (TacticalLink.Active && target != TacticalLink.Target))   // v065 전술 표지가 생기면 다시 고름
                {
                    target = null;
                    float best = float.MaxValue;
                    Vector3 p = ship.transform.position;
                    foreach (Debris d in Debris.All)
                    {
                        if (d == null || !d.Threat || d.Kind == TargetKind.Projectile) continue;
                        float dist = (d.AimFrom(p) - p).sqrMagnitude;
                        if (dist > range * range) continue;
                        float score = dist + (d.Kind == TargetKind.Enemy ? 0f : d.IsChunk ? 4000f : 1e5f) - (TacticalLink.Is(d) ? 1e6f : 0f);
                        if (score < best) { best = score; target = d; }
                    }
                }
            }
            if (target == null || !target.Threat) return;
            Transform s = ship.transform;
            Vector3 to = target.AimFrom(s.position) - s.position;
            float dist2 = to.magnitude;
            // 유도 미사일: 링 옆 레일 두 발
            if (now >= nextMissile && dist2 < range)
            {
                nextMissile = now + MissileGap;
                foreach (Vector3 rl in new[] { ship.RailL, ship.RailR })
                {
                    Vector3 mp = s.TransformPoint(rl);
                    Missile.Launch(mp, target, sec.Def.Stat[lv] * 1.2f, 3f, 0.5f, st, null, null, 1f, s.forward, dist2 / 50f + 2f);
                    DotFx.Muzzle(mp, s.forward, 1.6f);
                    DotFx.Smoke(mp, -s.forward * 3f, 1.2f, new Color(0.75f, 0.74f, 0.72f), 0.8f, 0.8f);
                }
                Sfx.At("mt.missile", s.position, 0.8f, 1.2f);
            }
            // 정면 기관포: 기수 ±10° 안 · 사거리 안일 때만 (돌입하며 긁고 지나감)
            if (now < nextShot || dist2 > sec.Def.Range[lv] * 1.2f || Vector3.Angle(s.forward, to) > 10f) return;
            nextShot = now + ShotGap;
            Vector3 from = s.TransformPoint(gun++ % 2 == 0 ? ship.GunL : ship.GunR);
            Vector3 aim = target.AimFrom(from) + Random.insideUnitSphere * 0.6f;
            WeaponFx.Bullet(FireStyle.MG, from, aim, gun % 3 == 0);
            PixelFx.Play(PixelFx.MuzzleFlash, from, s.forward, 0.45f / 22f * WeaponFx.Scale, null);
            WeaponFx.HitSpark(aim, aim - from, 0.9f);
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
            DotFx.Kill(p, 7f);
            Sfx.Explode(p, 12f);
            bool aboard = Aboard;
            Destroy(ship.gameObject);
            ship = null;
            if (aboard)
            {
                Alerts.Push("격납고를 잃어 기체 신호 끊김 · 사령부로 복귀", new Color(1f, 0.4f, 0.35f), 3f);
                Disembark(true);
            }
        }

        void OnDestroy()
        {
            if (Piloted == this) { Piloted = null; TetherPlayer.Main?.ExitHero(true); }
            if (ship != null) Destroy(ship.gameObject);
        }
    }
}
