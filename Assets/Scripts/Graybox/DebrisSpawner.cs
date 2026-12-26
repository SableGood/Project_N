using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 데브리는 위쪽 반구(해왕성 반대편·수평)에서만 옴 — 궤도 데브리·트리톤 잔해가 행성 표면에서 올 리 없으니 아래는 안전 지대
    // v066 표준 스테이지 (통합 기획서): 정해진 대본대로 동서남북 4방향에서 습격 · 15초 전 방향 경고
    //   0:00 일반 데브리 2.4초 간격 → 12분에 1.4초 · 0:30 서 EN01×2+데브리 · 1:20 북 폭풍+EN01×3 · 2:15 남 EN02×2+EN01×2 · 3:15 동 EN03+폭풍
    //   4:15 동 EN04 / 서 EN01×4 · 5:30 북 EN05+EN01×3 · 6:45 북 덩어리 / 남 EN03·EN02×2 · 7:50 서 EN04×2 / 동 폭풍 8
    //   9:00 북 EN05 / 동 EN03×2 · 10:30 북·동·서 덩어리 폭풍 / 남 EN01×5 · 12:00 서 EN05 / 남 EN04×2 · 12:30~13:00 고요
    //   13:00 북 배틀크루저 (요격기 4~6) · 14:30 (보스가 살아 있으면) 동 측면 증원 EN01×3
    //   보스 격파 = 스테이지 클리어 → 무한 모드 계속 / 작전 종료 고르기
    // v125 전선 (사용자 12-23: 지루함 · 위기감·긴장감 부족 · 적이 어디서 오는지 확실히 알게):
    //   판 시작 4초에 적 모함(배틀크루저)이 한 방향(동서남북 중 하나)에 정박 — 무적 · 늘 보임 · 모든 적이 여기서 발진 (작은 것 = 함수 캐터펄트 · 큰 것 = 옆구리)
    //   습격은 그 방향에서만 (가운데·왼쪽·오른쪽 세 갈래) · 6:30에 모함이 옆 방향으로 옮김 (30초) · 13:00에 모함이 다가와 보스전 (그때 무적이 풀림)
    //   데브리는 습격에서 뺌 → 사방에서 하나씩 꾸준히 (5초 → 3.2초 간격 · 가끔 트리톤 덩어리)
    // v066 무한 모드: 트리톤 로슈 한계 연출(어두워짐 → 트리톤이 코앞으로 → 경고 → 섬광 → 걷힘) 뒤 트리톤 쪽에서 쏟아짐
    //   간격 0.9초에서 1분마다 -15% (최소 0.2초) · 덩어리 8% + 1분마다 5% · 크기 1.0 → 1.8배 (10분) · 동시 데브리 90개 넘으면 다음 것이 커지고 빨라짐
    //   궤도 감소 +0.15%/초 (+1분마다 0.02) · 2분부터 교란 드론·포격함 · 4분부터 4분마다 배틀크루저
    public partial class DebrisSpawner : MonoBehaviour   // v139 다른 작전 지역의 진행 = DebrisSpawner.Nodes
    {
        public Station station;
        public float spawnRadius = 130f;   // 전술 뷰를 멀리 빼도 갑자기 생기는 게 덜 보이게
        public const float StormWarn = 15f;   // v066 5 → 15초

        public enum Ev { Storm, Drones, Boarders, CryoDrones, CarrierStorm, Gunship, Battlecruiser, Move }   // v125 Move = 적 모함 이동 (전선이 바뀜)

        // 다음 이벤트 (이름은 예전 그대로 Storm…: HUD·보조 AI가 씀)
        public float StormAt => pending != null ? pending.At : float.MaxValue;
        public Vector3 StormDir => pending != null && pending.Dirs.Count > 0 ? DirVec(pending.Dirs[0]) : Vector3.forward;
        public bool StormWarning => pending != null && Time.time >= pending.At - WarnTime && Time.time < pending.At;
        public float WarnTime => Infinite ? StormWarn : Mathf.Max(5f, Def.Warn * ThreatLevel.Warn);   // v139 미란다 = 8초
        public Ev NextEvent => pending != null ? pending.Ev : Ev.Storm;
        public string EventName => pending != null ? pending.Label : "";   // v138 방향 없이
        public string EventLabel => pending != null ? $"[{DirText(pending.Dirs)}] {pending.Label}" : "";
        public bool EventIsEnemy => pending != null && pending.Ev != Ev.Storm;
        public float Elapsed => Time.time - t0;
        public float HpMul => EnemyDefs.HpMul(Elapsed) * ThreatLevel.Hp * Crew.Unit;   // v193 위협 단계 · v198 인원
        public float DmgMul => EnemyDefs.DmgMul(Elapsed) * ThreatLevel.Dmg;
        public List<int> WarnDirs => pending != null ? pending.Dirs : null;
        // v133 HUD: 다음 습격에 오는 적 (그림 코드 · 수) · 스테이지 막대의 웨이브 자리
        public struct Foe { public string Code; public int N; }
        public List<Foe> NextFoes => pending != null ? pending.Foes : null;
        public static int WaveCount => Waves.Length;
        public static float WaveAt(int i) => Waves[i].At;
        public static Ev WaveEv(int i) => Waves[i].Ev;

        // v066 스테이지 · 무한 모드
        public bool StageCleared { get; private set; }
        public bool AwaitChoice => StageCleared && !Infinite && Def.HasInfinite;   // v139 다른 지역은 고르지 않고 바로 귀환
        public bool Infinite { get; private set; }
        public float InfiniteTime => Infinite && Time.time >= rocheEnd ? Time.time - rocheEnd : 0f;
        // v070 로슈 한계 시네마틱(RocheCinematic) 동안은 시간이 멈춤 → 끝나면 1.5초 뒤부터 쏟아짐 · 트리톤은 코앞(무한 모드 자리)에 고정
        public bool RocheRunning => Infinite && Time.time < rocheEnd;
        public float TritonT => !Def.HasInfinite ? 0f : !Infinite ? Mathf.Clamp01(Elapsed / TritonApproach.FullTime) : 1f;
        public int StageWave => waveIx;
        public int StageWaves => Waves.Length;

        private class Pending { public float At; public Ev Ev; public string Label; public List<int> Dirs = new List<int>(); public System.Action Run; public List<Foe> Foes; }
        private struct Part { public int Dir, What, N; }
        private class Wave { public float At; public Ev Ev; public string Label; public Part[] Parts; }
        private const int DN = 0, DE = 1, DS = 2, DW = 3;
        // v125 Part.Dir = 갈래 (전선 방향 기준 0 가운데 · 1 왼쪽 · 2 오른쪽)
        private const int L0 = 0, LL = 1, LR = 2;
        private static readonly float[] LaneYaw = { 0f, -24f, 24f };
        private const int WStorm = 0, WChunk = 1, WDrone = 2, WBoarder = 3, WCryo = 4, WCarrier = 5, WGunship = 6, WBoss = 7, WMove = 8, WSwarm = 9;
        private static Part P(int lane, int what, int n) => new Part { Dir = lane, What = what, N = n };
        // v125 데브리 폭풍·덩어리 습격은 뺌 (데브리는 꾸준히 하나씩) · 적을 몰아서 크게
        // v128 사용자(12-24): 웨이브 사이가 너무 길고 작아 튜토리얼 같음 · 판이 늘어짐 → 보스 13:00 → 6:00 (질문 답 · 전체 약 7분) · 25초 간격 · 더 크게 · 모함 이동 3:00
        // v160 사용자(12-25): 적이 소수로 몰려옴 → 약한 적을 많이 · 군집 자폭정 추가
        private static readonly Wave[] Waves =
        {
            new Wave { At = 15f, Ev = Ev.Drones, Label = "군집 자폭정 ×12", Parts = new[] { P(L0, WSwarm, 12) } },
            new Wave { At = 36f, Ev = Ev.Boarders, Label = "교란 드론 ×6 + 외벽 침투병 ×2", Parts = new[] { P(LL, WDrone, 3), P(LR, WDrone, 3), P(L0, WBoarder, 2) } },
            new Wave { At = 58f, Ev = Ev.CryoDrones, Label = "냉각 제압정 + 군집 자폭정 ×14", Parts = new[] { P(L0, WCryo, 1), P(LL, WSwarm, 14) } },
            new Wave { At = 81f, Ev = Ev.CarrierStorm, Label = "강습 수송선 + 교란 드론 ×7", Parts = new[] { P(LR, WCarrier, 1), P(LL, WDrone, 4), P(L0, WDrone, 3) } },
            new Wave { At = 104f, Ev = Ev.Boarders, Label = "외벽 침투병 ×4 + 군집 자폭정 ×14", Parts = new[] { P(LL, WBoarder, 2), P(LR, WBoarder, 2), P(L0, WSwarm, 14) } },
            new Wave { At = 128f, Ev = Ev.Gunship, Label = "궤도 포격함 (엘리트) + 교란 드론 ×6", Parts = new[] { P(L0, WGunship, 1), P(LL, WDrone, 3), P(LR, WDrone, 3) } },
            new Wave { At = 153f, Ev = Ev.CryoDrones, Label = "냉각 제압정 ×2 + 군집 자폭정 ×16", Parts = new[] { P(LL, WCryo, 1), P(LR, WCryo, 1), P(L0, WSwarm, 16) } },
            new Wave { At = 180f, Ev = Ev.Move, Label = "적 모함 이동 (새 전선)", Parts = new[] { P(L0, WMove, 1) } },
            new Wave { At = 214f, Ev = Ev.Boarders, Label = "군집 자폭정 ×20 + 외벽 침투병 ×4", Parts = new[] { P(LL, WSwarm, 10), P(LR, WSwarm, 10), P(L0, WBoarder, 4) } },
            new Wave { At = 236f, Ev = Ev.CryoDrones, Label = "냉각 제압정 ×2 + 교란 드론 ×8", Parts = new[] { P(LL, WCryo, 1), P(LR, WCryo, 1), P(L0, WDrone, 8) } },
            new Wave { At = 258f, Ev = Ev.CarrierStorm, Label = "강습 수송선 ×2 + 군집 자폭정 ×16", Parts = new[] { P(LL, WCarrier, 1), P(LR, WCarrier, 1), P(L0, WSwarm, 16) } },
            new Wave { At = 280f, Ev = Ev.Gunship, Label = "궤도 포격함 + 냉각 제압정 ×2 + 교란 드론 ×6", Parts = new[] { P(L0, WGunship, 1), P(LL, WCryo, 1), P(LR, WCryo, 1), P(LR, WDrone, 6) } },
            new Wave { At = 302f, Ev = Ev.Drones, Label = "총공세 · 군집 ×24 + 드론 ×10 + 침투병 ×4 + 수송선 ×2", Parts = new[] { P(LL, WSwarm, 12), P(LR, WSwarm, 12), P(L0, WDrone, 10), P(L0, WBoarder, 4), P(LL, WCarrier, 1), P(LR, WCarrier, 1) } },
            new Wave { At = 328f, Ev = Ev.Gunship, Label = "궤도 포격함 + 군집 자폭정 ×14", Parts = new[] { P(L0, WGunship, 1), P(LL, WSwarm, 14) } },
            new Wave { At = 360f, Ev = Ev.Battlecruiser, Label = "적 모함 교전 (보스)", Parts = new[] { P(L0, WBoss, 1) } },
            new Wave { At = 425f, Ev = Ev.Drones, Label = "증원 · 군집 자폭정 ×14", Parts = new[] { P(L0, WSwarm, 14) } },
            new Wave { At = 465f, Ev = Ev.Drones, Label = "증원 · 교란 드론 ×6 + 외벽 침투병 ×2", Parts = new[] { P(LL, WDrone, 3), P(LR, WDrone, 3), P(L0, WBoarder, 2) } },
            new Wave { At = 505f, Ev = Ev.Drones, Label = "증원 · 군집 자폭정 ×18", Parts = new[] { P(LL, WSwarm, 9), P(LR, WSwarm, 9) } },
        };
        public const float StageBossAt = 360f, LullFrom = 345f;   // v128 13:00 → 6:00 · 보스 앞 고요 15초

        // v077 데브리가 작아 맞히기 어려웠음 → 보이는·맞히는 크기 두 배 (내구도·부딪혀 주는 피해는 그대로: Debris.Power)
        //  무한 모드는 개수 두 배 · 크기 또 두 배 · 가끔 거대 덩어리 (InfGiant초마다 · 보이는 크기 20~40m · 내구도 ×4)
        // v087 무한 모드: 정거장을 다 키우면 쉬워서 → 보이는·맞히는 크기 2 → 1.4배 (30% 작게) · 피해 +20% · 정거장이 안 보일 만큼 많아 동시 수 180 → 110
        public const float VisualMul = 2f, InfSizeMul = 1.0f, InfDamageMul = 1.2f, InfGiantMin = 25f, InfGiantMax = 45f, InfGiantFirst = 45f, InfGiantHp = 4f;
        public const int InfCountMul = 2, InfAliveCap = 55;
        private float t0, next, rocheEnd = -99f, nextInfEnemy, nextInfElite, nextInfBoss, nextGiant;
        private int waveIx, testId, bossCount, overflow, infCount;
        private bool bossSpawned;
        private Pending pending;
        private float bossHeld;   // v160 보스 교전을 미룬 초
        // 남은 적 (군집은 셋이 하나 · 제압정·수송선·포격함은 셋으로 셈)
        private static int Crowd()
        {
            int n = 0, sw = 0;
            foreach (Debris d in Debris.All)
                if (d is Enemy e && e.Alive && !(d is IBoss)) { if (d is EnemySwarm) sw++; else n += e.Def.Size >= 3f ? 3 : 1; }
            return n + sw / 3;
        }
        private EnemyBattlecruiser boss;
        public bool BossGone { get; private set; }        // v153 무너진 보스의 마지막 자리 (격파 연출)
        public Vector3 BossPos { get; private set; }
        public Quaternion BossRot { get; private set; } = Quaternion.identity;
        public bool BossUp => boss != null && boss.Alive;

        // ── v125 적 모함 (전선) ──
        public const float CarrierArrive = 4f, FrontMoveTime = 30f;
        private EnemyBattlecruiser carrier;
        private bool carrierCalled;
        private int moveTo = -1, flank = 1;
        private struct Sortie { public float At, Hp; public int What, Lane, Ix; public SwarmFlock F; }
        private readonly List<Sortie> sorties = new List<Sortie>();
        private LineRenderer lane;
        public EnemyBattlecruiser Carrier => carrier;
        public bool CarrierParked => carrier != null && carrier.Alive && carrier.Parked;
        public bool CarrierIncoming => carrier != null && carrier.Alive && carrier.Incoming;   // v152 정박을 풀고 다가오는 중 (아직 무적)
        public bool CarrierShown => CarrierParked || CarrierIncoming;   // 화면 표시용
        private bool bossTold = true;
        public bool FrontMoving => CarrierParked && carrier.Moving;
        public int FrontDir { get; private set; }
        public int MoveTo => moveTo;
        public bool Launching => sorties.Count > 0 || netLaunch;
        // HUD: 모함 밑 한 줄 (발진 예고 · 다음 발진 · 이동 중)
        public string CarrierLine
        {
            get
            {
                if (CarrierIncoming) return "교전 접근 · 무적";
                if (!CarrierParked) return "";
                if (FrontMoving) return $"전선 이동 중 → {DirNames[Mathf.Clamp(FrontDir, 0, 3)]}";
                if (sorties.Count > 0) return "발진 중";
                if (pending == null) return "";
                float left = Mathf.Max(0f, pending.At - Time.time);
                if (pending.Ev == Ev.Move) return StormWarning ? $"이동 예고 {left:0}초" : $"다음: 이동 {Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}";
                if (pending.Ev == Ev.Battlecruiser) return StormWarning ? $"교전 예고 {left:0}초" : $"교전까지 {Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}";
                return StormWarning ? $"발진 예고 {left:0}초" : $"다음 발진 {Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}";
            }
        }

        void Start()
        {
            t0 = Time.time;
            next = Time.time + 3f;
            FrontDir = Random.Range(0, 4);
            nextCluster = Time.time + 45f;   // v128
            Now = this;
            NetWorld.Enter(station, this);   // v182
            if (!GameFlow.InMenu && GameFlow.TestCraft == null && station != null) station.AddHe3(ShipUps.Val("SUPPLY"));   // v146 모함 강화: 보급 창고
            if (!Def.HasInfinite) { StartNode(); return; }   // v139
            QueueWave();
        }

        // 전선 방향(수평) 기준 갈래 방향 (위쪽으로 조금)
        private Vector3 LaneDir(int laneIx)
        {
            Vector3 f = DirVec(FrontDir);
            f.y = 0f;
            f = Quaternion.AngleAxis(LaneYaw[Mathf.Clamp(laneIx, 0, 2)], Vector3.up) * f.normalized;
            return (f + Vector3.up * 0.3f + Random.insideUnitSphere * 0.05f).normalized;
        }

        private void CallCarrier()
        {
            carrierCalled = true;
            Vector3 c = station.transform.position, pos = EnemyBattlecruiser.ParkPos(c, FrontDir * 90f);
            Vector3 face = Quaternion.AngleAxis(EnemyBattlecruiser.ParkYaw, Vector3.up) * new Vector3(c.x - pos.x, 0f, c.z - pos.z).normalized;
            // v128 도약 빛과 함께 정박 자리 뒤(기수 반대쪽) 420m에 나타나 앞으로 미끄러져 들어옴 (예전 늘인 모양이 줄며 뒤로 오는 것처럼 보였음)
            Vector3 at = pos - face * EnemyBattlecruiser.ArriveBack;
            carrier = Enemy.Spawn<EnemyBattlecruiser>(EnemyDefs.Battlecruiser, station, at, Quaternion.LookRotation(face, Vector3.up), 1f, 1f, false);
            WarpIn.Burst(at, face, EnemyDefs.Battlecruiser.Size * EnemyBattlecruiser.Scale, EnemyDefs.Battlecruiser.Color);
            carrier.Park(FrontDir * 90f, true);
            Comms.Say($"적 모함 출현 — {DirNames[FrontDir]}쪽. 적은 모두 저기서 나옵니다.", CommsKind.Alert, 8f);
            Alerts.Push($"적 모함 정박 · {DirNames[FrontDir]}쪽 (무적)", new Color(1f, 0.45f, 0.5f));
            Sfx.Play("alarm", 0.9f, 0.75f);
        }

        private void StartMove()
        {
            if (!CarrierParked) return;
            int to = moveTo >= 0 ? moveTo : (FrontDir + (Random.value < 0.5f ? 1 : 3)) % 4;
            carrier.MoveFront(to * 90f, FrontMoveTime);
            FrontDir = to;
            moveTo = -1;
            Comms.Say($"적 모함이 {DirNames[to]}쪽으로 옮깁니다.", CommsKind.Alert, 8f);
        }

        private void EngageCarrier()
        {
            bossSpawned = true;
            if (CarrierParked)
            {
                using (Crew.With(Crew.Boss)) carrier.Engage(HpMul, DmgMul, Mathf.Min(9, Crew.Count(Random.Range(4, 7))));
                boss = carrier;
                Comms.Say("적 모함이 정박을 풀고 다가옵니다. 가까이 오면 장갑이 열립니다.", CommsKind.Alert, 7f);
                Alerts.Push("적 모함 접근 중 · 아직 무적", new Color(1f, 0.45f, 0.5f));
                Sfx.Play("alarm", 1f, 0.7f);
                bossTold = false;
            }
            else SpawnBoss(LaneDir(L0));   // 모함이 없으면 예전처럼 날아 들어옴
        }

        // 발진 한 기: 작은 것 = 함수 캐터펄트에서 빠르게 · 큰 것 = 옆구리에서 떨어져 나옴 → 그 갈래 진입점(정거장에서 spawnRadius)으로
        private void Sortie1(Sortie o)
        {
            Vector3 c = station.transform.position, ld = LaneDir(o.Lane), entry = c + ld * spawnRadius;
            EnemyBattlecruiser cv = carrier != null && carrier.Alive ? carrier : null;
            if (cv == null)
            {
                switch (o.What)
                {
                    case WDrone: Drones(ld, 1); break;
                    case WBoarder: Group<EnemyBoarder>(EnemyDefs.Boarder, ld, 1, 0f); break;
                    case WCryo: Group<EnemyCryo>(EnemyDefs.Cryo, ld, 1, 0f); break;
                    case WCarrier: Group<EnemyCarrier>(EnemyDefs.Carrier, ld, 1, 0f); break;
                    case WGunship: Group<EnemyGunship>(EnemyDefs.Gunship, ld, 1, 0f); break;
                    case WSwarm: SwarmOne(c + ld * spawnRadius, Quaternion.LookRotation(-ld), o.F, o.Ix); break;
                }
                return;
            }
            bool big = o.What == WCryo || o.What == WCarrier || o.What == WGunship;
            Vector3 fwd = cv.transform.forward, at, v0;
            if (!cv.Parked) entry = Vector3.Lerp(cv.transform.position, c, 0.35f);   // 교전 중(85m 선회) = 모함 앞에서 바로 정거장 쪽으로
            if (big)
            {
                flank = -flank;
                at = cv.FlankPoint(flank);
                v0 = fwd * 30f + cv.transform.right * flank * 4f;   // v128 모함이 500m라 16 → 30
            }
            else
            {
                at = cv.BowPoint + Random.insideUnitSphere * 1.2f;
                v0 = fwd * 85f;   // v128 48 → 85
                cv.MarkLaunch();
                PixelFx.Play(PixelFx.Puff, at, Vector3.zero, 0.1f, null, 1f, 0.6f, new Color(0.85f, 0.88f, 0.92f), fwd * 6f);
            }
            Quaternion rot = Quaternion.LookRotation(v0.normalized, Vector3.up);
            Enemy e;
            switch (o.What)
            {
                case WSwarm: e = SwarmOne(at + Random.insideUnitSphere * 2.5f, rot, o.F, o.Ix); if (e == null) return; break;
                case WBoarder: e = Enemy.Spawn<EnemyBoarder>(EnemyDefs.Boarder, station, at, rot, HpMul, DmgMul, false); break;
                case WCryo: e = Enemy.Spawn<EnemyCryo>(EnemyDefs.Cryo, station, at, rot, HpMul, DmgMul, true); break;
                case WCarrier: e = Enemy.Spawn<EnemyCarrier>(EnemyDefs.Carrier, station, at, rot, HpMul, DmgMul, true); break;
                case WGunship: e = Enemy.Spawn<EnemyGunship>(EnemyDefs.Gunship, station, at, rot, HpMul, DmgMul, true); break;
                default: e = Enemy.Spawn<EnemyDrone>(EnemyDefs.Drone, station, at, rot, HpMul, DmgMul, false); break;
            }
            float d = Vector3.Distance(at, entry);
            e.Launch(v0, entry, 2f * d / (v0.magnitude + e.Def.Speed));
        }

        // 습격 줄 (보이는 길): 모함 함수 → 가운데 갈래 진입점 → 정거장 가장자리 · 예고 중 깜빡 · 발진 중 진하게 · 평소 흐리게 · 이동 중·무한 모드엔 끔
        private void LaneLine()
        {
            bool on = CarrierParked && !FrontMoving && !carrier.Arriving && !Infinite && !StageCleared && (StormWarning || Launching);   // v128 예고·발진 때만 (사용자: 붉은색을 계속 보면 눈이 아픔)
            if (!on) { if (lane != null) lane.enabled = false; return; }
            if (lane == null)
            {
                var go = new GameObject("FrontLane");
                go.transform.SetParent(transform, false);
                lane = go.AddComponent<LineRenderer>();
                lane.useWorldSpace = true;
                lane.positionCount = 3;
                lane.startWidth = 2f;
                lane.endWidth = 0.9f;
                BeamTex.Apply(lane, BeamTex.Style.Soft, new Color(1f, 0.55f, 0.4f, 0.4f));
                lane.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lane.receiveShadows = false;
            }
            Vector3 c = station.transform.position;
            Vector3 f = DirVec(FrontDir);
            lane.SetPosition(0, carrier.BowPoint);
            lane.SetPosition(1, c + f * spawnRadius);
            lane.SetPosition(2, c + f * (station.Extent + 6f));
            float now = Time.time;
            float a = StormWarning ? 0.3f + 0.25f * (0.5f + 0.5f * Mathf.Sin(now * 5f)) : 0.4f;   // v128 깜빡임 대신 부드럽게 · 덜 진하게
            Color col = new Color(1f, 0.6f, 0.42f, a);   // v128 형광 분홍 → 차분한 주황빛
            lane.startColor = lane.endColor = col;
            lane.enabled = true;
        }

        public static string Label(Ev e)
        {
            switch (e)
            {
                case Ev.Drones: return "교란 드론 편대";
                case Ev.Boarders: return "외벽 침투병";
                case Ev.CryoDrones: return "냉각 제압정 + 드론";
                case Ev.CarrierStorm: return "강습 수송선 + 데브리";
                case Ev.Gunship: return "궤도 포격함 (엘리트)";
                case Ev.Battlecruiser: return "배틀크루저 (보스)";
                case Ev.Move: return "적 모함 이동";
                default: return "데브리 폭풍";
            }
        }

        // ── 방향: 0 북(+z) · 1 동(+x) · 2 남(-z) · 3 서(-x), 수평에서 조금 위 ──
        public static readonly string[] DirNames = { "북", "동", "남", "서" };
        public static Vector3 DirVec(int d)
        {
            Vector3 f = d == 0 ? Vector3.forward : d == 1 ? Vector3.right : d == 2 ? Vector3.back : Vector3.left;
            return (f + Vector3.up * 0.3f).normalized;
        }
        public static string DirText(List<int> dirs)
        {
            if (dirs == null || dirs.Count == 0) return "트리톤";
            var s = new List<string>();
            foreach (int d in dirs) if (d >= 0 && d < 4 && !s.Contains(DirNames[d])) s.Add(DirNames[d]);
            if (dirs.Contains(-1)) s.Add("트리톤");
            return string.Join("·", s);
        }
        private Vector3 Jitter(Vector3 d, float j) => SkyDir((d + Random.insideUnitSphere * j).normalized);
        private Vector3 PartDir(int d) => d < 0 ? TritonDir() : Jitter(DirVec(d), 0.12f);

        // 트리톤 쪽 (무한 모드 출현 방향, 위쪽 반구)
        private static Vector3 TritonDir() => SkyDir((TritonApproach.WorldDir + Random.insideUnitSphere * 0.35f).normalized);

        // 대본의 다음 습격을 대기열에
        private void QueueWave()
        {
            pending = null;
            while (waveIx < Waves.Length)
            {
                Wave w = Waves[waveIx];
                if (w.Ev == Ev.Drones && w.At > StageBossAt && !bossSpawned) break;
                if (w.At > StageBossAt && !BossUp) { waveIx++; continue; }   // 보스를 이미 잡았으면 증원은 건너뜀
                var p = new Pending { At = t0 + w.At, Ev = w.Ev, Label = w.Label };
                // v125 방향 = 전선 (모함 자리) · 이동이면 옮겨 갈 쪽을 미리 정해 예고에 보임
                if (w.Ev == Ev.Move) { moveTo = (FrontDir + (Random.value < 0.5f ? 1 : 3)) % 4; p.Dirs.Add(moveTo); p.Label = "적 모함 이동 (새 전선)"; }
                else p.Dirs.Add(FrontDir);
                Wave w2 = w;
                p.Run = () => RunWave(w2);
                p.Foes = FoesOf(w);
                pending = p;
                return;
            }
        }

        // v133 웨이브 구성 → 적 코드별 수 (큰 적 먼저)
        private static List<Foe> FoesOf(Wave w)
        {
            var list = new List<Foe>();
            int[] order = { WBoss, WGunship, WCarrier, WCryo, WBoarder, WDrone, WSwarm };
            string[] code = { "EN06", "EN05", "EN04", "EN03", "EN02", "EN01", "EN10" };
            for (int i = 0; i < order.Length; i++)
            {
                int n = 0;
                foreach (Part p in w.Parts) if (p.What % 100 == order[i]) n += Crew.Count(ThreatLevel.Count(p.N, Big(p.What % 100)), Big(p.What % 100));   // v148 100을 더한 것 = 모함을 노리는 적
                if (n > 0) list.Add(new Foe { Code = code[i], N = n });
            }
            return list;
        }

        // v125 습격 = 모함에서 발진 대기열로 (작은 것 0.35초 · 큰 것 1.6초 간격) · 이동 · 교전
        private static bool Big(int what) => what == WCryo || what == WCarrier || what == WGunship || what == WBoss;
        private void RunWave(Wave w)
        {
            float at = Time.time;
            foreach (Part pt in w.Parts)
            {
                switch (pt.What)
                {
                    case WMove: StartMove(); continue;
                    case WBoss: EngageCarrier(); continue;
                    case WStorm: Storm(LaneDir(pt.Dir), pt.N); continue;
                    case WChunk: for (int i = 0; i < pt.N; i++) Spawn(Jitter(LaneDir(pt.Dir), 0.25f), true, Random.Range(0f, 15f)); continue;
                }
                bool big = Big(pt.What);
                int count = Crew.Count(ThreatLevel.Count(pt.N, big), big, out float hp);   // v193 · v198
                SwarmFlock f = pt.What == WSwarm ? new SwarmFlock { Count = count } : null;
                for (int i = 0; i < count; i++)
                {
                    sorties.Add(new Sortie { At = at, What = pt.What, Lane = pt.Dir, Ix = i, F = f, Hp = hp });
                    at += (big ? 1.6f : f != null ? 0.12f : 0.35f) / (big ? 1f : Crew.More);   // v160 군집은 줄줄이 쏟아져 나옴
                }
            }
        }

        void Update()
        {
            if (station == null || station.Dead) return;
            if (NetWorld.Guest) { NetFrame(); return; }   // v182 손님: 습격은 방장이 돌림
            if (Hold()) return;
            using (NetWorld.Tell()) Step();   // 이 안의 교신·알림·소리는 손님에게도
        }

        private bool wreckCame, threatTold;
        public static string SideText(Vector3 d) => DirNames[DirIndex(Vector3.ProjectOnPlane(d, Vector3.up).normalized)];   // 방향 → 동·서·남·북
        private void Step()
        {
            float now = Time.time, t = Elapsed;
            if (!threatTold && t > 1f) { threatTold = true; if (ThreatLevel.Now > 0) Alerts.Push($"위협 {ThreatLevel.Now}단계 · {ThreatLevel.Name[ThreatLevel.Now]}", new Color(1f, 0.6f, 0.42f), 6f); if (Crew.N > 1) Alerts.Push($"{Crew.N}명 · 적의 양 ×{Crew.Amount:0.#}", new Color(0.7f, 0.9f, 1f), 6f); }   // v193 · v198
            if (Infinite) { LaneLine(); UpdateInfinite(now); return; }
            if (!wreckCame && Def.WreckAt > 0f && t >= Def.WreckAt && !StageCleared) { wreckCame = true; Salvage.Begin(station, Flat(FrontDir)); }   // v189
            if (!Def.HasInfinite) { UpdateNode(now, t); return; }   // v139
            if (!carrierCalled && t >= CarrierArrive) CallCarrier();   // v125
            for (int i = sorties.Count - 1; i >= 0; i--)
            {
                if (sorties[i].At > now) continue;
                Sortie o = sorties[i];
                sorties.RemoveAt(i);
                using (Crew.With(o.Hp)) Sortie1(o);
            }
            if (carrier != null) carrier.LaunchCue = CarrierParked && StormWarning && pending.Ev != Ev.Move && pending.Ev != Ev.Battlecruiser && pending.At - now < 6f;   // 6초 전부터 유도등 깜빡
            LaneLine();
            if (StageCleared) return;   // 고르는 중엔 고요
            if (BossUp) { BossGone = true; BossPos = boss.transform.position; BossRot = boss.transform.rotation; }   // v153
            if (!bossTold && BossUp && !boss.Incoming)   // v152
            {
                bossTold = true;
                Comms.Say("적 모함이 사거리에 들어왔습니다. 이제 공격이 통합니다.", CommsKind.Alert, 7f);
                Alerts.Push("적 모함 교전 시작", new Color(1f, 0.45f, 0.5f));
                Sfx.Play("alarm", 0.9f, 0.9f);
            }
            if (bossSpawned && !BossUp && !ReferenceEquals(boss, null) && !boss.Downed)   // v152 격파가 아닌데 없어졌으면 다시 부름 (그냥 끝나 버리지 않게)
            {
                Debug.LogWarning("[DebrisSpawner] 보스가 격파되지 않고 사라짐 → 다시 부름");
                SpawnBoss(DirVec(FrontDir));
            }
            if (bossSpawned && !BossUp)   // v067 격파되면 같은 프레임에 Destroy돼서 boss == null (예전 조건은 영영 참이 안 됨)
            {
                StageCleared = true;
                NodeStars.Mark(station, Elapsed);   // v181
                pending = null;
                Comms.Say("적 모함 격파. 계속 버틸지 정하십시오.", CommsKind.Info, 8f);
                Sfx.Play("st.upgrade");
                return;
            }
            if (now >= next)
            {
                bool lull = t >= LullFrom && t < StageBossAt;
                // v125 데브리는 하나씩 꾸준히 (예전 2.4 → 1.4초 · 습격 폭풍) · 가끔 덩어리
                float iv = BossUp ? EnemyDefs.BossDebrisInterval * 1.6f : lull ? 5f : Mathf.Lerp(4.5f, 3f, Mathf.Clamp01(t / StageBossAt));
                next = now + iv * Random.Range(0.7f, 1.3f) / (ThreatLevel.More * Crew.More);
                SpawnStage(SkyDir(Random.onUnitSphere), Random.value < Mathf.Lerp(0.05f, 0.1f, Mathf.Clamp01(t / StageBossAt)));
            }
            // v128 데브리 묶음: 전선이 아닌 쪽(무작위)에서 가끔 3~5개가 몰려옴 (사용자: 데브리는 여러 곳에서 와도 좋음 · 날아오는지 잘 모름)
            if (!lull2(t) && now >= nextCluster)
            {
                nextCluster = now + Random.Range(28f, 42f);
                Vector3 f = DirVec(FrontDir); f.y = 0f;
                Vector3 cd = Quaternion.AngleAxis(Random.Range(70f, 290f), Vector3.up) * f.normalized;
                cd = SkyDir((cd + Vector3.up * Random.Range(0.1f, 0.6f)).normalized);
                int n = Crew.Count(Random.Range(3, 6));
                for (int i = 0; i < n; i++) SpawnStage(Jitter(cd, 0.18f), i == 0 && Random.value < 0.35f, Random.Range(0f, 18f));
            }
            // v160 앞 습격이 아직 많이 남아 있으면 보스 교전을 미룸 (최대 35초 · 예고가 시작되기 전에만) — 사용자 12-25: 이전 적이 남은 채 배틀크루저가 난입해 가장 위험했음
            if (pending != null && pending.Ev == Ev.Battlecruiser && bossHeld < 35f && pending.At - now < StormWarn + 0.5f && pending.At - now > StormWarn - 0.5f && Crowd() > 6)
            {
                pending.At += 5f;
                if (bossHeld <= 0f) Comms.Say("적 모함이 아직 움직이지 않습니다. 남은 적부터 정리하십시오.", CommsKind.Info, 6f);
                bossHeld += 5f;
            }
            if (pending != null && now >= pending.At)
            {
                pending.Run();
                waveIx++;
                QueueWave();
            }
        }

        // ── v066 무한 모드 ──
        // v068 시험용 F8: 스테이지를 건너뛰고 로슈 한계 연출 + 무한 모드 바로 시작 (이미 무한 모드면 false)
        public bool TestInfinite()
        {
            if (Infinite || !Def.HasInfinite) return false;
            StageCleared = true;
            ContinueInfinite();
            return true;
        }
        public void ContinueInfinite()
        {
            if (!StageCleared || Infinite) return;
            NetWorld.SendInfinite();   // v185
            Infinite = true;
            rocheEnd = float.MaxValue;   // 시네마틱이 끝날 때 정함
            pending = null;
            sorties.Clear();
            if (CarrierParked) { Destroy(carrier.gameObject); carrier = null; }   // v125 시험(F8)으로 건너뛰면 정박한 모함이 남음 → 치움
            RocheCinematic.Play(station, () =>
            {
                rocheEnd = Time.time + 1.5f;
                nextGiant = rocheEnd + InfGiantFirst;
                nextInfEnemy = rocheEnd + 120f;
                nextInfElite = rocheEnd + 150f;
                nextInfBoss = rocheEnd + 240f;
                Comms.Say("경고: 트리톤이 로슈 한계를 넘었습니다. 위성 붕괴 — 파편이 쏟아집니다.", CommsKind.Alert, 7f);
                Sfx.Play("alarm", 1f, 0.8f);
            });
        }

        private void UpdateInfinite(float now)
        {
            if (now < rocheEnd) return;
            float ti = now - rocheEnd, mins = ti / 60f;
            station.ExtraDecay = 0.15f + 0.02f * mins;
            float many = Mathf.Min(1.6f, Crew.More), tough = Crew.Amount / many / Crew.Hp;   // v198 무한 모드는 이미 개수가 많음 → 1.6배까지만 늘리고 나머지는 체력
            if (now >= next)
            {
                // v069 더 가파르게: 간격 0.9초에서 1분마다 -15% (최소 0.15) · 3분마다 한 번에 하나씩 더 · 내구도 +25%/분 · 크기 1 → 2배 (8분) · 속도 +8%/분 (최대 2.2배)
                next = now + Mathf.Max(0.15f, 0.9f * Mathf.Pow(0.85f, mins)) * Random.Range(0.8f, 1.2f) / many;
                int alive = 0;
                foreach (Debris d in Debris.All) if (d != null && d.Kind == TargetKind.Debris) alive++;
                int burst = (1 + Mathf.FloorToInt(mins / 3f)) * InfCountMul;   // v077 개수 두 배
                for (int b = 0; b < burst; b++)
                {
                    if (alive >= InfAliveCap * InfCountMul * many) { overflow = Mathf.Min(overflow + 1, 30); break; }
                    float grow = Mathf.Lerp(1f, 1.6f, Mathf.Clamp01(ti / 480f)) * (1f + 0.04f * overflow);   // v128 2 → 1.6배 · 보이는 크기 ×1.4 → ×1 (사용자: 무한 모드에서 구분이 너무 힘듦)
                    float fast = Mathf.Min(2.2f, 1f + 0.08f * mins) * (1f + 0.03f * overflow);
                    bool chunk = Random.value < Mathf.Min(0.6f, 0.08f + 0.05f * mins);
                    Debris nd = SpawnAt(station.transform.position + TritonDir() * (spawnRadius + Random.Range(0f, 20f)), chunk, -1f, grow, fast, VisualMul * InfSizeMul);
                    if (nd != null) { nd.Toughen((1f + 0.25f * mins) * tough); nd.DamageMul = InfDamageMul; }
                    alive++;
                    overflow = Mathf.Max(0, overflow - 1);
                }
            }
            // v077 거대 덩어리: 느리고 아주 단단함
            if (now >= nextGiant)
            {
                nextGiant = now + Random.Range(InfGiantMin, InfGiantMax);
                float grow = Mathf.Lerp(1f, 1.5f, Mathf.Clamp01(ti / 480f));
                Debris g = SpawnAt(station.transform.position + TritonDir() * (spawnRadius + 30f), true, Random.Range(5f, 6.5f) * grow, 1f, Random.Range(0.45f, 0.65f) * Mathf.Min(2.2f, 1f + 0.08f * mins), VisualMul * 1.25f);   // v128 거대 덩어리는 조금 크게 남김
                if (g != null)
                {
                    g.Toughen((1f + 0.25f * mins) * InfGiantHp * Crew.Boss / Crew.Hp);
                    g.DamageMul = InfDamageMul;
                    Alerts.Push("거대 트리톤 덩어리 접근", new Color(1f, 0.6f, 0.4f));
                }
            }
            if (pending != null && now >= pending.At) { System.Action r = pending.Run; pending = null; r(); }
            if (pending != null) return;
            // 다음 적 (15초 전 경고)
            float soonest = Mathf.Min(nextInfEnemy, Mathf.Min(nextInfElite, nextInfBoss));
            if (soonest - StormWarn > now) return;
            var p = new Pending { At = Mathf.Max(soonest, now + 3f) };
            p.Dirs.Add(-1);
            int n = Mathf.Min(8, 3 + Mathf.FloorToInt(ti / 120f));
            if (soonest == nextInfBoss && !BossUp)
            {
                p.Ev = Ev.Battlecruiser; p.Label = "배틀크루저 (보스)";
                p.Run = () => SpawnBoss(TritonDir());
                nextInfBoss += 240f;
            }
            else if (soonest == nextInfElite)
            {
                p.Ev = Ev.Gunship; p.Label = "궤도 포격함 + 교란 드론";
                p.Run = () => { int gs = Crew.Count(1, true, out float gh); using (Crew.With(gh)) Group<EnemyGunship>(EnemyDefs.Gunship, TritonDir(), gs, 26f); Drones(TritonDir(), Crew.Count(3)); };
                nextInfElite += 90f;
            }
            else
            {
                if (soonest == nextInfBoss) nextInfBoss += 240f;   // 보스가 아직 있으면 미룸
                p.Ev = Ev.Drones;
                if (infCount % 2 == 1) { int m = Crew.Count(Mathf.Min(26, 12 + Mathf.FloorToInt(ti / 40f))); p.Label = $"군집 자폭정 ×{m}"; p.Run = () => Swarm(TritonDir(), m); }   // v160 번갈아
                else { n = Crew.Count(n); p.Label = $"교란 드론 ×{n}"; p.Run = () => Drones(TritonDir(), n); }
                nextInfEnemy += Mathf.Max(12f, 30f - 2f * ti / 60f);   // v069 점점 자주
            }
            infCount++;
            pending = p;
        }

        // v042 배틀크루저 · v046 수평 230m 밖, 정거장보다 32m 위에서 갑판을 위로 하고 정거장 쪽을 보며 (전술 뷰 화면 끝에서 날아 들어옴)
        private void SpawnBoss(Vector3 dir)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 1e-4f) flat = Random.onUnitSphere;
            flat.y = 0f;
            flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
            Vector3 c = station.transform.position, pos = c + flat * EnemyDefs.BossSpawnDist + Vector3.up * EnemyDefs.BossAlt;
            bossCount++;
            using (Crew.With(Crew.Boss)) boss = Enemy.Spawn<EnemyBattlecruiser>(EnemyDefs.Battlecruiser, station, pos, Quaternion.LookRotation(-flat, Vector3.up), HpMul, DmgMul);   // v198
            boss.MaxFighters = Mathf.Min(9, Crew.Count(Random.Range(4, 7)));   // v066 요격기 4~6
        }

        // 다음 보스까지 남은 초 (보스가 있거나 없으면 -1) — HUD·보조 AI
        public float BossIn => BossUp || !Def.HasInfinite ? -1f : !Infinite ? (bossSpawned ? -1f : t0 + StageBossAt + bossHeld - Time.time) : nextInfBoss - Time.time;

        private void Storm(Vector3 dir, int n)
        {
            for (int i = 0; i < n; i++) Spawn(SkyDir((dir + Random.insideUnitSphere * 0.3f).normalized), false, Random.Range(0f, 15f));
        }

        // v160 군집: 한 무리 (모함이 없는 곳 · 무한 모드 · 시험) · 이미 너무 많으면 더 안 나옴
        private EnemySwarm SwarmOne(Vector3 at, Quaternion rot, SwarmFlock f, int i)
        {
            if (SwarmFlock.Alive >= SwarmFlock.MaxAlive * Crew.More) return null;
            EnemySwarm e = Enemy.Spawn<EnemySwarm>(EnemyDefs.Swarm, station, at, rot, HpMul, DmgMul, false);
            e.Join(f ?? new SwarmFlock(), i);
            return e;
        }
        private void Swarm(Vector3 dir, int n)
        {
            var f = new SwarmFlock { Count = n };
            Vector3 c = station.transform.position + dir * spawnRadius;
            Quaternion rot = Quaternion.LookRotation(-dir, Mathf.Abs(dir.y) > 0.97f ? Vector3.forward : Vector3.up);
            DotFx.Warp(c, -dir, 9f, EnemyDefs.Swarm.Color, 0.8f);   // 빛 하나로 무리째 도약
            Sfx.At("en.warp", c);
            for (int i = 0; i < n; i++)
            {
                EnemySwarm e = SwarmOne(c + Random.insideUnitSphere * f.Radius, rot, f, i);
                if (e == null) return;
                e.gameObject.AddComponent<GrowIn>();
            }
        }

        private void Drones(Vector3 dir, int n) => Group<EnemyDrone>(EnemyDefs.Drone, dir, n, 4f);

        // 한 방향에서 n기 (spread m 간격으로 흩어서)
        private void Group<T>(EnemyDef def, Vector3 dir, int n, float spread) where T : Enemy
        {
            Vector3 c = station.transform.position;
            Vector3 basePos = c + dir * spawnRadius;
            Quaternion facing = Quaternion.LookRotation(-dir, Mathf.Abs(dir.y) > 0.97f ? Vector3.forward : Vector3.up);
            for (int i = 0; i < n; i++)
            {
                Vector3 pos = basePos + (n > 1 ? Random.insideUnitSphere * spread * Mathf.Sqrt(n) : Vector3.zero);
                Enemy.Spawn<T>(def, station, pos, facing, HpMul, DmgMul);
            }
        }

        // ── 시험용 (F3·F4, GrayboxHUD) ──
        // v106 테스트 비행: 시간 배율을 처음(1배)으로 (꺼 둔 채라 Start가 안 돌아 t0이 0이었음)
        public void ResetClock() { t0 = Time.time; }

        public void TestNextEvent() { if (pending != null) pending.At = Mathf.Min(pending.At, Time.time + 5f); }

        public string TestSpawn()
        {
            Vector3 dir = SkyDir(Random.onUnitSphere);
            EnemyDef def = EnemyDefs.All[testId % EnemyDefs.All.Length];
            testId++;
            switch (def.Id)
            {
                case 1: Drones(dir, 3); break;
                case 2: Group<EnemyBoarder>(def, dir, 1, 0f); break;
                case 3: Group<EnemyCryo>(def, dir, 1, 0f); break;
                case 4: Group<EnemyCarrier>(def, dir, 1, 0f); break;
                case 6: SpawnBoss(dir); break;
                case 11: Swarm(dir, 14); break;
                default: Group<EnemyGunship>(def, dir, 1, 0f); break;
            }
            return $"{def.Code} {def.Name}{(def.Id == 1 ? " ×3" : def.Id == 11 ? " ×14" : "")}";
        }

        // ── v025 시험 창 (F1, GrayboxHUD): 유닛·데브리를 골라 소환. near면 at 자리(플레이어 앞)에, 아니면 하늘 쪽 멀리(평소 출현 거리) ──
        public string TestEnemy(EnemyDef def, int n, bool near, Vector3 at)
        {
            Vector3 c = station.transform.position;
            Vector3 basePos = near ? at : c + SkyDir(Random.onUnitSphere) * spawnRadius;
            Vector3 dir = (c - basePos).sqrMagnitude > 1e-4f ? (c - basePos).normalized : Vector3.forward;
            Quaternion facing = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.97f ? Vector3.forward : Vector3.up);
            if (def.Id == 11) { var f = new SwarmFlock { Count = n }; for (int i = 0; i < n; i++) SwarmOne(basePos + Random.insideUnitSphere * f.Radius, facing, f, i); return $"{def.Code} {def.Name} ×{n}"; }   // v160
            for (int i = 0; i < n; i++)
            {
                Vector3 pos = basePos + (n > 1 ? Random.insideUnitSphere * 4f * Mathf.Sqrt(n) : Vector3.zero);
                switch (def.Id)
                {
                    case 1: Enemy.Spawn<EnemyDrone>(def, station, pos, facing, HpMul, DmgMul); break;
                    case 2: Enemy.Spawn<EnemyBoarder>(def, station, pos, facing, HpMul, DmgMul); break;
                    case 3: Enemy.Spawn<EnemyCryo>(def, station, pos, facing, HpMul, DmgMul); break;
                    case 4: Enemy.Spawn<EnemyCarrier>(def, station, pos, facing, HpMul, DmgMul); break;
                    case 6:   // v046 갑판을 위로 (가까이 소환도)
                        Vector3 fd = new Vector3(dir.x, 0f, dir.z);
                        if (near) boss = Enemy.Spawn<EnemyBattlecruiser>(def, station, pos, Quaternion.LookRotation(fd.sqrMagnitude > 1e-4f ? fd.normalized : Vector3.forward, Vector3.up), HpMul, DmgMul);
                        else SpawnBoss((pos - c).normalized);
                        break;
                    case 7: Enemy.Spawn<EnemyInterceptor>(def, station, pos, facing, HpMul, DmgMul); break;
                    default: Enemy.Spawn<EnemyGunship>(def, station, pos, facing, HpMul, DmgMul); break;
                }
            }
            return $"{def.Code} {def.Name}{(n > 1 ? " ×" + n : "")}";
        }

        // kind: 0 작은 데브리 · 1 큰 데브리 · 2 트리톤 덩어리 · 3 폭풍(8개, 멀리서만)
        public string TestDebris(int kind, bool near, Vector3 at)
        {
            if (kind == 3) { Storm(SkyDir(Random.onUnitSphere), 8); return "데브리 폭풍 ×8"; }
            Vector3 pos = near ? at : station.transform.position + SkyDir(Random.onUnitSphere) * spawnRadius;
            SpawnAt(pos, kind == 2, kind == 0 ? Random.Range(0.6f, 1.0f) : kind == 1 ? Random.Range(1.8f, 2.2f) : -1f);
            return kind == 0 ? "작은 데브리" : kind == 1 ? "큰 데브리" : "트리톤 덩어리";
        }

        // 적·데브리·적 탄을 모두 지움 (보상 없음)
        public int TestClear()
        {
            int n = 0;
            foreach (Debris d in new List<Debris>(Debris.All)) if (d != null) { Destroy(d.gameObject); n++; }
            return n;
        }

        // 아래(해왕성 쪽)를 향하면 위로 뒤집음 (정거장 기준 위쪽 반구)
        private static Vector3 SkyDir(Vector3 d)
        {
            d.y = Mathf.Abs(d.y);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
        }

        // v128 표준 스테이지 데브리: 1.6배 크게 (내구도·충돌 피해는 크기를 따라감 · 사용자: 날아오는지 모르겠고 요격이 쉬움)
        public const float StageDebrisMul = 1.6f;
        private float nextCluster = 45f;
        private bool lull2(float t) => t >= LullFrom && t < StageBossAt;
        private void SpawnStage(Vector3 dir, bool chunk, float extraDist = 0f)
        {
            SpawnAt(station.transform.position + dir * (spawnRadius + extraDist), chunk, -1f, chunk ? 1.15f : StageDebrisMul);
        }

        private void Spawn(Vector3 dir, bool chunk, float extraDist)
        {
            SpawnAt(station.transform.position + dir * (spawnRadius + extraDist), chunk, -1f);
        }

        // size < 0 이면 평소 크기 범위에서
        private Debris SpawnAt(Vector3 pos, bool chunk, float sizeWant, float grow = 1f, float fast = 1f, float visual = VisualMul)
        {
            Vector3 target = station.RandomTarget();
            float speed = (chunk ? Random.Range(3.5f, 5f) : Random.Range(6f, 11f)) * fast;
            float size = (sizeWant > 0f ? sizeWant : chunk ? Random.Range(3f, 4f) : Random.Range(0.6f, 2.2f)) * grow;   // v066 무한 모드 크기 배율
            bool isIce = !chunk && Random.value < 0.35f;
            Material m = chunk ? (Def.IceChunk ? DebrisArt.Ice() : DebrisArt.Chunk()) : isIce ? DebrisArt.Ice() : DebrisArt.Rock();   // 얼음 텍스처 한 장의 채도·명도 변형
            Color burst = chunk ? new Color(0.85f, 0.75f, 0.75f) : isIce ? new Color(0.85f, 0.92f, 1f) : new Color(0.6f, 0.6f, 0.62f);
            Debris d = Debris.Spawn(station, pos, (target - pos).normalized * speed, size, chunk, m, burst, visual);
            if (d != null) d.gameObject.AddComponent<GrowIn>();   // v050 갑자기 생기지 않게 0.6초에 걸쳐 커짐
            return d;
        }
    }
}
