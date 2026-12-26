using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 정거장으로 날아오는 데브리 (튜토리얼 1 '스윙바이' 상정)
    //  - 일반 파편: 작고 빠름. 트리톤 덩어리(chunk): 크고 느리고 단단함, 부딪히면 크게 깎임
    //  - 정거장에 닿으면 피해 후 부서짐. 1인칭 사격으로 부숨. 플레이어와는 물리로 부딪힘(밀려남)
    public enum TargetKind { Debris, Enemy, Projectile }

    // v015: 적(Enemy)·적 투사체(EnemyShot)도 이 클래스를 이어받음 → 포탑·HUD·감속장이 같은 목록(All)을 씀
    //  - Kind: 요격 = 데브리+적 / 방어 = 데브리+적 투사체 (적 본체는 안 건드림)
    //  - Threat: 정거장 쪽으로 오는 중 (데브리는 속도 방향, 적은 살아 있는 동안 늘)
    public class Debris : MonoBehaviour
    {
        public static readonly List<Debris> All = new List<Debris>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }

        public float Size { get; protected set; }
        // v077 내구도·부딪혀 주는 피해·무게의 기준 크기 (보이는·맞히는 크기 Size와 따로: 데브리를 크게 보여도 밸런스는 그대로) · 적은 Size 그대로
        public float Power => (power > 0f ? power : Size) * DamageMul;
        public float DamageMul = 1f;   // v087 무한 모드 피해 배율 (부딪혀 주는 피해 · 모든 경로가 Power를 씀)
        protected float power;
        public bool IsChunk { get; protected set; }
        public virtual TargetKind Kind => TargetKind.Debris;
        public virtual Vector3 Velocity => rb != null ? rb.linearVelocity : Vector3.zero;
        public virtual bool Threat => station != null && hp > 0f && Vector3.Dot(Velocity, station.transform.position - transform.position) > 0f;
        public virtual string Label => IsChunk ? Stages.Now.ChunkName : "데브리";
        public float MaxHp => maxHp;
        public float Hp01 => maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;
        public bool Marked => Time.time < markUntil;
        public float MarkedAt { get; private set; } = -99f;
        public float GunAt = -99f;                         // v177 모함 함포가 겨누기 시작한 때
        private float focusUntil = -1f;                    // v158 통합 표적 지시기: 요격 모듈들이 먼저 쏠 것
        public bool Focused => Time.time < focusUntil;
        public void Focus(float time) { focusUntil = Mathf.Max(focusUntil, Time.time + time); }
        public bool Alive => hp > 0f;
        public virtual bool Elite => false;

        protected float hp, maxHp;
        protected float slowWant, slowUntil, slowApplied;   // 감속장: 들어와 있는 동안만 느려짐 (나가면 원래 속도)
        protected float timedSlow, timedSlowUntil;          // 맞아서 잠깐 느려짐 (기관총 제압)
        protected float markBonus, markUntil;               // 표식: 받는 피해 +
        protected float burnDps, burnUntil, nextBurn, nextBurnFx;
        protected float impactMul = 1f, impactUntil;        // v155 균열탄: 금이 가 부딪혀 주는 피해 감소
        protected Station station;
        protected Rigidbody rb;
        protected Color burstColor;

        // 지금 걸린 감속 (감속장·제압 중 센 것, 최대 90%)
        protected float SlowNow => Mathf.Min(0.9f, Mathf.Max(Time.time < slowUntil ? slowWant : 0f, Time.time < timedSlowUntil ? timedSlow : 0f));

        // v077 visual = 보이는·맞히는 크기 배율 (size는 내구도·피해 기준)
        public static Debris Spawn(Station st, Vector3 pos, Vector3 vel, float size, bool chunk, Material mat, Color burst, float visual = 1f)
        {
            float vs = size * Mathf.Max(0.1f, visual);
            // 각진 파편 메시 (DebrisArt) + 같은 모양의 볼록 충돌체
            var go = new GameObject(chunk ? "TritonChunk" : "Debris");
            go.layer = GB.DebrisLayer;
            go.transform.SetPositionAndRotation(pos, Random.rotation);
            go.transform.localScale = new Vector3(vs * Random.Range(0.7f, 1.3f), vs * Random.Range(0.6f, 1.1f), vs * Random.Range(0.7f, 1.3f));
            Mesh mesh = DebrisArt.RandomMesh(chunk);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var mc = go.AddComponent<MeshCollider>();
            mc.convex = true;
            mc.sharedMesh = mesh;

            var d = go.AddComponent<Debris>();
            d.rb = go.AddComponent<Rigidbody>();
            d.rb.useGravity = false;
            d.rb.mass = Mathf.Max(0.2f, size * size * size * 0.4f);
            d.rb.linearDamping = 0f;
            d.rb.angularDamping = 0f;
            d.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            d.rb.linearVelocity = vel;
            d.rb.angularVelocity = Random.insideUnitSphere * 1.5f;
            d.Size = vs;
            d.power = size;
            d.IsChunk = chunk;
            d.hp = d.maxHp = (chunk ? 260f : 20f + size * 25f) * ThreatLevel.Hp * Crew.Hp;   // v193 · v198
            d.station = st;
            d.burstColor = burst;
            NetWorld.Track(d);
            return d;
        }

        // ── v182 멀티: 보내고 받기 ──
        public virtual void NetWrite(System.IO.BinaryWriter w, bool late)
        {
            NetWorld.V3(w, Velocity);
            w.Write(power); w.Write(Size); w.Write(IsChunk); w.Write(maxHp); w.Write(DamageMul);
            w.Write(burstColor.r); w.Write(burstColor.g); w.Write(burstColor.b);
        }
        public static Debris NetRock(Station st, Vector3 p, System.IO.BinaryReader r)
        {
            Vector3 v = NetWorld.V3(r);
            float pow = r.ReadSingle(), vis = r.ReadSingle();
            bool chunk = r.ReadBoolean();
            float mhp = r.ReadSingle(), dm = r.ReadSingle();
            var c = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            bool ice = chunk ? Stages.Now.IceChunk : c.b > 0.95f;
            Debris d = Spawn(st, p, v, pow, chunk, ice ? DebrisArt.Ice() : chunk ? DebrisArt.Chunk() : DebrisArt.Rock(), c, vis / Mathf.Max(0.05f, pow));
            d.maxHp = d.hp = mhp;
            d.DamageMul = dm;
            d.rb.isKinematic = true;   // 부딪힘은 방장 쪽에서만
            d.gameObject.AddComponent<GrowIn>();
            return d;
        }
        // 방장이 본 자리 (snap = 처음)
        public void NetPlace(Vector3 p, Quaternion q, Vector3 v, float hp01, bool snap)
        {
            float now = Time.time;
            if (NetFast && netAt > 0f && now - netAt > 0.01f) netVel = Vector3.Lerp(netVel, (p - netPos) / Mathf.Clamp(now - netAt, 0.03f, 0.5f), 0.6f);
            else netVel = v;
            netPos = p; netRot = q; netAt = now;
            if (hp > 0f) hp = Mathf.Max(0.01f, maxHp * hp01);
            if (snap || (p - transform.position).sqrMagnitude > 30f * 30f) { transform.position = p; if (rb != null) rb.position = p; if (NetFast) { transform.rotation = q; if (rb != null) rb.rotation = q; } }
        }
        // 받은 자리를 따라감 (묶음 사이는 빠르기로 이어 감)
        protected void NetFollow(float dt)
        {
            Vector3 want = netPos + netVel * Mathf.Min(Time.time - netAt, 0.35f), cur = rb != null ? rb.position : transform.position;
            Vector3 next = Vector3.Lerp(cur + netVel * dt, want, 1f - Mathf.Exp(-10f * dt));
            if (rb == null) { transform.position = next; return; }
            rb.MovePosition(next);
            if (!NetFast) rb.MoveRotation(rb.rotation * Quaternion.Euler(14f * dt, 22f * dt, 0f));   // 데브리는 천천히 돎
        }
        public void NetHit(float dmg, bool fp) { bool was = FpHitting; FpHitting = fp; TakeDamage(dmg); FpHitting = was; }   // 방장: 손님이 맞힘 (배율은 손님이 셈함)
        // 손님: 방장 쪽에서 없어짐
        public void NetGone(byte by, Vector3 p)
        {
            NetId = 0;
            if (hp <= 0f && this is Enemy) { Destroy(gameObject); return; }
            transform.position = p;
            if (by == 1) { hp = 0f; Die(); }
            else if (by == 0) Destroy(gameObject);
            else NetBurst(by);
        }
        protected virtual void NetBurst(byte by) { hp = 0f; BreakFx(); Destroy(gameObject); }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); if (NetId != 0) NetWorld.Gone(this); }
        // v182 멀티: 번호(방장이 붙임) · 없어진 까닭 · 누가 잡았나
        public ushort NetId;
        public byte GoneBy { get; protected set; }
        public int KilledBy { get; protected set; }
        protected bool Puppet => NetId != 0 && NetWorld.Guest;   // 방장이 움직이는 것 (나는 그리기만)
        public virtual bool NetFast => false;                    // 자주(초당 12번) 보내야 하는 것 = 적 · 유도 미사일
        protected Vector3 netPos, netVel;
        protected Quaternion netRot = Quaternion.identity;
        protected float netAt = -1f;
        // v125 적 모함 정박(무적): 목록에서 빼면 포탑·조준·HUD·보스 막대·음악이 아예 안 봄 → 교전 때 다시 넣음
        protected void Unlist() { All.Remove(this); }
        protected void Relist() { if (isActiveAndEnabled && !All.Contains(this)) All.Add(this); }

        // 감속장 안: 이번 프레임 감속 비율 (여러 장이 겹치면 가장 센 것)
        public void Slow(float amount)
        {
            NetWorld.SendEffect(this, NetWorld.Fx.Slow, amount);
            if (Time.time >= slowUntil) slowWant = 0f;
            slowWant = Mathf.Max(slowWant, Mathf.Clamp(amount, 0f, 0.9f));
            slowUntil = Time.time + 0.2f;
        }

        // 맞으면 잠깐 느려짐 (기관총 제압)
        public void SlowFor(float amount, float time)
        {
            NetWorld.SendEffect(this, NetWorld.Fx.SlowFor, amount, time);
            timedSlow = Time.time < timedSlowUntil ? Mathf.Max(timedSlow, amount) : amount;
            timedSlowUntil = Mathf.Max(timedSlowUntil, Time.time + time);
        }

        // 표식: time초 동안 받는 피해 +bonus (화면 꺾쇠가 따라다님 · GrayboxHUD.DrawFoeMarks)
        public void Mark(float bonus, float time)
        {
            NetWorld.SendEffect(this, NetWorld.Fx.Mark, bonus, time);
            if (Time.time >= markUntil) MarkedAt = Time.time;
            markBonus = Mathf.Max(Time.time < markUntil ? markBonus : 0f, bonus);
            markUntil = Time.time + time;
        }

        // 화상: 초당 dps, time초 (불꽃이 붙어 다님)
        public void Burn(float dps, float time)
        {
            NetWorld.SendEffect(this, NetWorld.Fx.Burn, dps, time);
            burnDps = Time.time < burnUntil ? Mathf.Max(burnDps, dps) : dps;
            burnUntil = Time.time + time;
        }

        // v143 화상 쌓기 (플라즈마): 맞을 때마다 +add, 최대 max
        public void BurnAdd(float add, float max, float time)
        {
            NetWorld.SendEffect(this, NetWorld.Fx.BurnAdd, add, max, time);
            burnDps = Mathf.Min(max, (Time.time < burnUntil ? burnDps : 0f) + add);
            burnUntil = Time.time + time;
        }

        public virtual void Knock(Vector3 dv) { if (NetWorld.SendEffect(this, NetWorld.Fx.Knock, dv.x, dv.y, dv.z)) return; if (rb != null && !rb.isKinematic) rb.linearVelocity += dv; }

        // v159 큰 적은 가운데가 아니라 겉면으로 셈 (사용자 12-25: 배틀크루저를 쏘는 모듈이 거의 없음 — 길이 171m인 배의 가운데까지 재서 사거리 밖이었음)
        //  Gap = 여기서 겉면까지 · AimFrom = 여기서 쏠 때 겨눌 자리 · SkinAt = 그 자리로 쏘면 맞는 겉면 · LineHit = 일직선 위에 걸리나 (along = 걸리는 거리)
        public virtual float Gap(Vector3 from) => Vector3.Distance(from, transform.position) - (Kind == TargetKind.Enemy ? Size * 0.5f : 0f);
        public virtual Vector3 AimFrom(Vector3 from) => transform.position;
        public virtual Vector3 SkinAt(Vector3 aim, Vector3 dir) => aim - dir * Size * 0.4f;
        public virtual bool LineHit(Vector3 from, Vector3 dir, float len, float pad, out float along)
        {
            Vector3 rel = transform.position - from;
            along = Vector3.Dot(rel, dir);
            float rad = Size * 0.6f + pad;
            return along > 0f && along < len && (rel - dir * along).sqrMagnitude < rad * rad;
        }
        // v217 배틀크루저처럼 가운데가 빈 큰 배를 위해 (보통 적·데브리는 예전 계산 그대로)
        //  AngleFrom = eye에서 dir로 볼 때 벗어난 각(도) · to = 겨눌 자리까지 / Brush = 선이 pad 안으로 스쳤나 · at = 닿은 겉자리 / HitAt = 그 자리에 맞음
        public virtual float AngleFrom(Vector3 eye, Vector3 dir, out Vector3 to) { to = transform.position - eye; return Vector3.Angle(dir, to); }
        public virtual bool Brush(Vector3 from, Vector3 dir, float len, float pad, out Vector3 at, out float along)
        {
            Vector3 q = transform.position;
            along = Mathf.Clamp(Vector3.Dot(q - from, dir), 0f, len);
            at = from + dir * along;
            float rr = pad + Size * 0.5f;
            if ((at - q).sqrMagnitude > rr * rr) return false;
            at = q + Vector3.ClampMagnitude(at - q, Size * 0.5f);
            return true;
        }
        public virtual bool HitAt(float dmg, Vector3 at) => Hit(dmg);
        public virtual bool Hollow => false;   // 가운데가 빈 큰 배 (배틀크루저) = 가운데가 아니라 남아 있는 겉면으로 셈

        // 연막 안: time초 동안 부딪혀 주는 피해 ×(1-reduce)
        public bool Softened => Time.time < impactUntil;   // v155 금이 감 (균열탄)
        // v158 붕괴탄: 금 간 것이 부서지면 파편이 둘레를 때림 (피해 · 반경)
        private float burstDmg, burstR;
        private TechNode burstBy;
        public void ArmBurst(float dmg, float r, TechNode by) { burstDmg = dmg; burstR = r; burstBy = by; }

        public void SoftenImpact(float reduce, float time)
        {
            NetWorld.SendEffect(this, NetWorld.Fx.Soften, reduce, time);
            impactMul = Mathf.Clamp01(1f - reduce);
            impactUntil = Time.time + time;
        }

        protected virtual void Update()
        {
            if (Time.time >= burnUntil || hp <= 0f) return;
            if (Time.time >= nextBurnFx)
            {
                nextBurnFx = Time.time + 0.12f;
                InterceptorFx.Burning(transform, Size);   // v154 산소 없이 하얗게 타는 불티 (예전 2D 도트 불꽃)
            }
            if (Time.time < nextBurn) return;
            nextBurn = Time.time + 0.25f;
            if (Hit(burnDps * 0.25f) && station != null) station.AddModuleKill();
        }

        protected virtual void FixedUpdate()
        {
            if (Puppet) { NetFollow(Time.fixedDeltaTime); return; }   // v182
            if (station == null || (transform.position - station.transform.position).sqrMagnitude > 220f * 220f) { Destroy(gameObject); return; }
            float want = SlowNow;
            if (!Mathf.Approximately(want, slowApplied) && rb != null)
            {
                rb.linearVelocity *= (1f - want) / (1f - slowApplied);   // 방향은 그대로, 빠르기만 바꿈
                slowApplied = want;
            }
        }

        protected virtual void OnCollisionEnter(Collision c)
        {
            if (Puppet) return;   // v182 방장이 정함
            if (c.collider.GetComponentInParent<WreckBurn>() != null) return;   // v028 큰 잔해와는 튕기기만 (피해는 잔해 쪽이 줌)
            StationSection sec = c.collider.GetComponentInParent<StationSection>();
            if (sec == null)
            {
                // 모듈 자리의 연결관: 그 자리 모듈(비었으면 코어)이 깎임
                ModuleSlot slot = c.collider.GetComponentInParent<ModuleSlot>();
                if (slot == null) return;
                sec = slot.Module != null ? slot.Module : slot.Station.Core;
            }
            float soft = (Time.time < impactUntil ? impactMul : 1f) * (sec != null && sec.Station != null ? sec.Station.CollisionMul : 1f);   // v042 잉여 추력 보너스
            if (sec != null) sec.Damage((IsChunk ? ModuleDefs.ChunkImpact : 12f) * Power * soft, c.contactCount > 0 ? c.GetContact(0).point : transform.position, c.relativeVelocity.sqrMagnitude > 0.01f ? -c.relativeVelocity : Vector3.zero, Mathf.Clamp(Size, 0.7f, 2.5f));   // 맞은 모듈만 깎임
            BreakFx();
            GoneBy = 2;
            Destroy(gameObject);
        }

        // v157 부서지는 모습: 돌·얼음 = 각진 조각 + 먼지 (제 속도를 조금 이어받음) · 적 탄 = 그 색 불꽃
        public Color DustColor => Color.Lerp(burstColor, new Color(0.62f, 0.62f, 0.65f), 0.25f);
        private void BreakFx()
        {
            if (Kind == TargetKind.Debris) DotFx.Rock(transform.position, Size, DustColor, Velocity);
            else DotFx.Burst(transform.position, Size, burstColor);
        }

        // 부서지면 true
        public virtual bool Hit(float dmg) => TakeDamage(dmg);

        // 포탑이 맞힘: 쏜 곳(정면 장갑 판정)·노드(상성). 데브리는 그냥 피해
        public virtual bool HitFrom(float dmg, Vector3 from, TechNode n) => Hit(dmg);

        // 1인칭이 맞힘: 맞은 콜라이더(약점·부위)·무기. 데브리는 덩어리 배율만
        public virtual bool HitFp(float dmg, Collider col, Vector3 from, WeaponDef w) => Hit(dmg * (IsChunk ? w.ChunkMul : 1f));

        // v042 1인칭 무기가 맞히는 중 (표식 보너스가 포탑 +30% / 1인칭 +20%로 다름) — TetherPlayer가 켬
        public static bool FpHitting;
        public const float FpMarkBonus = 0.2f;

        protected virtual float Soak(float dmg) => dmg;   // v161 보스: 페이즈 경계에서 피해를 막음
        protected bool TakeDamage(float dmg)
        {
            if (hp <= 0f || NetWorld.Muted) return false;   // v184 남이 쏘는 그림
            if (Puppet) { if (NetWorld.Mine) NetWorld.SendHit(this, dmg, FpHitting); return false; }   // v182 손님: 맞혔다고만 알림
            if (Time.time < markUntil) dmg *= 1f + (FpHitting ? Mathf.Min(markBonus, FpMarkBonus) : markBonus);
            dmg = Soak(dmg);
            hp -= dmg;
            if (hp > 0f) return false;
            Die();
            return true;
        }

        public static float He3Small => Tuning.DebrisHe3Small;   // v108 CSV tuning
        public static float He3Chunk => Tuning.DebrisHe3Chunk;   // v066 부순 데브리 He-3 (바로 지갑으로, 부딪혀 사라진 건 없음)
        public void Toughen(float mul) { if (mul > 1f) { hp *= mul; maxHp *= mul; } }   // v069 무한 모드 내구도 배율

        protected virtual void Die()
        {
            GoneBy = 1; KilledBy = NetWorld.Killer;
            if (Kind == TargetKind.Debris && station != null && !station.Dead) station.EarnHe3(IsChunk ? He3Chunk : He3Small);   // v079 채굴량에 셈
            if (IsChunk) DebrisSpawner.ChunkBroken();   // v178
            BreakFx();
            if (burstDmg > 0f) CollapseFx.Spawn(transform.position, burstR, burstDmg, burstBy, station);
            Sfx.At("debris.break", transform.position, Mathf.Clamp(Size * 0.6f, 0.5f, 1.5f), IsChunk ? 0.75f : 1f);   // v052
            Destroy(gameObject);
        }
    }
}
