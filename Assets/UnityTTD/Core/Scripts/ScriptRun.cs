using System;
using System.Collections.Generic;

namespace UnityTTD.Core
{
    public sealed partial class Script
    {
        private abstract class Node
        {
            public int Line;
        }

        private sealed class Block { public readonly List<Node> Statements = new List<Node>(); }
        private sealed class Literal : Node { public ScriptValue Value; }
        private sealed class Variable : Node { public string Name; }
        private sealed class Unary : Node { public string Operator; public Node Inner; }
        private sealed class Binary : Node { public string Operator; public Node Left, Right; }
        private sealed class Call : Node { public string Name; public List<Node> Arguments = new List<Node>(); }
        private sealed class Assign : Node { public string Name; public bool Local; public Node Value; }
        private sealed class If : Node { public readonly List<(Node, Block)> Branches = new List<(Node, Block)>(); public Block Else; }
        private sealed class While : Node { public Node Condition; public Block Body; }
        private sealed class For : Node { public string Name; public Node From, To; public Block Body; }
        private sealed class Break : Node { }
        private sealed class Return : Node { public Node Value; }

        /// <summary>The functions the game gives to scripts, with the fewest and most values each takes.</summary>
        internal static readonly Dictionary<string, (int, int)> Builtins = new Dictionary<string, (int, int)>
        {
            { "abs", (1, 1) }, { "floor", (1, 1) }, { "min", (2, 2) }, { "max", (2, 2) }, { "random", (1, 1) },
            { "year", (0, 0) }, { "month", (0, 0) }, { "day", (0, 0) },
            { "map_size", (0, 0) }, { "tile", (2, 2) }, { "flat", (2, 2) }, { "distance", (4, 4) },
            { "me", (0, 0) }, { "companies", (0, 0) }, { "company_name", (1, 1) }, { "money", (0, 1) }, { "loan", (0, 1) },
            { "income", (0, 1) }, { "vehicles", (0, 1) }, { "stations", (0, 1) }, { "last_vehicle", (0, 0) },
            { "towns", (0, 0) }, { "town_name", (1, 1) }, { "town_x", (1, 1) }, { "town_y", (1, 1) }, { "town_houses", (1, 1) },
            { "industries", (0, 0) }, { "industry_kind", (1, 1) }, { "industry_x", (1, 1) }, { "industry_y", (1, 1) },
            { "news", (1, 1) }, { "give", (2, 2) }, { "add_goal", (2, 3) }, { "goal_met", (1, 1) },
            { "build_cargo_route", (0, 0) }, { "build_bus_route", (0, 0) }, { "add_vehicle", (0, 0) },
            { "borrow", (0, 0) }, { "repay", (0, 0) }, { "command", (1, 12) }, { "error", (0, 0) },
        };

        /// <summary>What a running script reaches the game through.</summary>
        internal interface IHost
        {
            /// <summary>One of the functions in Builtins. Charges "run" extra for slow ones.</summary>
            ScriptValue Call(string name, ScriptValue[] arguments, Run run, int line);
        }

        /// <summary>One handling of one event.</summary>
        internal sealed class Run
        {
            private const int MostSteps = 200000;
            private const int DeepestCall = 40;
            private const int DeepestEvaluation = 400;
            private const int MostVariables = 200;
            private const int LongestText = 500;

            private readonly Script script;
            private readonly IDictionary<string, ScriptValue> globals;
            private readonly IHost host;
            private int steps, calls, evaluating;
            private bool breaking, returning;
            private ScriptValue returned;

            public Run(Script script, IDictionary<string, ScriptValue> globals, IHost host)
            {
                this.script = script;
                this.globals = globals;
                this.host = host;
            }

            /// <summary>Runs the setup statements or an event, if the script has it.</summary>
            /// <exception cref="ScriptException">Something went wrong part of the way.</exception>
            public void Setup() => Execute(script.setup, new Dictionary<string, ScriptValue>());

            public void Event(string name)
            {
                if (!script.handlers.TryGetValue(name, out var block)) return;
                returning = breaking = false;
                Execute(block, new Dictionary<string, ScriptValue>());
            }

            public void Spend(int amount, int line)
            {
                steps += amount;
                if (steps > MostSteps) throw new ScriptException(line, "The script did too much at once.");
            }

            private void Execute(Block block, Dictionary<string, ScriptValue> locals)
            {
                foreach (var node in block.Statements)
                {
                    if (returning || breaking) return;
                    Statement(node, locals);
                }
            }

