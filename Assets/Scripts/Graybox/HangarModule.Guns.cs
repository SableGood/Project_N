using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v101 함재기 무장 14종 사격 (우주선 탭에서 단 무장 · 칸마다 따로 쏨 · 과열은 하나로 모음)
    //  기본 초당 피해 = 격납고 Lv 스탯 × 1.3 (예전 HERO01 기관포와 같음) × 무장 배율 Dps · 유효 사거리 밖은 줄어듦
    //  탄속 있는 무장 = CraftShot (기체 속도를 더해 날아감 · 표적 가까이 지나가면 맞음) → HUD 리드 조준점
    //  즉발 = 산탄·아크·코일 저격·관통 레일건 · 지속 광선 = 서멀 컷터(쏠수록 굵고 셈)·헤비 빔 · 유도 = 마이크로 미사일·어뢰 (표적 괄호에 락온, 없으면 곧게)
    //  Drift 터렛에 M을 달면 둘 (연사 ×2) · HERO01은 예전 위 포탑 기관포 그대로
    public enum GunKind { Bullet, Flak, Arc, Sniper, Pierce, Beam, Missile, Torpedo, Mortar }

    public class GunSpec
    {
        public GunKind Kind;
        public float Rate, Dps, Heat, Speed, Spread, Range = 600f, Blast, Width = 0.22f;
        public int Pellets = 1;
        public Color Col = new Color(1f, 0.85f, 0.5f);
        public float SpinUp, Ramp;   // 개틀링 예열(초) · 광선이 세지는 시간(초)
    }

    public partial class HangarModule
    {
        private static readonly Color Amber = new Color(1f, 0.8f, 0.45f), Red = new Color(1f, 0.35f, 0.3f), Cyan = new Color(0.4f, 0.9f, 1f), Violet = new Color(0.75f, 0.6f, 1f), Plasma = new Color(0.5f, 1f, 0.75f);
        // Heat = 계속 쏠 때 초당 과열 (1 = 1초에 과열)
        public static readonly Dictionary<string, GunSpec> Specs = new Dictionary<string, GunSpec>
        {
            { "S-01", new GunSpec { Kind = GunKind.Bullet, Rate = 12f, Dps = 0.8f, Heat = 0.10f, Speed = 700f, Spread = 0.5f, Col = Amber } },
            { "S-02", new GunSpec { Kind = GunKind.Missile, Rate = 3f, Dps = 0.9f, Heat = 0.08f, Blast = 5f, Range = 700f, Col = Amber } },
            { "S-03", new GunSpec { Kind = GunKind.Flak, Rate = 2.5f, Dps = 1.4f, Heat = 0.12f, Spread = 4f, Pellets = 8, Range = 220f, Col = Amber } },
            { "S-04", new GunSpec { Kind = GunKind.Arc, Rate = 6f, Dps = 0.45f, Heat = 0.12f, Range = 320f, Col = Cyan, Width = 0.12f } },
            { "S-05", new GunSpec { Kind = GunKind.Bullet, Rate = 10f, Dps = 1.0f, Heat = 0.20f, Speed = 2000f, Spread = 0.3f, Col = Red, Width = 0.16f } },
            { "M-01", new GunSpec { Kind = GunKind.Bullet, Rate = 6f, Dps = 1.0f, Heat = 0.11f, Speed = 550f, Spread = 0.6f, Col = Amber, Width = 0.32f } },
            { "M-02", new GunSpec { Kind = GunKind.Bullet, Rate = 14f, Dps = 1.1f, Heat = 0.18f, Speed = 1800f, Spread = 0.4f, Col = Red, Width = 0.18f } },
            { "M-03", new GunSpec { Kind = GunKind.Beam, Dps = 1.4f, Heat = 0.24f, Range = 350f, Ramp = 2f, Col = new Color(1f, 0.55f, 0.2f), Width = 0.2f } },
            { "M-04", new GunSpec { Kind = GunKind.Sniper, Rate = 0.8f, Dps = 1.1f, Heat = 0.10f, Range = 900f, Col = Cyan, Width = 0.18f } },
            { "M-05", new GunSpec { Kind = GunKind.Torpedo, Rate = 1f, Dps = 1.3f, Heat = 0.08f, Blast = 9f, Range = 800f, Col = Amber } },
            { "L-01", new GunSpec { Kind = GunKind.Bullet, Rate = 25f, Dps = 1.7f, Heat = 0.15f, Speed = 600f, Spread = 1.2f, SpinUp = 1f, Col = Amber, Width = 0.3f } },
            { "L-02", new GunSpec { Kind = GunKind.Pierce, Rate = 0.6f, Dps = 1.9f, Heat = 0.12f, Range = 1000f, Col = Cyan, Width = 0.5f } },
            { "L-03", new GunSpec { Kind = GunKind.Mortar, Rate = 0.7f, Dps = 1.6f, Heat = 0.12f, Speed = 130f, Blast = 18f, Range = 700f, Col = Plasma, Width = 0.9f } },
            { "L-04", new GunSpec { Kind = GunKind.Beam, Dps = 3.0f, Heat = 0.45f, Range = 500f, Col = Violet, Width = 0.9f } },
        };

        private class SlotGun { public GunSpec Spec; public int Count = 1; public float Next, Spin, Ramp; public int Salvo; }
        private readonly List<SlotGun> slotGuns = new List<SlotGun>();
        private bool gunsReady;

        public Debris LockTarget { get; private set; }   // 표적 괄호 (조준 방향 12° 안 · 900m 안 · 가장 가까운 각)
        private float nextLock;
        // HUD 리드 조준점: 탄속 있는 첫 무장 (없으면 0)
        public float LeadSpeed { get; private set; }
        public bool NoWeapons => gunsReady && slotGuns.Count == 0;

        private void BuildGuns()
        {
            gunsReady = true;
            slotGuns.Clear();
            LeadSpeed = 0f;
            FighterDef d = ship != null ? ship.Def : null;
            if (d == null) return;
            for (int i = 0; i < d.Slots.Length; i++)
            {
                CraftWeaponDef w = Fighters.Equipped(d, i);
                if (w == null || !Specs.TryGetValue(w.Code, out GunSpec sp)) { slotGuns.Add(null); continue; }
                slotGuns.Add(new SlotGun { Spec = sp, Count = d.Slots[i].TwinM && w.Size == WSize.M ? 2 : 1 });
                if (LeadSpeed <= 0f && sp.Speed > 0f) LeadSpeed = sp.Speed;
            }
            if (slotGuns.TrueForAll(g => g == null)) slotGuns.Clear();
        }

        private void FindLock()
        {
            if (Time.time < nextLock) return;
            nextLock = Time.time + 0.2f;
            Vector3 p = ship.transform.position, look = PilotLook.sqrMagnitude > 0.5f ? PilotLook.normalized : ship.transform.forward;
            Debris best = null;
            float bestA = 12f;
            foreach (Debris o in Debris.All)
            {
                if (o == null || !o.Alive || o.Kind != TargetKind.Enemy) continue;
                Vector3 to = o.transform.position - p;
                if (to.sqrMagnitude > 900f * 900f) continue;
                float a = Vector3.Angle(look, to);
                if (a < bestA) { bestA = a; best = o; }
            }
            LockTarget = best;
        }

        // 함재기 사격 (Manual에서 매 프레임)
        private void CraftGunsTick(Station st, float dt)
        {
            if (!gunsReady) BuildGuns();
            FindLock();
            float now = Time.time;
            if (ship.HasTurret) ship.AimTurret(AimPoint, dt);
            if (now - lastHeatShot > CoolDelay) heat = Mathf.Max(0f, heat - CoolRate * dt);
            if (overheated && heat <= HeatRecover) overheated = false;
            bool fire = Trigger && !overheated && !GrayboxHUD.Paused && !Guiding;   // v103 미사일 유도 중엔 안 쏨
            float baseDps = sec.Def.Stat[Lv] * 1.3f;
            for (int i = 0; i < slotGuns.Count; i++)
            {
                SlotGun g = slotGuns[i];
                if (g == null) continue;
                GunSpec sp = g.Spec;
                g.Spin = Mathf.MoveTowards(g.Spin, fire ? 1f : 0f, dt / Mathf.Max(0.05f, sp.SpinUp > 0f ? sp.SpinUp : 0.05f));
                if (sp.Kind == GunKind.Beam)
                {
                    g.Ramp = fire ? Mathf.Min(1f, g.Ramp + dt / Mathf.Max(0.01f, sp.Ramp)) : 0f;
                    if (fire) FireBeam(st, i, sp, SkillRateMul * baseDps * sp.Dps * g.Count * (sp.Ramp > 0f ? 0.45f + 0.85f * g.Ramp : 1f), dt, 0.6f + 0.6f * g.Ramp);
                    continue;
                }
                if (!fire || now < g.Next) continue;
                if (sp.SpinUp > 0f && g.Spin < 0.98f) { if (g.Spin > 0.3f && Random.value < 0.25f) Sfx.At("hero.fire", ship.transform.position, 0.4f, 0.7f); continue; }
                float rate = sp.Rate * g.Count * SkillRateMul;
                g.Next = Mathf.Max(g.Next + 1f / rate, now - 1f / rate);
                float dmg = baseDps * sp.Dps * g.Count / rate;
                if (ramBonus > 0) { dmg *= 2f; ramBonus = 0; }   // v103 Lancer 돌파로 부순 뒤 한 발
                FireSlot(st, i, g, sp, dmg);
                AddHeat(sp.Heat * SkillHeatMul / rate);
            }
        }

        private void AddHeat(float h)
        {
            heat += h;
            lastHeatShot = Time.time;
            if (heat >= 1f) { heat = 1f; overheated = true; Trigger = false; Sfx.At("mt.hatch", ship.transform.position, 0.7f, 1.8f); }
        }

        // 칸 i의 총구 · 방향 (터렛 = 터렛 앞 · 고정 = 기수 방향 Converge m에서 모임)
        private void Aim(int slot, float spread, out Vector3 from, out Vector3 dir)
        {
            Transform mz = ship is FighterShip fs ? fs.SlotMuzzle(slot) : ship.Muzzle(slot);
            from = mz.position;
            bool turret = ship.Def != null && slot < ship.Def.Slots.Length && ship.Def.Slots[slot].Turret && ship.HasTurret;
            Vector3 d0 = turret ? ship.TurretForward : (ship.transform.position + ship.transform.forward * Converge - from).normalized;
            dir = spread > 0f ? MannedTurret.Spread(d0, spread * SkillSpreadMul) : d0;
        }

        private void FireSlot(Station st, int slot, SlotGun g, GunSpec sp, float dmg)
        {
            Aim(slot, sp.Spread, out Vector3 from, out Vector3 dir);
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            switch (sp.Kind)
            {
                case GunKind.Bullet:
                case GunKind.Mortar:
                    CraftShot.Fire(this, from, dir * sp.Speed * SkillShotSpeedMul + vel, dmg, sp.Range / sp.Speed + 0.3f, sp.Col, sp.Width, sp.Kind == GunKind.Mortar ? sp.Blast : 0f, st);
                    PixelFx.Play(PixelFx.MuzzleFlash, from + dir * 0.2f, dir, sp.Width * 1.6f / 22f * WeaponFx.Scale, null);
                    Sfx.At("hero.fire", from, sp.Kind == GunKind.Mortar ? 1f : 0.8f, sp.Kind == GunKind.Mortar ? 0.6f : sp.Width > 0.25f ? 0.85f : 1.15f);
                    shake = Mathf.Max(shake, sp.Kind == GunKind.Mortar ? 0.2f : 0.05f);
                    break;
                case GunKind.Flak:
                    for (int k = 0; k < sp.Pellets; k++)
                    {
                        Vector3 pd = MannedTurret.Spread(dir, sp.Spread);
                        Vector3 to = from + pd * sp.Range;
                        if (Physics.Raycast(from, pd, out RaycastHit h, sp.Range, mask, QueryTriggerInteraction.Ignore))
                        {
                            to = h.point;
                            ShotHit(h.collider.GetComponentInParent<Debris>(), h, from, pd, dmg / sp.Pellets, st, 1f);
                        }
                        WeaponFx.Bullet(FireStyle.Shotgun, from, to, k == 0);
                    }
                    PixelFx.Play(PixelFx.MuzzleFlash, from, dir, 0.6f / 22f * WeaponFx.Scale, null);
                    Sfx.At("fp.WP02", from, 0.9f, 1.1f);
                    shake = Mathf.Max(shake, 0.15f);
                    break;
                case GunKind.Arc:
                case GunKind.Sniper:
                {
                    Vector3 to = from + dir * sp.Range;
                    if (Physics.Raycast(from, dir, out RaycastHit h, sp.Range, mask, QueryTriggerInteraction.Ignore))
                    {
                        to = h.point;
                        Debris d = h.collider.GetComponentInParent<Debris>();
                        bool weak = h.collider.GetComponent<Weakpoint>() != null;
                        ShotHit(d, h, from, dir, dmg, st, sp.Kind == GunKind.Sniper && weak ? 3f : 1f);
                        if (sp.Kind == GunKind.Arc && d != null && d.Alive) d.Knock(-d.Velocity * 0.35f);   // 추진기 마비: 속도를 깎음
                    }
                    WeaponFx.Beam(from, to, sp.Width, sp.Col, sp.Kind == GunKind.Arc ? 0.06f : 0.12f);
                    if (sp.Kind == GunKind.Arc) WeaponFx.HitSpark(to, -dir, 0.6f);
                    Sfx.At(sp.Kind == GunKind.Sniper ? "fp.WP03" : "hero.fire", from, 0.9f, sp.Kind == GunKind.Sniper ? 1.1f : 1.6f);
                    shake = Mathf.Max(shake, sp.Kind == GunKind.Sniper ? 0.25f : 0.04f);
                    break;
                }
                case GunKind.Pierce:
                {
                    // 관통 레일건: 줄 위의 모든 적·데브리를 뚫고 (정거장에서 멈춤)
                    float len = sp.Range;
                    if (Physics.Raycast(from, dir, out RaycastHit wall, sp.Range, GB.StationMask, QueryTriggerInteraction.Ignore)) len = wall.distance;
                    RaycastHit[] hs = Physics.RaycastAll(from, dir, len, 1 << GB.DebrisLayer, QueryTriggerInteraction.Ignore);
                    var done = new HashSet<Debris>();
                    foreach (RaycastHit h in hs)
                    {
                        Debris d = h.collider.GetComponentInParent<Debris>();
                        if (d == null || !done.Add(d)) continue;
                        ShotHit(d, h, from, dir, dmg, st, h.collider.GetComponent<Weakpoint>() != null ? 1.5f : 1f);
                    }
                    WeaponFx.Beam(from, from + dir * len, sp.Width, sp.Col, 0.25f);
                    Sfx.At("fp.WP03", from, 1.1f, 0.8f);
                    shake = Mathf.Max(shake, 0.45f);
                    vel -= ship.transform.forward * 6f;   // 반동
                    break;
                }
                case GunKind.Missile:
                case GunKind.Torpedo:
                {
                    // 유도: 표적 괄호(락온)에 · 없으면 곧게 (어뢰 = 4발 한 묶음 · 미사일 = 2발씩 번갈아)
                    int n = sp.Kind == GunKind.Torpedo ? 4 : 2;
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 side = ship.transform.right * ((k - (n - 1) * 0.5f) * 0.8f);
                        Vector3 mp = from + side;
                        float each = dmg / n;
                        if (LockTarget != null && LockTarget.Alive)
                            Missile.Launch(mp, LockTarget, each, sp.Blast, 0.6f, st, null, null, sp.Kind == GunKind.Torpedo ? 1.6f : 0.8f, dir + side.normalized * 0.3f, Vector3.Distance(mp, LockTarget.transform.position) / 60f + 2f);
                        else Missile.Rocket(mp, dir, each, sp.Blast, 0.6f, st, null, null, sp.Kind == GunKind.Torpedo ? 1.6f : 0.8f, sp.Range / 100f);
                    }
                    PixelFx.Play(PixelFx.MuzzleFlash, from, dir, 0.5f / 22f * WeaponFx.Scale, null);
                    Sfx.At("mt.missile", from, 0.8f, sp.Kind == GunKind.Torpedo ? 0.8f : 1.3f);
                    break;
                }
            }
        }

        // 지속 광선 (이번 프레임 몫)
        private void FireBeam(Station st, int slot, GunSpec sp, float dps, float dt, float widthMul)
        {
            Aim(slot, 0f, out Vector3 from, out Vector3 dir);
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            Vector3 to = from + dir * sp.Range;
            if (Physics.Raycast(from, dir, out RaycastHit h, sp.Range, mask, QueryTriggerInteraction.Ignore))
            {
                to = h.point;
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d != null && d.Alive)
                {
                    bool kill = d.HitFrom(dps * dt * RangeK(h.distance), from, null);
                    if (kill) { st.AddModuleKill(); MannedTurret.Feedback(d, true, false, h.point, dir, h.distance); }
                }
                if (Random.value < 0.4f) WeaponFx.HitSpark(h.point, -dir, 0.5f);
            }
            WeaponFx.Beam(from, to, sp.Width * widthMul, sp.Col, 0.04f);
            AddHeat(sp.Heat * SkillHeatMul * dt);
            if (Random.value < dt * 8f) Sfx.At("hero.fire", from, 0.35f, 0.5f);
            shake = Mathf.Max(shake, 0.04f);
        }

        private float RangeK(float dist)
        {
            float eff = EffRange;
            return dist <= eff ? 1f : Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(eff, eff * 2.5f, dist));
        }

        // 맞음 처리 (CraftShot도 부름)
        public void ShotHit(Debris d, RaycastHit h, Vector3 from, Vector3 dir, float dmg, Station st, float mul)
        {
            if (d == null) { WeaponFx.HitSpark(h.point, -dir, 0.6f); return; }
            if (!d.Alive) return;
            bool weak = h.collider != null && h.collider.GetComponent<Weakpoint>() != null;
            bool kill = d.HitFrom(dmg * mul * RangeK(Vector3.Distance(from, h.point)), from, null);
            if (!kill) d.Knock(dir * 0.3f);
            else if (st != null) st.AddModuleKill();
            MannedTurret.Feedback(d, kill, weak, h.point, dir, Vector3.Distance(from, h.point));
        }
    }

    // v101 탄속 있는 탄 (기관포 · 레이저 · 박격포): 짧은 빛줄기로 날아가다 데브리·적·정거장에 닿거나 적 가까이 지나가면 맞음
    public class CraftShot : MonoBehaviour
    {
        private static Material mat;
        private HangarModule owner;
        private Station st;
        private Vector3 vel;
        private float dmg, life, blast, len;
        private LineRenderer lr;

        public static void Fire(HangarModule owner, Vector3 from, Vector3 vel, float dmg, float life, Color col, float width, float blast, Station st)
        {
            var go = new GameObject("CraftShot");
            go.transform.position = from;
            var s = go.AddComponent<CraftShot>();
            s.owner = owner; s.vel = vel; s.dmg = dmg; s.life = life; s.blast = blast; s.st = st;
            s.len = Mathf.Clamp(vel.magnitude * 0.02f, 1.2f, 9f) * (blast > 0f ? 0.25f : 1f);
            if (mat == null) mat = GB.Additive(Texture2D.whiteTexture, Color.white);
            s.lr = go.AddComponent<LineRenderer>();
            s.lr.sharedMaterial = mat;
            s.lr.positionCount = 2;
            s.lr.useWorldSpace = true;
            s.lr.startWidth = width * (blast > 0f ? 1.6f : 1f);
            s.lr.endWidth = width * 0.3f;
            s.lr.startColor = col;
            s.lr.endColor = new Color(col.r, col.g, col.b, 0f);
            s.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.Draw(from);
        }

        private void Draw(Vector3 p)
        {
            Vector3 d = vel.normalized;
            lr.SetPosition(0, p);
            lr.SetPosition(1, p - d * len);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            life -= dt;
            Vector3 p0 = transform.position, step = vel * dt;
            float sl = step.magnitude;
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            if (sl > 1e-4f && Physics.Raycast(p0, step / sl, out RaycastHit h, sl, mask, QueryTriggerInteraction.Ignore)) { Hit(h.collider.GetComponentInParent<Debris>(), h, h.point); return; }
            // 적 가까이 지나감 (빠른 적을 맞히기 쉽게 · 3m + 크기 절반)
            foreach (Debris o in Debris.All)
            {
                if (o == null || !o.Alive || o.Kind != TargetKind.Enemy) continue;
                float rr = 3f + o.Size * 0.5f;
                Vector3 q = o.transform.position;
                float tt = sl > 1e-4f ? Mathf.Clamp01(Vector3.Dot(q - p0, step) / (sl * sl)) : 0f;
                Vector3 c = p0 + step * tt;
                if ((c - q).sqrMagnitude > rr * rr) continue;
                var fake = new RaycastHit { point = c };
                Hit(o, fake, c);
                return;
            }
            if (life <= 0f) { if (blast > 0f) Hit(null, new RaycastHit { point = p0 }, p0); else Destroy(gameObject); return; }
            transform.position = p0 + step;
            Draw(transform.position);
        }

        private void Hit(Debris d, RaycastHit h, Vector3 at)
        {
            Vector3 dir = vel.normalized;
            if (blast > 0f)
            {
                // 플라즈마 박격포: 터지고 그 자리에 열 장판 (1초마다 두 번 더)
                if (d != null && d.Alive && d.Hit(dmg) && st != null) st.AddModuleKill();
                if (st != null) TurretModule.Blast(at, blast, dmg * 0.7f, d, st);
                WeaponFx.Explosion(at, blast * 0.6f);
                var z = new GameObject("PlasmaPool").AddComponent<CraftPool>();
                z.Init(at, blast * 0.8f, dmg * 0.25f, st);
                Destroy(gameObject);
                return;
            }
            if (owner != null) owner.ShotHit(d, h, transform.position, dir, dmg, st, 1f);
            Destroy(gameObject);
        }
    }

    // 플라즈마 장판: 1초마다 반경 안 적에게 열 피해 (3번)
    public class CraftPool : MonoBehaviour
    {
        private float r, dmg, next;
        private int left = 3;
        private Station st;

        public void Init(Vector3 at, float radius, float tick, Station station)
        {
            transform.position = at; r = radius; dmg = tick; st = station; next = Time.time + 1f;
        }

        void Update()
        {
            if (Random.value < 0.5f) GrayboxFx.Puff(transform.position + Random.insideUnitSphere * r * 0.6f, Vector3.zero, r * 0.25f, new Color(0.45f, 1f, 0.7f), 0.5f);
            if (Time.time < next) return;
            next = Time.time + 1f;
            if (st != null) TurretModule.Blast(transform.position, r, dmg, null, st);
            if (--left <= 0) Destroy(gameObject);
        }
    }
}
