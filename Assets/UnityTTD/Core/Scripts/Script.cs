using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>
    /// A script for a computer player or a scenario, read into a tree. The language is our own and
    /// small: numbers and texts, "if", "while", "for", functions and events. It can reach nothing
    /// but the functions the game gives it, and each event has a limited amount of work, so a
    /// script can neither touch the computer nor hang the game. See docs/SCRIPTS.md.
    /// </summary>
    public sealed partial class Script
    {
        public const int LongestSource = 64 * 1024;
        private const int DeepestNesting = 60;

        public static readonly string[] Events = { "start", "day", "month", "year" };

        private readonly Dictionary<string, Block> handlers = new Dictionary<string, Block>();
        private readonly Dictionary<string, Function> functions = new Dictionary<string, Function>();
        /// <summary>Statements outside any event, run once before "start".</summary>
        private readonly Block setup = new Block();

        private sealed class Function
        {
            public List<string> Parameters = new List<string>();
            public Block Body;
        }

        private Script()
        {
        }

        /// <summary>Why the text is not a script, or null if it is one.</summary>
        public static string Problem(string source)
        {
            try
            {
                Parse(source);
                return null;
            }
            catch (ScriptException error)
            {
                return error.Message;
            }
        }

        /// <exception cref="ScriptException">It is not a script.</exception>
        public static Script Parse(string source)
        {
            var script = new Script();
            new Parser(source ?? "", script).Program();
            return script;
        }

        private readonly struct Token
        {
            public readonly char Kind; // n number, t text, w word, s symbol, e end
            public readonly string Value;
            public readonly int Line;

            public Token(char kind, string value, int line)
            {
                Kind = kind;
                Value = value;
                Line = line;
            }
        }

        private static List<Token> Split(string source)
        {
            if (source.Length > LongestSource) throw new ScriptException(1, "The script is too long.");
            var tokens = new List<Token>();
            int line = 1, i = 0;
            while (i < source.Length)
            {
                char c = source[i];
                int start = i;
                if (c == '\n') line++;
                if (char.IsWhiteSpace(c) || c == '\uFEFF') i++;
                else if (c == '#')
                {
                    while (i < source.Length && source[i] != '\n') i++;
                }
                else if (char.IsLetter(c) || c == '_')
                {
                    while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_')) i++;
                    tokens.Add(new Token('w', source.Substring(start, i - start), line));
                }
                else if (c >= '0' && c <= '9')
                {
                    while (i < source.Length && (source[i] >= '0' && source[i] <= '9' || source[i] == '.')) i++;
                    tokens.Add(new Token('n', source.Substring(start, i - start), line));
                }
                else if (c == '"')
                {
                    var text = new StringBuilder();
                    for (i++; i < source.Length && source[i] != '"'; i++)
                    {
                        if (source[i] == '\n') throw new ScriptException(line, "A text is not closed.");
                        if (source[i] == '\\' && i + 1 < source.Length) i++;
                        text.Append(source[i]);
                    }
                    if (i >= source.Length) throw new ScriptException(line, "A text is not closed.");
                    i++;
                    tokens.Add(new Token('t', text.ToString(), line));
                }
                else
                {
                    var two = i + 1 < source.Length ? source.Substring(i, 2) : "";
                    var symbol = two == "==" || two == "!=" || two == "<=" || two == ">=" ? two : c.ToString();
                    if (symbol.Length == 1 && "=<>+-*/%(),".IndexOf(c) < 0) throw new ScriptException(line, $"\"{c}\" means nothing here.");
                    i += symbol.Length;
                    tokens.Add(new Token('s', symbol, line));
                }
            }
            tokens.Add(new Token('e', "the end", line));
            return tokens;
        }

        private sealed class Parser
        {
            private static readonly HashSet<string> Reserved = new HashSet<string>
            {
                "on", "def", "end", "if", "then", "elseif", "else", "while", "do", "for", "return", "break", "local", "and", "or", "not", "true", "false",
            };

            private readonly Script script;
            private readonly List<Token> tokens;
            private readonly List<Call> calls = new List<Call>();
            private int at, depth;

            public Parser(string source, Script script)
            {
                this.script = script;
                tokens = Split(source);
            }

            private Token Next => tokens[at];
            private Token Take() => tokens[at < tokens.Count - 1 ? at++ : at];
            private bool Is(string value) => (Next.Kind == 'w' || Next.Kind == 's') && Next.Value == value;

            private bool Accept(string value)
            {
                if (!Is(value)) return false;
                Take();
                return true;
            }

            private void Expect(string value)
            {
                if (!Accept(value)) throw new ScriptException(Next.Line, $"Expected \"{value}\" before \"{Next.Value}\".");
            }

            private string Name()
            {
                var token = Take();
                if (token.Kind != 'w' || Reserved.Contains(token.Value)) throw new ScriptException(token.Line, $"Expected a name, not \"{token.Value}\".");
                return token.Value;
            }

            private void Deeper()
            {
                if (++depth > DeepestNesting) throw new ScriptException(Next.Line, "This is nested too deeply.");
            }

            public void Program()
            {
                while (Next.Kind != 'e')
                {
                    if (Accept("on"))
                    {
                        int line = Next.Line;
                        var name = Name();
                        if (Array.IndexOf(Events, name) < 0) throw new ScriptException(line, $"There is no event \"{name}\". There are: {string.Join(", ", Events)}.");
                        if (script.handlers.ContainsKey(name)) throw new ScriptException(line, $"\"on {name}\" is there twice.");
                        script.handlers.Add(name, BlockToEnd());
                    }
                    else if (Accept("def"))
                    {
                        int line = Next.Line;
                        var name = Name();
                        if (script.functions.ContainsKey(name) || Script.Builtins.ContainsKey(name)) throw new ScriptException(line, $"\"{name}\" is taken.");
                        var function = new Function();
                        Expect("(");
                        while (!Accept(")"))
                        {
                            function.Parameters.Add(Name());
                            if (!Is(")")) Expect(",");
                        }
                        script.functions.Add(name, function);
                        function.Body = BlockToEnd();
                    }
                    else script.setup.Statements.Add(Statement());
                }
                foreach (var call in calls)
                {
                    int least, most;
                    if (script.functions.TryGetValue(call.Name, out var function)) least = most = function.Parameters.Count;
                    else if (Script.Builtins.TryGetValue(call.Name, out var builtin)) (least, most) = builtin;
                    else throw new ScriptException(call.Line, $"There is no function \"{call.Name}\".");
                    if (call.Arguments.Count < least || call.Arguments.Count > most)
                    {
                        throw new ScriptException(call.Line, $"\"{call.Name}\" takes {(least == most ? least.ToString() : least + " to " + most)} values.");
                    }
                }
            }

            private Block BlockToEnd()
            {
                var block = Block();
                Expect("end");
                return block;
            }

            private Block Block()
            {
                Deeper();
                var block = new Block();
                while (!Is("end") && !Is("else") && !Is("elseif") && Next.Kind != 'e') block.Statements.Add(Statement());
                depth--;
                return block;
            }

            private Node Statement()
            {
                int line = Next.Line;
                if (Accept("if"))
                {
                    var branches = new If { Line = line };
                    do
                    {
                        var condition = Expression();
                        Expect("then");
                        branches.Branches.Add((condition, Block()));
                    }
                    while (Accept("elseif"));
                    if (Accept("else")) branches.Else = Block();
                    Expect("end");
                    return branches;
                }
                if (Accept("while"))
                {
                    var condition = Expression();
                    Expect("do");
                    return new While { Line = line, Condition = condition, Body = BlockToEnd() };
                }
                if (Accept("for"))
                {
                    var loop = new For { Line = line, Name = Name() };
                    Expect("=");
                    loop.From = Expression();
                    Expect(",");
                    loop.To = Expression();
                    Accept("do");
                    loop.Body = BlockToEnd();
                    return loop;
                }
                if (Accept("break")) return new Break { Line = line };
                if (Accept("return"))
                {
                    var result = new Return { Line = line };
                    if (Next.Line == line && !Is("end") && !Is("else") && !Is("elseif")) result.Value = Expression();
                    return result;
                }
                bool local = Accept("local");
                var name = Name();
                if (!local && Is("(")) return CallTo(name, line);
                var assign = new Assign { Line = line, Name = name, Local = local };
                if (Accept("=")) assign.Value = Expression();
                else if (!local) throw new ScriptException(line, $"Expected \"=\" or \"(\" after \"{name}\".");
                return assign;
            }

            private Call CallTo(string name, int line)
            {
                var call = new Call { Line = line, Name = name };
                Expect("(");
                while (!Accept(")"))
                {
                    call.Arguments.Add(Expression());
                    if (!Is(")")) Expect(",");
                }
                calls.Add(call);
                return call;
            }

            private Node Expression()
            {
                Deeper();
                var result = Or();
                depth--;
                return result;
            }

            private Node Or()
            {
                var left = And();
                while (Is("or")) left = new Binary { Line = Next.Line, Operator = Take().Value, Left = left, Right = And() };
                return left;
            }

            private Node And()
            {
                var left = Not();
                while (Is("and")) left = new Binary { Line = Next.Line, Operator = Take().Value, Left = left, Right = Not() };
                return left;
            }

            private Node Not()
            {
                if (!Is("not")) return Comparison();
                int line = Take().Line;
                Deeper();
                var inner = Not();
                depth--;
                return new Unary { Line = line, Operator = "not", Inner = inner };
            }

            private Node Comparison()
            {
                var left = Sum();
                if (Is("==") || Is("!=") || Is("<") || Is(">") || Is("<=") || Is(">="))
                {
                    return new Binary { Line = Next.Line, Operator = Take().Value, Left = left, Right = Sum() };
                }
                return left;
            }

            private Node Sum()
            {
                var left = Product();
                while (Is("+") || Is("-")) left = new Binary { Line = Next.Line, Operator = Take().Value, Left = left, Right = Product() };
                return left;
            }

            private Node Product()
            {
                var left = Single();
                while (Is("*") || Is("/") || Is("%")) left = new Binary { Line = Next.Line, Operator = Take().Value, Left = left, Right = Single() };
                return left;
            }

            private Node Single()
            {
                var token = Take();
                if (token.Kind == 'n')
                {
                    if (!double.TryParse(token.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) || number > 1e15)
                    {
                        throw new ScriptException(token.Line, $"\"{token.Value}\" is not a number that can be used.");
                    }
                    return new Literal { Line = token.Line, Value = number };
                }
                if (token.Kind == 't') return new Literal { Line = token.Line, Value = token.Value };
                if (token.Value == "true" || token.Value == "false") return new Literal { Line = token.Line, Value = token.Value == "true" };
                if (token.Value == "-")
                {
                    Deeper();
                    var inner = Single();
                    depth--;
                    return new Unary { Line = token.Line, Operator = "-", Inner = inner };
                }
                if (token.Value == "(")
                {
                    var inner = Expression();
                    Expect(")");
                    return inner;
                }
                if (token.Kind != 'w' || Reserved.Contains(token.Value)) throw new ScriptException(token.Line, $"Expected a value, not \"{token.Value}\".");
                if (Is("(")) return CallTo(token.Value, token.Line);
                return new Variable { Line = token.Line, Name = token.Value };
            }
        }
    }
}
