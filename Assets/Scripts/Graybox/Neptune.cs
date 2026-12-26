using UnityEngine;

namespace ProjectN
{
    // ── v086 해왕성 (배경 레이어) ──
    //  - 크기 2배 (반지름 2000 → 4000m) · 꼭대기는 그대로 정거장 510m 아래 (가운데를 내림)
    //  - 전용 셰이더 (Resources/Shaders): 표면 = 등장방형 그림 × 가까이 잔무늬 두 겹(천천히 흐름) + 가장자리 대기 산란 (ProjectN/Planet)
    //    · 높은 메탄 구름층 = 해 쪽만 하얗고 밤 쪽은 어둡게 (ProjectN/PlanetClouds) · 대기 띠 = 행성 바로 바깥 푸른 빛 (ProjectN/Atmosphere)
    //    · 고리 = 갈레 · 르베리에 · 라셀 · 아라고 · 애덤스(+호 3개) 먼지 고리, 행성 그림자 · 역광에서 밝게 (ProjectN/PlanetRing)
    //  - 그림은 ArtSource/Planet/neptune_tex.py가 만듦 (Resources/Planet) · 셰이더를 못 찾으면 예전처럼 URP Lit + 더하기 구름
    //  - 자전축을 거의 옆(±X)에서 15° 세움 → 정거장이 위도 15° (적도면 고리가 하늘에 비스듬한 띠로 보임 · 0°면 옆으로 선 하나)
    public static class NeptuneBody
    {
        public static readonly Vector3 Center = new Vector3(0f, -4510f, 300f);
        public const float Radius = 4000f, CloudUp = 14f, AtmoScale = 1.025f, RingIn = 1.6f, RingOut = 2.65f;
        public const float SpinDeg = 0.1f, CloudSpinDeg = 0.16f, RingSpinDeg = 0.03f;   // 도/초 (반지름이 2배라 예전 0.2의 절반 = 표면 흐름은 같음)
        public static readonly Vector3 TiltEuler = new Vector3(0f, 0f, 75f);
        public const float RingOpacity = 0.32f, RingForward = 1.6f, CloudDensity = 0.6f;
        public const float Dim = 0.72f;   // v091 해왕성 전체 밝기 (표면 · 구름 · 대기 띠 · 고리) · 사용자: 조금 어두운 편이 나음
        // v094 자전 = 인게임·메뉴 모두 8배 (고증보다 움직임) · 실제 시간으로 돎 (메뉴는 timeScale 0이라 v092의 메뉴 4배가 멈춰 있었음)
        public const float SpinMul = 8f;
        // v094 작은 폭풍들 (v092 대흑점은 너무 커서 뺌) · 구름층 셰이더 · 경도·위도 = 구름 그림 uv
        //  A = (u, v, 경도 반지름°, 위도 반지름°) · B = (어둡기, 밝은 구름, 소용돌이, 씨앗) · 늦음 (0 = 구름과 같이 돎 · 1 = 제자리)
        //  메인 메뉴 화면 = 위도 7~27° · 경도 u 0.99(가까이)~0.06(지평선) · 폭풍은 지평선 쪽(u가 큰 쪽)에서 넘어와 가까이로 지나감 → 처음 몇 분 동안 차례로 들어오게 둠
        //  인게임 정거장 아래도 위도 15° 띠라 같은 폭풍이 지나감
        public static readonly Vector4[] StormA =
        {
            new Vector4(0.995f, 0.592f, 1.3f, 0.9f),   // 작은 흑점 (처음 화면 가까이)
            new Vector4(0.050f, 0.552f, 1.6f, 0.8f),   // 스쿠터 (처음 화면 지평선 쪽)
            new Vector4(0.110f, 0.600f, 2.6f, 0.55f),  // 밝은 구름 줄
            new Vector4(0.180f, 0.570f, 1.2f, 0.85f),  // 작은 흑점
            new Vector4(0.270f, 0.615f, 1.5f, 0.75f),  // 스쿠터
            new Vector4(0.330f, 0.560f, 2.4f, 0.5f),   // 밝은 구름 줄
            new Vector4(0.450f, 0.600f, 1.4f, 0.95f),  // 작은 흑점
            new Vector4(0.700f, 0.575f, 1.6f, 0.8f),   // 스쿠터
        };
        public static readonly Vector4[] StormB =
        {
            new Vector4(0.7f, 0.6f, 1.8f, 0.4f),
            new Vector4(0f, 1f, 0.9f, 0.7f),
            new Vector4(0f, 0.8f, 0.4f, 0.15f),
            new Vector4(0.65f, 0.6f, 1.8f, 0.55f),
            new Vector4(0f, 1f, 0.9f, 0.25f),
            new Vector4(0f, 0.8f, 0.4f, 0.85f),
            new Vector4(0.7f, 0.55f, 1.6f, 0.05f),
            new Vector4(0f, 1f, 0.9f, 0.6f),
        };
        public static readonly float[] StormLag = { 0.6f, 0.4f, 0.5f, 0.6f, 0.45f, 0.5f, 0.55f, 0.4f };

