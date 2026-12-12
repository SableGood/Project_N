using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // 그레이박스 공용 도구: 재질·도형 만들기, 입력 읽기
    //  - 이 프로젝트는 Input System 전용(Active Input Handling = Input System Package) → UnityEngine.Input 쓰면 예외
    //  - URP 셰이더 이름: "Universal Render Pipeline/Lit" · "/Unlit", 색은 _BaseColor
    public static class GB
    {
        // 그레이박스 임시 레이어 (사용자 레이어를 아직 안 만듦)
        public const int StationLayer = 0;   // Default
        public const int DebrisLayer = 1;    // TransparentFX
        public const int PlayerLayer = 2;    // Ignore Raycast → 카메라·조준 레이에 안 걸림, 충돌은 함
        public const int BackdropLayer = 4;  // Water → 해왕성·트리톤·별 (배경 카메라가 따로 그림)
        public const int WireLayer = 31;     // 전술 뷰 정거장 실루엣 복제 (StationWire 카메라만 그림)
        public const int IconLayer = 30;     // 테크 트리 아이콘 찍는 자리 (TechIcons 카메라만 그림)
        public const int StationMask = 1 << StationLayer;
        public const int ShootMask = (1 << StationLayer) | (1 << DebrisLayer);

        private static Shader lit, unlit;
        private static Material particle, particleAlpha;
        private static readonly Dictionary<int, Mesh> spheres = new Dictionary<int, Mesh>();
        private static readonly Dictionary<Color, Material> unlitCache = new Dictionary<Color, Material>();
        private static readonly Dictionary<PrimitiveType, Mesh> meshCache = new Dictionary<PrimitiveType, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { unlitCache.Clear(); meshCache.Clear(); spheres.Clear(); }

        // 촘촘한 UV 구 (지름 1, 기본 구는 커지면 각져 보임). 경도 seg칸 × 위도 seg/2칸, UV는 등장방형(가로 경도·세로 위도)
        public static Mesh UvSphere(int seg)
        {
            if (spheres.TryGetValue(seg, out Mesh cached) && cached != null) return cached;
            int lon = seg, lat = seg / 2;
            var v = new Vector3[(lon + 1) * (lat + 1)];
            var n = new Vector3[v.Length];
            var uv = new Vector2[v.Length];
            for (int y = 0; y <= lat; y++)
            {
                float t = (float)y / lat;
                float phi = Mathf.Lerp(-90f, 90f, t) * Mathf.Deg2Rad;   // 남극 → 북극
                float cy = Mathf.Sin(phi), r = Mathf.Cos(phi);
                for (int x = 0; x <= lon; x++)
                {
                    float s = (float)x / lon, th = s * 2f * Mathf.PI;
                    Vector3 p = new Vector3(Mathf.Cos(th) * r, cy, Mathf.Sin(th) * r);
                    int i = y * (lon + 1) + x;
                    v[i] = p * 0.5f;
                    n[i] = p;
                    uv[i] = new Vector2(s, t);
                }
            }
            var tri = new int[lon * lat * 6];
            int k = 0;
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * (lon + 1) + x, b = a + 1, c = a + lon + 1, d = c + 1;
                    tri[k++] = a; tri[k++] = c; tri[k++] = b;   // 바깥에서 보이게
                    tri[k++] = b; tri[k++] = c; tri[k++] = d;
                }
            var mesh = new Mesh { name = "UvSphere_" + seg };
            if (v.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = uv;
            mesh.triangles = tri;
            mesh.RecalculateTangents();   // v076 법선 맵이 먹으려면 탄젠트가 있어야 함 (없으면 평평하게 보임)
            mesh.RecalculateBounds();
            spheres[seg] = mesh;
            return mesh;
        }

        public static GameObject SphereHi(string name, Transform parent, Vector3 localPos, float diameter, Material mat, Vector3 euler, int seg = 256)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = Vector3.one * diameter;
            go.AddComponent<MeshFilter>().sharedMesh = UvSphere(seg);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        // 기본 도형 메시만 꺼내옴 (임시 오브젝트는 비활성 후 지연 삭제)
        private static Mesh PrimMesh(PrimitiveType t)
        {
            if (meshCache.TryGetValue(t, out Mesh m) && m != null) return m;
            GameObject tmp = GameObject.CreatePrimitive(t);
            tmp.SetActive(false);
            m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(tmp);
            meshCache[t] = m;
            return m;
        }

        public static Material Lit(Color c, float smooth = 0.15f)
        {
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        // 더하기 섞기 (검은색 = 안 보임): 해왕성 메탄 구름층
        public static Material Additive(Texture tex, Color tint)
        {
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(unlit);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.Zero);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        // 반투명 텍스처 (알파 섞기 · 양면 · 빛 안 받음): 추진기 화염 스프라이트. 부를 때마다 새 재질 (애니메이션 칸을 따로 넘김)
        public static Material AlphaUnlit(Texture tex, Color tint)
        {
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(unlit);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        // v047 불투명 발광 판: 조명 없는 색 + 알파 잘라내기 + 양면 (반투명 없이 모양만 오림 · 추진기 화염)
        public static Material CutoutUnlit(Texture tex, Color tint, float cutoff = 0.35f)
        {
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(unlit);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            return m;
        }

        // 알파 잘라내기 + 양면 (트러스처럼 구멍 뚫린 텍스처)
        public static Material Cutout(Texture tex)
        {
            Material m = Lit(Color.white, 0.1f);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_AlphaToMask", 1f);   // v044 MSAA가 켜져 있으면 구멍 테두리를 커버리지로 부드럽게 (멀리서 트러스가 깜빡이지 않게)
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            return m;
        }

        // 파티클용 (도트 사각형: 텍스처 없음, 색은 파티클 색을 그대로 곱함)
        public static Material ParticleMat()
        {
            if (particle != null) return particle;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            particle = s != null ? new Material(s) : Unlit(Color.white);
            if (s != null) particle.SetColor("_BaseColor", Color.white);
            return particle;
        }

        // 좌우 끝이 이어지게 (행성 텍스처 경도 이음매): 오른쪽 끝 띠를 왼쪽 시작과 겹쳐 섞고 그만큼 잘라냄
        //  원본은 읽기 가능(Read/Write)해야 함. 아니면 원본 그대로 돌려줌
        public static Texture2D SeamlessX(Texture2D src, float blendFrac)
        {
            if (src == null || !src.isReadable) return src;
            int w = src.width, h = src.height, b = Mathf.Clamp(Mathf.RoundToInt(w * blendFrac), 1, w / 2), ow = w - b;
            Color32[] s = src.GetPixels32();
            var o = new Color32[ow * h];
            for (int y = 0; y < h; y++)
            {
                int row = y * w, orow = y * ow;
                for (int x = 0; x < ow; x++)
                {
                    Color32 c = s[row + x];
                    if (x < b) c = Color32.Lerp(s[row + w - b + x], c, (x + 0.5f) / b);   // 오른쪽 끝에서 이어져 들어와 원래 그림으로
                    o[orow + x] = c;
                }
            }
            var t = new Texture2D(ow, h, TextureFormat.RGBA32, true)
            {
                name = src.name + "_seamless", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, anisoLevel = 4,
            };
            t.SetPixels32(o);
            t.Apply(true, true);
            return t;
        }

        // 반투명 파티클 (알파 섞기): 추진기 불꽃
        public static Material ParticleMatAlpha()
        {
            if (particleAlpha != null) return particleAlpha;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) return particleAlpha = Unlit(Color.white);
            var m = new Material(s);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return particleAlpha = m;
        }

        public static Material Glow(Color c, float intensity)
        {
            Material m = Lit(c * 0.25f, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        public static Material Unlit(Color c)
        {
            if (unlitCache.TryGetValue(c, out Material cached) && cached != null) return cached;
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(unlit);
            m.SetColor("_BaseColor", c);
            unlitCache[c] = m;
            return m;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Vector3 euler = default, bool collider = true)
        {
            // 콜라이더가 필요 없으면 처음부터 안 만듦 (충돌 콜백 안에서 DestroyImmediate 금지)
            GameObject go;
            if (collider) go = GameObject.CreatePrimitive(type);
            else
            {
                go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = PrimMesh(type);
            }
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        // ── 입력 (Input System) ──
        public static bool Held(Key k) => Keyboard.current != null && Keyboard.current[k].isPressed;
        public static bool Pressed(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        public static float Scroll => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        public static bool LMB => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool LMBDown => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool RMBDown => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        public static bool RMB => Mouse.current != null && Mouse.current.rightButton.isPressed;   // v039 우클릭 보조 사격
        public static bool Locked => Cursor.lockState == CursorLockMode.Locked;
    }
}
