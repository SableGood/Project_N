using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v133 아래 가운데 = 설명 글 대신 '지금 → 다음' 숫자 비교 (사용자 12-24: 업그레이드하면 무엇이 좋아지는지 확실히)
    //  - 첫 수치를 가장 크게 · 아래 한 줄에 정거장 동력·궤도 하중이 어떻게 되는지 · 비교 대상 = 마우스를 올린 명령 → 없으면 하나뿐인 강화
    //  - v138 상자 없이 도트 격자 글 (GrayboxHUD.Px) · 오른쪽 = 할 수 있는 일 목록
    public partial class GrayboxHUD
    {
        private struct StatV
        {
            public string Name, Txt, Fmt, Unit;   // Txt가 있으면 글 그대로 (무제한 등)
            public float V;
            public bool Less;                     // 작을수록 좋음 (재장전 등)
            public string Show => Txt ?? V.ToString(Fmt) + Unit;
        }
        private static StatV S(string n, float v, string unit = "", string fmt = "0.#", bool less = false, string txt = null) => new StatV { Name = n, V = v, Unit = unit, Fmt = fmt, Less = less, Txt = txt };

        // 모듈의 중요한 수치 (중요한 순서 · 맨 끝 내구도)
        private static List<StatV> StatsOf(ModuleType t, int lv, TechNode n)
        {
            var l = new List<StatV>();
            ModuleDef d = ModuleDefs.Get(t);
            if (n != null)
            {
                switch (n.Gimmick)
                {
                    case Gimmick.SlowField: l.Add(S("감속", n.V1 * 100f, "%")); break;
                    case Gimmick.ShockField: l.Add(S("감속", n.V1 * 100f, "%")); l.Add(S("충격 피해", n.V2)); l.Add(S("충격 간격", n.V3 > 0f ? n.V3 : 3f, "초", "0.#", true)); break;
                    case Gimmick.Shield: l.Add(S("피해 감소", n.V1 * 100f, "%")); break;
                    case Gimmick.Bubble: l.Add(S("피해 감소", n.V1 * 100f, "%")); l.Add(S("탄 지우기", n.V2, "초마다", "0.#", true)); break;
                    case Gimmick.RateAura: l.Add(S("포탑 연사", n.V1 * 100f, "%", "+0")); break;
                    default:
                        l.Add(S("초당 피해", n.Dps, "", "0"));   // v158 기믹까지 셈 (예전 = 한 발 × 연사 → 파편포로 올리면 줄어드는 것처럼 보였음)
                        if (n.Type == ModuleType.Defense || n.Branch == "제압" && !n.Shell || n.Gimmick == Gimmick.Barrage || n.Gimmick == Gimmick.AirStrike || n.Branch == "유도탄" && n.Gimmick == Gimmick.Splash) l.Add(S("동시 표적", n.Targets, "개", "0"));
                        if (n.Gimmick == Gimmick.Mark) { l.Add(S("표식 피해", n.V1 * 100f, "%", "+0")); l.Add(S("표식", Mathf.Max(1f, n.V3), "개", "0")); }
                        if (n.Gimmick == Gimmick.Sticky) l.Add(S("감속", n.V1 * 100f, "%", "0"));
                        if (n.Gimmick == Gimmick.Smoke) l.Add(S("충돌 피해", -n.V1 * 100f, "%", "0", true));
                        break;
                }
                l.Add(S(n.Type == ModuleType.Defense && n.Damage <= 0f ? "범위" : "사거리", n.Range, "m", "0"));
                l.Add(S("내구도", n.Hp, "", "0"));
                return l;
            }
            int i = Mathf.Clamp(lv, 1, d.Hp.Length) - 1;
            switch (t)
            {
                case ModuleType.Core:
                    l.Add(S("건설 속도", d.Rate[i], "", "×0.0#")); l.Add(S("동시 작업", d.Stat[i], "칸", "0"));
                    l.Add(S("확장", lv >= 5 ? 9f : lv, "칸", "0", false, lv >= 5 ? "무제한" : null)); break;
                case ModuleType.AuxPower: l.Add(S("동력 공급", d.Stat[i], "", "0")); break;
                case ModuleType.Command: l.Add(S("동력 공급", d.Power[i], "", "0")); break;
                case ModuleType.Tether: l.Add(S("He-3 채취", d.Stat[i], "/초")); break;
                case ModuleType.Thruster: l.Add(S("추력", d.Stat[i] * Station.OrbitUnit, "", "0")); break;
                case ModuleType.RobotArm: l.Add(S("수리", d.Stat[i], "/초")); break;
                case ModuleType.Hangar: l.Add(S("기체 화력", d.Stat[i], "/초", "0")); l.Add(S("호위 거리", d.Range[i], "m", "0")); break;
                case ModuleType.Armory: l.Add(S("포탑 연사", d.Rate[i] * 100f, "%", "+0")); l.Add(S("상점 할인", d.Stat[i] * 100f, "%", "0")); l.Add(S("생명선", d.Range[i], "m", "+0")); break;
                case ModuleType.DomeShield: l.Add(S("실드", d.Stat[i], "", "0")); l.Add(S("회복", d.Rate[i], "/초", "0")); l.Add(S("재전개", d.Range[i], "초", "0", true)); break;
                case ModuleType.DroneBay: l.Add(S("드론", DroneBayModule.DroneCount[i], "기", "0")); l.Add(S("화력", d.Stat[i], "/초", "0")); l.Add(S("수리", d.Rate[i], "/초", "0")); break;
                case ModuleType.MannedMissile: l.Add(S("일제 피해", d.Stat[i] * MannedTurret.MissileDmgMul * MannedTurret.SalvoSize, "", "0")); l.Add(S("표적", 5 + i * 2, "개", "0")); l.Add(S("재장전", d.Rate[i], "초", "0.#", true)); break;
                case ModuleType.MannedGatling: l.Add(S("초당 피해", d.Stat[i] * d.Rate[i], "", "0")); l.Add(S("사거리", d.Range[i], "m", "0")); break;
                case ModuleType.MannedRail: l.Add(S("한 발 피해", d.Stat[i], "", "0")); l.Add(S("발사 간격", d.Rate[i], "초", "0.#", true)); l.Add(S("사거리", d.Range[i], "m", "0")); break;
            }
            l.Add(S("내구도", d.Hp[i], "", "0"));
            return l;
        }

        // 수치 묶음 하나: 이름표 · (지금 →) 큰 값 → 폭(도트) · 자리가 모자라면 0
        private float StatBlock(float x, float baseY, float maxX, string name, string a, string b, Color bc, bool big)
        {
            float wa = a != null ? WU(p9, a) + 4f + 9f + 5f : 0f, w = Mathf.Max(WU(p7, name), wa + NumW(b, big));
            if (x + w > maxX) return 0f;
            T(x, baseY - 30f, name, p7, Soft);
            if (a != null)
            {
                T(x, baseY - 10f, a, p9, Soft);
                ArrowU(x + wa - 14f, baseY - 9f, Act);
            }
            Num(x + wa, baseY, b, big, bc);
            return w;
        }

        // now = 지금 (없으면 새로 짓는 것) · next = 바뀐 뒤 (없으면 지금만) · 바뀌는 것 먼저, 그대로인 것은 뒤에 작게
        private void DrawStats(float x, float baseY, float maxX, List<StatV> now, List<StatV> next)
        {
            int shown = 0;
            void Block(string name, string a, string b, Color bc)
            {
                float w = StatBlock(x, baseY, maxX, name, a, b, bc, shown == 0);
                if (w <= 0f) return;
                x += w + 20f;
                shown++;
            }
            if (next == null) { foreach (StatV s in now) Block(s.Name, null, s.Show, Ivory); return; }
            if (now == null) { foreach (StatV s in next) Block(s.Name, null, s.Show, Ivory); return; }
            for (int pass = 0; pass < 2; pass++)
                foreach (StatV s in next)
                {
                    int i = now.FindIndex(q => q.Name == s.Name);
                    if (i < 0) { if (pass == 0) Block("새로 · " + s.Name, null, s.Show, Ivory); continue; }
                    StatV o = now[i];
                    bool same = o.Show == s.Show;
                    if (same != (pass == 1)) continue;
                    if (same) Block(s.Name, null, s.Show, Soft);
                    else Block(s.Name, o.Show, s.Show, (s.Less ? s.V < o.V : s.V > o.V) ? Ivory : Threat);
                }
            foreach (StatV o in now)
                if (next.FindIndex(q => q.Name == o.Name) < 0) Block(o.Name, o.Show, "없음", Threat);
        }

        // 이 명령으로 정거장 동력·궤도 하중이 어떻게 되는지 한 줄 (바뀌는 것만) → 그렸으면 true
        private bool DrawBudgets(float x, float y, Cmd c)
        {
            float x0 = x, u = Station.OrbitUnit;
            void One(string name, float used, float max, float dUse, float dMax)
            {
                float a = used + dUse, m = max + dMax, left = m - a;
                bool no = left < -0.01f && dUse > 0.01f;
                x += T(x, y, name, p7, no ? Threat : Soft) + 5f;
                x += T(x, y, $"{a:0} / {m:0}", p7, no ? Threat : Ivory) + 5f;
                if (no) x += T(x, y, $"{Mathf.CeilToInt(-left - 0.01f)} 부족", p7, Threat) + 5f;
                else x += T(x, y, dMax != 0f && dUse == 0f ? $"({(dMax > 0f ? "+" : "")}{dMax:0})" : $"({(dUse > 0f ? "+" : "")}{dUse:0})", p7, Act) + 5f;
                x += 9f;
            }
            if (Mathf.Abs(c.dPow) > 0.01f || Mathf.Abs(c.dMax) > 0.01f) One("동력", station.PowerPlan, station.PowerOut, c.dPow, c.dMax);
            if (Mathf.Abs(c.dDrag) > 0.0005f || Mathf.Abs(c.dThrust) > 0.0005f) One("궤도 하중", station.OrbitLoad * u, station.OrbitCap * u, c.dDrag * u, c.dThrust * u);
            return x > x0;
        }

        // 상태 한마디 (멀쩡히 돌아가면 null)
        private string ShortState(StationSection m, out Color c)
        {
            c = Soft;
            if (m.State == SectionState.Wrecked) { c = Threat; return "부서짐 · 수리 필요"; }
            if (!m.IsCore && m.ManualOff) return "꺼 둠";
            if (!m.IsCore && m.Type != ModuleType.AuxPower && !m.Building && !m.Powered) { c = Threat; return "동력 부족으로 꺼짐"; }
            if (m.Type == ModuleType.Thruster && m.Chilled) { c = Threat; return "얼어붙음 · 추력 감소"; }
            c = Soft;
            HangarModule hg = m.GetComponent<HangarModule>();
            if (hg != null) return hg.StatusText;
            DomeShieldModule dm = m.GetComponent<DomeShieldModule>();
            if (dm != null) return dm.StatusText;
            DroneBayModule db = m.GetComponent<DroneBayModule>();
            if (db != null) return db.StatusText;
            if (ModuleDefs.IsManned(m.Type))
            {
                MannedTurret mt = m.GetComponent<MannedTurret>();
                return mt != null && mt.RemoteBy >= 0 ? $"{NetWorld.NameOf(mt.RemoteBy)} 탑승" : mt != null && mt.Manned ? "사수 탑승" : $"AI 사수 · 화력 {OrionDuty.TurretAi * 100f:0}%";
            }
            return null;
        }

        // 가운데 그림 (58 × 58): 고른 모듈·적 = 3D 초상화 · 명령에 마우스 = 그 장치
        private void MidPic(Texture t)
        {
            float S = PicU;
            float y = VH - 14f - S;
            if (t != null) { float n = t.width <= 48 ? 48f : S; PixelRender.DrawImage(RU(MidX + (S - n) * 0.5f, y + (S - n) * 0.5f, n, n), t); }
            else if (preview != null && preview.Ready) PixelRender.DrawImage(RU(MidX, y, S, S), preview.Texture);   // v089 PS1 색감
        }

        private void DrawModuleInfo(float k)
        {
            if (cInfo.width < 60f * P) return;
            float x = MidX + PicU + 10f, y = VH - InfoU, maxX = cInfo.xMax / P, baseY = y + 50f + (InfoU - 92f) * 0.5f, by = baseY + 7f, dy = by + 12f;
            ModuleSlot slot = player.Selected;
            Debris tg = player.SelectedTarget;
            if (slot == null && tg != null)   // v057 적·데브리
            {
                if (preview != null) preview.ShowObject(tg.transform);
                MidPic(null);
                DrawTargetInfo(tg, x, y, baseY, by, maxX);
                return;
            }
            StationSection m = slot != null ? slot.Module : null;
            if (preview != null) preview.Show(m);
            if (slot == null) return;   // v138 아무것도 안 골랐으면 비워 둠
            bool hov = hoverOn && hoverCmd.cmp;
            if (m == null)
            {
                if (!hov)
                {
                    T(MidX, y + 34f, "빈 자리", p11, Ivory);
                    T(MidX, y + 50f, "오른쪽에서 지을 모듈을 고르세요", p7, Soft);
                    return;
                }
                MidPic(hoverCmd.tex);
                ModuleDef d = ModuleDefs.Get(hoverCmd.ct);
                float nx = x + T(x, y, d.Name, p11, Ivory) + 8f;
                CostLine(nx, y + 3f, hoverCmd);
                DrawStats(x, baseY, maxX, null, StatsOf(hoverCmd.ct, 1, hoverCmd.cn));
                DrawBudgets(x, by, hoverCmd);
                Note(x, dy, maxX - x, hoverCmd.desc);
                return;
            }
            MidPic(hov && hoverCmd.tex != null && hoverCmd.tex != (preview != null ? preview.Texture : null) ? hoverCmd.tex : null);
            // 이름 · 단계 · (다쳤으면 내구도) · 공사나 상태 한마디
            TechNode node = m.Node;
            string nm = hov && hoverCmd.cn != null ? hoverCmd.cn.Name : node != null ? node.Name : m.DisplayName, badge = node != null ? $"{(hov && hoverCmd.cn != null ? hoverCmd.cn : node).Tier}단계" : $"Lv{m.Level}";
            float sx = x + T(x, y, nm, p11, Ivory) + 7f;
            sx += T(sx, y + 3f, badge, p7, Soft) + 9f;
            if (hov) CostLine(sx, y + 3f, hoverCmd);
            else
            {
                if (m.Hp01 < 0.995f && m.State != SectionState.Wrecked)
                {
                    Color hc = m.Hp01 < 0.35f ? Threat : Ivory;
                    Line01(sx, y + 7f, 34f, m.Hp01, hc);
                    sx += 34f + 4f;
                    sx += T(sx, y + 3f, $"{m.Hp01 * 100f:0}%", p7, hc) + 9f;
                }
                Construction.Job job = station.Construction != null ? station.Construction.JobOf(m) : null;
                if (job != null)
                {
                    sx += T(sx, y + 3f, station.Construction.Halted ? "건설 멈춤" : $"{(job.Kind == Construction.Kind.Build ? "건설" : "강화")} 중 {station.Construction.Left(job):0}초", p7, Act) + 8f;
                    sx += T(sx, y + 3f, "C", p7, Act) + 3f;
                    T(sx, y + 3f, "취소", p7, Ivory);
                }
                else
                {
                    string st = ShortState(m, out Color sc);
                    if (st != null) T(sx, y + 3f, st, p7, sc);
                }
            }
            // 지금 → 다음: 마우스를 올린 명령 → 없으면 하나뿐인 강화 (갈래가 여럿이면 지금 수치만)
            List<StatV> now = StatsOf(m.Type, m.Level, node), next = null;
            Cmd c = default;
            string note = null;
            if (hov) { next = StatsOf(m.Type, hoverCmd.clv > 0 ? hoverCmd.clv : m.Level, hoverCmd.cn); c = hoverCmd; note = hoverCmd.desc; }
            else if (cmdPage == 0 && !m.Building)
            {
                int cnt = 0, at = -1;
                for (int i = 0; i < cmds.Count; i++) if (cmds[i].label != null && cmds[i].cmp && cmds[i].ct == m.Type) { cnt++; at = i; }
                if (cnt == 1) { c = cmds[at]; next = StatsOf(m.Type, c.clv > 0 ? c.clv : m.Level, c.cn); note = node != null ? c.desc : null; }
                else if (cnt > 1) note = "강화 방향을 하나 고릅니다. 고르면 바꿀 수 없습니다.";
                else if (node != null || m.Level >= m.MaxLevel) note = "최고 단계";
            }
            if (m.IsHub && next != null && m.Level < m.MaxLevel) note = Station.CommandPerk(m.Level + 1);
            if (cInfo.Contains(Event.current.mousePosition) && !hov) note = node != null ? node.Desc : m.Def.Desc;   // 정보에 마우스 = 이 모듈 설명
            DrawStats(x, baseY, maxX, now, next);
            bool line = next != null && DrawBudgets(x, by, c);
            if (!line && next == null && !m.IsCore && m.Type != ModuleType.AuxPower)
            {
                float dg = m.Type == ModuleType.Thruster ? 0f : Station.DragOf(m.Type, m.Level, m.Slot) * Station.OrbitUnit, bx = x;
                bx += T(bx, by, "동력", p7, Soft) + 4f;
                bx += T(bx, by, $"{m.PowerNeed:0}", p7, Ivory) + 12f;
                if (dg > 0.5f) { bx += T(bx, by, "궤도 하중", p7, Soft) + 4f; T(bx, by, $"{dg:0}", p7, Ivory); }
                line = true;
            }
            if (note != null) Note(x, line ? dy : by, maxX - x, note);
        }

        // 칸보다 길면 글씨를 줄여 왼쪽 맞춤 (메뉴 · OR-10N 창)
        private void FitLeft(Rect r, string s, GUIStyle st, Color c)
        {
            GUIStyle u = TextW(st, s) <= r.width ? st : TextW(lab, s) <= r.width ? lab : fine;
            Text(r, s, u, c, TextAnchor.MiddleLeft);
        }

        // 설명 한 줄: 자리가 되면 본문 글꼴, 길면 작은 글꼴 두 줄
        private void Note(float x, float y, float w, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            if (WU(p9, s) <= w) T(x, y, s, p9, Soft);
            else TWrap(x, y, w, s, w7, Soft);
        }

        private void CostLine(float x, float y, Cmd c)
        {
            x += T(x, y, $"He-3 {c.cost}", p7, station.He3 >= c.cost ? Ivory : Threat) + 8f;
            if (c.time > 0f) x += T(x, y, $"{c.time:0}초", p7, Soft) + 8f;
            if (c.why != null && !c.why.StartsWith("He-3")) T(x, y, c.why, p7, Threat);
        }

        // 고른 적·데브리: 이름 · 거리 · 체력 · 약점
        private void DrawTargetInfo(Debris d, float x, float y, float baseY, float by, float maxX)
        {
            Enemy e = d as Enemy;
            bool proj = d.Kind == TargetKind.Projectile;
            string nm = e != null ? e.Def.Name : proj ? "적 미사일" : d.Label;
            float sx = x + T(x, y, nm, p11, e != null || proj ? EnemyCol : Ivory) + 7f;
            if (e != null && (e is IBoss || e.Def.Elite)) sx += T(sx, y + 3f, e is IBoss ? "보스" : "정예", p7, Act) + 8f;
            Line01(sx, y + 7f, 48f, d.Hp01, e != null || proj ? EnemyCol : Ivory);
            var l = new List<StatV> { S("체력", d.Hp01 * 100f, "%", "0"), S("거리", Vector3.Distance(d.transform.position, station.transform.position), "m", "0"), S("속도", d.Velocity.magnitude, "m/s", "0") };
            DrawStats(x, baseY, maxX, l, null);
            float bx = x;
            if (e != null && !string.IsNullOrEmpty(e.Def.WeakName)) { bx += T(bx, by, "약점", p7, Soft) + 4f; bx += T(bx, by, e.Def.WeakName, p7, Ivory) + 12f; }
            if (e != null && e.Def.Reward > 0f) { bx += T(bx, by, "보상 He-3", p7, Soft) + 4f; bx += T(bx, by, $"+{e.Def.Reward:0}", p7, Ivory); }
            string desc = e != null ? Codex.Get(e.Def.Code).Tip : proj ? "방어 모듈이 먼저 노립니다. 쏘아 떨어뜨릴 수 있습니다." : d.IsChunk ? "부딪히면 모듈이 크게 다칩니다. 먼저 부수십시오." : "가볍지만 여럿이 부딪히면 위험합니다.";
            Note(x, bx > x ? by + 11f : by, maxX - x, desc);
        }

        // ── 명령 패널 (오른쪽 아래): 그림 있는 버튼 3 × 3 — 윗 두 줄 = 짓기·강화 (Q W E / A S D) · 맨 아래 = Z 끄기 X 해체 F 선외 활동 · 위 탭 = Tab ──
        //  v140 사용자(12-25): 예전 버튼 패널 형식이 나음 · 그림이 없으면 무엇인지 알기 힘듦 → 다시 패널로 (색·도트 격자는 v138 그대로 · 그림은 예전보다 두 배쯤 크게)
        //  버튼 하나 48 × 44: 왼쪽 위 = 단축키 · 오른쪽 위 = 비용 · 가운데 = 모델 그림 32 (48px × 2배) · 아래 = 이름 · 막히면 그림이 어두워지고 이유가 빨갛게
        private Cmd hoverCmd;
        private bool hoverOn;
        private float cardH = 34f;   // 패널 높이 (도트 · 다음 그리기의 배치에)
        private const float BG = 2f, BP = 4f;   // 버튼 사이 · 둘레 (버튼 크기 = GrayboxHUD.Px)

        private void DrawCommandCard(float k)
        {
            cmdTipA = cmdTipB = null;
            hoverOn = false;
            bool page = cmdPage == 2;   // OR-10N 창은 큰 창에 그림
            int last = -1;
            bool solo = cmds.Count > 0 && cmds[0].label != null && cmds[0].big != null;
            GUIStyle ns = p9;
            for (int i = 0; i < 6 && i < cmds.Count && !page; i++)
            {
                if (cmds[i].label == null) continue;
                last = i;
                if (i > 0) solo = false;
                if (WU(p9, cmds[i].label) > BW - 3f) ns = p7;   // 하나라도 길면 모두 작은 글꼴로 (버튼마다 크기가 다르지 않게)
            }
            int rows = last < 0 ? 0 : solo || last > 2 ? 2 : 1;
            bool any = rows > 0 || HasUtil(6) || HasUtil(7);
            float w = any ? CardU : BW + BP * 2f;
            cardH = BP * 2f + rows * (BH + BG) + UH;
            float px = VW - 6f - w, py = VH - 6f - cardH, x0 = px + BP, y0 = py + BP;
            BoxU(px, py, w, cardH, new Color(Navy.r, Navy.g, Navy.b, 0.9f));
            uiRects.Add(RU(px, py, w, cardH));
            // 머리글 (지금 무엇을 고르는 중인지) · Tab 다음
            T(px + 1f, py - 11f, CardTitle(), p7, Soft);
            string nx = any ? "다음 모듈" : "다음";
            float tw = WU(p7, "Tab") + 4f + WU(p7, nx);
            Rect tr = RU(px + w - tw - 5f, py - 14f, tw + 6f, 14f);
            {
                bool th = tr.Contains(Event.current.mousePosition);
                if (th) { Fill(tr, Act); if (Event.current.type == EventType.Repaint) hoverBtn = tr; }
                T(px + w - tw - 2f, py - 11f, "Tab", p7, th ? InkOn : Act, 0, !th);
                T(px + w - 2f, py - 11f, nx, p7, th ? InkOn : Ivory, 2, !th);
                uiRects.Add(tr);
                if (GUI.Button(tr, GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); SelectNext(); }
            }
            if (solo && rows > 0) BigCmd(x0, y0, SlotKeyText[0], cmds[0]);
            else
                for (int i = 0; i < 6 && i < cmds.Count && !page; i++)
                    if (cmds[i].label != null) CmdButton(x0 + (i % 3) * (BW + BG), y0 + (i / 3) * (BH + BG), SlotKeyText[i], cmds[i], ns);
            float uy = y0 + rows * (BH + BG);
            for (int i = 6; i < 8; i++)
                if (HasUtil(i)) UtilButton(x0 + (i - 6) * (BW + BG), uy, SlotKeyText[i], cmds[i]);
            // v059 F = 선외 활동 (고정) · v109 지휘 링크 중 = 링크한 자리로 돌아가기
            Cmd eva = orbit.Linked
                ? new Cmd { label = "돌아가기", icon = 4, enabled = true, act = () => orbit.EndLink(), tipA = "지휘 링크 끝 (T · F)", tipB = "링크 중 대형 포탑과 기체는 AI가 싸움 (직접보다 약함)" }
                : new Cmd { label = orbit.EvaLocked ? $"{orbit.EvaLockUntil - Time.time:0}초 뒤" : "선외 활동", icon = 8, enabled = !orbit.EvaLocked, act = () => player.RequestEva(), tipA = "선외 활동", tipB = "에어록으로 나가 직접 싸우고 수리함" };
            UtilButton(x0 + (any ? 2f * (BW + BG) : 0f), uy, "F", eva);
            DrawCmdTip();
        }

        private bool HasUtil(int i) => i < cmds.Count && cmds[i].label != null && !(cmdPage == 2 && i == 6);

        private string CardTitle()
        {
            if (cmdPage == 2) return "OR-10N";
            if (cmdPage >= 3) return cmdPage == 3 ? "보조 모듈 Q" : "보조 모듈 E";
            if (player.Selected == null) return player.SelectedTarget != null ? "표적" : "";
            StationSection m = player.Selected.Module;
            if (m == null) return "건설";
            return OneUpgrade() || m.Node == null ? "강화" : "강화 방향";
        }

        // 같은 모듈의 강화가 하나뿐인가
        private bool OneUpgrade()
        {
            int n = 0;
            for (int i = 0; i < 6 && i < cmds.Count; i++) if (cmds[i].label != null && cmds[i].cmp && cmds[i].big != null) n++;
            return n == 1;
        }

        // 버튼 바탕·테두리·마우스 → 올렸으면 true
        private bool Frame1(float x, float y, float w, float h, Cmd c)
        {
            Rect r = RU(x, y, w, h);
            bool hov = r.Contains(Event.current.mousePosition), ok = c.enabled && c.act != null;
            Fill(r, new Color(0.075f, 0.1f, 0.165f, 1f));
            if (hov && ok) Fill(r, new Color(Act.r, Act.g, Act.b, 0.22f));
            Color line = hov && ok || c.on && ok && c.icon != 1 ? Act : new Color(Ivory.r, Ivory.g, Ivory.b, c.buy ? 0.55f : ok ? 0.3f : 0.12f);
            Frame(r, line, P);
            if (!hov) return false;
            hoverOn = true; hoverCmd = c;
            if (!c.cmp) { cmdTipA = c.tipA; cmdTipB = c.tipB; }   // v133 비교가 되는 명령은 가운데 정보에 크게
            if (Event.current.type == EventType.Repaint) hoverBtn = r;
            return true;
        }

        // 단축키 딱지 (누를 수 있으면 주황)
        private void KeyCap(float x, float y, string key, bool ok)
        {
            float w = Mathf.Max(10f, WU(p7, key) + 3f);
            BoxU(x, y, w, 10f, ok ? Act : new Color(0.27f, 0.31f, 0.4f));
            T(x + w * 0.5f, y + 1f, key, p7, ok ? InkOn : new Color(0.06f, 0.08f, 0.13f), 1, false);
        }

        private static void Pic(Rect r, Texture t, float a)
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            PixelRender.DrawImage(r, t);
            GUI.color = old;
        }

        private void CmdButton(float x, float y, string key, Cmd c, GUIStyle ns)
        {
            Frame1(x, y, BW, BH, c);
            bool ok = c.enabled && c.act != null, info = c.act == null;   // info = 상태만 알려 주는 칸
            float a = ok ? 1f : info ? 0.85f : 0.4f;
            if (c.tex != null) Pic(RU(x + (BW - ImgU) * 0.5f, y + 2f, ImgU, ImgU), c.tex, a);
            else Icon(c.icon, (x + BW * 0.5f - 7f) * P, (y + (BH - 24f) * 0.5f + 1f) * P, P * 2f, new Color(Ivory.r, Ivory.g, Ivory.b, a));
            if (!info) KeyCap(x + 1f, y + 1f, key, ok);
            Color nc = ok || info ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.55f);
            NameFit(x + BW * 0.5f, y + BH - (ns == p9 ? 12f : 10f), BW - 3f, c.label, ns, nc);
            bool poor = c.why != null && c.why.StartsWith("He-3"), price = c.cmp && (c.why == null || poor);
            if (price) T(x + BW - 3f, y + 2f, c.cost.ToString(), p7, poor ? Threat : Ivory, 2);
            else if (!string.IsNullOrEmpty(c.sub))
            {
                // 막힌 이유 · 상태: 그림 아래쪽에 한 줄
                bool bad = c.cmp || c.warn;
                BoxU(x + 1f, y + BH - 22f, BW - 2f, 10f, new Color(Navy.r, Navy.g, Navy.b, 0.78f));
                NameFit(x + BW * 0.5f, y + BH - 21f, BW - 3f, c.sub, p7, bad ? Threat : Soft);
            }
            for (int i = 0; i < c.pipMax; i++) BoxU(x + BW - 4f - (c.pipMax - i) * 4f, y + 4f, 3f, 3f, i < c.pips ? Act : new Color(1f, 1f, 1f, 0.2f));   // 강화 단계
            if (ok && GUI.Button(RU(x, y, BW, BH), GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); c.act(); }
        }

        // 강화가 하나뿐: 두 줄을 다 쓰는 큰 버튼 (그림 크게 · 아래 주황 띠 = 이름과 비용)
        private void BigCmd(float x, float y, string key, Cmd c)
        {
            float W = CardU - BP * 2f, H = BH * 2f + BG, F = 24f, A = H - F;   // A = 그림 칸 높이
            bool hov = Frame1(x, y, W, H, c), ok = c.enabled && c.act != null, done = c.act == null;
            if (c.tex != null)
            {
                float n = c.tex.width <= 48 ? (A >= 96f ? 96f : 48f) : Mathf.Min(A - 2f, 88f);   // 48px × 2 · 초상화
                Pic(RU(x + (W - n) * 0.5f, y + (A - n) * 0.5f, n, n), c.tex, ok || done ? 1f : 0.45f);
            }
            else Icon(c.icon, (x + (W - 28f) * 0.5f) * P, (y + (A - 28f) * 0.5f) * P, P * 4f, new Color(Ivory.r, Ivory.g, Ivory.b, ok ? 1f : 0.45f));
            if (!done) KeyCap(x + 2f, y + 2f, key, ok);
            if (c.time > 0f && !done) T(x + W - 4f, y + 4f, $"{c.time:0}초", p7, Soft, 2);
            float by = y + H - F;
            BoxU(x, by, W, F, ok ? (hov ? Color.Lerp(Act, Color.white, 0.25f) : Act) : new Color(0.13f, 0.165f, 0.25f, 1f));
            Color ink = ok ? InkOn : new Color(Ivory.r, Ivory.g, Ivory.b, done ? 0.9f : 0.6f);
            bool poor = c.why != null && c.why.StartsWith("He-3"), why = !ok && c.why != null && !poor;
            float cw = c.cost > 0 ? Num(x + W - 7f, by + 18f, c.cost.ToString(), false, ok ? InkOn : poor ? Threat : new Color(Soft.r, Soft.g, Soft.b, 0.8f), 2, !ok) + 6f : 0f;
            TFitInk(x + 8f, by + (why ? 2f : 6f), W - 16f - cw, c.big, ink, !ok);
            if (why) TFit(x + 8f, by + 15f, W - 16f - cw, c.why, p7, c.why == "강화 중" ? Ivory : Threat);
            if (ok && GUI.Button(RU(x, y, W, H), GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); c.act(); }
        }

        // 맨 아래 작은 버튼: 도트 그림 + 이름
        private void UtilButton(float x, float y, string key, Cmd c)
        {
            Frame1(x, y, BW, UH, c);
            bool ok = c.enabled && c.act != null;
            float a = ok ? 1f : 0.4f;
            Icon(c.icon, (x + BW * 0.5f - 7f) * P, (y + (UH - 24f) * 0.5f + 1f) * P, P * 2f, new Color(Ivory.r, Ivory.g, Ivory.b, a));
            KeyCap(x + 1f, y + 1f, key, ok);
            NameFit(x + BW * 0.5f, y + UH - (UH > 28f ? 11f : 9f), BW - 2f, c.label, p7, c.on && c.icon == 2 ? Threat : new Color(Ivory.r, Ivory.g, Ivory.b, ok ? 1f : 0.55f));
            if (ok && GUI.Button(RU(x, y, BW, UH), GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); c.act(); }
        }

        // 가운데 맞춤 · 넘치면 작은 글꼴 → 그래도 넘치면 2/3 크기
        private GUIStyle pFit;
        private void NameFit(float cx, float y, float w, string s, GUIStyle st, Color c)
        {
            if (st == p9 && WU(p9, s) > w) { st = p7; y += 2f; }
            if (WU(st, s) > w)
            {
                if (pFit == null) pFit = Px0(UIFont.G7, false);
                pFit.fontSize = 8 * Mathf.Max(1, Mathf.RoundToInt(P * 2f / 3f));
                st = pFit;
                y += 1f;
            }
            T(cx, y, s, st, c, 1);
        }

        private void TFitInk(float x, float y, float w, string s, Color c, bool shadow)
        {
            if (WU(p11, s) <= w) T(x, y, s, p11, c, 0, shadow);
            else T(x, y + 2f, s, WU(p9, s) <= w ? p9 : p7, c, 0, shadow);
        }
    }
}
