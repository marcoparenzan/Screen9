using QBSharp.Core.Diagnostics;
using QBSharp.Core.Hosting;
using QBSharp.StandardLibrary;

namespace QBSharp.Tests;

public sealed class MathLibraryTests
{
    private static async Task<object?> Evaluate(string expression)
    {
        var bindings = await new StandardLibraryHost(new StandardLibraryOptions { LoadConfiguration = false }).CreateBindingsAsync();
        object? captured = null;
        bindings.RegisterFunction("Capture", (_, args) => { captured = args[0]; return ValueTask.FromResult<object?>(null); });
        await using var session = new ScriptEngine().CreateSession(bindings);
        await session.ExecuteAsync(new ScriptSource($"Capture({expression})", "math.bas"), CancellationToken.None);
        return captured;
    }

    [Theory]
    [InlineData("Math.Pi()", Math.PI)]
    [InlineData("Math.Sqrt(2)", 1.4142135623730951)]
    [InlineData("Math.Hypot(3, 4)", 5.0)]
    [InlineData("Math.Log(8, 2)", 3.0)]
    [InlineData("Math.Sin(Math.Pi() / 2)", 1.0)]
    [InlineData("Math.Erf(1)", 0.8427007929497149)]
    [InlineData("Math.Erfc(1)", 0.1572992070502851)]
    [InlineData("Math.Gamma(5)", 24.0)]
    [InlineData("Math.LogGamma(5)", 3.1780538303479458)]
    [InlineData("Math.Round(2.5)", 2.0)]
    [InlineData("Math.Round(1.2345, 2)", 1.23)]
    [InlineData("Math.Max(3, 7)", 7.0)]
    public async Task Computes(string expression, double expected) =>
        Assert.Equal(expected, Assert.IsType<double>(await Evaluate(expression)), 12);

    [Theory]
    [InlineData("Math.Sqrt(-1)")]
    [InlineData("Math.Log(0)")]
    [InlineData("Math.Sqrt()")]
    [InlineData("Math.Sqrt(\"a\")")]
    [InlineData("Math.Round(1, 99)")]
    public async Task Rejects_invalid_calls(string expression) =>
        await Assert.ThrowsAsync<ScriptRuntimeException>(() => Evaluate(expression));
}
