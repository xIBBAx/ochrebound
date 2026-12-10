// Test-harness stand-ins for the few UnityEngine calls the engine-free tests make (logging, a trig helper).
namespace UnityEngine
{
    public static class Debug { public static void LogWarning(object m) => System.Console.WriteLine("warn: " + m); public static void Log(object m) => System.Console.WriteLine(m); }
    public static class Mathf { public const float Rad2Deg = 57.29578f; public static float Atan2(float y, float x) => (float)System.Math.Atan2(y, x); }
}
