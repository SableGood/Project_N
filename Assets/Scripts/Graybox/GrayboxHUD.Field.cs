using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v142 플레이어 화면 (선외 활동 · 사수석 · 기체 조종 공통) — 사용자: 정거장 화면과 톤이 안 맞음 · 무기 1~6 고정 칸이 싫음 → 두 칸
    //  정거장 화면과 같은 도트 격자·글꼴·색 (GrayboxHUD.Px): 왼쪽 아래 = 정거장 실루엣 + 사령부·생명선 · 오른쪽 아래 = 무기 그림 두 칸
    //  조준점 둘레 = 슈트(왼쪽)·탄(오른쪽) 가는 호 · 위 = 동서남북 띠 · 적 이름표는 어디서나 '이름 48m' (겹치면 조준점에 가까운 것만)
    public partial class GrayboxHUD
    {
        private float InX => Mathf.Round(44f * VisorInset * Screen.height / 1080f / P);   // 바이저 모서리만큼 안쪽으로 (도트)
        private float InY => Mathf.Round(26f * VisorInset * Screen.height / 1080f / P);

        // 단축키 + 말 → 폭
        private float Hint(float x, float y, string key, string s, bool ok = true)
        {
            float kw = Mathf.Max(10f, WU(p7, key) + 3f);
            KeyCap(x, y, key, ok);
            return kw + 4f + T(x + kw + 4f, y + 1f, s, p7, ok ? Ivory : Soft);
        }
        private float HintW(string key, string s) => Mathf.Max(10f, WU(p7, key) + 3f) + 4f + WU(p7, s);

        // ── 왼쪽 아래: 정거장 ──
        private void FieldRow(float x, float y, string name, float v, string val, Color c)
        {
            float a = T(x, y, name, p7, c == Threat ? Threat : Soft) + 6f, b = Mathf.Max(WU(p7, "100%"), WU(p7, val));
            T(x + WireU - 4f, y, val, p7, c, 2);
            Line01(x + a, y + 4f, WireU - 4f - a - b - 5f, v, c);
        }

        private void DrawFieldStation(HangarModule hg = null)
        {
            float x = 8f + InX, y = VH - 16f - InY;
            bool eva = orbit.Eva;
            // 아래 줄부터 위로
            if (eva)
            {
                float d = player.LifelineNow, m = Mathf.Max(1f, player.LifelineMax), l = Mathf.Clamp01(d / m);
                FieldRow(x, y, "생명선", l, $"{Mathf.Max(0f, m - d):0}m", l >= 0.9f ? (Mathf.Repeat(Time.time, 0.5f) < 0.3f ? Threat : Color.white) : l >= 0.75f ? Act : Ivory);
                y -= 11f;
            }
            if (hg != null && !HangarModule.Unlimited)
            {
                FieldRow(x, y, "에너지", hg.Energy01, $"{hg.SortieLeft:0}초", hg.Energy01 < 0.2f ? Threat : Ivory);
                y -= 11f;
            }
            float o = station.Orbit;
            if (o < 99.5f || station.CrashEta >= 0f)
            {
                FieldRow(x, y, "고도", o / 100f, $"{o:0}%", station.CrashEta >= 0f ? (Mathf.Repeat(Time.time, 0.6f) > 0.4f ? Color.white : Threat) : Ivory);
                y -= 11f;
            }
            StationSection core = station.Core;
            FieldRow(x, y, "사령부", core.Hp01, $"{core.Hp01 * 100f:0}%", Time.time - core.LastHitTime < 0.15f ? Color.white : core.Hp01 < 0.35f ? Threat : Ivory);
            y -= 4f + WireU;
            if (wire != null && wire.Texture != null) GUI.DrawTexture(RU(x - 2f, y, WireU, WireU), wire.Texture, ScaleMode.StretchToFill, true);
            if (wire != null) { wire.Highlight = null; wire.Selected = null; }
            // 많이 다친 모듈만 (실루엣 위)
            StationSection worst = null;
            foreach (StationSection s in station.Sections)
                if (s != null && s != core && s.State != SectionState.Lost && s.Hp01 < 0.5f && (worst == null || s.Hp01 < worst.Hp01)) worst = s;
            if (worst != null) TFit(x, y - 2f, WireU - 4f, $"{ModuleName(worst)} {worst.Hp01 * 100f:0}%", p7, Threat);
            // 실루엣 오른쪽: 나가는 키
            float hx = x + WireU + 6f, hy = VH - 17f - InY;
            Hint(hx, hy, "T", "지휘");
            if (hg != null) Hint(hx, hy - 13f, "F", hg.State == HangarModule.Mode.Returning ? "수동 조종" : $"귀환  {hg.ZoneDist:0}m", hg.State == HangarModule.Mode.Manual || hg.State == HangarModule.Mode.Returning);
            else if (!eva) Hint(hx, hy - 13f, "F", "내리기");
            else if (player.Reeling) T(hx, hy - 12f, "생명선 회수 중", p7, Act);
            else Hint(hx, hy - 13f, "B", $"에어록  {player.AirlockDist:0}m");
        }

        // ── 오른쪽 아래: 두 칸 ──
        private struct Gun2
        {
            public string Key, Name, Sub;
            public Texture Pic;
            public float PicN, Bar;      // Bar < 0 = 없음
            public bool On, Off;         // 지금 든 것 · 지금 못 씀
            public GunFamily Fam;        // v214
        }

        private float fieldTop;   // 칸 위 끝 (도트)

        private void FieldPanel(string title, string num, string unit, float bar, Color c, Gun2? a, Gun2? b, GunFamily fam = GunFamily.None)
        {
            bool cards = a != null || b != null;
            float w = CardU, cw = Mathf.Floor((w - BP * 2f - BG) * 0.5f), ch = (a?.Pic ?? b?.Pic) != null ? BH - 10f : 26f, head = fam != GunFamily.None ? FamHead : 20f;   // 그림이 없는 칸(기체 R · Shift)은 낮게
            float h = BP * 2f + head + (cards ? ch + 2f : 0f);
            float x = VW - 6f - InX - w, y = VH - 6f - InY - h;
            fieldTop = y;
            BoxU(x, y, w, h, new Color(Navy.r, Navy.g, Navy.b, 0.9f));
            if (fam != GunFamily.None) FamilyPlate(fam, x + BP, y + BP, w - BP * 2f, title, num, unit, bar, c);   // v214
            else
            {
                float rx = x + w - BP - 1f, nw = 0f;
                if (!string.IsNullOrEmpty(unit)) nw += T(rx, y + BP + 5f, unit, p7, Soft, 2) + 4f;
                if (!string.IsNullOrEmpty(num)) nw += Num(rx - nw, y + BP + 14f, num, false, c, 2);
                TFit(x + BP + 1f, y + BP + 2f, w - BP * 2f - nw - 8f, title, p9, Ivory);
                Line01(x + BP, y + BP + head - 3f, w - BP * 2f, bar, c);
            }
            float cy = y + BP + head;
            if (a != null) GunCard(x + BP, cy, cw, ch, a.Value);
            if (b != null) GunCard(x + BP + cw + BG, cy, cw, ch, b.Value);
        }

        private void GunCard(float x, float y, float w, float h, Gun2 g)
        {
            Rect r = RU(x, y, w, h);
            Fill(r, new Color(0.075f, 0.1f, 0.165f, 1f));
            Frame(r, g.On ? Act : new Color(Ivory.r, Ivory.g, Ivory.b, 0.22f), P);
            if (g.Pic != null)
            {
                float n = Mathf.Min(g.PicN, w - 2f);
                Pic(RU(x + (w - n) * 0.5f, y + (h - 12f - n) * 0.5f + 2f, n, n), g.Pic, g.Off ? 0.35f : g.On ? 1f : 0.7f);
            }
            KeyCap(x + 1f, y + 1f, g.Key, !g.Off);
            if (g.Fam != GunFamily.None) FamilyMark(x + w - 5f, y + 2f, 3f, g.Fam);   // v214 계열 표시
            if (!string.IsNullOrEmpty(g.Sub)) T(x + w - (g.Fam != GunFamily.None ? 7f : 3f), y + 2f, g.Sub, p7, g.On ? Ivory : Soft, 2);
            NameFit(x + w * 0.5f, y + h - 12f, w - 4f, g.Name, p9, g.Off ? Soft : g.On ? Ivory : new Color(Ivory.r, Ivory.g, Ivory.b, 0.75f));
            if (g.Bar >= 0f) Line01(x + 2f, y + h - 2f, w - 4f, g.Bar, g.Off ? Soft : Act);
        }

        // 칸 바로 위 한 줄: 왼쪽 = 우클릭 등 · 오른쪽 = R 재장전
        private void FieldHints(string lk, string ls, string rk, string rs)
        {
            float x = VW - 6f - InX - CardU, y = fieldTop - 13f;
            if (ls != null) Hint(x, y, lk, ls);
            if (rs != null) Hint(x + CardU - HintW(rk, rs), y, rk, rs);
        }

        // 선외 활동: 든 무기 (v142 두 칸)
        private void DrawFieldWeapon()
        {
            WeaponDef w = player.Weapon;
            int ammo = player.Ammo(player.WeaponIndex);
            bool cut = w.Kind == WeaponKind.Cutter, low = !cut && w.Mag > 0 && ammo <= Mathf.Max(1, w.Mag / 4);
            GunState(w, out float v, out _, out Color c);
            string num = cut ? (player.Overheated ? "과열" : $"{player.Gauge:0}") : ammo.ToString();
            string unit = cut ? (player.Overheated ? "" : "%") : player.Reloading ? "재장전" : $"/ {w.Mag}";
            FieldPanel(w.Name, num, unit, v, c, GunOf(0), GunOf(1), w.Family);
            FieldHints("우클릭", w.AltHint, "R", !cut && !player.Reloading && ammo < w.Mag ? (low ? "재장전!" : "재장전") : null);
            // 소모품 (가진 것만) · 켜진 효과
            float rx = VW - 6f - InX, y = fieldTop - 27f;
            for (int i = 2; i >= 0; i--)
            {
                int n = Upgrades.ConsCount(i);
                if (n <= 0) continue;
                string s = $"{Upgrades.ConsShort[i]} {n}", key = (3 + i).ToString();
                rx -= HintW(key, s);
                Hint(rx, y, key, s);
                rx -= 8f;
            }
            string fx = "";
            if (Time.time < Upgrades.ApUntil) fx = $"관통 탄창 {Upgrades.ApUntil - Time.time:0}초";
            if (Time.time < Upgrades.CellUntil) fx += (fx.Length > 0 ? "   " : "") + $"실드 셀 {Upgrades.CellUntil - Time.time:0}초";
            if (fx.Length > 0) T(VW - 6f - InX, y - 12f, fx, p7, Act, 2);
        }

        private Gun2 GunOf(int slot)
        {
            int i = Loadout.Now(slot);
            WeaponDef d = WeaponDefs.All[i];
            bool on = i == player.WeaponIndex;
            return new Gun2 { Key = (slot + 1).ToString(), Name = d.Short, On = on, Bar = -1f, Pic = TechIcons.ForWeapon(d.Code), PicN = 80f, Fam = d.Family, Sub = on || d.Kind == WeaponKind.Cutter ? null : player.Ammo(i).ToString() };
        }

        // 든 무기의 지금: 막대 · 짧은 글 · 색 (칸과 조준점 호가 같이 씀)
        private void GunState(WeaponDef w, out float v, out string s, out Color c)
        {
            c = Ivory;
            if (w.Kind == WeaponKind.Cutter)
            {
                v = player.Gauge / Mathf.Max(1f, w.Gauge);
                s = player.Overheated ? "과열" : $"{player.Gauge:0}%";
                if (player.Overheated) c = Threat; else if (v < 0.25f) c = Act;
            }
            else if (player.Reloading) { v = player.Reload01; s = "재장전"; c = Act; }
            else if (w.Kind == WeaponKind.Rail && player.Charge01 > 0f) { v = player.Charge01; s = "충전"; c = v >= 1f ? Act : Color.white; }
            else
            {
                int a = player.Ammo(player.WeaponIndex);
                v = w.Mag > 0 ? a / (float)w.Mag : 1f;
                s = a.ToString();
                if (w.Mag > 0 && a <= Mathf.Max(1, w.Mag / 4)) c = Act;
            }
        }

        // 사수석: 포탑 + 보조 모듈 Q·E
        private void GunnerSlots(MannedTurret t)
        {
            string num, unit = "", alt;
            float v;
            Color c = Ivory;
            if (t.Kind == ModuleType.MannedGatling)
            {
                v = t.Heat01;
                num = t.Overheated ? "과열" : $"{v * 100f:0}";
                unit = t.Overheated ? "" : "% 열";
                c = t.Overheated ? Threat : v > 0.7f ? Act : Ivory;
                alt = "집중 사격";
            }
            else if (t.Kind == ModuleType.MannedRail)
            {
                bool ch = t.Charge01 > 0f;
                v = t.Bursting ? 1f : ch ? t.Charge01 : t.Cooldown01;
                num = t.Bursting ? "3연사" : v >= 1f && !ch ? "준비" : $"{v * 100f:0}";
                unit = t.Bursting || v >= 1f && !ch ? "" : ch ? "% 충전" : "% 재충전";
                if (ch || t.Bursting) c = Act;
                alt = t.Burst01 >= 1f ? "급속 3연사" : $"3연사 {t.BurstWait:0}초";
            }
            else
            {
                bool rl = t.MissileState == MannedTurret.Salvo.Reload;
                v = rl ? t.Cooldown01 : t.PodLeft / (float)MannedTurret.SalvoSize;
                num = rl ? $"{v * 100f:0}" : t.PodLeft.ToString();
                unit = rl ? "% 재장전" : $"/ {MannedTurret.SalvoSize}";
                if (rl) c = Act;
                alt = "로켓 연사";
            }
            Gun2? Aux(int i)
            {
                if (!t.AuxUnlocked) return null;
                AuxType at = t.AuxOf(i);
                TurretAux u = t.AuxUnit(i);
                return new Gun2
                {
                    Key = i == 0 ? "Q" : "E", Name = at == AuxType.None ? "비어 있음" : AuxDefs.Of(at).Short, Pic = TechIcons.ForAux(at), PicN = 48f,
                    On = u != null && u.Active, Off = u == null || !u.Ready && !u.Active, Bar = u != null ? u.Bar01 : -1f, Sub = u != null && !u.Ready && u.Status.Length <= 7 ? u.Status : null,
                };
            }
            FieldPanel(t.Name, num, unit, v, c, Aux(0), Aux(1));
            FieldHints("우클릭", alt, "휠", "확대");
        }

        // 기체 조종: 무장 열 + R 스킬 · Shift 부스트
        private void HeroField(HangarModule hg)
        {
            DrawFieldStation(hg);
            string sn = hg.SkillName;
            bool act = hg.Skill == HangarModule.SkillState.Active, cd = hg.Skill == HangarModule.SkillState.Cooldown;
            var r = new Gun2 { Key = "R", Name = sn ?? "스킬 없음", On = act, Off = sn == null || cd, Bar = -1f, Sub = act ? "사용 중" : cd ? $"{hg.SkillLeft:0}초" : sn != null ? "준비" : null, Pic = null };
            var b = new Gun2 { Key = "Shift", Name = "부스트", On = hg.Boosting, Off = hg.Boost01 < 0.05f, Bar = hg.Boost01, Sub = $"{hg.Boost01 * 100f:0}%" };
            Texture craft = TechIcons.ForShip(hg.Ship.Def != null && hg.Ship.Def.Code != Fighters.Hero ? hg.Ship.Def.Model : "HERO01");
            FieldPanel(hg.NoWeapons ? "무장 없음" : HeroWeaponName(hg), hg.Overheated ? "과열" : $"{hg.Heat01 * 100f:0}", hg.Overheated ? "" : "% 열", hg.Heat01, hg.Overheated ? Threat : hg.Heat01 > 0.7f ? Act : Ivory, r, b);
            FieldHints("V", "시점", "X", "급정지");
            if (craft != null) Pic(RU(VW - 6f - InX - CardU - 54f, VH - 6f - InY - 48f, 48f, 48f), craft, 0.9f);
        }

        // ── 조준점 둘레 가는 호 (±25°) ──
        private static Texture2D[] arcTex;   // 왼쪽 바탕 · 왼쪽 채움 · 오른쪽 바탕 · 오른쪽 채움
        private static int arcR;

        private static void ArcTex(int R)
        {
            if (arcTex != null && arcTex[0] != null && arcR == R) return;
            arcR = R;
            int N = Mathf.CeilToInt(2f * R * Mathf.Sin(25f * Mathf.Deg2Rad)) + 2;
            arcTex = new Texture2D[4];
            for (int q = 0; q < 4; q++)
            {
                bool right = q >= 2, fill = (q & 1) == 1;
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                {
                    float dy = y - (N - 1) * 0.5f;
                    int c = Mathf.RoundToInt(R - Mathf.Sqrt(Mathf.Max(0f, R * (float)R - dy * dy)));   // 바깥 끝에서 들어간 칸
                    bool end = y < 2 || y >= N - 2;
                    for (int i = 0; i < (fill ? 2 : end ? 4 : 1); i++)
                    {
                        if (!fill && !end && (y & 3) > 1) continue;   // 바탕 = 점선
                        int x = c + i;
                        if (x >= N) continue;
                        px[y * N + (right ? N - 1 - x : x)] = new Color32(255, 255, 255, 255);
                    }
                }
                arcTex[q] = NewTex(N, px);
            }
        }

        private void Arc(float cx, float cy, float R, bool left, float v, Color c, float k)
        {
            if (Event.current.type != EventType.Repaint) return;
            int r = Mathf.RoundToInt(R / P);
            ArcTex(r);
            int N = arcTex[0].width, q = left ? 0 : 2;
            float x = Mathf.Round(cx / P) + (left ? -r : r - N + 1), y = Mathf.Round(cy / P) - Mathf.Floor(N * 0.5f);
            Tex(RU(x, y, N, N), arcTex[q], new Color(Ivory.r, Ivory.g, Ivory.b, 0.3f));
            float h = Mathf.Round(N * Mathf.Clamp01(v));
            if (h <= 0f) return;
            GUI.BeginGroup(RU(x, y + N - h, N, h));
            Tex(RU(0f, h - N, N, N), arcTex[q + 1], c);
            GUI.EndGroup();
        }

        // 호 위 끝의 글 (슈트 100 · 24)
        private void ArcText(float cx, float cy, float R, bool left, string s, Color c, int row = 0)
        {
            float a = 25f * Mathf.Deg2Rad, r = R / P;
            T(cx / P + (left ? -1f : 1f) * r * Mathf.Cos(a), cy / P - r * Mathf.Sin(a) - 13f - row * 11f, s, p7, c, 1);
        }

        private void DrawFieldVisor(float k)
        {
            float shake = Mathf.Clamp01(1f - (Time.time - player.LastSuitHitTime) / 0.25f);
            Vector2 j = shake > 0f ? new Vector2(Random.Range(-3f, 3f), Random.Range(-2f, 2f)) * k * shake : Vector2.zero;
            DrawCompass(k, j);
            float cx = Screen.width * 0.5f + j.x, cy = Screen.height * 0.5f + j.y, R = Screen.height * 0.27f;
            DrawLadder(cx, cy, R, k);
            float s01 = Mathf.Clamp01(player.SuitHp / TetherPlayer.SuitMax);
            Color sc = Time.time - player.LastSuitHitTime < 0.15f ? Color.white : s01 < 0.35f ? Threat : Ivory;
            Arc(cx, cy, R, true, s01, sc, k);
            ArcText(cx, cy, R, true, $"슈트 {player.SuitHp:0}", sc);
            if (TetherPlayer.ShieldMax > 0f) ArcText(cx, cy, R, true, $"방어막 {player.Shield:0}", player.Shield > 0.5f ? Ivory : Soft, 1);
            GunState(player.Weapon, out float v, out string s, out Color c);
            if (player.Weapon.Family != GunFamily.None) FamilyArc(player.Weapon.Family, cx, cy, R, v, c);   // v214
            else Arc(cx, cy, R, false, v, c, k);
            ArcText(cx, cy, R, false, s, c);
        }

        // ── 위 가운데: 동서남북 띠 (예고 '남쪽에서'와 같은 말) · 마름모 = 정거장 · 세모 = 적 모함·보스 ──
        private void DrawCompass(float k, Vector2 j)
        {
            const float W = 200f, Half = 60f;
            float cx = Mathf.Floor(VW * 0.5f) + Mathf.Round(j.x / P), y = 8f + Mathf.Round(j.y / P);
            Vector3 f = cam.transform.forward;
            float head = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            BoxU(cx - W * 0.5f, y + 14f, W, 1f, new Color(Ivory.r, Ivory.g, Ivory.b, 0.4f));
            for (int a = Mathf.CeilToInt((head - Half) / 10f) * 10; a <= head + Half; a += 10)
            {
                bool big = Mathf.RoundToInt(Mathf.Repeat(a, 360f)) % 30 == 0;
                BoxU(cx + Mathf.Round((a - head) / (Half * 2f) * W), y + 14f - (big ? 4f : 2f), 1f, big ? 4f : 2f, new Color(Ivory.r, Ivory.g, Ivory.b, big ? 0.8f : 0.4f));
            }
            for (int d = 0; d < 4; d++)
            {
                Vector3 dv = DebrisSpawner.DirVec(d);
                float rel = Mathf.DeltaAngle(head, Mathf.Atan2(dv.x, dv.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(rel) < Half - 3f) T(cx + rel / (Half * 2f) * W, y - 1f, DebrisSpawner.DirNames[d], p9, Ivory, 1);
            }
            for (int i = 0; i < 3; i++) BoxU(cx - i, y + 16f + i, i * 2f + 1f, 1f, Act);   // 지금 보는 쪽
            CompassMark(Bearing(station.transform.position, head), cx, y + 17f, W, Ivory, false);
            foreach (Debris d in Debris.All)
                if (d is IBoss && d.Alive) { CompassMark(Bearing(d.transform.position, head), cx, y + 17f, W, Threat, true); break; }
            if (spawner != null && spawner.CarrierShown) CompassMark(Bearing(spawner.Carrier.transform.position, head), cx, y + 17f, W, Threat, true);
        }

        private void CompassMark(float rel, float cx, float y, float W, Color c, bool foe)
        {
            bool off = Mathf.Abs(rel) > 60f;
            float x = Mathf.Round(cx + (off ? Mathf.Sign(rel) * (W * 0.5f + 5f) : rel / 120f * W));
            if (off) for (int i = 0; i < 3; i++) BoxU(x + (rel < 0f ? i - 2f : 2f - i), y - 5f - i, 1f, i * 2f + 1f, c);   // 화면 밖 = 그쪽 화살
            else if (foe) for (int i = 0; i < 3; i++) BoxU(x - i, y + i, i * 2f + 1f, 1f, c);
            else for (int i = -2; i <= 2; i++) BoxU(x - (2 - Mathf.Abs(i)), y + 2f + i, (2 - Mathf.Abs(i)) * 2f + 1f, 1f, c);
        }

        // ── 이름표: 어디서나 '이름 48m' (사용자: 상황마다 다르고 너무 김) · 겹치면 앞 순서만 ──
        private struct Lbl { public Vector2 At; public string S; public Color C, Chip; public float Pri; }   // v200 Chip = 글 앞 색 조각 (동료 · 투명 = 없음)
        private readonly List<Lbl> lbls = new List<Lbl>();
        private readonly List<Rect> lblPut = new List<Rect>();

        private static string TagName(Debris d) => d is Enemy e ? e.Def.Name : d.Kind == TargetKind.Projectile ? "미사일" : d.Label;
        private static string Tag(Debris d, float dist) => $"{TagName(d)} {dist:0}m";

        // at = 글 위 가운데 (화면 px) · pri 작을수록 먼저
        private void AddLabel(Vector2 at, string s, Color c, float pri, Color chip = default) => lbls.Add(new Lbl { At = at, S = s, C = c, Pri = pri, Chip = chip });
        private static float AimPri(Vector2 p) => (p - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)).magnitude;

        private void FlushLabels()
        {
            if (Event.current.type == EventType.Repaint)
            {
                lbls.Sort((a, b) => a.Pri.CompareTo(b.Pri));
                lblPut.Clear();
                foreach (Lbl l in lbls)
                {
                    float ch = l.Chip.a > 0f ? 8f : 0f, w = WU(p7, l.S) + ch;
                    var r = new Rect(Mathf.Round(l.At.x / P - w * 0.5f), Mathf.Round(l.At.y / P), w, 9f);
                    bool hit = false;
                    foreach (Rect q in lblPut) if (q.Overlaps(new Rect(r.x - 3f, r.y - 1f, r.width + 6f, r.height + 2f))) { hit = true; break; }
                    if (hit) continue;
                    lblPut.Add(r);
                    if (ch > 0f) { BoxU(r.x - 1f, r.y + 1f, 7f, 7f, new Color(0f, 0f, 0f, l.Chip.a * 0.6f)); BoxU(r.x, r.y + 2f, 5f, 5f, l.Chip); }
                    T(r.x + ch, r.y, l.S, p7, l.C);
                }
            }
            lbls.Clear();
        }

        // ── v144 적 남은 체력 (사용자: 있는 줄은 알겠는데 시인성이 너무 떨어짐 — 예전 = 바탕 없는 3px 줄, 적 네모와 같은 빨강) ──
        //  다친 적 = 작은 막대 · 지금 겨누거나 쏘는 적 하나 = 큰 막대 (4칸 눈금) · 방금 깎인 몫은 하얗게 남았다가 줄어듦 · 어두운 바탕 + 테두리
        private struct HpSeen { public float Hp, Lag, HitAt; public int Frame; }
        private readonly Dictionary<Debris, HpSeen> hpSeen = new Dictionary<Debris, HpSeen>();
        private readonly List<Debris> hpGone = new List<Debris>();
        private Debris hpFocus;
        private float hpFocusAt = -9f;

        private HpSeen SeeHp(Debris d)
        {
            float hp = d.Hp01, now = Time.time;
            if (!hpSeen.TryGetValue(d, out HpSeen s)) s = new HpSeen { Hp = hp, Lag = hp, HitAt = -9f, Frame = Time.frameCount };
            if (s.Frame == Time.frameCount && hpSeen.ContainsKey(d)) return s;
            if (hp < s.Hp - 1e-4f) s.HitAt = now;
            s.Hp = hp;
            if (s.Lag < hp) s.Lag = hp;
            else if (now - s.HitAt > 0.25f) s.Lag = Mathf.MoveTowards(s.Lag, hp, Time.deltaTime * 1.2f);
            s.Frame = Time.frameCount;
            hpSeen[d] = s;
            return s;
        }

        // cx = 가운데 · y = 막대 아래 끝 (도트) — v145 검은 테두리·바탕 없이 (사용자 12-25: 다른 표시와 안 어울림)
        //  빈 몫 = 같은 색 옅게 · 방금 깎인 몫 = 하양 · 맞는 순간 남은 몫이 밝아짐 · 큰 막대는 네 칸으로 나눔
        private void HpBar(float cx, float y, float w, float h, HpSeen s, Color c, bool notch, float flash = 0.7f)
        {
            float x = Mathf.Round(cx - w * 0.5f), top = Mathf.Round(y) - h;
            float fill = s.Hp > 0f ? Mathf.Max(1f, Mathf.Round(w * s.Hp)) : 0f, lag = s.Lag > s.Hp + 0.004f ? Mathf.Round(w * s.Lag) : fill;
            Color on = Time.time - s.HitAt < 0.05f ? Color.Lerp(c, Color.white, flash) : c, off = new Color(c.r, c.g, c.b, 0.3f);
            int n = notch ? 4 : 1;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Round(w * i / n), z = Mathf.Round(w * (i + 1) / n) - (i < n - 1 ? 1f : 0f);
                float f = Mathf.Clamp(fill, a, z), l = Mathf.Clamp(lag, f, z);
                if (f > a) BoxU(x + a, top, f - a, h, on);
                if (l > f) BoxU(x + f, top, l - f, h, Color.white);
                if (z > l) BoxU(x + l, top, z - l, h, off);
            }
        }
        private static Color HpColOf(Debris d) => d.Kind == TargetKind.Enemy ? HpCol : d.IsChunk ? ChunkCol : DebrisHp;   // 적 빨강 · 덩어리 주황 · 데브리 밝은 갈색
        private static readonly Color DebrisHp = new Color(0.8f, 0.56f, 0.34f);   // v196 회청이면 방금 깎인 하얀 몫이 안 보임 (사용자 12-26)
        private static float FlashOf(Debris d) => d.Kind == TargetKind.Debris ? 0.2f : 0.7f;   // 데브리는 남은 몫이 하얘지지 않게 → 하양 = 깎인 만큼만
        private static readonly Color HpCol = new Color(1f, 0.36f, 0.3f);

        // 큰 막대를 달 적 하나: 겨눈 것 → 락온 → 조준점 가까이에서 방금 맞은 것 (살짝 벗어나도 0.8초는 그대로)
        private Debris HpTarget(Debris aim, Debris locked, Debris near)
        {
            Debris t = Barred(aim) ? aim : Barred(locked) ? locked : Barred(near) ? near : null;
            if (t != null) { hpFocus = t; hpFocusAt = Time.time; }
            else if (hpFocus == null || !hpFocus.Alive || Time.time - hpFocusAt > 0.8f) hpFocus = null;
            return hpFocus;
        }
        private static bool Barred(Debris d) => d != null && d.Alive && !(d is IBoss) && !(d is EnemySwarm) && d.Kind != TargetKind.Projectile;   // v145 데브리도   // 보스는 위 가운데 큰 막대가 따로

        private void HpSweep()   // 사라진 적은 잊음
        {
            if (Time.frameCount % 60 != 0 || hpSeen.Count == 0) return;
            hpGone.Clear();
            foreach (KeyValuePair<Debris, HpSeen> kv in hpSeen) if (kv.Key == null || !kv.Key.Alive) hpGone.Add(kv.Key);
            foreach (Debris d in hpGone) hpSeen.Remove(d);
        }

        // ── 표식이 걸린 적 · 모함 함포가 겨눈 적: 가는 꺾쇠 ──
        //  v177 (사용자 12-26: 락온 하나가 엄청 크게 떠 거슬림) 예전 = 적 크기의 두 배가 넘는 그림을 세계에 붙임 → 배틀크루저(106m)에는 148m짜리가 화면을 덮었음
        //  → 화면에 그림: 적 크기를 따르되 화면 높이의 6%까지 · 선은 언제나 도트 한 줄
        private const float MarkMin = 5f, MarkMax = 16f, GunMark = 0.8f;   // 반쪽 크기(도트)
        private void DrawFoeMarks()
        {
            if (Event.current.type != EventType.Repaint || cam == null) return;
            float now = Time.time, tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive) continue;
                float gun = now - d.GunAt;
                bool aimed = gun >= 0f && gun < GunMark;
                if (!aimed && !d.Marked) continue;
                Vector3 p = At(d), vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;
                float hs = Mathf.Clamp(d.Size * 0.6f / (vp.z * tan) * Screen.height * 0.5f / P, MarkMin, MarkMax);
                float x = Mathf.Round(vp.x * Screen.width / P), y = Mathf.Round((1f - vp.y) * Screen.height / P);
                float open = 1f - Mathf.Clamp01((aimed ? gun : now - d.MarkedAt) / 0.22f);
                hs = Mathf.Round(hs * (1f + 0.7f * open * open));   // 살짝 벌어졌다 모임
                Color c = aimed ? Act : new Color(1f, 0.55f, 0.5f);
                c.a = aimed ? Mathf.Clamp01((GunMark - gun) / 0.15f) : 0.85f;
                Corners(RU(x - hs, y - hs, hs * 2f + 1f, hs * 2f + 1f), c, P, Mathf.Max(3f, Mathf.Round(hs * 0.4f)) * P);
                if (aimed) BoxU(x, y, 1f, 1f, c);
            }
        }

        // ── 락온: 꺾쇠 + 이름표 ──
        private void DrawLock(float k)
        {
            Debris d = lockT;
            if (d == null || !d.Alive) return;
            Vector3 p = At(d);
            float dist = Vector3.Distance(MePos, p), t = Mathf.Max(2f, Mathf.Round(2f * k));
            Vector3 vp = cam.WorldToViewportPoint(p);
            bool behind = vp.z < 0f;
            if (behind || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f)
            {
                Vector2 v = EdgeDir(vp, behind);
                float m = 0.42f / Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y)), s = 14f * k;
                Vector2 sp = new Vector2((0.5f + v.x * m) * Screen.width, (1f - (0.5f + v.y * m)) * Screen.height);
                Poly(sp.x, sp.y, s, 4, 0f, EnemyCol, t, 0f);
                AddLabel(new Vector2(sp.x, sp.y + s + 3f * P), Tag(d, dist), EnemyCol, -1f);
                return;
            }
            Vector2 c = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
            float hs = Mathf.Clamp(1100f / Mathf.Max(1f, dist) * (0.6f + d.Size * 0.12f), 26f, 120f) * k * 0.5f;
            Rect br = new Rect(c.x - hs, c.y - hs, hs * 2f, hs * 2f);
            Corners(br, EnemyCol, t, Mathf.Max(6f, hs * 0.45f));
            AddLabel(new Vector2(c.x, br.yMax + 3f * P), Tag(d, dist), EnemyCol, -1f);
            if (Upgrades.WeakpointScan && d is Enemy) WeakMarks(d, hs, t, k);
        }

        // OR-10N 표적 분석: 약점 = 노란 마름모 (가까운 것끼리 묶어 셋까지)
        private void WeakMarks(Debris d, float hs, float t, float k)
        {
            if (weakOf != d) { weakOf = d; weaks = d.GetComponentsInChildren<Weakpoint>(); }
            weakPts.Clear();
            if (weaks != null)
                foreach (Weakpoint w in weaks)
                {
                    if (w == null || !w.isActiveAndEnabled) continue;
                    Collider col = w.GetComponent<Collider>();
                    if (!ScreenOf(col != null ? col.bounds.center : w.transform.position, out Vector2 ws)) continue;
                    float mr = Mathf.Max(34f * k, hs * 0.5f);
                    int hit = -1;
                    for (int q = 0; q < weakPts.Count && hit < 0; q++)
                        if ((new Vector2(weakPts[q].x / weakPts[q].z, weakPts[q].y / weakPts[q].z) - ws).sqrMagnitude <= mr * mr) hit = q;
                    if (hit >= 0) weakPts[hit] += new Vector3(ws.x, ws.y, 1f);
                    else weakPts.Add(new Vector3(ws.x, ws.y, 1f));
                }
            weakPts.Sort((a, b) => b.z.CompareTo(a.z));
            for (int q = 0; q < Mathf.Min(3, weakPts.Count); q++)
                Poly(weakPts[q].x / weakPts[q].z, weakPts[q].y / weakPts[q].z, Mathf.Max(4f * k, hs * 0.13f), 4, 0f, WeakCol, Mathf.Max(1f, t * 0.75f), 0f);
        }

        // ── 조준점 아래 'F 무엇' · 원격 건설 · 무기고 ──
        private void DrawInteract(float k)
        {
            if (ArmoryModule.Open != null) { DrawArmoryShop(); return; }
            if (RemoteBuild.Open != null) { DrawRemoteBuild(); return; }
            MannedTurret t = player.AimTurret;
            StationSection hub = player.AimHub;
            HangarModule hg = player.AimHangar;
            ArmoryModule am = player.AimArmory;
            ModuleSlot ab = player.AimBuild;
            if (player.Reeling) return;
            if (DrawCargoHint()) return;   // v189
            bool ok = true;
            string s;
            if (t != null) s = "탑승  " + t.Name;
            else if (hg != null) { ok = hg.BoardBlock == null; s = ok ? "출격  " + (hg.Ship != null ? hg.Ship.Title : "HERO01") : hg.BoardBlock; }
            else if (am != null) { ok = am.Usable; s = ok ? "무기고 열기" : "무기고 꺼짐"; }
            else if (hub != null) s = "탑승  " + hub.Def.Name;
            else if (ab != null) s = ab.Module != null ? "강화  " + ModuleName(ab.Module) : "건설  " + SlotLabel(ab);
            else return;
            float w = 10f + 5f + WU(p9, s), x = Mathf.Round(VW * 0.5f - w * 0.5f), y = Mathf.Round(VH * 0.5f + 36f);
            BoxU(x - 4f, y - 3f, w + 8f, 16f, new Color(Navy.r, Navy.g, Navy.b, 0.8f));
            KeyCap(x, y, "F", ok);
            T(x + 15f, y, s, p9, ok ? Ivory : Threat);
        }

        private void DrawRemoteBuild()
        {
            ModuleSlot s = RemoteBuild.Open;
            if (s == null) return;
            List<RemoteBuild.Option> opts = RemoteBuild.Options(station);
            const float RH = 18f;
            float w = 220f, h = 44f + RH * Mathf.Max(1, opts.Count), x = Mathf.Round(VW * 0.5f + 46f), y = Mathf.Round(VH * 0.5f - h * 0.5f);
            BoxU(x, y, w, h, new Color(Navy.r, Navy.g, Navy.b, 0.92f));
            Num(x + w - 7f, y + 16f, $"{station.He3:0}", false, Ivory, 2);
            TFit(x + 7f, y + 6f, w - 60f, s.Module != null ? "강화  " + ModuleName(s.Module) : "건설  " + SlotLabel(s), p9, Ivory);
            float ly = y + 24f;
            if (opts.Count == 0) T(x + 7f, ly + 4f, "더 강화할 수 없습니다", p7, Soft);
            for (int i = 0; i < opts.Count; i++, ly += RH)
            {
                RemoteBuild.Option o = opts[i];
                BoxU(x + 4f, ly, w - 8f, RH - 2f, new Color(0.075f, 0.1f, 0.165f, 1f));
                KeyCap(x + 7f, ly + 3f, (i + 1).ToString(), o.Can);
                float sw = T(x + w - 7f, ly + 4f, o.Sub, p7, o.Can ? Soft : Threat, 2);
                TFit(x + 22f, ly + 3f, w - 34f - sw, o.Label, p9, o.Can ? Ivory : Soft);
            }
            Construction cn = station.Construction;
            T(x + 7f, y + h - 13f, cn.Halted ? "건설 멈춤" : $"작업 {cn.Active}/{cn.SlotsMax}", p7, cn.Halted ? Threat : Soft);
            Hint(x + w - 7f - HintW("F", "닫기"), y + h - 14f, "F", "닫기");
        }

        // ── 무기 그림 칸 (모함 화기 · 무기고 같이) → 누른 무기 (-1 = 없음) · v213 탭 둘: 새 화기 = 계열로 묶음 / 기존 화기 = 네 칸씩 ──
        //  v224 새 화기가 열여덟 정 → 칸은 낮게, 그림은 칸 너비만큼 크게(총은 길고 납작함) · 이름은 총열 아래 빈 왼쪽 구석, 값은 오른쪽 구석
        private int GunGrid(float x, float y, float w, float h, int sel, bool shop, ArmoryModule am = null)
        {
            GunTabs(x, y, w, sel);
            y += GunTabH;
            h -= GunTabH;
            const int C = 4;
            float cw = Mathf.Floor((w - BG * (C - 1)) / C);
            int hit = -1;
            if (gunTab == 1)
            {
                int[] l = GunFamilies.List(GunFamily.None);
                int rows = Mathf.CeilToInt(l.Length / (float)C);
                float ch = Mathf.Min(66f, Mathf.Floor((h - BG * (rows - 1)) / rows));
                for (int i = 0; i < l.Length; i++) if (GunCell(x + i % C * (cw + BG), y + i / C * (ch + BG), cw, ch, l[i], sel, shop)) hit = l[i];
                return hit;
            }
            const float L = 13f, Gap = 4f;
            int n = 0, G = GunFamilies.Order.Length + 1;
            for (int g = 0; g < G; g++) n += (Group(g).Length + C - 1) / C;
            float rh = Mathf.Min(48f, Mathf.Floor((h - L * G - Gap * (G - 1) - BG * (n - G)) / n));
            if (rh < 22f)   // 낮은 화면(720p 모함 창): 한 묶음씩 — 위에서 고름
            {
                if (gunFamFor != sel) { gunFamFor = sel; gunFam = 0; for (int g = 0; g < G; g++) if (System.Array.IndexOf(Group(g), sel) >= 0) gunFam = g; }
                float tx = x;
                for (int g = 0; g < G; g++)
                {
                    string s = FamShort[g];
                    float tw = WU(p9, s) + 10f;
                    Rect r = RU(tx, y, tw, 14f);
                    bool on = gunFam == g, hv = !on && r.Contains(Event.current.mousePosition);
                    if (hv && Event.current.type == EventType.Repaint) hoverBtn = r;
                    T(tx + 5f, y + 1f, s, p9, on ? Act : hv ? Ivory : Soft);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !on) { gunFam = g; Sfx.Play("ui.click"); }
                    tx += tw + 2f;
                }
                y += 16f;
                int[] l = Group(gunFam);
                float ch = Mathf.Min(48f, Mathf.Floor((h - 16f - BG) * 0.5f));
                for (int i = 0; i < l.Length; i++) if (GunCell(x + i % C * (cw + BG), y + i / C * (ch + BG), cw, ch, l[i], sel, shop, true)) { hit = l[i]; gunFamFor = hit; }
                return hit;
            }
            for (int g = 0; g < G; g++)
            {
                int[] l = Group(g);
                FamilyLabel(x, y, w, g < G - 1 ? GunFamilies.Order[g] : GunFamily.None);
                y += L;
                for (int i = 0; i < l.Length; i++) if (GunCell(x + i % C * (cw + BG), y + i / C * (rh + BG), cw, rh, l[i], sel, shop, true)) hit = l[i];
                int rows = (l.Length + C - 1) / C;
                y += rh * rows + BG * (rows - 1) + Gap;
            }
            return hit;
        }
        private int gunFam, gunFamFor = -1;
        private static readonly string[] FamShort = { "민수", "군용", "경쟁 기업", "기본" };
        private static int[] Group(int g) => g < GunFamilies.Order.Length ? GunFamilies.List(GunFamilies.Order[g]) : GunFamilies.Basic;

        private bool GunCell(float gx, float gy, float cw, float ch, int i, int sel, bool shop, bool low = false)
        {
            WeaponDef d = WeaponDefs.All[i];
            GUIStyle st = WU(p9, d.Short) > cw - 5f ? p7 : p9;
            Rect r = RU(gx, gy, cw, ch);
            int slot = shop ? Loadout.SlotOf(i) : Loadout.PickSlotOf(i);
            bool hov = r.Contains(Event.current.mousePosition), own = !shop || Upgrades.Owns(i), poor = !own && Upgrades.WeaponBlock(station, i) != null;
            Fill(r, new Color(0.075f, 0.1f, 0.165f, 1f));
            if (hov) { Fill(r, new Color(Act.r, Act.g, Act.b, 0.16f)); if (Event.current.type == EventType.Repaint) hoverBtn = r; }
            Frame(r, i == sel ? Act : new Color(Ivory.r, Ivory.g, Ivory.b, hov ? 0.6f : slot >= 0 ? 0.5f : 0.14f), P);
            float pn = Mathf.Min(80f, cw - 2f);
            Texture tex = TechIcons.ForWeapon(d.Code);
            if (low)
            {
                pn = Mathf.Floor(Mathf.Min(pn, (ch - 3f) / d.IconH));
                float half = pn * d.IconH * 0.5f, cy = gy + Mathf.Max(half + 2f, ch * 0.5f - 3f), px = pn < cw * 0.8f ? gx + cw - pn - 3f : gx + (cw - pn) * 0.5f;
                if (tex != null) Pic(RU(px, Mathf.Round(cy - pn * 0.5f), pn, pn), tex, poor ? 0.4f : 1f);
                NameFit(gx + 3f + WU(st, d.Short) * 0.5f, gy + ch - (st == p9 ? 11f : 9f), cw - 4f, d.Short, st, poor ? Soft : Ivory);
                if (!own) T(gx + cw - 3f, gy + ch - 9f, Upgrades.ShopPrice(d.Cost).ToString(), p7, poor ? Threat : Ivory, 2);
                if (slot >= 0) KeyCap(gx + 1f, gy + 1f, (slot + 1).ToString(), true);
                if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
                Sfx.Play("ui.click");
                return true;
            }
            if (tex != null) Pic(RU(gx + (cw - pn) * 0.5f, gy + (ch - 11f - pn) * 0.5f + 1f, pn, pn), tex, poor ? 0.4f : 1f);
            NameFit(gx + cw * 0.5f, gy + ch - (st == p9 ? 12f : 10f), cw - 4f, d.Short, st, poor ? Soft : Ivory);
            if (slot >= 0) KeyCap(gx + 1f, gy + 1f, (slot + 1).ToString(), true);
            if (!own) T(gx + cw - 3f, gy + 2f, Upgrades.ShopPrice(d.Cost).ToString(), p7, poor ? Threat : Ivory, 2);
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
            Sfx.Play("ui.click");
            return true;
        }

        // 무기 설명 → 끝 y
        private float GunInfo(float x, float y, float w, WeaponDef d)
        {
            T(x + w, y + 3f, d.Role, p7, Soft, 2);
            TFit(x, y, w - WU(p7, d.Role) - 8f, d.Name, p11, Ivory);
            y += 17f;
            y += TWrap(x, y, w, d.Desc, w9, Ivory) + 3f;
            if (d.AltHint != null) Hint(x, y, "우클릭", d.AltHint, false);
            y += 15f;
            bool cut = d.Kind == WeaponKind.Cutter;
            float cw = Mathf.Floor(w / 5f);
            void S5(int i, string name, string v)
            {
                T(x + i * cw, y, name, p7, Soft);
                Num(x + i * cw, y + 23f, v, false, Ivory);
            }
            S5(0, cut ? "수리" : "피해", cut ? $"{d.RepairHps:0}" : $"{d.Damage:0}" + (d.Pellets > 1 ? $"×{d.Pellets}" : ""));
            S5(1, "초당", $"{d.Rate:0.#}");
            S5(2, cut ? "게이지" : "탄창", cut ? $"{d.Gauge:0}" : $"{d.Mag}");
            S5(3, "재장전", cut ? "-" : $"{d.Reload:0.#}");
            S5(4, "유효", $"{d.RangeNow:0}m");   // v145 유효 사거리 (넘으면 피해 절반)
            return y + 27f;
        }

        // 무기를 넣을 칸 버튼 → 눌렀으면 true
        private bool SlotBtn(float x, float y, float w, float h, int slot, int cur, int sel, bool ok)
        {
            Rect r = RU(x, y, w, h);
            bool same = cur == sel, hov = ok && !same && r.Contains(Event.current.mousePosition);
            Fill(r, hov ? Color.Lerp(Act, Color.white, 0.25f) : ok && !same ? Act : new Color(0.13f, 0.165f, 0.25f, 1f));
            if (hov && Event.current.type == EventType.Repaint) hoverBtn = r;
            Color ink = ok && !same ? InkOn : new Color(Ivory.r, Ivory.g, Ivory.b, 0.7f);
            string a = same ? $"{slot + 1}번 칸에 있음" : $"{slot + 1}번 칸에 넣기";
            T(x + w * 0.5f, y + (h >= 26f && !same ? 3f : Mathf.Floor((h - 10f) * 0.5f)), a, p9, ink, 1, !(ok && !same));
            if (h >= 26f && !same) T(x + w * 0.5f, y + 15f, $"지금 {WeaponDefs.All[cur].Short}", p7, ink, 1, !ok);
            return GUI.Button(r, GUIContent.none, GUIStyle.none) && ok && !same;
        }

        // 모함 '화기': 가져갈 두 정
        private void DrawWeaponsTab(Rect mid, Rect r, float k)
        {
            Rect note = ShipPanel(r, k, "화기", "작전에 들고 갈 무기 두 정", out float px, out float pw, out float py, "작전 중에는 무기고 모듈에서 바꿔 들 수 있음");
            float x = Mathf.Ceil(px / P), w = Mathf.Floor(pw / P), y = Mathf.Ceil(py / P), end = Mathf.Floor(note.y / P) - 8f;
            listSel = Mathf.Clamp(listSel, 0, WeaponDefs.All.Length - 1);
            float bh = end - y > 340f ? 28f : 20f, info = 74f + TWrapH(WeaponDefs.All[listSel].Desc, w), gh = Mathf.Min(end - y - bh - info - 14f, GunTabH + 340f);
            int hit = GunGrid(x, y, w, gh, listSel, false);
            if (hit >= 0) listSel = hit;
            y += gh + 8f;
            WeaponDef d = WeaponDefs.All[listSel];
            y = GunInfo(x, y, w, d) + 4f;
            float sw = Mathf.Floor((w - BG) * 0.5f);
            for (int i = 0; i < Loadout.Slots; i++)
                if (SlotBtn(x + i * (sw + BG), y, sw, bh, i, Loadout.Pick(i), listSel, true)) { Loadout.SetPick(i, listSel); Sfx.Play("fp.draw"); }
            MenuCamera.WeaponCode = d.Code;   // v085 조병창 진열 탁자 위 실제 모델
        }

        private float TWrapH(string s, float w) => Mathf.Ceil(w9.CalcHeight(new GUIContent(s), w * P) / P);

        // 무기고: 왼쪽 = 무기 그림 칸(탭 0) · 소모품·강화 목록 / 오른쪽 = 모델 · 설명 · 버튼
        private void DrawArmoryShop()
        {
            ArmoryModule am = ArmoryModule.Open;
            if (am == null) return;
            float W = Mathf.Min(VW - 40f, 560f), H = Mathf.Min(VH - 60f, 380f), x0 = Mathf.Round((VW - W) * 0.5f), y0 = Mathf.Round((VH - H) * 0.46f);
            BoxU(x0, y0, W, H, new Color(Navy.r, Navy.g, Navy.b, 0.95f));
            Frame(RU(x0, y0, W, H), new Color(Ivory.r, Ivory.g, Ivory.b, 0.3f), P);
            uiRects.Add(RU(x0, y0, W, H));
            float x = x0 + 12f, y = y0 + 10f, iw = W - 24f;
            T(x, y, $"무기고 {am.Level}단계", p11, Ivory);
            float nw = Num(x + iw, y + 13f, $"{station.He3:0}", false, Ivory, 2);
            T(x + iw - nw - 4f, y + 4f, "He-3", p7, Soft, 2);
            // 탭
            string[] tabs = { "무기", "소모품", "강화" };
            float tx = x + 110f;
            for (int i = 0; i < tabs.Length; i++)
            {
                float tw = WU(p9, tabs[i]) + 16f;
                Rect tr = RU(tx, y - 2f, tw, 17f);
                bool on = ArmoryModule.Tab == i, hv = tr.Contains(Event.current.mousePosition);
                if (hv && Event.current.type == EventType.Repaint) hoverBtn = tr;
                T(tx + tw * 0.5f, y + 1f, tabs[i], p9, on ? Act : hv ? Ivory : Soft, 1);
                if (on) BoxU(tx + 6f, y + 14f, tw - 12f, 1f, Act);
                if (GUI.Button(tr, GUIContent.none, GUIStyle.none) && !on) { ArmoryModule.Tab = i; ArmoryModule.Focus = -1; Sfx.Play("ui.click"); }
                tx += tw + 4f;
            }
            KeyCap(tx + 2f, y + 1f, "Tab", true);
            y += 24f;
            float lw = Mathf.Floor(iw * 0.6f), rx = x + lw + 12f, rw = iw - lw - 12f, bot = y0 + H - 22f;
            if (ArmoryModule.Tab == 0) ShopGuns(am, x, y, lw, bot, rx, rw);
            else ShopItems(x, y, lw, bot, rx, rw);
            T(x, y0 + H - 14f, am.Near ? "탄약 보충 중" : "20m 안에 있으면 탄약이 저절로 참", p7, am.Near ? Act : Soft);
            Hint(x + iw - HintW("F", "닫기"), y0 + H - 15f, "F", "닫기");
        }

        private void ShopPic(float x, ref float y, float w, string code)
        {
            float h = Mathf.Round(w * 0.5f);
            Texture tex = code != null ? WeaponPreview.Show(code) : null;
            if (code == null) WeaponPreview.Hide();
            if (tex != null) PixelRender.DrawImage(RU(x, y, w, h), tex);
            y += h + 4f;
        }

        private void ShopGuns(ArmoryModule am, float x, float y, float lw, float bot, float rx, float rw)
        {
            if (ArmoryModule.Focus < 0 || ArmoryModule.Focus >= WeaponDefs.All.Length) ArmoryModule.Focus = player.WeaponIndex;
            int hit = GunGrid(x, y, lw, bot - y - 4f, ArmoryModule.Focus, true, am);
            if (hit >= 0) ArmoryModule.Focus = hit;
            int sel = ArmoryModule.Focus;
            WeaponDef d = WeaponDefs.All[sel];
            float ry = y;
            ShopPic(rx, ref ry, rw, d.Code);
            ry = GunInfo(rx, ry, rw, d);
            bool own = Upgrades.Owns(sel);
            string why = own ? null : Upgrades.WeaponBlock(station, sel);
            float bh = 28f, sw = Mathf.Floor((rw - BG) * 0.5f), by = bot - bh - 4f;
            if (!own) T(rx, by - 12f, why ?? $"사기  He-3 {Upgrades.ShopPrice(d.Cost)}", p7, why != null ? Threat : Ivory);
            for (int i = 0; i < Loadout.Slots; i++)
                if (SlotBtn(rx + i * (sw + BG), by, sw, bh, i, Loadout.Now(i), sel, why == null && !Paused)) ArmoryModule.PutWeapon(i, sel);
        }

        private void ShopItems(float x, float y, float lw, float bot, float rx, float rw)
        {
            List<ArmoryModule.Entry> items = ArmoryModule.Entries(station);
            if (ArmoryModule.Focus < 0 || ArmoryModule.Focus >= items.Count) ArmoryModule.Focus = 0;
            float rh = Mathf.Min(34f, Mathf.Floor((bot - y - 4f) / Mathf.Max(1, items.Count)));
            for (int i = 0; i < items.Count; i++, y += rh)
            {
                ArmoryModule.Entry e = items[i];
                Rect r = RU(x, y, lw, rh - 2f);
                bool hv = r.Contains(Event.current.mousePosition), done = e.Why == "최고" || e.Why == "가득";
                Fill(r, new Color(0.075f, 0.1f, 0.165f, 1f));
                if (hv) { Fill(r, new Color(Act.r, Act.g, Act.b, 0.16f)); if (Event.current.type == EventType.Repaint) hoverBtn = r; }
                Frame(r, i == ArmoryModule.Focus ? Act : new Color(Ivory.r, Ivory.g, Ivory.b, hv ? 0.6f : 0.14f), P);
                float ty = y + Mathf.Floor((rh - 2f - (rh >= 28f ? 22f : 10f)) * 0.5f);
                KeyCap(x + 5f, ty, (i + 1).ToString(), e.Can);
                float pw = T(x + lw - 6f, ty + 1f, e.Can ? e.Price : e.Why, p7, done ? Soft : e.Can ? Ivory : Threat, 2);
                TFit(x + 20f, ty, lw - 34f - pw, e.Name, p9, e.Can || done ? Ivory : Soft);
                if (rh >= 28f) FitLeft(RU(x + 20f, ty + 13f, lw - 26f, 10f), e.Info, p7, Soft);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { ArmoryModule.Focus = i; Sfx.Play("ui.click"); }
            }
            if (items.Count == 0) return;
            WeaponPreview.Hide();
            ArmoryModule.Entry fe = items[ArmoryModule.Focus];
            float ry = y - rh * items.Count + 4f;
            TFit(rx, ry, rw, fe.Name, p11, Ivory);
            TWrap(rx, ry + 19f, rw, fe.Info, w9, Ivory);
            bool full = fe.Why == "최고" || fe.Why == "가득";
            Rect br = RU(rx, bot - 28f, rw, 24f);
            bool hov = fe.Can && br.Contains(Event.current.mousePosition);
            Fill(br, hov ? Color.Lerp(Act, Color.white, 0.25f) : fe.Can ? Act : new Color(0.13f, 0.165f, 0.25f, 1f));
            if (hov && Event.current.type == EventType.Repaint) hoverBtn = br;
            T(rx + rw * 0.5f, bot - 21f, fe.Can ? $"사기  {fe.Price}" : fe.Why, p9, fe.Can ? InkOn : full ? Soft : Threat, 1, !fe.Can);
            if (GUI.Button(br, GUIContent.none, GUIStyle.none) && !Paused) ArmoryModule.TryBuy(fe);
        }
    }
}
