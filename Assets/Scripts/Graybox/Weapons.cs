using UnityEngine;

namespace ProjectN
{
    // 1인칭 무장 (v015, 기획 조정서 1차 5종 + v023 WP06 + v143 조정서 '전체 15종 로드맵'의 나머지 10종)
    //  - v142 플레이어는 두 정만 듦 (Loadout): 모함 '화기'에서 고르고 · 판 중엔 무기고에서 바꿈 · 1·2로 꺼냄 · R 재장전
    //  - 약점 배율: 적 약점 배율 × (무기 약점 배율 ÷ 2) — 카빈(×2.0)이 기준, 최소 1
    //  - 오사(아군 모듈 피격) 배율: 0이면 아군 모듈을 안 깎음 (절단기는 대신 수리)
    //  Shot = 날아가는 탄 (자이로젯 · 플라즈마) · Swarm = 누르는 동안 잠그고 떼면 일제 발사 · Arc = 연쇄 전격 (v143)
    public enum WeaponKind { Hitscan, Pellets, Rail, Cutter, Flare, Shot, Swarm, Arc }
    public enum Reticle { Cross, Circle, Bracket, Hex, Dot, Line, Lock, Arc }   // v024 조준점 모양: 십자 · 원(산탄 범위) · 모이는 괄호(차지) · 육각 · 점
    // v213 만든 곳 (사용자 12-26: 세 체계) — 조준점 · 총 HUD · 조준기가 저마다 다름. None = 예전 총 (예전 화면 그대로)
    public enum GunFamily { None, Civil, Army, Corp }   // 민수·작업용 · 군용 실탄 · 경쟁 기업

    public class WeaponDef
    {
        public string Code, Name, Short, Role, Desc;   // Desc = 한 줄 설명 (모함 화기 · 무기고)
        public GunFamily Family;                   // v213
        public bool Remade;                        // v224 모델을 새로 만든 기본 화기 여섯 — 무기 목록의 '새 화기' 탭에 들어감 (조준점 · HUD는 그대로)
        public float IconH = 0.42f;                // v224 무기 그림에서 총이 차지하는 높이 (그림 한 변 = 1) — 낮은 칸에 크게 넣으려고
        public bool LockRmb;                       // v213 살보: 좌클릭 = 곧게 한 발씩 · 우클릭 = 잠그고 떼면 발사
        public bool BoltAction;                    // v225 랜서: 한 발마다 장전손잡이를 당김 · 꿰뚫음 (PierceFalloff씩 약해짐)
        public bool Seeker;                        // v226 브레이커: 가운데 가까운 적을 저절로 추적·잠금(SeekTime) → 잠근 로켓은 세게 휨 · 조준하는 동안은 쏜 로켓이 조준점을 따라감
        public float SeekCone, SeekTime, LaserTurn; // 추적 원 반각(도) · 잠그는 시간(초) · 조준점 유도의 초당 꺾임(도)
        public bool Beam;                          // v213 릴레이: 전격이 총구에서 조준점까지 곧게 (휘지 않음)
        public WeaponDef Copy() => (WeaponDef)MemberwiseClone();
        public int Cost, Need = 1;                 // 무기고 값 (0 = 처음부터 가짐) · 필요한 무기고 단계
        public WeaponKind Kind;
        public float Damage, Rate, Weak = 2f, Range, FriendlyMul, Reload, ChunkMul = 1f;
        public int Mag, Pellets = 1;
        public float KnockSpeed;                   // 넉백 (m/s): 산탄은 대상 하나가 다 맞을 때의 합, 그 밖에는 발당
        public float Charge, PierceFalloff, ArmorPierce;   // 레일건: 차지(초) · 관통할 때마다 감쇄 · 정면 장갑 관통 비율
        public float Gauge, GaugeTime, GaugeRegen, RepairHps, BurnDps, BurnTime;   // 절단기
        public float MarkBonus, MarkTime;          // 마커 플레어
        public float SuppressSlow, SuppressTime;   // 맞으면 잠깐 감속 (제압) — 비율 · 초
        // v024 탄 퍼짐(블룸) = 원뿔 반각(도). 실제 탄과 조준점이 같은 값을 씀 (산탄은 6발이 퍼지는 범위)
        //  쏠 때마다 SpreadStep (SpreadLateFrom발째부터는 SpreadStepLate), 최대 SpreadMax, 초당 SpreadRecover씩 SpreadBase로 돌아옴
        public float SpreadBase, SpreadStep, SpreadStepLate, SpreadMax, SpreadRecover;
        public int SpreadLateFrom;
        public Reticle Reticle;
        // v024 반동: 총이 뒤로 차임(m) · 총구 들림(도) · 시점 튐(도, 곧 돌아옴)
        public float KickBack, KickPitch, Punch;
        // v024 1인칭 이펙트: 총구 화염 길이(m, 0 = 없음) · 연기 확률 · 탄피 (0 없음 · 1 소총탄 · 2 산탄)
        public float FlashSize, SmokeChance;
        public int Casing;
        public Color FlashTint = Color.white;
        public int TracerEvery;                    // N발마다 예광탄 (TracerAlt 색, 굵게). 0이면 모든 발이 같은 선
        public Color TracerAlt;
        public Color Tracer;
        // v039 우클릭 보조 사격 (0이면 없음): WP06 스마트 시한 신관 공중 폭발탄 — 초당 발수 · 한 발에 쓰는 탄 · 반경(m) · 피해(가운데) · 주변 배율
        public float AltRate, AltRadius, AltDamage, AltEdge = 0.7f;
        public int AltCost = 1;
        // v042 (v040 개편안 3장): 경장갑(EN01·EN06-A) 배율 · 함선 부위(EN05·06) 배율 · 거리 감쇄(From~To m에서 1 → Min) · 수리할 때 게이지 아낌 · 꺼내기 시간
        // ── v143 ──
        public float LineHalf;                     // F-8: 산탄이 퍼지는 줄의 반각(도) — 우클릭으로 가로 ↔ 세로
        public float FarFrom, FarTo, FarMul = 1f;  // G-12: 멀수록 세짐 (From m부터 → To m에서 ×FarMul)
        public float ShotSpeed, ShotTop, Homing, HomeCone;   // 날아가는 탄: 처음·끝 속도(m/s) · 초당 꺾임(도) · 조준점에서 이 각도 안의 적을 따라감
        public float BurnStack;                    // 맞을 때마다 화상이 이만큼 쌓임 (최대 BurnDps)
        public int LockMax;                        // M-6: 한 번에 잠그는 수
        public float LockEach, LockCone;           // 하나 잠그는 시간(초) · 잠금 원 반각(도)
        public float SplashR, SplashDmg;           // 맞은 곳 둘레 폭발
        public int ChainN;                         // E-5: 옮겨 붙는 수
        public float ChainMul, ChainRange, FeedTime;   // 옮길 때마다 피해 배율 · 옮겨 붙는 거리 · 아군 모듈 비상 급전(초)
        public float Execute;                      // RH-357: 체력이 이 비율 아래면 즉사 (엘리트·보스 제외)
        public float RepairShot;                   // R-01: 아군 모듈 한 발 수리량
        public float HeavySlow, HeavySlowTime, BoarderSlow, BoarderSlowTime;   // 덩어리·수송선 감속 (M99-N) · 침투병 감속 (R-01)
        public float Zoom;                         // 우클릭 조준 (시야각 배율 · 0 = 없음)
        public float AimSpread = 1f;               // v144 조준하는 동안 퍼짐 배율
        public bool AimCenter => Zoom > 0f;   // 총을 눈앞 가운데로 (v145 모든 총에 조준기가 있음)
        public string AltHint;                     // 우클릭 한마디 (무기 설명)
        public float FarBonus(float d) => FarTo > FarFrom ? Mathf.Lerp(1f, FarMul, Mathf.InverseLerp(FarFrom, FarTo, d)) : 1f;

