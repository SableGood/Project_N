using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v103 함재기 고유 스킬 (R) — 기획: 프로젝트 문서 fighter-lineup
    //  ForwardSwept 벡터 드리프트: 4초 · 비행 보조를 끄고 관성 그대로 미끄러지며 기수만 돌림 (선회 ×1.8) · 고정 무장 퍼짐 30% · 탄속 ×1.3 · 재사용 10초
    //  Delta 콜드 스트라이크: 은신(분사구 끔 · 제자리) → 무장창이 열리고 대형 크루즈 미사일 → 카메라가 미사일로 넘어가 마우스로 직접 유도 (14초)
    //                        닿으면 큰 피해 (기본 초당 피해 × 14 · 약점 ×2 · 반경 26m) → 카메라가 돌아오고 문이 닫힘 · 재사용 25초 (미사일 다시 실림)
    //  Drift 앵커 모드: 켜고 끔 · 가변 추진기가 아래로 90° 돌며 공중에 고정 (선회 60%) · 정면 방어막(받는 충돌 피해 40%) · 터렛 발열 −40% · 연사 ×1.5
    //  Lancer 돌파: 5초 · 가속 +20% · 순항 +15% · 선회 −50% · 부딪힌 일반 적·데브리를 부숨 (보스 빼고) → 부술 때마다 과열 풀림 + 다음 한 발 ×2 · 재사용 12초
    //  HERO01 = 스킬 없음 (링 부스터는 연출만)
    public partial class HangarModule
    {
        public enum SkillState { None, Ready, Active, Cooldown }
        private float skillUntil, skillReadyAt, bayT, anchorT;
        private bool skillOn, cruiseFired;
        private int ramBonus;                 // Lancer: 다음 한 발 배율 남은 횟수
        private CruiseMissile guided;
        private GameObject missilePart, missileFins;

        public string SkillName => ship != null && ship.Def != null && ship.Def.Code != Fighters.Hero ? ship.Def.Skill : null;
        public SkillState Skill =>
            SkillName == null ? SkillState.None :
            skillOn ? SkillState.Active :
            Time.time < skillReadyAt ? SkillState.Cooldown : SkillState.Ready;
        public float SkillLeft => skillOn ? Mathf.Max(0f, skillUntil - Time.time) : Mathf.Max(0f, skillReadyAt - Time.time);
        public bool Guiding => guided != null;
        public CruiseMissile Guided => guided;
        public bool Stealthed => Code == "F10" && (skillOn || Time.time < skillUntil + 2f);
        private string Code => ship != null && ship.Def != null ? ship.Def.Code : null;

        // 조종·사격이 읽는 배율
        private bool DriftOn => skillOn && Code == "F04";
        private bool Anchored => skillOn && Code == "F11";
        private bool Breaking => skillOn && Code == "F15";
        private float SkillTurnMul => DriftOn ? 1.8f : Anchored ? 0.6f : Breaking ? 0.5f : 1f;
        private float SkillAccelMul => Breaking ? 1.2f : 1f;
        private float SkillSpeedMul => Breaking ? 1.15f : 1f;
        private float SkillSpreadMul => DriftOn ? 0.3f : 1f;
        private float SkillShotSpeedMul => DriftOn ? 1.3f : 1f;
        private float SkillRateMul => Anchored ? 1.5f : 1f;
        private float SkillHeatMul => Anchored ? 0.6f : 1f;
        public float HullTakenMul => Anchored ? 0.4f : 1f;

        private void ResetSkill()
        {
            skillOn = false;
            skillReadyAt = 0f;
            ramBonus = 0;
            if (guided != null) Destroy(guided.gameObject);
            guided = null;
            bayT = anchorT = 0f;
            if (ship != null) ship.SetBay(0f);
            if (ship is FighterShip fs) { fs.SetNacelles(0f); fs.SetShield(0f); }
            if (missilePart != null) missilePart.SetActive(true);
            if (missileFins != null) missileFins.SetActive(true);
        }

        // Manual에서 매 프레임 (ManualFly 앞)
        private void SkillTick(Station st, float dt)
        {
            string code = Code;
            if (code == null) return;
            bool press = !GrayboxHUD.Paused && GB.Pressed(Key.R);
            float now = Time.time;
            switch (code)
            {
                case "F04":   // 벡터 드리프트
                case "F15":   // 돌파
                    if (press && Skill == SkillState.Ready)
                    {
                        skillOn = true;
                        skillUntil = now + (code == "F04" ? 4f : 5f);
                        Sfx.At("hero.launch", ship.transform.position, 0.7f, code == "F04" ? 1.7f : 0.9f);
                        Alerts.Push(ship.Def.Skill, HeroCol, 1.2f);
                        shake = Mathf.Max(shake, 0.2f);
                    }
                    if (skillOn && now >= skillUntil) { skillOn = false; skillReadyAt = now + (code == "F04" ? 10f : 12f); }
                    if (code == "F15" && skillOn) Ram(st);
                    break;
                case "F11":   // 앵커 모드 (켜고 끔)
                    if (press)
                    {
                        skillOn = !skillOn;
                        Sfx.At("mt.hatch", ship.transform.position, 0.8f, skillOn ? 0.8f : 1.1f);
                        Alerts.Push(skillOn ? "앵커 모드 · 공중 고정 · 정면 방어막" : "앵커 해제", HeroCol, 1.2f);
                    }
                    anchorT = Mathf.MoveTowards(anchorT, skillOn ? 1f : 0f, dt / 0.8f);
                    if (ship is FighterShip fs) { fs.SetNacelles(anchorT); fs.SetShield(anchorT); }
                    break;
                case "F10":   // 콜드 스트라이크
                    if (press && Skill == SkillState.Ready)
                    {
                        skillOn = true;
                        cruiseFired = false;
                        skillUntil = now + 0.7f;   // 무장창 여는 시간 → 발사
                        Sfx.At("mt.hatch", ship.transform.position, 0.8f, 1.2f);
                        Alerts.Push("콜드 스트라이크 · 은신 · 무장창 개방", HeroCol, 1.4f);
                    }
                    bool open = skillOn;
                    bayT = Mathf.MoveTowards(bayT, open ? 1f : 0f, dt / 0.6f);
                    ship.SetBay(bayT);
                    if (skillOn && !cruiseFired && now >= skillUntil) { cruiseFired = true; LaunchCruise(st); }
                    if (skillOn && cruiseFired && guided == null)
                    {
                        // 미사일이 끝남 → 은신 2초 더 · 재사용
                        skillOn = false;
                        skillUntil = now;
                        skillReadyAt = now + 25f;
                    }
                    if (!skillOn && missilePart != null && !missilePart.activeSelf && now >= skillReadyAt)
                    {
                        missilePart.SetActive(true);   // 다시 실림
                        if (missileFins != null) missileFins.SetActive(true);
                    }
                    break;
            }
        }

        private void LaunchCruise(Station st)
        {
            FighterShip fs = ship as FighterShip;
            GameObject src = fs != null ? fs.Part("Stealth_HeavyMissile") : null;
            GameObject fins = fs != null ? fs.Part("Stealth_HeavyMissile_Fins") : null;
            missilePart = src;
            missileFins = fins;
            Renderer sr = src != null ? src.GetComponentInChildren<Renderer>() : null;
            Vector3 at = sr != null ? sr.bounds.center : ship.transform.TransformPoint(new Vector3(0f, -1.2f, 0f));
            GameObject look = null;
            if (src != null)
            {
                look = Instantiate(src, src.transform.position, src.transform.rotation);
                look.transform.localScale = src.transform.lossyScale;
                look.SetActive(true);
                if (fins != null)
                {
                    GameObject f2 = Instantiate(fins, fins.transform.position, fins.transform.rotation);
                    f2.transform.localScale = fins.transform.lossyScale;
                    f2.transform.SetParent(look.transform, true);
                    fins.SetActive(false);
                }
                src.SetActive(false);
            }
            float dmg = sec.Def.Stat[Lv] * 1.3f * 14f;
            guided = CruiseMissile.Launch(this, look, at, ship.transform.rotation, vel, dmg, st);
            skillUntil = Time.time;
            Sfx.At("mt.missile", at, 1f, 0.7f);
            shake = Mathf.Max(shake, 0.3f);
        }

        // 미사일이 터지거나 시간이 다 됨 (CruiseMissile이 부름)
        public void OnCruiseEnd() { guided = null; }

        // 돌파: 기체 둘레를 지나는 일반 적·데브리를 부숨
        private void Ram(Station st)
        {
            Vector3 p = ship.transform.position;
            float r0 = ship.Radius + 2f;
            for (int i = Debris.All.Count - 1; i >= 0; i--)
            {
                if (i >= Debris.All.Count) continue;
                Debris o = Debris.All[i];
                if (o == null || !o.Alive || o.Kind == TargetKind.Projectile || o is IBoss) continue;
                float rr = r0 + o.Size * 0.5f;
                if ((o.transform.position - p).sqrMagnitude > rr * rr) continue;
                if (o.HitFrom(99999f, p, null))
                {
                    st.AddModuleKill();
                    heat = 0f;
                    overheated = false;
                    ramBonus = 1;
                    GrayboxFx.Burst(o.transform.position, 2f, new Color(1f, 0.7f, 0.35f));
                    Sfx.At("st.hit", o.transform.position, 1f, 0.7f);
                    shake = Mathf.Max(shake, 0.35f);
                    MannedTurret.Feedback(o, true, false, o.transform.position, ship.transform.forward, 5f);
                }
            }
        }
    }

    // v103 Delta 대형 크루즈 미사일: 마우스로 직접 유도 (카메라가 따라감) · 데브리·적·정거장에 닿거나 적 4m 안이면 터짐 · 14초
    public class CruiseMissile : MonoBehaviour
    {
        public const float Life = 14f, Speed0 = 30f, SpeedMax = 120f, Turn = 75f, Blast = 26f;
        private HangarModule owner;
        private Station st;
        private Vector2 steer;
        private float speed, age, dmg;
        private bool done;
        public float Age01 => age / Life;

        public static CruiseMissile Launch(HangarModule owner, GameObject look, Vector3 at, Quaternion rot, Vector3 inherit, float dmg, Station st)
        {
            var go = new GameObject("CruiseMissile");
            go.transform.SetPositionAndRotation(at, rot);
            if (look != null)
            {
                look.transform.SetParent(go.transform, true);   // 무장창 안 자리 그대로
                foreach (Collider c in look.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            else GB.Prim(PrimitiveType.Cube, "Body", go.transform, Vector3.zero, new Vector3(0.6f, 0.6f, 3f), GB.Lit(new Color(0.3f, 0.3f, 0.32f)), default, false);
            go.transform.position = at - rot * Vector3.up * 1.2f;   // 아래로 떨어지며 점화
            var m = go.AddComponent<CruiseMissile>();
            m.owner = owner; m.st = st; m.dmg = dmg;
            m.speed = Speed0 + Mathf.Max(0f, Vector3.Dot(inherit, rot * Vector3.forward));
            return m;
        }

        public void AddSteer(Vector2 deg) { steer.x = Mathf.Clamp(steer.x + deg.x, -30f, 30f); steer.y = Mathf.Clamp(steer.y + deg.y, -30f, 30f); }

        void Update()
        {
            if (done) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            age += dt;
            speed = Mathf.MoveTowards(speed, SpeedMax, 60f * dt);
            float tr = Turn * dt;
            float y = Mathf.Clamp(steer.x, -tr, tr), p = Mathf.Clamp(steer.y, -tr, tr);
            steer -= new Vector2(y, p);
            steer *= Mathf.Exp(-6f * dt);
            transform.rotation = HangarModule.Unit(transform.rotation * Quaternion.Euler(-p, y, 0f));
            Vector3 p0 = transform.position, step = transform.forward * speed * dt;
            float sl = step.magnitude;
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            if (Physics.Raycast(p0, step / sl, out RaycastHit h, sl + 0.5f, mask, QueryTriggerInteraction.Ignore))
            {
                Boom(h.point, h.collider.GetComponentInParent<Debris>(), h.collider.GetComponent<Weakpoint>() != null);
                return;
            }
            foreach (Debris o in Debris.All)
            {
                if (o == null || !o.Alive || o.Kind != TargetKind.Enemy) continue;
                float rr = 4f + o.Size * 0.5f;
                if ((o.transform.position - p0).sqrMagnitude > rr * rr) continue;
                Boom(p0, o, false);
                return;
            }
            transform.position = p0 + step;
            if (Random.value < 0.8f) GrayboxFx.Puff(p0 - transform.forward * 1.6f, -transform.forward * 6f, 0.5f, new Color(0.75f, 0.72f, 0.7f), 0.6f);
            if (age >= Life) Boom(transform.position, null, false);
        }

        private void Boom(Vector3 at, Debris d, bool weak)
        {
            done = true;
            if (d != null && d.Alive)
            {
                bool kill = d.Hit(dmg * (weak ? 2f : 1f));
                if (kill && st != null) st.AddModuleKill();
                MannedTurret.Feedback(d, kill, weak, at, transform.forward, 50f);
            }
            if (st != null) TurretModule.Blast(at, Blast, dmg * 0.5f, d, st);
            WeaponFx.Explosion(at, Blast * 0.6f);
            PixelFx.Play(PixelFx.Explosion, at, Vector3.zero, 0.12f, null, 1f, 1f, Color.white);
            Sfx.Explode(at, 10f);
            if (owner != null) owner.OnCruiseEnd();
            Destroy(gameObject, 0.05f);
        }

        void OnDestroy() { if (!done && owner != null) owner.OnCruiseEnd(); }
    }
}
