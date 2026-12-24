using UnityEngine;

namespace ProjectN
{
    // 모듈 모양 만들기. 자리(ModuleSlot) 아래에 붙임
    //  - 코어·테더: 큰 팔각 (핵심 모듈 텍스처) / 기능 모듈: 작은 팔각 (128×32 벽 텍스처를 면마다 무작위)
    //  - 궤도 추진기: 육각, 테더 대각선 4개 (위 받침·아래 노즐)
    //  - 기능 장치(포탑·로봇팔)는 윗면에 → 옆은 나중에 모듈을 덧붙일 수 있게 비워 둠 (위 자리 모듈은 위 끝 뚜껑)
    //  - 장치는 텍스처를 입히기 쉽게 모두 각진 도형 (상자·각기둥)
    public static partial class ModuleFactory   // v054 사령부·격납고·유인 포탑은 ModuleFactory.Command.cs
    {
        private static Material dark;   // 가려지는 끝면 (채집관 뚜껑 등)

        private static void EnsureMats()
        {
            if (dark != null) return;
            dark = GB.Lit(new Color(0.25f, 0.27f, 0.30f));
        }

        public static StationSection Create(ModuleSlot slot, ModuleType type)
        {
            EnsureMats();
            var go = new GameObject("Module_" + type);
            Transform t = go.transform;
            t.SetParent(slot.transform, false);
            Vector3 up = Vector3.up;
            var sec = go.AddComponent<StationSection>();

            // 장치가 붙는 곳: 가로 모듈은 윗면 가운데, 세운 모듈은 위 끝 뚜껑 가운데
            Vector3 mount = slot.Vertical ? slot.Center + up * (slot.Shape.Length * 0.5f) : slot.Center + up * slot.Shape.Apothem;
            Vector3 restFwd = slot.Vertical ? Vector3.forward : slot.Dir;

            TurretModule device = null;   // 요격·방어: 장치는 테크 트리 단계에 맞춰 TurretModule이 만듦
            HangarRig hangarRig = default;
            LargeRig largeRig = default;   // v064 무기고 · 위상 방벽 · 드론 베이
            MannedRig mannedRig = default;

            switch (type)
            {
                case ModuleType.Core:
                {
                    GameObject coreBody = Hull.Body("CoreBody", t, slot.Center, slot.Rot, slot.Shape, CoreSkin(), true);
                    var cg = go.AddComponent<CoreGlow>();
                    cg.Init(sec, coreBody.GetComponent<MeshRenderer>());   // v018 코일 고리·상태등 발광
                    CoreDress(t, slot, cg);   // v027 본부답게: 굵은 위아래 장갑 고리 + 발광 띠 + 대각 면 반응로 창
                    break;   // v054 에어록은 사령부로 옮김
                }

                case ModuleType.Command:
                    CommandBody(t, slot);   // v054 사령부 (맨 위, 사방 확장·윗면 유인 포탑·에어록)
                    break;

                case ModuleType.Hangar:
                    hangarRig = HangarBody(t, slot);   // v054 격납고 + 주인공 기체
                    break;

                case ModuleType.Armory:   // v064 · v130 일반 모듈: 잘린 몸체 갑판 위 무기 사물함 둘 + 보급대 + 보급 표지
                    mount = CutBody(t, slot);
                    largeRig = ArmoryDeck(t, mount, up, restFwd);
                    break;
                case ModuleType.DomeShield: largeRig = DomeBody(t, slot); break;
                case ModuleType.DroneBay: largeRig = DroneBayBody(t, slot); break;

                case ModuleType.MannedMissile:
                case ModuleType.MannedGatling:
                case ModuleType.MannedRail:
                    mannedRig = MannedBody(t, slot, type);   // v054 유인 포탑 3종
                    break;

                case ModuleType.Tether:
                {
                    Hull.Body("IntakeBody", t, slot.Center, slot.Rot, slot.Shape, TetherSkin(), true);
                    TetherDress(t, slot);   // v027 권양기 모양: 위아래 경고 띠 · 네 면 감개 상자(주황 발광) · 아래 깔때기 + 흡입 고리
                    // 채집관(육각): 해왕성 대기까지 480m (주황 테더 텍스처) + 끝의 흡입구
                    float top = slot.OuterEnd.y;
                    const float pipeLen = 480f;
                    var pm = new Material[8];
                    for (int i = 0; i < 6; i++) pm[i] = Hull.Mat(Hull.Skin.Tether, 1);   // 단계 텍스처(40×64)에 맞춘 Pipe 범위
                    pm[6] = pm[7] = dark;
                    Hull.Body("CollectorPipe", t, new Vector3(0f, top - pipeLen * 0.5f, 0f), Quaternion.identity, Hull.Pipe(pipeLen), pm, true);
                    var sm = new Material[8];
                    for (int i = 0; i < 6; i++) sm[i] = Hull.Mat(Hull.Skin.Bolted);
                    sm[6] = Hull.Mat(Hull.Skin.HexNozzle);   // 아래: 흡입구
                    sm[7] = Hull.Mat(Hull.Skin.HexMount);
                    Hull.Body("Scoop", t, new Vector3(0f, top - pipeLen - 2f, 0f), Quaternion.identity, PrismSpec.Make(6, 3f, 4f), sm, true);
                    break;
                }

                case ModuleType.Thruster:
                {
                    // 육각 궤도 추진기: 아래 노즐로 분사 (정거장을 해왕성 반대쪽으로 밀어 궤도 유지)
                    var nozzle = new Material(Hull.Mat(Hull.Skin.HexNozzle));   // 추진기마다 따로 (발광 색·깜빡임)
                    nozzle.EnableKeyword("_EMISSION");
                    nozzle.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    nozzle.SetTexture("_EmissionMap", Hull.Tex(Hull.Skin.NozzleGlowBlue));   // v030 하늘색 고정
                    nozzle.SetColor("_EmissionColor", Color.white * 2f);
                    ThrusterBody(t, slot, nozzle);   // v018: 받침·연소실·연료 탱크·배관·짐벌·노즐 벨·방열판
                    Transform flame = FlameQuad(t, slot.Center + Vector3.down * (slot.Shape.Length * 0.5f + 0.05f), out MeshRenderer flameR);
                    go.AddComponent<ThrusterModule>().Init(sec, nozzle, flame, flameR);
                    break;
                }

                case ModuleType.Interceptor:
                case ModuleType.Defense:
                {
                    mount = CutBody(t, slot);   // v015: 위쪽 절반을 잘라 낸 몸체, 장치는 잘린 면 가운데
                    device = go.AddComponent<TurretModule>();
                    device.Init(sec, mount, up, restFwd);
                    break;
                }

                case ModuleType.AuxPower:   // v066 보조 발전 모듈: 잘린 몸체 갑판 위 축전 셀 8기
                    mount = CutBody(t, slot);
                    CapacitorBank(t, mount, up, restFwd);
                    break;

                case ModuleType.RobotArm:
                {
                    // v027 포탑 모듈처럼: 잘린 몸체 갑판 위에 회전대 + 기중기 팔 (아래 팔은 늘 위로 들고, 위 팔만 표적 쪽으로 숙임 → 모듈을 뚫지 않음)
                    mount = CutBody(t, slot);
                    go.AddComponent<RobotArmModule>().Init(sec, ArmDevice(t, mount, up, restFwd, 1), 1, mount, up, restFwd);   // v042 단계가 오르면 RobotArmModule.Restyle
                    break;
                }
            }

            sec.Init(slot.Station, slot, type);
            if (device != null) { device.Rebuild(); sec.RefreshParts(); }   // 1단계 장치 (Init에서 정한 노드)
            if (hangarRig.root != null) go.AddComponent<HangarModule>().Init(sec, hangarRig);
            if (largeRig.root != null)
            {
                if (type == ModuleType.Armory) go.AddComponent<ArmoryModule>().Init(sec, largeRig);
                else if (type == ModuleType.DomeShield) go.AddComponent<DomeShieldModule>().Init(sec, largeRig);
                else go.AddComponent<DroneBayModule>().Init(sec, largeRig);
            }
            if (mannedRig.yaw != null) go.AddComponent<MannedTurret>().Init(sec, mannedRig, type);
            sec.ApplyTier();   // v017: 업그레이드 단계 텍스처 (처음엔 주황)
            slot.Station.Register(sec);
            slot.SetModule(sec);
            GameFlow.MarkBuilt(type);   // v084 모듈 도감 해금 기록 (작전 중에만)
            return sec;
        }

