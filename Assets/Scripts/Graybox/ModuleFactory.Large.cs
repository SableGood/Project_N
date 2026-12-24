using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v064 대형 모듈 3종 — 격납고와 같은 크기(기둥 3m + 팔각 칸 폭 20 · 높이 10 · 길이 22m) · 같은 겉 판·마디 고리, 종류마다 겉 장식으로 구별
    //  전술 무기고: 앞쪽 5m를 파낸 정비 칸 (녹색 등 · 무기 거치대 · 보급대 · 보급 표지) · 옆 사물함 · 지붕 화물 상자와 기중기
    //  궤도 위상 방벽: 앞을 막은 판 + 가운데 파란 창 · 지붕 발생기 탑(받침 · 코일 셋 · 첨탑 · 구슬) · 모서리 축전 기둥 넷 · 옆 방열 날개
    //  무인 드론 출격 베이: 앞 출격문 · 지붕 발진 갑판 (드론 받침 다섯 · 사출 레일 유도등 두 줄) · 뒤 안테나 · 옆 점검구
    //  로컬 틀(격납고와 같음): 몸체 = +Z로 22m · 지붕 = +Y. v069 세움: +Z = 세상 위 · +Y(지붕) = 정거장 쪽 (PlaceUpright) → 방벽 발생기·드론 갑판은 앞면(z1)으로 옮김
    public static partial class ModuleFactory
    {
        public struct LargeRig
        {
            public Transform root, emitter, kiosk, holo;
            public Vector3[] racks;       // 드론 받침 (뿌리 로컬)
            public Renderer[] lamps;      // 맥동하는 등 (방벽 코일 · 무기고 보급 표지 · 드론 베이 안테나)
            public Renderer[] guide;      // 드론 사출 레일 유도등
            public Vector3 mouth;
        }

        public static readonly Color ArmoryCol = new Color(0.4f, 1f, 0.5f), DomeCol = new Color(0.4f, 0.72f, 1f), DroneCol = new Color(0.88f, 1f, 0.38f);
        private static readonly Dictionary<Color, Material> largeGlow = new Dictionary<Color, Material>();

        private static Material LargeGlow(Color c, float k = 2f)
        {
            if (largeGlow.TryGetValue(c, out Material m) && m != null) return m;
            m = GB.Glow(c, k);
            largeGlow[c] = m;
            return m;
        }

        // 발광 부품 (모듈 색 덧칠에서 뺌)
        private static GameObject LampPart(Transform parent, string name, Vector3 pos, Vector3 size, Material m, Vector3 euler = default, PrimitiveType type = PrimitiveType.Cube)
        {
            GameObject g = GB.Prim(type, name, parent, pos, size, m, euler, false);
            g.AddComponent<NoTint>();
            return g;
        }

        // 공통 겉 껍데기: 기둥 + 팔각 칸 (바닥·지붕·옆벽·깎은 면 = 콜라이더) + 마디 고리 넷 (입구 고리 = 종류 색 등) + 마디 위 옆 경고 띠
        private static Transform LargeShell(Transform t, ModuleSlot slot, string name, Material lamp)
        {
            CmdMats();
            Transform h = new GameObject(name).transform;
            h.SetParent(t, false);
            PlaceUpright(h, slot);   // v069 세움
            Color white = new Color(0.9f, 0.92f, 0.94f), grey = new Color(0.56f, 0.6f, 0.66f), ringTint = new Color(0.36f, 0.39f, 0.41f);
            if (hangarStripe == null) hangarStripe = StripeMat(new Color32(211, 158, 66, 255), "HangarStripes");

            var pm = new Material[10];
            for (int k = 0; k < 8; k++) pm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.PanelJunction : Hull.Skin.Bolted);
            pm[8] = pm[9] = Hull.Mat(Hull.Skin.Radial);
            UprightPillar(h, pm);

            float z0 = HangarPillar, zc = z0 + HangarLen * 0.5f, z1 = z0 + HangarLen, seg = HangarLen / 3f;
            float hw = HangarW * 0.5f, hh = HangarH * 0.5f, wall = 0.6f, ch = HangarChamfer, inH = HangarH - ch * 2f, cl = ch * 1.4142f;
            Vector2[] oct = HangarOct(hw, hh, ch);
            HangarSolid(h, "Floor", new Vector3(0f, -hh + wall * 0.5f, zc), new Vector3(HangarW - ch * 2f, wall, HangarLen), Hull.Skin.Bolted, grey);
            HangarSolid(h, "Roof", new Vector3(0f, hh - wall * 0.5f, zc), new Vector3(HangarW - ch * 2f, wall, HangarLen), Hull.Skin.ExtArmor, white);
            for (int s = -1; s <= 1; s += 2)
            {
                HangarSolid(h, "Wall", new Vector3(s * (hw - wall * 0.5f), 0f, zc), new Vector3(wall, inH, HangarLen), Hull.Skin.ExtArmor, white);
                for (int v = -1; v <= 1; v += 2)
                {
                    Vector2 cn = new Vector2(s * (hw - ch * 0.5f), v * (hh - ch * 0.5f)) - new Vector2(s, v) * (wall * 0.3536f);
                    HangarSolid(h, "Chamfer", new Vector3(cn.x, cn.y, zc), new Vector3(cl + wall * 0.4f, wall, HangarLen - 0.12f), Hull.Skin.ExtArmor, white, new Vector3(0f, 0f, -s * v * 45f));
                }
            }
            OctPlate(h, "Back", z0 + 0.35f, HangarOct(hw - 0.3f, hh - 0.3f, ch), 0.5f, Hull.Skin.Locker, grey);   // 뒤 막음 (기둥 쪽)
            HangarRing(h, z0 + 0.4f, 0.9f, oct, wall, ringTint, lamp, false);
            HangarRing(h, z0 + seg, 0.9f, oct, wall, ringTint, lamp, false);
            HangarRing(h, z0 + seg * 2f, 0.9f, oct, wall, ringTint, lamp, false);
            HangarRing(h, z1 - 0.65f, 1.4f, oct, wall, ringTint, lamp, true);
            for (int i = 0; i < 3; i++)
            {
                float za = z0 + seg * i + 0.9f, zb = z0 + seg * (i + 1) - 0.9f;
                for (int s = -1; s <= 1; s += 2)
                    TiledPart(h, "HazardBand", new Vector3(s * (hw + 0.04f), hh - ch - 0.55f, (za + zb) * 0.5f), new Vector3(0.08f, 0.8f, zb - za), hangarStripe, 0.8f);
            }
            return h;
        }

        // ── v069 대형 모듈 세우기 ──
        //  예전: 자리 축(+Z)으로 22m 눕혀 뻗음 · 이제: 길이(로컬 +Z) = 세상 위, 지붕(로컬 +Y) = 정거장 쪽. 기둥은 지붕 가운데 → 자리 안쪽 끝 (5m)
        //  로컬 틀은 그대로라 몸체 만드는 코드는 바뀌지 않음 · 앞면(z1)이 하늘을 봄 (격납고 입구·드론 갑판·방벽 발생기)
        public const float UprightPillarLen = 5f;
        public static float LargeOut => UprightPillarLen + HangarH;   // 자리 안쪽 끝에서 바깥 면까지
        // v121 붙는 높이: 기둥(붐)을 몸체 위 끝 가까이에 → 몸체가 붐 아래로 매달림 (사용자: 가운데가 붙어 위로 11m 솟은 몸체가 사령부 위 대형 포탑 사격각을 가림)
        //  몸체 위 끝 = 붐 가운데 + UprightTopGap (2.6m · 사령부 윗면 4.8m보다 낮음) · 아래로 19.4m
        public const float UprightTopGap = 2.6f;
        public static float UprightAttachZ => HangarPillar + HangarLen - UprightTopGap;            // 기둥이 붙는 몸체 길이 자리 (로컬 z)
        public static float UprightDrop => UprightAttachZ - (HangarPillar + HangarLen * 0.5f);    // 몸체 가운데가 붐보다 이만큼 아래 (8.4m)
        public static void PlaceUpright(Transform h, ModuleSlot slot)
        {
            float hh = HangarH * 0.5f;
            Vector3 ax = slot.Axis;
            ax.y = 0f;
            ax = ax.sqrMagnitude > 1e-4f ? ax.normalized : Vector3.forward;
            h.localRotation = Quaternion.LookRotation(Vector3.up, -ax);
            h.localPosition = slot.InnerEnd + ax * (UprightPillarLen + hh) - Vector3.up * UprightAttachZ;   // v121 예전 = 몸체 가운데(zc)
        }

        public static void UprightPillar(Transform h, Material[] pm)
        {
            float hh = HangarH * 0.5f, za = UprightAttachZ;   // v121 예전 = 몸체 가운데
            Hull.Body("Pillar", h, new Vector3(0f, hh + UprightPillarLen * 0.5f, za), Quaternion.identity, PrismSpec.Make(8, 1.4f, UprightPillarLen, UprightPillarLen / Hull.ModuleLength), pm, true);
            Hull.Band("PillarBand", h, new Vector3(0f, hh + UprightPillarLen * 0.6f, za), Quaternion.identity, PrismSpec.Make(8, 1.46f, 0.14f), whiteBand, false);
            Hull.Band("PillarFoot", h, new Vector3(0f, hh + 0.2f, za), Quaternion.identity, PrismSpec.Make(8, 2.2f, 0.4f), whiteBand, false);
        }

        // 팔각 판 (앞·뒤 면 + 둘레 옆면): 칸의 앞을 막거나 정비 칸 안벽. 정거장 텍스처 밀도로 반복 · 가운데 상자 콜라이더
        private static GameObject OctPlate(Transform parent, string name, float z, Vector2[] oct, float thick, Hull.Skin skin, Color tint)
        {
            Texture2D tex = Hull.Tex(skin);
            float tw = tex != null ? tex.width * Hull.Px : 6.4f, th = tex != null ? tex.height * Hull.Px : 1.6f;
            int n = oct.Length;
            var v = new List<Vector3>();
            var nr = new List<Vector3>();
            var uv = new List<Vector2>();
            var tr = new List<int>();
            for (int f = 0; f < 2; f++)
            {
                float zz = f == 0 ? thick * 0.5f : -thick * 0.5f;
                Vector3 N = f == 0 ? Vector3.forward : Vector3.back;
                int b = v.Count;
                v.Add(new Vector3(0f, 0f, zz)); nr.Add(N); uv.Add(Vector2.zero);
                for (int i = 0; i < n; i++) { v.Add(new Vector3(oct[i].x, oct[i].y, zz)); nr.Add(N); uv.Add(new Vector2(oct[i].x / tw, oct[i].y / th)); }
                for (int i = 0; i < n; i++) Tri(tr, v, b, b + 1 + i, b + 1 + (i + 1) % n, N);
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = oct[i], c = oct[(i + 1) % n], d = c - a;
                Vector3 N = new Vector3(-d.y, d.x, 0f).normalized;
                if (Vector2.Dot(new Vector2(N.x, N.y), (a + c) * 0.5f) < 0f) N = -N;
                int b = v.Count;
                float len = d.magnitude;
                v.Add(new Vector3(a.x, a.y, thick * 0.5f)); v.Add(new Vector3(c.x, c.y, thick * 0.5f));
                v.Add(new Vector3(c.x, c.y, -thick * 0.5f)); v.Add(new Vector3(a.x, a.y, -thick * 0.5f));
                for (int q = 0; q < 4; q++) nr.Add(N);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(len / tw, 0f)); uv.Add(new Vector2(len / tw, thick / th)); uv.Add(new Vector2(0f, thick / th));
                Tri(tr, v, b, b + 1, b + 2, N);
                Tri(tr, v, b, b + 2, b + 3, N);
            }
            var mesh = new Mesh { name = "OctPlate_" + name };
            mesh.SetVertices(v);
            mesh.SetNormals(nr);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tr, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Enemy.SkinMat(skin, tint);
            float w = 0f, hgt = 0f;
            foreach (Vector2 p in oct) { w = Mathf.Max(w, Mathf.Abs(p.x)); hgt = Mathf.Max(hgt, Mathf.Abs(p.y)); }
            go.AddComponent<BoxCollider>().size = new Vector3(w * 2f - HangarChamfer * 2f, hgt * 2f, thick);
            return go;
        }

        // 삼각형 앞면이 n 쪽을 보게 (Unity 앞면 = Cross(b-a, c-a) 쪽)
        private static void Tri(List<int> tr, List<Vector3> v, int a, int b, int c, Vector3 n)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n) >= 0f) { tr.Add(a); tr.Add(b); tr.Add(c); }
            else { tr.Add(a); tr.Add(c); tr.Add(b); }
        }

        // ── 전술 무기고 ──
        public const float ArmoryBay = 5f;   // 앞쪽 정비 칸 깊이
        // v130 일반 모듈 무기고 갑판 (잘린 몸체 위 · 보조 발전 모듈과 같은 넓이 2.5 × 5.3m): 양끝 무기 사물함 · 가운데 보급대 + 화면 · 위 보급 표지(돌며 맥동)
        private static LargeRig ArmoryDeck(Transform t, Vector3 mount, Vector3 up, Vector3 fwd)
        {
            var r = new LargeRig();
            Material green = LargeGlow(ArmoryCol, 2f);
            Transform h = new GameObject("ArmoryDeck").transform;
            h.SetParent(t, false);
            h.localPosition = mount;
            h.localRotation = Quaternion.LookRotation(fwd, up);
            r.root = h;
            Color white = new Color(0.9f, 0.92f, 0.94f), grey = new Color(0.56f, 0.6f, 0.66f);
            SkinPart(h, "ArmDeckPlate", new Vector3(0f, 0.15f, 0f), new Vector3(2.5f, 0.3f, 5.3f), Hull.Skin.Manifold, grey);
            for (int s = -1; s <= 1; s += 2)
            {
                SkinPart(h, "ArmLocker", new Vector3(0f, 1.2f, s * 1.75f), new Vector3(2.1f, 1.8f, 1.1f), Hull.Skin.Locker, white);
                LampPart(h, "ArmLockerLamp", new Vector3(0f, 2.16f, s * 1.75f), new Vector3(1.7f, 0.1f, 0.12f), green);
                LampPart(h, "ArmEdge", new Vector3(s * 1.15f, 0.32f, 0f), new Vector3(0.12f, 0.04f, 4.9f), green);
            }
            SkinPart(h, "ArmKiosk", new Vector3(0f, 0.9f, 0f), new Vector3(1.3f, 1.2f, 0.8f), Hull.Skin.Manifold, white);
            GameObject scr = LampPart(h, "ArmKioskScreen", new Vector3(0.66f, 1.15f, 0f), new Vector3(0.04f, 0.55f, 0.65f), green);
            r.kiosk = scr.transform;
            Transform holo = new GameObject("Holo").transform;
            holo.SetParent(h, false);
            holo.localPosition = new Vector3(0f, 3.1f, 0f);
            holo.localRotation = Quaternion.Euler(0f, 90f, 0f);
            r.holo = holo;
            Material holoM = LargeGlow(new Color(0.55f, 1f, 0.65f), 2.6f);
            var lamps = new List<Renderer>();
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f;
                Vector3 p = Quaternion.Euler(0f, 0f, a + 30f) * new Vector3(0f, 0.7f, 0f);
                lamps.Add(LampPart(holo, "HoloEdge", p, new Vector3(0.8f, 0.09f, 0.04f), holoM, new Vector3(0f, 0f, a + 30f)).GetComponent<Renderer>());
            }
            lamps.Add(LampPart(holo, "HoloCross", Vector3.zero, new Vector3(0.66f, 0.2f, 0.04f), holoM).GetComponent<Renderer>());
            lamps.Add(LampPart(holo, "HoloCross", Vector3.zero, new Vector3(0.2f, 0.66f, 0.04f), holoM).GetComponent<Renderer>());
            r.lamps = lamps.ToArray();
            var lg = new GameObject("ArmoryLight").AddComponent<Light>();
            lg.transform.SetParent(h, false);
            lg.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            lg.type = LightType.Point;
            lg.color = new Color(0.7f, 1f, 0.78f);
            lg.range = 7f;
            lg.intensity = 1.6f;
            lg.shadows = LightShadows.None;
            return r;
        }

        private static LargeRig ArmoryBody(Transform t, ModuleSlot slot)
        {
            var r = new LargeRig();
            Material green = LargeGlow(ArmoryCol, 2f);
            Transform h = r.root = LargeShell(t, slot, "ArmoryRoot", green);
            Color white = new Color(0.9f, 0.92f, 0.94f), grey = new Color(0.56f, 0.6f, 0.66f);
            float z0 = HangarPillar, zc = z0 + HangarLen * 0.5f, z1 = z0 + HangarLen, seg = HangarLen / 3f;
            float hw = HangarW * 0.5f, hh = HangarH * 0.5f, wall = 0.6f, ch = HangarChamfer, inH = HangarH - ch * 2f, cl = ch * 1.4142f;
            float zb = z1 - ArmoryBay, zm = z1 - ArmoryBay * 0.5f, floorTop = -hh + wall + 0.06f;
            r.mouth = new Vector3(0f, 0f, z1);

            // 정비 칸 안벽 (사물함 판) + 안쪽 마감 (밝은 녹백색)
            OctPlate(h, "BayWall", zb, HangarOct(hw - 0.35f, hh - 0.35f, ch), 0.5f, Hull.Skin.Locker, grey);
            Material wallM = HangarMat("hangar_wall", new Color(0.78f, 1f, 0.86f)), floorM = HangarMat("hangar_floor", new Color(0.8f, 0.95f, 0.86f)), ceilM = HangarMat("hangar_ceil", new Color(0.82f, 1f, 0.9f));
            for (int s = -1; s <= 1; s += 2)
                TiledPart(h, "BayInWall", new Vector3(s * (hw - wall - 0.03f), 0f, zm), new Vector3(0.06f, inH, ArmoryBay - 0.4f), wallM, inH);
            TiledPart(h, "BayFloor", new Vector3(0f, floorTop - 0.03f, zm), new Vector3(HangarW - ch * 2f, 0.06f, ArmoryBay - 0.4f), floorM, 3.2f);
            TiledPart(h, "BayCeil", new Vector3(0f, hh - wall - 0.03f, zm), new Vector3(HangarW - ch * 2f, 0.06f, ArmoryBay - 0.4f), ceilM, 3.2f);
            for (int s = -1; s <= 1; s += 2)
                for (int v = -1; v <= 1; v += 2)
                {
                    Vector2 cn = new Vector2(s * (hw - ch * 0.5f), v * (hh - ch * 0.5f)) - new Vector2(s, v) * (wall * 0.7071f + 0.03f);
                    TiledPart(h, v < 0 ? "BayChamferHazard" : "BayChamfer", new Vector3(cn.x, cn.y, zm), new Vector3(cl, 0.06f, ArmoryBay - 0.4f), v < 0 ? hangarStripe : ceilM, v < 0 ? 0.8f : 3.2f, new Vector3(0f, 0f, -s * v * 45f));
                }

            // 옆벽 무기 거치대 셋씩 (사물함 + 위 녹색 등) · 바닥 가장자리 녹색 유도 띠
            for (int s = -1; s <= 1; s += 2)
            {
                for (int q = -1; q <= 1; q++)
                {
                    float rz = zm + q * 1.35f;
                    SkinPart(h, "Rack", new Vector3(s * (hw - wall - 0.3f), floorTop + 1.3f, rz), new Vector3(0.5f, 2.6f, 1.05f), Hull.Skin.Locker, white);
                    LampPart(h, "RackLamp", new Vector3(s * (hw - wall - 0.57f), floorTop + 2.75f, rz), new Vector3(0.05f, 0.12f, 0.8f), green);
                }
                LampPart(h, "BayEdge", new Vector3(s * (hw - ch - 0.4f), floorTop + 0.02f, zm), new Vector3(0.22f, 0.04f, ArmoryBay - 0.6f), green);
            }

            // 보급대 (안벽 가운데) + 화면 · 위 보급 표지 (육각 테두리 + 십자, ArmoryModule이 천천히 돌리며 맥동)
            SkinPart(h, "Kiosk", new Vector3(0f, floorTop + 1.25f, zb + 0.85f), new Vector3(3.2f, 2.5f, 1.2f), Hull.Skin.Manifold, white);
            GameObject scr = LampPart(h, "KioskScreen", new Vector3(0f, floorTop + 1.85f, zb + 1.47f), new Vector3(2.4f, 1.1f, 0.04f), green);
            r.kiosk = scr.transform;
            Transform holo = new GameObject("Holo").transform;
            holo.SetParent(h, false);
            holo.localPosition = new Vector3(0f, floorTop + 5.2f, zb + 0.9f);
            r.holo = holo;
            Material holoM = LargeGlow(new Color(0.55f, 1f, 0.65f), 2.6f);
            var lamps = new List<Renderer>();
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f;
                Vector3 p = Quaternion.Euler(0f, 0f, a + 30f) * new Vector3(0f, 1.15f, 0f);
                lamps.Add(LampPart(holo, "HoloEdge", p, new Vector3(1.33f, 0.12f, 0.04f), holoM, new Vector3(0f, 0f, a + 30f)).GetComponent<Renderer>());
            }
            lamps.Add(LampPart(holo, "HoloCross", Vector3.zero, new Vector3(1.1f, 0.3f, 0.04f), holoM).GetComponent<Renderer>());
            lamps.Add(LampPart(holo, "HoloCross", Vector3.zero, new Vector3(0.3f, 1.1f, 0.04f), holoM).GetComponent<Renderer>());
            r.lamps = lamps.ToArray();
            var lg = new GameObject("ArmoryLight").AddComponent<Light>();
            lg.transform.SetParent(h, false);
            lg.transform.localPosition = new Vector3(0f, hh - wall - 1.2f, zm);
            lg.type = LightType.Point;
            lg.color = new Color(0.7f, 1f, 0.78f);
            lg.range = 11f;
            lg.intensity = 2.2f;
            lg.shadows = LightShadows.None;

            // 겉: 마디마다 옆 사물함 줄 + 녹색 등 띠 · 아래 장비함
            for (int i = 0; i < 3; i++)
            {
                float za = z0 + seg * i + 0.9f, zz = z0 + seg * (i + 1) - 0.9f, zmid = (za + zz) * 0.5f;
                for (int s = -1; s <= 1; s += 2)
                {
                    SkinPart(h, "SideLocker", new Vector3(s * (hw + 0.25f), -0.2f, zmid), new Vector3(0.5f, 3.2f, zz - za - 1.2f), Hull.Skin.Locker, white);
                    LampPart(h, "SideLamp", new Vector3(s * (hw + 0.52f), 1.55f, zmid), new Vector3(0.05f, 0.14f, zz - za - 1.5f), green);
                    SkinPart(h, "Equip", new Vector3(s * (hw + 0.42f), -hh + ch + 0.6f, zmid), new Vector3(0.84f, 1.0f, 2.0f), Hull.Skin.Manifold, grey);
                }
            }
            // 지붕: 화물 상자 넷 · 기중기 (기둥 + 팔 + 갈고리) · 녹색 비콘
            for (int s = -1; s <= 1; s += 2)
            {
                SkinPart(h, "Crate", new Vector3(s * 3.4f, hh + 1.1f, zc - 2.5f), new Vector3(3.4f, 2.2f, 6.2f), Hull.Skin.Cargo, white);
                SkinPart(h, "CrateS", new Vector3(s * 3.6f, hh + 0.8f, z0 + 3.2f), new Vector3(3f, 1.6f, 3.2f), Hull.Skin.Cargo, new Color(0.78f, 0.8f, 0.82f));
            }
            // v121 기둥이 위 끝으로 옮겨 가 기중기는 그 아래(예전 기둥 자리 쪽)로 · 기중기 끝이 위(하늘)를 봄
            float zk = zc - 5f;
            SkinPart(h, "CranePost", new Vector3(0f, hh + 1.7f, zk), new Vector3(0.6f, 3.4f, 0.6f), Hull.Skin.Hazard, white);
            SkinPart(h, "CraneBoom", new Vector3(0f, hh + 3.55f, zk + 1.7f), new Vector3(0.45f, 0.45f, 5.4f), Hull.Skin.Hazard, white);
            GB.Prim(PrimitiveType.Cube, "CraneCable", h, new Vector3(0f, hh + 2.6f, zk + 4f), new Vector3(0.06f, 1.9f, 0.06f), GB.Lit(new Color(0.2f, 0.2f, 0.22f), 0.3f), default, false);
            SkinPart(h, "CraneHook", new Vector3(0f, hh + 1.55f, zk + 4f), new Vector3(0.7f, 0.3f, 0.7f), Hull.Skin.PanelJunction, grey);
            LampPart(h, "Beacon", new Vector3(0f, hh + 3.95f, zk), new Vector3(0.35f, 0.35f, 0.35f), green);
            return r;
        }

        // ── 궤도 위상 방벽 ──
        private static LargeRig DomeBody(Transform t, ModuleSlot slot)
        {
            var r = new LargeRig();
            Material blue = LargeGlow(DomeCol, 2.2f);
            Transform h = r.root = LargeShell(t, slot, "DomeRoot", blue);
            Color white = new Color(0.9f, 0.92f, 0.94f), grey = new Color(0.56f, 0.6f, 0.66f), dark = new Color(0.3f, 0.32f, 0.36f);
            float z0 = HangarPillar, zc = z0 + HangarLen * 0.5f, z1 = z0 + HangarLen, seg = HangarLen / 3f;
            float hw = HangarW * 0.5f, hh = HangarH * 0.5f, ch = HangarChamfer;
            var lamps = new List<Renderer>();
            Material coil = GB.Glow(DomeCol, 2.4f);   // 모듈마다 (맥동)

            // 앞 막음 (v069 세운 뒤 하늘을 보는 면)
            OctPlate(h, "Front", z1 - 0.7f, HangarOct(hw - 0.3f, hh - 0.3f, ch), 0.5f, Hull.Skin.Bolted, white);
            Quaternion up = Quaternion.Euler(90f, 0f, 0f);   // 각기둥 축(로컬 Y) → 로컬 +Z (= 세상 위)
            float zf = z1 - 0.45f;                            // 앞면 바깥

            // 발생기 탑 (v069 지붕 → 앞면): 받침 → 코일 셋 (위로 갈수록 가늘게) → 첨탑 → 구슬
            var dm = new Material[10];
            for (int k = 0; k < 8; k++) dm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.Hazard : Hull.Skin.Bolted);
            dm[8] = dm[9] = Hull.Mat(Hull.Skin.Radial);
            Hull.Body("EmitterBase", h, new Vector3(0f, 0f, zf + 0.75f), up, PrismSpec.Make(8, 4f, 1.5f), dm, true);
            var cm = new Material[10];
            for (int k = 0; k < 10; k++) cm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.PanelJunction : Hull.Skin.Manifold);
            float y = zf + 1.5f;
            for (int i = 0; i < 3; i++)
            {
                float core = 2.2f - i * 0.35f;
                Hull.Body("Coil", h, new Vector3(0f, 0f, y + 0.7f), up, PrismSpec.Make(8, core, 1.4f), cm, true);
                GameObject ring = Hull.Band("CoilGlow", h, new Vector3(0f, 0f, y + 0.7f), up, PrismSpec.Make(8, core + 0.35f, 0.5f), coil, false);
                ring.AddComponent<NoTint>();
                lamps.Add(ring.GetComponent<Renderer>());
                y += 1.4f;
                if (i < 2)
                {
                    Hull.Body("CoilGap", h, new Vector3(0f, 0f, y + 0.15f), up, PrismSpec.Make(8, core - 0.5f, 0.3f), cm, false);
                    y += 0.3f;
                }
            }
            Hull.Body("Spire", h, new Vector3(0f, 0f, y + 2.2f), up, PrismSpec.Make(8, 0.7f, 4.4f), cm, true);
            y += 4.4f;
            GameObject orb = LampPart(h, "EmitterOrb", new Vector3(0f, 0f, y + 0.8f), new Vector3(1.7f, 1.7f, 1.7f), coil, default, PrimitiveType.Sphere);
            lamps.Add(orb.GetComponent<Renderer>());
            r.emitter = orb.transform;
            r.mouth = new Vector3(0f, 0f, y + 0.8f);

            // 앞면 모서리 축전 기둥 넷 (끝에 파란 띠) + 받침으로 가는 도관
            var pmats = new Material[8];
            for (int k = 0; k < 8; k++) pmats[k] = Hull.Mat(k < 6 ? Hull.Skin.Manifold : Hull.Skin.Radial);
            for (int s = -1; s <= 1; s += 2)
                for (int q = -1; q <= 1; q += 2)
                {
                    Vector3 p = new Vector3(s * 6.6f, q * 2.3f, zf + 1.6f);
                    Hull.Body("Capacitor", h, p, up, PrismSpec.Make(6, 0.6f, 3.2f), pmats, true);
                    GameObject band = Hull.Band("CapGlow", h, p + Vector3.forward * 1.2f, up, PrismSpec.Make(6, 0.66f, 0.3f), coil, false);
                    band.AddComponent<NoTint>();
                    lamps.Add(band.GetComponent<Renderer>());
                    Vector3 a = new Vector3(p.x, p.y, zf + 0.25f), b = new Vector3(0f, 0f, zf + 0.25f);
                    Vector3 d = b - a;
                    float len = d.magnitude - 4.4f;
                    GB.Prim(PrimitiveType.Cube, "Conduit", h, a + d.normalized * (len * 0.5f + 0.4f), new Vector3(0.35f, 0.3f, len), Hull.Mat(Hull.Skin.PanelJunction), Quaternion.LookRotation(d, Vector3.forward).eulerAngles, false);
                }

            // 옆: 방열 날개 둘씩 (가로로 뻗은 판 + 붐) · 파란 등 띠
            for (int s = -1; s <= 1; s += 2)
            {
                for (int q = 0; q < 2; q++)
                {
                    float fz = z0 + seg * (q == 0 ? 0.5f : 2.5f);
                    SkinPart(h, "Fin", new Vector3(s * (hw + 2.6f), 0.6f, fz), new Vector3(4.2f, 0.16f, 5.2f), Hull.Skin.ExtRadiator, white);
                    SkinPart(h, "FinRim", new Vector3(s * (hw + 4.75f), 0.6f, fz), new Vector3(0.2f, 0.26f, 5.3f), Hull.Skin.PanelJunction, grey);
                    GB.Prim(PrimitiveType.Cube, "FinBoom", h, new Vector3(s * (hw + 0.5f), 0.6f, fz), new Vector3(1.0f, 0.35f, 0.35f), Hull.Mat(Hull.Skin.PanelJunction), default, false);
                }
                LampPart(h, "SideGlow", new Vector3(s * (hw + 0.05f), -0.9f, zc), new Vector3(0.06f, 0.14f, HangarLen - 2.5f), blue);
                SkinPart(h, "Equip", new Vector3(s * (hw + 0.42f), -hh + ch + 0.6f, zc), new Vector3(0.84f, 1.0f, 3.4f), Hull.Skin.Manifold, grey);
            }
            r.lamps = lamps.ToArray();
            return r;
        }

        // ── 무인 드론 출격 베이 ──
        public const int DroneRacks = 5;
        private static LargeRig DroneBayBody(Transform t, ModuleSlot slot)
        {
            var r = new LargeRig();
            Material lime = LargeGlow(DroneCol, 2f);
            Transform h = r.root = LargeShell(t, slot, "DroneBayRoot", lime);
            Color white = new Color(0.9f, 0.92f, 0.94f), grey = new Color(0.56f, 0.6f, 0.66f);
            float z0 = HangarPillar, zc = z0 + HangarLen * 0.5f, z1 = z0 + HangarLen, seg = HangarLen / 3f;
            float hw = HangarW * 0.5f, hh = HangarH * 0.5f, ch = HangarChamfer;
            r.mouth = new Vector3(0f, -hh - 0.6f, z1 + 2f);

            // v070 바깥 벽(정거장 반대쪽, 너비 15m × 높이 22m)이 세로 사출 벽: 레일 다섯 줄 · 아래쪽 받침에 드론이 붙어 쉼 → 레일을 따라 위로 튕겨 나감 (캐터펄트)
            //  앞면(하늘)은 막힌 판 + 안테나만
            OctPlate(h, "Front", z1 - 0.7f, HangarOct(hw - 0.3f, hh - 0.3f, ch), 0.5f, Hull.Skin.Bolted, grey);
            float zf = z1 - 0.45f, wy = -hh - 0.06f, flatW = HangarW - ch * 2f - 0.6f;
            SkinPart(h, "LaunchWall", new Vector3(0f, wy, zc), new Vector3(flatW, 0.12f, HangarLen - 0.8f), Hull.Skin.Bolted, new Color(0.36f, 0.39f, 0.44f));
            for (int s = -1; s <= 1; s += 2)
                TiledPart(h, "WallEdge", new Vector3(s * (flatW * 0.5f - 0.3f), wy - 0.1f, zc), new Vector3(0.6f, 0.2f, HangarLen - 0.8f), hangarStripe, 0.8f);
            SkinPart(h, "LaunchLip", new Vector3(0f, -hh - 0.55f, z1 - 0.5f), new Vector3(flatW, 1.0f, 0.8f), Hull.Skin.Hazard, white);
            r.racks = new Vector3[DroneRacks];
            var guide = new List<Renderer>();
            float rackZ = z0 + 3.2f, gap = 2.9f;
            for (int i = 0; i < DroneRacks; i++)
            {
                float rx = (i - (DroneRacks - 1) * 0.5f) * gap;
                for (int s = -1; s <= 1; s += 2)   // 레일 두 가닥
                    SkinPart(h, "Rail", new Vector3(rx + s * 0.85f, wy - 0.22f, (rackZ - 1.2f + z1 - 0.9f) * 0.5f), new Vector3(0.28f, 0.32f, z1 - 0.9f - (rackZ - 1.2f)), Hull.Skin.PanelJunction, grey);
                SkinPart(h, "Cradle", new Vector3(rx, wy - 0.3f, rackZ), new Vector3(2.0f, 0.3f, 2.6f), Hull.Skin.Manifold, grey);
                for (int s = -1; s <= 1; s += 2)
                    LampPart(h, "CradleLamp", new Vector3(rx + s * 1.1f, wy - 0.4f, rackZ), new Vector3(0.18f, 0.5f, 0.18f), lime);
                r.racks[i] = new Vector3(rx, wy - 0.95f, rackZ);
            }
            // 레일 사이 유도등: 높이 줄마다 다섯 (사출 때 아래에서 위로 흐름 · DroneBayModule.Guide는 DroneRacks개씩 한 줄로 봄)
            for (float z = rackZ + 2f; z < z1 - 1.2f; z += 1.5f)
                for (int i = 0; i < DroneRacks; i++)
                {
                    GameObject gl = LampPart(h, "LaunchGuide", new Vector3((i - (DroneRacks - 1) * 0.5f) * gap, wy - 0.12f, z), new Vector3(0.3f, 0.05f, 0.9f), catDimMat());
                    guide.Add(gl.GetComponent<Renderer>());
                }
            r.guide = guide.ToArray();

            // 앞면(하늘) 모서리 안테나 (기둥 + 접시 + 붉은 점멸등)
            SkinPart(h, "Mast", new Vector3(hw - ch - 0.6f, hh - 1.2f, zf + 2.5f), new Vector3(0.35f, 0.35f, 5f), Hull.Skin.PanelJunction, grey);
            GB.Prim(PrimitiveType.Cylinder, "Dish", h, new Vector3(hw - ch - 0.6f, hh - 1.7f, zf + 4.3f), new Vector3(1.8f, 0.06f, 1.8f), Hull.Mat(Hull.Skin.ExtArmor), new Vector3(35f, 0f, 0f), false);
            r.lamps = new[] { LampPart(h, "MastBlink", new Vector3(hw - ch - 0.6f, hh - 1.2f, zf + 5.1f), new Vector3(0.3f, 0.3f, 0.3f), redBlink).GetComponent<Renderer>() };

            // 옆: 마디마다 점검구 둘 (아래 라임 등) · 아래 장비함
            for (int i = 0; i < 3; i++)
            {
                float zmid = z0 + seg * (i + 0.5f);
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int q = -1; q <= 1; q += 2)
                    {
                        SkinPart(h, "Hatch", new Vector3(s * (hw + 0.12f), -0.4f, zmid + q * 1.7f), new Vector3(0.24f, 1.7f, 1.7f), Hull.Skin.PanelHatch, white);
                        LampPart(h, "HatchLamp", new Vector3(s * (hw + 0.26f), -1.45f, zmid + q * 1.7f), new Vector3(0.05f, 0.1f, 1.2f), lime);
                    }
                    SkinPart(h, "Equip", new Vector3(s * (hw + 0.42f), -hh + ch + 0.6f, zmid), new Vector3(0.84f, 1.0f, 2.0f), Hull.Skin.Manifold, grey);
                }
            }
            return r;
        }
    }
}
