using System;
using System.IO;
using UnityEngine;

namespace ProjectN
{
    // ── v184 대형 포탑 · 함재기를 나눠 타기 ──
    //  자리 하나에 한 사람 · 탄 사람 컴퓨터가 그 무기를 셈함 (피해 = 맞혔다고 방장에게) · 다른 화면은 겨눈 곳과 쏘는 모습만 따라 그림
    //  포탑: 아무도 안 타면 AI 사수 (진짜 피해는 방장 쪽 AI) · 기체: 아무도 안 타면 방장의 오토 파일럿 → 자리를 방장이 보냄
    public static partial class NetWorld
    {
        private static float nextGun, nextCraft;
        private static bool gunWas;
        private static void ResetSeats() { nextGun = nextCraft = 0f; gunWas = false; }
        private static byte MeId => (byte)Mathf.Max(0, NetSession.Now?.Me != null ? NetSession.Now.Me.Id : 0);
        public static string NameOf(int id) { NetPlayer p = NetSession.Now?.Players.Find(q => q.Id == id); return p != null ? p.Name : "동료"; }

        private static void HostSeats(float now) => Seats(now);
        private static void GuestSeats(float now) => Seats(now);
        private static void Seats(float now)
        {
            if (Home == null) return;
            MannedTurret g = MannedTurret.Active;
            bool gun = g != null && g.Local && g.Section != null && g.Section.Slot != null;
            if (gun && now >= nextGun || !gun && gunWas)
            {
                nextGun = now + 0.07f;
                byte me = MeId;
                short key = g != null && g.Section != null && g.Section.Slot != null ? g.Section.Slot.Key : (short)0;
                byte f = gun ? g.NetFlags : (byte)0;
                Vector3 aim = g != null ? g.AimPoint : Vector3.zero;
                Send(gun, me, w => WriteGun(w, me, key, f, aim));
            }
            gunWas = gun;
            if (now < nextCraft) return;
            nextCraft = now + 0.07f;
            foreach (HangarModule h in HangarModule.Live)
            {
                if (h == null || h.Ship == null || h.Section == null || h.Section.Slot == null || !h.NetDrives) continue;
                HangarModule q = h;
                byte who = h.Aboard ? MeId : (byte)255;
                if (!h.NetDue(now)) continue;
                Send(true, who, w => { w.Write((byte)W.Craft); w.Write(who); w.Write(q.Section.Slot.Key); q.NetWrite(w); });
            }
        }
        // 기체에서 내림 (착함 · 잃음) → 방장이 다시 맡음
        public static void LeaveCraft(HangarModule h)
        {
            if (!Net.Shared || h == null || h.Section == null || h.Section.Slot == null || h.Ship == null) return;
            Send(false, 0, w => { w.Write((byte)W.Craft); w.Write((byte)255); w.Write(h.Section.Slot.Key); h.NetWrite(w); });
        }
        private static void Send(bool loose, byte who, Action<BinaryWriter> f) => Send(!loose, f);
        private static void WriteGun(BinaryWriter w, byte who, short key, byte flags, Vector3 aim) { w.Write((byte)W.Gun); w.Write(who); w.Write(key); w.Write(flags); V3(w, aim); }

