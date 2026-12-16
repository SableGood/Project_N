using UnityEngine;

namespace ProjectN
{
    // v061 주인공 기체 HERO01 조종 HUD (GrayboxHUD의 일부) — 청록 (선외 활동 = 하늘색 · 사수석 = 주황과 다르게)
    //  가운데: 조준 원 (화면 가운데 = 위 포탑이 겨눌 곳, 둘레 눈금 넷) · 포탑이 실제로 겨눈 곳 (작은 네모, 돌아가는 중이면 따라옴)
    //          기수 표시 (W자 = 기체 정면) · 진행 방향 표시 (날개 달린 원 = 실제로 가는 쪽)
    //  조준점 둘레 큰 호: 왼쪽 = 선체 · 오른쪽 = 기관포 과열 · 아래 가운데 = 부스트 막대 · 오른쪽 아래 = 겨눈 표적 이름·거리·체력
    //  가운데 큰 글씨: 발진 준비 3·2·1 → 발진 · 자동 귀환 중 · 착함 · 작전 구역 경계 · 에너지 부족
    //  왼쪽 아래 = 기체 상태 창 (정거장 뷰 상태 창처럼): 선체 · 에너지(남은 초) · 부스트 · 기관포 열 · 속도·정거장 거리 · 정거장 코어·궤도
    //  오른쪽 아래 = 무장·조작 창
    //  v100 조종 개편: 고정 무장 기체는 기수 십자(무장이 모이는 300m 점) · 표적 괄호(조준원 가까운 적) · 이름 = 고른 기체
    //  v102 가운데 원 = 기수 (카메라가 기체 뒤에 붙음) · 왼쪽 세로 막대 = 앞 속도 (순항 = 위 끝 · 아래 = 후진)
    public partial class GrayboxHUD
    {
        private static readonly Color HeroDim = new Color(0.22f, 0.68f, 0.58f), HeroBg = new Color(0.01f, 0.09f, 0.08f, 0.45f);
        private static Color HeroCol => HangarModule.HeroCol;

