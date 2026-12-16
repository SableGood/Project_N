using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v092 정거장 충돌방지등: 정거장 끝마다 깜빡이는 점 (메인 메뉴가 정지 화면처럼 보이지 않게 · 인게임도 같음)
    //  - 맨 위·맨 아래 = 빨강 회전등 (1.3초마다 번쩍) · 왼쪽 빨강 / 오른쪽 초록 = 항해등 (2초 천천히) · 앞뒤 = 흰 섬광 두 번 (2.4초)
    //  - 자리는 2초마다 모듈(StationSection) 렌더러 끝에서 다시 잡음 (건설·해체·잃은 모듈 따라감) · 해왕성까지 내려간 채집관(480m)은 뺌
    //  - 화면 크기 = 도트 몇 칸 (멀리서도 보이게, 가까우면 0.35m) · 카메라를 봄 · 시간 = 실제 시간 (일시정지에도 깜빡임)
    public class StationBeacons : MonoBehaviour
    {
        private enum Kind { Beacon, PortRed, StarGreen, Strobe }

        private class Lamp
        {
            public Kind Kind;
            public Vector3 Dir;          // 정거장 기준 어느 끝 (로컬)
            public float Phase;
            public Color Col;
            public Transform T;
            public MeshRenderer R;
        }

        private const float Refit = 2f, MinSize = 0.35f, Pixels = 3.5f, Out = 0.35f;
        private static Texture2D dot;
        private static Mesh quad;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private readonly List<Lamp> lamps = new List<Lamp>();
        private readonly List<MeshRenderer> rbuf = new List<MeshRenderer>();
        private MaterialPropertyBlock mpb;
        private Station station;
        private Camera cam;
        private PixelRender pixel;
        private float nextFit;

        void Start()
        {
            station = GetComponent<Station>();
            mpb = new MaterialPropertyBlock();
            var red = new Color(1f, 0.16f, 0.1f);
            Add(Kind.Beacon, Vector3.up, 0f, red);
            Add(Kind.Beacon, Vector3.down, 0.55f, red);
            Add(Kind.PortRed, Vector3.left, 0f, red);
            Add(Kind.StarGreen, Vector3.right, 0f, new Color(0.2f, 1f, 0.35f));
            Add(Kind.Strobe, Vector3.forward, 0f, new Color(0.95f, 0.97f, 1f));
            Add(Kind.Strobe, Vector3.back, 1.2f, new Color(0.95f, 0.97f, 1f));
            Fit();
        }

        private void Add(Kind k, Vector3 dir, float phase, Color c)
        {
            if (dot == null) dot = MakeDot();
            if (quad == null) quad = MakeQuad();
            var go = new GameObject("Beacon_" + k);
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GB.Additive(dot, Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            lamps.Add(new Lamp { Kind = k, Dir = dir, Phase = phase, Col = c, T = go.transform, R = r });
        }

        // 각 방향마다 그쪽으로 가장 멀리 나간 모듈의 면 가운데 (정거장 로컬)
        private void Fit()
        {
            nextFit = Time.unscaledTime + Refit;
            if (station == null) return;
            float reachMax = station.Extent + 8f;
            foreach (Lamp l in lamps)
            {
                Vector3 wd = transform.TransformDirection(l.Dir);
                float best = float.NegativeInfinity;
                Vector3 at = transform.position;
                bool any = false;
                foreach (StationSection s in station.Sections)
                {
                    if (s == null || s.State == SectionState.Lost) continue;
                    s.GetComponentsInChildren(false, rbuf);
                    foreach (MeshRenderer mr in rbuf)
                    {
                        if (!mr.enabled || mr.sharedMaterial == null || mr.sharedMaterial.renderQueue >= 2500) continue;   // 방어막·화염 같은 반투명은 뺌
                        Bounds b = mr.bounds;
                        if (b.extents.sqrMagnitude > 40f * 40f || (b.center - transform.position).sqrMagnitude > reachMax * reachMax) continue;   // 채집관·흡입구
                        float reach = Vector3.Dot(b.center, wd) + Mathf.Abs(b.extents.x * wd.x) + Mathf.Abs(b.extents.y * wd.y) + Mathf.Abs(b.extents.z * wd.z);
                        if (reach > best) { best = reach; at = b.center + wd * (reach - Vector3.Dot(b.center, wd)); any = true; }
                    }
                }
                rbuf.Clear();
                l.R.gameObject.SetActive(any);
                if (any) l.T.position = at + wd * Out;
            }
        }

        // 0..1 밝기
        private static float Blink(Kind k, float t)
        {
            switch (k)
            {
                case Kind.Beacon:
                {
                    float x = Mathf.Repeat(t, 1.3f);
                    return x < 0.08f ? 1f : Mathf.Exp(-(x - 0.08f) * 9f);
                }
                case Kind.Strobe:
                {
                    float x = Mathf.Repeat(t, 2.4f);
                    return (x < 0.06f || (x > 0.18f && x < 0.24f)) ? 1f : 0f;
                }
                default:
                {
                    float x = Mathf.Repeat(t, 2f);
                    return x < 1f ? Mathf.SmoothStep(0f, 1f, Mathf.Min(x, 1f - x) * 6f) : 0f;
                }
            }
        }

        void LateUpdate()
        {
            if (station == null) return;
            if (Time.unscaledTime >= nextFit) Fit();
            if (cam == null || !cam.isActiveAndEnabled) { cam = Camera.main; pixel = cam != null ? cam.GetComponent<PixelRender>() : null; }
            if (cam == null) return;
            bool dead = station.Dead;
            float t = Time.unscaledTime;
            float h = pixel != null && pixel.On ? pixel.Height : Mathf.Max(1, Screen.height);
            float perPx = 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / h;
            Vector3 cp = cam.transform.position;
            Quaternion face = cam.transform.rotation;
            foreach (Lamp l in lamps)
            {
                if (!l.R.gameObject.activeSelf) continue;
                float k = dead ? 0f : Blink(l.Kind, t + l.Phase);
                l.R.enabled = k > 0.01f;
                if (!l.R.enabled) continue;
                float d = Vector3.Distance(cp, l.T.position);
                float size = Mathf.Max(MinSize, d * perPx * Pixels);
                l.T.rotation = face;
                l.T.localScale = Vector3.one * (size / Mathf.Max(0.001f, transform.lossyScale.x));
                mpb.SetColor(BaseColorId, l.Col * k);
                l.R.SetPropertyBlock(mpb);
            }
        }

        // 가운데 밝은 점 + 짧은 번짐 (16칸)
        private static Texture2D MakeDot()
        {
            const int N = 16;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "BeaconDot" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float v = Mathf.Clamp01(1f - Mathf.SmoothStep(0.2f, 0.45f, r)) + 0.35f * Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r);
                    byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
                    px[y * N + x] = new Color32(b, b, b, 255);
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        private static Mesh MakeQuad()
        {
            var m = new Mesh { name = "BeaconQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return m;
        }
    }
}
