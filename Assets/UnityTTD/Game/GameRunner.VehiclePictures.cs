using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// Vehicles seen from the side, as they stand in depots, lists and shops: OpenGFX's sprites,
    /// with the livery laid over them in the company's colour.
    /// </summary>
    public partial class GameRunner
    {
        /// <summary>Stands for a tram, which OpenGFX only has as an icon.</summary>
        private const int TramPicture = -1;
        /// <summary>How wide a vehicle without a picture is taken to be.</summary>
        private const float PlainWidth = 30f;

        private Texture2D vehicleSheet;
        private Dictionary<string, SpriteRect> vehiclePictures;

        private bool HasVehiclePictures
        {
            get
            {
                if (vehiclePictures == null)
                {
                    var list = Resources.Load<TextAsset>("OpenGFX/vehicles");
                    vehicleSheet = ModAssets.Texture("OpenGFX/vehicles");
                    if (vehicleSheet != null) vehicleSheet.filterMode = FilterMode.Point;
                    vehiclePictures = list != null && vehicleSheet != null ? SpriteList.Parse(list.text) : new Dictionary<string, SpriteRect>();
                }
                return vehiclePictures.Count > 0;
            }
        }

        private Color LiveryOf(int company, VehicleKind kind) =>
            company >= 0 && company < simulation.Companies.Count
                ? WorldView.CompanyColours[(int)simulation.Companies[company].ColourOf(kind)] : Color.grey;

        private Vector2 PictureSize(int number)
        {
            if (number == TramPicture && HasIcons && icons.TryGetValue("build_tram", out var tram)) return new Vector2(tram.Width, tram.Height);
            return HasVehiclePictures && vehiclePictures.TryGetValue(number.ToString(), out var sprite)
                ? new Vector2(sprite.Width, sprite.Height) : new Vector2(PlainWidth, 12f);
        }

        /// <summary>Draws one vehicle with its left end here, standing on the bottom line. Only while repainting.</summary>
        private void DrawVehiclePicture(float left, float bottom, int number, Color livery, bool turned = false)
        {
            var size = PictureSize(number);
            DrawVehicleEnlarged(new Rect(Mathf.Round(left), Mathf.Round(bottom - size.y), size.x, size.y), number, livery, turned);
        }

        private void DrawVehicleEnlarged(Rect area, int number, Color livery, bool turned = false)
        {
            if (number == TramPicture && HasIcons)
            {
                DrawIcon(new Rect(area.x - 1f, area.y - 1f, area.width + 2f, area.height + 2f), "build_tram");
                return;
            }
            if (!HasVehiclePictures || !vehiclePictures.TryGetValue(number.ToString(), out var sprite))
            {
                GUI.Box(area, GUIContent.none);
                return;
            }
            GUI.DrawTextureWithTexCoords(area, vehicleSheet, Mirrored(PartOf(vehicleSheet, sprite), turned));
            if (!vehiclePictures.TryGetValue(number + ":livery", out var painted)) return;
            var was = GUI.color;
            GUI.color = new Color(livery.r * 1.25f, livery.g * 1.25f, livery.b * 1.25f, was.a);
            GUI.DrawTextureWithTexCoords(area, vehicleSheet, Mirrored(PartOf(vehicleSheet, painted), turned));
            GUI.color = was;
        }

        private static Rect PartOf(Texture2D sheet, SpriteRect sprite) =>
            new Rect(sprite.X / (float)sheet.width, 1f - (sprite.Y + sprite.Height) / (float)sheet.height,
                sprite.Width / (float)sheet.width, sprite.Height / (float)sheet.height);

        /// <summary>The picture of each part of a vehicle, from the front.</summary>
        private static List<int> PicturesOf(IVehicle vehicle)
        {
            var pictures = new List<int>();
            if (vehicle is Train train)
            {
                pictures.Add(WorldView.EngineModel(train.Engine.name));
                foreach (var wagon in train.Wagons) pictures.Add(PictureOf(wagon));
            }
            else if (vehicle is Tram) pictures.Add(TramPicture);
            else if (vehicle is Bus bus) pictures.Add(WorldView.BusNumber(bus.Type.shape));
            else if (vehicle is Truck truck) pictures.Add(WorldView.TruckNumber(truck.CargoId, truck.Type.shape));
            else pictures.Add(((Craft)vehicle).Type.model);
            return pictures;
        }

        private static Rect Mirrored(Rect part, bool turned) => turned ? new Rect(part.xMax, part.y, -part.width, part.height) : part;

        /// <summary>Whether a vehicle of a train has been turned to face the other way.</summary>
        private static bool Turned(IVehicle vehicle, int index) =>
            vehicle is Train train && index >= 0 && index < train.Cars && (index == 0 ? train.LeadFlipped : train.Wagons[index - 1].Flipped);

        private static int PictureOf(Wagon wagon) =>
            wagon.IsEngine ? WorldView.EngineModel(wagon.Engine.name) : WorldView.WagonNumber(wagon.CargoId);

        /// <summary>Draws a whole vehicle, cut off where the space ends.</summary>
        private void DrawVehicleStrip(Rect area, IVehicle vehicle)
        {
            if (Event.current.type != EventType.Repaint) return;
            var livery = LiveryOf(vehicle.Owner, vehicle.Kind);
            GUI.BeginGroup(area);
            float x = 0f;
            int index = 0;
            foreach (int picture in PicturesOf(vehicle))
            {
                if (x > area.width) break;
                DrawVehiclePicture(x, area.height, picture, livery, Turned(vehicle, index++));
                x += PictureSize(picture).x + 1f;
            }
            GUI.EndGroup();
        }

        /// <summary>The green or red flag of a vehicle that runs or is stopped.</summary>
        private void DrawFlag(Rect area, bool running)
        {
            if (Event.current.type == EventType.Repaint && HasIcons) DrawIcon(area, running ? "running" : "stopped");
        }

        private static bool Runs(IVehicle vehicle) => vehicle is Train train ? train.Started
            : vehicle is Craft craft ? craft.Started : !(((RoadVehicle)vehicle).Halted || ((RoadVehicle)vehicle).Parked);

        private void StartOrStop(IVehicle vehicle)
        {
            if (vehicle is Train train) Do(new StartStopTrainCommand(train.Id), r => Report(r, ""));
            else if (vehicle is Craft craft) Do(new StartStopCraftCommand(craft.Id), r => Report(r, ""));
            else Do(new StartStopRoadVehicleCommand((RoadVehicle)vehicle), r => Report(r, ""));
        }

        private static bool Inside(IVehicle vehicle) => vehicle is Train train ? train.State == TrainState.InDepot
            : vehicle is Craft craft ? craft.State == CraftState.InDepot : ((RoadVehicle)vehicle).IsInDepot;

        private void SendHome(IVehicle vehicle)
        {
            // As in OpenTTD, with Ctrl it is only serviced and then carries on.
            if (CtrlHeld)
            {
                Do(new SendToServiceCommand(Simulation.VehicleId(vehicle)), r => Report(r, "On its way."));
                return;
            }
            if (vehicle is Train train) Do(new SendToDepotCommand(train.Id), r => Report(r, "On its way."));
            else if (vehicle is Craft craft) Do(new SendCraftToDepotCommand(craft.Id), r => Report(r, "On its way."));
            else Do(new SendRoadVehicleToDepotCommand((RoadVehicle)vehicle), r => Report(r, ""));
        }

        private static bool IsRoad(VehicleKind kind) => kind == VehicleKind.Bus || kind == VehicleKind.Truck || kind == VehicleKind.Tram;

        /// <summary>How the icons for clone, sell and replace end for this kind.</summary>
        private static string IconEnd(VehicleKind kind) =>
            kind == VehicleKind.Train ? "train" : kind == VehicleKind.Ship ? "ship" : kind == VehicleKind.Aircraft ? "aircraft" : "road";

        private static string ListName(VehicleKind kind) =>
            kind == VehicleKind.Bus ? "Buses" : kind == VehicleKind.Truck ? "Trucks" : kind == VehicleKind.Tram ? "Trams"
            : kind == VehicleKind.Train ? "Trains" : kind == VehicleKind.Ship ? "Ships" : "Aircraft";

        // The player's own names for models, and those left out of the lists.

        private string ModelName(string model)
        {
            foreach (var kept in playerOptions.modelNames ?? new string[0])
            {
                int tab = kept.IndexOf('\t');
                if (tab == model?.Length && kept.StartsWith(model, StringComparison.Ordinal)) return kept.Substring(tab + 1);
            }
            return model;
        }

        private void NameModel(string model, string name)
        {
            var kept = new List<string>(playerOptions.modelNames ?? new string[0]);
            kept.RemoveAll(k => k.StartsWith(model + "\t", StringComparison.Ordinal));
            name = name.Trim();
            if (name.Length > 0 && name != model) kept.Add(model + "\t" + name);
            playerOptions.modelNames = kept.ToArray();
            SavePlayerOptions();
        }

        private bool IsHidden(string model) => Array.IndexOf(playerOptions.hiddenModels ?? new string[0], model) >= 0;

        private void HideModel(string model, bool hide)
        {
            var hidden = new List<string>(playerOptions.hiddenModels ?? new string[0]);
            hidden.Remove(model);
            if (hide) hidden.Add(model);
            playerOptions.hiddenModels = hidden.ToArray();
            SavePlayerOptions();
        }

        /// <summary>A drop-down under a control of the window being drawn.</summary>
        private void DropHere(string name, Rect under, params Choosable[] items)
        {
            Drop(name + current.Serial, new Rect(current.Area.x + under.x, current.Area.y + under.y, under.width, under.height), items);
            // One low on the screen opens upwards.
            if (menu != null && menuArea.yMax > ScreenH - StatusHeight) menuArea.y = Mathf.Max(0f, current.Area.y + under.y - menuArea.height);
        }
    }
}