        private void DrawHero(float k)
        {
            HangarModule hg = HangarModule.Piloted;
            if (hg == null || hg.Ship == null) return;
            Transform s = hg.Ship.transform;
            float cx = Mathf.Round(Screen.width * 0.5f), cy = Mathf.Round(Screen.height * 0.5f), th = Mathf.Max(1f, Mathf.Round(2f * k));
            DrawCompass(k, Vector2.zero);
            float R = Screen.height * 0.27f;
            DrawLadder(cx, cy, R, k);
            bool cockpit = orbit.HeroZoom > 0.9f;

            // 기수 (W자): 기체 정면 400m
            if (ScreenOf(s.position + s.forward * 400f, out Vector2 bs))
            {
                float w = 13f * k, t = Mathf.Max(1f, 1.3f * k);
                Color bc = new Color(HeroCol.r, HeroCol.g, HeroCol.b, 0.75f);
                Seg(bs + new Vector2(-w * 1.9f, 0f), bs + new Vector2(-w, 0f), bc, t);
                Seg(bs + new Vector2(-w, 0f), bs + new Vector2(-w * 0.5f, w * 0.55f), bc, t);
                Seg(bs + new Vector2(-w * 0.5f, w * 0.55f), bs, bc, t);
                Seg(bs, bs + new Vector2(w * 0.5f, w * 0.55f), bc, t);
                Seg(bs + new Vector2(w * 0.5f, w * 0.55f), bs + new Vector2(w, 0f), bc, t);
                Seg(bs + new Vector2(w, 0f), bs + new Vector2(w * 1.9f, 0f), bc, t);
            }
            // 진행 방향 (2m/s 넘게 움직일 때): 원 + 양 날개 + 위 꼬리
            if (hg.SpeedNow > 2f && ScreenOf(s.position + hg.Velocity.normalized * 400f, out Vector2 vs))
            {
                float r0 = 6f * k, t = Mathf.Max(1f, 1.2f * k);
                Color vc = new Color(1f, 1f, 1f, 0.7f);
                Poly(vs.x, vs.y, r0, 16, 0f, vc, t, 0f);
                Seg(vs + new Vector2(-r0 - 9f * k, 0f), vs + new Vector2(-r0, 0f), vc, t);
                Seg(vs + new Vector2(r0, 0f), vs + new Vector2(r0 + 9f * k, 0f), vc, t);
                Seg(vs + new Vector2(0f, -r0), vs + new Vector2(0f, -r0 - 6f * k), vc, t);
            }
            // v100 고정 무장: 기수 십자 (무장이 모이는 점) · 조준원을 이것에 겹치면 맞음
            if (!hg.Ship.HasTurret && ScreenOf(s.position + s.forward * hg.Converge, out Vector2 gs))
            {
                float q = 7f * k, t = Mathf.Max(1f, 1.4f * k);
                Color gcl = new Color(1f, 1f, 1f, 0.85f);
                Seg(gs + new Vector2(-q, 0f), gs + new Vector2(-q * 0.35f, 0f), gcl, t);
                Seg(gs + new Vector2(q * 0.35f, 0f), gs + new Vector2(q, 0f), gcl, t);
                Seg(gs + new Vector2(0f, -q), gs + new Vector2(0f, -q * 0.35f), gcl, t);
                Seg(gs + new Vector2(0f, q * 0.35f), gs + new Vector2(0f, q), gcl, t);
            }
            // v100 표적 괄호: 조준원에서 가장 가까운 적 (화면 반지름 R 안 · 800m 안)
            Debris lockT = HeroLockTarget(hg, cx, cy, R);
            if (lockT != null && !hg.LockLook && ScreenOf(lockT.transform.position, out Vector2 ls))
            {
                float q = 18f * k, t = Mathf.Max(1f, 1.4f * k), l = q * 0.45f;
                Color lc = EnemyCol;
                foreach (Vector2 sg in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
                {
                    Vector2 c0 = ls + new Vector2(sg.x * q, sg.y * q);
                    Seg(c0, c0 - new Vector2(sg.x * l, 0f), lc, t);
                    Seg(c0, c0 - new Vector2(0f, sg.y * l), lc, t);
                }
                float dd = Vector3.Distance(s.position, lockT.transform.position);
                Text(new Rect(ls.x - uL * 4f, ls.y + q + 2f * k, uL * 8f, uS * 1.3f), $"{dd:0}m", tiny, lc, TextAnchor.MiddleCenter, false);
                // v101 리드 조준점 (탄속 있는 무장): 표적이 갈 곳 = 탄이 닿는 시간 뒤 (상대 속도)
                if (hg.LeadSpeed > 0f)
                {
                    Vector3 rv = lockT.Velocity - hg.Velocity, tp = lockT.transform.position;
                    float tt = dd / hg.LeadSpeed;
                    for (int it = 0; it < 2; it++) tt = Vector3.Distance(s.position, tp + rv * tt) / hg.LeadSpeed;
                    if (ScreenOf(tp + rv * tt, out Vector2 lp))
                    {
                        float dq = 6f * k, lt = Mathf.Max(1f, 1.3f * k);
                        Seg(lp + new Vector2(0f, -dq), lp + new Vector2(dq, 0f), lc, lt);
                        Seg(lp + new Vector2(dq, 0f), lp + new Vector2(0f, dq), lc, lt);
                        Seg(lp + new Vector2(0f, dq), lp + new Vector2(-dq, 0f), lc, lt);
                        Seg(lp + new Vector2(-dq, 0f), lp + new Vector2(0f, -dq), lc, lt);
                        Seg(ls, lp, new Color(lc.r, lc.g, lc.b, 0.35f), Mathf.Max(1f, k));
                    }
                }
            }
            // v100 스로틀 (조준원 왼쪽 세로 막대): 위 = 앞으로 · 가운데 아래 짧은 칸 = 뒤로
            {
                float tw = Mathf.Max(3f, Mathf.Round(6f * k)), thh = R * 0.9f, tx = Mathf.Round(cx - R * 1.12f), ty = Mathf.Round(cy - thh * 0.5f);
                float zero = ty + thh * 0.8f;   // 0 위치 (아래 20% = 뒤)
                Fill(new Rect(tx, ty, tw, thh), new Color(1f, 1f, 1f, 0.1f));
                float th1 = Mathf.Clamp(hg.Throttle01, -0.4f, 1f);
                if (th1 >= 0f) Fill(new Rect(tx, zero - thh * 0.8f * th1, tw, thh * 0.8f * th1), hg.Boosting ? Color.white : HeroCol);
                else Fill(new Rect(tx, zero, tw, thh * 0.8f * -th1), ChunkCol);
                Fill(new Rect(tx - 3f * k, zero, tw + 6f * k, Mathf.Max(1f, k)), Color.white);
                Text(new Rect(tx - uL * 4.4f, ty - uS * 1.5f, uL * 9f, uS * 1.4f), hg.Boosting ? "부스트" : th1 < -0.02f ? "후진" : $"전진 {th1 * 100f:0}%", tiny, hg.Boosting ? Color.white : th1 < 0f ? ChunkCol : HeroCol, TextAnchor.MiddleCenter, false);
            }
            // 포탑이 실제로 겨눈 곳
            if (hg.Ship.HasTurret && hg.Ship.TurretPitch != null && ScreenOf(hg.Ship.TurretPitch.position + hg.Ship.TurretForward * Mathf.Clamp(hg.AimDist, 30f, 400f), out Vector2 ts))
            {
                float q = 5f * k;
                Frame(new Rect(ts.x - q, ts.y - q, q * 2f, q * 2f), new Color(1f, 1f, 1f, 0.55f), Mathf.Max(1f, th * 0.5f));
            }
            // 조준 원 + 눈금 넷 (과열이면 붉게)
            Color cc = hg.Overheated ? Threat : new Color(HeroCol.r, HeroCol.g, HeroCol.b, 0.95f);
            float r = 16f * k;
            if (!hg.LockLook)
            {
                Poly(cx, cy, r, 32, 0f, new Color(cc.r, cc.g, cc.b, 0.85f), th, 0f);
                float tk = 6f * k;
                Fill(new Rect(cx - th * 0.5f, cy - r - tk - 2f * k, th, tk), cc);
                Fill(new Rect(cx - th * 0.5f, cy + r + 2f * k, th, tk), cc);
                Fill(new Rect(cx - r - tk - 2f * k, cy - th * 0.5f, tk, th), cc);
                Fill(new Rect(cx + r + 2f * k, cy - th * 0.5f, tk, th), cc);
                Fill(new Rect(cx - th * 0.5f, cy - th * 0.5f, th, th), cc);
                DrawTurretHit(cx, cy, r + 6f * k, k);
            }

            // 큰 호: 왼쪽 선체 · 오른쪽 과열
            float ax = R * 0.891f, ay = cy - R * 0.454f - uS * 1.7f;
            bool hit = Time.time - hg.LastCrashTime < 0.2f;
            Color hc = hit ? Color.white : hg.Hull01 < 0.3f ? Threat : HeroCol;
            Arc(cx, cy, R, true, hg.Hull01, hc, k);
            Text(new Rect(cx - ax - uL * 4f, ay, uL * 8f, uS * 1.5f), $"선체 {hg.Hull01 * 100f:0}%", small, hc, TextAnchor.MiddleCenter);
            float h = hg.Heat01;
            Color gc = hg.Overheated ? (Mathf.Repeat(Time.time, 0.4f) < 0.22f ? Threat : Color.white) : Color.Lerp(HeroCol, Threat, Mathf.InverseLerp(0.6f, 1f, h));
            Arc(cx, cy, R, false, h, gc, k);
            Text(new Rect(cx + ax - uL * 4f, ay, uL * 8f, uS * 1.5f), hg.Overheated ? "과열" : $"과열 {h * 100f:0}%", small, gc, TextAnchor.MiddleCenter);
            // 부스트 막대 (호 아래 가운데)
            float bw = R * 0.7f, bh = Mathf.Max(3f, Mathf.Round(5f * k)), by = Mathf.Round(cy + R * 0.62f);
            Color boc = hg.Boosting ? Color.Lerp(HeroCol, Color.white, 0.5f) : hg.Boost01 < 0.3f ? ChunkCol : HeroCol;
            Bar(new Rect(Mathf.Round(cx - bw * 0.5f), by, bw, bh), hg.Boost01, boc);
            Text(new Rect(cx - bw * 0.5f, by + bh + 2f * k, bw, uS * 1.4f), hg.Boosting ? "부스트" : "Shift 부스트", tiny, boc, TextAnchor.MiddleCenter, false);
            // 속도 (조준점 왼쪽 아래) · 표적 (오른쪽 아래)
            float lx = cx - R * 0.42f - uL * 10f, ly = cy + R * 0.38f, lh = uS * 1.5f;
            Text(new Rect(lx, ly, uL * 10f, lh), $"{hg.SpeedNow:000} m/s", label, hg.Boosting ? Color.white : HeroCol, TextAnchor.MiddleRight);
            Text(new Rect(lx, ly + lh, uL * 10f, lh), $"정거장 {hg.ZoneDist:0}m", small, hg.ZoneDist > HangarModule.ZoneWarn ? ChunkCol : Dim, TextAnchor.MiddleRight);
            Debris a = hg.AimDebris;
            if (a != null && a.Alive && !hg.LockLook)
            {
                float tx = cx + R * 0.42f, ty = ly;
                bool inRange = hg.AimDist <= hg.EffRange;
                Color ac = a.Kind == TargetKind.Enemy ? EnemyCol : inRange ? ChunkCol : Dim;
                string nm = a is Enemy e ? e.Def.Name : a.Label;
                Text(new Rect(tx, ty, uL * 14f, lh), $"{nm} {hg.AimDist:0}m" + (inRange ? "" : " · 유효 사거리 밖"), small, ac, TextAnchor.MiddleLeft);
                float tw = uL * 5f, tb = Mathf.Max(2f, 3f * k);
                Fill(new Rect(tx, ty + lh + 2f * k, tw, tb), new Color(1f, 1f, 1f, 0.15f));
                Fill(new Rect(tx, ty + lh + 2f * k, tw * a.Hp01, tb), ac);
            }

            // 가운데 큰 글씨
            string big1 = null;
            Color big1c = HeroCol;
            if (hg.State == HangarModule.Mode.Launching)
            {
                if (hg.Catapult) big1 = "발진";
                else big1 = $"발진 준비 {Mathf.CeilToInt((1f - hg.Prep01) * 3f)}";
            }
            else if (hg.State == HangarModule.Mode.Returning) { big1 = "자동 귀환 중 · F = 수동 조종"; big1c = SelectCol; }
            else if (hg.State == HangarModule.Mode.Landing) { big1 = "착함"; big1c = SelectCol; }
            else if (hg.ZoneDist > HangarModule.ZoneWarn && Mathf.Repeat(Time.time, 0.8f) < 0.5f) { big1 = "작전 구역 경계"; big1c = ChunkCol; }
            else if (hg.SortieLeft < 12f && Mathf.Repeat(Time.time, 0.8f) < 0.5f) { big1 = $"에너지 부족 · {hg.SortieLeft:0}초 뒤 자동 귀환"; big1c = ChunkCol; }
            else if (hg.Overheated) { big1 = "과열 · 냉각 중"; big1c = Threat; }
            if (hg.Guiding) { big1 = $"크루즈 미사일 유도 · 마우스로 조종 · {CruiseMissile.Life * (1f - hg.Guided.Age01):0}초"; big1c = HeroCol; }   // v103
            else if (hg.Stealthed && big1 == null) { big1 = "은신"; big1c = HeroDim; }
            if (big1 != null) Text(new Rect(cx - 300f * k, cy + R * 0.5f - uL * 2f, 600f * k, uL * 1.6f), big1, title, big1c, TextAnchor.MiddleCenter);
            if (cockpit) Text(new Rect(cx - 200f * k, cy - R - uS * 2f, 400f * k, uS * 1.4f), "조종석 · V 3인칭", tiny, HeroDim, TextAnchor.MiddleCenter, false);

            DrawHeroStatus(hg, k);
            DrawHeroWeapon(hg, k);
        }

        // 왼쪽 아래: 기체 상태 (정거장 뷰 상태 창처럼 줄마다 이름 · 막대 · 값)
        private void DrawHeroStatus(HangarModule hg, float k)
        {
            float w = Mathf.Round(340f * k), lh = Mathf.Round(uL * 1.3f), pad = Mathf.Round(8f * k);
            float h = lh * 7f + pad * 2f;
            Rect r = new Rect(16f * k, Screen.height - (uT * 1.5f + 10f * k) - h, w, h);
            Fill(r, HeroBg);
            Fill(new Rect(r.x, r.y, r.width, Mathf.Max(1f, Mathf.Round(k))), new Color(HeroCol.r, HeroCol.g, HeroCol.b, 0.55f));
            float x = r.x + 10f * k, y = r.y + pad, cw = r.width - 20f * k, labW = uL * 3.6f, valW = uL * 4.8f, bh = Mathf.Max(3f, Mathf.Round(6f * k));
            float barW = cw - labW - valW;
            Text(new Rect(x, y, cw, lh), hg.Ship.Title, title, HeroCol, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, cw, lh), $"격납고 Lv{hg.Level} · " + (hg.State == HangarModule.Mode.Manual ? "F 자동 귀환" : hg.State == HangarModule.Mode.Returning ? "F 수동 조종" : hg.StatusText), small, HeroDim, TextAnchor.MiddleRight);
            y += lh;
            void Row(string name, float v01, Color c, string val)
            {
                Text(new Rect(x, y, labW, lh), name, label, HeroDim, TextAnchor.MiddleLeft);
                Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), v01, c);
                Text(new Rect(x + labW + barW, y, valW, lh), val, label, c, TextAnchor.MiddleRight);
                y += lh;
            }
            bool hit = Time.time - hg.LastCrashTime < 0.2f;
            Row("선체", hg.Hull01, hit ? Color.white : Color.Lerp(Threat, HeroCol, hg.Hull01), $"{hg.Hull01 * 100f:0}%");
            float e = hg.Energy01;
            Row("에너지", e, e < 0.2f ? (Mathf.Repeat(Time.time, 0.5f) < 0.3f ? Threat : Color.white) : e < 0.4f ? ChunkCol : HeroCol, $"{hg.SortieLeft:0}초");
            Row("부스트", hg.Boost01, hg.Boosting ? Color.white : hg.Boost01 < 0.3f ? ChunkCol : HeroCol, $"{hg.Boost01 * 100f:0}%");
            Row("기관포 열", hg.Heat01, hg.Overheated ? Threat : hg.Heat01 > 0.7f ? ChunkCol : HeroCol, hg.Overheated ? "과열" : $"{hg.Heat01 * 100f:0}%");
            Text(new Rect(x, y, cw, lh), $"속도 {hg.SpeedNow:0} m/s · 정거장 {hg.ZoneDist:0}m", small, hg.ZoneDist > HangarModule.ZoneWarn ? ChunkCol : HeroDim, TextAnchor.MiddleLeft);
            y += lh;
            // 정거장 한 줄 (코어 · 궤도)
            StationSection core = station.Core;
            float hp01 = core != null ? core.Hp01 : 1f;
            Color sc = core != null && Time.time - core.LastHitTime < 0.15f ? Color.white : Color.Lerp(Threat, Accent, hp01);
            Text(new Rect(x, y, cw, lh), $"사령부 {hp01 * 100f:0}% · 궤도 {station.Orbit:0}%", small, sc, TextAnchor.MiddleLeft);
        }

        // 오른쪽 아래: 무장·조작
        private void DrawHeroWeapon(HangarModule hg, float k)
        {
            float w = Mathf.Round(380f * k), lh = Mathf.Round(uL * 1.3f), pad = Mathf.Round(8f * k);
            float ph = lh * 6f + pad * 2f;
            Rect pr = new Rect(Screen.width - w - 16f * k, Screen.height - ph - (uT * 1.5f + 10f * k), w, ph);
            Fill(pr, HeroBg);
            Fill(new Rect(pr.x, pr.y, pr.width, Mathf.Max(1f, Mathf.Round(k))), new Color(HeroCol.r, HeroCol.g, HeroCol.b, 0.55f));
            float x = pr.x + 10f * k, y = pr.y + pad, cw = pr.width - 20f * k;
            bool turret = hg.Ship.HasTurret;
            Text(new Rect(x, y, cw, lh), HeroWeaponName(hg), title, HeroCol, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, cw, lh), $"유효 사거리 {hg.EffRange:0}m", small, HeroDim, TextAnchor.MiddleRight);
            y += lh;
            string howTo = hg.NoWeapons ? "무장 없음 · 모함 우주선 탭에서 달기" : turret ? "좌클릭 연사 · 조준원 쪽으로 터렛이 돎" : "좌클릭 연사 · 기수 십자를 표적에 겹침";
            if (hg.LeadSpeed > 0f && !hg.NoWeapons) howTo += " · ◇ = 리드";
            Text(new Rect(x, y, cw, lh), hg.Overheated ? "과열 · 식을 때까지 사격 불가" : howTo, label, hg.Overheated || hg.NoWeapons ? Threat : Color.white, TextAnchor.MiddleLeft);
            y += lh;
            float bh = Mathf.Max(3f, Mathf.Round(6f * k));
            Bar(new Rect(x, y + (lh - bh) * 0.5f, cw, bh), 1f - hg.Heat01, hg.Overheated ? Threat : hg.Heat01 > 0.7f ? ChunkCol : HeroCol);
            y += lh;
            // v103 고유 스킬 (R)
            {
                string sn = hg.SkillName;
                string st = sn == null ? "R · 고유 스킬 없음" : hg.Skill == HangarModule.SkillState.Active ? $"R · {sn} · 사용 중" + (hg.Ship.Def.Code == "F11" ? " (R 해제)" : hg.Guiding ? $" · 미사일 {CruiseMissile.Life * (1f - hg.Guided.Age01):0}초" : $" {hg.SkillLeft:0.0}초")
                    : hg.Skill == HangarModule.SkillState.Cooldown ? $"R · {sn} · 재사용 {hg.SkillLeft:0}초" : $"R · {sn} · 준비";
                Color sc2 = hg.Skill == HangarModule.SkillState.Active ? Color.white : hg.Skill == HangarModule.SkillState.Ready ? HeroCol : HeroDim;
                Text(new Rect(x, y, cw, lh), st, label, sc2, TextAnchor.MiddleLeft);
                y += lh;
            }
            Text(new Rect(x, y, cw, lh), "마우스 = 조준 (기체가 따라 돎) · W 전진 · S 후진 · X 급정지 · Shift 부스트", small, HeroDim, TextAnchor.MiddleLeft);
            y += lh;
            Text(new Rect(x, y, cw, lh), "A/D 선회 · Q/E 기울이기 · Space/Ctrl 위아래 · R 스킬 · V·휠 시점 · F 귀환", small, HeroDim, TextAnchor.MiddleLeft);
        }

        // v100 무장 이름: HERO01 = 위 포탑 기관포 · 함재기 = 단 무장 (같은 것끼리 묶음 · 사격 동작은 아직 공통 기관포)
        private static string HeroWeaponName(HangarModule hg)
        {
            FighterDef d = hg.Ship.Def;
            if (d == null || d.Code == Fighters.Hero) return "위 포탑 기관포";
            var names = new System.Collections.Generic.List<string>();
            var counts = new System.Collections.Generic.List<int>();
            for (int i = 0; i < d.Slots.Length; i++)
            {
                CraftWeaponDef w = Fighters.Equipped(d, i);
                string n = w != null ? w.Name : "비어 있음";
                int at = names.IndexOf(n);
                if (at < 0) { names.Add(n); counts.Add(1); } else counts[at]++;
            }
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < names.Count; i++) sb.Append(i > 0 ? " · " : "").Append(names[i]).Append(counts[i] > 1 ? " ×" + counts[i] : "");
            return sb.ToString();
        }

        // v100 표적 괄호: 조준원(화면 가운데)에서 가장 가까운 적 · 화면 반지름 R 안 · 800m 안 (0.2초마다 다시 고름)
        private Debris heroLock;
        private float heroLockAt = -1f;

        private Debris HeroLockTarget(HangarModule hg, float cx, float cy, float R)
        {
            if (hg.Ship is FighterShip) return hg.LockTarget != null && hg.LockTarget.Alive ? hg.LockTarget : null;   // v101 함재기 = 무장 락온과 같은 표적
            if (Time.time < heroLockAt && heroLock != null && heroLock.Alive) return heroLock;
            heroLockAt = Time.time + 0.2f;
            heroLock = null;
            float best = R * R;
            Vector3 sp = hg.Ship.transform.position;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || d.Kind != TargetKind.Enemy) continue;
                if ((d.transform.position - sp).sqrMagnitude > 800f * 800f) continue;
                if (!ScreenOf(d.transform.position, out Vector2 p)) continue;
                float dd = (p.x - cx) * (p.x - cx) + (p.y - cy) * (p.y - cy);
                if (dd < best) { best = dd; heroLock = d; }
            }
            return heroLock;
        }
    }
}
