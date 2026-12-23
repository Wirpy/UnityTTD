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
- **Truck stop**: click a road within 3 tiles of an industry or houses.
- **Truck**: click the stop to load at, then the stop to deliver to.
- **Depot**: click open ground next to a road. Buying a bus or truck needs a depot connected by road; one is there from the start.

## Cargo and industries

Trucks take coal from the coal mine to the power station, wood from the forest to the sawmill, and goods from the sawmill to a town. The sawmill only makes goods from wood you deliver.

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
- Nobody queues at a stop until a bus has called there.
- Stops have a rating that rises with frequent pickups, short queues and new buses. It decides how many people travel.
- Buses load a few people at a time, carry 31 and drive about a tile a second.
- Fares grow with distance and shrink with travel time.
- Loans, monthly interest (also on an overdraft), the monthly company fee and prices use OpenTTD's default amounts.

Still different:

- The map is flat, with one lake, two towns that do not grow, and a starter road and bus.
- Buses need no depot or orders, and can be sold anywhere for their current value.
- Road joins its neighbours by itself, and towns do not object to what you build.
- Bus speed gives no rating bonus, and people waiting at a badly rated stop do not give up.
- Adjacent stops do not merge into one station.
- Finances do not split fares and running costs by vehicle type.
- Only the default low-cost price level exists, with no inflation or recessions.
- The starter bus is free, so it sells for nothing.

## Change numbers without code

Edit `Assets/Resources/settings.json` (bus speed, fares, loan interest, map seed and so on), then press Play again.

Edit `Assets/Resources/content.json` to change cargo and industries, or to add your own:

- To add a **cargo**, copy a line in `cargo` and give it a new `id`, `name` and `basePayment` (higher pays more).
- To add an **industry**, copy a line in `industries`. `produces` is a cargo id or `""`. `accepts` is a list of cargo ids. An industry with both turns deliveries into its product. `unitsPerBatch` is how much it makes about every 7 seconds. `shapes` lists its possible ground plans: rows separated by `/`, with `X` for building and `.` for open ground. `count` is how many appear on the map.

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
