using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace ProjectN
{
    // v077 사진 없이 만든 우주 배경 (v075~076 사진 큐브는 너무 가득 차 정신없고 메모리도 많이 먹어서 되돌림)
    //  - 은하수: 하늘을 비스듬히 가로지르는 뿌연 띠 (가운데 쪽이 넓고 따뜻한 색 · 구름 무늬 · 가운데 어두운 먼지 줄)
    //    큐브 6면 × 256² 텍스처를 게임 시작 때 다른 스레드에서 계산 (메모리 ≈ 2MB · 끝나면 서서히 나타남) · 더하기 섞기
    //  - 해: 30AU라 아주 밝은 별처럼 · 작은 핵 + 빛 번짐 + 십자 빛줄기 (실제 햇빛 방향)
    //  - 눈에 띄는 밝은 별 몇십 개: 색(청백·흰·노랑·주황·빨강) · 크기 제각각 · 가장 밝은 몇 개는 십자 빛줄기
    //    (작은 점 별 1500개는 StarField · 절반 가까이 은하수 띠에 몰림)
    //  - 별·해는 화면 픽셀 기준 크기 (어느 해상도·화각에서도 같은 느낌) · 모두 카메라를 따라다님
    //  - F7 = 은하수 진하기 (보통 · 은은하게 · 희미하게 · 끄기, 기억함)
    [DefaultExecutionOrder(200)]   // 카메라(OrbitCamera·컷씬)가 자리 잡은 뒤 따라감
    public class SkyDome : MonoBehaviour
    {
        public static SkyDome Inst { get; private set; }
        // 은하수 띠의 축(띠는 이 축에 수직인 큰 원 · 머리 위 근처를 비스듬히 지남) · 은하 중심 쪽(띠가 넓고 밝음)
        public static readonly Vector3 BandNormal = new Vector3(0.72f, 0.2f, -0.66f).normalized;
        public static readonly Vector3 CoreToward = new Vector3(-0.5f, 0.6f, 0.4f);
        public const int Res = 256;
        public const float Box = 1000f, Dist = 4500f, HazePeak = 0.13f;
        public static readonly float[] Levels = { 1f, 0.6f, 0.3f, 0f };
        public static readonly string[] LevelNames = { "보통", "은은하게", "희미하게", "끄기" };
        private const string PrefKey = "SkyHaze";

        private static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] FaceR = { Vector3.back, Vector3.forward, Vector3.right, Vector3.right, Vector3.right, Vector3.left };
        private static readonly Vector3[] FaceU = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };

        private Task<Color32[][]> job;
        private Material[] hazeMats;
        private Texture2D[] hazeTex;
        private GameObject hazeGo;
        private float hazeFade;
        private int level;

        // 밝은 별·해 (픽셀 크기 → 화각·해상도가 바뀌면 다시 계산)
        private Mesh starMesh;
        private Vector3[] sDir, sVerts;
        private float[] sPx;
        private Camera cam;
        private PixelRender pixel;
        private float lastAngle = -1f;

        public static SkyDome Build(Transform parent, Vector3 sunDir)
        {
            var go = new GameObject("SkyDome");
            go.transform.SetParent(parent, false);
            var d = go.AddComponent<SkyDome>();
            Inst = d;
            d.level = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, Levels.Length - 1);
            d.BuildHaze();
            d.BuildStars(sunDir.normalized);
            return d;
        }

        public void Init(Camera c, PixelRender p) { cam = c; pixel = p; }

        void OnDestroy() { if (Inst == this) Inst = null; }

        // ── 은하수 (상자 · 깊이 안 씀 · 맨 먼저 그림 → 크기와 상관없이 늘 맨 뒤) ──
        private void BuildHaze()
        {
            hazeGo = new GameObject("MilkyWay");
            hazeGo.transform.SetParent(transform, false);
            hazeGo.transform.localScale = Vector3.one * Box;
            var mesh = new Mesh { name = "SkyBox" };
            var v = new Vector3[24];
            var uv = new Vector2[24];
            mesh.subMeshCount = 6;
            for (int f = 0; f < 6; f++)
                for (int k = 0; k < 4; k++)
                {
                    float a = k == 1 || k == 2 ? 1f : -1f, b = k >= 2 ? 1f : -1f;
                    v[f * 4 + k] = (FaceN[f] + FaceR[f] * a + FaceU[f] * b) * 0.5f;
                    uv[f * 4 + k] = new Vector2((a + 1f) * 0.5f, (b + 1f) * 0.5f);
                }
            mesh.vertices = v;
            mesh.uv = uv;
            for (int f = 0; f < 6; f++) mesh.SetTriangles(new[] { f * 4, f * 4 + 1, f * 4 + 2, f * 4, f * 4 + 2, f * 4 + 3 }, f);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            hazeGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = hazeGo.AddComponent<MeshRenderer>();
            hazeMats = new Material[6];
            for (int f = 0; f < 6; f++)
            {
                Material m = GB.Additive(Texture2D.blackTexture, Color.black);
                m.name = "MilkyWay_" + f;
                m.SetFloat("_Cull", 0f);
                m.renderQueue = 1000;   // 해왕성·트리톤(불투명)보다 먼저 → 그 뒤는 덮임
                hazeMats[f] = m;
            }
            mr.sharedMaterials = hazeMats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            hazeGo.SetActive(false);
            Vector3 n = BandNormal, c = Vector3.ProjectOnPlane(CoreToward, BandNormal).normalized;
            job = Task.Run(() => MakeHaze(n, c));
        }

        private void FinishHaze()
        {
            Color32[][] px = null;
            try { px = job.Result; } catch (System.Exception e) { Debug.LogWarning("은하수 계산 실패: " + e.Message); }
            job = null;
            if (px == null) return;
            hazeTex = new Texture2D[6];
            for (int f = 0; f < 6; f++)
            {
                var t = new Texture2D(Res, Res, TextureFormat.RGBA32, true) { name = "MilkyWay_" + f, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                t.SetPixels32(px[f]);
                t.Apply(true, true);   // 밉맵 만들고 CPU 사본은 버림
                hazeTex[f] = t;
                hazeMats[f].SetTexture("_BaseMap", t);
            }
            hazeGo.SetActive(true);
            hazeFade = 0f;
        }

        private void ApplyLevel()
        {
            float k = Levels[level] * Mathf.SmoothStep(0f, 1f, hazeFade);
            foreach (Material m in hazeMats) m.SetColor("_BaseColor", new Color(k, k, k, 1f));
            if (hazeGo != null && hazeTex != null) hazeGo.SetActive(Levels[level] > 0f);
        }

        // 다른 스레드에서: 유니티 API·UnityEngine.Random 안 씀
        private static Color32[][] MakeHaze(Vector3 n, Vector3 core)
        {
            Vector3 core2 = Vector3.Cross(n, core);
            Vector3 neb1 = new Vector3(-0.8f, 0.35f, -0.3f).normalized, neb2 = new Vector3(0.1f, 0.5f, 0.85f).normalized;   // 띠 밖 옅은 성운 두 군데
            var o1 = new Vector3(17.3f, 3.1f, 9.7f);
            var o2 = new Vector3(-5.2f, 11.8f, 2.4f);
            var o3 = new Vector3(8.8f, -7.7f, 13.1f);
            var res = new Color32[6][];
            for (int f = 0; f < 6; f++)
            {
                var px = new Color32[Res * Res];
                for (int y = 0; y < Res; y++)
                {
                    float b = (y + 0.5f) / Res * 2f - 1f;
                    for (int x = 0; x < Res; x++)
                    {
                        float a = (x + 0.5f) / Res * 2f - 1f;
                        Vector3 d = (FaceN[f] + FaceR[f] * a + FaceU[f] * b).normalized;
                        float r = 0f, g = 0f, bl = 0f;
                        // 띠
                        float s = Vector3.Dot(d, n);
                        float lat = Mathf.Asin(Mathf.Clamp(s, -1f, 1f));
                        Vector3 p = d - n * s;
                        float lon = Mathf.Atan2(Vector3.Dot(p, core2), Vector3.Dot(p, core));
                        float bulge = Mathf.Exp(-lon * lon / (2f * 0.5f * 0.5f));
                        float width = 0.12f + 0.17f * bulge;
                        if (Mathf.Abs(lat) < width * 3.2f + 0.1f)
                        {
                            float wob = 0.07f * (Fbm(d * 2.2f + o1, 3) - 0.5f);
                            float xq = (lat - wob) / width;
                            float band = Mathf.Exp(-xq * xq);
                            float cloud = Fbm(d * 5f + o2, 5), fine = Fbm(d * 15f + o3, 3);
                            float dens = band * Mathf.Max(0f, 0.55f + 1.1f * (cloud - 0.5f) + 0.5f * (fine - 0.5f)) * (0.6f + 0.6f * bulge);
                            // 가운데 어두운 먼지 줄 (끊기며 흔들림) · 군데군데 어두운 덩어리
                            float lx = (lat - wob - 0.05f * (Fbm(d * 7f + o3, 3) - 0.5f)) / (width * 0.24f);
                            float lane = Mathf.Exp(-lx * lx) * Smooth(0.38f, 0.62f, Fbm(d * 6f + o1, 3));
                            dens *= 1f - 0.75f * lane;
                            dens *= 1f - 0.5f * Smooth(0.56f, 0.8f, Fbm(d * 9f + o2, 3));
                            float warm = Mathf.Clamp01(0.15f + 0.75f * bulge);
                            r += dens * Mathf.Lerp(0.6f, 1f, warm);
                            g += dens * Mathf.Lerp(0.7f, 0.85f, warm);
                            bl += dens * Mathf.Lerp(1f, 0.66f, warm);
                        }
                        // 띠 밖 옅은 성운 (보랏빛 · 붉은빛)
                        float c1 = Vector3.Dot(d, neb1), c2 = Vector3.Dot(d, neb2);
                        if (c1 > 0.85f)
                        {
                            float w = Smooth(0.85f, 1f, c1) * Fbm(d * 6f + o1, 4);
                            r += w * 0.22f; g += w * 0.12f; bl += w * 0.32f;
                        }
                        if (c2 > 0.88f)
                        {
                            float w = Smooth(0.88f, 1f, c2) * Fbm(d * 7f + o3, 4);
                            r += w * 0.3f; g += w * 0.1f; bl += w * 0.12f;
                        }
                        float k = HazePeak * 255f;
                        float dn = Hash(x, y, f) - 0.5f;   // 계단(띠 줄무늬) 안 보이게 흐트러뜨림
                        px[y * Res + x] = new Color32(Q(r * k + dn), Q(g * k + dn), Q(bl * k + dn), 255);
                    }
                }
                res[f] = px;
            }
            return res;
        }

        private static byte Q(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
        private static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1103515245u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        private static float Noise(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Hash(x, y, z), Hash(x + 1, y, z), fx), b = Mathf.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx);
            float c = Mathf.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), e = Mathf.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, e, fy), fz);
        }

        private static float Fbm(Vector3 p, int oct)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += amp * Noise(p);
                norm += amp;
                p = p * 2.03f + new Vector3(1.7f, 9.2f, 3.3f);
                amp *= 0.5f;
            }
            return sum / norm;
        }

        // ── 밝은 별 · 해 (더하기 섞기 · 깊이 검사 → 해왕성·트리톤 뒤는 가려짐) ──
        private struct Star { public Vector3 Dir; public float Px; public int Mat; }

        private void BuildStars(Vector3 sunDir)
        {
            Texture2D glow = Glow(32, 1.1f, 2.6f, 0.28f, 0f), spike = Glow(64, 1.3f, 3.5f, 0.3f, 0.45f), sun = Glow(128, 3.2f, 9f, 0.35f, 0.5f);
            // 색: 청백 · 흰 · 노랑 · 주황 · 빨강 (밝은 별) / 청백 · 노랑 (빛줄기 별) / 해
            Color[] tint =
            {
                new Color(0.72f, 0.82f, 1f), new Color(0.95f, 0.95f, 0.95f), new Color(1f, 0.9f, 0.68f), new Color(1f, 0.72f, 0.48f), new Color(1f, 0.5f, 0.42f),
                new Color(0.8f, 0.88f, 1f), new Color(1f, 0.92f, 0.75f), new Color(1f, 0.96f, 0.88f),
            };
            Texture2D[] tex = { glow, glow, glow, glow, glow, spike, spike, sun };
            var mats = new Material[tint.Length];
            for (int i = 0; i < mats.Length; i++) { mats[i] = GB.Additive(tex[i], tint[i]); mats[i].SetFloat("_Cull", 0f); }

            var list = new List<Star>();
            float[] classW = { 0.3f, 0.22f, 0.24f, 0.17f, 0.07f };
            for (int i = 0; i < 70; i++)
            {
                float r = Random.value, acc = 0f;
                int c = 0;
                for (; c < classW.Length - 1; c++) { acc += classW[c]; if (r < acc) break; }
                list.Add(new Star { Dir = StarDir(Random.value < 0.5f), Px = Random.Range(5f, 11f), Mat = c });
            }
            for (int i = 0; i < 7; i++) list.Add(new Star { Dir = StarDir(Random.value < 0.4f), Px = Random.Range(16f, 26f), Mat = Random.value < 0.6f ? 5 : 6 });
            list.Add(new Star { Dir = sunDir, Px = 110f, Mat = 7 });

            int nStar = list.Count;
            sDir = new Vector3[nStar];
            sPx = new float[nStar];
            sVerts = new Vector3[nStar * 4];
            var uv = new Vector2[nStar * 4];
            var tris = new List<int>[mats.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>();
            for (int i = 0; i < nStar; i++)
            {
                sDir[i] = list[i].Dir;
                sPx[i] = list[i].Px;
                uv[i * 4] = new Vector2(0f, 0f); uv[i * 4 + 1] = new Vector2(1f, 0f); uv[i * 4 + 2] = new Vector2(1f, 1f); uv[i * 4 + 3] = new Vector2(0f, 1f);
                List<int> t = tris[list[i].Mat];
                t.Add(i * 4); t.Add(i * 4 + 1); t.Add(i * 4 + 2); t.Add(i * 4); t.Add(i * 4 + 2); t.Add(i * 4 + 3);
            }
            starMesh = new Mesh { name = "BrightStars" };
            Place(0.003f);
            starMesh.uv = uv;
            starMesh.subMeshCount = mats.Length;
            for (int i = 0; i < mats.Length; i++) starMesh.SetTriangles(tris[i], i);
            starMesh.bounds = new Bounds(Vector3.zero, Vector3.one * Dist * 2.2f);
            var go = new GameObject("BrightStars");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = starMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // 은하수 띠 안(위도 정규분포) 또는 온 하늘
        public static Vector3 StarDir(bool inBand)
        {
            if (!inBand) return Random.onUnitSphere;
            Vector3 e1 = Vector3.ProjectOnPlane(CoreToward, BandNormal).normalized, e2 = Vector3.Cross(BandNormal, e1);
            float th = Random.value < 0.35f ? Gauss() * 0.6f : Random.Range(-Mathf.PI, Mathf.PI);   // 은하 중심 쪽에 조금 더
            float lat = Gauss() * 0.15f;
            Vector3 u = e1 * Mathf.Cos(th) + e2 * Mathf.Sin(th);
            return (u * Mathf.Cos(lat) + BandNormal * Mathf.Sin(lat)).normalized;
        }

        private static float Gauss()
        {
            float u1 = Mathf.Max(1e-6f, Random.value), u2 = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
        }

        // 빛나는 점: 핵(가우스) + 번짐 + 십자 빛줄기 (가장자리는 0으로) · 검정 = 안 보임 (더하기 섞기)
        private static Texture2D Glow(int size, float coreSigma, float haloLen, float halo, float spikes)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "StarGlow" + size, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float v = Mathf.Exp(-r * r / (2f * coreSigma * coreSigma)) + halo * Mathf.Exp(-r / haloLen);
                    if (spikes > 0f)
                    {
                        float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
                        v += spikes * (Mathf.Exp(-ay * ay / 0.8f) * Mathf.Exp(-ax / (size * 0.16f)) + Mathf.Exp(-ax * ax / 0.8f) * Mathf.Exp(-ay / (size * 0.16f)));
                    }
                    v *= Smooth(1f, 0.72f, r / c);   // 네모난 가장자리 안 보이게
                    byte b = Q(Mathf.Min(1f, v) * 255f);
                    px[y * size + x] = new Color32(b, b, b, b);
                }
            t.SetPixels32(px);
            t.Apply(true, true);   // 밉맵: 작게 그려질 때 반짝이지 않게
            return t;
        }

        private void Place(float pixelAngle)
        {
            for (int i = 0; i < sDir.Length; i++)
            {
                Vector3 dir = sDir[i], c = dir * Dist;
                Vector3 right = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 up = Vector3.Cross(right, dir);
                float s = sPx[i] * pixelAngle * Dist * 0.5f;
                sVerts[i * 4 + 0] = c + (-right - up) * s;
                sVerts[i * 4 + 1] = c + (right - up) * s;
                sVerts[i * 4 + 2] = c + (right + up) * s;
                sVerts[i * 4 + 3] = c + (-right + up) * s;
            }
            starMesh.vertices = sVerts;
        }

        void LateUpdate()
        {
            Camera c = Camera.main;
            if (c != null) transform.position = c.transform.position + PixelRender.BackOffset;   // 늘 카메라 한가운데 (시차 없음)
            if (job != null && job.IsCompleted) FinishHaze();
            if (hazeTex != null && hazeFade < 1f) { hazeFade = Mathf.Min(1f, hazeFade + Time.unscaledDeltaTime / 1.5f); ApplyLevel(); }
            if (GB.Pressed(UnityEngine.InputSystem.Key.F7))
            {
                level = (level + 1) % Levels.Length;
                PlayerPrefs.SetInt(PrefKey, level);
                ApplyLevel();
                Alerts.Push("은하수: " + LevelNames[level], new Color(0.7f, 0.85f, 1f));
            }
            Camera pc = cam != null ? cam : c;
            if (pc == null) return;
            float h = pixel != null ? pixel.BackdropPixelHeight : Screen.height;
            float ang = pc.fieldOfView * Mathf.Deg2Rad / Mathf.Max(1f, h);   // 화면 1픽셀이 보는 각도
            if (lastAngle > 0f && Mathf.Abs(ang - lastAngle) < lastAngle * 0.02f) return;
            lastAngle = ang;
            Place(ang);
        }
    }
}
