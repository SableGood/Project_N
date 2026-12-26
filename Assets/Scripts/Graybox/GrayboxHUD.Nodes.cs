using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v178 작전 창: 작은 작전의 그림 넷 (정거장 형태 · 제약 · 덤 · 목표) + v181 별 ──
    //  형태 그림 = 위에서 본 정거장 도트 (StationForm마다 하나) · 나머지는 규칙에서 그림을 고름 → 노드를 더해도 여기는 거의 안 바뀜
    public partial class GrayboxHUD
    {
        private static MapNode[] Set(string prefix, MapNode boss)
        {
            var l = new List<MapNode>();
            foreach (StageDef d in StageNodes.All)
                if (d.Id.StartsWith(prefix, System.StringComparison.Ordinal))
                    l.Add(new MapNode { Id = d.Id, Name = d.Place, Title = d.Place, Mode = "작은 작전", Open = true, Time = d.Time, Steps = d.Texts, Foes = d.Foes, Reward = $"보너스 He-3 {d.Bonus}", Sub = true });
            l.Add(boss);
            return l.ToArray();
        }

        // 행성마다 도는 규칙 한 줄 (작전 창 맨 위)
        private static string PlanetRule(string id) => id == "jupiter" ? "70초마다 방사선 폭풍" : id == "saturn" ? "고리 파편이 쏟아짐" : id == "uranus" ? "예고 8초 · 레이더 60%" : id == "pluto" ? "예고 10초" : "환경 규칙 없음";

        // ── 별 ──
        private static void StarGem(Vector2 c, float s, bool on, Color col)
        {
            s = Mathf.Max(3f, Mathf.Round(s));
            for (float i = 0f; i < s; i++)
            {
                float h = i + 1f;
                if (on) { Fill(new Rect(c.x - h, c.y - s + i, h * 2f, 1f), col); Fill(new Rect(c.x - h, c.y + s - i - 1f, h * 2f, 1f), col); }
                else
                {
                    const float w = 2f;
                    Fill(new Rect(c.x - h, c.y - s + i, w, 1f), col); Fill(new Rect(c.x + h - w, c.y - s + i, w, 1f), col);
                    Fill(new Rect(c.x - h, c.y + s - i - 1f, w, 1f), col); Fill(new Rect(c.x + h - w, c.y + s - i - 1f, w, 1f), col);
                }
            }
        }
        private static readonly Color StarOff = new Color(0.42f, 0.46f, 0.54f);
        private static void StarRow(Vector2 c, string id, float s, float gap)
        {
            int b = NodeStars.Get(id);
            for (int i = 0; i < 3; i++) StarGem(new Vector2(c.x + (i - 1) * gap, c.y), s, (b >> i & 1) != 0, (b >> i & 1) != 0 ? Act : StarOff);
        }

        // ── 정거장 형태 (위에서 본 도트 그림) ──
        private static readonly Dictionary<StationForm, Texture2D> formTex = new Dictionary<StationForm, Texture2D>();
        private const int FormN = 132;
        private static Texture2D FormImg(StationForm f)
        {
            if (formTex.TryGetValue(f, out Texture2D tx) && tx != null) return tx;
            var px = new Color32[FormN * FormN];
            Color32 steel = new Color32(122, 128, 140, 255), max = new Color32(198, 192, 178, 255), hurt = new Color32(92, 64, 66, 255), dark = new Color32(52, 58, 74, 255), edge = new Color32(16, 20, 36, 255), navy = new Color32(32, 46, 92, 255), red = new Color32(255, 92, 80, 255), or = new Color32(255, 122, 46, 255), ghost = new Color32(120, 130, 152, 255), pale = new Color32(168, 164, 152, 255);
            const int C = FormN / 2;
            void D(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < FormN && y < FormN) px[(FormN - 1 - y) * FormN + x] = c; }
            void B(int x0, int y0, int x1, int y1, Color32 c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) D(x, y, c); }
            void L(float x0, float y0, float x1, float y1, int w, Color32 c)
            {
                int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))) + 1;
                for (int i = 0; i <= n; i++) { int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)n)), y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, i / (float)n)); B(x - w / 2, y - w / 2, x - w / 2 + w - 1, y - w / 2 + w - 1, c); }
            }
            void Oct(int x, int y, float r, Color32 fill, Color32 line, bool dash = false)
            {
                int R = Mathf.CeilToInt(r);
                for (int j = -R; j <= R; j++)
                    for (int i = -R; i <= R; i++)
                    {
                        float m = Mathf.Max(Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)), (Mathf.Abs(i) + Mathf.Abs(j)) * 0.7071f);
                        if (m > r) continue;
                        bool rim = m > r - 1.2f;
                        if (dash) { if (rim && (i + j & 3) == 0) D(x + i, y + j, line); }
                        else D(x + i, y + j, rim ? line : fill);
                    }
            }
            // 0 빈 자리 · 1 보통 · 2 최고 단계 · 3 부서짐
            void Mod(int x, int y, int t, bool h)
            {
                int w = h ? 7 : 5, v = h ? 5 : 7;
                if (t == 0)
                {
                    for (int i = -w; i <= w; i += 3) { D(x + i, y - v, ghost); D(x + i, y + v, ghost); }
                    for (int i = -v; i <= v; i += 3) { D(x - w, y + i, ghost); D(x + w, y + i, ghost); }
                    return;
                }
                B(x - w, y - v, x + w, y + v, edge);
                B(x - w + 1, y - v + 1, x + w - 1, y + v - 1, t == 1 ? steel : t == 2 ? max : hurt);
                B(x - w + 2, y - 1, x + w - 2, y + 1, t == 3 ? new Color32(56, 24, 28, 255) : navy);
                if (t == 2) B(x - 1, y - v + 2, x + 1, y + v - 2, or);
                if (t == 3) { L(x - 4, y - 4, x + 4, y + 4, 1, red); L(x + 4, y - 4, x - 4, y + 4, 1, red); }
            }
            void Arm(int dx, int dy, int n, int rest, bool pods, int first)
            {
                for (int i = 0; i < n; i++)
                {
                    int q = 19 + 17 * i, x = C + dx * q, y = C + dy * q;
                    Mod(x, y, i == 0 ? first : rest, dx != 0);
                    if (pods && i >= 1) for (int s = -1; s <= 1; s += 2) Mod(x + dy * s * 14, y + dx * s * 14, rest, dx == 0);
                }
            }
            void Gun(int x, int y, float sx, float sy)
            {
                Oct(x, y, 8f, new Color32(150, 146, 136, 255), edge);
                float n = Mathf.Sqrt(sx * sx + sy * sy);
                sx /= n; sy /= n;
                for (int o = -2; o <= 2; o += 4) L(x - o * sy, y + o * sx, x + sx * 17f - o * sy, y + sy * 17f + o * sx, 1, new Color32(232, 226, 212, 255));
                B(x - 1, y - 1, x + 1, y + 1, or);
            }
            void Big(int sx, int sy, int t)   // 0 빈 자리 · 1 대형 모듈 · 2 대형 포탑 · 3 격납고
            {
                int x = C + sx * 25, y = C + sy * 25;
                L(C + sx * 8, C + sy * 8, x, y, 3, dark);
                if (t == 0) Oct(x, y, 10f, dark, ghost, true);
                else if (t == 2) Gun(x, y, sx, sy);
                else if (t == 3) { B(x - 15, y - 10, x + 15, y + 10, edge); B(x - 14, y - 9, x + 14, y + 9, max); B(x - 11, y - 5, x + 11, y + 5, navy); for (int i = -9; i <= 9; i += 6) B(x + i, y - 1, x + i + 2, y + 1, or); }
                else { Oct(x, y, 10f, new Color32(104, 110, 124, 255), edge); Oct(x, y, 4f, navy, edge); }
            }
            switch (f)
            {
                case StationForm.Line: Arm(1, 0, 3, 0, true, 1); Arm(-1, 0, 3, 0, true, 1); Mod(C - 36, C, 1, true); break;
                case StationForm.Small: Big(-1, 1, 0); Big(1, -1, 0); Arm(1, 0, 1, 2, false, 2); Arm(-1, 0, 1, 2, false, 2); Arm(0, -1, 1, 2, false, 2); Arm(0, 1, 1, 2, false, 2); break;
                case StationForm.Broken: Arm(1, 0, 3, 3, true, 1); Arm(-1, 0, 2, 1, false, 3); Arm(0, -1, 3, 3, false, 1); Arm(0, 1, 2, 3, false, 3); break;
                case StationForm.Guns: Big(-1, 1, 2); Big(1, -1, 2); Arm(1, 0, 1, 1, false, 1); Arm(-1, 0, 1, 1, false, 1); Arm(0, 1, 1, 1, false, 1); break;
                case StationForm.Hangars: Big(-1, 1, 3); Big(1, -1, 1); Arm(1, 0, 1, 1, false, 1); Arm(-1, 0, 1, 1, false, 1); Arm(0, 1, 1, 1, false, 1); Arm(0, -1, 1, 0, false, 0); break;
                case StationForm.Full: Big(-1, 1, 0); Big(1, -1, 1); Arm(1, 0, 3, 2, true, 2); Arm(-1, 0, 3, 2, true, 2); Arm(0, -1, 3, 2, true, 2); Arm(0, 1, 3, 2, true, 2); break;
                default: Big(-1, 1, 0); Big(1, -1, 0); Arm(1, 0, 3, 0, true, 1); Arm(-1, 0, 3, 0, true, 0); Arm(0, -1, 3, 0, true, 1); Arm(0, 1, 3, 0, true, 1); break;
            }
            Oct(C, C, 11f, pale, edge);
            Oct(C, C, 7f, new Color32(92, 60, 44, 255), edge);
            if (f == StationForm.Guns || f == StationForm.Full) Gun(C, C, 0f, -1f); else B(C - 1, C - 1, C + 1, C + 1, or);
            tx = new Texture2D(FormN, FormN, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Form_" + f };
            tx.SetPixels32(px);
            tx.Apply(false, true);
            formTex[f] = tx;
            return tx;
        }

        // 도트 배수에 맞춘 크기로 (격자가 고르게)
        private static void FormPic(Vector2 c, float want, StationForm f, float a = 1f)
        {
            float s = Mathf.Max(1f, Mathf.Floor(want / FormN)) * FormN;
            if (s > want) s = want;
            Color o = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(new Rect(Mathf.Round(c.x - s * 0.5f), Mathf.Round(c.y - s * 0.5f), s, s), FormImg(f));
            GUI.color = o;
        }

        private static void Cross(Vector2 c, float s, float t) { s *= 0.5f; Seg(new Vector2(c.x - s, c.y - s), new Vector2(c.x + s, c.y + s), Threat, t); Seg(new Vector2(c.x + s, c.y - s), new Vector2(c.x - s, c.y + s), Threat, t); }
        private static void Plus(Vector2 c, float s, Color col) { float w = Mathf.Max(3f, Mathf.Round(s * 0.26f)); Fill(new Rect(c.x - s * 0.5f, c.y - w * 0.5f, s, w), col); Fill(new Rect(c.x - w * 0.5f, c.y - s * 0.5f, w, s), col); }
        private static void Pic01(Texture t, Vector2 c, float s, float a = 1f)
        {
            if (t == null) return;
            Color o = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            PixelRender.DrawImage(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), t);
            GUI.color = o;
        }
        private static void Bar01(Vector2 c, float w, float h, float v, Color col) { Fill(new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h), new Color(1f, 1f, 1f, 0.16f)); Fill(new Rect(c.x - w * 0.5f, c.y - h * 0.5f, Mathf.Round(w * Mathf.Clamp01(v)), h), col); }
        // 큰 숫자 (가운데 정렬 · 화면 px 자리)
        private void BigNum(Vector2 c, string s, Color col) => Num(c.x / P, c.y / P + UiPixels.BigCap * 0.5f, s, true, col, 1);

        // ── 작은 작전의 그림 넷 ──
        private void SubArt(Rect r, StageDef d, int step, float k)
        {
            Rect full = r;
            r = ArtFit(r);
            Vector2 P(float u, float v) => new Vector2(r.x + r.width * u, r.y + r.height * v);
            float h = r.height, t = Mathf.Max(2f, Mathf.Round(4f * k)), now = Time.unscaledTime;
            Texture M(ModuleType m) => TechIcons.ForModule(m);
            if (step == 0) { FormPic(full.center, Mathf.Min(full.width, full.height), d.Form); return; }
            if (step == 3)
            {
                float u = Mathf.Repeat(now * 0.12f, 1.15f);
                switch (d.Goal)
                {
                    case NodeGoal.Mine:
                        BigNum(P(0.5f, 0.42f), Mathf.RoundToInt(Mathf.Clamp01(u) * d.Count).ToString("N0"), Ivory);
                        Bar01(P(0.5f, 0.68f), r.width * 0.62f, 10f * k, u, Act);
                        break;
                    case NodeGoal.Hunt:
                        Img("EN04", P(0.36f + 0.05f * Mathf.Sin(now * 0.7f), 0.5f), h * 0.86f);
                        Lock(P(0.36f + 0.05f * Mathf.Sin(now * 0.7f), 0.5f), h * 0.74f, BossCol, t * 0.8f);
                        BigNum(P(0.8f, 0.5f), "×" + d.Count, Ivory);
                        break;
                    case NodeGoal.Break:
                        Img("EN08", P(0.34f, 0.5f), h * 0.86f);
                        Shots(P(0.02f, 0.96f), P(0.26f, 0.6f), ShotCol, t * 0.8f, 3);
                        BigNum(P(0.8f, 0.5f), "×" + d.Count, Ivory);
                        break;
                    default:
                        BigNum(P(0.5f, 0.42f), Clock(d.Length * (1f - Mathf.Clamp01(u))), Ivory);
                        Bar01(P(0.5f, 0.68f), r.width * 0.62f, 10f * k, u, Act);
                        break;
                }
                return;
            }
            if (step == 1)   // 제약
            {
                Vector2 c = P(0.5f, 0.52f);
                float s = h * 0.72f;
                if (d.No(Ban.Build)) { Img("TR010", c, s, 0.75f); Corners(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), Soft, t, s * 0.25f); Cross(c, s * 0.8f, t * 1.4f); }
                else if (d.No(Ban.Intercept)) { Img("TR010", P(0.3f, 0.52f), s * 0.8f, 0.7f); Img("TR021", P(0.7f, 0.52f), s * 0.8f, 0.7f); Cross(P(0.3f, 0.52f), s * 0.62f, t * 1.4f); Cross(P(0.7f, 0.52f), s * 0.62f, t * 1.4f); }
                else if (d.No(Ban.Mining)) { Pic01(M(ModuleType.Tether), P(0.32f, 0.52f), s, 0.8f); Seg(P(0.52f, 0.52f), P(0.66f, 0.52f), Soft, t); BigNum(P(0.8f, 0.52f), "0", Threat); }
                else if (d.No(Ban.Grow))
                {
                    FormPic(c, h, StationForm.Small, 0.5f);
                    for (int i = 0; i < 4; i++) { float a = i * Mathf.PI * 0.5f; Cross(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * h * 0.38f, h * 0.13f, t); }
                }
                else if (d.No(Ban.Console))
                {
                    Rect b = new Rect(c.x - s * 0.72f, c.y - s * 0.46f, s * 1.44f, s * 0.86f);
                    Fill(b, new Color(0.1f, 0.12f, 0.17f)); Frame(b, Soft, t);
                    for (int i = 0; i < 26; i++) { float z = 6f * k; float q = Mathf.Repeat(i * 0.7549f + Mathf.Floor(now * 9f) * 0.37f, 1f), v = Mathf.Repeat(i * 0.5698f + Mathf.Floor(now * 9f) * 0.21f, 1f); Fill(new Rect(b.x + t + q * (b.width - t * 2f - z * 4f), b.y + t + v * (b.height - t * 2f - z), z * (1f + i % 4), z), new Color(1f, 1f, 1f, 0.1f + 0.12f * (i % 3))); }
                    Cross(b.center, s * 0.5f, t * 1.4f);
                }
                else if (d.No(Ban.Radar)) { Disc(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), new Color(Ivory.r, Ivory.g, Ivory.b, 0.16f)); Disc(new Rect(c.x - s * 0.25f, c.y - s * 0.25f, s * 0.5f, s * 0.5f), new Color(Ivory.r, Ivory.g, Ivory.b, 0.14f)); Fill(new Rect(c.x - 4f * k, c.y - 4f * k, 8f * k, 8f * k), Ivory); Cross(c, s * 0.8f, t * 1.4f); }
                else if (d.No(Ban.Support)) { Pic01(TechIcons.ForVessel(), c, h * 1.1f, 0.6f); Cross(c, s * 0.7f, t * 1.4f); }
                else if (d.Thrusters < 4)
                    for (int i = 0; i < 4; i++) { bool on = i < d.Thrusters; Vector2 q = P(i % 2 == 0 ? 0.34f : 0.66f, i < 2 ? 0.28f : 0.76f); Pic01(M(ModuleType.Thruster), q, h * 0.46f, on ? 1f : 0.35f); if (!on) Cross(q, h * 0.26f, t); }
                else if (d.PowerMul < 1f) { float v = Mathf.Repeat(now, 2.4f) < 0.12f ? 0.3f : d.PowerMul; for (int i = 0; i < 8; i++) Fill(new Rect(P(0.2f, 0f).x + i * r.width * 0.076f, c.y - h * 0.2f, r.width * 0.058f, h * 0.4f), i < v * 8f ? Act : new Color(1f, 1f, 1f, 0.12f)); }
                else if (d.Form == StationForm.Line) { FormPic(c, h, StationForm.Line, 0.8f); Cross(P(0.5f, 0.14f), h * 0.18f, t); Cross(P(0.5f, 0.9f), h * 0.18f, t); }
                else if (d.Goal == NodeGoal.Hunt) { float u = Mathf.Repeat(now * 0.25f, 1f); Img("EN04", P(0.12f + 0.8f * u, 0.42f), h * 0.5f, Mathf.Clamp01((1f - u) * 5f)); for (int i = 0; i < 9; i++) Fill(new Rect(P(0.08f + i * 0.1f, 0f).x, P(0f, 0.74f).y, 14f * k, t * 0.7f), Soft); }
                else if (d.Goal == NodeGoal.Break) { float u = Mathf.Repeat(now * 0.4f, 1f); FormPic(P(0.72f, 0.52f), h * 0.8f, StationForm.Standard, 0.9f); Img("EN08", P(Mathf.Lerp(0.08f, 0.5f, u), 0.42f), h * 0.4f, Mathf.Clamp01((1f - u) * 6f)); Cross(P(0.53f, 0.44f), h * 0.2f, t); }
                else
                {
                    Vector2 a = P(0.4f, 0.54f), b = P(0.47f, 0.7f), e = P(0.63f, 0.32f);
                    Seg(a, b, Good, t * 2f); Seg(b, e, Good, t * 2f);
                }
                return;
            }
            // 덤
            {
                float s = h * 0.8f;
                if (d.No(Ban.Mining) || d.No(Ban.Support) || d.Goal == NodeGoal.Hunt) { Vector2 q = P(0.5f, 0.42f); BigNum(q, d.No(Ban.Mining) ? "1,400" : "+" + d.StartHe3.ToString("0"), Act); Text(new Rect(r.x, P(0f, 0.62f).y, r.width, 30f * k), "He-3", mid, Soft, TextAnchor.MiddleCenter); }
                else if (d.RepairMul > 1f) { Plus(P(0.32f, 0.5f), h * 0.4f, Good); BigNum(P(0.68f, 0.5f), "×2", Ivory); }
                else if (d.BuildSpeed > 1f) { Pic01(M(ModuleType.RobotArm), P(0.32f, 0.5f), s); BigNum(P(0.72f, 0.5f), "×1.6", Ivory); }
                else if (d.Form == StationForm.Guns) { Pic01(M(ModuleType.MannedMissile), P(0.22f, 0.6f), h * 0.6f); Pic01(M(ModuleType.MannedRail), P(0.78f, 0.6f), h * 0.6f); Pic01(M(ModuleType.MannedGatling), P(0.5f, 0.42f), h * 0.72f); }
                else if (d.Form == StationForm.Hangars) { Pic01(M(ModuleType.Hangar), P(0.32f, 0.5f), h * 0.86f); Pic01(M(ModuleType.DroneBay), P(0.74f, 0.54f), h * 0.6f); }
                else if (d.AuxCost < 1f || d.UpgradeCost < 1f) { Pic01(M(d.AuxCost < 1f ? ModuleType.AuxPower : ModuleType.Defense), P(0.3f, 0.5f), s); BigNum(P(0.72f, 0.46f), "-50%", Good); }
                else if (d.Form == StationForm.Line) { Vector2 c = P(0.5f, 0.5f); for (int i = -5; i <= 5; i++) { float w = r.width * 0.07f; Fill(new Rect(c.x + i * r.width * 0.085f - w * 0.5f, c.y - h * 0.09f, w, h * 0.18f), i == 0 ? Act : Mathf.Abs(i) > 3 ? Color.Lerp(Good, Ivory, 0.4f + 0.4f * Mathf.Sin(now * 4f)) : new Color(0.5f, 0.54f, 0.62f)); } }
                else if (d.Form == StationForm.Small) { Img("TR0111", P(0.3f, 0.5f), h * 0.66f); Img("DF3A1", P(0.7f, 0.5f), h * 0.66f); for (int i = 0; i < 3; i++) StarGem(P(0.5f + (i - 1) * 0.07f, 0.9f), 8f * k, true, Act); }
                else if (d.Form == StationForm.Full) { string[] q = { "TR0111X", "TR0211", "TR0311", "DF3A1" }; for (int i = 0; i < 4; i++) Img(q[i], P(i % 2 == 0 ? 0.32f : 0.68f, i < 2 ? 0.28f : 0.76f), h * 0.46f); }
                else if (d.No(Ban.Radar))
                {
                    Img("ORION", P(0.3f, 0.52f), s);
                    for (int i = 0; i < 3; i++) { float u = Mathf.Repeat(now * 0.6f + i * 0.33f, 1f); float w = h * (0.1f + 0.1f * i); Fill(new Rect(P(0.56f + i * 0.11f, 0f).x, P(0f, 0.5f).y - w, t, w * 2f), new Color(Ivory.r, Ivory.g, Ivory.b, 0.25f + 0.75f * (1f - u))); }
                }
                else if (d.Goal == NodeGoal.Break) { Img("EN08", P(0.3f, 0.5f), s * 0.8f); BigNum(P(0.72f, 0.46f), "+25", Act); }
                else { Img("EN01", P(0.32f, 0.5f), h * 0.5f); Img("EN01", P(0.52f, 0.36f), h * 0.4f, 0.5f); Img("EN01", P(0.68f, 0.62f), h * 0.4f, 0.25f); }
            }
        }
    }
}
