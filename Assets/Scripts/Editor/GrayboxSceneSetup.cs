using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectN.EditorTools
{
    // Assets/Scenes/Graybox.unity 가 없으면 한 번 자동으로 만들고 엶 (GrayboxGame 하나만 들어 있는 빈 씬)
    // 메뉴: Project_N / 그레이박스 씬 만들기
    [InitializeOnLoad]
    public static class GrayboxSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/Graybox.unity";
        private const string TriedKey = "ProjectN_GrayboxAutoTried";

        static GrayboxSceneSetup()
        {
            EditorApplication.delayCall += AutoCreate;
        }

        private static void AutoCreate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(ScenePath)) return;
            if (SessionState.GetBool(TriedKey, false)) return;
            SessionState.SetBool(TriedKey, true);
            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.Log("[Project_N] 지금 씬에 저장 안 된 변경이 있어 그레이박스 씬을 자동으로 만들지 않았습니다. 메뉴 Project_N > 그레이박스 씬 만들기를 눌러 주세요.");
                return;
            }
            Create();
        }

        [MenuItem("Project_N/그레이박스 씬 만들기")]
        public static void CreateFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Create();
        }

        private static void Create()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("GrayboxGame").AddComponent<GrayboxGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[Project_N] 그레이박스 씬을 만들었습니다: " + ScenePath + " (재생하면 정거장·플레이어·데브리가 코드로 만들어짐)");
        }
    }
}
