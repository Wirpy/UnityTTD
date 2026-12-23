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

**Finances** shows what each year earned and cost, and lets you borrow or repay money. Loan interest is charged every month. Money amounts and prices follow OpenTTD's default low-cost settings.

## Compared with OpenTTD

Built to behave like OpenTTD, with our own code:

- A stop reaches 3 tiles in each direction and must be on straight road.
- Unlike OpenTTD, road can also run diagonally: drag the Road tool across the grid. Stops fit on straight diagonal stretches too.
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

## Layout

| Folder | What is in it |
|---|---|
| `Assets/UnityTTD/Core` | Game logic in plain C#, one folder per module. No Unity code. |
| `Assets/UnityTTD/Game` | Drawing, camera and on-screen panel. |
| `Assets/UnityTTD/Tests` | Game logic tests. Run them in Unity's Test Runner, or with `dotnet test tools/CoreTests`. |

Unity creates `.meta` files the first time it opens the project. Commit them.

## Licence

GPL version 2.