        // v066 축전 셀 8기 (2줄 × 4) · v069 로우폴리
        // v071 단순하게: 텍스처 없는 원통 셀(무광 흰 몸통 + 짙은 띠·뚜껑·단자) + 바깥쪽 작은 청록 표시등 · 낮은 받침 하나 · 노란 모선 뺌
        //       받침이 두 겹(마름모 판 + 사각 판)으로 윗면이 같은 높이라 깜빡이던 것 → 판 하나, 셀은 받침에 살짝 묻음
        private static Material capGlow, cellBody, cellDark, capDeckMat;
        public static void CapacitorBank(Transform t, Vector3 mount, Vector3 up, Vector3 fwd)
        {
            if (capGlow == null) capGlow = GB.Glow(new Color(0.35f, 0.95f, 1f), 2.2f);
            if (cellBody == null) { cellBody = GB.Lit(new Color(0.8f, 0.81f, 0.82f), 0.32f); cellBody.SetFloat("_Metallic", 0.15f); }
            if (cellDark == null) cellDark = GB.Lit(new Color(0.27f, 0.29f, 0.32f), 0.25f);
            if (capDeckMat == null) capDeckMat = GB.Lit(new Color(0.36f, 0.38f, 0.41f), 0.15f);
            Vector3 right = Vector3.Cross(up, fwd).normalized;
            Quaternion rot = Quaternion.LookRotation(fwd, up);
            const float deckH = 0.32f;
            GB.Prim(PrimitiveType.Cube, "CapDeck", t, mount + up * (deckH * 0.5f), new Vector3(2.5f, deckH, 5.3f), capDeckMat, rot.eulerAngles, false);
            const float cellA = 0.34f, cellL = 1.45f;
            PrismSpec cell = PrismSpec.Make(10, cellA, cellL);
            PrismSpec band = PrismSpec.Make(10, cellA + 0.035f, 0.16f);
            PrismSpec term = PrismSpec.Make(6, 0.11f, 0.16f);
            Material[] cellM = Mats(10, cellBody, cellDark), bandM = Mats(10, cellDark, cellDark), termM = Mats(6, cellDark, cellDark);
            for (int i = 0; i < 8; i++)
            {
                int row = i / 4, col = i % 4;
                Vector3 side = right * (row == 0 ? 1f : -1f);
                Vector3 p = mount + up * (deckH - 0.03f + cellL * 0.5f) + fwd * (-1.8f + col * 1.2f) + side * 0.6f;
                Hull.Body("Cell" + i, t, p, rot, cell, cellM, false);
                Hull.Body("CellBand" + i, t, p + up * (cellL * 0.5f - 0.3f), rot, band, bandM, false);
                Hull.Body("CellTerm" + i, t, p + up * (cellL * 0.5f + 0.06f), rot, term, termM, false);
                GB.Prim(PrimitiveType.Cube, "CellLamp" + i, t, p + up * 0.05f + side * (cellA + 0.02f), new Vector3(0.12f, 0.24f, 0.06f), capGlow, Quaternion.LookRotation(side, up).eulerAngles, false);
            }
            GB.Prim(PrimitiveType.Cube, "BusBar", t, mount + up * (deckH + 0.06f), new Vector3(0.22f, 0.2f, 4.8f), cellDark, rot.eulerAngles, false);
        }

        private static Material[] Mats(int sides, Material side, Material cap)
        {
            var m = new Material[sides + 2];
            for (int i = 0; i < sides; i++) m[i] = side;
            m[sides] = m[sides + 1] = cap;
            return m;
        }

        // 기능 모듈 몸체: 옆면 8개에 벽 텍스처 무작위, 안쪽 뚜껑 radial · 바깥 뚜껑 cargo
        private static void SmallBody(Transform t, ModuleSlot slot)
        {
            var m = new Material[10];
            for (int k = 0; k < 8; k++) m[k] = Hull.RandomWall();
            m[8] = Hull.Mat(Hull.Skin.Radial);
            m[9] = Hull.Mat(Hull.Skin.Cargo);
            Hull.Body("Body", t, slot.Center, slot.Rot, slot.Shape, m, true);
        }

        // 궤도 추진기 몸체 (v018 디테일, 예전 통짜 육각 기둥과 같은 높이 6.4m · 같은 받침 폭)
        //  위부터: 받침 블록(1.4m, 단계 패널 · 위 뚜껑 받침 텍스처) → 연소실(2.8m, 추진기 옆 텍스처) + 연료 탱크 4개·배관
        //          → 짐벌 고리 → 노즐 벨(뿔대, 아래 뚜껑 = 노즐 발광 재질, 화염은 그 밑)
        //  테더 쪽(-X)은 버팀 블록이 연결관 끝에 닿고, 바깥쪽(+X)은 방열판 3장. 로컬 +X = 바깥, Y = 위
        private static void ThrusterBody(Transform t, ModuleSlot slot, Material nozzle)
        {
            var root = new GameObject("ThrusterBody").transform;
            root.SetParent(t, false);
            root.localPosition = slot.Center;
            root.localRotation = slot.Rot;
            float A = slot.Shape.Apothem, h = slot.Shape.Length * 0.5f, L = slot.Shape.Length;
            const float capFill = 121f / 128f;
            Material dark = GB.Lit(new Color(0.24f, 0.25f, 0.28f), 0.35f);

            // 받침 블록: 옆 = 단계 패널 32px 두 장씩 (5cm/px), 위·아래 = 받침 텍스처
            const float mountL = 1.4f;
            PrismSpec ms = PrismSpec.Make(6, A, mountL, mountL / (32f * Hull.Px), false, capFill);
            ms.AcrossMin = 0f;
            ms.AcrossMax = slot.Shape.SideLength / (32f * Hull.Px);
            var mm = new Material[8];
            for (int k = 0; k < 6; k++) mm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.PanelJunction : Hull.Skin.PanelHatch);
            mm[6] = mm[7] = Hull.Mat(Hull.Skin.HexMount);
            Hull.Body("Mount", root, new Vector3(0f, h - mountL * 0.5f, 0f), Quaternion.identity, ms, mm, true);