        // 손님이 받음 (방장 것 · 방장이 전해 준 다른 손님 것)
        private static void ReadSeats(W k, BinaryReader r)
        {
            if (k == W.Gun) ReadGun(r.ReadByte(), r);
            else if (k == W.Craft) ReadCraft(r.ReadByte(), r, 0);
        }
        // 방장이 받음 → 자기 화면에 넣고 다른 손님에게 전함
        private static void HostRead(int from, W k, BinaryReader r)
        {
            if (k != W.Gun && k != W.Craft) return;
            byte who = r.ReadByte();
            byte[] rest = r.ReadBytes(200);
            if (who != 255 && who != from) return;
            using (var q = new BinaryReader(new MemoryStream(rest))) { if (k == W.Gun) ReadGun((byte)from, q); else ReadCraft(who, q, from); }
            NetSession s = NetSession.Now;
            if (s == null) return;
            foreach (NetPlayer p in s.Players)
                if (!p.Me && !p.Test && p.Id != from) Send(who == 255, w => { w.Write((byte)k); w.Write(who); w.Write(rest); }, p.Id);
        }
        private static void ReadGun(byte who, BinaryReader r)
        {
            short key = r.ReadInt16();
            byte f = r.ReadByte();
            Vector3 aim = V3(r);
            MannedTurret g = Home != null ? Home.SlotOf(key)?.Module?.GetComponent<MannedTurret>() : null;
            if (g == null || who == MeId) return;
            // 둘이 같은 순간에 탐 → 번호가 작은 사람이 남음
            if (g.Local && (f & 1) != 0)
            {
                if (who > MeId) return;
                Alerts.Push($"{NameOf(who)} · 먼저 탐", new Color(1f, 0.7f, 0.35f), 2f);
                TetherPlayer.Main?.ExitTurret();
            }
            g.NetAim(who, f, aim);
        }
        private static void ReadCraft(byte who, BinaryReader r, int from)
        {
            HangarModule h = Home != null ? Home.SlotOf(r.ReadInt16())?.Module?.GetComponent<HangarModule>() : null;
            if (h == null) return;
            if (h.Aboard)
            {
                if (who == 255 || who > MeId) return;
                Alerts.Push($"{NameOf(who)} · 먼저 탐", new Color(1f, 0.7f, 0.35f), 2f);
                h.NetEvict();
            }
            if (Host && who == 255 && h.RemotePilot != from) return;   // 이미 다른 사람이 맡음
            h.NetRead(who == 255 ? -1 : who, r);
        }
    }

    public partial class HangarModule
    {
        // ── v184 멀티 ──
        public int RemotePilot { get; private set; } = -1;   // 다른 사람이 조종 중 (번호 · -1 = 아님)
        private bool Puppet => !Aboard && (NetWorld.Guest || NetWorld.Host && RemotePilot >= 0);
        public bool NetDrives => Aboard || NetWorld.Host && RemotePilot < 0;
        private float netAt = -9f, netNext, netShot;
        private bool netFire, netBoost;
        private Vector3 netPos, netVel, netAim, sentPos;
        private Quaternion netRot = Quaternion.identity;
        private float sentAt = -9f;
        public string ShipCode => ship is FighterShip && ship.Def != null ? ship.Def.Code : Fighters.Hero;