        public float LightMul = 1f, PartMul = 1f, FalloffFrom, FalloffTo, FalloffMin = 1f, RepairGaugeSave, SwitchTime = 0.25f;
        public float Falloff(float dist) => FalloffTo > FalloffFrom ? Mathf.Lerp(1f, FalloffMin, Mathf.InverseLerp(FalloffFrom, FalloffTo, dist)) : 1f;
        // v145 Range = 유효 사거리: 넘어도 끝까지 닿고 피해만 절반 (사용자 12-25: 안 맞는 것보다 약하게라도 맞는 게 낫다)
        //  예전 v057은 사거리 ×2.5(최소 150m)에서 끊김. 빔·전격은 눈에 보이는 줄이라 유효 사거리의 두 배까지, 날아가는 탄은 450m까지
        private bool Short0 => Kind == WeaponKind.Cutter || Kind == WeaponKind.Arc;
        public float MaxRange => Short0 ? Range * 2f : Kind == WeaponKind.Shot || Kind == WeaponKind.Swarm ? 450f : 900f;
        public float RangeNow => Range * SuitParts.Range;   // v187 저격 바이저
        public float RangeMul(float dist) => Mathf.Lerp(1f, FarHalf, Mathf.InverseLerp(RangeNow, RangeNow * 1.15f, dist));
        public const float FarHalf = 0.5f;
        public float DistMul(float dist) => Mathf.Min(Falloff(dist), RangeMul(dist)) * FarBonus(dist);   // 산탄총의 거리 감쇄와 겹쳐 깎지 않음

        public float WeakMul(float enemyWeak) => Mathf.Max(1f, enemyWeak * Weak / 2f);
        public float Interval => 1f / Mathf.Max(0.05f, Rate);
    }