            // 연소실: 추진기 옆 텍스처 아래쪽(경고 줄무늬)을 같은 밀도로
            const float chA = 1.6f, chL = 2.8f;
            float chY = h - mountL - chL * 0.5f;
            PrismSpec cs = PrismSpec.Make(6, chA, chL, chL / L);
            float side = cs.SideLength / (64f * Hull.Px);
            cs.AcrossMin = 0.5f - side * 0.5f;
            cs.AcrossMax = 0.5f + side * 0.5f;
            var cm = new Material[8];
            for (int k = 0; k < 6; k++) cm[k] = Hull.Mat(Hull.Skin.HexSide);
            cm[6] = cm[7] = Hull.Mat(Hull.Skin.HexMount);
            Hull.Body("Chamber", root, new Vector3(0f, chY, 0f), Quaternion.identity, cs, cm, true);

            // 짐벌 고리 + 노즐 벨 (아래로 벌어짐)
            float ringY = chY - chL * 0.5f - 0.15f;
            Hull.Band("Gimbal", root, new Vector3(0f, ringY, 0f), Quaternion.identity, PrismSpec.Make(6, chA + 0.35f, 0.3f), Hull.Mat(Hull.Skin.Bolted), true);
            float bellTop = ringY - 0.15f, bellL = bellTop + h;
            Hull.Frustum("Bell", root, new Vector3(0f, (bellTop - h) * 0.5f, 0f), Quaternion.identity, 6, A / Mathf.Cos(Mathf.PI / 6f) * 0.94f, chA / Mathf.Cos(Mathf.PI / 6f) * 0.95f, bellL,
                Hull.Mat(Hull.Skin.Bolted), nozzle, Hull.Mat(Hull.Skin.HexMount), capFill, true);

            // 연료 탱크 4개 (바깥 ±60° · 테더 쪽 ±120°): 단계 벽 텍스처를 5cm/px로, 위아래 뚜껑 + 연소실로 배관 2개, 받침까지 세움관
            const float tankA = 0.5f, tankL = 2.4f, tankR = chA + 0.9f;
            PrismSpec ts = PrismSpec.Make(6, tankA, tankL, tankL / L, true);
            float tw = ts.SideLength / (32f * Hull.Px);
            ts.AcrossMin = 0.5f - tw * 0.5f;
            ts.AcrossMax = 0.5f + tw * 0.5f;
            int[] faces = { 1, 2, 4, 5 };
            foreach (int f in faces)
            {
                Vector3 dir = Hull.FaceNormal(f, 6);
                Vector3 c = dir * tankR + Vector3.up * chY;
                var tm = new Material[8];
                for (int k = 0; k < 6; k++) tm[k] = Hull.Mat(Hull.Skin.ExtThrusters);
                tm[6] = tm[7] = Hull.Mat(Hull.Skin.Radial);
                Hull.Body("Tank", root, c, Quaternion.identity, ts, tm, true);
                Quaternion along = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);   // 원기둥 축(Y)을 dir로
                float gap = tankR - tankA - chA;
                for (int s = -1; s <= 1; s += 2)
                    GB.Prim(PrimitiveType.Cylinder, "Pipe", root, dir * (chA + gap * 0.5f) + Vector3.up * (chY + s * 0.7f), new Vector3(0.16f, gap * 0.5f + 0.05f, 0.16f), dark, along.eulerAngles, false);
                float riser = (h - mountL) - (chY + tankL * 0.5f);
                GB.Prim(PrimitiveType.Cylinder, "Riser", root, c + Vector3.up * (tankL * 0.5f + riser * 0.5f), new Vector3(0.2f, riser * 0.5f + 0.05f, 0.2f), dark, default, false);
            }

            // 테더 쪽 버팀 블록: 연소실 옆면에서 연결관 끝(받침 폭)까지
            Vector3 back = Hull.FaceNormal(3, 6);
            GB.Prim(PrimitiveType.Cube, "Strut", root, back * ((chA + A) * 0.5f), new Vector3(A - chA + 0.1f, Hull.JointSize, Hull.JointSize), Hull.Mat(Hull.Skin.PanelJunction), default, true);

