using UnityEngine;

namespace ProjectN
{
    // ── v229 1인칭 총 동작 (사용자 12-26: "장전할 때 총이 아래를 봐서 안 보인다 → 옆으로 돌리거나 위로 들어서 · 절도 있고 찰지게" · "콜오브듀티처럼 I = 살펴보기") ──
    //  v233 재장전 (사용자 12-26 22:47: "화면 전체를 가릴 정도 · 배속을 건 것 같다 · 너무 과하게 절도 있다 · 총 전체를 휙휙 돌릴 필요 없다"):
    //   총은 든 자리에서 한 번만 살짝 기울여 두고, 손과 탄창이 움직임 (P-12가 본보기). 모든 움직임은 천천히 떠나 천천히 닿고(Glide), 시간은 재장전 길이에 비례. 조준점 둘레는 비워 둘 것
    //  v234 (사용자 12-27: "가리는 문제는 없어졌는데 장전이 좀 밋밋해졌다"): 자세와 속도는 그대로 두고 닿는 순간만 살림 = 힘주기 전 예비 동작 · 툭 받치는 반동(Thump) · 탄창을 던져 버림 · 약실의 김. 살보(Pod)는 v233 그대로 ("잘 만들어줬어")
    //   끝나고 0.26초(Tail)는 쏠 수 있는 채로 마저 돌아옴
    //  여기는 셈만 함 (Vector3·Mathf) → 자세는 OrbitCamera, 소리는 TetherPlayer가 같은 박자표(Beats)를 보고 냄
    //  좌표: P·E·Roll = 든 자세에 더하는 값 (카메라 기준) · Mag·손 자리 = 총 모델 기준 · E.x + = 총구 아래 · E.y − = 총구 왼쪽(총 왼쪽 면이 보임) · Roll + = 위가 왼쪽으로(오른쪽 면이 보임)
    //  P-12(WP10)는 예전 동작 그대로 (사용자: 그대로 둘 것) → OrbitCamera의 옛 코드
    public enum GunAct { None, Mag, Rock, Slide, Sniper, Drum, Wheel, Cell, Pod, Old }
    public enum GunCue { Lift, Out, Dump, In, Push, Open, Close, Whirl, Pull, Release, Charge, Slap, Down, Grab, Touch }

    public struct GunBeat
    {
        public float T; public GunCue C;
        public GunBeat(float t, GunCue c) { T = t; C = c; }
    }

    // 총마다 다른 자리 (모델 좌표, m)
    public struct GunRig
    {
        public GunAct Act;
        public Vector3 Grip, Mag, Down, Hand, Eject, Muzzle, Mid;   // 손잡이 위 · 탄창 자리 · 탄창이 빠지는 쪽 · 왼손 받침 · 탄피 구멍 · 총구 · 모델 가운데
        public float Len;          // 모델 길이
        public bool HasMag, HasBolt, HasPop, LongMag;
    }

    public struct GunPose
    {
        public Vector3 P, E; public float Roll;
        public float Abs;                          // 살펴보기: 1 = 화면 가운데 기준 (든 자세를 덮음)
        public Vector3 MagO, MagE; public bool MagHide;   // 탄창 옮김 · 돌림
        public Vector3 L; public float LW;         // 왼손 자리 (총 모델 기준) · 무게
        public Vector3 LV; public float LVW;       // 왼손 자리 (카메라 기준) · 무게 — 화면 밖으로 치울 때
        public Vector3 R; public float RW;         // 오른손 (장전손잡이)
        public float Bolt, Spin, Glow, Pop;        // 노리쇠(와 장전손잡이) 뒤로 0~1 · 드럼 돌림(도) · 빛 · 접는 조준기
        public float Tip;                          // 왼손을 손끝으로 (1 = 손목 쪽으로 물러남 → 손이 총을 덜 가림)

        public static GunPose Lerp(in GunPose a, in GunPose b, float t)
        {
            t = Mathf.Clamp01(t);
            GunPose o = b;
            o.P = Vector3.Lerp(a.P, b.P, t); o.E = Vector3.Lerp(a.E, b.E, t); o.Roll = Mathf.Lerp(a.Roll, b.Roll, t); o.Abs = Mathf.Lerp(a.Abs, b.Abs, t);
            if (!b.MagHide && !a.MagHide) { o.MagO = Vector3.Lerp(a.MagO, b.MagO, t); o.MagE = Vector3.Lerp(a.MagE, b.MagE, t); }
            o.L = a.LW <= 0.001f ? b.L : b.LW <= 0.001f ? a.L : Vector3.Lerp(a.L, b.L, t); o.LW = Mathf.Lerp(a.LW, b.LW, t);
            o.LV = a.LVW <= 0.001f ? b.LV : b.LVW <= 0.001f ? a.LV : Vector3.Lerp(a.LV, b.LV, t); o.LVW = Mathf.Lerp(a.LVW, b.LVW, t);
            o.R = a.RW <= 0.001f ? b.R : b.RW <= 0.001f ? a.R : Vector3.Lerp(a.R, b.R, t); o.RW = Mathf.Lerp(a.RW, b.RW, t);
            o.Bolt = Mathf.Lerp(a.Bolt, b.Bolt, t); o.Glow = Mathf.Lerp(a.Glow, b.Glow, t); o.Pop = Mathf.Lerp(a.Pop, b.Pop, t); o.Tip = Mathf.Lerp(a.Tip, b.Tip, t);
            return o;
        }
    }

    public static class GunMoves
    {
        // ── 랜서의 장전손잡이 ── v234 바렛처럼 노리쇠에 붙은 옆 레버 (돌지 않고 앞뒤로만 · 사용자 12-27: 볼트액션 디테일이 어색함)
        public const float BoltTravel = 0.092f;
        public static readonly Vector3 KnobAt = new Vector3(0.0655f, -0.005f, 0.353f);   // n09_lancer 손가락 거는 판 (총 모델 기준 · 축 = 총열)
        // 쏜 뒤 한 번 (초 · 1.39초 간격 기준 → 연사가 빨라지면 같이 줄어듦): 잡음 → 끝까지 당김 → 놓으면 용수철로 쾅
        public const float CycleBase = 1.39f;
        public static readonly GunBeat[] Cycle = { new GunBeat(0.26f, GunCue.Lift), new GunBeat(0.44f, GunCue.Grab), new GunBeat(0.52f, GunCue.Pull), new GunBeat(0.79f, GunCue.Release) };   // Release = 손을 놓는 때 → RackFwd 뒤에 앞에 박힘
        public const float CycleAimOut = 0.2f, CycleAimIn = 1.08f;   // 이 사이는 조준이 풀림

