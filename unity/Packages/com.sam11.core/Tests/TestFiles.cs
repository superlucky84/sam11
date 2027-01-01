using System.IO;

namespace Sam11.Core.Tests
{
    /// <summary>명령줄과 Unity 어디서 돌려도 저장소의 파일을 찾는다.</summary>
    internal static class TestFiles
    {
        private static readonly string Root = FindRoot();

        public static string ReadData(string name) =>
            File.ReadAllText(Path.Combine(Root, "unity", "Assets", "StreamingAssets", "Data", name));

        public static JsonValue ReadGolden(string name) =>
            JsonValue.Parse(File.ReadAllText(Path.Combine(Root, "core-tests", "golden", name)));

        private static string FindRoot()
        {
            DirectoryInfo dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "core-tests", "golden"))) dir = dir.Parent;
            return dir?.FullName ?? throw new DirectoryNotFoundException("저장소의 core-tests/golden을 찾지 못했다");
        }
    }
}
