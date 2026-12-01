using UnityEngine;

namespace ProjectN
{
    // 게임 UI 공용 글꼴: Galmuri11 (Project_D와 같은 도트 글꼴, SIL Open Font License 1.1 — Resources/Fonts/Galmuri_OFL.txt)
    //  - 12의 배수 크기(12, 24, 36, 48)에서 가장 또렷함 → 크기는 Px()로 맞춤
    //  - 굵게는 가짜 굵게 대신 Galmuri11-Bold 글꼴 (가짜 굵게는 도트가 뭉개짐)
    public static class UIFont
    {
        private static Font regular, bold;

        public static Font Regular => regular != null ? regular : (regular = Load("Fonts/Galmuri11", null));
        public static Font Bold => bold != null ? bold : (bold = Load("Fonts/Galmuri11-Bold", Regular));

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
