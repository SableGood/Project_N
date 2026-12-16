using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v085 모함 메뉴 방 안 연출 (MenuCamera가 만들고, 그 방을 볼 때만 켬) ──
    //  MenuHolo   : 함교 L2 홀로 탁자 위 행성 홀로그램 (성도에서 고른 행성 색 · 위도 띠 · 궤도 노드 · 투사 빛줄기 · 훑는 고리 · 지직거림)
    //               v088 하늘색 투사 원뿔(사용자 HoloBeam과 겹쳐 큰 하늘색 덩어리로 보였음)을 없애고 투사기 셋에서 가는 빛줄기로 · 지구본 조금 작게
    //  MenuWeld   : 정비창 행거의 공구 팔 끝 용접 (깜빡이는 점광 · 튀어 떨어지는 불티) · v088 공구 팔이 우주복 여기저기로 옮겨 다니며 용접 · 로봇팔 움직임
    //  MenuWeapon : 조병창 진열 탁자 회전판 위에 1인칭 무기 모델을 세워 띄우고 천천히 돌림 (v087 눕히면 잘 안 보였음 · 크기는 모델 그대로 × 1.5)
    public class MenuHolo : MonoBehaviour
    {
        // 성도(GrayboxHUD)가 매 프레임 알려 줌: 고른 행성 색 · 고리 · 노드 수 · 고른 노드
        public static Color Col = new Color(0.33f, 0.5f, 0.95f);
        public static bool Ring;
        public static int Nodes = 3, Sel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Col = new Color(0.33f, 0.5f, 0.95f); Ring = false; Nodes = 3; Sel = 0; }

        public const float Radius = 0.85f, OrbitK = 1.7f, Spin = 14f, Drop = 2.08f;   // 반지름 · 궤도/반지름 · 자전(도/초) · 가운데 → 탁자 높이
        // v088 투사기 셋 (탁자 위 · vessel_detail.holo_emitter) → 지구본 아랫면을 천천히 훑는 가는 빛줄기
        private static readonly Vector3[] Emitters = { new Vector3(0f, -1.76f, -1.76f), new Vector3(1.53f, -1.76f, 0.88f), new Vector3(-1.53f, -1.76f, 0.88f) };
        private readonly LineRenderer[] rays = new LineRenderer[3];
        private Material rayMat;
        private static readonly Color Cyan = new Color(0.45f, 0.85f, 1f), Pick = new Color(0.78f, 0.91f, 0.65f);
        private Transform globe, orbitRoot;
        private Material globeMat, lineMat, dotMat, selMat;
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
            rayMat = GB.Additive(RayTex(), Color.black);
            lineMat = GB.Additive(Texture2D.whiteTexture, Color.black);
            dotMat = GB.Additive(Texture2D.whiteTexture, Cyan * 0.9f);
            selMat = GB.Additive(Texture2D.whiteTexture, Pick * 1.4f);
            globe = GB.Prim(PrimitiveType.Sphere, "Globe", transform, Vector3.zero, Vector3.one * Radius * 2f, globeMat, default, false).transform;
            NoShadow(globe.gameObject);
            for (int i = 0; i < rays.Length; i++)
            {
                var lr = new GameObject("Ray" + i).AddComponent<LineRenderer>();
                lr.transform.SetParent(transform, false);
                lr.useWorldSpace = false;
                lr.positionCount = 2;
                lr.textureMode = LineTextureMode.Stretch;
                lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(1f, 0.012f));
                lr.sharedMaterial = rayMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                rays[i] = lr;
            }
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

        // 빛줄기: 투사기 쪽(u = 0)이 밝고 지구본 쪽으로 옅어짐
        private static Texture2D RayTex()
        {
            var t = new Texture2D(32, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HoloRay" };
            for (int x = 0; x < 32; x++) { float v = 0.25f + 0.75f * Mathf.Pow(1f - x / 31f, 1.4f); for (int y = 0; y < 4; y++) t.SetPixel(x, y, new Color(v, v, v, 1f)); }
            t.Apply();
            return t;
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
            rayMat.SetColor("_BaseColor", Cyan * 0.32f * k);
            for (int i = 0; i < rays.Length; i++)   // 빛줄기 끝이 지구본 아랫면을 천천히 돎
            {
                float a = t * 0.35f + i * Mathf.PI * 2f / rays.Length;
                Vector3 end = new Vector3(Mathf.Cos(a) * Radius * 0.55f, -Radius * 0.78f, Mathf.Sin(a) * Radius * 0.55f);
                rays[i].SetPosition(0, Emitters[i]);
                rays[i].SetPosition(1, end + (glitch ? globe.localPosition : Vector3.zero));
            }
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

    // v088 정비창: 공구 팔 둘이 우주복 여기저기로 옮겨 가며 용접 (팔마다 박자가 다름) · 사용자 로봇팔(받침·아래팔·윗팔)은 천천히 움직임
    //  팔 부품 = 모함 모델에서 관절 자리를 원점으로 따로 내보낸 것 (ToolArmL/R_Base·Upper·Fore · RoboArm_Base·Lower·Upper, export_vessel.py)
    //  공구 팔: 2관절 역기구학 (어깨 → 팔꿈치 → 공구 끝, 팔꿈치는 쉼 자세처럼 바깥 위로 굽음) · 받침은 끝 쪽으로 돎
    public class MenuWeld : MonoBehaviour
    {
        private struct Spark { public Transform T; public Vector3 V; public float Life, Age; }
        private const int Max = 40;
        public const float Gravity = 9.8f, SparkSpeed0 = 1.2f, SparkSpeed1 = 3.2f, Size = 0.03f;
        public const float ArmSpeed = 0.45f, MoveMin = 0.7f, MoveMax = 1.6f, Lift = 0.12f;   // 공구 끝 옮기는 빠르기(m/초) · 옮기는 시간 · 옮기는 동안 들어 올림
        // 팔마다 박자: 용접 시간 · 쉬는 시간 · 불티 수(초당) · 첫 시작 (왼쪽 = 짧게 자주 · 오른쪽 = 길게 드문드문)
        private static readonly Vector2[] WeldLen = { new Vector2(0.8f, 1.6f), new Vector2(1.8f, 3.2f) };
        private static readonly Vector2[] RestLen = { new Vector2(0.3f, 0.8f), new Vector2(0.9f, 1.8f) };
        private static readonly float[] SparkRate = { 16f, 10f }, FirstAt = { 0.4f, 1.9f };
        // 용접할 자리 (우주복 발밑 SuitHang 기준 · 앞 = +z · 왼쪽 팔 = -x 쪽)
        private static readonly Vector3[][] Spots =
        {
            new[] { new Vector3(-0.42f, 1.22f, 0.10f), new Vector3(-0.30f, 0.98f, 0.20f), new Vector3(-0.20f, 1.30f, 0.24f), new Vector3(-0.28f, 0.58f, 0.20f), new Vector3(-0.46f, 1.02f, 0.00f), new Vector3(-0.16f, 1.48f, 0.20f) },
            new[] { new Vector3(0.44f, 1.15f, 0.06f), new Vector3(0.24f, 1.05f, 0.24f), new Vector3(0.30f, 0.70f, 0.20f), new Vector3(0.20f, 1.40f, 0.22f), new Vector3(0.40f, 1.36f, 0.12f), new Vector3(0.16f, 0.86f, 0.24f) },
        };

        private class ToolArm
        {
            public Transform Base, Upper, Fore;
            public Vector3 S, T0, Bend;   // 어깨 · 쉼 자세 공구 끝 · 팔꿈치가 굽는 쪽 (배 기준)
            public float A, B;            // 윗팔 · 아래팔(공구 끝까지) 길이
            public Quaternion U0, F0;     // 쉼 자세 방향 (팔 방향 + 굽는 면)
            public Vector3 Tip, From, To;
            public float Clock, Len;
            public int State, Spot = -1;  // 0 쉼 · 1 옮김 · 2 용접
            public float Acc;
        }

        private readonly Spark[] sparks = new Spark[Max];
        private readonly Light[] lights = new Light[2];
        private readonly Vector3[] tips = new Vector3[2];
        private readonly Color[] cols = { new Color(0.55f, 0.82f, 1f), new Color(1f, 0.62f, 0.25f) };
        private readonly ToolArm[] arms = new ToolArm[2];
        private Transform roboBase, roboLower, roboUpper;
        private Vector3 roboAxis;
        private Material[] mats;
        private Transform ship;
        private Vector3 hang;
        private int next;

        public static MenuWeld Create(Transform ship, Vector3 tipL, Vector3 tipR)
        {
            var go = new GameObject("MenuWeld");
            go.transform.SetParent(ship, false);
            var w = go.AddComponent<MenuWeld>();
            w.ship = ship;
            w.hang = Mothership.SuitHang;
            w.tips[0] = tipL; w.tips[1] = tipR;
            w.mats = new[] { GB.Additive(Texture2D.whiteTexture, w.cols[0] * 2f), GB.Additive(Texture2D.whiteTexture, w.cols[1] * 2f) };
            for (int i = 0; i < 2; i++)
            {
                var lg = new GameObject("WeldLight" + i).AddComponent<Light>();
                lg.transform.SetParent(go.transform, false);
                lg.transform.localPosition = w.tips[i];
                lg.type = LightType.Point; lg.color = w.cols[i]; lg.range = 3.5f; lg.intensity = 0f; lg.shadows = LightShadows.None;
                w.lights[i] = lg;
                w.arms[i] = w.MakeArm(i == 0 ? "ToolArmL_" : "ToolArmR_", w.tips[i]);
            }
            for (int i = 0; i < Max; i++)
            {
                var s = GB.Prim(PrimitiveType.Cube, "Spark" + i, go.transform, Vector3.zero, Vector3.one * Size, w.mats[i % 2], default, false);
                s.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.SetActive(false);
                w.sparks[i].T = s.transform;
            }
            // 사용자 로봇팔: 받침 → 아래팔 → 윗팔 (관절 자리 = 부품 원점) · 굽는 축 = 아래팔이 선 면에 수직
            w.roboBase = ship.Find("RoboArm_Base"); w.roboLower = ship.Find("RoboArm_Lower"); w.roboUpper = ship.Find("RoboArm_Upper");
            if (w.roboBase != null && w.roboLower != null && w.roboUpper != null)
            {
                Vector3 d = w.roboUpper.localPosition - w.roboLower.localPosition;
                w.roboAxis = Vector3.Cross(Vector3.up, d);
                w.roboAxis = w.roboAxis.sqrMagnitude > 1e-6f ? w.roboAxis.normalized : Vector3.right;
                w.roboLower.SetParent(w.roboBase, true);
                w.roboUpper.SetParent(w.roboLower, true);
            }
            else w.roboBase = null;
            go.SetActive(false);
            return w;
        }

        private ToolArm MakeArm(string pre, Vector3 tip)
        {
            Transform b = ship.Find(pre + "Base"), u = ship.Find(pre + "Upper"), f = ship.Find(pre + "Fore");
            if (b == null || u == null || f == null) return null;   // 옛 모델 (팔이 선체에 붙어 있음) = 움직이지 않음
            var a = new ToolArm { Base = b, Upper = u, Fore = f, S = u.localPosition, T0 = tip };
            Vector3 e0 = f.localPosition;
            a.A = (e0 - a.S).magnitude;
            a.B = (tip - e0).magnitude;
            Vector3 n0 = Vector3.Cross(e0 - a.S, tip - e0);
            n0 = n0.sqrMagnitude > 1e-8f ? n0.normalized : Vector3.right;
            a.U0 = Quaternion.LookRotation(e0 - a.S, n0);
            a.F0 = Quaternion.LookRotation(tip - e0, n0);
            Vector3 ax = (tip - a.S).normalized;
            a.Bend = Vector3.ProjectOnPlane(e0 - a.S, ax).normalized;
            a.Tip = tip;
            return a;
        }

        // 공구 끝을 at(배 기준)에 놓는 자세
        private static void Pose(ToolArm a, Vector3 at)
        {
            Vector3 d = at - a.S;
            float L = Mathf.Clamp(d.magnitude, Mathf.Abs(a.A - a.B) + 0.02f, a.A + a.B - 0.02f);
            Vector3 ax = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.up;
            Vector3 tip = a.S + ax * L;
            Vector3 p = Vector3.ProjectOnPlane(a.Bend, ax);
            p = p.sqrMagnitude > 1e-6f ? p.normalized : Vector3.up;
            float x = (a.A * a.A - a.B * a.B + L * L) / (2f * L);
            float y = Mathf.Sqrt(Mathf.Max(0f, a.A * a.A - x * x));
            Vector3 e = a.S + ax * x + p * y;
            Vector3 n = Vector3.Cross(e - a.S, tip - e);
            if (n.sqrMagnitude < 1e-8f) return;
            n.Normalize();
            a.Upper.localRotation = Quaternion.LookRotation(e - a.S, n) * Quaternion.Inverse(a.U0);
            a.Fore.localPosition = e;
            a.Fore.localRotation = Quaternion.LookRotation(tip - e, n) * Quaternion.Inverse(a.F0);
            Vector3 h0 = Vector3.ProjectOnPlane(a.T0 - a.S, Vector3.up), h1 = Vector3.ProjectOnPlane(tip - a.S, Vector3.up);
            if (h0.sqrMagnitude > 1e-6f && h1.sqrMagnitude > 1e-6f) a.Base.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(h0, h1, Vector3.up), Vector3.up);
            a.Tip = tip;
        }

        void Update()
        {
            float t = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Vector3 down = -ship.up;
            for (int i = 0; i < 2; i++)
            {
                ToolArm a = arms[i];
                bool weld;
                Vector3 at;
                if (a != null)
                {
                    a.Clock += dt;
                    if (a.Clock >= a.Len) NextStep(a, i);
                    float k = a.Len > 0f ? Mathf.Clamp01(a.Clock / a.Len) : 1f;
                    Vector3 target = a.To;
                    if (a.State == 1)
                    {
                        float s = k * k * (3f - 2f * k);
                        Vector3 outw = new Vector3(a.To.x - hang.x, 0f, a.To.z - hang.z - 0.05f).normalized;
                        target = Vector3.Lerp(a.From, a.To, s) + outw * Lift * Mathf.Sin(k * Mathf.PI);
                    }
                    else if (a.State == 2)   // 용접 중: 짧은 이음매를 따라 살짝 움직임
                        target = a.To + new Vector3(0f, 0.035f * Mathf.Sin(a.Clock * 2.3f + i), 0f) + new Vector3(0.006f, 0.006f, 0f) * Mathf.Sin(t * 47f);
                    Pose(a, target);
                    weld = a.State == 2;
                    at = ship.TransformPoint(a.Tip);
                    lights[i].transform.localPosition = a.Tip;
                }
                else
                {
                    // 옛 모델: 끝이 고정 · 켜고 끄기만
                    if (t >= FirstAt[i] && Mathf.Repeat(t + FirstAt[i] * 3f, WeldLen[i].y + RestLen[i].y) < WeldLen[i].y) weld = true; else weld = false;
                    at = ship.TransformPoint(tips[i]);
                }
                lights[i].intensity = weld ? Random.Range(1.2f, 4f) : 0f;
                if (!weld) continue;
                float acc = (a != null ? a.Acc : 0f) + SparkRate[i] * dt;
                int n = Mathf.FloorToInt(acc);
                if (a != null) a.Acc = acc - n;
                else if (Random.value < SparkRate[i] * dt) n = 1;
                for (int j = 0; j < n; j++) Emit(i, at, down);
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
            // 사용자 로봇팔: 천천히 돌고 굽힘 (세 관절이 다른 빠르기)
            if (roboBase != null)
            {
                roboBase.localRotation = Quaternion.AngleAxis(22f * Mathf.Sin(t * 0.21f), Vector3.up);
                roboLower.localRotation = Quaternion.AngleAxis(9f * Mathf.Sin(t * 0.29f + 1.1f), roboAxis);
                roboUpper.localRotation = Quaternion.AngleAxis(16f * Mathf.Sin(t * 0.25f + 2.3f) - 6f, roboAxis);
            }
        }

        // 다음 할 일: 쉼 → 옮김 → 용접 → 쉼 …
        private void NextStep(ToolArm a, int i)
        {
            a.Clock = 0f;
            if (a.State == 1) { a.State = 2; a.Len = Random.Range(WeldLen[i].x, WeldLen[i].y); return; }
            if (a.State == 2) { a.State = 0; a.From = a.To = a.Tip; a.Len = Random.Range(RestLen[i].x, RestLen[i].y); return; }
            Vector3[] spots = Spots[i];
            int s = Random.Range(0, spots.Length);
            if (s == a.Spot) s = (s + 1 + Random.Range(0, spots.Length - 1)) % spots.Length;
            a.Spot = s;
            a.From = a.Tip;
            a.To = hang + spots[s];
            a.State = 1;
            a.Len = Mathf.Clamp((a.To - a.From).magnitude / ArmSpeed, MoveMin, MoveMax);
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

        void OnEnable()
        {
            // 팔마다 다른 때 시작 (쉼에서)
            for (int i = 0; i < 2; i++)
                if (arms[i] != null) { arms[i].State = 0; arms[i].Clock = 0f; arms[i].Len = FirstAt[i]; arms[i].From = arms[i].To = arms[i].Tip; }
        }

        void OnDisable()
        {
            for (int i = 0; i < Max; i++) if (sparks[i].T != null) sparks[i].T.gameObject.SetActive(false);
            for (int i = 0; i < 2; i++) if (lights[i] != null) lights[i].intensity = 0f;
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
        private float lift, yawAuto;   // v096 회전판 가운데 높이 · 저절로 돈 각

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
            holder.transform.localPosition = -b.center * Scale;   // v096 가운데가 회전 중심 (잡고 돌릴 때 제자리에서 돎)
            lift = b.extents.y * Scale + Hover;                     //  바닥은 예전처럼 판 위 Hover m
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
            if (MenuTurn.Idle) yawAuto += Spin * Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // v096 마우스로 잡고 있지 않을 때만 저절로 돎
            pivot.localRotation = MenuTurn.Rot(Vector3.up, yawAuto);   // v099 세로축으로만
            pivot.localPosition = Vector3.up * (lift + Bob * Mathf.Sin(t * 1.3f));   // 살짝 떠 있음 (lift = 가운데 높이)
        }
    }
}
