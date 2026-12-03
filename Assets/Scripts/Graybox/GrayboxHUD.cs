using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProjectN
{
    // 그레이박스 HUD (IMGUI)
    //  1인칭 = 전투: 무기별 조준점(연두, 표적이 사거리 안이면 주황, 퍼짐만큼 벌어짐)·명중 표시, 위협 괄호, 왼쪽 아래 코어·궤도만,
    //         정거장이 맞으면 화면 테두리가 붉게
    //  두 시점 공통 (v024): 왼쪽 위 레이더 · 오른쪽 위 정거장 실루엣 · 왼쪽 아래 상태창 위에 버틴 시간·접근 수·픽셀화
    //  전술 뷰 = 운영: 실루엣을 끌어 돌리고 눌러 선택, 오른쪽 선택 창(실루엣 아래, 건설·업그레이드 갈래·전원·해체),
    //         왼쪽 아래 코어·동력·궤도·He-3, 플레이어·선택 괄호, 수리 안내
    //  Esc = 일시정지 메뉴 (Project_D 색 #3A3A3A · #C6E7A7 · #EDEDE6): 도움말 · 요격 모듈 트리 · 방어 모듈 트리 · 계속 · 다시 시작
    //  모듈 이름·체력 바는 월드에 띄우지 않음 → 다친 정도는 모듈 색과 연출로 (StationSection)
    public partial class GrayboxHUD : MonoBehaviour   // v043 1인칭 바이저는 GrayboxHUD.Visor.cs
    {
        public static bool PointerOverUi { get; private set; }   // 창·도식 위 → 월드 클릭 막음
        public static bool Paused { get; private set; }          // Esc 메뉴 (시간 멈춤)
        public static bool TestOpen { get; private set; }        // v025 시험 창 (F1): 열려 있으면 1인칭에서도 커서가 풀림
        private bool testNear = true;
        private Rect testRect;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { PointerOverUi = false; Paused = false; }

        private Camera cam;
        private PixelRender pixel;
        private OrbitCamera orbit;
        private TetherPlayer player;
        private Station station;
        private DebrisSpawner spawner;
        private Companion companion;

        private float startTime, deadTime = -1f;
        private int menuTab;              // 0 도움말 · 1 요격 모듈 · 2 방어 모듈 · 3 설정 (v044)
        private string hoverA, hoverB;    // 선택 창: 마우스를 올린 버튼 설명
        private ModuleSlot hoverSlot;      // 모듈 목록에서 마우스를 올린 자리 (화면에서 짚어 줌)
        private string toast;              // 잠깐 뜨는 알림 (시험용 F2 등)
        private float toastTime = -99f;
        private GUIStyle label, small, tiny, title, big, center, wrap;
        private static Texture2D disc;
        private float uL, uS, uT, uB, uC;   // 배치 단위 (예전 글씨 크기)
        private int uF;                     // 모든 글씨 크기 (v016 통일)
        private StationWire wire;           // 오른쪽 위 정거장 실루엣 (v024 두 시점 모두)
        private bool wireDrag;
        private float wireMoved;

        private static readonly Color Threat = new Color(1f, 0.32f, 0.25f);
        private static readonly Color ChunkCol = new Color(1f, 0.6f, 0.15f);
        private static readonly Color EnemyCol = new Color(1f, 0.4f, 0.8f);     // 적 (분홍)
        private static readonly Color WeakCol = new Color(1f, 0.9f, 0.3f);      // 약점 명중
        private static readonly Color Good = new Color(0.4f, 1f, 0.55f);
        private static readonly Color SelectCol = new Color(0.45f, 0.9f, 1f);
        private static readonly Color SelectBoxCol = new Color(198f / 255f, 231f / 255f, 167f / 255f);   // v028 #C6E7A7 전술 뷰 선택 네모 (3D 선택 테두리와 같은 색)
        private static readonly Color OffCol = new Color(0.40f, 0.47f, 0.60f);
        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color UpCol = new Color(1f, 0.7f, 0.35f);
        // Project_D 메뉴 색
        private static readonly Color MenuBg = new Color32(0x3A, 0x3A, 0x3A, 0xF0);
        private static readonly Color Accent = new Color32(0xC6, 0xE7, 0xA7, 0xFF);
        private static readonly Color MenuText = new Color32(0xED, 0xED, 0xE6, 0xFF);
        private static readonly Color BtnBg = new Color(0.17f, 0.17f, 0.17f, 0.94f);
        private static readonly Color OnBg = new Color(0.20f, 0.24f, 0.19f, 0.96f);   // 고른 버튼 바탕 (살짝 초록 기운만)

        // v040: GUILayout·GUI.Window를 안 쓰므로 레이아웃 단계를 건너뜀 → OnGUI가 프레임마다 한 번 덜 돎 (그리기·문자열 만들기 절반 가까이)
        void Awake() { useGUILayout = false; }

        public void Init(Camera c, PixelRender p, OrbitCamera o, TetherPlayer pl, Station st, DebrisSpawner sp, Companion comp)
        {
            cam = c; pixel = p; orbit = o; player = pl; station = st; spawner = sp; companion = comp;
            startTime = Time.time;
            wire = new GameObject("StationWire").AddComponent<StationWire>();
            wire.Init(st);
            TechIcons.Ensure();   // v019: 테크 트리 상자에 실제 장치 모습
        }

        private float Survived => (deadTime >= 0f ? deadTime : Time.time) - startTime;

        void Update()
        {
            if (wire != null) wire.Show(orbit != null && !Paused && station != null);   // v024: 1인칭에서도 (오른쪽 위)
            // 시험용: F2 = He-3 +500
            if (!Paused && station != null && !station.Dead && GB.Pressed(Key.F2))
            {
                station.AddHe3(500f);
                Toast("시험: He-3 +500");
            }
            // 시험 창: F1 (유닛·데브리 골라 소환)
            if (!Paused && GB.Pressed(Key.F1))
            {
                TestOpen = !TestOpen;
                if (TestOpen) OrbitCamera.SetLock(false);
                else if (orbit != null && orbit.FirstPerson) OrbitCamera.SetLock(true);
            }
            // 시험용: F3 = 다음 이벤트를 5초 뒤로, F4 = 적 하나씩 차례로 (EN01×3 → EN02 → … → EN05)
            if (!Paused && station != null && !station.Dead && spawner != null)
            {
                if (GB.Pressed(Key.F3)) { spawner.TestNextEvent(); Toast("시험: 5초 뒤 " + spawner.EventLabel); }
                if (GB.Pressed(Key.F4)) Toast("시험: " + spawner.TestSpawn() + " 출현");
            }
            if (GB.Pressed(Key.Escape))
            {
                if (Paused) SetPaused(false);
                else if (orbit != null && !orbit.FirstPerson && player != null && player.Selected != null) player.Selected = null;
                else SetPaused(true);
            }
            if (station != null && station.Dead)
            {
                if (deadTime < 0f) deadTime = Time.time;
                if (!Paused && (GB.Pressed(Key.Enter) || GB.Pressed(Key.NumpadEnter))) Restart();
            }
        }

        private void Toast(string s)
        {
            toast = s;
            toastTime = Time.unscaledTime;
        }

        void OnDestroy()
        {
            if (!Paused) return;
            Paused = false;
            Time.timeScale = 1f;
        }

        private void SetPaused(bool on)
        {
            Paused = on;
            Time.timeScale = on ? 0f : 1f;
            if (on) OrbitCamera.SetLock(false);
            else if (orbit != null && orbit.FirstPerson) OrbitCamera.SetLock(true);
        }

        private static void Restart()
        {
            Paused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void OnGUI()
        {
            if (Event.current.type == EventType.Repaint && pixel != null && pixel.Output != null)
            {
                // 배경(고운 해상도) 먼저, 그 위에 정거장 화면(투명 바탕)을 겹침
                Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
                Texture bd = pixel.BackdropOutput;
                if (bd != null) GUI.DrawTexture(full, bd, ScaleMode.StretchToFill, false);
                GUI.DrawTexture(full, pixel.Output, ScaleMode.StretchToFill, bd != null);
            }
            if (cam == null || player == null || station == null) { PointerOverUi = false; return; }
            EnsureStyles();
            float k = Screen.height / 1080f;
            // v016: 글씨 크기 통일 — 모든 글씨를 한 크기(uF, 도트 글꼴이라 12의 배수)로. 칸·줄 배치는 예전 크기 단위(uL·uS·uB…)를 그대로 써서 유지
            uL = UIFont.Px(20 * k); uS = UIFont.Px(14 * k); uT = UIFont.Px(10 * k); uB = UIFont.Px(34 * k); uC = UIFont.Px(22 * k);
            uF = UIFont.Px(14 * k);
            label.fontSize = small.fontSize = wrap.fontSize = tiny.fontSize = title.fontSize = big.fontSize = center.fontSize = uF;

            DrawReentry(k);   // v030 대기권 진입: 민트 화면 · 경고 / 궤도 0%면 화이트아웃
            DrawSwitchVignette();   // v044 부드러운 시점 전환 비네팅
            if (Paused) { PointerOverUi = true; DrawPause(k); return; }   // 메뉴만 (밑의 버튼이 클릭을 먼저 가져가지 않게)

            Rect panel = Rect.zero, map = Rect.zero;
            if (orbit.FirstPerson) DrawVisor(k);   // v043 헬멧 바이저 테두리 (다른 HUD 아래)
            DrawThreats(k);
            DrawElite(k);
            // v024 배치: 레이더 왼쪽 위 · 정거장 실루엣 오른쪽 위 (두 시점 모두) · 버틴 시간 등 글자는 왼쪽 아래 상태창 위
            DrawRadar(k);
            map = DrawWire(k, !orbit.FirstPerson);
            if (orbit.FirstPerson)
            {
                DrawStationHit(k);
                DrawSuitHit(k);
                DrawVisorInfo(k);   // v043 바이저에 비친 정보
                DrawCrosshair(k);
                DrawVitals(k, false);
                DrawWeapon(k);
            }
            else
            {
                DrawOverviewMarks(k);
                panel = DrawPanel(k, map.yMax + 12 * k);
                DrawVitals(k, true);
            }
            DrawInfo(k);
            DrawSubtitle(k);
            if (Time.unscaledTime - toastTime < 1.5f && toast != null)
                Text(new Rect(0f, Screen.height * 0.22f, Screen.width, uL * 1.5f), toast, label, UpCol, TextAnchor.MiddleCenter);
            if (Time.time - Enemy.LastKillTime < 1.6f)
                Text(new Rect(0f, Screen.height * 0.26f, Screen.width, uL * 1.5f), Enemy.LastKillText, label, Good, TextAnchor.MiddleCenter);
            if (Time.time - Enemy.LastPartTime < 2f)
                Text(new Rect(0f, Screen.height * 0.29f, Screen.width, uL * 1.5f), Enemy.LastPartText, label, WeakCol, TextAnchor.MiddleCenter);
            if (orbit.FpLocked)
                Text(new Rect(0f, Screen.height * 0.32f, Screen.width, uL * 1.5f), $"슈트 한계 · 생명선 회수 — {orbit.FpLockUntil - Time.time:0.0}초 뒤 1인칭 가능", label, Threat, TextAnchor.MiddleCenter);
            Text(new Rect(10 * k, Screen.height - uT * 1.5f - 6 * k, 600 * k, uT * 1.5f),
                "Project_N " + BuildInfo.Version + " · Esc: 메뉴·도움말", tiny, new Color(1f, 1f, 1f, 0.45f), TextAnchor.MiddleLeft);
            testRect = TestOpen ? DrawTest(k) : Rect.zero;
            Vector2 mg = MouseGui();
            PointerOverUi = (!orbit.FirstPerson && (panel.Contains(mg) || map.Contains(mg))) || testRect.Contains(mg);

            if (station.Dead)
            {
                string why = station.OrbitLost ? "궤도 이탈 · 해왕성 대기권 진입" : "융합로 코어 파괴";
                Fill(new Rect(0, Screen.height * 0.38f, Screen.width, 150 * k), new Color(0, 0, 0, 0.6f));
                Text(new Rect(0, Screen.height * 0.38f, Screen.width, 150 * k),
                    $"{why}\n<size={uF}>버틴 시간 {Clock(Survived)} · 부순 데브리 {player.Kills} · Enter: 다시 시작</size>", big, Threat, TextAnchor.MiddleCenter);
            }
            DrawSwitchCover(k);   // v044 즉시 시점 전환 가림막 (맨 위)
        }

        // v030 궤도 30% 밑: 화면이 옅은 민트로 물들고 0%에 가까울수록 진해짐 + 깜빡이는 경고. 0%: 1.2초 동안 하얗게 → 잠시 그대로 → 조금 걷힘 (결과 글씨는 그 위)
        private void DrawReentry(float k)
        {
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            if (station.OrbitLostTime >= 0f)
            {
                float t = Time.time - station.OrbitLostTime;
                float a = t < 1.2f ? t / 1.2f : t < 3.5f ? 1f : Mathf.Lerp(1f, 0.75f, (t - 3.5f) / 2f);
                Fill(full, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                return;
            }
            float r = station.Reentry;
            if (r <= 0f || station.Dead) return;
            Fill(full, new Color(0.55f, 1f, 0.85f, Mathf.Lerp(0.06f, 0.5f, r)));
            if (Paused) return;
            Color wc = Mathf.Repeat(Time.time, 0.8f) < 0.5f ? Threat : Color.white;
            Text(new Rect(0f, Screen.height * 0.2f, Screen.width, uL * 1.5f), $"경고 · 궤도 붕괴 — 해왕성 대기 진입 (궤도 {station.Orbit:0}%) · 추진기를 복구하세요", label, wc, TextAnchor.MiddleCenter);
        }

        private static Vector2 MouseGui()
        {
            if (Mouse.current == null) return new Vector2(-1f, -1f);
            Vector2 mp = Mouse.current.position.ReadValue();
            return new Vector2(mp.x, Screen.height - mp.y);
        }

        // ── 위협 표시 (화면 안: 꼭짓점 괄호, 화면 밖: 가장자리 표시 + 거리) ──
        private void DrawThreats(float k)
        {
            Vector3 stPos = station.transform.position;
            float t = Mathf.Max(1f, 2f * k);
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat) continue;   // 멀어지는 데브리는 표시 안 함
                if (d is EnemyShot shot && !shot.Rocket) continue;   // 소총탄(PR01)은 너무 빠르고 많음
                Vector3 p = d.transform.position;
                bool enemy = d.Kind == TargetKind.Enemy;
                Color c = enemy ? EnemyCol : d.Kind == TargetKind.Projectile ? Threat : d.IsChunk ? ChunkCol : Threat;
                float big2 = enemy ? 1.3f + d.Size * 0.1f : d.IsChunk ? 1.5f : 1f;
                float dist = Vector3.Distance(p, player.transform.position);
                Vector3 vp = cam.WorldToViewportPoint(p);
                bool behind = vp.z < 0f;
                if (!behind && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f)
                {
                    float s = Mathf.Clamp(500f / Mathf.Max(1f, dist), 10f, 40f) * k * big2;
                    Vector2 sp = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                    Corners(new Rect(sp.x - s * 0.5f, sp.y - s * 0.5f, s, s), c, t, Mathf.Max(3f, s * 0.3f));
                    if (enemy && d is Enemy e)
                    {
                        string st = e.Status;
                        Text(new Rect(sp.x - 90 * k, sp.y + s * 0.5f + 2 * k, 180 * k, uS * 1.4f), string.IsNullOrEmpty(st) ? e.Def.Name : $"{e.Def.Name} · {st}", small, c, TextAnchor.UpperCenter);
                        if (d.Hp01 < 0.999f) Fill(new Rect(sp.x - s * 0.5f, sp.y - s * 0.5f - 5 * k, s * d.Hp01, Mathf.Max(2f, 3f * k)), c);
                    }
                }
                else EdgeMark(vp, behind, c, enemy ? $"{((Enemy)d).Def.Code} {dist:0}" : $"{dist:0}", k, enemy ? 14f : d.IsChunk ? 16f : 11f);
            }

            if (spawner != null && spawner.StormWarning)
            {
                Vector3 sp = stPos + spawner.StormDir * spawner.spawnRadius;
                Vector3 vp = cam.WorldToViewportPoint(sp);
                Color ec = spawner.EventIsEnemy ? EnemyCol : ChunkCol;
                EdgeMark(vp, vp.z < 0f, ec, spawner.EventIsEnemy ? "적" : "폭풍", k, 22f);
                float left = spawner.StormAt - Time.time;
                if (Mathf.Repeat(Time.time, 0.6f) < 0.4f)
                    Text(new Rect(0, Screen.height * 0.16f, Screen.width, 50 * k), $"{spawner.EventLabel} 접근 · {left:0.0}초", big, ec, TextAnchor.MiddleCenter);
            }
        }

        private void EdgeMark(Vector3 vp, bool behind, Color c, string text, float k, float size)
        {
            Vector2 v = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (behind) v = -v;
            if (v.sqrMagnitude < 1e-6f) v = Vector2.down;
            v.Normalize();
            float m = 0.46f / Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y));
            Vector2 sp = new Vector2((0.5f + v.x * m) * Screen.width, (1f - (0.5f + v.y * m)) * Screen.height);
            float s = size * k;
            Fill(new Rect(sp.x - s * 0.5f, sp.y - s * 0.5f, s, s), c);
            Text(new Rect(sp.x - 60 * k, sp.y + s * 0.5f, 120 * k, uS * 1.4f), text, small, c, TextAnchor.UpperCenter);
        }

        // ── 1인칭: 조준점 + 명중 표시 (부수면 빨강, 아군 모듈이면 주황, 약점 노랑) ──
        // ── 1인칭 조준점 (v024): 무기마다 모양, 연두(UI 색) · 조준선에 걸린 표적이 사거리 안이면 주황.
        //    벌어짐 = 지금 탄 퍼짐(원뿔 반각)을 화면 크기로 (실제 탄과 같은 값) ──
        private static readonly Color AimOrange = ChunkCol;

        private float SpreadPx(float deg) => Mathf.Tan(deg * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Screen.height * 0.5f;

        // 점선 (두께 t 네모를 간격 gap으로)
        private static void DotLine(Vector2 a, Vector2 b, Color c, float t, float gap)
        {
            float len = Vector2.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / Mathf.Max(1f, gap)));
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)n);
                Fill(new Rect(Mathf.Round(p.x - t * 0.5f), Mathf.Round(p.y - t * 0.5f), t, t), c);
            }
        }

        private static void Poly(float cx, float cy, float r, int sides, float phase, Color c, float t, float gap)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = phase + i * Mathf.PI * 2f / sides, a1 = phase + (i + 1) * Mathf.PI * 2f / sides;
                DotLine(new Vector2(cx + Mathf.Cos(a0) * r, cy + Mathf.Sin(a0) * r), new Vector2(cx + Mathf.Cos(a1) * r, cy + Mathf.Sin(a1) * r), c, t, gap);
            }
        }

        private void DrawCrosshair(float k)
        {
            WeaponDef w = player.Weapon;
            float cx = Mathf.Round(Screen.width * 0.5f), cy = Mathf.Round(Screen.height * 0.5f);
            bool inRange = player.AimDebris != null && player.AimDist <= w.Range;
            Color c = inRange ? AimOrange : new Color(Accent.r, Accent.g, Accent.b, 0.95f);
            float t = Mathf.Max(1f, Mathf.Round(2f * k));
            float sp = SpreadPx(player.SpreadNow);
            float o = 10 * k;   // 맞힘 표시 자리
            switch (w.Reticle)
            {
                case Reticle.Cross:   // 십자 4선: 퍼짐만큼 벌어짐
                {
                    float g = Mathf.Round(4f * k + sp), l = Mathf.Round(9f * k);
                    Fill(new Rect(cx - g - l, cy - t * 0.5f, l, t), c);
                    Fill(new Rect(cx + g, cy - t * 0.5f, l, t), c);
                    Fill(new Rect(cx - t * 0.5f, cy - g - l, t, l), c);
                    Fill(new Rect(cx - t * 0.5f, cy + g, t, l), c);
                    Fill(new Rect(cx - t * 0.5f, cy - t * 0.5f, t, t), c);   // v044 벌어져도 움직이지 않는 가운데 점 (시각 기준점)
                    o = g + l * 0.5f;
                    break;
                }
                case Reticle.Circle:   // 산탄이 퍼지는 실제 범위 (원) + 가운데 점
                {
                    float r = Mathf.Max(8f * k, sp);
                    Poly(cx, cy, r, 40, 0f, c, t, t * 2.5f);
                    Fill(new Rect(cx - t, cy - t, t * 2f, t * 2f), c);
                    o = r * 0.72f;
                    break;
                }
                case Reticle.Bracket:   // 차지할수록 바깥 괄호가 가운데 점으로 모임
                {
                    float ch = player.Charge01;
                    float d = Mathf.Round(Mathf.Lerp(40f * k, 6f * k, ch)), len = Mathf.Round(7f * k);
                    Color bc = ch > 0f ? c : new Color(c.r, c.g, c.b, c.a * 0.55f);
                    Corners(new Rect(cx - d, cy - d, d * 2f, d * 2f), bc, t, len);
                    Fill(new Rect(cx - t, cy - t, t * 2f, t * 2f), c);
                    o = d;
                    break;
                }
                case Reticle.Hex:   // 고정 육각 + 점. 사거리 안 아군 모듈을 겨누면 수리 표시가 켜짐
                {
                    float r = Mathf.Round(12f * k);
                    Poly(cx, cy, r, 6, Mathf.PI / 6f, c, t, t * 1.5f);
                    Fill(new Rect(cx - t * 0.5f, cy - t * 0.5f, t, t), c);
                    StationSection sec = player.AimSection;
                    if (sec != null && player.AimDist <= w.Range && sec.State != SectionState.Lost)
                    {
                        bool need = sec.Damaged;
                        Color rc = need ? Good : new Color(Good.r, Good.g, Good.b, 0.45f);
                        float s = Mathf.Round(12f * k), bx = cx + r + 8f * k, by = cy - s * 0.5f;
                        Frame(new Rect(bx, by, s, s), rc, t);
                        Fill(new Rect(bx + s * 0.5f - t * 0.5f, by + 3f * k, t, s - 6f * k), rc);
                        Fill(new Rect(bx + 3f * k, by + s * 0.5f - t * 0.5f, s - 6f * k, t), rc);
                        Text(new Rect(bx + s + 4f * k, by - 2f * k, 200f * k, s + 4f * k), need ? $"수리 {sec.Hp01 * 100f:0}%" : "수리 필요 없음", small, rc, TextAnchor.MiddleLeft);
                    }
                    o = r;
                    break;
                }
                default:   // 점: 표식을 붙일 수 있는 대상(사거리 안)을 괄호로 강조
                {
                    float d = Mathf.Max(2f, Mathf.Round(3f * k));
                    Fill(new Rect(cx - d * 0.5f, cy - d * 0.5f, d, d), c);
                    Debris tg = player.AimDebris;
                    if (inRange && tg != null)
                    {
                        Vector3 vp = cam.WorldToViewportPoint(tg.transform.position);
                        if (vp.z > 0f)
                        {
                            float rr = Mathf.Clamp(SpreadPx(Mathf.Atan2(Mathf.Max(0.5f, tg.Size) * 0.7f, vp.z) * Mathf.Rad2Deg), 10f * k, 160f * k);
                            Vector2 sp2 = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
                            Corners(new Rect(sp2.x - rr, sp2.y - rr, rr * 2f, rr * 2f), AimOrange, t, Mathf.Round(8f * k));
                            Text(new Rect(sp2.x - 150 * k, sp2.y + rr + 2 * k, 300 * k, uS * 1.4f), w.MarkBonus > 0f ? $"표식 +{w.MarkBonus * 100f:0}%" : "", small, AimOrange, TextAnchor.UpperCenter);
                        }
                    }
                    o = 8f * k;
                    break;
                }
            }

            if (Time.time - player.LastHitTime > 0.15f) return;
            bool friendly = Time.time - player.LastFriendlyHitTime < 0.15f;
            bool weak = !friendly && Time.time - player.LastWeakHitTime < 0.15f;
            Color hc = friendly ? ChunkCol : Time.time - player.LastKillTime < 0.15f ? Threat : weak ? WeakCol : Color.white;
            float q = Mathf.Max(2f, 3f * k);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Fill(new Rect(cx + sx * o - q * 0.5f, cy + sy * o - q * 0.5f, q, q), hc);
                    Fill(new Rect(cx + sx * (o + q) - q * 0.5f, cy + sy * (o + q) - q * 0.5f, q, q), hc);
                }
            float ly = cy + o + q * 2f + 6 * k;
            if (friendly) Text(new Rect(cx - 150 * k, ly, 300 * k, uS * 1.5f), "아군 모듈 피격", small, ChunkCol, TextAnchor.UpperCenter);
            else if (weak) Text(new Rect(cx - 150 * k, ly, 300 * k, uS * 1.5f), "약점", small, WeakCol, TextAnchor.UpperCenter);
        }

        // ── 1인칭: 정거장이 맞으면 화면 테두리가 잠깐 붉게 ──
        private void DrawStationHit(float k)
        {
            float last = -99f;
            foreach (StationSection m in station.Sections) if (m != null) last = Mathf.Max(last, m.LastHitTime);
            float a = 1f - (Time.time - last) / 0.35f;
            if (a <= 0f) return;
            Frame(new Rect(0f, 0f, Screen.width, Screen.height), new Color(1f, 0.25f, 0.2f, 0.45f * a), Mathf.Max(3f, 8f * k));
        }

        // ── 레이더 (위에서 봄, 위쪽 = 보는 방향, 가운데 = 나, 120m) — v024 왼쪽 위, 전술 뷰에서도 ──
        //  빨강 데브리 · 주황 트리톤 덩어리 (범위 밖은 가장자리에 작게) · 네모 = 모듈 (초록 정상 · 노랑~빨강 다침 · 깜빡 잔해 · 회청 꺼짐)
        private void DrawRadar(float k)
        {
            const float R = 120f;
            float size = Mathf.Round(230 * k), rad = size * 0.5f, t = Mathf.Max(1f, 2f * k);
            Rect r = new Rect((16f + 30f * VisorInset) * k, (14f + 22f * VisorInset) * k, size, size);   // v043 1인칭은 바이저 안쪽으로
            float cx = r.center.x, cy = r.center.y;
            Disc(r, new Color(Accent.r, Accent.g, Accent.b, 0.55f));
            Disc(new Rect(r.x + t, r.y + t, size - t * 2f, size - t * 2f), new Color(0.04f, 0.06f, 0.05f, 0.75f));
            Color grid = new Color(1f, 1f, 1f, 0.12f);
            Fill(new Rect(r.x + t, cy - 0.5f, size - t * 2f, 1f), grid);
            Fill(new Rect(cx - 0.5f, r.y + t, 1f, size - t * 2f), grid);
            Text(new Rect(r.x, r.yMax + 2 * k, size, uS * 1.5f), $"레이더 {R:0}m", small, Dim, TextAnchor.UpperCenter);

            Vector3 pp = player.transform.position;
            Vector3 f = cam.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) { f = cam.transform.up; f.y = 0f; }
            f.Normalize();
            Vector3 rt = new Vector3(f.z, 0f, -f.x);
            float inner = rad - t * 3f;

            foreach (StationSection m in station.Sections)
            {
                if (m == null || m.State == SectionState.Lost) continue;
                RadarPos(m.Center - pp, f, rt, R, inner, cx, cy, out Vector2 p);
                float s = Mathf.Max(3f, (m.IsCore ? 8f : 5f) * k);
                Fill(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), ModuleColor(m));
            }
            Vector3 stPos = station.transform.position;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat) continue;
                if (d is EnemyShot shot && !shot.Rocket) continue;
                bool enemy = d.Kind == TargetKind.Enemy;
                bool inside = RadarPos(d.transform.position - pp, f, rt, R, inner, cx, cy, out Vector2 p);
                float s = Mathf.Max(2f, (enemy ? 7f : d.IsChunk ? 6f : 4f) * k * (inside ? 1f : 0.6f));
                Fill(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), enemy ? EnemyCol : d.IsChunk ? ChunkCol : Threat);
            }
            float ps = Mathf.Max(2f, 4f * k);
            Fill(new Rect(cx - ps * 0.5f, cy - ps * 0.5f, ps, ps), Color.white);
            Fill(new Rect(cx - t * 0.5f, cy - ps * 2.5f, t, ps * 1.8f), Color.white);   // 보는 방향
        }

        private static bool RadarPos(Vector3 v, Vector3 f, Vector3 rt, float range, float rad, float cx, float cy, out Vector2 p)
        {
            float x = Vector3.Dot(v, rt) / range, z = Vector3.Dot(v, f) / range;
            float m = Mathf.Sqrt(x * x + z * z);
            bool inside = m <= 1f;
            if (!inside) { x /= m; z /= m; }
            p = new Vector2(cx + x * rad, cy - z * rad);
            return inside;
        }

        private Color ModuleColor(StationSection m)
        {
            if (Time.time - m.LastHitTime < 0.15f) return Color.white;
            if (m.State == SectionState.Wrecked) return Mathf.Repeat(Time.time, 0.5f) < 0.3f ? Threat : new Color(0.35f, 0.08f, 0.06f);
            if (!m.Operational) return OffCol;
            return m.Hp01 > 0.95f ? Good : StationSection.DamageColor(m.Hp01);
        }

        // ── 전술 뷰: 모듈 목록 (왼쪽 위). 줄마다 상태 색 · 자리 · 이름 · 내구도 막대 · 상태. 줄을 누르면 그 자리 선택,
        //    마우스를 올리면 그 모듈을 화면에서 괄호로 짚어 줌. 추진기 4개는 한 줄에 작은 칸 4개 ──
        private static readonly string[] MapOrder = { "Core", "Tether", "Thruster", "Top", "North", "East", "South", "West" };

        private static string SlotLabel(ModuleSlot s)
        {
            switch (s.name)
            {
                case "Core": return "가운데";
                case "Tether": return "아래";
                case "Top": return "위";
                case "North": return "북";
                case "East": return "동";
                case "South": return "남";
                case "West": return "서";
            }
            return s.name.StartsWith("Thruster") ? "아래" : s.name;
        }

        private Rect DrawStationMap(float k)
        {
            float u = uL, su = uS;
            float rh = u * 1.35f, pad = u * 0.4f, dot = Mathf.Max(6f, u * 0.5f);
            float dirW = u * 2.6f, nameW = u * 9.5f, barW = u * 4f, valW = u * 5.5f;
            float w = pad * 2f + dot + u * 0.4f + dirW + nameW + barW + u * 0.4f + valW;
            var rows = new List<ModuleSlot>();
            var thrusters = new List<ModuleSlot>();
            foreach (string key in MapOrder)
                foreach (ModuleSlot s in station.Slots)
                {
                    if (key == "Thruster") { if (s.name.StartsWith("Thruster") && !thrusters.Contains(s)) thrusters.Add(s); continue; }
                    if (s.name == key) rows.Add(s);
                    if (key == "Tether" && s.name == key) rows.Add(null);   // 테더 다음 줄 = 추진기
                }
            float titleH = su * 1.7f;
            Rect box = new Rect(16 * k, 14 * k, w, pad * 2f + titleH + rows.Count * rh);
            Fill(box, new Color(0f, 0f, 0f, 0.45f));
            Text(new Rect(box.x + pad, box.y + pad * 0.5f, w, titleH), "모듈 (누르면 선택)", small, Dim, TextAnchor.MiddleLeft);
            Vector2 mg = Event.current.mousePosition;
            float y = box.y + pad * 0.5f + titleH;
            hoverSlot = null;
            foreach (ModuleSlot s in rows)
            {
                Rect r = new Rect(box.x + 2f, y, w - 4f, rh);
                float x = box.x + pad;
                if (s == null)
                {
                    // 추진기 4개: 칸마다 상태 색, 칸을 누르면 그 추진기
                    Text(new Rect(x + dot + u * 0.4f, y, dirW, rh), "아래", label, Dim, TextAnchor.MiddleLeft);
                    Text(new Rect(x + dot + u * 0.4f + dirW, y, nameW, rh), "궤도 추진기 ×" + thrusters.Count, label, MenuText, TextAnchor.MiddleLeft);
                    float cx = x + dot + u * 0.4f + dirW + nameW, cw = (barW + valW) / Mathf.Max(1, thrusters.Count) - u * 0.25f;
                    foreach (ModuleSlot t in thrusters)
                    {
                        Rect c = new Rect(cx, y + rh * 0.22f, cw, rh * 0.56f);
                        if (t.Module == null) Frame(c, OffCol, Mathf.Max(1f, 2f * k)); else Fill(c, ModuleColor(t.Module));
                        if (player.Selected == t) Frame(new Rect(c.x - 2, c.y - 2, c.width + 4, c.height + 4), SelectCol, Mathf.Max(1f, 2f * k));
                        if (c.Contains(mg)) hoverSlot = t;
                        if (GUI.Button(c, GUIContent.none, GUIStyle.none)) player.Selected = t;
                        cx += cw + u * 0.25f;
                    }
                    y += rh;
                    continue;
                }
                bool hov = r.Contains(mg);
                if (hov) hoverSlot = s;
                if (player.Selected == s) Fill(r, new Color(SelectCol.r, SelectCol.g, SelectCol.b, 0.18f));
                else if (hov) Fill(r, new Color(1f, 1f, 1f, 0.08f));
                StationSection m = s.Module;
                Rect d = new Rect(x, y + (rh - dot) * 0.5f, dot, dot);
                if (m == null) Frame(d, OffCol, Mathf.Max(1f, k)); else Fill(d, ModuleColor(m));
                x += dot + u * 0.4f;
                Text(new Rect(x, y, dirW, rh), SlotLabel(s), label, Dim, TextAnchor.MiddleLeft);
                x += dirW;
                Text(new Rect(x, y, nameW, rh), m != null ? ShortName(m) : "빈 자리", label, m != null ? MenuText : OffCol, TextAnchor.MiddleLeft);
                x += nameW;
                if (m != null)
                {
                    float bh = Mathf.Max(3f, Mathf.Round(u * 0.35f)), by = y + (rh - bh) * 0.5f;
                    Fill(new Rect(x, by, barW, bh), new Color(1f, 1f, 1f, 0.12f));
                    Fill(new Rect(x, by, barW * m.Hp01, bh), ModuleColor(m));
                    string st = m.State == SectionState.Wrecked ? "잔해" : !m.IsCore && m.ManualOff ? "꺼 둠" : !m.IsCore && !m.Powered ? "동력 부족" : $"{m.Hp01 * 100f:0}%";
                    Color sc = m.State == SectionState.Wrecked ? Threat : !m.Operational && !m.IsCore ? ChunkCol : MenuText;
                    Text(new Rect(x + barW + u * 0.4f, y, valW, rh), st, label, sc, TextAnchor.MiddleLeft);
                }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) player.Selected = s;
                y += rh;
            }
            return box;
        }

        // 목록용 짧은 이름: 요격·방어는 단계 이름, 나머지는 모듈 이름
        // ── 정거장 실루엣 (v016, StationWire) — v024 오른쪽 위, 두 시점 모두. 전술 뷰: 끌면 돌아감, 누르면 선택 (1인칭은 보기만)
        //    아래 줄: 마우스를 올린(없으면 고른) 모듈 ──
        private Rect DrawWire(float k, bool interactive)
        {
            float size = Mathf.Round(300f * k), lh = uS * 1.6f;
            Rect box = new Rect(Screen.width - size - (16f + 30f * VisorInset) * k, (14f + 22f * VisorInset) * k, size, size + lh * 2.2f);
            Fill(box, new Color(0f, 0f, 0f, 0.45f));
            Rect img = new Rect(box.x, box.y, size, size);
            if (wire != null && wire.Texture != null) GUI.DrawTexture(img, wire.Texture, ScaleMode.StretchToFill, true);
            // v041 모듈 위 종류 글자 (코·테·추·요·방·팔)
            if (wire != null && Event.current.type == EventType.Repaint)
            {
                float lw = uF * 1.6f;
                foreach (StationWire.WireLabel l in wire.Labels)
                    Text(new Rect(img.x + l.Uv.x * img.width - lw * 0.5f, img.y + (1f - l.Uv.y) * img.height - lw * 0.5f, lw, lw), l.Text, small, l.Color, TextAnchor.MiddleCenter);
            }
            Text(new Rect(img.x + 8 * k, img.y + 4 * k, size, lh), interactive ? "정거장 · 끌어서 돌리기 · 눌러서 선택" : "정거장", small, Dim, TextAnchor.MiddleLeft);

            ModuleSlot hov = null;
            if (interactive)
            {
                Event e = Event.current;
                Vector2 mp = e.mousePosition;
                bool inside = img.Contains(mp);
                hov = inside && wire != null ? wire.Pick(new Vector2((mp.x - img.x) / img.width, 1f - (mp.y - img.y) / img.height)) : null;
                hoverSlot = hov;
                if (e.type == EventType.MouseDown && e.button == 0 && inside) { wireDrag = true; wireMoved = 0f; e.Use(); }
                else if (e.type == EventType.MouseDrag && wireDrag) { if (wire != null) wire.Rotate(e.delta); wireMoved += e.delta.magnitude; e.Use(); }
                else if (e.type == EventType.MouseUp && wireDrag) { wireDrag = false; if (wireMoved < 4f && inside) player.Selected = hov; e.Use(); }
            }
            else { wireDrag = false; hoverSlot = null; }
            if (wire != null) { wire.Highlight = hov; wire.Selected = player.Selected; }

            // 아래: 이름 · 단계 · 내구도 / 색 안내 (주황 → 노랑 → 하늘 = 업그레이드, 흐릴수록 다침)
            float y = img.yMax + 2 * k;
            ModuleSlot info = hov != null ? hov : player.Selected;
            string cap = "모듈에 마우스를 올리면 상태";
            Color cc = Dim;
            if (info != null && info.Module != null)
            {
                StationSection m = info.Module;
                string st = m.State == SectionState.Wrecked ? " · 잔해" : m.ManualOff ? " · 꺼 둠" : !m.Operational ? " · 동력 부족" : "";
                cap = $"{ModuleName(m)} · {(m.Node != null ? m.Node.Tier + "단계" : "Lv" + m.Level)} · {m.Hp01 * 100f:0}%{st}";
                cc = StationWire.TypeColor(m.Type);
            }
            else if (info != null) { cap = "빈 자리 · 눌러서 건설"; cc = MenuText; }
            Text(new Rect(box.x + 8 * k, y, size - 16 * k, lh), cap, small, cc, TextAnchor.MiddleLeft);
            y += lh;
            // v041 색 안내: 모듈 종류 (어두울수록 다침 · 빨갛게 깜빡 = 잔해)
            float chip = Mathf.Max(4f, Mathf.Round(7f * k)), gx = box.x + 8 * k, gap = 5f * k;
            float total = 0f;
            foreach (ModuleType t in StationWire.LegendTypes) total += chip + 3f * k + small.CalcSize(new GUIContent(StationWire.TypeShort(t))).x + gap;
            float squeeze = total > size - 16 * k ? (size - 16 * k) / total : 1f;
            foreach (ModuleType t in StationWire.LegendTypes)
            {
                string nm = StationWire.TypeShort(t);
                float tw = small.CalcSize(new GUIContent(nm)).x;
                Fill(new Rect(gx, y + (lh - chip) * 0.5f, chip, chip), StationWire.TypeColor(t));
                Text(new Rect(gx + chip + 3f * k, y, tw + 2f, lh), nm, small, Dim, TextAnchor.MiddleLeft);
                gx += (chip + 3f * k + tw + gap) * squeeze;
            }
            return box;
        }

        private static string ShortName(StationSection m)
        {
            if (m.Node != null) return (m.Type == ModuleType.Interceptor ? "요격 · " : "방어 · ") + m.Node.Name;
            return m.DisplayName;
        }

        private static string ModuleName(StationSection m) => m.Node != null ? $"{m.Def.Name} · {m.Node.Name}" : m.DisplayName;

        // ── 전술 뷰: 플레이어·선택 표시 + 수리 안내 ──
        private void DrawOverviewMarks(float k)
        {
            float t = Mathf.Max(1f, 2f * k);
            Vector3 pv = cam.WorldToViewportPoint(player.transform.position);
            if (pv.z > 0f)
            {
                Vector2 pp = new Vector2(pv.x * Screen.width, (1f - pv.y) * Screen.height);
                float s = 14 * k;
                Corners(new Rect(pp.x - s * 0.5f, pp.y - s * 0.5f, s, s), new Color(1f, 1f, 1f, 0.7f), t, Mathf.Max(3f, s * 0.3f));
            }

            if (hoverSlot != null && hoverSlot != player.Selected && ScreenRect(hoverSlot.WorldBounds, out Rect hr))
                Corners(new Rect(hr.x - 4 * k, hr.y - 4 * k, hr.width + 8 * k, hr.height + 8 * k), new Color(1f, 1f, 1f, 0.75f), t, Mathf.Max(6f, Mathf.Min(hr.width, hr.height) * 0.2f));
            if (player.Selected != null && ScreenRect(player.Selected.WorldBounds, out Rect sr))
            {
                float pad = 6 * k;
                sr = new Rect(sr.x - pad, sr.y - pad, sr.width + pad * 2f, sr.height + pad * 2f);
                Corners(sr, SelectBoxCol, Mathf.Max(2f, 3.5f * k), Mathf.Max(8f, Mathf.Min(sr.width, sr.height) * 0.2f));   // v028 더 굵게
            }

            Vector2 gp = MouseGui();
            StationSection rt = player.RepairTarget;
            Rect tr = new Rect(gp.x + 16 * k, gp.y + 8 * k, 360 * k, uL * 1.4f);
            if (player.Repairing && rt != null) Text(tr, $"수리 중 {rt.Hp01 * 100f:0}%", label, Good, TextAnchor.UpperLeft);
            else if (player.RepairTooFar) Text(tr, $"너무 멀어요 ({player.repairRange:0}m 안으로)", label, Threat, TextAnchor.UpperLeft);
        }

        // ── 전술 뷰: 선택 창 (오른쪽). 돌려주는 Rect 위에선 월드 클릭을 막음 ──
        //  요격·방어 모듈은 테크 트리 다음 갈래를 버튼으로 (고르면 되돌릴 수 없음), 나머지는 Lv 업그레이드
        private Rect DrawPanel(float k, float top)
        {
            ModuleSlot slot = player.Selected;
            if (slot == null) return Rect.zero;
            StationSection m = slot.Module;
            float u = uL, su = uS;
            float pad = u * 0.6f, lh = u * 1.5f, sh = su * 1.6f, bh = u * 1.8f, gap = u * 0.35f;
            float w = Mathf.Max(u * 24f, su * 44f) + pad * 2f;
            ModuleType[] options = slot.Fixed ? new[] { slot.FixedType } : ModuleDefs.Buildable;
            TechNode node = m != null ? m.Node : null;
            List<TechNode> kids = node != null ? TechTree.Children(node) : null;
            int upRows = kids != null ? Mathf.Max(1, kids.Count) : 1;
            float h = m != null
                ? pad * 2f + lh * 1.2f + lh + sh * 3f + upRows * (bh + gap) + sh * 2f + gap + bh
                : pad * 2f + lh * 1.2f + sh + options.Length * (bh + gap) + sh * 2f;
            // v024: 오른쪽 위 정거장 실루엣 아래 (top)
            Rect r = new Rect(Screen.width - w - 16 * k, Mathf.Max(top, Screen.height * 0.5f - h * 0.5f), w, h);
            Fill(r, MenuBg);
            Corners(r, Accent, Mathf.Max(1f, 2f * k), u * 0.8f);
            float cx = r.x + pad, cw = r.width - pad * 2f, cy = r.y + pad;
            hoverA = hoverB = null;

            if (Btn(new Rect(r.xMax - pad - u * 1.5f, cy, u * 1.5f, u * 1.5f), "×", true, out _, TextAnchor.MiddleCenter)) { player.Selected = null; return r; }

            if (m != null)
            {
                string nm = ModuleName(m);
                Text(new Rect(cx, cy, cw, lh * 1.2f), nm, title, MenuText, TextAnchor.MiddleLeft);
                float nw = title.CalcSize(new GUIContent(nm)).x;
                Text(new Rect(cx + nw + u * 0.6f, cy, cw, lh * 1.2f), node != null ? $"{node.Tier}단계" : $"Lv{m.Level}", title, UpCol, TextAnchor.MiddleLeft);
                cy += lh * 1.2f;
                string state = StateText(m, out Color sc);
                Text(new Rect(cx, cy, cw, lh), state, label, sc, TextAnchor.MiddleLeft);
                cy += lh;
                Text(new Rect(cx, cy, cw, sh), node != null ? node.Desc : m.Def.Desc, small, Dim, TextAnchor.MiddleLeft);
                cy += sh;
                Text(new Rect(cx, cy, cw, sh), node != null ? NodeStat(node) : StatText(m.Type, m.Def, m.Level), small, MenuText, TextAnchor.MiddleLeft);
                cy += sh;
                Text(new Rect(cx, cy, cw, sh), node != null ? "업그레이드 (갈래를 고르면 되돌릴 수 없음)" : "업그레이드", small, Accent, TextAnchor.MiddleLeft);
                cy += sh;

                bool intact = m.State == SectionState.Intact;
                if (node != null)
                {
                    if (kids.Count == 0) { Btn(new Rect(cx, cy, cw, bh), "최종 단계", false, out _); cy += bh + gap; }
                    foreach (TechNode kid in kids)
                    {
                        string nm2 = node.Tier == 1 && !string.IsNullOrEmpty(kid.Branch) ? $"[{kid.Branch}] {kid.Name}" : kid.Name;
                        string txt = intact ? $"→ {nm2}   He-3 {kid.Cost}" : $"→ {nm2}   (수리 먼저)";
                        if (Btn(new Rect(cx, cy, cw, bh), txt, station.CanUpgradeTo(m, kid), out bool hov)) { station.UpgradeTo(m, kid); return r; }
                        if (hov) { hoverA = kid.Desc; hoverB = NodeStat(kid); }
                        cy += bh + gap;
                    }
                }
                else
                {
                    bool maxed = m.Level >= ModuleDefs.MaxLevel;
                    string up = maxed ? "최고 레벨" : !intact ? "업그레이드 (수리 먼저)" : $"→ Lv{m.Level + 1}   He-3 {station.UpgradeCost(m)}";
                    if (Btn(new Rect(cx, cy, cw, bh), up, station.CanUpgrade(m), out bool hov)) { station.Upgrade(m); return r; }
                    if (hov && !maxed) hoverA = "다음 Lv: " + StatText(m.Type, m.Def, m.Level + 1);
                    cy += bh + gap;
                }
                Text(new Rect(cx, cy, cw, sh), hoverA ?? "", small, UpCol, TextAnchor.MiddleLeft);
                Text(new Rect(cx, cy + sh, cw, sh), hoverB ?? "", small, MenuText, TextAnchor.MiddleLeft);
                cy += sh * 2f + gap;

                if (m.IsCore) { Text(new Rect(cx, cy, cw, bh), "코어는 끄거나 해체할 수 없음", small, Dim, TextAnchor.MiddleLeft); return r; }
                float half = (cw - gap) * 0.5f;
                if (Btn(new Rect(cx, cy, half, bh), m.ManualOff ? "전원 켜기" : "전원 끄기", true, out _, TextAnchor.MiddleCenter)) { m.ManualOff = !m.ManualOff; return r; }
                if (m.Def.Fixed) Text(new Rect(cx + half + gap, cy, half, bh), "고정 모듈", small, Dim, TextAnchor.MiddleCenter);
                else
                {
                    bool canD = station.CanDismantle(m);
                    if (Btn(new Rect(cx + half + gap, cy, half, bh), canD ? $"해체  He-3 +{station.RefundOf(m)}" : "해체 (바깥 모듈 먼저)", canD, out _, TextAnchor.MiddleCenter)) { station.Dismantle(m); return r; }
                }
                return r;
            }

            Text(new Rect(cx, cy, cw, lh * 1.2f), "빈 자리", title, MenuText, TextAnchor.MiddleLeft);
            cy += lh * 1.2f;
            Text(new Rect(cx, cy, cw, sh), "지을 모듈을 고르세요", small, Dim, TextAnchor.MiddleLeft);
            cy += sh;
            foreach (ModuleType type in options)
            {
                ModuleDef d = ModuleDefs.Get(type);
                TechNode root = TechTree.Root(type);
                int cost = Station.BuildCost(type);
                float pw = root != null ? root.Power : d.Power[0];
                string nm = root != null ? $"{d.Name} ({root.Name})" : d.Name;
                if (Btn(new Rect(cx, cy, cw, bh), $"{nm}   He-3 {cost} · 동력 {pw:0}", !station.Dead && station.He3 >= cost, out bool hov)) { station.BuildModule(slot, type); return r; }
                if (hov) { hoverA = d.Desc; hoverB = root != null ? NodeStat(root) : StatText(type, d, 1); }
                cy += bh + gap;
            }
            Text(new Rect(cx, cy, cw, sh), hoverA ?? "", small, Dim, TextAnchor.MiddleLeft);
            Text(new Rect(cx, cy + sh, cw, sh), hoverB ?? "", small, MenuText, TextAnchor.MiddleLeft);
            return r;
        }

        private string StateText(StationSection m, out Color c)
        {
            float pct = m.Hp01 * 100f;
            if (m.State == SectionState.Wrecked) { c = Threat; return $"잔해 · 기능 멈춤 · 수리 필요 {pct:0}%"; }
            if (!m.IsCore && m.ManualOff) { c = OffCol; return "꺼 둠"; }
            if (!m.IsCore && !m.Powered) { c = ChunkCol; return "동력 부족으로 꺼짐"; }
            c = m.Hp01 > 0.95f ? Good : StationSection.DamageColor(m.Hp01);
            return $"작동 중 · 내구도 {pct:0}%";
        }

        private static string StatText(ModuleType t, ModuleDef d, int lv)
        {
            int i = Mathf.Clamp(lv, 1, ModuleDefs.MaxLevel) - 1;
            switch (t)
            {
                case ModuleType.Core: return $"최대 동력 {d.Power[i]:0} · 내구도 {d.Hp[i]:0}";
                case ModuleType.Tether: return $"He-3 +{d.Stat[i]:0}/초 · 동력 {d.Power[i]:0}";
                case ModuleType.Thruster: return $"궤도 유지 +{d.Stat[i]:0.00}%/초 · 동력 {d.Power[i]:0}";   // v042 0.35~1.05
                case ModuleType.RobotArm: return $"수리 {d.Stat[i]:0}/초 · 동력 {d.Power[i]:0}";
            }
            return "";
        }

        // 테크 트리 노드 수치 한 줄
        private static string NodeStat(TechNode n)
        {
            switch (n.Gimmick)
            {
                case Gimmick.SlowField: return $"범위 {n.Range:0}m · 감속 {n.V1 * 100f:0}% · 동력 {n.Power:0}";
                case Gimmick.ShockField: return $"범위 {n.Range:0}m · 감속 {n.V1 * 100f:0}% · 3초마다 {n.V2:0} · 동력 {n.Power:0}";
                case Gimmick.Shield: return $"범위 {n.Range:0}m · 받는 피해 -{n.V1 * 100f:0}% · 동력 {n.Power:0}";
                case Gimmick.Bubble: return $"범위 {n.Range:0}m · 받는 피해 -{n.V1 * 100f:0}% · {n.V2:0.#}초마다 1개 소거 · 동력 {n.Power:0}";
                case Gimmick.RateAura: return $"범위 {n.Range:0}m · 연사 +{n.V1 * 100f:0}% · 동력 {n.Power:0}";
            }
            return $"사거리 {n.Range:0}m · 초당 {n.Rate:0.#}발 · 피해 {n.Damage:0} · 동력 {n.Power:0}";
        }

        // ── 왼쪽 아래: 정거장 상태. 전술 뷰는 코어·동력·궤도·He-3, 1인칭은 코어·궤도만 ──
        private void DrawVitals(float k, bool full)
        {
            float u = uL, lh = u * 1.45f;
            float labW = u * 2.8f, barW = u * 6f, barH = Mathf.Max(2f, Mathf.Round(u * 0.45f * 0.8f));   // v016: 막대 두께 -20%
            float x = (16f + 44f * VisorInset) * k;
            int rows = full ? 4 : 3;
            float y = Screen.height - (uT * 1.5f + 10 * k) - lh * rows - 26f * VisorInset * k;
            Fill(new Rect(x - 6 * k, y - 4 * k, labW + barW + u * 7f, lh * rows + 8 * k), new Color(0f, 0f, 0f, 0.35f));

            StationSection core = station.Core;
            float hp01 = core.Hp01;
            Color cc = Time.time - core.LastHitTime < 0.15f ? Color.white : Color.Lerp(Threat, Good, hp01);
            Row(x, y, lh, labW, barW, barH, "코어", hp01, cc, $"{hp01 * 100f:0}%");
            float yy = y + lh;

            if (full)
            {
                float demand01 = station.PowerOut > 0.01f ? station.PowerDemand / station.PowerOut : 1f;
                bool over = station.Overloaded;
                Row(x, yy, lh, labW, barW, barH, "동력", demand01, over ? Threat : SelectCol,
                    $"{station.PowerDemand:0}/{station.PowerOut:0}" + (over ? "  과부하" : "") + (station.Latched > 0 ? $"  드론 {station.Latched}기 +{station.Drain:0}" : ""));
                yy += lh;
            }

            float o = station.Orbit;
            Color oc = o >= 80f ? Good : o >= 40f ? ChunkCol : Threat;
            if (station.OrbitRate < 0f && Mathf.Repeat(Time.time, 0.6f) > 0.4f) oc = Color.white;
            bool chill = false;
            foreach (StationSection m in station.Sections) if (m != null && m.Type == ModuleType.Thruster && m.Chilled) chill = true;
            Row(x, yy, lh, labW, barW, barH, "궤도", o / 100f, oc,
                $"{o:0}%" + (station.OrbitRate < 0f ? $"  ▼{-station.OrbitRate:0.0}/초" : "") + (chill ? "  추진기 냉각" : ""));
            yy += lh;
            if (!full)
            {
                float s01 = player.SuitHp / TetherPlayer.SuitMax;
                Color sc = Time.time - player.LastSuitHitTime < 0.15f ? Color.white : Color.Lerp(Threat, SelectCol, s01);
                Row(x, yy, lh, labW, barW, barH, "슈트", s01, sc, $"{player.SuitHp:0}");
                return;
            }

            Text(new Rect(x, yy, labW, lh), "He-3", label, Dim, TextAnchor.MiddleLeft);
            string he = Mathf.FloorToInt(station.He3).ToString();
            Text(new Rect(x + labW, yy, barW, lh), he, label, Color.white, TextAnchor.MiddleLeft);
            float hw = label.CalcSize(new GUIContent(he)).x;
            Text(new Rect(x + labW + hw + u, yy, u * 8f, lh),
                station.He3Rate > 0f ? $"+{station.He3Rate:0}/초" : "채취 멈춤", label, station.He3Rate > 0f ? Good : Threat, TextAnchor.MiddleLeft);
        }

        // ── 1인칭: 슈트 피격 (화면 테두리 분홍 + 맞은 쪽 표시) ──
        private void DrawSuitHit(float k)
        {
            float a = 1f - (Time.time - player.LastSuitHitTime) / 0.4f;
            if (a <= 0f) return;
            Frame(new Rect(0f, 0f, Screen.width, Screen.height), new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, 0.5f * a), Mathf.Max(4f, 12f * k));
            Vector3 vp = cam.WorldToViewportPoint(player.LastSuitHitFrom);
            Vector2 v = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (vp.z < 0f) v = -v;
            if (v.sqrMagnitude < 1e-6f) return;
            v.Normalize();
            float s = 14f * k;
            Vector2 c = new Vector2(Screen.width * 0.5f + v.x * 90f * k, Screen.height * 0.5f - v.y * 90f * k);
            Fill(new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s), new Color(EnemyCol.r, EnemyCol.g, EnemyCol.b, a));
        }

        // ── 1인칭: 무장 (아래 가운데) — 1~6 칸, 이름·탄약, 재장전·차지·게이지 막대 ──
        private void DrawWeapon(float k)
        {
            WeaponDef w = player.Weapon;
            float u = uS, cellW = u * 5.2f, cellH = u * 1.7f, gap = 4 * k;
            int n = WeaponDefs.All.Length;
            float totalW = n * cellW + (n - 1) * gap;
            float x0 = (Screen.width - totalW) * 0.5f, y0 = Screen.height - cellH - 24 * k;
            for (int i = 0; i < n; i++)
            {
                WeaponDef wi = WeaponDefs.All[i];
                Rect r = new Rect(x0 + i * (cellW + gap), y0, cellW, cellH);
                bool cur = i == player.WeaponIndex;
                Fill(r, cur ? new Color(Accent.r, Accent.g, Accent.b, 0.85f) : new Color(0f, 0f, 0f, 0.45f));
                Text(r, $"{i + 1} {wi.Short}", small, cur ? Color.black : Dim, TextAnchor.MiddleCenter, !cur);
            }
            // 이름 · 탄약
            float lh = uL * 1.4f, y = y0 - lh - 4 * k;
            string ammo = w.Kind == WeaponKind.Cutter ? (player.Overheated ? "과열" : $"게이지 {player.Gauge:0}") : player.Reloading ? "재장전" : $"{player.Ammo(player.WeaponIndex)} / {w.Mag}";
            Text(new Rect(0f, y, Screen.width, lh), $"{w.Code} {w.Name}  ·  {ammo}", label, Color.white, TextAnchor.MiddleCenter);
            // 막대: 재장전 · 레일건 차지 · 절단기 게이지
            float bw = totalW * 0.5f, bh = Mathf.Max(3f, 4f * k), bx = (Screen.width - bw) * 0.5f, by = y0 - bh - 2 * k;
            float fill = -1f;
            Color bc = SelectCol;
            if (player.Reloading) { fill = player.Reload01; bc = UpCol; }
            else if (w.Kind == WeaponKind.Rail && player.Charge01 > 0f) { fill = player.Charge01; bc = w.Tracer; }
            else if (w.Kind == WeaponKind.Cutter) { fill = player.Gauge / Mathf.Max(1f, w.Gauge); bc = player.Overheated ? Threat : w.Tracer; }
            if (fill >= 0f)
            {
                Fill(new Rect(bx, by, bw, bh), new Color(1f, 1f, 1f, 0.15f));
                Fill(new Rect(bx, by, bw * Mathf.Clamp01(fill), bh), bc);
            }
            // 레일건 차지는 조준점 아래에도
            if (w.Kind == WeaponKind.Rail && player.Charge01 > 0f)
            {
                float cw = 60f * k;
                Fill(new Rect(Screen.width * 0.5f - cw * 0.5f, Screen.height * 0.5f + 34f * k, cw * player.Charge01, Mathf.Max(2f, 3f * k)), w.Tracer);
            }
        }

        // ── 엘리트·보스: 위 가운데 체력 + 부위 줄, 경고 (v042 EN06 배틀크루저가 있으면 그쪽 먼저) ──
        private void DrawElite(float k)
        {
            Enemy g = null;
            foreach (Debris d in Debris.All) if (d is EnemyBattlecruiser bc && bc.Alive) { g = bc; break; }
            if (g == null) foreach (Debris d in Debris.All) if (d is EnemyGunship eg && eg.Alive) { g = eg; break; }
            if (!(g is IBoss b)) return;
            float w = Mathf.Round(Screen.width * 0.36f), x = (Screen.width - w) * 0.5f, y = (54f + 58f * VisorInset) * k;   // v043 1인칭은 나침반·버틴 시간 아래
            float bh = Mathf.Max(4f, 8f * k);
            Text(new Rect(x, y - uL * 1.5f, w, uL * 1.4f), $"{g.Def.Code} {g.Def.Name} · {g.Status}", label, EnemyCol, TextAnchor.MiddleCenter);
            Fill(new Rect(x, y, w, bh), new Color(0f, 0f, 0f, 0.5f));
            Fill(new Rect(x, y, w * g.Hp01, bh), EnemyCol);
            // v043 부위 칸: 줄 나눔(PartRows, 배틀크루저 선체·엔진 3 / 무장 5 / 5). 칸이 좁으면 '파괴' 대신 이름만 흐리게
            int n = b.PartCount;
            int[] rows = b.PartRows;
            if (rows == null || rows.Length == 0) rows = new[] { n };
            float py = y + bh + 4f * k, ph = Mathf.Max(3f, 5f * k);
            int idx = 0;
            foreach (int cnt in rows)
            {
                int m = Mathf.Min(cnt, n - idx);
                if (m <= 0) break;
                float pw = (w - 4f * k * (m - 1)) / m;
                bool narrow = pw < uS * 6f;
                for (int j = 0; j < m; j++, idx++)
                {
                    float px = x + j * (pw + 4f * k), h01 = b.PartHp01(idx);
                    Fill(new Rect(px, py, pw, ph), new Color(0f, 0f, 0f, 0.5f));
                    Fill(new Rect(px, py, pw * h01, ph), h01 > 0f ? WeakCol : OffCol);
                    string nm = h01 > 0f || narrow ? b.PartName(idx) : b.PartName(idx) + " 파괴";
                    Text(new Rect(px - 4f * k, py + ph, pw + 8f * k, uS * 1.4f), nm, small, h01 > 0f ? Dim : OffCol, TextAnchor.UpperCenter);
                }
                py += ph + uS * 1.6f;
            }
            py -= uS * 1.6f;
            string warn = b.Warning;
            if (g is EnemyGunship gs && gs.AimLeft >= 0f && gs.AimTarget != null) warn = $"레일건 조준 → {ModuleName(gs.AimTarget)} · {gs.AimLeft:0.0}초";
            if (!string.IsNullOrEmpty(warn) && Mathf.Repeat(Time.time, 0.4f) < 0.28f)
                Text(new Rect(0f, py + ph + uS * 1.6f, Screen.width, uL * 1.5f), warn, label, Threat, TextAnchor.MiddleCenter);
        }

        private void Row(float x, float y, float lh, float labW, float barW, float barH, string name, float fill01, Color c, string value)
        {
            Text(new Rect(x, y, labW, lh), name, label, Dim, TextAnchor.MiddleLeft);
            float by = y + (lh - barH) * 0.5f;
            Fill(new Rect(x + labW, by, barW, barH), new Color(1f, 1f, 1f, 0.12f));
            Fill(new Rect(x + labW, by, barW * Mathf.Clamp01(fill01), barH), c);
            Text(new Rect(x + labW + barW + uL * 0.5f, y, uL * 7f, lh), value, label, c, TextAnchor.MiddleLeft);
        }

        // ── 왼쪽 아래 상태창 위 (v024): 1인칭은 접근·부숨만, 전술 뷰는 시간·모듈 처치·픽셀화까지 ──
        private void DrawInfo(float k)
        {
            int incoming = 0, enemies = 0;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Threat) continue;
                if (d.Kind == TargetKind.Enemy) enemies++;
                else if (d.Kind == TargetKind.Debris) incoming++;
            }
            string s;
            if (orbit.FirstPerson) s = $"접근 중 {incoming} · 적 {enemies}\n부숨 {player.Kills}";
            else
            {
                string px = pixel != null && pixel.On ? $"{pixel.Height}p · 배경 {pixel.BackdropName}" : "끔";
                s = $"버틴 시간 {Clock(Survived)}\n접근 중 데브리 {incoming} · 적 {enemies} · 부숨 {player.Kills} · 모듈 {station.ModuleKills}\n픽셀화 {px}";
            }
            // v024: 왼쪽 아래 상태창(DrawVitals) 바로 위
            int lines = orbit.FirstPerson ? 2 : 3, rows = orbit.FirstPerson ? 3 : 4;
            float vTop = Screen.height - (uT * 1.5f + 10 * k) - uL * 1.45f * rows - 4 * k - 26f * VisorInset * k;
            float h = uL * 1.3f * lines;
            Text(new Rect((16f + 44f * VisorInset) * k, vTop - h - 6 * k, 900 * k, h), s, label, Color.white, TextAnchor.LowerLeft);
        }

        // ── v025 시험 창 (F1): 레이더 아래. 버튼으로 적·데브리 소환 (가까이 = 플레이어 앞 35m / 멀리 = 평소 출현 거리) ──
        private static readonly EnemyDef[] TestEnemies = { EnemyDefs.Drone, EnemyDefs.Drone, EnemyDefs.Boarder, EnemyDefs.Cryo, EnemyDefs.Carrier, EnemyDefs.Gunship, EnemyDefs.Battlecruiser, EnemyDefs.Fighter };
        private static readonly string[] TestEnemyNames = { "EN01 드론", "EN01 ×3", "EN02 침투병", "EN03 제압정", "EN04 수송선", "EN05 포격함", "EN06 배틀크루저", "EN06-A ×3" };
        private static readonly string[] TestDebrisNames = { "작은 데브리", "큰 데브리", "트리톤 덩어리", "폭풍 ×8" };

        private Rect DrawTest(float k)
        {
            float u = uL, pad = u * 0.5f, bh = u * 1.5f, gap = 4 * k, lh = uS * 1.6f;
            float w = Mathf.Max(320 * k, u * 15f), cw = (w - pad * 2f - gap) * 0.5f;
            int rows = 4 + 2 + 3;   // v042 적 버튼 4줄 (EN06 · EN06-A) · v043 기타 3줄 (주인공 기체)
            float h = pad * 2f + lh * 4f + rows * (bh + gap);
            float top = (14f + 22f * VisorInset) * k + Mathf.Round(230 * k) + uS * 1.5f + 12 * k;   // 레이더 아래
            Rect r = new Rect(16 * k, top, w, h);
            Fill(r, MenuBg);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.6f), Mathf.Max(1f, 2f * k));
            float x = r.x + pad, y = r.y + pad;
            Text(new Rect(x, y, w, lh), "시험 창 (F1 닫기)", label, Accent, TextAnchor.MiddleLeft);
            y += lh;
            bool live = !Paused && station != null && !station.Dead && spawner != null;
            Vector3 at = NearSpot();

            Text(new Rect(x, y, w, lh), "적", small, Dim, TextAnchor.MiddleLeft);
            y += lh;
            for (int i = 0; i < TestEnemies.Length; i++)
            {
                Rect b = new Rect(x + (i % 2) * (cw + gap), y + (i / 2) * (bh + gap), cw, bh);
                if (Btn(b, TestEnemyNames[i], live, out _, TextAnchor.MiddleCenter))
                    Toast("시험: " + spawner.TestEnemy(TestEnemies[i], i == 1 || i == 7 ? 3 : 1, testNear, at) + (testNear ? " (가까이)" : ""));
            }
            y += 4 * (bh + gap);

            Text(new Rect(x, y, w, lh), "데브리", small, Dim, TextAnchor.MiddleLeft);
            y += lh;
            for (int i = 0; i < TestDebrisNames.Length; i++)
            {
                Rect b = new Rect(x + (i % 2) * (cw + gap), y + (i / 2) * (bh + gap), cw, bh);
                if (Btn(b, TestDebrisNames[i], live, out _, TextAnchor.MiddleCenter))
                    Toast("시험: " + spawner.TestDebris(i, testNear, at));
            }
            y += 2 * (bh + gap);

            Text(new Rect(x, y, w, lh), "기타", small, Dim, TextAnchor.MiddleLeft);
            y += lh;
            if (Btn(new Rect(x, y, cw, bh), testNear ? "출현: 가까이 35m" : "출현: 멀리", true, out _, TextAnchor.MiddleCenter, testNear)) testNear = !testNear;
            if (Btn(new Rect(x + cw + gap, y, cw, bh), "모두 지우기", live, out _, TextAnchor.MiddleCenter)) Toast($"시험: {spawner.TestClear()}개 지움");
            y += bh + gap;
            if (Btn(new Rect(x, y, cw, bh), "다음 이벤트 5초", live, out _, TextAnchor.MiddleCenter)) { spawner.TestNextEvent(); Toast("시험: 5초 뒤 " + spawner.EventLabel); }
            if (Btn(new Rect(x + cw + gap, y, cw, bh), "He-3 +500", live, out _, TextAnchor.MiddleCenter)) { station.AddHe3(500f); Toast("시험: He-3 +500"); }
            y += bh + gap;
            // v043 주인공 기체 HERO01: 만들기/지우기 · 결합 ↔ 분리
            bool hero = HeroShip.Test != null;
            if (Btn(new Rect(x, y, cw, bh), hero ? "주인공 기체 지우기" : "주인공 기체", !Paused, out _, TextAnchor.MiddleCenter, hero))
                Toast("시험: " + HeroShip.ToggleTest(at, orbit.FirstPerson || player == null ? cam.transform.forward : at - player.transform.position));
            string dock = !hero ? "결합 ↔ 분리" : HeroShip.Test.State == HeroShip.Dock.Docked || HeroShip.Test.State == HeroShip.Dock.Docking ? "분리하기" : "결합하기";
            if (Btn(new Rect(x + cw + gap, y, cw, bh), dock, hero && !Paused, out _, TextAnchor.MiddleCenter)) Toast("시험: 주인공 기체 " + HeroShip.Test.ToggleDock());
            return r;
        }

        // 가까이 소환할 자리: 1인칭은 보는 방향 35m 앞, 전술 뷰는 플레이어에서 정거장 바깥쪽 35m
        private Vector3 NearSpot()
        {
            if (player == null) return Vector3.zero;
            if (orbit.FirstPerson) return cam.transform.position + cam.transform.forward * 35f;
            Vector3 o = player.transform.position - station.transform.position;
            return player.transform.position + (o.sqrMagnitude > 1e-4f ? o.normalized : Vector3.up) * 35f;
        }

        // ── 보조 AI 자막 (한 글자씩) ──
        private void DrawSubtitle(float k)
        {
            if (companion == null || string.IsNullOrEmpty(companion.Line)) return;
            float age = Time.time - companion.LineTime;
            if (age > companion.LineDuration) return;
            int n = Mathf.Clamp(Mathf.FloorToInt(age * 40f), 0, companion.Line.Length);
            float w = Mathf.Min(Screen.width - 40 * k, Mathf.Max(900 * k, uC * 36f)), h = uC * 1.8f;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - 176 * k, w, h);
            Fill(r, new Color(0f, 0f, 0f, 0.55f));
            center.alignment = TextAnchor.MiddleCenter;
            center.normal.textColor = Color.white;
            GUI.Label(r, $"<color=#7CFF9A>{Companion.DisplayName}</color>   {companion.Line.Substring(0, n)}", center);
        }

        // ── Esc 일시정지 메뉴: 도움말 · 요격 모듈 트리 · 방어 모듈 트리 ──
        private void DrawPause(float k)
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            float w = Mathf.Min(Screen.width - 60 * k, 1500 * k), h = Mathf.Min(Screen.height - 40 * k, 900 * k);
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            Fill(r, MenuBg);
            float t = Mathf.Max(1f, 2f * k);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, 0.6f), t);
            float pad = 28 * k, u = uL;
            float x = r.x + pad, cw = r.width - pad * 2f, y = r.y + pad * 0.7f;

            Text(new Rect(x, y, cw, uB * 1.3f), "일시정지", big, Accent, TextAnchor.MiddleLeft);
            Text(new Rect(x, y, cw, uB * 1.3f), "Project_N " + BuildInfo.Version, small, Dim, TextAnchor.MiddleRight);
            y += uB * 1.3f + 10 * k;

            string[] tabs = { "도움말", "요격 모듈", "방어 모듈", "설정" };
            float tw = Mathf.Max(u * 7f, 160 * k), th = u * 1.8f;
            for (int i = 0; i < tabs.Length; i++)
                if (Btn(new Rect(x + i * (tw + 8 * k), y, tw, th), tabs[i], true, out _, TextAnchor.MiddleCenter, menuTab == i)) menuTab = i;
            y += th;
            Fill(new Rect(x, y, cw, t), Accent);
            y += t + 14 * k;

            float bh = u * 1.9f, bw = Mathf.Max(u * 8f, 200 * k);
            Rect content = new Rect(x, y, cw, r.yMax - pad * 0.7f - bh - 14 * k - y);
            if (menuTab == 0) DrawHelpPage(content, k);
            else if (menuTab == 3) DrawSettings(content, k);   // v044
            else DrawTree(content, menuTab == 1 ? ModuleType.Interceptor : ModuleType.Defense, k);

            float by = r.yMax - pad * 0.7f - bh;
            if (Btn(new Rect(r.xMax - pad - bw, by, bw, bh), "계속하기 (Esc)", true, out _, TextAnchor.MiddleCenter)) SetPaused(false);
            if (Btn(new Rect(r.xMax - pad - bw * 2f - 10 * k, by, bw, bh), "다시 시작", true, out _, TextAnchor.MiddleCenter)) Restart();
        }

        private void DrawHelpPage(Rect area, float k)
        {
            float colW = (area.width - 40 * k) * 0.5f;
            DrawHelpColumn(new Rect(area.x, area.y, colW, area.height), k, new[]
            {
                "#공통",
                "V|전술 뷰(운영) ↔ 1인칭(전투)",
                "Esc|메뉴 열기·닫기 (전술 뷰에서 선택 중이면 선택 해제) · '설정' 탭: 멀미 방지·화면",
                "P · [ ] · N|픽셀화 켜기/끄기 · 해상도 · 배경 해상도",
                "F1|시험 창: 적(EN01~05)·데브리를 버튼으로 소환 (가까이 35m / 멀리), 모두 지우기 · 1인칭에선 열면 커서가 풀림",
                "F2 · F3 · F4|시험용: He-3 +500 · 다음 이벤트 5초 뒤 · 적 하나씩 차례로 출현",
                "#전술 뷰 (운영)",
                "WASD|정거장 주위를 돌기 (가까이 당길수록 느리게) · 휠: 확대·축소 (거리에 따라 480p → 540p → 600p)",
                "좌클릭|모듈·빈 자리 선택 → 오른쪽 창에서 건설·업그레이드·전원·해체",
                "좌클릭 누르기|다친 모듈 수리 (32m 안)",
                "오른쪽 위 실루엣|끌어서 돌리기 · 모듈을 누르면 선택 · 마우스를 올리면 상태",
                "#1인칭 (전투)",
                "WASD|이동 · Space/Ctrl: 위·아래",
                "마우스|시점 · 좌클릭: 사격 (아군 모듈도 맞음: 무장마다 오사 배율) · 연사하면 조준점이 벌어짐(탄도 퍼짐)",
                "1~6 · R|무장: 1 카빈 · 2 회전 산탄총(넉백) · 3 레일건(누르고 0.8초 차지, 관통) · 4 절단기(아군 수리·적 화상) · 5 마커 플레어(표식 +30%) · 6 AKM(넉백·제압, 우클릭 공중 폭발탄) · R 재장전",
                "슈트|적 탄·미사일에 깎임. 0이면 생명선 회수 (전술 뷰로, 6초 동안 1인칭 불가)",
            });
            DrawHelpColumn(new Rect(area.x + colW + 40 * k, area.y, colW, area.height), k, new[]
            {
                "#화면 보기",
                "모듈 색|노랑 → 주황 → 빨강: 다침 · 어두움: 꺼짐(동력 부족·전원 끔) · 그을림: 잔해",
                "모듈 연출|균열(80%↓) → 연기(60%↓) → 불꽃(40%↓) → 화재(20%↓) → 잔해 → 다시 부서지면 분리",
                "레이더|왼쪽 위 (두 시점). 가운데 나, 위쪽이 보는 방향 · 빨강 데브리 · 주황 트리톤 덩어리 · 네모 모듈",
                "정거장 실루엣|오른쪽 위 (두 시점). 색 = 업그레이드 단계(주황 → 노랑 → 하늘), 흐릴수록 다침",
                "조준점|연두 · 표적이 사거리 안이면 주황. 카빈·AKM 십자 · 산탄총 원(산탄 범위) · 레일건 괄호(차지하면 모임) · 절단기 육각(아군 모듈에 수리 표시) · 플레어 점(표식 대상 괄호)",
                "#운영",
                "He-3|궤도 테더가 채취. 건설·업그레이드에 씀 (해체하면 절반 돌려받음)",
                "동력|코어가 만듦. 모자라면 우선순위 낮은 모듈부터 꺼짐",
                "궤도|궤도 추진기가 지킴. 0%가 되거나 코어가 부서지면 끝",
                "테크 트리|요격·방어 모듈은 갈래를 골라 올림 (이 메뉴의 탭에서 미리 보기)",
                "#적대 세력 (분홍 표시)",
                "교란 드론|모듈에 붙어 동력 수요 +15/기 · 렌즈 약점. 넉백·사격으로 떼어 냄",
                "외벽 침투병|추진기 아래를 절단 · 가까이 가면 3점사 · 등 추진팩 약점(처치 시 폭발)",
                "냉각 제압정|추진기 추력 -50% 빔 · 정면 장갑 -60% → 옆·뒤 탱크를 노림",
                "강습 수송선|코어 옆에 침투병 2기 투하 · 뒤 엔진 약점",
                "궤도 포격함|엘리트. 미사일·레일건(붉은 조준선) · 부위 3곳은 1인칭으로만 부숨",
                "역할|요격 = 데브리·적 / 방어 = 데브리·적 투사체 (적 본체는 안 건드림) · 약점·부위는 1인칭 전용",
            });
        }

        // "#제목" 또는 "키|설명" 줄들
        private void DrawHelpColumn(Rect area, float k, string[] lines)
        {
            float y = area.y, keyW = area.width * 0.28f;
            foreach (string line in lines)
            {
                if (line.StartsWith("#"))
                {
                    if (y > area.y) y += 8 * k;
                    Text(new Rect(area.x, y, area.width, uL * 1.5f), line.Substring(1), label, Accent, TextAnchor.MiddleLeft);
                    y += uL * 1.5f;
                    continue;
                }
                int bar = line.IndexOf('|');
                string key = line.Substring(0, bar), desc = line.Substring(bar + 1);
                float dh = Mathf.Max(uS * 1.5f, wrap.CalcHeight(new GUIContent(desc), area.width - keyW));
                Text(new Rect(area.x, y, keyW, uS * 1.5f), key, small, Accent, TextAnchor.UpperLeft);
                Text(new Rect(area.x + keyW, y, area.width - keyW, dh), desc, wrap, MenuText, TextAnchor.UpperLeft);
                y += dh + 4 * k;
            }
        }

        // ── 테크 트리 (Project_D처럼 왼쪽 → 오른쪽 단계, 상자 + 꺾인 연결선) ──
        //  상자엔 이름·비용만, 마우스를 올리면 아래 칸에 설명·수치·Project_D 원본. 갈래마다 테두리 색, 정거장에 지은 단계는 굵게
        private static Color BranchColor(string b)
        {
            switch (b)
            {
                case "중화기": return new Color(1f, 0.7f, 0.4f);
                case "저격": return new Color(0.55f, 0.8f, 1f);
            }
            return Accent;
        }

        private void DrawTree(Rect area, ModuleType type, float k)
        {
            string head = type == ModuleType.Interceptor
                ? "소총 포탑에서 세 갈래: 소총 강화(SMG·정밀 소총) / 중화기 포탑으로 / 저격 포탑으로 — Project_D 트리 그대로. 고른 갈래는 되돌릴 수 없음"
                : "데브리·적 투사체만 막음 (적대 세력은 공격하지 않음). 능동 요격 / 감속장(Project_D 디버프) / 방어막(Project_D 지원) 세 갈래";
            Text(new Rect(area.x, area.y, area.width, uS * 1.5f), head, small, Dim, TextAnchor.UpperLeft);
            float top = uS * 2.1f, infoH = uS * 1.5f * 3f + uL * 1.5f;
            Rect info = new Rect(area.x, area.yMax - infoH, area.width, infoH);
            area = new Rect(area.x, area.y + top, area.width, area.height - top - infoH - 10 * k);

            TechNode root = TechTree.Root(type);
            if (root == null) return;
            var rowOf = new Dictionary<string, float>();
            int leaves = 0, tiers = 1;
            PlaceRow(root, rowOf, ref leaves);
            foreach (TechNode n in TechTree.All) if (n.Type == type) tiers = Mathf.Max(tiers, n.Tier);
            var count = new Dictionary<string, int>();
            foreach (StationSection m in station.Sections)
                if (m != null && m.Node != null) count[m.Node.Code] = (count.TryGetValue(m.Node.Code, out int c0) ? c0 : 0) + 1;

            float colW = area.width / Mathf.Max(3, tiers), rowH = area.height / Mathf.Max(1, leaves);
            float bw = colW * 0.84f, t = Mathf.Max(1f, 2f * k);
            float bh = Mathf.Min(rowH * 0.82f, uL * 1.9f);
            Color wire = new Color(Accent.r, Accent.g, Accent.b, 0.45f);
            Vector2 mg = Event.current.mousePosition;
            string hovered = null;

            foreach (TechNode n in TechTree.All)
            {
                if (n.Type != type || n.Parent == null) continue;
                TechNode p = TechTree.Get(n.Parent);
                float px = area.x + (p.Tier - 1) * colW + bw, py = area.y + (rowOf[p.Code] + 0.5f) * rowH;
                float qx = area.x + (n.Tier - 1) * colW, qy = area.y + (rowOf[n.Code] + 0.5f) * rowH;
                float mx = (px + qx) * 0.5f;
                Fill(new Rect(px, py - t * 0.5f, mx - px, t), wire);
                Fill(new Rect(mx - t * 0.5f, Mathf.Min(py, qy) - t * 0.5f, t, Mathf.Abs(qy - py) + t), wire);
                Fill(new Rect(mx, qy - t * 0.5f, qx - mx, t), wire);
            }

            foreach (TechNode n in TechTree.All)
            {
                if (n.Type != type) continue;
                Rect b = new Rect(area.x + (n.Tier - 1) * colW, area.y + (rowOf[n.Code] + 0.5f) * rowH - bh * 0.5f, bw, bh);
                count.TryGetValue(n.Code, out int built);
                if (b.Contains(mg)) hovered = n.Code;
                Color bc = type == ModuleType.Interceptor ? BranchColor(n.Branch) : Accent;
                bool hov = b.Contains(mg);
                Fill(b, BtnBg);
                Frame(b, hov ? bc : built > 0 ? bc : new Color(bc.r, bc.g, bc.b, 0.45f), built > 0 || hov ? t * 1.5f : t);
                if (hov) Fill(new Rect(b.x, b.yMax - t * 2f, b.width, t * 2f), bc);   // 마우스: 아래 막대 (바탕·글자는 그대로)
                float ix = b.x + 8 * k, iw = b.width - 16 * k;
                Texture icon = TechIcons.Get(n.Code);
                if (icon != null)
                {
                    float isz = bh - 4f;
                    GUI.DrawTexture(new Rect(b.x + 3f, b.y + 2f, isz, isz), icon, ScaleMode.ScaleToFit, true);
                    ix = b.x + isz + 8 * k;
                    iw = b.xMax - 8 * k - ix;
                }
                Text(new Rect(ix, b.y, iw, bh), n.Name, label, hov ? bc : MenuText, TextAnchor.MiddleLeft, false);
                string right = (built > 0 ? $"×{built}  " : "") + n.Cost;
                Text(new Rect(ix, b.y, iw, bh), right, small, bc, TextAnchor.MiddleRight, false);
            }

            // 아래 칸: 마우스를 올린 단계 설명
            Fill(info, new Color(0f, 0f, 0f, 0.25f));
            TechNode h = hovered != null ? TechTree.Get(hovered) : null;
            float ly = info.y + 4 * k, lx = info.x + 10 * k, lw = info.width - 20 * k;
            if (h == null)
            {
                Text(new Rect(lx, ly, lw, uL * 1.5f), "상자에 마우스를 올리면 설명 · 숫자는 He-3 비용 (1단계는 건설, 나머지는 올리는 비용) · 굵은 테두리 = 정거장에 있음", small, Dim, TextAnchor.MiddleLeft);
                return;
            }
            string src = h.From == "(새로)" || string.IsNullOrEmpty(h.From) ? "새 갈래" : "Project_D: " + h.From + (string.IsNullOrEmpty(h.Code) || h.Code.Length < 4 || !h.Code.StartsWith("TR") ? "" : " (" + h.Code + ")");
            Texture big = TechIcons.Get(h.Code);   // 설명 칸 왼쪽: 크게 (아이콘 2배)
            if (big != null)
            {
                float bs = Mathf.Min(info.height - 8 * k, TechIcons.Size * 2f * Mathf.Max(1f, Mathf.Round(k)));
                Fill(new Rect(info.x + 4 * k, info.y + 4 * k, bs, bs), new Color(0f, 0f, 0f, 0.3f));
                GUI.DrawTexture(new Rect(info.x + 4 * k, info.y + 4 * k, bs, bs), big, ScaleMode.ScaleToFit, true);
                lx = info.x + bs + 14 * k;
                lw = info.xMax - 10 * k - lx;
            }
            Text(new Rect(lx, ly, lw, uL * 1.5f), $"{h.Name}   <size={uS}>{h.Tier}단계 · He-3 {h.Cost} · {src}</size>", title, MenuText, TextAnchor.MiddleLeft);
            ly += uL * 1.5f;
            Text(new Rect(lx, ly, lw, uS * 1.5f), h.Desc, small, Accent, TextAnchor.MiddleLeft);
            ly += uS * 1.5f;
            Text(new Rect(lx, ly, lw, uS * 1.5f), NodeStat(h) + $" · 내구도 {h.Hp:0}", small, MenuText, TextAnchor.MiddleLeft);
        }

        // 잎 노드에 차례로 줄 번호, 부모는 자식들의 가운데
        private static float PlaceRow(TechNode n, Dictionary<string, float> rowOf, ref int leaves)
        {
            List<TechNode> kids = TechTree.Children(n);
            float row;
            if (kids.Count == 0) row = leaves++;
            else
            {
                float sum = 0f;
                foreach (TechNode c in kids) sum += PlaceRow(c, rowOf, ref leaves);
                row = sum / kids.Count;
            }
            rowOf[n.Code] = row;
            return row;
        }

        // ── 그리기 도구 ──
        private void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, clipping = TextClipping.Overflow, font = UIFont.Regular };
            small = new GUIStyle(label);
            tiny = new GUIStyle(label);
            center = new GUIStyle(label);
            wrap = new GUIStyle(label) { wordWrap = true };
            title = new GUIStyle(label) { font = UIFont.Bold, fontStyle = FontStyle.Normal };   // 굵게는 Bold 글꼴로
            big = new GUIStyle(title);
        }

        // Project_D 버튼: 어두운 바탕 + 연두 테두리, 마우스를 올리면 밝게, 고른 탭은 연두 바탕
        private bool Btn(Rect r, string text, bool enabled, out bool hover, TextAnchor anchor = TextAnchor.MiddleLeft, bool on = false)
        {
            // v021 강조: 바탕을 밝히거나 글자에 그림자를 겹치지 않고, 테두리·왼쪽 막대·글자색으로만 (도트 글씨가 겹쳐 보이지 않게)
            hover = enabled && r.Contains(Event.current.mousePosition);
            float lw = Mathf.Max(1f, Mathf.Round(Screen.height / 540f));
            Fill(r, on ? OnBg : BtnBg);
            Frame(r, new Color(Accent.r, Accent.g, Accent.b, on || hover ? 0.95f : 0.35f), lw);
            if (on || hover) Fill(new Rect(r.x, r.y, lw * 3f, r.height), Accent);
            Color tc = !enabled ? new Color(MenuText.r, MenuText.g, MenuText.b, 0.35f) : on || hover ? Accent : MenuText;
            float p = uL * 0.45f;
            Text(new Rect(r.x + p, r.y, r.width - p * 2f, r.height), text, label, tc, anchor, false);
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // 월드 상자를 화면 사각형으로 (카메라 뒤에 걸치면 false)
        private bool ScreenRect(Bounds b, out Rect r)
        {
            r = default;
            Vector3 mn = b.min, mx = b.max;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = new Vector3((i & 1) == 0 ? mn.x : mx.x, (i & 2) == 0 ? mn.y : mx.y, (i & 4) == 0 ? mn.z : mx.z);
                Vector3 vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f) return false;
                float sx = vp.x * Screen.width, sy = (1f - vp.y) * Screen.height;
                x0 = Mathf.Min(x0, sx); x1 = Mathf.Max(x1, sx);
                y0 = Mathf.Min(y0, sy); y1 = Mathf.Max(y1, sy);
            }
            r = Rect.MinMaxRect(x0, y0, x1, y1);
            return true;
        }

        private static string Clock(float s) => $"{Mathf.FloorToInt(s / 60f):0}:{Mathf.FloorToInt(s % 60f):00}";

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // 둥근 판 (레이더)
        private static void Disc(Rect r, Color c)
        {
            if (disc == null)
            {
                const int N = 128;
                disc = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                float h = (N - 1) * 0.5f, rr = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = x - h, dy = y - h;
                        px[y * N + x] = dx * dx + dy * dy <= rr * rr ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                    }
                disc.SetPixels32(px);
                disc.Apply(false, true);
            }
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, disc);
            GUI.color = old;
        }

        private static void Frame(Rect r, Color c, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        // 꼭짓점만 남긴 괄호 (┌ ┐ └ ┘)
        private static void Corners(Rect r, Color c, float t, float len)
        {
            len = Mathf.Min(len, r.width * 0.5f, r.height * 0.5f);
            Fill(new Rect(r.x, r.y, len, t), c); Fill(new Rect(r.x, r.y, t, len), c);
            Fill(new Rect(r.xMax - len, r.y, len, t), c); Fill(new Rect(r.xMax - t, r.y, t, len), c);
            Fill(new Rect(r.x, r.yMax - t, len, t), c); Fill(new Rect(r.x, r.yMax - len, t, len), c);
            Fill(new Rect(r.xMax - len, r.yMax - t, len, t), c); Fill(new Rect(r.xMax - t, r.yMax - len, t, len), c);
        }

        private static void Text(Rect r, string s, GUIStyle st, Color c, TextAnchor anchor, bool shadow = true)
        {
            st.alignment = anchor;
            if (shadow)
            {
                // 그림자는 글씨 크기에 맞춰 (12px 글씨에 2px 그림자면 글자가 겹쳐 보임)
                float o = Mathf.Max(1f, Mathf.Round(st.fontSize / 12f));
                st.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.6f);
                GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), s, st);
            }
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }
    }
}
