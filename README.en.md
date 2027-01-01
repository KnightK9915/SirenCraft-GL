# SirenCraft-GL

[简体中文](README.md) · [繁體中文](README.zh-TW.md) · **English** · [日本語](README.ja.md) · [한국어](README.ko.md)

The international client fork of [SirenCraft](https://github.com/extrant/SirenCraft) supports five interface languages and retains the original IPC. Benchmark results below come from the upstream project.

## Install and update in game

Open `/xlsettings` and find **Custom Plugin Repositories** under **Experimental**. Paste this URL, click **+**, make sure the entry is enabled and save.

```text
https://raw.githubusercontent.com/KnightK9915/AetherPlaza/main/repo.json
```

If you used the standalone SirenCraft-GL repository, remove its old URL and use AetherPlaza above. Add it only once.

Open `/xlplugins`, search for **SirenCraft-GL** and install it. Check **Installed Plugins** for future updates.

> If you loaded `SirenCraft.dll` manually, disable that development plugin first. The original and GL versions share the internal name `SirenCraft`. Load only one at a time.

## Plugin language

Run `/sirencraft` and choose a language in the first row of settings. The change is saved immediately. You can also use `/sirencraft lang en` with any of the codes zh-cn, zh-tw, en, ja or ko. Only in-game windows and command help change language. The installer description, logs, offline CLI and IPC retain their original text.

- Simplified Chinese uses upstream names. Lumina reads English and Japanese action and crafted item names by ID from your client.
- Traditional Chinese and Korean names come from the Item, Action, CraftAction, Addon and Status sheets in the [Traditional Chinese](https://github.com/thewakingsands/ffxiv-datamining-tc) and [Korean](https://github.com/Ra-Workspace/ffxiv-datamining-ko/tree/refactor/csv) datasets. SQUARE ENIX owns the game data and names.
- The Traditional Chinese tables lack 488 item names, Action 46843 and Addon 14218. These use converted Simplified Chinese until updated entries are available. New items without a regional translation fall back to English.
- Edit `plugin/SirenCraft.Plugin/Locale`. Each `UI.txt` row contains a key followed by Simplified Chinese, Traditional Chinese, English, Japanese and Korean, separated by vertical bars. `Regional.tsv` contains sheet name, row ID, Traditional Chinese and Korean. Rebuild the DLL after editing either embedded resource.
- Run `python -X utf8 -I tools/check_locale.py` to check placeholders, keys and coverage. After building LocalExport, append your local sqpack path to verify English and Japanese crafting condition names.

## Local build and update

Install the .NET 10 SDK, Python 3.10+ and Dalamud API 15 for the international client. Run this in PowerShell from the repository root.

The bundled data matches the international client of the same version and is ready to use. For a custom Dalamud installation, set `DALAMUD_HOME` in this shell to the directory containing `Lumina.dll`.

```powershell
python -B -X utf8 -I tools/update_gl.py --keep-net
```

The script reads the game path from XIVLauncher. Append `--game "D:\Games\FFXIV"` to specify the installation directory or its game folder. `--check` exports and compares data only. `--dry-run --keep-net` also runs self-tests. A normal update replaces data and builds the plugin only after tests pass, keeping the previous data in `backup`.

The exporter reads English action descriptions by level into `action_effects.tsv`. If actions change, the update pauses. Review the differences and adjust the simulator as needed before rerunning with `--skills-checked`. Self-tests still have to pass. Rebuild after editing the tables because the program embeds action values and the level cap.

- Dalamud’s Lumina reads English sheets from local sqpack files without changing your client language. If the layout differs from `tools/LocalExport/layout.json`, export stops. Verify the fields before updating the signatures.
- Recipes, gear, food, medicine and materia reuse Chinese names by item ID. Actions use action IDs. Missing names fall back to English. Keep the name sources, condition probabilities, gear sets, test cases and model in `data`.
- Load `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll` with its dependencies and data subdirectory intact. The internal name is still SirenCraft. Do not load both versions at once.
- Start with `/sirencraft demo`, then use Trial Synthesis to check progress, quality, durability, conditions, hotbar highlights and review. Automatic actions are off by default.

## Workshop journal

Switch between day and night themes in settings. Open `/sirencraft records` to browse local crafting history. Confirming Clear a second time deletes records for every month and resets statistics.

In Cosmic Exploration, the plugin tracks which item you’re crafting and reserves shared action uses for later items, except on missions with a variable item count. Mission collectables earn 700 points at the highest threshold and 1,000 at maximum quality. Most gold ratings require a perfect score on every item, so the solver keeps aiming for maximum quality. The hint shows your score and the gold target.

## Overview

SirenCraft is a crafting solver for FINAL FANTASY XIV. After each action it recalculates the next move from the current condition and remaining resources. Normal recipes, collectables, leveling crafts and expert recipes share the same solver.

This repository includes the solver, international Dalamud plugin, offline simulator, training code and benchmark tools.

![21 solver configurations across 56 recipes](results/全景.png)

## Benchmarks

Upstream used icexiv’s [craft-solver-bench](https://github.com/icexiv/craft-solver-bench) simulator and test set of 56 recipes from patches 2.0–7.55, including 19 expert recipes. Each solver received the same conditions and random numbers.

| | All 56 | 19 expert | Time per expert step |
|---|---|---|---|
| **SirenCraft** | **98.3%** | **97.9%** | 1 ms |
| SirenCraft, one level deeper | 98.3% | 97.7% | 12 ms |
| icexiv, strongest setting (published) | 98.0% | 95.8% | |
| icexiv, strongest setting (upstream rerun) | 97.8% | 95.4% | 43 ms |

![Results by patch](results/分区.png)

The expert success rate was about two percentage points higher than icexiv’s, mainly on 6.x Splendorous Tool recipes. Overall results were within the margin of error. SirenCraft trailed slightly on 7.x normal recipes.

The original test ran 30–50 trials per recipe. At 200 trials per recipe, upstream measured 98.1% overall and 97.7% on expert recipes. One more level reached 98.2% and 97.8% at roughly ten times the cost, so the default depth is two.

Success rates count only the top tier. This chart weights results by actual in-game rewards.

![Reward scores](results/规则得分.png)

Memory use was 91 MB, compared with a little over 10 MB for the Rust-based icexiv. The chart compares runtime costs.

![Runtime costs](results/开销.png)

With weaker gear, the solver may aim for a lower tier. At gear deficits of 10 or 20 levels it earned fewer perfect scores than icexiv but failed far fewer crafts.

![Results with weaker gear](results/低装.png)

See `results/` for raw scores, step counts and timings by recipe.

## How the solver works

Crafting is a single-player decision problem with known probabilities for action success and the next condition. A learned value function and depth-limited expectimax weight every outcome by its exact probability. Identical states produce identical advice.

**Evaluation** uses the afterstate, just after an action resolves and before the next condition appears. A small MLP has 347 sparse inputs, layers of 256 → 32 → 32 and about 98,000 parameters. Two heads predict time-discounted success probability and time remaining. An NNUE-like accumulator adds fixed features once per craft. A hand-written 256-bit SIMD forward pass takes about one microsecond.

**Features** encode remaining progress and quality as multiples of base progress and quality gains using piecewise linear encoding. Inputs also include condition probabilities, maximum durability and unlocked actions. The model does not see recipe IDs and works across gear, recipes and levels.

**Search** looks two levels ahead by default. It ranks legal actions, expands the top six and prunes estimates below 80% of the current best. It branches on success, failure and each condition, then backs up the best next action value. The final score subtracts elapsed time times its unit cost, favoring faster paths when chances are close.

**Reward tiers** matter for collectables and HQ crafts. Below an 80% chance of the top tier, the root evaluates weighted rewards across tiers. Recipes with a minimum quality requirement optimize only the probability of meeting it.

**Training** combines self-play and approximate value iteration. An ε-greedy policy explores actions. Each afterstate gets a one-step Bellman backup over all actions and conditions, followed by TD(λ). Adam trains from a three-million-entry replay buffer with cross-entropy for success and squared error for time. Over 13,000 recipes form 772 parameter groups. Training randomizes level, stats, specialist status and access to Manipulation, varies difficulty, durability and condition probabilities, and sometimes starts mid-craft. It runs entirely on CPU.

The solver is pure C# with no third-party dependencies or network access.

## Plugin

Once data is up to date, build just the plugin with this command.

```powershell
dotnet build plugin/SirenCraft.Plugin -c Release
```

Add `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll` to Dalamud’s Dev Plugin Locations.

During synthesis, a window beside the crafting UI shows the next action, success estimate and time remaining. It highlights the action on your hotbar. The optional engine panel shows alternatives, continuations and probability trends.

- `/sirencraft` Open settings
- `/sirencraft demo` Simulate a craft without performing in-game actions
- `/sirencraft review` Review the last craft

**Use actions automatically is off by default.** The default delay is 500 ms. Using this feature violates the game’s terms and may result in an account ban.

Craft records stay on your machine and omit character and world names. You can disable recording.

### Integration with other plugins

Dalamud IPC uses primitive types and JSON. No DLL reference is required.

```csharp
var solve = pi.GetIpcSubscriber<string, string>("SirenCraft.Solve");
var reply = solve.InvokeFunc("""{ "recipe": 38253, "craftsmanship": 5700, "control": 5600, "cp": 650, "level": 100 }""");
// { "ok": true, "name": "闲静", "actionId": 100394, "chance": 0.8, "seconds": 170.4, ... }
```

During synthesis, `SirenCraft.GetNextAction` returns the next action ID. `SirenCraft.AdviceChanged` notifies subscribers when advice changes. See the [sample wrapper](plugin/示例/调用示例.cs). Other plugins cannot enable automatic actions.

## Known limitations

- Estimates for the Good condition on normal recipes at level 90+ range from 12% to 25%. The solver assumes 18% pending more data.
- Recipes that require a crafting facility buff are unsupported.
- After game updates, export local data again and check the crafting UI and action rules.

## Offline simulator

```powershell
dotnet build src/SirenCraft.Cli -c Release
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll selftest
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll play 38253 --preset high --specialist
```

Run the CLI without arguments to list all commands.

## Reproducing the benchmarks

Download craft-solver-bench, apply `tools/bench/runner-windows.patch` to its `runner` and build with Cargo. The patch adapts process startup and memory measurement for Windows. The original Linux simulator and random number generation are unchanged. Then run the following commands.

```powershell
dotnet build tools/bench -c Release
python -X utf8 -I tools/bench/run.py --bench <benchmark-dir> --runner <bench-runner.exe> --cmd "dotnet tools/bench/bin/Release/net10.0/sirencraft-bench.dll" --out results/bench/sirencraft.json
python -X utf8 -I tools/chart/charts.py --bench <benchmark-dir>
```

Use `tools/train` to train a model on CPU. After a game update, `tools/update_gl.py` exports local data, retrains when needed and compares the models head to head. It replaces the previous model only if performance holds up.

## Acknowledgments

The author of [icexiv-craft](https://github.com/icexiv/icexiv-craft) also created the benchmark suite. [Artisan](https://github.com/PunishXIV/Artisan), [Craftimizer](https://github.com/WorkingRobot/Craftimizer), [raphael-rs](https://github.com/KonaeAkira/raphael-rs), [Teamcraft](https://github.com/ffxiv-teamcraft/simulator) helped verify crafting rules. Upstream Chinese names come from [ffxiv-datamining-cn](https://github.com/thewakingsands/ffxiv-datamining-cn). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for details.

The code is licensed under MIT. Game data and names belong to SQUARE ENIX. This project is unaffiliated with SQUARE ENIX.
