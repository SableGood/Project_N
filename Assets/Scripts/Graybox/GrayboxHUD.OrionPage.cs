using UnityEngine;

namespace ProjectN
{
    // v134 OR-10N 역할·강화 창 (사령부 → E): 효과를 그림으로 (사용자 12-24: 업그레이드가 뭐가 뭔지 시각적으로 알려 줄 방법이 필요)
    //  위 = 역할 셋 (고르기 전) 또는 고른 역할 + 전용 강화 · 아래 = 공통 강화 넷 · 단축키는 명령판과 같은 Q W E A S D Z · 닫기 X/Esc
    //  그림 = 실제 모델 그림(적 · 포탑 · OR-10N)에 선·표시를 얹어 그 자리에서 그림
    public partial class GrayboxHUD
    {
        private static string RoleName(OrionKind k) => k == OrionKind.Optic ? "조준 보조" : k == OrionKind.Guard ? "자동 사격" : k == OrionKind.Link ? "집중 사격" : "없음";
        private static string RoleLine(OrionKind k) => k == OrionKind.Optic ? "내 총알이 적 쪽으로 휨" : k == OrionKind.Guard ? "가까운 적을 OR-10N이 직접 쏨" : k == OrionKind.Link ? "찍은 적을 모든 포탑이 먼저 쏨" : "";
        private static readonly Color ArtBg = new Color(0.03f, 0.05f, 0.11f, 1f);

