using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectN
{
    // ── v182 한 세계를 함께 (방장이 계산 · 손님은 받아서 그림) ──
    //  손님 쪽 규칙: 적과 데브리는 방장이 만든 것만 있음 · 적의 생각(Think)은 손님 쪽에서도 돌지만 '보이는 것'(광선 · 불꽃 · 조준선)만 쓰고 자리는 방장 것을 따라감
    //   - 손님이 준 피해(Mine) = 방장에게 보냄 · 손님 쪽 포탑·드론이 준 피해는 그림일 뿐 (방장 쪽 포탑이 진짜)
    //   - 정거장이 받는 피해 · 수리 · 돈 = 방장 것만 (NetWorld.Station) · 내 우주복이 맞는 것은 저마다 자기 화면에서
    //  보내는 것: 태어남(Born) · 자리 묶음(Snap 초당 12번 · 데브리는 3번) · 없어짐(Gone) · 큰 적의 일(Event)
    public static partial class NetWorld
    {
        private enum W : byte { Ready, Born, Snap, Gone, Event, Hit, Part, Effect, Need, Clock, Say, Push, Sound, Station, Lost, End, Infinite, Seat, Gun, Craft, Call }
        public enum Fx : byte { Slow, SlowFor, Mark, Burn, BurnAdd, Knock, Stun, Soften }

        public static bool Guest => Net.Shared && Net.Role == NetRole.Guest;
        public static bool Host => Net.Shared && Net.Role == NetRole.Host;

        // 지금 피해를 주는 것이 '나'인지 (손님만 뜻이 있음) — using (NetWorld.Me()) { … }
        private static int mine;
        public static bool Mine => mine > 0;
        public readonly struct Scope : IDisposable
        {
            private readonly int kind;
            public Scope(int k) { kind = k; Add(k, 1); }
            public void Dispose() => Add(kind, -1);
            private static void Add(int k, int d) { if (k == 1) mine += d; else if (k == 2) making += d; else if (k == 3) telling += d; else if (k == 4) muted += d; else if (k == 5) hush += d; }
        }
        public static Scope Me(bool on = true) => new Scope(on ? 1 : 0);
        private static int making, telling, muted;
        public static Scope Make() => new Scope(2);
        public static bool Ghosting => Guest && making == 0;          // 손님 쪽에서 저절로 생기려는 적 → 껍데기만 (방장이 보내 줌)
        public static Scope Tell() => new Scope(Host ? 3 : 0);        // 이 안의 교신·알림·소리는 손님에게도
        public static bool Telling => telling > 0 && hush == 0;
        private static int hush;
        public static Scope Hush() => new Scope(5);                   // 이미 보낸 일에 딸린 소리 (두 번 보내지 않게)
        public static Scope Mute(bool on = true) => new Scope(on ? 4 : 0);   // 남이 쏘는 것을 그리는 동안 (피해 없음)
        public static bool Muted => muted > 0;

        private static readonly Dictionary<ushort, Debris> byId = new Dictionary<ushort, Debris>();
        private static readonly List<Debris> fresh = new List<Debris>();
        private static readonly Dictionary<ushort, float> asked = new Dictionary<ushort, float>(), buried = new Dictionary<ushort, float>();
        private static readonly HashSet<int> ready = new HashSet<int>();
        private static ushort lastId;
        private static float nextFoes, nextRocks, nextClock, began;
        public static int Killer => killer;
        private static int killer;                 // 지금 맞힌 사람 (방장이 손님의 피해를 셈하는 동안)
        public static Station Home;
        public static DebrisSpawner Spawner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();
        // 새 작전
        public static void Reset()
        {
            byId.Clear(); fresh.Clear(); asked.Clear(); buried.Clear(); ready.Clear(); flocks.Clear();
            lastId = 0; mine = making = telling = muted = hush = killer = 0;
            hits.Clear(); nextHits = 0f;
            nextFoes = nextRocks = nextClock = 0f;
            began = -1f;
            Home = null; Spawner = null;
            started = false;
            ResetStation();
            ResetSeats();
        }

        // ── 시작 맞추기: 모두 정거장에 도착해야 습격 시계가 돎 ──
        private static bool started;
        public static bool Holding => Net.Shared && !started;
        public static string HoldText => Net.Role == NetRole.Guest ? "방장을 기다리는 중" : $"동료를 기다리는 중 · {ready.Count}/{Guests}";
        private static int Guests { get { int n = 0; NetSession s = NetSession.Now; if (s != null) foreach (NetPlayer p in s.Players) if (!p.Me && !p.Test && p.Away) n++; return n; } }
        public static void Enter(Station st, DebrisSpawner sp)
        {
            Home = st; Spawner = sp;
            began = Time.unscaledTime;
            told = false;
        }
        private static bool told;
        // 출격 연출이 끝나야 도착한 것 (멀티에서는 연출을 보는 동안에도 세계가 멈추지 않으므로)
        private static bool Here => Home != null && Time.unscaledTime - began > 1.2f && !Cine.Active;
        // 방장과 끊김: 계산하던 쪽이 사라져 이어 갈 수 없음 → 작전 중단 (캔 He-3은 모두 가져감)
        public static void Cut(string why) { if (Guest && Home != null) Home.NetCut(why); }
        // 방장: 이제 시작해도 되나 (모두 왔거나 60초가 지남)
        public static bool Go()
        {
            if (started) return true;
            if (!Here) return false;
            NetSession s = NetSession.Now;
            bool all = true;
            if (s != null) foreach (NetPlayer p in s.Players) if (!p.Me && !p.Test && p.Away && !ready.Contains(p.Id)) all = false;
            if (!all && Time.unscaledTime - began < 60f) return false;
            started = true;
            return true;
        }

        // ── 보내기 ──
        private static void Send(bool reliable, Action<BinaryWriter> f, int to = -1) => NetSession.Now?.SendWorld(f, reliable, to);
        public static void V3(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        public static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private const float PosUnit = 0.02f, VelUnit = 0.01f;
        private static short Q(float v, float u) => (short)Mathf.Clamp(Mathf.RoundToInt(v / u), short.MinValue, short.MaxValue);
        private static void Q3(BinaryWriter w, Vector3 v, float u) { w.Write(Q(v.x, u)); w.Write(Q(v.y, u)); w.Write(Q(v.z, u)); }
        private static Vector3 Q3(BinaryReader r, float u) => new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * u;
        // 방향 4바이트: 가장 큰 성분을 빼고 나머지 셋을 10비트씩
        public static uint PackRot(Quaternion q)
        {
            float[] c = { q.x, q.y, q.z, q.w };
            int m = 0;
            for (int i = 1; i < 4; i++) if (Mathf.Abs(c[i]) > Mathf.Abs(c[m])) m = i;
            float s = c[m] < 0f ? -1f : 1f;
            uint o = (uint)m;
            for (int i = 0; i < 4; i++) if (i != m) o = o << 10 | (uint)Mathf.Clamp(Mathf.RoundToInt((c[i] * s * 0.70710678f + 0.5f) * 1023f), 0, 1023);
            return o;
        }
        public static Quaternion UnpackRot(uint o)
        {
            var c = new float[4];
            int m = (int)(o >> 30);
            float sum = 0f;
            for (int i = 3; i >= 0; i--)
            {
                if (i == m) continue;
                c[i] = ((o & 1023) / 1023f - 0.5f) * 1.41421356f;
                sum += c[i] * c[i];
                o >>= 10;
            }
            c[m] = Mathf.Sqrt(Mathf.Max(0f, 1f - sum));
            return new Quaternion(c[0], c[1], c[2], c[3]).normalized;
        }

        // ── 태어남 ──
        //  종류: 0 데브리 · 1~ 적 · 20 유도 미사일 · 21 폭탄
        private const byte KRock = 0, KRocket = 20, KBomb = 21;
        private static byte KindOf(Debris d)
        {
            switch (d)
            {
                case EnemyDrone _: return 1;
                case EnemyBoarder _: return 2;
                case EnemyCryo _: return 3;
                case EnemyFreighter _: return 14;
                case EnemyCarrier _: return 4;
                case EnemyTwin _: return 12;
                case EnemyGunship _: return 5;
                case EnemyBattlecruiser _: return 6;
                case EnemyInterceptor _: return 7;
                case EnemySwarm _: return 8;
                case EnemyMainBattery _: return 10;
                case EnemyBattery _: return 9;
                case EnemyIceberg _: return 11;
                case EnemySiege _: return 13;
                case EnemyShot s: return s.IsBomb ? KBomb : KRocket;
                default: return KRock;
            }
        }
        private static Enemy MakeEnemy(byte k, Station st, Vector3 p, Quaternion q, float hpM, float dmgM, bool warp)
        {
            switch (k)
            {
                case 1: return Enemy.Spawn<EnemyDrone>(EnemyDefs.Drone, st, p, q, hpM, dmgM, warp);
                case 2: return Enemy.Spawn<EnemyBoarder>(EnemyDefs.Boarder, st, p, q, hpM, dmgM, warp);
                case 3: return Enemy.Spawn<EnemyCryo>(EnemyDefs.Cryo, st, p, q, hpM, dmgM, warp);
                case 4: return Enemy.Spawn<EnemyCarrier>(EnemyDefs.Carrier, st, p, q, hpM, dmgM, warp);
                case 5: return Enemy.Spawn<EnemyGunship>(EnemyDefs.Gunship, st, p, q, hpM, dmgM, warp);
                case 6: return Enemy.Spawn<EnemyBattlecruiser>(EnemyDefs.Battlecruiser, st, p, q, hpM, dmgM, warp);
                case 7: return Enemy.Spawn<EnemyInterceptor>(EnemyDefs.Fighter, st, p, q, hpM, dmgM, warp);
                case 8: return Enemy.Spawn<EnemySwarm>(EnemyDefs.Swarm, st, p, q, hpM, dmgM, warp);
                case 9: return Enemy.Spawn<EnemyBattery>(StageEnemyDefs.Battery, st, p, q, hpM, dmgM, warp);
                case 10: return Enemy.Spawn<EnemyMainBattery>(StageEnemyDefs.MainBattery, st, p, q, hpM, dmgM, warp);
                case 11: return Enemy.Spawn<EnemyIceberg>(StageEnemyDefs.Iceberg, st, p, q, hpM, dmgM, warp);
                case 12: return Enemy.Spawn<EnemyTwin>(StageEnemyDefs.Twin, st, p, q, hpM, dmgM, warp);
                case 13: return Enemy.Spawn<EnemySiege>(StageEnemyDefs.Siege, st, p, q, hpM, dmgM, warp);
                case 14: return Enemy.Spawn<EnemyFreighter>(StageEnemyDefs.Freighter, st, p, q, hpM, dmgM, warp);
                default: return null;
            }
        }

        // 방장: 새로 생긴 것 (생긴 프레임에는 아직 덜 채워져 있어 다음 프레임 머리에 보냄)
        public static void Track(Debris d)
        {
            if (!Host || making > 0 || d == null || d.NetId != 0) return;   // making = 그림을 찍으려고 잠깐 만든 것
            do { lastId++; if (lastId == 0) lastId = 1; } while (byId.ContainsKey(lastId));
            d.NetId = lastId;
            byId[lastId] = d;
            fresh.Add(d);
        }
        public static Debris Find(ushort id) => id != 0 && byId.TryGetValue(id, out Debris d) && d != null ? d : null;

        private static void WriteBorn(BinaryWriter w, Debris d, bool late)
        {
            byte k = KindOf(d);
            w.Write((byte)W.Born);
            w.Write(d.NetId);
            w.Write(k);
            V3(w, d.transform.position);
            w.Write(PackRot(d.transform.rotation));
            w.Write((byte)Mathf.RoundToInt(d.Hp01 * 255f));
            d.NetWrite(w, late);
        }
        private static void ReadBorn(BinaryReader r)
        {
            ushort id = r.ReadUInt16();
            byte k = r.ReadByte();
            Vector3 p = V3(r);
            Quaternion q = UnpackRot(r.ReadUInt32());
            float hp01 = r.ReadByte() / 255f;
            if (Home == null || Find(id) != null || buried.ContainsKey(id)) return;
            Debris d;
            using (Make())
            {
                if (k == KRock) d = Debris.NetRock(Home, p, r);
                else if (k == KRocket || k == KBomb) d = EnemyShot.NetShot(Home, p, k == KBomb, r);
                else
                {
                    float hpM = r.ReadSingle(), dmgM = r.ReadSingle();
                    bool warp = r.ReadBoolean();
                    Enemy e = MakeEnemy(k, Home, p, q, hpM, dmgM, warp);
                    if (e != null) { e.NetId = id; byId[id] = e; e.NetRead(r); }
                    d = e;
                    if (e is EnemyBattlecruiser bc) Spawner?.NetBoss(bc);
                }
            }
            if (d == null) return;
            d.NetId = id;
            byId[id] = d;
            d.NetPlace(p, q, d.Velocity, hp01, true);
        }

        // ── 매 프레임 (NetPump) ──
        public static void Tick()
        {
            if (!Net.Shared) return;
            if (!Host) { GuestTick(); return; }
            foreach (Debris d in fresh) if (d != null && d.NetId != 0 && d.Alive) { Debris q = d; Send(true, w => WriteBorn(w, q, false)); }
            fresh.Clear();
            float now = Time.unscaledTime;
            if (Home == null || Spawner == null) return;
            if (now >= nextFoes) { nextFoes = now + 0.085f; Snap(false); }
            if (now >= nextRocks) { nextRocks = now + 0.33f; Snap(true); }
            if (now >= nextClock) { nextClock = now + 0.33f; if (started) Send(false, w => { w.Write((byte)W.Clock); Spawner.NetWrite(w); }); }
            HostStation(now);
            HostSeats(now);
        }

        // 자리 묶음: 한 묶음이 1200바이트를 넘지 않게 나눔
        private static readonly List<Debris> snap = new List<Debris>();
        private static void Snap(bool rocks)
        {
            snap.Clear();
            foreach (KeyValuePair<ushort, Debris> k in byId) if (k.Value != null && k.Value.Alive && k.Value.NetFast != rocks) snap.Add(k.Value);
            for (int i = 0; i < snap.Count; i += 60)
            {
                int from = i, n = Mathf.Min(60, snap.Count - i);
                Send(false, w =>
                {
                    w.Write((byte)W.Snap);
                    w.Write((byte)((rocks ? 128 : 0) | n));
                    for (int j = from; j < from + n; j++)
                    {
                        Debris d = snap[j];
                        w.Write(d.NetId);
                        Q3(w, d.transform.position, PosUnit);
                        if (rocks) Q3(w, d.Velocity, VelUnit);
                        else { w.Write(PackRot(d.transform.rotation)); w.Write(d is Enemy en ? en.NetState : (byte)0); }
                        w.Write((byte)Mathf.CeilToInt(d.Hp01 * 255f));
                    }
                });
            }
        }
        private static void ReadSnap(BinaryReader r)
        {
            int h = r.ReadByte(), n = h & 127;
            bool rocks = (h & 128) != 0;
            for (int i = 0; i < n; i++)
            {
                ushort id = r.ReadUInt16();
                Vector3 p = Q3(r, PosUnit), v = Vector3.zero;
                Quaternion q = Quaternion.identity;
                byte st = 0;
                if (rocks) v = Q3(r, VelUnit); else { q = UnpackRot(r.ReadUInt32()); st = r.ReadByte(); }
                float hp = r.ReadByte() / 255f;
                Debris d = Find(id);
                if (d == null) { Need(id); continue; }
                d.NetPlace(p, q, v, hp, false);
                if (!rocks && d is Enemy e) e.NetState = st;
            }
        }
        // 손님: 모르는 것이 살아 있다고 함 → 다시 보내 달라고 함 (한 번에 하나씩 · 1.5초마다)
        private static void Need(ushort id)
        {
            if (Home == null || buried.ContainsKey(id)) return;
            float now = Time.unscaledTime;
            if (asked.TryGetValue(id, out float at) && now - at < 1.5f) return;
            bool first = !asked.ContainsKey(id);
            asked[id] = now;
            if (!first) Send(true, w => { w.Write((byte)W.Need); w.Write(id); });   // 처음에는 태어남이 뒤따라올 수 있으므로 기다림
        }

        // ── 없어짐 ── by: 0 그냥 · 1 격파 · 2 부딪혀 터짐 · 3 사그라짐
        public static void Gone(Debris d)
        {
            ushort id = d.NetId;
            byId.Remove(id);
            if (!Host || Home == null) return;
            Vector3 p = d.transform.position;
            byte by = d.GoneBy;
            int who = by == 1 ? d.KilledBy : 0;
            Send(true, w => { w.Write((byte)W.Gone); w.Write(id); w.Write(by); w.Write((byte)who); Q3(w, p, PosUnit); });
        }
        private static void ReadGone(BinaryReader r)
        {
            ushort id = r.ReadUInt16();
            byte by = r.ReadByte(), who = r.ReadByte();
            Vector3 p = Q3(r, PosUnit);
            buried[id] = Time.unscaledTime;
            if (byId.TryGetValue(id, out Debris d) && d != null)
            {
                byId.Remove(id);
                d.NetGone(by, p);
                if (by == 1 && who != 0 && NetSession.Now?.Me != null && who == NetSession.Now.Me.Id) TetherPlayer.Main?.NetKill();
            }
        }
        private static readonly List<ushort> old = new List<ushort>();
        private static void GuestTick()
        {
            if (buried.Count > 400)   // 번호는 돌려 쓰므로 오래된 것은 잊음
            {
                old.Clear();
                foreach (KeyValuePair<ushort, float> k in buried) if (Time.unscaledTime - k.Value > 20f) old.Add(k.Key);
                foreach (ushort k in old) buried.Remove(k);
            }
            FlushHits(Time.unscaledTime);
            GuestStation(Time.unscaledTime);
            GuestSeats(Time.unscaledTime);
            if (!told && Here) { told = true; Send(true, w => w.Write((byte)W.Ready)); }
        }

        // ── 맞힘 (손님 → 방장) ──
        //  빔 · 개틀링처럼 잦은 것은 0.05초 동안 모아 한 번에
        private static readonly Dictionary<int, float> hits = new Dictionary<int, float>();
        private static float nextHits;
        public static void SendHit(Debris d, float dmg, bool fp)
        {
            int k = d.NetId << 1 | (fp ? 1 : 0);
            hits.TryGetValue(k, out float v);
            hits[k] = v + dmg;
        }
        private static void FlushHits(float now)
        {
            if (hits.Count == 0 || now < nextHits) return;
            nextHits = now + 0.05f;
            foreach (KeyValuePair<int, float> k in hits)
            {
                ushort id = (ushort)(k.Key >> 1);
                bool fp = (k.Key & 1) != 0;
                float dmg = k.Value;
                Send(true, w => { w.Write((byte)W.Hit); w.Write(id); w.Write(dmg); w.Write(fp); });
            }
            hits.Clear();
        }
        public static void SendPart(Debris d, int part, float dmg) { ushort id = d.NetId; Send(true, w => { w.Write((byte)W.Part); w.Write(id); w.Write((byte)part); w.Write(dmg); }); }
        public static bool SendEffect(Debris d, Fx k, float a, float b = 0f, float c = 0f)
        {
            if (Muted) return true;
            if (!Guest || !Mine || d.NetId == 0) return false;
            ushort id = d.NetId;
            Send(true, w => { w.Write((byte)W.Effect); w.Write(id); w.Write((byte)k); w.Write(a); w.Write(b); w.Write(c); });
            return true;
        }

        // ── 큰 적의 일 (방장 → 손님): 전선 이동 · 교전 · 페이즈 · 스윕 빔 · 부위 파괴 · 조준 ──
        public static void SendEvent(Enemy e, byte code, params float[] a)
        {
            if (!Host || e.NetId == 0) return;
            ushort id = e.NetId;
            Send(true, w => { w.Write((byte)W.Event); w.Write(id); w.Write(code); w.Write((byte)a.Length); foreach (float f in a) w.Write(f); });
        }

        // ── 교신 · 알림 · 소리 ──
        public static void SendSay(string t, byte kind, float dur) => Send(true, w => { w.Write((byte)W.Say); w.Write(t); w.Write(kind); w.Write(dur); });
        public static void SendPush(string t, Color c, float dur) => Send(true, w => { w.Write((byte)W.Push); w.Write(t); w.Write(c.r); w.Write(c.g); w.Write(c.b); w.Write(dur); });
        public static void SendSound(string k, float v, float p) => Send(true, w => { w.Write((byte)W.Sound); w.Write(k); w.Write(v); w.Write(p); });

        // ── 받기 ──
        public static void Read(int from, BinaryReader r)
        {
            if (!Net.Shared) return;
            var k = (W)r.ReadByte();
            if (Host) { ReadHost(from, k, r); return; }
            switch (k)
            {
                case W.Born: ReadBorn(r); break;
                case W.Snap: ReadSnap(r); break;
                case W.Gone: ReadGone(r); break;
                case W.Event:
                {
                    Enemy e = Find(r.ReadUInt16()) as Enemy;
                    byte code = r.ReadByte();
                    var a = new float[r.ReadByte()];
                    for (int i = 0; i < a.Length; i++) a[i] = r.ReadSingle();
                    if (e != null && e.Alive) e.NetEvent(code, a);
                    break;
                }
                case W.Clock: if (Spawner != null) { started = true; Spawner.NetRead(r); } break;
                case W.Say: Comms.Say(r.ReadString(), (CommsKind)r.ReadByte(), r.ReadSingle()); break;
                case W.Push: { string t = r.ReadString(); var c = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); Alerts.Push(t, c, r.ReadSingle()); break; }
                case W.Sound: Sfx.Play(r.ReadString(), r.ReadSingle(), r.ReadSingle()); break;
                case W.Infinite: Spawner?.NetInfinite(); break;
                default: ReadStation(k, r); break;
            }
        }
        private static void ReadHost(int from, W k, BinaryReader r)
        {
            if (from <= 0) return;
            switch (k)
            {
                case W.Ready: ready.Add(from); Resend(from); break;   // 이미 있는 것(정박한 모함 · 지키는 모함의 표적)부터
                case W.Need: { Debris d = Find(r.ReadUInt16()); if (d != null && d.Alive) Send(true, w => WriteBorn(w, d, true), from); break; }
                case W.Hit:
                {
                    Debris d = Find(r.ReadUInt16());
                    float dmg = r.ReadSingle();
                    bool fp = r.ReadBoolean();
                    dmg = NetGuard.Hit(from, d, dmg);   // v192
                    if (dmg <= 0f) break;
                    killer = from;
                    d.NetHit(dmg, fp);
                    killer = 0;
                    break;
                }
                case W.Part:
                {
                    Enemy e = Find(r.ReadUInt16()) as Enemy;
                    int part = r.ReadByte();
                    float dmg = r.ReadSingle();
                    dmg = NetGuard.Hit(from, e, dmg);   // v192
                    if (dmg <= 0f) break;
                    killer = from;
                    e.NetPartHit(part, dmg);
                    killer = 0;
                    break;
                }
                case W.Effect:
                {
                    Debris d = Find(r.ReadUInt16());
                    var f = (Fx)r.ReadByte();
                    float a = r.ReadSingle(), b = r.ReadSingle(), c = r.ReadSingle();
                    if (d == null || !d.Alive || !NetGuard.Effect(from, ref a, ref b, ref c, f)) break;   // v192
                    switch (f)
                    {
                        case Fx.Slow: d.Slow(a); break;
                        case Fx.SlowFor: d.SlowFor(a, b); break;
                        case Fx.Mark: d.Mark(a, b); break;
                        case Fx.Burn: d.Burn(a, b); break;
                        case Fx.BurnAdd: d.BurnAdd(a, b, c); break;
                        case Fx.Knock: d.Knock(new Vector3(a, b, c)); break;
                        case Fx.Stun: (d as Enemy)?.Stun(a); break;
                        case Fx.Soften: d.SoftenImpact(a, b); break;
                    }
                    break;
                }
                default: HostRead(from, k, r); break;
            }
        }
        // 늦게 도착한 사람: 지금 살아 있는 것을 모두 보냄
        private static void Resend(int to) { foreach (KeyValuePair<ushort, Debris> k in byId) if (k.Value != null && k.Value.Alive) { Debris d = k.Value; Send(true, w => WriteBorn(w, d, true), to); } }

        // 군집은 무리째 움직임 → 무리도 번호로
        private static readonly Dictionary<ushort, SwarmFlock> flocks = new Dictionary<ushort, SwarmFlock>();
        public static SwarmFlock Flock(ushort id, int count)
        {
            if (!flocks.TryGetValue(id, out SwarmFlock f)) flocks[id] = f = new SwarmFlock { Count = count };
            return f;
        }
        public static void SendInfinite() { if (Host) Send(true, w => w.Write((byte)W.Infinite)); }
    }
}
