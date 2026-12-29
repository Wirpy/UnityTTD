using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityTTD.Core
{
    /// <summary>
    /// Scripts running in a game: a scenario's, and those that play computer companies. They are
    /// part of the game's settings, so they are saved with it and sent to everyone who joins, and
    /// run the same on every computer.
    /// </summary>
    public partial class Simulation
    {
        private const int MostNewsAtOnce = 5;

        private sealed class ScriptInstance : Script.IHost
        {
            /// <summary>The company it plays, or Nobody for the scenario's.</summary>
            public int Company;
            public Script Script;
            public readonly SortedDictionary<string, ScriptValue> Variables = new SortedDictionary<string, ScriptValue>(StringComparer.Ordinal);
            public GameRandom Random;
            /// <summary>It went wrong once and does not run again.</summary>
            public bool Failed;
            public Simulation Game;
            private int news;
            public string LastError = "";

            public void Handle(params string[] events)
            {
                if (Failed || (Company != Nobody && Game.companies[Company].Closed)) return;
                var before = Game.acting;
                Game.acting = Game.companies[Math.Max(0, Company)];
                try
                {
                    var run = new Script.Run(Script, Variables, this);
                    foreach (var name in events)
                    {
                        news = 0;
                        if (name == null) run.Setup();
                        else run.Event(name);
                    }
                }
                catch (ScriptException error)
                {
                    Failed = true;
                    var whose = Company == Nobody ? "The scenario's script" : $"The script of {Game.companies[Company].Name}";
                    Game.Post(NewsKind.Advice, $"{whose} stopped. {error.Message}");
                }
                finally
                {
                    Game.acting = before;
                }
            }

            public ScriptValue Call(string name, ScriptValue[] a, Script.Run run, int line)
            {
                double Number(int i) => a[i].IsText ? throw new ScriptException(line, $"\"{name}\" needs a number there.") : a[i].Number;
                int Whole(int i) => (int)Math.Max(-1e9, Math.Min(1e9, Math.Floor(Number(i))));
                int Index(int i, int count) => Whole(i) >= 0 && Whole(i) < count ? Whole(i) : throw new ScriptException(line, $"\"{name}\" was given {a[i]}, but there are {count}.");
                TileCoord Tile(int i)
                {
                    var tile = new TileCoord(Whole(i), Whole(i + 1));
                    return Game.Map.Contains(tile) ? tile : throw new ScriptException(line, $"({tile.X}, {tile.Y}) is outside the map.");
                }
                // Companies are numbered from 1, as they are on screen.
                int Owner() => a.Length > 0 ? Index0(0) : Company != Nobody ? Company : 0;
                int Index0(int i) => Whole(i) >= 1 && Whole(i) <= Game.companies.Count ? Whole(i) - 1 : throw new ScriptException(line, $"There is no company {a[i]}.");
                void Player()
                {
                    if (Company == Nobody) throw new ScriptException(line, $"Only a computer player's script can use \"{name}\".");
                }
                void Scenario()
                {
                    if (Company != Nobody) throw new ScriptException(line, $"Only a scenario's script can use \"{name}\".");
                }
                IReadOnlyList<Industry> Industries() => Game.Cargo.Industries;

                switch (name)
                {
                    case "abs": return Math.Abs(Number(0));
                    case "floor": return Math.Floor(Number(0));
                    case "min": return Math.Min(Number(0), Number(1));
                    case "max": return Math.Max(Number(0), Number(1));
                    case "random": return Whole(0) > 0 ? Random.Next(Whole(0)) : 0;
                    case "year": return Game.Calendar.Date.Year;
                    case "month": return Game.Calendar.Date.Month;
                    case "day": return Game.Calendar.Date.Day;
                    case "map_size": return Math.Max(Game.Map.Width, Game.Map.Height);
                    case "tile": return Game.Map[Tile(0)].ToString().ToLowerInvariant();
                    case "flat": return Game.Map.IsFlat(Tile(0));
                    case "distance": return Math.Abs(Number(0) - Number(2)) + Math.Abs(Number(1) - Number(3));
                    case "me": return Company + 1;
                    case "companies": return Game.companies.Count;
                    case "company_name": return Game.companies[Index0(0)].Name;
                    case "money": return Math.Floor(Game.companies[Owner()].Money);
                    case "loan": return Math.Floor(Game.companies[Owner()].Loan);
                    case "income": return Math.Floor(Game.companies[Owner()].ThisYear[FinanceCategory.TransportIncome]);
                    case "vehicles":
                    {
                        int owner = Owner();
                        run.Spend(20, line);
                        return Game.RoadVehicles.Count(v => v.Owner == owner) + Game.trains.Count(t => t.Owner == owner)
                            + Game.ships.Count(s => s.Owner == owner) + Game.aircraft.Count(p => p.Owner == owner);
                    }
                    case "stations":
                    {
                        int owner = Owner();
                        run.Spend(20, line);
                        return Game.truckStops.Count(s => s.Owner == owner) + Game.Stations.Count(s => s.Owner == owner);
                    }
                    case "last_vehicle":
                    {
                        Player();
                        run.Spend(20, line);
                        int last = 0;
                        foreach (var v in Game.RoadVehicles) if (v.Owner == Company) last = Math.Max(last, v.Id);
                        foreach (var t in Game.trains) if (t.Owner == Company) last = Math.Max(last, t.Id);
                        return last;
                    }
                    case "towns": return Game.Towns.Count;
                    case "town_name": return Game.Towns[Index(0, Game.Towns.Count)].Name;
                    case "town_x": return Game.Towns[Index(0, Game.Towns.Count)].Centre.X;
                    case "town_y": return Game.Towns[Index(0, Game.Towns.Count)].Centre.Y;
                    case "town_houses": return Game.Towns[Index(0, Game.Towns.Count)].Houses;
                    case "industries": return Industries().Count;
                    case "industry_kind": return Industries()[Index(0, Industries().Count)].Type.id;
                    case "industry_x": return Industries()[Index(0, Industries().Count)].Tile.X;
                    case "industry_y": return Industries()[Index(0, Industries().Count)].Tile.Y;
                    case "news":
                    {
                        if (news++ >= MostNewsAtOnce) return false;
                        var text = a[0].ToString();
                        Game.Post(NewsKind.Advice, text.Length > 200 ? text.Substring(0, 200) : text);
                        return true;
                    }
                    case "give":
                    {
                        Scenario();
                        var company = Game.companies[Index0(0)];
                        double amount = Math.Max(-1e9, Math.Min(1e9, Math.Floor(Number(1))));
                        if (amount >= 0) company.Earn(amount, FinanceCategory.Other);
                        else company.Spend(-amount, FinanceCategory.Other);
                        return true;
                    }
                    case "add_goal":
                    {
                        Scenario();
                        var goal = new Goal { kind = a[0].ToString(), target = Whole(1), beforeYear = a.Length > 2 ? Whole(2) : 0 };
                        if (!Goal.Kinds.Contains(goal.kind)) throw new ScriptException(line, $"A goal is one of: {string.Join(", ", Goal.Kinds)}.");
                        return Game.AddGoalInPlay(goal);
                    }
                    case "goal_met":
                        return Game.GoalStateOf(Index(0, Game.Settings.goals.Length)) == GoalState.Met;
                    case "build_cargo_route":
                        Player();
                        run.Spend(90000, line);
                        return Game.BuildCargoRoute();
                    case "build_bus_route":
                    {
                        Player();
                        run.Spend(90000, line);
                        int before = Game.buses.Count;
                        Game.BuildBusRoute();
                        return Game.buses.Count > before;
                    }
                    case "add_vehicle":
                        Player();
                        run.Spend(1000, line);
                        return Game.AddTruckWhereNeeded();
                    case "borrow":
                        Player();
                        return Game.Borrow().Ok;
                    case "repay":
                        Player();
                        return Game.Repay().Ok;
                    case "command":
                        Player();
                        run.Spend(2000, line);
                        return Do(a, line);
                    case "error": return LastError;
                    default: throw new ScriptException(line, $"There is no function \"{name}\".");
                }
            }

            /// <summary>Does anything a player can, as this script's company.</summary>
            private ScriptValue Do(ScriptValue[] a, int line)
            {
                var wanted = a[0].ToString();
                if (!Command.Types.TryGetValue(wanted + "Command", out var type) || !ScriptsMayUse(type))
                {
                    throw new ScriptException(line, $"There is no command \"{wanted}\" for scripts.");
                }
                var command = (Command)Activator.CreateInstance(type);
                int at = 1;
                double Number()
                {
                    if (at >= a.Length || a[at].IsText) throw new ScriptException(line, $"\"{wanted}\" needs a number as value {at}.");
                    return a[at++].Number;
                }
                foreach (var field in FieldsInOrder(type))
                {
                    // Values left off at the end keep their usual ones.
                    if (at >= a.Length) break;
                    var kind = field.FieldType;
                    if (kind == typeof(TileCoord))
                    {
                        int x = (int)Number();
                        field.SetValue(command, new TileCoord(x, (int)Number()));
                    }
                    else if (kind == typeof(int)) field.SetValue(command, (int)Number());
                    else if (kind == typeof(bool)) field.SetValue(command, a[at++].True);
                    else if (kind == typeof(string)) field.SetValue(command, a[at++].ToString());
                    else if (kind.IsEnum)
                    {
                        var text = a[at++].ToString();
                        var match = Array.Find(Enum.GetNames(kind), n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
                        if (match == null) throw new ScriptException(line, $"\"{text}\" is not one of: {string.Join(", ", Enum.GetNames(kind))}.");
                        field.SetValue(command, Enum.Parse(kind, match));
                    }
                    else throw new ScriptException(line, $"Scripts cannot give \"{wanted}\" its {field.Name}.");
                }
                if (at < a.Length) throw new ScriptException(line, $"\"{wanted}\" was given too many values.");

                command.Company = Company;
                var result = Game.Execute(command);
                Game.acting = Game.companies[Company];
                LastError = result.Error ?? "";
                return result.Ok;
            }
        }

        private static bool ScriptsMayUse(Type command) =>
            !command.Name.StartsWith("Edit", StringComparison.Ordinal) && !command.Name.StartsWith("Sandbox", StringComparison.Ordinal) && command != typeof(FoundCompanyCommand) && command != typeof(SetRuleCommand);

        /// <summary>A command's values, those of the class it builds on first.</summary>
        private static IEnumerable<FieldInfo> FieldsInOrder(Type type)
        {
            if (type == typeof(Command)) yield break;
            foreach (var field in FieldsInOrder(type.BaseType)) yield return field;
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)) yield return field;
        }

        private readonly List<ScriptInstance> scripts = new List<ScriptInstance>();

        /// <summary>Whether a computer company is played by a script instead of the game.</summary>
        private bool Scripted(int company) => scripts.Exists(s => s.Company == company);

        /// <summary>A script ready to run for a company, or Nobody. Null if it cannot be read.</summary>
        private ScriptInstance NewScript(string source, int company)
        {
            try
            {
                return new ScriptInstance
                {
                    Company = company,
                    Script = Script.Parse(source),
                    Random = new GameRandom(unchecked(Settings.seed * 157 + 41 + company)),
                    Game = this,
                };
            }
            catch (ScriptException)
            {
                return null;
            }
        }

        /// <summary>The script that plays this computer company, as they take turns. Null if none does.</summary>
        private ScriptInstance NewPlayerScript(Company company)
        {
            var players = Settings.aiScripts ?? new string[0];
            if (players.Length == 0 || !company.Computer) return null;
            int turn = companies.Count(c => c.Computer && c.Id < company.Id);
            return NewScript(players[turn % players.Length], company.Id);
        }

        /// <summary>The script for each part of the game that has one. A broken one is left out.</summary>
        private IEnumerable<ScriptInstance> NewScripts()
        {
            foreach (var source in Settings.gameScripts ?? new string[0])
            {
                var instance = NewScript(source, Nobody);
                if (instance != null) yield return instance;
            }
            foreach (var company in companies)
            {
                var instance = NewPlayerScript(company);
                if (instance != null) yield return instance;
            }
        }

        /// <summary>Gives a computer company that starts during the game its script.</summary>
        private void StartScript(Company company)
        {
            // One that takes a closed company's place starts afresh.
            scripts.RemoveAll(s => s.Company == company.Id);
            var script = NewPlayerScript(company);
            if (script == null) return;
            scripts.Add(script);
            script.Handle(null, "start");
        }

        private void StartScripts()
        {
            scripts.Clear();
            if (Editing) return;
            scripts.AddRange(NewScripts());
            foreach (var script in scripts) script.Handle(null, "start");
        }

        private void StepScriptDay()
        {
            foreach (var script in scripts)
            {
                if (Calendar.EconomyDate.Day != 1) script.Handle("day");
                else if (Calendar.EconomyDate.Month != 1) script.Handle("day", "month");
                else script.Handle("day", "month", "year");
            }
        }

        /// <summary>A goal set while the game runs, as a scenario's script can.</summary>
        private bool AddGoalInPlay(Goal goal)
        {
            if (Settings.goals.Length >= MaxGoals || goal.target <= 0) return false;
            Settings.goals = Settings.goals.Concat(new[] { goal }).ToArray();
            Array.Resize(ref goalStates, Settings.goals.Length);
            return true;
        }

        private void ScriptsToSave(SaveNode node)
        {
            node.SetNodes("scripts", scripts, script =>
            {
                var saved = new SaveNode();
                saved.Set("company", script.Company);
                saved.Set("random", unchecked((long)script.Random.State));
                saved.Set("failed", script.Failed);
                saved.Set("lastError", script.LastError);
                saved.SetList("variables", script.Variables, pair => new List<object>
                {
                    pair.Key, pair.Value.IsText ? (object)pair.Value.Text : pair.Value.Number,
                });
                return saved;
            });
        }

        private void RestoreScripts(SaveNode node)
        {
            if (Editing) return;
            var made = NewScripts().ToList();
            foreach (var saved in node.GetNodes("scripts"))
            {
                int company = saved.GetInt("company");
                // Scenario scripts come first and in order, so each takes the next of its company's.
                var script = made.Find(s => s.Company == company);
                if (script == null) continue;
                made.Remove(script);
                script.Random.State = unchecked((ulong)saved.GetLong("random"));
                script.Failed = saved.GetBool("failed");
                if (saved.Has("lastError")) script.LastError = saved.GetString("lastError");
                foreach (List<object> pair in saved.GetList("variables"))
                {
                    script.Variables[(string)pair[0]] = pair[1] is string text ? new ScriptValue(text) : new ScriptValue(Convert.ToDouble(pair[1]));
                }
                scripts.Add(script);
            }
        }
    }
}
