using UnityEngine;

namespace ProjectN
{
    // 데브리는 위쪽 반구(해왕성 반대편·수평)에서만 옴 — 궤도 데브리·트리톤 잔해가 행성 표면에서 올 리 없으니 아래는 안전 지대
    // 시간이 갈수록 자주, 가끔 한 방향에서 몰려오는 '데브리 폭풍'(5초 전 경고)
    public class DebrisSpawner : MonoBehaviour
    {
        public Station station;
        public float spawnRadius = 95f;
        public const float StormWarn = 5f;

        public float StormAt { get; private set; }
        public Vector3 StormDir { get; private set; }
        public bool StormWarning => Time.time >= StormAt - StormWarn && Time.time < StormAt;
        public float Elapsed => Time.time - t0;

        private float t0, next;
        private Material[] rock;
        private Material ice, chunkMat;

        void Start()
        {
            t0 = Time.time;
            next = Time.time + 3f;
            ScheduleStorm(35f);
            rock = new[]
            {
                GB.Lit(new Color(0.45f, 0.44f, 0.46f)),
                GB.Lit(new Color(0.35f, 0.33f, 0.32f)),
                GB.Lit(new Color(0.55f, 0.52f, 0.50f)),
            };
            ice = GB.Lit(new Color(0.82f, 0.86f, 0.92f), 0.6f);       // 질소 얼음
            chunkMat = GB.Lit(new Color(0.78f, 0.66f, 0.66f));        // 트리톤 지각 (분홍빛 회색)
        }

        private void ScheduleStorm(float delay)
        {
            StormAt = Time.time + delay;
            StormDir = SkyDir(Random.onUnitSphere);
        }

        void Update()
        {
            if (station == null || station.Dead) return;
            float k = Mathf.Clamp01(Elapsed / 180f);
            if (Time.time >= next)
            {
                next = Time.time + Mathf.Lerp(2.6f, 0.9f, k) * Random.Range(0.7f, 1.3f);
                Spawn(SkyDir(Random.onUnitSphere), Random.value < Mathf.Lerp(0.02f, 0.08f, k), 0f);
            }
            if (Time.time >= StormAt)
            {
                int n = 6 + Mathf.RoundToInt(k * 6f);
                for (int i = 0; i < n; i++) Spawn(SkyDir((StormDir + Random.insideUnitSphere * 0.3f).normalized), false, Random.Range(0f, 15f));
                ScheduleStorm(Random.Range(35f, 50f));
            }
        }

        // 아래(해왕성 쪽)를 향하면 위로 뒤집음 (정거장 기준 위쪽 반구)
        private static Vector3 SkyDir(Vector3 d)
        {
            d.y = Mathf.Abs(d.y);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
        }

        private void Spawn(Vector3 dir, bool chunk, float extraDist)
        {
            Vector3 pos = station.transform.position + dir * (spawnRadius + extraDist);
            Vector3 target = station.RandomTarget();
            float speed = chunk ? Random.Range(3.5f, 5f) : Random.Range(6f, 11f);
            float size = chunk ? Random.Range(3f, 4f) : Random.Range(0.6f, 2.2f);
            bool isIce = !chunk && Random.value < 0.35f;
            Material m = chunk ? chunkMat : isIce ? ice : rock[Random.Range(0, rock.Length)];
            Color burst = chunk ? new Color(0.85f, 0.75f, 0.75f) : isIce ? new Color(0.85f, 0.92f, 1f) : new Color(0.6f, 0.6f, 0.62f);
            Debris.Spawn(station, pos, (target - pos).normalized * speed, size, chunk, m, burst);
        }
    }
}
