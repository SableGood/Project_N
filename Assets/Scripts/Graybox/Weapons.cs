using UnityEngine;

namespace ProjectN
{
    // 1인칭 무장 (v015, 기획 조정서 1차 5종 + v023 WP06). 숫자키 1~6으로 바꿈, R 재장전
    //  - 약점 배율: 적 약점 배율 × (무기 약점 배율 ÷ 2) — 카빈(×2.0)이 기준, 최소 1
    //  - 오사(아군 모듈 피격) 배율: 0이면 아군 모듈을 안 깎음 (절단기는 대신 수리)
    public enum WeaponKind { Hitscan, Pellets, Rail, Cutter, Flare }
    public enum Reticle { Cross, Circle, Bracket, Hex, Dot }   // v024 조준점 모양: 십자 · 원(산탄 범위) · 모이는 괄호(차지) · 육각 · 점

    public class WeaponDef
    {
        public string Code, Name, Short, Role;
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
        public float LightMul = 1f, PartMul = 1f, FalloffFrom, FalloffTo, FalloffMin = 1f, RepairGaugeSave, SwitchTime = 0.25f;
        public float Falloff(float dist) => FalloffTo > FalloffFrom ? Mathf.Lerp(1f, FalloffMin, Mathf.InverseLerp(FalloffFrom, FalloffTo, dist)) : 1f;
        // v057 사거리(Range)를 넘어도 쏠 수 있음: MaxRange(사거리 ×2.5, 최소 150m)까지, 넘은 만큼 피해가 줄어듦 (끝에서 35%). 절단기는 빔이라 그대로
        public float MaxRange => Kind == WeaponKind.Cutter ? Range : Mathf.Max(Range * 2.5f, 150f);
        public float RangeMul(float dist) => Kind == WeaponKind.Cutter || dist <= Range ? 1f : Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(Range, MaxRange, dist));

        public float WeakMul(float enemyWeak) => Mathf.Max(1f, enemyWeak * Weak / 2f);
        public float Interval => 1f / Mathf.Max(0.05f, Rate);
    }

    public static class WeaponDefs
    {
        // 퍼짐·조준점은 v024 설계표 (프로토타입 6종 탄 퍼짐 및 크로스헤어)
        public static readonly WeaponDef[] All =
        {
            new WeaponDef { Code = "WP01", Short = "카빈", Name = "K-44 펄스 카빈", Role = "기본", Kind = WeaponKind.Hitscan, Damage = 18f, Rate = 7.8f, Weak = 2f, Mag = 36, Reload = 1.1f, Range = 60f, FriendlyMul = 0.3f, Tracer = new Color(1f, 0.85f, 0.4f),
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
        };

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
}
