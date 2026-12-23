using UnityEngine;

namespace ProjectN
{
    // v102 테스트 비행 (모함 우주선 탭 → 기체마다 '테스트 비행'): 그 기체로 바로 격납고 출격
    //  정거장 특수 자리에 격납고를 바로 지음 (없으면) · 적 물결·데브리 폭풍 없음 · 표적: 드론 셋이 20초마다 (살아 있는 적 4 미만일 때)
    //  처음 한 번 저절로 탑승 · 착함하면 F(탑승 콘솔 D · 선외 활동 F)로 다시 · 끝 = Esc 일시정지 → 모함으로
    public class TestFlight : MonoBehaviour
    {
        private Station station;
        private DebrisSpawner spawner;
        private HangarModule hangar;
        private float nextWave, boardTry;
        private bool boarded;

        public static void Begin(Station st, DebrisSpawner sp)
        {
            var go = new GameObject("TestFlight");
            var t = go.AddComponent<TestFlight>();
            t.station = st;
            t.spawner = sp;
        }

        void Start()
        {
            if (spawner != null) spawner.enabled = false;   // 물결·폭풍 없음
            nextWave = Time.time + 6f;
            boardTry = Time.time + 1f;
            FighterDef d = Fighters.Of(GameFlow.TestCraft);
            Alerts.Push($"테스트 비행 · {(d != null ? d.Name : "")} · 표적 드론이 20초마다 · Esc → 모함으로", HangarModule.HeroCol, 5f);
        }

        void Update()
        {
            if (station == null || station.Dead) return;
            if (hangar == null) hangar = FindHangar();
            // 처음 한 번 저절로 탑승 (카메라가 자리 잡은 뒤)
            if (!boarded && hangar != null && Time.time >= boardTry)
            {
                boardTry = Time.time + 0.5f;
                TetherPlayer p = TetherPlayer.Main;
                if (p != null && hangar.BoardBlock == null && p.BoardHero(hangar)) boarded = true;
            }
            // 표적 드론
            if (spawner != null && Time.time >= nextWave)
            {
                nextWave = Time.time + 20f;
                int alive = 0;
                foreach (Debris o in Debris.All) if (o != null && o.Alive && o.Kind == TargetKind.Enemy) alive++;
                EnemyDef drone = System.Array.Find(EnemyDefs.All, e => e.Id == 1);
                if (alive < 4 && drone != null)
                {
                    spawner.ResetClock();   // v106 체력·피해 배율 1배 (메뉴에 있던 시간만큼 커지던 것)
                    spawner.TestEnemy(drone, 3, false, Vector3.zero);
                }
            }
        }

        // 격납고 (없으면 비어 있는 특수 자리에 바로 지음)
        private HangarModule FindHangar()
        {
            foreach (StationSection s in station.Sections)
                if (s != null && s.Type == ModuleType.Hangar && s.State != SectionState.Lost)
                {
                    HangarModule h = s.GetComponent<HangarModule>();
                    if (h != null) return h;
                }
            foreach (ModuleSlot sl in station.Slots)
            {
                if (sl == null || !sl.Special || sl.Module != null || !sl.CanBuild(ModuleType.Hangar)) continue;
                StationSection m = ModuleFactory.Create(sl, ModuleType.Hangar);
                return m != null ? m.GetComponent<HangarModule>() : null;
            }
            return null;
        }
    }
}
