using UnityEngine;

namespace ProjectN
{
    // v057 OR-10N 교신 창 (스타크래프트 2 초상화 연출): 화면 왼쪽, 레이더·정보 아래
    //  [움직이는 초상화 (CommsPortrait) + 주사선·잡음·종류 색 테두리] [OR-10N · 종류 / 글자가 차례로 찍히는 말 / 음성 파형 · 대기 수]
    //  - 열릴 때·말이 바뀔 때 잠깐 잡음 (교신 연결 느낌) · 닫힐 땐 왼쪽으로 빠지며 흐려짐
    //  - 다가오는 이벤트 경고는 창 머리에 남은 초 (말이 없어도 창을 열어 둠)
    public partial class GrayboxHUD
    {
        private CommsPortrait portrait;
        private Comms.Msg commsShown;
        private float commsSwitch = -99f, commsOpenAt = -99f, commsCloseAt = -99f;
        private bool commsOpen;
        private static readonly Color CommsInfo = new Color(0.49f, 1f, 0.6f);

        private static Color CommsColor(CommsKind k) => k == CommsKind.Alert ? Threat : k == CommsKind.Warn ? ChunkCol : CommsInfo;
        private static string CommsTag(CommsKind k) => k == CommsKind.Alert ? "경고" : k == CommsKind.Warn ? "주의" : "알림";

        private Rect CommsRect(float k)
        {
            float inset = VisorInset;
            int lines = orbit.Eva ? 2 : 3;
            float y = (14f + 22f * inset) * k + Mathf.Round(230 * k) + uS * 1.6f + 6f * k + uL * 1.3f * lines + 16f * k;
            if (TestOpen && testRect.height > 0f) y = Mathf.Max(y, testRect.yMax + 10f * k);
            return new Rect(Mathf.Round((16f + 30f * inset) * k), Mathf.Round(y), Mathf.Round(560f * k), Mathf.Round(176f * k));
        }

        private void DrawComms(float k)
        {
            float now = Time.time;
            Comms.Msg m = Comms.Current;
            bool storm = spawner != null && spawner.StormWarning && !station.Dead;
            bool open = m != null || storm;
            if (open && !commsOpen) { commsOpen = true; commsOpenAt = now; }
            if (!open && commsOpen) { commsOpen = false; commsCloseAt = now; }
            if (m != commsShown) { commsShown = m; commsSwitch = now; }
            float shut = commsOpen ? 0f : Mathf.Clamp01((now - commsCloseAt) / 0.3f);
            if (portrait != null)
            {
                portrait.Active = shut < 1f;
                portrait.Kind = m != null ? m.Kind : CommsKind.Alert;
                portrait.Talking = m != null && Comms.Typed01(m) < 1f;
            }
            if (shut >= 1f) return;

            CommsKind kind = m != null ? m.Kind : CommsKind.Alert;
            Color kc = CommsColor(kind);
            float a = 1f - shut;
            float slide = (1f - Smooth01(Mathf.Clamp01((now - commsOpenAt) / 0.22f))) + shut;
            Rect r = CommsRect(k);
            r.x -= slide * 60f * k;
            float lw = Mathf.Max(2f, Mathf.Round(2f * k)), pad = Mathf.Round(8f * k);
            bool board = orbit.Boarded;

            // 창 바탕 · 종류 색 윗줄 (경고면 깜빡임)
            Fill(r, new Color(0.02f, 0.04f, 0.05f, (board ? 0.9f : 0.72f) * a));
            bool flash = kind == CommsKind.Alert && Mathf.Repeat(now, 0.5f) < 0.25f;
            Fill(new Rect(r.x, r.y, r.width, lw), new Color(kc.r, kc.g, kc.b, (flash ? 1f : 0.7f) * a));
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(1f, 1f, 1f, 0.1f * a));
            Fill(new Rect(r.x, r.y, 1f, r.height), new Color(kc.r, kc.g, kc.b, 0.35f * a));

