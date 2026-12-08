using System.Globalization;
using CodeSharp;
using QBSharp.Core.Diagnostics;
using QBSharp.Core.Hosting;
using QBSharp.Core.Syntax;
using CsSeverity = global::CodeSharp.DiagnosticSeverity;
using CsSpan = global::CodeSharp.SourceSpan;
using CsPosition = global::CodeSharp.SourcePosition;
using CoreSeverity = QBSharp.Core.Diagnostics.DiagnosticSeverity;

namespace QBSharp.CodeSharp;

/// <summary>QBSharp (the modern AST dialect) as a CodeSharp language. <c>Print</c> is bound to <see cref="SessionOptions.Output"/>.</summary>
public sealed class QBSharpLanguage(ScriptEngineOptions? engineOptions = null) : ILanguage
{
    public string Id => "qbsharp";
    public string DisplayName => "QBSharp";
    public string Version { get; } = typeof(ScriptEngine).Assembly.GetName().Version?.ToString() ?? "0";
    public IReadOnlyList<string> FileExtensions { get; } = [".bas"];
    public LanguageCapabilities Capabilities => LanguageCapabilities.Check | LanguageCapabilities.Evaluate | LanguageCapabilities.Variables | LanguageCapabilities.Cancellation;
    public ILanguageSession CreateSession(SessionOptions? options = null) => new QBSharpLanguageSession(this, engineOptions, options ?? new());
}

internal sealed class QBSharpLanguageSession : ILanguageSession
{
    private readonly ScriptParser parser = new();
    private readonly IScriptSession session;

    public QBSharpLanguageSession(QBSharpLanguage language, ScriptEngineOptions? engineOptions, SessionOptions options)
    {
        Language = language;
        var bindings = new HostBindings();
        bindings.RegisterFunction("Print", (context, args) =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            (options.Output ?? Console.Out).WriteLine(string.Join(" ", args.Select(Format)));
            return ValueTask.FromResult<object?>(null);
        });
        foreach (var (name, value) in options.Variables ?? new Dictionary<string, object?>()) bindings.SetValue(name, value);
        session = new ScriptEngine(parser, engineOptions).CreateSession(bindings);
    }

    public ILanguage Language { get; }
    public IReadOnlyDictionary<string, object?> Variables => session.Variables;
    public void SetVariable(string name, object? value) => session.SetVariable(name, value);
    public ValueTask DisposeAsync() => session.DisposeAsync();

    public ValueTask<IReadOnlyList<Diagnostic>> CheckAsync(SourceText source, CancellationToken cancellationToken = default)
    {
        var result = parser.ParseScript(new ScriptSource(source.Text, source.FileName), cancellationToken);
        return ValueTask.FromResult<IReadOnlyList<Diagnostic>>(result.Diagnostics.Select(Map).ToList());
    }

    public async ValueTask<ExecutionResult> RunAsync(SourceText source, CancellationToken cancellationToken = default)
    {
        try { await session.ExecuteAsync(new ScriptSource(source.Text, source.FileName), cancellationToken).ConfigureAwait(false); return ExecutionResult.Ok(); }
        catch (Exception e) when (e is not OperationCanceledException) { return ExecutionResult.Failed(Map(e)); }
    }

    public async ValueTask<ExecutionResult> EvaluateAsync(SourceText expression, CancellationToken cancellationToken = default)
    {
        try { return ExecutionResult.Ok(await session.EvaluateAsync(new ScriptSource(expression.Text, expression.FileName), cancellationToken).ConfigureAwait(false)); }
        catch (Exception e) when (e is not OperationCanceledException) { return ExecutionResult.Failed(Map(e)); }
    }

    private static string Format(object? value) => value switch { null => "", string s => s, bool b => b ? "True" : "False", IFormattable f => f.ToString(null, CultureInfo.InvariantCulture), _ => value.ToString() ?? "" };

    private static Diagnostic Map(Exception exception) => exception is ScriptRuntimeException runtime
        ? Map(runtime.Diagnostic)
        : new Diagnostic("QBS-HOST", exception.Message);

    private static Diagnostic Map(ScriptDiagnostic d) => new(d.Code, d.Message,
        d.Severity == CoreSeverity.Warning ? CsSeverity.Warning : CsSeverity.Error,
        new CsSpan(d.Span.File, new CsPosition(d.Span.Start.Line, d.Span.Start.Column), new CsPosition(d.Span.Start.Line, d.Span.Start.Column + Math.Max(d.Span.Length, 0))));
}


