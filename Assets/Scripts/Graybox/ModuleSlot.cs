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
    }

    // 정거장 모듈 자리
    //  - 코어(가운데) · 궤도 테더(아래) · 테더 대각선 궤도 추진기 4개: 정해진 자리
    //  - 코어 사방·위: 기능 모듈 자리 (작은 팔각). 비어 있으면 긴 사각 트러스가 보이고 전술 뷰에서 눌러 건설
    //  - 연결관(사각, 1.6m)은 자리에 붙어 있음: 맞으면 그 자리 모듈(없으면 코어)이 깎임
    //  - v016 확장: 기능 모듈을 지으면 그 가장자리에 연결관 + 빈 자리가 생김 (가로 모듈: 바깥 끝 앞 · 연결부 양옆 / 세운 모듈: 연결부 사방)
    //    부모 자리에 모듈이 없거나 잃으면 자식 자리는 숨고(Attached), 지어진 자식 모듈은 같이 떨어져 나감
    public class ModuleSlot : MonoBehaviour
    {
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

        // 코어에서 dir 쪽으로 붙는 기능 모듈 자리 (가로 4개 + 위 1개)
        public static SlotGeom ArmGeom(Vector3 dir)
        {
            float surface = Mathf.Abs(dir.y) > 0.5f ? Hull.ModuleLength * 0.5f : Hull.BigApothem;
            Quaternion rot = Hull.AxisRot(dir);
            return new SlotGeom
            {
                Dir = dir, Rot = rot, Shape = Hull.Small,
                Center = dir * (surface + Hull.JointSize + Hull.ModuleLength * 0.5f),
                HasJoint = true, JointCenter = dir * (surface + Hull.JointSize * 0.5f), JointRot = rot,
            };
        }

        public static SlotGeom CoreGeom() => new SlotGeom { Dir = Vector3.zero, Center = Vector3.zero, Rot = Quaternion.identity, Shape = Hull.Big };

        // 코어 아래 궤도 테더 (코어와 같은 크기)
        public static SlotGeom TetherGeom()
        {
            float surface = Hull.ModuleLength * 0.5f;
            Quaternion rot = Hull.AxisRot(Vector3.down);
            return new SlotGeom
            {
                Dir = Vector3.down, Rot = rot, Shape = Hull.Big,
                Center = Vector3.down * (surface + Hull.JointSize + Hull.ModuleLength * 0.5f),
                HasJoint = true, JointCenter = Vector3.down * (surface + Hull.JointSize * 0.5f), JointRot = Hull.AxisRot(Vector3.down),
            };
        }

        // 테더 대각선 면에 붙는 육각 궤도 추진기 (세워 둠: 위 = 받침, 아래 = 노즐)
        public static SlotGeom ThrusterGeom(Vector3 tetherCenter, Vector3 diag)
        {
            float yaw = Mathf.Atan2(-diag.z, diag.x) * Mathf.Rad2Deg;   // 로컬 +X(평평한 면)가 바깥, -X 면이 테더를 봄
            return new SlotGeom
            {
                Dir = diag, Rot = Quaternion.Euler(0f, yaw, 0f), Shape = Hull.Hex,
                Center = tetherCenter + diag * (Hull.BigApothem + Hull.JointSize + Hull.Hex.Apothem),
                HasJoint = true, JointCenter = tetherCenter + diag * (Hull.BigApothem + Hull.JointSize * 0.5f), JointRot = Hull.AxisRot(diag),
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
            bool ghostOn = Module == null && on, jointOn = on || Module != null;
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

        public bool CanBuild(ModuleType t) => Module == null && Attached && (Fixed ? t == FixedType : !ModuleDefs.Get(t).Fixed);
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
            Material cap = GB.Lit(new Color(0.18f, 0.19f, 0.21f));
            var m = new Material[6];
            for (int i = 0; i < 4; i++) m[i] = Hull.RandomPanel();
            m[4] = m[5] = cap;
            joint = Hull.Body("Joint", transform, Geom.JointCenter, Geom.JointRot, Hull.Joint, m, true);
        }

        private void BuildFrame(Material ghostMat)
        {
            ghost = new GameObject("BuildFrame");
            ghost.transform.SetParent(transform, false);
            Transform g = ghost.transform;
            // 긴 사각 트러스 (32×128 트러스 텍스처 2종을 면마다 무작위, 구멍은 뚫려 보임)
            var tm = new Material[6];
            for (int i = 0; i < 6; i++) tm[i] = Hull.CutoutMat(Random.value < 0.5f ? Hull.Skin.TrussXbrace : Hull.Skin.TrussWarren);
            Hull.Body("Truss", g, Center, Rot, Hull.Truss(), tm, false);

            // 빈 자리를 누를 수 있게 (트리거: 데브리·수리 레이에는 안 걸림, 선택 레이에만 걸림)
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