        public static GameObject Build(Transform root)
        {
            PlanetLook L = Stages.Now.Look;   // v139 작전 지역의 행성
            float Dim = L.Dim;
            Quaternion tilt = Quaternion.Euler(L.Tilt);
            Texture2D surf = Resources.Load<Texture2D>(L.Surface);
            Texture2D det = Resources.Load<Texture2D>("Planet/Neptune_Detail");
            Texture2D atm = L.Clouds != null ? Resources.Load<Texture2D>(L.Clouds) : null;
            Texture2D ring = L.Ring != null ? Resources.Load<Texture2D>(L.Ring) : null;
            Shader ps = Shader.Find("ProjectN/Planet"), cs = Shader.Find("ProjectN/PlanetClouds");
            Shader ats = Shader.Find("ProjectN/Atmosphere"), rs = Shader.Find("ProjectN/PlanetRing");
            if (ps == null) Debug.LogWarning("[Neptune] ProjectN/Planet 셰이더 없음 → URP Lit");

            // 표면
            Material nm;
            if (ps != null)
            {
                nm = new Material(ps);
                if (surf != null) nm.SetTexture("_BaseMap", surf);
                if (det != null) nm.SetTexture("_DetailMap", det);
                nm.SetColor("_Tint", new Color(Dim, Dim, Dim, 1f));
                nm.SetColor("_AtmoColor", new Color(L.Atmo.r * Dim, L.Atmo.g * Dim, L.Atmo.b * Dim, 1f));
            }
            else
            {
                nm = GB.Lit(surf != null ? Color.white : new Color(0.22f, 0.42f, 0.78f), 0.05f);
                if (surf != null) nm.SetTexture("_BaseMap", surf);
            }
            GameObject neptune = GB.SphereHi("Neptune", root, Center, Radius * 2f, nm, tilt.eulerAngles);   // 촘촘한 구 (기본 구는 각져 보임)
            neptune.AddComponent<NeptuneSpin>().BaseDeg = SpinDeg;

            // 높은 구름층
            if (atm != null)
            {
                Material cm;
                if (cs != null)
                {
                    cm = new Material(cs);
                    cm.SetTexture("_BaseMap", atm);
                    if (det != null) cm.SetTexture("_DetailMap", det);
                    cm.SetVector("_Params", new Vector4(CloudDensity, 0.15f, 0.02f, 2.5f));
                    cm.SetColor("_Color", new Color(0.94f * Dim, 0.97f * Dim, Dim, 1f));
                }
                else cm = GB.Additive(atm, new Color(0.78f, 0.86f, 0.92f));
                GameObject clouds = GB.SphereHi("NeptuneClouds", root, Center, (Radius + CloudUp) * 2f, cm, tilt.eulerAngles);
                NeptuneSpin cspin = clouds.AddComponent<NeptuneSpin>();
                cspin.BaseDeg = CloudSpinDeg;
                if (cs != null) cspin.Storms = cm;   // v094 폭풍 자리 · 시간을 매 프레임
            }

            // 대기 띠 (껍질 뒷면만 · 행성 가장자리 바로 바깥)
            if (ats != null)
            {
                var am = new Material(ats);
                am.SetVector("_Params", new Vector4(Mathf.Sqrt(1f - 1f / (AtmoScale * AtmoScale)), 2f, 1f, 0.8f));
                am.SetColor("_Color", new Color(Mathf.Min(1f, L.Atmo.r * 1.1f) * Dim, Mathf.Min(1f, L.Atmo.g * 1.1f) * Dim, L.Atmo.b * Dim, 1f));
                GB.SphereHi("NeptuneAtmosphere", root, Center, Radius * AtmoScale * 2f, am, tilt.eulerAngles, 128);
            }

            // 고리 (적도면 · 얇은 원판)
            if (rs != null && ring != null)
            {
                ring.wrapModeU = TextureWrapMode.Clamp;
                ring.wrapModeV = TextureWrapMode.Repeat;
                var rm = new Material(rs);
                rm.SetTexture("_BaseMap", ring);
                rm.SetVector("_Planet", new Vector4(Center.x, Center.y, Center.z, Radius));
                rm.SetVector("_Params", new Vector4(L.RingOpacity, RingForward, 0.08f, 0.12f));
                rm.SetColor("_Color", new Color(Dim, Dim, Dim, 1f));
                var go = new GameObject("NeptuneRings", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.transform.localPosition = Center;
                go.transform.localRotation = tilt;
                go.GetComponent<MeshFilter>().sharedMesh = RingMesh(Radius * L.RingIn, Radius * L.RingOut, 512);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = rm;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.AddComponent<NeptuneSpin>().BaseDeg = RingSpinDeg;
            }
            return neptune;
        }

        // 원판 (로컬 XZ 평면 · 위 = 고리 면의 법선): uv.x = 안 0 → 밖 1 · uv.y = 각도 0 → 1 (+X에서 +Z 쪽으로)
        private static Mesh RingMesh(float r0, float r1, int seg)
        {
            var v = new Vector3[(seg + 1) * 2];
            var uv = new Vector2[v.Length];
            var n = new Vector3[v.Length];
            var tri = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v[i * 2] = new Vector3(c * r0, 0f, s * r0); uv[i * 2] = new Vector2(0f, i / (float)seg);
                v[i * 2 + 1] = new Vector3(c * r1, 0f, s * r1); uv[i * 2 + 1] = new Vector2(1f, i / (float)seg);
                n[i * 2] = n[i * 2 + 1] = Vector3.up;
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, k = i * 6;
                tri[k] = a; tri[k + 1] = a + 1; tri[k + 2] = a + 2;
                tri[k + 3] = a + 1; tri[k + 4] = a + 3; tri[k + 5] = a + 2;
            }
            var m = new Mesh { name = "NeptuneRing", vertices = v, uv = uv, normals = n, triangles = tri };
            m.RecalculateBounds();
            return m;
        }
    }
    // v092 해왕성 자전 · v094 실제 시간 · 8배 (인게임·메뉴 같음) · 구름층이면 폭풍 자리와 시간(_SpinT)을 구름 셰이더에 넣음 (_Time은 메뉴에서 멈춤)
    public class NeptuneSpin : MonoBehaviour
    {
        public float BaseDeg = 0.1f;
        public float Angle;          // 지금까지 돈 각 (°)
        public Material Storms;
        private static readonly int SpinTId = Shader.PropertyToID("_SpinT");
        private static readonly int[] IdA = MakeIds("A"), IdB = MakeIds("B");

        private static int[] MakeIds(string s)
        {
            var ids = new int[NeptuneBody.StormA.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = Shader.PropertyToID($"_S{i}{s}");
            return ids;
        }

        void Start() { Apply(); }

        void Update()
        {
            float d = BaseDeg * NeptuneBody.SpinMul * Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Angle += d;
            transform.Rotate(Vector3.up, d, Space.Self);
            Apply();
        }

        // 구름 uv에서 폭풍 경도 = 처음 자리 + 돈 만큼 × 늦음 → 세상에서 보면 구름의 (1 - 늦음)배로 지나감
        private void Apply()
        {
            if (Storms == null) return;
            Storms.SetFloat(SpinTId, Time.unscaledTime);
            for (int i = 0; i < IdA.Length; i++)
            {
                Vector4 a = NeptuneBody.StormA[i];
                a.x = Mathf.Repeat(a.x + Angle / 360f * NeptuneBody.StormLag[i], 1f);
                a.z *= Mathf.Deg2Rad;
                a.w *= Mathf.Deg2Rad;
                Storms.SetVector(IdA[i], a);
                Storms.SetVector(IdB[i], NeptuneBody.StormB[i]);
            }
        }
    }
}
