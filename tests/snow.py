"""How deep the snow of a winter gets and how fast it thaws, by arithmetic alone, with the rule of the game: rain / 3 layers for an hour below zero, degrees / 15 layers less for an hour of thaw, a layer is an eighth of a block.
The places are those of `server.py year`: mean rain of a year and the share of it with frost. Nothing thaws in between, so these are the most."""
import math, random, sys
CAP = {"thin": 3, "deep": 7}; HOURS = 108 * 24; SPREAD = 149 / 300; bad = 0          # columns lag behind by up to half a layer, so that the edge is not one line
PLACES = {"40 N": (.015, .31), "47 N": (.018, .44), "61 N": (.046, .56), "59 N": (.069, .57), "56 N": (.141, .50), "52 N": (.227, .47)}
def check(ok, what):
    global bad; bad += not ok; print("PASS" if ok else "FAIL", what)
def hour(lies, rain, degrees, cap):
    """One hour of the game for one column."""
    return max(-1, min(cap + .6, lies + (-degrees / 15 if degrees > 1.5 or rain < .05 and degrees > 0 else rain / 3)))
def layers(lies, cap): return max(0, min(cap, int(lies - SPREAD)))
def winter(name): rain, frost = PLACES[name]; return HOURS * frost * rain / 3
def days(rain, n): return (n + SPREAD) * 3 / rain / 24
def thaw(degrees, cap):
    lies, h = cap + .6, 0
    while lies >= 1: lies = hour(lies, 0, degrees, cap); h += 1
    return h
for n, (rain, frost) in PLACES.items(): print(f"{n}: all the snow of a winter {winter(n) / 8:.1f} blocks, three layers everywhere after {days(rain, 3):.1f} days, seven after {days(rain, 7):.1f}, frost for {HOURS * frost / 24:.0f}")
check(all(days(PLACES[n][0], 7) > HOURS * PLACES[n][1] / 24 for n in ("40 N", "47 N")), "dry cold land does not get seven layers in one winter")
check(all(days(PLACES[n][0], 7) < 21 for n in ("61 N", "59 N", "56 N", "52 N")), "wet cold land has them within three weeks of frost")
check(max(map(winter, PLACES)) > 80, f"without an end the wettest place would lie under {max(map(winter, PLACES)) / 8:.1f} blocks")
hours = {t: (thaw(t, 3), thaw(t, 7)) for t in (2, 5, 10)}; print("hours of thaw until nothing lies, three layers and seven:", ", ".join(f"{t} degrees {a} and {b}" for t, (a, b) in hours.items()))
check(all(b < 72 for _, b in hours.values()), "a thaw of three days takes all of it")
# A winter of cold and mild spells: as long as three layers were never full, deep and thin are the same.
dice = random.Random(5); same = deeper = less = 0
for _ in range(400):
    thin = deep = 0.0; full = False
    for d in range(50):
        mild, wet = dice.uniform(-9, 3), dice.random() < .3
        for h in range(24):
            t = mild + 3 * math.sin((h - 9) / 24 * math.tau); rain = dice.uniform(0, .4) if wet else 0; full |= thin + rain / 3 > 3.6; thin, deep = hour(thin, rain, t, 3), hour(deep, rain, t, 7)
            a, b = layers(thin, 3), layers(deep, 7); less += b < a; deeper += b > a; same += b != a and not full
check(less == 0 and same == 0 and deeper > 0, f"deep snow differs only where three layers were full: {deeper} of {400 * 50 * 24} hours deeper, none less")
cost = 20 * 17 * 17 * 1024 * 8 / (108 * 48 * 60 * 30); check(cost < 6, f"twenty places in snow, 256 blocks of view: {cost:.1f} more changed blocks a tick over a year. 0.005 ms a tick leaves {5 / cost:.2f} thousandths of a millisecond for each")
sys.exit(bool(bad))