            // 머리 줄: ● OR-10N · 교신 / 오른쪽 = 다가오는 이벤트 남은 초
            float hh = Mathf.Round(uS * 1.6f);
            float dot = Mathf.Round(6f * k);
            bool live = Mathf.Repeat(now, 0.8f) < 0.5f;
            Fill(new Rect(r.x + pad, r.y + lw + (hh - dot) * 0.5f, dot, dot), new Color(kc.r, kc.g, kc.b, (live ? 1f : 0.35f) * a));
            Text(new Rect(r.x + pad + dot + 6f * k, r.y + lw, 300f * k, hh), $"{Companion.DisplayName} · 교신", small, new Color(MenuText.r, MenuText.g, MenuText.b, 0.8f * a), TextAnchor.MiddleLeft, false);
            if (storm)
            {
                Color ec = spawner.EventIsEnemy ? EnemyCol : ChunkCol;
                bool eb = Mathf.Repeat(now, 0.5f) < 0.3f;
                Text(new Rect(r.x, r.y + lw, r.width - pad, hh), $"{spawner.EventLabel} 접근 · {Mathf.Max(0f, spawner.StormAt - now):0.0}초", small, new Color(ec.r, ec.g, ec.b, (eb ? 1f : 0.75f) * a), TextAnchor.MiddleRight, false);
            }

            // 초상화 (정사각)
            float top = r.y + lw + hh + 2f * k;
            float ps = Mathf.Round(r.yMax - pad - top);
            Rect pr = new Rect(r.x + pad, top, ps, ps);
            DrawPortraitBox(pr, kind, kc, a, k, now);

            // 말: 이름·종류 → 글자가 차례로 → 파형
            float tx = pr.xMax + 12f * k, tw = r.xMax - pad - tx;
            float ty = top;
            string tag = CommsTag(kind);
            Text(new Rect(tx, ty, tw, uL * 1.3f), Companion.DisplayName, title, new Color(kc.r, kc.g, kc.b, a), TextAnchor.MiddleLeft, false);
            float nw = title.CalcSize(new GUIContent(Companion.DisplayName)).x;
            Rect tg = new Rect(tx + nw + 10f * k, ty + (uL * 1.3f - uS * 1.3f) * 0.5f, small.CalcSize(new GUIContent(tag)).x + 12f * k, uS * 1.3f);
            Fill(tg, new Color(kc.r, kc.g, kc.b, 0.85f * a));
            Text(tg, tag, small, new Color(0.03f, 0.05f, 0.06f, a), TextAnchor.MiddleCenter, false);
            ty += uL * 1.45f;
            string body = m != null ? m.Text : spawner != null ? (spawner.EventIsEnemy ? $"경고: {spawner.EventLabel} 접근. 센서 암이 방향을 가리킵니다." : "경고: 데브리 밀집 접근. 센서 암이 방향을 가리킵니다.") : "";
            float typed = m != null ? Comms.Typed01(m) : Mathf.Clamp01((now - commsOpenAt) * Comms.CharsPerSec / Mathf.Max(1, body.Length));
            int n = Mathf.Clamp(Mathf.CeilToInt(typed * body.Length), 0, body.Length);
            string shown = body.Substring(0, n);
            if (typed < 1f && Mathf.Repeat(now, 0.3f) < 0.18f) shown += "_";
            float bodyH = r.yMax - pad - ty - uS * 1.6f;
            Text(new Rect(tx, ty, tw, bodyH), shown, wrap, new Color(1f, 1f, 1f, a), TextAnchor.UpperLeft, false);

            // 음성 파형 (말하는 동안) · 대기 중인 교신 수
            float wy = r.yMax - pad - uS * 1.2f, bw = Mathf.Max(2f, Mathf.Round(3f * k)), bg = Mathf.Max(1f, Mathf.Round(2f * k)), bhMax = uS * 1.1f;
            bool talking = typed < 1f;
            for (int i = 0; i < 14; i++)
            {
                float v = talking ? Mathf.PerlinNoise(now * 9f, i * 0.37f) * (0.5f + 0.5f * Mathf.Sin(now * 13f + i)) : 0.08f;
                float bh = Mathf.Max(1f, Mathf.Round(Mathf.Clamp01(v) * bhMax));
                Fill(new Rect(tx + i * (bw + bg), wy + (bhMax - bh) * 0.5f, bw, bh), new Color(kc.r, kc.g, kc.b, (talking ? 0.85f : 0.35f) * a));
            }
            if (Comms.Pending > 0)
                Text(new Rect(tx, wy - uS * 0.2f, tw, uS * 1.4f), $"다음 교신 {Comms.Pending}", small, new Color(DimText.r, DimText.g, DimText.b, a), TextAnchor.MiddleRight, false);
        }

