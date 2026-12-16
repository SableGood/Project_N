using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v081 출격 연출 (모함 EXODUS → 작전 지역) ──
    //  작전을 시작할 때 한 번 (모함 미션 출격 창에서 방식 고름 · PlayerPrefs) · F9 = 다시 보기 (Shift = 다른 방식)
    //  사용자 구상: 평소 닫힌 함수 해치가 출격 때 펼쳐지고 전투기가 캐터펄트를 따라 나감 / 정거장을 사출할지, 정거장은 이미 궤도에 있고 플레이어만 갈지는 미정 → 둘 다
    //  A. 정거장 투하 (Release)
    //     ① 도착: v087 빈 하늘에 번쩍 → 정거장을 우물에 품은 EXODUS가 초광속으로 튀어 들어와 역분사로 미끄러져 멈춤
    //     ② 분리: 배 밑에서 올려다봄 · 경고등 · 도킹 클램프가 물러나고 배 밑 분사로 배가 떠올라 정거장이 열린 우물 바닥으로 빠져나옴
    //     ③ 이탈: v087 정거장 옆에 붙은 카메라 (따라가지 않음) · 머리 위 배가 고궤도로 올라가며 이온 추진기 점화 → 멀어짐 · 채집관(480m) 펼침 (①②에선 접어 둠)
    //  B. 전투기 출격 (Launch) — 정거장은 이미 궤도에 · v084 모함은 정거장에서 트리톤 쪽 BPark m (해가 앞에서 비춤 · 뒤로 트리톤)
    //     v086 모함을 옆·위로 비켜 세움 → ①에서 해치 너머로 정거장이 안 보임 (트리톤은 모함과 같이 옮겨 ②의 구도 그대로)
    //     ① 격납고: HERO01 뒤 왼쪽 위 · 경고등 · 함수 해치가 열리며 햇빛이 들어옴 · 레일 충전 · HERO01 추진기 점화 (가운데 → 링 좌우)
    //     ② 사출: 경사로 앞 왼쪽에서 통로 안을 들여다봄 · HERO01이 레일을 따라 (v084 세 배 빠르게, 끝 속도 270m/s) 튀어나와 옆을 스쳐 감 · 뒤로 모함 너머 트리톤
    //     ③ v087 정거장 반대편에서 오는 HERO01을 길 옆에 세운 카메라로 봄 · 다가오기 전에 뒤쪽 모함이 해치를 닫고 번쩍 초광속으로 사라짐
    //        · 기체가 카메라 옆을 스쳐 지나가면 카메라가 따라 돌아 해왕성 쪽 · 정거장이 아직 멀 때 검정
    //     v087 게임 첫머리: 사령부 윗면의 HERO01이 천천히 떠올라 빠르게 떠남
    //     v088 ① 2초: 해치가 열리는 동시에 레일 등이 뒤에서 앞으로 켜짐 (신호판 뺌) · ② 2초 고정 카메라 · 이미 발진 중 · 레일 불꽃 = 총구 화염 도트 그림
    //  우주답게: 바깥 컷은 흔들림 없음(진공 · 카메라도 떠 있는 것) · 소리는 기계·경보·교신 위주 · 큰 것은 느리게 · 감속은 역분사
    //  RocheCinematic과 같은 틀: 시간 멈춤(timeScale 0, 연출은 실제 시간) · 위아래 검은 띠 · Esc/스페이스 = 건너뛰기 · 클릭 = 다음 컷
    //  v086 교신 자막은 끔 (Subtitles = true면 다시 나옴)
    [DefaultExecutionOrder(-40)]   // OrbitCamera(-50) 다음에 카메라를 덮어씀 · PixelRender(100)가 배경 카메라를 맞춤
    public class DeployCinematic : MonoBehaviour
    {
        public enum Kind { Launch = 0, Release = 1, Off = 2 }
        public static readonly string[] KindNames = { "전투기 출격", "정거장 투하", "생략" };
        private const string PrefKey = "DeployIntro";
        public static Kind Chosen
        {
            get => (Kind)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 2);
            set { PlayerPrefs.SetInt(PrefKey, (int)value); PlayerPrefs.Save(); }
        }

        // ── 길이 (초) ──
        public const float CutIn = 0.5f, CutOut = 0.45f, BackIn = 0.8f;
        public const float ShotA1 = 7f, ShotA2 = 7.5f, ShotA3 = 8f;
        public const float ShotB1 = 2.4f, ShotB2 = 2f, LastFade = 1.2f;   // v086 ③④ → ③ 한 컷 (v087 ③ 길이 = BPassAt + BAfter) · v088 ①② 2초씩 (끝 검정 포함)
        public const float B1RailOn0 = 0.12f, B1RailOn1 = 0.75f;           // v088 ① 레일 등이 켜지는 동안 (컷 진행 0~1)
        public const float B2Pre = 0.1f, B2CutIn = 0.12f;                   // v088 ② 컷이 시작될 때 이미 레일을 달린 시간 (초) · 검정에서 빨리 걷힘 (달리는 첫 순간이 보이게)
        private static readonly Vector3 B2Aim = new Vector3(0f, -13.5f, 96f);   // v088 ② 고정 카메라가 보는 곳 (통로 안 · 배 기준)
        // ── A: 들어오는 거리(m) · 떠오르는 높이 · 떠날 때 가속(m/s²) · 점화 시각(초) ──
        public const float AArrive = 700f, ARise = 70f, ALeaveAcc = 26f, AIgnite = 2f;
        // v087 A①: 빈 하늘 → 이 시각에 초광속으로 튀어 들어옴 (늘어남이 풀리는 길이 · 그 뒤 미끄러져 멈추는 거리 m)
        public const float AWarpAt = 1.2f, AWarpLen = 0.3f, AGlide = 160f;
        public const float ACamSide = 22f, ACamUp = 2f, ACamBack = 16f;   // v087 A③ 정거장에 붙은 카메라 (옆 · 위 · 뒤 m)
        // ── B: 모함 대기 자리 (정거장에서 뒤로 · 위로 m) · v086 옆으로 · 더 위로 비킴 (①에서 정거장이 해치 밖 시야에서 빠짐) · 캐터펄트 끝 속도(m/s) · 레일 뒤 가속 ──
        public const float BPark = 1000f, BParkUp = 40f, BParkSide = 420f, BParkLift = 120f, BLaunchSpeed = 270f, BBoost = 45f;
        // ── B③ v087: 정거장 반대편(모함 쪽)에서 오는 기체를 카메라 옆에 세워 두고 봄 → 기체가 다가오기 전에 뒤쪽 모함이 도약해 사라짐
        //    → 기체가 카메라 옆을 스쳐 지나가면 카메라가 따라 돌아 해왕성 쪽 · 정거장에 아직 먼(약 2.6km) 때 검정
        //    카메라 (정거장에서 해 반대쪽으로 · 위로 m) · 기체가 카메라 옆을 지나는 시각(초) · 그때 옆 · 위 m · 지나간 뒤 길이(초)
        public const float BCamDist = 3200f, BCamUp = 1250f, BAimUp = 14f, BViewFov = 48f;
        public const float BPassAt = 4.2f, BPassSide = 18f, BPassUp = -6f, BAfter = 2.4f;
        //    모함 (기체 처음 자리에서 뒤 · 옆(+ = 화면 왼쪽) · 위 m) · 해치 닫힘 · 도약 시작 · 도약 길이 (초)
        public const float BShipBack = 320f, BShipSide = -170f, BShipUp = 60f;
        public const float BHatchClose = 1.0f, BJump = 1.8f, BJumpLen = 0.32f;
        // ── 출격 뒤 게임 첫머리: 사령부 윗면에 내려앉아 있던 HERO01이 천천히 떠올랐다가 빠르게 떠남 (게임 시간 · 초 · m · m/s²)
        public const float DepartWait = 1.6f, DepartLift = 3.2f, DepartRise = 6f, DepartBurn = 3.5f, DepartAcc = 70f;
        public static bool Subtitles = false;   // v086 교신 자막 (끔)

        public static bool Active => inst != null && inst.running;
        public static bool CamOn => inst != null && inst.camOn;   // 연출 카메라가 화면을 잡고 있는 동안 (1인칭 무기·생명선 숨김)
        private static DeployCinematic inst;

        private bool running, camOn, skip, nextCut;
        private float fade;
        private Vector3 camPos;
        private Quaternion camRot = Quaternion.identity;
        private float camFov = 50f;
        private Station station;
        private System.Action done;
        private Mothership ms;
        private Craft hero;   // v102 모함 우주선 탭에서 고른 기체
        private string sayWho, sayLine;
        private float sayAt;
        private PipeRig pipe;

        // 정거장 채집관(CollectorPipe 480m)·흡입구(Scoop): 0 = 접음(위 끝으로 줄임) · 1 = 펼침 (원래)
        private class PipeRig
        {
            private Transform p, sc;
            private Vector3 p0, ps0, s0;
            private float len = 480f;

            public static PipeRig Find(Transform st)
            {
                if (st == null) return null;
                var r = new PipeRig();
                foreach (Transform x in st.GetComponentsInChildren<Transform>(true))
                {
                    if (x.name == "CollectorPipe" && r.p == null) r.p = x;
                    else if (x.name == "Scoop" && r.sc == null) r.sc = x;
                }
                if (r.p == null) return null;
                r.p0 = r.p.localPosition; r.ps0 = r.p.localScale;
                if (r.sc != null) r.s0 = r.sc.localPosition;
                MeshFilter mf = r.p.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) r.len = mf.sharedMesh.bounds.size.y * r.ps0.y;
                return r;
            }

            public void Set(float k)
            {
                k = Mathf.Clamp01(k);
                if (p == null) return;
                p.gameObject.SetActive(k > 0.002f);
                p.localScale = new Vector3(ps0.x, ps0.y * Mathf.Max(0.002f, k), ps0.z);
                p.localPosition = p0 + Vector3.up * len * 0.5f * (1f - k);   // 위 끝은 그대로
                if (sc != null) sc.localPosition = s0 + Vector3.up * len * (1f - k);
            }
        }

        // 메뉴(모함 우물에 실린 동안): 채집관 접어 둠 · v087 메인 메뉴(정거장만)는 펼침
        public static void StowPipe(Transform station) { PipeRig.Find(station)?.Set(0f); }
        public static void SetPipe(Transform station, float k) { PipeRig.Find(station)?.Set(k); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { inst = null; }

        void OnDestroy() { if (running) PixelFx.Unscaled = false; }   // v088 연출 중 씬이 바뀌어도 도트 이펙트 시간을 되돌림

        public static void Play(Station st, Kind kind, System.Action onDone)
        {
            if (Active || RocheCinematic.Active || kind == Kind.Off) return;
            if (inst == null) inst = new GameObject("DeployCinematic").AddComponent<DeployCinematic>();
            inst.StopAllCoroutines();   // 지난 연출의 마지막 페이드가 남아 있으면 끊음
            inst.station = st;
            inst.done = onDone;
            inst.skip = false;
            inst.fade = 1f;   // 첫 프레임부터 검정 (게임 화면이 번쩍 보이지 않게)
            GameFlow.Cover = 0f;   // v087 출격 덮개 → 연출의 검정이 이어받음
            inst.running = true;
            inst.StartCoroutine(inst.Run(kind));
        }

        public static void Skip() { if (Active) inst.skip = true; }

        private IEnumerator Run(Kind kind)
        {
            running = true;
            Time.timeScale = 0f;
            PixelFx.Unscaled = true;   // v088 레일 불꽃 (총구 화염 그림)
            fade = 1f;
            sayLine = null;
            Transform stT = station != null ? station.transform : null;
            Vector3 o = stT != null ? stT.position : Vector3.zero;
            Light sun = RenderSettings.sun;
            Vector3 lit = sun != null ? -sun.transform.forward : new Vector3(0.72f, 0.47f, -0.5f).normalized;
            Vector3 litH = Vector3.ProjectOnPlane(lit, Vector3.up);
            litH = litH.sqrMagnitude > 1e-4f ? litH.normalized : Vector3.right;
            Vector3 fwd = Vector3.Cross(Vector3.up, litH).normalized;   // 배 앞: 햇빛이 배 왼쪽 옆면을 비추게 (카메라는 햇빛 쪽에서)

            if (kind == Kind.Release) yield return Release(stT, o, litH, fwd);
            else yield return Launch(o, litH, fwd);
            bool depart = kind == Kind.Launch;

            // ── 끝: 정거장 제자리 · 채집관 펼침 · 모함·기체 지움 · 게임으로 ──
            if (stT != null) stT.position = o;
            TritonApproach.Hold = false;   // v086 (건너뛰어도)
            pipe?.Set(1f);
            pipe = null;
            if (ms != null) Destroy(ms.gameObject);
            if (hero != null) Destroy(hero.gameObject);
            ms = null; hero = null;
            heroFlames.Clear();
            fade = 1f;
            camOn = false;
            sayLine = null;
            Time.timeScale = 1f;
            PixelFx.Unscaled = false;
            running = false;   // 게임 입력·시간 되돌림 (검정에서 걷히는 동안은 화면만)
            done?.Invoke();
            if (depart && stT != null) StartCoroutine(HeroDepart(stT, (-litH + Vector3.up * 0.55f).normalized));   // v087 타고 온 HERO01이 떠남
            yield return Fade(1f, 0f, BackIn);
        }

        // ── A. 정거장 투하 ──
        private IEnumerator Release(Transform stT, Vector3 o, Vector3 litH, Vector3 fwd)
        {
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 home = o - rot * Mothership.Seat;   // 정거장을 우물에 품은 자리
            ms = Mothership.Spawn(home - fwd * AArrive, rot);
            if (ms == null) yield break;
            pipe = PipeRig.Find(stT);
            pipe?.Set(0f);   // 우물에 실린 동안은 채집관을 접어 둠
            ms.SetWell(true);
            ms.SetThrust(0f);
            float nextPuff = 0f;

            // ① v087 도착: 아무것도 없던 하늘 → 번쩍 · 앞뒤로 늘어난 모함이 초광속으로 튀어 들어옴 (정거장도 우물에 실린 채) → 역분사로 미끄러져 멈춤
            if (!skip)
            {
                camOn = true;
                camFov = 42f;
                Vector3 cp = o + litH * 280f + Vector3.up * 120f;   // 위에서 내려다봄 (배 뒤로 해왕성)
                camPos = cp;
                camRot = Quaternion.LookRotation((o - fwd * AGlide * 0.55f - Vector3.up * 10f - cp).normalized, Vector3.up);
                Vector3 glide0 = home - fwd * AGlide;
                bool flash = false;
                Say("EXODUS 관제", "해왕성 저궤도 진입. 투하 지점까지 상대 속도 맞추는 중.");
                yield return Shot(ShotA1, (t, clock) =>
                {
                    if (clock < AWarpAt)
                    {
                        // 아직 안 옴: 배·정거장을 멀리 (화면 밖)
                        ms.ArriveWarp(glide0, 1f);
                        if (stT != null) stT.position = o + (ms.transform.position - home);
                        return;
                    }
                    if (!flash)
                    {
                        flash = true;
                        Sfx.Play("en.warpbig", 0.8f, 0.9f);
                        ShipFlame.Flash(glide0 + fwd * 40f, 280f, new Color(0.6f, 0.85f, 1f), 0.8f);
                        ShipFlame.Streak(glide0 - fwd * 2600f, fwd, 2700f, 10f, new Color(0.55f, 0.8f, 1f), 1f);
                    }
                    float wk = 1f - Mathf.Clamp01((clock - AWarpAt) / AWarpLen);
                    float g = Mathf.Clamp01((clock - AWarpAt - AWarpLen) / Mathf.Max(0.1f, ShotA1 - AWarpAt - AWarpLen));
                    Vector3 at = Vector3.Lerp(glide0, home, 1f - Mathf.Pow(1f - g, 3f));   // 미끄러지다 천천히 멈춤
                    ms.ArriveWarp(at, wk * wk);
                    if (stT != null) stT.position = o + (ms.transform.position - home);
                    if (g > 0f && g < 0.8f && clock >= nextPuff)
                    {
                        nextPuff = clock + 0.4f;
                        foreach (Vector3 p in Mothership.RcsBow) ms.Rcs(p, Vector3.forward, 10f);   // 앞으로 뿜어 감속
                    }
                });
            }
            ms.ArriveWarp(home, 0f);
            ms.transform.position = home;
            if (stT != null) stT.position = o;

            // ② 분리 (배 밑에서 올려다봄)
            if (!skip)
            {
                camOn = true;
                camFov = 52f;
                Vector3 cp = o + Vector3.down * 48f + litH * 34f - fwd * 30f;
                camPos = cp;
                camRot = Quaternion.LookRotation((o + Vector3.up * 6f - cp).normalized, Vector3.up);
                bool alarm = false, clampSnd = false, rise = false;
                nextPuff = 0f;
                Say("EXODUS 관제", "도킹 클램프 해제. 정거장 분리 — 셋, 둘, 하나.");
                yield return Shot(ShotA2, (t, clock) =>
                {
                    if (!alarm && t > 0.04f) { alarm = true; Sfx.Play("alarm", 0.6f, 0.8f); }
                    ms.SetClamps(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.4f, t)));
                    if (!clampSnd && t > 0.15f) { clampSnd = true; Sfx.Play("mt.hatch", 0.9f, 0.7f); }
                    float r = Mathf.InverseLerp(0.42f, 1f, t);
                    ms.transform.position = home + Vector3.up * ARise * r * r;   // 천천히 떠오르기 시작
                    if (r > 0f && !rise) { rise = true; Sfx.Play("st.dismantle", 0.8f, 0.6f); }
                    if (r > 0f && r < 0.4f && clock >= nextPuff)
                    {
                        nextPuff = clock + 0.3f;
                        foreach (Vector3 p in Mothership.RcsBelly) ms.Rcs(p, Vector3.down, 9f);   // 아래로 뿜어 떠오름
                    }
                    camPos = cp + Vector3.down * 4f * t;   // 아주 조금 물러남
                    camRot = Quaternion.LookRotation((o + Vector3.up * 6f - camPos).normalized, Vector3.up);
                });
            }
            ms.SetClamps(1f);

            // ③ 이탈 (v087 카메라는 정거장 옆에 붙은 채 · 머리 위로 떠오른 모함이 점화해 고궤도로 멀어져 감)
            if (!skip)
            {
                camOn = true;
                camFov = 50f;
                bool ign = false;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 cp = o + right * ACamSide + Vector3.up * ACamUp - fwd * ACamBack;   // 정거장 바로 옆 (정거장이 화면 아래 귀퉁이)
                camPos = cp;
                Quaternion fixedRot = Quaternion.LookRotation((home + Vector3.up * (ARise + 40f) + fwd * 160f - cp).normalized, Vector3.up);
                camRot = fixedRot;
                Say("EXODUS 관제", "정거장 궤도 안착 · 채집관 전개 확인. EXODUS는 고궤도에서 대기한다 — 회수가 필요하면 부르게.");
                yield return Shot(ShotA3, (t, clock) =>
                {
                    float burn = Mathf.Max(0f, clock - AIgnite);
                    float up = ARise + 10f * clock;
                    ms.transform.position = home + Vector3.up * up + fwd * 0.5f * ALeaveAcc * burn * burn;
                    ms.transform.rotation = Quaternion.AngleAxis(-7f * Mathf.SmoothStep(0f, 1f, clock / 3f), right) * rot;   // 함수를 조금 듦
                    ms.SetThrust(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AIgnite, AIgnite + 1.6f, clock)));
                    pipe?.Set(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 6.5f, clock)));   // 채집관이 해왕성 쪽으로 내려감
                    if (!ign && clock >= AIgnite) { ign = true; Sfx.Play("en.warpbig", 0.55f, 0.7f); }
                    // 정거장에 붙은 카메라: 따라가지 않고 그대로 (아주 조금 고개만 듦)
                    camPos = cp;
                    camRot = Quaternion.AngleAxis(-4f * Mathf.SmoothStep(0f, 1f, t), fixedRot * Vector3.right) * fixedRot;
                });
            }
        }

        // ── B. 전투기 출격 ──
        private IEnumerator Launch(Vector3 o, Vector3 litH, Vector3 fwd)
        {
            // v084 모함: 정거장에서 트리톤 쪽 (트리톤을 등지고 함수가 정거장을 봄) → 캐터펄트가 정거장 쪽으로 곧게
            Vector3 tri = TritonApproach.Inst != null ? Vector3.ProjectOnPlane(TritonApproach.Inst.transform.position - o, Vector3.up) : -litH;
            tri = tri.sqrMagnitude > 1e-4f ? tri.normalized : -litH;
            Vector3 dir = -tri;   // 모함 → 정거장
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 mouthAt0 = o - dir * BPark + Vector3.up * BParkUp;   // v084 자리 (②의 트리톤 구도가 이 자리 기준)
            Vector3 mouthAt = mouthAt0 + Vector3.Cross(Vector3.up, dir).normalized * BParkSide + Vector3.up * BParkLift;   // v086 옆·위로 비킴
            ms = Mothership.Spawn(mouthAt - rot * Mothership.Mouth, rot);
            if (ms == null) yield break;
            // v086 트리톤을 모함과 같이 옮겨 둠 (①②의 하늘 그대로) · ③에서 제자리로
            if (TritonApproach.Inst != null) { TritonApproach.Hold = true; TritonApproach.Inst.transform.position += mouthAt - mouthAt0; }
            ms.SetBay(true);
            ms.SetGuide(1f);
            ms.SetRail(0f);
            ms.SetThrust(0f);
            Vector3 seat = Mothership.HeroSeat;
            hero = Craft.Spawn(ms.W(seat), rot);   // v102 고른 기체 (바닥이 왕복대에 닿게)
            if (hero != null) { seat = Mothership.RailStart + Vector3.up * hero.SeatLift; hero.transform.position = ms.W(seat); }
            heroFlames.Clear();
            if (hero != null)
                foreach (Vector4 f in hero.Nozzles) heroFlames.Add(ShipFlame.Create(hero.transform, new Vector3(f.x, f.y, f.z), Vector3.back, f.w, 1.5f, 14f, Mothership.Amber, 12f));

            // ① 격납고 (HERO01 뒤 왼쪽 위 · 앞 해치 쪽을 봄) · v088 2초: 함수 해치가 열리는 동시에 레일 등이 뒤에서 앞으로 켜짐 → 검정 (신호판은 뺌)
            RailLights rl = RailLights.Create(ms.transform, seat.z - 10f, Mothership.Mouth.z - 2f);
            if (!skip)
            {
                camOn = true;
                camFov = 56f;
                Vector3 lp = new Vector3(-7.5f, -11.5f, 31.2f), la = new Vector3(0.5f, -15.5f, 75f);
                bool s0 = false, s1 = false, s2 = false;
                yield return Shot(ShotB1, (t, clock) =>
                {
                    camPos = ms.W(lp + new Vector3(0.3f, 0.2f, 1.5f) * t);   // 기체 뒤에서 아주 조금 다가감
                    camRot = Quaternion.LookRotation(ms.Dir(la - lp).normalized, ms.transform.up);
                    if (!s0) { s0 = true; ms.Warn(true); Sfx.Play("alarm", 0.5f, 0.9f); Sfx.Play("mt.hatch", 1f, 0.6f); Sfx.Play("st.dismantle", 0.7f, 0.5f); }
                    ms.SetHatch(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.85f, t)));
                    float rk = Mathf.InverseLerp(B1RailOn0, B1RailOn1, t);
                    ms.SetRail(rk);
                    rl.Light(rk, clock);
                    if (!s1 && t > B1RailOn0) { s1 = true; Sfx.Play("mt.charge", 0.9f, 0.8f); }
                    if (!s2 && t > 0.55f && hero != null)   // 추진기 예열 (②에서 이미 발진 중)
                    {
                        s2 = true;
                        Sfx.Play("hero.launch", 0.4f, 1.4f);
                        foreach (Vector3 rp in hero.RcsPoints) ShipFlame.Puff(hero.transform.TransformPoint(rp), hero.transform.TransformDirection(new Vector3(Mathf.Sign(rp.x), 0f, 0f)), 1.6f);
                    }
                    float ig = Mathf.InverseLerp(0.5f, 0.95f, t);
                    for (int i = 0; i < heroFlames.Count; i++) heroFlames[i].Set(Mathf.Clamp01(ig * 1.6f - i * 0.3f) * (0.35f + 0.08f * Mathf.Sin(clock * 40f + i)));
                    if (hero != null) hero.Thrust(Mathf.Lerp(0f, 1.2f, ig));
                });
            }
            ms.SetHatch(1f);
            ms.SetRail(1f);
            ms.Warn(false);
            HeroFlames(0.35f);

            // ② 사출 (밖: 경사로 앞 왼쪽에서 통로 안을 들여다봄 · 뒤로 모함 너머 트리톤) · v088 카메라 고정 · 컷이 시작될 때 이미 레일을 달리는 중 · 2초 뒤 검정
            //    레일 마찰 불꽃 = 총구 화염 도트 그림 (PixelFx · 연출 동안 실제 시간으로 재생)
            float railLen = Mothership.RampTip.z - seat.z;
            float acc = BLaunchSpeed * BLaunchSpeed / (2f * railLen), railT = BLaunchSpeed / acc;
            if (!skip)
            {
                camOn = true;
                camFov = 50f;
                Vector3 cl = new Vector3(-17f, -12f, 178f);
                camPos = ms.W(cl);
                camRot = Quaternion.LookRotation((ms.W(B2Aim) - camPos).normalized, ms.transform.up);
                bool fired = false, cleared = false;
                yield return Shot(ShotB2, (t, clock) =>
                {
                    float tt = clock + B2Pre;
                    float z = tt < railT ? 0.5f * acc * tt * tt : railLen + BLaunchSpeed * (tt - railT) + 0.5f * BBoost * (tt - railT) * (tt - railT);
                    if (hero != null) hero.transform.position = ms.W(seat + Vector3.forward * z);
                    if (!fired) { fired = true; Sfx.Play("hero.launch", 1f, 1.05f); Say(hero != null ? hero.Title : "HERO01", "발진!"); }
                    // 레일 위를 미끄러지는 동안 두 레일 접점에서 불꽃 (빠를수록 크게 · 뒤로 뻗음)
                    if (tt < railT + 0.05f)
                    {
                        float sp = acc * Mathf.Min(tt, railT), k01 = sp / BLaunchSpeed;
                        Vector3 back = -ms.transform.forward;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Vector3 at = ms.W(new Vector3(side * RailX, RailY, seat.z + z + Random.Range(-5f, 3f)));
                            Vector3 fan = (back * 0.7f + ms.transform.right * side * 0.9f + ms.transform.up * 0.3f).normalized;   // 레일 바깥 · 뒤로 부채꼴
                            PixelFx.Play(PixelFx.MuzzleFlash, at, fan, (1.2f + 2.4f * k01) / 22f, null, Random.Range(1f, 1.4f), 1f, Color.Lerp(new Color(1f, 0.62f, 0.25f), new Color(1f, 0.92f, 0.6f), Random.value));
                            if (Random.value < 0.35f + 0.4f * k01)
                                PixelFx.Play(PixelFx.Hit, at, fan, (1.2f + 1.6f * k01) / 40f, null, 1f, 1f, new Color(1f, 0.8f, 0.45f), back * sp * 0.08f + ms.transform.up * Random.Range(1f, 4f));
                        }
                        rl.Light(1f, clock * 3f);   // 레일 등이 앞으로 빠르게 흐름
                    }
                    if (!cleared && tt >= railT)
                    {
                        cleared = true;
                        if (hero != null) hero.Thrust(2f);
                        Sfx.Play("en.warp", 0.6f, 1.3f);
                    }
                    HeroFlames(cleared ? 1f : 0.75f);
                    ms.SetRail(1f - 0.6f * Mathf.InverseLerp(railT, railT + 1f, tt));
                }, CutOut, B2CutIn);
            }
            if (rl != null) Destroy(rl.gameObject);

            // ③ v087 정거장 반대편: 카메라를 기체가 지나갈 길 옆에 세움 → 먼저 뒤쪽 모함이 해치를 닫고 도약해 사라짐
            //    → 기체가 카메라 옆을 스쳐 지나가면 카메라가 따라 돌아 해왕성 쪽 (정거장은 아직 멀리) → 검정
            TritonApproach.Hold = false;   // 트리톤 제자리 (다음 프레임 TritonApproach가 되돌림)
            if (!skip && hero != null)
            {
                hero.gameObject.SetActive(true);
                camOn = true;
                camFov = BViewFov;
                Vector3 h = litH;   // 카메라 → 정거장 = 해 쪽 (처음엔 해를 등지고 다가오는 기체·모함을 봄 · 끝은 역광의 해왕성 가장자리)
                Vector3 aim = o + Vector3.up * BAimUp;
                Vector3 cp = aim - h * BCamDist + Vector3.up * BCamUp;
                Vector3 fly = (aim - cp).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, fly).normalized;
                Vector3 pass = cp + side * BPassSide + Vector3.up * BPassUp;
                Vector3 p0 = pass - fly * BLaunchSpeed * BPassAt;
                Vector3 mpos = p0 - fly * BShipBack + side * BShipSide + Vector3.up * BShipUp;
                Vector3 wf = (-side * 0.75f - fly * 0.45f + Vector3.up * 0.5f).normalized;   // 도약 방향: 카메라에서 멀어지며 화면 오른쪽 위로
                ms.gameObject.SetActive(true);
                ms.transform.localScale = Vector3.one;
                ms.transform.SetPositionAndRotation(mpos, Quaternion.LookRotation(wf, Vector3.up));
                ms.SetHatch(1f);
                ms.SetRail(0.4f);
                ms.SetThrust(0f);
                hero.Thrust(2f);
                HeroFlames(1f);
                camPos = cp;
                camRot = Quaternion.LookRotation(((p0 + mpos) * 0.5f - cp).normalized, Vector3.up);
                Vector3 down = Quaternion.AngleAxis(32f, side) * fly;   // 지나간 뒤 해왕성 쪽 (기체 너머로 내려봄)
                bool s0 = false, s1 = false, s2 = false, whoosh = false;
                yield return Shot(BPassAt + BAfter, (t, clock) =>
                {
                    Vector3 hp = pass + fly * BLaunchSpeed * (clock - BPassAt);
                    hero.transform.position = hp;
                    hero.transform.rotation = Quaternion.LookRotation(fly, Vector3.up) * Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(clock * 1.1f));
                    HeroFlames(0.9f + 0.1f * Mathf.Sin(clock * 30f));
                    camPos = cp + Vector3.up * 0.3f * Mathf.Sin(clock * 0.8f);
                    // 모함: 해치 닫힘 → 추진기 충전 → 도약 (늘어나며 번쩍 · 긴 빛줄기)
                    if (ms != null && ms.gameObject.activeSelf)
                    {
                        if (!s0) { s0 = true; Sfx.Play("mt.hatch", 0.35f, 0.8f); }
                        ms.SetHatch(1f - Mathf.SmoothStep(0f, 1f, clock / BHatchClose));
                        ms.SetRail(Mathf.Lerp(0.4f, 0f, clock / BHatchClose));
                        ms.SetThrust(Mathf.InverseLerp(BHatchClose, BJump, clock));
                        if (!s1 && clock >= BHatchClose) { s1 = true; Sfx.Play("mt.charge", 0.6f, 0.5f); }
                        if (clock >= BJump) ms.Warp(Mathf.InverseLerp(BJump, BJump + BJumpLen, clock));
                    }
                    if (!s2 && clock >= BJump + BJumpLen * 0.7f)
                    {
                        s2 = true;
                        Sfx.Play("en.warpbig", 0.6f, 1.1f);
                        ShipFlame.Flash(mpos + wf * 80f, 260f, new Color(0.6f, 0.85f, 1f), 0.9f);
                        ShipFlame.Streak(mpos - wf * 150f, wf, 3200f, 9f, new Color(0.55f, 0.8f, 1f), 1.2f);
                    }
                    if (!whoosh && clock >= BPassAt - 0.35f) { whoosh = true; Sfx.Play("hero.launch", 1f, 1.25f); }
                    // 카메라: 모함이 사라질 때까지는 기체와 모함 사이 → 기체를 따라 (지나갈 땐 뒤늦게 휙 돎) → 지나간 뒤 해왕성 쪽으로 내려봄
                    Vector3 toF = (hp - cp).normalized;
                    float mw = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BJump + BJumpLen, BJump + 1.4f, clock));
                    Vector3 dir = mw > 0f ? Vector3.Slerp(toF, ((p0 + mpos) * 0.5f - cp).normalized, mw * 0.85f) : toF;
                    float after = Mathf.InverseLerp(BPassAt + 0.2f, BPassAt + 1.6f, clock);
                    if (after > 0f) dir = Vector3.Slerp(dir, (toF + down).normalized, Mathf.SmoothStep(0f, 1f, after) * 0.6f);
                    camRot = Quaternion.Slerp(camRot, Quaternion.LookRotation(dir, Vector3.up), Damp(clock < BPassAt - 0.5f ? 3f : 4.5f));
                }, LastFade);
            }
            if (ms != null) ms.gameObject.SetActive(false);
        }

        // v087 출격 연출 뒤 게임 첫머리: 사령부 윗면에 내려앉아 있던 HERO01 (조종사는 정거장에 내림) → 천천히 떠올라 빠르게 모함으로 떠남
        private IEnumerator HeroDepart(Transform stT, Vector3 away)
        {
            if (stT == null) yield break;
            Vector3 top = Vector3.up * (ModuleSlot.CmdLength * 0.5f + Mothership.HeroLift);
            Vector3 flat = Vector3.ProjectOnPlane(away, Vector3.up);
            Quaternion r0 = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward, Vector3.up);
            Craft h = Craft.Spawn(stT.TransformPoint(top), r0);   // v102 고른 기체
            if (h == null) yield break;
            top = Vector3.up * (ModuleSlot.CmdLength * 0.5f + h.SeatLift);
            h.transform.position = stT.TransformPoint(top);
            foreach (Collider c in h.GetComponentsInChildren<Collider>(true)) c.enabled = false;   // 장식 (데브리·총알에 안 걸리게)
            var flames = new List<ShipFlame>();
            foreach (Vector4 f in h.Nozzles) flames.Add(ShipFlame.Create(h.transform, new Vector3(f.x, f.y, f.z), Vector3.back, f.w, 1.5f, 14f, Mothership.Amber, 12f));
            foreach (ShipFlame f in flames) f.Set(0f);
            float t = 0f, nextPuff = 0f;
            Vector3 v = Vector3.zero, p = h.transform.position;
            bool lit = false;
            Quaternion r1 = Quaternion.LookRotation(away, Vector3.up);
            while (h != null && t < DepartWait + DepartLift + DepartBurn)
            {
                float dt = Time.deltaTime;
                t += dt;
                if (t < DepartWait) h.transform.position = stT.TransformPoint(top);
                else if (t < DepartWait + DepartLift)
                {
                    // 천천히 떠오름 (자세 제어 분사)
                    float k = Mathf.SmoothStep(0f, 1f, (t - DepartWait) / DepartLift);
                    p = stT.TransformPoint(top) + Vector3.up * DepartRise * k;
                    h.transform.SetPositionAndRotation(p, Quaternion.Slerp(r0, r1, k * 0.6f));
                    if (t >= nextPuff)
                    {
                        nextPuff = t + 0.45f;
                        foreach (Vector3 rp in h.RcsPoints) ShipFlame.Puff(h.transform.TransformPoint(rp), -h.transform.up, 1.2f);
                    }
                }
                else
                {
                    // 점화 → 빠르게 떠남
                    if (!lit) { lit = true; Sfx.Play("hero.launch", 0.7f, 1.1f); h.Thrust(2f); }
                    float b = t - DepartWait - DepartLift;
                    h.transform.rotation = Quaternion.Slerp(h.transform.rotation, r1, 1f - Mathf.Exp(-dt * 3f));
                    v += h.transform.forward * DepartAcc * dt * Mathf.Clamp01(b * 2f);
                    p += v * dt;
                    h.transform.position = p;
                    foreach (ShipFlame f in flames) f.Set(Mathf.Clamp01(b * 1.5f) * (0.9f + 0.1f * Mathf.Sin(t * 30f)));
                }
                yield return null;
            }
            if (h != null) Destroy(h.gameObject);
        }

        // 캐터펄트 레일 (배 기준 가로 · 윗면 높이)
        private const float RailX = 3.3f, RailY = -18.6f;

        // v084 HERO01 추진기 자리 (기체 기준 · w = 불꽃 반지름): 가운데 · 링 뒤 좌우 / 링 자세 제어 분사구 4
        private readonly List<ShipFlame> heroFlames = new List<ShipFlame>();
        private void HeroFlames(float k) { foreach (ShipFlame f in heroFlames) f.Set(k); }

        private void Say(string who, string line)
        {
            if (!Subtitles) return;   // v086 자막 끔
            sayWho = who; sayLine = line; sayAt = Time.unscaledTime;
        }

        private static float Damp(float rate) => 1f - Mathf.Exp(-Mathf.Min(Time.unscaledDeltaTime, 0.05f) * rate);

        // 한 컷: 검정에서 걷히고, 끝날 때 다시 검정 (건너뛰면 바로 끝) · 클릭 = 다음 컷 · tick(0~1, 컷 안 초)
        private IEnumerator Shot(float len, System.Action<float, float> tick, float cutOut = CutOut, float cutIn = CutIn)   // v088 cutIn = 처음 검정에서 걷히는 시간
        {
            float t = 0f, outT = -1f;
            nextCut = false;
            tick(0f, 0f);
            while (t < len && !skip)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (nextCut && outT < 0f) outT = 0f;
                if (outT >= 0f)
                {
                    outT += dt;
                    fade = Mathf.Max(fade, Mathf.Clamp01(outT / cutOut));
                    if (outT >= cutOut) break;
                }
                else
                {
                    t += dt;
                    tick(Mathf.Clamp01(t / len), t);
                    fade = t < cutIn ? 1f - t / cutIn : t > len - cutOut ? (t - (len - cutOut)) / cutOut : 0f;
                }
                yield return null;
            }
            nextCut = false;
            fade = 1f;
        }

        private IEnumerator Fade(float a, float b, float len)
        {
            float t = 0f;
            while (t < len)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                fade = Mathf.Lerp(a, b, Mathf.Clamp01(t / len));
                yield return null;
            }
            fade = b;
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

        // 화면 덮개: 위아래 검은 띠 · 아래 띠에 교신 자막 · 검정 페이드 · 건너뛰기 안내
        private GUIStyle hint, sub;
        void OnGUI()
        {
            if (!running && fade <= 0.001f) return;
            GUI.depth = -100;   // HUD 위
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            float bar = Mathf.Round(Screen.height * 0.11f);
            if (camOn)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, bar), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
            }
            if (fade > 0.001f)
            {
                GUI.color = new Color(0f, 0f, 0f, fade);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            }
            GUI.color = old;
            if (!running) return;
            float k = Screen.height / 1080f;
            if (hint == null) hint = new GUIStyle(GUI.skin.label) { font = UIFont.Regular, alignment = TextAnchor.MiddleRight };
            if (sub == null) sub = new GUIStyle(GUI.skin.label) { font = UIFont.Regular, alignment = TextAnchor.MiddleCenter, richText = true, wordWrap = true };
            hint.fontSize = UIFont.Px(14f * k);
            hint.normal.textColor = new Color(0.6f, 0.62f, 0.66f, 0.8f);
            GUI.Label(new Rect(0f, Screen.height * 0.92f, Screen.width - 24f, Screen.height * 0.06f), "Esc · 스페이스 = 건너뛰기 · 클릭 = 다음 컷", hint);
            if (camOn && !string.IsNullOrEmpty(sayLine))
            {
                float a = Mathf.Clamp01((Time.unscaledTime - sayAt) / 0.35f) * (1f - fade);
                sub.fontSize = UIFont.Px(22f * k);
                sub.normal.textColor = new Color(0.93f, 0.93f, 0.9f, a);
                string who = "<color=#C6E7A7>" + sayWho + "</color>   ";
                GUI.Label(new Rect(Screen.width * 0.12f, Screen.height - bar, Screen.width * 0.76f, bar * 0.7f), who + sayLine, sub);
            }
        }

        void Update()
        {
            if (running && (GB.Pressed(UnityEngine.InputSystem.Key.Escape) || GB.Pressed(UnityEngine.InputSystem.Key.Space))) skip = true;
            if (running && camOn && (GB.LMBDown || GB.RMBDown)) nextCut = true;
        }
    }

    // v088 캐터펄트 레일 등 (출격 연출 ①②): 두 레일 위 작은 등이 뒤에서 앞으로 차례로 켜지고 (k 0~1) · 켜진 뒤엔 밝은 띠가 앞으로 흐름
    public class RailLights : MonoBehaviour
    {
        public const int Count = 22;
        public const float X = 3.3f, Y = -18.5f;
        private static readonly Color On = new Color(0.55f, 0.85f, 1f), Dim = new Color(0.12f, 0.2f, 0.26f);
        private readonly List<Renderer> lamps = new List<Renderer>();
        private Material onMat, dimMat;

        public static RailLights Create(Transform ship, float z0, float z1)
        {
            var go = new GameObject("RailLights");
            go.transform.SetParent(ship, false);
            var rl = go.AddComponent<RailLights>();
            rl.onMat = ShipFlame.Mat(On * 1.6f);
            rl.dimMat = ShipFlame.Mat(Dim);
            for (int i = 0; i < Count; i++)
            {
                float z = Mathf.Lerp(z0, z1, i / (float)(Count - 1));
                for (int side = -1; side <= 1; side += 2)
                {
                    var c = GB.Prim(PrimitiveType.Cube, "Lamp", go.transform, new Vector3(side * X, Y, z), new Vector3(0.7f, 0.12f, 1.6f), rl.dimMat, default, false);
                    var r = c.GetComponent<Renderer>();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.enabled = false;
                    rl.lamps.Add(r);
                }
            }
            return rl;
        }

        // k = 켜진 비율 (뒤 → 앞) · clock = 흐르는 띠 시계
        public void Light(float k, float clock)
        {
            int lit = Mathf.FloorToInt(k * Count + 0.001f);
            float band = Mathf.Repeat(clock * 1.6f, 1f) * Count;   // 앞으로 흐르는 밝은 띠
            for (int i = 0; i < lamps.Count; i++)
            {
                int n = i / 2;
                bool on = n < lit;
                lamps[i].enabled = on;
                if (!on) continue;
                bool hot = n == lit - 1 || Mathf.Abs(n - band) < 2.2f || k >= 1f && Mathf.Abs(n - band) < 3f;
                lamps[i].sharedMaterial = hot ? onMat : dimMat;
            }
        }
    }
}
