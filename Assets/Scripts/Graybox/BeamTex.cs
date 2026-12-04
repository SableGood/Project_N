using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v047 선(LineRenderer) 질감: 단색 선이 화면에 많으면 눈이 아파서, 흰 바탕 도트 무늬 텍스처 × 꼭짓점 색(startColor·endColor)으로 그림
    //  - Soft: 가로(폭) 방향만 무늬 — 가운데 흰 심 · 가장자리로 갈수록 투명 (총알 꼬리·불티·짧은 선, Stretch)
    //  - Beam: Soft + 길이 방향 마디(밝은 마디 · 조금 어두운 마디)가 앞으로 흐름 (레일건·수리 빔·냉각 빔·스윕 빔·로봇팔, Tile)
    //  - Rope: 꼬인 케이블 빗금 + 어두운 가장자리 (플레이어 생명줄, Tile, 흐르지 않음)
    //  - Dash: 점선이 앞으로 흐름 (조준·예고선, Tile)
    //  재질은 모양 · 길이(m) · 흐름 속도마다 하나 (Resources/Shaders/LineTex.shader: 꼭짓점 색 × 텍스처, 반투명, 흐름은 셰이더가 _Time으로)
    public static class BeamTex
    {
        public enum Style { Soft, Beam, Rope, Dash }

        private static readonly Dictionary<Style, Texture2D> texs = new Dictionary<Style, Texture2D>();
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        private static Shader shader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { texs.Clear(); mats.Clear(); shader = null; }

        // 폭 방향(세로 8칸) 밝기·불투명도: 가장자리 → 가운데
        private static readonly float[] Across = { 0.55f, 0.7f, 0.88f, 1f, 1f, 0.88f, 0.7f, 0.55f };
        private static readonly float[] AcrossA = { 0f, 0.35f, 0.8f, 1f, 1f, 0.8f, 0.35f, 0f };

        private static Texture2D Tex(Style s)
        {
            if (texs.TryGetValue(s, out Texture2D t) && t != null) return t;
            int w = s == Style.Soft ? 4 : s == Style.Rope ? 8 : 16, h = 8;
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "BeamTex_" + s };
            t.wrapModeU = s == Style.Soft ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.wrapModeV = TextureWrapMode.Clamp;
            t.filterMode = s == Style.Rope || s == Style.Dash ? FilterMode.Point : FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = Across[y], a = AcrossA[y];
                    switch (s)
                    {
                        case Style.Beam:
                            // 마디 16칸: 앞 2칸 번쩍 · 8칸 밝음 · 6칸 조금 어둠 (심 두 줄은 늘 밝게)
                            float k = x < 2 ? 1f : x < 10 ? 0.92f : 0.62f;
                            v = y == 3 || y == 4 ? 1f : v * k;
                            a = y == 3 || y == 4 ? 1f : a * (x < 10 ? 1f : 0.7f);
                            break;
                        case Style.Rope:
                            // 꼬인 줄: 2칸 폭 빗금 · 가장자리 어둡게 · 불투명
                            bool strand = ((x + y) / 2) % 2 == 0;
                            v = (strand ? 1f : 0.66f) * (y == 0 || y == 7 ? 0.55f : y == 1 || y == 6 ? 0.82f : 1f);
                            a = 1f;
                            break;
                        case Style.Dash:
                            if (x >= 10) a = 0f;
                            else { v = y == 3 || y == 4 ? 1f : 0.8f; a = y == 0 || y == 7 ? 0f : 1f; }
                            break;
                    }
                    t.SetPixel(x, y, new Color(v, v, v, a));
                }
            t.Apply(false, true);
            texs[s] = t;
            return t;
        }

        // period: 무늬 한 번 = 몇 m (Soft는 무시), speed: 초당 몇 마디 흐르는지
        public static Material Mat(Style s, float period = 1f, float speed = 0f)
        {
            string key = s + "_" + period.ToString("0.###") + "_" + speed.ToString("0.##");
            if (mats.TryGetValue(key, out Material m) && m != null) return m;
            if (shader == null) shader = Shader.Find("ProjectN/LineTex");
            m = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { name = "Line_" + key };
            m.mainTexture = Tex(s);
            if (s != Style.Soft) m.mainTextureScale = new Vector2(1f / Mathf.Max(0.01f, period), 1f);
            if (m.HasProperty("_Scroll")) m.SetFloat("_Scroll", speed);
            mats[key] = m;
            return m;
        }

        // 선 하나에 입힘: 색은 꼭짓점 색으로 (재질 하나를 여러 색이 같이 씀)
        public static void Apply(LineRenderer lr, Style s, Color c, float period = 1f, float speed = 0f)
        {
            if (lr == null) return;
            lr.sharedMaterial = Mat(s, period, speed);
            lr.textureMode = s == Style.Soft ? LineTextureMode.Stretch : LineTextureMode.Tile;
            lr.startColor = lr.endColor = c;
        }

        // 굵기로 고름: 굵은 선(빔) = Beam, 가는 선(꼬리·불티) = Soft
        public static void Auto(LineRenderer lr, Color c, float width)
        {
            if (width >= 0.1f) Apply(lr, Style.Beam, c, Mathf.Clamp(width * 8f, 0.6f, 6f), 2.5f);
            else Apply(lr, Style.Soft, c);
        }
    }
}
