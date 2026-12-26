using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectN
{
    // v182 습격 시계를 멀티에서: 방장의 진행(지난 시간 · 다음 습격 · 목표 · 보스)을 손님에게 → 손님의 화면 표시는 같은 이름을 읽음
    public partial class DebrisSpawner
    {
        private bool held;
        private int netTargets;
        private bool netEscort;

        // 방장: 동료를 기다리는 동안 시계를 0에 묶어 둠 → 모두 오면 처음부터
        private bool Hold()
        {
            if (!NetWorld.Host) return false;
            if (!NetWorld.Go()) { held = true; t0 = Time.time; pending = null; next = Time.time + 3f; return true; }
            if (!held) return false;
            held = false;
            t0 = Time.time;
            next = Time.time + 3f;
            nextCluster = Time.time + 45f;
            if (Def.HasInfinite) QueueWave(); else QueueNode();
            return false;
        }

        public void NetWrite(BinaryWriter w)
        {
            w.Write(Elapsed);
            w.Write((byte)((StageCleared ? 1 : 0) | (bossSpawned ? 2 : 0) | (nodeBoss ? 4 : 0) | (targetsUp ? 8 : 0) | (StrikeOver ? 16 : 0) | (sorties.Count > 0 ? 32 : 0) | (bossAt >= 0f ? 64 : 0) | (EscortShip.Now != null ? 128 : 0)));
            w.Write((byte)FrontDir); w.Write((byte)Mathf.Min(255, waveIx));
            w.Write(radAt); w.Write(bossHeld);
            w.Write((byte)TargetsLeft); w.Write((byte)Mathf.Min(255, Hits)); w.Write((byte)Mathf.Min(255, Missed));
            w.Write(jumped);
            w.Write(Infinite ? InfiniteTime : -1f);
            bool bp = BossUp;
            w.Write(bp);
            if (bp) boss.NetPartsWrite(w);
            Salvage.NetWrite(w);   // v189
            w.Write(pending != null);
            if (pending == null) return;
            w.Write(pending.At - Time.time); w.Write((byte)pending.Ev); w.Write(pending.Label ?? "");
            w.Write((byte)pending.Dirs.Count); foreach (int d in pending.Dirs) w.Write((sbyte)d);
            int n = pending.Foes != null ? pending.Foes.Count : 0;
            w.Write((byte)n);
            for (int i = 0; i < n; i++) { w.Write(pending.Foes[i].Code); w.Write((byte)Mathf.Min(255, pending.Foes[i].N)); }
        }

        public void NetRead(BinaryReader r)
        {
            float el = r.ReadSingle();
            int f = r.ReadByte();
            if (Mathf.Abs(Elapsed - el) > 0.25f) t0 = Time.time - el;
            FrontDir = r.ReadByte() & 3; waveIx = r.ReadByte();
            radAt = r.ReadSingle(); bossHeld = r.ReadSingle();
            netTargets = r.ReadByte(); Hits = r.ReadByte(); Missed = r.ReadByte();
            bool jump = r.ReadBoolean();
            float inf = r.ReadSingle();
            if (r.ReadBoolean()) EnemyBattlecruiser.NetPartsRead(BossUp ? boss : null, r);
            bossSpawned = (f & 2) != 0; nodeBoss = (f & 4) != 0; targetsUp = (f & 8) != 0; StrikeOver = (f & 16) != 0;
            netLaunch = (f & 32) != 0;
            bossAt = (f & 64) != 0 ? 0f : -1f;
            carrierCalled = true;
            if ((f & 1) != 0 && !StageCleared) { StageCleared = true; NodeStars.Mark(station, Elapsed); }
            if ((f & 128) != 0 && !netEscort) { netEscort = true; EscortShip.Create(station, Flat(Turn(1))); }
            if (jump && !jumped) { jumped = true; EscortShip.Now?.JumpOut(); }
            if (Infinite && inf > 0f) rocheEnd = Time.time - inf;
            Salvage.NetRead(r, station);   // v189
            pending = null;
            if (!r.ReadBoolean()) return;
            var p = new Pending { At = Time.time + r.ReadSingle(), Ev = (Ev)r.ReadByte(), Label = r.ReadString() };
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) p.Dirs.Add(r.ReadSByte());
            n = r.ReadByte();
            if (n > 0) p.Foes = new List<Foe>();
            for (int i = 0; i < n; i++) p.Foes.Add(new Foe { Code = r.ReadString(), N = r.ReadByte() });
            pending = p;
        }
        private bool netLaunch;

        // 배틀크루저가 도착함: 정박한 모함이면 전선 · 아니면 보스
        public void NetBoss(EnemyBattlecruiser e)
        {
            if (e == null) return;
            if (e.Parked) { carrier = e; carrierCalled = true; }
            else { boss = e; bossSpawned = true; if (carrier == null) carrier = e; }
        }
        // 방장이 무한 모드를 고름
        public void NetInfinite() { StageCleared = true; ContinueInfinite(); }

        // 손님의 매 프레임: 보이는 것만
        private void NetFrame()
        {
            if (NetWorld.Holding) { t0 = Time.time; pending = null; return; }
            LaneLine();
            if (BossUp) { BossGone = true; BossPos = boss.transform.position; BossRot = boss.transform.rotation; }
        }
    }
}
