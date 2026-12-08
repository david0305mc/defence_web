// Unity 밖에서 EditMode 테스트를 돌리기 위한 최소 NUnit 대체(오프라인 빌드용).
// Unity에서는 실제 NUnit(com.unity.test-framework)을 쓰며 이 파일은 포함되지 않는다.
// 테스트 코드는 여기 정의된 API만 사용한다.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TestFixtureAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    public delegate void TestDelegate();

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public static class Assert
    {
        private static void Fail(string what, string message) =>
            throw new AssertionException(string.IsNullOrEmpty(message) ? what : $"{message}: {what}");

        public static void Fail(string message) => throw new AssertionException(message);

        public static void AreEqual(object expected, object actual, string message = null)
        {
            if (expected is IConvertible && actual is IConvertible && IsNumber(expected) && IsNumber(actual))
            {
                if (Convert.ToDouble(expected) == Convert.ToDouble(actual)) return;
            }
            else if (Equals(expected, actual)) return;
            Fail($"expected <{expected}> but was <{actual}>", message);
        }

        public static void AreEqual(double expected, double actual, double delta, string message = null)
        {
            if (Math.Abs(expected - actual) <= delta || expected == actual) return;
            Fail($"expected <{expected}> ±{delta} but was <{actual}>", message);
        }

        public static void AreNotEqual(object expected, object actual, string message = null)
        {
            if (!Equals(expected, actual)) return;
            Fail($"expected not <{expected}>", message);
        }

        public static void AreSame(object expected, object actual, string message = null)
        {
            if (ReferenceEquals(expected, actual)) return;
            Fail("expected same instance", message);
        }

        public static void IsTrue(bool condition, string message = null) { if (!condition) Fail("expected true", message); }
        public static void IsFalse(bool condition, string message = null) { if (condition) Fail("expected false", message); }
        public static void IsNull(object value, string message = null) { if (value != null) Fail($"expected null but was <{value}>", message); }
        public static void IsNotNull(object value, string message = null) { if (value == null) Fail("expected not null", message); }
        public static void Greater(double a, double b, string message = null) { if (!(a > b)) Fail($"expected {a} > {b}", message); }
        public static void Less(double a, double b, string message = null) { if (!(a < b)) Fail($"expected {a} < {b}", message); }
        public static void GreaterOrEqual(double a, double b, string message = null) { if (!(a >= b)) Fail($"expected {a} >= {b}", message); }
        public static void LessOrEqual(double a, double b, string message = null) { if (!(a <= b)) Fail($"expected {a} <= {b}", message); }

        public static T Throws<T>(TestDelegate code, string message = null) where T : Exception
        {
            try { code(); }
            catch (T e) { return e; }
            catch (Exception e) { Fail($"expected {typeof(T).Name} but was {e.GetType().Name}", message); }
            Fail($"expected {typeof(T).Name}", message);
            return null;
        }

        private static bool IsNumber(object v) => v is sbyte || v is byte || v is short || v is ushort || v is int || v is uint || v is long || v is ulong || v is float || v is double || v is decimal;
    }

    public static class StringAssert
    {
        public static void Contains(string expected, string actual, string message = null)
        {
            if (actual != null && actual.Contains(expected)) return;
            Assert.Fail($"{message} expected string containing <{expected}> but was <{actual}>");
        }
    }

    public static class CollectionAssert
    {
        public static void AreEqual(IEnumerable expected, IEnumerable actual, string message = null)
        {
            var a = expected.Cast<object>().ToArray();
            var b = actual.Cast<object>().ToArray();
            if (a.Length != b.Length) Assert.Fail($"{message} length {a.Length} != {b.Length}");
            for (int i = 0; i < a.Length; i++) Assert.AreEqual(a[i], b[i], $"{message} [{i}]");
        }
    }
}

namespace DefenceWeb.SimParity
{
    using NUnit.Framework;

    public static class MiniTestRunner
    {
        public static int Run(string filter)
        {
            int passed = 0, failed = 0;
            var types = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => t.GetCustomAttribute<TestFixtureAttribute>() != null)
                .OrderBy(t => t.FullName);
            foreach (var type in types)
            {
                foreach (var method in type.GetMethods().Where(m => m.GetCustomAttribute<TestAttribute>() != null))
                {
                    string name = $"{type.Name}.{method.Name}";
                    if (filter != null && !name.Contains(filter)) continue;
                    try
                    {
                        method.Invoke(Activator.CreateInstance(type), null);
                        passed++;
                    }
                    catch (TargetInvocationException e)
                    {
                        failed++;
                        Console.WriteLine($"✗ {name}\n   {e.InnerException?.GetType().Name}: {e.InnerException?.Message}");
                        var trace = e.InnerException?.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("/Tests/"));
                        if (trace != null) Console.WriteLine("   " + trace.Trim());
                    }
                }
            }
            Console.WriteLine($"\n테스트 {passed + failed}개 중 통과 {passed}, 실패 {failed}");
            return failed == 0 ? 0 : 1;
        }
    }
}
