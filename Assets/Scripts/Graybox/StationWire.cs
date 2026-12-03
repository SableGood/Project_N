using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 전술 뷰 왼쪽 위: 정거장 실루엣 (스타크래프트 유닛 상태 창처럼, v016)
    //  - 모듈마다 모서리 선(와이어) + 옅은 면. 색 = 업그레이드 단계 주황 → 노랑 → 하늘, 투명도 = 내구도 (낮을수록 흐림)
    //    잔해는 깜빡임, 꺼지면 어둡게, 고른 모듈은 흰색. 빈 자리는 회색 상자
    //  - 전용 레이어(GB.WireLayer)에 복제 메시를 두고 전용 카메라가 작은 RenderTexture로 그림 (메인·배경 카메라는 이 레이어를 안 그림)
    //  - 복제는 원본 위치·회전을 매 프레임 따라감 (포탑이 도는 것도 보임). 0.4초마다 모듈이 바뀌었는지 보고 다시 만듦
    //  - 끌면 돌아감(Rotate), 누르면 그 모듈·빈 자리(Pick)
    public class StationWire : MonoBehaviour
    {
        public const int Res = 150;   // 도트 느낌: 화면에는 2배쯤으로 늘려 그림 (점 필터)

        public RenderTexture Texture => rt;
        public ModuleSlot Highlight { get; set; }
        public ModuleSlot Selected { get; set; }

        private class Part { public Transform src, dst; public Renderer srcR; }
        private class Proxy
        {
            public StationSection sec;
            public ModuleSlot slot;
            public Transform root;
            public readonly List<Part> parts = new List<Part>();
            public Material line, fill;
            public string sig;
        }

        private Station station;
        private Camera cam;
        private RenderTexture rt;
        private Transform root;
        private readonly Dictionary<Object, Proxy> proxies = new Dictionary<Object, Proxy>();
        private readonly List<Object> drop = new List<Object>();
        private float yaw = 35f, pitch = 28f, nextScan;
        private Vector3 center;
        private float radius = 15f;
        private bool shown = true;

        private static readonly Dictionary<Mesh, Mesh> edgeCache = new Dictionary<Mesh, Mesh>();
        private static Mesh boxEdges;
        private static Material baseMat;
        private static readonly Dictionary<ModuleType, int> maxTier = new Dictionary<ModuleType, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { edgeCache.Clear(); boxEdges = null; baseMat = null; maxTier.Clear(); }

        private static readonly Color Orange = new Color(1f, 0.55f, 0.15f), Yellow = new Color(1f, 0.88f, 0.25f), Sky = new Color(0.45f, 0.85f, 1f);
        private static readonly Color Empty = new Color(0.6f, 0.66f, 0.76f);

        public void Init(Station st)
        {
            station = st;
            rt = new RenderTexture(Res, Res, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "StationWireRT" };
            rt.Create();
            root = new GameObject("StationWireProxies").transform;
            cam = new GameObject("StationWireCam").AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.cullingMask = 1 << GB.WireLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 1000f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.depth = -50f;
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
            if (root != null) Destroy(root.gameObject);
            if (cam != null) Destroy(cam.gameObject);
        }

        // 전술 뷰에서만 그림
        public void Show(bool on)
        {
            if (on == shown || cam == null) return;
            shown = on;
            cam.enabled = on;
            root.gameObject.SetActive(on);
        }

        public void Rotate(Vector2 d)
        {
            yaw += d.x * 0.6f;
            pitch = Mathf.Clamp(pitch + d.y * 0.6f, -85f, 85f);
        }

        // 업그레이드 단계 0~1: 테크 트리 모듈은 단계, 레벨 모듈은 Lv
        public static float Tier01(StationSection m)
        {
            if (m == null) return 0f;
            if (m.Node != null)
            {
                if (!maxTier.TryGetValue(m.Type, out int mx))
                {
                    mx = 1;
                    foreach (TechNode n in TechTree.All) if (n.Type == m.Type) mx = Mathf.Max(mx, n.Tier);
                    maxTier[m.Type] = mx;
                }
                return mx > 1 ? Mathf.Clamp01((m.Node.Tier - 1f) / (mx - 1f)) : 1f;
            }
            return ModuleDefs.MaxLevel > 1 ? Mathf.Clamp01((m.Level - 1f) / (ModuleDefs.MaxLevel - 1f)) : 1f;
        }

        public static Color TierColor(float t) => t < 0.5f ? Color.Lerp(Orange, Yellow, t * 2f) : Color.Lerp(Yellow, Sky, (t - 0.5f) * 2f);

        void LateUpdate()
        {
            if (station == null || !shown) return;
            if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.4f; Scan(); }
            float blink = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.35f ? 1f : 0.35f;
            foreach (Proxy p in proxies.Values)
            {
                foreach (Part pt in p.parts)
                {
                    if (pt.src == null) continue;
                    bool on = pt.src.gameObject.activeInHierarchy && (pt.srcR == null || pt.srcR.enabled);
                    if (pt.dst.gameObject.activeSelf != on) pt.dst.gameObject.SetActive(on);
                    if (!on) continue;
                    pt.dst.SetPositionAndRotation(pt.src.position, pt.src.rotation);
                    pt.dst.localScale = pt.src.lossyScale;
                }
                Color c;
                float la, fa;
                if (p.sec != null)
                {
                    StationSection m = p.sec;
                    c = TierColor(Tier01(m));
                    float h = m.Hp01;
                    la = Mathf.Lerp(0.22f, 1f, h);
                    fa = 0.05f + 0.13f * h;
                    if (m.State == SectionState.Wrecked) { la *= blink; fa *= blink; }
                    if (!m.Operational) c = new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f);
                    if (p.slot != null && p.slot == Selected) c = Color.white;
                    else if (p.slot != null && p.slot == Highlight) c = Color.Lerp(c, Color.white, 0.45f);
                }
                else
                {
                    c = p.slot != null && (p.slot == Selected || p.slot == Highlight) ? Color.white : Empty;
                    la = 0.35f;
                    fa = 0f;
                }
                p.line.color = new Color(c.r, c.g, c.b, la);
                p.fill.color = new Color(c.r, c.g, c.b, fa);
            }
            // 카메라: 정거장 둘레를 돎 (끌어서 돌린 각도), 전체가 들어오게
            Quaternion q = Quaternion.Euler(pitch, yaw, 0f);
            float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            cam.transform.SetPositionAndRotation(center - q * Vector3.forward * dist, q);
        }

        // 모듈·빈 자리가 바뀌었으면 복제를 다시 만듦, 정거장 범위도 다시 잼
        private void Scan()
        {
            var want = new HashSet<Object>();
            foreach (StationSection m in station.Sections)
            {
                if (m == null || m.State == SectionState.Lost) continue;
                want.Add(m);
                string sig = Sig(m);
                if (proxies.TryGetValue(m, out Proxy p) && p.sig == sig) continue;
                if (p != null) Kill(p);
                p = BuildSection(m);
                p.sig = sig;
                proxies[m] = p;
            }
            foreach (ModuleSlot s in station.Slots)
            {
                if (s == null || s.Fixed || s.Module != null || !s.Attached) continue;
                want.Add(s);
                if (proxies.ContainsKey(s)) continue;
                proxies[s] = BuildEmpty(s);
            }
            drop.Clear();
            foreach (Object key in proxies.Keys) if (key == null || !want.Contains(key)) drop.Add(key);
            foreach (Object key in drop) { Kill(proxies[key]); proxies.Remove(key); }

            // 범위 (멀리 뻗은 채집관 등은 처음부터 뺐음)
            bool any = false;
            Bounds b = new Bounds(station.transform.position, Vector3.one);
            foreach (Proxy p in proxies.Values)
                foreach (Part pt in p.parts)
                {
                    if (pt.srcR == null || !pt.srcR.enabled) continue;
                    if (!any) { b = pt.srcR.bounds; any = true; }
                    else b.Encapsulate(pt.srcR.bounds);
                }
            center = b.center;
            radius = Mathf.Max(8f, b.extents.magnitude);
        }

        private static string Sig(StationSection m)
        {
            int n = m.GetComponentsInChildren<MeshFilter>(true).Length;
            return $"{(m.Node != null ? m.Node.Code : "L" + m.Level)}_{n}";
        }

        private Proxy NewProxy(string name)
        {
            if (baseMat == null) baseMat = new Material(Shader.Find("Sprites/Default"));
            var p = new Proxy { line = new Material(baseMat), fill = new Material(baseMat) };
            p.root = new GameObject(name).transform;
            p.root.SetParent(root, false);
            p.root.gameObject.layer = GB.WireLayer;
            return p;
        }

        private Proxy BuildSection(StationSection m)
        {
            Proxy p = NewProxy("W_" + m.name);
            p.sec = m;
            p.slot = m.Slot;
            foreach (MeshFilter mf in m.GetComponentsInChildren<MeshFilter>(true)) AddPart(p, mf);
            if (m.Slot != null)
            {
                Transform j = m.Slot.transform.Find("Joint");
                if (j != null) AddPart(p, j.GetComponent<MeshFilter>());
            }
            return p;
        }

        // 빈 자리: 몸체 크기 상자 선 + 연결관
        private Proxy BuildEmpty(ModuleSlot s)
        {
            Proxy p = NewProxy("W_" + s.name);
            p.slot = s;
            var box = new GameObject("Box").transform;
            box.SetParent(s.transform, false);
            box.localPosition = s.Center;
            box.localRotation = s.Rot;
            box.localScale = new Vector3(s.Shape.Apothem * 2f, s.Shape.Length, s.Shape.Apothem * 2f);
            var dst = new GameObject("w");
            dst.layer = GB.WireLayer;
            dst.transform.SetParent(p.root, false);
            dst.AddComponent<MeshFilter>().sharedMesh = BoxEdges();
            var r = dst.AddComponent<MeshRenderer>();
            r.sharedMaterial = p.line;
            Off(r);
            p.parts.Add(new Part { src = box, dst = dst.transform });
            Transform j = s.transform.Find("Joint");
            if (j != null) AddPart(p, j.GetComponent<MeshFilter>());
            return p;
        }

        private void AddPart(Proxy p, MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null || mf.GetComponentInParent<NoTint>() != null) return;   // 화염·빔 표시물은 뺌
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null) return;
            Bounds b = r.bounds;
            if (b.extents.magnitude > 30f || (b.center - station.transform.position).magnitude > 70f) return;   // 480m 채집관·흡입구
            Mesh e = Edges(mf.sharedMesh);
            var dst = new GameObject("w");
            dst.layer = GB.WireLayer;
            dst.transform.SetParent(p.root, false);
            if (e != null)
            {
                dst.AddComponent<MeshFilter>().sharedMesh = e;
                var lr = dst.AddComponent<MeshRenderer>();
                lr.sharedMaterial = p.line;
                Off(lr);
            }
            var fill = new GameObject("f");
            fill.layer = GB.WireLayer;
            fill.transform.SetParent(dst.transform, false);
            fill.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var fr = fill.AddComponent<MeshRenderer>();
            var mats = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
            for (int i = 0; i < mats.Length; i++) mats[i] = p.fill;
            fr.sharedMaterials = mats;
            Off(fr);
            p.parts.Add(new Part { src = mf.transform, dst = dst.transform, srcR = r });
        }

        private static void Off(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        private void Kill(Proxy p)
        {
            if (p == null) return;
            if (p.root != null) Destroy(p.root.gameObject);
            foreach (Part pt in p.parts) if (pt.srcR == null && pt.src != null && pt.src.name == "Box") Destroy(pt.src.gameObject);
            if (p.line != null) Destroy(p.line);
            if (p.fill != null) Destroy(p.fill);
        }

        // 화면 비율 좌표(0~1, 아래가 0)의 모듈·빈 자리 (몸체 범위 상자로 가장 가까운 것)
        public ModuleSlot Pick(Vector2 uv)
        {
            if (cam == null) return null;
            Ray ray = cam.ViewportPointToRay(new Vector3(uv.x, uv.y, 0f));
            ModuleSlot best = null;
            float bd = float.MaxValue;
            foreach (Proxy p in proxies.Values)
            {
                if (p.slot == null) continue;
                bool any = false;
                Bounds b = default;
                if (p.sec == null) { b = p.slot.WorldBounds; any = true; }
                else
                    foreach (Part pt in p.parts)
                    {
                        if (pt.srcR == null || !pt.srcR.enabled) continue;
                        if (!any) { b = pt.srcR.bounds; any = true; }
                        else b.Encapsulate(pt.srcR.bounds);
                    }
                if (!any || !b.IntersectRay(ray, out float d)) continue;
                if (p.sec == null) d += 2f;   // 겹치면 지은 모듈 먼저
                if (d < bd) { bd = d; best = p.slot; }
            }
            return best;
        }

        // 모서리 선: 이웃 면과 꺾이는 모서리(25° 넘게)와 열린 가장자리만 (사각 면의 대각선은 뺌)
        private class EdgeInfo { public Vector3 a, b, n; public int count; public bool sharp; }

        private static Mesh Edges(Mesh m)
        {
            if (edgeCache.TryGetValue(m, out Mesh cached)) return cached;
            Mesh e = null;
            if (m.isReadable)
            {
                Vector3[] v = m.vertices;
                var info = new Dictionary<(Vector3Int, Vector3Int), EdgeInfo>();
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    if (m.GetTopology(sub) != MeshTopology.Triangles) continue;
                    int[] t = m.GetTriangles(sub);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 p0 = v[t[i]], p1 = v[t[i + 1]], p2 = v[t[i + 2]];
                        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
                        if (n.sqrMagnitude < 1e-12f) continue;
                        n.Normalize();
                        AddEdge(info, p0, p1, n);
                        AddEdge(info, p1, p2, n);
                        AddEdge(info, p2, p0, n);
                    }
                }
                var verts = new List<Vector3>();
                var idx = new List<int>();
                foreach (EdgeInfo ei in info.Values)
                {
                    if (ei.count != 1 && !ei.sharp) continue;
                    idx.Add(verts.Count); verts.Add(ei.a);
                    idx.Add(verts.Count); verts.Add(ei.b);
                }
                if (verts.Count > 0)
                {
                    e = new Mesh { name = "Edges_" + m.name };
                    if (verts.Count > 65000) e.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    e.SetVertices(verts);
                    e.SetIndices(idx, MeshTopology.Lines, 0);
                    e.RecalculateBounds();
                }
            }
            edgeCache[m] = e;
            return e;
        }

        private static void AddEdge(Dictionary<(Vector3Int, Vector3Int), EdgeInfo> info, Vector3 a, Vector3 b, Vector3 n)
        {
            Vector3Int ka = Q(a), kb = Q(b);
            bool swap = ka.x > kb.x || (ka.x == kb.x && (ka.y > kb.y || (ka.y == kb.y && ka.z > kb.z)));
            var key = swap ? (kb, ka) : (ka, kb);
            if (info.TryGetValue(key, out EdgeInfo ei))
            {
                ei.count++;
                if (Vector3.Dot(ei.n, n) < 0.9f) ei.sharp = true;
            }
            else info[key] = new EdgeInfo { a = a, b = b, n = n, count = 1 };
        }

        private static Vector3Int Q(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));

        // 가운데가 원점인 1×1×1 상자의 모서리 12개
        private static Mesh BoxEdges()
        {
            if (boxEdges != null) return boxEdges;
            var c = new List<Vector3>();
            for (int i = 0; i < 8; i++) c.Add(new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f));
            int[] idx = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };
            boxEdges = new Mesh { name = "BoxEdges" };
            boxEdges.SetVertices(c);
            boxEdges.SetIndices(idx, MeshTopology.Lines, 0);
            boxEdges.RecalculateBounds();
            return boxEdges;
        }
    }
}
