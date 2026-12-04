using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v055 탑승(운용) 화면 — 스타크래프트식 아래 콘솔 (시안: Project_N HUD 시안 v055 ①)
    //  v056 배치: [정거장 상태창 (실루엣 + 코어·궤도 막대, 크게)] [모듈 정보 (낮게)] [모듈 3D 초상화] [명령판 (건설·강화 버튼에 모델 그림)]
    //  v057 명령판 = 정사각 버튼 3×3, 정거장 상태창과 같은 크기의 정사각 판
    //  오른쪽 위 = 자원 가로 막대(He-3 · 동력) + 메뉴 버튼 · 알림·경고는 OR-10N 교신 (GrayboxHUD.Comms) · 왼쪽 위 = 레이더(200m)
    //  명령판: 윗 두 줄 = 고른 모듈 (Q E R / Z X C) · 아랫줄 = Tab 다음 모듈 · B 선외 활동 (v057 G 포탑 사수는 뺌 — 밖에서 F · v058 V 시점은 뺌 — 밖에서 V)
    //    윗줄 = 건설 / 강화·갈래 / 격납고 출격·자동 · 사령부는 강화 + 유인 포탑 (아랫줄에 3종 건설, 지었으면 포탑 고르기)
    //    가운데 줄 = 전원 · 해체
    //  모듈 정보가 모듈 옆에 뜨던 오른쪽 선택 창(v054까지)을 대신함. 글자는 도트 글꼴 12배수, 색은 Project_D 메뉴 색 + 색 규칙
    public partial class GrayboxHUD
    {
        private ModulePreview preview;
        private struct Cmd
        {
            public string label, sub, tipA, tipB;
            public bool enabled, on;
            public Texture tex;   // v056 모델 그림 (건설 = 모듈 종류 · 강화 = 다음 단계 장치 · 레벨 강화 = 그 모듈 초상화)
            public int icon;
            public System.Action act;
            public int pips, pipMax;   // v057 강화 단계 (오른쪽 위 작은 칸)
            public bool buy;           // v057 살 수 있는 건설·강화 (바탕을 밝힘)
        }
        // v057 사령부 명령판 하위 창 (스타크래프트 일꾼 B·V처럼): 0 = 사령부 명령 · 1 = 슈트 강화 · 2 = OR-10N 강화
        private int cmdPage;
        private ModuleSlot cmdPageOf;
        public bool CmdPageOpen => cmdPage != 0;
        public void CmdPageBack() { cmdPage = 0; Sfx.Play("ui.click"); }
        private readonly List<Cmd> cmds = new List<Cmd>();
        private static readonly Key[] SlotKeys = { Key.Q, Key.E, Key.R, Key.Z, Key.X, Key.C };   // v057 3×3: 윗 두 줄 6칸
        private static readonly string[] SlotKeyText = { "Q", "E", "R", "Z", "X", "C" };
        private string cmdTipA, cmdTipB;
        private readonly List<Rect> uiRects = new List<Rect>();
        private Rect resRect;

        private static readonly Color PanelBg = new Color(0.047f, 0.063f, 0.078f, 0.92f);
        private static readonly Color PanelLine = new Color(0.24f, 0.29f, 0.26f, 1f);
        private static readonly Color ConsoleBg = new Color(0.03f, 0.04f, 0.05f, 0.97f);
        private static readonly Color PowerCol = new Color(1f, 0.88f, 0.29f);
        private static readonly Color DimText = new Color(0.56f, 0.62f, 0.58f);

        // 7×7 도트 아이콘
        private static readonly string[][] Icons =
        {
            new[] { "...#...", "..###..", ".#.#.#.", "...#...", "...#...", "...#...", "...#..." },   // 0 강화
            new[] { "...#...", ".#.#.#.", "#..#..#", "#.....#", "#.....#", ".#...#.", "..###.." },   // 1 전원
            new[] { "#.....#", ".#...#.", "..#.#..", "...#...", "..#.#..", ".#...#.", "#.....#" },   // 2 해체
            new[] { "...#...", "...#...", "..###..", ".#####.", "#######", "...#...", "..###.." },   // 3 출격
            new[] { "..#....", ".##....", "#######", ".##...#", "..#...#", "......#", "..#####" },   // 4 귀환
            new[] { "..###..", ".#...#.", "#.....#", "#######", "#.....#", "#.....#", "#.....#" },   // 5 자동
            new[] { "...#...", "....#..", "#######", "....#..", "...#...", ".......", "......." },   // 6 다음
            new[] { ".......", "...####", "..##...", ".####..", "######.", ".####..", "######." },   // 7 포탑
            new[] { "..###..", "..###..", "...#...", ".#####.", "#.###.#", "..#.#..", ".##.##." },   // 8 선외
            new[] { ".......", "#######", ".......", "#######", ".......", "#######", "......." },   // 9 메뉴
            new[] { "...#...", "...#...", "...#...", "#######", "...#...", "...#...", "...#..." },   // 10 건설
            new[] { "#.....#", "#.....#", ".#...#.", "..#.#..", "...#...", "...#...", "...#..." },   // 11 갈래
        };

        private static void Icon(int i, float x, float y, float px, Color c)
        {
            if (i < 0 || i >= Icons.Length) return;
            string[] g = Icons[i];
            for (int r = 0; r < g.Length; r++)
                for (int q = 0; q < g[r].Length; q++)
                    if (g[r][q] == '#') Fill(new Rect(x + q * px, y + r * px, px, px), c);
        }

        // v056 콘솔 칸 (1080p 기준 px × k): 아래 띠 202 · 정보·초상화 높이 186 (예전 232의 80%)
        // v057 정거장 상태창 = 명령판 = 정사각 348 (명령판 버튼 3×3 정사각 약 105)
        private Rect cStatus, cInfo, cPortrait, cCard;
        private float ConsoleH(float k) => Mathf.Round(202f * k);
        private const float SidePanel = 348f;

        private void ConsoleLayout(float k)
        {
            float W = Screen.width, H = Screen.height, pad = Mathf.Round(8f * k), g = Mathf.Round(8f * k);
            float low = Mathf.Round(186f * k), side = Mathf.Round(SidePanel * k);
            cStatus = new Rect(pad, H - pad - side, side, side);
            cCard = new Rect(W - pad - side, H - pad - side, side, side);
            cPortrait = new Rect(cCard.x - g - low, H - pad - low, low, low);
            cInfo = new Rect(cStatus.xMax + g, H - pad - low, cPortrait.x - g - (cStatus.xMax + g), low);
        }

        private static void Panel(Rect r, float k, bool corners = true)
        {
            Fill(r, PanelBg);
            Frame(r, PanelLine, 1f);
            if (!corners) return;
            float t = Mathf.Max(2f, Mathf.Round(2f * k)), l = Mathf.Round(9f * k);
            Fill(new Rect(r.x - 1f, r.y - 1f, l, t), Accent); Fill(new Rect(r.x - 1f, r.y - 1f, t, l), Accent);
            Fill(new Rect(r.xMax - l + 1f, r.yMax - t + 1f, l, t), Accent); Fill(new Rect(r.xMax - t + 1f, r.yMax - l + 1f, t, l), Accent);
        }

        private void Bar(Rect r, float fill01, Color c)
        {
            Fill(r, new Color(1f, 1f, 1f, 0.1f));
            Fill(new Rect(r.x, r.y, Mathf.Round(r.width * Mathf.Clamp01(fill01)), r.height), c);
        }

        // ── 콘솔 전체 (스타크래프트처럼 가운데가 낮고 양옆이 솟은 판) ──
        private void DrawConsole(float k)
        {
            ConsoleLayout(k);
            float pad = Mathf.Round(8f * k), lw = Mathf.Max(2f, Mathf.Round(2f * k));
            Rect strip = new Rect(0f, Screen.height - ConsoleH(k), Screen.width, ConsoleH(k));
            Rect left = new Rect(0f, cStatus.y - pad, cStatus.xMax + pad, Screen.height - cStatus.y + pad);
            Rect right = new Rect(cCard.x - pad, cCard.y - pad, Screen.width - cCard.x + pad, Screen.height - cCard.y + pad);
            Fill(strip, ConsoleBg); Fill(left, ConsoleBg); Fill(right, ConsoleBg);
            Fill(new Rect(left.xMax, strip.y, right.x - left.xMax, lw), PanelLine);
            Fill(new Rect(left.x, left.y, left.width, lw), PanelLine); Fill(new Rect(left.xMax - lw, left.y, lw, strip.y - left.y), PanelLine);
            Fill(new Rect(right.x, right.y, right.width, lw), PanelLine); Fill(new Rect(right.x, right.y, lw, strip.y - right.y), PanelLine);
            uiRects.Add(strip); uiRects.Add(left); uiRects.Add(right);
            BuildCommands();
            DrawStationStatus(cStatus, k);
            if (cInfo.width > 120f * k) DrawModuleInfo(cInfo, k);
            DrawPreview(cPortrait, k);
            DrawCommandCard(cCard, k);
            // 명령판 위 탭: 지금 상태
            string tab = "탑승 · 사령부 운용";
            float tw = label.CalcSize(new GUIContent(tab)).x + 28f * k, th = Mathf.Round(uL * 1.4f);
            Rect tr = new Rect(right.xMax - tw, right.y - th, tw, th);
            Fill(tr, ConsoleBg);
            Fill(new Rect(tr.x, tr.y, tr.width, lw), Accent);
            Fill(new Rect(tr.x + 10f * k, tr.center.y - 3f * k, 6f * k, 6f * k), SelectCol);
            Text(new Rect(tr.x + 20f * k, tr.y, tr.width - 20f * k, tr.height), tab, label, MenuText, TextAnchor.MiddleLeft, false);
            uiRects.Add(tr);
        }

        // ── 정거장 상태창: 실루엣(끌어서 돌리기 · 눌러서 선택, 안내 글 없음) + 아래 코어·궤도 유지 막대 ──
        private void DrawStationStatus(Rect r, float k)
        {
            Panel(r, k);
            float pad = Mathf.Round(8f * k), lh = Mathf.Round(uL * 1.3f), barsH = lh * 2f + 6f * k;
            float side = Mathf.Min(r.width - pad * 2f, r.height - pad * 2f - barsH);
            Rect img = new Rect(r.center.x - side * 0.5f, r.y + pad, side, side);
            if (wire != null && wire.Texture != null) GUI.DrawTexture(img, wire.Texture, ScaleMode.StretchToFill, true);
            if (wire != null && Event.current.type == EventType.Repaint)
            {
                float lw = uF * 1.6f;
                foreach (StationWire.WireLabel l in wire.Labels)
                    Text(new Rect(img.x + l.Uv.x * img.width - lw * 0.5f, img.y + (1f - l.Uv.y) * img.height - lw * 0.5f, lw, lw), l.Text, small, l.Color, TextAnchor.MiddleCenter);
            }
            Event e = Event.current;
            Vector2 mp = e.mousePosition;
            bool inside = img.Contains(mp);
            ModuleSlot hov = inside && wire != null ? wire.Pick(new Vector2((mp.x - img.x) / img.width, 1f - (mp.y - img.y) / img.height)) : null;
            hoverSlot = hov;
            if (e.type == EventType.MouseDown && e.button == 0 && inside) { wireDrag = true; wireMoved = 0f; e.Use(); }
            else if (e.type == EventType.MouseDrag && wireDrag) { if (wire != null) wire.Rotate(e.delta); wireMoved += e.delta.magnitude; e.Use(); }
            else if (e.type == EventType.MouseUp && wireDrag) { wireDrag = false; if (wireMoved < 4f && inside) player.Selected = hov; e.Use(); }
            if (wire != null) { wire.Highlight = hov; wire.Selected = player.Selected; }
            if (hov != null)
            {
                string nm = hov.Module != null ? ModuleName(hov.Module) : "확장 가능한 모듈 · " + SlotLabel(hov);
                Text(new Rect(r.x + pad, img.yMax - uS * 1.5f, r.width - pad * 2f, uS * 1.4f), nm, small, hov.Module != null ? StationWire.TypeColor(hov.Module.Type) : MenuText, TextAnchor.MiddleLeft);
            }
            // 코어 · 궤도 유지 (상태창 안 아래)
            float x = r.x + 12f * k, y = img.yMax + 4f * k, labW = uL * 4.2f, valW = uL * 4.6f, bh = Mathf.Max(4f, Mathf.Round(7f * k));
            float barW = r.width - 24f * k - labW - valW;
            StationSection core = station.Core;
            float hp01 = core.Hp01;
            Color cc = Time.time - core.LastHitTime < 0.15f ? Color.white : Color.Lerp(Threat, Accent, hp01);
            Text(new Rect(x, y, labW, lh), "코어", label, MenuText, TextAnchor.MiddleLeft);
            Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), hp01, cc);
            Text(new Rect(x + labW + barW, y, valW, lh), $"{hp01 * 100f:0}%", label, cc, TextAnchor.MiddleRight);
            y += lh;
            float o = station.Orbit;
            Color oc = o >= 80f ? SelectCol : o >= 40f ? ChunkCol : Threat;
            if (station.OrbitRate < 0f && Mathf.Repeat(Time.time, 0.6f) > 0.4f) oc = Color.white;
            Text(new Rect(x, y, labW, lh), "궤도 유지", label, MenuText, TextAnchor.MiddleLeft);
            Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), o / 100f, oc);
            Text(new Rect(x + labW + barW, y, valW, lh), station.OrbitRate < 0f ? $"▼{-station.OrbitRate:0.0}" : $"{o:0}%", label, oc, TextAnchor.MiddleRight);
        }

        // ── 모듈 3D 초상화 (정보 칸 오른쪽) ──
        private void DrawPreview(Rect r, float k)
        {
            Panel(r, k);
            Fill(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), new Color(0.5f, 0.83f, 1f, 0.04f));
            ModuleSlot slot = player.Selected;
            StationSection m = slot != null ? slot.Module : null;
            Debris tg = player.SelectedTarget;
            if (preview != null) { if (tg != null) preview.ShowObject(tg.transform); else preview.Show(m); }   // v057 적·데브리도
            Rect img = new Rect(r.x + 6f * k, r.y + 6f * k, r.width - 12f * k, r.height - 12f * k);
            if (preview != null && preview.Ready) GUI.DrawTexture(img, preview.Texture, ScaleMode.ScaleToFit, true);
            else Text(img, slot == null ? "선택 없음" : "확장 가능", small, DimText, TextAnchor.MiddleCenter, false);
            float t = Mathf.Max(2f, Mathf.Round(2f * k)), l = Mathf.Round(9f * k);
            Fill(new Rect(r.xMax - l + 1f, r.y - 1f, l, t), Accent); Fill(new Rect(r.xMax - t + 1f, r.y - 1f, t, l), Accent);
            Fill(new Rect(r.x - 1f, r.yMax - t + 1f, l, t), Accent); Fill(new Rect(r.x - 1f, r.yMax - l + 1f, t, l), Accent);
        }

        // ── 모듈 정보 ──
        private void DrawModuleInfo(Rect r, float k)
        {
            Panel(r, k, false);
            float px = Mathf.Round(14f * k), py = Mathf.Round(10f * k);
            float x = r.x + px, w = r.width - px * 2f, y = r.y + py, lh = Mathf.Round(uF * 1.85f);   // 줄 높이는 글씨 크기 기준 (작은 창에서도 넘치지 않게)
            float ly = r.yMax - py - lh * 2f;   // 아래 두 줄 = 명령 설명
            ModuleSlot slot = player.Selected;
            string tipA = null, tipB = null;   // v057 명령 설명은 커서 옆 작은 창 (DrawCmdTip)
            if (slot == null && player.SelectedTarget != null) { DrawTargetInfo(player.SelectedTarget, x, y, w, lh, k); return; }   // v057 적·데브리
            if (slot == null)
            {
                Text(new Rect(x, y, w, lh * 1.3f), "정거장", title, MenuText, TextAnchor.MiddleLeft);
                y += lh * 1.5f;
                int built = 0;
                foreach (StationSection s in station.Sections) if (s != null && s.State != SectionState.Lost) built++;
                Text(new Rect(x, y, w, lh), $"모듈 {built}개 · 동력 {station.PowerDemand:0}/{station.PowerOut:0} · He-3 +{station.He3Rate:0}/초 · 궤도 감소 {station.OrbitDecay:0.00}%/초", label, MenuText, TextAnchor.MiddleLeft);
                y += lh;
                Text(new Rect(x, y, w, lh), $"사령부 Lv{station.CommandLevel} · 다음 해금: {(station.CommandLevel < ModuleDefs.MaxLevel ? Station.CommandPerk(station.CommandLevel + 1) : "모두 해금")}", label, SelectCol, TextAnchor.MiddleLeft);
                y += lh;
                Text(new Rect(x, r.yMax - py - lh, w, lh), tipA ?? "모듈이나 실루엣을 눌러 선택", small, tipA != null ? UpCol : DimText, TextAnchor.MiddleLeft);
                return;
            }
            StationSection m = slot.Module;
            if (m == null)
            {
                Text(new Rect(x, y, w, lh * 1.3f), "확장 가능한 모듈", title, MenuText, TextAnchor.MiddleLeft);   // v057 '빈 자리'
                float nw = title.CalcSize(new GUIContent("확장 가능한 모듈")).x;
                Text(new Rect(x + nw + 12f * k, y, w, lh * 1.3f), SlotLabel(slot), label, DimText, TextAnchor.MiddleLeft);
                y += lh * 1.5f;
                Text(new Rect(x, y, w, lh), "지을 모듈을 고르세요 (명령판 위 두 줄)", label, DimText, TextAnchor.MiddleLeft);
                y += lh * 1.4f;
                if (tipA != null) { Text(new Rect(x, y, w, lh), tipA, label, UpCol, TextAnchor.MiddleLeft); y += lh; }
                if (tipB != null) Text(new Rect(x, y, w, lh), tipB, label, MenuText, TextAnchor.MiddleLeft);
                return;
            }
            // 이름 · 단계 · 자리 / 오른쪽 = 상태
            TechNode node = m.Node;
            string nm2 = ModuleName(m);
            Text(new Rect(x, y, w, lh * 1.3f), nm2, title, MenuText, TextAnchor.MiddleLeft);
            float bx = x + title.CalcSize(new GUIContent(nm2)).x + 10f * k;
            string badge = node != null ? $"{node.Tier}단계" : $"Lv{m.Level}";
            float bw = label.CalcSize(new GUIContent(badge)).x + 12f * k;
            Rect br = new Rect(bx, y + (lh * 1.3f - lh * 0.95f) * 0.5f, bw, lh * 0.95f);
            Fill(br, Accent);
            Text(br, badge, label, new Color(0.05f, 0.07f, 0.08f), TextAnchor.MiddleCenter, false);
            Text(new Rect(br.xMax + 10f * k, y, w, lh * 1.3f), SlotLabel(slot), label, DimText, TextAnchor.MiddleLeft);
            string state = StateText(m, out Color sc);
            Text(new Rect(x, y, w, lh * 1.3f), state, label, sc, TextAnchor.MiddleRight);
            y += lh * 1.35f;
            // 내구도
            float hb = Mathf.Max(4f, Mathf.Round(8f * k));
            Text(new Rect(x, y, uL * 3f, lh), "내구도", label, DimText, TextAnchor.MiddleLeft);
            string hpTxt = $"{m.Hp:0} / {m.MaxHp:0}";
            float vw = label.CalcSize(new GUIContent(hpTxt)).x;
            Bar(new Rect(x + uL * 3.2f, y + (lh - hb) * 0.5f, w - uL * 3.2f - vw - 10f * k, hb), m.Hp01, m.State == SectionState.Wrecked ? Threat : m.Hp01 > 0.95f ? Accent : StationSection.DamageColor(m.Hp01));
            Text(new Rect(x, y, w, lh), hpTxt, label, MenuText, TextAnchor.MiddleRight);
            y += lh * 1.1f;
            // 지금 수치
            Text(new Rect(x, y, w, lh), node != null ? NodeStat(node) : StatText(m.Type, m.Def, m.Level), label, MenuText, TextAnchor.MiddleLeft);
            y += lh;
            if (m.IsHub)
            {
                // 사령부: 해금 목록 (Lv2~5)
                for (int lv = 2; lv <= ModuleDefs.MaxLevel && y + lh * 0.9f <= ly - 4f * k; lv++)
                {
                    bool got = m.Level >= lv;
                    Text(new Rect(x, y, w, lh), $"{(got ? "■" : "□")} Lv{lv} {Station.CommandPerk(lv)}", small, got ? SelectCol : DimText, TextAnchor.MiddleLeft);
                    y += lh * 0.9f;
                }
            }
            else if (y + lh <= ly - 4f * k) Text(new Rect(x, y, w, lh), node != null ? node.Desc : m.Def.Desc, label, DimText, TextAnchor.MiddleLeft);
            // 아래: 명령 설명 (마우스를 올린 명령) — 없으면 다음 단계 미리 보기
            Fill(new Rect(x, ly - 4f * k, w, 1f), PanelLine);
            if (tipA == null && !m.IsHub)
            {
                if (node == null && m.Level < ModuleDefs.MaxLevel) { tipA = $"다음 Lv{m.Level + 1} · He-3 {station.UpgradeCost(m)}"; tipB = StatText(m.Type, m.Def, m.Level + 1); }
                else if (node != null)
                {
                    List<TechNode> kids = TechTree.Children(node);
                    if (kids.Count > 0) { tipA = "다음 갈래: " + string.Join(" / ", kids.ConvertAll(n => n.Name)); tipB = kids.Count > 1 ? "갈래를 고르면 되돌릴 수 없음" : null; }
                }
            }
            if (tipA != null) Text(new Rect(x, ly, w, lh), tipA, label, UpCol, TextAnchor.MiddleLeft);
            if (tipB != null) Text(new Rect(x, ly + lh, w, lh), tipB, label, MenuText, TextAnchor.MiddleLeft);
        }

        // v057 전술 뷰에서 고른 적·데브리 정보: 이름 · 종류 · 체력 · 거리·속도 · 설명 (도감과 같은 글)
        private void DrawTargetInfo(Debris d, float x, float y, float w, float lh, float k)
        {
            Enemy e = d as Enemy;
            bool proj = d.Kind == TargetKind.Projectile;
            string nm = e != null ? e.Def.Name : proj ? "적 미사일" : d.Label;
            Color nc = e != null || proj ? EnemyCol : d.IsChunk ? ChunkCol : DebrisCol;
            Text(new Rect(x, y, w, lh * 1.3f), nm, title, nc, TextAnchor.MiddleLeft);
            float bx = x + title.CalcSize(new GUIContent(nm)).x + 10f * k;
            string badge = e != null ? (e is IBoss ? "적대 · 보스" : e.Def.Elite ? "적대 · 정예" : "적대") + $" · {e.Def.Code}" : proj ? "적대 · 투사체" : "중립 · 잔해";
            float bw = label.CalcSize(new GUIContent(badge)).x + 12f * k;
            Rect br = new Rect(bx, y + (lh * 1.3f - lh * 0.95f) * 0.5f, bw, lh * 0.95f);
            Fill(br, nc);
            Text(br, badge, label, new Color(0.05f, 0.07f, 0.08f), TextAnchor.MiddleCenter, false);
            float dist = Vector3.Distance(d.transform.position, station.transform.position);
            Text(new Rect(x, y, w, lh * 1.3f), d.Threat ? $"접근 중 · 정거장 {dist:0}m" : $"정거장 {dist:0}m", label, d.Threat ? Threat : DimText, TextAnchor.MiddleRight);
            y += lh * 1.35f;
            float hb = Mathf.Max(4f, Mathf.Round(8f * k));
            Text(new Rect(x, y, uL * 3f, lh), "내구도", label, DimText, TextAnchor.MiddleLeft);
            string hpTxt = $"{d.Hp01 * 100f:0}%";
            float vw = label.CalcSize(new GUIContent(hpTxt)).x;
            Bar(new Rect(x + uL * 3.2f, y + (lh - hb) * 0.5f, w - uL * 3.2f - vw - 10f * k, hb), d.Hp01, nc);
            Text(new Rect(x, y, w, lh), hpTxt, label, MenuText, TextAnchor.MiddleRight);
            y += lh * 1.1f;
            string st = e != null ? e.Status : null;
            string line = $"속도 {d.Velocity.magnitude:0.0} m/s" + (e != null && !string.IsNullOrEmpty(e.Def.WeakName) ? $" · 약점 {e.Def.WeakName}" : "") + (e != null && e.Def.Reward > 0f ? $" · 처치 He-3 +{e.Def.Reward:0}" : "") + (string.IsNullOrEmpty(st) ? "" : $" · {st}");
            Text(new Rect(x, y, w, lh), line, label, MenuText, TextAnchor.MiddleLeft);
            y += lh * 1.1f;
            string desc = e != null ? Codex.Get(e.Def.Code).Tip : proj ? "방어 모듈(CIWS·레이저·미사일)이 먼저 노림. 쏘아 떨어뜨릴 수 있음" : d.IsChunk ? "트리톤에서 떨어져 나온 큰 덩어리. 부딪히면 모듈이 크게 다침 · 요격 포탑이 먼저 노림" : "작은 우주 잔해. 부딪히면 모듈이 조금 다침";
            Text(new Rect(x, y, w, lh * 2.2f), desc, wrap, DimText, TextAnchor.UpperLeft);
        }

        // v056 건설 버튼 그림: 요격·방어 = 첫 단계 장치 (테크 트리 아이콘) · 로봇팔·유인 포탑 = 모듈 종류 그림 · 격납고 = 도트 아이콘
        private static Texture TypeIcon(ModuleType t)
        {
            TechNode root = TechTree.Root(t);
            return root != null && (t == ModuleType.Interceptor || t == ModuleType.Defense) ? TechIcons.Get(root.Code) : TechIcons.ForType(t);
        }

        private static string CmdName(ModuleType t)
        {
            switch (t)
            {
                case ModuleType.Interceptor: return "요격";
                case ModuleType.Defense: return "방어";
                case ModuleType.RobotArm: return "로봇팔";
                case ModuleType.Hangar: return "격납고";
                case ModuleType.MannedMissile: return "미사일";
                case ModuleType.MannedGatling: return "개틀링";
                case ModuleType.MannedRail: return "레일건";
            }
            return StationWire.TypeShort(t);
        }

        // ── 고른 모듈의 명령 (v057 윗 두 줄 6칸: 0~2 윗줄 · 3~5 가운데 줄) ──
        private void Put(int i, Cmd c)
        {
            while (cmds.Count <= i) cmds.Add(default);
            cmds[i] = c;
        }

        private Cmd BuildCmd(ModuleSlot slot, ModuleType type)
        {
            ModuleDef d = ModuleDefs.Get(type);
            TechNode root = TechTree.Root(type);
            int cost = Station.BuildCost(type);
            float pw = root != null ? root.Power : d.Power[0];
            bool can = slot.CanBuild(type);
            ModuleSlot s2 = slot;
            ModuleType t2 = type;
            return new Cmd
            {
                label = CmdName(type), sub = can ? $"{cost}" : "이미 있음", enabled = can && station.He3 >= cost, buy = can && station.He3 >= cost, icon = 10, tex = TypeIcon(type),
                act = () => station.BuildModule(s2, t2),
                tipA = $"{d.Name}{(root != null ? $" ({root.Name})" : "")} 건설 · He-3 {cost} · 동력 {pw:0}",
                tipB = root != null ? NodeStat(root) : StatText(type, d, 1),
            };
        }

        private Cmd PageCmd(UpTrack tr)
        {
            int done = 0, total = 0;
            bool any = false;
            foreach (UpgradeDef u in Upgrades.Track(tr))
            {
                done += Upgrades.Lv(u.Code);
                total += u.Max;
                if (Upgrades.CanBuy(station, u, out _)) any = true;
            }
            bool suit = tr == UpTrack.Suit;
            return new Cmd
            {
                label = suit ? "슈트 강화" : "OR-10N", sub = $"{done}/{total}", enabled = true, buy = any, icon = suit ? 8 : 9,
                tex = TechIcons.Get(suit ? "SUIT" : "ORION"),   // v058 슈트·OR-10N 모델 그림
                act = () => cmdPage = suit ? 1 : 2,
                tipA = suit ? "슈트 강화 창: 장갑 · 생명선 · 추진기 · 장비 숙련 · 정비" : "OR-10N 강화 창: 표적 분석 · 락온 보조 · 센서 확장 · 위협 예측",
                tipB = "단계마다 사령부 레벨이 필요 (사령부 강화 = 해금)",
            };
        }

        // v057 슈트 / OR-10N 강화 창: 윗 두 줄 5칸 = 강화 · C = 뒤로 (Esc도)
        private void BuildUpgradePage(UpTrack tr)
        {
            int i = 0;
            foreach (UpgradeDef u in Upgrades.Track(tr))
            {
                if (i >= 5) break;
                UpgradeDef u2 = u;
                int lv = Upgrades.Lv(u.Code);
                bool max = lv >= u.Max;
                bool can = Upgrades.CanBuy(station, u, out string why);
                Put(i++, new Cmd
                {
                    label = u.Name, sub = max ? "최고" : can ? $"{u.Cost[lv]}" : why, enabled = can, buy = can, icon = u.Icon, pips = lv, pipMax = u.Max,
                    act = () => Upgrades.Buy(station, u2),
                    tipA = max ? $"{u.Name} · 최고 단계" : $"{u.Name} {lv + 1}단계 · He-3 {u.Cost[lv]} · 사령부 Lv{u.NeedCmd[lv]} 필요",
                    tipB = max ? u.Effect[u.Max - 1] : $"{u.Effect[lv]} · {u.Desc}",
                });
            }
            Put(5, new Cmd { label = "뒤로", sub = "Esc", enabled = true, icon = 6, act = () => cmdPage = 0, tipA = "사령부 명령으로 돌아감", tipB = null });
        }

        private ModuleSlot TopSlot()
        {
            foreach (ModuleSlot s in station.Slots) if (s != null && s.Top) return s;
            return null;
        }

        private void BuildCommands()
        {
            cmds.Clear();
            ModuleSlot slot = player.Selected;
            if (slot != cmdPageOf) { cmdPageOf = slot; cmdPage = 0; }
            if (slot == null || station.Dead) return;
            StationSection m = slot.Module;
            if (m != null && m.IsHub && cmdPage != 0) { BuildUpgradePage(cmdPage == 1 ? UpTrack.Suit : UpTrack.Orion); return; }
            if (m == null)
            {
                int bi = 0;
                foreach (ModuleType type in slot.BuildOptions) Put(bi++, BuildCmd(slot, type));
                return;
            }
            bool intact = m.State == SectionState.Intact;
            TechNode node = m.Node;
            if (node != null)
            {
                List<TechNode> kids = TechTree.Children(node);
                for (int i = 0; i < kids.Count && i < 3; i++)
                {
                    TechNode kid = kids[i];
                    StationSection m2 = m;
                    Put(i, new Cmd
                    {
                        label = kid.Name, sub = intact ? $"{kid.Cost}" : "수리 먼저", enabled = station.CanUpgradeTo(m, kid), buy = station.CanUpgradeTo(m, kid), icon = kids.Count > 1 ? 11 : 0, tex = TechIcons.Get(kid.Code),   // v057 '갈래 A' 대신 이름
                        act = () => station.UpgradeTo(m2, kid),
                        tipA = $"→ {kid.Name} · He-3 {kid.Cost}" + (kids.Count > 1 ? " (되돌릴 수 없음)" : ""),
                        tipB = $"{kid.Desc} · {NodeStat(kid)}",
                    });
                }
                if (kids.Count == 0) Put(0, new Cmd { label = "최종", sub = "단계", enabled = false, icon = 0, tipA = "최종 단계" });
            }
            else
            {
                bool maxed = m.Level >= ModuleDefs.MaxLevel;
                int cost = station.UpgradeCost(m);
                StationSection m2 = m;
                string mk2 = ModuleDefs.IsManned(m.Type) && m.Level + 1 == TurretModel.Mk2Level && TurretModel.CodeOf(m.Type, TurretModel.Mk2Level) != TurretModel.CodeOf(m.Type) ? " · 강화판 모델" : "";
                Put(0, new Cmd
                {
                    label = maxed ? "최고" : $"{(m.IsHub ? "사령부" : ShortName(m))} Lv{m.Level + 1}", sub = maxed ? $"Lv{m.Level}" : intact ? $"{cost}" : "수리 먼저", enabled = station.CanUpgrade(m), buy = station.CanUpgrade(m), icon = 0,   // v057 모듈 이름
                    tex = preview != null && preview.Ready ? preview.Texture : null,   // 레벨 강화: 그 모듈 초상화
                    act = () => station.Upgrade(m2),
                    tipA = maxed ? "최고 레벨" : $"→ Lv{m.Level + 1} · He-3 {cost}{mk2}",
                    tipB = maxed ? null : m.IsHub ? "해금: " + Station.CommandPerk(m.Level + 1) : StatText(m.Type, m.Def, m.Level + 1),
                });
            }
            if (m.IsHub)
            {
                // v057 사령부: E 슈트 강화 창 · R OR-10N 강화 창 (스타크래프트 일꾼 B·V처럼)
                Put(1, PageCmd(UpTrack.Suit));
                Put(2, PageCmd(UpTrack.Orion));
                // 윗면 유인 포탑 — 비었으면 가운데 줄에 3종 건설, 지었으면 그 포탑 고르기
                ModuleSlot top = TopSlot();
                if (top != null && top.Module == null)
                {
                    int bi = 3;
                    foreach (ModuleType type in top.BuildOptions) if (bi < 6) Put(bi++, BuildCmd(top, type));
                }
                else if (top != null)
                {
                    ModuleSlot t2 = top;
                    Put(3, new Cmd
                    {
                        label = "포탑", sub = $"Lv{top.Module.Level}", enabled = true, icon = 7, tex = TypeIcon(top.Module.Type),
                        act = () => player.Selected = t2,
                        tipA = "유인 포탑 고르기 (강화·전원·해체)", tipB = ModuleName(top.Module),
                    });
                }
                return;
            }
            HangarModule hg = m.GetComponent<HangarModule>();
            if (hg != null)
            {
                bool docked = hg.State == HangarModule.Mode.Docked;
                Put(1, new Cmd
                {
                    label = docked ? "출격" : "귀환", sub = $"{hg.Energy01 * 100f:0}%", enabled = docked ? hg.CanLaunch : hg.State == HangarModule.Mode.Escort, icon = docked ? 3 : 4,
                    act = () => { if (hg.State == HangarModule.Mode.Docked) hg.Launch(); else hg.Recall(); },
                    tipA = docked ? "주인공 기체 출격" : "주인공 기체 귀환", tipB = hg.StatusText,
                });
                Put(2, new Cmd
                {
                    label = "자동 출격", sub = hg.AutoLaunch ? "켜짐" : "꺼짐", enabled = true, on = hg.AutoLaunch, icon = 5,
                    act = () => hg.AutoLaunch = !hg.AutoLaunch,
                    tipA = "자동 출격: 적이 150m 안에 오면 스스로 나감", tipB = null,
                });
            }
            if (!m.IsCore)
            {
                StationSection m2 = m;
                Put(3, new Cmd
                {
                    label = m.ManualOff ? "전원 켬" : "전원 끔", sub = $"동력 {m.PowerNeed:0}", enabled = true, on = !m.ManualOff, icon = 1,
                    act = () => m2.ManualOff = !m2.ManualOff,
                    tipA = m.ManualOff ? "전원 켜기" : "전원 끄기 (동력을 아낌)", tipB = $"이 모듈 동력 {m.PowerNeed:0} · 정거장 {station.PowerDemand:0}/{station.PowerOut:0}",
                });
                if (m.Def.Fixed) Put(4, new Cmd { label = "해체", sub = "고정", enabled = false, icon = 2, tipA = "고정 모듈은 해체할 수 없음" });
                else
                {
                    bool canD = station.CanDismantle(m);
                    int refund = station.RefundOf(m);
                    Put(4, new Cmd
                    {
                        label = "해체", sub = canD ? $"+{refund}" : "막힘", enabled = canD, icon = 2,
                        act = () => station.Dismantle(m2),
                        tipA = canD ? $"해체 · He-3 +{refund} 돌려받음" : "바깥 모듈을 먼저 해체", tipB = m.State == SectionState.Wrecked ? "잔해는 절반만 돌려받음" : null,
                    });
                }
            }
        }

        // 탑승 중 단축키 (Update에서)
        private void ConsoleHotkeys()
        {
            BuildCommands();
            for (int i = 0; i < cmds.Count && i < SlotKeys.Length; i++)
            {
                Cmd c = cmds[i];
                if (c.label == null || !c.enabled || c.act == null || !GB.Pressed(SlotKeys[i])) continue;
                c.act();
                Sfx.Play("ui.click");
                return;
            }
            if (GB.Pressed(Key.Tab)) SelectNext();
        }

        // Tab: 다음 모듈 (자리 순서대로, 지은 것만)
        private void SelectNext()
        {
            List<ModuleSlot> list = station.Slots;
            int n = list.Count;
            if (n == 0) return;
            int start = player.Selected != null ? list.IndexOf(player.Selected) : -1;
            for (int i = 1; i <= n; i++)
            {
                ModuleSlot s = list[((start + i) % n + n) % n];
                if (s != null && s.Module != null && s.Module.State != SectionState.Lost) { player.Selected = s; return; }
            }
        }

        // v057 칸보다 긴 글은 글씨를 줄여 한 줄에 (70%까지)
        private GUIStyle fitStyle;
        private void FitText(Rect r, string s, GUIStyle st, Color c)
        {
            if (fitStyle == null) fitStyle = new GUIStyle(st);
            fitStyle.font = st.font;
            int fs = st.fontSize;
            fitStyle.fontSize = fs;
            float w = fitStyle.CalcSize(new GUIContent(s)).x;
            if (w > r.width) fitStyle.fontSize = Mathf.Max(Mathf.RoundToInt(fs * 0.7f), Mathf.FloorToInt(fs * r.width / w));
            Text(r, s, fitStyle, c, TextAnchor.MiddleCenter, false);
        }

        // v057 명령 설명: 마우스를 올린 버튼 옆에 작은 창 (예전엔 아래 가운데 정보 칸)
        private void DrawCmdTip(float k)
        {
            if (cmdTipA == null) return;
            Vector2 mp = Event.current.mousePosition;
            float pad = Mathf.Round(8f * k), maxW = Mathf.Round(380f * k);
            float wa = small.CalcSize(new GUIContent(cmdTipA)).x;
            float wb = cmdTipB != null ? Mathf.Min(maxW, wrap.CalcSize(new GUIContent(cmdTipB)).x) : 0f;
            float w = Mathf.Min(maxW, Mathf.Max(wa, wb)) + pad * 2f;
            float ha = Mathf.Round(uS * 1.5f);
            float hb = cmdTipB != null ? wrap.CalcHeight(new GUIContent(cmdTipB), w - pad * 2f) : 0f;
            float h = pad * 2f + ha + (cmdTipB != null ? hb + 2f * k : 0f);
            Rect r = new Rect(mp.x - w - 14f * k, mp.y - h - 10f * k, w, h);
            if (r.x < 4f) r.x = mp.x + 18f * k;
            if (r.y < 4f) r.y = mp.y + 18f * k;
            Fill(r, new Color(0.02f, 0.03f, 0.035f, 0.96f));
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.7f), Mathf.Max(1f, Mathf.Round(k)));
            Text(new Rect(r.x + pad, r.y + pad, w - pad * 2f, ha), cmdTipA, small, UpCol, TextAnchor.MiddleLeft, false);
            if (cmdTipB != null) Text(new Rect(r.x + pad, r.y + pad + ha + 2f * k, w - pad * 2f, hb), cmdTipB, wrap, MenuText, TextAnchor.UpperLeft, false);
        }

        // ── 명령판 3×3 정사각 (v057) ──
        private void DrawCommandCard(Rect r, float k)
        {
            Panel(r, k);
            cmdTipA = cmdTipB = null;
            float pad = Mathf.Round(10f * k), gap = Mathf.Round(6f * k);
            float b = Mathf.Floor(Mathf.Min(r.width, r.height) - pad * 2f - gap * 2f) / 3f;
            b = Mathf.Floor(b);
            float ox = r.x + Mathf.Round((r.width - b * 3f - gap * 2f) * 0.5f), oy = r.y + Mathf.Round((r.height - b * 3f - gap * 2f) * 0.5f);
            for (int i = 0; i < 6; i++)
            {
                Rect cr = new Rect(ox + (i % 3) * (b + gap), oy + (i / 3) * (b + gap), b, b);
                Cmd c = i < cmds.Count ? cmds[i] : default;
                CmdButton(cr, SlotKeyText[i], c, k);
            }
            float y3 = oy + 2f * (b + gap);
            bool tp = orbit.LastEva == OrbitCamera.View.Tp;
            Cmd[] glob =
            {
                new Cmd { label = "다음 모듈", sub = null, enabled = true, icon = 6, act = SelectNext, tipA = "다음 모듈 선택", tipB = null },
                new Cmd { label = "선외 활동", sub = orbit.EvaLocked ? $"{orbit.EvaLockUntil - Time.time:0}초" : tp ? "3인칭" : "1인칭", enabled = !orbit.EvaLocked, icon = 8, act = () => player.RequestEva(), tipA = "선외 활동: 에어록으로 나가 직접 싸움 · 나가서 V = 1인칭/3인칭", tipB = "돌아올 땐 사령부를 겨누고 F (B = 생명선 회수) · 유인 포탑도 겨누고 F" },
            };
            string[] gk = { "Tab", "B" };   // v058 V(시점)는 뺌 — 선외 활동 중 V로 바꿈
            for (int i = 0; i < 3; i++) CmdButton(new Rect(ox + i * (b + gap), y3, b, b), i < glob.Length ? gk[i] : "", i < glob.Length ? glob[i] : default, k);
            uiRects.Add(r);
            if (cmdPage != 0) Text(new Rect(r.x, r.y - uS * 1.6f, r.width - 4f * k, uS * 1.5f), cmdPage == 1 ? "슈트 강화" : "OR-10N 강화", small, Accent, TextAnchor.MiddleRight);
            DrawCmdTip(k);
        }

        private void CmdButton(Rect r, string key, Cmd c, float k)
        {
            bool empty = c.label == null;
            bool hover = !empty && r.Contains(Event.current.mousePosition);
            float lw = Mathf.Max(1f, Mathf.Round(Screen.height / 540f));
            Fill(r, empty ? new Color(0.06f, 0.08f, 0.09f, 0.9f) : c.on ? OnBg : new Color(0.086f, 0.114f, 0.122f, 1f));
            // v057 살 수 있는 건설·강화는 바탕도 밝힘 (살짝 숨 쉼) · 마우스를 올리면 더 밝게
            if (!empty && c.buy) Fill(r, new Color(Accent.r, Accent.g, Accent.b, 0.10f + 0.05f * Mathf.Sin(Time.unscaledTime * 3f)));
            if (hover && c.enabled) Fill(r, new Color(Accent.r, Accent.g, Accent.b, 0.16f));
            Frame(r, empty ? new Color(1f, 1f, 1f, 0.05f) : new Color(Accent.r, Accent.g, Accent.b, hover ? 0.95f : c.buy ? 0.7f : c.enabled ? 0.4f : 0.15f), lw);
            if (empty) return;
            if (hover)
            {
                Fill(new Rect(r.x, r.y, lw * 3f, r.height), Accent);
                cmdTipA = c.tipA;
                cmdTipB = c.tipB;
                if (Event.current.type == EventType.Repaint) hoverBtn = r;
            }
            float a = c.enabled ? 1f : 0.35f;
            Text(new Rect(r.x + 4f * k, r.y + 1f * k, r.width, uS * 1.3f), key, small, new Color(Accent.r, Accent.g, Accent.b, a), TextAnchor.UpperLeft, false);
            Color ic = c.icon == 2 ? Threat : c.icon == 1 ? PowerCol : c.icon == 3 || c.icon == 4 || c.icon == 7 ? SelectCol : c.icon == 0 || c.icon == 10 || c.icon == 11 ? Accent : MenuText;
            float labTop = r.yMax - uS * 2.85f;
            if (c.tex != null)
            {
                // v056 모델 그림 (건설·강화) + 오른쪽 위 작은 도트 표시 (강화 화살표·건설 +)
                float side = Mathf.Max(8f, Mathf.Min(r.width - 10f * k, labTop - r.y - 4f * k));
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, c.enabled ? 1f : 0.4f);
                GUI.DrawTexture(new Rect(r.center.x - side * 0.5f, r.y + 2f * k, side, side), c.tex, ScaleMode.ScaleToFit, true);
                GUI.color = old;
                float sp = Mathf.Max(1f, Mathf.Round(1.4f * k));
                Icon(c.icon, Mathf.Round(r.xMax - sp * 7f - 4f * k), Mathf.Round(r.y + 4f * k), sp, new Color(ic.r, ic.g, ic.b, a));
            }
            else
            {
                float px = Mathf.Max(2f, Mathf.Round(2.6f * k));
                Icon(c.icon, Mathf.Round(r.center.x - px * 3.5f), Mathf.Round(r.y + (labTop - r.y - px * 7f) * 0.5f), px, new Color(ic.r, ic.g, ic.b, a));
            }
            if (c.pipMax > 0)   // v057 강화 단계 칸
            {
                float ps = Mathf.Max(3f, Mathf.Round(5f * k)), pg = Mathf.Max(1f, Mathf.Round(2f * k));
                float px0 = r.xMax - 4f * k - c.pipMax * (ps + pg) + pg;
                for (int i = 0; i < c.pipMax; i++)
                    Fill(new Rect(px0 + i * (ps + pg), r.y + 5f * k, ps, ps), i < c.pips ? Accent : new Color(1f, 1f, 1f, 0.15f));
            }
            FitText(new Rect(r.x + 2f * k, r.yMax - uS * 2.75f, r.width - 4f * k, uS * 1.4f), c.label, small, new Color(MenuText.r, MenuText.g, MenuText.b, a));
            if (!string.IsNullOrEmpty(c.sub))
                FitText(new Rect(r.x + 2f * k, r.yMax - uS * 1.45f, r.width - 4f * k, uS * 1.4f), c.sub, small, new Color(DimText.r, DimText.g, DimText.b, a));
            if (c.enabled && c.act != null && GUI.Button(r, GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); c.act(); }
        }

        // ── 오른쪽 위: 자원 가로 막대 (v056 스타크래프트 자원 표시처럼 한 줄): He-3 양·채취 속도 | 동력 막대·수요/공급 | 교란 드론 | 위협 예측 ──
        //  선외 활동·사수는 바탕 없이 헬멧 글씨 색
        private void DrawResources(float k)
        {
            bool board = orbit.Boarded;
            float inset = VisorInset;
            float h = Mathf.Round(uL * 1.55f), gap = Mathf.Round(16f * k), sq = Mathf.Max(4f, Mathf.Round(8f * k));
            Color txt = board ? MenuText : HelmCol;
            string he = Mathf.FloorToInt(station.He3).ToString("N0");
            string rate = station.He3Rate > 0f ? $"+{station.He3Rate:0}/초" : "채취 멈춤";
            bool over = station.Overloaded;
            string pv = $"{station.PowerDemand:0}/{station.PowerOut:0}";
            float barW = Mathf.Round(64f * k);
            bool drones = station.Latched > 0;
            bool forecast = Upgrades.Forecast && spawner != null && spawner.StormAt > Time.time && spawner.StormAt - Time.time < 60f;
            string dr = drones ? $"드론 {station.Latched} · +{station.Drain:0}" : null;
            string fc = forecast ? $"예측 {spawner.EventLabel} {spawner.StormAt - Time.time:0}초" : null;
            float wHe = sq + 6f * k + title.CalcSize(new GUIContent(he)).x + 8f * k + small.CalcSize(new GUIContent(rate)).x;
            float wPw = sq + 6f * k + barW + 8f * k + label.CalcSize(new GUIContent(pv)).x;
            float wDr = dr != null ? gap + label.CalcSize(new GUIContent(dr)).x : 0f;
            float wFc = fc != null ? gap + label.CalcSize(new GUIContent(fc)).x : 0f;
            float w = Mathf.Round(16f * k + wHe + gap + wPw + wDr + wFc + 16f * k);
            Rect r = new Rect(Screen.width - w - (12f + 44f * inset) * k, (10f + 30f * inset) * k, w, h);
            resRect = r;
            if (board)
            {
                Fill(r, PanelBg); Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), PanelLine); Fill(new Rect(r.x, r.y, Mathf.Max(2f, Mathf.Round(2f * k)), r.height), Accent); uiRects.Add(r);
            }
            else Fill(r, new Color(0.02f, 0.08f, 0.1f, 0.38f));
            float x = r.x + 16f * k, cy = r.center.y;
            // He-3 (하늘 마름모 · 크게)
            Fill(new Rect(x, cy - sq * 0.5f, sq, sq), SelectCol);
            x += sq + 6f * k;
            float hw = title.CalcSize(new GUIContent(he)).x;
            Text(new Rect(x, r.y, hw + 4f, h), he, title, Color.white, TextAnchor.MiddleLeft);
            x += hw + 8f * k;
            float rw = small.CalcSize(new GUIContent(rate)).x;
            Text(new Rect(x, r.y, rw + 4f, h), rate, small, station.He3Rate > 0f ? Accent : Threat, TextAnchor.MiddleLeft);
            x += rw + gap;
            Fill(new Rect(x - gap * 0.5f, r.y + h * 0.25f, 1f, h * 0.5f), new Color(1f, 1f, 1f, 0.15f));
            // 동력 (노랑 · 막대)
            Fill(new Rect(x, cy - sq * 0.5f, sq, sq), over ? Threat : PowerCol);
            x += sq + 6f * k;
            float bh = Mathf.Max(4f, Mathf.Round(7f * k));
            Bar(new Rect(x, cy - bh * 0.5f, barW, bh), station.PowerOut > 0.01f ? station.PowerDemand / station.PowerOut : 1f, over ? Threat : PowerCol);
            x += barW + 8f * k;
            Text(new Rect(x, r.y, label.CalcSize(new GUIContent(pv)).x + 4f, h), pv, label, over ? Threat : txt, TextAnchor.MiddleLeft);
            x += label.CalcSize(new GUIContent(pv)).x;
            if (dr != null) { x += gap; Text(new Rect(x, r.y, 400f * k, h), dr, label, EnemyCol, TextAnchor.MiddleLeft); x += label.CalcSize(new GUIContent(dr)).x; }
            if (fc != null) { x += gap; Text(new Rect(x, r.y, 400f * k, h), fc, label, spawner.EventIsEnemy ? EnemyCol : ChunkCol, TextAnchor.MiddleLeft); }
        }
    }
}
