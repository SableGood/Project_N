using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v103 함재기 고유 스킬 (R) — 기획: 프로젝트 문서 fighter-lineup
    //  ForwardSwept 요격 일제 사격 (v120 · 예전 벡터 드리프트 — 사용자: 용도는 알겠는데 의미가 애매 · 요격기답게 → 선택지 중 '요격 미사일 일제 사격' 고름)
    //    R 누르는 동안: 조준 둘레 원(22°) 안 적·적 로켓을 하나씩 잠금 (0.3초 · 최대 6) → 떼면(또는 5초) 날개 밑에서 고속 요격 미사일(230m/s) 6발 모두 (v122 잠근 표적에 고르게 · 하나면 6발 다)
    //    한 발 = 격납고 Stat × 1.3 × 1.6 · 폭발 4m · 재사용 12초 · 잠근 게 없으면 재사용 없이 취소 (수치 = Tuning Volley*)
    //  Delta 콜드 스트라이크: 은신(분사구 끔 · 제자리) → 무장창이 열리고 대형 크루즈 미사일 → 카메라가 미사일로 넘어가 마우스로 직접 유도 (14초)
    //                        닿으면 큰 피해 (기본 초당 피해 × 14 · 약점 ×2 · 반경 26m) → 카메라가 돌아오고 문이 닫힘 · 재사용 25초 (미사일 다시 실림)
    //  Drift 앵커 모드: 켜고 끔 · 가변 추진기가 아래로 90° 돌며 공중에 고정 (선회 60% → v116 ×2: 포탑처럼 빠르게 겨눔) · 정면 방어막(받는 충돌 피해 40%) · 터렛 발열 −40% · 연사 ×1.5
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
        private bool Anchored => skillOn && Code == "F11";
        private bool Breaking => skillOn && Code == "F15";
        // v108 수치 = Tuning (CSV tuning)
        private float SkillTurnMul => Anchored ? Tuning.AnchorTurnMul : Breaking ? Tuning.BreachTurnMul : 1f;
        private float SkillAccelMul => Breaking ? Tuning.BreachAccelMul : 1f;
        private float SkillSpeedMul => Breaking ? Tuning.BreachSpeedMul : 1f;

        // v120 ForwardSwept 요격 일제 사격 (HUD가 읽음)
        private readonly List<Debris> volleyLocks = new List<Debris>(), volleyPlan = new List<Debris>(), volleyDrop = new List<Debris>();
        private readonly Dictionary<Debris, float> volleyAcq = new Dictionary<Debris, float>();
        private float volleyNext;
        private int volleyIx;
        public bool VolleyLocking => skillOn && Code == "F04";
        public IReadOnlyList<Debris> VolleyLocks => volleyLocks;
        public IReadOnlyDictionary<Debris, float> VolleyAcquiring => volleyAcq;
        public static int VolleyMax => Mathf.Clamp(Mathf.RoundToInt(Tuning.VolleyMaxLocks), 1, 12);
        private float SkillRateMul => Anchored ? Tuning.AnchorRateMul : 1f;
        private float SkillHeatMul => Anchored ? Tuning.AnchorHeatMul : 1f;

        // 탑승·귀환 때 스킬 끔 · v106 재사용 대기는 남김 (다시 타면 초기화되던 것) · 쓰는 중이었으면 그 재사용을 걸어 둠
        private void ResetSkill()
        {
            if (skillOn && Code != null && Code != "F11") skillReadyAt = Mathf.Max(skillReadyAt, Time.time + SkillCooldown(Code));
            skillOn = false;
            ramBonus = 0;
            volleyLocks.Clear(); volleyPlan.Clear(); volleyAcq.Clear();   // v120
            if (guided != null) Destroy(guided.gameObject);
            guided = null;
            bayT = anchorT = 0f;
            if (ship != null) ship.SetBay(0f);
            if (ship is FighterShip fs) { fs.SetNacelles(0f); fs.SetShield(0f); }
            bool loaded = Time.time >= skillReadyAt;   // 미사일은 재사용이 끝나야 다시 실림
            if (missilePart != null) missilePart.SetActive(loaded);
            if (missileFins != null) missileFins.SetActive(loaded);
        }

        private static float SkillCooldown(string code) => code == "F04" ? Tuning.VolleyCooldown : code == "F15" ? Tuning.BreachCooldown : code == "F10" ? Tuning.ColdCooldown : 0f;

        // Manual에서 매 프레임 (ManualFly 앞)
        private void SkillTick(Station st, float dt)
        {
            string code = Code;
            if (code == null) return;
            bool press = !GrayboxHUD.Paused && GB.Pressed(Key.R);
            float now = Time.time;
            switch (code)
            {
                case "F04":   // v120 요격 일제 사격: 누르는 동안 잠금 → 떼면 발사
                {
                    bool held = !GrayboxHUD.Paused && GB.Held(Key.R);
                    VolleyFire(st, now);
                    if (skillOn)
                    {
                        VolleyAcquire(dt);
                        if (!held || now >= skillUntil)
                        {
                            skillOn = false;
                            volleyAcq.Clear();
                            volleyLocks.RemoveAll(x => x == null || !x.Alive);
                            if (volleyLocks.Count == 0) { Sfx.Play("ui.deny"); break; }   // 잠근 게 없음 = 재사용 없이 취소
                            // v122 늘 6발 모두 (사용자: 하나에 한 발이 아니라 · 표적이 하나면 6발 다) → 잠근 표적에 돌아가며 고르게
                            int shots = VolleyMax, nt = volleyLocks.Count;
                            for (int i = 0; i < shots; i++) volleyPlan.Add(volleyLocks[i % nt]);
                            volleyLocks.Clear();
                            volleyNext = now + 0.05f;
                            skillReadyAt = now + SkillCooldown(code);
                            Alerts.Push($"요격 일제 사격 · 표적 {nt} · {shots}발", HeroCol, 1.2f);
                            Sfx.At("mt.hatch", ship.transform.position, 0.8f, 1.4f);
                        }
                    }
                    else if (press && Skill == SkillState.Ready)
                    {
                        skillOn = true;
                        skillUntil = now + Tuning.VolleyWindow;
                        volleyLocks.Clear();
                        volleyAcq.Clear();
                        Sfx.Play("ui.hover", 0.8f, 0.9f);
                        Alerts.Push("요격 일제 사격 · 표적 잠금 (R을 떼면 발사)", HeroCol, 1.2f);
                    }
                    break;
                }
                case "F15":   // 돌파
                    if (press && Skill == SkillState.Ready)
                    {
                        skillOn = true;
                        skillUntil = now + Tuning.BreachTime;
                        Sfx.Play("craft.ab.ignite", 1.1f, 0.85f);
                        Alerts.Push(ship.Def.Skill, HeroCol, 1.2f);
                        shake = Mathf.Max(shake, 0.2f);
                    }
                    if (skillOn && now >= skillUntil) { skillOn = false; skillReadyAt = now + SkillCooldown(code); }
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
                        skillReadyAt = now + SkillCooldown(code);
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
            float dmg = sec.Def.Stat[Lv] * Tuning.CraftDamageK * Tuning.CruiseDamageMul;
            guided = CruiseMissile.Launch(this, look, at, ship.transform.rotation, vel, dmg, st);
            skillUntil = Time.time;
            Sfx.At("mt.missile", at, 1f, 0.7f);
            shake = Mathf.Max(shake, 0.3f);
        }

        // 미사일이 터지거나 시간이 다 됨 (CruiseMissile이 부름)
        public void OnCruiseEnd() { guided = null; }

        // ── v120 요격 일제 사격 ──
        // 조준 둘레 원 안 적·적 로켓을 하나씩 잠금 (여럿을 같이 · 원 밖으로 나가면 처음부터)
        private void VolleyAcquire(float dt)
        {
            Camera c = FxKit.Cam;
            Vector3 eye = c != null ? c.transform.position : ship.transform.position;
            Vector3 f = PilotLook.sqrMagnitude > 0.5f ? PilotLook.normalized : ship.transform.forward;
            float cosHalf = Mathf.Cos(Mathf.Clamp(Tuning.VolleyCone, 2f, 60f) * Mathf.Deg2Rad);
            volleyDrop.Clear();
            foreach (KeyValuePair<Debris, float> kv in volleyAcq) volleyDrop.Add(kv.Key);
            foreach (Debris d in volleyDrop) if (!VolleyTarget(d, eye, f, cosHalf)) volleyAcq.Remove(d);
            volleyLocks.RemoveAll(x => x == null || !x.Alive);
            int max = VolleyMax;
            if (volleyLocks.Count >= max) return;
            float lt = Mathf.Max(0.05f, Tuning.VolleyLockTime);
            foreach (Debris d in Debris.All)
            {
                if (d == null || volleyLocks.Contains(d) || !VolleyTarget(d, eye, f, cosHalf)) continue;
                volleyAcq.TryGetValue(d, out float pr);
                pr += dt / lt;
                if (pr < 1f) { volleyAcq[d] = pr; continue; }
                volleyAcq.Remove(d);
                volleyLocks.Add(d);
                Sfx.Play("ui.hover", 0.8f, 1.3f + volleyLocks.Count * 0.06f);
                if (volleyLocks.Count >= max) { volleyAcq.Clear(); Sfx.Play("ui.select", 0.9f, 1.3f); return; }
            }
        }

        private static bool VolleyTarget(Debris d, Vector3 eye, Vector3 f, float cosHalf)
        {
            if (d == null || !d.Alive || !d.Threat) return false;
            if (d.Kind == TargetKind.Debris) return false;                                            // 데브리는 기관포로
            if (d.Kind == TargetKind.Projectile && !(d is EnemyShot es && es.Rocket)) return false;   // 적 탄 중 로켓만 요격
            float a = d.AngleFrom(eye, f, out Vector3 to), m = to.magnitude;   // v217
            return m > 5f && m <= 900f && a <= Mathf.Acos(Mathf.Clamp(cosHalf, -1f, 1f)) * Mathf.Rad2Deg;
        }

        // 잠근 표적마다 한 발 (0.06초 간격 · 날개 밑 왼쪽/오른쪽 번갈아 옆으로 튀어나갔다가 꺾음)
        private void VolleyFire(Station st, float now)
        {
            while (volleyPlan.Count > 0 && now >= volleyNext)
            {
                Debris d = volleyPlan[0];
                volleyPlan.RemoveAt(0);
                volleyNext += 0.06f;
                if (d == null || !d.Alive || ship == null) continue;
                Transform s = ship.transform;
                float side = (volleyIx++ & 1) == 0 ? -1f : 1f, w = Mathf.Max(1.5f, ship.Radius * 0.45f);
                Vector3 mp = s.position + s.right * (side * w) - s.up * 0.5f;
                Vector3 kick = (s.forward * 0.55f + s.right * (side * 0.75f) - s.up * 0.3f).normalized;
                float dist = Vector3.Distance(mp, d.AimFrom(mp));
                float dmg = sec.Def.Stat[Lv] * Tuning.CraftDamageK * Tuning.VolleyDamageMul;
                TurretModel.Missile("MT_A", out Mesh mm, out Material[] mmat);
                float spd = Mathf.Max(60f, Tuning.VolleySpeed);
                Missile m = Missile.Launch(mp, d, dmg, Tuning.VolleyBlast, 0.5f, st, mm, mmat, 0.9f, kick, dist / spd * 1.6f + 1.5f);
                if (m != null)
                {
                    m.HitEnemies = true;
                    m.Heavy = true;              // 3D 분사 불꽃 · 연기 꼬리 · 3D 폭발 (대형 포탑 미사일과 같음)
                    m.Speed = spd;
                    m.Agility = spd * 3.2f;      // 빠르게 꺾음 (요격기 · 날쌘 적)
                    m.SmokeGap = 16f;            // 빨라서 연기 뭉치를 성기게 (6발 × 230m/s)
                    m.OnHit = VolleyHit;
                }
                FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, mp + kick * 0.6f, Random.rotation, Vector3.one * FxKit.S(mp, 1.8f, 9f), Vector3.one * FxKit.S(mp, 0.6f, 3f), Color.white, new Color(1f, 0.55f, 0.15f, 0f), 0.08f);
                Sfx.At("mt.missile", mp, 0.75f, Random.Range(1.3f, 1.45f));
                shake = Mathf.Max(shake, 0.12f);
            }
        }

        private void VolleyHit(Debris d, bool kill)
        {
            MannedTurret.MarkHit(kill, false);
            bool enemy = d != null && d.Kind == TargetKind.Enemy;
            Sfx.Play(enemy ? "mt.hit.heavy" : "mt.hitrock", 1f);
            if (kill && enemy) Sfx.Play("mt.kill");
        }

        // 돌파: 기체 둘레를 지나는 일반 적·데브리를 부숨
        //  v106 큰 것(엘리트 · 크기 5 이상 = 냉각 제압정·강습 수송선·포격함·거대 덩어리)은 즉사 대신 충격 피해(RamEliteDamage, 0.8초에 한 번) + 기체가 튕겨 나옴 · 보스는 그대로 제외
        public const float RamEliteGap = 0.8f, RamBigSize = 5f;   // 큰 것 충격 피해 = Tuning.BreachBigDamage
        private float nextEliteRam;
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
                if (o.Size >= RamBigSize || (o is Enemy en && en.Def != null && en.Def.Elite))
                {
                    if (Time.time < nextEliteRam) continue;
                    nextEliteRam = Time.time + RamEliteGap;
                    bool k = o.HitFrom(Tuning.BreachBigDamage, p, null);
                    if (k) st.AddModuleKill();
                    Vector3 away = p - o.transform.position;
                    away = away.sqrMagnitude > 1e-4f ? away.normalized : -ship.transform.forward;
                    vel = away * Mathf.Max(12f, vel.magnitude * 0.5f);   // 튕겨 나옴
                    GrayboxFx.Burst(p - away * ship.Radius, 2.4f, new Color(1f, 0.7f, 0.35f));
                    Sfx.At("mt.hit.heavy", p, 1.2f, 0.75f);
                    shake = Mathf.Max(shake, 0.55f);
                    MannedTurret.Feedback(o, k, false, o.transform.position, ship.transform.forward, 5f);
                    continue;
                }
                if (o.HitFrom(99999f, p, null))
                {
                    st.AddModuleKill();
                    heat = 0f;
                    overheated = false;
                    ramBonus = 1;
                    GrayboxFx.Burst(o.transform.position, 2f, new Color(1f, 0.7f, 0.35f));
                    Sfx.At("mt.hit.heavy", o.transform.position, 1.2f, 0.8f);
                    shake = Mathf.Max(shake, 0.35f);
                    MannedTurret.Feedback(o, true, false, o.transform.position, ship.transform.forward, 5f);
                }
            }
        }
    }

    // v103 Delta 대형 크루즈 미사일: 마우스로 직접 유도 (카메라가 따라감) · 데브리·적·정거장에 닿거나 적 4m 안이면 터짐 · 14초
    public class CruiseMissile : MonoBehaviour
    {
        public const float Speed0 = 30f, SpeedMax = 120f, Turn = 75f;
        public static float Life => Tuning.CruiseLife;     // v108 CSV tuning
        public static float Blast => Tuning.CruiseBlast;
        private HangarModule owner;
        private Station st;
        private Vector2 steer;
        private float speed, age, dmg, smokeAt;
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

        void Update() { using (NetWorld.Me()) Step(); }   // v184 늘 내가 쏜 것
        private void Step()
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
                if (!o.Brush(p0, transform.forward, 0.01f, 4f, out _, out _)) continue;   // v217
                Boom(p0, o, false);
                return;
            }
            transform.position = p0 + step;
            TurretFx.MissileFlame(p0 - transform.forward * 1.6f, 1f);
            smokeAt += step.magnitude;
            if (smokeAt >= (FxPiece.Crowded ? 9f : 4f)) { smokeAt = 0f; TurretFx.MissileSmoke(p0 - transform.forward * 1.8f, -transform.forward, 1f); }
            if (age >= Life) Boom(transform.position, null, false);
        }

        private void Boom(Vector3 at, Debris d, bool weak)
        {
            done = true;
            if (d != null && d.Alive)
            {
                bool kill = d.HitAt(dmg * (weak ? 2f : 1f), at);
                if (kill && st != null) st.AddModuleKill();
                MannedTurret.Feedback(d, kill, weak, at, transform.forward, 50f);
            }
            if (st != null) TurretModule.Blast(at, Blast, dmg * 0.5f, d, st, true, false);   // v106 주변 적도
            TurretFx.Explosion(at, Blast * 0.6f, 1.3f, d);   // v157 큰 미사일 = 대형 포탑 폭발 그대로 (예전 = 네모 + 2D 그림 둘 겹침)
            Sfx.Explode(at, 10f);
            if (owner != null) owner.OnCruiseEnd();
            Destroy(gameObject, 0.05f);
        }

        void OnDestroy() { if (!done && owner != null) owner.OnCruiseEnd(); }
    }
}
