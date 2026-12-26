using UnityEngine;

namespace ProjectN
{
    // ── v178 행성마다 작은 작전 셋 + 보스 작전 (사용자 12-26: 단판으로 새로 짓되, 노드마다 정거장 배치나 제약으로 난이도와 재미를) ──
    //  행성 = 환경 규칙 (목성 방사선 폭풍 · 토성 고리 파편 · 천왕성 짧은 예고와 레이더) · 노드 = 정거장 형태 + 제약 하나 + 덤 하나
    //  정거장 배치 = Station.Form · 습격 대본과 목표 = DebrisSpawner.Sub · 작전 창 그림 = GrayboxHUD.Nodes
    public enum StationForm { Standard, Line, Small, Broken, Guns, Full, Hangars }
    [System.Flags] public enum Ban { None = 0, Build = 1, Mining = 2, Intercept = 4, Grow = 8, Console = 16, Radar = 32, Support = 64 }
    public enum NodeGoal { Hold, Mine, Hunt, Break }
    public enum StarRule { NoLoss, Fast, Endless, Ship }   // 셋째 별: 모듈을 하나도 잃지 않음 · 시간 안에 · 무한 모드에서 버팀 · 모함 절반 위

    public static class StageNodes
    {
        private static StageDef N(StageDef of, string id, string place, NodeGoal goal, float length, StageDef d)
        {
            d.Id = id; d.Planet = of.Planet; d.Place = place; d.Rule = StageRule.Sub; d.Goal = goal; d.Length = length;
            d.Look = of.Look; d.ChunkName = of.ChunkName; d.IceChunk = of.IceChunk; d.Rad = of.Rad;
            if (d.WinText == null) d.WinText = "작전 완료";
            return d;
        }

        // ── 해왕성: 기본을 익힘 ──
        public static readonly StageDef Nep1 = N(Stages.Triton, "nep1", "첫 시추", NodeGoal.Mine, 0f, new StageDef
        {
            WreckAt = 62f, Count = 1600, Bonus = 60, Time = "약 5분", WinText = "채굴 목표 달성", Star = StarRule.Fast, StarVal = 270f,
            Texts = new[] { "표준형 정거장", "제약 없음", "작은 적이 떼로 옴", "He-3 1,600 채굴" }, Foes = new[] { "EN01", "EN10", "EN02", "EN03", "EN04" },
            Say = new[] { "첫 시추입니다. He-3를 1,600 캐면 끝납니다.", "궤도 테더를 강화하면 빨리 캡니다. 대신 지킬 돈이 줄어듭니다." },
        });
        public static readonly StageDef Nep2 = N(Stages.Triton, "nep2", "반파 초소", NodeGoal.Hold, 240f, new StageDef
        {
            WreckAt = 66f, Form = StationForm.Broken, Bans = Ban.Build, RepairMul = 2f, Bonus = 80, Time = "약 4분", WinText = "초소를 지켜 냄",
            Texts = new[] { "반파형 정거장", "새로 지을 수 없음", "수리 속도 2배", "4:00 버티기" }, Foes = new[] { "EN01", "EN10", "EN02", "EN03" },
            Say = new[] { "습격을 받은 초소입니다. 새로 지을 자재는 없습니다. 고쳐 쓰십시오.", "추진기부터 고치십시오. 궤도가 조금씩 떨어지고 있습니다." },
        });
        public static readonly StageDef Nep3 = N(Stages.Triton, "nep3", "한 번의 예산", NodeGoal.Hold, 300f, new StageDef
        {
            WreckAt = 60f, Bans = Ban.Mining, StartHe3 = 1220f, Bonus = 100, Time = "약 5분", WinText = "예산 안에서 지켜 냄",
            Texts = new[] { "표준형 정거장", "채굴한 He-3는 쓸 수 없음", "시작 He-3 1,400", "5:00 버티기" }, Foes = new[] { "EN05", "EN01", "EN10", "EN02", "EN03", "EN04" },
            Say = new[] { "테더가 모함으로 바로 이어져 있습니다. 캔 것은 쓸 수 없습니다.", "처음에 받은 1,400으로 끝까지 버텨야 합니다." },
        });

