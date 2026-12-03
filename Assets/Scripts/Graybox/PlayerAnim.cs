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
    [DefaultExecutionOrder(-10)]   // 생명선(TetherPlayer.LateUpdate)이 움직인 배낭 자리를 쓰게 먼저
    public class PlayerAnim : MonoBehaviour
    {
        private static readonly Color JetCol = new Color(0.82f, 0.92f, 1f);
        // 배낭 네 귀퉁이 (모델 기준, 발밑이 원점) · 오른손 끝 (오른팔 관절 기준)
        private static readonly Vector3[] PackCorners =
        {
            new Vector3(-0.17f, 1.38f, -0.33f), new Vector3(0.17f, 1.38f, -0.33f),
            new Vector3(-0.17f, 1.0f, -0.33f), new Vector3(0.17f, 1.0f, -0.33f),
        };
        private static readonly Vector3 HandLocal = new Vector3(0.16f, -0.55f, 0.07f);
        private const float PackMidY = 1.19f;

        private TetherPlayer player;
        private PlayerModel.Rig rig;
        private Transform port;                // 생명선 연결점 (배낭 아래 받침, 몸통을 따라감)
        private Vector2 lean, leanV;           // 기울기 스프링: x 오른쪽 · y 위 (속도 / 최고 속도)
        private Vector3 prevVel, accel;
        private float weight, nextJet, aimW;
        private Quaternion helmRot = Quaternion.identity;

        public bool HasArms => rig != null && rig.ArmR != null;
        public Vector3 BackPoint => port != null ? port.position : transform.TransformPoint(new Vector3(0f, 0.05f, -0.3f));
        public Vector3 HandR => HasArms ? rig.ArmR.TransformPoint(HandLocal) : transform.TransformPoint(new Vector3(0.38f, 0.1f, 0.65f));

        void Awake()
        {
            player = GetComponent<TetherPlayer>();
            if (player != null) player.Anim = this;
            rig = PlayerModel.Last;
            if (rig != null && (rig.Root == null || rig.Pose == null || !rig.Root.IsChildOf(transform))) rig = null;
            if (rig != null && rig.Body != null)
            {
                port = new GameObject("TetherPort").transform;
                port.SetParent(rig.Body, false);
                port.position = transform.TransformPoint(new Vector3(0f, 0.05f, -0.3f));   // v036 배낭 아래 회색 받침
            }
        }

        void LateUpdate()
        {
            if (rig == null || player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;   // 일시정지: 자세 그대로
            float t = Time.time;
            bool fp = player.FirstPerson;
            weight = Mathf.MoveTowards(weight, fp ? 0f : 1f, dt * 3f);

            // 속도·가속 (플레이어 기준: x 오른쪽 · y 화면 위 · z 정거장 쪽)
            Vector3 vel = player.Velocity;
            accel = Vector3.Lerp(accel, (vel - prevVel) / dt, 1f - Mathf.Exp(-20f * dt));
            prevVel = vel;
            Vector3 lv = transform.InverseTransformDirection(vel);
            float vmax = Mathf.Max(1f, player.MoveSpeedMax);
            Vector2 target = fp ? Vector2.zero : new Vector2(Mathf.Clamp(lv.x / vmax, -1f, 1f), Mathf.Clamp(lv.y / vmax, -1f, 1f));
            float sdt = Mathf.Min(dt, 1f / 30f) * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                leanV += ((target - lean) * 55f - leanV * 8f) * sdt;
                lean += leanV * sdt;
            }
            float spd = fp ? 0f : Mathf.Clamp01(new Vector2(lv.x, lv.y).magnitude / vmax);

            // 수리: 오른팔이 수리 자리를 가리킴 (몸도 그쪽으로 조금 숙임)
            bool aiming = !fp && player.Repairing && HasArms;
            aimW = Mathf.MoveTowards(aimW, aiming ? 1f : 0f, dt * 6f);

            // ── 몸 전체 ──
            Vector3 drift = new Vector3(Mathf.Sin(t * 0.63f) * 0.04f, Mathf.Sin(t * 1.15f) * 0.07f, Mathf.Sin(t * 0.49f + 1f) * 0.03f);
            float roll = -lean.x * 26f + Mathf.Sin(t * 0.53f) * 5f;
            float pitch = -lean.y * 14f + spd * 6f + Mathf.Sin(t * 0.41f + 1.3f) * 4f + aimW * 8f;
            float yaw = lean.x * 16f + Mathf.Sin(t * 0.29f) * 4f;
            rig.Pose.localPosition = drift * weight;
            rig.Pose.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(pitch, yaw, roll), weight);

            // ── 팔 (z: +면 오른쪽으로 · x: +면 뒤로) ──
            float drag = -lean.x * 18f;   // 가는 반대쪽으로 끌림
            float spread = 10f + Mathf.Sin(t * 0.8f) * 5f + Mathf.Abs(lean.y) * 18f + spd * 8f;
            float swing = lean.y * 12f;   // 위로 가면 팔이 뒤로 젖혀짐, 아래로 가면 앞으로
            if (rig.ArmL != null)
                rig.ArmL.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(Mathf.Sin(t * 0.7f + 0.5f) * 6f + swing, 0f, -spread + drag), weight);
            if (rig.ArmR != null)
            {
                Quaternion r = Quaternion.Euler(Mathf.Sin(t * 0.7f + 2.1f) * 6f + swing, 0f, spread + drag);
                if (aimW > 0f)
                {
                    Vector3 d = rig.ArmR.parent.InverseTransformDirection(player.RepairPoint - rig.ArmR.position);
                    if (d.sqrMagnitude > 1e-4f) r = Quaternion.Slerp(r, Quaternion.FromToRotation(HandLocal.normalized, d.normalized), aimW);
                }
                rig.ArmR.localRotation = Quaternion.Slerp(Quaternion.identity, r, weight);
            }

            // ── 다리: 빨리 갈수록 번갈아 차듯 흔듦 ──
            float kick = Mathf.Sin(t * (1.3f + spd * 7f)) * (3f + spd * 12f);
            float legSpread = 4f + Mathf.Sin(t * 0.6f + 0.8f) * 3f;
            float legDrag = -lean.x * 22f, legSwing = lean.y * 14f;
            if (rig.LegL != null)
                rig.LegL.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(kick + legSwing + Mathf.Sin(t * 0.5f) * 4f, 0f, -legSpread + legDrag), weight);
            if (rig.LegR != null)
                rig.LegR.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-kick + legSwing + Mathf.Sin(t * 0.5f + 1.7f) * 4f, 0f, legSpread + legDrag), weight);

            // ── 헬멧: 고른 모듈 쪽 / 가는 쪽 ──
            if (rig.Helmet != null)
            {
                float hy = lean.x * 20f + Mathf.Sin(t * 0.37f) * 12f, hp = -lean.y * 10f + Mathf.Sin(t * 0.31f) * 5f;
                ModuleSlot sel = player.Selected;
                if (!fp && (sel != null || aiming))
                {
                    Vector3 at = aiming ? player.RepairPoint : sel.WorldBounds.center;
                    Vector3 d = rig.Helmet.parent.InverseTransformDirection(at - rig.Helmet.position);
                    hy = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.1f, d.z)) * Mathf.Rad2Deg, -45f, 45f);
                    hp = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -30f, 30f);
                }
                helmRot = Quaternion.Slerp(helmRot, Quaternion.Euler(hp, hy, 0f), 1f - Mathf.Exp(-5f * dt));
                rig.Helmet.localRotation = Quaternion.Slerp(Quaternion.identity, helmRot, weight);
            }

            // ── 자세 제어 분사: 세게 가속할 때 가속 반대쪽 배낭 귀퉁이에서 ──
            if (!fp && weight > 0.5f && t >= nextJet && rig.Body != null)
            {
                Vector3 la = transform.InverseTransformDirection(accel);
                la.z = 0f;
                if (la.magnitude > vmax * 2.5f)
                {
                    nextJet = t + 0.06f;
                    Vector3 jl = -la.normalized;
                    Vector3 jw = transform.TransformDirection(jl);
                    foreach (Vector3 c in PackCorners)
                    {
                        if (c.x * jl.x + (c.y - PackMidY) * jl.y <= 0f) continue;   // 분사 방향 쪽 귀퉁이만
                        Vector3 p = rig.Body.TransformPoint(c);
                        GrayboxFx.Line(p, p + jw * Random.Range(0.45f, 0.7f), JetCol, 0.12f, 0.07f);
                    }
                }
            }
        }
    }
}
