using UnityEngine;

namespace ProjectN
{
    // v139 작전 지역 (성도 노드) 구성 — 기획(12-14): 행성·위성마다 고유한 플레이 방식 + 고유 보스 · 환경 규칙
    //  트리톤 = 전선 방어 + 무한 모드 (그대로) / 이오 = 시간 제한 목표 파괴 / 토성 고리 = 유성우 생존 / 미란다 = 사방 습격 생존
    //  판의 진행은 DebrisSpawner.Nodes · 배경은 NeptuneBody(PlanetLook) · 메뉴 글·그림은 GrayboxHUD.Mission(같은 Id)
    public enum StageRule { Front, Strike, Storm, Siege, Escort, Sub }   // v178 Sub = 작은 작전 (StageNodes)

    public class PlanetLook
    {
        public string Surface, Clouds, Ring = "Planet/NeptuneRing", Moon;   // Resources 그림 (Clouds·Ring·Moon = null이면 없음 · Moon null = 트리톤)
        public Vector3 Tilt = new Vector3(0f, 0f, 75f);
        public Color Tint = Color.white, Atmo = new Color(0.36f, 0.62f, 1f);
        public float Dim = 0.72f, RingIn = 1.6f, RingOut = 2.65f, RingOpacity = 0.32f, MoonSize = 1f;
        public Color Shine = new Color(0.45f, 0.62f, 1f), Ground = new Color(0.13f, 0.22f, 0.40f);   // 행성 반사광 · 아래쪽 주변광
        public bool HasMoon = true;
    }

    public class StageDef
    {
        public string Id, Planet, Place, WinText, FailText;
        public StageRule Rule;
        public float Length;            // 이 시각에 보스 (초) · 이오는 제한 시간
        public float Warn = 15f;        // 습격 예고 (초)
        public int Bonus;               // 성공 보너스 He-3
        public float StartHe3;          // 시작 He-3 추가분
        public float WreckAt;           // v189 난파선이 지나가는 시각 (초 · 0 = 없음)
        public float RadarMul = 1f;     // 레이더 거리 배율
        public string ChunkName = "트리톤 덩어리";
        public bool IceChunk;           // 큰 덩어리도 얼음
        public string[] Say;            // 시작 교신 (차례로)
        public PlanetLook Look;
        public bool HasInfinite => Rule == StageRule.Front;

        // v178 정거장 형태 · 제약 · 덤 (StageNodes) — 큰 작전은 모두 기본값
        public StationForm Form = StationForm.Standard;
        public Ban Bans;
        public NodeGoal Goal;
        public int Count, Thrusters = 4;                                  // 목표 수 (채굴량 · 격침 · 파괴) · 추진기 수
        public float PowerMul = 1f, RepairMul = 1f, AuxCost = 1f, UpgradeCost = 1f, BuildSpeed = 1f;
        public bool Rad;                                                  // 방사선 폭풍이 도는 행성
        public string Time;                                               // 작전 창: 걸리는 시간
        public string[] Texts, Foes;                                      // 작전 창: 형태 · 제약 · 덤 · 목표 / 나오는 적
        public StarRule Star = StarRule.NoLoss;
        public float StarVal;
        public bool Sub => Rule == StageRule.Sub;
        public bool Timed => !Sub || Goal != NodeGoal.Hold;   // 걸린 시간이 기록이 되는 작전 (버티기는 늘 같음)
        public bool No(Ban b) => (Bans & b) != 0;
    }

