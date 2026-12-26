using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v154 요격 모듈 27종의 사격 이펙트·소리 (사용자 12-25: 새로 만든 것보다 대형 포탑 이펙트가 게임 아트에 맞음)
    //  - 대형 포탑의 TurretFx를 그대로, 크기만 줄여 부름 (TurretFx.Begin(크기 배율, 최소 점 배율) … End)
    //  - 속사·제압 = 개틀링(총구 화염 · 예광탄 · 착탄) / 입자 = 레일건 청백색 / 가속 = 레일건 달군 쇳빛 + 김 / 유탄·유도탄 = 미사일(후폭풍 · 연기 · 폭발)
    //    플라스마 = 폭발의 각진 덩어리를 청백색으로 / 그물·균열 = 표적에 감기는 강선·금 (Resources 없이 코드로 만든 메시)
    public static class InterceptorFx
    {
        public static readonly Color Cyan = new Color(0.45f, 0.95f, 1f), Steel = new Color(1f, 0.72f, 0.38f), Mark = new Color(1f, 0.5f, 0.42f);
        private static readonly List<TurretFx.RailHit> hits = new List<TurretFx.RailHit>();

        // ── 속사 · 제압 (총알) ──
        private static float Size(FireStyle f) => f == FireStyle.Smg ? 0.32f : f == FireStyle.Minigun ? 0.38f : f == FireStyle.Shotgun ? 0.5f : f == FireStyle.MG || f == FireStyle.Gatling ? 0.44f : 0.36f;

        public static void Muzzle(FireStyle f, Transform mz, Vector3 dir)
        {
            float k = Size(f);
            TurretFx.Begin(k, 0.42f);
            TurretFx.GatlingMuzzle(mz, dir);
            TurretFx.End();
            Vector3 p = mz.position;
            switch (f)
            {
                case FireStyle.Smg:
                case FireStyle.Minigun: Sfx.At("in.light", p, 1f, Random.Range(0.94f, 1.08f)); break;
                case FireStyle.Shotgun: Sfx.At("in.shot", p, 1f, Random.Range(0.95f, 1.06f)); break;
                case FireStyle.MG:
                case FireStyle.Gatling: Sfx.At("in.heavy", p, 1f, Random.Range(0.94f, 1.06f)); break;
                default: Sfx.At("in.rifle", p, 1f, Random.Range(0.95f, 1.06f)); break;
            }
        }

        // 예광탄 → 닿는 순간 불꽃 (target 없으면 허공으로)
        public static void Tracer(FireStyle f, Vector3 from, Vector3 to, Debris target, bool bright, bool hot = false)
        {
            float k = Size(f);
            var s = new TracerFx.Spec { From = from, To = to, Bright = bright, Hit = target != null, Rock = target != null && !(target is Enemy), Target = target, OnTarget = target != null, K = k, KP = 0.45f };
            if (hot) TracerFx.Fire(s, 420f, 13f * k, 0.34f * k, Color.white, new Color(1f, 0.62f, 0.32f));   // 테르밋: 하얗게 달군 탄
            else TurretFx.GatlingTracer(s);
        }

        // 표적 표면쯤 (가운데로 박혀 안 보이지 않게)
        public static Vector3 Skin(Debris d, Vector3 dir) => d.SkinAt(d.transform.position, dir);
        public static Vector3 Skin(Debris d, Vector3 aim, Vector3 dir) => d.SkinAt(aim, dir);   // v159 겨눈 자리가 따로 있을 때 (큰 배)

        public static void Casing(FireStyle f, Transform mz, Vector3 up)
        {
            if (f == FireStyle.Smg || f == FireStyle.Minigun) { if (Random.value < 0.5f) return; }   // 연사는 두 발에 하나
            Vector3 fwd = mz.forward, side = Vector3.Cross(up, fwd).normalized;
            TurretFx.Begin(f == FireStyle.Shotgun ? 0.6f : f == FireStyle.MG || f == FireStyle.Gatling ? 0.5f : 0.38f, 0.5f);
            TurretFx.Casing(mz.position - fwd * 0.9f, side, up);
            TurretFx.End();
        }

        // ── 입자 · 가속 (레일건) ── hits는 Hit()로 채우고 부름
        public static void Hit(Vector3 at, float size, bool kill, Debris d, float dmg) => hits.Add(new TurretFx.RailHit { Pos = at, Size = size, Kill = kill, Target = d, Dmg = dmg });

        public static void Beam(TechNode n, Transform mz, Vector3 dir, Vector3 end, bool charged)
        {
            bool steel = n.Fire == FireStyle.Sniper, mark = n.Gimmick == Gimmick.Mark;
            float scale = steel ? (n.Tier >= 4 ? 0.26f : n.Tier == 3 ? 0.23f : 0.19f) : charged ? (n.V4 > 0f ? 0.62f : 0.34f) : mark ? 0.09f : n.Fire == FireStyle.Rail ? 0.16f : 0.12f;
            Color c = steel ? Steel : mark ? Mark : Cyan;
            Vector3 p = mz.position;
            TurretFx.Begin(charged ? (n.V4 > 0f ? 0.66f : 0.5f) : steel ? 0.42f : 0.32f, charged ? (n.V4 > 0f ? 0.8f : 0.62f) : steel ? 0.44f : 0.36f);   // v158 과충전 = 더 굵게
            TurretFx.RailShot(p, end, scale, c, hits);
            if (steel) TurretFx.Vent(p - dir * 1.1f, mz.right, dir, 0.9f);
            TurretFx.End();
            hits.Clear();
            if (steel) Sfx.At("in.accel", p, 1f, n.Tier >= 4 ? 0.92f : n.Tier == 3 ? 0.97f : 1.06f);
            else if (charged) Sfx.At("in.beambig", p, 1f, n.V4 > 0f ? 0.82f : 1f);
            else Sfx.At("in.beam", p, mark ? 0.75f : 1f, mark ? 1.25f : Random.Range(0.96f, 1.04f));
        }

        // 바로 부숨 (파쇄포): 그 자리에서 작은 폭발
        public static void Break(Vector3 p, float size)
        {
            TurretFx.Begin(0.6f, 0.6f);
            TurretFx.Explosion(p, Mathf.Clamp(size * 0.7f, 0.8f, 3.2f), 0.8f);
            TurretFx.End();
            Sfx.At("in.exp", p, 0.8f, 1.15f);
        }

        // ── 플라스마 분사 ── 총구에서 퍼지며 식는 각진 덩어리 (흰 청백 → 파랑 → 사라짐)
        public static void Plasma(Transform mz, Vector3 dir, float range)
        {
            Vector3 p = mz.position;
            const float Life = 0.46f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 e = FxKit.Cone(dir, 12f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p, Quaternion.LookRotation(e), new Vector3(0.09f, 0.09f, 1.4f), new Vector3(0.05f, 0.05f, 0.7f), Color.white, new Color(0.3f, 0.7f, 1f, 0f), 0.3f)?.Move(e * Random.Range(20f, 70f), 3f).Stretch();
            }
            int m = FxPiece.Crowded ? 4 : 8;
            for (int i = 0; i < m; i++)
            {
                Vector3 d = FxKit.Cone(dir, 13f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + d * 0.2f, Random.rotation, Vector3.one * FxKit.S(p, 0.3f, 2f), Vector3.one * Random.Range(2.4f, 4.4f), new Color(0.92f, 1f, 1f), new Color(0.04f, 0.12f, 0.42f, 0f), Life * Random.Range(0.8f, 1.1f))
                    ?.Mid(new Color(0.28f, 0.72f, 1f, 0.85f), 0.45f).Move(d * range / Life * Random.Range(0.75f, 1.12f), 0.35f).Delay(i * 0.014f);
            }
            if (Random.value < 0.4f) FxLight.Pulse(p + dir * 2f, new Color(0.4f, 0.8f, 1f), 3.5f, 14f, 0.12f);
            Sfx.At("in.plasma", p, 1f, Random.Range(0.96f, 1.04f));
        }

        public static void PlasmaHit(Debris d, Vector3 dir)
        {
            Vector3 p = Skin(d, dir);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, Vector3.one * FxKit.S(p, 1.3f, 5f), Vector3.one * FxKit.S(p, 0.5f, 2f), Color.white, new Color(0.3f, 0.7f, 1f, 0f), 0.1f)?.Follow(d.transform);
            HitFlash.Ping(d, 0.25f);
        }

        // 불이 붙은 표적 (테르밋 · 플라스마): 산소 없이 하얗게 타는 불티 (예전 = 2D 도트 불꽃)
        public static void Burning(Transform t, float size)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 o = Random.onUnitSphere * size * 0.42f, p = t.position + o;
                float s = Mathf.Clamp(size * 0.22f, 0.25f, 1.2f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, Vector3.one * FxKit.S(p, s, 3f), Vector3.one * FxKit.S(p, s * 0.3f, 1f), Color.white, new Color(1f, 0.3f, 0.05f, 0f), Random.Range(0.3f, 0.5f))?.Mid(new Color(1f, 0.7f, 0.35f, 0.9f), 0.35f).Follow(t);
                Vector3 d = FxKit.Cone(o, 30f);
                float w = FxKit.S(p, 0.06f, 1f), l = FxKit.S(p, 0.7f, 4f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w, w, l * 0.4f), Color.white, new Color(1f, 0.4f, 0.1f, 0f), 0.3f)?.Move(d * Random.Range(4f, 9f), 1.5f).Stretch();
            }
        }

        // ── 유탄 · 유도탄 ──
        public static void ShellFire(FireStyle f, Transform mz, Vector3 dir, bool net)
        {
            Vector3 p = mz.position;
            if (f == FireStyle.Mortar)
            {
                TurretFx.Begin(0.36f, 0.55f);
                TurretFx.MissileLaunch(mz, dir);
                TurretFx.End();
                Sfx.At("in.missile", p, 1f, Random.Range(0.94f, 1.06f));
                return;
            }
            TurretFx.Begin(0.62f, 0.6f);
            TurretFx.GatlingMuzzle(mz, dir);
            for (int i = 0; i < 2; i++) TurretFx.MissileSmoke(p + dir * (0.3f + 0.6f * i), -dir * 2f, 1f);   // 포구 연기 (앞으로)
            TurretFx.End();
            Sfx.At(net ? "in.net" : "in.grenade", p, 1f, Random.Range(0.95f, 1.05f));
        }

        public static void Blast(Vector3 at, float splash, float vol = 1f)
        {
            TurretFx.Begin(0.6f, 0.7f);
            TurretFx.Explosion(at, splash * 0.5f, 0.9f);
            TurretFx.End();
            Sfx.At("in.exp", at, vol, Random.Range(0.92f, 1.08f));
        }

        // ── 모함 화력 유도 (EXODUS 함포) ── 곁에 있으면 그 함수에서, 없으면 높은 궤도에서
        public static void Aim(List<Debris> list)
        {
            foreach (Debris d in list)
                if (d != null) d.GunAt = Time.time;   // v177 화면 꺾쇠 (GrayboxHUD.DrawFoeMarks)
        }

        public static void ShipGun(Station st, Vector3 at, float splash, int i)
        {
            EscortShip e = EscortShip.Now;
            Vector3 from = e != null && e.Alive && e.Arrived ? e.Ship.W(Mothership.RcsBow[i % 2] + Vector3.forward * 4f) : st.transform.position + new Vector3(620f + 14f * (i % 2), 980f, -760f);
            TurretFx.RailShot(from, at, 1.7f, Cyan, null);
            TurretFx.Begin(0.85f, 0.9f);
            TurretFx.Explosion(at, splash * 0.62f, 1f);
            TurretFx.End();
            Sfx.At("mt.rail.fire", at, 0.5f, 0.8f);
            Sfx.At("in.exp", at, 1.2f, 0.85f);
        }

        // ── 표적에 감기는 그물 · 갈라진 금 ── (표적을 따라다님)
        public static void Net(Debris d, float time)
        {
            if (d.Size > 14f) return;   // 큰 함선은 감기지 않음 (느려지기만)
            float s = d.Size * 1.35f + 0.4f;
            FxPiece.Spawn(NetMesh, FxKit.AlphaFlat, d.transform.position, Random.rotation, Vector3.one * s, Vector3.one * s, new Color(0.84f, 0.87f, 0.9f, 1f), new Color(0.7f, 0.74f, 0.78f, 0f), time)?.Hold(0.92f).Stick(d.transform);
        }

        // 그물이 펼쳐지는 순간 (터진 자리)
        public static void NetBurst(Vector3 at, float r)
        {
            FxPiece.Spawn(NetMesh, FxKit.AlphaFlat, at, Random.rotation, Vector3.one * 0.6f, Vector3.one * r * 1.7f, new Color(0.9f, 0.92f, 0.95f, 1f), new Color(0.7f, 0.74f, 0.78f, 0f), 0.5f)?.Ease(3f).Hold(0.5f);
            for (int i = 0; i < 6; i++)
            {
                // 추(무게)에 달린 작은 분사
                Vector3 d = Random.onUnitSphere;
                FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, at, Random.rotation, Vector3.one * FxKit.S(at, 0.7f, 3f), Vector3.one * 0.2f, new Color(1f, 0.95f, 0.72f), new Color(1f, 0.45f, 0.1f, 0f), 0.4f)?.Move(d * r * 3.4f, 3f);
            }
            TurretFx.Begin(0.4f, 0.5f);
            TurretFx.Explosion(at, 1f, 0.6f);
            TurretFx.End();
            Sfx.At("in.netwrap", at);
        }

        public static void Crack(Debris d)
        {
            float s = d.Size * 1.06f + 0.05f;
            FxPiece.Spawn(CrackMesh(Random.Range(0, 3)), FxKit.AddFlat, d.transform.position, Random.rotation, Vector3.one * s, Vector3.one * s, Color.white, new Color(1f, 0.35f, 0.08f, 0f), 9f)?.Mid(new Color(1f, 0.55f, 0.2f, 0.9f), 0.06f).Stick(d.transform);
            Sfx.At("in.crack", d.transform.position, 1f, Random.Range(0.9f, 1.1f));
        }

        // ── 메시 ── 공 겉면을 따라가는 납작한 띠 두 겹 (십자 · 어느 쪽에서 봐도 보임) · 지름 1
        private static Mesh net;
        private static readonly Mesh[] crack = new Mesh[3];

        private static void Strip(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float w)
        {
            Vector3 d = (b - a).normalized, up = (a + b).normalized, side = Vector3.Cross(up, d).normalized;
            for (int k = 0; k < 2; k++)
            {
                Vector3 o = (k == 0 ? side : up) * w * 0.5f;
                int i = v.Count;
                v.Add(a - o); v.Add(a + o); v.Add(b + o); v.Add(b - o);
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
            }
        }

        private static Mesh Make(string name, List<Vector3> v, List<int> t)
        {
            var n = new Vector3[v.Count];
            var c = new Color[v.Count];
            var uv = new Vector2[v.Count];
            for (int i = 0; i < n.Length; i++) { n[i] = v[i].normalized; c[i] = Color.white; uv[i] = new Vector2(0.5f, 0.5f); }
            var m = new Mesh { name = name, vertices = v.ToArray(), normals = n, colors = c, uv = uv, triangles = t.ToArray() };
            m.RecalculateBounds();
            return m;
        }

        // 강선 그물: 정이십면체 모서리 30개를 공 겉면으로 휘게 (360줄 화면에선 더 촘촘하면 덩어리로 뭉쳐 보임)
        private static Mesh NetMesh
        {
            get
            {
                if (net != null) return net;
                Vector3[] iv = FxKit.Ico.vertices;
                int[] it = FxKit.Ico.triangles;
                var v = new List<Vector3>();
                var t = new List<int>();
                for (int i = 0; i < it.Length; i++)
                {
                    int a = it[i], c = it[i % 3 == 2 ? i - 2 : i + 1];
                    if (a > c) continue;   // 이웃한 두 면이 같은 모서리를 거꾸로 돌므로 한 번만
                    Vector3 p = iv[a].normalized * 0.5f, q = iv[c].normalized * 0.5f, m = (p + q).normalized * 0.5f;
                    Strip(v, t, p, m, 0.042f);
                    Strip(v, t, m, q, 0.042f);
                }
                return net = Make("FxNet", v, t);
            }
        }

        // 금: 두 점에서 꺾이며 뻗는 줄기 넷씩 + 곁가지
        private static Mesh CrackMesh(int ix)
        {
            if (crack[ix] != null) return crack[ix];
            var rnd = new System.Random(154 + ix);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var v = new List<Vector3>();
            var t = new List<int>();
            void Walk(Vector3 p, Vector3 dir, int steps, float w, bool branch)
            {
                for (int i = 0; i < steps; i++)
                {
                    dir = Vector3.ProjectOnPlane(Quaternion.AngleAxis(R(-48f, 48f), p) * dir, p).normalized;
                    Vector3 q = (p + dir * R(0.09f, 0.17f)).normalized * 0.5f;
                    Strip(v, t, p, q, w * (1f - 0.7f * i / steps));
                    if (branch && i > 0 && R(0f, 1f) < 0.4f) Walk(q, Quaternion.AngleAxis(R(40f, 80f) * (R(0f, 1f) < 0.5f ? 1f : -1f), q) * dir, 2, w * 0.6f, false);
                    p = q;
                }
            }
            for (int k = 0; k < 2; k++)
            {
                Vector3 o = (new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)) + Vector3.up * 0.01f).normalized * 0.5f;
                Vector3 d0 = Vector3.Cross(o, Mathf.Abs(o.y) < 0.4f ? Vector3.up : Vector3.right).normalized;
                for (int i = 0; i < 4; i++) Walk(o, Quaternion.AngleAxis(i * 90f + R(-25f, 25f), o) * d0, 4, 0.075f, true);
            }
            return crack[ix] = Make("FxCrack" + ix, v, t);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { net = null; for (int i = 0; i < crack.Length; i++) crack[i] = null; hits.Clear(); body = null; }

        // 유도탄 몸통 (6각 기둥 + 뾰족한 앞 + 날개 넷 · 길이 1 · 앞 = +z) · 0 흰 몸통 · 1 어두운 앞과 날개 · 2 주황 띠
        private static Mesh body;
        private static Material[] bodyMats;
        public static Mesh Body
        {
            get
            {
                if (body != null) return body;
                var v = new List<Vector3>();
                var sub = new[] { new List<int>(), new List<int>(), new List<int>() };
                void Ring(float z0, float r0, float z1, float r1, int m)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f, b = (i + 1) * Mathf.PI / 3f;
                        Vector3 p0 = new Vector3(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0, z0), p1 = new Vector3(Mathf.Cos(b) * r0, Mathf.Sin(b) * r0, z0), p2 = new Vector3(Mathf.Cos(b) * r1, Mathf.Sin(b) * r1, z1), p3 = new Vector3(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, z1);
                        int k = v.Count;
                        v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                        sub[m].AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                    }
                }
                Ring(-0.5f, 0.0f, -0.5f, 0.13f, 1);
                Ring(-0.5f, 0.13f, 0.12f, 0.13f, 0);
                Ring(0.12f, 0.137f, 0.2f, 0.137f, 2);
                Ring(0.2f, 0.13f, 0.28f, 0.13f, 0);
                Ring(0.28f, 0.13f, 0.5f, 0.02f, 1);
                for (int i = 0; i < 4; i++)
                {
                    Quaternion q = Quaternion.Euler(0f, 0f, 45f + 90f * i);
                    int k = v.Count;
                    v.Add(q * new Vector3(0f, 0.12f, -0.5f)); v.Add(q * new Vector3(0f, 0.3f, -0.5f)); v.Add(q * new Vector3(0f, 0.3f, -0.36f)); v.Add(q * new Vector3(0f, 0.12f, -0.18f));
                    sub[1].AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3, k, k + 2, k + 1, k, k + 3, k + 2 });
                }
                body = new Mesh { name = "InterceptorShell", vertices = v.ToArray(), subMeshCount = 3 };
                for (int i = 0; i < 3; i++) body.SetTriangles(sub[i], i);
                body.RecalculateNormals();
                body.RecalculateBounds();
                return body;
            }
        }
        public static Material[] BodyMats => bodyMats != null && bodyMats[0] != null ? bodyMats : bodyMats = new[] { GB.Lit(new Color(0.75f, 0.73f, 0.68f)), GB.Lit(new Color(0.24f, 0.25f, 0.27f)), GB.Lit(new Color(0.85f, 0.38f, 0.1f)) };

        public static GameObject NewBody(string name, Vector3 at, float scale)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = Body;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = BodyMats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }

    // v154 유탄(곧게)·유도탄(v155 표적을 따라 휘어 감): 갈 자리에 닿으면 터짐 — 예전 2D 도트 유탄 그림
    public class Shell : MonoBehaviour
    {
        private Vector3 a, c1, b, last;
        private float t, dur, dmg, smokeAt;
        private TechNode node;
        private Station st;
        private Debris target;
        private bool guided;

        public static void Launch(Vector3 from, Vector3 to, Vector3 fwd, bool lob, float speed, TechNode n, float damage, Station station, Debris homing = null)
        {
            GameObject go = InterceptorFx.NewBody("Shell", from, lob ? 0.95f : 0.7f);
            var s = go.AddComponent<Shell>();
            s.a = s.last = from; s.b = to; s.node = n; s.st = station; s.dmg = damage; s.target = homing; s.guided = lob;
            float dist = Vector3.Distance(from, to);
            s.dur = Mathf.Max(0.15f, dist / speed);
            // 유도탄: 발사관 방향으로 나가 옆으로 벌어졌다가 표적으로 꺾음
            s.c1 = lob ? from + (fwd.normalized + Vector3.ProjectOnPlane(Random.onUnitSphere, fwd).normalized * 0.42f) * dist * 0.45f : (from + to) * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(lob ? fwd : to - from);
        }

        void Update()
        {
            t += Time.deltaTime / dur;
            if (target != null)   // v155 표적이 움직여도 따라감 (없어지면 마지막 자리) · v159 큰 배는 겉면에서 터짐
            {
                b = target.AimFrom(a);
                if (target.Size >= 12f) b = target.SkinAt(b, (b - a).normalized);
            }
            float u = Mathf.Min(1f, guided ? Mathf.Pow(t, 1.25f) : t);   // 유도탄은 갈수록 빨라짐
            Vector3 p = (1 - u) * (1 - u) * a + 2f * (1 - u) * u * c1 + u * u * b, step = p - last;
            transform.position = p;
            if (step.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(step);
            if (guided)
            {
                Vector3 back = -transform.forward;
                TurretFx.Begin(0.42f, 0.6f);
                TurretFx.MissileFlame(p + back * 0.55f, 1f);
                smokeAt += step.magnitude;
                if (smokeAt > (FxPiece.Crowded ? 4.5f : 1.8f)) { smokeAt = 0f; TurretFx.MissileSmoke(p + back * 0.6f, back, 1f); }
                TurretFx.End();
            }
            last = p;
            if (t < 1f) return;
            Detonate(b, node, dmg, st);
            Destroy(gameObject);
        }

        private static readonly List<Debris> near = new List<Debris>();

        // 폭발 + 줄기별 뒤처리 (분열 탄두 · 그물 · 균열)
        public static void Detonate(Vector3 at, TechNode n, float damage, Station st)
        {
            float r = n.SplashR > 0f ? n.SplashR : 4f;
            if (n.Gimmick == Gimmick.Sticky) InterceptorFx.NetBurst(at, r);
            else InterceptorFx.Blast(at, r);
            TurretModule.AreaDamage(at, r, damage, damage * (n.SplashMul > 0f ? n.SplashMul : 0.7f), n, st);
            switch (n.Gimmick)
            {
                case Gimmick.Cluster:
                    for (int i = 0; i < Mathf.RoundToInt(n.V1); i++)
                    {
                        Vector3 off = Random.onUnitSphere * Random.Range(r * 0.6f, r * 1.4f);
                        FxBomblet.Spawn(at, at + off, Random.Range(0.25f, 0.5f), n, damage * n.V2, st);
                    }
                    break;
                case Gimmick.Sticky:   // v155 살아남은 것마다 그물이 감겨 V2초 V1 감속 (예전 = 자리에 남는 구름)
                case Gimmick.Smoke:    // v155 살아남은 것마다 금이 가 부딪혀 주는 피해 -V1 (예전 = 연막 구름)
                    near.Clear();
                    foreach (Debris d in Debris.All)
                        if (d != null && d.Alive && d.Kind != TargetKind.Projectile && (d.Hollow ? d.Gap(at) <= r : Vector3.Distance(d.transform.position, at) <= r + d.Size * 0.5f)) near.Add(d);
                    foreach (Debris d in near)
                    {
                        if (n.Gimmick == Gimmick.Sticky)
                        {
                            d.SlowFor(n.V1, n.V2);
                            InterceptorFx.Net(d, n.V2);
                            if (n.V3 > 0f) NetShock.Attach(d, n, st);   // v158 전격 그물
                        }
                        else if (d.Kind == TargetKind.Debris)
                        {
                            if (!d.Softened) InterceptorFx.Crack(d);
                            d.SoftenImpact(n.V1, 999f);
                            if (n.V3 > 0f) d.ArmBurst(n.V2, n.V3, n);   // v158 붕괴탄
                        }
                    }
                    break;
            }
        }
    }

    // 분열 탄두: 흩어져 날아가 작게 터짐
    public class FxBomblet : MonoBehaviour
    {
        private Vector3 a, b;
        private float t, dur, dmg;
        private TechNode node;
        private Station st;
        private bool second;   // v158 두 번째로 갈라진 것 (더 안 갈라짐)

        public static void Spawn(Vector3 from, Vector3 to, float time, TechNode n, float damage, Station station, bool second = false)
        {
            GameObject go = InterceptorFx.NewBody("Bomblet", from, second ? 0.28f : 0.4f);
            go.transform.rotation = Quaternion.LookRotation((to - from).sqrMagnitude > 1e-4f ? to - from : Vector3.forward);
            var b = go.AddComponent<FxBomblet>();
            b.a = from; b.b = to; b.dur = time; b.node = n; b.dmg = damage; b.st = station; b.second = second;
        }

        void Update()
        {
            t += Time.deltaTime / dur;
            transform.position = Vector3.Lerp(a, b, Mathf.Min(1f, t));
            TurretFx.Begin(0.35f, 0.5f);
            TurretFx.MissileFlame(transform.position - transform.forward * 0.25f, 1f);
            TurretFx.End();
            if (t < 1f) return;
            float r = (node.SplashR > 0f ? node.SplashR : 4f) * (second ? 0.4f : 0.55f);
            InterceptorFx.Blast(b, r, second ? 0.3f : 0.5f);
            TurretModule.AreaDamage(b, r, dmg, dmg, node, st);
            if (!second)
                for (int i = 0; i < Mathf.RoundToInt(node.V3); i++)   // v158 이단 분열: 셋으로 또 갈라짐 (피해 절반)
                    Spawn(b, b + Random.onUnitSphere * Random.Range(r * 0.8f, r * 1.7f), Random.Range(0.18f, 0.34f), node, dmg * 0.4f, st, true);
            Destroy(gameObject);
        }
    }

    // v158 전격 그물: 감긴 동안 0.4초마다 전류 피해 (그물을 따라 번쩍)
    public class NetShock : MonoBehaviour
    {
        private Debris d;
        private TechNode node;
        private Station st;
        private float until, next;
        private static readonly Color Arc = new Color(0.5f, 0.85f, 1f);

        public static void Attach(Debris d, TechNode n, Station st)
        {
            NetShock s = d.GetComponent<NetShock>();
            if (s == null) s = d.gameObject.AddComponent<NetShock>();
            s.d = d; s.node = n; s.st = st;
            s.until = Time.time + n.V2;
            s.next = Time.time + 0.2f;
        }

        void Update()
        {
            if (d == null || !d.Alive || Time.time >= until) { Destroy(this); return; }
            if (Time.time < next) return;
            next = Time.time + 0.4f;
            Vector3 c = d.transform.position;
            float s = d.Size * 0.62f;
            for (int i = 0; i < 2; i++)
            {
                Vector3 o = Random.onUnitSphere;
                GrayboxFx.Zap(c + o * s, c + Vector3.Slerp(o, Random.onUnitSphere, 0.5f).normalized * s, Arc, 0.06f, 0.14f);
            }
            if (Random.value < 0.5f) Sfx.At("in.crack", c, 0.35f, 1.7f);
            HitFlash.Ping(d, 0.3f);
            if (d.HitFrom(node.V3 * 0.4f, c + Vector3.up * 10f, node) && st != null) st.AddModuleKill();
        }
    }

    // v158 붕괴: 금 간 데브리가 부서진 자리에서 잠깐 뒤 파편이 사방으로 → 둘레 피해 (맞은 것도 금이 가 있으면 이어서 터짐)
    public class CollapseFx : MonoBehaviour
    {
        private float at, r, dmg;
        private TechNode node;
        private Station st;

        public static void Spawn(Vector3 p, float radius, float damage, TechNode n, Station station)
        {
            var c = new GameObject("Collapse").AddComponent<CollapseFx>();
            c.transform.position = p;
            c.r = radius; c.dmg = damage; c.node = n; c.st = station; c.at = Time.time + 0.12f;
        }

        void Update()
        {
            if (Time.time < at) return;
            Vector3 p = transform.position;
            for (int i = 0, n = FxPiece.Crowded ? 5 : 12; i < n; i++)
            {
                Vector3 d = Random.onUnitSphere;
                float w = FxKit.S(p, 0.22f, 1.8f), l = FxKit.S(p, 1.8f, 7f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w * 0.6f, w * 0.6f, l * 0.5f), new Color(1f, 0.85f, 0.5f), new Color(1f, 0.35f, 0.08f, 0f), 0.34f)?.Move(d * r * 4.4f, 2.5f).Stretch();
            }
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.identity, Vector3.one * r * 0.25f, Vector3.one * r, new Color(1f, 0.8f, 0.45f), new Color(1f, 0.4f, 0.1f, 0f), 0.3f)?.Face().Ease(2.5f);
            Sfx.At("in.crack", p, 1f, 0.75f);
            TurretModule.AreaDamage(p, r, dmg, dmg, node, st);
            Destroy(gameObject);
        }
    }
}
