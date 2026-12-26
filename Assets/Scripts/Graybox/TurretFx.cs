using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v110 유인 포탑 3D 이펙트 (예전 Project_D 2D 도트 그림 대신 · PS1 화면 마감과 어울리게 낮은 면 수 + 빛 더하기)
    //  FxKit   = 재질(셰이더 ProjectN/FxGlow: 더하기 · 반투명) · 메시(낮은 면 구 · 사각 · 고리 · 불티 · 꽃잎 화염) · 화면 크기 보정
    //  FxPiece = 풀링 조각 하나 (자리 · 속도 · 저항 · 크기 처음→끝 · 색 처음→가운데→끝 · 화면을 봄 · 따라감)
    //  FxLight = 풀링 점광원 섬광 (폭발·총구 · 동시에 FxLight.MaxAlive개까지)
    //  TracerFx = 개틀링 예광탄 (굵고 밝은 머리 + 주황 꼬리, 날아가 닿으면 불꽃) · BeamLine = 레일건 빛줄기·이온 자국
    //  TurretFx = 유인 포탑이 부르는 묶음 (개틀링 · 미사일 · 폭발 · 레일건)
    //  - 멀리서 보면 360p 도트에 묻히므로 카메라 거리만큼 키움 (FxKit.Far)
    //  v112 도트 스타일: 부드러운 반투명·둥근 섬광 대신 점 디더 + 색 단계 + 각진 낮은 면 수 덩어리(정이십면체 · 3D 별)
    //       크기는 '렌더 점 몇 개 이상'으로 보장 (FxKit.S · Px) — 가까우면 실제 크기, 멀면 최소 점 수
    //       착탄 불꽃은 맞은 적을 따라감 (예광탄이 날아가는 동안 적이 움직여도 어긋나지 않게) · 맞은 적은 하얗게 번쩍 (HitFlash)
    public static class FxKit
    {
        private static Shader shader;
        private static Material addSoft, addFlat, addFlare, alphaSoft, addLine, alphaFlat;
        private static Mesh sphere, quad, ring, ringThin, spike, petals, ico, star;
        private static PixelRender pixel;
        private static Camera pixelCam;
        private static Texture2D flareTex, lineTex;
        private static Camera cam;
        private static int camFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            shader = null;
            addSoft = addFlat = addFlare = alphaSoft = addLine = alphaFlat = null;
            sphere = quad = ring = ringThin = spike = petals = ico = star = null;
            viewFrame = -1;
            pixel = null; pixelCam = null;
            flareTex = lineTex = null;
            cam = null; camFrame = -1;
        }

        public static Camera Cam
        {
            get
            {
                if (camFrame != Time.frameCount || cam == null)
                {
                    camFrame = Time.frameCount;
                    cam = OrbitCamera.Main != null ? OrbitCamera.Main.Cam : Camera.main;
                }
                return cam;
            }
        }

        // 카메라에서 멀수록 크게 (near m까지 1배 · 그 뒤 거리 비례 · 최대 max배)
        public static float Far(Vector3 p, float near = 30f, float max = 6f)
        {
            Camera c = Cam;
            if (c == null) return 1f;
            return Mathf.Clamp((p - c.transform.position).magnitude / near, 1f, max);
        }

        // v112 렌더 점 하나의 세계 크기 (p 깊이에서) — 도트 렌더(PixelRender)면 그 높이, 아니면 화면 높이
        public static float Px(Vector3 p)
        {
            Camera c = Cam;
            if (c == null) return 0.05f;
            if (pixelCam != c) { pixelCam = c; pixel = c.GetComponent<PixelRender>(); }
            float h = pixel != null && pixel.On ? pixel.Height : Screen.height;
            float d = Mathf.Max(0.2f, Vector3.Dot(p - c.transform.position, c.transform.forward));
            return 2f * d * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(90f, h);
        }

        // v172 그 자리에서 화면 높이가 몇 m인지 (카메라까지의 거리 기준) — 화면을 덮을 만큼 큰 조각을 묶을 때
        private static int viewFrame = -1;
        private static Vector3 viewAt;
        private static float viewTan;
        public static float View(Vector3 p)
        {
            if (viewFrame != Time.frameCount)
            {
                viewFrame = Time.frameCount;
                Camera c = Cam;
                viewTan = c != null ? 2f * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) : 0f;
                if (c != null) viewAt = c.transform.position;
            }
            return viewTan <= 0f ? 1e6f : Mathf.Max(0.05f, (p - viewAt).magnitude) * viewTan;
        }

        // v112 크기 = 실제 m 또는 점 minPx개 중 큰 쪽 (멀어도 점 몇 개는 보이게)
        public static float S(Vector3 p, float m, float minPx) => Mathf.Max(m, minPx * Px(p));

        // 공·빛덩이 (가장자리 투명) · 납작한 빛 (고리·불티) · 섬광(둥근 무늬) · 연기 · 선 · 탄피
        //  v112: Soft = 각진 면 명암 (FxGlow) · 색 단계 수 (더하기 5 · 불투명 6)
        public static Material AddSoft => addSoft != null ? addSoft : addSoft = Make("AddSoft", true, 1f, null);
        public static Material AddFlat => addFlat != null ? addFlat : addFlat = Make("AddFlat", true, 0f, null);
        public static Material AddFlare => addFlare != null ? addFlare : addFlare = Make("AddFlare", true, 0f, FlareTex);
        public static Material AlphaSoft => alphaSoft != null ? alphaSoft : alphaSoft = Make("AlphaSoft", false, 1f, null);
        public static Material AlphaFlat => alphaFlat != null ? alphaFlat : alphaFlat = Make("AlphaFlat", false, 0f, null);
        public static Material AddLine => addLine != null ? addLine : addLine = Make("AddLine", true, 0f, LineTex);

        private static Material Make(string name, bool add, float soft, Texture tex)
        {
            if (shader == null) shader = Shader.Find("ProjectN/FxGlow");
            Shader s = shader;
            if (s == null) s = Shader.Find("ProjectN/LineTex");   // 셰이더가 없을 때 (반투명 · 색은 꼭짓점 색만)
            if (s == null) s = Shader.Find("Sprites/Default");
            var m = new Material(s) { name = "Fx_" + name };
            if (m.HasProperty("_Additive")) m.SetFloat("_Additive", add ? 1f : 0f);
            if (m.HasProperty("_Soft")) m.SetFloat("_Soft", soft);
            if (m.HasProperty("_Levels")) m.SetFloat("_Levels", add ? 5f : 6f);
            if (tex != null) m.mainTexture = tex;
            m.renderQueue = add ? 3010 : 3000;
            return m;
        }

        // 섬광 무늬: 가운데 흰 점 + 십자 빛살 + 둥근 번짐 (32칸, 부드럽게)
        private static Texture2D FlareTex
        {
            get
            {
                if (flareTex != null) return flareTex;
                const int n = 32;
                flareTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "FxFlare", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float glow = Mathf.Clamp01(1f - r);
                        glow *= glow;
                        float core = Mathf.Clamp01(1f - r * 3.2f);
                        float ray = Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(u), Mathf.Abs(v)) * 9f) * Mathf.Clamp01(1f - r);
                        float a = Mathf.Clamp01(glow * 0.8f + core + ray * 0.6f);
                        flareTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                flareTex.Apply(false, true);
                return flareTex;
            }
        }

        // 선 무늬 (v112 딱딱하게): 폭 방향 가운데 60% = 꽉 참 · 바깥 = 반 (디더로 점점이) · 끝 = 없음 · 점 필터
        private static Texture2D LineTex
        {
            get
            {
                if (lineTex != null) return lineTex;
                const int h = 8;
                lineTex = new Texture2D(2, h, TextureFormat.RGBA32, false) { name = "FxLine", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                for (int y = 0; y < h; y++)
                {
                    float v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float a = v < 0.6f ? 1f : v < 0.85f ? 0.5f : 0f;
                    for (int x = 0; x < 2; x++) lineTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                lineTex.Apply(false, true);
                return lineTex;
            }
        }

        // ── 메시 (꼭짓점 색 = 흰색, 알파는 모양에 따라) ──
        public static Mesh Sphere
        {
            get
            {
                if (sphere != null) return sphere;
                // 정이십면체를 한 번 나눔 (42점 · 80면)
                float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
                var v = new List<Vector3>
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
                };
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
                };
                var mid = new Dictionary<long, int>();
                var tris = new List<int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                    if (mid.TryGetValue(key, out int i)) return i;
                    v.Add((v[a] + v[b]) * 0.5f);
                    mid[key] = v.Count - 1;
                    return v.Count - 1;
                }
                for (int i = 0; i < f.Length; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                var nrm = new Vector3[v.Count];
                var col = new Color[v.Count];
                var uv = new Vector2[v.Count];
                for (int i = 0; i < v.Count; i++) { v[i] = v[i].normalized * 0.5f; nrm[i] = v[i].normalized; col[i] = Color.white; uv[i] = new Vector2(0.5f, 0.5f); }
                sphere = new Mesh { name = "FxSphere" };
                sphere.SetVertices(v);
                sphere.normals = nrm;
                sphere.colors = col;
                sphere.uv = uv;
                sphere.SetTriangles(tris, 0);
                sphere.RecalculateBounds();
                return sphere;
            }
        }

        // v112 정이십면체 (12점 · 20면): 각진 불덩이·연기·파편 (셰이더가 면마다 명암)
        public static Mesh Ico
        {
            get
            {
                if (ico != null) return ico;
                float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
                var v = new Vector3[]
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
                };
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
                };
                var col = new Color[v.Length];
                var uv = new Vector2[v.Length];
                var n = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) { v[i] = v[i].normalized * 0.5f; n[i] = v[i].normalized; col[i] = Color.white; uv[i] = new Vector2(0.5f, 0.5f); }
                ico = new Mesh { name = "FxIco", vertices = v, normals = n, colors = col, uv = uv, triangles = f };
                ico.RecalculateBounds();
                return ico;
            }
        }

        // v112 3D 별 (섬광): 축 셋 + 대각 넷 방향의 뾰족한 가시 (어느 쪽에서 봐도 별 모양 · 지름 1)
        public static Mesh Star
        {
            get
            {
                if (star != null) return star;
                var dirs = new[] { Vector3.right, Vector3.up, Vector3.forward, new Vector3(1, 1, 1), new Vector3(-1, 1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, -1) };
                var v = new List<Vector3>();
                var c = new List<Color>();
                var t = new List<int>();
                for (int k = 0; k < dirs.Length; k++)
                {
                    Vector3 d = dirs[k].normalized;
                    float len = k < 3 ? 0.5f : 0.3f, w = k < 3 ? 0.09f : 0.06f;
                    Vector3 a = FxKit.Perp(d), b = Vector3.Cross(d, a);
                    int s0 = v.Count;
                    v.Add(d * len); c.Add(Color.white);
                    v.Add(-d * len); c.Add(Color.white);
                    for (int i = 0; i < 4; i++)
                    {
                        float ang = i * Mathf.PI * 0.5f;
                        v.Add((a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * w); c.Add(Color.white);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        int r0 = s0 + 2 + i, r1 = s0 + 2 + (i + 1) % 4;
                        t.AddRange(new[] { s0, r0, r1, s0 + 1, r1, r0 });
                    }
                }
                star = new Mesh { name = "FxStar" };
                star.SetVertices(v);
                star.SetColors(c);
                var n = new Vector3[v.Count];
                var uv = new Vector2[v.Count];
                for (int i = 0; i < n.Length; i++) { n[i] = v[i].sqrMagnitude > 1e-6f ? v[i].normalized : Vector3.up; uv[i] = new Vector2(0.5f, 0.5f); }
                star.normals = n;
                star.uv = uv;
                star.SetTriangles(t, 0);
                star.RecalculateBounds();
                return star;
            }
        }

        public static Mesh Quad
        {
            get
            {
                if (quad != null) return quad;
                quad = new Mesh { name = "FxQuad" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                quad.RecalculateBounds();
                return quad;
            }
        }

        // 고리: XY 평면, 반지름 1 (안 0.72 ~ 밖 1), 가운데가 진하고 안·밖 가장자리는 투명
        public static Mesh Ring => ring != null ? ring : ring = MakeRing(16, 0.74f, 0.88f);
        // v172 가는 고리: 화면을 가로지를 만큼 큰 충격파 (굵은 띠는 점으로 화면을 덮음)
        public static Mesh RingThin => ringThin != null ? ringThin : ringThin = MakeRing(32, 0.95f, 0.98f);
        private static Mesh MakeRing(int seg, float r0, float r1)
        {
            {
                float[] rad = { r0, r1, 1f };
                float[] al = { 0f, 1f, 0f };
                var v = new Vector3[seg * 3];
                var c = new Color[seg * 3];
                var n = new Vector3[seg * 3];
                var uv = new Vector2[seg * 3];
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    for (int j = 0; j < 3; j++)
                    {
                        v[i * 3 + j] = d * rad[j];
                        c[i * 3 + j] = new Color(1f, 1f, 1f, al[j]);
                        n[i * 3 + j] = Vector3.back;
                        uv[i * 3 + j] = new Vector2(0.5f, 0.5f);
                    }
                }
                var t = new List<int>();
                for (int i = 0; i < seg; i++)
                {
                    int a = i * 3, b = ((i + 1) % seg) * 3;
                    for (int j = 0; j < 2; j++) t.AddRange(new[] { a + j, b + j, b + j + 1, a + j, b + j + 1, a + j + 1 });
                }
                var m = new Mesh { name = "FxRing", vertices = v, colors = c, normals = n, uv = uv };
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        // 불티: +Z로 뻗은 마름모 두 장 (십자) · 꼬리(z=0) 투명 → 머리(z=1) 진함 · 폭 1
        public static Mesh Spike
        {
            get
            {
                if (spike != null) return spike;
                var v = new List<Vector3>();
                var c = new List<Color>();
                var t = new List<int>();
                for (int k = 0; k < 2; k++)
                {
                    Vector3 side = k == 0 ? Vector3.right : Vector3.up;
                    int b = v.Count;
                    v.Add(Vector3.zero); c.Add(new Color(1f, 1f, 1f, 0f));
                    v.Add(side * 0.5f + Vector3.forward * 0.7f); c.Add(new Color(1f, 1f, 1f, 0.8f));
                    v.Add(Vector3.forward); c.Add(Color.white);
                    v.Add(-side * 0.5f + Vector3.forward * 0.7f); c.Add(new Color(1f, 1f, 1f, 0.8f));
                    t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
                spike = new Mesh { name = "FxSpike" };
                spike.SetVertices(v);
                spike.SetColors(c);
                var n = new Vector3[v.Count];
                var uv = new Vector2[v.Count];
                for (int i = 0; i < n.Length; i++) { n[i] = Vector3.back; uv[i] = new Vector2(0.5f, 0.5f); }
                spike.normals = n;
                spike.uv = uv;
                spike.SetTriangles(t, 0);
                spike.RecalculateBounds();
                return spike;
            }
        }

        // 총구 화염 꽃잎: +Z로 뻗은 연 모양 네 장을 45°씩 돌림 · 뿌리 진함 → 끝 투명
        public static Mesh Petals
        {
            get
            {
                if (petals != null) return petals;
                var v = new List<Vector3>();
                var c = new List<Color>();
                var t = new List<int>();
                for (int k = 0; k < 4; k++)
                {
                    Quaternion q = Quaternion.Euler(0f, 0f, k * 45f);
                    int b = v.Count;
                    v.Add(Vector3.zero); c.Add(Color.white);
                    v.Add(q * new Vector3(0.5f, 0f, 0.28f)); c.Add(new Color(1f, 1f, 1f, 0.85f));
                    v.Add(q * new Vector3(0f, 0f, 1f)); c.Add(new Color(1f, 1f, 1f, 0f));
                    v.Add(q * new Vector3(-0.5f, 0f, 0.28f)); c.Add(new Color(1f, 1f, 1f, 0.85f));
                    t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
                petals = new Mesh { name = "FxPetals" };
                petals.SetVertices(v);
                petals.SetColors(c);
                var n = new Vector3[v.Count];
                var uv = new Vector2[v.Count];
                for (int i = 0; i < n.Length; i++) { n[i] = Vector3.back; uv[i] = new Vector2(0.5f, 0.5f); }
                petals.normals = n;
                petals.uv = uv;
                petals.SetTriangles(t, 0);
                petals.RecalculateBounds();
                return petals;
            }
        }

        // 선 하나 (풀링은 쓰는 쪽에서)
        public static LineRenderer NewLine(string name, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.sharedMaterial = AddLine;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 2;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return lr;
        }

        public static Vector3 Perp(Vector3 d)
        {
            Vector3 a = Vector3.Cross(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.right);
            return a.sqrMagnitude > 1e-6f ? a.normalized : Vector3.right;
        }

        // d 둘레 반각 deg 안 아무 방향
        public static Vector3 Cone(Vector3 d, float deg)
        {
            d = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
            Vector3 a = Perp(d), b = Vector3.Cross(d, a);
            Vector2 r = Random.insideUnitCircle * Mathf.Tan(Mathf.Clamp(deg, 0f, 89f) * Mathf.Deg2Rad);
            return (d + a * r.x + b * r.y).normalized;
        }
    }

    // 풀링 조각 하나: 카메라가 자리 잡은 뒤(LateUpdate · 늦게) 움직이고 화면을 봄
    [DefaultExecutionOrder(600)]
    public class FxPiece : MonoBehaviour
    {
        public const int MaxAlive = 2400;   // v115 1100 → 2400 (미사일 18발 일제 사격의 연기·폭발만으로 꽉 차 총구 섬광·레일건이 안 나왔음)
        private static readonly Stack<FxPiece> pool = new Stack<FxPiece>();
        private static int alive;
        private static MaterialPropertyBlock mpb;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { pool.Clear(); alive = 0; mpb = null; BaseDelay = 0f; }

        private MeshFilter mf;
        private MeshRenderer mr;
        private Vector3 vel, s0, s1, spin, followLocal;
        private Color c0, cm, c1;
        private float life, max, drag, ease, midAt, roll, delay;
        private bool face, hasMid, inUse, stretch, glue, solid;
        private int kind;                // v172 0 가는 것(불티·화염) · 1 덩이 · 2 별 · 3 고리
        private Quaternion glueRot;
        private Transform follow;
        private Quaternion baseRot;

        public static float BaseDelay;   // v156 지금부터 만드는 조각을 모두 이만큼 늦게 (큰 적의 연쇄 폭발 · 쓰고 나면 0으로)
        public static bool Full => alive >= MaxAlive;
        public static bool Crowded => alive >= MaxAlive * 0.55f;   // v115 붐빔: 연기·불티 같은 덜 중요한 조각은 줄이거나 건너뜀 (총구·레일건·폭발 심 자리를 남겨 둠)

        public static FxPiece Spawn(Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 size0, Vector3 size1, Color col0, Color col1, float lifeTime)
        {
            if (alive >= MaxAlive || mesh == null || mat == null || lifeTime <= 0f) return null;
            FxPiece f = null;
            while (pool.Count > 0 && f == null) f = pool.Pop();
            if (f == null)
            {
                var go = new GameObject("Fx");
                f = go.AddComponent<FxPiece>();
                f.mf = go.AddComponent<MeshFilter>();
                f.mr = go.AddComponent<MeshRenderer>();
                f.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                f.mr.receiveShadows = false;
                f.mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                f.mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            else f.gameObject.SetActive(true);
            f.mf.sharedMesh = mesh;
            f.mr.sharedMaterial = mat;
            f.transform.SetPositionAndRotation(pos, rot);
            f.baseRot = rot;
            f.s0 = size0; f.s1 = size1; f.c0 = col0; f.c1 = col1;
            f.kind = mesh == FxKit.Ico ? 1 : mesh == FxKit.Star ? 2 : mesh == FxKit.Ring || mesh == FxKit.RingThin ? 3 : 0;
            f.solid = mat == FxKit.AlphaSoft || mat == FxKit.AlphaFlat;
            f.life = f.max = lifeTime;
            f.vel = f.spin = Vector3.zero;
            f.drag = 0f; f.ease = 1f; f.roll = 0f; f.delay = BaseDelay;
            f.face = f.hasMid = f.stretch = f.glue = false;
            f.follow = null;
            f.inUse = true;
            alive++;
            f.Apply(0f);
            f.mr.enabled = f.delay <= 0f;
            return f;
        }

        // 아래는 이어 쓰는 설정 (null이어도 부를 수 있게 확장 메서드 대신 null 검사는 부르는 쪽 ?.)
        public FxPiece Move(Vector3 v, float dragPerSec = 0f) { vel = v; drag = dragPerSec; return this; }
        public FxPiece Face(float rollDeg = 0f) { face = true; roll = rollDeg; return this; }
        public FxPiece Spin(Vector3 degPerSec) { spin = degPerSec; return this; }
        public FxPiece Ease(float power) { ease = Mathf.Max(0.1f, power); return this; }   // 크기: 1 = 고르게 · 2~4 = 빨리 커지고 천천히
        public FxPiece Mid(Color c, float at) { cm = c; midAt = Mathf.Clamp(at, 0.01f, 0.99f); hasMid = true; Apply(0f); return this; }
        public FxPiece Hold(float at) => Mid(c0, at);   // v115 처음 색을 at까지 그대로 (점 디더에선 알파가 곧 점 개수 → 바로 옅어지면 거의 안 보였음)
        public FxPiece Follow(Transform t) { follow = t; if (t != null) followLocal = t.InverseTransformPoint(transform.position); return this; }
        public FxPiece Stick(Transform t) { Follow(t); glue = t != null; if (glue) glueRot = Quaternion.Inverse(t.rotation) * transform.rotation; return this; }   // v154 자리·방향까지 붙음 · 대상이 없어지면 같이 사라짐 (그물 · 금)
        public FxPiece Stretch() { stretch = true; return this; }   // 날아가는 쪽으로 늘 돌아섬 (불티)
        public FxPiece Delay(float s) { delay = BaseDelay + Mathf.Max(0f, s); if (delay > 0f) mr.enabled = false; return this; }

        void LateUpdate()
        {
            if (!inUse) return;
            float dt = DotFx.Dt;   // v156 출격 연출 중엔 실제 시간
            if (delay > 0f)
            {
                delay -= dt;
                if (delay > 0f) return;
                mr.enabled = true;
            }
            life -= dt;
            if (life <= 0f || glue && follow == null) { Release(); return; }
            if (follow != null) { transform.position = follow.TransformPoint(followLocal); if (glue) transform.rotation = follow.rotation * glueRot; }
            else if (vel.sqrMagnitude > 0f)
            {
                transform.position += vel * dt;
                if (drag > 0f) vel *= Mathf.Exp(-drag * dt);
                if (stretch && vel.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(vel);
            }
            if (spin.sqrMagnitude > 0f) transform.Rotate(spin * dt, Space.Self);
            if (face)
            {
                Camera c = FxKit.Cam;
                if (c != null) transform.rotation = c.transform.rotation * Quaternion.Euler(0f, 0f, roll);
            }
            Apply(1f - life / max);
        }

        private void Apply(float t)
        {
            float e = ease == 1f ? t : 1f - Mathf.Pow(1f - t, ease);
            Vector3 sc = Vector3.LerpUnclamped(s0, s1, e);
            Color c;
            if (hasMid) c = t < midAt ? Color.Lerp(c0, cm, t / midAt) : Color.Lerp(cm, c1, (t - midAt) / (1f - midAt));
            else c = Color.Lerp(c0, c1, t);
            if (kind != 0) sc *= Fit(sc.x, t, ref c);
            transform.localScale = sc;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetColor(ColorId, c);
            mr.SetPropertyBlock(mpb);
        }

        // v172 (사용자 12-26: 도트는 좋은데 범위가 큰 것은 시야를 가리고 어지러움)
        //  - 한 조각이 화면을 덮지 못하게: 화면 높이의 연기 26% · 불덩이 60→32% · 별 75% · 고리 110%까지 (연출 중에는 1.35배)
        //  - 화면에서 큰 덩이는 옅어지며 넓은 점 격자를 남기는 대신, 또렷한 채로 줄어들어 없어짐 (작은 것은 예전처럼 점으로 흩어짐)
        public const float SmokeCap = 0.26f, FireCap = 0.6f, FireLate = 0.32f, StarCap = 0.75f, RingCap = 1.1f, Solid = 0.88f;
        private float Fit(float size, float t, ref Color c)
        {
            float view = FxKit.View(transform.position), k = size * (kind == 3 ? 2f : 1f) / view;
            float cap = kind == 3 ? RingCap : kind == 2 ? StarCap : solid ? SmokeCap : Mathf.Max(FireLate, FireCap - 1.1f * t);
            if (kind != 3 && Cine.Active) cap *= 1.35f;
            float f = k > cap ? cap / k : 1f;
            if (kind == 1 && c1.a < 0.05f && c.a < Solid)
            {
                float w = Mathf.Clamp01((k * f - 0.03f) / 0.06f);
                if (w > 0f)
                {
                    f *= Mathf.Lerp(1f, Mathf.Pow(Mathf.Clamp01(c.a / Solid), 0.6f), w);
                    c.a = Mathf.Lerp(c.a, Solid, w);
                }
            }
            return f;
        }

        private void Release()
        {
            if (!inUse) return;
            inUse = false;
            alive = Mathf.Max(0, alive - 1);
            follow = null;
            gameObject.SetActive(false);
            pool.Push(this);
        }

        void OnDestroy() { if (inUse) { inUse = false; alive = Mathf.Max(0, alive - 1); } }
    }

    // 풀링 점광원 섬광 (밝기가 제곱으로 꺼짐)
    [DefaultExecutionOrder(600)]
    public class FxLight : MonoBehaviour
    {
        public const int MaxAlive = 10;
        public static bool Busy => alive >= 5;   // v154 작은 포탑은 절반까지만
        private static readonly Stack<FxLight> pool = new Stack<FxLight>();
        private static int alive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { pool.Clear(); alive = 0; }

        private Light l;
        private float life, max, i0;
        private bool inUse;

        public static void Pulse(Vector3 pos, Color c, float intensity, float range, float lifeTime)
        {
            if (alive >= MaxAlive || lifeTime <= 0f || FxPiece.BaseDelay > 0f) return;
            FxLight f = null;
            while (pool.Count > 0 && f == null) f = pool.Pop();
            if (f == null)
            {
                var go = new GameObject("FxLight");
                f = go.AddComponent<FxLight>();
                f.l = go.AddComponent<Light>();
                f.l.type = LightType.Point;
                f.l.shadows = LightShadows.None;
            }
            else f.gameObject.SetActive(true);
            f.transform.position = pos;
            f.l.color = c;
            f.l.range = range;
            f.l.intensity = f.i0 = intensity;
            f.life = f.max = lifeTime;
            f.inUse = true;
            alive++;
        }

        void LateUpdate()
        {
            if (!inUse) return;
            life -= DotFx.Dt;
            if (life <= 0f)
            {
                inUse = false;
                alive = Mathf.Max(0, alive - 1);
                gameObject.SetActive(false);
                pool.Push(this);
                return;
            }
            float k = life / max;
            l.intensity = i0 * k * k;
        }

        void OnDestroy() { if (inUse) { inUse = false; alive = Mathf.Max(0, alive - 1); } }
    }

    // 개틀링 예광탄: 굵고 밝은 머리 + 주황 꼬리가 날아감 (판정은 쏘는 순간, 그림이 닿을 때 불꽃) · 카메라에서 멀수록 굵게
    //  v112 맞은 적이 있으면 끝점이 그 적의 맞은 자리를 따라감 → 닿는 순간 그 자리에 불꽃·번쩍·소리·명중 표시 (사람이 쏜 탄만 표시·화면 소리)
    [DefaultExecutionOrder(600)]
    public class TracerFx : MonoBehaviour
    {
        public struct Spec
        {
            public Vector3 From, To;
            public bool Bright, Hit, Rock, Manned, Kill, Weak, OnTarget;   // Hit = 무엇엔가 닿음 · OnTarget = 적·데브리를 맞힘 (정거장 벽 = 아님)
            public Debris Target;   // 맞은 적·데브리 (없으면 To 고정)
            public float K, KP;     // v154 작은 포탑: 크기 배율 · 최소 점 배율 (0 = 대형 포탑)
            public bool Fp;         // v157 손에 든 총: 눈앞에서 굵게 번지지 않게 총구 쪽 8m는 가늘게
        }
        private class Shot
        {
            public LineRenderer lr;
            public Spec s;
            public Vector3 local;
            public Transform tgt;
            public float travel, speed, len, width;
            public bool arrived;
        }
        private static TracerFx inst;
        private readonly List<Shot> active = new List<Shot>();
        private readonly Stack<LineRenderer> pool = new Stack<LineRenderer>();
        public const int MaxActive = 320;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { inst = null; }

        public static void Fire(Spec spec, float speed, float len, float width, Color head, Color tail)
        {
            if (inst == null) inst = new GameObject("TracerFx").AddComponent<TracerFx>();
            if (inst.active.Count >= MaxActive) { if (spec.Hit) TurretFx.BulletImpact(spec); return; }   // 넘치면 그림만 빼고 불꽃은 바로
            if ((spec.To - spec.From).sqrMagnitude < 0.25f) return;
            LineRenderer lr = inst.pool.Count > 0 ? inst.pool.Pop() : null;
            if (lr == null) lr = FxKit.NewLine("Tracer", inst.transform);
            tail.a = 0f;
            lr.startColor = tail;
            lr.endColor = head;
            lr.enabled = true;
            var sh = new Shot { lr = lr, s = spec, speed = speed, len = len, width = width };
            if (spec.Target != null) { sh.tgt = spec.Target.transform; sh.local = sh.tgt.InverseTransformPoint(spec.To); }
            inst.active.Add(sh);
            inst.Place(sh);
        }

        private Vector3 End(Shot s) => s.tgt != null ? s.tgt.TransformPoint(s.local) : s.s.To;

        private void Place(Shot s)
        {
            Vector3 end = End(s), d = end - s.s.From;
            float dist = Mathf.Max(0.01f, d.magnitude);
            Vector3 dir = d / dist;
            float head = Mathf.Min(s.travel, dist);
            Vector3 hp = s.s.From + dir * head;
            float px = FxKit.Px(hp);
            float kp = s.s.K > 0f ? s.s.KP : 1f;
            float len = Mathf.Max(s.len, px * 14f * kp), tail = Mathf.Max(0f, s.travel - len);
            float t0 = Mathf.Min(tail, head - 0.01f);
            Vector3 tp = s.s.From + dir * t0;
            s.lr.SetPosition(0, tp);
            s.lr.SetPosition(1, hp);
            float m = Mathf.Max(1f, (s.s.Bright ? 3f : 2f) * kp);
            if (s.s.Fp)
            {
                s.lr.startWidth = Mathf.Max(Mathf.Lerp(0.003f, s.width, t0 / 8f), FxKit.Px(tp) * m * 0.6f);
                s.lr.endWidth = Mathf.Max(Mathf.Lerp(0.004f, s.width, head / 8f), px * m);
            }
            else s.lr.startWidth = s.lr.endWidth = Mathf.Max(s.width, px * m);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Shot s = active[i];
                s.travel += s.speed * dt;
                float dist = (End(s) - s.s.From).magnitude;
                if (!s.arrived && s.travel >= dist)
                {
                    s.arrived = true;
                    if (s.s.Hit)
                    {
                        Spec sp = s.s;
                        sp.To = End(s);
                        if (s.tgt == null) sp.Target = null;
                        TurretFx.BulletImpact(sp);
                    }
                }
                if (s.travel - Mathf.Max(s.len, 1f) >= dist)
                {
                    s.lr.enabled = false;
                    pool.Push(s.lr);
                    active.RemoveAt(i);
                    continue;
                }
                Place(s);
            }
        }
    }

    // 레일건 빛줄기·이온 자국: 선 하나가 굵기·색이 줄며 사라짐 (jitter > 0 = 지그재그가 커지며 흩어짐)
    [DefaultExecutionOrder(600)]
    public class BeamLine : MonoBehaviour
    {
        private LineRenderer lr;
        private float life, max, w0, jitter;
        private Color c0, c1;
        private Vector3 a, b;
        private Vector3[] pts, offs;
        private static readonly Stack<BeamLine> pool = new Stack<BeamLine>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { pool.Clear(); }

        public static void Play(Vector3 from, Vector3 to, float width, Color start, Color end, float lifeTime, float jitter = 0f, int points = 2)
        {
            BeamLine bl = null;
            while (pool.Count > 0 && bl == null) bl = pool.Pop();   // v154 작은 포탑도 쓰므로 돌려 씀
            if (bl == null)
            {
                var go = new GameObject("BeamLine");
                bl = go.AddComponent<BeamLine>();
                bl.lr = FxKit.NewLine("Line", go.transform);
            }
            else bl.gameObject.SetActive(true);
            bl.a = from; bl.b = to; bl.w0 = width; bl.c0 = start; bl.c1 = end; bl.life = bl.max = lifeTime; bl.jitter = jitter;
            int n = Mathf.Max(2, points);
            bl.lr.positionCount = n;
            if (bl.pts == null || bl.pts.Length != n) { bl.pts = new Vector3[n]; bl.offs = new Vector3[n]; }
            Vector3 d = to - from;
            Vector3 p = FxKit.Perp(d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward), q = Vector3.Cross(d.normalized, p);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                float m = i == 0 || i == n - 1 ? 0f : 1f;
                bl.offs[i] = (p * Random.Range(-1f, 1f) + q * Random.Range(-1f, 1f)) * m;
                bl.pts[i] = Vector3.Lerp(from, to, t);
            }
            bl.Apply(0f);
        }

        void LateUpdate()
        {
            life -= DotFx.Dt;
            if (life <= 0f) { gameObject.SetActive(false); pool.Push(this); return; }
            Apply(1f - life / max);
        }

        private void Apply(float t)
        {
            int n = pts.Length;
            float j = jitter * (0.3f + t * 1.4f);
            for (int i = 0; i < n; i++) lr.SetPosition(i, pts[i] + offs[i] * j);
            Color c = Color.Lerp(c0, c1, Mathf.Clamp01((t - 0.35f) / 0.65f));   // v115 처음 35%는 꽉 찬 색 (점 디더에서 바로 옅어지지 않게)
            lr.startColor = lr.endColor = c;
            float e = 1f - t;
            lr.widthMultiplier = w0 * (0.25f + 0.75f * e * e);
        }
    }

    // v112 맞은 적이 하얗게 번쩍 (ToonLit의 _HitFlash를 렌더러마다 속성 블록으로 · 0.1초에 걸쳐 꺼짐)
    [DefaultExecutionOrder(600)]
    public class HitFlash : MonoBehaviour
    {
        private static readonly int FlashId = Shader.PropertyToID("_HitFlash");
        private static MaterialPropertyBlock mpb;
        private Renderer[] rs;
        private float amt, shown = -1f;

        // k = 세기 (0~1, 세 단계로 보임) · 개틀링 0.3 (연사 중 계속 1/3) · 함재기 총 0.5 · 미사일 0.8 · 레일건 1
        public static void Ping(Debris d, float k)
        {
            if (d == null || d.Size >= 30f) return;   // v159 배틀크루저·공성함은 안 번쩍 (사용자 12-25: 덩치가 커서 깜빡이는 게 보기 불편) — 맞은 자리 불꽃으로 알림
            if (d.Size >= 12f) k = Mathf.Min(k * 0.5f, 0.3f);   // 포격함 등 큰 배는 가장 약한 단계만
            HitFlash h = d.GetComponent<HitFlash>();
            if (h == null) h = d.gameObject.AddComponent<HitFlash>();
            h.amt = Mathf.Max(h.amt, Mathf.Clamp01(k));
            h.enabled = true;
        }

        void Awake()
        {
            var list = new List<Renderer>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
            rs = list.ToArray();
        }

        void LateUpdate()
        {
            amt = Mathf.MoveTowards(amt, 0f, Time.deltaTime * 9f);
            float a = amt > 0.02f ? Mathf.Ceil(amt * 3f) / 3f : 0f;   // 도트답게 세 단계로 꺼짐
            if (a != shown)
            {
                shown = a;
                if (mpb == null) mpb = new MaterialPropertyBlock();
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetFloat(FlashId, a);
                    r.SetPropertyBlock(mpb);
                }
            }
            if (a <= 0f) enabled = false;
        }
    }

    // ── 유인 포탑이 부르는 묶음 (v112 도트 스타일 · 크기는 '실제 m 또는 점 몇 개') ──
    public static class TurretFx
    {
        private static readonly Color Hot = new Color(1f, 0.95f, 0.72f), Orange = new Color(1f, 0.6f, 0.15f), Ember = new Color(1f, 0.3f, 0.05f, 0f);
        private static readonly Color Smoke = new Color(0.3f, 0.29f, 0.29f, 0.85f), SmokeEnd = new Color(0.36f, 0.35f, 0.35f, 0f);
        private static int shotCount;

        private static Vector3 V(float s) => new Vector3(s, s, s);

        // v154 같은 이펙트를 작게 (요격 모듈): Begin(크기 배율, 최소 점 배율) … End() 사이에 부른 것은 길이·속도·빛이 모두 줄어듦 (1 = 대형 포탑 그대로)
        private static float K = 1f, KP = 1f;
        public static void Begin(float k, float kp) { K = k; KP = kp; }
        public static void End() { K = KP = 1f; }
        private static float S(Vector3 p, float m, float px) => FxKit.S(p, m * K, px * KP);
        private static float RS(Vector3 p, float m, float px) => FxKit.S(p, m, px * KP);   // 레일건은 scale이 이미 크기
        private static void Light(Vector3 p, Color c, float intensity, float range, float life)
        {
            if (K < 1f && FxLight.Busy) return;   // 빛은 열 개까지 → 작은 포탑은 자리가 남을 때만
            FxLight.Pulse(p, c, intensity * Mathf.Lerp(0.5f, 1f, K), range * Mathf.Max(K, 0.35f), life);
        }

        // ── 개틀링 ──
        // 총구: 꽃잎 화염 + 3D 별 섬광 (총구를 따라감) + 두 발마다 빛
        public static void GatlingMuzzle(Transform mz, Vector3 dir)
        {
            if (mz == null) return;
            Vector3 p = mz.position;
            Quaternion q = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
            // v115 더 크고 오래 (점 7~18개 이상 · 0.07초 중 앞 60%는 꽉 찬 색) — v112엔 너무 작고 바로 옅어져 거의 안 보였음
            float w = S(p, 1.4f, 8f), len = S(p, Random.Range(3f, 4.6f), 20f);
            FxPiece.Spawn(FxKit.Petals, FxKit.AddFlat, p, q, new Vector3(w, w, len) * 0.9f, new Vector3(w * 1.2f, w * 1.2f, len * 1.1f), Hot, new Color(1f, 0.45f, 0.1f, 0f), 0.07f)?.Hold(0.6f).Follow(mz);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + dir * (0.3f * K), Random.rotation, V(S(p, 2.2f, 12f)), V(S(p, 1.2f, 6f)), Color.white, new Color(1f, 0.6f, 0.15f, 0f), 0.065f)?.Hold(0.55f).Follow(mz);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + dir * (0.6f * K), Random.rotation, V(S(p, 0.9f, 5f)), V(S(p, 1.4f, 7f)), Hot, new Color(1f, 0.5f, 0.1f, 0f), 0.06f)?.Hold(0.5f).Follow(mz);
            if ((shotCount++ & (K < 1f ? 3 : 1)) == 0) Light(p + dir * (1.5f * K), new Color(1f, 0.7f, 0.35f), 4.5f, 16f, 0.06f);
        }

        // 예광탄 (밝은 것 = 두 발마다 · 길고 굵게)
        public static void GatlingTracer(TracerFx.Spec s)
        {
            if (s.K > 0f)   // v154 작은 포탑
            {
                if (s.Bright) TracerFx.Fire(s, 420f, 13f * s.K, 0.3f * s.K, new Color(1f, 0.97f, 0.8f), new Color(1f, 0.45f, 0.1f));
                else TracerFx.Fire(s, 420f, 9f * s.K, 0.2f * s.K, new Color(1f, 0.85f, 0.5f), new Color(0.95f, 0.32f, 0.06f));
                return;
            }
            if (s.Bright) TracerFx.Fire(s, 760f, 15f, 0.32f, new Color(1f, 0.97f, 0.8f), new Color(1f, 0.45f, 0.1f));
            else TracerFx.Fire(s, 760f, 10f, 0.22f, new Color(1f, 0.85f, 0.5f), new Color(0.95f, 0.32f, 0.06f));
        }

        // 탄피 (놋쇠, 돌며 옆으로 튀어 떠감)
        public static void Casing(Vector3 p, Vector3 side, Vector3 up)
        {
            Vector3 v = (side * Random.Range(5f, 9f) + up * Random.Range(1f, 3f) + Random.insideUnitSphere * 1.5f) * Mathf.Lerp(0.25f, 1f, K);
            Vector3 cs = new Vector3(0.16f, 0.16f, 0.4f) * K;
            FxPiece.Spawn(FxKit.Spike, FxKit.AlphaFlat, p, Random.rotation, cs, cs,
                new Color(0.95f, 0.72f, 0.3f, 1f), new Color(0.6f, 0.45f, 0.2f, 0f), Random.Range(0.9f, 1.4f))
                ?.Move(v, 0.6f).Spin(Random.insideUnitSphere * 900f);
        }

        // 탄 착탄 (예광탄이 닿는 순간): 별 섬광(맞은 적을 따라감) + 불티 + 연기 · 적 번쩍 · 사람이 쏜 탄이면 명중 표시 + 화면 맞음 소리
        public static void BulletImpact(TracerFx.Spec s)
        {
            float k0 = K, kp0 = KP;
            if (s.K > 0f) { K = s.K; KP = s.KP; }   // v154 작은 포탑의 탄
            Vector3 p = s.To, back = (s.From - s.To).normalized;
            bool rock = s.Rock;
            Transform follow = s.Target != null ? s.Target.transform : null;
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + back * (0.3f * K), Random.rotation, V(S(p, 2f, 9f)), V(S(p, 0.9f, 4f)), Color.white, rock ? new Color(0.8f, 0.75f, 0.7f, 0f) : new Color(1f, 0.5f, 0.1f, 0f), 0.08f)?.Follow(follow);
            if (!rock) FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + back * (0.3f * K), Random.rotation, V(S(p, 0.9f, 4f)), V(S(p, 1.6f, 6f)), Hot, new Color(1f, 0.35f, 0.05f, 0f), 0.09f)?.Follow(follow);
            int n = FxPiece.Crowded ? 2 : rock || K < 1f ? 3 : Random.Range(3, 6);   // v115 붐비면 불티를 줄임
            for (int i = 0; i < n; i++)
            {
                Vector3 d = FxKit.Cone(back, 70f);
                float w = S(p, 0.14f, 1.5f), l = S(p, 1.6f, 7f);
                FxPiece.Spawn(FxKit.Spike, rock ? FxKit.AlphaFlat : FxKit.AddFlat, p, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w, w, l * 0.6f),
                    rock ? new Color(0.75f, 0.72f, 0.68f, 1f) : new Color(1f, 0.85f, 0.4f), rock ? new Color(0.5f, 0.48f, 0.45f, 0f) : Ember, Random.Range(0.18f, 0.32f))
                    ?.Move(d * Random.Range(28f, 55f) * Mathf.Max(K, l / 1.6f), 3f).Stretch();
            }
            if (!FxPiece.Crowded && (rock || Random.value < 0.3f))
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + back * (0.5f * K), Random.rotation, V(S(p, 0.6f, 4f)), V(S(p, 2.2f, 8f)),
                    rock ? new Color(0.6f, 0.58f, 0.55f, 0.8f) : Smoke, SmokeEnd, Random.Range(0.45f, 0.7f))?.Move((back * 2f + Random.insideUnitSphere) * K, 1.5f).Ease(2.5f);
            if (Random.value < 0.25f * K) Light(p + back * (0.8f * K), new Color(1f, 0.65f, 0.3f), 3f, 12f, 0.07f);
            HitFlash.Ping(s.Target, 0.3f);   // 연사 중엔 1/3 밝기로 계속 (맞고 있는 중)
            if (s.Manned && s.OnTarget)
            {
                MannedTurret.MarkHit(s.Kill, s.Weak);
                Sfx.Play(rock ? "mt.hitrock" : s.Weak ? "mt.hitweak" : "mt.hit.metal", 1f, Random.Range(0.92f, 1.1f));
                if (s.Kill && !rock) Sfx.Play("mt.kill");
            }
            else if (s.OnTarget && Random.value < 0.15f) Sfx.At(rock ? "mt.hitrock" : "mt.hit.metal", p, s.K > 0f ? 0.35f : 0.5f, Random.Range(0.9f, 1.1f) * (s.K > 0f ? 1.15f : 1f));   // AI 사수: 가끔 그 자리 소리
            K = k0; KP = kp0;
        }

        // ── 미사일 ──
        // 발사: 발사관 앞 끝 별 섬광·짧은 화염 + 관 뒤 끝으로 뿜는 후폭풍 화염·연기 + 불티 + 빛
        //  v112 mz = 미사일 칸 (미사일 가운데 · 발사관 속) → 앞 끝 = 앞으로 1.25 · 뒤 끝 = 뒤로 1.6 (모델 단위 · 크기 반영)
        public static void MissileLaunch(Transform mz, Vector3 dir)
        {
            if (mz == null) return;
            Vector3 p = mz.TransformPoint(new Vector3(0f, 0f, 1.25f * K)), rear = mz.TransformPoint(new Vector3(0f, 0f, -1.6f * (K < 1f ? K * 1.6f : 1f)));
            Vector3 back = (rear - p).sqrMagnitude > 1e-4f ? (rear - p).normalized : -dir;
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(S(p, 3f, 10f)), V(S(p, 1.4f, 5f)), Color.white, new Color(1f, 0.5f, 0.15f, 0f), 0.09f)?.Follow(mz);
            float fw = S(p, 0.9f, 4f), fl = S(p, 2f, 8f);
            FxPiece.Spawn(FxKit.Petals, FxKit.AddFlat, p, Quaternion.LookRotation(dir), new Vector3(fw, fw, fl), new Vector3(fw * 1.3f, fw * 1.3f, fl * 1.2f), Hot, new Color(1f, 0.45f, 0.1f, 0f), 0.07f);
            float w = S(rear, 1.5f, 6f), l = S(rear, 3.5f, 14f);
            FxPiece.Spawn(FxKit.Petals, FxKit.AddFlat, rear, Quaternion.LookRotation(back), new Vector3(w, w, l), new Vector3(w * 1.4f, w * 1.4f, l * 1.4f), Hot, new Color(1f, 0.4f, 0.1f, 0f), 0.1f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 v = (back * Random.Range(6f, 12f) + Random.insideUnitSphere * 3f) * K;
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, rear + back * ((0.4f + i * 0.6f) * K), Random.rotation, V(S(p, 1.2f, 5f)), V(S(p, Random.Range(4f, 5.5f), 14f)),
                    new Color(0.82f, 0.8f, 0.78f, 0.85f), new Color(0.6f, 0.59f, 0.58f, 0f), Random.Range(1.1f, 1.6f))?.Move(v, 1.8f).Ease(3f).Spin(Random.insideUnitSphere * 60f);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = FxKit.Cone(back, 40f);
                float sw = S(rear, 0.18f, 1.5f), sl = S(rear, 2f, 7f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, rear, Quaternion.LookRotation(d), new Vector3(sw, sw, sl), new Vector3(sw, sw, sl * 0.5f), new Color(1f, 0.85f, 0.45f), Ember, 0.25f)?.Move(d * Random.Range(20f, 40f) * K, 3f).Stretch();
            }
            Light(p, new Color(1f, 0.7f, 0.35f), 5f, 20f, 0.12f);
        }

        // 날아가는 미사일 분사 불꽃 (매 프레임, 짧게 · 3D 별)
        public static void MissileFlame(Vector3 p, float k)
        {
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(S(p, 1.3f * k, 5f)), V(S(p, 0.6f * k, 3f)), Hot, new Color(1f, 0.45f, 0.1f, 0f), 0.06f);
        }

        // 미사일 연기 꼬리 한 뭉치 (지나간 거리마다, 오래 남음 · 각진 덩어리가 점점이 사라짐)
        public static void MissileSmoke(Vector3 p, Vector3 back, float k)
        {
            FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + back * (0.6f * K), Random.rotation, V(S(p, 0.7f * k, 3f)), V(S(p, Random.Range(2f, 2.7f) * k, 7f)),
                new Color(0.85f, 0.83f, 0.8f, 0.7f), new Color(0.6f, 0.59f, 0.58f, 0f), Random.Range(0.9f, 1.3f))?.Move((back * 2f + Random.insideUnitSphere * 0.8f) * K, 1.2f).Ease(2.5f).Spin(Random.insideUnitSphere * 50f);
        }

        // ── 폭발 (미사일·로켓 착탄 · 3D 도트): 흰 심 → 각진 불덩이(노랑 → 주황 → 검붉게) + 충격파 고리 + 불티 + 검은 연기 + 파편 + 빛 · target이 있으면 번쩍 ──
        public static void Explosion(Vector3 p, float r, float loud = 1f, Debris target = null)
        {
            r = Mathf.Max(r, 14f * KP * FxKit.Px(p));   // 멀어도 점 14개 이상
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, V(r * 0.4f), V(r * 1.4f), Color.white, new Color(1f, 0.8f, 0.35f, 0f), 0.14f)?.Ease(3f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(r * 2.2f), V(r * 1.2f), Color.white, new Color(1f, 0.6f, 0.2f, 0f), 0.1f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 o = Random.insideUnitSphere * r * 0.35f;
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + o, Random.rotation, V(r * 0.5f), V(r * Random.Range(1.4f, 1.9f)),
                    new Color(1f, 0.88f, 0.5f), new Color(0.35f, 0.06f, 0.02f, 0f), Random.Range(0.45f, 0.65f))?.Mid(new Color(1f, 0.45f, 0.1f, 0.9f), 0.35f).Move(o * 1.5f, 2f).Ease(2.5f).Spin(Random.insideUnitSphere * 90f);
            }
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.identity, V(r * 0.6f), V(r * 3.2f), new Color(1f, 0.9f, 0.65f, 1f), new Color(1f, 0.5f, 0.2f, 0f), 0.28f)?.Face(Random.Range(0f, 360f)).Ease(2f);
            bool crowd = FxPiece.Crowded;   // v115 붐비면 불티·연기·파편을 줄임 (불덩이·섬광·고리는 그대로)
            int sparks = crowd ? 4 : Mathf.Clamp(Mathf.RoundToInt(10f * loud), 6, 18);
            for (int i = 0; i < sparks; i++)
            {
                Vector3 d = Random.onUnitSphere;
                float w = Mathf.Max(r * 0.07f, 1.5f * FxKit.Px(p)), l = r * 0.7f;
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w * 0.6f, w * 0.6f, l * 0.5f),
                    new Color(1f, 0.88f, 0.45f), Ember, Random.Range(0.35f, 0.7f))?.Move(d * Random.Range(7f, 16f) * r, 2.5f).Stretch();
            }
            int smoke = crowd ? 1 : Mathf.Clamp(Mathf.RoundToInt(4f * loud), 3, 6);
            for (int i = 0; i < smoke; i++)
            {
                Vector3 o = Random.insideUnitSphere * r * 0.5f;
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + o, Random.rotation, V(r * 0.6f), V(r * Random.Range(2f, 2.7f)),
                    Smoke, SmokeEnd, Random.Range(1.5f, 2.3f))?.Move(o * 0.8f + Random.insideUnitSphere * 2f * K, 0.8f).Ease(3f).Delay(0.08f).Spin(Random.insideUnitSphere * 40f);
            }
            for (int i = 0, chunks = crowd ? 1 : 4; i < chunks; i++)
            {
                float cs = Mathf.Max(r * 0.12f, 2f * FxKit.Px(p));
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaFlat, p, Random.rotation, V(cs), V(cs * 0.8f),
                    new Color(0.22f, 0.21f, 0.21f, 1f), new Color(0.22f, 0.21f, 0.21f, 0f), Random.Range(0.8f, 1.3f))?.Move(Random.onUnitSphere * Random.Range(10f, 22f) * K, 0.5f).Spin(Random.insideUnitSphere * 400f);
            }
            Light(p, new Color(1f, 0.62f, 0.28f), 7f * loud, Mathf.Max(18f, r * 8f / Mathf.Max(K, 0.35f)), 0.35f);
            HitFlash.Ping(target, 0.8f);
        }

        // ── 레일건 ──
        // 충전 (매 프레임): 총구로 빨려 드는 빛 조각 + 커지는 별 섬광 + 가끔 방전
        public static void RailCharge(Transform muzzle, float c01, Color col)
        {
            if (muzzle == null) return;
            Vector3 p = muzzle.position, f = muzzle.forward;
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + f * 0.5f, Random.rotation, V(S(p, 0.8f + c01 * 3.5f, 4f + c01 * 8f)), V(S(p, 0.6f + c01 * 2.5f, 3f)),
                Color.Lerp(col, Color.white, c01 * 0.6f), new Color(col.r, col.g, col.b, 0f), 0.05f)?.Follow(muzzle);
            int n = c01 > 0.6f ? 3 : 2;
            for (int i = 0; i < n; i++)
            {
                Vector3 s = p + (Random.onUnitSphere * Random.Range(4f, 7f) - f * 2f);
                Vector3 v = (p - s) / 0.22f;
                float w = S(s, 0.12f, 1.5f), l = S(s, 1.4f, 6f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, s, Quaternion.LookRotation(v), new Vector3(w, w, l), new Vector3(w, w, l * 0.5f),
                    new Color(col.r, col.g, col.b, 0.3f), Color.white, 0.22f)?.Move(v, 0f).Stretch();
            }
            if (Random.value < 0.05f + c01 * 0.25f)
            {
                Vector3 a = p - f * Random.Range(1f, 6f) + Random.insideUnitSphere * 1.2f;
                GrayboxFx.Zap(a, a + Random.insideUnitSphere * 2.5f, Color.Lerp(col, Color.white, 0.5f), Mathf.Max(0.12f, 2f * FxKit.Px(a)), 0.06f);
            }
        }

        public struct RailHit { public Vector3 Pos; public float Size; public bool Kill; public Debris Target; public float Dmg; }

        // 발사: 빛줄기(흰 심 → 청록, 굵게 → 가늘게, 점점이 흩어짐) + 바깥 빛 + 총구 별 섬광·고리·불티 + 길 따라 충격파 고리 + 이온 자국
        //  hits = 관통한 자리 (표면) → 맞은 적마다 큰 섬광(따라감)·고리·뚫고 나가는 파편 + 하얗게 번쩍
        public static void RailShot(Vector3 from, Vector3 to, float scale, Color col, List<RailHit> hits)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.5f) return;
            d /= len;
            Camera c = FxKit.Cam;
            Vector3 near = c != null ? ClosestOnSeg(c.transform.position, from, to) : from;
            float px = FxKit.Px(near);
            BeamLine.Play(from, to, Mathf.Max(1.4f * scale, 5f * KP * px), Color.white, new Color(col.r, col.g, col.b, 0f), 0.45f);
            BeamLine.Play(from, to, Mathf.Max(4.5f * scale, 12f * KP * px), new Color(col.r, col.g, col.b, 0.5f), new Color(col.r * 0.5f, col.g * 0.5f, col.b, 0f), 0.32f);
            BeamLine.Play(from, to, Mathf.Max(0.3f * scale, (K < 1f ? 1.2f : 2f) * px), new Color(col.r, col.g, col.b, 0.9f), new Color(col.r, col.g, col.b, 0f), 1.3f, 0.9f * scale, Mathf.Clamp(Mathf.RoundToInt(len / 9f), 6, 60));
            // 총구
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, from + d * (1.5f * K), Random.rotation, V(RS(from, 9f * scale, 22f)), V(RS(from, 4f * scale, 8f)), Color.white, new Color(col.r, col.g, col.b, 0f), 0.16f);
            float pw = RS(from, 2.5f * scale, 8f), pl = RS(from, 8f * scale, 24f);
            FxPiece.Spawn(FxKit.Petals, FxKit.AddFlat, from, Quaternion.LookRotation(d), new Vector3(pw, pw, pl), new Vector3(pw * 1.4f, pw * 1.4f, pl * 1.5f), Color.white, new Color(col.r, col.g, col.b, 0f), 0.12f);
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, from + d * 2f * scale, Quaternion.LookRotation(d), V(RS(from, 1.5f * scale, 6f)), V(RS(from, 15f * scale, 40f)), Color.white, new Color(col.r, col.g, col.b, 0f), 0.38f)?.Ease(2.5f);
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, from + d * 5f * scale, Quaternion.LookRotation(d), V(RS(from, 1f * scale, 4f)), V(RS(from, 8f * scale, 24f)), Color.white, new Color(col.r, col.g, col.b, 0f), 0.3f)?.Ease(2f).Delay(0.05f);
            for (int i = 0, sp = K < 1f ? 7 : 16; i < sp; i++)
            {
                Vector3 sd = FxKit.Cone(d, 25f);
                float w = RS(from, 0.22f * scale, 1.5f), l = RS(from, 3f * scale, 9f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, from, Quaternion.LookRotation(sd), new Vector3(w, w, l), new Vector3(w * 0.6f, w * 0.6f, l * 0.5f),
                    Color.white, new Color(col.r, col.g, col.b, 0f), Random.Range(0.25f, 0.5f))?.Move(sd * Random.Range(40f, 110f) * K, 3f).Stretch();
            }
            Light(from + d * (3f * K), Color.Lerp(col, Color.white, 0.4f), K < 1f ? 6f : 10f * scale, 70f, 0.32f);
            // 길 따라 충격파 고리 (앞쪽일수록 조금 늦게 퍼짐)
            // v115 총구 빛덩이 (꽉 찬 채 잠깐) + 빛줄기를 따라 빛 구슬 — 1인칭처럼 빛줄기를 거의 정면으로 보면 선이 점으로 줄어 안 보였음
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, from + d * 1.5f * scale, Random.rotation, V(RS(from, 3.5f * scale, 14f)), V(RS(from, 1.5f * scale, 6f)), Color.white, new Color(col.r, col.g, col.b, 0f), 0.2f)?.Hold(0.5f);
            int beads = Mathf.Clamp(Mathf.FloorToInt(len / 14f), 4, 40);
            for (int i = 0; i < beads; i++)
            {
                float at = (i + 0.5f) * len / beads;
                Vector3 bp = from + d * at;
                float bs = RS(bp, 1.6f * scale, 6f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, bp, Random.rotation, V(bs), V(bs * 0.3f), Color.white, new Color(col.r, col.g, col.b, 0f), 0.3f)?.Hold(0.35f).Delay(at / 4000f);
            }
            int rings = Mathf.Clamp(Mathf.FloorToInt(len / 32f), 1, 14);
            for (int i = 1; i <= rings; i++)
            {
                float at = i * len / (rings + 1);
                Vector3 rp = from + d * at;
                FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, rp, Quaternion.LookRotation(d), V(RS(rp, 1.2f * scale, 4f)), V(RS(rp, 5f * scale, 14f)),
                    new Color(col.r, col.g, col.b, 0.9f), new Color(col.r, col.g, col.b, 0f), 0.32f)?.Ease(2f).Delay(at / 3000f);
            }
            if (hits == null) return;
            foreach (RailHit h in hits) RailImpact(h, d, scale, col);
        }

        // 관통한 자리 하나: 큰 별 섬광 + 각진 빛덩이 (맞은 적을 따라감) + 수직 고리 + 처치면 주황 고리 + 뚫고 나가는 파편 + 빛 + 하얗게 번쩍
        private static void RailImpact(RailHit h, Vector3 d, float scale, Color col)
        {
            Vector3 p = h.Pos;
            Transform follow = h.Target != null ? h.Target.transform : null;
            float s = Mathf.Max(Mathf.Clamp(1.5f + h.Size * 0.35f, 2f, 9f) * scale * (K < 1f ? 1.3f : 0.5f), 5f * KP * FxKit.Px(p));
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(s * 5f), V(s * 2f), Color.white, new Color(col.r, col.g, col.b, 0f), 0.22f)?.Follow(follow);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, V(s * 0.6f), V(s * 2.6f), Color.white, new Color(col.r, col.g, col.b, 0f), 0.3f)?.Ease(3f).Follow(follow);
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.LookRotation(d), V(s * 0.8f), V(s * 4.5f), Color.white, new Color(col.r, col.g, col.b, 0f), 0.35f)?.Ease(2.5f);
            if (h.Kill) FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.identity, V(s), V(s * 6f), new Color(1f, 0.85f, 0.5f), new Color(1f, 0.4f, 0.1f, 0f), 0.45f)?.Face().Ease(2f);
            for (int i = 0, sp = K < 1f ? 6 : 12; i < sp; i++)
            {
                Vector3 sd = FxKit.Cone(i * 4 < sp * 3 ? d : -d, i * 4 < sp * 3 ? 35f : 50f);   // 대부분 뚫고 나가는 쪽
                float w = Mathf.Max(s * 0.1f, 1.5f * FxKit.Px(p)), l = s * 1.2f;
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p, Quaternion.LookRotation(sd), new Vector3(w, w, l), new Vector3(w * 0.6f, w * 0.6f, l * 0.5f),
                    new Color(0.9f, 1f, 1f), new Color(col.r, col.g, col.b, 0f), Random.Range(0.3f, 0.55f))?.Move(sd * Random.Range(12f, 30f) * s, 3f).Stretch();
            }
            for (int i = 0; i < 3; i++)
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaFlat, p, Random.rotation, V(s * 0.25f), V(s * 0.2f), new Color(0.25f, 0.26f, 0.28f, 1f), new Color(0.25f, 0.26f, 0.28f, 0f), Random.Range(0.7f, 1.1f))
                    ?.Move(FxKit.Cone(d, 40f) * Random.Range(15f, 30f) * K, 0.8f).Spin(Random.insideUnitSphere * 500f);
            Light(p, Color.Lerp(col, Color.white, 0.5f), 7f, Mathf.Max(20f, s * 8f), 0.28f);
            HitFlash.Ping(h.Target, 1f);
        }

        // 쏜 뒤 포신 열 배출 (흰 김, 옆으로 · 각진 덩어리)
        public static void Vent(Vector3 p, Vector3 side, Vector3 fwd, float k)
        {
            for (int s = -1; s <= 1; s += 2)
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + side * (s * 0.8f * K), Random.rotation, V(S(p, 0.5f * k, 3f)), V(S(p, 2.2f * k, 7f)),
                    new Color(0.88f, 0.96f, 1f, 0.7f), new Color(0.8f, 0.9f, 1f, 0f), Random.Range(0.6f, 0.9f))?.Move((side * s * Random.Range(4f, 7f) + fwd * Random.Range(-1f, 1f)) * K, 2f).Ease(2.5f);
        }

        private static Vector3 ClosestOnSeg(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return a + ab * t;
        }
    }
}
