using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 데브리는 위쪽 반구(해왕성 반대편·수평)에서만 옴 — 궤도 데브리·트리톤 잔해가 행성 표면에서 올 리 없으니 아래는 안전 지대
    // v015: 35~50초마다 이벤트 (5초 전 경고) — 데브리 폭풍 자리를 적 편대·엘리트 출현과 번갈아 씀 (기획 조정서 표)
    //   0~60초    일반 간격 2.6→2.0초 | 폭풍 6~8
    //   60~140초  2.0→1.3초           | 폭풍 / EN01×4 / EN02×2 (EN02는 100초부터)
    //   140~240초 1.3→0.9초           | EN03 + EN01×3 / EN04 + 작은 폭풍 (EN04는 180초부터, 전엔 폭풍)
    //   240초~    0.9초 고정          | 3번에 1번 EN05 + EN01×3 (240초 뒤 첫 이벤트가 포격함), 나머지는 140~240초 것
    //   적 체력·피해 배율: MHP = 1 + 0.10·max(0, T-1), MDMG = 1 + 0.06·max(0, T-1) (T: 분)
    //   v042 EN06 배틀크루저(보스): 390초에 처음, 그 뒤 나온 때부터 270~300초마다 (5초 전 경고, 다음 이벤트 자리를 대신함)
    //        보스가 있는 동안 일반 이벤트 시계가 멈추고 일반 데브리 간격은 1.8초
    //   v052 난이도 곡선 (알파 검토): 이벤트 간격 50초 → 35초 (8분에 걸쳐, ±10%) · 이벤트 크기도 시간에 따라 단계적으로 (폭풍 4~5 → 9, 드론 3 → 5)
    //        보스 앞 공백: 보스 30초 전 안쪽 이벤트는 보스가 대신 · 75초 안쪽은 작은 폭풍만 · 150초 안쪽은 포격함·수송선 대신 가벼운 것
    //        첫 보스 450초, 체력 80% · 요격기 4기
    public class DebrisSpawner : MonoBehaviour
    {
        public Station station;
        public float spawnRadius = 130f;   // 전술 뷰를 멀리 빼도 갑자기 생기는 게 덜 보이게
        public const float StormWarn = 5f;

        public enum Ev { Storm, Drones, Boarders, CryoDrones, CarrierStorm, Gunship, Battlecruiser }

        // 다음 이벤트 (이름은 예전 그대로 Storm…: HUD·보조 AI가 씀)
        public float StormAt { get; private set; }
        public Vector3 StormDir { get; private set; }
        public bool StormWarning => Time.time >= StormAt - StormWarn && Time.time < StormAt;
        public Ev NextEvent { get; private set; }
        public string EventLabel => Label(NextEvent);
        public bool EventIsEnemy => NextEvent != Ev.Storm;
        public float Elapsed => Time.time - t0;
        public float HpMul => EnemyDefs.HpMul(Elapsed);
        public float DmgMul => EnemyDefs.DmgMul(Elapsed);

        private float t0, next, bossAt;
        private int rot, lateCount, testId, bossCount;
        private EnemyBattlecruiser boss;
        public bool BossUp => boss != null && boss.Alive;

        void Start()
        {
            t0 = Time.time;
            next = Time.time + 3f;
            bossAt = t0 + EnemyDefs.BossFirst;
            Schedule(35f);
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
                default: return "데브리 폭풍";
            }
        }

        private void Schedule(float delay)
        {
            StormAt = Time.time + delay;
            StormDir = SkyDir(Random.onUnitSphere);
            float toBoss = bossAt - StormAt;
            // v052 보스 30초 전 안쪽이면 그 자리를 보스가 대신 (보스 바로 앞에 다른 적이 겹치지 않게)
            if (toBoss < EnemyDefs.BossQuiet)
            {
                StormAt = Mathf.Max(bossAt, Time.time + StormWarn);
                NextEvent = Ev.Battlecruiser;
                return;
            }
            NextEvent = Pick(Elapsed + delay, toBoss);
        }

        // v052 다음 이벤트까지: 50초 → 35초 (480초에 걸쳐) ±10%
        private static float EventGap(float t) => Mathf.Lerp(50f, 35f, Mathf.Clamp01(t / 480f)) * Random.Range(0.9f, 1.1f);

        // 그 시각 구간의 로테이션에서 다음 것 (아직 안 풀린 적은 빼고). toBoss: 그 이벤트에서 다음 보스까지 (초)
        private Ev Pick(float t, float toBoss)
        {
            var opts = new List<Ev>();
            if (t < 60f) return Ev.Storm;
            if (toBoss < EnemyDefs.BossLull) return Ev.Storm;   // v052 보스 직전엔 작은 폭풍만
            bool heavyOk = toBoss >= EnemyDefs.BossHeavyGap;   // v052 포격함·수송선이 보스와 겹치지 않게
            if (t < 140f)
            {
                opts.Add(Ev.Storm);
                opts.Add(Ev.Drones);
                if (t >= EnemyDefs.Boarder.UnlockAt) opts.Add(Ev.Boarders);
            }
            else
            {
                if (heavyOk && t >= EnemyDefs.Gunship.UnlockAt && lateCount++ % 3 == 0) return Ev.Gunship;
                opts.Add(Ev.CryoDrones);
                opts.Add(heavyOk && t >= EnemyDefs.Carrier.UnlockAt ? Ev.CarrierStorm : Ev.Storm);
            }
            return opts[rot++ % opts.Count];
        }

        // v052 이벤트 크기: 시간에 따라 단계적으로 (보스 직전 폭풍은 작게)
        private int StormSize(float t)
        {
            if (bossAt - Time.time < EnemyDefs.BossLull + StormWarn) return Random.Range(3, 5);
            return t < 120f ? Random.Range(4, 6) : t < 300f ? Random.Range(5, 8) : Random.Range(6, 10);
        }
        private static int DroneCount(float t) => t < 180f ? 3 : t < 360f ? 4 : 5;

        void Update()
        {
            if (station == null || station.Dead) return;
            float t = Elapsed;
            bool bossUp = BossUp;
            if (Time.time >= next)
            {
                next = Time.time + (bossUp ? EnemyDefs.BossDebrisInterval : Interval(t)) * Random.Range(0.7f, 1.3f);
                Spawn(SkyDir(Random.onUnitSphere), Random.value < Mathf.Lerp(0.02f, 0.08f, Mathf.Clamp01(t / 240f)), 0f);
            }
            if (bossUp) { StormAt += Time.deltaTime; return; }   // v042 보스가 있는 동안 이벤트 시계 멈춤
            // v052 보스 앞 공백을 다시 확인 (보스가 있는 동안 시계가 멈춰 다음 이벤트가 밀릴 수 있음). 경고가 뜬 뒤엔 그대로
            if (NextEvent != Ev.Battlecruiser && Time.time < StormAt - StormWarn)
            {
                float toBoss = bossAt - StormAt;
                if (toBoss < EnemyDefs.BossQuiet) { StormAt = Mathf.Max(bossAt, Time.time + StormWarn); NextEvent = Ev.Battlecruiser; }
                else if (toBoss < EnemyDefs.BossLull) NextEvent = Ev.Storm;
                else if (toBoss < EnemyDefs.BossHeavyGap && (NextEvent == Ev.Gunship || NextEvent == Ev.CarrierStorm)) NextEvent = Ev.CryoDrones;
            }
            // v042 보스 차례: 다음 이벤트보다 먼저면 그 자리를 대신 (경고 5초는 지킴)
            if (NextEvent != Ev.Battlecruiser && Time.time >= bossAt - StormWarn && bossAt <= StormAt)
            {
                StormAt = Mathf.Max(bossAt, Time.time + StormWarn);
                StormDir = SkyDir(Random.onUnitSphere);
                NextEvent = Ev.Battlecruiser;
            }
            if (Time.time >= StormAt)
            {
                Run(NextEvent, StormDir);
                Schedule(EventGap(t));
            }
        }

        // 일반 데브리 간격 (초)
        private static float Interval(float t)
        {
            if (t < 60f) return Mathf.Lerp(2.6f, 2.0f, t / 60f);
            if (t < 140f) return Mathf.Lerp(2.0f, 1.3f, (t - 60f) / 80f);
            if (t < 240f) return Mathf.Lerp(1.3f, 0.9f, (t - 140f) / 100f);
            return 0.9f;
        }

        private void Run(Ev e, Vector3 dir)
        {
            float t = Elapsed;
            switch (e)
            {
                case Ev.Storm: Storm(dir, StormSize(t)); break;
                case Ev.Drones: Drones(dir, DroneCount(t)); break;
                case Ev.Boarders: Group<EnemyBoarder>(EnemyDefs.Boarder, dir, t < 480f ? 2 : 3, 5f); break;
                case Ev.CryoDrones: Group<EnemyCryo>(EnemyDefs.Cryo, dir, 1, 0f); Drones(SkyDir(dir + Random.insideUnitSphere * 0.8f), DroneCount(t) - 1); break;
                case Ev.CarrierStorm: Group<EnemyCarrier>(EnemyDefs.Carrier, dir, 1, 0f); Storm(SkyDir(dir + Random.insideUnitSphere * 0.6f), Random.Range(3, 5)); break;
                case Ev.Gunship: Group<EnemyGunship>(EnemyDefs.Gunship, dir, 1, 0f); Drones(SkyDir(dir + Random.insideUnitSphere * 0.8f), 3); break;
                case Ev.Battlecruiser: SpawnBoss(dir); bossAt = Time.time + Random.Range(EnemyDefs.BossEveryMin, EnemyDefs.BossEveryMax); break;
            }
        }

        // v042 배틀크루저 · v046 수평 230m 밖, 정거장보다 32m 위에서 갑판을 위로 하고 정거장 쪽을 보며 (전술 뷰 화면 끝에서 날아 들어옴)
        private void SpawnBoss(Vector3 dir)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 1e-4f) flat = Random.onUnitSphere;
            flat.y = 0f;
            flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
            Vector3 c = station.transform.position, pos = c + flat * EnemyDefs.BossSpawnDist + Vector3.up * EnemyDefs.BossAlt;
            bool first = bossCount++ == 0;   // v052 첫 등장: 체력 80% · 요격기 4기
            boss = Enemy.Spawn<EnemyBattlecruiser>(EnemyDefs.Battlecruiser, station, pos, Quaternion.LookRotation(-flat, Vector3.up), HpMul * (first ? EnemyDefs.FirstBossHp : 1f), DmgMul);
            if (first) boss.MaxFighters = EnemyDefs.FirstBossFighters;
        }

        // v052 다음 보스까지 남은 초 (보스가 있으면 -1) — HUD·보조 AI
        public float BossIn => BossUp ? -1f : bossAt - Time.time;

        private void Storm(Vector3 dir, int n)
        {
            for (int i = 0; i < n; i++) Spawn(SkyDir((dir + Random.insideUnitSphere * 0.3f).normalized), false, Random.Range(0f, 15f));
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
        public void TestNextEvent() { StormAt = Mathf.Min(StormAt, Time.time + StormWarn); }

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
                default: Group<EnemyGunship>(def, dir, 1, 0f); break;
            }
            return $"{def.Code} {def.Name}{(def.Id == 1 ? " ×3" : "")}";
        }

        // ── v025 시험 창 (F1, GrayboxHUD): 유닛·데브리를 골라 소환. near면 at 자리(플레이어 앞)에, 아니면 하늘 쪽 멀리(평소 출현 거리) ──
        public string TestEnemy(EnemyDef def, int n, bool near, Vector3 at)
        {
            Vector3 c = station.transform.position;
            Vector3 basePos = near ? at : c + SkyDir(Random.onUnitSphere) * spawnRadius;
            Vector3 dir = (c - basePos).sqrMagnitude > 1e-4f ? (c - basePos).normalized : Vector3.forward;
            Quaternion facing = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.97f ? Vector3.forward : Vector3.up);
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

        private void Spawn(Vector3 dir, bool chunk, float extraDist)
        {
            SpawnAt(station.transform.position + dir * (spawnRadius + extraDist), chunk, -1f);
        }

        // size < 0 이면 평소 크기 범위에서
        private void SpawnAt(Vector3 pos, bool chunk, float sizeWant)
        {
            Vector3 target = station.RandomTarget();
            float speed = chunk ? Random.Range(3.5f, 5f) : Random.Range(6f, 11f);
            float size = sizeWant > 0f ? sizeWant : chunk ? Random.Range(3f, 4f) : Random.Range(0.6f, 2.2f);
            bool isIce = !chunk && Random.value < 0.35f;
            Material m = chunk ? DebrisArt.Chunk() : isIce ? DebrisArt.Ice() : DebrisArt.Rock();   // 얼음 텍스처 한 장의 채도·명도 변형
            Color burst = chunk ? new Color(0.85f, 0.75f, 0.75f) : isIce ? new Color(0.85f, 0.92f, 1f) : new Color(0.6f, 0.6f, 0.62f);
            Debris d = Debris.Spawn(station, pos, (target - pos).normalized * speed, size, chunk, m, burst);
            if (d != null) d.gameObject.AddComponent<GrowIn>();   // v050 갑자기 생기지 않게 0.6초에 걸쳐 커짐
        }
    }
}
