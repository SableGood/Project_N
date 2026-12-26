using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v153 시네마틱이 화면·입력을 잡고 있는지 (로슈 한계 · 출격 · 종료 연출을 한 번에)
    public static class Cine
    {
        public static bool Active => RocheCinematic.Active || DeployCinematic.Active || EndCinematic.Active;
        public static bool CamOn => RocheCinematic.CamOn || DeployCinematic.CamOn || EndCinematic.CamOn;
    }

    public enum EndKind { None, BossDown, Extract, Hold, CoreLost, Fall, Fail }

    // ── v153 종료 연출 (사용자 12-25: 끝나자마자 바로 로비로 넘어가서 이상함) ──
    //  BossDown  스테이지 클리어: 무너지는 적 모함 (5초) → 게임으로 돌아와 다음을 고름
    //  Extract   회수: EXODUS가 도약해 와 강선으로 걸고 → 접어서 우물에 싣고 클램프로 물림 → 도약 (16초 남짓 · v164 · v173 바닥문 없앰) → 결과 화면
    //  Hold      카론: 모함은 이미 도약 · 지켜 낸 정거장을 한 바퀴 → 결과
    //  CoreLost  사령부 파괴: 모듈이 차례로 터지고 사령부가 폭발 (6초) → 결과
    //  Fall      궤도 이탈: 불붙어 떨어지는 정거장 → 하얗게 → 결과
    //  Fail      작전 목표를 잃음 (호위 실패) → 결과
    //  - 시간은 멈추지 않음 (폭발·잔해가 게임 시간으로 움직임 · 멈춤 연출은 쓰지 않기로 함) · 입력은 막힘 · Esc·스페이스·클릭 = 건너뛰기
    //  - 끝 연출(BossDown 말고)은 카메라를 잡은 채 결과 화면이 그 위에 뜸 (장면은 계속 천천히 움직임)
    [DefaultExecutionOrder(-40)]   // OrbitCamera(-50) 다음 · PixelRender(100) 앞
    public partial class EndCinematic : MonoBehaviour
    {
        public static bool Active => inst != null && inst.running;
        public static bool CamOn => inst != null && inst.camOn;
        // 결과 화면 뒤 (연출이 끝난 장면이 아직 카메라를 쥐고 있음): 띠·검정·하양을 HUD 글 아래에 (GrayboxHUD.DrawResult가 부름)
        public static void DrawUnder() { if (inst != null && !inst.running && inst.camOn && Event.current.type == EventType.Repaint) inst.Overlay(); }
        private static EndCinematic inst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { inst = null; }

        private bool running, camOn, skip;
        private float fade, bars, t, clock;     // 검정 · 위아래 띠 · 컷 안 초 · 연출 시작부터 초
        private Color wash = Color.clear;       // 하얗게 덮는 색 (추락)
        private Vector3 camPos, camVel;
        private Quaternion camRot = Quaternion.identity;
        private float camFov = 48f;
        private Station station;
        private Transform stT;
        private Vector3 o, lit, fwd;
        private string head, sub;
        private float headAt = -1f;
        private bool bad;
        private System.Action done;
        private Mothership ms;
        private readonly List<LineRenderer> cables = new List<LineRenderer>();
        private System.Action<float> idle;      // 결과 화면 동안 계속 도는 것 (초)

        public static void Play(Station st, EndKind kind, Vector3 at, Quaternion rot, System.Action onDone)
        {
            if (kind == EndKind.None || st == null) { onDone?.Invoke(); return; }
            if (inst == null) inst = new GameObject("EndCinematic").AddComponent<EndCinematic>();
            inst.StopAllCoroutines();
            inst.station = st;
            inst.stT = st.transform;
            inst.o = st.transform.position;
            inst.done = onDone;
            inst.skip = false;
            inst.running = true;
            inst.clock = 0f;
            inst.headAt = -1f;
            SingleAssist.Release();   // 전술 감속 풀기
            inst.StartCoroutine(inst.Run(kind, at, rot));
        }

        private float Ext => station != null ? station.Extent : 20f;
        private static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
        private static float In(float a, float b, float x) => Mathf.InverseLerp(a, b, x);

        private void Title(string h, string s, bool isBad) { head = h; sub = s; bad = isBad; headAt = Time.unscaledTime; }

        private IEnumerator Run(EndKind kind, Vector3 at, Quaternion rot)
        {
            Light sun = RenderSettings.sun;
            lit = Vector3.ProjectOnPlane(sun != null ? -sun.transform.forward : new Vector3(0.7f, 0.4f, -0.5f), Vector3.up);
            lit = lit.sqrMagnitude > 1e-4f ? lit.normalized : Vector3.right;
            fwd = Vector3.Cross(Vector3.up, lit).normalized;
            fade = 0f;
            wash = Color.clear;
            idle = null;
            switch (kind)
            {
                case EndKind.BossDown: yield return BossDown(at, rot); break;
                case EndKind.Extract: yield return Extract(); break;
                case EndKind.CoreLost: yield return CoreLost(); break;
                case EndKind.Fall: yield return Fall(); break;
                default: yield return Hold(kind == EndKind.Fail); break;
            }
            if (kind == EndKind.BossDown)
            {
                // 게임으로: 검정 → 원래 시점 → 걷힘
                yield return Dark(1f, 0.35f);
                camOn = false;
                headAt = -1f;
                running = false;
                done?.Invoke();
                yield return Dark(0f, 0.6f);
                yield break;
            }
            running = false;
            done?.Invoke();
            // 결과 화면 뒤에서 장면이 계속 천천히 움직임
            float tt = 0f;
            while (true)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                tt += dt;
                fade = Mathf.MoveTowards(fade, 0f, dt / 1.2f);
                bars = Mathf.MoveTowards(bars, 0f, dt / 0.8f);
                wash.a = Mathf.MoveTowards(wash.a, 0f, dt / 2.2f);
                idle?.Invoke(tt);
                yield return null;
            }
        }

        // 한 컷: len초 동안 tick(0~1, 초) · 건너뛰면 끝 모습으로
        private IEnumerator Shot(float len, System.Action<float, float> tick, float cutIn = 0f)
        {
            t = 0f;
            camOn = true;
            tick(0f, 0f);
            while (t < len && !skip)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                t += dt;
                bars = Mathf.MoveTowards(bars, 1f, dt / 0.35f);
                if (cutIn > 0f) fade = Mathf.Clamp01(1f - t / cutIn);
                tick(Mathf.Clamp01(t / len), t);
                yield return null;
            }
            if (skip) tick(1f, len);
        }

        private IEnumerator Dark(float to, float len)
        {
            float from = fade, k = 0f;
            while (k < 1f)
            {
                k = Mathf.Min(1f, k + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / len);
                fade = Mathf.Lerp(from, to, k);
                if (!running) bars = Mathf.MoveTowards(bars, 0f, 0.05f);
                yield return null;
            }
        }

        private void Look(Vector3 p, Vector3 target) { camPos = p; camRot = Quaternion.LookRotation((target - p).normalized, Vector3.up); }

        private static void ClearField()
        {
            foreach (Debris d in new List<Debris>(Debris.All)) if (d != null) Destroy(d.gameObject);
        }

        // ── 스테이지 클리어: 무너지는 적 모함 ──
        //  v162 배는 BossWreck이 스스로 무너짐 (13초) → 여기선 카메라만: ① 뱃전에 바짝 (폭발이 꼬리에서 다가옴) ② 멀리서 두 동강 ③ 정거장 너머로 떨어지는 토막
        private IEnumerator BossDown(Vector3 at, Quaternion rot)
        {
            Title("적 모함 격파", "전선의 적이 물러납니다", false);
            BossWreck w = BossWreck.Last;
            if (w == null) w = BossWreck.Play(at, rot, Vector3.zero, EnemyBattlecruiser.Scale);
            Vector3 dir = Vector3.ProjectOnPlane(at - o, Vector3.up);
            dir = dir.magnitude > 45f ? dir.normalized : Vector3.ProjectOnPlane(rot * Vector3.right, Vector3.up).normalized;   // 머리 위에서 부서졌으면 배 옆쪽
            Vector3 fw = rot * Vector3.forward, sd = Vector3.Cross(Vector3.up, fw).normalized;
            if (Vector3.Dot(sd, lit) < 0f) sd = -sd;   // 햇빛 받는 쪽
            Vector3 Ship() => w != null ? w.transform.position : at;
            bool Room(float until) => w == null || w.T < until;
            float hit = -1f;
            Vector3 Shake(float s, float amp)
            {
                if (hit < 0f) return Vector3.zero;
                float a = amp * Mathf.Exp(-(s - hit) * 1.6f), n = s * 16f;
                return new Vector3(Mathf.PerlinNoise(n, 0.2f) - 0.5f, Mathf.PerlinNoise(0.6f, n) - 0.5f, Mathf.PerlinNoise(n, 3.1f) - 0.5f) * a;
            }
            const float K = EnemyBattlecruiser.Scale / 1.5f;   // v220 배 크기만큼 물러남
            // ① 뱃머리 옆 위에서 꼬리 쪽을 봄 (선체가 화면을 가로지름)
            if (Room(2f))
            {
                camFov = 58f;
                yield return Shot(Mathf.Max(0.6f, 2.5f - (w != null ? w.T : 0f)), (u, s) =>
                {
                    Vector3 c = Ship();
                    Look(c + (fw * (96f - 16f * u) + sd * (62f + 4f * u) + Vector3.up * (20f + 5f * u)) * K, c + (Vector3.down * 4f - fw * 22f) * K);
                });
            }
            // ② 멀리 옆에서: 빛이 새다가 두 동강 → 뒤 토막 폭발
            Vector3 c2 = Ship(), p2 = c2 + (sd * 205f + fw * 52f + Vector3.up * 30f) * K;
            camFov = 50f;
            yield return Shot(5.4f, (u, s) =>
            {
                if (hit < 0f && w != null && w.T >= BossWreck.BreakAt) hit = s;
                Look(p2 + (c2 - p2) * 0.1f * Ease(u) + Shake(s, 9f * K), c2 + Vector3.down * 10f * u * K);
            });
            // ③ 정거장 앞에서: 정거장이 앞에 크게 걸리고 앞 토막이 그 너머로 불타며 떨어짐
            if (w != null && w.Bow != null)
            {
                Vector3 b0 = w.Bow.position, away = Vector3.ProjectOnPlane(b0 - o, Vector3.up);
                away = away.magnitude > 20f ? away.normalized : dir;
                Vector3 p3 = o - away * (Ext + 40f) + Vector3.up * (Ext * 0.35f + 12f) + Vector3.Cross(Vector3.up, away) * 16f;
                Vector3 aim = b0;
                camFov = 50f;
                yield return Shot(3.6f, (u, s) =>
                {
                    if (w != null && w.Bow != null) aim = Vector3.Lerp(aim, w.Bow.position, 0.12f);
                    Look(p3 + Vector3.up * 3f * u, Vector3.Lerp(o + away * 60f, aim, 0.55f));
                });
            }
        }

        // ── 사령부 파괴 ──
        private IEnumerator CoreLost()
        {
            Title("사령부 파괴", "정거장을 잃었습니다", true);
            Sfx.Play("alarm", 0.8f, 0.7f);
            float R = Ext * 2.3f + 34f, a0 = Vector3.SignedAngle(Vector3.forward, lit, Vector3.up) + 28f;
            var left = new List<StationSection>();
            foreach (StationSection s in station.Sections) if (s != null && !s.IsCore && s.State != SectionState.Lost) left.Add(s);
            for (int i = left.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (left[i], left[j]) = (left[j], left[i]); }
            float gap = 3.1f / Mathf.Max(1, left.Count), next = 0.35f, spark = 0.1f;
            int n = 0;
            bool big = false;
            void Cam(float s, float grow)
            {
                Vector3 d = Quaternion.Euler(0f, a0 + s * 2.6f, 0f) * Vector3.forward;
                Look(o + d * R * grow + Vector3.up * R * 0.3f, o + Vector3.up * 2f);
            }
            camFov = 46f;
            yield return Shot(6.2f, (u, s) =>
            {
                Cam(s, Mathf.Lerp(0.82f, 1.2f, Ease(u)));
                while (n < left.Count && (s >= next || skip))
                {
                    next += gap;
                    StationSection m = left[n++];
                    if (m == null || m.State == SectionState.Lost) continue;
                    Vector3 q = m.Center;
                    if (!skip) { TurretFx.Explosion(q, Random.Range(3.4f, 5.6f), 0.9f); Sfx.Explode(q, 5f); }
                    m.BreakOff();
                }
                if (skip) { if (!big) { big = true; Husk(); } return; }
                if (s >= spark && s < 3.7f)
                {
                    spark = s + Random.Range(0.12f, 0.26f);
                    TurretFx.Explosion(o + Random.insideUnitSphere * 5f, Random.Range(1.6f, 2.8f), 0.5f);
                }
                if (!big && s >= 3.8f)
                {
                    big = true;
                    Husk();
                    TurretFx.Explosion(o, 15f, 1.8f);
                    TurretFx.Explosion(o + Vector3.up * 5f, 9f, 1.2f);
                    ShipFlame.Flash(o, 95f, new Color(1f, 0.74f, 0.46f), 0.9f);
                    Sfx.Play("exp.boss", 1f, 0.8f);
                }
            });
            idle = s => Cam(6.2f + s * 0.5f, 1.2f + 0.02f * s);
        }

        // 남은 정거장(사령부·뼈대)을 판재 잔해로: 모습만 옮긴 껍데기를 흩뜨림 (사령부 부품을 떼면 다른 스크립트가 찾다가 오류)
        private void Husk()
        {
            if (stT == null) return;
            var shell = new GameObject("StationHusk");
            shell.transform.SetPositionAndRotation(stT.position, stT.rotation);
            foreach (MeshRenderer r in stT.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (!r.enabled || mf == null || mf.sharedMesh == null || r.GetComponent<NoTint>() != null) continue;   // v157 분사 불꽃 등은 빼고
                var g = new GameObject("HuskPart") { layer = GB.DebrisLayer };
                g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                g.transform.localScale = r.transform.lossyScale;
                g.transform.SetParent(shell.transform, true);
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
            foreach (Renderer r in stT.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            ShardFx.Plates(shell.transform, Vector3.zero, o, 14, 4f, 60f);
            Destroy(shell, 0.1f);
        }

        // 정거장이 떠난 자리에 혼자 떠 있지 않게 (안드로이드 · 함재기)
        private static void HideOthers()
        {
            if (TetherPlayer.Main != null) foreach (Renderer r in TetherPlayer.Main.GetComponentsInChildren<Renderer>()) r.enabled = false;   // v164 선외에 있던 플레이어
            if (Companion.Main != null) foreach (Renderer r in Companion.Main.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (Craft c in FindObjectsByType<Craft>(FindObjectsSortMode.None)) foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        // ── 궤도 이탈: 해왕성으로 떨어짐 ──
        private IEnumerator Fall()
        {
            Title("궤도 이탈", $"{Stages.Now.Planet} 대기로 떨어집니다", true);
            float R = Ext * 1.7f + 30f, next = 0f, boom = 0.4f;
            Vector3 cp = o + (lit * 0.8f + fwd * 0.6f).normalized * R + Vector3.up * R * 0.62f;
            Vector3 drift = -fwd;
            Vector3 At(float s) => o + Vector3.down * 3.2f * s * s + drift * 2.2f * s * s;
            camFov = 48f;
            yield return Shot(5.4f, (u, s) =>
            {
                Vector3 p = At(s);
                if (stT != null) stT.position = p + Random.insideUnitSphere * 0.25f * u;
                Look(cp + Vector3.up * 3f * u, p);   // 카메라는 궤도에 남아 내려다봄
                if (skip) { wash = new Color(1f, 1f, 1f, 0.9f); return; }
                if (s >= next)
                {
                    // 대기 마찰 불꽃: 떨어지는 반대쪽(위)으로 끌림 (대형 포탑 폭발과 같은 각진 덩어리)
                    next = s + 0.03f;
                    Vector3 back = (-(Vector3.down * 3.2f + drift * 2.2f)).normalized;
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 q = p + Random.insideUnitSphere * 9f;
                        float r = Random.Range(2.5f, 5f) * (0.6f + u);
                        FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, q, Random.rotation, Vector3.one * r * 0.5f, Vector3.one * r, new Color(1f, 0.9f, 0.62f), new Color(0.4f, 0.07f, 0.02f, 0f), Random.Range(0.5f, 0.9f))
                            ?.Mid(new Color(1f, 0.46f, 0.12f, 0.9f), 0.4f).Move(back * (12f + 26f * u), 0.5f);
                    }
                }
                if (s >= boom && s < 4.4f)
                {
                    boom = s + Random.Range(0.35f, 0.6f);
                    Vector3 q = p + Random.insideUnitSphere * 7f;
                    TurretFx.Explosion(q, Random.Range(2.5f, 5f), 0.8f);
                    Sfx.Explode(q, 5f);
                }
                wash = new Color(0.92f, 1f, 0.97f, Ease(In(3.9f, 5.1f, s)));
            });
            if (stT != null) stT.position = o + Vector3.down * 4000f;   // 떨어진 뒤
            idle = s => Look(cp + Vector3.up * 3f, o + Vector3.down * (78f + 2f * s) + drift * 60f);
        }

        // ── 회수: EXODUS가 와서 정거장을 걸고 함께 도약 ──
        private IEnumerator Extract()
        {
            yield return Dark(1f, 0.4f);
            ClearField();
            HideOthers();
            Title("궤도 탈출", "EXODUS가 정거장을 회수합니다", false);
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            float hang = Ext + 46f;                                   // 정거장 위로 (배 밑 = 가운데에서 33m 아래)
            Vector3 hover = o + Vector3.up * hang - fwd * Mothership.Seat.z;   // 우물이 바로 위에 오게
            ms = Mothership.Spawn(hover - fwd * 700f, rot);
            if (ms == null) { yield return Hold(false); yield break; }
            ms.Lights(Mothership.Room.Outside);
            ms.SetWell(true);   // 배 밑 우물 불 (정거장을 비춤)
            ms.SetThrust(0f);
            ms.SetClamps(1f);   // v164 벌린 채 옴
            DeployCinematic.SetPipe(stT, 1f);

            // ① 도착: 정거장 앞에서 올려다봄 · 빛과 함께 나타나 머리 위로 미끄러져 와 멈춤 · v203 강선 넷을 쏘아 꽂음
            bool flash = false, stop = false, hook = false;
            float puff = 1.2f;
            Vector3 cp = o + lit * (Ext * 1.2f + 44f) + Vector3.down * 16f + fwd * (Ext + 34f);   // 햇빛 쪽 앞 아래 (정거장이 아래 가운데 · 배가 오른쪽 멀리서 머리 위로)
            camFov = 58f;
            yield return Shot(5.4f, (u, s) =>
            {
                float k = Mathf.Clamp01(s / 3.2f), back = 640f * Mathf.Pow(1f - k, 3.2f);
                ms.ArriveWarp(hover - fwd * back, 1f - Mathf.Clamp01(s / 0.35f));
                ms.SetThrust(0.5f * (1f - Ease(k)));
                Look(cp + lit * 6f * Ease(u), o + Vector3.up * hang * 0.42f - fwd * 20f * (1f - Ease(s / 3.4f)));
                DeployCinematic.SetPipe(stT, 1f - Ease(In(0.4f, 3.6f, s)));   // 채집관을 접음
                if (!flash) { flash = true; JumpFx.Arrive(ms, hover - fwd * 640f * Mathf.Pow(1f - 0.35f / 3.2f, 3.2f), 0.35f); Sfx.Play("en.warpbig"); Sfx.Later("ship.rise", 1.1f, 1f); }
                if (s > puff && s < 3.2f)
                {
                    puff = s + 0.34f;
                    foreach (Vector3 p in Mothership.RcsBow) ms.Rcs(p, Vector3.forward, 9f);
                }
                if (!stop && s > 3.1f) { stop = true; Sfx.Play("ship.clamp", 0.5f, 0.8f); }
                Cables(s - 3.3f, !skip);   // v203 발사
                if (stT != null) stT.position = o + (skip ? Vector3.zero : CableTug(s - 3.3f));
                if (!hook && s > 4.45f) { hook = true; Sfx.Play("ship.winch", 0.7f, 1.15f); }   // 감아 팽팽하게
            }, 0.5f);
            if (stT != null) stT.position = o;
            Cables(99f);

            // ② 선적: 접어서 우물에 싣고 클램프로 물림 (EndCinematic.Stow.cs)
            yield return Stow(rot, hover, hang);

            // ③ 출발: 멀리서 · 정거장을 품은 배가 나아가다 번쩍 사라짐 → 빈 궤도
            Vector3 ship0 = ms.transform.position;
            Vector3 mid = ship0 + Vector3.down * 12f;
            Vector3 side3 = (lit * 0.94f + fwd * 0.34f).normalized, near = mid + side3 * 122f + Vector3.up * 92f, cw = mid + side3 * 232f + Vector3.up * 58f;   // 가까이 위에서 우물 속 정거장을 보며 시작해 물러남
            const float Jump = 3.5f, JumpLen = 0.3f;
            bool ign = false, gone = false;
            camFov = 48f;
            yield return Shot(5.6f, (u, s) =>
            {
                float go = 5f * s * s;
                if (s < Jump)
                {
                    ms.transform.position = ship0 + fwd * go;
                    stT.position = SeatAt;
                    ms.SetThrust(Ease(In(0.2f, 1.6f, s)));
                    JumpFx.Spool(ms, In(Jump - 1f, Jump, s), fwd * (10f * s));
                }
                if (!ign && s > 0.2f) { ign = true; Sfx.Play("ship.ion"); Sfx.Later("ship.jump", Jump - 0.42f - 0.2f); }
                if (s >= Jump && !gone)
                {
                    gone = true;
                    stT.position = o + Vector3.down * 4000f;
                    if (!skip) JumpFx.Depart(ms);
                }
                if (s >= Jump && ms != null && ms.gameObject.activeSelf) ms.Warp(skip ? 1f : In(Jump, Jump + JumpLen, s));
                Vector3 to = mid + fwd * Mathf.Min(go, 5f * Jump * Jump) * 0.8f;
                Look(Vector3.Lerp(near, cw, Ease(In(0.5f, 3.4f, s))), Vector3.Lerp(to, mid + fwd * 40f + Vector3.down * 22f, Ease(In(Jump + 0.4f, 5.6f, s))));
            }, 0.3f);
            if (ms != null) ms.gameObject.SetActive(false);
            Vector3 c1 = camPos;
            Quaternion q1 = camRot;
            idle = s => { camPos = c1 + fwd * 0.8f * s; camRot = Quaternion.AngleAxis(-0.35f * s, Vector3.up) * q1; };
        }

        // v203 강선 넷을 쏘아 꽂음 (사용자 12-26: 부드럽게 붙는 대신 모함에서 발사되는 연출)
        //  우물 천장 발사대 → 갈고리가 하나씩 엇갈려 날아감 (강선은 출렁이며 풀려 나옴) → 사령부 윗면 네 귀에 박히며 정거장이 덜컥 → 강선이 튕기며 팽팽해짐
        //  s = 첫 발부터의 초 (음수 = 치움 · 크면 이미 걸린 모습)
        private static readonly float[] CableAt = { 0f, 0.15f, 0.33f, 0.44f };
        private const float CableFly = 0.3f;
        private const int CablePts = 20;
        private readonly List<Transform> hooks = new List<Transform>();
        private int cableShot, cableHit;     // 비트: 쏨 · 박힘 (소리와 불티는 한 번씩)
        private static Material hookMat;
        private void Cables(float s, bool fx = false)
        {
            if (ms == null) return;
            if (cables.Count == 0 && s >= 0f)
            {
                if (hookMat == null) hookMat = GB.Lit(new Color(0.34f, 0.36f, 0.4f));
                foreach (Vector3 _ in Mothership.RcsBelly)
                {
                    LineRenderer lr = new GameObject("TowCable").AddComponent<LineRenderer>();
                    lr.transform.SetParent(transform, false);
                    lr.useWorldSpace = true;
                    lr.positionCount = CablePts;
                    lr.startWidth = lr.endWidth = 0.42f;
                    lr.sharedMaterial = GB.Unlit(new Color(0.42f, 0.44f, 0.47f));
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    cables.Add(lr);
                    // 갈고리: 굵은 몸통 + 뒤 날개 둘 + 벌어지는 발톱 셋
                    Transform h = new GameObject("TowHook").transform;
                    h.SetParent(transform, false);
                    GB.Prim(PrimitiveType.Cube, "Body", h, new Vector3(0f, 0f, -0.9f), new Vector3(0.95f, 0.95f, 2.2f), hookMat, default, false);
                    GB.Prim(PrimitiveType.Cube, "FinH", h, new Vector3(0f, 0f, -1.9f), new Vector3(2.3f, 0.16f, 0.8f), hookMat, default, false);
                    GB.Prim(PrimitiveType.Cube, "FinV", h, new Vector3(0f, 0f, -1.9f), new Vector3(0.16f, 2.3f, 0.8f), hookMat, default, false);
                    for (int c = 0; c < 3; c++)
                    {
                        Transform claw = new GameObject("Claw").transform;
                        claw.SetParent(h, false);
                        claw.localRotation = Quaternion.Euler(0f, 0f, 120f * c);
                        GB.Prim(PrimitiveType.Cube, "Tooth", claw, new Vector3(0f, 0.5f, 0.35f), new Vector3(0.3f, 0.3f, 1.3f), hookMat, default, false);
                    }
                    hooks.Add(h);
                }
            }
            for (int i = 0; i < cables.Count; i++)
            {
                float t = s - CableAt[i], f = Mathf.Clamp01(t / CableFly), after = t - CableFly;
                bool on = s >= 0f && t >= 0f;
                cables[i].enabled = on;
                hooks[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector3 b = Mothership.RcsBelly[i], a = ms.W(new Vector3(Mathf.Sign(b.x) * 9f, 1f, b.z > 0f ? 12f : -27f));   // v164 우물 안쪽 천장 (발사대)
                Vector3 to = stT.position + ms.Dir(new Vector3(Mathf.Sign(b.x) * 4.4f, 5f, b.z > 0f ? 4.4f : -4.4f));   // 사령부 윗면 네 귀
                Vector3 dir = (to - a).normalized, side = Vector3.Cross(dir, ms.transform.forward).normalized, tip = Vector3.Lerp(a, to, f);
                // 날아가는 동안 = 뒤로 갈수록 출렁 · 박힌 뒤 = 튕기며 잦아듦
                float amp = after < 0f ? 1.7f * f * (1.15f - f) : 1.1f * Mathf.Exp(-6.5f * after) * Mathf.Cos(after * 42f + i), ph = after < 0f ? t * 34f + i * 1.7f : i * 1.7f;
                for (int k = 0; k < CablePts; k++)
                {
                    float u = k / (CablePts - 1f);
                    Vector3 p = Vector3.Lerp(a, tip, u);
                    if (Mathf.Abs(amp) > 0.01f) p += (side * Mathf.Sin(u * 11f - ph) + Vector3.Cross(dir, side) * Mathf.Cos(u * 8f - ph * 0.8f) * 0.6f) * (amp * Mathf.Sin(u * Mathf.PI));
                    cables[i].SetPosition(k, p);
                }
                hooks[i].SetPositionAndRotation(tip, Quaternion.LookRotation(dir, ms.transform.forward) * Quaternion.Euler(0f, 0f, after < 0f ? t * 900f : 45f));
                float open = after < 0f ? 0f : Mathf.Min(1f, after / 0.07f);
                for (int c = 0; c < 3; c++) hooks[i].GetChild(3 + c).localRotation = Quaternion.Euler(0f, 0f, 120f * c) * Quaternion.Euler(-34f * open, 0f, 0f);
                if (!fx) { cableShot |= 1 << i; cableHit |= 1 << i; continue; }
                if ((cableShot >> i & 1) == 0)
                {
                    cableShot |= 1 << i;
                    DotFx.Muzzle(a, dir, 5f, new Color(0.8f, 0.9f, 1f));
                    for (int k = 0; k < 3; k++) ShipFlame.Puff(a, (dir + Random.insideUnitSphere * 0.5f).normalized, 4f);
                    Sfx.Play("ship.harpoon", 1f, Random.Range(0.94f, 1.07f));
                }
                if (after >= 0f && (cableHit >> i & 1) == 0)
                {
                    cableHit |= 1 << i;
                    DotFx.Spark(to, -dir, 3f, new Color(1f, 0.78f, 0.45f), 9);
                    ShipFlame.Puff(to, -dir, 3f);
                    Sfx.Play("ship.bite", 1f, Random.Range(0.92f, 1.08f));
                }
            }
        }

        // 갈고리가 박힐 때마다 정거장이 그쪽으로 덜컥 (m)
        private Vector3 CableTug(float s)
        {
            Vector3 v = Vector3.zero;
            for (int i = 0; i < CableAt.Length; i++)
            {
                float t = s - CableAt[i] - CableFly;
                if (t < 0f) continue;
                Vector3 b = Mothership.RcsBelly[i];
                v += (Vector3.down + ms.Dir(new Vector3(Mathf.Sign(b.x), 0f, Mathf.Sign(b.z))) * 0.7f) * (0.55f * Mathf.Exp(-6f * t) * Mathf.Cos(t * 26f));
            }
            return v;
        }

        // ── 정거장을 한 바퀴 (카론 승리 · 작전 목표를 잃음) ──
        private IEnumerator Hold(bool fail)
        {
            if (head == null || headAt < 0f) Title(fail ? "작전 실패" : "작전 완료", fail ? station.FailWhy : Stages.Now.WinText, fail);
            float R = Ext * 2.1f + 30f, a0 = Vector3.SignedAngle(Vector3.forward, lit, Vector3.up) - 20f;
            void Cam(float s)
            {
                Vector3 d = Quaternion.Euler(0f, a0 + s * 4f, 0f) * Vector3.forward;
                Look(o + d * R + Vector3.up * R * 0.34f, o);
            }
            camFov = 46f;
            yield return Shot(3.4f, (u, s) => Cam(s));
            idle = s => Cam(3.4f + s * 0.6f);
        }

        void LateUpdate()
        {
            if (!camOn) return;
            Camera c = Camera.main;
            if (c == null) return;
            c.transform.SetPositionAndRotation(camPos, camRot);
            c.fieldOfView = camFov;
            c.cullingMask &= ~(1 << GB.PlayerLayer);   // 플레이어·1인칭 무기 안 보이게 (PixelRender가 다음 프레임에 되돌림)
        }

        void Update()
        {
            if (!running) return;
            clock += Time.unscaledDeltaTime;
            // 쏘거나 날던 손이 그대로 건너뛰지 않게 클릭·스페이스는 1.5초 뒤부터
            if (clock > 0.5f && GB.Pressed(UnityEngine.InputSystem.Key.Escape) || clock > 1.5f && (GB.Pressed(UnityEngine.InputSystem.Key.Space) || GB.LMBDown)) skip = true;
        }

        // 위아래 띠 · 하얀/검은 덮개
        private void Overlay()
        {
            Color old = GUI.color;
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            if (wash.a > 0.001f) { GUI.color = wash; GUI.DrawTexture(full, Texture2D.whiteTexture); }
            float bar = Mathf.Round(Screen.height * 0.11f * Ease(bars));
            GUI.color = Color.black;
            if (bar > 0f)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, bar), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
            }
            if (fade > 0.001f) { GUI.color = new Color(0f, 0f, 0f, fade); GUI.DrawTexture(full, Texture2D.whiteTexture); }
            GUI.color = old;
        }

        // 연출 중: 덮개 + 왼쪽 아래 제목 (HUD와 같은 도트 글꼴) + 건너뛰기 안내
        private GUIStyle big, small;
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = -100;   // HUD 위
            if (!running && (camOn || fade <= 0.001f && bars <= 0.001f)) return;   // 결과 화면 동안은 DrawUnder
            Overlay();
            if (!running) return;
            int p = Screen.height < 660 ? 1 : Mathf.Max(2, Mathf.RoundToInt(Screen.height / 540f));   // HUD와 같은 도트 하나
            if (big == null) big = new GUIStyle { font = UIFont.Middle, alignment = TextAnchor.UpperLeft };
            if (small == null) small = new GUIStyle { font = UIFont.G9, alignment = TextAnchor.UpperLeft };
            big.fontSize = 15 * p;
            small.fontSize = 10 * p;
            if (clock > 1.5f)
            {
                const string Hint = "Esc · 스페이스 · 클릭 = 건너뛰기";
                float w = small.CalcSize(new GUIContent(Hint)).x;
                Label(new Rect(Screen.width - w - 14f * p, Screen.height - 20f * p, w + 4f, 14f * p), Hint, small, new Color(0.55f, 0.58f, 0.64f, 0.8f * Mathf.Clamp01((clock - 1.5f) / 0.5f)), p);
            }
            if (headAt < 0f) return;
            float age = Time.unscaledTime - headAt - 0.5f, a = Mathf.Clamp01(age / 0.4f) * (1f - fade);
            if (a <= 0f) return;
            float x = 48f * p, y = Screen.height - Mathf.Round(Screen.height * 0.11f) - 52f * p;
            Color old = GUI.color;
            GUI.color = bad ? new Color(1f, 0.36f, 0.3f, a) : new Color(1f, 0.478f, 0.184f, a);
            GUI.DrawTexture(new Rect(x, y + 22f * p, Mathf.Round(150f * Ease(age / 0.7f)) * p, p), Texture2D.whiteTexture);
            GUI.color = old;
            Label(new Rect(x, y, Screen.width, 20f * p), head, big, bad ? new Color(1f, 0.36f, 0.3f, a) : new Color(0.945f, 0.933f, 0.886f, a), p);
            Label(new Rect(x, y + 28f * p, Screen.width, 14f * p), sub, small, new Color(0.75f, 0.78f, 0.83f, a), p);
        }

        private static void Label(Rect r, string s, GUIStyle st, Color c, int p)
        {
            if (string.IsNullOrEmpty(s)) return;
            st.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.75f);
            GUI.Label(new Rect(r.x + p, r.y + p, r.width, r.height), s, st);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }
    }
}