            // 바깥쪽 방열판 3장 (128×32 방열 벽 텍스처 비율 4:1)
            Vector3 outv = Hull.FaceNormal(0, 6);
            for (int i = -1; i <= 1; i++)
                GB.Prim(PrimitiveType.Cube, "Radiator", root, outv * (chA + 1f) + Vector3.up * (chY + i * 0.8f), new Vector3(2f, 0.5f, 0.08f), Hull.Mat(Hull.Skin.ExtRadiator), default, false);
            // v028 v027의 연소실 발광 띠는 덧붙인 발광 판처럼 어색해 뺌 (노즐 텍스처 발광만)
        }

        // v027 융합로 코어 꾸밈 (자리·연결 위치는 그대로, 겉모습만 크게):
        //  - 위아래 끝에 굵은 팔각 장갑 고리 (변심거리 4.7m, 높이 1m) → 코어가 한 치수 커 보임. 고리 가운데 발광 띠 (청록)
        //  - 고리 여덟 귀퉁이 위에 작은 표시등. 발광은 CoreGlow가 내구도·맥동에 맞춰 같이 밝힘
        //  - (v028 대각 면 반응로 창은 덧붙인 발광 판처럼 보여 뺌. 코어 본래 주황 발광은 텍스처 그대로)
        //  * 위 자리 모듈의 곁가지(바닥 y≈3.5)·가로 모듈 곁가지(위 y≈2.1)·연결관(±0.8)과 안 겹치게 y 2.2~3.2 안에만
        private static void CoreDress(Transform t, ModuleSlot slot, CoreGlow cg)
        {
            float h = slot.Shape.Length * 0.5f;
            const float collarA = 4.7f, collarL = 1.04f;   // 코어 끝보다 2cm 더 나와 뚜껑이 겹쳐 깜빡이지 않게
            Color cyan = new Color(0.35f, 0.95f, 1f);
            Material glow = GB.Glow(cyan, 2.4f);
            cg.AddGlow(glow, cyan * 2.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                float y = s * (h + 0.02f - collarL * 0.5f);
                var cm = new Material[10];
                for (int k = 0; k < 8; k++) cm[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.Bolted : Hull.Skin.Manifold);
                cm[8] = cm[9] = Hull.Mat(Hull.Skin.ReactorCap);
                Hull.Body("CoreCollar", t, slot.Center + Vector3.up * y, slot.Rot, PrismSpec.Make(8, collarA, collarL, 0.5f), cm, true);
                Hull.Band("CollarGlow", t, slot.Center + Vector3.up * y, slot.Rot, PrismSpec.Make(8, collarA + 0.04f, 0.16f), glow, false);
                float cr = (collarA - 0.25f) / Mathf.Cos(Mathf.PI / 8f);
                for (int k = 0; k < 8; k++)
                {
                    float a = (k + 0.5f) * Mathf.PI / 4f;
                    Vector3 corner = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * cr;
                    GB.Prim(PrimitiveType.Cube, "CollarLight", t, slot.Center + corner + Vector3.up * (y + s * (collarL * 0.5f + 0.06f)), Vector3.one * 0.18f, glow, default, false);
                }
            }
        }

        // v027 궤도 테더 본체 꾸밈 (채집관 말고 정거장에 붙은 부분): 권양기·흡입구처럼
        //  - 위·아래 끝 경고 띠 고리, 네 축 면(±X·±Z, 추진기는 대각이라 비어 있음)에 감개 상자
        //  - 아래 끝에서 채집관으로 좁아지는 팔각 깔때기 (추진기 노즐보다 안쪽 반지름 4.1m 안)
        //  - v028 발광 틈·흡입 고리는 뺌 (화면에서 노랗게 날아가 너무 튐)
        private static void TetherDress(Transform t, ModuleSlot slot)
        {
            float h = slot.Shape.Length * 0.5f;
            Vector3 c = slot.Center;
            for (int s = -1; s <= 1; s += 2)
                Hull.Band("WinchBand", t, c + Vector3.up * (s * (h - 0.45f)), Quaternion.identity, PrismSpec.Make(8, Hull.BigApothem + 0.3f, 0.5f), Hull.Mat(Hull.Skin.Hazard), true);
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (Vector3 d in axes)
            {
                Vector3 e = Quaternion.LookRotation(d).eulerAngles;
                GB.Prim(PrimitiveType.Cube, "Spool", t, c + d * (Hull.BigApothem + 0.4f), new Vector3(2.2f, 3.2f, 0.8f), Hull.Mat(Hull.Skin.Manifold), e, true);
            }
            const float funL = 2.0f;
            float rTop = Hull.BigApothem / Mathf.Cos(Mathf.PI / 8f) * 0.97f, rBot = 1.7f;
            Hull.Frustum("Funnel", t, c + Vector3.down * (h + funL * 0.5f + 0.03f), Quaternion.identity, 8, rBot, rTop, funL,
                Hull.Mat(Hull.Skin.Bolted), Hull.Mat(Hull.Skin.HexMount), Hull.Mat(Hull.Skin.Radial), 1f, true);
        }

        // v027 로봇팔 장치: 받침판 → 회전대(yaw: 좌우만) → 어깨(아래 팔, 늘 35~75° 들림) → 팔꿈치(위 팔, 표적 쪽으로 숙임 -15° 까지) → 용접 헤드·발광 끝
        //  v042 단계별 모양 (레벨 단계 = 텍스처 단계: 1단계 Lv1~2 · 2단계 Lv3~4 · 3단계 Lv5, 사용자 참고 그림)
        //   1단계: 예전 기중기 팔
        //   2단계(옵션 B): 갑판 위 레일 + 미끄러지는 받침대(수리 대상 쪽으로) · 주황 띠 흰 산업용 팔 · 공구 머리(집게 두 손가락) · 하늘색 경광등 · 공구 선반
        //   3단계(옵션 A): 팔각 받침(경고 줄무늬) · 뒤 발전기 · 검은 두 줄 들보 + 유압 실린더 · 흰 덮개판 · 하늘색 손목 고리 · 세 손가락 집게(수리 땐 벌어짐)
        //  관절 자리(회전대·어깨 1.05m·팔꿈치 3.2m·끝 3.1m)는 셋 다 같음 → RobotArmModule 움직임 그대로. 장치는 ArmDevice 아래 한 묶음(단계가 바뀌면 통째로 바꿈)
        public struct ArmRig { public Transform root, slide, yaw, shoulder, elbow, tip; public Transform[] claw; }

        public static ArmRig ArmDevice(Transform t, Vector3 mount, Vector3 up, Vector3 restFwd, int style)
        {
            var r = new ArmRig();
            r.root = new GameObject("ArmDevice").transform;
            r.root.SetParent(t, false);
            ArmMats();
            // v057 포인트 색: 2단계 노랑 · 3단계 파랑 (다른 모듈 단계 색과 같게, 예전엔 둘 다 주황)
            armAccent = style >= 3 ? armBlue : style == 2 ? armYellow : armOrange;
            armStripeCur = style >= 3 ? armStripeBlue : style == 2 ? armStripeYellow : armStripe;
            if (style >= 3) ArmHeavy(ref r, mount, up, restFwd);
            else if (style == 2) ArmRail(ref r, mount, up, restFwd);
            else ArmCrane(ref r, mount, up, restFwd);
            return r;
        }

        private static void ArmCrane(ref ArmRig r, Vector3 mount, Vector3 up, Vector3 restFwd)
        {
            Transform t = r.root;
            GB.Prim(PrimitiveType.Cube, "ArmBase", t, mount + up * 0.12f, new Vector3(1.7f, 0.24f, 1.7f), Hull.Mat(Hull.Skin.PanelXbrace), default, false);
            r.yaw = Pivot(t, "ArmYaw", mount + up * 0.24f, restFwd, up);
            GB.Prim(PrimitiveType.Cube, "Turntable", r.yaw, new Vector3(0f, 0.22f, 0f), new Vector3(1.4f, 0.44f, 1.4f), Hull.Mat(Hull.Skin.Manifold), default, false);
            GB.Prim(PrimitiveType.Cube, "Housing", r.yaw, new Vector3(0f, 0.85f, -0.1f), new Vector3(1.0f, 0.85f, 1.3f), Hull.Mat(Hull.Skin.Locker), default, false);
            GB.Prim(PrimitiveType.Cube, "Counterweight", r.yaw, new Vector3(0f, 0.8f, -0.95f), new Vector3(1.1f, 0.65f, 0.55f), Hull.Mat(Hull.Skin.Bolted), default, false);
            GB.Prim(PrimitiveType.Cube, "ArmLight", r.yaw, new Vector3(0f, 1.32f, -0.95f), Vector3.one * 0.16f, GB.Glow(new Color(0.4f, 1f, 0.55f), 2f), default, false);
            r.shoulder = Pivot(r.yaw, "Shoulder", Vector3.zero, Vector3.forward, Vector3.up);
            r.shoulder.localPosition = new Vector3(0f, 1.05f, 0.35f);
            GB.Prim(PrimitiveType.Cube, "ShoulderJoint", r.shoulder, Vector3.zero, new Vector3(1.15f, 0.5f, 0.5f), Hull.Mat(Hull.Skin.PanelJunction), default, false);
            GB.Prim(PrimitiveType.Cube, "Boom1", r.shoulder, new Vector3(0f, 0f, 1.6f), new Vector3(0.38f, 0.38f, 3.2f), Hull.Mat(Hull.Skin.Hazard), default, false);
            GB.Prim(PrimitiveType.Cube, "Boom1Rail", r.shoulder, new Vector3(0f, 0.24f, 1.5f), new Vector3(0.14f, 0.1f, 2.6f), Hull.Mat(Hull.Skin.PanelJunction), default, false);
            r.elbow = Pivot(r.shoulder, "Elbow", new Vector3(0f, 0f, 3.2f), Vector3.forward, Vector3.up);
            GB.Prim(PrimitiveType.Cube, "ElbowJoint", r.elbow, Vector3.zero, new Vector3(0.62f, 0.5f, 0.5f), Hull.Mat(Hull.Skin.PanelJunction), default, false);
            GB.Prim(PrimitiveType.Cube, "Boom2", r.elbow, new Vector3(0f, 0f, 1.25f), new Vector3(0.3f, 0.3f, 2.5f), Hull.Mat(Hull.Skin.Hazard), default, false);
            GB.Prim(PrimitiveType.Cube, "Welder", r.elbow, new Vector3(0f, 0f, 2.65f), new Vector3(0.44f, 0.44f, 0.5f), Hull.Mat(Hull.Skin.PanelHatch), default, false);
            GB.Prim(PrimitiveType.Cube, "WelderTip", r.elbow, new Vector3(0f, 0f, 2.98f), Vector3.one * 0.2f, GB.Glow(new Color(0.4f, 1f, 0.55f), 2.5f), default, false);
            r.tip = Point(r.elbow, "Tip", new Vector3(0f, 0f, 3.1f));
        }

        // ── v042 팔 재질·도형 ──
        private static readonly Color ArmWhite = new Color(0.93f, 0.93f, 0.9f), ArmDarkTint = new Color(0.5f, 0.52f, 0.56f);
        private static Material armWhite, armDark, armOrange, armSteel, armStripe, armCyan, armGreen;
        private static Material armYellow, armBlue, armStripeYellow, armStripeBlue, armAccent, armStripeCur;   // v057 단계 포인트 색
        private static readonly System.Collections.Generic.Dictionary<string, Mesh> tiledBoxes = new System.Collections.Generic.Dictionary<string, Mesh>();

        private static void ArmMats()
        {
            if (armWhite != null) return;
            armWhite = GB.Lit(ArmWhite, 0.25f);
            armDark = GB.Lit(new Color(0.2f, 0.21f, 0.24f), 0.3f);
            armOrange = GB.Lit(new Color(0.95f, 0.5f, 0.15f), 0.2f);
            armSteel = GB.Lit(new Color(0.62f, 0.65f, 0.7f), 0.6f);
            armSteel.SetFloat("_Metallic", 0.6f);
            armCyan = GB.Glow(new Color(0.35f, 0.95f, 1f), 2.6f);
            armGreen = GB.Glow(new Color(0.4f, 1f, 0.55f), 2.5f);
            // 경고 줄무늬 (주황·검정 대각선 16×16, 점 필터, 반복). 상자에는 0.8m에 한 장
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "ArmStripes" };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    px[y * 16 + x] = ((x + y) / 4) % 2 == 0 ? new Color32(240, 140, 42, 255) : new Color32(42, 44, 48, 255);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            armStripe = GB.Lit(Color.white, 0.2f);
            armStripe.SetTexture("_BaseMap", tex);
            armYellow = GB.Lit(new Color(0.98f, 0.8f, 0.16f), 0.2f);
            armBlue = GB.Lit(new Color(0.2f, 0.5f, 1f), 0.2f);
            armStripeYellow = StripeMat(new Color32(248, 204, 40, 255), "ArmStripesYellow");
            armStripeBlue = StripeMat(new Color32(52, 128, 255, 255), "ArmStripesBlue");
            armAccent = armOrange;
            armStripeCur = armStripe;
        }

        private static Material StripeMat(Color32 c, string name)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = name };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    px[y * 16 + x] = ((x + y) / 4) % 2 == 0 ? c : new Color32(42, 44, 48, 255);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            Material m = GB.Lit(Color.white, 0.2f);
            m.SetTexture("_BaseMap", tex);
            return m;
        }

        // 정거장 텍스처를 같은 밀도(1px = 5cm)로 잘라 붙인 상자 (Enemy.SkinBox) — 흰 판·검은 배관
        private static GameObject SkinPart(Transform parent, string name, Vector3 pos, Vector3 size, Hull.Skin skin, Color tint, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.AddComponent<MeshFilter>().sharedMesh = Enemy.SkinBox(size, skin, name);
            go.AddComponent<MeshRenderer>().sharedMaterial = Enemy.SkinMat(skin, tint);
            return go;
        }

        // 반복 텍스처 상자 (줄무늬): UV = 면 크기 / tile
        private static GameObject TiledPart(Transform parent, string name, Vector3 pos, Vector3 size, Material m, float tile, Vector3 euler = default)
        {
            string key = $"{size.x:0.00}_{size.y:0.00}_{size.z:0.00}_{tile:0.00}";
            if (!tiledBoxes.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                // 면 6개 × 꼭짓점 4개 (면마다 법선). Unity 앞면 = Cross(b-a, c-a)가 바깥(법선) 쪽
                var v = new Vector3[24]; var n = new Vector3[24]; var uv = new Vector2[24]; var tr = new int[36];
                Vector3 h = size * 0.5f;
                Vector3[] fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                for (int f = 0; f < 6; f++)
                {
                    Vector3 N = fn[f];
                    Vector3 U = Mathf.Abs(N.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, N);
                    Vector3 V = Vector3.Cross(N, U);
                    for (int k = 0; k < 4; k++)
                    {
                        float su = k == 1 || k == 2 ? 1f : -1f, sv = k >= 2 ? 1f : -1f;
                        Vector3 p = Vector3.Scale(N + U * su + V * sv, h);
                        v[f * 4 + k] = p;
                        n[f * 4 + k] = N;
                        uv[f * 4 + k] = new Vector2(Vector3.Dot(p, U), Vector3.Dot(p, V)) / tile;
                    }
                    int b0 = f * 4;
                    tr[f * 6] = b0; tr[f * 6 + 1] = b0 + 1; tr[f * 6 + 2] = b0 + 2; tr[f * 6 + 3] = b0; tr[f * 6 + 4] = b0 + 2; tr[f * 6 + 5] = b0 + 3;
                    if (Vector3.Dot(Vector3.Cross(v[b0 + 1] - v[b0], v[b0 + 2] - v[b0]), N) < 0f)   // 안쪽을 보면 뒤집음
                    { tr[f * 6 + 1] = b0 + 2; tr[f * 6 + 2] = b0 + 1; tr[f * 6 + 4] = b0 + 3; tr[f * 6 + 5] = b0 + 2; }
                }
                mesh = new Mesh { name = "Tiled_" + key, vertices = v, normals = n, uv = uv, triangles = tr };
                mesh.RecalculateBounds();
                tiledBoxes[key] = mesh;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, Vector3 euler = default)
            => GB.Prim(PrimitiveType.Cube, name, parent, pos, size, m, euler, false);

        // 팔각 기둥 (축 = 로컬 y, euler로 돌림): 관절 덮개·받침·손목
        private static GameObject Oct(Transform parent, string name, Vector3 pos, Vector3 euler, float apothem, float length, Material m)
        {
            var ms = new Material[10];
            for (int i = 0; i < ms.Length; i++) ms[i] = m;
            return Hull.Body(name, parent, pos, Quaternion.Euler(euler), PrismSpec.Make(8, apothem, length), ms, false);
        }

        // 2단계 (옵션 B): 레일 위 산업용 팔
        private static void ArmRail(ref ArmRig r, Vector3 mount, Vector3 up, Vector3 restFwd)
        {
            ArmMats();
            Transform t = r.root;
            Vector3 eul = Quaternion.LookRotation(restFwd, up).eulerAngles, right = Vector3.Cross(up, restFwd).normalized;
            // 레일 두 줄 + 가운데 홈판 (갑판 길이 방향)
            SkinPart(t, "RailBed", mount + up * 0.03f, new Vector3(1.3f, 0.06f, 4.3f), Hull.Skin.Bolted, ArmDarkTint, eul);
            for (int s = -1; s <= 1; s += 2)
            {
                SkinPart(t, "Rail", mount + right * (s * 0.72f) + up * 0.1f, new Vector3(0.16f, 0.16f, 4.4f), Hull.Skin.Manifold, ArmDarkTint, eul);
                Box(t, "RailStop", mount + right * (s * 0.72f) + up * 0.14f + restFwd * 2.25f, new Vector3(0.22f, 0.24f, 0.12f), armAccent, eul);
                Box(t, "RailStop", mount + right * (s * 0.72f) + up * 0.14f - restFwd * 2.25f, new Vector3(0.22f, 0.24f, 0.12f), armAccent, eul);
            }
            // 공구 선반 (레일 옆 뒤쪽)
            Transform rack = Pivot(t, "ToolRack", mount + right * 1.4f - restFwd * 1.25f, restFwd, up);
            for (int i = 0; i < 4; i++)
                Box(rack, "Post", new Vector3((i % 2 == 0 ? -0.26f : 0.26f), 0.45f, (i < 2 ? -0.32f : 0.32f)), new Vector3(0.05f, 0.9f, 0.05f), armDark);
            Box(rack, "Shelf", new Vector3(0f, 0.38f, 0f), new Vector3(0.58f, 0.04f, 0.7f), armDark);
            Box(rack, "Shelf", new Vector3(0f, 0.86f, 0f), new Vector3(0.58f, 0.04f, 0.7f), armDark);
            Box(rack, "ToolBox", new Vector3(-0.1f, 0.48f, 0.12f), new Vector3(0.22f, 0.16f, 0.28f), armAccent);
            Box(rack, "ToolBox", new Vector3(0.12f, 0.95f, -0.12f), new Vector3(0.18f, 0.14f, 0.22f), armWhite);
            GB.Prim(PrimitiveType.Cylinder, "Canister", rack, new Vector3(0.14f, 0.52f, -0.18f), new Vector3(0.12f, 0.12f, 0.12f), armSteel, default, false);
            // 미끄러지는 받침대 (+ 하늘색 경광등)
            r.slide = Pivot(t, "ArmSlide", mount + up * 0.18f, restFwd, up);
            SkinPart(r.slide, "Carriage", new Vector3(0f, 0.12f, 0f), new Vector3(1.6f, 0.24f, 1.5f), Hull.Skin.Locker, ArmWhite);
            for (int s = -1; s <= 1; s += 2) Box(r.slide, "Skirt", new Vector3(s * 0.82f, 0.06f, 0f), new Vector3(0.08f, 0.22f, 1.5f), armDark);
            Box(r.slide, "BeaconBase", new Vector3(0.55f, 0.3f, -0.55f), new Vector3(0.24f, 0.1f, 0.24f), armDark);
            Oct(r.slide, "Beacon", new Vector3(0.55f, 0.45f, -0.55f), Vector3.zero, 0.09f, 0.2f, armCyan);
            // 회전대: 흰 팔각 + 주황 띠 · 어깨 상자 · 관절 덮개
            r.yaw = Pivot(r.slide, "ArmYaw", new Vector3(0f, 0.24f, 0f), Vector3.forward, Vector3.up);
            Oct(r.yaw, "Turntable", new Vector3(0f, 0.15f, 0f), Vector3.zero, 0.62f, 0.3f, armWhite);
            Oct(r.yaw, "TurnBand", new Vector3(0f, 0.34f, 0f), Vector3.zero, 0.64f, 0.12f, armAccent);
            SkinPart(r.yaw, "ShoulderHousing", new Vector3(0f, 0.72f, 0.05f), new Vector3(0.85f, 0.72f, 0.8f), Hull.Skin.Locker, ArmWhite);
            Oct(r.yaw, "ShoulderCap", new Vector3(0f, 1.05f, 0.35f), new Vector3(0f, 0f, 90f), 0.3f, 1.05f, armDark);
            r.shoulder = Pivot(r.yaw, "Shoulder", new Vector3(0f, 1.05f, 0.35f), Vector3.forward, Vector3.up);
            // 아래 팔: 흰 몸 + 주황 띠 + 위 검은 줄
            SkinPart(r.shoulder, "Boom1", new Vector3(0f, 0f, 1.6f), new Vector3(0.42f, 0.42f, 3.0f), Hull.Skin.Locker, ArmWhite);
            Box(r.shoulder, "Boom1Band", new Vector3(0f, 0f, 1.5f), new Vector3(0.46f, 0.46f, 0.55f), armAccent);
            SkinPart(r.shoulder, "Boom1Spine", new Vector3(0f, 0.24f, 1.6f), new Vector3(0.2f, 0.06f, 2.6f), Hull.Skin.Manifold, ArmDarkTint);
            r.elbow = Pivot(r.shoulder, "Elbow", new Vector3(0f, 0f, 3.2f), Vector3.forward, Vector3.up);
            Oct(r.elbow, "ElbowCap", Vector3.zero, new Vector3(0f, 0f, 90f), 0.27f, 0.8f, armDark);
            // 위 팔 + 손목 + 공구 머리 (주황, 두 손가락)
            SkinPart(r.elbow, "Boom2", new Vector3(0f, 0f, 1.2f), new Vector3(0.34f, 0.34f, 2.2f), Hull.Skin.Locker, ArmWhite);
            Box(r.elbow, "Boom2Band", new Vector3(0f, 0f, 0.5f), new Vector3(0.38f, 0.38f, 0.4f), armAccent);
            Oct(r.elbow, "WristCap", new Vector3(0f, 0f, 2.35f), new Vector3(0f, 0f, 90f), 0.2f, 0.6f, armDark);
            Box(r.elbow, "ToolHead", new Vector3(0f, 0f, 2.65f), new Vector3(0.38f, 0.32f, 0.36f), armAccent);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(r.elbow, "Finger", new Vector3(s * 0.12f, -0.04f, 2.95f), new Vector3(0.08f, 0.1f, 0.32f), armDark);
                Box(r.elbow, "FingerPad", new Vector3(s * 0.12f, -0.04f, 3.12f), new Vector3(0.09f, 0.11f, 0.06f), armAccent);
            }
            Box(r.elbow, "WelderTip", new Vector3(0f, 0.06f, 3.0f), Vector3.one * 0.12f, armGreen);
            r.tip = Point(r.elbow, "Tip", new Vector3(0f, 0f, 3.1f));
        }

        // 3단계 (옵션 A): 유압 중장비 팔 + 세 손가락 집게
        private static void ArmHeavy(ref ArmRig r, Vector3 mount, Vector3 up, Vector3 restFwd)
        {
            ArmMats();
            Transform t = r.root;
            Vector3 eul = Quaternion.LookRotation(restFwd, up).eulerAngles;
            Quaternion q = Quaternion.LookRotation(restFwd, up);
            SkinPart(t, "BasePlate", mount + up * 0.07f, new Vector3(2.0f, 0.14f, 2.0f), Hull.Skin.Bolted, ArmDarkTint, eul);
            Oct(t, "Pedestal", mount + up * 0.4f, q.eulerAngles, 0.85f, 0.52f, armWhite);
            Oct(t, "PedestalStripe", mount + up * 0.24f, q.eulerAngles, 0.87f, 0.16f, armStripeCur);
            r.yaw = Pivot(t, "ArmYaw", mount + up * 0.66f, restFwd, up);
            Oct(r.yaw, "Turret", new Vector3(0f, 0.16f, 0f), Vector3.zero, 0.7f, 0.32f, armWhite);
            Oct(r.yaw, "TurretStripe", new Vector3(0f, 0.36f, 0f), Vector3.zero, 0.72f, 0.1f, armStripeCur);
            SkinPart(r.yaw, "ShoulderBlock", new Vector3(0f, 0.72f, 0.1f), new Vector3(1.0f, 0.75f, 0.95f), Hull.Skin.Manifold, ArmDarkTint);
            // 뒤 발전기 (흰 상자 + 줄무늬 + 검은 통풍구)
            SkinPart(r.yaw, "Generator", new Vector3(0f, 0.62f, -0.85f), new Vector3(1.0f, 0.78f, 0.72f), Hull.Skin.Locker, ArmWhite);
            TiledPart(r.yaw, "GeneratorStripe", new Vector3(0f, 0.36f, -0.85f), new Vector3(1.02f, 0.24f, 0.74f), armStripeCur, 0.8f);
            Box(r.yaw, "GeneratorVent", new Vector3(0f, 0.72f, -1.22f), new Vector3(0.6f, 0.32f, 0.04f), armDark);
            Oct(r.yaw, "ShoulderCap", new Vector3(0f, 0.85f, 0.35f), new Vector3(0f, 0f, 90f), 0.42f, 1.3f, armDark);
            r.shoulder = Pivot(r.yaw, "Shoulder", new Vector3(0f, 0.85f, 0.35f), Vector3.forward, Vector3.up);
            // 아래 팔: 검은 두 줄 들보 + 흰 덮개판(양 끝 줄무늬) + 아래 유압 실린더
            for (int s = -1; s <= 1; s += 2) SkinPart(r.shoulder, "Beam", new Vector3(s * 0.2f, 0f, 1.6f), new Vector3(0.16f, 0.42f, 3.1f), Hull.Skin.Manifold, ArmDarkTint);
            SkinPart(r.shoulder, "Cover", new Vector3(0f, 0.25f, 1.7f), new Vector3(0.5f, 0.08f, 2.2f), Hull.Skin.Locker, ArmWhite);
            TiledPart(r.shoulder, "CoverStripe", new Vector3(0f, 0.26f, 0.75f), new Vector3(0.52f, 0.09f, 0.45f), armStripeCur, 0.8f);
            TiledPart(r.shoulder, "CoverStripe", new Vector3(0f, 0.26f, 2.65f), new Vector3(0.52f, 0.09f, 0.45f), armStripeCur, 0.8f);
            GB.Prim(PrimitiveType.Cylinder, "Hydraulic", r.shoulder, new Vector3(0f, -0.3f, 1.5f), new Vector3(0.14f, 1.1f, 0.14f), armDark, new Vector3(90f, 0f, 0f), false);
            GB.Prim(PrimitiveType.Cylinder, "Piston", r.shoulder, new Vector3(0f, -0.3f, 2.5f), new Vector3(0.08f, 0.45f, 0.08f), armSteel, new Vector3(90f, 0f, 0f), false);
            Box(r.shoulder, "HydMount", new Vector3(0f, -0.22f, 0.4f), new Vector3(0.18f, 0.18f, 0.18f), armDark);
            Box(r.shoulder, "HydMount", new Vector3(0f, -0.22f, 2.95f), new Vector3(0.18f, 0.18f, 0.18f), armDark);
            r.elbow = Pivot(r.shoulder, "Elbow", new Vector3(0f, 0f, 3.2f), Vector3.forward, Vector3.up);
            Oct(r.elbow, "ElbowCap", Vector3.zero, new Vector3(0f, 0f, 90f), 0.34f, 1.0f, armDark);
            // 위 팔: 흰 몸 + 줄무늬 띠 + 옆 검은 레일
            SkinPart(r.elbow, "Boom2", new Vector3(0f, 0f, 1.15f), new Vector3(0.36f, 0.38f, 2.2f), Hull.Skin.Locker, ArmWhite);
            TiledPart(r.elbow, "Boom2Stripe", new Vector3(0f, 0f, 0.6f), new Vector3(0.4f, 0.42f, 0.35f), armStripeCur, 0.8f);
            for (int s = -1; s <= 1; s += 2) Box(r.elbow, "Boom2Rail", new Vector3(s * 0.2f, 0f, 1.3f), new Vector3(0.06f, 0.2f, 1.8f), armDark);
            // 손목 (흰 팔각 + 하늘색 발광 고리) + 세 손가락 집게
            Oct(r.elbow, "Wrist", new Vector3(0f, 0f, 2.4f), new Vector3(90f, 0f, 0f), 0.24f, 0.3f, armWhite);
            Oct(r.elbow, "WristGlow", new Vector3(0f, 0f, 2.58f), new Vector3(90f, 0f, 0f), 0.26f, 0.08f, armCyan);
            Oct(r.elbow, "ClawHub", new Vector3(0f, 0f, 2.68f), new Vector3(90f, 0f, 0f), 0.2f, 0.12f, armDark);
            r.claw = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                Transform f = Pivot(r.elbow, "Finger" + i, new Vector3(0f, 0f, 2.72f), Vector3.forward, Quaternion.AngleAxis(i * 120f, Vector3.forward) * Vector3.up);
                Box(f, "Prox", new Vector3(0f, 0.2f, 0.16f), new Vector3(0.1f, 0.1f, 0.36f), armDark, new Vector3(-25f, 0f, 0f));
                Box(f, "Dist", new Vector3(0f, 0.27f, 0.44f), new Vector3(0.08f, 0.08f, 0.3f), armDark, new Vector3(30f, 0f, 0f));
                r.claw[i] = f;
            }
            Box(r.elbow, "WelderTip", new Vector3(0f, 0f, 3.0f), Vector3.one * 0.12f, armGreen);
            r.tip = Point(r.elbow, "Tip", new Vector3(0f, 0f, 3.1f));
        }

        // 요격·방어 모듈 몸체 (v015): 장치가 얹혀 쓸데없이 커 보이던 부피를 줄임
        //  - 가로 모듈: 연결부(안쪽 끝)만 짧은 팔각 기둥(1.6m) + 나머지는 위쪽 절반을 잘라 낸 반쪽 기둥 → 장치는 잘린 면(갑판) 가운데
        //  - 세운 모듈(위 자리): 위쪽 절반을 잘라 길이 절반인 기둥 → 장치는 그 위 뚜껑 가운데
        //  돌려주는 값: 장치가 놓일 곳 (자리 기준)
        public const float CollarLength = 32f * Hull.Px;

        private static Vector3 CutBody(Transform t, ModuleSlot slot)
        {
            PrismSpec sh = slot.Shape;
            float L = sh.Length;
            if (slot.Vertical)
            {
                var vm = new Material[10];
                for (int k = 0; k < 8; k++) vm[k] = Hull.RandomWall();
                vm[8] = Hull.Mat(Hull.Skin.Radial);
                vm[9] = Hull.Mat(Hull.Skin.Cargo);
                Hull.Body("Body", t, slot.Center - slot.Axis * (L * 0.25f), slot.Rot, PrismSpec.Make(sh.Sides, sh.Apothem, L * 0.5f, 0.5f, true), vm, true);
                return slot.Center;
            }
            float Lc = CollarLength, Lh = L - Lc;
            var cm = new Material[10];
            for (int k = 0; k < 8; k++) cm[k] = Hull.RandomWall();
            cm[8] = Hull.Mat(Hull.Skin.Radial);
            cm[9] = Hull.Mat(Hull.Skin.PanelHatch);   // 갑판 쪽으로 보이는 위 절반 벽
            Hull.Body("Collar", t, slot.InnerEnd + slot.Axis * (Lc * 0.5f), slot.Rot, PrismSpec.Make(sh.Sides, sh.Apothem, Lc, Lc / L, true), cm, true);
            var hm = new Material[11];
            for (int k = 0; k < 8; k++) hm[k] = Hull.RandomWall();
            hm[8] = Hull.Mat(Hull.Skin.Radial);
            hm[9] = Hull.Mat(Hull.Skin.Cargo);
            hm[10] = Hull.Mat(Hull.Skin.PanelXbrace);   // 갑판
            Vector3 c = slot.Center + slot.Axis * (Lc * 0.5f);
            Hull.HalfBody("Body", t, c, slot.Rot, PrismSpec.Make(sh.Sides, sh.Apothem, Lh, Lh / L, true), hm, true);
            return c;
        }

        // 융합로 코어: 옆면 8개 fusion_reactor_side(위아래 2장), 위·아래 fusion_reactor_cap
        private static Material[] CoreSkin()
        {
            var m = new Material[10];
            for (int k = 0; k < 8; k++) m[k] = Hull.Mat(Hull.Skin.ReactorSide);
            m[8] = m[9] = Hull.Mat(Hull.Skin.ReactorCap);
            return m;
        }

        // 노즐 아래 화염: 32×32 4칸 애니메이션 스프라이트를 붙인 판 하나 (위 끝 = 노즐, 아래로 뻗음)
        //  판은 추진 축을 중심으로 카메라 쪽으로 돌림, 색·크기·칸은 ThrusterModule이 레벨에 맞춰 정함
        private static Mesh flameMesh;

        private static Transform FlameQuad(Transform parent, Vector3 localPos, out MeshRenderer mr)
        {
            if (flameMesh == null)
            {
                flameMesh = new Mesh { name = "FlameQuad" };
                flameMesh.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, -1f, 0f), new Vector3(-0.5f, -1f, 0f) };
                flameMesh.uv = new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) };
                flameMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                flameMesh.RecalculateNormals();
                flameMesh.RecalculateBounds();
            }
            var go = new GameObject("Flame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = flameMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<NoTint>();
            return go.transform;
        }

        // 테더 흡입 모듈: hazard·bolted 번갈아, 코어 쪽 radial · 아래(채집관 쪽) cargo
        private static Material[] TetherSkin()
        {
            var m = new Material[10];
            for (int k = 0; k < 8; k++) m[k] = Hull.Mat(k % 2 == 0 ? Hull.Skin.Hazard : Hull.Skin.Bolted);
            m[8] = Hull.Mat(Hull.Skin.Radial);
            m[9] = Hull.Mat(Hull.Skin.Cargo);
            return m;
        }

        // 회전축: 앞(z)이 겨누는 방향, 위(y)가 장치가 붙은 면의 바깥 (세상 위)
        public static Transform Pivot(Transform parent, string name, Vector3 localPos, Vector3 fwd, Vector3 up)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = localPos;
            p.localRotation = Quaternion.LookRotation(fwd, up);
            return p;
        }

        public static Transform Point(Transform parent, string name, Vector3 localPos)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = localPos;
            return p;
        }
    }
}
