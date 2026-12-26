using System.Collections.Generic;

namespace ProjectN
{
    // v054 Command 사령부(맨 위, 사방 확장 · 탑승) · Hangar 격납고(v059 사령부 대각 특수 자리, 1기) · Manned* 유인 포탑 3종(사령부 윗면, 1기)
    //  v064 대형 모듈 3종 (격납고와 같은 크기 · 같은 특수 자리, 종류마다 1기): Armory 전술 무기고 · DomeShield 궤도 위상 방벽 · DroneBay 무인 드론 출격 베이 — v130 무기고는 일반 모듈로 내림
    public enum ModuleType { Core, Tether, Thruster, Interceptor, Defense, RobotArm, Command, Hangar, MannedMissile, MannedGatling, MannedRail, Armory, DomeShield, DroneBay, AuxPower }
    //  v066 Core = 건설 모듈 (예전 융합로 코어 모델 + 작업용 기계팔, 사령부 아래) · 동력 공급·패배 판정은 사령부가 이어받음 · AuxPower 보조 발전 모듈

    // 모듈 한 종류의 수치 (배열은 Lv1~Lv5)
    public class ModuleDef
    {
        public ModuleType Type;
        public string Name;
        public string Desc;
        public int Build;        // 건설 비용 He-3 (테더는 잃었을 때 다시 짓는 비용)
        public int[] Upgrade;    // Lv2~Lv5로 올리는 비용
        public float[] Hp;
        public float[] Power;    // 쓰는 동력 (코어는 만드는 동력)
        public float[] Stat;     // 테더 He-3/초 · 추진기 궤도%/초 · 요격·방어 한 발 피해 · 로봇팔 수리/초
        public float[] Range;    // 요격·방어 사거리 (m)
        public float[] Rate;     // 요격·방어 초당 발사
        public int Priority;     // 동력이 모자라면 숫자 큰 것부터 꺼짐
        public bool Fixed;       // 코어·테더: 정해진 자리, 해체 불가
    }

    // 그레이박스 임시 수치표 (나중에 시트/CSV로 옮김)
    public static class ModuleDefs
    {
        public const int MaxLevel = 5;           // v016: 3→5 (자원·동력이 빡빡하다는 피드백)
        public static int MaxLevelOf(ModuleType t) => IsManned(t) ? MannedMaxLevel : IsLarge(t) ? LargeMaxLevel : MaxLevel;   // v060 유인 포탑은 3단계까지 · v066 대형 모듈도 3단계
        public const int MannedMaxLevel = 3, LargeMaxLevel = 3;
        public static float StartHe3 => Tuning.StartHe3;   // v066 250 → 180 · v108 CSV tuning
        // v042 궤도 감소 = 테더 대기 항력(Lv별) + 척추 모듈 수 × 0.14 + 곁가지 포드 수 × 0.08 (%/초, v040 개편안). 예전 고정 1.0
        public static readonly float[] TetherDrag = { 0.55f, 0.65f, 0.80f, 0.95f, 1.10f };
        public const float SpineMass = 0.14f, PodMass = 0.08f;
        // v042 잉여 추력 보너스: 고도 100%에서 남는 추력 0.5%/초마다 데브리 충돌 피해 -5% (최대 -15%)
        public const float SurplusStep = 0.5f, SurplusCut = 0.05f, SurplusMax = 0.15f;
        // v042 코어 손상 출력: 내구도 60% 이상은 그대로, 그 아래는 최저 60%까지 줄어듦
        public static float CorePowerMul(float hp01) => hp01 >= 0.6f ? 1f : UnityEngine.Mathf.Lerp(0.6f, 1f, hp01 / 0.6f);
        public const float ChunkImpact = 75f;      // 트리톤 덩어리가 부딪혀 주는 피해 × 크기 (v015 조정서: 90→75)
        public const float Refund = 0.5f;          // 해체 때 돌려받는 비율 (잔해면 절반)

        public static readonly ModuleType[] Buildable = { ModuleType.Interceptor, ModuleType.Defense, ModuleType.RobotArm, ModuleType.AuxPower, ModuleType.Armory };   // v066 보조 발전 · v130 무기고 (대형 → 일반)
        public static readonly ModuleType[] Manned = { ModuleType.MannedMissile, ModuleType.MannedGatling, ModuleType.MannedRail };   // v054 사령부 윗면 자리
        public static bool IsManned(ModuleType t) => t == ModuleType.MannedMissile || t == ModuleType.MannedGatling || t == ModuleType.MannedRail;
        public static readonly ModuleType[] Large = { ModuleType.Hangar, ModuleType.DomeShield, ModuleType.DroneBay };   // v130 무기고는 일반 모듈로 (사용자: 대형 자리에서 선호도가 가장 낮음)   // v064 특수 자리 (남서·북동) 대형 모듈
        public static bool IsLarge(ModuleType t) => t == ModuleType.Hangar || t == ModuleType.DomeShield || t == ModuleType.DroneBay;
        public const float HangarMass = 0.2f, MannedMass = 0.08f;
        // v066 대형 모듈 궤도 감소 (종류·레벨별)
        public static float LargeDrag(ModuleType t, int lv)
        {
            int i = UnityEngine.Mathf.Clamp(lv, 1, 3) - 1;
            switch (t)
            {
                case ModuleType.DroneBay: return new[] { 0.35f, 0.40f, 0.45f }[i];
                case ModuleType.DomeShield: return new[] { 0.38f, 0.43f, 0.48f }[i];
                case ModuleType.Armory: return new[] { 0.32f, 0.36f, 0.40f }[i];
                default: return new[] { 0.34f, 0.40f, 0.46f }[i];
            }
        }
        // v066 건설 시간 (초, Lv1 건설 모듈 기준): 건설 · 강화
        public static float BuildTime(ModuleType t) => IsLarge(t) ? 20f : IsManned(t) ? 14f : 10f;
        public static float UpgradeTime(ModuleType t) => IsLarge(t) ? 14f : IsManned(t) ? 10f : t == ModuleType.Thruster ? 5f : ModuleDefs.Get(t).Fixed ? 10f : 7f;   // v069 추진기 5초 (급할 때 대응)
        public const float AuxAttachTime = 6f;   // v054 궤도 감소 (척추 모듈 0.14 기준) — 시작 추진기 4기(1.40)로 둘 다 지어도 버팀

