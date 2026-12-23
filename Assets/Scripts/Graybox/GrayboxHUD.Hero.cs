using System.Collections.Generic;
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
            bool cockpit = orbit.PilotCockpit;   // v122 발진 1인칭 연출 포함 (예전 = 휠만)

            // 기수 (W자): 기체 정면 400m — v123 포탑 기체만 (고정 무장 기체는 무장 조준점이 곧 기수 · 사용자: 조준점이 3개)
            Vector2 mainRet = new Vector2(cx, cy);   // v123 명중 표시를 그릴 곳 = 무장 조준점
            if (hg.Ship.HasTurret && ScreenOf(s.position + s.forward * 400f, out Vector2 bs))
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
                Color vc = new Color(1f, 1f, 1f, 0.4f);   // v123 흐리게 (조준점과 헷갈리지 않게)
                Poly(vs.x, vs.y, r0, 16, 0f, vc, t, 0f);
                Seg(vs + new Vector2(-r0 - 9f * k, 0f), vs + new Vector2(-r0, 0f), vc, t);
                Seg(vs + new Vector2(r0, 0f), vs + new Vector2(r0 + 9f * k, 0f), vc, t);
                Seg(vs + new Vector2(0f, -r0), vs + new Vector2(0f, -r0 - 6f * k), vc, t);
            }
            // v100 고정 무장: 기수 십자 (무장이 모이는 점) · 조준원을 이것에 겹치면 맞음 · v106 조준 보정(6°) 안이면 조준원 위로 붙음
            //  v116 보정 0 = 총알은 늘 이 십자로 감 → 더 크고 또렷하게 (사격 조준점) · 가운데 점
            //  v120 조준 보조가 걸리면(표적 괄호의 리드 점이 십자 4° 안) 붉게 + 둘레 원 = 지금 쏘면 적에게 붙음
            //  v123 십자 = 카메라에서 기수 방향의 소실점 (그 밑에 보이는 것에 총이 모임 · 시차 없음) · 모양 = 첫 무장 종류 · 색 = 기체 분사색을 섞은 흰색
            Color retCol = hg.Overheated ? new Color(Threat.r, Threat.g, Threat.b, 0.6f) : Color.Lerp(Color.white, hg.Ship.EngineCol, 0.4f);
            if (!hg.Ship.HasTurret && ScreenOf(hg.GunPoint, out Vector2 gs))
            {
                mainRet = gs;
                DrawGunReticle(gs, hg.PrimaryKind, hg.PrimarySpread, hg.AssistReady ? EnemyCol : retCol, k, hg.AssistReady, hg.AssistFiring);
            }
            // v116 포탑 기체(HERO01 · Drift): 포탑이 실제로 겨눈 곳 = 마름모 (총알이 가는 곳 · 조준원을 빠르게 따라감)
            if (hg.Ship.HasTurret && hg.Ship.TurretPitch != null)
            {
                Vector3 tp = hg.Ship.TurretPitch.position;
                float dist = Mathf.Clamp(Vector3.Distance(tp, hg.AimPoint), 60f, 900f);
                if (ScreenOf(tp + hg.Ship.TurretForward * dist, out Vector2 tAim))   // v118 이름 ts → tAim (CS0136)
                {
                    mainRet = tAim;
                    DrawGunReticle(tAim, hg.PrimaryKind, hg.PrimarySpread, retCol, k, false, false);   // v123 무장마다 모양 (예전 = 마름모)
                }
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
                // v101 리드 조준점 (탄속 있는 무장): 표적이 갈 곳 = 탄이 닿는 시간 뒤 · v123 무장과 같은 계산 (표적 세상 속도 · 탄은 쏜 방향 속도만 물려받음)
                if (hg.HudLead(lockT, out Vector3 leadW))
                {
                    if (ScreenOf(leadW, out Vector2 lp))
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
            // v120 ForwardSwept 요격 일제 사격: 잠금 원(조준 둘레 22°) · 잠그는 중 = 좁아지는 꺾쇠 · 잠김 = 마름모 · 몇/6 (R 떼면 발사)
            if (hg.VolleyLocking && cam != null)
            {
                float rr = Screen.height * 0.5f * Mathf.Tan(Mathf.Clamp(Tuning.VolleyCone, 2f, 60f) * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float vth = Mathf.Max(1f, Mathf.Round(1.5f * k));
                Poly(cx, cy, rr, 48, Time.time * 0.25f, new Color(HeroCol.r, HeroCol.g, HeroCol.b, 0.75f), vth, 6f * k);
                foreach (KeyValuePair<Debris, float> kv in hg.VolleyAcquiring)
                {
                    if (kv.Key == null || !ScreenOf(kv.Key.transform.position, out Vector2 ap)) continue;
                    float sz = Mathf.Lerp(30f, 12f, kv.Value) * k;
                    Corners(new Rect(ap.x - sz, ap.y - sz, sz * 2f, sz * 2f), new Color(HeroCol.r, HeroCol.g, HeroCol.b, 0.5f + 0.5f * kv.Value), vth, sz * 0.5f);
                }
                foreach (Debris d in hg.VolleyLocks)
                {
                    if (d == null || !ScreenOf(d.transform.position, out Vector2 dp)) continue;
                    Poly(dp.x, dp.y, 13f * k, 4, Mathf.PI * 0.25f, EnemyCol, Mathf.Max(1f, Mathf.Round(2f * k)), 0f);
                    Fill(new Rect(dp.x - vth, dp.y - vth, vth * 2f, vth * 2f), EnemyCol);
                }
                float vBlink = Mathf.Repeat(Time.time, 0.5f) < 0.3f ? 1f : 0.65f;   // 이름 a는 아래 메서드 범위 'Debris a'와 겹침 (CS0136)
                Text(new Rect(cx - 200f * k, cy - rr - uL * 1.8f, 400f * k, uL * 1.5f), $"요격 {hg.VolleyLocks.Count}/{HangarModule.VolleyMax} · R 떼면 발사", label, new Color(HeroCol.r, HeroCol.g, HeroCol.b, vBlink), TextAnchor.MiddleCenter);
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
            // v123 마우스 조준(기체가 따라 돌 곳) = 작은 원 + 점 (흐리게) · 무장 조준점과 겹치면 숨김 — 예전 = 큰 원 + 눈금 넷 (조준점이 셋이라 헷갈림 · 사용자)
            //  포탑이 실제로 겨눈 곳(예전 작은 네모)은 v116 무장 조준점과 겹쳐 뺌
            Color cc = hg.Overheated ? Threat : new Color(HeroCol.r, HeroCol.g, HeroCol.b, 0.95f);
            float r = 7f * k;
            if (!hg.LockLook)
            {
                float apart = (mainRet - new Vector2(cx, cy)).magnitude;
                if (apart > 10f * k || mainRet == new Vector2(cx, cy))
                {
                    float fadeA = Mathf.Clamp01((apart - 10f * k) / (20f * k));   // 이름 a = 아래 메서드 범위 'Debris a'와 겹침 (CS0136)
                    if (mainRet == new Vector2(cx, cy)) fadeA = 1f;
                    Poly(cx, cy, r, 20, 0f, new Color(cc.r, cc.g, cc.b, 0.5f * fadeA), Mathf.Max(1f, k), 0f);
                    Fill(new Rect(cx - th * 0.5f, cy - th * 0.5f, th, th), new Color(cc.r, cc.g, cc.b, 0.8f * fadeA));
                }
                DrawTurretHit(mainRet.x, mainRet.y, 16f * k, k);   // 명중 표시 = 무장 조준점 둘레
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
            else if (!HangarModule.Unlimited && hg.SortieLeft < 12f && Mathf.Repeat(Time.time, 0.8f) < 0.5f) { big1 = $"에너지 부족 · {hg.SortieLeft:0}초 뒤 자동 귀환"; big1c = ChunkCol; }
            else if (hg.Overheated) { big1 = "과열 · 냉각 중"; big1c = Threat; }
            if (hg.Guiding) { big1 = $"크루즈 미사일 유도 · 마우스로 조종 · {CruiseMissile.Life * (1f - hg.Guided.Age01):0}초"; big1c = HeroCol; }   // v103
            else if (hg.Stealthed && big1 == null) { big1 = "은신"; big1c = HeroDim; }
            if (big1 != null) Text(new Rect(cx - 300f * k, cy + R * 0.5f - uL * 2f, 600f * k, uL * 1.6f), big1, title, big1c, TextAnchor.MiddleCenter);
            if (cockpit) Text(new Rect(cx - 200f * k, cy - R - uS * 2f, 400f * k, uS * 1.4f), "조종석 · V 3인칭", tiny, HeroDim, TextAnchor.MiddleCenter, false);

            DrawHeroStatus(hg, k);
            DrawHeroWeapon(hg, k);
        }

        // 왼쪽 아래: 기체 상태 (정거장 뷰 상태 창처럼 줄마다 이름 · 막대 · 값)
        // v123 무장마다 조준점 모양 (사용자: 조준점·인터페이스를 기체·무장마다 특색 있게) — 색 = 기체 분사색 · 보조가 걸리면 붉게 + 둘레 원
        //  기관포·레이저 = 틈 있는 십자 · 산탄 = 퍼짐 원(점선) · 아크 = × 꺾쇠 · 코일 저격 = 조준경(긴 가로선 · 짧은 세로 · 눈금) · 관통 레일건 = [ · ] 막대
        //  광선 = 작은 원 · 미사일·어뢰 = 마름모 · 박격포 = 아래 꺾쇠
        private void DrawGunReticle(Vector2 p, GunKind kind, float spreadDeg, Color c, float k, bool assist, bool firing)
        {
            float t = Mathf.Max(1f, 1.6f * k);
            switch (kind)
            {
                case GunKind.Flak:
                {
                    float fov = cam != null ? cam.fieldOfView : 60f;
                    float rr = Mathf.Max(10f * k, Screen.height * 0.5f * Mathf.Tan(spreadDeg * Mathf.Deg2Rad) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
                    Poly(p.x, p.y, rr, 24, 0f, c, t, 4f * k);
                    Seg(p + new Vector2(-rr - 6f * k, 0f), p + new Vector2(-rr + 2f * k, 0f), c, t);
                    Seg(p + new Vector2(rr - 2f * k, 0f), p + new Vector2(rr + 6f * k, 0f), c, t);
                    break;
                }
                case GunKind.Arc:
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 d = new Vector2(i % 2 == 0 ? -1f : 1f, i < 2 ? -1f : 1f) * 0.7071f;
                        Vector2 a = p + d * 5f * k, b = p + d * 9f * k + new Vector2(d.y, -d.x) * 2.5f * k, e = p + d * 13f * k;
                        Seg(a, b, c, t);
                        Seg(b, e, c, t);
                    }
                    break;
                case GunKind.Sniper:
                    Seg(p + new Vector2(-26f * k, 0f), p + new Vector2(-5f * k, 0f), c, t * 0.8f);
                    Seg(p + new Vector2(5f * k, 0f), p + new Vector2(26f * k, 0f), c, t * 0.8f);
                    Seg(p + new Vector2(0f, 5f * k), p + new Vector2(0f, 16f * k), c, t * 0.8f);
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        Seg(p + new Vector2(sx * 13f * k, 0f), p + new Vector2(sx * 13f * k, 4f * k), c, t * 0.8f);
                        Seg(p + new Vector2(sx * 20f * k, 0f), p + new Vector2(sx * 20f * k, 3f * k), c, t * 0.8f);
                    }
                    break;
                case GunKind.Pierce:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        Seg(p + new Vector2(sx * 13f * k, -9f * k), p + new Vector2(sx * 13f * k, 9f * k), c, t);
                        Seg(p + new Vector2(sx * 13f * k, -9f * k), p + new Vector2(sx * 9f * k, -9f * k), c, t);
                        Seg(p + new Vector2(sx * 13f * k, 9f * k), p + new Vector2(sx * 9f * k, 9f * k), c, t);
                        Seg(p + new Vector2(sx * 13f * k, 0f), p + new Vector2(sx * 6f * k, 0f), c, t);
                    }
                    break;
                case GunKind.Beam:
                    Poly(p.x, p.y, 8f * k, 16, 0f, c, t, 0f);
                    break;
                case GunKind.Missile:
                case GunKind.Torpedo:
                    Poly(p.x, p.y, 11f * k, 4, 0f, c, t, 0f);
                    break;
                case GunKind.Mortar:
                    Seg(p + new Vector2(-10f * k, 6f * k), p + new Vector2(0f, 14f * k), c, t);
                    Seg(p + new Vector2(10f * k, 6f * k), p + new Vector2(0f, 14f * k), c, t);
                    Seg(p + new Vector2(-6f * k, -8f * k), p + new Vector2(6f * k, -8f * k), c, t);
                    break;
                default:
                {
                    float q = 10f * k;
                    Seg(p + new Vector2(-q, 0f), p + new Vector2(-q * 0.35f, 0f), c, t);
                    Seg(p + new Vector2(q * 0.35f, 0f), p + new Vector2(q, 0f), c, t);
                    Seg(p + new Vector2(0f, -q), p + new Vector2(0f, -q * 0.35f), c, t);
                    Seg(p + new Vector2(0f, q * 0.35f), p + new Vector2(0f, q), c, t);
                    break;
                }
            }
            Fill(new Rect(p.x - t, p.y - t, t * 2f, t * 2f), c);   // 가운데 점 (모든 모양)
            if (assist) Poly(p.x, p.y, 18f * k, 16, 0f, new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, firing ? 1f : 0.7f), t, 0f);
        }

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
            Text(new Rect(x, y, cw, lh), $"격납고 Lv{hg.Level} · " + (hg.State == HangarModule.Mode.Manual ? "F 자동 귀환 · T 지휘" : hg.State == HangarModule.Mode.Returning ? "F 수동 조종" : hg.StatusText), small, HeroDim, TextAnchor.MiddleRight);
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
            if (HangarModule.Unlimited) Row("출격", 1f, HeroDim, "제한 없음");   // v113
            else Row("에너지", e, e < 0.2f ? (Mathf.Repeat(Time.time, 0.5f) < 0.3f ? Threat : Color.white) : e < 0.4f ? ChunkCol : HeroCol, $"{hg.SortieLeft:0}초");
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
            Text(new Rect(x, y, cw, lh), "마우스 = 조준 (기체가 따라 돎) · W 전진 · S 후진 · A/D 좌우 이동 · X 급정지 · Shift 부스트", small, HeroDim, TextAnchor.MiddleLeft);
            y += lh;
            Text(new Rect(x, y, cw, lh), "Q/E 선회 · ←→ 기울이기 · ↑↓ 기수 · Space/Ctrl 위아래 · 좌클릭·숫자패드 0 사격 · R 스킬 · V·휠 시점 · F 귀환", small, HeroDim, TextAnchor.MiddleLeft);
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
