using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v037 사용자 블렌더 모델 공통 (ArtSource/Blend/blend_export.py가 만든 JSON): 재질 · 메시
    //  - 재질은 블렌더 재질 이름 키워드로 정한 kind + 바탕색(col, sRGB)
    //    함선: Hull.Skin 이름(정거장 텍스처, 1px = 5cm로 반복, 색을 곱함) · glowBlue/glowOrange(육각 분사구 + 발광 맵, 면에 한 장) · dark(색만)
    //    총: metal(우주복 금속 텍스처) · poly(우주복 실리콘) · gold(금속 금색) · lens(반짝이는 렌즈, 은은한 발광) · glow(발광) · dark
    //  - UV는 미터 단위 박스 투영 → 재질의 텍스처 한 장 크기로 나눔
    //  - v043 큰 함선·주인공 기체: Ships/Tex 판재 텍스처 (밉맵 + 3선형 → 멀리선 매끈, 가까이선 판 이음·해치)
    //    panelLight·panelDark 8m 한 장 · panelBand 4m (EN06) · toon 4m 일러스트풍(그늘을 밝힘) · glass 캐노피 유리 (HERO01)
    //  - v047 atlas: 사용자가 그린 아틀라스 한 장(tex = Ships/Tex/<이름>, 발광 맵 <이름>_emi)을 블렌더 UV 그대로 (나누기·오프셋 없음)
    //    작은 도트 아틀라스(HERO01)는 점 필터, 1024px 이상(EN06)은 3선형 + 밉
    //  - v082 ms_<이름>: 모함 EXODUS 판재 (사용자 아틀라스 칸을 떼어 낸 반복 텍스처 Ships/Tex/ms_*.png, exodus_tex.py)
    //    1px = MsPx(약 4.6cm, 정거장 5cm와 비슷) · 점 필터 · 한 장 크기 = 그림 크기 × MsPx
    //    v083 ms_int_floor/wall/ceil = 방 안쪽 면 (정거장 격납고 실내 텍스처 복사본) · window = 반투명 창 유리
    public static class ArtModel
    {
        [System.Serializable] public class MatJ { public string name, kind, tex; public float[] col; public float emi; }   // tex: v047 atlas 텍스처 이름
        [System.Serializable] public class SubJ { public int m; public int[] t; }
        [System.Serializable] public class MeshJ { public string name, role; public float[] pos, v, n, uv; public SubJ[] subs; }   // role: v039 총 부품

        public const float GunTile = 0.2f;   // 총 질감 한 장 = 20cm (64px → 3mm/px)
        public const float MsPx = 46.875f / 1024f;   // v082 모함 판재 1px (m): 사용자 아틀라스 한 칸(1024px) = 블렌더 6.25 × 7.5배
        public static readonly Color HeatColor = new Color(1f, 0.42f, 0.12f);   // v039 heat: 달궈진 금속 (발광은 처음엔 꺼짐, 쓰는 쪽이 켬)

        private struct Built { public Mesh Mesh; public Material[] Mats; }
        private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        public static bool NoToon;   // v089b 모함 EXODUS: 툰 안 함 (안은 방 조명으로 밝힘 · 툰의 해왕성 반사광이 실내를 푸르게 물들였음)
        private static readonly Dictionary<string, Built> built = new Dictionary<string, Built>();
        private static readonly Dictionary<Material, Vector2> tiles = new Dictionary<Material, Vector2>();   // v043 재질 → 텍스처 한 장 크기 (판재 잔해 UV)
        private static readonly Dictionary<string, Texture2D> panelTex = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { mats.Clear(); built.Clear(); tiles.Clear(); panelTex.Clear(); }

        // v043 판재 텍스처 (파일, 한 장 크기 m)
        private static bool Panel(string kind, out string file, out float size)
        {
            if (kind != null && kind.StartsWith("ms_")) { file = kind; size = -1f; return true; }   // v082 모함 판재 (크기는 그림에서)
            switch (kind)
            {
                case "panelLight": file = "panel_light"; size = 8f; return true;
                case "panelDark": file = "panel_dark"; size = 8f; return true;
                case "panelBand": file = "panel_band"; size = 4f; return true;
                case "toon": file = "hero_smooth"; size = 4f; return true;
                case "craftPanel": file = "craft_panel"; size = 64f * Hull.Px; return true;   // v114 함재기 F11·F15 판 무늬 (정거장 외벽 말투 · 1px = 5cm · 색은 재질 색으로 · station_kit.py)
            }
            file = null; size = 1f;
            return false;
        }

        private static Texture2D PanelTex(string file)
        {
            if (panelTex.TryGetValue(file, out Texture2D t) && t != null) return t;
            t = Resources.Load<Texture2D>("Ships/Tex/" + file);
            bool atlas = file.EndsWith("_atlas") || file.EndsWith("_atlas_emi");
            if (t != null && atlas && t.width >= 1024) { t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Point; t.anisoLevel = 0; t.mipMapBias = -0.3f; }   // v047 큰 그림 아틀라스(EN06 2048px) · v089 PS1 통일: 점 필터 (밉은 가까운 단계 하나)
            else if (t != null && atlas) { t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Point; t.anisoLevel = 0; t.mipMapBias = -0.5f; }   // v047 작은 도트 아틀라스(HERO01 512px): 도트 그대로
            else if (t != null && (file.StartsWith("mt_") || file.StartsWith("ms_"))) { t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Point; t.anisoLevel = 0; }   // v082 모함 판재(ms_)도   // v058 유인 포탑: 정거장 밀도(1px = 5cm) 도트 그대로 (정거장 벽과 같은 점 필터)
            else if (t != null) { t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Point; t.anisoLevel = 0; t.mipMapBias = -0.6f; }   // v046 멀리서도 판 무늬가 덜 뭉개지게 (한 단계 고운 밉 쪽으로) · v089 점 필터
            panelTex[file] = t;
            return t;
        }

        // v043 재질의 텍스처 한 장 크기 (m). 이 클래스가 만든 재질이 아니면 바탕 텍스처 × 정거장 밀도(1px = 5cm)
        public static Vector2 TileOf(Material m)
        {
            if (m == null) return Vector2.one * 4f;
            if (tiles.TryGetValue(m, out Vector2 t)) return t;
            Texture bt = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            return bt != null ? new Vector2(bt.width * Hull.Px, bt.height * Hull.Px) : Vector2.one * 4f;
        }

        // v082 모함 판재 한 장 크기 (m) = 그림 크기 × MsPx
        private static Vector2 MsTile(string file)
        {
            Texture2D t = PanelTex(file);
            return t != null ? new Vector2(t.width, t.height) * MsPx : Vector2.one * 46.875f;
        }

        public static Color Col(MatJ m) => m != null && m.col != null && m.col.Length >= 3 ? new Color(m.col[0], m.col[1], m.col[2]) : new Color(0.6f, 0.62f, 0.66f);

        private static Texture2D SuitTex(string file)
        {
            Texture2D t = Resources.Load<Texture2D>("Player/" + file);
            if (t != null) { t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Repeat; }
            return t;
        }

        // 재질 + UV를 나눌 텍스처 한 장 크기(미터). fit = 면 묶음에 텍스처를 한 장으로 맞춤 (분사구 불빛)
        public static readonly Color TurretTint = new Color(0.85f, 0.86f, 0.87f);
        public static Material Mat(MatJ j, out Vector2 tile, out bool fit)
        {
            string kind = j != null && j.kind != null ? j.kind : "dark";
            Color c = Col(j);
            tile = Vector2.one;
            fit = kind == "glowBlue" || kind == "glowOrange";
            bool panel = Panel(kind, out string pfile, out float psize);
            Hull.Skin skin = Hull.Skin.ExtArmor;
            bool isSkin = !fit && !panel && System.Enum.TryParse(kind, out skin);
            Texture2D st = isSkin ? Hull.Tex(skin) : null;
            if (st != null) tile = new Vector2(st.width * Hull.Px, st.height * Hull.Px);
            else if (panel) tile = psize > 0f ? Vector2.one * psize : MsTile(pfile);
            else if (kind == "metal" || kind == "poly" || kind == "heat") tile = Vector2.one * GunTile;
            else if (kind == "atlas") tile = Vector2.one * 24f;   // v047 UV는 그대로 씀 · 판재 잔해(ShardFx.Plates)만 이 크기로 아틀라스 한 귀퉁이를 붙임

            string key = kind + "_" + ColorUtility.ToHtmlStringRGB(c) + "_" + (j != null ? j.emi : 0f).ToString("0.0") + (kind == "atlas" && j != null ? "_" + j.tex : "") + (NoToon ? "_lit" : "");
            if (mats.TryGetValue(key, out Material m) && m != null) return m;
            if (kind == "atlas")
            {
                // v047 아틀라스: 색은 흰색(텍스처 그대로) · 발광 맵이 있으면 분사구 등만 빛남
                string tn = j != null && !string.IsNullOrEmpty(j.tex) ? j.tex : "hero_atlas";
                // v059 유인 포탑·보조 모듈: 너무 하얘 정거장과 따로 놂 → 색을 곱해 톤 다운 (정거장 외벽 재질 ×0.9 · 매끈함 0.1과 비슷하게) + 덜 번들거리게
                bool turret = tn.StartsWith("mt_") || tn.StartsWith("aux_") || tn == "hero_atlas";   // v061 주인공 기체도 (아틀라스 색은 retex_hero.py로 정거장 팔레트)
                m = turret ? GB.Lit(TurretTint, 0.1f) : GB.Lit(Color.white, 0.25f);
                Texture2D at = PanelTex(tn);
                if (at != null) m.SetTexture("_BaseMap", at);
                Texture2D et = PanelTex(tn + "_emi");
                if (et != null) { Emit(m, Color.white * 2.2f); m.SetTexture("_EmissionMap", et); }
            }
            else if (panel)
            {
                // 판재: 바탕색 × 흰 판재 텍스처. toon(주인공 기체)은 조금 매끈하게 + 바탕색 발광으로 그늘을 밝혀 일러스트처럼 평평하게
                bool toon = kind == "toon";
                m = GB.Lit(c, toon ? 0.32f : 0.14f);
                Texture2D pt = PanelTex(pfile);
                if (pt != null) m.SetTexture("_BaseMap", pt);
                if (toon) Emit(m, c * 0.22f);
            }
            else if (kind == "visor")
            {
                // v060 유인 포탑 캐노피 = 우주인 헬멧 바이저 금박 (PlayerModel "gold"와 같은 값): 금속성 + 매끈 + 은은한 금빛 발광
                // v069 더 금속성으로: 완전 금속 + 거울처럼 매끈 (태양 반사가 날카롭게) · 발광은 그늘에서 까매지지 않을 만큼만
                // v071 그래도 무광 노랑으로 보였음 (비출 환경이 없어서) → 포탑에 반사 프로브(GlossProbe) · 금빛을 조금 옅게(비친 풍경이 보이게) · 발광은 줄여 반사가 주인공
                m = GB.Lit(new Color(1f, 0.82f, 0.48f), 0.93f);
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_SpecularHighlights", 1f);
                m.SetFloat("_EnvironmentReflections", 1f);
                Emit(m, new Color(0.1f, 0.065f, 0.015f));
            }
            else if (kind == "canopy")
                m = GB.AlphaUnlit(Texture2D.whiteTexture, new Color(0.62f, 0.78f, 0.88f, 0.2f));   // v204 대형 포탑 캐노피: 옅은 푸른 막 (노란 색 없음)
            else if (kind == "glass")
            {
                m = GB.Lit(c, 0.9f);
                m.SetFloat("_Metallic", 0.35f);
                Emit(m, c * 0.35f);
            }
            else if (isSkin)
            {
                m = GB.Lit(c, 0.1f);
                if (st != null) m.SetTexture("_BaseMap", st);
            }
            else if (fit)
            {
                m = GB.Lit(Color.white, 0.2f);
                Texture2D bt = Hull.Tex(Hull.Skin.HexNozzle);
                if (bt != null) m.SetTexture("_BaseMap", bt);
                Emit(m, Color.white * 2f);
                Texture2D et = Hull.Tex(kind == "glowBlue" ? Hull.Skin.NozzleGlowBlue : Hull.Skin.NozzleGlowOrange);
                if (et != null) m.SetTexture("_EmissionMap", et);
            }
            else if (kind == "metal" || kind == "poly" || kind == "heat")
            {
                m = GB.Lit(c, kind == "poly" ? 0.12f : 0.4f);
                if (kind != "poly") m.SetFloat("_Metallic", kind == "heat" ? 0.5f : 0.25f);
                if (kind == "heat") Emit(m, Color.black);   // v039 발광 켜 둠 (밝기는 Emitter가 조절)
                Texture2D t = SuitTex(kind == "poly" ? "spacesuit_silicone_white_64x64" : "spacesuit_metal_white_64x64");
                if (t != null) m.SetTexture("_BaseMap", t);
            }
            else if (kind == "gold")
            {
                m = GB.Lit(c, 0.78f);
                m.SetFloat("_Metallic", 0.85f);
                Emit(m, c * 0.25f);   // 어두운 곳에서도 금빛이 죽지 않게 (바이저와 같은 방식)
            }
            else if (kind == "lens")
            {
                m = GB.Lit(c, 0.9f);
                Emit(m, c * 0.6f);
            }
            else if (kind == "glow")
            {
                m = GB.Lit(c, 0.3f);
                Emit(m, c * 1.5f);
            }
            else if (kind == "window")
            {
                // v083 함교 창 유리 (사용자 MAT_EXODUS_BridgeGlass: 짙은 청록 · 알파 0.28): 반투명 · 빛 안 받음 · 양면
                m = GB.AlphaUnlit(Texture2D.whiteTexture, new Color(c.r, c.g, c.b, 0.3f));
            }
            else m = GB.Lit(c, 0.2f);
            if (!NoToon && kind != "visor" && kind != "glass" && kind != "lens" && kind != "canopy") ToonShading.Toonify(m);   // v089 아트 통일: 함선·모함도 정거장과 같은 세 단계 명암 (반사가 주인공인 유리·바이저·렌즈는 Lit 그대로)
            m.name = "Art_" + key;
            mats[key] = m;
            tiles[m] = tile;
            return m;
        }

        private static void Emit(Material m, Color e)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", e);
        }

        // 메시 + 재질 배열 (재질마다 하위 메시). origin = 꼭짓점에서 뺄 자리. 같은 key는 한 번만 만듦
        public static Mesh Build(string key, MeshJ o, MatJ[] mj, Vector3 origin, out Material[] ms)
        {
            if (built.TryGetValue(key, out Built b) && b.Mesh != null) { ms = b.Mats; return b.Mesh; }
            int n = o.v.Length / 3;
            var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(o.v[i * 3], o.v[i * 3 + 1], o.v[i * 3 + 2]) - origin;
                if (o.n != null && o.n.Length >= n * 3) nm[i] = new Vector3(o.n[i * 3], o.n[i * 3 + 1], o.n[i * 3 + 2]);
                if (o.uv != null && o.uv.Length >= n * 2) uv[i] = new Vector2(o.uv[i * 2], o.uv[i * 2 + 1]);
            }
            int subs = o.subs != null ? o.subs.Length : 0;
            ms = new Material[subs];
            // 부품마다 텍스처 시작 자리를 조금 옮김 (같은 모양 부품이 똑같이 보이지 않게, 픽셀 단위)
            int h = Mathf.Abs(key.GetHashCode());
            for (int s = 0; s < subs; s++)
            {
                SubJ sj = o.subs[s];
                MatJ mat = mj != null && sj.m >= 0 && sj.m < mj.Length ? mj[sj.m] : null;
                ms[s] = Mat(mat, out Vector2 tile, out bool fit);
                if (sj.t == null || sj.t.Length == 0) continue;
                if (mat != null && mat.kind == "atlas") continue;   // v047 UV 그대로
                if (fit)
                {
                    Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
                    foreach (int i in sj.t) { lo = Vector2.Min(lo, uv[i]); hi = Vector2.Max(hi, uv[i]); }
                    Vector2 d = Vector2.Max(hi - lo, Vector2.one * 1e-4f);
                    var done = new HashSet<int>();
                    foreach (int i in sj.t) if (done.Add(i)) uv[i] = new Vector2((uv[i].x - lo.x) / d.x, (uv[i].y - lo.y) / d.y);
                }
                else
                {
                    Vector2 off = new Vector2((h % 64) / 64f, ((h / 64) % 16) / 16f);
                    var done = new HashSet<int>();
                    foreach (int i in sj.t) if (done.Add(i)) uv[i] = new Vector2(uv[i].x / tile.x, uv[i].y / tile.y) + off;
                }
            }
            var mesh = new Mesh { name = "Art_" + key };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v; mesh.normals = nm; mesh.uv = uv;
            mesh.subMeshCount = subs;
            for (int s = 0; s < subs; s++) mesh.SetTriangles(o.subs[s].t ?? new int[0], s);
            mesh.RecalculateBounds();
            built[key] = new Built { Mesh = mesh, Mats = ms };
            return mesh;
        }
    }

    // v037 함선 모델 (Resources/Ships/{코드}.json): 블렌더 오브젝트 하나 = 부품 하나(렌더러 하나, 회전 없음, 자리 = 부품 가운데)
    //  → 부서질 때 부품 단위로 흩어짐. 콜라이더·약점은 Enemies 쪽에서 부품 이름으로 정함. 파일이 없으면 null (예전 상자 모델)
    public static class ShipModel
    {
        [System.Serializable] private class ModelJ { public float[] size; public ArtModel.MatJ[] mats; public ArtModel.MeshJ[] parts; }
        private static readonly Dictionary<string, ModelJ> models = new Dictionary<string, ModelJ>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { models.Clear(); }

        private static ModelJ Load(string code)
        {
            if (models.TryGetValue(code, out ModelJ j)) return j;
            TextAsset ta = Resources.Load<TextAsset>("Ships/" + code);
            j = ta != null ? JsonUtility.FromJson<ModelJ>(ta.text) : null;
            if (j != null && (j.parts == null || j.parts.Length == 0)) j = null;
            models[code] = j;
            return j;
        }

        // v095 모델 크기 (폭 · 높이 · 길이, 뿌리 = 가운데)
        public static Vector3 Size(string code)
        {
            ModelJ j = Load(code);
            return j != null && j.size != null && j.size.Length >= 3 ? new Vector3(j.size[0], j.size[1], j.size[2]) : Vector3.one * 4f;
        }

        public static List<GameObject> Build(string code, Transform parent)
        {
            ModelJ j = Load(code);
            if (j == null) return null;
            var list = new List<GameObject>(j.parts.Length);
            foreach (ArtModel.MeshJ p in j.parts)
            {
                if (p.v == null || p.v.Length < 9) continue;
                Mesh mesh = ArtModel.Build(code + "/" + p.name, p, j.mats, Vector3.zero, out Material[] ms);
                var go = new GameObject(p.name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = p.pos != null && p.pos.Length >= 3 ? new Vector3(p.pos[0], p.pos[1], p.pos[2]) : Vector3.zero;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = ms;
                list.Add(go);
            }
            return list;
        }
    }
}
