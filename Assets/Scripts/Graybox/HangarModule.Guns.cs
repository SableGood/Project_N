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
                float a = o.AngleFrom(p, look, out Vector3 to);   // v217 큰 배는 보고 있는 선체로
                if (to.sqrMagnitude > 900f * 900f) continue;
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
            // v120 HUD: 지금 쏘면 조준 보조가 걸리는지 (고정 무장 · 기수 십자를 붉게)
            {
                Vector3 sp0 = ship.transform.position, gd = GunPoint - sp0;
                float spd = LeadSpeed > 0f ? LeadSpeed : float.PositiveInfinity;
                AssistReady = !ship.HasTurret && slotGuns.Count > 0 && gd.sqrMagnitude > 1f && AssistDir(sp0, gd.normalized, spd, out _);
            }
            if (ship.HasTurret) ship.AimTurret(AimPoint, dt);
            if (now - lastHeatShot > CoolDelay) heat = Mathf.Max(0f, heat - CoolRate * dt);
            if (overheated && heat <= HeatRecover) overheated = false;
            bool fire = Trigger && !overheated && !GrayboxHUD.Paused && !Guiding;   // v103 미사일 유도 중엔 안 쏨
            float baseDps = sec.Def.Stat[Lv] * Tuning.CraftDamageK;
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

        // v106 고정 무장 조준 보정: 조준선(화면 가운데)이 기수에서 GunGimbal° 안이면 고정 무장도 조준선 끝으로 모임 (Everspace식)
        //  더 벌어지면 기수 방향에서 GunGimbal°만큼만 조준선 쪽으로 꺾음 · HUD 기수 십자 = 이 점
        public static float GunGimbal => Tuning.CraftGunGimbal;   // v108 CSV tuning
        // v123 고정 무장이 모이는 점 = **카메라에서 기수 방향으로 뻗은 줄이 처음 닿는 것** (적 · 데브리 · 정거장 · 없으면 유효 사거리 ×1.2)
        //  사용자: 코일 저격이 조준점보다 조금 아래로 겨눠야 맞음 → 예전 = 기체 앞 300m 고정점 → 카메라(기체 뒤·위)와 시차가 나서 300m보다 가까운 적은 십자 아래로 지나감
        //  이제 십자는 기수 방향의 소실점(화면에서 움직이지 않음)이고, 그 밑에 보이는 것에 총이 모임 → 화면 십자 밑 = 맞는 곳
        public Vector3 PilotEye { get; set; }   // 카메라 자리 (OrbitCamera)
        private Vector3 gunPt;
        private int gunPtFrame = -1;
        public Vector3 GunPoint
        {
            get
            {
                if (ship == null) return Vector3.zero;
                if (gunPtFrame == Time.frameCount) return gunPt;
                gunPtFrame = Time.frameCount;
                Vector3 sp = ship.transform.position, fwd = ship.transform.forward;
                if (State != Mode.Manual) return gunPt = sp + fwd * Converge;
                Vector3 eye = PilotEye.sqrMagnitude > 0.01f ? PilotEye : sp;
                Vector3 d = fwd, to = AimPoint - eye;
                if (GunGimbal > 0f && to.sqrMagnitude > 1f)
                {
                    Vector3 want = to.normalized;
                    d = Vector3.Angle(fwd, want) <= GunGimbal ? want : Vector3.RotateTowards(fwd, want, GunGimbal * Mathf.Deg2Rad, 0f);
                }
                float far = Mathf.Max(250f, EffRange * 1.2f), near = Vector3.Dot(sp - eye, d) + 6f;   // 기체 앞 6m보다 가까운 것은 안 봄
                float dist = far;
                int mask = (1 << GB.DebrisLayer) | GB.StationMask;
                if (Physics.SphereCast(eye, 1.2f, d, out RaycastHit h, far, mask, QueryTriggerInteraction.Ignore) && h.distance > near) dist = h.distance;
                // 충돌체가 빠진 적(도약 진입)·작은 적: 줄 곁 3m + 크기 절반 안이면 그 거리
                foreach (Debris o in Debris.All)
                {
                    if (o == null || !o.Alive || (o.Kind == TargetKind.Projectile && !(o is EnemyShot es && es.Rocket))) continue;
                    if (o.Brush(eye, d, dist, 3f, out _, out float t) && t > near && t < dist) dist = t;   // v217
                }
                return gunPt = eye + d * dist;
            }
        }

        // v123 HUD 무장 조준점 모양: 첫 무장의 종류 · 퍼짐
        public GunKind PrimaryKind { get { foreach (SlotGun g in slotGuns) if (g != null) return g.Spec.Kind; return GunKind.Bullet; } }
        public float PrimarySpread { get { foreach (SlotGun g in slotGuns) if (g != null) return g.Spec.Spread; return 0.45f; } }

        // 칸 i의 총구 · 방향 (터렛 = 터렛 앞 · 고정 = GunPoint로 모임)
        //  v120 조준 보조 (사용자: 맞추기 너무 어려움): 표적 괄호의 리드 점(탄속 speed · 즉발 = 무한)이 총구 방향에서 CraftAimAssist° 안이면 그 점으로 쏨
        //   (v116에 없앤 6° 보정은 '화면 가운데'로 꺾던 것 · 이건 적이 기수 십자에 거의 겹쳤을 때만 적에게 붙음 → HUD 십자가 붉게)
        private void Aim(int slot, float spread, out Vector3 from, out Vector3 dir, float speed = 0f)
        {
            Transform mz = ship is FighterShip fs ? fs.SlotMuzzle(slot) : ship.Muzzle(slot);
            from = mz.position;
            bool turret = ship.Def != null && slot < ship.Def.Slots.Length && ship.Def.Slots[slot].Turret && ship.HasTurret;
            Vector3 gp = GunPoint - from;
            Vector3 d0 = turret ? ship.TurretForward : gp.sqrMagnitude > 1e-4f ? gp.normalized : ship.transform.forward;
            if (speed > 0f && AssistDir(from, d0, speed, out Vector3 ad)) { d0 = ad; assistShotT = Time.time; }
            dir = spread > 0f ? MannedTurret.Spread(d0, spread) : d0;
        }

        private float assistShotT = -9f;
        public bool AssistFiring => Time.time - assistShotT < 0.15f;   // v120 HUD: 방금 보조로 쏨
        public bool AssistReady { get; private set; }                  // v120 HUD: 지금 쏘면 보조가 걸림 (기수 십자 붉게)

        // 표적 괄호의 리드 점 (from에서 speed로 쏠 때 · speed = 무한이면 지금 자리)
        //  v123 탄은 기체의 옆·위아래 속도를 물려받지 않음 (쏜 방향 속도만 더함) → 리드 = 표적의 세상 속도 × 닿는 시간 (예전 = 상대 속도)
        private bool LeadPoint(Vector3 from, float speed, out Vector3 lp) => LeadPointFor(LockTarget, from, speed, out lp);
        private bool LeadPointFor(Debris t, Vector3 from, float speed, out Vector3 lp)
        {
            lp = Vector3.zero;
            if (t == null || !t.Alive) return false;
            Vector3 tp = t.AimFrom(from), tv = t.Velocity;   // v217
            if (float.IsInfinity(speed)) { lp = tp; return true; }
            Vector3 fwd = ship != null ? ship.transform.forward : Vector3.forward;
            float s = speed + Mathf.Max(0f, Vector3.Dot(vel, fwd));
            float tt = Vector3.Distance(from, tp) / s;
            for (int it = 0; it < 2; it++) tt = Vector3.Distance(from, tp + tv * tt) / s;
            lp = tp + tv * tt;
            return true;
        }
        // HUD 리드 ◇ (탄속 무장일 때)
        public bool HudLead(Debris t, out Vector3 lp)
        {
            lp = Vector3.zero;
            return LeadSpeed > 0f && ship != null && LeadPointFor(t, ship.transform.position, LeadSpeed, out lp);
        }

        private bool AssistDir(Vector3 from, Vector3 d0, float speed, out Vector3 dir)
        {
            dir = d0;
            if (Tuning.CraftAimAssist <= 0f || !LeadPoint(from, speed, out Vector3 lp)) return false;
            Vector3 to = lp - from;
            if (to.sqrMagnitude < 1f || Vector3.Angle(d0, to) > Tuning.CraftAimAssist) return false;
            dir = to.normalized;
            return true;
        }

        private void FireSlot(Station st, int slot, SlotGun g, GunSpec sp, float dmg)
        {
            float aimSpeed = sp.Kind == GunKind.Bullet || sp.Kind == GunKind.Mortar ? sp.Speed : sp.Kind == GunKind.Missile || sp.Kind == GunKind.Torpedo ? 0f : float.PositiveInfinity;   // v120 조준 보조 (유도 무장은 안 씀)
            Aim(slot, sp.Spread, out Vector3 from, out Vector3 dir, aimSpeed);
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            float cast = Mathf.Max(0.05f, Tuning.CraftHitCast);   // v120 즉발 판정 굵기 (예전 = 실선이라 거의 안 맞음)
            switch (sp.Kind)
            {
                case GunKind.Bullet:
                case GunKind.Mortar:
                    CraftShot.Fire(this, from, dir * (sp.Speed + Mathf.Max(0f, Vector3.Dot(vel, dir))), dmg, sp.Range / sp.Speed + 0.3f, sp.Col, sp.Width, sp.Kind == GunKind.Mortar ? sp.Blast : 0f, st);   // v123 옆·위아래 속도는 안 물려받음 (횡이동·상승 중에 탄이 옆으로 휘어 조준점을 벗어나던 것)
                    PixelFx.Play(PixelFx.MuzzleFlash, from + dir * 0.2f, dir, sp.Width * 1.6f / 22f * WeaponFx.Scale, null);
                    Sfx.At("hero.fire", from, sp.Kind == GunKind.Mortar ? 1f : 0.8f, sp.Kind == GunKind.Mortar ? 0.6f : sp.Width > 0.25f ? 0.85f : 1.15f);
                    shake = Mathf.Max(shake, sp.Kind == GunKind.Mortar ? 0.2f : 0.05f);
                    break;
                case GunKind.Flak:
                    for (int k = 0; k < sp.Pellets; k++)
                    {
                        Vector3 pd = MannedTurret.Spread(dir, sp.Spread);
                        Vector3 to = from + pd * sp.Range;
                        if (Physics.SphereCast(from, cast * 0.7f, pd, out RaycastHit h, sp.Range, mask, QueryTriggerInteraction.Ignore))
                        {
                            to = h.point;
                            ShotHit(h.collider.GetComponentInParent<Debris>(), h, from, pd, dmg / sp.Pellets, st, 1f, null, k == 0);   // v120 불꽃은 한 발만 크게 (8발 다 = 조각 낭비)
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
                    RaycastHit h = default;
                    Debris d = null;
                    bool any = false;
                    if (Physics.SphereCast(from, cast, dir, out h, sp.Range, mask, QueryTriggerInteraction.Ignore))
                    {
                        to = h.point;
                        d = h.collider.GetComponentInParent<Debris>();
                        any = true;
                    }
                    // v122 충돌체로 못 맞힌 적도 줄 가까이 지나가면 맞음 (사용자: 일부 무장이 맞았는데 안 맞음)
                    if (d == null && NearLine(from, dir, any ? h.distance : sp.Range, cast * 1.5f, null, lineHits) > 0)
                    {
                        d = lineHits[0];
                        to = SurfaceOn(d, from, dir);
                        h = default;
                        any = true;
                    }
                    if (any)
                    {
                        bool weak = h.collider != null && h.collider.GetComponent<Weakpoint>() != null;
                        ShotHit(d, h, from, dir, dmg, st, sp.Kind == GunKind.Sniper && weak ? 3f : 1f, h.collider == null ? to : (Vector3?)null);
                        if (sp.Kind == GunKind.Arc && d != null && d.Alive) d.Knock(-d.Velocity * 0.35f);   // 추진기 마비: 속도를 깎음
                    }
                    if (sp.Kind == GunKind.Sniper) TurretFx.RailShot(from, to, 0.35f, sp.Col, null);   // v122 코일 저격 = 대형 포탑 레일건과 같은 3D 빛줄기 (작게)
                    else WeaponFx.Beam(from, to, sp.Width * Tuning.CraftShotWidthMul, sp.Col, 0.06f);   // v120 굵게
                    if (sp.Kind == GunKind.Arc) WeaponFx.HitSpark(to, dir, 0.9f, sp.Col);
                    Sfx.At(sp.Kind == GunKind.Sniper ? "fp.WP03" : "hero.fire", from, 0.9f, sp.Kind == GunKind.Sniper ? 1.1f : 1.6f);
                    shake = Mathf.Max(shake, sp.Kind == GunKind.Sniper ? 0.25f : 0.04f);
                    break;
                }
                case GunKind.Pierce:
                {
                    // 관통 레일건: 줄 위의 모든 적·데브리를 뚫고 (정거장에서 멈춤)
                    float len = sp.Range;
                    if (Physics.Raycast(from, dir, out RaycastHit wall, sp.Range, GB.StationMask, QueryTriggerInteraction.Ignore)) len = wall.distance;
                    RaycastHit[] hs = Physics.SphereCastAll(from, cast * 1.3f, dir, len, 1 << GB.DebrisLayer, QueryTriggerInteraction.Ignore);   // v120 굵게
                    var done = new HashSet<Debris>();
                    var rail = new List<TurretFx.RailHit>();
                    foreach (RaycastHit h in hs)
                    {
                        Debris d = h.collider.GetComponentInParent<Debris>();
                        if (d == null || !done.Add(d)) continue;
                        Vector3 hp = h.distance > 0f ? h.point : SurfaceOn(d, from, dir);   // v120 구 판정: 처음부터 겹친 것은 point = 0
                        ShotHit(d, h, from, dir, dmg, st, h.collider.GetComponent<Weakpoint>() != null ? 1.5f : 1f, hp, false);
                        rail.Add(new TurretFx.RailHit { Pos = hp, Size = d.Size, Kill = !d.Alive, Target = d, Dmg = dmg });
                    }
                    // v122 충돌체로 못 맞힌 적(도약 진입 중 · 듬성한 모양)도 빛줄기 가까이면 관통 (사용자: 레일건이 맞았는데 안 맞음)
                    NearLine(from, dir, len, cast * 1.5f, done, lineHits);
                    foreach (Debris d in lineHits)
                    {
                        done.Add(d);
                        Vector3 hp = SurfaceOn(d, from, dir);
                        ShotHit(d, default, from, dir, dmg, st, 1f, hp, false);
                        rail.Add(new TurretFx.RailHit { Pos = hp, Size = d.Size, Kill = !d.Alive, Target = d, Dmg = dmg });
                    }
                    TurretFx.RailShot(from, from + dir * len, 0.55f, sp.Col, rail);   // v122 대형 포탑 레일건과 같은 3D 빛줄기 · 뚫은 자리마다 큰 섬광 (예전 = 얇은 2D 선)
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
                        // v122 대형 포탑 미사일 모델 · 3D 불꽃·연기·폭발 · 빠르게 (예전 70m/s 상자 = 기체보다 느려 뒤처지고 맞아도 티가 안 남) · 기체 속도를 더함 · 맞으면 명중 표시·소리
                        bool torp = sp.Kind == GunKind.Torpedo;
                        TurretModel.Missile("MT_A", out Mesh mm, out Material[] mmat);
                        float mspd = torp ? 130f : 180f;
                        Missile ms = LockTarget != null && LockTarget.Alive
                            ? Missile.Launch(mp, LockTarget, each, sp.Blast, 0.6f, st, mm, mmat, torp ? 1f : 0.55f, dir + side.normalized * 0.3f, Vector3.Distance(mp, LockTarget.AimFrom(mp)) / mspd * 1.6f + 2f)
                            : Missile.Rocket(mp, dir, each, sp.Blast, 0.6f, st, mm, mmat, torp ? 1f : 0.55f, sp.Range / 100f);
                        if (ms != null)
                        {
                            ms.HitEnemies = true;   // v106 폭발이 적도 맞힘
                            ms.Heavy = true;
                            ms.Speed = mspd;
                            ms.Agility = mspd * 2.6f;
                            ms.SmokeGap = 10f;
                            ms.OnHit = VolleyHit;
                            ms.Inherit(vel);
                        }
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
            Aim(slot, 0f, out Vector3 from, out Vector3 dir, float.PositiveInfinity);
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            Vector3 to = from + dir * sp.Range;
            bool hitAny = Physics.SphereCast(from, Mathf.Max(0.05f, Tuning.CraftHitCast), dir, out RaycastHit h, sp.Range, mask, QueryTriggerInteraction.Ignore);   // v120 굵게
            // v122 충돌체로 못 맞힌 적도 광선 가까이면 지짐
            if ((!hitAny || h.collider.GetComponentInParent<Debris>() == null) && NearLine(from, dir, hitAny ? h.distance : sp.Range, Tuning.CraftHitCast * 1.5f, null, lineHits) > 0)
            {
                Debris nd = lineHits[0];
                to = SurfaceOn(nd, from, dir);
                bool nk = nd.HitFrom(dps * dt * RangeK(Vector3.Distance(from, to)), from, null);
                if (nk) { st.AddModuleKill(); MannedTurret.Feedback(nd, true, false, to, dir, Vector3.Distance(from, to)); }
                else { MannedTurret.MarkHit(false, false); HitFlash.Ping(nd, 0.4f); }
                if (Random.value < dt * 12f) Impact(nd, to, from);
                hitAny = false;
            }
            else if (hitAny)
            {
                to = h.point;
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d != null && d.Alive)
                {
                    bool kill = d.HitFrom(dps * dt * RangeK(h.distance), from, null);
                    if (kill) { st.AddModuleKill(); MannedTurret.Feedback(d, true, false, h.point, dir, h.distance); }
                    else { MannedTurret.MarkHit(false, false); HitFlash.Ping(d, 0.4f); }   // v120 지지는 동안 명중 표시 · 번쩍 (예전 = 처치 때만)
                }
                if (Random.value < dt * 12f) Impact(d, h.point, from);   // v120 3D 착탄 불꽃 (초당 12번쯤)
            }
            WeaponFx.Beam(from, to, sp.Width * widthMul * 1.5f, sp.Col, 0.04f);   // v120 굵게
            AddHeat(sp.Heat * SkillHeatMul * dt);
            if (Random.value < dt * 8f) Sfx.At("hero.fire", from, 0.35f, 0.5f);
            shake = Mathf.Max(shake, 0.04f);
        }

        // v122 즉발 판정 보강: 줄(from → dir · len) 가까이(pad + 크기 절반) 지나는 살아 있는 적·데브리·적 로켓 (가까운 순) — 충돌체가 꺼져 있거나(도약 진입) 모양이 듬성해 구 판정이 빠뜨린 것
        private static readonly List<Debris> lineHits = new List<Debris>();
        private static int NearLine(Vector3 from, Vector3 dir, float len, float pad, HashSet<Debris> skip, List<Debris> outList)
        {
            outList.Clear();
            foreach (Debris o in Debris.All)
            {
                if (o == null || !o.Alive || (skip != null && skip.Contains(o))) continue;
                if (o.Kind == TargetKind.Projectile && !(o is EnemyShot es && es.Rocket)) continue;
                if (!o.Brush(from, dir, len, pad, out _, out float t)) continue;   // v217 큰 배 = 남아 있는 선체 곁
                if (!o.Hollow && (t <= 0f || t >= len)) continue;
                outList.Add(o);
            }
            if (outList.Count > 1) outList.Sort((a, b) => Vector3.Dot(a.transform.position - from, dir).CompareTo(Vector3.Dot(b.transform.position - from, dir)));
            return outList.Count;
        }

        // 줄이 지나간 적의 겉 자리 (가운데에서 줄 쪽으로 크기 절반 · 쏜 쪽으로 조금)
        private static Vector3 SurfaceOn(Debris o, Vector3 from, Vector3 dir)
        {
            if (o.Hollow && o.Brush(from, dir, 5000f, 4f, out Vector3 hull, out _)) return hull;   // v217
            Vector3 q = o.transform.position;
            Vector3 c = from + dir * Vector3.Dot(q - from, dir);
            return q + Vector3.ClampMagnitude(c - q, o.Size * 0.5f) - dir * (o.Size * 0.3f);
        }

        private float RangeK(float dist)
        {
            float eff = EffRange;
            return dist <= eff ? 1f : Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(eff, eff * 2.5f, dist));
        }

        // 맞음 처리 (CraftShot도 부름) · at = 맞은 자리 (없으면 h.point) · fx = 착탄 불꽃을 낼지 (산탄은 한 발만)
        //  v120 타격감: 2D 그림 → 3D 착탄 불꽃(대형 포탑 개틀링과 같은 별 섬광·불티 · 맞은 적을 따라감) + 적 하얗게 번쩍 + 명중 표시 · 철판/처치 소리
        public void ShotHit(Debris d, RaycastHit h, Vector3 from, Vector3 dir, float dmg, Station st, float mul, Vector3? at = null, bool fx = true)
        {
            Vector3 p = at ?? h.point;
            if (d == null) { if (fx) Impact(null, p, from); return; }   // 정거장 벽 등
            if (!d.Alive) return;
            bool weak = h.collider != null && h.collider.GetComponent<Weakpoint>() != null;
            bool kill = d.HitFrom(dmg * mul * RangeK(Vector3.Distance(from, p)), from, null);
            if (!kill) d.Knock(dir * 0.3f);
            else if (st != null) st.AddModuleKill();
            MannedTurret.MarkHit(kill, weak);
            bool enemy = d.Kind == TargetKind.Enemy;
            if (Time.time - lastHitSfx > 0.045f || kill)   // 같은 프레임 여러 발이면 한 번만
            {
                lastHitSfx = Time.time;
                Sfx.Play(weak ? "mt.hitweak" : enemy ? "mt.hit.metal" : "mt.hitrock", 0.9f, Random.Range(0.94f, 1.12f));
            }
            if (kill && enemy) Sfx.Play("mt.kill");
            if (fx) Impact(d, p, from);
            HitFlash.Ping(d, kill ? 1f : 0.6f);
        }
        private float lastHitSfx = -9f;

        private static void Impact(Debris d, Vector3 p, Vector3 from)
        {
            TurretFx.BulletImpact(new TracerFx.Spec { From = from, To = p, Hit = true, Rock = d == null || d.Kind != TargetKind.Enemy, Target = d });
        }
    }

    // v101 탄속 있는 탄 (기관포 · 레이저 · 박격포): 짧은 빛줄기로 날아가다 데브리·적·정거장에 닿거나 적 가까이 지나가면 맞음
    //  v120 사용자: 맞추기 너무 어려움 · 투사체를 키우자 → 3D 도트 예광탄(대형 포탑 개틀링과 같은 선 · 바깥 색 + 안쪽 흰 심) · 굵기 ×2.2 · 화면에서 최소 3점
    //       적 곁을 지나가면 맞는 거리 3 → 6m (Tuning.CraftHitRadius) · 맞으면 3D 착탄 불꽃(TurretFx.BulletImpact)
    public class CraftShot : MonoBehaviour
    {
        private HangarModule owner;
        private Station st;
        private Vector3 vel, origin;   // v106 origin = 쏜 자리 (사거리 감쇄)
        private float dmg, life, blast, len, width;
        private LineRenderer lr, core;

        public static void Fire(HangarModule owner, Vector3 from, Vector3 vel, float dmg, float life, Color col, float width, float blast, Station st)
        {
            var go = new GameObject("CraftShot");
            go.transform.position = from;
            var s = go.AddComponent<CraftShot>();
            s.owner = owner; s.vel = vel; s.dmg = dmg; s.life = life; s.blast = blast; s.st = st; s.origin = from;
            s.len = Mathf.Clamp(vel.magnitude * 0.03f, 3f, 16f) * (blast > 0f ? 0.3f : 1f);
            s.width = width * Tuning.CraftShotWidthMul * (blast > 0f ? 1.6f : 1f);
            s.lr = FxKit.NewLine("Glow", go.transform);
            s.lr.startColor = new Color(col.r, col.g, col.b, 0f);   // 꼬리 (0번 = 뒤)
            s.lr.endColor = col;                                      // 머리
            s.core = FxKit.NewLine("Core", go.transform);
            Color hot = Color.Lerp(col, Color.white, 0.75f);
            s.core.startColor = new Color(hot.r, hot.g, hot.b, 0f);
            s.core.endColor = hot;
            s.Draw(from);
        }

        private void Draw(Vector3 p)
        {
            Vector3 d = vel.normalized;
            float px = FxKit.Px(p);
            float l = Mathf.Max(len, px * 12f);
            lr.SetPosition(0, p - d * l);
            lr.SetPosition(1, p);
            lr.widthMultiplier = Mathf.Max(width, px * 3f);
            core.SetPosition(0, p - d * l * 0.55f);
            core.SetPosition(1, p);
            core.widthMultiplier = Mathf.Max(width * 0.4f, px * 1.2f);
        }

        private bool byMe;   // v184
        void Awake() { byMe = NetWorld.Mine; }
        void Update() { using (NetWorld.Me(byMe)) Step(); }
        private void Step()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            life -= dt;
            Vector3 p0 = transform.position, step = vel * dt;
            float sl = step.magnitude;
            int mask = (1 << GB.DebrisLayer) | GB.StationMask;
            if (sl > 1e-4f && Physics.Raycast(p0, step / sl, out RaycastHit h, sl, mask, QueryTriggerInteraction.Ignore)) { Hit(h.collider.GetComponentInParent<Debris>(), h, h.point); return; }
            // 적 가까이 지나감 (빠른 적을 맞히기 쉽게 · v120 3 → 6m(Tuning.CraftHitRadius) + 크기 절반)
            foreach (Debris o in Debris.All)
            {
                if (o == null || !o.Alive || o.Kind != TargetKind.Enemy) continue;
                if (!o.Brush(p0, sl > 1e-4f ? step / sl : vel.normalized, sl, o.Hollow ? 1.5f : Tuning.CraftHitRadius, out Vector3 c, out _)) continue;   // v120 맞은 자리 = 선체 겉 · v217 큰 배 = 남아 있는 선체 (예전 = 가운데 공 안에 들면 허공에서도 터짐)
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
                bool kill = d != null && d.Alive && d.HitAt(dmg, at);
                if (kill && st != null) st.AddModuleKill();
                if (d != null) { MannedTurret.MarkHit(kill, false); Sfx.Play(kill ? "mt.kill" : "mt.hit.heavy", 1f); }   // v122 명중 표시·소리
                if (st != null) TurretModule.Blast(at, blast, dmg * 0.7f, d, st, true, false);   // v106 적도 · v122 2D 상자 폭발 대신
                TurretFx.Explosion(at, blast * 0.45f, 1.2f, d);   // v122 3D 폭발 (예전 2D 도트 그림)
                Sfx.At("mt.exp", at, 0.9f, Random.Range(1f, 1.15f));
                var z = new GameObject("PlasmaPool").AddComponent<CraftPool>();
                z.Init(at, blast * 0.8f, dmg * 0.25f, st);
                Destroy(gameObject);
                return;
            }
            if (owner != null) owner.ShotHit(d, h, origin, dir, dmg, st, 1f, at);   // v106 쏜 자리 기준 (예전엔 탄 위치라 감쇄가 안 먹음) · v120 3D 착탄 불꽃은 ShotHit
            Destroy(gameObject);
        }
    }

    // 플라즈마 장판: 1초마다 반경 안 적에게 열 피해 (3번)
    public class CraftPool : MonoBehaviour
    {
        private float r, dmg, next, nextBit;
        private static readonly Color PoolCol = new Color(0.45f, 1f, 0.7f);
        private int left = 3;
        private Station st;

        public void Init(Vector3 at, float radius, float tick, Station station)
        {
            transform.position = at; r = radius; dmg = tick; st = station; next = Time.time + 1f;
        }

        private bool byMe;   // v184
        void Awake() { byMe = NetWorld.Mine; }
        void Update() { using (NetWorld.Me(byMe)) Step(); }
        private void Step()
        {
            // v157 일렁이는 플라스마 덩어리 (프레임 수와 상관없이 초당 22개) + 피해를 주는 순간 빛 폭발
            if (Time.time >= nextBit && !FxPiece.Crowded)
            {
                nextBit = Time.time + 0.045f;
                DotFx.Puff(transform.position + Random.insideUnitSphere * r * 0.6f, Vector3.up * r * 0.15f, r * 0.34f, PoolCol, 0.5f);
            }
            if (Time.time < next) return;
            next = Time.time + 1f;
            if (st != null) TurretModule.Blast(transform.position, r, dmg, null, st, true, false);   // v106 장판이 적에게도
            DotFx.Boom(transform.position, r * 0.7f, PoolCol);
            if (--left <= 0) Destroy(gameObject);
        }
    }
}
