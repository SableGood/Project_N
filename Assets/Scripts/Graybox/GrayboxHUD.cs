using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProjectN
{
    // 그레이박스 HUD (IMGUI): 픽셀화 화면 그리기 → 조준점 → 위협 표시(화면 밖은 가장자리 화살표) → 상태 바·도움말
    public class GrayboxHUD : MonoBehaviour
    {
        private Camera cam;
        private PixelRender pixel;
        private OrbitCamera orbit;
        private TetherPlayer player;
        private Station station;
        private DebrisSpawner spawner;
        private Companion companion;

        private bool showHelp = true;
        private float startTime, deadTime = -1f;
        private GUIStyle label, big, center;

        private static readonly Color Threat = new Color(1f, 0.32f, 0.25f);
        private static readonly Color ChunkCol = new Color(1f, 0.6f, 0.15f);
        private static readonly Color Accent = new Color(1f, 0.62f, 0.2f);
        private static readonly Color Good = new Color(0.4f, 1f, 0.55f);

        public void Init(Camera c, PixelRender p, OrbitCamera o, TetherPlayer pl, Station st, DebrisSpawner sp, Companion comp)
        {
            cam = c; pixel = p; orbit = o; player = pl; station = st; spawner = sp; companion = comp;
            startTime = Time.time;
        }

        private float Survived => (deadTime >= 0f ? deadTime : Time.time) - startTime;

        void Update()
        {
            if (GB.Pressed(Key.H)) showHelp = !showHelp;
            if (station != null && station.Dead)
            {
                if (deadTime < 0f) deadTime = Time.time;
                if (GB.Pressed(Key.Enter) || GB.Pressed(Key.NumpadEnter)) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && pixel != null && pixel.Output != null)
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), pixel.Output, ScaleMode.StretchToFill, false);
            if (cam == null || player == null || station == null) return;
            EnsureStyles();
            float k = Screen.height / 1080f;
            label.fontSize = UIFont.Px(20 * k);
            big.fontSize = UIFont.Px(34 * k);
            center.fontSize = UIFont.Px(22 * k);

            DrawThreats(k);
            if (orbit.FirstPerson) DrawCrosshair(k);
            else DrawOverviewMarks(k);
            DrawStatus(k);
            DrawSubtitle(k);
            if (showHelp) DrawHelp(k);
            Text(new Rect(Screen.width - 220 * k, Screen.height - 34 * k, 210 * k, 30 * k), "Project_N " + BuildInfo.Version, label, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleRight);

            if (station.Dead)
            {
                Fill(new Rect(0, Screen.height * 0.38f, Screen.width, 150 * k), new Color(0, 0, 0, 0.6f));
                Text(new Rect(0, Screen.height * 0.38f, Screen.width, 150 * k),
                    $"융합로 코어 파괴\n<size={UIFont.Px(22 * k)}>버틴 시간 {Clock(Survived)} · 부순 데브리 {player.Kills} · Enter: 다시 시작</size>", big, Threat, TextAnchor.MiddleCenter);
            }
        }

        // ── 위협 표시 ──
        private void DrawThreats(float k)
        {
            Vector3 stPos = station.transform.position;
            foreach (Debris d in Debris.All)
            {
                if (d == null) continue;
                Vector3 p = d.transform.position;
                if (Vector3.Dot(d.Velocity, stPos - p) <= 0f) continue;   // 멀어지는 건 표시 안 함
                Color c = d.IsChunk ? ChunkCol : Threat;
                float dist = Vector3.Distance(p, player.transform.position);
                Vector3 vp = cam.WorldToViewportPoint(p);
                bool behind = vp.z < 0f;
                if (!behind && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f)
                {
                    float s = Mathf.Clamp(500f / Mathf.Max(1f, dist), 10f, 44f) * k * (d.IsChunk ? 1.5f : 1f);
                    Vector2 sp = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                    Frame(new Rect(sp.x - s * 0.5f, sp.y - s * 0.5f, s, s), c, Mathf.Max(1f, 2f * k));
                }
                else EdgeMark(vp, behind, c, $"{dist:0}", k, d.IsChunk ? 16f : 11f);
            }

            if (spawner != null && spawner.StormWarning)
            {
                Vector3 sp = stPos + spawner.StormDir * spawner.spawnRadius;
                Vector3 vp = cam.WorldToViewportPoint(sp);
                EdgeMark(vp, vp.z < 0f, ChunkCol, "폭풍", k, 22f);
                float left = spawner.StormAt - Time.time;
                if (Mathf.Repeat(Time.time, 0.6f) < 0.4f)
                    Text(new Rect(0, Screen.height * 0.16f, Screen.width, 50 * k), $"데브리 폭풍 접근 · {left:0.0}초", big, ChunkCol, TextAnchor.MiddleCenter);
            }
        }

        private void EdgeMark(Vector3 vp, bool behind, Color c, string text, float k, float size)
        {
            Vector2 v = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (behind) v = -v;
            if (v.sqrMagnitude < 1e-6f) v = Vector2.down;
            v.Normalize();
            float m = 0.46f / Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y));
            Vector2 sp = new Vector2((0.5f + v.x * m) * Screen.width, (1f - (0.5f + v.y * m)) * Screen.height);
            float s = size * k;
            Fill(new Rect(sp.x - s * 0.5f, sp.y - s * 0.5f, s, s), c);
            Text(new Rect(sp.x - 60 * k, sp.y + s * 0.5f, 120 * k, 24 * k), text, label, c, TextAnchor.UpperCenter);
        }

        // ── 1인칭 조준점 ──
        private void DrawCrosshair(float k)
        {
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            Color c = new Color(1f, 1f, 1f, 0.85f);
            float t = Mathf.Max(1f, 2f * k), g = 6 * k, l = 10 * k;
            Fill(new Rect(cx - g - l, cy - t * 0.5f, l, t), c);
            Fill(new Rect(cx + g, cy - t * 0.5f, l, t), c);
            Fill(new Rect(cx - t * 0.5f, cy - g - l, t, l), c);
            Fill(new Rect(cx - t * 0.5f, cy + g, t, l), c);
        }

        // ── 전술 뷰: 구획 체력(다쳤거나 방금 맞은 곳만) + 플레이어 표시 + 수리 안내 ──
        private void DrawOverviewMarks(float k)
        {
            foreach (StationSection sec in station.Sections)
            {
                if (sec == null || sec.State == SectionState.Lost) continue;
                bool recent = Time.time - sec.LastHitTime < 2f;
                if (!sec.Damaged && !recent && sec != player.RepairTarget) continue;
                Vector3 vp = cam.WorldToViewportPoint(sec.Center);
                if (vp.z < 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;
                Vector2 sp = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                float w = 70 * k, h = 7 * k;
                Color c = SectionColor(sec);
                bool wrecked = sec.State == SectionState.Wrecked;
                if (wrecked && Mathf.Repeat(Time.time, 0.5f) > 0.3f) c = Color.white;
                Fill(new Rect(sp.x - w * 0.5f - 1, sp.y - 1, w + 2, h + 2), new Color(0, 0, 0, 0.6f));
                Fill(new Rect(sp.x - w * 0.5f, sp.y, w * sec.Hp / sec.MaxHp, h), c);
                Text(new Rect(sp.x - 80 * k, sp.y - 24 * k, 160 * k, 22 * k), wrecked ? sec.DisplayName + " · 잔해" : sec.DisplayName, label, c, TextAnchor.LowerCenter);
            }

            Vector3 pv = cam.WorldToViewportPoint(player.transform.position);
            if (pv.z > 0f)
            {
                Vector2 pp = new Vector2(pv.x * Screen.width, (1f - pv.y) * Screen.height);
                float s = 14 * k;
                Frame(new Rect(pp.x - s * 0.5f, pp.y - s * 0.5f, s, s), new Color(1f, 1f, 1f, 0.7f), Mathf.Max(1f, 2f * k));
            }

            if (Mouse.current == null) return;
            Vector2 mp = Mouse.current.position.ReadValue();
            Vector2 gp = new Vector2(mp.x, Screen.height - mp.y);
            StationSection t = player.RepairTarget;
            if (player.Repairing && t != null)
                Text(new Rect(gp.x + 16 * k, gp.y + 8 * k, 360 * k, 26 * k), $"수리 중 · {t.DisplayName} {t.Hp / t.MaxHp * 100f:0}%", label, Good, TextAnchor.UpperLeft);
            else if (player.RepairTooFar)
                Text(new Rect(gp.x + 16 * k, gp.y + 8 * k, 360 * k, 26 * k), $"너무 멀어요 ({player.repairRange:0}m 안으로)", label, Threat, TextAnchor.UpperLeft);
        }

        private static Color SectionColor(StationSection s)
        {
            if (s.State == SectionState.Lost) return new Color(0.5f, 0.5f, 0.5f);
            if (s.State == SectionState.Wrecked) return Threat;
            float f = s.Hp / s.MaxHp;
            return f > 0.99f ? Good : Color.Lerp(ChunkCol, Good, (f - 0.3f) / 0.7f);
        }

        // ── 보조 AI 자막 (한 글자씩) ──
        private void DrawSubtitle(float k)
        {
            if (companion == null || string.IsNullOrEmpty(companion.Line)) return;
            float age = Time.time - companion.LineTime;
            if (age > companion.LineDuration) return;
            int n = Mathf.Clamp(Mathf.FloorToInt(age * 40f), 0, companion.Line.Length);
            float w = 1100 * k, h = 40 * k;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 176 * k, w, h);
            Fill(r, new Color(0f, 0f, 0f, 0.55f));
            center.alignment = TextAnchor.MiddleCenter;
            center.normal.textColor = Color.white;
            GUI.Label(r, $"<color=#7CFF9A>{Companion.DisplayName}</color>   {companion.Line.Substring(0, n)}", center);
        }

        // ── 하단 상태 ──
        private void DrawStatus(float k)
        {
            float w = 640 * k, h = 18 * k;
            float x = (Screen.width - w) * 0.5f, y = Screen.height - 96 * k;
            StationSection core = station.Core;
            float hp01 = core.Hp / core.MaxHp;
            bool flash = Time.time - core.LastHitTime < 0.15f;
            Fill(new Rect(x - 2, y - 2, w + 4, h + 4), new Color(0, 0, 0, 0.6f));
            Fill(new Rect(x, y, w * hp01, h), flash ? Color.white : Color.Lerp(Threat, Good, hp01));
            Text(new Rect(x, y - 28 * k, w, 26 * k), $"융합로 코어 {core.Hp:0} / {core.MaxHp:0}", label, Color.white, TextAnchor.LowerLeft);

            // 구획 상태 한 줄 (초록 멀쩡 · 주황 손상 · 빨강 잔해 · 회색 분리)
            var sb = new System.Text.StringBuilder();
            sb.Append(orbit.FirstPerson ? "1인칭 · 사격      " : "전술 뷰 · 수리      ");
            foreach (StationSection sec in station.Sections)
            {
                if (sec.IsCore) continue;
                string hex = ColorUtility.ToHtmlStringRGB(SectionColor(sec));
                string tag = sec.State == SectionState.Lost ? " 분리" : sec.State == SectionState.Wrecked ? " 잔해" : "";
                sb.Append($"<color=#{hex}>■ {sec.DisplayName}{tag}</color>   ");
            }
            center.alignment = TextAnchor.UpperCenter;
            center.normal.textColor = Color.white;
            GUI.Label(new Rect(0, y + h + 8 * k, Screen.width, 28 * k), sb.ToString(), center);

            int incoming = 0;
            foreach (Debris d in Debris.All) if (d != null && Vector3.Dot(d.Velocity, station.transform.position - d.transform.position) > 0f) incoming++;
            string px = pixel != null && pixel.On ? $"{pixel.Height}p" : "끔";
            Text(new Rect(Screen.width - 420 * k, 14 * k, 404 * k, 90 * k),
                $"버틴 시간 {Clock(Survived)}\n접근 중 데브리 {incoming} · 부숨 {player.Kills}\n픽셀화 {px}", label, Color.white, TextAnchor.UpperRight);
        }

        private void DrawHelp(float k)
        {
            Text(new Rect(16 * k, 14 * k, 820 * k, 300 * k),
                "Project_N 그레이박스 " + BuildInfo.Version + "\n" +
                "V: 전술 뷰 / 1인칭   휠: 전술 뷰 확대·축소\n" +
                "WASD: 정거장 주위를 돌기 (1인칭은 보는 방향 기준)\n" +
                "전술 뷰 — 좌클릭(구획): 수리 (가까이 돌아가서)\n" +
                "1인칭 — 마우스: 시점   좌클릭: 사격   Esc: 마우스 풀기\n" +
                "P: 픽셀화   [ ]: 해상도   H: 도움말 숨기기",
                label, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperLeft);
        }

        // ── 그리기 도구 ──
        private void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, clipping = TextClipping.Overflow, font = UIFont.Regular };
            big = new GUIStyle(label) { font = UIFont.Bold, fontStyle = FontStyle.Normal };   // 굵게는 Bold 글꼴로
            center = new GUIStyle(label);
        }

        private static string Clock(float s) => $"{Mathf.FloorToInt(s / 60f):0}:{Mathf.FloorToInt(s % 60f):00}";

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Frame(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        private static void Text(Rect r, string s, GUIStyle st, Color c, TextAnchor anchor)
        {
            st.alignment = anchor;
            st.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }
    }
}
