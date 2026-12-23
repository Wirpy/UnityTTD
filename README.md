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

## Cargo and industries

Trucks take coal from the coal mine to the power station, wood from the forest to the sawmill, and goods from the sawmill to a town. The sawmill only makes goods from wood you deliver.

It works the way OpenTTD does, in our own code:

- An industry sends nothing to a stop until a truck has visited it, so the first trip leaves empty unless **wait for a full load** is ticked.
- Each stop has a rating. Frequent visits and little waiting cargo raise it, and a better rated stop is sent more. Neglected cargo is lost.
- Pay grows with distance and drops if the cargo is slow.

Not yet like OpenTTD: industries are one tile, their output never changes and they never close; there are no road depots; trucks do not queue at a stop.

## Change numbers without code

Edit `Assets/Resources/settings.json` (bus speed, fares, map seed and so on), then press Play again.

Edit `Assets/Resources/content.json` to change cargo and industries, or to add your own:

- To add a **cargo**, copy a line in `cargo` and give it a new `id`, `name` and `basePayment` (higher pays more).
- To add an **industry**, copy a line in `industries`. `produces` is a cargo id or `""`. `accepts` is a list of cargo ids. An industry with both turns deliveries into its product. `unitsPerBatch` is how much it makes about every 7 seconds. `count` is how many appear on the map.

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
