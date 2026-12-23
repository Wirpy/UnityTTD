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
- **Truck stop**: click a road within 3 tiles of an industry.
- **Truck**: click the stop to load at, then the stop to deliver to.

## Cargo and industries

Trucks take coal from the coal mine to the power station, wood from the forest camp to the sawmill, and goods from the sawmill to the warehouse. The sawmill only makes goods from wood you deliver. Trucks wait until they are full, and pay more the farther they carry.

## Change numbers without code

Edit `Assets/Resources/settings.json` (bus speed, fares, map seed and so on), then press Play again.

Edit `Assets/Resources/content.json` to change cargo and industries, or to add your own:

- To add a **cargo**, copy a line in `cargo` and give it a new `id`, `name` and price.
- To add an **industry**, copy a line in `industries`. `produces` is a cargo id or `""`. `accepts` is a list of cargo ids. An industry with both turns deliveries into its product. `count` is how many appear on the map.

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