    public static class WeaponDefs
    {
        // 퍼짐·조준점은 v024 설계표 (프로토타입 6종 탄 퍼짐 및 크로스헤어)
        public static readonly WeaponDef[] All =
        {
            new WeaponDef { Code = "WP01", Short = "카빈", Name = "K-44 펄스 카빈", Role = "기본", Kind = WeaponKind.Hitscan, Damage = 18f, Rate = 7.8f, Weak = 2f, Mag = 36, Reload = 1.4f, Range = 60f, FriendlyMul = 0.3f, Tracer = new Color(1f, 0.85f, 0.4f),
                SpreadBase = 0.4f, SpreadStep = 0.18f, SpreadMax = 1.5f, SpreadRecover = 5f, Reticle = Reticle.Cross, LightMul = 1.2f,   // v042 재장전 1.4→1.1 · 최대 퍼짐 2.2→1.5 · 경장갑 ×1.2
                KickBack = 0.022f, KickPitch = 1.2f, Punch = 0.22f, FlashSize = 0.09f, FlashTint = new Color(1f, 0.9f, 0.6f) },
            // v039 WP02: 펌프식 M870 → 드럼 탄창 회전식 산탄총 (사용자 블렌더 모델). 세부 수치는 나중에 다시 정함 (임시: 1.2 → 2.2발/초, 6 → 8발, 재장전 2.2 → 2.4초)
            new WeaponDef { Code = "WP02", Short = "회전샷건", Name = "RS-8 회전 산탄총", Role = "근접", Kind = WeaponKind.Pellets, Damage = 16f, Pellets = 6, Rate = 1.45f, Weak = 1.5f, Mag = 8, Reload = 2.4f, Range = 28f, FriendlyMul = 1f, KnockSpeed = 9f, Tracer = new Color(1f, 0.7f, 0.35f),
                FalloffFrom = 14f, FalloffTo = 28f, FalloffMin = 0.5f,   // v042 연사 2.2→1.45 · 14~28m 거리 감쇄 -50%
                SpreadBase = 9f, SpreadStep = 1.5f, SpreadMax = 10.5f, SpreadRecover = 2.5f, Reticle = Reticle.Circle,
                KickBack = 0.07f, KickPitch = 7f, Punch = 2f, FlashSize = 0.16f, SmokeChance = 0.8f },   // v039 탄피는 쏠 때 말고 재장전 때 드럼에서 한꺼번에
            new WeaponDef { Code = "WP03", Short = "레일건", Name = "L-90 코일 레일건", Role = "저격", Kind = WeaponKind.Rail, Damage = 185f, Rate = 0.71f, Charge = 0.65f, PartMul = 1.45f,   // v042 피해 140→185 · 차지 0.8→0.65 · 함선 부위 ×1.45
                 Weak = 2.5f, Mag = 4, Reload = 2f, Range = 120f, FriendlyMul = 0.5f, PierceFalloff = 0.2f, ChunkMul = 1.4f, ArmorPierce = 0.6f, Tracer = new Color(0.55f, 0.95f, 1f),
                Reticle = Reticle.Bracket, KickBack = 0.08f, KickPitch = 5f, Punch = 1.5f, FlashSize = 0.12f, FlashTint = new Color(0.6f, 0.95f, 1f) },
            new WeaponDef { Code = "WP04", Short = "절단기", Name = "T-80 열선 절단기", Role = "공병", Kind = WeaponKind.Cutter, Damage = 19f, Rate = 5f, Weak = 1.2f, Gauge = 100f, GaugeTime = 5f, GaugeRegen = 25f, Range = 32f, FriendlyMul = 0f, RepairHps = 45f, BurnDps = 20f, BurnTime = 3f, Tracer = new Color(1f, 0.45f, 0.2f),
                RepairGaugeSave = 0.5f,   // v042 피해 16→19 · 화상 15→20/s · 아군 수리 땐 게이지 절반만 씀 (10초 연속 수리)
                Reticle = Reticle.Hex, KickBack = 0.004f, KickPitch = 0.3f },
            new WeaponDef { Code = "WP05", Short = "플레어", Name = "C-2 마커 플레어", Role = "보조", Kind = WeaponKind.Flare, Damage = 15f, Rate = 0.8f, Weak = 1f, Mag = 4, Reload = 2f, Range = 110f, FriendlyMul = 0f, MarkBonus = 0.3f, MarkTime = 6f, Tracer = new Color(1f, 0.4f, 0.35f),
                SwitchTime = 0.15f,   // v042 꺼내기·넣기 0.15초 · 표식: 포탑 +30% / 1인칭 +20% (Debris.FpMarkBonus)
                SpreadBase = 0.3f, SpreadMax = 0.3f, Reticle = Reticle.Dot, KickBack = 0.05f, KickPitch = 4f, Punch = 1f, FlashSize = 0.1f, SmokeChance = 0.6f, FlashTint = new Color(1f, 0.55f, 0.5f) },
            // v023 WP06: 기획안(중구경·저지력형). 단발 25 · 4.5발/초 · 30발/1.7초 · 75m · 발당 넉백 1.8 m/s · 맞으면 0.8초 15% 감속 ·
            //   정면 장갑 경감 60% → 40% (관통 1/3) · 3발마다 붉은 예광탄 · 오사 0.7 (실탄)
            //   v039 연사 4.5 → 5.85발/초 (+30%) · 우클릭 공중 폭발탄: 2발/초, 탄 2발 소모, 조준한 곳·표적 근접에서 터짐, 반경 3m 28 (주변 70%)
            //   v024 퍼짐: 0.5° · 1~3발 +0.15° · 4발째부터 +0.55° · 최대 5° · 초당 6.5° 회복 (3점사 유도)
            new WeaponDef { Code = "WP06", Short = "AKM", Name = "AKM-22V 궤도 개량형", Role = "저지", Kind = WeaponKind.Hitscan, Damage = 28f, Rate = 4.6f, Weak = 2f, Mag = 30, Reload = 1.8f, Range = 75f, FriendlyMul = 0.7f, KnockSpeed = 2.2f,   // v042 피해 25→28 · 연사 5.85→4.6 · 재장전 1.7→1.8 · 넉백 1.8→2.2
                 SuppressSlow = 0.15f, SuppressTime = 0.8f, ArmorPierce = 0.34f, TracerEvery = 3, Tracer = new Color(1f, 0.78f, 0.45f), TracerAlt = new Color(1f, 0.35f, 0.15f),
                SpreadBase = 0.5f, SpreadStep = 0.15f, SpreadStepLate = 0.55f, SpreadLateFrom = 4, SpreadMax = 5f, SpreadRecover = 6.5f, Reticle = Reticle.Cross,
                KickBack = 0.035f, KickPitch = 2.2f, Punch = 0.55f, FlashSize = 0.13f, SmokeChance = 0.35f, Casing = 1,
                AltRate = 2f, AltCost = 2, AltRadius = 3f, AltDamage = 28f, AltEdge = 0.7f },

            // ── v143 기획 조정서(v014) '전체 15종 무기 로드맵'의 나머지 10종 — 기믹은 조정서 그대로, 수치는 추정 (초당 피해 약 90~150 · 지속 80~106)
            // 기동대 · F-8: 산탄이 한 줄로 퍼짐 (우클릭 = 가로 ↔ 세로) · 넉백 → 드론 편대 · 제압정 양옆 탱크
            new WeaponDef { Code = "WP07", Short = "플레셰트", Name = "F-8 플레셰트 산탄포", Role = "기동", Kind = WeaponKind.Pellets, Damage = 12f, Pellets = 10, Rate = 1.25f, Weak = 1.5f, Mag = 10, Reload = 2f, Range = 42f, FriendlyMul = 0.6f, KnockSpeed = 7f, Cost = 200, Need = 1,
                LineHalf = 11f, FalloffFrom = 20f, FalloffTo = 42f, FalloffMin = 0.55f, ArmorPierce = 0.2f, Tracer = new Color(0.75f, 0.9f, 1f),
                SpreadBase = 1.1f, SpreadStep = 0.3f, SpreadMax = 1.8f, SpreadRecover = 2f, Reticle = Reticle.Line,
                KickBack = 0.06f, KickPitch = 5f, Punch = 1.5f, FlashSize = 0.14f, SmokeChance = 0.4f, FlashTint = new Color(0.8f, 0.92f, 1f) },
            // 정밀 타격수 · G-12: 로켓탄이 날아가며 빨라짐 → 50m부터 세져 130m에서 ×1.6 · 조준점 가까운 적으로 조금 휨
            new WeaponDef { Code = "WP08", Short = "자이로젯", Name = "G-12 자이로젯 소총", Role = "정밀", Kind = WeaponKind.Shot, Damage = 34f, Rate = 3f, Weak = 2f, Mag = 20, Reload = 1.7f, Range = 150f, FriendlyMul = 0.5f, KnockSpeed = 1.2f, Cost = 220, Need = 1,
                ShotSpeed = 90f, ShotTop = 260f, Homing = 22f, HomeCone = 3.5f, FarFrom = 50f, FarTo = 130f, FarMul = 1.6f, PartMul = 1.15f, Tracer = new Color(1f, 0.72f, 0.35f),
                SpreadBase = 0.2f, SpreadStep = 0.15f, SpreadMax = 0.8f, SpreadRecover = 3f, Reticle = Reticle.Dot,
                KickBack = 0.02f, KickPitch = 1.4f, Punch = 0.3f, FlashSize = 0.08f, SmokeChance = 1f, FlashTint = new Color(1f, 0.8f, 0.5f) },
            // 정밀 타격수 · M99-N: 차지 없이 바로 꽂히는 볼트액션 · 덩어리 ×1.5 · 약점 ×2.5 · 덩어리·수송선 1.5초 50% 감속
            new WeaponDef { Code = "WP09", Short = "대물 저격", Name = "M99-N 대물 볼트액션", Role = "저격", Kind = WeaponKind.Hitscan, Damage = 210f, Rate = 0.7f, Weak = 2.5f, Mag = 5, Reload = 2.8f, Range = 160f, FriendlyMul = 1f, KnockSpeed = 5f, Cost = 260, Need = 2,
                ChunkMul = 1.5f, ArmorPierce = 0.45f, HeavySlow = 0.5f, HeavySlowTime = 1.5f, Tracer = new Color(1f, 0.92f, 0.7f),
                SpreadBase = 0f, SpreadStep = 1.2f, SpreadMax = 1.2f, SpreadRecover = 1.6f, Reticle = Reticle.Bracket, SwitchTime = 0.4f,
                KickBack = 0.1f, KickPitch = 6f, Punch = 2.2f, FlashSize = 0.18f, SmokeChance = 1f, Casing = 1 },
            // 화력 지원수 · P-12: 느린 플라즈마 구슬을 쏟아부음 · 맞을 때마다 화상이 쌓임 (초당 6 → 최대 36)
            new WeaponDef { Code = "WP10", Short = "플라즈마", Name = "P-12 플라즈마 포", Role = "화력", Kind = WeaponKind.Shot, Damage = 13f, Rate = 8f, Weak = 1.3f, Mag = 60, Reload = 2.4f, Range = 55f, FriendlyMul = 0.4f, Cost = 260, Need = 2,
                ShotSpeed = 95f, ShotTop = 95f, BurnStack = 6f, BurnDps = 36f, BurnTime = 3.5f, ChunkMul = 1.3f, Tracer = new Color(0.45f, 0.9f, 1f),
                SpreadBase = 0.8f, SpreadStep = 0.12f, SpreadMax = 2.4f, SpreadRecover = 4f, Reticle = Reticle.Circle,
                KickBack = 0.016f, KickPitch = 0.8f, Punch = 0.16f, FlashSize = 0.1f, FlashTint = new Color(0.55f, 0.92f, 1f) },
            // 화력 지원수 · M-6: 누르는 동안 최대 여섯을 잠그고 떼면 한 발씩 · 하나만 잠그면 여섯 발 다
            new WeaponDef { Code = "WP11", Short = "스웜", Name = "M-6 스웜 포드", Role = "화력", Kind = WeaponKind.Swarm, Damage = 52f, Rate = 1f, Weak = 1.2f, Mag = 6, Reload = 3.2f, Range = 140f, FriendlyMul = 0f, KnockSpeed = 1f, Cost = 300, Need = 2,
                ShotSpeed = 35f, ShotTop = 130f, Homing = 260f, LockMax = 6, LockEach = 0.22f, LockCone = 13f, SplashR = 3f, SplashDmg = 18f, Tracer = new Color(1f, 0.6f, 0.3f),
                Reticle = Reticle.Lock, KickBack = 0.03f, KickPitch = 1.8f, Punch = 0.4f, FlashSize = 0.14f, SmokeChance = 1f, FlashTint = new Color(1f, 0.75f, 0.5f), SwitchTime = 0.35f },
            // 화력 지원수 · M240-V: 100발 탄띠 · 맞는 동안 1.2초 20% 감속 → 수송선·드론 탄막 제압 (재장전이 김)
            new WeaponDef { Code = "WP12", Short = "기관총", Name = "M240-V 궤도 기관총", Role = "제압", Kind = WeaponKind.Hitscan, Damage = 15f, Rate = 9.5f, Weak = 1.6f, Mag = 100, Reload = 4.4f, Range = 70f, FriendlyMul = 0.8f, KnockSpeed = 0.7f, Cost = 260, Need = 2,
                SuppressSlow = 0.2f, SuppressTime = 1.2f, ArmorPierce = 0.2f, TracerEvery = 4, Tracer = new Color(1f, 0.8f, 0.5f), TracerAlt = new Color(1f, 0.45f, 0.2f),
                SpreadBase = 1f, SpreadStep = 0.12f, SpreadMax = 3.4f, SpreadRecover = 4.5f, Reticle = Reticle.Cross, SwitchTime = 0.45f,
                KickBack = 0.03f, KickPitch = 1.3f, Punch = 0.34f, FlashSize = 0.14f, SmokeChance = 0.3f, Casing = 1 },
            // 궤도 공병 · E-5: 한 표적 + 셋에게 옮겨 붙음 (붙은 드론 한꺼번에) · 아군 모듈에 쏘면 5초 동안 동력 부족을 무시
            new WeaponDef { Code = "WP13", Short = "방전기", Name = "E-5 아크 방전기", Role = "공병", Kind = WeaponKind.Arc, Damage = 22f, Rate = 4.5f, Weak = 1.2f, Mag = 45, Reload = 1.6f, Range = 34f, FriendlyMul = 0f, Cost = 220, Need = 1,
                ChainN = 3, ChainMul = 0.7f, ChainRange = 12f, FeedTime = 5f, LightMul = 1.25f, LockCone = 7f, Tracer = new Color(0.55f, 0.8f, 1f),
                Reticle = Reticle.Arc, KickBack = 0.01f, KickPitch = 0.6f, Punch = 0.1f },
            // 궤도 공병 · AKS-74V: 재장전 1초 · 아군 오사 0.2 → 수리하다 바로 꺼내 쓰는 호신용
            new WeaponDef { Code = "WP14", Short = "비상 카빈", Name = "AKS-74V 비상 카빈", Role = "호신", Kind = WeaponKind.Hitscan, Damage = 14f, Rate = 10f, Weak = 1.8f, Mag = 30, Reload = 1f, Range = 45f, FriendlyMul = 0.2f, KnockSpeed = 0.8f, Cost = 140, Need = 1,
                FalloffFrom = 28f, FalloffTo = 45f, FalloffMin = 0.7f, SwitchTime = 0.12f, Tracer = new Color(1f, 0.8f, 0.45f),
                SpreadBase = 0.8f, SpreadStep = 0.2f, SpreadMax = 3f, SpreadRecover = 7f, Reticle = Reticle.Cross,
                KickBack = 0.022f, KickPitch = 1.3f, Punch = 0.28f, FlashSize = 0.12f, SmokeChance = 0.25f, Casing = 1 },
            // 공용 보조 · R-01: 침투병 2초 50% 감속 · 아군 모듈 한 발에 25 수리 (절단기 없이도 응급 수리)
            new WeaponDef { Code = "WP15", Short = "공압 피스톨", Name = "R-01 공압 리벳 피스톨", Role = "보조", Kind = WeaponKind.Hitscan, Damage = 26f, Rate = 3f, Weak = 1.6f, Mag = 12, Reload = 1.2f, Range = 38f, FriendlyMul = 0f, Cost = 120, Need = 1,
                RepairShot = 25f, BoarderSlow = 0.5f, BoarderSlowTime = 2f, SwitchTime = 0.15f, Tracer = new Color(1f, 0.85f, 0.5f),
                SpreadBase = 0.4f, SpreadStep = 0.4f, SpreadMax = 1.6f, SpreadRecover = 4f, Reticle = Reticle.Hex,
                KickBack = 0.03f, KickPitch = 2.4f, Punch = 0.35f, FlashSize = 0.06f, SmokeChance = 1f, FlashTint = new Color(0.9f, 0.95f, 1f) },
            // 공용 보조 · RH-357: 체력 25% 아래면 즉사 (엘리트·보스 제외) · 약점 ×2.5
            new WeaponDef { Code = "WP16", Short = "리볼버", Name = "RH-357 리볼버", Role = "보조", Kind = WeaponKind.Hitscan, Damage = 64f, Rate = 2.1f, Weak = 2.5f, Mag = 6, Reload = 1.9f, Range = 60f, FriendlyMul = 1f, KnockSpeed = 3f, Cost = 160, Need = 1,
                Execute = 0.25f, SwitchTime = 0.15f, Tracer = new Color(1f, 0.85f, 0.55f),
                SpreadBase = 0.3f, SpreadStep = 1f, SpreadMax = 3f, SpreadRecover = 4.5f, Reticle = Reticle.Cross,
                KickBack = 0.06f, KickPitch = 6f, Punch = 1.3f, FlashSize = 0.15f, SmokeChance = 0.8f },
        };