        private static readonly Dictionary<ModuleType, ModuleDef> defs = new Dictionary<ModuleType, ModuleDef>
        {
            // v066 건설 모듈: 예전 융합로 코어 자리·모델 + 작업용 기계팔. 동력을 씀 · Stat = 동시 작업 칸 · Rate = 작업 속도 배율 · 부서지면 잔해로만 남음(모든 공사 정지)
            { ModuleType.Core, new ModuleDef {
                Type = ModuleType.Core, Name = "건설 모듈", Desc = "작업용 기계팔로 모듈 건설·강화. 레벨이 오르면 확장 범위·동시 작업·속도가 늘어남. 잔해가 되면 건설이 멈춤",
                Upgrade = new[] { 180, 280, 420, 600 }, Hp = new[] { 600f, 800f, 1050f, 1350f, 1700f }, Power = new[] { 15f, 25f, 35f, 50f, 65f },
                Stat = new[] { 1f, 1f, 1f, 2f, 2f }, Rate = new[] { 1f, 1.2f, 1.4f, 1.5f, 1.8f }, Priority = 0, Fixed = true } },
            { ModuleType.Tether, new ModuleDef {
                Type = ModuleType.Tether, Name = "궤도 테더", Desc = "행성 대기를 빨아들여 He-3 채취",
                Build = 200, Upgrade = new[] { 160, 270, 400, 600 }, Hp = new[] { 300f, 360f, 420f, 480f, 540f }, Power = new[] { 12f, 14f, 16f, 18f, 20f },   // v066 비용 ↑ · 채취 ↓
                Stat = new[] { 2.5f, 3.5f, 5f, 7f, 9.5f }, Priority = 1, Fixed = true } },
            { ModuleType.Thruster, new ModuleDef {
                Type = ModuleType.Thruster, Name = "궤도 추진기", Desc = "테더 둘레 4개. 아래로 분사해 궤도 고도를 지킴",
                Build = 60, Upgrade = new[] { 50, 80, 120, 170 }, Hp = new[] { 180f, 220f, 260f, 300f, 340f }, Power = new[] { 4f, 5f, 6f, 7f, 8f },
                Stat = new[] { 0.50f, 0.68f, 0.88f, 1.10f, 1.35f }, Priority = 0, Fixed = true } },   // v042 개당 추력 · v069 상향 (4기 2.0~5.4, 예전 1.4~4.2)
            { ModuleType.Defense, new ModuleDef {
                Type = ModuleType.Defense, Name = "방어 모듈", Desc = "데브리·적 투사체를 막음. 능동 요격 / 감속장 / 방어막 갈래 (수치는 TechTree)",
                Build = 100, Upgrade = new[] { 90, 140, 200, 280 }, Hp = new[] { 250f, 300f, 350f, 400f, 450f }, Power = new[] { 18f, 24f, 30f, 36f, 42f },
                Stat = new[] { 5f, 7f, 9f, 11f, 13f }, Range = new[] { 38f, 42f, 46f, 50f, 54f }, Rate = new[] { 10f, 12f, 14f, 16f, 18f }, Priority = 2 } },
            { ModuleType.Interceptor, new ModuleDef {
                Type = ModuleType.Interceptor, Name = "요격 모듈", Desc = "데브리와 적을 쏘아 부수는 포탑. 속사 · 입자 · 제압 · 가속 · 유도탄 다섯 줄기 (수치는 TechTree)",
                Build = 120, Upgrade = new[] { 100, 160, 230, 320 }, Hp = new[] { 250f, 300f, 350f, 400f, 450f }, Power = new[] { 20f, 26f, 32f, 38f, 44f },
                Stat = new[] { 22f, 28f, 34f, 40f, 46f }, Range = new[] { 75f, 85f, 95f, 105f, 115f }, Rate = new[] { 2.5f, 3f, 3.5f, 4f, 4.5f }, Priority = 3 } },
            // v054 사령부: 탑승(정거장 운용) · 사방 확장의 뿌리 · 윗면 유인 포탑 자리. 부서지면 잔해로 남음(떨어져 나가지 않음). 강화 = OR-10N·슈트 강화 해금(v055)
            { ModuleType.Command, new ModuleDef {
                Type = ModuleType.Command, Name = "사령부", Desc = "정거장의 심장: 동력 공급 · 탑승해 운용 · 사방 확장 · 윗면 대형 포탑. 부서지면 끝. 강화하면 동력 ↑ · OR-10N·슈트 강화 해금",
                Upgrade = new[] { 200, 320, 480, 650 }, Hp = new[] { 900f, 1050f, 1200f, 1350f, 1500f }, Power = new[] { 140f, 220f, 320f, 440f, 580f },   // v066 예전 코어의 동력 공급
                Priority = -1, Fixed = true } },
            // v054 격납고: 주인공 기체 HERO01 (출격하면 정거장 둘레를 돌며 적을 쏨, 에너지가 바닥나면 돌아와 충전). Stat = 기체 초당 피해
            { ModuleType.Hangar, new ModuleDef {
                Type = ModuleType.Hangar, Name = "격납고", Desc = "주인공 기체 HERO01 격납. 즉시 출격 = 오토 파일럿 호위 · 탑승 출격(D) = 직접 조종 (사령부 대각 특수 모듈 자리, 1기)",
                Build = 380, Upgrade = new[] { 300, 450, 450, 450 }, Hp = new[] { 700f, 900f, 1100f, 1100f, 1100f }, Power = new[] { 24f, 32f, 40f, 40f, 40f },   // v066 3단계 (예전 Lv1·3·5) · 강화 비용 ↑
                Stat = new[] { 40f, 66f, 100f, 100f, 100f }, Range = new[] { 110f, 130f, 150f, 150f, 150f }, Priority = 3 } },
            // v064 대형 모듈 3종 (특수 자리 2곳에 4종 중 둘, 종류마다 1기)
            //  무기고: Stat = 보급 재사용 대기(초) · 방벽: Stat = 실드 용량 · Rate = 초당 회복 · 드론 베이: Stat = 드론 레이저 초당 피해 · Range = 출격 반경 · Rate = 드론 하나 수리/초
            { ModuleType.Armory, new ModuleDef {
                Type = ModuleType.Armory, Name = "전술 무기고", Desc = "선외 활동 정비 거점. 20m 안에서 탄약 자동 보충 · 겨누고 F = 상점 · 18m 안 포탑 연사 증가 · 여럿 지을 수 있음",
                Build = 140, Upgrade = new[] { 120, 170, 230, 300 }, Hp = new[] { 320f, 380f, 440f, 500f, 560f }, Power = new[] { 8f, 10f, 12f, 14f, 16f },   // v130 대형(320 · 750) → 일반 · 5단계
                Stat = new[] { 0f, 0.08f, 0.15f, 0.2f, 0.25f }, Range = new[] { 0f, 10f, 20f, 30f, 40f }, Rate = new[] { 0.06f, 0.07f, 0.08f, 0.1f, 0.12f }, Priority = 4 } },   // Stat = 상점 할인 · Range = 생명선 +m · Rate = 18m 안 포탑 연사 +
            { ModuleType.DomeShield, new ModuleDef {
                Type = ModuleType.DomeShield, Name = "궤도 위상 방벽", Desc = "정거장 위쪽 반구 전체에 돔 실드 전개. 위에서 날아드는 데브리·적 탄·광선을 실드가 대신 받음 · 깨지면 잠시 뒤 다시 전개 (특수 자리, 1기)",
                Build = 380, Upgrade = new[] { 300, 420, 420, 420 }, Hp = new[] { 1000f, 1375f, 1750f, 1750f, 1750f }, Power = new[] { 65f, 85f, 110f, 110f, 110f },   // v066 3단계 · 반지름 42m 고정
                Stat = new[] { 1400f, 2200f, 3200f, 3200f, 3200f }, Rate = new[] { 35f, 55f, 80f, 80f, 80f }, Range = new[] { 18f, 15f, 12f, 12f, 12f }, Priority = 2 } },   // Range = 붕괴 뒤 재전개(초)
            { ModuleType.DroneBay, new ModuleDef {
                Type = ModuleType.DroneBay, Name = "무인 드론 출격 베이", Desc = "자율 요격 드론 자동 사출. 방공(적 탄·데브리 요격) / 수리(다친 모듈) · 배터리가 닳으면 돌아와 충전, 잃으면 새로 보충 (특수 자리, 1기)",
                Build = 360, Upgrade = new[] { 280, 400, 400, 400 }, Hp = new[] { 700f, 900f, 1100f, 1100f, 1100f }, Power = new[] { 26f, 34f, 42f, 42f, 42f },   // v066 3단계
                Stat = new[] { 14f, 22f, 33f, 33f, 33f }, Range = new[] { 110f, 130f, 150f, 150f, 150f }, Rate = new[] { 4f, 6f, 10f, 10f, 10f }, Priority = 3 } },
            // v054 유인 포탑 3종 (사령부 윗면 1기). v056 사람이 안 타면 수납(캐노피 열림·포드 접힘, 쏘지 않음) · 탑승해야 전개·사격
            //  미사일: Stat × 0.4 = 한 발 피해 (v058 18발 일제 사격) · Rate = 재장전(초) · Range / 개틀링: Stat = 한 발 · Rate = 초당 / 레일건: Stat = 한 발(관통) · Rate = 간격(초)
            { ModuleType.MannedMissile, new ModuleDef {
                Type = ModuleType.MannedMissile, Name = "다중 추적 미사일 포탑", Desc = "3×3 포드 두 개. 조준점 둘레 원 안의 표적을 저절로 잠그고, 좌클릭하면 18발을 나눠 쏟아부음 (범위 피해) · 직접 타면 사거리 제한 없음",
                Build = 420, Upgrade = new[] { 320, 600, 600, 600 }, Hp = new[] { 650f, 850f, 1050f, 1050f, 1050f }, Power = new[] { 28f, 36f, 44f, 44f, 44f },   // v060 3단계 (예전 Lv1·3·5)
                Stat = new[] { 55f, 75f, 100f, 100f, 100f }, Range = new[] { 150f, 170f, 190f, 190f, 190f }, Rate = new[] { 6f, 5f, 4f, 4f, 4f }, Priority = 3 } },
            { ModuleType.MannedGatling, new ModuleDef {
                Type = ModuleType.MannedGatling, Name = "실탄 탄막 포탑", Desc = "쌍열 개틀링. 초당 40~60발 예광탄 탄막으로 데브리·적·미사일을 쓸어 냄 · 직접 타면 사거리 제한 없음",
                Build = 380, Upgrade = new[] { 300, 560, 560, 560 }, Hp = new[] { 700f, 900f, 1100f, 1100f, 1100f }, Power = new[] { 26f, 34f, 42f, 42f, 42f },   // v060 3단계 · 유효 사거리 150m부터
                Stat = new[] { 3.5f, 4.5f, 5.8f, 5.8f, 5.8f }, Range = new[] { 150f, 160f, 170f, 170f, 170f }, Rate = new[] { 40f, 50f, 60f, 60f, 60f }, Priority = 3 } },   // v110 탄막: 초당 14~22 → 40~60발 · 초당 피해 112~275 → 140~348 (+25%)
            { ModuleType.MannedRail, new ModuleDef {
                Type = ModuleType.MannedRail, Name = "대구경 레일건 포탑", Desc = "긴 쌍레일 포신. 1.5초 충전 뒤 일직선 위를 모두 관통 (큰 적·보스 먼저) · 직접 타면 사거리 제한 없음",
                Build = 460, Upgrade = new[] { 340, 640, 640, 640 }, Hp = new[] { 600f, 800f, 1000f, 1000f, 1000f }, Power = new[] { 32f, 40f, 48f, 48f, 48f },   // v060 3단계
                Stat = new[] { 380f, 540f, 720f, 720f, 720f }, Range = new[] { 260f, 290f, 320f, 320f, 320f }, Rate = new[] { 5f, 4.2f, 3.5f, 3.5f, 3.5f }, Priority = 3 } },
            { ModuleType.RobotArm, new ModuleDef {
                Type = ModuleType.RobotArm, Name = "로봇팔 모듈", Desc = "가장 많이 다친 모듈을 자동 수리",
                Build = 90, Upgrade = new[] { 70, 110, 160, 220 }, Hp = new[] { 200f, 240f, 280f, 320f, 360f }, Power = new[] { 8f, 10f, 12f, 14f, 16f },
                Stat = new[] { 8f, 12f, 16f, 21f, 27f }, Priority = 4 } },
            // v066 보조 발전 모듈: 축전 셀 8기. 동력을 쓰지 않고 정거장 동력 공급을 늘림 (Stat = 공급량)
            { ModuleType.AuxPower, new ModuleDef {
                Type = ModuleType.AuxPower, Name = "보조 발전 모듈", Desc = "축전 셀 8기. 정거장 동력 공급을 늘림 (동력을 쓰지 않음)",
                Build = 140, Upgrade = new[] { 110, 170, 240, 330 }, Hp = new[] { 220f, 260f, 300f, 340f, 380f }, Power = new[] { 0f, 0f, 0f, 0f, 0f },
                Stat = new[] { 40f, 60f, 85f, 115f, 150f }, Priority = -1 } },
        };

