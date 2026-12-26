using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 우주복 움직임 (v041 → v167 다시 · v168 상태만 읽음)
    //  - 읽는 것은 AvatarState 하나: 내 플레이어 = TetherPlayer.Fill · 다른 사람 = RemoteAvatar가 사이 채운 상태 → 모두 같은 모습
    //  - v167 팔꿈치·무릎: 무중력 기본 자세(허벅지 앞 · 무릎 굽힘) · 가는 쪽으로 몸이 기울고 다리는 끌리며 차듯 흔들림 · 멈추면 다리가 앞으로 흔들렸다 돌아옴
    //  - v167 총: 개머리판을 오른 어깨에 대고 두 손으로 겨눔 (예전 = 곧은 팔로 뻗어 쥠) · 권총·공구는 앞으로 내밀어 쥠 · 쏠 때마다 반동 · 재장전(왼손 탄창 → 허리 → 탄창)
    //  - v167 앉은 자세: 대형 포탑·기체 조종석 (엉덩이·무릎 굽힘 · 두 손은 조종간) — 바깥 시점에서 캐노피 안에 보임
    //  - 1인칭에서도 자세는 계속 계산 (몸은 숨겨져 있음) → 3인칭으로 바꿀 때 튀지 않음
    //  - v057 분사 = 배낭 분사구 4개에 붙은 원뿔 불꽃 (미는 쪽 반대로)
    [DefaultExecutionOrder(-10)]   // 생명선(TetherPlayer.LateUpdate)이 움직인 배낭 자리를 쓰게 먼저
    public class PlayerAnim : MonoBehaviour
    {
        // 장갑 가운데 (어깨 기준 · 팔을 편 모양) → 팔꿈치 기준
        private static readonly Vector3 HandLocal = new Vector3(0.31f, -0.53f, 0.09f), HandLocalL = new Vector3(-0.31f, -0.53f, 0.09f);
        private static Vector3 ForeHandR => HandLocal - PlayerModel.ElbowR;
        private static Vector3 ForeHandL => HandLocalL - PlayerModel.ElbowL;
        private static readonly Vector3 EyeFromPivot = new Vector3(0f, 0.57f, 0.06f);   // 몸 가운데(골반 위) → 헬멧 눈 자리
        // v057 배낭 분사구 네 개 (모델 메시에서 찾은 자리) · 기본 분사 방향: 아래 둘 = 아래·뒤 · 위 둘 = 위·뒤 (필요한 쪽으로 꺾임)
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

        private TetherPlayer player;           // 내 플레이어 (다른 사람이면 null)
        private PlayerModel.Rig rig;
        private Transform port;                // 생명선 연결점 (배낭 아래 받침, 몸통을 따라감)
        private AvatarState S;
        private OrionAnim orion;
        public AvatarState State => S;
        public OrionAnim Orion => orion;
        public PlayerModel.Rig Rig => rig;

        // 튕기는 값 하나 (목표로 가며 조금 넘쳤다 돌아옴)
        private struct Spring
        {
            public float X, V;
            public float To(float goal, float k, float c, float dt) { V += ((goal - X) * k - V * c) * dt; X += V * dt; return X; }
        }
        private Spring leanX, leanY, leanZ, thighL, thighR, kneeL, kneeR, sideLeg, torso;
        private Vector3 prevVel, accel;
        private float weight, aimW, twoW, oneW, reachW, legPhase, spdS, recoil, seatW;
        private int shotsSeen = -1;
        private readonly Transform[] flame = new Transform[4], core = new Transform[4];   // v057 분사구에 붙은 불꽃
        private readonly float[] thrust = new float[4];
        private Transform gunHold;             // v056 손에 든 무기
        private readonly Dictionary<int, VmInfo> guns = new Dictionary<int, VmInfo>();
        private VmInfo gun;
        private int gunShown = -2;
        private const float GunScale = 1.15f;
        private Quaternion helmRot = Quaternion.identity;
        private bool seatShown;

        public bool HasArms => rig != null && rig.ArmR != null && rig.ForeR != null;
        public Vector3 BackPoint => port != null ? port.position : transform.TransformPoint(new Vector3(0f, 0.05f, -0.3f));
        public Vector3 HandR => HasArms ? rig.ForeR.TransformPoint(ForeHandR) : transform.TransformPoint(new Vector3(0.38f, 0.1f, 0.65f));
        // v056 탄도·수리 빔 시작점: 손에 든 무기의 총구 (없으면 손끝)
        public Vector3 GunTip => gun != null && gun.Root != null && gun.Root.activeInHierarchy ? gun.Root.transform.TransformPoint(gun.Muzzle) : HandR;
        public Vector3 HeadPoint => rig != null && rig.Helmet != null ? rig.Helmet.position : transform.position + transform.up * 0.6f;

        void Awake()
        {
            player = GetComponent<TetherPlayer>();
            if (player == null) return;   // 다른 사람: RemoteAvatar가 Bind를 부름
            player.Anim = this;
            Bind(PlayerModel.Last);
        }

        public void Bind(PlayerModel.Rig r)
        {
            rig = r;
            if (rig != null && (rig.Root == null || rig.Pose == null || !rig.Root.IsChildOf(transform))) rig = null;
            if (rig == null || rig.Body == null) return;
            BuildFlames();
            port = new GameObject("TetherPort").transform;
            port.SetParent(rig.Body, false);
            port.position = rig.Root.TransformPoint(PlayerModel.Port);   // v053 배낭 아래 통풍 틀 뒤
            if (rig.OrionBase != null && rig.Head != null) orion = new OrionAnim(rig);
        }

        void LateUpdate()
        {
            if (player == null || rig == null) return;
            player.Fill(ref S);
            Pose(Time.deltaTime);
        }

        // 다른 사람 (RemoteAvatar가 매 프레임)
        public void Drive(in AvatarState s, float dt) { S = s; if (rig != null) Pose(dt); }

        private static float C01(float x) => Mathf.Clamp01(x);

        private void Pose(float dt)
        {
            if (dt <= 0f) return;   // 일시정지: 자세 그대로
            float t = Time.time;
            weight = Mathf.MoveTowards(weight, 1f, dt * 3f);
            float sdt = Mathf.Min(dt, 1f / 30f) * 0.5f;

            // 속도·가속 (몸 기준: x 오른쪽 · y 위 · z 앞)
            Vector3 vel = S.Vel;
            accel = Vector3.Lerp(accel, Vector3.ClampMagnitude((vel - prevVel) / dt, 60f), 1f - Mathf.Exp(-14f * dt));
            prevVel = vel;
            float vmax = Mathf.Max(1f, VelMax);
            Quaternion inv = Quaternion.Inverse(transform.rotation);
            Vector3 lv = S.Outside ? inv * vel / vmax : Vector3.zero, la = S.Outside ? inv * accel / (vmax * 6f) : Vector3.zero;
            float fx = Mathf.Clamp(lv.x, -1f, 1f), fy = Mathf.Clamp(lv.y, -1f, 1f), fz = Mathf.Clamp(lv.z, -1f, 1f);
            spdS = Mathf.MoveTowards(spdS, C01(lv.magnitude), dt * 2.5f);
            float spd = spdS;
            legPhase += dt * (1.3f + spd * 5f);
            seatW = Mathf.MoveTowards(seatW, S.Seated ? 1f : 0f, dt * 8f);

            // 겨눔 · 두 손
            bool aiming = HasArms && S.Aiming && !S.Seated;
            // v201 왼손을 뻗는 동안: 총은 오른손으로 쥔 채 아래로 내림
            bool reaching = aiming && S.Reaching;
            reachW = Mathf.MoveTowards(reachW, reaching ? 1f : 0f, dt * 6f);
            aimW = Mathf.MoveTowards(aimW, aiming && !reaching ? 1f : 0f, dt * 6f);
            ShowGun(S.Outside && S.Weapon >= 0 && HasArms && weight > 0.3f ? S.Weapon : -1);
            bool hasGun = gun != null && gun.Root != null, small = hasGun && gun.Grip.z < 0.1f;   // 권총·공구
            twoW = Mathf.MoveTowards(twoW, aiming && hasGun && (gun.Style != VmStyle.None || gun.HasHandL) ? 1f : 0f, dt * 5f);
            oneW = Mathf.MoveTowards(oneW, aiming && !hasGun && !reaching ? 1f : 0f, dt * 5f);
            if (shotsSeen < 0) shotsSeen = S.Shots;
            else if (S.Shots != shotsSeen) { shotsSeen = S.Shots; float kb = S.Weapon >= 0 && S.Weapon < WeaponDefs.All.Length ? WeaponDefs.All[S.Weapon].KickBack : 0.03f; recoil = Mathf.Min(1.6f, recoil * 0.4f + Mathf.Clamp(kb * 22f, 0.45f, 1.5f)); torso.V -= 60f * recoil; }
            recoil *= Mathf.Exp(-13f * dt);

            // ── 다리 목표 (도): 허벅지 x- = 앞 · 무릎 x+ = 뒤로 굽힘 ──
            float fwdK = C01(fz), backK = C01(-fz), upK = C01(fy), dnK = C01(-fy), brake = Mathf.Clamp(-la.z, -1f, 1f);
            float ThighGoal(float rest, float ph) => S.Seated ? -88f : rest * (1f - 0.75f * fwdK) + 22f * fwdK - 26f * backK - 34f * dnK + 10f * upK - 30f * brake + Mathf.Sin(legPhase + ph) * (4f + 9f * spd);
            float KneeGoal(float rest, float ph) => S.Seated ? 84f : Mathf.Max(2f, rest * (1f - 0.45f * fwdK - 0.55f * upK) + 34f * dnK + 16f * backK + 18f * Mathf.Max(0f, brake) + (Mathf.Sin(legPhase + ph + 0.9f) * 0.5f + 0.5f) * (6f + 16f * fwdK));
            for (int i = 0; i < 2; i++)
            {
                leanX.To(fx, 55f, 8f, sdt); leanY.To(fy, 55f, 8f, sdt); leanZ.To(fz, 55f, 8f, sdt);
                thighL.To(ThighGoal(-26f, -1.57f), 70f, 9f, sdt); thighR.To(ThighGoal(-12f, 1.57f), 70f, 9f, sdt);
                kneeL.To(KneeGoal(52f, -1.57f), 85f, 10f, sdt); kneeR.To(KneeGoal(30f, 1.57f), 85f, 10f, sdt);
                sideLeg.To(-fx * 16f - la.x * 12f, 50f, 7f, sdt);
                torso.To(brake * -7f, 90f, 11f, sdt);
            }

            // ── 몸 전체 ──
            float open = 1f - seatW, lz = leanZ.X;
            float yaw = (leanX.X * 10f + Mathf.Sin(t * 0.29f) * 3f + twoW * (small ? 8f : 32f) + oneW * 14f) * open;
            float roll = (-leanX.X * 24f + Mathf.Sin(t * 0.53f) * 4f) * open;
            float pitch = Mathf.Lerp(-leanY.X * 12f + lz * (lz > 0f ? 24f : 14f) + Mathf.Sin(t * 0.41f + 1.3f) * 3f + 4f + torso.X, -6f, seatW);
            Quaternion q = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(pitch, yaw, roll), weight);
            if (S.Seated && Seat(out Vector3 eye, out Quaternion sr))
            {
                rig.Pose.SetPositionAndRotation(eye - sr * q * EyeFromPivot, sr * q);
                SeatBody(true);
            }
            else
            {
                rig.Pose.localPosition = new Vector3(Mathf.Sin(t * 0.63f) * 0.04f, Mathf.Sin(t * 1.15f) * 0.07f, Mathf.Sin(t * 0.49f + 1f) * 0.03f) * weight;
                rig.Pose.localRotation = q;
                SeatBody(false);
            }

            // ── 다리 ──
            float spread = 6f + 3f * Mathf.Sin(t * 0.6f);
            Bend(rig.LegL, Quaternion.Euler(thighL.X, -4f * seatW, -spread + sideLeg.X)); Bend(rig.ShinL, Quaternion.Euler(kneeL.X, 0f, 0f));
            Bend(rig.LegR, Quaternion.Euler(thighR.X, 4f * seatW, spread + sideLeg.X)); Bend(rig.ShinR, Quaternion.Euler(kneeR.X, 0f, 0f));

            // ── 쉬는 팔: 앞으로 떠 있음 · 가는 반대쪽으로 끌림 ──
            float arms = 2f + Mathf.Sin(t * 0.8f) * 4f + Mathf.Abs(leanY.X) * 16f + spd * 6f, drag = -leanX.X * 14f - la.x * 10f, swing = leanY.X * 14f + lz * 26f - brake * 22f;
            Quaternion aL = Quaternion.Euler(-16f + Mathf.Sin(t * 0.7f - 1f) * 6f + swing, 0f, -arms + drag), aR = Quaternion.Euler(-16f + Mathf.Sin(t * 0.7f + 1f) * 6f + swing, 0f, arms + drag);
            Quaternion eL = Quaternion.Euler(-38f - 10f * Mathf.Sin(t * 0.6f - 1f) + 18f * fwdK, 0f, 0f), eR = Quaternion.Euler(-38f - 10f * Mathf.Sin(t * 0.6f + 1f) + 18f * fwdK, 0f, 0f);

            if (HasArms)
            {
                Transform body = rig.Body;
                // ── 총: 개머리판 = 오른 어깨 앞 → 겨누는 점 (권총·공구 = 두 팔을 내밀어) ──
                if (hasGun && gunHold != null)
                {
                    Vector3 stock = body.TransformPoint(small ? new Vector3(0.05f, 1.2f, 0.02f) : new Vector3(0.17f, 1.19f, 0.10f));
                    Vector3 at = S.Aim - stock, dir = at.sqrMagnitude > 1f ? at.normalized : transform.forward;
                    Vector3 low = (transform.forward * 0.6f - transform.up * 0.8f + transform.right * -0.35f).normalized;   // 안 겨눌 때: 총구를 비스듬히 아래로
                    dir = Vector3.Slerp(low, dir, aimW);
                    float rb = 0f;
                    if (S.Reloading) { rb = Ease01(S.Reload01 / 0.12f) * (1f - Ease01((S.Reload01 - 0.85f) / 0.15f)); dir = Vector3.Slerp(dir, -transform.up, 0.28f * rb); }
                    Quaternion gr = Quaternion.LookRotation(dir, transform.up * 0.6f + body.up * 0.4f) * Quaternion.Euler(-5f * recoil, 0f, 32f * rb);
                    Vector3 hold = stock + gr * (small ? new Vector3(0f, -0.03f, 0.42f) : gun.Grip * GunScale) - dir * 0.045f * recoil;
                    gunHold.SetPositionAndRotation(hold, gr);
                    gunHold.localScale = Vector3.one * GunScale;
                    if (gun.Mag != null && gun.Style != VmStyle.Drum)
                    {
                        bool off = S.Reloading && S.Reload01 > 0.28f && S.Reload01 < 0.6f;
                        if (gun.Mag.gameObject.activeSelf == off) gun.Mag.gameObject.SetActive(!off);
                    }
                    if (twoW > 0f)
                    {
                        Vector3 hr = hold + gr * new Vector3(0f, -0.045f, -0.03f);
                        Transform g = gun.Root.transform;
                        Vector3 hl = g.TransformPoint(gun.HasHandL ? gun.HandL : small ? gun.Grip + new Vector3(-0.03f, -0.02f, 0f) : gun.Fore) + gr * new Vector3(-0.01f, -0.03f, 0f);
                        if (S.Reloading)
                        {
                            float r = S.Reload01;
                            Vector3 mag = gun.Mag != null ? gun.Mag.position : g.TransformPoint(gun.MagRest), belt = body.TransformPoint(new Vector3(-0.16f, 0.9f, 0.2f));
                            float toMag = Ease01((r - 0.05f) / 0.15f) * (1f - Ease01((r - 0.3f) / 0.1f)), toBelt = Ease01((r - 0.3f) / 0.15f) * (1f - Ease01((r - 0.55f) / 0.15f));
                            float again = Ease01((r - 0.55f) / 0.15f) * (1f - Ease01((r - 0.82f) / 0.12f));
                            hl = Vector3.Lerp(Vector3.Lerp(hl, mag, Mathf.Max(toMag, again)), belt, toBelt);
                        }
                        Reach(true, hr, new Vector3(0.75f, -0.65f, -0.1f), twoW, ref aR, ref eR);
                        Reach(false, hl, new Vector3(-0.55f, -0.8f, 0.1f), twoW, ref aL, ref eL);
                    }
                }
                if (oneW > 0f)   // 맨손 수리: 오른팔이 그 자리를 가리킴
                {
                    Vector3 sh = rig.ArmR.position;
                    Reach(true, sh + (S.Aim - sh).normalized * 0.56f, new Vector3(0.7f, -0.7f, -0.2f), oneW, ref aR, ref eR);
                }
                if (reachW > 0f)   // v201 왼손 → 그 자리에 닿음 (멀면 팔을 다 뻗어 그쪽으로) · 잡고 당기는 작은 움직임
                {
                    Vector3 sh = rig.ArmL.position, d = S.Aim - sh;
                    float len = Mathf.Min(Mathf.Max(0.2f, d.magnitude - 0.05f), 0.61f) - 0.035f * (0.5f + 0.5f * Mathf.Sin(t * 8.5f));
                    Reach(false, sh + d.normalized * len, new Vector3(-0.6f, -0.75f, 0f), Ease01(reachW), ref aL, ref eL);
                }
                if (seatW > 0f)   // 조종간
                {
                    float jig = Mathf.Sin(t * 2.3f) * 0.012f;
                    Reach(true, body.TransformPoint(new Vector3(0.17f + jig, 0.86f, 0.36f)), new Vector3(0.8f, -0.6f, -0.2f), seatW, ref aR, ref eR);
                    Reach(false, body.TransformPoint(new Vector3(-0.17f, 0.86f, 0.36f + jig)), new Vector3(-0.8f, -0.6f, -0.2f), seatW, ref aL, ref eL);
                }
            }
            Bend(rig.ArmL, aL); Bend(rig.ArmR, aR); Bend(rig.ForeL, eL); Bend(rig.ForeR, eR);

            // ── 헬멧: 겨누는 쪽 / 가는 쪽·천천히 둘러봄 ──
            if (rig.Helmet != null)
            {
                float hy = leanX.X * 20f + Mathf.Sin(t * 0.37f) * 12f, hp = -leanY.X * 10f + Mathf.Sin(t * 0.31f) * 5f;
                if (S.Aiming)
                {
                    Vector3 d = rig.Helmet.parent.InverseTransformDirection(S.Aim - rig.Helmet.position);
                    hy = Mathf.Clamp(Mathf.Atan2(d.x, Mathf.Max(0.1f, d.z)) * Mathf.Rad2Deg, -55f, 55f);
                    hp = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -35f, 35f);
                }
                helmRot = Quaternion.Slerp(helmRot, Quaternion.Euler(hp, hy, 0f), 1f - Mathf.Exp(-7f * dt));
                rig.Helmet.localRotation = Quaternion.Slerp(Quaternion.identity, helmRot, weight);
            }

            orion?.Tick(S, transform, la, spd, dt);

            // ── 분사: 앞으로 → 넷 모두 뒤로 · 위로 → 아래 둘 · 아래로 → 위 둘 · 옆으로 → 반대편 둘 · 멈출 때 = 반대 · 같은 속도면 약하게 계속 ──
            Vector3 jl = Vector3.zero;
            float pw = 0f;
            bool jets = S.Mode == AvatarMode.Eva && weight > 0.5f && (player == null || !player.FirstPerson);
            if (jets)
            {
                Vector3 push = la + lv * 0.3f;
                pw = push.magnitude;
                if (pw > 0.12f) jl = rig.Body.InverseTransformDirection(transform.TransformDirection(-push / pw));   // 분사 방향 (몸 기준)
            }
            UpdateFlames(dt, t, jets, jl, pw);
        }

        public float VelMax = 12f;   // 기울기 기준 속도 (m/s)

        private void Bend(Transform t, Quaternion q) { if (t != null) t.localRotation = Quaternion.Slerp(Quaternion.identity, q, weight); }

        // 손을 그 자리(세상)로 · pole = 팔꿈치가 향할 쪽 (몸 기준)
        private void Reach(bool right, Vector3 target, Vector3 pole, float w, ref Quaternion upper, ref Quaternion fore)
        {
            Transform arm = right ? rig.ArmR : rig.ArmL;
            TwoBone.Solve(arm.localPosition, right ? PlayerModel.ElbowR : PlayerModel.ElbowL, right ? ForeHandR : ForeHandL, Vector3.back,
                arm.parent.InverseTransformPoint(target), pole, out Quaternion u, out Quaternion f);
            upper = Quaternion.Slerp(upper, u, w);
            fore = Quaternion.Slerp(fore, f, w);
        }

        // ── 앉은 자리 ──
        private bool Seat(out Vector3 eye, out Quaternion rot) => AvatarSeats.Find(S, out eye, out rot);

        // 내 몸: 바깥 시점일 때만 조종석에 보임 (조종석 시점이면 숨김) · 시점이 바뀔 때는 OrbitCamera.ShowBody가 다시 정함
        private void SeatBody(bool seated)
        {
            if (player == null) return;
            bool want = seated && player.SeatBodyVisible;
            if (want == seatShown) return;
            seatShown = want;
            if (!seated) return;
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true)) if (!(r is LineRenderer)) r.enabled = want;
            if (gunHold != null) foreach (Renderer r in gunHold.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        // ── 손에 든 무기 (1인칭 모델과 같은 것) ──
        private void ShowGun(int wi)
        {
            if (wi == gunShown) return;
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
                        bool hide = player != null && player.FirstPerson;   // 1인칭이면 숨김 (3인칭으로 바꿀 때 OrbitCamera.ShowBody가 켬)
                        foreach (Renderer r in gun.Root.GetComponentsInChildren<Renderer>(true)) r.enabled = !hide;
                    }
                    guns[wi] = gun;
                }
            }
            foreach (KeyValuePair<int, VmInfo> kv in guns)
                if (kv.Value != null && kv.Value.Root != null) kv.Value.Root.SetActive(kv.Value == gun);
        }

        // ── 배낭 분사 불꽃: 원뿔 두 겹(바깥 하늘빛 · 안 흰 심), 분사구 자식 → 몸이 기울고 돌아도 붙어 있음 ──
        private void BuildFlames()
        {
            // v157 부스트 불꽃과 같은 원뿔 + 점 디더
            Material flameMat = DotFx.Glow(new Color(0.35f, 0.65f, 1f, 0.92f)), coreMat = DotFx.Glow(new Color(0.92f, 0.97f, 1f, 1f));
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
            go.AddComponent<MeshFilter>().sharedMesh = Afterburner.Cone;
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
                float s = on && pw > 0.12f ? C01((Vector3.Dot(nd, jl) - 0.05f) / 0.6f) : 0f;   // 이 분사구가 그쪽을 향할 수 있는 만큼
                float want = s * C01((pw - 0.12f) / 0.9f + 0.25f);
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

        private static float Ease01(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
    }

    // v168 앉은 자리 찾기: 상태의 Seat(자리 번호) → 그 모듈의 대형 포탑 · 격납고 기체
    public static class AvatarSeats
    {
        public static Station St;
        public static bool Find(in AvatarState s, out Vector3 eye, out Quaternion rot)
        {
            eye = Vector3.zero; rot = Quaternion.identity;
            if (St == null || s.Seat == 0) return false;
            foreach (ModuleSlot sl in St.Slots)
            {
                if (sl == null || sl.Key != s.Seat || sl.Module == null) continue;
                if (s.Mode == AvatarMode.Gunner)
                {
                    MannedTurret mt = sl.Module.GetComponent<MannedTurret>();
                    if (mt == null) return false;
                    eye = mt.RiderPoint; rot = mt.SeatRot;   // v204
                    return true;
                }
                HangarModule h = sl.Module.GetComponent<HangarModule>();
                if (h == null || h.Ship == null || !h.Ship.PilotVisible) return false;
                eye = h.Ship.Eye; rot = h.Ship.transform.rotation;
                return true;
            }
            return false;
        }
        // v184 조종 중인 기체 (이름표 자리)
        public static Craft ShipOf(in AvatarState s)
        {
            if (St == null || s.Seat == 0 || s.Mode != AvatarMode.Pilot) return null;
            foreach (ModuleSlot sl in St.Slots) if (sl != null && sl.Key == s.Seat && sl.Module != null) return sl.Module.TryGetComponent(out HangarModule h) ? h.Ship : null;
            return null;
        }
        // v208 탄 사람의 탈것 (테두리를 두를 모델 뿌리): 조종하는 기체 · 대형 포탑. 사령부 콘솔은 아님
        public static Transform RideOf(in AvatarState s)
        {
            if (St == null || s.Seat == 0) return null;
            if (s.Mode == AvatarMode.Pilot) { Craft c = ShipOf(s); return c != null ? c.transform : null; }
            if (s.Mode != AvatarMode.Gunner) return null;
            ModuleSlot sl = St.SlotOf(s.Seat);
            return sl != null && sl.Module != null && sl.Module.TryGetComponent(out MannedTurret t) ? t.Body : null;
        }
        public static short IdOf(StationSection m) => m != null && m.Slot != null ? m.Slot.Key : (short)0;   // v182 번호 → 열쇠
    }
}
