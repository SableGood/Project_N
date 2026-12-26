namespace ProjectN
{
    // v190 저장 파일의 서명 열쇠. 진짜 열쇠는 SaveKey.Local.cs에 있고 GitHub에 올리지 않음 (.gitignore)
    //  - 그 파일이 없으면(다른 PC에서 새로 받음) 개발용 열쇠로 돌아감 → 진짜 열쇠로 만든 저장은 못 읽음 · 출시 빌드는 막음 (ProjectBuild)
    //  - 잃어버리면 지금까지의 저장을 모두 못 읽음 → 사본: Project_D\_backup_N\save_key
    public static partial class SaveKey
    {
        static partial void Local(ref byte[] k);
        private static byte[] key;
        public static bool IsDev { get { Get(); return dev; } }
        private static bool dev;
        public static byte[] Get()
        {
            if (key != null) return key;
            byte[] k = null;
            Local(ref k);
            dev = k == null || k.Length < 32;
            if (dev) k = System.Text.Encoding.ASCII.GetBytes("Project_N development save key 00");
            return key = k;
        }
    }
}
