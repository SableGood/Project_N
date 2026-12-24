using UnityEngine;

namespace ProjectN
{
    // v043 1인칭 헬멧 바이저 HUD (GrayboxHUD의 일부)
    //  - 바이저 테두리: 화면 모서리 = 헬멧 안쪽 껍데기(둥근 사각, 아래쪽이 조금 더 넓게 열림) · 밝은 테두리 · 고무 패킹 그늘 · 유리 가장자리 청록 띠
    //    · 안쪽으로 옅어지는 그늘(곡면 유리) · 왼쪽 위 비친 빛 두 줄. 640×360 절차 텍스처 한 장을 화면에 늘려 그림 (HUD 글씨는 그 위)
    //  - 바이저에 비친 정보:
    //    위 가운데 나침반 띠 (보는 방향의 수평 방위 0~359°, ±60° 창) · 마름모 = 코어(정거장 중심) · 아래 삼각 = 보스 · 창 밖이면 가장자리 꺾쇠 / 그 아래 버틴 시간
    //    조준점 둘레 왼쪽 호 = 슈트 내구도 · 오른쪽 호 = 탄창 (v055: 생명선 → 탄수·재장전·레일건 차지·절단기 게이지, 생명선은 왼쪽 아래 정거장 칸)
    //    조준점 오른쪽 아래 = 속도 · 겨눈 표적 이름·거리·체력
    //  - 슈트에 맞으면 바이저 글씨가 0.25초 흔들림 · 슈트 35% 밑이면 바이저 유리에 금 (낮을수록 진하게)
    //  - 1인칭에선 모서리 HUD(레이더·정거장 실루엣·상태창)를 바이저 안쪽으로 조금 들여 놓음 (VisorInset)
    //  - v044 설정: 바이저 테두리 끄기·옅게·진하게 (GameSettings.Visor) · 인공 수평선(조준점 둘레 호 바깥 수평 눈금, 위 = 실선 · 아래(해왕성 쪽) = 점선, 10°마다)
    public partial class GrayboxHUD
    {
        private static Texture2D visorTex, crackTex;
        private const int VisorW = 640, VisorH = 360;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetVisorStatics() { visorTex = null; crackTex = null; }

        // 1인칭이면 모서리 HUD를 안쪽으로 (px, k 곱하기 전)
        private float VisorInset => orbit != null && orbit.Eva ? 1f : 0f;   // v056 3인칭도 1인칭과 같은 자리 (시점을 바꿔도 칸이 움직이지 않게)

        private static Color Over(Color d, float r, float g, float b, float a)
        {
            if (a <= 0f) return d;
            float na = a + d.a * (1f - a);
            if (na <= 1e-5f) return d;
            float k = d.a * (1f - a);
            return new Color((r * a + d.r * k) / na, (g * a + d.g * k) / na, (b * a + d.b * k) / na, na);
        }

        // 바이저 테두리 (초평면 사각 |x/ax|^n + |y/ay|^n = 1, n 4.2 · 위 0.985 · 아래 1.06 → 모서리만 껍데기)
        private static Texture2D VisorTex()
        {
            if (visorTex != null) return visorTex;
            float A = (float)VisorW / VisorH;
            const float n = 4.2f;
            var px = new Color32[VisorW * VisorH];
            for (int j = 0; j < VisorH; j++)
            {
                float y = ((j + 0.5f) / VisorH - 0.5f) * 2f;   // 텍스처 0행 = 아래 → y 위쪽 +
                float ay = y > 0f ? 0.985f : 1.06f;
                for (int i = 0; i < VisorW; i++)
                {
                    float x = ((i + 0.5f) / VisorW - 0.5f) * 2f * A;
                    float f = Mathf.Pow(Mathf.Pow(Mathf.Abs(x / A), n) + Mathf.Pow(Mathf.Abs(y / ay), n), 1f / n);
                    var c = new Color(0f, 0f, 0f, 0f);
                    if (f < 1f)
                    {
                        float v = Mathf.Clamp01((f - 0.8f) / 0.19f);
                        c = Over(c, 0.01f, 0.02f, 0.03f, v * v * 0.32f);                      // 곡면 유리 그늘
                        if (f > 0.975f && f < 0.992f) c = Over(c, 0.45f, 0.9f, 1f, 0.16f);     // 유리 가장자리 청록 띠
                        if (f >= 0.992f) c = Over(c, 0f, 0f, 0f, 0.7f);                         // 고무 패킹 그늘
                        if (f < 0.97f && y > 0.1f && x < -0.2f)
                        {
                            float d1 = Mathf.Abs(x * 0.55f + y - 0.95f), d2 = Mathf.Abs(x * 0.55f + y - 1.18f);
                            c = Over(c, 1f, 1f, 1f, Mathf.Clamp01(1f - d1 / 0.06f) * 0.05f);   // 비친 빛
                            c = Over(c, 1f, 1f, 1f, Mathf.Clamp01(1f - d2 / 0.025f) * 0.06f);
                        }
                    }
                    else
                    {
                        c = Over(c, 0.03f, 0.04f, 0.05f, 0.93f);                                // 헬멧 안쪽 껍데기
                        if (f < 1.014f) c = Over(c, 0.3f, 0.35f, 0.4f, 0.85f);                  // 밝은 테두리
                        else if (f < 1.02f) c = Over(c, 0.12f, 0.14f, 0.17f, 0.9f);
                        else c = Over(c, 0.05f, 0.06f, 0.075f, Mathf.Clamp01((f - 1.02f) * 3f) * 0.6f);   // 바깥으로 조금 밝아지는 안감
                    }
                    px[j * VisorW + i] = c;
                }
            }
            visorTex = new Texture2D(VisorW, VisorH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "VisorFrame" };
            visorTex.SetPixels32(px);
            visorTex.Apply(false, true);
            return visorTex;
        }

