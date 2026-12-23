# UnityTTD

A transport game in Unity, modelled on how OpenTTD plays. It has its own C# code and is not identical to OpenTTD.

## Play it

1. In Unity Hub, choose **Add > Add project from disk** and pick this folder (Unity 6.3 LTS).
2. If asked about the editor version, pick your installed 6.3.
3. Press **Play**. The game builds itself, so the empty scene is fine.

You should see two towns, a road and a red bus that earns money. Right-drag turns, scroll zooms, WASD moves.

Pick a tool in the panel, then click the map:

- **Road** and **Remove**: click or drag.
- **Stop**: click a road.
- **Bus**: click two stops that a road connects.
- **Rail**: drag across open ground, straight or diagonally. Track can cross a straight road at a right angle.
- **Station**: drag a line for one platform (up to 12 tiles), or a rectangle for several side by side. A stop or platform built right beside another is the same station. A train loads much more slowly at a platform shorter than it is. **Remove** takes a whole station with its track.
- **Rail depot**: click next to the end of a track.
- **Signal**: click plain track. Click again to turn it; yellow is one-way, white two-way.
- **Train**: click a depot, pick an engine and carriages and buy. Press **Add orders** and click stations or depots, then **Start**. Trains cannot turn 90 degrees. Without signals a whole line between stations takes one train at a time.
- **Truck stop**: click a road within 3 tiles of an industry or houses.
- **Truck**: click the stop to load at, then the stop to deliver to.
- **Road depot**: click open ground next to a road. Buying a bus or truck needs a depot connected by road; one is there from the start.

## Cargo and industries

The game starts with the **Oil Town** economy: 23 kinds of industry and 24 cargoes on an 80 by 80 map. Pick **Look** and click an industry to see what it takes and makes. A good first chain:

1. **Oil wells** make crude oil. Truck it to the **oil refinery**.
2. The refinery makes light oil, heavy oil, naphtha and refinery gas. Truck any of them on: light and heavy oil to the **fuel terminal** on the shore, heavy oil to the **power station**.
3. Go further: naphtha and refinery gas feed the **cracking plant**, and in time you can make petrol for the town's **petrol station**.

When two stops could trade more than one cargo, the panel asks which one the truck carries. Cargo goes by truck only for now; trains still carry passengers only.

How Oil Town behaves:

- A processor turns more of a delivery into goods the more of its cargoes you have supplied in the last three months or so. Some need all of them first, and keep a little of each until then.
- Coal mines, gas wells, oil wells and the desalination plant make more while you deliver engineering supplies to them. The trading port does the same for the goods you export through it.

For the earlier small economy (coal, wood and goods), set `"economy": ""` in `settings.json`.

It works the way OpenTTD does, in our own code:

- An industry sends nothing to a stop until a truck has visited it, so the first trip leaves empty unless **wait for a full load** is ticked.
- Each stop has a rating. Frequent visits and little waiting cargo raise it, and a better rated stop is sent more. Neglected cargo is lost.
- Pay grows with distance and drops if the cargo is slow.

- Raw industries raise or cut output now and then, more often raising it if you carry most of it away. One that sinks to almost nothing closes, and so can a sawmill nobody supplies for five years.
- Vehicles are bought through a road depot and drive out of it. Selling one sends it back there first.
- Vehicles queue behind one that is loading or unloading at a stop.

- New industries open over time, mostly to replace closed ones on a map this small.
- Vehicles lose reliability and can break down. About every 90 days each one visits a depot to be serviced. In `settings.json`, `vehicleBreakdowns` is 0 (off), 1 (reduced) or 2 (normal).

**Finances** shows what each year earned and cost, and lets you borrow or repay money. Loan interest is charged every month. Money amounts and prices follow OpenTTD's default low-cost settings.

## Compared with OpenTTD

Built to behave like OpenTTD, with our own code:

- A stop reaches 3 tiles in each direction and must be on straight road.
- Unlike OpenTTD, road can also run diagonally: drag the Road tool across the grid. Stops fit on straight diagonal stretches too.
- Nobody queues at a stop until a bus has called there.
- Stops have a rating that rises with frequent pickups, short queues and new buses. It decides how many people travel.
- Buses load a few people at a time, carry 31 and drive about a tile a second.
- Fares grow with distance and shrink with travel time.
- Track comes in OpenTTD's six pieces per tile, so side-by-side lines stay separate and diagonals work. Trains cannot turn 90 degrees.
- Track crosses straight road at level crossings.
- Stations have platforms, reach 4 tiles and share ratings with bus stops.
- Trains turn round with the engine leading, and are slowed by short platforms.
- Path signals, one-way and two-way. Without signals a second train waits until the line is free.
- Trains are bought in depots and follow orders, with full load. Engines appear in their year.
- Adjacent stops and platforms make one station.
- Track, station, train and running costs use OpenTTD's low setting.
- Loans, monthly interest (also on an overdraft), the monthly company fee and prices use OpenTTD's default amounts.

Still different:

- The map is flat, with one lake, two towns that do not grow, and a starter road and bus.
- Buses need no depot or orders, and can be sold anywhere for their current value.
- Road joins its neighbours by itself, and towns do not object to what you build.
- Trains have no acceleration, breakdowns or crashes, and only path signals. Remove takes a whole station, or all track on a tile.
- Road vehicles do not yet wait at level crossings; that comes with the cargo work.
- Finances do not split fares and running costs by vehicle type.
- Only the default low-cost price level exists, with no inflation or recessions.
- The starter bus is free, so it sells for nothing.

## Change numbers without code

Edit `Assets/Resources/settings.json` (bus speed, fares, loan interest, map seed and so on), then press Play again.

Cargo and industries are in `Assets/Resources`: `content_oiltown.json` for Oil Town and `content.json` for the small economy. Edit them to change things or add your own, or add a `content_<name>.json` and set `"economy": "<name>"`:

- To add a **cargo**, copy a line in `cargo` and give it a new `id`, `name` and `basePayment` (higher pays more).
- To add an **industry**, copy a line in `industries`. `accepts` lists the cargoes it takes and `produces` the ones it makes. A raw source only has `produces`, where `amount` is how much it makes about every 7 seconds. A processor has both: `eighths` is how much of a delivery that cargo lets it convert (8, the default, is all of it) and `amount` is how many eighths of that come out as each product. `needsAll` makes it wait for every input. `boost` makes it a raw source that makes more while supplied. `place` can be `water` or `town`. `shapes` lists its possible ground plans: rows separated by `/`, with `X` for building and `.` for open ground. `count` is how many appear on the map.

If the file has a mistake, the game says what is wrong in the panel.

## Layout

| Folder | What is in it |
|---|---|
| `Assets/UnityTTD/Core` | Game logic in plain C#, one folder per module. No Unity code. |
| `Assets/UnityTTD/Game` | Drawing, camera and on-screen panel. |
| `Assets/UnityTTD/Tests` | Game logic tests. Run them in Unity's Test Runner, or with `dotnet test tools/CoreTests`. |

Unity creates `.meta` files the first time it opens the project. Commit them.

## Licence

GPL version 2.

The Oil Town cargoes and supply chain follow [FIRS OilTown](https://github.com/TepacheLoco/firs-oiltown) by TepacheLoco, a fork of [FIRS](https://github.com/andythenorth/firs) by andythenorth and contributors (GPL version 2). The code is our own.
