using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v095 플레이어 함재기 (사용자 기획 2026-12-16 · 프로젝트 문서 fighter-lineup) · 모함 '우주선' 탭에서 고르고 무장을 바꿔 닮
    //  - 1인승 4종은 모델 있음 (Resources/Ships/F04·F10·F11·F15.json, export_fighters.py) · 2인승 3종은 모델 제작 중 (보기만)
    //  - v096 HERO01 (처음 기체)도 목록 맨 앞 · 기체 이름 = 사용자 .blend 파일 이름 (ForwardSwept · Delta · Drift · Lancer)
    //  - 무장 규격 S · M · L (같은 규격만 · 시안 11 터렛은 L 하나 또는 M 둘) · 무장 14종
    //  - 지금은 전부 열림 (사용자: 테스트·밸런스 먼저) · 고른 기체·무장은 이 PC에 저장 (pn.fighter · pn.load.<기체>.<칸>)
    //  - 이번 판은 데이터 · 고르기 · 장착/탈거 · 모함 격납고 전시까지. 조종 개편 v096 · 무장 사격 v097 · 고유 스킬 v098 (예정)
    public enum WSize { S, M, L }

    public class CraftWeaponDef
    {
        public string Code, Name, Desc, Rec;
        public WSize Size;
        public int Tier;      // 0 = 기본 · 1~4 = ★ 개수
    }

    public class SlotDef
    {
        public WSize Size;
        public bool Turret;   // 터렛 (도는 포) · 아니면 고정 (기수 방향)
        public bool Gunner;   // 2인승 보조 탑승자 칸
        public bool TwinM;    // L 칸에 M 둘을 달 수 있음 (시안 11)
        public string Default;
        public string Part;   // 모델에서 이 무장 부품 이름 (예정: 바꾼 무장 모양)
    }

    public class FighterDef
    {
        public string Code, Name, Nick, Role, Skill, SkillDesc, Model;
        public int Seats = 1;
        public int Spd, Acc, Turn, Hull, Fire;   // 1~5
        public SlotDef[] Slots;
        public bool Ready => Model != null;   // 모델이 있어야 고를 수 있음
    }

    // v096 화기·우주선 탭: 가운데(배경)를 마우스로 잡고 돌림 · 탭을 바꾸면 처음 자세
    // v099 IMGUI 마우스 이벤트 대신 새 Input System으로 직접 읽음 (v097까지 끌어도 안 돌았음) · 세로축(위아래 축)으로만 돎 (사용자)
    //  GrayboxHUD가 매 프레임 끌 수 있는 자리(Zone, GUI 좌표)를 넣고 → MenuCamera.LateUpdate가 Tick
    public static class MenuTurn
    {
        public const float Deg = 0.35f;        // 1px당 °
        public static float Yaw, Last = -99f;
        public static Rect Zone;
        private static int zoneFrame = -99;
        private static bool held;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Reset(); zoneFrame = -99; }
        public static void Reset() { Yaw = 0f; Last = -99f; held = false; }
        public static void SetZone(Rect r) { Zone = r; zoneFrame = Time.frameCount; }

        public static void Tick()
        {
            Mouse m = Mouse.current;
            if (m == null || Time.frameCount - zoneFrame > 2) { held = false; return; }
            Vector2 p = m.position.ReadValue();
            Vector2 g = new Vector2(p.x, Screen.height - p.y);   // 화면(아래가 0) → GUI(위가 0)
            if (m.leftButton.wasPressedThisFrame && Zone.Contains(g)) held = true;
            if (!m.leftButton.isPressed) held = false;
            if (!held) return;
            float dx = m.delta.ReadValue().x;
            if (dx == 0f) return;
            Yaw -= dx * Deg;
            Last = Time.unscaledTime;
        }

        public static bool Idle => Time.unscaledTime - Last > 2.5f;   // 손을 뗀 지 2.5초 → 진열대가 다시 돎
        public static Quaternion Rot(Vector3 up, float extraYaw = 0f) => Quaternion.AngleAxis(Yaw + extraYaw, up);
    }

    public static class Fighters
    {
        public static readonly CraftWeaponDef[] Guns =
        {
            new CraftWeaponDef { Code = "S-01", Size = WSize.S, Tier = 0, Name = "20mm 경량 기관포", Desc = "발열이 적고 탄속이 무난한 단일 총열 실탄 화기", Rec = "범용" },
            new CraftWeaponDef { Code = "S-02", Size = WSize.S, Tier = 2, Name = "스웜 마이크로 미사일", Desc = "12연장 다중 락온 미사일 포드 · 소형 드론 떼 처리", Rec = "시안 22" },
            new CraftWeaponDef { Code = "S-03", Size = WSize.S, Tier = 2, Name = "스페이스 플랙 산탄포", Desc = "짧은 사거리 · 붙으면 폭발적인 순간 화력", Rec = "Delta" },
            new CraftWeaponDef { Code = "S-04", Size = WSize.S, Tier = 3, Name = "아크 펄스 디스럽터", Desc = "화력은 낮지만 적 실드 무력화 · 추진기 일시 마비", Rec = "시안 16" },
            new CraftWeaponDef { Code = "S-05", Size = WSize.S, Tier = 3, Name = "고속 펄스 레이저", Desc = "아주 빠른 탄속의 연사 에너지 화기 · 과열 관리", Rec = "시안 16 · 22" },
            new CraftWeaponDef { Code = "M-01", Size = WSize.M, Tier = 0, Name = "35mm 오토캐논", Desc = "묵직한 타격감과 장갑 관통 · 다소 느린 탄속", Rec = "범용" },
            new CraftWeaponDef { Code = "M-02", Size = WSize.M, Tier = 2, Name = "듀얼 리피터 레이저", Desc = "쌍열 총신 · 즉발에 가까운 탄속", Rec = "시안 16 보조" },
            new CraftWeaponDef { Code = "M-03", Size = WSize.M, Tier = 2, Name = "서멀 컷터 빔", Desc = "쏘는 동안 굵기·피해가 커지는 지속 광선", Rec = "시안 20 보조" },
            new CraftWeaponDef { Code = "M-04", Size = WSize.M, Tier = 3, Name = "중형 코일 저격포", Desc = "느린 연사 · 약점 명중 시 치명타 배율 대폭", Rec = "ForwardSwept" },
            new CraftWeaponDef { Code = "M-05", Size = WSize.M, Tier = 3, Name = "유도 장갑 어뢰", Desc = "4연장 유도 어뢰 · 엘리트 · 대형함 특화", Rec = "시안 20" },
            new CraftWeaponDef { Code = "L-01", Size = WSize.L, Tier = 2, Name = "헤비 로터리 개틀링", Desc = "6연장 회전식 · 예열 후 압도적인 탄막", Rec = "Drift" },
            new CraftWeaponDef { Code = "L-02", Size = WSize.L, Tier = 3, Name = "코일 레일건 [관통]", Desc = "차징 후 일직선의 모든 적과 장갑을 관통", Rec = "Lancer" },
            new CraftWeaponDef { Code = "L-03", Size = WSize.L, Tier = 3, Name = "플라즈마 박격포", Desc = "느린 구체 · 맞은 자리에 광역 지속 열피해 장판", Rec = "시안 22 보조" },
            new CraftWeaponDef { Code = "L-04", Size = WSize.L, Tier = 4, Name = "공성용 헤비 빔 캐논", Desc = "극심한 발열 대신 거대한 열선으로 함선 절단", Rec = "Drift · 시안 22" },
        };

        private static SlotDef Fixed(WSize s, string def, string part = null, bool gunner = false) => new SlotDef { Size = s, Default = def, Part = part, Gunner = gunner };
        private static SlotDef Turret(WSize s, string def, string part = null, bool gunner = false, bool twin = false) => new SlotDef { Size = s, Turret = true, Default = def, Part = part, Gunner = gunner, TwinM = twin };

        public const string Hero = "HERO01";

        public static readonly FighterDef[] All =
        {
            new FighterDef { Code = Hero, Model = "HERO01", Name = "HERO01", Nick = "주인공 기체", Role = "처음 기체 · 정거장 격납고 모듈에서 출격 · 링 부스터 결합/분리",
                Spd = 3, Acc = 3, Turn = 3, Hull = 3, Fire = 3,
                Slots = new[] { Fixed(WSize.M, "M-01"), Fixed(WSize.M, "M-01") },
                Skill = "링 부스터", SkillDesc = "링 부스터와 결합해 빠르게 이동 · 분리하면 기동 (지금 격납고 조종 그대로)" },
            new FighterDef { Code = "F04", Model = "F04", Name = "ForwardSwept", Nick = "전진익형 (시안 4)", Role = "요격기 · 기동 도그파이터 · 여러 적을 한 번에 잠가 쓸어 담음",   // v120
                Spd = 3, Acc = 3, Turn = 4, Hull = 3, Fire = 3,
                Slots = new[] { Fixed(WSize.M, "M-01", "Weapon_Autocannon_L"), Fixed(WSize.M, "M-01", "Weapon_Autocannon_R") },
                Skill = "요격 일제 사격", SkillDesc = "R 누르는 동안 조준 둘레 원 안 적·적 로켓을 최대 6기까지 잠금 → 떼면 고속 요격 미사일 6발 일제 사격 (잠근 표적에 고르게 · 하나면 6발 모두) · 재사용 12초" },
            new FighterDef { Code = "F10", Model = "F10", Name = "Delta", Nick = "부메랑 스텔스형 (시안 10)", Role = "스텔스 암살 · 보스전 · 적 유도 발사체 추적 면역",
                Spd = 3, Acc = 3, Turn = 3, Hull = 2, Fire = 2,
                Slots = new[] { Fixed(WSize.S, "S-01", "Stealth_CheekCannon_L"), Fixed(WSize.S, "S-01", "Stealth_CheekCannon_R") },
                Skill = "콜드 스트라이크", SkillDesc = "R · 엔진을 끄고 은신 → 무장창을 열고 대형 크루즈 미사일 발사 · 카메라가 미사일로 넘어가 마우스로 직접 유도 (14초 · 기체는 제자리) · 반경 26m 폭발 · 약점 ×2 · 재사용 25초" },
            new FighterDef { Code = "F11", Model = "F11", Name = "Drift", Nick = "건팟 가변 추진기형 (시안 11)", Role = "이동식 중화기 포대 · 느리지만 포탑급 화력",
                Spd = 1, Acc = 1, Turn = 1, Hull = 4, Fire = 5,
                Slots = new[] { Turret(WSize.L, "L-01", "Gunship_ChinTurret", twin: true) },
                Skill = "앵커 모드", SkillDesc = "R 켜고 끔 · 옆 가변 추진기가 수직으로 돌아 공중에 고정 · 선회 ×2 (포탑처럼 빠르게 겨눔) · 정면 방어막 (충돌 피해 40%) · 턱 터렛 발열 −40% · 연사 ×1.5" },
            new FighterDef { Code = "F15", Model = "F15", Name = "Lancer", Nick = "초고속 니들-랜스형 (시안 15)", Role = "초고속 일점돌파 · 가속·최고속도 최상 · 선회 부족",
                Spd = 5, Acc = 5, Turn = 1, Hull = 2, Fire = 4,
                Slots = new[] { Fixed(WSize.L, "L-02", "Sniper_Railgun") },
                Skill = "돌파", SkillDesc = "R · 5초 · 가속 +20% · 순항 +15% · 선회 −50% · 부딪힌 일반 적·데브리 파괴 (보스 제외) · 부술 때마다 과열 해소 + 다음 1발 피해 ×2 · 재사용 12초" },
            new FighterDef { Code = "F16", Seats = 2, Name = "시안 16", Nick = "2인승 탠덤 건쉽", Role = "고속 요격기 · 복좌기 중 가장 빠름 · 화력·내구 낮음",
                Spd = 5, Acc = 5, Turn = 3, Hull = 1, Fire = 2,
                Slots = new[] { Fixed(WSize.S, "S-01"), Fixed(WSize.S, "S-01"), Turret(WSize.M, "M-01", gunner: true) },
                Skill = "추격 링크", SkillDesc = "주 탑승자가 부스트하면 보조 탑승자 위 터렛에 자동 리드 조준 · 반동 제거" },
            new FighterDef { Code = "F20", Seats = 2, Name = "시안 20", Nick = "다면체 궤도 건쉽", Role = "전방위 밸런스 · 복좌기 중 선회 최상",
                Spd = 3, Acc = 3, Turn = 5, Hull = 3, Fire = 3,
                Slots = new[] { Fixed(WSize.M, "M-01"), Fixed(WSize.M, "M-01"), Turret(WSize.M, "M-01", gunner: true) },
                Skill = "자이로 오빗", SkillDesc = "기수를 목표에 고정한 채 4면 포드로 전방위 고속 횡이동 · 보조 터렛 발열 50% 감소" },
            new FighterDef { Code = "F22", Seats = 2, Name = "시안 22", Nick = "장갑 블록정", Role = "중장갑 화력 플랫폼 · 가장 느리고 가장 단단함",
                Spd = 1, Acc = 1, Turn = 1, Hull = 5, Fire = 5,
                Slots = new[] { Fixed(WSize.S, "S-01"), Fixed(WSize.S, "S-01"), Fixed(WSize.S, "S-01"), Fixed(WSize.S, "S-01"), Turret(WSize.L, "L-01", gunner: true) },
                Skill = "포트리스 프로토콜", SkillDesc = "느려지는 대신 받는 피해 대폭 감소 · 주무장은 탄막형 고속 연사 · 보조 대형 터렛은 관통·폭발 과충전 사격" },
        };

        public static FighterDef Of(string code) => System.Array.Find(All, f => f.Code == code);
        public static CraftWeaponDef Weapon(string code) => string.IsNullOrEmpty(code) ? null : System.Array.Find(Guns, w => w.Code == code);
        public static string Stars(int tier) => tier <= 0 ? "기본" : new string('★', tier);
        public static string SizeName(WSize s) => s == WSize.S ? "소형 S" : s == WSize.M ? "중형 M" : "대형 L";

        // 출격 기체 (모델 있는 것만)
        private const string SelKey = "pn.fighter";
        public static FighterDef Selected
        {
            get
            {
                FighterDef f = Of(Save.GetString(SelKey, Hero));
                return f != null && f.Ready ? f : All[0];
            }
        }

        public static void Select(FighterDef f)
        {
            if (f == null || !f.Ready || f == Selected) return;
            Save.SetString(SelKey, f.Code);
            Save.Flush();
            Sfx.Play("ui.select");
        }

        // 무장 칸: 저장 없으면 기본 무장 · "-" = 떼어 냄
        private static string Key(FighterDef f, int slot) => $"pn.load.{f.Code}.{slot}";
        public static string SaveKey(FighterDef f, int slot) => Key(f, slot);   // v146 저장소 지우기
        public static CraftWeaponDef Equipped(FighterDef f, int slot)
        {
            if (f == null || slot < 0 || slot >= f.Slots.Length) return null;
            string c = Save.GetString(Key(f, slot), f.Slots[slot].Default);
            return c == "-" ? null : Weapon(c);
        }

        public static bool Fits(SlotDef s, CraftWeaponDef w) => w != null && (w.Size == s.Size || (s.TwinM && w.Size == WSize.M));

        public static void Equip(FighterDef f, int slot, CraftWeaponDef w)
        {
            if (f == null || slot < 0 || slot >= f.Slots.Length || !Fits(f.Slots[slot], w)) return;
            Save.SetString(Key(f, slot), w.Code);
            Save.Flush();
            Sfx.Play("st.upgrade");
        }

        public static void Unequip(FighterDef f, int slot)
        {
            if (f == null || slot < 0 || slot >= f.Slots.Length || Equipped(f, slot) == null) return;
            Save.SetString(Key(f, slot), "-");
            Save.Flush();
            Sfx.Play("ui.click");
        }

        public static void ResetLoadout(FighterDef f)
        {
            if (f == null) return;
            for (int i = 0; i < f.Slots.Length; i++) Save.DeleteKey(Key(f, i));
            Save.Flush();
            Sfx.Play("ui.select");
        }

        // 칸 이름: 고정 M · 터렛 L(또는 M×2) · 보조 = 2인승 뒷자리
        public static string SlotName(SlotDef s, CraftWeaponDef w)
        {
            string kind = s.Turret ? "터렛" : "고정";
            string size = s.TwinM && w != null && w.Size == WSize.M ? "M × 2" : s.TwinM ? "L (또는 M × 2)" : s.Size.ToString();
            return (s.Gunner ? "보조 " : "") + kind + " " + size;
        }
    }
}
