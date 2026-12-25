# Unattended tests

HS2Next is tested by batch jobs: Editor methods (`Assets/HS2Next/Editor/*Test.cs`) run as `-executeMethod <Class>.Run` in a
batch-mode Unity, plain-Mono suites run the engine-free code without Unity, and player rows test the built app through its
automation bridge. `Tools/run_tests.ps1` runs them one after the other and writes a summary. This page says how to run the
suite, what a row needs, and where the results go.

## What you need

- Unity 6000.6.5f1, PowerShell 7 (`pwsh`) and Python 3 (standard library only), as for building
  ([README.md](../README.md), "Building from source").
- A Honey Select 2 install, named by `hs2Root` in `Config/settings.local.json` (copy it from `Config/settings.example.json`).
  Most rows build characters, items or maps from the game's data and cannot run without it.
- The test targets: `Tools/targets.json` names the cards, animation rows and folders the rows use (the visual female and
  male cards, the card folders, cards to skip). Copy `Tools/targets.example.json` to `Tools/targets.json` and fill it with
  files of your install; `TestTargets` checks it. Without `Tools/targets.json` the runner reads the example, and rows that need
  a target report WARN.
- Some rows compare HS2Next with recordings of the running game (numbers taken through an automation plugin of HS2 Studio)
  or with baselines recorded on the reference install (`Cache/compare*`, `Cache/maker`, `Cache/shapemeasure`, ...). These
  recordings are not part of the repository. A row whose recording is absent is not started and reports
  **WARN "development input absent: <path>"**; the summary counts these WARNs on a line of their own. They are not failures.
- Free memory: `Tools/unity_batch.ps1` waits until 8 GB are free before it starts Unity, at most 10 minutes (`-RamWaitMin`; then it exits 125 without starting Unity).

## Running the suite

```powershell
pwsh -File Tools\run_tests.ps1 -Quick                  # the everyday suite: headless rows + the plain-Mono rows (-List shows the minutes)
pwsh -File Tools\run_tests.ps1                         # headless + graphics + player rows
pwsh -File Tools\run_tests.ps1 -Full                   # + the long rows (every card once, the item and map corpora): several hours
pwsh -File Tools\run_tests.ps1 -Only LookTest,ShapeMapTest.*   # named rows, wildcards allowed
pwsh -File Tools\run_tests.ps1 -Full -Changed HEAD -List       # the rows a working-tree change affects, without running them
pwsh -File Tools\run_tests.ps1 -Quick -NoMono          # without the plain-Mono rows
```

- `-List` prints the rows a command would run (id, group, areas, the last known minutes) and starts nothing.
- Groups: **headless** (edit-mode Editor jobs with `-nographics`; most of them share one Unity process, the HeadlessBatch;
  `BakeTest` and `ScriptTest` run alone because they load test plugins whose assemblies `BridgeCoreTest` has already loaded in
  that process, and an assembly of one name cannot be loaded twice in a process),
  **graphics** (Editor jobs that render, and play-mode jobs), **player** (the app player is built and tested through its
  bridge), **full** (long rows: all cards, corpora, timing), **mono** (plain-Mono suites, `Tools/mono_tests.ps1`, started in
  the background with `-Quick`). `-Quick` = headless + mono; the default = headless + graphics + player; `-Full` = all.
