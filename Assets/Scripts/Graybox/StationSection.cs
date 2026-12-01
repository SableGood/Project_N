using UnityEngine;

namespace ProjectN
{
    public enum SectionState { Intact, Wrecked, Lost }

    // 정거장 구획 (코어·모듈 하나씩). 데브리에 맞으면 이 구획만 깎임
    //  - 1번 파괴: 잔해 상태 (그을린 색, 찌그러짐, 불꽃). 체력 절반으로 버팀. 수리해서 가득 채우면 원래대로
    //  - 잔해 상태에서 또 파괴: 떨어져 나가 우주로 흘러감 (되돌릴 수 없음)
    //  - 코어는 잔해 단계 없이 0이 되면 정거장 끝
    public class StationSection : MonoBehaviour
    {
        public string DisplayName { get; private set; }
        public float MaxHp { get; private set; }
        public bool IsCore { get; private set; }
        public float Hp { get; private set; }
        public SectionState State { get; private set; } = SectionState.Intact;
        public float LastHitTime { get; private set; } = -99f;
        public bool Damaged => State == SectionState.Wrecked || Hp < MaxHp - 0.5f;

        private Station station;
        private Renderer[] renderers;
        private Material[] originalMats;
        private Transform[] parts;
        private Vector3[] origPos;
        private Quaternion[] origRot;
        private Collider[] colliders, targets;
        private float nextSpark;
        private static Material wreckMat;

        public void Init(Station s, string displayName, float hp, bool core)
        {
            station = s;
            DisplayName = displayName;
            MaxHp = Hp = hp;
            IsCore = core;
            renderers = GetComponentsInChildren<Renderer>();
            originalMats = new Material[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) originalMats[i] = renderers[i].sharedMaterial;
            parts = new Transform[transform.childCount];
            origPos = new Vector3[parts.Length];
            origRot = new Quaternion[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = transform.GetChild(i);
                origPos[i] = parts[i].localPosition;
                origRot[i] = parts[i].localRotation;
            }
            colliders = GetComponentsInChildren<Collider>();
            // 데브리가 노리는 곳: 정거장 가까운 부분만 (아래로 긴 채집관 제외)
            targets = System.Array.FindAll(colliders, c => (c.bounds.center - s.transform.position).sqrMagnitude < 25f * 25f);
            if (wreckMat == null) wreckMat = GB.Lit(new Color(0.16f, 0.13f, 0.12f), 0.05f);
        }

        public Vector3 Center
        {
            get
            {
                if (targets == null || targets.Length == 0) return transform.position;
                Bounds b = targets[0].bounds;
                for (int i = 1; i < targets.Length; i++) b.Encapsulate(targets[i].bounds);
                return b.center;
            }
        }

        public Vector3 RandomPoint()
        {
            if (targets == null || targets.Length == 0) return transform.position;
            Bounds b = targets[Random.Range(0, targets.Length)].bounds;
            return b.center + Vector3.Scale(b.extents, Random.insideUnitSphere) * 0.8f;
        }

        public void Damage(float d)
        {
            if (State == SectionState.Lost || station.Dead) return;
            Hp -= d;
            LastHitTime = Time.time;
            if (Hp > 0f) return;

            if (IsCore)
            {
                Hp = 0f;
                GrayboxFx.Burst(Center, 6f, new Color(0.4f, 0.95f, 1f));
                station.Notify(this);
                return;
            }
            if (State == SectionState.Intact)
            {
                State = SectionState.Wrecked;
                Hp = MaxHp * 0.5f;
                Wreck();
            }
            else
            {
                State = SectionState.Lost;
                Hp = 0f;
                Detach();
            }
            station.Notify(this);
        }

        // 수리할 게 있으면 true
        public bool Repair(float amount)
        {
            if (State == SectionState.Lost || station.Dead) return false;
            if (State == SectionState.Intact && Hp >= MaxHp) return false;
            Hp = Mathf.Min(MaxHp, Hp + amount);
            if (State == SectionState.Wrecked && Hp >= MaxHp)
            {
                State = SectionState.Intact;
                Restore();
                station.Notify(this);
            }
            return true;
        }

        private void Wreck()
        {
            GrayboxFx.Burst(Center, 4f, new Color(1f, 0.55f, 0.2f));
            foreach (Renderer r in renderers) if (r != null) r.sharedMaterial = wreckMat;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].localPosition = origPos[i] + Random.insideUnitSphere * 0.4f;
                parts[i].localRotation = origRot[i] * Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(-12f, 12f), Random.Range(-12f, 12f));
            }
        }

        private void Restore()
        {
            GrayboxFx.Burst(Center, 2f, new Color(0.4f, 1f, 0.55f));
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].sharedMaterial = originalMats[i];
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].localPosition = origPos[i];
                parts[i].localRotation = origRot[i];
            }
        }

        private void Detach()
        {
            Vector3 c = Center;
            GrayboxFx.Burst(c, 6f, new Color(1f, 0.45f, 0.15f));
            foreach (Collider col in colliders) if (col != null) col.enabled = false;
            transform.SetParent(null, true);
            var drift = gameObject.AddComponent<SectionDrift>();
            Vector3 outward = c - station.transform.position;
            drift.velocity = (outward.sqrMagnitude > 0.01f ? outward.normalized : Random.onUnitSphere) * Random.Range(2f, 4f) + Random.insideUnitSphere;
            drift.spin = Random.insideUnitSphere * 25f;
        }

        void Update()
        {
            if (State != SectionState.Wrecked || Time.time < nextSpark) return;
            nextSpark = Time.time + Random.Range(0.15f, 0.5f);
            Vector3 p = RandomPoint();
            GrayboxFx.Line(p, p + Random.onUnitSphere * 0.8f, new Color(1f, 0.7f, 0.25f), 0.06f, 0.08f);   // 잔해 불꽃
        }
    }

    // 떨어져 나간 구획: 천천히 돌며 멀어지다 사라짐
    public class SectionDrift : MonoBehaviour
    {
        public Vector3 velocity, spin;
        private float life = 40f;

        void Update()
        {
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(spin * Time.deltaTime, Space.World);
            life -= Time.deltaTime;
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
