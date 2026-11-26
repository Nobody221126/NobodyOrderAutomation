using NobodyOrderAutomation;
using System.Collections.Generic;

internal static class RetryPolicyTests
{
    internal static IReadOnlyList<TestCase> Cases { get; } = new TestCase[]
    {
        new("button creation retry starts promptly", RetryStartsPromptly),
        new("button creation retry backoff is bounded", RetryBackoffIsBounded),
        new("negative retry failures are treated as no failure", NegativeFailuresAreSafe),
    };

    private static void RetryStartsPromptly()
    {
        AssertEx.Equal(0f, ShipAllButtonRetryPolicy.GetDelaySeconds(0));
        AssertEx.Equal(0.5f, ShipAllButtonRetryPolicy.GetDelaySeconds(1));
        AssertEx.Equal(1f, ShipAllButtonRetryPolicy.GetDelaySeconds(2));
    }

    private static void RetryBackoffIsBounded()
    {
        AssertEx.Equal(2f, ShipAllButtonRetryPolicy.GetDelaySeconds(3));
        AssertEx.Equal(4f, ShipAllButtonRetryPolicy.GetDelaySeconds(4));
        AssertEx.Equal(5f, ShipAllButtonRetryPolicy.GetDelaySeconds(5));
        AssertEx.Equal(5f, ShipAllButtonRetryPolicy.GetDelaySeconds(20));
    }

    private static void NegativeFailuresAreSafe()
    {
        AssertEx.Equal(0f, ShipAllButtonRetryPolicy.GetDelaySeconds(-1));
    }
}