        public static int IndexOf(string code) => System.Array.FindIndex(All, w => w.Code == code);

        // 설명 한 줄 · 값 (생성자를 길게 하지 않으려고 따로 · v142)
        static WeaponDefs()
        {
            void D(string code, string desc, string alt = null) { WeaponDef w = System.Array.Find(All, x => x.Code == code); w.Desc = desc; w.AltHint = alt; }
            D("WP01", "빠르고 곧게 나감 · 드론·요격기에 강함");
            D("WP02", "15m 안에서 한 방 · 붙은 적을 밀어냄");
            D("WP03", "잠깐 모아 쏘면 줄지어 관통 · 함선 부위에 강함");
            D("WP04", "아군 모듈 수리 · 적은 불태움 (탄 대신 게이지)");
            D("WP05", "맞은 적이 6초 동안 피해를 더 받음 · 포탑이 먼저 쏨");
            D("WP06", "묵직한 한 발 · 맞은 적이 느려짐", "공중 폭발탄");
            D("WP07", "산탄이 한 줄로 퍼짐 · 드론 떼를 한 번에", "가로 ↔ 세로");
            D("WP08", "멀수록 세짐 (최대 1.6배) · 적 쪽으로 조금 휨");
            D("WP09", "모으지 않고 바로 꽂힘 · 덩어리·수송선이 느려짐");
            D("WP10", "맞을수록 화상이 쌓임 · 덩어리·큰 함선을 녹임");
            D("WP11", "누르는 동안 여섯까지 잠그고 떼면 발사");
            D("WP12", "100발 탄띠 · 맞는 동안 느려짐 · 재장전이 김");
            D("WP13", "적 셋에게 옮겨 붙음 · 아군 모듈엔 5초 비상 급전");
            D("WP14", "재장전 1초 · 아군을 거의 다치게 하지 않음");
            D("WP15", "아군 모듈 한 발에 25 수리 · 침투병이 느려짐");
            D("WP16", "체력이 4분의 1 아래인 적을 바로 처치");
            // v144 우클릭에 따로 기능이 없던 무기 = 조준 (사용자 12-25) — 시야 배율 · 퍼짐 배율. AKM(공중 폭발탄)·플레셰트(가로 ↔ 세로)는 원래 기능 그대로
            void Z(string code, float zoom, float spread) { WeaponDef w = System.Array.Find(All, x => x.Code == code); w.Zoom = zoom; w.AimSpread = spread; w.AltHint = "조준"; }
            // v145 차이가 확실하게 (사용자 12-25): 배율 약 1.5~2배 (저격 3~5배) · 퍼짐은 화면에서도 줄어 보이게
            Z("WP01", 0.72f, 0.25f); Z("WP02", 0.68f, 0.45f); Z("WP03", 0.34f, 1f); Z("WP04", 0.7f, 1f); Z("WP05", 0.6f, 0.3f); Z("WP08", 0.4f, 0.3f); Z("WP09", 0.2f, 0.3f); Z("WP10", 0.62f, 0.35f);
            Z("WP11", 0.55f, 1f); Z("WP12", 0.55f, 0.35f); Z("WP13", 0.68f, 1f); Z("WP14", 0.6f, 0.35f); Z("WP15", 0.64f, 0.3f); Z("WP16", 0.52f, 0.25f);
            void C(string code, int cost, int need) { WeaponDef w = System.Array.Find(All, x => x.Code == code); w.Cost = cost; w.Need = need; }
            C("WP02", 180, 1); C("WP03", 260, 2); C("WP05", 120, 1); C("WP06", 220, 2);   // v066 값 그대로
            All = AddNew();
            foreach (string code in new[] { "WP01", "WP02", "WP03", "WP04", "WP05", "WP06" }) System.Array.Find(All, x => x.Code == code).Remade = true;   // v224
            void H(string code, float h) { System.Array.Find(All, x => x.Code == code).IconH = h; }
            H("WP04", 0.9f); H("WP05", 0.72f); H("WP22", 0.66f); H("WP24", 0.5f); H("WP18", 0.45f); H("WP28", 0.44f);
        }

