using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v160 EN10 군집 자폭정 (사용자 12-25: 단순해도 탄을 받아 주는 군집형 적이 필요 · 적은 약하게, 수는 많게) ──
    //  한 무리(SwarmFlock)가 뭉쳐 소용돌이치며 날아오다가 정거장 앞에서 풀어져 하나씩 모듈로 내리꽂힘 → 닿으면 터짐 (피해 작음 · 보상 작음)
    //  약하고 빨라 다른 적보다 앞서 와 모듈의 화력을 받아 냄 · 산탄 · 범위 · 다중 조준이 잘 들음 · 다섯 중 하나는 가까운 플레이어에게
    public class SwarmFlock
    {
        public const int MaxAlive = 48;
        public static int Alive;
        public int Count;
        private static ushort ids;
        public readonly ushort Id = ++ids;   // v182 멀티: 무리 번호
        public float Radius => 3.2f + Mathf.Sqrt(Count) * 1.5f;
        public Vector3 Point, Vel, Axis = Vector3.forward;
        public float DiveAt = -1f;
        private float phase = Random.value * 20f, lastStep = -1f;
        private bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Alive = 0; }

        // 무리의 가운데가 정거장으로 (좌우·위아래로 크게 흔들리며) · 물리 프레임마다 한 번만
        public void Step(Station st, Vector3 from, float speed)
        {
            if (!started) { started = true; Point = from; Axis = (st.transform.position - from).normalized; }
            float now = Time.fixedTime;
            if (now == lastStep) return;
            float dt = lastStep < 0f ? Time.fixedDeltaTime : Mathf.Min(0.1f, now - lastStep);
            lastStep = now;
            Vector3 to = st.transform.position - Point;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.1f ? to / dist : Vector3.forward;
            if (DiveAt < 0f && dist < st.Extent + 42f) DiveAt = now;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right;
            Vector3 want = (dir + side * (Mathf.Sin(now * 0.9f + phase) * 0.6f) + Vector3.up * (Mathf.Cos(now * 0.7f + phase) * 0.3f)).normalized * speed;
            if (DiveAt >= 0f) want = Vector3.Cross(dir, Vector3.up).normalized * speed * 0.5f;   // 다 풀릴 때까지 앞에서 맴돎
            Vel = Vector3.MoveTowards(Vel, want, 14f * dt);
            Point += Vel * dt;
            if (Vel.sqrMagnitude > 1f) Axis = Vector3.Slerp(Axis, Vel.normalized, 2f * dt).normalized;
        }
    }

    public class EnemySwarm : Enemy
    {
        private SwarmFlock flock;
        private int index;
        private Vector3 seed, spot, normal;
        private float turn, diveAt, chooseAt = -1f;
        private bool dive, counted, atPlayer;
        private StationSection target;
        public override string Status => dive ? "돌입" : "접근";
        public override byte NetState { get => (byte)(dive ? 1 : 0); set { if (value == 1 && !dive) { dive = true; diveAt = Time.fixedTime; } } }
        public override void NetWrite(System.IO.BinaryWriter w, bool late) { base.NetWrite(w, late); w.Write(flock != null ? flock.Id : (ushort)0); w.Write((byte)index); w.Write((byte)(flock != null ? flock.Count : 1)); }
        public override void NetRead(System.IO.BinaryReader r) { base.NetRead(r); ushort id = r.ReadUInt16(); int ix = r.ReadByte(); Join(NetWorld.Flock(id, r.ReadByte()), ix); }
        protected override void NetBurst(byte by)
        {
            Vector3 p = transform.position;
            hp = 0f;
            DotFx.Boom(p, 1.5f);
            Sfx.At("exp.small", p, 0.45f, Random.Range(1.2f, 1.5f));
            TetherPlayer me = TetherPlayer.Main;
            if (me != null && ((IPlayerTarget)me).Exposed && (me.transform.position - p).sqrMagnitude < 9f) ((IPlayerTarget)me).TakeHit(EnemyDefs.SwarmPlayerHit * DmgMul, p);
            Uncount();
            Destroy(gameObject);
        }
        protected override float KeepRange => InTransit ? 100000f : 300f;

        public void Join(SwarmFlock f, int i)
        {
            flock = f;
            index = i;
            f.Count = Mathf.Max(f.Count, i + 1);
        }

        protected override void Build()
        {
            seed = Random.onUnitSphere * Mathf.Pow(Random.value, 0.4f);
            turn = Random.Range(0.7f, 1.3f) * (Random.value < 0.5f ? -1f : 1f);
            if (ShipModel.Build(Def.Code, transform) == null) SBlk("Body", Vector3.zero, new Vector3(1.4f, 0.8f, 2.2f), Hull.Skin.ExtArmor, SkinHull);
            gameObject.AddComponent<SphereCollider>().radius = 1.15f;   // 맞히기 쉽게 조금 크게
            SwarmFlock.Alive++;
            counted = true;
        }

        private void Uncount() { if (counted) { counted = false; SwarmFlock.Alive--; } }
        void OnDestroy() { Uncount(); }

        protected override Vector3 Think(float dt)
        {
            if (flock == null) Join(new SwarmFlock(), 0);
            float now = Time.fixedTime;
            Vector3 p = Pos;
            if (!dive)
            {
                flock.Step(station, p, Def.Speed);
                if (!Puppet && flock.DiveAt >= 0f && now >= flock.DiveAt + index * 0.16f) { dive = true; diveAt = now; }
                else
                {
                    Vector3 o = Quaternion.AngleAxis(now * 46f * turn, flock.Axis) * (seed * flock.Radius);   // 무리 축 둘레를 저마다 돎
                    Vector3 v = flock.Vel + (flock.Point + o - p) * 1.3f;
                    v = Vector3.ClampMagnitude(v, Def.Speed * 1.7f);
                    Face(v, 260f);
                    return v;
                }
            }
            if (Puppet) return Vector3.zero;   // v182 내리꽂는 길은 방장 것
            IPlayerTarget pl = PlayerTargets.Near(p);
            if (chooseAt < 0f || now - chooseAt > 9f || !atPlayer && (target == null || target.State == SectionState.Lost))
            {
                chooseAt = now;
                atPlayer = index % 5 == 0 && pl != null && pl.Exposed && (pl.Pos - p).sqrMagnitude < 60f * 60f;
                if (!atPlayer) Choose(p);
            }
            if (atPlayer && (pl == null || !pl.Exposed)) { chooseAt = -1f; return Vel(p, station.transform.position, dt); }
            Vector3 goal = atPlayer ? pl.Pos : spot;
            if (atPlayer && (goal - p).sqrMagnitude < 1.7f * 1.7f) { pl.TakeHit(EnemyDefs.SwarmPlayerHit * DmgMul, p); Burst(null, p, Vector3.up); return Vector3.zero; }
            Vector3 dv = Vel(p, goal, dt);
            float len = dv.magnitude * dt + 0.9f;
            if (Physics.Raycast(p, dv.normalized, out RaycastHit h, len, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                Burst(h.collider.GetComponentInParent<StationSection>(), h.point, h.normal);
                return Vector3.zero;
            }
            if (!atPlayer && (goal - p).sqrMagnitude < 1.2f) { Burst(target, spot, normal); return Vector3.zero; }
            return dv;
        }

        // 내리꽂기: 처음 0.5초는 바깥으로 벌어졌다가 표적으로 휘어 감
        private Vector3 Vel(Vector3 p, Vector3 goal, float dt)
        {
            float u = Mathf.Clamp01((Time.fixedTime - diveAt) / 1.1f);
            Vector3 to = (goal - p).normalized;
            Vector3 cur = vel.sqrMagnitude > 1f ? vel.normalized : to;
            Vector3 dir = Vector3.RotateTowards(cur, (to + seed * (0.9f * (1f - u))).normalized, Mathf.Lerp(1.6f, 5f, u) * dt, 0f);
            Face(dir, 400f);
            return dir * Def.Speed * Mathf.Lerp(1f, 1.55f, u);
        }

        private void Choose(Vector3 p)
        {
            var pool = new List<StationSection>();
            foreach (StationSection s in station.Sections) if (s != null && s.State != SectionState.Lost) pool.Add(s);
            target = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : station.Core;
            Surface(target, p - target.Center + Random.insideUnitSphere * 4f, out spot, out normal);
        }

        private void Burst(StationSection s, Vector3 at, Vector3 n)
        {
            if (hp <= 0f) return;
            GoneBy = 2;
            hp = 0f;
            if (s != null && s.State != SectionState.Lost) s.Damage(EnemyDefs.SwarmHit * DmgMul, at, -n, 0.8f);
            DotFx.Boom(at, 1.5f);
            Sfx.At("exp.small", at, 0.45f, Random.Range(1.2f, 1.5f));
            Uncount();
            Destroy(gameObject);
        }

        // 작은 것이 한꺼번에 많이 부서지므로 가볍게
        protected override void KillFx()
        {
            if (FxPiece.Crowded) DotFx.Pop(transform.position, 1.8f, new Color(1f, 0.6f, 0.3f));
            else DotFx.Boom(transform.position, 1.7f);
        }
        protected override void Shatter() { }
    }
}
