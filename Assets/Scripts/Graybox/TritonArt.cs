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
        private static Material surface, cracking, shattering, debris, mantleLit, mantle, cryo, rock, wound;
        private static Shader litSh, unlitSh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { surface = cracking = shattering = debris = mantleLit = mantle = cryo = rock = wound = null; }

        private static Texture2D Tex(string n) => Resources.Load<Texture2D>("Triton/triton_" + n);

        private static Material Crust(string n, Vector2 tile, float smooth, float occ)
        {
            Texture2D albedo = Tex(n + "_seamless");
            if (albedo == null) return null;
            if (litSh == null) litSh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(litSh) { name = "Triton_" + n };
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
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

        public static Material Surface() => surface != null ? surface : surface = Crust("surface", CrustTile, 0.12f, 0.55f);
        public static Material Cracking() => cracking != null ? cracking : cracking = Crust("cracking", CrustTile, 0.12f, 0.6f);
        public static Material Shattering() => shattering != null ? shattering : shattering = Crust("shattering", CrustTile, 0.1f, 0.6f);
        public static Material Debris() => debris != null ? debris : debris = Crust("debris", Vector2.one, 0.1f, 0.5f);

        // 깊이 깎인 자리: 얼음 맨틀 · 빛을 받되(골이 보이게) 그늘에서도 보이게 발광을 조금
        public static Material MantleLit()
        {
            if (mantleLit != null) return mantleLit;
            Texture2D t = Tex("ice_mantle_seamless");
            if (t == null) return null;
            if (litSh == null) litSh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(litSh) { name = "Triton_ice_mantle_lit" };
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.35f);
            m.SetTexture("_EmissionMap", t);
            m.SetColor("_EmissionColor", new Color(0.32f, 0.34f, 0.36f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTextureScale("_BaseMap", CrustTile * 1.25f);
            return mantleLit = m;
        }

        public static Material Mantle() => mantle != null ? mantle : mantle = Flat("ice_mantle", CrustTile, 0.95f);
        public static Material Cryomagma() => cryo != null ? cryo : cryo = Flat("cryomagma", new Vector2(3f, 1.5f), 1.1f);
        public static Material RockyCore() => rock != null ? rock : rock = Flat("rocky_core", new Vector2(2f, 1f), 1.15f);
        // 컷 B 판이 뜯겨 나간 자리 (작은 덩어리 메시라 한 장)
        public static Material Wound() => wound != null ? wound : wound = Flat("cryomagma", Vector2.one, 1.25f);
    }
}
