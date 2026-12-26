using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v217 부위 조준 (사용자 12-26: 락온이 배 가운데 텅 빈 공간에 걸려, 한쪽 선체가 부서지면 미사일이 빙빙 돌거나 아무것도 못 맞힘) ──
    //  배틀크루저는 좌우 선체 사이가 뚫린 배 → 가운데 점이나 통짜 상자로 재면 빈 곳을 겨눔
    //  실제 부품 상자(Solid)를 모아 두고, 겨눌 자리 · 겉면까지 거리 · 일직선 판정 · 곁을 스침을 모두 '지금 남아 있는 상자'로 셈
    // ── v218 선체 파괴 (사용자 12-26: 우현·좌현 선체 파괴가 어색함) ──
    //  예전 = 옆 선체 한쪽이 통째로 사라지고 네모 판이 흩어짐
    //  이제 = 체력 66% 앞 옆문이 떨어지고 그을림 → 33% 뒤 옆문·갑판 덮개·창문 불 → 0 연쇄 폭발(0.9초) 뒤 앞 토막(48m)이 통으로 꺾여 떨어져 나감
    //        배에는 찢긴 단면과 부러진 갈비뼈(EN06T.json)가 남고, 뒤쪽 선체는 그을린 채 붙어 불탐 · 떨어진 토막은 멀어지다 둘로 갈라지고 부서짐
    public partial class EnemyBattlecruiser
    {
        public const float SeamZ = 4.6f;      // 앞 토막이 꺾이는 자리 (배 기준 앞뒤)
        private const float TearTime = 0.9f;

        public override bool Hollow => true;
        private class Solid { public Vector3 c, e; public int part; public bool front, dead; }
        private readonly List<Solid> solids = new List<Solid>();

        // 앞 토막 부품 (뱃머리 · 앞 격납고) / 꺾일 때 판재로 흩어지는 가운데 회랑 / 떨어져 나가는 덧붙이
        public static bool HullFront(string n) => n.StartsWith("Bow") || n.StartsWith("FwdHangar_") || n.StartsWith("FwdDeck_") || n.StartsWith("Dorsal_SensorPod_") || n.StartsWith("Flank_MicroWindowStrip_") && n.EndsWith("_1");
        public static bool HullMid(string n) => n.StartsWith("MidGallery_Fwd_");
        public static bool HullLoose(string n) => n.StartsWith("AftHangar_") && n.Contains("Ramp") || n.StartsWith("AftDeck_HeatBay") || n.StartsWith("AftDeck_OuterStrake");
        public static bool HullLamp(string n) => n.StartsWith("Flank_") || n.Contains("CeilingLight");
        // 이름으로 옆 선체 부품인지 (0 우현 · 1 좌현 · -1 아님) — 무너지는 잔해(BossWreck)도 씀
        public static int HullSide(string n) => IsHull(n) ? Side(n) : -1;
        // 뒤쪽 선체 그을음: 꺾인 자리에 가까울수록 검게
        public static float Char(float z) => Mathf.Clamp(0.2f + (SeamZ - z) / 43f * 0.42f, 0.2f, 0.62f);

        // ── 실제 부품 상자 ──
        private void BuildSolids()
        {
            solids.Clear();
            Matrix4x4 w2l = transform.worldToLocalMatrix;
            foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name;
                if (mf.sharedMesh == null || n.Contains("Glow") || n.Contains("Light") || n.Contains("Mast_") || n.Contains("Window") || n.Contains("Vane") || n.StartsWith("Reactor_") || n.StartsWith("Sweep")) continue;
                if (n.Contains("Ramp") || n.Contains("HeatBay") || n.Contains("Strake") || n.Contains("SensorPod")) continue;   // 먼저 떨어져 나가는 덧붙이
                Bounds b = mf.sharedMesh.bounds;
                Matrix4x4 m = w2l * mf.transform.localToWorldMatrix;
                Vector3 x = b.extents, e;
                e.x = Mathf.Abs(m.m00) * x.x + Mathf.Abs(m.m01) * x.y + Mathf.Abs(m.m02) * x.z;
                e.y = Mathf.Abs(m.m10) * x.x + Mathf.Abs(m.m11) * x.y + Mathf.Abs(m.m12) * x.z;
                e.z = Mathf.Abs(m.m20) * x.x + Mathf.Abs(m.m21) * x.y + Mathf.Abs(m.m22) * x.z;
                if (e.x + e.y + e.z - Mathf.Max(e.x, Mathf.Max(e.y, e.z)) < 1.2f) continue;   // 가는 장식
                Weakpoint w = mf.GetComponent<Weakpoint>();
                Vector3 c = m.MultiplyPoint3x4(b.center);
                solids.Add(new Solid { c = c, e = e, part = w != null ? w.Part : -1, front = HullFront(n) || HullMid(n) || n.StartsWith("Ventral_") && c.z > SeamZ });
            }
        }

        private void LoseSolids(int part) { foreach (Solid s in solids) if (s.part == part) s.dead = true; }

        // l(배 기준)에서 가장 가까운 남은 상자 위의 점 · k = 상자를 이만큼 줄여 속살로 (가장자리를 스쳐 빗나가지 않게) · live = 살아 있는 부위만
        private Solid NearSolid(Vector3 l, float k, bool live, out Vector3 at)
        {
            Solid best = null;
            float bd = float.MaxValue;
            at = Vector3.zero;
            foreach (Solid s in solids)
            {
                if (s.dead || live && (s.part < 0 || partHp[s.part] <= 0f)) continue;
                Vector3 d = l - s.c, e = s.e * k;
                d = new Vector3(Mathf.Clamp(d.x, -e.x, e.x), Mathf.Clamp(d.y, -e.y, e.y), Mathf.Clamp(d.z, -e.z, e.z)) + s.c;
                float q = (d - l).sqrMagnitude;
                if (q < bd) { bd = q; best = s; at = d; }
            }
            return best;
        }

        // 쏘는 쪽에서 가까운 자리를 고르되 (한 점에 몰리지 않게) 반드시 남아 있는 선체 위
        private Vector3 InBox(Vector3 p, float kx, float ky, float kz)
        {
            Vector3 l = transform.InverseTransformPoint(p) - model.center, e = Vector3.Scale(model.extents, new Vector3(kx, ky, kz));
            return model.center + new Vector3(Mathf.Clamp(l.x, -e.x, e.x), Mathf.Clamp(l.y, -e.y, e.y), Mathf.Clamp(l.z, -e.z, e.z));
        }
        public override float Gap(Vector3 from)
        {
            Vector3 l = transform.InverseTransformPoint(from);
            return NearSolid(l, 1f, false, out Vector3 at) != null ? Vector3.Distance(l, at) * Scale : Vector3.Distance(from, transform.position);
        }
        public override Vector3 AimFrom(Vector3 from) => NearSolid(InBox(from, 0.45f, 0.25f, 0.8f), 0.7f, false, out Vector3 at) != null ? transform.TransformPoint(at) : transform.position;

        // 조준선이 선체에 걸리면 0도 · 아니면 가장 가까운 상자까지의 각
        public override float AngleFrom(Vector3 eye, Vector3 dir, out Vector3 to)
        {
            if (LineHit(eye, dir, 3000f, 0f, out float along)) { to = dir * (along + 1f); return 0f; }
            Vector3 l = transform.InverseTransformPoint(eye), d = transform.InverseTransformDirection(dir), bt = -l;
            float best = 180f;
            foreach (Solid s in solids)
            {
                if (s.dead) continue;
                Vector3 q = l + d * Mathf.Max(0f, Vector3.Dot(s.c - l, d)) - s.c;
                q = new Vector3(Mathf.Clamp(q.x, -s.e.x, s.e.x), Mathf.Clamp(q.y, -s.e.y, s.e.y), Mathf.Clamp(q.z, -s.e.z, s.e.z)) * 0.8f + s.c - l;
                float a = Vector3.Angle(d, q);
                if (a < best) { best = a; bt = q; }
            }
            to = transform.TransformVector(bt);
            return best;
        }

        public override Vector3 SkinAt(Vector3 aim, Vector3 dir)
        {
            Vector3 o = aim - dir * 200f;
            float best = float.MaxValue;
            Vector3 at = aim;
            int n = Physics.RaycastNonAlloc(o, dir, skinHits, 260f, 1 << GB.DebrisLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (skinHits[i].distance < best && skinHits[i].collider.GetComponentInParent<Debris>() == this) { best = skinHits[i].distance; at = skinHits[i].point; }
            if (best < float.MaxValue) return at;
            return LineHit(o, dir, 260f, 0f, out float along) ? o + dir * along : aim;
        }
        private static readonly RaycastHit[] skinHits = new RaycastHit[48];

        // 선이 처음 걸리는 남은 상자 (pad = 줄 굵기)
        public override bool LineHit(Vector3 from, Vector3 dir, float len, float pad, out float along)
        {
            Vector3 a = transform.InverseTransformPoint(from), d = transform.InverseTransformDirection(dir) / Scale;
            float p = pad / Scale;
            along = float.MaxValue;
            foreach (Solid s in solids)
            {
                if (s.dead) continue;
                float t0 = 0f, t1 = Mathf.Min(len, along);
                bool hit = true;
                for (int i = 0; i < 3; i++)
                {
                    float o = a[i] - s.c[i], e = s.e[i] + p;
                    if (Mathf.Abs(d[i]) < 1e-7f) { if (Mathf.Abs(o) > e) { hit = false; break; } continue; }
                    float u = (-e - o) / d[i], v = (e - o) / d[i];
                    if (u > v) (u, v) = (v, u);
                    t0 = Mathf.Max(t0, u);
                    t1 = Mathf.Min(t1, v);
                    if (t0 > t1) { hit = false; break; }
                }
                if (hit) along = t0;
            }
            if (along < float.MaxValue) return true;
            along = 0f;
            return false;
        }

        public override bool Brush(Vector3 from, Vector3 dir, float len, float pad, out Vector3 at, out float along)
        {
            bool hit = LineHit(from, dir, len, pad, out along);
            at = from + dir * along;
            if (hit && NearSolid(transform.InverseTransformPoint(at), 1f, false, out Vector3 l) != null) at = transform.TransformPoint(l);
            return hit;
        }

        // at에 맞음 (미사일 · 폭발): 본체 + 그 자리에서 가장 가까운 살아 있는 부위
        public override bool HitAt(float dmg, Vector3 at)
        {
            if (parked || incoming) return false;
            return Hit(dmg) || Spill(at, dmg);
        }
        private bool Spill(Vector3 at, float dmg)
        {
            Solid s = NearSolid(transform.InverseTransformPoint(at), 1f, true, out _);
            return s != null && Part(s.part, dmg * EnemyDefs.BossSpill);
        }

        // ── 잃은 부위 (격파된 뒤의 잔해가 그대로 이어받음) ──
        public class Hurts
        {
            private readonly bool[] dead = new bool[NParts];
            private readonly int[] hurt;
            public Hurts(float[] partHp, int[] look) { for (int i = 0; i < NParts; i++) dead[i] = partHp[i] <= 0f; hurt = (int[])look.Clone(); }
            public bool Dead(int part) => dead[part];
            // 이 부품이 이미 없어졌으면 true · 남았으면 그을림 (c = 배 기준 가운데)
            public bool Strip(GameObject p, Vector3 c)
            {
                string n = p.name;
                if (n == "Nav_Glow")
                {
                    for (int s = 0; s < 2; s++) if (dead[s]) { float sx = s == 0 ? 1f : -1f; CutLamps(p.GetComponent<Renderer>(), q => LampGone(q, sx)); }
                    return false;
                }
                if (dead[Engine] && (n.StartsWith("Stern_NozzleGlow") || n.StartsWith("Stern_SideGlow"))) return true;
                for (int t = 0; t < TurretPre.Length; t++)
                    if (n.StartsWith(TurretPre[t]))
                    {
                        if (!dead[MainR + t]) return false;
                        if (!n.Contains("Barbette") || dead[SideOfPart(MainR + t)] && c.z > SeamZ) return true;
                        Soot(p.transform, 0.2f);
                        return false;
                    }
                if (n.StartsWith("MissilePod_")) return dead[n.StartsWith("MissilePod_R_") ? PodR : PodL];
                int side = HullSide(n);
                if (side < 0) return false;
                bool ramp = n.StartsWith("FwdHangar_") && n.Contains("Ramp");
                if (dead[side])
                {
                    if (HullFront(n) || HullMid(n) || HullLoose(n) || HullLamp(n)) return true;
                    Soot(p.transform, Char(c.z));
                    return false;
                }
                if (hurt[side] >= 1 && ramp || hurt[side] >= 2 && (HullLoose(n) || HullLamp(n) || n.StartsWith("FwdDeck_Strake_Out"))) return true;
                if (hurt[side] > 0) Soot(p.transform, hurt[side] == 1 ? 0.8f : 0.55f);
                return false;
            }
        }

        // ── 다친 만큼 겉모습 ──
        private readonly int[] hurt = new int[2];
        private void HullLook(int i)
        {
            float h = PartHp01(i);
            int want = h <= 0f ? 0 : h < 0.33f ? 2 : h < 0.66f ? 1 : 0;
            if (want <= hurt[i] || parts[i] == null) return;
            float sx = i == HullR ? 1f : -1f;
            for (int st = hurt[i] + 1; st <= want; st++)
                foreach (Transform t in Kids(parts[i].transform))
                {
                    string n = t.name;
                    bool off = st == 1 ? n.StartsWith("FwdHangar_") && n.Contains("Ramp") : HullLoose(n) || n.StartsWith("FwdDeck_Strake_Out");
                    if (off) Fling(t.gameObject, sx, st == 1 ? 9f : 7f);
                    else if (st == 2 && HullLamp(n)) { Renderer r = t.GetComponent<Renderer>(); if (r != null) r.enabled = false; }
                    else Soot(t, (st == 1 ? 0.8f : 0.55f) * Random.Range(0.85f, 1.1f));
                }
            hurt[i] = want;
            for (int k = 0; k < 3; k++)
            {
                FxPiece.BaseDelay = k * 0.13f;
                DotFx.Boom(transform.TransformPoint(new Vector3(sx * Random.Range(18f, 23f), Random.Range(-10f, 0f), (want == 1 ? 18f : -14f) + Random.Range(-9f, 9f))), Random.Range(4f, 6.5f) * Scale);
            }
            FxPiece.BaseDelay = 0f;
            Sfx.Explode(transform.TransformPoint(new Vector3(sx * 20f, -5f, want == 1 ? 18f : -14f)), 14f);
        }

        private static List<Transform> Kids(Transform t) { var l = new List<Transform>(); foreach (Transform c in t) l.Add(c); return l; }

        // 그을음 (색 곱하기 · 원래 무늬는 남음)
        public static void Soot(Transform t, float k)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) || r.GetComponent<NoTint>() != null || r.name.Contains("Glow")) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, new Color(k, k * 0.96f, k * 0.93f));
                r.SetPropertyBlock(mpb);
            }
        }

        // 덧붙이가 옆으로 떨어져 나감
        private void Fling(GameObject g, float sx, float speed)
        {
            ShipFade.Solid(g.transform);
            BlowOff(g, speed * 0.3f);
            var wb = g.GetComponent<WreckBurn>();
            if (wb != null) { wb.velocity += transform.right * sx * speed; wb.spin *= 0.5f; }
        }

        // 항행등: 한 메시에 여러 개가 들어 있어 떨어져 나간 자리의 것만 삼각형을 지움 (안 그러면 허공에 뜬 점)
        public static void CutLamps(Renderer r, System.Predicate<Vector3> gone)
        {
            MeshFilter mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return;
            Mesh m = Instantiate(mf.sharedMesh);
            Vector3[] v = m.vertices;
            Vector3 o = r.transform.localPosition;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                int[] t = m.GetTriangles(s);
                var keep = new List<int>(t.Length);
                for (int i = 0; i + 2 < t.Length; i += 3)
                    if (!gone((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f + o)) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                m.SetTriangles(keep, s);
            }
            mf.sharedMesh = m;
        }
        public static bool LampGone(Vector3 p, float sx) => p.x * sx > 2f && (p.z > SeamZ || p.x * sx > 24.5f);

        // ── 파괴 ── 규칙(무장 · 조준 · 부위)은 바로, 보이는 것은 연쇄 폭발 뒤에
        private void BreakHull(int i)
        {
            int side = i == HullR ? 0 : 1;
            float sx = side == 0 ? 1f : -1f;
            for (int k = MainR; k < NParts; k++) if (SideOfPart(k) == side && partHp[k] > 0f) KillPart(k, false);
            fires.RemoveAll(f => f.x * sx > 2f && f.z > SeamZ);   // 앞쪽 받침은 토막과 같이 날아감
            GameObject g = parts[i];
            if (g == null) return;
            parts[i] = null;
            partRends[i] = new Renderer[0];
            foreach (Solid s in solids) if (s.part == i) { if (s.front) s.dead = true; else s.part = -1; }
            solids.Add(new Solid { c = new Vector3(sx * 8.4f, -11.5f, 21f), e = new Vector3(1.6f, 1f, 16f), part = -1 });   // 통로 옆에 남는 뼈대
            foreach (Weakpoint w in g.GetComponentsInChildren<Weakpoint>(true)) Destroy(w);   // 남은 뒤쪽은 이제 본체로 맞음
            StartCoroutine(TearHull(g, sx));
        }

        private IEnumerator TearHull(GameObject g, float sx)
        {
            Vector3 At(float x, float y, float z) => transform.TransformPoint(new Vector3(sx * x, y, z));
            // ① 꼬리에서 뱃머리로 번지다 꺾일 자리에 몰리는 폭발
            float t = 0f, next = 0f;
            for (int n = 0; t < TearTime;)
            {
                t += Time.deltaTime;
                if (t >= next)
                {
                    float u = t / TearTime;
                    next = t + Mathf.Lerp(0.15f, 0.06f, u);
                    Vector3 p = n % 2 == 1 ? At(Random.Range(8f, 21f), Random.Range(-12f, 1f), SeamZ + Random.Range(-2f, 4f)) : At(Random.Range(17f, 23f), Random.Range(-11f, 1f), Mathf.Lerp(-32f, 46f, u) + Random.Range(-5f, 5f));
                    HugeFx.Blast(p, Random.Range(3.2f, 5.6f) * Scale, 0.8f);
                    if (n % 3 == 0) Sfx.Explode(p, 12f);
                    n++;
                }
                yield return null;
            }
            if (g == null) yield break;
            // ② 앞 토막이 통으로 떨어져 나감
            string tag = sx > 0f ? "_R_" : "_L_";
            var front = new GameObject("HullFront").transform;
            front.SetParent(transform, false);
            front.localPosition = new Vector3(sx * 14f, -5.5f, 33f);
            var mid = new GameObject("HullMid").transform;
            mid.SetParent(transform, false);
            mid.localPosition = new Vector3(sx * 14f, -5.5f, 7f);
            foreach (Transform p in Kids(g.transform))
            {
                string n = p.name;
                Renderer r = p.GetComponentInChildren<Renderer>();
                float z = r != null ? transform.InverseTransformPoint(r.bounds.center).z : 0f;
                if (HullMid(n)) p.SetParent(mid, true);
                else if (HullFront(n) || n.StartsWith("Ventral_") && z > SeamZ) p.SetParent(front, true);
                else if (HullLoose(n)) Fling(p.gameObject, sx, 8f);
                else if (HullLamp(n)) { if (r != null) r.enabled = false; }
                else Soot(p, Char(z) * Random.Range(0.9f, 1.08f));
            }
            foreach (Renderer r in navs) CutLamps(r, p => LampGone(p, sx));
            List<GameObject> torn = ShipModel.Build("EN06T", transform);
            if (torn != null)
                foreach (GameObject p in torn)
                {
                    if (!p.name.Contains(tag)) { Destroy(p); continue; }
                    if (p.name.EndsWith("_P")) Soot(p.transform, p.name.StartsWith("Keel") ? 0.24f : 0.32f);
                    if (p.name.StartsWith("Chunk_")) p.transform.SetParent(front, true);
                    else GetComponent<ShipFade>()?.Include(p.GetComponent<MeshRenderer>());
                }
            Vector3 seam = At(14f, -5f, SeamZ + 2f);
            HugeFx.Blast(seam, 13f * Scale, 2f, true);
            for (int k = 0; k < 4; k++)
            {
                FxPiece.BaseDelay = 0.1f + k * 0.12f;
                HugeFx.Blast(At(Random.Range(8f, 22f), Random.Range(-12f, 2f), SeamZ + Random.Range(-6f, 12f)), Random.Range(5f, 8f) * Scale, 1.2f);
            }
            FxPiece.BaseDelay = 0f;
            Sfx.At("exp.big", seam, 1f, 0.85f);
            OrbitCamera.Main?.Rumble(0.5f);
            ShardFx.Plates(mid, vel, At(6f, -5f, 7f), 7, 3.4f, 14f);
            Destroy(mid.gameObject);
            ShipFade.Solid(front);
            HullChunk.Go(front, vel, transform.right * sx, transform.forward, station != null ? station.transform.position : transform.position - transform.right * sx * 100f, station != null ? station.Extent : 30f, true);
            // ③ 끊긴 자리와 뼈대가 계속 탐
            for (int k = 0; k < 4; k++) fires.Add(new Vector3(sx * Random.Range(9f, 20f), Random.Range(-11f, 1f), SeamZ + Random.Range(0f, 4f)));
            for (int k = 0; k < 2; k++) fires.Add(new Vector3(sx * 8.5f, -10f, Random.Range(10f, 32f)));
            fires.Add(new Vector3(sx * 20f, -6f, -14f));
        }
    }

    // v218 떨어져 나간 선체 앞 토막: 바깥으로 꺾이며 멀어짐 (정거장 쪽이면 위로 비켜 감) → 4초 뒤 뱃머리와 격납고로 갈라짐 → 9초쯤 부서져 흩어짐
    //  부딪힘은 없음 (보이기만) · 처음부터 끝까지 실제 모델 그대로
    public class HullChunk : MonoBehaviour
    {
        private Vector3 v, w, away;
        private Vector3 home;
        private float keep, age, split, end, nextPop, nextBurn, nextSmoke, midZ, half = 24f;   // midZ · half = 남은 토막의 가운데 · 반 길이 (모델 기준)
        private bool whole;

        public static void Go(Transform t, Vector3 shipVel, Vector3 outward, Vector3 fwd, Vector3 station, float extent, bool whole)
        {
            t.SetParent(null, true);
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (Weakpoint p in t.GetComponentsInChildren<Weakpoint>(true)) Destroy(p);
            var h = t.gameObject.AddComponent<HullChunk>();
            float s = EnemyBattlecruiser.Scale / 1.5f;
            h.home = station; h.keep = extent + 45f * s; h.whole = whole;
            Vector3 off = Vector3.ProjectOnPlane(t.position - station, Vector3.up);
            h.away = off.sqrMagnitude > 1f ? off.normalized : outward;
            bool safe = Vector3.Dot(outward, h.away) > 0.1f && off.magnitude > extent + 50f;   // 정거장 반대쪽으로 떨어지나
            h.v = shipVel * 0.75f + (outward * Random.Range(6f, 8f) + fwd * Random.Range(1f, 3f) + Vector3.up * (safe ? -0.5f : 6f)) * s;
            h.away = (h.away + Vector3.up * (safe ? -0.7f : 0.8f)).normalized;
            h.w = (Vector3.Cross(Vector3.up, outward) * -4f + Vector3.up * (Vector3.Dot(outward, Vector3.Cross(Vector3.up, fwd)) > 0f ? 6f : -6f) + fwd * Random.Range(-3f, 3f));
            h.split = Random.Range(3.6f, 4.4f);
            h.end = Random.Range(8.5f, 10.5f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            age += dt;
            float s = EnemyBattlecruiser.Scale / 1.5f;
            v += away * (2.2f * s * Mathf.Clamp01(age / 3f)) * dt;
            Vector3 d = transform.position - home;
            if (d.magnitude < keep) v += (d.normalized + Vector3.up * 0.6f).normalized * (18f * s * dt);
            transform.position += v * dt;
            transform.Rotate(w * dt, Space.World);
            if (age >= nextPop)
            {
                nextPop = age + Random.Range(0.35f, 0.75f);
                Vector3 p = Spot();
                HugeFx.Blast(p, Random.Range(3.5f, 6f) * EnemyBattlecruiser.Scale, 1f);
                if (Random.value < 0.6f) Sfx.Explode(p, 10f);
            }
            if (age >= nextBurn)   // 뜯긴 뒤쪽 끝이 타오름
            {
                nextBurn = age + 0.07f;
                DotFx.Flame(transform.TransformPoint(new Vector3(Random.Range(-6f, 6f), Random.Range(-6f, 6f), midZ - half * 0.95f)), -v.normalized, Random.Range(3f, 5f) * s);
            }
            if (age >= nextSmoke)
            {
                nextSmoke = age + 0.22f;
                DotFx.Smoke(transform.TransformPoint(new Vector3(0f, 0f, midZ - half * 0.7f)), v * 0.25f, 9f * s, new Color(0.34f, 0.33f, 0.33f), 0.9f, 2f);
            }
            if (whole && age >= split) Split(s);
            if (age >= end) End();
        }

        private Vector3 Spot() => transform.TransformPoint(new Vector3(Random.Range(-7f, 7f), Random.Range(-7f, 6f), midZ + Random.Range(-half, half) * 0.9f));

        private void Split(float s)
        {
            whole = false;
            midZ = -15.5f; half = 8.5f;   // 남는 것 = 앞 격납고
            var bow = new GameObject("HullBow").transform;
            bow.SetPositionAndRotation(transform.TransformPoint(new Vector3(0f, 0f, 8f)), transform.rotation);
            bow.localScale = transform.lossyScale;
            var kids = new List<Transform>();
            foreach (Transform c in transform) kids.Add(c);
            foreach (Transform c in kids) if (c.name.StartsWith("Bow") || c.name.StartsWith("Dorsal_") || c.name.StartsWith("Ventral_")) c.SetParent(bow, true);
            Vector3 p = transform.TransformPoint(new Vector3(0f, 0f, -7f)), o = Random.onUnitSphere;
            HugeFx.Blast(p, 10f * EnemyBattlecruiser.Scale, 1.8f, true);
            Sfx.At("exp.big", p, 0.8f, 1.05f);
            var h = bow.gameObject.AddComponent<HullChunk>();
            h.v = v + transform.forward * 5f * s + o * 1.5f; h.w = w * 1.4f + Random.insideUnitSphere * 8f;
            h.away = away; h.home = home; h.keep = keep; h.age = age; h.split = 999f; h.end = end + Random.Range(0.8f, 2f); h.half = 15.5f;
            h.nextPop = h.nextBurn = h.nextSmoke = age;
            v -= transform.forward * 4f * s;
            w = w * 1.2f + Random.insideUnitSphere * 9f;
        }

        private void End()
        {
            Vector3 m = transform.TransformPoint(new Vector3(0f, 0f, midZ));
            HugeFx.Blast(m, 11f * EnemyBattlecruiser.Scale, 2f);
            Sfx.Explode(m, 20f);
            ShardFx.Plates(transform, v, m, 7, 4f, 12f);
            Destroy(gameObject);
        }
    }
}
