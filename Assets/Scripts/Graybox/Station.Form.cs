using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v178 정거장 형태: 작전마다 처음 배치가 다름 (StageDef.Form) — 자리와 처음 모듈을 여기서만 정함
    //  표준형 = 지금까지의 정거장 · 일자형 = 동서로만, 다섯 칸까지 · 초소형 = 네 자리(3단계), 확장 없음 · 반파형 = 지어져 있지만 부서진 채
    //  포대형 = 대형 포탑 셋 · 완성형 = 다 지어져 있음 · 격납고형 = 격납고 3단계 + 드론 베이
    public partial class Station
    {
        public int Size { get; private set; } = 1;      // v206 이 정거장을 정한 인원
        public float CrewPower => 1f + Tuning.CrewPower * (Size - 1);
        public float CrewThrust => 1f + Tuning.CrewThrust * (Size - 1);
        private float reach = MaxReach;   // 확장 한계 (일자형은 더 멀리)

        private void LayOut(Material ghost, Vector3 coreAt)
        {
            StageDef d = Stages.Now;
            StationForm f = d.Form;
            // v206 함께 떠난 인원만큼 넓어짐
            Size = Crew.Start;
            int cells = (f == StationForm.Line ? 5 : 3) + Crew.Arms(Size);
            reach = cells <= 3 ? MaxReach : 10.65f + 8f * (cells - 1) + 0.5f;   // 첫 칸 가운데 10.65m · 칸마다 8m

            // 코어 대각선 궤도 추진기 (v054 테더 → 코어, 버팀대를 길게) · v178 둘뿐이면 마주 보는 두 대각
            string[] names = { "NE", "NW", "SW", "SE" };
            Vector3[] diags = { new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f), new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f) };
            var thr = new List<StationSection>();
            for (int i = 0; i < 4; i++)
                if (d.Thrusters >= 4 || i % 2 == 0)
                    thr.Add(Put(AddSlot("Thruster" + names[i], ModuleSlot.ThrusterGeom(coreAt, diags[i].normalized), true, ModuleType.Thruster, ghost), ModuleType.Thruster));

            // v054 사령부 윗면: 대형 포탑 자리
            ModuleSlot top = AddSlot("Top", ModuleSlot.TopGeom(), false, ModuleType.Core, ghost);
            top.Top = true;
            // v059 사령부 대각(남서·북동): 대형 모듈 자리 · 포대형 = 대형 포탑 자리 둘 · 일자형 = 없음
            ModuleSlot sw = null, ne = null;
            if (f == StationForm.Guns)
            {
                sw = AddSlot("GunSW", ModuleSlot.GunGeom(diags[2].normalized), false, ModuleType.Core, ghost);
                ne = AddSlot("GunNE", ModuleSlot.GunGeom(diags[0].normalized), false, ModuleType.Core, ghost);
                sw.Top = ne.Top = true;
            }
            else if (f != StationForm.Line)
            {
                sw = AddSlot("SpecialSW", ModuleSlot.SpecialGeom(diags[2].normalized), false, ModuleType.Core, ghost);
                ne = AddSlot("SpecialNE", ModuleSlot.SpecialGeom(diags[0].normalized), false, ModuleType.Core, ghost);
            }

            // v206 셋부터 사령부 북서 · 다섯이면 남동(에어록 위)에도 대형 포탑 자리
            int[] at = { 1, 3 };
            for (int i = 0; i < Crew.Guns(Size); i++) AddSlot("Gun" + names[at[i]], ModuleSlot.GunGeom(diags[at[i]].normalized), false, ModuleType.Core, ghost).Top = true;

            // 사방 기능 모듈 자리
            // v029 위로 쌓기는 막음
            ModuleSlot e = AddSlot("East", ModuleSlot.ArmGeom(Vector3.right), false, ModuleType.Core, ghost), w = AddSlot("West", ModuleSlot.ArmGeom(Vector3.left), false, ModuleType.Core, ghost), n = null, s = null;
            if (f != StationForm.Line)
            {
                n = AddSlot("North", ModuleSlot.ArmGeom(Vector3.forward), false, ModuleType.Core, ghost);
                s = AddSlot("South", ModuleSlot.ArmGeom(Vector3.back), false, ModuleType.Core, ghost);
            }

            switch (f)
            {
                case StationForm.Line:
                    Put(e, ModuleType.Interceptor);
                    Put(w, ModuleType.Defense);
                    Put(Kid(w, "F"), ModuleType.RobotArm);
                    break;
                case StationForm.Small:
                    Command.SetLevel(2);
                    Put(e, ModuleType.Interceptor, node: "TR0111");
                    Put(w, ModuleType.Interceptor, node: "TR022");
                    Put(n, ModuleType.Defense, node: "DF3A1");
                    Put(s, ModuleType.RobotArm, 3);
                    break;
                case StationForm.Broken:
                    Hurt(Command, 0.75f);
                    Hurt(thr[1], 0.4f, true);
                    Hurt(thr[3], 0.6f);
                    Hurt(Put(e, ModuleType.Interceptor, node: "TR011"), 0.6f);
                    Hurt(Put(Kid(e, "F"), ModuleType.Interceptor), 0.3f, true);
                    Hurt(Put(Kid(Kid(e, "F"), "L"), ModuleType.Defense), 0.3f, true);
                    Hurt(Put(w, ModuleType.Interceptor), 0.3f, true);
                    Hurt(Put(Kid(w, "F"), ModuleType.AuxPower), 0.5f);
                    Hurt(Put(n, ModuleType.Defense), 0.5f);
                    Hurt(Put(Kid(n, "F"), ModuleType.Interceptor, node: "TR012"), 0.3f, true);
                    Hurt(Put(s, ModuleType.RobotArm), 0.4f, true);
                    break;
                case StationForm.Guns:
                    Put(top, ModuleType.MannedGatling);
                    Put(sw, ModuleType.MannedMissile);
                    Put(ne, ModuleType.MannedRail);
                    Put(e, ModuleType.Defense);
                    Put(w, ModuleType.RobotArm);
                    Put(s, ModuleType.AuxPower);
                    break;
                case StationForm.Hangars:
                    Command.SetLevel(2);
                    Builder.SetLevel(2);
                    Put(sw, ModuleType.Hangar, 3);
                    Put(ne, ModuleType.DroneBay, 2);
                    Put(e, ModuleType.Defense, node: "DF2A");
                    Put(s, ModuleType.RobotArm, 2);
                    Put(w, ModuleType.Defense);
                    break;
                case StationForm.Full:
                    Command.SetLevel(5);
                    Builder.SetLevel(3);
                    Find("Tether")?.Module?.SetLevel(3);
                    foreach (StationSection t in thr) t.SetLevel(3);
                    Put(top, ModuleType.MannedGatling, 2);
                    Put(ne, ModuleType.DroneBay, 2);
                    Arm4(e, "TR0111X", "TR0211", "DF3A1", ModuleType.RobotArm);
                    Arm4(w, "TR0121X", "TR0221", "DF3B1", ModuleType.AuxPower);
                    Arm4(n, "TR0322", "TR0122", "DF3A2", ModuleType.Armory);
                    Arm4(s, "TR0311", "TR0112X", "DF3C2", ModuleType.RobotArm);
                    break;
                default:   // 표준형: 서쪽은 비워 둠 (건설해 볼 자리)
                    Put(e, ModuleType.Interceptor);
                    Put(n, ModuleType.Defense);
                    Put(s, ModuleType.RobotArm);
                    break;
            }
        }

        // 완성형의 팔 하나: 요격 둘 + 곁가지에 방어와 보조
        private void Arm4(ModuleSlot a, string inner, string outer, string def, ModuleType side)
        {
            Put(a, ModuleType.Interceptor, node: inner);
            ModuleSlot f = Kid(a, "F");
            Put(f, ModuleType.Interceptor, node: outer);
            Put(Kid(f, "L"), ModuleType.Defense, node: def);
            Put(Kid(f, "R"), side, side == ModuleType.AuxPower ? 3 : 2);
        }

        private ModuleSlot Find(string name) { foreach (ModuleSlot s in Slots) if (s != null && s.name == "Slot_" + name) return s; return null; }
        private static ModuleSlot Kid(ModuleSlot p, string tag)
        {
            if (p != null) foreach (ModuleSlot c in p.Children) if (c != null && c.name.EndsWith(">" + tag, System.StringComparison.Ordinal)) return c;
            return null;
        }

        private StationSection Put(ModuleSlot slot, ModuleType type, int lv = 1, string node = null)
        {
            if (slot == null) return null;
            StationSection m = ModuleFactory.Create(slot, type);
            m.Invested = BuildCost(type);
            if (node != null)
            {
                var path = new List<TechNode>();
                for (TechNode q = TechTree.Get(node); q != null && q.Parent != null; q = TechTree.Get(q.Parent)) path.Insert(0, q);
                foreach (TechNode q in path) { m.SetNode(q); m.Invested += ProjectN.Upgrades.Price(q.Cost); }
            }
            else if (lv > 1) m.SetLevel(lv);
            Expand(slot);
            return m;
        }

        private static void Hurt(StationSection m, float hp01, bool wreck = false) { if (m != null) m.StartHurt(hp01, wreck); }

        // ── 작전 제약 ── (null = 괜찮음)
        public static string BanBuild(ModuleType t)
        {
            StageDef d = Stages.Now;
            if (d.No(Ban.Build) && !ModuleDefs.Get(t).Fixed) return "이 작전에서 사용 불가";
            return BanConsole();
        }
        public static string BanConsole() => Stages.Now.No(Ban.Console) && RemoteBuild.Open == null && !NetWorld.Serving ? "콘솔 고장 · 밖에서만" : null;
    }
}
