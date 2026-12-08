using CodeSharp;
using QBSharp.CodeSharp;

namespace QBSharp.Tests;

/// <summary>The CodeSharp contract checks, run against QBSharp. Other languages' adapters should run the same checks.</summary>
public sealed class CodeSharpAdapterTests
{
    private static readonly QBSharpLanguage Language = new();

    private static (ILanguageSession Session, StringWriter Output) Start(SessionOptions? options = null)
    {
        var output = new StringWriter();
        return (Language.CreateSession((options ?? new()) with { Output = output }), output);
    }

    [Fact]
    public void Describes_itself_and_is_found_by_the_registry()
    {
        var registry = new LanguageRegistry().Register(Language);
        Assert.True(registry.TryGetByFile("samples/hello.bas", out var found));
        Assert.Same(Language, found);
        Assert.Equal("qbsharp", found.Id);
        Assert.Equal(LanguageCapabilities.Check | LanguageCapabilities.Evaluate | LanguageCapabilities.Variables | LanguageCapabilities.Cancellation, found.Capabilities);
    }

    [Fact]
    public async Task Print_goes_to_the_session_output()
    {
        var (session, output) = Start();
        await using var _ = session;
        var result = await session.RunAsync(new SourceText("""
            Dim name As String = "QBSharp"
            Print("Hello, " & name, 42, True)
            """, "hello.bas"));
        Assert.True(result.Success);
        Assert.Equal("Hello, QBSharp 42 True" + Environment.NewLine, output.ToString());
    }

    [Fact]
    public async Task State_survives_between_runs_but_not_between_sessions()
    {
        var (first, _) = Start(); var (second, _) = Start();
        await using var _1 = first; await using var _2 = second;
        Assert.True((await first.RunAsync("Dim x = 20")).Success);
        Assert.True((await first.RunAsync("x = x + 1")).Success);
        Assert.Equal(21, (await first.EvaluateAsync("x")).Value);
        Assert.False((await second.EvaluateAsync("x")).Success);
    }

    [Fact]
    public async Task Variables_can_be_seeded_read_and_set()
    {
        var (session, _) = Start(new SessionOptions { Variables = new Dictionary<string, object?> { ["seed"] = 5 } });
        await using var _ = session;
        Assert.Equal(10, (await session.EvaluateAsync("seed * 2")).Value);
        session.SetVariable("later", 7);
        Assert.Equal(7, session.Variables["later"]);
        Assert.Equal(8, (await session.EvaluateAsync("later + 1")).Value);
    }

    [Fact]
    public async Task Syntax_errors_come_back_as_diagnostics_with_a_position()
    {
        var (session, _) = Start();
        await using var _ = session;
        var diagnostics = await session.CheckAsync(new SourceText("Dim ok = 1\nDim = ", "broken.bas"));
        var error = Assert.Single(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.NotNull(error.Span);
        Assert.Equal("broken.bas", error.Span!.FileName);
        Assert.Equal(2, error.Span.Start.Line);

        var run = await session.RunAsync(new SourceText("Dim ok = 1\nDim = ", "broken.bas"));
        Assert.False(run.Success);
        Assert.Equal(2, run.Diagnostics[0].Span!.Start.Line);
        Assert.Throws<LanguageException>(() => run.ThrowIfFailed());
    }

    [Fact]
    public async Task A_clean_source_checks_without_running()
    {
        var (session, output) = Start();
        await using var _ = session;
        Assert.Empty(await session.CheckAsync("Print(\"not run\")"));
        Assert.Equal("", output.ToString());
    }

    [Fact]
    public async Task Runtime_errors_are_results_not_exceptions_and_the_session_stays_usable()
    {
        var (session, _) = Start();
        await using var _ = session;
        var result = await session.RunAsync(new SourceText("Dim a = 1\nDim b = missing + 1", "run.bas"));
        Assert.False(result.Success);
        Assert.Equal(2, result.Diagnostics[0].Span!.Start.Line);
        Assert.Equal(1, (await session.EvaluateAsync("a")).Value);
    }

    [Fact]
    public async Task Cancellation_throws()
    {
        var (session, _) = Start();
        await using var _ = session;
        using var cts = new CancellationTokenSource(); cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await session.RunAsync("Print(1)", cts.Token));
    }

    [Fact]
    public async Task RunCapturing_returns_the_output()
    {
        Assert.Equal("1 2" + Environment.NewLine, await Language.RunCapturingAsync("Print(1, 2)"));
        await Assert.ThrowsAsync<LanguageException>(async () => await Language.RunCapturingAsync("Dim = "));
    }
}
