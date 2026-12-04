using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v055 선외 활동(1인칭·3인칭) 헬멧 HUD · 락온 · 유인 포탑 사수 HUD (시안 ②③)
    //  - 헬멧 글씨: 하늘빛(HelmCol) + 옅은 바탕, 탑승 콘솔(어두운 판·연두 꺾쇠)과 구분
    //  - 조준점 둘레 왼쪽 호 = 슈트 · 오른쪽 호 = 탄창(재장전·차지·게이지) — 생명선은 왼쪽 아래 정거장 칸으로
    //  - 오른쪽 아래 = 무장 칸 (크게: 이름·탄수·보조 사격·1~6 칸) · 왼쪽 아래 = 정거장 (코어·궤도·생명선·에어록 거리)
    //  - 락온: 앞 50° 안·사거리 ×1.3 안의 위협 중 가장 급한 것 (적 > 미사일 > 덩어리 > 데브리, 정거장·조준점에 가까울수록) · Q = 다음 표적
    //    사령부 Lv2(표적 분석)면 약점 위치를 노랑 마름모로
    public partial class GrayboxHUD
    {
        private static readonly Color HelmCol = new Color(0.66f, 0.93f, 1f);
        private static readonly Color HelmDim = new Color(0.44f, 0.66f, 0.72f);
        private static readonly Color HelmBg = new Color(0.02f, 0.1f, 0.13f, 0.42f);
        private GUIStyle huge;

        private Debris lockT;
        private float nextLockScan, lockHold;
        private readonly List<Debris> lockCands = new List<Debris>();
        private Debris weakOf;
        private Weakpoint[] weaks;
        private readonly List<Vector3> weakPts = new List<Vector3>();   // v056 약점 표시 묶음 (화면 x·y·개수)

        public Debris LockTarget => lockT;
        public static Debris Locked { get; private set; }   // v057 락온 보조 피해 (TetherPlayer가 봄)

        // ── 락온 고르기 (Update에서) ──
        private void UpdateLock()
        {
            Locked = lockT;
            if (orbit == null || !orbit.Eva || player.Reeling || station.Dead) { lockT = null; Locked = null; return; }
            bool cycle = !Paused && GB.Pressed(Key.Q);
            if (lockT != null && !lockT.Alive) lockT = null;
            if (!cycle && Time.time < nextLockScan && lockT != null) return;
            nextLockScan = Time.time + 0.25f;
            Transform c = cam.transform;
            Vector3 eye = c.position, f = c.forward, st = station.transform.position;
            float range = Mathf.Max(70f, player.Weapon.Range * 1.3f) * Upgrades.LockRangeMul;   // v057 OR-10N 락온 보조
            lockCands.Clear();
            Debris best = null;
            float bestScore = 0f, curScore = 0f;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || !d.Threat) continue;
                if (d.Kind == TargetKind.Projectile && !(d is EnemyShot es && es.Rocket)) continue;
                Vector3 to = d.transform.position - eye;
                float dist = to.magnitude;
                if (dist > range || dist < 1f) continue;
                float ang = Vector3.Angle(f, to);
                if (ang > 50f) continue;
                if (Physics.Raycast(eye, to / dist, Mathf.Max(0f, dist - d.Size * 0.6f - 1f), GB.StationMask, QueryTriggerInteraction.Ignore)) continue;   // 정거장에 가림
                lockCands.Add(d);
                float kind = d.Kind == TargetKind.Enemy ? (d.Elite || d is IBoss ? 3.2f : 2.4f) : d.Kind == TargetKind.Projectile ? 2.6f : d.IsChunk ? 1.7f : 1f;
                float near = 1f - Mathf.Clamp01((d.transform.position - st).magnitude / 160f);
                float score = kind * (0.4f + (1f - ang / 50f) * 0.9f + near * 0.7f);
                if (score > bestScore) { bestScore = score; best = d; }
                if (d == lockT) curScore = score;
            }
            if (cycle)
            {
                if (lockCands.Count == 0) return;
                lockCands.Sort((a, b) => Vector3.Angle(f, a.transform.position - eye).CompareTo(Vector3.Angle(f, b.transform.position - eye)));
                int i = lockT != null ? lockCands.IndexOf(lockT) : -1;
                lockT = lockCands[(i + 1) % lockCands.Count];
                lockHold = Time.time + 4f;   // 직접 고른 건 4초 동안 바꾸지 않음
                Sfx.Play("ui.select");
                return;
            }
            bool keep = lockT != null && lockCands.Contains(lockT) && (Time.time < lockHold || curScore * 1.35f >= bestScore);
            if (!keep) lockT = best;
        }

        // ── 락온 표시 ──
        private void DrawLock(float k)
        {
            Debris d = lockT;
            if (d == null || !d.Alive) return;
            Vector3 p = d.transform.position;
            float dist = Vector3.Distance(cam.transform.position, p);
            Vector3 vp = cam.WorldToViewportPoint(p);
            bool behind = vp.z < 0f;
            Enemy e = d as Enemy;
            string nm = e != null ? $"{e.Def.Code} {e.Def.Name}" : d.Kind == TargetKind.Projectile ? "미사일" : d.Label;
            float t = Mathf.Max(2f, Mathf.Round(2f * k));
            if (behind || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f)
            {
                // 화면 밖: 가장자리 화살 + 이름·거리
                Vector2 v = EdgeDir(vp, behind);
                float m = 0.42f / Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y));
                Vector2 sp = new Vector2((0.5f + v.x * m) * Screen.width, (1f - (0.5f + v.y * m)) * Screen.height);
                float s = 16f * k;
                Poly(sp.x, sp.y, s, 4, Time.time * 1.6f, EnemyCol, t, 0f);
                Text(new Rect(sp.x - 120f * k, sp.y + s + 2f * k, 240f * k, uS * 1.4f), $"락온 {dist:0}m", small, EnemyCol, TextAnchor.UpperCenter);   // v056 이름은 조준점 가까이 왔을 때만
                return;
            }
            Vector2 c = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
            float size = Mathf.Clamp(1100f / Mathf.Max(1f, dist) * (0.6f + d.Size * 0.12f), 26f, 120f) * k;
            float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.06f;
            float hs = size * 0.5f * pulse;
            Rect br = new Rect(c.x - hs, c.y - hs, hs * 2f, hs * 2f);
            Corners(br, EnemyCol, t, Mathf.Max(6f, hs * 0.45f));
            Poly(c.x, c.y, Mathf.Max(5f * k, hs * 0.28f), 4, Time.time * 1.0f, new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, 0.8f), Mathf.Max(1f, t * 0.5f), 0f);
            // v056 이름·거리·체력·약점은 조준점 둘레에 들어왔을 때만 (테두리는 늘)
            if (!(NearAim(c, k) || player.AimDebris == d || br.Contains(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)))) return;
            // 오른쪽: 이름 · 거리 · 체력 · (표적 분석) 약점
            float tx = br.xMax + 8f * k, ty = br.y, lh = uS * 1.45f;
            bool inRange = dist <= player.Weapon.Range;
            Text(new Rect(tx, ty, 360f * k, lh), "락온 · " + nm, small, EnemyCol, TextAnchor.MiddleLeft);
            Text(new Rect(tx, ty + lh, 360f * k, lh), $"{dist:0}m" + (inRange ? "" : $" · 피해 {player.Weapon.RangeMul(dist) * 100f:0}%") + (e != null && !string.IsNullOrEmpty(e.Status) ? " · " + e.Status : ""), small, inRange ? EnemyCol : Dim, TextAnchor.MiddleLeft);
            float bw = 90f * k, bh = Mathf.Max(2f, Mathf.Round(4f * k));
            Fill(new Rect(tx, ty + lh * 2f + 2f * k, bw, bh), new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, 0.25f));
            Fill(new Rect(tx, ty + lh * 2f + 2f * k, bw * d.Hp01, bh), EnemyCol);
            float ny = ty + lh * 2f + bh + 6f * k;
            if (Upgrades.WeakpointScan && e != null)   // v057 OR-10N 표적 분석 (예전 사령부 Lv2)
            {
                if (weakOf != d) { weakOf = d; weaks = d.GetComponentsInChildren<Weakpoint>(); }
                // v056 약점 충돌체가 여러 개인 적(EN03 등)은 노란 점이 잔뜩 찍혀 지저분 → 화면에서 가까운 것끼리 묶어 최대 3곳만
                weakPts.Clear();
                if (weaks != null)
                    foreach (Weakpoint w in weaks)
                    {
                        if (w == null || !w.isActiveAndEnabled) continue;
                        Collider col = w.GetComponent<Collider>();
                        Vector3 wp = col != null ? col.bounds.center : w.transform.position;
                        Vector3 wv = cam.WorldToViewportPoint(wp);
                        if (wv.z <= 0f) continue;
                        Vector2 ws = new Vector2(wv.x * Screen.width, (1f - wv.y) * Screen.height);
                        float mr = Mathf.Max(34f * k, hs * 0.5f);
                        int hit = -1;
                        for (int q = 0; q < weakPts.Count; q++)
                        {
                            Vector3 g = weakPts[q];
                            if ((new Vector2(g.x / g.z, g.y / g.z) - ws).sqrMagnitude <= mr * mr) { hit = q; break; }
                        }
                        if (hit >= 0) weakPts[hit] += new Vector3(ws.x, ws.y, 1f);
                        else weakPts.Add(new Vector3(ws.x, ws.y, 1f));
                    }
                weakPts.Sort((a, b) => b.z.CompareTo(a.z));
                int shown = Mathf.Min(3, weakPts.Count);
                for (int q = 0; q < shown; q++)
                {
                    Vector3 g = weakPts[q];
                    Poly(g.x / g.z, g.y / g.z, Mathf.Max(4f * k, hs * 0.13f), 4, 0f, WeakCol, Mathf.Max(1f, t * 0.75f), 0f);
                }
                string wn = e.Def.WeakName;
                if (!string.IsNullOrEmpty(wn) || shown > 0)
                    Text(new Rect(tx, ny, 360f * k, lh), "약점 · " + (string.IsNullOrEmpty(wn) ? "노랑 표시" : wn), small, WeakCol, TextAnchor.MiddleLeft);
                ny += lh;
            }
            if (lockCands.Count > 1) Text(new Rect(tx, ny, 360f * k, lh), $"Q 다음 표적 ({lockCands.Count})", tiny, Dim, TextAnchor.MiddleLeft);
        }

        // ── 왼쪽 아래: 정거장 상태 (헬멧) ──
        private void DrawEvaStation(float k)
        {
            float inset = VisorInset;
            float w = Mathf.Round(330f * k), lh = Mathf.Round(uL * 1.3f), pad = Mathf.Round(8f * k);
            float h = lh * 5f + pad * 2f;
            Rect r = new Rect((16f + 44f * inset) * k, Screen.height - (uT * 1.5f + 10f * k) - 26f * inset * k - h, w, h);
            Fill(r, HelmBg);
            Fill(new Rect(r.x, r.y, r.width, Mathf.Max(1f, Mathf.Round(k))), new Color(HelmCol.r, HelmCol.g, HelmCol.b, 0.5f));
            float x = r.x + 10f * k, y = r.y + pad, cw = r.width - 20f * k, labW = uL * 3.6f, valW = uL * 4.8f, bh = Mathf.Max(3f, Mathf.Round(6f * k));
            float barW = cw - labW - valW;
            float ad = player.AirlockDist;
            bool near = ad <= TetherPlayer.BoardRange;
            Text(new Rect(x, y, cw, lh), "정거장", label, HelmCol, TextAnchor.MiddleLeft);
            if (orbit.Gunner) Text(new Rect(x, y, cw, lh), "사수석 · F 내리기", small, HelmDim, TextAnchor.MiddleRight);   // v057
            else Text(new Rect(x, y, cw, lh), player.Reeling ? "생명선 회수 중" : $"에어록 {ad:0}m · B 회수", small, player.Reeling ? UpCol : near ? Accent : HelmDim, TextAnchor.MiddleRight);   // v058 탑승은 사령부를 겨누고 F
            y += lh;
            StationSection core = station.Core;
            float hp01 = core.Hp01;
            Color cc = Time.time - core.LastHitTime < 0.15f ? Color.white : Color.Lerp(Threat, Accent, hp01);
            Text(new Rect(x, y, labW, lh), "코어", label, HelmDim, TextAnchor.MiddleLeft);
            Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), hp01, cc);
            Text(new Rect(x + labW + barW, y, valW, lh), $"{hp01 * 100f:0}%", label, cc, TextAnchor.MiddleRight);
            y += lh;
            float o = station.Orbit;
            Color oc = o >= 80f ? SelectCol : o >= 40f ? ChunkCol : Threat;
            if (station.OrbitRate < 0f && Mathf.Repeat(Time.time, 0.6f) > 0.4f) oc = Color.white;
            Text(new Rect(x, y, labW, lh), "궤도", label, HelmDim, TextAnchor.MiddleLeft);
            Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), o / 100f, oc);
            Text(new Rect(x + labW + barW, y, valW, lh), station.OrbitRate < 0f ? $"▼{-station.OrbitRate:0.0}" : $"{o:0}%", label, oc, TextAnchor.MiddleRight);
            y += lh;
            float ld = player.LifelineNow, lm = Mathf.Max(1f, player.LifelineMax), l01 = Mathf.Clamp01(ld / lm);
            Color lc = l01 >= 0.9f ? (Mathf.Repeat(Time.time, 0.5f) < 0.3f ? Threat : Color.white) : l01 >= 0.7f ? ChunkCol : HelmCol;
            Text(new Rect(x, y, labW, lh), "생명선", label, HelmDim, TextAnchor.MiddleLeft);
            Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), l01, lc);
            Text(new Rect(x + labW + barW, y, valW, lh), $"{ld:0}/{lm:0}m", label, lc, TextAnchor.MiddleRight);
            y += lh;
            // 다친 모듈 한 줄 (가장 위급한 것)
            StationSection worst = null;
            foreach (StationSection s in station.Sections)
                if (s != null && s.State != SectionState.Lost && (worst == null || s.Hp01 < worst.Hp01)) worst = s;
            if (worst != null && worst.Hp01 < 0.7f)
                Text(new Rect(x, y, cw, lh), $"■ {ModuleName(worst)} {worst.Hp01 * 100f:0}%", small, worst.State == SectionState.Wrecked ? Threat : StationSection.DamageColor(worst.Hp01), TextAnchor.MiddleLeft);
            else Text(new Rect(x, y, cw, lh), "모듈 이상 없음", small, HelmDim, TextAnchor.MiddleLeft);
        }

        // ── 오른쪽 아래: 무장 (크게) ──
        private void DrawWeapon(float k)
        {
            WeaponDef w = player.Weapon;
            float inset = VisorInset;
            int n = WeaponDefs.All.Length;
            float wdt = Mathf.Round(440f * k), pad = Mathf.Round(10f * k), lh = Mathf.Round(uL * 1.4f), cellH = Mathf.Round(uS * 3.1f);
            float bigH = huge.fontSize * 1.6f;
            float h = pad * 2f + lh + bigH + 6f * k + cellH;
            Rect r = new Rect(Screen.width - wdt - (16f + 44f * inset) * k, Screen.height - (uT * 1.5f + 10f * k) - 26f * inset * k - h, wdt, h);
            Fill(r, HelmBg);
            Fill(new Rect(r.x, r.y, r.width, Mathf.Max(1f, Mathf.Round(k))), new Color(HelmCol.r, HelmCol.g, HelmCol.b, 0.5f));
            float x = r.x + 12f * k, y = r.y + pad, cw = r.width - 24f * k;
            // 이름 · 코드
            Text(new Rect(x, y, cw, lh), w.Name, title, Color.white, TextAnchor.MiddleLeft);
            float nw = title.CalcSize(new GUIContent(w.Name)).x;
            Text(new Rect(x + nw + 10f * k, y, cw, lh), w.Code, small, HelmDim, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, cw, lh), w.Kind == WeaponKind.Rail ? "누르고 차지 · 관통" : w.Kind == WeaponKind.Cutter ? "아군 수리 · 적 화상" : "R 재장전", small, HelmDim, TextAnchor.MiddleRight);
            y += lh;
            // 탄수 (크게) / 막대
            string big1, big2;
            Color bc = Color.white;
            float fill = -1f;
            Color fc = HelmCol;
            if (w.Kind == WeaponKind.Cutter)
            {
                big1 = player.Overheated ? "과열" : $"{player.Gauge:0}";
                big2 = "게이지";
                fill = player.Gauge / Mathf.Max(1f, w.Gauge);
                fc = player.Overheated ? Threat : w.Tracer;
                if (player.Overheated) bc = Threat;
            }
            else if (player.Reloading)
            {
                big1 = $"{player.Ammo(player.WeaponIndex)}";
                big2 = $"/ {w.Mag}  재장전";
                fill = player.Reload01;
                fc = UpCol;
                bc = UpCol;
            }
            else
            {
                int a = player.Ammo(player.WeaponIndex);
                big1 = $"{a}";
                big2 = $"/ {w.Mag}";
                if (w.Mag > 0 && a <= Mathf.Max(1, w.Mag / 4)) bc = UpCol;
                if (w.Kind == WeaponKind.Rail && player.Charge01 > 0f) { fill = player.Charge01; fc = w.Tracer; }
            }
            Text(new Rect(x, y, cw, bigH), big1, huge, bc, TextAnchor.MiddleLeft);
            float b1 = huge.CalcSize(new GUIContent(big1)).x;
            Text(new Rect(x + b1 + 8f * k, y + bigH * 0.12f, cw, bigH), big2, label, bc == Color.white ? HelmDim : bc, TextAnchor.MiddleLeft);
            if (w.AltRate > 0f)
                Text(new Rect(x, y, cw, bigH * 0.5f), $"우클릭 공중 폭발탄 · 탄 {w.AltCost}발", small, HelmCol, TextAnchor.MiddleRight);
            if (fill >= 0f)
            {
                float bw2 = cw * 0.42f, bh2 = Mathf.Max(3f, Mathf.Round(6f * k));
                Bar(new Rect(x + cw - bw2, y + bigH * 0.62f, bw2, bh2), fill, fc);
            }
            y += bigH + 6f * k;
            // 1~6 칸
            float gap = Mathf.Round(4f * k), cellW = (cw - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                WeaponDef wi = WeaponDefs.All[i];
                Rect cr = new Rect(x + i * (cellW + gap), y, cellW, cellH);
                bool cur = i == player.WeaponIndex;
                Fill(cr, cur ? new Color(0.47f, 0.86f, 1f, 0.22f) : new Color(0.04f, 0.12f, 0.16f, 0.5f));
                Frame(cr, cur ? HelmCol : new Color(HelmCol.r, HelmCol.g, HelmCol.b, 0.22f), 1f);
                Text(new Rect(cr.x + 5f * k, cr.y + 2f * k, cr.width, cellH * 0.5f), $"{i + 1}", small, Accent, TextAnchor.MiddleLeft, false);
                Text(new Rect(cr.x, cr.y + cellH * 0.45f, cr.width, cellH * 0.5f), wi.Short, small, cur ? Color.white : HelmDim, TextAnchor.MiddleCenter, false);
            }
            // 레일건 차지는 조준점 아래에도
            if (w.Kind == WeaponKind.Rail && player.Charge01 > 0f)
            {
                float cw2 = 60f * k;
                Fill(new Rect(Screen.width * 0.5f - cw2 * 0.5f, Screen.height * 0.5f + 34f * k, cw2 * player.Charge01, Mathf.Max(2f, 3f * k)), w.Tracer);
            }
        }

        // ── 유인 포탑 사수 ──
        // v057 사수석 HUD (선외 활동 HUD와 같은 짜임): 조준점 + 둘레 표시(개틀링 과열 · 레일 충전 · 미사일 장전) · 포신이 실제로 겨눈 곳 · 오른쪽 아래 무장 칸
        //  (예전 아래 가운데 도움말 칸은 없앰 — 조작은 무장 칸 한 줄)
        // v058 사수 조준 UI: 선외 활동 바이저와 같은 짜임(나침반 · 수평선 · 조준점 둘레 큰 호 두 개)을 주황으로
        //  왼쪽 호 = 포탑 내구도 · 오른쪽 호 = 개틀링 열 / 레일건 충전·재충전 / 미사일 장전·남은 발수
        //  미사일: 잠금 원 (화면 세로 절반 × LockK) · 잠그는 중인 표적 = 좁아지는 꺾쇠 · 잠긴 표적 = 마름모 + 몇 발 · '조준 완료'
        private static readonly Color GunCol = new Color(1f, 0.62f, 0.22f), GunDim = new Color(0.78f, 0.52f, 0.3f);

        private void DrawGunner(float k)
        {
            MannedTurret t = MannedTurret.Active;
            if (t == null) return;
            float cx = Mathf.Round(Screen.width * 0.5f), cy = Mathf.Round(Screen.height * 0.5f), th = Mathf.Max(1f, Mathf.Round(2f * k));
            DrawCompass(k, Vector2.zero);
            float R = Screen.height * 0.27f;
            DrawLadder(cx, cy, R, k);
            // 포신이 실제로 겨눈 곳 (마우스를 따라 도는 중)
            Vector3 bp = t.Pivot.position + t.Pivot.forward * 150f;
            Vector3 bv = cam.WorldToViewportPoint(bp);
            if (bv.z > 0f)
            {
                Vector2 bs = new Vector2(bv.x * Screen.width, (1f - bv.y) * Screen.height);
                float s = 7f * k;
                Frame(new Rect(bs.x - s, bs.y - s, s * 2f, s * 2f), new Color(1f, 1f, 1f, 0.6f), Mathf.Max(1f, th * 0.5f));
            }
            bool hot = t.Kind == ModuleType.MannedGatling && t.Overheated;
            Color c = hot ? Threat : new Color(GunCol.r, GunCol.g, GunCol.b, 0.95f);
            float r = 22f * k;
            Poly(cx, cy, r, 24, 0f, new Color(c.r, c.g, c.b, 0.45f), th, 4f * k);
            Fill(new Rect(cx - r - 12f * k, cy - th * 0.5f, 12f * k, th), c);
            Fill(new Rect(cx + r, cy - th * 0.5f, 12f * k, th), c);
            Fill(new Rect(cx - th * 0.5f, cy - r - 12f * k, th, 12f * k), c);
            Fill(new Rect(cx - th * 0.5f, cy + r, th, 12f * k), c);
            Fill(new Rect(cx - th * 0.5f, cy - th * 0.5f, th, th), c);

            // 큰 호 두 개 (바이저와 같은 자리·크기)
            float ax = R * 0.891f, ay = cy - R * 0.454f - uS * 1.7f;
            StationSection ss = t.Section;
            float hp01 = ss != null ? ss.Hp01 : 1f;
            Color hc = hp01 < 0.3f ? Threat : GunCol;
            Arc(cx, cy, R, true, hp01, hc, k);
            Text(new Rect(cx - ax - uL * 4f, ay, uL * 8f, uS * 1.5f), $"포탑 {hp01 * 100f:0}%", small, hc, TextAnchor.MiddleCenter);
            float a01;
            Color acol = GunCol;
            string atx, under = null;
            Color uc = GunCol;
            if (t.Kind == ModuleType.MannedGatling)
            {
                float h = t.Heat01;
                a01 = h;
                acol = t.Overheated ? (Mathf.Repeat(Time.time, 0.4f) < 0.22f ? Threat : Color.white) : Color.Lerp(GunCol, Threat, Mathf.InverseLerp(0.6f, 1f, h));
                atx = t.Overheated ? "과열" : $"열 {h * 100f:0}%";
                if (t.Overheated) { under = "과열 · 냉각 중"; uc = Threat; }
            }
            else if (t.Kind == ModuleType.MannedRail)
            {
                if (t.Charge01 > 0f) { a01 = t.Charge01; acol = Color.Lerp(GunCol, Color.white, t.Charge01); atx = $"충전 {t.Charge01 * 100f:0}%"; under = "충전 중"; uc = acol; }
                else if (t.Cooldown01 < 1f) { a01 = t.Cooldown01; acol = GunDim; atx = $"재충전 {t.Cooldown01 * 100f:0}%"; under = "재충전 중"; uc = GunDim; }
                else { a01 = 1f; atx = "발사 준비"; }
            }
            else
            {
                MannedTurret.Salvo ms = t.MissileState;
                if (ms == MannedTurret.Salvo.Reload) { a01 = t.Cooldown01; acol = GunDim; atx = $"재장전 {t.Cooldown01 * 100f:0}%"; under = "재장전 중"; uc = GunDim; }
                else if (ms == MannedTurret.Salvo.Firing) { a01 = t.SalvoLeft / (float)MannedTurret.SalvoSize; atx = $"{t.SalvoLeft} / {MannedTurret.SalvoSize}"; }
                else { a01 = 1f; atx = $"{MannedTurret.SalvoSize} / {MannedTurret.SalvoSize}"; }
                DrawLocks(t, cx, cy, k);
            }
            Arc(cx, cy, R, false, a01, acol, k);
            Text(new Rect(cx + ax - uL * 4f, ay, uL * 8f, uS * 1.5f), atx, small, acol, TextAnchor.MiddleCenter);
            if (under != null) Text(new Rect(cx - 160f * k, cy + R * 0.5f, 320f * k, uL * 1.6f), under, label, uc, TextAnchor.MiddleCenter);

            // 오른쪽 아래 무장 칸 (선외 활동 무기 칸과 같은 자리)
            float w = Mathf.Round(360f * k), lh = Mathf.Round(uL * 1.3f), pad = Mathf.Round(8f * k);
            float ph = lh * 4f + pad * 2f;
            Rect pr = new Rect(Screen.width - w - 16f * k, Screen.height - ph - (uT * 1.5f + 10f * k), w, ph);
            Fill(pr, HelmBg);
            Fill(new Rect(pr.x, pr.y, pr.width, Mathf.Max(1f, Mathf.Round(k))), new Color(GunCol.r, GunCol.g, GunCol.b, 0.5f));
            float x = pr.x + 10f * k, y = pr.y + pad, cw = pr.width - 20f * k;
            StationSection sec = t.Section;
            Text(new Rect(x, y, cw, lh), t.Name, title, GunCol, TextAnchor.MiddleLeft);
            if (sec != null) Text(new Rect(x, y, cw, lh), $"Lv{sec.Level} · 내구도 {sec.Hp01 * 100f:0}%", small, HelmDim, TextAnchor.MiddleRight);
            y += lh;
            string st;
            float f01;
            Color fc = GunCol;
            if (t.Kind == ModuleType.MannedRail)
            {
                if (t.Charge01 > 0f) { st = "충전 중 · 떼면 취소"; f01 = t.Charge01; fc = SelectCol; }
                else { f01 = t.Cooldown01; st = f01 >= 1f ? "좌클릭 누르고 충전 → 관통 사격" : "재충전 중"; }
            }
            else if (t.Kind == ModuleType.MannedMissile)
            {
                MannedTurret.Salvo ms = t.MissileState;
                f01 = ms == MannedTurret.Salvo.Reload ? t.Cooldown01 : ms == MannedTurret.Salvo.Firing ? t.SalvoLeft / (float)MannedTurret.SalvoSize : 1f;
                st = ms == MannedTurret.Salvo.Reload ? "재장전 중" : ms == MannedTurret.Salvo.Firing ? $"일제 사격 · 남은 {t.SalvoLeft}발"
                    : ms == MannedTurret.Salvo.Complete ? "조준 완료" : ms == MannedTurret.Salvo.Locking ? $"잠금 {t.Locked.Count}/{t.MaxLocks} · 좌클릭 = 바로 발사" : "원 안에 적을 넣으면 저절로 잠금";
            }
            else
            {
                f01 = 1f - t.Heat01;
                fc = t.Overheated ? Threat : t.Heat01 > 0.7f ? ChunkCol : GunCol;
                st = t.Overheated ? "과열 · 식을 때까지 사격 불가" : "좌클릭 누르고 있으면 연사 (예열 · 과열 주의)";
            }
            Text(new Rect(x, y, cw, lh), st, label, Color.white, TextAnchor.MiddleLeft);
            y += lh;
            Bar(new Rect(x, y + (lh - Mathf.Max(3f, Mathf.Round(6f * k))) * 0.5f, cw, Mathf.Max(3f, Mathf.Round(6f * k))), f01, fc);
            y += lh;
            Text(new Rect(x, y, cw, lh), $"유효 사거리 {t.RangeM:0}m (넘으면 피해 감소)", small, HelmDim, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, cw, lh), "우클릭 확대 · F 내리기", small, HelmDim, TextAnchor.MiddleRight);
        }

        // v058 미사일 잠금: 원 · 잠그는 중(좁아지는 꺾쇠) · 잠김(마름모 + 몇 발) · 조준 완료
        private void DrawLocks(MannedTurret t, float cx, float cy, float k)
        {
            MannedTurret.Salvo ms = t.MissileState;
            float rl = Screen.height * 0.5f * MannedTurret.LockK, th = Mathf.Max(1f, Mathf.Round(1.5f * k));
            bool live = ms == MannedTurret.Salvo.Ready || ms == MannedTurret.Salvo.Locking;
            Color cc = ms == MannedTurret.Salvo.Reload ? new Color(1f, 1f, 1f, 0.12f) : ms == MannedTurret.Salvo.Locking ? new Color(GunCol.r, GunCol.g, GunCol.b, 0.75f) : new Color(GunCol.r, GunCol.g, GunCol.b, 0.4f);
            Poly(cx, cy, rl, 48, Time.time * (live ? 0.25f : 0f), cc, th, 6f * k);
            if (ms == MannedTurret.Salvo.Locking)   // 잠금 창: 원 위 짧은 막대 (다 차면 조준 완료)
            {
                float bw = rl * 0.8f, bh = Mathf.Max(2f, Mathf.Round(3f * k));
                Rect br = new Rect(cx - bw * 0.5f, cy - rl - 14f * k, bw, bh);
                Fill(br, new Color(1f, 1f, 1f, 0.15f));
                Fill(new Rect(br.x, br.y, bw * t.LockWindow01, bh), GunCol);
                Text(new Rect(cx - 140f * k, br.y - uS * 1.6f, 280f * k, uS * 1.5f), $"잠금 {t.Locked.Count}/{t.MaxLocks}", small, GunCol, TextAnchor.MiddleCenter);
            }
            foreach (KeyValuePair<Debris, float> kv in t.Acquiring)
            {
                if (kv.Key == null || !ScreenOf(kv.Key.transform.position, out Vector2 p)) continue;
                float sz = Mathf.Lerp(34f, 14f, kv.Value) * k;
                Corners(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), new Color(GunCol.r, GunCol.g, GunCol.b, 0.5f + 0.5f * kv.Value), th, sz * 0.5f);
            }
            bool done = ms == MannedTurret.Salvo.Complete || ms == MannedTurret.Salvo.Firing;
            foreach (Debris d in t.Locked)
            {
                if (d == null || !ScreenOf(d.transform.position, out Vector2 p)) continue;
                float sz = 13f * k;
                Color lc = done ? (Mathf.Repeat(Time.time, 0.2f) < 0.12f ? Color.white : Threat) : GunCol;
                Poly(p.x, p.y, sz, 4, Mathf.PI * 0.25f, lc, Mathf.Max(1f, Mathf.Round(2f * k)), 0f);
                int n = t.ShotsAt(d);
                if (n > 0) Text(new Rect(p.x + sz + 2f * k, p.y - uS * 0.75f, uL * 3f, uS * 1.5f), $"×{n}", small, lc, TextAnchor.MiddleLeft);
            }
            if (ms == MannedTurret.Salvo.Complete || (ms == MannedTurret.Salvo.Firing && t.SalvoLeft > MannedTurret.SalvoSize - 4))
            {
                float e = t.CompleteT;
                float a = Mathf.Repeat(Time.time, 0.16f) < 0.1f ? 1f : 0.55f;
                Rect tr = new Rect(cx - 200f * k, cy - rl * 0.55f - uB, 400f * k, uB * 1.6f);
                Text(tr, "조준 완료", big, new Color(Threat.r, Threat.g, Threat.b, a), TextAnchor.MiddleCenter);
                float s2 = Mathf.Lerp(rl * 1.25f, rl, Mathf.SmoothStep(0f, 1f, e));
                Corners(new Rect(cx - s2, cy - s2, s2 * 2f, s2 * 2f), new Color(Threat.r, Threat.g, Threat.b, 0.8f), Mathf.Max(1f, Mathf.Round(2.5f * k)), s2 * 0.25f);
            }
        }

        private bool ScreenOf(Vector3 w, out Vector2 p)
        {
            Vector3 v = cam.WorldToViewportPoint(w);
            p = new Vector2(v.x * Screen.width, (1f - v.y) * Screen.height);
            return v.z > 0f;
        }

        // v057 선외 활동: 조준한 유인 포탑 → "F 탑승" (조준점 아래)
        private void DrawInteract(float k)
        {
            MannedTurret t = player.AimTurret;
            StationSection hub = player.AimHub;   // v058 사령부도
            if ((t == null && hub == null) || player.Reeling) return;
            float cx = Mathf.Round(Screen.width * 0.5f), y = Mathf.Round(Screen.height * 0.5f + 70f * k);
            string key = "F", tx = t != null ? $"탑승 · {t.Name}" : $"탑승 · {hub.Def.Name}";
            float kw = Mathf.Round(uL * 1.5f), tw = label.CalcSize(new GUIContent(tx)).x;
            float w = kw + 10f * k + tw, x = Mathf.Round(cx - w * 0.5f), h = Mathf.Round(uL * 1.5f);
            Rect kr = new Rect(x, y, kw, h);
            Fill(kr, new Color(HelmCol.r, HelmCol.g, HelmCol.b, 0.9f));
            Text(kr, key, title, new Color(0.03f, 0.05f, 0.06f), TextAnchor.MiddleCenter, false);
            Fill(new Rect(kr.xMax + 4f * k, y, tw + 12f * k, h), HelmBg);
            Text(new Rect(kr.xMax + 10f * k, y, tw, h), tx, label, Color.white, TextAnchor.MiddleLeft);
        }
    }
}
