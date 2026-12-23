using UnityEngine;

namespace ProjectN
{
    // v084 메뉴 모듈 도감 그림용 진열대: 메뉴 정거장에 없는 모듈(유인 포탑 · 대형 모듈 · 보조 발전)을 아주 먼 곳에 하나 지어 둠
    //  - 진짜 모듈과 같은 공장(ModuleFactory)으로 짓고, 정거장 목록에서 빼고, 스크립트·충돌체는 꺼 둠 (모양만) → ModulePreview가 찍음
    //  - 한 번에 하나 (다른 모듈을 고르면 지우고 새로) · 메뉴에서만 (출격하면 씬을 새로 읽어 사라짐)
    public static class ModuleShowroom
    {
        private static readonly Vector3 Stage = new Vector3(0f, -9000f, 0f);   // 메인 카메라 먼 클립(6km) 밖
        private static GameObject root;
        private static StationSection shown;
        private static ModuleType shownType;
        private static bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { root = null; shown = null; failed = false; }

        public static bool Building { get; private set; }   // v087 짓는 동안 (해금 기록 안 함)

        public static StationSection Show(Station st, ModuleType t)
        {
            if (shownType == t && (shown != null || failed)) return shown;
            Clear();
            shownType = t;
            shown = Build(st, t, Stage, out root);
            failed = shown == null;
            return shown;
        }

        // v087 한 번 쓰고 버릴 진열 (정보 분석 그림 · TechIcons): 부른 쪽이 root를 지움
        public static StationSection BuildTemp(Station st, ModuleType t, Vector3 at, out GameObject root) => Build(st, t, at, out root);

        // 큰 모듈(격납고 · 무기고 · 방벽 · 드론 베이)은 붙는 쪽(연결 부위)이 아래로 가게 눕힘 (서 있으면 잘 안 보임) · 모듈 뿌리 기준 회전
        public static Quaternion LieDown(StationSection sec)
        {
            if (sec == null || !ModuleDefs.IsLarge(sec.Type) || sec.Slot == null) return Quaternion.identity;
            Vector3 d = sec.transform.InverseTransformDirection(sec.Slot.transform.TransformDirection(sec.Slot.Dir));
            return d.sqrMagnitude > 1e-4f ? Quaternion.FromToRotation(d.normalized, Vector3.up) : Quaternion.identity;
        }

        private static StationSection Build(Station st, ModuleType t, Vector3 at, out GameObject go)
        {
            go = null;
            if (st == null) return null;
            Building = true;
            try
            {
                go = new GameObject("ModuleShowroom_" + t);
                go.transform.position = at;
                ModuleSlot slot = ModuleSlot.Create(st, "Showroom_" + t, GeomFor(t), true, t, 999, null);
                slot.transform.SetParent(go.transform, false);
                StationSection sec = ModuleFactory.Create(slot, t);
                st.Unregister(sec);
                // 격납고가 만든 기체(HERO01 · v106 고른 함재기) 등 진열대 근처 따로 생긴 것도 같이 지우게
                foreach (Craft h in Object.FindObjectsByType<Craft>(FindObjectsSortMode.None))
                    if ((h.transform.position - at).sqrMagnitude < 400f * 400f) h.transform.SetParent(go.transform, true);
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) mb.enabled = false;
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                return sec;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ModuleShowroom] " + t + " 진열 실패: " + e.Message);
                if (go != null) Object.Destroy(go);
                go = null;
                return null;
            }
            finally { Building = false; }
        }

        public static void Clear()
        {
            if (root != null) Object.Destroy(root);
            root = null;
            shown = null;
            failed = false;
        }

        private static SlotGeom GeomFor(ModuleType t)
        {
            SlotGeom g;
            if (ModuleDefs.IsManned(t)) g = ModuleSlot.TopGeom();
            else if (ModuleDefs.IsLarge(t)) g = ModuleSlot.SpecialGeom(new Vector3(1f, 0f, 1f).normalized);
            else if (t == ModuleType.Command) g = ModuleSlot.CommandGeom();
            else if (t == ModuleType.Core) g = ModuleSlot.CoreGeom();
            else if (t == ModuleType.Tether) g = ModuleSlot.TetherGeom();
            else if (t == ModuleType.Thruster) g = ModuleSlot.ThrusterGeom(ModuleSlot.CoreGeom().Center, new Vector3(1f, 0f, 1f).normalized);
            else g = ModuleSlot.ArmGeom(Vector3.right);
            g.HasJoint = false;   // 연결관·붐 없이 몸만
            return g;
        }
    }
}
