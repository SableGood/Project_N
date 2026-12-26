using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectN
{
    // ── v183 정거장 하나를 함께: 모듈 · 체력 · 단계 · 공사 · 동력 · 궤도 · He-3 = 방장 것 (초당 4번) ──
    //  짓기 · 강화 · 갈래 · 해체 · 켜고 끄기 · 수리 · 쓰는 돈 · 모함 지원은 손님이 부탁(NetCmd) → 방장이 자기 정거장에서 그대로 함 → 다음 묶음으로 돌아옴
    //  자리는 번호가 아니라 이름에서 뽑은 열쇠(ModuleSlot.Key)로 가리킴 (늘어난 순서가 달라도 같은 자리)
    public static partial class NetWorld
    {
        private static float nextStation, nextMend;
        private static ushort seq, lastSeq;
        private static bool ended;
        public static bool Serving { get; private set; }   // 방장이 손님의 부탁을 들어주는 중 (콘솔 고장 같은 내 쪽 제약은 안 따짐)
        private static readonly Dictionary<short, float> mend = new Dictionary<short, float>();

        private static void ResetStation() { nextStation = nextMend = 0f; seq = lastSeq = 0; ended = Serving = false; mend.Clear(); }

        private static void HostStation(float now)
        {
            if (now >= nextStation) { nextStation = now + 0.25f; Send(false, w => { w.Write((byte)W.Station); w.Write(++seq); Home.NetWrite(w); }); }
            if (!ended && (Home.Ended || Home.Dead)) { ended = true; Send(true, w => { w.Write((byte)W.End); Home.NetWriteEnd(w); }); }
        }
        // 모함 지원이 시작됨 → 손님도 같은 장면
        public static void SendCall(int i, Debris want) { if (Host) { ushort id = want != null ? want.NetId : (ushort)0; Send(true, w => { w.Write((byte)W.Call); w.Write((byte)i); w.Write(id); }); } }
        // 떨어져 나간 모듈 (해체와 구별해 바로 알림)
        public static void SectionLost(ModuleSlot s) { if (Host && s != null) { short k = s.Key; Send(true, w => { w.Write((byte)W.Lost); w.Write(k); }); } }

        private static void ReadStation(W k, BinaryReader r)
        {
            switch (k)
            {
                case W.Station:
                {
                    ushort n = r.ReadUInt16();
                    if (Home == null || lastSeq != 0 && (ushort)(n - lastSeq) > 30000) return;   // 늦게 온 옛 묶음
                    lastSeq = n;
                    if (!Home.Dead) Home.NetRead(r);
                    break;
                }
                case W.Lost: { ModuleSlot s = Home != null ? Home.SlotOf(r.ReadInt16()) : null; if (s != null && s.Module != null) s.Module.NetLost(); break; }
                case W.Call: { int i = r.ReadByte(); Support.Now?.NetRun(i, Find(r.ReadUInt16())); break; }
                case W.End: if (Home != null) Home.NetReadEnd(r); break;
                default: ReadSeats(k, r); break;
            }
        }

        // 수리: 쏘는 동안 모아서 0.2초마다
        public static void Mend(StationSection m, float amount)
        {
            if (m == null || m.Slot == null) return;
            mend.TryGetValue(m.Slot.Key, out float v);
            mend[m.Slot.Key] = v + amount;
        }
        private static void GuestStation(float now)
        {
            if (now < nextMend || mend.Count == 0) return;
            nextMend = now + 0.2f;
            foreach (KeyValuePair<short, float> k in mend) NetSession.Now?.SendCmd(NetCmd.Repair, k.Key, k.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            mend.Clear();
        }

        // 방장: 손님의 부탁
        public static void Do(int from, NetCmd c, short key, string arg)
        {
            if (!Host || Home == null || Home.Dead || c != NetCmd.Repair && !NetGuard.Ask(from)) return;
            ModuleSlot s = key != 0 ? Home.SlotOf(key) : null;
            StationSection m = s != null ? s.Module : null;
            float num = 0f;
            float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out num);
            if (!NetGuard.Fine(num)) num = 0f;   // v192
            Serving = true;
            try
            {
                switch (c)
                {
                    case NetCmd.Build: if (s != null && System.Enum.TryParse(arg, out ModuleType t)) Home.BuildModule(s, t); break;
                    case NetCmd.Upgrade: if (m != null) Home.Upgrade(m); break;
                    case NetCmd.Branch: if (m != null) Home.UpgradeTo(m, TechTree.Get(arg)); break;
                    case NetCmd.Dismantle: if (m != null) Home.Dismantle(m); break;
                    case NetCmd.Cancel: if (m != null && Home.Construction != null) { Construction.Job j = Home.Construction.JobOf(m); if (j != null) Home.Construction.Cancel(j); } break;
                    case NetCmd.Power: if (m != null) m.ManualOff = arg == "1"; break;
                    case NetCmd.Repair: if (m != null && (num = NetGuard.Mend(from, num)) > 0f) m.Repair(num); break;
                    case NetCmd.Boost: if (m != null && Home.Construction != null) Home.Construction.Boost(m); break;
                    case NetCmd.Feed: if (m != null && num > 0f) m.Feed(Mathf.Min(num, 10f)); break;
                    case NetCmd.Spend: if (num > 0f) Home.SpendHe3(Mathf.Min(num, Home.He3)); break;
                    case NetCmd.Aux:
                    {
                        MannedTurret mt = m != null ? m.GetComponent<MannedTurret>() : null;
                        string[] q = (arg ?? "").Split(':');
                        if (mt != null && q.Length == 2 && int.TryParse(q[0], out int i) && i >= 0 && i < 2 && System.Enum.TryParse(q[1], out AuxType a)) mt.OrderAux(i, a);
                        break;
                    }
                    case NetCmd.Hangar:
                    {
                        HangarModule h = m != null ? m.GetComponent<HangarModule>() : null;
                        if (h == null) break;
                        if (arg == "go") h.Launch(); else if (arg == "back") h.Recall(); else h.AutoLaunch = arg == "on";
                        break;
                    }
                    case NetCmd.Loot: Salvage.Now?.NetTake(from, arg); break;   // v189
                    case NetCmd.Over: if (m != null && m.TryGetComponent(out DomeShieldModule dome)) dome.Overcharge(); break;
                    case NetCmd.Support:
                    {
                        string[] q = (arg ?? "").Split(':');
                        if (Support.Now != null && q.Length == 2 && int.TryParse(q[0], out int i) && ushort.TryParse(q[1], out ushort id)) Support.Now.NetCall(i, Find(id));
                        break;
                    }
                }
            }
            finally { Serving = false; }
        }
        public static string Num(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    public partial class Station
    {
        public ModuleSlot SlotOf(short key) { foreach (ModuleSlot s in Slots) if (s != null && s.Key == key) return s; return null; }

        public void NetWrite(BinaryWriter w)
        {
            w.Write(He3); w.Write(Mined); w.Write(He3Rate); w.Write(Orbit); w.Write(OrbitRate); w.Write(OrbitDecay); w.Write(OrbitCap); w.Write(OrbitLoad);
            w.Write(PowerOut); w.Write(PowerDemand); w.Write(PowerPlan); w.Write(EnvCut); w.Write(CollisionMul);
            w.Write((byte)Mathf.Min(255, Latched));
            w.Write((ushort)EnemyKills); w.Write((ushort)ModuleKills); w.Write((ushort)Builds); w.Write((ushort)Upgrades);
            w.Write(ExtractAt >= 0f ? ExtractLeft : -1f);
            EscortShip es = EscortShip.Now;
            w.Write(es != null);
            if (es != null) { w.Write(es.Hp01); w.Write(es.Jump); }
            Support sp = Support.Now;
            w.Write((sbyte)(sp != null ? sp.Busy : -1));
            for (int i = 0; i < Support.Count; i++) w.Write(sp != null ? sp.Left(i) : 0f);
            // 모듈 (자리 순서 = 부모가 먼저)
            int n = 0;
            foreach (ModuleSlot s in Slots) if (s != null && s.Module != null && s.Module.State != SectionState.Lost) n++;
            w.Write((byte)n);
            foreach (ModuleSlot s in Slots)
            {
                StationSection m = s != null ? s.Module : null;
                if (m == null || m.State == SectionState.Lost) continue;
                w.Write(s.Key);
                w.Write((byte)m.Type);
                w.Write(m.Node != null ? (byte)(TechTree.All.IndexOf(m.Node) + 1) : (byte)0);
                w.Write((byte)m.Level);
                w.Write((ushort)Mathf.CeilToInt(m.Hp01 * 65535f));
                w.Write((byte)((m.State == SectionState.Wrecked ? 1 : 0) | (m.Building ? 2 : 0) | (m.Upgrading ? 4 : 0) | (m.ManualOff ? 8 : 0) | (m.Powered ? 16 : 0)));
                w.Write((ushort)Mathf.Min(65535, m.Invested));
                if (ModuleDefs.IsManned(m.Type)) { MannedTurret mt = m.GetComponent<MannedTurret>(); w.Write((byte)(mt != null ? mt.AuxOf(0) : 0)); w.Write((byte)(mt != null ? mt.AuxOf(1) : 0)); }
                if (m.Type == ModuleType.DomeShield) { DomeShieldModule dome = m.GetComponent<DomeShieldModule>(); w.Write(dome != null); if (dome != null) dome.NetWrite(w); }
            }
            var jobs = Construction != null ? Construction.Jobs : null;
            int jn = 0;
            if (jobs != null) foreach (Construction.Job j in jobs) if (!j.Dead && j.Target != null && j.Target.Slot != null) jn++;
            w.Write((byte)jn);
            if (jobs != null)
                foreach (Construction.Job j in jobs)
                {
                    if (j.Dead || j.Target == null || j.Target.Slot == null) continue;
                    w.Write(j.Target.Slot.Key); w.Write((byte)j.Kind); w.Write(j.Label ?? ""); w.Write(j.Need); w.Write(j.Done); w.Write((ushort)j.Cost);
                }
        }

        private readonly Dictionary<ModuleSlot, int> netMiss = new Dictionary<ModuleSlot, int>();
        private readonly HashSet<ModuleSlot> netSeen = new HashSet<ModuleSlot>();
        public void NetRead(BinaryReader r)
        {
            He3 = r.ReadSingle(); Mined = r.ReadSingle(); He3Rate = r.ReadSingle(); Orbit = Mathf.Max(0.01f, r.ReadSingle());   // 0%는 '끝' 알림으로만
            OrbitRate = r.ReadSingle(); OrbitDecay = r.ReadSingle(); OrbitCap = r.ReadSingle(); OrbitLoad = r.ReadSingle();
            PowerOut = r.ReadSingle(); PowerDemand = r.ReadSingle(); PowerPlan = r.ReadSingle(); EnvCut = r.ReadSingle(); CollisionMul = r.ReadSingle();
            Latched = r.ReadByte();
            EnemyKills = r.ReadUInt16(); ModuleKills = r.ReadUInt16(); Builds = r.ReadUInt16(); Upgrades = r.ReadUInt16();
            float ex = r.ReadSingle();
            ExtractAt = ex >= 0f ? Time.time + ex : -1f;
            if (r.ReadBoolean()) { float h = r.ReadSingle(), j = r.ReadSingle(); EscortShip.Now?.NetSet(h, j); }
            int busy = r.ReadSByte();
            var left = new float[Support.Count];
            for (int i = 0; i < left.Length; i++) left[i] = r.ReadSingle();
            Support.Now?.NetReady(busy, left);
            netSeen.Clear();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                short key = r.ReadInt16();
                var type = (ModuleType)r.ReadByte();
                int node = r.ReadByte(), lv = r.ReadByte();
                float hp = r.ReadUInt16() / 65535f;
                int f = r.ReadByte(), inv = r.ReadUInt16();
                AuxType a0 = AuxType.None, a1 = AuxType.None;
                if (ModuleDefs.IsManned(type)) { a0 = (AuxType)r.ReadByte(); a1 = (AuxType)r.ReadByte(); }
                Vector4 dv = new Vector4(-1f, 0f, 0f, 0f);
                if (type == ModuleType.DomeShield && r.ReadBoolean()) dv = DomeShieldModule.NetRead(r);
                ModuleSlot s = SlotOf(key);
                if (s == null) continue;   // 부모가 아직 안 늘어남 → 다음 묶음에서
                netSeen.Add(s);
                StationSection m = s.Module;
                bool building = (f & 2) != 0;
                if (m != null && (m.Type != type || m.State == SectionState.Lost)) { Unregister(m); if (m.State != SectionState.Lost) m.Remove(); m = null; }
                if (m == null)
                {
                    m = ModuleFactory.Create(s, type);
                    if (building) { m.StartBuilding(); GrayboxFx.Burst(m.Center, 1.2f, new Color(0.45f, 0.9f, 1f)); }
                }
                m.Invested = inv;
                bool was = m.Building;
                if (node > 0 && node <= TechTree.All.Count && m.Node != TechTree.All[node - 1])
                {
                    var path = new List<TechNode>();
                    for (TechNode q = TechTree.All[node - 1]; q != null && q != m.Node && q.Parent != null; q = TechTree.Get(q.Parent)) path.Insert(0, q);
                    foreach (TechNode q in path) m.SetNode(q);
                }
                else if (node == 0 && lv > m.Level) m.SetLevel(lv);
                m.NetApply((f & 1) != 0 ? SectionState.Wrecked : SectionState.Intact, hp, building, (f & 4) != 0, (f & 8) != 0, (f & 16) != 0);
                if (ModuleDefs.IsManned(type) && m.TryGetComponent(out MannedTurret gun)) { if (gun.AuxOf(0) != a0) gun.SetAux(0, a0); if (gun.AuxOf(1) != a1) gun.SetAux(1, a1); }
                if (dv.x >= 0f && m.TryGetComponent(out DomeShieldModule dm)) dm.NetApply(dv);
                if (was && !building) { GrayboxFx.Burst(m.Center, 2.2f, new Color(0.45f, 0.9f, 1f)); Sfx.At("st.build", m.Center); Alerts.Push($"건설 완료: {m.Def.Name}", new Color(0.55f, 0.95f, 1f), 2.5f); }
                if (!building && !s.Expanded) Expand(s);
            }
            // 방장 정거장에 없는 모듈 = 해체 (두 묶음 이어서 없을 때)
            foreach (ModuleSlot s in Slots.ToArray())
            {
                if (s == null || s.Module == null || s.Module.State == SectionState.Lost || netSeen.Contains(s)) { if (s != null) netMiss.Remove(s); continue; }
                netMiss.TryGetValue(s, out int c);
                netMiss[s] = c + 1;
                if (c < 1) continue;
                netMiss.Remove(s);
                StationSection m = s.Module;
                GrayboxFx.Burst(m.Center, 3f, new Color(0.7f, 0.7f, 0.75f));
                Sfx.At("st.dismantle", m.Center);
                Unregister(m);
                m.Remove();
            }
            int jn = r.ReadByte();
            var js = new List<Construction.NetJob>();
            for (int i = 0; i < jn; i++)
            {
                ModuleSlot s = SlotOf(r.ReadInt16());
                var j = new Construction.NetJob { Kind = (Construction.Kind)r.ReadByte(), Label = r.ReadString(), Need = r.ReadSingle(), Done = r.ReadSingle(), Cost = r.ReadUInt16() };
                j.Target = s != null ? s.Module : null;
                if (j.Target != null) js.Add(j);
            }
            Construction?.NetSync(js);
        }

        // 손님의 매 프레임: 동력 배분 · 궤도 · 채굴은 방장 것 → 여기서는 숫자를 사이만 채우고 보이는 것만
        private void NetUpdate(float dt)
        {
            Reach();
            if (!Stages.Now.No(Ban.Mining)) He3 += He3Rate * dt;
            Mined += He3Rate * dt;
            Orbit = Mathf.Clamp(Orbit + OrbitRate * dt, 0.01f, 100f);
            Reentry = Orbit < ReentryFrom ? 1f - Orbit / ReentryFrom : 0f;
            ReentryEffects();
        }

        // ── 끝 ──
        public void NetWriteEnd(BinaryWriter w)
        {
            w.Write((byte)((Extracted ? 1 : 0) | (Aborted ? 2 : 0) | (FailWhy != null ? 4 : 0) | (Ended ? 8 : 0) | (OrbitLost ? 16 : 0) | (Core == null || Core.Hp <= 0f ? 32 : 0)));
            w.Write(FailWhy ?? "");
            w.Write(StageBonus);
            w.Write(Mined);
            w.Write((ushort)EnemyKills); w.Write((ushort)ModuleKills); w.Write((ushort)Builds); w.Write((ushort)Upgrades);
        }
        public void NetReadEnd(BinaryReader r)
        {
            int f = r.ReadByte();
            string why = r.ReadString();
            int bonus = r.ReadInt32();
            float mined = r.ReadSingle();
            int ek = r.ReadUInt16(), mk = r.ReadUInt16(), bd = r.ReadUInt16(), up = r.ReadUInt16();
            if (Ended || Dead) return;
            Mined = mined; EnemyKills = ek; ModuleKills = mk; Builds = bd; Upgrades = up;
            StageBonus = bonus;
            if ((f & 16) != 0) Orbit = 0f;
            if ((f & 32) != 0 && Core != null) Core.NetApply(Core.State, 0f, false, false, false, false);
            if ((f & 4) != 0) FailWhy = why;
            if ((f & 2) != 0) { FailWhy = "방장이 작전을 끝냄"; Aborted = true; }
            Extracted = (f & 1) != 0;
            if ((f & 15) != 0) Ended = true;
            else { BreakAll(); Notify(Core); }
        }
    }
}
