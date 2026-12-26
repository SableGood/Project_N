using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 그레이박스 정거장: 가운데 융합로 코어 + 아래 궤도 테더 + 테더 대각선 궤도 추진기 4개(고정) + 코어 사방·위 기능 모듈 자리 5개
    //  - 코어가 동력을 만들고, 모듈은 동력을 써서 작동 (모자라면 우선순위 낮은 것부터 꺼짐)
    //  - 테더가 He-3를 채취 → 전술 뷰에서 모듈 건설·업그레이드·해체에 씀
    //  - 궤도 추진기가 궤도를 지킴: 추진이 모자라면 궤도가 떨어지고 0%면 끝 (코어 파괴와 같은 패배)
    //  - 생명선은 코어 옆 에어록(TetherAnchor)에 묶임
    public partial class Station : MonoBehaviour
    {
        public readonly List<ModuleSlot> Slots = new List<ModuleSlot>();
        public readonly List<StationSection> Sections = new List<StationSection>();   // 붙어 있는 모듈 (코어 포함)
        public StationSection Core { get; private set; }      // v066 = 사령부 (동력 공급 · 0이 되면 패배)
        public StationSection Command { get; private set; }   // v054 사령부 (맨 위, 정거장 원점)
        public StationSection Builder { get; private set; }   // v066 건설 모듈 (예전 융합로 코어 자리, 사령부 아래)
        public Construction Construction { get; private set; }
        public int BuilderLevel => Builder != null ? Builder.Level : 1;
        public bool Has(ModuleType t) { foreach (StationSection s in Sections) if (s != null && s.Type == t && s.State != SectionState.Lost) return true; return false; }
        public Transform TetherAnchor { get; private set; }
        // v055 사령부 레벨 = 해금 (OR-10N·우주복). 사령부가 잔해면 그대로 (부서져도 떨어져 나가지 않음)
        public int CommandLevel => Command != null ? Command.Level : 1;
        // v057 사령부 레벨 = 슈트·OR-10N 강화 단계 해금 (Upgrades.NeedCmd)
        public static string CommandPerk(int lv) => global::ProjectN.Upgrades.UnlockText(lv);

        public bool SpendHe3(float cost)
        {
            if (Dead || He3 < cost) return false;
            He3 -= cost;
            if (NetWorld.Guest) Net.Ask(NetCmd.Spend, null, NetWorld.Num(cost));   // v183 한 주머니를 같이 씀
            return true;
        }

        public float He3 { get; private set; } = ModuleDefs.StartHe3;
        public float He3Rate { get; private set; }
        public float Orbit { get; private set; } = 100f;     // 궤도 고도 유지 (%)
        public float OrbitRate { get; private set; }
        public float OrbitDecay { get; private set; }        // v042 지금 궤도 감소량 (%/초): 테더 항력 + 질량
        public float CollisionMul { get; private set; } = 1f; // v042 데브리 충돌 피해 배율 (잉여 추력 보너스)
        public float PowerOut { get; private set; }
        public float PowerDemand { get; private set; }       // 켜 둔 멀쩡한 모듈이 원하는 동력 합
        public bool Overloaded => PowerDemand > PowerOut + 0.01f;
        // v132 자원 한도 (스타크래프트 보급처럼): 넘치는 건설·강화는 아예 막음 → 모자라는 건 전투로 잃었을 때만 (드론 부착 · 추진기·발전 모듈 파손 · 냉각 빔)
        //  사용자(12-24): 추락하거나 모듈이 꺼지고 나서야 알게 됨
        public float PowerPlan { get; private set; }         // 켜 둔 모듈 동력 + 진행 중인 강화가 늘릴 몫 (드론·과충전 같은 잠깐 부하는 뺌)
        public float OrbitLoad { get; private set; }         // 궤도 하중 (%/초 = 감소량) + 진행 중인 강화가 늘릴 몫
        public float OrbitCap { get; private set; }          // 멀쩡한 추진기 추력 합 (냉각 빔은 뺌)
        public const float OrbitUnit = 100f;                 // 화면 숫자 = %/초 × 100 (145 / 200)

        // 더하면 한도를 넘는지 (null = 괜찮음)
        public string CapBlock(float dPower, float dDrag)
        {
            if (Tuning.ResourceCap < 0.5f) return null;
            if (dPower > 0.01f && PowerPlan + dPower > PowerOut + 0.01f) return $"동력 {Mathf.CeilToInt(PowerPlan + dPower - PowerOut - 0.001f)} 부족";
            if (dDrag > 0.0005f && OrbitLoad + dDrag > OrbitCap + 0.0005f) return $"궤도 {Mathf.CeilToInt((OrbitLoad + dDrag - OrbitCap) * OrbitUnit - 0.01f)} 부족";
            return null;
        }

        // 처음 지을 때 쓰는 동력
        public static float BuildPower(ModuleType t)
        {
            if (t == ModuleType.AuxPower || t == ModuleType.Command) return 0f;
            TechNode root = TechTree.Root(t);
            return root != null ? root.Power : ModuleDefs.Get(t).Power[0];
        }
        // 다음 레벨이 늘리는 동력 · 하중
        public static float LevelPower(StationSection m) =>
            m == null || m.Node != null || m.IsCore || m.Type == ModuleType.AuxPower || m.ManualOff || m.Level >= m.MaxLevel ? 0f : m.Def.Power[m.Level] - m.Def.Power[m.Level - 1];
        public static float LevelDrag(StationSection m) =>
            m == null || m.Node != null || m.Level >= m.MaxLevel ? 0f : DragOf(m.Type, m.Level + 1, m.Slot) - DragOf(m.Type, m.Level, m.Slot);
        public static float NodePower(StationSection m, TechNode n) => m == null || n == null || m.Node == null || m.ManualOff ? 0f : n.Power - m.Node.Power;
        public int Latched { get; private set; }             // 붙어 있는 교란 드론 수
        public float Extent { get; private set; } = 14f;     // 정거장 중심에서 가장 먼 지은 모듈 끝까지 (플레이어 궤도 반지름이 따라감)
        public const float MaxReach = 34f;                   // v016 확장 한계: 자리 가운데가 중심에서 이만큼까지 (혼자일 때 · v206 인원마다 = Station.Form의 reach)
        public float Drain { get; private set; }             // 그 드론들이 강제로 늘린 동력 수요 (기당 +15)
        public int ModuleKills { get; private set; }
        public bool OrbitLost => Orbit <= 0f;
        // v030 대기권 진입: 궤도 30% 밑부터 0→1 (0%에 가까울수록 1). HUD 민트 화면·경고, 모듈 흔들림·내구도 감소. 0%가 된 때 (화이트아웃)
        public const float ReentryFrom = 30f;
        public float Reentry { get; private set; }
        public float OrbitLostTime { get; private set; } = -1f;
        private float nextBurnTick;
        private bool shaking;
        private readonly List<StationSection> tmp = new List<StationSection>();
        public bool Dead => (Core != null && Core.Hp <= 0f) || OrbitLost || Ended;
        // v066 스테이지 클리어 뒤 '작전 종료'를 고름 (결과 창) · 무한 모드 추가 궤도 감소 (%/초)
        public bool Ended { get; private set; }
        public void EndOperation() { Ended = true; }
        // v079 회수(철수): 요청하면 ExtractTime초 뒤 회수선 도착 → 그때까지 사령부가 버티면 성공 (채굴한 He-3 전부 모함으로) · 실패(파괴·궤도 이탈·작전 포기)는 GameFlow.FailKeep만
        public const float ExtractTime = 60f;
        public float ExtractAt { get; private set; } = -1f;
        public bool Extracting => ExtractAt >= 0f && !Dead;
        public bool Extracted { get; private set; }
        public float ExtractLeft => ExtractAt >= 0f ? Mathf.Max(0f, ExtractAt - Time.time) : 0f;
        // v139 트리톤이 아닌 작전 지역: 보스를 잡으면 회수 성공과 같음 (보너스 He-3 + 채굴한 것 전부)
        public float EnvCut;             // 환경이 줄이는 동력 비율 (이오 방사선 폭풍)
        public int StageBonus { get; private set; }
        public void CompleteStage(int bonus)
        {
            if (Dead || Ended || NetWorld.Guest) return;
            StageBonus = bonus;
            EarnHe3(bonus);
            Extracted = true;
            Ended = true;
        }
        // v148 작전 목표를 잃음 (모함을 지키는 작전) → 실패로 끝
        public string FailWhy { get; private set; }
        public void FailStage(string why)
        {
            if (Dead || Ended || NetWorld.Guest) return;
            FailWhy = why;
            Ended = true;
        }
        // v153 작전 포기 (Esc 메뉴) → 결과 화면 (FailKeep만 가져감)
        public bool Aborted { get; private set; }
        public bool HostLost { get; private set; }   // v185 방장과 끊겨 끝남 (내 잘못이 아니므로 캔 것은 모두 가져감)
        public void NetCut(string why) { if (Dead || Ended) return; FailWhy = why; Aborted = HostLost = Ended = true; }
        public void Abort()
        {
            if (Dead || Ended) return;
            Aborted = true;
            Ended = true;
        }
        public void RequestExtraction() { if (NetWorld.Guest) return; if (!Dead && ExtractAt < 0f) ExtractAt = Time.time + ExtractTime; }
        // v079 이번 작전에서 얻은 He-3 (채집관 채굴 · 데브리 회수 · 적 처치 보상 · 환급·시험 지급은 빼고) = 모함으로 가져갈 몫
        public float Mined { get; private set; }
        public void EarnHe3(float amount) { if (NetWorld.Guest) return; if (!Stages.Now.No(Ban.Mining)) He3 += amount; Mined += amount; }
        public float ExtraDecay { get; set; }
        // v126 이대로면 추락(고도 0%)까지 남은 초 (고도가 안 떨어지면 -1) · 사용자: 추력 부족을 늦게 알아채 추락함
        public float CrashEta => OrbitRate < -0.0005f ? Orbit / -OrbitRate : -1f;
        // v126 모듈 하나가 궤도 감소에 보태는 몫 (%/초) — 아래 궤도 계산과 같은 규칙 (짓기·강화·해체 미리보기)
        public static float DragOf(ModuleType t, int lv, ModuleSlot slot)
        {
            if (t == ModuleType.Tether) return ModuleDefs.TetherDrag[Mathf.Clamp(lv, 1, ModuleDefs.TetherDrag.Length) - 1];
            if (ModuleDefs.IsLarge(t)) return ModuleDefs.LargeDrag(t, lv);
            if (ModuleDefs.IsManned(t)) return ModuleDefs.MannedMass;
            if (ModuleDefs.Get(t).Fixed || slot == null) return 0f;
            return slot.Pod ? ModuleDefs.PodMass : ModuleDefs.SpineMass;
        }

        // 모듈 상태가 바뀌면 (잔해·분리·복구·코어 파괴)
        public event System.Action<StationSection> SectionChanged;
        public void Notify(StationSection s) { SectionChanged?.Invoke(s); }

        private readonly List<StationSection> order = new List<StationSection>();

        public void AddModuleKill() { if (!NetWorld.Guest) ModuleKills++; }
        // v052 결과 창 집계
        public int EnemyKills { get; private set; }
        public int Builds { get; set; }
        public int Upgrades { get; private set; }
        public void AddEnemyKill() { if (!NetWorld.Guest) EnemyKills++; }
        public void SalvageHe3(float amount) { if (NetWorld.Guest) return; He3 += amount; Mined += amount; }   // v189 인양: 채굴이 막힌 작전에서도 쓸 수 있고 모함으로도 가져감
        public void AddHe3(float amount) { if (!NetWorld.Guest) He3 += amount; }   // 시험용 (F2)
        public void Register(StationSection m) { if (!Sections.Contains(m)) Sections.Add(m); }
        public void Unregister(StationSection m)
        {
            Sections.Remove(m);
            if (m.Slot != null && m.Slot.Module == m) m.Slot.SetModule(null);
        }

        public Vector3 RandomTarget()
        {
            int alive = 0;
            foreach (StationSection s in Sections) if (s.State != SectionState.Lost) alive++;
            if (alive == 0) return transform.position;
            int pick = Random.Range(0, alive);
            foreach (StationSection s in Sections)
            {
                if (s.State == SectionState.Lost) continue;
                if (pick-- == 0) return s.RandomPoint();
            }
            return transform.position;
        }

        void Update()
        {
            if (Dead || Core == null) return;
            if (NetWorld.Guest) { NetUpdate(Time.deltaTime); return; }   // v183
            if (ExtractAt >= 0f && Time.time >= ExtractAt) { Extracted = true; Ended = true; return; }   // v079 회수 성공
            float dt = Time.deltaTime;

            // 동력 배분: 우선순위(추진기 → 테더 → 방어 → 요격 → 로봇팔) 순서로 남는 동력이 있으면 켬
            PowerOut = Core.Def.Power[Core.Level - 1] * ModuleDefs.CorePowerMul(Core.Hp01) * Stages.Now.PowerMul * CrewPower;   // v178 정전 · v042 60% 이상 다쳐도 그대로 (예전: 다친 만큼 최대 절반까지) · v066 사령부가 공급
            foreach (StationSection m in Sections)   // v066 보조 발전 모듈
                if (m != null && m.Type == ModuleType.AuxPower && m.Operational) PowerOut += m.Def.Stat[m.Level - 1];
            if (EnvCut > 0f) PowerOut *= 1f - EnvCut;   // v139
            // 교란 드론: 붙은 기당 수요 +15 → 남는 동력이 줄어 우선순위 낮은 모듈(로봇팔 → 요격 …)부터 꺼짐
            Reach();
            Latched = 0;
            foreach (Debris d in Debris.All) if (d is EnemyDrone dr && dr.Latched) Latched++;
            Drain = Latched * EnemyDefs.DronePower;
            float left = PowerOut - Drain;
            PowerDemand = Drain;
            PowerPlan = 0f;
            order.Clear();
            order.AddRange(Sections);
            order.Sort((a, b) => a.Def.Priority != b.Def.Priority ? a.Def.Priority.CompareTo(b.Def.Priority) : a.Slot.Order.CompareTo(b.Slot.Order));
            foreach (StationSection m in order)
            {
                if (m.IsCore || m.Type == ModuleType.AuxPower) continue;   // 사령부·보조 발전은 동력을 쓰지 않음 (v066 건설 모듈은 씀)
                if (m.State != SectionState.Intact || m.ManualOff) { m.Powered = false; continue; }
                float need = m.PowerNeed;
                PowerDemand += need;
                PowerPlan += need - m.PowerExtra;   // v132
                m.Powered = need <= left + 0.001f;
                if (m.Powered) left -= need;
                else if (m.Fed) m.Powered = true;   // v143 비상 급전 (정거장 동력은 안 씀)
            }

            // He-3 채취, 궤도 유지
            He3Rate = 0f;
            float push = 0f, decay = 0f, cap = 0f;
            foreach (StationSection m in Sections)
            {
                if (m.State == SectionState.Lost) continue;
                // v042 궤도 감소: 테더 대기 항력(Lv별, 잔해여도 관은 대기에 걸림) + 정거장 질량(척추 모듈·곁가지 포드 수, 잔해 포함)
                if (m.Type == ModuleType.Tether) decay += ModuleDefs.TetherDrag[m.Level - 1];
                else if (ModuleDefs.IsLarge(m.Type)) decay += ModuleDefs.LargeDrag(m.Type, m.Level);   // v054 · v064 대형 모듈 모두 · v066 종류·레벨별
                else if (ModuleDefs.IsManned(m.Type)) decay += ModuleDefs.MannedMass;
                else if (!m.Def.Fixed && m.Slot != null) decay += m.Slot.Pod ? ModuleDefs.PodMass : ModuleDefs.SpineMass;
                if (m.Type == ModuleType.Thruster && m.State == SectionState.Intact && !m.Building && !m.ManualOff) cap += m.Def.Stat[m.Level - 1] * CrewThrust;   // v132
                if (!m.Operational) continue;
                if (m.Type == ModuleType.Tether) He3Rate += m.Def.Stat[m.Level - 1];
                else if (m.Type == ModuleType.Thruster) push += m.Def.Stat[m.Level - 1] * m.ThrustMul * CrewThrust;
            }
            if (Net.Shared && (NetWorld.Holding || DebrisSpawner.Now != null && DebrisSpawner.Now.AwaitChoice)) He3Rate = 0f;   // v185 동료를 기다리거나 다음을 고르는 동안은 채굴도 쉼 (멀티는 시간이 안 멈춤)
            if (!Stages.Now.No(Ban.Mining)) He3 += He3Rate * dt;   // v178 '한 번의 예산'은 캔 것이 모함으로만
            Mined += He3Rate * dt;   // v079 채굴량
            decay += ExtraDecay;   // v066 무한 모드
            OrbitDecay = decay;
            // v132 진행 중인 강화가 끝나면 늘어날 몫까지 미리 잡아 둠 (동시에 둘을 돌려 넘치는 것 방지)
            OrbitCap = cap;
            OrbitLoad = decay;
            if (Construction != null)
                foreach (Construction.Job j in Construction.Jobs)
                    if (!j.Dead) { PowerPlan += j.PowerAdd; OrbitLoad += j.DragAdd; }
            OrbitRate = push - decay;
            // v042 잉여 추력 보너스: 고도 100%에서 남는 추력만큼 데브리 충돌 피해 감소
            CollisionMul = Orbit >= 99.9f && OrbitRate > 0f ? 1f - Mathf.Min(ModuleDefs.SurplusMax, OrbitRate / ModuleDefs.SurplusStep * ModuleDefs.SurplusCut) : 1f;
            Orbit = Mathf.Clamp(Orbit + OrbitRate * dt, 0f, 100f);
            Reentry = Orbit < ReentryFrom ? 1f - Orbit / ReentryFrom : 0f;
            ReentryEffects();
            if (OrbitLost) { BreakAll(); Notify(Core); }
        }

        // 지은 모듈 끝까지의 거리 (플레이어 궤도 반지름)
        private void Reach()
        {
            float ext = 14f;
            foreach (ModuleSlot s in Slots)
                if (s != null && !s.Fixed && s.Module != null)
                    ext = Mathf.Max(ext, ModuleDefs.IsLarge(s.Module.Type) ? new Vector2(s.InnerEnd.magnitude + ModuleFactory.LargeOut, ModuleFactory.HangarW * 0.5f).magnitude   // v054 격납고는 자리보다 훨씬 김 · v069 세운 모양
                                                                         : s.Center.magnitude + s.Shape.Length * 0.5f + s.Shape.Radius);
            Extent = ext;
        }

        // v030 대기권 진입: 코어 말고 붙은 모듈이 흔들리고(진입할수록 세게), 0.5초마다 최대 내구도의 0.2%~1.5%씩 깎임 (초당 0.4%~3%)
        private void ReentryEffects()
        {
            if (Reentry > 0f && Time.time >= nextBurnTick)
            {
                nextBurnTick = Time.time + 0.5f;
                tmp.Clear();
                tmp.AddRange(Sections);
                float pct = Mathf.Lerp(0.002f, 0.015f, Reentry);
                foreach (StationSection m in tmp)
                    if (m != null && !m.IsCore && m.State != SectionState.Lost) m.Damage(m.MaxHp * pct);
            }
            Fires();
            if (Reentry <= 0f && !shaking) return;
            shaking = Reentry > 0f;
            float amp = Mathf.Lerp(0.03f, 0.3f, Reentry) * (shaking ? 1f : 0f);
            float t = Time.time * 23f;
            // v031 자리째 흔듦 → 모듈 · 연결관 · 빈 자리 트러스 · 코어 모두 (코어는 조금 덜)
            foreach (ModuleSlot sl in Slots)
            {
                if (sl == null) continue;
                float s = sl.Order * 7.31f, a = sl == Core?.Slot ? amp * 0.5f : amp;
                sl.transform.localPosition = new Vector3(Mathf.PerlinNoise(t, s) - 0.5f, Mathf.PerlinNoise(s, t) - 0.5f, Mathf.PerlinNoise(t + s, s * 0.5f) - 0.5f) * (2f * a);
            }
        }

        // v031 대기 마찰 화재: 진입할수록 자주 — 모듈 겉면 곳곳에 불똥(청백 불티)이 튀고, 화재 자리(3~8초)가 생겨 연기를 뿜음 (모듈과 같이 흔들림)
        //  v032 불꽃은 뺌, 연기는 저해상도 도트 연기. 떨어지는 쪽 반대(위)로 흘러감
        private class FireSpot { public StationSection m; public Vector3 local; public float until, nextFlame, nextSmoke, size; }
        private readonly List<FireSpot> fires = new List<FireSpot>();
        private float nextFire, nextSpark;
        private static readonly Color SmokeTint = new Color(0.9f, 0.93f, 0.96f), SparkTint = new Color(0.6f, 0.86f, 1f);

        private void Fires()
        {
            float now = Time.time, r = Reentry;
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                FireSpot f = fires[i];
                if (f.m == null || f.m.State == SectionState.Lost || now >= f.until || r <= 0f) { fires.RemoveAt(i); continue; }
                Vector3 p = f.m.transform.TransformPoint(f.local);
                // v032 불꽃은 엉성해 뺌 → 연기만 (새 저해상도 도트 연기 Fx_smoke_px 16×16 8칸)
                if (now >= f.nextSmoke)
                {
                    f.nextSmoke = now + Random.Range(0.18f, 0.35f);
                    PixelFx.Play(PixelFx.SmokePx, p + Random.insideUnitSphere * f.size * 0.3f, Vector3.zero, 0.11f * f.size * Random.Range(0.85f, 1.25f), null,
                                 Random.Range(0.8f, 1.1f), 0.9f, SmokeTint, Vector3.up * Random.Range(1f, 2.5f) + Random.insideUnitSphere * 0.5f);
                }
            }
            if (r <= 0f) return;
            if (now >= nextFire && fires.Count < 12 && Sections.Count > 0)
            {
                nextFire = now + 1f / Mathf.Lerp(0.3f, 2.5f, r) * Random.Range(0.7f, 1.3f);
                StationSection m = Sections[Random.Range(0, Sections.Count)];
                if (m != null && m.State != SectionState.Lost)
                    fires.Add(new FireSpot { m = m, local = m.transform.InverseTransformPoint(SurfacePoint(m)), until = now + Random.Range(3f, 8f), size = Random.Range(0.8f, 1.5f) * Mathf.Lerp(0.8f, 1.4f, r) });
            }
            // v033 불티: 더 격하게 — 한 번에 3~6개 사방으로 크게 튀고 가끔 섬광. 60%는 모듈 사이 연결관(접합부)에서
            if (now >= nextSpark && Sections.Count > 0)
            {
                nextSpark = now + 1f / Mathf.Lerp(4f, 30f, r);
                Vector3 p;
                if (Random.value < 0.6f && JointPoint(out Vector3 jp)) p = jp;
                else
                {
                    StationSection m = Sections[Random.Range(0, Sections.Count)];
                    if (m == null || m.State == SectionState.Lost) return;
                    p = SurfacePoint(m);
                }
                // v157 한 번에 불티 한 묶음 (흰 청백 · 위쪽으로 쓸림) — 예전 = 2D 그림 3~6장
                DotFx.Spark(p, Random.onUnitSphere + Vector3.up * 0.8f, Random.Range(1.4f, 2.4f) * Mathf.Lerp(1f, 1.4f, r), SparkTint, Random.Range(4, 8));
                if (Random.value < Mathf.Lerp(0.08f, 0.22f, r)) DotFx.Flash(p, Random.Range(0.6f, 1f), SparkTint);
            }
        }

        // 보이는 연결관 하나의 겉면 근처 (자리째 흔들리는 위치 그대로)
        private bool JointPoint(out Vector3 p)
        {
            p = default;
            for (int tries = 0; tries < 6 && Slots.Count > 0; tries++)
            {
                ModuleSlot s = Slots[Random.Range(0, Slots.Count)];
                if (s == null || !s.Geom.HasJoint || !(s.Attached || s.Module != null)) continue;
                p = s.transform.TransformPoint(s.Geom.JointCenter) + Random.onUnitSphere * (Hull.JointSize * 0.55f);
                return true;
            }
            return false;
        }

        // 모듈 겉(범위 상자 면) 위 아무 점
        private static Vector3 SurfacePoint(StationSection m)
        {
            Bounds b = m.WorldBounds;
            return b.ClosestPoint(b.center + Random.onUnitSphere * b.extents.magnitude * 2f);
        }

        // v030 궤도 0%: 코어 말고 모든 모듈이 부서져 떨어져 나감 (HUD는 화이트아웃)
        private void BreakAll()
        {
            if (OrbitLostTime >= 0f) return;
            OrbitLostTime = Time.time;
            tmp.Clear();
            tmp.AddRange(Sections);
            foreach (StationSection m in tmp)
                if (m != null && !m.IsCore && m.State != SectionState.Lost) m.BreakOff();
            foreach (ModuleSlot sl in Slots) if (sl != null) sl.transform.localPosition = Vector3.zero;
            if (Core != null) DotFx.Boom(Core.Center, 14f, new Color(0.5f, 1f, 0.9f));
        }

        // ── 건설·업그레이드·해체 (전술 뷰 선택 창에서 부름) ──
        // v066 지을 수 없는 이유 (null이면 지을 수 있음): 자리 · 확장 단계(건설 모듈 레벨) · 작업 칸 · He-3
        public string BuildBlock(ModuleSlot slot, ModuleType type)
        {
            if (Dead) return "정거장 없음";
            if (slot == null || !slot.CanBuild(type)) return ModuleDefs.IsLarge(type) && Has(type) ? "이미 있음" : "지을 수 없음";
            string ban = BanBuild(type);   // v178
            if (ban != null) return ban;
            string why = Construction != null ? Construction.ReachBlock(slot) ?? Construction.Block() : null;
            if (why != null) return why;
            // v132 한도: 떨어지는 중에 추진기를 다시 짓는 것만은 늘 됨
            if (!(type == ModuleType.Thruster && OrbitLoad > OrbitCap)) why = CapBlock(BuildPower(type), DragOf(type, 1, slot));
            if (why != null) return why;
            int cost = BuildCost(type);
            if (He3 < cost) return $"He-3 {cost} 필요";
            return null;
        }

        public bool BuildModule(ModuleSlot slot, ModuleType type)
        {
            if (BuildBlock(slot, type) != null) return false;
            if (Net.Ask(NetCmd.Build, slot, type.ToString())) return true;   // v169 손님 = 방장에게 부탁
            int cost = BuildCost(type);
            if (cost <= 0 || He3 < cost) return false;
            He3 -= cost;
            StationSection m = ModuleFactory.Create(slot, type);
            m.Invested = cost;
            m.StartBuilding();   // v066 건설 모듈이 시간을 들여 지음 (끝나면 Expand)
            Construction.Add(Construction.Kind.Build, m, ModuleDefs.BuildTime(type), cost, m.Def.Name);
            GrayboxFx.Burst(m.Center, 1.2f, new Color(0.45f, 0.9f, 1f));
            return true;
        }

        // v066 강화를 못 하는 이유 (null이면 됨)
        public string UpgradeBlock(StationSection m, int cost, float dPower = 0f, float dDrag = 0f)
        {
            if (Dead || m == null) return "없음";
            if (m.Building) return "건설 중";
            if (m.Upgrading) return "강화 중";
            if (m.State != SectionState.Intact) return "수리 먼저";
            if (BanConsole() is string ban) return ban;   // v178
            string why = Construction != null && !m.IsBuilder ? Construction.Block() : null;   // v069 건설 모듈 자신은 공사 없이 바로
            if (why != null) return why;
            if (!(m.Type == ModuleType.Thruster && OrbitLoad > OrbitCap)) why = CapBlock(dPower, dDrag);   // v132 한도 (떨어지는 중 추진기 강화는 늘 됨)
            if (why != null) return why;
            if (He3 < cost) return $"He-3 {cost} 필요";
            return null;
        }

        public string LevelBlock(StationSection m) => UpgradeBlock(m, UpgradeCost(m), LevelPower(m), LevelDrag(m));   // v132
        public string NodeBlock(StationSection m, TechNode n) => UpgradeBlock(m, NodeCost(n), NodePower(m, n));

        // ── 확장 (v016 → v028 규칙 A: 척추 + 곁가지, ISS 트러스처럼) ──
        //  - 척추: 코어 사방·위에서 바깥으로 축 방향으로만 이어짐 (모듈을 지으면 바깥 끝 앞에 다음 칸). MaxReach(34m)까지 4칸
        //  - 곁가지(포드): 척추 2번째 칸부터 연결부 양옆 (세운 척추는 사방)에 하나씩. 곁가지는 더 안 뻗음
        //  → 십자 줄기에 같은 간격 빗살로 달려 대칭·정돈. 1번째 칸엔 곁가지가 없어 코어 옆 대각 공간에서 이웃 줄기 곁가지끼리 부딪히지 않음
        //  다른 자리와 겹치거나 MaxReach 밖이면 안 만듦 (예전처럼 먼저 생긴 자리가 차지하지만, 이 규칙에선 겹치는 일이 거의 없음)
        public void Expand(ModuleSlot p)
        {
            if (p == null || p.Fixed || p.Expanded || p.Top || p.Special) return;
            if (p.Module != null && (ModuleDefs.IsLarge(p.Module.Type) || ModuleDefs.IsManned(p.Module.Type))) return;   // v054 격납고·유인 포탑은 더 안 뻗음 (해체 뒤 다른 모듈이면 그때)
            p.Expanded = true;
            if (p.Pod || Stages.Now.No(Ban.Grow)) return;   // v178 초소형
            var dirs = new List<Vector3> { p.Axis };
            var tags = new List<string> { "F" };
            if (p.Depth >= 2)
            {
                if (p.Vertical)
                {
                    dirs.Add(Vector3.right); dirs.Add(Vector3.left); dirs.Add(Vector3.forward); dirs.Add(Vector3.back);
                    tags.Add("E"); tags.Add("W"); tags.Add("N"); tags.Add("S");
                }
                else
                {
                    Vector3 side = Vector3.Cross(Vector3.up, p.Axis).normalized;
                    dirs.Add(side); dirs.Add(-side);
                    tags.Add("L"); tags.Add("R");
                }
            }
            for (int i = 0; i < dirs.Count; i++)
            {
                SlotGeom g = ModuleSlot.ChildGeom(p, dirs[i]);
                if (g.Center.magnitude > reach || Blocked(g, p)) continue;
                ModuleSlot c = AddSlot(p.name.Replace("Slot_", "") + ">" + tags[i], g, false, ModuleType.Core, ghostMat, p);
                bool spine = i == 0;
                c.Depth = spine ? p.Depth + 1 : p.Depth;
                c.Pod = !spine;
            }
        }

        // 몸체를 축 선분 + 외접 반지름으로 보고 다른 자리(부모 빼고)와 겹치나
        private bool Blocked(SlotGeom g, ModuleSlot parent)
        {
            Vector3 ga = g.Rot * Vector3.up;
            Vector3 a0 = g.Center - ga * (g.Shape.Length * 0.5f), a1 = g.Center + ga * (g.Shape.Length * 0.5f);
            foreach (ModuleSlot s in Slots)
            {
                if (s == null || s == parent) continue;
                Vector3 b0 = s.InnerEnd, b1 = s.OuterEnd;
                if (SegDist(a0, a1, b0, b1) < g.Shape.Radius + s.Shape.Radius - 0.3f) return true;
            }
            return false;
        }

        private static float SegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-6f && e <= 1e-6f) return r.magnitude;
            if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }

        // 모듈을 잃으면 그 가장자리에 지어진 모듈도 (내구도와 상관없이) 떨어져 나감: 끊긴 연결관에서 불꽃 → 잠깐 뒤 분리 (부분 파괴 연출)
        //  자식의 자식도 차례로 (BreakOff → Detach → 다시 여기)
        public void BreakChildren(ModuleSlot s)
        {
            if (s == null) return;
            foreach (ModuleSlot c in s.Children)
                if (c != null && c.Module != null) StartCoroutine(BreakLater(c, c.Module, Random.Range(0.15f, 0.45f)));
        }

        private IEnumerator BreakLater(ModuleSlot slot, StationSection m, float delay)
        {
            Vector3 at = transform.TransformPoint(slot.Geom.JointCenter);
            DotFx.Boom(at, 1.8f);
            yield return new WaitForSeconds(delay);
            if (m != null && m.State != SectionState.Lost) m.BreakOff();
        }

        // 레벨 모듈(코어·테더·추진기·로봇팔)
        public int UpgradeCost(StationSection m) => m != null && m.Node == null && m.Level < m.MaxLevel ? Mathf.CeilToInt(ProjectN.Upgrades.Price(m.Def.Upgrade[m.Level - 1]) * Stages.Now.UpgradeCost * ThreatLevel.Cost) : 0;   // v063 정비형 '현장 건설' 할인
        public bool CanUpgrade(StationSection m) => m != null && m.Node == null && m.Level < m.MaxLevel && LevelBlock(m) == null;

        public bool Upgrade(StationSection m)
        {
            if (!CanUpgrade(m)) return false;
            if (Net.Ask(NetCmd.Upgrade, m.Slot)) return true;
            int cost = UpgradeCost(m);
            He3 -= cost;
            m.Invested += cost;
            int to = m.Level + 1;
            if (m.IsBuilder)   // v069 건설 모듈 강화는 즉시
            {
                m.SetLevel(to);
                Upgrades++;
                GrayboxFx.Burst(m.Center, 2f, new Color(1f, 0.62f, 0.2f));
                Sfx.At("st.upgrade", m.Center);
                return true;
            }
            float dp = LevelPower(m), dd = LevelDrag(m);   // v132
            Construction.Job job = Construction.Add(Construction.Kind.Upgrade, m, ModuleDefs.UpgradeTime(m.Type), cost, $"{m.Def.Name} Lv{to}", () =>   // v066 건설 모듈이 시간을 들여 강화
            {
                m.SetLevel(to);
                Upgrades++;
                if (m.IsHub) Comms.Say("사령부 강화 완료. 동력 ↑ · 해금: " + CommandPerk(m.Level), CommsKind.Info, 5f);   // v055 · v057 OR-10N 교신
            });
            job.PowerAdd = dp;
            job.DragAdd = dd;
            return true;
        }

        public static int NodeCost(TechNode n) => Mathf.CeilToInt(ProjectN.Upgrades.Price(n.Cost) * Stages.Now.UpgradeCost * ThreatLevel.Cost);   // v178 강화 반값 작전
        // 테크 트리 모듈(요격·방어): 다음 갈래 중 하나로
        public bool CanUpgradeTo(StationSection m, TechNode n) =>
            m != null && n != null && m.Node != null && n.Parent == m.Node.Code && NodeBlock(m, n) == null;

        public bool UpgradeTo(StationSection m, TechNode n)
        {
            if (!CanUpgradeTo(m, n)) return false;
            if (Net.Ask(NetCmd.Branch, m.Slot, n.Code)) return true;
            int cost = NodeCost(n);
            He3 -= cost;
            m.Invested += cost;
            float dp = NodePower(m, n);
            Construction.Add(Construction.Kind.Upgrade, m, ModuleDefs.UpgradeTime(m.Type), cost, n.Name, () => { m.SetNode(n); Upgrades++; }).PowerAdd = dp;   // v066 · v132
            return true;
        }

        // 방어 모듈 지원 갈래: 범위 안 모듈이 받는 피해 배율 (방어막·탄막 소거장 중 가장 센 것)
        public float DamageTakenMul(StationSection m)
        {
            float red = 0f;
            foreach (StationSection s in Sections)
            {
                TechNode n = s.Node;
                if (n == null || (n.Gimmick != Gimmick.Shield && n.Gimmick != Gimmick.Bubble) || !s.Operational) continue;
                if ((s.Center - m.Center).sqrMagnitude > n.Range * n.Range) continue;
                red = Mathf.Max(red, n.V1);
            }
            return 1f - red;
        }

        // 연사 지원: 범위 안 포탑 연사 배율
        public float RateMul(StationSection m)
        {
            float add = 0f, arm = 0f;
            foreach (StationSection s in Sections)
            {
                // v130 무기고 탄약 보급: 18m 안 포탑 연사 +6~12% (연사 지원 갈래와 겹쳐 더함)
                if (s != null && s != m && s.Type == ModuleType.Armory && s.Operational && (s.Center - m.Center).sqrMagnitude < 18f * 18f)
                    arm = Mathf.Max(arm, s.Def.Rate[Mathf.Clamp(s.Level, 1, 5) - 1]);
                TechNode n = s.Node;
                if (n == null || n.Gimmick != Gimmick.RateAura || !s.Operational || s == m) continue;
                if ((s.Center - m.Center).sqrMagnitude > n.Range * n.Range) continue;
                add = Mathf.Max(add, n.V1);
            }
            return 1f + add + arm;
        }

        public int RefundOf(StationSection m) => m == null ? 0 : Mathf.FloorToInt(m.Invested * ModuleDefs.Refund * (m.State == SectionState.Wrecked ? 0.5f : 1f));

        public bool CanDismantle(StationSection m) => !Dead && m != null && !m.Def.Fixed && !m.Upgrading && m.State != SectionState.Lost && (m.Slot == null || !m.Slot.HasBuiltChildren);   // v066 강화 중엔 못 함

        public bool Dismantle(StationSection m)
        {
            if (!CanDismantle(m)) return false;   // 가장자리에 지은 모듈이 있으면 그것부터
            if (Net.Ask(NetCmd.Dismantle, m.Slot)) return true;
            He3 += RefundOf(m);
            GrayboxFx.Burst(m.Center, 3f, new Color(0.7f, 0.7f, 0.75f));
            Sfx.At("st.dismantle", m.Center);   // v052
            Unregister(m);
            m.Remove();
            return true;
        }

        public static Station Build()
        {
            var root = new GameObject("Station");
            var st = root.AddComponent<Station>();
            Material ghost = GB.Lit(new Color(0.30f, 0.36f, 0.45f));
            st.ghostMat = ghost;

            // v054 세로 줄: 사령부(원점, 사방 확장·윗면 유인 포탑·남동 에어록 + 생명선 고리) → 융합로 코어 → 궤도 테더 (아래, 해왕성 쪽)
            ModuleSlot cmdSlot = st.AddSlot("Command", ModuleSlot.CommandGeom(), true, ModuleType.Command, ghost);
            st.Command = ModuleFactory.Create(cmdSlot, ModuleType.Command);
            st.TetherAnchor = new GameObject("TetherAnchor").transform;
            st.TetherAnchor.SetParent(root.transform, false);
            st.TetherAnchor.localPosition = new Vector3(1f, 0f, -1f).normalized * (ModuleSlot.CmdApothem + 1.5f) + Vector3.down * 0.6f;   // 에어록 앞

            st.Core = st.Command;   // v066 사령부가 코어 역할
            SlotGeom cg = ModuleSlot.CoreGeom();
            ModuleSlot coreSlot = st.AddSlot("Core", cg, true, ModuleType.Core, ghost);
            st.Builder = ModuleFactory.Create(coreSlot, ModuleType.Core);   // v066 건설 모듈 (예전 융합로 코어 모델 + 작업용 기계팔)
            st.Construction = root.AddComponent<Construction>();
            st.Construction.Init(st);
            st.Place(st.AddSlot("Tether", ModuleSlot.TetherGeom(), true, ModuleType.Tether, ghost), ModuleType.Tether);

            st.LayOut(ghost, cg.Center);   // v178 추진기 · 대형 모듈 자리 · 사방 자리와 처음 모듈 = Station.Form (작전마다 다름)
            return st;
        }

        private Material ghostMat;

        private ModuleSlot AddSlot(string name, SlotGeom geom, bool isFixed, ModuleType fixedType, Material ghost, ModuleSlot parent = null)
        {
            ModuleSlot s = ModuleSlot.Create(this, name, geom, isFixed, fixedType, Slots.Count, ghost, parent);
            Slots.Add(s);
            return s;
        }

        private void Place(ModuleSlot slot, ModuleType type)
        {
            ModuleFactory.Create(slot, type).Invested = BuildCost(type);
            Expand(slot);
        }

        // 건설 비용: 테크 트리 모듈은 1단계 노드 비용
        public static int BuildCost(ModuleType type)
        {
            TechNode root = TechTree.Root(type);
            int c = ProjectN.Upgrades.Price(root != null ? root.Cost : ModuleDefs.Get(type).Build);
            return Mathf.CeilToInt(c * (type == ModuleType.AuxPower ? Stages.Now.AuxCost : 1f) * ThreatLevel.Cost);   // v178 정전 = 발전 반값 · v063 정비형 '현장 건설' 할인
        }
    }
}