- `-Area <a,b>` selects the rows tagged with these areas; `-Changed <revision or range>` maps the changed paths through
  `Tools/test_areas.json` to areas and rows (`-Changed HEAD` = the working tree against HEAD, `A..B` = a range). Both narrow the
  group selection; `-List` shows what they selected. A path that no entry of `test_areas.json` matches is printed as UNMAPPED.
  Documentation selects nothing (`Docs/**`, `**/*.md`), except the files rows read: an entry with `"unignore": true` wins over
  those rules (`Reference/COMMANDS.md` selects `CommandsDoc`, `Reference/PLUGINS*.md` `ApiSurfaceTest`, both the plugin kit's and
  the release folder's rows).
- `-List` marks a row whose arguments pick a part of its groups with `[-only: n groups]`. Its "last" minutes come from the
  newest runs of the same kind first (`-Quick` runs for `-Quick`), since a `-Quick` row may run a part of its groups.
- `-SelfTest` runs the runner's own checks with no Unity and no row (time budgets, the `-Quick` part check, the environment
  stop, the licence line, the backup note, the run id, the port reader, the texture check's copies): a `SUMMARY: n PASS, m FAIL`
  line, exit 0 or 1, a few seconds.
- `-EnvStopAfter <n>` (default 3; 0 = never): when n Unity jobs in a row end with the same exit that never comes from a test
  (198, the licence; 125, unity_batch's stall stop or its lock or free-RAM wait), the suite stops: the rows after it report
  `NOT RUN` ("not run: environment - ..."), the summary has an "Environment stop:" line and the runner exits 3. A HeadlessBatch
  process that ends so before its first member reports its members `NOT RUN` too.
- `-Gfx d3d11 | d3d12` runs the graphics jobs with that graphics API (the default is Unity's, D3D12). A row that lost the
  graphics device is re-run alone with `-Only`, once with each API. A row that lost it twice in a week runs with D3D11 by its
  own setting in the runner (`ScriptTest.play`); `-Gfx` overrides that.
- `-GpuLock <file>` and `-InputLock <file>`: before every graphics job and every player run the runner waits until both files
  are absent and holds the GPU lock while the job runs; windowed players also take the input lock. Use them when several
  processes share the machine.
- `-NoOfflineCompile` leaves out the offline compile check that the runner runs once before the first row.

Only one Unity may open the project at a time: `Tools/unity_batch.ps1` takes a machine-wide lock, and the runner waits for it.
Every row has a time limit; a row that exceeds it FAILs and its process is stopped. The runner's own python helpers (the thumbnail and loose-PNG censuses, the binary scan, LeakCheck, ApiDocs, the commands check, the offline compile check, mod_sweep_report.py) also run under a time limit (exit 124 when stopped); its git calls (the -Changed selection, PlayerBuild.app's check for modified tracked files) are not bounded.

`Tools/unity_batch.ps1` run by hand stops its own Unity when the job's log has not changed for `-StallMin` minutes (default 30;
0 turns this off), or for `-StallEndMin` minutes (default 3) once the log shows that Unity is shutting down. It prints why and
exits 125; the error lines and the last `-Tail` lines of the log follow, as after a timeout (124); a lock wait, or a free-RAM wait longer than `-RamWaitMin` minutes (default 10; below `-MinFreeGB`), also exits 125, and the printed line tells them apart. It never touches another Unity process. Pass
`-StallMin 0` to a job that can stay quiet that long, such as an idle `BridgeServe`. `-StallSelfTest` checks the watcher and the
licence classes below with a fake Unity (no Unity, no project, about 2 min). The runner passes `-StallMin 0` to its rows: it watches
them itself. The lock-file wait has its own `-LockWaitMin`, counted after the machine-wide lock was taken.

The licence: Unity exits 198 when it cannot use its licence (the token expired: `'com.unity.editor.headless' was not found` in the
log), and then every job of an unattended run fails at its start. `Tools/unity_batch.ps1` exits 198 for such a job, whatever Unity's
own code, with a line `[unity_batch] licence failure: ...` and the remedy: start Unity Hub once so that it refreshes the licence, then
run again. When the shell was started by Visual Studio Code, start the Hub without the `ELECTRON_RUN_AS_NODE` variable that VS Code
sets (with it the Hub ends at once, without a window). A job that ran while the token could not be refreshed (`Access token is
unavailable; failed to update`) keeps its exit code and prints `[unity_batch] licence warning: ...`; the summary counts both kinds.

## Results

Each run writes `Spike/out/tests/<yyyyMMdd-HHmm>/`, or `<yyyyMMdd-HHmmss>/` when a run of that minute exists (a run takes its folder
at its start, with a `runner.txt` created exclusively, so two runs never share one; `-List` and `-SelfTest` take none):

- `summary.md`: the mode, a `Git:` line (HEAD and the changed paths at the start), the graphics API and device-loss line, a
  `Licence:` line (the licence failures and warnings of the run's Unity jobs, also when every row passed), the environment stop if
  one came, the WARN counts; one line per row (PASS / FAIL / WARN / NOT RUN, minutes, key numbers); the `Budgets:` line with an
  "over budget: row, seconds, budget" line per row that took longer than its budget; notes (among them the last backup: the newest
  `HS2Next_*.tar.zst` named, its age in days and the commits since);
- a copy of every row's report (`<row id>__<report>.txt`) and each Unity job's console (`<row id>.console.txt`); the Unity logs
  are in the log folder of `Tools/unity_batch.ps1` (`HS2N_LOG_DIR`, else `tmp\hs2next_logs` on the system drive).

The runner exits 1 when a row FAILed and 3 after an environment stop. WARN and NOT RUN do not fail the suite. Reports live under
`Spike/out/` (git-ignored); most have a first line `SUMMARY: ...` or `N passed, M failed`.

Time budgets: `Tools/test_budgets.json` (development-only: minutes of the development machine, not in the export) holds per row the
median minutes of its last passing results, apart for `-Quick` runs and the others. A row over max(median x factor, median + a floor)
gets its "over budget" line; a budget never changes a verdict. Without the file the summary says "no budget table". It is written by
`python -I Tools/suite_ledger.py --write-budgets Tools/test_budgets.json` (write it again after an integration's `-Quick` and `-Full`).

The ledger: `python -I Tools/suite_ledger.py` reads every stored `summary.md` and prints per row the runs, the FAILs, how often a FAIL
was followed by a PASS of the same row within 24 h (a flake or a fix; "same tree" when both runs carry the same `Git:` line), the
median minutes per kind of run and the last results. It writes `Spike/out/tests/ledger/suite_ledger.md` and nothing else; the ledger
stays on the machine (the summaries' notes name card files). `--rows 'ChainTest*,Mono.*'` narrows it. Standard library only.

## What the rows need

| Input | Rows | Without it |
| --- | --- | --- |
| the game install (`hs2Root`) | almost every Editor and player row | the row fails at its start (missing content) |
| `Tools/targets.json` | in `-Quick`: `TestTargets`, `ImportTest`, `SceneRuntimeTest`, `ItemMotionTest` (and `.play`), `FkWriterTest`, `IkSolverTest`, `PoseImportTest`, `IkDriverTest`, `UiOpsTest`, `PauseTest`, `PausedEditTest`, `CharaStateTest`, `UiShellTest.play`, `UiListsV12Test.play`, `HAnimeTest`, `MosaicTest`, `BridgeCoreTest`, `TimelineTest`, `AdvancedPoseTest`, `ModifierOrderTest`, `MaterialEditTest`, `ConstraintTest`, `WetTest`, `RagdollTest`, `BakeTest`, `ScriptTest`, `ClothKernelTest`, `ClothTest`, `DrapeKernelTest`, `DrapeTest`, `UndressKernelTest`, `UndressTest`, `TearLookTest`, `AssetRedirectTest` and the Maker rows (`MakerCoreTest`, `MakerUnitTest`, `MakerEditTest`, `MakerFaceTest`, `MakerBodyTest`, `MakerHairTest`, `MakerClothesTest`, `MakerAccessoriesTest`, `MakerFileTest`, `MakerSchemaTest`); also `CharaRenderTest`, `StreakProbe.check`, `PlayerSmoke`, `CommandsDoc`, `TimelineTest.play`, `TimelineCheck.player`, `AdvancedPoseTest.play`, `AdvancedPoseCheck.player`, `UiEscTest.play`, `AdvancedPoseTest.recon`, `BakeTest.render.*`, `BakeTest.play`, `BakeCheck.player`, `ScriptTest.play`, `ScriptCheck.player`, `ClothTest.render`, `ClothTest.play`, `ClothCheck.player`, `DrapeTest.render`, `DrapeTest.play`, `DrapeCheck.player`, `UndressTest.render`, `UndressTest.play`, `UndressCheck.player`, `UndressRehearsal.player`, `TearLookTest.render.look`, `TearLookTest.render.shots`, `TearLookTest.render.walks`, `TearLookTest.play`, `TearLookCheck.player`, `TearLookRehearsal.player` and the player acceptance rows | WARN (development input absent) |
| a local list of cards with bone modifiers (`Cache/compare_mods/cards.json`) | `ModifierOrderTest`, `MosaicTest`, `AdvancedPoseTest.play`, `AdvancedPoseCheck.player` | the row runs and leaves those checks out with a WARN line in its report |
| recordings of the running game (`Tools/compare_poses.json`, `Cache/compare`, `Cache/shapemeasure/<set>_samples.csv` / `_bones.csv`: each ShapeMapTest row declares its own set's files, the oor row the eight `_oor` files) | `PoseImportTest`, `IkDriverTest`, `CompareTest`, `ShapeMapTest.*` | WARN (development input absent) |
| the S1 baselines (`Cache/maker/baseline`) | `MakerCoreTest` | WARN (development input absent) |
| the record of the imported material arrays (`Cache/maker/me_corpus_7b8c37c.tsv`, kept locally, never taken again) | `MaterialEditTest.corpus` | WARN (development input absent) |
| census texts of the reference install (`Tools/survey/redirect_step0_census.txt`) | `AssetRedirectTest` | WARN (development input absent) |
| further recordings (`Cache/items`, `Cache/compare/routes`, `Cache/compare/maker`) | `ItemTest`, `ItemMotionTest`, `RouteTest`, `BridgeCoreTest` | the row runs and skips those checks with a WARN line in its report |
| a graphics device | the graphics and player groups | the row cannot run headless; run it on a machine with a GPU |
| the built app (`Builds/App`) | player rows after `PlayerBuild.app` | the player rows build it first |
| the texture check's repaired copies (`Cache/texguard`: its index `repaired.tsv` and every copy it names; no row rebuilds them) | `TextureCheckTest.parity` | WARN "not run: Cache/texguard missing (...)": run `python -I Tools/texguard_repair.py --force` by hand (about 6.9 GB) |
| the .NET SDK | the plugin rows (sample and test plugins are built with `Tools/plugins.ps1`), `BakeTest` (it builds the row probe and the kit's Shapes), `ScriptTest` (JX3 builds a test plugin when `BridgeCoreTest` has not staged it), the player checks with a test plugin | the plugin rows FAIL |
| the old bakes of the game install (`UserData/CharaToItem`, read in place, never written) | `BakeTest` (BH1, BH3), `BakeTest.render.import` (BH2-BH4), `BakeCheck.player` (BW10) | BH1 (its part on those files), BH2, BH3, BH4 and BW10 each print one WARN line and count no FAIL |

Each row declares its development-only inputs in `Tools/run_tests.ps1` (`-DevInputs`); `-List` marks a row whose input is
absent ("WARN, not started here"). Without any of them, `-Quick` starts only the rows that declare none and reports the others as WARN (`-List` names them); with
only your own `Tools/targets.json`, 5 rows remain WARN (`PoseImportTest`, `IkDriverTest`, `CompareTest`, `MakerCoreTest`,
`AssetRedirectTest`) and the five `ShapeMapTest` rows, which have no measured sets to compare. The rows outside `-Quick`
(graphics, player, full) need `Tools/targets.json` and often the recordings as well; only the rows named above declare them so far.

The first run on an empty cache scans the whole install (the zipmod list cache, the texture verdicts): expect several extra
minutes in the first row that loads content.

## The publication check (`LeakCheck`)

`python -I Tools/leak_check.py` is the first row of every suite (no Unity). It checks the files that the repository publishes:
every tracked file must be classified by `Tools/export_manifest.json` as published or not, and the published files may hold
no drive or profile path, e-mail address or private string (local patterns in `Config/leak_tokens.local.txt`, git-ignored and
optional), and no switch that would turn the mosaic off. Synthetic test paths are allowed by `Tools/leak_allow.json`. PASS =
exit 0 (no hard hit, no unclassified path). Report `Spike/out/leak/leak_report.txt`; `--tree <dir>` checks an exported tree,
`--manifest-coverage` only the classification.

## The public contract (`ApiSurfaceTest`)

`ApiSurfaceTest` (headless, part of `-Quick`) compares the public contract with its committed listing `Tools/api/*.surface.*`:
the public types and members of `HS2Next.Api` and `HS2Next.Api.Unity`, the bridge protocol, every command not flagged
experimental (help texts left out) and the plugin manifest schema. A removed or changed entry is a MAJOR change and fails; an
added entry fails unless the Api's minor version is above the listing's; changes to experimental entries are reported only.
It needs no game install. `-write` rewrites the listing, for a release whose version changes. Report
`Spike/out/api/api_surface_report.txt`.

## The API documentation (`ApiDocs`)

`ApiDocs` (headless, part of `-Quick`, no Unity) runs `python -I Tools/offline_compile.py --doc Spike/out/api/doc --asm-only -q`:
it compiles `HS2Next.Api` and `HS2Next.Api.Unity` with their XML documentation and fails when a public member has no doc comment
(CS1591) or a parameter has none (CS1573), listing them. PASS = exit 0. The two XML files are the ones the distribution ships
(`Tools/package_dist.ps1` generates them the same way).

## The offline compile check (`Tools/offline_compile.py`)

`python -I Tools/offline_compile.py` compiles `Assembly-CSharp`, `Assembly-CSharp-Editor` and the project's own assemblies with
Unity's compiler without starting Unity (10-40 s), from the response files of the last Unity compile (open the project once
first). `--head` compiles the committed sources of HEAD, `--overlay <file>` replaces or adds files from a scratch folder
(`<scratch file>|<project path>` per line), `--tree <dir>` compiles an exported tree. Exit 0 = no compile errors. The runner
and `Tools/unity_batch.ps1` run it before Unity and print a warning on errors.

## Player rows

- `PlayerBuild.app` builds the app player: `& Tools\unity_batch.ps1 -Method PlayerBuild.BuildApp -LogName appbuild` →
  `Builds/App/HS2Next.exe` (report `Builds/App.build_report.txt`, with the shader program counts). The row FAILs when more
  than 18,537 shader programs remain after URP stripping, and it scans every file of the build with
  `python -I Tools/dist/binary_scan.py --tree Builds/App --all-files`: no path, project folder or private string in an assembly
  built from this project or in a data file, and no engine or runtime file above its recorded count. `PlayerBuild.dist` stages
  the release folder from it (`Tools/package_dist.ps1`, the same scan and the leak check included); `-Zip` makes the release
  zip.
- The player rows start `Builds/App/HS2Next.exe` with their own UserData and output folders and absolute `-settings` /
  `-cacheDir`, drive it through the bridge on their own port (17391-17399) and stop only the process they started.
  `-bridgeAccept <dir>` runs the in-app acceptance against the player's own bridge.
- Rows that run the plain exe of the release folder (`PlayerBuild.noargs`, `FirstRun.player`) copy the folder first, set
  `HS2NEXT_DATA_ROOT` to a scratch folder (so they never write into your per-user folder) and need the default port 17322 free.
- `PluginKit.dist` checks the plugin kit as a user gets it: `python -I Tools/pluginkit_check.py` packages the tested app build
  into a zip of its own (`Spike/out/player/pluginkit/dist`), extracts it outside the repository, builds the kit's three samples
  with one `dotnet build` in the extracted `PluginKit` folder (no argument, no package source; .NET SDK 8 or later), copies them
  into the extracted `Plugins` folder and starts the extracted exe on port 17388 with its own data root: the three samples load,
  `hello.greet` answers, Shapes' five rows are listed, `app.quit` exits 0. Report `Spike/out/player/pluginkit/pluginkit_report.txt`.
- `TimelineCheck.player` checks the Timeline and the frame recording in the app player: `python -I Tools/timeline_player_check.py
  --exe Builds/App/HS2Next.exe --project <project> --out Spike/out/player/timeline --port 17387` starts the player with the UI
  off, builds the test compositions of `Tests/Timeline/compositions` on the test targets and measures the Timeline's time per
  frame with 9 FK bone tracks (median at most 0.479 ms), records frame sequences (the PNG files are checked by their header
  bytes, then removed; `record.json` stays) and checks that a scene with a Timeline saves and loads the same. Report
  `Spike/out/player/timeline/timeline_player_report.txt`.
- `AdvancedPoseCheck.player` checks advanced pose in the app player: `python -I Tools/advancedpose_player_check.py --exe
  Builds/App/HS2Next.exe --project <project> --out Spike/out/player/advancedpose --port 17389` starts the player with the UI off on
  the test targets, measures the time per frame of 1, 8 and 64 corrected bones and of 16 blend-shape weights (over the bars of
  0.5 ms and 0.1 ms the row says WARN), compares corrected bones with a twin of the same card over real frames, and checks that
  a scene with these values saves and loads the same. It also measures a card's bone modifiers on the card with the most of them
  in a local list (`--modifier-card`, or `Cache/compare_mods/cards.json`; over 0.2 ms the row says WARN, and without either the
  check is left out with a WARN). Report `Spike/out/player/advancedpose/advancedpose_player_report.txt`.
- `MaterialEditCheck.player` checks material edits in the app player: `python -I Tools/material_edit_player_check.py --exe
  Builds/App/HS2Next.exe --project <project> --out Spike/out/player/materialedit --port 17403` starts the player with the UI off on
  the test targets. It compares the shaders a material edit can pick, their keywords and property lists with the Editor's list
  (`Spike/out/maker/material_shaders_editor.json`, written by `MaterialEditTest.full`: run that row first, or those checks are a
  WARN), checks that a keyword changes pixels (in memory), edits, swaps, saves and loads every kind of target with a map, and measures a
  drag step (bars 2 ms median, 4 ms p95), a commit (10 ms), a colour track over 16 edits (0.05 ms a frame), a 4,096 px import and a hair
  bone's step (16 ms); over a bar the row says WARN. It imports its scaffold from `Tools/advancedpose_player_check.py`. Report
  `Spike/out/player/materialedit/material_edit_player_report.txt`.
- `ConstraintCheck.player` checks constraints in the app player: `python -I Tools/constraint_player_check.py --exe
  Builds/App/HS2Next.exe --project <project> --out Spike/out/player/constraints --port 17828` starts the player with the UI off on the
  test targets. It checks that an empty list leaves no trace, a chain across two characters shows no lag and an entry of each target
  kind survives a save and a load, and measures the evaluation of 8 constraints (bars 0.10 ms median, 0.25 ms p95) and of 64 (0.50 ms,
  1.0 ms), the pass beside the characters' steps (0.05 ms) and the three driven-bone stages with 16 bones (0.1 ms); over a bar the row
  says WARN. Report `Spike/out/player/constraints/constraint_player_report.txt`.
- `WetCheck.player` checks stains in the app player: `python -I Tools/wet_player_check.py --exe Builds/App/HS2Next.exe --project
  <project> --out Spike/out/player/wet --port 17849` starts the player three times on the test targets: in batch mode with no plugin
  (port 17849), windowed at 1920 x 1080 with the test plugin `Tests/WetProbe` (17858), and with the UI and the probe (17848). It checks
  a stain's trip through a save and a load, a garment whose mesh cannot be read, that the map query answers from the device, the new
  shaders in the player's log, a recording, the Screenshot dialog and the largest capture with a stain, and measures the times of the
  spec's WW table; over a bar the row says WARN. Frames a recording and a capture write are read as numbers and deleted by the script.
  Report `Spike/out/player/wet/wet_player_report.txt`.
- `RagdollCheck.player` checks ragdolls in the app player: `python -I Tools/ragdoll_player_check.py --exe Builds/App/HS2Next.exe --project
  <project> --out Spike/out/player/ragdoll --port 17869` starts the player several times on the test targets: in batch mode with no plugin
  (port 17869), in batch mode with the test plugins `Tests/RagdollProbe` and `Tests/WetProbe` (17868), and windowed at 1920 x 1080 with them
  (17878). It runs every command over HTTP on a real map, takes a body at rest and a body in a fall through a save and a load, repeats a
  run across two processes, drops a body on 50 maps, stops one on items, compares two render paths with a member in view and in a puddle's
  mirror, and measures the times of the spec's RW table; over a bar the row says WARN. Renders stay in the player's memory. Report
  `Spike/out/player/ragdoll/ragdoll_player_report.txt`.
- `BakeCheck.player` checks Chara to Item and the Cutter in the app player: `python -I Tools/bake_player_check.py --exe
  Builds/App/HS2Next.exe --project <project> --out Spike/out/player/bake --port 17889` starts the player several times, windowed at 1920 x
  1080 with the UI off, with the test plugins `Tests/BakeProbe` and `Tests/WetProbe` (and the kit's sample Shapes where a check needs it).
  It saves a scene with a whole bake of each test target, a part bake and two pieces, opens it in a second process with the store folder
  moved away and compares every bake's render bit for bit and every blob by hash; compares a bake with its character (the BD1 bars),
  looks for every shader a bake names, bakes items whose meshes the player cannot read, checks the kit's sample Shapes with and without
  the plugin, the members of a bake in a capture, a screenshot, a recorded frame, the scene thumbnail and a puddle's mirror, and measures
  the times, sizes and memory of the spec's BW table with their stages (run it with nothing else running); over a bar the row says WARN.
  Since 6.10 it also checks that a bake, a cut and a load give the same blobs and renders as the last build (`--baseline-exe`, the copy
  of the previous acceptance player): the last build saves two test scenes and bakes and renders them in two processes, then this build
  bakes, cuts and renders the same, and compares one capture through the old and the new path in one process. The import of the
  old bakes reads `UserData/CharaToItem` of the game install in place and checks by hash that nothing there changed. Renders stay in the
  player's memory; scenes are saved with the placeholder thumbnail. Report `Spike/out/player/bake/bake_player_report.txt`.
- `ScriptCheck.player` checks scene scripts in the app player: `python -I Tools/script_player_check.py --exe Builds/App/HS2Next.exe
  --project <project> --out Spike/out/player/script --port 17909` starts the player several times on the test targets with the test plugin
  `Tests/ScriptProbe`. A player started with `-noBridge` (no listener, so the plugin runs its job from a file and writes its result) plays a
  Timeline's timed commands and the sample script `Tests/SceneScripts/sample.hs2nscript` through the app's own bridge host and times it; a
  frame meter compares that player's frame with the last build's (`--baseline-exe`). Windowed players check that a capture, a screenshot and a
  recorded frame of a moving character show the pose of their own frame and that the mosaic covers a moving member in each of them; record
  the sample at 1280 x 720 and 30 fps (the frames are counted, hashed and deleted), play it again without a reload and after a save and a load
  and compare bone positions, the camera, the slots, the stains and the ragdolls at seven moments; and measure the times of the spec's JW table
  (over a bar the row says WARN). `--scripts` and `--expect` record more scripts with their expected failures. Report
  `Spike/out/player/script/script_player_report.txt`.
- `ClothCheck.player` checks cloth in the app player: `python -I Tools/cloth_player_check.py --exe Builds/App/HS2Next.exe --project <project>
  --out Spike/out/player/cloth --port 17979` settles the top of the female test target (physics and look off) the same way in three player processes and in a
  headless Editor (started through `Tools/unity_batch.ps1` on port 17978) and compares the saved drapes by SHA-256, after checking that both
  sides posed the same bones; with `--probe-exe16` and `--probe-exe64` (players built with Burst's CPU targets SSE4 and AVX2) it compares
  those too. It checks that the player runs the cloth jobs as compiled Burst code (and, started with `--burst-disable-compilation`, as
  managed code), and with the test plugin `Tests/ClothProbe` measures the times and memory of the spec's EW table: a scene without cloth,
  the frame against the last build (`--baseline-exe`), body field bakes, settle steps with and without self-collision and layers, a live
  garment's frame, the vertex write, a whole settle and the jump rule's cost (over a bar the row says WARN); with the cloth services' test plugin
  `Tests/Plugins/ClothProbe` beside it, a plugin's collider moves a settled garment and gives it back when removed. The free memory and the CPU
  load are printed at the start of every timing session. Report `Spike/out/player/cloth/cloth_player_report.txt`.
- `DrapeCheck.player` checks the drape tools in the app player: `python -I Tools/drape_player_check.py --exe Builds/App/HS2Next.exe --project
  <project> --out Spike/out/player/drape --port 17999` drags the top of the female test target (the same `cloth.drag` with bone points, physics
  and look off) in three player processes, twice in each, and in a headless Editor (started through `Tools/unity_batch.ps1` on port 17996), and
  compares the saved drapes by SHA-256 after checking that both sides posed the same bones. With the test plugin `Tests/DrapeProbe` it measures
  the times and memory of the spec's DW table: a scene without cloth and its frame against the last build (`--baseline-exe`), the relax after a
  drag, a re-settle after a pose change, the coverage of the body, the weight re-paint, the inner flaps, a still drape with coverage in a running
  scene, a session's memory, a field bake cancelled; and, with the UI on and the drape tool driven through `ui.input`, a drag frame, push and
  freeze stroke frames and the hover's picks (over a bar the row says WARN). The free memory and the CPU load are printed at the start of
  every timing session. Report `Spike/out/player/drape/drape_player_report.txt`.
- `UndressCheck.player` checks undressing, tearing and grabbing in the app player: `python -I Tools/undress_player_check.py --exe Builds/App/HS2Next.exe
  --project <project> --out Spike/out/player/undress --port 17969` slides and tears the female test target's garments in three player processes and
  in a headless Editor (started through `Tools/unity_batch.ps1` on port 17966) and compares the saved drapes with their tear logs by SHA-256. With
  the test plugin `Tests/UndressProbe` it measures the spec's OW table (a frame without cloth against the last build, a still drape with a grab,
  a slide frame through the UI, the take-off and its fall, a tear frame, the follow after an IK drag, a torn scene's load, the memory of a torn
  garment and its log, a long slide, «Take off» through the panel; over a bar the row says WARN), the mosaic rule over the five walks in the
  player's real frames, a garment taken off onto a map, and a torn scene opened, dragged and saved by the last build and read back.
  `--rehearsal` (the row `UndressRehearsal.player`) runs the owner's trial steps 1-5 once through the UI on the trial outfit instead. The free
  memory and the CPU load are printed at the start of every timing session. Report `Spike/out/player/undress/undress_player_report.txt`.
- `TearLookCheck.player` checks the look of torn clothes in the app player: `python -I Tools/tearlook_player_check.py --exe Builds/App/HS2Next.exe
  --project <project> --out Spike/out/player/tearlook --port 17950` makes the same damage set, cut and running tear in three player processes and in
  a headless Editor (started through `Tools/unity_batch.ps1` on port 17959) and compares the tear logs, the drapes and the look stream (channel 6)
  by SHA-256. With the test plugin `Tests/TearLookProbe` it measures the spec's QW table (a frame and the GPU time without any look against the last
  build, the GPU time of the mark and of 64 small holes out of view, the warm-up and the first mark, the look's derivation against the rebuild, a
  shot's rays, the reveal, «Quick tear» at 85 % through the panel, the look's memory, a burst of shots on a running ragdoll; over a bar the row says
  WARN), the mosaic rule over the five walks in the player's real frames, and a torn scene with its look opened, dragged and saved by the last
  build and read back. `--rehearsal` (the row `TearLookRehearsal.player`) runs the owner's trial steps 1-6 once through the UI on the trial outfit
  instead. The free memory and the CPU load are printed at the start of every timing session. Report
  `Spike/out/player/tearlook/tearlook_player_report.txt`.
- `ChainCheck.player` checks hair, skirt and accessory chains under hair physics in the app player: `python -I Tools/chain_player_check.py --exe
  Builds/App/HS2Next.exe --project <project> --out Spike/out/player/chain --port 18022` steps the chain-rich scene in three player processes and in a
  headless Editor (started through `Tools/unity_batch.ps1` on port 18005) and compares the particles and the bones by their bits. With the test plugin
  `Tests/ChainProbe` it measures the spec's IT table (a frame without chains against the last build, stage 810 a frame on BR-Chan, HERO107 and the
  chain-rich variant with its split by part, the garments' skinning, the field's bake, query and memory, two characters; over a bar the row says WARN),
  the mosaic rule over the five walks in the player's real frames, and 7.4 and 7.1-style files read back by this player and the last build.
  `--rehearsal` (the row `ChainRehearsal.player`) runs the owner's trial steps 1-8 once through the UI instead; `--only O,B --rounds 7 --pairs 7` (the
  opt-in row `ChainCheck.timing`) the time rows alone for a quiet machine. The free memory and the CPU load are printed at every timing session.
  `-AppDir <folder>` on the runner points the player rows at another player folder. Report `Spike/out/player/chain/chain_player_report.txt`.
- `PlayerBuild.appdev` builds the app player as a development build (`PlayerBuild.BuildAppDevelopment`) into `-AppDevDir` (default `Builds\AppDev`;
  never `Builds\App`, `Builds\AppPrev` or `Builds\Dist`). A release player has no allocation counter: the profiler's `GC.Alloc` recorder counts only in a
  development player. Whole `-Full` only.
- `AllocCheck.devplayer` runs `python -I Tools/alloc_player_check.py --exe <AppDevDir>/HS2Next.exe --project <project> --out Spike/out/player/alloc` on that
  development player: RW7c (`ragdoll_player_check.py --only RW7c`: a live control of the test plugins' counter `Tests/ProbeKit`, `RagdollPart.Tick` with
  every body woken 0 allocations over 1,000 frames, real frames with a body at most the median without one, a control of 10 arrays a frame seen in both)
  and IT1c (`chain_player_check.py --only IT1c`: the cloth part's `Apply` + `LateApply` 0 allocations over 100,000 calls with a live control), windowed,
  ports 18031 and 18032. A control that does not show never passes. In `RagdollCheck.player` and `ChainCheck.player` (the release player) RW7 and IT1a's
  heap bytes are INFO. Report `Spike/out/player/alloc/alloc_player_report.txt`.
- The last build: `-LastBuild <folder>` (default `Builds/AppPrev`) names a copy of the previous acceptance player, made with `robocopy /XJ`
  before a phase's first build and deleted at its end. `BakeCheck.player`, `ScriptCheck.player`, `ClothCheck.player`, `DrapeCheck.player`, `UndressCheck.player`,
  `TearLookCheck.player`, `ChainCheck.player` and `ChainCheck.timing`
  pass its `HS2Next.exe` as `--baseline-exe`; without it they say "no last build" (WARN). `ClothCheck.player` also reads the probe builds
  `Builds/AppProbe72T16` and `T64` (Burst's CPU targets SSE4 and AVX2) when they exist.
- With the setting `mapAudioLink` a player makes a junction `<player folder>/abdata` into the game's `abdata`. Never delete a
  player folder recursively while it holds that junction: list reparse points first
  (`Get-ChildItem -Recurse -Force -Attributes ReparsePoint`) and remove the junction itself with `cmd /c rmdir`.

## Checks that replaced hand checks (Phase 7.4a)

- `MapRenderTest.hand` (graphics, `MapRenderHandTest.Run -syncShaders`, about 1 min): HC9 a map mirror seen through a camera whose viewport is a
  sub-rectangle of its target (as the app's view with panels open) equals the full-window view inside the mirror's footprint, with a
  mirrors-not-rendered control; HC10 the SpeedTree billboards of map 0 after a second load asked for while the first one unloads. Renders are read
  back into memory, no image is written. Report `Spike/out/maps/map_hand_report.txt`.
- `UiPanelsTest.hc1` (`-Full` only, `UiPanelsTest.RunOptionsCopy`, Editor play without graphics, about 1 min): HC1 the UserData move with «copy my
  files there» after the Options dialog closed at once. It runs on its own data root `Spike/out/ui_options_copy/root` (fixed in code, rebuilt each run;
  it refuses a folder holding a link and writes nothing unless the app's settings file and UserData lie there), so neither the project's settings file
  nor a user folder is written. Report `Spike/out/ui/ui_options_copy_report.txt`.
- The other hand checks are groups of existing rows: HC2, HC3 and FE6b in `UiEscTest.play`, HC4 and HC5 in `TimelineTest.play`, HC6 in
  `UiListsV12Test.play`, HC7 in `UiPanelsTest.play`, HC8 in `UiShellTest.play`.

## Plugins in test runs

The runner sets `HS2NEXT_NO_PLUGINS=1` for every process it starts, so no row loads a plugin from a `Plugins` folder by
accident. The plugin rows load their own folders (`Spike/out/plugins/...`) or, for `PluginCheck.player`, stage the sample next
to the player and remove exactly what they staged. `& Tools\plugins.ps1 -Build all -Stage <editor | player | dir>` builds and
stages the samples (the Sequencer and the kit's Hello, HelloUi and Shapes) and the test plugins. The plugins written for Api 1.0 are
also built against the Api 1.0.0 reference assemblies in `Tests/Plugins/fixtures/api10` (`-ApiDir`), so every run checks that a
1.0 plugin still loads on the current host; `PluginCheck.player` builds the Sequencer that way (`--api-dir`) and turns it off
and on again with `plugin.disable` / `plugin.enable` while the player runs.

## The app for external clients (`BridgeServe`)

`& Tools\unity_batch.ps1 -Method BridgeServe.Run -NoQuit -MethodArgs @('-serveMinutes','90')` enters play mode with the app
and serves the bridge on the settings port until `{"cmd":"app.quit"}` or the time limit. Clients: `Tools/hs2n_bridge.py`,
or `curl -s -X POST http://127.0.0.1:17322/ -d '{"cmd":"ping"}'` (always 127.0.0.1, never localhost).

## Adding a test

- Write the test as an Editor class with a static `Run()` (headless where it can be), a report under `Spike/out/<area>/` with
  a summary line, and an exit code (0 pass, 1 fail). Engine-free logic goes into a plain-Mono suite as well.
- Add a row to `Tools/run_tests.ps1` in its group's place: `Row '<Id>' <group> '<areas>' '<Class>.Run' @() '<report>'` (or a
  `-Run { ... }` block for rows with logic of their own), and, for the new test file, an entry in `Tools/test_areas.json` so
  that `-Changed` selects the row.
- Declare the inputs the row reads that are not in the repository, so that it reports WARN instead of FAIL where they are
  absent.
- Tests judge numbers: renders are compared as pixel statistics against references.
- Diagnostic switches of the tests, set by hand in the environment: `HS2N_UI_MISSING_KEYS=<file>` (mono `-Suite ui`: SchemaTests writes the label
  keys missing from strings.tsv to that file), `HS2N_MAKER_MODCACHE=<file>` (the Maker list fixtures read this zipmod cache instead of the one under
  the cache folder), `HS2N_APPEARANCE_FUZZ_SEED=<n>` (the Maker model fuzz runs seed n alone).
- Short coverage moments (Phase 7.2): every run of `ClothTest.render`, `MosaicTest.render` and `DrapeTest.render` prints, per walk of its
  report, "short coverage moments: n of m" on its summary line and in the summary's section: a moment whose wide mosaic coverage leaves part of
  the footprint uncovered or reads under 0.6 of the walk's median coverage. Known view moments are listed by name in `run_tests.ps1`
  (`$KnownViewMoments`); any other short moment, or a listed one with another coverage, is a note for the lead. The line changes no verdict.

## The everyday rows (`-Quick`)

`-List -Full` prints the full set and counts it. In `-Quick`, five long cloth rows run a fixed part of their groups (`-only <list>`;
`-List` marks them `[-only: n groups]`): `UndressTest`, `TearLookTest`, `ChainTest`, `ClothTest` and `DrapeTest` (the lists
`$UndressQuickGroups`, `$TearLookQuickGroups`, `$ChainQuickGroups`, `$ClothQuickGroups`, `$DrapeQuickGroups` in `run_tests.ps1`: one group
or more per subject, both ways of making cloth, every identity and save / load group). `-Full`, `-Full -Changed` and `-Only` without
`-Quick` run them whole. After such a row the runner checks that every listed group has a `== <id>` header in its report (the count on
the row's line; a missing one is a note).

Time: the `-Quick` of 2026-11-17 (90 rows) took 43.6 min: 6.6 min of the loose-PNG census on a cold file cache, 25.5 min of the
HeadlessBatch (the cloth rows 12.9 min of it) and 10.9 min of the rows that run alone after it (11 Maker rows and 7 play rows, each in
a Unity of its own). Since then the census keeps its result in `Cache/survey/loose_png` and answers from it while its inputs are the
same (a second run: 0.04 s against 392 s cold), and the cloth rows' `-Quick` parts leave out about 3.2 min of groups (by the medians of
the runs of 2026-11-14 to 18): about 34-35 min expected (2026-11-17's run replayed: 34.1; the warm run of the same morning with
`ChainTest` added: 35.5), not measured yet.

The `-Quick` rows:

| Row | Group | Areas |
| --- | --- | --- |
| LeakCheck | headless | publication, plugins |
| ApiDocs | headless | api, plugins, publication, bake, cloth |
| TestTargets | headless | infra |
| TestKitTest | headless | infra |
| ContentIdTest | headless | content |
| SaveFormatTest | headless | save, materials, constraints, wet, ragdoll, bake, script, cloth |
| ImportTest | headless | import, save |
| SceneModelTest | headless | scene, save, materials, constraints, wet, ragdoll, bake, script, cloth |
| PoseFileTest | headless | pose |
| ZipmodListTest | headless | content |
| CardExtTest | headless | content, import |
| CardResolveTest | headless | content, chara-build |
| JointCorrectionTest | headless | motion |
| LookTest | headless | motion |
| ExpressionTest | headless | motion |
| DynamicBoneTest | headless | motion, cloth |
| AnimationTest | headless | motion |
| SceneRuntimeTest | headless | scene, items, chara-build, save |
| ItemMotionTest | headless | items, motion |
| ItemMotionTest.play | headless | items, motion |
| ItemTest | headless | items, shaders |
| MapTest | headless | maps, shaders |
| MapTest.play | headless | maps, scene, bridge |
| LightCameraTest | headless | effects, scene |
| FkWriterTest | headless | pose, motion |
| IkSolverTest | headless | motion, pose |
| PoseImportTest | headless | pose, import, scene |
| IkDriverTest | headless | motion, pose, scene |
| UiOpsTest | headless | ui, scene, bridge, cloth |
| PauseTest | headless | routes, motion, scene, bridge |
| PausedEditTest | headless | routes, motion, scene, chara-build, save, ui |
| RouteTest | headless | routes, scene, bridge |
| CharaStateTest | headless | ui, chara-build, scene |
| UiCoreTest | headless | ui |
| UiShellTest.play | headless | ui, bridge |
| UiListsV12Test.play | headless | ui |
| PoseThumbTest | headless | pose, ui |
| PoseBrowserWidthTest.play | headless | ui |
| CompareTest | headless | compare, motion, pose, chara-build |
| ShapeMapTest.female_body | headless | chara-build, compare |
| ShapeMapTest.female_face | headless | chara-build, compare |
| ShapeMapTest.male_body | headless | chara-build, compare |
| ShapeMapTest.male_face | headless | chara-build, compare |
| ShapeMapTest.oor | headless | chara-build, compare |
| BridgeTest | headless | bridge |
| BridgeTest.play | headless | bridge |
| MakerCoreTest | headless | maker, chara-build |
| MakerUnitTest | headless | maker, chara-build |
| MakerListTest | headless | maker, content |
| MakerEditTest | headless | maker, scene, chara-build |
| MakerFaceTest | headless | maker, chara-build |
| MakerBodyTest | headless | maker, chara-build |
| MakerHairTest | headless | maker, chara-build |
| AssetRedirectTest | headless | content, chara-build, maker |
| MakerClothesTest | headless | maker, chara-build |
| MakerAccessoriesTest | headless | maker, chara-build |
| MakerFileTest | headless | maker, save, scene |
| MakerSchemaTest | headless | maker, bridge, ui |
| HAnimeTest | headless | motion, ui, scene, pose |
| MosaicTest | headless | maker, chara-build, shaders, advancedPose, materials, constraints |
| AccessoryItemsTest | headless | items, content, ui |
| LooseTextureTest | headless | content, maker |
| BridgeCoreTest | headless | bridge, scene, items, maps, chara-build, motion, pose, effects, ui, plugins, timeline, advancedPose, materials, constraints, wet, tools, ragdoll, bake, script, cloth |
| ApiSurfaceTest | headless | api, bridge, plugins, tools, ragdoll, bake, script, cloth |
| TimelineTest | headless | timeline, scene, save, bridge, motion, cloth |
| AdvancedPoseTest | headless | advancedPose, motion, scene, save, bridge |
| ModifierOrderTest | headless | motion, advancedPose, maker |
| MaterialEditTest | headless | materials, chara-build, items, scene, save |
| ConstraintTest | headless | constraints, motion, scene, save, bridge, ragdoll |
| WetTest | headless | wet, scene, save, bridge, ragdoll |
| RagdollTest | headless | ragdoll, motion, scene, save, bridge, cloth |
| BakeTest | headless | bake, save, scene, items, content, plugins, bridge |
| ScriptTest | headless | script, save, scene, timeline, bridge |
| ClothKernelTest | headless | cloth, motion |
| ClothTest | headless | cloth, motion, scene, save, bridge |
| DrapeKernelTest | headless | cloth |
| DrapeTest | headless | cloth, scene, save, bridge |
| UndressKernelTest | headless | cloth |
| UndressTest | headless | cloth, scene, save, bridge |
| TearLookKernelTest | headless | cloth |
| TearLookTest | headless | cloth, scene, save, bridge |
| ChainKernelTest | headless | cloth, motion |
| ChainTest | headless | cloth, motion, scene, save |
| Mono.scene | mono | scene, save, maker, timeline, advancedPose, materials, constraints, wet, ragdoll, bake, script, cloth |
| Mono.ui | mono | ui, setup, advancedPose, materials, constraints, wet, ragdoll, bake, script, cloth |
| Mono.maker | mono | maker, content |
| Mono.save | mono | save, timeline, advancedPose, materials, constraints, wet, ragdoll, bake, script, cloth |
| Mono.pose | mono | pose |
| Mono.bridge | mono | bridge, setup |
| Mono.content | mono | content, setup |
| Mono.plugins | mono | plugins, constraints, tools, ragdoll, cloth |
