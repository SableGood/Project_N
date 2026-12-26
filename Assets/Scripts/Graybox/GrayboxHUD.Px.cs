using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v138 화면 도구 — 사용자(12-24): 시안 B(상자 없이 글과 가는 선) + 예전 PS1 3D 게임 UI 느낌 (단순 · 친근함과 기묘함이 같이)
    //  - 화면 글자·선이 모두 게임 화면(360줄)과 같은 도트 격자 위에 있음: 도트 하나 = P 픽셀 (1080p = 2 · v141, 예전 3) · 자리는 전부 '도트' 단위 (VW × VH ≈ 960 × 540, 가장 작을 때 640 × 360)
    //  - 글꼴 네 크기만: Galmuri7(8) 이름표 · Galmuri9(10) 본문 · Galmuri11(12) 제목 · Galmuri14(15) 메뉴 — 늘 원래 크기 × P (섞인 배율 금지)
    //  - 색: 상아(글·선) · 회청(이름표) · 주황 Act(지금 누를 수 있는 것·고른 것) · 빨강 Threat(위험·적) — 그 밖의 색은 쓰지 않음
    //  - 바탕 = 상자 대신 아래·왼쪽에서 올라오는 어둠 (디더)
    public partial class GrayboxHUD
    {
        private float P = 3f, VW = 640f, VH = 360f;   // 도트 하나(px) · 화면 크기(도트)
        private GUIStyle p7, p9, p11, p14, w7, w9;    // w = 줄바꿈
        private static readonly Color Act = new Color32(0xFF, 0x7A, 0x2F, 0xFF);     // 누를 수 있는 것 · 고른 것
        private static readonly Color Ivory = new Color32(0xF1, 0xEE, 0xE2, 0xFF);
        private static readonly Color Soft = new Color32(0xAE, 0xB6, 0xC4, 0xFF);    // 이름표
        private static readonly Color Navy = new Color32(0x06, 0x0A, 0x18, 0xFF);    // 바탕 어둠
        private static readonly Color InkOn = new Color32(0x1A, 0x0C, 0x04, 0xFF);   // 주황 위 글씨

        private void PxStyles()
        {
            P = Screen.height < 660 ? 1f : Mathf.Max(2f, Mathf.Round(Screen.height / 540f));   // v141 1080p = 2 (예전 3 = 글·버튼이 휴대폰 게임만큼 컸음)
            if (GameSettings.BigUi && Screen.height >= 660) P += 1f;   // v141 설정 '화면 글씨 크기'
            VW = Mathf.Floor(Screen.width / P); VH = Mathf.Floor(Screen.height / P);
            // v141 자리 크기: 1080p(960 × 540)에서 예전(v131) 콘솔과 같은 비율 — 실루엣 280px · 버튼 패널 350px · 레이더 200px / 좁으면 v140 크기
            bool wide = VH >= 440f;
            WireU = wide ? 140f : 104f; MidX = WireU + (wide ? 26f : 18f); PicU = wide ? 72f : 58f; InfoU = wide ? 104f : 92f;
            BW = wide ? 54f : 48f; BH = wide ? 60f : 44f; ImgU = wide ? 48f : 32f; UH = wide ? 32f : 26f; CardU = BP * 2f + BW * 3f + BG * 2f;
            RingN = wide ? 101 : 77;
            StationWire.Res = (int)WireU;
            if (p7 == null)
            {
                p7 = Px0(UIFont.G7, false); p9 = Px0(UIFont.G9, false); p11 = Px0(UIFont.Regular, false); p14 = Px0(UIFont.Middle, false);
                w7 = Px0(UIFont.G7, true); w9 = Px0(UIFont.G9, true);
            }
            int p = (int)P;
            p7.fontSize = w7.fontSize = 8 * p;
            p9.fontSize = w9.fontSize = 10 * p;
            p11.fontSize = 12 * p;
            p14.fontSize = 15 * p;
        }

        // v142 선외 활동·사수석·조종: 예전 글꼴 단위로 그리는 나머지 글(작은 표시)도 도트 네 크기로
        private void FieldFonts()
        {
            title.font = big.font = UIFont.Bold;   // 다른 화면에서는 원래대로
            if (GameFlow.InMenu || Paused || orbit == null || orbit.Boarded) return;
            small.font = tiny.font = p7.font; small.fontSize = tiny.fontSize = p7.fontSize;
            label.font = p9.font; label.fontSize = p9.fontSize;
            title.font = p11.font; title.fontSize = p11.fontSize;
            big.font = p14.font; big.fontSize = p14.fontSize;
        }

        private static GUIStyle Px0(Font f, bool wrap) => new GUIStyle { font = f, wordWrap = wrap, richText = true, clipping = TextClipping.Overflow };

        // 도트 단위 → 화면 px
        private Rect RU(float x, float y, float w, float h) => new Rect(Mathf.Round(x) * P, Mathf.Round(y) * P, Mathf.Round(w) * P, Mathf.Round(h) * P);
        private void BoxU(float x, float y, float w, float h, Color c) { if (w > 0f && h > 0f) Fill(RU(x, y, w, h), c); }
        private float WU(GUIStyle st, string s) => string.IsNullOrEmpty(s) ? 0f : Mathf.Ceil(TextW(st, s) / P);

        // 글 한 줄: x = 왼쪽(al 0) · 가운데(1) · 오른쪽 끝(2) · 그림자 = 도트 하나 → 글 폭(도트)
        private float T(float x, float y, string s, GUIStyle st, Color c, int al = 0, bool shadow = true)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            float w = WU(st, s);
            Rect r = RU(al == 0 ? x : al == 1 ? x - w * 0.5f : x - w, y, w + 2f, st.fontSize / P + 3f);
            st.alignment = TextAnchor.UpperLeft;
            if (shadow)
            {
                st.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.75f);
                GUI.Label(new Rect(r.x + P, r.y + P, r.width, r.height), s, st);
            }
            st.normal.textColor = c;
            GUI.Label(r, s, st);
            return w;
        }

        // 칸보다 길면 더 작은 글꼴로
        private float TFit(float x, float y, float w, string s, GUIStyle st, Color c, int al = 0)
        {
            if (st == p11 && WU(st, s) > w) { st = p9; y += 2f; }
            if (st == p9 && WU(st, s) > w) { st = p7; y += 2f; }
            return T(x, y, s, st, c, al);
        }

        // 여러 줄 → 높이(도트)
        // v200 줄바꿈을 낱말 사이에서만 (IMGUI는 한글을 글자마다 끊음: '넘깁니/다.') — 빈칸을 줄바꿈으로 바꿈. 한 낱말이 폭보다 길면 그대로 둠
        private string wordsIn, wordsOut;
        private float wordsW;
        private GUIStyle wordsSt;
        private string Words(string s, GUIStyle one, float w)
        {
            if (string.IsNullOrEmpty(s) || s == wordsIn && w == wordsW && one == wordsSt) return string.IsNullOrEmpty(s) ? s : wordsOut;
            var sb = new System.Text.StringBuilder(s);
            int from = 0, last = -1;
            for (int i = 0; i <= s.Length; i++)
            {
                if (i < s.Length && s[i] != ' ' && s[i] != '\n') continue;
                if (last >= from && WU(one, s.Substring(from, i - from)) > w - 1f) { sb[last] = '\n'; from = last + 1; }
                last = i;
                if (i < s.Length && s[i] == '\n') { from = i + 1; last = -1; }
            }
            wordsIn = s; wordsW = w; wordsSt = one;
            return wordsOut = sb.ToString();
        }

        private float TWrap(float x, float y, float w, string s, GUIStyle st, Color c)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            float h = st.CalcHeight(new GUIContent(s), w * P);
            Rect r = RU(x, y, w, h / P + 2f);
            st.alignment = TextAnchor.UpperLeft;
            st.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.75f);
            GUI.Label(new Rect(r.x + P, r.y + P, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
            return Mathf.Ceil(h / P);
        }

        // ── 큰 숫자 (UiPixels) ──
        private static Texture2D[] bigTex, midTex, titleTex;
        private static int[] bigW, midW, titleW;

        private static Texture2D[] Bake(string[] g, out int[] w)
        {
            var t = new Texture2D[g.Length];
            w = new int[g.Length];
            for (int i = 0; i < g.Length; i++)
            {
                string[] rows = g[i].Split('|');
                w[i] = rows[0].Length;
                int n = Mathf.Max(rows.Length, w[i]);   // 정사각 (왼쪽 위에 맞춤)
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        px[(n - 1 - y) * n + x] = new Color32(255, 255, 255, (byte)(y < rows.Length && x < w[i] && rows[y][x] == '#' ? 255 : 0));
                t[i] = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "UiGlyph" };
                t[i].SetPixels32(px);
                t[i].Apply(false, true);
            }
            return t;
        }

        private static void PxTex()
        {
            if (bigTex != null && bigTex[0] != null) return;
            bigTex = Bake(UiPixels.Big, out bigW);
            midTex = Bake(UiPixels.Mid, out midW);
            titleTex = Bake(UiPixels.Title, out titleW);
        }

        private static int GlyphN(string row0) { int bars = 1; foreach (char c in row0) if (c == '|') bars++; return Mathf.Max(bars, row0.IndexOf('|')); }
        private static int[] bigN, midN;
        private static int[] Sizes(string[] g) { var n = new int[g.Length]; for (int i = 0; i < n.Length; i++) n[i] = GlyphN(g[i]); return n; }

        private void Glyph(float x, float y, Texture2D t, int n, Color c, bool shadow = true)
        {
            Rect r = RU(x, y, n, n);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, c.a * 0.75f);
            if (shadow) GUI.DrawTexture(new Rect(r.x + P, r.y + P, r.width, r.height), t);
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        private static bool NumChar(char c) => c >= '0' && c <= '9' || c == '.' || c == ',' || c == '+' || c == '-' || c == ':' || c == '×';
        private static float Adv(char c, bool big, int w) => c >= '0' && c <= '9' ? (big ? 14f : 10f) : w + (big ? 3f : 2f);

        // 숫자 폭 (앞쪽 숫자 = 큰 도트 · 뒤 단위 = 본문 글꼴)
        private float NumW(string s, bool big)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            PxTex();
            float x = 0f;
            int i = 0;
            for (; i < s.Length && NumChar(s[i]); i++)
            {
                int g = UiPixels.BigChars.IndexOf(s[i] == '×' ? 'x' : s[i]);
                x += Adv(s[i], big, (big ? bigW : midW)[g]);
            }
            if (i < s.Length) x += (i > 0 ? 1f : 0f) + WU(i == 0 ? p11 : p9, s.Substring(i));
            return x;
        }

        // 숫자 그리기: base = 기준선 y(도트) → 폭
        private float Num(float x, float baseY, string s, bool big, Color c, int al = 0, bool shadow = true)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            PxTex();
            if (bigN == null) { bigN = Sizes(UiPixels.Big); midN = Sizes(UiPixels.Mid); }
            float w = NumW(s, big);
            x = Mathf.Round(al == 0 ? x : al == 1 ? x - w * 0.5f : x - w);
            float y = baseY - (big ? UiPixels.BigCap : UiPixels.MidCap) - 1f;
            int i = 0;
            for (; i < s.Length && NumChar(s[i]); i++)
            {
                int g = UiPixels.BigChars.IndexOf(s[i] == '×' ? 'x' : s[i]), gw = (big ? bigW : midW)[g];
                float a = Adv(s[i], big, gw);
                Glyph(x + (s[i] >= '0' && s[i] <= '9' ? Mathf.Floor((a - 2f - gw) * 0.5f) + 1f : 0f), y, (big ? bigTex : midTex)[g], (big ? bigN : midN)[g], c, shadow);
                x += a;
            }
            if (i < s.Length) T(x + (i > 0 ? 1f : 0f), baseY - (i == 0 ? 12f : 10f), s.Substring(i), i == 0 ? p11 : p9, c, 0, shadow);
            return w;
        }

        // ── 도트 그림 (정사각 텍스처) ──
        private static Texture2D scrimUp, scrimTop, scrimSide, ringTex, ringFill;
        private static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        private const int ScrimN = 128;
        private static int RingN = 101;   // 레이더 지름 (도트)
        private float WireU = 140f, MidX = 166f, PicU = 72f, InfoU = 104f, CardU = 174f, BW = 54f, BH = 60f, ImgU = 48f, UH = 32f;   // v141 PxStyles가 화면에 맞춰 정함

        private static Texture2D NewTex(int n, Color32[] px)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "UiPx" };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        private static void PatTex()
        {
            if (scrimUp != null && ringTex != null && ringTex.width == RingN) return;
            // 어둠: 아래(왼쪽)가 진하고 위(오른쪽)로 옅어짐 · 알파 6단계 + 4×4 디더 (PS1처럼 층이 보임)
            byte A(float t, int x, int y) => Q(Mathf.Clamp01(t < 0.5f ? 0.93f : 0.93f * (1f - (t - 0.5f) / 0.5f)), x, y);
            byte Q(float v, int x, int y)
            {
                float a = v * 6f;
                return (byte)(Mathf.Clamp(Mathf.Floor(a + (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f), 0f, 6f) / 6f * 255f);
            }
            var u = new Color32[ScrimN * ScrimN];
            var s = new Color32[ScrimN * ScrimN];
            var o = new Color32[ScrimN * ScrimN];
            for (int y = 0; y < ScrimN; y++)
                for (int x = 0; x < ScrimN; x++)
                {
                    u[y * ScrimN + x] = new Color32(255, 255, 255, A(y / (float)ScrimN, x, y));
                    s[y * ScrimN + x] = new Color32(255, 255, 255, A(x / (float)ScrimN, x, y));
                    o[y * ScrimN + x] = new Color32(255, 255, 255, Q(Mathf.Clamp01(1f - (ScrimN - 1 - y) / 56f), x, y));   // 위에서 56도트
                }
            scrimUp = NewTex(ScrimN, u);
            scrimSide = NewTex(ScrimN, s);
            scrimTop = NewTex(ScrimN, o);
            // 레이더 테 · 바탕
            var g = new Color32[RingN * RingN];
            var f = new Color32[RingN * RingN];
            float h = (RingN - 1) * 0.5f;
            for (int y = 0; y < RingN; y++)
                for (int x = 0; x < RingN; x++)
                {
                    float r = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h));
                    g[y * RingN + x] = new Color32(255, 255, 255, (byte)(r <= h + 0.3f && r > h - 0.7f ? 255 : r <= h * 0.5f + 0.5f && r > h * 0.5f - 0.5f ? 70 : 0));
                    f[y * RingN + x] = new Color32(255, 255, 255, (byte)(r <= h - 0.5f ? 255 : 0));
                }
            ringTex = NewTex(RingN, g);
            ringFill = NewTex(RingN, f);
        }

        private static void Tex(Rect r, Texture t, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        // 아래에서 올라오는 어둠
        private void ScrimBottom(float down, float a = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            PatTex();
            for (float x = 0f; x < VW + 1f; x += ScrimN) Tex(RU(x, VH - ScrimN + down, ScrimN, ScrimN), scrimUp, new Color(Navy.r, Navy.g, Navy.b, a));
        }

        // 위에서 옅게 내려오는 어둠 (레이더 · 위기 글 · 자원이 밝은 배경에 묻히지 않게)
        private void ScrimTop(float a)
        {
            if (Event.current.type != EventType.Repaint) return;
            PatTex();
            for (float x = 0f; x < VW + 1f; x += ScrimN) Tex(RU(x, 0f, ScrimN, ScrimN), scrimTop, new Color(Navy.r, Navy.g, Navy.b, a));
        }

        // 왼쪽에서 나오는 어둠 (메뉴)
        private void ScrimLeft(float a = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            PatTex();
            for (float y = 0f; y < VH + 1f; y += ScrimN) Tex(RU(0f, y, ScrimN * 2f, ScrimN), scrimSide, new Color(Navy.r, Navy.g, Navy.b, a));
        }

        // 가는 막대 (도트 하나 두께) · 끝 눈금
        private void Line01(float x, float y, float w, float v, Color c)
        {
            BoxU(x, y, w, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.28f));
            BoxU(x, y, Mathf.Round(w * Mathf.Clamp01(v)), 1f, c);
        }

        // 오른쪽 화살표 (지금 → 다음) 9 × 7
        private void ArrowU(float x, float y, Color c)
        {
            BoxU(x, y + 3f, 8f, 1f, c);
            for (int i = 0; i < 3; i++) { BoxU(x + 5f + i, y + 1f + i, 1f, 1f, c); BoxU(x + 5f + i, y + 5f - i, 1f, 1f, c); }
        }

        // ── 도는 정팔면체 (고른 메뉴 표시): 작은 3D 선 그림을 매 프레임 도트로 — PS1 메뉴의 돌아가는 물건 ──
        private const int GemN = 19;
        private static Texture2D gemTex;
        private static Color32[] gemPx;
        private int gemFrame = -1;

        private void Gem(float cx, float cy, Color c)
        {
            if (gemTex == null)
            {
                gemTex = new Texture2D(GemN, GemN, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "UiGem" };
                gemPx = new Color32[GemN * GemN];
                gemFrame = -1;
            }
            int fr = Mathf.FloorToInt(Time.unscaledTime * 15f);   // 15장/초 (그 시절처럼 뚝뚝)
            if (fr != gemFrame)
            {
                gemFrame = fr;
                for (int i = 0; i < gemPx.Length; i++) gemPx[i] = new Color32(0, 0, 0, 0);
                float a = fr / 15f * 1.9f, sa = Mathf.Sin(a), ca = Mathf.Cos(a);
                var v = new Vector3[6];
                Vector3[] v0 = { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
                for (int i = 0; i < 6; i++)
                {
                    Vector3 q = v0[i];
                    float x = q.x * ca + q.z * sa, z = -q.x * sa + q.z * ca, y = q.y * 0.94f - z * 0.34f, z2 = q.y * 0.34f + z * 0.94f;
                    float w = 8.4f / (1f + z2 * 0.18f);
                    v[i] = new Vector3(9f + x * w * 0.8f, 9f + y * w, z2);
                }
                for (int i = 2; i < 6; i++)
                {
                    int j = i == 5 ? 2 : i + 1;
                    GemLine(v[0], v[i]); GemLine(v[1], v[i]); GemLine(v[i], v[j]);
                }
                gemTex.SetPixels32(gemPx);
                gemTex.Apply(false, false);
            }
            Tex(RU(cx - 9f, cy - 9f, GemN, GemN), gemTex, c);
        }

        private static void GemLine(Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y))));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                int x = Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t)), y = Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t));
                if (x < 0 || y < 0 || x >= GemN || y >= GemN) continue;
                byte al = (byte)(Mathf.Lerp(a.z, b.z, t) > 0.12f ? 120 : 255);   // 뒤쪽 모서리는 흐리게
                int k = y * GemN + x;
                if (gemPx[k].a < al) gemPx[k] = new Color32(255, 255, 255, al);
            }
        }
    }
}
