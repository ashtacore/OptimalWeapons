# OptimalWeapons

A **RimWorld 1.7** mod that automatically evaluates all available colony weapons and equips the right weapons on the right colonists—with extensive configuration, minimal disruption to daily work, and zero unarmed gaps.

Track active roadmap tasks and progress on the [OptimalWeapons GitHub Project](https://github.com/users/ashtacore/projects/7) and [Issues](https://github.com/ashtacore/OptimalWeapons/issues).

## How Weapon Assignment Works

All rules and thresholds are designed to be configurable in Mod Settings. By default, OptimalWeapons evaluates eligible colonists in a clear hierarchy:

1. **Zero Sight → Melee:** Any colonist with 0% sight is assigned a melee weapon so they do not endanger allies with wild gunfire.
2. **Brawler → Melee** *(configurable)*: Pawns with the Brawler trait default to melee to avoid the `-20` mood penalty from ranged weapons.
3. **Shooting Passion → Ranged:** Any colonist with a minor (1) or major (2) passion for Shooting is assigned a ranged weapon.
   - **Low-skill shooters** are matched with **high rate-of-fire** weapons to compensate for lower accuracy.
   - **High-skill shooters** are matched with **high-damage** weapons, with the **slowest, highest-impact** weapons going to the **most accurate** shooters.
   - **Permanent sight issues** (e.g., missing eye, permanent scar, cataracts) and accuracy-affecting traits (`Trigger-Happy`, `Careful Shooter`, etc.) are factored into effective accuracy.
4. **Major Melee Passion → Melee:** Any colonist with a level 2 (major) passion for Melee is assigned a melee weapon. *(If a pawn has both Shooting passion and Major Melee passion, Shooting wins by default, with a setting to override.)*
5. **Colony Ratio Fallback:** After the rules above, **75% of eligible colonists (rounded up)** receive ranged weapons, with a **minimum of 2 melee fighters** overall:
   - **2–3 colonists:** minimum **1 melee** fighter.
   - **1 colonist:** best available weapon for their combat skills.

### RimWorld Safety & Quality-of-Life Rules

- **Data-driven weapon scoring:** Computes fire rate, burst DPS, single-shot damage, accuracy, armor penetration, quality, material/stuff, and current HP directly from RimWorld's `VerbProperties` and stats so **modded weapons work automatically**.
- **Dangerous & utility weapon exclusions:** Single-use explosives (e.g., Doomsday/Triple rocket launchers), grenades/launchers, and improvised non-weapons (logs, beer bottles) are excluded by default (configurable).
- **Pawn & item constraints:** Excludes pawns incapable of violence and children too young to equip weapons from both assignment and ratio counts; respects forbidden items, biocoded weapons, and bonded persona weapons (never auto-equips unbonded persona weapons unless explicitly opted in).
- **Stability (hysteresis):** Ignores temporary injuries and requires a configurable minimum score improvement + cooldown before reassigning, avoiding constant weapon musical chairs.
- **Assigned Weapons window & urgent rearming:** Open **Assigned Weapons** from the top-left of RimWorld's **Assign** tab (above the colonist names) to review assignments, lock a pawn's current weapon or override their role (`Auto`, `Lock Current`, `Force Ranged`, `Force Melee`, `Ignore`), or click per-pawn **Equip** / colony-wide **Equip All** to immediately rearm colonists (for example between waves of a double raid).
- **Custom weapon lists:** In Mod Settings, search for weapons to add to the blacklist or whitelist. Whitelisting bypasses the explosive, utility, and improvised filters. The blacklist takes priority.

## Low-Disruption Equipping & Always-Armed Swaps

OptimalWeapons inspects weapons equipped by colonists, in colonist inventories, on shelves/stockpiles, and unforbidden on the ground, while prioritizing keeping everyone armed at all times:

- **Low-importance triggers:** Sends pawns to swap weapons only during configurable low-importance tasks—such as cleaning, hauling, going to bed, socializing/joy, or idling—or as a short, bounded detour on the way to a non-urgent activity.
- **Shelf-first & 2-pawn swaps:** Prefers grabbing weapons from shelves/stockpiles before initiating swaps. When two pawns need to trade weapons, swaps happen **two pawns at a time** (atomic exchange) so nobody drops a weapon in a random field or walks across the map unarmed.
- **Respects player orders & `PutInTheWork`:** Never overrides manually assigned (`playerForced`) tasks, drafted state, combat/emergency jobs, or jobs dispatched by [PutInTheWork](https://github.com/ashtacore/PutInTheWork), and never mutates `Pawn_WorkSettings`.

## Planned Repository Layout

- `OptimalWeapons/` — RimWorld 1.7 mod output (`About/About.xml`, `Assemblies/OptimalWeapons.dll`, `Defs/`).
- `Source/` — C# (`net10.0`, Harmony 3) mod source with pure assignment/scoring logic decoupled from RimWorld runtime hooks.
- `Tests/` — `net10.0` console test suite covering pure scoring, role hierarchy, tie-breakers, hysteresis, and 2-pawn swap planning.

## Build and Test

- Requires **RimWorld 1.7**, **Harmony 3**, and **.NET 10 SDK**.
- Default paths can be overridden with MSBuild properties `RimWorldDir` and `HarmonyDir`.

```powershell
dotnet build Source/OptimalWeapons.csproj -c Release
dotnet run --project Tests/OptimalWeapons.Tests.csproj -c Release
```

## License

Released under the [MIT License](LICENSE). See [CONTRIBUTING.md](CONTRIBUTING.md) for contribution guidelines.
