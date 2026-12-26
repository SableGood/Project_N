using UnityEngine;

namespace ProjectN
{
    // v108 밸런스 조절값 한곳 모음 (예전엔 코드 곳곳의 숫자) — Resources/Data의 CSV 'tuning' 표가 덮어씀 (Key = 아래 필드 이름 그대로)
    //  표 데이터(모듈 · 테크 트리 · 적 · 무기 · 함재기 · 함재기 무장)는 각 정의(ModuleDefs 등)를 BalanceData가 덮어씀
    public static class Tuning
    {
        // ── 적 시간 배율 (T분, 1분까지는 1배): 체력 1 + HpPerMin × (T-1) · 피해 1 + DmgPerMin × (T-1)
        //  v132 체력은 표준 스테이지(7분까지) 분당 25% (예전 10% · 벌어들인 화력이 필요한 화력의 3배쯤이라 너무 쉬웠음) · 그 뒤 무한 모드는 분당 LatePerMin
        public static float EnemyHpPerMin = 0.12f, EnemyHpLatePerMin = 0.08f, EnemyDmgPerMin = 0.06f;

        // ── 경제
        public static float StartHe3 = 180f;                        // 판 시작 He-3
        public static float DebrisHe3Small = 1f, DebrisHe3Chunk = 6f;   // 부순 데브리 He-3 (일반 · 트리톤 덩어리)

        // ── 함재기 스탯 공식 (속도·가속·선회·내구 = 1~5)
        public static float CraftCruiseA = 26f, CraftCruiseB = 8f;   // 순항 = A + B × 속도
        public static float CraftBoostMul = 2.6f;                    // 부스트 최고 = 순항 × (v120 1.9 → 2.6 · 사용자: 속도 차이가 극적이지 않음)
        public static float CraftBoostTime = 6f, CraftBoostRegen = 6f;   // v120 부스트 다 쓰는 초 (예전 3.5) · 빈 데서 다 차는 초 (예전 5)
        public static float CraftBoostAccel = 3f;                    // v120 부스트 중 가속 배율 (예전 1.9 · 확 치고 나가게)
        public static float CraftAccelA = 15f, CraftAccelB = 10f;    // 가속 = A + B × 가속
        public static float CraftTurnA = 15f, CraftTurnB = 25f;      // 선회(°/초) = A + B × 선회
        public static float CraftRollA = 110f, CraftRollB = 20f;     // 롤(°/초) = A + B × 선회
        public static float CraftCrashK = 3f;                        // 정거장 충돌 피해 배율 = K ÷ 내구
        public static float CraftHullHpBase = 250f;                  // 선체 체력 = Base × 내구 / 3 (v107 적 탄·데브리)
        public static float CraftDamageK = 1.3f;                     // 함재기 무장 기본 초당 피해 = 격납고 Stat × K × 무장 배율
        public static float CraftGunGimbal = 0f;                     // 고정 무장 조준 보정 (°, v106 6 → v116 0: 총알은 기수 십자로만 · 사용자: 조준이 안 맞았는데 화면 가운데로 나감)
        public static float CraftStrafe = 0.6f;                      // v116 A/D 횡이동 속도 (순항 대비)
        public static float DriftAimLead = 75f;                      // v116 Drift 조준이 기수에서 벌어질 수 있는 각 (°, 다른 기체 30)
        // v120 함재기 무장 맞히기 쉽게·타격감 (사용자: 맞추기 너무 어려움 · 투사체를 키우자)
        public static float CraftHitRadius = 6f;                     // 탄이 적 곁을 지나가면 맞는 거리 (m, + 적 크기 절반 · 예전 3)
        public static float CraftHitCast = 1.8f;                     // 즉발(산탄·아크·저격·관통·광선) 판정 굵기 (구 반지름 m · 예전 0 = 실선)
        public static float CraftAimAssist = 4f;                     // 표적 괄호의 리드 점이 기수 십자에서 이 각(°) 안이면 탄이 그 점으로 (0 = 끔)
        public static float CraftShotWidthMul = 2.2f;                // 탄 굵기 배율 (화면에서 최소 2~3점)