        public static ModuleDef Get(ModuleType t) => defs[t];
    }

    // ── 요격·방어 모듈 테크 트리 (Project_D 포탑 트리를 정거장에 맞게 고침, 익살 포탑은 뺌) ──
    //  요격(v014): 소총 포탑에서 세 갈래 — 소총 강화(SMG·정밀) / 중화기 포탑으로 / 저격 포탑으로, 각각 Project_D 트리 그대로 (4단계까지)
    //  방어: 근접 방어 → 능동 요격(레이저·요격 미사일) / 감속장(시간 왜곡·전기장) / 방어막(탄막 소거·연사 지원)
    //  v131 방어 4단계 (사용자: 방어 모듈이 요격보다 너무 약하고 단계도 적음 → 4단계 갈래 추가): 3단계마다 하나씩 — 다중 레이저 · 다탄두 요격 · 정지장 · 뇌격장 · 반사장 · 과부하 방송
    //   V3 (방어 기관포·미사일) = 동시에 쏘는 표적 수 (2) · V3 (전기장) = 충격 간격(초, 0이면 3초)
    //  방어 모듈은 데브리·적 투사체만 막음 (적대 세력은 공격하지 않음). 수리는 로봇팔 몫이라 지원 갈래에 넣지 않음
    public enum Gimmick
    {
        None, Multi, Splash, Pierce, Execute, Laser, Missile, SlowField, ShockField, Shield, Bubble, RateAura,
        SpinUp, Pellets, PierceCharge, Mark, Burn, Flamer, Cluster, Sticky, Barrage, AirStrike, Smoke, PierceN, Trinity, HeadHunter,
    }
    // 요격 발사 연출 (Project_D 포탑 무기): 총구 화염·탄·탄피
    public enum FireStyle { Rifle, Smg, Minigun, Shotgun, Precision, Rail, MG, Gatling, Flamer, Grenade, Sniper, Mortar }
    public enum DeviceKind { Rifle, Gun, Field, Aura }

