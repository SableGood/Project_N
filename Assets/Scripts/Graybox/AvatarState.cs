using System.IO;
using UnityEngine;

namespace ProjectN
{
    // v168 플레이어 한 명의 겉모습 상태 — 모델·동작(PlayerAnim · OrionAnim)은 이것만 읽음
    //  내 플레이어: TetherPlayer가 매 프레임 채움 · 다른 사람: 네트워크로 받은 것을 사이 채움(RemoteAvatar) → 같은 코드가 같은 모습을 그림
    //  규칙: 여기에 입력(키·마우스)이나 화면(카메라)에 달린 값을 넣지 않음 · 한 번뿐인 일(발사)은 횟수로 (빠진 묶음이 있어도 맞춰짐)
    public enum AvatarMode : byte { Eva, Reel, Hub, Gunner, Pilot }

    public struct AvatarState
    {
        public float Time;
        public AvatarMode Mode;
        public short Seat;             // 앉은 자리 (ModuleSlot.Key · 없으면 0) — 포탑·격납고 기체
        public Vector3 Pos, Vel;
        public Quaternion Rot;
        public Vector3 Aim;            // 겨누는 점 (Aiming일 때)
        public bool Aiming, Repairing, Reloading;
        public bool Reaching;          // v201 왼손을 Aim으로 뻗음 (F 상호작용 · 화물 떼기)
        public float Reload01;
        public sbyte Weapon;           // WeaponDefs 번호 · -1 = 빈손
        public byte Suit;
        public ushort Gear;            // v187 우주복 부품 (헬멧 · 배낭 · 장갑, 4비트씩)
        public byte Paint;             // v195 우주복 도장
        public byte Hp;                // 0~100
        public ushort Shots;           // 쏜 횟수
        public Vector3 OrionDir;       // OR-10N이 보는 쪽 (세상)
        public byte OrionLevel;        // 0 평소 · 1 가까움 · 2 위험(사격)
        public bool OrionTalk;

        public bool Seated => Mode == AvatarMode.Gunner || Mode == AvatarMode.Pilot;
        public bool Outside => Mode == AvatarMode.Eva || Mode == AvatarMode.Reel;

        // 두 상태 사이 (u 0~1) · 0~1이 아닌 것은 가까운 쪽
        public static AvatarState Lerp(in AvatarState a, in AvatarState b, float u)
        {
            AvatarState s = u < 0.5f ? a : b;
            bool jump = (a.Pos - b.Pos).sqrMagnitude > 900f || a.Mode != b.Mode;   // 순간 이동·갈아타기는 미끄러지지 않게
            if (!jump) { s.Pos = Vector3.Lerp(a.Pos, b.Pos, u); s.Rot = Quaternion.Slerp(a.Rot, b.Rot, u); }
            s.Vel = Vector3.Lerp(a.Vel, b.Vel, u);
            if (a.Aiming && b.Aiming) s.Aim = Vector3.Lerp(a.Aim, b.Aim, u);
            s.OrionDir = Vector3.Slerp(a.OrionDir, b.OrionDir, u);
            if (a.Reloading && b.Reloading && b.Reload01 >= a.Reload01) s.Reload01 = Mathf.Lerp(a.Reload01, b.Reload01, u);
            s.Time = Mathf.Lerp(a.Time, b.Time, u);
            return s;
        }

        // ── 보내는 모양: 한 번에 44바이트 (초당 20번 ≈ 0.8KB/s) — 자리 2cm · 방향 0.1도 단위 ──
        private const float PosUnit = 0.02f, VelUnit = 0.05f;
        private static short Q(float v, float unit) => (short)Mathf.Clamp(Mathf.RoundToInt(v / unit), short.MinValue, short.MaxValue);
        private static void W3(BinaryWriter w, Vector3 v, float unit) { w.Write(Q(v.x, unit)); w.Write(Q(v.y, unit)); w.Write(Q(v.z, unit)); }
        private static Vector3 R3(BinaryReader r, float unit) => new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * unit;

