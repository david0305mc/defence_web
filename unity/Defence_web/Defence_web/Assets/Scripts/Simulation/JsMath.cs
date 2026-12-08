using System;

namespace DefenceWeb.Simulation
{
    /// <summary>
    /// JavaScript 숫자 연산과 같은 결과를 내기 위한 도우미.
    /// 웹 버전(kingdom/dist)과 동일한 시뮬레이션 결과를 유지하려고 사용한다.
    /// </summary>
    public static class JsMath
    {
        public const double MaxSafeInteger = 9007199254740991d;

        /// <summary>JS Math.round: 가장 가까운 정수, .5는 +무한대 방향.</summary>
        public static double Round(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return x;
            double c = Math.Ceiling(x);
            return c - 0.5 > x ? c - 1 : c;
        }

        /// <summary>JS Math.round 결과를 정수 셀 좌표로 사용할 때.</summary>
        public static int RoundToInt(double x) => (int)Round(x);

        /// <summary>V8 Math.hypot(두 인자)와 같은 Kahan 합산 구현.</summary>
        public static double Hypot(double a, double b)
        {
            if (double.IsInfinity(a) || double.IsInfinity(b)) return double.PositiveInfinity;
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            a = Math.Abs(a);
            b = Math.Abs(b);
            double max = a > b ? a : b;
            if (max == 0) return 0;
            double sum = 0, compensation = 0;
            double n = a / max;
            double summand = n * n - compensation;
            double preliminary = sum + summand;
            compensation = (preliminary - sum) - summand;
            sum = preliminary;
            n = b / max;
            summand = n * n - compensation;
            preliminary = sum + summand;
            sum = preliminary;
            return Math.Sqrt(sum) * max;
        }

        /// <summary>JS Number.isInteger.</summary>
        public static bool IsInteger(double x) => !double.IsNaN(x) && !double.IsInfinity(x) && Math.Floor(x) == x;

        public static bool IsFinite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
    }

    /// <summary>
    /// JS Float32Array와 같은 저장 방식: float로 저장하고 double로 읽는다.
    /// 계산은 항상 double로 이루어져 웹 버전과 반올림 결과가 같다.
    /// </summary>
    public sealed class Float32Buffer
    {
        private readonly float[] _values;

        public Float32Buffer(int length) { _values = new float[length]; }

        public int Length => _values.Length;

        public double this[int index]
        {
            get => _values[index];
            set => _values[index] = (float)value;
        }

        public void Fill(double value)
        {
            float v = (float)value;
            for (int i = 0; i < _values.Length; i++) _values[i] = v;
        }

        public float[] Raw => _values;
    }

    /// <summary>JS 기본 난수 함수 대체. 0 이상 1 미만.</summary>
    public delegate double RandomSource();

    public static class RandomSources
    {
        public static RandomSource FromSystem(Random random) => random.NextDouble;

        public static RandomSource Constant(double value) => () => value;

        /// <summary>웹 benchmark.js의 seededRandom(mulberry32)과 같은 수열.</summary>
        public static RandomSource Seeded(uint seed)
        {
            uint state = seed;
            return () =>
            {
                unchecked
                {
                    state = state + 0x6D2B79F5u;
                    uint t = state;
                    t = (t ^ (t >> 15)) * (t | 1u);
                    t ^= t + (t ^ (t >> 7)) * (t | 61u);
                    return (t ^ (t >> 14)) / 4294967296d;
                }
            };
        }
    }
}
