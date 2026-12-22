# Fallaball: Endless Drop

*Fall. Explore. Repeat.* A one-finger endless falling game by Nexivologics. Drag to steer the ball through the gaps,
collect coins and go as deep as you can.

**Current version: 0.2.0** (Android 7.1 or newer, ARM64). What changed: [CHANGELOG.md](CHANGELOG.md).

**Download the Android preview (APK):** [latest release](https://github.com/ahmedtayyab/Fallaball/releases/latest) (sideload; not on Google Play)

## How to play
- **Drag** left or right to steer. Hitting a hazard ends the run.
- **Score** = metres fallen + 5 x coins collected.
- **Power-ups:** *Overdrive* (speed burst that smashes through), *Shield* (absorbs a hit), *Second Chance* (saves you once).
- **Coins** buy ball skins. Some skins also need a level, depth or other milestone; a few are weekly season prizes.
- **Daily:** claim the login reward and finish three missions for extra coins.

## Your player
- After your first run you pick a **name** (3-16 characters, not already taken) and get a unique **Player ID**.
- **Guest:** no account needed. Progress stays on this phone and is **lost** if you uninstall, clear the game's data or lose the phone.
- **Google sign-in**: keeps your progress online and brings it back after a
  reinstall or on a new phone. One phone at a time.

## Leaderboards and friends
- **Global** and **Friends** boards, weekly and all-time. The weekly board resets on Monday (UTC) and awards skins and coins.
- To add a friend, share your Player ID (RANKS > FRIENDS) or enter theirs.

## Notifications and updates
- At most a couple of notifications a day (a friend passing your score, a reward waiting), never between 21:00 and 09:00.
  Turn them off in Settings. Some phones need **Autostart** allowed for the game before they arrive.
- When a new version is out, the game shows an update card.

## Data
The game works offline. Online features store your player name, Player ID and game progress (scores, level, skins) on our
server; with Google sign-in, the account's email is held by the sign-in service. Ads are not in the game yet; they are
planned for the Play Store release.

## For developers
- Unity 6000.3.5f2, URP, C#, IL2CPP, arm64. Online features use Supabase (leaderboards, accounts, cloud save).
- Seeded procedural world generation with an independent validator and a bot-fairness simulation.
- Pure-C# core (`Fallaball.Core`) with EditMode tests; PlayMode tests drive the real scene.

Build with Unity (Android Build Support installed), or headless:

```
Unity -batchmode -quit -buildTarget Android -executeMethod Fallaball.EditorTools.ProjectBuilder.BuildAndroidRelease
```

Details in [docs/07_Developer_Guide.md](docs/07_Developer_Guide.md).

## Not in this repository
The online backend (SQL and configuration), the announcer voice clips and internal planning documents are omitted.
A build from this source runs offline.

## License
Copyright (c) Nexivologics / Ahmad Tayyab. All rights reserved. The source is published for viewing and portfolio
purposes; no licence to reuse it is granted.
