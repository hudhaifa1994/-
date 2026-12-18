namespace MaN.Foundation.Core
{
    /// <summary>
    /// أداة تحقق خفيفة (Guard Clauses) لتقليل تكرار كود الفحص.
    /// تُستخدم في بداية الدوال العامة للتحقق من المدخلات.
    /// </summary>
    public static class Guard
    {
        public static T NotNull<T>(T value, string paramName) where T : class
        {
            if (value == null)
                throw new System.ArgumentNullException(paramName);
            return value;
        }

        public static string NotNullOrWhiteSpace(string value, string paramName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new System.ArgumentException("Value must not be null or whitespace.", paramName);
            return value;
        }

        public static float InRange(float value, float min, float max, string paramName)
        {
            if (float.IsNaN(value) || value < min || value > max)
                throw new System.ArgumentOutOfRangeException(paramName, value, $"Value must be in [{min}, {max}].");
            return value;
        }

        public static int InRange(int value, int min, int max, string paramName)
        {
            if (value < min || value > max)
                throw new System.ArgumentOutOfRangeException(paramName, value, $"Value must be in [{min}, {max}].");
            return value;
        }

        public static double Finite(double value, string paramName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new System.ArgumentOutOfRangeException(paramName, value, "Value must be finite.");
            return value;
        }
    }
}
