using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 모듈 자리 하나의 위치·모양
    public struct SlotGeom
    {
        public Vector3 Dir;          // 붙은 방향 (도식·장치 기본 방향)
        public Vector3 Center;       // 모듈 가운데 (정거장 기준)
        public Quaternion Rot;       // 모듈 축(로컬 Y)
        public PrismSpec Shape;
        public bool HasJoint;        // 앞 모듈과 이어 주는 사각 연결관
        public Vector3 JointCenter;
        public Quaternion JointRot;
        public float JointLen;       // v054 연결관 길이 (0 = 1.6m) — 추진기 버팀대는 길게
        public bool Special;         // v059 사령부 대각 특수 모듈 자리 (격납고) — 굵은 사각 붐 + 도킹 고리 (일반 연결관과 다른 모양·크기)
    }

    // 정거장 모듈 자리
    //  - 코어(가운데) · 궤도 테더(아래) · 테더 대각선 궤도 추진기 4개: 정해진 자리
    //  - 코어 사방·위: 기능 모듈 자리 (작은 팔각). 비어 있으면 긴 사각 트러스가 보이고 전술 뷰에서 눌러 건설
    //  - 연결관(사각, 1.6m)은 자리에 붙어 있음: 맞으면 그 자리 모듈(없으면 코어)이 깎임
    //  - v016 확장: 기능 모듈을 지으면 그 가장자리에 연결관 + 빈 자리가 생김 (가로 모듈: 바깥 끝 앞 · 연결부 양옆 / 세운 모듈: 연결부 사방)
    //    부모 자리에 모듈이 없거나 잃으면 자식 자리는 숨고(Attached), 지어진 자식 모듈은 같이 떨어져 나감
    //  - v054 세로 줄: 위부터 사령부(가운데, 융합로의 1.5배) → 융합로 코어 → 궤도 테더 → 채집관. 추진기 4개는 코어 대각선(버팀대 3.6m)
    //    사방 기능 모듈은 사령부 옆면에서, 사령부 윗면 = 유인 포탑 자리(Top), 사령부 바로 옆 자리(HubSide) · v059 격납고는 사령부 대각(남서·북동) 특수 자리(Special)에만
    public class ModuleSlot : MonoBehaviour
    {
        public const float CmdApothem = Hull.BigApothem * 1.5f, CmdLength = Hull.ModuleLength * 1.5f;   // 5.85 · 9.6m
        public static readonly PrismSpec CmdShape = PrismSpec.Make(8, CmdApothem, CmdLength, 3f);
        public static readonly PrismSpec TopShape = PrismSpec.Make(8, 2.6f, 1.6f);
        public const float ThrusterGap = 3.6f;   // v054 코어 옆면 ~ 추진기 받침 (예전 1.6m)
        public static float CoreY => -(CmdLength * 0.5f + Hull.JointSize + Hull.ModuleLength * 0.5f);   // -9.6
        public static float TetherY => CoreY - (Hull.ModuleLength + Hull.JointSize);                     // -17.6

        public bool Top { get; set; }   // v054 사령부 윗면 (유인 포탑)
        // v182 멀티에서 자리를 가리키는 열쇠: 이름('East>F>L')에서 뽑음 → 자리가 늘어난 순서가 PC마다 달라도 같은 값
        private short key;
        public short Key
        {
            get
            {
                if (key != 0) return key;
                uint h = 2166136261;
                foreach (char c in name) h = (h ^ c) * 16777619;
                key = (short)(h ^ h >> 16);
                if (key == 0) key = 1;
                return key;
            }
        }
        public bool Arm => Top && Geom.HasJoint;   // v178 사령부 윗면이 아니라 버팀대 끝에 선 대형 포탑
        public bool Special => Geom.Special;   // v059 사령부 대각(남서·북동) 특수 모듈 자리 — 격납고는 여기에만
        public bool HubSide => Parent == null && !Fixed && !Top && !Special && !Vertical && Depth == 1 && !Pod;
        private static readonly ModuleType[] HubOptions = { ModuleType.Interceptor, ModuleType.Defense, ModuleType.RobotArm, ModuleType.AuxPower, ModuleType.Armory };   // v130 무기고   // v066 보조 발전   // v059 격납고는 특수 자리로 옮김
        private static readonly ModuleType[] SpecialOptions = ModuleDefs.Large;   // v064 격납고 · 무기고 · 위상 방벽 · 드론 베이 (두 자리에 넷 중 둘) · v130 무기고는 일반으로 (셋 중 둘)
        // 이 자리에 지을 수 있는 종류 (선택 창 버튼)
        public ModuleType[] BuildOptions => Fixed ? new[] { FixedType } : Top ? ModuleDefs.Manned : Special ? SpecialOptions : Free(HubSide ? HubOptions : ModuleDefs.Buildable);
        // v178 요격 모듈을 못 짓는 작전
        private static ModuleType[] Free(ModuleType[] all) => Stages.Now.No(Ban.Intercept) ? System.Array.FindAll(all, t => t != ModuleType.Interceptor) : all;
        public Station Station { get; private set; }
        public SlotGeom Geom { get; private set; }
        public Vector3 Dir => Geom.Dir;
        public Vector3 Center => Geom.Center;
        public Quaternion Rot => Geom.Rot;
        public PrismSpec Shape => Geom.Shape;
        public Vector3 Axis => Geom.Rot * Vector3.up;                 // 모듈 축 (안쪽 → 바깥쪽)
        public bool Vertical => Mathf.Abs(Axis.y) > 0.5f;
        public Vector3 InnerEnd => Center - Axis * (Shape.Length * 0.5f);
        public Vector3 OuterEnd => Center + Axis * (Shape.Length * 0.5f);
        public bool Fixed { get; private set; }
        public ModuleType FixedType { get; private set; } // 정해진 자리에 다시 지을 수 있는 종류
        public int Order { get; private set; }            // 동력 배분 때 같은 우선순위끼리 순서
        public StationSection Module { get; private set; }
        public ModuleSlot Parent { get; private set; }
        public readonly List<ModuleSlot> Children = new List<ModuleSlot>();
        public bool Expanded { get; set; }   // 가장자리 자리를 이미 만들어 봄
        // v028 확장 규칙 A (척추 + 곁가지): 척추 몇 번째 칸인지 (코어에 붙은 자리 = 1) · 곁가지(포드)인지 (곁가지는 더 안 뻗음)
        public int Depth { get; set; } = 1;
        public bool Pod { get; set; }
        public bool Attached => Parent == null || (Parent.Module != null && Parent.Module.State != SectionState.Lost);

        private GameObject ghost, joint;
        private BoxCollider volume;

        // 사령부에서 dir 쪽으로 붙는 기능 모듈 자리 (가로 4개) — v054 코어 → 사령부 옆면
        public static SlotGeom ArmGeom(Vector3 dir)
        {
            float surface = Mathf.Abs(dir.y) > 0.5f ? CmdLength * 0.5f : CmdApothem;
            Quaternion rot = Hull.AxisRot(dir);
            return new SlotGeom
            {
                Dir = dir, Rot = rot, Shape = Hull.Small,
                Center = dir * (surface + Hull.JointSize + Hull.ModuleLength * 0.5f),
                HasJoint = true, JointCenter = dir * (surface + Hull.JointSize * 0.5f), JointRot = rot,
            };
        }

        // v059 사령부 대각 면 특수 모듈 자리: 굵은 사각 붐(10m) 끝 도킹 고리 = 안쪽 끝. 몸 모양(Shape)은 격납고가 차지할 부피 (다른 자리가 이 근처로 뻗지 않게 막음)
        public const float SpecialBoom = 10f;
        public static readonly PrismSpec SpecialShape = PrismSpec.Make(8, 8.5f, 25f);
        public static SlotGeom SpecialGeom(Vector3 diag)
        {
            Quaternion rot = Hull.AxisRot(diag);
            float inner = CmdApothem + SpecialBoom;
            return new SlotGeom
            {
                Dir = diag, Rot = rot, Shape = SpecialShape, Special = true,
                Center = diag * (inner + SpecialShape.Length * 0.5f),
                HasJoint = true, JointCenter = diag * (CmdApothem + SpecialBoom * 0.5f), JointRot = rot, JointLen = SpecialBoom,
            };
        }

        // v054 사령부 (정거장 가운데 = 원점, 세로 축)
        public static SlotGeom CommandGeom() => new SlotGeom { Dir = Vector3.zero, Center = Vector3.zero, Rot = Quaternion.identity, Shape = CmdShape };

        // v054 사령부 윗면 유인 포탑 자리 (연결관 없음, 갑판 위 받침)
        public static SlotGeom TopGeom() => new SlotGeom
        {
            Dir = Vector3.up, Rot = Quaternion.identity, Shape = TopShape,
            Center = Vector3.up * (CmdLength * 0.5f + TopShape.Length * 0.5f),
        };

        // v178 포대형: 사령부 대각으로 뻗은 버팀대 끝의 대형 포탑 자리 (사령부 위쪽 높이)
        public static SlotGeom GunGeom(Vector3 diag)
        {
            const float len = 9f, y = 3.4f;
            return new SlotGeom
            {
                Dir = diag, Rot = Quaternion.identity, Shape = TopShape,
                Center = diag * (CmdApothem + len + TopShape.Apothem * 0.6f) + Vector3.up * y,
                HasJoint = true, JointCenter = diag * (CmdApothem + len * 0.5f) + Vector3.up * y, JointRot = Hull.AxisRot(diag), JointLen = len,
            };
        }

        // 아래로 이어지는 큰 팔각 (v054 사령부 아래 코어 · 코어 아래 테더). top = 위 모듈 아래 끝 y
        public static SlotGeom BelowGeom(float top)
        {
            Quaternion rot = Hull.AxisRot(Vector3.down);
            return new SlotGeom
            {
                Dir = Vector3.down, Rot = rot, Shape = Hull.Big,
                Center = Vector3.up * (top - Hull.JointSize - Hull.ModuleLength * 0.5f),
                HasJoint = true, JointCenter = Vector3.up * (top - Hull.JointSize * 0.5f), JointRot = rot,
            };
        }

        public static SlotGeom CoreGeom() => BelowGeom(-CmdLength * 0.5f);
        public static SlotGeom TetherGeom() => BelowGeom(CoreY - Hull.ModuleLength * 0.5f);

        // 코어 대각선 면에 붙는 육각 궤도 추진기 (세워 둠: 위 = 받침, 아래 = 노즐). v054 테더 → 코어, 버팀대 3.6m로 간격을 넓힘
        public static SlotGeom ThrusterGeom(Vector3 coreCenter, Vector3 diag)
        {
            float yaw = Mathf.Atan2(-diag.z, diag.x) * Mathf.Rad2Deg;   // 로컬 +X(평평한 면)가 바깥, -X 면이 코어를 봄
            return new SlotGeom
            {
                Dir = diag, Rot = Quaternion.Euler(0f, yaw, 0f), Shape = Hull.Hex,
                Center = coreCenter + diag * (Hull.BigApothem + ThrusterGap + Hull.Hex.Apothem),
                HasJoint = true, JointCenter = coreCenter + diag * (Hull.BigApothem + ThrusterGap * 0.5f), JointRot = Hull.AxisRot(diag), JointLen = ThrusterGap,
            };
        }

        // 이 자리 모듈 가장자리에 붙는 자리: dir이 축 방향이면 바깥 끝에 이어서, 축에 수직이면 연결부(안쪽 끝 1.6m) 옆면에서
        public static SlotGeom ChildGeom(ModuleSlot p, Vector3 dir)
        {
            Quaternion rot = Hull.AxisRot(dir);
            float J = Hull.JointSize, L = Hull.ModuleLength;
            bool forward = Vector3.Dot(dir, p.Axis) > 0.9f;
            Vector3 basePt = forward ? p.OuterEnd : p.InnerEnd + p.Axis * (J * 0.5f);
            float off = forward ? 0f : p.Shape.Apothem;
            return new SlotGeom
            {
                Dir = dir, Rot = rot, Shape = Hull.Small,
                Center = basePt + dir * (off + J + L * 0.5f),
                HasJoint = true, JointCenter = basePt + dir * (off + J * 0.5f), JointRot = rot,
            };
        }

        public static ModuleSlot Create(Station st, string name, SlotGeom geom, bool isFixed, ModuleType fixedType, int order, Material ghostMat, ModuleSlot parent = null)
        {
            var go = new GameObject("Slot_" + name);
            go.transform.SetParent(st.transform, false);
            var s = go.AddComponent<ModuleSlot>();
            s.Station = st;
            s.Geom = geom;
            s.Fixed = isFixed;
            s.FixedType = fixedType;
            s.Order = order;
            s.Parent = parent;
            if (parent != null) parent.Children.Add(s);
            if (geom.HasJoint) s.BuildJoint();
            if (!isFixed) s.BuildFrame(ghostMat);
            s.Refresh();
            return s;
        }

        public void SetModule(StationSection m)
        {
            bool lost = Module != null && m == null && Module.State == SectionState.Lost;   // 부서져 떨어져 나감 (해체는 아님)
            Module = m;
            Refresh(lost);
        }

        // 보이기: 빈 자리 틀은 붙을 데가 있을 때만, 연결관은 붙을 데가 있거나 모듈이 있을 때. 자식 자리도 같이
        //  breakAway: 모듈이 부서져 떨어져 나가 붙을 데를 잃음 → 보이던 틀·연결관이 갑자기 사라지지 않고 조각으로 떠내려감 (v017)
        public void Refresh(bool breakAway = false)
        {
            bool on = Attached;
            bool ghostOn = Module == null && on, jointOn = Geom.Special ? Module != null : on || Module != null;   // v060 특수 자리 붐은 지어졌을 때만 (빈 자리는 트러스)
            if (ghost != null)
            {
                if (breakAway && ghost.activeSelf && !ghostOn) FlyOff(ghost);
                ghost.SetActive(ghostOn);
            }
            if (joint != null)
            {
                if (breakAway && joint.activeSelf && !jointOn) FlyOff(joint);
                joint.SetActive(jointOn);
            }
            foreach (ModuleSlot c in Children) if (c != null) c.Refresh(breakAway);
        }

        // 보이는 몸체(메시)만 복제해 정거장 바깥쪽으로 돌며 떠내려가게 (원본은 숨겨 두고 다시 지을 때 씀)
        private void FlyOff(GameObject src)
        {
            var copy = new GameObject(src.name + "_Debris");
            copy.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            Vector3 c = Vector3.zero;
            int n = 0;
            foreach (MeshRenderer r in src.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var g = new GameObject(r.name);
                g.transform.SetParent(copy.transform, false);
                g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                g.transform.localScale = r.transform.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                c += r.bounds.center;
                n++;
            }
            if (n == 0) { Destroy(copy); return; }
            c /= n;
            Vector3 outward = c - Station.transform.position;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Random.onUnitSphere;
            var d = copy.AddComponent<SectionDrift>();
            d.velocity = outward * Random.Range(1.5f, 3.5f) + Random.insideUnitSphere * 0.8f;
            d.spin = Random.insideUnitSphere * Random.Range(15f, 40f);
            GrayboxFx.Burst(c, 0.8f, new Color(0.75f, 0.75f, 0.8f));
        }

        public void HideFrame() { if (ghost != null) ghost.SetActive(false); }   // v164 회수 연출: 빈 자리 틀을 접음
        public void HideJoint() { if (joint != null) joint.SetActive(false); }

        public bool CanBuild(ModuleType t) => Module == null && Attached && System.Array.IndexOf(BuildOptions, t) >= 0 && (!ModuleDefs.IsLarge(t) || !Station.Has(t));   // v064 대형 모듈은 종류마다 1기
        public bool HasBuiltChildren { get { foreach (ModuleSlot c in Children) if (c != null && c.Module != null) return true; return false; } }

        // 화면에 선택 표시를 그릴 범위
        public Bounds WorldBounds
        {
            get
            {
                if (Module != null) return Module.WorldBounds;
                if (volume != null) return volume.bounds;
                return new Bounds(transform.position + Center, Vector3.one * Shape.Radius * 2f);
            }
        }

        // 사각 연결관: 바깥 4면은 패널 텍스처(무작위), 모듈과 맞닿는 두 끝은 어두운 색
        private void BuildJoint()
        {
            if (Geom.Special) { BuildSpecialJoint(); return; }
            Material cap = GB.Lit(new Color(0.18f, 0.19f, 0.21f));
            var m = new Material[6];
            for (int i = 0; i < 4; i++) m[i] = Hull.RandomPanel();
            m[4] = m[5] = cap;
            float len = Geom.JointLen > 0f ? Geom.JointLen : Hull.JointSize;
            PrismSpec spec = len > Hull.JointSize + 0.01f ? PrismSpec.Make(4, Hull.JointSize * 0.5f, len, len / Hull.JointSize) : Hull.Joint;   // v054 긴 버팀대는 패널 반복
            joint = Hull.Body("Joint", transform, Geom.JointCenter, Geom.JointRot, spec, m, true);
        }

        // v059 특수 자리 붐 · v060 사령부 면 받침 뺌 · 붐은 다른 연결관과 같은 패널(정거장 밀도로 반복) · 지어졌을 때만 보임 (빈 자리는 트러스, BuildFrame)
        private void BuildSpecialJoint()
        {
            joint = new GameObject("SpecialMount");
            joint.transform.SetParent(transform, false);
            Transform j = joint.transform;
            Vector3 a = Geom.Dir;
            Quaternion rot = Geom.JointRot;
            float r0 = CmdApothem, len = Geom.JointLen;
            Material dark = GB.Lit(new Color(0.18f, 0.19f, 0.21f));
            var bm = new Material[6];
            for (int i = 0; i < 4; i++) bm[i] = Hull.RandomPanel();
            bm[4] = bm[5] = dark;
            Hull.Body("Boom", j, a * (r0 + len * 0.5f), rot, PrismSpec.Make(4, Hull.JointSize * 0.5f, len, len / Hull.JointSize), bm, true);
            Material hz = Hull.Mat(Hull.Skin.Hazard);
            Hull.Band("BoomBandOut", j, a * (r0 + len - 1.4f), rot, PrismSpec.Make(4, Hull.JointSize * 0.5f + 0.05f, 0.5f), hz, false);
            var rm = new Material[10];
            for (int i = 0; i < 8; i++) rm[i] = Hull.Mat(i % 2 == 0 ? Hull.Skin.Hazard : Hull.Skin.Bolted);
            rm[8] = rm[9] = dark;
            Hull.Body("DockRing", j, a * (r0 + len - 0.45f), rot, PrismSpec.Make(8, 2.2f, 0.9f), rm, true);
            Material lamp = GB.Glow(new Color(1f, 0.6f, 0.2f), 2f);
            Vector3 side = Vector3.Cross(Vector3.up, a).normalized;
            for (int i = 0; i < 4; i++)
            {
                Vector3 o = (i < 2 ? side : Vector3.up) * (i % 2 == 0 ? 2.22f : -2.22f);
                GameObject l = GB.Prim(PrimitiveType.Cube, "DockLamp", j, a * (r0 + len - 0.45f) + o, new Vector3(0.3f, 0.3f, 0.3f), lamp, default, false);
                l.AddComponent<NoTint>();
            }
        }

        private static void Bar(Transform parent, Vector3 pos, Quaternion rot, Vector3 size, Material m)
            => GB.Prim(PrimitiveType.Cube, "FrameBar", parent, pos, size, m, rot.eulerAngles, false);

        private void BuildFrame(Material ghostMat)
        {
            ghost = new GameObject("BuildFrame");
            ghost.transform.SetParent(transform, false);
            Transform g = ghost.transform;
            if (Geom.Special)
            {
                // v060 빈 특수 자리: 사령부 면에서 붐 자리까지 트러스 (다른 빈 자리와 같은 투명 트러스) · 누를 수 있는 부피는 붐 끝 둘레
                Vector3 a = Geom.Dir;
                var tm = new Material[6];
                for (int i = 0; i < 6; i++) tm[i] = Hull.CutoutMat(i % 2 == 0 ? Hull.Skin.TrussXbrace : Hull.Skin.TrussWarren);
                PrismSpec ts = PrismSpec.Make(4, Hull.JointSize * 0.5f, SpecialBoom, SpecialBoom / Hull.ModuleLength);
                ts.AxisV = true;
                ts.NoCaps = true;
                Hull.Body("Truss", g, a * (CmdApothem + SpecialBoom * 0.5f), Geom.JointRot, ts, tm, false);
                var sv = new GameObject("SlotVolume");
                sv.transform.SetParent(g, false);
                sv.transform.localPosition = a * (CmdApothem + SpecialBoom * 0.5f);
                sv.transform.localRotation = Geom.JointRot;
                volume = sv.AddComponent<BoxCollider>();
                volume.size = new Vector3(3f, SpecialBoom, 3f);
                volume.isTrigger = true;
                return;
            }
            // 긴 사각 트러스 (32×128 트러스 텍스처 2종을 면마다 무작위, 구멍은 뚫려 보임)
            if (Shape.Length < 3f)
            {
                // v054 짧은 자리(사령부 윗면) — v056 트러스 고리(울타리처럼 보임)는 뺌: 윗면은 비워 두고 누를 수 있는 부피만 (탑승 콘솔·마우스 올림 괄호로 보임)
            }
            else
            {
                var tm = new Material[6];
                for (int i = 0; i < 6; i++) tm[i] = Hull.CutoutMat(Random.value < 0.5f ? Hull.Skin.TrussXbrace : Hull.Skin.TrussWarren);
                Hull.Body("Truss", g, Center, Rot, Hull.Truss(), tm, false);
            }

            // 빈 자리를 누를 수 있게 (트리거: 데브리·수리 레이에는 안 걸림, 선택 레이에만 걸림)
            if (Shape.Length < 3f) return;   // v059 사령부 윗면 빈 자리는 눌리지 않음 (유인 포탑은 사령부 명령판에서 지음)
            var vol = new GameObject("SlotVolume");
            vol.transform.SetParent(g, false);
            vol.transform.localPosition = Center;
            vol.transform.localRotation = Rot;
            volume = vol.AddComponent<BoxCollider>();
            volume.size = new Vector3(Shape.Apothem * 2f, Shape.Length, Shape.Apothem * 2f);
            volume.isTrigger = true;
        }
    }
}
