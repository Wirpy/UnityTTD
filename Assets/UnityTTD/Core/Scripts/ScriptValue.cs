using System;
using System.Globalization;

namespace UnityTTD.Core
{
    /// <summary>A script's values are numbers and texts. True is 1 and false is 0.</summary>
    internal readonly struct ScriptValue
    {
        public readonly double Number;
        public readonly string Text;

        public ScriptValue(double number)
        {
            Number = number;
            Text = null;
        }

        public ScriptValue(string text)
        {
            Number = 0;
            Text = text ?? "";
        }

        public bool IsText => Text != null;
        public bool True => IsText ? Text.Length > 0 : Number != 0;

        public static implicit operator ScriptValue(double number) => new ScriptValue(number);
        public static implicit operator ScriptValue(string text) => new ScriptValue(text);
        public static implicit operator ScriptValue(bool flag) => new ScriptValue(flag ? 1 : 0);

        public override string ToString() => IsText ? Text : Number.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Something wrong in a script. The message says on which line.</summary>
    public sealed class ScriptException : Exception
    {
        public ScriptException(int line, string what) : base($"Line {line}: {what}")
        {
        }
    }
}
