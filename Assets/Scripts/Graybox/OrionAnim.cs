using UnityEngine;

namespace ProjectN
{
    // v167 OR-10N 팔 움직임 (사용자 12-25: 3인칭에서 움직임이 없어 밋밋함)
    //  팔 두 마디를 '머리가 있을 자리'로 움직임 (TwoBone) · 머리는 따로 볼 곳을 봄 — 1.3배 크게
    //  - 평소: 2~4초마다 다른 일 (둘러보기 · 헬멧 옆으로 내려와 같이 앞을 봄 · 주인 얼굴을 봄 · 손에 든 것을 봄 · 위로 뻗어 멀리 봄), 시선은 휙 옮겼다 멈춤
    //  - 위협: 그쪽으로 뻗으며 홱 돌아봄 + 훑는 빛 · 수리: 어깨 위로 내려와 그 자리를 비춤 · 말할 때: 끄덕임
    //  - 빨리 날면 배낭 뒤로 접음 · 출발·정지 땐 관성으로 휘청 · 쏠 때 움찔 · 조종석에선 접어 둠
    public class OrionAnim
    {
        private enum Act { Look, Peek, Face, Hands, High }
        private const float Scale = 1.3f;
        private static readonly Vector3 Rest = new Vector3(-0.44f, 1.66f, -0.30f), PeekAt = new Vector3(-0.36f, 1.52f, 0.04f), HighAt = new Vector3(-0.24f, 1.80f, -0.14f),
            Tuck = new Vector3(-0.17f, 1.40f, -0.50f), FaceAt = new Vector3(-0.47f, 1.60f, 0.16f), HandsAt = new Vector3(-0.38f, 1.42f, 0.10f), SeatAt = new Vector3(-0.18f, 1.30f, -0.46f);
        private readonly PlayerModel.Rig rig;
        private readonly Vector3 a, b, restPole, basePos;
        private Vector3 at, vel, eyeDir = Vector3.forward, eyeGoal = Vector3.forward;
        private Act act;
        private float nextAct, nextEye, scanT, nextScan = 6f, kick, level;
        private Transform scan;
        private int shots = -1;

