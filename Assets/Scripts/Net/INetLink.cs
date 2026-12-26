namespace ProjectN
{
    // v169 통신 방식이 지켜야 할 것 — 게임은 이 모양만 앎 (Unity Relay = RelayLink · 나중에 스팀을 쓰면 이 모양으로 하나 더 만들면 됨)
    //  v171 게임 코드와 떨어진 조각(ProjectN.Wire)으로 옮김: 통신 패키지가 없거나 바뀌어도 게임 쪽은 그대로 컴파일됨
    public interface INetLink
    {
        string Code { get; }                                   // 방 코드 (참가할 때 넣는 것 · 아직 모르면 "")
        string Error { get; }                                  // 안 되는 까닭 (null = 괜찮음)
        bool Ready { get; }                                    // 방장 = 코드가 나와 손님을 받을 수 있음 · 손님 = 방장과 이어짐
        void Pump();                                           // 매 프레임 한 번 (보내고 받기)
        void Send(int peer, byte[] data, bool reliable);       // peer = 상대 번호 (방장 쪽: 손님 1, 2, 3… · 손님 쪽: 0 = 방장)
        bool Poll(out int peer, out byte[] data);              // 받은 것 하나 (data == null = 그 상대와 끊김)
        void Close();
    }
}
