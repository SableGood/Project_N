using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v041 3인칭(전술 뷰) 우주복 움직임 — 무중력에 떠 있는 느낌 + 움직임에 따라 몸이 기울고 팔다리가 뒤따라옴
    //  - 몸 전체(PlayerPose, 몸 가운데가 축): 둥실 떠오름·느린 흔들림 · 가는 쪽으로 기울고 몸을 조금 틂
    //    기울기는 스프링이라 출발·정지 때 살짝 넘쳤다 돌아옴
    //  - 팔·다리(어깨·엉덩이가 축): 둥실 벌어짐 · 가는 반대쪽으로 끌림 · 빨리 가면 발을 차듯 흔듦
    //  - 헬멧: 고른 모듈 쪽을 봄 (없으면 가는 쪽·천천히 둘러봄) · 수리 중엔 오른팔이 수리 자리를 가리킴
    //  - 세게 가속할 때 배낭 모서리에서 짧은 자세 제어 분사 (가스 줄기, 연기 아님)
    //  - 1인칭에선 몸이 안 보이므로 기본 자세로 돌아감 (생명선 연결점이 흔들리지 않게)
    //  - 화면에 작게 보이므로(기본 거리에서 키 20픽셀쯤) 움직임을 크게 잡음
    //  - v056 3인칭 선외 활동: 오른손에 지금 무기 모델을 쥠 (조준점을 겨눔, 탄도는 총구에서) · 앞뒤로 갈 때도 몸이 기울고
    //         분사는 움직이는 반대쪽 배낭 분사구에서 (출발·멈출 때 세게, 같은 속도로 갈 땐 약하게 계속)
    //  - v057 분사 = 배낭 분사구 4개에 붙은 원뿔 불꽃 · 두 손 파지(왼손 = 앞 손잡이) · 재장전(총을 눕히고 왼손이 탄창 → 허리 → 탄창) · 다리 위상을 쌓아 떨림 없앰
    [DefaultExecutionOrder(-10)]   // 생명선(TetherPlayer.LateUpdate)이 움직인 배낭 자리를 쓰게 먼저
    public class PlayerAnim : MonoBehaviour
    {
        // v057 예전 배낭 귀퉁이 선 분사(PackCorners)는 분사구 불꽃(Nozzles)으로 바꿈
        private static readonly Vector3 HandLocal = new Vector3(0.31f, -0.53f, 0.09f);
        private static readonly Vector3 HandLocalL = new Vector3(-0.31f, -0.53f, 0.09f);   // v057 왼손 (거울)
        // v057 배낭 분사구 네 개 (모델 메시에서 찾은 자리) · 기본 분사 방향: 아래 둘 = 아래·뒤 · 위 둘 = 위·뒤 (필요한 쪽으로 최대 70° 꺾임)
        private static readonly Vector3[] Nozzles =
        {
            new Vector3(-0.139f, 0.74f, -0.27f), new Vector3(0.139f, 0.74f, -0.27f),
            new Vector3(-0.184f, 1.34f, -0.26f), new Vector3(0.184f, 1.34f, -0.26f),
        };
        private static readonly Vector3[] NozzleDir =
        {
            new Vector3(-0.15f, -1f, -0.45f), new Vector3(0.15f, -1f, -0.45f),
            new Vector3(-0.15f, 0.7f, -1f), new Vector3(0.15f, 0.7f, -1f),
        };
        private const float ArmSpread = -3f;   // v053 모델 팔이 이미 29° 벌어져 있어 예전(10°)보다 덜 벌림

        private TetherPlayer player;
        private PlayerModel.Rig rig;
        private Transform port;                // 생명선 연결점 (배낭 아래 받침, 몸통을 따라감)
        private Vector2 lean, leanV;           // 기울기 스프링: x 오른쪽 · y 위 (속도 / 최고 속도)
        private Vector3 prevVel, accel;
        private float weight, aimW;
        private float leanZ, leanZV;           // v056 앞뒤 기울기 스프링
        private float legPhase, spdS, twoHandW;   // v057 다리 위상(속도가 바뀌어도 튀지 않게 쌓음) · 부드러운 속도 · 두 손 파지
        private readonly Transform[] flame = new Transform[4], core = new Transform[4];   // v057 분사구에 붙은 불꽃
        private readonly float[] thrust = new float[4];
        private static Mesh coneMesh;
        private static Material flameMat, coreMat;
        private Transform gunHold;             // v056 3인칭 손에 든 무기
        private readonly Dictionary<int, VmInfo> guns = new Dictionary<int, VmInfo>();
        private VmInfo gun;
        private int gunShown = -2;
        private const float GunScale = 1.15f;
        private Quaternion helmRot = Quaternion.identity;

        public bool HasArms => rig != null && rig.ArmR != null;
        public Vector3 BackPoint => port != null ? port.position : transform.TransformPoint(new Vector3(0f, 0.05f, -0.3f));
        public Vector3 HandR => HasArms ? rig.ArmR.TransformPoint(HandLocal) : transform.TransformPoint(new Vector3(0.38f, 0.1f, 0.65f));
        // v056 탄도·수리 빔 시작점: 손에 든 무기의 총구 (없으면 손끝)
        public Vector3 GunTip => gun != null && gun.Root != null && gun.Root.activeInHierarchy ? gun.Root.transform.TransformPoint(gun.Muzzle) : HandR;

        void Awake()
        {
            player = GetComponent<TetherPlayer>();
            if (player != null) player.Anim = this;
            rig = PlayerModel.Last;
            if (rig != null && (rig.Root == null || rig.Pose == null || !rig.Root.IsChildOf(transform))) rig = null;
            if (rig != null && rig.Body != null) BuildFlames();
            if (rig != null && rig.Body != null)
            {
                port = new GameObject("TetherPort").transform;
                port.SetParent(rig.Body, false);
                port.position = rig.Root.TransformPoint(PlayerModel.Port);   // v053 배낭 아래 통풍 틀 뒤
            }
        }

        void LateUpdate()
        {
            if (rig == null || player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;   // 일시정지: 자세 그대로
            float t = Time.time;
            bool fp = player.FirstPerson;
            // v058 1인칭에서도 몸 자세는 3인칭처럼 계속 움직임 (몸은 숨겨져 있음) → 3인칭으로 바꿀 때 차렷 자세에서 다시 잡지 않음
            weight = Mathf.MoveTowards(weight, 1f, dt * 3f);

            // 속도·가속 (플레이어 기준: x 오른쪽 · y 화면 위 · z 정거장 쪽)
            Vector3 vel = player.Velocity;
            accel = Vector3.Lerp(accel, (vel - prevVel) / dt, 1f - Mathf.Exp(-20f * dt));
            prevVel = vel;
            Vector3 lv = transform.InverseTransformDirection(vel);
            float vmax = Mathf.Max(1f, player.MoveSpeedMax);
            Vector2 target = new Vector2(Mathf.Clamp(lv.x / vmax, -1f, 1f), Mathf.Clamp(lv.y / vmax, -1f, 1f));
            float sdt = Mathf.Min(dt, 1f / 30f) * 0.5f;
            float targetZ = Mathf.Clamp(lv.z / vmax, -1f, 1f);
            for (int i = 0; i < 2; i++)
            {
                leanV += ((target - lean) * 55f - leanV * 8f) * sdt;
                lean += leanV * sdt;
                leanZV += ((targetZ - leanZ) * 55f - leanZV * 8f) * sdt;
                leanZ += leanZV * sdt;
            }
            float spd = Mathf.Clamp01(lv.magnitude / vmax);
            spdS = Mathf.MoveTowards(spdS, spd, dt * 2.5f);   // v057 출발·멈춤에서 다리가 떨리지 않게 천천히 따라감
            spd = spdS;

            // 수리: 오른팔이 수리 자리를 가리킴 (몸도 그쪽으로 조금 숙임)
            // v055 3인칭 선외 활동: 오른팔이 늘 조준점을 가리킴 (총을 든 자세 대신)
            bool aiming = HasArms && (player.Repairing || (player.Eva && !player.Reeling));
            Vector3 aimAt = player.Repairing ? player.RepairPoint : TetherPlayer.FpAim;
            aimW = Mathf.MoveTowards(aimW, aiming ? 1f : 0f, dt * 6f);

            // ── 몸 전체 ──
            Vector3 drift = new Vector3(Mathf.Sin(t * 0.63f) * 0.04f, Mathf.Sin(t * 1.15f) * 0.07f, Mathf.Sin(t * 0.49f + 1f) * 0.03f);
            float roll = -lean.x * 26f + Mathf.Sin(t * 0.53f) * 5f;
            float pitch = -lean.y * 14f + leanZ * 16f + spd * 3f + Mathf.Sin(t * 0.41f + 1.3f) * 4f + aimW * 6f;   // v056 앞으로 가면 숙이고 뒤로 가면 젖힘
            float yaw = lean.x * 16f + Mathf.Sin(t * 0.29f) * 4f + aimW * twoHandW * 22f;   // v057 두 손으로 겨눌 땐 몸을 조금 돌려 왼어깨를 앞으로
            rig.Pose.localPosition = drift * weight;
            rig.Pose.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(pitch, yaw, roll), weight);

            // ── 팔 (z: +면 오른쪽으로 · x: +면 뒤로) ──
            float drag = -lean.x * 18f;   // 가는 반대쪽으로 끌림
            float spread = ArmSpread + Mathf.Sin(t * 0.8f) * 5f + Mathf.Abs(lean.y) * 18f + spd * 8f;
            float swing = lean.y * 12f;   // 위로 가면 팔이 뒤로 젖혀짐, 아래로 가면 앞으로
            if (rig.ArmL != null)
                rig.ArmL.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(Mathf.Sin(t * 0.7f + 0.5f) * 6f + swing, 0f, -spread + drag), weight);
            if (rig.ArmR != null)
            {
                Quaternion r = Quaternion.Euler(Mathf.Sin(t * 0.7f + 2.1f) * 6f + swing, 0f, spread + drag);
                if (aimW > 0f)
                {
                    Vector3 d = rig.ArmR.parent.InverseTransformDirection(aimAt - rig.ArmR.position);
                    if (d.sqrMagnitude > 1e-4f) r = Quaternion.Slerp(r, Quaternion.FromToRotation(HandLocal.normalized, d.normalized), aimW);
                }
                rig.ArmR.localRotation = Quaternion.Slerp(Quaternion.identity, r, weight);
            }

            // ── 다리: 빨리 갈수록 번갈아 차듯 흔듦 (v056 앞으로 가면 뒤로 끌림) ──
            legPhase += dt * (1.3f + spd * 5f);   // v057 위상을 쌓음 (예전 sin(t·속도)는 속도가 바뀔 때 위상이 튀어 다리가 부르르 떨림)
            float kick = Mathf.Sin(legPhase) * (3f + spd * 8f);
            float legSpread = 4f + Mathf.Sin(t * 0.6f + 0.8f) * 3f;
            float legDrag = -lean.x * 22f, legSwing = lean.y * 14f - leanZ * 10f;
            if (rig.LegL != null)
                rig.LegL.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(kick + legSwing + Mathf.Sin(t * 0.5f) * 4f, 0f, -legSpread + legDrag), weight);
            if (rig.LegR != null)
                rig.LegR.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-kick + legSwing + Mathf.Sin(t * 0.5f + 1.7f) * 4f, 0f, legSpread + legDrag), weight);

            // ── 헬멧: 고른 모듈 쪽 / 가는 쪽 ──
            if (rig.Helmet != null)
            {
                float hy = lean.x * 20f + Mathf.Sin(t * 0.37f) * 12f, hp = -lean.y * 10f + Mathf.Sin(t * 0.31f) * 5f;
                ModuleSlot sel = player.Selected;
                if (sel != null || aiming)
                {
                    Vector3 at = aiming ? aimAt : sel.WorldBounds.center;
                    Vector3 d = rig.Helmet.parent.InverseTransformDirection(at - rig.Helmet.position);
                    hy = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.1f, d.z)) * Mathf.Rad2Deg, -45f, 45f);
                    hp = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -30f, 30f);
                }
                helmRot = Quaternion.Slerp(helmRot, Quaternion.Euler(hp, hy, 0f), 1f - Mathf.Exp(-5f * dt));
                rig.Helmet.localRotation = Quaternion.Slerp(Quaternion.identity, helmRot, weight);
            }

            UpdateGun(player.Eva && HasArms && weight > 0.3f, aimAt, fp);   // v058 1인칭에서도 3인칭 총을 쥔 자세 (그리지는 않음)
            PoseLeftHand(dt);   // v057 두 손 파지 · 재장전 손 (총 자세가 정해진 뒤)

            // ── v057 분사: 배낭 분사구 네 개에 붙은 불꽃 (허공에 그은 선 대신). 미는 쪽의 반대로 뿜을 수 있는 분사구만, 그쪽으로 꺾여 ──
            //  앞으로 → 넷 모두 뒤로 · 위로 → 아래 둘 · 아래로 → 위 둘 · 옆으로 → 반대편 둘 · 멈출 때 = 반대 · 같은 속도면 약하게 계속
            Vector3 jl = Vector3.zero;
            float pw = 0f;
            bool jets = !fp && player.Eva && weight > 0.5f && rig.Body != null && !player.Reeling;
            if (jets)
            {
                Vector3 la = transform.InverseTransformDirection(accel);
                Vector3 push = la / (vmax * 6f) + lv / vmax * 0.3f;
                pw = push.magnitude;
                if (pw > 0.12f) jl = rig.Body.InverseTransformDirection(transform.TransformDirection(-push / pw));   // 분사 방향 (몸 기준)
            }
            UpdateFlames(dt, t, jets, jl, pw);
        }

        // v057 분사구 불꽃: 원뿔 두 겹(바깥 하늘빛 · 안 흰 심), 분사구 자식 → 몸이 기울고 돌아도 붙어 있음
        private void BuildFlames()
        {
            if (coneMesh == null) coneMesh = Cone(10);
            if (flameMat == null)
            {
                flameMat = GB.Additive(Texture2D.whiteTexture, new Color(0.35f, 0.6f, 1f, 1f));
                flameMat.SetFloat("_Cull", 0f);
                coreMat = GB.Additive(Texture2D.whiteTexture, new Color(0.9f, 0.95f, 1f, 1f));
                coreMat.SetFloat("_Cull", 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                flame[i] = FlamePart("NozzleFlame" + i, flameMat, Nozzles[i]);
                core[i] = FlamePart("NozzleCore" + i, coreMat, Nozzles[i]);
            }
        }

        private Transform FlamePart(string name, Material m, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig.Body, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<NoTint>();
            go.transform.localScale = Vector3.zero;
            return go.transform;
        }

        private void UpdateFlames(float dt, float t, bool on, Vector3 jl, float pw)
        {
            if (flame[0] == null) return;
            for (int i = 0; i < 4; i++)
            {
                Vector3 nd = NozzleDir[i].normalized;
                float s = on && pw > 0.12f ? Mathf.Clamp01((Vector3.Dot(nd, jl) - 0.05f) / 0.6f) : 0f;   // 이 분사구가 그쪽을 향할 수 있는 만큼
                float want = s * Mathf.Clamp01((pw - 0.12f) / 0.9f + 0.25f);
                thrust[i] = Mathf.MoveTowards(thrust[i], want, dt * (want > thrust[i] ? 14f : 6f));
                float k = thrust[i];
                if (k <= 0.01f) { flame[i].localScale = core[i].localScale = Vector3.zero; continue; }
                Vector3 dir = Vector3.Slerp(nd, jl.sqrMagnitude > 0.5f ? jl : nd, 0.5f);   // 분사구가 필요한 쪽으로 꺾임 (최대 절반)
                Quaternion q = Quaternion.LookRotation(dir, Vector3.up);
                float fl = 0.85f + 0.3f * Mathf.PerlinNoise(t * 23f, i * 3.1f);
                float len = Mathf.Lerp(0.12f, 0.55f, k) * fl, rad = Mathf.Lerp(0.03f, 0.055f, k);
                flame[i].localRotation = core[i].localRotation = q;
                flame[i].localScale = new Vector3(rad, rad, len);
                core[i].localScale = new Vector3(rad * 0.45f, rad * 0.45f, len * 0.55f);
            }
        }

        // 밑면 반지름 1 (z = 0) → 꼭짓점 (z = 1) 원뿔
        private static Mesh Cone(int seg)
        {
            var v = new Vector3[seg + 1];
            var tr = new int[seg * 3];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            }
            v[seg] = Vector3.forward;
            for (int i = 0; i < seg; i++) { tr[i * 3] = i; tr[i * 3 + 1] = seg; tr[i * 3 + 2] = (i + 1) % seg; }
            var m = new Mesh { name = "JetCone", vertices = v, triangles = tr };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static float Ease01(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        // v057 두 손 파지: 왼손이 총 앞 손잡이(권총은 손잡이)를 받침 · 재장전: 탄창 → 허리 → 탄창 → 다시 앞 손잡이
        private void PoseLeftHand(float dt)
        {
            bool two = gun != null && gun.Root != null && gun.Root.activeInHierarchy && rig.ArmL != null && gun.Style != VmStyle.None && aimW > 0.01f;
            twoHandW = Mathf.MoveTowards(twoHandW, two ? 1f : 0f, dt * 5f);
            if (twoHandW <= 0f || rig.ArmL == null || gun == null || gun.Root == null) return;
            Transform g = gun.Root.transform;
            Vector3 target = g.TransformPoint(gun.HasHandL ? gun.HandL : gun.Style == VmStyle.Pistol ? gun.Grip + new Vector3(-0.03f, -0.02f, 0f) : gun.Fore);
            if (player.Reloading)
            {
                float r = player.Reload01;
                Vector3 mag = gun.Mag != null ? gun.Mag.position : g.TransformPoint(gun.MagRest);
                Vector3 belt = rig.Body.TransformPoint(new Vector3(-0.12f, 0.92f, 0.16f));
                float toMag = Ease01((r - 0.05f) / 0.15f) * (1f - Ease01((r - 0.3f) / 0.1f));
                float toBelt = Ease01((r - 0.3f) / 0.15f) * (1f - Ease01((r - 0.55f) / 0.15f));
                float back = Ease01((r - 0.55f) / 0.15f) * (1f - Ease01((r - 0.82f) / 0.12f));
                target = Vector3.Lerp(target, mag, Mathf.Max(toMag, back));
                target = Vector3.Lerp(target, belt, toBelt);
            }
            Vector3 d = rig.ArmL.parent.InverseTransformDirection(target - rig.ArmL.position);
            if (d.sqrMagnitude < 1e-4f) return;
            Quaternion q = Quaternion.FromToRotation(HandLocalL.normalized, d.normalized);
            rig.ArmL.localRotation = Quaternion.Slerp(rig.ArmL.localRotation, q, twoHandW * weight);
        }

        // v056 3인칭: 오른손에 지금 무기 (1인칭 모델과 같은 것, 손잡이가 손끝). 겨눌 땐 조준점을, 아니면 팔 방향을 봄
        private void UpdateGun(bool show, Vector3 aimAt, bool hideRender)
        {
            int wi = show ? player.WeaponIndex : -1;
            if (wi != gunShown)
            {
                gunShown = wi;
                gun = null;
                if (wi >= 0 && wi < WeaponDefs.All.Length)
                {
                    if (!guns.TryGetValue(wi, out gun) || gun == null || gun.Root == null)
                    {
                        if (gunHold == null)
                        {
                            gunHold = new GameObject("TpGun").transform;
                            gunHold.SetParent(transform, false);
                        }
                        string code = WeaponDefs.All[wi].Code;
                        gun = ViewModels.Has(code) ? ViewModels.Build(code, gunHold) : null;
                        if (gun != null)
                        {
                            gun.Root.name = "TP_" + code;
                            gun.Root.transform.localPosition = -gun.Grip;
                            gun.Root.transform.localRotation = Quaternion.identity;
                            GB.SetLayer(gun.Root, GB.PlayerLayer);
                            foreach (Renderer r in gun.Root.GetComponentsInChildren<Renderer>(true)) r.enabled = !hideRender;   // 1인칭이면 숨김 (3인칭으로 바꿀 때 OrbitCamera.ShowBody가 켬)
                        }
                        guns[wi] = gun;
                    }
                }
                foreach (KeyValuePair<int, VmInfo> kv in guns)
                    if (kv.Value != null && kv.Value.Root != null) kv.Value.Root.SetActive(kv.Value == gun);
            }
            if (gun == null || gunHold == null) return;
            Vector3 hand = HandR;
            Vector3 arm = hand - rig.ArmR.position;
            Vector3 dir = arm.sqrMagnitude > 1e-4f ? arm.normalized : transform.forward;
            Vector3 toAim = aimAt - hand;
            if (aimW > 0.01f && toAim.sqrMagnitude > 0.01f) dir = Vector3.Slerp(dir, toAim.normalized, aimW);
            // 재장전: 총구를 숙이고 옆으로 눕힘 · 탄창은 빠졌다 들어감 (드럼은 그대로)
            float rb = 0f;
            if (player.Reloading)
            {
                float r = player.Reload01;
                rb = Ease01(r / 0.12f) * (1f - Ease01((r - 0.85f) / 0.15f));
                dir = Vector3.Slerp(dir, -transform.up, 0.35f * rb);
            }
            if (gun.Mag != null && gun.Style != VmStyle.Drum)
            {
                float r = player.Reload01;
                bool off = player.Reloading && r > 0.28f && r < 0.6f;
                if (gun.Mag.gameObject.activeSelf == off) gun.Mag.gameObject.SetActive(!off);
            }
            gunHold.SetPositionAndRotation(hand, Quaternion.LookRotation(dir, transform.up) * Quaternion.Euler(0f, 0f, 32f * rb));
            gunHold.localScale = Vector3.one * GunScale;
        }
    }
}
