using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v148 모함을 지키는 작전 (명왕성 · 카론, StageRule.Escort): 정거장 곁(중심에서 108m)에 멈춘 EXODUS
    //  - 도약 준비가 330초에 걸쳐 0 → 100% · 선체가 절반 아래면 60% 속도 · 100%이고 공성함이 없으면 도약 = 작전 성공 · 선체 0 = 작전 실패
    //  - 적의 절반은 정거장 대신 모함 겉면(Spots)에 붙어 선체를 깎음 (Enemy.Raid) · 모함도 근접 방어포로 조금 거듦
    //  - 모함 지원(H)은 도약 없이 이 모함이 (Support.Host) · 보급 투하는 모함 선체도 15% 고침
    //  - 충돌체 없음 (탄은 지나감) · Spots = MS01 겉면에서 뽑은 자리 (배 기준 m) + 바깥 방향
    public class EscortShip : MonoBehaviour
    {
        public static EscortShip Now { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Now = null; }

        public const float Dist = 108f, HurtSlow = 0.6f;
        private const float CiwsRange = 95f, CiwsGap = 0.55f, CiwsDamage = 11f;

        public Mothership Ship { get; private set; }
        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public float Hp01 => MaxHp > 0f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
        public float Jump { get; private set; }          // 도약 준비 0~1
        public bool Slowed => Hp01 < 0.5f;
        public bool Arrived { get; private set; }
        public bool Leaving { get; private set; }
        public bool Alive => Hp > 0f && !Leaving && Ship != null;
        public float LastHit { get; private set; } = -99f;
        public Vector3 Center => Ship != null ? Ship.transform.position : transform.position;

        private Station station;
        private Vector3 home;
        private float nextCiws, nextFire, warnAt = -99f;
        private int[] used;

        private static readonly float[] Spots =
        {
            -42.5f, 2.0f, -98.0f, -1.00f, 0.00f, 0.00f,  -41.1f, -14.0f, -98.0f, -0.88f, 0.47f, 0.00f,  -29.6f, 2.0f, -70.0f, -0.86f, 0.42f, -0.28f,  -30.9f, -14.0f, -70.0f, -0.96f, 0.00f, -0.26f,
            -31.6f, 2.0f, -52.0f, -0.89f, 0.46f, 0.01f,  -33.4f, -14.0f, -52.0f, -1.00f, 0.00f, 0.00f,  -35.6f, 2.0f, 30.0f, -1.00f, 0.00f, 0.00f,  -35.6f, -14.0f, 30.0f, -1.00f, 0.00f, 0.00f,
            -35.6f, 2.0f, 52.0f, -1.00f, 0.00f, 0.00f,  -35.5f, -14.0f, 52.0f, -1.00f, 0.00f, 0.00f,  -17.0f, 2.0f, 76.0f, -1.00f, 0.00f, 0.00f,  -17.1f, -14.0f, 76.0f, -1.00f, 0.00f, 0.00f,
            -13.5f, 2.0f, 98.0f, -1.00f, 0.00f, 0.00f,  -24.0f, -14.0f, 98.0f, -0.98f, 0.00f, 0.20f,  -11.0f, 2.0f, 114.0f, -0.89f, 0.45f, 0.11f,  -15.9f, -14.0f, 114.0f, -0.96f, 0.00f, 0.30f,
            42.5f, 2.0f, -98.0f, 1.00f, -0.00f, 0.00f,  41.1f, -14.0f, -98.0f, 0.88f, 0.47f, 0.00f,  29.6f, 2.0f, -70.0f, 0.86f, 0.42f, -0.28f,  30.9f, -14.0f, -70.0f, 0.96f, 0.00f, -0.26f,
            31.6f, 2.0f, -52.0f, 0.89f, 0.46f, 0.01f,  33.4f, -14.0f, -52.0f, 1.00f, 0.00f, 0.00f,  35.6f, 2.0f, 30.0f, 1.00f, 0.00f, 0.00f,  35.6f, -14.0f, 30.0f, 1.00f, 0.00f, 0.00f,
            35.6f, 2.0f, 52.0f, 1.00f, 0.00f, 0.00f,  35.6f, -14.0f, 52.0f, 1.00f, 0.00f, 0.00f,  17.0f, 2.0f, 76.0f, 1.00f, -0.00f, 0.00f,  17.1f, -14.0f, 76.0f, 1.00f, 0.00f, 0.00f,
            13.5f, 2.0f, 98.0f, 1.00f, 0.00f, 0.00f,  24.0f, -14.0f, 98.0f, 0.98f, 0.00f, 0.20f,  11.0f, 2.0f, 114.0f, 0.89f, 0.45f, 0.11f,  15.9f, -14.0f, 114.0f, 0.96f, 0.00f, 0.30f,
            -9.0f, 5.0f, -100.0f, 0.00f, 1.00f, -0.01f,  9.0f, 5.0f, -100.0f, 0.00f, 1.00f, -0.01f,  -9.0f, 5.7f, -78.0f, 0.00f, 1.00f, -0.09f,  9.0f, 5.7f, -78.0f, 0.00f, 1.00f, -0.09f,
            -9.0f, 22.2f, -60.0f, 0.00f, 1.00f, 0.00f,  9.0f, 22.2f, -60.0f, -0.00f, 1.00f, 0.00f,  -9.0f, 8.8f, 48.0f, -0.46f, 0.89f, 0.00f,  9.0f, 8.8f, 48.0f, 0.46f, 0.89f, 0.00f,
            -9.0f, 8.8f, 70.0f, -0.46f, 0.89f, 0.00f,  9.0f, 8.8f, 70.0f, 0.46f, 0.89f, 0.00f,  -9.0f, 8.0f, 92.0f, -0.46f, 0.89f, 0.02f,  9.0f, 8.0f, 92.0f, 0.46f, 0.89f, 0.02f,
            -9.0f, 4.5f, 112.0f, 0.00f, 0.99f, 0.15f,  9.0f, 4.5f, 112.0f, -0.00f, 0.99f, 0.15f,  -12.0f, -30.9f, -90.0f, -0.00f, -1.00f, -0.05f,  12.0f, -30.9f, -90.0f, 0.00f, -1.00f, -0.05f,
            -12.0f, -32.6f, -60.0f, -0.00f, -1.00f, -0.01f,  12.0f, -32.6f, -60.0f, 0.00f, -1.00f, -0.01f,  -12.0f, -32.8f, 60.0f, -0.00f, -1.00f, 0.00f,  12.0f, -32.8f, 60.0f, 0.00f, -1.00f, -0.00f,
            -12.0f, -29.8f, 95.0f, -0.45f, -0.88f, 0.16f,  12.0f, -29.8f, 95.0f, 0.45f, -0.88f, 0.16f,  -6.0f, -4.0f, 127.7f, 0.00f, 0.00f, 1.00f,  6.0f, -4.0f, 127.7f, 0.00f, 0.00f, 1.00f,
            -12.0f, 2.0f, -117.2f, 0.00f, 0.00f, -1.00f,  12.0f, 2.0f, -117.2f, 0.00f, 0.00f, -1.00f,
        };
        public static int SpotCount => Spots.Length / 6;
        private static Vector3 P(int i) => new Vector3(Spots[i * 6], Spots[i * 6 + 1], Spots[i * 6 + 2]);
        private static Vector3 N(int i) => new Vector3(Spots[i * 6 + 3], Spots[i * 6 + 4], Spots[i * 6 + 5]);
        public Vector3 SpotPos(int i) => Ship.W(P(i));
        public Vector3 SpotNormal(int i) => Ship.Dir(N(i)).normalized;

        // outward = 정거장에서 모함 쪽 (수평) · 옆구리를 정거장 쪽으로
        public static EscortShip Create(Station st, Vector3 outward)
        {
            outward.y = 0f;
            outward = outward.normalized;
            Vector3 at = st.transform.position + outward * Dist + Vector3.up * 5f;
            Mothership m = Mothership.Spawn(at, Mothership.Level(Vector3.Cross(Vector3.up, outward)));
            if (m == null) return null;
            var e = m.gameObject.AddComponent<EscortShip>();
            e.Ship = m;
            e.station = st;
            e.home = at;
            e.MaxHp = e.Hp = Tuning.EscortHp;
            e.used = new int[SpotCount];
            m.Lights(Mothership.Room.Outside);
            Now = e;
            e.StartCoroutine(e.Arrive());
            return e;
        }

        void OnDestroy() { if (Now == this) { Now = null; if (Support.Host == Ship) Support.Host = null; } }

        private IEnumerator Arrive()
        {
            Ship.ArriveWarp(home, 1f);
            Sfx.Play("en.warpbig", 0.8f, 1.2f);
            JumpFx.Arrive(Ship, home, 0.4f);   // v202
            for (float t = 0f; t < 1.3f; t += Time.deltaTime)
            {
                Ship.ArriveWarp(home, 1f - Mathf.Clamp01(t / 0.4f));
                yield return null;
            }
            Ship.ArriveWarp(home, 0f);
            Ship.SetThrust(0f);
            foreach (Vector3 r in Mothership.RcsBow) Ship.Rcs(r, Vector3.forward, 9f);
            Arrived = true;
            Support.Host = Ship;
        }

        void Update()
        {
            if (!Arrived || !Alive || station == null || station.Dead) return;
            float dt = Time.deltaTime, now = Time.time;
            if (dt <= 0f) return;
            Jump = Mathf.Min(1f, Jump + dt / Tuning.EscortJumpTime * (Slowed ? HurtSlow : 1f));
            Ship.SetThrust(0.05f + 0.3f * Jump);
            // 다친 만큼 겉면 곳곳에서 불똥과 연기
            if (Hp01 < 0.7f && now >= nextFire)
            {
                nextFire = now + Mathf.Lerp(0.25f, 1.1f, Hp01 / 0.7f);
                int i = Random.Range(0, SpotCount);
                Vector3 p = SpotPos(i), n = SpotNormal(i);
                PixelFx.Play(PixelFx.Puff, p + n * 1.5f, Vector3.zero, Random.Range(0.12f, 0.22f), null, 0.7f, 0.7f, new Color(0.45f, 0.43f, 0.42f), n * 3f);
                if (Hp01 < 0.4f) GrayboxFx.Burst(p, 2.4f, new Color(1f, 0.6f, 0.25f));
            }
            Ciws(now);
        }

        // 근접 방어포: 가까운 적 하나를 가볍게 (붙은 적 먼저)
        private void Ciws(float now)
        {
            if (now < nextCiws) return;
            nextCiws = now + CiwsGap;
            Enemy best = null;
            float bd = CiwsRange * CiwsRange;
            foreach (Debris d in Debris.All)
            {
                if (!(d is Enemy e) || !e.Alive || !e.Raiding) continue;
                float q = (e.transform.position - Center).sqrMagnitude;
                if (q < bd) { bd = q; best = e; }
            }
            if (best == null) return;
            // 표적에서 20m 넘게 떨어진 가장 가까운 자리에서 쏨
            Vector3 t = best.transform.position, from = Center + Vector3.up * 24f;
            float fd = float.MaxValue;
            for (int i = 0; i < SpotCount; i += 3)
            {
                Vector3 p = SpotPos(i) + SpotNormal(i) * 1.5f;
                float q = (p - t).sqrMagnitude;
                if (q > 400f && q < fd && Vector3.Dot(t - p, SpotNormal(i)) > 0f) { fd = q; from = p; }
            }
            WeaponFx.Bullet(FireStyle.Minigun, from, t, true);
            best.HitFrom(CiwsDamage * (1f + ShipUps.Val("CANNON")), from, null);
        }

        // ── 적이 붙을 자리: 다가오는 쪽을 보는 면 · 덜 쓴 자리 먼저 ──
        public int Take(Vector3 from)
        {
            int best = 0;
            float bs = float.MinValue;
            for (int i = 0; i < SpotCount; i++)
            {
                Vector3 to = from - SpotPos(i);
                float s = Vector3.Dot(to.normalized, SpotNormal(i)) * 2f - to.magnitude * 0.004f - used[i] * 1.5f + Random.value * 0.7f;
                if (s > bs) { bs = s; best = i; }
            }
            used[best]++;
            return best;
        }
        public void Release(int i) { if (i >= 0 && i < used.Length) used[i] = Mathf.Max(0, used[i] - 1); }

        public void Damage(float d, Vector3 at)
        {
            if (!Alive || station == null || station.Dead || NetWorld.Guest) return;   // v183 선체는 방장 것
            Hp -= d;
            LastHit = Time.time;
            if (Time.time - warnAt > 25f)
            {
                warnAt = Time.time;
                Comms.Say("적이 모함 선체를 깎고 있습니다.", CommsKind.Warn, 4f);
            }
            if (Hp > 0f) return;
            Hp = 0f;
            StartCoroutine(Blow());
        }

        // v183 손님: 방장이 보낸 선체 · 도약 준비
        public void NetSet(float hp01, float jump)
        {
            Jump = jump;
            float h = MaxHp * hp01;
            if (h < Hp - 0.5f) LastHit = Time.time;
            if (Hp <= 0f) return;
            Hp = h;
            if (Hp <= 0f && !Leaving) StartCoroutine(Blow());
        }
        public void Repair(float frac) { if (NetWorld.Guest) return; if (Alive) Hp = Mathf.Min(MaxHp, Hp + MaxHp * frac); }

        private IEnumerator Blow()
        {
            Comms.Say("모함이… 모함을 잃었습니다.", CommsKind.Alert, 6f);
            for (float t = 0f; t < 3f; t += 0.14f)
            {
                int i = Random.Range(0, SpotCount);
                TurretFx.Explosion(SpotPos(i), Random.Range(9f, 18f), 1.3f);
                Sfx.Explode(SpotPos(i), 30f);
                for (float w = 0f; w < 0.14f; w += Time.deltaTime) yield return null;
            }
            ShipFlame.Flash(Center, 260f, new Color(1f, 0.7f, 0.4f) * 0.6f, 0.8f);
            Sfx.Play("exp.boss", 1f, 0.7f);
            if (Ship != null) foreach (Renderer r in Ship.GetComponentsInChildren<Renderer>()) r.enabled = false;
            for (float w = 0f; w < 1.4f; w += Time.deltaTime) yield return null;
            station.FailStage("모함 EXODUS를 잃음");
        }

        // 도약해 떠남 (작전 성공)
        public void JumpOut() { if (Alive) StartCoroutine(Out()); }
        private IEnumerator Out()
        {
            Leaving = true;
            if (Support.Host == Ship) Support.Host = null;
            Ship.SetThrust(1f);
            Sfx.Play("mt.rail.charge", 0.7f, 0.6f);
            for (float t = 0f; t < 1.6f; t += Time.deltaTime) { JumpFx.Spool(Ship, Mathf.InverseLerp(0.6f, 1.6f, t)); yield return null; }
            Sfx.Play("en.warpbig", 0.9f, 1.3f);
            JumpFx.Depart(Ship);   // v202
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                Ship.Warp(Mathf.Min(0.99f, t / JumpFx.Slide));   // 배를 끄면 이 코루틴도 멈추므로 1까지는 안 감
                yield return null;
            }
            foreach (Renderer r in Ship.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
    }

    // v148 공성함 (명왕성 보스): 긴 공성포 하나를 두 선체가 받치는 48m 함 — 9초 충전 뒤 모함 선체의 15%를 깎음
    //  - 충전하는 동안 피해를 충분히 주면(최대 체력의 7%) 충전이 끊기고 6초 동안 무방비(받는 피해 1.4배) · 아래에 드러난 충전 코어가 약점 ×2.5
    //  - 정거장·모함에서 모두 약 110m인 곳에 멈춤 · 사이사이 정거장에 플라즈마 두 발
    //  - 정거장과 같은 1도트 5cm 판재로 조립 (크기를 늘려 쓰지 않음)
    public class EnemySiege : Enemy, IBoss
    {
        public const float ChargeTime = 9f, FirstCharge = 14f, Cycle = 15f, StunTime = 6f, ShotFrac = 0.15f, BreakFrac = 0.07f;
        public int PartCount => 0;
        public string PartName(int i) => "";
        public float PartHp01(int i) => 0f;
        public int[] PartRows => System.Array.Empty<int>();
        public string Warning => charging ? $"공성포 충전 {Mathf.Max(0f, chargeEnd - Time.time):0.0}초 · 끊기까지 피해 {Mathf.Max(0f, need - (chargeHp - hp)):0}" : Time.time < openUntil ? "충전이 끊김 · 지금 쏘세요" : "";
        public bool Charging => charging;
        protected override float KeepRange => 600f;
        protected override float BodyMul => Time.time < openUntil ? 1.4f : 1f;

        private bool charging;
        private float chargeEnd, chargeHp, need, openUntil = -1f, nextCharge, nextPlasma, glowK;
        private Vector3 stand, aimAt;
        private Transform tip;
        private LineRenderer line;
        private readonly List<Transform> coils = new List<Transform>();

        private GameObject Big(string name, Vector3 pos, Vector3 size, Hull.Skin skin, Color tint, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = SkinBoxTiled(size, skin, "Siege" + name);
            go.AddComponent<MeshRenderer>().sharedMaterial = SkinMat(skin, tint);
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        protected override void Build()
        {
            // 공성포 (가운데 · 앞으로 길게)
            Big("Barrel", new Vector3(0f, 0f, 10f), new Vector3(3.2f, 3.2f, 36f), Hull.Skin.Manifold, SkinMid, true);
            Big("Brake", new Vector3(0f, 0f, 28.4f), new Vector3(4.8f, 4.8f, 2.4f), Hull.Skin.Bolted, SkinStripe, true);
            Glow("Bore", new Vector3(0f, 0f, 29.65f), new Vector3(1.8f, 1.8f, 0.1f), new Color(1f, 0.55f, 0.25f));
            for (int i = 0; i < 5; i++)
            {
                Big("Coil", new Vector3(0f, 0f, 1.5f + i * 5.2f), new Vector3(5.2f, 5.2f, 1.4f), Hull.Skin.Bolted, i % 2 == 0 ? SkinStripe : SkinDark, true);
                coils.Add(Glow("CoilGlow", new Vector3(0f, 0f, 3.2f + i * 5.2f), new Vector3(3.5f, 3.5f, 0.35f), new Color(1f, 0.5f, 0.22f)).transform);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Big("Side", new Vector3(s * 7f, -0.4f, -3f), new Vector3(6.4f, 7.2f, 25.6f), Hull.Skin.ExtArmor, SkinHull, true);
                Big("Bevel", new Vector3(s * 9.7f, 3.1f, -3f), new Vector3(4.2f, 0.9f, 24f), Hull.Skin.ExtArmor, SkinMid).transform.localRotation = Quaternion.Euler(0f, 0f, s * -42f);
                Big("BevelLow", new Vector3(s * 9.7f, -3.8f, -3f), new Vector3(4.2f, 0.9f, 24f), Hull.Skin.Bolted, SkinDark).transform.localRotation = Quaternion.Euler(0f, 0f, s * 42f);
                Big("SideTop", new Vector3(s * 7f, 3.7f, -4f), new Vector3(4.6f, 1f, 20f), Hull.Skin.Bolted, SkinMid);
                Big("SideLow", new Vector3(s * 7f, -4.5f, -4f), new Vector3(4.6f, 1f, 18f), Hull.Skin.ExtTruss, SkinDark);
                Big("Bow", new Vector3(s * 7f, -0.6f, 11.4f), new Vector3(5f, 5.4f, 3.4f), Hull.Skin.ExtArmor, SkinHull, true);
                Big("BowBand", new Vector3(s * 7f, -0.4f, 8.6f), new Vector3(6.7f, 7.5f, 1.2f), Hull.Skin.Bolted, SkinStripe);
                Big("Tie", new Vector3(s * 3.2f, 0f, 3f), new Vector3(2.2f, 1.6f, 3.2f), Hull.Skin.Manifold, SkinDark);
                Big("Tie2", new Vector3(s * 3.2f, 0f, -8f), new Vector3(2.2f, 2.4f, 6.4f), Hull.Skin.Manifold, SkinDark);
                Big("Wing", new Vector3(s * 12.2f, -0.4f, -8f), new Vector3(4f, 0.8f, 12.8f), Hull.Skin.ExtRadiator, SkinDark, true);
                Big("WingTip", new Vector3(s * 14.6f, -0.4f, -8f), new Vector3(1f, 2.6f, 14f), Hull.Skin.Bolted, SkinStripe);
                Big("Engine", new Vector3(s * 7f, -0.4f, -17.2f), new Vector3(5.6f, 6.2f, 3f), Hull.Skin.ExtThrusters, SkinMid, true);
                NozzleGlow("Fire", new Vector3(s * 7f, -0.4f, -18.8f), new Vector3(4.4f, 4.4f, 0.1f), Hull.Skin.NozzleGlowOrange);
            }
            Big("Aft", new Vector3(0f, 0.6f, -12.8f), new Vector3(8f, 6.4f, 9.6f), Hull.Skin.ExtArmor, SkinHull, true);
            Big("AftBand", new Vector3(0f, 0.6f, -8.6f), new Vector3(8.3f, 6.7f, 0.8f), Hull.Skin.Bolted, SkinStripe);
            Big("Bridge", new Vector3(0f, 5.6f, -13.4f), new Vector3(4.8f, 3.6f, 6f), Hull.Skin.ExtArmor, SkinHull, true);
            Blk("Window", new Vector3(0f, 6.1f, -10.36f), new Vector3(3.8f, 0.9f, 0.1f), ShipDark);
            Big("Mast", new Vector3(0f, 8.6f, -14.6f), new Vector3(0.5f, 2.8f, 0.5f), Hull.Skin.Bolted, SkinMid);
            // 약점: 포 밑에 드러난 충전 코어
            GameObject core = Group("ChargeCore", new Vector3(0f, -3.6f, -4f), new Vector3(3.6f, 3.4f, 6.4f));
            Big("CoreCage", new Vector3(0f, -2.4f, -4f), new Vector3(4.2f, 0.8f, 7f), Hull.Skin.Hazard, SkinMid);
            NozzleGlow("CoreGlow", new Vector3(0f, -3.9f, -4f), new Vector3(3f, 2.4f, 5.6f), Hull.Skin.NozzleGlowOrange);
            MakeWeak(core);
            tip = new GameObject("Tip").transform;
            tip.SetParent(transform, false);
            tip.localPosition = new Vector3(0f, 0f, 30f);
            line = NewLine("SiegeAim", new Color(1f, 0.4f, 0.2f), 0.6f, true);
            nextCharge = Time.time + FirstCharge;
            nextPlasma = Time.time + 9f;
            stand = transform.position;
        }

        public void Hold(Vector3 at) { stand = at; }
        // v182 충전 · 끊김 · 발사는 방장이 알림
        public override void NetWrite(System.IO.BinaryWriter w, bool late) { base.NetWrite(w, late); NetWorld.V3(w, stand); }
        public override void NetRead(System.IO.BinaryReader r) { base.NetRead(r); stand = NetWorld.V3(r); }
        public override void NetEvent(byte code, float[] a)
        {
            if (code != EvAim || a.Length < 1) return;
            if (a[0] == 0f) StartCharge();
            else if (a[0] == 1f) { if (charging) Break(); }
            else Fire(EscortShip.Now, EscortShip.Now != null ? EscortShip.Now.Center + Vector3.up * 2f : station.transform.position);
        }
        private void StartCharge()
        {
            NetWorld.SendEvent(this, EvAim, 0f);
            charging = true;
            chargeEnd = Time.time + ChargeTime;
            chargeHp = hp;
            need = maxHp * BreakFrac;
            Sfx.Play("mt.rail.charge", 0.9f, 0.5f);
            Comms.Say("공성포가 모함을 겨눕니다. 충전이 끝나기 전에 끊으십시오.", CommsKind.Alert, 5f);
        }

        protected override Vector3 Think(float dt)
        {
            EscortShip es = EscortShip.Now;
            float now = Time.time;
            Vector3 aim = es != null && es.Alive ? es.Center + Vector3.up * 2f : station.transform.position;
            Vector3 to = stand - Pos;
            bool there = to.magnitude < 6f;
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation((aim - Pos).normalized, Vector3.up), 16f * dt));
            if (Puppet) { }
            else if (charging)
            {
                if (chargeHp - hp >= need) { Break(); }
                else if (now >= chargeEnd) Fire(es, aim);
            }
            else if (there && now >= nextCharge && now >= openUntil && es != null && es.Alive)
            {
                StartCharge();
            }
            if (!charging && now >= nextPlasma && now >= openUntil)
            {
                nextPlasma = now + Random.Range(6f, 8f);
                StationSection q = station.Sections.Count > 0 ? station.Sections[Random.Range(0, station.Sections.Count)] : station.Core;
                if (q == null || q.State == SectionState.Lost) q = station.Core;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 from = transform.TransformPoint(new Vector3(s * 7f, -0.6f, 13.4f));
                    EnemyShot b = EnemyShot.Plasma(station, from, q.Center + Random.insideUnitSphere * 2f - from, StageEnemyDefs.BatteryShot * DmgMul, 6f);
                    if (b != null) b.transform.localScale *= 2.8f;
                }
            }
            aimAt = aim;
            if (there) return Vector3.up * Mathf.Sin(now * 0.4f) * 0.3f;
            return to.normalized * Mathf.Min(Def.Speed * 6f, to.magnitude * 0.5f + 1f);
        }

        private void Break()
        {
            NetWorld.SendEvent(this, EvAim, 1f);
            charging = false;
            openUntil = Time.time + StunTime;
            nextCharge = Time.time + Cycle;
            TurretFx.Explosion(transform.TransformPoint(new Vector3(0f, -4f, -4f)), 6f, 1f, this);
            Sfx.Explode(transform.position, 20f);
            Alerts.Push("공성포 충전을 끊음", new Color(0.45f, 1f, 0.6f), 3f);
        }

        private void Fire(EscortShip es, Vector3 aim)
        {
            NetWorld.SendEvent(this, EvAim, 2f);
            charging = false;
            nextCharge = Time.time + Cycle;
            Color c = new Color(1f, 0.55f, 0.25f);
            TurretFx.RailShot(tip.position, aim, 4.5f, c, null);
            TurretFx.Explosion(aim, 16f, 1.4f);
            Sfx.Play("mt.rail.fire", 0.9f, 0.55f);
            Sfx.Explode(aim, 40f);
            if (es != null) es.Damage(es.MaxHp * ShotFrac, aim);
        }

        protected override void Update()
        {
            base.Update();
            glowK = Mathf.MoveTowards(glowK, charging ? 1f : 0.15f, Time.deltaTime * (charging ? 1f / ChargeTime : 2f));
            for (int i = 0; i < coils.Count; i++) if (coils[i] != null) coils[i].gameObject.SetActive(glowK * coils.Count > i || Mathf.Repeat(Time.time * 6f + i, 5f) < glowK);
            if (line == null) return;
            line.enabled = charging && hp > 0f && !Stunned;
            if (!line.enabled) return;
            float u = 1f - Mathf.Clamp01((chargeEnd - Time.time) / ChargeTime);
            line.SetPosition(0, tip.position);
            line.SetPosition(1, aimAt);
            line.startWidth = line.endWidth = Mathf.Lerp(0.3f, 1.6f, u);
            line.startColor = line.endColor = new Color(1f, 0.45f, 0.22f, Mathf.Lerp(0.25f, 0.9f, u));
        }
    }
}