        private void DrawOrionPage(float k)
        {
            float w = Mathf.Round(1010f * k), y0 = Mathf.Round(124f * k), h = Mathf.Min(Mathf.Round(650f * k), cInfo.y - Mathf.Round(24f * k) - y0);
            float x0 = Mathf.Max(Mathf.Round(546f * k), Mathf.Round((Screen.width - w) * 0.5f));
            Rect r = new Rect(x0, y0, w, h);
            Fill(r, new Color(0.024f, 0.04f, 0.094f, 0.97f));
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.45f), Mathf.Max(1f, Mathf.Round(2f * k)));
            uiRects.Add(r);
            float pad = Mathf.Round(20f * k), gap = Mathf.Round(12f * k), x = r.x + pad, iw = r.width - pad * 2f, y = r.y + pad, hh = Mathf.Round(44f * k);
            bool pick = Upgrades.Orion == OrionKind.None;
            Texture ot = TechIcons.Get("ORION");
            if (ot != null) PixelRender.DrawImage(new Rect(x, y, hh, hh), ot);
            const string tt = "OR-10N 업그레이드";   // v196
            Text(new Rect(x + hh + 12f * k, y, iw, hh), tt, head, Color.white, TextAnchor.MiddleLeft);
            if (pick) Text(new Rect(x + hh + 28f * k + TextW(head, tt), y, iw, hh), "역할 하나를 고름 · 이번 판 동안 고정", mid, ChunkCol, TextAnchor.MiddleLeft);
            Rect cr = new Rect(r.xMax - pad - 110f * k, y, 110f * k, hh);
            if (Btn(cr, "닫기 (X)", true, out _, TextAnchor.MiddleCenter)) { cmdPage = 0; return; }
            y += hh + gap;
            float bot = r.yMax - pad, th = Mathf.Round((bot - y - gap) * 0.54f), bh = bot - y - gap - th;
            int i = 0;
            if (pick)
            {
                float cw = Mathf.Floor((iw - gap * 2f) / 3f);
                for (; i < cmds.Count && cmds[i].od != null; i++) RoleCard(new Rect(x + i * (cw + gap), y, cw, th), SlotKeyText[i], cmds[i], k);
            }
            else
            {
                // 고른 역할 (넓게) + 전용 강화
                int own = 0;
                while (own < cmds.Count && cmds[own].up != null && cmds[own].up.OKind != OrionKind.None) own++;
                float cw = Mathf.Floor((iw - gap * own) / (own + 1.15f)), rw = iw - (cw + gap) * own;
                Rect rr = new Rect(x, y, rw, th);
                Fill(rr, new Color(0.08f, 0.11f, 0.19f, 1f));
                Frame(rr, Act, Mathf.Max(2f, Mathf.Round(2f * k)));
                RoleArt(new Rect(rr.x + 4f * k, rr.y + 4f * k, rr.width - 8f * k, rr.height - 84f * k), Upgrades.Orion, k);
                Text(new Rect(rr.x + 14f * k, rr.yMax - 76f * k, rr.width, 38f * k), RoleName(Upgrades.Orion), head, Accent, TextAnchor.MiddleLeft);
                Text(new Rect(rr.x + 14f * k, rr.yMax - 38f * k, rr.width, 28f * k), RoleLine(Upgrades.Orion), lab, Color.white, TextAnchor.MiddleLeft);
                for (; i < own; i++) UpCard(new Rect(x + rw + gap + i * (cw + gap), y, cw, th), SlotKeyText[i], cmds[i], k);
            }
            y += th + gap;
            int n = 0;
            for (int q = i; q < cmds.Count && q < 7; q++) if (cmds[q].up != null) n++;
            float uw = n > 0 ? Mathf.Floor((iw - gap * (n - 1)) / n) : iw;
            for (int q = 0; q < n; q++) UpCard(new Rect(x + q * (uw + gap), y, uw, bh), SlotKeyText[i + q], cmds[i + q], k);
        }

        // 누를 수 있는 카드 바탕 → 눌렀으면 true
        private bool Card(Rect r, Cmd c, float k)
        {
            bool hov = r.Contains(Event.current.mousePosition), ok = c.enabled;
            Fill(r, new Color(0.055f, 0.078f, 0.14f, 1f));
            if (ok && hov) Fill(r, new Color(Act.r, Act.g, Act.b, 0.16f));
            Frame(r, hov && ok ? Act : new Color(Accent.r, Accent.g, Accent.b, ok ? 0.5f : 0.16f), Mathf.Max(1f, Mathf.Round((hov && ok ? 3f : 2f) * k)));
            if (hov && Event.current.type == EventType.Repaint) hoverBtn = r;
            return ok && c.act != null && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private void KeyBadge(float x, float y, string key, bool ok, float k)
        {
            float s = Mathf.Round(30f * k);
            Rect r = new Rect(x, y, s, s);
            Fill(r, ok ? Act : new Color(0.3f, 0.34f, 0.42f));
            Text(r, key, mid, InkOn, TextAnchor.MiddleCenter, false);
        }

        // 비용 (모자라거나 막히면 빨강)
        private void PriceLine(Rect r, Cmd c)
        {
            bool full = c.why == "최고 단계";
            Text(r, full ? "최고 단계" : c.why != null && !c.why.StartsWith("He-3") ? c.why : $"He-3 {c.cost}", mid, full ? Accent : c.why != null ? Threat : LoadCol, TextAnchor.MiddleLeft);
        }

        private void RoleCard(Rect r, string key, Cmd c, float k)
        {
            bool hit = Card(r, c, k);
            float m = Mathf.Round(4f * k), foot = Mathf.Round(112f * k);
            RoleArt(new Rect(r.x + m, r.y + m, r.width - m * 2f, r.height - foot), c.od.Kind, k);
            KeyBadge(r.x + 12f * k, r.y + 12f * k, key, c.enabled, k);
            float y = r.yMax - foot + m, x = r.x + 14f * k;
            Text(new Rect(x, y + 2f * k, r.width, 38f * k), RoleName(c.od.Kind), head, Color.white, TextAnchor.MiddleLeft);
            Text(new Rect(x, y + 40f * k, r.width, 26f * k), RoleLine(c.od.Kind), lab, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleLeft);
            PriceLine(new Rect(x, y + 68f * k, r.width, 32f * k), c);
            if (hit) { Sfx.Play("ui.click"); c.act(); }
        }

        private void UpCard(Rect r, string key, Cmd c, float k)
        {
            bool hit = Card(r, c, k);
            UpgradeDef u = c.up;
            int lv = Upgrades.Lv(u.Code);
            bool max = lv >= u.Max;
            float m = Mathf.Round(4f * k), foot = Mathf.Round(118f * k);
            UpArt(new Rect(r.x + m, r.y + m, r.width - m * 2f, r.height - foot), u.Code, k);
            KeyBadge(r.x + 12f * k, r.y + 12f * k, key, c.enabled, k);
            // 단계 칸 (오른쪽 위)
            float ps = Mathf.Round(12f * k);
            for (int i = 0; i < u.Max; i++) Fill(new Rect(r.xMax - 12f * k - (u.Max - i) * (ps + 4f * k), r.y + 14f * k, ps, ps), i < lv ? Accent : new Color(1f, 1f, 1f, 0.22f));
            float y = r.yMax - foot + m, x = r.x + 12f * k, w = r.width - 24f * k;
            FitLeft(new Rect(x, y, w, 30f * k), u.Name, mid, Color.white);
            if (lv > 0) FitLeft(new Rect(x, y + 30f * k, w, 24f * k), "지금 " + u.Effect[lv - 1], lab, new Color(1f, 1f, 1f, 0.6f));
            if (!max) FitLeft(new Rect(x, y + (lv > 0 ? 52f : 42f) * k, w, 24f * k), (lv > 0 ? "→ " : "") + u.Effect[lv], lab, Accent);
            PriceLine(new Rect(x, y + 78f * k, w, 30f * k), c);
            if (hit) { Sfx.Play("ui.click"); c.act(); }
        }

        // ── 그림 조각 ──
        private static void Img(string code, Vector2 c, float s, float a = 1f)
        {
            Texture t = code == "ORION" || code.StartsWith("TR") ? TechIcons.Get(code) : TechIcons.ForEnemy(code);
            Rect r = new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s);
            if (t == null && (code == "EN07" || code == "EN08" || code == "EN09")) { Pict(code, c, s, a); return; }   // v139 아직 못 찍은 새 적
            if (t == null) { Fill(new Rect(c.x - s * 0.2f, c.y - s * 0.2f, s * 0.4f, s * 0.4f), code.StartsWith("EN") ? EnemyCol : MenuText); return; }
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            PixelRender.DrawImage(r, t);
            GUI.color = old;
        }

        // 모형 그림이 없을 때 쓰는 간단한 모양: 궤도 포대 · 얼음 조각
        private static void Pict(string code, Vector2 c, float s, float a)
        {
            void B(float x, float y, float w, float h, Color q) => Fill(new Rect(c.x + x * s, c.y + y * s, w * s, h * s), new Color(q.r, q.g, q.b, a));
            if (code == "EN07")
            {
                Color hull = new Color(0.66f, 0.72f, 0.78f), dark = new Color(0.36f, 0.4f, 0.46f), red = new Color(0.86f, 0.4f, 0.34f);
                B(-0.34f, -0.1f, 0.68f, 0.26f, dark);
                B(-0.12f, -0.24f, 0.24f, 0.56f, hull);
                B(-0.18f, -0.16f, 0.36f, 0.07f, red); B(-0.18f, 0.16f, 0.36f, 0.07f, red);
                B(-0.16f, -0.42f, 0.32f, 0.18f, hull); B(0.16f, -0.38f, 0.26f, 0.05f, dark); B(0.16f, -0.31f, 0.26f, 0.05f, dark);
                B(-0.08f, 0.32f, 0.16f, 0.12f, new Color(1f, 0.6f, 0.25f));
                return;
            }
            if (code == "EN09")   // v148 공성함
            {
                Color hull = new Color(0.66f, 0.72f, 0.78f), dark = new Color(0.36f, 0.4f, 0.46f), red = new Color(0.86f, 0.4f, 0.34f);
                B(-0.4f, -0.05f, 0.82f, 0.1f, dark); B(0.36f, -0.08f, 0.07f, 0.16f, red);
                B(-0.36f, -0.24f, 0.46f, 0.17f, hull); B(-0.36f, 0.08f, 0.46f, 0.17f, hull); B(0.02f, -0.25f, 0.04f, 0.5f, red);
                B(-0.3f, -0.34f, 0.12f, 0.1f, hull); B(-0.43f, -0.22f, 0.07f, 0.13f, new Color(1f, 0.6f, 0.25f)); B(-0.43f, 0.1f, 0.07f, 0.13f, new Color(1f, 0.6f, 0.25f));
                return;
            }
            Color ice = new Color(0.8f, 0.88f, 0.96f), mid = new Color(0.58f, 0.68f, 0.8f), low = new Color(0.36f, 0.45f, 0.58f);
            B(-0.3f, -0.3f, 0.5f, 0.6f, mid); B(-0.42f, -0.16f, 0.84f, 0.36f, mid); B(-0.16f, -0.42f, 0.3f, 0.84f, mid);
            B(-0.36f, -0.12f, 0.3f, 0.2f, ice); B(-0.24f, -0.34f, 0.26f, 0.28f, ice); B(-0.08f, -0.08f, 0.16f, 0.14f, ice);
            B(0.12f, 0.1f, 0.24f, 0.12f, low); B(-0.06f, 0.24f, 0.22f, 0.14f, low);
        }

        private static void Lock(Vector2 c, float s, Color col, float t) => Corners(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), col, t, s * 0.28f);

        // 왼쪽에서 표적으로 흘러가는 탄 (움직임)
        private static void Shots(Vector2 a, Vector2 b, Color c, float t, int n = 3)
        {
            Vector2 d = b - a;
            for (int i = 0; i < n; i++)
            {
                float u = Mathf.Repeat(Time.unscaledTime * 0.9f + i / (float)n, 1f);
                Seg(a + d * u, a + d * Mathf.Min(1f, u + 0.12f), c, t);
            }
        }

        private void RoleArt(Rect r, OrionKind kind, float k)
        {
            Fill(r, ArtBg);
            float s = Mathf.Min(r.height * 0.62f, r.width * 0.3f), t = Mathf.Max(1f, 2f * k);
            Vector2 P(float u, float v) => new Vector2(r.x + r.width * u, r.y + r.height * v);
            switch (kind)
            {
                case OrionKind.Optic:   // 휘는 탄 (점선 = 겨눈 곳)
                {
                    Vector2 a = P(0.08f, 0.86f), e = P(0.76f, 0.36f), straight = P(0.86f, 0.74f);
                    for (int i = 0; i < 12; i += 2) Seg(Vector2.Lerp(a, straight, i / 12f), Vector2.Lerp(a, straight, (i + 1) / 12f), new Color(1f, 1f, 1f, 0.3f), t * 0.6f);
                    Vector2 c = P(0.52f, 0.78f), q = a;
                    float head01 = Mathf.Repeat(Time.unscaledTime * 0.7f, 1.3f);
                    for (int i = 1; i <= 16; i++)
                    {
                        float u = i / 16f;
                        Vector2 n = Vector2.Lerp(Vector2.Lerp(a, c, u), Vector2.Lerp(c, e, u), u);
                        Seg(q, n, new Color(AssistCol.r, AssistCol.g, AssistCol.b, Mathf.Abs(u - head01) < 0.12f ? 1f : 0.45f), t);
                        q = n;
                    }
                    Img("EN01", e, s);
                    Lock(e, s * 1.05f, AssistCol, t);
                    break;
                }
                case OrionKind.Guard:   // OR-10N이 직접 쏨
                {
                    Vector2 o = P(0.2f, 0.56f), e1 = P(0.76f, 0.28f), e2 = P(0.84f, 0.72f);
                    Shots(o + new Vector2(s * 0.45f, -s * 0.1f), e1, Accent, t);
                    Shots(o + new Vector2(s * 0.45f, s * 0.05f), e2, Accent, t);
                    Img("ORION", o, s * 1.25f);
                    Img("EN01", e1, s * 0.75f);
                    Img("EN01", e2, s * 0.75f);
                    break;
                }
                case OrionKind.Link:   // 포탑 셋이 한 표적
                {
                    Vector2 e = P(0.5f, 0.3f);
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 g = P(0.17f + 0.33f * i, 0.8f);
                        Shots(g + new Vector2(0f, -s * 0.25f), e, ShotCol, t, 2);
                        Img(i == 1 ? "TR020" : i == 0 ? "TR010" : "TR030", g, s * 0.72f);
                    }
                    Img("EN03", e, s * 0.9f);
                    Lock(e, s * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f)), LinkCol, t * 1.3f);
                    break;
                }
            }
        }

        private void UpArt(Rect r, string code, float k)
        {
            Fill(r, ArtBg);
            float s = Mathf.Min(r.height * 0.66f, r.width * 0.42f), t = Mathf.Max(1f, 1.8f * k);
            Vector2 P(float u, float v) => new Vector2(r.x + r.width * u, r.y + r.height * v);
            Vector2 c = P(0.5f, 0.52f), e = P(0.74f, 0.52f), l = P(0.14f, 0.52f);
            switch (code)
            {
                case "OP_ASSIST":   // 휘는 범위 = 벌어지는 부채
                    MakeTex();
                    RotTex(new Rect(l.x - r.width * 0.62f, l.y - r.width * 0.62f, r.width * 1.24f, r.width * 1.24f), wedgeTex, 90f, new Color(AssistCol.r, AssistCol.g, AssistCol.b, 0.18f));
                    Seg(l, e, AssistCol, t);
                    Img("EN01", e, s * 0.8f);
                    break;
                case "OP_TRACK":   // 표식
                    Img("EN02", c, s);
                    Lock(c, s, ChunkCol, t);
                    Text(new Rect(c.x + s * 0.55f, c.y - s * 0.5f, 100f * k, 30f * k), "피해 ↑", mid, ChunkCol, TextAnchor.MiddleLeft);
                    break;
                case "DF_GUN":   // 더 자주
                    Shots(P(0.36f, 0.46f), e, Accent, t, 5);
                    Img("ORION", P(0.22f, 0.54f), s);
                    Img("EN01", e, s * 0.7f);
                    break;
                case "DF_AP":   // 굵은 탄이 판을 뚫음
                    Fill(new Rect(c.x - 6f * k, r.y + r.height * 0.16f, 12f * k, r.height * 0.7f), new Color(0.45f, 0.5f, 0.55f));
                    Fill(new Rect(c.x - 6f * k, c.y - 9f * k, 12f * k, 18f * k), ArtBg);
                    Fill(new Rect(c.x - r.width * 0.28f, c.y - 5f * k, r.width * 0.52f, 10f * k), ChunkCol);
                    Fill(new Rect(c.x + r.width * 0.24f, c.y - 8f * k, 16f * k, 16f * k), Color.white);
                    break;
                case "LK_MARK":
                    Img("EN03", c, s);
                    Lock(c, s * 1.05f, LinkCol, t * 1.4f);
                    Lock(c, s * 1.35f, new Color(LinkCol.r, LinkCol.g, LinkCol.b, 0.4f), t);
                    break;
                case "LK_PATH":   // 다가오는 길
                    for (int i = 0; i < 8; i += 2) Seg(Vector2.Lerp(e, l, i / 8f), Vector2.Lerp(e, l, (i + 1) / 8f), PathCol, t);
                    Img("EN01", e, s * 0.8f);
                    Fill(new Rect(l.x - 9f * k, l.y - 9f * k, 18f * k, 18f * k), Accent);
                    break;
                case "OR_SCAN":   // 약점
                {
                    Img("EN04", c, s * 1.1f);
                    float q = s * (0.32f + 0.05f * Mathf.Sin(Time.unscaledTime * 6f));
                    Vector2 wk = c + new Vector2(s * 0.3f, -s * 0.05f);
                    Lock(wk, q, WeakCol, t * 1.2f);
                    Fill(new Rect(wk.x - 3f * k, wk.y - 3f * k, 6f * k, 6f * k), WeakCol);
                    break;
                }
                case "OR_LOCK":   // 더 멀리
                    for (int i = 0; i < 10; i += 2) Seg(Vector2.Lerp(l, e, i / 10f), Vector2.Lerp(l, e, (i + 1) / 10f), new Color(1f, 1f, 1f, 0.45f), t * 0.7f);
                    Fill(new Rect(l.x - 5f * k, l.y - 5f * k, 10f * k, 10f * k), HelmCol);
                    Img("EN02", e, s * 0.7f);
                    Lock(e, s * 0.8f, HelmCol, t);
                    break;
                case "OR_RADAR":   // 넓어지는 원
                {
                    float q = r.height * 0.86f, u = 0.55f + 0.45f * Mathf.Repeat(Time.unscaledTime * 0.5f, 1f);
                    Disc(new Rect(c.x - q * 0.5f, c.y - q * 0.5f, q, q), new Color(Accent.r, Accent.g, Accent.b, 0.16f));
                    Disc(new Rect(c.x - q * 0.5f * u, c.y - q * 0.5f * u, q * u, q * u), new Color(Accent.r, Accent.g, Accent.b, 0.14f));
                    Disc(new Rect(c.x - q * 0.24f, c.y - q * 0.24f, q * 0.48f, q * 0.48f), new Color(Accent.r, Accent.g, Accent.b, 0.22f));
                    float d = Mathf.Round(7f * k);
                    foreach (Vector2 p in new[] { new Vector2(-0.34f, -0.18f), new Vector2(0.3f, -0.28f), new Vector2(0.22f, 0.3f) }) Fill(new Rect(c.x + p.x * q - d * 0.5f, c.y + p.y * q - d * 0.5f, d, d), EnemyCol);
                    Fill(new Rect(c.x - d * 0.5f, c.y - d * 0.5f, d, d), Color.white);
                    break;
                }
                case "OR_FORE":   // 다음 습격 카드가 미리 보임
                {
                    Rect b = new Rect(r.x + r.width * 0.14f, c.y - 24f * k, r.width * 0.72f, 48f * k);
                    Fill(b, CardBg);
                    Fill(new Rect(b.x, b.y, b.width, 3f * k), EnemyCol);
                    MakeTex();
                    RotTex(new Rect(b.x + 8f * k, b.y + 10f * k, 28f * k, 28f * k), arrowTex, 180f, EnemyCol);
                    Img("EN01", new Vector2(b.center.x, b.center.y + 2f * k), 38f * k);
                    Text(new Rect(b.x, b.y, b.width - 8f * k, b.height), "0:34", mid, Color.white, TextAnchor.MiddleRight);
                    break;
                }
                default:
                {
                    float px = Mathf.Max(2f, Mathf.Round(5f * k));
                    Icon(9, c.x - px * 3.5f, c.y - px * 3.5f, px, Accent);
                    break;
                }
            }
        }
    }
}
