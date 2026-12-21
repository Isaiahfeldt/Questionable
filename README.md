<section id="top">
    <p style="text-align:center;" align="center">
        <img align="center" src="https://github.com/qstxiv/icons/raw/main/Questionable.png" width="250" />
    </p>
    <h1 style="text-align:center;" align="center">Questionable</h1>
    <p style="text-align:center;" align="center">
        Automated quest helper designed to do your quests for you.
    </p>
</section>

<!-- Badges -->
<p align="center"> 
<!-- Build & commit activity -->
  <a href="https://github.com/PunishXIV/Questionable/commits/new-main" alt="Commits">
    <img src="https://img.shields.io/github/last-commit/PunishXIV/Questionable/new-main?color=00D162&style=for-the-badge" /></a>
   <a href="https://github.com/PunishXIV/Questionable/commits/new-main" alt="Commit Activity">
    <img src="https://img.shields.io/github/commit-activity/m/PunishXIV/Questionable?color=00D162&style=for-the-badge" /></a>
  <br> 
<!-- Other -->
  <a href="https://github.com/PunishXIV/Questionable/issues" alt="Open Issues">
    <img src="https://img.shields.io/github/issues-raw/PunishXIV/Questionable?color=EA9C0A&style=for-the-badge" /></a>
  <a href="https://github.com/PunishXIV/Questionable/graphs/contributors" alt="Contributors">
    <img src="https://img.shields.io/github/contributors/PunishXIV/Questionable?color=009009&style=for-the-badge" /></a>
<br>
<!-- Version -->
  <a href="https://github.com/PunishXIV/Questionable/tags" alt="Release">
    <img src="https://img.shields.io/github/v/tag/PunishXIV/Questionable?label=Release&logo=git&logoColor=ffffff&style=for-the-badge" /></a>
  <a href="https://github.com/sponsors/alydevs" alt="Sponsor">
    <img src="https://img.shields.io/github/sponsors/alydevs?label=Sponsor&logo=githubsponsors&style=for-the-badge" /></a>
<br>
  <!-- Discord -->
  <a href="https://discord.gg/Zzrcc8kmvy" alt="Discord">
    <img src="https://discordapp.com/api/guilds/1001823907193552978/embed.png?style=banner2" /></a>
</div>
</p>

<section id="contents">

