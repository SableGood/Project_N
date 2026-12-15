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

        public static GameObject Build(Transform root)
        {
            Quaternion tilt = Quaternion.Euler(TiltEuler);
            Texture2D surf = Resources.Load<Texture2D>("Planet/Neptune");
            Texture2D det = Resources.Load<Texture2D>("Planet/Neptune_Detail");
            Texture2D atm = Resources.Load<Texture2D>("Planet/Neptune_Atm");
            Texture2D ring = Resources.Load<Texture2D>("Planet/NeptuneRing");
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
            }
            else
            {
                nm = GB.Lit(surf != null ? Color.white : new Color(0.22f, 0.42f, 0.78f), 0.05f);
                if (surf != null) nm.SetTexture("_BaseMap", surf);
            }
            GameObject neptune = GB.SphereHi("Neptune", root, Center, Radius * 2f, nm, tilt.eulerAngles);   // 촘촘한 구 (기본 구는 각져 보임)
            neptune.AddComponent<Spin>().degPerSec = SpinDeg;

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
                }
                else cm = GB.Additive(atm, new Color(0.78f, 0.86f, 0.92f));
                GameObject clouds = GB.SphereHi("NeptuneClouds", root, Center, (Radius + CloudUp) * 2f, cm, tilt.eulerAngles);
                clouds.AddComponent<Spin>().degPerSec = CloudSpinDeg;
            }

            // 대기 띠 (껍질 뒷면만 · 행성 가장자리 바로 바깥)
            if (ats != null)
            {
                var am = new Material(ats);
                am.SetVector("_Params", new Vector4(Mathf.Sqrt(1f - 1f / (AtmoScale * AtmoScale)), 2f, 1f, 0.8f));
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
                rm.SetVector("_Params", new Vector4(RingOpacity, RingForward, 0.08f, 0.12f));
                var go = new GameObject("NeptuneRings", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.transform.localPosition = Center;
                go.transform.localRotation = tilt;
                go.GetComponent<MeshFilter>().sharedMesh = RingMesh(Radius * RingIn, Radius * RingOut, 512);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = rm;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.AddComponent<Spin>().degPerSec = RingSpinDeg;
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
}
