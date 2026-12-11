using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 데브리 모양·재질
    //  - 모양: 정이십면체를 울퉁불퉁하게 비틀고 몇 군데를 평평하게 잘라낸 각진 파편 (면마다 평평한 명암)
    //    일반 파편 8종(20면), 트리톤 덩어리 4종(80면)을 미리 만들어 돌려 씀
    //  - 재질: ice_cracks 텍스처 한 장을 채도·명도·색조를 바꿔 6가지로 (얼음·서리·회색 암석·어두운 암석·갈색 암석·트리톤 지각)
    public static class DebrisArt
    {
        private static Mesh[] rocks, chunks;
        private static Material ice, frost, chunkMat;
        private static Material[] rockMats;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { rocks = chunks = null; rockMats = null; ice = frost = chunkMat = null; }

        public static Mesh RandomMesh(bool chunk)
        {
            if (rocks == null || rocks[0] == null)
            {
                rocks = new Mesh[8];
                for (int i = 0; i < rocks.Length; i++) rocks[i] = MakeRock(0, 0.35f, 2, "Rock" + i);
                chunks = new Mesh[4];
                for (int i = 0; i < chunks.Length; i++) chunks[i] = MakeRock(1, 0.22f, 3, "Chunk" + i);
            }
            Mesh[] set = chunk ? chunks : rocks;
            return set[Random.Range(0, set.Length)];
        }

        public static Material Ice() { Ensure(); return Random.value < 0.5f ? ice : frost; }
        public static Material Rock() { Ensure(); return rockMats[Random.Range(0, rockMats.Length)]; }
        public static Material Chunk() { Ensure(); return chunkMat; }

        // 트리톤 표면: 데브리 텍스처(분홍 지각)를 반구에 한 장씩 (가로 2 × 세로 1). 이음매는 옆 가장자리로 돌려 둠 (GrayboxGame)
        public static Material Triton()
        {
            Material t = TritonArt.Surface();   // v074 사용자 텍스처가 있으면 그걸로
            if (t != null) return t;
            Material m = Make(Resources.Load<Texture2D>("Debris/ice_cracks_pixel"), 0.18f, 0.95f, new Color(1f, 0.86f, 0.84f), 0.05f);
            m.SetTextureScale("_BaseMap", new Vector2(2f, 1f));
            return m;
        }

        private static void Ensure()
        {
            if (ice != null) return;
            Texture2D src = Resources.Load<Texture2D>("Debris/ice_cracks_pixel");
            ice = Make(src, 1f, 1f, Color.white, 0.5f);                                 // 질소 얼음
            frost = Make(src, 0.45f, 1.08f, Color.white, 0.4f);                         // 서리
            rockMats = new[]
            {
                Make(src, 0.08f, 0.55f, new Color(1f, 0.97f, 0.93f), 0.1f),             // 회색 암석
                Make(src, 0.12f, 0.38f, new Color(1f, 0.95f, 0.90f), 0.1f),             // 어두운 암석
                Make(src, 0f, 0.62f, new Color(1f, 0.86f, 0.72f), 0.1f),                // 갈색 암석
            };
            chunkMat = Make(src, 0f, 0.85f, new Color(1f, 0.82f, 0.82f), 0.15f);        // 트리톤 지각 (분홍빛)
        }

        // 원본 텍스처의 채도·명도를 바꾸고 색을 곱한 새 텍스처로 재질을 만듦 (원본은 읽기 가능해야 함)
        private static Material Make(Texture2D src, float sat, float val, Color tint, float smooth)
        {
            Material m = GB.Lit(Color.white, smooth);
            if (src == null || !src.isReadable)
            {
                if (src == null) Debug.LogWarning("[DebrisArt] 텍스처 없음: Resources/Debris/ice_cracks_pixel");
                m.SetColor("_BaseColor", new Color(0.5f * tint.r, 0.5f * tint.g, 0.5f * tint.b) * (val + 0.3f));
                if (src != null) m.SetTexture("_BaseMap", src);
                return m;
            }
            Color32[] p = src.GetPixels32();
            for (int i = 0; i < p.Length; i++)
            {
                Color.RGBToHSV(p[i], out float h, out float s, out float v);
                Color c = Color.HSVToRGB(h, Mathf.Clamp01(s * sat), Mathf.Clamp01(v * val));
                p[i] = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, 1f);
            }
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true)
            {
                name = src.name + "_v", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat,
            };
            t.SetPixels32(p);
            t.Apply(true, true);
            m.SetTexture("_BaseMap", t);
            return m;
        }

        // 각진 파편 메시 (지름 약 1)
        private static Mesh MakeRock(int subdiv, float jag, int cuts, string name)
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdiv; s++) f = Subdivide(v, f);

            // 울퉁불퉁: 꼭짓점마다 반지름을 흔들고, 몇 번 평면으로 잘라 깨진 면을 만듦
            for (int i = 0; i < v.Count; i++) v[i] *= Random.Range(1f - jag, 1f + jag * 0.6f);
            for (int c = 0; c < cuts; c++)
            {
                Vector3 nrm = Random.onUnitSphere;
                float d = Random.Range(0.35f, 0.7f);
                for (int i = 0; i < v.Count; i++)
                {
                    float k = Vector3.Dot(v[i], nrm);
                    if (k > d) v[i] -= nrm * (k - d);
                }
            }

            // 면마다 꼭짓점을 따로 (평평한 명암), UV는 면이 향한 축으로 투영
            var pv = new List<Vector3>();
            var pn = new List<Vector3>();
            var puv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                Vector3 a = v[f[i]] * 0.5f, b = v[f[i + 1]] * 0.5f, c = v[f[i + 2]] * 0.5f;
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, a + b + c) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }   // 바깥을 보게
                n.Normalize();
                int baseIdx = pv.Count;
                foreach (Vector3 p in new[] { a, b, c })
                {
                    pv.Add(p);
                    pn.Add(n);
                    float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                    Vector2 uv = ax >= ay && ax >= az ? new Vector2(p.z, p.y) : ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
                    puv.Add(uv + new Vector2(0.5f, 0.5f));
                }
                tri.Add(baseIdx); tri.Add(baseIdx + 1); tri.Add(baseIdx + 2);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(pv);
            mesh.SetNormals(pn);
            mesh.SetUVs(0, puv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // 삼각형마다 4개로 나눔 (변 가운데 점은 공유)
        private static List<int> Subdivide(List<Vector3> v, List<int> f)
        {
            var mid = new Dictionary<long, int>();
            int Mid(int i, int j)
            {
                long key = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
                if (mid.TryGetValue(key, out int m)) return m;
                v.Add(((v[i] + v[j]) * 0.5f).normalized);
                mid[key] = v.Count - 1;
                return v.Count - 1;
            }
            var o = new List<int>();
            for (int k = 0; k < f.Count; k += 3)
            {
                int a = f[k], b = f[k + 1], c = f[k + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                o.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            return o;
        }
    }
}
