using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v135 메뉴 다시 (사용자 12-24: 메뉴 디자인·시인성 · 노드가 확실히 보이게 · 플레이 방식을 그림으로)
    //  메인 메뉴 = 제목 + 글 목록 (v138 · 캠페인·멀티플레이는 '준비 중'으로 그대로) · 모함 = 왼쪽 목록 (v141)
    //  성도 = 고른 행성이 크게, 노드(위성)가 이름과 함께 둘레에 · 작전 창 = 플레이 방식 그림 4칸 + 적 그림 한 줄 + 큰 출격 버튼
    public partial class GrayboxHUD
    {
        private static readonly Color MenuInk = new Color(0.03f, 0.045f, 0.09f, 0.95f);
        private static readonly Color MenuEdge = new Color(0.36f, 0.41f, 0.5f, 1f);
        private static readonly Dictionary<string, Texture2D> planetTex = new Dictionary<string, Texture2D>();
        private readonly float[] planetGrow = new float[8];   // 고른 행성이 커지는 정도 (0~1)

        // 큰 메뉴 버튼: main = 주황으로 채움 (한 화면에 하나)
        private bool MenuBtn(Rect r, string text, bool enabled, bool main, GUIStyle st, string tag, float k, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            bool hov = enabled && r.Contains(Event.current.mousePosition);
            Color bg = main && enabled ? (hov ? Color.Lerp(Act, Color.white, 0.3f) : Act) : hov ? new Color(0.11f, 0.14f, 0.23f, 0.97f) : new Color(MenuInk.r, MenuInk.g, MenuInk.b, enabled ? 0.95f : 0.72f);
            Fill(r, bg);
            if (!(main && enabled)) Frame(r, hov ? Accent : new Color(MenuEdge.r, MenuEdge.g, MenuEdge.b, enabled ? 1f : 0.45f), Mathf.Max(1f, Mathf.Round(2f * k)));
            Color tc = main && enabled ? InkOn : !enabled ? new Color(1f, 1f, 1f, 0.42f) : hov ? Accent : Color.white;
            float p = anchor == TextAnchor.MiddleLeft ? Mathf.Round(26f * k) : 0f;
            Text(new Rect(r.x + p, r.y, r.width - p * 2f, r.height), text, st, tc, anchor, !(main && enabled));
            if (tag != null) Text(new Rect(r.x, r.y, r.width - 22f * k, r.height), tag, lab, main && enabled ? new Color(InkOn.r, InkOn.g, InkOn.b, 0.75f) : new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleRight, false);
            if (hov && Event.current.type == EventType.Repaint) hoverBtn = r;
            bool hit = enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (hit) Sfx.Play("ui.click");
            return hit;
        }

        // ── 메인 메뉴 (v138 시안 B): 제목 + 글 목록 · 고른 줄 앞에서 도는 정팔면체 (왼쪽 끝에서 테더로 이어짐) ──
        //  v200 첫 화면(게임 시작 · 옵션 · 게임 종료)과 메인 메뉴가 같은 그림을 씀 — 저장소 바꾸기는 메인 메뉴에서 빼고 Esc(한 칸 앞)로
        private int titleSel = 1;
        private static readonly int[] StartItems = { 6, 3, 4 }, TitleItems = { 1, 2, 3, 7 };   // v209 게임 모드 선택 = 게임 종료 대신 메인메뉴로
        private static int[] TitleIds => GameFlow.Screen == FlowScreen.Start ? StartItems : TitleItems;

        private void DrawTitle(float k)
        {
            bool first = GameFlow.Screen == FlowScreen.Start;
            if (System.Array.IndexOf(TitleIds, titleSel) < 0) titleSel = TitleIds[0];
            ScrimLeft(0.85f);
            const float X = 48f;
            PxTex();
            // 제목: 도트 줄마다 조금씩 흔들림 없이 또렷하게 · 그림자만
            float tx = X, ty0 = Mathf.Round(VH * 0.2f);   // v141 제목과 목록을 가까이
            for (int i = 0; i < titleTex.Length; i++)
            {
                if (i == titleTex.Length - 1) tx += 9f;   // Project ␣ N
                Glyph(tx, ty0, titleTex[i], Mathf.Max(titleW[i], TitleRows), Ivory);
                tx += titleW[i] + 4f;
            }
            float y = ty0 + TitleRows + (VH >= 440f ? 48f : 30f);
            bool Item(int id, string text, bool ok, bool main, string note)
            {
                GUIStyle st = main ? p14 : p9;
                float h = main ? 26f : 20f, th = main ? 15f : 10f, w = WU(st, text);
                Rect r = RU(X - 6f, y, Mathf.Max(120f, w + 12f), h);
                if (ok && !menuOptions && r.Contains(Event.current.mousePosition)) { titleSel = id; if (Event.current.type == EventType.Repaint) hoverBtn = r; }
                bool sel = ok && titleSel == id;
                float ty = y + Mathf.Floor((h - th) * 0.5f);
                T(X, ty, text, st, !ok ? new Color(Soft.r, Soft.g, Soft.b, 0.6f) : sel ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.72f));
                if (note != null) T(X + w + 8f, ty + th - 8f, note, p7, new Color(Soft.r, Soft.g, Soft.b, 0.6f));
                if (sel)
                {
                    float cy = y + Mathf.Floor(h * 0.5f);
                    BoxU(0f, cy, 20f, 1f, Act);
                    Gem(29f, cy, Act);
                }
                y += h;
                bool hit = ok && GUI.Button(r, GUIContent.none, GUIStyle.none);
                if (hit) Sfx.Play("ui.click");
                return hit;
            }
            if (first) { if (Item(6, "게임 시작", true, true, null) && !menuOptions) OpenSlots(); }
            else
            {
                Item(0, "캠페인", false, false, "준비 중");
                if (Item(1, "싱글플레이", true, true, null) && !menuOptions) GameFlow.Show(FlowScreen.Mothership);   // v191 저장소는 이미 골랐음
                if (Item(2, "멀티플레이", true, false, null) && !menuOptions) OpenMulti();
            }
            if (Item(3, "옵션", true, false, null)) menuOptions = !menuOptions;
            if (first) { if (Item(4, "게임 종료", true, false, null)) GameFlow.Quit(); }
            else if (Item(7, "메인메뉴로", true, false, null) && !menuOptions) GameFlow.Show(FlowScreen.Start);   // v209
            // v191 지금 유저 (오른쪽 위)
            if (!menuOptions && !first)   // v200 Esc = 저장소 고르기로
            {
                Hint(X, VH - 28f, "Esc", "저장소");
                if (GUI.Button(RU(X - 3f, VH - 32f, HintW("Esc", "저장소") + 6f, 18f), GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); OpenSlots(); }
            }
            if (!menuOptions && !first && Save.Ready)
            {
                T(VW - 13f, 13f, Save.Name, p11, Ivory, 2);
                T(VW - 13f, 30f, $"저장소 {Save.Slot + 1}  ·  별 {NodeStars.Total}/{NodeStars.Max}  ·  모함 He-3 {GameFlow.Bank:N0}", p7, Soft, 2);
                string warn = Save.Notice ?? (SaveVault.LastError != null ? "저장하지 못함 · " + SaveVault.LastError : null);
                if (warn != null) T(VW - 13f, 42f, warn, p7, Threat, 2);
            }
            T(VW - 13f, VH - 19f, BuildInfo.Version, p7, new Color(Soft.r, Soft.g, Soft.b, 0.8f), 2);

            if (menuOptions) DrawMenuOptions(new Rect(200f * P, Screen.height * 0.08f, Screen.width - 216f * P, Screen.height * 0.84f), k);
        }
        private const int TitleRows = 43;   // UiPixels.Title 줄 수

        // 위·아래 = 고르기 · Enter = 누르기 (MenuUpdate에서)
        private void TitleKeys()
        {
            int d = (GB.Pressed(UnityEngine.InputSystem.Key.DownArrow) || GB.Pressed(UnityEngine.InputSystem.Key.S) ? 1 : 0) - (GB.Pressed(UnityEngine.InputSystem.Key.UpArrow) || GB.Pressed(UnityEngine.InputSystem.Key.W) ? 1 : 0);
            if (d == 0) return;
            int[] ok = TitleIds;
            int i = System.Array.IndexOf(ok, titleSel);
            titleSel = ok[Mathf.Clamp((i < 0 ? 0 : i) + d, 0, ok.Length - 1)];
            Sfx.Play("ui.hover");
        }

        private void TitleEnter()
        {
            Sfx.Play("ui.click");
            if (titleSel == 3) menuOptions = true;
            else if (titleSel == 4) GameFlow.Quit();
            else if (titleSel == 2) OpenMulti();
            else if (titleSel == 6) OpenSlots();
            else if (titleSel == 7) GameFlow.Show(FlowScreen.Start);
            else GameFlow.Show(FlowScreen.Mothership);
        }

        // ── 모함 왼쪽 시설 목록 → 오른쪽 끝 x (px) ──
        //  v141 사용자(12-25): 위 가로 탭은 시인성·편의성이 나쁨 → 왼쪽으로 · 메인 메뉴와 같은 글 목록(고른 줄 = 도는 정팔면체) + 아래에 모함 옆모습 (지금 있는 방이 깜빡 · 점을 눌러도 감)
        private const float NavU = 150f;
        private static readonly Vector3[] TabSpot = { Mothership.Holo, Mothership.Seat, Mothership.WeaponSpot, Mothership.SuitHang, Mothership.TunnelMid, Mothership.Holo + new Vector3(0f, -8f, -14f), new Vector3(0f, 6f, 92f) };
        private static readonly int[] NavOrder = { 0, 6, 1, 2, 3, 4, 5 };   // v146 모함은 미션 출격 다음

        private void GoTab(int i)
        {
            if (i == shipTab) return;
            Sfx.Play("ui.click");
            listSel = 0;
            MenuTurn.Reset();
            shipTab = i;
        }

        private float ShipNav()
        {
            BoxU(0f, 0f, NavU, VH, new Color(Navy.r, Navy.g, Navy.b, 0.9f));
            BoxU(NavU, 0f, 1f, VH, new Color(Ivory.r, Ivory.g, Ivory.b, 0.22f));
            const float X = 32f;
            bool tall = VH >= 440f;
            float y = tall ? 22f : 12f;
            T(12f, y, Mothership.ShipName, p14, Ivory);
            T(NavU - 12f, y + 6f, Save.Name, p7, Soft, 2);   // v191 유저 이름
            y += 21f;
            T(12f, y + 2f, "모함 He-3", p7, Soft);
            T(NavU - 12f, y, GameFlow.Bank.ToString("N0"), p9, Ivory, 2);
            y += tall ? 32f : 20f;
            Vector2 mp = Event.current.mousePosition;
            int hovTab = -1;
            float rh = tall ? 27f : 22f;
            foreach (int i in NavOrder)
            {
                Rect r = RU(0f, y, NavU, rh);
                bool on = shipTab == i, hov = r.Contains(mp);
                float cy = y + Mathf.Floor(rh * 0.5f);
                if (on)
                {
                    BoxU(0f, y, NavU, rh, new Color(Act.r, Act.g, Act.b, 0.14f));
                    BoxU(0f, cy, 6f, 1f, Act);
                    Gem(16f, cy, Act);
                }
                else if (hov) { hovTab = i; BoxU(0f, y, NavU, rh, new Color(1f, 1f, 1f, 0.06f)); if (Event.current.type == EventType.Repaint) hoverBtn = r; }
                T(X, cy - 6f, ShipTabs[i], p11, on || hov ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.72f));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) GoTab(i);
                y += rh;
            }
            // 모함 옆모습
            Texture vt = TechIcons.ForVessel();
            const float S = TechIcons.VesselSize;
            float vx = Mathf.Floor((NavU - S) * 0.5f), vc = VH - (tall ? 108f : 74f), vy = vc - S * 0.5f;
            if (vt != null)
            {
                Rect vr = RU(vx, vy, S, S);
                Pic(vr, vt, 1f);
                int near = -1;
                float best = 9f * P;
                if (vr.Contains(mp))
                    for (int i = 0; i < TabSpot.Length; i++)
                    {
                        Vector2 q = TechIcons.VesselPoint(TabSpot[i]);
                        float d = Vector2.Distance(mp, new Vector2(vr.x + q.x * vr.width, vr.y + q.y * vr.height));
                        if (d < best) { best = d; near = i; }
                    }
                if (near >= 0 && near != shipTab) hovTab = near;
                for (int i = 0; i < TabSpot.Length; i++)
                {
                    Vector2 q = TechIcons.VesselPoint(TabSpot[i]);
                    float px = Mathf.Round(vx + q.x * S), py = Mathf.Round(vy + q.y * S);
                    bool on = i == shipTab, hv = i == hovTab;
                    if (on)
                    {
                        float g = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f ? 4f : 3f;   // 깜빡이는 네모 테
                        Frame(RU(px - g, py - g, g * 2f + 1f, g * 2f + 1f), Act, P);
                    }
                    BoxU(px - 1f, py - 1f, 3f, 3f, on ? Act : hv ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.55f));
                }
                if (near >= 0 && GUI.Button(new Rect(mp.x - 6f * P, mp.y - 6f * P, 12f * P, 12f * P), GUIContent.none, GUIStyle.none)) GoTab(near);
            }
            T(NavU * 0.5f, vc + (tall ? 34f : 26f), ShipDecks[Mathf.Clamp(hovTab >= 0 ? hovTab : shipTab, 0, ShipDecks.Length - 1)], p7, hovTab >= 0 ? Ivory : Soft, 1);
            // 메인 메뉴
            float by = VH - 28f;
            Rect br = RU(0f, by - 6f, tall || ShipWalk.Away ? NavU : 74f, 24f);
            bool bh = br.Contains(mp);
            if (bh && Event.current.type == EventType.Repaint) hoverBtn = br;
            T(12f, by + 2f, "Esc", p7, Act);
            T(X, by, ShipWalk.Away ? "걷던 곳으로" : "모드 선택", p9, bh ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.72f));
            if (GUI.Button(br, GUIContent.none, GUIStyle.none)) { if (ShipWalk.Away) ShipWalk.Enter(shipTab); else { Sfx.Play("ui.click"); GameFlow.Show(FlowScreen.Title); } }
            // v149 모함 안 걷기 (좁은 화면은 저장소와 한 줄에)
            if (tall && !ShipWalk.Away) WalkRow(0f, by - 28f, NavU, 20f, "모함 안 걷기");
            else if (!tall && !ShipWalk.Away) WalkRow(74f, by - 6f, NavU - 74f, 24f, "걷기");
            return (NavU + 1f) * P;
        }

        // 도트 행성: 왼쪽(태양)에서 빛 · 명암 네 단계 · 위도 띠
        private static Texture2D PlanetImg(PlanetNode p)
        {
            if (planetTex.TryGetValue(p.Id, out Texture2D tx) && tx != null) return tx;
            const int N = 72;
            tx = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Planet_" + p.Id };
            var px = new Color32[N * N];
            float h = (N - 1) * 0.5f, seed = p.Au * 3.7f;
            Vector3 light = new Vector3(-0.8f, 0.28f, 0.53f).normalized;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - h) / h, dy = (y - h) / h, r2 = dx * dx + dy * dy;
                    if (r2 > 1f) { px[y * N + x] = new Color32(0, 0, 0, 0); continue; }
                    var nrm = new Vector3(dx, dy, Mathf.Sqrt(1f - r2));
                    float l = Vector3.Dot(nrm, light) + (((x + y) & 1) == 0 ? 0.05f : -0.05f);   // 바둑판 디더
                    float s = l < 0.02f ? 0.16f : l < 0.3f ? 0.45f : l < 0.62f ? 0.75f : 1f;
                    float band = Mathf.PerlinNoise(seed, (dy + dx * 0.12f) * 5f + seed) * 0.34f + 0.8f;
                    Color c = p.Col * (s * band);
                    px[y * N + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 255);
                }
            tx.SetPixels32(px);
            tx.Apply(false, true);
            planetTex[p.Id] = tx;
            return tx;
        }

        // 행성 자리 (칸 안 비율): 목성 · 토성 · 천왕성 · 해왕성 · 명왕성 (v148)
        private static readonly Vector2[] PlanetPos = { new Vector2(0.24f, 0.32f), new Vector2(0.36f, 0.76f), new Vector2(0.53f, 0.31f), new Vector2(0.66f, 0.68f), new Vector2(0.84f, 0.29f) };

        // v178 고른 행성의 노드 자리를 비켜 줌 (둘레 넷이 옆 행성과 겹치지 않게)
        private Vector2 SpotOf(Rect r, int i, float k)
        {
            Vector2 At(int n) => new Vector2(r.x + r.width * PlanetPos[n].x, r.y + r.height * PlanetPos[n].y);
            Vector2 c = At(i);
            float need = 330f * k;
            for (int j = 0; j < Planets.Length; j++)
            {
                if (j == i || planetGrow[j] <= 0f) continue;
                Vector2 d = c - At(j);
                float m = d.magnitude;
                if (m < need) c += d / Mathf.Max(1f, m) * (need - m) * Smooth01(planetGrow[j]);
            }
            return new Vector2(Mathf.Clamp(c.x, r.x + 60f * k, r.xMax - 60f * k), Mathf.Clamp(c.y, r.y + 110f * k, r.yMax - 100f * k));
        }

        // ── 성도 ──
        private void DrawStarMap(Rect r, float k)
        {
            // v085 고른 행성을 함교 홀로그램에도 (색 · 고리 · 노드)
            PlanetNode hp = Planets[Mathf.Clamp(planetSel, 0, Planets.Length - 1)];
            MenuHolo.Col = hp.Col; MenuHolo.Ring = hp.Ring; MenuHolo.Nodes = hp.Nodes.Length; MenuHolo.Sel = nodeSel;
            Fill(r, new Color(0.02f, 0.035f, 0.045f, 0.93f));
            Frame(r, MenuEdge, Mathf.Max(1f, Mathf.Round(2f * k)));
            Text(new Rect(r.x + 24f * k, r.y + 14f * k, r.width, 44f * k), "목적지", head, Color.white, TextAnchor.MiddleLeft);
            float sx = r.x + 24f * k + TextW(head, "목적지") + 30f * k;   // v181 모은 별
            StarGem(new Vector2(sx, r.y + 37f * k), 9f * k, true, Act);
            Text(new Rect(sx + 18f * k, r.y + 14f * k, 200f * k, 46f * k), $"{NodeStars.Total} / {NodeStars.Max}", mid, LoadCol, TextAnchor.MiddleLeft);
            if (NodeStars.CanOpenAll)
            {
                const string ot = "시험용 · 모두 열기";
                float ow = TextW(lab, ot) + 24f * k;
                if (Btn(new Rect(r.xMax - ow - 20f * k, r.yMax - 52f * k, ow, 34f * k), ot, true, out _, TextAnchor.MiddleCenter, NodeStars.OpenAll)) NodeStars.OpenAll = !NodeStars.OpenAll;
            }
            // 별 (늘 같은 자리)
            float sd = Mathf.Max(1f, Mathf.Round(2f * k));
            for (int i = 0; i < 70; i++) Fill(new Rect(r.x + Mathf.Repeat(i * 0.6180339f, 1f) * r.width, r.y + Mathf.Repeat(i * 0.7548777f, 1f) * r.height, sd, sd), new Color(1f, 1f, 1f, 0.12f + 0.3f * Mathf.Repeat(i * 0.37f, 1f)));
            // 태양 (왼쪽 끝에 걸침)
            Vector2 sun = new Vector2(r.x, r.y + r.height * 0.5f);
            float sr = r.height * 0.13f;
            GUI.BeginGroup(r);
            Disc(new Rect(-sr * 1.35f, r.height * 0.5f - sr * 1.35f, sr * 2.7f, sr * 2.7f), new Color(1f, 0.82f, 0.45f, 0.16f));
            Disc(new Rect(-sr, r.height * 0.5f - sr, sr * 2f, sr * 2f), new Color(1f, 0.9f, 0.62f));
            GUI.EndGroup();
            float dot = Mathf.Max(1f, Mathf.Round(2f * k));
            for (int i = 0; i < Planets.Length; i++)
            {
                PlanetNode p = Planets[i];
                bool sel = planetSel == i;
                if (Event.current.type == EventType.Repaint) planetGrow[i] = Mathf.MoveTowards(planetGrow[i], sel ? 1f : 0f, Time.unscaledDeltaTime * 5f);
                float g = Smooth01(planetGrow[i]);
                Vector2 c = SpotOf(r, i, k);
                // 궤도
                float rad = (c - sun).magnitude;
                Color oc = sel ? new Color(Accent.r, Accent.g, Accent.b, 0.55f) : new Color(1f, 1f, 1f, 0.16f);
                int steps = Mathf.RoundToInt(rad / (6f * k));
                for (int s = 0; s <= steps; s++)
                {
                    float a = Mathf.Lerp(-88f, 88f, s / (float)steps) * Mathf.Deg2Rad;
                    Vector2 q = sun + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                    if (r.Contains(q)) Fill(new Rect(q.x, q.y, dot, dot), oc);
                }
                float pr = Mathf.Lerp(40f, 118f, g) * k;
                Rect hit = new Rect(c.x - pr - 12f * k, c.y - pr - 12f * k, pr * 2f + 24f * k, pr * 2f + 74f * k);
                bool hov = !sel && hit.Contains(Event.current.mousePosition);
                float dim = sel ? 1f : hov ? 0.95f : 0.62f;
                Color old = GUI.color;
                GUI.color = new Color(dim, dim, dim, 1f);
                if (p.Ring) Ring(c, pr, p.Col * new Color(1f, 1f, 1f, 0.8f), k, false);
                GUI.DrawTexture(new Rect(c.x - pr, c.y - pr, pr * 2f, pr * 2f), PlanetImg(p));
                if (p.Ring) Ring(c, pr, p.Col * new Color(1f, 1f, 1f, 0.8f), k, true);
                GUI.color = old;
                if (hov) Corners(new Rect(c.x - pr - 8f * k, c.y - pr - 8f * k, pr * 2f + 16f * k, pr * 2f + 16f * k), Color.white, Mathf.Max(2f, 3f * k), pr * 0.5f);
                Color nc = sel ? Color.white : new Color(1f, 1f, 1f, hov ? 1f : 0.75f);
                Text(new Rect(c.x - 150f * k, c.y + pr + 6f * k, 300f * k, 32f * k), p.Name, sel ? head : mid, nc, TextAnchor.MiddleCenter);
                if (!p.Open) Text(new Rect(c.x - 150f * k, c.y + pr + (sel ? 40f : 34f) * k, 300f * k, 24f * k), $"별 {NodeStars.NeedOf(p.Id)}개에 열림", lab, new Color(1f, 0.72f, 0.45f, 0.9f), TextAnchor.MiddleCenter);
                if (!sel && GUI.Button(hit, GUIContent.none, GUIStyle.none)) { nodeSel = 0; planetSel = i; Sfx.Play("ui.click"); }
                // 노드: 고른 행성 둘레 (오른쪽 위부터)
                if (g < 0.6f) continue;
                for (int n = 0; n < p.Nodes.Length; n++)
                {
                    MapNode mn = p.Nodes[n];
                    float na = (p.NodeAng + n * p.NodeStep) * Mathf.Deg2Rad;
                    float far = pr * 1.72f;
                    Vector2 np = c + new Vector2(Mathf.Cos(na), Mathf.Sin(na)) * far;
                    bool ns = nodeSel == n, open = NodeStars.Block(p.Id, mn.Id) == null, boss = !mn.Sub;   // v178 작은 작전 셋 + 보스 작전 · v181 별로 열림
                    float nr = (boss ? 24f : 17f) * k, pulse = nr * (1.75f + 0.12f * Mathf.Sin(Time.unscaledTime * 3.5f));
                    Color col = open ? Accent : new Color(0.62f, 0.62f, 0.6f);
                    Vector2 e = (np - c).normalized;
                    for (float d = pr * 1.05f; d < far - nr * 1.9f; d += 9f * k) Fill(new Rect(c.x + e.x * d, c.y + e.y * d, dot * 1.5f, dot * 1.5f), new Color(col.r, col.g, col.b, 0.8f));
                    if (ns)   // 고른 노드 = 굵은 고리
                    {
                        Disc(new Rect(np.x - pulse, np.y - pulse, pulse * 2f, pulse * 2f), col);
                        float inr = pulse - 6f * k;
                        Disc(new Rect(np.x - inr, np.y - inr, inr * 2f, inr * 2f), new Color(0.02f, 0.035f, 0.045f, 1f));
                    }
                    Disc(new Rect(np.x - nr, np.y - nr, nr * 2f, nr * 2f), !open ? new Color(0.4f, 0.41f, 0.4f) : boss ? new Color(1f, 0.72f, 0.5f) : new Color(0.88f, 0.83f, 0.8f));
                    Disc(new Rect(np.x - nr * 0.1f, np.y - nr * 0.35f, nr * 0.55f, nr * 0.55f), new Color(0f, 0f, 0f, 0.18f));
                    Rect lab = new Rect(np.x - 160f * k, np.y - pulse - 40f * k, 320f * k, 34f * k);
                    Text(lab, mn.Name, mid, ns ? col : open ? Color.white : new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleCenter);
                    if (open) StarRow(new Vector2(np.x, np.y + pulse + 12f * k), mn.Id, 6f * k, 18f * k);
                    if (GUI.Button(new Rect(np.x - pulse, lab.y, pulse * 2f, pulse * 2f + 40f * k), GUIContent.none, GUIStyle.none) && !ns) { nodeSel = n; Sfx.Play("ui.click"); }
                }
            }
        }

        // 고리: 납작한 점선 타원 (front = 행성 앞쪽 반)
        private static void Ring(Vector2 c, float pr, Color col, float k, bool front)
        {
            float a = pr * 1.75f, b = pr * 0.36f, s = Mathf.Max(2f, Mathf.Round(pr * 0.07f));
            int n = Mathf.RoundToInt(a * 3.2f / s);
            for (int i = 0; i < n; i++)
            {
                float t = Mathf.PI * (i / (float)n) + (front ? 0f : Mathf.PI);
                for (float m = 0.86f; m <= 1.01f; m += 0.14f)
                    Fill(new Rect(c.x + Mathf.Cos(t) * a * m - s * 0.5f, c.y + Mathf.Sin(t) * b * m - s * 0.5f, s, s), col);
            }
        }

        // ── 작전 창 ──
        private void DrawBrief(Rect r, float k)
        {
            PlanetNode p = Planets[Mathf.Clamp(planetSel, 0, Planets.Length - 1)];
            MapNode node = SelNode;
            Fill(r, new Color(MenuInk.r, MenuInk.g, MenuInk.b, 0.96f));
            Frame(r, MenuEdge, Mathf.Max(1f, Mathf.Round(2f * k)));
            float pad = Mathf.Round(26f * k), x = r.x + pad, w = r.width - pad * 2f, y = r.y + Mathf.Round(18f * k), gap = Mathf.Round(10f * k);
            string shut = NodeStars.Block(p.Id, node.Id);   // v181
            StageDef sd = Stages.Get(node.Id);
            Text(new Rect(x, y, w, 30f * k), (node.Sub ? $"{p.Name} · {PlanetRule(p.Id)}" : $"{p.Name} · {node.Name}") + (sd.WreckAt > 0f ? " · 난파선" : ""), mid, LoadCol, TextAnchor.MiddleLeft);   // v189
            int rec = Save.GetInt(Save.BestKey(node.Id), 0);   // v153
            if (rec > 0 && sd.Timed) Text(new Rect(x, y, w, 30f * k), "최고 기록 " + Clock(rec), mid, LoadCol, TextAnchor.MiddleRight);
            y += 28f * k;
            Text(new Rect(x, y, w, 44f * k), node.Title, num, shut == null ? Color.white : new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft);
            Text(new Rect(x, y, w, 44f * k), node.Time, mid, Color.white, TextAnchor.MiddleRight);
            y += 52f * k;
            float bh = Mathf.Round(64f * k), by = r.yMax - pad - bh, sh = Mathf.Round(34f * k), sy = by - gap - sh;
            bool hard = shut == null && ThreatLevel.Open(node.Id) > 0;   // v193 끝낸 작전 = 위협 단계 줄
            float hh = hard ? Mathf.Round(46f * k) : 0f, hy = sy - (hard ? hh + Mathf.Round(8f * k) : 0f);
            // v181 별 셋: 받은 것은 채움 · 무엇을 하면 받는지
            {
                int bits = NodeStars.Get(node.Id);
                float sx = x + 9f * k, sw3 = w / 3f;
                for (int i = 0; i < 3; i++)
                {
                    bool on = (bits >> i & 1) != 0;
                    StarGem(new Vector2(sx + i * sw3, y + 13f * k), 8f * k, on, on ? Act : StarOff);
                    Text(new Rect(sx + i * sw3 + 16f * k, y, sw3 - 20f * k, 27f * k), NodeStars.Goal(sd, i), lab, on ? Color.white : new Color(1f, 1f, 1f, 0.62f), TextAnchor.MiddleLeft);
                }
                y += 38f * k;
            }
            // 아래부터: 출격 · 연출 고르기 · 보상 · 적
            float ih = Mathf.Round(Mathf.Min(70f * k, (w - gap * (Mathf.Max(7, node.Foes.Length) - 1)) / Mathf.Max(7, node.Foes.Length))), iy = hy - Mathf.Round(16f * k) - ih, ty = iy - 32f * k;
            // 플레이 방식 그림 2 × 2
            float cw = Mathf.Floor((w - gap) * 0.5f), ch = Mathf.Floor((ty - 10f * k - y - gap) * 0.5f), cap = Mathf.Round(30f * k);
            for (int i = 0; i < 4; i++)
            {
                Rect c = new Rect(x + (i % 2) * (cw + gap), y + (i / 2) * (ch + gap), cw, ch);
                Fill(c, ArtBg);
                Rect art = new Rect(c.x, c.y, c.width, c.height - cap);
                if (node.Sub) SubArt(art, sd, i, k); else if (node.Id == "triton") StepArt(art, i, k); else NodeArt(art, node.Id, i, k);   // v139
                Fill(new Rect(c.x, c.yMax - cap, c.width, cap), new Color(0f, 0f, 0f, 0.45f));
                float nb = Mathf.Round(26f * k);
                Rect nr = new Rect(c.x + 8f * k, c.y + 8f * k, nb, nb);
                Fill(nr, Accent);
                Text(nr, (i + 1).ToString(), lab, new Color(0.04f, 0.06f, 0.05f), TextAnchor.MiddleCenter, false);
                FitLeft(new Rect(c.x + 12f * k, c.yMax - cap, c.width - 20f * k, cap), node.Steps[i], mid, Color.white);
            }
            // 나오는 적 (마우스 = 이름)
            string over = null;
            for (int i = 0; i < node.Foes.Length; i++)
            {
                string code = node.Foes[i];
                bool boss = code == node.BossCode;
                Rect tr = new Rect(x + i * (ih + gap), iy, ih, ih);
                bool hov = tr.Contains(Event.current.mousePosition);
                Fill(tr, boss ? new Color(0.28f, 0.12f, 0.04f, 1f) : new Color(0.09f, 0.07f, 0.09f, 1f));
                Texture et = TechIcons.ForEnemy(code);
                if (et != null) PixelRender.DrawImage(tr, et);   // v089 PS1 색감
                else if (code == "EN07" || code == "EN08" || code == "EN09") Pict(code, tr.center, ih * 0.9f, 1f);
                Frame(tr, boss ? BossCol : new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, hov ? 1f : 0.45f), Mathf.Max(1f, Mathf.Round((boss || hov ? 3f : 1.5f) * k)));
                if (hov) { EnemyDef ed = Codex.Def(code); over = (ed != null ? ed.Name : code) + (boss ? " · 보스" : ""); }
            }
            // v187 첫 완료 보상 = 우주복 부품 (오른쪽 끝 칸 · 이미 받았으면 흐리게)
            SuitPart prize = SuitParts.FromNode(node.Id);
            bool got = prize != null && NodeStars.Done(node.Id);
            if (prize != null)
            {
                Rect tr = new Rect(x + w - ih, iy, ih, ih);
                Fill(tr, new Color(0.07f, 0.09f, 0.14f, 1f));
                Texture pt = TechIcons.ForPart(prize);
                if (pt != null) { Color oc = GUI.color; if (got) GUI.color = new Color(0.45f, 0.48f, 0.54f, 1f); PixelRender.DrawImage(tr, pt); GUI.color = oc; }
                Frame(tr, got ? new Color(1f, 1f, 1f, 0.2f) : Act, Mathf.Max(1f, Mathf.Round(1.5f * k)));
                if (tr.Contains(Event.current.mousePosition))
                {
                    SuitParts.Lines(prize, pGood, pBad);
                    over = $"{prize.Name} · {string.Join(" · ", pGood)} / {string.Join(" · ", pBad)}";
                }
            }
            if (over == null || prize == null || !new Rect(x + w - ih, iy, ih, ih).Contains(Event.current.mousePosition))
                Text(new Rect(x, ty, w, 30f * k), $"보상 · {node.Reward}" + (prize == null ? "" : got ? " · 부품 받음" : $" · {prize.Name}"), lab, LoadCol, TextAnchor.MiddleRight);
            Text(new Rect(x, ty, w, 30f * k), over ?? "나오는 적", over != null ? mid : lab, over != null ? prize != null && over.StartsWith(prize.Name) ? Color.white : EnemyCol : new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft);
            // v081 출격 연출 고르기
            float lw = TextW(lab, "출격 연출") + 16f * k, sw = Mathf.Floor((w - lw - gap * 2f) / 3f);
            if (hard) ThreatRow(new Rect(x, hy, w, hh), node.Id, lw, gap, k);
            Text(new Rect(x, sy, lw, sh), "출격 연출", lab, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft);
            for (int i = 0; i < 3; i++)
                if (Btn(new Rect(x + lw + i * (sw + gap), sy, sw, sh), DeployCinematic.KindNames[i], true, out _, TextAnchor.MiddleCenter, (int)DeployCinematic.Chosen == i)) DeployCinematic.Chosen = (DeployCinematic.Kind)i;
            if (shut != null) MenuBtn(new Rect(x, by, w, bh), shut, false, false, head, null, k, TextAnchor.MiddleCenter);
            else if (MenuBtn(new Rect(x, by, w, bh), "출격", true, true, num, "Enter", k, TextAnchor.MiddleCenter)) GameFlow.Deploy(node.Id);
        }

        // 정거장: 지금 정거장 모델을 찍은 그림 (v140 사용자: 적 그림처럼 자연스러운 모델 그림으로) · 아직 못 찍었으면 비워 두고, 끝내 못 찍으면 예전 단순 모양
        private static float stationAsk = -1f;
        private static void MiniStation(Vector2 c, float s, bool east)
        {
            Texture st = TechIcons.ForStation();
            if (stationAsk < 0f) stationAsk = Time.realtimeSinceStartup;
            if (st != null) { float q = s * 2.7f; PixelRender.DrawImage(new Rect(c.x - q * 0.5f, c.y - q * 0.5f, q, q), st); return; }
            if (Time.realtimeSinceStartup - stationAsk < 6f) return;
            Color a = new Color(0.8f, 0.83f, 0.82f), b = new Color(0.55f, 0.6f, 0.6f);
            Fill(new Rect(c.x - s * 0.95f, c.y - s * 0.11f, s * (east ? 1.9f : 0.95f), s * 0.22f), b);
            Fill(new Rect(c.x - s * 0.11f, c.y - s * 0.75f, s * 0.22f, s * 1.5f), b);
            Fill(new Rect(c.x - s * 0.32f, c.y - s * 0.32f, s * 0.64f, s * 0.64f), a);
            Fill(new Rect(c.x - s * 0.95f, c.y - s * 0.2f, s * 0.32f, s * 0.4f), a);
            Fill(new Rect(c.x - s * 0.2f, c.y - s * 0.78f, s * 0.4f, s * 0.3f), a);
            Fill(new Rect(c.x - s * 0.2f, c.y + s * 0.48f, s * 0.4f, s * 0.3f), a);
        }

        // v141 그림은 가로 1.5 : 세로 1 안에 (칸이 좁고 높아도 그림이 옆으로 넘치지 않게)
        private static Rect ArtFit(Rect r)
        {
            float h = Mathf.Min(r.height, r.width / 1.5f);
            return new Rect(r.x, r.y + Mathf.Round((r.height - h) * 0.5f), r.width, h);
        }

        private void StepArt(Rect r, int step, float k)
        {
            r = ArtFit(r);
            Vector2 P(float u, float v) => new Vector2(r.x + r.width * u, r.y + r.height * v);
            float s = r.height * 0.36f, t = Mathf.Max(1f, 2f * k), now = Time.unscaledTime;
            switch (step)
            {
                case 0:   // 빈 자리에 포탑이 붙음
                {
                    Vector2 q = P(0.8f, 0.5f), m = P(0.59f, 0.5f);
                    MiniStation(P(0.29f, 0.52f), s * 1.02f, false);
                    float pl = s * 0.34f, pw = Mathf.Max(3f, Mathf.Round(pl * 0.26f));   // + 표시
                    Fill(new Rect(m.x - pl * 0.5f, m.y - pw * 0.5f, pl, pw), Act);
                    Fill(new Rect(m.x - pw * 0.5f, m.y - pl * 0.5f, pw, pl), Act);
                    Rect box = new Rect(q.x - s * 0.72f, q.y - s * 0.72f, s * 1.44f, s * 1.44f);
                    Corners(box, new Color(Act.r, Act.g, Act.b, 0.6f + 0.4f * Mathf.Sin(now * 4f)), t * 1.5f, box.width * 0.26f);
                    Img("TR010", q, box.width * 0.8f);
                    break;
                }
                case 1:   // 한쪽에서 적이 옴
                    MiniStation(P(0.21f, 0.52f), s * 0.82f, true);
                    Img("EN06", P(0.81f, 0.44f), r.height * 0.7f);
                    for (int i = 0; i < 3; i++) Img("EN01", P(0.62f - 0.12f * Mathf.Repeat(now * 0.4f + i * 0.33f, 1f), 0.2f + 0.3f * i), s * 0.62f);
                    Shots(P(0.36f, 0.5f), P(0.6f, 0.47f), ShotCol, t, 2);
                    break;
                case 2:   // 모함이 옆으로 옮겨 감
                {
                    Vector2 c = P(0.42f, 0.66f), from = P(0.86f, 0.62f), to = P(0.44f, 0.2f), ctl = P(0.84f, 0.18f);
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Repeat(now * 0.35f, 1.4f)));
                    Vector2 B(float v) => Vector2.Lerp(Vector2.Lerp(from, ctl, v), Vector2.Lerp(ctl, to, v), v);
                    for (int i = 0; i < 14; i += 2) Seg(B(i / 14f), B((i + 1) / 14f), new Color(ChunkCol.r, ChunkCol.g, ChunkCol.b, 0.8f), t);
                    MiniStation(c, s * 0.72f, true);
                    Img("EN06", from, r.height * 0.5f, 0.3f);
                    Img("EN06", B(u), r.height * 0.52f);
                    break;
                }
                default:   // 보스에 집중 사격
                    Img("EN06", P(0.62f, 0.44f), r.height * 1.02f);
                    Shots(P(0.06f, 0.86f), P(0.52f, 0.5f), ShotCol, t * 1.4f, 4);
                    Shots(P(0.2f, 0.98f), P(0.6f, 0.56f), ShotCol, t * 1.4f, 3);
                    Lock(P(0.62f, 0.44f), r.height * 0.86f, BossCol, t * 1.4f);
                    break;
            }
        }

        // v139 다른 작전 지역의 플레이 방식 그림
        private void NodeArt(Rect r, string id, int step, float k)
        {
            r = ArtFit(r);
            Vector2 P(float u, float v) => new Vector2(r.x + r.width * u, r.y + r.height * v);
            float s = r.height * 0.36f, t = Mathf.Max(1f, 2f * k), now = Time.unscaledTime;
            if (id == "io")
            {
                Vector2[] b = { P(0.18f, 0.3f), P(0.82f, 0.28f), P(0.66f, 0.84f) };
                if (step == 0)
                {
                    MiniStation(P(0.46f, 0.52f), s * 0.62f, true);
                    foreach (Vector2 q in b) { Img("EN07", q, s * 1.1f); Seg(q, Vector2.Lerp(q, P(0.46f, 0.52f), 0.62f), new Color(Threat.r, Threat.g, Threat.b, 0.35f + 0.3f * Mathf.Sin(now * 4f)), t); }
                }
                else if (step == 1)
                {
                    Shots(P(0.22f, 0.62f), P(0.72f, 0.42f), ShotCol, t, 4);
                    Texture ft = TechIcons.ForShip(Fighters.Selected != null && Fighters.Selected.Code != Fighters.Hero ? Fighters.Selected.Model : "HERO01");
                    if (ft != null) { float fs = s * 1.15f; Vector2 fp = P(0.18f, 0.64f); PixelRender.DrawImage(new Rect(fp.x - fs * 0.5f, fp.y - fs * 0.5f, fs, fs), ft); }
                    Img("EN07", P(0.78f, 0.42f), s * 1.8f);
                    Lock(P(0.78f, 0.42f), s * 1.9f, Act, t * 1.3f);
                }
                else if (step == 2)
                {
                    float u = Mathf.Repeat(now * 0.35f, 1f);
                    bool on = u > 0.45f;
                    MiniStation(P(0.36f, 0.46f), s * 0.85f, true);
                    if (on) for (int i = 0; i < 26; i++) { float z = 4f * k; Vector2 q = P(0.02f + 0.9f * Mathf.Repeat(i * 0.7549f + now * 0.5f, 1f), 0.04f + 0.9f * Mathf.Repeat(i * 0.5698f, 1f)); Fill(new Rect(q.x, q.y, z * 3f, z), new Color(1f, 0.62f, 0.36f, 0.75f)); }
                    Rect bar = new Rect(r.x + r.width * 0.72f, r.y + r.height * 0.2f, 20f * k, r.height * 0.56f);
                    Fill(bar, new Color(1f, 1f, 1f, 0.16f));
                    float h = bar.height * (on ? 0.62f : 0.86f);
                    Fill(new Rect(bar.x, bar.yMax - h, bar.width, h), on ? Threat : Ivory);
                }
                else
                {
                    MiniStation(P(0.24f, 0.62f), s * 0.7f, true);
                    Shots(P(0.78f, 0.34f), P(0.3f, 0.6f), Threat, t * 1.6f, 5);
                    Img("EN07", P(0.82f, 0.36f), s * 1.7f);
                    Text(new Rect(r.x + 12f * k, r.y + 36f * k, 200f * k, 40f * k), "0:00", head, Threat, TextAnchor.MiddleLeft);
                }
            }
            else if (id == "rings")
            {
                // 파편: 한쪽에서 비스듬히 흐름 (step 1은 방향이 바뀜)
                bool flip = step == 1 && Mathf.Repeat(now * 0.35f, 1f) > 0.5f;
                Vector2 c = P(0.5f, 0.52f);
                if (step < 3)
                {
                    for (int i = 0; i < 22; i++)
                    {
                        float u = Mathf.Repeat(now * 0.3f + i * 0.7549f, 1f), v = 0.04f + 0.88f * Mathf.Repeat(i * 0.5698f, 1f), z = (5f + (i % 4) * 3f) * k;
                        float px = Mathf.Lerp(0.02f, step == 2 ? 0.36f : 0.44f, u), py = Mathf.Lerp(v, 0.52f, u * 0.7f);
                        Fill(new Rect(r.x + r.width * (flip ? 0.97f - px : px), r.y + r.height * py, z, z), new Color(0.84f, 0.78f, 0.64f, 0.95f * Mathf.Clamp01((1f - u) * 5f)));
                    }
                    MiniStation(c, s * 0.8f, true);
                    if (step == 2) { float q = s * 2.7f; Disc(new Rect(c.x - q * 0.5f, c.y - q * 0.5f, q, q), new Color(Ivory.r, Ivory.g, Ivory.b, 0.12f + 0.04f * Mathf.Sin(now * 4f))); Img("TR030", new Vector2(c.x - s * 0.4f, c.y - s * 0.72f), s * 0.62f); }
                }
                else
                {
                    MiniStation(P(0.2f, 0.66f), s * 0.62f, true);
                    Img("EN08", P(0.7f - 0.05f * Mathf.Repeat(now * 0.4f, 1f), 0.42f), r.height * 0.78f);
                    Shots(P(0.26f, 0.6f), P(0.58f, 0.48f), ShotCol, t * 1.3f, 4);
                }
            }
            else if (id == "charon")   // v148
            {
                float half = r.height;
                void Vessel(Vector2 at, float w, float a = 1f)
                {
                    Texture vt = TechIcons.ForVessel();
                    if (vt != null) { Color o = GUI.color; GUI.color = new Color(1f, 1f, 1f, a); PixelRender.DrawImage(new Rect(at.x - w * 0.5f, at.y - w * 0.5f, w, w), vt); GUI.color = o; }
                    else Fill(new Rect(at.x - w * 0.46f, at.y - w * 0.09f, w * 0.92f, w * 0.18f), new Color(0.7f, 0.7f, 0.68f, a));
                }
                void Gauge(Vector2 at, float w, float v, Color c)
                {
                    float gh = Mathf.Round(8f * k);
                    Fill(new Rect(at.x - w * 0.5f, at.y, w, gh), new Color(1f, 1f, 1f, 0.16f));
                    Fill(new Rect(at.x - w * 0.5f, at.y, Mathf.Round(w * v), gh), c);
                }
                if (step == 0)
                {
                    float u = Mathf.Repeat(now * 0.22f, 1.2f);
                    MiniStation(P(0.17f, 0.76f), s * 0.52f, true);
                    Vessel(P(0.6f, 0.34f), half * 1.15f);
                    Gauge(P(0.62f, 0.62f), half * 0.8f, Mathf.Clamp01(u), Act);
                }
                else if (step == 1)
                {
                    MiniStation(P(0.15f, 0.82f), s * 0.46f, true);
                    Vessel(P(0.6f, 0.5f), half * 1.15f);
                    for (int i = 0; i < 5; i++)
                    {
                        float u = Mathf.Clamp01(Mathf.Repeat(now * 0.3f + i * 0.21f, 1.3f));
                        Vector2 to = P(0.4f + i * 0.1f, 0.41f + (i % 2) * 0.05f);
                        Img(i == 2 ? "EN02" : "EN01", Vector2.Lerp(P(0.4f + i * 0.13f, 0.02f), to, u), s * 0.52f);
                    }
                    Img("EN01", P(0.1f + 0.02f * Mathf.Sin(now * 3f), 0.52f), s * 0.48f);
                }
                else if (step == 2)
                {
                    float hp = 0.62f - 0.3f * Mathf.Repeat(now * 0.25f, 1f);
                    bool slow = hp < 0.5f;
                    Vessel(P(0.5f, 0.36f), half * 1.2f);
                    if (slow) for (int i = 0; i < 4; i++) { float z = (8f + i * 4f) * k; Vector2 q = P(0.3f + i * 0.13f, 0.3f - 0.14f * Mathf.Repeat(now * 0.5f + i * 0.3f, 1f)); Fill(new Rect(q.x, q.y, z, z), new Color(1f, 0.6f, 0.3f, 0.5f)); }
                    Text(new Rect(r.x + r.width * 0.12f, r.y + r.height * 0.6f, 90f * k, 26f * k), "선체", lab, Color.white, TextAnchor.MiddleLeft);
                    Gauge(P(0.58f, 0.645f), half * 0.78f, hp, slow ? Threat : Ivory);
                    Text(new Rect(r.x + r.width * 0.12f, r.y + r.height * 0.76f, 90f * k, 26f * k), "도약", lab, Color.white, TextAnchor.MiddleLeft);
                    Gauge(P(0.58f, 0.805f), half * 0.78f, 0.4f + 0.06f * Mathf.Repeat(now * (slow ? 0.12f : 0.25f), 1f), slow ? new Color(Act.r, Act.g, Act.b, 0.5f) : Act);
                }
                else
                {
                    Vector2 b = P(0.76f, 0.34f), v = P(0.24f, 0.66f);
                    Vessel(v, half * 0.85f);
                    float u = Mathf.Repeat(now * 0.4f, 1f);
                    Seg(b, v, new Color(1f, 0.5f, 0.25f, 0.2f + 0.7f * u), t * (1f + 3f * u));
                    Img("EN09", b, r.height * 0.8f);
                    Shots(P(0.36f, 0.96f), P(0.7f, 0.42f), ShotCol, t * 1.3f, 4);
                    Lock(b, r.height * 0.6f, BossCol, t * 1.4f);
                }
            }
            else
            {
                Vector2 c = P(0.5f, 0.52f);
                if (step == 0)
                {
                    MiniStation(c, s * 0.66f, true);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 0.785f + 0.3f, d = Mathf.Lerp(0.95f, 0.55f, Mathf.Repeat(now * 0.22f + (i % 3) * 0.33f, 1f));
                        Img(i % 4 == 0 ? "EN02" : "EN01", P(0.5f + Mathf.Cos(a) * 0.42f * d, 0.52f + Mathf.Sin(a) * 0.5f * d), s * 0.5f);
                    }
                }
                else if (step == 1)
                {
                    int left = 8 - Mathf.FloorToInt(Mathf.Repeat(now, 8f));
                    Text(r, left.ToString(), num, left <= 3 ? Threat : Ivory, TextAnchor.MiddleCenter);
                    Img("EN04", P(0.8f, 0.4f), s * 1.1f, left <= 3 ? 1f : 0.35f);
                    Img("EN02", P(0.2f, 0.62f), s * 0.8f, left <= 3 ? 1f : 0.35f);
                }
                else if (step == 2)
                {
                    float q = r.height * 0.9f;
                    Disc(new Rect(c.x - q * 0.5f, c.y - q * 0.5f, q, q), new Color(1f, 1f, 1f, 0.07f));
                    Disc(new Rect(c.x - q * 0.3f, c.y - q * 0.3f, q * 0.6f, q * 0.6f), new Color(Ivory.r, Ivory.g, Ivory.b, 0.2f));
                    float z = 8f * k;
                    Fill(new Rect(c.x - z * 0.5f, c.y - z * 0.5f, z, z), Ivory);
                    for (int i = 0; i < 5; i++) { float a = i * 1.3f + now * 0.1f, d = q * (i < 2 ? 0.2f : 0.42f); Fill(new Rect(c.x + Mathf.Cos(a) * d, c.y + Mathf.Sin(a) * d, z, z), new Color(Threat.r, Threat.g, Threat.b, i < 2 ? 1f : 0.25f)); }
                }
                else
                {
                    Vector2 a = P(0.2f, 0.42f), b2 = P(0.8f, 0.42f);
                    Seg(a, b2, new Color(1f, 0.5f, 0.35f, 0.5f + 0.4f * Mathf.Sin(now * 6f)), t * 1.6f);
                    MiniStation(P(0.5f, 0.74f), s * 0.5f, true);
                    Img("EN05", a, s * 1.7f);
                    Img("EN05", b2, s * 1.7f);
                }
            }
        }
    }
}
