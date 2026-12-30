# Checks

Each command prints PASS or FAIL for every single check and ends with an error code if one fails. Nothing here touches the player's own game data.

| Command | What it checks | Needs |
|---|---|---|
| `python tests/run.py` | Everything below that needs no picture, two servers at a time | the game, about ten minutes |
| `python tests/Air/run.py` | The air model by itself: winds, belts, fronts, a year of rain and temperature, cost | .NET 10, seconds |
| `python tests/Air/run.py maps` | Draws weather maps to `run/air/maps` | Python with numpy and matplotlib |
| `python tests/Air/run.py calibrate` | Fits the rain table to the game's own climate. After every change to the model | a minute |
| `python tests/server.py low` | One low in a running dedicated server, the same weather after a restart, other weather with another seed | the game |
| `python tests/server.py land` | The weather's map of the land against terrain that the game makes, at 100 places | the game |
| `python tests/server.py climate dice oldland` | New land gets its deserts and rain forests, the setting turns that off, land that exists stays as it is | the game |
| `python tests/server.py year` | Temperature, frost and rain of four years at 24 places, with the mod and without. Snow in winter and none in summer | the game |
| `python tests/server.py cost` | What the weather costs a server with 20 places loaded far apart | the game |
| `python tests/server.py ships` | Waves run with this wind, with Atlas Core and Horizons & Hulls as published | the game, the two zips in `run/test/with` |
| `python tests/server.py without` | A world with the mod goes on without it | the game |
| `python tests/client.py trial` | Pictures of the sky around one low in the real client | the game, the vs-live repository beside this one, the `game` lock |

`tests/Robot` is a small mod that asks the running game for its weather the way any other mod does. It is only for these tests and never gets into a package.
