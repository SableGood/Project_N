using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 적대 세력 (v015 그레이박스 · 기획 조정서 EN01~EN05, PR01~PR03)
    //  - 모두 Debris를 이어받음 → 요격 포탑·HUD·레이더가 같은 목록(Debris.All)을 씀. 방어 모듈은 적 본체를 안 건드림
    //  - 포탑은 본체만 맞힘(약점 ×1.0). 약점·부위 콜라이더(Weakpoint)는 1인칭 사격에만 반응
    //  - 체력·피해는 생성 때 경과 시간 배율(MHP·MDMG)을 곱함. 처치하면 He-3 보상
    //  - 움직임은 키네마틱(직접 이동): 감속장·제압 감속, 넉백(부착·절단 중이면 떨어짐)을 따름
    public class EnemyDef
    {
        public int Id;
        public string Code, Name, WeakName;
        public float Hp, Speed, Reward, UnlockAt, WeakMul = 1f, FrontReduce, FrontAngle = 120f, Size = 1f, PartHp;
        public bool Elite;
        public bool Light;   // v042 경장갑 (K-44 ×1.2)
        public Color Color;
    }

    public static class EnemyDefs
    {
        // v148 모함 겉면에 붙어 깎는 초당 피해 (드론 · 침투병 · 제압정 · 포격함)
        public static float RaidDps(int id) => id == 1 ? 6f : id == 2 ? 13f : id == 3 ? 20f : id == 5 ? 30f : 10f;

        // v042 체력 보정 (v040 개편안 2장): EN01 45→50 · EN02 140→160 · EN03 320→360 · EN04 480→640, 6.5→7.5 m/s, 정면 -20→-30% · EN05 1100→1350, 부위 240→280, 보상 60→80
        public static readonly EnemyDef Drone = new EnemyDef { Id = 1, Code = "EN01", Name = "교란 드론", WeakName = "렌즈", Hp = 26f, Speed = 11f, Reward = 8f, UnlockAt = 60f, WeakMul = 1.5f, Size = 0.9f, Light = true, Color = new Color(0.95f, 0.8f, 0.3f) };
        public static readonly EnemyDef Boarder = new EnemyDef { Id = 2, Code = "EN02", Name = "외벽 침투병", WeakName = "추진팩", Hp = 60f, Speed = 8f, Reward = 20f, UnlockAt = 100f, WeakMul = 2.2f, Size = 1.3f, Color = new Color(0.95f, 0.45f, 0.3f) };
        public static readonly EnemyDef Cryo = new EnemyDef { Id = 3, Code = "EN03", Name = "냉각 제압정", WeakName = "질소 탱크", Hp = 170f, Speed = 6.5f, Reward = 28f, UnlockAt = 140f, WeakMul = 2.2f, FrontReduce = 0.35f, Size = 5.2f, Color = new Color(0.55f, 0.85f, 1f) };   // v046 크기 두 배 (모델 ~12m)
        public static readonly EnemyDef Carrier = new EnemyDef { Id = 4, Code = "EN04", Name = "강습 수송선", WeakName = "엔진", Hp = 280f, Speed = 8f, Reward = 40f, UnlockAt = 180f, WeakMul = 2f, FrontReduce = 0.2f, Size = 6.4f, Color = new Color(0.78f, 0.78f, 0.82f) };   // v046 크기 두 배 (모델 ~11.8m)
        public static readonly EnemyDef Gunship = new EnemyDef { Id = 5, Code = "EN05", Name = "궤도 포격함", WeakName = "부위", Hp = 800f, Speed = 3.5f, Reward = 130f, UnlockAt = 240f, PartHp = 170f, Elite = true, Size = 20f, Color = new Color(1f, 0.38f, 0.35f) };   // v046 크기 두 배 (모델 ~32m)
        // v042 EN06 배틀크루저 (중간 보스) · EN06-A 함재 요격기 (v043 배틀크루저 캐터펄트에서만 나옴, 보상 없음)
        public static readonly EnemyDef Battlecruiser = new EnemyDef { Id = 6, Code = "EN06", Name = "배틀크루저", WeakName = "반응로", Hp = 9000f, Speed = 1.6f, Reward = 400f, UnlockAt = 450f, WeakMul = 2.5f, Elite = true, Size = 58f, Color = new Color(0.95f, 0.62f, 0.64f) };   // v043 크기 두 배 · v047 새 모델 ~114m (48 → 58)
        public static readonly EnemyDef Fighter = new EnemyDef { Id = 7, Code = "EN06A", Name = "함재 요격기", WeakName = "", Hp = 42f, Speed = 15f, Reward = 0f, UnlockAt = 9999f, Size = 4.4f, Light = true, Color = new Color(0.95f, 0.62f, 0.64f) };   // v047 모델 두 배 (~8.3m) → 크기 4.4
        // v160 군집 자폭정: 약하고 많음 (한 무리 12~24기)
        public static readonly EnemyDef Swarm = new EnemyDef { Id = 11, Code = "EN10", Name = "군집 자폭정", WeakName = "", Hp = 16f, Speed = 13f, Reward = 2f, UnlockAt = 15f, Size = 2f, Light = true, Color = new Color(1f, 0.66f, 0.36f) };
        public const float SwarmHit = 9f, SwarmPlayerHit = 5f;
        // v160 사용자(12-25): 수송선·제압정이 위협은 약한데 개인 화기로 잡기 너무 힘듦 → 전체로 덜 단단하게(체력 약 절반 · 정면 장갑 60/30 → 35/20%) · 대신 수를 늘림
        public static readonly EnemyDef[] All = { Drone, Boarder, Cryo, Carrier, Gunship, Battlecruiser, Swarm };

        // 행동 수치
        public const float DroneDps = 10f, DronePower = 15f;                         // 부착 1기당 피해·동력 수요
        public const float CutDps = 22f, WallSpeed = 4f, EngageRange = 20f, BurstRange = 18f, BurstEvery = 2f;
        public const float BoltDamage = 8f, BoltSpeed = 55f;                         // PR01
        public const float PackBlastR = 4f, PackBlastDmg = 60f;                      // 침투병 약점 처치 폭발
        public const float BoarderGrace = 9f;
        public const float DroneStandoff = 1.8f, BoarderStandoff = 1.1f;             // v069 겉면에서 떨어지는 거리                                        // v052 처음 붙은 뒤 절단 준비 (피해 없음, OR-10N 경고)
        public const float CryoDps = 15f, CryoCut = 0.5f, CryoTime = 3f, CryoStand = 28f, CryoRing = 50f;
        public const float DropHeight = 9f;   // v046 수송선이 두 배라 6 → 9m (선체가 모듈에 묻히지 않게)
        public const float OrbitR = 85f, PatternA = 10f, PatternB = 18f, AimTime = 3.5f, RailDamage = 140f, PartBonus = 200f, ThrusterBrokenMul = 1.4f;
        public const float RocketHp = 20f, RocketSpeed = 28f, RocketDamage = 35f, RocketRadius = 3f;   // PR02
        // 포탑 상성: 대물 저격 줄기(TR032…) ×1.35 vs EN03~05, 유탄·박격포 줄기(TR022…·TR031…) ×1.3 vs EN01. 레일건 계열(Fire=Rail)은 정면 장갑 무시
        public const float SniperVsHeavy = 1.35f, SplashVsDrone = 1.3f;

        // v042 EN06 배틀크루저 (v040 개편안 2장 ②) · v043 부위 13곳 · 캐터펄트
        public const float BossFirst = 450f, BossEveryMin = 270f, BossEveryMax = 300f;            // v052 첫 출현 6분 30초 → 7분 30초, 그 뒤 4분 30초~5분마다
        public const float BossQuiet = 30f, BossLull = 75f, BossHeavyGap = 150f;                  // v052 보스 앞 공백: 30초 안 이벤트 없음 · 75초 안 작은 폭풍만 · 150초 안 엘리트·수송선 없음
        public const float FirstBossHp = 0.8f;                                                    // v052 첫 등장 체력 80% · 요격기 4기
        public const int FirstBossFighters = 4;
        public const float BossTurn = 7f;   // v050 배틀크루저 기수 회전 (°/초)
        public const float BossOrbitR = 135f, BossAlt = 56f, BossApproach = 8f, BossDebrisInterval = 1.8f;   // v128 함체 1.5배 → 반경 85 → 110m · 높이 34 → 45m · v220 2.25배 → 135m · 56m (겉면까지 거리는 비슷하게)   // v046 정거장보다 32m 위 (v047 함체가 높아져 34m), 수평 반경 85m를 갑판을 위로 선회 · 다가올 때 8 m/s · 있는 동안 소형 데브리 1.8초 간격
        public const float BossSpawnDist = 300f;                                                  // v046 수평 230m 밖에서 날아 들어옴 (전술 뷰 화면 끝에서 보이게)
        public const float BossArmor = 0.35f;                                                     // 무장 부위(포탑 8 · 포드 2)가 남은 비율 × 35% 만큼 본체 피해 감소
        public const float BossHullHp = 1700f, BossEngineHp = 1300f, BigTurretHp = 560f, SecTurretHp = 280f, CiwsHp = 200f, PodHp = 380f;   // v161 모듈들이 이제 닿으므로 약 1.8배 (본체 2800 → 9000)
        public const float HullBonus = 1000f, EngineBonus = 700f, TurretBonus = 480f, SecBonus = 200f, CiwsBonus = 130f, PodBonus = 340f;   // 부위 파괴 때 본체 피해
        public const float BossSpill = 0.3f;                                                      // 정거장 포탑 피해 중 가장 가까운 부위에 더 가는 몫
        public const float BossEngineOutMul = 0.5f;                                               // 엔진 파괴 → 선회 속도
        public const int WaveSize = 6, HullPlates = 10, DeathPlates = 18;                         // 캐터펄트 편대 6기 (= 유지 대수) · 판재 잔해 장수
        public const float FirstWave = 6f, WaveGap = 1f, CatapultTime = 1.9f;                     // 첫 편대 (궤도 도착 후) · 2초 간격 · 통로를 달리는 시간
        public const float RefillEvery = 7f, ReadyTime = 3f;                                     // v047 6기보다 적으면 10초에 한 대 · 발진 전 유도등이 깜빡이는 시간 (v048 격납고 해치는 늘 열림 = 모델 자세)
        public const float BossWreckAge = 30f;                                                    // 함체 중간 조각은 30초 안팎에 불붙어 사라짐
        public const float SweepEvery = 16f, SweepWarn = 4f, SweepTime = 1.2f, SweepDamage = 150f, SweepPlayerHit = 30f;
        public const float SecEvery = 9f, SecDamage = 8f;                                         // 부포: 9초마다 PR01 2발
        public const int SecShots = 2, CiwsBurst = 6;
        public const float CiwsRange = 140f, CiwsEvery = 4f, CiwsDamage = 4f;   // v128 85 → 110m (선회 반경과 같이)                      // CIWS: 85m 안 1인칭 플레이어에 4초마다 6연사
        public const float PodEvery = 11f;
        public const int PodRockets = 3;
        public const float ReactorWeak = 2.5f;
        // EN06-A: 순항 15 m/s → 35m 안에서 10 m/s, PR04 플라즈마 5연발 (각 9, 45 m/s)
        public const float FighterAttack = 10f, FighterEngage = 35f, PlasmaDamage = 9f, PlasmaSpeed = 45f;
        public const float FighterAccel = 12f, FighterDecel = 45f;                                // v050 요격기 가속 · 감속 (m/s², 사출 직후 큰 속도를 빨리 줄임)
        public const int PlasmaBurst = 5;

        // 경과 시간 배율 (T: 분, 1분까지는 1)
        public const float HpLateFrom = 7f;   // v132 여기(분)부터 느리게 자람 (무한 모드)
        public static float HpMul(float sec)
        {
            float t = sec / 60f;
            return 1f + Tuning.EnemyHpPerMin * Mathf.Clamp(t - 1f, 0f, HpLateFrom - 1f) + Tuning.EnemyHpLatePerMin * Mathf.Max(0f, t - HpLateFrom);   // v108 CSV tuning · v132 두 구간
        }
        // v042 함선 부위(EN05·06)는 시간 배율을 70%만 (저격으로 끊을 수 있게)
        public static float PartMul(float hpMul) => 1f + (hpMul - 1f) * 0.7f;
        public static float DmgMul(float sec) => 1f + Tuning.EnemyDmgPerMin * Mathf.Max(0f, sec / 60f - 1f);
    }

    // 약점(-1)·포격함 부위(0~2) 콜라이더. 1인칭 사격만 이걸 봄 (포탑은 레이를 안 씀 → 본체 ×1.0)
    public class Weakpoint : MonoBehaviour
    {
        public Enemy Owner;
        public int Part = -1;
        public float Mul = 1f;
    }

    public abstract class Enemy : Debris
    {
        public EnemyDef Def { get; private set; }
        public float DmgMul { get; private set; } = 1f;
        public override TargetKind Kind => TargetKind.Enemy;
        public override Vector3 Velocity => vel;
        public override bool Threat => hp > 0f;
        public override string Label => Def.Name;
        public override bool Elite => Def.Elite;
        public virtual string Status => "";

        public static string LastKillText { get; private set; } = "";
        public static float LastKillTime { get; private set; } = -99f;
        // 함선 부위 파괴 알림 (EN05·06 공통, v042 EnemyGunship에서 옮김)
        public static string LastPartText { get; protected set; } = "";
        public static float LastPartTime { get; protected set; } = -99f;

        private static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEnemyStatics() { LastKillText = ""; LastKillTime = -99f; LastPartText = ""; LastPartTime = -99f; mats.Clear(); skinMeshes.Clear(); skinMats.Clear(); nozzleMats.Clear(); }

        private static readonly Dictionary<string, Mesh> skinMeshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> skinMats = new Dictionary<string, Material>();

        protected static readonly Color Dark = new Color(0.22f, 0.23f, 0.26f);
        protected static readonly Color Steel = new Color(0.45f, 0.47f, 0.52f);
        protected Vector3 vel, knock;
        protected float hpMul = 1f;
        protected bool weakKill;   // 약점으로 처치됨 (침투병 추진팩 폭발)

        // v050 warp: 도약 진입 연출 (하늘에서 '띡' 생기지 않게). 모함·수송선이 내보내는 것(요격기 사출·침투병 투하)은 false
        public static T Spawn<T>(EnemyDef def, Station st, Vector3 pos, Quaternion rot, float hpMul, float dmgMul, bool warp = true) where T : Enemy
        {
            var go = new GameObject(def.Code + " " + def.Name);
            go.transform.SetPositionAndRotation(pos, rot);
            if (NetWorld.Ghosting)   // v182 손님: 적은 방장만 만듦 → 부른 쪽이 쓰다 버릴 껍데기
            {
                go.SetActive(false);
                T g = go.AddComponent<T>();
                g.Def = def; g.station = st; g.rb = go.AddComponent<Rigidbody>(); g.rb.isKinematic = true;
                Destroy(go);
                return g;
            }
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            T e = go.AddComponent<T>();
            e.rb = body;
            e.Def = def;
            e.station = st;
            e.hpMul = hpMul;
            e.DmgMul = dmgMul;
            e.hp = e.maxHp = def.Hp * hpMul;
            e.Size = def.Size;
            e.burstColor = def.Color;
            e.Build();
            GB.SetLayer(go, GB.DebrisLayer);
            if (!(e is EnemyBattlecruiser)) EnemyTint.Apply(go);   // v127 테두리 붉게 · v128 배틀크루저는 뺌 (사용자: 계속 보고 있어야 해서 눈이 아픔)
            if (warp) WarpIn.Play(e.transform, def.Size, def.Color, def.Size >= 30f ? 1.6f : 0.75f);
            e.warped = warp;
            NetWorld.Track(e);
            return e;
        }

        // ── v182 멀티 ──
        private bool warped;
        public override bool NetFast => true;
        public virtual byte NetState { get => 0; set { } }              // 지금 하는 일 (붙음 · 절단 · 소사 …) — 자리 묶음에 같이 실림
        public virtual void NetEvent(byte code, float[] a) { }           // 큰 적의 한 번뿐인 일 (방장이 알림)
        public const byte EvPart = 1, EvMove = 2, EvEngage = 3, EvPhase = 4, EvSweep = 5, EvAim = 6;
        public override void NetWrite(System.IO.BinaryWriter w, bool late)
        {
            w.Write(hpMul); w.Write(DmgMul); w.Write(warped && !late);
            w.Write((byte)((InTransit ? 1 : 0) | (Raiding ? 2 : 0)));
            if (!InTransit) return;
            NetWorld.V3(w, vel.sqrMagnitude > 0.01f ? vel : transitV0); NetWorld.V3(w, transitEntry); w.Write(transitStart + transitTime - Time.time);
        }
        public virtual void NetRead(System.IO.BinaryReader r)
        {
            int f = r.ReadByte();
            if ((f & 1) != 0) { Vector3 v0 = NetWorld.V3(r), to = NetWorld.V3(r); Launch(v0, to, r.ReadSingle()); }
            if ((f & 2) != 0) Raid(EscortShip.Now);
        }
        // 손님 쪽: 생각은 돌리되(광선·조준선·불꽃) 자리와 방향은 방장 것
        private void NetFixed(float dt)
        {
            if (station.Dead) { vel = Vector3.zero; return; }
            if (!Stunned && !InTransit) { if (Raiding) RaidThink(dt); else Think(dt); }
            if (this == null || hp <= 0f) return;
            vel = netVel;
            NetFollow(dt);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, netRot, 1f - Mathf.Exp(-12f * dt)));
        }
        // 없어지기: 손님은 방장이 알려 줄 때만
        protected void Leave() { if (!Puppet) Destroy(gameObject); }
        protected StationSection Nearest()
        {
            StationSection best = station.Core;
            float bd = float.MaxValue;
            foreach (StationSection s in station.Sections) { if (s == null || s.State == SectionState.Lost) continue; float d = (s.Center - Pos).sqrMagnitude; if (d < bd) { bd = d; best = s; } }
            return best;
        }
        // 부위 맞힘: 손님이면 방장에게
        protected bool Part(int i, float dmg)
        {
            if (NetWorld.Muted) return false;
            if (!Puppet) return HitPart(i, dmg);
            if (NetWorld.Mine) NetWorld.SendPart(this, i, dmg);
            return false;
        }
        public void NetPartHit(int i, float dmg) => HitPart(i, dmg);

        protected abstract void Build();
        protected abstract Vector3 Think(float dt);   // 원하는 속도 (감속·넉백 전)
        protected Vector3 Pos => rb.position;

        // v125 적 모함 발진: 모함 함수(캐터펄트 끝)·옆구리에서 v0로 튀어나와 time초 동안 진입점(entry)으로 (속도는 v0 → 평소 속도로 줄어듦) → 그 뒤 평소 생각(Think)
        //  날아오는 동안은 정거장에서 멀어도 지우지 않음 (모함이 260m 밖)
        private float transitStart = -1f, transitTime;
        private Vector3 transitEntry, transitV0;
        public bool InTransit => transitStart >= 0f && Time.time < transitStart + transitTime;
        public void Launch(Vector3 v0, Vector3 entry, float time)
        {
            transitV0 = vel = v0;
            transitEntry = entry;
            transitTime = Mathf.Max(0.5f, time);
            transitStart = Time.time;
        }
        // 정거장에서 이만큼 멀어지면 지움 (v125 정박한 모함은 예외)
        protected virtual float KeepRange => 260f;
        // v125 모함이 교전에 들어갈 때 그때 시간 배율로 체력·피해를 다시 잡음 (정박은 판 시작에 생겨 배율 1)
        protected void Rescale(float hpM, float dmgM)
        {
            hpMul = hpM;
            DmgMul = dmgM;
            hp = maxHp = Def.Hp * hpM;
        }

        // ── v148 모함 습격 (EscortShip): 정거장 대신 모함 겉면 한 자리에 붙어 선체를 깎음 · 모함이 없어지면 평소대로 정거장으로 ──
        private EscortShip raid;
        private int raidSpot = -1;
        private float raidTick;
        public bool Raiding => raid != null && raid.Alive;
        public void Raid(EscortShip s)
        {
            if (s == null || !s.Alive) return;
            raid = s;
            raidSpot = s.Take(transform.position);
        }
        private void EndRaid() { if (raid != null) raid.Release(raidSpot); raid = null; raidSpot = -1; }

        private Vector3 RaidThink(float dt)
        {
            Vector3 p = raid.SpotPos(raidSpot), n = raid.SpotNormal(raidSpot);
            bool small = Def.Size < 2f;
            Vector3 to = p + n * (small ? 1.7f : Def.Size * 0.5f + 16f) - Pos;
            float dist = to.magnitude;
            if (dist > 1.4f)
            {
                Face(to, 240f);
                Vector3 dir = to / dist;
                if (Def.Id == 1 && dist > 10f)   // 드론은 지그재그
                {
                    Vector3 side = Vector3.Cross(dir, Vector3.up);
                    dir = (dir + side.normalized * (Mathf.Sin(Time.time * 2.6f + raidSpot) * 0.7f)).normalized;
                }
                return dir * Mathf.Min(Def.Speed * (small ? 1.25f : dist > 40f ? 2.2f : 1.2f), dist * 1.8f + 0.6f);
            }
            Face(-n, 150f);
            if (this is EnemyCarrier)   // 침투병 둘을 모함에 내리고 자신은 정거장으로
            {
                for (int i = 0; i < 2; i++)
                {
                    EnemyBoarder b = Spawn<EnemyBoarder>(EnemyDefs.Boarder, station, Pos - n * 3f + transform.right * (i == 0 ? -2.4f : 2.4f), rb.rotation, hpMul, DmgMul, false);
                    b.Raid(raid);
                }
                DotFx.Smoke(Pos - n * 3f, -n * 2f, 3f, new Color(0.8f, 0.8f, 0.85f), 0.8f, 1.1f);   // v157 문이 열리며 새는 김
                EndRaid();
                return Vector3.zero;
            }
            if (Time.time >= raidTick)
            {
                raidTick = Time.time + 0.25f;
                raid.Damage(EnemyDefs.RaidDps(Def.Id) * 0.25f * DmgMul, p);
                if (small) { if (Random.value < 0.6f) GrayboxFx.Zap(Pos, p + Random.insideUnitSphere * 0.5f, Def.Color, 0.05f, 0.12f); }
                else
                {
                    Vector3 q = p + Random.insideUnitSphere * 0.4f;
                    DotFx.Beam(Pos + transform.forward * Def.Size * 0.4f, q, 0.26f, Def.Color, 0.26f);
                    DotFx.Spark(q, Pos - q, 1.6f, Def.Color, 4);
                }
            }
            return Vector3.zero;
        }

        private void Transit(float dt)
        {
            float u = Mathf.Clamp01((Time.time - transitStart) / transitTime);
            float sp = Mathf.Lerp(transitV0.magnitude, Def.Speed, u);
            Vector3 to = transitEntry - rb.position;
            Vector3 dir = to.sqrMagnitude > 1f ? to.normalized : (vel.sqrMagnitude > 0.01f ? vel.normalized : transform.forward);
            Vector3 cur = vel.sqrMagnitude > 0.01f ? vel.normalized : dir;
            cur = Vector3.RotateTowards(cur, dir, Mathf.Lerp(1.2f, 4f, u) * dt, 0f);   // 함수 방향에서 진입점 쪽으로 휘어 감
            vel = cur * sp;
            rb.MovePosition(rb.position + vel * dt);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(cur, Mathf.Abs(cur.y) > 0.97f ? Vector3.forward : Vector3.up), 120f * dt));
        }

        protected static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = GB.Lit(c);
            mats[c] = m;
            return m;
        }

        protected GameObject Box(PrimitiveType t, string name, Vector3 pos, Vector3 scale, Color c, bool collider = true, Vector3 euler = default)
            => GB.Prim(t, name, transform, pos, scale, Mat(c), euler, collider);

        // v025 함선 모델: 상자만, 텍스처 없이 색만. 장식은 콜라이더 없이 (맞는 판정은 몸통·약점 묶음 콜라이더)
        protected static readonly Color ShipHull = new Color(0.66f, 0.74f, 0.79f), ShipMid = new Color(0.48f, 0.54f, 0.6f),
            ShipDark = new Color(0.25f, 0.27f, 0.31f), ShipStripe = new Color(0.92f, 0.48f, 0.42f),
            GlowCyan = new Color(0.4f, 1f, 1f), GlowOrange = new Color(1f, 0.6f, 0.2f);
        // 질감 상자에 곱하는 색 (텍스처 바탕이 0.9 정도로 밝아 조금 밝게 잡음)
        protected static readonly Color SkinHull = new Color(0.74f, 0.82f, 0.88f), SkinMid = new Color(0.56f, 0.62f, 0.69f),
            SkinDark = new Color(0.42f, 0.45f, 0.5f), SkinTank = new Color(0.72f, 0.98f, 0.98f),
            SkinStripe = new Color(1f, 0.53f, 0.46f);   // v034 붉은 띠도 질감 상자 (볼트판 텍스처에 붉은색을 곱함)

        protected GameObject Blk(string name, Vector3 pos, Vector3 size, Color c, Transform parent = null, bool collider = false)
            => GB.Prim(PrimitiveType.Cube, name, parent != null ? parent : transform, pos, size, Mat(c), default, collider);

        // v026 질감 상자: 정거장 텍스처(Hull)를 정거장과 같은 밀도(1px = 5cm)로 붙이고 색을 곱함 (흰 바탕 텍스처라 색이 그대로 입혀짐).
        //  면마다 텍스처의 일부를 잘라 씀 (반복 없음 → 텍스처 설정은 그대로). 면이 텍스처보다 크면 그만큼만 늘어남
        protected GameObject SBlk(string name, Vector3 pos, Vector3 size, Hull.Skin skin, Color tint, Transform parent = null, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = SkinBox(size, skin, name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SkinMat(skin, tint);
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        public static Material SkinMat(Hull.Skin skin, Color tint)   // v042 로봇팔도 씀
        {
            string key = skin + "_" + ColorUtility.ToHtmlStringRGB(tint);
            if (skinMats.TryGetValue(key, out Material m) && m != null) return m;
            m = GB.Lit(tint, 0.1f);
            Texture2D tex = Hull.Tex(skin);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            skinMats[key] = m;
            return m;
        }

        // 상자 메시: 면마다 (법선, 가로 u, 세로 v). 옆면은 가로가 앞뒤(긴 띠 텍스처가 몸통을 따라), 위·아래도 가로가 앞뒤. 밖에서 볼 때 안 뒤집힘
        private static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] FaceU = { Vector3.forward, Vector3.back, Vector3.forward, Vector3.forward, Vector3.left, Vector3.right };
        private static readonly Vector3[] FaceV = { Vector3.up, Vector3.up, Vector3.left, Vector3.right, Vector3.up, Vector3.up };

        // v060 큰 면도 정거장 밀도(1px = 5cm)로 텍스처를 반복 (SkinBox는 면이 텍스처보다 크면 늘어나 흐려 보임 — 격납고 겉면)
        public static Mesh SkinBoxTiled(Vector3 size, Hull.Skin skin, string name)
        {
            string key = $"T_{skin}_{size.x:0.00}_{size.y:0.00}_{size.z:0.00}_{name}";
            if (skinMeshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            Texture2D tex = Hull.Tex(skin);
            float tw = tex != null ? tex.width * Hull.Px : 6.4f, th = tex != null ? tex.height * Hull.Px : 1.6f;
            var v = new Vector3[24]; var n = new Vector3[24]; var uv = new Vector2[24]; var t = new int[36];
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 fn = FaceN[f], fu = FaceU[f], fv = FaceV[f];
                float w = Mathf.Abs(Vector3.Dot(size, fu)), hh = Mathf.Abs(Vector3.Dot(size, fv)), d = Mathf.Abs(Vector3.Dot(h, fn));
                for (int k = 0; k < 4; k++)
                {
                    float s = k == 1 || k == 2 ? 1f : 0f, q = k >= 2 ? 1f : 0f;
                    v[f * 4 + k] = fn * d + fu * ((s - 0.5f) * w) + fv * ((q - 0.5f) * hh);
                    n[f * 4 + k] = fn;
                    uv[f * 4 + k] = new Vector2(s * w / tw, q * hh / th);
                }
                int b = f * 4;
                t[f * 6] = b; t[f * 6 + 1] = b + 2; t[f * 6 + 2] = b + 1;
                t[f * 6 + 3] = b; t[f * 6 + 4] = b + 3; t[f * 6 + 5] = b + 2;
            }
            mesh = new Mesh { name = "SkinT_" + key, vertices = v, normals = n, uv = uv, triangles = t };
            mesh.RecalculateBounds();
            skinMeshes[key] = mesh;
            return mesh;
        }

        public static Mesh SkinBox(Vector3 size, Hull.Skin skin, string name)   // v042 로봇팔도 씀
        {
            string key = $"{skin}_{size.x:0.00}_{size.y:0.00}_{size.z:0.00}_{name}";
            if (skinMeshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            Texture2D tex = Hull.Tex(skin);
            float tw = tex != null ? tex.width * Hull.Px : 6.4f, th = tex != null ? tex.height * Hull.Px : 1.6f;
            int pw = tex != null ? tex.width : 128, ph = tex != null ? tex.height : 32;
            var rng = new System.Random(key.GetHashCode());
            var v = new Vector3[24];
            var n = new Vector3[24];
            var uv = new Vector2[24];
            var t = new int[36];
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 fn = FaceN[f], fu = FaceU[f], fv = FaceV[f];
                float w = Mathf.Abs(Vector3.Dot(size, fu)), hh = Mathf.Abs(Vector3.Dot(size, fv)), d = Mathf.Abs(Vector3.Dot(h, fn));
                float uw = Mathf.Min(1f, w / tw), vh = Mathf.Min(1f, hh / th);
                float u0 = Mathf.Round((float)rng.NextDouble() * (1f - uw) * pw) / pw, v0 = Mathf.Round((float)rng.NextDouble() * (1f - vh) * ph) / ph;
                for (int k = 0; k < 4; k++)
                {
                    float s = k == 1 || k == 2 ? 1f : 0f, q = k >= 2 ? 1f : 0f;
                    v[f * 4 + k] = fn * d + fu * ((s - 0.5f) * w) + fv * ((q - 0.5f) * hh);
                    n[f * 4 + k] = fn;
                    uv[f * 4 + k] = new Vector2(u0 + s * uw, v0 + q * vh);
                }
                int b = f * 4;
                t[f * 6] = b; t[f * 6 + 1] = b + 2; t[f * 6 + 2] = b + 1;
                t[f * 6 + 3] = b; t[f * 6 + 4] = b + 3; t[f * 6 + 5] = b + 2;
            }
            mesh = new Mesh { name = "Skin_" + key, vertices = v, normals = n, uv = uv, triangles = t };
            mesh.RecalculateBounds();
            skinMeshes[key] = mesh;
            return mesh;
        }

        // 스스로 빛나는 면 (분사구·방출구): 조명 영향 없는 색
        // v034 분사구·방출구: 정거장 추진기 분사구 텍스처(육각 노즐) + 발광 맵(주황/파랑)을 면 하나에 통째로 (기본 상자 메시는 면마다 UV 0~1)
        private static readonly Dictionary<Hull.Skin, Material> nozzleMats = new Dictionary<Hull.Skin, Material>();
        protected GameObject NozzleGlow(string name, Vector3 pos, Vector3 size, Hull.Skin glow, Transform parent = null)
        {
            if (!nozzleMats.TryGetValue(glow, out Material m) || m == null)
            {
                m = GB.Lit(Color.white, 0.2f);
                Texture2D bt = Hull.Tex(Hull.Skin.HexNozzle);
                if (bt != null) m.SetTexture("_BaseMap", bt);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                Texture2D et = Hull.Tex(glow);
                if (et != null) m.SetTexture("_EmissionMap", et);
                m.SetColor("_EmissionColor", Color.white * 2f);
                nozzleMats[glow] = m;
            }
            return GB.Prim(PrimitiveType.Cube, name, parent != null ? parent : transform, pos, size, m, default, false);
        }

        protected GameObject Glow(string name, Vector3 pos, Vector3 size, Color c, Transform parent = null)
            => GB.Prim(PrimitiveType.Cube, name, parent != null ? parent : transform, pos, size, GB.Unlit(c), default, false);

        // 묶음 (약점·부위): 빈 오브젝트 + 상자 콜라이더. 장식은 이 아래에 (자리는 묶음 기준)
        protected GameObject Group(string name, Vector3 pos, Vector3 colSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = colSize;
            return go;
        }

        protected Weakpoint MakeWeak(GameObject go, int part = -1)
        {
            var w = go.AddComponent<Weakpoint>();
            w.Owner = this;
            w.Part = part;
            w.Mul = Def.WeakMul;
            return w;
        }

        // v037 사용자 블렌더 함선 모델 (Resources/Ships/{코드}.json, ShipModel). 없으면 null → 예전 상자 모델
        //  부품마다 자기 크기 상자 콜라이더 (아주 작은 장식·불빛은 빼고). 맞는 모양이 모델 그대로
        protected List<GameObject> ModelParts()
        {
            List<GameObject> ps = ShipModel.Build(Def.Code, transform);
            if (ps == null) return null;
            foreach (GameObject p in ps)
            {
                Bounds b = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                if (b.size.magnitude < 0.35f || p.name.Contains("Glow")) continue;
                PartCollider(p, b);
            }
            return ps;
        }

        private static void PartCollider(GameObject p, Bounds b)
        {
            BoxCollider bc = p.GetComponent<BoxCollider>();
            if (bc == null) bc = p.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = Vector3.Max(b.size, Vector3.one * 0.12f);
        }

        // 부품 몇 개의 모양 범위 (적 기준 좌표. 부품은 회전 없음)
        protected static Bounds PartBounds(List<GameObject> ps, System.Predicate<GameObject> pick)
        {
            bool any = false;
            var bb = new Bounds();
            foreach (GameObject p in ps)
            {
                if (!pick(p)) continue;
                Bounds b = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                b.center += p.transform.localPosition;
                if (!any) { bb = b; any = true; } else bb.Encapsulate(b);
            }
            return bb;
        }

        // 부품 묶음 (약점·부위): 고른 부품을 빈 오브젝트(가운데 자리) 아래로 옮김. weak면 부품마다 콜라이더 + 약점
        protected GameObject ModelGroup(string name, List<GameObject> ps, System.Predicate<GameObject> pick, bool weak, int part = -1)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.transform.localPosition = PartBounds(ps, pick).center;
            foreach (GameObject p in ps)
            {
                if (!pick(p)) continue;
                p.transform.SetParent(g.transform, true);
                if (!weak) continue;
                PartCollider(p, p.GetComponent<MeshFilter>().sharedMesh.bounds);
                MakeWeak(p, part);
            }
            return g;
        }

        // v047 마디가 흐르는 빔 (단색 선은 눈이 아픔) · aim = 조준·예고선 (v049 흐르는 점선은 멀리서 도트 화면에 끊긴 계단처럼 보여 → 흐린 가장자리 실선, 깜빡임은 쓰는 쪽에서)
        protected LineRenderer NewLine(string name, Color c, float w, bool aim = false)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.transform.SetParent(transform, false);
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = lr.endWidth = w;
            if (aim) BeamTex.Apply(lr, BeamTex.Style.Soft, c);
            else BeamTex.Apply(lr, BeamTex.Style.Beam, c, Mathf.Clamp(w * 5f, 0.8f, 8f), 2.5f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            lr.gameObject.AddComponent<MinLine>();   // v157 멀리서 한 점보다 가늘어져 끊기지 않게
            return lr;
        }

        protected void Face(Vector3 dir, float degPerSec)
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            Vector3 up = Mathf.Abs(dir.normalized.y) > 0.97f ? transform.forward : Vector3.up;
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir, up), degPerSec * Time.fixedDeltaTime));
        }

        // v059 EMP 무력화: 생각(이동·사격)을 멈추고 떠밀려 감 · 푸른 전기 · 대형 함선(30m+)은 30%만
        private float stunUntil = -99f, nextStunFx;
        public bool Stunned => Time.time < stunUntil;
        public void Stun(float time)
        {
            if (hp <= 0f) return;
            NetWorld.SendEffect(this, NetWorld.Fx.Stun, time);
            stunUntil = Mathf.Max(stunUntil, Time.time + time * (Def.Size >= 30f ? 0.3f : 1f));
        }

        protected override void FixedUpdate()
        {
            if (station == null || hp <= 0f) return;
            if (Puppet) { NetFixed(Time.fixedDeltaTime); return; }   // v182
            if (station.Dead) { vel = Vector3.zero; return; }
            float dt = Time.fixedDeltaTime;
            if (Stunned)
            {
                knock = Vector3.MoveTowards(knock, Vector3.zero, 8f * dt);
                vel = Vector3.Lerp(vel, knock, 2f * dt);
                rb.MovePosition(AvoidRadius > 0f ? Unblock(rb.position, ref vel, dt) : rb.position + vel * dt);
                if (Time.time >= nextStunFx)
                {
                    nextStunFx = Time.time + 0.12f;
                    float s = Mathf.Clamp(Size, 1f, 20f);
                    Vector3 p0 = rb.position + Random.insideUnitSphere * s * 0.5f;
                    GrayboxFx.Zap(p0, p0 + Random.onUnitSphere * s * 0.4f, new Color(0.45f, 0.78f, 1f), 0.05f * Mathf.Sqrt(s), 0.08f);
                }
                return;
            }
            if (InTransit) { Transit(dt); return; }   // v125 모함에서 발진해 날아오는 중
            Vector3 want = Raiding ? RaidThink(dt) : Think(dt);   // v148
            if (this == null || hp <= 0f) return;
            knock = Vector3.MoveTowards(knock, Vector3.zero, 8f * dt);
            vel = want * (1f - SlowNow * SlowMul) + knock;
            rb.MovePosition(AvoidRadius > 0f ? Unblock(rb.position, ref vel, dt) : rb.position + vel * dt);
            float keep = Raiding ? 600f : KeepRange;
            if ((rb.position - station.transform.position).sqrMagnitude > keep * keep) Destroy(gameObject);
        }

        // ── v070 정거장 모듈을 뚫지 않음 (교란 드론·외벽 침투병) ──
        //  움직임은 키네마틱(MovePosition)이라 물리가 막지 않음 → 직접: 앞을 구로 훑어 벽이면 벽을 따라 미끄러지고,
        //  다음 자리가 모듈과 겹치면 바깥으로 밀어냄 (겹친 모듈의 가장 가까운 점에서 반지름만큼 · 속에 들어갔으면 모듈 가운데 반대쪽으로)
        protected virtual float AvoidRadius => 0f;
        private static readonly Collider[] avoidBuf = new Collider[24];
        protected Vector3 Unblock(Vector3 from, ref Vector3 v, float dt)
        {
            float r = AvoidRadius, sp = v.magnitude;
            if (sp > 0.01f && Physics.SphereCast(from, r, v / sp, out RaycastHit h, sp * dt + 0.3f, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                float into = Vector3.Dot(v, h.normal);
                if (into < 0f) v -= h.normal * into;   // 벽 따라 미끄러짐
                if (v.sqrMagnitude < sp * sp * 0.04f)    // 정면으로 막힘 → 옆·위로 비켜 감
                {
                    Vector3 side = Vector3.Cross(h.normal, Vector3.up);
                    if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(h.normal, Vector3.right);
                    v = (side.normalized + Vector3.up * 0.4f).normalized * sp;
                }
            }
            Vector3 next = from + v * dt;
            int n = Physics.OverlapSphereNonAlloc(next, r, avoidBuf, GB.StationMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = avoidBuf[i];
                if (c == null) continue;
                Vector3 cp = c.ClosestPoint(next), d = next - cp;
                float m = d.magnitude;
                if (m > 1e-4f) { if (m < r) next += d / m * (r - m); }
                else
                {
                    Vector3 o = next - c.bounds.center;
                    next += (o.sqrMagnitude > 1e-4f ? o.normalized : Vector3.up) * (r * 0.5f + 0.15f);   // 속에 있음: 몇 프레임에 걸쳐 밖으로
                }
            }
            return next;
        }

        protected override void OnCollisionEnter(Collision c) { }

        // 넉백: 세게 맞으면(산탄 포탑·트렌치건) 붙어 있던 외벽에서 떨어짐
        //  v159 클수록 덜 밀리고 엘리트·보스는 안 밀림 (예전 = 대형 포탑 개틀링이 초당 16~24m/s씩 밀어 배틀크루저가 궤도 밖으로 나가고 패턴도 멈춤)
        protected virtual float SlowMul => Def.Elite ? 0.5f : 1f;
        public override void Knock(Vector3 dv)
        {
            if (Def.Elite || NetWorld.SendEffect(this, NetWorld.Fx.Knock, dv.x, dv.y, dv.z)) return;
            knock += dv * Mathf.Min(1f, 2.5f / Mathf.Max(0.1f, Size));
            if (knock.magnitude >= 4f && !Puppet) Dislodge();
        }

        protected virtual void Dislodge() { }

        // ── 피해 ──
        protected virtual float BodyMul => 1f;
        public override bool Hit(float dmg) => TakeDamage(dmg * BodyMul);

        protected bool Front(Vector3 from) => Def.FrontReduce > 0f && Vector3.Angle(transform.forward, from - transform.position) < Def.FrontAngle * 0.5f;

        public override bool HitFrom(float dmg, Vector3 from, TechNode n)
        {
            float m = 1f;
            if (n != null && n.Code != null)
            {
                if (n.Code.StartsWith("TR032") && Def.Id >= 3) m *= EnemyDefs.SniperVsHeavy;
                if ((n.Code.StartsWith("TR022") || n.Code.StartsWith("TR031")) && Def.Id == 1) m *= EnemyDefs.SplashVsDrone;
            }
            if (Front(from) && (n == null || n.Fire != FireStyle.Rail)) m *= 1f - Def.FrontReduce;
            return Hit(dmg * m);
        }

        // 1인칭: 약점은 장갑 무시 × 약점 배율, 부위는 부위 내구도, 본체 정면은 장갑 (레일건은 60% 관통)
        public override bool HitFp(float dmg, Collider col, Vector3 from, WeaponDef w)
        {
            if (Def.Light) dmg *= w.LightMul;   // v042 경장갑: K-44 ×1.2
            Weakpoint wp = col != null ? col.GetComponent<Weakpoint>() : null;
            if (wp != null && wp.Owner == this)
            {
                if (wp.Part >= 0) return Part(wp.Part, dmg * w.PartMul);   // v042 레일건: 함선 부위 ×1.45
                weakKill = true;
                bool k = Hit(dmg * w.WeakMul(wp.Mul));
                weakKill = false;
                return k;
            }
            float m = Front(from) ? 1f - Def.FrontReduce * (1f - w.ArmorPierce) : 1f;
            return Hit(dmg * m);
        }

        protected virtual bool HitPart(int part, float dmg) => false;

        protected override void Die()
        {
            GoneBy = 1; KilledBy = NetWorld.Killer;
            if (station != null && !station.Dead && Def.Reward > 0f) station.EarnHe3(Def.Reward);   // v079 채굴량에 셈
            LastKillText = Def.Reward > 0f ? $"{Def.Name} 격추 +{Def.Reward:0} He-3" : $"{Def.Name} 격추";
            LastKillTime = Time.time;
            if (station != null) station.AddEnemyKill();   // v052 결과 창: 적 격추 (누가 잡았든)
            EndRaid();   // v148
            Sfx.Explode(transform.position, Size);   // v052
            OnDie();
            KillFx();   // v157 크기에 맞춘 3D 폭발 · 큰 적은 곳곳이 뒤이어 터짐 (예전 = 단색 네모 + 2D 그림)
            Shatter();
            Destroy(gameObject);
        }

        protected virtual void OnDie() { }
        protected virtual void KillFx() => DotFx.Kill(transform.position, Size);
        // v025: 상자 조각으로 흩어짐 · v043 큰 조각은 판재 잔해
        protected virtual void Shatter() => ShardFx.Shatter(transform, Velocity, Size);

        // ── 정거장 표적 ──
        // order 순서로 가장 가까운 멀쩡한(잃지 않은) 모듈. 없으면 코어
        protected StationSection Pick(ModuleType a, ModuleType b = ModuleType.Command, ModuleType c = ModuleType.Command)
        {
            ModuleType[] order = { a, b, c };
            Vector3 p = Pos;
            foreach (ModuleType t in order)
            {
                StationSection best = null;
                float bd = float.MaxValue;
                foreach (StationSection s in station.Sections)
                {
                    if (s == null || s.Type != t || s.State == SectionState.Lost) continue;
                    float d = (s.Center - p).sqrMagnitude;
                    if (d < bd) { bd = d; best = s; }
                }
                if (best != null) return best;
            }
            return station.Core;
        }

        // 모듈 겉면 한 점 (dir 쪽 바깥에서 안으로 쏴서 그 모듈에 맞은 곳). 못 찾으면 가운데에서 dir 쪽 2m
        protected static bool Surface(StationSection s, Vector3 dir, out Vector3 p, out Vector3 n)
        {
            Vector3 c = s.Center;
            for (int i = 0; i < 6; i++)
            {
                Vector3 d = (i == 0 ? dir : dir + Random.insideUnitSphere * 0.6f).normalized;
                if (Physics.Raycast(c + d * 30f, -d, out RaycastHit h, 30f, GB.StationMask, QueryTriggerInteraction.Ignore)
                    && h.collider.GetComponentInParent<StationSection>() == s
                    && !Physics.CheckSphere(h.point + h.normal * 1.6f, 0.9f, GB.StationMask, QueryTriggerInteraction.Ignore))   // v069 틈새(다른 모듈에 가린 자리)는 뺌 → 밖에서 쏠 수 있게
                {
                    p = h.point;
                    n = h.normal;
                    return true;
                }
            }
            // v069 못 찾으면 모듈 범위 상자 겉면 (예전: 가운데에서 2m = 모듈 속에 박힘)
            n = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            Bounds b = s.WorldBounds;
            p = b.ClosestPoint(c + n * 100f);
            return false;
        }

        protected static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }
    }

    // EN01 교란 드론: 지그재그 접근 → 모듈 외벽에 부착. 1기당 10/s + 정거장 동력 수요 +15. 렌즈 약점 ×1.5
    public class EnemyDrone : Enemy
    {
        public bool Latched => state == 1;
        public StationSection Target => target;
        public override byte NetState
        {
            get => (byte)state;
            set
            {
                if (value == state) return;
                if (value == 1) { target = Nearest(); Surface(target, Pos - target.Center, out spot, out normal); nextTick = Time.time + 0.25f; }
                state = value;
            }
        }
        public override string Status => Latched ? "부착" : "접근";

        private int state;   // 0 접근 1 부착
        private StationSection target;
        private Vector3 spot, normal;
        private float phase, nextTick;

        private readonly List<Transform> limbs = new List<Transform>();   // v084 파괴될 때 떨어져 나가는 부위 (카메라 머리 · 다리 4)

        protected override void Build()
        {
            phase = Random.value * 10f;
            // v080 사용자 블렌더 모델 (네 다리 거미형 · 앞 위 카메라 머리 = 약점 렌즈) · 재질은 진영 색으로 바꿔 내보냄
            List<GameObject> ps = ModelParts();
            if (ps != null)
            {
                limbs.Add(ModelGroup("Lens", ps, p => p.name == "Camera", true).transform);
                foreach (GameObject p in ps) if (p.name.StartsWith("Leg")) limbs.Add(p.transform);
                return;
            }
            Box(PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(0.9f, 0.32f, 0.9f), Steel);
            for (int i = 0; i < 4; i++)
            {
                Vector3 o = new Vector3(i % 2 == 0 ? -0.62f : 0.62f, 0.08f, i < 2 ? -0.62f : 0.62f);
                Box(PrimitiveType.Cylinder, "Rotor", o, new Vector3(0.5f, 0.02f, 0.5f), Dark, false);
            }
            MakeWeak(Box(PrimitiveType.Sphere, "Lens", new Vector3(0f, -0.02f, 0.5f), Vector3.one * 0.34f, Def.Color));
        }

        protected override Vector3 Think(float dt)
        {
            if (state == 1)
            {
                if (target == null || target.State == SectionState.Lost) { state = 0; target = null; return Vector3.zero; }
                if (Time.time >= nextTick)
                {
                    nextTick = Time.time + 0.25f;
                    target.Damage(EnemyDefs.DroneDps * 0.25f * DmgMul, spot, spot - Pos, 0.6f);
                    if (Random.value < 0.4f) GrayboxFx.Zap(Pos, spot + Random.insideUnitSphere * 0.4f, Def.Color, 0.04f, 0.1f);
                }
                return Vector3.zero;
            }
            if (target == null || target.State == SectionState.Lost || Time.time - chosenAt > 12f) Choose();   // v070 12초 안에 못 붙으면(막힘) 다른 자리
            Vector3 to = spot + normal * EnemyDefs.DroneStandoff - Pos;   // v069 겉면에서 1.8m 떠서 광선으로 갉음 (예전 0.4m: 모듈에 박혀 밖에서 못 맞힘)
            float dist = to.magnitude;
            if (dist < 0.5f && !Puppet)
            {
                state = 1;
                nextTick = Time.time + 0.25f;
                rb.MoveRotation(Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up));
                return Vector3.zero;
            }
            Vector3 dir = to / dist;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right;
            float zig = dist > 8f ? Mathf.Sin(Time.time * 2.6f + phase) * 0.8f : 0f;
            Face(dir, 360f);
            return (dir + side * zig).normalized * Mathf.Min(Def.Speed, dist * 2.5f + 0.5f);
        }

        // 요격 → 방어 → 로봇팔 순서로 가장 가까운 모듈, 드론 쪽 겉면
        private float chosenAt;
        private void Choose()
        {
            chosenAt = Time.time;
            target = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.RobotArm);
            Vector3 d = Pos - target.Center + Random.insideUnitSphere * 3f;
            Surface(target, d, out spot, out normal);
        }

        protected override void Dislodge() { if (state == 1) state = 0; }
        protected override float AvoidRadius => 0.75f;   // v070

        // v084 머리·다리가 떨어져 날아가고 몸통만 조각남
        protected override void Shatter()
        {
            LimbFx.Detach(limbs, transform.position, Velocity, Size);
            base.Shatter();
        }
    }

    // EN02 외벽 침투병: 진입 → 추진기 아래 착지 → 절단 22/s. 플레이어가 20m 안이면 PR01 3점사(2초마다, 18m). 추진팩 약점 ×2.2 → 약점 처치 시 반경 4m 60 폭발
    public class EnemyBoarder : Enemy
    {
        public override string Status => state == 2 ? (Time.time < graceUntil ? $"절단 준비 {graceUntil - Time.time:0}초" : "절단") : state == 3 ? "교전" : "진입";
        public StationSection Target => target;
        public override byte NetState
        {
            get => (byte)state;
            set
            {
                if (value == state) return;
                if (value >= 2 && state < 2)
                {
                    target = Nearest();
                    Surface(target, Pos - target.Center, out spot, out normal);
                    if (graceUntil < 0f) graceUntil = Time.time + EnemyDefs.BoarderGrace;
                }
                state = value;
            }
        }

        private int state;   // 0 비행 진입 1 외벽 이동(4 m/s) 2 절단 3 플레이어 교전
        private StationSection target;
        private Vector3 spot, normal;
        private float nextTick, nextBurst, nextRound, nextLos;
        private float graceUntil = -1f, nextPrep;   // v052 붙은 뒤 절단 준비 (알파 검토 Q02: 코어가 16초에 녹던 문제)
        private static float lastWarn = -99f;
        private int roundsLeft;
        private bool blocked;
        private Transform muzzle;
        private readonly List<Transform> limbs = new List<Transform>();   // v084 파괴될 때 떨어져 나가는 부위 (머리 · 왼팔 · 오른팔+절단기 · 다리 2)

        protected override void Build()
        {
            // v080 사용자 블렌더 모델 (인간형 · 등 추진팩 = 약점 · 오른팔 절단기 끝에서 3점사)
            List<GameObject> ps = ModelParts();
            if (ps != null)
            {
                GameObject cut = ps.Find(p => p.name == "Cutter");
                muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(cut != null ? cut.transform : transform, false);
                if (cut != null)
                {
                    Bounds cb = cut.GetComponent<MeshFilter>().sharedMesh.bounds;
                    muzzle.localPosition = new Vector3(cb.center.x, cb.min.y, cb.center.z);   // 절단기 아래 방출구
                }
                else muzzle.localPosition = new Vector3(0.38f, 0f, 0.4f);
                ModelGroup("JetPack", ps, p => p.name == "Back", true);
                limbs.Add(ModelGroup("ArmRight", ps, p => p.name == "ArmR" || p.name == "Cutter", false).transform);   // 절단기는 오른팔과 같이
                foreach (GameObject p in ps) if (p.name == "Head" || p.name == "ArmL" || p.name.StartsWith("Leg")) limbs.Add(p.transform);
                return;
            }
            Box(PrimitiveType.Cube, "Body", new Vector3(0f, 0f, 0f), new Vector3(0.7f, 1.1f, 0.5f), new Color(0.42f, 0.46f, 0.4f));
            Box(PrimitiveType.Cube, "Helmet", new Vector3(0f, 0.75f, 0.05f), new Vector3(0.45f, 0.4f, 0.45f), Steel, false);
            Box(PrimitiveType.Cube, "Visor", new Vector3(0f, 0.77f, 0.28f), new Vector3(0.34f, 0.14f, 0.04f), new Color(1f, 0.55f, 0.25f), false);
            GameObject gun = Box(PrimitiveType.Cube, "Rifle", new Vector3(0.38f, 0.1f, 0.4f), new Vector3(0.12f, 0.14f, 0.8f), Dark, false);
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(gun.transform, false);
            muzzle.localPosition = new Vector3(0f, 0f, 0.55f);
            MakeWeak(Box(PrimitiveType.Cube, "JetPack", new Vector3(0f, 0.15f, -0.42f), new Vector3(0.6f, 0.7f, 0.36f), Def.Color));
        }

        protected override float AvoidRadius => 0.6f;   // v070 정거장 모듈을 뚫지 않음

        // v084 머리·팔·다리가 떨어져 날아가고 몸통만 조각남
        protected override void Shatter()
        {
            LimbFx.Detach(limbs, transform.position, Velocity, Size);
            base.Shatter();
        }

        protected override Vector3 Think(float dt)
        {
            if (target == null || target.State == SectionState.Lost)
            {
                bool onWall = state >= 1;
                Choose();
                state = onWall ? 1 : 0;   // 붙어 있었으면 외벽을 따라 다음 자리로 (느리게)
            }
            if (state >= 2)
            {
                IPlayerTarget pl = PlayerTargets.Near(Pos);
                float r = state == 3 ? EnemyDefs.EngageRange + 3f : EnemyDefs.EngageRange;
                bool near = pl != null && pl.Exposed && (pl.Pos - Pos).sqrMagnitude < r * r;   // v055 탑승 중(사령부 안)이면 안 노림
                if (near && state == 2) { nextBurst = Mathf.Max(nextBurst, Time.time + 0.4f); roundsLeft = 0; }
                state = near ? 3 : 2;
                if (state == 2)
                {
                    Face(-normal, 180f);
                    if (Time.time < graceUntil)
                    {
                        // 절단 준비: 흰 불티만 가끔 (피해 없음)
                        if (Time.time >= nextPrep)
                        {
                            nextPrep = Time.time + 0.5f;
                            DotFx.Spark(spot, normal, 0.45f, new Color(0.6f, 0.85f, 1f), 2);
                        }
                    }
                    else if (Time.time >= nextTick)
                    {
                        nextTick = Time.time + 0.25f;
                        target.Damage(EnemyDefs.CutDps * 0.25f * DmgMul, spot, -normal, 0.6f);
                        DotFx.Spark(spot, normal, 1f, new Color(1f, 0.75f, 0.3f), 4);   // v157 절단 불똥
                    }
                }
                else Engage(pl);
                return Vector3.zero;
            }
            // 비행 진입: 외벽 6m 앞까지 (정거장에 가리면 같은 높이로 바깥을 돌아서) → 외벽 이동(4 m/s)으로 붙음
            Vector3 c = station.transform.position;
            Vector3 goal = state == 0 ? spot + normal * 6f : spot + normal * EnemyDefs.BoarderStandoff;   // v069 0.7 → 1.1m (몸이 모듈에 안 박히게)
            if (state == 0 && Time.time >= nextLos)
            {
                nextLos = Time.time + 0.4f;
                blocked = Physics.Linecast(Pos, goal, GB.StationMask, QueryTriggerInteraction.Ignore);
            }
            if (state == 0 && blocked) goal = c + Flat(goal - c) * 30f + Vector3.up * (Pos.y - c.y);
            Vector3 to = goal - Pos;
            float dist = to.magnitude;
            if (Puppet) return Vector3.zero;   // v182 붙고 떨어지는 때는 방장이 알림
            if (state == 1 && dist < 0.5f)
            {
                state = 2;
                // v052 처음 붙을 때만 유예 (외벽을 따라 다음 자리로 옮겨 가면 바로 절단)
                if (graceUntil < 0f)
                {
                    graceUntil = Time.time + EnemyDefs.BoarderGrace;
                    if (Time.time - lastWarn > 6f)
                    {
                        lastWarn = Time.time;
                        Companion.Warn($"외벽 침투병 착지: {target.DisplayName}. {EnemyDefs.BoarderGrace:0}초 뒤 절단 시작. 떼어 내십시오.");
                    }
                }
                nextTick = Mathf.Max(graceUntil, Time.time + 0.25f);
                return Vector3.zero;
            }
            if (state == 0 && !blocked && dist < 1f) state = 1;
            Face(state == 1 ? -normal : to, 300f);
            float spd = state == 1 ? EnemyDefs.WallSpeed : Def.Speed;
            return to / dist * Mathf.Min(spd, dist * 3f + 0.5f);
        }

        // 3점사: 2초마다, 18m 안일 때만
        private void Engage(IPlayerTarget pl)
        {
            Vector3 to = pl.Pos - Pos;
            Face(to, 360f);
            if (roundsLeft == 0 && Time.time >= nextBurst && to.sqrMagnitude <= EnemyDefs.BurstRange * EnemyDefs.BurstRange)
            {
                roundsLeft = 3;
                nextRound = Time.time;
                nextBurst = Time.time + EnemyDefs.BurstEvery;
            }
            if (roundsLeft > 0 && Time.time >= nextRound)
            {
                roundsLeft--;
                nextRound = Time.time + 0.12f;
                Vector3 aim = pl.Pos + Random.insideUnitSphere * 0.5f - muzzle.position;
                EnemyShot.Bolt(station, muzzle.position, aim, EnemyDefs.BoltDamage * DmgMul);
            }
        }

        // 추진기 → (없으면) v052 가장 바깥 모듈(자식 모듈이 없는 곁가지·척추 끝) → 테더 → 코어. 추진기 바깥 아래쪽 겉면
        private void Choose()
        {
            target = Pick(ModuleType.Thruster, ModuleType.Tether, ModuleType.Core);
            if (target.Type != ModuleType.Thruster)
            {
                StationSection outer = Outermost();
                if (outer != null) target = outer;
            }
            Vector3 d = target.Type == ModuleType.Thruster ? Flat(target.Center - station.transform.position) + Vector3.down * 0.5f : Pos - target.Center;
            Surface(target, d, out spot, out normal);
        }

        protected override void Dislodge() { if (state >= 1) state = 0; }

        private StationSection Outermost()
        {
            StationSection best = null;
            float bd = float.MaxValue;
            foreach (StationSection s in station.Sections)
            {
                if (s == null || s.IsCore || s.Type == ModuleType.Tether || s.Type == ModuleType.Thruster || s.State == SectionState.Lost) continue;
                if (s.Slot != null && s.Slot.HasBuiltChildren) continue;
                float d = (s.Center - Pos).sqrMagnitude;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        protected override void OnDie()
        {
            if (!weakKill) return;
            // 추진팩 연쇄 폭발: 주변 적·데브리
            Vector3 at = transform.position;
            DotFx.Boom(at, EnemyDefs.PackBlastR * 0.9f);
            var list = new List<Debris>(All);
            foreach (Debris o in list)
                if (o != null && o != this && o.Kind != TargetKind.Projectile && (o.transform.position - at).sqrMagnitude <= EnemyDefs.PackBlastR * EnemyDefs.PackBlastR)
                    o.Hit(EnemyDefs.PackBlastDmg * DmgMul);
        }
    }

    // EN03 냉각 제압정: 외곽(50m)을 돌아 아래쪽 추진기 28m 앞에 멈춤 → 극저온 빔 15/s + 추력 -50%(3초). 정면 120° 피해 -60%, 양옆 탱크 약점 ×2.2(장갑 무시)
    public class EnemyCryo : Enemy
    {
        public override string Status => state == 3 ? "냉각 빔" : state == 2 ? "접근" : "선회";
        public override byte NetState { get => (byte)state; set { if (value == 3 && state != 3) { target = null; Choose(); } state = value; } }

        private int state;   // 0·1 외곽 선회 2 접근 3 제압
        private StationSection target;
        private Vector3 stand, aimPt;
        private float nextTick;
        private LineRenderer beam;
        private Transform emitter;

        // v025 냉각 제압정 (EN03 Cryo-Suppressor Skiff): 긴 몸통 · 붉은 띠 쐐기 머리 · 앞 아래 하늘색 방출구 · 뒤 양옆 질소 탱크 4개(약점, 붉은 띠)
        // v037 사용자 블렌더 모델: 질소 탱크 부품(Cryo_Tank_*)이 약점, 방출구 불빛(Cryo_Emitter_Glow)에서 빔
        private bool BuildModel()
        {
            List<GameObject> ps = ModelParts();
            if (ps == null) return false;
            ModelGroup("Tanks", ps, p => p.name.StartsWith("Cryo_Tank"), true);
            GameObject em = ps.Find(p => p.name == "Cryo_Emitter_Glow");
            if (em == null)
            {
                em = new GameObject("Emitter");
                em.transform.SetParent(transform, false);
                em.transform.localPosition = new Vector3(0f, -0.3f, 3f);
            }
            emitter = em.transform;
            beam = NewLine("CryoBeam", new Color(0.6f, 0.92f, 1f), 0.2f);
            return true;
        }

        protected override void Build()
        {
            if (BuildModel()) return;
            SBlk("Hull", new Vector3(0f, 0f, 0.2f), new Vector3(1.5f, 1f, 4.6f), Hull.Skin.ExtArmor, SkinMid, null, true);
            SBlk("Deck", new Vector3(0f, 0.55f, -0.2f), new Vector3(1.1f, 0.25f, 3.4f), Hull.Skin.Bolted, SkinHull);
            SBlk("DeckFront", new Vector3(0f, 0.45f, 1.7f), new Vector3(1.2f, 0.2f, 1.2f), Hull.Skin.PanelHatch, SkinHull);
            for (int s = -1; s <= 1; s += 2)
            {
                SBlk("Stripe", new Vector3(s * 0.5f, 0.69f, -0.2f), new Vector3(0.1f, 0.04f, 3.2f), Hull.Skin.Bolted, SkinStripe);
                Blk("Rail", new Vector3(s * 0.8f, -0.15f, 0.7f), new Vector3(0.12f, 0.3f, 3.0f), ShipDark);
                SBlk("SidePanel", new Vector3(s * 0.77f, 0.2f, 1.2f), new Vector3(0.06f, 0.35f, 1.4f), Hull.Skin.Locker, SkinHull);
            }
            Blk("Hatch", new Vector3(0f, 0.69f, -1.0f), new Vector3(0.5f, 0.05f, 0.5f), ShipDark);
            Blk("Hatch2", new Vector3(0f, 0.57f, 1.4f), new Vector3(0.4f, 0.05f, 0.4f), ShipDark);
            // 머리: 붉은 띠 + 쐐기 + 아래턱
            SBlk("Nose", new Vector3(0f, -0.05f, 2.85f), new Vector3(1.3f, 0.8f, 0.9f), Hull.Skin.ExtArmor, SkinHull);
            SBlk("NoseBand", new Vector3(0f, 0.08f, 2.5f), new Vector3(1.42f, 0.86f, 0.42f), Hull.Skin.Bolted, SkinStripe);
            SBlk("NoseTip", new Vector3(0f, -0.2f, 3.4f), new Vector3(1.0f, 0.5f, 0.35f), Hull.Skin.ExtArmor, SkinMid);
            SBlk("NoseTop", new Vector3(0f, 0.38f, 3.05f), new Vector3(1.0f, 0.12f, 0.6f), Hull.Skin.Bolted, SkinStripe);
            SBlk("Chin", new Vector3(0f, -0.55f, 3.0f), new Vector3(0.9f, 0.3f, 1.1f), Hull.Skin.Manifold, SkinDark);
            Blk("EmitterHousing", new Vector3(0f, -0.25f, 3.62f), new Vector3(0.55f, 0.45f, 0.25f), ShipDark);
            GameObject em = NozzleGlow("Emitter", new Vector3(0f, -0.25f, 3.78f), new Vector3(0.3f, 0.3f, 0.1f), Hull.Skin.NozzleGlowBlue);
            emitter = em.transform;
            // 질소 탱크 4개 (약점): 몸통 + 둥근 끝(작은 상자) + 붉은 띠 2줄 + 뒤 밸브, 몸통과 잇는 관
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    GameObject t = Group("Tank", new Vector3(sx * 1.45f, sy * 0.47f, -1.25f), new Vector3(0.9f, 0.9f, 2.4f));
                    Transform tt = t.transform;
                    Color tc = new Color(0.68f, 0.9f, 0.9f);
                    SBlk("Body", Vector3.zero, new Vector3(0.86f, 0.86f, 1.9f), Hull.Skin.IntBulkhead, SkinTank, tt);
                    Blk("CapF", new Vector3(0f, 0f, 1.05f), new Vector3(0.6f, 0.6f, 0.25f), tc * 0.92f, tt);
                    Blk("CapB", new Vector3(0f, 0f, -1.05f), new Vector3(0.6f, 0.6f, 0.25f), tc * 0.92f, tt);
                    Blk("Valve", new Vector3(0f, 0f, -1.25f), new Vector3(0.32f, 0.32f, 0.18f), ShipDark, tt);
                    SBlk("Strap", new Vector3(0f, 0f, 0.45f), new Vector3(0.92f, 0.92f, 0.18f), Hull.Skin.Bolted, SkinStripe, tt);
                    SBlk("Strap", new Vector3(0f, 0f, -0.45f), new Vector3(0.92f, 0.92f, 0.18f), Hull.Skin.Bolted, SkinStripe, tt);
                    Blk("Pipe", new Vector3(-sx * 0.5f, 0f, 0.2f), new Vector3(0.25f, 0.12f, 0.12f), ShipDark, tt);
                    MakeWeak(t);
                }
            SBlk("Rear", new Vector3(0f, 0f, -2.2f), new Vector3(1.3f, 0.9f, 0.3f), Hull.Skin.Manifold, SkinDark);
            NozzleGlow("RearGlow", new Vector3(0f, 0f, -2.37f), new Vector3(0.55f, 0.55f, 0.05f), Hull.Skin.NozzleGlowOrange);
            beam = NewLine("CryoBeam", new Color(0.6f, 0.92f, 1f), 0.2f);
        }

        protected override Vector3 Think(float dt)
        {
            if (target == null || target.State == SectionState.Lost) { Choose(); if (state == 3) state = 2; }
            Vector3 c = station.transform.position, p = Pos;
            if (state <= 1)
            {
                Vector3 fp = p - c;
                float h = fp.y;
                fp.y = 0f;
                float r = Mathf.Max(0.01f, fp.magnitude);
                Vector3 fs = stand - c;
                float hs = fs.y;
                fs.y = 0f;
                float dAng = Vector3.SignedAngle(fp, fs, Vector3.up);
                if (Mathf.Abs(dAng) < 12f && r < EnemyDefs.CryoRing + 15f) state = 2;
                Vector3 radial = r > 0.5f ? fp / r : Vector3.forward;
                Vector3 tang = Vector3.Cross(Vector3.up, radial) * Mathf.Sign(dAng);
                Vector3 v = tang * (r < EnemyDefs.CryoRing + 15f ? 1f : 0.3f) + radial * Mathf.Clamp((EnemyDefs.CryoRing - r) / 10f, -1f, 1f) + Vector3.up * Mathf.Clamp((hs - h) / 15f, -1f, 1f) * 0.6f;
                Face(v, 120f);
                return v.normalized * Def.Speed;
            }
            if (state == 2)
            {
                Vector3 to = stand - p;
                float dist = to.magnitude;
                if (dist < 1f) { state = 3; nextTick = Time.time + 0.25f; return Vector3.zero; }
                Face(aimPt - p, 120f);
                return to / dist * Mathf.Min(Def.Speed, dist * 2f + 0.3f);
            }
            Face(aimPt - p, 90f);
            if (Time.time >= nextTick)
            {
                nextTick = Time.time + 0.25f;
                target.Damage(EnemyDefs.CryoDps * 0.25f * DmgMul, aimPt, aimPt - p, 0.6f);
                if (target.Type == ModuleType.Thruster) target.Chill(EnemyDefs.CryoCut, EnemyDefs.CryoTime);
            }
            return Vector3.zero;
        }

        protected override void Update()
        {
            base.Update();
            if (beam == null) return;
            beam.enabled = state == 3 && hp > 0f && station != null && !station.Dead && !Stunned;
            if (!beam.enabled) return;
            beam.SetPosition(0, emitter.position);
            beam.SetPosition(1, aimPt + Random.insideUnitSphere * 0.15f);
            beam.startWidth = beam.endWidth = 0.16f + Mathf.PingPong(Time.time * 0.8f, 0.08f);
        }

        // 추진기 → 테더. 추진기 바깥·아래 28m 지점
        private void Choose()
        {
            target = Pick(ModuleType.Thruster, ModuleType.Tether, ModuleType.Core);
            Vector3 dirOut = (Flat(target.Center - station.transform.position) + Vector3.down * 0.55f).normalized;
            stand = target.Center + dirOut * EnemyDefs.CryoStand;
            Surface(target, dirOut, out aimPt, out _);
        }
    }

    // EN04 강습 수송선: 코어 옆 자리 6m 앞까지 직선 강하 → 침투병 2기 투하 → 위로 이탈. 엔진 약점 ×2.0, 정면 피해 -20%
    public class EnemyCarrier : Enemy
    {
        public override string Status => state == 0 ? "강하" : "이탈";

        private int state;   // 0 강하 1 이탈
        private Vector3 drop, leaveDir;
        private bool chosen;

        // v037 사용자 블렌더 모델: 뒤 분사구 부품(Thruster_*)이 약점
        private bool BuildModel()
        {
            List<GameObject> ps = ModelParts();
            if (ps == null) return false;
            ModelGroup("Engine", ps, p => p.name.StartsWith("Thruster_"), true);
            return true;
        }

        protected override void Build()
        {
            if (BuildModel()) return;
            // v025 강습 수송선 (EN04 Breach Shuttle): 팔각 단면 몸통 · 붉은 띠 고리 · 앞 도킹 해치(손잡이) · 뒤 분사구 4개(약점, 주황 불빛)
            SBlk("Hull", Vector3.zero, new Vector3(2.4f, 1.7f, 5.0f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("Top", new Vector3(0f, 0.95f, 0.1f), new Vector3(1.7f, 0.2f, 4.6f), Hull.Skin.Bolted, SkinHull);
            SBlk("Bottom", new Vector3(0f, -0.95f, 0.1f), new Vector3(1.7f, 0.2f, 4.6f), Hull.Skin.ExtTruss, SkinMid);
            for (int s = -1; s <= 1; s += 2)
            {
                SBlk("Bevel", new Vector3(s * 1.25f, 0f, 0.1f), new Vector3(0.12f, 1.2f, 4.6f), Hull.Skin.ExtRadiator, SkinMid);
                SBlk("SidePanel", new Vector3(s * 1.33f, 0.15f, -0.2f), new Vector3(0.08f, 0.55f, 1.0f), Hull.Skin.Locker, SkinHull);
                Blk("SideHatch", new Vector3(s * 1.32f, 0.05f, -1.45f), new Vector3(0.06f, 0.6f, 0.75f), new Color(0.4f, 0.43f, 0.47f));
                Blk("SideLine", new Vector3(s * 1.32f, -0.2f, 1.2f), new Vector3(0.06f, 0.5f, 0.12f), ShipMid);
            }
            SBlk("BandFront", new Vector3(0f, 0f, 2.1f), new Vector3(2.5f, 1.8f, 0.35f), Hull.Skin.Bolted, SkinStripe);
            SBlk("BandRear", new Vector3(0f, 0f, -1.95f), new Vector3(2.5f, 1.8f, 0.22f), Hull.Skin.Bolted, SkinStripe);
            SBlk("TopStripe", new Vector3(0f, 1.06f, 0.55f), new Vector3(1.75f, 0.05f, 0.7f), Hull.Skin.Bolted, SkinStripe);
            SBlk("TopPanel", new Vector3(0f, 1.1f, -0.6f), new Vector3(1.0f, 0.12f, 1.2f), Hull.Skin.PanelXbrace, SkinHull);
            SBlk("TopPanel2", new Vector3(0f, 1.1f, 1.0f), new Vector3(0.9f, 0.12f, 0.8f), Hull.Skin.PanelLouver, SkinHull);
            SBlk("Keel", new Vector3(0f, -1.12f, -0.3f), new Vector3(1.0f, 0.2f, 2.0f), Hull.Skin.Manifold, SkinMid);
            // 앞 도킹 해치
            SBlk("HatchFrame", new Vector3(0f, 0f, 2.6f), new Vector3(1.9f, 1.5f, 0.2f), Hull.Skin.Hazard, SkinMid);
            Blk("HatchDoor", new Vector3(0f, 0f, 2.68f), new Vector3(1.3f, 1.0f, 0.1f), ShipDark);
            SBlk("HatchInner", new Vector3(0f, 0f, 2.7f), new Vector3(0.8f, 0.6f, 0.08f), Hull.Skin.PanelHatch, SkinMid);
            for (int s = -1; s <= 1; s += 2)
            {
                Blk("Handle", new Vector3(s * 1.1f, 0f, 2.8f), new Vector3(0.1f, 0.75f, 0.1f), ShipHull);
                Blk("HandleArm", new Vector3(s * 1.02f, 0.36f, 2.74f), new Vector3(0.22f, 0.08f, 0.08f), ShipHull);
                Blk("HandleArm", new Vector3(s * 1.02f, -0.36f, 2.74f), new Vector3(0.22f, 0.08f, 0.08f), ShipHull);
                Blk("Clamp", new Vector3(s * 0.45f, 0.8f, 2.74f), new Vector3(0.16f, 0.16f, 0.16f), ShipHull);
                Blk("Clamp", new Vector3(s * 0.45f, -0.8f, 2.74f), new Vector3(0.16f, 0.16f, 0.16f), ShipHull);
            }
            // 뒤 분사구 4개 (약점 묶음)
            GameObject eng = Group("Engine", new Vector3(0f, 0f, -2.95f), new Vector3(2.0f, 1.7f, 1.2f));
            Transform et = eng.transform;
            SBlk("Plate", new Vector3(0f, 0f, 0.35f), new Vector3(2.2f, 1.6f, 0.3f), Hull.Skin.Manifold, SkinMid, et);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Vector3 c = new Vector3(sx * 0.52f, sy * 0.4f, 0f);
                    Blk("Nozzle", c, new Vector3(0.72f, 0.72f, 0.5f), ShipDark, et);
                    Blk("NozzleTip", c + new Vector3(0f, 0f, -0.38f), new Vector3(0.52f, 0.52f, 0.28f), new Color(0.32f, 0.34f, 0.38f), et);
                    NozzleGlow("Fire", c + new Vector3(0f, 0f, -0.54f), new Vector3(0.4f, 0.4f, 0.04f), Hull.Skin.NozzleGlowOrange, et);
                }
            MakeWeak(eng);
        }

        protected override Vector3 Think(float dt)
        {
            if (!chosen) Choose();
            Vector3 p = Pos;
            if (state == 0)
            {
                Vector3 to = drop - p;
                float dist = to.magnitude;
                if (dist < 0.8f) { DropUnits(); return Vector3.zero; }
                Face(to, 90f);
                return to / dist * Mathf.Min(Def.Speed, dist * 1.5f + 0.5f);
            }
            Face(leaveDir, 60f);
            if ((p - station.transform.position).sqrMagnitude > 190f * 190f) Leave();
            return leaveDir * Def.Speed * 1.3f;
        }

        // 코어 사방·위 기능 모듈 자리(빈 자리 포함) 하나의 바깥 끝 위 6m
        private void Choose()
        {
            chosen = true;
            var slots = new List<ModuleSlot>();
            foreach (ModuleSlot s in station.Slots) if (s != null && !s.Fixed && (s.Module != null || s.Attached)) slots.Add(s);
            if (slots.Count == 0) { drop = station.transform.position + Vector3.up * 14f; return; }
            ModuleSlot pick = slots[0];
            float best = float.MaxValue;
            foreach (ModuleSlot s in slots)
            {
                float d = (station.transform.TransformPoint(s.OuterEnd) - Pos).sqrMagnitude + Random.Range(0f, 900f);
                if (d < best) { best = d; pick = s; }
            }
            Vector3 end = station.transform.TransformPoint(pick.OuterEnd);
            drop = end + (pick.Vertical ? Vector3.up : (Vector3.up + pick.Axis).normalized) * EnemyDefs.DropHeight;
        }

        private void DropUnits()
        {
            state = 1;
            Vector3 p = Pos;
            leaveDir = (Vector3.up + Flat(p - station.transform.position) * 0.5f).normalized;
            for (int i = 0; i < 2; i++)
                Spawn<EnemyBoarder>(EnemyDefs.Boarder, station, p + transform.right * (i == 0 ? -2.4f : 2.4f) + Vector3.down * 2.6f, rb.rotation, hpMul, DmgMul, false);   // v046 두 배 선체 아래
            DotFx.Smoke(p + Vector3.down * 2.4f, Vector3.down * 2f, 3f, new Color(0.8f, 0.8f, 0.85f), 0.8f, 1.1f);
        }
    }

    // EN05 궤도 포격함 (엘리트): 85m 선회. A(10초) 유도 미사일 PR02 4발 / B(18초) 3.5초 붉은 조준선 → PR03 140 즉발
    //  부위 3곳(각 240, 1인칭 전용): 미사일 포드 → A 봉인 + 본체 200 / 레일건 포신 → B 봉인 + 본체 200 / 측면 추진기 → 선회 정지 + 받는 피해 +40%
    public class EnemyGunship : Enemy, IBoss
    {
        public static readonly string[] PartNames = { "미사일 포드", "레일건 포신", "측면 추진기" };
        public int PartCount => 3;
        public int[] PartRows => GunshipRows;
        private static readonly int[] GunshipRows = { 3 };
        public string PartName(int i) => PartNames[i];
        public string Warning => "";   // 레일건 조준 경고는 HUD가 모듈 이름과 같이 따로 그림
        public float PartHp01(int i) => partMax > 0f ? Mathf.Clamp01(partHp[i] / partMax) : 0f;
        public float AimLeft => aimEnd > 0f ? Mathf.Max(0f, aimEnd - Time.time) : -1f;
        public StationSection AimTarget => aimTarget;
        public override string Status => AimLeft >= 0f ? "레일건 충전" : partHp[2] <= 0f ? "정지" : "선회";
        public override void NetEvent(byte code, float[] a) { if (code == EvPart && a.Length > 0) HitPart((int)a[0], 1e9f); }
        protected override float BodyMul => partHp[2] <= 0f ? EnemyDefs.ThrusterBrokenMul : 1f;

        private readonly float[] partHp = new float[3];
        private readonly GameObject[] parts = new GameObject[3];
        private float partMax, orbitDir = 1f, orbitH;
        private float nextA, nextB, aimEnd = -1f, nextRocket;
        private int rocketsLeft;
        private StationSection aimTarget;
        private Vector3 aimPoint;
        private LineRenderer aimLine;
        private Transform railTip;

        // v037 사용자 블렌더 모델: 부위 = 미사일 포드(Missile*) · 레일건(Rail_*·Cannon_*) · 오른쪽 추진기 포드(Pod_*, +x)
        private bool BuildModel(ref Vector3 tip)
        {
            List<GameObject> ps = ModelParts();
            if (ps == null) return false;
            // v048 추진기 포드 분사구 4개: 원통 끝이 회색 판으로 막혀 보이고 가운데 어두운 원판만 있던 것 →
            //  끝면에 주황 분사구 발광판(정거장 육각 노즐 + 발광 맵)을 붙이고 어두운 원판은 숨김 (원통 테두리는 회색 그대로)
            foreach (GameObject p in ps)
            {
                if (p.name.StartsWith("Pod_NozzleCore_")) { Renderer cr = p.GetComponent<Renderer>(); if (cr != null) cr.enabled = false; continue; }
                if (!p.name.StartsWith("Pod_Nozzle_")) continue;
                Bounds nb = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                float d = Mathf.Min(nb.size.x, nb.size.y) * 0.7f;   // 원 안에 들어가는 정사각형
                NozzleGlow("NozzleLight", new Vector3(nb.center.x, nb.center.y, nb.min.z - 0.02f), new Vector3(d, d, 0.04f), Hull.Skin.NozzleGlowOrange, p.transform);
            }
            Bounds mz = PartBounds(ps, p => p.name.StartsWith("Rail_Muzzle"));
            if (mz.size.sqrMagnitude > 0f) tip = new Vector3(0f, mz.center.y, mz.max.z);
            parts[0] = ModelGroup("MissilePod", ps, p => p.name.StartsWith("Missile"), true, 0);
            parts[1] = ModelGroup("RailBarrel", ps, p => p.name.StartsWith("Rail_") || p.name.StartsWith("Cannon_"), true, 1);
            parts[2] = ModelGroup("SideThruster", ps, p => p.name.StartsWith("Pod_") && p.transform.localPosition.x > 0f, true, 2);
            return true;
        }

        protected override void Build()
        {
            Vector3 tip = new Vector3(0f, -0.9f, 11.2f);
            if (!BuildModel(ref tip)) BuildBoxes();
            partMax = Def.PartHp * EnemyDefs.PartMul(hpMul);   // v042 부위는 시간 배율 70%만
            for (int i = 0; i < 3; i++) partHp[i] = partMax;
            railTip = new GameObject("RailTip").transform;
            railTip.SetParent(transform, false);
            railTip.localPosition = tip;
            aimLine = NewLine("RailAim", new Color(1f, 0.15f, 0.12f), 0.12f, true);
            orbitDir = Random.value < 0.5f ? -1f : 1f;
            orbitH = Random.Range(18f, 30f);
            nextA = Time.time + 8f;
            nextB = Time.time + 12f;
        }

        private void BuildBoxes()
        {
            // v025 궤도 포격함 (EN05 Siege Frigate): 크게(길이 ~16m), 멀리서 보므로 굵은 덩어리 위주. v027 강습정·수송선처럼 질감 상자(SBlk), 붉은 띠·창·포신은 색 그대로
            //  몸통(붉은 띠) · 넓은 뒤쪽 · 양옆 기둥 끝 추진기 포드(앞 주황 불빛) · 위 미사일 포드(구멍 8개) · 앞 아래 쌍열 레일건 포신
            SBlk("Hull", new Vector3(0f, 0f, 0.5f), new Vector3(3.4f, 2.2f, 10f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("Bow", new Vector3(0f, -0.1f, 6.4f), new Vector3(2.8f, 1.8f, 2.0f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("BowTop", new Vector3(0f, 0.75f, 5.8f), new Vector3(2.0f, 0.4f, 1.8f), Hull.Skin.PanelHatch, SkinHull);
            Blk("BowWindow", new Vector3(0f, 0.1f, 7.42f), new Vector3(1.6f, 0.8f, 0.1f), ShipDark);
            SBlk("BowChin", new Vector3(0f, -0.95f, 6.6f), new Vector3(1.4f, 0.4f, 1.4f), Hull.Skin.Manifold, SkinMid);
            SBlk("Band", new Vector3(0f, 0f, 4.6f), new Vector3(3.5f, 2.3f, 0.7f), Hull.Skin.Bolted, SkinStripe);
            SBlk("Deck", new Vector3(0f, 1.25f, 0.5f), new Vector3(2.4f, 0.3f, 7f), Hull.Skin.Bolted, SkinHull);
            SBlk("DeckPanel", new Vector3(0f, 1.42f, 3.0f), new Vector3(1.4f, 0.06f, 1.6f), Hull.Skin.PanelXbrace, SkinMid);
            SBlk("DeckPanel2", new Vector3(0f, 1.42f, -3.0f), new Vector3(1.6f, 0.06f, 1.8f), Hull.Skin.PanelLouver, SkinMid);
            for (int s = -1; s <= 1; s += 2)
            {
                SBlk("DeckStripe", new Vector3(s * 0.9f, 1.42f, -0.5f), new Vector3(0.12f, 0.05f, 5f), Hull.Skin.Bolted, SkinStripe);
                SBlk("SideRail", new Vector3(s * 1.75f, -0.4f, 1.5f), new Vector3(0.15f, 0.5f, 6f), Hull.Skin.ExtTruss, SkinMid);
                SBlk("SideVent", new Vector3(s * 1.73f, 0.4f, -0.5f), new Vector3(0.1f, 0.4f, 1.6f), Hull.Skin.ExtRadiator, SkinDark);
                SBlk("Pylon", new Vector3(s * 2.9f, 0f, -2.6f), new Vector3(2.4f, 0.4f, 1.0f), Hull.Skin.Bolted, SkinMid);
                SBlk("SternNozzle", new Vector3(s * 1.1f, 0f, -6.1f), new Vector3(1.2f, 1.2f, 0.8f), Hull.Skin.HexSide, SkinDark);
            }
            SBlk("Stern", new Vector3(0f, 0f, -4.6f), new Vector3(4.4f, 2.4f, 2.4f), Hull.Skin.ExtThrusters, SkinHull, null, true);
            SBlk("SternBand", new Vector3(0f, 0f, -5.65f), new Vector3(4.5f, 2.5f, 0.3f), Hull.Skin.Bolted, SkinStripe);
            SBlk("SternTop", new Vector3(0f, 1.3f, -4.6f), new Vector3(2.6f, 0.25f, 1.6f), Hull.Skin.Locker, SkinMid);
            // 추진기 포드: 왼쪽은 장식, 오른쪽이 부위 '측면 추진기'
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 pc = new Vector3(s * 4.3f, 0f, -2.2f);
                Transform pt = s > 0 ? (parts[2] = Group("SideThruster", pc, new Vector3(1.7f, 1.7f, 4.4f))).transform : Group("Pod", pc, new Vector3(1.7f, 1.7f, 4.4f)).transform;
                SBlk("Body", Vector3.zero, new Vector3(1.6f, 1.6f, 4.0f), Hull.Skin.ExtArmor, SkinHull, pt);
                SBlk("Band", new Vector3(0f, 0f, 1.0f), new Vector3(1.7f, 1.7f, 0.3f), Hull.Skin.Bolted, SkinStripe, pt);
                Blk("Intake", new Vector3(0f, 0f, 2.05f), new Vector3(1.25f, 1.25f, 0.12f), ShipDark, pt);
                NozzleGlow("Light", new Vector3(0f, 0f, 2.12f), new Vector3(1.2f, 1.2f, 0.04f), Hull.Skin.NozzleGlowOrange, pt);
                SBlk("Nozzle", new Vector3(0f, 0f, -2.3f), new Vector3(1.2f, 1.2f, 0.6f), Hull.Skin.HexSide, SkinDark, pt);
                Blk("Fin", new Vector3(0f, 0.85f, 0.2f), new Vector3(0.5f, 0.12f, 1.4f), new Color(0.85f, 0.65f, 0.4f), pt);
            }
            // 미사일 포드 (위)
            parts[0] = Group("MissilePod", new Vector3(0f, 2.0f, -0.8f), new Vector3(2.6f, 1.0f, 2.4f));
            Transform mp = parts[0].transform;
            SBlk("Box", Vector3.zero, new Vector3(2.6f, 1.0f, 2.4f), Hull.Skin.Cargo, SkinHull, mp);
            SBlk("Stripe", new Vector3(0f, 0.52f, -0.5f), new Vector3(2.65f, 0.05f, 0.4f), Hull.Skin.Bolted, SkinStripe, mp);
            SBlk("Base", new Vector3(0f, -0.6f, 0f), new Vector3(1.6f, 0.3f, 1.6f), Hull.Skin.Manifold, SkinMid, mp);
            for (int cx = 0; cx < 4; cx++)
                for (int cy = 0; cy < 2; cy++)
                    Blk("Cell", new Vector3(-0.9f + cx * 0.6f, -0.2f + cy * 0.4f, 1.22f), new Vector3(0.42f, 0.3f, 0.08f), ShipDark, mp);
            // 쌍열 레일건 포신 (앞 아래)
            parts[1] = Group("RailBarrel", new Vector3(0f, -0.9f, 8.6f), new Vector3(1.2f, 0.6f, 4.6f));
            Transform rb2 = parts[1].transform;
            SBlk("Housing", new Vector3(0f, 0f, -1.9f), new Vector3(1.3f, 0.65f, 0.9f), Hull.Skin.Manifold, SkinDark, rb2);
            for (int s = -1; s <= 1; s += 2)
            {
                Blk("Barrel", new Vector3(s * 0.3f, 0f, 0.3f), new Vector3(0.28f, 0.28f, 4.4f), new Color(0.38f, 0.41f, 0.45f), rb2);
                Blk("Muzzle", new Vector3(s * 0.3f, 0f, 2.45f), new Vector3(0.38f, 0.38f, 0.25f), ShipDark, rb2);
            }
            for (int i = 0; i < 3; i++) MakeWeak(parts[i], i);
        }

        protected override Vector3 Think(float dt)
        {
            Vector3 c = station.transform.position, p = Pos;
            Vector3 fp = p - c;
            fp.y = 0f;
            float r = Mathf.Max(0.01f, fp.magnitude);
            Vector3 radial = r > 0.5f ? fp / r : Vector3.forward;
            float hErr = c.y + orbitH - p.y;
            Vector3 v;
            if (r > EnemyDefs.OrbitR + 12f) v = (c + radial * EnemyDefs.OrbitR + Vector3.up * orbitH - p).normalized;   // 선회 반경까지 접근
            else
            {
                v = partHp[2] > 0f ? Vector3.Cross(Vector3.up, radial) * orbitDir : Vector3.zero;   // 측면 추진기 부서지면 선회 정지
                v += radial * Mathf.Clamp((EnemyDefs.OrbitR - r) / 10f, -1f, 1f) + Vector3.up * Mathf.Clamp(hErr / 10f, -1f, 1f) * 0.5f;
                Patterns(r);
            }
            Face(AimLeft >= 0f ? aimPoint - p : c - p, 30f);
            return (v.sqrMagnitude > 1f ? v.normalized : v) * Def.Speed;
        }

        private void Patterns(float r)
        {
            float now = Time.time;
            // A: 유도 미사일 4발 (요격 → 방어 → 코어)
            if (partHp[0] > 0f && rocketsLeft == 0 && now >= nextA) { rocketsLeft = 4; nextRocket = now; nextA = now + EnemyDefs.PatternA; }
            if (partHp[0] > 0f && rocketsLeft > 0 && now >= nextRocket)
            {
                rocketsLeft--;
                nextRocket = now + 0.3f;
                StationSection t = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Command);
                Vector3 from = parts[0].transform.position + transform.up * 0.6f + transform.right * Random.Range(-0.8f, 0.8f);
                EnemyShot.LaunchRocket(station, from, t, EnemyDefs.RocketDamage * DmgMul, transform.up);
            }
            // B: 레일건 조준 3.5초 → 즉발 140 (막을 수 없음, 방어막·탄막 소거장 감쇄만)
            if (partHp[1] > 0f && aimEnd < 0f && now >= nextB)
            {
                aimTarget = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Command);
                Surface(aimTarget, Pos - aimTarget.Center, out aimPoint, out _);
                aimEnd = now + EnemyDefs.AimTime;
            }
            if (aimEnd > 0f && now >= aimEnd)
            {
                aimEnd = -1f;
                nextB = now + EnemyDefs.PatternB;
                if (aimTarget != null && aimTarget.State != SectionState.Lost)
                {
                    // v059 위상 방벽이 앞을 막으면 거기서 멈춤 (StationSection.Damage도 같은 판정이라 여기선 그림만)
                    Vector3 railEnd = PhaseBarrier.Any && PhaseBarrier.Test(railTip.position, aimPoint, out Vector3 bp) ? bp : aimPoint;
                    aimTarget.Damage(EnemyDefs.RailDamage * DmgMul, aimPoint, aimPoint - railTip.position, 2f);
                    TurretFx.RailShot(railTip.position, railEnd, 0.8f, new Color(1f, 0.36f, 0.26f), null);   // v157 대형 포탑 레일건과 같은 빛줄기 (적 = 붉은색)
                    Sfx.At("en.rail", railTip.position);   // v052
                    DotFx.Boom(railEnd, 2.6f);
                }
            }
        }

        protected override void Update()
        {
            base.Update();
            if (aimLine == null) return;
            aimLine.enabled = aimEnd > 0f && hp > 0f && station != null && !station.Dead;
            if (!aimLine.enabled) return;
            aimLine.SetPosition(0, railTip.position);
            aimLine.SetPosition(1, aimPoint);
            float k = 1f - Mathf.Clamp01((aimEnd - Time.time) / EnemyDefs.AimTime);
            aimLine.startWidth = aimLine.endWidth = Mathf.Lerp(0.06f, 0.22f, k) * (Mathf.Repeat(Time.time, 0.25f) < 0.15f || k < 0.6f ? 1f : 0.4f);
        }

        // 부위 파괴 (1인칭 전용). 부서지면 본체에 200
        protected override bool HitPart(int i, float dmg)
        {
            if (i < 0 || i > 2 || partHp[i] <= 0f || hp <= 0f) return false;
            partHp[i] -= dmg;
            if (partHp[i] > 0f) return false;
            NetWorld.SendEvent(this, EvPart, i);
            partHp[i] = 0f;
            GrayboxFx.Burst(parts[i].transform.position, 2.5f, new Color(1f, 0.6f, 0.3f));
            DotFx.Boom(parts[i].transform.position, 4.5f);
            parts[i].SetActive(false);
            if (i == 0) rocketsLeft = 0;
            if (i == 1) aimEnd = -1f;
            LastPartText = $"{PartNames[i]} 파괴";
            LastPartTime = Time.time;
            return TakeDamage(EnemyDefs.PartBonus);
        }

    }

    // v042 보스 HUD (위 가운데 체력 + 부위 줄): EN05 · EN06
    public interface IBoss
    {
        int PartCount { get; }
        string PartName(int i);
        float PartHp01(int i);
        string Warning { get; }
        int[] PartRows { get; }   // v043 HUD 부위 칸 줄 나눔 (줄마다 몇 칸)
    }

    // v043 EN06 배틀크루저 (중간 보스): 두 배 크기(길이 ~94m → v047 새 모델 ~114m) · 부위 13곳 자체 내구도 · 중앙 캐터펄트 사출. 첫 출현 390초, 그 뒤 4분 30초~5분마다 (DebrisSpawner)
    //  - v046 수평 230m 밖에서 정거장 쪽으로 날아 들어와(함수 = 가는 쪽), 정거장보다 32m 위 · 수평 반경 85m를 갑판을 위로 하고 1.6 m/s로 선회 (엔진 파괴 → 절반)
    //    → 전술 뷰(위에서)에선 정거장 윗면과 배틀크루저 갑판·캐터펄트 사출이 함께 보이고, 1인칭(아래)에선 배 밑에 매달린 주포·부포가 보임
    //  - v046 주포 2 · 부포 4는 선체 아래로 (선체 위아래 가운데 면에 거울로 옮겨 거꾸로 매달림, 아래쪽을 겨눔). CIWS · 미사일 포드는 갑판 위 그대로
    //  - 모델: 사용자 블렌더 스크립트 → Resources/Ships/EN06.json (×3.6, 큰 판재 텍스처, ArtSource/Blend/tools/build_ships.py)
    //  - 부위 (시간 배율 70%만): 우현·좌현 선체 900 · 엔진 700 · 주포 ×2 320 · 부포 ×4 160 · CIWS ×2 110 · 미사일 포드 ×2 220
    //    1인칭(레일건 ×1.45)은 맞은 부위에, 정거장 포탑은 본체 + 쏜 쪽에서 가장 가까운 부위에 30% 더 (BossSpill)
    //    무장 부위(포탑 8 · 포드 2)가 남은 비율만큼 본체 피해 감소 (모두 있으면 -35%, 다 부수면 0)
    //  - 주포: 16초마다 살아 있는 주포가 번갈아 4초 예고선 → 정거장을 훑는 빔 1.2초 (총 150, 방어막·탄막 소거장 감쇄)
    //  - 부포 4문: 9초마다 PR01 2발 (요격·방어 모듈, 1인칭 플레이어가 110m 안이면 30%는 플레이어) · CIWS 2문: 85m 안 1인칭 플레이어에 4초마다 6연사
    //  - 미사일 포드: 11초마다 포드당 PR02 3발
    //  - 캐터펄트: 동체 중앙 발사 통로 바닥을 따라 EN06-A가 가속해 함수로 튀어 나감. 첫 편대 2초 간격 6기 (v047 통로 양쪽 끝 모서리 유도등이 기체를 따라 켜짐)
    //    v047 그 뒤로는 6기보다 적으면 10초에 한 대씩 보충
    //  - v047 새 모델(사용자 EN06.blend, 그림 아틀라스 2048px): 길이 ~114m · 높이 +10%. 주포(레일건)·부포가 처음부터 배 밑에 매달림 · 옆 격납고 4곳이 실제로 빈 공간
    //    격납고 해치 4장(RampDoor)은 v048부터 늘 열린 채(모델 자세)
    //  - 부위 파괴 연출: 체력 50% 아래 연기 · 25% 아래 불티 → 파괴 때 연쇄 폭발.
    //    포탑·포드는 떨어져 나가 돌며 타 없어지고 받침은 그을려 불탐 · 엔진은 분사구가 꺼지고 불탐
    //    v218 선체는 앞 토막이 통으로 꺾여 떨어져 나가고 찢긴 단면과 뼈대가 남음 (Battlecruiser.Hull.cs · 그쪽 무장도 함께)
    //  - 2페이즈: 양 선체 파괴 또는 본체 50% 이하 → 발사 통로 뒤 방폭문이 열리고 중앙 반응로가 밀려 나옴 (1인칭 약점 ×2.5, 장갑 무시)
    //  - 처치: He-3 +200, 남은 요격기 자폭, 함체는 판재 잔해(쏘면 부서짐)로
    public partial class EnemyBattlecruiser : Enemy, IBoss
    {
        public const int HullR = 0, HullL = 1, Engine = 2, MainR = 3, MainL = 4, SecFR = 5, SecFL = 6, SecAR = 7, SecAL = 8, CiwsR = 9, CiwsL = 10, PodR = 11, PodL = 12, NParts = 13;
        public static readonly string[] Names = { "우현 선체", "좌현 선체", "엔진", "우현 주포", "좌현 주포", "우전 부포", "좌전 부포", "우후 부포", "좌후 부포", "우 CIWS", "좌 CIWS", "우 포드", "좌 포드" };
        // v047 새 모델(EN06.blend): 주포 = 배 밑 레일건 2 · 부포 = 배 밑 포탑 1·2번 · CIWS 역할 = 가장 뒤 3번 포탑
        private static readonly string[] TurretPre = { "Ventral_MainRailgun_R_", "Ventral_MainRailgun_L_", "Ventral_SecTurret_1_R_", "Ventral_SecTurret_1_L_", "Ventral_SecTurret_2_R_", "Ventral_SecTurret_2_L_", "Ventral_SecTurret_3_R_", "Ventral_SecTurret_3_L_" };
        // 포탑 부품: 위아래로 도는 포신 쪽(블렌더 TrunnionPivot 자식) · 선체에 남는 받침 · 나머지는 좌우로 도는 포탑 집
        //  v078 로우폴리(EN06-LOW): 받침이 한 덩어리 'Barbette' · 주포 발광 'GlowCore'(포신 쪽)
        private static readonly string[] PitchKeys = { "TrunnionDrum", "Rail_", "MagTrack", "CoilYoke", "GlowCoil", "GlowCore", "MuzzleClamp", "Breech", "RecoilCyl", "MantletDrum", "Barrel", "BoreEvac", "MuzzleBrake", "Recuperator" };
        private static readonly string[] BaseKeys = { "Barbette" };
        private static readonly int[] Rows = { 3, 5, 5 };
        public int PartCount => NParts;
        public int[] PartRows => Rows;
        public string PartName(int i) => Names[i];
        public float PartHp01(int i) => partMax[i] > 0f ? Mathf.Clamp01(partHp[i] / partMax[i]) : 0f;
        public string Warning => sweepState == 1 ? $"{Names[sweepGun]} 스윕 빔 예고 · {Mathf.Max(0f, sweepAt - Time.time):0.0}초"
                               : sweepState == 2 ? "스윕 빔 발사 중" : Shifting ? $"{PhaseText} · 장갑 닫힘 {Mathf.Max(0f, shiftEnd - Time.time):0}초" : Bombing ? "융단폭격 중" : BombIn > 0f ? $"융단폭격 {BombIn:0.0}초 전" : launching ? $"캐터펄트 발진 {launched}/{MaxFighters}"
                               : refillAt >= 0f ? $"요격기 보충 {Mathf.Max(0f, refillAt - Time.time):0}초" : "";
        public override string Status => parked ? (Moving ? "전선 이동" : "정박 · 무적") : incoming ? "교전 접근 · 무적" : !approaching && !incoming ? PhaseText + (reactorOpen ? " · 반응로 노출" : partHp[Engine] <= 0f ? " · 엔진 파괴" : "") : approaching ? "접근" : partHp[Engine] <= 0f ? "선회 · 엔진 파괴" : "선회";

        // ── v125 적 모함: 판 내내 한쪽 하늘에 정박(무적 · 목록에서 빠져 포탑·조준·HUD가 안 봄) → 모든 적이 여기서 발진 · 중반에 한 번 자리 옮김 · 막판에 다가와 보스전 ──
        //  사용자(12-23): 적이 어디서 오는지 확실히 알게 · 모함은 공격·피격 불가로 두고 그쪽에서 몰려오게 · 막판 보스전(질문 답)
        public const float ParkDist = 500f, ParkAlt = 60f, ParkYaw = 28f;   // 정거장에서 수평 거리 · 높이 · 정거장 쪽에서 비낀 각(옆모습이 보이게) — v128 250 → 500m · 40 → 60m
        public const float Scale = 2.25f, ArriveBack = 420f, ArriveTime = 9f;   // v128 함체 1.5배 (사용자: 더 위압감) · v220 여기서 1.5배 더 = 2.25 (길이 171 → 257m) · 도약해 나타난 뒤 앞으로 420m를 미끄러져 들어와 정박
        private bool parked;
        private float parkFrom, parkTo, moveStart = -1f, moveTime = 1f, arriveUntil = -1f, approachSpd = EnemyDefs.BossApproach;
        public bool Parked => parked;
        public bool Moving => parked && moveStart >= 0f && Time.time < moveStart + moveTime;
        public bool LaunchCue;   // 발진 예고 동안 캐터펄트 유도등 깜빡임 (DebrisSpawner가 켬)
        public Vector3 BowPoint => transform.TransformPoint(catB);
        // 큰 함선(제압정·수송선·포격함)이 떨어져 나오는 자리: 선체 옆 아래 (side = 1 우현 · -1 좌현)
        public Vector3 FlankPoint(int side) => transform.TransformPoint(new Vector3(side * (model.extents.x + 16f), model.min.y - 8f, model.center.z + model.extents.z * 0.15f));
        public static Vector3 ParkPos(Vector3 c, float az) => c + Quaternion.Euler(0f, az, 0f) * Vector3.forward * ParkDist + Vector3.up * ParkAlt;
        // v152 교전 접근: 정박 자리(503m)에서 떠나 EngageDist 안에 들 때까지는 아직 무적 · 목록 밖 (포탑이 안 쏨)
        //  예전엔 교전을 시작하는 순간 한도 260m 밖이라 배가 지워졌고(v128에서 정박 거리를 250 → 500m로 늘릴 때 한도를 안 고침) 그걸 격파로 쳐서 스테이지가 끝났음
        public const float EngageDist = 290f, ApproachSpeed = 36f;
        private bool incoming;
        public bool Incoming => incoming;
        public bool Downed { get; private set; }   // 맞아서 격파됨 (그 밖의 까닭으로 없어진 것과 구별)
        protected override float KeepRange => parked || incoming ? 100000f : 520f;

        public void Park(float az, bool arrive = false)
        {
            parked = true;
            parkFrom = parkTo = az;
            moveStart = -1f;
            arriveUntil = arrive ? Time.time + ArriveTime * 2f : -1f;
            heading = Flat(transform.forward);
            Unlist();
        }
        public bool Arriving => parked && Time.time < arriveUntil;

        // 정거장 둘레를 돌아 다른 쪽으로 (가까운 쪽으로 돎)
        public void MoveFront(float toAz, float time)
        {
            if (!parked) return;
            NetWorld.SendEvent(this, EvMove, toAz, time);
            parkFrom = ParkAz;
            parkTo = parkFrom + Mathf.DeltaAngle(parkFrom, toAz);
            moveTime = Mathf.Max(1f, time);
            moveStart = Time.time;
        }

        private float ParkAz
        {
            get
            {
                if (moveStart < 0f) return parkTo;
                float u = Mathf.Clamp01((Time.time - moveStart) / moveTime);
                return Mathf.Lerp(parkFrom, parkTo, u * u * (3f - 2f * u));
            }
        }

        // 교전: 무적이 풀리고 목록에 들어감 → 평소 보스처럼 다가와 선회 (체력·피해 = 지금 시간 배율)
        public void Engage(float hpM, float dmgM, int fighterCount)
        {
            if (!parked) return;
            NetWorld.SendEvent(this, EvEngage, hpM, dmgM, fighterCount);
            parked = false;
            moveStart = -1f;
            LaunchCue = false;
            Rescale(hpM, dmgM);
            for (int i = 0; i < NParts; i++) partMax[i] = partHp[i] = BaseHp(i) * EnemyDefs.PartMul(hpM);
            MaxFighters = fighterCount;
            float now = Time.time + 20f;   // 다가오는 동안은 쉼 (궤도에 닿아야 패턴 시작)
            nextLaunch = now + EnemyDefs.FirstWave;
            nextSweep = now + 12f;
            nextPod[0] = now + 9f;
            nextPod[1] = now + 10.5f;
            for (int k = 0; k < 4; k++) nextSec[k] = now + 5f + k * 1.9f;
            nextCiws[0] = now + 2f;
            nextCiws[1] = now + 4f;
            approachSpd = ApproachSpeed;   // v128 500m 밖에서 오니 빠르게 (가까워지면 8 m/s로) · v152 24 → 36
            flySpd = approachSpd;
            heading = Flat(transform.forward);
            incoming = true;   // v152 가까이 온 뒤에 목록으로 (Think)
        }

        // 작은 것 발진 = 유도등이 함수 쪽으로 흐름
        public void MarkLaunch() { rideStart = lastLaunch = Time.time; }

        private Vector3 ParkThink(float dt)
        {
            Vector3 c = station.transform.position, p = Pos;
            float az = ParkAz;
            Vector3 goal = ParkPos(c, az);
            bool moving = Moving;
            if (Time.time < arriveUntil)
            {
                // v128 도약 뒤 앞으로 미끄러져 들어옴 (기수 방향 그대로 · 가까울수록 느려짐)
                Vector3 to = goal - p;
                if (to.magnitude < 2f) arriveUntil = -1f;
                else return to.normalized * Mathf.Clamp(to.magnitude * 0.6f, 4f, 140f);
            }
            Vector3 face;
            if (moving) face = Flat(Quaternion.Euler(0f, az + 90f * Mathf.Sign(parkTo - parkFrom), 0f) * Vector3.forward);   // 도는 쪽 (접선)
            else face = Quaternion.AngleAxis(ParkYaw, Vector3.up) * Flat(c - p);
            if (heading == Vector3.zero) heading = Flat(transform.forward);
            heading = Vector3.RotateTowards(heading, face, EnemyDefs.BossTurn * 1.6f * Mathf.Deg2Rad * dt, 0f);
            heading.y = 0f;
            heading = heading.sqrMagnitude > 1e-6f ? heading.normalized : face;
            rb.MoveRotation(Quaternion.LookRotation(heading, Vector3.up));
            return Vector3.ClampMagnitude((goal - p) * 0.8f, 30f);
        }
        public bool ReactorOpen => reactorOpen;
        // 무장 부위(포탑 8 · 포드 2)가 남은 만큼 장갑
        protected override float BodyMul => 1f - EnemyDefs.BossArmor * ArmedFrac;
        public int MaxFighters = EnemyDefs.WaveSize;   // v052 첫 등장은 4기 (DebrisSpawner)

        private class Rig { public Transform yaw, pitch, barbette; public bool down; public readonly List<Transform> muzzles = new List<Transform>(); }   // down: 선체 아래 매달림 (v047 새 모델은 모두)

        private readonly float[] partHp = new float[NParts], partMax = new float[NParts];
        private readonly GameObject[] parts = new GameObject[NParts];   // 부위 묶음 (포탑은 받침 축 yaw)
        private readonly Renderer[][] partRends = new Renderer[NParts][];
        private readonly Rig[] rigs = new Rig[8];                        // 포탑 8 = 부위 MainR..CiwsL
        private readonly Vector3[] podFront = new Vector3[2];
        private readonly float[] podUp = new float[2];
        private readonly int[] podLeft = new int[2];
        private readonly float[] nextPod = new float[2], podNext = new float[2];
        private readonly float[] nextSec = new float[4], secShot = new float[4];
        private readonly int[] secLeft = new int[4];
        private readonly Vector3[] secAim = new Vector3[4];
        private readonly float[] nextCiws = new float[2], ciwsShot = new float[2];
        private readonly int[] ciwsLeft = new int[2];
        private readonly float[] nextSmoke = new float[NParts];
        private readonly List<EnemyInterceptor> fighters = new List<EnemyInterceptor>();
        private readonly List<Vector3> fires = new List<Vector3>();      // 함선 기준: 부서진 자리 (불·연기가 계속)
        private readonly List<Renderer> nozzleGlows = new List<Renderer>();
        private float nextFire;
        private Bounds model = new Bounds(Vector3.zero, new Vector3(61f, 38f, 114f));
        // 캐터펄트 (v047 유도등 = 모델의 통로 양쪽 끝 모서리 불빛 Catapult_GuideLight_L/R, u = 통로 위 자리 0~1)
        private Vector3 catA, catB;
        private readonly List<Renderer> catLights = new List<Renderer>();
        private readonly List<float> catU = new List<float>();
        private Material catDim, catHot;   // v048 꺼짐(어두운 주황) · 켜짐(밝은 주황) — 모델 불빛·덧붙인 상자 모두
        private float catLightX = -1f;     // v049 유도등 줄의 x (통로 벽 캣워크 바로 안쪽, 위에서 보이게)
        private readonly List<Material> catOff = new List<Material>();   // v048 유도등마다 꺼진 재질
        private float refillAt = -1f, lastLaunch = -99f;
        private bool firstWaveDone;
        private bool launching, inRange;
        private int launched;
        private float nextLaunch, nextLaunchShot, rideStart = -99f;
        // 반응로
        private Transform reactor, shutter;
        private Vector3 reactorFrom, reactorTo, shutterFrom, shutterScale;
        private float reactorT = -1f;
        private bool reactorOpen, approaching = true;
        // 주포 스윕
        private float orbitDir = 1f, nextSweep, sweepAt, sweepT, nextSweepFx;
        private int sweepState, sweepGun = MainR, lastSweepGun = MainL;   // sweepState: 0 쉼 · 1 예고 · 2 발사
        private bool sweepHitPlayer;
        private Vector3 sweepA, sweepB;
        private LineRenderer warnA, warnB, warnLine, beam, beamCore;
        private Mesh sweepFan;            // v056 스윕 범위 반투명 부채꼴 (주포 → 예고선 양끝)
        private MeshRenderer sweepFanR;
        private Material sweepFanMat;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private float ArmedFrac
        {
            get { int n = 0; for (int i = MainR; i < NParts; i++) if (partHp[i] > 0f) n++; return n / (float)(NParts - MainR); }
        }

        // 부위가 붙은 쪽: 0 우현 · 1 좌현 · -1 엔진(양쪽)
        private static int SideOfPart(int i)
        {
            if (i == Engine) return -1;
            if (i == HullR || i == MainR || i == SecFR || i == SecAR || i == CiwsR || i == PodR) return 0;
            return 1;
        }

        private static float BaseHp(int i) => i <= HullL ? EnemyDefs.BossHullHp : i == Engine ? EnemyDefs.BossEngineHp : i <= MainL ? EnemyDefs.BigTurretHp
                                           : i <= SecAL ? EnemyDefs.SecTurretHp : i <= CiwsL ? EnemyDefs.CiwsHp : EnemyDefs.PodHp;
        private static float Bonus(int i) => i <= HullL ? EnemyDefs.HullBonus : i == Engine ? EnemyDefs.EngineBonus : i <= MainL ? EnemyDefs.TurretBonus
                                           : i <= SecAL ? EnemyDefs.SecBonus : i <= CiwsL ? EnemyDefs.CiwsBonus : EnemyDefs.PodBonus;

        protected override void Build()
        {
            for (int i = 0; i < NParts; i++) partMax[i] = partHp[i] = BaseHp(i) * EnemyDefs.PartMul(hpMul);
            List<GameObject> ps = ModelParts();
            if (ps != null) BuildModel(ps); else BuildBoxes();
            BuildSolids();   // v217
            for (int i = 0; i < NParts; i++) partRends[i] = parts[i] != null ? parts[i].GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            BuildCatapultLights();
            // v052 전술 뷰에서 정거장·플레이어를 가릴 때만 반투명 (유도등은 재질을 직접 바꾸므로 뺌)
            ShipFade.Attach(gameObject, station, r => catLights.Contains(r) || r.name == "CatapultLight");
            Color red = new Color(1f, 0.25f, 0.3f);
            // v049 예고선: 흐린 가장자리 실선, 멀리서도 1픽셀 아래로 가늘어져 끊겨 보이지 않게 굵게 (0.25·0.4 → 0.6·0.8)
            warnA = NewLine("SweepWarnA", red, 0.6f, true);
            warnB = NewLine("SweepWarnB", red, 0.6f, true);
            warnLine = NewLine("SweepWarnLine", red, 0.8f, true);
            beam = NewLine("SweepBeam", new Color(1f, 0.45f, 0.55f), 2.6f);
            beamCore = NewLine("SweepBeamCore", new Color(1f, 0.9f, 0.92f), 0.9f);
            // v056 예고선 사이를 반투명 붉은 부채꼴로 채움 (막대선만으로는 범위가 안 읽힘) · 더하기 섞기라 뒤가 비쳐 보임
            var fan = new GameObject("SweepFan");
            fan.transform.SetParent(transform, false);
            sweepFan = new Mesh { name = "SweepFan" };
            sweepFan.vertices = new Vector3[3];
            sweepFan.triangles = new[] { 0, 1, 2, 0, 2, 1 };
            sweepFan.MarkDynamic();
            fan.AddComponent<NoTint>();
            fan.AddComponent<MeshFilter>().sharedMesh = sweepFan;
            sweepFanR = fan.AddComponent<MeshRenderer>();
            sweepFanMat = DotFx.Film(null);
            sweepFan.colors = new[] { Color.white, Color.white, Color.white };
            sweepFanR.sharedMaterial = sweepFanMat;
            sweepFanR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sweepFanR.receiveShadows = false;
            sweepFanR.enabled = false;
            orbitDir = Random.value < 0.5f ? -1f : 1f;
            float now = Time.time;
            nextLaunch = now + EnemyDefs.FirstWave;
            nextSweep = now + 12f;
            nextPod[0] = now + 9f;
            nextPod[1] = now + 10.5f;
            for (int k = 0; k < 4; k++) nextSec[k] = now + 5f + k * 1.9f;
            nextCiws[0] = now + 2f;
            nextCiws[1] = now + 4f;
            BuildMass();   // v162
            transform.localScale = Vector3.one * Scale;   // v128 1.5배 (부위·충돌체·캐터펄트 자리 모두 따라 커짐)
            Size = Def.Size * Scale;
        }

        private static GameObject FindPart(List<GameObject> ps, string name) => ps.Find(p => p != null && p.name == name);
        private static int Side(string n) => n.Contains("_R_") ? 0 : n.Contains("_L_") ? 1 : n.EndsWith("_R") ? 0 : n.EndsWith("_L") ? 1 : -1;
        private static bool IsTurretOrPod(string n) => n.StartsWith("Ventral_MainRailgun_") || n.StartsWith("Ventral_SecTurret_") || n.StartsWith("MissilePod_");
        private static bool IsEngine(string n) => n.StartsWith("Stern_") || n.StartsWith("Center_Rear_");
        // 선체 = 좌우가 있는 나머지 (함교·캐터펄트·가운데 용골·반응로는 본체에 남음)
        private static bool IsHull(string n) => Side(n) >= 0 && !IsTurretOrPod(n) && !IsEngine(n) && !n.StartsWith("Bridge_") && !n.StartsWith("Catapult") && !n.StartsWith("Center_") && !n.StartsWith("Reactor_") && !n.StartsWith("Mast_");   // v218 돛대는 함교 것 (선체와 같이 사라졌었음)

        private void BuildModel(List<GameObject> ps)
        {
            model = PartBounds(ps, p => true);
            // 미사일 포드 앞면·높이, 발사 통로(캐터펄트)·반응로·방폭문·해치 자리를 먼저 읽어 둠 (묶으면 부모가 바뀜)
            for (int k = 0; k < 2; k++)
            {
                string pre = k == 0 ? "MissilePod_R_" : "MissilePod_L_";
                GameObject f = FindPart(ps, pre + "FrontFace");
                podFront[k] = f != null ? f.transform.localPosition : new Vector3(k == 0 ? 14f : -14f, 0f, 12f);
                Bounds pb = PartBounds(ps, p => p.name.StartsWith(pre));
                podUp[k] = pb.extents.y + 0.8f;
            }
            // 캐터펄트: 방폭문 앞 10m(반응로가 밀려 나와도 안 걸림)에서 함수 끝까지, 통로 바닥 위 요격기 반 높이
            Bounds floor = PartBounds(ps, p => p.name.StartsWith("Catapult_Runway"));
            Bounds wall = PartBounds(ps, p => p.name == "CatapultBay_RearBlastWall");
            if (floor.size.z > 4f)
            {
                float y = floor.max.y + 1.2f;
                catA = new Vector3(0f, y, (wall.size.z > 0f ? wall.max.z : floor.min.z) + 10f);
                catB = new Vector3(0f, y, floor.max.z + 1f);
            }
            else { catA = new Vector3(0f, -10f, 2f); catB = new Vector3(0f, -10f, 37f); }
            // v049 모델 유도등은 통로 벽 캣워크(Catapult_WallCatwalk) 바로 밑이라 위(전술 뷰)에서 가려짐 → 캣워크 안쪽 가장자리보다 0.6m 안으로 옮김
            Bounds cw = PartBounds(ps, p => p.name.StartsWith("Catapult_WallCatwalk_R"));
            if (cw.size.x > 0f) catLightX = cw.min.x - 0.6f;
            foreach (GameObject p in ps)
            {
                if (p.name.StartsWith("Stern_NozzleGlow") || p.name.StartsWith("Stern_SideGlow")) nozzleGlows.Add(p.GetComponent<Renderer>());
                if (!p.name.StartsWith("Catapult_GuideLight_")) continue;
                catLights.Add(p.GetComponent<Renderer>());
                catU.Add(Mathf.InverseLerp(catA.z, catB.z, p.transform.localPosition.z));
            }
            // 포탑 8: 모두 배 밑에 매달림(위 = 배 아래). 받침은 선체에 남음 → 아래 선체 묶음으로
            for (int t = 0; t < 8; t++)
            {
                Rig r = RigTurret(ps, TurretPre[t]);
                rigs[t] = r;
                if (r == null) continue;
                parts[MainR + t] = r.yaw.gameObject;
                foreach (Collider c in r.yaw.GetComponentsInChildren<Collider>(true)) MakeWeak(c.gameObject, MainR + t);
            }
            parts[PodR] = ModelGroup("PodR", ps, p => p.name.StartsWith("MissilePod_R_"), true, PodR);
            parts[PodL] = ModelGroup("PodL", ps, p => p.name.StartsWith("MissilePod_L_"), true, PodL);
            parts[HullR] = ModelGroup("HullR", ps, p => IsHull(p.name) && Side(p.name) == 0, true, HullR);
            parts[HullL] = ModelGroup("HullL", ps, p => IsHull(p.name) && Side(p.name) == 1, true, HullL);
            parts[Engine] = ModelGroup("Engine", ps, p => IsEngine(p.name), true, Engine);
            for (int t = 0; t < 8; t++)
            {
                Rig r = rigs[t];
                if (r == null || r.barbette == null) continue;
                int hull = SideOfPart(MainR + t) == 0 ? HullR : HullL;
                r.barbette.SetParent(parts[hull].transform, true);
                foreach (Collider c in r.barbette.GetComponentsInChildren<Collider>(true)) MakeWeak(c.gameObject, hull);
            }
            // 반응로: 방폭문 뒤 선체 안 → 열리면 함수 쪽(+z)으로 지름 1.5배만큼 밀려 나옴. 방폭문은 위로 접힘
            GameObject core = FindPart(ps, "Reactor_Core");
            if (core != null)
            {
                float d = core.GetComponent<MeshFilter>().sharedMesh.bounds.size.z;
                reactor = ModelGroup("Reactor", ps, p => p.name.StartsWith("Reactor_"), false).transform;
                reactorFrom = reactor.localPosition;
                reactorTo = reactorFrom + Vector3.forward * d * 1.5f;
            }
            GameObject blast = FindPart(ps, "CatapultBay_RearBlastWall");
            if (blast != null) { shutter = blast.transform; shutterFrom = shutter.localPosition; shutterScale = shutter.localScale; }
        }

        // 포탑 하나 (v047 새 모델, 배 밑에 매달림): 받침 고리 가운데를 축으로 좌우(yaw, 위 = 배 아래), 포신 축(TrunnionDrum·MantletDrum)을 축으로 위아래(pitch)
        //  포신은 모델에서 이미 배 밑 쪽으로 조금 숙인 자세 → pitch의 처음 각도를 그 각도로 두고 붙여 Aim의 각도가 실제 포신 각도가 되게
        private Rig RigTurret(List<GameObject> ps, string pre)
        {
            List<GameObject> mine = ps.FindAll(p => p != null && p.name.StartsWith(pre));
            if (mine.Count == 0) return null;
            System.Func<GameObject, string> rest = p => p.name.Substring(pre.Length);
            Bounds bb = PartBounds(mine, p => HasKey(rest(p), BaseKeys));
            Bounds pv = PartBounds(mine, p => rest(p).StartsWith("TrunnionDrum") || rest(p).StartsWith("MantletDrum"));
            Bounds mb = PartBounds(mine, p => rest(p).StartsWith("Muzzle"));
            if (bb.size == Vector3.zero) bb = PartBounds(mine, p => true);
            if (pv.size == Vector3.zero) pv = bb;
            var r = new Rig { down = true };
            r.barbette = new GameObject(pre + "Base").transform;
            r.barbette.SetParent(transform, false);
            r.barbette.localPosition = bb.center;
            r.yaw = new GameObject(pre + "Yaw").transform;
            r.yaw.SetParent(transform, false);
            r.yaw.localPosition = bb.center;
            r.yaw.localRotation = Quaternion.Euler(0f, 0f, 180f);   // 위 = 배 아래 (Aim의 up = -transform.up과 같은 자세)
            r.pitch = new GameObject(pre + "Pitch").transform;
            r.pitch.SetParent(r.yaw, false);
            r.pitch.position = transform.TransformPoint(pv.center);
            Vector3 d = mb.size != Vector3.zero ? mb.center - pv.center : Vector3.forward;
            float elev0 = Mathf.Clamp(Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, 0f, 85f);
            r.pitch.localRotation = Quaternion.Euler(-elev0, 0f, 0f);
            foreach (GameObject p in mine)
            {
                string s = rest(p);
                Transform to = HasKey(s, BaseKeys) ? r.barbette : HasKey(s, PitchKeys) ? r.pitch : r.yaw;
                p.transform.SetParent(to, true);
                if (s.StartsWith("Muzzle")) r.muzzles.Add(p.transform);
            }
            return r;
        }

        private static bool HasKey(string s, string[] keys)
        {
            foreach (string k in keys) if (s.StartsWith(k)) return true;
            return false;
        }

        private void BuildBoxes()
        {
            // 모델 파일이 없을 때만: 큰 상자 몸통 + 부위 묶음 (자리만 맞춤)
            SBlk("Hull", Vector3.zero, new Vector3(14f, 14f, 60f), Hull.Skin.ExtArmor, SkinHull, null, true);
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                parts[k] = Group(k == 0 ? "HullR" : "HullL", new Vector3(s * 14f, -8f, 0f), new Vector3(14f, 12f, 80f));
                SBlk("Side", Vector3.zero, new Vector3(14f, 12f, 80f), Hull.Skin.ExtArmor, SkinHull, parts[k].transform);
                parts[PodR + k] = Group(k == 0 ? "PodR" : "PodL", new Vector3(s * 14f, 0.4f, 9f), new Vector3(6f, 3.2f, 7.4f));
                SBlk("Pod", Vector3.zero, new Vector3(5.6f, 3f, 7.2f), Hull.Skin.Cargo, SkinHull, parts[PodR + k].transform);
                podFront[k] = new Vector3(s * 14f, 0.4f, 12.6f);
                podUp[k] = 2.4f;
            }
            parts[Engine] = Group("Engine", new Vector3(0f, -8f, -44f), new Vector3(30f, 10f, 6f));
            SBlk("Stern", Vector3.zero, new Vector3(30f, 10f, 6f), Hull.Skin.Manifold, SkinDark, parts[Engine].transform);
            for (int t = 0; t < 8; t++)
            {
                float s = SideOfPart(MainR + t) == 0 ? 1f : -1f;
                float z = t < 2 ? 22f : t < 4 ? -5f : t < 6 ? -16f : -28f;
                parts[MainR + t] = Group("Turret" + t, new Vector3(s * 14f, 0.6f, z), new Vector3(4f, 2.4f, 5f));
                SBlk("Housing", Vector3.zero, new Vector3(4f, 2.4f, 5f), Hull.Skin.Bolted, SkinMid, parts[MainR + t].transform);
            }
            catA = new Vector3(0f, -10f, 2f);
            catB = new Vector3(0f, -10f, 37f);
            for (int i = 0; i < NParts; i++) MakeWeak(parts[i], i);
        }

        // 캐터펄트 유도등 (v047 통로 양쪽 끝 모서리): 모델 불빛(Catapult_GuideLight_L/R, 함수 쪽 절반) + v048 방폭문 앞 지붕 덮인 구간에도 같은 간격으로 상자를 이어 붙임
        //  모델이 없으면 상자 두 줄 × 16칸
        private void BuildCatapultLights()
        {
            catDim = GB.Unlit(new Color(0.42f, 0.2f, 0.08f));
            catHot = GB.Unlit(new Color(1f, 0.82f, 0.42f));
            if (catLights.Count > 0)
            {
                // 모델 불빛의 크기·간격을 재서 빈 칸(중간에 끊긴 곳 · 방폭문 앞 지붕 덮인 구간)을 같은 간격으로 채움
                // v049 모든 불빛을 캣워크 안쪽 줄(catLightX)로 옮김 (위에서 보이게)
                var zs = new List<float>();
                Vector3 size = Vector3.one * 0.5f;
                float y = catA.y - 1.2f, x = 3f;
                foreach (Renderer r in catLights)
                {
                    Vector3 lp = r.transform.localPosition;
                    x = Mathf.Abs(lp.x);
                    if (catLightX > 0f) { x = catLightX; r.transform.localPosition = new Vector3(Mathf.Sign(lp.x) * x, lp.y, lp.z); }
                    zs.Add(lp.z);
                    y = lp.y;
                    size = r.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                }
                zs.Sort();
                float gap = float.MaxValue;
                for (int i = 1; i < zs.Count; i++) if (zs[i] - zs[i - 1] > 0.5f) gap = Mathf.Min(gap, zs[i] - zs[i - 1]);
                if (gap > 50f) gap = 5f;
                float maxZ = zs[zs.Count - 1];
                for (float z = maxZ - gap; z > catA.z - 4f; z -= gap)
                {
                    bool have = false;
                    foreach (float q in zs) if (Mathf.Abs(q - z) < gap * 0.3f) { have = true; break; }
                    if (have) continue;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        GameObject g = GB.Prim(PrimitiveType.Cube, "CatapultLight", transform, new Vector3(side * x, y, z), size, catDim, default, false);
                        catLights.Add(g.GetComponent<Renderer>());
                        catU.Add(Mathf.InverseLerp(catA.z, catB.z, z));
                    }
                }
            }
            else
            {
                const int n = 16;
                float len = Vector3.Distance(catA, catB);
                for (int side = 0; side < 2; side++)
                    for (int i = 0; i < n; i++)
                    {
                        float u = (i + 0.5f) / n;
                        Vector3 p = Vector3.Lerp(catA, catB, u) + Vector3.down * 1.03f + Vector3.right * (side == 0 ? 3f : -3f);
                        GameObject g = GB.Prim(PrimitiveType.Cube, "CatapultLight", transform, p, new Vector3(0.6f, 0.14f, len / n * 0.55f), catDim, default, false);
                        catLights.Add(g.GetComponent<Renderer>());
                        catU.Add(u);
                    }
            }
            foreach (Renderer r in catLights) { catOff.Add(catDim); if (r != null) r.sharedMaterial = catDim; }
        }

        // v050 비행: 늘 기수 방향으로만 감 (옆으로 미끄러지지 않음). 기수는 초당 BossTurn°까지 돌고 속도는 천천히 바뀜
        //  궤도 = 정거장보다 BossAlt 위 · 수평 반경 BossOrbitR 원. 원 위에서 도는 방향으로 25° 앞 점을 쫓아감(추적) → 멀리서 날아와 곡선으로 궤도에 올라탐
        //  (v046~049: 원하는 속도를 바로 쓰고 기수는 따로 천천히 돌려 큰 배가 옆으로 게걸음 치듯 미끄러졌음)
        private Vector3 heading;
        private float flySpd = -1f, bank;

        protected override Vector3 Think(float dt)
        {
            if (parked) return ParkThink(dt);   // v125 정박 · 전선 이동
            if (phase >= 3 && !incoming && !Shifting) return RunThink(dt);   // v161
            Vector3 c = station.transform.position, p = Pos;
            Vector3 off = p - c;
            Vector3 flat = Flat(off);
            float horiz = new Vector2(off.x, off.z).magnitude, dy = c.y + EnemyDefs.BossAlt - p.y;
            if (incoming && horiz <= EngageDist) { incoming = false; Relist(); }   // v152 이제 공격이 통함
            approaching = Mathf.Abs(horiz - EnemyDefs.BossOrbitR) > 15f;
            inRange = Mathf.Abs(horiz - EnemyDefs.BossOrbitR) < 30f && Mathf.Abs(dy) < 15f;
            if (heading == Vector3.zero) heading = Flat(transform.forward);
            if (flySpd < 0f) flySpd = EnemyDefs.BossApproach;
            Vector3 look = c + Quaternion.AngleAxis(25f * orbitDir, Vector3.up) * flat * EnemyDefs.BossOrbitR;
            Vector3 want = Flat(look - p);
            Vector3 prev = heading;
            heading = Vector3.RotateTowards(heading, want, EnemyDefs.BossTurn * Mathf.Deg2Rad * dt, 0f);
            heading.y = 0f;
            heading = heading.sqrMagnitude > 1e-6f ? heading.normalized : want;
            float cruise = Def.Speed * (partHp[Engine] > 0f ? 1f : EnemyDefs.BossEngineOutMul);
            float appr = Mathf.Clamp((Mathf.Abs(horiz - EnemyDefs.BossOrbitR) - 15f) * 0.12f, EnemyDefs.BossApproach, approachSpd);   // v128 멀면 빠르게 (정박에서 교전 = 24 m/s)
            flySpd = Mathf.MoveTowards(flySpd, approaching ? appr : cruise, (flySpd > (approaching ? appr : cruise) ? 2f : 0.6f) * dt);
            // 도는 쪽으로 살짝 기울임 (큰 배라 최대 6°)
            float yawRate = Vector3.SignedAngle(prev, heading, Vector3.up) / Mathf.Max(1e-4f, dt);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 0.8f, -6f, 6f), 1f - Mathf.Exp(-1.5f * dt));
            yawNow = yawRate;
            rb.MoveRotation(Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(0f, 0f, bank));
            if (inRange && !Shifting) Patterns();
            return heading * flySpd + Vector3.up * Mathf.Clamp(dy * 0.3f, -2f, 2f);
        }

        private void Patterns()
        {
            float now = Time.time;
            // 캐터펄트 첫 편대: 유도등이 ReadyTime 깜빡인 뒤 2초 간격 6기
            fighters.RemoveAll(f => f == null || !f.Alive);
            if (Puppet) { launching = false; refillAt = -1f; }   // v182 요격기 · 스윕 빔 · 미사일은 방장이 알림
            if (phase >= 2 && !Puppet && !firstWaveDone && !launching && now >= nextLaunch) { launching = true; launched = 0; nextLaunchShot = now + EnemyDefs.ReadyTime; }
            if (launching && now >= nextLaunchShot)
            {
                if (launched >= MaxFighters || fighters.Count >= MaxFighters) { launching = false; firstWaveDone = true; }
                else LaunchFighter();
            }
            // v047 보충: 6기보다 적으면 10초에 한 대 (발진 ReadyTime 전부터 유도등 깜빡임)
            if (phase >= 2 && firstWaveDone && !launching && !Puppet)
            {
                if (fighters.Count >= MaxFighters) refillAt = -1f;
                else if (refillAt < 0f) refillAt = now + EnemyDefs.RefillEvery;
                else if (now >= refillAt)
                {
                    LaunchFighter();
                    refillAt = fighters.Count < MaxFighters ? now + EnemyDefs.RefillEvery : -1f;
                }
            }
            // 주포: 예고 → 스윕 (발사는 Update에서 매 프레임). 살아 있는 주포가 번갈아
            if (sweepState == 0 && !Puppet && now >= nextSweep && !(phase == 3 && leg == Leg.In))   // v161 머리 위를 지날 땐 폭격만
            {
                int g = PickSweepGun();
                if (g < 0) nextSweep = now + 2f;
                else
                {
                    sweepGun = lastSweepGun = g;
                    Vector3 c = station.transform.position;
                    Vector3 toShip = (Pos - c).normalized;
                    Vector3 side = Vector3.Cross(toShip, Random.onUnitSphere);
                    if (side.sqrMagnitude < 1e-3f) side = Vector3.Cross(toShip, Vector3.right);
                    side.Normalize();
                    float half = station.Extent + 3f;
                    sweepA = c - side * half;
                    sweepB = c + side * half;
                    sweepState = 1;
                    sweepAt = now + EnemyDefs.SweepWarn;
                    NetWorld.SendEvent(this, EvSweep, g, sweepA.x, sweepA.y, sweepA.z, sweepB.x, sweepB.y, sweepB.z);
                }
            }
            if (sweepState == 1 && now >= sweepAt) { sweepState = 2; sweepT = 0f; sweepHitPlayer = false; }
            // 부포 4문: 조준 → 2발
            for (int k = 0; k < 4; k++)
            {
                if (partHp[SecFR + k] <= 0f || secLeft[k] > 0 || now < nextSec[k]) continue;
                nextSec[k] = now + EnemyDefs.SecEvery * Random.Range(0.85f, 1.15f);
                IPlayerTarget pl = PlayerTargets.Near(Pos);
                if (pl != null && pl.Exposed && (pl.Pos - Pos).sqrMagnitude < 150f * 150f && Random.value < 0.3f) secAim[k] = pl.Pos;
                else
                {
                    StationSection t = Pick(ModuleType.Defense, ModuleType.Interceptor, ModuleType.Command);
                    secAim[k] = t != null ? t.Center : station.transform.position;
                }
                secLeft[k] = EnemyDefs.SecShots;
                secShot[k] = now + 0.8f;   // 먼저 돌려 겨눔
            }
            // 미사일 포드: 포드당 3발
            for (int k = 0; k < 2; k++)
            {
                if (partHp[PodR + k] <= 0f || Puppet) continue;
                if (podLeft[k] == 0 && now >= nextPod[k]) { podLeft[k] = EnemyDefs.PodRockets; podNext[k] = now; nextPod[k] = now + EnemyDefs.PodEvery; }
                if (podLeft[k] > 0 && now >= podNext[k])
                {
                    podLeft[k]--;
                    podNext[k] = now + 0.25f;
                    StationSection t = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Command);
                    Vector3 from = transform.TransformPoint(podFront[k]) + (transform.up * podUp[k] + transform.right * Random.Range(-1.6f, 1.6f)) * Scale;   // v220 커진 포드 위에서
                    EnemyShot.LaunchRocket(station, from, t, EnemyDefs.RocketDamage * DmgMul, transform.up);
                }
            }
        }

        private int PickSweepGun()
        {
            bool r = partHp[MainR] > 0f && parts[MainR] != null, l = partHp[MainL] > 0f && parts[MainL] != null;
            if (r && l) return lastSweepGun == MainR ? MainL : MainR;
            return r ? MainR : l ? MainL : -1;
        }

        // 캐터펄트 한 기: 통로 뒤쪽 끝에서 함수 쪽 끝까지 가속 (기체가 직접 따라 탐)
        private void LaunchFighter()
        {
            launched++;
            nextLaunchShot = Time.time + EnemyDefs.WaveGap;
            rideStart = lastLaunch = Time.time;
            Vector3 at = transform.TransformPoint(catA);
            var f = Spawn<EnemyInterceptor>(EnemyDefs.Fighter, station, at, transform.rotation, hpMul, DmgMul, false);
            f.Catapult(this, catA, catB, EnemyDefs.CatapultTime);
            fighters.Add(f);
            PixelFx.Play(PixelFx.Puff, at - transform.forward * 2f, Vector3.zero, 0.09f, null, 1.1f, 0.55f, new Color(0.85f, 0.88f, 0.92f), -transform.forward * 4f + transform.up * 2f);
        }

        protected override void Update()
        {
            base.Update();
            if (station == null || hp <= 0f) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float now = Time.time;
            Vector3 c = station.transform.position;
            bool live = !station.Dead && !Stunned && !Shifting;   // v059 EMP · v161 넘어가는 동안
            IPlayerTarget pl = PlayerTargets.Near(Pos);
            bool plNear = live && inRange && pl != null && pl.Exposed && (pl.Pos - Pos).sqrMagnitude < EnemyDefs.CiwsRange * EnemyDefs.CiwsRange;
            // v107 CIWS 표적: 선외 활동 플레이어 먼저 · 없으면 가까운 함재기 (사거리 ×1.8 · 은신이면 안 봄)
            HangarModule ciwsCraft = HangarModule.Targetable;
            bool craftNear = live && inRange && !plNear && ciwsCraft != null && (ciwsCraft.ShipPos - Pos).sqrMagnitude < EnemyDefs.CiwsRange * EnemyDefs.CiwsRange * 3.24f;
            Vector3 ciwsPos = plNear ? pl.Pos : craftNear ? ciwsCraft.ShipPos : Vector3.zero;
            Vector3 ciwsVel = plNear ? pl.Velocity : craftNear ? ciwsCraft.Velocity : Vector3.zero;
            bool ciwsOn = plNear || craftNear;

            // 포탑 조준: 스윕 주포 · 부포(겨눈 곳) · CIWS(가까운 1인칭 플레이어) · 나머지는 정거장 쪽으로 천천히
            Vector3 sweepP = sweepState == 2 ? Vector3.Lerp(sweepA, sweepB, Mathf.Clamp01(sweepT)) : sweepState == 1 ? sweepA : c;
            for (int t = 0; t < 8; t++)
            {
                int i = MainR + t;
                Rig r = rigs[t];
                if (r == null || partHp[i] <= 0f) continue;
                if (i == sweepGun && sweepState != 0) Aim(r, sweepP, sweepState == 2 ? 120f : 40f, dt);
                else if (i >= SecFR && i <= SecAL && secLeft[i - SecFR] > 0) Aim(r, secAim[i - SecFR], 60f, dt);
                else if (i >= CiwsR && ciwsOn) Aim(r, ciwsPos, 140f, dt);
                else Aim(r, c, 25f, dt);
            }
            Sweep(dt, live, c);
            // 부포 발사
            for (int k = 0; k < 4; k++)
            {
                if (secLeft[k] <= 0) continue;
                if (partHp[SecFR + k] <= 0f || !live) { secLeft[k] = 0; continue; }
                if (now < secShot[k]) continue;
                secLeft[k]--;
                secShot[k] = now + 0.35f;
                Vector3 mz = Muzzle(SecFR + k);
                EnemyShot.Bolt(station, mz, (secAim[k] + Random.insideUnitSphere * 1.5f) - mz, EnemyDefs.SecDamage * DmgMul, 3.4f);
            }
            // CIWS: 가까운 1인칭 플레이어에 6연사
            for (int k = 0; k < 2; k++)
            {
                if (partHp[CiwsR + k] <= 0f || !ciwsOn) { ciwsLeft[k] = 0; continue; }
                if (ciwsLeft[k] == 0 && now >= nextCiws[k]) { ciwsLeft[k] = EnemyDefs.CiwsBurst; ciwsShot[k] = now + 0.3f; nextCiws[k] = now + EnemyDefs.CiwsEvery; }
                if (ciwsLeft[k] > 0 && now >= ciwsShot[k])
                {
                    ciwsLeft[k]--;
                    ciwsShot[k] = now + 0.11f;
                    Vector3 mz = Muzzle(CiwsR + k);
                    Vector3 lead = ciwsPos + ciwsVel * Mathf.Min(1.5f, Vector3.Distance(mz, ciwsPos) / EnemyDefs.BoltSpeed);
                    EnemyShot.Bolt(station, mz, (lead + Random.insideUnitSphere * 1.4f) - mz, EnemyDefs.CiwsDamage * DmgMul, 3f);
                }
            }
            CatapultLights(now);
            Damaged(now);
            MassUpdate(dt);   // v162 덩치 · 폭격 띠 (반응로는 3페이즈에 열림 — NextPhase)
            if (reactorT >= 0f && reactorT < 1f)
            {
                reactorT = Mathf.Min(1f, reactorT + dt / 2.5f);
                float e = Mathf.SmoothStep(0f, 1f, reactorT);
                if (shutter != null)
                {
                    float s = Mathf.Lerp(1f, 0.06f, Mathf.Clamp01(reactorT * 2f));
                    shutter.localScale = new Vector3(shutterScale.x, shutterScale.y * s, shutterScale.z);
                    Bounds bb = shutter.GetComponent<MeshFilter>().sharedMesh.bounds;
                    shutter.localPosition = shutterFrom + Vector3.up * (bb.extents.y * (1f - s));
                }
                if (reactor != null) reactor.localPosition = Vector3.Lerp(reactorFrom, reactorTo, Mathf.Clamp01((e - 0.3f) / 0.7f));
            }
        }

        // 스윕 빔: 예고선(깜빡임) → 1.2초 동안 A → B를 훑음, 닿는 모듈에 초당 150/1.2 (방어막·탄막 소거장은 모듈 피해에서 감쇄)
        private void Sweep(float dt, bool live, Vector3 c)
        {
            bool gunUp = partHp[sweepGun] > 0f;
            Vector3 sweepP = sweepState == 2 ? Vector3.Lerp(sweepA, sweepB, Mathf.Clamp01(sweepT)) : sweepState == 1 ? sweepA : c;
            Vector3 mz = Muzzle(sweepGun);
            bool warn = live && sweepState == 1 && gunUp;
            warnA.enabled = warnB.enabled = warnLine.enabled = warn && Mathf.Repeat(Time.time, 0.3f) < 0.2f;
            if (warn)
            {
                warnA.SetPosition(0, mz); warnA.SetPosition(1, sweepA);
                warnB.SetPosition(0, mz); warnB.SetPosition(1, sweepB);
                warnLine.SetPosition(0, sweepA); warnLine.SetPosition(1, sweepB);
            }
            SweepFan(live && gunUp && sweepState != 0, mz, sweepState == 2 ? sweepP : sweepA, sweepB, sweepState == 1);
            bool firing = live && sweepState == 2 && gunUp;
            if (firing && !beam.enabled) Sfx.At("en.rail", mz, 1f, 0.8f);   // v052 스윕 시작
            beam.enabled = beamCore.enabled = firing;
            if (!firing) return;
            sweepT += dt / EnemyDefs.SweepTime;
            Vector3 dir = (sweepP - mz).normalized;
            Vector3 end = sweepP + dir * 25f;
            if (PhaseBarrier.Any && PhaseBarrier.Cross(mz, end, out Vector3 bp, EnemyDefs.SweepDamage / EnemyDefs.SweepTime * dt)) end = bp;   // v059 위상 방벽
            else if (Physics.Raycast(mz, dir, out RaycastHit h, Vector3.Distance(mz, end), GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                end = h.point;
                StationSection s = h.collider.GetComponentInParent<StationSection>();
                if (s != null && s.State != SectionState.Lost) s.Damage(EnemyDefs.SweepDamage / EnemyDefs.SweepTime * dt * DmgMul, h.point, dir, 1.2f);
                if (Time.time >= nextSweepFx)
                {
                    nextSweepFx = Time.time + 0.05f;
                    DotFx.Spark(h.point, -dir + Random.insideUnitSphere * 0.5f, 3f, SweepCol, 5);
                    if (Random.value < 0.35f) DotFx.Flame(h.point, -dir, 2.4f);
                }
            }
            IPlayerTarget pl = PlayerTargets.Near(Pos);
            if (!sweepHitPlayer && pl != null && SegDist(mz, end, pl.Pos) < 1.6f) { sweepHitPlayer = true; pl.TakeHit(EnemyDefs.SweepPlayerHit * DmgMul, end); }
            float wob = 1f + Mathf.Sin(Time.time * 60f) * 0.15f;
            beam.startWidth = beam.endWidth = 2.6f * wob;
            beam.SetPosition(0, mz); beam.SetPosition(1, end);
            beamCore.SetPosition(0, mz); beamCore.SetPosition(1, end);
            DotFx.Muzzle(mz, dir, 6.5f, SweepCol);   // v157 쏘는 동안 포구가 계속 타오름 (예전 = 선만)
            if (sweepT >= 1f) StopSweep();
        }

        // v056 범위 채움: 예고 중엔 전체 범위가 맥동, 발사 중엔 아직 안 훑은 쪽만 (끝은 빔처럼 25m 더 뻗음)
        private static readonly int FxColorId = Shader.PropertyToID("_Color");
        private static readonly Color SweepCol = new Color(1f, 0.45f, 0.55f);
        private void SweepFan(bool on, Vector3 mz, Vector3 a, Vector3 b, bool warn)
        {
            if (sweepFanR == null) return;
            sweepFanR.enabled = on;
            if (!on) return;
            Vector3 ea = a + (a - mz).normalized * 25f, eb = b + (b - mz).normalized * 25f;
            Transform t = sweepFanR.transform;
            sweepFan.vertices = new[] { t.InverseTransformPoint(mz), t.InverseTransformPoint(ea), t.InverseTransformPoint(eb) };
            sweepFan.RecalculateBounds();
            float k = warn ? 0.55f + 0.45f * Mathf.Sin(Time.time * 14f) : 0.7f;
            sweepFanMat.SetColor(FxColorId, new Color(0.85f, 0.14f, 0.18f, 0.08f * k));   // v157 점무늬 (옅은 만큼 성긴 점) · v172 1/3로 (범위는 양끝 줄이 보여 줌)
        }

        private void StopSweep()
        {
            sweepState = 0;
            if (sweepFanR != null) sweepFanR.enabled = false;
            nextSweep = Time.time + SweepGap;
            beam.enabled = beamCore.enabled = warnA.enabled = warnB.enabled = warnLine.enabled = false;
        }

        private bool LaunchReady(float now) => launching || LaunchCue || (refillAt >= 0f && now >= refillAt - EnemyDefs.ReadyTime);

        // 유도등: 사출 중이면 기체 자리(가속 = 시간²)를 따라 밝은 칸들이 앞으로, 발진 대기 중이면 전체가 깜빡임. 평소엔 어두운 주황
        //  v048 아틀라스 발광을 속성 블록으로 낮추는 방식은 화면에서 차이가 거의 안 보여 → 재질을 통째로 바꿈 (예전 가운데 줄과 같은 색)
        private void CatapultLights(float now)
        {
            if (catLights.Count == 0) return;
            float s = (now - rideStart) / EnemyDefs.CatapultTime;
            bool ride = s >= 0f && s <= 1.1f;
            float head = s * s;
            bool ready = LaunchReady(now) && !ride && Mathf.Repeat(now, 0.5f) < 0.25f;
            for (int i = 0; i < catLights.Count; i++)
            {
                Renderer r = catLights[i];
                if (r == null) continue;
                float u = catU[i];
                bool hot = ride ? u <= head + 0.05f && u > head - 0.25f : ready;
                Material want = hot ? catHot : catOff[i];
                if (r.sharedMaterial != want) r.sharedMaterial = want;
            }
        }

        // 다친 부위: 50% 아래 연기, 25% 아래 불티 · 부서진 자리(fires)는 계속 불·연기
        private void Damaged(float now)
        {
            for (int i = 0; i < NParts; i++)
            {
                float h = PartHp01(i);
                if (h <= 0f || h >= 0.5f || now < nextSmoke[i]) continue;
                nextSmoke[i] = now + (h < 0.25f ? 0.25f : 0.5f) * Random.Range(0.7f, 1.3f);
                if (!PartPoint(i, out Vector3 p)) continue;
                Vector3 up = transform.up;
                float sz = (i <= Engine ? 5.5f : 3f) * Random.Range(0.8f, 1.3f) * Scale / 1.5f;   // v218 2D 그림 → 3D 도트 연기 · 불
                DotFx.Smoke(p, up * Random.Range(2f, 4f) + Random.insideUnitSphere * 0.8f + vel, sz, Smoke * Random.Range(0.85f, 1.1f), 0.9f, 1.5f);
                if (h < 0.25f)
                {
                    DotFx.Flame(p, up, sz * 0.5f);
                    if (Random.value < 0.4f) DotFx.Spark(p, up + Random.insideUnitSphere * 0.6f, sz * 0.5f, new Color(1f, 0.7f, 0.4f), 4);
                }
            }
            HullLook(HullR);
            HullLook(HullL);
            if (fires.Count == 0 || now < nextFire) return;
            nextFire = now + Random.Range(0.07f, 0.13f);
            Vector3 f = transform.TransformPoint(fires[Random.Range(0, fires.Count)] + Random.insideUnitSphere * 1.4f);
            Vector3 n = transform.up;
            float fz = Scale / 1.5f;
            if (Random.value < 0.7f) DotFx.Flame(f, n + Random.insideUnitSphere * 0.3f, Random.Range(2.6f, 4.6f) * fz);
            else DotFx.Smoke(f, n * Random.Range(2f, 4f) + vel, Random.Range(6f, 10f) * fz, Smoke, 0.9f, 1.9f);
        }

        private static readonly Color Smoke = new Color(0.4f, 0.38f, 0.38f);

        // 부위 위 한 점 (렌더러 하나를 골라 그 범위 안)
        private bool PartPoint(int i, out Vector3 p)
        {
            p = transform.position;
            Renderer[] rs = partRends[i];
            if (rs == null || rs.Length == 0) return false;
            for (int k = 0; k < 4; k++)
            {
                Renderer r = rs[Random.Range(0, rs.Length)];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                p = b.center + Vector3.Scale(b.extents, new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-0.8f, 0.8f), Random.Range(-0.8f, 0.8f)));
                return true;
            }
            return false;
        }

        private Vector3 PartCenter(int i)
        {
            Renderer[] rs = partRends[i];
            bool any = false;
            var b = new Bounds();
            if (rs != null)
                foreach (Renderer r in rs)
                {
                    if (r == null || !r.enabled) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
            return any ? b.center : parts[i] != null ? parts[i].transform.position : transform.position;
        }

        private Vector3 Muzzle(int part)
        {
            Rig r = part >= MainR && part <= CiwsL ? rigs[part - MainR] : null;
            // v057 부위가 부서져 포탑 오브젝트가 없어진 뒤에도 불리던 문제 (MissingReferenceException) → 살아 있는 총구만
            if (r == null || r.muzzles.Count == 0 || r.pitch == null) return parts[part] != null ? parts[part].transform.position + transform.up * 2f : transform.position;
            Vector3 m = Vector3.zero;
            int n = 0;
            foreach (Transform t in r.muzzles) if (t != null) { m += t.position; n++; }
            if (n == 0) return parts[part] != null ? parts[part].transform.position + transform.up * 2f : transform.position;
            return m / n + r.pitch.forward * 1.2f;
        }

        // 포탑을 target 쪽으로: 받침은 붙은 면 위에서 좌우만, 포신은 그 면에서 0~85° (v046 아래 매달린 포탑은 면 = 선체 밑, 위 = 아래)
        private void Aim(Rig r, Vector3 target, float degPerSec, float dt)
        {
            if (r.yaw == null || !r.yaw.gameObject.activeInHierarchy) return;
            Vector3 up = r.down ? -transform.up : transform.up;
            Vector3 to = target - r.yaw.position;
            Vector3 flat = Vector3.ProjectOnPlane(to, up);
            if (flat.sqrMagnitude > 0.01f) r.yaw.rotation = Quaternion.RotateTowards(r.yaw.rotation, Quaternion.LookRotation(flat, up), degPerSec * dt);
            float elev = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(to, up), flat.magnitude) * Mathf.Rad2Deg, 0f, 85f);
            r.pitch.localRotation = Quaternion.RotateTowards(r.pitch.localRotation, Quaternion.Euler(-elev, 0f, 0f), degPerSec * dt);
        }

        private void OpenReactor()
        {
            if (reactorOpen) return;
            reactorOpen = true;
            reactorT = 0f;
            LastPartText = "중앙 반응로 노출 (약점 ×2.5)";
            LastPartTime = Time.time;
            if (reactor != null)
                foreach (Collider c in reactor.GetComponentsInChildren<Collider>(true)) { Weakpoint w = MakeWeak(c.gameObject, -1); w.Mul = EnemyDefs.ReactorWeak; }
            Vector3 at = reactor != null ? reactor.position : transform.position;
            PixelFx.Play(PixelFx.Starburst, at, Vector3.zero, 0.2f, null, 1f, 1f, new Color(1f, 0.55f, 0.65f));
        }

        protected override float SlowMul => 0f;   // 겉면·겨눌 자리 계산은 Battlecruiser.Hull.cs (v217 실제 부품 상자)

        // 반응로(약점): 장갑 무시 × 약점 배율 2.5 (무기 약점 배율과 곱)
        public override bool Hit(float dmg) => !parked && !incoming && base.Hit(dmg);   // v125 정박 = 무적 · v152 다가오는 중도

        public override bool HitFp(float dmg, Collider col, Vector3 from, WeaponDef w)
        {
            if (parked || incoming) return false;
            Weakpoint wp = col != null ? col.GetComponent<Weakpoint>() : null;
            if (wp != null && wp.Owner == this && wp.Part < 0 && reactorOpen) return TakeDamage(dmg * w.WeakMul(EnemyDefs.ReactorWeak));
            return base.HitFp(dmg, col, from, w);
        }

        // 정거장 포탑: 본체 + 쏜 쪽에서 가장 가까운 살아 있는 부위에 30% 더
        public override bool HitFrom(float dmg, Vector3 from, TechNode n)
        {
            if (parked || incoming) return false;
            if (base.HitFrom(dmg, from, n)) return true;
            return Spill(from, dmg);   // v217 부위 가운데가 아니라 겉면이 가장 가까운 부위
        }

        protected override bool HitPart(int i, float dmg)
        {
            if (parked || incoming || i < 0 || i >= NParts || partHp[i] <= 0f || hp <= 0f) return false;
            partHp[i] -= dmg;
            if (partHp[i] > 0f) return false;
            NetWorld.SendEvent(this, EvPart, i);
            return KillPart(i, true);
        }

        // 부위 파괴: 연쇄 폭발 + 부위별 연출. bonus = 본체 피해 (선체와 함께 날아간 무장은 없음)
        private bool KillPart(int i, bool bonus)
        {
            partHp[i] = 0f;
            Vector3 at = PartCenter(i);
            float big = i <= Engine ? 2.2f : 1f;
            GrayboxFx.Burst(at, 3.5f * big, new Color(1f, 0.6f, 0.4f));
            PixelFx.Play(PixelFx.Explosion, at, Vector3.zero, 0.12f * big * WeaponFx.Scale, null, 1f, 1f, Color.white);
            PixelFx.Play(PixelFx.Blast, at + Random.insideUnitSphere * 2f * big, Vector3.zero, 0.09f * big, null, 1f);
            if (i == sweepGun && sweepState != 0) StopSweep();
            if (i >= SecFR && i <= SecAL) secLeft[i - SecFR] = 0;
            if (i == PodR || i == PodL) podLeft[i - PodR] = 0;
            if (i >= MainR) LoseSolids(i);   // v217
            if (i >= MainR && i <= CiwsL) BlowTurret(i);
            else if (i == PodR || i == PodL) { BlowOff(parts[i], 6f); parts[i] = null; }
            else if (i == HullR || i == HullL) BreakHull(i);
            else if (i == Engine) KillEngine();
            if (bonus) { LastPartText = $"{Names[i]} 파괴"; LastPartTime = Time.time; }
            if (!bonus) return false;
            bool kill = TakeDamage(Bonus(i));
            if (!kill && partHp[HullR] <= 0f && partHp[HullL] <= 0f) OpenReactor();
            return kill;
        }

        // 포탑: 받침은 그을려 남아 불타고, 포탑은 날아감
        private void BlowTurret(int i)
        {
            Rig r = rigs[i - MainR];
            if (r != null && r.barbette != null)
            {
                Scorch(r.barbette);
                fires.Add(transform.InverseTransformPoint(r.barbette.position));
            }
            BlowOff(parts[i], i <= MainL ? 5f : 7f);
            parts[i] = null;
        }

        // 부위를 떼어 돌며 날려 보냄 (조금 뒤 불붙어 타 없어짐 → 큰 덩어리가 오래 떠다니지 않게)
        private void BlowOff(GameObject g, float speed)
        {
            if (g == null) return;
            Transform t = g.transform;
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (Weakpoint w in t.GetComponentsInChildren<Weakpoint>(true)) Destroy(w);
            t.SetParent(null, true);
            var wb = g.AddComponent<WreckBurn>();
            wb.velocity = vel + transform.up * speed + Random.insideUnitSphere * speed * 0.4f;
            wb.spin = Random.insideUnitSphere * 140f;
            wb.drag = 0.1f;
            wb.maxAge = Random.Range(6f, 10f);
        }

        // 엔진: 분사구 불빛이 꺼지고 그을림 · 꼬리에 불, 속도 절반
        private void KillEngine()
        {
            foreach (Renderer r in nozzleGlows) if (r != null) r.enabled = false;
            GameObject g = parts[Engine];
            if (g != null)
            {
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Stern_WideNozzle") || t.name.StartsWith("Stern_Nozzle") || t.name.StartsWith("Stern_EnginePlate")) Scorch(t);
                foreach (Weakpoint w in g.GetComponentsInChildren<Weakpoint>(true)) Destroy(w);   // 이제 본체로 맞음
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Stern_WideNozzle_")) fires.Add(transform.InverseTransformPoint(t.position));
            }
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = transform.TransformPoint(new Vector3(Random.Range(model.min.x, model.max.x) * 0.6f, Random.Range(model.min.y, model.center.y), model.min.z + Random.Range(2f, 8f)));
                PixelFx.Play(k % 2 == 0 ? PixelFx.Blast : PixelFx.Explosion, p, Vector3.zero, Random.Range(0.1f, 0.16f), null, Random.Range(0.7f, 1.1f));
            }
        }

        // 그을림: 렌더러 색을 검게 (재질은 그대로, 속성 블록)
        private static void Scorch(Transform t)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r is TrailRenderer) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.15f));
                r.SetPropertyBlock(mpb);
            }
        }

        protected override void OnDie()
        {
            Downed = true;   // v152
            foreach (EnemyInterceptor f in fighters) if (f != null && f.Alive) f.SelfDestruct();
            fighters.Clear();
            EndMass();
            BossWreck.Play(transform.position, transform.rotation, Vector3.ProjectOnPlane(vel, Vector3.up), Scale, new Hurts(partHp, hurt));   // v162 배가 그대로 남아 터지며 두 동강 (예전 = 바로 사라지고 판 조각만)
        }
        protected override void KillFx() { }
        protected override void Shatter() { }

        private static float SegDist(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(a + ab * t, p);
        }
    }

    // v042 EN06-A 함재 요격기: 순항 15 m/s → 표적 35m 안에서 10 m/s로 늦추며 PR04 플라즈마 5연발 (각 9, 45 m/s)
    //  → 옆·바깥으로 빠져 선회 → 다시 접근. 표적: 1인칭 플레이어가 가까우면 가끔 플레이어, 아니면 요격·방어 모듈(없으면 코어)
    //  모함이 격침되면 자폭. 보상 없음 · 경장갑(K-44 ×1.2). 탄막(PR04)은 방어 모듈이 막음
    //  v043 사출: 배틀크루저 중앙 발사 통로(캐터펄트)를 따라 1.4초 가속(모함 기준 자리) → 함수로 튀어 나와 순항 속도로 줄며 정거장 쪽으로 기수를 듦
    //  v043 분사 꼬리 길이 절반 (1.4 → 0.7m, 꼬리처럼 길어 보이지 않게)
    public class EnemyInterceptor : Enemy
    {
        public override string Status => state == 0 ? "발진" : state == 2 ? "소사" : state == 3 ? "이탈" : "접근";
        public override byte NetState { get => (byte)state; set { if (value == state || state == 0) return; if (value == 2) { shotsLeft = EnemyDefs.PlasmaBurst; nextShot = Time.time; stateEnd = Time.time + 4f; } state = value; } }
        public override void NetWrite(System.IO.BinaryWriter w, bool late)
        {
            base.NetWrite(w, late);
            w.Write(mother != null ? mother.NetId : (ushort)0);
            w.Write(state == 0);
            NetWorld.V3(w, rideA); NetWorld.V3(w, rideB); w.Write(rideTime);
        }
        public override void NetRead(System.IO.BinaryReader r)
        {
            base.NetRead(r);
            var m = NetWorld.Find(r.ReadUInt16()) as EnemyBattlecruiser;
            bool ride = r.ReadBoolean();
            Vector3 a = NetWorld.V3(r), b = NetWorld.V3(r);
            float t = r.ReadSingle();
            if (m == null) return;
            if (ride) Catapult(m, a, b, t); else { mother = m; hadMother = true; }
            m.NetFighter(this, ride);
        }

        private static readonly Color Trail = new Color(1f, 0.62f, 0.25f);
        private EnemyBattlecruiser mother;
        private bool hadMother, hunting, huntCraft;   // v107 huntCraft = 조종 중인 함재기를 쫓음
        private int state = 1, shotsLeft;   // 0 캐터펄트 · 1 접근 · 2 소사 · 3 이탈 · 4 사출 직후
        private float stateEnd, nextShot, rideT, rideTime = 1.4f;
        private ShipFlame jet;
        private Vector3 launchVel, breakDir, rideA, rideB;
        private StationSection target;
        private readonly List<Vector3> guns = new List<Vector3>();
        private Vector3 tail = new Vector3(0f, 0f, -2f);
        private int gunIdx;

        // v043 캐터펄트: 모함 기준 a → b를 time초 동안 가속(거리 ∝ 시간²)
        public void Catapult(EnemyBattlecruiser m, Vector3 a, Vector3 b, float time)
        {
            mother = m;
            hadMother = m != null;
            rideA = a;
            rideB = b;
            rideTime = Mathf.Max(0.3f, time);
            rideT = 0f;
            state = 0;
        }

        protected override void Build()
        {
            List<GameObject> ps = ModelParts();
            if (ps != null)
            {
                foreach (GameObject p in ps) if (p.name.StartsWith("Prong_CannonBarrel")) guns.Add(p.transform.localPosition + Vector3.forward * 0.25f);
                Bounds b = PartBounds(ps, p => true);
                tail = new Vector3(0f, b.center.y, b.min.z);
            }
            else
            {
                SBlk("Body", Vector3.zero, new Vector3(0.9f, 0.6f, 3.6f), Hull.Skin.ExtArmor, SkinHull, null, true);
                for (int s = -1; s <= 1; s += 2) SBlk("Prong", new Vector3(s * 0.9f, 0f, 0.6f), new Vector3(0.3f, 0.3f, 3f), Hull.Skin.Bolted, SkinStripe, null, true);
            }
            if (guns.Count == 0) guns.Add(new Vector3(0f, 0f, 2f));
        }

        public const float CraftHuntRange = 260f, CraftHuntChance = 0.5f;   // v107

        public void SelfDestruct()
        {
            if (hp <= 0f || Puppet) return;
            GoneBy = 2;
            hp = 0f;
            DotFx.Kill(transform.position, 2.4f);
            Destroy(gameObject);
        }

        private Vector3 Aim()
        {
            IPlayerTarget pl = PlayerTargets.Near(Pos);
            if (hunting && pl != null) return pl.Pos;
            if (huntCraft)
            {
                HangarModule hc = HangarModule.Targetable;   // 은신하거나 내리면 놓침 → 정거장으로
                if (hc != null)
                {
                    float tt = Vector3.Distance(Pos, hc.ShipPos) / EnemyDefs.PlasmaSpeed;
                    return hc.ShipPos + hc.Velocity * Mathf.Min(tt, 1.5f);   // 리드
                }
                huntCraft = false;
            }
            if (target == null || target.State == SectionState.Lost) target = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Command);
            return target != null ? target.Center : station.transform.position;
        }

        private void NewRun()
        {
            IPlayerTarget pl = PlayerTargets.Near(Pos);
            hunting = pl != null && pl.Exposed && (pl.Pos - Pos).sqrMagnitude < 90f * 90f && Random.value < 0.35f;
            HangarModule hc = HangarModule.Targetable;
            huntCraft = !hunting && hc != null && (hc.ShipPos - Pos).sqrMagnitude < CraftHuntRange * CraftHuntRange && Random.value < CraftHuntChance;
            target = null;
            if (!hunting && !huntCraft)
            {
                // 모듈 중 무작위 (요격·방어 먼저)
                var pool = new List<StationSection>();
                foreach (StationSection s in station.Sections)
                    if (s != null && s.State != SectionState.Lost && (s.Type == ModuleType.Interceptor || s.Type == ModuleType.Defense)) pool.Add(s);
                target = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : station.Core;
            }
            state = 1;
        }

        // v050 비행: 늘 기수 방향으로 날고(미끄러짐 없음) 기수는 초당 turn°까지만 돎 · 속도는 가속도 한계 → 곡선 궤적. 도는 쪽으로 기울임(뱅크 최대 55°)
        //  (v042~049: 상태가 바뀔 때마다 속도가 순간적으로 꺾이고 기수만 220°/초로 따라 돌아 각진 궤적)
        private Vector3 heading;
        private float flySpd, bank;

        // v051 두 배가 된 요격기 잔해(판재 여러 장)가 정거장 둘레에 오래 남아 전술 뷰를 가림 → 판재 2장 + 12초 안에 사라짐
        protected override void Shatter() => ShardFx.Plates(transform, Velocity, transform.position, 2, 2f, 12f);

        private Vector3 Fly(Vector3 want, float speed, float turn, float dt)
        {
            if (heading == Vector3.zero || Puppet) heading = transform.forward;
            Vector3 prev = heading;
            if (want.sqrMagnitude > 1e-4f) heading = Vector3.RotateTowards(heading, want.normalized, turn * Mathf.Deg2Rad * dt, 0f).normalized;
            flySpd = Mathf.MoveTowards(flySpd, speed, (flySpd > speed ? EnemyDefs.FighterDecel : EnemyDefs.FighterAccel) * dt);
            Vector3 up = Mathf.Abs(heading.y) > 0.95f ? transform.up : Vector3.up;
            float yawRate = Vector3.SignedAngle(Vector3.ProjectOnPlane(prev, up), Vector3.ProjectOnPlane(heading, up), up) / Mathf.Max(1e-4f, dt);
            bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 0.6f, -55f, 55f), 1f - Mathf.Exp(-5f * dt));
            rb.MoveRotation(Quaternion.LookRotation(heading, up) * Quaternion.Euler(0f, 0f, bank));
            return heading * flySpd;
        }

        protected override Vector3 Think(float dt)
        {
            if (hadMother && (mother == null || !mother.Alive)) { SelfDestruct(); return Vector3.zero; }
            float now = Time.time;
            Vector3 p = Pos, c = station.transform.position;
            Vector3 want;
            float speed = Def.Speed, turn = 90f;
            switch (state)
            {
                case 0:   // 캐터펄트: 통로 바닥을 따라 가속 (모함과 같이 돎)
                {
                    if (mother == null) { state = 4; stateEnd = now + 1f; heading = transform.forward; flySpd = Def.Speed; return heading * flySpd; }
                    rideT += dt / rideTime;
                    float s = Mathf.Clamp01(rideT);
                    Transform mt = mother.transform;
                    Vector3 wantP = mt.TransformPoint(Vector3.Lerp(rideA, rideB, s * s));
                    rb.MoveRotation(mt.rotation);
                    if (rideT >= 1f)
                    {
                        state = 4;
                        stateEnd = now + 1.6f;
                        heading = (mt.forward + mt.up * 0.08f).normalized;
                        flySpd = 2f * Vector3.Distance(rideA, rideB) / rideTime;
                        launchVel = mother.Velocity;
                        PixelFx.Play(PixelFx.Puff, p, Vector3.zero, 0.06f, null, 1.3f, 0.5f, new Color(0.9f, 0.92f, 0.95f), -mt.forward * 3f);
                        DotFx.Spark(p, -mt.forward, 2.2f, new Color(1f, 0.8f, 0.5f), 6);
                    }
                    return (wantP - p) / Mathf.Max(1e-4f, dt);   // 정거장 밀어내기·기수 돌리기·꼬리 없음
                }
                case 4:   // 사출 직후: 빠르게 튀어 나와 순항 속도로 줄며 정거장 쪽으로 천천히 기수를 듦
                    want = (heading + (c - p).normalized * 0.6f).normalized;
                    turn = 45f;
                    launchVel = Vector3.MoveTowards(launchVel, Vector3.zero, 2f * dt);   // 모함 속도는 서서히 잃음
                    if (now >= stateEnd) NewRun();
                    break;
                case 2:   // 소사: 늦추며 기수가 표적을 향하면 5연발
                {
                    Vector3 aim = Aim();
                    Vector3 to = aim - p;
                    want = to;
                    speed = EnemyDefs.FighterAttack;
                    turn = 120f;
                    if (now >= nextShot && shotsLeft > 0 && Vector3.Angle(heading, to) < 25f)
                    {
                        shotsLeft--;
                        nextShot = now + 0.14f;
                        Vector3 from = transform.TransformPoint(guns[gunIdx++ % guns.Count]);
                        EnemyShot.Plasma(station, from, (aim - from) + Random.insideUnitSphere * 0.8f, EnemyDefs.PlasmaDamage * DmgMul);
                    }
                    if (shotsLeft <= 0 || to.magnitude < 12f || now >= stateEnd)
                    {
                        state = 3;
                        Vector3 outward = (p - c).sqrMagnitude > 0.01f ? (p - c).normalized : Vector3.up;
                        breakDir = (Vector3.Cross(to.normalized, Random.onUnitSphere).normalized + outward * 1.2f).normalized;
                        stateEnd = now + Random.Range(2.5f, 3.5f);
                    }
                    break;
                }
                case 3:   // 이탈: 옆·바깥으로 크게 돌아 빠짐
                    want = breakDir;
                    speed = Def.Speed * 1.2f;
                    if (now >= stateEnd) NewRun();
                    break;
                default:  // 접근
                {
                    Vector3 to = Aim() - p;
                    want = to;
                    if (to.magnitude < EnemyDefs.FighterEngage) { state = 2; shotsLeft = EnemyDefs.PlasmaBurst; nextShot = now + 0.1f; stateEnd = now + 4f; }
                    break;
                }
            }
            // 정거장에 부딪히지 않게: 모듈 끝 + 6m 안이면 기수를 바깥으로 (속도를 직접 꺾지 않음)
            Vector3 off = p - c;
            float keep = station.Extent + 6f;
            if (off.sqrMagnitude < keep * keep && off.sqrMagnitude > 0.01f) { want = want.normalized + off.normalized * (1f - off.magnitude / keep) * 3f; turn = Mathf.Max(turn, 150f); }
            Vector3 v = Fly(want, speed, turn, dt) + launchVel;
            // v157 분사 불꽃 = 우리 함재기와 같은 원뿔 (예전 = 끊어지는 짧은 선)
            if (jet == null) jet = ShipFlame.Create(transform, tail, Vector3.back, 0.2f, 0.4f, 1.7f, Trail);
            jet.Set(Mathf.Clamp01(v.magnitude / Mathf.Max(1f, Def.Speed) * 0.8f));
            return v;
        }
    }

    // 적 투사체: PR01 소총탄(1 HP, 55 m/s, 8) · PR02 유도 미사일(20 HP, 28 m/s, 반경 3m 35) · v042 PR04 플라즈마(1 HP, 45 m/s, 9)
    //  - 방어 모듈 몫: CIWS·레이저·미사일이 PR02를 가장 먼저 노림, 감속장에 느려짐, 전기장에 터짐, 탄막 소거장이 지움
    // v127 색 규칙: 적은 테두리가 붉게 빛남 (ToonLit _RimColor · 속성 블록) — 무채색 데브리·정거장과 한눈에 갈림 (툰 셰이딩을 끄면 없음)
    public static class EnemyTint
    {
        public static readonly Color Rim = new Color(1f, 0.2f, 0.26f, 0.55f);   // v128 덜 분홍 · 조금 약하게
        private static readonly int RimId = Shader.PropertyToID("_RimColor");
        private static MaterialPropertyBlock mpb;
        public static void Apply(GameObject go)
        {
            if (go == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(RimId, Rim);
                r.SetPropertyBlock(mpb);
            }
        }
    }

    public class EnemyShot : Debris
    {
        public override TargetKind Kind => TargetKind.Projectile;
        public override Vector3 Velocity => vel;
        public override bool Threat => hp > 0f;
        public override string Label => bomb ? "폭격 미사일" : rocket ? "적 미사일" : plasma ? "적 플라즈마" : "적 탄";
        public bool Rocket => rocket;

        private bool rocket, plasma, decoyed, bomb;   // v161 bomb = 배틀크루저 폭탄 (유도 없음 · 떨어짐)
        public bool IsBomb => bomb;
        private float BlastR => bomb ? 4.2f : EnemyDefs.RocketRadius;
        private static Material[] bombMats;
        private Vector3 vel, baseVel, aim;
        private float dmg, life;
        private StationSection target;
        private static Material[] rocketMats;
        private static readonly Color PlasmaCol = new Color(1f, 0.5f, 0.66f), BoltCol = new Color(1f, 0.42f, 0.28f);
        private float smokeAt;

        private static GameObject Bare(string name, Vector3 at, Vector3 dir)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir));
            return go;
        }

        // v059 능동 교란체: 켜져 있는 동안 반경 안에서 새로 쏘는 적 탄은 ±14° 흐트러짐
        private static float jamUntil = -99f, jamR;
        private static Vector3 jamC;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShotStatics() { rocketMats = null; bombMats = null; jamUntil = -99f; }

        public static void Jam(Vector3 c, float r) { jamC = c; jamR = r; jamUntil = Time.time + 0.25f; }
        private static Vector3 Jammed(Vector3 from, Vector3 dir)
        {
            if (Time.time > jamUntil || (from - jamC).sqrMagnitude > jamR * jamR) return dir;
            return MannedTurret.Spread(dir.normalized, 14f);
        }

        // v059 교란: 유도탄이 플레어 쪽으로 빗나감 (정거장을 놓치고 수명이 다하면 터짐)
        public void Decoy(Vector3 from)
        {
            if (!rocket || bomb || decoyed || hp <= 0f) return;
            decoyed = true;
            target = null;
            Vector3 p = transform.position;
            Vector3 away = (p - from).normalized;
            aim = p + (Vector3.ProjectOnPlane(Random.onUnitSphere, away).normalized * 0.8f + away * 0.6f).normalized * 120f;
            life = Mathf.Min(life, 3.5f);
            GrayboxFx.Zap(p, p + Random.onUnitSphere * 2f, new Color(0.35f, 0.7f, 1f), 0.06f, 0.12f);
        }

        // v059 EMP·방벽: 그 자리에서 사그라짐 (폭발 피해 없음)
        public void Fizzle()
        {
            if (hp <= 0f) return;
            if (Puppet) { if (NetWorld.Mine) NetWorld.SendHit(this, 1e6f, false); return; }
            if (NetWorld.Muted) return;
            GoneBy = 3;
            hp = 0f;
            DotFx.Pop(transform.position, rocket ? 1.4f : 0.6f, new Color(0.45f, 0.75f, 1f));
            Destroy(gameObject);
        }

        // v042 PR04 플라즈마 (EN06-A): 분홍빛 짧은 탄, 45 m/s
        public static EnemyShot Plasma(Station st, Vector3 from, Vector3 dir, float damage, float life = 2.5f)
        {
            dir = dir.sqrMagnitude > 1e-6f ? Jammed(from, dir.normalized) : Vector3.forward;
            GameObject go = Bare("PR04", from, dir);
            DotShot.Attach(go, 0.34f, 1.5f, PlasmaCol, 0.05f);   // v157 일렁이는 빛 덩어리 (예전 = 분홍 네모) + 총구 섬광
            DotFx.Muzzle(from, dir, 1.1f, PlasmaCol);
            Sfx.At("en.plasma", from);   // v052
            go.layer = GB.DebrisLayer;
            var s = go.AddComponent<EnemyShot>();
            s.station = st;
            s.plasma = true;
            s.baseVel = s.vel = dir * EnemyDefs.PlasmaSpeed;
            s.dmg = damage;
            s.hp = s.maxHp = 1f;
            s.life = life;
            s.Size = 0.35f;
            s.burstColor = new Color(1f, 0.65f, 0.72f);
            return s;
        }

        public static EnemyShot Bolt(Station st, Vector3 from, Vector3 dir, float damage, float life = 1.5f)
        {
            dir = dir.sqrMagnitude > 1e-6f ? Jammed(from, dir.normalized) : Vector3.forward;
            GameObject go = Bare("PR01", from, dir);
            DotShot.Attach(go, 0.13f, 1.3f, BoltCol);
            DotFx.Muzzle(from, dir, 0.75f, BoltCol);
            Sfx.At("en.bolt", from);   // v052
            go.layer = GB.DebrisLayer;
            var s = go.AddComponent<EnemyShot>();
            s.station = st;
            s.baseVel = s.vel = dir * EnemyDefs.BoltSpeed;
            s.dmg = damage;
            s.hp = s.maxHp = 1f;
            s.life = life;
            s.Size = 0.3f;
            s.burstColor = new Color(1f, 0.6f, 0.4f);
            return s;
        }

        // v161 융단폭격 폭탄: 아래로 떨어지며 빨라짐 · 내구도가 낮아 방어 모듈·사격으로 터뜨릴 수 있음
        public override bool NetFast => true;
        // v182 손님: 유도 미사일·폭탄은 방장 것만 (소총탄·플라즈마는 저마다 그림)
        private static EnemyShot Shell() { var go = new GameObject("PR"); go.SetActive(false); var s = go.AddComponent<EnemyShot>(); Destroy(go); return s; }
        public override void NetWrite(System.IO.BinaryWriter w, bool late)
        {
            NetWorld.V3(w, baseVel); w.Write(dmg); w.Write(life);
            w.Write(target != null && target.Slot != null ? target.Slot.Key : (short)0);
            NetWorld.V3(w, aim);
        }
        public static EnemyShot NetShot(Station st, Vector3 p, bool bombKind, System.IO.BinaryReader r)
        {
            Vector3 v = NetWorld.V3(r);
            float d = r.ReadSingle(), l = r.ReadSingle();
            ModuleSlot sl = st.SlotOf(r.ReadInt16());
            Vector3 a = NetWorld.V3(r);
            EnemyShot s = bombKind ? Bomb(st, p, v, d) : LaunchRocket(st, p, sl != null ? sl.Module : null, d, v.sqrMagnitude > 0.01f ? v.normalized : Vector3.up);
            s.baseVel = s.vel = v;
            s.life = l + 1f;
            s.aim = a;
            return s;
        }
        protected override void NetBurst(byte by) { if (by == 3) { hp = Mathf.Max(hp, 0.1f); Fizzle(); } else Explode(transform.position); }

        public static EnemyShot Bomb(Station st, Vector3 from, Vector3 v, float damage)
        {
            if (NetWorld.Ghosting) return Shell();
            GameObject go = InterceptorFx.NewBody("PR05", from, 2.3f);
            if (bombMats == null || bombMats[0] == null) bombMats = new[] { GB.Lit(new Color(0.34f, 0.35f, 0.38f)), GB.Lit(new Color(0.16f, 0.16f, 0.18f)), GB.Lit(new Color(0.95f, 0.42f, 0.2f)) };
            go.GetComponent<MeshRenderer>().sharedMaterials = bombMats;
            go.transform.rotation = Quaternion.LookRotation(v, Vector3.forward);
            go.AddComponent<BoxCollider>().size = new Vector3(0.45f, 0.45f, 0.9f);
            go.layer = GB.DebrisLayer;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            DotShot.Attach(go, 0.3f, 1.9f, new Color(1f, 0.55f, 0.2f));   // v219 불빛을 끌고 쏟아짐
            DotFx.Smoke(from, Vector3.down * 6f, 4f, new Color(0.7f, 0.69f, 0.68f), 0.7f, 0.8f);
            Sfx.At("en.bomb", from, 0.8f, Random.Range(0.9f, 1.1f));
            var s = go.AddComponent<EnemyShot>();
            s.rb = body;
            s.rocket = s.bomb = true;
            s.station = st;
            s.baseVel = s.vel = v;
            s.aim = from + Vector3.down * 1000f;
            s.dmg = damage;
            s.hp = s.maxHp = 10f;
            s.life = 6f;
            s.Size = 1.3f;
            s.burstColor = new Color(1f, 0.55f, 0.3f);
            NetWorld.Track(s);
            return s;
        }

        public static EnemyShot LaunchRocket(Station st, Vector3 from, StationSection target, float damage, Vector3 launchUp)
        {
            if (NetWorld.Ghosting) return Shell();
            Sfx.At("en.rocket", from);   // v052
            // v157 요격 유도탄과 같은 몸통을 붉게 (예전 = 붉은 네모) · 맞는 상자 크기는 그대로
            GameObject go = InterceptorFx.NewBody("PR02", from, 1f);
            if (rocketMats == null || rocketMats[0] == null) rocketMats = new[] { GB.Lit(new Color(0.62f, 0.24f, 0.2f)), GB.Lit(new Color(0.2f, 0.17f, 0.18f)), GB.Lit(new Color(0.95f, 0.5f, 0.2f)) };
            go.GetComponent<MeshRenderer>().sharedMaterials = rocketMats;
            go.transform.localScale = Vector3.one * 1.45f;
            go.AddComponent<BoxCollider>().size = new Vector3(0.4f, 0.4f, 1.2f) / 1.45f;
            DotFx.Muzzle(from, launchUp, 1.8f);
            DotFx.Smoke(from, launchUp * 1.5f, 1.4f, new Color(0.7f, 0.69f, 0.68f), 0.8f, 0.9f);
            go.layer = GB.DebrisLayer;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var s = go.AddComponent<EnemyShot>();
            s.rb = body;
            s.rocket = true;
            s.station = st;
            s.target = target;
            s.aim = target != null ? target.Center : st.transform.position;
            s.baseVel = s.vel = (launchUp * 0.8f + (s.aim - from).normalized).normalized * EnemyDefs.RocketSpeed * 0.6f;
            s.dmg = damage;
            s.hp = s.maxHp = EnemyDefs.RocketHp;
            s.life = 9f;
            s.Size = 0.9f;
            s.burstColor = new Color(1f, 0.55f, 0.3f);
            NetWorld.Track(s);
            return s;
        }

        protected override void FixedUpdate()
        {
            if (station == null || hp <= 0f) { if (hp <= 0f) return; Destroy(gameObject); return; }
            float dt = Time.fixedDeltaTime;
            life -= dt;
            Vector3 p = transform.position;
            if (life <= 0f && !Puppet) { if (rocket && !bomb) Explode(p); else Destroy(gameObject); return; }
            if (bomb)
            {
                baseVel = Vector3.MoveTowards(baseVel, Vector3.down * 46f, 24f * dt);   // v219 32 → 46 m/s
                smokeAt += vel.magnitude * dt;
                if (smokeAt > (FxPiece.Crowded ? 7f : 3f)) { smokeAt = 0f; DotFx.Puff(p - vel.normalized * 1.6f, Vector3.zero, 0.8f, new Color(1f, 0.55f, 0.25f), 0.4f); }
            }
            else if (rocket)
            {
                if (!decoyed && target != null && target.State != SectionState.Lost) aim = target.Center;
                baseVel = Vector3.RotateTowards(baseVel, (aim - p).normalized * EnemyDefs.RocketSpeed, 2.4f * dt, 30f * dt);
                // v048 회색 연기 상자 꼬리(어색함) → 짧은 주황 분사 꼬리
                // v157 대형 포탑 미사일과 같은 분사 불꽃·연기 꼬리 (작게)
                if (vel.sqrMagnitude > 0.01f)
                {
                    Vector3 back = -vel.normalized;
                    TurretFx.Begin(0.55f, 0.6f);
                    TurretFx.MissileFlame(p + back * 0.75f, 1f);
                    smokeAt += vel.magnitude * dt;
                    if (smokeAt > (FxPiece.Crowded ? 5f : 2.2f)) { smokeAt = 0f; TurretFx.MissileSmoke(p + back * 0.6f, back, 1f); }
                    TurretFx.End();
                }
            }
            if (Puppet)   // v182 자리는 방장 것 · 터지는 때도 방장이 알림
            {
                vel = netVel;
                NetFollow(dt);
                if (vel.sqrMagnitude > 0.01f && rb != null) rb.MoveRotation(Quaternion.LookRotation(vel));
                return;
            }
            vel = baseVel * (1f - SlowNow);
            Vector3 step = vel * dt;
            float len = step.magnitude;
            if (len > 1e-5f && PhaseBarrier.Any && PhaseBarrier.Cross(p, p + step * 1.5f, out Vector3 bp, dmg)) { transform.position = bp; Fizzle(); return; }   // v059 위상 방벽
            if (len > 1e-5f && Physics.Raycast(p, step / len, out RaycastHit h, len + 0.3f, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                if (rocket) Explode(h.point);
                else { Section(h.collider)?.Damage(dmg, h.point, h.point - transform.position); DotFx.Spark(h.point, h.normal, plasma ? 1.4f : 0.9f, burstColor, 5); Destroy(gameObject); }
                return;
            }
            IPlayerTarget pl = PlayerTargets.Near(p);
            if (pl != null && SegDist(p, p + step, pl.Pos) < (rocket ? 1.2f : 0.7f))
            {
                if (rocket) Explode(p);
                else { pl.TakeHit(dmg, p); Destroy(gameObject); }
                return;
            }
            // v107 조종 중인 함재기도 맞음 (은신 중이어도 · Drift 앵커 정면 방어막이면 사그라짐)
            HangarModule hc = HangarModule.Hittable;
            if (hc != null && SegDist(p, p + step, hc.ShipPos) < hc.HitRadius + (rocket ? 1.2f : 0.4f))
            {
                if (hc.ShieldBlocks(p)) { Fizzle(); return; }
                if (rocket) Explode(p);
                else { hc.TakeHit(dmg, p); DotFx.Spark(p, -vel, 1.1f, burstColor, 5); Destroy(gameObject); }
                return;
            }
            if (rocket && !bomb && (aim - p).sqrMagnitude < 1f) { Explode(p); return; }
            if (rb != null) { rb.MovePosition(p + step); if (vel.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.LookRotation(vel)); }
            else { transform.position = p + step; if (vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(vel); }
            if ((p - station.transform.position).sqrMagnitude > 220f * 220f) Destroy(gameObject);
        }

        protected override void OnCollisionEnter(Collision c) { }

        // 반경 3m 안 모듈마다 35 (방어막 감쇄는 모듈 Damage에서). 플레이어도 맞음
        private void Explode(Vector3 at)
        {
            hp = 0f;
            GoneBy = 2;
            DotFx.Boom(at, BlastR * 0.9f);
            Sfx.At("exp.small", at, 1f, 0.9f);   // v157 소리도 없었음
            var hitSecs = new HashSet<StationSection>();
            foreach (Collider col in Physics.OverlapSphere(at, BlastR, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                StationSection s = Section(col);
                if (s != null && hitSecs.Add(s)) { Vector3 cp = col is MeshCollider mc0 && !mc0.convex ? s.Center : col.ClosestPoint(at); s.Damage(dmg, cp, cp - at, 1.3f); }
            }
            IPlayerTarget pl = PlayerTargets.Near(at);
            if (pl != null && (pl.Pos - at).sqrMagnitude < BlastR * BlastR) pl.TakeHit(dmg, at);
            HangarModule hc = HangarModule.Hittable;   // v107 함재기
            if (hc != null)
            {
                float rr = BlastR + hc.HitRadius;
                if ((hc.ShipPos - at).sqrMagnitude < rr * rr) hc.TakeHit(dmg, at);
            }
            Destroy(gameObject);
        }

        private static StationSection Section(Collider c)
        {
            if (c == null) return null;
            StationSection s = c.GetComponentInParent<StationSection>();
            if (s != null) return s.State == SectionState.Lost ? null : s;
            ModuleSlot slot = c.GetComponentInParent<ModuleSlot>();
            if (slot == null) return null;
            return slot.Module != null ? slot.Module : slot.Station.Core;
        }

        private static float SegDist(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(a + ab * t, p);
        }
    }

    // v025 적 처치: 몸을 이루는 상자들이 떨어져 나가 돌며 흩어지고 작아지며 사라짐 (콜라이더·약점은 떼어 냄)
    // v043 큰 조각(가장 긴 변 3.5m · 둘째 변 2m 이상)은 큰 다면체 대신 넓은 판재 잔해(두께 0.28m, 쏘면 부서짐) + 부스러기로 → 떠다니며 시야를 덜 가림
    // v050 도약 진입: 기수 방향으로 길게 늘어난 모습(빛줄기)에서 time초에 걸쳐 제 모양으로 줄어듦 + 섬광 · 잠깐 점광원 · 뒤로 빛줄기
    //  (모든 적 함선 공통, Enemy.Spawn. v051 늘어나는 동안은 콜라이더를 꺼 둠 — 7배 늘어난 상자가 데브리·잔해를 밀쳐 내지 않게)
    public class WarpIn : MonoBehaviour
    {
        private static readonly Color Flash = new Color(0.75f, 0.92f, 1f);
        private float time = 0.75f, t, size = 2f;
        private Vector3 s0 = Vector3.one;   // v128 원래 크기 (배틀크루저 1.5배를 지키게)
        private Light lamp;
        private readonly List<Collider> off = new List<Collider>();

        public static void Play(Transform root, float size, Color col, float time)
        {
            var w = root.gameObject.AddComponent<WarpIn>();
            Sfx.At(size >= 30f ? "en.warpbig" : "en.warp", root.position);   // v052
            foreach (Collider c in root.GetComponentsInChildren<Collider>(false)) if (c.enabled) { c.enabled = false; w.off.Add(c); }
            w.time = time;
            w.size = Mathf.Max(1f, size);
            w.s0 = root.localScale;
            root.localScale = Vector3.Scale(w.s0, new Vector3(0.2f, 0.2f, 7f));
            Vector3 p = root.position, f = root.forward;
            DotFx.Warp(p, f, w.size, col, time);   // v157 심 있는 빛줄기 + 고리 + 뒤로 흩어지는 줄기
            w.lamp = new GameObject("WarpLight").AddComponent<Light>();
            w.lamp.transform.SetParent(root, false);
            w.lamp.type = LightType.Point;
            w.lamp.color = Flash;
            w.lamp.range = w.size * 4f;
            w.lamp.intensity = 6f;
            w.lamp.shadows = LightShadows.None;
        }

        // v128 늘였다 줄이기 없이 도약 빛만 (정박 모함: 늘인 모양이 줄면서 뒤로 날아오는 것처럼 보였음 → 대신 실제로 앞으로 미끄러져 들어옴)
        public static void Burst(Vector3 p, Vector3 f, float size, Color col)
        {
            Sfx.Play("en.warpbig", 1f, 0.8f);
            DotFx.Warp(p, f, size, col, 0.9f);
            FxLight.Pulse(p, Flash, 6f, size * 4f, 1.2f);
        }

        void Update()
        {
            t += Time.deltaTime / time;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);   // 처음에 빨리 줄고 끝에서 천천히
            transform.localScale = Vector3.Scale(s0, new Vector3(Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(t * 2.5f)), Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(t * 2.5f)), Mathf.Lerp(7f, 1f, e)));
            if (lamp != null) lamp.intensity = 6f * Mathf.Clamp01(1f - t * 1.6f);
            if (t < 1f) return;
            transform.localScale = s0;
            foreach (Collider c in off) if (c != null) c.enabled = true;
            if (lamp != null) Destroy(lamp.gameObject);
            Destroy(this);
        }
    }

    // v050 데브리 등장: 0.6초에 걸쳐 작은 점에서 제 크기로 (멀리 전술 뷰에서 '띡' 생기는 게 덜 보이게)
    public class GrowIn : MonoBehaviour
    {
        private Vector3 s0;
        private float t;
        void Awake() { s0 = transform.localScale; transform.localScale = s0 * 0.05f; }
        void Update()
        {
            t += Time.deltaTime / 0.6f;
            transform.localScale = s0 * Mathf.Lerp(0.05f, 1f, 1f - (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t)));
            if (t >= 1f) { transform.localScale = s0; Destroy(this); }
        }
    }

    public static class ShardFx
    {
        public const float BigLong = 3.5f, BigMid = 2f, PlateThick = 0.28f, PlateMax = 7f, LongCut = 7f;   // v048 판 최대 9 → 7m · 7m 넘는 가는 조각(레일·용골·띠)도 판으로 잘라 냄

        public static void Shatter(Transform root, Vector3 baseVel, float size) => Plates(root, baseVel, root.position, 8, Mathf.Clamp(size * 0.5f, 1f, 3f));

        // budget = 판재 최대 장수 (넘으면 큰 조각은 부스러기만). wreckAge > 0 = 중간 조각이 이 나이에 불붙어 사라짐 (보스 함체)
        public static void Plates(Transform root, Vector3 baseVel, Vector3 center, int budget, float push = 3f, float wreckAge = 0f)
        {
            ShipFade.Solid(root);   // v052 반투명 중이어도 조각은 원래 재질로
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>(false);
            int n = 0, plates = 0;
            foreach (MeshRenderer r in rs)
            {
                if (r == null || n >= 140) continue;
                if (r.GetComponent<NoTint>() != null) { r.enabled = false; continue; }   // v157 분사 불꽃 같은 빛은 조각이 아님
                Transform t = r.transform;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                Vector3 sc = t.lossyScale;
                Vector3 ls = mesh != null ? Vector3.Scale(mesh.bounds.size, new Vector3(Mathf.Abs(sc.x), Mathf.Abs(sc.y), Mathf.Abs(sc.z))) : r.bounds.size;
                Vector3 wc = mesh != null ? t.TransformPoint(mesh.bounds.center) : r.bounds.center;
                Vector3 o = wc - center;
                o = o.sqrMagnitude > 1e-4f ? o.normalized : Random.onUnitSphere;
                float a = Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)), c = Mathf.Min(ls.x, Mathf.Min(ls.y, ls.z)), b = ls.x + ls.y + ls.z - a - c;
                n++;
                if ((a >= BigLong && b >= BigMid) || a > LongCut)
                {
                    Material m = MainMat(r, mesh);
                    if (m != null && plates < budget)
                    {
                        int k = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(a * b / 45f, a / 25f)), 1, 3);
                        for (int j = 0; j < k && plates < budget; j++, plates++) MakePlate(t, ls, m, wc, baseVel, o, push, wreckAge);
                    }
                    if (m != null) Chips(m, wc, ls, baseVel, o, 3);
                    r.enabled = false;
                    Object.Destroy(t.gameObject);
                    continue;
                }
                foreach (Collider col in t.GetComponents<Collider>()) Object.Destroy(col);
                foreach (Weakpoint wp in t.GetComponents<Weakpoint>()) Object.Destroy(wp);
                t.SetParent(null, true);
                var f = t.gameObject.AddComponent<WreckBurn>();   // v028 큰 조각은 물리 잔해(1분 → 해왕성으로 떨어지며 불탐), 작은 부스러기는 10초 안에 사라짐
                float big = Mathf.Max(1f, Mathf.Pow(Mathf.Abs(ls.x * ls.y * ls.z), 1f / 3f));
                f.velocity = baseVel * 0.8f + (o + Random.insideUnitSphere * 0.5f).normalized * (Random.Range(2f, 6f) * push / big);
                f.spin = Random.insideUnitSphere * (Random.Range(60f, 320f) / big);
                f.drag = 0.08f;
                if (wreckAge > 0f) f.maxAge = wreckAge * Random.Range(0.7f, 1.3f);
            }
        }

        // 하위 메시 중 삼각형이 가장 많은 재질 (판재 겉면)
        private static Material MainMat(Renderer r, Mesh mesh)
        {
            Material[] ms = r.sharedMaterials;
            if (ms == null || ms.Length == 0) return null;
            int best = 0;
            uint bn = 0;
            if (mesh != null)
                for (int s = 0; s < ms.Length && s < mesh.subMeshCount; s++)
                {
                    uint cnt = mesh.GetIndexCount(s);
                    if (cnt > bn && ms[s] != null) { bn = cnt; best = s; }
                }
            return ms[best];
        }

        // 판 한 장: 원래 조각의 넓은 두 변을 따라 (가장 짧은 변 = 두께), 크기 45~80% (9m까지), 조금 비틀어 돌며 바깥으로
        private static void MakePlate(Transform t, Vector3 ls, Material m, Vector3 wc, Vector3 baseVel, Vector3 o, float push, float wreckAge = 0f)
        {
            int thin = ls.x <= ls.y && ls.x <= ls.z ? 0 : ls.y <= ls.z ? 1 : 2;
            Vector3 s = new Vector3(Part(ls.x), Part(ls.y), Part(ls.z));
            s[thin] = PlateThick;
            var go = new GameObject("HullPlate");
            go.layer = GB.DebrisLayer;
            Vector3 jitter = Vector3.Scale(ls * 0.25f, Random.insideUnitSphere);
            go.transform.SetPositionAndRotation(wc + t.rotation * jitter, t.rotation * Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(-25f, 25f), Random.Range(-25f, 25f)));
            Mesh mesh = PlateMesh(s, ArtModel.TileOf(m));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            var wb = go.AddComponent<WreckBurn>();
            wb.velocity = baseVel * 0.8f + (o + Random.insideUnitSphere * 0.6f).normalized * Random.Range(1f, 2.6f) * push;
            wb.spin = Random.insideUnitSphere * Random.Range(10f, 40f);
            wb.drag = 0.06f;
            wb.ownMesh = mesh;
            if (wreckAge > 0f) wb.maxAge = wreckAge * Random.Range(1f, 1.6f);   // v051 판재도 수명 (대기 쪽이면 불타고, 아니면 작아져 사라짐)
            float area = s.x * s.y * s.z / PlateThick;
            wb.plateHp = WreckBurn.PlateBaseHp + area * WreckBurn.PlateHpPerM2;
        }

        private static float Part(float v) => Mathf.Clamp(v * Random.Range(0.45f, 0.8f), 0.6f, PlateMax);

        // 부스러기: 작은 상자 (10초 안에 작아지며 사라짐)
        public static void Chips(Material m, Vector3 wc, Vector3 ls, Vector3 baseVel, Vector3 o, int k)
        {
            for (int i = 0; i < k; i++)
            {
                float c = Random.Range(0.25f, 0.55f);
                GameObject g = GB.Prim(PrimitiveType.Cube, "Chip", null, wc + Vector3.Scale(ls * 0.4f, Random.insideUnitSphere), Vector3.one * c, m, Random.insideUnitSphere * 180f, false);
                g.layer = GB.DebrisLayer;
                var wb = g.AddComponent<WreckBurn>();
                wb.velocity = baseVel * 0.8f + (o + Random.insideUnitSphere).normalized * Random.Range(3f, 7f);
                wb.spin = Random.insideUnitSphere * Random.Range(120f, 360f);
            }
        }

        // 얇은 상자 메시: 면마다 박스 UV (미터 ÷ 재질 텍스처 한 장 크기) + 무작위 시작점 → 판마다 다른 무늬
        private static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        public static Mesh PlateMesh(Vector3 size, Vector2 tile)
        {
            var v = new Vector3[24];
            var nm = new Vector3[24];
            var uv = new Vector2[24];
            var tr = new int[36];
            Vector3 h = size * 0.5f;
            Vector2 off = new Vector2(Random.value, Random.value);
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = FaceN[f];
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, n);
                Vector3 w = Vector3.Cross(n, u);
                for (int k = 0; k < 4; k++)
                {
                    float su = k == 1 || k == 2 ? 1f : -1f, sw = k >= 2 ? 1f : -1f;
                    Vector3 p = Vector3.Scale(n + u * su + w * sw, h);
                    v[f * 4 + k] = p;
                    nm[f * 4 + k] = n;
                    uv[f * 4 + k] = new Vector2(Vector3.Dot(p, u) / Mathf.Max(0.1f, tile.x), Vector3.Dot(p, w) / Mathf.Max(0.1f, tile.y)) + off;
                }
                // 앞면 = 밖: (0,1,2)의 외적이 n 쪽이 되게 순서를 맞춤
                int b0 = f * 4;
                bool cw = Vector3.Dot(Vector3.Cross(v[b0 + 1] - v[b0], v[b0 + 2] - v[b0]), n) > 0f;
                if (cw) { tr[f * 6] = b0; tr[f * 6 + 1] = b0 + 1; tr[f * 6 + 2] = b0 + 2; tr[f * 6 + 3] = b0; tr[f * 6 + 4] = b0 + 2; tr[f * 6 + 5] = b0 + 3; }
                else { tr[f * 6] = b0; tr[f * 6 + 1] = b0 + 2; tr[f * 6 + 2] = b0 + 1; tr[f * 6 + 3] = b0; tr[f * 6 + 4] = b0 + 3; tr[f * 6 + 5] = b0 + 2; }
            }
            var mesh = new Mesh { name = "HullPlate", vertices = v, normals = nm, uv = uv, triangles = tr };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
