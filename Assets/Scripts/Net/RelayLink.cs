#if PN_RELAY
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
#endif

namespace ProjectN
{
    // ── v171 Unity Relay로 잇는 INetLink ──
    //  방장: 이름 없는 로그인 → 중계 서버에 자리(allocation) → 붙기 → 방 코드 · 손님: 로그인 → 코드로 자리 찾기 → 방장에게 연결
    //  모두 중계 서버를 거치므로 공유기 설정이 필요 없음 · 오가는 것은 암호화(DTLS)
    //  확실히 가는 길(sure) = 순서대로 꼭 도착 (명단 · 출격 · 신호) · 빠른 길(fast) = 늦은 것은 버림 (몸의 상태)
#if PN_RELAY
    public sealed class RelayLink : INetLink
    {
        public static bool Available => true;
        public const string Missing = "";
        public string Code { get; private set; } = "";
        public string Error { get; private set; }
        public bool Ready { get; private set; }

        private const string Secure = "dtls";
        private readonly bool host;
        private bool closed;
        private NetworkDriver driver;
        private NetworkPipeline sure, fast;
        private readonly Dictionary<int, NetworkConnection> peers = new Dictionary<int, NetworkConnection>();
        private readonly Dictionary<int, Queue<byte[]>> waiting = new Dictionary<int, Queue<byte[]>>();   // 확실히 보낼 것 (길이 막히면 다음 프레임에 이어서)
        private readonly Queue<KeyValuePair<int, byte[]>> inbox = new Queue<KeyValuePair<int, byte[]>>();
        private readonly List<int> ids = new List<int>();

        private RelayLink(bool h) { host = h; }
        public static RelayLink Host(int guests) { var l = new RelayLink(true); l.Open(guests, null); return l; }
        public static RelayLink Join(string code) { var l = new RelayLink(false) { Code = code }; l.Open(0, code); return l; }

        private async void Open(int guests, string code)
        {
            try
            {
                await SignIn();
                if (closed) return;
                if (host)
                {
                    Allocation a = await RelayService.Instance.CreateAllocationAsync(guests);
                    if (closed) return;
                    Bind(a.ToRelayServerData(Secure));
                    if (driver.Listen() != 0) throw new InvalidOperationException("Listen");
                    string c = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
                    if (closed || Error != null) return;
                    Code = c;
                    Ready = true;
                }
                else
                {
                    JoinAllocation a = await RelayService.Instance.JoinAllocationAsync(code);
                    if (closed) return;
                    Bind(a.ToRelayServerData(Secure));
                    NetworkConnection c = driver.Connect();
                    if (!c.IsCreated) throw new InvalidOperationException("Connect");
                    peers[0] = c;   // Ready는 방장이 받아 주면 (Pump)
                }
            }
            catch (Exception e)
            {
                if (closed) return;
                Debug.LogWarning($"[Relay] {(host ? "방 만들기" : "참가")} 실패: {e}");
                Fail(Why(e));
            }
        }

