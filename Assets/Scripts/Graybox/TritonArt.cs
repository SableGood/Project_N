using UnityEngine;

namespace ProjectN
{
    // v074 트리톤 재질 (Resources/Triton, 사용자 텍스처)
    //  지각 4종 = 색 + 높이(→ 가림 맵: 골이 어두워짐) + 법선 · URP Lit
    //    surface  캔털루프 지형 · 얕은 능선 · 질소 간헐천 줄무늬 → 트리톤 겉면
    //    cracking 갈라지는 겉면 → 무너지는 쪽(깎이기 시작한 자리) · 컷 B에서 뜯겨 솟는 판
    //    shattering 산산조각 난 겉면 → 컷 C 대륙판 바깥면 · 큰 파편
    //    debris   부서진 돌 → 작은·중간 파편
    //  속 3종 = 언릿 색 (빛과 상관없이 보임)
    //    ice_mantle 얼음 맨틀 → 깊이 깎인 자리(조금 빛 받음) · 대륙판 옆벽/안쪽
    //    cryomagma  암모니아-물 크라이오마그마층 → 속 구 (반지름 62%)
    //    rocky_core 암석·금속 핵 → 가장 안쪽 구 (반지름 42%)
    //  텍스처가 없으면 null을 돌려줌 (부르는 쪽이 예전 재질로)
    public static class TritonArt
    {
        public static readonly Vector2 CrustTile = new Vector2(4f, 2f);   // 지름 440m 구에서 한 장 ≈ 345m
        //  v077 너무 밝았음 → 겉면 반사율을 낮춤 · 속(얼음 맨틀)은 겉면보다 어둡게 (갈라진 속이 어두워야 직관적)
        public const float Albedo = 0.36f, MantleAlbedo = 0.25f;   // v087 너무 밝았음 (0.64 · 0.4 → 0.5 · 0.34) · v091 조금 더 어둡게 (사용자: 어두운 편이 나음)
        private static Material blend, surface, cracking, shattering, debris, mantleLit, mantle, cryo, rock, wound, crackGlow;
        private static Shader litSh, unlitSh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { blend = surface = cracking = shattering = debris = mantleLit = mantle = cryo = rock = wound = crackGlow = null; }

        private static Texture2D Tex(string n) => Resources.Load<Texture2D>("Triton/triton_" + n);

