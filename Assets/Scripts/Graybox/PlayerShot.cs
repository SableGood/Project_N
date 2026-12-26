using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v143 개인 화기의 날아가는 탄 (G-12 자이로젯 · P-12 플라즈마 · M-6 스웜 미사일)
    //  - 자리는 조준선(카메라 축)을 따라 계산하고, 보이는 모형만 총구에서 0.2초 동안 조준선으로 붙음 → 조준점 밑이 맞는 곳
    //  - 매 프레임 지나간 길을 훑어(가는 공) 맞은 것에 TetherPlayer.ShotHit · 끝까지 못 맞으면 사라짐 (스웜은 터짐)
    public class PlayerShot : MonoBehaviour
    {
        private TetherPlayer owner;
        private WeaponDef w;
        private Debris target;
        private Vector3 pos, dir, off;
        private float speed, gone, age, nextTrail, weave;
        private Transform vis;
        // v226 브레이커: 날아가는 중인 유도 로켓 (HUD가 표시) · 튕겨 나온 뒤 불이 붙음
        public static readonly List<PlayerShot> Live = new List<PlayerShot>();
        public const float IgniteAt = 0.1f, PopSpeed = 24f;
        public TetherPlayer Owner => owner;
        public Vector3 At => vis != null ? vis.position : pos;
        public bool Lit { get; private set; }
        public Debris Target => target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Live.Clear(); }
        void OnDestroy() { Live.Remove(this); }

        public static void Launch(TetherPlayer owner, WeaponDef w, Vector3 from, Vector3 tip, Vector3 dir, Debris target)
        {
            var go = new GameObject("PlayerShot " + w.Code);
            var s = go.AddComponent<PlayerShot>();
            s.owner = owner; s.w = w; s.target = target;
            s.pos = from; s.dir = dir.normalized; s.off = tip - from;
            s.speed = w.Seeker ? PopSpeed : Mathf.Max(5f, w.ShotSpeed);
            if (w.Seeker) Live.Add(s);
            s.weave = Random.Range(0f, 6.28f);
            s.vis = go.transform;
            go.transform.SetPositionAndRotation(tip, Quaternion.LookRotation(s.dir));
            if (w.BurnStack > 0f) DotShot.Attach(go, 0.15f, 0.55f, w.Tracer, 0.03f);   // v157 플라즈마: 일렁이는 빛 덩어리 + 흘리는 빛 조각 (예전 = 네모 둘)
            else   // 로켓탄·미사일: 요격 유도탄과 같은 몸통을 작게 + 꼬리 불꽃·연기
            {
                GameObject body = InterceptorFx.NewBody("Body", tip, w.Kind == WeaponKind.Swarm ? 0.42f : w.Seeker ? 0.34f : 0.24f);
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (owner == null) { Destroy(gameObject); return; }
            age += dt;
            bool seek = w.Seeker, cold = seek && age < IgniteAt;
            if (seek && !Lit && !cold)   // 튕겨 나온 로켓탄에 불이 붙어 치고 나감
            {
                Lit = true;
                speed = w.ShotSpeed;
                DotFx.Muzzle(vis.position - dir * 0.12f, -dir, 0.5f, null, vis);
                TurretFx.Begin(0.22f, 0.4f);
                for (int i = 0; i < 3; i++) TurretFx.MissileSmoke(vis.position - dir * (0.2f + 0.16f * i), -dir, 0.9f);
                TurretFx.End();
                Sfx.Play("fp.WP26.ign");
            }
            if (!cold) speed = Mathf.MoveTowards(speed, w.ShotTop, Mathf.Max(1f, w.ShotTop - w.ShotSpeed) * dt / 0.6f);
            if (target != null && !target.Alive) target = null;
            if (seek && !cold && owner.LaserOn && owner.Weapon == w)   // 조준하는 동안: 조준점을 따라감 (잠근 표적보다 먼저)
            {
                Vector3 to = owner.LaserPoint - pos;
                if (to.sqrMagnitude > 4f && Vector3.Dot(to, dir) > 0f) dir = Vector3.RotateTowards(dir, to.normalized, w.LaserTurn * Mathf.Deg2Rad * dt, 0f);
            }
            else if (target != null && w.Homing > 0f && !cold)
            {
                Vector3 tp = target.AimFrom(pos), to = tp + target.Velocity * Mathf.Min(1.2f, Vector3.Distance(tp, pos) / speed) - pos;   // v217 큰 배 = 남아 있는 선체
                float turn = w.Homing * (w.Kind == WeaponKind.Swarm ? Mathf.Clamp01((age - 0.12f) / 0.35f) : 1f);   // 스웜은 먼저 흩어졌다가 꺾임
                if (to.sqrMagnitude > 0.01f) dir = Vector3.RotateTowards(dir, to.normalized, turn * Mathf.Deg2Rad * dt, 0f);
            }
            float step = speed * dt;
            if (Physics.SphereCast(pos, w.BurnStack > 0f || seek ? 0.25f : 0.12f, dir, out RaycastHit hit, step, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                using (NetWorld.Me()) owner.ShotHit(w, hit, dir, gone + hit.distance);
                Destroy(gameObject);
                return;
            }
            pos += dir * step;
            gone += step;
            Vector3 shake = w.Kind == WeaponKind.Swarm ? (Vector3)(Random.insideUnitCircle * 0.02f) : Vector3.zero;
            vis.SetPositionAndRotation(pos + off * Mathf.Clamp01(1f - age / 0.2f) + shake, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, (age * 720f + weave * 57f) % 360f));
            if (w.BurnStack <= 0f && !cold)
            {
                bool sw = w.Kind == WeaponKind.Swarm || seek;
                TurretFx.Begin(sw ? 0.22f : 0.12f, 0.35f);
                TurretFx.MissileFlame(vis.position - dir * (sw ? 0.24f : 0.14f), 1f);
                if (age >= nextTrail)
                {
                    nextTrail = age + (sw ? 0.035f : 0.03f);
                    TurretFx.MissileSmoke(vis.position - dir * 0.3f, -dir, sw ? 1f : 0.8f);
                }
                TurretFx.End();
            }
            if (gone < w.MaxRange) return;
            if (w.SplashR > 0f) owner.ShotSplash(w, pos, null);
            Destroy(gameObject);
        }
    }
}
