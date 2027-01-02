using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// The list of models to buy, as in OpenTTD: pictures, sorting, a filter by cargo and by name,
    /// and the figures of the one picked. Opened from a depot it buys into it; opened from a list
    /// of vehicles it only shows what there is.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>Anything on sale, with the figures that lists are sorted by.</summary>
        private sealed class Model
        {
            public VehicleKind Kind;
            /// <summary>The name in the settings, or for a wagon "wagon" and its cargo.</summary>
            public string Name;
            public string Shown;
            public bool Wagon;
            /// <summary>What it carries: null for nothing, empty for people.</summary>
            public string Cargo;
            public int Picture, Year, Price, Running, Power, Weight, Capacity, Mail, Reliability = -1;
            public float Kmh;
            public CraftType Craft;
        }

        /// <summary>What a buying window shows and has picked.</summary>
        private sealed class ShopState
        {
            public DepotKind Kind;
            /// <summary>Where it buys into, or null if it only shows what there is.</summary>
            public TileCoord? Depot;
            public List<Model> Models = new List<Model>();
            public string Picked;
            public bool ShowHidden;
            /// <summary>Only models for this cargo: null for all, empty for people.</summary>
            public string OnlyCargo;
            /// <summary>What a ship, aircraft or goods truck is fitted for.</summary>
            public string FitFor;
            /// <summary>The train bought here last, which new wagons join while it can take them.</summary>
            public int Train;
            public bool Renaming;
            public string NewName = "";
        }

        private static readonly string[] ShopSorts =
            { "Introduced", "Name", "Cost", "Speed", "Power", "Running cost", "Capacity", "Reliability", "Power for its running cost" };

        private void OpenShop(DepotKind kind, TileCoord? depot)
        {
            Open(Window.Buy, Subject.Depot, depot ?? default, depot.HasValue ? 0 : 1 + (int)kind);
            var opened = Find(Window.Buy, Subject.Depot, depot ?? default, depot.HasValue ? 0 : 1 + (int)kind);
            if (opened != null && opened.Shop == null) opened.Shop = new ShopState { Kind = kind, Depot = depot };
        }

        /// <summary>Everything this company can buy today in such a depot.</summary>
        private List<Model> ModelsOnSale(ShopState shop)
        {
            var settings = simulation.Settings;
            var models = new List<Model>();
            string key = null;
            if (shop.Kind == DepotKind.Rail)
            {
                RailType? rail = shop.Depot.HasValue ? simulation.Map.RailTypeAt(shop.Depot.Value) : (RailType?)null;
                foreach (var engine in settings.engines)
                {
                    if (!simulation.CanBuy(engine, localCompany) || (rail.HasValue && !RailTypes.Runs(engine.railType, rail.Value))) continue;
                    models.Add(new Model
                    {
                        Kind = VehicleKind.Train, Name = engine.name, Picture = WorldView.EngineModel(engine.name), Year = engine.year, Price = engine.price,
                        Running = engine.runningCostPerYear, Power = engine.power, Weight = engine.weight, Kmh = engine.tilesPerSecond * Units.KmhPerTilePerSecond,
                        Capacity = engine.passengers, Mail = engine.mail, Cargo = engine.passengers > 0 ? "" : null, Reliability = simulation.ReliabilityOf(engine),
                    });
                }
                var cargoes = new List<string> { "" };
                foreach (var cargo in simulation.Cargo.Content.cargo) cargoes.Add(cargo.id);
                foreach (var id in cargoes)
                {
                    models.Add(new Model
                    {
                        Kind = VehicleKind.Train, Wagon = true, Name = "wagon " + id, Cargo = id, Picture = WorldView.WagonNumber(id),
                        Shown = id == "" ? T("Passenger carriage") : $"{simulation.Cargo.Content.Cargo(id).name} {T("wagon")}",
                        Price = id == "" ? settings.carriagePrice : simulation.Cargo.Content.Cargo(id).wagonCost,
                        Capacity = simulation.WagonCapacity(id, rail ?? RailType.Rail),
                    });
                }
            }
            else if (shop.Kind == DepotKind.Road)
            {
                foreach (var type in settings.roadVehicles)
                {
                    if (!simulation.CanBuy(type, localCompany)) continue;
                    models.Add(new Model
                    {
                        Kind = type.IsBus ? VehicleKind.Bus : VehicleKind.Truck, Name = type.name, Cargo = type.cargo ?? "",
                        Picture = type.IsBus ? WorldView.BusNumber(type.shape) : WorldView.TruckNumber(type.cargo, type.shape), Year = type.year, Price = type.price,
                        Running = type.runningCostPerYear, Kmh = type.tilesPerSecond * Units.KmhPerTilePerSecond, Capacity = type.capacity, Reliability = simulation.ReliabilityOf(type),
                    });
                }
            }
            // The list of all road vehicles on sale has the tram too; a road depot does not sell it.
            if (shop.Kind == DepotKind.Tram || (shop.Kind == DepotKind.Road && !shop.Depot.HasValue))
            {
                models.Add(new Model
                {
                    Kind = VehicleKind.Tram, Name = "Tram", Shown = T("Tram"), Cargo = "", Picture = TramPicture, Price = settings.tramVehicleCost,
                    Running = settings.tramRunningCostPerYear, Kmh = settings.tramTilesPerSecond * Units.KmhPerTilePerSecond, Capacity = settings.tramCapacity,
                });
            }
            if (shop.Kind == DepotKind.Ship || shop.Kind == DepotKind.Hangar)
            {
                bool ship = shop.Kind == DepotKind.Ship;
                foreach (var type in ship ? settings.ships : settings.planes)
                {
                    if (!simulation.CanBuy(type, localCompany)) continue;
                    models.Add(new Model
                    {
                        Kind = ship ? VehicleKind.Ship : VehicleKind.Aircraft, Name = type.name, Craft = type, Picture = type.model, Year = type.year, Price = type.price,
                        Cargo = type.passengers > 0 ? "" : type.onlyCargo, Running = type.runningCostPerYear, Mail = type.mail, Capacity = type.passengers > 0 ? type.passengers : type.cargo,
                        Kmh = type.tilesPerSecond * Units.KmhPerTilePerSecond * (ship ? 1f : Units.PlaneFactor), Reliability = simulation.ReliabilityOf(type),
                    });
                }
            }
            foreach (var model in models)
            {
                key = ModelName(model.Name);
                if (model.Shown == null || key != model.Name) model.Shown = key;
            }

            models.RemoveAll(m => (!shop.ShowHidden && IsHidden(m.Name)) || (shop.OnlyCargo != null && !Takes(m, shop.OnlyCargo)));
            int sort = current.Sort;
            return Listing.Apply(models, m => m.Shown, current.Filter, m =>
            {
                switch (sort)
                {
                    case 1: return m.Shown;
                    case 2: return m.Price;
                    case 3: return m.Kmh;
                    case 4: return m.Power;
                    case 5: return m.Running;
                    case 6: return m.Capacity;
                    case 7: return m.Reliability;
                    case 8: return m.Running > 0 ? m.Power / (float)m.Running : 0f;
                    default: return m.Year;
                }
            }, current.Descending);
        }

        /// <summary>Whether a model can carry a cargo; people are an empty name. Engines pull anything.</summary>
        private static bool Takes(Model model, string cargo)
        {
            if (model.Craft != null) return model.Craft.Carries(cargo == "" ? null : cargo);
            if (model.Kind == VehicleKind.Train && !model.Wagon) return true;
            return model.Cargo == cargo;
        }

        /// <summary>What the picked model can be fitted for when it is bought, if there is a choice.</summary>
        private List<string> FitsOf(Model model)
        {
            var fits = new List<string>();
            var all = simulation.Cargo.Content.cargo;
            if (model.Craft != null)
            {
                if (model.Craft.Carries(null)) fits.Add("");
                foreach (var cargo in all)
                {
                    if (model.Craft.Carries(cargo.id)) fits.Add(cargo.id);
                }
            }
            else if (model.Kind == VehicleKind.Truck)
            {
                // A cargo with no trucks of its own goes by goods truck.
                foreach (var cargo in all)
                {
                    if (cargo.id == model.Cargo || (model.Cargo == "goods" && !Array.Exists(simulation.Settings.roadVehicles, t => t.cargo == cargo.id))) fits.Add(cargo.id);
                }
            }
            return fits;
        }

        private string CargoName(string id) => string.IsNullOrEmpty(id) ? T("Passengers") : simulation.Cargo.Content.Cargo(id)?.name ?? id;

        private void DrawShop()
        {
            var shop = current.Shop;
            if (shop == null) return;
            if (shop.Depot.HasValue && simulation.DepotKindAt(shop.Depot.Value) != shop.Kind)
            {
                GUI.Label(new Rect(6f, CaptionHeight + 4f, current.Area.width - 12f, 24f), T("That depot is gone."));
                return;
            }
            if (Event.current.type == EventType.Layout) shop.Models = ModelsOnSale(shop);
            var picked = shop.Models.Find(m => m.Name == shop.Picked);
            if (picked == null && shop.Models.Count > 0)
            {
                picked = shop.Models[0];
                shop.Picked = picked.Name;
            }

            var style = barButtons[(int)Tint.Grey];
            float left = 4f, width = current.Area.width - 8f, y = CaptionHeight + 4f;
            const float line = 22f;
            // How it is sorted, and what is left out.
            var order = new Rect(left, y, 100f, line);
            if (GUI.Button(order, $"{T("Sort by")} {(current.Descending ? "▼" : "▲")}", style)) current.Descending = !current.Descending;
            var sorts = new Rect(order.xMax, y, width - order.width, line);
            if (DropButton(sorts, T(ShopSorts[Mathf.Clamp(current.Sort, 0, ShopSorts.Length - 1)])))
            {
                var window = current;
                var items = new List<Choosable>();
                for (int i = 0; i < ShopSorts.Length; i++)
                {
                    int which = i;
                    items.Add(Item(ShopSorts[i], () => window.Sort = which, current.Sort == i));
                }
                DropHere("sort", sorts, items.ToArray());
            }
            y += line;
            shop.ShowHidden = GUI.Toggle(new Rect(left, y, order.width, line), shop.ShowHidden, T("Show hidden"), style);
            var filter = new Rect(left + order.width, y, width - order.width, line);
            if (DropButton(filter, shop.OnlyCargo == null ? T("All cargo") : CargoName(shop.OnlyCargo)))
            {
                var items = new List<Choosable> { Item("All cargo", () => shop.OnlyCargo = null, shop.OnlyCargo == null), Item("Passengers", () => shop.OnlyCargo = "", shop.OnlyCargo == "") };
                foreach (var cargo in simulation.Cargo.Content.cargo)
                {
                    var id = cargo.id;
                    items.Add(Item(cargo.name, () => shop.OnlyCargo = id, shop.OnlyCargo == id));
                }
                DropHere("cargo", filter, items.ToArray());
            }
            y += line;
            GUI.Label(new Rect(left + 2f, y + 2f, 44f, line), T("Filter"));
            current.Filter = TextBoxAt(new Rect(left + 46f, y + 1f, width - 46f, line - 2f), "text shop " + current.Serial, current.Filter, 30);
            y += line + 2f;

            const float figures = 178f;
            var view = new Rect(left, y, width, current.Area.height - y - figures - FootHeight - 8f);
            DrawShopList(shop, view);
            var panel = new Rect(left, view.yMax + 2f, width, figures);
            GUI.Box(panel, GUIContent.none);
            if (picked != null) DrawShopFigures(shop, picked, new Rect(panel.x + 6f, panel.y + 3f, panel.width - 12f, panel.height - 6f));
            DrawShopFoot(shop, picked, new Rect(left, panel.yMax + 2f, width - GripSize, FootHeight));
        }

        /// <summary>A button that drops a list, with OpenTTD's arrow at its end.</summary>
        private bool DropButton(Rect area, string text)
        {
            bool pressed = GUI.Button(area, text, barButtons[(int)Tint.Grey]);
            if (Event.current.type == EventType.Repaint) GUI.Label(new Rect(area.xMax - 16f, area.y + 2f, 14f, 18f), "▼", oneLine);
            return pressed;
        }

        private void DrawShopList(ShopState shop, Rect view)
        {
            GUI.Box(view, GUIContent.none);
            float row = shop.Kind == DepotKind.Road || shop.Kind == DepotKind.Tram ? 22f : RowHeight(shop.Kind);
            float room = shop.Kind == DepotKind.Ship || shop.Kind == DepotKind.Hangar ? 96f : 42f;
            var style = shopRow;
            current.Scroll = GUI.BeginScrollView(view, current.Scroll, new Rect(0f, 0f, view.width - 18f, shop.Models.Count * row));
            int first = Mathf.Max(0, (int)(current.Scroll.y / row)), last = Mathf.Min(shop.Models.Count - 1, (int)((current.Scroll.y + view.height) / row));
            for (int i = first; i <= last; i++)
            {
                var model = shop.Models[i];
                var area = new Rect(0f, i * row, view.width - 18f, row);
                bool on = model.Name == shop.Picked;
                var e = Event.current;
                if (on && shop.Depot.HasValue && e.type == EventType.MouseDown && e.button == 0 && e.clickCount == 2 && area.Contains(e.mousePosition))
                {
                    // A double click buys.
                    BuyModel(shop, model);
                    e.Use();
                }
                if (GUI.Toggle(area, on, GUIContent.none, style) != on)
                {
                    shop.Picked = model.Name;
                    shop.Renaming = false;
                }
                if (Event.current.type != EventType.Repaint) continue;
                var was = GUI.color;
                if (IsHidden(model.Name)) GUI.color = new Color(1f, 1f, 1f, 0.5f);
                var size = PictureSize(model.Picture);
                DrawVehiclePicture(4f + (room - 6f - size.x) / 2f, area.center.y + size.y / 2f, model.Picture, LiveryOf(localCompany, model.Kind));
                var name = new Rect(room, area.y + (row - 20f) / 2f, area.width - room, 20f);
                // The picked one is written in white.
                if (on) Shadowed(name, model.Shown, Color.white, oneLine, false);
                else GUI.Label(name, model.Shown, oneLine);
                GUI.color = was;
            }
            GUI.EndScrollView();
        }

        private void DrawShopFigures(ShopState shop, Model model, Rect area)
        {
            // Name and figure; a line with no name is plain words.
            var lines = new List<(string Name, string Value)> { (T("Cost"), Money(simulation.Price(model.Price))) };
            if (model.Weight > 0) lines.Add((T("Weight"), Units.Weight(model.Weight, playerOptions.weightUnit)));
            if (model.Kmh > 0f) lines.Add((T("Top speed"), Units.Speed(model.Kmh, playerOptions.speedUnit)));
            if (model.Power > 0) lines.Add((T("Power"), Units.Power(model.Power, playerOptions.speedUnit)));
            if (model.Running > 0) lines.Add((T("Running cost a year"), Money(model.Running * simulation.RunningFactor)));
            var fits = FitsOf(model);
            string carried = fits.Count > 0 ? Fit(shop, fits) : model.Cargo;
            int capacity = model.Craft == null ? model.Capacity : string.IsNullOrEmpty(carried) ? model.Craft.passengers : model.Craft.cargo;
            if (carried != null && capacity > 0) lines.Add((T("Capacity"), $"{capacity} {CargoName(carried).ToLowerInvariant()}" + (model.Mail > 0 && carried == "" ? $", {model.Mail} {T("bags of mail")}" : "")));
            else if (model.Kind == VehicleKind.Train && !model.Wagon) lines.Add((null, T("Carries nothing itself")));
            if (model.Year > 0) lines.Add((T("Introduced"), model.Year.ToString()));
            if (model.Year > 0 && model.Reliability >= 0) lines.Add((T("Reliability"), $"{model.Reliability}%"));
            if (model.Craft != null && model.Craft.jet) lines.Add((null, T("A jet, which needs a long runway")));

            var name = new Rect(area.x, area.y, area.width, 22f);
            if (shop.Renaming && EnterIn("text model " + current.Serial))
            {
                NameModel(model.Name, shop.NewName);
                shop.Renaming = false;
            }
            if (shop.Renaming) shop.NewName = TextBoxAt(name, "text model " + current.Serial, shop.NewName, 40);
            else GUI.Label(name, model.Shown);
            for (int i = 0; i < lines.Count; i++)
            {
                var at = new Rect(area.x, area.y + 20f + i * 15f, area.width, 18f);
                if (lines[i].Name == null) GUI.Label(at, lines[i].Value, oneLine);
                else Figure(at, lines[i].Name, lines[i].Value);
            }
            if (fits.Count < 2) return;
            var button = new Rect(area.x, area.yMax - 22f, area.width, 22f);
            if (!GUI.Button(button, $"{T("Fitted for")}: {CargoName(carried)}", barButtons[(int)Tint.Grey])) return;
            var items = new List<Choosable>();
            foreach (var fit in fits)
            {
                var id = fit;
                items.Add(Item(CargoName(id), () => shop.FitFor = id, id == carried));
            }
            DropHere("fit", button, items.ToArray());
        }

        /// <summary>What it will be fitted for: the choice made, else the cargo looked for, else its first.</summary>
        private static string Fit(ShopState shop, List<string> fits) =>
            shop.FitFor != null && fits.Contains(shop.FitFor) ? shop.FitFor
            : shop.OnlyCargo != null && fits.Contains(shop.OnlyCargo) ? shop.OnlyCargo : fits[0];

        private void DrawShopFoot(ShopState shop, Model model, Rect area)
        {
            var style = barButtons[(int)Tint.Grey];
            bool was = GUI.enabled;
            GUI.enabled = was && model != null;
            float part = Mathf.Floor(area.width / (shop.Depot.HasValue ? 4f : 2f));
            float x = area.x;
            if (shop.Depot.HasValue)
            {
                if (GUI.Button(new Rect(x, area.y, part * 2f, area.height), T(model != null && model.Wagon ? "Buy wagon" : "Buy vehicle"), style)) BuyModel(shop, model);
                x += part * 2f;
            }
            bool hidden = model != null && IsHidden(model.Name);
            if (GUI.Button(new Rect(x, area.y, part, area.height), T(hidden ? "Unhide" : "Hide"), style)) HideModel(model.Name, !hidden);
            x += part;
            if (GUI.Button(new Rect(x, area.y, part, area.height), T(shop.Renaming ? "Save name" : "Rename"), style))
            {
                if (shop.Renaming) NameModel(model.Name, shop.NewName);
                else shop.NewName = model.Shown;
                shop.Renaming = !shop.Renaming;
            }
            GUI.enabled = was;
        }

        private void BuyModel(ShopState shop, Model model)
        {
            if (model == null || !shop.Depot.HasValue) return;
            var depot = shop.Depot.Value;
            var fits = FitsOf(model);
            var cargo = fits.Count > 0 ? Fit(shop, fits) : model.Cargo ?? "";
            if (model.Wagon)
            {
                // It goes on the end of the train bought here last, while that still stands here.
                var train = shop.Train == 0 ? null : VehicleOf(shop.Train) as Train;
                bool joins = train != null && simulation.CanRearrange(train) && train.Depot.Equals(depot) && train.Units < Simulation.MaxVehicles;
                Do(new BuyWagonCommand(depot, model.Cargo, joins ? train.Id : 0), r =>
                {
                    PlayResult(r, SoundId.Click);
                    Report(r, "");
                });
                return;
            }
            Command command = model.Kind == VehicleKind.Train ? new BuyTrainCommand(depot, model.Name, new List<string>())
                : model.Craft != null ? new BuyCraftCommand(model.Kind == VehicleKind.Ship, depot, model.Name, cargo)
                : (Command)new BuyRoadVehicleCommand(depot, model.Kind, model.Kind == VehicleKind.Tram ? null : model.Name, cargo);
            Do(command, r =>
            {
                PlayResult(r, SoundId.Click);
                Report(r, "Give it orders, then start it.");
                if (!r.Ok) return;
                // The newest vehicle has the highest number of all.
                IVehicle bought = null;
                foreach (var vehicle in simulation.Vehicles)
                {
                    if (vehicle.Owner == localCompany && (bought == null || IdOf(vehicle) > IdOf(bought))) bought = vehicle;
                }
                if (bought == null) return;
                if (bought is Train) shop.Train = IdOf(bought);
                OpenInfo(Subject.Vehicle, default, IdOf(bought));
            });
        }

        /// <summary>A text field at a place, which the shortcut keys leave alone as <see cref="TextBox"/> does.</summary>
        private static string TextBoxAt(Rect area, string name, string text, int length)
        {
            GUI.SetNextControlName(name);
            var typed = GUI.TextField(area, text, length);
            if (GUI.GetNameOfFocusedControl() == name) (textControl, focusedBox) = (GUIUtility.keyboardControl, name);
            return typed;
        }
    }
}
