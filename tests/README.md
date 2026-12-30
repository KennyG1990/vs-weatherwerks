# Checks

Each command prints PASS or FAIL for every single check and ends with an error code if one fails. Nothing here touches the player's own game data.

| Command | What it checks | Needs |
|---|---|---|
| `python tests/run.py` | Everything below that needs no picture, one server after another, two at a time with `TWO=1` | the game, about half an hour |
| `python tests/Air/run.py` | The air model by itself: winds, belts, fronts, a year of rain and temperature, typhoons, tornadoes, hail, dry spells, how often a storm breaks something, how often a sign is right, cost | .NET 10, a few minutes, `THREADS=2` on a full computer |
| `python tests/Air/run.py maps` | Draws weather maps to `run/air/maps` | Python with numpy and matplotlib |
| `python tests/Air/run.py calibrate` | Fits the rain table to the game's own climate. After every change to the model | a minute |
| `python tests/server.py low` | One low in a running dedicated server, the same weather after a restart, other weather with another seed | the game |
| `python tests/server.py land` | The weather's map of the land against terrain that the game makes, at 100 places | the game |
| `python tests/server.py climate dice oldland` | New land gets its deserts and rain forests, the setting turns that off, land that exists stays as it is | the game |
| `python tests/server.py year` | Temperature, frost and rain of four years at 24 places, with the mod and without. Snow in winter and none in summer | the game |
| `python tests/server.py cost` | What the weather costs a server with 20 places loaded far apart | the game |
| `python tests/server.py ships` | Waves run with this wind, with Atlas Core and Horizons & Hulls as published | the game, the two zips in `run/test/with` |
| `python tests/server.py storms` | What a storm and a tornado take and what they leave, shelter, lightning and the mast, and what that costs | the game |
| `python tests/server.py together` | What the game's thread spends on weather with all mods of the family, calm and in the worst storm | the game, their zips in `run/test/with` |
| `python tests/server.py without` | A world with the mod goes on without it | the game |
| `python tests/client.py trial` | Pictures of the sky around one low in the real client. More parts: tools book winds weathers snow ranges lands twisters typhoon ships | the game, the vs-live repository beside this one, the `game` lock |

## What a run leaves

Worlds, temporary files and what the game unpacks go into one folder per run and are deleted when it ends, also when it fails. The last line says how many files that were. These stay:

| Where | What |
|---|---|
| `run/reports` | The result of every part, from `run.py` |
| `run/reports/failed/<part>` | The logs of a part that failed, until it fails again |
| `run/test/client-*/shots` | The pictures |
| `run/build`, `run/air` | What is built, so that only changes are built again |

The folder of a run lies in `.tmp` of the workspace if there is one, else in the temporary folder of the computer. Worlds with downloaded mods stay in `run/test`, because a workspace may leave `.tmp` out of its virus scan.

`tests/Robot` is a small mod that asks the running game for its weather the way any other mod does. It is only for these tests and never gets into a package.