        // ── 목성: 공격함 (방사선 폭풍) ──
        public static readonly StageDef Jup1 = N(Stages.Io, "jup1", "포대 요새", NodeGoal.Hold, 270f, new StageDef
        {
            WreckAt = 82f, Form = StationForm.Guns, Bans = Ban.Intercept, StartHe3 = 80f, Bonus = 90, Time = "약 5분", WinText = "요새를 지켜 냄",
            Texts = new[] { "포대형 정거장", "요격 모듈을 지을 수 없음", "대형 포탑 셋", "4:30 버티기" }, Foes = new[] { "EN05", "EN04", "EN03", "EN10", "EN01", "EN02" },
            Say = new[] { "대형 포탑 셋이 전부입니다. 하나에 직접 타면 나머지는 AI가 쏩니다.", "큰 배가 많이 옵니다. 레일건을 아껴 두십시오." },
        });
        public static readonly StageDef Jup2 = N(Stages.Io, "jup2", "정전", NodeGoal.Hold, 270f, new StageDef
        {
            WreckAt = 66f, PowerMul = 0.5f, AuxCost = 0.5f, StartHe3 = 90f, Bonus = 90, Time = "약 5분", WinText = "어둠 속에서 버텨 냄",
            Texts = new[] { "표준형 정거장", "사령부 동력 절반", "보조 발전 모듈 반값", "4:30 버티기" }, Foes = new[] { "EN01", "EN10", "EN02", "EN03", "EN04" },
            Say = new[] { "사령부 동력이 절반뿐입니다. 모듈 몇 개는 꺼진 채입니다.", "발전 모듈부터 지을지, 켜 둘 것을 고를지 정하십시오." },
        });
        public static readonly StageDef Jup3 = N(Stages.Io, "jup3", "보급선 사냥", NodeGoal.Hunt, 300f, new StageDef
        {
            Count = 7, StartHe3 = 200f, Bonus = 110, Time = "약 5분", WinText = "보급로를 끊음", Star = StarRule.Fast, StarVal = 210f,
            Texts = new[] { "표준형 정거장", "보급선이 지나가면 놓침", "시작 He-3 +200", "보급선 7척 격침" }, Foes = new[] { "EN04", "EN01", "EN10", "EN03", "EN02" },
            Say = new[] { "적 보급선이 이 궤도를 지나갑니다. 일곱 척을 격침하십시오.", "보급선은 싸우지 않고 지나갑니다. 사거리와 화력이 중요합니다." },
        });

        // ── 토성: 파편을 막음 ──
        public static readonly StageDef Sat1 = N(Stages.Rings, "sat1", "긴 정거장", NodeGoal.Hold, 270f, new StageDef
        {
            Form = StationForm.Line, Bonus = 80, Time = "약 5분", WinText = "긴 정거장을 지켜 냄",
            Texts = new[] { "일자형 정거장", "동서 두 방향으로만 확장", "더 멀리 뻗을 수 있음", "4:30 버티기" }, Foes = new[] { "EN10", "EN01", "EN02" },
            Say = new[] { "동서로만 뻗는 정거장입니다. 파편은 넓은 옆면으로 옵니다.", "방어 모듈을 나눠 놓아야 끝까지 닿습니다." },
        });
        public static readonly StageDef Sat2 = N(Stages.Rings, "sat2", "가벼운 정거장", NodeGoal.Hold, 270f, new StageDef
        {
            WreckAt = 100f, Thrusters = 2, UpgradeCost = 0.5f, Bonus = 90, Time = "약 5분", WinText = "궤도를 지켜 냄",
            Texts = new[] { "표준형 정거장", "추진기가 둘뿐", "강화 비용 반값", "4:30 버티기" }, Foes = new[] { "EN01", "EN10", "EN02", "EN03" },
            Say = new[] { "추진기가 둘뿐이라 무거운 정거장을 받치지 못합니다.", "새로 짓기보다 있는 것을 강화하십시오. 강화는 반값입니다." },
        });
        public static readonly StageDef Sat3 = N(Stages.Rings, "sat3", "얼음 채굴", NodeGoal.Break, 0f, new StageDef
        {
            Count = 14, StartHe3 = 60f, Bonus = 100, Time = "약 4분", WinText = "얼음 채굴 완료", Star = StarRule.Fast, StarVal = 200f,
            Texts = new[] { "표준형 정거장", "정거장에 부딪히면 세지 않음", "덩어리마다 He-3 +25", "얼음 덩어리 14개 파괴" }, Foes = new[] { "EN01", "EN10", "EN03", "EN02" },
            Say = new[] { "얼음 덩어리 속 He-3를 캡니다. 열네 개를 부수십시오.", "정거장에 닿기 전에 부숴야 합니다." },
        });

