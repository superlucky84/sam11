using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>이름의 받침에 맞는 조사를 붙인다.</summary>
    public static class Korean
    {
        public static string Object(string word) => word + (Final(word) > 0 ? "을" : "를");
        public static string Subject(string word) => word + (Final(word) > 0 ? "이" : "가");
        public static string With(string word) => word + (Final(word) > 0 ? "과" : "와");
        public static string Topic(string word) => word + (Final(word) > 0 ? "은" : "는");
        public static string Toward(string word) => word + (Final(word) > 0 && Final(word) != 8 ? "으로" : "로");

        /// <summary>"나루나 역참"처럼 여럿 가운데 하나</summary>
        public static string Or(IEnumerable<string> words) => words.Aggregate((a, b) => a + (Final(a) > 0 ? "이나 " : "나 ") + b);

        private static int Final(string word)
        {
            char last = word.Length == 0 ? ' ' : word[word.Length - 1];
            // 숫자는 읽는 소리를 따른다 (0은 십·백·천·만의 받침).
            if (last >= '0' && last <= '9') return new[] { 21, 8, 0, 16, 0, 0, 1, 8, 8, 0 }[last - '0'];
            return last >= '가' && last <= '힣' ? (last - '가') % 28 : 0;
        }
    }
}