    public static class Stages
    {
        public static readonly StageDef Triton = new StageDef
        {
            Id = "triton", Planet = "해왕성", Place = "트리톤 저궤도", Rule = StageRule.Front, WreckAt = 96f, Star = StarRule.Endless, StarVal = 180f, Length = DebrisSpawner.StageBossAt, WinText = "배틀크루저 격파",
            Look = new PlanetLook { Surface = "Planet/Neptune", Clouds = "Planet/Neptune_Atm" },
        };
        // 이오: 궤도 포대 셋이 정거장을 둘러쌈 · 5분 안에 다 부수기 (140m = 보통 포탑 사거리 밖 → 대형 포탑 · 함재기) · 방사선 폭풍이 오면 동력 감소 · 보스 = 주포대
        public static readonly StageDef Io = new StageDef
        {
            Id = "io", Planet = "목성", Place = "이오", Rule = StageRule.Strike, Star = StarRule.Fast, StarVal = 330f, Rad = true, Length = 300f, Bonus = 150, StartHe3 = 320f, WinText = "이오 주포대 파괴", ChunkName = "화산암 덩어리",
            Say = new[] { "궤도 포대 셋이 정거장을 겨누고 있습니다. 5분 안에 모두 부수십시오.", "보통 포탑은 닿지 않습니다. 사령부 위에 대형 포탑을 짓거나 함재기를 띄우십시오." },
            Look = new PlanetLook { Surface = "Planet/Jupiter", Ring = null, Moon = "Planet/Io", MoonSize = 1.5f, Tilt = new Vector3(0f, 0f, 72f), Dim = 0.62f, Atmo = new Color(1f, 0.72f, 0.48f), Shine = new Color(1f, 0.74f, 0.52f), Ground = new Color(0.34f, 0.22f, 0.15f) },
        };
        // 토성 고리: 적 없이 고리 파편이 방향을 바꿔 가며 쏟아짐 (방어 모듈의 판) · 보스 = 얼음 위성 조각이 곧장 다가옴 → 부딪히기 전에 부수기
        public static readonly StageDef Rings = new StageDef
        {
            Id = "rings", Planet = "토성", Place = "고리 궤도", Rule = StageRule.Storm, Length = 300f, Bonus = 120, WinText = "얼음 위성 조각 파괴", ChunkName = "얼음 덩어리", IceChunk = true,
            Say = new[] { "고리 안쪽 궤도입니다. 적은 없습니다. 대신 파편이 쏟아집니다.", "파편은 한 방향에서 몰려오고, 방향은 계속 바뀝니다. 방어 모듈이 잘 듣습니다." },
            Look = new PlanetLook { Surface = "Planet/Saturn", Ring = "Planet/SaturnRing", RingIn = 1.24f, RingOut = 2.27f, RingOpacity = 0.9f, Moon = "Planet/Enceladus", MoonSize = 0.5f, Tilt = new Vector3(0f, 0f, 78f), Dim = 0.62f, Atmo = new Color(1f, 0.86f, 0.6f), Shine = new Color(1f, 0.86f, 0.62f), Ground = new Color(0.32f, 0.27f, 0.17f) },
        };
        // 미란다: 적 모함 없이 사방에서 동시에 습격 · 예고 8초 · 레이더 60% · 보스 = 서로 지키는 쌍둥이 포격함
        public static readonly StageDef Miranda = new StageDef
        {
            Id = "miranda", Planet = "천왕성", Place = "미란다", Rule = StageRule.Siege, WreckAt = 104f, Length = 330f, Warn = 8f, RadarMul = 0.6f, Bonus = 180, WinText = "쌍둥이 포격함 격파", ChunkName = "바위 덩어리",
            Say = new[] { "적의 매복 구역입니다. 습격이 사방에서 동시에 옵니다.", "간섭이 심해 레이더가 짧고, 예고는 8초뿐입니다. 한쪽만 막지 마십시오." },
            Look = new PlanetLook { Surface = "Planet/Uranus", RingOut = 2.0f, RingOpacity = 0.26f, Moon = "Planet/Miranda", MoonSize = 0.9f, Tilt = new Vector3(0f, 0f, 82f), Dim = 0.55f, Atmo = new Color(0.55f, 0.95f, 1f), Shine = new Color(0.55f, 0.92f, 0.98f), Ground = new Color(0.14f, 0.29f, 0.33f) },
        };
        // v148 카론: 정거장 곁의 모함이 도약을 준비하는 동안 둘 다 지킴 · 적의 절반은 모함에 붙음 · 보스 = 충전을 끊어야 하는 공성함
        public static readonly StageDef Charon = new StageDef
        {
            Id = "charon", Planet = "명왕성", Place = "카론", Rule = StageRule.Escort, Star = StarRule.Ship, Length = 300f, Warn = 10f, Bonus = 220, StartHe3 = 60f, WinText = "모함 도약 성공", ChunkName = "얼음 덩어리", IceChunk = true,
            Say = new[] { "EXODUS가 도약을 준비합니다. 5분 30초 동안 정거장과 모함을 함께 지키십시오.", "모함 선체가 절반 아래로 떨어지면 준비가 느려집니다. H로 모함의 함포와 보급을 쓸 수 있습니다." },
            Look = new PlanetLook { Surface = "Planet/Pluto", Clouds = null, Ring = null, Moon = "Planet/Charon", MoonSize = 1.8f, Tilt = new Vector3(0f, 0f, 60f), Dim = 0.6f, Atmo = new Color(0.45f, 0.62f, 1f), Shine = new Color(0.82f, 0.76f, 0.72f), Ground = new Color(0.24f, 0.21f, 0.22f) },
        };
        public static readonly StageDef[] Main = { Triton, Io, Rings, Miranda, Charon };   // 행성마다 하나 (보스 작전)
        private static StageDef[] all;
        public static StageDef[] All
        {
            get
            {
                if (all != null) return all;
                all = new StageDef[Main.Length + StageNodes.All.Length];
                Main.CopyTo(all, 0);
                StageNodes.All.CopyTo(all, Main.Length);
                return all;
            }
        }

        public static StageDef Get(string id)
        {
            foreach (StageDef s in All) if (s.Id == id) return s;
            return Triton;
        }

        // 지금 판 (메뉴·모함 배경은 늘 해왕성)
        private static string nowId;
        private static StageDef now;
        public static StageDef Now
        {
            get
            {
                if (GameFlow.InMenu) return Triton;
                if (now == null || !ReferenceEquals(nowId, GameFlow.Planet)) { nowId = GameFlow.Planet; now = Get(nowId); }
                return now;
            }
        }
    }
}
