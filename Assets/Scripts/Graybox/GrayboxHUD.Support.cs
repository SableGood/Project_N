using UnityEngine;

namespace ProjectN
{
    // v147 모함 지원 표시: 오른쪽 위 자원 아래 한 줄 (H 모함 지원 · 남은 초) · H를 누르면 그 아래 목록 · 포격 지점 표시
    public partial class GrayboxHUD
    {
        // 자원 표시(resRect) 바로 아래 · 끝나면 resRect를 늘려 짧은 기록이 그 아래로 밀림
        private void DrawSupport()
        {
            Support s = Support.Now;
            if (s == null || Stages.Now.No(Ban.Support) || station.Dead || GameFlow.TestCraft != null || spawner != null && spawner.StageCleared && !spawner.Infinite) return;
            float x1 = Mathf.Floor(resRect.xMax / P), y0 = Mathf.Floor(resRect.y / P), y = Mathf.Ceil(resRect.yMax / P) + 4f;
            bool ready = s.AnyReady;
            string t = s.Busy >= 0 ? Support.Name[s.Busy] + " 진행 중" : ready ? "모함 지원" : $"모함 지원 {Mathf.CeilToInt(s.Soonest)}초";
            float w = HintW("H", t);
            Hint(x1 - w, y, "H", t, ready || Support.Open);
            y += 14f;
            if (Support.Open)
            {
                const float RH = 27f, W = 196f;
                float x = x1 - W, h = 6f + RH * Support.Count;
                Rect box = RU(x, y, W, h);
                Fill(box, new Color(Navy.r, Navy.g, Navy.b, 0.92f));
                uiRects.Add(box);
                for (int i = 0; i < Support.Count; i++)
                {
                    float ry = y + 4f + i * RH;
                    string why = s.Block(i);
                    bool ok = why == null;
                    Rect row = RU(x + 4f, ry, W - 8f, RH - 2f);
                    bool hov = orbit.Boarded && ok && row.Contains(Event.current.mousePosition);
                    Fill(row, hov ? new Color(Act.r, Act.g, Act.b, 0.2f) : new Color(0.075f, 0.1f, 0.165f, 1f));
                    if (hov && Event.current.type == EventType.Repaint) hoverBtn = row;
                    KeyCap(x + 7f, ry + 3f, (i + 1).ToString(), ok);
                    float sw = T(x + W - 8f, ry + 4f, ok ? "준비" : why, p7, ok ? Act : Soft, 2);
                    TFit(x + 22f, ry + 3f, W - 38f - sw, Support.Name[i], p9, ok ? Ivory : Soft);
                    string d = i == Support.Strike ? (ok ? s.TargetLine() : "모인 적에게 함포 5발") : $"He-3 +{Support.DropHe3} · 수리 {Support.DropRepair * 100f:0}% · 탄약 · 소모품";
                    TFit(x + 22f, ry + 15f, W - 32f, d, p7, Soft);
                    if (orbit.Boarded && GUI.Button(row, GUIContent.none, GUIStyle.none)) s.Call(i);
                }
                y += h + 3f;
            }
            resRect = RU(resRect.x / P, y0, x1 - resRect.x / P, y - y0);
        }

        // v148 모함을 지키는 작전: 위 가운데 한 줄 — 선체 · 도약 준비 → 끝 y
        private float DrawEscort(float y)
        {
            EscortShip e = EscortShip.Now;
            if (e == null || !e.Arrived || station.Dead) return y;
            const float BW0 = 86f;
            float cx = Mathf.Floor(VW * 0.5f);
            bool bad = e.Hp01 < 0.35f, hit = Time.time - e.LastHit < 0.25f;
            Color hc = hit ? Color.white : bad ? Threat : Ivory;
            string hp = $"{e.Hp01 * 100f:0}%", jp = e.Jump >= 1f ? "완료" : $"{e.Jump * 100f:0}%";
            float lw = WU(p7, "모함 선체") + 5f, jw = WU(p7, "도약 준비") + 5f, nw = WU(p9, "100%") + 5f;
            float total = lw + BW0 + nw + 14f + jw + BW0 + nw, x = Mathf.Floor(cx - total * 0.5f);
            T(x, y + 2f, "모함 선체", p7, bad ? Threat : Soft);
            x += lw;
            BoxU(x, y + 4f, BW0, 3f, new Color(1f, 1f, 1f, 0.16f));
            BoxU(x, y + 4f, Mathf.Round(BW0 * e.Hp01), 3f, hc);
            BoxU(x + Mathf.Round(BW0 * 0.5f), y + 3f, 1f, 5f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.55f));   // 절반 = 준비가 느려지는 곳
            x += BW0 + 5f;
            T(x, y, hp, p9, hc);
            x += nw + 9f;
            T(x, y + 2f, "도약 준비", p7, e.Slowed ? Threat : Soft);
            x += jw;
            bool dim = e.Slowed && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
            BoxU(x, y + 4f, BW0, 3f, new Color(1f, 1f, 1f, 0.16f));
            BoxU(x, y + 4f, Mathf.Round(BW0 * e.Jump), 3f, new Color(Act.r, Act.g, Act.b, dim ? 0.45f : 1f));
            x += BW0 + 5f;
            T(x, y, jp, p9, e.Jump >= 1f ? Act : Ivory);
            return y + 15f;
        }

        // 포격 지점: 네 귀 꺾쇠 + 남은 초
        private void DrawSupportMark()
        {
            Support s = Support.Now;
            if (s == null || !s.Marking || cam == null) return;
            Vector3 vp = cam.WorldToViewportPoint(s.Aim);
            if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) return;
            float cx = Mathf.Round(vp.x * Screen.width / P), cy = Mathf.Round((1f - vp.y) * Screen.height / P);
            float left = Mathf.Max(0f, s.FireAt - Time.time);
            float r = Mathf.Clamp(Support.Radius / vp.z * VH * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), 14f, VH * 0.3f) * (1f + 0.5f * Mathf.Clamp01(left / 2.4f));
            r = Mathf.Round(r);
            float L = Mathf.Max(5f, Mathf.Round(r * 0.35f));
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, sy = i < 2 ? -1f : 1f, px = cx + sx * r, py = cy + sy * r;
                BoxU(sx < 0f ? px : px - L, py, L, 1f, Act);
                BoxU(px, sy < 0f ? py : py - L, 1f, L, Act);
            }
            T(cx, cy - r - 12f, left > 0.05f ? $"궤도 포격 {left:0.0}" : "궤도 포격", p7, Act, 1);
        }
    }
}
