using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v087 메인 메뉴 배경 이벤트 (메인 메뉴 화면일 때만 · 실제 시간) ──
    //  - 모함 EXODUS가 이따금 멀리 지나감 (추진기 켜고 천천히) · 적 배틀크루저가 더 멀리 지나감 · 적 요격기 둘이 빠르게 스쳐 감
    //  - 별똥별 (하늘 위쪽을 가르는 빛줄기) · 우주복 입은 사람이 화면 가까이 천천히 떠 지나감 (오른쪽 반만 · 왼쪽은 메뉴)
    //  - 경로는 메뉴 카메라 화면 기준(오른쪽 x · 위 y · 앞 z)으로 정함 → 구도가 바뀌어도 화면 안을 지나감
    //  - 큰 것은 한 번에 하나만 · 끝나면 지움
    public class MenuAmbience : MonoBehaviour
    {
        // 다음 이벤트까지 (초): 처음 · 최소 · 최대
        public const float ShipFirst = 10f, ShipMin = 55f, ShipMax = 85f;
        public const float CruiserFirst = 34f, CruiserMin = 75f, CruiserMax = 115f;
        public const float FighterFirst = 20f, FighterMin = 30f, FighterMax = 50f;
        public const float MeteorFirst = 4f, MeteorMin = 5f, MeteorMax = 11f;
        public const float SuitFirst = 26f, SuitMin = 60f, SuitMax = 95f;
        // v092 너무 잘 보였음 → 더 멀리 (m): 모함 650~900 → 1900~2600 · 배틀크루저 1300~1700 → 3000~3800 · 우주복 7~10 → 30~45
        public const float ShipZ0 = 1900f, ShipZ1 = 2600f, CruiserZ0 = 3000f, CruiserZ1 = 3800f, SuitZ0 = 30f, SuitZ1 = 45f;

        private Camera cam;
        private float tShip, tCruiser, tFighter, tMeteor, tSuit;
        private readonly List<Mover> movers = new List<Mover>();
        private bool big;   // 모함·크루저가 지나가는 중

        private class Mover
        {
            public GameObject Go;
            public Vector3 From, To;
            public float T, Len;
            public Vector3 Spin;
            public bool Big;
            public LineRenderer Trail;
            public System.Action<Mover, float> Tick;
        }

        public void Init(Camera c)
        {
            cam = c;
            float now = Time.unscaledTime;
            tShip = now + ShipFirst; tCruiser = now + CruiserFirst; tFighter = now + FighterFirst; tMeteor = now + MeteorFirst; tSuit = now + SuitFirst;
        }

        void OnDisable() { Clear(); }
        void OnDestroy() { Clear(); }

        public void Clear()
        {
            foreach (Mover m in movers) if (m.Go != null) Destroy(m.Go);
            movers.Clear();
            big = false;
        }

        // 카메라 화면 기준 자리 (x · y = 화면 가운데에서 오른쪽 · 위 쪽으로 기울기 (tan) · z = 거리 m)
        private Vector3 View(float x, float y, float z)
        {
            Transform t = cam.transform;
            return t.position + (t.forward + t.right * x + t.up * y).normalized * z;
        }

        void Update()
        {
            if (cam == null) return;
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (now >= tShip && !big) { tShip = now + Random.Range(ShipMin, ShipMax); ShipPass(); }
            else if (now >= tShip) tShip = now + 8f;
            if (now >= tCruiser && !big) { tCruiser = now + Random.Range(CruiserMin, CruiserMax); CruiserPass(); }
            else if (now >= tCruiser) tCruiser = now + 12f;
            if (now >= tFighter) { tFighter = now + Random.Range(FighterMin, FighterMax); FighterPass(); }
            if (now >= tMeteor) { tMeteor = now + Random.Range(MeteorMin, MeteorMax); Meteor(); }
            if (now >= tSuit) { tSuit = now + Random.Range(SuitMin, SuitMax); SuitDrift(); }
            for (int i = movers.Count - 1; i >= 0; i--)
            {
                Mover m = movers[i];
                if (m.Go == null) { movers.RemoveAt(i); continue; }
                m.T += dt;
                float k = Mathf.Clamp01(m.T / m.Len);
                m.Go.transform.position = Vector3.Lerp(m.From, m.To, k);
                if (m.Spin != Vector3.zero) m.Go.transform.Rotate(m.Spin * dt, Space.Self);
                m.Tick?.Invoke(m, k);
                if (k >= 1f)
                {
                    if (m.Big) big = false;
                    Destroy(m.Go);
                    movers.RemoveAt(i);
                }
            }
        }

        private Mover Add(GameObject go, Vector3 from, Vector3 to, float len, bool isBig)
        {
            var m = new Mover { Go = go, From = from, To = to, Len = len, Big = isBig };
            go.transform.position = from;
            Vector3 d = to - from;
            if (d.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            movers.Add(m);
            if (isBig) big = true;
            return m;
        }

        // 모함: 화면 위쪽 멀리 (정거장 너머) 가로질러 천천히 (오른쪽 → 왼쪽 또는 반대)
        private void ShipPass()
        {
            bool ltr = Random.value < 0.5f;
            float z = Random.Range(ShipZ0, ShipZ1), y = Random.Range(0.08f, 0.2f);
            Vector3 a = View(ltr ? -1.1f : 1.4f, y, z), b = View(ltr ? 1.4f : -1.1f, y - 0.04f, z * 0.92f);
            Vector3 d = (b - a).normalized;
            Mothership ms = Mothership.Spawn(a, Quaternion.LookRotation(d, Vector3.up));
            if (ms == null) return;
            ms.SetThrust(0.65f);
            ms.Lights(Mothership.Room.Outside);
            Add(ms.gameObject, a, b, 32f, true);
        }

        // 적 배틀크루저: 더 멀리 · 더 천천히 (2배 크기)
        private void CruiserPass()
        {
            var go = new GameObject("MenuCruiser");
            if (ShipModel.Build("EN06", go.transform) == null) { Destroy(go); return; }
            go.transform.localScale = Vector3.one * 2f;
            bool ltr = Random.value < 0.5f;
            float z = Random.Range(CruiserZ0, CruiserZ1), y = Random.Range(0.18f, 0.28f);
            Add(go, View(ltr ? -1.2f : 1.5f, y, z), View(ltr ? 1.5f : -1.2f, y + 0.03f, z), 40f, true);
        }

        // 적 요격기 둘: 가까이 빠르게 스쳐 감 (EN03 · 살짝 엇갈려)
        private void FighterPass()
        {
            bool ltr = Random.value < 0.5f;
            float z = Random.Range(220f, 320f), y = Random.Range(0.05f, 0.25f);
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("MenuFighter" + i);
                if (ShipModel.Build("EN03", go.transform) == null) { Destroy(go); return; }
                float off = i * 0.06f, lag = i * 0.35f;
                Vector3 a = View(ltr ? -1.3f : 1.6f, y + off, z + i * 25f), b = View(ltr ? 1.6f : -1.3f, y + off - 0.08f, z + i * 25f);
                Mover m = Add(go, a, b, 6.5f, false);
                m.T = -lag;   // 둘째는 조금 늦게
            }
        }

        // 별똥별: 빛나는 머리 + 꼬리 (하늘 위쪽, 아주 멀리 · 1초 남짓)
        private void Meteor()
        {
            float z = 2600f;
            float x0 = Random.Range(-0.2f, 1.1f), y0 = Random.Range(0.35f, 0.55f);
            float dx = Random.Range(0.25f, 0.45f) * (Random.value < 0.5f ? -1f : 1f), dy = -Random.Range(0.12f, 0.25f);
            var go = GB.Prim(PrimitiveType.Sphere, "MenuMeteor", null, Vector3.zero, Vector3.one * 9f, GB.Additive(Texture2D.whiteTexture, new Color(0.9f, 0.95f, 1f)), default, false);
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lr = new GameObject("Trail").AddComponent<LineRenderer>();   // 렌더러는 오브젝트마다 하나 → 꼬리는 자식에
            lr.transform.SetParent(go.transform, false);
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.widthMultiplier = 5f;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            lr.sharedMaterial = GB.Additive(Texture2D.whiteTexture, new Color(0.55f, 0.7f, 1f));
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Vector3 a = View(x0, y0, z), b = View(x0 + dx, y0 + dy, z);
            Mover m = Add(go, a, b, Random.Range(0.9f, 1.4f), false);
            m.Trail = lr;
            m.Tick = (mv, k) =>
            {
                Vector3 p = mv.Go.transform.position, back = (mv.From - mv.To).normalized;
                float tail = Mathf.Min(1f, k * 3f) * Vector3.Distance(mv.From, mv.To) * 0.45f;
                mv.Trail.SetPosition(0, p);
                mv.Trail.SetPosition(1, p + back * tail);
                float f = Mathf.Sin(k * Mathf.PI);   // 켜졌다 꺼짐
                mv.Go.transform.localScale = Vector3.one * 9f * f;
                mv.Trail.widthMultiplier = 5f * f;
            };
        }

        // 우주복: 화면 오른쪽 (v092 30~45m · 예전 7~10m) 천천히 떠 지나가며 돎 · 등 추진기를 가끔 뿜음
        private void SuitDrift()
        {
            var go = new GameObject("MenuSuitDrift");
            if (PlayerModel.Build(go.transform, new Vector3(0f, -0.9f, 0f), false) == null) { Destroy(go); return; }
            float z = Random.Range(SuitZ0, SuitZ1);
            bool up = Random.value < 0.5f;
            Vector3 a = View(Random.Range(0.55f, 0.75f), up ? -0.7f : 0.7f, z), b = View(Random.Range(0.25f, 0.95f), up ? 0.7f : -0.7f, z + 6f);
            Mover m = Add(go, a, b, Random.Range(16f, 22f), false);
            go.transform.rotation = Random.rotation;
            m.Spin = new Vector3(Random.Range(-14f, 14f), Random.Range(-20f, 20f), Random.Range(-10f, 10f));
            float nextPuff = 0f;
            m.Tick = (mv, k) =>
            {
                if (mv.T < nextPuff) return;
                nextPuff = mv.T + Random.Range(2.5f, 5f);
                ShipFlame.Puff(mv.Go.transform.position - mv.Go.transform.forward * 0.4f, -mv.Go.transform.forward, 0.8f);
            };
        }
    }
}
