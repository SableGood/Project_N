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
    //  키: Enter = 다음(싱글플레이 → 출격) · Esc = 뒤로 · v149 모함에서 F = 안을 걸어 다니기
    public partial class GrayboxHUD
    {
        private bool menuOptions;
        private static readonly Color BossCol = new Color(1f, 0.5f, 0.15f);   // v088 작전 창 보스 그림 테두리 (주황)
        private int shipTab, planetSel = 3, nodeSel, listSel;

        // v079 노드 방식: 행성(또는 위성)마다 고유한 플레이 방식 · 고유 보스 (사용자 예시: 시간 제한 목표 파괴 · 유성우 생존 · 적대 세력 생존)
        //  v139 네 곳 모두 열림 (먼저 다 해 보며 맞추기 · 해금은 나중) · 규칙·수치 = StageDef · 진행 = DebrisSpawner.Nodes
        private class MapNode
        {
            public string Id, Name, Mode, Boss;
            public bool Open, Sub;                 // v178 Sub = 작은 작전
            public string Env, Reward, BossCode;   // v088 오른쪽 작전 창: 환경 · 보상 · 보스(아이콘 색을 달리)
            public string Title = "궤도 방어전", Time = "약 7분";   // v139 작전 창 제목 · 걸리는 시간
            public string[] Steps = { "모듈을 지어 정거장 확장", "적 모함 쪽을 막기", "3:00 공격 방향이 바뀜", "6:00 적 모함 격파" };   // 플레이 방식 그림 넷의 글
            public string[] Foes;                  //       나오는 적 (정보 분석 적대 세력 그림)
        }

        private class PlanetNode
        {
            public string Id, Name, Sub;
            public float Au, Ang, Size, NodeAng = -52f, NodeStep = 46f;   // v148 NodeAng = 첫 노드가 놓이는 쪽 (오른쪽 끝 행성은 왼쪽 위)
            public Color Col;
            public bool Ring;
            public MapNode[] Nodes;
            public bool Open => NodeStars.PlanetOpen(Id);   // v181 별
        }

        private static readonly PlanetNode[] Planets =
        {
            new PlanetNode { Id = "jupiter", Name = "목성", Sub = "5.2 AU", Au = 5.2f, Ang = -38f, Size = 1.5f, Col = new Color(0.82f, 0.68f, 0.52f),
                NodeAng = -118f, Nodes = Set("jup", new MapNode { Id = "io", Name = "이오", Mode = "시간 제한 · 목표 파괴", Boss = "이오 주포대", Open = true, Title = "포대 기습", Time = "약 6분",
                    Steps = new[] { "포대 셋이 정거장을 포위", "대형 포탑·함재기로 파괴", "방사선 폭풍엔 동력 -25%", "5:00 넘기면 일제 사격" },
                    Reward = "보너스 He-3 150", BossCode = "EN07", Foes = new[] { "EN07", "EN10", "EN01", "EN02", "EN03", "EN04" } }) },
            new PlanetNode { Id = "saturn", Name = "토성", Sub = "9.5 AU", Au = 9.5f, Ang = 30f, Size = 1.3f, Col = new Color(0.9f, 0.82f, 0.6f), Ring = true,
                NodeAng = -130f, NodeStep = 36f, Nodes = Set("sat", new MapNode { Id = "rings", Name = "고리 궤도", Mode = "유성우 생존", Boss = "얼음 위성 조각", Open = true, Title = "고리 폭풍", Time = "약 7분",
                    Steps = new[] { "적 없이 파편만 쏟아짐", "쏟아지는 방향이 계속 바뀜", "방어 모듈로 넓게 막기", "5:00 얼음 조각 충돌 전 파괴" },
                    Reward = "보너스 He-3 120", BossCode = "EN08", Foes = new[] { "EN08" } }) },
            new PlanetNode { Id = "uranus", Name = "천왕성", Sub = "19.2 AU", Au = 19.2f, Ang = -16f, Size = 1f, Col = new Color(0.62f, 0.86f, 0.88f),
                NodeAng = -118f, Nodes = Set("ura", new MapNode { Id = "miranda", Name = "미란다", Mode = "적대 세력 생존", Boss = "쌍둥이 포격함", Open = true, Title = "매복 돌파", Time = "약 7분",
                    Steps = new[] { "모함 없이 사방에서 습격", "예고는 8초뿐", "레이더 거리 60%", "5:30 쌍둥이 포격함 격파" },
                    Reward = "보너스 He-3 180", BossCode = "EN05", Foes = new[] { "EN05", "EN10", "EN01", "EN02", "EN03", "EN04" } }) },
            new PlanetNode
            {
                Id = "neptune", Name = "해왕성", Sub = "30.1 AU", Au = 30.1f, Ang = 12f, Size = 1f, Col = new Color(0.33f, 0.5f, 0.95f), NodeAng = -172f,
                Nodes = Set("nep", new MapNode
                    {
                        Id = "triton", Name = "트리톤 저궤도", Mode = "서바이벌 · 무한 모드", Boss = "EN06 배틀크루저", Open = true,
                        Env = "데브리", Reward = "채굴한 He-3", BossCode = "EN06",
                        Foes = new[] { "EN06", "EN10", "EN01", "EN02", "EN03", "EN04", "EN05", "EN06A" },
                    }),
            },
            // v148 명왕성 · 카론
            new PlanetNode { Id = "pluto", Name = "명왕성", Sub = "39.5 AU", Au = 39.5f, Ang = 34f, Size = 0.8f, Col = new Color(0.86f, 0.72f, 0.6f), NodeAng = 150f,
                Nodes = Set("plu", new MapNode { Id = "charon", Name = "카론", Mode = "모함 호위", Boss = "공성함", Open = true, Title = "도약 엄호", Time = "약 7분",
                    Steps = new[] { "모함이 5:30 동안 도약 준비", "적의 절반은 모함에 붙음", "선체 50% 아래면 준비가 느려짐", "5:00 공성함의 충전을 끊기" },
                    Reward = "보너스 He-3 220", BossCode = "EN09", Foes = new[] { "EN09", "EN10", "EN01", "EN02", "EN03", "EN04", "EN05" } }) },
        };

        private static readonly string[] ShipTabs = { "미션 출격", "모듈", "화기", "우주복", "우주선", "정보 분석", "모함" };   // v084 정보 분석 (작전 중 Esc 메뉴와 같은 내용) · v092 '관리' 뺌
        private static readonly string[] ShipDecks = { "함교", "정거장 우물", "조병창", "정비창", "격납고 · 캐터펄트", "함교 아래층 · 정보실", "모함 밖" };   // v081 시설마다 모함 안 자리 (뒤 배경) · v083 조병창·정비창 (사용자 새 모델)

        private MapNode SelNode
        {
            get
            {
                PlanetNode p = Planets[Mathf.Clamp(planetSel, 0, Planets.Length - 1)];
                return p.Nodes[Mathf.Clamp(nodeSel, 0, p.Nodes.Length - 1)];
            }
        }

        private static bool OnTitle => GameFlow.Screen == FlowScreen.Title || GameFlow.Screen == FlowScreen.Start;   // v200 메인메뉴(Start) · 게임 모드 선택(Title)이 같은 목록 모양 · v209 배경은 다름

        // 메뉴 동안 Update: Esc = 뒤로 · Enter = 다음
        private void MenuUpdate()
        {
            if (GameFlow.Screen == FlowScreen.Title && !Save.Ready) { ResetSlots(); GameFlow.NeedUser(); }   // v191
            bool aboard = GameFlow.Screen == FlowScreen.Mothership;
            if (aboard) Save.Tick(Time.unscaledDeltaTime);   // v146 저장소 플레이 시간
            else ShipWalk.Stop();
            MenuCamera.Focus = GameFlow.Screen == FlowScreen.Start ? MenuFocus.Title : GameFlow.Screen == FlowScreen.Title ? MenuFocus.Gate : GameFlow.Screen == FlowScreen.Slots || GameFlow.Screen == FlowScreen.Multi ? MenuFocus.Slots : ShipWalk.Active ? MenuFocus.Walk : (MenuFocus)(1 + Mathf.Clamp(shipTab, 0, ShipTabs.Length - 1));
            if (GameFlow.Busy) return;   // v146 화면이 바뀌는 동안
            if (aboard && ShipWalk.Active) { WalkUpdate(); return; }   // v149 모함 안 걷기 (GrayboxHUD.Walk.cs)
            if (aboard && GB.Pressed(Key.F) && ShipWalk.Ready) { ShipWalk.Enter(shipTab); return; }
            if (OnTitle && !menuOptions) TitleKeys();   // v138
            if (GameFlow.Screen == FlowScreen.Slots) SlotKeys2();   // v146
            if (GameFlow.Screen == FlowScreen.Multi) MultiKeys();   // v170
            if (GB.Pressed(Key.Escape))
            {
                if (menuOptions) menuOptions = false;
                else if (aboard && ShipWalk.Away) ShipWalk.Enter(shipTab);   // v149 걷던 자리로
                else if (aboard) GameFlow.Show(FlowScreen.Title);   // v191 게임 모드 선택으로
                else if (GameFlow.Screen == FlowScreen.Title) OpenSlots();   // v200 한 칸 앞 = 저장소
                else if (GameFlow.Screen == FlowScreen.Slots) SlotBack();
                else if (GameFlow.Screen == FlowScreen.Multi) MultiBack();
            }
            if (GB.Pressed(Key.Enter) || GB.Pressed(Key.NumpadEnter))
            {
                if (OnTitle && !menuOptions) TitleEnter();
                else if (GameFlow.Screen == FlowScreen.Slots) SlotEnter(slotSel);
                else if (GameFlow.Screen == FlowScreen.Multi) MultiEnter();
                else if (aboard && shipTab == 0 && NodeStars.Block(Planets[planetSel].Id, SelNode.Id) == null) GameFlow.Deploy(SelNode.Id);
            }
        }

        private void DrawFlowMenu(float k)
        {
            if (GameFlow.Screen == FlowScreen.Mothership && ShipWalk.Active) DrawWalk();   // v149
            else if (GameFlow.Screen == FlowScreen.Mothership) DrawMothership(k);
            else if (GameFlow.Screen == FlowScreen.Slots) DrawSlots(k);   // v146
            else if (GameFlow.Screen == FlowScreen.Multi) DrawMulti(k);   // v170
            else DrawTitle(k);
        }

        // ── 메인 메뉴 ──
        // 옵션 = 일시정지 메뉴의 '설정' 탭과 같은 내용
        private void DrawMenuOptions(Rect r, float k)
        {
            r.width = Mathf.Min(r.width, 1200f * k);
            Fill(r, MenuBg);
            float t = Mathf.Max(1f, 2f * k), pad = 24f * k;
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.6f), t);
            Rect content = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
            Text(new Rect(content.x, content.y, content.width, uB * 1.2f), "옵션", head, MenuText, TextAnchor.MiddleLeft);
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
            float u = uL, pad = 24f * k, navW = ShipNav();   // v141 다시 왼쪽 세로 목록 (v135~v140 위 가로 탭)
            // 지난 작전
            Rect area = new Rect(navW + pad, pad, Screen.width - navW - pad * 2f, Screen.height - pad * 2f);
            if (GameFlow.LastHaul.Has)
            {
                GameFlow.Haul hl = GameFlow.LastHaul;
                string node = NodeName(hl.Node);
                Text(new Rect(area.x, area.y, area.width, uS * 1.5f), $"지난 작전 · {node} · {(hl.Success ? "회수 성공" : "회수 실패")} · 채굴 {hl.Mined:N0} → 모함 +{hl.Gain:N0}", small, hl.Success ? Good : UpCol, TextAnchor.MiddleLeft);
                area.yMin += uS * 1.5f + 10f * k;
            }
            float sideW = shipTab == 0 || shipTab == 2 ? Mathf.Round(Mathf.Clamp(area.width * 0.44f, 600f * k, 740f * k)) : Mathf.Round(Mathf.Clamp(area.width * 0.36f, u * 18f, u * 26f));
            Rect side = new Rect(area.xMax - sideW, area.y, sideW, area.height);
            Rect mid = new Rect(area.x, area.y, area.width - sideW - pad, area.height);
            if (shipTab != 1 && preview != null) preview.Show(null);   // v084 모듈 도감 그림은 그 탭에서만
            MenuCamera.SuitPreview = -1;   // v092 우주복 탭이 다시 넣음
            MenuCamera.FighterShow = null;   // v095 우주선 탭이 다시 넣음
            MenuCamera.SuitBack = false;   // v187 부품 쪽이 다시 넣음
            MenuCamera.PaintPeek = -1;     // v195 도장 쪽이 다시 넣음
            if (shipTab == 2 || shipTab == 3 || shipTab == 4 || shipTab == 6) TurnDrag(mid);   // v096 화기·우주선: 가운데를 잡고 돌림
            switch (shipTab)
            {
                case 0: DrawStarMap(mid, k); DrawBrief(side, k); break;   // v135 성도가 가운데 칸 전체
                case 1: DrawModulesTab(mid, side, k); break;
                case 2: DrawWeaponsTab(mid, side, k); break;
                case 3: DrawSuitsTab(side, k); break;
                case 4: DrawShipsTab(side, k); break;
                case 6: DrawHullTab(side, k); break;   // v146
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

        // ── v079 관리 시설 (지금은 목록·정보만 · 해금·강화는 모함 He-3로 준비 중) ──
        private Rect ShipPanel(Rect r, float k, string head, string sub, out float x, out float w, out float y, string noteText = "해금 · 강화: 모함 He-3로 (준비 중)")
        {
            Fill(r, MenuBg);
            float t = Mathf.Max(1f, 2f * k), pad = uL;
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.5f), t);
            x = r.x + pad; w = r.width - pad * 2f; y = r.y + pad;
            Text(new Rect(x, y, w, uB * 1.4f), head, this.head, Accent, TextAnchor.MiddleLeft);
            y += uB * 1.4f;
            Text(new Rect(x, y, w, uS * 1.5f), sub, small, Dim, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 8f * k;
            Fill(new Rect(x, y, w, t), new Color(Accent.r, Accent.g, Accent.b, 0.5f));
            y += t + 10f * k;
            // 아래 안내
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
            Text(new Rect(x, y, w, uB * 1.4f), d.Name, head, unlocked ? Accent : new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleLeft);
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
            Text(new Rect(area.x + pad, area.y + pad * 0.6f, area.width, uB * 1.2f), "정보 분석", head, MenuText, TextAnchor.MiddleLeft);
            float cy = area.y + pad * 0.6f + uB * 1.2f + 4f * k;
            Fill(new Rect(area.x + pad, cy, area.width - pad * 2f, t), Accent);
            cy += t + 12f * k;
            if (station == null) { Text(new Rect(area.x + pad, cy, area.width, uS * 1.5f), "정거장 자료를 불러오는 중", small, Dim, TextAnchor.MiddleLeft); return; }
            DrawInfoPage(new Rect(area.x + pad, cy, area.width - pad * 2f, area.yMax - pad - cy), k);
        }

        // ── v088 우주복: 슈트 종류(공짜 · 언제든 바꿈) + 강화(모함 He-3 · 이 PC에 저장) → 작전에 그대로 가져감 · v092 기본형 + 해금 ──
        //  예전 작전 중 사령부 '슈트 강화' 창을 옮김 (판 안에서는 할 일이 많아 늘 뒤로 밀렸음)
        private int suitPeek = -1;   // v092 우주복 탭: 눌러 본 잠긴 슈트 (-1 = 입은 슈트)

        private void DrawSuitsTab(Rect r, float k)
        {
            Rect note = ShipPanel(r, k, "우주복", suitPage == 0 ? "작전에 입고 나갈 슈트와 강화" : suitPage == 1 ? "칸마다 하나씩 · 좋은 점과 나쁜 점이 함께" : "업적으로 받는 색 · 동료에게도 보임", out float x, out float w, out float y, suitPage == 0 ?
                "해금한 슈트는 언제든 바꿔 입음 · 산 강화는 남음 (전용 강화는 그 슈트를 입었을 때만 효과)" :
                suitPage == 2 ? "모함 탭의 업적에서 무엇을 하면 받는지 볼 수 있음 · 색을 올려 보면 우주복에 미리 입혀 봄 · 왼쪽 빈 곳을 끌면 돎" :
                "부품은 작은 작전을 처음 끝내면 하나씩 받음 · 어느 슈트에나 끼울 수 있음 · 왼쪽 빈 곳을 끌면 우주복이 돎");
            float u = uL, gx = 6f * k;
            if (PageTabs(x, w, ref y, k, ref suitPage, "슈트 · 강화", "부품", "도장")) { suitPeek = -1; MenuTurn.Reset(); }   // v187 부품 · v195 도장
            if (suitPage == 2) { MenuCamera.SuitPreview = -1; DrawPaintPage(x, w, y, note.y - 14f * k, k); return; }
            if (suitPage == 1) { MenuCamera.SuitPreview = -1; DrawPartsPage(x, w, y, note.y - 14f * k, k); return; }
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
                float pw = Mathf.Round(u * 0.55f), ph = Mathf.Max(2f, Mathf.Round(6f * k)), px = tx + TextW(label, up.Name + (up.Kind != SuitKind.None ? "" : "  · 공통")) + 12f * k;
                for (int i = 0; i < up.Max; i++)
                    Fill(new Rect(px + i * (pw + 3f * k), y + 3f * k + rh * 0.25f - ph * 0.5f, pw, ph), i < lv ? Accent : new Color(1f, 1f, 1f, 0.18f));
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
