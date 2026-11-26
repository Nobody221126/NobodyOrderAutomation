using NobodyOrderAutomation;
using System.Collections.Generic;

internal static class LayoutTests
{
    internal static IReadOnlyList<TestCase> Cases { get; } = new TestCase[]
    {
        new("Ship All button is placed left of Quit without overlap", ShipAllButtonIsPlacedLeftOfQuit),
        new("Ship All button dimensions reject invalid native geometry", ShipAllButtonDimensionsRejectInvalidGeometry),
    };

    private static void ShipAllButtonIsPlacedLeftOfQuit()
    {
        const float sourceX = -8f;
        const float width = 262f;
        const float gap = 24f;
        float shipAllX = ShipAllButtonLayout.ComputeLeftAnchoredX(sourceX, width, gap);

        AssertEx.Equal(-294f, shipAllX);
        AssertEx.True(sourceX - shipAllX >= width + gap, "Ship All must remain a full button width plus the requested gap left of Quit");
        AssertEx.Equal(-270f, ShipAllButtonLayout.ComputeLeftAnchoredX(sourceX, -width, -gap));
    }

    private static void ShipAllButtonDimensionsRejectInvalidGeometry()
    {
        AssertEx.Equal(262f, ShipAllButtonLayout.ResolveDimension(262f, 150f));
        AssertEx.Equal(262f, ShipAllButtonLayout.ResolveDimension(-262f, 150f));
        AssertEx.Equal(150f, ShipAllButtonLayout.ResolveDimension(0f, 150f));
        AssertEx.Equal(150f, ShipAllButtonLayout.ResolveDimension(float.PositiveInfinity, 150f));
        AssertEx.Equal(150f, ShipAllButtonLayout.ResolveDimension(float.NaN, 150f));
    }
}
