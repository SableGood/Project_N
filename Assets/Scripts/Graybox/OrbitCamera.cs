using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v003 시점 두 가지 (V로 전환, 0.3초 부드럽게 넘어감)
    //  - 전술 뷰: 플레이어 뒤 바깥쪽 멀리에서 플레이어 너머 정거장을 봄. 플레이어는 늘 화면 가운데
    //            (플레이어가 WASD로 정거장 주위를 돌면 정거장이 돌아가 보임). 마우스 커서 보임. 휠로 확대·축소
    //  - 1인칭: 플레이어 눈. 처음엔 바깥(데브리 오는 쪽)을 봄. 마우스 잠금, 마우스로 시점 (Esc는 일시정지 메뉴, 메뉴를 닫으면 다시 잠금)
    [DefaultExecutionOrder(-50)]   // v024: 카메라·1인칭 총이 먼저 자리를 잡고, 총구를 따라가는 이펙트(PixelFx·FpTracer)가 그 뒤에
    public class OrbitCamera : MonoBehaviour
    {
        [Header("전술 뷰")]
        public float viewDistance = 55f;    // 플레이어에서 카메라까지 (시작값)
        public float minDistance = 25f, maxDistance = 200f;   // 정거장이 커질 걸 생각해 멀리까지
        public float zoomStep = 0.85f;      // 휠 한 칸에 거리 ×0.85 (확대) / ÷0.85 (축소)
        [Header("픽셀화 자동 (시점·거리가 바뀔 때만 맞춤, 그 사이엔 [ ]로 직접 바꿔도 됨)")]
        public int fpHeight = 360;   // v038 270 → 360
        public int[] zoomHeights = { 480, 540, 600 };   // 전술 뷰: 가까이 · 중간 · 멀리
        public float[] bandFrom = { 70f, 120f };        // 이 거리보다 멀어지면 다음 단계
        public float bandGap = 8f;                      // 돌아올 땐 이만큼 더 가까워져야 (경계에서 왔다 갔다 안 하게)
        public float viewLift = 0.12f;      // 살짝 위에서 (거리 대비)
        [Header("1인칭")]
        public float sensitivity = 0.1f;
        [Header("전환")]
        public float blendTime = 0.3f;

        public bool FirstPerson { get; private set; }
        public float FpLockUntil { get; private set; } = -99f;   // 생명선 회수 뒤 1인칭 불가 (슈트 내구도 0)
        public bool FpLocked => Time.time < FpLockUntil;

        // 슈트가 버티지 못함: 전술 뷰로 끌려가고 time초 동안 1인칭 불가
        public void ForceTactical(float time)
        {
            if (FirstPerson) SetFirstPerson(false);
            FpLockUntil = Time.time + time;
        }
        public Camera Cam => cam;
        public Vector3 GunTip => FirstPerson && fpTip != null ? fpTip.position
            : (player != null ? player.transform.TransformPoint(new Vector3(0.38f, 0.1f, 0.65f)) : transform.position);

        private TetherPlayer player;
        private Transform focus;
        private Renderer[] body;
        private float fpYaw, fpPitch;
        private Camera cam;
        private GameObject fpGun;          // 모델 없는 무기용 예전 상자
        private Transform fpTip, fpRoot, fpAnim;   // fpTip = 총구 끝 (지금 총을 따라감) · fpAnim = 쥐는 자리 (반동·흔들림·재장전이 여기를 움직임)
        private readonly Dictionary<int, VmInfo> fpModels = new Dictionary<int, VmInfo>();   // v020 무기별 1인칭 모델 (ViewModels)
        private VmInfo fpCur;
        private int fpShown = -2;
        private Vector3 boxTipLocal;
        private static readonly Vector3 BoxTip = new Vector3(0.2f, -0.18f, 0.72f), BoxPos = new Vector3(0.2f, -0.19f, 0.5f);
        // v025 발로란트식 자세: 손잡이 위(쥐는 자리)를 카메라 오른쪽 아래 가까이, 총구는 거의 정면(옆으로 틀지 않음)·살짝 들고 기울임
        //  → 총이 화면 오른쪽 아래에서 가운데 쪽으로 가파르게 뻗고, 개머리는 화면 밖 (v024는 18° 틀어 옆을 보는 것처럼 보였음)
        // v038 개머리 끝을 축으로 총구를 오른쪽 아래로 조금 당기고(위 4°→1°, 옆 1°→5.5°), 총 전체를 왼쪽 위로 조금 (≈1.8cm, 1.4cm)
        private static readonly Vector3 HoldPos = new Vector3(0.19f, -0.179f, 0.168f);
        private static readonly Quaternion HoldRot = Quaternion.Euler(-1f, 5.5f, -4f);
        // v038 1인칭 팔: 팔꿈치 자리 (카메라 기준, 화면 밖) · 손 자리 (총 모델 기준: 손잡이 위 / 왼손 받침에서 조금 아래)
        private static readonly Vector3 ElbowR = new Vector3(0.34f, -0.4f, -0.12f), ElbowL = new Vector3(-0.1f, -0.46f, 0.06f);
        private static readonly Vector3 HandROff = new Vector3(0.004f, -0.038f, -0.012f), HandLOff = new Vector3(-0.008f, -0.02f, 0f);
        private FpArms arms;
        // v038 반동 스프링 (쏠 때 속도를 줘서 튀었다가 살짝 넘치며 돌아옴) · 화면 튐(옆) · 시야각 튐
        private Vector3 springPos, springPosV, springRot, springRotV;
        private float punchYaw, fovKick;
        private const float SpringK = 600f, SpringC = 26f, SpringKick = 55f;
        // v039 부품 움직임 (노리쇠·드럼·회전 척·발광) · 재장전 사건(지난 프레임 진행도) · 절단기 과열 자세
        private float boltKick, drumAngle, drumTarget, spinAngle, spinSpeed, glowFlash, ventT, nextSteam, nextArc;
        private float lastFireTime = -99f, prevReload = -1f;
        private const float JoltMul = 2.5f;   // 재장전 충격 배율
        // v024 반동·흔들림·꺼내기
        private Vector3 kickPos, kickRot;
        private float punch, switchT = 1f, bobT;
        private Vector2 sway, mouseDelta;
        private Vector3 blendFromPos;
        private Quaternion blendFromRot;
        private float blendFromFov, blendT = 1f;
        private float dist, distTarget;
        private PixelRender pixel;
        private int zoomBand = -1;   // zoomHeights 번호 · -1 아직 안 정함

        public void Init(TetherPlayer p, Transform stationRoot)
        {
            player = p;
            focus = stationRoot;
            body = p.GetComponentsInChildren<Renderer>();
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
            dist = distTarget = viewDistance;
            fpRoot = new GameObject("FPWeapon").transform;
            fpRoot.SetParent(transform, false);
            fpAnim = new GameObject("FPHold").transform;
            fpAnim.SetParent(fpRoot, false);
            fpAnim.localPosition = HoldPos;
            fpAnim.localRotation = HoldRot;
            // 예전 상자(모델 없는 무기)는 카메라 기준 자리 그대로 두고 쥐는 자리 아래로 (같이 반동)
            fpGun = GB.Prim(PrimitiveType.Cube, "FPGun", fpRoot, BoxPos, new Vector3(0.07f, 0.09f, 0.4f), GB.Lit(new Color(0.25f, 0.27f, 0.3f)), default, false);
            GB.Prim(PrimitiveType.Cube, "FPGunStripe", fpGun.transform, new Vector3(0f, 0.55f, 0.1f), new Vector3(0.6f, 0.15f, 0.5f), GB.Lit(new Color(0.95f, 0.55f, 0.15f)), default, false);
            fpGun.transform.SetParent(fpAnim, true);
            fpTip = new GameObject("FPGunTip").transform;
            fpTip.SetParent(fpRoot, false);
            fpTip.localPosition = BoxTip;
            fpTip.SetParent(fpAnim, true);
            boxTipLocal = fpTip.localPosition;
            arms = new FpArms(fpRoot);
            fpRoot.gameObject.SetActive(false);
        }

        void Start() { SetLock(false); }

        public static void SetLock(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void LateUpdate()
        {
            bool paused = GrayboxHUD.Paused;
            if (!paused && GB.Pressed(Key.V) && (FirstPerson || !FpLocked)) SetFirstPerson(!FirstPerson);
            if (player == null || focus == null) return;
            if (FirstPerson && player.WeaponIndex != fpShown) ShowWeapon(player.WeaponIndex);

            Vector3 p = player.transform.position;
            Vector3 n = (p - focus.position).normalized;
            Vector3 pos;
            Quaternion rot;
            float fov;
            if (FirstPerson)
            {
                if (!paused && !GrayboxHUD.TestOpen && !GB.Locked && GB.LMBDown) SetLock(true);   // Esc는 일시정지 메뉴, F1 시험 창이 열려 있으면 커서 그대로
                mouseDelta = Vector2.zero;
                if (!paused && GB.Locked)
                {
                    Vector2 d = GB.MouseDelta;
                    mouseDelta = d;
                    fpYaw += d.x * sensitivity;
                    fpPitch = Mathf.Clamp(fpPitch - d.y * sensitivity, -85f, 85f);
                }
                float pk = 1f - Mathf.Exp(-9f * Time.deltaTime);
                punch = Mathf.Lerp(punch, 0f, pk);   // 시점 튐은 곧 돌아옴
                punchYaw = Mathf.Lerp(punchYaw, 0f, pk);
                fovKick = Mathf.Lerp(fovKick, 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
                rot = Quaternion.Euler(fpPitch - punch, fpYaw + punchYaw, 0f);
                pos = p + Vector3.up * 0.55f;   // 머리 높이 (1인칭은 세상 위 기준 자유 이동)
                fov = 75f + fovKick;
            }
            else
            {
                float s = paused ? 0f : GB.Scroll;
                if (s != 0f) distTarget = Mathf.Clamp(distTarget * (s > 0f ? zoomStep : 1f / zoomStep), minDistance, maxDistance);
                dist = Mathf.Lerp(dist, distTarget, 1f - Mathf.Exp(-14f * Time.deltaTime));   // 짧게 따라감 (관성 없음)
                int band = Mathf.Max(0, zoomBand);
                while (band < bandFrom.Length && distTarget > bandFrom[band]) band++;
                while (band > 0 && distTarget < bandFrom[band - 1] - bandGap) band--;
                if (band != zoomBand)
                {
                    zoomBand = band;
                    Pixel()?.SetHeight(zoomHeights[Mathf.Min(band, zoomHeights.Length - 1)]);
                }

                Quaternion fr = player.Frame;
                Vector3 up = fr * Vector3.up;
                pos = p + n * dist + up * (dist * viewLift);
                rot = Quaternion.LookRotation(p - pos, up);
                fov = 50f;
            }

            if (blendT < 1f)
            {
                blendT = Mathf.Min(1f, blendT + Time.deltaTime / Mathf.Max(0.01f, blendTime));
                float e = Mathf.SmoothStep(0f, 1f, blendT);
                transform.SetPositionAndRotation(Vector3.Lerp(blendFromPos, pos, e), Quaternion.Slerp(blendFromRot, rot, e));
                cam.fieldOfView = Mathf.Lerp(blendFromFov, fov, e);
            }
            else
            {
                transform.SetPositionAndRotation(pos, rot);
                cam.fieldOfView = fov;
            }
            if (FirstPerson) AnimateWeapon(paused ? 0f : Time.deltaTime);
        }

        // 무기마다 1인칭 모델 (처음 고를 때 만들어 둠). 모델이 없으면 예전 상자. 총구 끝(fpTip)은 지금 총에 붙어 반동을 따라감
        private void ShowWeapon(int i)
        {
            fpShown = i;
            string code = i >= 0 && i < WeaponDefs.All.Length ? WeaponDefs.All[i].Code : null;
            VmInfo vm = null;
            if (ViewModels.Has(code) && (!fpModels.TryGetValue(i, out vm) || vm == null || vm.Root == null))
            {
                vm = ViewModels.Build(code, fpAnim);
                if (vm != null)
                {
                    vm.Root.transform.localPosition = -vm.Grip;   // 손잡이 위가 쥐는 자리(fpAnim)에 오게
                    vm.Root.transform.localRotation = Quaternion.identity;
                    fpModels[i] = vm;
                }
            }
            foreach (KeyValuePair<int, VmInfo> kv in fpModels) if (kv.Value != null && kv.Value.Root != null) kv.Value.Root.SetActive(kv.Value == vm);
            fpGun.SetActive(vm == null);
            fpCur = vm;
            boltKick = glowFlash = spinSpeed = ventT = 0f;
            drumAngle = drumTarget = Mathf.Round(drumTarget / 60f) * 60f % 360f;
            prevReload = -1f;
            if (vm != null && vm.Bolt != null) vm.Bolt.localPosition = Vector3.zero;
            if (vm != null)
            {
                fpTip.SetParent(vm.Root.transform, false);
                fpTip.localPosition = vm.Muzzle;
                fpTip.localRotation = Quaternion.identity;
                if (vm.Mag != null) { vm.Mag.gameObject.SetActive(true); vm.Mag.localPosition = vm.MagRest; vm.Mag.localRotation = Quaternion.identity; }
            }
            else
            {
                fpTip.SetParent(fpAnim, false);
                fpTip.localPosition = boxTipLocal;
                fpTip.localRotation = Quaternion.Inverse(HoldRot);
            }
            switchT = 0f;   // 아래에서 올라오며 꺼냄
        }

        // ── v024 1인칭 총 움직임: 반동(뒤로 차이고 총구 들림) · 시점을 돌린 반대쪽으로 살짝 늦게 · 움직이면 출렁 · 꺼내기 · 재장전(탄창 교체) ──
        public void Recoil(WeaponDef w)
        {
            if (w == null) return;
            lastFireTime = Time.time;
            // 천천히 돌아오는 몫 (연사하면 쌓여 총구가 들림)
            kickPos += new Vector3(0f, w.KickBack * 0.15f, -w.KickBack) * 0.5f;
            kickRot += new Vector3(-w.KickPitch, Random.Range(-0.35f, 0.35f) * w.KickPitch, 0f) * 0.5f;
            kickPos = Vector3.ClampMagnitude(kickPos, 0.1f);
            kickRot.x = Mathf.Max(kickRot.x, -12f);
            // v038 튀는 몫 (스프링): 뒤로 차이며 살짝 들리고 옆·비틀림은 발마다 다르게
            springPosV += new Vector3(Random.Range(-0.3f, 0.3f) * w.KickBack, w.KickBack * 0.35f, -w.KickBack) * SpringKick;
            springRotV += new Vector3(-w.KickPitch, Random.Range(-0.6f, 0.6f) * w.KickPitch, Random.Range(-1f, 1f) * w.KickPitch) * SpringKick;
            punch = Mathf.Min(punch + w.Punch, 6f);
            punchYaw = Mathf.Clamp(punchYaw + Random.Range(-0.35f, 0.35f) * w.Punch, -2f, 2f);
            fovKick = Mathf.Min(fovKick + w.KickBack * 30f, 3f);
        }

        private static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        // c를 가운데로 ±w 동안 0 → 1 → 0
        private static float Bump(float r, float c, float w)
        {
            float b = 1f - Mathf.Abs(r - c) / w;
            return b > 0f ? b * b * (3f - 2f * b) : 0f;
        }

        private void AnimateWeapon(float dt)
        {
            if (player == null || fpAnim == null) return;
            kickPos = Vector3.Lerp(kickPos, Vector3.zero, 1f - Mathf.Exp(-16f * dt));
            kickRot = Vector3.Lerp(kickRot, Vector3.zero, 1f - Mathf.Exp(-12f * dt));
            float sdt = Mathf.Min(dt, 1f / 30f) * 0.5f;
            for (int s = 0; s < 2; s++)   // 반 걸음씩 두 번 (프레임이 늘어져도 안정)
            {
                springPosV += (-SpringK * springPos - SpringC * springPosV) * sdt;
                springRotV += (-SpringK * springRot - SpringC * springRotV) * sdt;
                springPos += springPosV * sdt;
                springRot += springRotV * sdt;
            }
            springPos = Vector3.ClampMagnitude(springPos, 0.15f);
            springRot = Vector3.ClampMagnitude(springRot, 20f);
            Vector2 sw = Vector2.ClampMagnitude(-mouseDelta * 0.0004f, 0.025f);
            sway = Vector2.Lerp(sway, sw, 1f - Mathf.Exp(-10f * dt));
            float spd = Mathf.Clamp01(player.Speed / 6f);
            bobT += dt * (1.6f + 6f * spd);
            switchT = Mathf.Min(1f, switchT + dt / 0.28f);
            float raise = 1f - Ease(switchT);

            Vector3 pos = HoldPos + kickPos + springPos + new Vector3(sway.x, sway.y, 0f)
                + new Vector3(Mathf.Sin(bobT) * 0.006f * spd, -Mathf.Abs(Mathf.Cos(bobT)) * 0.005f * spd + Mathf.Sin(Time.time * 1.3f) * 0.0012f, 0f)
                + new Vector3(0.02f, -0.12f, -0.03f) * raise;
            Vector3 eul = kickRot + new Vector3(springRot.x, springRot.y, 0f) + new Vector3(-sway.y * 60f, sway.x * 60f, 0f) + new Vector3(25f, 0f, 0f) * raise;
            float roll = springRot.z;

            // v039 재장전 (무기마다 방식이 다름) — 총을 크게 돌려 보여 주고, 빼는 순간·끼우는 순간·장전하는 순간마다 스프링에 충격 (툭·철컥)
            float r = player.Reloading ? player.Reload01 : -1f;
            VmStyle style = fpCur != null ? fpCur.Style : VmStyle.Mag;
            if (fpCur != null) pos += fpCur.HoldOff;
            Vector3 mp = fpCur != null ? fpCur.MagRest : Vector3.zero;
            Quaternion mr = Quaternion.identity;
            bool show = true;
            Vector3 handMag = mp;
            float handW = 0f, boltHold = 0f, drumSpin = 0f, glowBoost = 0f;
            bool rackHand = false;
            if (r >= 0f && fpCur != null && style != VmStyle.None)
            {
                float tilt = Ease(r / 0.14f) * (1f - Ease((r - 0.84f) / 0.16f));
                Vector3 down = fpCur.MagDown;
                switch (style)
                {
                    case VmStyle.Drum:
                    {
                        // 회전 산탄총: 총을 왼쪽으로 눕혀 드럼을 옆으로 젖힘 → 빈 탄피 쏟음 → 왼손이 새 탄 다발을 끼움 → 드럼을 닫고 손바닥으로 휙 돌림
                        eul += new Vector3(6f, -16f, 0f) * tilt; roll += 34f * tilt; pos += new Vector3(-0.045f, -0.005f, 0.025f) * tilt;
                        float open = Ease((r - 0.12f) / 0.1f) * (1f - Ease((r - 0.6f) / 0.1f));
                        mp += down * (0.055f * open);
                        mr = Quaternion.Euler(0f, -24f * open, 0f);
                        drumSpin = 720f * Ease((r - 0.72f) / 0.14f);
                        handMag = mp + new Vector3(-0.035f, -0.01f, 0.05f) + down * (0.14f * Bump(r, 0.42f, 0.13f));
                        handW = Ease((r - 0.1f) / 0.12f) * (1f - Ease((r - 0.84f) / 0.1f));
                        if (Cross(r, 0.16f)) Jolt(new Vector3(-0.15f, 0.05f, 0f), new Vector3(0f, -25f, 40f));
                        if (Cross(r, 0.24f)) DumpShells(8);
                        if (Cross(r, 0.55f)) Jolt(new Vector3(0f, 0.12f, 0f), new Vector3(-15f, 0f, -15f));
                        if (Cross(r, 0.7f)) { Jolt(new Vector3(0.25f, 0.2f, 0f), new Vector3(-35f, 20f, -70f)); punch += 0.5f; }
                        if (Cross(r, 0.74f)) Jolt(Vector3.zero, new Vector3(0f, 0f, 45f));
                        break;
                    }
                    case VmStyle.Cell:
                    {
                        // 레일건: 개머리 밑 에너지 셀이 보이게 총을 앞으로 내밀어 크게 돌림 → 셀이 뒤로 빠져 증기를 뿜으며 떠감 → 새 셀 → 철컥 → 가속관이 차례로 밝아짐
                        eul += new Vector3(-10f, -34f, 0f) * tilt; roll -= 38f * tilt; pos += new Vector3(-0.07f, 0.035f, 0.17f) * tilt;
                        if (r >= 0.15f && r < 0.24f) mp += down * (0.07f * Ease((r - 0.15f) / 0.09f));
                        else if (r >= 0.24f && r < 0.44f) show = false;
                        else if (r >= 0.44f && r < 0.66f) mp += down * (0.2f * (1f - Ease((r - 0.44f) / 0.2f)));
                        handMag = show ? mp : fpCur.MagRest + down * 0.3f;
                        handMag += new Vector3(-0.03f, -0.02f, 0f);
                        handW = Ease((r - 0.08f) / 0.1f) * (1f - Ease((r - 0.72f) / 0.1f));
                        glowBoost = Bump(r, 0.78f, 0.08f) * 4f;
                        if (Cross(r, 0.15f)) Jolt(new Vector3(0f, 0.1f, 0.1f), new Vector3(-20f, 0f, 20f));
                        if (Cross(r, 0.24f)) DropMag(down * 0.9f + new Vector3(0f, 0f, -0.6f), true);
                        if (Cross(r, 0.66f)) { Jolt(new Vector3(0f, 0.15f, 0.35f), new Vector3(-40f, -10f, 30f)); punch += 0.4f; }
                        break;
                    }
                    default:
                    {
                        // 탄창식 (카빈·AKM·권총): 기울임 → 탄창을 놓아 떠나보냄 → 새 탄창을 밑에서 → 손바닥으로 쳐 넣음 → 노리쇠·슬라이드
                        bool rock = style == VmStyle.Rock, pistol = style == VmStyle.Pistol;
                        if (rock) { eul += new Vector3(8f, -14f, 0f) * tilt; roll += 20f * tilt; pos += new Vector3(-0.035f, -0.015f, 0.02f) * tilt; }
                        else if (pistol) { eul += new Vector3(-16f, -12f, 0f) * tilt; roll -= 22f * tilt; pos += new Vector3(-0.025f, 0.015f, 0.01f) * tilt; }
                        else { eul += new Vector3(12f, -10f, 0f) * tilt; roll -= 28f * tilt; pos += new Vector3(-0.035f, -0.025f, 0.015f) * tilt; }
                        float rel = pistol ? 0.12f : 0.14f, drop = pistol ? 0.16f : 0.2f;
                        if (r >= rel && r < drop)
                        {
                            float t = Ease((r - rel) / (drop - rel));
                            mp += down * (0.05f * t);
                            if (rock) mr = Quaternion.Euler(-18f * t, 0f, 0f);
                        }
                        else if (r >= drop && r < 0.42f) show = false;
                        else if (r >= 0.42f && r < 0.7f)
                        {
                            float t = r < 0.64f ? Ease((r - 0.42f) / 0.22f) * 0.85f : 0.85f + 0.15f * Ease((r - 0.64f) / 0.06f);
                            mp += down * (0.22f * (1f - t));
                            if (rock) mr = Quaternion.Euler(-24f * (1f - Ease((r - 0.5f) / 0.18f)), 0f, 0f);
                            else mr = Quaternion.Euler(0f, 0f, 8f * (1f - t));
                        }
                        handMag = (show ? mp : fpCur.MagRest + down * 0.28f) + down * 0.1f + new Vector3(-0.03f, 0f, 0f);
                        handW = Ease((r - 0.06f) / 0.1f) * (1f - Ease((r - 0.74f) / 0.12f));
                        if (Cross(r, rel)) Jolt(new Vector3(0f, 0.08f, 0f), new Vector3(-12f, 0f, rock ? -20f : 20f));
                        if (Cross(r, drop)) DropMag(down * 1.4f + new Vector3(-0.3f, 0f, 0f), false);
                        if (Cross(r, 0.68f)) { Jolt(new Vector3(0f, 0.3f, 0.05f), new Vector3(-55f, 8f, rock ? -30f : 35f)); punch += 0.6f; }
                        if (rock)
                        {
                            // AK: 왼손을 넘겨 오른쪽 장전 손잡이를 당겼다 놓음
                            float rack = Bump(r, 0.84f, 0.08f);
                            pos += new Vector3(0.012f, 0f, -0.045f) * rack;
                            eul += new Vector3(-5f, 8f, 0f) * rack;
                            roll -= 10f * rack;
                            boltHold = Ease((r - 0.78f) / 0.05f) * (1f - Ease((r - 0.86f) / 0.02f));
                            rackHand = r > 0.74f && r < 0.92f;
                            if (Cross(r, 0.86f)) { Jolt(new Vector3(0f, 0.1f, 0.3f), new Vector3(-30f, -15f, 25f)); boltKick = 0f; }
                        }
                        else
                        {
                            // 카빈: 노리쇠 멈치를 눌러 철컥 / 권총: 젖혀져 있던 슬라이드가 앞으로
                            boltHold = Ease((r - drop) / 0.06f) * (1f - Ease((r - 0.76f) / 0.02f));
                            if (Cross(r, 0.77f)) Jolt(new Vector3(0f, 0.06f, 0.2f), new Vector3(-22f, 0f, -12f));
                        }
                        break;
                    }
                }
            }
            // 절단기 과열: 전극을 위로 들어 식힘 (김이 남)
            ventT = Mathf.Lerp(ventT, fpCur != null && style == VmStyle.None && player.Overheated ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
            eul += new Vector3(-18f, -10f, 0f) * ventT;
            roll += 14f * ventT;
            pos += new Vector3(-0.01f, 0.015f, -0.02f) * ventT;
            prevReload = r;
            fpAnim.localPosition = pos;
            fpAnim.localRotation = Quaternion.Euler(eul) * HoldRot * Quaternion.Euler(0f, 0f, roll);

            if (fpCur == null) { arms.SetActive(false); return; }
            AnimateParts(dt, style, boltHold, drumSpin, glowBoost);
            Transform mg = fpCur.Mag;
            if (mg != null)
            {
                mg.localPosition = mp;
                mg.localRotation = style == VmStyle.Drum ? mr * Quaternion.Euler(0f, 0f, drumAngle + drumSpin) : mr;
                if (mg.gameObject.activeSelf != show) mg.gameObject.SetActive(show);
            }
            PoseArms(handW, handMag, rackHand);
        }

        // ── v039 재장전·부품 도우미 ──
        private bool Cross(float r, float c) => prevReload < c && r >= c;

        private void Jolt(Vector3 posV, Vector3 rotV)
        {
            springPosV += posV * JoltMul;
            springRotV += rotV * JoltMul;
        }

        // 빈 탄창·셀: 지금 자리에서 떼어 내 무중력으로 떠나보냄 (손에 든 것은 잠깐 숨김)
        private void DropMag(Vector3 localVel, bool steam)
        {
            if (fpCur == null || fpCur.Mag == null) return;
            Transform gt = fpCur.Root.transform;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero;
            Vector3 v = gt.TransformDirection(localVel) + pv;
            DriftFx.Spawn(fpCur.Mag, v, Random.onUnitSphere * Random.Range(90f, 220f), 3f);
            if (steam)
                for (int i = 0; i < 4; i++)
                    GrayboxFx.Puff(fpCur.Mag.position, pv + Random.insideUnitSphere * 0.4f + v * 0.3f, Random.Range(0.06f, 0.1f), new Color(0.85f, 0.95f, 1f, 0.6f), Random.Range(0.5f, 0.9f));
        }

        // 회전 산탄총: 드럼에서 빈 탄피를 쏟음
        private void DumpShells(int n)
        {
            if (fpCur == null || fpCur.Mag == null) return;
            Transform gt = fpCur.Root.transform;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 at = fpCur.Mag.TransformPoint(new Vector3(Mathf.Cos(a) * 0.025f, Mathf.Sin(a) * 0.025f, 0.03f));
                Vector3 v = gt.TransformDirection(new Vector3(-0.3f, -0.4f, -1.4f) + Random.insideUnitSphere * 0.35f) + pv;
                CasingFx.Spawn(CasingFx.Kind.Shotgun, at, v, 0.06f);
            }
        }

        // 노리쇠·슬라이드 · 드럼 회전 · 회전 척 · 발광 (레일건 차지 · 마커 LED · 절단기 전극 열)
        private void AnimateParts(float dt, VmStyle style, float boltHold, float drumSpin, float glowBoost)
        {
            WeaponDef w = player.Weapon;
            boltKick = Mathf.Lerp(boltKick, 0f, 1f - Mathf.Exp(-22f * dt));
            glowFlash = Mathf.Lerp(glowFlash, 0f, 1f - Mathf.Exp(-6f * dt));
            drumAngle = Mathf.Lerp(drumAngle, drumTarget, 1f - Mathf.Exp(-28f * dt));
            if (fpCur.Bolt != null)
            {
                float travel = style == VmStyle.Pistol ? 0.018f : style == VmStyle.Rock ? 0.035f : 0.022f;
                bool empty = w.Mag > 0 && player.Ammo(player.WeaponIndex) <= 0 && !player.Reloading;   // 다 쏘면 뒤로 젖혀진 채
                float b = Mathf.Max(boltKick, boltHold, empty && style == VmStyle.Pistol ? 1f : 0f);
                fpCur.Bolt.localPosition = new Vector3(0f, 0f, -travel * b);
            }
            bool firing = Time.time - lastFireTime < 0.25f;
            if (fpCur.Spin != null)
            {
                float target = w.Kind == WeaponKind.Cutter && firing ? 1080f : 0f;
                spinSpeed = Mathf.Lerp(spinSpeed, target, 1f - Mathf.Exp(-(target > spinSpeed ? 8f : 2.5f) * dt));
                spinAngle = (spinAngle + spinSpeed * dt) % 360f;
                fpCur.Spin.localRotation = Quaternion.Euler(0f, 0f, spinAngle);
            }
            if (fpCur.Heat.Count > 0)
            {
                WeaponDef cutter = WeaponDefs.All[3];
                float heat = 1f - Mathf.Clamp01(player.Gauge / Mathf.Max(1f, cutter.Gauge));
                float k = Mathf.Pow(heat, 1.4f) * 2.4f + (firing ? 0.35f : 0f);
                if (player.Overheated) k = 2.2f + Mathf.Sin(Time.time * 30f) * 0.6f;
                foreach (Emitter e in fpCur.Heat) e.Set(e.Base * k);
            }
            if (fpCur.Glow.Count > 0)
            {
                float k = 1f + glowFlash * 2f + glowBoost;
                if (w.Kind == WeaponKind.Rail)
                {
                    float ch = player.Charge01;
                    k = 0.35f + ch * 2.6f + (ch >= 1f ? Mathf.Sin(Time.time * 50f) * 0.4f : 0f) + glowFlash * 3f + glowBoost;
                }
                bool alarm = w.Kind == WeaponKind.Cutter && player.Overheated;   // 과열: 상태등 붉게 깜빡
                Color red = new Color(2f, 0.2f, 0.15f) * (Mathf.Sin(Time.time * 12f) > 0f ? 1f : 0.3f);
                foreach (Emitter e in fpCur.Glow) e.Set(alarm ? red : e.Base * k);
            }
            // 절단기: 쓰는 동안 세 전극 끝 사이로 불꽃이 튐 (수리 중이면 초록)
            if (w.Kind == WeaponKind.Cutter && firing && !player.Overheated && Time.time >= nextArc)
            {
                nextArc = Time.time + 0.05f;
                Color ac = Time.time - player.LastRepairShotTime < 0.3f ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.6f, 0.25f);
                Vector3 c = fpTip.position, upv = fpRoot.up * 0.012f;
                Vector3 a = c + Quaternion.AngleAxis(spinAngle, fpTip.forward) * upv;
                Vector3 b = c + Quaternion.AngleAxis(spinAngle + 120f, fpTip.forward) * upv;
                GrayboxFx.Zap(a, b, ac, 0.003f, 0.05f);
                if (Random.value < 0.5f) GrayboxFx.Zap(b, c + Quaternion.AngleAxis(spinAngle + 240f, fpTip.forward) * upv, ac, 0.003f, 0.05f);
            }
            // 절단기 과열: 전극에서 김
            if (w.Kind == WeaponKind.Cutter && player.Overheated && Time.time >= nextSteam)
            {
                nextSteam = Time.time + 0.12f;
                Vector3 pv = player != null ? player.Velocity : Vector3.zero;
                GrayboxFx.Puff(fpTip.position, pv + fpTip.forward * 0.3f + Random.insideUnitSphere * 0.15f + fpRoot.up * 0.2f, Random.Range(0.03f, 0.06f), new Color(0.9f, 0.9f, 0.95f, 0.5f), Random.Range(0.4f, 0.7f));
            }
        }

        // v038 1인칭 팔: 오른손은 손잡이, 왼손은 앞 손잡이(모델이 정함)·총열 덮개 밑·권총은 손잡이 밑을 감쌈. 재장전 땐 왼손이 탄창·드럼·셀을 잡고 따라감
        private void PoseArms(float handW, Vector3 handMag, bool rackHand)
        {
            Transform gt = fpCur.Root.transform;
            arms.SetActive(fpCur.Root.activeInHierarchy);
            Vector3 up = fpRoot.up;
            Vector3 left = fpCur.HasHandL ? fpCur.HandL
                : fpCur.Style == VmStyle.Pistol || fpCur.Style == VmStyle.None ? fpCur.Grip + new Vector3(-0.024f, -0.07f, 0.004f)
                : fpCur.Fore + HandLOff;
            left = Vector3.Lerp(left, handMag, handW);
            if (rackHand)   // AK 장전 손잡이 (오른쪽)
            {
                float w = Ease((prevReload - 0.74f) / 0.06f) * (1f - Ease((prevReload - 0.88f) / 0.04f));
                Vector3 knob = fpCur.Eject + new Vector3(0.035f, 0.005f, 0.04f) + Vector3.back * (fpCur.Bolt != null ? -fpCur.Bolt.localPosition.z : 0f);
                left = Vector3.Lerp(left, knob, w);
            }
            arms.Pose(0, gt.TransformPoint(fpCur.Grip + HandROff), fpRoot.TransformPoint(ElbowR), up);
            arms.Pose(1, gt.TransformPoint(left), fpRoot.TransformPoint(ElbowL), up);
        }

        // ── v024 1인칭 사격 이펙트: 총구 화염·연기 (총구를 따라감) · 탄피 (배출구에서 오른쪽으로) · 예광탄(총구에서 시작) ──
        public void FireFx(WeaponDef w)
        {
            if (!FirstPerson || fpTip == null || w == null) return;
            // v039 부품: 노리쇠·슬라이드 뒤로 · 발광 번쩍 · 회전 산탄총 드럼 한 칸 (6약실)
            boltKick = 1f;
            glowFlash = 1f;
            if (fpCur != null && fpCur.Style == VmStyle.Drum) drumTarget -= 60f;
            Vector3 dir = fpTip.forward, tip = fpTip.position;
            Vector3 pv = player != null ? player.Velocity : Vector3.zero;
            if (w.FlashSize > 0f)
            {
                bool sg = w.Kind == WeaponKind.Pellets;
                float px = sg ? 30f : 22f;
                PixelFx.Play(sg ? PixelFx.ShotgunFlash : PixelFx.MuzzleFlash, tip + dir * 0.01f, dir, w.FlashSize / px, fpTip, 1.3f, 1f, w.FlashTint);
                if (Random.value < w.SmokeChance)
                    PixelFx.Play(sg ? PixelFx.ShotgunSmoke : PixelFx.MuzzleSmoke, tip + dir * 0.03f, dir, w.FlashSize * 0.8f / px, null, 0.8f, 0.55f, null, pv * 0.85f + dir * 0.3f);
            }
            if (w.Casing > 0)
            {
                Vector3 ej = fpCur != null && fpCur.Root != null && fpCur.Root.activeInHierarchy
                    ? fpCur.Root.transform.TransformPoint(fpCur.Eject)
                    : tip - transform.forward * 0.3f + transform.right * 0.02f;
                Vector3 v = transform.right * Random.Range(1.4f, 2f) + transform.up * Random.Range(0.6f, 1.1f) - transform.forward * Random.Range(0.1f, 0.4f) + pv;
                CasingFx.Spawn(w.Casing == 2 ? CasingFx.Kind.Shotgun : CasingFx.Kind.Rifle, ej, v, w.Casing == 2 ? 0.07f : 0.05f);
            }
        }

        // 탄도 선: 1인칭은 총구에 붙어서 시작 (가늘게 시작해 끝으로 굵어짐), 전술 뷰는 예전 선
        public void Tracer(Vector3 end, Color c, float startWidth, float endWidth, float life)
        {
            if (FirstPerson && fpTip != null) FpTracer.Spawn(fpTip, end, c, startWidth, endWidth, life);
            else GrayboxFx.Line(GunTip, end, c, endWidth, life);
        }

        private void SetFirstPerson(bool on)
        {
            blendFromPos = transform.position;
            blendFromRot = transform.rotation;
            blendFromFov = cam.fieldOfView;
            blendT = 0f;
            FirstPerson = on;
            if (on)
            {
                // 바깥(정거장 반대쪽)을 보며 시작
                Vector3 n = player != null && focus != null ? (player.transform.position - focus.position).normalized : Vector3.forward;
                fpYaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
                fpPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);
                SetLock(true);
            }
            else SetLock(false);
            fpRoot.gameObject.SetActive(on);
            fpShown = -2;   // 1인칭에 들어오면 지금 무기 모델로
            if (body != null) foreach (Renderer r in body) if (r != null) r.enabled = !on;
            if (on) Pixel()?.SetHeight(fpHeight);
            zoomBand = -1;   // 전술 뷰로 돌아오면 거리에 맞춰 다시 정함
        }

        private PixelRender Pixel()
        {
            if (pixel == null) pixel = GetComponent<PixelRender>();
            return pixel;
        }
    }

    // v024 1인칭 탄도 선: 시작점이 매 프레임 총구(반동·흔들림 포함)를 따라감 → 몸이 아니라 총구에서 나가 보임.
    //  총구 쪽은 가늘고 맞은 쪽으로 굵어짐 (눈앞에서 선이 두껍게 번지지 않게). 카메라 뒤에 돌도록 실행 순서를 늦춤
    [DefaultExecutionOrder(500)]
    public class FpTracer : MonoBehaviour
    {
        private LineRenderer lr;
        private Transform from;
        private Vector3 end;
        private float life, max, w0, w1;

        public static void Spawn(Transform from, Vector3 end, Color c, float startWidth, float endWidth, float life)
        {
            var go = new GameObject("FpTracer");
            var t = go.AddComponent<FpTracer>();
            t.lr = go.AddComponent<LineRenderer>();
            t.lr.useWorldSpace = true;
            t.lr.positionCount = 2;
            t.lr.sharedMaterial = GB.Unlit(c);
            t.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.lr.receiveShadows = false;
            t.from = from;
            t.end = end;
            t.w0 = startWidth;
            t.w1 = endWidth;
            t.life = t.max = Mathf.Max(0.01f, life);
            t.Apply();
        }

        void LateUpdate()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            Apply();
        }

        private void Apply()
        {
            Vector3 a = from != null ? from.position : end;
            lr.SetPosition(0, a);
            lr.SetPosition(1, end);
            float k = 0.5f + 0.5f * life / max;   // 사라지며 가늘어짐
            lr.startWidth = w0 * k;
            lr.endWidth = w1 * k;
        }
    }
}
