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
        // v142 헬멧·사수석·조종 화면도 정거장 화면과 같은 색 (상아 글 · 회청 이름표 · 주황 = 누를 것 · 빨강 = 위험) — 예전 하늘색·주황·청록
        private static Color HelmCol => Ivory;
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
                float ang = d.AngleFrom(eye, f, out Vector3 to), dist = to.magnitude;   // v217
                if (dist > range || dist < 1f) continue;
                if (ang > 50f) continue;
                if (Physics.Raycast(eye, to / dist, Mathf.Max(0f, dist - (d.Hollow ? 2f : d.Size * 0.6f) - 1f), GB.StationMask, QueryTriggerInteraction.Ignore)) continue;   // 정거장에 가림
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
                lockCands.Sort((a, b) => a.AngleFrom(eye, f, out _).CompareTo(b.AngleFrom(eye, f, out _)));
                int i = lockT != null ? lockCands.IndexOf(lockT) : -1;
                lockT = lockCands[(i + 1) % lockCands.Count];
                lockHold = Time.time + 4f;   // 직접 고른 건 4초 동안 바꾸지 않음
                Sfx.Play("ui.select");
                return;
            }
            bool keep = lockT != null && lockCands.Contains(lockT) && (Time.time < lockHold || curScore * 1.35f >= bestScore);
            if (!keep) lockT = best;
        }

        // ── 유인 포탑 사수 ──
        // v057 사수석 HUD (선외 활동 HUD와 같은 짜임): 조준점 + 둘레 표시(개틀링 과열 · 레일 충전 · 미사일 장전) · 포신이 실제로 겨눈 곳 · 오른쪽 아래 무장 칸
        //  (예전 아래 가운데 도움말 칸은 없앰 — 조작은 무장 칸 한 줄)
        // v058 사수 조준 UI: 선외 활동 바이저와 같은 짜임(나침반 · 수평선 · 조준점 둘레 큰 호 두 개)을 주황으로
        //  왼쪽 호 = 포탑 내구도 · 오른쪽 호 = 개틀링 열 / 레일건 충전·재충전 / 미사일 장전·남은 발수
        //  미사일: 잠금 원 (화면 세로 절반 × LockK) · 잠그는 중인 표적 = 좁아지는 꺾쇠 · 잠긴 표적 = 마름모 + 몇 발 · '조준 완료'
        private static Color GunCol => Ivory;
        private static Color GunDim => Soft;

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
            ArcText(cx, cy, R, true, $"포탑 {hp01 * 100f:0}%", hc);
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
            ArcText(cx, cy, R, false, atx, acol);
            if (t.Kind == ModuleType.MannedRail) DrawBurstMini(t, cx + ax + small.CalcSize(new GUIContent(atx)).x * 0.5f + 10f * k, ay, k);   // v061 우클릭 급속 3연사 (주 발사 표시 옆에 작게)
            if (under != null) Text(new Rect(cx - 160f * k, cy + R * 0.5f, 320f * k, uL * 1.6f), under, label, uc, TextAnchor.MiddleCenter);

            GunnerSlots(t);   // v142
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
            string s = t.Bursting ? "3연사" : ready ? "우클릭 3연사" : $"{t.BurstWait:0.0}초";
            Text(new Rect(tx, y, uL * 6f, h), s, tiny, c, TextAnchor.MiddleLeft, false);
            if (!ready && !t.Bursting)
            {
                float bw = 3f * (ps + pg) - pg, bh = Mathf.Max(1f, Mathf.Round(2f * k));
                Fill(new Rect(Mathf.Round(x), py + ps + pg, bw, bh), new Color(1f, 1f, 1f, 0.14f));
                Fill(new Rect(Mathf.Round(x), py + ps + pg, Mathf.Round(bw * t.Burst01), bh), c);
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
                    if (kv.Key == null || !ScreenOf(At(kv.Key), out Vector2 p)) continue;
                    float sz = Mathf.Lerp(30f, 12f, kv.Value) * k;
                    Corners(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), new Color(0.45f, 0.85f, 1f, 0.5f + 0.5f * kv.Value), Mathf.Max(1f, Mathf.Round(1.5f * k)), sz * 0.5f);
                }
                foreach (Debris d in u.Locks)
                {
                    if (d == null || !ScreenOf(At(d), out Vector2 p)) continue;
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
                if (kv.Key == null || !ScreenOf(At(kv.Key), out Vector2 p)) continue;
                float sz = Mathf.Lerp(34f, 14f, kv.Value) * k;
                Corners(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), new Color(GunCol.r, GunCol.g, GunCol.b, 0.5f + 0.5f * kv.Value), th, sz * 0.5f);
            }
            bool done = ms == MannedTurret.Salvo.Complete || ms == MannedTurret.Salvo.Firing;
            foreach (Debris d in t.Locked)
            {
                if (d == null || !ScreenOf(At(d), out Vector2 p)) continue;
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

        // v217 표적 표시 자리: 큰 배는 가운데(빈 통로)가 아니라 여기서 겨누게 되는 선체
        private Vector3 At(Debris d) => d.Hollow && cam != null ? d.AimFrom(cam.transform.position) : d.transform.position;

        private bool ScreenOf(Vector3 w, out Vector2 p)
        {
            Vector3 v = cam.WorldToViewportPoint(w);
            p = new Vector2(v.x * Screen.width, (1f - v.y) * Screen.height);
            return v.z > 0f;
        }

    }
}
