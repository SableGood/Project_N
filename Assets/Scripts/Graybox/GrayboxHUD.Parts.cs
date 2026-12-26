using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v187 모함 우주복 탭의 '부품' 쪽: 헬멧 · 배낭 · 장갑 칸마다 그림 여섯 (표준 + 다섯) ──
    //  누르면 바로 끼움 · 마우스를 올리면 그 부품의 좋은 점(상아)과 나쁜 점(빨강) · 아직 없는 것 = 어느 작전에서 얻는지
    public partial class GrayboxHUD
    {
        private int suitPage;            // 우주복 탭: 0 슈트 · 1 부품
        private static readonly List<string> pGood = new List<string>(), pBad = new List<string>();
        private static readonly Color PartBad = new Color(1f, 0.5f, 0.42f);

        private void DrawPartsPage(float x, float w, float y, float maxY, float k)
        {
            // 칸마다 세 개씩 두 줄: 그림 + 이름
            float gap = Mathf.Round(6f * k), secH = (maxY - y) / 3f, info = uS * 4.6f, headH = uS * 1.7f, cw = Mathf.Floor((w - gap * 2f) / 3f);
            float ch = Mathf.Floor(Mathf.Min(cw * 0.52f, (secH - headH - info - gap - 14f * k) * 0.5f)), s = ch - Mathf.Round(8f * k);
            float lw = Mathf.Max(1f, Mathf.Round(Screen.height / 540f));
            for (int sl = 0; sl < 3; sl++)
            {
                var slot = (PartSlot)sl;
                float sy = y + secH * sl;
                int worn = SuitParts.Pick(slot), show = worn;
                Text(new Rect(x, sy, w, headH), SuitParts.SlotName[sl], label, Accent, TextAnchor.MiddleLeft);
                float iy = sy + headH;
                for (int i = 0; i < SuitParts.PerSlot; i++)
                {
                    SuitPart p = SuitParts.At(slot, i);
                    bool has = SuitParts.Has(p), on = worn == i;
                    Rect r = new Rect(x + i % 3 * (cw + gap), iy + i / 3 * (ch + gap), cw, ch);
                    bool hov = r.Contains(Event.current.mousePosition);
                    if (hov) { show = i; if (has && Event.current.type == EventType.Repaint) hoverBtn = r; }
                    Fill(r, on ? OnBg : BtnBg);
                    Texture t = TechIcons.ForPart(slot, i);
                    if (t != null)
                    {
                        Color o = GUI.color;
                        if (!has) GUI.color = new Color(0.24f, 0.27f, 0.33f, 1f);
                        PixelRender.DrawImage(new Rect(r.x + Mathf.Round(4f * k), r.y + Mathf.Round(4f * k), s, s), t);
                        GUI.color = o;
                    }
                    Color tc = !has ? new Color(DimText.r, DimText.g, DimText.b, 0.55f) : on ? Accent : MenuText;
                    string nm = p == null ? "표준" : p.Name;
                    float nx = r.x + s + 10f * k, nw = r.xMax - nx - 4f * k;
                    int sp = TextW(small, nm) > nw ? nm.LastIndexOf(' ') : -1;   // 두 줄로
                    if (sp < 0) Text(new Rect(nx, r.y, nw, r.height), nm, small, tc, TextAnchor.MiddleLeft);
                    else
                    {
                        Text(new Rect(nx, r.center.y - uS * 1.3f, nw, uS * 1.3f), nm.Substring(0, sp), small, tc, TextAnchor.MiddleLeft);
                        Text(new Rect(nx, r.center.y, nw, uS * 1.3f), nm.Substring(sp + 1), small, tc, TextAnchor.MiddleLeft);
                    }
                    Frame(r, on ? Act : new Color(Accent.r, Accent.g, Accent.b, hov ? 0.95f : has ? 0.35f : 0.14f), on ? lw * 2f : lw);
                    if (has && GUI.Button(r, GUIContent.none, GUIStyle.none) && !on) { SuitParts.Equip(slot, i); Sfx.Play("ui.click"); if (slot == PartSlot.Pack) MenuTurn.Reset(); }
                }
                if (new Rect(x, sy, w, secH).Contains(Event.current.mousePosition)) MenuCamera.SuitBack = slot == PartSlot.Pack;   // 배낭을 볼 땐 뒤로 돌림
                // 이름 · 상태 · 좋은 점과 나쁜 점
                SuitPart q = SuitParts.At(slot, show);
                bool own = SuitParts.Has(q);
                Text(new Rect(x, sy, w, headH), q == null ? "표준 부품" : q.Name, label, own ? MenuText : DimText, TextAnchor.MiddleRight);
                float ty = iy + ch * 2f + gap + 5f * k;
                if (q == null) { Text(new Rect(x, ty, w, uS * 1.5f), "아무 효과 없음", small, DimText, TextAnchor.MiddleLeft); continue; }
                SuitParts.Lines(q, pGood, pBad);
                float tx = x;
                void Part(string str, Color c) { float tw = TextW(small, str); if (tx > x && tx + tw > x + w) { tx = x; ty += uS * 1.5f; } Text(new Rect(tx, ty, tw + 4f, uS * 1.5f), str, small, own ? c : new Color(c.r, c.g, c.b, 0.6f), TextAnchor.MiddleLeft); tx += tw + 14f * k; }
                foreach (string g in pGood) Part(g, Good);
                foreach (string b in pBad) Part(b, PartBad);
                if (!own) Text(new Rect(x, ty + uS * 1.5f, w, uS * 1.5f), $"작은 작전 '{q.FromPlace}'을(를) 처음 끝내면 받음", small, UpCol, TextAnchor.MiddleLeft);
            }
        }
    }
}
