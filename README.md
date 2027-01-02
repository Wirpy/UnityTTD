# UnityTTD

A transport game in Unity, modelled on how OpenTTD plays. It has its own C# code and is not identical to OpenTTD.

## Play it

1. In Unity Hub, choose **Add > Add project from disk** and pick this folder (Unity 6.3 LTS).
2. If asked about the editor version, pick your installed 6.3.
3. Press **Play**. The game builds itself, so the empty scene is fine. A start menu appears: pick **New game**.

You should see several towns, a road joining two of them and a red bus that earns money. Right-drag moves the map (Ctrl+right-drag or the middle button turns it), the wheel zooms to the pointer, and the arrow keys move too.

With the **Look** tool, click something to open its window, as in OpenTTD: a vehicle, the name of a town, station or sign, or a station, depot, hangar, industry or headquarters itself. The **Options** menu on the toolbar hides or shows town and station names. The **Query** tool tells what a tile is, who owns it, which council has a say and what a station there would accept and supply.

The screen is laid out as in OpenTTD. The **main toolbar** across the top has pause, fast forward (on and off), the menus, the lists and windows, zoom, and a button for each construction toolbar: rail, road, tram, water, air and landscaping. Beside the status bar, the **speed buttons** show and set pause and 1, 2, 4, 8 or 16 times speed (Space pauses; Tab turns fast forward on and off, Shift+Tab and Ctrl+Tab make it faster and slower). The **status bar** at the bottom has the date, the latest news and your money; click the last two for the news and the finances. Construction toolbars open at the top right, one under another, and what a tool needs to be told (kind of rail, which bus, the depot's engines) opens under them. The **Finances** and **Company** buttons open your own company's window on a left click and list the companies on a right click. The **Graphs** button picks which graph. Rest the mouse on an icon for its name, press a tool a second time or close its toolbar to put it down. A tool's shortcut key opens its toolbar.

**Windows** are dragged by their title and resized by the bottom right corner, which is remembered (press the corner twice for the usual size). The boxes at the right of the title put a window back to its usual size, roll it up and pin it, so that Delete leaves it open; Shift+Delete closes pinned ones too. Big events come up as **newspaper** cards at the right edge: click one to go there. What you earn and spend floats up from where it happened. **Options** turns those two off, and also OpenTTD's pixel font and shortcut keys; without the last, WASD moves and most tools have a letter. A right click shuts a window that is not pinned, and Esc shuts them one at a time, the last used first, before it opens the menu. Rest the mouse on a button to see its shortcut key.

Pick a tool, then click the map:

- **Before you build**, lines on the ground show what a click or drag will lay, white if it can be done and red if not or if it takes away. The price is beside the mouse.
- **Track and road directions**, as in OpenTTD: the rail toolbar has a button for each of the four directions and **Autorail**, which lays a straight or diagonal line from where the drag began, snapping towards the mouse, and **Curved autorail**, where the track follows the way you drag, round bends; road and tram have two directions and **Autoroad**, which does the same. Road is built when you let go. With a building tool picked, **Remove** turns it to taking away.
- **Slopes**, as in OpenTTD: road and track lie on the ground where that keeps them from tilting sideways, and otherwise get a ramp or a level foundation by themselves. Where neither fits, the tile is refused.
- Where a drag of rail would meet a cliff or the wrong slope, the tile in the way is outlined red. If levelling gets round it, the tiles to level are outlined yellow with the price of both, and letting go does both. **Options** turns that off. It needs the price preview to be on.
- **Through points** (the button after **Autorail** and **Autoroad**): click to set points, and the line runs through them, straight and diagonal. Drag a point to move it, drag the line to add one in the middle, right click a point to remove it. **Enter** or **Build** builds it, and **Esc** clears the points. Right click the line to bend that stretch the other way. Double click the last point, or press **Only move points**, to stop adding points and just drag the ones there are. Track bends an eighth of a turn at a time through them.
- For a line with bends, use **Through points** or **Curve**. Holding **Ctrl** turns the rail, road, tram or signal tool to taking away, and the lines turn red.
- A short **right click** on the map puts the tool away; holding and dragging still moves the map.
- **Road** and **Remove**: click or drag. Where a tile holds several pieces of track, **Remove** takes the one you click nearest, or the one the drag runs along.
- **Turn a train round** with the button in its window. In a depot, Ctrl+click an engine or wagon to face it the other way.
- **Demolish** (landscaping): drag over an area to clear everything there that you may.
- **Raise land** and **Lower land**: click a corner, or drag over an area to level it one step above or below where you start.
- **Water** (sea, rivers, lakes, your own canals and bog pools) is filled in by raising, lowering or levelling the land over it, with no demolishing first. OpenTTD makes you demolish rivers and canals.
- **Bridges**: with another kind picked in the bridge tool, resting on a bridge shows it, and a click replaces it for its price. A bridge end on an awkward slope gets a foundation.
- A road drag that would meet a cliff at a bend levels the ground first, with the price shown, unless **Options** turns levelling off.
- **Stop**: click a straight road, or the ground beside a road for a bay that vehicles turn into (**Truck stop** too). **Remove** takes a stop down.
- **Bus**: pick a bus in the window under the toolbar (the newest is picked for you), then click two stops that a road connects.
- **Rail**: drag across open ground, straight or diagonally. A click lays the piece nearest the mouse. Track can cross a straight road at a right angle.
- **Curve**: drag from where the curve starts to where it should end. It builds a quarter circle 2 to 6 tiles wide, or straight track if you drag straight. Right click while dragging turns it the other way round. It lays a ramp or foundation where the ground needs one. **Remove** takes the whole curve. The wider it is, the faster trains take it.
- **Station**: its window sets the way platforms run, and their number and length, for building with one click, or **Drag and drop**. To drag, keep that on. Then drag a line for one platform (up to 12 tiles), or a rectangle for several side by side. A stop, platform, dock or airport built right beside another is the same station, and they share their passengers and waiting cargo. A train loads much more slowly at a platform shorter than it is. **Remove** takes a station apart one tile at a time, with its track.
- **Join stations**: click a station, then the one it is to be part of; they need not touch. The **Stations** list can rename a station.
- **Shaped bridges and tunnels** (rail): in the rail bridge or rail tunnel tool, tick **Drag any shape**, set how many levels to climb or go down, and drag from where the track starts. It can bend, climb and branch, passes over or under things, and dives into hills. Ctrl+click lifts a piece. It takes signals (click or drag with **Signal**) and stations (build the track first, then drag **Station** along a level straight stretch of it; in a tunnel, with the underground view on), but no waypoints or depots. Computer companies use it for a railway that straight bridges and tunnels cannot get through, or only by a long way round.
- **Shaped bridges and tunnels** (road and tram): the same tick box in the road bridge or road tunnel tool. Vehicles drive from the ordinary road at one end to the ordinary road at another, and level pieces that meet make a junction. No stops, depots or waypoints go on it. For trams, lay **Tramway** up to a ramp and click the ramp: the whole of what joins it gets tramway. **Remove** on a ramp takes the tramway, then the road a piece at a time.
- **S-bends and slopes**: with **Curve**, end the drag one tile to the side to shift a line with a gentle S-bend. Curves, diagonal track and diagonal road can climb a hillside, which OpenTTD does not allow. While you drag track, only the tiles in the way turn red, and the reason is beside the mouse.
- **Rail depot**: click next to the end of a track. Its window can set which way it faces; **Automatic** finds the track.
- **Signal**: pick a kind (path, block, entry, exit or combo), then click plain track, or the end of a rail bridge or tunnel to signal its whole length. Click again to turn it. Drag along track to put one every 4 tiles (`dragSignalSpacing` in `settings.json`). Path signals are yellow if one-way and white if two-way; the others are square and coloured by kind. Signals put up before 1950 are old arm semaphores (`semaphoreBuildBefore` in `settings.json`).
- **Stuck trains**: a train that cannot get on turns round after a while (15 days at a one-way block signal, 41 at a two-way one, 30 waiting for a path, at once if another train faces it across a two-way block signal). OpenTTD ships with this off: set `reverseAtSignals` to `false` in `settings.json` for that.
- **Overtaking**: buses and trucks pass slower or standing vehicles on a straight stretch of plain road with nothing else on it, and otherwise follow them. Trams do not pass.
- **Other companies' roads**: as in OpenTTD, you can put drive-through stops on them and cross them with track (`roadStopOnCompetitorRoad` and `crossingWithCompetitor` in `settings.json`).
- **Traffic side**: the new game screen chooses whether road vehicles keep right or left. Signals stand on the same side.
- **Waypoint**: click straight road or track, then add it to a vehicle's orders to route it that way. Drag across tracks side by side for one rail waypoint over all of them; a train may pass any of them.
- **One-way**: click straight road. Click again to turn the direction, and once more for two-way.
- **Convert rail**: pick a kind of rail, then drag over your track. Electric rail, monorail and maglev appear when their first engines do.
- **Orders**: click a bus or truck to see its orders. Press **Add orders** and click stops, road depots or road waypoints.
- **Train**: with **Look**, click a depot, press **New vehicles** and buy an engine, then carriages and wagons, which join it. A train stopped in a depot can be changed at any time (below). Press **Add orders** and click stations, depots or waypoints, then **Start**. Trains cannot turn 90 degrees. Without signals a whole line between stations takes one train at a time.
- **Truck stop**: click a road, best within 3 tiles of an industry or houses. People are only paid for where enough of them live: two small houses or one tall building in reach, or an airport.
- **Truck**: click the stop to load at, then the stop to deliver to. If there is more than one cargo or truck to choose from, pick one in the window under the toolbar.
- **Newer buses and trucks**: as in OpenTTD's temperate climate, there are four buses over the years and three trucks for each cargo, each faster and roomier. Trucks start in 1935. To upgrade the ones you have, use **Replace** at the bottom of the road vehicle list; they change at a depot.
- **Road depot**: click open ground next to a road. Buying a bus or truck needs a depot connected by road; one is there from the start.
- **Level land**: drag over an area; it takes the height of the corner where you start.
- **Plant trees** and **Buy land**: drag over an area. Towns cannot build on your land. **Remove** sells it.
- **Sign**: click to put up a sign, or click a sign to change or remove it.
- **HQ, colour**: click to build your 2 by 2 headquarters, or elsewhere to move it (1% of your company's value). It grows as you do better, sends a few passengers and some mail to stations that reach it, and more as it grows. The same window sets your company colour.

- **Ctrl**, as in OpenTTD: a land, trees or buy-land drag covers a diagonal area; **Road** removes; dragging **Rail** or **Signal** removes; a new stop or station can then be joined to a distant one; and **Send to a depot** only services the vehicle.
- **More building**: raising the sea makes land; stops and platforms go under a bridge at least two levels up; dragging another kind of bridge over one replaces it; **Trees** offers a kind and a scattered forest; **Signal** offers lights or semaphores and the drag spacing.
- **Unbunch**: a depot order can hold vehicles that share orders until they are spaced out.

Trains, buses, trucks and trams gather speed from a standstill. A train with a weak engine or a long load takes longer.

## Self-test

On Windows, `tools\selftest.ps1` builds the game, times frames, compares pictures and plays a few scenarios, then prints one page. See [docs/SELFTEST.md](docs/SELFTEST.md).

## Menu and sound

The start menu has **New game** (map width and height, how many towns, landscape, terrain, sea and which edges have it, how many industries, starting year (any from 1920 to 2090), town road layout, vehicle breakdowns and map number; **Custom** takes an exact number of towns or industries or a mountain height up to 255, and **More land options** has the smoothness and variety of the hills and the share of the map that is water, as OpenTTD does), **Load game**, **Options** (sound volume and which sounds play) and **Quit**. During a game, press **Esc**, or use the menus on the toolbar; the game waits while the menu is open. What you pick on the new game screen replaces those values in `settings.json`.

All sounds are made by the game's own code (`Core/Audio/SoundSynth.cs`), so there are no sound files or extra licences. To use your own, put an audio file in `Assets/Resources/Sounds/` named after the sound, for example `Cash.wav`; the names are in `Core/Audio/SoundId.cs`. The game has four tunes of its own, also made by code (`Core/Audio/MusicSynth.cs`). **Options** turns music on or off, sets its volume and skips to the next tune. **Music player** under the sound button picks a track, keeps two playlists of your own and can shuffle. Crashes and explosions, and industries and farm animals in view, each have their own switch. Put audio files in `Assets/Resources/Music/` to play those instead.

The game's name is set in one place, `Core/GameInfo.cs`.

## Warnings

As in OpenTTD, the news tells you when a vehicle is lost, loses money over a year, grows old, waits in a depot or has bad orders, when one of your stations starts or stops accepting a cargo, and a month before an industry closes. The finances window opens when a year ends, which **Options** can switch off.

## Smoke and explosions

As in OpenTTD, steam engines puff, diesels smoke as they get going, electric engines spark, broken down vehicles and aircraft in trouble smoke, the power station's chimney smokes, and crashes, disasters and clearing with **Remove** go off with a bang. Monorail and maglev engines and road vehicles show nothing unless broken down or destroyed, and ships none at all. **Options** switches it all off.

## Map size

As in OpenTTD, each side of a map can be 64, 128, 256, 512, 1024, 2048 or 4096 tiles, and the two can differ. The first two towns stand by the middle of the map.

Above 128 by 128, only the land around the camera is drawn in detail, with a rough picture of the rest under it, and you cannot zoom out as far. Click the small **Map** to jump across, or hold Shift with the arrow keys to move faster. Above 256 by 256, computer companies plan one thing per step instead of a whole move at once, and only deliver to the few industries and towns nearest to what they carry.

Very large maps are heavy: 4096 by 4096 takes about a minute to make, several gigabytes of memory, and a few seconds for each save.

## Save and load

**Save game** in the menu stores the game under a name you pick (the in-game date is suggested), and **Load game** lists your saves, newest first. A loaded game carries on exactly as the saved one would have, with the settings and industry list it was saved with. Saves are `.uttd` files in the `saves` folder of Unity's persistent data path. They are our own format. OpenTTD cannot load them, and from an OpenTTD save only the map can be brought over (see **OpenTTD maps**).

When adding something to the game, save it in `Assets/UnityTTD/Core/Save/SaveState.cs`. A test fails if a field is missed. Older saves must keep loading, so read each new name with a fallback.

## Economy, time and limits

As in OpenTTD, the new game screen picks the **Economy**: **Smooth** (industries change their output a little, fairly often), **Original** (rarely, but it doubles or halves) or **Frozen** (no changes or closures; new industries still open). **Time told in** can be **Minutes** instead of days: durations are shown in minutes and seconds, a company's books are numbered periods of about 12 minutes, and you choose how long a calendar year takes, or stop the date altogether. The year decides which vehicles there are.

**Game settings** also has the cargo that towns and industries make (15% to 300%), how fast cargo ages, how much freight weighs in trains, and the most trains, road vehicles, ships and aircraft a company may have. In `settings.json` these are `economyType`, `timeInMinutes`, `minutesPerYear`, `townCargoScale`, `industryCargoScale`, `cargoAgeing`, `freightWeight`, `maxTrains`, `maxRoadVehicles`, `maxShips` and `maxAircraft`.

## Vehicle models come and go

As in OpenTTD, each game shifts when new models appear and how reliable they are. A new one is offered to one company for a year first, and old ones are withdrawn from sale; those you own keep running. `modelVariation` and `neverExpireVehicles` in `settings.json` switch these off.

**Autoreplace** and renewal: how long before or after the end of its life a vehicle is renewed, and how much money that must leave, are each company's own choice, set where the replacements are. Groups can sit inside other groups, and a replacement set for a group covers those inside it. A group can be told to leave such rules alone. A company or a train group can be told to drop wagons so that a longer new engine does not make a train longer.

Each vehicle can be given a name and its own service interval in the details of its window. Passenger aircraft carry mail besides their people. Monorail and maglev wagons hold more.

## Running a big company

The toolbar opens the **Vehicles**, **Stations**, **Towns**, **Industries**, **Subsidies**, **Graphs**, **News**, **Map**, **Chain** and **Keys** windows. Several windows can be open at once: drag one by its title, and close it with the **x** left of the title, or all of them with Delete. The vehicle, station, town and industry lists can be filtered by text and sorted.

- **Vehicles**: lists with each vehicle's profit, clone and sell, your own groups, and start, stop or send home every train, ship or aircraft in a group. Buses, trucks, trains, trams, ships and aircraft are all listed. Trains can have an engine replaced, and ships and aircraft their type, for all of them or one group; they call at a depot or hangar and carry on. Old vehicles can be renewed automatically. A truck can be refitted to any cargo; those its stops can handle are listed first. It pays for the change at the depot.
- **Orders** (on any vehicle in that list): orders can be moved up and down or inserted; a train can wait until all its cargoes are full or any one of them; a place order can refit, go to the nearest depot, call at every stop or station passed on the way, and say where along a platform a train stops; a timetable can cap the speed on a leg and start on a later date; what to load and unload at each place; conditional orders that jump to another order by load, reliability, best reliability, top speed, age, life left or service; a timetable, typed in or timed from one round; and orders shared between vehicles or copied from one.
- **Towns**: advertise, put up a statue, fund new buildings or bribe the council, and found new towns. **Road reconstruction** digs up streets near the centre for six months; vehicles go round, or wait if there is no other way. **Exclusive transport rights** last a year, during which only your stations are sent the town's passengers and cargo, unless a rival bribes the council. `fundRoads` and `exclusiveRights` in `settings.json` turn these two off.
- **Industries**: pay for a new one. Mines, farms and wells cannot be bought, as in OpenTTD, unless `prospecting` is `true` in `settings.json`. Founding towns is off by default too (`foundingTowns`).
- **Subsidies**: the first to carry what is offered is paid extra for a while.
- **Graphs**: income, profit, deliveries, company value and what each cargo pays.
- **Map**: a map as large as you make its window; click it to move there, and roll the wheel to zoom. Its views are terrain, vehicles, industries, routes, owners, vegetation and cargo flow. Cargo flow draws a line between stations your vehicles run between: thicker the more was carried last month and this one, green with room to spare, red when full, grey before anything has run. **Show on the main map** draws it over the game too.
- **Chain**: which industry makes what and who takes it.
- **Shortcut keys** (in the **Help** menu): what every key does.

A **depot's window** shows what stands in it as pictures. Click a vehicle to open it, or its flag to start or stop it. Drag engines and wagons between trains, or onto the top button at the side to sell them; with Ctrl, everything behind the one dragged comes too. The other buttons sell everything, replace models, start or stop all, and **Clone** a vehicle clicked next (Ctrl shares its orders).

The list of **New vehicles** can be sorted, filtered by cargo and searched. Models can be hidden from it or given names of your own, on this computer only.

A **vehicle's window** has a view that stays on it, buttons down the side to find it (with Ctrl, to follow it), send it to a depot, refit it and give it orders, and a bar at the bottom that says what it is doing and starts or stops it.

## Town, station and industry figures

- A **station** or **truck stop** window says what it accepts.
- A **town** window shows last month's passengers and mail (how many were made and how many your stations got), how often the town grows and how many stations are in use there.
- An **industry** window shows what it made last month, how much of it was carried away and what was delivered to it.
- **Cargo graph** in any of these windows shows the figures month by month for up to two years. They start from zero in an older save.
- Towns, depots, waypoints and buoys can be **renamed**. A waypoint or buoy opens when clicked.
- The new game screen offers town names in the manner of ten languages, all made up by us.
- Houses are of their time, as in OpenTTD: each is built in a style of that year and keeps it until the town replaces it, so there are no tall buildings before 1963. Houses in an older save keep their looks.

## While building

Holding the mouse still with a building tool shows what it would cost, or why it cannot be done. Station tools also outline their reach and say what would be accepted and supplied; a station's window can show its reach too. X makes things see-through, and **See-through options** (Ctrl+X) picks which kinds are solid, thinned or hidden, and which X leaves alone. **Underground view** (Ctrl+U, or the **Options** menu) turns the land into a grid of lines, sees through what stands on it and shows each tunnel along its whole length; it comes on by itself while the camera follows a vehicle through a tunnel. **Screenshot** in the toolbar's **Help** menu saves a picture without the panels, Ctrl+S one with them, both in the `screenshots` folder of Unity's persistent data path.

**Report a bug** (Ctrl+M, or the **Help** menu) holds the picture on the screen still so you can draw on it. **Copy picture** copies it with the map, date and tiles written under it, ready to paste (Windows). **Copy details** copies the same as text with the diagnostics. Both are also saved in the `bugs` folder of Unity's persistent data path.

**Game settings** in the Esc menu changes the rules of the running game. Its sandbox switches give unlimited money, or every vehicle, bridge and airport whatever the year, let **Remove** take down industries with no council objecting, hold every station rating at full, and let you set what a raw industry makes (in its window). The same screen jumps to another year and, on one computer, lets you play as another company. A game that has used any of these keeps no high score. **Options** sets the language, currency, speed units, names on the map, building estimates, the camera, autosave (every 10 minutes unless changed) and which news to show.

German, French and Swedish cover the menus, tools, buttons and window names; longer messages, news and some window text are still in English. A language is one file in `Assets/Resources/Lang`.

**High scores** lists the best performance ratings from this computer, each with a title. A game is entered when you leave it, and at the end of 2050.

Prices and effects follow OpenTTD, so funding an industry costs hundreds of thousands and founding a town millions; `foundTownCost` in `settings.json` changes the latter.

## Looking around

- **Sign list** (in the map button's menu) finds signs by name. Signs can be moved: press **Move** and click the new place. So can the name of a station, or of a rail waypoint over several tracks: press **Move name** in its window.
- **Extra viewport** (the same menu) opens a second view in a window. Drag in it to look around, roll the wheel to zoom, or fix it to where the main view is.
- **Whole map screenshot** (in the **Help** menu, or Ctrl+G) saves a picture of all of the map. It is drawn a piece at a time, which takes a while on a large map; Escape cancels it.
- **Shortcut keys** (in the **Help** menu) lists every key. Click one to change it, and reset it or all of them in the same window.
- While you drag out track, road or an area, a box by the mouse says how long or large it is and how much higher the end is.

## Frame rate and diagnostics

**Frame rate counter** in the **Help** menu (Ctrl+Shift+F) shows frames a second, the time of a frame and how fast the game is running in the corner. **Frame rate** (Ctrl+F) opens a window with the time each part of the game takes (now, average and worst, with a graph of the one you click), what Unity draws and how much memory is used, and the number of errors. **Copy report** puts all of it on the clipboard with a line about your computer, to paste into a bug report. Unity only counts draw calls and triangles in the editor and in development builds.

## Your company

- The company window has the manager's face, which you can change part by part or by number, a second colour for the roofs of your vehicles, colours for groups of vehicles, and a count of the track, road, water and stations you own with what each costs a month.
- A timetable in a vehicle's orders window shows the dates it is expected to arrive and leave, or the scheduled ones.
- The station list can be narrowed to kinds of station and to the cargoes they handle.

## Cargo and industries

Trucks take coal from the coal mine to the power station, wood from the forest to the sawmill, and goods from the sawmill to a town. The sawmill only makes goods from wood you deliver.

Trains carry cargo too. A train station takes and receives whatever is within 4 tiles of it, and a wagon holds one kind of cargo.

Other chains, as in OpenTTD's temperate climate:

- Oil wells (none open after 1950) and oil rigs (from 1960, at sea) send oil to the refinery, which makes goods.
- Farms make grain and livestock, and the iron ore mine feeds the steel mill. The factory turns grain, livestock and steel into goods.
- Banks in towns send valuables to each other.
- Houses send mail to stations that have been visited, and take it from them.

The oil rig's oil can only be collected by ship.

It works the way OpenTTD does, in our own code:

- An industry sends nothing to a stop until a truck has visited it, so the first trip leaves empty unless **wait for a full load** is ticked.
- Each stop has a rating. Frequent visits and little waiting cargo raise it, and a better rated stop is sent more. Neglected cargo is lost.
- What waits can be seen: heaps, sacks, logs, barrels, crates, animals and chests on platforms, truck stops, docks and airports, and people at passenger stops. They grow in steps as more waits. An industry also shows a pile along the edge of its ground while much of what it makes is not taken away. That pile is only a picture: as in OpenTTD, an industry stores nothing.
- Pay grows with distance and drops if the cargo is slow.

- Raw industries raise or cut output now and then, more often raising it if you carry most of it away. One that sinks to almost nothing closes, and so can a sawmill nobody supplies for five years.
- Vehicles are bought through a road depot and drive out of it. Selling one sends it back there first.
- Vehicles queue behind one that is loading or unloading at a stop.

- As in OpenTTD, related industries, such as a coal mine and a power station, are built more than 14 tiles apart. New industries open over time, mostly to replace closed ones on a map this small.
- Vehicles lose reliability and can break down. Each visits a depot to be serviced now and then: every 150 days for trains and road vehicles, 100 for aircraft and 360 for ships. They wear out faster once past their life, and ships break down much less. In `settings.json`, `vehicleBreakdowns` is 0 (off), 1 (reduced) or 2 (normal).

**Companies** has the league table, each company's performance rating (nine measures adding up to 1000, as in OpenTTD) and, under **Your company**, its name, its manager's name and a colour for each kind of vehicle. **Graphs** compares companies' income, profit, deliveries, value and rating, and shows what each cargo pays.

When a vehicle hands cargo or passengers on with a transfer order, it is credited with 75% of what the trip so far is worth, and the one that delivers them gets the rest. The company is paid on delivery.

Upkeep of track, road, signals, stations, canals and airports is off, as in OpenTTD. Switch it on under **Game settings**, or with `infrastructureMaintenance` in `settings.json`.

**Finances** shows what each year earned and cost, with fares and running costs split by trains, road vehicles, aircraft and ships, and lets you borrow or repay money. Loan interest is charged every month. Money amounts and prices follow OpenTTD's default low-cost settings.

As in OpenTTD, the new game screen sets the money difficulty: the largest loan (100,000 to 1,000,000), interest of 2, 3 or 4% (which also sets how fast inflation runs), and low, medium or high prices for building and vehicles, and separately for running costs (`maxLoan`, `loanInterestPercentPerYear`, `buildingCosts` and `runningCosts` in `settings.json`).

## Trams, ships and aircraft

- **Tramway**: click or drag, on roads or open ground. Click the end of a road bridge or tunnel to carry it over or through, or lay it straight across a railway for a level crossing. **Tram depot** beside it, a **Bus stop** on a straight piece, then **Tram** and click two stops. Trams carry 45 and are faster than buses.
- **Canal**: dig water on flat ground, at any height. **Lock**: click a slope that rises one way, to take ships up or down a level.
- **Dock**: click land beside water. As in OpenTTD, a station last served by ship keeps its rating four times as long between visits. **Ship depot** and **Buoy**: click water.
- **Ship**: with **Look**, click a ship depot, press **New vehicles** and buy a ferry, hovercraft, cargo ship or tanker, fitted for passengers or one cargo (a tanker takes only oil). **Add orders**, click docks, buoys or depots, then **Start**.
- **Aqueduct**: drag from a slope on one side of a valley to the slope facing it. Ships sail across; **Remove** an end to take it down.
- **Airport**: pick a kind and click the corner of level ground. A town takes two at most. Metropolitan and international airports have two runways, the intercontinental four. Heliports, helidepots and helistations take helicopters only; the last two have a hangar.
- **Aircraft**: with **Look**, click an airport and press **New vehicles** to buy one, give it orders and start it. Planes circle while the runways for landing or the gates are busy.
- **Closing an airport**: its station window has **Close airport**. Aircraft coming there circle until it opens or their orders change; those on the ground can still leave.
- **Oil rigs**: helicopters of any company can be ordered to one, by clicking the rig while adding orders, and take its crew and cargo like a ship does.
- A ship or aircraft stopped in its depot or hangar can be refitted there to carry something else, for nothing. What was aboard is lost.
- An industry with the id `oil_rig` gets a dock of its own in the water beside it.

- Ships and aircraft lose reliability like other vehicles. A broken down ship lies still until it is repaired. An aircraft with a fault flies at half speed to the next airport and into its hangar. Ships go to a depot for servicing when they can reach one.
- Planes can crash on landing, which destroys the plane and whatever was waiting at the airport. `planeCrashes` in `settings.json` is 0 (never), 1 (reduced) or 2 (normal). Jets landing at a small airfield or commuter airport are in far greater danger, whatever the setting.
- A train in a depot can have its carriages and wagons refitted to another cargo, for an eighth of the price of each new car.

- Tramway, tram and ship depots, canals, locks, docks and airports can also go on land you have bought.
- An oil rig has passengers, its crew going ashore, once something calls at its dock.
- A town takes two airports at most. Set `airportNoise` to `true` in `settings.json` to limit noise instead, as OpenTTD can: bigger towns put up with more, airports further from the centre are quieter, and a harsher council allows less.
- There are OpenTTD's 7 temperate ships and 35 aircraft and helicopters, with their names, years, prices, running costs, speeds and passenger space. Trams have no OpenTTD original; they cost and carry about half as much again as a bus.

## Destinations

The new game screen has three **Destinations** switches, all off by default: passengers, mail, and other cargo. OpenTTD calls this cargo distribution.

With one on, whatever waits at a station picks somewhere to go among the places your vehicles' orders lead to. Passengers favour bigger and nearer places; cargo goes where it is accepted. A way that your vehicles can move more along draws more. They board only vehicles that bring them closer, change vehicles where no one goes the whole way, and pay for the whole trip when they arrive. You need no transfer orders for this, but an explicit transfer order still works.

**Game settings** in the Esc menu can change a running game. Passengers, mail, valuables and other cargo each have a mode, as in OpenTTD: **Manual** (follows orders), **Asymmetric** (picks among the places that take it) or **Symmetric** (about as much goes each way, so places that send more draw more). Three more settings say how much distance counts against a place, how much returning cargo counts in symmetric mode, and how finely cargo is shared out.

The **Stations** list shows where those waiting are going.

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
- Unlike OpenTTD, there are also wide curve pieces, and short bends are drawn as smooth curves.
- Path, block, entry, exit and combo signals. Without signals a second train waits until the line is free.
- Orders for every vehicle: full load, no loading, unload, transfer, no unloading, depot calls and waypoints.
- Rail, electric rail, monorail and maglev. Trains slow on climbs, break down, and crash if you send them past a signal into another train.
- Unlike OpenTTD, bridges and tunnels can have signals along them.
- Trains are bought in depots and follow orders, with full load. Engines appear in their year.
- A train is any mix of engines, carriages and wagons, up to 14. Drag them about in the depot's window to change the order, take them off, sell them or join trains. Carriages and wagons taken off wait in the depot; an engine taken off becomes a new train. Engines add their power and running costs, and the slowest one sets the speed. An electric engine gives no power without wires. Unlike OpenTTD, a train is always led by an engine.
- Adjacent stops and platforms make one station. Unlike OpenTTD, two stations already built can be joined, but a bus stop and a truck stop by themselves cannot.
- Unlike OpenTTD, a bay takes any number of vehicles one behind another, and flooding only takes open ground.
- Track, station, train and running costs use OpenTTD's low setting.
- Loans, monthly interest (also on an overdraft), the monthly company fee and prices use OpenTTD's default amounts.

Still different:

- A random map has hills, a lake, towns, and a starter road and bus between two of them.
- Road joins its neighbours by itself.
- Towns lay plain square streets and build on flat ground only, and dig no tunnels of their own. All building sites look alike, and houses do not change with the years as in OpenTTD.
- Remove takes all track on a tile.
- The starter bus is free, so it sells for nothing.

## Towns and countryside

- One town in four is a **city**: it starts with twice the houses and grows twice as fast (`largerTowns`, `initialCitySize`).
- Each kind of house has its own number of people, mail and share in accepting goods and mail, as in OpenTTD. Tall buildings in the middle send far more passengers than cottages, and a station accepts goods or mail once the houses in reach add up to enough.
- **Town roads** on the new game screen: original, better roads, 2x2 or 3x3 grid, or a random one for each town. Growing towns bridge rivers and railways.
- New maps have rough and rocky ground, which costs more to clear, fields round farms, lighthouses by the sea and transmitters on the heights. Trees grow, spread and die. In `settings.json`: `roughAndRocks`, `farmFields`, `landmarks` and `treeGrowth`.

## Hills

- The **Raise land** and **Lower land** tools move the nearest tile corner one level. As in OpenTTD, the ground beside or under a building, road or station can move while the thing itself stays level at the same height, on a foundation. Land dug down to sea level beside the sea floods, a ring at a time; anything built on it stays dry.
- Road and track climb only straight up or down a slope. Bus and truck stops need flat ground. Town houses can stand on slopes.
- `hillHeight` in `settings.json` sets how high the hills get; 0 gives a flat map. Land can be up to 255 levels high, and **Alpine** terrain on the new game screen goes to 24.
- **Road bridge** and **Rail bridge**: pick a type, then drag from one end to the other. Types appear over the years, and differ in price, speed limit and how far they can go. Each end needs flat ground, or a slope going down under the bridge, at the same height.
- **Road tunnel** and **Rail tunnel**: click a slope going into a hill. The tunnel comes out on the first slope facing the other way at the same height.
- **Remove** on either end takes the whole bridge or tunnel away.
- Road, track, stations, depots and headquarters put a stone foundation under a slope they cannot sit on. Road and track do not run off the low side of one.
- Unlike OpenTTD, a bridge can cross over another bridge if it is higher up.
- Road vehicles slow on climbs, the more so when loaded. A long tunnel costs more for each tile than a short one, as in OpenTTD.

## Landscape

The new game screen has two kinds of **Landscape**. **Classic (OpenTTD)** is the default and makes land as OpenTTD does. **Natural** adds mountain ranges, large lakes and forests, and rivers that run down from the mountains. If the map has a sea, it also gets fjords, bays and islands. Great rivers wind through broad valleys, with deltas and cut-off bends; the valleys are flat when the map has mountain ranges. Temperate and arctic maps also get bogs near water and heath on the hills, which cost as much to clear as rough ground. How much of each is set under **More land options**. In `settings.json` these are `mountainRanges`, `largeLakes`, `forests`, `fjords`, `valleys` and `moors` (0 none to 3 many); with all six at 0 the landscape is classic.

## Seas, rivers and heightmaps

The new game screen picks the **Sea** (none, one coast, two coasts or an island) and the **Rivers** (none, few, medium or many). In `settings.json` these are `seaCoasts` (0 to 3) and `rivers` (0 none, 1 few, 2 many, 3 medium). A heightmap can be given a quarter turn either way or a half turn (`heightmapTurn`). Rivers run downhill from inland springs to the sea or a lake, with rapids where they drop a level. Some end inland in a lake or wetland of their own, and a long river that reaches sea level grows two and then three tiles wide. With mountain ranges, most of them rise high on the ranges and join one another on the way down. Cross water with a bridge.

To make land from a picture, put a PNG or JPG in the folder that **Open folder** shows, then pick it at **Land from** on the new game screen. As in OpenTTD, black is sea and brighter is higher; **Terrain** sets how high white is. A game from a heightmap starts with its towns but no road or bus.

Still to come: OpenTTD can also turn a heightmap to fit the map.

## Hard times

Three switches on the new game screen, all off unless you turn them on, as in OpenTTD:

- **Inflation**: prices and payments rise from 1920 to 2090, prices a little faster.
- **Recessions**: every few decades, about a year when industries and towns send out half as much and no industries open.
- **Disasters**: every two to three years, one that suits the date. A zeppelin crashes on a small airfield or city airport and blocks its runway for half a year (1930-1954), a small UFO wrecks a road vehicle (1940-1969), submarines cruise the sea and do no harm (1940-1964 and 1975-2009), the ground under a coal mine gives way, taking track and houses (1950-1984), jets and helicopters bomb industries (1960-1999; no industry in the list can be bombed yet), and a large UFO lands by one of your trains, breaking down vehicles around it before the air force blows it up along with the track and houses there (2000-2099). Apart from the zeppelin wreck and the submarines, drawn as plain shapes, they happen at once with a news message.

In `settings.json` they are `inflation`, `recessions` and `disasters`. Fighter jets (1960-1989) bomb oil refineries and helicopter gunships (1970-1999) attack factories. To let an industry be struck, give it `"disaster": "subsidence"`, `"airplane"` or `"helicopter"` in `content.json`.

## Scenarios

**Scenario editor** on the start menu makes a map as **New game** does, then lets you change it: roads, land height, water, houses, trees, towns, industries, the starting year and up to eight goals. Time stands still and building is free. **Save scenario** keeps it in the `scenarios` folder, and **Play scenario** starts a new game from it.

## Computer rivals

Pick up to 14 **Computer rivals** on the new game screen (`rivals` in `settings.json`), and how long between them: as in OpenTTD, one starts every 10 minutes of play unless changed (`rivalStartInterval`, in real minutes; 0 starts them all at once), and one that closes is replaced. Both can be changed during a game under **Game settings**. Each starts with the same money as you and every few weeks lays a route, or adds a truck where cargo is piling up. They pay the same prices and answer to the same councils. **Companies** on the toolbar lists everyone by what they are worth. As in OpenTTD, a company is in trouble while it owes more than the biggest loan, even after counting its cash. It is warned after 4 months, a rival is offered for sale after 7 and closes after 10. Playing alone, your own company is only warned.

Where an industry's cargo has 14 tiles or more to go, and nobody else collects it yet, a rival lays a railway. On a short enough haul with room for it, that is a loop, one track out and one back, with one-way path signals, with a second platform at a station where there is room and money, and the rival buys more trains for it when cargo piles up. Otherwise it is a single line with one train. Cargo that rail cannot reach, such as an oil rig's, goes by ship if the water allows, digging a short canal with locks between two waters if need be, and the rest by truck. A company that is well off may fly goods or valuables to a far town. Road and rail climb slopes and take bridges and tunnels where those are cheaper than going round, or the only way.

A rival with money to spare also carries people: by aeroplane or helicopter between towns far apart, else by passenger train or ferry, else by bus or tram. Where there is no level ground for an airport, it levels some.

## Climates

The new game screen picks **Temperate**, **Arctic**, **Tropical** or **Toyland**. Each but the temperate one has its own cargo and industries, in `Assets/Resources/content_<climate>.json`. Arctic ground at the snow line and above is white (`snowLine` in `settings.json`; 0 means half the height of the hills), and the tropics have deserts away from water. A town in snow only grows while food is delivered to it, and a desert town food and water. A new random map keeps its towns on low ground, so snow towns come with heightmaps, and a flat map has no snow.

The climates have no 3D models of their own yet: their ground, plants and new industries are drawn as plain shapes and colours.

## Towns

Towns grow by a house or a tile of road at a time, faster with more stops and stations in use. A town with none grows only now and then. They level small slopes to make room.

- A new house takes about three months to build, and nobody there travels or posts anything until it is done.
- A growing town now and then pulls an old house down and builds a grander one in its place.
- A town big enough gets a church, a theatre and a stadium, from 1959 hotels and from 1983 shopping malls. The hotel covers two tiles, and the stadium and mall four. A town has one church and one stadium at most. Pulling down any part of a large building takes the whole of it.

Each council rates you. Busy stations please it; neglected stations, felling trees, pulling down houses (use **Remove**) and taking up town streets upset it, and pulling down a town's bridge upsets it badly and needs a good rating. A council that thinks badly of you refuses new stops and stations, and stops you removing its houses and streets.

**Towns** on the new game screen (`townNumber` in `settings.json`: 0 very few, 1 few, 2 normal, 3 many) sets how many a new map gets. As in OpenTTD the number grows with the map and varies a little from one map number to another; a 64 x 64 map on **Normal** has about five. Towns stand at least 16 tiles apart, so a small map may fit fewer.

In `settings.json`, `townGrowthRate` is 0 (none), 1 (slow), 2 (normal), 3 (fast) or 4 (very fast), and `townCouncilTolerance` is 0 (lenient), 1 (neutral), 2 (hostile) or 3 (they allow everything).

## Multiplayer

One player hosts: start or load a game, press **Esc**, pick **Multiplayer** and **Open this game to others**. The others pick **Multiplayer** on the start menu, then join in one of these ways:

- **Find games on this network** lists open games nearby.
- An **invite code** from the host's Multiplayer screen, or the host's address (port 3990 unless changed).
- **Remember this server** keeps an address for next time.

An invite code is only the host's address written short, and there is no public list of servers, because both would need an online service. Over the internet the host has to forward TCP port 3990 (UDP 3991 is used to find games on a local network).

**Play together** helps run the host's company, **Compete** starts a company of your own (coming back under the same name takes it up again), and **Watch** only looks on. You can change between these during the game, on the Multiplayer screen.

- **Chat**: the line at the bottom of the screen, or press **Enter**. Send to everyone, your team or one player.
- **Company passwords** stop others joining your company. They last until the host closes the game or loads another. OpenTTD 14 replaced these with lists of allowed players.
- The host can **kick** and **ban** (by network address), and move players to watching.

The connection is not encrypted, so use passwords you use nowhere else. The host's computer runs the game and sends the others what happens in it (`Core/Network`). The host alone sets the speed, and the game goes on while anyone's menu is open. Windows PCs running the same copy of the game work out the same result (PC against Mac may not); if two ever differ, the game notices within a few seconds and sends a fresh copy. Both players should use the same build, or both the Unity editor. In game logic use `DeterministicMath` instead of `Math.Sin`, `Math.Pow` and the like, which differ between processors; a test checks this.

### Dedicated server

A built game can run as a server with no player and no picture:

```
UnityTTD.exe -batchmode -nographics -logFile - -dedicated -servername "My server" -adminpassword secret
```

| Option | Meaning |
|---|---|
| `-port 3990`, `-password word` | Where it listens, and what joining takes. |
| `-load name`, `-scenario name` | Carry on a saved game, or start a scenario. Otherwise a new game from `settings.json`. |
| `-players 16`, `-companies 15` | Limits. |
| `-autosave 10` | Real minutes between saves; 0 is never. |
| `-private` | Searches on the local network do not find it. |
| `-runempty` | Time passes even with nobody connected. |

Type `help` in its window, or give the admin password on a player's Multiplayer screen, to kick, ban, move, pause and set company passwords. `save name`, `load name` and `quit` work too.

## Commands and companies

Every change a player makes is a command (`Core/Commands`), run with `Simulation.Execute`; on screen it goes through `GameRunner.Do`. That is what lets a game be played over a network. To add an action, write the `Simulation` method, then a command class that calls it (see `Core/Commands/Command.cs`). Do not change the game from `Game/` any other way.

There can be up to 15 companies. Stops, stations, track, depots, roads and vehicles belong to the company that built them; town streets belong to nobody. As in OpenTTD, a company cannot change another's things, trains run only on their own company's track, and road vehicles drive on any road. Inside a command or a vehicle's step, `Simulation.Company` is the company it is for, so charge it through `Pay`, check `MayChange` before touching what exists, and set the owner of what you build.

## Change numbers without code

Edit `Assets/Resources/settings.json` (bus speed, fares, loan interest, map seed and so on), then press Play again.

Edit `Assets/Resources/content.json` to change cargo and industries, or to add your own:

- To add a **cargo**, copy a line in `cargo` and give it a new `id`, `name` and `basePayment` (higher pays more).
- `farFrom` lists the ids of industries that one may not be built within 14 tiles of.
- To add an **industry**, copy a line in `industries`. `produces` is a cargo id or `""`; `producesAlso` and `unitsPerBatchAlso` add a second one. `keeps`, `declines`, `firstYear`, `lastYear` and `place` (`town`, `edge` or `sea`) are for industries like the bank, oil wells and oil rig. `accepts` is a list of cargo ids. An industry with both turns deliveries into its product. `unitsPerBatch` is how much it makes about every 7 seconds. `shapes` lists its possible ground plans: rows separated by `/`, with `X` for building and `.` for open ground. `count` is how many appear on the map.

If the file has a mistake, the game says what is wrong above the status bar.

## Mods

A mod is a folder inside `mods` in the game's data folder. **Options**, then **Mods**, turns them on and off and installs one from a `.zip` file or a web address. There is no catalogue to download from, as that would need an online service. A mod can hold:

| In the mod | What it does |
|---|---|
| `content.json` | Cargo and industries, written as the game's own. An entry with an id the game already has replaces it. |
| `settings.json` | Only the settings it changes, such as prices, engines or goals. |
| `heightmaps/` | Pictures to make maps from. |
| `game.script`, `ai.script` | Scripts for scenarios and computer players: see [docs/SCRIPTS.md](docs/SCRIPTS.md). |
| `graphics/` | PNG pictures in place of the game's: `textures`, `averages` (3D models), `atlas0`, `atlas1`, `houses`, `palette`, `grass`, `water`. Each must be laid out as the one in `Assets/Resources`. |
| `sounds/`, `music/` | WAV files. A sound is named after what it replaces (`Core/Audio/SoundId.cs`). |

Every mod that is on is used by new games, in order of name. A saved game keeps the numbers, content and scripts it started with; pictures and sounds are whatever the computer has. A zip holds those files at its top or in one folder, and only data files are taken out of it.

Mods cannot load OpenTTD's NewGRF add-ons or Squirrel scripts, or run program code.

## OpenTTD maps

**Play scenario**, then **Bring it in as a scenario**, takes the map of an OpenTTD `.sav` or `.scn` file: land, water, trees, towns with their houses and streets, temperate industries and the year. Companies, vehicles, track, stations, bridges and tunnels are not brought over, so roads stop at rivers. The file has to be from OpenTTD 13 or later, and the map 256 by 256 at most. Towns whose names OpenTTD made up get names of ours.

## Goals

A game can have goals, listed in the **Goals** window and judged at each month's end. In `settings.json`, or a mod's:

```json
"goals": [ { "kind": "money", "target": 500000, "beforeYear": 1970 } ]
```

`kind` is `money` (after the loan), `income` (from deliveries in one year), `houses` or `stations`. `beforeYear` can be left out.

## Layout

| Folder | What is in it |
|---|---|
| `Assets/UnityTTD/Core` | Game logic in plain C#, one folder per module. No Unity code. |
| `Assets/UnityTTD/Game` | Drawing, camera and interface. |
| `Assets/UnityTTD/Tests` | Game logic tests. Run them in Unity's Test Runner, or with `dotnet test tools/CoreTests`. |

`tools/unity-check.sh` compiles all the C# against Unity's own libraries without Unity or a licence, which catches compile errors but runs and draws nothing. It needs Linux x86-64, and its first run downloads about 5 GB.

Unity creates `.meta` files the first time it opens the project. Commit them.

## Graphics

`Assets/Resources/OpenGFX` holds the temperate OpenGFX sprites and the 3D models built from them. The ground is drawn with these; see `tools/gfx`.

`Assets/Resources/Models` holds the textured 3D models of the houses, trees, industries, vehicles, roads, track, stations, stops, depots, signals, bridges, tunnels, company headquarters, docks and airports, each designed after its OpenGFX sprite. They are written as Python in `tools/models`: change one there, look at it beside its sprite with `preview.py`, then run `build.py`. Where a sprite number has no such model, the game falls back to the one cut from the sprite.

[docs/GRAPHICS.md](docs/GRAPHICS.md) has the rules and lessons for making models, mostly learned from SovietGFX.

## Licence

GPL version 2.
