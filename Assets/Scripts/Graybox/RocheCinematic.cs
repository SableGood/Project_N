using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v070 로슈 한계 시네마틱 (무한 모드 시작 · F8) ──
    //  기획 (사용자 구상):
    //   0. 경보 + 게임 화면 → 검정 (v071 2초)
    //   A. 멀리서 본 정거장 (화면 가운데, 해왕성이 왼쪽 아래) · 오른쪽 아래 화면 밖에서 거대한 트리톤이 가장자리부터 서서히 떠오름
    //      (v072 카메라에 더 가깝게 · 아래에서 위로 · 왼쪽으로 조금 · 느리게) → 빠르게 검정
    //   B. 트리톤 표면 위를 빠르게 날며: 발밑 큰 단층이 앞으로 달려가며 벌어지고, 갈래 균열이 사방으로 뻗고, 지각 판이 뜯겨 솟음 (흔들림) → 빠르게 검정
    //   C. 정거장 너머 코앞의 트리톤: v072 정거장(해왕성) 쪽 면이 큰 대륙판 여러 장으로 쪼개져 천천히 벌어짐 · 틈과 가운데 구멍으로 빛나는 속 → 검정 → 게임
    //  - 컷 동안 게임 시간은 멈춤 (Time.timeScale 0 · 연출은 실제 시간으로) · 화면 위아래 검은 띠 · Esc/스페이스 = 건너뛰기
    //  - v071 트리톤은 컷씬부터 두 배 크기 · 무너진 모양 · 드러난 속(핵) · v072 대륙판은 무한 모드에 그대로 남음 (판은 2분 동안 아주 조금 더 벌어짐, 잔해는 떠다니다 사라짐)
    //  - 아래 상수(길이·카메라·파편 수)를 고쳐 연출을 다듬음
    [DefaultExecutionOrder(-40)]   // OrbitCamera(-50)가 카메라를 놓은 뒤 덮어쓰고, PixelRender(100)가 배경 카메라를 맞춤
    public class RocheCinematic : MonoBehaviour
    {
        // ── 길이 (초) ──
        public const float FadeFromGame = 2f, CutIn = 0.35f, CutOut = 0.3f, BackIn = 0.7f;
        public const float ShotA = 7f, ShotB = 4f, ShotC = 7f;
        public const float TritonScale = 2f;   // v071 원래 크기(지름 220m)의 몇 배 (컷씬부터 · 무한 모드에서도)
        // ── 컷 A: 정거장에서 카메라 쪽 · 거리 · 세상 Y축으로 더 돌림(도) · 화각 · 화면 기울임(도, 양수 = 시계 반대) ──
        public static readonly Vector3 ACamDir = new Vector3(330f, 150f, -330f);
        public const float ACamDist = 640f, AYaw = 5f, AFov = 38f, ARoll = 45f;
        //    트리톤 중심 출발/도착 (카메라 기준 m: x 오른쪽 · y 위 · z 앞)
        //    v073 카메라 바로 아래(화면 밖)에서 정거장 쪽으로 나아가며 표면이 화면 아래에서 서서히 드러남 → 정거장 밑(정거장보다 뒤)까지
        //    v074 오른쪽으로(x 200) · 느리게(나아가는 거리 560 → 350m) · v076 더 느리게 (350 → 230m)
        public static readonly Vector3 ATriton0 = new Vector3(200f, -300f, 250f), ATriton1 = new Vector3(200f, -290f, 480f);
        //    트리톤 자전: 정거장을 보는 자세로 도는 양의 비율 (v073 = 1 → 운석처럼 빨리 돎 · v074 0.3)
        public const float ATurn = 0.3f;
        // ── 컷 B: 표면 위 높이(m) · 내려다보는 각(도) · 화각 · 흔들림 · 정거장 쪽 끝에서 출발/도착 각(도) ──
        //    v072 더 빠르게·넓게 · 카메라 길을 따라 앞으로 달려가며 벌어지는 큰 단층(초속 m) · 갈래 균열 수 · 가까이서 판이 뜯기면 카메라가 들썩임
        //    v073 정거장 쪽으로 날아감: 처음엔 정거장이 지평선 아래(안 보임) → 95° 언저리에서 지평선 위로 떠오름 · 흔들림 절반
        //    v074 흔들림 30% 더 줄임
        public const float BHeight = 40f, BPitch = 40f, BFov = 62f, BShake = 0.385f, BArc0 = 112f, BArc1 = 80f, BFaultSpeed = 62f;
        //    v076 길 위 해 높이 (sin값 · 0.35 ≈ 20°): 해가 머리 위면 명암이 없어 평평해 보였음 → 낮은 해가 옆에서 비춰 요철·판 그림자가 보이게
        public const float BSunUp = 0.35f;
        //    빛나는 균열 색 (v074 속이 크라이오마그마(푸른 회색)라 차가운 청백색 · 예전 주황 = 1.3, 0.62, 0.22)
        public static readonly Color CrackColor = new Color(0.62f, 0.95f, 1.2f);
        public const int BCracks = 24;
        // ── 컷 C: 카메라 (트리톤 반대쪽으로 물러난 거리 · 옆으로 · 바라보는 점 = 정거장→트리톤 비율 · 화각 · 다가가는 비율) ──
        public const float CBack = 320f, CSide = 170f, CLook = 0.6f, CFov = 32f, CPush = 0.12f;
        //    v072 대륙판: 무너지는 쪽(중심에서 각 acos(CCapCos) 안)을 CPlates 조각으로 쪼갬 · 가운데 CHoles 조각은 이미 떨어져 나가 속이 보임
        //    v073 행성 전체가 아니라 정거장 쪽 한 면만 (약 52°) · 가운데 구멍 없음 · 판이 정거장 쪽으로 끌려감 (정거장에 가까운 판일수록 많이 → 틈이 벌어짐)
        //    판 두께 · 컷 동안 정거장 쪽으로 끌려가는 거리 / 바깥으로 / 옆으로 (반지름 비율) · 앞쪽 가장자리가 들리며 기우는 각(도)
        //    v074 큰 판 7 + 작은 판 6 (크기 다양)
        public const int CPlates = 7, CSmallPlates = 6, CHoles = 0;
        public const float CCapCos = 0.62f, CPlateThick = 0.14f, CPlatePull = 0.26f, CPlateOut = 0.04f, CPlateSpread = 0.03f, CPlateTilt = 5f;
        //    틈에서 나오는 잔해 (v073 사방이 아니라 정거장 쪽으로 천천히 흘러감)
        //    v074 두 배 넘게 · 크기 네 단계: 작은 2~6m / 중간 8~15m / 큰 16~28m / 아주 큰 30~55m · 모양도 조각·판·덩어리 섞음
        //    v077 파편이 거의 안 보였음 → 작은 것 60 → 120 · 중간 28 → 45 · 큰 12 → 16 · 아주 큰 5 → 6 · 처음 4초에 몰려 나옴 · 더 빠르게
        public const int CSmall = 120, CMedium = 45, CLarge = 16, CHuge = 6;
        // ── 붕괴 정도 (0~1) ──
        public const float BreakA = 0.1f, BreakB0 = 0.3f, BreakB1 = 0.7f, BreakC = 1f;

        public static bool Active => inst != null && inst.running;
        public static bool CamOn => inst != null && inst.camOn;   // v077 컷씬 카메라가 화면을 잡고 있는 동안 (1인칭 무기·생명선 숨김)
        private static RocheCinematic inst;

        private bool running, camOn, skip, nextCut;
        private float crustTileM = 345f;
        private float fade;          // 0 = 보임 · 1 = 검정
        private Vector3 camPos;
        private Quaternion camRot;
        private float camFov = 60f;
        private Station station;
        private System.Action done;
        private Transform triton;
        private TritonBreak brk;
        private readonly List<GameObject> temp = new List<GameObject>();   // 컷 B에서만 쓰는 것 (컷이 끝나면 지움)
        private readonly List<GameObject> keep = new List<GameObject>();   // 남는 큰 균열 (다시 틀면 지움)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { inst = null; }

        public static void Play(Station st, System.Action onDone)
        {
            if (Active) return;
            if (inst == null) inst = new GameObject("RocheCinematic").AddComponent<RocheCinematic>();
            inst.station = st;
            inst.done = onDone;
            inst.skip = false;
            inst.StartCoroutine(inst.Run());
        }

        public static void Skip() { if (Active) inst.skip = true; }

        private IEnumerator Run()
        {
            running = true;
            GameClock.Set(0f);
            PixelFx.Unscaled = true;   // v221 멈춘 시간에 폭발·연기가 굳은 채 화면에 남던 것 → 실제 시간으로 마저 사그라짐
            Voice("warn", 0.55f);        // v222 버저 → 낮은 경보 세 번
            yield return Fade(0f, 1f, FadeFromGame, null);

            foreach (GameObject g in keep) if (g != null) Destroy(g);
            keep.Clear();
            triton = TritonApproach.Inst != null ? TritonApproach.Inst.transform : null;
            TritonApproach.Hold = true;
            Vector3 o = station != null ? station.transform.position : Vector3.zero;
            Vector3 final = TritonApproach.Inst != null ? TritonApproach.Inst.PosAt(1f) : o + new Vector3(0f, 440f, 190f);
            Vector3 dF = (final - o).normalized;
            Vector3 side = Vector3.Cross(dF, Vector3.up);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
            Light sun = RenderSettings.sun != null ? RenderSettings.sun : FindSun();
            Vector3 lit = sun != null ? -sun.transform.forward : -dF;
            // v071 무너지는 쪽 = 정거장·해왕성을 보는 면 (햇빛 쪽으로 조금: 파인 자리가 명암으로 보이게) · v073 정거장 쪽에 더 가깝게
            Vector3 nep = (NeptuneCenter() - final).normalized;
            Vector3 sDir = -dF;   // 트리톤 중심 → 정거장
            Vector3 cDir = (sDir * 0.8f + nep * 0.2f + lit * 0.2f).normalized;
            // v076 컷 B 길 방향 q (해가 낮게 비추는 쪽) · 트리톤 극(UV 구의 꼭짓점이 모이는 곳)은 길에 수직으로 → 컷 B·C에 극이 안 보임
            Vector3 pl0 = Vector3.ProjectOnPlane(lit, sDir);
            if (pl0.sqrMagnitude < 1e-3f) pl0 = Vector3.ProjectOnPlane(side, sDir);
            pl0.Normalize();
            Vector3 q = (pl0 * BSunUp + Vector3.Cross(sDir, pl0).normalized * Mathf.Sqrt(1f - BSunUp * BSunUp)).normalized;
            Vector3 poleUp = Vector3.Cross(sDir, q).normalized;
            if (TritonApproach.Inst != null) TritonApproach.Inst.Up = poleUp;   // 게임으로 돌아가도 같은 자세 (깎인 면·판이 돌지 않게)
            if (triton != null)
            {
                triton.SetPositionAndRotation(final, Quaternion.LookRotation(-dF, poleUp));   // 무한 모드에서 머무는 자세 기준으로 깎음
                brk = TritonBreak.Attach(triton.gameObject, cDir);
                triton.localScale = Vector3.one * brk.BaseScale * TritonScale;
                brk.SetOccluder(true);   // v073 컷 동안 트리톤 뒤 정거장이 가려지게
            }
            float R = triton != null ? triton.lossyScale.x * 0.5f : 220f;
            crustTileM = 2f * Mathf.PI * R / TritonArt.CrustTile.x;   // v077 겉면 텍스처 한 장이 덮는 길이 (≈ 345m)

            // ── 컷 A: 화면 밖 오른쪽 아래에서 거대한 트리톤이 천천히 떠오름 (v072 가깝게 · 위로 · 왼쪽으로 조금) ──
            if (!skip)
            {
                Vector3 p = o + Quaternion.Euler(0f, AYaw, 0f) * ACamDir.normalized * ACamDist;
                camRot = Rolled(Quaternion.LookRotation((o - p).normalized, Vector3.up), ARoll);
                camPos = p;
                camFov = AFov;
                camOn = true;
                brk?.Set(BreakA);
                Voice("a", 0.95f);
                Quaternion turn0 = Quaternion.LookRotation((o - (p + camRot * ATriton0)).normalized, poleUp);
                Quaternion turn1 = Quaternion.LookRotation((o - (p + camRot * ATriton1)).normalized, poleUp);
                yield return Shot(ShotA, t =>
                {
                    float e = Mathf.Lerp(t, 1f - (1f - t) * (1f - t), 0.5f);   // 거의 일정한 속도 · 끝에서 살짝 느려짐 (불쑥 나오지 않게)
                    Vector3 l = Vector3.Lerp(ATriton0, ATriton1, e);
                    camPos = Vector3.Lerp(p, o, 0.03f * t);
                    if (triton != null)
                    {
                        Vector3 w = camPos + camRot * l;
                        triton.SetPositionAndRotation(w, Quaternion.Slerp(turn1, turn0, (1f - e) * ATurn));   // v074 천천히 (위성처럼)
                    }
                });
            }

            // ── 컷 B: 무너지는 쪽 둘레(햇빛 받는 쪽)를 낮게 빠르게 날며 · 발밑에서 큰 단층이 앞으로 달려가며 벌어지고
            //          양옆 지각 판이 차례로 뜯겨 솟음 · 사방에서 갈래 균열이 뻗고 부스러기가 터져 나옴 (v072 강화) ──
            if (triton != null) triton.SetPositionAndRotation(final, Quaternion.LookRotation(-dF, poleUp));
            if (!skip && triton != null)
            {
                // v073 길 = 정거장 쪽 끝(sDir)에서 a도 떨어진 자리 · 정거장 쪽으로 날아감 · v076 해가 낮게 옆에서 비추는 쪽(q) · 극은 길 옆으로 멀리
                Vector3 pl = q;
                Vector3 lat = poleUp;   // 길 옆
                float a0 = BArc0 * Mathf.Deg2Rad, a1 = BArc1 * Mathf.Deg2Rad;
                Vector3 Along(float a, float off) => (sDir * Mathf.Cos(a) + pl * Mathf.Sin(a) + lat * off).normalized;

                brk?.Set(BreakB0);
                var cracks = new List<RocheCrack>();
                var plan = new List<(float at, RocheCrack c, float f, float sgn, float mul)>();
                var bursts = new List<(float at, RocheCrack c)>();
                // 큰 단층: 카메라 바로 뒤에서 시작해 앞으로 달려감 (거의 곧게) · 끝이 지나간 자리 양옆 판이 뜯김
                {
                    Vector3 d0 = Along(a0 + 0.03f, 0.015f);
                    const int segs = 44;
                    const float segLen = 6f;
                    float pps = BFaultSpeed / segLen;
                    var fault = new RocheCrack(brk, final, R, d0, Vector3.ProjectOnPlane(sDir, d0), segs, segLen / R, 9f, 0.1f, pps, 1.5f, triton, 9f);
                    cracks.Add(fault);
                    temp.Add(fault.go);
                    for (int i = 3; i < segs; i += 2)
                        for (int sg = -1; sg <= 1; sg += 2)
                            plan.Add((0.1f + (i + Random.Range(0.5f, 2f)) / pps, fault, (float)i / segs, sg, Random.Range(1.1f, 1.6f)));
                }
                // 갈래 균열 (+곁가지) · 시작할 때 부스러기가 터져 나옴 · 자라는 동안 판 2~3장
                for (int i = 0; i < BCracks; i++)
                {
                    float ts = Random.Range(0f, ShotB * 0.75f);
                    float k = Mathf.Clamp01(ts / ShotB + Random.Range(0.06f, 0.3f));   // 카메라보다 조금 앞
                    Vector3 d0 = Along(Mathf.Lerp(a0, a1, k), Random.Range(-0.2f, 0.2f));
                    Vector3 hd = Quaternion.AngleAxis(Random.Range(-50f, 50f), d0) * (Random.value < 0.5f ? lat : -lat);
                    int segs = Random.Range(12, 24);
                    float segLen = Random.Range(4f, 7f), pps = Random.Range(80f, 130f) / segLen;
                    var c = new RocheCrack(brk, final, R, d0, hd, segs, segLen / R, Random.Range(2.5f, 5f), ts, pps, 1.5f, triton, 26f);
                    cracks.Add(c);
                    temp.Add(c.go);
                    bursts.Add((ts, c));
                    float grow = segs / pps;
                    int slabs = Random.Range(2, 4);
                    for (int j = 0; j < slabs; j++) plan.Add((ts + grow * Random.Range(0.25f, 0.9f), c, -1f, 0f, 1f));
                    int branches = Random.Range(0, 3);
                    for (int j = 0; j < branches; j++)
                    {
                        float f = Random.Range(0.25f, 0.75f);
                        Vector3 bd = c.Dir(f);
                        Vector3 bh = Quaternion.AngleAxis(Random.Range(35f, 70f) * (Random.value < 0.5f ? 1f : -1f), bd) * c.Heading(f);
                        var b = new RocheCrack(brk, final, R, bd, bh, Random.Range(6, 13), segLen / R, Random.Range(1.5f, 3f), ts + f * grow, pps, 1.5f, triton, 26f);
                        cracks.Add(b);
                        temp.Add(b.go);
                    }
                }
                camFov = BFov;
                Voice("b", 1f);
                float camRad = -1f, nextBit = 0f, last = 0f, jolt = 0f;
                yield return Shot(ShotB, t =>
                {
                    float clock = t * ShotB, dt = Mathf.Max(0f, clock - last);
                    last = clock;
                    brk?.Set(Mathf.Lerp(BreakB0, BreakB1, t));
                    foreach (RocheCrack c in cracks) c.Tick(clock);
                    Vector3 u = Along(Mathf.Lerp(a0, a1, t), 0f);
                    Vector3 fw = Vector3.ProjectOnPlane(sDir, u).normalized;
                    // 땅이 꺼져도 높이는 부드럽게 따라감 (계단진 자리에서 튀지 않게)
                    float gr = brk != null ? (brk.SurfacePoint(u) - final).magnitude : R;
                    camRad = camRad < 0f ? gr : Mathf.Lerp(camRad, gr, 1f - Mathf.Exp(-dt * 3f));
                    jolt *= Mathf.Exp(-dt * 4f);
                    float sh = BShake * (0.6f + t) + jolt * 0.56f, now = Time.unscaledTime;
                    Vector3 jit = new Vector3(Mathf.PerlinNoise(now * 8f, 1.3f) - 0.5f, Mathf.PerlinNoise(2.1f, now * 7.5f) - 0.5f, 0f) * 2f * sh;
                    Quaternion basis = Quaternion.LookRotation(fw, u);
                    camPos = final + u * (camRad + BHeight) + basis * jit;
                    float pr = BPitch * Mathf.Deg2Rad;
                    Vector3 look = (fw * Mathf.Cos(pr) - u * Mathf.Sin(pr)).normalized;
                    camRot = Quaternion.LookRotation(look, u) * Quaternion.Euler(jit.y * 2f, jit.x * 0.8f, Mathf.Sin(t * 2.6f) * 8f + jit.x * 3f);
                    // 지각 판이 뜯겨 솟음 (밑은 빛나는 자리) · 가까우면 카메라가 들썩임
                    for (int i = plan.Count - 1; i >= 0; i--)
                        if (clock >= plan[i].at)
                        {
                            Vector3 at = Slab(plan[i].c, R, plan[i].f, plan[i].sgn, plan[i].mul);
                            if ((at - camPos).sqrMagnitude < 75f * 75f) jolt = Mathf.Min(jolt + 0.35f, 1.5f);
                            plan.RemoveAt(i);
                        }
                    // 균열이 터질 때 부스러기 한 무더기
                    for (int i = bursts.Count - 1; i >= 0; i--)
                        if (clock >= bursts[i].at)
                        {
                            Vector3 d = bursts[i].c.Dir(0f);
                            Vector3 at = (brk != null ? brk.SurfacePoint(d) : final + d * R) + d;
                            int n = Random.Range(6, 10);
                            for (int j = 0; j < n; j++)
                                temp.Add(RocheFrag.Spawn(at + Random.insideUnitSphere * 2f, (d + Random.insideUnitSphere * 0.6f).normalized * Random.Range(12f, 28f), Random.Range(1.2f, 4f), 6f).gameObject);
                            bursts.RemoveAt(i);
                        }
                    // 자란 균열에서 잔 부스러기가 계속 솟음
                    nextBit -= dt;
                    while (nextBit <= 0f && cracks.Count > 0)
                    {
                        nextBit += 0.035f;
                        RocheCrack c = cracks[Random.Range(0, cracks.Count)];
                        float g = c.Grown(clock);
                        if (g < 0.15f) continue;
                        Vector3 d = c.Dir(Random.Range(0f, Mathf.Min(1f, g)));
                        Vector3 at = (brk != null ? brk.SurfacePoint(d) : final + d * R) + d;
                        temp.Add(RocheFrag.Spawn(at, d * Random.Range(10f, 24f) + Random.insideUnitSphere * 5f, Random.Range(1.5f, 5f), 6f).gameObject);
                    }
                });
                foreach (GameObject g in temp) if (g != null) Destroy(g);
                temp.Clear();
            }

            // ── 컷 C: 정거장 너머 코앞의 트리톤 · v072 정거장 쪽 면이 큰 대륙판 여러 장으로 쪼개져 천천히 벌어짐
            //          (틈은 빛나고, 가운데 이미 떨어져 나간 자리로 빛나는 속이 보임) · 틈에서 잔해가 조금씩 ──
            var plates = new List<TritonPlate>();
            if (!skip && brk != null)
            {
                Vector3 p0 = o - dF * CBack + side * CSide, look = Vector3.Lerp(o, final, CLook);
                camFov = CFov;
                brk.SetZone(CCapCos - 0.06f, 0.95f);   // v073 깎이는 자리 = 판 밑 (판 밖은 거의 그대로)
                plates.AddRange(brk.MakePlates(CPlates, CSmallPlates, CHoles, CCapCos, CPlateThick, CPlateOut, CPlateSpread, CPlateTilt, sDir, CPlatePull));
                foreach (TritonPlate p in plates) keep.Add(p.gameObject);
                var plan = new List<(float at, int kind)>();
                float Early(float max) => 0.1f + max * Random.value * Random.value * 0.5f + max * Random.value * 0.5f;   // 앞쪽에 몰림
                for (int i = 0; i < CHuge; i++) plan.Add((Early(3f), 3));
                for (int i = 0; i < CLarge; i++) plan.Add((Early(4.5f), 2));
                for (int i = 0; i < CMedium; i++) plan.Add((Early(5.5f), 1));
                for (int i = 0; i < CSmall; i++) plan.Add((Early(6.2f), 0));
                Voice("c", 1f);   // v222 예전 = 큰 폭발음을 느리게 돌린 것 하나
                yield return Shot(ShotC, t =>
                {
                    float clock = t * ShotC;
                    brk.Set(Mathf.Lerp(BreakB1, BreakC, Mathf.Min(1f, t * 2f)));
                    float pe = Mathf.Lerp(t, 1f - (1f - t) * (1f - t), 0.5f);   // 처음 쪼개질 때 조금 빠르고 점점 느긋하게
                    foreach (TritonPlate p in plates) p.SetProgress(pe);
                    camPos = Vector3.Lerp(p0, look, CPush * Mathf.SmoothStep(0f, 1f, t));
                    camRot = Quaternion.LookRotation((look - camPos).normalized, Vector3.up);
                    for (int i = plan.Count - 1; i >= 0; i--)
                        if (clock >= plan[i].at)
                        {
                            // 판 틈(가장자리)에서 나와 정거장 쪽으로
                            Vector3 at = plates.Count > 0 ? plates[Random.Range(0, plates.Count)].RandomRim() : brk.SurfacePoint(RandomCap(cDir, 0f, 30f));
                            Chunk(plan[i].kind, at, final, dF, side);
                            plan.RemoveAt(i);
                        }
                });
            }

            // ── 끝: 무너진 채로 고정 (건너뛰었으면 판을 벌어진 자리에 바로 만듦) · 게임으로 ──
            brk?.SetOccluder(false);   // 게임에선 트리톤 쪽 적·데브리가 가려지면 안 됨
            if (brk != null && plates.Count == 0)
            {
                brk.SetZone(CCapCos - 0.06f, 0.95f);
                plates.AddRange(brk.MakePlates(CPlates, CSmallPlates, CHoles, CCapCos, CPlateThick, CPlateOut, CPlateSpread, CPlateTilt, sDir, CPlatePull));
                foreach (TritonPlate p in plates) keep.Add(p.gameObject);
            }
            foreach (TritonPlate p in plates) if (p != null && p.Progress < 1f) p.SetProgress(1f);   // 건너뛰었으면 벌어진 자리로
            brk?.Set(BreakC);
            brk?.Tangents();   // v076 마지막 모양으로 탄젠트 정리
            foreach (GameObject g in temp) if (g != null) Destroy(g);
            temp.Clear();
            fade = 1f;
            camOn = false;
            PixelFx.Unscaled = false;
            Voice(null, 0f);
            TritonApproach.Hold = false;
            GameClock.Set(1f);
            running = false;   // 게임 입력·시간 되돌림 (검정에서 걷히는 동안은 화면만)
            done?.Invoke();
            yield return Fade(1f, 0f, BackIn, null);
        }

        // 컷 B: 균열 옆에서 지각 판 하나가 뜯겨 솟음 + 그 밑 빛나는 자리 (f < 0 = 아무 데나 · sgn 0 = 아무 쪽) → 판 자리
        private Vector3 Slab(RocheCrack c, float R, float f, float sgn, float mul)
        {
            if (f < 0f) f = Random.Range(0.2f, 0.8f);
            if (sgn == 0f) sgn = Random.value < 0.5f ? 1f : -1f;
            Vector3 d = c.Dir(f), h = c.Heading(f);
            Vector3 perp = Vector3.Cross(d, h).normalized * sgn;
            float off = Random.Range(6f, 12f) * mul / R;
            Vector3 dd = (d * Mathf.Cos(off) + perp * Mathf.Sin(off)).normalized;
            Vector3 at = brk != null ? brk.SurfacePoint(dd) : dd * R;
            float s = Random.Range(11f, 24f) * mul;
            Vector3 sc = new Vector3(s, s * Random.Range(0.18f, 0.3f), s * Random.Range(0.6f, 0.9f));
            Quaternion rot = Quaternion.LookRotation(h, dd) * Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f);
            temp.Add(RocheFrag.Wound(at + dd * 0.4f, rot, new Vector3(sc.x * 0.85f, 1.2f, sc.z * 0.85f)));
            Vector3 v = dd * Random.Range(9f, 18f) + perp * Random.Range(2f, 6f) + Random.insideUnitSphere * 2f;
            // v077 판 모양 메시 · 윗면은 땅과 같은 축척의 겉면 텍스처 · 옆·밑은 어두운 속
            Material top = TritonArt.Cracking(), side = TritonArt.MantleLit();
            RocheFrag slab = top != null
                ? RocheFrag.SpawnSlab(at, rot * Quaternion.Euler(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f)), sc, v, perp * Random.Range(20f, 55f) + Random.insideUnitSphere * 10f, 6f, top, side, crustTileM)
                : RocheFrag.Spawn(at, rot * Quaternion.Euler(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f)), sc, v, perp * Random.Range(20f, 55f) + Random.insideUnitSphere * 10f, 6f);
            slab.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;   // v076 낮은 해에 판 그림자
            temp.Add(slab.gameObject);
            return at;
        }

        // 컷 C: 판 틈에서 나오는 잔해 하나 (0 작은 · 1 중간 · 2 큰 · 3 아주 큰). 크고 느릴수록 커 보임 · 정거장 쪽으로 천천히 흘러감
        //  v074 모양 섞음 (길쭉한 조각 · 납작한 판 · 덩어리 / 돌 메시 12종) · 큰 것은 산산조각 난 지각, 작은 것은 부서진 돌 텍스처
        //  v077 파편이 거의 안 보였음 (느려서 틈 안에 머묾) → 더 빨리 틈 밖으로 튀어나옴(바깥 성분 ↑) · 큰 것·중간 절반은 지각 판 조각
        //       (윗면 = 땅과 같은 겉면 · 옆·밑 = 어두운 속) · 작은 돌은 어두운 속 색
        private void Chunk(int kind, Vector3 at, Vector3 center, Vector3 dF, Vector3 side)
        {
            Vector3 d = (at - center).normalized;
            float s, sp, spin, life, outw;
            switch (kind)
            {
                case 3: s = Random.Range(30f, 55f); sp = Random.Range(2f, 4f); spin = Random.Range(1.5f, 4f); life = 150f; outw = 0.45f; break;
                case 2: s = Random.Range(16f, 28f); sp = Random.Range(3f, 6f); spin = Random.Range(3f, 8f); life = 120f; outw = 0.55f; break;
                case 1: s = Random.Range(8f, 15f); sp = Random.Range(5f, 10f); spin = Random.Range(6f, 15f); life = 90f; outw = 0.65f; break;
                default: s = Random.Range(2f, 6f); sp = Random.Range(8f, 16f); spin = Random.Range(15f, 40f); life = 60f; outw = 0.75f; break;
            }
            bool slab = kind >= 2 || (kind == 1 && Random.value < 0.5f);
            Vector3 sc;
            float shape = Random.value;
            if (slab) sc = new Vector3(s, s * Random.Range(0.2f, 0.32f), s * Random.Range(0.65f, 1f));                                              // 지각 판 조각
            else if (shape < 0.35f) sc = new Vector3(s * Random.Range(0.4f, 0.6f), s * Random.Range(0.3f, 0.45f), s * Random.Range(1.2f, 1.6f));   // 길쭉한 조각
            else sc = new Vector3(s * Random.Range(0.8f, 1.2f), s * Random.Range(0.6f, 1f), s * Random.Range(0.8f, 1.2f));                         // 덩어리
            Quaternion rot = Random.rotation;
            if (slab)
            {
                Vector3 tg = Vector3.Cross(d, side);
                if (tg.sqrMagnitude < 1e-4f) tg = Vector3.Cross(d, Vector3.up);
                rot = Quaternion.LookRotation(tg.normalized, d) * Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f));
                at -= d * s * 0.15f;   // 반쯤 묻힌 채로 떨어져 나옴
            }
            else at += d * s * 0.3f;   // 틈 위로 (판에 가려 안 보이던 것)
            Vector3 v = (-dF * (1f - outw) + d * outw + Random.insideUnitSphere * 0.2f).normalized * sp;   // v073 정거장 쪽으로 · v077 틈 밖으로 더
            Material top = TritonArt.Cracking();
            if (slab && top != null)
                RocheFrag.SpawnSlab(at, rot, sc, v, Random.onUnitSphere * spin, life, top, TritonArt.MantleLit(), crustTileM);
            else
            {
                RocheFrag f = RocheFrag.Spawn(at, rot, sc, v, Random.onUnitSphere * spin, life, TritonArt.Debris(), DebrisArt.RandomMesh(Random.value < 0.5f));
                var mr = f.GetComponent<MeshRenderer>();
                mr.sharedMaterial = Random.value < 0.6f ? (TritonArt.MantleLit() ?? mr.sharedMaterial) : mr.sharedMaterial;   // 속에서 부서져 나온 얼음 · 돌
                float k = Mathf.Max(0.35f, s / crustTileM);
                RocheFrag.Tile(mr, k, k);   // 작은 돌에 텍스처가 촘촘히 반복되지 않게
            }
        }

        private static Vector3 RandomCap(Vector3 axis, float minDeg, float maxDeg)
        {
            axis.Normalize();
            Vector3 t = Vector3.ProjectOnPlane(Random.onUnitSphere, axis);
            if (t.sqrMagnitude < 1e-4f) t = Vector3.ProjectOnPlane(Vector3.up, axis);
            if (t.sqrMagnitude < 1e-4f) t = Vector3.ProjectOnPlane(Vector3.right, axis);
            float a = Random.Range(minDeg, maxDeg) * Mathf.Deg2Rad;
            return (axis * Mathf.Cos(a) + t.normalized * Mathf.Sin(a)).normalized;
        }

        private static Vector3 NeptuneCenter()
        {
            GameObject n = GameObject.Find("Neptune");
            return n != null ? n.transform.position : NeptuneBody.Center;
        }

        // 한 컷: 들어올 때 검정에서 걷히고, 끝날 때 다시 검정 (건너뛰면 바로 끝)
        //  v073 마우스 왼쪽/오른쪽 클릭 = 다음 컷 (그 자리에서 멈춘 채 검정으로)
        private IEnumerator Shot(float len, System.Action<float> tick)
        {
            float t = 0f, outT = -1f;
            nextCut = false;
            while (t < len && !skip)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (nextCut && outT < 0f) outT = 0f;
                if (outT >= 0f)
                {
                    outT += dt;
                    fade = Mathf.Max(fade, Mathf.Clamp01(outT / CutOut));
                    if (outT >= CutOut) break;
                }
                else
                {
                    t += dt;
                    tick(Mathf.Clamp01(t / len));
                    fade = t < CutIn ? 1f - t / CutIn : t > len - CutOut ? (t - (len - CutOut)) / CutOut : 0f;
                }
                yield return null;
            }
            nextCut = false;
            fade = 1f;
        }

        private IEnumerator Fade(float a, float b, float len, System.Action<float> tick)
        {
            float t = 0f;
            while (t < len && !(skip && a < b))
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                fade = Mathf.Lerp(a, b, Mathf.Clamp01(t / len));
                tick?.Invoke(t / len);
                yield return null;
            }
            fade = b;
        }

        private static Quaternion Rolled(Quaternion q, float deg)
        {
            // 화면 축을 deg만큼 돌림 (양수 = 시계 반대로 → 아래쪽이 왼쪽으로)
            Vector3 f = q * Vector3.forward, r = q * Vector3.right, u = q * Vector3.up;
            float a = deg * Mathf.Deg2Rad;
            Vector3 u2 = -r * Mathf.Sin(a) + u * Mathf.Cos(a);
            return Quaternion.LookRotation(f, u2);
        }

        // ── v222 연출 소리 (사용자 12-26: 지금은 허접하고 유리 깨지는 소리도 남) ──
        //  컷마다 한 덩어리로 만든 소리 (Resources/Sound/Roche · ArtSource/Sound/gen_roche_sounds.py): 경보 → 떠오르는 트리톤 → 갈라지는 땅 → 쪼개지는 대륙판
        //  컷이 바뀌면 앞 소리는 0.7초에 걸쳐 물러남 (울림이 뚝 끊기지 않게) · 건너뛰면 빨리
        private readonly AudioSource[] voices = new AudioSource[2];
        private readonly float[] voiceVol = new float[2];
        private int voiceIx;
        private void Voice(string file, float vol)
        {
            voiceVol[voiceIx] = 0f;
            if (file == null) return;
            AudioClip clip = Resources.Load<AudioClip>("Sound/Roche/" + file);
            if (clip == null) return;
            voiceIx = 1 - voiceIx;
            AudioSource a = voices[voiceIx];
            if (a == null)
            {
                a = voices[voiceIx] = gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                a.ignoreListenerPause = true;
                a.priority = 0;
            }
            a.Stop();
            a.clip = clip;
            a.volume = voiceVol[voiceIx] = vol * GameSettings.SfxVol;
            a.Play();
        }
        private void VoiceStep()
        {
            for (int i = 0; i < 2; i++)
            {
                AudioSource a = voices[i];
                if (a == null || !a.isPlaying) continue;
                float to = skip && running ? 0f : voiceVol[i];
                if (a.volume != to) a.volume = Mathf.MoveTowards(a.volume, to, Time.unscaledDeltaTime * (skip ? 4f : 1.4f) * Mathf.Max(0.1f, GameSettings.SfxVol));
                if (to <= 0f && a.volume <= 0.001f) a.Stop();
            }
        }
        void OnDestroy() { if (running) PixelFx.Unscaled = false; }

        private static Light FindSun()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) return l;
            return null;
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

        // 화면 덮개: 위아래 검은 띠 · 검정 페이드 · 건너뛰기 안내 (GrayboxHUD는 컷 동안 게임 화면만 그리고 UI는 안 그림)
        private GUIStyle hint;
        void OnGUI()
        {
            if (!running && fade <= 0.001f) return;
            GUI.depth = -100;   // HUD 위
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            if (camOn)
            {
                float bar = Mathf.Round(Screen.height * 0.11f);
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
            if (running)
            {
                if (hint == null) hint = new GUIStyle(GUI.skin.label) { font = UIFont.Regular, alignment = TextAnchor.MiddleRight };
                hint.fontSize = UIFont.Px(14f * Screen.height / 1080f);
                hint.normal.textColor = new Color(0.6f, 0.62f, 0.66f, 0.8f);
                GUI.Label(new Rect(0f, Screen.height * 0.92f, Screen.width - 24f, Screen.height * 0.06f), "Esc · 스페이스 = 건너뛰기", hint);
            }
        }

        void Update()
        {
            VoiceStep();
            if (running && (GB.Pressed(UnityEngine.InputSystem.Key.Escape) || GB.Pressed(UnityEngine.InputSystem.Key.Space))) skip = true;
            if (running && camOn && (GB.LMBDown || GB.RMBDown)) nextCut = true;   // v073 클릭 = 다음 컷
        }
    }

    // 트리톤 깎기: 고운 구 메시를 복사해 무너지는 쪽(cDir) 반구를 들쭉날쭉하게 파냄 (0~1)
    //  v071 계단진 덩어리 자리(뜯겨 나간 느낌) · 속에 빛나는 핵(CoreRatio)을 넣어 깊이 파인 곳에서 드러남 · 메시 더 촘촘히 (트리톤이 두 배라)
    public class TritonBreak : MonoBehaviour
    {
        // v074 속 구조 (반지름 비율): 겉 지각 → 얼음 맨틀(깎인 자리) → 크라이오마그마층 CoreRatio → 암석·금속 핵 RockRatio
        public const float CoreRatio = 0.62f, RockRatio = 0.42f;
        public const float DeepCut = 0.035f;   // 이보다 깊이 깎인 삼각형 = 얼음 맨틀 재질 (≈ 8m)
        public float BaseScale { get; private set; }   // 처음 크기 (다시 틀어도 두 배의 두 배가 되지 않게)
        private Mesh mesh, cryoMesh;
        private Vector3[] baseV, work, cryoBase, cryoWork;
        private float[] depthV, zoneV;
        private int[] allTris;
        private bool blend;                                   // v221 한 재질로 섞음 (예전 = 삼각형마다 셋 중 하나)
        private readonly List<Vector2> brkUv = new List<Vector2>();   // (깊이 · 안쪽 정도)
        private readonly List<int>[] parts = { new List<int>(), new List<int>(), new List<int>() };
        private Vector3 cLocal;
        private float amount = -1f, tanAmount = -1f;
        private GameObject core, rockCore, occluder;
        private float zoneLo = 0.22f, zoneHi = 0.85f;   // 깎이는 자리: 무너지는 중심과의 dot이 lo부터 hi까지 점점 깊게
        private static Material occMat;

        public static TritonBreak Attach(GameObject go, Vector3 cWorld)
        {
            var b = go.GetComponent<TritonBreak>();
            if (b == null)
            {
                b = go.AddComponent<TritonBreak>();
                b.BaseScale = go.transform.localScale.x;
            }
            b.cLocal = go.transform.InverseTransformDirection(cWorld).normalized;
            if (b.mesh == null)
            {
                var mf = go.GetComponent<MeshFilter>();
                b.mesh = Instantiate(GB.UvSphere(192));
                b.mesh.name = "TritonBroken";
                b.mesh.MarkDynamic();
                b.baseV = b.mesh.vertices;
                b.allTris = b.mesh.triangles;
                b.work = new Vector3[b.baseV.Length];
                b.depthV = new float[b.baseV.Length];
                b.zoneV = new float[b.baseV.Length];
                if (mf != null) mf.sharedMesh = b.mesh;
                // v074 겉면 · 갈라지는 자리 · 깊이 깎인 자리(얼음 맨틀) 세 재질 (텍스처가 없으면 원래 재질 그대로)
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    Material bl = TritonArt.Blend();
                    b.blend = bl != null;
                    Material m0 = TritonArt.Surface() ?? mr.sharedMaterial;
                    Material m1 = TritonArt.Cracking() ?? m0, m2 = TritonArt.MantleLit() ?? m0;
                    mr.sharedMaterials = b.blend ? new[] { bl } : new[] { m0, m1, m2 };
                }
            }
            if (b.core == null) b.MakeCore(go.transform);
            b.zoneLo = 0.22f; b.zoneHi = 0.85f;
            b.amount = -1f;
            b.tanAmount = -1f;
            return b;
        }

        // v073 깎이는 자리를 바꿈 (컷 C: 판 밑만)
        public void SetZone(float lo, float hi)
        {
            zoneLo = lo; zoneHi = hi;
            amount = -1f;   // 다음 Set에서 다시 깎음
            tanAmount = -1f;
        }

        // v073 가림막: 배경(트리톤)은 정거장보다 먼저 따로 그려져 정거장이 늘 위에 보임 → 컷 동안만 같은 메시를 정거장 카메라에
        //  '깊이만' 그려 트리톤 뒤 정거장을 가림 (URP Unlit · 색 섞기 Zero/One = 색은 그대로 · 깊이만 씀 · 정거장보다 먼저)
        public void SetOccluder(bool on)
        {
            if (on && occluder == null && mesh != null)
            {
                if (occMat == null)
                {
                    Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                    if (sh != null)
                    {
                        occMat = new Material(sh) { name = "TritonOccluder" };
                        occMat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
                        occMat.SetFloat("_Surface", 1f);
                        occMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                        occMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                        occMat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.Zero);
                        occMat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                        occMat.SetFloat("_ZWrite", 1f);
                        occMat.renderQueue = 1990;
                    }
                }
                if (occMat != null)
                {
                    occluder = new GameObject("TritonOccluder");
                    occluder.layer = GB.StationLayer;
                    occluder.transform.SetParent(transform, false);
                    occluder.AddComponent<MeshFilter>().sharedMesh = mesh;   // 깎이는 메시를 그대로 같이 씀
                    var mr = occluder.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = blend ? new[] { occMat } : new[] { occMat, occMat, occMat };   // 예전 방식이면 메시가 세 덩어리(겉면·갈라짐·맨틀)
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
            if (occluder != null) occluder.SetActive(on);
        }

        // v074 속: 크라이오마그마층 구(가운데가 함께 깎여 핵이 보임) + 암석·금속 핵 구 · 둘 다 언릿 (텍스처가 없으면 v071 주황 발광 구)
        private void MakeCore(Transform t)
        {
            Material cm = TritonArt.Cryomagma(), rm = TritonArt.RockyCore();
            if (cm == null)
            {
                cm = GB.Glow(new Color(1f, 0.42f, 0.16f), 1.5f);
                Texture2D tex = Resources.Load<Texture2D>("Debris/ice_cracks_pixel");
                if (tex != null)
                {
                    cm.SetTexture("_BaseMap", tex);
                    cm.SetTexture("_EmissionMap", tex);
                    cm.SetTextureScale("_BaseMap", new Vector2(3f, 1.5f));
                }
            }
            core = GB.SphereHi("TritonCore", t, Vector3.zero, CoreRatio, cm, Vector3.zero, 96);
            core.layer = GB.BackdropLayer;
            var mf = core.GetComponent<MeshFilter>();
            if (mf != null)
            {
                cryoMesh = Instantiate(mf.sharedMesh);
                cryoMesh.name = "TritonCryoBroken";
                cryoMesh.MarkDynamic();
                cryoBase = cryoMesh.vertices;
                cryoWork = new Vector3[cryoBase.Length];
                mf.sharedMesh = cryoMesh;
            }
            if (rm != null)
            {
                rockCore = GB.SphereHi("TritonRockCore", t, Vector3.zero, RockRatio, rm, Vector3.zero, 64);
                rockCore.layer = GB.BackdropLayer;
            }
        }

        // 단위 방향(로컬)의 반지름 비율 (1 = 원래) · w = 깎이는 자리 안쪽 정도 (0~1)
        private float Radius(Vector3 d, out float w)
        {
            float a = Vector3.Dot(d, cLocal);
            w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(zoneLo, zoneHi, a));
            if (w <= 0f) return 1f;
            float n = Mathf.PerlinNoise(d.x * 3.1f + d.y * 1.7f + 10f, d.z * 3.3f - d.y * 2.2f + 10f);
            float n2 = Mathf.PerlinNoise(d.x * 9f + 3f, d.z * 9f + d.y * 5f + 7f);
            float blk = Terrace(Mathf.PerlinNoise(d.x * 6.5f - d.z * 2f + 21f, d.y * 6.5f + d.z * 3f + 4f) * 4f) * 0.25f;   // 계단진 덩어리 (뜯겨 나간 자리)
            float depth = amount * w * (0.28f + 0.38f * n + 0.1f * n2 + 0.16f * blk);
            // 가장자리 단층: 깎인 곳 둘레가 계단처럼 꺾임
            //  v221 메시 한 칸(4~7m)보다 급한 계단은 톱니로 깨져 보임 → 두세 칸에 걸친 비탈로 (자리의 안팎 끝도 서서히)
            depth += amount * 0.05f * Terrace(n2 * 3f + 0.5f) * Mathf.Clamp01((w - 0.02f) / 0.12f) * Mathf.Clamp01((0.52f - w) / 0.12f);
            return 1f - depth;
        }
        private static float Terrace(float x) { float f = Mathf.Floor(x); return f + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.88f, x - f)); }
        private float Radius(Vector3 d) => Radius(d, out _);

        // 크라이오마그마층 반지름 비율 (트리톤 기준): 무너지는 한가운데만 함께 깎여 핵이 드러남
        private float CryoRadius(Vector3 d)
        {
            float a = Vector3.Dot(d, cLocal);
            float wc = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(zoneHi - 0.12f, 1f, a));
            if (wc <= 0f) return CoreRatio;
            float n = Mathf.PerlinNoise(d.x * 4.3f + 51f, d.z * 4.3f + d.y * 2.6f + 9f);
            return CoreRatio * (1f - amount * wc * (0.2f + 0.38f * n));
        }

        public void Tangents()
        {
            if (mesh == null || Mathf.Abs(amount - tanAmount) < 1e-4f) return;
            mesh.RecalculateTangents();
            tanAmount = amount;
        }

        public void Set(float a)
        {
            a = Mathf.Clamp01(a);
            if (mesh == null || Mathf.Abs(a - amount) < 0.004f) return;
            amount = a;
            for (int i = 0; i < baseV.Length; i++)
            {
                Vector3 d = baseV[i] * 2f;
                float r = Radius(d, out float w);
                work[i] = baseV[i] * r;
                depthV[i] = 1f - r;
                zoneV[i] = w;
            }
            mesh.vertices = work;
            if (blend)   // v221 깊이·안쪽 정도를 꼭짓점에 실어 셰이더가 점마다 섞음
            {
                brkUv.Clear();
                for (int i = 0; i < depthV.Length; i++) brkUv.Add(new Vector2(depthV[i], zoneV[i]));
                mesh.SetUVs(1, brkUv);
                TritonArt.SetGlow(a);
            }
            else SplitTris();
            mesh.RecalculateNormals();
            // v076 깎인 모양에 맞춰 법선 맵 방향도 (매 프레임은 무거워서 0.05씩만 · 원래 구의 탄젠트로도 거의 맞음)
            if (Mathf.Abs(a - tanAmount) >= 0.05f || a >= 1f) { mesh.RecalculateTangents(); tanAmount = a; }
            if (cryoMesh != null)
            {
                for (int i = 0; i < cryoBase.Length; i++)
                {
                    Vector3 d = cryoBase[i] * 2f;
                    cryoWork[i] = cryoBase[i] * (CryoRadius(d) / CoreRatio);
                }
                cryoMesh.vertices = cryoWork;
                cryoMesh.RecalculateNormals();
            }
        }

        private void SplitTris()
        {
            // v074 삼각형 나누기: 0 겉면 · 1 갈라지는 자리(깎이는 자리 안, 얕음) · 2 깊이 깎인 자리(얼음 맨틀)
            foreach (List<int> l in parts) l.Clear();
            for (int t = 0; t < allTris.Length; t += 3)
            {
                int i0 = allTris[t], i1 = allTris[t + 1], i2 = allTris[t + 2];
                float dm = Mathf.Max(depthV[i0], Mathf.Max(depthV[i1], depthV[i2]));
                float wm = Mathf.Max(zoneV[i0], Mathf.Max(zoneV[i1], zoneV[i2]));
                List<int> l = dm > DeepCut ? parts[2] : wm > 0.01f ? parts[1] : parts[0];
                l.Add(i0); l.Add(i1); l.Add(i2);
            }
            mesh.subMeshCount = 3;
            for (int k = 0; k < 3; k++) mesh.SetTriangles(parts[k], k, false);
        }

        // v076 측지구 (단위 구, 바깥에서 보이게 감김) · 한 번 만들어 둠
        private static Vector3[] icoV;
        private static int[] icoT;
        private static void Ico(int subdiv)
        {
            if (icoV != null) return;
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdiv; s++)
            {
                var mid = new Dictionary<long, int>();
                var nf = new List<int>(f.Count * 4);
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!mid.TryGetValue(key, out int m)) { m = v.Count; v.Add(((v[a] + v[b]) * 0.5f).normalized); mid[key] = m; }
                    return m;
                }
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.Add(a); nf.Add(ab); nf.Add(ca);
                    nf.Add(b); nf.Add(bc); nf.Add(ab);
                    nf.Add(c); nf.Add(ca); nf.Add(bc);
                    nf.Add(ab); nf.Add(bc); nf.Add(ca);
                }
                f = nf;
            }
            for (int i = 0; i < f.Count; i += 3)
            {
                Vector3 a = v[f[i]], b = v[f[i + 1]], c = v[f[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) { int t = f[i + 1]; f[i + 1] = f[i + 2]; f[i + 2] = t; }
            }
            icoV = v.ToArray();
            icoT = f.ToArray();
        }

        // v072 대륙판: 처음 구 겉면(깎기 전)을 무너지는 쪽에서 cells 조각으로 쪼갠 두꺼운 껍데기들 (트리톤 자식 · 같은 텍스처)
        //  - 조각 = 씨앗 방향에 가장 가까운 삼각형들 (경계는 노이즈로 들쭉날쭉) · 가운데 쪽 holes 조각은 만들지 않음 (이미 떨어져 나가 속이 보임)
        //  - 판 = 바깥 겉면(트리톤 재질) + 안쪽 면·옆벽(빛나는 속 재질) → 벌어진 틈이 빛남
        //  - 아래 깎인 몸통·핵은 그대로 (판이 덮고 있다가 벌어지면 보임)
        //  v073 pullWorld 쪽(정거장)으로 끌려감: 그쪽에 가까운 판일수록 많이 (pullFrac × 0.3~1) → 앞 판이 먼저 떨어져 나가며 틈이 벌어짐
        //  v074 smallCells = 작은 판 (사이사이에 끼워 크기를 다양하게: 씨앗 간격을 좁히고 영역을 조금 줄임 · 더 많이 끌려가고 더 기움)
        //  v076 바깥면 = 갈라지는 겉면(cracking) · 옆벽/안쪽 = 빛 받는 얼음 맨틀 · 측지구 삼각형으로 자름
        public List<TritonPlate> MakePlates(int cells, int smallCells, int holes, float capCos, float thick, float outFrac, float spreadFrac, float tiltDeg, Vector3 pullWorld, float pullFrac)
        {
            Vector3 pullLocal = transform.InverseTransformDirection(pullWorld).normalized;
            var plates = new List<TritonPlate>();
            if (mesh == null) return plates;
            // v076 판은 측지구(정이십면체 6번 쪼갬, 삼각형 한 변 ≈ 4m)에서 잘라 냄: UV 구의 가로세로 격자를 따라
            //  경계가 계단처럼 꺾이던 것 → 제각각 방향의 짧은 꺾임 (자연스러운 깨진 금) · UV는 방향에서 바로 (트리톤 UV 구와 같은 식)
            Ico(6);
            int[] tris = icoT;
            var bv = new Vector3[icoV.Length];
            var uv = new Vector2[icoV.Length];
            for (int i = 0; i < icoV.Length; i++)
            {
                Vector3 d = icoV[i];
                bv[i] = d * 0.5f;
                float su = Mathf.Atan2(d.z, d.x) / (2f * Mathf.PI);
                uv[i] = new Vector2(su < 0f ? su + 1f : su, Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI + 0.5f);
            }
            int triCount = tris.Length / 3;
            // 1. 씨앗: 무너지는 쪽 안에서 서로 떨어지게
            var seeds = new List<Vector3>();
            float maxA = Mathf.Acos(Mathf.Clamp(capCos + 0.08f, -1f, 1f)) * Mathf.Rad2Deg;
            float sepCos = Mathf.Cos(Mathf.Max(14f, maxA * 0.62f) * Mathf.Deg2Rad);
            for (int tries = 0; seeds.Count < cells && tries < 600; tries++)
            {
                if (tries == 300) sepCos = Mathf.Cos(Mathf.Max(10f, maxA * 0.4f) * Mathf.Deg2Rad);   // 잘 안 들어가면 간격을 줄임
                Vector3 tg = Vector3.ProjectOnPlane(Random.onUnitSphere, cLocal);
                if (tg.sqrMagnitude < 1e-4f) continue;
                float ang = Mathf.Acos(Random.Range(Mathf.Cos(maxA * Mathf.Deg2Rad), 1f));   // 넓이 고르게
                Vector3 d = (cLocal * Mathf.Cos(ang) + tg.normalized * Mathf.Sin(ang)).normalized;
                bool ok = true;
                foreach (Vector3 s in seeds) if (Vector3.Dot(s, d) > sepCos) { ok = false; break; }
                if (ok) seeds.Add(d);
            }
            seeds.Sort((x, y) => Vector3.Dot(y, cLocal).CompareTo(Vector3.Dot(x, cLocal)));   // 가운데부터 (앞쪽 holes개는 구멍)
            int bigCount = seeds.Count;
            float smallCos = Mathf.Cos(Mathf.Max(7f, maxA * 0.2f) * Mathf.Deg2Rad);
            for (int tries = 0; seeds.Count < bigCount + smallCells && tries < 600; tries++)
            {
                Vector3 tg = Vector3.ProjectOnPlane(Random.onUnitSphere, cLocal);
                if (tg.sqrMagnitude < 1e-4f) continue;
                float ang = Mathf.Acos(Random.Range(Mathf.Cos(maxA * Mathf.Deg2Rad), 1f));
                Vector3 d = (cLocal * Mathf.Cos(ang) + tg.normalized * Mathf.Sin(ang)).normalized;
                bool ok = true;
                foreach (Vector3 s in seeds) if (Vector3.Dot(s, d) > smallCos) { ok = false; break; }
                if (ok) seeds.Add(d);
            }
            float Weight(int k) => k >= bigCount ? 0.012f : 0f;   // 작은 판은 영역을 조금 줄임
            // 2. 삼각형 → 조각
            var owner = new int[triCount];
            for (int t = 0; t < triCount; t++)
            {
                Vector3 c = (bv[tris[t * 3]] + bv[tris[t * 3 + 1]] + bv[tris[t * 3 + 2]]).normalized;
                owner[t] = -1;
                float edgeN = Mathf.PerlinNoise(c.x * 6f + 31f, c.z * 6f + c.y * 3f + 17f) - 0.5f;
                if (Vector3.Dot(c, cLocal) < capCos + edgeN * 0.08f) continue;
                float best = -9f;
                for (int k = 0; k < seeds.Count; k++)
                {
                    float sc = Vector3.Dot(c, seeds[k]) - Weight(k) + 0.05f * (Mathf.PerlinNoise(c.x * 7f + k * 3.1f + 5f, c.z * 7f + c.y * 4f + k * 1.7f) - 0.5f);
                    if (sc > best) { best = sc; owner[t] = k; }
                }
            }
            // v077 조각 경계 다듬기: 삼각형 경계를 따라 지그재그(계단)로 보이던 금 → 경계 꼭짓점을 이웃 경계 꼭짓점 쪽으로 몇 번 당겨 매끄럽게
            //  (꼭짓점 자리는 이웃 조각과 같이 씀 → 틈이 안 생김 · 세 조각이 만나는 점은 그대로)
            {
                var firstTri = new Dictionary<long, int>(tris.Length);
                var nb = new Dictionary<int, List<int>>();
                void Link(int x, int y)
                {
                    if (!nb.TryGetValue(x, out List<int> l)) nb[x] = l = new List<int>(2);
                    if (!l.Contains(y)) l.Add(y);
                }
                for (int t = 0; t < triCount; t++)
                    for (int e = 0; e < 3; e++)
                    {
                        int x = tris[t * 3 + e], y = tris[t * 3 + (e + 1) % 3];
                        long key = x < y ? (long)x * 1000000L + y : (long)y * 1000000L + x;
                        if (!firstTri.TryGetValue(key, out int t2)) { firstTri[key] = t; continue; }
                        if (owner[t2] == owner[t]) continue;
                        Link(x, y); Link(y, x);
                    }
                var dirs = new Vector3[bv.Length];
                for (int i = 0; i < bv.Length; i++) dirs[i] = bv[i] * 2f;
                var moved = new Dictionary<int, Vector3>();
                for (int it = 0; it < 4; it++)
                {
                    moved.Clear();
                    foreach (KeyValuePair<int, List<int>> kv in nb)
                    {
                        if (kv.Value.Count != 2) continue;   // 세 조각이 만나는 점·끝점은 그대로
                        Vector3 avg = (dirs[kv.Value[0]] + dirs[kv.Value[1]]).normalized;
                        moved[kv.Key] = Vector3.Slerp(dirs[kv.Key], avg, 0.5f).normalized;
                    }
                    foreach (KeyValuePair<int, Vector3> kv in moved) dirs[kv.Key] = kv.Value;
                }
                foreach (int i in nb.Keys)
                {
                    Vector3 d = dirs[i];
                    bv[i] = d * 0.5f;
                    float su = Mathf.Atan2(d.z, d.x) / (2f * Mathf.PI);
                    uv[i] = new Vector2(su < 0f ? su + 1f : su, Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI + 0.5f);
                }
            }
            // 이음매·극의 겹친 꼭짓점을 하나로 (경계 판정용)
            var canon = new int[bv.Length];
            var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < bv.Length; i++)
            {
                Vector3Int q = Vector3Int.RoundToInt(bv[i] * 20000f);
                if (!weld.TryGetValue(q, out int ci)) { ci = i; weld[q] = i; }
                canon[i] = ci;
            }
            var mr0 = GetComponent<MeshRenderer>();
            // v076 바깥면 = 둘레와 같은 갈라지는 겉면(cracking, 같은 UV → 처음엔 이음매 없음) · 단면(옆벽/안쪽) = 빛 받는 얼음 맨틀 (네온처럼 빛나던 것 → 절벽처럼)
            Material outerMat = TritonArt.Cracking() ?? (mr0 != null ? mr0.sharedMaterial : null);
            Material innerMat = TritonArt.MantleLit() ?? (core != null ? core.GetComponent<MeshRenderer>().sharedMaterial : outerMat);
            float sIn = 1f - thick;
            // 3. 조각마다 두꺼운 껍데기 메시
            for (int k = holes; k < seeds.Count; k++)
            {
                var vs = new List<Vector3>();
                var us = new List<Vector2>();
                var outerT = new List<int>();
                var innerT = new List<int>();
                var outMap = new Dictionary<int, int>();
                var inMap = new Dictionary<int, int>();
                var edgeCount = new Dictionary<long, int>();
                var edgeInfo = new Dictionary<long, Vector3Int>();   // (a, b, 세 번째 꼭짓점) 원래 번호
                Vector3 pivot = seeds[k] * 0.5f * (1f - thick * 0.5f);
                int Out(int i)
                {
                    if (!outMap.TryGetValue(i, out int j)) { j = vs.Count; vs.Add(bv[i] - pivot); us.Add(uv[i]); outMap[i] = j; }
                    return j;
                }
                int In(int i)
                {
                    if (!inMap.TryGetValue(i, out int j)) { j = vs.Count; vs.Add(bv[i] * sIn - pivot); us.Add(uv[i]); inMap[i] = j; }
                    return j;
                }
                void Edge(int a, int b, int third)
                {
                    int ca = canon[a], cb = canon[b];
                    if (ca == cb) return;
                    long key = ca < cb ? (long)ca * 1000000L + cb : (long)cb * 1000000L + ca;
                    edgeCount.TryGetValue(key, out int n);
                    edgeCount[key] = n + 1;
                    if (n == 0) edgeInfo[key] = new Vector3Int(a, b, third);
                }
                for (int t = 0; t < triCount; t++)
                {
                    if (owner[t] != k) continue;
                    int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];
                    outerT.Add(Out(i0)); outerT.Add(Out(i1)); outerT.Add(Out(i2));
                    innerT.Add(In(i0)); innerT.Add(In(i2)); innerT.Add(In(i1));
                    Edge(i0, i1, i2); Edge(i1, i2, i0); Edge(i2, i0, i1);
                }
                if (outerT.Count == 0) continue;
                // 옆벽 (경계 모서리마다 바깥→안쪽 사각형, 판 바깥을 향하게)
                var rim = new List<Vector3>();
                foreach (var kv in edgeCount)
                {
                    if (kv.Value != 1) continue;
                    Vector3Int e = edgeInfo[kv.Key];
                    Vector3 oa = bv[e.x] - pivot, ob = bv[e.y] - pivot, ia = bv[e.x] * sIn - pivot, ib = bv[e.y] * sIn - pivot;
                    Vector3 mid = (bv[e.x] + bv[e.y]) * 0.5f;
                    Vector3 outward = Vector3.ProjectOnPlane(mid - bv[e.z], mid);
                    int j = vs.Count;
                    vs.Add(oa); vs.Add(ob); vs.Add(ib); vs.Add(ia);
                    // v076 단면 UV: 깊이 방향으로도 텍스처가 이어지게 (예전엔 위아래가 같은 UV → 세로 줄무늬) · v 1 = 반지름 0.5 구의 π 호
                    Vector2 dv = new Vector2(0f, thick * 0.5f / (0.5f * Mathf.PI));
                    us.Add(uv[e.x]); us.Add(uv[e.y]); us.Add(uv[e.y] + dv); us.Add(uv[e.x] + dv);
                    if (Vector3.Dot(Vector3.Cross(ob - oa, ib - oa), outward) >= 0f)
                    { innerT.Add(j); innerT.Add(j + 1); innerT.Add(j + 2); innerT.Add(j); innerT.Add(j + 2); innerT.Add(j + 3); }
                    else
                    { innerT.Add(j); innerT.Add(j + 2); innerT.Add(j + 1); innerT.Add(j); innerT.Add(j + 3); innerT.Add(j + 2); }
                    rim.Add(mid - pivot);
                }
                var m = new Mesh { name = "TritonPlate" };
                if (vs.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(vs);
                m.SetUVs(0, us);
                m.subMeshCount = 2;
                m.SetTriangles(outerT, 0);
                m.SetTriangles(innerT, 1);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                var go = new GameObject("TritonPlate");
                go.layer = GB.BackdropLayer;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = pivot;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { outerMat, innerMat };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SpaceLight.Apply(mr);
                // 움직임 (로컬 단위: 반지름 = 0.5): 정거장 쪽으로 끌려감(가까운 판일수록 많이) + 바깥으로 조금 + 옆으로 조금
                //  + 정거장 쪽 가장자리가 먼저 들리며 기울어짐
                Vector3 n0 = seeds[k];
                Vector3 away = Vector3.ProjectOnPlane(n0, cLocal);
                float spreadK = 1f;
                if (away.sqrMagnitude < 0.0025f) { away = Vector3.ProjectOnPlane(Random.onUnitSphere, n0); spreadK = 0.4f; }
                away.Normalize();
                float near = Mathf.InverseLerp(capCos, 1f, Vector3.Dot(n0, pullLocal));
                bool small = k >= bigCount;
                float pullK = Mathf.Lerp(0.3f, 1f, near * near) * Random.Range(0.85f, 1.15f) * (small ? 1.2f : 1f);
                Vector3 drift = (pullLocal * pullFrac * pullK + n0 * outFrac * Random.Range(0.75f, 1.25f) + away * spreadFrac * spreadK * Random.Range(0.7f, 1.3f)) * 0.5f;
                Vector3 lead = Vector3.ProjectOnPlane(pullLocal, n0);
                Vector3 axis = lead.sqrMagnitude > 1e-4f ? Vector3.Cross(n0, lead.normalized) : Vector3.Cross(n0, away);
                axis.Normalize();
                float tilt = -tiltDeg * Random.Range(0.5f, 1.2f) * (small ? 1.7f : 1f);   // 법선이 정거장 반대로 기움 = 정거장 쪽 가장자리가 들림
                var p = go.AddComponent<TritonPlate>();
                p.Init(pivot, drift, axis, tilt, rim.ToArray());
                plates.Add(p);
            }
            return plates;
        }

        // 세상 방향 → 보이는 겉면 세상 자리 (깎인 겉면, 핵이 드러난 곳은 핵 겉면)
        public Vector3 SurfacePoint(Vector3 worldDir)
        {
            Vector3 d = transform.InverseTransformDirection(worldDir).normalized;
            float r = Radius(d);
            if (core != null) r = Mathf.Max(r, Mathf.Max(CryoRadius(d), rockCore != null ? RockRatio : 0f));
            return transform.TransformPoint(d * 0.5f * r);
        }
    }

    // v072 대륙판 하나: 컷 동안 SetProgress(0~1)로 벌어짐 → 게임으로 돌아가면 아주 느리게 조금 더 (AfterMax까지)
    public class TritonPlate : MonoBehaviour
    {
        public const float AfterMax = 1.35f, AfterSeconds = 120f;
        private Vector3 basePos, drift, axis;
        private float tilt, p;
        private Vector3[] rim;
        public float Progress => p;

        public void Init(Vector3 pivot, Vector3 drift, Vector3 axis, float tilt, Vector3[] rim)
        {
            basePos = pivot; this.drift = drift; this.axis = axis; this.tilt = tilt; this.rim = rim;
            SetProgress(0f);
        }

        public void SetProgress(float v)
        {
            p = v;
            transform.localPosition = basePos + drift * v;
            transform.localRotation = Quaternion.AngleAxis(tilt * v, axis);
        }

        // 가장자리(틈) 아무 점 · 세상 자리
        public Vector3 RandomRim() => rim != null && rim.Length > 0 ? transform.TransformPoint(rim[Random.Range(0, rim.Length)]) : transform.position;

        void Update()
        {
            if (RocheCinematic.Active || p >= AfterMax || p <= 0f) return;
            SetProgress(Mathf.Min(AfterMax, p + Time.deltaTime * (AfterMax - 1f) / AfterSeconds));
        }
    }

    // v071 빛나는 균열: 트리톤 겉면을 따라 구불구불 뻗는 선 (방향들 → 겉면 위로 lift m 띄움) · 컷의 시계(초)에 맞춰 자람
    public class RocheCrack
    {
        public readonly GameObject go;
        private readonly LineRenderer lr;
        private readonly Vector3[] dirs;
        private readonly TritonBreak brk;
        private readonly Vector3 center;
        private readonly float radius, start, pps, lift, width;
        private static Material mat;

        // turnDeg = 마디마다 꺾이는 최대 각 (작을수록 곧은 단층)
        public RocheCrack(TritonBreak b, Vector3 center, float radius, Vector3 startDir, Vector3 heading, int segs, float segAngle, float width, float start, float pps, float lift, Transform parent, float turnDeg = 26f)
        {
            brk = b; this.center = center; this.radius = radius; this.start = start; this.pps = pps; this.lift = lift; this.width = width;
            dirs = new Vector3[segs + 1];
            Vector3 d = startDir.normalized, h = Vector3.ProjectOnPlane(heading, d);
            if (h.sqrMagnitude < 1e-6f) h = Vector3.ProjectOnPlane(Random.onUnitSphere, d);
            h.Normalize();
            float cs = Mathf.Cos(segAngle), sn = Mathf.Sin(segAngle);
            for (int i = 0; i <= segs; i++)
            {
                dirs[i] = d;
                float turn = Random.Range(-turnDeg, turnDeg) * Mathf.Deg2Rad;
                h = (h * Mathf.Cos(turn) + Vector3.Cross(d, h) * Mathf.Sin(turn)).normalized;
                Vector3 nd = (d * cs + h * sn).normalized;
                h = Vector3.ProjectOnPlane(h, nd).normalized;
                d = nd;
            }
            // v077 납작한 단색 띠 → 어두운 틈 안의 가는 빛 줄기 텍스처 (가장자리 투명 · 길이 방향 들쭉날쭉)
            if (mat == null)
            {
                Color k = RocheCinematic.CrackColor;
                mat = TritonArt.CrackGlow(new Color(k.r * 0.85f, k.g * 0.85f, k.b * 0.85f, 1f)) ?? GB.Unlit(k);
            }
            go = new GameObject("TritonCrack");
            if (parent != null) go.transform.SetParent(parent, true);
            go.layer = GB.BackdropLayer;
            lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = mat;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Tile;   // v077 길이(m)를 따라 반복 (TritonArt.CrackRepeat)
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.widthMultiplier = width;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.2f, 1f), new Keyframe(0.75f, 0.7f), new Keyframe(1f, 0.1f));
            lr.positionCount = 0;
        }

        public float Grown(float clock) => (clock - start) * pps / (dirs.Length - 1);   // 0~1 (넘으면 다 자람)

        private int Index(float f) => Mathf.Clamp(Mathf.RoundToInt(f * (dirs.Length - 1)), 0, dirs.Length - 1);
        public Vector3 Dir(float f) => dirs[Index(f)];
        public Vector3 Heading(float f)
        {
            int i = Mathf.Min(Index(f), dirs.Length - 2);
            Vector3 h = Vector3.ProjectOnPlane(dirs[i + 1] - dirs[i], dirs[i]);
            return h.sqrMagnitude > 1e-10f ? h.normalized : Vector3.ProjectOnPlane(Vector3.up, dirs[i]).normalized;
        }

        private Vector3 Surface(Vector3 d) => (brk != null ? brk.SurfacePoint(d) : center + d * radius) + d * lift;

        public void Tick(float clock)
        {
            if (go == null) return;
            float g = (clock - start) * pps;
            if (g <= 0f) { lr.positionCount = 0; return; }
            int n = Mathf.Min(dirs.Length, Mathf.FloorToInt(g) + 1);
            int cnt = n < dirs.Length ? n + 1 : n;
            lr.widthMultiplier = width * Mathf.Lerp(0.45f, 1.25f, Mathf.Clamp01((clock - start) * 0.7f));   // v072 갈라진 틈이 점점 벌어짐
            lr.positionCount = cnt;
            for (int i = 0; i < cnt; i++)
            {
                Vector3 d = i < n ? dirs[i] : Vector3.Slerp(dirs[n - 1], dirs[n], g - (n - 1)).normalized;
                lr.SetPosition(i, Surface(d));
            }
        }
    }

    // 무너진 트리톤 파편: 배경 레이어(트리톤과 함께 그려짐) · 돌며 날아감 · 컷 동안은 실제 시간, 그 뒤엔 게임 시간으로 천천히 → 작아지며 사라짐
    public class RocheFrag : MonoBehaviour
    {
        private Vector3 vel, spin;
        private float life, age;
        private static Material woundMat;

        public static RocheFrag Spawn(Vector3 pos, Vector3 vel, float size, float life)
        {
            var sc = new Vector3(size * Random.Range(0.7f, 1.3f), size * Random.Range(0.5f, 1f), size * Random.Range(0.7f, 1.3f));
            return Spawn(pos, Random.rotation, sc, vel, Random.insideUnitSphere * 60f, life);
        }

        // v071 모양·자세·돌기를 정해서 (지각 판 · 행성 조각)
        //  v074 재질·메시를 고를 수 있음 (없으면 부서진 돌 텍스처 · 덩어리 메시)
        public static RocheFrag Spawn(Vector3 pos, Quaternion rot, Vector3 scale, Vector3 vel, Vector3 spin, float life, Material mat = null, Mesh mesh = null)
        {
            var go = new GameObject("TritonFragment");
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh != null ? mesh : DebrisArt.RandomMesh(true);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat != null ? mat : TritonArt.Debris() ?? DebrisArt.Chunk();
            SpaceLight.Apply(mr);   // v076 밤 쪽은 어둡게
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.layer = GB.BackdropLayer;
            var f = go.AddComponent<RocheFrag>();
            f.vel = vel;
            f.spin = spin;
            f.life = life;
            return f;
        }

        // v077 지각 판 조각: 윗면 = 땅과 같은 겉면 텍스처를 같은 축척(tileM = 텍스처 한 장이 덮는 m)으로 · 옆·밑 = 어두운 속
        //  (예전엔 각진 돌 메시에 텍스처가 70배 촘촘히 깔려 땅과 전혀 다른 재질처럼 보였음)
        private static MaterialPropertyBlock tileBlock;
        public static RocheFrag SpawnSlab(Vector3 pos, Quaternion rot, Vector3 scale, Vector3 vel, Vector3 spin, float life, Material top, Material side, float tileM)
        {
            RocheFrag f = Spawn(pos, rot, scale, vel, spin, life, top, DebrisArt.Slab());
            var mr = f.GetComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { top, side ?? top };
            Tile(mr, scale.x / tileM, scale.z / tileM);
            return f;
        }

        // 이 렌더러만 텍스처 축척을 바꿈 (재질은 같이 씀 · SpaceLight 값은 그대로 둠)
        public static void Tile(Renderer r, float ku, float kv)
        {
            if (tileBlock == null) tileBlock = new MaterialPropertyBlock();
            r.GetPropertyBlock(tileBlock);
            tileBlock.SetVector("_BaseMap_ST", new Vector4(ku, kv, Random.value, Random.value));
            r.SetPropertyBlock(tileBlock);
        }

        // v071 판이 뜯겨 나간 자리: 납작한 빛나는 덩어리 (움직이지 않음)
        public static GameObject Wound(Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = new GameObject("TritonWound");
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = DebrisArt.RandomMesh(true);
            var mr = go.AddComponent<MeshRenderer>();
            if (woundMat == null) woundMat = TritonArt.Wound() ?? GB.Unlit(new Color(1f, 0.48f, 0.15f));   // v074 드러난 크라이오마그마
            mr.sharedMaterial = woundMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.layer = GB.BackdropLayer;
            return go;
        }

        void Update()
        {
            bool cine = RocheCinematic.Active;
            float dt = cine ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : Time.deltaTime * 0.25f;   // 게임으로 돌아가면 느리게 떠다님
            age += cine ? dt : Time.deltaTime;
            transform.position += vel * dt;
            transform.Rotate(spin * dt, Space.Self);
            if (age > life - 3f)
            {
                float k = Mathf.Clamp01((life - age) / 3f);
                transform.localScale *= Mathf.Lerp(0.97f, 1f, k);
                if (age >= life) Destroy(gameObject);
            }
        }
    }
}
