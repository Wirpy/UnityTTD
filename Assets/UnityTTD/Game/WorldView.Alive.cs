using System;
using System.Collections.Generic;
using UnityEngine;
using UnityTTD.Core;

namespace UnityTTD.Game
{
    /// <summary>
    /// What moves on the map of its own accord: machinery, lifts, water, level crossings, building
    /// sites and the things that fly in. All of it is only for show.
    /// </summary>
    public partial class WorldView
    {
        /// <summary>Added to a model's number for the part of it that moves, as in tools/models.</summary>
        private const int Moving = 600000;
        private const int WindingTower = 2013, PumpJack = 2174, SwitchHouse = 2053, LiftHouse = 1442;
        /// <summary>Days a new industry shows its footings, and then its half-built walls.</summary>
        private const int FootingDays = 15, BuildingDays = 35;

        private enum Motion { Wheel, Pump, Rotor, Lift, Dozer }

        private sealed class Mover
        {
            public Transform Shape;
            public Motion Motion;
            public float Phase;
            public Vector3 Home;
            public float Height;
            public Industry Industry;
        }

        private sealed class Crossing
        {
            public Transform Holder;
            public Transform[] Arms = new Transform[2];
            public GameObject[] Lamps = new GameObject[2];
            public float Raised = 1f;
        }

        private sealed class Passing
        {
            public Transform Shape;
            public SightKind Kind;
            public Vector3 Target;
            public float Born;
        }

        private readonly List<Mover> movers = new List<Mover>();
        private readonly Dictionary<TileCoord, Crossing> crossings = new Dictionary<TileCoord, Crossing>();
        private readonly Dictionary<Transform, Vector3> sparking = new Dictionary<Transform, Vector3>();
        private readonly List<Passing> passing = new List<Passing>();
        private readonly List<Sight> sights = new List<Sight>();
        private HashSet<Industry> oldIndustries;
        private readonly Dictionary<Industry, (DateTime Since, int Stage)> newIndustries = new Dictionary<Industry, (DateTime, int)>();
        private float ripple;

        /// <summary>Set while time stands still, so that nothing moves.</summary>
        public bool Still;

        /// <summary>A part that turns or rocks about a point, given from the tile's middle.</summary>
        private void AddMoving(int number, Vector3 at, Vector3 pivot, Motion motion, Industry industry = null)
        {
            if (models == null || !models.Has(Moving + number)) return;
            var holder = new GameObject("Moving").transform;
            holder.SetParent(parent, false);
            holder.gameObject.AddComponent<KeptApart>();
            holder.localPosition = at + pivot;
            models.Add(Moving + number, holder, -pivot);
            movers.Add(new Mover
            {
                Shape = holder, Motion = motion, Home = holder.localPosition, Industry = industry,
                Phase = Mathf.Abs(at.x * 1.7f + at.z * 2.9f),
            });
        }

        private void AddIndustryMotion(int number, Vector3 at, Transform shape, Industry industry)
        {
            // Pivots as in tools/models/industries.py.
            if (number == WindingTower) AddMoving(number, at, new Vector3(-0.3f, 1.207f, 0f), Motion.Wheel, industry);
            else if (number == PumpJack) AddMoving(number, at, new Vector3(-0.003f, 0.536f, 0.036f), Motion.Pump, industry);
            else if (number == SwitchHouse) sparking[shape] = new Vector3(at.x, 0f, at.z);
        }

        /// <summary>The lift of a tall block rides up and down its front.</summary>
        private void AddLift(Transform house)
        {
            var mesh = house.GetComponent<MeshFilter>().sharedMesh.bounds;
            var car = Shape(PrimitiveType.Cube, house.position + new Vector3(mesh.center.x, 0.4f, mesh.min.z - 0.004f),
                new Vector3(0.07f, 0.09f, 0.012f), new Color(0.95f, 0.85f, 0.45f));
            car.gameObject.AddComponent<KeptApart>();
            movers.Add(new Mover { Shape = car, Motion = Motion.Lift, Home = car.localPosition, Height = 0.6f, Phase = house.position.x + house.position.z * 3f });
        }

