# Scripts

A script runs inside the game. A scenario's script watches the game, sets goals, tells news and gives money. A computer player's script decides what that company does, instead of the game's own planner. The language is our own; OpenTTD's Squirrel scripts do not run.

Put `game.script` (scenario) or `ai.script` (computer players) in a mod's folder. New games use them, and a saved game, scenario or network game carries its own copy. With several `ai.script` files, rivals take turns. Pick at least one computer rival to use one.

## Language

```
# A comment.
wins = 0                       # a variable, kept in saves

def richest()                  # a function
  local best = 1
  for i = 2, companies()
    if money(i) > money(best) then best = i end
  end
  return best
end

on start                       # events: start, day, month, year
  add_goal("houses", 500, 1990)
end

on year
  if year() >= 1960 and town_houses(0) > 100 then
    news("Well done, " + company_name(richest()))
  elseif money(1) < 1000 then
    give(1, 5000)
  else
    wins = wins + 1
  end
end
```

Values are numbers and texts. There is `if`/`elseif`/`else`, `while ... do`, `for i = a, b`, `break`, `return`, `and`, `or`, `not`, `== != < > <= >=` and `+ - * / %`. `true` is 1 and `false` is 0.

A script cannot reach files or the network. Each event has a limited amount of work, and a script that goes wrong stops, with the line in the news.

## Functions

| For | Functions |
|---|---|
| Numbers | `abs(x)`, `floor(x)`, `min(a, b)`, `max(a, b)`, `random(n)` (0 to n-1) |
| Date | `year()`, `month()`, `day()` |
| Map | `map_size()`, `tile(x, y)`, `flat(x, y)`, `distance(x1, y1, x2, y2)` |
| Companies (numbered from 1) | `companies()`, `company_name(c)`, `money(c)`, `loan(c)`, `income(c)`, `vehicles(c)`, `stations(c)`, `me()` |
| Towns (numbered from 0) | `towns()`, `town_name(i)`, `town_x(i)`, `town_y(i)`, `town_houses(i)` |
| Industries (from 0) | `industries()`, `industry_kind(i)`, `industry_x(i)`, `industry_y(i)` |
| Messages | `news(text)` |
| Scenario only | `give(company, amount)`, `add_goal(kind, target, before_year)`, `goal_met(i)` |
| Computer player only | `build_cargo_route()`, `build_bus_route()`, `add_vehicle()`, `borrow()`, `repay()`, `last_vehicle()`, `command(name, ...)`, `error()` |

`command` does anything a player can, by the name of its class in `Core/Commands` without "Command". Values go in the order the class lists them, and a tile is two values:

```
command("BuildStop", 10, 12)
command("BuyBus", 10, 12, 30, 12)
command("AddOrder", last_vehicle(), 40, 12)
```

It returns 1 if it worked; otherwise `error()` says why not.

## Example computer player

```
on month
  if money() > loan() + 20000 then repay() end
  if add_vehicle() then return end
  if vehicles() < 6 then
    if not build_cargo_route() then build_bus_route() end
  end
end
```
