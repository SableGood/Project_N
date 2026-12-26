using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectN.EditorTools
{
    // ── v175 실행 파일 만들기 (메뉴: Project_N / 빌드) ──
    //  Unity의 Build 단추로 만들어도 준비(셰이더 견본 · 화면 단추 입력)는 똑같이 됨 (BuildHooks)
    public static class ProjectBuild
    {
        private const string Scene = "Assets/Scenes/Graybox.unity", Root = "Builds";

        [MenuItem("Project_N/빌드/시험용 (오류를 화면에 표시)", priority = 100)]
        private static void Test() => Make(true);
        [MenuItem("Project_N/빌드/친구에게 줄 것 (zip까지)", priority = 101)]
        private static void Share() => Make(false);
        [MenuItem("Project_N/빌드/빌드 폴더 열기", priority = 120)]
        private static void Open() { Directory.CreateDirectory(Root); EditorUtility.RevealInFinder(Root); }

        private static void Make(bool dev)
        {
            const string T = "Project_N 빌드";
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog(T, "플레이를 멈춘 뒤 다시 눌러 주세요.", "확인"); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorUtility.DisplayDialog(T, "컴파일이 끝난 뒤 다시 눌러 주세요.", "확인"); return; }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64)) { EditorUtility.DisplayDialog(T, "Windows 빌드 모듈이 없습니다. Unity Hub → Installs → 이 버전의 Add modules 에서 설치해 주세요.", "확인"); return; }
            if (!dev && SaveKey.IsDev) { EditorUtility.DisplayDialog(T, "저장 파일 서명 열쇠(SaveKey.Local.cs)가 없습니다.\n이대로 나눠 주면 누구나 저장을 고칠 수 있습니다.\n_backup_N\\save_key 의 사본을 Assets\\Scripts\\Core 에 넣은 뒤 다시 눌러 주세요.", "확인"); return; }   // v190
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string name = "Project_N_" + BuildInfo.Version + (dev ? "_test" : ""), dir = Path.Combine(Root, name);
            BuildReport rep = null;
            string err = null;
            try
            {
                BuildPrep.Begin();
                rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Scene },   // 견본 씬(SampleScene)은 넣지 않음
                    locationPathName = Path.Combine(dir, "Project_N.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = dev ? BuildOptions.Development : BuildOptions.CompressWithLz4HC,
                });
            }
            catch (Exception e) { err = e.Message; Debug.LogException(e); }
            finally { BuildPrep.End(); }

            if (rep == null || rep.summary.result != BuildResult.Succeeded)
            {
                var sb = new StringBuilder(err ?? "");
                int n = 0;
                if (rep != null)
                    foreach (BuildStep s in rep.steps)
                        foreach (BuildStepMessage m in s.messages)
                            if ((m.type == LogType.Error || m.type == LogType.Exception) && n++ < 4) sb.Append("\n· ").Append(m.content.Length > 220 ? m.content.Substring(0, 220) + "…" : m.content);
                Debug.LogError($"[Project_N] 빌드 실패 ({(rep != null ? rep.summary.result.ToString() : "시작 못 함")}){sb}");
                EditorUtility.DisplayDialog(T, $"빌드하지 못했습니다. Console 창의 붉은 줄을 복사해 알려 주세요.\n{sb}", "확인");
                return;
            }
            string zip = null;
            if (!dev) try { zip = Pack(dir, name); } catch (Exception e) { Debug.LogWarning("[Project_N] zip은 만들지 못함 (폴더를 직접 압축하면 됨): " + e.Message); }
            string done = $"{name} · {rep.summary.totalSize / 1048576f:0} MB · {(int)rep.summary.totalTime.TotalMinutes}분 {rep.summary.totalTime.Seconds}초";
            Debug.Log("[Project_N] 빌드 완료: " + done);
            if (EditorUtility.DisplayDialog(T, "빌드 완료\n" + done + (zip != null ? "\n친구에게는 " + Path.GetFileName(zip) + " 을 보내면 됩니다." : ""), "폴더 열기", "닫기"))
                EditorUtility.RevealInFinder(zip ?? Path.Combine(dir, "Project_N.exe"));
        }

        // 폴더째 zip으로 (나눠 주지 않는 것 = 이름에 DoNotShip이 든 폴더는 뺌)
        private static string Pack(string dir, string name)
        {
            string zip = Path.Combine(Root, name + ".zip");
            if (File.Exists(zip)) File.Delete(zip);
            using (ZipArchive z = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(dir.Length + 1).Replace('\\', '/');
                    if (rel.Contains("DoNotShip") || rel.Contains("DontShip")) continue;
                    z.CreateEntryFromFile(f, name + "/" + rel);
                }
            return zip;
        }
    }

    // 빌드 앞뒤로 할 일: ① 셰이더 견본 ② 화면 단추 입력
    //  ② 게임 화면(OnGUI)의 단추·마우스는 에디터에서는 늘 되지만, 실행 파일에서는 Active Input Handling 이 'Both'여야 눌림 (Unity Input System 문서)
    //     → 빌드하는 동안만 Both로 바꿨다가 되돌림 (게임 코드는 여전히 새 Input System만 씀)
    public static class BuildPrep
    {
        private const string Key = "ProjectN_InputHandler", Prop = "activeInputHandler";
        private const int Both = 2;

        public static void Begin()
        {
            ShaderKeep.Write();
            GameIcon.Apply();   // v185
            SerializedProperty p = Handler(out SerializedObject so);
            if (p == null) { Debug.LogWarning("[Project_N] Active Input Handling 설정을 찾지 못함 → Project Settings > Player 에서 Both로 바꿔야 실행 파일의 단추가 눌림"); return; }
            if (p.intValue == Both) return;
            SessionState.SetInt(Key, p.intValue);
            p.intValue = Both;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void End()
        {
            int old = SessionState.GetInt(Key, -1);
            if (old < 0) return;
            SessionState.EraseInt(Key);
            SerializedProperty p = Handler(out SerializedObject so);
            if (p == null || p.intValue == old) return;
            p.intValue = old;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        public static bool Pending => SessionState.GetInt(Key, -1) >= 0;

        private static SerializedProperty Handler(out SerializedObject so)
        {
            so = null;
            PlayerSettings[] all = Resources.FindObjectsOfTypeAll<PlayerSettings>();
            if (all.Length == 0) return null;
            so = new SerializedObject(all[0]);
            return so.FindProperty(Prop);
        }
    }

    // Unity의 Build 단추 · Build And Run 으로 만들 때도
    public class BuildHooks : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) => BuildPrep.Begin();
        public void OnPostprocessBuild(BuildReport report) => BuildPrep.End();
    }

    // ── v185 PC 아이콘: Assets/Icon/icon_크기.png (v186 해왕성 앞 정거장 도트) ──
    //  바꾸려면 그림만 같은 이름으로 바꿔 넣고 다시 빌드 · 작은 크기(48 · 32 · 16)는 따로 그려 뭉개지지 않게
    public class GameIcon : AssetPostprocessor
    {
        private const string Dir = "Assets/Icon/";
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Dir, StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.GUI;
            t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.filterMode = FilterMode.Point;
            t.mipmapEnabled = false;
            t.alphaIsTransparency = true;
            t.isReadable = true;
            t.maxTextureSize = 1024;
        }

        [MenuItem("Project_N/빌드/아이콘 다시 넣기", priority = 122)]
        public static void Apply()
        {
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            var pics = new Texture2D[sizes.Length];
            int n = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                pics[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}icon_{sizes[i]}.png");
                if (pics[i] == null) pics[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "icon_256.png");
                if (pics[i] != null) n++;
            }
            if (n == 0) { Debug.LogWarning("[Project_N] 아이콘 그림이 없음: " + Dir); return; }
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, pics, IconKind.Application);
            Debug.Log($"[Project_N] 아이콘 {n}크기 준비됨");
        }
    }

    // 셰이더 견본 재질: BuildCheck.Combos + 플레이하며 알게 된 조합(ProjectSettings/ShaderCombos.txt)
    [InitializeOnLoad]
    public static class ShaderKeep
    {
        private const string Dir = "Assets/Resources/ShaderKeep", Seen = "ProjectSettings/ShaderCombos.txt";

        static ShaderKeep()
        {
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingPlayMode) Record(); };
            SceneManager.sceneUnloaded += _ => { if (Application.isPlaying) Record(); };
            EditorApplication.update += () => { if (BuildPrep.Pending && !BuildPipeline.isBuildingPlayer) BuildPrep.End(); };   // 빌드가 도중에 실패해도 되돌림
        }

        private static Dictionary<string, (string Shader, string[] Keys)> All()
        {
            var d = new Dictionary<string, (string, string[])>();
            foreach ((string s, string[] k) in BuildCheck.Combos) d[BuildCheck.Key(s, k)] = (s, k);
            if (File.Exists(Seen))
                foreach (string line in File.ReadAllLines(Seen))
                {
                    int i = line.IndexOf('|');
                    if (i > 0) d[line.Trim()] = (line.Substring(0, i), line.Substring(i + 1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                }
            return d;
        }

        [MenuItem("Project_N/빌드/셰이더 견본 다시 만들기", priority = 121)]
        public static void Write()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources/ShaderKeep")) AssetDatabase.CreateFolder("Assets/Resources", "ShaderKeep");
            var made = new List<(Material M, string[] Keys)>();
            foreach (KeyValuePair<string, (string Shader, string[] Keys)> c in All())
            {
                Shader sh = Shader.Find(c.Value.Shader);
                if (sh == null) { Debug.LogWarning("[Project_N] 셰이더를 찾지 못함: " + c.Value.Shader); continue; }
                string file = c.Value.Shader.Substring(c.Value.Shader.LastIndexOf('/') + 1);
                if (c.Value.Shader == BuildCheck.Particle) file = "ParticleUnlit";
                foreach (string k in c.Value.Keys) file += k.ToLowerInvariant();
                string path = $"{Dir}/{file}.mat";
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(sh);
                    Fill(m, c.Value.Keys);
                    AssetDatabase.CreateAsset(m, path);
                }
                made.Add((m, c.Value.Keys));
            }
            AssetDatabase.SaveAssets();
            // URP가 재질을 들여올 때 기능을 스스로 다시 정함 → 달라졌으면 한 번 더 맞춤
            int fix = 0;
            foreach ((Material m, string[] keys) in made)
            {
                if (Same(m, keys)) continue;
                Fill(m, keys);
                EditorUtility.SetDirty(m);
                fix++;
            }
            if (fix > 0) AssetDatabase.SaveAssets();
            foreach ((Material m, string[] keys) in made) if (!Same(m, keys)) Debug.LogWarning($"[Project_N] 셰이더 견본이 뜻대로 되지 않음: {m.name} = {string.Join(" ", m.shaderKeywords)}");
            Debug.Log($"[Project_N] 셰이더 견본 {made.Count}개 준비됨");
        }

        private static bool Same(Material m, string[] keys) => BuildCheck.Key("", m.shaderKeywords) == BuildCheck.Key("", keys);

        // 기능(keyword)과 어긋나지 않는 값도 함께 넣음 (URP가 값을 보고 기능을 다시 정하므로)
        private static void Fill(Material m, string[] keys)
        {
            bool On(string k) => Array.IndexOf(keys, k) >= 0;
            void F(string n, float v) { if (m.HasProperty(n)) m.SetFloat(n, v); }
            void Tex(string n, bool on) { if (m.HasProperty(n)) m.SetTexture(n, on ? Resources.Load<Texture2D>("Triton/triton_surface_normal") : null); }
            bool clear = On("_SURFACE_TYPE_TRANSPARENT"), glow = On("_EMISSION");
            F("_AlphaClip", On("_ALPHATEST_ON") ? 1f : 0f);
            F("_Surface", clear ? 1f : 0f);
            F("_SrcBlend", clear ? 5f : 1f);
            F("_DstBlend", clear ? 10f : 0f);
            F("_ZWrite", clear ? 0f : 1f);
            F("_EnvironmentReflections", On("_ENVIRONMENTREFLECTIONS_OFF") ? 0f : 1f);
            Tex("_BumpMap", On("_NORMALMAP"));
            Tex("_OcclusionMap", On("_OCCLUSIONMAP"));
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", glow ? Color.white : Color.black);
            m.globalIlluminationFlags = glow ? MaterialGlobalIlluminationFlags.None : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.shaderKeywords = keys;
        }

        // 플레이하는 동안 만든 재질 가운데 목록에 없는 조합을 적어 둠 (멀티 시험용 Player 2 창에서는 안 함)
        private static void Record()
        {
            if (Application.dataPath.Replace('\\', '/').Contains("/Library/VP/")) return;
            Dictionary<string, (string Shader, string[] Keys)> have = All();
            var add = new List<string>();
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || m.shader == null || EditorUtility.IsPersistent(m)) continue;
                string s = m.shader.name;
                bool ours = s.StartsWith("ProjectN/", StringComparison.Ordinal);
                if (!ours && s != BuildCheck.Lit && s != BuildCheck.Unlit && s != BuildCheck.Particle) continue;
                var keys = new List<string>();
                string[] known = m.shader.keywordSpace.keywordNames;
                foreach (string k in m.shaderKeywords) if (Array.IndexOf(known, k) >= 0) keys.Add(k);
                if (ours && keys.Count == 0) continue;
                string id = BuildCheck.Key(s, keys);
                if (have.ContainsKey(id)) continue;
                have[id] = (s, keys.ToArray());
                add.Add(id);
            }
            if (add.Count == 0) return;
            File.AppendAllLines(Seen, add);
            Debug.Log("[Project_N] 빌드에 넣을 셰이더 조합을 새로 적음: " + string.Join(" / ", add));
        }
    }
}