        private static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(Profile()));
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
        // 한 PC에서 여럿을 띄워 시험해도(에디터 · 가상 플레이어 · 빌드) 서로 다른 사람이 되게: 실행한 폴더마다 다른 이름
        //  v175 같은 실행 파일을 두 번 켜도: 먼저 켠 쪽이 잡은 자리 파일은 열리지 않으므로 다음 번호가 됨
        private static FileStream seat;
        private static int Seat()
        {
            for (int i = 0; i < 8; i++)
                try { seat = new FileStream(Path.Combine(Application.persistentDataPath, "net" + i + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); return i; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { return 0; }
            return 0;
        }
        private static string Profile()
        {
            uint h = 2166136261;
            foreach (char c in Application.dataPath) h = unchecked((h ^ c) * 16777619);
            return "p" + h.ToString("x8") + "_" + Seat();
        }

        private void Bind(RelayServerData data)
        {
            var set = new NetworkSettings(Allocator.Temp);
            set.WithRelayParameters(ref data);
            set.WithNetworkConfigParameters(connectTimeoutMS: 1000, maxConnectAttempts: 15, disconnectTimeoutMS: 20000);   // 씬을 읽느라 몇 초 멎어도 안 끊기게
            set.WithFragmentationStageParameters(payloadCapacity: 32 * 1024);   // 큰 묶음은 나눠 보냄
            set.WithReliableStageParameters(windowSize: 64);
            driver = NetworkDriver.Create(set);
            sure = driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
            fast = driver.CreatePipeline(typeof(UnreliableSequencedPipelineStage));
            if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new InvalidOperationException("Bind");
        }

        public void Pump()
        {
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();
            if (driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid) { Fail(host ? "중계 서버와 끊김 · 방을 다시 만들어 주세요" : "방이 이미 닫힘"); return; }
            if (host)
            {
                NetworkConnection c;
                while ((c = driver.Accept()).IsCreated)
                {
                    int id = 1;
                    while (peers.ContainsKey(id)) id++;
                    peers[id] = c;
                }
            }
            ids.Clear();
            ids.AddRange(peers.Keys);
            foreach (int id in ids)
            {
                NetworkConnection c = peers[id];
                NetworkEvent.Type t;
                while ((t = driver.PopEventForConnection(c, out DataStreamReader r)) != NetworkEvent.Type.Empty)
                {
                    if (t == NetworkEvent.Type.Connect) Ready = true;
                    else if (t == NetworkEvent.Type.Data)
                    {
                        var got = new NativeArray<byte>(r.Length, Allocator.Temp);
                        r.ReadBytes(got);
                        inbox.Enqueue(new KeyValuePair<int, byte[]>(id, got.ToArray()));
                    }
                    else if (t == NetworkEvent.Type.Disconnect)
                    {
                        peers.Remove(id);
                        waiting.Remove(id);
                        if (!host && !Ready) { Fail("방장에게 닿지 못함 · 코드를 다시 확인하세요"); return; }
                        inbox.Enqueue(new KeyValuePair<int, byte[]>(id, null));
                        break;
                    }
                }
                Flush(id);
            }
        }

        public void Send(int peer, byte[] data, bool reliable)
        {
            if (!driver.IsCreated || !peers.TryGetValue(peer, out NetworkConnection c)) return;
            if (!reliable) { if (driver.GetConnectionState(c) == NetworkConnection.State.Connected) Write(fast, c, data); return; }
            if (!waiting.TryGetValue(peer, out Queue<byte[]> q)) waiting[peer] = q = new Queue<byte[]>();
            q.Enqueue(data);
            Flush(peer);
        }
        private void Flush(int peer)
        {
            if (!waiting.TryGetValue(peer, out Queue<byte[]> q) || q.Count == 0 || !peers.TryGetValue(peer, out NetworkConnection c)) return;
            if (driver.GetConnectionState(c) != NetworkConnection.State.Connected) return;
            while (q.Count > 0 && Write(sure, c, q.Peek())) q.Dequeue();   // 길이 꽉 차면 남겨 두고 다음 프레임에
        }
        private bool Write(NetworkPipeline p, NetworkConnection c, byte[] data)
        {
            if (driver.BeginSend(p, c, out DataStreamWriter w, data.Length) != 0) return false;
            var b = new NativeArray<byte>(data, Allocator.Temp);
            if (!w.WriteBytes(b)) { driver.AbortSend(w); return false; }
            return driver.EndSend(w) >= 0;
        }

        public bool Poll(out int peer, out byte[] data)
        {
            peer = 0;
            data = null;
            if (inbox.Count == 0) return false;
            KeyValuePair<int, byte[]> m = inbox.Dequeue();
            peer = m.Key;
            data = m.Value;
            return true;
        }

        private void Fail(string why)
        {
            if (Error == null) Error = why;
            Ready = false;
            Shut();
        }
        public void Close() { closed = true; Ready = false; Shut(); }
        private void Shut()
        {
            if (!driver.IsCreated) return;
            driver.ScheduleUpdate().Complete();   // 마지막으로 보낸 것(방 닫음)까지 내보냄
            foreach (NetworkConnection c in peers.Values) driver.Disconnect(c);
            driver.ScheduleUpdate().Complete();
            driver.Dispose();
            driver = default;
            peers.Clear();
            waiting.Clear();
        }

        // 실패한 까닭을 사람 말로 (자세한 것은 콘솔에)
        private static string Why(Exception e)
        {
            const string Net = "인터넷 연결을 확인하세요", Link = "온라인 서비스를 쓸 수 없음 · Unity의 Project Settings → Services 에서 프로젝트를 연결해 주세요";
            if (e is RelayServiceException r)
                switch (r.Reason)
                {
                    case RelayExceptionReason.JoinCodeNotFound:
                    case RelayExceptionReason.AllocationNotFound:
                    case RelayExceptionReason.EntityNotFound: return "그 코드의 방이 없음 · 코드가 틀렸거나 방이 닫힘";
                    case RelayExceptionReason.InvalidRequest:
                    case RelayExceptionReason.InvalidArgument: return "방 코드가 맞지 않음";
                    case RelayExceptionReason.InactiveProject:
                    case RelayExceptionReason.Unauthorized:
                    case RelayExceptionReason.Forbidden:
                    case RelayExceptionReason.PaymentRequired: return Link;
                    case RelayExceptionReason.RateLimited: return "너무 자주 시도함 · 잠시 뒤 다시";
                    case RelayExceptionReason.NoSuitableRelay:
                    case RelayExceptionReason.ServiceUnavailable:
                    case RelayExceptionReason.InternalServerError: return "중계 서버가 응답하지 않음 · 잠시 뒤 다시";
                    default: return $"{Net} ({r.Reason})";
                }
            if (e is ServicesInitializationException) return Link;
            if (e is RequestFailedException q) return q.ErrorCode == CommonErrorCodes.Forbidden || q.ErrorCode == CommonErrorCodes.NotFound || q.ErrorCode == CommonErrorCodes.ProjectPolicyAccessDenied ? Link : $"{Net} ({q.ErrorCode})";
            return $"연결하지 못함 · {e.GetType().Name}";
        }
    }
#else
    // 통신 패키지가 없을 때: 방은 가상 동료와만
    public sealed class RelayLink : INetLink
    {
        public static bool Available => false;
        public const string Missing = "통신 패키지가 없음 · Package Manager에서 Multiplayer Services를 설치하면 열림";
        public string Code => "";
        public string Error => Missing;
        public bool Ready => false;
        public static RelayLink Host(int guests) => new RelayLink();
        public static RelayLink Join(string code) => new RelayLink();
        public void Pump() { }
        public void Send(int peer, byte[] data, bool reliable) { }
        public bool Poll(out int peer, out byte[] data) { peer = 0; data = null; return false; }
        public void Close() { }
    }
#endif
}
