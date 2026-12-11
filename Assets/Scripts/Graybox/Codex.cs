namespace ProjectN
{
    // v057 정보 분석 (Esc 메뉴) · 전술 뷰에서 고른 적 설명: 적대 세력 도감 글
    public static class Codex
    {
        public struct Entry { public string Code, Kind, Desc, Tip; }

        public static readonly Entry[] Enemies =
        {
            new Entry { Code = "EN01", Kind = "경량 · 교란",
                Desc = "지그재그로 다가와 모듈 외벽에 달라붙는 소형 드론. 붙어 있는 동안 모듈을 갉아먹고, 한 기마다 정거장 동력 수요를 +15씩 올림",
                Tip = "렌즈가 약점(×1.5). 경장갑이라 카빈이 잘 듣고, 넉백이나 사격으로 떼어 낼 수 있음. 여러 기가 붙으면 동력 부족으로 모듈이 꺼짐" },
            new Entry { Code = "EN02", Kind = "보병 · 절단",
                Desc = "추진기 아래나 바깥 모듈에 내려앉아 준비 시간 뒤 외벽을 절단함(초당 22). 플레이어가 20m 안에 오면 소총 3점사로 반격",
                Tip = "등의 추진팩이 약점(×2.2) — 약점으로 처치하면 반경 4m 폭발. 착지 직후 OR-15N 경고가 뜨면 바로 떼어 낼 것" },
            new Entry { Code = "EN03", Kind = "중형 · 제압",
                Desc = "정거장 바깥을 돌다 아래쪽 추진기 앞에 멈춰 극저온 빔을 쏨. 맞은 추진기는 피해와 함께 3초 동안 추력이 절반",
                Tip = "정면 120°는 장갑으로 피해 -60%. 양옆 질소 탱크가 약점(×2.2, 장갑 무시) — 옆이나 뒤로 돌아가 쏠 것" },
            new Entry { Code = "EN04", Kind = "중형 · 수송",
                Desc = "코어 옆까지 곧게 내려와 외벽 침투병 2기를 떨어뜨리고 위로 빠져나감",
                Tip = "뒤쪽 엔진이 약점(×2.0), 정면 피해 -20%. 투하 전에 떨어뜨리면 침투병도 함께 사라짐" },
            new Entry { Code = "EN05", Kind = "정예 · 포격",
                Desc = "85m 둘레를 선회하며 유도 미사일 4발과 붉은 조준선 뒤 레일건 일격(140)을 번갈아 씀",
                Tip = "부위 3곳은 선외 사격으로만 부숨: 미사일 포드(미사일 봉인) · 레일건 포신(레일건 봉인) · 측면 추진기(선회 정지, 받는 피해 +40%)" },
            new Entry { Code = "EN06", Kind = "보스 · 기함",
                Desc = "정거장 위를 선회하는 길이 114m의 기함. 배 밑 주포 레일건이 예고선 뒤 정거장을 훑고, 부포·CIWS·미사일 포드와 캐터펄트 요격기 편대를 거느림",
                Tip = "무장 부위가 남아 있을수록 본체 피해가 줄어듦(최대 -35%). 양 선체를 부수거나 체력 50% 아래면 중앙 반응로가 드러남(약점 ×2.5)" },
            new Entry { Code = "EN06A", Kind = "경량 · 요격",
                Desc = "배틀크루저 캐터펄트에서 사출되는 소형 요격기. 플라즈마 5연발 뒤 빠져서 다시 접근",
                Tip = "경장갑(카빈 ×1.2). 방어 모듈이 플라즈마 탄을 막아 줌. 모함이 격침되면 모두 자폭" },
        };

        public static Entry Get(string code)
        {
            foreach (Entry e in Enemies) if (e.Code == code) return e;
            return default;
        }

        public static string EnemyDesc(string code)
        {
            Entry e = Get(code);
            return string.IsNullOrEmpty(e.Desc) ? "" : e.Desc + " · " + e.Tip;
        }

        public static EnemyDef Def(string code)
        {
            foreach (EnemyDef d in EnemyDefs.All) if (d.Code == code) return d;
            return code == EnemyDefs.Fighter.Code ? EnemyDefs.Fighter : null;
        }
    }
}
