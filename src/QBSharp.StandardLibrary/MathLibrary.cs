using System.Globalization;
using MathemaSharp;
using MathemaSharp.Core;
using QBSharp.Core.Hosting;

namespace QBSharp.StandardLibrary;

/// <summary>The <c>Math</c> script namespace of the modern QBS dialect, computed by MathemaSharp.
/// Arguments are numbers, results are Double; a NaN or infinite result is an error, as for the <c>^</c> operator.
/// Constants are zero-argument functions (<c>Math.Pi()</c>) because library members are functions.
/// The QBasic dialect does not use this namespace.</summary>
internal static class MathLibrary
{
    public static StandardNamespace Create()
    {
        var group = new StandardNamespace();
        void Constant(string name, double value) => group.Add(name, (_, args) => Result(name, args, 0, () => value));
        void One(string name, Func<double, double> f) => group.Add(name, (_, args) => Result(name, args, 1, () => f(Number(args, 0))));
        void Two(string name, Func<double, double, double> f) => group.Add(name, (_, args) => Result(name, args, 2, () => f(Number(args, 0), Number(args, 1))));

        Constant("Pi", Math.PI); Constant("E", Math.E); Constant("Tau", Math.Tau);

        One("Sqrt", GenericMath.Sqrt); One("Cbrt", GenericMath.Cbrt); Two("Hypot", GenericMath.Hypot); Two("Pow", GenericMath.Pow);
        One("Exp", GenericMath.Exp); One("Expm1", GenericMath.ExpM1);
        One("Log10", GenericMath.Log10); One("Log2", GenericMath.Log2); One("Log1p", GenericMath.LogP1);
        group.Add("Log", (_, args) => args.Count == 2
            ? Result("Log", args, 2, () => GenericMath.Log(Number(args, 0), Number(args, 1)))
            : Result("Log", args, 1, () => GenericMath.Log(Number(args, 0))));

        One("Sin", GenericMath.Sin); One("Cos", GenericMath.Cos); One("Tan", GenericMath.Tan);
        One("Asin", GenericMath.Asin); One("Acos", GenericMath.Acos); One("Atan", GenericMath.Atan); Two("Atan2", GenericMath.Atan2);
        One("Sinh", GenericMath.Sinh); One("Cosh", GenericMath.Cosh); One("Tanh", GenericMath.Tanh);

        One("Erf", SpecialFunctions.Erf); One("Erfc", SpecialFunctions.Erfc);
        One("Gamma", SpecialFunctions.Gamma); One("LogGamma", SpecialFunctions.LogAbsGamma);

        One("Abs", Math.Abs); One("Floor", Math.Floor); One("Ceiling", Math.Ceiling); One("Truncate", Math.Truncate);
        One("Sign", x => Math.Sign(x)); Two("Min", Math.Min); Two("Max", Math.Max);
        // Halves go to the even neighbour, as in VB.NET.
        group.Add("Round", (_, args) => args.Count == 2
            ? Result("Round", args, 2, () => Math.Round(Number(args, 0), Digits(args, 1), MidpointRounding.ToEven))
            : Result("Round", args, 1, () => Math.Round(Number(args, 0), MidpointRounding.ToEven)));
        return group;
    }

    private static ValueTask<object?> Result(string name, IReadOnlyList<object?> args, int count, Func<double> compute)
    {
        if (args.Count != count) throw new ArgumentException($"Math.{name} expects {count} arguments.");
        double value = compute();
        if (!double.IsFinite(value)) throw new ArgumentException($"Math.{name}: the result is not a finite number.");
        return ValueTask.FromResult<object?>(value);
    }

    private static double Number(IReadOnlyList<object?> args, int i) => args[i] is byte or short or int or long or float or double or decimal
        ? Convert.ToDouble(args[i], CultureInfo.InvariantCulture)
        : throw new ArgumentException("Expected a numeric argument.");

    private static int Digits(IReadOnlyList<object?> args, int i)
    {
        double value = Number(args, i);
        return value is >= 0 and <= 15 && value == Math.Floor(value) ? (int)value : throw new ArgumentException("Expected 0..15 digits.");
    }
}
