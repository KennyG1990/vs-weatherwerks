# WeatherWerks: Project Adapter

Applies [Universal AI Task Workflow v4](https://github.com/KennyG1990/Dev/blob/main/docs/engineering/UNIVERSAL_WORKFLOW.md) (SHA-256 `6f4f2064f524e55f0c59cfe514fec42ffbee69a41f204b8885dddb33570b6ac4`).

## Identity and direction

- **Mod:** WeatherWerks, id `weatherwerks`, for Vintage Story 1.22.8. Author: Moshine.
- **Goal:** [docs/NORTH-STAR.md](docs/NORTH-STAR.md). The specification is the epic on the board, first filed as [vs-atlas-core#141](https://github.com/KennyG1990/vs-atlas-core/issues/141).
- **Decided:** a mod of its own. It needs no other mod. Atlas Core stays physics only. What this mod needs from another one is filed there as a card.

## Records

- The board named in `.github/agent-board.json`. The epic and its steps are issues, with native sub-issues. Use ghboard with `--as <agent>`.
- One topic for each card or small file. `docs/NORTH-STAR.md` is the only standing direction document.

## Authority

- Commits and pushes to `main` and release candidates (GitHub pre-releases) are routine.
- Public visibility, stable releases and uploads to the mod site are never routine. Each one needs an explicit approval of its own.
- The game installation and the player's own data folder are never changed. Decompiled game code is for reading only and is never committed. No code or numbers from other people's mods.

## Checks

- `python tools/build.py` builds the mod and the test mod.
- `python tests/run.py` runs the checks. See [tests/README.md](tests/README.md).
- A change that players see is looked at in the running game before it counts as done. The game needs the `game` lock (vs-live board), taken with a reason and a time.
- Before a release candidate, a separate read-only agent reviews the code.