        // ── 고유 스킬 (v103)
        // v120 ForwardSwept 요격 일제 사격 (예전 벡터 드리프트): R 누르는 동안 앞 원 안 적·적 로켓을 하나씩 잠금 → 떼면 하나에 한 발씩 고속 요격 미사일
        public static float VolleyMaxLocks = 6f, VolleyLockTime = 0.3f, VolleyWindow = 5f, VolleyCooldown = 12f;      // 최대 잠금 · 하나 잠그는 초 · 누르고 있을 수 있는 초(넘으면 발사) · 재사용
        public static float VolleyDamageMul = 1.6f, VolleyBlast = 4f, VolleySpeed = 230f, VolleyCone = 22f;             // 한 발 피해 = 격납고 Stat × CraftDamageK × 배율 · 폭발 반경 · 미사일 속도 · 잠금 원 반각(°)
        public static float ColdCooldown = 25f, CruiseLife = 14f, CruiseDamageMul = 14f, CruiseBlast = 26f;                          // Delta 콜드 스트라이크 (피해 = 격납고 Stat × CraftDamageK × 배율)
        public static float AnchorTurnMul = 2f, AnchorShieldMul = 0.4f, AnchorRateMul = 1.5f, AnchorHeatMul = 0.6f;                 // Drift 앵커 모드
        public static float BreachTime = 5f, BreachCooldown = 12f, BreachAccelMul = 1.2f, BreachSpeedMul = 1.15f, BreachTurnMul = 0.5f, BreachBigDamage = 300f;   // Lancer 돌파

        // ── 자원 한도 (v132)
        public static float ResourceCap = 1f;      // 1 = 동력·궤도 하중이 넘치는 건설·강화를 막음 · 0 = 예전처럼 넘겨 지을 수 있음

        // ── 싱글 보완 (v109)
        public static float TacticalSlow = 0.75f;   // 전술 뷰(탑승 콘솔 · 지휘 링크) 동안 시간 배율 — 싱글만 · 1 = 끔
        public static float OrionRepair = 22f, OrionFireMul = 1.2f, OrionTurretAi = 0.8f;   // v163 OR-10N 맡기기: 자동 수리 초당 · 요격 연사 배율 · 대형 포탑 AI 화력
        public static float TurretAiMul = 0.5f;    // 유인 포탑 AI 사수 피해 배율 (사람이 안 탔을 때)

        // ── 모함 지원 (v147): 처음 부를 수 있는 초 · 포격 한 발 피해 · 반경 · 재사용 · 보급 He-3 · 수리 비율
        public static float SupFirst = 40f, SupStrikeDamage = 260f, SupStrikeRadius = 22f, SupStrikeCool = 120f, SupDropCool = 150f, SupDropHe3 = 120f, SupDropRepair = 0.25f;

        // ── 난파선 인양 (v189): 곁에 머무는 초 · 화물 하나 떼는 초 · He-3 통 하나 · 수리 자재가 고치는 비율
        public static float WreckStay = 75f, WreckCut = 2.8f, WreckHe3 = 60f, WreckRepair = 0.2f;

        // ── 모함을 지키는 작전 (v148): 모함 선체 · 도약 준비에 걸리는 초
        public static float EscortHp = 4200f, EscortJumpTime = 330f;

        // ── 멀티 인원에 맞춘 적의 양 (v198): 1명 = 1 · 보스 체력은 늘어난 양의 CrewBoss 만큼만
        public static float Crew2 = 1.5f, Crew3 = 2f, Crew4 = 2.4f, Crew5 = 2.7f, Crew6 = 3f, Crew7 = 3.2f, Crew8 = 3.4f, CrewBoss = 0.7f;
        public static float CrewPower = 0.15f, CrewThrust = 0.12f;   // v206 한 사람마다 사령부 동력 · 추진기 추력 (정거장이 넓어지는 만큼)

        // ── 함재기 출격 시간 (v113)
        public static float CraftSortieTime = 0f;  // 탄 채 출격 유지 초 (0 = 제한 없음 · 예전 90) — 자동 호위는 이것의 2/3
    }
}
