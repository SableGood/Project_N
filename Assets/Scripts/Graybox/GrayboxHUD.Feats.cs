using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v193 작전 창의 위협 단계 고르기 · v194 모함 탭의 업적 쪽 · v195 우주복 탭의 도장 쪽
    public partial class GrayboxHUD
    {
        // ── 위협 단계 (작전 창 · 이미 끝낸 작전에만) → 칸 여섯 + 지금 더해진 규칙 ──
        private static string ThreatText(int lv) => lv <= 0 ? "추가 규칙 없음" :
            lv == 1 ? ThreatLevel.Rule[1] : ThreatLevel.Rule[lv] + " · 앞 규칙도 함께";

        private void ThreatRow(Rect r, string id, float lw, float gap, float k)
        {
            int open = ThreatLevel.Open(id), sel = ThreatLevel.Want(id), best = ThreatLevel.Best(id), show = sel;
            Text(new Rect(r.x, r.y, lw, r.height), "위협 단계", lab, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft);
            float s = Mathf.Min(r.height, 34f * k), g = 5f * k, x = r.x + lw, y = r.y + (r.height - s) * 0.5f;
            for (int i = 0; i <= ThreatLevel.Max; i++, x += s + g)
            {
                Rect b = new Rect(x, y, s, s);
                bool can = i <= open, hov = b.Contains(Event.current.mousePosition);
                if (hov) show = i;
                if (Btn(b, i == 0 ? "-" : i.ToString(), can, out _, TextAnchor.MiddleCenter, sel == i)) ThreatLevel.Pick(id, i);
                if (i > 0 && i <= best) Fill(new Rect(b.x + 3f * k, b.yMax - 4f * k, b.width - 6f * k, Mathf.Max(1f, 2f * k)), Act);   // 끝낸 단계
            }
            x += gap * 0.6f;
            float w = r.xMax - x, h = r.height * 0.5f;
            string head = ThreatLevel.Name[show] + (show > open ? " · 앞 단계를 끝내면 열림" : show > 0 ? $" · 모함으로 가져가는 He-3 ×{ThreatLevel.Gain(show):0.#}" : "");
            FitLeft(new Rect(x, r.y, w, h), head, lab, show > open ? new Color(1f, 1f, 1f, 0.5f) : show > 0 ? Accent : Color.white);
            FitLeft(new Rect(x, r.y + h, w, h), ThreatText(show), lab, new Color(1f, 1f, 1f, 0.62f));
        }

        // ── 두세 쪽 고르는 줄 (모함 · 우주복 창 위) → 다음 y ──
        private bool PageTabs(float x, float w, ref float y, float k, ref int page, params string[] names)
        {
            float g = 6f * k, hw = Mathf.Floor((w - g * (names.Length - 1)) / names.Length), th = uL * 1.7f;
            int was = page;
            for (int i = 0; i < names.Length; i++) if (Btn(new Rect(x + i * (hw + g), y, hw, th), names[i], true, out _, TextAnchor.MiddleCenter, page == i)) page = i;
            y += th + 10f * k;
            return page != was;
        }

        // ── 업적 ── 두 줄로 나란히: 이름 · 할 일 · 진행 막대 · 보상 (이룬 것은 주황 줄)
        private int hullPage;
        private Vector2 featScroll;
        private void DrawFeatsPage(float x, float w, float y, float maxY, float k)
        {
            Text(new Rect(x, y, w, uS * 1.5f), "업적", small, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, w, uS * 1.5f), $"{Feats.DoneCount} / {Feats.All.Length}", small, DimText, TextAnchor.MiddleRight);
            y += uS * 1.5f + 6f * k;
            float g = 5f * k, rh = uS * 3.9f;
            int rows = Feats.All.Length, fit = Mathf.Max(1, Mathf.FloorToInt((maxY - y + g) / (rh + g)));
            // 다 안 들어가면 쪽으로 넘김 (이루지 못한 것 먼저)
            var list = new List<Feat>(Feats.All);
            list.Sort((a, b) => Feats.Done(a) != Feats.Done(b) ? Feats.Done(a) ? 1 : -1 : System.Array.IndexOf(Feats.All, a) - System.Array.IndexOf(Feats.All, b));
            int pages = Mathf.CeilToInt(rows / (float)fit);
            if (pages > 1)
            {
                fit = Mathf.Max(1, Mathf.FloorToInt((maxY - uL * 1.9f - y + g) / (rh + g)));
                pages = Mathf.CeilToInt(rows / (float)fit);
            }
            int page = Mathf.Clamp(Mathf.RoundToInt(featScroll.x), 0, pages - 1);
            for (int i = page * fit; i < rows && i < (page + 1) * fit; i++, y += rh + g)
            {
                Feat f = list[i];
                bool done = Feats.Done(f);
                int have = Mathf.Min(f.Have(), f.Need);
                Rect r = new Rect(x, y, w, rh);
                Fill(r, new Color(0f, 0f, 0f, 0.22f));
                if (done) Fill(new Rect(x, y, Mathf.Max(2f, 3f * k), rh), Act);
                float tx = x + uL * 0.6f, tw = w - uL * 1.2f;
                Text(new Rect(tx, y + 3f * k, tw, uS * 1.6f), f.Name, label, done ? MenuText : new Color(MenuText.r, MenuText.g, MenuText.b, 0.85f), TextAnchor.MiddleLeft);
                Text(new Rect(tx, y + 3f * k, tw, uS * 1.6f), Feats.Reward(f), small, done ? Accent : DimText, TextAnchor.MiddleRight);
                Text(new Rect(tx, y + uS * 1.7f, tw, uS * 1.4f), f.Desc, small, DimText, TextAnchor.MiddleLeft);
                string pr = done ? "달성" : f.Clock ? $"{Clock(have)} / {Clock(f.Need)}" : f.Need > 1 ? $"{have:N0} / {f.Need:N0}" : "";
                Text(new Rect(tx, y + uS * 1.7f, tw, uS * 1.4f), pr, small, done ? Accent : DimText, TextAnchor.MiddleRight);
                float bh = Mathf.Max(2f, Mathf.Round(3f * k)), by = y + rh - bh - 5f * k;
                Fill(new Rect(tx, by, tw, bh), new Color(1f, 1f, 1f, 0.12f));
                Fill(new Rect(tx, by, tw * Mathf.Clamp01(have / (float)f.Need), bh), done ? Act : new Color(Ivory.r, Ivory.g, Ivory.b, 0.55f));
            }
            if (pages > 1)
            {
                float bw = uL * 3f, by = maxY - uL * 1.6f;
                if (Btn(new Rect(x, by, bw, uL * 1.6f), "이전", page > 0, out _, TextAnchor.MiddleCenter)) featScroll.x = page - 1;
                if (Btn(new Rect(x + w - bw, by, bw, uL * 1.6f), "다음", page < pages - 1, out _, TextAnchor.MiddleCenter)) featScroll.x = page + 1;
                Text(new Rect(x, by, w, uL * 1.6f), $"{page + 1} / {pages}", small, DimText, TextAnchor.MiddleCenter);
            }
        }

        // ── 도장 ── 색 조각(장갑판 · 천 · 띠 · 포인트) + 이름 · 올리면 정비창 우주복에 미리 입혀 봄
        private void DrawPaintPage(float x, float w, float y, float maxY, float k)
        {
            int worn = Paints.Worn, n = Paints.All.Length, cols = 2, rows = (n + cols - 1) / cols;
            float g = 6f * k, cw = Mathf.Floor((w - g) / cols), ch = Mathf.Floor(Mathf.Min(uL * 3f, (maxY - uS * 3.4f - y - g * (rows - 1)) / rows)), lw = Mathf.Max(1f, Mathf.Round(Screen.height / 540f));
            int show = worn;
            for (int i = 0; i < n; i++)
            {
                PaintDef p = Paints.All[i];
                Rect r = new Rect(x + i % cols * (cw + g), y + i / cols * (ch + g), cw, ch);
                bool has = Paints.Has(i), on = worn == i, hov = r.Contains(Event.current.mousePosition);
                if (hov) { show = i; MenuCamera.PaintPeek = i; if (has && Event.current.type == EventType.Repaint) hoverBtn = r; }
                Fill(r, on ? OnBg : BtnBg);
                float s = ch - 10f * k, sx = r.x + 5f * k, sy = r.y + 5f * k, a = has ? 1f : 0.35f;
                Color q(Color c) => new Color(c.r * 0.93f, c.g * 0.93f, c.b * 0.93f, a);
                bool plain = i == 0;
                Fill(new Rect(sx, sy, s, s * 0.45f), q(plain ? Color.white : p.Shell));
                Fill(new Rect(sx, sy + s * 0.45f, s, s * 0.4f), q(plain ? new Color(0.9f, 0.9f, 0.88f) : p.Cloth));
                Fill(new Rect(sx, sy + s * 0.85f, s * 0.6f, s * 0.15f), q(plain ? new Color(0.7f, 0.71f, 0.74f) : p.Band));
                Fill(new Rect(sx + s * 0.6f, sy + s * 0.85f, s * 0.4f, s * 0.15f), q(plain ? new Color(0.93f, 0.47f, 0.13f) : p.Point));
                Text(new Rect(sx + s + 9f * k, r.y, r.xMax - sx - s - 12f * k, ch), p.Name, small, !has ? new Color(DimText.r, DimText.g, DimText.b, 0.6f) : on ? Accent : MenuText, TextAnchor.MiddleLeft);
                Frame(r, on ? Act : new Color(Accent.r, Accent.g, Accent.b, hov ? 0.95f : has ? 0.35f : 0.14f), on ? lw * 2f : lw);
                if (has && GUI.Button(r, GUIContent.none, GUIStyle.none) && !on) { Paints.Wear(i); Sfx.Play("ui.click"); }
            }
            float ty = y + rows * (ch + g) + 4f * k;
            Feat f = Feats.OfPaint(show);
            Text(new Rect(x, ty, w, uS * 1.6f), Paints.All[show].Name, label, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(x, ty, w, uS * 1.6f), show == worn ? "입는 중" : Paints.Has(show) ? "눌러서 입기" : "아직 없음", small, show == worn ? Accent : DimText, TextAnchor.MiddleRight);
            Text(new Rect(x, ty + uS * 1.6f, w, uS * 1.5f), f == null ? "처음부터 있는 색" : $"업적 '{f.Name}' · {f.Desc}", small, f == null || Feats.Done(f) ? DimText : UpCol, TextAnchor.MiddleLeft);
        }
    }
}
