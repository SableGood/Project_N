using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectN
{
    // ── v169 멀티플레이 바탕 (구조 문서: 프로젝트 문서 multiplayer-structure.md) ──
    //  방장 권한 협동 2~5명 (v200): 세계(적 · 데브리 · 정거장 · He-3 · 보스)는 방장 컴퓨터만 계산하고, 손님은 받은 것을 그리며 하고 싶은 일을 부탁함
    //  v171 통신 = Unity Relay (Scripts/Net/RelayLink.cs · INetLink) · 방 · 준비 · 출격 · 몸 · 신호가 실제로 오감 · 싱글은 이 코드가 없는 것과 똑같이 움직임
    //   아직 세계(적 · 정거장)는 컴퓨터마다 따로 → WorldSync를 켤 때까지 손님도 자기 세계를 스스로 계산함
    public enum NetRole { Solo, Host, Guest }

    public static class Net
    {
        public const int MaxPlayers = 5;   // v200 8 → 5 (사용자 12-26) · 색과 적의 양 표는 8명까지 있음
        public static NetRole Role { get; internal set; } = NetRole.Solo;
        public static bool Online => Role != NetRole.Solo;
        public static bool WorldSync { get; internal set; }      // v182 세계를 방장이 보내 줌 (방장이 대기실에서 고름 · 끄면 예전처럼 저마다 따로)
        public static bool Shared => Online && WorldSync;        // 한 세계를 함께 씀 → 혼자 멈추거나 느려질 수 없음 (따로인 동안은 싱글처럼 멈춰도 됨)
        public static bool Authority => Role != NetRole.Guest || !WorldSync;   // 세계를 계산하는 쪽 (싱글 · 방장)
        // v200 사람마다 하나 (들어온 순서의 빈 자리 · 사용자 12-26: 스타크래프트의 번호 색 그대로) — 빨강(방장) · 파랑 · 청록 · 보라 · 주황 · 갈색 · 흰색 · 노랑. 지금은 앞 다섯만 씀
        //  우주복 · 명단 · 신호 · 생명선 · 체력 막대에 이 색 그대로. 글자는 파랑·보라가 어두워 안 읽히므로 상아색 + 옆에 색 조각
        public static readonly Color[] Colors = { Hex(0xF40404), Hex(0x0C48CC), Hex(0x2CB494), Hex(0x88409C), Hex(0xF88C14), Hex(0x703014), Hex(0xCCE0D0), Hex(0xFCFC38) };
        private static Color Hex(int c) => new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Role = NetRole.Solo; WorldSync = false; }

        // 정거장을 바꾸는 일 (짓기 · 강화 · 갈래 · 해체): 손님이면 방장에게 부탁하고 true · 싱글·방장이면 false → 그 자리에서 함
        public static bool Ask(NetCmd cmd, ModuleSlot slot, string arg = null)
        {
            if (Authority) return false;
            NetSession.Now?.SendCmd(cmd, slot != null ? slot.Key : (short)0, arg);
            return true;
        }
    }

    public enum NetCmd : byte { Build, Upgrade, Branch, Dismantle, Repair, Hit, Cancel, Power, Boost, Feed, Spend, Aux, Support, Hangar, Over, Loot }
    public enum NetMsg : byte { Hello, Roster, State, Stage, Launch, Avatar, Ping, Cmd, Bye, World }
    public enum NetBye : byte { Closed, Full, Version, Away }   // 헤어지는 까닭: 방을 닫음 · 자리 없음 · 버전이 다름 · 작전 중

    public class NetPlayer
    {
        public int Id;                  // 0 = 방장
        public string Name = "";
        public byte Suit, Paint;        // v199 도장
        public byte Seat;               // v199 색 자리 (방장이 비어 있는 가장 앞 번호를 줌)
        public bool Ready, Host, Me, Test;
        public bool Away;               // v171 작전에 나가 있음 (대기실로 돌아오면 풀림)
        public Color Color => Net.Colors[Seat % Net.Colors.Length];
    }

    // v174 동료가 들어오고 나간 일 하나 (작전 중 = 알림 + 레이더 밑 명단에 잠깐 · 대기실 = 명단 위 한 줄)
    public class NetNote { public string Text; public Color Color; public float At; public bool Bad; public float Age => Time.unscaledTime - At; }

    // 방 하나 (대기실 → 작전): 명단 · 준비 · 작전 지역 · 출격 · 겉모습 상태 · 신호
    public class NetSession
    {
        public static NetSession Now { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Now = null; Parting = ""; Pings.All.Clear(); Notes.Clear(); }
        public static string Parting = "";   // v171 앞 방에서 나오게 된 까닭 (멀티플레이 첫 화면에 보임)

        // v174 (사용자 12-26: 한쪽이 빠져도 알림이 없음) 명단이 바뀐 것을 앞 명단과 견줘 한곳에서 알림 → 방장·손님이 똑같이 봄
        public static readonly List<NetNote> Notes = new List<NetNote>();
        public const float NoteLife = 6f;
        private struct Seen { public string Name; public bool Away; public Color Color; }
        private readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
        private readonly HashSet<int> lost = new HashSet<int>();   // 인사 없이 끊긴 사람 (방장만 앎)
        private bool looked;

        public readonly List<NetPlayer> Players = new List<NetPlayer>();
        public string Stage = "triton";
        public int Level { get; private set; }               // v193 위협 단계 (방장이 고름)
        public readonly bool Host;
        public bool Joined => Host || Me != null;            // 손님: 방장이 받아 줌
        public bool Playing { get; private set; }            // 이 컴퓨터가 작전 중
        public int CrewSize { get; private set; } = 1;       // v206 함께 떠난 사람 수 (방장이 셈 → 모두 같은 크기의 정거장)
        public bool Together = true;                         // v182 방장: 한 세계를 함께 (끄면 적과 정거장이 저마다 따로)
        public string Go;                                    // 떠날 작전 (NetPump가 화면이 한가할 때 출격시킴)
        public bool Closed { get; private set; }
        public event Action<string> Launched;
        public event Action<int, AvatarState> AvatarIn;
        private INetLink link;
        private int meId;
        private bool hello;
        public NetPlayer Me => Players.Find(p => p.Id == meId);
        public string Code => link != null ? link.Code : "";
        public string LinkError => link != null ? link.Error : null;
        public bool LinkReady => link != null && link.Ready;
        public bool Linked => link != null && link.Error == null;
        public bool HasMates => Players.Exists(p => !p.Me && !p.Test);   // 진짜 사람이 있음 (가상 동료 말고)

        private byte FreeSeat() { byte s = 0; while (Players.Exists(p => p.Seat == s)) s++; return s; }

        public NetSession(bool host, INetLink l, string name, byte suit, byte paint = 0)
        {
            Host = host;
            link = l;
            if (host) Players.Add(new NetPlayer { Id = 0, Name = name, Suit = suit, Paint = paint, Host = true, Me = true, Ready = true });
            else { meId = -1; myName = name; mySuit = suit; myPaint = paint; }   // 인사는 이어진 뒤에 (Tick)
        }
        private readonly string myName;
        private readonly byte mySuit, myPaint;

        public static NetSession Open(bool host, INetLink l, string name, byte suit, byte paint = 0)
        {
            Now?.Close();
            Parting = "";
            Notes.Clear();
            Now = new NetSession(host, l, name, suit, paint);
            NetPump.Ensure();
            return Now;
        }
        // 방장: 코드를 다시 받음 (인터넷이 끊겼다 돌아옴)
        public void Relink(INetLink l) { link?.Close(); link = l; }

        public void Close()
        {
            if (Closed) return;
            if (link != null) { Broadcast(true, w => { w.Write((byte)NetMsg.Bye); w.Write((byte)NetBye.Closed); w.Write(BuildInfo.Version); }); link.Close(); }
            Closed = true;
            Net.Role = NetRole.Solo;
            if (Net.WorldSync) { Net.WorldSync = false; NetWorld.Reset(); }
            if (Now == this) Now = null;
        }
        private void End(string why)
        {
            Parting = why;
            if (GameFlow.Screen == FlowScreen.Playing) { Say(why + (HasMates && !Net.Shared ? " · 혼자 이어 감" : ""), Net.Colors[0], true); NetWorld.Cut(why); }
            Close();
        }
        private static void Say(string t, Color c, bool bad)
        {
            Notes.Insert(0, new NetNote { Text = t, Color = c, At = Time.unscaledTime, Bad = bad });
            if (Notes.Count > 3) Notes.RemoveAt(3);
            Sfx.Play(bad ? "ui.deny" : "ui.view", 1f, bad ? 1f : 0.9f);
            if (GameFlow.Screen == FlowScreen.Playing) Alerts.Push(t, bad ? new Color(1f, 0.45f, 0.4f) : new Color(0.7f, 0.9f, 1f), NoteLife);
        }
        // 앞 명단과 견줌: 들어옴 · 나감 · 끊김 · 작전에서 먼저 돌아감
        private void Watch()
        {
            if (!Joined) return;
            if (looked)
            {
                foreach (KeyValuePair<int, Seen> k in seen)
                {
                    NetPlayer p = Players.Find(q => q.Id == k.Key && q.Name == k.Value.Name);
                    if (p == null) Say($"{k.Value.Name} · {(lost.Contains(k.Key) ? "연결이 끊김" : "방에서 나감")}", k.Value.Color, true);
                    else if (k.Value.Away && !p.Away && Playing) Say($"{p.Name} · 모함으로 돌아감", p.Color, false);
                }
                foreach (NetPlayer p in Players)
                    if (!p.Me && !p.Test && !(seen.TryGetValue(p.Id, out Seen was) && was.Name == p.Name)) Say($"{p.Name} · 들어옴", p.Color, false);
            }
            looked = true;
            lost.Clear();
            seen.Clear();
            foreach (NetPlayer p in Players) if (!p.Me && !p.Test) seen[p.Id] = new Seen { Name = p.Name, Away = p.Away, Color = p.Color };
        }

        // ── 보내기 ──
        private static byte[] Pack(Action<BinaryWriter> f) { using (var m = new MemoryStream()) { using (var w = new BinaryWriter(m)) f(w); return m.ToArray(); } }
        private void Send(int peer, bool reliable, Action<BinaryWriter> f) => link?.Send(peer, Pack(f), reliable);
        private void Broadcast(bool reliable, Action<BinaryWriter> f, int except = -1)
        {
            if (link == null) return;
            byte[] b = Pack(f);
            if (!Host) { link.Send(0, b, reliable); return; }
            foreach (NetPlayer p in Players) if (!p.Me && !p.Test && p.Id != except) link.Send(p.Id, b, reliable);
        }
        private void SendRoster() => Broadcast(true, w =>
        {
            w.Write((byte)NetMsg.Roster);
            w.Write(Stage); w.Write((byte)Level); w.Write(Together);
            w.Write((byte)Players.Count);
            foreach (NetPlayer p in Players) { w.Write((byte)p.Id); w.Write(p.Name); w.Write(p.Suit); w.Write(p.Paint); w.Write(p.Seat); w.Write(StateOf(p)); }
        });

        private static byte StateOf(NetPlayer p) => (byte)(p.Away ? 2 : p.Ready ? 1 : 0);   // 0 대기 · 1 준비 · 2 작전 중
        private static void SetState(NetPlayer p, byte s) { p.Away = s == 2; p.Ready = s == 1 || p.Host && s == 0; }
        private void SendState() { NetPlayer me = Me; if (Host) SendRoster(); else if (me != null) Send(0, true, w => { w.Write((byte)NetMsg.State); w.Write(StateOf(me)); }); }
        public void SetReady(bool on)
        {
            NetPlayer me = Me;
            if (me == null || me.Host) return;
            me.Ready = on;
            SendState();
        }
        public void SetStage(string id) { if (!Host || Stage == id) return; Stage = id; Level = ThreatLevel.Want(id); foreach (NetPlayer p in Players) if (!p.Host && !p.Test) p.Ready = false; SendRoster(); }
        public void SetLevel(int v) { v = Mathf.Clamp(v, 0, ThreatLevel.Open(Stage)); if (!Host || Level == v) return; Level = v; ThreatLevel.Pick(Stage, v); foreach (NetPlayer p in Players) if (!p.Host && !p.Test) p.Ready = false; SendRoster(); }
        public void SetTogether(bool on) { if (!Host || Together == on) return; Together = on; SendRoster(); }   // v182
        // 작전에서 대기실로 돌아옴 (GameFlow.ReturnToShip — 새 화면이 시간을 멈추기 전에)
        public void Returned()
        {
            Playing = false;
            Net.Role = NetRole.Solo;
            Net.WorldSync = false;
            NetWorld.Reset();
            NetPlayer me = Me;
            if (me == null) return;
            me.Away = false;
            me.Ready = me.Host;
            SendState();
        }
        // 출격할 수 없는 까닭 (null = 됨)
        public string LaunchBlock => !Host ? "방장이 출격함" : Players.Count < 2 ? "동료를 기다리는 중" : Players.Exists(p => p.Away) ? "동료가 아직 작전에서 돌아오지 않음" : Players.Exists(p => !p.Ready) ? "준비를 기다리는 중" : null;
        public void Launch()
        {
            if (LaunchBlock != null) return;
            CrewSize = 0;
            foreach (NetPlayer p in Players) if (!p.Test) CrewSize++;
            CrewSize = Mathf.Clamp(CrewSize, 1, Net.MaxPlayers);
            Broadcast(true, w => { w.Write((byte)NetMsg.Launch); w.Write(Stage); w.Write((byte)Level); w.Write((byte)CrewSize); w.Write(Together); });
            foreach (NetPlayer p in Players) if (!p.Test) { p.Away = true; p.Ready = false; }   // 돌아오면 다시 준비
            SendRoster();
            Depart(HasMates ? NetRole.Host : NetRole.Solo, Together);   // 가상 동료뿐이면 싱글처럼 (멈춤 · 감속이 됨)
        }
        private void Depart(NetRole r, bool together)
        {
            Net.Role = r;
            Net.WorldSync = together && r != NetRole.Solo;
            NetWorld.Reset();
            NetGuard.Reset();
            Playing = true;
            Go = Stage;
            Launched?.Invoke(Stage);
        }
        public void SendAvatar(AvatarState s) => Broadcast(false, w => { w.Write((byte)NetMsg.Avatar); w.Write((byte)Mathf.Max(0, meId)); s.Write(w); });
        public void SendPing(Pings.Mark m) => Broadcast(true, w => { w.Write((byte)NetMsg.Ping); w.Write((byte)Mathf.Max(0, meId)); w.Write((byte)m.Kind); w.Write(m.Pos.x); w.Write(m.Pos.y); w.Write(m.Pos.z); });
        // v182 세계 묶음: 방장 → 모두(또는 한 사람) · 손님 → 방장
        public void SendWorld(Action<BinaryWriter> f, bool reliable, int to = -1)
        {
            if (to >= 0 && Host) Send(to, reliable, w => { w.Write((byte)NetMsg.World); f(w); });
            else Broadcast(reliable, w => { w.Write((byte)NetMsg.World); f(w); });
        }
        public void SendCmd(NetCmd c, short slot, string arg) => Send(0, true, w => { w.Write((byte)NetMsg.Cmd); w.Write((byte)c); w.Write(slot); w.Write(arg ?? ""); });

        // ── 받기 (매 프레임) ──
        public void Tick()
        {
            if (link == null || Closed) return;
            Receive();
            if (!Closed) Watch();
        }
        private void Receive()
        {
            link.Pump();
            if (!Host && !hello && link.Ready)
            {
                hello = true;
                Send(0, true, w => { w.Write((byte)NetMsg.Hello); w.Write(myName); w.Write(mySuit); w.Write(BuildInfo.Version); w.Write(myPaint); });   // 버전까지의 차례는 바꾸지 말 것 (다른 버전도 읽고 거절해야 함)
            }
            while (link.Poll(out int peer, out byte[] data))
            {
                if (data == null) { Drop(peer, true); if (Closed) return; continue; }
                if (data.Length > 65536) continue;   // v192 터무니없이 큰 묶음
                try { using (var r = new BinaryReader(new MemoryStream(data))) Read(peer, r, data); }
                catch (EndOfStreamException) { }   // 잘린 묶음은 버림
                catch (Exception e) { Debug.LogException(e); }   // v182 묶음 하나가 잘못돼도 나머지는 계속
                if (Closed) return;
            }
            if (link.Error == null) return;
            if (!Host) { End(link.Error); return; }
            if (!HasMates) return;
            foreach (NetPlayer p in Players) lost.Add(p.Id);
            Players.RemoveAll(p => !p.Me && !p.Test);   // 방장: 중계 서버와 끊김 → 손님은 모두 나간 것
            if (GameFlow.Screen == FlowScreen.Playing) Say(link.Error, Net.Colors[0], true);
        }

        private void Drop(int peer, bool cut)
        {
            if (!Host) { End("방장과 연결이 끊김"); return; }
            NetPlayer p = Players.Find(q => q.Id == peer && !q.Me);
            if (p == null) return;
            Players.Remove(p);
            if (cut) lost.Add(peer);   // 알림은 Watch가 (인사하고 나감 · 그냥 끊김을 가림)
            SendRoster();
        }
        private void Refuse(int peer, NetBye why) => link.Send(peer, Pack(w => { w.Write((byte)NetMsg.Bye); w.Write((byte)why); w.Write(BuildInfo.Version); }), true);

        private void Read(int peer, BinaryReader r, byte[] raw)
        {
            NetPlayer from = Host ? Players.Find(p => p.Id == peer) : null;
            switch ((NetMsg)r.ReadByte())
            {
                case NetMsg.Hello:
                    if (!Host) { meId = r.ReadByte(); foreach (NetPlayer p in Players) p.Me = p.Id == meId; return; }   // 손님이 받는 Hello = 내 번호
                    if (from != null) return;
                    string name = Clean(r.ReadString()); byte suit = r.ReadByte(); string ver = r.ReadString();
                    if (ver != BuildInfo.Version) { Refuse(peer, NetBye.Version); return; }
                    if (Playing) { Refuse(peer, NetBye.Away); return; }
                    if (Players.Count >= Net.MaxPlayers || Players.Exists(p => p.Id == peer)) { Refuse(peer, NetBye.Full); return; }
                    Players.Add(new NetPlayer { Id = peer, Name = Unique(name), Suit = suit, Paint = Known(r.ReadByte()), Seat = FreeSeat() });
                    link.Send(peer, Pack(w => { w.Write((byte)NetMsg.Hello); w.Write((byte)peer); }), true);   // 네 번호
                    SendRoster();
                    break;
                case NetMsg.Roster:
                    if (Host) return;
                    Stage = r.ReadString(); Level = Mathf.Min(r.ReadByte(), ThreatLevel.Max); Together = r.ReadBoolean();
                    int n = r.ReadByte();
                    Players.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        var p = new NetPlayer { Id = r.ReadByte(), Name = Clean(r.ReadString()), Suit = r.ReadByte(), Paint = Known(r.ReadByte()), Seat = r.ReadByte() };
                        p.Host = p.Id == 0; p.Me = p.Id == meId;
                        SetState(p, r.ReadByte());
                        Players.Add(p);
                    }
                    break;
                case NetMsg.State: if (from != null) { SetState(from, r.ReadByte()); SendRoster(); } break;
                case NetMsg.Launch: if (!Host) { Stage = r.ReadString(); Level = Mathf.Min(r.ReadByte(), ThreatLevel.Max); CrewSize = Mathf.Clamp(r.ReadByte(), 1, Net.MaxPlayers); Depart(NetRole.Guest, r.ReadBoolean()); } break;
                case NetMsg.World: if (!Host || from != null) NetWorld.Read(Host ? from.Id : 0, r); break;   // v182
                case NetMsg.Cmd: if (Host && from != null) { var c = (NetCmd)r.ReadByte(); short key = r.ReadInt16(); NetWorld.Do(from.Id, c, key, r.ReadString()); } break;
                case NetMsg.Avatar:
                {
                    int id = r.ReadByte();
                    if (Host) { if (from == null || id != peer) return; foreach (NetPlayer p in Players) if (!p.Me && !p.Test && p.Id != peer) link.Send(p.Id, raw, false); }   // 다른 손님에게도
                    AvatarState body = AvatarState.Read(r);
                    if (Host) NetGuard.Seen(id, body.Pos);   // v192
                    AvatarIn?.Invoke(id, body);
                    break;
                }
                case NetMsg.Ping:
                {
                    int id = r.ReadByte();
                    if (Host) { if (from == null || id != peer) return; foreach (NetPlayer p in Players) if (!p.Me && !p.Test && p.Id != peer) link.Send(p.Id, raw, true); }
                    NetPlayer who = Players.Find(p => p.Id == id);
                    var k = (Pings.Kind)r.ReadByte();
                    if (who != null) Pings.Add(k, new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), null, who.Name, who.Color);
                    break;
                }
                case NetMsg.Bye:
                    if (Host) { Drop(peer, false); break; }
                    var why = (NetBye)r.ReadByte();
                    string hv = r.ReadString();
                    End(why == NetBye.Version ? $"게임 버전이 다름 · 방장 {hv} · 나 {BuildInfo.Version}" : why == NetBye.Full ? "자리가 없음" : why == NetBye.Away ? "그 방은 작전 중 · 끝난 뒤 다시 참가하세요" : "방장이 방을 닫음");
                    break;
            }
        }
        // v174 이름이 같으면 뒤에 번호 (처음 이름은 모두 '소유주' → 명단·이름표·신호에서 누구인지 가려지지 않았음)
        private string Unique(string n)
        {
            string b = n;
            for (int i = 2; Players.Exists(p => p.Name == n); i++) { string t = " " + i; n = (b.Length + t.Length > 12 ? b.Substring(0, 12 - t.Length) : b) + t; }
            return n;
        }
        private static byte Known(byte paint) => paint < Paints.All.Length ? paint : (byte)0;
        private static string Clean(string s) { s = (s ?? "").Trim(); return s.Length == 0 ? "이름 없음" : s.Length > 12 ? s.Substring(0, 12) : s; }

        // ── 시험용 가상 동료 (통신 없이 대기실과 작전 화면을 보기 위함) ──
        public void AddTest()
        {
            if (!Host || Players.Count >= Net.MaxPlayers) return;
            string[] nm = { "가상 동료 A", "가상 동료 B", "가상 동료 C", "가상 동료 D", "가상 동료 E", "가상 동료 F", "가상 동료 G" };
            int id = 1;
            while (Players.Exists(p => p.Id == id)) id++;
            Players.Add(new NetPlayer { Id = id, Name = nm[(id - 1) % nm.Length], Suit = (byte)(id % 4), Seat = FreeSeat(), Ready = true, Test = true });
        }
        public void RemoveTest(int id) => Players.RemoveAll(p => p.Id == id && p.Test);
    }

    // v171 방을 매 프레임 돌림 (대기실 · 작전 · 씬을 다시 읽는 동안에도 남음) + 출격 · 돌아옴
    [DefaultExecutionOrder(-200)]
    public class NetPump : MonoBehaviour
    {
        private static NetPump inst;
        private bool background;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { inst = null; }
        public static void Ensure()
        {
            if (inst != null || !Application.isPlaying) return;
            var go = new GameObject("NetPump");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<NetPump>();
        }
        void Awake() { background = Application.runInBackground; }
        void Update()
        {
            NetSession s = NetSession.Now;
            Application.runInBackground = background || s != null && s.Linked;   // 다른 창을 보는 동안에도 이어져 있게
            s?.Tick();
            s = NetSession.Now;
            NetWorld.Tick();   // v182
            bool playing = GameFlow.Screen == FlowScreen.Playing;
            if (s != null)
            {
                if (s.Go != null && !playing && !GameFlow.Busy) { string id = s.Go; s.Go = null; GameFlow.Deploy(id); }
            }
        }
        void OnDestroy() { NetSession.Now?.Close(); Application.runInBackground = background; }
    }

    // ── 신호(핑): 가운데 단추 = 그 자리를 동료에게 알림 ──
    public static class Pings
    {
        public enum Kind : byte { Here, Enemy, Repair }
        public class Mark { public Kind Kind; public Vector3 Pos; public Component On; public string Who; public Color Color; public float At; public Vector3 Now => On != null ? On is Debris d ? d.transform.position : On is StationSection s ? s.Center : On.transform.position : Pos; }
        public static readonly List<Mark> All = new List<Mark>();
        public const float Life = 6f;
        public static Mark Add(Kind k, Vector3 pos, Component on, string who, Color c)
        {
            All.RemoveAll(m => m.Who == who);   // 한 사람에 하나
            var n = new Mark { Kind = k, Pos = pos, On = on, Who = who, Color = c, At = Time.unscaledTime };
            All.Add(n);
            Sfx.Play("ui.view", 0.8f, k == Kind.Enemy ? 0.8f : 1.2f);
            return n;
        }
        public static void Tick() => All.RemoveAll(m => Time.unscaledTime - m.At > Life);
        public static string Text(Kind k) => k == Kind.Enemy ? "저것 먼저" : k == Kind.Repair ? "수리 필요" : "여기";
    }

    // ── 적이 노릴 수 있는 플레이어들 (싱글 = 나 하나 · 멀티 = 모두) ──
    public interface IPlayerTarget
    {
        Vector3 Pos { get; }
        Vector3 Velocity { get; }
        bool Exposed { get; }                         // 선외 활동 중 (맞을 수 있음)
        void TakeHit(float dmg, Vector3 from);
    }
    public static class PlayerTargets
    {
        public static readonly List<IPlayerTarget> All = new List<IPlayerTarget>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); }
        // 그 자리에서 가장 가까운 사람 (밖에 있는 사람 먼저 · 아무도 없으면 null)
        public static IPlayerTarget Near(Vector3 p)
        {
            IPlayerTarget best = null;
            float bs = float.MaxValue;
            foreach (IPlayerTarget t in All)
            {
                float s = (t.Pos - p).sqrMagnitude + (t.Exposed ? 0f : 1e8f);
                if (s < bs) { bs = s; best = t; }
            }
            return best;
        }
    }

    // ── 게임 시간은 여기서만 바꿈: 세계를 함께 쓰는 멀티에서는 혼자 멈추거나 느려질 수 없음 ──
    public static class GameClock
    {
        public static void Set(float scale) { if (Net.Shared && scale < 1f) return; if (Mathf.Abs(Time.timeScale - scale) > 1e-4f) Time.timeScale = scale; }
    }
}