        // 격납 중에는 1초에 한 번
        public bool NetDue(float now) { if (now < netNext) return false; netNext = now + (State == Mode.Docked ? 1f : 0.06f); return true; }
        public void NetWrite(BinaryWriter w)
        {
            Vector3 p = ship.transform.position;
            float now = Time.unscaledTime;
            Vector3 v = State == Mode.Manual ? vel : now - sentAt > 0.01f && now - sentAt < 0.5f ? (p - sentPos) / (now - sentAt) : Vector3.zero;
            sentPos = p; sentAt = now;
            w.Write((byte)State);
            w.Write((byte)((boosting ? 1 : 0) | (Trigger && State == Mode.Manual && !overheated ? 2 : 0) | (AutoLaunch ? 4 : 0)));
            NetWorld.V3(w, p);
            w.Write(NetWorld.PackRot(ship.transform.rotation));
            NetWorld.V3(w, v);
            NetWorld.V3(w, AimPoint);
            w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(Energy01) * 255f));
            w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(Hull01) * 255f));
            w.Write(ShipCode);
        }
        public void NetRead(int pilot, BinaryReader r)
        {
            var mode = (Mode)r.ReadByte();
            int f = r.ReadByte();
            netPos = NetWorld.V3(r);
            netRot = NetWorld.UnpackRot(r.ReadUInt32());
            netVel = NetWorld.V3(r);
            netAim = NetWorld.V3(r);
            float en = r.ReadByte() / 255f, hu = r.ReadByte() / 255f;
            string code = r.ReadString();
            if (code != ShipCode) Equip(code);
            if (mode == Mode.Launching && State == Mode.Docked) Sfx.At("hero.launch", rig.root.TransformPoint(rig.mouth));
            RemotePilot = pilot;
            State = mode;
            netBoost = (f & 1) != 0; netFire = (f & 2) != 0;
            if (NetWorld.Guest) AutoLaunch = (f & 4) != 0;
            Energy01 = en; Hull01 = hu;
            netAt = Time.unscaledTime;
            heading = netRot * Vector3.forward;
        }
        // 다른 사람이 먼저 탔음
        public void NetEvict() { ResetSkill(); State = Mode.Docked; Disembark(false); }

        // 받은 대로 그리기만 (true = 여기서 끝)
        private bool NetFrame(float dt)
        {
            if (!Puppet) return false;
            float age = Time.unscaledTime - netAt;
            if (RemotePilot >= 0 && age > 3f)   // 조종하던 사람이 끊김 → 방장이 자동 귀환으로 거둠
            {
                RemotePilot = -1;
                if (NetWorld.Host) { if (State != Mode.Docked) { State = Mode.Returning; heading = ship.transform.forward; } return false; }
            }
            Transform s = ship.transform;
            vel = netVel;
            if (State == Mode.Docked || netAt < 0f)
            {
                s.SetPositionAndRotation(DockPos, rig.root.rotation);
                Guide(-1f);
                ship.StowTurret(dt);
                ship.Thrust(0.2f);
                return true;
            }
            Vector3 want = netPos + netVel * Mathf.Min(age, 0.3f);
            if ((want - s.position).sqrMagnitude > 60f * 60f) s.position = want;
            else s.position = Vector3.Lerp(s.position + netVel * dt, want, 1f - Mathf.Exp(-12f * dt));
            s.rotation = Unit(Quaternion.Slerp(s.rotation, netRot, 1f - Mathf.Exp(-14f * dt)));
            ship.Thrust(netBoost ? 2f : State == Mode.Manual ? 0.3f + 0.9f * Mathf.Clamp01(netVel.magnitude / Mathf.Max(1f, Cruise)) : 1f);
            if (RemotePilot >= 0) Afterburner.For(ship)?.Run(netBoost, false);
            Guide(State == Mode.Launching || State == Mode.Landing ? Mathf.Repeat(Time.time * 1.4f, 1f) : -1f);
            if (RemotePilot < 0) { if (State == Mode.Escort && sec.Station != null) Shoot(sec.Station); }   // 오토 파일럿 사격 = 그림 (피해는 방장 것)
            else if (netFire && Time.time >= netShot)
            {
                netShot = Time.time + 1f / 12f;
                if (ship.HasTurret) ship.AimTurret(netAim, dt);
                Vector3 from = s.TransformPoint(gun++ % 2 == 0 ? ship.GunL : ship.GunR), d = netAim - from;
                if (d.sqrMagnitude < 1f || !ship.HasTurret && Vector3.Angle(d, s.forward) > 25f) d = s.forward * PilotRange;
                WeaponFx.Bullet(FireStyle.MG, from, from + Vector3.ClampMagnitude(d, PilotRange), gun % 3 == 0);
                DotFx.Muzzle(from, d, 0.7f);
                Sfx.At("hero.fire", from, 0.7f);
            }
            else if (!netFire) ship.StowTurret(dt);
            RcsTick(dt);
            return true;
        }

        // 격납고 기체를 바꿈: 멀티에서는 타는 사람이 자기 기체를 끌고 나감
        private void Equip(string code)
        {
            Vector3 p = ship.transform.position;
            Quaternion q = ship.transform.rotation;
            Destroy(ship.gameObject);
            ship = null;
            MakeShip(code == Fighters.Hero ? null : Fighters.Of(code));
            if (ship != null && State != Mode.Docked) ship.transform.SetPositionAndRotation(p, q);
            gunsReady = false;
            rcsInit = false;
        }
    }
}
