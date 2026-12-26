using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v057 슈트 · OR-10N 강화 (스타크래프트 일꾼의 B·V 건설 창처럼 사령부 명령판에서 따로 여는 창)
    //  - He-3로 삼. 단계마다 사령부 레벨이 필요 (NeedCmd) → 사령부 강화 = 이 강화들의 해금
    //  - 예전 사령부 레벨에 묶여 있던 효과(장갑·생명선·추진·재장전·약점 표시·위협 예측)를 여기로 옮김
    //  - 한 판 동안만 (다시 시작하면 처음부터)
    //  v063 슈트 종류 3가지 (정비형 · 전투형 · 기동형): 첫 슈트 강화 때 고르고 그 판 동안 고정 (유인 포탑처럼). 고르면 모델이 바뀜
    //   정비형 = 수리 +30% · 전투형 = 슈트 체력 +40% · 재장전 -15% · 기동형 = 선외 이동 +25%
    //   강화: 종류별 둘 + 공통 둘 (생명선 · 슈트 정비)
    //  v064 Armory = 전술 무기고 상점 전용 고급 장비 (선외 활동 중 무기고에서만 삼 · NeedCmd = 필요한 무기고 레벨)
    //  v088 슈트 = 모함 '우주복 관리'에서 고르고 강화 (판 밖 · 이 PC에 저장 · 모함 He-3로 삼) — 판 안에서는 다른 할 일이 많아 늘 뒤로 밀렸음
    //   종류는 언제든 공짜로 바꿈 · 강화 단계는 남음 (종류 전용 강화는 그 슈트를 입었을 때만 효과) · 사령부 레벨 조건 없음 (NeedCmd는 판 안 OR-10N·무기고만)
    public enum UpTrack { Suit, Orion, Armory }
    public enum SuitKind { None, Engineer, Heavy, Mobility }
    //  v065 OR-10N 갈래 3가지 (광학 센서 증강 · 자율 방어 보조 · 원격 전술 링크): 첫 OR-10N 강화 때 고르고 그 판 동안 고정. 고르면 OR 머리 부품이 바뀜
    //   예전 OR-10N 강화 넷(표적 분석 · 락온 보조 · 센서 확장 · 위협 예측)은 공통 보조 기능으로 그대로
    public enum OrionKind { None, Optic, Guard, Link }

    public class OrionDef
    {
        public OrionKind Kind;
        public string Name, Short, Passive, Desc;
        public int Icon;
    }

    public class SuitDef
    {
        public SuitKind Kind;
        public string Name, Short, Passive, Desc, Model;
        public int Icon;
        public int Unlock;   // v092 모함 He-3로 해금 (기본형 = 0)
    }

    public class UpgradeDef
    {
        public string Code, Name, Desc;
        public UpTrack Track;
        public SuitKind Kind;   // v063 None = 공통 (OR-10N도)
        public OrionKind OKind; // v065 OR-10N 갈래 전용 (None = 공통)
        public int Icon;
        public int[] Cost, NeedCmd;
        public string[] Effect;
        public int Max => Cost.Length;
    }

    public static class Upgrades
    {
        // v063 슈트 종류 · v088 모함 우주복 관리에서 고름 · v092 기본형 + 나머지는 모함 He-3로 해금 (값은 임시)
        public const string BaseModel = "Player/player";
        public static readonly SuitDef BaseSuit = new SuitDef { Kind = SuitKind.None, Name = "기본형 우주복", Short = "기본형", Icon = 8, Model = BaseModel,
            Passive = "패시브 없음 · 공통 강화만", Desc = "표준 선외 활동복. 다른 슈트를 해금하면 그 슈트의 패시브와 전용 강화가 열림" };
        public static readonly SuitDef[] Suits =
        {
            new SuitDef { Kind = SuitKind.Engineer, Name = "정비형 슈트", Short = "정비형", Icon = 1, Model = "Player/suit_engineer", Unlock = 150,
                Passive = "수리 +30%", Desc = "작업 팔·작업등·공구 주머니. 수리 빔·절단기 수리가 빠르고, 강화로 모듈 건설·강화 비용을 줄임" },
            new SuitDef { Kind = SuitKind.Heavy, Name = "전투형 슈트", Short = "전투형", Icon = 0, Model = "Player/suit_heavy", Unlock = 150,
                Passive = "슈트 체력 +40% · 재장전 -15%", Desc = "중장갑 어깨·가슴·정강이 판. 오래 버티고 빨리 다시 쏨" },
            new SuitDef { Kind = SuitKind.Mobility, Name = "기동형 슈트", Short = "기동형", Icon = 3, Model = "Player/suit_mobility", Unlock = 150,
                Passive = "선외 이동 +25%", Desc = "팔·다리 부스터와 배낭 보조 분사구. 빠르게 정거장 둘레를 누빔" },
        };

        public static readonly UpgradeDef[] All =
        {
            // 정비형
            new UpgradeDef { Code = "EN_REPAIR", Track = UpTrack.Suit, Kind = SuitKind.Engineer, Name = "수리 숙련", Icon = 1, Desc = "수리 빔·절단기 수리량",
                Cost = new[] { 90, 170, 260 }, NeedCmd = new[] { 1, 3, 5 }, Effect = new[] { "수리 +20%", "수리 +40%", "수리 +60%" } },
            new UpgradeDef { Code = "EN_BUILD", Track = UpTrack.Suit, Kind = SuitKind.Engineer, Name = "현장 건설", Icon = 4, Desc = "모듈 건설·강화·갈래 He-3 비용",
                Cost = new[] { 120, 220 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "건설·강화 비용 -8%", "건설·강화 비용 -15%" } },
            // 전투형
            new UpgradeDef { Code = "SU_ARMOR", Track = UpTrack.Suit, Kind = SuitKind.Heavy, Name = "슈트 장갑", Icon = 0, Desc = "선외 활동 중 받는 피해를 줄임",
                Cost = new[] { 90, 170, 280 }, NeedCmd = new[] { 1, 3, 5 }, Effect = new[] { "받는 피해 -20%", "받는 피해 -33%", "받는 피해 -43%" } },
            new UpgradeDef { Code = "SU_RELOAD", Track = UpTrack.Suit, Kind = SuitKind.Heavy, Name = "장비 숙련", Icon = 5, Desc = "재장전이 빨라짐",
                Cost = new[] { 120, 220 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "재장전 -15%", "재장전 -30%" } },
            // 기동형
            new UpgradeDef { Code = "SU_THRUST", Track = UpTrack.Suit, Kind = SuitKind.Mobility, Name = "추진기", Icon = 3, Desc = "선외 활동 이동 속도",
                Cost = new[] { 80, 150, 240 }, NeedCmd = new[] { 1, 3, 5 }, Effect = new[] { "이동 +12%", "이동 +24%", "이동 +36%" } },
            new UpgradeDef { Code = "MB_EVADE", Track = UpTrack.Suit, Kind = SuitKind.Mobility, Name = "회피 기동", Icon = 2, Desc = "빠르게 움직이는 중 받는 피해를 줄임 (최고 속도의 절반 넘게)",
                Cost = new[] { 110, 210 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "움직이는 중 피해 -20%", "움직이는 중 피해 -35%" } },
            // 공통
            new UpgradeDef { Code = "SU_LINE", Track = UpTrack.Suit, Name = "생명선", Icon = 8, Desc = "생명선이 길어져 더 멀리 나갈 수 있음",
                Cost = new[] { 70, 130, 220 }, NeedCmd = new[] { 1, 2, 4 }, Effect = new[] { "생명선 +12m", "생명선 +24m", "생명선 +36m" } },
            new UpgradeDef { Code = "SU_MAINT", Track = UpTrack.Suit, Name = "슈트 정비", Icon = 1, Desc = "슈트 회복과 강제 회수 뒤 정비 시간",
                Cost = new[] { 90, 180 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "회복 +50% · 정비 -2초", "회복 +100% · 정비 -4초" } },

            // v065 OR-10N 갈래 전용
            new UpgradeDef { Code = "OP_ASSIST", Track = UpTrack.Orion, OKind = OrionKind.Optic, Name = "조준 보정", Icon = 7, Desc = "조준점 가까운 표적 쪽으로 사격이 휘어 맞는 범위",
                Cost = new[] { 100, 180, 270 }, NeedCmd = new[] { 1, 3, 5 }, Effect = new[] { "보정 범위 4°", "보정 범위 5.5°", "보정 범위 7°" } },
            new UpgradeDef { Code = "OP_TRACK", Track = UpTrack.Orion, OKind = OrionKind.Optic, Name = "추적 표식", Icon = 11, Desc = "보정으로 맞힌 표적에 표식 (4초, 포탑 피해 +)",
                Cost = new[] { 120, 220 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "표식 피해 +10%", "표식 피해 +20%" } },
            new UpgradeDef { Code = "DF_GUN", Track = UpTrack.Orion, OKind = OrionKind.Guard, Name = "방어 사격", Icon = 10, Desc = "OR-10N 자동 사격 간격·거리",
                Cost = new[] { 100, 180, 270 }, NeedCmd = new[] { 1, 3, 5 }, Effect = new[] { "0.6초마다 · 30m", "0.45초마다 · 36m", "0.32초마다 · 42m" } },
            new UpgradeDef { Code = "DF_AP", Track = UpTrack.Orion, OKind = OrionKind.Guard, Name = "철갑 탄두", Icon = 5, Desc = "OR-10N 한 발 피해",
                Cost = new[] { 120, 220 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "피해 +60%", "피해 +120%" } },
            new UpgradeDef { Code = "LK_MARK", Track = UpTrack.Orion, OKind = OrionKind.Link, Name = "표지 강화", Icon = 11, Desc = "전술 표지 받는 피해·유지 시간",
                Cost = new[] { 110, 200 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "받는 피해 +25% · 14초", "받는 피해 +35% · 18초" } },
            new UpgradeDef { Code = "LK_PATH", Track = UpTrack.Orion, OKind = OrionKind.Link, Name = "위협 경로", Icon = 9, Desc = "탑승 중 다가오는 모든 적의 진로를 그림 (기본은 표지한 적만)",
                Cost = new[] { 140 }, NeedCmd = new[] { 2 }, Effect = new[] { "모든 적 진로 표시" } },

            new UpgradeDef { Code = "OR_SCAN", Track = UpTrack.Orion, Name = "표적 분석", Icon = 11, Desc = "락온한 적의 약점을 찾아 표시",
                Cost = new[] { 110, 220 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "락온한 적의 약점 표시", "약점 피해 +15%" } },
            new UpgradeDef { Code = "OR_LOCK", Track = UpTrack.Orion, Name = "락온 보조", Icon = 7, Desc = "락온 거리와 락온 표적 피해",
                Cost = new[] { 100, 190 }, NeedCmd = new[] { 2, 4 }, Effect = new[] { "락온 거리 +30%", "락온 표적 피해 +10%" } },
            new UpgradeDef { Code = "OR_RADAR", Track = UpTrack.Orion, Name = "센서 확장", Icon = 6, Desc = "선외 활동 레이더 범위",
                Cost = new[] { 80, 160 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "선외 레이더 160m", "선외 레이더 200m" } },
            new UpgradeDef { Code = "OR_FORE", Track = UpTrack.Orion, Name = "위협 예측", Icon = 9, Desc = "다가오는 습격을 미리 알려 줌",
                Cost = new[] { 160 }, NeedCmd = new[] { 2 }, Effect = new[] { "다음 습격을 미리 봄" } },

            // v064 무기고 상점 (NeedCmd = 무기고 레벨)
            new UpgradeDef { Code = "AR_ROUND", Track = UpTrack.Armory, Name = "고급 탄약", Icon = 5, Desc = "개인 화기 피해",
                Cost = new[] { 160, 300 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "개인 화기 피해 +15%", "개인 화기 피해 +30%" } },
            new UpgradeDef { Code = "AR_PLATE", Track = UpTrack.Armory, Name = "복합 장갑판", Icon = 0, Desc = "슈트 최대 체력",
                Cost = new[] { 150, 280 }, NeedCmd = new[] { 1, 3 }, Effect = new[] { "슈트 체력 +20%", "슈트 체력 +40%" } },
            new UpgradeDef { Code = "AR_SHIELD", Track = UpTrack.Armory, Name = "개인 방어막", Icon = 6, Desc = "피해를 먼저 받아 내는 방어막 (5초 동안 안 맞으면 다시 참)",
                Cost = new[] { 200, 340 }, NeedCmd = new[] { 2, 3 }, Effect = new[] { "방어막 25", "방어막 50" } },   // v066 무기고 3단계
            new UpgradeDef { Code = "AR_OVERCLOCK", Track = UpTrack.Armory, Name = "과부하 탄창", Icon = 5, Desc = "개인 화기 연사 (무기고 Lv3 전용)",
                Cost = new[] { 320 }, NeedCmd = new[] { 3 }, Effect = new[] { "개인 화기 연사 +15%" } },
        };

        private static UpgradeDef[] armoryItems;
        public static UpgradeDef[] ArmoryItems => armoryItems ??= System.Array.FindAll(All, u => u.Track == UpTrack.Armory);

        // v064 작동 중인 무기고 레벨 (없으면 0) · v130 여럿이면 가장 높은 것
        public static int ArmoryLevel(Station st)
        {
            if (st == null) return 0;
            int best = 0;
            foreach (StationSection s in st.Sections)
                if (s != null && s.Type == ModuleType.Armory && s.Operational) best = Mathf.Max(best, s.Level);
            return best;
        }

        private static readonly Dictionary<string, int> levels = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { levels.Clear(); suitCache = -1; metaLv = null; SuitChanged = null; Orion = OrionKind.None; OrionChanged = null; ClearShop(); }   // v200 켤 때는 저장을 읽지 않음 (다른 정적 값의 초기화와 순서가 정해져 있지 않음)

        // 판 시작: 판 안 강화(OR-10N · 무기고)만 처음부터 (v088 슈트 종류·강화는 모함에서 고른 그대로)
        public static void ResetAll() { levels.Clear(); Orion = OrionKind.None; OrionChanged?.Invoke(OrionKind.None); ResetShop(); }

        // ── v065 OR-10N 갈래 ──
        public const string OrionName = "OR-10N";
        public const int OrionCost = 100, OrionNeedCmd = 1;
        public static readonly OrionDef[] Orions =
        {
            new OrionDef { Kind = OrionKind.Optic, Name = "광학 센서 증강", Short = "광학", Icon = 7,
                Passive = "조준 보정 2.5° (조준점 가까운 표적 쪽으로 사격이 휘어 맞음)", Desc = "머리에 겹렌즈 망원 센서. 표적 근처로 조준만 가져가도 개인 화기 사격을 표적 쪽으로 보정" },
            new OrionDef { Kind = OrionKind.Guard, Name = "자율 방어 보조", Short = "방어", Icon = 10,
                Passive = "주변 적 탄·적 자동 사격 (0.8초마다 · 24m)", Desc = "머리 아래 쌍열 소형 기관포. 선외 활동 중 사용자 쪽으로 오는 적 탄을 먼저 떨어뜨리고 가까운 적을 쏨" },
            new OrionDef { Kind = OrionKind.Link, Name = "원격 전술 링크", Short = "링크", Icon = 9,
                Passive = "전술 표지 (탑승 중 적을 골라 Q → 포탑 집중 사격 · 받는 피해 +15% · 10초)", Desc = "머리 위 안테나·접시. 탑승(정거장 운용) 중 고른 적에 표지: 요격 포탑·HERO01·드론이 그 적부터 쏘고 진로를 그림 (재사용 15초)" },
        };
        public static OrionKind Orion { get; private set; } = OrionKind.None;
        public static event System.Action<OrionKind> OrionChanged;
        public static OrionDef OrionOf(OrionKind k) => System.Array.Find(Orions, o => o.Kind == k);
        public static OrionDef CurrentOrion => OrionOf(Orion);

        public static bool CanChooseOrion(Station st, out string why)
        {
            why = null;
            if (Orion != OrionKind.None) { why = "이미 골랐음"; return false; }
            if (st == null || st.Dead) { why = "정거장 없음"; return false; }
            if (st.CommandLevel < OrionNeedCmd) { why = $"사령부 Lv{OrionNeedCmd} 필요"; return false; }
            if (st.He3 < OrionCost) { why = $"He-3 {OrionCost} 필요"; return false; }
            return true;
        }

        public static bool ChooseOrion(Station st, OrionKind k)
        {
            OrionDef d = OrionOf(k);
            if (d == null || !CanChooseOrion(st, out _)) return false;
            if (!st.SpendHe3(OrionCost)) return false;
            Orion = k;
            Sfx.Play("st.upgrade");
            Comms.Say($"{OrionName} 갈래 설정: {d.Name}. {d.Passive}.", CommsKind.Info, 5f);
            OrionChanged?.Invoke(k);
            return true;
        }

        // 이 갈래에서 살 수 있는 OR-10N 강화 (갈래 전용 먼저, 공통 다음)
        public static IEnumerable<UpgradeDef> OrionUpgrades()
        {
            foreach (UpgradeDef u in All) if (u.Track == UpTrack.Orion && u.OKind != OrionKind.None && u.OKind == Orion) yield return u;
            foreach (UpgradeDef u in All) if (u.Track == UpTrack.Orion && u.OKind == OrionKind.None) yield return u;
        }

        // ── v063 슈트 종류 · v088 모함 우주복 관리 (이 PC에 저장) ──
        private const string SuitKey = "pn.suitKind", SuitLvKey = "pn.suitUp.";
        private static int suitCache = -1;
        private static Dictionary<string, int> metaLv;
        public static void ReloadSave() { suitCache = -1; metaLv = null; SuitChanged?.Invoke(Suit); }   // v146 저장소를 바꿈
        public static SuitKind Suit
        {
            get
            {
                if (suitCache < 0) suitCache = Mathf.Clamp(Save.GetInt(SuitKey, 0), 0, 3);
                return (SuitKind)suitCache;
            }
        }
        public static event System.Action<SuitKind> SuitChanged;
        public static SuitDef SuitOf(SuitKind k) => System.Array.Find(Suits, s => s.Kind == k);
        public static SuitDef CurrentSuit => SuitOf(Suit);
        public static string ModelOf(SuitKind k) => SuitOf(k)?.Model ?? BaseModel;   // v092 기본형 = 처음 모델 (바꿔 입었던 걸 되돌림)

        // v092 해금 (이 PC에 저장) · 예전 판(v088~v091)에 공짜로 입던 슈트나 전용 강화를 산 슈트는 해금된 것으로
        private const string UnlockKey = "pn.suitUnlock.";
        public static bool Unlocked(SuitKind k)
        {
            if (k == SuitKind.None) return true;
            if (Save.GetInt(UnlockKey + (int)k, 0) == 1) return true;
            bool had = Suit == k;
            foreach (UpgradeDef u in All) if (u.Track == UpTrack.Suit && u.Kind == k && Owned(u.Code) > 0) had = true;
            if (had) { Save.SetInt(UnlockKey + (int)k, 1); Save.Flush(); }
            return had;
        }

        public static string UnlockBlock(SuitKind k)
        {
            SuitDef d = SuitOf(k);
            if (d == null || Unlocked(k)) return "해금됨";
            if (GameFlow.Bank < d.Unlock) return $"모함 He-3 {d.Unlock} 필요";
            return null;
        }

        // 해금하면 바로 입음
        public static bool UnlockSuit(SuitKind k)
        {
            SuitDef d = SuitOf(k);
            if (d == null || UnlockBlock(k) != null || !GameFlow.Spend(d.Unlock)) return false;
            Save.SetInt(UnlockKey + (int)k, 1);
            Save.Flush();
            Sfx.Play("st.upgrade");
            SetSuit(k);
            return true;
        }

        // 우주복: 종류 바꿔 입기 (해금한 것만 · 공짜 · 언제든)
        public static void SetSuit(SuitKind k)
        {
            if (k == Suit || !Unlocked(k)) return;
            suitCache = (int)k;
            Save.SetInt(SuitKey, suitCache);
            Save.Flush();
            SuitChanged?.Invoke(k);
        }

        // 산 단계 (입은 종류와 상관없이)
        public static int Owned(string code)
        {
            if (metaLv == null)
            {
                var m = new Dictionary<string, int>();   // v200 다 읽은 뒤에 넣음 (읽는 동안 ReloadSave가 비울 수 있음)
                foreach (UpgradeDef u in All) if (u.Track == UpTrack.Suit) m[u.Code] = Mathf.Clamp(Save.GetInt(SuitLvKey + u.Code, 0), 0, u.Max);
                metaLv = m;
            }
            return metaLv.TryGetValue(code, out int v) ? v : 0;
        }

        // 모함에서 다음 단계를 살 수 있나 (안 되면 이유) · 값 = 모함 He-3
        public static string MetaBlock(UpgradeDef u)
        {
            int lv = Owned(u.Code);
            if (lv >= u.Max) return "최고 단계";
            if (u.Kind != SuitKind.None && !Unlocked(u.Kind)) return "슈트 해금 필요";   // v092
            if (u.Kind != SuitKind.None && u.Kind != Suit) return "다른 슈트 전용";
            if (GameFlow.Bank < u.Cost[lv]) return $"모함 He-3 {u.Cost[lv]} 필요";
            return null;
        }

        public static bool MetaBuy(UpgradeDef u)
        {
            if (u == null || u.Track != UpTrack.Suit || MetaBlock(u) != null) return false;
            int lv = Owned(u.Code);
            if (!GameFlow.Spend(u.Cost[lv])) return false;
            metaLv[u.Code] = lv + 1;
            Save.SetInt(SuitLvKey + u.Code, lv + 1);
            Save.Flush();
            Sfx.Play("st.upgrade");
            return true;
        }

        // 이 슈트에서 살 수 있는 강화 (종류별 먼저, 공통 다음) · v092 보고 있는 슈트 (잠긴 슈트도 미리 봄)
        public static IEnumerable<UpgradeDef> SuitUpgrades() => SuitUpgrades(Suit);
        public static IEnumerable<UpgradeDef> SuitUpgrades(SuitKind kind)
        {
            foreach (UpgradeDef u in All) if (u.Track == UpTrack.Suit && u.Kind != SuitKind.None && u.Kind == kind) yield return u;
            foreach (UpgradeDef u in All) if (u.Track == UpTrack.Suit && u.Kind == SuitKind.None) yield return u;
        }

        // 지금 효과가 나는 단계 (v088 슈트 강화 = 모함에서 산 단계 · 종류 전용은 그 슈트를 입었을 때만)
        public static int Lv(string code)
        {
            UpgradeDef u = Get(code);
            if (u != null && u.Track == UpTrack.Suit) return u.Kind != SuitKind.None && u.Kind != Suit ? 0 : Owned(code);
            return levels.TryGetValue(code, out int v) ? v : 0;
        }

        private static Dictionary<string, UpgradeDef> byCode;
        public static UpgradeDef Get(string code)
        {
            if (byCode == null) { byCode = new Dictionary<string, UpgradeDef>(); foreach (UpgradeDef u in All) byCode[u.Code] = u; }
            return byCode.TryGetValue(code, out UpgradeDef d) ? d : null;
        }

        public static IEnumerable<UpgradeDef> Track(UpTrack t)
        {
            foreach (UpgradeDef u in All) if (u.Track == t) yield return u;
        }

        // 다음 단계를 살 수 있나 (안 되면 이유)
        public static bool CanBuy(Station st, UpgradeDef u, out string why)
        {
            int lv = Lv(u.Code);
            why = null;
            if (lv >= u.Max) { why = "최고 단계"; return false; }
            if (st == null || st.Dead) { why = "정거장 없음"; return false; }
            if (u.Track == UpTrack.Suit) { why = "모함 우주복 탭"; return false; }   // v088 판 밖에서만
            if (u.OKind != OrionKind.None && u.OKind != Orion) { why = Orion == OrionKind.None ? "갈래 먼저" : "다른 갈래 전용"; return false; }   // v065
            if (u.Track == UpTrack.Armory)   // v064 무기고 레벨
            {
                int al = ArmoryLevel(st);
                if (al <= 0) { why = "무기고 필요"; return false; }
                if (al < u.NeedCmd[lv]) { why = $"무기고 Lv{u.NeedCmd[lv]} 필요"; return false; }
            }
            else if (st.CommandLevel < u.NeedCmd[lv]) { why = $"사령부 Lv{u.NeedCmd[lv]} 필요"; return false; }
            if (st.He3 < CostOf(u, lv)) { why = $"He-3 {CostOf(u, lv)} 필요"; return false; }
            return true;
        }
        public static int CostOf(UpgradeDef u, int lv) => u.Track == UpTrack.Armory ? ShopPrice(u.Cost[lv]) : u.Cost[lv];   // v066 무기고 할인

        public static bool Buy(Station st, UpgradeDef u)
        {
            if (!CanBuy(st, u, out _)) return false;
            int lv = Lv(u.Code);
            if (!st.SpendHe3(CostOf(u, lv))) return false;
            levels[u.Code] = lv + 1;
            Sfx.Play("st.upgrade");
            Comms.Say($"{(u.Track == UpTrack.Armory ? "장비" : OrionName)} 강화 완료: {u.Name} {lv + 1}단계. {u.Effect[lv]}.", CommsKind.Info, 4.5f);
            return true;
        }

        // 사령부 레벨 lv에서 새로 열리는 강화 (사령부 강화 설명)
        public static string UnlockText(int lv)
        {
            var names = new List<string>();
            if (lv == OrionNeedCmd && Orion == OrionKind.None) names.Add("OR-10N 갈래");   // v065
            foreach (UpgradeDef u in All)
            {
                if (u.Track == UpTrack.Suit) continue;                      // v088 슈트 강화는 모함에서
                if (u.Track == UpTrack.Armory) continue;                    // v064 무기고 상점은 무기고 레벨
                if (u.OKind != OrionKind.None && u.OKind != Orion) continue; // v065 다른 OR-10N 갈래 전용은 빼고
                for (int i = 0; i < u.Max; i++)
                    if (u.NeedCmd[i] == lv) names.Add($"{u.Name} {i + 1}");
            }
            return names.Count > 0 ? "강화 해금: " + string.Join(" · ", names) : "";
        }

        // ── 효과 ── (v187 우주복 부품 SuitParts를 함께 곱함)
        public static float SuitArmorMul => SuitParts.Taken / (1f + 0.25f * Lv("SU_ARMOR")) * (Time.time < CellUntil ? 0.3f : 1f);   // v066 비상 실드 셀
        public static float LifelineBonus => SuitParts.Line + 12f * Lv("SU_LINE") + (ArmoryLv > 0 ? ModuleDefs.Get(ModuleType.Armory).Range[Mathf.Clamp(ArmoryLv, 1, 5) - 1] : 0f);   // v066 무기고 Lv2·3 · v130 표대로 (Lv5 +40m)
        public static float ThrustMul => SuitParts.Move * (1f + 0.12f * Lv("SU_THRUST")) * (Suit == SuitKind.Mobility ? 1.25f : 1f);   // v063 기동형 +25%
        public static float ReloadMul => SuitParts.Reload * (1f - 0.15f * Lv("SU_RELOAD")) * (Suit == SuitKind.Heavy ? 0.85f : 1f);       // v063 전투형 -15%
        public static float SuitHpMul => SuitParts.Hp * (Suit == SuitKind.Heavy ? 1.4f : 1f) * (1f + 0.2f * Lv("AR_PLATE"));              // v063 전투형 +40% · v064 무기고 장갑판
        public static float ArmoryDmgMul => SuitParts.Damage * (1f + 0.15f * Lv("AR_ROUND")) * (Time.time < ApUntil ? 1.3f : 1f);   // v066 관통 탄창
        public static float FireRateMul => 1f + 0.15f * Lv("AR_OVERCLOCK");   // v066 과부하 탄창                                                  // v064 무기고 고급 탄약
        public static float PersonalShield => SuitParts.Shield + 25f * Lv("AR_SHIELD");                                                      // v064 무기고 개인 방어막
        public static float RepairMul => SuitParts.Repair * (Suit == SuitKind.Engineer ? 1.3f : 1f) * (1f + 0.2f * Lv("EN_REPAIR"));          // v063 정비형
        public static float BuildCostMul => Lv("EN_BUILD") >= 2 ? 0.85f : Lv("EN_BUILD") >= 1 ? 0.92f : 1f;
        public static float EvadeMul => Lv("MB_EVADE") >= 2 ? 0.65f : Lv("MB_EVADE") >= 1 ? 0.8f : 1f;                  // 빠르게 움직일 때만
        public static int Price(int cost) => BuildCostMul < 1f ? Mathf.CeilToInt(cost * BuildCostMul) : cost;
        public static float SuitRegenMul => SuitParts.Regen * (1f + 0.5f * Lv("SU_MAINT"));
        public static float RecallLockCut => SuitParts.LockCut + 2f * Lv("SU_MAINT");
        public static bool WeakpointScan => Lv("OR_SCAN") >= 1;
        public static float WeakBonus => SuitParts.Weak * (Lv("OR_SCAN") >= 2 ? 1.15f : 1f);
        public static float LockRangeMul => SuitParts.Lock * (Lv("OR_LOCK") >= 1 ? 1.3f : 1f);
        public static float LockDamageMul => Lv("OR_LOCK") >= 2 ? 1.1f : 1f;
        public static float EvaRadar => SuitParts.Radar * (Lv("OR_RADAR") >= 2 ? 200f : Lv("OR_RADAR") >= 1 ? 160f : 120f);
        public static bool Forecast => Lv("OR_FORE") >= 1;
        // v065 OR-10N 갈래
        public static float AssistCone => Orion == OrionKind.Optic ? 2.5f + 1.5f * Lv("OP_ASSIST") : 0f;             // 조준 보정 반각 (도)
        public static float TrackMark => Orion == OrionKind.Optic ? 0.1f * Lv("OP_TRACK") : 0f;                       // 보정 명중 표식 보너스
        public static float GuardGap => Lv("DF_GUN") >= 3 ? 0.32f : Lv("DF_GUN") >= 2 ? 0.45f : Lv("DF_GUN") >= 1 ? 0.6f : 0.8f;
        public static float GuardRange => 24f + 6f * Lv("DF_GUN");
        public static float GuardDamage => 10f * (1f + 0.6f * Lv("DF_AP"));
        public static float LinkMarkBonus => 0.15f + 0.1f * Lv("LK_MARK");
        public static float LinkMarkTime => 10f + 4f * Lv("LK_MARK");
        public const float LinkCooldown = 15f;
        public static bool LinkAllPaths => Lv("LK_PATH") >= 1;
        // ── v066 전술 무기고 상점: 개인 화기 · 소모품 (카빈·절단기는 기본 지급) ──
        public static int ArmoryLv;   // 작동 중인 무기고 레벨 (ArmoryModule이 매 프레임 씀, 없으면 0)
        public static int ShopPrice(int cost) => Mathf.CeilToInt(cost * (1f - (ArmoryLv > 0 ? ModuleDefs.Get(ModuleType.Armory).Stat[Mathf.Clamp(ArmoryLv, 1, 5) - 1] : 0f)));   // v130 표대로 (Lv5 -25%)
        //  v142 값·필요 단계 = WeaponDef.Cost · Need (0 = 처음부터) · 모함에서 골라 온 두 정도 가진 것 · 가진 무기는 무기고에서 공짜로 바꿔 듦
        private static readonly bool[] owned = new bool[32];
        public static bool Owns(int i) => i >= 0 && i < WeaponDefs.All.Length && (WeaponDefs.All[i].Cost == 0 || owned[i] || Loadout.Pick(0) == i || Loadout.Pick(1) == i);
        public static readonly string[] ConsName = { "나노 수리 키트", "관통 탄창", "비상 실드 셀" };
        public static readonly string[] ConsShort = { "나노 키트", "관통 탄창", "실드 셀" };
        public static readonly string[] ConsDesc = { "슈트 체력 가득 + 반경 30m 모듈 내구도 +150", "20초 동안 개인 화기 피해 +30%", "8초 동안 슈트가 받는 피해 -70%" };
        public static readonly int[] ConsCost = { 60, 50, 70 }, ConsMax = { 3, 3, 2 };
        private static readonly int[] cons = new int[3];
        public static int ConsCount(int i) => cons[i];
        public static float ApUntil = -1f, CellUntil = -1f;
        private static void ClearShop() { System.Array.Clear(owned, 0, owned.Length); System.Array.Clear(cons, 0, cons.Length); ApUntil = CellUntil = -1f; ArmoryLv = 0; }
        private static void ResetShop() { ClearShop(); Loadout.Begin(); NodeStars.Begin(); }

        public static string WeaponBlock(Station st, int i)
        {
            if (Owns(i)) return "보유";
            if (ArmoryLv <= 0) return "무기고 필요";
            WeaponDef w = WeaponDefs.All[i];
            if (ArmoryLv < w.Need) return $"무기고 Lv{w.Need} 필요";
            if (st == null || st.He3 < ShopPrice(w.Cost)) return $"He-3 {ShopPrice(w.Cost)} 필요";
            return null;
        }
        public static bool BuyWeapon(Station st, int i)
        {
            if (WeaponBlock(st, i) != null || !st.SpendHe3(ShopPrice(WeaponDefs.All[i].Cost))) return false;
            owned[i] = true;
            Sfx.Play("fp.draw");
            return true;
        }
        public static string ConsBlock(Station st, int i)
        {
            if (cons[i] >= ConsMax[i]) return "가득";
            if (ArmoryLv <= 0) return "무기고 필요";
            if (st == null || st.He3 < ShopPrice(ConsCost[i])) return $"He-3 {ShopPrice(ConsCost[i])} 필요";
            return null;
        }
        public static bool BuyCons(Station st, int i)
        {
            if (ConsBlock(st, i) != null || !st.SpendHe3(ShopPrice(ConsCost[i]))) return false;
            cons[i]++;
            Sfx.Play("ui.click");
            return true;
        }
        public static void GiveCons() { for (int i = 0; i < cons.Length; i++) cons[i] = Mathf.Min(ConsMax[i], cons[i] + 1); }   // v147 모함 보급: 하나씩
        // 쓰기 (나노 키트 효과는 TetherPlayer) — 관통 탄창·실드 셀은 시간만 정함
        public static bool UseCons(int i)
        {
            if (cons[i] <= 0) return false;
            cons[i]--;
            if (i == 1) ApUntil = Time.time + 20f;
            else if (i == 2) CellUntil = Time.time + 8f;
            return true;
        }
    }
}
