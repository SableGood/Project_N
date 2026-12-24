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
            if (orbit.Gunner) Text(new Rect(x, y, cw, lh), "사수석 · F 내리기 · T 지휘", small, HelmDim, TextAnchor.MiddleRight);   // v057
            else Text(new Rect(x, y, cw, lh), player.Reeling ? "생명선 회수 중" : $"에어록 {ad:0}m · B 회수 · T 지휘", small, player.Reeling ? UpCol : near ? Accent : HelmDim, TextAnchor.MiddleRight);   // v058 탑승은 사령부를 겨누고 F
            y += lh;
            StationSection core = station.Core;
            float hp01 = core.Hp01;
            Color cc = Time.time - core.LastHitTime < 0.15f ? Color.white : Color.Lerp(Threat, Accent, hp01);
            Text(new Rect(x, y, labW, lh), "사령부", label, HelmDim, TextAnchor.MiddleLeft);   // v066
            Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), hp01, cc);
            Text(new Rect(x + labW + barW, y, valW, lh), $"{hp01 * 100f:0}%", label, cc, TextAnchor.MiddleRight);
            y += lh;
            float o = station.Orbit;
            Color oc = o >= 80f ? SelectCol : o >= 40f ? ChunkCol : Threat;
            if (station.OrbitRate < 0f && Mathf.Repeat(Time.time, 0.6f) > 0.4f) oc = Color.white;
            Text(new Rect(x, y, labW, lh), "궤도", label, HelmDim, TextAnchor.MiddleLeft);
            Bar(new Rect(x + labW, y + (lh - bh) * 0.5f, barW, bh), o / 100f, oc);
            Text(new Rect(x + labW + barW, y, valW, lh), station.CrashEta >= 0f ? $"▼{Clock(station.CrashEta)}" : $"{o:0}%", label, oc, TextAnchor.MiddleRight);   // v126 떨어지는 중 = 추락까지 남은 시간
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
                bool cur = i == player.WeaponIndex, own = Upgrades.Owns(i);   // v066 무기고에서 사야 쓸 수 있음
                Fill(cr, cur ? new Color(0.47f, 0.86f, 1f, 0.22f) : new Color(0.04f, 0.12f, 0.16f, own ? 0.5f : 0.25f));
                Frame(cr, cur ? HelmCol : new Color(HelmCol.r, HelmCol.g, HelmCol.b, own ? 0.22f : 0.08f), 1f);
                Text(new Rect(cr.x + 5f * k, cr.y + 2f * k, cr.width, cellH * 0.5f), $"{i + 1}", small, own ? Accent : HelmDim, TextAnchor.MiddleLeft, false);
                Text(new Rect(cr.x, cr.y + cellH * 0.45f, cr.width, cellH * 0.5f), own ? wi.Short : "잠김", small, cur ? Color.white : own ? HelmDim : new Color(HelmDim.r, HelmDim.g, HelmDim.b, 0.5f), TextAnchor.MiddleCenter, false);
            }
            // v066 소모품 7·8·9 (가진 것만) · 관통 탄창·실드 셀 남은 시간
            string cs = "";
            for (int i = 0; i < 3; i++)
            {
                if (Upgrades.ConsCount(i) <= 0) continue;
                cs += $"{7 + i} {Upgrades.ConsShort[i]}×{Upgrades.ConsCount(i)}   ";
            }
            if (Time.time < Upgrades.ApUntil) cs += $"관통 {Upgrades.ApUntil - Time.time:0}초  ";
            if (Time.time < Upgrades.CellUntil) cs += $"실드 셀 {Upgrades.CellUntil - Time.time:0}초";
            if (cs.Length > 0) Text(new Rect(r.x, r.y - uS * 1.5f, r.width, uS * 1.4f), cs.TrimEnd(), small, UpCol, TextAnchor.MiddleRight);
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
            // v059 조준점 = 원 하나 (가운데 점·십자 없앰). 개틀링은 탄이 퍼지는 원 크기 그대로 (우클릭 집중 사격이면 좁아짐)
            float r = 18f * k;
            if (t.Kind == ModuleType.MannedGatling)
                r = Mathf.Max(8f * k, Mathf.Tan(t.SpreadDeg * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f);
            Poly(cx, cy, r, 32, 0f, new Color(c.r, c.g, c.b, 0.85f), th, 0f);   // v060 우클릭(개틀링 집중 사격)은 원만 좁아짐
            DrawAuxBrackets(t, cx, cy, k);
            DrawTurretHit(cx, cy, r + 6f * k, k);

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
                atx = t.Overheated ? "과열" : $"과열 {h * 100f:0}%";
                if (t.Overheated) { under = "과열 · 냉각 중"; uc = Threat; }
            }
            else if (t.Kind == ModuleType.MannedRail)
            {
                if (t.Bursting) { a01 = 1f; acol = SelectCol; atx = "급속 3연사"; under = "급속 3연사"; uc = SelectCol; }
                else if (t.Charge01 > 0f) { a01 = t.Charge01; acol = Color.Lerp(GunCol, Color.white, t.Charge01); atx = $"충전 {t.Charge01 * 100f:0}%"; under = "충전 중"; uc = acol; }
                else if (t.Cooldown01 < 1f) { a01 = t.Cooldown01; acol = GunDim; atx = $"재충전 {t.Cooldown01 * 100f:0}%"; under = "재충전 중"; uc = GunDim; }
                else { a01 = 1f; atx = "발사 준비"; }
                DrawRailMarks(k);   // v110 관통한 자리 표식
            }
            else
            {
                MannedTurret.Salvo ms = t.MissileState;
                if (ms == MannedTurret.Salvo.Reload) { a01 = t.Cooldown01; acol = GunDim; atx = $"재장전 {t.Cooldown01 * 100f:0}%"; under = "재장전 중"; uc = GunDim; }
                else { a01 = t.PodLeft / (float)MannedTurret.SalvoSize; atx = $"{t.PodLeft} / {MannedTurret.SalvoSize}"; }   // v060 포드 남은 발 (로켓·일제 사격 같이)
                DrawLocks(t, cx, cy, k);
            }
            Arc(cx, cy, R, false, a01, acol, k);
            Text(new Rect(cx + ax - uL * 4f, ay, uL * 8f, uS * 1.5f), atx, small, acol, TextAnchor.MiddleCenter);
            if (t.Kind == ModuleType.MannedRail) DrawBurstMini(t, cx + ax + small.CalcSize(new GUIContent(atx)).x * 0.5f + 10f * k, ay, k);   // v061 우클릭 급속 3연사 (주 발사 표시 옆에 작게)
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
                if (t.Bursting) { st = "급속 3연사 중"; f01 = 1f; fc = SelectCol; }
                else if (t.Charge01 > 0f) { st = "충전 중"; f01 = t.Charge01; fc = SelectCol; }
                else { f01 = t.Cooldown01; st = f01 >= 1f ? "좌클릭 누르고 충전 → 관통 사격" : "재충전 중"; }
            }
            else if (t.Kind == ModuleType.MannedMissile)
            {
                MannedTurret.Salvo ms = t.MissileState;
                f01 = ms == MannedTurret.Salvo.Reload ? t.Cooldown01 : t.PodLeft / (float)MannedTurret.SalvoSize;
                st = ms == MannedTurret.Salvo.Reload ? "재장전 중" : ms == MannedTurret.Salvo.Firing ? $"일제 사격 · 남은 {t.SalvoLeft}발"
                    : ms == MannedTurret.Salvo.Complete ? "조준 완료" : ms == MannedTurret.Salvo.Locking ? $"타겟팅 {t.Locked.Count}/{t.MaxLocks} · 좌클릭 = 일제 사격" : "원 안에 적을 넣어 잠금 → 좌클릭 발사";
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
            Text(new Rect(x, y, cw, lh), $"유효 사거리 {t.RangeM:0}m", small, HelmDim, TextAnchor.MiddleLeft);
            string rm = t.Kind == ModuleType.MannedGatling ? "우클릭 집중 사격" : t.Kind == ModuleType.MannedRail ? (t.Burst01 >= 1f ? "우클릭 급속 3연사" : $"급속 3연사 {t.Burst01 * 100f:0}%") : "우클릭 로켓 연사";
            rm += " · 휠 확대";
            Text(new Rect(x, y, cw, lh), rm + " · F 내리기 · T 지휘", small, HelmDim, TextAnchor.MiddleRight);
            DrawAux(t, pr, k);
        }

        // v110 레일건 관통 표식: 맞은 자리마다 0.9초 동안 마름모 (처치 = 빨강 X) + 화면 위 '관통 ×n'
        //  v112 표식이 맞은 적을 따라감 · 피해 숫자가 튀어 오름 (처음 크게 → 줄며 위로) · 1.2초
        private void DrawRailMarks(float k)
        {
            var marks = MannedTurret.RailMarks;
            for (int i = marks.Count - 1; i >= 0; i--) if (Time.time - marks[i].Time > 1.2f) marks.RemoveAt(i);
            float th = Mathf.Max(1f, Mathf.Round(2f * k));
            foreach (MannedTurret.RailMark m in marks)
            {
                if (!ScreenOf(m.Now, out Vector2 p)) continue;
                float age = Time.time - m.Time, a = Mathf.Clamp01((1.2f - age) / 0.4f);
                float sz = Mathf.Lerp(30f, 12f, Mathf.Clamp01(age / 0.2f)) * k * Mathf.Clamp(m.Size * 0.25f, 1f, 2.2f);
                Color c = m.Kill ? new Color(Threat.r, Threat.g, Threat.b, a) : new Color(SelectCol.r, SelectCol.g, SelectCol.b, a);
                if (age < 0.9f) Poly(p.x, p.y, sz, 4, Mathf.PI * 0.25f, c, th, 0f);
                if (age < 0.06f) Poly(p.x, p.y, sz * 1.6f, 4, Mathf.PI * 0.25f, new Color(1f, 1f, 1f, 0.9f), th * 2f, 0f);   // 맞는 순간 흰 테
                if (m.Dmg > 0f)
                {
                    float rise = Mathf.Sqrt(Mathf.Clamp01(age / 0.5f)) * 34f * k, pop = age < 0.08f ? 1.35f : 1f;
                    Color dc = m.Kill ? new Color(1f, 0.55f, 0.3f, a) : new Color(1f, 0.97f, 0.8f, a);
                    var r = new Rect(p.x - 80f * k, p.y - sz - uB * 1.6f * pop - rise, 160f * k, uB * 1.6f * pop);
                    Text(r, $"{m.Dmg:0}", big, dc, TextAnchor.MiddleCenter);
                }
                if (m.Kill) Text(new Rect(p.x - 40f * k, p.y + sz, 80f * k, uS * 1.5f), "처치", small, c, TextAnchor.MiddleCenter);
            }
            float since = Time.time - MannedTurret.LastRailTime;
            if (since < 1.2f && MannedTurret.LastRailHits > 0)
            {
                float a = Mathf.Clamp01((1.2f - since) / 0.4f);
                float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
                Text(new Rect(cx - 200f * k, cy - Screen.height * 0.17f, 400f * k, uB * 1.4f), $"관통 ×{MannedTurret.LastRailHits}", big, new Color(SelectCol.r, SelectCol.g, SelectCol.b, a), TextAnchor.MiddleCenter);
            }
        }

        // v061 레일건 우클릭 급속 3연사: 탄 세 칸 (쏘면 하나씩 꺼짐) + 준비 / 재사용 초 · 아래 얇은 막대
        private void DrawBurstMini(MannedTurret t, float x, float y, float k)
        {
            float h = uS * 1.5f, ps = Mathf.Max(3f, Mathf.Round(5f * k)), pg = Mathf.Max(1f, Mathf.Round(2f * k));
            bool ready = !t.Bursting && t.Burst01 >= 1f;
            Color c = t.Bursting ? SelectCol : ready ? GunCol : GunDim;
            float py = Mathf.Round(y + (h - ps) * 0.5f);
            for (int i = 0; i < 3; i++)
            {
                bool lit = t.Bursting ? i < t.BurstShots : ready;
                Fill(new Rect(Mathf.Round(x + i * (ps + pg)), py, ps, ps), lit ? c : new Color(1f, 1f, 1f, 0.16f));
            }
            float tx = x + 3f * (ps + pg) + 4f * k;
            string s = t.Bursting ? "3연사" : ready ? "RMB 3연사" : $"{t.BurstWait:0.0}초";
            Text(new Rect(tx, y, uL * 6f, h), s, tiny, c, TextAnchor.MiddleLeft, false);
            if (!ready && !t.Bursting)
            {
                float bw = 3f * (ps + pg) - pg, bh = Mathf.Max(1f, Mathf.Round(2f * k));
                Fill(new Rect(Mathf.Round(x), py + ps + pg, bw, bh), new Color(1f, 1f, 1f, 0.14f));
                Fill(new Rect(Mathf.Round(x), py + ps + pg, Mathf.Round(bw * t.Burst01), bh), c);
            }
        }

        // v059 보조 모듈 칸 (무장 칸 위): Q · E 각각 이름 · 상태 · 막대
        private void DrawAux(MannedTurret t, Rect below, float k)
        {
            if (!t.AuxUnlocked) return;
            float lh = Mathf.Round(uL * 1.3f), pad = Mathf.Round(6f * k), gap = Mathf.Round(6f * k);
            float w = (below.width - gap) * 0.5f, h = lh * 2f + pad * 2f + Mathf.Round(6f * k);
            for (int i = 0; i < 2; i++)
            {
                Rect r = new Rect(below.x + i * (w + gap), below.y - h - gap, w, h);
                AuxType at = t.AuxOf(i);
                TurretAux u = t.AuxUnit(i);
                Fill(r, HelmBg);
                bool ok = u != null && u.Ready;
                Color col = u == null ? HelmDim : u.Active ? SelectCol : ok ? GunCol : GunDim;
                Fill(new Rect(r.x, r.y, r.width, Mathf.Max(1f, Mathf.Round(k))), new Color(col.r, col.g, col.b, 0.6f));
                float kw = Mathf.Round(uL * 1.4f);
                Rect kr = new Rect(r.x + pad, r.y + pad, kw, lh);
                Fill(kr, new Color(col.r, col.g, col.b, u == null ? 0.25f : 0.9f));
                Text(kr, i == 0 ? "Q" : "E", title, new Color(0.03f, 0.05f, 0.06f), TextAnchor.MiddleCenter, false);
                string nm = at == AuxType.None ? "보조 모듈 없음" : AuxDefs.Of(at).Name;
                Text(new Rect(kr.xMax + 6f * k, r.y + pad, r.width - kw - pad * 2f - 6f * k, lh), nm, label, at == AuxType.None ? HelmDim : Color.white, TextAnchor.MiddleLeft);
                if (u == null) { Text(new Rect(r.x + pad, r.y + pad + lh, r.width - pad * 2f, lh), at == AuxType.None ? "탑승 콘솔에서 장착" : "", small, HelmDim, TextAnchor.MiddleLeft); continue; }
                Text(new Rect(r.x + pad, r.y + pad + lh, r.width - pad * 2f, lh), u.Status, small, col, TextAnchor.MiddleLeft);
                float bh = Mathf.Max(3f, Mathf.Round(4f * k));
                Bar(new Rect(r.x + pad, r.yMax - pad - bh, r.width - pad * 2f, bh), u.Bar01, col);
            }
        }

        // v060 유인 포탑 명중 표시: 대각 네 획을 매끈하게 (도트 계단 없이) · 계속 맞히면 반투명 ↔ 불투명 빠르게 깜빡 · 처치 = 붉게 · 약점 = 노랑
        private void DrawTurretHit(float cx, float cy, float o, float k)
        {
            float since = Time.time - MannedTurret.HitTime;
            if (since > 0.15f) return;
            bool kill = Time.time - MannedTurret.KillTime < 0.15f, weak = Time.time - MannedTurret.WeakTime < 0.15f;
            Color hc = kill ? Threat : weak ? WeakCol : Color.white;
            if (MannedTurret.Streaking) hc.a = Mathf.Repeat(Time.time * 18f, 1f) < 0.5f ? 1f : 0.32f;
            float len = 11f * k * (1f + (0.15f - since) * 1.2f), t = Mathf.Max(1.2f, 1.6f * k);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Vector2 a = new Vector2(cx + sx * o * 0.7071f, cy + sy * o * 0.7071f);
                    Seg(a, a + new Vector2(sx, sy) * (len * 0.7071f), hc, t);
                }
            if (kill) Text(new Rect(cx - 150 * k, cy + o + len + 4f * k, 300 * k, uS * 1.5f), "격추", small, Threat, TextAnchor.UpperCenter);
        }

        // 매끈한 선 (회전한 얇은 판 + 가장자리 반투명 텍스처, 선형 필터)
        private static Texture2D aaTex;
        private static void Seg(Vector2 a, Vector2 b, Color c, float halfT)
        {
            if (aaTex == null)
            {
                aaTex = new Texture2D(1, 6, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "HudAA" };
                aaTex.SetPixels32(new[] { new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 0) });
                aaTex.Apply(false, true);
            }
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f || Event.current.type != EventType.Repaint) return;
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(a.x, a.y - halfT * 1.5f, len, halfT * 3f), aaTex, ScaleMode.StretchToFill, true);
            GUI.color = old;
            GUI.matrix = m;
        }

        // v060 VLS·마이크로 런처 ( ) 조준 선: 평소 반투명 · 키를 누르면 밝아지며 그 안 적을 잠금 → 떼면 발사
        private void DrawAuxBrackets(MannedTurret t, float cx, float cy, float k)
        {
            if (!t.AuxUnlocked) return;
            for (int i = 0; i < 2; i++)
            {
                TurretAux u = t.AuxUnit(i);
                if (u == null || !u.LockType) continue;
                float rr = Screen.height * 0.5f * u.ConeK;
                bool on = u.Locking;
                Color bc = on ? new Color(0.45f, 0.85f, 1f, 0.95f) : new Color(0.45f, 0.85f, 1f, u.Ready ? 0.32f : 0.14f);
                float th = Mathf.Max(1.2f, (on ? 1.8f : 1.2f) * k);
                for (int side = -1; side <= 1; side += 2)
                {
                    const int N = 10;
                    float a0 = side < 0 ? 140f : -40f, a1 = side < 0 ? 220f : 40f;
                    Vector2 prev = default;
                    for (int s = 0; s <= N; s++)
                    {
                        float ang = Mathf.Lerp(a0, a1, s / (float)N) * Mathf.Deg2Rad;
                        Vector2 p = new Vector2(cx + Mathf.Cos(ang) * rr, cy + Mathf.Sin(ang) * rr);
                        if (s > 0) Seg(prev, p, bc, th);
                        prev = p;
                    }
                }
                Text(new Rect(cx + rr + 4f * k, cy - uS * 0.75f, uL * 4f, uS * 1.5f), (i == 0 ? "Q " : "E ") + AuxDefs.Of(u.Type).Short, small, bc, TextAnchor.MiddleLeft);
                foreach (KeyValuePair<Debris, float> kv in u.Acquiring)
                {
                    if (kv.Key == null || !ScreenOf(kv.Key.transform.position, out Vector2 p)) continue;
                    float sz = Mathf.Lerp(30f, 12f, kv.Value) * k;
                    Corners(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), new Color(0.45f, 0.85f, 1f, 0.5f + 0.5f * kv.Value), Mathf.Max(1f, Mathf.Round(1.5f * k)), sz * 0.5f);
                }
                foreach (Debris d in u.Locks)
                {
                    if (d == null || !ScreenOf(d.transform.position, out Vector2 p)) continue;
                    Poly(p.x, p.y, 12f * k, 4, Mathf.PI * 0.25f, new Color(0.45f, 0.85f, 1f), Mathf.Max(1f, Mathf.Round(2f * k)), 0f);
                }
            }
        }

        // v058 미사일 잠금: 원 · 잠그는 중(좁아지는 꺾쇠) · 잠김(마름모 + 몇 발) · 조준 완료
        private void DrawLocks(MannedTurret t, float cx, float cy, float k)
        {
            MannedTurret.Salvo ms = t.MissileState;
            float rl = Screen.height * 0.5f * MannedTurret.LockK, th = Mathf.Max(1f, Mathf.Round(1.5f * k));
            bool live = ms == MannedTurret.Salvo.Ready || ms == MannedTurret.Salvo.Locking;
            Color cc = ms == MannedTurret.Salvo.Reload ? new Color(1f, 1f, 1f, 0.12f) : ms == MannedTurret.Salvo.Locking ? new Color(GunCol.r, GunCol.g, GunCol.b, 0.75f) : new Color(GunCol.r, GunCol.g, GunCol.b, 0.4f);
            Poly(cx, cy, rl, 48, Time.time * (live ? 0.25f : 0f), cc, th, 6f * k);
            if (ms == MannedTurret.Salvo.Locking)   // v110 잠금은 계속 쌓이고, 좌클릭으로 직접 발사 (예전: 1.4초 창이 끝나면 저절로)
            {
                float bw = rl * 0.8f, bh = Mathf.Max(2f, Mathf.Round(3f * k));
                Rect br = new Rect(cx - bw * 0.5f, cy - rl - 14f * k, bw, bh);
                Fill(br, new Color(1f, 1f, 1f, 0.15f));
                Fill(new Rect(br.x, br.y, bw * Mathf.Clamp01(t.Locked.Count / (float)Mathf.Max(1, t.MaxLocks)), bh), GunCol);
                Text(new Rect(cx - 160f * k, br.y - uS * 1.6f, 320f * k, uS * 1.5f), $"타겟팅 {t.Locked.Count}/{t.MaxLocks}", small, GunCol, TextAnchor.MiddleCenter);
                float a = Mathf.Repeat(Time.time, 0.5f) < 0.3f ? 1f : 0.6f;
                Text(new Rect(cx - 200f * k, cy + rl + 8f * k, 400f * k, uL * 1.5f), "좌클릭 = 일제 사격", label, new Color(Threat.r, Threat.g, Threat.b, a), TextAnchor.MiddleCenter);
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
            HangarModule hg = player.AimHangar;   // v061 격납고 = 탑승 출격
            ArmoryModule am = player.AimArmory;   // v064 무기고 = 보급·상점
            if (ArmoryModule.Open != null) { DrawArmoryShop(k); return; }
            if (RemoteBuild.Open != null) { DrawRemoteBuild(k); return; }   // v066
            ModuleSlot ab = player.AimBuild;   // v069 정비형 원격 건설
            if ((t == null && hub == null && hg == null && am == null && ab == null) || player.Reeling) return;
            float cx = Mathf.Round(Screen.width * 0.5f), y = Mathf.Round(Screen.height * 0.5f + 70f * k);
            string key = "F", tx = t != null ? $"탑승 · {t.Name}" : hg != null ? (hg.BoardBlock == null ? "탑승 출격 · " + (hg.Ship != null ? hg.Ship.Title : "HERO01") : hg.BoardBlock)
                : am != null ? (!am.Usable ? "무기고 작동 불가 (손상·동력)" : "무기고 상점 (무기·소모품·강화)")
                : hub != null ? $"탑승 · {hub.Def.Name}" : ab.Module != null ? $"원격 강화 · {ModuleName(ab.Module)}" : "원격 건설 · " + SlotLabel(ab);
            float kw = Mathf.Round(uL * 1.5f), tw = label.CalcSize(new GUIContent(tx)).x;
            float w = kw + 10f * k + tw, x = Mathf.Round(cx - w * 0.5f), h = Mathf.Round(uL * 1.5f);
            Rect kr = new Rect(x, y, kw, h);
            Fill(kr, new Color(HelmCol.r, HelmCol.g, HelmCol.b, 0.9f));
            Text(kr, key, title, new Color(0.03f, 0.05f, 0.06f), TextAnchor.MiddleCenter, false);
            Fill(new Rect(kr.xMax + 4f * k, y, tw + 12f * k, h), HelmBg);
            Text(new Rect(kr.xMax + 10f * k, y, tw, h), tx, label, Color.white, TextAnchor.MiddleLeft);
        }

        // v066 정비형 원격 건설 창 (선외 활동 · v069 F로 열고 닫음 · 우클릭·Esc도 닫음): 겨눈 자리에 지을 모듈 / 겨눈 모듈 강화 (숫자 키)
        private void DrawRemoteBuild(float k)
        {
            ModuleSlot s = RemoteBuild.Open;
            if (s == null) return;
            List<RemoteBuild.Option> opts = RemoteBuild.Options(station);
            float w = Mathf.Round(430f * k), rowH = Mathf.Round(uL * 1.9f), pad = Mathf.Round(12f * k);
            float h = pad * 2f + uL * 1.6f + uS * 1.6f + rowH * Mathf.Max(1, opts.Count) + uS * 1.8f;
            Rect r = new Rect(Mathf.Round(Screen.width * 0.5f + 90f * k), Mathf.Round(Screen.height * 0.5f - h * 0.5f), w, Mathf.Round(h));
            Color g = StationSection.HoloCol;
            Fill(r, new Color(0.02f, 0.06f, 0.09f, 0.82f));
            Frame(r, new Color(g.r, g.g, g.b, 0.7f), Mathf.Max(1f, Mathf.Round(k)));
            float x = r.x + pad, y = r.y + pad, iw = w - pad * 2f;
            Text(new Rect(x, y, iw, uL * 1.5f), s.Module != null ? $"원격 강화 · {ModuleName(s.Module)}" : "원격 건설 · " + SlotLabel(s), title, g, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, iw, uL * 1.5f), $"He-3 {station.He3:0}", label, Color.white, TextAnchor.MiddleRight);
            y += uL * 1.6f;
            Construction cn = station.Construction;
            Text(new Rect(x, y, iw, uS * 1.5f), $"건설 모듈 Lv{cn.Level} · 작업 {cn.Active}/{cn.SlotsMax}칸{(cn.Halted ? " · 멈춤" : "")}", small, cn.Halted ? Threat : Dim, TextAnchor.MiddleLeft);
            y += uS * 1.6f;
            if (opts.Count == 0) { Text(new Rect(x, y, iw, rowH), "할 수 있는 일 없음 (최고 단계)", label, Dim, TextAnchor.MiddleLeft); y += rowH; }
            for (int i = 0; i < opts.Count; i++)
            {
                RemoteBuild.Option o = opts[i];
                Rect row = new Rect(x, y, iw, rowH - 4f * k);
                Fill(row, o.Can ? new Color(g.r * 0.2f, g.g * 0.2f, g.b * 0.2f, 0.7f) : new Color(0f, 0f, 0f, 0.35f));
                float kw = Mathf.Round(uL * 1.4f);
                Rect kr = new Rect(row.x + 6f * k, row.y + (row.height - kw) * 0.5f, kw, kw);
                Fill(kr, o.Can ? g : new Color(0.4f, 0.45f, 0.42f));
                Text(kr, (i + 1).ToString(), title, new Color(0.03f, 0.05f, 0.06f), TextAnchor.MiddleCenter, false);
                float tx = kr.xMax + 10f * k, tw = row.xMax - tx - 6f * k;
                Text(new Rect(tx, row.y, tw, row.height), o.Label, label, o.Can ? Color.white : Dim, TextAnchor.MiddleLeft);
                Text(new Rect(tx, row.y, tw, row.height), o.Sub, small, o.Can ? UpCol : Threat, TextAnchor.MiddleRight);
                y += rowH;
            }
            Text(new Rect(x, y + 2f * k, iw, uS * 1.5f), "숫자 키 = 명령 · F · 우클릭 · Esc = 닫기 · 공사는 건설 모듈 기계팔이 함", small, Dim, TextAnchor.MiddleLeft);
        }

        // v064 무기고 상점 · v066 Tab = 장비 / 강화 · v069 넓은 창 (마우스로 고르고 구매 · 그동안 캐릭터 멈춤) + 무기 모델 미리보기
        private void DrawArmoryShop(float k)
        {
            ArmoryModule am = ArmoryModule.Open;
            if (am == null) return;
            List<ArmoryModule.Entry> items = ArmoryModule.Entries(station);
            if (ArmoryModule.Focus >= items.Count) ArmoryModule.Focus = -1;
            Color g = ModuleFactory.ArmoryCol;
            float pad = Mathf.Round(16f * k), rowH = Mathf.Round(uL * 2.9f);
            float w = Mathf.Min(Screen.width - 80f * k, Mathf.Round(1040f * k)), h = Mathf.Min(Screen.height - 120f * k, Mathf.Round(620f * k));
            Rect r = new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.45f), w, h);
            Fill(r, new Color(0.02f, 0.07f, 0.045f, 0.92f));
            Frame(r, new Color(g.r, g.g, g.b, 0.75f), Mathf.Max(1f, Mathf.Round(k)));
            uiRects.Add(r);
            float x = r.x + pad, y = r.y + pad, iw = w - pad * 2f;
            Text(new Rect(x, y, iw, uL * 1.7f), $"전술 무기고 · Lv{am.Level}", title, g, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, iw, uL * 1.7f), $"He-3 {station.He3:0}", title, Color.white, TextAnchor.MiddleRight);
            y += uL * 1.8f;
            ModuleDef ad = ModuleDefs.Get(ModuleType.Armory);   // v130 표대로 (가장 높은 무기고 기준)
            int alv = Mathf.Clamp(Upgrades.ArmoryLv > 0 ? Upgrades.ArmoryLv : am.Level, 1, 5);
            string perk = alv >= 2 ? $"상점 -{ad.Stat[alv - 1] * 100f:0}% · 생명선 +{ad.Range[alv - 1]:0}m" : "Lv2부터 할인 · 생명선 연장";
            Text(new Rect(x, y, iw, uS * 1.5f), (am.Near ? "탄약·절단기 자동 보충 중 · " : "20m 안 = 탄약·절단기 자동 보충 · ") + perk, small, am.Near ? Good : Dim, TextAnchor.MiddleLeft);
            y += uS * 1.9f;

            // 왼쪽: 탭 + 목록 · 오른쪽: 미리보기·설명·구매
            float lw = Mathf.Round(iw * 0.5f), gap = Mathf.Round(14f * k), rw = iw - lw - gap;
            string[] tabs = { "장비 (무기·소모품)", "강화" };
            float tw0 = Mathf.Round(lw * 0.5f - 3f * k), th = Mathf.Round(uL * 1.6f);
            for (int i = 0; i < 2; i++)
            {
                Rect tr = new Rect(x + i * (tw0 + 6f * k), y, tw0, th);
                bool on = ArmoryModule.Tab == i, hv = tr.Contains(Event.current.mousePosition);
                Fill(tr, on ? new Color(g.r * 0.45f, g.g * 0.45f, g.b * 0.45f, 0.9f) : hv ? new Color(1f, 1f, 1f, 0.08f) : new Color(0f, 0f, 0f, 0.35f));
                Text(tr, tabs[i], label, on ? Color.white : Dim, TextAnchor.MiddleCenter);
                if (GUI.Button(tr, GUIContent.none, GUIStyle.none) && !on) { ArmoryModule.Tab = i; ArmoryModule.Focus = -1; Sfx.Play("ui.click"); }
            }
            float ly = y + th + 8f * k;
            for (int i = 0; i < items.Count; i++)
            {
                ArmoryModule.Entry e = items[i];
                bool can = e.Can, owned = e.Why == "보유" || e.Why == "최고" || e.Why == "가득", foc = i == ArmoryModule.Focus;
                Rect row = new Rect(x, ly, lw, rowH - 4f * k);
                bool hv = row.Contains(Event.current.mousePosition);
                Fill(row, foc ? new Color(g.r * 0.35f, g.g * 0.35f, g.b * 0.35f, 0.85f) : hv ? new Color(1f, 1f, 1f, 0.07f) : can ? new Color(g.r * 0.18f, g.g * 0.18f, g.b * 0.18f, 0.7f) : new Color(0f, 0f, 0f, 0.35f));
                if (foc) Frame(row, g, 1f);
                float kw = Mathf.Round(uL * 1.5f);
                Rect kr = new Rect(row.x + 6f * k, row.y + (row.height - kw) * 0.5f, kw, kw);
                Fill(kr, can ? g : new Color(0.4f, 0.45f, 0.42f));
                Text(kr, (i + 1).ToString(), title, new Color(0.03f, 0.05f, 0.04f), TextAnchor.MiddleCenter, false);
                float tx = kr.xMax + 10f * k, tw = row.xMax - tx - 8f * k;
                Text(new Rect(tx, row.y + 2f * k, tw, uL * 1.4f), e.Name, label, can || owned ? Color.white : Dim, TextAnchor.MiddleLeft);
                Text(new Rect(tx, row.y + 2f * k, tw, uL * 1.4f), can ? e.Price : e.Why, small, owned ? Good : can ? UpCol : Threat, TextAnchor.MiddleRight);
                Text(new Rect(tx, row.y + uL * 1.4f, tw, uS * 1.4f), e.Info, small, Dim, TextAnchor.MiddleLeft);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) { ArmoryModule.Focus = i; Sfx.Play("ui.click"); }
                ly += rowH;
            }

            // 오른쪽
            Rect pr = new Rect(x + lw + gap, y, rw, r.yMax - pad - y - uS * 1.8f);
            Fill(pr, new Color(0f, 0f, 0f, 0.35f));
            ArmoryModule.Entry fe = ArmoryModule.Focus >= 0 ? items[ArmoryModule.Focus] : null;
            if (fe == null)
            {
                WeaponPreview.Hide();
                Text(pr, "왼쪽에서 상품을 고르세요 (숫자 키 = 바로 구매)", label, Dim, TextAnchor.MiddleCenter);
            }
            else
            {
                float py = pr.y + pad * 0.6f;
                Rect img = new Rect(pr.x + pad * 0.6f, py, pr.width - pad * 1.2f, Mathf.Round((pr.width - pad * 1.2f) * 0.6f));
                Texture tex = fe.Model != null ? WeaponPreview.Show(fe.Model) : null;
                if (fe.Model == null) WeaponPreview.Hide();
                if (tex != null) PixelRender.DrawImage(img, tex);   // v089 PS1 색감
                else Text(img, fe.Model != null ? "모델 불러오는 중" : "", small, Dim, TextAnchor.MiddleCenter);
                py = img.yMax + 8f * k;
                Text(new Rect(pr.x + pad * 0.6f, py, pr.width - pad * 1.2f, uL * 1.6f), fe.Name, title, Color.white, TextAnchor.MiddleLeft);
                py += uL * 1.7f;
                Text(new Rect(pr.x + pad * 0.6f, py, pr.width - pad * 1.2f, uL * 2.6f), fe.Info, label, MenuText, TextAnchor.UpperLeft);
                float bh = Mathf.Round(uL * 2.2f), bw = Mathf.Round(uL * 11f);
                Rect br = new Rect(pr.xMax - pad * 0.6f - bw, pr.yMax - pad * 0.6f - bh, bw, bh);
                bool owned = fe.Why == "보유" || fe.Why == "최고" || fe.Why == "가득";
                Text(new Rect(pr.x + pad * 0.6f, br.y, br.x - pr.x - pad, bh), fe.Can ? fe.Price : fe.Why, label, owned ? Good : fe.Can ? UpCol : Threat, TextAnchor.MiddleLeft);
                if (Btn(br, owned ? fe.Why : "구매", fe.Can && !Paused, out _, TextAnchor.MiddleCenter)) ArmoryModule.TryBuy(fe);
            }
            Text(new Rect(x, r.yMax - pad - uS * 1.5f, iw, uS * 1.5f), "클릭 = 고르기 · 숫자 키 = 바로 구매 · Tab = 탭 · F · 우클릭 · Esc = 닫기", small, Dim, TextAnchor.MiddleLeft);
        }
    }
}
