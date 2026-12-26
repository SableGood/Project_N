using UnityEngine;

namespace ProjectN
{
    // v057 OR-10N 교신 창 (스타크래프트 2 초상화 연출) → v134 다시: [움직이는 초상화] + 한 문장 크게
    //  - 급한 말(Comms)이 없으면 '지금 할 일' 하나 (Advisor) + G 버튼 → 그 자리를 고름 · 둘 다 없으면 창이 닫힘
    //  - 습격 예고는 위 가운데 카드로 옮김 (예전엔 창 머리에도 같은 글) · 종류 딱지·파형·대기 수는 뺌
    //  - 자리: 탑승 = 가운데 모듈 정보 위 (v138) · OR-10N 창이 열리면 왼쪽 실루엣 위 · 그 밖 = 레이더 아래
    public partial class GrayboxHUD
    {
        private CommsPortrait portrait;
        private float commsSwitch = -99f, commsOpenAt = -99f, commsCloseAt = -99f;
        private bool commsOpen;
        private static Color CommsInfo => Ivory;

        private static Color CommsColor(CommsKind k) => k == CommsKind.Alert ? Threat : k == CommsKind.Warn ? ChunkCol : CommsInfo;

        private string commsText;
        private Rect commsGo;

        private void DrawComms(float k)
        {
            float now = Time.unscaledTime;
            Comms.Msg m = Comms.Current;
            Advisor.Advice adv = m == null && cmdPage != 2 && (orbit.Boarded || Advisor.Now != null && Advisor.Now.Urgent) ? Advisor.Now : null;
            bool open = m != null || adv != null;
            if (open && !commsOpen) { commsOpen = true; commsOpenAt = now; }
            if (!open && commsOpen) { commsOpen = false; commsCloseAt = now; }
            string body = m != null ? m.Text : adv != null ? adv.Text : commsText;
            if (open && body != commsText) { commsText = body; commsSwitch = now; }
            float shut = commsOpen ? 0f : Mathf.Clamp01((now - commsCloseAt) / 0.25f);
            CommsKind kind = m != null ? m.Kind : adv != null && adv.Urgent ? CommsKind.Alert : CommsKind.Info;
            float typed = Mathf.Clamp01((now - commsSwitch) * Comms.CharsPerSec / Mathf.Max(1, body != null ? body.Length : 1));
            if (portrait != null)
            {
                portrait.Active = shut < 1f;
                portrait.Kind = kind;
                portrait.Talking = open && typed < 1f;
            }
            if (shut >= 1f || string.IsNullOrEmpty(body)) return;

            // v138 상자 없이: 작은 초상화 + 한 문장 + 'G 어디 보기'
            float PS = PicU > 60f ? 44f : 36f;
            float a = 1f - shut;
            bool board = orbit.Boarded, go = adv != null && adv.Slot != null && board, page = board && cmdPage == 2;
            float x = page ? 10f : board ? MidX : 6f + 10f * VisorInset, tx = x + PS + 8f, tw = page ? 118f : board ? Mathf.Min(260f, VW - tx - 20f) : 210f;
            GUIStyle st = page || body.Length > 44 ? w7 : w9;
            body = Words(body, st == w7 ? p7 : p9, tw);   // v200
            float th = st.CalcHeight(new GUIContent(body), tw * P) / P, h = Mathf.Max(PS, th + (go ? 14f : 0f));
            float y = page ? Mathf.Floor(jobTop / P) - h - 6f : board ? VH - (MidOpen ? InfoU + 8f : 14f) - h : 6f + 8f * VisorInset + RingN + 24f + TeamRows;   // v163 레이더 밑 한 줄(OR-10N 담당) 아래
            if (!board && TestOpen && testRect.height > 0f) y = Mathf.Max(y, Mathf.Ceil(testRect.yMax / P) + 4f);
            y = Mathf.Round(y);
            Color kc = CommsColor(kind);
            DrawPortraitBox(RU(x, y, PS, PS), kind, kc, a, k, now);
            float ty = y + Mathf.Max(0f, Mathf.Floor((PS - th - (go ? 14f : 0f)) * 0.5f));
            string shown = body.Substring(0, Mathf.Clamp(Mathf.CeilToInt(typed * body.Length), 0, body.Length));
            TWrap(tx, ty, tw, shown, st, kind == CommsKind.Alert ? new Color(Threat.r, Threat.g, Threat.b, a) : new Color(Ivory.r, Ivory.g, Ivory.b, a));
            if (!go) return;
            float gy = ty + Mathf.Ceil(th) + 3f, gw = WU(p9, "G") + 4f + WU(p9, adv.Go);
            commsGo = RU(tx - 4f, gy - 1f, gw + 8f, 13f);
            uiRects.Add(commsGo);
            bool hov = commsGo.Contains(Event.current.mousePosition);
            if (hov) { Fill(commsGo, Act); if (Event.current.type == EventType.Repaint) hoverBtn = commsGo; }
            T(tx, gy, "G", p9, hov ? InkOn : Act, 0, !hov);
            T(tx + WU(p9, "G") + 4f, gy, adv.Go, p9, hov ? InkOn : Ivory, 0, !hov);
            if (GUI.Button(commsGo, GUIContent.none, GUIStyle.none)) AdviceGo();
        }

