using System;
using System.Collections.Generic;

internal readonly record struct TestCase(string Name, Action Body);

internal static class Program
{
    private static int Main()
    {
        List<TestCase> tests = new();
        tests.AddRange(BatchProcessorTests.Cases);
        tests.AddRange(ShipmentCommitterTests.Cases);
        tests.AddRange(LayoutTests.Cases);
        tests.AddRange(RetryPolicyTests.Cases);
        tests.AddRange(WarehouseViewRefresherTests.Cases);
        tests.AddRange(ButtonFeedbackTests.Cases);

        int failed = 0;
        foreach (TestCase test in tests)
        {
            try
            {
                test.Body();
                Console.WriteLine($"PASS: {test.Name}");
            }
            catch (Exception exception)
            {
                failed++;
                Console.Error.WriteLine($"FAIL: {test.Name}: {exception.Message}");
            }
        }

        Console.WriteLine($"RESULT: {tests.Count - failed}/{tests.Count} passed");
        return failed == 0 ? 0 : 1;
    }
}

internal static class AssertEx
{
    internal static void Equal<T>(T expected, T actual) where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"expected {expected}, got {actual}");
        }
    }

    internal static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
