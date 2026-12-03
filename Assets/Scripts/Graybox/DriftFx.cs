using UnityEngine;

namespace ProjectN
{
    // v039 1인칭 재장전: 빼낸 빈 탄창·에너지 셀이 무중력으로 돌며 떠나감 (모양은 그 부품 그대로 복사, 끝에 작아지며 사라짐)
    public class DriftFx : MonoBehaviour
    {
        private Vector3 vel, spin, scale0;
        private float age, life;

        public static void Spawn(Transform src, Vector3 vel, Vector3 spinDeg, float life)
        {
            var mf = src != null ? src.GetComponent<MeshFilter>() : null;
            var sr = src != null ? src.GetComponent<MeshRenderer>() : null;
            if (mf == null || sr == null || mf.sharedMesh == null) return;
            var go = new GameObject("Drift_" + src.name);
            go.transform.SetPositionAndRotation(src.position, src.rotation);
            go.transform.localScale = src.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = sr.sharedMaterials;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var d = go.AddComponent<DriftFx>();
            d.vel = vel; d.spin = spinDeg; d.life = Mathf.Max(0.5f, life); d.scale0 = go.transform.localScale;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            transform.position += vel * dt;
            transform.rotation = Quaternion.Euler(spin * dt) * transform.rotation;
            float fade = Mathf.Clamp01((life - age) / 0.5f);
            transform.localScale = scale0 * fade;
            if (age >= life) Destroy(gameObject);
        }
    }
}
