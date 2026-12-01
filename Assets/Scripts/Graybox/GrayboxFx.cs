using UnityEngine;

namespace ProjectN
{
    // 그레이박스용 아주 단순한 이펙트: 파편 튀기기, 잠깐 보이는 선(탄도·빗나간 테더)
    public class GrayboxFx : MonoBehaviour
    {
        private Vector3 vel;
        private float life, maxLife;
        private Vector3 baseScale;
        private bool isLine;

        public static void Burst(Vector3 pos, float size, Color c)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(4 + size * 3f), 4, 14);
            Material m = GB.Unlit(c);
            for (int i = 0; i < n; i++)
            {
                float s = Random.Range(0.15f, 0.35f) * Mathf.Max(1f, size * 0.6f);
                GameObject go = GB.Prim(PrimitiveType.Cube, "Frag", null, pos + Random.insideUnitSphere * size * 0.4f, Vector3.one * s, m, Random.rotation.eulerAngles, false);
                var f = go.AddComponent<GrayboxFx>();
                f.vel = Random.onUnitSphere * Random.Range(3f, 9f);
                f.maxLife = f.life = Random.Range(0.5f, 1.1f);
                f.baseScale = go.transform.localScale;
            }
        }

        public static void Line(Vector3 a, Vector3 b, Color c, float width, float duration)
        {
            var go = new GameObject("FxLine");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.startWidth = lr.endWidth = width;
            lr.sharedMaterial = GB.Unlit(c);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var f = go.AddComponent<GrayboxFx>();
            f.maxLife = f.life = duration;
            f.isLine = true;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (isLine) return;
            transform.position += vel * Time.deltaTime;
            transform.localScale = baseScale * (life / maxLife);
        }
    }
}
