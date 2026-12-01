using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 정거장으로 날아오는 데브리 (튜토리얼 1 '스윙바이' 상정)
    //  - 일반 파편: 작고 빠름. 트리톤 덩어리(chunk): 크고 느리고 단단함, 부딪히면 크게 깎임
    //  - 정거장에 닿으면 피해 후 부서짐. 1인칭 사격으로 부숨. 플레이어와는 물리로 부딪힘(밀려남)
    public class Debris : MonoBehaviour
    {
        public static readonly List<Debris> All = new List<Debris>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }

        public float Size { get; private set; }
        public bool IsChunk { get; private set; }
        public Vector3 Velocity => rb != null ? rb.linearVelocity : Vector3.zero;

        private float hp;
        private Station station;
        private Rigidbody rb;
        private Color burstColor;

        public static Debris Spawn(Station st, Vector3 pos, Vector3 vel, float size, bool chunk, Material mat, Color burst)
        {
            PrimitiveType shape = chunk || Random.value < 0.5f ? PrimitiveType.Sphere : PrimitiveType.Cube;
            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = chunk ? "TritonChunk" : "Debris";
            go.layer = GB.DebrisLayer;
            go.transform.SetPositionAndRotation(pos, Random.rotation);
            go.transform.localScale = new Vector3(size * Random.Range(0.7f, 1.3f), size * Random.Range(0.6f, 1.1f), size * Random.Range(0.7f, 1.3f));
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var d = go.AddComponent<Debris>();
            d.rb = go.AddComponent<Rigidbody>();
            d.rb.useGravity = false;
            d.rb.mass = Mathf.Max(0.2f, size * size * size * 0.4f);
            d.rb.linearDamping = 0f;
            d.rb.angularDamping = 0f;
            d.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            d.rb.linearVelocity = vel;
            d.rb.angularVelocity = Random.insideUnitSphere * 1.5f;
            d.Size = size;
            d.IsChunk = chunk;
            d.hp = chunk ? 260f : 20f + size * 25f;
            d.station = st;
            d.burstColor = burst;
            return d;
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void FixedUpdate()
        {
            if (station == null || (transform.position - station.transform.position).sqrMagnitude > 220f * 220f) Destroy(gameObject);
        }

        void OnCollisionEnter(Collision c)
        {
            StationSection sec = c.collider.GetComponentInParent<StationSection>();
            if (sec == null) return;
            sec.Damage((IsChunk ? 90f : 12f) * Size);   // 맞은 구획만 깎임
            GrayboxFx.Burst(transform.position, Size, burstColor);
            Destroy(gameObject);
        }

        // 부서지면 true
        public bool Hit(float dmg)
        {
            if (hp <= 0f) return false;
            hp -= dmg;
            if (hp > 0f) return false;
            GrayboxFx.Burst(transform.position, Size, burstColor);
            Destroy(gameObject);
            return true;
        }
    }
}