        // 바이저 금: 두 곳(오른쪽 아래 · 왼쪽 위)에서 갈라져 뻗는 선 (흰 선 + 아래 어두운 선)
        private static Texture2D CrackTex()
        {
            if (crackTex != null) return crackTex;
            var px = new Color32[VisorW * VisorH];
            var rng = new System.Random(4303);
            void Plot(int x, int y, Color32 c)
            {
                if (x < 0 || y < 0 || x >= VisorW || y >= VisorH) return;
                Color32 o = px[y * VisorW + x];
                if (o.a < c.a) px[y * VisorW + x] = c;
            }
            void Branch(float x, float y, float ang, float len, int depth)
            {
                float step = 2.5f;
                int n = Mathf.Max(2, Mathf.RoundToInt(len / step));
                for (int s = 0; s < n; s++)
                {
                    ang += ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    float nx = x + Mathf.Cos(ang) * step, ny = y + Mathf.Sin(ang) * step;
                    for (int q = 0; q <= 3; q++)
                    {
                        float t = q / 3f;
                        int ix = Mathf.RoundToInt(Mathf.Lerp(x, nx, t)), iy = Mathf.RoundToInt(Mathf.Lerp(y, ny, t));
                        Plot(ix, iy - 1, new Color32(0, 0, 0, 120));
                        Plot(ix, iy, new Color32(235, 245, 255, (byte)(200 - depth * 40)));
                    }
                    x = nx; y = ny;
                    if (depth < 3 && rng.NextDouble() < 0.06) Branch(x, y, ang + ((float)rng.NextDouble() < 0.5f ? 0.7f : -0.7f), len * 0.45f, depth + 1);
                }
            }
            foreach (Vector2 o in new[] { new Vector2(VisorW * 0.78f, VisorH * 0.22f), new Vector2(VisorW * 0.16f, VisorH * 0.8f) })
            {
                int rays = 7 + rng.Next(3);
                for (int r = 0; r < rays; r++) Branch(o.x, o.y, r * Mathf.PI * 2f / rays + (float)rng.NextDouble() * 0.5f, 60f + (float)rng.NextDouble() * 90f, 0);
                // 맞은 자리 둘레 고리
                for (int a = 0; a < 90; a++)
                {
                    float t = a / 90f * Mathf.PI * 2f, rad = 7f + (float)rng.NextDouble() * 2.5f;
                    Plot(Mathf.RoundToInt(o.x + Mathf.Cos(t) * rad), Mathf.RoundToInt(o.y + Mathf.Sin(t) * rad), new Color32(235, 245, 255, 150));
                }
            }
            crackTex = new Texture2D(VisorW, VisorH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VisorCrack" };
            crackTex.SetPixels32(px);
            crackTex.Apply(false, true);
            return crackTex;
        }

        // 바이저 테두리 + 금 (다른 1인칭 HUD보다 먼저)
        private void DrawVisor(float k)
        {
            if (Event.current.type != EventType.Repaint) return;
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            float s01 = player.SuitHp / TetherPlayer.SuitMax;
            float crack = Mathf.Clamp01((0.35f - s01) / 0.35f);
            if (crack > 0f)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.35f + 0.65f * crack);
                GUI.DrawTexture(full, CrackTex(), ScaleMode.StretchToFill, true);
                GUI.color = old;
            }
            float va = GameSettings.VisorAlpha;
            if (va <= 0f) return;
            Color oc = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, va);
            GUI.DrawTexture(full, VisorTex(), ScaleMode.StretchToFill, true);
            GUI.color = oc;
        }

        // v044 인공 수평선: 보는 방향 세로면에서 고도 e°의 화면 높이 = 가운데 - (H/2)·tan(e - 시선 고도)/tan(세로 시야각/2)
        private void DrawLadder(float cx, float cy, float R, float k)
        {
            if (!GameSettings.Ladder) return;
            Vector3 f = cam.transform.forward;
            float pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            float th = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), half = Screen.height * 0.5f;
            float x0 = R * 1.1f, len = R * 0.24f, t = Mathf.Max(1f, Mathf.Round(k));
            for (int e = -80; e <= 80; e += 10)
            {
                float d = e - pitch;
                if (Mathf.Abs(d) >= 80f) continue;
                float y = cy - half * Mathf.Tan(d * Mathf.Deg2Rad) / th;
                if (Mathf.Abs(y - cy) > Screen.height * 0.4f) continue;
                bool horizon = e == 0;
                Color c = horizon ? new Color(Accent.r, Accent.g, Accent.b, 0.5f) : new Color(1f, 1f, 1f, 0.22f);
                float l = horizon ? len * 1.6f : len;
                y = Mathf.Round(y);
                for (int s = -1; s <= 1; s += 2)
                {
                    float xa = s < 0 ? cx - x0 - l : cx + x0;
                    if (e < 0)   // 아래(해왕성 쪽): 점선
                        for (float q = 0f; q < l; q += 6f * k) Fill(new Rect(Mathf.Round(xa + q), y, Mathf.Min(3f * k, l - q), t), c);
                    else Fill(new Rect(Mathf.Round(xa), y, Mathf.Round(l), t), c);
                    // 안쪽 끝 꺾임 (위 = 아래로 · 아래 = 위로, 수평선은 없음)
                    if (!horizon) Fill(new Rect(s < 0 ? Mathf.Round(xa + l - t) : Mathf.Round(xa), e > 0 ? y : y - 4f * k, t, 4f * k), c);
                    if (!horizon && e % 30 == 0) Text(new Rect(s < 0 ? xa - uL * 1.6f : xa + l + 2f * k, y - uS * 0.7f, uL * 1.5f, uS * 1.4f), Mathf.Abs(e).ToString(), tiny, c, s < 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, false);
                }
            }
        }

        // 바이저에 비친 정보 (나침반 · 슈트/생명선 호 · 속도·표적)
        private void DrawVisorInfo(float k)
        {
            float shake = Mathf.Clamp01(1f - (Time.time - player.LastSuitHitTime) / 0.25f);
            Vector2 j = shake > 0f ? new Vector2(Random.Range(-3f, 3f), Random.Range(-2f, 2f)) * k * shake : Vector2.zero;
            DrawCompass(k, j);
            float cx = Screen.width * 0.5f + j.x, cy = Screen.height * 0.5f + j.y;
            float R = Screen.height * 0.27f;
            DrawLadder(cx, cy, R, k);   // v044
            // 왼쪽 호: 슈트
            float s01 = Mathf.Clamp01(player.SuitHp / TetherPlayer.SuitMax);
            Color sc = Time.time - player.LastSuitHitTime < 0.15f ? Color.white : Color.Lerp(Threat, SelectCol, s01);
            Arc(cx, cy, R, true, s01, sc, k);
            float ax = R * 0.891f, ay = cy - R * 0.454f - uS * 1.7f;   // 호 위끝(27°) 바로 위
            Text(new Rect(cx - ax - uL * 4f, ay, uL * 8f, uS * 1.5f), $"슈트 {player.SuitHp:0}", small, sc, TextAnchor.MiddleCenter);
            if (TetherPlayer.ShieldMax > 0f)   // v064 무기고 개인 방어막 (슈트 글 위)
                Text(new Rect(cx - ax - uL * 4f, ay - uS * 1.4f, uL * 8f, uS * 1.5f), $"방어막 {player.Shield:0}", small, player.Shield > 0.5f ? new Color(0.5f, 0.85f, 1f) : Dim, TextAnchor.MiddleCenter);
            // 오른쪽 호: 탄창 (v055) — 재장전이면 주황으로 차오름 · 레일건 차지 · 절단기 게이지 · 4분의 1 밑이면 주황
            WeaponDef w = player.Weapon;
            float a01;
            Color acol = Accent;
            string atx;
            if (w.Kind == WeaponKind.Cutter)
            {
                a01 = player.Gauge / Mathf.Max(1f, w.Gauge);
                acol = player.Overheated ? Threat : w.Tracer;
                atx = player.Overheated ? "과열" : $"게이지 {player.Gauge:0}";
            }
            else if (player.Reloading)
            {
                a01 = player.Reload01;
                acol = UpCol;
                atx = $"재장전 {player.Reload01 * 100f:0}%";
            }
            else if (w.Kind == WeaponKind.Rail && player.Charge01 > 0f)
            {
                a01 = player.Charge01;
                acol = w.Tracer;
                atx = $"차지 {player.Charge01 * 100f:0}%";
            }
            else
            {
                int am = player.Ammo(player.WeaponIndex);
                a01 = w.Mag > 0 ? am / (float)w.Mag : 1f;
                if (w.Mag > 0 && am <= Mathf.Max(1, w.Mag / 4)) acol = UpCol;
                atx = $"{am} / {w.Mag}";
            }
            Arc(cx, cy, R, false, a01, acol, k);
            Text(new Rect(cx + ax - uL * 4f, ay, uL * 8f, uS * 1.5f), atx, small, acol, TextAnchor.MiddleCenter);
            // 조준점 오른쪽 아래: 표적 (v069 속도 표시 뺌)
            float tx = cx + R * 0.42f, lh = uS * 1.5f, ty = cy + R * 0.38f - lh;
            Debris a = player.AimDebris;
            if (a != null && a.Alive)
            {
                bool inRange = player.AimDist <= player.Weapon.Range;
                Color ac = a.Kind == TargetKind.Enemy ? EnemyCol : inRange ? AimOrange : Dim;
                Text(new Rect(tx, ty + lh, uL * 14f, lh), $"{a.Label} {player.AimDist:0}m" + (inRange ? "" : $" · 피해 {player.Weapon.RangeMul(player.AimDist) * 100f:0}%"), small, ac, TextAnchor.MiddleLeft);
                float bw = uL * 5f, bh = Mathf.Max(2f, 3f * k);
                Fill(new Rect(tx, ty + lh * 2f + 2f * k, bw, bh), new Color(1f, 1f, 1f, 0.15f));
                Fill(new Rect(tx, ty + lh * 2f + 2f * k, bw * a.Hp01, bh), ac);
            }
        }

        // 호 하나: 조준점 둘레 ±24°, 26칸 (아래부터 채움). left = 화면 왼쪽
        private void Arc(float cx, float cy, float R, bool left, float fill01, Color c, float k)
        {
            const int n = 26;
            float sq = Mathf.Max(2f, Mathf.Round(3f * k));
            int on = Mathf.RoundToInt(fill01 * n);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(-24f, 24f, i / (n - 1f)) * Mathf.Deg2Rad;   // 아래(-) → 위(+)
                float x = cx + (left ? -1f : 1f) * R * Mathf.Cos(a), y = cy - R * Mathf.Sin(a);
                bool lit = i < on;
                Fill(new Rect(Mathf.Round(x - sq * 0.5f), Mathf.Round(y - sq * 0.5f), sq, sq), lit ? c : new Color(1f, 1f, 1f, 0.14f));
            }
            // 양끝 꺾쇠
            float e = sq * 3f;
            for (int s = -1; s <= 1; s += 2)
            {
                float a = 27f * s * Mathf.Deg2Rad;
                float x = cx + (left ? -1f : 1f) * R * Mathf.Cos(a), y = cy - R * Mathf.Sin(a);
                Fill(new Rect(Mathf.Round(x - (left ? e : 0f)), Mathf.Round(y), e, Mathf.Max(1f, sq * 0.5f)), new Color(c.r, c.g, c.b, 0.6f));
            }
        }

        // 나침반 띠: 수평 방위 (정거장 기준 월드 +z = 0°, 시계 방향), ±60°
        private void DrawCompass(float k, Vector2 j)
        {
            float w = Mathf.Round(Screen.width * 0.34f), h = Mathf.Round(22f * k);
            float x0 = Mathf.Round((Screen.width - w) * 0.5f + j.x), y0 = Mathf.Round(12f * k + j.y);
            Vector3 f = cam.transform.forward;
            float head = Mathf.Repeat(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 360f);
            const float half = 60f;
            Fill(new Rect(x0, y0, w, h), new Color(0f, 0f, 0f, 0.28f));
            Fill(new Rect(x0, y0 + h - 1f, w, 1f), new Color(Accent.r, Accent.g, Accent.b, 0.45f));
            float t1 = Mathf.Max(1f, Mathf.Round(k));
            int start = Mathf.CeilToInt((head - half) / 10f) * 10;
            for (int a = start; a <= head + half; a += 10)
            {
                float u = (a - head) / (half * 2f) + 0.5f;
                float x = Mathf.Round(x0 + u * w);
                bool major = Mathf.RoundToInt(Mathf.Repeat(a, 360f)) % 30 == 0;
                float th = major ? h * 0.45f : h * 0.22f;
                Fill(new Rect(x, y0 + h - th, t1, th), new Color(1f, 1f, 1f, major ? 0.7f : 0.35f));
                if (major) Text(new Rect(x - uL, y0 - 1f, uL * 2f, h * 0.6f), Mathf.RoundToInt(Mathf.Repeat(a, 360f)).ToString("000"), tiny, Dim, TextAnchor.MiddleCenter, false);
            }
            // 표지: 코어 · 보스
            Mark(Bearing(station.transform.position, head), x0, y0, w, h, Good, false, k);
            foreach (Debris d in Debris.All)
                if (d is IBoss && d.Alive) { Mark(Bearing(d.transform.position, head), x0, y0, w, h, EnemyCol, true, k); break; }
            if (spawner != null && spawner.CarrierParked) Mark(Bearing(spawner.Carrier.transform.position, head), x0, y0, w, h, new Color(0.85f, 0.72f, 0.62f), true, k);   // v128 차분한 색   // v125 정박한 적 모함 (목록에 없음)
            // 가운데 현재 방위
            Rect hb = new Rect(Mathf.Round(Screen.width * 0.5f + j.x - uL * 1.6f), y0 + h + 2f * k, uL * 3.2f, uS * 1.4f);
            Fill(hb, new Color(0f, 0f, 0f, 0.45f));
            Text(hb, $"{Mathf.RoundToInt(head) % 360:000}°", small, Accent, TextAnchor.MiddleCenter, false);
            Text(new Rect(0f, hb.yMax + 1f * k, Screen.width, uS * 1.4f), $"버틴 시간 {Clock(Survived)}", tiny, Dim, TextAnchor.MiddleCenter);
        }

        private float Bearing(Vector3 p, float head)
        {
            Vector3 d = p - cam.transform.position;
            float b = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(head, b);
        }

        // 표지 (도트 글꼴에 기호가 없을 수 있어 사각으로 그림): 코어 = 마름모 · 보스 = 아래 삼각 · 창 밖이면 가장자리 꺾쇠
        private void Mark(float rel, float x0, float y0, float w, float h, Color c, bool boss, float k)
        {
            float p = Mathf.Max(1f, Mathf.Round(2f * k));
            float cy = Mathf.Round(y0 + h * 0.45f);
            if (Mathf.Abs(rel) > 60f)
            {
                float s = rel < 0f ? -1f : 1f, ex = s < 0f ? x0 - p * 4f : x0 + w + p;
                for (int i = 0; i < 4; i++) Fill(new Rect(ex + (s < 0f ? 3 - i : i) * p, cy - (3 - i) * p, p, (3 - i) * p * 2f + p), c);
                return;
            }
            float x = Mathf.Round(x0 + (rel / 120f + 0.5f) * w);
            if (boss) for (int i = 0; i < 4; i++) Fill(new Rect(x - (3 - i) * p, cy - p * 2f + i * p, (3 - i) * p * 2f + p, p), c);
            else for (int i = -2; i <= 2; i++) Fill(new Rect(x - (2 - Mathf.Abs(i)) * p, cy + i * p, (2 - Mathf.Abs(i)) * p * 2f + p, p), c);
        }
    }
}
