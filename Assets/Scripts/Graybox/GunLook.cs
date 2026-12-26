using UnityEngine;

namespace ProjectN
{
    // ── v213 총을 만든 곳 셋 (사용자 12-26) — 조준점 · 총 HUD · 무기 목록이 같이 씀 ──
    //  민수·작업용 = 흰색 · 하늘색 · 주황 / 군용 실탄 = 건메탈 / 경쟁 기업 = 슬레이트 그레이 · 크림슨
    //  (v210의 '모델 바꾸기' 스위치는 없앰: 새 총 아홉은 이제 WeaponDefs에 따로 있음 · 파일 이름만 그대로)
    public static class GunFamilies
    {
        public static readonly GunFamily[] Order = { GunFamily.Civil, GunFamily.Army, GunFamily.Corp };
        public static string Name(GunFamily f) => f == GunFamily.Civil ? "민수 · 작업용" : f == GunFamily.Army ? "군용 실탄" : f == GunFamily.Corp ? "경쟁 기업" : "기본 화기";

        public static readonly Color Sky = new Color(0.5f, 0.78f, 0.96f), White = new Color(0.93f, 0.94f, 0.92f), Orange = new Color(1f, 0.5f, 0.16f);
        public static readonly Color Metal = new Color(0.36f, 0.385f, 0.41f), Steel = new Color(0.8f, 0.82f, 0.82f), Holo = new Color(1f, 0.36f, 0.24f);
        public static readonly Color Slate = new Color(0.2f, 0.225f, 0.27f), Crimson = new Color(0.86f, 0.2f, 0.2f), Amber = new Color(1f, 0.56f, 0.18f);

        // 조준점 바탕색
        public static Color Aim(GunFamily f) => f == GunFamily.Civil ? Sky : f == GunFamily.Army ? Steel : Amber;

        // 목록: 그 계열의 무기 번호들 (None = 예전 모델 그대로인 열) · v224 Basic = 모델을 새로 만든 처음 여섯 (새 화기 탭의 '기본 화기' 묶음)
        private static int[][] lists;
        public static int[] List(GunFamily f)
        {
            if (lists == null)
            {
                lists = new int[5][];
                for (int k = 0; k < 5; k++)
                {
                    var l = new System.Collections.Generic.List<int>();
                    for (int i = 0; i < WeaponDefs.All.Length; i++) if ((WeaponDefs.All[i].Remade ? 4 : (int)WeaponDefs.All[i].Family) == k) l.Add(i);
                    lists[k] = l.ToArray();
                }
            }
            return lists[(int)f];
        }
        public static int[] Basic { get { List(GunFamily.None); return lists[4]; } }
        public static bool IsNew(WeaponDef w) => w.Family != GunFamily.None || w.Remade;
        public static int NewCount => Basic.Length + List(GunFamily.Civil).Length + List(GunFamily.Army).Length + List(GunFamily.Corp).Length;
    }
}