        private static Material Crust(string n, Vector2 tile, float smooth, float occ)
        {
            Texture2D albedo = Tex(n + "_seamless");
            if (albedo == null) return null;
            if (litSh == null) litSh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(litSh) { name = "Triton_" + n };
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", new Color(Albedo, Albedo, Albedo, 1f));
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            NoEnvReflection(m);
            Texture2D nrm = Tex(n + "_normal");
            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            Texture2D h = Tex(n + "_height");
            if (h != null && occ > 0f)
            {
                m.SetTexture("_OcclusionMap", h);
                m.SetFloat("_OcclusionStrength", occ);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            m.SetTextureScale("_BaseMap", tile);
            return m;
        }

        // v076 하늘상자가 없어 기본 반사가 밋밋한 회색 → 우주의 천체가 뿌옇게 떠 보임 → 환경 반사 끔
        private static void NoEnvReflection(Material m)
        {
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        private static Material Flat(string n, Vector2 tile, float bright)
        {
            Texture2D t = Tex(n + "_seamless");
            if (t == null) return null;
            if (unlitSh == null) unlitSh = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(unlitSh) { name = "Triton_" + n + "_unlit" };
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", new Color(bright, bright, bright, 1f));
            m.SetTextureScale("_BaseMap", tile);
            return m;
        }

        // v221 무너지는 트리톤 겉면: 지각·갈라진 지각·얼음 맨틀을 화면 점마다 섞는 재질 (셰이더나 텍스처가 없으면 null → 예전처럼 삼각형마다 한 재질)
        public const float MantleDepth = 0.07f;   // 이만큼 깎인 곳부터 얼음 (반지름 비율 · 지름 440m에서 ≈ 15m) — 막 갈라지기 시작한 컷 A에서는 틈으로만 조금 보임
        public static Material Blend()
        {
            if (blend != null) return blend;
            Shader sh = Shader.Find("ProjectN/TritonCrust");
            Texture2D a = Tex("surface_seamless"), b = Tex("cracking_seamless"), c = Tex("ice_mantle_seamless");
            if (sh == null || !sh.isSupported || a == null || b == null || c == null) return null;
            var m = new Material(sh) { name = "Triton_blend" };
            m.SetTexture("_BaseMap", a);
            m.SetTexture("_CrackMap", b);
            m.SetTexture("_MantleMap", c);
            void Put(string prop, string file) { Texture2D t = Tex(file); if (t != null) m.SetTexture(prop, t); }
            Put("_BumpMap", "surface_normal");
            Put("_CrackBump", "cracking_normal");
            Put("_BaseHeight", "surface_height");
            Put("_CrackHeight", "cracking_height");
            m.SetVector("_Tile", new Vector4(CrustTile.x, CrustTile.y, CrustTile.x * 1.25f, CrustTile.y * 1.25f));
            m.SetVector("_Albedo", new Vector4(Albedo, MantleAlbedo, 0f, 0f));
            m.SetVector("_Deep", new Vector4(MantleDepth, 0.01f, 0.05f, 0.6f));
            return blend = m;
        }
        // 틈 바닥의 빛: 무너질수록 밝게 (0~1)
        public static void SetGlow(float amount)
        {
            if (blend == null) return;
            Color k = RocheCinematic.CrackColor;
            blend.SetColor("_Glow", new Color(k.r, k.g, k.b, Mathf.Lerp(0.2f, 0.6f, Mathf.Clamp01(amount * 1.4f))));
        }

        public static Material Surface() => surface != null ? surface : surface = Crust("surface", CrustTile, 0.12f, 0.55f);
        public static Material Cracking() => cracking != null ? cracking : cracking = Crust("cracking", CrustTile, 0.12f, 0.6f);
        public static Material Shattering() => shattering != null ? shattering : shattering = Crust("shattering", CrustTile, 0.1f, 0.6f);
        public static Material Debris() => debris != null ? debris : debris = Crust("debris", Vector2.one, 0.1f, 0.5f);

        // 깊이 깎인 자리: 얼음 맨틀 · 빛을 받되(골이 보이게) 그늘에서도 보이게 발광을 조금
        //  v077 겉면보다 어둡게 (반사율 0.4 · 발광 0.32 → 0.07) · 컷 C 판 단면·옆벽도 이것
        public static Material MantleLit()
        {
            if (mantleLit != null) return mantleLit;
            Texture2D t = Tex("ice_mantle_seamless");
            if (t == null) return null;
            if (litSh == null) litSh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(litSh) { name = "Triton_ice_mantle_lit" };
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", new Color(MantleAlbedo, MantleAlbedo * 1.03f, MantleAlbedo * 1.1f, 1f));
            m.SetFloat("_Smoothness", 0.25f);
            NoEnvReflection(m);
            m.SetTexture("_EmissionMap", t);
            m.SetColor("_EmissionColor", new Color(0.06f, 0.07f, 0.085f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTextureScale("_BaseMap", CrustTile * 1.25f);
            return mantleLit = m;
        }

        public static Material Mantle() => mantle != null ? mantle : mantle = Flat("ice_mantle", CrustTile, 0.95f);
        // v077 속 구·핵·뜯긴 자리도 조금 어둡게 (1.1/1.15/1.25 → 0.75/0.7/0.8)
        public static Material Cryomagma() => cryo != null ? cryo : cryo = Flat("cryomagma", new Vector2(3f, 1.5f), 0.75f);
        public static Material RockyCore() => rock != null ? rock : rock = Flat("rocky_core", new Vector2(2f, 1f), 0.7f);
        // 컷 B 판이 뜯겨 나간 자리 (작은 덩어리 메시라 한 장)
        public static Material Wound() => wound != null ? wound : wound = Flat("cryomagma", Vector2.one, 0.8f);

        // v077 컷 B 빛나는 균열 선 (LineRenderer): 납작한 단색 띠 → 가장자리는 투명하게 사라지고, 어두운 틈 벽 안쪽에 가는 빛 줄기
        //  (길이 방향으로 굵기·밝기가 들쭉날쭉 · 30m마다 반복) · 알파 섞기 · 빛 안 받음
        public const float CrackRepeat = 30f;
        public static Material CrackGlow(Color tint)
        {
            if (crackGlow != null) return crackGlow;
            const int W = 256, H = 32;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "TritonCrackGlow", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[W * H];
            float seed = Random.Range(0f, 100f);
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W;
                // 이음매 없이 반복되는 잡음 (원 위를 돌며 읽음)
                float nx = Mathf.Cos(u * 2f * Mathf.PI), ny = Mathf.Sin(u * 2f * Mathf.PI);
                float n1 = Mathf.PerlinNoise(seed + nx * 2f, seed + ny * 2f), n2 = Mathf.PerlinNoise(seed + 40f + nx * 7f, seed + 40f + ny * 7f);
                float core = 0.035f + 0.07f * n1 * n1 + 0.02f * n2;          // 빛 줄기 반폭
                float glow = 0.45f + 0.55f * Mathf.Clamp01(n1 * 1.3f - 0.15f + 0.3f * (n2 - 0.5f));
                float off = 0.06f * (n2 - 0.5f);                              // 빛 줄기가 틈 안에서 조금 비뚤
                for (int y = 0; y < H; y++)
                {
                    float v = (y + 0.5f) / H - 0.5f;
                    float a = Mathf.Abs(v);
                    float edge = Mathf.Clamp01((0.5f - a) / 0.22f);           // 가장자리 투명
                    float dc = (v - off) / core;
                    float c = Mathf.Exp(-dc * dc) * glow, halo = Mathf.Exp(-(v - off) * (v - off) / 0.02f) * 0.35f * glow;
                    // 틈 벽: 어두운 청회색 → 가운데로 갈수록 빛
                    float r = 0.05f + 0.9f * c + 0.25f * halo, g = 0.08f + 0.95f * c + 0.35f * halo, b = 0.11f + 1f * c + 0.45f * halo;
                    float alpha = edge * Mathf.Clamp01(0.75f + c);
                    px[y * W + x] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(b) * 255f), (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            Material m = GB.AlphaUnlit(t, tint);
            m.SetTextureScale("_BaseMap", new Vector2(1f / CrackRepeat, 1f));
            return crackGlow = m;
        }
    }
}
