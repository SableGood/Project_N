using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v187 우주복 부품 세 칸 (사용자 12-26: 난파선 인양 + 우주복 부품) ──
    //  헬멧 = 보고 겨누는 것 · 배낭 = 움직이고 버티는 것 · 장갑 = 쏘고 고치는 것. 슈트 종류(정비형·전투형·기동형)와 따로 겹쳐 적용
    //  규칙: 부품마다 좋은 점과 나쁜 점이 함께 → '더 좋은 것'이 아니라 '다르게 하는 것'. 표준 부품 = 아무 효과 없음
    //  얻는 법: 작은 작전을 처음 끝내면 하나씩 (From = 그 작전) → 따로 저장하지 않고 별 기록(NodeStars)에서 읽음 · 고른 것만 저장
    //  수치는 Resources/Data/csv_suit_parts.csv가 덮어씀 · 설명 글은 수치에서 저절로 만듦 (수치를 바꾸면 글도 바뀜)
    public enum PartSlot { Helmet, Pack, Gloves }

    public class SuitPart
    {
        public string Code, Name, From;
        public PartSlot Slot;
        // 곱하기 (1 = 그대로)
        public float Move = 1f, Hp = 1f, Taken = 1f, Regen = 1f, Reload = 1f, Damage = 1f, Weak = 1f, Repair = 1f, Hip = 1f, Aim = 1f, Kick = 1f, Range = 1f, Radar = 1f, Lock = 1f, Work = 1f, Loot = 1f, Turret = 1f;
        // 더하기
        public float Line, Shield, LockCut;
        public string FromPlace { get { StageDef d = System.Array.Find(StageNodes.All, s => s.Id == From); return d != null ? d.Place : From; } }
    }

    public static class SuitParts
    {
        public static readonly string[] SlotName = { "헬멧", "배낭", "장갑" };
        public static readonly string[] SlotRole = { "보고 겨누는 것", "움직이고 버티는 것", "쏘고 고치는 것" };
        public const int PerSlot = 6;   // 표준 + 다섯

        public static readonly SuitPart[] All =
        {
            // 헬멧
            new SuitPart { Code = "H1", Slot = PartSlot.Helmet, From = "nep1", Name = "탐사 헬멧", Radar = 1.6f, Lock = 0.75f },
            new SuitPart { Code = "H2", Slot = PartSlot.Helmet, From = "jup1", Name = "저격 바이저", Aim = 0.6f, Range = 1.25f, Hip = 1.35f },
            new SuitPart { Code = "H3", Slot = PartSlot.Helmet, From = "sat3", Name = "분석 바이저", Weak = 1.25f, Radar = 0.7f },
            new SuitPart { Code = "H4", Slot = PartSlot.Helmet, From = "ura2", Name = "야전 헬멧", Hp = 1.25f, Lock = 0.7f },
            new SuitPart { Code = "H5", Slot = PartSlot.Helmet, From = "plu1", Name = "지휘 헬멧", Turret = 1.1f, Damage = 0.85f },
            // 배낭
            new SuitPart { Code = "P1", Slot = PartSlot.Pack, From = "nep3", Name = "인양 배낭", Work = 0.6f, Loot = 1.25f, Move = 0.9f },
            new SuitPart { Code = "P2", Slot = PartSlot.Pack, From = "jup2", Name = "축전 배낭", Shield = 35f, Regen = 0.5f },
            new SuitPart { Code = "P3", Slot = PartSlot.Pack, From = "sat1", Name = "장거리 감개", Line = 30f, Move = 0.92f },
            new SuitPart { Code = "P4", Slot = PartSlot.Pack, From = "ura3", Name = "고출력 배낭", Move = 1.3f, Hp = 0.75f },
            new SuitPart { Code = "P5", Slot = PartSlot.Pack, From = "plu2", Name = "장갑 배낭", Taken = 0.7f, Move = 0.82f },
            // 장갑
            new SuitPart { Code = "G1", Slot = PartSlot.Gloves, From = "nep2", Name = "정비 장갑", Repair = 1.35f, Damage = 0.9f },
            new SuitPart { Code = "G2", Slot = PartSlot.Gloves, From = "jup3", Name = "속사 장갑", Reload = 0.75f, Hip = 1.2f, Aim = 1.2f },
            new SuitPart { Code = "G3", Slot = PartSlot.Gloves, From = "sat2", Name = "완충 장갑", Hip = 0.7f, Aim = 0.7f, Kick = 0.6f, Reload = 1.15f },
            new SuitPart { Code = "G4", Slot = PartSlot.Gloves, From = "ura1", Name = "고전압 장갑", Damage = 1.12f, Repair = 0.7f },
            new SuitPart { Code = "G5", Slot = PartSlot.Gloves, From = "plu3", Name = "생존 장갑", Regen = 2f, LockCut = 3f, Reload = 1.2f },
        };

        public static SuitPart Of(string code) => System.Array.Find(All, p => p.Code == code);
        public static SuitPart FromNode(string node) => System.Array.Find(All, p => p.From == node);
        // 칸의 i번째 (0 = 표준 → null)
        public static SuitPart At(PartSlot s, int i) => i <= 0 ? null : Of("HPG"[(int)s].ToString() + i);
        public static bool Has(SuitPart p) => p == null || NodeStars.OpenAll || NodeStars.Done(p.From);

        // ── 고른 부품 (저장소마다) ──
        private const string Key = "pn.part.";
        public static string SaveKey(int slot) => Key + slot;
        private static readonly int[] cache = { -1, -1, -1 };
        private static SuitPart[] worn;
        public static event System.Action Changed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Changed = null; Clear(); }
        private static void Clear() { cache[0] = cache[1] = cache[2] = -1; worn = null; }
        public static void ReloadSave() { Clear(); Changed?.Invoke(); }   // 저장소를 바꿈

        public static int Pick(PartSlot s)
        {
            int i = (int)s;
            if (cache[i] < 0) cache[i] = Mathf.Clamp(Save.GetInt(Key + i, 0), 0, PerSlot - 1);
            return Has(At(s, cache[i])) ? cache[i] : 0;   // 아직 못 얻은 것이면 표준 (시험용 '모두 열기'를 끈 때)
        }
        public static void Equip(PartSlot s, int i)
        {
            if (i < 0 || i >= PerSlot || !Has(At(s, i)) || Pick(s) == i) return;
            cache[(int)s] = i;
            Save.SetInt(Key + (int)s, i);
            Save.Flush();
            worn = null;
            Changed?.Invoke();
        }
        private static SuitPart[] Worn
        {
            get
            {
                if (worn != null) return worn;
                var l = new List<SuitPart>();
                for (int i = 0; i < 3; i++) { SuitPart p = At((PartSlot)i, Pick((PartSlot)i)); if (p != null) l.Add(p); }
                return worn = l.ToArray();
            }
        }
        public static void Refresh() { worn = null; }   // CSV를 다시 읽음 · 시험용 열기를 바꿈

        // 겉모습 번호 하나로 (한 칸에 4비트) — 모델 · 다른 사람에게 보냄
        public static int Gear => Pick(PartSlot.Helmet) | Pick(PartSlot.Pack) << 4 | Pick(PartSlot.Gloves) << 8;
        public static int GearWith(PartSlot s, int i) => Gear & ~(15 << 4 * (int)s) | i << 4 * (int)s;

        // ── 효과 (Upgrades와 총 계산이 곱함) ──
        private static float Mul(System.Func<SuitPart, float> f) { float v = 1f; foreach (SuitPart p in Worn) v *= f(p); return v; }
        private static float Add(System.Func<SuitPart, float> f) { float v = 0f; foreach (SuitPart p in Worn) v += f(p); return v; }
        public static float Move => Mul(p => p.Move);
        public static float Hp => Mul(p => p.Hp);
        public static float Taken => Mul(p => p.Taken);
        public static float Regen => Mul(p => p.Regen);
        public static float Reload => Mul(p => p.Reload);
        public static float Damage => Mul(p => p.Damage);
        public static float Weak => Mul(p => p.Weak);
        public static float Repair => Mul(p => p.Repair);
        public static float Hip => Mul(p => p.Hip);
        public static float Aim => Mul(p => p.Aim);
        public static float Kick => Mul(p => p.Kick);
        public static float Range => Mul(p => p.Range);
        public static float Radar => Mul(p => p.Radar);
        public static float Lock => Mul(p => p.Lock);
        public static float Work => Mul(p => p.Work);
        public static float Loot => Mul(p => p.Loot);
        public static float Line => Add(p => p.Line);
        public static float Shield => Add(p => p.Shield);
        public static float LockCut => Add(p => p.LockCut);

        // 지휘 헬멧: 쓴 사람이 밖에 있는 동안 요격 모듈 연사 (멀티 = 방장이 셈 · 여럿이 써도 가장 큰 것 하나)
        public static float TurretMul
        {
            get
            {
                float best = 1f;
                TetherPlayer me = TetherPlayer.Main;
                if (me != null && me.Eva) best = Mathf.Max(best, TurretOf(Pick(PartSlot.Helmet)));
                foreach (RemoteAvatar r in RemoteAvatar.All) if (r != null && r.Has && !r.Quiet && r.State.Outside) best = Mathf.Max(best, TurretOf(r.State.Gear & 15));
                return best;
            }
        }
        private static float TurretOf(int helmet) { SuitPart p = At(PartSlot.Helmet, helmet); return p != null ? p.Turret : 1f; }

        // ── 글: 수치 → 좋은 점 · 나쁜 점 ──
        public static void Lines(SuitPart p, List<string> good, List<string> bad)
        {
            good.Clear(); bad.Clear();
            if (p == null) return;
            void M(float v, string name, bool less = false)
            {
                if (Mathf.Abs(v - 1f) < 0.004f) return;
                bool up = v > 1f;
                (up != less ? good : bad).Add($"{name} {(up ? "+" : "-")}{Mathf.RoundToInt(Mathf.Abs(v - 1f) * 100f)}%");
            }
            void A(float v, string name, string unit, bool minus = false) { if (Mathf.Abs(v) > 0.01f) (v > 0f ? good : bad).Add($"{name} {(v > 0f != minus ? "+" : "-")}{Mathf.Abs(v):0.#}{unit}"); }
            M(p.Move, "이동");
            M(p.Hp, "슈트 체력");
            A(p.Shield, "방어막", "");
            M(p.Taken, "받는 피해", true);
            M(p.Regen, "슈트 회복");
            A(p.LockCut, "정비 시간", "초", true);
            A(p.Line, "생명선", "m");
            M(p.Damage, "화기 피해");
            M(p.Weak, "약점 피해");
            M(p.Range, "유효 사거리");
            if (Mathf.Abs(p.Hip - p.Aim) < 0.004f) M(p.Hip, "탄 퍼짐", true);
            else { M(p.Aim, "조준 때 퍼짐", true); M(p.Hip, "그냥 쏠 때 퍼짐", true); }
            M(p.Kick, "반동", true);
            M(p.Reload, "재장전 시간", true);
            M(p.Repair, "수리");
            M(p.Radar, "선외 레이더");
            M(p.Lock, "락온 거리");
            M(p.Turret, "밖에 있는 동안 요격 모듈 연사");
            M(p.Work, "인양 시간", true);
            M(p.Loot, "인양한 He-3");
        }
    }
}
