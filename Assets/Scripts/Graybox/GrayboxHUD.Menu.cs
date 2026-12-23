using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v078 메인 메뉴 · 모함 (IMGUI, Project_D 색 #3A3A3A · #C6E7A7 · #EDEDE6)
    //  메인 메뉴: 캠페인(보류) · 싱글플레이 → 모함 · 멀티플레이(보류) · 옵션(설정 탭 그대로) · 게임 종료
    //  모함 (싱글 로비, 워프레임 궤도선·헬다이버즈2 구축함처럼) v079: 시설 5개 = 미션 출격 · 모듈 관리 · 화기 관리 · 우주복 관리 · 우주선 관리
    //   미션 출격 = 외행성계 성도 (노드 방식: 행성·위성마다 플레이 방식·보스가 다름) → 출격 · 지금은 해왕성 트리톤 저궤도만
    //   관리 시설 4개는 목록·정보만 (해금·강화는 모함 He-3로 준비 중) · 시설을 고를 때마다 뒤 배경이 바뀜 (MenuCamera)
    //   위 띠 = 모함 He-3 (작전에서 가져온 것 · GameFlow.Bank)
    //  키: Enter = 다음(싱글플레이 → 출격) · Esc = 뒤로
    public partial class GrayboxHUD
    {
        private bool menuOptions;
        private static readonly Color BossCol = new Color(1f, 0.5f, 0.15f);   // v088 작전 창 보스 그림 테두리 (주황)
        private int shipTab, planetSel = 3, nodeSel, listSel;

        // v079 노드 방식: 행성(또는 위성)마다 고유한 플레이 방식 · 고유 보스. 지금은 해왕성 트리톤 저궤도(서바이벌·무한 모드)만 열림
        //  다른 노드는 자리만 (플레이 방식은 사용자 예시: 시간 제한 목표 파괴 · 유성우 생존 · 적대 세력 생존 → 어느 행성에 둘지는 바꿔도 됨)
        private class MapNode
        {
            public string Id, Name, Mode, Boss;
            public bool Open;
            public string Env, Reward, BossCode;   // v088 오른쪽 작전 창: 환경 · 보상 · 보스(아이콘 색을 달리)
            public string[] Foes;                  //       나오는 적 (정보 분석 적대 세력 그림)
        }

        private class PlanetNode
        {
            public string Id, Name, Sub;
            public float Au, Ang, Size;
            public Color Col;
            public bool Ring;
            public MapNode[] Nodes;
            public bool Open => System.Array.Exists(Nodes, n => n.Open);
        }

        private static readonly PlanetNode[] Planets =
        {
            new PlanetNode { Id = "jupiter", Name = "목성", Sub = "5.2 AU", Au = 5.2f, Ang = -38f, Size = 1.5f, Col = new Color(0.82f, 0.68f, 0.52f),
                Nodes = new[] { new MapNode { Id = "io", Name = "이오", Mode = "시간 제한 · 목표 파괴", Boss = "고유 보스 (미정)" } } },
            new PlanetNode { Id = "saturn", Name = "토성", Sub = "9.5 AU", Au = 9.5f, Ang = 30f, Size = 1.3f, Col = new Color(0.9f, 0.82f, 0.6f), Ring = true,
                Nodes = new[] { new MapNode { Id = "rings", Name = "고리 궤도", Mode = "유성우 생존", Boss = "고유 보스 (미정)" } } },
            new PlanetNode { Id = "uranus", Name = "천왕성", Sub = "19.2 AU", Au = 19.2f, Ang = -16f, Size = 1f, Col = new Color(0.62f, 0.86f, 0.88f),
                Nodes = new[] { new MapNode { Id = "miranda", Name = "미란다", Mode = "적대 세력 생존", Boss = "고유 보스 (미정)" } } },
            new PlanetNode
            {
                Id = "neptune", Name = "해왕성", Sub = "30.1 AU", Au = 30.1f, Ang = 12f, Size = 1f, Col = new Color(0.33f, 0.5f, 0.95f),
                Nodes = new[]
                {
                    new MapNode
                    {
                        Id = "triton", Name = "트리톤 저궤도", Mode = "서바이벌 · 무한 모드", Boss = "EN06 배틀크루저", Open = true,
                        Env = "데브리", Reward = "채굴한 He-3", BossCode = "EN06",
                        Foes = new[] { "EN06", "EN01", "EN02", "EN03", "EN04", "EN05", "EN06A" },
                    },
                },
            },
        };

        private static readonly string[] ShipTabs = { "미션 출격", "모듈", "화기", "우주복", "우주선", "정보 분석" };   // v084 정보 분석 (작전 중 Esc 메뉴와 같은 내용) · v092 '관리' 뺌
        private static readonly string[] ShipDecks = { "함교", "정거장 우물", "조병창", "정비창", "격납고 · 캐터펄트", "함교 아래층 · 정보실" };   // v081 시설마다 모함 안 자리 (뒤 배경) · v083 조병창·정비창 (사용자 새 모델)

        private MapNode SelNode
        {
            get
            {
                PlanetNode p = Planets[Mathf.Clamp(planetSel, 0, Planets.Length - 1)];
                return p.Nodes[Mathf.Clamp(nodeSel, 0, p.Nodes.Length - 1)];
            }
        }

        // 메뉴 동안 Update: Esc = 뒤로 · Enter = 다음
        private void MenuUpdate()
        {
            MenuCamera.Focus = GameFlow.Screen == FlowScreen.Title ? MenuFocus.Title : (MenuFocus)(1 + Mathf.Clamp(shipTab, 0, ShipTabs.Length - 1));
            if (GB.Pressed(Key.Escape))
            {
                if (menuOptions) menuOptions = false;
                else if (GameFlow.Screen == FlowScreen.Mothership) GameFlow.Show(FlowScreen.Title);
            }
            if (GB.Pressed(Key.Enter) || GB.Pressed(Key.NumpadEnter))
            {
                if (GameFlow.Screen == FlowScreen.Title && !menuOptions) GameFlow.EnterShip();   // v087 다가가며 검정
                else if (GameFlow.Screen == FlowScreen.Mothership && shipTab == 0 && SelNode.Open) GameFlow.Deploy(SelNode.Id);
            }
        }

        private void DrawFlowMenu(float k)
        {
            if (GameFlow.Screen == FlowScreen.Mothership) DrawMothership(k);
            else DrawTitle(k);
        }

        // ── 메인 메뉴 ──
        private void DrawTitle(float k)
        {
            float u = uL, pad = 40f * k;
            float pw = Mathf.Round(Mathf.Clamp(Screen.width * 0.32f, u * 18f, u * 26f));
            // 왼쪽 띠: 짙은 바탕이 오른쪽으로 옅어짐 (정거장이 보이게)
            Fill(new Rect(0f, 0f, pw, Screen.height), new Color(0.07f, 0.07f, 0.08f, 0.82f));
            for (int i = 0; i < 12; i++) Fill(new Rect(pw + i * 6f * k, 0f, 6f * k, Screen.height), new Color(0.07f, 0.07f, 0.08f, 0.6f * (1f - (i + 1) / 13f)));
            Fill(new Rect(pw - Mathf.Max(1f, 2f * k), 0f, Mathf.Max(1f, 2f * k), Screen.height), new Color(Accent.r, Accent.g, Accent.b, 0.35f));
            float x = pad, w = pw - pad * 1.6f, y = Screen.height * 0.16f;
            Text(new Rect(x, y, w, uB * 2.2f), "<size=" + uF * 3 + ">PROJECT N</size>", title, Accent, TextAnchor.MiddleLeft);
            y += uB * 2.2f;
            Text(new Rect(x, y, w, uS * 1.6f), "해왕성 궤도 · 22세기 · 프로토타입", small, Dim, TextAnchor.MiddleLeft);
            y += uS * 1.6f + 46f * k;

            float bh = u * 2.1f, gap = 10f * k;
            bool Item(string text, bool enabled, string tag)
            {
                Rect r = new Rect(x, y, w, bh);
                bool hit = Btn(r, text, enabled, out _, TextAnchor.MiddleLeft, false);
                if (!string.IsNullOrEmpty(tag)) Text(new Rect(r.x, r.y, r.width - u * 0.6f, r.height), tag, small, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleRight);
                y += bh + gap;
                return hit;
            }
            if (Item("캠페인", false, "준비 중")) { }
            if (Item("싱글플레이", !menuOptions, "Enter")) GameFlow.EnterShip();   // v087 정거장 쪽으로 다가가며 검정 → 모함
            if (Item("멀티플레이", false, "준비 중")) { }
            if (Item("옵션", true, null)) menuOptions = !menuOptions;
            y += 14f * k;
            if (Item("게임 종료", true, null)) GameFlow.Quit();
            Text(new Rect(x, Screen.height - pad - uS * 1.4f, w, uS * 1.4f), "Project_N " + BuildInfo.Version, small, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleLeft);

            if (menuOptions) DrawMenuOptions(new Rect(pw + 40f * k, Screen.height * 0.08f, Screen.width - pw - 80f * k, Screen.height * 0.84f), k);
        }

        // 옵션 = 일시정지 메뉴의 '설정' 탭과 같은 내용
        private void DrawMenuOptions(Rect r, float k)
        {
            r.width = Mathf.Min(r.width, 1200f * k);
            Fill(r, MenuBg);
            float t = Mathf.Max(1f, 2f * k), pad = 24f * k;
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.6f), t);
            Rect content = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
            Text(new Rect(content.x, content.y, content.width, uB * 1.2f), "옵션", title, MenuText, TextAnchor.MiddleLeft);
            float bw = uL * 6f;
            if (Btn(new Rect(content.xMax - bw, content.y, bw, uB * 1.1f), "닫기 (Esc)", true, out _, TextAnchor.MiddleCenter)) menuOptions = false;
            float cy = content.y + uB * 1.2f + 6f * k;
            Fill(new Rect(content.x, cy, content.width, t), Accent);
            cy += t + 14f * k;
            DrawSettings(new Rect(content.x, cy, content.width, content.yMax - cy), k);
        }

        // ── 모함 ── (v079 시설 5개 · 고를 때마다 뒤 배경(MenuCamera)이 바뀜 · 가운데는 비워 배경이 보이게)
        private void DrawMothership(float k)
        {
            float u = uL, pad = 24f * k, t = Mathf.Max(1f, 2f * k);
            // 위 띠
            float topH = uB * 1.9f;
            Fill(new Rect(0f, 0f, Screen.width, topH), new Color(0.07f, 0.07f, 0.08f, 0.9f));
            Fill(new Rect(0f, topH - t, Screen.width, t), new Color(Accent.r, Accent.g, Accent.b, 0.45f));
            Text(new Rect(pad, 0f, Screen.width * 0.5f, topH), "모함 " + Mothership.ShipName, big, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(pad + uB * 6f, 0f, Screen.width * 0.5f, topH), "싱글플레이 · 외행성계 궤도 · " + ShipDecks[Mathf.Clamp(shipTab, 0, ShipDecks.Length - 1)], small, Dim, TextAnchor.MiddleLeft);
            Text(new Rect(Screen.width * 0.4f, 0f, Screen.width * 0.6f - pad, topH), $"모함 He-3  <b>{GameFlow.Bank:N0}</b>", label, Accent, TextAnchor.MiddleRight);

            // 왼쪽 시설 목록
            float navW = Mathf.Round(Mathf.Max(u * 10f, 240f * k));
            Rect nav = new Rect(0f, topH, navW, Screen.height - topH);
            Fill(nav, new Color(0.07f, 0.07f, 0.08f, 0.85f));
            Fill(new Rect(nav.xMax - t, nav.y, t, nav.height), new Color(Accent.r, Accent.g, Accent.b, 0.35f));
            float nx = pad * 0.8f, nw = navW - pad * 1.6f, ny = nav.y + pad, bh = u * 2f, gap = 8f * k;
            Text(new Rect(nx, ny, nw, uS * 1.4f), "시설", small, Dim, TextAnchor.MiddleLeft);
            ny += uS * 1.4f + 6f * k;
            for (int i = 0; i < ShipTabs.Length; i++)
            {
                if (Btn(new Rect(nx, ny, nw, bh), ShipTabs[i], true, out _, TextAnchor.MiddleLeft, shipTab == i)) { if (shipTab != i) { listSel = 0; MenuTurn.Reset(); } shipTab = i; }
                ny += bh + gap;
            }
            if (Btn(new Rect(nx, nav.yMax - pad - bh, nw, bh), "메인 메뉴 (Esc)", true, out _)) GameFlow.Show(FlowScreen.Title);
            Text(new Rect(nx, nav.yMax - pad - bh - uS * 1.6f, nw, uS * 1.4f), "Project_N " + BuildInfo.Version, small, new Color(1f, 1f, 1f, 0.3f), TextAnchor.MiddleLeft);

            // 지난 작전
            Rect area = new Rect(nav.xMax + pad, topH + pad, Screen.width - nav.xMax - pad * 2f, Screen.height - topH - pad * 2f);
            if (GameFlow.LastHaul.Has)
            {
                GameFlow.Haul hl = GameFlow.LastHaul;
                string node = NodeName(hl.Node);
                Text(new Rect(area.x, area.y, area.width, uS * 1.5f), $"지난 작전 · {node} · {(hl.Success ? "회수 성공" : "회수 실패")} · 채굴 {hl.Mined:N0} → 모함 +{hl.Gain:N0}", small, hl.Success ? Good : UpCol, TextAnchor.MiddleLeft);
                area.yMin += uS * 1.5f + 10f * k;
            }
            float sideW = Mathf.Round(Mathf.Clamp(area.width * 0.36f, u * 18f, u * 26f));
            Rect side = new Rect(area.xMax - sideW, area.y, sideW, area.height);
            Rect mid = new Rect(area.x, area.y, area.width - sideW - pad, area.height);
            if (shipTab != 1 && preview != null) preview.Show(null);   // v084 모듈 도감 그림은 그 탭에서만
            MenuCamera.SuitPreview = -1;   // v092 우주복 탭이 다시 넣음
            MenuCamera.FighterShow = null;   // v095 우주선 탭이 다시 넣음
            if (shipTab == 2 || shipTab == 4) TurnDrag(mid);   // v096 화기·우주선: 가운데를 잡고 돌림
            switch (shipTab)
            {
                case 0: DrawStarMap(new Rect(mid.x, mid.y + mid.height * MapTop, mid.width, mid.height * (1f - MapTop)), k); DrawBrief(side, k); break;   // v085 위 = 함교 홀로그램 · 아래 = 성도
                case 1: DrawModulesTab(mid, side, k); break;
                case 2: DrawWeaponsTab(mid, side, k); break;
                case 3: DrawSuitsTab(side, k); break;
                case 4: DrawShipsTab(side, k); break;
                default: DrawIntelTab(area, k); break;
            }
        }

        // v096 가운데(배경) 빈 곳을 왼쪽 버튼으로 잡고 끌면 진열된 모델이 돎 · v099 끄는 건 MenuTurn.Tick (새 Input System) · 여기선 자리만 알림
        private void TurnDrag(Rect zone)
        {
            MenuTurn.SetZone(zone);
            if (Event.current.type == EventType.Repaint && zone.width > 0f)
                Text(new Rect(zone.x + uL * 0.8f, zone.yMax - uS * 2f, zone.width, uS * 1.5f), "마우스로 끌어 좌우로 돌려 보기", small, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleLeft);
        }

        private static string NodeName(string id)
        {
            foreach (PlanetNode p in Planets) foreach (MapNode n in p.Nodes) if (n.Id == id) return p.Name + " " + n.Name;
            return id;
        }

        // 외행성계 성도: 왼쪽 끝 해 · 궤도 호 · 행성 (먼 행성일수록 덜 벌어지게 AU^0.6) · 행성 둘레 작은 점 = 작전 노드
        private const float MapTop = 0.3f;   // v085 성도는 가운데 칸 아래 (위 = 홀로 탁자 위 행성 홀로그램) · v088 위 빈 곳이 너무 넓었음 42% → 30%

        private void DrawStarMap(Rect r, float k)
        {
            // v085 고른 행성을 함교 홀로그램에 띄움 (색 · 고리 · 노드 · 고른 노드)
            PlanetNode hp = Planets[Mathf.Clamp(planetSel, 0, Planets.Length - 1)];
            MenuHolo.Col = hp.Col; MenuHolo.Ring = hp.Ring; MenuHolo.Nodes = hp.Nodes.Length; MenuHolo.Sel = nodeSel;
            // v088 뒤 함교가 밝아 잘 안 보였음 → 짙은 바탕 · 테두리 · 큰 행성·노드 · 밝은 글자
            Fill(r, new Color(0.02f, 0.045f, 0.06f, 0.9f));
            float t = Mathf.Max(1f, 2f * k);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.3f), 1f);
            Corners(r, new Color(Accent.r, Accent.g, Accent.b, 0.85f), t, uL);
            Text(new Rect(r.x + uL * 0.8f, r.y + uL * 0.5f, r.width, uB * 1.2f), "항법 · 성도", label, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(r.x + uL * 0.8f, r.y + uL * 0.5f + uB * 1.2f, r.width, uS * 1.5f), "행성 · 노드를 골라 출격 (노드마다 플레이 방식 · 보스가 다름)", small, new Color(MenuText.r, MenuText.g, MenuText.b, 0.7f), TextAnchor.MiddleLeft);
            Vector2 sun = new Vector2(r.x + r.width * 0.06f, r.center.y + uL * 0.6f);
            float maxR = r.width * 0.86f;
            float sr = Mathf.Round(22f * k);
            Disc(new Rect(sun.x - sr * 1.8f, sun.y - sr * 1.8f, sr * 3.6f, sr * 3.6f), new Color(1f, 0.85f, 0.5f, 0.12f));
            Disc(new Rect(sun.x - sr, sun.y - sr, sr * 2f, sr * 2f), new Color(1f, 0.9f, 0.6f));
            Text(new Rect(sun.x - 50f * k, sun.y + sr + 4f * k, 100f * k, uL * 1.3f), "태양", label, new Color(1f, 0.9f, 0.6f, 0.85f), TextAnchor.MiddleCenter);
            float dot = Mathf.Max(1f, Mathf.Round(2f * k));
            for (int i = 0; i < Planets.Length; i++)
            {
                PlanetNode p = Planets[i];
                float rad = maxR * Mathf.Pow(p.Au / 30.1f, 0.6f);
                Color oc = new Color(1f, 1f, 1f, p.Open ? 0.5f : 0.22f);
                int steps = Mathf.Max(24, Mathf.RoundToInt(rad / (7f * k)));
                for (int s = 0; s <= steps; s++)
                {
                    float a = Mathf.Lerp(-80f, 80f, s / (float)steps) * Mathf.Deg2Rad;
                    Vector2 q = sun + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                    if (r.Contains(q)) Fill(new Rect(q.x, q.y, dot, dot), oc);
                }
                float ang = p.Ang * Mathf.Deg2Rad;
                Vector2 c = sun + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
                float pr = Mathf.Round(16f * k * p.Size);
                Rect hitR = new Rect(c.x - pr - 18f * k, c.y - pr - 18f * k, pr * 2f + 36f * k, pr * 2f + 60f * k);
                bool hover = hitR.Contains(Event.current.mousePosition);
                Color col = p.Open ? p.Col : new Color(p.Col.r * 0.7f, p.Col.g * 0.7f, p.Col.b * 0.7f);
                if (p.Ring) Fill(new Rect(c.x - pr * 1.9f, c.y - t * 0.5f, pr * 3.8f, t), new Color(col.r, col.g, col.b, 0.7f));
                Disc(new Rect(c.x - pr, c.y - pr, pr * 2f, pr * 2f), col);
                // 노드 (위성·궤도): 행성 오른쪽 위로 작은 점 · 열린 곳은 연두
                for (int n = 0; n < p.Nodes.Length; n++)
                {
                    float na = (-50f + n * 40f) * Mathf.Deg2Rad;
                    Vector2 np = c + new Vector2(Mathf.Cos(na), Mathf.Sin(na)) * (pr + 14f * k);
                    float nr = Mathf.Max(3f, Mathf.Round(6f * k));
                    bool nsel = planetSel == i && nodeSel == n;
                    Color nc = p.Nodes[n].Open ? (nsel ? Accent : new Color(0.85f, 0.95f, 0.8f)) : new Color(1f, 1f, 1f, 0.5f);
                    if (p.Nodes[n].Open)   // 열린 노드: 천천히 숨 쉬는 테두리
                    {
                        float hr = nr * (1.8f + 0.35f * Mathf.Sin(Time.unscaledTime * 3f));
                        Disc(new Rect(np.x - hr, np.y - hr, hr * 2f, hr * 2f), new Color(nc.r, nc.g, nc.b, 0.25f));
                    }
                    Disc(new Rect(np.x - nr, np.y - nr, nr * 2f, nr * 2f), nc);
                }
                bool sel = planetSel == i;
                if (sel || hover) Corners(new Rect(c.x - pr - 8f * k, c.y - pr - 8f * k, pr * 2f + 16f * k, pr * 2f + 16f * k), sel ? Accent : new Color(1f, 1f, 1f, 0.6f), t, pr * 0.7f);
                Text(new Rect(c.x - 90f * k, c.y + pr + 10f * k, 180f * k, uL * 1.3f), p.Name, label, p.Open ? (sel ? Accent : MenuText) : new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
                Text(new Rect(c.x - 90f * k, c.y + pr + 10f * k + uL * 1.2f, 180f * k, uS * 1.4f), p.Open ? p.Sub : "미개척", small, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter);
                if (GUI.Button(hitR, GUIContent.none, GUIStyle.none)) { if (planetSel != i) nodeSel = 0; planetSel = i; Sfx.Play("ui.click"); }
            }
        }

        // 오른쪽: 고른 행성의 노드 목록 → 고른 노드 정보 → 출격
        private void DrawBrief(Rect r, float k)
        {
            PlanetNode p = Planets[Mathf.Clamp(planetSel, 0, Planets.Length - 1)];
            MapNode node = SelNode;
            Fill(r, MenuBg);
            float t = Mathf.Max(1f, 2f * k), pad = uL, u = uL;
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.5f), t);
            float x = r.x + pad, w = r.width - pad * 2f, y = r.y + pad;
            Text(new Rect(x, y, w, uB * 1.4f), p.Name, big, p.Open ? Accent : new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
            y += uB * 1.4f;
            Text(new Rect(x, y, w, uS * 1.5f), p.Sub + " · 노드 " + p.Nodes.Length, small, Dim, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 8f * k;
            float rh = u * 1.9f;
            for (int i = 0; i < p.Nodes.Length; i++)
            {
                MapNode n = p.Nodes[i];
                Rect br = new Rect(x, y, w, rh);
                if (Btn(br, n.Name, true, out _, TextAnchor.MiddleLeft, nodeSel == i)) nodeSel = i;
                Text(new Rect(br.x, br.y, br.width - u * 0.5f, br.height), n.Open ? n.Mode : "잠김 · " + n.Mode, small, n.Open ? Dim : new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleRight);
                y += rh + 6f * k;
            }
            y += 6f * k;
            Fill(new Rect(x, y, w, t), new Color(Accent.r, Accent.g, Accent.b, 0.5f));
            y += t + 14f * k;
            // v088 짧게: 플레이 방식 · 환경 · 나오는 적(그림 · 보스는 주황) · 보상
            Text(new Rect(x, y, w, uB * 1.3f), node.Mode, big, node.Open ? MenuText : new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
            y += uB * 1.3f + 8f * k;
            float lh = uL * 1.5f;
            if (!node.Open)
            {
                Text(new Rect(x, y, w, lh), "아직 갈 수 없는 노드 · 플레이 방식 기획 중", label, Dim, TextAnchor.MiddleLeft);
                y += lh;
            }
            else
            {
                Text(new Rect(x, y, w, lh), "환경 : " + node.Env, label, MenuText, TextAnchor.MiddleLeft);
                y += lh + 10f * k;
                if (node.Foes != null && node.Foes.Length > 0)
                {
                    const int Cols = 4;
                    float gp = 8f * k, tile = Mathf.Floor((w - gp * (Cols - 1)) / Cols), nameH = uS * 1.4f;
                    for (int i = 0; i < node.Foes.Length; i++)
                    {
                        string code = node.Foes[i];
                        bool boss = code == node.BossCode;
                        Rect tr = new Rect(x + (i % Cols) * (tile + gp), y + (i / Cols) * (tile + nameH + gp), tile, tile);
                        Color fc = boss ? BossCol : EnemyCol;
                        Fill(tr, boss ? new Color(0.22f, 0.08f, 0.03f, 0.75f) : new Color(0f, 0f, 0f, 0.35f));
                        Texture et = TechIcons.ForEnemy(code);
                        if (et != null) PixelRender.DrawImage(tr, et);   // v089 PS1 색감
                        else Text(tr, code, small, DimText, TextAnchor.MiddleCenter);
                        Frame(tr, new Color(fc.r, fc.g, fc.b, boss ? 0.95f : 0.35f), boss ? Mathf.Max(2f, 3f * k) : 1f);
                        if (boss) Text(new Rect(tr.x + 4f * k, tr.y + 2f * k, tr.width, uS * 1.4f), "보스", small, BossCol, TextAnchor.MiddleLeft);
                        EnemyDef ed = Codex.Def(code);
                        Text(new Rect(tr.x - gp * 0.5f, tr.yMax, tr.width + gp, nameH), ed != null ? ed.Name : code, small, boss ? BossCol : DimText, TextAnchor.MiddleCenter);
                    }
                    int rows = (node.Foes.Length + Cols - 1) / Cols;
                    y += rows * (tile + nameH + gp) + 6f * k;
                }
                Text(new Rect(x, y, w, lh), "보상 : " + node.Reward, label, MenuText, TextAnchor.MiddleLeft);
                y += lh;
            }
            float bh = u * 2.4f;
            // v081 출격 연출 (전투기 출격 · 정거장 투하 · 생략) — 작전 첫머리에 한 번
            float sh = u * 1.6f, gx = 6f * k, sy = r.yMax - pad - bh - 12f * k - sh;
            Text(new Rect(x, sy - uS * 1.5f, w, uS * 1.4f), "출격 연출", small, Dim, TextAnchor.MiddleLeft);
            float sw = (w - gx * 2f) / 3f;
            for (int i = 0; i < 3; i++)
                if (Btn(new Rect(x + i * (sw + gx), sy, sw, sh), DeployCinematic.KindNames[i], true, out _, TextAnchor.MiddleCenter, (int)DeployCinematic.Chosen == i)) DeployCinematic.Chosen = (DeployCinematic.Kind)i;
            if (Btn(new Rect(x, r.yMax - pad - bh, w, bh), node.Open ? "출격 (Enter)" : "잠김", node.Open, out _, TextAnchor.MiddleCenter, node.Open)) GameFlow.Deploy(node.Id);
        }

        // ── v079 관리 시설 (지금은 목록·정보만 · 해금·강화는 모함 He-3로 준비 중) ──
        private Rect ShipPanel(Rect r, float k, string head, string sub, out float x, out float w, out float y, string noteText = "해금 · 강화: 모함 He-3로 (준비 중)")
        {
            Fill(r, MenuBg);
            float t = Mathf.Max(1f, 2f * k), pad = uL;
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.5f), t);
            x = r.x + pad; w = r.width - pad * 2f; y = r.y + pad;
            Text(new Rect(x, y, w, uB * 1.4f), head, big, Accent, TextAnchor.MiddleLeft);
            y += uB * 1.4f;
            Text(new Rect(x, y, w, uS * 1.5f), sub, small, Dim, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 8f * k;
            Fill(new Rect(x, y, w, t), new Color(Accent.r, Accent.g, Accent.b, 0.5f));
            y += t + 10f * k;
            // 아래 안내
            wrap.fontSize = uF;
            float nh = uS * 3.2f;
            Rect note = new Rect(x, r.yMax - pad - nh, w, nh);
            Fill(new Rect(x, note.y - 8f * k, w, 1f), new Color(1f, 1f, 1f, 0.12f));
            Text(note, noteText, wrap, new Color(1f, 1f, 1f, 0.45f), TextAnchor.UpperLeft);
            return note;
        }

        private int ListRows(float x, float w, ref float y, float maxY, string[] names, string[] tags, float k)
        {
            float rh = uL * 1.7f, gap = 4f * k;
            int n = names.Length;
            for (int i = 0; i < n; i++)
            {
                if (y + rh > maxY) break;
                Rect br = new Rect(x, y, w, rh);
                if (Btn(br, names[i], true, out _, TextAnchor.MiddleLeft, listSel == i)) listSel = i;
                if (tags != null && !string.IsNullOrEmpty(tags[i])) Text(new Rect(br.x, br.y, br.width - uL * 0.5f, br.height), tags[i], small, new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleRight);
                y += rh + gap;
            }
            listSel = Mathf.Clamp(listSel, 0, Mathf.Max(0, n - 1));
            return listSel;
        }

        private void Detail(float x, float w, ref float y, string text, float k)
        {
            wrap.fontSize = uF;
            float hh = wrap.CalcHeight(new GUIContent(text), w);
            Text(new Rect(x, y, w, hh), text, wrap, MenuText, TextAnchor.UpperLeft);
            y += hh + 8f * k;
        }

        // ── v084 모듈 도감 (정보 분석의 적대 세력처럼): 왼쪽 목록(기본 · 해금 · 미해금) · 오른쪽 그림 · 수치 · 설명 ──
        //  그림: 메뉴 정거장에 있는 모듈은 그대로 찍고, 없는 모듈은 먼 진열대에 하나 지어 찍음 (ModuleShowroom → ModulePreview)
        //  해금: 처음 정거장에 있는 모듈 = 기본 · 나머지는 작전에서 한 번 지으면 해금 기록 (GameFlow.Unlocked)
        private static readonly ModuleType[] GalleryTypes =
        {
            ModuleType.Command, ModuleType.Core, ModuleType.Tether, ModuleType.Thruster, ModuleType.Interceptor, ModuleType.Defense, ModuleType.RobotArm,
            ModuleType.AuxPower, ModuleType.MannedMissile, ModuleType.MannedGatling, ModuleType.MannedRail,
            ModuleType.Hangar, ModuleType.Armory, ModuleType.DomeShield, ModuleType.DroneBay,
        };

        private Texture ModuleImage(ModuleType ty)
        {
            if (preview == null) return null;
            StationSection live = null;
            if (station != null)
                foreach (StationSection s in station.Sections)
                    if (s != null && s.Type == ty && s.State != SectionState.Lost) { live = s; break; }
            if (live == null) live = ModuleShowroom.Show(station, ty);
            preview.SpinDeg = 20f;   // v087 도감: 천천히 돎
            preview.Show(live, ModuleShowroom.LieDown(live));   // v087 큰 모듈은 연결 부위가 아래로 눕힘
            return live != null && preview.Ready ? preview.Texture : null;
        }

        private void DrawModulesTab(Rect mid, Rect r, float k)
        {
            float t = Mathf.Max(1f, 2f * k), u = uL, pad = uL * 0.8f;
            // 왼쪽 목록 (가운데는 비워 우물 속 정거장이 보이게)
            float lw = Mathf.Round(Mathf.Min(mid.width * 0.42f, u * 13f));
            Rect list = new Rect(mid.x, mid.y, lw, mid.height);
            Fill(list, new Color(0.05f, 0.06f, 0.07f, 0.8f));
            Frame(list, new Color(Accent.r, Accent.g, Accent.b, 0.4f), t);
            int opened = 0;
            foreach (ModuleType gt in GalleryTypes) if (GameFlow.Unlocked(gt)) opened++;
            float lx = list.x + pad * 0.7f, lwi = list.width - pad * 1.4f, ly = list.y + pad * 0.6f;
            Text(new Rect(lx, ly, lwi, uS * 1.5f), "모듈 도감", small, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(lx, ly, lwi, uS * 1.5f), $"해금 {opened} / {GalleryTypes.Length}", small, Dim, TextAnchor.MiddleRight);
            ly += uS * 1.5f + 6f * k;
            float rh = Mathf.Min(u * 1.75f, (list.yMax - pad * 0.6f - ly) / GalleryTypes.Length - 3f * k), gap = 3f * k;
            listSel = Mathf.Clamp(listSel, 0, GalleryTypes.Length - 1);
            for (int i = 0; i < GalleryTypes.Length; i++)
            {
                ModuleType gt = GalleryTypes[i];
                bool open = GameFlow.Unlocked(gt);
                Rect br = new Rect(lx, ly, lwi, rh);
                if (Btn(br, ModuleDefs.Get(gt).Name, true, out _, TextAnchor.MiddleLeft, listSel == i)) listSel = i;
                string tag = GameFlow.IsStart(gt) ? "기본" : open ? "해금" : "미해금";
                Text(new Rect(br.x, br.y, br.width - u * 0.4f, br.height), tag, small, GameFlow.IsStart(gt) ? new Color(1f, 1f, 1f, 0.4f) : open ? Good : new Color(1f, 0.6f, 0.35f, 0.8f), TextAnchor.MiddleRight);
                ly += rh + gap;
            }

            // 오른쪽 자세히
            ModuleType ty = GalleryTypes[listSel];
            ModuleDef d = ModuleDefs.Get(ty);
            bool unlocked = GameFlow.Unlocked(ty);
            Fill(r, MenuBg);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.5f), t);
            float x = r.x + pad, w = r.width - pad * 2f, y = r.y + pad;
            Text(new Rect(x, y, w, uB * 1.4f), d.Name, big, unlocked ? Accent : new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleLeft);
            string kind = ModuleDefs.IsManned(ty) ? "대형 포탑 (사령부 윗면)" : ModuleDefs.IsLarge(ty) ? "대형 모듈 (사령부 대각 특수 자리)" : d.Fixed ? "고정 모듈" : "기능 모듈";
            Text(new Rect(x, y, w, uB * 1.4f), GameFlow.IsStart(ty) ? "기본" : unlocked ? "해금" : "미해금", label, GameFlow.IsStart(ty) ? Dim : unlocked ? Good : new Color(1f, 0.6f, 0.35f), TextAnchor.MiddleRight);
            y += uB * 1.4f;
            Text(new Rect(x, y, w, uS * 1.5f), kind, small, Dim, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 6f * k;
            // 그림 (해금 전이면 어둡게 + 잠김 표시)
            float ih = Mathf.Round(Mathf.Min(w * 0.62f, r.height * 0.34f));
            Rect ir = new Rect(x, y, w, ih);
            Fill(ir, new Color(0f, 0f, 0f, 0.3f));
            Frame(ir, new Color(Accent.r, Accent.g, Accent.b, 0.25f), 1f);
            Texture tex = ModuleImage(ty);
            if (tex != null)
            {
                Color oc = GUI.color;
                if (!unlocked) GUI.color = new Color(0.35f, 0.38f, 0.42f, 1f);
                PixelRender.DrawImage(ir, tex);   // v089 PS1 색감
                GUI.color = oc;
            }
            else Text(ir, "그림 준비 중", small, DimText, TextAnchor.MiddleCenter);
            if (!unlocked) Text(new Rect(ir.x, ir.yMax - uS * 1.8f, ir.width - 8f * k, uS * 1.6f), "미해금 · 분석 자료 없음", small, new Color(1f, 0.6f, 0.35f), TextAnchor.MiddleRight);
            y += ih + 10f * k;
            // 수치
            string[,] rows =
            {
                { "건설 비용", d.Fixed ? "정해진 자리 (처음부터)" : $"He-3 {d.Build}" },
                { "내구도", d.Hp != null && d.Hp.Length > 0 ? $"{d.Hp[0]:0} (Lv1)" : "-" },
                { "동력", ty == ModuleType.AuxPower ? $"공급 +{d.Stat[0]:0} (사용 0)" : ty == ModuleType.Command ? $"공급 {d.Power[0]:0}" : d.Power != null && d.Power.Length > 0 ? $"사용 {d.Power[0]:0}" : "-" },
                { "최대 단계", $"Lv{ModuleDefs.MaxLevelOf(ty)}" },
            };
            float kw = u * 5.5f, lh = uL * 1.45f;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Text(new Rect(x, y, kw, lh), rows[i, 0], label, DimText, TextAnchor.MiddleLeft);
                Text(new Rect(x + kw, y, w - kw, lh), rows[i, 1], label, MenuText, TextAnchor.MiddleLeft);
                y += lh;
            }
            string st1 = StatText(ty, d, 1);
            Text(new Rect(x, y, w, lh), st1.Length > 0 ? "Lv1 · " + st1 : "갈래별 수치는 작전 중 콘솔의 테크 트리", small, Accent, TextAnchor.MiddleLeft);
            y += lh + 6f * k;
            Fill(new Rect(x, y, w, 1f), new Color(1f, 1f, 1f, 0.12f));
            y += 8f * k;
            wrap.fontSize = uF;
            float dh = wrap.CalcHeight(new GUIContent(d.Desc), w);
            Text(new Rect(x, y, w, dh), d.Desc, wrap, MenuText, TextAnchor.UpperLeft);
            y += dh + 10f * k;
            string how = GameFlow.IsStart(ty) ? "처음 정거장에 있는 모듈" : unlocked ? "해금 · 작전에서 지은 기록이 있음" : "해금 조건: 작전 중 한 번 지으면 분석 자료가 기록됨 (모함 He-3로 미리 해금은 준비 중)";
            float hh = wrap.CalcHeight(new GUIContent(how), w);
            Text(new Rect(x, Mathf.Min(y, r.yMax - pad - hh), w, hh), how, wrap, unlocked ? new Color(1f, 1f, 1f, 0.5f) : new Color(1f, 0.7f, 0.4f, 0.9f), TextAnchor.UpperLeft);
        }

        // ── v084 정보 분석 (작전 중 Esc 메뉴의 정보 분석과 같은 내용: 주요 모듈 · 요격 · 방어 · 적대 세력) ──
        private void DrawIntelTab(Rect area, float k)
        {
            float t = Mathf.Max(1f, 2f * k), pad = uL;
            Fill(area, new Color(MenuBg.r, MenuBg.g, MenuBg.b, 0.92f));
            Frame(area, new Color(Accent.r, Accent.g, Accent.b, 0.5f), t);
            Text(new Rect(area.x + pad, area.y + pad * 0.6f, area.width, uB * 1.2f), "정보 분석", title, MenuText, TextAnchor.MiddleLeft);
            float cy = area.y + pad * 0.6f + uB * 1.2f + 4f * k;
            Fill(new Rect(area.x + pad, cy, area.width - pad * 2f, t), Accent);
            cy += t + 12f * k;
            if (station == null) { Text(new Rect(area.x + pad, cy, area.width, uS * 1.5f), "정거장 자료를 불러오는 중", small, Dim, TextAnchor.MiddleLeft); return; }
            DrawInfoPage(new Rect(area.x + pad, cy, area.width - pad * 2f, area.yMax - pad - cy), k);
        }

        private void DrawWeaponsTab(Rect mid, Rect r, float k)
        {
            Rect note = ShipPanel(r, k, "화기", "1인칭 무장 · 무기고 · 해금 (예정)", out float x, out float w, out float y);
            WeaponDef[] all = WeaponDefs.All;
            var names = new string[all.Length];
            var tags = new string[all.Length];
            for (int i = 0; i < all.Length; i++) { names[i] = all[i].Name; tags[i] = all[i].Role; }
            float listMax = note.y - uL * 6f;
            int sel = ListRows(x, w, ref y, listMax, names, tags, k);
            y = Mathf.Max(y, listMax) + 6f * k;
            WeaponDef d = all[sel];
            string mag = d.Mag > 0 ? $"탄창 {d.Mag} · " : "";
            Detail(x, w, ref y, $"{d.Name} ({d.Short})\n피해 {d.Damage:0}{(d.Pellets > 1 ? " ×" + d.Pellets : "")} · 연사 {d.Rate:0.##}/초 · {mag}사거리 {d.Range:0}m", k);
            // v085 무기는 조병창 진열 탁자 회전판 위에 실제 모델로 올림 (MenuCamera → MenuWeapon) · 화면 그림 진열은 없앰
            MenuCamera.WeaponCode = d.Code;
            Text(new Rect(mid.x + uL * 0.8f, mid.y + uL * 0.5f, mid.width, uS * 1.5f), "조병창 · 진열 탁자  —  " + d.Name, small, Accent, TextAnchor.MiddleLeft);
        }

        // ── v088 우주복: 슈트 종류(공짜 · 언제든 바꿈) + 강화(모함 He-3 · 이 PC에 저장) → 작전에 그대로 가져감 · v092 기본형 + 해금 ──
        //  예전 작전 중 사령부 '슈트 강화' 창을 옮김 (판 안에서는 할 일이 많아 늘 뒤로 밀렸음)
        private int suitPeek = -1;   // v092 우주복 탭: 눌러 본 잠긴 슈트 (-1 = 입은 슈트)

        private void DrawSuitsTab(Rect r, float k)
        {
            Rect note = ShipPanel(r, k, "우주복", "슈트 종류 · 해금 · 강화 (모함 He-3 · 작전에 그대로 가져감)", out float x, out float w, out float y,
                "해금한 슈트는 언제든 바꿔 입음 · 산 강화는 남음 (전용 강화는 그 슈트를 입었을 때만 효과)");
            float u = uL, gx = 6f * k;
            SuitKind worn = Upgrades.Suit;
            if (suitPeek >= 0 && Upgrades.Unlocked((SuitKind)suitPeek)) suitPeek = -1;
            SuitKind view = suitPeek >= 0 ? (SuitKind)suitPeek : worn;
            MenuCamera.SuitPreview = suitPeek;   // 정비창 행거에 미리 입혀 봄
            // v092 종류 (네 칸: 기본형 · 정비형 · 전투형 · 기동형) · 잠긴 슈트는 눌러서 미리 봄 · 아래 줄 = 착용 중 / 해금 값
            int n = Upgrades.Suits.Length + 1;
            float sw = (w - gx * (n - 1)) / n, sh = u * 2f;
            for (int i = 0; i < n; i++)
            {
                SuitDef d = i == 0 ? Upgrades.BaseSuit : Upgrades.Suits[i - 1];
                bool open = Upgrades.Unlocked(d.Kind);
                Rect br = new Rect(x + i * (sw + gx), y, sw, sh);
                if (Btn(br, d.Short, true, out _, TextAnchor.MiddleCenter, view == d.Kind))
                {
                    if (open) { suitPeek = -1; Upgrades.SetSuit(d.Kind); }
                    else suitPeek = (int)d.Kind;
                }
                string st = d.Kind == worn ? "착용 중" : open ? "해금됨" : $"잠김 · {d.Unlock}";
                Text(new Rect(br.x, br.yMax + 2f * k, br.width, uS * 1.4f), st, small, d.Kind == worn ? Good : open ? DimText : UpCol, TextAnchor.MiddleCenter);
            }
            y += sh + 2f * k + uS * 1.4f + 10f * k;
            wrap.fontSize = uF;
            SuitDef vd = view == SuitKind.None ? Upgrades.BaseSuit : Upgrades.SuitOf(view) ?? Upgrades.BaseSuit;
            bool vOpen = Upgrades.Unlocked(vd.Kind);
            Text(new Rect(x, y, w, uS * 1.6f), vd.Name, label, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, w, uS * 1.6f), vd.Kind == worn ? "착용 중" : vOpen ? "해금됨" : "잠김 (미리 보기)", small, vd.Kind == worn ? Good : vOpen ? DimText : UpCol, TextAnchor.MiddleRight);
            y += uS * 1.6f + 2f * k;
            Text(new Rect(x, y, w, uS * 1.5f), vd.Passive, small, MenuText, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 4f * k;
            float dh = wrap.CalcHeight(new GUIContent(vd.Desc), w);
            Text(new Rect(x, y, w, dh), vd.Desc, wrap, DimText, TextAnchor.UpperLeft);
            y += dh + 8f * k;
            if (!vOpen)
            {
                // 해금 (모함 He-3) → 바로 입음
                string why = Upgrades.UnlockBlock(vd.Kind);
                float bh = u * 2f;
                if (Btn(new Rect(x, y, w, bh), $"해금 · 모함 He-3 {vd.Unlock}  (보유 {GameFlow.Bank:N0})", why == null, out _, TextAnchor.MiddleCenter, false)
                    && Upgrades.UnlockSuit(vd.Kind)) suitPeek = -1;
                y += bh + 2f * k;
                if (why != null) { Text(new Rect(x, y, w, uS * 1.4f), why, small, UpCol, TextAnchor.MiddleLeft); y += uS * 1.4f; }
                y += 8f * k;
            }
            Fill(new Rect(x, y, w, 1f), new Color(1f, 1f, 1f, 0.12f));
            y += 8f * k;
            Text(new Rect(x, y, w, uS * 1.5f), "강화", small, Accent, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 4f * k;
            // 강화 (전용 먼저 · 공통 다음): 이름 + 단계 칸 / 다음 효과 · 오른쪽 사기 버튼
            float rh = u * 2.5f, bw = u * 5.2f;
            foreach (UpgradeDef up in Upgrades.SuitUpgrades(view))
            {
                if (y + rh > note.y - 10f * k) break;
                int lv = Upgrades.Owned(up.Code);
                bool max = lv >= up.Max;
                string why = Upgrades.MetaBlock(up);
                Rect row = new Rect(x, y, w, rh);
                Fill(row, new Color(0f, 0f, 0f, 0.22f));
                float tx = x + u * 0.4f, tw = w - bw - u * 0.8f;
                Text(new Rect(tx, y + 3f * k, tw, rh * 0.5f), up.Name + (up.Kind != SuitKind.None ? "" : "  · 공통"), label, MenuText, TextAnchor.MiddleLeft);
                // 단계 칸
                float pw = Mathf.Round(u * 0.55f), ph = Mathf.Max(2f, Mathf.Round(4f * k));
                for (int i = 0; i < up.Max; i++)
                    Fill(new Rect(tx + i * (pw + 3f * k), y + rh * 0.5f - ph * 0.5f + 2f * k, pw, ph), i < lv ? Accent : new Color(1f, 1f, 1f, 0.18f));
                Text(new Rect(tx, y + rh * 0.5f, tw, rh * 0.5f - 3f * k), max ? up.Effect[up.Max - 1] + " (최고)" : $"다음: {up.Effect[lv]}", small, max ? Good : DimText, TextAnchor.MiddleLeft);
                Rect br = new Rect(row.xMax - bw - u * 0.3f, y + rh * 0.18f, bw, rh * 0.64f);
                string bt = max ? "최고" : $"He-3 {up.Cost[lv]}";
                if (Btn(br, bt, why == null, out _, TextAnchor.MiddleCenter, false)) Upgrades.MetaBuy(up);   // 모함 He-3가 모자라면 흐리게
                y += rh + 5f * k;
            }
        }

        // ── v095 우주선: 함재기 고르기 (1인승 4 · 2인승 3은 모델 제작 중 = 보기만) · 스탯 · 고유 스킬 · 무장 장착/탈거 → 정거장 격납고에서 출격 (v096~) ──
        private int craftView = -1;      // 보고 있는 기체 (-1 = 출격 기체)
        private int craftPick = -1;      // 무장을 고르는 칸 (-1 = 없음)

        private void DrawShipsTab(Rect r, float k)
        {
            Rect note = ShipPanel(r, k, "우주선", "함재기 · 무장 장착 (정거장 격납고에서 출격)", out float x, out float w, out float y,
                "지금은 모든 기체·무장이 열려 있음 (테스트) · 조종 개편 v096 · 무장 사격 v097 · 고유 스킬 v098 예정");
            float u = uL, gx = 6f * k;
            FighterDef sel = Fighters.Selected;
            if (craftView < 0 || craftView >= Fighters.All.Length) craftView = System.Array.IndexOf(Fighters.All, sel);
            FighterDef f = Fighters.All[craftView];
            MenuCamera.FighterShow = f.Ready ? f.Code : null;   // 격납고에 이 기체를 세움
            // 기체 칸 (세 칸씩): 1인승 (HERO01 + 넷) · 2인승 셋 (흐리게 · 눌러서 보기만)
            float bh = u * 1.8f, bw = (w - gx * 2f) / 3f;
            for (int grp = 0; grp < 2; grp++)
            {
                Text(new Rect(x, y, w, uS * 1.3f), grp == 0 ? "1인승" : "2인승 · 모델 제작 중", small, DimText, TextAnchor.MiddleLeft);
                y += uS * 1.3f + 2f * k;
                int col = 0;
                for (int i = 0; i < Fighters.All.Length; i++)
                {
                    FighterDef d = Fighters.All[i];
                    if ((d.Seats > 1) != (grp == 1)) continue;
                    if (col == 3) { col = 0; y += bh + gx; }
                    Rect br = new Rect(x + col * (bw + gx), y, bw, bh);
                    if (Btn(br, d.Name, true, out _, TextAnchor.MiddleCenter, craftView == i)) { craftView = i; craftPick = -1; Fighters.Select(d); MenuTurn.Reset(); }
                    if (d == sel) Fill(new Rect(br.x + 3f * k, br.yMax - 3f * k, br.width - 6f * k, Mathf.Max(1f, 2f * k)), Good);
                    else if (!d.Ready) Fill(br, new Color(0f, 0f, 0f, 0.35f));
                    col++;
                }
                y += bh + 6f * k;
            }
            y += 4f * k;
            wrap.fontSize = uF;
            // 이름 · 상태
            Text(new Rect(x, y, w, uS * 1.6f), $"{f.Name} · {f.Nick}", label, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, w, uS * 1.6f), f == sel ? "출격 기체" : f.Ready ? "" : "모델 제작 중", small, f == sel ? Good : UpCol, TextAnchor.MiddleRight);
            y += uS * 1.6f + 2f * k;
            float rh0 = wrap.CalcHeight(new GUIContent(f.Role), w);
            Text(new Rect(x, y, w, rh0), f.Role, wrap, DimText, TextAnchor.UpperLeft);
            y += rh0 + 6f * k;
            if (craftPick >= 0 && craftPick < f.Slots.Length) { DrawCraftPicker(f, craftPick, x, w, ref y, note.y - 10f * k, k); return; }
            // 스탯 (1~5칸) 두 줄
            string[] sn = { "속도", "가속", "선회", "내구", "화력" };
            int[] sv = { f.Spd, f.Acc, f.Turn, f.Hull, f.Fire };
            float cw = (w - gx) / 2f, sh = uS * 1.45f, pw = Mathf.Round(u * 0.7f), ph = Mathf.Max(2f, Mathf.Round(5f * k));
            for (int i = 0; i < sn.Length; i++)
            {
                float cx = x + (i % 2) * (cw + gx), cy = y + (i / 2) * sh;
                Text(new Rect(cx, cy, cw, sh), sn[i], small, MenuText, TextAnchor.MiddleLeft);
                float px = cx + u * 2.6f;
                for (int p = 0; p < 5; p++)
                    Fill(new Rect(px + p * (pw + 3f * k), cy + sh * 0.5f - ph * 0.5f, pw, ph), p < sv[i] ? Accent : new Color(1f, 1f, 1f, 0.16f));
            }
            y += Mathf.Ceil(sn.Length / 2f) * sh + 6f * k;
            // 고유 스킬
            // v102 테스트 비행 (이 기체로 바로 격납고 출격 · 적 물결 없음)
            if (f.Ready)
            {
                float tb = u * 1.7f;
                if (Btn(new Rect(x, y, w, tb), "테스트 비행 · 이 기체로 바로 출격 (표적 드론만)", !GameFlow.Busy, out _, TextAnchor.MiddleCenter, false)) { Sfx.Play("ui.select"); GameFlow.StartTest(f.Code); }
                y += tb + 6f * k;
            }
            Text(new Rect(x, y, w, uS * 1.5f), "고유 스킬 · " + f.Skill, small, Accent, TextAnchor.MiddleLeft);
            y += uS * 1.5f;
            float kh = wrap.CalcHeight(new GUIContent(f.SkillDesc), w);
            Text(new Rect(x, y, w, kh), f.SkillDesc, wrap, MenuText, TextAnchor.UpperLeft);
            y += kh + 8f * k;
            Fill(new Rect(x, y, w, 1f), new Color(1f, 1f, 1f, 0.12f));
            y += 6f * k;
            // 무장 칸: 칸 이름 · 단 무장 · 바꾸기 / 떼기
            Text(new Rect(x, y, w, uS * 1.5f), "무장", small, Accent, TextAnchor.MiddleLeft);
            if (f.Ready && Btn(new Rect(x + w - u * 5f, y, u * 5f, uS * 1.5f), "기본으로", true, out _, TextAnchor.MiddleCenter, false)) Fighters.ResetLoadout(f);
            y += uS * 1.5f + 4f * k;
            float rh = u * 2.3f, bw2 = u * 3.6f;
            for (int i = 0; i < f.Slots.Length; i++)
            {
                if (y + rh > note.y - 10f * k) break;
                SlotDef sd = f.Slots[i];
                CraftWeaponDef wd = Fighters.Equipped(f, i);
                Rect row = new Rect(x, y, w, rh);
                Fill(row, new Color(0f, 0f, 0f, 0.22f));
                float tx = x + u * 0.4f, tw = w - bw2 * 2f - u * 1.2f;
                Text(new Rect(tx, y + 2f * k, tw, rh * 0.5f), Fighters.SlotName(sd, wd), small, DimText, TextAnchor.MiddleLeft);
                Text(new Rect(tx, y + rh * 0.48f, tw, rh * 0.5f), wd != null ? $"{wd.Code}  {wd.Name}" : "— 비어 있음", label, wd != null ? MenuText : UpCol, TextAnchor.MiddleLeft);
                Rect b1 = new Rect(row.xMax - bw2 * 2f - u * 0.5f, y + rh * 0.18f, bw2, rh * 0.64f);
                Rect b2 = new Rect(row.xMax - bw2 - u * 0.3f, y + rh * 0.18f, bw2, rh * 0.64f);
                if (Btn(b1, "바꾸기", f.Ready, out _, TextAnchor.MiddleCenter, false)) craftPick = i;
                if (Btn(b2, "떼기", f.Ready && wd != null, out _, TextAnchor.MiddleCenter, false)) Fighters.Unequip(f, i);
                y += rh + 4f * k;
            }
        }

        // 칸에 맞는 무장 목록 (같은 규격 · 시안 11 터렛은 L 또는 M) · 누르면 장착
        private void DrawCraftPicker(FighterDef f, int slot, float x, float w, ref float y, float maxY, float k)
        {
            float u = uL;
            SlotDef sd = f.Slots[slot];
            CraftWeaponDef cur = Fighters.Equipped(f, slot);
            Text(new Rect(x, y, w, uS * 1.5f), $"{Fighters.SlotName(sd, cur)} 칸에 달 무장", small, Accent, TextAnchor.MiddleLeft);
            if (Btn(new Rect(x + w - u * 4f, y, u * 4f, uS * 1.5f), "닫기", true, out _, TextAnchor.MiddleCenter, false)) craftPick = -1;
            y += uS * 1.5f + 4f * k;
            float rh = u * 2.3f;
            foreach (CraftWeaponDef wd in Fighters.Guns)
            {
                if (!Fighters.Fits(sd, wd)) continue;
                if (y + rh > maxY) break;
                Rect row = new Rect(x, y, w, rh);
                bool on = wd == cur;
                if (Btn(row, "", true, out _, TextAnchor.MiddleLeft, on)) { Fighters.Equip(f, slot, wd); craftPick = -1; }
                float tx = x + u * 0.5f, tw = w - u;
                string size = sd.TwinM && wd.Size == WSize.M ? "  (M × 2)" : "";
                Text(new Rect(tx, y + 2f * k, tw, rh * 0.5f), $"{wd.Code}  {wd.Name}{size}", label, on ? Good : MenuText, TextAnchor.MiddleLeft);
                Text(new Rect(tx, y + 2f * k, tw, rh * 0.5f), Fighters.Stars(wd.Tier), small, UpCol, TextAnchor.MiddleRight);
                Text(new Rect(tx, y + rh * 0.5f, tw, rh * 0.5f - 2f * k), wd.Desc, small, DimText, TextAnchor.MiddleLeft);
                y += rh + 4f * k;
            }
        }
    }
}
