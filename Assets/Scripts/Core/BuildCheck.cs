using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v175 빌드 점검: 실행 파일에 꼭 들어가야 하는 셰이더와 기능 조합 ──
    //  재질을 모두 코드로 만들기 때문에 Unity는 무엇을 쓰는지 모름 → 빌드할 때 안 쓰는 줄 알고 뺌 (에디터에서는 멀쩡함)
    //  → 에디터 도구(Editor/ProjectBuild.cs)가 빌드 직전에 이 목록대로 견본 재질을 Resources/ShaderKeep 에 만들어 함께 넣음
    //  새 조합을 쓰면 여기에 더하거나, 에디터에서 한 번 플레이하면 저절로 ProjectSettings/ShaderCombos.txt 에 적힘
    public static class BuildCheck
    {
        public const string Lit = "Universal Render Pipeline/Lit", Unlit = "Universal Render Pipeline/Unlit", Particle = "Universal Render Pipeline/Particles/Unlit", Toon = "ProjectN/ToonLit";
        private const string Em = "_EMISSION", Cut = "_ALPHATEST_ON", Clear = "_SURFACE_TYPE_TRANSPARENT", NoEnv = "_ENVIRONMENTREFLECTIONS_OFF", Nrm = "_NORMALMAP", Occ = "_OCCLUSIONMAP";

        // 셰이더 → 함께 켜는 기능들
        public static readonly (string Shader, string[] Keys)[] Combos =
        {
            (Lit, new string[0]), (Lit, new[] { Em }), (Lit, new[] { Cut }), (Lit, new[] { Cut, Em }),
            (Lit, new[] { NoEnv }), (Lit, new[] { NoEnv, Nrm }), (Lit, new[] { NoEnv, Nrm, Occ }), (Lit, new[] { NoEnv, Occ }), (Lit, new[] { NoEnv, Em }),          // 트리톤 · 위성
            (Lit, new[] { Clear }), (Lit, new[] { Clear, Em }), (Lit, new[] { Clear, Cut }), (Lit, new[] { Clear, Cut, Em }),                                       // 비켜 보이는 함선 (ShipFade)
            (Unlit, new string[0]), (Unlit, new[] { Clear }), (Unlit, new[] { Cut }), (Unlit, new[] { Clear, Cut }),
            (Particle, new string[0]), (Particle, new[] { Clear }),
            (Toon, new string[0]), (Toon, new[] { Em }), (Toon, new[] { Cut }), (Toon, new[] { Cut, Em }),
        };
        // Resources/Shaders 에 있어 저절로 들어가는 것 (이름이 바뀌었는지만 봄)
        private static readonly string[] Others = { "ProjectN/FxGlow", "ProjectN/LineTex", "ProjectN/PS1Composite", "ProjectN/Planet", "ProjectN/PlanetClouds", "ProjectN/Atmosphere", "ProjectN/PlanetRing", "Sprites/Default" };

        public static string Key(string shader, IEnumerable<string> keys)
        {
            var l = new List<string>(keys);
            l.Sort(System.StringComparer.Ordinal);
            return shader + "|" + string.Join(" ", l);
        }

#if !UNITY_EDITOR
        // 실행 파일이 켜질 때 한 번: 빠진 셰이더가 있으면 기록(Player.log · 시험용 빌드는 화면)에 남김
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Report()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            const string input = "둘 다";
#else
            const string input = "새 것만 (화면 단추가 안 눌릴 수 있음)";
#endif
            Debug.Log($"[Project_N] {BuildInfo.Version} · {SystemInfo.graphicsDeviceName} · {SystemInfo.graphicsDeviceType} · {Screen.width}x{Screen.height} · 입력 {input}");
            var miss = new List<string>();
            foreach ((string s, string[] _) in Combos) if (!miss.Contains(s) && Shader.Find(s) == null) miss.Add(s);
            foreach (string s in Others) if (Shader.Find(s) == null) miss.Add(s);
            if (miss.Count > 0) Debug.LogError("[Project_N] 빌드에 빠진 셰이더: " + string.Join(", ", miss));
        }
#endif
    }
}
