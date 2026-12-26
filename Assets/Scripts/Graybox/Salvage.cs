using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // ── v189 난파선 인양 (사용자 12-26: 선외 활동에 할 일을) ──
    //  작전 중 한 번, 우리 보급선 잔해가 정거장 곁을 지나감 (생명선이 닿는 거리에서 75초 머묾 → 멀어짐)
    //  밖으로 나가 화물 넷에 다가가 F를 누르고 있으면 떼어 냄 → 줄에 끌려 에어록으로 (He-3 통 둘 · 수리 자재 · 보급 상자)
    //  넷을 다 떼면 기관부가 무너짐: 7초 안에 물러나야 함 · 정거장을 비우는 시간이 값
    //  계산은 방장 (떼어 낸 것 · 받는 몫) · 자리는 시각에서 뽑아 모두 같음 · 수치 = Tuning.Wreck*
    public class Salvage : MonoBehaviour
    {
        public static Salvage Now { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Now = null; }

        // v194 업적: 이번 작전에서 내가 떼어 낸 수 · 화물 넷이 모두 들어왔는지
        public static int MineCount { get; private set; }
        public static bool AllHome { get; private set; }
        public static void ResetCount() { MineCount = 0; AllHome = false; }
        public enum Load { He3, Parts, Supply }
        public const int Count = 4;
        public const float Reach = 7.5f, Fly = 5.5f, In = 10f, Out = 10f, Fuse = 7f, BlastR = 20f;
        public static readonly string[] LoadName = { "He-3 통", "수리 자재", "보급 상자" };
        private static readonly Load[] What = { Load.He3, Load.He3, Load.Parts, Load.Supply };
        private static readonly Vector3[] At = { new Vector3(-2.35f, 0f, 2.6f), new Vector3(2.35f, 0f, 0.4f), new Vector3(0f, 2.35f, -1.6f), new Vector3(0f, -2.35f, 1.8f) };
        private static readonly Color[] LoadCol = { new Color(1f, 0.55f, 0.15f), new Color(0.4f, 1f, 0.55f), new Color(0.35f, 0.9f, 1f) };

        private Station station;
        private Vector3 hold, along;
        private float born, fuseAt = -1f, nextFx, nextCutFx, cutAt = -9f;
        private bool held;   // v201 내 왼손이 화물을 붙잡음
        private int mask, mine, arrived, asked;
        private float askedAt;
        private Transform body;
        private readonly Transform[] crate = new Transform[Count];
        private readonly LineRenderer[] line = new LineRenderer[Count];
        private readonly float[] cut = new float[Count], takenAt = new float[Count], gain = new float[Count];
        private readonly Vector3[] from = new Vector3[Count];
        private readonly Collider[] block = new Collider[3 + Count];
        private bool told, warned;

        public float Age => Time.time - born;
        private static float Stay => Mathf.Max(20f, Tuning.WreckStay);
        public float Left => In + Stay - Age;                       // 멀어지기까지
        public bool Here => body != null && Age > In * 0.45f && Left > 0f;
        public Vector3 Center => body != null ? body.position : transform.position;
        public bool Taken(int i) => (mask >> i & 1) != 0;
        public bool Flying(int i) => Taken(i) && (arrived >> i & 1) == 0 && crate[i] != null;
        public Vector3 CratePos(int i) => crate[i] != null ? crate[i].position : Center;
        public Load Kind(int i) => What[i];
        public Color Tint(int i) => LoadCol[(int)What[i]];
        public float Cut01(int i) => cut[i];
        public int Remain { get { int n = 0; for (int i = 0; i < Count; i++) if (!Taken(i)) n++; return n; } }
        public float FuseLeft => fuseAt < 0f ? -1f : Mathf.Max(0f, fuseAt - Time.time);

        // 방장·혼자: 앞(적이 오는 쪽)의 반대편 비스듬히
        public static void Begin(Station st, Vector3 front)
        {
            if (Now != null || st == null || NetWorld.Guest) return;
            Vector3 d = Quaternion.AngleAxis(180f + (Random.value < 0.5f ? -1f : 1f) * Random.Range(22f, 48f), Vector3.up) * front;
            float r = Mathf.Clamp(st.Extent + 26f, 46f, Mathf.Max(54f, st.Extent + 14f));   // 생명선(70m)이 닿는 거리
            Vector3 a = Vector3.Cross(Vector3.up, d).normalized * (Random.value < 0.5f ? 1f : -1f);
            Create(st, d.normalized * r + Vector3.up * 10f, a, 0f);
            Comms.Say($"난파한 보급선이 {DebrisSpawner.SideText(d)}쪽을 지나갑니다. {Stay:0}초쯤 곁에 머뭅니다.", CommsKind.Info, 6f);
            Comms.Say("밖에서 화물에 다가가 F로 떼어 내면 제가 끌어오겠습니다.", CommsKind.Info, 5.5f);
        }

        private static Salvage Create(Station st, Vector3 hold, Vector3 along, float age)
        {
            var go = new GameObject("Salvage");
            var s = go.AddComponent<Salvage>();
            s.station = st; s.hold = hold; s.along = along; s.born = Time.time - age;
            s.Build();
            s.Place();
            Now = s;
            return s;
        }
        void OnDestroy() { if (Now == this) Now = null; }

        // ── 자리: 빠르게 다가와 → 천천히 흐르며 머묾 → 멀어짐 ──
        private void Place()
        {
            if (body == null) return;
            float a = Age, s;
            if (a < In) { float u = 1f - a / In; s = -12f - 300f * u * u; }
            else if (a < In + Stay) s = -12f + 24f * (a - In) / Stay;
            else { float u = (a - In - Stay) / Out; s = 12f + 310f * u * u; }
            body.SetPositionAndRotation(station.transform.position + hold + along * s,
                Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(7f * Mathf.Sin(a * 0.11f), 5f * Mathf.Sin(a * 0.07f + 1f), 20f * Mathf.Sin(a * 0.09f)));
        }

        void Update()
        {
            if (station == null) { Destroy(gameObject); return; }
            float now = Time.time;
            Place();
            if (body != null)
            {
                if (!told && Age > In) { told = true; Sfx.At("ship.clamp", Center, 0.6f, 0.6f); }
                if (!warned && Left < 20f && Remain > 0 && fuseAt < 0f) { warned = true; if (!NetWorld.Guest) using (NetWorld.Tell()) Comms.Say("난파선이 곧 멀어집니다. 20초.", CommsKind.Warn, 4f); }
                if (now >= nextFx) Embers(now);
                if (fuseAt > 0f && now >= fuseAt) Explode();
                else if (Age > In + Stay + Out) { Destroy(body.gameObject); body = null; }
            }
            if ((asked & ~mask) != 0 && now - askedAt > 2.5f) { mine &= mask | ~asked; asked &= mask; }   // v192 방장이 받아들이지 않음 → 다시 떼어 볼 수 있게
            for (int i = 0; i < Count; i++)
            {
                if (now - cutAt > 0.3f) held = false;
                if (!Taken(i)) { if (now - cutAt > 0.3f && cut[i] > 0f) cut[i] = Mathf.MoveTowards(cut[i], 0f, Time.deltaTime * 0.35f); continue; }
                if (crate[i] != null) Haul(i, now);
            }
            if (body == null && (arrived | ~mask & 15) == 15) Destroy(gameObject);
        }

        // 떼어 낸 화물: 줄에 끌려 에어록으로
        private void Haul(int i, float now)
        {
            Vector3 end = station.TetherAnchor.position;
            float u = Mathf.Clamp01((now - takenAt[i]) / Fly), e = Mathf.SmoothStep(0f, 1f, u);
            Vector3 side = Vector3.ProjectOnPlane(from[i] - station.transform.position, Vector3.up).normalized;
            Vector3 p = Vector3.Lerp(from[i], end + side * 2f, e) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 5f);   // 정거장 위로 조금 돌아 들어옴
            crate[i].position = p;
            crate[i].Rotate(20f * Time.deltaTime, 34f * Time.deltaTime, 0f, Space.World);
            crate[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(0.88f, 1f, u));
            if (line[i] != null) { line[i].SetPosition(0, end); line[i].SetPosition(1, p); }
            if (u < 1f) return;
            arrived |= 1 << i;
            if ((mine >> i & 1) != 0) MineCount++;
            if (arrived == 15) AllHome = true;
            DotFx.Burst(p, 1.4f, Tint(i));
            Sfx.At("ship.clamp", p, 0.8f);
            Destroy(crate[i].gameObject);
            crate[i] = null;
            if (line[i] != null) Destroy(line[i].gameObject);
            if ((mine >> i & 1) != 0 && What[i] == Load.Supply) { Upgrades.GiveCons(); TetherPlayer.Main?.Resupply(); }   // 떼어 낸 사람 몫 (소모품 하나씩 · 탄약)
            if (NetWorld.Guest) return;
            using (NetWorld.Tell())
            {
                if (What[i] == Load.He3) { station.SalvageHe3(gain[i]); Alerts.Push($"인양 · He-3 +{gain[i]:0}", LoadCol[0], 3f); }
                else if (What[i] == Load.Parts)
                {
                    foreach (StationSection m in station.Sections) if (m != null && m.State != SectionState.Lost && m.Damaged) m.Repair(m.MaxHp * Tuning.WreckRepair);
                    Alerts.Push($"인양 · 모든 모듈 내구도 +{Tuning.WreckRepair * 100f:0}%", LoadCol[1], 3f);
                }
                else Alerts.Push("인양 · 보급 상자 (소모품 하나씩 · 탄약)", LoadCol[2], 3f);
            }
        }

        // ── 떼어 내기 (TetherPlayer가 부름) ──
        public int AimAt(Vector3 eye, Vector3 dir, Vector3 me)
        {
            if (body == null || !Here || GrayboxHUD.Paused) return -1;
            int best = -1;
            float bm = 2.3f;
            for (int i = 0; i < Count; i++)
            {
                if (Taken(i) || (asked >> i & 1) != 0 || crate[i] == null) continue;
                Vector3 c = crate[i].position;
                if ((c - me).sqrMagnitude > Reach * Reach) continue;
                float t = Vector3.Dot(c - eye, dir);
                if (t < 0f) continue;
                float miss = (eye + dir * t - c).magnitude;
                if (miss < bm) { bm = miss; best = i; }
            }
            return best;
        }

        // v201 붙잡을 자리: 눈에서 겨눈 쪽으로 닿는 겉면 (빗나가면 가장 가까운 겉면) · 어깨에서 가장 가까운 겉면
        public Vector3 Grip(int i, Vector3 eye, Vector3 dir)
        {
            Collider c = block[3 + i];
            if (c == null) return CratePos(i);
            return c.Raycast(new Ray(eye, dir), out RaycastHit h, Reach * 2f) ? h.point : c.ClosestPoint(CratePos(i) - dir * 4f);
        }
        public Vector3 Nearest(int i, Vector3 from) { Collider c = block[3 + i]; return c != null ? c.ClosestPoint(from) : CratePos(i); }

        // hand = 왼손이 닿은 자리 · near = 손이 닿음 (v201 예전엔 총에서 빔이 나가고 용접 불꽃이 총 쪽으로 튐)
        public void Cut(int i, float dt, Vector3 hand, bool near)
        {
            if (i < 0 || Taken(i) || (asked >> i & 1) != 0) return;
            cutAt = Time.time;
            cut[i] += dt / Mathf.Max(0.2f, Tuning.WreckCut * SuitParts.Work);
            if (near && !held) { held = true; Sfx.At("hand.grab", hand); nextCutFx = Time.time + 0.3f; }
            if (near && Time.time >= nextCutFx)
            {
                // 잡아당길 때마다 고정쇠가 삐걱 · 이음매에서 불티 조금
                nextCutFx = Time.time + 0.44f;
                Vector3 c = CratePos(i), q = c + (Center - c).normalized * 1.1f + Random.insideUnitSphere * 0.25f, d = (q - Center).normalized;
                DotFx.Spark(q, (d + Random.onUnitSphere * 0.8f).normalized, 0.5f, new Color(1f, 0.62f, 0.25f), 4);
                Sfx.At("hand.pry", hand, 0.7f + 0.3f * cut[i], 0.92f + 0.16f * cut[i]);
            }
            if (cut[i] < 1f) return;
            mine |= 1 << i;
            float mul = SuitParts.Loot;
            if (Net.Ask(NetCmd.Loot, null, i + ":" + NetWorld.Num(mul))) { asked |= 1 << i; askedAt = Time.time; return; }   // 손님: 방장의 답(다음 묶음)을 기다림
            Take(i, mul);
        }

        // 방장: 손님이 떼어 냄
        public void NetTake(int from, string arg)
        {
            string[] q = (arg ?? "").Split(':');
            if (q.Length != 2 || !int.TryParse(q[0], out int i) || i < 0 || i >= Count) return;
            float.TryParse(q[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float mul);
            if (Taken(i) || !NetGuard.Loot(from, CratePos(i))) return;   // v192 곁에 있는지 · 너무 빠르지 않은지
            Take(i, NetGuard.Fine(mul) ? Mathf.Clamp(mul, 0.5f, 1.5f) : 1f);
        }

        private void Take(int i, float mul)
        {
            if (Taken(i) || body == null) return;
            gain[i] = Tuning.WreckHe3 * mul;
            Loosen(i);
            using (NetWorld.Tell()) Alerts.Push($"{LoadName[(int)What[i]]} 떼어 냄 · 끌어오는 중", Tint(i), 2.5f);
            if (mask != 15) return;
            fuseAt = Time.time + Fuse;
            using (NetWorld.Tell()) { Comms.Say("기관부가 무너집니다. 난파선에서 떨어지십시오!", CommsKind.Alert, 5f); Sfx.Play("alarm", 0.8f, 1.1f); }
        }

        // 화물이 떨어져 나옴 (방장·손님 같이)
        private void Loosen(int i)
        {
            mask |= 1 << i;
            takenAt[i] = Time.time;
            if (block[3 + i] != null) block[3 + i].enabled = false;
            if (crate[i] == null) { arrived |= 1 << i; return; }
            crate[i].SetParent(transform, true);
            from[i] = crate[i].position;
            DotFx.Boom(from[i] + (Center - from[i]).normalized * 1.2f, 0.9f, new Color(1f, 0.6f, 0.25f));
            Sfx.At("st.dismantle", from[i], 1.2f);
            Sfx.At("ship.winch", station.TetherAnchor.position, 0.7f);
            var lr = new GameObject("SalvageLine").AddComponent<LineRenderer>();
            lr.transform.SetParent(transform, false);
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = lr.endWidth = 0.1f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            BeamTex.Apply(lr, BeamTex.Style.Rope, new Color(1f, 0.62f, 0.2f), 0.35f);
            lr.gameObject.AddComponent<MinLine>();
            lr.SetPosition(0, station.TetherAnchor.position);
            lr.SetPosition(1, from[i]);
            line[i] = lr;
        }

        // ── 멀티 (DebrisSpawner의 시계 묶음에 같이) ──
        public static void NetWrite(BinaryWriter w)
        {
            Salvage s = Now;
            bool on = s != null && s.body != null;
            w.Write(on);
            if (!on) return;
            w.Write(s.Age); NetWorld.V3(w, s.hold); NetWorld.V3(w, s.along); w.Write((byte)s.mask); w.Write(s.FuseLeft);
        }
        public static void NetRead(BinaryReader r, Station st)
        {
            if (!r.ReadBoolean()) return;
            float age = r.ReadSingle();
            Vector3 h = NetWorld.V3(r), a = NetWorld.V3(r);
            int m = r.ReadByte();
            float f = r.ReadSingle();
            if (st == null) return;
            Salvage s = Now;
            if (s == null) { if (age > In + Stay + Out - 1f) return; s = Create(st, h, a, age); }
            if (s.body == null) return;
            if (Mathf.Abs(s.Age - age) > 0.3f) s.born = Time.time - age;
            for (int i = 0; i < Count; i++) if ((m >> i & 1) != 0 && !s.Taken(i)) s.Loosen(i);
            if (f >= 0f && s.fuseAt < 0f) s.fuseAt = Time.time + f;
        }

        // ── 부딪힘: 정거장 쪽 광선(사격 · 적의 길 찾기)에 안 걸리게 따로 둔 충돌체로 플레이어만 밀어냄 ──
        public static Vector3 Push(Collider me, Vector3 pos, Quaternion rot)
        {
            Salvage s = Now;   // 빠르게 오가는 동안은 밀지 않음 (치여 날아가지 않게)
            if (s == null || s.body == null || me == null || s.Age < In || s.Left < 0f || (pos - s.Center).sqrMagnitude > 30f * 30f) return pos;
            for (int it = 0; it < 2; it++)
                foreach (Collider c in s.block)
                    if (c != null && c.enabled && Physics.ComputePenetration(me, pos, rot, c, c.transform.position, c.transform.rotation, out Vector3 d, out float dist) && dist > 0.001f) pos += d * (dist + 0.01f);
            return pos;
        }

        // ── 보이는 것 ──
        private void Embers(float now)
        {
            bool hot = fuseAt > 0f;
            nextFx = now + (hot ? Random.Range(0.08f, 0.2f) : Random.Range(0.5f, 1.3f));
            Vector3 p = body.TransformPoint(new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(-1.6f, 1.6f), Random.value < 0.5f ? 5.6f : -6.4f));
            DotFx.Spark(p, (p - body.position).normalized, hot ? 1.4f : 0.8f, new Color(1f, 0.66f, 0.3f), hot ? 5 : 3);
            if (hot || Random.value < 0.4f) DotFx.Smoke(p, along * -0.6f + Random.insideUnitSphere * 0.5f, 1.6f, new Color(0.3f, 0.3f, 0.32f), 0.7f, 1.6f);
        }

        private void Explode()
        {
            Vector3 p = body.TransformPoint(new Vector3(0.9f, -0.7f, -9.8f));
            HugeFx.Blast(p, 6f, 1.1f);
            DotFx.Boom(Center, 3f, new Color(1f, 0.6f, 0.25f));
            Sfx.At("exp.big", p, 1.2f, 0.85f);
            TetherPlayer me = TetherPlayer.Main;
            if (me != null && me.Eva)
            {
                float d = Mathf.Min((me.transform.position - p).magnitude, (me.transform.position - Center).magnitude);
                if (d < BlastR) me.TakeHit(Mathf.Lerp(75f, 15f, d / BlastR), p);
            }
            ShardFx.Plates(body, along * 0.4f, Center, 14, 5f, 6f);
            Destroy(body.gameObject);
            body = null;
            fuseAt = -1f;
        }

        // 우리 보급선 잔해 (길이 약 28m · 정거장과 같은 판재 1도트 5cm · 그을려 어둡게) — 치수는 오프라인 미리보기로 맞춤
        private void Build()
        {
            body = new GameObject("Wreck").transform;
            body.SetParent(transform, false);
            Color burnt = new Color(0.62f, 0.62f, 0.66f), sooty = new Color(0.45f, 0.44f, 0.46f);
            Material M(Hull.Skin s, Color c) => Enemy.SkinMat(s, c);
            Material dark = GB.Lit(new Color(0.12f, 0.13f, 0.15f)), steel = GB.Lit(new Color(0.34f, 0.36f, 0.41f)), hz = M(Hull.Skin.Hazard, burnt), bolt = M(Hull.Skin.Bolted, burnt);
            Quaternion z = Hull.AxisRot(Vector3.forward);
            Material[] Eight(Hull.Skin a, Hull.Skin b, Hull.Skin back, Hull.Skin front, Color c)
            {
                var m = new Material[10];
                for (int k = 0; k < 8; k++) m[k] = M(k % 2 == 0 ? a : b, c);
                m[8] = M(back, c); m[9] = M(front, c);
                return m;
            }
            void Box(Transform par, Vector3 p, Vector3 euler, Vector3 size, Hull.Skin skin, Color c)
            {
                var go = new GameObject("Plate");
                go.transform.SetParent(par, false);
                go.transform.localPosition = p;
                go.transform.localRotation = Quaternion.Euler(euler);
                go.AddComponent<MeshFilter>().sharedMesh = Enemy.SkinBoxTiled(size, skin, "Wreck");
                go.AddComponent<MeshRenderer>().sharedMaterial = M(skin, c);
            }
            // 뱃머리
            Hull.Body("Bow", body, new Vector3(0f, 0f, 9.6f), z, PrismSpec.Make(8, 2.4f, 6.4f, 1f, true), Eight(Hull.Skin.ExtArmor, Hull.Skin.IntUtility, Hull.Skin.Cargo, Hull.Skin.Radial, burnt), false);
            Hull.Band("BowRing", body, new Vector3(0f, 0f, 12.2f), z, PrismSpec.Make(8, 2.62f, 0.9f), hz, false);
            Hull.Band("Windows", body, new Vector3(0f, 0f, 11f), z, PrismSpec.Make(8, 2.46f, 0.7f), dark, false);
            Hull.Body("Nose", body, new Vector3(0f, 0f, 13.6f), z, PrismSpec.Make(8, 1.7f, 1.6f, 0.25f), Eight(Hull.Skin.Bolted, Hull.Skin.Bolted, Hull.Skin.Radial, Hull.Skin.Radial, burnt), false);
            Box(body, new Vector3(0f, 2.55f, 8.2f), Vector3.zero, new Vector3(1.6f, 0.5f, 2.6f), Hull.Skin.ExtRadiator, burnt);
            // 등뼈: 굵은 관 + 테두리 봉 + 칸막이
            var sm = new Material[6];
            for (int i = 0; i < 4; i++) sm[i] = M(i % 2 == 0 ? Hull.Skin.PanelJunction : Hull.Skin.PanelXbrace, sooty);
            sm[4] = sm[5] = dark;
            Hull.Body("Spine", body, new Vector3(0f, 0f, 0.6f), z, PrismSpec.Make(4, 0.55f, 11.6f, 7f), sm, false);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    GB.Prim(PrimitiveType.Cube, "Rail", body, new Vector3(sx * 0.95f, sy * 0.95f, 0.6f), new Vector3(0.16f, 0.16f, 11.6f), steel, default, false);
            for (int i = 0; i < 5; i++) GB.Prim(PrimitiveType.Cube, "Frame", body, new Vector3(0f, 0f, -4.4f + i * 2.5f), new Vector3(2.1f, 2.1f, 0.14f), steel, default, false);
            // 찢어진 자리
            float[,] torn =
            {
                { 1.9f, 0.6f, 5.7f, 1.8f, 1.3f, 20f, 48f, 12f }, { -1.7f, 1.2f, 5.6f, 1.5f, 1.7f, -30f, -40f, 25f }, { 0.4f, -2.1f, 5.8f, 2f, 1.1f, 55f, 8f, -10f },
                { 1.6f, -1.4f, -6.2f, 1.6f, 1.6f, -25f, 35f, 30f }, { -2f, 0.3f, -6.4f, 1.4f, 2f, 15f, -52f, -8f }, { 0.2f, 2.2f, -6f, 1.8f, 1.2f, -50f, 6f, 15f },
            };
            Hull.Skin[] scrap = { Hull.Skin.IntCorridor, Hull.Skin.IntBulkhead, Hull.Skin.IntUtility, Hull.Skin.IntCargobay };
            for (int i = 0; i < torn.GetLength(0); i++)
                Box(body, new Vector3(torn[i, 0], torn[i, 1], torn[i, 2]), new Vector3(torn[i, 5], torn[i, 6], torn[i, 7]), new Vector3(torn[i, 3], torn[i, 4], 0.12f), scrap[i % 4], sooty);
            // 꺾인 기관부 + 분사구 둘
            Quaternion R = Quaternion.Euler(9f, -15f, 12f);
            Vector3 c0 = new Vector3(0.9f, -0.7f, -9.8f);
            Hull.Body("Stern", body, c0, R * z, PrismSpec.Make(8, 2.7f, 5.4f, 0.84f, true), Eight(Hull.Skin.ExtThrusters, Hull.Skin.ExtRadiator, Hull.Skin.Radial, Hull.Skin.Cargo, sooty), false);
            Hull.Band("SternRing", body, c0 + R * new Vector3(0f, 0f, -2.2f), R * z, PrismSpec.Make(8, 2.92f, 0.8f), hz, false);
            for (int sx = -1; sx <= 1; sx += 2)
                Hull.Frustum("Nozzle", body, c0 + R * new Vector3(sx * 1.25f, 0f, -3.6f), R * Hull.AxisRot(Vector3.back), 6, 0.75f, 1.25f, 1.8f, bolt, dark, dark, 1f, false);
            // 방열판: 왼쪽 성한 것 · 끝이 꺾임 / 오른쪽 부러져 접힘
            Box(body, new Vector3(-4f, 0f, 8.8f), Vector3.zero, new Vector3(4.2f, 0.1f, 2.6f), Hull.Skin.ExtRadiator, burnt);
            Box(body, new Vector3(-6.8f, 0.35f, 8.8f), new Vector3(0f, 0f, -24f), new Vector3(1.7f, 0.1f, 2.6f), Hull.Skin.ExtRadiator, burnt);
            Box(body, new Vector3(3.1f, -0.35f, 9.3f), new Vector3(0f, 18f, -28f), new Vector3(2.2f, 0.1f, 2.4f), Hull.Skin.ExtRadiator, sooty);

            // 화물 넷
            for (int i = 0; i < Count; i++)
            {
                var t = new GameObject("Crate" + i).transform;
                t.SetParent(body, false);
                Vector3 up = new Vector3(At[i].x, At[i].y, 0f).normalized;
                t.localPosition = At[i];
                t.localRotation = Quaternion.LookRotation(Vector3.forward, up);
                Material lamp = GB.Glow(LoadCol[(int)What[i]], 1.5f);
                Color clean = new Color(0.9f, 0.9f, 0.92f);
                if (What[i] == Load.He3)
                {
                    Hull.Body("Tank", t, Vector3.zero, z, PrismSpec.Make(8, 1.05f, 3.2f, 0.5f, true), Eight(Hull.Skin.IntCorridor, Hull.Skin.IntCargobay, Hull.Skin.Cargo, Hull.Skin.Cargo, clean), false);
                    for (int k = -1; k <= 1; k++) Hull.Band("Hoop", t, new Vector3(0f, 0f, k * 1.35f), z, PrismSpec.Make(8, 1.14f, 0.22f), steel, false);
                    Hull.Band("Lamp", t, new Vector3(0f, 0f, 0.68f), z, PrismSpec.Make(8, 1.1f, 0.26f), lamp, false);
                }
                else
                {
                    Box(t, Vector3.zero, Vector3.zero, new Vector3(2.1f, 1.8f, 3f), What[i] == Load.Parts ? Hull.Skin.PanelHatch : Hull.Skin.Locker, clean);
                    for (int k = -1; k <= 1; k += 2) Box(t, new Vector3(0f, 0f, k * 1.2f), Vector3.zero, new Vector3(2.26f, 1.96f, 0.24f), Hull.Skin.Hazard, clean);
                    GB.Prim(PrimitiveType.Cube, "Lamp", t, new Vector3(0f, 0.93f, 0f), new Vector3(0.9f, 0.1f, 1f), lamp, default, false);
                }
                crate[i] = t;
                block[3 + i] = Block(t, Vector3.zero, Quaternion.identity, new Vector3(2.2f, 2f, 3.2f));
            }
            block[0] = Block(body, new Vector3(0f, 0f, 10f), Quaternion.identity, new Vector3(4.8f, 4.8f, 8.6f));
            block[1] = Block(body, new Vector3(0f, 0f, 0.4f), Quaternion.identity, new Vector3(2.1f, 2.1f, 12f));
            block[2] = Block(body, c0 + R * new Vector3(0f, 0f, -0.7f), R, new Vector3(5.5f, 5.5f, 7f));
        }

        // 아무 광선에도 안 걸리는 층(5 = UI)에 둔 상자
        private static Collider Block(Transform par, Vector3 p, Quaternion q, Vector3 size)
        {
            var go = new GameObject("Block") { layer = 5 };
            go.transform.SetParent(par, false);
            go.transform.localPosition = p;
            go.transform.localRotation = q;
            var b = go.AddComponent<BoxCollider>();
            b.size = size;
            b.isTrigger = true;
            return b;
        }
    }

    // 화면: 난파선 자리(화면 밖이면 가장자리 화살표) · 화물 이름 · F 진행 막대 · 레이더 점
    public partial class GrayboxHUD
    {
        private void DrawSalvage()
        {
            Salvage s = Salvage.Now;
            if (s == null || station.Dead || Event.current.type != EventType.Repaint) return;
            Vector3 me = MePos;
            if (s.Here && s.Remain > 0)
            {
                float d = Vector3.Distance(me, s.Center);
                bool near = orbit.Eva && d < 34f, late = s.Left < 20f && Mathf.Repeat(Time.time, 0.8f) < 0.4f;
                if (!near && Marker(s.Center, late ? Ivory : Act, $"난파선 {d:0}m · {Clock(s.Left)}", -3f, out Vector2 c))
                    Poly(c.x, c.y, 6f * P, 4, 0f, late ? Ivory : Act, Mathf.Max(1f, P), 0f);
                if (near)
                    for (int i = 0; i < Salvage.Count; i++)
                    {
                        if (s.Taken(i) || !ScreenOf(s.CratePos(i), out Vector2 q)) continue;
                        bool aim = player.AimCargo == i;
                        Color cc = s.Tint(i);
                        Poly(q.x, q.y, (aim ? 6f : 4f) * P, 4, 0f, cc, Mathf.Max(1f, P), 0f);
                        if (!aim) AddLabel(new Vector2(q.x, q.y + 8f * P), $"{Salvage.LoadName[(int)s.Kind(i)]} {Vector3.Distance(me, s.CratePos(i)):0}m", cc, -2f);
                    }
            }
            for (int i = 0; i < Salvage.Count; i++)
                if (s.Flying(i) && ScreenOf(s.CratePos(i), out Vector2 q)) Poly(q.x, q.y, 3f * P, 4, 0f, s.Tint(i), Mathf.Max(1f, P), 0f);
        }

        // 조준점 아래: F 누르고 있기 + 진행 막대
        private bool DrawCargoHint()
        {
            Salvage s = Salvage.Now;
            int i = player.AimCargo;
            if (s == null || i < 0) return false;
            string t = "떼어 내기  " + Salvage.LoadName[(int)s.Kind(i)];
            float w = 15f + WU(p9, t), x = Mathf.Round(VW * 0.5f - w * 0.5f), y = Mathf.Round(VH * 0.5f + 36f);
            BoxU(x - 4f, y - 3f, w + 8f, 21f, new Color(Navy.r, Navy.g, Navy.b, 0.8f));
            KeyCap(x, y, "F", true);
            T(x + 15f, y, t, p9, Ivory);
            Line01(x, y + 14f, w, s.Cut01(i), Act);
            return true;
        }
    }
}