        // ── 재장전 박자 (0~1) ──
        public const float Tail = 0.26f;   // 끝난 뒤 제자리로 마저 돌아오는 시간 (초)
        private static readonly GunBeat[] none = new GunBeat[0];
        private static readonly GunBeat[] magB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.14f, GunCue.Grab), new GunBeat(0.19f, GunCue.Out), new GunBeat(0.585f, GunCue.Touch), new GunBeat(0.65f, GunCue.In), new GunBeat(0.81f, GunCue.Slap), new GunBeat(0.87f, GunCue.Down) };
        private static readonly GunBeat[] rockB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.12f, GunCue.Grab), new GunBeat(0.16f, GunCue.Out), new GunBeat(0.54f, GunCue.Touch), new GunBeat(0.6f, GunCue.In), new GunBeat(0.77f, GunCue.Pull), new GunBeat(0.86f, GunCue.Release), new GunBeat(0.9f, GunCue.Down) };
        private static readonly GunBeat[] slideB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.15f, GunCue.Out), new GunBeat(0.555f, GunCue.Touch), new GunBeat(0.61f, GunCue.In), new GunBeat(0.77f, GunCue.Pull), new GunBeat(0.86f, GunCue.Release), new GunBeat(0.9f, GunCue.Down) };
        private static readonly GunBeat[] sniperB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.125f, GunCue.Grab), new GunBeat(0.165f, GunCue.Out), new GunBeat(0.47f, GunCue.Touch), new GunBeat(0.53f, GunCue.In), new GunBeat(0.74f, GunCue.Pull), new GunBeat(0.835f, GunCue.Release), new GunBeat(0.91f, GunCue.Down) };
        private static readonly GunBeat[] drumB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.15f, GunCue.Open), new GunBeat(0.28f, GunCue.Dump), new GunBeat(0.56f, GunCue.In), new GunBeat(0.7f, GunCue.Close), new GunBeat(0.72f, GunCue.Whirl), new GunBeat(0.87f, GunCue.Release), new GunBeat(0.91f, GunCue.Down) };
        private static readonly GunBeat[] wheelB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.15f, GunCue.Open), new GunBeat(0.29f, GunCue.Dump), new GunBeat(0.62f, GunCue.In), new GunBeat(0.79f, GunCue.Close), new GunBeat(0.81f, GunCue.Whirl), new GunBeat(0.88f, GunCue.Down) };
        private static readonly GunBeat[] cellB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.18f, GunCue.Out), new GunBeat(0.575f, GunCue.Touch), new GunBeat(0.64f, GunCue.In), new GunBeat(0.77f, GunCue.Charge), new GunBeat(0.87f, GunCue.Down) };
        private static readonly GunBeat[] podB = { new GunBeat(0f, GunCue.Lift), new GunBeat(0.15f, GunCue.Open), new GunBeat(0.21f, GunCue.Out), new GunBeat(0.72f, GunCue.In), new GunBeat(0.83f, GunCue.Close), new GunBeat(0.86f, GunCue.Charge), new GunBeat(0.9f, GunCue.Down) };

        // 무기 → 동작 갈래 (TetherPlayer는 모델을 모르므로 코드로)
        public static GunAct ActOf(string code)
        {
            switch (code)
            {
                case "WP10": return GunAct.Old;
                case "WP27": return GunAct.Sniper;
                case "WP11": case "WP24": return GunAct.Pod;
                case "WP16": case "WP22": return GunAct.Wheel;
                case "WP02": return GunAct.Drum;
                case "WP03": case "WP23": return GunAct.Cell;
                case "WP05": case "WP15": return GunAct.Slide;
                case "WP06": case "WP09": case "WP12": case "WP21": return GunAct.Rock;   // WP14는 1초라 장전 손잡이까지 당기면 배속처럼 보임 → 탄창만
                case "WP04": case "WP17": return GunAct.None;
                default: return GunAct.Mag;
            }
        }

        public static GunBeat[] Beats(GunAct a)
        {
            switch (a)
            {
                case GunAct.Mag: return magB; case GunAct.Rock: return rockB; case GunAct.Slide: return slideB; case GunAct.Sniper: return sniperB;
                case GunAct.Drum: return drumB; case GunAct.Wheel: return wheelB; case GunAct.Cell: return cellB; case GunAct.Pod: return podB; default: return none;
            }
        }

        // 그 박자의 시각 (0~1) · 없으면 -1
        public static float At(GunBeat[] b, GunCue c) { foreach (GunBeat q in b) if (q.C == c) return q.T; return -1f; }

        // ── 움직임 곡선 ──
        // 확 갔다가 조금 넘치고 돌아옴 (사람이 힘을 줘 멈추는 느낌)
        public static float Snap(float x, float over = 1.25f) { x = Mathf.Clamp01(x) - 1f; return 1f + (over + 1f) * x * x * x + over * x * x; }
        // 처음부터 빠르게 → 딱
        public static float Cut(float x) { x = 1f - Mathf.Clamp01(x); return 1f - x * x * x; }
        // 천천히 → 확 (박아 넣기)
        public static float Slam(float x) { x = Mathf.Clamp01(x); return x * x * x; }
        public static float Soft(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        // 때린 자국: 확 올랐다가 사라짐 (t = 때린 뒤 초)
        private static float Hit(float t, float len) { if (t <= 0f || t >= len) return 0f; float u = t / len; return u < 0.18f ? u / 0.18f : (1f - (u - 0.18f) / 0.82f) * (1f - (u - 0.18f) / 0.82f); }

        // v233 천천히 떠나 천천히 닿음 (멈춘 데서 시작해 멈춘 데로 — 겹쳐 이어도 안 끊김)
        public static float Glide(float x) { x = Mathf.Clamp01(x); return x * x * x * (10f + x * (6f * x - 15f)); }
        // 밀어 넣기: 천천히 떠나 닿을 때 가장 빠름
        private static float Press(float x) { x = Mathf.Clamp01(x); return x * x; }

        // v234 닿는 순간의 반동: 툭 밀렸다가(0.04초) 반대로 살짝 넘어가며 가라앉음 (0.3초) — 자세에 더함
        private static void Thump(ref GunPose o, float t, float at, Vector3 p, Vector3 e, float roll)
        {
            float x = t - at;
            if (x <= 0f || x > 0.6f) return;
            float k = 2.26f * Mathf.Exp(-x / 0.075f) * Mathf.Sin(x * 20.9f);
            o.P += p * k; o.E += e * k; o.Roll += roll * k;
        }
        // 제자리로: 살짝 지나쳤다가 어깨에 붙음
        private static float Land(float x) { float u = Mathf.Clamp01((x - 0.5f) / 0.5f), q = Mathf.Sin(Mathf.PI * u); return Glide(x) + 0.09f * q * q; }

        // 자세 하나로 옮겨 감: at초부터 dur초
        private static void Go(ref GunPose o, float t, float at, float dur, Vector3 p, Vector3 e, float roll)
        {
            if (t <= at) return;
            float k = Glide((t - at) / dur);
            o.P = Vector3.Lerp(o.P, p, k); o.E = Vector3.Lerp(o.E, e, k); o.Roll = Mathf.Lerp(o.Roll, roll, k);
        }
        // 왼손을 한 자리로 (총 모델 기준) · w = 도착했을 때 무게
        private static void HandTo(ref GunPose o, float t, float at, float dur, Vector3 to, float w = 1f)
        {
            if (t <= at) return;
            float k = Glide((t - at) / dur);
            o.L = o.LW <= 0.001f ? to : Vector3.Lerp(o.L, to, k);
            o.LW = Mathf.Lerp(o.LW, w, k);
        }
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ── 재장전 ── r = 0~1 (넘어가면 Tail 동안 마저 돌아옴) · D = 걸리는 시간(초)
        public static GunPose Reload(in GunRig s, float r, float D)
        {
            var o = new GunPose();
            float t = r * D;
            switch (s.Act)
            {
                case GunAct.Mag: MagChange(ref o, s, t, D, false); break;
                case GunAct.Rock: MagChange(ref o, s, t, D, true); break;
                case GunAct.Slide: Pistol(ref o, s, t, D); break;
                case GunAct.Sniper: Sniper(ref o, s, t, D); break;
                case GunAct.Drum: DrumLoad(ref o, s, t, D); break;
                case GunAct.Wheel: WheelLoad(ref o, s, t, D); break;
                case GunAct.Cell: CellLoad(ref o, s, t, D); break;
                case GunAct.Pod: PodLoad(ref o, s, t, D); break;
                default: return o;
            }
            GunBeat[] b = Beats(s.Act);
            float end = b[b.Length - 1].T * D;
            if (t > end)
            {
                float k = 1f - (s.Act == GunAct.Pod ? Glide((t - end) / (D - end + Tail)) : Land((t - end) / (D - end + Tail))), h = 1f - Glide((t - end) / (D - end + Tail * 0.7f));
                o.P *= k; o.E *= k; o.Roll *= k;
                o.LW *= h; o.RW *= h;
            }
            return o;
        }

        // 왼쪽 면과 탄창이 보일 만큼만 기울인 자세
        private static readonly Vector3 AP0 = new Vector3(-0.044f, 0.055f, 0.075f), AE = new Vector3(-9f, -20f, 0f);
        private const float ARoll = -20f;
        // 긴 총은 덜 들어 올림 (조준점 둘레를 안 가리게): 모델 길이 0.72m = 그대로 → 0.98m = 0.3
        private static float Lift(in GunRig s) => Mathf.Lerp(1f, 0.3f, (s.Len - 0.72f) / 0.26f);
        private static Vector3 Up(Vector3 p, float k) => new Vector3(p.x * (0.3f + 0.7f * k), p.y * k - 0.022f * Mathf.Clamp01(1.3f - 1.4f * k), p.z);   // 큰 총은 반동에 들릴 몫까지 더 낮게

        // 탄창을 빼서 놓아 보냄 → 새 탄창을 들고 올라옴 → 맞대고 밀어 넣음 · 손도 같이 (tOut~tIn 초)
        private static void SwapMag(ref GunPose o, in GunRig s, float t, float D, float tOut, float tIn, Vector3 palm, float swing, float grab)
        {
            Vector3 dn = s.Down;
            float len = dn.z < -0.3f ? 0.085f : 0.13f;   // 뒤로 빠지는 탄창은 눈앞까지 오지 않게
            Vector3 far = V(-0.17f, -0.27f, 0.08f);      // 화면 밖 왼쪽 아래 (허리춤) — 너무 깊이 내려가면 빈 총만 보이는 시간이 길어 밋밋함
            float pull = 0.1f * D, tUp = Mathf.Max(tIn - 0.29f * D, tOut + pull + 0.075f * D), tHold = tIn - 0.065f * D;
            HandTo(ref o, t, tOut - grab, grab * 0.94f, s.Mag + palm);
            if (t >= tOut && t < tOut + pull)
            {
                float x = (t - tOut) / pull, k = Press(x) * 0.45f + Glide(x) * 0.55f, f = Press(Mathf.Clamp01((x - 0.45f) / 0.55f));   // 뽑은 뒤 손목을 돌려 왼쪽으로 던짐
                o.MagO = dn * (len * k) + V(-0.02f * k - 0.05f * f, 0f, 0.01f * f); o.MagE = V(swing * k - 10f * f, 0f, 7f * k + 26f * f);
                o.L = s.Mag + palm + o.MagO;
            }
            else if (t >= tOut + pull && t < tIn)
            {
                o.L = s.Mag + palm + dn * len + V(-0.07f, 0f, 0.01f);
                HandTo(ref o, t, tOut + pull, Mathf.Max(0.04f, tUp - tOut - pull), s.Mag + palm + far);
                o.MagHide = t < tUp;
                if (!o.MagHide)
                {
                    float k = Glide((t - tUp) / (tHold - tUp + 0.02f * D));
                    Vector3 hold = dn * 0.05f + (swing != 0f ? V(0f, 0f, 0.014f) : V(-0.004f, 0f, 0f));
                    o.MagO = Vector3.Lerp(far, hold, k);
                    o.MagE = Vector3.Lerp(V(swing * 1.6f - 26f, 8f, 48f), V(swing * 0.8f, 0f, 5f), Glide((t - tUp) / (tHold - tUp + 0.02f * D) * 0.92f));   // 비스듬히 들고 와 맞대기 직전에 세움
                    if (t > tHold) { float q = Press((t - tHold) / (tIn - tHold)); o.MagO = Vector3.Lerp(o.MagO, Vector3.zero, q); o.MagE = Vector3.Lerp(o.MagE, Vector3.zero, q); }
                    o.L = s.Mag + palm + o.MagO; o.LW = 1f;
                }
            }
            else if (t >= tIn) { o.L = s.Mag + palm - dn * (0.012f * Mathf.Exp(-(t - tIn) / 0.05f) * Mathf.Clamp01((t - tIn) / 0.02f)); o.LW = 1f; }   // 손바닥으로 끝까지 눌러 줌
        }

        // 탄창식: 살짝 기울임 → 탄창을 뽑아 버림 → 새 탄창을 밀어 넣음 → 노리쇠 멈치를 누름 (AK식은 오른손으로 장전 손잡이를 당겼다 놓음)
        private static void MagChange(ref GunPose o, in GunRig s, float t, float D, bool rock)
        {
            GunBeat[] bt = rock ? rockB : magB;
            float tOut = At(bt, GunCue.Out) * D, tIn = At(bt, GunCue.In) * D, big = s.LongMag ? 1f : 0f;
            Vector3 AP = Up(AP0, Lift(s));
            if (Mathf.Abs(s.Mag.z - s.Grip.z) < 0.05f && s.Mag.y < s.Grip.y) AP += V(0f, 0.028f, 0.03f);   // 탄창이 손잡이 속 (릴레이): 손잡이 바닥까지 보이게
            Go(ref o, t, 0f, 0.15f * D, AP, AE, ARoll + 2f);
            Go(ref o, t, tOut - 0.05f * D, 0.05f * D, AP + V(0f, 0.005f, 0f), AE + V(-2f, 0f, 0f), ARoll + 5f);           // 예비: 손 쪽으로 살짝 들었다가
            Go(ref o, t, tOut, 0.085f * D, AP + V(-0.004f, -0.011f, 0f), AE + V(4f, 1f, 0f), ARoll - 7f);                 // 뽑는 힘에 확 끌려감
            Go(ref o, t, tOut + 0.1f * D, 0.23f * D, AP + V(-0.003f, 0.007f, 0f), AE + V(-4f, -3f, 0f), ARoll - 9f);      // 탄창 구멍을 보이며 기다림
            Go(ref o, t, tIn - 0.07f * D, 0.055f * D, AP + V(0f, -0.004f, 0f), AE + V(-1f, -1f, 0f), ARoll - 5f);         // 새 탄창을 마중
            Go(ref o, t, tIn, 0.1f * D, AP + V(0.002f, 0.008f, 0f), AE + V(-4f, 1f, 0f), ARoll + 2f);                     // 박히며 들림
            Thump(ref o, t, tOut, V(-0.003f, -0.008f, 0f), V(2.4f, 0f, 0f), -4f);
            Thump(ref o, t, tIn - 0.065f * D, V(0f, 0.003f, 0f), V(-0.9f, 0f, 0f), 1.4f);
            Thump(ref o, t, tIn, V(0.002f, 0.014f, 0f), V(-3.4f, 1f, 0f), 4.5f);
            SwapMag(ref o, s, t, D, tOut, tIn, s.Down * (0.075f + 0.02f * big) + V(-0.022f, 0f, 0f), rock ? -20f : 0f, 0.16f * D);
            if (rock) Charging(ref o, s, t, D, tIn);
            else
            {
                float tS = At(magB, GunCue.Slap) * D;
                Vector3 side = V(-0.034f, s.Eject.y - 0.004f, s.Eject.z - 0.045f);
                HandTo(ref o, t, tIn + 0.03f * D, tS - tIn - 0.06f * D, side + V(-0.03f, 0.004f, 0f));
                if (t > tS - 0.03f * D) o.L = Vector3.Lerp(o.L, side, Glide((t - tS + 0.03f * D) / (0.03f * D)));
                Go(ref o, t, tS - 0.06f * D, 0.05f * D, AP + V(-0.004f, 0.006f, 0f), AE + V(-3f, -2f, 0f), ARoll - 3f);   // 때리기 전 반대로
                Go(ref o, t, tS, 0.055f * D, AP + V(0.008f, 0.003f, 0f), AE + V(-1f, 6f, 0f), ARoll + 11f);
                Thump(ref o, t, tS, V(0.010f, 0f, 0.004f), V(0.8f, 3f, 0f), 6f);
                o.Tip = t > tIn + 0.03f * D ? 0.6f * Glide((t - tIn - 0.03f * D) / (0.1f * D)) : 0f;
                o.Bolt = s.HasBolt && t >= tOut ? 1f - Cut((t - tS) / 0.05f) : 0f;
                o.Glow = s.HasBolt ? 0f : 3f * Hit(t - tS, 0.4f);
            }
        }

        // AK식 마무리: 왼손은 앞을 받치고, 총을 반대로 조금 눕혀 오른손으로 장전 손잡이를 당겼다 놓음
        private static void Charging(ref GunPose o, in GunRig s, float t, float D, float tIn)
        {
            float tP = At(rockB, GunCue.Pull) * D, tR = At(rockB, GunCue.Release) * D, tT = tIn + 0.04f * D, w = tP - tT;
            Vector3 B = V(-0.03f, 0.014f, 0.02f), BE = V(-5f, -2f, 0f);
            HandTo(ref o, t, tT, w, s.Hand);
            Go(ref o, t, tT, w, B, BE, 13f);
            Go(ref o, t, tP - 0.03f * D, 0.03f * D, B + V(0f, 0f, 0.006f), BE + V(1f, 0f, 0f), 11f);
            Go(ref o, t, tP, 0.06f * D, B + V(0f, -0.002f, -0.022f), BE + V(-4.5f, 1f, 0f), 18f);
            Go(ref o, t, tR, 0.05f * D, B + V(0f, 0f, 0.008f), BE + V(1.5f, 0f, 0f), 9f);
            Thump(ref o, t, tP + 0.05f * D, V(0f, 0f, -0.006f), V(-1.6f, 0f, 0f), 2f);
            Thump(ref o, t, tR, V(0f, 0.002f, 0.014f), V(3f, -0.8f, 0f), -4f);
            float pull = Glide((t - tP) / (0.07f * D));
            o.Bolt = t >= tP ? pull * (1f - Cut((t - tR) / 0.05f)) : 0f;
            o.R = s.Eject + V(0.034f, 0.008f, 0.035f) + V(0f, 0f, -0.045f * (t >= tP ? pull : 0f)) + (t >= tR ? V(0.02f, 0.006f, -0.015f) * Glide((t - tR) / (0.05f * D)) : Vector3.zero);
            o.RW = t > tT ? Glide((t - tT) / w) * (1f - Glide((t - tR - 0.02f * D) / (0.12f * D + 0.08f))) : 0f;
        }

        // 권총: 살짝 기울임 → 탄창이 빠져 나감 → 새것을 밀어 넣음 → 왼손으로 슬라이드를 당겼다 놓음
        private static void Pistol(ref GunPose o, in GunRig s, float t, float D)
        {
            float tOut = At(slideB, GunCue.Out) * D, tIn = At(slideB, GunCue.In) * D, tP = At(slideB, GunCue.Pull) * D, tR = At(slideB, GunCue.Release) * D;
            Vector3 A = V(-0.035f, 0.055f, 0.04f), E = V(-11f, -20f, 0f), dn = s.Down, palm = dn * 0.05f + V(-0.014f, 0f, 0f);
            Go(ref o, t, 0f, 0.18f * D, A, E, -17f);
            Go(ref o, t, tOut - 0.02f * D, 0.08f * D, A + V(0.006f, -0.004f, 0f), E + V(3f, 4f, 0f), -26f);        // 손목을 틀어 탄창을 흘림
            Go(ref o, t, tOut + 0.08f * D, 0.24f * D, A + V(0f, 0.006f, 0f), E + V(-4f, -3f, 0f), -21f);
            Go(ref o, t, tIn, 0.09f * D, A + V(0f, 0.010f, 0f), E + V(-4f, 0f, 0f), -13f);
            Thump(ref o, t, tOut, V(0f, 0.004f, 0f), V(-1.5f, 0f, 0f), 2f);
            Thump(ref o, t, tIn - 0.055f * D, V(0f, 0.003f, 0f), V(-1f, 0f, 0f), 1.5f);
            Thump(ref o, t, tIn, V(0f, 0.013f, 0f), V(-4f, 0f, 0f), 4f);
            SwapMag(ref o, s, t, D, tOut, tIn, palm, 0f, 0.15f * D);
            Vector3 top = V(-0.02f, s.Eject.y + 0.002f, s.Grip.z - 0.005f), B = V(-0.03f, 0.04f, 0.035f), BE = V(-7f, -13f, 0f);
            float tT = tIn + 0.04f * D;
            if (t > tT)
            {
                HandTo(ref o, t, tT, tP - tT, top);
                Go(ref o, t, tT, tP - tT, B, BE, -4f);
                Go(ref o, t, tP, 0.07f * D, B + V(0.004f, 0f, 0.012f), BE + V(-4f, 2f, 0f), 3f);
                Go(ref o, t, tR, 0.05f * D, B + V(0f, 0f, 0.014f), BE + V(1.5f, 0f, 0f), -6f);
                Thump(ref o, t, tR, V(0f, 0f, 0.012f), V(4f, 0f, 0f), -4f);
                o.Tip = Glide((t - tT) / (tP - tT));
            }
            float pull = Glide((t - tP) / (0.07f * D));
            o.Bolt = t >= tP ? pull * (1f - Cut((t - tR) / 0.045f)) : 0f;
            if (t >= tP && t < tR) o.L = top + V(0f, 0f, -0.02f * pull);
            else if (t >= tR) { o.L = top + V(0f, 0f, -0.02f); HandTo(ref o, t, tR, 0.1f * D, top + V(-0.015f, 0.012f, -0.04f)); }
        }

        // 장전손잡이를 쥔 오른손 자리 (뒤로 0~1)
        public static Vector3 KnobPos(float bolt) => new Vector3(KnobAt.x, KnobAt.y, KnobAt.z - bolt * BoltTravel);

        // 랜서: 장전손잡이가 보일 만큼만 왼쪽으로 눕힘
        private static readonly Vector3 BP = new Vector3(-0.075f, 0.022f, 0.14f), BE0 = new Vector3(-6f, 3f, 0f);
        private const float BRoll = 24f;
        private const float RackBack = 0.1f, RackFwd = 0.055f;   // 당기는 데 · 용수철이 되미는 데 걸리는 초

        // 노리쇠와 오른손: tB에 당기기 시작 → 놓으면 용수철이 밀어 tF에 닿음 (손은 그 자리에 두고 놓음)
        private static void Rack(ref GunPose o, float t, float tB, float tF)
        {
            float back = t < tB ? 0f : Glide((t - tB) / RackBack), go = tF - RackFwd;
            o.Bolt = back * (1f - Press((t - go) / RackFwd));
            o.R = KnobPos(back) + V(-0.012f, 0.026f, 0.014f) + V(0.012f, 0.040f, 0.026f) * back + (t > go ? V(0.026f, 0.004f, -0.016f) * Cut((t - go) / 0.12f) : V(0f, 0f, 0f));
        }
        // 그 힘에 총이 끌려가는 몸짓
        private static void RackBody(ref GunPose o, float t, float tB, float tF)
        {
            Go(ref o, t, tB - 0.08f, 0.08f, BP + V(0f, 0.002f, 0.010f), BE0 + V(1.5f, 0f, 0f), BRoll - 2f);                          // 앞으로 살짝 밀었다가
            Go(ref o, t, tB, 0.13f, BP + V(0.004f, -0.004f, -0.034f), BE0 + V(-6f, 2f, 0f), BRoll + 7f);                             // 온몸으로 당김
            Go(ref o, t, tB + 0.13f, Mathf.Max(0.05f, tF - tB - 0.19f), BP + V(0.003f, -0.002f, -0.028f), BE0 + V(-5f, 1f, 0f), BRoll + 5f);
            Go(ref o, t, tF - 0.02f, 0.12f, BP + V(0f, -0.002f, 0.012f), BE0 + V(2f, -1f, 0f), BRoll - 4f);
            Thump(ref o, t, tB + RackBack, V(0f, -0.002f, -0.010f), V(-2.4f, 0f, 0f), 2.5f);
            Thump(ref o, t, tF, V(0f, -0.003f, 0.022f), V(4.4f, -1.2f, 0f), -5f);
        }

        // ── 쏜 뒤 장전손잡이 한 번 ── t = 쏜 뒤 (초) · k = 간격 배율 (기본 1.39초)
        public static GunPose BoltCycle(float t, float k)
        {
            var o = new GunPose();
            k = Mathf.Max(0.2f, k);
            t /= k;
            if (t <= 0f || t >= CycleBase) return o;
            float tL = Cycle[0].T, tG = Cycle[1].T, tB = Cycle[2].T, tF = Cycle[3].T + RackFwd, end = tF + 0.13f;
            Go(ref o, t, tL - 0.08f, 0.22f, BP, BE0, BRoll);
            RackBody(ref o, t, tB, tF);
            Thump(ref o, t, tG, V(-0.003f, 0f, 0f), V(0f, -0.8f, 0f), 1.5f);
            Rack(ref o, t, tB, tF);
            o.RW = t > tL - 0.04f ? Glide((t - tL + 0.04f) / (tG - tL + 0.04f)) * (1f - Glide((t - tF - 0.04f) / 0.24f)) : 0f;
            if (t > end) { float q = 1f - Land((t - end) / (CycleBase - end - 0.01f)); o.P *= q; o.E *= q; o.Roll *= q; }
            return o;
        }

        // 랜서 재장전: 큰 탄창을 갈고 → 장전손잡이를 당겼다 놓음
        private static void Sniper(ref GunPose o, in GunRig s, float t, float D)
        {
            float tO = At(sniperB, GunCue.Out) * D, tI = At(sniperB, GunCue.In) * D, tB = At(sniperB, GunCue.Pull) * D, tF = At(sniperB, GunCue.Release) * D + RackFwd;
            Vector3 M = Up(AP0, Lift(s)) + V(-0.01f, 0f, 0.01f), ME = AE + V(1f, 2f, 0f);
            Go(ref o, t, 0f, 0.13f * D, M, ME, -9f);
            Go(ref o, t, tO - 0.04f * D, 0.04f * D, M + V(0f, 0.005f, 0f), ME + V(-1.5f, 0f, 0f), -6f);
            Go(ref o, t, tO, 0.075f * D, M + V(-0.004f, -0.012f, 0f), ME + V(3.5f, 1f, 0f), -16f);
            Go(ref o, t, tO + 0.09f * D, 0.18f * D, M + V(-0.002f, 0.006f, 0f), ME + V(-3f, -2f, 0f), -17f);
            Go(ref o, t, tI - 0.06f * D, 0.05f * D, M + V(0f, -0.004f, 0f), ME, -13f);
            Go(ref o, t, tI, 0.07f * D, M + V(0f, 0.008f, 0f), ME + V(-3.5f, 0f, 0f), -6f);
            Thump(ref o, t, tO, V(-0.003f, -0.009f, 0f), V(2.2f, 0f, 0f), -4f);
            Thump(ref o, t, tI - 0.06f * D, V(0f, 0.003f, 0f), V(-0.8f, 0f, 0f), 1.4f);
            Thump(ref o, t, tI, V(0.002f, 0.016f, 0f), V(-3.4f, 1f, 0f), 5f);
            SwapMag(ref o, s, t, D, tO, tI, s.Down * 0.095f + V(-0.022f, 0f, 0f), 0f, 0.14f * D);
            float tT = tI + 0.05f * D;
            Go(ref o, t, tT, 0.13f * D, BP, BE0, BRoll);
            RackBody(ref o, t, tB, tF);
            Rack(ref o, t, tB, tF);
            if (t > tT) o.LW *= 1f - Glide((t - tT) / (0.12f * D));
            o.RW = t > tT + 0.02f * D ? Glide((t - tT - 0.02f * D) / (tB - tT - 0.03f * D)) * (1f - Glide((t - tF - 0.05f) / 0.28f)) : 0f;
        }

        // 회전 산탄총: 드럼을 젖힘 → 총구를 조금 들어 탄피를 흘려 보냄 → 새 탄 다발 → 드럼을 닫고 손으로 돌림 → 펌프
        private static void DrumLoad(ref GunPose o, in GunRig s, float t, float D)
        {
            float tO = At(drumB, GunCue.Open) * D, tS = At(drumB, GunCue.Dump) * D, tI = At(drumB, GunCue.In) * D, tC = At(drumB, GunCue.Close) * D, tW = At(drumB, GunCue.Whirl) * D, tP = At(drumB, GunCue.Release) * D;
            Vector3 A = V(-0.045f, 0.042f, 0.06f), E = V(-9f, -19f, 0f), dn = s.Down;
            Go(ref o, t, 0f, 0.16f * D, A, E, -16f);
            Go(ref o, t, tO, 0.09f * D, A, E + V(-1f, -1f, 0f), -21f);
            Go(ref o, t, tS - 0.07f * D, 0.12f * D, A + V(0.004f, 0f, 0f), E + V(-9f, 0f, 0f), -21f);
            Go(ref o, t, tS + 0.07f * D, 0.16f * D, A, E, -18f);
            Go(ref o, t, tI - 0.01f * D, 0.06f * D, A + V(0.004f, 0f, 0.006f), E + V(0f, 1f, 0f), -17f);
            Go(ref o, t, tC - 0.02f * D, 0.07f * D, A + V(0.008f, 0.005f, 0f), E + V(-1f, 3f, 0f), -10f);
            Go(ref o, t, tC + 0.06f * D, 0.1f * D, A, E, -14f);
            Go(ref o, t, tP - 0.09f * D, 0.06f * D, A + V(0f, -0.002f, -0.014f), E + V(-3f, 0f, 0f), -10f);   // 펌프: 뒤로 당겼다가
            Go(ref o, t, tP - 0.03f * D, 0.05f * D, A + V(0f, 0f, 0.012f), E + V(2f, 0f, 0f), -13f);
            Thump(ref o, t, tO, V(-0.004f, 0f, 0f), V(0f, -1.5f, 0f), -5f);
            Thump(ref o, t, tS, V(0f, -0.006f, 0f), V(-3.5f, 0f, 0f), -2f);
            Thump(ref o, t, tI, V(0.002f, 0.003f, 0.010f), V(1f, 1.5f, 0f), 2.5f);
            Thump(ref o, t, tC, V(0.010f, 0.008f, 0f), V(-2.5f, 2.5f, 0f), 7f);
            Thump(ref o, t, tP, V(0f, 0.002f, 0.014f), V(3f, 0f, 0f), -3f);
            float open = t < tO ? 0f : Glide((t - tO) / (0.09f * D)) * (1f - Press((t - tC + 0.07f * D) / (0.07f * D)));
            o.MagO = dn * (0.062f * open); o.MagE = V(0f, -24f * open, 0f);
            o.Spin = t > tW ? 540f * Cut((t - tW) / 0.7f) : 0f;
            Vector3 rear = s.Mag + dn * 0.062f + V(-0.02f, 0f, -0.075f);
            HandTo(ref o, t, 0.02f * D, 0.12f * D, s.Mag + V(-0.045f, 0.02f, 0f));
            if (t >= tO) o.L += o.MagO;
            HandTo(ref o, t, tO + 0.1f * D, 0.14f * D, rear + V(-0.14f, -0.2f, -0.05f));
            HandTo(ref o, t, tI - 0.19f * D, 0.14f * D, rear + V(-0.01f, 0f, -0.045f));
            if (t > tI - 0.05f * D && t < tC) o.L = Vector3.Lerp(o.L, rear, Press((t - tI + 0.05f * D) / (0.05f * D)));
            HandTo(ref o, t, tI + 0.03f * D, 0.06f * D, s.Mag + dn * 0.062f + V(-0.06f, -0.02f, 0f));
            if (t > tC - 0.07f * D && t < tC) o.L += (o.MagO - dn * 0.062f) * Mathf.Clamp01((t - tC + 0.07f * D) / (0.02f * D));
            else if (t >= tC) o.L = s.Mag + V(-0.06f, -0.02f, 0f);
            HandTo(ref o, t, tC, 0.05f * D, s.Mag + V(-0.05f, 0.03f, 0f));
            HandTo(ref o, t, tW + 0.04f * D, 0.08f * D, s.Hand);
            // 주황 블록(펌프): 연 동안 뒤로 → 앞으로
            o.Bolt = t >= tO ? Glide((t - tO) / (0.09f * D)) * (1f - Press((t - tP + 0.05f * D) / (0.05f * D))) : 0f;
            if (t > tW + 0.05f * D) o.L += V(0f, 0f, -0.055f * o.Bolt * Glide((t - tW - 0.05f * D) / (0.07f * D)));
        }

        // 리볼버: 실린더를 젖힘 → 총구를 조금 들어 탄피를 밀어 냄 → 스피드로더 → 손으로 밀어 닫음
        private static void WheelLoad(ref GunPose o, in GunRig s, float t, float D)
        {
            float tO = At(wheelB, GunCue.Open) * D, tS = At(wheelB, GunCue.Dump) * D, tI = At(wheelB, GunCue.In) * D, tC = At(wheelB, GunCue.Close) * D, tW = At(wheelB, GunCue.Whirl) * D;
            Vector3 A = V(-0.035f, 0.05f, 0.04f), E = V(-9f, -19f, 0f), dn = s.Down;
            Go(ref o, t, 0f, 0.16f * D, A, E, -10f);
            Go(ref o, t, tO, 0.09f * D, A, E + V(-1f, -1f, 0f), -18f);
            Go(ref o, t, tS - 0.09f * D, 0.12f * D, A + V(0.004f, 0.002f, 0f), E + V(-13f, 0f, 0f), -16f);
            Go(ref o, t, tS + 0.07f * D, 0.18f * D, A + V(0f, 0.004f, 0.01f), E + V(5f, -2f, 0f), -18f);
            Go(ref o, t, tI - 0.01f * D, 0.06f * D, A + V(0f, 0f, 0.016f), E + V(7f, -2f, 0f), -17f);
            Go(ref o, t, tC - 0.12f * D, 0.06f * D, A + V(-0.003f, 0.002f, 0.008f), E + V(3f, -3f, 0f), -23f);   // 닫기 전 반대로 젖혔다가
            Go(ref o, t, tC - 0.05f * D, 0.08f * D, A + V(0.008f, 0.003f, 0f), E + V(-1f, 4f, 0f), -2f);
            Thump(ref o, t, tO, V(-0.004f, 0f, 0f), V(0f, -1.5f, 0f), -5f);
            Thump(ref o, t, tS, V(0f, -0.004f, -0.006f), V(-3.5f, 0f, 0f), 0f);
            Thump(ref o, t, tI, V(0f, 0.002f, 0.010f), V(2.5f, 0f, 0f), 2f);
            Thump(ref o, t, tC, V(0.011f, 0.004f, 0f), V(-1.5f, 3f, 0f), 8f);
            float open = t < tO ? 0f : Glide((t - tO) / (0.09f * D)) * (1f - Press((t - tC + 0.07f * D) / (0.07f * D)));
            o.MagO = dn * (0.046f * open);
            o.Spin = t > tW ? 420f * Cut((t - tW) / 0.6f) : 0f;
            Vector3 cyl = s.Mag + dn * 0.046f, rear = cyl + V(-0.01f, 0f, -0.075f);
            HandTo(ref o, t, 0.02f * D, 0.12f * D, s.Mag + V(-0.05f, 0.01f, 0.01f));
            if (t >= tO) o.L += o.MagO;
            HandTo(ref o, t, tO + 0.05f * D, 0.07f * D, cyl + V(-0.01f, 0.01f, 0.075f));
            if (t > tS - 0.03f * D && t < tS + 0.1f * D) o.L = Vector3.Lerp(o.L, cyl + V(-0.01f, 0.01f, 0.045f), Press((t - tS + 0.03f * D) / (0.03f * D)));
            HandTo(ref o, t, tS + 0.03f * D, 0.13f * D, rear + V(-0.12f, -0.2f, -0.06f));
            HandTo(ref o, t, tI - 0.17f * D, 0.13f * D, rear + V(0f, 0f, -0.03f));
            if (t > tI - 0.04f * D) o.L = Vector3.Lerp(o.L, rear + V(0f, 0f, 0.012f), Press((t - tI + 0.04f * D) / (0.04f * D)));
            HandTo(ref o, t, tI + 0.04f * D, 0.07f * D, cyl + V(-0.05f, -0.005f, 0f));
            if (t > tC - 0.07f * D) o.L += o.MagO - dn * 0.046f;
            o.Tip = Glide((t - 0.02f * D) / (0.12f * D));
        }

        // 에너지 셀: 셀이 김을 뿜으며 빠짐 → 새 셀을 밀어 넣음 → 총이 웅 하고 켜짐. 셀이 개머리 밑이면(레일건) 총을 앞으로 내밀어 셀까지 보이게
        private static void CellLoad(ref GunPose o, in GunRig s, float t, float D)
        {
            float tO = At(cellB, GunCue.Out) * D, tI = At(cellB, GunCue.In) * D, tC = At(cellB, GunCue.Charge) * D;
            bool rear = s.Mag.z < s.Grip.z;
            Vector3 A = rear ? V(-0.07f, 0.03f, 0.3f) : V(-0.05f, 0.045f, 0.075f), E = rear ? V(-8f, -38f, 0f) : V(-9f, -21f, 0f);
            float roll = rear ? -28f : -16f;
            if (!rear) A = Up(A, Lift(s) * 0.5f);   // 에너지 총은 몸통이 굵어 조금 더 낮게
            Go(ref o, t, 0f, 0.18f * D, A, E, roll);
            Go(ref o, t, tO - 0.04f * D, 0.04f * D, A + V(0f, 0.004f, 0f), E + V(-1.5f, 0f, 0f), roll + 3f);
            Go(ref o, t, tO, 0.09f * D, A + V(-0.003f, -0.008f, 0f), E + V(3f, 1f, 0f), roll - 7f);
            Go(ref o, t, tO + 0.11f * D, 0.22f * D, A + V(0f, 0.004f, 0f), E + V(-3f, -2f, 0f), roll - 8f);
            Go(ref o, t, tI, 0.09f * D, A + V(0f, 0.008f, 0.008f), E + V(-3f, 1f, 0f), roll + 4f);
            Go(ref o, t, tC - 0.04f * D, 0.1f * D, A + V(0f, 0.002f, 0f), E + V(-1f, 0f, 0f), roll);
            Thump(ref o, t, tO, V(-0.003f, -0.006f, 0f), V(2f, 0f, 0f), -4f);
            Thump(ref o, t, tI - 0.065f * D, V(0f, 0.003f, 0f), V(-0.8f, 0f, 0f), 1.4f);
            Thump(ref o, t, tI, V(0.002f, 0.012f, 0.004f), V(-3f, 1f, 0f), 4.5f);
            for (int i = 0; i < 3; i++) Thump(ref o, t, tC + i * 0.1f, V(0f, 0.002f + 0.001f * i, -0.002f), V(-0.7f - 0.4f * i, 0f, 0f), 0.8f);   // 웅·웅·웅 켜질 때마다 떪
            SwapMag(ref o, s, t, D, tO, tI, s.Down * 0.03f + V(-0.03f, -0.018f, 0f), 0f, 0.15f * D);
            HandTo(ref o, t, tI + 0.05f * D, 0.16f * D, s.Hand);
            // 셋으로 끊어 밝아짐
            for (int i = 0; i < 3; i++) o.Glow = Mathf.Max(o.Glow, (2.2f + i * 1.1f) * Hit(t - tC - i * 0.1f, 0.4f));
        }

        // 발사관 (살보 · 스웜 포드): 빈 발사관을 풀어 앞으로 밀어 빼 버림 → 새 발사관을 앞에서 끼워 밀어 넣음 → 옆을 쳐 잠금 → 표적 장치가 켜짐
        private static void PodLoad(ref GunPose o, in GunRig s, float t, float D)
        {
            float tO = At(podB, GunCue.Open) * D, tX = At(podB, GunCue.Out) * D, tI = At(podB, GunCue.In) * D, tC = At(podB, GunCue.Close) * D, tG = At(podB, GunCue.Charge) * D;
            Vector3 A = V(-0.015f, 0.008f, 0f), E = V(-5f, -8f, 0f), dn = s.Down;
            Go(ref o, t, 0f, 0.15f * D, A, E, -9f);
            Go(ref o, t, tX, 0.13f * D, A + V(0f, 0.004f, 0.008f), E + V(-2f, 0f, 0f), -10f);     // 앞이 가벼워져 총구가 들림
            Go(ref o, t, tX + 0.16f * D, 0.22f * D, A + V(0f, 0.002f, 0f), E + V(-3f, 0f, 0f), -8f);
            Go(ref o, t, tI - 0.015f * D, 0.08f * D, A + V(0f, -0.004f, -0.016f), E + V(1f, 0f, 0f), -10f);   // 무게가 실려 뒤로 밀림
            Go(ref o, t, tI + 0.065f * D, 0.1f * D, A, E, -9f);
            Go(ref o, t, tC - 0.01f * D, 0.05f * D, A + V(0.006f, 0f, 0f), E + V(0f, 2f, 0f), -7f);
            // 발사관을 왼쪽 아래에서 받쳐 쥠
            Vector3 palm = V(-0.045f, -0.062f, 0.01f), away = V(-0.24f, -0.34f, 0.02f);
            float clear = 0.15f, tL = tX + 0.13f * D, tT = tL + 0.09f * D, tN = tI - 0.27f * D, tH = tI - 0.09f * D;
            HandTo(ref o, t, 0.01f * D, 0.13f * D, s.Mag + palm);
            if (t >= tO && t < tL) { o.MagO = dn * (0.012f * Glide((t - tO) / (0.045f * D)) + (clear - 0.012f) * Glide((t - tX) / (0.13f * D))); o.L = s.Mag + palm + o.MagO; }   // 풀림 → 앞으로
            else if (t >= tL && t < tI)
            {
                Vector3 front = dn * clear;
                if (t < tN)
                {
                    float k = Press((t - tL) / (tN - tL));   // 왼쪽 아래로 내던짐: 놓은 뒤에도 손은 계속 내려감
                    o.MagO = Vector3.Lerp(front, front + away, k); o.MagE = V(16f * k, -10f * k, 14f * k);
                    o.MagHide = t >= tT;
                }
                else
                {
                    float k = Glide((t - tN) / (tH - tN));
                    o.MagO = Vector3.Lerp(front + away, front, k); o.MagE = Vector3.Lerp(V(14f, -8f, 12f), Vector3.zero, k);
                    if (t > tH) o.MagO = Vector3.Lerp(front, Vector3.zero, Press((t - tH) / (tI - tH)));
                }
                o.L = s.Mag + palm + o.MagO; o.LW = 1f;
            }
            else if (t >= tI)
            {
                o.L = s.Mag + palm; o.LW = 1f;
                Vector3 side = V(-0.075f, 0.01f, s.Mag.z - 0.05f);
                HandTo(ref o, t, tI + 0.02f * D, tC - tI - 0.045f * D, side + V(-0.045f, 0f, 0f));
                if (t > tC - 0.025f * D) o.L = Vector3.Lerp(o.L, side, Press((t - tC + 0.025f * D) / (0.025f * D)));
            }
            o.Glow = 3f * Hit(t - tG, 0.5f);
        }

        // ── 살펴보기 (I) ──
        public static float InspectTime(GunAct a) => a == GunAct.None ? 3.9f : a == GunAct.Sniper ? 5.2f : 4.6f;
        private static readonly GunBeat[] insMag = { new GunBeat(0f, GunCue.Lift), new GunBeat(1.42f, GunCue.Lift), new GunBeat(2.62f, GunCue.Lift), new GunBeat(2.98f, GunCue.Out), new GunBeat(3.6f, GunCue.In), new GunBeat(4.25f, GunCue.Down) };
        private static readonly GunBeat[] insRock = insMag, insSlide = { new GunBeat(0f, GunCue.Lift), new GunBeat(1.42f, GunCue.Lift), new GunBeat(2.62f, GunCue.Lift), new GunBeat(3.0f, GunCue.Pull), new GunBeat(3.55f, GunCue.Release), new GunBeat(4.25f, GunCue.Down) };
        private static readonly GunBeat[] insSniper = { new GunBeat(0f, GunCue.Lift), new GunBeat(1.42f, GunCue.Lift), new GunBeat(2.9f, GunCue.Pull), new GunBeat(3.72f, GunCue.Release), new GunBeat(4.8f, GunCue.Down) };
        private static readonly GunBeat[] insWheel = { new GunBeat(0f, GunCue.Lift), new GunBeat(1.42f, GunCue.Lift), new GunBeat(2.62f, GunCue.Lift), new GunBeat(2.9f, GunCue.Open), new GunBeat(3.1f, GunCue.Whirl), new GunBeat(3.85f, GunCue.Close), new GunBeat(4.25f, GunCue.Down) };
        private static readonly GunBeat[] insCell = { new GunBeat(0f, GunCue.Lift), new GunBeat(1.42f, GunCue.Lift), new GunBeat(2.62f, GunCue.Lift), new GunBeat(2.95f, GunCue.Charge), new GunBeat(4.25f, GunCue.Down) };
        private static readonly GunBeat[] insNone = { new GunBeat(0f, GunCue.Lift), new GunBeat(1.42f, GunCue.Lift), new GunBeat(2.62f, GunCue.Lift), new GunBeat(3.55f, GunCue.Down) };
        public static GunBeat[] InspectBeats(GunAct a)
        {
            switch (a)
            {
                case GunAct.Mag: return insMag; case GunAct.Rock: return insRock; case GunAct.Slide: return insSlide; case GunAct.Sniper: return insSniper;
                case GunAct.Drum: case GunAct.Wheel: return insWheel; case GunAct.Cell: case GunAct.Old: case GunAct.Pod: return insCell; default: return insNone;
            }
        }

        // Unity Euler와 같은 순서 (z → x → y)로 돌림
        public static Vector3 Rot(Vector3 e, float roll, Vector3 v)
        {
            float r = roll * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            v = new Vector3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
            float a = e.x * Mathf.Deg2Rad; c = Mathf.Cos(a); s = Mathf.Sin(a);
            v = new Vector3(v.x, v.y * c - v.z * s, v.y * s + v.z * c);
            float b = e.y * Mathf.Deg2Rad; c = Mathf.Cos(b); s = Mathf.Sin(b);
            return new Vector3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
        }

        // 화면 가운데(살짝 위)에 총 가운데가 오게 → 손잡이 자리. near = 가까이 (1 = 보통)
        private static void Show(ref GunPose o, in GunRig s, float t, float at, float dur, Vector3 e, float roll, float near, Vector3 look, float shift = 0f)
        {
            if (t <= at) return;
            float d = (0.2f + 0.41f * s.Len) * near;
            Vector3 c = Vector3.Lerp(s.Mid, look, shift);   // shift = 모델의 한 부분(탄창 · 노리쇠)을 가운데로
            Vector3 p = V(0f, -0.012f, d) - Rot(e, roll, c - s.Grip);
            float k = Snap((t - at) / dur, 0.9f);
            // 돌아가는 동안에도 총 가운데가 화면 가운데에 있게: 각도를 먼저 섞고 자리를 다시 셈
            Vector3 e2 = Vector3.LerpUnclamped(o.E, e, k); float r2 = Mathf.LerpUnclamped(o.Roll, roll, k);
            Vector3 c0 = o.Abs > 0.5f ? o.P + Rot(o.E, o.Roll, c - s.Grip) : V(0f, 0f, 0f);
            if (o.Abs > 0.5f) p = Vector3.LerpUnclamped(c0, V(0f, -0.012f, d), k) - Rot(e2, r2, c - s.Grip);
            o.P = p; o.E = e2; o.Roll = r2;
        }

        // t = 초. 든 자세 ↔ 화면 가운데는 Abs(0~1)로 섞임
        public static GunPose Inspect(in GunRig s, float t)
        {
            var o = new GunPose();
            float T = InspectTime(s.Act), tE = At(InspectBeats(s.Act), GunCue.Down);
            bool sniper = s.Act == GunAct.Sniper;
            // 1) 왼쪽 면을 보이며 가운데로
            o.Abs = 1f; o.E = V(-9f, -58f, 0f); o.Roll = -4f;
            { float d = 0.2f + 0.41f * s.Len; o.P = V(0f, -0.012f, d) - Rot(o.E, o.Roll, s.Mid - s.Grip); }
            Show(ref o, s, t, 0.02f, 1.5f, V(-3f, -80f, 0f), -13f, 1f, s.Mid);        // 천천히 훑음
            // 2) 휙 뒤집어 오른쪽 면
            Show(ref o, s, t, 1.42f, 0.3f, V(-10f, 56f, 0f), 6f, 1f, s.Mid);
            Show(ref o, s, t, 1.75f, 1.2f, V(-4f, 74f, 0f), 15f, sniper ? 0.92f : 1f, s.Mid);
            Vector3 LOff = V(-0.2f, -0.52f, 0.3f);
            o.LV = LOff; o.LVW = Cut(t / 0.16f);
            if (sniper)
            {
                float tB = At(insSniper, GunCue.Pull), tF = At(insSniper, GunCue.Release) + RackFwd, tU = tB - 0.18f, tK = tF + 0.14f;
                Vector3 port = s.Eject;
                Show(ref o, s, t, tU - 0.26f, 0.22f, V(-6f, 34f, 0f), 24f, 0.78f, port, 0.45f);
                Show(ref o, s, t, tB, 0.1f, V(-12f, 38f, 0f), 30f, 0.76f, port, 0.45f);
                Show(ref o, s, t, tB + 0.2f, 0.5f, V(-8f, 46f, 0f), 34f, 0.72f, port, 0.5f);
                Show(ref o, s, t, tF, 0.09f, V(0f, 36f, 0f), 24f, 0.78f, port, 0.45f);
                Show(ref o, s, t, tK + 0.12f, 0.3f, V(-6f, -48f, 0f), -8f, 1f, s.Mid);
                Rack(ref o, t, tB, tF);
                o.RW = t > tU - 0.2f ? Cut((t - tU + 0.2f) / 0.13f) * (1f - Cut((t - tK - 0.1f) / 0.13f)) : 0f;
            }
            else
            {
                float tG = 2.62f;
                // 3) 비스듬히 위로 들어 그 총다운 몸짓 하나
                switch (s.Act)
                {
                    case GunAct.Mag: case GunAct.Rock:
                    {
                        float tO = At(insMag, GunCue.Out), tI = At(insMag, GunCue.In);
                        Show(ref o, s, t, tG, 0.28f, V(-22f, -46f, 0f), -20f, 0.88f, s.Mag, 0.3f);
                        Show(ref o, s, t, tO, 0.1f, V(-19f, -48f, 0f), -34f, 0.86f, s.Mag, 0.3f);
                        Show(ref o, s, t, tO + 0.12f, 0.5f, V(-24f, -54f, 0f), -38f, 0.84f, s.Mag, 0.35f);
                        Show(ref o, s, t, tI, 0.08f, V(-27f, -47f, 0f), -22f, 0.87f, s.Mag, 0.3f);
                        if (s.HasMag)
                        {
                            float q = t > tO ? Cut((t - tO) / 0.08f) * (1f - Slam((t - tI + 0.06f) / 0.06f)) : 0f;
                            o.MagO = s.Down * (0.05f * q); o.MagE = V(s.Act == GunAct.Rock ? -14f * q : 0f, 0f, 0f);
                            Vector3 palm = s.Mag + s.Down * 0.085f + V(-0.022f, 0f, 0f) + o.MagO;
                            float w = t > tG + 0.08f ? Cut((t - tG - 0.08f) / 0.16f) * (1f - Cut((t - tI - 0.12f) / 0.14f)) : 0f;
                            o.L = palm; o.LW = w; o.LVW = Mathf.Min(o.LVW, 1f - w);
                        }
                        break;
                    }
                    case GunAct.Slide:
                    {
                        float tP = At(insSlide, GunCue.Pull), tR = At(insSlide, GunCue.Release);
                        Show(ref o, s, t, tG, 0.26f, V(-14f, -40f, 0f), 14f, 0.9f, s.Mid);
                        Show(ref o, s, t, tP + 0.1f, 0.45f, V(-10f, -52f, 0f), 24f, 0.86f, s.Mid);
                        Show(ref o, s, t, tR, 0.07f, V(-4f, -44f, 0f), 6f, 0.9f, s.Mid);
                        float b = t > tP ? Cut((t - tP) / 0.09f) * (1f - Cut((t - tR) / 0.03f)) : 0f;
                        o.Bolt = b * 0.9f;
                        o.Tip = 1f;
                        Vector3 top = V(-0.02f, s.Eject.y + 0.002f, s.Grip.z - 0.005f) + V(0f, 0f, -0.018f * b);
                        float w = t > tP - 0.2f ? Cut((t - tP + 0.2f) / 0.16f) * (1f - Cut((t - tR - 0.03f) / 0.14f)) : 0f;
                        o.L = top; o.LW = w; o.LVW = Mathf.Min(o.LVW, 1f - w);
                        break;
                    }
                    case GunAct.Drum: case GunAct.Wheel:
                    {
                        float tO = At(insWheel, GunCue.Open), tW = At(insWheel, GunCue.Whirl), tC = At(insWheel, GunCue.Close);
                        Show(ref o, s, t, tG, 0.24f, V(-18f, -42f, 0f), -8f, 0.86f, s.Mag, 0.35f);
                        Show(ref o, s, t, tO, 0.1f, V(-14f, -48f, 0f), -28f, 0.84f, s.Mag, 0.4f);
                        Show(ref o, s, t, tW, 0.6f, V(-20f, -56f, 0f), -22f, 0.8f, s.Mag, 0.45f);
                        Show(ref o, s, t, tC, 0.09f, V(-16f, -36f, 0f), 10f, 0.86f, s.Mag, 0.35f);
                        float open = t > tO ? Cut((t - tO) / 0.08f) * (1f - Slam((t - tC + 0.04f) / 0.05f)) : 0f;
                        o.MagO = s.Down * ((s.Act == GunAct.Drum ? 0.055f : 0.046f) * open);
                        o.MagE = V(0f, s.Act == GunAct.Drum ? -22f * open : 0f, 0f);
                        o.Spin = t > tW ? 1260f * Cut((t - tW) / 0.95f) : 0f;
                        break;
                    }
                    case GunAct.Pod:
                        Show(ref o, s, t, tG, 0.28f, V(-6f, -118f, 0f), -10f, 0.95f, s.Muzzle, 0.3f);
                        Show(ref o, s, t, tG + 0.3f, 1.2f, V(4f, -132f, 0f), -4f, 0.92f, s.Muzzle, 0.35f);
                        break;
                    case GunAct.Cell: case GunAct.Old:
                    {
                        float tC = At(insCell, GunCue.Charge);
                        Show(ref o, s, t, tG, 0.28f, V(-24f, -40f, 0f), -16f, 0.92f, s.Mid);
                        Show(ref o, s, t, tG + 0.3f, 1.2f, V(-16f, -56f, 0f), -26f, 0.88f, s.Mid);
                        for (int i = 0; i < 3; i++) o.Glow = Mathf.Max(o.Glow, (2.2f + i) * Hit(t - tC - i * 0.14f, 0.45f));
                        break;
                    }
                    default:
                        Show(ref o, s, t, tG, 0.26f, V(-30f, -30f, 0f), -12f, 0.92f, s.Mid);
                        Show(ref o, s, t, tG + 0.28f, 0.7f, V(-24f, -44f, 0f), -20f, 0.9f, s.Mid);
                        break;
                }
            }
            if (s.HasPop) o.Pop = Soft((t - 0.42f) / 0.12f) * (1f - Soft((t - 1.3f) / 0.12f)) + (t > 2.3f ? Soft((t - 2.66f) / 0.12f) * (1f - Soft((t - tE + 0.1f) / 0.12f)) : 0f);
            // 들어오고 나갈 때
            float in01 = Snap(t / 0.26f, 0.7f), out01 = Cut((t - tE) / (T - tE));
            o.Abs = t < tE ? in01 : 1f - out01;
            if (t > tE) { o.LVW *= 1f - Cut((t - tE - 0.06f) / 0.2f); o.LW *= 1f - Cut((t - tE) / 0.1f); }
            return o;
        }
    }
}
