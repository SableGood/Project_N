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
        private static Mesh[] rocks, chunks, slabs;
        private static Material ice, frost, chunkMat;
        private static Material[] rockMats;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { rocks = chunks = slabs = null; rockMats = null; ice = frost = chunkMat = null; }

        // v077 지각 판 조각 (트리톤 컷씬): 윗면 = 땅 겉면(부드러운 명암 · UV = 가로세로 그대로 → 땅과 같은 축척으로 맞출 수 있음)
        //  옆면·밑면 = 깨진 속 (들쭉날쭉 두 단 · 밑으로 갈수록 조금 좁음). 하위 메시 0 = 윗면 · 1 = 옆·밑면. 크기 x·z −0.5~0.5, y −0.5~0.5
        public static Mesh Slab()
        {
            if (slabs == null || slabs[0] == null)
            {
                slabs = new Mesh[8];
                for (int i = 0; i < slabs.Length; i++) slabs[i] = MakeSlab("Slab" + i);
            }
            return slabs[Random.Range(0, slabs.Length)];
        }

        private static Mesh MakeSlab(string name)
        {
            int n = Random.Range(7, 11);
            var ang = new float[n];
            for (int i = 0; i < n; i++) ang[i] = (i + Random.Range(-0.3f, 0.3f)) / n * 2f * Mathf.PI;
            var top = new Vector3[n];
            var mid = new Vector3[n];
            var bot = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float r = 0.5f * Random.Range(0.72f, 1f);
                Vector3 dir = new Vector3(Mathf.Cos(ang[i]), 0f, Mathf.Sin(ang[i]));
                top[i] = dir * r + Vector3.up * (0.5f - Random.Range(0f, 0.12f));                                     // 가장자리는 조금 깎여 내려감
                mid[i] = dir * r * Random.Range(0.85f, 1.05f) + Vector3.up * Random.Range(-0.1f, 0.15f);             // 깨진 단면이 들쭉날쭉
                bot[i] = dir * r * Random.Range(0.6f, 0.85f) + Vector3.up * (-0.5f + Random.Range(0f, 0.15f));       // 밑은 좁고 울퉁불퉁
            }
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t0 = new List<int>();
            var t1 = new List<int>();
            void Tri(List<int> l, int a, int b, int c, Vector3 hint)
            {
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), hint) < 0f) { int s = b; b = c; c = s; }
                l.Add(a); l.Add(b); l.Add(c);
            }
            // 윗면: 가운데(살짝 볼록) · 가운데 고리 · 가장자리 (꼭짓점 공유 → 부드러운 명암)
            int c0 = v.Count;
            v.Add(new Vector3(Random.Range(-0.05f, 0.05f), 0.5f + 0.04f, Random.Range(-0.05f, 0.05f)));
            int r1 = v.Count;
            for (int i = 0; i < n; i++) v.Add(new Vector3(top[i].x * 0.55f, 0.5f + Random.Range(-0.02f, 0.04f), top[i].z * 0.55f));
            int r2 = v.Count;
            for (int i = 0; i < n; i++) v.Add(top[i]);
            for (int i = c0; i < v.Count; i++) uv.Add(new Vector2(v[i].x + 0.5f, v[i].z + 0.5f));
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Tri(t0, c0, r1 + i, r1 + j, Vector3.up);
                Tri(t0, r1 + i, r2 + i, r2 + j, Vector3.up);
                Tri(t0, r1 + i, r2 + j, r1 + j, Vector3.up);
            }
            // 옆면 두 단 (면마다 꼭짓점 따로 → 깨진 단면처럼 각진 명암) · UV u = 둘레 길이 · v = 높이
            float per = 0f;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 outw = ((top[i] + top[j]) * 0.5f);
                outw.y = 0f;
                float len = Vector3.Distance(new Vector3(top[i].x, 0f, top[i].z), new Vector3(top[j].x, 0f, top[j].z));
                Vector3[][] rows = { new[] { top[i], top[j] }, new[] { mid[i], mid[j] }, new[] { bot[i], bot[j] } };
                for (int k = 0; k < 2; k++)
                {
                    int b0 = v.Count;
                    v.Add(rows[k][0]); v.Add(rows[k][1]); v.Add(rows[k + 1][1]); v.Add(rows[k + 1][0]);
                    uv.Add(new Vector2(per, rows[k][0].y + 0.5f)); uv.Add(new Vector2(per + len, rows[k][1].y + 0.5f));
                    uv.Add(new Vector2(per + len, rows[k + 1][1].y + 0.5f)); uv.Add(new Vector2(per, rows[k + 1][0].y + 0.5f));
                    Tri(t1, b0, b0 + 1, b0 + 2, outw);
                    Tri(t1, b0, b0 + 2, b0 + 3, outw);
                }
                per += len;
            }
            // 밑면
            int bc = v.Count;
            v.Add(new Vector3(0f, -0.5f, 0f));
            uv.Add(new Vector2(0.5f, 0.5f));
            int br = v.Count;
            for (int i = 0; i < n; i++) { v.Add(bot[i]); uv.Add(new Vector2(bot[i].x + 0.5f, bot[i].z + 0.5f)); }
            for (int i = 0; i < n; i++) Tri(t1, bc, br + i, br + (i + 1) % n, Vector3.down);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(t0, 0);
            mesh.SetTriangles(t1, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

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
            Material m = Make(Resources.Load<Texture2D>("Debris/ice_cracks_pixel"), 0.18f, 0.78f, new Color(1f, 0.86f, 0.84f), 0.05f);   // v087 덜 밝게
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
            chunkMat = Make(src, 0f, 0.7f, new Color(1f, 0.82f, 0.82f), 0.15f);         // 트리톤 지각 (분홍빛) · v087 덜 밝게 (0.85 → 0.7)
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
                return ToonShading.Toonify(m);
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
            return ToonShading.Toonify(m);   // v089 정거장과 같은 세 단계 명암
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
            mesh.RecalculateTangents();   // v076 트리톤 파편 법선 맵용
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