        // ── 천왕성: 보이지 않음 (예고 8초 · 레이더 60%) ──
        public static readonly StageDef Ura1 = N(Stages.Miranda, "ura1", "작은 초소", NodeGoal.Hold, 270f, new StageDef
        {
            WreckAt = 80f, Form = StationForm.Small, Bans = Ban.Grow, Warn = 8f, RadarMul = 0.6f, Bonus = 100, Time = "약 5분", WinText = "초소를 지켜 냄",
            Texts = new[] { "초소형 정거장", "팔을 더 뻗을 수 없음", "모듈이 3단계부터", "4:30 버티기" }, Foes = new[] { "EN05", "EN01", "EN10", "EN02", "EN03", "EN04" },
            Say = new[] { "네 자리뿐인 초소입니다. 넓힐 수는 없습니다.", "하나라도 잃으면 그쪽이 빕니다. 강화와 수리에 쓰십시오." },
        });
        public static readonly StageDef Ura2 = N(Stages.Miranda, "ura2", "암흑", NodeGoal.Hold, 270f, new StageDef
        {
            Bans = Ban.Radar, Warn = 0f, RadarMul = 0.6f, StartHe3 = 120f, Bonus = 110, Time = "약 5분", WinText = "어둠 속에서 버텨 냄",
            Texts = new[] { "표준형 정거장", "레이더와 습격 예고 없음", "OR-10N이 방향을 들려줌", "4:30 버티기" }, Foes = new[] { "EN01", "EN10", "EN02", "EN03", "EN04" },
            Say = new[] { "간섭이 심해 레이더가 듣지 않습니다. 예고도 없습니다.", "제 귀로 듣겠습니다. 방향을 말하면 그쪽을 보십시오." },
        });
        public static readonly StageDef Ura3 = N(Stages.Miranda, "ura3", "바깥 공사", NodeGoal.Hold, 270f, new StageDef
        {
            WreckAt = 74f, Bans = Ban.Console, Warn = 8f, RadarMul = 0.6f, StartHe3 = 150f, BuildSpeed = 1.6f, Bonus = 110, Time = "약 5분", WinText = "공사를 마침",
            Texts = new[] { "표준형 정거장", "콘솔 고장 · 밖에서만 건설", "현장 건설 · 공사 1.6배", "4:30 버티기" }, Foes = new[] { "EN01", "EN10", "EN02", "EN03" },
            Say = new[] { "사령부 건설 콘솔이 죽었습니다. 밖에서 직접 지어야 합니다.", "빈 자리나 모듈을 겨누고 F를 누르십시오. 슈트는 가리지 않습니다." },
        });

        // ── 명왕성: 지킴 ──
        public static readonly StageDef Plu1 = N(Stages.Charon, "plu1", "함재기 부대", NodeGoal.Hold, 270f, new StageDef
        {
            WreckAt = 88f, Form = StationForm.Hangars, Bans = Ban.Intercept, Warn = 10f, StartHe3 = 80f, Bonus = 120, Time = "약 5분", WinText = "제공권을 지켜 냄",
            Texts = new[] { "격납고형 정거장", "요격 모듈을 지을 수 없음", "격납고 3단계 · 드론 베이", "4:30 버티기" }, Foes = new[] { "EN05", "EN04", "EN01", "EN10", "EN03", "EN02" },
            Say = new[] { "포탑이 없는 기지입니다. 함재기로 막으십시오.", "격납고는 이미 3단계입니다. 직접 타는 편이 훨씬 강합니다." },
        });
        public static readonly StageDef Plu2 = N(Stages.Charon, "plu2", "최후의 보루", NodeGoal.Hold, 330f, new StageDef
        {
            Form = StationForm.Full, Bans = Ban.Build, Warn = 10f, Bonus = 140, Time = "약 6분", WinText = "보루를 지켜 냄",
            Texts = new[] { "완성형 정거장", "잃은 모듈은 다시 못 지음", "처음부터 완성된 정거장", "5:30 버티기" }, Foes = new[] { "EN05", "EN04", "EN03", "EN02", "EN10", "EN01" },
            Say = new[] { "모두 지어진 보루입니다. 잃은 것은 되돌릴 수 없습니다.", "적이 전력으로 옵니다. 오래 남기는 싸움입니다." },
        });
        public static readonly StageDef Plu3 = N(Stages.Charon, "plu3", "홀로 남은 정거장", NodeGoal.Hold, 300f, new StageDef
        {
            WreckAt = 56f, Bans = Ban.Support, Warn = 10f, StartHe3 = 300f, Bonus = 130, Time = "약 5분", WinText = "홀로 버텨 냄",
            Texts = new[] { "표준형 정거장", "모함 지원 없음", "시작 He-3 +300", "5:00 버티기" }, Foes = new[] { "EN05", "EN04", "EN03", "EN02", "EN10", "EN01" },
            Say = new[] { "EXODUS는 도약 준비로 응답할 수 없습니다. 포격도 보급도 없습니다.", "적은 끊이지 않습니다. 처음에 받은 것으로 빨리 자리를 잡으십시오." },
        });

        public static readonly StageDef[] All = { Nep1, Nep2, Nep3, Jup1, Jup2, Jup3, Sat1, Sat2, Sat3, Ura1, Ura2, Ura3, Plu1, Plu2, Plu3 };
    }
}