        // G · 버튼: 말한 자리를 고름 (사령부 하위 창이 열려 있으면 닫힘)
        private void AdviceGo()
        {
            ModuleSlot s = Advisor.Go();
            if (s == null) return;
            cmdPage = 0;
            player.Selected = s;
            Sfx.Play("ui.click");
        }

        // 세상에서 그 자리를 상아 꺾쇠로 짚어 줌
        private void DrawAdviceMark(float k)
        {
            Advisor.Advice adv = Comms.Current == null && cmdPage != 2 ? Advisor.Now : null;
            if (adv == null || adv.Slot == null || adv.Slot == player.Selected || !SlotRect(adv.Slot, out Rect r)) return;
            float g = (3f + Mathf.Round(2f * Mathf.Sin(Time.unscaledTime * 5f))) * P;
            Rect q = new Rect(r.x - g, r.y - g, r.width + g * 2f, r.height + g * 2f);
            Corners(q, adv.Urgent ? Threat : Ivory, P, Mathf.Max(3f * P, Mathf.Min(q.width, q.height) * 0.25f));
        }

        private static float Smooth01(float x) => x * x * (3f - 2f * x);

        // 초상화: 3D 그림 (없으면 도트 눈) · 열릴 때·말이 바뀔 때만 잡음 0.3초 · 상자·주사선 없음 (v138)
        private void DrawPortraitBox(Rect pr, CommsKind kind, Color kc, float a, float k, float now)
        {
            if (portrait != null && portrait.Ready && portrait.Texture != null)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                PixelRender.DrawImage(pr, portrait.Texture);   // v089 PS1 색감
                GUI.color = old;
            }
            else
            {
                float c = Mathf.Round(pr.width * 0.18f);
                Fill(new Rect(pr.center.x - c * 1.5f, pr.center.y - c * 1.2f, c * 3f, c * 2.4f), new Color(0.18f, 0.2f, 0.22f, a));
                bool blink = Comms.Talking && Mathf.Repeat(now, 0.22f) < 0.07f;
                Fill(new Rect(pr.center.x - c * 0.5f, pr.center.y - c * 0.5f, c, c), blink ? new Color(0.1f, 0.1f, 0.1f, a) : new Color(kc.r, kc.g, kc.b, a));
            }
            float noise = 1f - Mathf.Clamp01((now - Mathf.Max(commsOpenAt, commsSwitch)) / 0.3f);
            if (noise <= 0f) return;
            float cell = P;
            Random.State st = Random.state;
            Random.InitState(Mathf.FloorToInt(now * 15f));
            int cnt = Mathf.RoundToInt(150 * noise);
            for (int i = 0; i < cnt; i++)
            {
                float x = pr.x + Mathf.Floor(Random.value * (pr.width / cell)) * cell, y = pr.y + Mathf.Floor(Random.value * (pr.height / cell)) * cell;
                float g = Random.value;
                Fill(new Rect(x, y, cell, cell), new Color(g, g, g, 0.8f * noise * a));
            }
            Random.state = st;
        }
    }
}
