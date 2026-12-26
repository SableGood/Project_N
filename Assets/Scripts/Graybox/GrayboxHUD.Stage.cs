using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v133 인게임 HUD 다시 (사용자 12-24: 텍스트는 많은데 무엇이 중요한지 모름 · 스테이지·적 정보·알림을 알아채기 어려움)
    //  위 가운데 = 가장 큰 위기 하나 (문장 + 큰 숫자 · v138) · 오른쪽 위 = He-3 · 동력 · 궤도 하중 (쓰는 것 / 한도) → 그 아래 짧은 기록
    //  왼쪽 위 = 레이더 (습격 방향이 부채꼴로 물듦)
    public partial class GrayboxHUD
    {
        private GUIStyle lab, wrapLab, mid, head, num;   // 15 · 15(줄바꿈) · 20 · 24 · 30 (1080p 기준 · v141)
        private static Texture2D wedgeTex, arrowTex;
        private static Color LoadCol => Ivory;   // v138 자원마다 색을 따로 두지 않음 (글로 구분)
        private static readonly Color CardBg = new Color(0.024f, 0.04f, 0.094f, 0.9f);

        private void StageStyles(float k)
        {
            if (mid == null)
            {
                mid = new GUIStyle(label);
                head = new GUIStyle(title);
                num = new GUIStyle(title);
                lab = new GUIStyle(label);
                wrapLab = new GUIStyle(label) { wordWrap = true };
            }
            // v141 PC 크기로: 본문 24 → 20 (Galmuri9 × 2) · 큰 제목 36 → 30 (Galmuri14 × 2) — 예전엔 휴대폰 게임처럼 컸음
            float m2 = Mathf.Round(2f * k);
            if (m2 >= 2f) { mid.font = UIFont.G9; mid.fontSize = 10 * (int)m2; }
            else UIFont.Fit(mid, 16f);
            head.fontSize = UIFont.Px(24f * k);
            num.font = UIFont.Middle;
            num.fontSize = 15 * Mathf.Max(1, Mathf.RoundToInt(2f * k));
            UIFont.Fit(lab, 16f * k);
            UIFont.Fit(wrapLab, 16f * k);
        }

        private static float TextW(GUIStyle st, string s) => st.CalcSize(new GUIContent(s)).x;

        // 위를 보는 부채꼴 (48°) · 위를 보는 화살표
        private static void MakeTex()
        {
            if (wedgeTex != null && arrowTex != null && wedgeTex.width == RingN) return;
            int N = RingN;   // v138 레이더와 같은 도트
            wedgeTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            float h = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x - h, dy = y - h, r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool on = r <= N * 0.5f && r > 3f && dy > 0f && Mathf.Abs(Mathf.Atan2(dx, dy)) < 24f * Mathf.Deg2Rad;
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                }
            wedgeTex.SetPixels32(px);
            wedgeTex.Apply(false, true);
            const int M = 16;
            arrowTex = new Texture2D(M, M, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var ax = new Color32[M * M];
            for (int y = 0; y < M; y++)
                for (int x = 0; x < M; x++)
                {
                    float c = Mathf.Abs(x - 7.5f);
                    bool on = y >= 7 ? c <= 15f - y + 0.5f : c < 3f;   // 위 = 세모 · 아래 = 자루
                    ax[y * M + x] = new Color32(255, 255, 255, (byte)(on && c < 8f ? 255 : 0));
                }
            arrowTex.SetPixels32(ax);
            arrowTex.Apply(false, true);
        }

        private static void RotTex(Rect r, Texture t, float deg, Color c)
        {
            Matrix4x4 m = GUI.matrix;
            Color old = GUI.color;
            GUIUtility.RotateAroundPivot(deg, r.center);
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
            GUI.matrix = m;
        }

        // 세상 방향이 화면(카메라) 기준 몇 도인지 (0 = 앞 · 시계 방향)
        private float ScreenAngle(Vector3 dir)
        {
            Vector3 f = cam.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) { f = cam.transform.up; f.y = 0f; }
            f.Normalize();
            return Mathf.Atan2(Vector3.Dot(dir, new Vector3(f.z, 0f, -f.x)), Vector3.Dot(dir, f)) * Mathf.Rad2Deg;
        }

        // 습격이 오는 쪽을 레이더에 부채꼴로 (예고·발진 중)
        private void RadarWedge(Rect r)
        {
            if (spawner == null || station.Dead || Event.current.type != EventType.Repaint) return;
            bool warn = spawner.StormWarning;
            if (!warn && !spawner.Launching) return;
            List<int> wd = warn ? spawner.WarnDirs : null;
            MakeTex();
            Color c = warn && spawner.NextEvent == DebrisSpawner.Ev.Move ? ChunkCol : warn && !spawner.EventIsEnemy ? ChunkCol : EnemyCol;
            float a = warn ? 0.28f + 0.14f * Mathf.Sin(Time.unscaledTime * 5f) : 0.22f;
            void Wedge(int dir) => RotTex(r, wedgeTex, ScreenAngle(dir >= 0 ? DebrisSpawner.DirVec(dir) : TritonApproach.WorldDir), new Color(c.r, c.g, c.b, a));
            if (wd != null && wd.Count > 0) foreach (int d in wd) Wedge(d);   // v139 여러 방향이면 모두
            else Wedge(spawner.Infinite ? -1 : spawner.FrontDir);
        }

        // ── v138 오른쪽 위 자원: 상자 없이 글 + 가는 줄 (탑승) · 그 밖 = 한 줄 ──
        private void DrawResources(float k)
        {
            if (!orbit.Boarded) { DrawResourceLine(k); DrawSupport(); return; }
            const float W = 104f;
            float x1 = VW - 13f, x0 = x1 - W, y = 9f;
            // He-3: 큰 숫자 하나 · 채취가 멈추면 그 말만 빨갛게
            bool idle = station.He3Rate <= 0f;
            T(x0, y + 7f, "He-3", p7, Soft);
            float hw = Num(x1, y + 14f, Mathf.FloorToInt(station.He3).ToString("N0"), false, Ivory, 2);
            string rate = idle ? "채취 멈춤" : $"+{station.He3Rate:0.#}/초";
            if (hw + WU(p7, "He-3") + WU(p7, rate) + 12f < W) T(x1 - hw - 6f, y + 7f, rate, p7, idle ? Threat : Soft, 2);
            y += 21f;
            // 동력 · 궤도 하중 (마우스를 올린 명령이 바꿀 몫은 깜빡이는 줄로)
            float dp = hoverOn ? hoverCmd.dPow : 0f, dm = hoverOn ? hoverCmd.dMax : 0f, dd = hoverOn ? hoverCmd.dDrag : 0f, dt = hoverOn ? hoverCmd.dThrust : 0f;
            bool over = station.Overloaded, fall = station.OrbitRate < -0.0005f;
            Budget(x0, y, W, "동력", station.PowerDemand, station.PowerOut, dp, dm, over);
            y += 18f;
            float ou = Station.OrbitUnit;
            Budget(x0, y, W, "궤도 하중", station.OrbitDecay * ou, (station.OrbitRate + station.OrbitDecay) * ou, dd * ou, dt * ou, fall);
            y += 14f;
            resRect = RU(x0, 9f, W, y - 9f);
            DrawSupport();   // v147
        }

        private void Budget(float x, float y, float w, string name, float used, float max, float dUse, float dMax, bool bad)
        {
            Color c = bad ? (Mathf.Repeat(Time.unscaledTime, 0.7f) < 0.4f ? Color.white : Threat) : Ivory;
            T(x, y + 2f, name, p7, bad ? Threat : Soft);
            T(x + w, y, $"{used:0} / {max:0}", p9, c, 2);
            // 가는 줄: 쓰는 몫 + 바뀔 몫 (늘면 주황으로 깜빡 · 한도를 넘으면 빨강)
            y += 12f;
            float full = Mathf.Max(1f, Mathf.Max(max, max + dMax, used, used + dUse));
            float X(float v) => x + Mathf.Round(w * Mathf.Clamp01(v / full));
            BoxU(x, y, w, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.28f));
            BoxU(x, y, X(used) - x, 1f, bad ? Threat : Ivory);
            float a = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.36f ? 1f : 0.45f;
            if (dUse > 0.01f)
            {
                Color u = used + dUse > max + dMax + 0.01f ? Threat : Act;
                BoxU(X(used), y - 1f, Mathf.Max(1f, X(used + dUse) - X(used)), 3f, new Color(u.r, u.g, u.b, a));
            }
            else if (dUse < -0.01f) BoxU(X(used + dUse), y, X(used) - X(used + dUse), 1f, new Color(Navy.r, Navy.g, Navy.b, a * 0.8f));
            if (dMax > 0.01f) BoxU(X(max), y, X(max + dMax) - X(max), 1f, new Color(Act.r, Act.g, Act.b, a));
            BoxU(X(max) - 1f, y - 2f, 1f, 4f, bad ? Threat : Ivory);   // 한도 눈금
        }

        // 선외·사수·조종: 한 줄
        private void DrawResourceLine(float k)
        {
            bool over = station.Overloaded, fall = station.OrbitRate < -0.0005f;
            float ou = Station.OrbitUnit, x = VW - 5f - 15f * VisorInset, y = 5f + 10f * VisorInset, x1 = x;
            void Item(string n, string v, bool bad)
            {
                x -= T(x, y, v, p9, bad ? Threat : Ivory, 2) + 4f;
                x -= T(x, y + 2f, n, p7, bad ? Threat : Soft, 2) + 10f;
            }
            Item("궤도", fall ? $"추락 {Clock(station.CrashEta)}" : $"{station.OrbitDecay * ou:0}/{(station.OrbitRate + station.OrbitDecay) * ou:0}", fall);
            Item("동력", $"{station.PowerDemand:0}/{station.PowerOut:0}", over);
            Item("He-3", Mathf.FloorToInt(station.He3).ToString("N0"), false);
            resRect = RU(x + 10f, y, x1 - x - 10f, 12f);
        }

        // ── 위 가운데: 가장 큰 위기 하나 (한 문장 + 큰 숫자) · 오른쪽: 짧은 기록 ──
        private void DrawAlerts(float k)
        {
            Alerts.Prune();
            float y = orbit != null && orbit.Eva ? 32f + 8f * VisorInset : orbit != null && (orbit.Piloting || orbit.Gunner) ? 32f : 9f;   // v061 조종: 나침반 아래
            if (eliteBottom > 0f) y = Mathf.Max(y, Mathf.Ceil(eliteBottom / P) + 3f);
            y = DrawEscort(y);   // v148
            y = DrawExtractClock(y);   // v153
            Crises();
            if (crisis.Count > 0)
            {
                float cx = Mathf.Floor(VW * 0.5f);
                Crisis c0 = crisis[0];
                if (c0.Pri <= LowPri)   // v139 할 일 한 줄 (작게)
                {
                    float lw = WU(p7, c0.Text) + 6f + WU(p9, c0.Num), lx = Mathf.Floor(cx - lw * 0.5f);
                    lx += T(lx, y + 2f, c0.Text, p7, Soft) + 6f;
                    T(lx, y, c0.Num, p9, Ivory);
                }
                else
                {
                    bool lit = Mathf.Repeat(Time.unscaledTime, 1f) < 0.62f;
                    Color c = c0.Num == null && !lit ? Color.Lerp(c0.Col, Color.white, 0.5f) : c0.Col;
                    T(cx, y, c0.Text, p9, c0.Num != null ? Ivory : c, 1);
                    y += 13f;
                    if (c0.Num != null) { Num(cx, y + 20f, c0.Num, true, c, 1); y += 24f; }
                    if (c0.Sub != null) { T(cx, y, c0.Sub, p7, Soft, 1); y += 11f; }
                    if (crisis.Count > 1) T(cx, y + 2f, crisis[1].Text + (crisis[1].Num != null ? " " + crisis[1].Num : ""), p7, crisis[1].Col, 1);
                }
            }
            // 기록 (격추 · 완공 · 시험 …): 자원 아래 오른쪽 정렬, 네 줄까지
            float ry = Mathf.Ceil((resRect.height > 0f ? resRect.yMax : 60f * k) / P) + 6f, rx = Mathf.Floor((resRect.width > 0f ? resRect.xMax : Screen.width - 16f * k) / P);
            int n = 0;
            foreach (Alerts.Item it in Alerts.Items)
            {
                if (n++ >= 4) break;
                float age = Time.time - it.Time, left = it.Dur - age, a = Mathf.Clamp01(left / 0.4f) * Mathf.Clamp01(age / 0.15f);
                bool bad = it.Color.r > 0.9f && it.Color.g < 0.5f;
                T(rx, ry, it.Text, p7, bad ? new Color(Threat.r, Threat.g, Threat.b, a) : new Color(Ivory.r, Ivory.g, Ivory.b, 0.9f * a), 2);
                ry += 11f;
            }
        }
    }
}
