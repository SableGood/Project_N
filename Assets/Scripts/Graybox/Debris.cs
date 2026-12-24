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
        public virtual string Label => IsChunk ? "트리톤 덩어리" : "데브리";
        public float Hp01 => maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;
        public bool Marked => Time.time < markUntil;
        public bool Alive => hp > 0f;
        public virtual bool Elite => false;

        protected float hp, maxHp;
        protected float slowWant, slowUntil, slowApplied;   // 감속장: 들어와 있는 동안만 느려짐 (나가면 원래 속도)
        protected float timedSlow, timedSlowUntil;          // 맞아서 잠깐 느려짐 (기관총 제압)
        protected float markBonus, markUntil;               // 표식: 받는 피해 +
        protected float burnDps, burnUntil, nextBurn, nextBurnFx;
        protected float impactMul = 1f, impactUntil;        // 연막 안: 부딪혀 주는 피해 감소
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
            d.hp = d.maxHp = chunk ? 260f : 20f + size * 25f;
            d.station = st;
            d.burstColor = burst;
            return d;
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
        // v125 적 모함 정박(무적): 목록에서 빼면 포탑·조준·HUD·보스 막대·음악이 아예 안 봄 → 교전 때 다시 넣음
        protected void Unlist() { All.Remove(this); }
        protected void Relist() { if (isActiveAndEnabled && !All.Contains(this)) All.Add(this); }

        // 감속장 안: 이번 프레임 감속 비율 (여러 장이 겹치면 가장 센 것)
        public void Slow(float amount)
        {
            if (Time.time >= slowUntil) slowWant = 0f;
            slowWant = Mathf.Max(slowWant, Mathf.Clamp(amount, 0f, 0.9f));
            slowUntil = Time.time + 0.2f;
        }

        // 맞으면 잠깐 느려짐 (기관총 제압)
        public void SlowFor(float amount, float time)
        {
            timedSlow = Time.time < timedSlowUntil ? Mathf.Max(timedSlow, amount) : amount;
            timedSlowUntil = Mathf.Max(timedSlowUntil, Time.time + time);
        }

        // 표식: time초 동안 받는 피해 +bonus (조준 표시가 따라다님)
        public void Mark(float bonus, float time)
        {
            if (Time.time >= markUntil) PixelFx.Play(PixelFx.Reticle, transform.position, Vector3.zero, Mathf.Max(0.03f, Size * 0.03f), transform, 1f, 0.9f, new Color(1f, 0.55f, 0.5f), default, time);
            markBonus = Mathf.Max(Time.time < markUntil ? markBonus : 0f, bonus);
            markUntil = Time.time + time;
        }

        // 화상: 초당 dps, time초 (불꽃이 붙어 다님)
        public void Burn(float dps, float time)
        {
            burnDps = Time.time < burnUntil ? Mathf.Max(burnDps, dps) : dps;
            burnUntil = Time.time + time;
        }

        public virtual void Knock(Vector3 dv) { if (rb != null && !rb.isKinematic) rb.linearVelocity += dv; }

        // 연막 안: time초 동안 부딪혀 주는 피해 ×(1-reduce)
        public void SoftenImpact(float reduce, float time)
        {
            impactMul = Mathf.Clamp01(1f - reduce);
            impactUntil = Time.time + time;
        }

        protected virtual void Update()
        {
            if (Time.time >= burnUntil || hp <= 0f) return;
            if (Time.time >= nextBurnFx)
            {
                nextBurnFx = Time.time + 0.3f;
                PixelFx.Play(PixelFx.Flame, transform.position + Random.insideUnitSphere * Size * 0.3f, Vector3.up, Mathf.Max(0.04f, Size * 0.05f), transform, 1f, 0.9f);
            }
            if (Time.time < nextBurn) return;
            nextBurn = Time.time + 0.25f;
            if (Hit(burnDps * 0.25f) && station != null) station.AddModuleKill();
        }

        protected virtual void FixedUpdate()
        {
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
            GrayboxFx.Burst(transform.position, Size, burstColor);
            Destroy(gameObject);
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

        protected bool TakeDamage(float dmg)
        {
            if (hp <= 0f) return false;
            if (Time.time < markUntil) dmg *= 1f + (FpHitting ? Mathf.Min(markBonus, FpMarkBonus) : markBonus);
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
            if (Kind == TargetKind.Debris && station != null && !station.Dead) station.EarnHe3(IsChunk ? He3Chunk : He3Small);   // v079 채굴량에 셈
            GrayboxFx.Burst(transform.position, Size, burstColor);
            Sfx.At("debris.break", transform.position, Mathf.Clamp(Size * 0.6f, 0.5f, 1.5f), IsChunk ? 0.75f : 1f);   // v052
            Destroy(gameObject);
        }
    }
}