    public class TechNode
    {
        public string Code, Parent;
        public ModuleType Type;
        public int Tier;
        public string Name, Desc, From;   // From: Project_D 원본
        public int Cost;                  // 1단계는 건설 비용, 그다음은 이 단계로 올리는 비용
        public float Hp, Power, Range, Rate, Damage;
        public Gimmick Gimmick;
        public float V1, V2;              // 기믹 값 (아래 설명 참고)
        public bool ChunksFirst;
        public DeviceKind Device;
        public int Variant;               // 방어 외형: 0 기관포 · 1 레이저 · 2 미사일
        // v158 화면에 보이는 초당 피해: 기믹까지 모두 맞았을 때 (회전 = 최고 연사 · 파편·동시 표적·다연장 = 합계 · 축전 = 평균 · 분열·화상·전류 포함)
        public float Dps
        {
            get
            {
                float d = Rate * Damage;
                switch (Gimmick)
                {
                    case Gimmick.SpinUp: return d * (1f + V1);
                    case Gimmick.Pellets: return d * V1;
                    case Gimmick.Multi: return d * (1f + V1);
                    case Gimmick.Barrage:
                    case Gimmick.AirStrike: return d * 2.2f;   // 뒤따르는 두 발은 60%씩
                    case Gimmick.PierceCharge: return V2 > 0f ? d * (V2 - 1f + V3) / V2 : d;
                    case Gimmick.Burn: return d + V1;
                    case Gimmick.Flamer: return d + V2;
                    case Gimmick.Cluster: return d * (1f + V1 * V2 * (1f + V3 * 0.4f));
                    case Gimmick.Sticky: return d + V3;
                }
                return d;
            }
        }
        // 한 번에 쏘는 표적 수
        public int Targets => Gimmick == Gimmick.Multi ? 1 + UnityEngine.Mathf.RoundToInt(V1) : Gimmick == Gimmick.Barrage || Gimmick == Gimmick.AirStrike ? 3 : Type == ModuleType.Defense && V3 >= 2f ? UnityEngine.Mathf.RoundToInt(V3) : 1;
        public float V3, V4;              // v158 V4 = 5단계 덤 (탄막: 유도탄 요격 · 관통 파편: 더 뚫는 수 · 과충전: 굵은 빔 반경 m · 통합 지시: 함께 겨눔)
        // 요격: 줄기·발사 연출 (모델 = Resources/Turret/T/<Code>.json)
        public string Branch;             // v151 시작 · 속사 · 입자 · 제압 · 가속 · 유도탄
        public FireStyle Fire;
        public bool Shell;                // 날아가는 포탄 (유탄·박격포)
        public float SplashR, SplashMul;  // 포탄 폭발 반경(m) · 피해 비율
        public float MinRange;            // 이보다 가까우면 못 쏨 (박격포)
        public float SuppressSlow, SuppressTime;   // 맞으면 감속 (기관총 제압)
        public float ChunkMul = 1f;       // 트리톤 덩어리 피해 배율 (대물 저격)
    }

