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
    //  v059 단축키 = 자판 모양 그대로 Q W E / A S D / Z X F (F = 선외 활동, 오른쪽 아래 고정) · Tab(다음 모듈)은 명령판 위 탭으로 (예전 '탑승 · 사령부 운용' 글 자리)
    //       유인 포탑: W = 탑승(사수석) · A·S = 보조 모듈 Q·E 자리 (v060 Lv3) · Z = 동력 차단/복구 · X = 해체 · 탑승 카메라 이동은 화살표 키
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
            public bool warn;   // v126 아래 글을 빨갛게 (짓거나 강화하면 궤도가 떨어짐)
            public Texture tex;   // v056 모델 그림 (건설 = 모듈 종류 · 강화 = 다음 단계 장치 · 레벨 강화 = 그 모듈 초상화)
            public int icon;
            public System.Action act;
            public int pips, pipMax;   // v057 강화 단계 (오른쪽 위 작은 칸)
            public bool buy;           // v057 살 수 있는 건설·강화 (바탕을 밝힘)
            // v133 정보 칸 비교 (건설·강화·갈래): 무엇이 되는지 · 정거장 동력·궤도 하중이 바뀌는 몫
            public bool cmp;
            public ModuleType ct;
            public TechNode cn;
            public int clv, cost;
            public float time, dPow, dMax, dDrag, dThrust;
            public UpgradeDef up;       // v134 OR-10N 강화 창
            public OrionDef od;
            public string desc, why, big;   // big = 이 명령 하나만 있을 때 큰 버튼 글
        }
        // v057 사령부 명령판 하위 창 (스타크래프트 일꾼 B·V처럼): 0 = 사령부 명령 · 1 = 슈트 강화 · 2 = OR-10N 강화 · v059 3·4 = 유인 포탑 보조 모듈 Q·E 고르기
        private int cmdPage;
        private ModuleSlot cmdPageOf;
        public bool CmdPageOpen => cmdPage != 0;
        public void CmdPageBack() { cmdPage = 0; Sfx.Play("ui.click"); }
        private readonly List<Cmd> cmds = new List<Cmd>();
        private StationSection dismantleOf;   // v059 해체 확인 (두 번 누름)
        private float dismantleArm;
        private static readonly Key[] SlotKeys = { Key.Q, Key.W, Key.E, Key.A, Key.S, Key.D, Key.Z, Key.X };   // v059 3×3 중 8칸 (오른쪽 아래 F = 선외 활동)
        private static readonly string[] SlotKeyText = { "Q", "W", "E", "A", "S", "D", "Z", "X" };
        private string cmdTipA, cmdTipB;
        private readonly List<Rect> uiRects = new List<Rect>();
        private Rect resRect;

        private static Color PowerCol => Ivory;
        private static readonly Color DimText = new Color(0.62f, 0.65f, 0.71f);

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

        // v138 배치 (도트 단위 · 640×360 기준 — GrayboxHUD.Px): 상자 없음 · 아래에서 올라오는 어둠 위에 글과 가는 선만
        //  왼쪽 = 정거장 실루엣 104 + 사령부 줄 (위로 공사 목록) · 가운데 = 고른 모듈 그림 58 + 지금 → 다음 · 오른쪽 = 그림 있는 버튼 패널 3×3 (v140 사용자: 글 줄로 바꾼 v138은 그림이 없어 무엇인지 알기 힘듦 → 예전 패널 형식으로)
        private Rect cStatus, cInfo, cCard;
        private bool MidOpen => player.Selected != null || player.SelectedTarget != null;   // 고른 것이 없으면 아래를 비움
        private float ConsoleH(float k) => (MidOpen ? InfoU + 48f : commsOpen ? 58f : 30f) * P;

        private void ConsoleLayout(float k)
        {
            cStatus = RU(8f, VH - 20f - WireU, WireU, WireU + 14f);
            cCard = RU(VW - 6f - CardU, VH - 6f - cardH, CardU, cardH);
            cInfo = RU(MidX, VH - InfoU, VW - 6f - CardU - 12f - MidX, InfoU - 6f);
        }

        private void Bar(Rect r, float fill01, Color c)
        {
            Fill(r, new Color(1f, 1f, 1f, 0.1f));
            Fill(new Rect(r.x, r.y, Mathf.Round(r.width * Mathf.Clamp01(fill01)), r.height), c);
        }

        // ── 탑승 화면 아래 전체 ──
        private void DrawConsole(float k)
        {
            BuildCommands();
            ConsoleLayout(k);
            ScrimBottom(MidOpen ? 0f : 66f);
            uiRects.Add(cStatus);
            if (MidOpen) uiRects.Add(cInfo);
            DrawStationStatus();
            DrawJobList();   // v069
            DrawModuleInfo(k);
            DrawCommandCard(k);
        }

        // v069 공사 목록: 실루엣 위 (공사가 있을 때만) · 누르면 그 모듈 선택 · 고르고 C = 취소
        private float jobTop;   // 교신이 얹히는 높이 (px)
        private void DrawJobList()
        {
            jobTop = cStatus.y;
            Construction cn = station.Construction;
            if (cn == null || cn.Jobs.Count == 0) return;
            const float RH = 15f;
            float x = 10f, w = WireU - 4f, y = VH - 20f - WireU - 4f - RH * cn.Jobs.Count;
            jobTop = (y - 2f) * P;
            foreach (Construction.Job j in cn.Jobs)
            {
                Rect row = RU(x - 2f, y - 2f, w + 4f, RH - 1f);
                bool hov = row.Contains(Event.current.mousePosition), sel = j.Target != null && player.Selected != null && player.Selected.Module == j.Target;
                Color c = cn.Halted ? Threat : hov || sel ? Act : Ivory;
                float tw = T(x + w, y, cn.Halted ? "멈춤" : $"{cn.Left(j):0}초", p7, cn.Halted ? Threat : Soft, 2);
                TFit(x, y, w - tw - 4f, j.Label, p7, c);
                Line01(x, y + 10f, w, j.Frac, c);
                uiRects.Add(row);
                if (hov && Event.current.type == EventType.Repaint) hoverBtn = row;
                if (j.Target != null && j.Target.Slot != null && GUI.Button(row, GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); player.Selected = j.Target.Slot; }
                y += RH;
            }
        }

        // ── 정거장 실루엣(끌어서 돌리기 · 눌러서 선택) + 사령부 줄 (고도는 떨어졌을 때만) ──
        private void DrawStationStatus()
        {
            float x = 8f, y = VH - 20f - WireU;
            Rect img = RU(x, y, WireU, WireU);
            if (wire != null && wire.Texture != null) GUI.DrawTexture(img, wire.Texture, ScaleMode.StretchToFill, true);
            Event e = Event.current;
            Vector2 mp = e.mousePosition;
            bool inside = img.Contains(mp);
            ModuleSlot hov = inside && wire != null ? wire.Pick(new Vector2((mp.x - img.x) / img.width, 1f - (mp.y - img.y) / img.height)) : null;
            hoverSlot = hov;
            if (e.type == EventType.MouseDown && e.button == 0 && inside) { wireDrag = true; wireMoved = 0f; e.Use(); }
            else if (e.type == EventType.MouseDrag && wireDrag) { if (wire != null) wire.Rotate(e.delta); wireMoved += e.delta.magnitude; e.Use(); }
            else if (e.type == EventType.MouseUp && wireDrag) { wireDrag = false; if (wireMoved < 4f && inside) player.Selected = hov; e.Use(); }
            if (wire != null) { wire.Highlight = hov; wire.Selected = player.Selected; }
            StationSection core = station.Core;
            float hp01 = core.Hp01, o = station.Orbit;
            bool alt = o < 99.5f || station.CrashEta >= 0f;
            Color cc = Time.time - core.LastHitTime < 0.15f ? Color.white : hp01 < 0.35f ? Threat : Ivory;
            Row(VH - 16f, "사령부", hp01, cc);
            if (alt) Row(VH - 27f, "고도", o / 100f, station.CrashEta >= 0f ? (Mathf.Repeat(Time.unscaledTime, 0.6f) > 0.4f ? Color.white : Threat) : Ivory);
            if (hov != null) T(x + 2f, VH - (alt ? 38f : 27f), hov.Module != null ? ModuleName(hov.Module) : "빈 자리", p7, Ivory);
        }

        private void Row(float y, string name, float v, Color c)
        {
            float a = T(10f, y, name, p7, c == Threat ? Threat : Soft) + 6f, b = WU(p7, "100%");
            T(10f + WireU - 4f, y, $"{v * 100f:0}%", p7, c, 2);
            Line01(10f + a, y + 4f, WireU - 4f - a - b - 5f, v, c);
        }

        // v056 건설 버튼 그림: 요격·방어 = 첫 단계 장치 (테크 트리 아이콘) · 로봇팔·유인 포탑 = 모듈 종류 그림 · 격납고 = 도트 아이콘
        private static Texture TypeIcon(ModuleType t)
        {
            TechNode root = TechTree.Root(t);
            return root != null && (t == ModuleType.Interceptor || t == ModuleType.Defense) ? TechIcons.Get(root.Code) : TechIcons.ForType(t);
        }

        // v140 격납고에 있는 기체 그림
        private static Texture CraftIcon(HangarModule hg) => TechIcons.ForShip(Fighters.Selected != null && Fighters.Selected.Code != Fighters.Hero ? Fighters.Selected.Model : "HERO01");

        private static string CmdName(ModuleType t)
        {
            switch (t)
            {
                case ModuleType.Interceptor: return "요격";
                case ModuleType.Defense: return "방어";
                case ModuleType.RobotArm: return "로봇팔";
                case ModuleType.AuxPower: return "보조 발전";   // v066
                case ModuleType.Hangar: return "격납고";
                case ModuleType.Armory: return "무기고";        // v064
                case ModuleType.DomeShield: return "위상 방벽";
                case ModuleType.DroneBay: return "드론 베이";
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
            string why = station.BuildBlock(slot, type);   // v066 확장 단계·작업 칸·He-3
            bool can = why == null;
            ModuleSlot s2 = slot;
            ModuleType t2 = type;
            // v126 궤도 미리보기: 지으면 감소가 늘어남 → 지금 여유 → 지은 뒤 (음수 = 고도가 떨어짐 → 빨갛게)
            bool aux = type == ModuleType.AuxPower;
            return new Cmd
            {
                label = CmdName(type), sub = BlockSub(why, cost), enabled = can, buy = can, icon = 10, tex = TypeIcon(type),
                act = () => station.BuildModule(s2, t2),
                cmp = true, ct = type, cn = root, clv = 1, cost = cost, time = ModuleDefs.BuildTime(type) / Mathf.Max(0.01f, station.Construction.Speed), why = why,
                dPow = aux ? 0f : pw, dMax = aux ? d.Stat[0] : 0f, dDrag = Station.DragOf(type, 1, slot), dThrust = type == ModuleType.Thruster ? d.Stat[0] : 0f,
                desc = root != null ? root.Desc : d.Desc,
                tipA = $"{d.Name} 건설", tipB = d.Desc,
            };
        }

        // v066 명령 칸 아래 글: 되면 비용, 막히면 짧은 이유
        private static string BlockSub(string why, int cost)
        {
            if (why == null || why.StartsWith("He-3")) return $"{cost}";
            if (why.StartsWith("동력 ") || why.StartsWith("궤도 ")) return why;   // v132 한도
            if (why.StartsWith("건설 모듈 Lv")) return "건설 " + why.Substring(6, 3);
            if (why.StartsWith("작업 칸")) return "작업 칸 가득";
            if (why.StartsWith("건설 모듈")) return "건설 멈춤";
            return why.Length <= 6 ? why : "잠김";   // v196 막힘 → 잠김
        }

        // v057 OR-10N 강화 창 열기 (v088 슈트 강화는 모함 우주복 관리로 옮김)
        private Cmd OrionPageCmd()
        {
            int done = 0, total = 0;
            bool any = false;
            bool pick = Upgrades.Orion == OrionKind.None;   // v065 OR-10N 갈래를 아직 안 고름
            foreach (UpgradeDef u in Upgrades.OrionUpgrades())
            {
                done += Upgrades.Lv(u.Code);
                total += u.Max;
                if (Upgrades.CanBuy(station, u, out _)) any = true;
            }
            if (pick) any |= Upgrades.CanChooseOrion(station, out _);
            OrionDef od = Upgrades.CurrentOrion;
            return new Cmd
            {
                label = "OR-10N", sub = "업그레이드", enabled = true, buy = any, icon = 9,
                tex = TechIcons.Get("ORION"),   // v058 OR 모델 그림
                act = () => cmdPage = 2,
                tipA = "OR-10N 업그레이드", tipB = od != null ? $"지금 역할: {RoleName(od.Kind)} · 강화 {done}/{total}" : "역할 셋 중 하나를 고름 · 이번 판 동안 고정",
            };
        }

        // v088 입은 슈트 (누를 수 없음 · 고르기·강화는 모함 우주복 관리)
        private static Cmd SuitInfoCmd()
        {
            SuitDef sd = Upgrades.CurrentSuit;
            return new Cmd
            {
                label = sd != null ? sd.Short : "표준", sub = "착용 중", enabled = false, on = true, icon = sd != null ? sd.Icon : 8, tex = TechIcons.Get("SUIT"),
                tipA = sd != null ? $"{sd.Name} · {sd.Passive}" : "표준 우주복",
                tipB = "슈트 종류·강화는 모함 '우주복'에서 (모함 He-3)",
            };
        }

        // v065 탑승 중 고른 적·데브리: Q = OR-10N 전술 표지 (원격 전술 링크 갈래)
        private void BuildTargetCommands(Debris tg)
        {
            bool link = Upgrades.Orion == OrionKind.Link, on = TacticalLink.Is(tg);
            bool can = TacticalLink.CanMark(tg, out string why);
            Put(0, new Cmd
            {
                label = "전술 표지", sub = on ? $"{TacticalLink.Left:0}초" : can ? "표지" : why, enabled = can, buy = can, on = on, icon = 7,
                act = () => TacticalLink.Mark(tg),
                tipA = link ? $"OR-10N 전술 표지: 요격 포탑·HERO01·드론이 이 표적부터 쏨 · 받는 피해 +{Upgrades.LinkMarkBonus * 100f:0}% · {Upgrades.LinkMarkTime:0}초 (재사용 {Upgrades.LinkCooldown:0}초)"
                    : "OR-10N 원격 전술 링크 갈래에서 씀 (사령부 → OR-10N 업그레이드에서 고르기)",
                tipB = link ? (Upgrades.LinkAllPaths ? "다가오는 모든 적의 진로가 그려짐" : "표지한 적의 진로가 그려짐 (위협 경로 강화 = 모든 적)") : null,
            });
        }

        // v065 OR-10N 역할 고르기: Q · W · E (그 판 동안 고정) + A~Z = 공통 강화 · v134 그림은 큰 창 (GrayboxHUD.OrionPage)
        private void BuildUpgradePage()
        {
            int i = 0;
            if (Upgrades.Orion == OrionKind.None)
            {
                bool can = Upgrades.CanChooseOrion(station, out string why);
                foreach (OrionDef d in Upgrades.Orions)
                {
                    OrionDef d2 = d;
                    Put(i++, new Cmd { label = d.Short, enabled = can, buy = can, icon = d.Icon, od = d, cost = Upgrades.OrionCost, why = can ? null : why, act = () => Upgrades.ChooseOrion(station, d2.Kind) });
                }
            }
            foreach (UpgradeDef u in Upgrades.OrionUpgrades())
            {
                if (i > 6) break;
                UpgradeDef u2 = u;
                int lv = Upgrades.Lv(u.Code);
                bool max = lv >= u.Max, can = Upgrades.CanBuy(station, u, out string why);
                Put(i++, new Cmd { label = u.Name, enabled = can, buy = can, icon = u.Icon, pips = lv, pipMax = u.Max, up = u, cost = max ? 0 : u.Cost[lv], why = can ? null : max ? "최고 단계" : why, act = () => Upgrades.Buy(station, u2) });
            }
            Put(7, new Cmd { label = "뒤로", sub = "Esc", enabled = true, icon = 6, act = () => cmdPage = 0, tipA = "사령부 명령으로 돌아감", tipB = null });
        }

        // v059 유인 포탑 보조 모듈 고르기 (자리 slot = 0 Q · 1 E): 6종 · 떼기 · 뒤로
        private void BuildAuxPage(MannedTurret mt, int slot)
        {
            string key = slot == 0 ? "Q" : "E", other = slot == 0 ? "E" : "Q";
            for (int k = 0; k < AuxDefs.Order.Length; k++)
            {
                AuxType at = AuxDefs.Order[k];
                AuxDef d = AuxDefs.Of(at);
                bool here = mt.AuxOf(slot) == at, there = mt.AuxOf(1 - slot) == at;   // v061 같은 종류 두 개도 됨
                StationSection msec = mt.GetComponent<StationSection>();
                string why = station.UpgradeBlock(msec, d.Cost);   // v066 장착도 건설 모듈이 함 (6초)
                bool can = !here && why == null;
                Put(k, new Cmd
                {
                    label = d.Short, sub = here ? "장착됨" : BlockSub(why, d.Cost), enabled = can, buy = can, on = here, icon = d.Attack ? 10 : 1,
                    tex = TechIcons.ForAux(at),
                    act = () => { if (mt.OrderAux(slot, at)) cmdPage = 0; },
                    tipA = $"{key} 자리 · {d.Name} ({(d.Attack ? "공격" : "방어")}) · He-3 {d.Cost}" + (there ? $" · {other} 자리와 같은 종류 (둘 다 씀)" : ""),
                    tipB = $"{d.Desc} · {d.Role}",
                });
            }
            bool has = mt.AuxOf(slot) != AuxType.None;
            Put(6, new Cmd { label = "떼기", sub = has ? AuxDefs.Of(mt.AuxOf(slot)).Short : "비어 있음", enabled = has, icon = 2, act = () => { mt.OrderAux(slot, AuxType.None); cmdPage = 0; }, tipA = $"{key} 자리 보조 모듈 떼기 (He-3은 돌려받지 않음)", tipB = null });
            Put(7, new Cmd { label = "뒤로", sub = "Esc", enabled = true, icon = 6, act = () => cmdPage = 0, tipA = "포탑 명령으로 돌아감", tipB = null });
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
            if (slot == null && player.SelectedTarget != null && !station.Dead) { BuildTargetCommands(player.SelectedTarget); return; }   // v065 고른 적 = 전술 표지
            if (slot == null || station.Dead) return;
            StationSection m = slot.Module;
            if (m != null && cmdPage >= 3)
            {
                MannedTurret pmt = m.GetComponent<MannedTurret>();
                if (pmt != null && pmt.AuxUnlocked) { BuildAuxPage(pmt, cmdPage - 3); return; }
                cmdPage = 0;
            }
            if (m != null && m.IsHub && cmdPage == 1) cmdPage = 0;   // v088 슈트 강화 창 없음
            if (m != null && m.IsHub && cmdPage != 0) { BuildUpgradePage(); return; }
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
                for (int i = 0; i < kids.Count && i < 6; i++)   // v060 갈래 4개(요격 기관포 → 속사·입자·제압·가속)도 다 보이게 (예전 3개까지라 저격이 빠짐)
                {
                    TechNode kid = kids[i];
                    StationSection m2 = m;
                    string kw = station.NodeBlock(m, kid);
                    int kc = Station.NodeCost(kid);
                    Put(i, new Cmd
                    {
                        label = kid.Name, sub = BlockSub(kw, kc), enabled = station.CanUpgradeTo(m, kid), buy = station.CanUpgradeTo(m, kid), icon = kids.Count > 1 ? 11 : 0, tex = TechIcons.Get(kid.Code),
                        act = () => station.UpgradeTo(m2, kid),
                        cmp = true, ct = m.Type, cn = kid, cost = kc, time = ModuleDefs.UpgradeTime(m.Type) / Mathf.Max(0.01f, station.Construction.Speed), why = kw,
                        dPow = Station.NodePower(m, kid), desc = kid.Desc, big = kid.Name,
                        tipA = kid.Name, tipB = kid.Desc,
                    });
                }
                if (kids.Count == 0) Put(0, new Cmd { label = "최종 단계", big = "최종 단계", enabled = false, icon = 0, tex = TechIcons.Get(node.Code), tipA = "최종 단계" });
            }
            else
            {
                bool maxed = m.Level >= m.MaxLevel;
                int cost = station.UpgradeCost(m);
                StationSection m2 = m;
                string lw = maxed ? null : station.LevelBlock(m);
                bool can = station.CanUpgrade(m), supply = m.IsHub || m.Type == ModuleType.AuxPower;
                float gain = maxed || !supply ? 0f : m.IsHub ? (m.Def.Power[m.Level] - m.Def.Power[m.Level - 1]) * Stages.Now.PowerMul * station.CrewPower * ModuleDefs.CorePowerMul(m.Hp01) : m.Def.Stat[m.Level] - m.Def.Stat[m.Level - 1];
                Put(0, new Cmd
                {
                    label = maxed ? "최고" : $"{(m.IsHub ? "사령부" : ShortName(m))} Lv{m.Level + 1}", sub = maxed ? $"Lv{m.Level}" : BlockSub(lw, cost), enabled = can, buy = can, icon = 0,   // v057 모듈 이름
                    big = maxed ? "최고 레벨" : $"Lv{m.Level + 1}로 강화",
                    tex = preview != null && preview.Ready ? preview.Texture : null,   // 레벨 강화: 그 모듈 초상화
                    act = () => station.Upgrade(m2),
                    cmp = !maxed, ct = m.Type, clv = m.Level + 1, cost = cost, time = m.IsBuilder ? 0f : ModuleDefs.UpgradeTime(m.Type) / Mathf.Max(0.01f, station.Construction.Speed), why = lw,
                    dPow = Station.LevelPower(m), dMax = gain, dDrag = Station.LevelDrag(m), dThrust = !maxed && m.Type == ModuleType.Thruster ? m.Def.Stat[m.Level] - m.Def.Stat[m.Level - 1] : 0f,
                    desc = m.IsHub && !maxed ? "해금 · " + Station.CommandPerk(m.Level + 1) : m.Def.Desc,
                    tipA = maxed ? "최고 레벨" : $"Lv{m.Level + 1}", tipB = null,
                });
            }
            if (m.IsHub)
            {
                // v057 사령부: W 입은 슈트 (v088 강화는 모함) · E OR-10N 강화 창 (스타크래프트 일꾼 B·V처럼)
                Put(1, SuitInfoCmd());
                Put(2, OrionPageCmd());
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
                        tipA = "대형 포탑 고르기 (강화·전원·보조 모듈·해체)", tipB = ModuleName(top.Module),
                    });
                    MannedTurret tmt = top.Module.GetComponent<MannedTurret>();
                    if (tmt != null)   // v059 사령부에서 바로 사수석으로
                        Put(4, new Cmd
                        {
                            label = "포탑 탑승", sub = "사수석", enabled = tmt.Live, icon = 7,
                            act = () => player.BoardTurret(tmt),
                            tipA = "대형 포탑 사수석에 탐 · F = 내려서 탑승 콘솔로", tipB = tmt.Live ? null : "작동 불가 (손상·동력)",
                        });
                }
                return;
            }
            MannedTurret mt = m.GetComponent<MannedTurret>();
            if (mt != null)
            {
                // v059 W = 탑승 (사수석, 내리면 탑승 콘솔로) · v060 A·S = 보조 모듈 Q·E 자리 (Lv3) — Z·X는 동력·해체
                MannedTurret mt2 = mt;
                Put(1, new Cmd
                {
                    label = "탑승", sub = "사수석", enabled = mt.Live, icon = 7, tex = TypeIcon(m.Type),
                    act = () => player.BoardTurret(mt2),
                    tipA = "대형 포탑 사수석에 탐 · F = 내려서 탑승 콘솔로", tipB = mt.Live ? null : "작동 불가 (손상·동력)",
                });
                bool un = mt.AuxUnlocked;
                for (int i = 0; i < 2; i++)
                {
                    int si = i;
                    AuxType at = mt.AuxOf(i);
                    string key = i == 0 ? "Q" : "E";
                    Put(3 + i, new Cmd
                    {
                        label = at == AuxType.None ? $"보조 {key}" : AuxDefs.Of(at).Short, sub = !un ? "Lv3 필요" : at == AuxType.None ? "비어 있음" : "교체",
                        enabled = un && intact, buy = un && intact && at == AuxType.None, icon = 10, tex = at != AuxType.None ? TechIcons.ForAux(at) : null,
                        act = () => cmdPage = 3 + si,
                        tipA = !un ? $"보조 모듈 {key} 자리: 포탑 Lv3(3단계)부터" : at == AuxType.None ? $"보조 모듈 {key} 자리: 공격 3종 · 방어 3종 중 고르기" : $"보조 모듈 {key}: {AuxDefs.Of(at).Name} (교체)",
                        tipB = at != AuxType.None ? AuxDefs.Of(at).Desc : "사수석에서 " + key + " 키로 씀 (주무기와 동시에)",
                    });
                }
            }
            HangarModule hg = m.GetComponent<HangarModule>();
            if (hg != null)
            {
                // v061 W = 즉시 출격(오토 파일럿 호위) / 귀환 · E = 오토 파일럿 켜고 끔 · D = 탑승 출격 (직접 조종)
                bool docked = hg.State == HangarModule.Mode.Docked;
                Put(1, new Cmd
                {
                    label = docked ? "즉시 출격" : "귀환", sub = HangarModule.Unlimited ? $"선체 {hg.Hull01 * 100f:0}%" : $"{hg.Energy01 * 100f:0}%", enabled = docked ? hg.CanLaunch : hg.State == HangarModule.Mode.Escort, icon = docked ? 3 : 4, tex = CraftIcon(hg),
                    act = () => { if (hg.State == HangarModule.Mode.Docked) hg.Launch(); else hg.Recall(); },
                    tipA = docked ? "주인공 기체 즉시 출격 · 오토 파일럿이 정거장 둘레를 호위 비행" : "주인공 기체 귀환", tipB = hg.StatusText,
                });
                Put(2, new Cmd
                {
                    label = "오토 파일럿", sub = hg.AutoLaunch ? "켜짐" : "꺼짐", enabled = true, on = hg.AutoLaunch, icon = 5,
                    act = () => { if (!Net.Ask(NetCmd.Hangar, hg.Section.Slot, hg.AutoLaunch ? "off" : "on")) hg.AutoLaunch = !hg.AutoLaunch; },
                    tipA = $"오토 파일럿: 적이 {HangarModule.AutoRange:0}m 안에 오면 스스로 출격해 호위 · " + (HangarModule.Unlimited ? "귀환 버튼이나 선체 손상 때 귀환" : "에너지가 떨어지면 귀환"), tipB = null,
                });
                string hb = hg.BoardBlock;
                Put(5, new Cmd
                {
                    label = "탑승 출격", sub = hb == null ? "직접 조종" : docked ? (HangarModule.Unlimited ? $"선체 {hg.Hull01 * 100f:0}%" : $"{hg.Energy01 * 100f:0}%") : "출격 중", enabled = hb == null, buy = hb == null, icon = 3, tex = CraftIcon(hg),
                    act = () => player.BoardHero(hg),
                    tipA = $"{(hg.Ship != null ? hg.Ship.Title : "HERO01")}에 타서 격납고에서 발진 · 직접 조종", tipB = hb ?? "마우스 = 조준 (기체가 따라 돎) · W/S 전진·후진 · A/D 좌우 이동 · Q/E 좌우 선회 · ←→ 기울이기 · ↑↓ 기수 · Space/Ctrl 위아래 · Shift 부스트 · 좌클릭·숫자패드 0 사격 · R 고유 스킬 · V·휠 시점 · F 자동 귀환",
                });
            }
            // v064 대형 모듈: 무기고 = 보급 안내 · 위상 방벽 = 실드 · 드론 베이 = W 임무 바꾸기 (자동 → 방공 → 수리)
            ArmoryModule am = m.GetComponent<ArmoryModule>();
            if (am != null)
                Put(1, new Cmd
                {
                    label = "상점", sub = am.Near ? "보충 중" : "선외", enabled = false, icon = 1,
                    tipA = "선외 활동 중 무기고를 가까이에서 겨누고 F = 무기·소모품·강화 상점 · 20m 안 = 탄약·절단기 자동 보충", tipB = am.StatusText,
                });
            DomeShieldModule dm = m.GetComponent<DomeShieldModule>();
            if (dm != null)
                Put(1, new Cmd
                {
                    label = "돔 실드", sub = dm.BrokenLeft > 0f ? $"재전개 {dm.BrokenLeft:0}초" : $"{dm.Shield01 * 100f:0}%", enabled = false, on = DomeShieldModule.Up == dm, icon = 6,
                    tipA = $"정거장 위쪽 반구 돔 실드 (반지름 {dm.Radius:0}m) · 위에서 오는 데브리·적 탄·광선을 막음", tipB = dm.StatusText,
                });
            if (dm != null)
                Put(2, new Cmd   // v066 능동 과충전
                {
                    label = "과충전", sub = dm.OverBlock ?? "준비", enabled = dm.OverBlock == null, buy = dm.OverBlock == null, on = dm.Overcharged, icon = 6,
                    act = () => dm.Overcharge(),
                    tipA = $"{DomeShieldModule.OverTime:0}초 동안 실드가 받는 피해 95% 흡수 + 작은 적 탄 소멸 · 동력 +{DomeShieldModule.OverPower:0} · 재사용 {DomeShieldModule.OverCd:0}초", tipB = dm.StatusText,
                });
            DroneBayModule db = m.GetComponent<DroneBayModule>();
            if (db != null)
            {
                Put(1, new Cmd
                {
                    label = "임무", sub = DroneBayModule.DutyName(db.Duty), enabled = true, icon = 5,
                    act = () => db.CycleDuty(),
                    tipA = "드론 임무 바꾸기: 자동(위협이 있으면 방공, 없으면 수리) → 방공 → 수리", tipB = db.StatusText,
                });
                Put(2, new Cmd { label = "드론", sub = $"{db.Alive}/{db.Total}", enabled = false, icon = 3, tipA = "배터리가 닳으면 돌아와 충전 · 잃으면 14초 뒤 새로 보충", tipB = db.StatusText });
            }
            if (!m.IsCore)
            {
                StationSection m2 = m;
                string on = m.ManualOff ? station.CapBlock(m.PowerNeed, 0f) : null;   // v132 한도가 모자라면 다시 못 켬
                Put(6, new Cmd   // v060 Z = 동력 차단·복구 (예전 A '전원 끔')
                {
                    label = m.ManualOff ? "켜기" : "끄기", sub = on ?? $"동력 {m.PowerNeed:0}", enabled = on == null, on = !m.ManualOff, icon = 1, warn = on != null,
                    act = () => { if (!Net.Ask(NetCmd.Power, m2.Slot, m2.ManualOff ? "0" : "1")) m2.ManualOff = !m2.ManualOff; },
                    tipA = m.ManualOff ? "동력 켜기" : "동력 끄기", tipB = m.ManualOff ? null : $"동력 {m.PowerNeed:0}만큼 여유가 생김",
                });
                if (m.Def.Fixed) Put(7, new Cmd { label = "해체", sub = "고정", enabled = false, icon = 2, tipA = "고정 모듈은 해체할 수 없음" });   // v060 X = 해체
                else
                {
                    bool canD = station.CanDismantle(m);
                    int refund = station.RefundOf(m);
                    bool armed = dismantleOf == m && Time.unscaledTime < dismantleArm;
                    float give = m.Type == ModuleType.AuxPower && m.Operational ? m.Def.Stat[m.Level - 1] : 0f, lack = give > 0f ? station.PowerDemand - (station.PowerOut - give) : 0f;   // v132 발전 모듈을 떼면 모자랄 몫
                    Put(7, new Cmd
                    {
                        label = armed ? "한 번 더" : "해체", sub = canD ? (armed ? "누르면 해체" : $"+{refund}") : "잠김", enabled = canD, on = armed, icon = 2,
                        act = () =>
                        {
                            // v059 실수 방지: 두 번 눌러야 해체
                            if (dismantleOf == m2 && Time.unscaledTime < dismantleArm) { dismantleOf = null; station.Dismantle(m2); return; }
                            dismantleOf = m2;
                            dismantleArm = Time.unscaledTime + 1.6f;
                            Alerts.Push($"해체: 1.6초 안에 한 번 더 누름 (He-3 +{refund})", Threat, 1.6f);
                        },
                        tipA = canD ? $"해체 · He-3 +{refund} 돌려받음" : "바깥 모듈을 먼저 해체",
                        tipB = lack > 0.01f ? $"해체하면 동력 {Mathf.CeilToInt(lack)} 부족 — 일부 모듈이 꺼짐" : m.State == SectionState.Wrecked ? "잔해는 절반만 돌려받음" : null,
                        warn = lack > 0.01f, dPow = m.Type == ModuleType.AuxPower || m.ManualOff ? 0f : -m.PowerNeed, dMax = -give, dDrag = -Station.DragOf(m.Type, m.Level, slot),   // v133 오른쪽 위 막대에 미리 보임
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
            if (GB.Pressed(Key.G) && Advisor.Now != null && Comms.Current == null) AdviceGo();   // v134 OR-10N이 말한 자리로
            if (GB.Pressed(Key.F)) { Sfx.Play("ui.click"); player.RequestEva(); }   // v059 선외 활동 = F (탑승도 F)
            if (GB.Pressed(Key.C)) CancelSelectedJob();   // v069 공사 중인 모듈·건설 모듈을 고르고 C = 공사 취소 (전액 환급)
        }

        private void CancelSelectedJob()
        {
            StationSection m = player.Selected != null ? player.Selected.Module : null;
            Construction cn = station.Construction;
            if (m == null || cn == null) return;
            Construction.Job j = cn.JobOf(m);
            if (j == null && m.IsBuilder && cn.Jobs.Count > 0) j = cn.Jobs[cn.Jobs.Count - 1];
            if (j == null) return;
            if (j.Kind == Construction.Kind.Build && j.Target == m) player.Selected = m.Slot;
            cn.Cancel(j);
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

        // v057 명령 설명: 할 일 목록 바로 위 오른쪽 맞춤 (비교가 되는 명령은 가운데 정보에 크게)
        private void DrawCmdTip()
        {
            if (cmdTipA == null) return;
            const float MaxW = 168f;
            float wa = Mathf.Min(MaxW, WU(p7, cmdTipA)), wb = cmdTipB != null ? Mathf.Min(MaxW, WU(p7, cmdTipB)) : 0f, w = Mathf.Max(wa, wb);
            float ha = Mathf.Ceil(w7.CalcHeight(new GUIContent(cmdTipA), w * P) / P), hb = cmdTipB != null ? Mathf.Ceil(w7.CalcHeight(new GUIContent(cmdTipB), w * P) / P) + 2f : 0f;
            float x = VW - 10f - w, y = VH - 6f - cardH - 16f - ha - hb - 6f;
            BoxU(x - 4f, y - 3f, w + 8f, ha + hb + 6f, new Color(Navy.r, Navy.g, Navy.b, 0.94f));
            TWrap(x, y, w + 1f, cmdTipA, w7, Ivory);
            if (cmdTipB != null) TWrap(x, y + ha + 2f, w + 1f, cmdTipB, w7, Soft);
        }
    }
}
