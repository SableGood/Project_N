using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v153 작전의 끝 (사용자 12-25: 끝나자마자 바로 로비로 넘어가 이상함 · 무한 모드/궤도 탈출 고를 때, 게임 오버·종료 때 연출과 결과 창이 있어야 함)
    //  스테이지 클리어: 모함이 무너지는 연출(EndCinematic) → 고르기 화면 (무한 모드 / 궤도 탈출)
    //  끝: 연출 → 결과 화면 (왼쪽 = 기록이 한 줄씩 · 오른쪽 = 운용한 정거장 그림) → 화면이 어두워지며 모함으로 · 포기(Esc 메뉴)도 결과를 봄
    //  화면 말투는 메인 메뉴와 같음 (상자 없이 글과 가는 선 · 고른 줄 = 도는 정팔면체)
    public partial class GrayboxHUD
    {
        private bool endStarted, newBest;
        private float resultAt = -1f, choiceAt = -1f, nextFleet;
        private int endSel, choiceSel, shownRows, best;
        private struct Unit { public string Name; public ModuleType Type; public string Code; public int N; }
        private readonly List<Unit> fleet = new List<Unit>();        // 운용한 정거장 (끝나기 직전 모습)
        private readonly HashSet<ModuleType> known = new HashSet<ModuleType>();   // 이번 작전 전에 해금돼 있던 모듈
        private readonly List<string> fresh = new List<string>();

        // 1초마다: 지금 정거장 구성을 적어 둠 (파괴·추락이면 끝난 뒤엔 모듈이 없음)
        private void FleetTick()
        {
            if (station == null || station.Dead || Time.time < nextFleet) return;
            if (nextFleet <= 0f) foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType))) if (GameFlow.Unlocked(t)) known.Add(t);
            nextFleet = Time.time + 1f;
            fleet.Clear();
            foreach (StationSection s in station.Sections)
            {
                if (s == null || s.State == SectionState.Lost || s.Building) continue;
                string name = s.Node != null ? s.Node.Name : s.Def.Name, code = s.Node != null ? s.Node.Code : null;
                int i = fleet.FindIndex(u => u.Name == name);
                if (code == null) TechIcons.ForModule(s.Type);   // 살아 있을 때 그림을 찍어 둠
                if (i < 0) fleet.Add(new Unit { Name = name, Type = s.Type, Code = code, N = 1 });
                else { Unit u = fleet[i]; u.N++; fleet[i] = u; }
            }
        }

        // ── 고르기 (스테이지 클리어) ──
        private void ChoiceUpdate()
        {
            if (!choiceUnlocked)
            {
                choiceUnlocked = true;
                HideTools();
                EndCinematic.Play(station, spawner.BossGone ? EndKind.BossDown : EndKind.None, spawner.BossPos, spawner.BossRot, () =>
                {
                    if (spawner.Infinite || station.Dead) return;   // v185 연출을 보는 동안 방장이 이미 고름
                    choiceAt = Time.unscaledTime;
                    choiceSel = 0;
                    Modal = true;
                    GameClock.Set(0f);   // 고르는 동안 멈춤 (채굴·건설·버틴 시간이 공짜로 늘지 않게)
                    OrbitCamera.SetLock(false);
                });
                return;
            }
            if (choiceAt < 0f || NetWorld.Guest) return;   // v185 다음은 방장이 고름
            int d = ListKey();
            if (d != 0) { choiceSel = Mathf.Clamp(choiceSel + d, 0, 1); Sfx.Play("ui.hover"); }
            if (GB.Pressed(Key.Enter) || GB.Pressed(Key.NumpadEnter)) { Sfx.Play("ui.click"); if (choiceSel == 0) ChooseInfinite(); else ChooseExtract(); }
            else if (GB.Pressed(Key.Backspace)) ChooseExtract();
        }

        // v185 손님: 방장이 무한 모드·궤도 탈출을 고름 → 고르기 화면을 닫고 이어 감
        private void ChoiceDone()
        {
            if (choiceAt < 0f || spawner == null || spawner.AwaitChoice && !station.Dead) return;
            choiceAt = -1f;
            Modal = false;
            if (orbit != null && !orbit.Boarded) OrbitCamera.SetLock(true);
        }

        private void ChooseInfinite()
        {
            choiceAt = -1f;
            Modal = false;
            GameClock.Set(1f);
            spawner.ContinueInfinite();
            if (orbit != null && !orbit.Boarded) OrbitCamera.SetLock(true);
        }

        // v079 회수: 무한 모드(트리톤 붕괴)로 넘어가며 카운트다운 시작 (컷씬 동안은 시간이 멈춰 있어 끝난 뒤부터 셈)
        private void ChooseExtract()
        {
            ChooseInfinite();
            station.RequestExtraction();
        }

        private void DepositHaul(bool success)
        {
            if (hauled || station == null) return;
            hauled = true;
            haulGain = GameFlow.Deposit(station.Mined, success, 3000f + Survived * 15f + (station.EnemyKills + station.ModuleKills) * 60f);   // v192
        }

        // 연출·고르기·결과 동안 치울 것 (실루엣 · 미리보기 · 시험 창)
        private void HideTools()
        {
            TestOpen = false;
            if (wire != null) wire.Show(false);
            if (preview != null) preview.Show(null);
        }

        private static int ListKey() => (GB.Pressed(Key.DownArrow) || GB.Pressed(Key.S) ? 1 : 0) - (GB.Pressed(Key.UpArrow) || GB.Pressed(Key.W) ? 1 : 0);

        // 메인 메뉴와 같은 글 목록 한 줄 (고른 줄 = 왼쪽 선 + 도는 정팔면체) → 눌렀으면 true
        private bool ListItem(float x, ref float y, int id, ref int sel, string text, string note, float a = 1f)
        {
            const float H = 26f;
            Rect r = RU(x - 6f, y, Mathf.Max(170f, WU(p14, text) + 12f), H);
            if (Event.current.type == EventType.Repaint && r.Contains(Event.current.mousePosition))
            {
                if (lastHoverBtn != r) sel = id;   // 마우스가 새로 올라왔을 때만 (가만히 둔 마우스가 키보드 고르기를 막지 않게)
                hoverBtn = r;
            }
            bool on = sel == id;
            T(x, y + 5f, text, p14, new Color(Ivory.r, Ivory.g, Ivory.b, (on ? 1f : 0.6f) * a));
            if (on)
            {
                BoxU(0f, y + 13f, x - 28f, 1f, new Color(Act.r, Act.g, Act.b, a));
                Gem(x - 19f, y + 13f, new Color(Act.r, Act.g, Act.b, a));
            }
            y += H;
            if (note != null) { T(x, y - 1f, note, p7, new Color(Soft.r, Soft.g, Soft.b, (on ? 1f : 0.55f) * a)); y += 12f; }
            bool hit = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (hit) Sfx.Play("ui.click");
            return hit;
        }

        private void Veil(float a)
        {
            if (Event.current.type != EventType.Repaint) return;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(Navy.r, Navy.g, Navy.b, 0.5f * a));
            ScrimLeft(0.9f * a);
        }

        private void DrawStageClear()
        {
            float age = Time.unscaledTime - choiceAt, a = Mathf.Clamp01(age / 0.5f);
            Veil(a);
            const float X = 56f;
            bool tall = VH >= 440f;
            float y = Mathf.Round(VH * (tall ? 0.2f : 0.12f));
            Color iv = new Color(Ivory.r, Ivory.g, Ivory.b, a), so = new Color(Soft.r, Soft.g, Soft.b, a);
            T(X, y, $"{Stages.Now.Planet} · {Stages.Now.Place}", p7, so);
            y += 14f;
            T(X, y, "적 모함을 격파했습니다", p14, iv);
            y += 23f;
            BoxU(X, y, Mathf.Round(320f * Mathf.SmoothStep(0f, 1f, age / 0.7f)), 1f, Act);
            y += 9f;
            float x = X;
            void Fact(string n, string v) { T(x, y, n, p7, so); T(x, y + 11f, v, p11, iv); x += Mathf.Max(WU(p7, n), WU(p11, v)) + 26f; }
            Fact("버틴 시간", Clock(Survived));
            Fact("적 격추", station.EnemyKills.ToString());
            Fact("채굴한 He-3", station.Mined.ToString("N0"));
            y += tall ? 62f : 40f;
            if (NetWorld.Guest) { T(X, y, "방장이 다음을 고르는 중" + new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3), p9, so); T(X, y + 18f, "무한 모드 · 궤도 탈출", p7, so); return; }   // v185
            T(X, y, "다음을 고르십시오", p7, so);
            y += 14f;
            if (ListItem(X, ref y, 0, ref choiceSel, "무한 모드", "트리톤이 무너지며 파편이 끝없이 쏟아집니다. 버틴 만큼 더 채굴하고, 언제든 Esc 메뉴에서 회수를 부를 수 있습니다.", a)) ChooseInfinite();
            y += 12f;
            if (ListItem(X, ref y, 1, ref choiceSel, "궤도 탈출", $"EXODUS를 부릅니다. 붕괴 속에서 {Station.ExtractTime:0}초를 버티면 채굴한 He-3를 모두 가지고 떠납니다.", a)) ChooseExtract();
            T(X, VH - 24f, "위·아래 고르기   Enter 결정", p7, new Color(Soft.r, Soft.g, Soft.b, 0.7f * a));
        }

        // ── 끝 ──
        private void EndUpdate()
        {
            if (!endStarted)
            {
                endStarted = true;
                deadTime = Time.time;
                if (paused) SetPaused(false);
                Modal = true;
                HideTools();
                SingleAssist.Release();
                DepositHaul(station.Extracted || station.HostLost);
                Records();
                EndKind kind = station.Aborted ? EndKind.None : station.FailWhy != null ? EndKind.Fail : station.OrbitLost ? EndKind.Fall :
                    station.Extracted ? (Stages.Now.Rule == StageRule.Escort ? EndKind.Hold : EndKind.Extract) : station.Ended ? EndKind.Extract : EndKind.CoreLost;
                EndCinematic.Play(station, kind, Vector3.zero, Quaternion.identity, () =>
                {
                    resultAt = Time.unscaledTime;
                    OrbitCamera.SetLock(false);
                    shownRows = 0;
                    endSel = station.Extracted || Net.Online ? 1 : 0;
                    Sfx.Play(station.Extracted ? "end.win" : "end.lose");
                });
                return;
            }
            if (resultAt < 0f || GameFlow.Leaving) return;
            int d = ListKey();
            if (d != 0 && !Net.Online) { endSel = Mathf.Clamp(endSel + d, 0, 1); Sfx.Play("ui.hover"); }
            if (GB.Pressed(Key.Enter) || GB.Pressed(Key.NumpadEnter))
            {
                Sfx.Play("ui.click");
                if (Time.unscaledTime - resultAt < RevealAll) resultAt -= RevealAll;   // 첫 Enter = 기록을 한 번에
                else GameFlow.Leave(endSel == 0);
            }
            else if (GB.Pressed(Key.Escape)) GameFlow.Leave(false);
        }

        // 기록: 트리톤 = 가장 오래 버틴 시간 · 다른 지역 = 가장 빠른 성공
        private void Records()
        {
            foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType))) if (GameFlow.Unlocked(t) && !known.Contains(t)) fresh.Add(ModuleDefs.Get(t).Name);
            if (!station.Aborted || station.Extracted || Stages.Now.HasInfinite) NodeStars.Finish(spawner != null ? spawner.InfiniteTime : 0f);   // v181 (기록보다 먼저: 예전 기록을 별로 치기 때문)
            Feats.Report(station, spawner != null ? spawner.InfiniteTime : 0f);   // v194
            string key = Save.BestKey(GameFlow.Planet);
            int sec = Mathf.FloorToInt(Survived);
            best = Save.GetInt(key, 0);
            bool longer = Stages.Now.HasInfinite;
            newBest = !station.Aborted && Stages.Now.Timed && (longer ? sec > best : station.Extracted && (best == 0 || sec < best));
            if (!newBest) return;
            Save.SetInt(key, sec);
            Save.Flush();
        }

        private const float RevealAll = 2.6f;

        private void DrawResult()
        {
            EndCinematic.DrawUnder();
            if (resultAt < 0f) return;
            float age = Time.unscaledTime - resultAt, a = Mathf.Clamp01(age / 0.5f);
            bool win = station.Extracted, tall = VH >= 440f;
            Veil(a);
            string head, why;
            if (station.Aborted && station.FailWhy != null) { head = "작전 중단"; why = station.FailWhy; }   // v185 멀티
            else if (station.Aborted) { head = "작전 포기"; why = "모함으로 물러납니다"; }
            else if (station.FailWhy != null) { head = "작전 실패"; why = station.FailWhy; }
            else if (station.StageBonus > 0) { head = "작전 성공"; why = $"{Stages.Now.WinText} · 보너스 He-3 +{station.StageBonus}"; }
            else if (win) { head = "궤도 탈출 성공"; why = "EXODUS가 정거장을 회수했습니다"; }
            else if (station.OrbitLost) { head = "궤도 이탈"; why = $"{Stages.Now.Planet} 대기로 추락했습니다"; }
            else { head = "사령부 파괴"; why = "정거장을 잃었습니다"; }

            const float X = 56f, W = 300f;
            float y = Mathf.Round(VH * (tall ? 0.13f : 0.06f)), rowH = tall ? 17f : 14f;
            Color hc = win ? Ivory : Threat;
            Color A(Color c, float m = 1f) => new Color(c.r, c.g, c.b, c.a * a * m);
            T(X, y, $"{Stages.Now.Planet} · {Stages.Now.Place}" + (ThreatLevel.Now > 0 ? $" · 위협 {ThreatLevel.Now} {ThreatLevel.Name[ThreatLevel.Now]}" : ""), p7, A(Soft));
            if (ThreatLevel.Raised > 0) T(X + W, y, ThreatLevel.Raised < ThreatLevel.Max ? $"위협 {ThreatLevel.Raised + 1}단계 열림" : "위협 최고 단계 완료", p7, A(Act), 2);   // v193
            y += 14f;
            T(X, y, head, p14, A(hc));
            y += 23f;
            BoxU(X, y, Mathf.Round(W * Mathf.SmoothStep(0f, 1f, age / 0.8f)), 1f, win ? Act : Threat);
            y += 8f;
            T(X, y, why, p9, A(Soft));
            if (NodeStars.Won != 0)   // v181 별
            {
                y += tall ? 18f : 14f;
                float sx = X;
                for (int i = 0; i < 3; i++)
                {
                    float u = Mathf.Clamp01((age - 0.5f - 0.35f * i) / 0.18f);
                    bool got = (NodeStars.Won >> i & 1) != 0, fr = (NodeStars.Fresh >> i & 1) != 0;
                    string gt = NodeStars.Goal(Stages.Now, i);
                    StarGem(new Vector2((sx + 5f) * P, (y + 5f) * P), 5f * P * (got ? 1f + 0.6f * (1f - u) : 1f), got && u > 0f, A(got && u > 0f ? Act : StarOff));
                    sx += 14f;
                    T(sx, y + 1f, gt, p7, A(got ? fr && Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f ? Act : Ivory : Soft));
                    sx += WU(p7, gt) + 14f;
                }
                y += tall ? 24f : 16f;
            }
            else y += tall ? 32f : 20f;

            // 기록이 한 줄씩 (0.16초 간격 · 숫자는 세어 올라감)
            int row = 0;
            float Row(out bool on) { float t0 = 0.45f + 0.16f * row++; on = age >= t0; if (on && row > shownRows && Event.current.type == EventType.Repaint) { shownRows = row; if (age < RevealAll + 0.5f) Sfx.Play("end.tick"); } return Mathf.Clamp01((age - t0) / 0.5f); }
            float Up(float v, float u) => v * (1f - Mathf.Pow(1f - u, 3f));

            float k0 = Row(out bool on0);
            if (on0)
            {
                T(X, y, win && !Stages.Now.HasInfinite ? "걸린 시간" : "버틴 시간", p7, Soft);
                Num(X, y + 38f, Clock(Up(Survived, k0)), true, Ivory);
                if (newBest) T(X + W, y + 27f, "새 기록", p9, Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f ? Act : Ivory, 2);
                else if (best > 0) T(X + W, y + 29f, "최고 " + Clock(best), p7, Soft, 2);
            }
            y += tall ? 54f : 46f;
            void Line(string n, string v) { T(X, y + 2f, n, p7, Soft); T(X + W, y, v, p9, Ivory, 2); BoxU(X, y + rowH - 3f, W, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.12f)); }
            void Count(string n, float v) { float u = Row(out bool on); if (on) Line(n, Mathf.RoundToInt(Up(v, u)).ToString("N0")); y += rowH; }
            if (spawner != null && spawner.Infinite) { Row(out bool on); if (on) Line("무한 모드", Clock(spawner.InfiniteTime)); y += rowH; }
            Count("적 격추", station.EnemyKills);
            Count("포탑이 처치", station.ModuleKills);
            Count("직접 처치", player != null ? player.Kills : 0);
            { Row(out bool on); if (on) Line("건설 · 강화", $"{station.Builds} · {station.Upgrades}"); y += rowH; }

            // He-3: 채굴 → 모함
            y += tall ? 14f : 6f;
            float kh = Row(out bool onH);
            if (onH)
            {
                float keep = station.Extracted || station.HostLost ? 1f : GameFlow.FailKeep;
                if (keep >= 1f && ThreatLevel.Now > 0) T(X + W * 0.5f, y + 38f, $"위협 {ThreatLevel.Now}단계 보상 ×{ThreatLevel.Gain(ThreatLevel.Now):0.#}", p7, Act, 1);
                T(X, y, "채굴한 He-3", p7, Soft);
                float w = Num(X, y + 27f, station.Mined.ToString("N0"), false, Ivory);
                ArrowU(X + w + 9f, y + 17f, Soft);
                T(X + w + 26f, y, "모함으로", p7, Soft);
                Num(X + w + 26f, y + 27f, "+" + Mathf.RoundToInt(Up(haulGain, kh)).ToString("N0"), false, Act);
                T(X + W, y, "모함 보유", p7, Soft, 2);
                Num(X + W, y + 27f, Mathf.RoundToInt(GameFlow.Bank - haulGain + Up(haulGain, kh)).ToString("N0"), false, Ivory, 2);
                Line01(X, y + 33f, W, keep * kh, win ? Act : Ivory);
                if (keep < 0.999f) T(X, y + 38f, $"회수하지 못해 {keep * 100f:0}%만 가져갑니다", p7, Soft);
            }
            y += tall ? 58f : 48f;
            // v187 처음 끝낸 작은 작전의 부품
            SuitPart prize = NodeStars.First ? SuitParts.FromNode(Stages.Now.Id) : null;
            if (prize != null)
            {
                Row(out bool on);
                if (on)
                {
                    float q = tall ? 40f : 32f;
                    Texture pt = TechIcons.ForPart(prize);
                    if (pt != null && Event.current.type == EventType.Repaint) PixelRender.DrawImage(RU(X, y - 3f, q, q), pt);
                    SuitParts.Lines(prize, pGood, pBad);
                    T(X + q + 8f, y, "새 우주복 부품", p7, Soft);
                    T(X + q + 8f, y + 10f, prize.Name, p11, Act);
                    float gx = X + q + 8f;
                    foreach (string g in pGood) { T(gx, y + 25f, g, p7, Ivory); gx += WU(p7, g) + 8f; }
                    foreach (string g in pBad) { T(gx, y + 25f, g, p7, Threat); gx += WU(p7, g) + 8f; }
                }
                y += tall ? 46f : 38f;
            }
            if (fresh.Count > 0 && prize != null && !tall) { Row(out bool on); if (on) T(X + W, y - 38f, "모듈 도감에 추가 · " + string.Join(" · ", fresh), p7, Act, 2); }   // 720p: 아래 버튼과 안 겹치게 부품 줄 오른쪽에
            else if (fresh.Count > 0) { Row(out bool on); if (on) { T(X, y, "모듈 도감에 추가", p7, Soft); T(X + W, y - 2f, string.Join(" · ", fresh), p9, Act, 2); } }

            // 오른쪽: 운용한 정거장 · v194 새 업적은 그 아래
            DrawFleet(age, a, tall);
            DrawFeats(age, a);

            // 다음
            float ny = VH - (tall ? 84f : 62f), na = Mathf.Clamp01((age - 1.2f) / 0.4f);
            if (na > 0f && !GameFlow.Leaving)
            {
                if (!Net.Online && ListItem(X, ref ny, 0, ref endSel, "다시 출격", null, na)) GameFlow.Leave(true);
                if (ListItem(X, ref ny, 1, ref endSel, Net.Online ? "대기실로 귀환" : "모함으로 귀환", null, na)) GameFlow.Leave(false);
            }
            T(VW - 16f, VH - 19f, "Enter 결정   Esc 모함으로", p7, new Color(Soft.r, Soft.g, Soft.b, 0.7f * na), 2);
        }

        // v194 새로 이룬 업적 (오른쪽 아래 · 한 줄에 하나)
        private void DrawFeats(float age, float a)
        {
            int n = Mathf.Min(4, Feats.Fresh.Count);
            if (n == 0 || age < 1.4f) return;
            const float W = 230f;
            float x = VW - 48f - W, y = VH - 44f - n * 24f, u = Mathf.Clamp01((age - 1.4f) / 0.4f) * a;
            T(x, y - 12f, Feats.Fresh.Count > n ? $"업적 {Feats.Fresh.Count}개 달성" : "업적 달성", p7, new Color(Soft.r, Soft.g, Soft.b, u));
            for (int i = 0; i < n; i++, y += 24f)
            {
                Feat f = Feats.Fresh[i];
                BoxU(x, y, W, 1f, new Color(Act.r, Act.g, Act.b, 0.5f * u));
                T(x, y + 5f, f.Name, p9, new Color(Ivory.r, Ivory.g, Ivory.b, u));
                T(x + W, y + 7f, Feats.Reward(f), p7, new Color(Act.r, Act.g, Act.b, u), 2);
            }
        }

        private void DrawFleet(float age, float a, bool tall)
        {
            if (fleet.Count == 0 || VW < 620f) return;
            const float C = 62f, IM = 44f;
            int cols = VW >= 860f ? 5 : VW >= 720f ? 4 : 3;
            float w = cols * C, x0 = VW - 48f - w, y = Mathf.Round(VH * (tall ? 0.13f : 0.06f));
            T(x0, y, "운용한 정거장", p7, new Color(Soft.r, Soft.g, Soft.b, a));
            y += 12f;
            BoxU(x0, y, w, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.28f * a));
            y += 8f;
            int rows = tall ? 5 : 4, fresh = Mathf.Min(4, Feats.Fresh.Count);
            if (fresh > 0) rows = Mathf.Clamp(Mathf.FloorToInt((VH - 60f - fresh * 24f - y) / (IM + 28f)), 1, rows);   // v194 아래의 업적과 겹치지 않게
            int max = cols * rows;
            for (int i = 0; i < fleet.Count && i < max; i++)
            {
                float u = Mathf.Clamp01((age - 0.6f - 0.07f * i) / 0.25f);
                if (u <= 0f) break;
                Unit f = fleet[i];
                float cx = x0 + (i % cols) * C + C * 0.5f, cy = y + (i / cols) * (IM + 28f);
                Texture tex = f.Code != null ? TechIcons.Get(f.Code) : TechIcons.ForModule(f.Type);
                if (tex != null && Event.current.type == EventType.Repaint)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, u);
                    PixelRender.DrawImage(RU(cx - IM * 0.5f, cy, IM, IM), tex);
                    GUI.color = old;
                }
                Color nc = new Color(Soft.r, Soft.g, Soft.b, u);
                int sp = WU(p7, f.Name) > C - 2f ? f.Name.LastIndexOf(' ') : -1;   // 길면 마지막 띄어쓰기에서 두 줄
                T(cx, cy + IM + 2f, sp > 0 ? f.Name.Substring(0, sp) : f.Name, p7, nc, 1);
                if (sp > 0) T(cx, cy + IM + 11f, f.Name.Substring(sp + 1), p7, nc, 1);
                if (f.N > 1) T(cx + IM * 0.5f + 4f, cy + IM - 10f, "×" + f.N, p9, new Color(Ivory.r, Ivory.g, Ivory.b, u), 2);
            }
        }

        // ── 무한 모드·궤도 탈출이 시작될 때 가운데 제목 (3.5초) ──
        private void DrawExtraction()
        {
            if (station == null || station.Dead || spawner == null || !spawner.Infinite) return;
            float cx = Mathf.Floor(VW * 0.5f), t = spawner.InfiniteTime;
            if (t <= 0f || t >= 3.6f) return;
            float a = Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((3.6f - t) / 0.6f), y = Mathf.Round(VH * 0.3f);
            bool ex = station.Extracting;
            T(cx, y, ex ? "궤도 탈출" : "무한 모드", p14, new Color(Ivory.r, Ivory.g, Ivory.b, a), 1);
            float w = Mathf.Round(220f * Mathf.SmoothStep(0f, 1f, t / 0.7f));
            BoxU(cx - w * 0.5f, y + 22f, w, 1f, new Color(Act.r, Act.g, Act.b, a));
            T(cx, y + 28f, ex ? $"EXODUS가 올 때까지 {Station.ExtractTime:0}초" : "무너지는 트리톤에서 버티십시오", p9, new Color(Soft.r, Soft.g, Soft.b, a), 1);
        }

        // 회수 카운트다운: 위 가운데 (위기 띠 위 · DrawAlerts가 부름) → 다음 y
        private float DrawExtractClock(float y)
        {
            if (station == null || !station.Extracting) return y;
            const float W = 150f;
            float cx = Mathf.Floor(VW * 0.5f);
            T(cx, y, "EXODUS 도착까지", p9, Ivory, 1);
            Num(cx, y + 33f, Clock(station.ExtractLeft), true, station.ExtractLeft < 10f ? Act : Ivory, 1);
            Line01(cx - W * 0.5f, y + 38f, W, 1f - station.ExtractLeft / Station.ExtractTime, Act);
            return y + 46f;
        }
    }
}
