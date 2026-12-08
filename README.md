# SpellSteel (client code excerpt)

SpellSteel is my online collectible card game, built in Unity (C#) for WebGL, Steam, iOS and Android.

> **Limited share.** SpellSteel is a commercial product, so this repository contains only part of the client:
> gameplay, board and UI code. The networking layer, server, payment integrations, art, audio and paid
> third-party asset packages are not included, so the project does not build as-is.
> I'm happy to give read-only access to the full repository on request.

## What's here

| Folder | Contents |
|---|---|
| `Assets/Scripts/Core` | Local game engine (rules, abilities, CPU opponent with difficulty levels), game manager, snapshots, settings, localization |
| `Assets/Scripts/Board` | Board controller and animation queue: card draw/play, attacks, spells, hero powers, damage/heal badges, VFX, turn timer, mulligan, sacrifice |
| `Assets/Scripts/MainMenu` | Deck builder, market, chests, seasons and leaderboard, profile, settings |
| `Assets/Scripts/Tutorial` | Scripted tutorial director and overlay |
| `Assets/Shaders` | Card glow (SaberSimple) and UI shaders; `Assets/Editor/SdfBaker.cs` bakes card outline SDFs for the glow |

## Gameplay features

- Six races with hero powers; keywords such as aegis, taunt, rush, warcry, dirge, lifesteal and shadow
- CPU opponent that plans attacks combinatorially and evaluates spell targets
- Server-authoritative PvP; the client replays opponent steps through an animation queue so state and visuals stay in sync
