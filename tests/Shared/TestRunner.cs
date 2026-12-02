// SPDX-License-Identifier: GPL-3.0-or-later
namespace AdaptiveOS.Testing;

/// <summary>Dependency-free test harness shared by the test programs (restore runs offline).</summary>
internal sealed class TestRunner
{
    private int passed, failed;

    internal void Check(string name, Action test)
    {
        try { test(); Console.WriteLine($"PASS {name}"); passed++; }
        catch (Exception e) { Console.Error.WriteLine($"FAIL {name} - {e.Message}"); failed++; }
    }

    internal static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"Expected {expected}, got {actual}");
    }

    internal static void True(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    internal static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}");
    }

    internal int Finish()
    {
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