### Contents
* [About](#about)
* [Companion Plugins](#deps)
* [Installation](#installation)
* [Commands](#commands)
* [Contributing](CONTRIBUTING.md)

</section>

<section id="about">

# About

<p> Questionable is a third-party plugin for <a href="https://goatcorp.github.io/" alt="XIVLauncher">XIVLauncher</a>.<br><br>
    It automates quest completion by navigating to objectives while also handling dialogue, interaction, and task fulfillment for eligible quests, streamlining all quest progression processes. <br><br>
    This plugin was originated by <a href="https://github.com/carvelli" alt="Liza">Liza Carvelli</a> and is maintained by the team at <a href="https://puni.sh/">Puni.sh</a>, specifically:
    <ul>
    <li><a href="https://github.com/alydevs">alydev</a></li>
    <li><a href="https://github.com/Kiarra14">Kiarra</a></li>
    <li><a href="https://github.com/Kagekazu">Kage</a></li>
    <li><a href="https://github.com/Jaksuhn">Jaksuhn</a></li>
    <li><a href="https://github.com/erdelf">erdelf</a></li>
    <li><a href="https://github.com/NightmareXIV">Limiana</a></li>
    </ul>
</p>

</section><br>

<!-- Contributing -->
<section id="contributing">

# Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md)

</section><br>

<!-- Companion Plugins -->
<section id="deps"><br>

# Companion Plugins

This plugin relies on other tools to function optimally.

## Required

Each of the following plugins is required for specific reasons:

- ### [vnavmesh](https://github.com/awgil/ffxiv_navmesh)  
Handles in-zone navigation. It enables your character to move seamlessly from one quest objective to the next.

- ### [LifeStream](https://github.com/NightmareXIV/Lifestream)  
Proper fast-travel functionality within cities using Aetherytes and Aethernet Shards.

- ### [TextAdvance](https://github.com/NightmareXIV/TextAdvance)  
Automated quest interactions, including accepting and turning in quests as well as skipping cutscenes and dialogue.

## Optional

The following plugins enable extra functionality in Questionable.

### Combat Automation

For rotation/combat automation, select one of these plugins. Questionable recommends and actively works with the developers of Boss Mod (VBM) and Wrath Combo to ensure the best experience for users of this plugin, but other options are supported.

- ### [Boss Mod (VBM)](https://github.com/awgil/ffxiv_bossmod)
A plugin that provides boss fight radar, auto-rotation, cooldown planning, and AI. All of its modules can be toggled individually.

> [!WARNING]
> This fork adds experimental BossMod Reborn support. Upstream Questionable does not support Reborn. Load only one BossMod variant at a time; both publish the same IPC names.

With Reborn loaded, the Boss Mod combat option displays **BossMod Reborn** and opens `/bmr`. Quest Battles uses the loaded BossMod variant, independently of the normal combat solver (including RSR). This does not make RSR the solo quest-battle rotation provider or change AutoDuty's configuration.

Reborn uses `/bmrai off`, its `List<string>` configuration IPC, and the optional `BossMod.ObstacleMap.ClearTempMap` API instead of original-only chat commands. The shared combat modules are used in separate `Questionable ... - Reborn` presets. Rejected preset creation/activation stops setup. Quest-battle settings are restored after the run, including when the duty switches between multiple presets. Loading both variants blocks BossMod automation.

### Fork validation and testing

Run `dotnet run --project Questionable.CompatibilityChecks` for transport-independent checks of the actual integration source. The harness substitutes the plugin transport and game services; it does not validate the game runtime or real preset deserialization. All preset module names were checked against Reborn source commit `3014155f0cd118ad3ba30028bf768f142b5c2232`.

Version **15.756.3.65** replaces ImageSharp icon resizing with Dalamud-owned shared icon textures, removing the licensed build dependency. ImGui scales the icons at draw time; check their appearance in-game. Build with:

```sh
dotnet build Questionable/Questionable.csproj -c Release -m:1 -p:Platform=x64 -p:EnableWindowsTargeting=true -p:DalamudLibPath=/path/to/dalamud/
```

In-game testing is pending:

1. Load only Reborn and confirm detection in Dependencies. Select BossMod combat for an overworld quest; verify targeting, actions, stopping, and no unknown-command messages.
2. Select RSR for normal combat and enable Quest Battles. Run a supported solo duty; confirm Reborn activates its quest-battle preset, handles positioning/actions, and completes scripted transitions without concurrent RSR actions.
3. Test duty completion, cancellation, and a failed/retried duty. Confirm the active Questionable preset clears and the original `EnableQuestBattles` / `ClearPresetOnCombatEnd` settings are restored after multiple phase changes.
4. Verify AutoDuty's separate rotation configuration still works. Questionable cleanup must leave unrelated presets alone.
5. Reload with original Boss Mod only and check its existing behavior. Load both variants to confirm the conflict notice and refusal to start BossMod automation.

Version **15.756.3.66** merges upstream 15.756.3.65 (Starlight Celebration 2026 quests, 2026-12-21 sync); the fork patches are unchanged.

AI assistance: these fork changes were prepared using OpenAI Codex. In-game validation remains pending. Version 15.756.3.65 is distributed for testing through [Isaiahfeldt/ffxiv](https://github.com/Isaiahfeldt/ffxiv).

- ### [Wrath Combo](https://github.com/PunishXIV/WrathCombo)
Wrath Combo is a heavily enhanced version of the XIVCombo plugin, offering highly customisable features and options to allow users to have their rotations be as complex or simple as possible, even to the point of a single button; for PvE, PvP, and more.

- ### [Rotation Solver Reborn](https://github.com/FFXIV-CombatReborn/RotationSolverReborn)
RotationSolverReborn is a community-made fork of the original RotationSolver plugin for Final Fantasy XIV. This tool is designed to enhance your gameplay experience by performing your rotation as optimally as possible, including heals, interrupts, mitigations, and MP management.

### Other Features

The following plugins are recommended, but not required.

- ### [CBT (formerly known as Automaton)](https://github.com/Jaksuhn/Automaton)
CBT is a tweak collection plugin that largely focuses on automating small and frequent tasks. Questionable uses it for the "Sniper No Sniping" tweak, which automatically completes sniping tasks introduced in Stormblood.

- ### [Pandora's Box](https://github.com/PunishXIV/PandorasBox)
Pandora's Box is a tweak collection plugin. Questionable uses it for the "Auto Active Time Maneuver" tweak, which automatically completes active time maneuvers in duties.

- ### [Artisan](https://github.com/PunishXIV/Artisan)
Artisan is a plugin for automating crafting. Questionable uses it for quests that involve crafting.

- ### [Autohook](https://github.com/PunishXIV/Autohook)
Autohook is a plugin for automating fishing. Questionable uses it for quests that involve fishing.

- ### [AutoDuty](https://github.com/ffxivcode/AutoDuty)
AutoDuty is a plugin that serves as a tool to assist in the creation and following of paths through dungeons and duties. Questionable uses it to automate the completion of duties that are required for certain quests.

</section><br>

<!-- Installation -->
<section id="installation"><br>

# Installation

<img src="https://github.com/PunishXIV/WrathCombo/raw/main/res/readme_images/adding_repo.jpg" width="450" />

Open the Dalamud Settings menu in game and follow the steps below.
This can be done through the button at the bottom of the plugin installer or by
typing `/xlsettings` in the chat.

1. Under Custom Plugin Repositories, enter `https://love.puni.sh/ment.json` into the empty box at the bottom.
2. Click the "+" button.
3. Click the "Save and Close" button.

Open the Dalamud Plugin Installer menu in game and follow the steps below.
This can be done through `/xlplugins` in the chat.

1. Click the "All Plugins" tab on the left.
2. Search for "Questionable".
3. Click the "Install" button.
</section><br>

<!-- Commands -->
<section id="commands">

# Commands

<table>
<thead>
<tr>
<th align="left"><strong>Chat command</strong></th>
<th align="left"><strong>Function</strong></th>
</tr>
</thead>
<tbody>
<tr>
<td align="left"><code>/qst</code></td>
<td align="left">Opens the Questing window.</td>
</tr>
<tr>
<td align="left"><code>/qst config</code></td>
<td align="left">Opens the Configuration window.</td>
</tr>
<tr>
<td align="left"><code>/qst start</code></td>
<td align="left">Starts doing quests.</td>
</tr>
<tr>
<td align="left"><code>/qst stop</code></td>
<td align="left">Stops doing quests.</td>
</tr>
<tr>
<td align="left"><code>/qst reload</code></td>
<td align="left">Reloads all quests data.</td>
</tr>
<tr>
<td align="left"><code>/qst which</code></td>
<td align="left">Shows all quests starting with your selected target.</td>
</tr>
<tr>
<td align="left"><code>/qst zone</code></td>
<td align="left">Shows all quests starting with your current zone.<br> (<b>NOTE</b>: This only includes quests with a valid quest path and are currently visible &amp; unaccepted.)</td>
</tr>
</tbody>
</table>

</section><br>

<!-- Punish Logo & Discord -->
<div align="center">
  <a href="https://puni.sh/" alt="Puni.sh">
    <img src="https://github.com/PunishXIV/AutoHook/assets/13919114/a8a977d6-457b-4e43-8256-ca298abd9009" /></a>
<br>
  <a href="https://discord.gg/Zzrcc8kmvy" alt="Discord">
    <img src="https://discordapp.com/api/guilds/1001823907193552978/embed.png?style=banner2" /></a>
</div>
<br>
