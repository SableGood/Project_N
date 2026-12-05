using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v054 새 모듈 모양: 사령부 · 격납고 · 유인 포탑 3종 (모두 상자·각기둥, 정거장 텍스처 1px = 5cm)
    public static partial class ModuleFactory
    {
        private static Material winGlow, whiteBand, glass, redBlink;

        private static void CmdMats()
        {
            ArmMats();
            if (winGlow != null) return;
            winGlow = GB.Glow(new Color(1f, 0.93f, 0.78f), 1.5f);       // 함교 창 (따뜻한 흰빛)
            whiteBand = GB.Glow(new Color(0.92f, 0.96f, 1f), 1.4f);     // 받침 흰 발광 띠 (시안 그림)
            glass = GB.Lit(new Color(0.1f, 0.16f, 0.24f), 0.92f);       // 조종석 덮개 유리
            glass.SetFloat("_Metallic", 0.3f);
            redBlink = GB.Glow(new Color(1f, 0.3f, 0.25f), 2f);
        }

        // v060 격납고 겉 판: 정거장 밀도로 반복 (늘어나 흐린 것 고침) + 상자 콜라이더
        private static GameObject HangarSolid(Transform parent, string name, Vector3 pos, Vector3 size, Hull.Skin skin, Color tint, Vector3 euler = default, bool collider = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.AddComponent<MeshFilter>().sharedMesh = Enemy.SkinBoxTiled(size, skin, name);
            go.AddComponent<MeshRenderer>().sharedMaterial = Enemy.SkinMat(skin, tint);
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static GameObject HangarSkin(Transform parent, string name, Vector3 pos, Vector3 size, Hull.Skin skin, Color tint, Vector3 euler = default)
            => HangarSolid(parent, name, pos, size, skin, tint, euler, false);

        // 상자 + 상자 콜라이더 (질감 상자는 콜라이더가 없으니 데브리·사격이 닿을 몸체만 따로)
        private static GameObject SolidPart(Transform parent, string name, Vector3 pos, Vector3 size, Hull.Skin skin, Color tint, Vector3 euler = default)
        {
            GameObject g = SkinPart(parent, name, pos, size, skin, tint, euler);
            g.AddComponent<BoxCollider>().size = size;
            return g;
        }

        // ── 사령부: 큰 팔각(융합로의 1.5배) · 위아래 장갑 고리(흰 발광 띠) · 둘레 함교 창 · 대각 면 에어록·방열판 (v056 윗면은 비움) ──
        //  사방 면(±X·±Z) 가운데 y=0은 기능 모듈 연결관 자리라 비워 둠. 에어록 = 남동 대각 면 (생명선 고리 옆)
        private static void CommandBody(Transform t, ModuleSlot slot)
        {
            CmdMats();
            float A = ModuleSlot.CmdApothem, h = ModuleSlot.CmdLength * 0.5f;
            var m = new Material[10];
            for (int k = 0; k < 8; k++) m[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.Bolted : Hull.Skin.Manifold);
            m[8] = Hull.Mat(Hull.Skin.Radial);
            m[9] = Hull.Mat(Hull.Skin.CmdCap);   // v057 256px 사령부 뚜껑 (융합로 뚜껑을 1.5배로 늘려 흐릿하던 것)
            Hull.Body("CmdBody", t, slot.Center, slot.Rot, slot.Shape, m, true);

            // 위아래 장갑 고리 + 흰 발광 띠
            for (int s = -1; s <= 1; s += 2)
            {
                const float collarL = 1.1f;
                float y = s * (h + 0.02f - collarL * 0.5f);
                var cm = new Material[10];
                for (int k = 0; k < 8; k++) cm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.Hazard : Hull.Skin.Bolted);
                cm[8] = cm[9] = Hull.Mat(Hull.Skin.CmdCap);
                Hull.Body("CmdCollar", t, slot.Center + Vector3.up * y, slot.Rot, PrismSpec.Make(8, A + 0.55f, collarL, 0.5f), cm, true);
                Hull.Band("CmdCollarGlow", t, slot.Center + Vector3.up * (y - s * 0.3f), slot.Rot, PrismSpec.Make(8, A + 0.59f, 0.14f), whiteBand, false);
            }

            // 함교 창: 여덟 면마다 창 3개 (어두운 창틀 띠 위), y 2.3 (연결관 위·윗 고리 아래)
            const float winY = 2.3f;
            Hull.Band("BridgeFrame", t, slot.Center + Vector3.up * winY, slot.Rot, PrismSpec.Make(8, A + 0.03f, 0.95f), GB.Lit(new Color(0.12f, 0.13f, 0.15f), 0.4f), false);
            for (int k = 0; k < 8; k++)
            {
                Vector3 n = Hull.FaceNormal(k, 8), tg = new Vector3(-n.z, 0f, n.x);
                Vector3 e = Quaternion.LookRotation(n).eulerAngles;
                for (int w = -1; w <= 1; w++)
                    GB.Prim(PrimitiveType.Cube, "BridgeWindow", t, slot.Center + n * (A + 0.07f) + tg * (w * 1.35f) + Vector3.up * winY, new Vector3(1.0f, 0.5f, 0.04f), winGlow, e, false);
            }

            // v056 윗면엔 아무 구조물도 두지 않음 (갑판·경고 띠 고리·안테나 뺌) — 유인 포탑을 지으면 받침이 바로 윗면에 섬

            // v057 옆면 단계 포인트 (주황 → 노랑 → 파랑, Hull.Skin.Accent): 면마다 함교 창 아래 가로 띠 · 모서리마다 세로 등줄
            Material acc = Hull.Mat(Hull.Skin.Accent);
            float vr = A / Mathf.Cos(22.5f * Mathf.Deg2Rad);
            for (int k = 0; k < 8; k++)
            {
                Vector3 n = Hull.FaceNormal(k, 8);
                Vector3 e = Quaternion.LookRotation(n).eulerAngles;
                GB.Prim(PrimitiveType.Cube, "CmdAccentBar", t, slot.Center + n * (A + 0.05f) + Vector3.up * 1.6f, new Vector3(3.4f, 0.14f, 0.06f), acc, e, false);
                for (int s = -1; s <= 1; s += 2)
                    GB.Prim(PrimitiveType.Cube, "CmdAccentDot", t, slot.Center + n * (A + 0.05f) + new Vector3(-n.z, 0f, n.x) * (s * 1.95f) + Vector3.up * 1.6f, new Vector3(0.24f, 0.24f, 0.07f), acc, e, false);
                Vector3 nn = Hull.FaceNormal(k, 8), nb = Hull.FaceNormal((k + 1) % 8, 8);
                Vector3 vdir = (nn + nb).normalized;   // 두 면 사이 모서리
                GB.Prim(PrimitiveType.Cube, "CmdAccentEdge", t, slot.Center + vdir * (vr + 0.02f) + Vector3.down * 1.6f, new Vector3(0.16f, 2.6f, 0.16f), acc, Quaternion.LookRotation(vdir).eulerAngles, false);
            }

            // 대각 면: 남동 = 에어록 (생명선 고리 옆, v055 탑승·EVA 출입구) · 나머지 셋 = 방열판
            for (int k = 1; k < 8; k += 2)
            {
                Vector3 n = Hull.FaceNormal(k, 8);
                Vector3 e = Quaternion.LookRotation(n).eulerAngles;
                bool airlock = n.x > 0.1f && n.z < -0.1f;
                if (airlock)
                {
                    GB.Prim(PrimitiveType.Cube, "Airlock", t, slot.Center + n * (A + 0.35f) + Vector3.down * 0.6f, new Vector3(2.0f, 3.0f, 0.7f), Hull.Mat(Hull.Skin.Locker), e);
                    GB.Prim(PrimitiveType.Cube, "AirlockFrame", t, slot.Center + n * (A + 0.3f) + Vector3.down * 0.6f, new Vector3(2.5f, 3.5f, 0.5f), Hull.Mat(Hull.Skin.Hazard), e, false);
                    GB.Prim(PrimitiveType.Cube, "AirlockLight", t, slot.Center + n * (A + 0.72f) + Vector3.up * 1.15f, new Vector3(0.9f, 0.14f, 0.06f), armGreen, e, false);
                    continue;
                }
                if (n.x * n.z > 0.1f) continue;   // v059 남서·북동 = 특수 모듈 자리 붐 (방열판 뺌)
                // v056 방열판: 예전엔 얇은 판 3장이 0.7m씩 겹쳐 같은 면에서 텍스처가 깨지고 일렁임 → 겹치지 않는 판 한 장 + 테두리 (텍스처 질감 상자)
                Vector3 tg = new Vector3(-n.z, 0f, n.x);
                Vector3 rc = slot.Center + n * (A + 1.15f) + Vector3.down * 2.2f;
                SkinPart(t, "Radiator", rc, new Vector3(0.16f, 2.4f, 2.8f), Hull.Skin.ExtRadiator, Color.white, Quaternion.LookRotation(tg).eulerAngles);
                SkinPart(t, "RadiatorRim", rc + Vector3.up * 1.26f, new Vector3(0.22f, 0.12f, 2.9f), Hull.Skin.PanelJunction, new Color(0.5f, 0.54f, 0.6f), Quaternion.LookRotation(tg).eulerAngles);
                SkinPart(t, "RadiatorRim", rc + Vector3.down * 1.26f, new Vector3(0.22f, 0.12f, 2.9f), Hull.Skin.PanelJunction, new Color(0.5f, 0.54f, 0.6f), Quaternion.LookRotation(tg).eulerAngles);
                GB.Prim(PrimitiveType.Cube, "RadiatorBoom", t, slot.Center + n * (A + 0.55f) + Vector3.down * 2.2f, new Vector3(0.3f, 0.3f, 1.1f), Hull.Mat(Hull.Skin.PanelJunction), e, false);
            }
        }

        // ── 격납고 (v058 '대형 격납고 모듈 · 광폭 확장형' 시안): 사령부 옆면 연결관 끝에서 얇은 팔각 기둥(3m) → 팔각 단면 격납 칸 (폭 20 · 높이 10 · 길이 22m, 세 마디) ──
        //  정거장 쪽 끝은 막힘(뒷벽), 바깥 끝은 열림 (주인공 기체 HERO01 15×3×15m 발진·회수)
        //  겉: 흰 장갑판 + 마디마다 짙은 팔각 고리 (입구 고리는 두껍고 면마다 주황 등) · 마디 위 옆 경고 띠 · 세로 배관 · 아래 장비함(주황 창) · 지붕 방열판
        //  안: 따뜻한 주황빛 (재질 색) — 기둥 사이 회로 기판 벽(hangar_wall) · 짙은 바닥판(hangar_floor) · 천장판·천장 등 · 아래 깎은 면 경고 줄무늬
        //      바닥 가운데 주황 유도선 한 줄 (발진·회수 때 앞으로 흐름, HangarModule) · 바닥 가장자리 경고 띠
        //  로컬 틀: 뿌리 = 자리 안쪽 끝(연결관 끝), +Z = 바깥(자리 축), +Y = 세상 위
        public struct HangarRig { public Transform root, dock; public Vector3 mouth; public Renderer[] guide; }
        public const float HangarPillar = 3f, HangarLen = 22f, HangarW = 20f, HangarH = 10f, HangarChamfer = 2.6f;
        public static float HangarReach => HangarPillar + HangarLen;

        private static readonly Dictionary<string, Material> hangarMats = new Dictionary<string, Material>();
        private static Material hangarStripe;
        private static Material HangarMat(string file, Color tint)
        {
            string key = file + ColorUtility.ToHtmlStringRGB(tint);
            if (hangarMats.TryGetValue(key, out Material m) && m != null) return m;
            m = GB.Lit(tint, 0.1f);
            Texture2D tx = Resources.Load<Texture2D>("Hull/" + file);
            if (tx != null) { tx.wrapMode = TextureWrapMode.Repeat; tx.filterMode = FilterMode.Point; m.SetTexture("_BaseMap", tx); }
            hangarMats[key] = m;
            return m;
        }

        // 팔각 단면 꼭짓점 (시계 방향, 위 가운데 판부터): 폭 2hw · 높이 2hh · 귀퉁이 깎은 폭 ch
        private static Vector2[] HangarOct(float hw, float hh, float ch) => new[]
        {
            new Vector2(-hw + ch, hh), new Vector2(hw - ch, hh), new Vector2(hw, hh - ch), new Vector2(hw, -hh + ch),
            new Vector2(hw - ch, -hh), new Vector2(-hw + ch, -hh), new Vector2(-hw, -hh + ch), new Vector2(-hw, hh - ch),
        };

        // 마디 고리: 팔각 둘레 8개 막대 (겉으로 0.55 · 안으로 껍데기 + 0.45). lamps = 앞면마다 주황 등 · 아니면 옆면 겉에만 작은 등
        private static void HangarRing(Transform h, float z, float depth, Vector2[] oct, float wall, Color tint, Material lamp, bool lamps)
        {
            float outR = 0.55f, inR = wall + 0.45f, T = outR + inR, mid = (outR - inR) * 0.5f;
            for (int k = 0; k < 8; k++)
            {
                Vector2 a = oct[k], b = oct[(k + 1) % 8], d = b - a;
                float len = d.magnitude;
                Vector2 dir = d / len, n = new Vector2(-dir.y, dir.x);
                float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                Vector2 c = (a + b) * 0.5f + n * mid;
                // v059 이웃 막대가 귀퉁이에서 겹치는 앞·뒷면이 한 평면이라 깜빡임 (z-fighting) → 막대마다 두께를 번갈아 8cm 다르게
                float dd = depth + (k % 2 == 0 ? 0f : 0.08f);
                HangarSkin(h, "Ring", new Vector3(c.x, c.y, z), new Vector3(len + T * 0.83f, T, dd), Hull.Skin.Bolted, tint, new Vector3(0f, 0f, ang));
                if (lamps)
                {
                    for (int q = -1; q <= 1; q += 2)
                    {
                        if (len < 4f && q > 0) continue;   // 깎은 면은 등 하나
                        Vector2 lp = (a + b) * 0.5f + dir * (len < 4f ? 0f : q * len * 0.22f) + n * mid;
                        GameObject g = GB.Prim(PrimitiveType.Cube, "RingLamp", h, new Vector3(lp.x, lp.y, z + dd * 0.5f + 0.03f), new Vector3(Mathf.Min(1.6f, len * 0.22f), 0.2f, 0.06f), lamp, new Vector3(0f, 0f, ang), false);
                        g.AddComponent<NoTint>();
                    }
                }
                else if (Mathf.Abs(n.x) > 0.9f)   // 옆면 겉: 작은 등 하나
                {
                    Vector2 lp = (a + b) * 0.5f + n * (outR + 0.03f);
                    GameObject g = GB.Prim(PrimitiveType.Cube, "RingLamp", h, new Vector3(lp.x, lp.y, z), new Vector3(0.9f, 0.06f, 0.22f), lamp, new Vector3(0f, 0f, ang), false);
                    g.AddComponent<NoTint>();
                }
            }
        }

        private static HangarRig HangarBody(Transform t, ModuleSlot slot)
        {
            CmdMats();
            var r = new HangarRig();
            r.root = new GameObject("HangarRoot").transform;
            r.root.SetParent(t, false);
            r.root.localPosition = slot.InnerEnd;
            r.root.localRotation = Quaternion.LookRotation(slot.Axis, Vector3.up);
            Transform h = r.root;
            Color white = new Color(0.9f, 0.92f, 0.94f), grey = new Color(0.56f, 0.6f, 0.66f), ringTint = new Color(0.36f, 0.39f, 0.41f);
            if (hangarStripe == null) hangarStripe = StripeMat(new Color32(211, 158, 66, 255), "HangarStripes");   // 정거장 경고 띠 황토색
            Material stripe = hangarStripe;

            // 얇은 팔각 기둥 (Y축 각기둥을 +Z로 눕힘)
            var pm = new Material[10];
            for (int k = 0; k < 8; k++) pm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.PanelJunction : Hull.Skin.Bolted);
            pm[8] = pm[9] = Hull.Mat(Hull.Skin.Radial);
            Hull.Body("Pillar", h, new Vector3(0f, 0f, HangarPillar * 0.5f), Quaternion.Euler(90f, 0f, 0f), PrismSpec.Make(8, 1.4f, HangarPillar, 1f), pm, true);
            Hull.Band("PillarBand", h, new Vector3(0f, 0f, HangarPillar * 0.6f), Quaternion.Euler(90f, 0f, 0f), PrismSpec.Make(8, 1.46f, 0.14f), whiteBand, false);

            float z0 = HangarPillar, zc = z0 + HangarLen * 0.5f, z1 = z0 + HangarLen, seg = HangarLen / 3f;
            float hw = HangarW * 0.5f, hh = HangarH * 0.5f, wall = 0.6f, ch = HangarChamfer, inH = HangarH - ch * 2f, cl = ch * 1.4142f;
            Vector2[] oct = HangarOct(hw, hh, ch);
            // 겉 껍데기 (콜라이더): 바닥·천장·옆벽·깎은 면 4장·뒷벽. v058 깎은 면을 모서리 방향으로 (예전엔 바깥으로 뻗은 판이었음)
            HangarSolid(h, "Floor", new Vector3(0f, -hh + wall * 0.5f, zc), new Vector3(HangarW - ch * 2f, wall, HangarLen), Hull.Skin.Bolted, grey);
            HangarSolid(h, "Roof", new Vector3(0f, hh - wall * 0.5f, zc), new Vector3(HangarW - ch * 2f, wall, HangarLen), Hull.Skin.ExtArmor, white);
            for (int s = -1; s <= 1; s += 2)
            {
                HangarSolid(h, "Wall", new Vector3(s * (hw - wall * 0.5f), 0f, zc), new Vector3(wall, inH, HangarLen), Hull.Skin.ExtArmor, white);
                for (int v = -1; v <= 1; v += 2)
                {
                    Vector2 cn = new Vector2(s * (hw - ch * 0.5f), v * (hh - ch * 0.5f)) - new Vector2(s, v) * (wall * 0.3536f);   // 깎은 면 가운데 (안쪽으로 두께 절반)
                    HangarSolid(h, "Chamfer", new Vector3(cn.x, cn.y, zc), new Vector3(cl + wall * 0.4f, wall, HangarLen - 0.12f), Hull.Skin.ExtArmor, white, new Vector3(0f, 0f, -s * v * 45f));   // v059 끝면이 벽·지붕 끝면과 겹치지 않게 6cm씩 안으로
                }
            }
            HangarSolid(h, "BackWall", new Vector3(0f, 0f, z0 + wall * 0.5f), new Vector3(HangarW - 1f, HangarH - 1f, wall), Hull.Skin.Locker, grey);

            // 안쪽 마감 (콜라이더 없음): 따뜻한 주황빛 색을 곱함
            Material wallM = HangarMat("hangar_wall", new Color(1f, 0.76f, 0.52f)), floorM = HangarMat("hangar_floor", new Color(1f, 0.8f, 0.58f)), ceilM = HangarMat("hangar_ceil", new Color(0.98f, 0.76f, 0.56f));   // v059 더 주황빛
            for (int s = -1; s <= 1; s += 2)
                TiledPart(h, "InWall", new Vector3(s * (hw - wall - 0.03f), 0f, zc), new Vector3(0.06f, inH, HangarLen - 0.2f), wallM, inH);
            float floorTop = -hh + wall + 0.06f;
            TiledPart(h, "InFloor", new Vector3(0f, floorTop - 0.03f, zc), new Vector3(HangarW - ch * 2f, 0.06f, HangarLen - 0.2f), floorM, 3.2f);
            TiledPart(h, "InCeil", new Vector3(0f, hh - wall - 0.03f, zc), new Vector3(HangarW - ch * 2f, 0.06f, HangarLen - 0.2f), ceilM, 3.2f);
            TiledPart(h, "InBack", new Vector3(0f, 0f, z0 + wall + 0.03f), new Vector3(HangarW - 1.5f, inH, 0.06f), wallM, inH);
            for (int s = -1; s <= 1; s += 2)
                for (int v = -1; v <= 1; v += 2)
                {
                    Vector2 cn = new Vector2(s * (hw - ch * 0.5f), v * (hh - ch * 0.5f)) - new Vector2(s, v) * (wall * 0.7071f + 0.03f);
                    TiledPart(h, v < 0 ? "InChamferHazard" : "InChamfer", new Vector3(cn.x, cn.y, zc), new Vector3(cl, 0.06f, HangarLen - 0.2f), v < 0 ? stripe : ceilM, v < 0 ? 0.8f : 3.2f, new Vector3(0f, 0f, -s * v * 45f));
                }

            // 마디 고리 4개 (뒤 · 1/3 · 2/3 · 입구)
            Material amber = GB.Glow(new Color(1f, 0.6f, 0.2f), 2f);
            HangarRing(h, z0 + 0.4f, 0.9f, oct, wall, ringTint, amber, false);     // v059 뒷면이 뒷벽 뒷면과 한 평면이 되지 않게 5cm 뒤로
            HangarRing(h, z0 + seg, 0.9f, oct, wall, ringTint, amber, false);
            HangarRing(h, z0 + seg * 2f, 0.9f, oct, wall, ringTint, amber, false);
            HangarRing(h, z1 - 0.65f, 1.4f, oct, wall, ringTint, amber, true);     // v059 앞면이 껍데기 끝면과 겹치지 않게 5cm 앞으로

            // 겉 장식: 마디마다 위 옆 경고 띠 · 세로 배관 둘 · 아래 장비함(주황 창) · 옆 통풍판
            Material pipeM = GB.Lit(new Color(0.55f, 0.57f, 0.58f), 0.25f), winM = GB.Glow(new Color(1f, 0.62f, 0.24f), 1.6f);
            for (int i = 0; i < 3; i++)
            {
                float za = z0 + seg * i + 0.9f, zb = z0 + seg * (i + 1) - 0.9f, zm = (za + zb) * 0.5f;
                for (int s = -1; s <= 1; s += 2)
                {
                    TiledPart(h, "HazardBand", new Vector3(s * (hw + 0.04f), hh - ch - 0.55f, zm), new Vector3(0.08f, 0.8f, zb - za), stripe, 0.8f);
                    for (int q = 0; q < 2; q++)
                    {
                        float pz = za + 1.1f + q * 0.6f;
                        GB.Prim(PrimitiveType.Cylinder, "Pipe", h, new Vector3(s * (hw + 0.22f), 0.2f, pz), new Vector3(0.26f, inH * 0.5f, 0.26f), pipeM, default, false);
                    }
                    SkinPart(h, "Equip", new Vector3(s * (hw + 0.42f), -hh + ch + 0.95f, zm + 0.6f), new Vector3(0.84f, 1.5f, 2.3f), Hull.Skin.Manifold, white);
                    for (int q = 0; q < 3; q++)
                    {
                        GameObject w = GB.Prim(PrimitiveType.Cube, "EquipWindow", h, new Vector3(s * (hw + 0.86f), -hh + ch + 0.95f, zm + 0.6f + (q - 1) * 0.6f), new Vector3(0.04f, 0.7f, 0.42f), winM, default, false);
                        w.AddComponent<NoTint>();
                    }
                    SkinPart(h, "Vent", new Vector3(s * (hw + 0.05f), 0.6f, zm + 1.5f), new Vector3(0.1f, 1.4f, 1.4f), Hull.Skin.PanelLouver, white);
                }
            }
            for (int s = -1; s <= 1; s += 2)
                GB.Prim(PrimitiveType.Cube, "RoofRadiator", h, new Vector3(s * 4f, hh + 0.8f, zc), new Vector3(3.2f, 0.08f, 14f), Hull.Mat(Hull.Skin.ExtRadiator), default, false);

            // 안: 천장 등 (마디마다 두 줄) · 바닥 가장자리 경고 띠 · 가운데 유도선 (발진·회수 때 앞으로 흐름, HangarModule)
            Material ceilLamp = GB.Glow(new Color(1f, 0.72f, 0.38f), 1.7f);
            for (int i = 0; i < 3; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject g = GB.Prim(PrimitiveType.Cube, "CeilLamp", h, new Vector3(s * 3.4f, hh - wall - 0.09f, z0 + seg * (i + 0.5f)), new Vector3(1.3f, 0.06f, seg - 2.4f), ceilLamp, default, false);
                    g.AddComponent<NoTint>();
                }
            for (int s = -1; s <= 1; s += 2)
                TiledPart(h, "FloorEdge", new Vector3(s * (hw - ch - 0.5f), floorTop + 0.02f, zc), new Vector3(1f, 0.04f, HangarLen - 0.6f), stripe, 0.8f);
            var guide = new List<Renderer>();
            for (float z = z0 + 1.6f; z < z1 - 0.6f; z += 1.9f)
            {
                GameObject gl = GB.Prim(PrimitiveType.Cube, "GuideLight", h, new Vector3(0f, floorTop + 0.03f, z), new Vector3(0.26f, 0.05f, 1.6f), catDimMat(), default, false);
                gl.AddComponent<NoTint>();   // 재질을 통째로 바꿔 켜므로 모듈 색 덧칠에서 뺌
                guide.Add(gl.GetComponent<Renderer>());
            }
            r.guide = guide.ToArray();
            // 받침대 (기체가 놓이는 자리) · 정비 크레인 들보
            HangarSkin(h, "DockCradle", new Vector3(0f, floorTop + 0.3f, zc), new Vector3(4f, 0.6f, 6f), Hull.Skin.Manifold, grey);
            HangarSkin(h, "Gantry", new Vector3(0f, hh - wall - 0.6f, zc - 3f), new Vector3(HangarW - ch * 2f - 1f, 0.5f, 0.6f), Hull.Skin.Hazard, white);

            // v059 안쪽 주황 조명 (점광원 셋, 그림자 없음)
            for (int i = 0; i < 3; i++)
            {
                var lg = new GameObject("HangarLight").AddComponent<Light>();
                lg.transform.SetParent(h, false);
                lg.transform.localPosition = new Vector3(0f, hh - wall - 1.4f, z0 + seg * (i + 0.5f));
                lg.type = LightType.Point;
                lg.color = new Color(1f, 0.58f, 0.26f);
                lg.range = 13f;
                lg.intensity = 2.2f;
                lg.shadows = LightShadows.None;
            }

            r.dock = ModuleFactory.Point(h, "Dock", new Vector3(0f, floorTop + 2.1f, zc + 0.5f));
            r.mouth = new Vector3(0f, 0f, z1);
            return r;
        }

        private static Material catDim;
        private static Material catDimMat() { if (catDim == null) catDim = GB.Unlit(new Color(0.42f, 0.24f, 0.1f)); return catDim; }

        // ── 유인 포탑 3종 (시안: 팔각 받침 + 흰 발광 띠 · 가운데 조종석) ──
        //  받침(높이 1.2) → 회전대(yaw) → 포신 축(pitch, 받침 위 1.9m). 총구·발광 부품은 MannedTurret이 씀
        public struct MannedRig
        {
            public Transform yaw, pitch, spinL, spinR;
            public Transform[] muzzles;
            public Renderer[] glow;
            // v056 사용자 모델 (A 미사일 · B 개틀링): 캐노피 경첩 · 무장 포드(수납 때 안쪽으로 stowIn m) · 포드 안 미사일 (쏘면 숨김)
            public Transform canopy, podL, podR;
            public Transform[] missiles;
            public float stowIn;
            public string model;
            // v057 모델 뿌리(강화판으로 바꿀 때) · 4연 개틀링 위 묶음 · 레일건 포신(수납 때 stowBack m 뒤로)
            public Transform root, spinL2, spinR2, barrel;
            public float stowBack;
            // v059 3단계 파랑 여부 · 보조 모듈 장착 자리(선회 동체 기준)
            public int tier;
            public Vector3[] auxMounts;
            public Transform[] auxParents;
        }

        private static MannedRig MannedBody(Transform t, ModuleSlot slot, ModuleType type) => MannedBodyAt(t, slot.InnerEnd, type);   // 사령부 윗면

        // v056 탑승 콘솔 명령판 그림 (TechIcons가 한 번 찍어 둠): 로봇팔 · 유인 포탑 3종. 지원 안 하는 종류는 false
        public static bool BuildIconModel(ModuleType type, Transform parent)
        {
            switch (type)
            {
                case ModuleType.RobotArm:
                    ArmMats();
                    GB.Prim(PrimitiveType.Cube, "IconDeck", parent, new Vector3(0f, -0.15f, 0f), new Vector3(2.2f, 0.3f, 2.2f), Hull.Mat(Hull.Skin.Bolted), default, false);
                    ArmDevice(parent, Vector3.zero, Vector3.up, Vector3.forward, 1);
                    return true;
                case ModuleType.MannedMissile:
                case ModuleType.MannedGatling:
                case ModuleType.MannedRail:
                    MannedBodyAt(parent, Vector3.zero, type);
                    return true;
            }
            return false;
        }

        // v056 사용자 모델을 parent 아래 localPos에 붙이고 rig를 채움 (모델이 없으면 false)
        private static bool AttachModel(Transform parent, Vector3 localPos, float scale, ModuleType type, string code, ref MannedRig r, int tier = 0)
        {
            TurretModel.Rig mr = code != null ? TurretModel.Build(code, parent, localPos, scale, true, tier) : null;
            if (mr == null || mr.yaw == null || mr.pitch == null)
            {
                if (mr != null && mr.root != null) Object.Destroy(mr.root.gameObject);
                return false;
            }
            r.root = mr.root;
            r.yaw = mr.yaw; r.pitch = mr.pitch; r.spinL = mr.spinL; r.spinR = mr.spinR; r.spinL2 = mr.spinL2; r.spinR2 = mr.spinR2;
            r.canopy = mr.canopy; r.podL = mr.podL; r.podR = mr.podR; r.barrel = mr.barrel;
            r.missiles = mr.missiles.ToArray();
            r.muzzles = type == ModuleType.MannedMissile && r.missiles.Length > 0 ? r.missiles : mr.muzzles.ToArray();
            if (r.muzzles.Length == 0) r.muzzles = new[] { ModuleFactory.Point(r.pitch, "Muzzle", Vector3.forward * 2.5f) };
            r.stowIn = type == ModuleType.MannedMissile ? 0.45f : type == ModuleType.MannedGatling ? 0.32f : 0f;
            r.stowBack = r.barrel != null ? 1.1f : 0f;   // v057 레일건: 포신을 뒤로 밀어 넣음
            r.model = code;
            r.tier = tier;
            r.auxMounts = mr.auxMounts.ToArray();
            r.auxParents = mr.auxParents.ToArray();
            r.glow = new Renderer[0];
            return true;
        }

        // v057 강화판 모델로 바꿈 (같은 자리·같은 방향). 실패하면 그대로
        public static bool SwapMannedModel(ModuleType type, string code, ref MannedRig r, int tier = 0)   // v059 tier 3 = 파랑 포인트
        {
            if (r.root == null || code == null || (code == r.model && tier == r.tier)) return false;
            Transform parent = r.root.parent;
            var nr = new MannedRig();
            if (!AttachModel(parent, r.root.localPosition, r.root.localScale.x, type, code, ref nr, tier)) return false;
            nr.yaw.localRotation = r.yaw.localRotation;
            nr.pitch.localRotation = r.pitch.localRotation;
            r.root.gameObject.SetActive(false);
            Object.Destroy(r.root.gameObject);
            r = nr;
            return true;
        }

        public const float MannedModelScale = 1.95f;   // v057 1.3 → 1.95 (150%)

        private static MannedRig MannedBodyAt(Transform t, Vector3 mount, ModuleType type)
        {
            CmdMats();
            var r = new MannedRig();
            // v056 사용자 모델 (A 다중 추적 미사일 · B 실탄 탄막 · v057 C 레일건) · v057 받침 없이 사령부 윗면에 바로, 1.5배
            if (AttachModel(t, mount + Vector3.up * 0.02f, MannedModelScale, type, TurretModel.CodeOf(type), ref r)) return r;
            Color white = new Color(0.9f, 0.92f, 0.94f), grey = new Color(0.5f, 0.54f, 0.6f);
            var bm = new Material[10];
            for (int k = 0; k < 8; k++) bm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.Bolted : Hull.Skin.PanelHatch);
            bm[8] = bm[9] = Hull.Mat(Hull.Skin.HexMount);
            Hull.Body("Pedestal", t, mount + Vector3.up * 0.6f, Quaternion.identity, PrismSpec.Make(8, 2.4f, 1.2f, 0.4f), bm, true);
            Hull.Band("PedestalGlow", t, mount + Vector3.up * 0.95f, Quaternion.identity, PrismSpec.Make(8, 2.44f, 0.12f), whiteBand, false);
            Hull.Band("PedestalGlow", t, mount + Vector3.up * 0.3f, Quaternion.identity, PrismSpec.Make(8, 2.44f, 0.12f), whiteBand, false);


            r.yaw = ModuleFactory.Pivot(t, "MannedYaw", mount + Vector3.up * 1.2f, Vector3.forward, Vector3.up);
            var tm = new Material[10];
            for (int k = 0; k < 8; k++) tm[k] = Hull.Mat(Hull.Skin.Manifold);
            tm[8] = tm[9] = Hull.Mat(Hull.Skin.Radial);
            Hull.Body("Turntable", r.yaw, Vector3.up * 0.3f, Quaternion.identity, PrismSpec.Make(8, 2.0f, 0.6f, 0.3f), tm, true);
            for (int s = -1; s <= 1; s += 2)
                SkinPart(r.yaw, "Trunnion", new Vector3(s * 1.15f, 1.2f, 0f), new Vector3(0.4f, 1.4f, 1.0f), Hull.Skin.PanelJunction, grey);
            r.pitch = ModuleFactory.Pivot(r.yaw, "MannedPitch", Vector3.up * 1.9f, Vector3.forward, Vector3.up);
            var muz = new List<Transform>();
            var glow = new List<Renderer>();

            switch (type)
            {
                case ModuleType.MannedMissile:
                {
                    // 가운데 조종석 + 양옆 3×3 미사일 포드
                    Cockpit(r.pitch, Vector3.zero, white, grey);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 pc = new Vector3(s * 2.05f, 0.1f, 0.2f);
                        SolidPart(r.pitch, "Pod", pc, new Vector3(1.6f, 1.6f, 2.2f), Hull.Skin.ExtArmor, white);
                        SkinPart(r.pitch, "PodArm", new Vector3(s * 1.05f, 0f, 0f), new Vector3(0.5f, 0.5f, 0.8f), Hull.Skin.PanelJunction, grey);
                        glow.Add(GB.Prim(PrimitiveType.Cube, "PodTrim", r.pitch, pc + new Vector3(s * 0.82f, 0f, 0f), new Vector3(0.04f, 1.2f, 1.8f), whiteBand, default, false).GetComponent<Renderer>());
                        for (int i = 0; i < 3; i++)
                            for (int j = 0; j < 3; j++)
                            {
                                Vector3 tp = pc + new Vector3((i - 1) * 0.45f, (j - 1) * 0.45f, 1.11f);
                                GB.Prim(PrimitiveType.Cube, "Tube", r.pitch, tp, new Vector3(0.32f, 0.32f, 0.04f), armDark, default, false);
                                muz.Add(ModuleFactory.Point(r.pitch, "Muzzle", tp + Vector3.forward * 0.1f));
                            }
                    }
                    break;
                }
                case ModuleType.MannedGatling:
                {
                    // 가운데 조종석 + 양옆 개틀링 (포신 6개 묶음이 돎) + 바깥 탄약 드럼
                    Cockpit(r.pitch, Vector3.zero, white, grey);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 gc = new Vector3(s * 1.6f, -0.05f, 0.9f);
                        SolidPart(r.pitch, "GunHousing", gc + Vector3.back * 0.9f, new Vector3(0.9f, 0.9f, 1.6f), Hull.Skin.ExtArmor, white);
                        SkinPart(r.pitch, "Drum", gc + new Vector3(s * 0.75f, -0.1f, -1.0f), new Vector3(0.6f, 1.0f, 1.2f), Hull.Skin.Manifold, grey);
                        Transform spin = ModuleFactory.Pivot(r.pitch, "Spin", gc, Vector3.forward, Vector3.up);
                        for (int b = 0; b < 6; b++)
                        {
                            float a = b * Mathf.PI / 3f;
                            Vector3 bp = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.26f;
                            GB.Prim(PrimitiveType.Cylinder, "Barrel", spin, bp + Vector3.forward * 1.5f, new Vector3(0.13f, 1.5f, 0.13f), armSteel, new Vector3(90f, 0f, 0f), false);
                        }
                        GB.Prim(PrimitiveType.Cylinder, "Clamp", spin, Vector3.forward * 0.6f, new Vector3(0.78f, 0.1f, 0.78f), armDark, new Vector3(90f, 0f, 0f), false);
                        GB.Prim(PrimitiveType.Cylinder, "Clamp", spin, Vector3.forward * 2.5f, new Vector3(0.7f, 0.08f, 0.7f), armDark, new Vector3(90f, 0f, 0f), false);
                        glow.Add(GB.Prim(PrimitiveType.Cube, "GunTrim", r.pitch, gc + new Vector3(s * 0.47f, 0.2f, -0.9f), new Vector3(0.04f, 0.2f, 1.3f), whiteBand, default, false).GetComponent<Renderer>());
                        muz.Add(ModuleFactory.Point(r.pitch, "Muzzle", gc + Vector3.forward * 3.1f));
                        if (s < 0) r.spinL = spin; else r.spinR = spin;
                    }
                    break;
                }
                default:   // MannedRail
                {
                    // 긴 쌍레일 포신 (사이 청록 발광) + 뒤 축전기 블록(코일) · 왼쪽 옆 조종석
                    SolidPart(r.pitch, "Capacitor", new Vector3(0f, 0f, -1.1f), new Vector3(2.0f, 1.5f, 2.4f), Hull.Skin.ExtArmor, white);
                    for (int c = 0; c < 3; c++)
                        GB.Prim(PrimitiveType.Cylinder, "Coil", r.pitch, new Vector3(0f, 0f, -1.9f + c * 0.7f), new Vector3(2.6f, 0.12f, 2.6f), armOrange, new Vector3(90f, 0f, 0f), false);
                    for (int s = -1; s <= 1; s += 2)
                        SolidPart(r.pitch, "Rail", new Vector3(s * 0.42f, 0f, 3.3f), new Vector3(0.38f, 0.62f, 7.4f), Hull.Skin.Bolted, grey);
                    glow.Add(GB.Prim(PrimitiveType.Cube, "RailGlow", r.pitch, new Vector3(0f, 0f, 3.3f), new Vector3(0.22f, 0.16f, 7.1f), armCyan, default, false).GetComponent<Renderer>());
                    SkinPart(r.pitch, "RailBrace", new Vector3(0f, 0.42f, 1.6f), new Vector3(1.3f, 0.25f, 0.5f), Hull.Skin.PanelJunction, grey);
                    SkinPart(r.pitch, "RailBrace", new Vector3(0f, 0.42f, 5.2f), new Vector3(1.3f, 0.25f, 0.5f), Hull.Skin.PanelJunction, grey);
                    SkinPart(r.pitch, "Muzzlebrake", new Vector3(0f, 0f, 7.1f), new Vector3(1.4f, 0.9f, 0.5f), Hull.Skin.Hazard, white);
                    Cockpit(r.pitch, new Vector3(-1.75f, -0.1f, -0.6f), white, grey, 0.8f);
                    muz.Add(ModuleFactory.Point(r.pitch, "Muzzle", new Vector3(0f, 0f, 7.4f)));
                    break;
                }
            }
            r.muzzles = muz.ToArray();
            r.glow = glow.ToArray();
            return r;
        }

        // 조종석: 흰 몸체 + 앞쪽 비스듬한 유리 덮개 + 옆 띠
        private static void Cockpit(Transform p, Vector3 c, Color white, Color grey, float scale = 1f)
        {
            SolidPart(p, "Cockpit", c, new Vector3(1.5f, 1.3f, 2.4f) * scale, Hull.Skin.ExtArmor, white);
            GB.Prim(PrimitiveType.Cube, "Canopy", p, c + new Vector3(0f, 0.62f, 0.35f) * scale, new Vector3(1.1f, 0.45f, 1.2f) * scale, glass, new Vector3(-14f, 0f, 0f), false);
            SkinPart(p, "CockpitBand", c + new Vector3(0f, -0.3f, 0f) * scale, new Vector3(1.56f, 0.2f, 2.0f) * scale, Hull.Skin.Hazard, grey);
            GB.Prim(PrimitiveType.Cube, "CockpitGlow", p, c + new Vector3(0f, 0.05f, 1.21f) * scale, new Vector3(1.0f, 0.08f, 0.04f) * scale, whiteBand, default, false);
        }
    }
}