        public OrionAnim(PlayerModel.Rig r)
        {
            rig = r;
            a = r.Arm2.localPosition * Scale; b = r.Head.localPosition * Scale;
            Vector3 m = a + b;
            restPole = (a - m * (Vector3.Dot(a, m) / m.sqrMagnitude)).normalized;
            basePos = r.OrionBase.localPosition;
            r.OrionBase.localScale = Vector3.one * Scale;
            at = Rest;
            // 훑는 빛: 렌즈에서 나가는 납작한 부채 (점 디더)
            var go = new GameObject("OrionScan");
            scan = go.transform;
            scan.SetParent(r.Head, false);
            scan.localPosition = r.Lens != null ? r.Lens.localPosition : Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = Afterburner.Cone;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = DotFx.Glow(new Color(0.4f, 0.95f, 1f, 0.55f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<NoTint>();
            go.SetActive(false);
        }

        public void Kick(float k = 1f) { kick = Mathf.Min(1.5f, kick + k); }
        public void Scan(float secs = 0.9f) { scanT = Mathf.Max(scanT, secs); }

        public void Tick(in AvatarState s, Transform root, Vector3 accLocal, float spd, float dt)
        {
            float t = Time.time;
            Transform body = rig.Body;
            bool threat = s.OrionLevel > 0;
            if (threat && level <= 0f) { Scan(); nextEye = 0f; }
            level = s.OrionLevel;
            if (shots < 0) shots = s.Shots;
            else if (shots != s.Shots) { shots = s.Shots; kick = Mathf.Max(kick, 0.35f); }

            // 할 일 고르기
            if (t >= nextAct)
            {
                float r = Random.value;
                act = r < 0.36f ? Act.Look : r < 0.62f ? Act.Peek : r < 0.76f ? Act.Face : r < 0.88f ? Act.Hands : Act.High;
                nextAct = t + (act == Act.Face || act == Act.Hands ? Random.Range(1.4f, 2.2f) : Random.Range(2.2f, 4.2f));
                nextEye = 0f;
            }
            Vector3 aim = s.Aim - rig.Head.position, goal, look;
            float speed = 11f;
            if (s.Seated) { goal = SeatAt; look = root.forward; speed = 4f; }
            else if (threat && s.OrionLevel == 2) { Vector3 d = body.InverseTransformDirection(s.OrionDir); goal = Vector3.Lerp(HighAt, PeekAt, Mathf.Clamp01(d.z)) + d * 0.08f; look = s.OrionDir; speed = 20f; }
            else if (s.Repairing || s.Reaching) { goal = PeekAt + new Vector3(0f, 0.02f, 0.1f); look = aim; speed = 14f; Scan(0.3f); }
            else if (s.Outside && spd > 0.75f) { goal = Tuck; look = root.forward; speed = 8f; }
            else if (threat) { goal = act == Act.High ? HighAt : Rest; look = s.OrionDir; speed = 16f; }
            else if (s.OrionTalk) { goal = FaceAt; look = rig.Helmet != null ? rig.Helmet.position + rig.Helmet.up * 0.12f + root.forward * 0.1f - rig.Head.position : root.forward; }
            else
            {
                switch (act)
                {
                    case Act.Peek: goal = PeekAt; look = s.Aiming ? aim : root.forward; break;
                    case Act.Face: goal = FaceAt; look = rig.Helmet != null ? rig.Helmet.position + rig.Helmet.up * 0.12f - rig.Head.position : root.forward; break;
                    case Act.Hands: goal = HandsAt; look = (rig.ForeR != null ? rig.ForeR.position : root.position) + root.forward * 0.25f - rig.Head.position; break;
                    case Act.High: goal = HighAt; look = Glance(root, t, 80f); break;
                    default: goal = Rest; look = Glance(root, t, 55f); break;
                }
            }

            // 머리 자리: 튕기며 따라감 + 관성 + 숨쉬듯 흔들림 + 움찔
            goal += new Vector3(Mathf.Sin(t * 1.1f) * 0.012f, Mathf.Sin(t * 1.7f + 1f) * 0.016f, Mathf.Sin(t * 0.9f + 2f) * 0.012f) - Vector3.ClampMagnitude(accLocal, 1f) * 0.16f;
            goal.z -= kick * 0.05f;
            float sdt = Mathf.Min(dt, 1f / 30f) * 0.5f;
            for (int i = 0; i < 2; i++) { vel += ((goal - at) * 95f - vel * 12.5f) * sdt; at += vel * sdt; }
            kick *= Mathf.Exp(-12f * dt);
            TwoBone.Solve(basePos, a, b, restPole, at, new Vector3(-0.75f, 0.25f, -0.6f), out Quaternion u, out Quaternion f);
            rig.OrionBase.localRotation = u;
            rig.Arm2.localRotation = f;

            // 머리 방향: 휙 돌고 멈춤 · 말할 때 끄덕 · 기우뚱
            if (look.sqrMagnitude < 1e-4f) look = root.forward;
            eyeDir = Vector3.Slerp(eyeDir, look.normalized, 1f - Mathf.Exp(-speed * dt));
            Vector3 up = Mathf.Abs(Vector3.Dot(eyeDir, root.up)) > 0.97f ? root.forward : root.up;
            float nod = s.OrionTalk ? Mathf.Sin(t * 9f) * 5f + Mathf.Sin(t * 5.3f) * 4f : 0f, tilt = s.OrionTalk ? Mathf.Sin(t * 2.1f) * 12f : act == Act.Face && !threat ? 16f : Mathf.Sin(t * 0.6f) * 4f;
            rig.Head.rotation = Quaternion.LookRotation(eyeDir, up) * Quaternion.Euler(nod - kick * 9f, 0f, tilt);

            // 훑는 빛
            if (t >= nextScan) { nextScan = t + Random.Range(7f, 13f); if (!s.Seated && spd < 0.5f) Scan(0.8f); }
            scanT -= dt;
            bool show = scanT > 0f && !s.Seated;
            if (scan.gameObject.activeSelf != show) scan.gameObject.SetActive(show);
            if (show)
            {
                scan.localRotation = Quaternion.Euler(Mathf.Sin(t * 7f) * 16f, 0f, 0f);
                scan.localScale = new Vector3(0.55f, 0.012f, 1.5f) * Random.Range(0.94f, 1.04f);
            }
        }

        // 둘러보기: 0.6~1.6초마다 새 곳으로 휙
        private Vector3 Glance(Transform root, float t, float wide)
        {
            if (t >= nextEye)
            {
                nextEye = t + Random.Range(0.6f, 1.6f);
                eyeGoal = Quaternion.Euler(Random.Range(-22f, 24f), Random.Range(-wide, wide), 0f) * Vector3.forward;
            }
            return root.TransformDirection(eyeGoal);
        }
    }
}