        // ── v213 새 총 아홉 + v223 셋 (사용자 12-26: 모델만 바꾸는 스위치가 아니라 아예 다른 총으로) ──
        //  바탕이 된 총을 베껴 이름 · 수치 · 조작을 따로 가짐 (그 뒤로는 서로 상관없음 · 밸런스 표에도 따로 한 줄)
        //  민수·작업용 = 토치 · 리벳 / 군용 실탄 = 브루트 · 덕빌 · 배러지 · 데드아이 · 브레이커 · 랜서 / 경쟁 기업 = 버너 · 살보 · 릴레이 · 호넷
        private static WeaponDef[] AddNew()
        {
            var add = new System.Collections.Generic.List<WeaponDef>(All);
            WeaponDef N(string from, string code, GunFamily fam, string sh, string name, string desc, string alt, int cost, int need)
            {
                WeaponDef w = System.Array.Find(All, x => x.Code == from).Copy();
                w.Code = code; w.Family = fam; w.Short = sh; w.Name = name; w.Desc = desc; w.AltHint = alt; w.Cost = cost; w.Need = need;
                add.Add(w);
                return w;
            }
            WeaponDef t = N("WP04", "WP17", GunFamily.Civil, "토치", "토치 열선 절단기", "아군 모듈을 빨리 고침 · 연료통이 커서 오래 씀", "조준", 140, 1);
            t.Damage = 17f; t.RepairHps = 52f; t.GaugeTime = 6.5f; t.Range = 30f; t.Tracer = new Color(1f, 0.55f, 0.22f);
            WeaponDef r = N("WP15", "WP18", GunFamily.Civil, "리벳", "리벳 공압 타정기", "멀리 곧게 박힘 · 아군 모듈 한 발에 30 수리", "조준", 160, 1);
            r.Damage = 32f; r.Rate = 2.6f; r.Mag = 14; r.Reload = 1.5f; r.Range = 52f; r.RepairShot = 30f; r.SwitchTime = 0.25f; r.KickPitch = 1.8f; r.Tracer = new Color(1f, 0.72f, 0.35f);
            // 브루트: 우클릭 = 조준 (공중 폭발탄은 AKM에 그대로 남김)
            WeaponDef b = N("WP06", "WP19", GunFamily.Army, "브루트", "브루트 제식 소총", "묵직한 연사 · 맞은 적이 느려짐", "조준", 220, 1);
            b.Damage = 26f; b.Rate = 5.4f; b.AltRate = 0f; b.AltDamage = 0f; b.AltRadius = 0f; b.AltCost = 1; b.Zoom = 0.55f; b.AimSpread = 0.32f; b.SpreadMax = 3.6f; b.KickPitch = 1.8f;
            WeaponDef d = N("WP07", "WP20", GunFamily.Army, "덕빌", "덕빌 특수 산탄총", "납작한 총구라 산탄이 한 줄로 퍼짐 · 드럼 탄창", "가로 ↔ 세로", 220, 1);
            d.Damage = 13f; d.Rate = 1.35f; d.Mag = 12; d.Reload = 2.5f; d.Range = 38f; d.LineHalf = 9.5f; d.Tracer = new Color(1f, 0.82f, 0.5f); d.FlashTint = new Color(1f, 0.85f, 0.6f);
            WeaponDef g = N("WP12", "WP21", GunFamily.Army, "배러지", "배러지 궤도 기관총", "상자 탄창 80발 · 한 발이 무거움 · 맞는 동안 느려짐", "조준", 260, 2);
            g.Damage = 18f; g.Rate = 8f; g.Mag = 80; g.Reload = 4f; g.SpreadMax = 3f;
            WeaponDef e = N("WP16", "WP22", GunFamily.Army, "데드아이", "데드아이 저반동 리볼버", "덜 튀어 이어 쏘기 좋음 · 체력 4분의 1 아래는 바로 처치", "조준", 180, 1);
            e.Damage = 60f; e.Rate = 2.4f; e.SpreadStep = 0.7f; e.KickPitch = 4f; e.Punch = 0.9f;
            WeaponDef p = N("WP10", "WP23", GunFamily.Corp, "버너", "버너 플라즈마 소총", "맞을수록 화상이 쌓임 · 연료통을 갈아 끼움", "조준", 260, 2);
            p.Damage = 15f; p.Rate = 7f; p.Mag = 50; p.Reload = 2.2f; p.Range = 60f; p.Tracer = new Color(1f, 0.42f, 0.28f); p.FlashTint = new Color(1f, 0.6f, 0.45f);
            // 살보: 좌클릭 = 곧게 한 발씩 · 우클릭 = 누르는 동안 아홉까지 잠그고 떼면 한꺼번에 (조준 없음)
            WeaponDef s = N("WP11", "WP24", GunFamily.Corp, "살보", "살보 유도탄 발사기", "좌클릭은 곧게 한 발씩 · 우클릭으로 아홉까지 잠가 한꺼번에", "누르고 잠금", 300, 2);
            s.LockRmb = true; s.Zoom = 0f; s.AimSpread = 1f; s.Damage = 40f; s.Rate = 2.6f; s.Mag = 9; s.LockMax = 9; s.LockEach = 0.18f; s.Reload = 3.4f; s.SplashDmg = 16f; s.SpreadBase = 0.25f; s.SpreadMax = 0.25f; s.ShotSpeed = 45f; s.ShotTop = 150f; s.Tracer = new Color(1f, 0.45f, 0.3f);
            // 릴레이: 전격이 조준점까지 곧게 뻗음 → 어디에 맞는지 바로 보임
            WeaponDef y = N("WP13", "WP25", GunFamily.Corp, "릴레이", "릴레이 아크 소총", "겨눈 곳에 곧게 꽂히고 적 셋에게 옮겨 붙음 · 아군 모듈엔 비상 급전", "조준", 240, 2);
            y.Beam = true; y.Damage = 24f; y.Rate = 4.2f; y.Mag = 40; y.Range = 46f; y.LockCone = 2.5f; y.Tracer = new Color(1f, 0.5f, 0.38f);
            // v223 도면 셋 (사용자 12-26 19:52) — 이름: WP08 자리 = 브레이커(유도 로켓) · WP09 자리 = 랜서(대물 저격). 도면 제목은 둘이 서로 바뀌어 있었음
            WeaponDef k = N("WP08", "WP26", GunFamily.Army, "브레이커", "브레이커 유도 로켓 소총", "가까이 겨누면 저절로 잠겨 따라감 · 조준하면 쏜 로켓을 조준점으로 이끎", "조준점 유도", 240, 2);
            // v226 유도: 추적 원 9도 · 0.35초면 잠김 → 초당 150도로 휨 · 조준 중 = 조준점 유도(초당 210도) · 맞으면 작게 터짐
            k.Seeker = true; k.SeekCone = 9f; k.SeekTime = 0.35f; k.LaserTurn = 210f; k.SplashR = 2.4f; k.SplashDmg = 14f; k.ShotSpeed = 70f; k.ShotTop = 220f;
            k.Damage = 40f; k.Rate = 2.4f; k.Mag = 16; k.Reload = 1.9f; k.Range = 140f; k.Homing = 150f; k.HomeCone = 4f; k.Zoom = 0.5f; k.KnockSpeed = 1.8f; k.KickBack = 0.034f; k.KickPitch = 2f; k.Punch = 0.5f; k.FlashSize = 0.13f; k.Tracer = new Color(1f, 0.7f, 0.36f);
            // 랜서 v225: 대구경 대물 소총 (AWP · 오퍼레이터 자리) — 한 발이 아주 세고 꿰뚫음 · 1.39초마다 장전손잡이를 당김 · 조준 = 홀로그래픽 창으로 4배
            WeaponDef l = N("WP09", "WP27", GunFamily.Army, "랜서", "랜서 궤도 대물 소총", "한 발에 적을 넷까지 꿰뚫음 · 쏠 때마다 장전손잡이를 당김 · 덩어리·수송선이 느려짐", "조준", 280, 2);
            l.BoltAction = true; l.PierceFalloff = 0.3f;
            l.Damage = 240f; l.Rate = 0.72f; l.Mag = 6; l.Reload = 3f; l.Range = 170f; l.Zoom = 0.25f; l.KickBack = 0.13f; l.KickPitch = 8f; l.Punch = 2.6f; l.Casing = 0; l.Tracer = new Color(1f, 0.72f, 0.38f);
            // 호넷: 탄피 없는 에너지 카세트
            WeaponDef o = N("WP14", "WP28", GunFamily.Corp, "호넷", "호넷 에너지 PDW", "붙어서 쏟아붓는 붉은 에너지 · 초당 18발 · 아군을 거의 다치게 하지 않음", "조준", 160, 1);
            // v227 붉은 에너지 · 근접 고속 연사 (사용자: 실탄 병기 같다 → 색·탄·명중을 모두 붉은 빛으로 · 12 → 18발/초)
            o.Damage = 9f; o.Rate = 18f; o.Mag = 60; o.Reload = 1.4f; o.Range = 36f; o.FalloffFrom = 22f; o.FalloffTo = 36f; o.SpreadStep = 0.1f; o.SpreadMax = 2.4f; o.KickPitch = 0.6f; o.KickBack = 0.011f; o.Punch = 0.13f; o.FlashSize = 0.11f; o.Casing = 0; o.SmokeChance = 0f; o.Tracer = DotFx.RedEnergy; o.FlashTint = DotFx.RedEnergy;
            return add.ToArray();
        }

