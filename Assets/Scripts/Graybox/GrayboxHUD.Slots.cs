using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v191 저장소 = 유저 하나 (사용자 12-26: 저장소를 밖으로) — v200 첫 화면 '게임 시작' → 여기 → 메인 메뉴 · Esc = 첫 화면 (메인 메뉴의 Esc = 여기)
    //  캠페인 · 싱글플레이 · 멀티플레이가 고른 유저의 모함 · 장비 · 별을 같이 씀 · 마지막에 쓴 저장소가 먼저 골라져 있음
    //  왼쪽 글 목록 (메인 메뉴와 같은 말투 · 고른 줄 = 도는 정팔면체) · 뒤 = 모함 EXODUS 겉모습 (MenuCamera Slots)
    //  지우기는 두 번 눌러야 함 (되돌릴 수 없음) · 이름은 빈 저장소를 고를 때와 '이름 바꾸기'에서
    public partial class GrayboxHUD
    {
        private int slotSel;
        private int eraseSlot = -1, nameSlot = -1;   // nameSlot = 이름을 적는 중인 저장소
        private string slotName = "", slotNote = "";
        private float eraseUntil;
        private readonly Save.Info[] slotInfo = new Save.Info[Save.Count];
        private float slotRead = -9f;

        private void ResetSlots() { slotSel = Save.Last; eraseSlot = nameSlot = -1; slotNote = ""; slotRead = -9f; }
        private void OpenSlots() { ResetSlots(); GameFlow.Show(FlowScreen.Slots); }

        private void SlotKeys2()
        {
            if (Typing) { TypeKeys(); return; }
            int d = (GB.Pressed(Key.DownArrow) || GB.Pressed(Key.S) ? 1 : 0) - (GB.Pressed(Key.UpArrow) || GB.Pressed(Key.W) ? 1 : 0);
            if (d != 0) { slotSel = Mathf.Clamp(slotSel + d, 0, Save.Count - 1); eraseSlot = -1; slotNote = ""; Sfx.Play("ui.hover"); }
            if (GB.Pressed(Key.Delete)) TryErase(slotSel);
            if (GB.Pressed(Key.F2)) NameOn(slotSel);
        }

        // Enter · 누르기: 쓰던 유저 = 메인 메뉴로 · 빈 자리 = 이름부터
        private void SlotEnter(int i)
        {
            if (GameFlow.Busy) return;
            if (nameSlot >= 0) { NameDone(); return; }
            ReadSlots();
            Save.Info s = slotInfo[i];
            slotNote = "";
            if (s.State == VaultState.Empty) { NameOn(i); return; }
            string why = Save.Why(s.State) ?? Save.Use(i);
            if (why != null) { slotNote = why; slotRead = -9f; Sfx.Play("ui.deny"); return; }
            Sfx.Play("ui.click");
            GameFlow.Show(FlowScreen.Title);
        }
        private void NameOn(int i)
        {
            Save.Info s = slotInfo[i];
            if (Save.Why(s.State) != null) { slotNote = Save.Why(s.State); Sfx.Play("ui.deny"); return; }
            nameSlot = slotSel = i;
            slotName = s.Used ? s.Name : "";
            eraseSlot = -1;
            slotNote = "";
            Sfx.Play("ui.select");
            TypeOn(3);
        }
        private void NameOff() { TypeOff(); nameSlot = -1; }
        private void NameDone()
        {
            int i = nameSlot;
            Settle();   // v232 조합 중이던 마지막 글자까지
            bool fresh = slotInfo[i].State == VaultState.Empty;
            NameOff();
            slotNote = (fresh ? Save.Create(i, slotName) : Save.Rename(i, slotName)) ?? "";
            slotRead = -9f;
            Sfx.Play(slotNote.Length > 0 ? "ui.deny" : "ui.click");
            if (fresh && slotNote.Length == 0) GameFlow.Show(FlowScreen.Title);
        }
        // Esc: 이름 적기 → 그만 · 아니면 첫 화면으로
        private void SlotBack()
        {
            if (nameSlot >= 0) { NameOff(); return; }
            GameFlow.Show(FlowScreen.Start);
        }

        private void TryErase(int i)
        {
            if (!slotInfo[i].Used || nameSlot >= 0) return;
            if (slotInfo[i].State == VaultState.Busy) { slotNote = Save.Why(VaultState.Busy); Sfx.Play("ui.deny"); return; }
            if (eraseSlot == i && Time.unscaledTime < eraseUntil)
            {
                slotNote = Save.Erase(i) ? "" : "지우지 못함 · 다른 창에서 쓰는 중";
                eraseSlot = -1;
                slotRead = -9f;
                Sfx.Play("st.dismantle");
                return;
            }
            eraseSlot = i;
            eraseUntil = Time.unscaledTime + 3f;
            Sfx.Play("ui.click");
        }

        private static string PlayTime(int sec) => sec >= 3600 ? $"{sec / 3600}시간 {sec / 60 % 60}분" : $"{sec / 60}분";

        private void ReadSlots()   // 1초마다
        {
            if (Time.unscaledTime - slotRead <= 1f) return;
            slotRead = Time.unscaledTime;
            for (int i = 0; i < Save.Count; i++) slotInfo[i] = Save.Read(i);
        }

        private void DrawSlots(float k)
        {
            ReadSlots();
            ScrimLeft(0.9f);
            const float X = 48f, W = 252f;
            bool tall = VH >= 440f;
            float RH = tall ? 80f : 68f, y = Mathf.Round(VH * (tall ? 0.15f : 0.08f));
            T(X, y, "저장소", p14, Ivory);
            T(X, y + 22f, "캠페인 · 싱글 · 멀티가 여기서 고른 유저로 이어집니다", p7, Soft);
            y += tall ? 52f : 42f;
            Vector2 mp = Event.current.mousePosition;
            bool naming = nameSlot >= 0;
            for (int i = 0; i < Save.Count; i++)
            {
                Save.Info s = slotInfo[i];
                Rect r = RU(X - 8f, y, W + 16f, RH);
                bool hov = r.Contains(mp) && !naming;
                if (hov && slotSel != i) { slotSel = i; eraseSlot = -1; slotNote = ""; Sfx.Play("ui.hover"); }
                bool sel = slotSel == i;
                if (hov && Event.current.type == EventType.Repaint) hoverBtn = r;
                if (sel)
                {
                    BoxU(X - 8f, y, W + 16f, RH - 1f, new Color(Act.r, Act.g, Act.b, 0.13f));
                    float gy = y + 15f;
                    BoxU(0f, gy, 20f, 1f, Act);
                    Gem(29f, gy, Act);
                }
                BoxU(X - 8f, y + RH - 1f, W + 16f, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.18f));
                bool armed = eraseSlot == i && Time.unscaledTime < eraseUntil;
                Color main = sel ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.75f);
                float ty = y + 8f, by = y + RH - 14f;
                string bad = Save.Why(s.State);
                Rect btn = default;   // 줄 안의 글 단추 (줄 전체 누르기와 겹치지 않게)
                if (nameSlot == i)
                {
                    T(X, ty, s.Used ? "이름 바꾸기" : $"저장소 {i + 1} · 새 유저", p7, Soft);
                    Field(X, ty + 15f, 160f, 3, slotName, "이름 (비우면 소유주)");
                    if (WordBtn(X + W, ty + 15f, s.Used ? "바꾸기" : "시작", Act, 2)) { NameDone(); return; }
                }
                else if (!s.Used)
                {
                    T(X, ty, "빈 저장소", p11, new Color(main.r, main.g, main.b, main.a * 0.75f));
                    T(X, ty + 19f, $"저장소 {i + 1}", p7, Soft);
                    if (sel) T(X + W, ty + 1f, "새로 시작", p9, Act, 2);
                }
                else if (bad != null)
                {
                    T(X, ty, s.Name.Length > 0 ? s.Name : $"저장소 {i + 1}", p11, main);
                    TWrap(X, ty + 19f, W, bad, p7, Threat);
                }
                else
                {
                    T(X, ty, s.Name, p11, main);
                    float hw = Num(X + W, ty + 13f, s.He3.ToString("N0"), false, main, 2);
                    T(X + W - hw - 5f, ty + 3f, "모함 He-3", p7, Soft, 2);
                    T(X, ty + 19f, $"저장소 {i + 1}  ·  별 {s.Stars}/{NodeStars.Max}" + (tall ? $"  ·  모듈 {Mathf.Min(s.Modules, GalleryTypes.Length)}/{GalleryTypes.Length}" : ""), p7, main);
                    T(X, ty + 31f, $"싱글 {s.Runs - s.Team}회  ·  멀티 {s.Team}회  ·  캠페인 준비 중", p7, Soft);
                    if (tall && !sel) T(X, ty + 43f, (s.Runs > 0 && s.Node != "" ? "최근 " + NodeName(s.Node) + "  ·  " : "") + $"플레이 {PlayTime(s.Sec)}", p7, Soft);
                    else if (!sel) T(X, ty + 43f, $"플레이 {PlayTime(s.Sec)}", p7, Soft);
                }
                if (sel && s.Used && !naming && s.State != VaultState.Busy)   // 이름 바꾸기 · 지우기 (아래 줄)
                {
                    string et = armed ? "한 번 더 누르면 지워짐 · 되돌릴 수 없음" : "지우기";
                    float ew = WU(p7, et), nw = armed || bad != null ? 0f : WU(p7, "이름 바꾸기");
                    btn = RU(X + W - ew - 4f, by - 3f, ew + 8f, 14f);
                    Rect nb = nw > 0f ? RU(X - 4f, by - 3f, nw + 8f, 14f) : default;
                    bool eh = btn.Contains(mp), nh = nw > 0f && nb.Contains(mp);
                    if ((eh || nh) && Event.current.type == EventType.Repaint) hoverBtn = eh ? btn : nb;
                    T(X + W, by, et, p7, armed ? Threat : eh ? Ivory : Soft, 2);
                    if (nw > 0f) T(X, by, "이름 바꾸기", p7, nh ? Ivory : Soft);
                    if (GUI.Button(btn, GUIContent.none, GUIStyle.none)) TryErase(i);
                    if (nw > 0f && GUI.Button(nb, GUIContent.none, GUIStyle.none)) NameOn(i);
                    if (nh) btn = nb;
                }
                if (!naming && !btn.Contains(mp) && GUI.Button(r, GUIContent.none, GUIStyle.none)) SlotEnter(i);
                y += RH;
            }
            string note = slotNote.Length > 0 ? slotNote : Save.Notice ?? (SaveVault.LastError != null ? "저장하지 못함 · " + SaveVault.LastError : "");
            if (note.Length > 0) TWrap(X, y + 7f, W, note, p7, Threat);
            float hy = VH - 28f, hx = X;
            string go = naming ? slotInfo[nameSlot].Used ? "바꾸기" : "시작" : slotInfo[slotSel].State == VaultState.Empty ? "새로 시작" : "고르기";
            Hint(hx, hy, "Enter", go); hx += HintW("Enter", go) + 14f;
            if (!naming && slotInfo[slotSel].Used) { Hint(hx, hy, "F2", "이름"); hx += HintW("F2", "이름") + 14f; Hint(hx, hy, "Del", "지우기"); hx += HintW("Del", "지우기") + 14f; }
            string back = naming ? "그만" : "처음 화면";
            Hint(hx, hy, "Esc", back);
            if (GUI.Button(RU(hx - 3f, hy - 4f, HintW("Esc", back) + 6f, 18f), GUIContent.none, GUIStyle.none)) { Sfx.Play("ui.click"); SlotBack(); }
        }

        // ── 모함 탭: 겉모습을 돌려 보고, 모함 He-3로 모함을 강화 (모든 작전에 적용) ──
        private void DrawHullTab(Rect r, float k)
        {
            Rect note = ShipPanel(r, k, "모함 " + Mothership.ShipName, "정거장을 싣고 다니는 모함", out float x, out float w, out float y, hullPage == 1 ? "작전이 끝날 때마다 셈 · 받은 도장은 우주복 탭에서 입음" : "산 강화는 이 저장소에 남아 모든 작전에 적용됨");
            float u = uL;
            if (PageTabs(x, w, ref y, k, ref hullPage, "기록 · 강화", "업적") && hullPage == 1 && Feats.Check().Count > 0) Sfx.Play("st.upgrade");   // v194 예전 기록으로 이미 이룬 것
            if (hullPage == 1) { DrawFeatsPage(x, w, y, note.y - 14f * k, k); return; }
            Save.Info s = Save.Read(Save.Slot);
            // 기록 네 칸
            string[] nm = { "출격", "성공", "모듈 해금", "플레이" }, vl = { s.Runs.ToString(), s.Wins.ToString(), $"{Mathf.Min(s.Modules, GalleryTypes.Length)}/{GalleryTypes.Length}", PlayTime(s.Sec) };
            float cw = w / 4f;
            for (int i = 0; i < 4; i++)
            {
                Text(new Rect(x + i * cw, y, cw, uS * 1.4f), nm[i], small, DimText, TextAnchor.MiddleLeft);
                Text(new Rect(x + i * cw, y + uS * 1.4f, cw, uL * 1.5f), vl[i], label, MenuText, TextAnchor.MiddleLeft);
            }
            y += uS * 1.4f + uL * 1.5f + 8f * k;
            Fill(new Rect(x, y, w, 1f), new Color(1f, 1f, 1f, 0.12f));
            y += 10f * k;
            Text(new Rect(x, y, w, uS * 1.5f), "모함 강화", small, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, w, uS * 1.5f), $"모함 He-3 {GameFlow.Bank:N0}", small, DimText, TextAnchor.MiddleRight);
            y += uS * 1.5f + 6f * k;
            float bw = u * 5.4f, rh = uL * 1.6f + uS * 3f + 14f * k;
            foreach (ShipUp up in ShipUps.All)
            {
                if (y + rh > note.y - 6f * k) break;
                int lv = ShipUps.Lv(up.Code);
                bool max = lv >= up.Max;
                Fill(new Rect(x, y, w, rh), new Color(0f, 0f, 0f, 0.22f));
                float tx = x + u * 0.5f, tw = w - bw - u * 1.2f, ty = y + 5f * k;
                Text(new Rect(tx, ty, tw, uL * 1.6f), up.Name, label, MenuText, TextAnchor.MiddleLeft);
                float pw = Mathf.Round(u * 0.55f), ph = Mathf.Max(2f, Mathf.Round(6f * k)), px = tx + TextW(label, up.Name) + 12f * k;
                for (int i = 0; i < up.Max; i++) Fill(new Rect(px + i * (pw + 3f * k), ty + uL * 0.8f - ph * 0.5f, pw, ph), i < lv ? Act : new Color(1f, 1f, 1f, 0.18f));
                ty += uL * 1.6f;
                Text(new Rect(tx, ty, tw, uS * 1.45f), up.Desc, small, DimText, TextAnchor.MiddleLeft);
                ty += uS * 1.45f;
                string now = lv > 0 ? up.Effect[lv - 1] : "아직 없음";
                Text(new Rect(tx, ty, tw, uS * 1.45f), max ? up.Effect[up.Max - 1] + " (최고)" : $"{now}  →  {up.Effect[lv]}", small, max ? Good : Accent, TextAnchor.MiddleLeft);
                string why = ShipUps.Block(up);
                if (Btn(new Rect(x + w - bw - u * 0.4f, y + rh * 0.24f, bw, rh * 0.52f), max ? "최고" : $"He-3 {up.Cost[lv]:N0}", why == null, out _, TextAnchor.MiddleCenter, false)) ShipUps.Buy(up);
                y += rh + 6f * k;
            }
        }
    }
}
