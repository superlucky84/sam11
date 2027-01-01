namespace Sam11.Core
{
    /// <summary>이름의 받침에 맞는 조사를 붙인다.</summary>
    public static class Korean
    {
        public static string Object(string word) => word + (Final(word) > 0 ? "을" : "를");
        public static string Subject(string word) => word + (Final(word) > 0 ? "이" : "가");
        public static string Topic(string word) => word + (Final(word) > 0 ? "은" : "는");
        public static string Toward(string word) => word + (Final(word) > 0 && Final(word) != 8 ? "으로" : "로");

        private static int Final(string word)
        {
            char last = word.Length == 0 ? ' ' : word[word.Length - 1];
            return last >= '가' && last <= '힣' ? (last - '가') % 28 : 0;
        }
    }
}
