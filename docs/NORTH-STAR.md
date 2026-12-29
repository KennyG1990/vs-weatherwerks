# WeatherWerks: North Star

Weather in Vintage Story that comes from causes. Whoever watches the glass, the wind and the clouds knows what comes next, and is right.

## Principles

1. **Real causes, no dice.** Pressure makes wind. Air that rises makes cloud and rain. Air that sinks clears the sky. Every effect a player sees has the cause it would have outdoors.
2. **What a player knows from the real world works here.** With your back to the wind the low is on your left (north of the equator). A falling glass means weather is coming. If the mod differs from reality somewhere, the documentation says so.
3. **Sizes and times are scaled, rules are not.** A block is 200 m on the weather map, a year is as short as the world makes it. The formulas are the real ones.
4. **The same everywhere.** The weather is worked out from the world's seed, the calendar and the lie of the land. Server and every client get the same answer, today, for yesterday, and after a restart. There is no weather to save and next to nothing to send.
5. **Cheap.** No fluid simulation. At most 0.05 ms a tick on average with 20 players spread out, and nothing that grows with the number of loaded chunks.
6. **Farming keeps working.** Over a year, rain and temperature stay near what the game's own climate promises at each place, except where land and prevailing wind change it on purpose.
7. **Apart from the physics.** Atlas Core is physics and knows nothing of this mod. The ship, rope, sled and terrain mods read wind and rain from the game, so they feel the weather without a change. Without WeatherWerks the game is as it was.

## Not in it

- No commands as gameplay.
- No storms sent against the player, no difficulty for its own sake.
- No icing on ships and no lake ice. Those belong to the ship and sled mods, which read the air from here.