        /// <summary>A small bulldozer that shoves back and forth over the dug-up road.</summary>
        private void AddDozer(Vector3 at, Vector3 along)
        {
            var dozer = new GameObject("Dozer").transform;
            dozer.SetParent(parent, false);
            dozer.gameObject.AddComponent<KeptApart>();
            var was = parent;
            parent = dozer;
            var yellow = new Color(0.9f, 0.68f, 0.1f);
            Shape(PrimitiveType.Cube, new Vector3(0f, 0.07f, 0f), new Vector3(0.14f, 0.07f, 0.18f), yellow);
            Shape(PrimitiveType.Cube, new Vector3(0f, 0.13f, -0.03f), new Vector3(0.09f, 0.07f, 0.08f), new Color(0.2f, 0.22f, 0.25f));
            Shape(PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.12f), new Vector3(0.2f, 0.07f, 0.02f), Color.grey);
            foreach (float side in new[] { -0.08f, 0.08f })
                Shape(PrimitiveType.Cube, new Vector3(side, 0.025f, 0f), new Vector3(0.035f, 0.045f, 0.2f), new Color(0.12f, 0.12f, 0.12f));
            parent = was;
            dozer.localPosition = at;
            dozer.localRotation = Quaternion.LookRotation(along);
            movers.Add(new Mover { Shape = dozer, Motion = Motion.Dozer, Home = dozer.localPosition, Phase = at.x + at.z });
        }

