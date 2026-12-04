using UnityEditor;

namespace ProjectN.EditorTools
{
    // v047 플레이 중에 스크립트가 바뀌면(배포·저장) 그 자리에서 다시 컴파일하지 않고 플레이가 끝난 뒤에 컴파일함
    // (그 자리에서 다시 컴파일하면 private 필드·일반 클래스 참조가 전부 null이 되어 Shell·Station·Companion·OrbitCamera에서 NRE가 매 프레임 쏟아짐)
    // Preferences > General > Script Changes While Playing 과 같은 값 (0 다시 컴파일하고 계속, 1 끝난 뒤 컴파일, 2 멈추고 컴파일)
    [InitializeOnLoad]
    public static class PlayModeRecompile
    {
        private const string Key = "ScriptCompilationDuringPlay";

        static PlayModeRecompile()
        {
            if (EditorPrefs.GetInt(Key, 0) == 0) EditorPrefs.SetInt(Key, 1);
        }
    }
}
