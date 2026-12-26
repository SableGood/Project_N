using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectN
{
    // v207 동료 몸 둘레의 선 = 그 사람 색 (사용자 12-26: 우주복에 색을 칠하지 말고 테두리로 · 피아식별 겸)
    //  - 우주복은 그 사람이 고른 도장 그대로 · 적은 몸이 어둡고 가장자리만 붉음(EnemyTint), 동료는 바깥에 또렷한 선
    //  - RemoteAvatar가 매 프레임 부름. 오브젝트를 만들지 않고 몸·부품·총의 메시를 그 자리에 두 번 더 그림 (안쪽 표시 → 바깥 선)
    //  - v208 탈것(조종하는 기체 · 대형 포탑)에도 같은 색 (AvatarSeats.RideOf). 몸과 탈것은 번호가 같아 한 덩어리로 둘러짐 (포탑 안에 앉은 몸에 따로 선이 생기지 않음)
    //  - 벽 뒤에서는 안 보임 (그때는 이름표) · 내 몸에는 없음
    public class MateOutline
    {
        public static float WidthPx = 1.5f;        // 세로 360점 화면에서의 굵기 (전술 뷰처럼 촘촘한 화면이면 그만큼 굵게)
        private const int FirstRef = 181, FirstQueue = 2900;   // 사람마다 +1 · +2 (선택 테두리는 173 · 4009)

        private static Shader shader;
        private static bool tried;
        private static readonly Dictionary<Mesh, Mesh> baked = new Dictionary<Mesh, Mesh>();
        private static readonly List<Material> masks = new List<Material>(), edges = new List<Material>();
        private static readonly int ColorId = Shader.PropertyToID("_Color"), WidthId = Shader.PropertyToID("_Width");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { shader = null; tried = false; baked.Clear(); masks.Clear(); edges.Clear(); glowing.Clear(); }

        private readonly List<MeshRenderer> rs = new List<MeshRenderer>();
        private readonly List<MeshFilter> fs = new List<MeshFilter>();
        private static readonly List<MeshRenderer> found = new List<MeshRenderer>();
        private float nextScan;
        private Transform last;

        public void Draw(Transform root, int who, Color col, Camera cam)
        {
            if (root == null || cam == null || who < 0 || !Ready(who)) return;
            if (root != last || Time.unscaledTime >= nextScan) Scan(root);
            Material mask = masks[who], edge = edges[who];
            edge.SetColor(ColorId, col);
            edge.SetFloat(WidthId, WidthPx * Mathf.Max(1f, cam.pixelHeight / 360f));
            var pm = new RenderParams(mask) { camera = cam, layer = GB.PlayerLayer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            var pe = new RenderParams(edge) { camera = cam, layer = GB.PlayerLayer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            for (int i = 0; i < rs.Count; i++)
            {
                MeshRenderer r = rs[i];
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                Mesh m = Bake(fs[i].sharedMesh);
                if (m == null) continue;
                Matrix4x4 at = r.localToWorldMatrix;
                Graphics.RenderMesh(pm, m, 0, at);
                Graphics.RenderMesh(pe, m, 1, at);
            }
        }

        // 슈트·부품·총·기체가 바뀌면 렌더러가 달라짐 → 0.25초마다 다시 모음 (불꽃 · 막 · 빛줄기는 뺌)
        private void Scan(Transform root)
        {
            last = root;
            nextScan = Time.unscaledTime + 0.25f;
            rs.Clear(); fs.Clear();
            root.GetComponentsInChildren(true, found);
            foreach (MeshRenderer r in found)
            {
                if (Glow(r.sharedMaterial) || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) continue;
                rs.Add(r); fs.Add(f);
            }
            found.Clear();
        }

        // 빛으로 그리는 재질인가 (점 이펙트 FxGlow · 선 LineTex · 입자 · 더하기) — 몸체가 아니므로 선을 두르지 않음
        private static readonly Dictionary<Shader, bool> glowing = new Dictionary<Shader, bool>();
        private static readonly int DstId = Shader.PropertyToID("_DstBlend");
        private static bool Glow(Material m)
        {
            if (m == null || m.shader == null) return true;
            if (!glowing.TryGetValue(m.shader, out bool g))
            {
                string n = m.shader.name;
                glowing[m.shader] = g = n.Contains("FxGlow") || n.Contains("LineTex") || n.Contains("Particle") || n.Contains("Sprites");
            }
            return g || m.HasProperty(DstId) && Mathf.Approximately(m.GetFloat(DstId), (float)BlendMode.One);
        }

        private static bool Ready(int who)
        {
            if (!tried)
            {
                tried = true;
                shader = Resources.Load<Shader>("Shaders/MateOutline");
                if (shader != null && !shader.isSupported) shader = null;
                if (shader == null) Debug.LogWarning("[MateOutline] Resources/Shaders/MateOutline 셰이더가 없거나 지원 안 됨 → 동료 테두리 없음");
            }
            if (shader == null) return false;
            if (masks.Count > 0 && (masks[0] == null || edges[0] == null)) { masks.Clear(); edges.Clear(); }
            while (masks.Count <= who)
            {
                int i = masks.Count;
                var m = new Material(shader) { name = "MateMask" + i, renderQueue = FirstQueue + i * 2 };
                var e = new Material(shader) { name = "MateEdge" + i, renderQueue = FirstQueue + i * 2 + 1 };
                m.SetFloat("_Ref", FirstRef + i);
                e.SetFloat("_Ref", FirstRef + i);
                e.SetFloat("_Comp", (float)CompareFunction.NotEqual);
                e.SetFloat("_Op", (float)StencilOp.Keep);
                e.SetFloat("_ZT", (float)CompareFunction.LessEqual);
                e.SetFloat("_Mask", (float)ColorWriteMask.All);
                masks.Add(m); edges.Add(e);
            }
            return true;
        }

        // 메시 → 선 그리기용 사본: 칸 0 = 제자리(표시) · 칸 1 = 여덟 방향 사본(선). 같은 자리 꼭짓점은 하나로 · 메시마다 한 번만
        private static readonly Vector2[] Dirs =
        {
            new Vector2(1f, 0f), new Vector2(0.7071f, 0.7071f), new Vector2(0f, 1f), new Vector2(-0.7071f, 0.7071f),
            new Vector2(-1f, 0f), new Vector2(-0.7071f, -0.7071f), new Vector2(0f, -1f), new Vector2(0.7071f, -0.7071f),
        };
        private static Mesh Bake(Mesh src)
        {
            if (src == null) return null;
            if (baked.TryGetValue(src, out Mesh done) && (ReferenceEquals(done, null) || done != null)) return done;   // null = 읽을 수 없는 메시 · 지워졌으면 다시 만듦
            if (!src.isReadable) { baked[src] = null; return null; }
            Vector3[] v = src.vertices;
            var at = new Dictionary<Vector3, int>();
            var pos = new List<Vector3>();
            var map = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                if (!at.TryGetValue(v[i], out int k)) { k = pos.Count; at[v[i]] = k; pos.Add(v[i]); }
                map[i] = k;
            }
            int[] t = src.triangles;
            for (int i = 0; i < t.Length; i++) t[i] = map[t[i]];
            int n = pos.Count;
            var vs = new List<Vector3>(n * 9);
            var ds = new List<Vector2>(n * 9);
            var line = new int[t.Length * Dirs.Length];
            for (int c = 0; c <= Dirs.Length; c++)
            {
                vs.AddRange(pos);
                Vector2 d = c == 0 ? Vector2.zero : Dirs[c - 1];
                for (int i = 0; i < n; i++) ds.Add(d);
                if (c > 0) for (int i = 0; i < t.Length; i++) line[(c - 1) * t.Length + i] = t[i] + n * c;
            }
            var m = new Mesh { name = src.name + "_line" };
            if (vs.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(vs);
            m.SetUVs(0, ds);
            m.subMeshCount = 2;
            m.SetTriangles(t, 0, false);
            m.SetTriangles(line, 1, false);
            m.bounds = src.bounds;
            m.UploadMeshData(true);
            baked[src] = m;
            return m;
        }
    }
}