        public void Write(BinaryWriter w)   // 자리는 정거장(원점) 기준 ±655m
        {
            w.Write(Time);
            w.Write((byte)((int)Mode | (Aiming ? 8 : 0) | (Repairing ? 16 : 0) | (Reloading ? 32 : 0) | (OrionTalk ? 64 : 0) | (Reaching ? 128 : 0)));
            w.Write(Seat);
            W3(w, Pos, PosUnit);
            W3(w, Vel, VelUnit);
            Quaternion q = Rot.w < 0f ? new Quaternion(-Rot.x, -Rot.y, -Rot.z, -Rot.w) : Rot;
            W3(w, new Vector3(q.x, q.y, q.z), 1f / 32000f);
            Vector3 d = Aim - Pos;
            W3(w, d.sqrMagnitude > 640f * 640f ? d.normalized * 640f : d, PosUnit);
            w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(Reload01) * 255f));
            w.Write((sbyte)Weapon);
            w.Write(Suit);
            w.Write(Gear);
            w.Write(Paint);
            w.Write(Hp);
            w.Write(Shots);
            Vector3 o = OrionDir.sqrMagnitude > 1e-4f ? OrionDir.normalized : Vector3.forward;
            w.Write((sbyte)(o.x * 127f)); w.Write((sbyte)(o.y * 127f)); w.Write((sbyte)(o.z * 127f));
            w.Write(OrionLevel);
        }

        public static AvatarState Read(BinaryReader r)
        {
            var s = new AvatarState { Time = r.ReadSingle() };
            if (float.IsNaN(s.Time) || float.IsInfinity(s.Time)) s.Time = 0f;
            int f = r.ReadByte();
            s.Mode = (AvatarMode)(f & 7);
            s.Aiming = (f & 8) != 0; s.Repairing = (f & 16) != 0; s.Reloading = (f & 32) != 0; s.OrionTalk = (f & 64) != 0; s.Reaching = (f & 128) != 0;
            s.Seat = r.ReadInt16();
            s.Pos = R3(r, PosUnit);
            s.Vel = R3(r, VelUnit);
            Vector3 q = R3(r, 1f / 32000f);
            s.Rot = new Quaternion(q.x, q.y, q.z, Mathf.Sqrt(Mathf.Max(0f, 1f - q.sqrMagnitude)));
            s.Aim = s.Pos + R3(r, PosUnit);
            s.Reload01 = r.ReadByte() / 255f;
            s.Weapon = r.ReadSByte();
            s.Suit = (byte)Mathf.Min(r.ReadByte(), 3);
            s.Gear = r.ReadUInt16();
            s.Paint = r.ReadByte();
            s.Hp = r.ReadByte();
            s.Shots = r.ReadUInt16();
            s.OrionDir = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
            s.OrionLevel = r.ReadByte();
            return s;
        }
    }

    // 두 마디 팔 (어깨 → 팔꿈치 → 손) — 플레이어 팔 · OR-10N 팔이 같이 씀. 좌표 = 어깨가 붙은 부모 기준
    public static class TwoBone
    {
        // a = 어깨→팔꿈치 · b = 팔꿈치→손 (쉬는 모양) · rest = 쉬는 모양에서 팔꿈치가 튀어나온 쪽 · pole = 팔꿈치가 향할 쪽
        public static void Solve(Vector3 s, Vector3 a, Vector3 b, Vector3 rest, Vector3 target, Vector3 pole, out Quaternion upper, out Quaternion fore)
        {
            float la = a.magnitude, lb = b.magnitude;
            Vector3 d = target - s;
            float len = Mathf.Clamp(d.magnitude, Mathf.Abs(la - lb) * 1.05f + 0.001f, (la + lb) * 0.997f);
            d = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward;
            float x = (la * la - lb * lb + len * len) / (2f * len), h = Mathf.Sqrt(Mathf.Max(0f, la * la - x * x));
            Vector3 p = pole - d * Vector3.Dot(pole, d);
            p = p.sqrMagnitude > 1e-6f ? p.normalized : Vector3.up;
            Vector3 e = s + d * x + p * h, t = s + d * len;
            upper = Quaternion.LookRotation(e - s, p) * Quaternion.Inverse(Quaternion.LookRotation(a, rest));
            Quaternion f = Quaternion.LookRotation(t - e, p) * Quaternion.Inverse(Quaternion.LookRotation(b, rest));
            fore = Quaternion.Inverse(upper) * f;
        }
    }
}
