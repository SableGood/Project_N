using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v117 함재기·HERO01 애프터버너 (부스트) — 사용자: 예전 부스트는 김빠짐 · 일부 기체는 불꽃이 분사구와 자리·방향·색이 안 맞음
    //  분사구마다(Craft.NozzleMounts: 실제 분사구 부품 뒤끝 · 가변 추진기와 함께 돎) 3D 도트 불꽃 (FxGlow 점 디더):
    //   바깥 원뿔(분사 색) + 안쪽 심(흰빛) + 충격파 다이아몬드 셋 + 분사구 빛 고리 · 매 프레임 길이가 조금씩 떨림
    //  켤 때: 분사구마다 충격파 고리 · 섬광 · 빛 + 점화 소리 / 켜진 동안: 굉음 반복(조종 중 = 화면 소리) · 뒤로 흩어지는 불티
    //  색 = Craft.EngineCol (ForwardSwept·Delta = 파랑 · Drift·Lancer·HERO01 = 주황)
    //  v120 조종 중 부스트 = 앞에서 뒤로 스쳐 가는 속도 줄무늬 (우주라 비교할 게 없어 빠른 게 안 느껴졌음) · 부스트는 2.6배 · 6초 (Tuning)
    [DefaultExecutionOrder(610)]
    public class Afterburner : MonoBehaviour
    {
        private class Plume
        {
            public Transform root, outer, core, ring;
            public Transform[] dia;
            public Renderer[] rs;
            public Vector2 r;
        }

        private Craft craft;
        private readonly List<Plume> plumes = new List<Plume>();
        private float k, lastRun = -9f, nextSpark, streakAcc;
        private Vector3 lastPos;
        private bool hasPos;
        private bool on, piloted, built, visible = true;
        private AudioSource loop;
        private bool loopTried;
        private static Mesh cone;
        private static MaterialPropertyBlock mpb;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { cone = null; mpb = null; }

        public static Afterburner For(Craft c)
        {
            if (c == null) return null;
            Afterburner a = c.GetComponent<Afterburner>();
            if (a == null) { a = c.gameObject.AddComponent<Afterburner>(); a.craft = c; }
            return a;
        }

        // 매 프레임 부름 (안 부르면 0.15초 뒤 저절로 꺼짐) · isPiloted = 직접 조종 중 (소리를 화면 소리로)
        public void Run(bool boost, bool isPiloted)
        {
            lastRun = Time.time;
            piloted = isPiloted;
            if (boost && !on) Ignite();
            on = boost;
        }

        // 원뿔: 밑동(z 0, 반지름 1, 알파 1) → 가운데(z 0.45, 반지름 0.72, 알파 0.85) → 끝(z 1, 알파 0) · 점 디더라 끝으로 갈수록 점점이
        public static Mesh Cone   // v157 함선·배낭 분사 불꽃도 같은 원뿔
        {
            get
            {
                if (cone != null) return cone;
                const int seg = 10;
                var v = new List<Vector3>();
                var c = new List<Color>();
                var t = new List<int>();
                float[] z = { 0f, 0.45f, 1f }, rad = { 1f, 0.72f, 0.06f }, al = { 1f, 0.85f, 0f };
                for (int ring = 0; ring < 3; ring++)
                    for (int i = 0; i < seg; i++)
                    {
                        float a = i * Mathf.PI * 2f / seg;
                        v.Add(new Vector3(Mathf.Cos(a) * rad[ring], Mathf.Sin(a) * rad[ring], z[ring]));
                        c.Add(new Color(1f, 1f, 1f, al[ring]));
                    }
                for (int ring = 0; ring < 2; ring++)
                    for (int i = 0; i < seg; i++)
                    {
                        int a0 = ring * seg + i, a1 = ring * seg + (i + 1) % seg, b0 = a0 + seg, b1 = a1 + seg;
                        t.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                    }
                cone = new Mesh { name = "AfterburnerCone" };
                cone.SetVertices(v);
                cone.SetColors(c);
                var uv = new Vector2[v.Count];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.5f, 0.5f);
                cone.uv = uv;
                cone.SetTriangles(t, 0);
                cone.RecalculateNormals();
                cone.bounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(2f, 2f, 1f));
                return cone;
            }
        }

        private static Transform Piece(string name, Transform parent, Mesh mesh, Material mat, List<Renderer> rs)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.enabled = false;
            rs.Add(mr);
            return go.transform;
        }

        private void Build()
        {
            built = true;
            if (craft == null) craft = GetComponent<Craft>();
            if (craft == null) return;
            foreach (Craft.NozzleMount m in craft.NozzleMounts)
            {
                if (m.T == null) continue;
                var rs = new List<Renderer>();
                var p = new Plume { r = m.R };
                p.root = new GameObject("Afterburner").transform;
                p.root.SetParent(m.T, false);
                p.root.localScale = new Vector3(m.R.x, m.R.y, 1f);
                p.outer = Piece("Outer", p.root, Cone, FxKit.AddFlat, rs);
                p.core = Piece("Core", p.root, Cone, FxKit.AddFlat, rs);
                p.ring = Piece("Ring", p.root, FxKit.Ring, FxKit.AddFlat, rs);
                p.dia = new Transform[3];
                for (int i = 0; i < 3; i++) p.dia[i] = Piece("Diamond" + i, p.root, FxKit.Star, FxKit.AddFlat, rs);
                p.rs = rs.ToArray();
                plumes.Add(p);
            }
        }

        // 점화: 분사구마다 충격파 고리 · 섬광 · 분사 색 빛덩이 + 빛 + 소리
        private void Ignite()
        {
            if (craft == null) craft = GetComponent<Craft>();
            if (craft == null) return;
            Color ec = craft.EngineCol, hot = Color.Lerp(ec, Color.white, 0.6f);
            foreach (Craft.NozzleMount m in craft.NozzleMounts)
            {
                if (m.T == null) continue;
                Vector3 p = m.T.position, d = m.T.forward;
                float r = Mathf.Max(m.R.x, m.R.y);
                FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p + d * r, Quaternion.LookRotation(d), Vector3.one * FxKit.S(p, r * 1.2f, 6f), Vector3.one * FxKit.S(p, r * 6f, 22f), Color.white, new Color(ec.r, ec.g, ec.b, 0f), 0.35f)?.Hold(0.3f).Ease(2.5f);
                FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + d * r * 0.8f, Random.rotation, Vector3.one * FxKit.S(p, r * 5f, 14f), Vector3.one * FxKit.S(p, r * 2f, 6f), Color.white, new Color(ec.r, ec.g, ec.b, 0f), 0.16f)?.Hold(0.4f).Follow(m.T);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + d * r * 1.5f, Random.rotation, Vector3.one * FxKit.S(p, r * 1.5f, 6f), Vector3.one * FxKit.S(p, r * 4f, 12f), hot, new Color(ec.r, ec.g, ec.b, 0f), 0.3f)?.Hold(0.25f).Move(d * 18f, 3f).Ease(2f);
                FxLight.Pulse(p + d * r * 2f, hot, 6f, 26f, 0.3f);
            }
            if (piloted) Sfx.Play("craft.ab.ignite", 1f, Random.Range(0.95f, 1.05f));
            else Sfx.At("craft.ab.ignite", transform.position, 0.8f, Random.Range(0.95f, 1.05f));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (Time.time - lastRun > 0.15f) on = false;
            k = Mathf.MoveTowards(k, on ? 1f : 0f, dt * (on ? 7f : 3f));
            Audio();
            if (k <= 0.005f)
            {
                hasPos = false;   // v120 다시 켤 때 속도를 처음부터
                if (visible) { foreach (Plume p in plumes) foreach (Renderer r in p.rs) if (r != null) r.enabled = false; visible = false; }
                return;
            }
            if (!built) Build();
            if (craft == null) return;
            visible = true;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            Color ec = craft.EngineCol, hot = Color.Lerp(ec, Color.white, 0.7f);
            float e = k * k * (3f - 2f * k);
            foreach (Plume p in plumes)
            {
                if (p.root == null) continue;
                float avg = (p.r.x + p.r.y) * 0.5f;
                float flick = Random.Range(0.86f, 1.14f);   // 매 프레임 떨림 (PS1 느낌 · 부드럽게 섞지 않음)
                float lo = Mathf.Clamp(avg * 11f, 4f, 12f) * flick * (0.35f + 0.65f * e);
                float lc = lo * 0.5f * Random.Range(0.9f, 1.1f);
                p.outer.localScale = new Vector3(1f, 1f, lo);
                p.core.localScale = new Vector3(0.55f, 0.55f, lc);
                p.ring.localScale = Vector3.one * 1.1f;
                for (int i = 0; i < p.dia.Length; i++)
                {
                    float z = lc * (0.28f + 0.26f * i);
                    p.dia[i].localPosition = new Vector3(0f, 0f, z);
                    p.dia[i].localScale = Vector3.one * (0.9f - 0.2f * i) * Random.Range(0.85f, 1.1f);
                    p.dia[i].localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
                }
                Set(p.outer, new Color(ec.r, ec.g, ec.b, e));
                Set(p.core, new Color(hot.r, hot.g, hot.b, e));
                Set(p.ring, new Color(hot.r, hot.g, hot.b, e * 0.9f));
                for (int i = 0; i < p.dia.Length; i++) Set(p.dia[i], new Color(1f, 1f, 1f, e * (0.9f - 0.2f * i)));
                foreach (Renderer r in p.rs) if (r != null) r.enabled = true;
            }
            // v120 속도 줄무늬: 카메라 앞 둥근 통 안 제자리 점이 기체 속도만큼 늘어진 줄로 (기체가 지나가며 스쳐 감) · 초당 70개
            Vector3 cp = craft.transform.position;
            Vector3 v = hasPos && dt > 1e-4f ? (cp - lastPos) / dt : Vector3.zero;
            lastPos = cp; hasPos = true;
            Camera cam = FxKit.Cam;
            float spd = v.magnitude;
            if (on && piloted && cam != null && spd > 40f && !FxPiece.Crowded)
            {
                streakAcc += dt * 70f * e;
                Vector3 vd = v / spd, side = FxKit.Perp(vd), up = Vector3.Cross(vd, side);
                Color sc = Color.Lerp(ec, Color.white, 0.75f);
                while (streakAcc >= 1f)
                {
                    streakAcc -= 1f;
                    float ang = Random.Range(0f, Mathf.PI * 2f), rad = Random.Range(7f, 34f);
                    Vector3 sp = cam.transform.position + vd * Random.Range(40f, 140f) + (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * rad;
                    float len = Mathf.Clamp(spd * 0.09f, 6f, 24f), w = FxKit.S(sp, 0.12f, 1.2f);
                    FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, sp, Quaternion.LookRotation(-vd), new Vector3(w, w, len), new Vector3(w, w, len * 1.2f),
                        new Color(sc.r, sc.g, sc.b, 0.85f), new Color(sc.r, sc.g, sc.b, 0f), Random.Range(0.28f, 0.42f));
                }
            }
            else streakAcc = 0f;
            // 뒤로 흩어지는 불티 (붐비면 건너뜀)
            if (on && Time.time >= nextSpark && !FxPiece.Crowded)
            {
                nextSpark = Time.time + 0.045f;
                foreach (Craft.NozzleMount m in craft.NozzleMounts)
                {
                    if (m.T == null) continue;
                    Vector3 p = m.T.position, d = m.T.forward;
                    float r = Mathf.Max(m.R.x, m.R.y);
                    Vector3 sp = p + d * r * Random.Range(2f, 5f) + (m.T.right * Random.Range(-1f, 1f) * m.R.x + m.T.up * Random.Range(-1f, 1f) * m.R.y) * 0.6f;
                    float s = FxKit.S(sp, r * 0.35f, 2f);
                    FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, sp, Random.rotation, Vector3.one * s, Vector3.one * s * 0.3f, hot, new Color(ec.r, ec.g, ec.b, 0f), Random.Range(0.18f, 0.3f))?.Move(d * Random.Range(25f, 40f), 2f);
                }
            }
        }

        private static void Set(Transform t, Color c)
        {
            Renderer r = t.GetComponent<Renderer>();
            if (r == null) return;
            mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(mpb);
        }

        // 굉음 반복: 켜진 만큼 커지고 높아짐 · 조종 중 = 화면 소리 · 아니면 그 자리 소리
        private void Audio()
        {
            if (k > 0.01f && loop == null && !loopTried)
            {
                loopTried = true;
                AudioClip c = Resources.Load<AudioClip>("Sound/Fly/burner");
                if (c != null)
                {
                    loop = gameObject.AddComponent<AudioSource>();
                    loop.clip = c;
                    loop.loop = true;
                    loop.playOnAwake = false;
                    loop.rolloffMode = AudioRolloffMode.Linear;
                    loop.minDistance = 20f;
                    loop.maxDistance = 260f;
                    loop.dopplerLevel = 0f;
                    loop.priority = 16;
                }
            }
            if (loop == null) return;
            loop.spatialBlend = piloted ? 0f : 1f;
            loop.volume = (piloted ? 0.6f : 0.4f) * GameSettings.SfxVol * k;
            loop.pitch = 0.8f + 0.22f * k;
            if (k > 0.01f && !loop.isPlaying) loop.Play();
            else if (k <= 0.01f && loop.isPlaying) loop.Stop();
        }
    }
}
