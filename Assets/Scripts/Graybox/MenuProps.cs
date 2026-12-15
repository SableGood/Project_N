using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v085 모함 메뉴 방 안 연출 (MenuCamera가 만들고, 그 방을 볼 때만 켬) ──
    //  MenuHolo   : 함교 L2 홀로 탁자 위 행성 홀로그램 (성도에서 고른 행성 색 · 위도 띠 · 궤도 노드 · 투사 원뿔 · 훑는 고리 · 지직거림)
    //  MenuWeld   : 정비창 행거의 공구 팔 끝 용접 (깜빡이는 점광 · 튀어 떨어지는 불티)
    //  MenuWeapon : 조병창 진열 탁자 회전판 위에 1인칭 무기 모델을 세워 띄우고 천천히 돌림 (v087 눕히면 잘 안 보였음 · 크기는 모델 그대로 × 1.5)
    public class MenuHolo : MonoBehaviour
    {
        // 성도(GrayboxHUD)가 매 프레임 알려 줌: 고른 행성 색 · 고리 · 노드 수 · 고른 노드
        public static Color Col = new Color(0.33f, 0.5f, 0.95f);
        public static bool Ring;
        public static int Nodes = 3, Sel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Col = new Color(0.33f, 0.5f, 0.95f); Ring = false; Nodes = 3; Sel = 0; }

        public const float Radius = 1.0f, OrbitK = 1.7f, Spin = 14f, Drop = 2.08f;   // 반지름 · 궤도/반지름 · 자전(도/초) · 가운데 → 투사기 높이
        private static readonly Color Cyan = new Color(0.45f, 0.85f, 1f), Pick = new Color(0.78f, 0.91f, 0.65f);
        private Transform globe, orbitRoot;
        private Material globeMat, coneMat, lineMat, dotMat, selMat;
        private LineRenderer ring, scan;
        private readonly List<Transform> dots = new List<Transform>();
        private Color tint;
        private int builtNodes = -1;
        private float glitchUntil, nextGlitch;

        public static MenuHolo Create(Transform ship, Vector3 local)
        {
            var go = new GameObject("MenuHolo");
            go.transform.SetParent(ship, false);
            go.transform.localPosition = local;
            var h = go.AddComponent<MenuHolo>();
            h.Build();
            go.SetActive(false);
            return h;
        }

        private void Build()
        {
            globeMat = GB.Additive(BandTex(), Color.black);
            globeMat.SetFloat("_Cull", 0f);   // 뒤쪽 띠도 비쳐 보이게
            coneMat = GB.Additive(GradTex(), Color.black);
            coneMat.SetFloat("_Cull", 0f);
            lineMat = GB.Additive(Texture2D.whiteTexture, Color.black);
            dotMat = GB.Additive(Texture2D.whiteTexture, Cyan * 0.9f);
            selMat = GB.Additive(Texture2D.whiteTexture, Pick * 1.4f);
            globe = GB.Prim(PrimitiveType.Sphere, "Globe", transform, Vector3.zero, Vector3.one * Radius * 2f, globeMat, default, false).transform;
            NoShadow(globe.gameObject);
            var cone = new GameObject("Cone", typeof(MeshFilter), typeof(MeshRenderer));
            cone.transform.SetParent(transform, false);
            cone.GetComponent<MeshFilter>().sharedMesh = ConeMesh(0.22f, Radius * 0.8f, -Drop, -Radius * 0.6f, 20);
            cone.GetComponent<MeshRenderer>().sharedMaterial = coneMat;
            NoShadow(cone);
            orbitRoot = new GameObject("Orbit").transform;
            orbitRoot.SetParent(transform, false);
            orbitRoot.localRotation = Quaternion.Euler(14f, 0f, 8f);
            Circle("Equator", globe, Radius * 0.505f, 0.012f);   // 지구본 안 (크기 2배 공간)
            Circle("OrbitLine", orbitRoot, Radius * OrbitK, 0.01f);
            ring = Circle("Ring", orbitRoot, Radius * 1.35f, 0.035f);
            scan = Circle("Scan", transform, Radius, 0.014f);
        }

        private static void NoShadow(GameObject g)
        {
            var r = g.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private LineRenderer Circle(string name, Transform parent, float r, float w)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.transform.SetParent(parent, false);
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 48;
            for (int i = 0; i < 48; i++) { float a = i * Mathf.PI * 2f / 48f; lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
            lr.widthMultiplier = w;
            lr.sharedMaterial = lineMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private void SetCircle(LineRenderer lr, float r, float y)
        {
            for (int i = 0; i < lr.positionCount; i++) { float a = i * Mathf.PI * 2f / lr.positionCount; lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); }
        }

        // 위도 띠 (4줄마다 밝은 선 · 8칸마다 경도선) · 도트 그대로
        private static Texture2D BandTex()
        {
            var t = new Texture2D(64, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "HoloBands" };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    float v = y % 4 == 0 ? 0.95f : 0.22f + 0.1f * Mathf.Sin(y * 0.9f);
                    if (x % 8 == 0) v = Mathf.Max(v, 0.6f);
                    t.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            t.Apply();
            return t;
        }

        // 투사 원뿔: 아래(투사기)가 밝고 위로 갈수록 옅어짐
        private static Texture2D GradTex()
        {
            var t = new Texture2D(4, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HoloGrad" };
            for (int y = 0; y < 32; y++) { float v = Mathf.Pow(1f - y / 31f, 1.6f); for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(v, v, v, 1f)); }
            t.Apply();
            return t;
        }

        private static Mesh ConeMesh(float r0, float r1, float y0, float y1, int seg)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * r0, y0, s * r0)); uv.Add(new Vector2(i / (float)seg, 0f));
                v.Add(new Vector3(c * r1, y1, s * r1)); uv.Add(new Vector2(i / (float)seg, 1f));
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; tri.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
            var m = new Mesh { name = "HoloCone" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }

        private void RebuildDots(int n)
        {
            foreach (Transform d in dots) if (d != null) Destroy(d.gameObject);
            dots.Clear();
            for (int i = 0; i < n; i++)
            {
                var d = GB.Prim(PrimitiveType.Sphere, "Node" + i, orbitRoot, Vector3.zero, Vector3.one * 0.09f, dotMat, default, false);
                NoShadow(d);
                dots.Add(d.transform);
            }
            builtNodes = n;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (builtNodes != Nodes) RebuildDots(Mathf.Clamp(Nodes, 0, 8));
            // 지직거림: 가끔 0.1초쯤 흐려지며 옆으로 살짝 밀림
            if (t >= nextGlitch) { glitchUntil = t + Random.Range(0.05f, 0.12f); nextGlitch = t + Random.Range(1.5f, 4.5f); }
            bool glitch = t < glitchUntil;
            float k = (0.86f + 0.14f * Mathf.PerlinNoise(t * 6f, 0.3f)) * (glitch ? 0.45f : 1f);
            Color c = Color.Lerp(Col, Cyan, 0.45f);
            tint = Color.Lerp(tint, c, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
            globeMat.SetColor("_BaseColor", tint * 0.55f * k);
            coneMat.SetColor("_BaseColor", Cyan * 0.16f * k);
            lineMat.SetColor("_BaseColor", Cyan * 0.9f * k);
            globe.localPosition = glitch ? new Vector3(Random.Range(-0.04f, 0.04f), 0f, 0f) : Vector3.zero;
            globe.localRotation = Quaternion.Euler(0f, -t * Spin, 0f);
            ring.gameObject.SetActive(Ring);
            // 훑는 고리: 위아래로 지나감
            float sy = Mathf.Sin(t * 1.1f) * Radius * 0.92f;
            SetCircle(scan, Mathf.Sqrt(Mathf.Max(0f, Radius * Radius - sy * sy)) * 1.02f, sy);
            // 궤도 노드: 천천히 돎 · 고른 노드는 크고 연두
            for (int i = 0; i < dots.Count; i++)
            {
                float a = t * 0.25f + i * Mathf.PI * 2f / Mathf.Max(1, dots.Count);
                dots[i].localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Radius * OrbitK;
                bool sel = i == Sel;
                dots[i].localScale = Vector3.one * (sel ? 0.16f + 0.03f * Mathf.Sin(t * 5f) : 0.09f);
                dots[i].GetComponent<Renderer>().sharedMaterial = sel ? selMat : dotMat;
            }
        }
    }

    public class MenuWeld : MonoBehaviour
    {
        private struct Spark { public Transform T; public Vector3 V; public float Life, Age; }
        private const int Max = 32;
        public const float Gravity = 9.8f, SparkSpeed0 = 1.2f, SparkSpeed1 = 3.2f, Size = 0.03f;
        public const float Slow = 2f;   // v087 용접 주기 (켜고 끄는 간격 × · 불티 뿜는 횟수 ÷)
        private readonly Spark[] sparks = new Spark[Max];
        private readonly Light[] lights = new Light[2];
        private readonly Vector3[] tips = new Vector3[2];
        private readonly Color[] cols = { new Color(0.55f, 0.82f, 1f), new Color(1f, 0.62f, 0.25f) };
        private readonly float[] until = new float[2];
        private readonly bool[] on = new bool[2];
        private Material[] mats;
        private Transform ship;
        private int next;

        public static MenuWeld Create(Transform ship, Vector3 tipL, Vector3 tipR)
        {
            var go = new GameObject("MenuWeld");
            go.transform.SetParent(ship, false);
            var w = go.AddComponent<MenuWeld>();
            w.ship = ship;
            w.tips[0] = tipL; w.tips[1] = tipR;
            w.mats = new[] { GB.Additive(Texture2D.whiteTexture, w.cols[0] * 2f), GB.Additive(Texture2D.whiteTexture, w.cols[1] * 2f) };
            for (int i = 0; i < 2; i++)
            {
                var lg = new GameObject("WeldLight" + i).AddComponent<Light>();
                lg.transform.SetParent(go.transform, false);
                lg.transform.localPosition = w.tips[i];
                lg.type = LightType.Point; lg.color = w.cols[i]; lg.range = 3.5f; lg.intensity = 0f; lg.shadows = LightShadows.None;
                w.lights[i] = lg;
            }
            for (int i = 0; i < Max; i++)
            {
                var s = GB.Prim(PrimitiveType.Cube, "Spark" + i, go.transform, Vector3.zero, Vector3.one * Size, w.mats[i % 2], default, false);
                s.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.SetActive(false);
                w.sparks[i].T = s.transform;
            }
            go.SetActive(false);
            return w;
        }

        void Update()
        {
            float t = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Vector3 down = -ship.up;
            for (int i = 0; i < 2; i++)
            {
                if (t >= until[i]) { on[i] = !on[i]; until[i] = t + (on[i] ? Random.Range(0.5f, 1.4f) : Random.Range(0.3f, 1.1f)) * Slow; }   // v087 두 배 느리게
                lights[i].intensity = on[i] ? Random.Range(1.2f, 4f) : 0f;
                if (!on[i] || Random.value > 0.55f / Slow) continue;
                Vector3 at = ship.TransformPoint(tips[i]);
                for (int n = 0; n < 2; n++) Emit(i, at, down);
            }
            for (int i = 0; i < Max; i++)
            {
                if (!sparks[i].T.gameObject.activeSelf) continue;
                sparks[i].Age += dt;
                if (sparks[i].Age >= sparks[i].Life) { sparks[i].T.gameObject.SetActive(false); continue; }
                sparks[i].V += down * Gravity * dt;
                sparks[i].T.position += sparks[i].V * dt;
                sparks[i].T.localScale = Vector3.one * Size * (1f - sparks[i].Age / sparks[i].Life);
            }
        }

        private void Emit(int side, Vector3 at, Vector3 down)
        {
            int i = next; next = (next + 1) % Max;
            Vector3 d = (Random.onUnitSphere - down * 0.6f).normalized;
            sparks[i].V = d * Random.Range(SparkSpeed0, SparkSpeed1);
            sparks[i].Life = Random.Range(0.25f, 0.7f);
            sparks[i].Age = 0f;
            sparks[i].T.position = at;
            sparks[i].T.localScale = Vector3.one * Size;
            sparks[i].T.GetComponent<Renderer>().sharedMaterial = mats[side];
            sparks[i].T.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            for (int i = 0; i < Max; i++) if (sparks[i].T != null) sparks[i].T.gameObject.SetActive(false);
            for (int i = 0; i < 2; i++) { on[i] = false; until[i] = 0f; }
        }
    }

    public class MenuWeapon : MonoBehaviour
    {
        // v087 세워서 띄움 · 크기 = 1인칭 모델 그대로 × Scale (예전엔 길이를 1.2m로 맞춰 절단기·마커 권총이 몇 배로 커졌음) · 회전 70%
        public const float Scale = 1.5f, Spin = 8.4f, Hover = 0.22f, Bob = 0.015f;
        public static MenuWeapon Inst { get; private set; }
        public float Extent { get; private set; } = 1f;   // 보이는 크기 (m) → 메뉴 카메라 화각을 맞춤
        private Transform pivot;
        private GameObject model;
        private string code;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Inst = null; }

        public static MenuWeapon Create(Transform ship, Vector3 local)
        {
            var go = new GameObject("MenuWeapon");
            go.transform.SetParent(ship, false);
            go.transform.localPosition = local;
            var w = go.AddComponent<MenuWeapon>();
            Inst = w;
            w.pivot = new GameObject("Turntable").transform;
            w.pivot.SetParent(go.transform, false);
            go.SetActive(false);
            return w;
        }

        void OnDestroy() { if (Inst == this) Inst = null; }

        public void Show(string weaponCode)
        {
            if (weaponCode == code) return;
            code = weaponCode;
            if (model != null) Destroy(model);
            model = null;
            if (string.IsNullOrEmpty(code) || !ViewModels.Has(code)) return;
            var holder = new GameObject("Weapon_" + code);
            holder.transform.SetParent(pivot, false);
            VmInfo vi = ViewModels.Build(code, holder.transform);
            if (vi == null || vi.Root == null) { Destroy(holder); return; }
            GB.SetLayer(holder, GB.StationLayer);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (MonoBehaviour mb in holder.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            // 회전판(pivot) 기준: 가운데를 축에 · 밑면을 판 위 Hover m에 (총은 원래 자세 = 총구 앞 · 손잡이 아래)
            Quaternion keep = pivot.localRotation;
            pivot.localRotation = Quaternion.identity;
            Bounds b = LocalBounds(holder.transform);
            holder.transform.localScale = Vector3.one * Scale;
            holder.transform.localPosition = new Vector3(-b.center.x * Scale, -b.min.y * Scale + Hover, -b.center.z * Scale);
            pivot.localRotation = keep;
            Extent = Mathf.Max(0.15f, b.size.magnitude * Scale);
            model = holder;
        }

        private Bounds LocalBounds(Transform root)
        {
            var b = new Bounds();
            bool any = false;
            Matrix4x4 toPivot = pivot.worldToLocalMatrix;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toPivot * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            pivot.localRotation = Quaternion.Euler(0f, t * Spin, 0f);
            pivot.localPosition = Vector3.up * Bob * Mathf.Sin(t * 1.3f);   // 살짝 떠 있음
        }
    }

    // v087 불티 (실제 시간 · 속도 방향으로 늘인 작은 빛 상자 · 더하기 섞기): 출격 연출 캐터펄트 레일 불똥 등
    public class SparkPool : MonoBehaviour
    {
        private struct Spark { public Transform T; public Renderer R; public Vector3 V; public float Life, Age, W; }
        private Spark[] sparks;
        private int next;
        public Vector3 Gravity;
        public float Drag = 1.5f, Stretch = 0.05f;
        private readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

        public static SparkPool Create(string name, int max)
        {
            var go = new GameObject(name);
            var p = go.AddComponent<SparkPool>();
            p.sparks = new Spark[max];
            for (int i = 0; i < max; i++)
            {
                var s = GB.Prim(PrimitiveType.Cube, "Spark" + i, go.transform, Vector3.zero, Vector3.one * 0.1f, GB.Additive(Texture2D.whiteTexture, Color.white), default, false);
                var r = s.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.SetActive(false);
                p.sparks[i].T = s.transform;
                p.sparks[i].R = r;
            }
            return p;
        }

        private Material Mat(Color c)
        {
            if (!mats.TryGetValue(c, out Material m) || m == null) { m = GB.Additive(Texture2D.whiteTexture, c); mats[c] = m; }
            return m;
        }

        public void Emit(Vector3 pos, Vector3 vel, Color c, float life, float width)
        {
            int i = next; next = (next + 1) % sparks.Length;
            sparks[i].V = vel;
            sparks[i].Life = Mathf.Max(0.05f, life);
            sparks[i].Age = 0f;
            sparks[i].W = width;
            sparks[i].T.position = pos;
            sparks[i].R.sharedMaterial = Mat(c);
            sparks[i].T.gameObject.SetActive(true);
            Pose(i);
        }

        private void Pose(int i)
        {
            float k = 1f - sparks[i].Age / sparks[i].Life;
            float sp = sparks[i].V.magnitude;
            if (sp > 1e-3f) sparks[i].T.rotation = Quaternion.LookRotation(sparks[i].V / sp, Vector3.up);
            float w = sparks[i].W * k;
            sparks[i].T.localScale = new Vector3(w, w, w + sp * Stretch * k);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < sparks.Length; i++)
            {
                if (!sparks[i].T.gameObject.activeSelf) continue;
                sparks[i].Age += dt;
                if (sparks[i].Age >= sparks[i].Life) { sparks[i].T.gameObject.SetActive(false); continue; }
                sparks[i].V = sparks[i].V * Mathf.Exp(-Drag * dt) + Gravity * dt;
                sparks[i].T.position += sparks[i].V * dt;
                Pose(i);
            }
        }
    }
}
