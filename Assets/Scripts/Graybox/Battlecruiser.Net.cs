using System.IO;
using UnityEngine;

namespace ProjectN
{
    // v182 배틀크루저를 멀티에서: 자리 · 방향 · 체력은 묶음으로 · 정박/이동/교전/페이즈/스윕 빔/부위 파괴는 방장이 한 번씩 알림
    public partial class EnemyBattlecruiser
    {
        public override void NetWrite(BinaryWriter w, bool late)
        {
            base.NetWrite(w, late);
            float now = Time.time;
            w.Write((byte)((parked ? 1 : 0) | (incoming ? 2 : 0) | (Moving ? 4 : 0) | (parked && now < arriveUntil ? 8 : 0)));
            w.Write(ParkAz); w.Write(parkTo);
            w.Write(Moving ? moveStart + moveTime - now : 0f);
            w.Write((byte)phase); w.Write((byte)MaxFighters);
            for (int i = 0; i < NParts; i++) w.Write((byte)Mathf.CeilToInt(PartHp01(i) * 255f));
        }
        public override void NetRead(BinaryReader r)
        {
            base.NetRead(r);
            int f = r.ReadByte();
            float az = r.ReadSingle(), to = r.ReadSingle(), left = r.ReadSingle();
            int ph = r.ReadByte();
            MaxFighters = r.ReadByte();
            if ((f & 1) != 0) { Park(az, (f & 8) != 0); if ((f & 4) != 0) MoveFront(to, left); }
            else if ((f & 2) != 0) { Unlist(); incoming = true; }
            phase = Mathf.Clamp(ph, 1, 3);
            for (int i = 0; i < NParts; i++)
            {
                float h = r.ReadByte() / 255f;
                if (h > 0f) partHp[i] = partMax[i] * h; else if (partHp[i] > 0f) KillPart(i, false);
            }
            if (phase == 3) { leg = Leg.Out; OpenReactor(); }
        }
        // 부위 체력 (HUD · 0이 되는 것은 따로 알림)
        public void NetPartsWrite(BinaryWriter w) { for (int i = 0; i < NParts; i++) w.Write((byte)Mathf.CeilToInt(PartHp01(i) * 255f)); }
        public static void NetPartsRead(EnemyBattlecruiser b, BinaryReader r)
        {
            for (int i = 0; i < NParts; i++) { float h = r.ReadByte() / 255f; if (b != null && h > 0f && b.partHp[i] > 0f) b.partHp[i] = b.partMax[i] * h; }
        }
        public override byte NetState
        {
            get => (byte)((int)leg | (LaunchReady(Time.time) ? 4 : 0));
            set
            {
                var l = (Leg)(value & 3);
                if (l == Leg.In && leg != Leg.In && phase == 3)
                {
                    Sfx.Play("alarm", 0.9f, 1.05f);
                    Alerts.Push("융단폭격 · 적 모함 머리 위", new Color(1f, 0.45f, 0.4f), 4f);
                }
                leg = l;
                LaunchCue = (value & 4) != 0;
            }
        }
        public override void NetEvent(byte code, float[] a)
        {
            float now = Time.time;
            switch (code)
            {
                case EvPart: if (a.Length > 0) { int i = (int)a[0]; if (i >= 0 && i < NParts && partHp[i] > 0f) { KillPart(i, true); if (partHp[HullR] <= 0f && partHp[HullL] <= 0f) OpenReactor(); } } break;
                case EvMove: if (a.Length > 1) MoveFront(a[0], a[1]); break;
                case EvEngage: if (a.Length > 2) { Engage(a[0], a[1], (int)a[2]); NetWorld.Spawner?.NetBoss(this); } break;
                case EvPhase: if (a.Length > 0 && phase < (int)a[0]) NextPhase(); break;
                case EvSweep:
                    if (a.Length < 7) break;
                    sweepGun = lastSweepGun = (int)a[0];
                    sweepA = new Vector3(a[1], a[2], a[3]);
                    sweepB = new Vector3(a[4], a[5], a[6]);
                    sweepState = 1;
                    sweepAt = now + EnemyDefs.SweepWarn - 0.08f;
                    break;
            }
        }
        // 요격기가 나옴: 유도등이 따라 흐름
        public void NetFighter(EnemyInterceptor f, bool ride)
        {
            fighters.Add(f);
            if (ride) rideStart = lastLaunch = Time.time;
        }
        // 손님: 3페이즈 항로는 방장 자리를 따라가고 예고 숫자만 셈
        private Vector3 NetRun()
        {
            Vector3 c = station.transform.position, off = c - Pos;
            float horiz = new Vector2(off.x, off.z).magnitude;
            heading = Flat(transform.forward);
            flySpd = Mathf.Max(5f, netVel.magnitude);
            inRange = horiz < 300f && !Shifting;
            approaching = false;
            float ahead = Vector3.Dot(off, heading);
            BombIn = leg != Leg.In ? -1f : ahead > RunFrom ? (ahead - RunFrom) / flySpd : 0f;
            Bombing = leg == Leg.In && ahead <= RunFrom && ahead >= RunTo && !station.Dead;
            if (Bombing) Barrage(c);   // v219 빔과 빛줄기는 저마다 그림
            if (inRange) Patterns();
            return Vector3.zero;
        }
    }
}
