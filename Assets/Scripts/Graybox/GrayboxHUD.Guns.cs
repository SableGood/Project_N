using UnityEngine;

namespace ProjectN
{
    // ── v214 만든 곳마다 다른 조준점과 총 HUD (사용자 12-26) ──
    //  민수·작업용: 측량기 — 하늘색 두 호와 흰 눈금 · 주황 점 / 흰 이름판 + 빗금 · 압력계 눈금
    //  군용 실탄: 세 갈래 굵은 획 (조준하면 홀로그래픽 고리) / 건메탈 판 + 탄알 줄
    //  경쟁 기업: 주황 셰브론 + 비스듬한 획 (잠금 = 육각) / 슬레이트 판 + 크림슨 띠 · 비스듬한 칸
    //  처음 여섯과 예전 총 열은 예전 화면 그대로 (Family = None)
    public partial class GrayboxHUD
    {
        private static void Stroke(Vector2 a, Vector2 b, Color c, float t) => DotLine(a, b, c, t, 0f);

        private static void ArcLine(float cx, float cy, float r, float from, float to, Color c, float t)
        {
            int n = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(to - from) / 12f));
            Vector2 p = default;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad;
                var q = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
                if (i > 0) Stroke(p, q, c, t);
                p = q;
            }
        }

        // 꼭짓점이 조준점에 오는 셰브론 (＾)
        private static void Chevron(float cx, float cy, float s, Color c, float t)
        {
            var top = new Vector2(cx, cy);
            Stroke(top, new Vector2(cx - s, cy + s * 0.95f), c, t);
            Stroke(top, new Vector2(cx + s, cy + s * 0.95f), c, t);
        }

        // 겨눈 아군 모듈: 십자 표시와 내구도 (수리하는 총)
        private void RepairSign(float x, float cy, float k, float t, WeaponDef w)
        {
            StationSection sec = player.AimSection;
            if (sec == null || player.AimDist > w.MaxRange || sec.State == SectionState.Lost) return;
            Color rc = sec.Damaged ? Good : new Color(Good.r, Good.g, Good.b, 0.45f);
            float s = Mathf.Round(12f * k), by = cy - s * 0.5f;
            Fill(new Rect(x + s * 0.5f - t, by, t * 2f, s), rc);
            Fill(new Rect(x, cy - t, s, t * 2f), rc);
            Text(new Rect(x + s + 5f * k, by - 2f * k, 200f * k, s + 4f * k), sec.Damaged ? $"수리 {sec.Hp01 * 100f:0}%" : "수리 필요 없음", small, rc, TextAnchor.MiddleLeft);
        }

        // 조준점 → 맞힘 표시가 놓일 거리
        private float FamilyReticle(WeaponDef w, float cx, float cy, float k, float t, float sp, float ads, bool inRange)
        {
            bool aim = ads > 0.5f;
            k *= 1.35f;   // 모양이 또렷이 보이게 예전 조준점보다 조금 크게
            t = Mathf.Max(t, Mathf.Round(2f * k));
            switch (w.Family)
            {
                case GunFamily.Civil:
                {
                    Color c = inRange ? Act : GunFamilies.Sky;
                    float dot = Mathf.Max(3f, Mathf.Round((aim ? 5f : 4f) * k));
                    if (aim)   // 오픈 도트: 점 하나 + 퍼짐만큼의 짧은 호 둘
                    {
                        float r0 = Mathf.Max(12f * k, sp + 6f * k);
                        var fc = new Color(c.r, c.g, c.b, 0.6f);
                        ArcLine(cx, cy, r0, -28f, 28f, fc, t);
                        ArcLine(cx, cy, r0, 152f, 208f, fc, t);
                        Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), GunFamilies.Orange);
                        RepairSign(cx + r0 + 8f * k, cy, k, t, w);
                        return r0;
                    }
                    float r = Mathf.Round(Mathf.Max(15f * k, sp + 9f * k)), l = Mathf.Round(5f * k);
                    ArcLine(cx, cy, r, -52f, 52f, c, t);
                    ArcLine(cx, cy, r, 128f, 232f, c, t);
                    Color wh = GunFamilies.White;
                    Fill(new Rect(cx - t * 0.5f, cy - r - l * 0.5f, t, l), wh);
                    Fill(new Rect(cx - t * 0.5f, cy + r - l * 0.5f, t, l), wh);
                    Fill(new Rect(cx - r - l, cy - t * 0.5f, l, t), wh);
                    Fill(new Rect(cx + r, cy - t * 0.5f, l, t), wh);
                    Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), GunFamilies.Orange);
                    RepairSign(cx + r + 12f * k, cy, k, t, w);
                    return r;
                }
                case GunFamily.Army:
                {
                    if (w.Seeker) return SeekerReticle(w, cx, cy, k, t, aim);   // v226
                    Color c = inRange ? Act : GunFamilies.Steel;
                    float dot = Mathf.Max(2f, Mathf.Round(3f * k)), T2 = Mathf.Round(t * 2f);
                    if (aim)   // 홀로그래픽: 큰 고리 + 눈금 넷 + 점
                    {
                        Color h = GunFamilies.Holo;
                        float R = Mathf.Max(18f * k, sp + 6f * k), l = Mathf.Round(5f * k);
                        Poly(cx, cy, R, 28, 0f, h, t, 0f);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Fill(new Rect(cx - t * 0.5f, s < 0 ? cy - R - l : cy + R, t, l), h);
                            Fill(new Rect(s < 0 ? cx - R - l : cx + R, cy - t * 0.5f, l, t), h);
                        }
                        Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), h);
                        return R;
                    }
                    if (w.LineHalf > 0f)   // 덕빌: 산탄이 퍼지는 줄 [ - - · - - ]
                    {
                        float L = Mathf.Max(26f * k, SpreadPx(w.LineHalf)), e = Mathf.Round(8f * k), hook = Mathf.Round(6f * k);
                        bool ver = TetherPlayer.LineVertical;
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Fill(ver ? new Rect(cx - e, cy + s * L - T2 * 0.5f, e * 2f, T2) : new Rect(cx + s * L - T2 * 0.5f, cy - e, T2, e * 2f), c);
                            for (int q = -1; q <= 1; q += 2)
                                Fill(ver ? new Rect(cx + q * e - T2 * 0.5f, s < 0 ? cy - L : cy + L - hook, T2, hook) : new Rect(s < 0 ? cx - L : cx + L - hook, cy + q * e - T2 * 0.5f, hook, T2), c);
                            for (int i = 1; i <= 3; i++)
                            {
                                float d = Mathf.Round(L * i / 4f) * s, m = Mathf.Round((i == 2 ? 3f : 2f) * k);
                                Fill(ver ? new Rect(cx - m, cy + d - t * 0.5f, m * 2f, t) : new Rect(cx + d - t * 0.5f, cy - m, t, m * 2f), c);
                            }
                        }
                        Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), c);
                        return 14f * k;
                    }
                    // 세 갈래: 안쪽 가는 획 + 바깥 굵은 획 (위는 비움)
                    float g = Mathf.Round(7f * k + sp), a = Mathf.Round(6f * k), b = Mathf.Round(9f * k);
                    Fill(new Rect(cx - g - a, cy - t * 0.5f, a, t), c);
                    Fill(new Rect(cx - g - a - b, cy - T2 * 0.5f, b, T2), c);
                    Fill(new Rect(cx + g, cy - t * 0.5f, a, t), c);
                    Fill(new Rect(cx + g + a, cy - T2 * 0.5f, b, T2), c);
                    Fill(new Rect(cx - t * 0.5f, cy + g, t, a), c);
                    Fill(new Rect(cx - T2 * 0.5f, cy + g + a, T2, b), c);
                    Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), c);
                    return g + a;
                }
                default:
                {
                    Color c = inRange ? Threat : GunFamilies.Amber;
                    float T2 = Mathf.Max(2f, Mathf.Round(t * 1.5f)), s = Mathf.Round((aim ? 7f : 10f) * k);
                    Chevron(cx, cy, s, c, T2);
                    if (aim)
                    {
                        float d = Mathf.Max(2f, Mathf.Round(3f * k));
                        Fill(new Rect(cx - d * 0.5f, cy + s * 1.7f, d, d), c);
                    }
                    // 양옆: 퍼짐만큼 벌어지는 비스듬한 획 · 릴레이 = 곧은 두 레일
                    float g = Mathf.Round((aim ? 14f : 18f) * k + sp), h = Mathf.Round((aim ? 5f : 8f) * k), sl = w.Beam ? 0f : Mathf.Round(4f * k);
                    var side = new Color(c.r, c.g, c.b, aim ? 0.7f : 0.95f);
                    Stroke(new Vector2(cx - g - sl, cy + h), new Vector2(cx - g + sl, cy - h), side, t);
                    Stroke(new Vector2(cx + g + sl, cy + h), new Vector2(cx + g - sl, cy - h), side, t);
                    if (w.Beam)
                    {
                        Stroke(new Vector2(cx - g - 4f * k, cy + h * 0.5f), new Vector2(cx - g - 4f * k, cy - h * 0.5f), side, t);
                        Stroke(new Vector2(cx + g + 4f * k, cy + h * 0.5f), new Vector2(cx + g + 4f * k, cy - h * 0.5f), side, t);
                        StationSection fs = player.AimSection;
                        if (fs != null && player.AimDist <= w.MaxRange && fs.State != SectionState.Lost) T((cx + g + 10f * k) / P, cy / P - 4f, fs.Fed ? "급전 중" : "비상 급전", p7, fs.Fed ? Act : Ivory);
                    }
                    if (w.LockMax > 0) LockHex(w, cx, cy, k, t);
                    return g;
                }
            }
        }

        // v226 브레이커: 유도 로켓 전용 — 소총 조준점과 다름
        //  평소 = 네모 추적창 (적이 들어오면 창이 그 적에게 날아가 조여들고 · 잠기면 마름모로 바뀜) / 조준 = 조준점 유도 (쏜 로켓마다 표시와 조준점까지 점선)
        private float SeekerReticle(WeaponDef w, float cx, float cy, float k, float t, bool aim)
        {
            Color st = GunFamilies.Steel, holo = GunFamilies.Holo;
            float dot = Mathf.Max(3f, Mathf.Round(3f * k));
            int fly = 0;
            foreach (PlayerShot s in PlayerShot.Live)
            {
                if (s == null || s.Owner != player || !ScreenOf(s.At, out Vector2 sp)) continue;
                fly++;
                Color rc = aim ? holo : Act;
                float q = Mathf.Round(5f * k);
                var to = aim ? new Vector2(cx, cy) : s.Target != null && ScreenOf(At(s.Target), out Vector2 tp) ? tp : sp;
                float d = Vector2.Distance(sp, to);
                if (d < 22f * k) continue;   // 조준점에 붙은 로켓은 가리지 않음
                Vector2 v = (to - sp) / d, n = new Vector2(-v.y, v.x);
                Stroke(sp + v * q * 1.4f, sp - v * q + n * q, rc, t);   // 나는 쪽을 가리키는 세모
                Stroke(sp + v * q * 1.4f, sp - v * q - n * q, rc, t);
                Stroke(sp - v * q + n * q, sp - v * q - n * q, rc, t);
                DotLine(sp + v * q * 3f, to - v * 13f * k, new Color(rc.r, rc.g, rc.b, 0.5f), t, t * 5f);
            }
            if (aim)
            {
                // 조준점 유도: 가운데 점 + 안쪽을 가리키는 네 획 + 끊어진 고리
                float R = Mathf.Round(20f * k), a = Mathf.Round(7f * k), b = Mathf.Round(12f * k);
                for (int i = 0; i < 4; i++)
                {
                    float an = (45f + i * 90f) * Mathf.Deg2Rad;
                    var v = new Vector2(Mathf.Cos(an), Mathf.Sin(an));
                    Stroke(new Vector2(cx, cy) + v * a, new Vector2(cx, cy) + v * b, holo, t);
                    ArcLine(cx, cy, R, i * 90f - 24f, i * 90f + 24f, new Color(holo.r, holo.g, holo.b, 0.75f), t);
                }
                Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), holo);
                T(cx / P, (cy + R) / P + 6f, fly > 0 ? $"유도 {fly}" : "조준점 유도", p7, fly > 0 ? Act : Soft, 1);
                return R;
            }
            float G = Mathf.Round(24f * k);
            Debris g = player.SeekTarget;
            Fill(new Rect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot), g != null ? Act : st);
            // 추적창 (늘 그 자리): 좌우 위아래 짧은 눈금
            var gate = player.SeekLocked ? Act : new Color(st.r, st.g, st.b, g != null ? 0.45f : 0.95f);
            Corners(new Rect(cx - G, cy - G, G * 2f, G * 2f), gate, t, Mathf.Round(8f * k));
            float m = Mathf.Round(5f * k);
            Fill(new Rect(cx - G - m, cy - t * 0.5f, m, t), gate); Fill(new Rect(cx + G, cy - t * 0.5f, m, t), gate);
            if (g == null || !ScreenOf(At(g), out Vector2 at)) return G * 0.6f;
            // 창 하나가 떨어져 나가 적에게 붙음
            float u = Mathf.Clamp01(player.Seek01), e = 1f - (1f - u) * (1f - u) * (1f - u);
            Vector2 p = Vector2.Lerp(new Vector2(cx, cy), at, Mathf.Clamp01(e * 1.25f));
            float dist = Vector3.Distance(cam.transform.position, At(g));
            float fit = Mathf.Clamp(SpreadPx(Mathf.Atan2(g.Size * 0.6f, Mathf.Max(1f, dist)) * Mathf.Rad2Deg), 10f * k, 22f * k), h = Mathf.Round(Mathf.Lerp(G, fit, e));
            if (player.SeekLocked)
            {
                float d2 = h * 1.25f;
                Color lc = Threat;
                for (int i = 0; i < 4; i++)   // 마름모: 네 꼭짓점만 굵게
                {
                    float an = i * 90f * Mathf.Deg2Rad;
                    Vector2 v = new Vector2(Mathf.Cos(an), Mathf.Sin(an)), n = new Vector2(-v.y, v.x), tip = p + v * d2;
                    float l = d2 * 0.42f;
                    Stroke(tip, tip + (-v + n).normalized * l, lc, t);
                    Stroke(tip, tip + (-v - n).normalized * l, lc, t);
                }
                T(cx / P, (cy + G) / P + 5f, "잠김", p7, Act, 1);   // 이름과 거리는 적 표시에 이미 있음
            }
            else Corners(new Rect(p.x - h, p.y - h, h * 2f, h * 2f), Act, t, Mathf.Round(h * 0.45f));
            return G * 0.6f;
        }

        // 살보: 우클릭을 누르는 동안 육각 잠금 원 · 잠근 적 = 마주 보는 셰브론 둘
        private void LockHex(WeaponDef w, float cx, float cy, float k, float t)
        {
            Color c = GunFamilies.Amber;
            int n = player.SwarmLocks.Count;
            foreach (Debris q in player.SwarmLocks)
            {
                if (q == null || !ScreenOf(At(q), out Vector2 lp)) continue;
                float g = 13f * k, s = 6f * k;
                for (int d = -1; d <= 1; d += 2)
                {
                    var tip = new Vector2(lp.x + d * g, lp.y);
                    Stroke(tip, new Vector2(tip.x + d * s, tip.y - s), Threat, t);
                    Stroke(tip, new Vector2(tip.x + d * s, tip.y + s), Threat, t);
                }
            }
            if (!player.SwarmHold && n == 0) return;
            float r = SpreadPx(w.LockCone);
            Poly(cx, cy, r, 6, 0f, new Color(c.r, c.g, c.b, n > 0 ? 0.9f : 0.5f), t, t * 3f);
            float ty = (cy + r * 0.87f) / P + 6f;
            if (n > 0) T(cx / P, ty, player.SwarmHold ? $"{n} / {w.LockMax}  떼면 발사" : $"{n}", p9, Act, 1);
            else T(cx / P, ty, "잠글 적을 원 안에", p7, Soft, 1);
            BoxU(cx / P - 20f, ty + 13f, 40f * player.SwarmNext01, 1f, Act);
        }

        // ── 조준점 오른쪽 호 (탄 · 게이지) ──
        private void FamilyArc(GunFamily f, float cx, float cy, float R, float v, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            int n = f == GunFamily.Civil ? 11 : f == GunFamily.Army ? 24 : 13;
            float r = R / P;
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f), a = Mathf.Lerp(25f, -25f, u) * Mathf.Deg2Rad;   // 아래 → 위
                float x = Mathf.Round(cx / P + Mathf.Cos(a) * r), y = Mathf.Round(cy / P + Mathf.Sin(a) * r);
                bool on = v > 0f && u <= Mathf.Max(0.001f, v) + 1e-3f;
                if (f == GunFamily.Civil)   // 압력계 눈금: 다섯 칸마다 길게
                {
                    float l = i % 5 == 0 ? 7f : 4f;
                    BoxU(x - l, y, l, 1f, on ? (c == Ivory ? GunFamilies.White : c) : new Color(Ivory.r, Ivory.g, Ivory.b, 0.25f));
                    if (on && i % 5 == 0) BoxU(x + 1f, y, 1f, 1f, GunFamilies.Sky);
                }
                else if (f == GunFamily.Army)   // 쌓인 탄
                {
                    BoxU(x - 6f, y, 5f, 2f, on ? (c == Ivory ? GunFamilies.Steel : c) : new Color(Ivory.r, Ivory.g, Ivory.b, 0.16f));
                    if (on) BoxU(x - 7f, y, 1f, 1f, new Color(1f, 0.72f, 0.4f));
                }
                else   // 비스듬한 칸
                {
                    Color q = on ? (c == Ivory ? GunFamilies.Amber : c) : new Color(Ivory.r, Ivory.g, Ivory.b, 0.18f);
                    for (int j = 0; j < 3; j++) BoxU(x - 6f + j, y + 1f - j, 5f, 1f, q);
                }
            }
        }

        // ── 오른쪽 아래 이름판 (칸 위) → 높이 ──
        private const float FamHead = 25f;
        private void FamilyPlate(GunFamily f, float x, float y, float w, string title, string num, string unit, float bar, Color c)
        {
            bool warn = c != Ivory;
            if (f == GunFamily.Civil)
            {
                BoxU(x, y, w, FamHead - 7f, GunFamilies.White);
                for (int j = 0; j < 18; j++)   // 왼쪽 빗금
                    for (int i = 0; i < 12; i++)
                        if (((i + j) / 3 & 1) == 0) BoxU(x + i, y + j, 1f, 1f, GunFamilies.Orange);
                var ink = new Color(0.1f, 0.14f, 0.2f);
                float rx = x + w - 4f, nw = 0f;
                if (!string.IsNullOrEmpty(unit)) nw += T(rx, y + 5f, unit, p7, new Color(0.3f, 0.38f, 0.48f), 2, false) + 4f;
                if (!string.IsNullOrEmpty(num)) nw += Num(rx - nw, y + 14f, num, false, warn ? new Color(0.82f, 0.26f, 0.06f) : ink, 2, false);
                NameIn(x + 16f, y + 4f, w - 22f - nw, title, ink, false);
                // 눈금 막대: 하늘색
                float by = y + FamHead - 5f;
                BoxU(x, by, w, 2f, new Color(GunFamilies.Sky.r, GunFamilies.Sky.g, GunFamilies.Sky.b, 0.25f));
                BoxU(x, by, Mathf.Round(w * Mathf.Clamp01(bar)), 2f, warn ? c : GunFamilies.Sky);
                for (int i = 0; i <= 10; i++) BoxU(x + Mathf.Round((w - 1f) * i / 10f), by - (i % 5 == 0 ? 1f : 0f), 1f, i % 5 == 0 ? 4f : 2f, i % 5 == 0 ? GunFamilies.White : new Color(0.04f, 0.06f, 0.1f, 0.8f));
            }
            else if (f == GunFamily.Army)
            {
                BoxU(x, y, w, FamHead - 7f, GunFamilies.Metal);
                BoxU(x, y, w, 1f, new Color(0.55f, 0.57f, 0.59f));
                BoxU(x, y + FamHead - 8f, w, 1f, new Color(0.2f, 0.215f, 0.23f));
                for (int i = 0; i < 4; i++) BoxU(i % 2 == 0 ? x + 2f : x + w - 4f, i < 2 ? y + 3f : y + FamHead - 12f, 2f, 2f, new Color(0.17f, 0.185f, 0.2f));   // 못
                float rx = x + w - 7f, nw = 0f;
                if (!string.IsNullOrEmpty(unit)) nw += T(rx, y + 5f, unit, p7, new Color(0.8f, 0.82f, 0.83f), 2) + 4f;
                if (!string.IsNullOrEmpty(num)) nw += Num(rx - nw, y + 14f, num, false, warn ? c : Ivory, 2);
                NameIn(x + 8f, y + 4f, w - 18f - nw, title, Ivory, true);
                // 탄알 줄
                int n = Mathf.Clamp(player.Weapon.Mag, 1, 40);
                float st = Mathf.Min(6f, w / n), by = y + FamHead - 6f;
                int full = Mathf.CeilToInt(n * Mathf.Clamp01(bar) - 1e-3f);
                for (int i = 0; i < n; i++)
                {
                    float bx = x + Mathf.Floor(i * st), bw = Mathf.Max(1f, Mathf.Floor(st) - 1f);
                    BoxU(bx, by + 1f, bw, 3f, i < full ? warn ? c : GunFamilies.Steel : new Color(1f, 1f, 1f, 0.12f));
                    if (i < full) BoxU(bx, by, bw, 1f, new Color(1f, 0.7f, 0.38f));
                }
            }
            else
            {
                const float H = 18f;
                for (int j = 0; j < H; j++)   // 오른쪽이 비스듬히 잘린 판
                {
                    float cut = Mathf.Floor((H - 1f - j) * 0.5f);
                    BoxU(x, y + j, w - 12f + cut, 1f, GunFamilies.Slate);
                    BoxU(x + w - 9f + cut, y + j, 4f, 1f, GunFamilies.Crimson);
                }
                BoxU(x, y, 3f, H, GunFamilies.Crimson);
                float rx = x + w - 15f, nw = 0f;
                if (!string.IsNullOrEmpty(unit)) nw += T(rx, y + 5f, unit, p7, Soft, 2) + 4f;
                if (!string.IsNullOrEmpty(num)) nw += Num(rx - nw, y + 14f, num, false, warn ? c : GunFamilies.Amber, 2);
                NameIn(x + 8f, y + 4f, w - 26f - nw, title, Ivory, true);
                // 비스듬한 칸 스물
                const int N = 20;
                float st = Mathf.Floor((w - 3f) / N), by = y + FamHead - 6f;
                int full = Mathf.CeilToInt(N * Mathf.Clamp01(bar) - 1e-3f);
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < 3; j++) BoxU(x + i * st + (2 - j), by + j + 1f, st - 2f, 1f, i < full ? warn ? c : GunFamilies.Amber : new Color(1f, 1f, 1f, 0.12f));
            }
        }

        private void NameIn(float x, float y, float w, string s, Color c, bool shadow)
        {
            GUIStyle st = WU(p9, s) <= w ? p9 : p7;
            if (WU(st, s) > w) { int i = s.IndexOf(' '); if (i > 0) s = s.Substring(0, i); }   // '덕빌 특수 산탄총' → '덕빌'
            T(x, y + (st == p7 ? 2f : 0f), s, st, c, 0, shadow);
        }

        // ── 무기 목록: [새 화기 18] [기존 화기 10] 탭 + 계열별 묶음 (v224 모델을 새로 만든 기본 여섯도 새 화기로) ──
        private int gunTab = -1;   // -1 = 지금 고른 무기에 맞춤 · 0 = 새 화기 · 1 = 기존
        private int gunTabFor = -1;
        private const float GunTabH = 18f;

        private void GunTabs(float x, float y, float w, int sel)
        {
            if (gunTab < 0 || gunTabFor < 0) { gunTab = GunFamilies.IsNew(WeaponDefs.All[sel]) ? 0 : 1; gunTabFor = sel; }
            string[] names = { $"새 화기 {GunFamilies.NewCount}", $"기존 화기 {GunFamilies.List(GunFamily.None).Length}" };
            float tx = x;
            for (int i = 0; i < 2; i++)
            {
                float tw = WU(p9, names[i]) + 14f;
                Rect r = RU(tx, y, tw, GunTabH - 2f);
                bool on = gunTab == i, hv = !on && r.Contains(Event.current.mousePosition);
                if (hv && Event.current.type == EventType.Repaint) hoverBtn = r;
                T(tx + tw * 0.5f, y + 2f, names[i], p9, on ? Act : hv ? Ivory : Soft, 1);
                if (on) BoxU(tx + 5f, y + GunTabH - 4f, tw - 10f, 1f, Act);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !on) { gunTab = i; Sfx.Play("ui.click"); }
                tx += tw + 4f;
            }
        }

        private void FamilyMark(float x, float y, float w, GunFamily f)
        {
            Color a = f == GunFamily.Civil ? GunFamilies.Sky : f == GunFamily.Army ? GunFamilies.Steel : GunFamilies.Crimson, b2 = f == GunFamily.Civil ? GunFamilies.Orange : f == GunFamily.Army ? GunFamilies.Metal : GunFamilies.Amber;
            BoxU(x, y, w, 5f, a);
            BoxU(x, y + 5f, w, 3f, b2);
        }

        // 계열 머리: 작은 색 표시 + 이름
        private void FamilyLabel(float x, float y, float w, GunFamily f)
        {
            if (f == GunFamily.Civil) { BoxU(x, y + 2f, 3f, 7f, GunFamilies.White); BoxU(x + 3f, y + 2f, 3f, 7f, GunFamilies.Sky); BoxU(x + 6f, y + 2f, 3f, 7f, GunFamilies.Orange); }
            else if (f == GunFamily.Army) { BoxU(x, y + 2f, 9f, 7f, GunFamilies.Metal); BoxU(x, y + 2f, 9f, 1f, GunFamilies.Steel); }
            else if (f == GunFamily.None) { BoxU(x, y + 2f, 9f, 7f, new Color(0.62f, 0.62f, 0.58f)); BoxU(x, y + 7f, 9f, 2f, GunFamilies.Orange); }
            else { BoxU(x, y + 2f, 6f, 7f, new Color(0.34f, 0.38f, 0.45f)); BoxU(x + 6f, y + 2f, 3f, 7f, GunFamilies.Crimson); }
            float tw = T(x + 13f, y + 1f, GunFamilies.Name(f), p9, Ivory);
            BoxU(x + 17f + tw, y + 6f, w - 17f - tw, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.16f));
        }
    }
}