            private void Statement(Node node, Dictionary<string, ScriptValue> locals)
            {
                Spend(1, node.Line);
                switch (node)
                {
                    case Assign assign:
                        var value = assign.Value == null ? new ScriptValue(0) : Value(assign.Value, locals);
                        if (assign.Local || locals.ContainsKey(assign.Name)) locals[assign.Name] = value;
                        else
                        {
                            if (globals.Count >= MostVariables && !globals.ContainsKey(assign.Name)) throw new ScriptException(node.Line, "Too many variables.");
                            globals[assign.Name] = value;
                        }
                        break;
                    case Call call:
                        Value(call, locals);
                        break;
                    case If branches:
                        foreach (var (condition, body) in branches.Branches)
                        {
                            if (!Value(condition, locals).True) continue;
                            Execute(body, locals);
                            return;
                        }
                        if (branches.Else != null) Execute(branches.Else, locals);
                        break;
                    case While loop:
                        while (!returning && Value(loop.Condition, locals).True)
                        {
                            Spend(1, node.Line);
                            Execute(loop.Body, locals);
                            if (!breaking) continue;
                            breaking = false;
                            break;
                        }
                        break;
                    case For loop:
                        double to = Number(loop.To, locals);
                        for (double i = Number(loop.From, locals); i <= to && !returning; i++)
                        {
                            Spend(1, node.Line);
                            locals[loop.Name] = i;
                            Execute(loop.Body, locals);
                            if (!breaking) continue;
                            breaking = false;
                            break;
                        }
                        break;
                    case Break _:
                        breaking = true;
                        break;
                    case Return result:
                        returned = result.Value == null ? new ScriptValue(0) : Value(result.Value, locals);
                        returning = true;
                        break;
                }
            }

            private double Number(Node node, Dictionary<string, ScriptValue> locals)
            {
                var value = Value(node, locals);
                if (value.IsText) throw new ScriptException(node.Line, "A number is needed here, not a text.");
                return value.Number;
            }

            private ScriptValue Value(Node node, Dictionary<string, ScriptValue> locals)
            {
                Spend(1, node.Line);
                if (++evaluating > DeepestEvaluation) throw new ScriptException(node.Line, "This goes too deep.");
                var result = Evaluate(node, locals);
                evaluating--;
                return result;
            }

            private ScriptValue Evaluate(Node node, Dictionary<string, ScriptValue> locals)
            {
                switch (node)
                {
                    case Literal literal:
                        return literal.Value;
                    case Variable variable:
                        if (locals.TryGetValue(variable.Name, out var value) || globals.TryGetValue(variable.Name, out value)) return value;
                        throw new ScriptException(node.Line, $"\"{variable.Name}\" has no value yet.");
                    case Unary unary:
                        if (unary.Operator == "not") return !Value(unary.Inner, locals).True;
                        return -Number(unary.Inner, locals);
                    case Binary binary:
                        return Combine(binary, locals);
                    case Call call:
                        var arguments = new ScriptValue[call.Arguments.Count];
                        for (int i = 0; i < arguments.Length; i++) arguments[i] = Value(call.Arguments[i], locals);
                        return script.functions.TryGetValue(call.Name, out var function)
                            ? Invoke(function, arguments, node.Line)
                            : host.Call(call.Name, arguments, this, node.Line);
                    default:
                        throw new ScriptException(node.Line, "This has no value.");
                }
            }

            private ScriptValue Invoke(Function function, ScriptValue[] arguments, int line)
            {
                if (++calls > DeepestCall) throw new ScriptException(line, "Functions call each other too deeply.");
                var locals = new Dictionary<string, ScriptValue>();
                for (int i = 0; i < arguments.Length; i++) locals[function.Parameters[i]] = arguments[i];
                bool wasBreaking = breaking;
                returned = 0;
                Execute(function.Body, locals);
                var result = returned;
                returning = false;
                breaking = wasBreaking;
                calls--;
                return result;
            }

            private ScriptValue Combine(Binary binary, Dictionary<string, ScriptValue> locals)
            {
                var left = Value(binary.Left, locals);
                if (binary.Operator == "and") return left.True && Value(binary.Right, locals).True;
                if (binary.Operator == "or") return left.True || Value(binary.Right, locals).True;
                var right = Value(binary.Right, locals);

                if (binary.Operator == "==" || binary.Operator == "!=")
                {
                    bool same = left.IsText == right.IsText && (left.IsText ? left.Text == right.Text : left.Number == right.Number);
                    return same == (binary.Operator == "==");
                }
                if (binary.Operator == "+" && (left.IsText || right.IsText))
                {
                    var joined = left.ToString() + right;
                    return joined.Length > LongestText ? joined.Substring(0, LongestText) : joined;
                }
                if (left.IsText || right.IsText) throw new ScriptException(binary.Line, $"\"{binary.Operator}\" needs numbers.");

                double a = left.Number, b = right.Number, result;
                switch (binary.Operator)
                {
                    case "<": return a < b;
                    case ">": return a > b;
                    case "<=": return a <= b;
                    case ">=": return a >= b;
                    case "+": result = a + b; break;
                    case "-": result = a - b; break;
                    case "*": result = a * b; break;
                    default:
                        if (b == 0) throw new ScriptException(binary.Line, "Divided by nothing.");
                        result = binary.Operator == "/" ? a / b : a - Math.Floor(a / b) * b;
                        break;
                }
                // A save cannot hold numbers without end.
                if (double.IsNaN(result) || Math.Abs(result) > 1e15) throw new ScriptException(binary.Line, "That number is too large.");
                return result;
            }
        }
    }
}
