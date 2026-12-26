using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v149 모함 안 걷기 화면: 가운데 점 · 보는 것의 이름과 F · 승강기 층 고르기 · 살펴보기 글 · 왼쪽 아래 = 지금 방과 모함 옆모습 속 자리
    //  걷기 자체는 ShipWalk · 카메라는 MenuCamera (MenuFocus.Walk)
    public partial class GrayboxHUD
    {
        private void WalkUpdate()
        {
            ShipWalk w = ShipWalk.Inst;
            if (w == null) { ShipWalk.Stop(); return; }
            bool live = MenuCamera.Inst != null && MenuCamera.Inst.Walking;
            if (GB.Pressed(Key.Escape))
            {
                Sfx.Play("ui.click");
                if (w.LiftOpen) w.CloseLift();
                else ShipWalk.Leave(-1);
                return;
            }
            int tab = w.Tick(Time.unscaledDeltaTime, live);
            if (tab < 0) return;
            if (tab != shipTab) { listSel = 0; MenuTurn.Reset(); shipTab = tab; }
            ShipWalk.Leave(tab);
        }

        private void DrawWalk()
        {
            ShipWalk w = ShipWalk.Inst;
            if (w == null || MenuCamera.Inst == null || !MenuCamera.Inst.Walking) return;
            float cx = Mathf.Floor(VW * 0.5f), cy = Mathf.Floor(VH * 0.5f);
            ShipWalk.Spot s = w.Target;
            if (w.Dim < 0.01f)
            {
                BoxU(cx - 1f, cy - 1f, 2f, 2f, s != null ? Act : new Color(Ivory.r, Ivory.g, Ivory.b, 0.7f));
                if (w.LiftOpen) DrawLift(cx, cy + 34f, w.LiftAt);
                else if (s != null)
                {
                    string act = s.Tab >= 0 ? ShipTabs[s.Tab] : s.Stop >= 0 ? "층 고르기" : w.Said == s ? "닫기" : "살펴보기";
                    float hw = HintW("F", act), bw = Mathf.Max(WU(p11, s.Name), hw) + 16f;
                    BoxU(cx - Mathf.Floor(bw * 0.5f), cy + 32f, bw, 32f, new Color(Navy.r, Navy.g, Navy.b, 0.72f));
                    T(cx, cy + 34f, s.Name, p11, Ivory, 1);
                    Hint(cx - Mathf.Floor(hw * 0.5f), cy + 50f, "F", act);
                }
                if (w.Said != null)
                {
                    float tw = Mathf.Min(Mathf.Max(WU(p9, w.SaidText), WU(p11, w.Said.Name)) + 20f, VW - 40f), x = Mathf.Floor(cx - tw * 0.5f), y = VH - 78f;
                    BoxU(x, y, tw, 36f, new Color(Navy.r, Navy.g, Navy.b, 0.88f));
                    BoxU(x, y, 2f, 36f, Act);
                    T(x + 10f, y + 4f, w.Said.Name, p11, Act);
                    TFit(x + 10f, y + 20f, tw - 18f, w.SaidText, p9, Ivory);
                }
            }
            WalkMap();
            // 단축키 (오른쪽 아래)
            float hx = VW - 14f, hy = VH - 22f;
            hx -= HintW("Esc", "모함 메뉴"); Hint(hx, hy, "Esc", "모함 메뉴"); hx -= 12f;
            hx -= HintW("Shift", "달리기"); Hint(hx, hy, "Shift", "달리기"); hx -= 12f;
            hx -= HintW("WASD", "걷기"); Hint(hx, hy, "WASD", "걷기");
        }

        // 승강기: 위층부터 1~4
        private void DrawLift(float cx, float y, int at)
        {
            const float W = 128f, RH = 17f;
            float x = Mathf.Floor(cx - W * 0.5f), h = 20f + RH * ShipWalk.Stops.Length + 5f;
            BoxU(x, y, W, h, new Color(Navy.r, Navy.g, Navy.b, 0.92f));
            T(x + 8f, y + 5f, "승강기", p9, Act);
            Hint(x + W - 7f - HintW("F", "닫기"), y + 5f, "F", "닫기");
            for (int i = 0; i < ShipWalk.Stops.Length; i++)
            {
                float ry = y + 21f + i * RH;
                bool here = i == at;
                KeyCap(x + 8f, ry + 2f, (i + 1).ToString(), !here);
                T(x + 24f, ry + 1f, ShipWalk.Stops[i].Name, p9, here ? Soft : Ivory);
                if (here) T(x + W - 8f, ry + 3f, "지금 층", p7, Soft, 2);
            }
        }

        // 왼쪽 아래: 방 이름 + 모함 옆모습에서 지금 자리
        private void WalkMap()
        {
            const float S = TechIcons.VesselSize, H = 72f;
            float x = 10f, y = VH - 10f - H, vy = y + 46f - S * 0.5f;
            BoxU(x, y, S + 8f, H, new Color(Navy.r, Navy.g, Navy.b, 0.72f));
            T(x + 7f, y + 5f, ShipWalk.RoomName, p11, Ivory);
            Texture vt = TechIcons.ForVessel();
            if (vt == null) return;
            Rect crop = RU(x + 4f, y + 20f, S, H - 22f);
            GUI.BeginGroup(crop);
            Pic(new Rect(0f, (vy - (y + 20f)) * P, S * P, S * P), vt, 0.9f);
            GUI.EndGroup();
            Vector2 q = TechIcons.VesselPoint(ShipWalk.Pos + Vector3.up);
            float px = Mathf.Round(x + 4f + q.x * S), py = Mathf.Round(vy + q.y * S), g = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f ? 4f : 3f;
            Frame(RU(px - g, py - g, g * 2f + 1f, g * 2f + 1f), Act, P);
            BoxU(px - 1f, py - 1f, 3f, 3f, Act);
        }

        // 모함 메뉴 왼쪽 목록 아래의 'F 모함 안 걷기' 줄 (안 되면 안 그림)
        private void WalkRow(float x, float y, float w, float h, string s)
        {
            if (!ShipWalk.Ready) return;
            Rect r = RU(x, y, w, h);
            bool hov = r.Contains(Event.current.mousePosition);
            if (hov && Event.current.type == EventType.Repaint) hoverBtn = r;
            float ty = y + Mathf.Floor(h * 0.5f);
            KeyCap(x + 11f, ty - 5f, "F", true);
            T(x + 26f, ty - 6f, s, p9, hov ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.8f));
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) ShipWalk.Enter(shipTab);
        }
    }
}
