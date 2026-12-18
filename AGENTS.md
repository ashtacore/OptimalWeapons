# Development Rules

## Default Context

This repository contains **OptimalWeapons**, a RimWorld 1.7 mod (`net10.0`, Harmony 3) that automatically assigns and equips optimal weapons for colonists under configurable rules.

### Repository Structure

| Path | Description |
| --- | --- |
| `OptimalWeapons/` | RimWorld 1.7 mod output (`About/About.xml`, `Defs/`, build output in `Assemblies/` — gitignored) |
| `Source/` | C# mod project (`OptimalWeapons.csproj`), split into pure domain logic and thin RimWorld/Harmony integration |
| `Tests/` | Standalone `net10.0` console test runner (`OptimalWeapons.Tests.csproj`) that links pure logic files from `Source/` |
| `README.md` | User-facing overview, rules summary, and build/test instructions |
| `CONTRIBUTING.md` | Contribution, issue, and PR guidelines |

**No `MOD-PLAN.md` in repo:** Roadmap planning, milestone breakdowns, and task tracking live exclusively in GitHub Issues and the [OptimalWeapons GitHub Project](https://github.com/users/ashtacore/projects/7), with high-level user-facing documentation in `README.md`.

## GitHub & Project Workflow

All non-trivial work is driven by GitHub Issues tracked on the **OptimalWeapons** GitHub Project (`https://github.com/users/ashtacore/projects/7`):

- **Plan in Issues, not repo plan files:** Divide work into focused GitHub Issues linked to the OptimalWeapons Project board before implementing features.
- **Branch & PR discipline:** Create focused branches from `main` linked to the target issue (`gh issue develop <issue> --name <branch>`). Keep each PR scoped to its issue.
- **Project status:** Move issues across the project board (`Todo` → `In Progress` → `Done`) as work progresses and merges.
- **External actions & confirmations:**
  - Before posting a public comment or opening an issue on a third-party/upstream repo, confirm target and text first.
  - On this repository (`ashtacore/OptimalWeapons`), follow `CONTRIBUTING.md`: every PR must reference its linked issue, summarize the change, report build/test verification, and note any untested RimWorld/mod combinations.
  - Never merge PRs to `main`, delete remote branches, or force-push shared history without explicit maintainer approval.

## Architecture & RimWorld Mod Rules

### Keep Domain Logic Pure and Testable

- **Strict separation of concerns:** Weapon profiling, shooter/melee scoring, role hierarchy resolution, hysteresis, and 2-pawn swap planning MUST live in pure C# classes with **zero dependency on `Verse`, `RimWorld`, or `UnityEngine`**.
- **Thin RimWorld adapter layer:** `MapComponent` scanning, `JobDriver`s, Harmony 3 patches, `ModSettings` UI, and save-state (`Scribe_*`) map RimWorld game objects into pure domain snapshots and apply planned actions back to the game.
- **Data-driven weapon scoring:** Compute weapon metrics from RimWorld's `VerbProperties` and stats (`burstShotCount`, `ticksBetweenBurstShots`, `warmupTime`, `RangedWeapon_Cooldown`, damage, armor penetration, accuracy curves, quality, stuff, HP). **NEVER hardcode vanilla or modded weapon `defName` tables** for scoring.

### Non-Disruption & Compatibility Invariants

- **Never override player intent:** Never interrupt or replace `job.playerForced` jobs, drafted pawns, mental states, or combat/emergency jobs (firefighting, tending, rescue).
- **Clean `PutInTheWork` integration:**
  - **NEVER mutate `Pawn_WorkSettings` priorities.**
  - **NEVER hijack or bypass `JobGiver_Work` ordinary selection paths** used by `PutInTheWork` (humanlike tending/refueling).
  - Trigger weapon equips only during configured low-importance jobs (Cleaning, Hauling, Going to Bed, Socializing/Joy, Idle/Wandering) or via bounded-detour opportunistic pickups on non-urgent tasks.
- **Always keep colonists armed:**
  - Never instruct a pawn to drop their equipped weapon in a random location to walk across the map for a replacement.
  - Prioritize shelf/stockpile pickups before pawn-to-pawn trades.
  - Execute pawn-to-pawn weapon trades strictly **two pawns at a time** (atomic exchange), never as colony-wide chains.
- **Safety defaults:**
  - Never auto-equip unbonded Persona weapons unless the player explicitly enables that option.
  - Respect forbidden flags, biocoding, bonded persona ownership, incapability of violence, age restrictions, and configurable explosive/utility/improvised-weapon exclusions.
  - Base sight/accuracy role decisions on **permanent** health conditions, not transient injuries or anesthesia, and apply score hysteresis + cooldowns to prevent reassignment thrashing.

## Code Quality & Central Utilities

- Target **`net10.0`** with `<Nullable>enable</Nullable>` and clean compiler warnings.
- **Search before writing helpers:** Reuse existing domain calculators, snapshot mappers, and guard utilities rather than duplicating eligibility, reachability, or weapon-filtering checks across `MapComponent`, `JobGiver`, and `JobDriver` code. Two definitions of "is this weapon eligible?" is a bug.
- **TPS & allocation hygiene:** RimWorld runs on a single main thread at 60+ TPS. Avoid per-tick LINQ allocations, full-map scans on every tick, or repeated `StatExtension.GetStatValue` calls in hot loops. Cache colony weapon/pawn evaluations on throttled intervals and invalidate cleanly on relevant events.
- **Logging:** Do not spam `Log.Message` on normal ticks. Gate diagnostic output behind a debug-logging mod setting; reserve `Log.Warning` / `Log.Error` for real failures or invalid state.
- **No swallowed failures:** Do not add empty `catch` blocks that hide Harmony patch errors, null `Def` mismatches, or save/load (`ExposeData`) bugs.

## Commands

- **Build mod (Release):**
  ```powershell
  dotnet build Source/OptimalWeapons.csproj -c Release
  ```
- **Run unit tests (Release):**
  ```powershell
  dotnet run --project Tests/OptimalWeapons.Tests.csproj -c Release
  ```
- Override local game/Harmony locations when needed:
  ```powershell
  dotnet build Source/OptimalWeapons.csproj -c Release -p:RimWorldDir="C:/Path/To/RimWorld" -p:HarmonyDir="C:/Path/To/Harmony/1.7/Assemblies"
  ```
- **Never commit** `OptimalWeapons/Assemblies/`, `bin/`, `obj/`, RimWorld DLLs, saves (`*.rws`), or logs (`*.log`).
- Never commit unless explicitly asked or working within an authorized implementation batch.

## Testing Guidance

Test the contract the system exposes — not internal wiring.

- Every test in `Tests/` must defend one **concrete, externally observable contract**: role assignment hierarchy, tie-breaker precedence, shooter-to-weapon pairing, permanent-sight penalty, hysteresis/cooldown stability, exclusion filters, or 2-pawn swap plan validity. If you cannot name the failure mode a test catches, do not add it.

### Good vs. Bad Test Filter

- **Good — role hierarchy & precedence:** Zero-sight forces melee over shooting passion; Brawler forces melee when enabled; Shooting passion beats Major Melee passion by default and flips when the override setting is enabled.
- **Good — colony ratio boundaries:** 1 colonist picks best combat weapon; 2–3 colonists enforce minimum 1 melee; 4+ colonists enforce 75% ranged (rounded up) with minimum 2 melee, excluding pacifists/children from the denominator.
- **Good — weapon-to-pawn matching:** Low-skill shooter receives high-ROF weapon while high-skill accurate shooter receives slow high-damage weapon; permanent sight penalty shifts effective accuracy and weapon choice.
- **Good — swap safety & stability:** Hysteresis blocks marginal swaps; shelf pickups take priority over pawn-to-pawn trades; pawn-to-pawn swaps decompose into pairwise (2-pawn) operations without leaving any pawn unarmed.
- **Bad — static echo / tautology:** Never assert that a constructor copied a property, that a list is merely non-empty, or that a default literal equals itself without testing downstream assignment behavior.
- **Bad — source-grepping:** Never write tests that read `.cs` files as text and assert on code strings or comments. Test runtime behavior and observable outputs instead.
- **Isolation:** Tests must be deterministic and order-independent with no shared mutable static state leaking between test cases.

## Changelog & Releases

Once releases begin, maintain `CHANGELOG.md` under `## [Unreleased]` with brief, one-line, user-facing entries grouped under `### Added`, `### Changed`, `### Fixed`, and `### Removed`:

- Link internal issue fixes: `Fixed swap deadlock when both pawns are sleeping ([#12](https://github.com/ashtacore/OptimalWeapons/issues/12))`.
- Link external PRs with contributor credit: `Added custom weapon blacklist presets ([#34](https://github.com/ashtacore/OptimalWeapons/pull/34) by [@username](https://github.com/username))`.
- Never rewrite already-released sections.
