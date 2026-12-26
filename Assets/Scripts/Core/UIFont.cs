using UnityEngine;

namespace ProjectN
{
    // 게임 UI 공용 글꼴: Galmuri11 (Project_D와 같은 도트 글꼴, SIL Open Font License 1.1 — Resources/Fonts/Galmuri_OFL.txt)
    //  - 12의 배수 크기(12, 24, 36, 48)에서 가장 또렷함 → 크기는 Px()로 맞춤
    //  - 굵게는 가짜 굵게 대신 Galmuri11-Bold 글꼴 (가짜 굵게는 도트가 뭉개짐)
    public static class UIFont
    {
        private static Font regular, bold, middle, g7, g9;

        public static Font Regular => regular != null ? regular : (regular = Load("Fonts/Galmuri11", null));
        public static Font Bold => bold != null ? bold : (bold = Load("Fonts/Galmuri11-Bold", Regular));

        // v133 중간 크기: Galmuri14 (15의 배수에서 또렷함) — 1080p에서 12와 24 사이가 없어 작은 글씨가 너무 작았음
        public static Font Middle => middle != null ? middle : (middle = Load("Fonts/Galmuri14", Regular));

        // v138 작은 도트 글꼴: Galmuri7(8의 배수) · Galmuri9(10의 배수) — 화면 글을 게임 화면과 같은 3배 격자로 (GrayboxHUD.Px)
        public static Font G7 => g7 != null ? g7 : (g7 = Load("Fonts/Galmuri7", Regular));
        public static Font G9 => g9 != null ? g9 : (g9 = Load("Fonts/Galmuri9", Regular));

        // 원하는 크기에 더 가까운 쪽(12의 배수 Galmuri11 · 15의 배수 Galmuri14)으로 글꼴과 크기를 맞춤
        public static void Fit(GUIStyle st, float px)
        {
            int a = Px(px), b = Mathf.Max(15, Mathf.RoundToInt(px / 15f) * 15);
            bool m = Middle != Regular && Mathf.Abs(b - px) < Mathf.Abs(a - px);
            int f = m ? b : a, c = Mathf.Max(10, Mathf.RoundToInt(px / 10f) * 10);
            bool nine = G9 != null && Mathf.Abs(c - px) < Mathf.Abs(f - px);   // v142 1440p(20) · 720p(10)에서 딱 맞음 (예전 24 · 12 = 글이 칸을 넘침)
            st.font = nine ? G9 : m ? Middle : Regular;
            st.fontSize = nine ? c : f;
        }

        // 원하는 크기(px)를 가장 가까운 12의 배수로 (최소 12)
        public static int Px(float px) => Mathf.Max(12, Mathf.RoundToInt(px / 12f) * 12);

        private static Font Load(string path, Font fallback)
        {
            Font f = Resources.Load<Font>(path);
            if (f == null) f = fallback;
            if (f == null) f = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Arial" }, 32);
            return f;
        }
    }
}
