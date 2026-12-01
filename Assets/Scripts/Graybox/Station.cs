using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 그레이박스 정거장 (원통 모듈 조립). 구획마다 따로 맞고, 부서지고, 떨어져 나감 (StationSection)
    //  - 가운데 핵융합로 코어: 0이 되면 정거장 끝
    //  - 사방 원통 모듈 4개 + 위 통신 + 아래 정제(채집관 포함)
    //  - 생명선은 코어 옆 에어록(TetherAnchor)에 묶임
    public class Station : MonoBehaviour
    {
        public readonly List<StationSection> Sections = new List<StationSection>();
        public StationSection Core { get; private set; }
        public Transform TetherAnchor { get; private set; }
        public bool Dead => Core != null && Core.Hp <= 0f;

        // 구획 상태가 바뀌면 (잔해·분리·복구·코어 파괴)
        public event System.Action<StationSection> SectionChanged;
        public void Notify(StationSection s) { SectionChanged?.Invoke(s); }

        public Vector3 RandomTarget()
        {
            int alive = 0;
            foreach (StationSection s in Sections) if (s.State != SectionState.Lost) alive++;
            if (alive == 0) return transform.position;
            int pick = Random.Range(0, alive);
            foreach (StationSection s in Sections)
            {
                if (s.State == SectionState.Lost) continue;
                if (pick-- == 0) return s.RandomPoint();
            }
            return transform.position;
        }

        public static Station Build()
        {
            var root = new GameObject("Station");
            var st = root.AddComponent<Station>();

            Material hull = GB.Lit(new Color(0.62f, 0.64f, 0.68f));
            Material dark = GB.Lit(new Color(0.25f, 0.27f, 0.30f));
            Material accent = GB.Lit(new Color(0.95f, 0.55f, 0.15f));
            Material panel = GB.Lit(new Color(0.12f, 0.18f, 0.35f), 0.6f);
            Material reactor = GB.Glow(new Color(0.30f, 0.90f, 1.00f), 3f);

            // 핵융합로 코어
            Transform core = NewSection(root.transform, "Core");
            GB.Prim(PrimitiveType.Cylinder, "FusionCore", core, Vector3.zero, new Vector3(8f, 5f, 8f), hull);
            GB.Prim(PrimitiveType.Cylinder, "CoreGlowTop", core, new Vector3(0f, 3.2f, 0f), new Vector3(8.4f, 0.3f, 8.4f), reactor, default, false);
            GB.Prim(PrimitiveType.Cylinder, "CoreGlowBottom", core, new Vector3(0f, -3.2f, 0f), new Vector3(8.4f, 0.3f, 8.4f), reactor, default, false);
            GB.Prim(PrimitiveType.Cube, "Airlock", core, new Vector3(3.1f, 0f, -3.1f), new Vector3(1.6f, 2.2f, 1.6f), accent, new Vector3(0f, 45f, 0f));
            st.TetherAnchor = new GameObject("TetherAnchor").transform;
            st.TetherAnchor.SetParent(root.transform, false);
            st.TetherAnchor.localPosition = new Vector3(3.8f, 0f, -3.8f);
            st.Core = st.Add(core, "융합로 코어", 600f, true);

            // 사방 원통 모듈
            Transform hab = Arm(root.transform, Vector3.right, "Habitat", hull, dark);
            Radiators(hab, 1, panel);
            st.Add(hab, "거주", 250f, false);
            Transform sto = Arm(root.transform, Vector3.left, "He3Storage", accent, dark);
            Radiators(sto, -1, panel);
            st.Add(sto, "저장", 250f, false);
            st.Add(Arm(root.transform, Vector3.forward, "Dock", dark, dark), "도킹", 250f, false);
            st.Add(Arm(root.transform, Vector3.back, "Workshop", hull, dark), "작업장", 250f, false);

            // 통신 (위)
            Transform comms = NewSection(root.transform, "Comms");
            GB.Prim(PrimitiveType.Cylinder, "CommsModule", comms, new Vector3(0f, 7.5f, 0f), new Vector3(4f, 2.5f, 4f), hull);
            GB.Prim(PrimitiveType.Cylinder, "Mast", comms, new Vector3(0f, 12f, 0f), new Vector3(0.4f, 2f, 0.4f), dark);
            GB.Prim(PrimitiveType.Cylinder, "Dish", comms, new Vector3(0f, 14.2f, 0f), new Vector3(4f, 0.2f, 4f), hull, new Vector3(20f, 0f, 0f));
            st.Add(comms, "통신", 200f, false);

            // 정제 (아래) + 채집관 480m (40m마다 마디) — 정제 구획이 떨어지면 채집관도 같이 떨어짐
            Transform refinery = NewSection(root.transform, "Refinery");
            GB.Prim(PrimitiveType.Cylinder, "RefineryModule", refinery, new Vector3(0f, -7.5f, 0f), new Vector3(6f, 2.5f, 6f), dark);
            const float pipeTop = -10f, pipeLen = 480f;
            GB.Prim(PrimitiveType.Cylinder, "CollectorPipe", refinery, new Vector3(0f, pipeTop - pipeLen * 0.5f, 0f), new Vector3(1.6f, pipeLen * 0.5f, 1.6f), accent);
            for (float y = pipeTop - 40f; y > pipeTop - pipeLen; y -= 40f)
                GB.Prim(PrimitiveType.Cylinder, "PipeRing", refinery, new Vector3(0f, y, 0f), new Vector3(2.6f, 0.4f, 2.6f), dark, default, false);
            GB.Prim(PrimitiveType.Cylinder, "Scoop", refinery, new Vector3(0f, pipeTop - pipeLen - 2f, 0f), new Vector3(6f, 2f, 6f), dark);
            st.Add(refinery, "정제", 300f, false);
            return st;
        }

        private StationSection Add(Transform t, string displayName, float hp, bool core)
        {
            var s = t.gameObject.AddComponent<StationSection>();
            s.Init(this, displayName, hp, core);
            Sections.Add(s);
            return s;
        }

        private static Transform NewSection(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        private static Transform Arm(Transform root, Vector3 dir, string name, Material module, Material link)
        {
            Transform t = NewSection(root, name);
            Vector3 euler = Mathf.Abs(dir.x) > 0.5f ? new Vector3(0f, 0f, 90f) : new Vector3(90f, 0f, 0f);
            GB.Prim(PrimitiveType.Cylinder, "Link", t, dir * 6f, new Vector3(2f, 2f, 2f), link, euler);
            GB.Prim(PrimitiveType.Cylinder, "Module", t, dir * 13f, new Vector3(4.4f, 5f, 4.4f), module, euler);
            GB.Prim(PrimitiveType.Cylinder, "Cap", t, dir * 18.2f, new Vector3(3f, 0.3f, 3f), link, euler, false);
            return t;
        }

        // 방열판 (모듈 양옆으로 펼침)
        private static void Radiators(Transform section, int side, Material panel)
        {
            GB.Prim(PrimitiveType.Cube, "Radiator", section, new Vector3(side * 13f, 0f, 4.7f), new Vector3(8f, 0.15f, 5f), panel);
            GB.Prim(PrimitiveType.Cube, "Radiator", section, new Vector3(side * 13f, 0f, -4.7f), new Vector3(8f, 0.15f, 5f), panel);
        }
    }
}
