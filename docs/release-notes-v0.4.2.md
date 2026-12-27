# Future of Dark Grimness v0.4.2 (OPR 3.6.1)

<!-- Release body for the v0.4.2 GitHub release (player-facing, v0.4.0 style). Paste by hand after the v0.4.2 tag; the CI
     build attaches the archives. GitHub release notes have no heading anchors - no in-page jump links. -->

**Future of Dark Grimness** is GrimDark Future and Age of Fantasy as a video game - import armies from the official Army Forge and play a full 2k solo game against the bot in about 20 minutes, or battle your friends online. The engine enforces every rule from terrain placement to the final victory check, so you spend your time on strategy instead of bookkeeping.

It's a fan project and is not officially affiliated with OnePageRules.

**Download:** [Windows](https://github.com/ckorris/FutureOfDarkGrimness/releases/download/v0.4.2/FdgRaylib-win-x64-v0.4.2-OPR_3_6_1.zip) | [Linux](https://github.com/ckorris/FutureOfDarkGrimness/releases/download/v0.4.2/FdgRaylib-linux-x64-v0.4.2-OPR_3_6_1.tar.gz) | [macOS - Apple Silicon](https://github.com/ckorris/FutureOfDarkGrimness/releases/download/v0.4.2/FdgRaylib-osx-arm64-v0.4.2-OPR_3_6_1.tar.gz) | [macOS - Intel](https://github.com/ckorris/FutureOfDarkGrimness/releases/download/v0.4.2/FdgRaylib-osx-x64-v0.4.2-OPR_3_6_1.tar.gz)
(running instructions are at the bottom)

## New: OnePageRules 3.6.1

OnePageRules published the 3.6.1 hotfix on 26 November, and the whole game now plays it for both Grimdark Future and Age of Fantasy. The core rules barely moved. The big change is to the army-wide faction rules, which no longer care about "over 9 inches away".

**Closest valid target.** Brutal, Devout, Ferocious, Lucky, Destroyer, Infected, Violent, Warbound, Havocbound, Piercing Warrior, Versatile Warrior, Vinci Tech and Watchborn now work "when this model shoots or charges the closest valid target" instead of "enemies over 9 inches / 6 inches away". When shooting, the closest valid target is the nearest enemy unit that weapon can legally fire at (in range and in line of sight). When charging, it is the nearest enemy the unit could legally have charged, measured before the charge move. Ties count as closest. The game works this out for you and shows it:

- The shooting panel and the charge defender picker mark the closest target, and the charge confirm card says whether you are charging it.
- The movement overlay marks the enemy a charge would hit as the closest target.
- The Combat Calculator has a "Target is the closest valid target" tick when an attacker's rule cares about it.

**Not moved, not penalised.** The defensive and morale rules (Changebound, Empyrean Spirit, Machine-Fog, Screened, Guarded, Sturdy, Angelic Blessing, Knightborn, Warding, Versatile Defense, Hive Bond, Hold the Line, Valiant) now work "as long as they haven't activated and moved during their activation this round", instead of depending on how far away the enemy was. The range-reducing rules (Darkborn, Shadowborn, Shrouded, Wild Veil, Melee and Ranged Shrouding) get the same condition. Things to know:

- Free extra moves count as moving: Bounding, Dash, Nimble, Wolfborn, Rapid Blink, Wave-Step, end-of-activation repositions, and a unit's own triggered moves (Harassing, Hit & Run, Guerrilla). Artillery and Entrenched read the same thing, so a free move now costs them their unmoved bonus too.
- Being moved by an enemy (Mind Control, Deep Hypnosis, Seductive Invocation) does not count as moving, and neither do pile-ins, consolidation, disembarking or arriving from Ambush.
- The "Enhanced" versions are the other side of the coin: they apply when the plain rule would not. Enhanced Darkborn, Shadowborn, Shrouded and Wild Veil no longer stack up to a double range penalty.
- The Combat Calculator offers a "Defender moved this round" tick when a defender's rule cares.

**Other rules changes.**

- **Immobile** units may not move or be moved. They ignore forced moves, do not pile in when charged, and do not consolidate. Drop Pods are the usual example. Deploying, Ambush arrival and disembarking are unchanged.
- **Fragment, Obliterate and Reap** now make the target re-roll successful Defense results of 4-6 (it was 5-6), and Fragment checks for Defense 4+ to 6+.
- **Renamed:** Anti-Cover is now **Ignores Cover** and Anti-Regen is now **Ignores Regeneration** (plus the Aura and "when Shooting" variants).
- **Targeting Visor** (DAO Union) and **Buccaneer** (Sky-City Dwarves) no longer give +1 to hit over 9 inches. They now work like the new Brutal Gunner: an extra hit on an unmodified 6 when shooting the closest valid target.
- Small wording updates to Versatile Expert, Unpredictable, Mind Control and the Age of Fantasy Sergeant.

## New: Army Books

All 88 army books were re-baked from the 3.6.1 data.

- 448 unit costs and 1,946 option prices moved, mostly small drops.
- Four new Age of Fantasy heroes: Zashya and Ivranik (Human Empire), Vlasmyir and Duke Razvran (Vampiric Undead).
- Six artillery units gain Slow.
- Some default weapons changed (for example DAO Union Tactical Grunts now carry Carbines), and some upgrades were renamed (for example the Dwarf Guilds Spectrum Scanner is now the Ore-Scanner).
- 528 spells. Combat Possession (Age of Fantasy Shadow Stalkers) is no longer cut off in OPR's data, so it is castable now.
- The pre-built army lists were recompiled on the new books, keeping their upgrade picks. Units whose default weapon changed now carry the new default. The price changes pushed three lists over their points limit, so they were trimmed to stay inside it: the 3k DAO Union list (one Hover Tank and the Heavy Battle Suit take cheaper anti-tank guns) and the 2k High Elf Fleets - Caster-Heavy and 3k High Elf Fleets lists (the Great Elemental takes the Assault Burst Laser).

## AI

The Tactician and Strategist bots understand the new rules: they now prefer the nearest target when that is worth extra hits, and they count holding still as worth a defensive bonus. DerpBot plays as before.

## Bug Fixes

- After a Counter or Unwieldy melee swapped who struck first, the post-melee "move back 1 inch" went to the wrong unit. Now the charger separates, as the rules say.

## Using older armies, saves and replays

- **Armies built on OPR 3.6.0** still load and play. Each saved army carries the army book it was built from, so it keeps its 3.6.0 army rules and points; the core rules are 3.6.1 for everyone. They show an amber, non-blocking line in the lobby, the Army Forge status and the CLI: "Army 'X' was built on OPR v3.6.0; it keeps the army rules and points of that version". Nothing updates them automatically. If you want a list on 3.6.1, rebuild it in the Army Forge (import a fresh share link, or build it from the bundled books); opening an old list in the Forge and saving it keeps it on its old book. Armies built for 3.5 still show their usual "it plays with 3.6 rules" line.
- **Saves made on 3.6.0** load and resume without any notice, and are stamped 3.6.1 the next time you save.
- **Replays** recorded on an older build still open, with the usual line that it was recorded by a different build. The developer `--verify` check passes on a replay recorded before 3.6.1 and notes the older rules stamp it was recorded under.

## Which download do I want?

| Platform | File |
|----------|------|
| Windows (64-bit) | `FdgRaylib-win-x64-v0.4.2-OPR_3_6_1.zip` |
| Linux (64-bit) | `FdgRaylib-linux-x64-v0.4.2-OPR_3_6_1.tar.gz` |
| macOS (Apple Silicon) | `FdgRaylib-osx-arm64-v0.4.2-OPR_3_6_1.tar.gz` |
| macOS (Intel) | `FdgRaylib-osx-x64-v0.4.2-OPR_3_6_1.tar.gz` |

Each archive is self-contained - no .NET install required. Extract it anywhere and run.

## Running it

- **Windows:** unzip and run `FdgRaylib.exe`. The first launch may show a SmartScreen "Windows protected your PC" dialog, because the app is new and unsigned - click **More info**, then **Run anyway**.
- **Linux:** untar and run `./FdgRaylib`.
- **macOS:** untar, then from a Terminal in that folder run `xattr -dr com.apple.quarantine .` followed by `./FdgRaylib` (a one-time step, since Gatekeeper blocks unsigned apps). Note: this build hasn't been tested on real Mac hardware.

`SHA256SUMS.txt` lists the SHA-256 hash of each archive if you'd like to verify your download.

Builds are unsigned on every platform, so the warnings above are expected - see [Windows will warn you about this app](https://github.com/ckorris/FutureOfDarkGrimness#windows-will-warn-you-about-this-app) in the README.

See the [README](https://github.com/ckorris/FutureOfDarkGrimness#readme) for importing armies, multiplayer setup, and bug reporting.

**Full Changelog**: https://github.com/ckorris/FutureOfDarkGrimness/compare/v0.4.1...v0.4.2
