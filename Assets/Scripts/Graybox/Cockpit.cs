using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v111 1인칭 조종석: 예전엔 1인칭으로 당기면 기체·포탑 모델을 숨겨 허공에 뜬 것처럼 보였음 → 조종석 안(틀 · 계기판 · 화면)이 보이게
    //  - 함재기(HERO01 포함): 앞 유리 틀(양옆 기둥 + 위 가로대) · 캐노피 옆 레일 · 계기판(화면 셋: 레이더 · 상태 · 무장) · 눈부심 가리개 · HUD 유리 · 옆 콘솔(스로틀 · 깜빡이는 버튼)
    //  - 유인 포탑: 금빛 바이저 테두리(타원 틀) · 아래 콘솔(화면 둘) · 조준경 유리 · 양손 손잡이
    //  - 기체·포탑 동체를 따라감 (조준은 마우스라 고개를 돌리면 틀이 옆으로 흘러감) · OrbitCamera가 1인칭일 때 매 프레임 Place → 안 부르면 저절로 숨음
    //  - 위험(선체 30% 아래 · 포탑 과열/손상)이면 경고등이 빨갛게 깜빡임 · 재질은 정거장처럼 툰(설정)
    //  눈 자리 = 원점, +Z 앞, +Y 위 (단위 m). 카메라 가까운 면 0.05m라 0.3m 앞부터 보임
    // v118 대형 포탑 조종석 개편 (사용자: 캐노피·내부가 어색 · 실제 모델의 콕피트 모양과 안 맞음 → 타이탄폴·메크워리어처럼 '타고 있는' 느낌)
    //  - 포탑 모델의 캐노피 부품을 그대로 안에서 본 껍데기로 (Resources/Turrets/Cockpit_A·B·C.json ← ArtSource/Blend/tools/build_cockpits.py)
    //    유리 = 옅은 호박색 막 · 틀 = 짙은 금속 · 유리 가장자리/꺾이는 곳마다 창틀 막대 · 눈 = 캐노피 안 (MannedTurret.EyePoint)
    //  - 눈부심 가리개 · 조종사를 보는 판(화면 셋 · 버튼 줄) · 조준 유리 · 옆 턱 · 양손 조종간(장갑 · 소매) — 마우스로 돌리면 조종간이 기울고 쏘면 방아쇠를 당김
    //  - 조종석 = 실제 포신 방향(선회+고각)을 따름 · 조준(카메라)보다 최대 8° 늦음 → 무거운 포탑을 끌고 도는 느낌 (OrbitCamera)
    public class Cockpit : MonoBehaviour
    {
        public enum Kind { Fighter, Turret }
        private static Cockpit fighter, turret;
        private static readonly Dictionary<string, Cockpit> turrets = new Dictionary<string, Cockpit>();
        private static readonly Dictionary<string, LayoutJ> layouts = new Dictionary<string, LayoutJ>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { fighter = turret = null; turrets.Clear(); layouts.Clear(); }

        // ── v118 배치 파일 (build_cockpits.py) ──
        [System.Serializable] private class ShellJ { public float[] v; public int[] frame, glass; }
        [System.Serializable] private class BoxJ { public string n, m; public float[] p, s, e; }
        [System.Serializable] private class StrutJ { public float[] a, b; public float t; }
        [System.Serializable] private class LayoutJ { public string code; public float[] eye, gripL, gripR; public ShellJ shell; public BoxJ[] boxes; public StrutJ[] struts; }

        private static LayoutJ Layout(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (layouts.TryGetValue(code, out LayoutJ j)) return j;
            TextAsset ta = Resources.Load<TextAsset>("Turrets/Cockpit_" + code);
            j = ta != null ? JsonUtility.FromJson<LayoutJ>(ta.text) : null;
            if (j != null && (j.eye == null || j.eye.Length < 3 || j.shell == null || j.shell.v == null || j.boxes == null)) j = null;
            layouts[code] = j;
            return j;
        }

        public static bool HasLayout(string code) => Layout(code) != null;

        // 캐노피 묶음 기준 눈 자리 (모델 단위 · 포탑 모델 배율 전)
        public static bool TurretEye(string code, out Vector3 eye)
        {
            LayoutJ j = Layout(code);
            eye = j != null ? V3(j.eye, 0) : Vector3.zero;
            return j != null;
        }

        private static Vector3 V3(float[] a, int i) => a != null && a.Length >= i * 3 + 3 ? new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]) : Vector3.zero;

        private Kind kind;
        private int placedFrame = -1;
        private Transform sweep;
        private readonly List<GameObject> blinks = new List<GameObject>();
        private GameObject warnLight;
        private bool warn;
        private Material accentMat;
        private Color accentShown = new Color(-1f, 0f, 0f);
        private float nextBlink;

        // 1인칭일 때 매 프레임 (OrbitCamera) · eye = 눈 · frame = 조종석 방향 (기체 · 포탑 동체) · accent = 포인트 발광 색 · danger = 경고등
        public static void Place(Kind k, Vector3 eye, Quaternion frame, Color accent, bool danger)
        {
            Cockpit c = k == Kind.Fighter ? fighter : turret;
            if (c == null)
            {
                c = Build(k, null);
                if (k == Kind.Fighter) fighter = c; else turret = c;
            }
            c.Show(eye, frame, accent, danger);
        }

        // v118 대형 포탑 (배치 파일이 있을 때 · 없으면 false → 예전 조종석) · cabin = 조종석 방향 · aim = 조준(카메라) 방향 · firing = 방아쇠
        public static bool PlaceTurret(string code, Vector3 eye, Quaternion cabin, Quaternion aim, Color accent, bool danger, bool firing)
        {
            string key = code ?? "";
            turrets.TryGetValue(key, out Cockpit c);
            if (c == null)   // 처음 · 또는 장면이 바뀌어 지워짐
            {
                LayoutJ j = Layout(code);
                if (j == null) return false;
                c = Build(Kind.Turret, j);
                turrets[key] = c;
            }
            c.Show(eye, cabin, accent, danger);
            c.Drive(aim, firing);
            return true;
        }

        private void Show(Vector3 eye, Quaternion frame, Color accent, bool danger)
        {
            Cockpit c = this;
            if (placedFrame < Time.frameCount - 1) hasAim = false;   // 오랜만에 켜짐 → 조종간 흔들림 처음부터
            if (!c.gameObject.activeSelf) c.gameObject.SetActive(true);
            c.transform.SetPositionAndRotation(eye, frame);
            c.placedFrame = Time.frameCount;
            c.warn = danger;
            if (accent != c.accentShown && c.accentMat != null)
            {
                c.accentShown = accent;
                c.accentMat.SetColor("_EmissionColor", accent * 1.6f);
                c.accentMat.SetColor("_BaseColor", accent * 0.3f);
            }
        }

        // OrbitCamera(-50)가 Place한 뒤에 돎 → 이번 프레임에 안 불렸으면 숨김
        void LateUpdate()
        {
            if (placedFrame != Time.frameCount) { gameObject.SetActive(false); return; }
            float t = Time.unscaledTime;
            if (sweep != null) sweep.localRotation = Quaternion.Euler(0f, 0f, -t * 140f);
            if (t >= nextBlink && blinks.Count > 0)
            {
                nextBlink = t + Random.Range(0.25f, 0.7f);
                GameObject b = blinks[Random.Range(0, blinks.Count)];
                if (b != null) b.SetActive(!b.activeSelf);
            }
            if (warnLight != null) warnLight.SetActive(warn && Mathf.Repeat(t, 0.5f) < 0.3f);
            // v118 양손 조종간: 조준을 돌리는 만큼 기울고 · 쏘면 방아쇠를 당기고 손잡이가 떨림
            if (grips[0] != null)
            {
                float j = fire * 1.6f;
                for (int i = 0; i < 2; i++)
                {
                    float nx = (Mathf.PerlinNoise(t * 31f, i * 7.3f) - 0.5f) * j, ny = (Mathf.PerlinNoise(i * 3.1f, t * 29f) - 0.5f) * j;
                    grips[i].localRotation = Quaternion.Euler(-stick.y * 14f + ny, 0f, -stick.x * 14f + nx);
                    if (triggers[i] != null) triggers[i].localPosition = trigRest[i] + new Vector3(0f, 0f, -0.014f * fire);
                }
            }
        }

        // v118 조준 각속도 → 조종간 기울기 (좌우 = 선회 · 앞뒤 = 고각, 150°/s에서 끝까지)
        private Transform[] grips = new Transform[2], triggers = new Transform[2];
        private Vector3[] trigRest = new Vector3[2];
        private Vector2 stick;
        private float fire;
        private Quaternion lastAim;
        private bool hasAim;

        private void Drive(Quaternion aim, bool firing)
        {
            float dt = Time.unscaledDeltaTime;
            if (Time.timeScale <= 0f) dt = 0f;
            if (hasAim && dt > 1e-4f)
            {
                Vector3 e = (Quaternion.Inverse(lastAim) * aim).eulerAngles;
                float yaw = Mathf.DeltaAngle(0f, e.y), pitch = -Mathf.DeltaAngle(0f, e.x);
                Vector2 goal = Vector2.ClampMagnitude(new Vector2(yaw, pitch) / dt / 150f, 1f);
                stick = Vector2.Lerp(stick, goal, 1f - Mathf.Exp(-12f * dt));
            }
            else if (dt > 0f) stick = Vector2.Lerp(stick, Vector2.zero, 1f - Mathf.Exp(-12f * dt));
            lastAim = aim;
            hasAim = true;
            fire = Mathf.MoveTowards(fire, firing ? 1f : 0f, dt * 10f);
        }

        // ── 만들기 ──
        private static readonly Color Frame = new Color(0.15f, 0.16f, 0.18f), Panel = new Color(0.23f, 0.24f, 0.26f), Matte = new Color(0.07f, 0.07f, 0.08f);
        private static readonly Color Gold = new Color(0.78f, 0.6f, 0.26f), ScreenCol = new Color(0.35f, 1f, 0.75f), Amber = new Color(1f, 0.72f, 0.3f);

        private static Cockpit Build(Kind k, LayoutJ layout)
        {
            var go = new GameObject(k == Kind.Fighter ? "Cockpit_Fighter" : layout != null ? "Cockpit_Turret_" + layout.code : "Cockpit_Turret");
            var c = go.AddComponent<Cockpit>();
            c.kind = k;
            c.accentMat = Emit(null, HangarModule.HeroCol, 1.6f);
            if (k == Kind.Fighter) c.BuildFighter(); else if (layout != null) c.BuildLayout(layout); else c.BuildTurret();
            ToonShading.Apply(go.transform);   // 정거장과 같은 툰 (설정이 꺼져 있으면 그대로)
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            return c;
        }

        private void BuildFighter()
        {
            Transform root = transform;
            Material frame = GB.Lit(Frame, 0.35f), panel = GB.Lit(Panel, 0.2f), matte = GB.Lit(Matte, 0.05f);
            // 계기판 몸통 (위가 조종사 쪽으로 기움) · 아래 덩어리 · 눈부심 가리개(검은 무광 턱)
            Box(root, new Vector3(0f, -0.36f, 0.76f), new Vector3(1.5f, 0.22f, 0.36f), new Vector3(-18f, 0f, 0f), panel);
            Box(root, new Vector3(0f, -0.53f, 0.62f), new Vector3(1.38f, 0.2f, 0.32f), Vector3.zero, panel);
            Box(root, new Vector3(0f, -0.225f, 0.71f), new Vector3(1.22f, 0.04f, 0.24f), new Vector3(-8f, 0f, 0f), matte);
            Box(root, new Vector3(0f, -0.245f, 0.595f), new Vector3(1.2f, 0.035f, 0.015f), Vector3.zero, accentMat);   // 가리개 끝 발광 줄
            // 화면 셋 (가운데 레이더 · 왼쪽 상태 · 오른쪽 무장) · 조종사 쪽으로 돌려 둠
            Box(root, new Vector3(-0.43f, -0.335f, 0.605f), new Vector3(0.3f, 0.21f, 0.012f), new Vector3(-18f, -24f, 0f), Emit(ScreenTex(1, ScreenCol), ScreenCol, 1.3f));
            Transform radar = Box(root, new Vector3(0f, -0.35f, 0.587f), new Vector3(0.3f, 0.22f, 0.012f), new Vector3(-18f, 0f, 0f), Emit(ScreenTex(0, ScreenCol), ScreenCol, 1.3f)).transform;
            Box(root, new Vector3(0.43f, -0.335f, 0.605f), new Vector3(0.3f, 0.21f, 0.012f), new Vector3(-18f, 24f, 0f), Emit(ScreenTex(2, Amber), Amber, 1.2f));
            // 레이더 쓸기 선 (화면 가운데를 축으로 돎)
            var piv = new GameObject("Sweep").transform;
            piv.SetParent(radar, false);
            piv.localPosition = new Vector3(0f, 0f, -0.6f);
            GB.Prim(PrimitiveType.Cube, "Line", piv, new Vector3(0f, 0.22f, 0f), new Vector3(0.025f, 0.44f, 0.5f), Emit(null, new Color(0.6f, 1f, 0.85f), 2f), default, false);
            sweep = piv;
            // 화면 테두리 (어두운 틀)
            foreach (float x in new[] { -0.43f, 0f, 0.43f })
                Box(root, new Vector3(x, -0.338f - (x == 0f ? 0.012f : 0f), 0.62f + Mathf.Abs(x) * 0.02f), new Vector3(0.34f, 0.25f, 0.02f), new Vector3(-18f, x < 0f ? -24f : x > 0f ? 24f : 0f, 0f), frame);
            // HUD 유리 (가리개 위 가운데, 연한 초록) + 받침 기둥 둘
            Box(root, new Vector3(0f, -0.125f, 0.72f), new Vector3(0.27f, 0.2f, 0.006f), new Vector3(-24f, 0f, 0f), Glass(new Color(0.4f, 1f, 0.7f, 0.1f)));
            Box(root, new Vector3(-0.14f, -0.18f, 0.71f), new Vector3(0.018f, 0.12f, 0.018f), new Vector3(-24f, 0f, 0f), frame);
            Box(root, new Vector3(0.14f, -0.18f, 0.71f), new Vector3(0.018f, 0.12f, 0.018f), new Vector3(-24f, 0f, 0f), frame);
            // 앞 유리 틀: 양옆 기둥(아래 바깥 → 위 안쪽) + 위 가로대 · 캐노피 옆 레일 (뒤로)
            Bar(root, new Vector3(-0.68f, -0.22f, 0.68f), new Vector3(-0.37f, 0.46f, 1.02f), 0.055f, frame);
            Bar(root, new Vector3(0.68f, -0.22f, 0.68f), new Vector3(0.37f, 0.46f, 1.02f), 0.055f, frame);
            Bar(root, new Vector3(-0.39f, 0.46f, 1.02f), new Vector3(0.39f, 0.46f, 1.02f), 0.05f, frame);
            Bar(root, new Vector3(-0.68f, -0.22f, 0.68f), new Vector3(-0.74f, -0.2f, -0.6f), 0.07f, frame);
            Bar(root, new Vector3(0.68f, -0.22f, 0.68f), new Vector3(0.74f, -0.2f, -0.6f), 0.07f, frame);
            // 캐노피 위 활 (머리 위 뒤쪽 · 위를 보면 보임)
            Vector3 prev = new Vector3(-0.37f, 0.46f, 1.02f);
            for (int i = 1; i <= 4; i++)
            {
                float a = i / 4f;
                Vector3 p = new Vector3(-Mathf.Lerp(0.37f, 0.62f, a), Mathf.Lerp(0.46f, 0.6f, Mathf.Sin(a * Mathf.PI * 0.5f)), Mathf.Lerp(1.02f, 0.1f, a));
                Bar(root, prev, p, 0.045f, frame);
                Bar(root, new Vector3(-prev.x, prev.y, prev.z), new Vector3(-p.x, p.y, p.z), 0.045f, frame);
                prev = p;
            }
            // 옆 콘솔 (스로틀 · 버튼) · 깜빡이는 작은 불빛
            Box(root, new Vector3(-0.66f, -0.5f, 0.1f), new Vector3(0.3f, 0.12f, 0.8f), new Vector3(0f, 0f, 8f), panel);
            Box(root, new Vector3(0.66f, -0.5f, 0.1f), new Vector3(0.3f, 0.12f, 0.8f), new Vector3(0f, 0f, -8f), panel);
            Box(root, new Vector3(-0.58f, -0.38f, 0.22f), new Vector3(0.05f, 0.14f, 0.06f), new Vector3(-10f, 0f, 8f), frame);   // 스로틀
            Box(root, new Vector3(-0.58f, -0.31f, 0.23f), new Vector3(0.07f, 0.04f, 0.09f), new Vector3(-10f, 0f, 8f), accentMat);
            Material green = Emit(null, new Color(0.4f, 1f, 0.5f), 1.6f), amber = Emit(null, Amber, 1.6f), red = Emit(null, new Color(1f, 0.25f, 0.2f), 2f);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = new Vector3(s * (0.6f + (i % 2) * 0.07f), -0.435f, 0.42f - i * 0.09f);
                    GameObject b = Box(root, p, new Vector3(0.035f, 0.012f, 0.035f), new Vector3(0f, 0f, s < 0 ? 8f : -8f), i % 3 == 0 ? amber : green);
                    if (i % 2 == 0) blinks.Add(b);
                }
            // 경고등 (가리개 위 오른쪽) — 위험하면 깜빡임
            warnLight = Box(root, new Vector3(0.36f, -0.195f, 0.68f), new Vector3(0.09f, 0.03f, 0.04f), new Vector3(-8f, 0f, 0f), red);
            warnLight.SetActive(false);
        }

        private void BuildTurret()
        {
            Transform root = transform;
            Material gold = GB.Lit(Gold, 0.7f), frame = GB.Lit(Frame, 0.35f), panel = GB.Lit(Panel, 0.2f);
            gold.SetFloat("_Metallic", 0.8f);
            // 금빛 바이저 테두리: 타원 (가로 0.7 · 세로 0.44) · 마디 18개 · 앞 0.78m
            const int seg = 18;
            Vector3 P(int i) { float a = i * Mathf.PI * 2f / seg; return new Vector3(Mathf.Cos(a) * 0.7f, Mathf.Sin(a) * 0.44f - 0.02f, 0.78f - Mathf.Abs(Mathf.Sin(a)) * 0.06f); }
            for (int i = 0; i < seg; i++) Bar(root, P(i), P(i + 1), 0.07f, gold);
            // 바이저 바깥 껍데기 (틀 뒤로 짧게 · 테두리가 두꺼워 보이게)
            for (int i = 0; i < seg; i += 2) Bar(root, P(i), P(i) * 1.18f + new Vector3(0f, 0f, -0.25f), 0.06f, frame);
            // 아래 콘솔 + 화면 둘 + 조준경 유리
            Box(root, new Vector3(0f, -0.3f, 0.64f), new Vector3(0.95f, 0.13f, 0.3f), new Vector3(-26f, 0f, 0f), panel);
            Box(root, new Vector3(0f, -0.225f, 0.7f), new Vector3(0.9f, 0.03f, 0.08f), new Vector3(-10f, 0f, 0f), accentMat);
            Box(root, new Vector3(-0.27f, -0.21f, 0.55f), new Vector3(0.22f, 0.13f, 0.01f), new Vector3(-26f, -18f, 0f), Emit(ScreenTex(2, Amber), Amber, 1.2f));
            Transform radar = Box(root, new Vector3(0.27f, -0.21f, 0.55f), new Vector3(0.22f, 0.13f, 0.01f), new Vector3(-26f, 18f, 0f), Emit(ScreenTex(0, ScreenCol), ScreenCol, 1.3f)).transform;
            var piv = new GameObject("Sweep").transform;
            piv.SetParent(radar, false);
            piv.localPosition = new Vector3(0f, 0f, -0.6f);
            GB.Prim(PrimitiveType.Cube, "Line", piv, new Vector3(0f, 0.22f, 0f), new Vector3(0.025f, 0.44f, 0.5f), Emit(null, new Color(0.6f, 1f, 0.85f), 2f), default, false);
            sweep = piv;
            Box(root, new Vector3(0f, -0.1f, 0.64f), new Vector3(0.2f, 0.15f, 0.006f), new Vector3(-20f, 0f, 0f), Glass(new Color(1f, 0.7f, 0.35f, 0.09f)));
            Box(root, new Vector3(0f, -0.18f, 0.64f), new Vector3(0.22f, 0.02f, 0.03f), new Vector3(-20f, 0f, 0f), frame);
            // 양손 손잡이 (아래 양옆, 위 끝 포인트 색)
            for (int s = -1; s <= 1; s += 2)
            {
                Box(root, new Vector3(s * 0.38f, -0.33f, 0.45f), new Vector3(0.05f, 0.17f, 0.05f), new Vector3(-15f, 0f, s * -6f), frame);
                Box(root, new Vector3(s * 0.38f, -0.245f, 0.47f), new Vector3(0.055f, 0.03f, 0.06f), new Vector3(-15f, 0f, s * -6f), accentMat);
            }
            Material green = Emit(null, new Color(0.4f, 1f, 0.5f), 1.6f), red = Emit(null, new Color(1f, 0.25f, 0.2f), 2f);
            for (int i = 0; i < 5; i++)
            {
                GameObject b = Box(root, new Vector3(-0.2f + i * 0.1f, -0.25f, 0.6f), new Vector3(0.03f, 0.01f, 0.03f), new Vector3(-26f, 0f, 0f), green);
                if (i % 2 == 0) blinks.Add(b);
            }
            warnLight = Box(root, new Vector3(0f, -0.215f, 0.62f), new Vector3(0.1f, 0.025f, 0.035f), new Vector3(-26f, 0f, 0f), red);
            warnLight.SetActive(false);
        }

        // ── v118 대형 포탑: 배치 파일대로 (캐노피 껍데기 · 창틀 · 상자들) ──
        private static readonly Color HullCol = new Color(0.2f, 0.21f, 0.23f), Suit = new Color(0.36f, 0.38f, 0.33f), Glove = new Color(0.17f, 0.14f, 0.12f), Pad = new Color(0.22f, 0.23f, 0.22f);

        private void BuildLayout(LayoutJ j)
        {
            Transform root = transform;
            Material frame = GB.Lit(Frame, 0.3f), hull = GB.Lit(HullCol, 0.25f), panel = GB.Lit(Panel, 0.2f), matte = GB.Lit(Matte, 0.05f);
            Material suit = GB.Lit(Suit, 0.1f), glove = GB.Lit(Glove, 0.2f), pad = GB.Lit(Pad, 0.1f);
            Material green = Emit(null, new Color(0.4f, 1f, 0.5f), 1.6f), amber = Emit(null, Amber, 1.6f), red = Emit(null, new Color(1f, 0.25f, 0.2f), 2f);
            // 캐노피 껍데기: 틀(안쪽 면) + 유리 (안쪽을 보게 감김 · 혹시 몰라 틀은 양면)
            Material shellMat = GB.Lit(Frame, 0.3f);
            if (shellMat.HasProperty("_Cull")) shellMat.SetFloat("_Cull", 0f);
            var shell = new GameObject("Shell", typeof(MeshFilter), typeof(MeshRenderer));
            shell.transform.SetParent(root, false);
            shell.GetComponent<MeshFilter>().sharedMesh = ShellMesh(j.shell);
            shell.GetComponent<MeshRenderer>().sharedMaterials = new[] { shellMat, Glass(new Color(1f, 0.62f, 0.3f, 0.035f)) };
            // 창틀 막대
            if (j.struts != null)
                foreach (StrutJ s in j.struts)
                    if (s != null && s.a != null && s.b != null) Bar(root, V3(s.a, 0), V3(s.b, 0), Mathf.Max(0.02f, s.t), frame);
            // 양손 조종간 축
            for (int i = 0; i < 2; i++)
            {
                grips[i] = new GameObject(i == 0 ? "GripL" : "GripR").transform;
                grips[i].SetParent(root, false);
                grips[i].localPosition = V3(i == 0 ? j.gripL : j.gripR, 0);
            }
            var screens = new Dictionary<string, Material>();
            int blinkPick = 0;
            foreach (BoxJ b in j.boxes)
            {
                if (b == null || b.p == null || b.s == null) continue;
                Material m;
                switch (b.m)
                {
                    case "hull": m = hull; break;
                    case "rubber": m = matte; break;
                    case "accent": m = accentMat; break;
                    case "suit": m = suit; break;
                    case "glove": m = glove; break;
                    case "pad": m = pad; break;
                    case "green": m = green; break;
                    case "amber": m = amber; break;
                    case "red": m = red; break;
                    case "glass": m = Glass(new Color(0.4f, 1f, 0.7f, 0.1f)); break;
                    case "screen0": case "screen1": case "screen2":
                        if (!screens.TryGetValue(b.m, out m))
                        {
                            int type = b.m[6] - '0';
                            Color sc = type == 2 ? Amber : ScreenCol;
                            m = Emit(ScreenTex(type, sc), sc, type == 2 ? 1.2f : 1.3f);
                            screens[b.m] = m;
                        }
                        break;
                    default: m = panel; break;
                }
                string name = b.n ?? "Part";
                Transform parent = root;
                int slash = name.IndexOf('/');
                if (slash > 0) parent = name.StartsWith("GripL") ? grips[0] : grips[1];
                GameObject go = Box(parent, V3(b.p, 0), V3(b.s, 0), b.e != null ? V3(b.e, 0) : Vector3.zero, m);
                go.name = slash > 0 ? name.Substring(slash + 1) : name;
                if (name == "Warn") { warnLight = go; go.SetActive(false); }
                else if (b.m == "screen0")
                {
                    // 레이더 쓸기 선 (화면 가운데를 축으로 돎)
                    var piv = new GameObject("Sweep").transform;
                    piv.SetParent(go.transform, false);
                    piv.localPosition = new Vector3(0f, 0f, -0.6f);
                    GB.Prim(PrimitiveType.Cube, "Line", piv, new Vector3(0f, 0.22f, 0f), new Vector3(0.025f, 0.44f, 0.5f), Emit(null, new Color(0.6f, 1f, 0.85f), 2f), default, false);
                    sweep = piv;
                }
                else if ((b.m == "green" || b.m == "amber") && (name.StartsWith("Btn") || name.StartsWith("Side")) && blinkPick++ % 2 == 0) blinks.Add(go);   // 버튼 절반은 깜빡임
                if (slash > 0 && name.EndsWith("/Trigger"))
                {
                    int gi = name.StartsWith("GripL") ? 0 : 1;
                    triggers[gi] = go.transform;
                    trigRest[gi] = go.transform.localPosition;
                }
            }
        }

        // 캐노피 껍데기 (면마다 평평한 법선 · 툰 · 0번 = 틀 · 1번 = 유리)
        private static Mesh ShellMesh(ShellJ s)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var subs = new[] { new List<int>(), new List<int>() };
            int[][] src = { s.frame ?? new int[0], s.glass ?? new int[0] };
            for (int k = 0; k < 2; k++)
                for (int i = 0; i + 2 < src[k].Length; i += 3)
                {
                    Vector3 a = V3(s.v, src[k][i]), b = V3(s.v, src[k][i + 1]), c = V3(s.v, src[k][i + 2]);
                    Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                    int o = verts.Count;
                    verts.Add(a); verts.Add(b); verts.Add(c);
                    norms.Add(n); norms.Add(n); norms.Add(n);
                    subs[k].Add(o); subs[k].Add(o + 1); subs[k].Add(o + 2);
                }
            var mesh = new Mesh { name = "CockpitShell" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(subs[0], 0);
            mesh.SetTriangles(subs[1], 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ── 도우미 ──
        private static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Vector3 euler, Material m)
            => GB.Prim(PrimitiveType.Cube, "Part", parent, pos, size, m, euler, false);

        // a → b 막대 (단면 thick)
        private static GameObject Bar(Transform parent, Vector3 a, Vector3 b, float thick, Material m)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return null;
            GameObject g = GB.Prim(PrimitiveType.Cube, "Bar", parent, (a + b) * 0.5f, new Vector3(thick, thick, len + thick * 0.5f), m, default, false);
            g.transform.localRotation = Quaternion.LookRotation(d / len, Mathf.Abs(d.y / len) > 0.95f ? Vector3.forward : Vector3.up);
            return g;
        }

        // 빛나는 재질 (화면 · 버튼): Lit + 발광 (tex가 있으면 그 무늬로)
        private static Material Emit(Texture2D tex, Color c, float k)
        {
            Material m = GB.Lit(c * 0.15f, 0.4f);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); m.SetColor("_BaseColor", Color.white * 0.2f); }
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * k);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        // 유리 (아주 연하게 더함)
        private static Material Glass(Color c)
        {
            Material m = new Material(FxKit.AddFlat);
            m.SetColor("_Color", c);
            if (m.HasProperty("_Raw")) m.SetFloat("_Raw", 1f);   // v112 이펙트는 점 디더지만 유리는 옅은 막 그대로
            return m;
        }

        // 화면 무늬 (도트 64×40): 0 = 레이더 (동심원 · 십자 · 점) · 1 = 상태 (막대 · 글자 줄) · 2 = 무장 (칸 · 숫자 같은 덩어리)
        private static Texture2D ScreenTex(int type, Color c)
        {
            const int w = 64, h = 40;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "CockpitScreen" + type, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Color bg = new Color(0.02f, 0.05f, 0.04f), on = Color.white, dim = new Color(0.35f, 0.35f, 0.35f);
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            void Set(int x, int y, Color col) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = col; }
            var rnd = new System.Random(110 + type);
            if (type == 0)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = x - w * 0.5f + 0.5f, dy = y - h * 0.5f + 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (Mathf.Abs(r - 18f) < 0.6f || Mathf.Abs(r - 12f) < 0.5f || Mathf.Abs(r - 6f) < 0.5f) Set(x, y, dim);
                        if ((x == w / 2 || y == h / 2) && r < 19f) Set(x, y, dim);
                    }
                for (int i = 0; i < 6; i++) { int x = rnd.Next(14, 50), y = rnd.Next(4, 36); Set(x, y, on); Set(x + 1, y, on); Set(x, y + 1, on); }
            }
            else if (type == 1)
            {
                for (int row = 0; row < 6; row++)
                {
                    int y = h - 5 - row * 6, len = rnd.Next(12, 40);
                    for (int x = 4; x < 4 + len; x++) { Set(x, y, row == 0 ? on : dim); Set(x, y - 1, row == 0 ? on : dim); }
                    for (int k = 0; k < 4; k++) { int x = 46 + k * 4; Set(x, y, on); Set(x + 1, y, on); Set(x, y - 1, on); }
                }
            }
            else
            {
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x0 = 4 + i * 15, y0 = 6 + j * 16;
                        for (int x = x0; x < x0 + 12; x++) { Set(x, y0, dim); Set(x, y0 + 11, dim); }
                        for (int y = y0; y < y0 + 12; y++) { Set(x0, y, dim); Set(x0 + 11, y, dim); }
                        if (rnd.Next(3) > 0) for (int x = x0 + 3; x < x0 + 9; x++) for (int y = y0 + 3; y < y0 + 9; y++) Set(x, y, on);
                    }
            }
            for (int i = 0; i < px.Length; i++) px[i] = new Color(px[i].r * (px[i] == bg ? 1f : c.r), px[i].g * (px[i] == bg ? 1f : c.g), px[i].b * (px[i] == bg ? 1f : c.b), 1f);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }
    }
}