        private static float Smooth01(float x) => x * x * (3f - 2f * x);

        // 초상화 상자: 어두운 바탕 → 3D 초상화 (없으면 도트 눈) → 주사선 · 흐르는 밝은 띠 · 잡음 (열릴 때·바뀔 때) · 종류 색 모서리
        private void DrawPortraitBox(Rect pr, CommsKind kind, Color kc, float a, float k, float now)
        {
            Fill(pr, new Color(0.03f, 0.08f, 0.09f, a));
            if (kind == CommsKind.Alert) Fill(pr, new Color(1f, 0.15f, 0.1f, (0.08f + 0.06f * Mathf.Sin(now * 10f)) * a));
            if (portrait != null && portrait.Ready && portrait.Texture != null)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.DrawTexture(pr, portrait.Texture, ScaleMode.ScaleToFit, true);
                GUI.color = old;
            }
            else
            {
                // 대신: 도트 눈 (렌즈)
                float c = Mathf.Round(pr.width * 0.18f);
                Fill(new Rect(pr.center.x - c * 1.5f, pr.center.y - c * 1.2f, c * 3f, c * 2.4f), new Color(0.18f, 0.2f, 0.22f, a));
                bool blink = commsShown != null && Comms.Talking && Mathf.Repeat(now, 0.22f) < 0.07f;
                Fill(new Rect(pr.center.x - c * 0.5f, pr.center.y - c * 0.5f, c, c), blink ? new Color(0.1f, 0.1f, 0.1f, a) : new Color(kc.r, kc.g, kc.b, a));
            }
            // 주사선
            float step = Mathf.Max(2f, Mathf.Round(3f * k));
            for (float y = pr.y; y < pr.yMax; y += step) Fill(new Rect(pr.x, y, pr.width, 1f), new Color(0f, 0f, 0f, 0.22f * a));
            float band = Mathf.Repeat(now * 70f * k, pr.height + 20f * k) - 10f * k;
            Fill(new Rect(pr.x, pr.y + Mathf.Clamp(band, 0f, pr.height - 6f * k), pr.width, Mathf.Round(6f * k)), new Color(kc.r, kc.g, kc.b, 0.07f * a));
            // 잡음: 열릴 때·말이 바뀔 때 0.3초
            float noise = 1f - Mathf.Clamp01((now - Mathf.Max(commsOpenAt, commsSwitch)) / 0.3f);
            if (noise > 0f)
            {
                float cell = Mathf.Max(2f, Mathf.Round(4f * k));
                Random.State st = Random.state;
                Random.InitState(Mathf.FloorToInt(now * 30f));
                int cnt = Mathf.RoundToInt(70 * noise);
                for (int i = 0; i < cnt; i++)
                {
                    float x = pr.x + Mathf.Floor(Random.value * (pr.width / cell)) * cell, y = pr.y + Mathf.Floor(Random.value * (pr.height / cell)) * cell;
                    float g = Random.value;
                    Fill(new Rect(x, y, cell, cell), new Color(g, g, g, 0.7f * noise * a));
                }
                Random.state = st;
            }
            // 모서리
            float t = Mathf.Max(2f, Mathf.Round(2f * k)), l = Mathf.Round(10f * k);
            Color cc = new Color(kc.r, kc.g, kc.b, a);
            Fill(new Rect(pr.x, pr.y, l, t), cc); Fill(new Rect(pr.x, pr.y, t, l), cc);
            Fill(new Rect(pr.xMax - l, pr.yMax - t, l, t), cc); Fill(new Rect(pr.xMax - t, pr.yMax - l, t, l), cc);
            Frame(pr, new Color(1f, 1f, 1f, 0.08f * a), 1f);
        }
    }
}