        // v040 절단기 (게이지 무기) — 배열 순서(예전 All[3])에 기대지 않고 종류로 찾음
        private static WeaponDef cutter;
        public static WeaponDef Cutter
        {
            get
            {
                if (cutter == null) cutter = System.Array.Find(All, w => w.Kind == WeaponKind.Cutter) ?? All[0];
                return cutter;
            }
        }
    }

    // v142 무기 두 칸 (사용자: 슬롯은 2개로 고정) — 모함 '화기'에서 고른 것(pick · PlayerPrefs)으로 작전을 시작 · 판 중엔 무기고에서 바꿈(now)
    public static class Loadout
    {
        public const int Slots = 2;
        private static int[] pick, now;
        private static readonly string[] Default = { "WP01", "WP04" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { pick = now = null; }
        public static void ReloadSave() { pick = now = null; }   // v146 저장소를 바꿈

        private static void Load()
        {
            if (pick != null) return;
            // v200 다 읽은 뒤에 한 번에 넣음: Save를 읽는 동안 저장이 바뀌면(되돌림) ReloadSave가 pick을 비움 → 예전엔 여기서 NullReference
            var p = new int[Slots];
            for (int i = 0; i < Slots; i++)
            {
                int w = WeaponDefs.IndexOf(Save.GetString("pn.gun." + i, Default[i]));
                p[i] = w >= 0 ? w : WeaponDefs.IndexOf(Default[i]);
            }
            if (p[0] == p[1]) p[1] = p[0] == 0 ? 3 : 0;
            pick = p;
            now = (int[])p.Clone();
        }

        public static int Pick(int slot) { Load(); return pick[slot]; }
        public static int Now(int slot) { Load(); return now[slot]; }
        public static int SlotOf(int weapon) { Load(); return now[0] == weapon ? 0 : now[1] == weapon ? 1 : -1; }
        public static int PickSlotOf(int weapon) { Load(); return pick[0] == weapon ? 0 : pick[1] == weapon ? 1 : -1; }

        // 새 판: 모함에서 고른 두 정
        public static void Begin() { Load(); for (int i = 0; i < Slots; i++) now[i] = pick[i]; }

        // 다른 칸에 이미 있으면 서로 바꿈
        private static void Put(int[] a, int slot, int weapon)
        {
            int o = 1 - slot;
            if (a[o] == weapon) a[o] = a[slot];
            a[slot] = weapon;
        }

        public static void SetPick(int slot, int weapon)
        {
            Load();
            Put(pick, slot, weapon);
            for (int i = 0; i < Slots; i++) Save.SetString("pn.gun." + i, WeaponDefs.All[pick[i]].Code);
            Save.Flush();
            Begin();
        }

        public static void SetNow(int slot, int weapon) { Load(); Put(now, slot, weapon); }
    }
}
