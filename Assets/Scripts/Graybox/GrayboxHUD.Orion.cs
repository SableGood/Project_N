using UnityEngine;

namespace ProjectN
{
    // v065 OR-10N 갈래 표시
    //  광학 센서 증강 (선외 활동): 조준 보정 표적에 하늘색 꺾쇠 + 조준점에서 표적까지 가는 선
    //  원격 전술 링크 (탑승): 표지한 적 = 도는 마름모 + 남은 초 · 진로 = 지금 속도로 6초 앞까지 점선 (위협 경로 강화 = 다가오는 모든 적)
    public partial class GrayboxHUD
    {
        private static Color AssistCol => Ivory;
        private static Color LinkCol => Act;   // v138 (partial 클래스의 static 값은 파일 사이 순서가 정해져 있지 않아 속성으로)
        private static readonly Color PathCol = new Color(1f, 0.45f, 0.4f);

        private void DrawOrionEva(float k)
        {
            Debris d = player.AssistTarget;
            if (d == null || !d.Alive || Event.current.type != EventType.Repaint) return;
            if (!ScreenOf(At(d), out Vector2 p)) return;
            float s = Mathf.Round(Mathf.Clamp(260f * d.Size / Mathf.Max(1f, (At(d) - cam.transform.position).magnitude), 10f, 46f) * k);
            float t = Mathf.Max(1f, Mathf.Round(2f * k)), l = Mathf.Round(s * 0.45f);
            Color c = new Color(AssistCol.r, AssistCol.g, AssistCol.b, 0.9f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Vector2 a = p + new Vector2(sx * s, sy * s);
                    Fill(new Rect(sx < 0 ? a.x : a.x - l, a.y - t * 0.5f, l, t), c);
                    Fill(new Rect(a.x - t * 0.5f, sy < 0 ? a.y : a.y - l, t, l), c);
                }
            Vector2 cc = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 dir = p - cc;
            if (dir.magnitude > s * 1.4f) Seg(cc + dir.normalized * 14f * k, p - dir.normalized * s * 1.2f, new Color(AssistCol.r, AssistCol.g, AssistCol.b, 0.35f), Mathf.Max(0.5f, 0.7f * k));
        }

        private void DrawOrionBoard(float k)
        {
            if (Upgrades.Orion != OrionKind.Link || Event.current.type != EventType.Repaint) return;
            bool all = Upgrades.LinkAllPaths;
            Vector3 c = station.transform.position;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || d.Kind != TargetKind.Enemy || !d.Threat) continue;
                bool marked = TacticalLink.Is(d);
                if (!marked && !all) continue;
                if ((d.transform.position - c).sqrMagnitude > 400f * 400f) continue;
                DrawPath(d, marked ? LinkCol : PathCol, k);
            }
            Debris m = TacticalLink.Target;
            if (!TacticalLink.Active || m == null || !ScreenOf(At(m), out Vector2 p)) return;
            float r = Mathf.Round(18f * k), t = Mathf.Max(1f, 1.6f * k), a = Time.unscaledTime * 90f * Mathf.Deg2Rad;
            for (int i = 0; i < 4; i++)
            {
                float a0 = a + i * Mathf.PI * 0.5f, a1 = a0 + Mathf.PI * 0.5f;
                Seg(p + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, p + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, LinkCol, t);
            }
            Text(new Rect(p.x - 80f * k, p.y + r + 2f * k, 160f * k, uS * 1.5f), $"전술 표지 {TacticalLink.Left:0}초", small, LinkCol, TextAnchor.UpperCenter);
        }

        // 지금 속도로 6초 앞까지 (0.5초 간격 점선). 거의 멈춘 적은 정거장 쪽 짧은 선
        private void DrawPath(Debris d, Color col, float k)
        {
            Vector3 p0 = At(d), v = d.Velocity;
            if (v.sqrMagnitude < 1f) v = (station.transform.position - p0).normalized * 6f;
            float t = Mathf.Max(0.6f, 0.9f * k);
            for (int i = 0; i < 12; i += 2)
            {
                Vector3 a = p0 + v * (i * 0.5f), b = p0 + v * ((i + 1) * 0.5f);
                if (!ScreenOf(a, out Vector2 sa) || !ScreenOf(b, out Vector2 sb)) break;
                Seg(sa, sb, new Color(col.r, col.g, col.b, 0.75f - i * 0.05f), t);
            }
            Vector3 e = p0 + v * 6f;
            if (ScreenOf(e, out Vector2 se)) Fill(new Rect(se.x - 2f * k, se.y - 2f * k, 4f * k, 4f * k), new Color(col.r, col.g, col.b, 0.5f));
        }
    }
}
