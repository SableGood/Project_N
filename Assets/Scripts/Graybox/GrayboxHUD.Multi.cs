using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v170 멀티플레이 화면 (메인 메뉴 → 멀티플레이): 방 만들기 · 코드로 참가 → 대기실
    //  저장소 화면과 같은 말투 (왼쪽 글 목록 · 고른 줄 = 도는 정팔면체 · 상자 없음) · 뒤 = 모함 겉모습
    //  v171 Unity Relay로 실제로 이어짐: 방을 만들면 코드가 나옴 → 복사해 보내고, 손님은 붙여넣어 참가 · 아직 맞춰지지 않은 것(적 · 정거장)은 화면에 그대로 적음
    public partial class GrayboxHUD
    {
        private int mpSel;
        private string mpCode = "", mpNote = "";
        private static string LiveNote(bool together) => together ? "적 · 정거장 · He-3을 모두 함께 씀 · 방장 컴퓨터가 계산" : "서로의 몸과 신호만 이어짐 · 적과 정거장은 저마다 따로";
        private float copiedAt = -9f;
        private static bool Joining => NetSession.Now != null && !NetSession.Now.Joined;   // 방장의 답을 기다리는 중

        private void OpenMulti()
        {
            mpSel = 0;
            mpNote = NetSession.Parting = "";
            GameFlow.Show(FlowScreen.Multi);
        }

        // ── 글 넣기: 새 입력 방식만 쓰므로 GUI.TextField 대신 직접 ──
        //  v232 이름은 게임이 한글을 조합함 (Hangul): 글자는 글쇠 자리로 받고, 숫자 · 띄어쓰기 · 기호만 onTextInput에서. 윈도우 입력기는 끔
        private int typeAt;                    // 0 없음 · 2 방 코드 · 3 저장소 이름
        private static bool typeKo = true;     // 한글 ↔ 영문 (Tab · 한/영 · 글 옆 단추)
        private readonly List<char> jamo = new List<char>();   // 조합 중인 글자의 자모
        private string composing = "", typed = "";             // typed = 이번 프레임에 들어온 영문자 (차례와 대소문자를 여기서 알아냄)
        private float backNext;
        private bool Typing => typeAt != 0;
        private void TypeOn(int id)
        {
            if (typeAt == id) return;
            TypeOff();
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            typeAt = id;
            jamo.Clear();
            composing = typed = "";
            kb.onTextInput += OnType;
            kb.SetIMEEnabled(false);
        }
        private void TypeOff()
        {
            if (typeAt == 0) return;
            Settle();
            typeAt = 0;
            typed = "";
            Keyboard kb = Keyboard.current;
            if (kb != null) kb.onTextInput -= OnType;
        }
        private void Settle()   // 조합 중인 글자를 끝냄
        {
            if (typeAt == 3) slotName += composing;
            composing = "";
            jamo.Clear();
        }
        private void OnType(char c)
        {
            if (char.IsControl(c)) return;
            if (typeAt == 2) { if (mpCode.Length < 12 && char.IsLetterOrDigit(c) && c < 128) mpCode += char.ToUpperInvariant(c); return; }
            if (typeAt != 3 || Hangul.Is(c)) return;   // 윈도우가 조합한 한글은 버림 (글쇠로 이미 받음)
            if (char.IsLetter(c)) { typed += c; return; }
            Settle();
            if (slotName.Length < Save.NameMax) slotName += c;
        }
        // 이번 프레임에 눌린 글자 글쇠 → 자모나 영문
        private void TypeLetters(Keyboard kb)
        {
            string got = typed;
            typed = "";
            if (kb.ctrlKey.isPressed || kb.leftAltKey.isPressed) return;
            var hit = new List<int>();
            for (int i = 0; i < 26; i++) if (kb[(Key)((int)Key.A + i)].wasPressedThisFrame) hit.Add(i);
            if (hit.Count == 0) return;
            if (hit.Count > 1 && got.Length > 1) hit.Sort((a, b) => Order(got, a).CompareTo(Order(got, b)));   // 한 프레임에 둘 이상: 들어온 차례대로
            bool shift = kb.shiftKey.isPressed;
            for (int n = 0; n < hit.Count; n++)
            {
                if (!typeKo)
                {
                    char c = got.Length == hit.Count ? got[n] : (char)((shift ? 'A' : 'a') + hit[n]);
                    if (slotName.Length < Save.NameMax) slotName += c;
                    continue;
                }
                jamo.Add(Hangul.Jamo(hit[n], shift));
                string s = Hangul.Build(jamo, out int last);
                if (slotName.Length + s.Length > Save.NameMax) { jamo.RemoveAt(jamo.Count - 1); continue; }
                slotName += s.Substring(0, s.Length - 1);   // 끝난 글자는 넘기고 마지막 글자만 조합 중으로
                jamo.RemoveRange(0, last);
                composing = s.Substring(s.Length - 1);
            }
        }
        private static int Order(string got, int key) { int i = got.IndexOf((char)('a' + key), System.StringComparison.OrdinalIgnoreCase); return i < 0 ? 99 : i; }
        private void TypeSwap() { Settle(); typeKo = !typeKo; Sfx.Play("ui.hover"); }
        private void PasteCode()   // 복사해 온 코드 (앞뒤 빈칸 · 다른 글자는 뺌)
        {
            string s = "";
            foreach (char c in GUIUtility.systemCopyBuffer ?? "") if (c < 128 && char.IsLetterOrDigit(c) && s.Length < 12) s += char.ToUpperInvariant(c);
            if (s.Length > 0) mpCode = s;
            Sfx.Play(s.Length > 0 ? "ui.select" : "ui.deny");
        }
        private void TypeKeys()   // 글자 · 한/영 · 지우기 (누르고 있으면 이어서)
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (typeAt == 3)
            {
                if (kb.tabKey.wasPressedThisFrame || kb.rightAltKey.wasPressedThisFrame) TypeSwap();
                TypeLetters(kb);
            }
            if (typeAt == 2 && kb.ctrlKey.isPressed && kb.vKey.wasPressedThisFrame) { PasteCode(); return; }
            if (kb.backspaceKey.wasPressedThisFrame) backNext = Time.unscaledTime + 0.4f;
            else if (!kb.backspaceKey.isPressed || Time.unscaledTime < backNext) return;
            else backNext = Time.unscaledTime + 0.05f;
            if (typeAt == 3 && jamo.Count > 0) { jamo.RemoveAt(jamo.Count - 1); composing = Hangul.Build(jamo, out _); }   // 조합 중이면 자모 하나씩
            else if (typeAt == 3 && slotName.Length > 0) slotName = slotName.Substring(0, slotName.Length - 1);
            else if (typeAt == 2 && mpCode.Length > 0) mpCode = mpCode.Substring(0, mpCode.Length - 1);
        }
        private static string CallSign => Save.Name;   // v191 고른 유저의 이름으로 참가

        private void MakeRoom()
        {
            TypeOff();
            mpNote = "";
            NetSession.Open(true, RelayLink.Host(Net.MaxPlayers), CallSign, (byte)Upgrades.Suit, (byte)Paints.Worn);   // 출격은 NetPump가
            Sfx.Play("ui.open");
        }

        private void JoinRoom()
        {
            TypeOff();
            NetSession.Parting = "";
            if (mpCode.Length < 6) { mpNote = "방장에게 받은 여섯 글자 코드를 넣으세요"; Sfx.Play("ui.deny"); return; }
            mpNote = "";
            NetSession.Open(false, RelayLink.Join(mpCode), CallSign, (byte)Upgrades.Suit, (byte)Paints.Worn);
            Sfx.Play("ui.click");
        }

        private void LeaveRoom() { bool host = NetSession.Now != null && NetSession.Now.Host; NetSession.Now?.Close(); mpSel = host ? 0 : 1; mpNote = NetSession.Parting = ""; Sfx.Play("ui.click"); }

        private void MultiStage(int d)
        {
            NetSession s = NetSession.Now;
            if (s == null || !s.Host) return;
            var open = new List<string>();
            foreach (PlanetNode p in Planets) foreach (MapNode n in p.Nodes) if (NodeStars.Block(p.Id, n.Id) == null) open.Add(n.Id);
            if (open.Count == 0) return;
            s.SetStage(open[(open.IndexOf(s.Stage) + d + open.Count) % open.Count]);
            Sfx.Play("ui.hover");
        }

        // 키: 방 밖 = 위아래·Enter · 방 안 = 좌우(작전) · Enter(출격·준비) — 글을 넣는 동안은 쉼
        private void MultiKeys()
        {
            NetSession s = NetSession.Now;
            if (Typing) { TypeKeys(); return; }
            if (Joining) return;
            int v = (GB.Pressed(Key.DownArrow) || GB.Pressed(Key.S) ? 1 : 0) - (GB.Pressed(Key.UpArrow) || GB.Pressed(Key.W) ? 1 : 0);
            int h = (GB.Pressed(Key.RightArrow) || GB.Pressed(Key.D) ? 1 : 0) - (GB.Pressed(Key.LeftArrow) || GB.Pressed(Key.A) ? 1 : 0);
            if (s == null) { if (v != 0) { mpSel = Mathf.Clamp(mpSel + v, 0, 1); Sfx.Play("ui.hover"); } }
            else if (h != 0) MultiStage(h);
        }
        private void MultiEnter()
        {
            if (Typing) { bool join = typeAt == 2; TypeOff(); if (join) JoinRoom(); return; }
            NetSession s = NetSession.Now;
            if (Joining) return;
            if (s == null) { if (mpSel == 0) MakeRoom(); else JoinRoom(); }
            else if (s.Host) { if (s.LaunchBlock == null) { Sfx.Play("ui.click"); s.Launch(); } else Sfx.Play("ui.deny"); }
            else if (s.Me != null) { s.SetReady(!s.Me.Ready); Sfx.Play("ui.select"); }
        }
        // Esc: 방 안이면 방에서 나옴 → 한 번 더 = 메인 메뉴
        private void MultiBack()
        {
            if (Typing) { TypeOff(); return; }
            if (NetSession.Now != null) LeaveRoom(); else GameFlow.Show(FlowScreen.Title);
        }

        // 글 넣는 줄: 밑줄 하나 (누르면 주황 · 깜빡이는 막대)
        private void Field(float x, float y, float w, int id, string s, string empty)
        {
            Rect r = RU(x, y - 2f, w, 18f);
            bool on = typeAt == id, hov = r.Contains(Event.current.mousePosition);
            string show = (s ?? "") + (on ? composing : "");
            if (show.Length > 0) T(x, y, show, p9, Ivory);
            else if (!on) T(x, y, empty, p9, new Color(Soft.r, Soft.g, Soft.b, 0.6f), 0, false);
            if (on && Mathf.Repeat(Time.unscaledTime, 0.9f) < 0.5f) BoxU(x + WU(p9, show) + 1f, y, 1f, 11f, Act);
            BoxU(x, y + 14f, w, 1f, on ? Act : new Color(Ivory.r, Ivory.g, Ivory.b, hov ? 0.6f : 0.3f));
            if (hov && Event.current.type == EventType.Repaint) hoverBtn = r;
            bool sw = false;
            if (id == 3 && on)   // v232 한글 ↔ 영문
            {
                string la = typeKo ? "한글" : "영문";
                Rect q = RU(x + w + 5f, y - 2f, WU(p7, la) + 8f, 18f);
                sw = q.Contains(Event.current.mousePosition);
                T(x + w + 9f, y + 2f, la, p7, sw ? Ivory : Act);
                T(x, y + 19f, typeKo ? "Tab = 영문으로" : "Tab = 한글로", p7, Soft);
                if (sw && Event.current.type == EventType.Repaint) hoverBtn = q;
                if (GUI.Button(q, GUIContent.none, GUIStyle.none)) TypeSwap();
            }
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) TypeOn(id);
            else if (on && !sw && GB.LMBDown && !hov && Event.current.type == EventType.Repaint) TypeOff();
        }

        private bool WordBtn(float x, float y, string s, Color c, int al = 0)   // 글 단추 (상자 없음)
        {
            float w = WU(p9, s), x0 = al == 2 ? x - w : x;
            Rect r = RU(x0 - 4f, y - 3f, w + 8f, 17f);
            bool hov = r.Contains(Event.current.mousePosition);
            if (hov && Event.current.type == EventType.Repaint) { hoverBtn = r; BoxU(x0, y + 12f, w, 1f, c); }
            T(x0, y, s, p9, hov ? Ivory : c);
            bool hit = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (hit) Sfx.Play("ui.click");
            return hit;
        }

        private void DrawMulti(float k)
        {
            ScrimLeft(0.92f);
            bool wait = Joining;
            if (NetSession.Now != null && !wait) { DrawRoom(NetSession.Now); return; }
            const float X = 48f, W = 236f;
            bool tall = VH >= 440f;
            float y = Mathf.Round(VH * (tall ? 0.17f : 0.1f));
            T(X, y, "멀티플레이", p14, Ivory);
            T(X, y + 22f, $"2~{Net.MaxPlayers}명이 정거장 하나를 함께 지킴", p7, Soft);
            y += tall ? 62f : 48f;
            T(X, y, CallSign, p11, Ivory);   // v191 이름과 장비 = 고른 저장소 (첫 화면 다음에 고름)
            T(X, y + 17f, $"저장소 {Save.Slot + 1}  ·  별 {NodeStars.Total}  ·  {SuitName((byte)Upgrades.Suit)}", p7, Soft);
            float hy = VH - 28f, hx = X;
            if (wait)   // 연결을 기다리는 동안은 다른 것을 누를 수 없음
            {
                y += 48f;
                T(X, y, "방에 들어가는 중" + new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3), p11, Act);
                T(X, y + 18f, "코드 " + NetSession.Now.Code, p9, Soft);
                EscHint(hx, hy, "그만두기");
                return;
            }
            y += 48f;
            if (ListItem(X, ref y, 0, ref mpSel, "방 만들기", "코드를 받아 동료에게 알려 줌")) MakeRoom();
            y += 8f;
            if (ListItem(X, ref y, 1, ref mpSel, "코드로 참가", "방장이 알려 준 코드를 넣음")) { mpSel = 1; if (mpCode.Length > 0) JoinRoom(); else TypeOn(2); }
            if (mpSel == 1)
            {
                Field(X, y + 6f, 96f, 2, mpCode, "방 코드");
                if (mpCode.Length == 0) { if (WordBtn(X + 108f, y + 6f, "붙여넣기", Act)) PasteCode(); }
                else if (WordBtn(X + 108f, y + 6f, "참가", Act)) JoinRoom();
            }
            y += 34f;
            string note = mpNote.Length > 0 ? mpNote : NetSession.Parting;
            if (note.Length > 0) TWrap(X, y, W, note, p7, Threat);
            else if (!RelayLink.Available) TWrap(X, y, W, RelayLink.Missing, p7, Soft);
            Hint(hx, hy, "Enter", mpSel == 0 ? "방 만들기" : "참가"); hx += HintW("Enter", mpSel == 0 ? "방 만들기" : "참가") + 14f;
            EscHint(hx, hy, "모드 선택");
        }

        private void EscHint(float x, float y, string s)
        {
            Hint(x, y, "Esc", s);
            if (GUI.Button(RU(x - 3f, y - 4f, HintW("Esc", s) + 6f, 18f), GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); MultiBack(); }
        }

        private static string RoomState(NetPlayer p) => p.Away ? "작전 중" : p.Host ? "방장" : p.Ready ? "준비 됨" : "대기 중";
        private static Color RoomCol(NetPlayer p) => p.Away ? Soft : p.Host ? Ivory : p.Ready ? new Color(0.55f, 0.9f, 0.6f) : Soft;
        private static string SuitName(byte s) => s == 1 ? "정비형 슈트" : s == 2 ? "전투형 슈트" : s == 3 ? "기동형 슈트" : "기본 슈트";

        // ── 대기실: 다섯 자리 (넷까지는 넓게 · 다섯이면 같은 높이에 한 줄씩) · 작전 지역 · 출격(방장) / 준비(손님) ──
        private void DrawRoom(NetSession s)
        {
            const float X = 48f, W = 252f;
            bool tall = VH >= 440f;
            float RH = tall ? 46f : 38f, y = Mathf.Round(VH * (tall ? 0.13f : 0.07f));
            T(X, y, "대기실", p14, Ivory);
            string code = s.Code, bad = s.LinkError;
            if (bad != null) { if (RelayLink.Available && WordBtn(X + W, y + 3f, "코드 다시 받기", Act, 2)) s.Relink(RelayLink.Host(Net.MaxPlayers)); }
            else if (!s.LinkReady) T(X + W, y + 5f, "코드를 받는 중" + new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3), p7, Soft, 2);
            else
            {
                float cw = T(X + W, y, code, p14, Act, 2);
                T(X + W - cw - 6f, y + 6f, "방 코드", p7, Soft, 2);
                bool done = Time.unscaledTime - copiedAt < 1.6f;
                if (WordBtn(X + W, y + 20f, done ? "복사됨" : "복사", done ? new Color(0.55f, 0.9f, 0.6f) : Ivory, 2)) { GUIUtility.systemCopyBuffer = code; copiedAt = Time.unscaledTime; }
            }
            float nw = T(X, y + 22f, $"{s.Players.Count} / {Net.MaxPlayers}명" + (s.Together && s.Players.Count > 1 ? $"  ·  적의 양 ×{Crew.AmountOf(s.Players.Count):0.#}" : ""), p7, Soft);   // v198
            bool told = NetSession.Notes.Count > 0 && NetSession.Notes[0].Age < NetSession.NoteLife;
            if (told) T(X + nw + 10f, y + 22f, NetSession.Notes[0].Text, p7, NetSession.Notes[0].Bad ? Threat : Ivory);   // v174
            y += tall ? 44f : 38f;
            Texture suit = TechIcons.Get("SUIT");
            int slots = Mathf.Clamp(s.Players.Count + (s.Host ? 1 : 0), 4, Net.MaxPlayers);   // v199
            bool slim = slots > 4;
            if (slim) RH = Mathf.Floor(RH * 4f / slots);
            for (int i = 0; i < slots; i++, y += RH)
            {
                NetPlayer p = i < s.Players.Count ? s.Players[i] : null;
                BoxU(X - 8f, y, W + 16f, RH - 1f, new Color(Navy.r, Navy.g, Navy.b, 0.55f));
                BoxU(X - 8f, y + RH - 1f, W + 16f, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.16f));
                if (slim)   // 한 줄: 색 · 이름 · 슈트 · 상태
                {
                    float ly = y + Mathf.Floor((RH - 11f) * 0.5f);
                    if (p == null) { T(X + 4f, ly, "빈 자리", p9, new Color(Soft.r, Soft.g, Soft.b, 0.55f)); if (s.Host && WordBtn(X + W, ly, "가상 동료 넣기", Soft, 2)) s.AddTest(); continue; }
                    if (p.Me) BoxU(X - 8f, y, W + 16f, RH - 1f, new Color(Act.r, Act.g, Act.b, 0.09f));
                    BoxU(X - 8f, y, 6f, RH - 1f, p.Color);
                    float nx1 = X + 4f + T(X + 4f, ly, p.Name, p9, Ivory) + 7f;
                    float sx = T(X + W, ly, RoomState(p), p9, RoomCol(p), 2);
                    if (p.Test) { if (WordBtn(X + W - sx - 10f, ly, "빼기", Soft, 2)) { s.RemoveTest(p.Id); return; } }
                    else if (nx1 + WU(p7, SuitName(p.Suit)) < X + W - sx - 6f) T(nx1, ly + 2f, SuitName(p.Suit), p7, Soft);
                    continue;
                }
                float ty = y + Mathf.Floor((RH - 24f) * 0.5f);
                if (p == null)
                {
                    T(X + 40f, ty + 7f, "빈 자리", p9, new Color(Soft.r, Soft.g, Soft.b, 0.55f));
                    if (s.Host && i == s.Players.Count && WordBtn(X + W, ty + 7f, "가상 동료 넣기", Soft, 2)) s.AddTest();
                    continue;
                }
                if (p.Me) BoxU(X - 8f, y, W + 16f, RH - 1f, new Color(Act.r, Act.g, Act.b, 0.09f));
                BoxU(X - 8f, y, 4f, RH - 1f, p.Color);
                float ps = RH - 6f;
                if (suit != null) Pic(RU(X - 2f, y + 2f, ps, ps), suit, 1f);
                T(X + 40f, ty, p.Name, p11, Ivory);
                T(X + 40f, ty + 17f, SuitName(p.Suit) + (p.Me ? "  ·  나" : ""), p7, Soft);
                T(X + W, ty + 1f, RoomState(p), p9, RoomCol(p), 2);
                if (p.Test && WordBtn(X + W, ty + 15f, "빼기", Soft, 2)) { s.RemoveTest(p.Id); return; }
            }
            y += tall ? 16f : 10f;
            // 작전 지역
            T(X, y, "작전 지역", p7, Soft);
            float ny = y + 11f, nx = X;
            if (s.Host)
            {
                if (WordBtn(nx, ny, "<", Act)) MultiStage(-1);
                nx += 14f;
                nx += T(nx, ny, NodeName(s.Stage), p9, Ivory) + 8f;
                if (WordBtn(nx, ny, ">", Act)) MultiStage(1);
            }
            else T(nx, ny, NodeName(s.Stage), p9, Ivory);
            // v182 세계를 함께 / 저마다 따로 (방장이 고름)
            T(X + W, y, "적과 정거장", p7, Soft, 2);
            string tg = s.Together ? "함께" : "저마다 따로";
            if (!s.Host) T(X + W, ny, tg, p9, Ivory, 2);
            else if (WordBtn(X + W, ny, tg, Act, 2)) s.SetTogether(!s.Together);
            // v193 위협 단계 (방장이 끝낸 작전만)
            if (!s.Host ? s.Level > 0 : ThreatLevel.Open(s.Stage) > 0)
            {
                y += tall ? 26f : 24f;
                float tx = X;
                if (s.Host) { if (WordBtn(tx, y, "<", Act)) s.SetLevel(s.Level - 1); tx += 14f; }
                tx += T(tx, y, s.Level > 0 ? $"위협 {s.Level} · {ThreatLevel.Name[s.Level]}" : "위협 단계 없음", p9, Ivory) + 8f;
                if (s.Host && WordBtn(tx, y, ">", Act)) s.SetLevel(s.Level + 1);
                if (s.Level > 0) T(X + W, y + 2f, $"He-3 ×{ThreatLevel.Gain(s.Level):0.#}", p7, Act, 2);
                y += tall ? 24f : 18f;
            }
            else y += tall ? 40f : 30f;
            // 출격 · 준비
            string block = s.LaunchBlock;
            bool ok = s.Host ? block == null : true, ready = s.Me != null && s.Me.Ready;
            string main = s.Host ? "출격" : ready ? "준비 풀기" : "준비";
            Rect br = RU(X - 8f, y, W + 16f, 24f);
            bool hov = ok && br.Contains(Event.current.mousePosition);
            Fill(br, ok ? hov ? new Color(1f, 0.62f, 0.32f) : Act : new Color(0.16f, 0.19f, 0.26f, 0.9f));
            if (hov && Event.current.type == EventType.Repaint) hoverBtn = br;
            T(X + W * 0.5f, y + 5f, main, p11, ok ? InkOn : Soft, 1, false);
            if (GUI.Button(br, GUIContent.none, GUIStyle.none)) MultiEnter();
            y += 30f;
            if (bad != null) y += TWrap(X, y, W, bad, p7, Threat) + 3f;
            else if (s.Host && block != null) y += TWrap(X, y, W, s.LinkReady && s.Players.Count < 2 ? "코드를 동료에게 보내세요" : block, p7, Soft) + 3f;
            if (s.HasMates) TWrap(X, y, W, (s.Together && s.Players.Count > 1 ? $"{s.Players.Count}명 · " + Crew.RoomText(s.Players.Count, Stages.Get(s.Stage)) + " · He-3 함께 씀" : LiveNote(s.Together))   /* v206 인원만큼 넓어진 정거장 */, p7, Soft);
            else if (block == null && s.Host) TWrap(X, y, W, "가상 동료와 시험 출격", p7, Soft);
            float hy = VH - 28f, hx = X;
            Hint(hx, hy, "Enter", main, ok); hx += HintW("Enter", main) + 14f;
            if (s.Host) { Hint(hx, hy, "← →", "작전 지역"); hx += HintW("← →", "작전 지역") + 14f; }
            EscHint(hx, hy, "방 나가기");
        }
    }
}
