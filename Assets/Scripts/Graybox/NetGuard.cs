using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v192 방장이 손님의 말을 그대로 믿지 않음 (사용자 12-26: 데이터 조작에 취약하지 않게) ──
    //  적 · 정거장 · He-3 · 결과는 방장만 계산하므로, 손님이 줄 수 있는 것은 '맞혔다 · 고쳤다 · 해 달라'뿐 → 그 값을 사람이 낼 수 있는 가장 큰 값 안에서만 받음
    //  양동이 방식: 사람마다 통이 있고 초마다 차오름 · 통보다 많이 쏟으면 넘친 몫은 버림 (잠깐 몰아치는 것은 괜찮고, 계속은 안 됨)
    //  한도는 지금 가장 센 장비의 두 배쯤 (대형 레일건 720 · 미사일 일제 사격 1,500) → 정상 플레이는 닿지 않음. 더 센 무기를 넣으면 여기도 볼 것
    //  방장 자신은 막을 수 없음 (방장 컴퓨터가 세계를 계산) → 손님 쪽은 가져갈 He-3에 상한을 둠 (GameFlow.Deposit)
    public static class NetGuard
    {
        private class Pail
        {
            public float Level = 1f, At;
            public float Take(float want, float size, float perSec, float now)
            {
                Level = Mathf.Min(1f, Level + (now - At) * perSec / size);
                At = now;
                float got = Mathf.Min(want, Level * size);
                Level -= got / size;
                return got;
            }
        }
        private class Mate { public readonly Pail All = new Pail(), Mend = new Pail(), Ask = new Pail(); public readonly Dictionary<ushort, Pail> On = new Dictionary<ushort, Pail>(); public Vector3 Pos; public float SeenAt = -99f, LootAt = -99f, ToldAt = -99f, OddAt = -99f; public int Odd; }
        private static readonly Dictionary<int, Mate> mates = new Dictionary<int, Mate>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() { mates.Clear(); }
        private static Mate Of(int id) { if (!mates.TryGetValue(id, out Mate m)) mates[id] = m = new Mate(); return m; }

        public const float AllSize = 15000f, AllRate = 6000f, OneSize = 5000f, OneRate = 2000f, MendSize = 1500f, MendRate = 500f, AskSize = 60f, AskRate = 25f;
        public static bool Fine(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        // 맞힌 피해 → 받아들일 피해 (0 = 버림). 한 방에 부서지는 것(폭탄 · 로켓)은 남은 체력만큼만 셈
        public static float Hit(int from, Debris d, float dmg)
        {
            if (!Fine(dmg) || dmg <= 0f || d == null) return 0f;
            float now = Time.unscaledTime, want = Mathf.Min(dmg, d.MaxHp * 1.5f + 50f);
            Mate m = Of(from);
            if (!m.On.TryGetValue(d.NetId, out Pail p)) { if (m.On.Count > 400) m.On.Clear(); m.On[d.NetId] = p = new Pail { At = now }; }
            float got = p.Take(want, OneSize, OneRate, now);
            got = m.All.Take(got, AllSize, AllRate, now);
            if (got < want * 0.5f) Note(from, m, now);
            return got;
        }
        public static float Mend(int from, float v) => !Fine(v) || v <= 0f ? 0f : Of(from).Mend.Take(v, MendSize, MendRate, Time.unscaledTime);
        // 부탁을 너무 자주 하면 버림
        public static bool Ask(int from) => Of(from).Ask.Take(1f, AskSize, AskRate, Time.unscaledTime) >= 1f;

        // 둔화 · 표식 · 화상 · 넉백: 값을 게임에 있는 범위 안으로
        public static bool Effect(int from, ref float a, ref float b, ref float c, NetWorld.Fx f)
        {
            if (!Fine(a) || !Fine(b) || !Fine(c)) return false;
            switch (f)
            {
                case NetWorld.Fx.Slow: a = Mathf.Clamp(a, 0f, 0.9f); break;
                case NetWorld.Fx.SlowFor: a = Mathf.Clamp(a, 0f, 0.9f); b = Mathf.Clamp(b, 0f, 8f); break;
                case NetWorld.Fx.Mark: a = Mathf.Clamp(a, 0f, 1f); b = Mathf.Clamp(b, 0f, 20f); break;
                case NetWorld.Fx.Burn: a = Mathf.Clamp(a, 0f, 120f); b = Mathf.Clamp(b, 0f, 10f); break;
                case NetWorld.Fx.BurnAdd: a = Mathf.Clamp(a, 0f, 60f); b = Mathf.Clamp(b, 0f, 160f); c = Mathf.Clamp(c, 0f, 10f); break;
                case NetWorld.Fx.Knock: { Vector3 v = Vector3.ClampMagnitude(new Vector3(a, b, c), 60f); a = v.x; b = v.y; c = v.z; break; }
                case NetWorld.Fx.Stun: a = Mathf.Clamp(a, 0f, 8f); break;
                case NetWorld.Fx.Soften: a = Mathf.Clamp(a, 0f, 0.9f); b = Mathf.Clamp(b, 0f, 20f); break;
            }
            return true;
        }

        // 난파선 화물: 정말 곁에 있고 · 앞 화물을 뗀 뒤 그만한 시간이 지났나 (자리는 손님이 보내는 몸에서)
        public static void Seen(int id, Vector3 pos) { Mate m = Of(id); m.Pos = pos; m.SeenAt = Time.unscaledTime; }
        public static bool Loot(int from, Vector3 crate)
        {
            Mate m = Of(from);
            float now = Time.unscaledTime;
            bool near = now - m.SeenAt < 5f && (m.Pos - crate).sqrMagnitude < 18f * 18f, slow = now - m.LootAt > Tuning.WreckCut * 0.45f;
            if (!near || !slow) { Note(from, m, now); return false; }
            m.LootAt = now;
            return true;
        }

        // 되풀이되면 방장에게 한 줄 (저절로 내보내지는 않음 — 통신이 나빠 몰려온 것일 수도 있음)
        private static void Note(int from, Mate m, float now)
        {
            if (now - m.OddAt > 20f) m.Odd = 0;
            m.OddAt = now;
            if (++m.Odd < 12 || now - m.ToldAt < 60f) return;
            m.ToldAt = now;
            NetPlayer p = NetSession.Now?.Players.Find(q => q.Id == from);
            using (NetWorld.Hush()) Alerts.Push($"{(p != null ? p.Name : "동료")} · 있을 수 없는 값을 보내 무시함", new Color(1f, 0.45f, 0.4f), 6f);
        }
    }
}
