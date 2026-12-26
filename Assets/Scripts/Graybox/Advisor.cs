using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v134 OR-10N이 하는 일을 하나로: '지금 할 일' 한 가지를 골라 말하고, G를 누르면 그 자리를 골라 줌 (사용자 12-24: 안내 역할이 애매함)
    //  - 0.4초마다 정거장을 살펴 가장 급한 것 하나 · 바로 할 수 있는 것만 말함 (돈·한도·작업 칸이 되는 것)
    //  - 순서: 추락 → 부서진 모듈 → 곧 습격받을 쪽이 빔 → 동력 여유 → 궤도 여유 → 포탑 강화 → 빈 자리 → 채취 → 건설 범위
    public static class Advisor
    {
        public class Advice { public string Key, Text, Go; public ModuleSlot Slot; public bool Urgent; }
        public static Advice Now { get; private set; }
        public static float Since { get; private set; }
        private static float next;
        private static readonly Dictionary<string, float> mute = new Dictionary<string, float>();   // G로 다녀온 것은 잠깐 다시 말하지 않음

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Now = null; next = 0f; mute.Clear(); }
        public static void Clear() { Now = null; next = 0f; mute.Clear(); }

        public static void Tick(Station st, DebrisSpawner sp)
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.4f;
            Advice a = st == null || st.Dead ? null : Pick(st, sp);
            if (a != null && Now != null && a.Key == Now.Key && a.Slot == Now.Slot) { Now.Text = a.Text; return; }
            Now = a;
            Since = Time.unscaledTime;
        }

        // G: 그 자리를 고름
        public static ModuleSlot Go()
        {
            if (Now == null || Now.Slot == null) return null;
            ModuleSlot s = Now.Slot;
            if (!Now.Urgent) mute[Now.Key] = Time.unscaledTime + 12f;
            Now = null;
            next = Time.unscaledTime + 0.6f;
            return s;
        }

        private static Advice A(string key, string text, ModuleSlot s, string go, bool urgent = false) =>
            !urgent && mute.TryGetValue(key, out float t) && Time.unscaledTime < t ? null : new Advice { Key = key, Text = text, Slot = s, Go = go, Urgent = urgent };

        private static Advice Pick(Station st, DebrisSpawner sp)
        {
            Advice a;
            // 1 추락
            if (st.OrbitRate < -0.0005f)
            {
                StationSection broke = null, low = null;
                foreach (StationSection m in st.Sections)
                {
                    if (m == null || m.Type != ModuleType.Thruster || m.State == SectionState.Lost) continue;
                    if (m.State == SectionState.Wrecked) broke = m;
                    else if (!m.Upgrading && st.LevelBlock(m) == null && m.Level < m.MaxLevel && (low == null || m.Level < low.Level)) low = m;
                }
                if (broke != null) return A("fall", "추진기가 부서져 추락 중입니다.", broke.Slot, "추진기 보기", true);
                if (low != null) return A("fall", "추락 중입니다. 추진기를 강화하십시오.", low.Slot, "추진기 보기", true);
                foreach (ModuleSlot s in st.Slots) if (s != null && s.Module == null && s.name.StartsWith("Thruster") && st.BuildBlock(s, ModuleType.Thruster) == null) return A("fall", "추진기를 다시 지으십시오.", s, "자리 보기", true);
            }
            // 2 부서진 모듈
            foreach (StationSection m in st.Sections)
                if (m != null && m.State == SectionState.Wrecked) return A("wreck", $"{m.DisplayName} 부서짐. 좌클릭을 누르고 수리하십시오.", m.Slot, "모듈 보기", true);
            // 3 습격 쪽이 빔 (예고 중)
            if (sp != null && sp.StormWarning && sp.EventIsEnemy && sp.WarnDirs != null && sp.WarnDirs.Count > 0 && sp.WarnDirs[0] >= 0)
            {
                int d = sp.WarnDirs[0];
                Vector3 v = DebrisSpawner.DirVec(d), c = st.transform.position;
                bool cover = false;
                foreach (StationSection m in st.Sections)
                    if (m != null && m.State == SectionState.Intact && (m.Type == ModuleType.Interceptor && Side(m.Center - c, v) > 0.3f || ModuleDefs.IsManned(m.Type))) { cover = true; break; }
                ModuleSlot s = cover ? null : FreeSlot(st, ModuleType.Interceptor, v, 0.3f);
                if (s != null && (a = A("front", $"{DebrisSpawner.DirNames[d]}쪽에 요격 포탑이 없습니다.", s, "자리 보기")) != null) return a;
            }
            // 4 동력 여유 (다음 포탑 하나도 못 지으면)
            float pw = st.PowerOut - st.PowerPlan;
            if (pw < 20f)
            {
                if (st.CanUpgrade(st.Command) && (a = A("power", "동력이 거의 찼습니다. 사령부를 강화하십시오.", st.Command.Slot, "사령부 보기")) != null) return a;
                StationSection ax = Cheapest(st, ModuleType.AuxPower);
                if (ax != null && (a = A("power", "동력이 거의 찼습니다. 발전 모듈을 강화하십시오.", ax.Slot, "모듈 보기")) != null) return a;
                ModuleSlot s = FreeSlot(st, ModuleType.AuxPower, Vector3.zero, -2f);
                if (s != null && (a = A("power", "동력이 거의 찼습니다. 보조 발전을 지으십시오.", s, "자리 보기")) != null) return a;
            }
            // 5 궤도 여유 (척추 모듈 하나 = 14)
            if (st.OrbitCap - st.OrbitLoad < 0.14f)
            {
                StationSection th = Cheapest(st, ModuleType.Thruster);
                if (th != null && (a = A("orbit", "궤도 하중이 거의 찼습니다. 추진기를 강화하십시오.", th.Slot, "추진기 보기")) != null) return a;
            }
            // 6 포탑 강화
            foreach (StationSection m in st.Sections)
            {
                if (m == null || m.Node == null || m.Type != ModuleType.Interceptor || m.State != SectionState.Intact) continue;
                foreach (TechNode n in TechTree.Children(m.Node))
                    if (st.CanUpgradeTo(m, n) && (a = A("gun", "요격 포탑을 강화할 수 있습니다.", m.Slot, "포탑 보기")) != null) return a;
            }
            // 7 빈 자리
            {
                Vector3 v = sp != null && !sp.Infinite ? DebrisSpawner.DirVec(sp.FrontDir) : Vector3.zero;
                ModuleSlot s = FreeSlot(st, ModuleType.Interceptor, v, -2f);
                if (s != null && (a = A("slot", "빈 자리에 포탑을 더 지을 수 있습니다.", s, "자리 보기")) != null) return a;
            }
            // 8 채취 (테더)
            StationSection te = Cheapest(st, ModuleType.Tether);
            if (te != null && te.Level < 3 && (a = A("tether", "테더를 강화하면 He-3가 더 빨리 모입니다.", te.Slot, "테더 보기")) != null) return a;
            // 9 지을 자리가 단계에 막힘
            if (st.Builder != null && st.CanUpgrade(st.Builder))
                foreach (ModuleSlot s in st.Slots)
                    if (s != null && s.Module == null && s.Attached && !s.Fixed && st.Construction.ReachBlock(s) != null && (a = A("reach", "건설 모듈을 강화하면 더 멀리 지을 수 있습니다.", st.Builder.Slot, "모듈 보기")) != null) return a;
            return null;
        }

        private static float Side(Vector3 p, Vector3 v)
        {
            p.y = 0f; v.y = 0f;
            return p.sqrMagnitude < 0.01f || v.sqrMagnitude < 0.01f ? 0f : Vector3.Dot(p.normalized, v.normalized);
        }

        // 지을 수 있는 빈 자리 중 그쪽에 가장 가까운 것
        private static ModuleSlot FreeSlot(Station st, ModuleType t, Vector3 v, float min)
        {
            ModuleSlot best = null;
            float bs = min;
            foreach (ModuleSlot s in st.Slots)
            {
                if (s == null || s.Module != null || s.Fixed || s.Top || s.Special || st.BuildBlock(s, t) != null) continue;
                float f = Side(s.Center, v);
                if (f > bs) { bs = f; best = s; }
            }
            return best;
        }

        private static StationSection Cheapest(Station st, ModuleType t)
        {
            StationSection best = null;
            foreach (StationSection m in st.Sections)
                if (m != null && m.Type == t && st.CanUpgrade(m) && (best == null || st.UpgradeCost(m) < st.UpgradeCost(best))) best = m;
            return best;
        }
    }
}