        /// <summary>A barrier on each side of the rails, with two lamps that wink while it is down.</summary>
        private void DrawCrossing(TileCoord tile, Vector3 at, Transform holder)
        {
            crossings.Remove(tile);
            if (!simulation.Map.IsCrossing(tile)) return;
            var road = StraightThrough(tile, out var way) ? way.normalized : Vector3.forward;
            var across = Vector3.Cross(Vector3.up, road);
            var made = new Crossing { Holder = holder };
            var was = parent;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                var post = at + road * (0.38f * side) + across * (0.34f * side);
                parent = holder;
                Shape(PrimitiveType.Cube, post + Vector3.up * 0.1f, new Vector3(0.04f, 0.2f, 0.04f), Color.gray);
                made.Lamps[i] = Shape(PrimitiveType.Sphere, post + Vector3.up * 0.23f, Vector3.one * 0.065f, new Color(1f, 0.12f, 0.08f)).gameObject;
                made.Lamps[i].AddComponent<KeptApart>();
                made.Lamps[i].SetActive(false);
                var arm = new GameObject("Arm").transform;
                arm.SetParent(holder, false);
                arm.gameObject.AddComponent<KeptApart>();
                arm.localPosition = post + Vector3.up * 0.13f;
                arm.localRotation = Quaternion.LookRotation(-across * side);
                parent = arm;
                for (int stripe = 0; stripe < 5; stripe++)
                {
                    var piece = Shape(PrimitiveType.Cube, Vector3.zero, new Vector3(0.025f, 0.025f, 0.1f), stripe % 2 == 0 ? Color.red : Color.white);
                    piece.localPosition = new Vector3(0f, 0f, 0.05f + stripe * 0.1f);
                    piece.localRotation = Quaternion.identity;
                }
                made.Arms[i] = arm;
            }
            parent = was;
            crossings[tile] = made;
        }

        /// <summary>A house still going up shows its footings, then its walls rising.</summary>
        private bool DrawSite(TileCoord tile, Vector3 at, Building building, int number)
        {
            if (!models.Has(Sites[0])) return false;
            models.Add(Sites[0], parent, at);
            if (building.Stage > 0 && models.Has(number) && (building.Kind == BuildingKind.House || tile.Equals(building.Tile)))
                models.Add(number, parent, at).localScale = new Vector3(1f, building.Stage == 1 ? 0.35f : 0.7f, 1f);
            return true;
        }

        private void RememberIndustries()
        {
            oldIndustries = new HashSet<Industry>(simulation.Cargo.Industries);
        }

        private int SiteStage(Industry industry)
        {
            if (oldIndustries == null || oldIndustries.Contains(industry) || simulation.Editing) return 2;
            var today = simulation.Calendar.Date;
            if (!newIndustries.TryGetValue(industry, out var site)) site = (today, -1);
            double days = (today - site.Since).TotalDays;
            int stage = days < FootingDays ? 0 : days < BuildingDays ? 1 : 2;
            newIndustries[industry] = (site.Since, stage);
            return stage;
        }

        /// <summary>Moves a new industry's site on, by having it built again.</summary>
        private void RefreshSites()
        {
            List<Industry> due = null;
            foreach (var pair in newIndustries)
            {
                if (pair.Value.Stage >= 2) continue;
                double days = (simulation.Calendar.Date - pair.Value.Since).TotalDays;
                if (days >= (pair.Value.Stage == 0 ? FootingDays : BuildingDays)) (due ?? (due = new List<Industry>())).Add(pair.Key);
            }
            if (due == null) return;
            foreach (var industry in due)
            {
                if (!industryShapes.TryGetValue(industry, out var shape))
                {
                    newIndustries.Remove(industry);
                    continue;
                }
                Destroy(shape.gameObject);
                industryShapes.Remove(industry);
                BuildIndustry(industry);
            }
        }

        private void RefreshAlive()
        {
            RefreshSites();
            MoveParts();
            WorkCrossings();
            Ripple();
            MoveBogWater();
            UploadWaterShore();
            Spark();
            RefreshPassing();
        }

        private void MoveParts()
        {
            float now = Still ? 0f : Time.time, step = Still ? 0f : Time.deltaTime;
            for (int i = movers.Count - 1; i >= 0; i--)
            {
                var mover = movers[i];
                if (mover.Shape == null)
                {
                    movers.RemoveAt(i);
                    continue;
                }
                if (Still || mover.Industry != null && mover.Industry.Wrecked) continue;
                // A mine or well works in spells.
                bool resting = Mathf.Repeat(now + mover.Phase, 14f) > 9f;
                switch (mover.Motion)
                {
                    case Motion.Wheel:
                        if (!resting) mover.Shape.Rotate(0f, 0f, 220f * step, Space.Self);
                        break;
                    case Motion.Pump:
                        if (!resting) mover.Shape.localRotation = Quaternion.Euler(9f * Mathf.Sin((now + mover.Phase) * 2.6f), 0f, 0f);
                        break;
                    case Motion.Rotor:
                        mover.Shape.Rotate(0f, 1100f * step, 0f, Space.Self);
                        break;
                    case Motion.Lift:
                        // It waits a while at each end.
                        float ride = Mathf.Clamp01(Mathf.PingPong((now + mover.Phase) * 0.2f, 1.4f) - 0.2f);
                        mover.Shape.localPosition = mover.Home + Vector3.up * (ride * mover.Height);
                        break;
                    case Motion.Dozer:
                        mover.Shape.localPosition = mover.Home + mover.Shape.localRotation * Vector3.forward * (0.16f * Mathf.Sin((now + mover.Phase) * 1.4f));
                        break;
                }
            }
        }

        private void WorkCrossings()
        {
            List<TileCoord> gone = null;
            foreach (var pair in crossings)
            {
                var crossing = pair.Value;
                if (crossing.Holder == null)
                {
                    (gone ?? (gone = new List<TileCoord>())).Add(pair.Key);
                    continue;
                }
                bool closed = simulation.CrossingClosed(pair.Key);
                crossing.Raised = Mathf.MoveTowards(crossing.Raised, closed ? 0f : 1f, Time.deltaTime * 2.5f);
                for (int i = 0; i < 2; i++)
                {
                    var across = crossing.Arms[i].localRotation * Vector3.forward;
                    across.y = 0f;
                    crossing.Arms[i].localRotation = Quaternion.LookRotation(across.normalized) * Quaternion.Euler(-82f * crossing.Raised, 0f, 0f);
                    crossing.Lamps[i].SetActive(closed && (int)(Time.time * 2.5f) % 2 == i);
                }
            }
            if (gone != null)
            {
                foreach (var tile in gone) crossings.Remove(tile);
            }
        }

        /// <summary>The water's picture slides a few pixels to and fro, which makes it glitter.</summary>
        private void Ripple()
        {
            if (models == null || Still || Time.time < ripple) return;
            ripple = Time.time + 0.2f;
            var water = models.Water;
            if (water == null || water.mainTexture == null) return;
            var sheet = water.mainTexture;
            sheet.wrapMode = TextureWrapMode.Repeat;
            water.mainTextureOffset = new Vector2(Mathf.Round(Mathf.Sin(Time.time * 1.1f) * 3f) / sheet.width,
                Mathf.Round(Mathf.Sin(Time.time * 0.7f) * 2f) / sheet.height);
        }

        private void Spark()
        {
            if (effects == null || Still || !ShowEffects) return;
            List<Transform> gone = null;
            foreach (var pair in sparking)
            {
                if (pair.Key == null) (gone ?? (gone = new List<Transform>())).Add(pair.Key);
                else if (UnityEngine.Random.value < Time.deltaTime * 0.7f)
                    effects.Add(EffectKind.Spark, pair.Value.x + UnityEngine.Random.Range(-0.25f, 0.25f),
                        pair.Value.z + UnityEngine.Random.Range(-0.25f, 0.25f), 14);
            }
            if (gone != null)
            {
                foreach (var shape in gone) sparking.Remove(shape);
            }
        }

        private void RefreshPassing()
        {
            simulation.TakeSights(sights);
            foreach (var sight in sights)
            {
                if (passing.Count >= 24) break;
                var target = new Vector3(sight.X, 0f, sight.Y);
                if (!IsDrawn(new TileCoord((int)sight.X, (int)sight.Y))) continue;
                target.y = GroundHeight(target);
                passing.Add(new Passing { Shape = SightShape(sight.Kind), Kind = sight.Kind, Target = target, Born = Time.time });
            }
            sights.Clear();

            for (int i = passing.Count - 1; i >= 0; i--)
            {
                var one = passing[i];
                float age = Time.time - one.Born, life = one.Kind == SightKind.Wreck ? 8f : one.Kind == SightKind.Withered ? 3f : 6f;
                if (age > life)
                {
                    Destroy(one.Shape.gameObject);
                    passing.RemoveAt(i);
                    continue;
                }
                var shape = one.Shape;
                switch (one.Kind)
                {
                    case SightKind.Wreck:
                        shape.position = one.Target;
                        break;
                    case SightKind.Withered:
                        shape.position = one.Target;
                        shape.localScale = Vector3.one * (1f - age / life);
                        break;
                    case SightKind.Jet:
                    case SightKind.Gunship:
                        // Straight over the target and away.
                        float speed = one.Kind == SightKind.Jet ? 6f : 2.2f;
                        shape.position = one.Target + Vector3.up * 1.8f + Vector3.right * ((age - 1f) * speed);
                        if (one.Kind == SightKind.Gunship) shape.GetChild(0).Rotate(0f, 1100f * Time.deltaTime, 0f);
                        break;
                    case SightKind.Zeppelin:
                        // It comes down on the runway and stays there a moment.
                        float down = Mathf.Clamp01(age / 1.5f);
                        shape.position = one.Target + new Vector3((down - 1f) * 5f, Mathf.Lerp(2.5f, 0.25f, down), 0f);
                        shape.rotation = Quaternion.Euler(0f, 0f, down >= 1f ? -8f : 0f);
                        break;
                    default:
                        // A saucer drops in, hangs, and shoots off upwards.
                        float height = age < 1f ? Mathf.Lerp(6f, 1.2f, age) : age < 4f ? 1.2f + 0.08f * Mathf.Sin(age * 7f) : 1.2f + (age - 4f) * 5f;
                        shape.position = one.Target + Vector3.up * height;
                        shape.Rotate(0f, 180f * Time.deltaTime, 0f);
                        break;
                }
            }
        }

        private Transform SightShape(SightKind kind)
        {
            var holder = new GameObject(kind.ToString()).transform;
            holder.SetParent(transform, false);
            var was = parent;
            parent = holder;
            var dark = new Color(0.1f, 0.09f, 0.08f);
            var olive = new Color(0.32f, 0.36f, 0.24f);
            var silver = new Color(0.72f, 0.74f, 0.78f);
            void Part(PrimitiveType type, float x, float y, float z, float w, float h, float d, Color colour) =>
                Shape(type, new Vector3(x, y, z), new Vector3(w, h, d), colour);
            switch (kind)
            {
                case SightKind.Wreck:
                    Part(PrimitiveType.Cube, 0f, 0.07f, 0f, 0.22f, 0.09f, 0.36f, dark);
                    Part(PrimitiveType.Cube, 0.05f, 0.14f, 0.08f, 0.16f, 0.07f, 0.12f, new Color(0.22f, 0.12f, 0.08f));
                    Part(PrimitiveType.Sphere, -0.12f, 0.05f, -0.2f, 0.1f, 0.06f, 0.1f, dark);
                    break;
                case SightKind.Withered:
                    Part(PrimitiveType.Cylinder, 0f, 0.12f, 0f, 0.05f, 0.12f, 0.05f, new Color(0.3f, 0.2f, 0.12f));
                    Part(PrimitiveType.Sphere, 0f, 0.32f, 0f, 0.3f, 0.34f, 0.3f, new Color(0.45f, 0.32f, 0.14f));
                    break;
                case SightKind.Jet:
                    Part(PrimitiveType.Sphere, 0f, 0f, 0f, 0.8f, 0.12f, 0.14f, silver);
                    Part(PrimitiveType.Cube, -0.05f, 0f, 0f, 0.18f, 0.02f, 0.6f, silver);
                    Part(PrimitiveType.Cube, -0.33f, 0.08f, 0f, 0.12f, 0.16f, 0.02f, olive);
                    break;
                case SightKind.Gunship:
                    var rotor = new GameObject("Rotor").transform;
                    rotor.SetParent(holder, false);
                    parent = rotor;
                    Part(PrimitiveType.Cube, 0f, 0.14f, 0f, 0.8f, 0.012f, 0.04f, dark);
                    Part(PrimitiveType.Cube, 0f, 0.14f, 0f, 0.04f, 0.012f, 0.8f, dark);
                    parent = holder;
                    Part(PrimitiveType.Sphere, 0f, 0f, 0f, 0.42f, 0.2f, 0.18f, olive);
                    Part(PrimitiveType.Cube, -0.32f, 0.03f, 0f, 0.3f, 0.05f, 0.04f, olive);
                    break;
                case SightKind.Zeppelin:
                    Part(PrimitiveType.Sphere, 0f, 0.25f, 0f, 2f, 0.55f, 0.55f, silver);
                    Part(PrimitiveType.Cube, 0.1f, -0.06f, 0f, 0.4f, 0.12f, 0.14f, dark);
                    Part(PrimitiveType.Cube, -0.85f, 0.25f, 0f, 0.3f, 0.02f, 0.6f, olive);
                    Part(PrimitiveType.Cube, -0.85f, 0.25f, 0f, 0.3f, 0.6f, 0.02f, olive);
                    break;
                default:
                    float size = kind == SightKind.LargeUfo ? 2.6f : 0.7f;
                    Part(PrimitiveType.Sphere, 0f, 0f, 0f, size, size * 0.18f, size, silver);
                    Part(PrimitiveType.Sphere, 0f, size * 0.08f, 0f, size * 0.4f, size * 0.24f, size * 0.4f, new Color(0.4f, 0.8f, 0.9f));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Part(PrimitiveType.Sphere, Mathf.Cos(a) * size * 0.4f, -size * 0.04f, Mathf.Sin(a) * size * 0.4f,
                            size * 0.08f, size * 0.05f, size * 0.08f, new Color(1f, 0.85f, 0.2f));
                    }
                    break;
            }
            parent = was;
            return holder;
        }
    }
}
