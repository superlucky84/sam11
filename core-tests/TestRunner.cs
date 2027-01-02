using System;
using System.Collections;
using System.Linq;
using System.Reflection;

// Unity의 시험 창에서는 진짜 NUnit을 쓴다. 명령줄에서는 꾸러미를 받지 않으려고 쓰는 만큼만 흉내 낸다.
namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public static class Assert
    {
        public static void AreEqual(object expected, object actual, string message = null)
        {
            bool equal = expected is IEnumerable a && actual is IEnumerable b && !(expected is string)
                ? a.Cast<object>().SequenceEqual(b.Cast<object>())
                : Equals(expected, actual);
            if (!equal) Fail($"기대: {expected ?? "null"}\n      실제: {actual ?? "null"}", message);
        }

        public static void IsTrue(bool value, string message = null) => AreEqual(true, value, message);
        public static void IsFalse(bool value, string message = null) => AreEqual(false, value, message);
        public static void IsNull(object value, string message = null) => AreEqual(null, value, message);

        public static void IsNotNull(object value, string message = null)
        {
            if (value == null) Fail("null이 아니어야 한다", message);
        }

        public static T Throws<T>(Action action, string message = null) where T : Exception
        {
            try
            {
                action();
            }
            catch (Exception e) when (e.GetType() == typeof(T))
            {
                return (T)e;
            }
            Fail($"{typeof(T).Name}이(가) 나야 한다", message);
            return null;
        }

        private static void Fail(string detail, string message) =>
            throw new AssertionException(message == null ? detail : $"{message}: {detail}");
    }

    public static class StringAssert
    {
        public static void Contains(string expected, string actual) =>
            Assert.IsTrue(actual != null && actual.Contains(expected), $"'{expected}'이(가) 들어 있어야 한다: {actual}");
    }
}

internal static class TestRunner
{
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "balance")
        {
            Balance.Report(args.Length > 1 ? int.Parse(args[1]) : 200, args.Length > 2 ? args[2] : "");
            return 0;
        }
        if (args.Length > 0 && args[0] == "world")
        {
            int Number(int at, int usual) => args.Length > at ? int.Parse(args[at]) : usual;
            World.Report(Number(1, 10), Number(2, 108), (uint)Number(3, 1), args.Contains("idle"));
            return 0;
        }
        if (args.Length > 1 && args[0] == "watch")
        {
            Watch.Run(args[1], args.Length > 2 ? uint.Parse(args[2]) : 1);
            return 0;
        }
        int passed = 0, failed = 0;
        foreach (MethodInfo test in Assembly.GetExecutingAssembly().GetTypes().OrderBy(t => t.FullName)
                     .SelectMany(t => t.GetMethods())
                     .Where(m => m.GetCustomAttribute<NUnit.Framework.TestAttribute>() != null))
        {
            try
            {
                test.Invoke(Activator.CreateInstance(test.DeclaringType), null);
                passed++;
            }
            catch (TargetInvocationException e)
            {
                failed++;
                Console.WriteLine($"실패 {test.DeclaringType.Name}.{test.Name}\n      {e.InnerException}");
            }
        }
        Console.WriteLine($"통과 {passed} · 실패 {failed}");
        return failed == 0 && passed > 0 ? 0 : 1;
    }
}