    public static class TechTree
    {
        public static readonly List<TechNode> All = new List<TechNode>
        {
            // v159 사거리 요격 약 1.35배 · 방어 약 1.3배 (사용자 12-25) + 큰 적은 겉면까지 거리
            // ── 요격 모듈 37종 · v151 줄기 다섯 · v158 모든 줄기가 5단계에서 끝나고 단계마다 드는 He-3도 같음 (건설 120 · 72 · 100 · 120 · 180 = 592) ──
            new TechNode { Code = "TR010", Type = ModuleType.Interceptor, Tier = 1, Name = "요격 기관포", Desc = "기본 단일 사격 (어디에나 무난)", Branch = "시작", Fire = FireStyle.Rifle, Cost = 120, Hp = 250f, Power = 20f, Range = 100f, Rate = 2.5f, Damage = 22f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR011", Parent = "TR010", Type = ModuleType.Interceptor, Tier = 2, Name = "쌍열 속사포", Desc = "가까이 온 작은 데브리·드론을 아주 빠르게", Branch = "속사", Fire = FireStyle.Smg, Cost = 72, Hp = 250f, Power = 26f, Range = 82f, Rate = 7.5f, Damage = 9.6f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0111", Parent = "TR011", Type = ModuleType.Interceptor, Tier = 3, Name = "회전 속사포", Desc = "계속 쏘면 연사가 빨라짐 (3초에 최대 +65%)", Branch = "속사", Fire = FireStyle.Minigun, Cost = 100, Hp = 300f, Power = 34f, Range = 82f, Rate = 7.5f, Damage = 10.56f, Gimmick = Gimmick.SpinUp, V1 = 0.65f, V2 = 3f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0111X", Parent = "TR0111", Type = ModuleType.Interceptor, Tier = 4, Name = "고속 회전 속사포", Desc = "포신 여덟: 1.5초 만에 최고 연사 (최대 +90%)", Branch = "속사", Fire = FireStyle.Minigun, Cost = 120, Hp = 360f, Power = 38f, Range = 86f, Rate = 7.5f, Damage = 10.8f, Gimmick = Gimmick.SpinUp, V1 = 0.9f, V2 = 1.5f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0111Y", Parent = "TR0111X", Type = ModuleType.Interceptor, Tier = 5, Name = "탄막 속사포", Desc = "회전 포신 두 벌 (최대 +120%) · 날아오는 적 유도탄도 먼저 쏘아 떨어뜨림", Branch = "속사", Fire = FireStyle.Minigun, Cost = 180, Hp = 540f, Power = 46f, Range = 92f, Rate = 7.5f, Damage = 11.5f, Gimmick = Gimmick.SpinUp, V1 = 1.2f, V2 = 1.5f, V4 = 1f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0112", Parent = "TR011", Type = ModuleType.Interceptor, Tier = 3, Name = "확산 파편포", Desc = "파편 5발을 부채꼴로 + 맞은 데브리를 밀어냄", Branch = "속사", Fire = FireStyle.Shotgun, Cost = 100, Hp = 300f, Power = 32f, Range = 56f, Rate = 3.38f, Damage = 7.68f, Gimmick = Gimmick.Pellets, V1 = 5f, V2 = 28f, V3 = 8f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0112X", Parent = "TR0112", Type = ModuleType.Interceptor, Tier = 4, Name = "중파편포", Desc = "파편 7발 + 더 세게 밀어냄", Branch = "속사", Fire = FireStyle.Shotgun, Cost = 120, Hp = 360f, Power = 38f, Range = 60f, Rate = 3.2f, Damage = 7.6f, Gimmick = Gimmick.Pellets, V1 = 7f, V2 = 27f, V3 = 10f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0112Y", Parent = "TR0112X", Type = ModuleType.Interceptor, Tier = 5, Name = "관통 파편포", Desc = "파편 9발이 저마다 하나를 뚫고 뒤의 것까지 맞힘", Branch = "속사", Fire = FireStyle.Shotgun, Cost = 180, Hp = 540f, Power = 46f, Range = 66f, Rate = 3.2f, Damage = 8f, Gimmick = Gimmick.Pellets, V1 = 9f, V2 = 26f, V3 = 10f, V4 = 1f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR012", Parent = "TR010", Type = ModuleType.Interceptor, Tier = 2, Name = "입자포", Desc = "멀리서 정확하게 (가속관 + 냉각 지느러미)", Branch = "입자", Fire = FireStyle.Precision, Cost = 72, Hp = 250f, Power = 26f, Range = 130f, Rate = 2f, Damage = 27.2f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0121", Parent = "TR012", Type = ModuleType.Interceptor, Tier = 3, Name = "관통 입자포", Desc = "일직선 위 데브리를 모두 관통 (지날 때마다 -20%)", Branch = "입자", Fire = FireStyle.Rail, Cost = 100, Hp = 300f, Power = 32f, Range = 130f, Rate = 2f, Damage = 27.2f, Gimmick = Gimmick.Pierce, V1 = 0.2f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0121X", Parent = "TR0121", Type = ModuleType.Interceptor, Tier = 4, Name = "축전 입자포", Desc = "관통 + 3발마다 굵은 대형 빔 (피해 2.5배)", Branch = "입자", Fire = FireStyle.Rail, Cost = 120, Hp = 375f, Power = 40f, Range = 130f, Rate = 2f, Damage = 27.2f, Gimmick = Gimmick.PierceCharge, V1 = 0.2f, V2 = 3f, V3 = 2.5f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0121Y", Parent = "TR0121X", Type = ModuleType.Interceptor, Tier = 5, Name = "과충전 입자포", Desc = "뚫어도 약해지지 않음 · 3발마다 반경 3.5m를 쓸고 가는 굵은 빔 (피해 3배)", Branch = "입자", Fire = FireStyle.Rail, Cost = 180, Hp = 540f, Power = 46f, Range = 136f, Rate = 2f, Damage = 32f, Gimmick = Gimmick.PierceCharge, V1 = 0f, V2 = 3f, V3 = 3f, V4 = 3.5f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0122", Parent = "TR012", Type = ModuleType.Interceptor, Tier = 3, Name = "표적 지시기", Desc = "맞은 데브리에 4초 표식: 모든 포탑에게 받는 피해 +30%", Branch = "입자", Fire = FireStyle.Precision, Cost = 100, Hp = 300f, Power = 32f, Range = 130f, Rate = 2f, Damage = 35.36f, Gimmick = Gimmick.Mark, V1 = 0.3f, V2 = 4f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0122X", Parent = "TR0122", Type = ModuleType.Interceptor, Tier = 4, Name = "광역 표적 지시기", Desc = "표식을 한 번에 셋까지 (둘레 18m) · 5초 · 받는 피해 +35%", Branch = "입자", Fire = FireStyle.Precision, Cost = 120, Hp = 360f, Power = 38f, Range = 138f, Rate = 2f, Damage = 37f, Gimmick = Gimmick.Mark, V1 = 0.35f, V2 = 5f, V3 = 3f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0122Y", Parent = "TR0122X", Type = ModuleType.Interceptor, Tier = 5, Name = "통합 표적 지시기", Desc = "다섯까지 · 6초 · +45% · 다른 요격 모듈도 표식이 찍힌 것부터 쏨", Branch = "입자", Fire = FireStyle.Precision, Cost = 180, Hp = 540f, Power = 46f, Range = 146f, Rate = 2f, Damage = 40f, Gimmick = Gimmick.Mark, V1 = 0.45f, V2 = 6f, V3 = 5f, V4 = 1f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR020", Parent = "TR010", Type = ModuleType.Interceptor, Tier = 2, Name = "쌍열 중기관포", Desc = "몸통 밖 좌우의 포를 번갈아 사격 (몰려오는 무리)", Branch = "제압", Fire = FireStyle.MG, Cost = 72, Hp = 300f, Power = 26f, Range = 90f, Rate = 6f, Damage = 9f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR021", Parent = "TR020", Type = ModuleType.Interceptor, Tier = 3, Name = "제압 기관포", Desc = "맞은 데브리 1.2초 20% 감속", Branch = "제압", Fire = FireStyle.MG, Cost = 100, Hp = 300f, Power = 32f, Range = 90f, Rate = 8.1f, Damage = 10.35f, SuppressSlow = 0.2f, SuppressTime = 1.2f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0211", Parent = "TR021", Type = ModuleType.Interceptor, Tier = 4, Name = "이중 조준 기관포", Desc = "표적 2개를 동시에 사격 (감속 유지)", Branch = "제압", Fire = FireStyle.Gatling, Cost = 120, Hp = 360f, Power = 38f, Range = 90f, Rate = 8.1f, Damage = 10.35f, Gimmick = Gimmick.Multi, V1 = 1f, SuppressSlow = 0.2f, SuppressTime = 1.2f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0211X", Parent = "TR0211", Type = ModuleType.Interceptor, Tier = 5, Name = "사중 조준 기관포", Desc = "표적 4개를 동시에 사격 (감속 유지)", Branch = "제압", Fire = FireStyle.Gatling, Cost = 180, Hp = 648f, Power = 52f, Range = 94f, Rate = 8.1f, Damage = 7.2f, Gimmick = Gimmick.Multi, V1 = 3f, SuppressSlow = 0.2f, SuppressTime = 1.2f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0212", Parent = "TR021", Type = ModuleType.Interceptor, Tier = 4, Name = "테르밋 기관포", Desc = "산소 없이도 타는 탄: 초당 18, 3초", Branch = "제압", Fire = FireStyle.MG, Cost = 120, Hp = 360f, Power = 38f, Range = 90f, Rate = 8.1f, Damage = 11.9f, Gimmick = Gimmick.Burn, V1 = 18f, V2 = 3f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0212X", Parent = "TR0212", Type = ModuleType.Interceptor, Tier = 5, Name = "플라스마 분사포", Desc = "원뿔(40°) 안을 이온 기체로 녹임 + 초당 24 (3초)", Branch = "제압", Fire = FireStyle.Flamer, Cost = 180, Hp = 540f, Power = 46f, Range = 70f, Rate = 8.1f, Damage = 11.9f, Gimmick = Gimmick.Flamer, V1 = 40f, V2 = 24f, V3 = 3f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR022", Parent = "TR020", Type = ModuleType.Interceptor, Tier = 3, Name = "근접신관 유탄포", Desc = "표적 곁에서 터짐: 반경 7m에 70% 피해", Branch = "제압", Fire = FireStyle.Grenade, Cost = 100, Hp = 300f, Power = 32f, Range = 95f, Rate = 0.66f, Damage = 63f, Gimmick = Gimmick.Splash, Shell = true, SplashR = 7f, SplashMul = 0.7f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0221", Parent = "TR022", Type = ModuleType.Interceptor, Tier = 4, Name = "분열탄 발사기", Desc = "터진 뒤 작은 탄두 4개로 갈라져 터짐 (각 25%)", Branch = "제압", Fire = FireStyle.Grenade, Cost = 120, Hp = 360f, Power = 38f, Range = 95f, Rate = 0.66f, Damage = 63f, Gimmick = Gimmick.Cluster, V1 = 4f, V2 = 0.25f, Shell = true, SplashR = 7f, SplashMul = 0.7f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0221X", Parent = "TR0221", Type = ModuleType.Interceptor, Tier = 5, Name = "이단 분열탄", Desc = "작은 탄두 5개가 터지며 저마다 셋으로 또 갈라짐", Branch = "제압", Fire = FireStyle.Grenade, Cost = 180, Hp = 540f, Power = 46f, Range = 100f, Rate = 0.66f, Damage = 72f, Gimmick = Gimmick.Cluster, V1 = 5f, V2 = 0.22f, V3 = 3f, Shell = true, SplashR = 7f, SplashMul = 0.7f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0222", Parent = "TR022", Type = ModuleType.Interceptor, Tier = 4, Name = "포획 그물포", Desc = "맞은 데브리·적마다 그물이 감겨 4초 50% 감속", Branch = "제압", Fire = FireStyle.Grenade, Cost = 120, Hp = 360f, Power = 38f, Range = 95f, Rate = 0.66f, Damage = 56.7f, Gimmick = Gimmick.Sticky, V1 = 0.5f, V2 = 4f, Shell = true, SplashR = 7f, SplashMul = 0.7f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0222X", Parent = "TR0222", Type = ModuleType.Interceptor, Tier = 5, Name = "전격 그물포", Desc = "그물에 전류: 5초 60% 감속 + 초당 22 피해", Branch = "제압", Fire = FireStyle.Grenade, Cost = 180, Hp = 540f, Power = 46f, Range = 100f, Rate = 0.66f, Damage = 63f, Gimmick = Gimmick.Sticky, V1 = 0.6f, V2 = 5f, V3 = 22f, Shell = true, SplashR = 7f, SplashMul = 0.7f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR030", Parent = "TR010", Type = ModuleType.Interceptor, Tier = 2, Name = "장거리 가속포", Desc = "두 줄 레일로 멀리서 큰 덩어리부터 한 방", Branch = "가속", Fire = FireStyle.Sniper, Cost = 72, Hp = 280f, Power = 24f, Range = 150f, Rate = 0.8f, Damage = 55f, ChunksFirst = true, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR031", Parent = "TR030", Type = ModuleType.Interceptor, Tier = 3, Name = "궤도 유도탄", Desc = "표적을 따라 휘어 감: 반경 7m에 70% 피해 · 10m 안은 못 쏨", Branch = "유도탄", Fire = FireStyle.Mortar, Cost = 100, Hp = 280f, Power = 30f, Range = 190f, Rate = 0.72f, Damage = 49.5f, Gimmick = Gimmick.Splash, ChunksFirst = true, Shell = true, SplashR = 7f, SplashMul = 0.7f, MinRange = 10f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0311", Parent = "TR031", Type = ModuleType.Interceptor, Tier = 4, Name = "다연장 유도탄", Desc = "쏠 때마다 2발 더, 저마다 다른 표적으로 (각 60%)", Branch = "유도탄", Fire = FireStyle.Mortar, Cost = 120, Hp = 336f, Power = 36f, Range = 190f, Rate = 0.72f, Damage = 56.92f, Gimmick = Gimmick.Barrage, V1 = 2f, V2 = 0.6f, ChunksFirst = true, Shell = true, SplashR = 7f, SplashMul = 0.7f, MinRange = 10f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0311X", Parent = "TR0311", Type = ModuleType.Interceptor, Tier = 5, Name = "모함 화력 유도", Desc = "다연장 + 8초마다 EXODUS가 함포 5발 (표적 지시기가 찍은 것부터)", Branch = "유도탄", Fire = FireStyle.Mortar, Cost = 180, Hp = 504f, Power = 44f, Range = 200f, Rate = 0.72f, Damage = 62.62f, Gimmick = Gimmick.AirStrike, V1 = 5f, V2 = 8f, ChunksFirst = true, Shell = true, SplashR = 7f, SplashMul = 0.7f, MinRange = 10f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0312", Parent = "TR031", Type = ModuleType.Interceptor, Tier = 4, Name = "균열탄 발사대", Desc = "맞은 데브리에 금이 감: 부딪혀 주는 피해 -40% (계속)", Branch = "유도탄", Fire = FireStyle.Mortar, Cost = 120, Hp = 336f, Power = 36f, Range = 190f, Rate = 0.72f, Damage = 44.55f, Gimmick = Gimmick.Smoke, V1 = 0.4f, V2 = 4f, ChunksFirst = true, Shell = true, SplashR = 7f, SplashMul = 0.7f, MinRange = 10f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0312X", Parent = "TR0312", Type = ModuleType.Interceptor, Tier = 5, Name = "붕괴탄 발사대", Desc = "부딪혀 주는 피해 -60% · 금 간 것이 부서지면 파편이 둘레 9m에 피해 45 (이어서 터짐)", Branch = "유도탄", Fire = FireStyle.Mortar, Cost = 180, Hp = 504f, Power = 44f, Range = 200f, Rate = 0.72f, Damage = 52f, Gimmick = Gimmick.Smoke, V1 = 0.6f, V2 = 45f, V3 = 9f, ChunksFirst = true, Shell = true, SplashR = 7f, SplashMul = 0.7f, MinRange = 10f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR032", Parent = "TR030", Type = ModuleType.Interceptor, Tier = 3, Name = "중가속포", Desc = "굵은 레일. 트리톤 덩어리에 피해 +40%", Branch = "가속", Fire = FireStyle.Sniper, Cost = 100, Hp = 280f, Power = 30f, Range = 150f, Rate = 0.8f, Damage = 88f, ChunksFirst = true, ChunkMul = 1.4f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0321", Parent = "TR032", Type = ModuleType.Interceptor, Tier = 4, Name = "파쇄포", Desc = "내구도 25% 이하 데브리는 바로 부숨", Branch = "가속", Fire = FireStyle.Sniper, Cost = 120, Hp = 336f, Power = 36f, Range = 150f, Rate = 0.8f, Damage = 105.6f, Gimmick = Gimmick.Execute, V1 = 0.25f, ChunksFirst = true, ChunkMul = 1.4f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0321X", Parent = "TR0321", Type = ModuleType.Interceptor, Tier = 5, Name = "연쇄 파쇄포", Desc = "바로 부숨 30% · 부수면 다음 탄 바로 장전", Branch = "가속", Fire = FireStyle.Sniper, Cost = 180, Hp = 504f, Power = 44f, Range = 156f, Rate = 0.8f, Damage = 132f, Gimmick = Gimmick.HeadHunter, V1 = 0.3f, ChunksFirst = true, ChunkMul = 1.4f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0322", Parent = "TR032", Type = ModuleType.Interceptor, Tier = 4, Name = "관통 가속포", Desc = "뒤의 데브리 3개까지 관통 (약해지지 않음)", Branch = "가속", Fire = FireStyle.Sniper, Cost = 120, Hp = 336f, Power = 36f, Range = 150f, Rate = 0.8f, Damage = 88f, Gimmick = Gimmick.PierceN, V1 = 3f, ChunksFirst = true, ChunkMul = 1.4f, Device = DeviceKind.Rifle },
            new TechNode { Code = "TR0322X", Parent = "TR0322", Type = ModuleType.Interceptor, Tier = 5, Name = "공명 관통포", Desc = "5개까지 관통 · 지날 때마다 피해 +20%", Branch = "가속", Fire = FireStyle.Sniper, Cost = 180, Hp = 504f, Power = 44f, Range = 156f, Rate = 0.8f, Damage = 88f, Gimmick = Gimmick.Trinity, V1 = 5f, V2 = 0.2f, ChunksFirst = true, ChunkMul = 1.4f, Device = DeviceKind.Rifle },

            // ── 방어 모듈 ──
            new TechNode { Code = "DF1", Type = ModuleType.Defense, Tier = 1, Name = "근접 방어", From = "(새로)", Desc = "근접 방어 기관포(CIWS). 가까이 온 데브리를 빠르게 쏨",
                Cost = 100, Hp = 250, Power = 18, Range = 52f, Rate = 10f, Damage = 5, Device = DeviceKind.Gun },
            new TechNode { Code = "DF2A", Parent = "DF1", Type = ModuleType.Defense, Tier = 2, Name = "능동 요격", From = "(새로)", Desc = "더 멀리, 더 빠르게 요격",
                Cost = 90, Hp = 300, Power = 24, Range = 60f, Rate = 14f, Damage = 6, Device = DeviceKind.Gun },
            new TechNode { Code = "DF3A1", Parent = "DF2A", Type = ModuleType.Defense, Tier = 3, Name = "레이저 요격", From = "(새로)", Desc = "광선으로 즉시 명중",
                Cost = 140, Hp = 340, Power = 32, Range = 68f, Rate = 18f, Damage = 7, Gimmick = Gimmick.Laser, Device = DeviceKind.Gun, Variant = 1 },
            new TechNode { Code = "DF3A2", Parent = "DF2A", Type = ModuleType.Defense, Tier = 3, Name = "요격 미사일", From = "(새로)", Desc = "멀리서 미사일로 터뜨림 (반경 4m)",
                Cost = 140, Hp = 340, Power = 30, Range = 115f, Rate = 1.5f, Damage = 40, Gimmick = Gimmick.Missile, V1 = 4, V2 = 0.7f, ChunksFirst = true, Device = DeviceKind.Gun, Variant = 2 },
            new TechNode { Code = "DF2B", Parent = "DF1", Type = ModuleType.Defense, Tier = 2, Name = "감속장", From = "충격파 포탑", Desc = "범위 안 데브리를 35% 느리게",
                Cost = 90, Hp = 280, Power = 22, Range = 50f, Gimmick = Gimmick.SlowField, V1 = 0.35f, Device = DeviceKind.Field },
            new TechNode { Code = "DF3B1", Parent = "DF2B", Type = ModuleType.Defense, Tier = 3, Name = "시간 왜곡장", From = "시간 왜곡장", Desc = "범위 안 데브리를 55% 느리게",
                Cost = 140, Hp = 320, Power = 28, Range = 56f, Gimmick = Gimmick.SlowField, V1 = 0.55f, Device = DeviceKind.Field },
            new TechNode { Code = "DF3B2", Parent = "DF2B", Type = ModuleType.Defense, Tier = 3, Name = "전기장", From = "전기장", Desc = "35% 감속 + 3초마다 범위 안 모두 25 피해",
                Cost = 140, Hp = 320, Power = 30, Range = 50f, Gimmick = Gimmick.ShockField, V1 = 0.35f, V2 = 25, Device = DeviceKind.Field },
            new TechNode { Code = "DF2C", Parent = "DF1", Type = ModuleType.Defense, Tier = 2, Name = "방어막", From = "방어막", Desc = "범위 안 모듈이 받는 피해 -25%",
                Cost = 90, Hp = 300, Power = 24, Range = 14, Gimmick = Gimmick.Shield, V1 = 0.25f, Device = DeviceKind.Aura },
            new TechNode { Code = "DF3C1", Parent = "DF2C", Type = ModuleType.Defense, Tier = 3, Name = "탄막 소거장", From = "버블 실드", Desc = "피해 -30% · 가까이 온 작은 데브리·적 탄을 지움",
                Cost = 140, Hp = 340, Power = 30, Range = 14, Gimmick = Gimmick.Bubble, V1 = 0.3f, V2 = 0.9f, Device = DeviceKind.Aura },
            new TechNode { Code = "DF3C2", Parent = "DF2C", Type = ModuleType.Defense, Tier = 3, Name = "연사 지원", From = "아드레날린 방송", Desc = "범위 안 포탑 연사 +25%",
                Cost = 140, Hp = 320, Power = 28, Range = 15, Gimmick = Gimmick.RateAura, V1 = 0.25f, Device = DeviceKind.Aura },
            // ── v131 방어 4단계 ──
            new TechNode { Code = "DF4A1", Parent = "DF3A1", Type = ModuleType.Defense, Tier = 4, Name = "다중 레이저", From = "(새로)", Desc = "광선 두 줄로 두 개를 동시에 · 더 멀리",
                Cost = 220, Hp = 420, Power = 40, Range = 80f, Rate = 22f, Damage = 9, Gimmick = Gimmick.Laser, V3 = 2, Device = DeviceKind.Gun, Variant = 1 },
            new TechNode { Code = "DF4A2", Parent = "DF3A2", Type = ModuleType.Defense, Tier = 4, Name = "다탄두 요격", From = "(새로)", Desc = "미사일 두 발로 두 개를 동시에 · 폭발 반경 6m",
                Cost = 220, Hp = 420, Power = 38, Range = 140f, Rate = 1.8f, Damage = 60, Gimmick = Gimmick.Missile, V1 = 6, V2 = 0.7f, V3 = 2, ChunksFirst = true, Device = DeviceKind.Gun, Variant = 2 },
            new TechNode { Code = "DF4B1", Parent = "DF3B1", Type = ModuleType.Defense, Tier = 4, Name = "정지장", From = "(새로)", Desc = "범위 안 데브리·적 탄을 75% 느리게 · 더 넓게",
                Cost = 220, Hp = 400, Power = 36, Range = 66f, Gimmick = Gimmick.SlowField, V1 = 0.75f, Device = DeviceKind.Field },
            new TechNode { Code = "DF4B2", Parent = "DF3B2", Type = ModuleType.Defense, Tier = 4, Name = "뇌격장", From = "(새로)", Desc = "45% 감속 + 2초마다 범위 안 모두 50 피해",
                Cost = 220, Hp = 400, Power = 38, Range = 60f, Gimmick = Gimmick.ShockField, V1 = 0.45f, V2 = 50, V3 = 2, Device = DeviceKind.Field },
            new TechNode { Code = "DF4C1", Parent = "DF3C1", Type = ModuleType.Defense, Tier = 4, Name = "반사장", From = "(새로)", Desc = "피해 -40% · 0.5초마다 가까운 작은 데브리·적 탄을 지움 · 더 넓게",
                Cost = 220, Hp = 440, Power = 38, Range = 19, Gimmick = Gimmick.Bubble, V1 = 0.4f, V2 = 0.5f, Device = DeviceKind.Aura },
            new TechNode { Code = "DF4C2", Parent = "DF3C2", Type = ModuleType.Defense, Tier = 4, Name = "과부하 방송", From = "(새로)", Desc = "범위 안 포탑 연사 +40% · 더 넓게",
                Cost = 220, Hp = 400, Power = 36, Range = 21, Gimmick = Gimmick.RateAura, V1 = 0.4f, Device = DeviceKind.Aura },
        };

        public static TechNode Get(string code) => All.Find(n => n.Code == code);
        public static TechNode Root(ModuleType t) => All.Find(n => n.Type == t && n.Parent == null);
        public static List<TechNode> Children(TechNode n) => n == null ? new List<TechNode>() : All.FindAll(c => c.Parent == n.Code);
    }
}
