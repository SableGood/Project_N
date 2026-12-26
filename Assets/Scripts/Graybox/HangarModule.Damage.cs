using UnityEngine;

namespace ProjectN
{
    // v107 함재기 피격 (예전엔 정거장에 부딪힐 때만 다쳤음 → 내구·Drift 방어막·Delta 은신이 의미가 없었음)
    //  - 선체 체력 = HullHpBase × 내구/3 (HERO01·ForwardSwept 250 · Delta·Lancer 167 · Drift 333) → Hull01을 깎음 · 0이면 자동 귀환(예전과 같음)
    //  - 적 탄(PR01 · PR04 플라즈마 · PR02 미사일 폭발)이 기체를 맞힘 (EnemyShot이 부름)
    //  - 데브리·적 함선에 부딪힘: 작은 데브리는 부서지며 피해 · 덩어리·큰 적·크기 5 이상은 튕겨 나오며 피해 (0.4초에 한 번)
    //  - 적 표적: 함재 요격기(EN06A)가 가끔 기체를 쫓음 · 배틀크루저 CIWS가 가까운 기체를 쏨 · Delta 은신 중엔 노리지 않음 (Targetable)
    //  - Drift 앵커 방어막: 기수 앞 ±60°에서 오는 피해 40% · 정면 적 탄은 방어막에서 사그라짐
    public partial class HangarModule
    {
        public const float ImpactGap = 0.4f;
        public float HullHp => Tuning.CraftHullHpBase * St(d => d.Hull) / 3f;   // v108 CSV tuning
        private float nextImpact, nextHitAlert;

        // 적 AI가 노릴 수 있는 기체 (수동 조종 · 은신 아님) · 맞을 수 있는 기체 (수동 조종이면 은신이어도 맞음)
        public static HangarModule Targetable => Piloted != null && Piloted.CanBeHit && !Piloted.Stealthed ? Piloted : null;
        public static HangarModule Hittable => Piloted != null && Piloted.CanBeHit ? Piloted : null;
        public bool CanBeHit => ship != null && !Puppet && (State == Mode.Manual || (State == Mode.Escort && Aboard));   // v109 지휘 링크 중 AI 호위도 맞음
        public Vector3 ShipPos => ship != null ? ship.transform.position : transform.position;
        public float HitRadius => ship != null ? ship.Radius * 0.6f : 2f;

        // 방어막 배율 (Drift 앵커: 기수 앞 ±60°에서 온 피해만)
        private bool ShieldFront(Vector3 from)
        {
            if (!Anchored || ship == null) return false;
            Vector3 to = from - ship.transform.position;
            return to.sqrMagnitude > 1e-4f && Vector3.Dot(ship.transform.forward, to.normalized) > 0.5f;
        }
        public float ShieldMul(Vector3 from) => ShieldFront(from) ? Tuning.AnchorShieldMul : 1f;

        // 적 탄이 정면 방어막에 막히나 (막히면 탄을 지움)
        public bool ShieldBlocks(Vector3 from)
        {
            if (!ShieldFront(from)) return false;
            GrayboxFx.Burst(from, 0.6f, new Color(0.3f, 0.85f, 1f));
            return true;
        }

        // 피해 (선체 체력 기준) · 반환 = 실제로 깎인 양
        public float LastHitTime { get; private set; } = -99f;
        public float TakeHit(float dmg, Vector3 from)
        {
            if (!CanBeHit || dmg <= 0f) return 0f;
            dmg *= ShieldMul(from);
            Hull01 = Mathf.Max(0f, Hull01 - dmg / Mathf.Max(1f, HullHp));
            LastHitTime = Time.time;   // v109 지휘 링크 띠 깜빡임
            Vector3 p = ship.transform.position, n = from - p;
            n = n.sqrMagnitude > 1e-4f ? n.normalized : -ship.transform.forward;
            WeaponFx.HitSpark(p + n * ship.Radius * 0.6f, -n, Mathf.Clamp(dmg / 20f, 0.5f, 2.5f));
            shake = Mathf.Max(shake, Mathf.Clamp(dmg / 60f, 0.12f, 0.6f));
            Sfx.Play("craft.hit", Mathf.Clamp(0.6f + dmg / 60f, 0.6f, 1.3f), Random.Range(0.92f, 1.08f) * (dmg > 40f ? 0.85f : 1f));   // v165 맞을 때마다 (예전 = 경고 글이 뜰 때만)
            if (Time.time >= nextHitAlert || Hull01 <= 0.3f && Time.time >= nextHitAlert - 0.6f)
            {
                nextHitAlert = Time.time + 1.2f;
                Alerts.Push($"피격 · 선체 {Hull01 * 100f:0}%", Hull01 <= 0.3f ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.6f, 0.4f), 1.2f);
            }
            return dmg;
        }

        // 데브리·적 함선과 부딪힘 (ManualFly 다음, 매 프레임)
        private void ImpactTick(Station st)
        {
            if (ship == null || Breaking) return;   // 돌파 중엔 Ram이 처리
            Vector3 p = ship.transform.position;
            float r0 = ship.Radius * 0.8f;
            for (int i = Debris.All.Count - 1; i >= 0; i--)
            {
                if (i >= Debris.All.Count) continue;
                Debris o = Debris.All[i];
                if (o == null || !o.Alive || o.Kind == TargetKind.Projectile) continue;
                float rr = r0 + o.Size * 0.6f;
                Vector3 d = (o.Hollow ? o.AimFrom(p) : o.transform.position) - p;
                if (o.Hollow ? o.Gap(p) > r0 : d.sqrMagnitude > rr * rr) continue;   // v217 큰 배 = 남아 있는 선체에 닿았을 때만
                float rel = (vel - o.Velocity).magnitude;
                float k = Mathf.Clamp(rel / 30f, 0.4f, 2f);
                bool big = o.Kind == TargetKind.Enemy || o.IsChunk || o.Size >= 3f;
                if (!big)
                {
                    // 작은 데브리: 부서지며 피해 (일반 데브리 충돌 피해 12×크기 × 상대 속도)
                    TakeHit(12f * o.Size * k, o.transform.position);
                    if (o.Hit(1e6f) && st != null) st.AddModuleKill();
                    continue;
                }
                if (Time.time < nextImpact) continue;
                nextImpact = Time.time + ImpactGap;
                // 큰 것: 튕겨 나오며 피해 (덩어리 35×크기 · 적 함선·큰 데브리 20×크기, 최대 180) × 상대 속도
                float dmg = Mathf.Min(180f, (o.IsChunk ? 35f : 20f) * o.Size) * k;
                TakeHit(dmg, o.transform.position);
                Vector3 away = d.sqrMagnitude > 1e-4f ? -d.normalized : -ship.transform.forward;
                float into = Vector3.Dot(vel - o.Velocity, -away);
                if (into > 0f) vel += away * (into * 1.4f);
                vel += away * 4f;
                GrayboxFx.Burst(p - away * ship.Radius * 0.7f, 1.8f, Flame);
                Sfx.Play("craft.hit", 1.1f, 0.85f);
            }
        }
    }
}
