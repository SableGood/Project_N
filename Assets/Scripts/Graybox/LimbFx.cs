using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v084 파괴된 적의 부위(머리·팔·다리)가 떨어져 나가 돌며 날아감 (EN01 교란 드론 · EN02 외벽 침투병)
    //  - 부위를 적에서 떼어 세상에 둠 · 콜라이더·약점은 지움 (맞지 않는 장식) · 떨어진 자리에 불꽃
    //  - 무중력: 처음 속도 그대로 (적 속도 + 몸 가운데에서 바깥으로) · 천천히 돎 · Life초 뒤 작아지며 사라짐
    public class LimbFx : MonoBehaviour
    {
        public const float Speed0 = 3f, Speed1 = 7f, Spin0 = 120f, Spin1 = 420f, Life0 = 3.5f, Life1 = 5.5f, Shrink = 0.7f;
        private Vector3 vel, spin, scale0;
        private float life, age;

        public static void Detach(List<Transform> limbs, Vector3 center, Vector3 baseVel, float size)
        {
            if (limbs == null) return;
            float k = Mathf.Clamp(size, 0.6f, 2f);
            foreach (Transform t in limbs)
            {
                if (t == null) continue;
                t.SetParent(null, true);
                foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (Weakpoint w in t.GetComponentsInChildren<Weakpoint>(true)) Destroy(w);
                Bounds b = new Bounds(t.position, Vector3.zero);
                bool any = false;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                Vector3 o = b.center - center;
                o = o.sqrMagnitude > 1e-4f ? o.normalized : Random.onUnitSphere;
                var fx = t.gameObject.AddComponent<LimbFx>();
                fx.vel = baseVel + (o + Random.insideUnitSphere * 0.35f).normalized * Random.Range(Speed0, Speed1) * k;
                fx.spin = Random.onUnitSphere * Random.Range(Spin0, Spin1);
                fx.life = Random.Range(Life0, Life1);
                fx.scale0 = t.localScale;
                GrayboxFx.Burst(b.center, 0.35f * k, new Color(1f, 0.62f, 0.22f));   // 뜯겨 나간 자리 불꽃
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age >= life) { Destroy(gameObject); return; }
            transform.position += vel * dt;
            transform.Rotate(spin * dt, Space.World);
            float s = Mathf.Clamp01((life - age) / Shrink);
            transform.localScale = scale0 * s;
        }
    }
}
