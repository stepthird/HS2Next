<#
.SYNOPSIS
  Unattended test suite of HS2Next: runs the batch tests through Tools\unity_batch.ps1, one
  Unity session after the other, and writes Spike\out\tests\<yyyyMMdd-HHmm>\summary.md with a copy of every report.

.DESCRIPTION
  Every test is one row of the row table below ("Row <id> <group> <areas> ..."), run in table order. Groups:
    headless   [TestTargets] [ContentIdTest] [SaveFormatTest] [ImportTest] [SceneModelTest] [PoseFileTest] [PoseFileTest.corpus]
               [ZipmodListTest] [StudioListTest] [CardExtTest] [CardResolveTest] (-limit 30)
               [CardImportTest] (-limit 60 -step 30) [JointCorrectionTest] [LookTest] [ExpressionTest] [DynamicBoneTest]
               [AnimationTest] [SceneRuntimeTest] [ItemMotionTest] [ItemMotionTest.play] [ItemTest] [CharaDocBuildTest]
               [FkWriterTest] [IkSolverTest] [PoseImportTest] [IkDriverTest] [CompareTest] (document builds) [ShapeMapTest.female_body] [ShapeMapTest.female_face]
               [ShapeMapTest.male_body] [ShapeMapTest.male_face] [ShapeMapTest.oor]
               [BridgeTest] (the bridge's groups + the Unity layer) [BridgeTest.play] (T2: 10 play sessions with the bridge on,
               5 with and 5 without domain reload; unity_batch -NoQuit, no graphics)
               [BridgeCoreTest] (the Core commands in edit mode, C1-C25)
               (ItemMotionTest: Phase 3.1 item motion N1-N8; .play: N9 frame order in play mode, unity_batch -NoQuit, no graphics)
               [MapTest] (Phase 3.2 maps P1-P8, edit mode) [MapTest.play] (maps in play mode, unity_batch -NoQuit, no graphics)
               [LightCameraTest] (Phase 3.3 lights, cameras, sound frame LC1-LC8, edit mode)
               [MakerCoreTest] (Phase 4.0 S1: character snapshots vs the baselines of Cache/maker/baseline, targets + 20)
               [MakerEditTest] [MakerEditTest.fuzz] (Phase 4.0 S2 morph through the scene, targets + 20; realization fuzz 40 x 40)
               [ThumbGuardTest] (v0.3 trial 2: the thumbnail header check against the suite's census; graphics: [ThumbGuardTest.play]
               [ThumbGuardTest.clash] [ThumbScroll.play]; player: [ThumbScroll.player] - every Maker thumbnail list scrolled)
               [HAnimeTest] [MosaicTest] (Phase 5.M: the H animation rows, the mosaic set; full: [PolicyTest] (the release
               policy) [HAnimeTest.corpus]; graphics: [MosaicTest.render] [MosaicTest.timing] in memory only)
               (Phase 5.1 plugins: [BridgeCoreTest] group C37 loads the staged test plugin set Spike\out\plugins\core,
               re-staged by the check with -c37Stage; full: [CommandsDoc] (BridgeHelpDump.Run, then
               gen_commands_md.py --check against Reference/COMMANDS.md); graphics: [PluginLoaderTest.play] (play mode,
               -pluginsDir Spike\out\plugins\play re-staged with -stage); player: [PluginCheck.player]
               (python -I Tools\plugin_player_check.py: the sample from Builds\App\Plugins\, PA1-PA9); mono: [Mono.plugins])
    graphics  [CharaRenderTest] (-targets -urp -diff) [RenderPipelineTest] [LookTest.render] [ExpressionTest.render] [AnimationTest.render]
               [SaveFormatTest.render] [SceneRuntimeTest.render] [ItemTest.render] [CharaDocBuildTest.render]
               [SceneRuntimeTest.play] (play mode: unity_batch -NoQuit)
               [ModShaderTest] (Phase 3.7 mod shaders M1-M7, edit mode; M5's fit regressions need a device)
               [BridgeAcceptance.play] (BridgeTest.RunPlay: the app in play mode over HTTP, A1-A14, S1-S6, H1-H5, E1-E3,
               T5 parity shots, I1, M1, LT1, FX1, IK1 (Phase 3.4 IK pose save / load); -NoQuit)
               [EffectsTest] (Phase 3.3 screen effects EF0-EF6, edit mode; EF2's strips need a device) [EffectsTest.render]
               (R1-R10 through URP, play mode, -NoQuit) [EffectsTest.play] (P1-P3: map hooks, save / load, -NoQuit)
               [DofTest.render] (Phase 3.3 item-focus DOF D0-D5) [SceneTexturesTest.render] (depth / opaque textures and the
               shaders reading them T1-T8) [SceneTexturesTest.play] (V1, particle play / pause, KriptoFX distortion, water maps; -NoQuit)
               [SkyAmbientTest] (Phase 3.3 sky / ambient / AA / falloff SA0-SA7, edit mode) [SkyAmbientTest.render] (R1 sky
               patterns, R2 ambient on a fitted sphere, R3 the falloff fit vs Built-in) [SkyAmbientTest.play] (P1 ambient through
               map loads, P2 TAA motion vectors; -NoQuit) [MeReportTest.play] (Phase 5.R NG1-NG4, the MaterialEditor shader report; -NoQuit)
               [CaptureTest.render] (Phase 3.6 screenshots S1-S9: sizes, the pixel cap, the 3.5 path, the box filter, R-M2,
               helpers / background / frame in captures, file names, the asynchronous encode; -NoQuit) [BackgroundTest.render]
               (Phase 3.6 background / frame B1-B10: the stretched mapping, occlusion, sky, DOF, frame alpha, missing files,
               FileRefs.FromPicked, the 3.5 pickers, save / load / import / undo; -NoQuit) [PauseTest.play] (Phase 3.6 global
               pause P1-P5 in Editor play with the UI: toolbar pause / step, R-M3 paused captures byte-identical, particles,
               R-M6 camera / gizmo / UI while paused, R-M4; -NoQuit) [RouteTest.play] (Phase 3.6 routes P1-P6 in Editor play
               with the UI: actions, inspector, tree rows, point gizmo drag, playback, pause, line in the view and not in captures;
               -NoQuit) [BridgeAcceptance.play.routes] (RT1 alone: routes, pause / step, screenshot, background, save / load)
    player     (default and -Full, not -Quick) [PlayerBuild.app] (the app player
               Builds\App through unity_batch), [PlayerSmoke] (the smoke player Builds\Smoke built through unity_batch, then
               run with -smoke), [BridgeAcceptance.player] (the app player with -bridgeAccept: A1-A14, S1-S6, E1-E3, T5 shots
               compared with BridgeAcceptance.play's, I1, M1, LT1, FX1, IK1), [BridgeChecks.player] (python -I Tools\player_checks.py against the app
               player), [EffectsPlayerCheck.player] (python -I Tools\effects_player_check.py:
               the screen effects in the app player), [CapturePlayerCheck.player] (python -I Tools\capture_player_check.py:
               F11 / Shift+F11 through ui.input with the UI, R-M1 GPU memory of 4K / 16.6 Mpix / 8K screenshots). Players are started directly (no Unity mutex), one after the
               other, after 8 GB of free RAM; a run that passes its time limit is stopped by its PID (process tree).
    full       (-Full only) [AllCards] (Phase 5.2: one headless walk over every card and coordinate with one shared build
               per card - import, document parity P1, S1, the import statistics, S2, the loose-PNG references, the
               coordinates; it replaced ImportTest.full, CharaDocBuildTest.all, MakerCoreTest.all, MakerEditTest.all,
               CoordApply.all, CardImport.* and LooseTextureTest.cards, which stay as opt-in rows for targeted runs),
               [MakerCoreTest.baseline] (Phase 4.0: S1 baselines kept / written), [MapTest.corpus] (results .0-.6: every map
               row in chunks of 100, play mode, -nographics), [ItemTest.corpus] (results .0-.5: M9 in six chunks of 5,000
               rows: every Studio item row built, set, stepped, deleted; -nographics; .total: the chunks' fallback rows
               against the known missing prefabs of the list), the texture check rows
               [TextureCheckTest.*] and [BundleOwnershipTest] (Phase 5.2), [AllCards.render] (results .female / .male:
               CardImportTest -render over every card with the skip list of Tools\targets.json; not with -Quick);
               whole-suite only (a -Full without -Area / -Changed, or -Only naming the row): [MakerEditTest.fuzzfull]
    Phase 5.2: the edit-mode rows of the headless group run as one HeadlessBatch process (two or
  more selected; -NoBatch runs them one process each), except LeakCheck, ThumbGuardTest, the play rows and the 11 Maker build
  rows; every summary has a graphics line (the API, device losses in the suite's Unity logs, driver resets); -Gfx d3d11|d3d12
  re-runs graphics rows with that API; -GpuLock <file> (with -InputLock <file>) takes a lock file around every graphics Unity
  job and player run. The thumbnail guard step and the TextureRepair row are gone (the catalog's texture check patches every
  bundle at its open); the opt-in rows ModSweepTest (the mod-wide sweep), MakerSession.player and PerfCheck.player run only
  when -Only names them; ModSweep.player and AllCards.player (player group) run in the whole-suite -Full.
    Phase 5.3: graphics [SetupTest.play] (the setup stage, the guide's skip / -setup, the settings
  page's writes and the unknown keys in Editor play with the UI, port 17398); player [PlayerBuild.dist] (Tools\package_dist.ps1
  without -Zip after PlayerBuild.app: the distribution assembled from the tested build, DP2-DP4), [PlayerBuild.noargs] (a plain
  copy of Builds\Dist\HS2Next started with no argument on an override data root, then portable: Tools\noargs_check.py),
  [FirstRun.player] (the first-run guide walked over ui.* on an empty root: Tools\firstrun_check.py --cache warm); opt-in
  [FirstRun.cold] (the same with the default empty cache: the cold index) and [Startup.player] (Tools\startup_check.py: warm,
  cold and UI start-up times, port 17611). The three bare-exe rows run windowed on the product port 17322: they wait (at most 10
  min) until nothing listens there (else WARN, not run), take the GPU lock and create the input lock (-GpuLock / -InputLock),
  apply the game gate of Tools\session_gate.json and never start without the locks' files when -GpuLock is given. The runner
  clears HS2NEXT_DATA_ROOT (the bare-exe scripts set it for each player they start). The end-stall guard: a Unity row whose
  report is complete (written in this run, a summary line, not the play rows' provisional "did not finish" line) and whose
  process has neither exited nor written its report or its log for 3 minutes is stopped by PID (tree); the row keeps the
  report's verdict and its line says "WARN end stall <m> min (stopped)".
    mono(-Quick; any mode with -Only Mono.*; never with -NoMono) [Mono.scene] [Mono.ui] [Mono.maker] [Mono.save]
               [Mono.pose] [Mono.bridge] [Mono.content] [Mono.plugins]: Tools\mono_tests.ps1 -Suite <suite> under plain Mono
               (no Unity; Phase 5.3: Mono.bridge also runs python -I Tools\hs2n_bridge.py --self-test (TK5), Mono.content
               python -I Tools\player_launch_audit.py and its --self-test (UP9); a failing self-test fails the row), started as two
               background jobs (scene alone; the other five one after the other) when the suite starts and folded into the
               summary as rows when the Unity rows are done (TOTAL passed / failed; FAIL on a build failure or any failed
               check). While Mono.scene runs, the Unity row SceneModelTest leaves the appearance fuzz out
               (HS2N_APPEARANCE_FUZZ=off; Phase 5.2, LQ16) and Mono.scene runs it at the default 2,000 x 200.
    After 1.1.0: headless [PausedEditTest] (paused builds and reshapes settle at once, the placement carry, the per-character
  nipple switch; a HeadlessBatch member), [UiListsV12Test.play] (favourites, recently added, the right-click menu and its
  delete on a sandbox, the Costume tab's kept view state; -NoQuit, port 17651), [PoseThumbTest] (the stick-figure pose
  thumbnails; -NoQuit; full: [PoseThumbTest.all], every pose file), [PoseBrowserWidthTest.play] (the pose browser in narrow
  sidebars; -NoQuit, port 17652); graphics [StreakProbe.check] (the chara light's self-shadow streaks, Built-in vs URP).
    Phase 6.1: headless [ApiDocs] (no Unity, in -Quick: python -I Tools\offline_compile.py --doc
  Spike\out\api\doc --asm-only -q, every public Api member documented, KX1); [BridgeCoreTest] group C40 (request helpers,
  plugin undo entries, runtime disable / enable, skin layers and body-part replacement; C37 builds the 5.1 plugin set against
  the Api 1.0.0 fixtures Tests\Plugins\fixtures\api10, the 1.x compatibility check); player [PluginKit.dist] (python -I
  Tools\pluginkit_check.py: the zip packaged into its own folder, extracted outside the repository, the kit built with one
  dotnet build and its samples loaded by the extracted exe, port 17388); [PluginCheck.player] builds the Sequencer against the
  1.0.0 fixtures (--api-dir) and also loads the kit's samples (PK1, PK2) and disables / enables the Sequencer (KD9).
    Phase 6.2: headless [TimelineTest] (in -Quick, a HeadlessBatch member: the runtime override layer
  TO3-TO8, the timeline.* commands TM2-TM4 and the acceptance TA1 / TA6 / TA7 in edit mode); [BridgeCoreTest] group C41 (a
  plugin's runtime overrides with the probe Tests\Plugins\OverrideProbe, TX3 / TX4); graphics [TimelineTest.play] (the Timeline
  panel TU1-TU11 and the frame recording TW1-TW5 in Editor play with the UI, port 17398); player [TimelineCheck.player]
  (python -I Tools\timeline_player_check.py: TP1 the Timeline's time per frame with 9 FK bone tracks, TP2, TW6-TW8, TA1 / TA6
  of walk in the app player, port 17387).
    Phase 6.3: headless [AdvancedPoseTest] (in -Quick, a HeadlessBatch member: bone corrections
  AB1-AB16, the order pinned AO1, jiggle values AJ1-AJ5, blend-shape overrides AL1-AL5 in edit mode); [BridgeCoreTest] group C42 (the
  12 pose.* commands, the promoted bones.dump and chara.bones, the Api listings); [MosaicTest] AM0-AM4 (the mosaic rule of advanced
  pose); graphics [AdvancedPoseTest.play] (AO2-AO4 in real frames, the Advanced pose tab AU1-AU9 in Editor play with the UI, port
  17398); player [AdvancedPoseCheck.player] (python -I Tools\advancedpose_player_check.py: AT1, AT2, AT3's blend half, AO2 and AA1
  in the app player, UI off, port 17389; a budget over its bar is WARN).
    Phase 6.3a: headless [ModifierOrderTest] (in -Quick, a HeadlessBatch member: the card bone modifiers
  as motion stages, FM1-FM12, FI12, FM15R in edit mode); opt-in [AdvancedPoseTest.recon] (the census FM14 in real frames: every
  modifier of every card shows); graphics [UiEscTest.play] (Esc during a drag on every handle and row, FE1-FE5, FI13, port 17398).
    Phase 6.4: headless [MaterialEditTest] (in -Quick, a HeadlessBatch member: the round trips ML1, MI1);
  full [MaterialEditTest.full] (-Full only: ML2-ML6, ML8-ML11, ML13-ML15, MI2, MI3, MI5, MI7, MI8, MIL, MIQ, MVE, MVS, MT1-MT8, MJ2, MJ4; it writes the Editor's list
  of candidate shaders the player row reads); graphics [MaterialEditTest.play] (the map, the Materials view and Esc in Editor play: MI4,
  MI6, MI9, MI10, MIQ, ML7, ML12, MT9, MU1-MU11, MW3, MW4, port 17410); player [MaterialEditCheck.player] (python -I
  Tools\material_edit_player_check.py: MV1-MV5, MW1, MW2, MW5-MW7, MJ3 and a round trip of every target in the app player, UI off, port
  17403; a budget over its bar is WARN); opt-in [MaterialEditTest.corpus] (MY1-MY5 on every file with items) [MaterialEditTest.values]
  (the value pass against a fresh build on every card with items) [MosaicTest.render.sweep] (MO6all: the body skin on every candidate shader;
  a shader that joins the candidates is covered by this row). C43 runs in BridgeCoreTest, MO0-MO5, MO7, MO8 in MosaicTest, MO6 in
  MosaicTest.render, MF in Mono.save, MM and MJ1 in Mono.scene, MU0 in Mono.ui.
    Phase 6.5: headless [ConstraintTest] (in -Quick, a HeadlessBatch member: the order CO1-CO3, CO15, CO16 in
  edit-mode frames, the override paths CL1-CL6, the rebuilds CB, the clean model CD, CX2, CX4, CX5, CW3, CW5, CW6); graphics
  [ConstraintTest.play] (CO0, CO4-CO14, CO17-CO19 in real frames, the panel and the section CU1-CU11, CD4, port 17829); player
  [ConstraintCheck.player] (python -I Tools\constraint_player_check.py: CW1, CW2, CW4, CW5, CW7, the chain and a round trip in the app
  player, UI off, port 17828; a time over its bar is WARN). C44 runs in BridgeCoreTest, CT in MosaicTest, CF in Mono.save, CM, CG, CB6
  in Mono.scene, CU0 in Mono.ui, CX2, CX3 in Mono.plugins.
    Phase 6.6: headless [WetTest] (in -Quick, a HeadlessBatch member: the encoder WF9, the map query with no device
  WG7, the commands with no device WR5, the rig with no device WB12, WB13, WB13a); graphics [WetTest.render] (the production URP asset: WD, WO,
  WB, WF7-WF9b, WR1r-WR3r, WE1r), [WetTest.play] (the app and the UI, port 17859: WI, WY10, WY11, WG1-WG6, WG8-WG10, WO8, WR4r); player
  [WetCheck.player] (python -I Tools\wet_player_check.py: WW1-WW13, WB10, the map query's source, a trip, a recording, the dialog and the
  largest capture with a stain, port 17849 and its windowed and UI sessions on 17858, 17848; a time over its bar is WARN). C45, C46 run in
  BridgeCoreTest, WV in MosaicTest.render, WF in Mono.save, WM, WE in Mono.scene, WY10's strings in Mono.ui, WI8 in PluginLoaderTest.play,
  WY3 in PluginCheck.player.
    Phase 6.7: headless [RagdollTest] (in -Quick, a HeadlessBatch member: a body in a preview world on BR-Chan and
  HERO107: RM2-RM5, RM8, RP, RO, RK2-RK8, RB1-RB7, RB9-RB15, RE6, RE7, RD1-RD5, RD8, RD9, RD11, RF8, RF10, RW6, RL0, RL7, RP15); graphics
  [RagdollTest.render] (RD7, RD10, RD12, the reading RD8t), [RagdollTest.play] (the app and the UI, port 17879: RI, RY11+, RL1-RL3,
  RL5-RL9, RB8, RK1, RP15d); player [RagdollCheck.player] (python -I Tools\ragdoll_player_check.py: RW1-RW12, RK1 across processes, a trip,
  RL4 on 50 maps, RV6, RV8, RD6, RD13, obstacles and the first render after a build, ports 17869, 17878, 17868; a time over its bar is
  WARN). C47, C48 run in BridgeCoreTest, RV in MosaicTest.render ([MosaicTest.render.first] opt-in: -only RVF, the first render of a
  process), RF in Mono.save, RM, RE in Mono.scene, RY10 in Mono.ui, RY8 in PluginCheck.player.
    Phase 6.8: headless [BakeTest] (in -Quick, alone outside the HeadlessBatch: the arithmetic BM2-BM7, the rebuilds
  BB2, BB3, BB6, the cuts BU1-BU10, the generated rows BR1-BR8, BR10, BV8, the commands BE1-BE4, the old bakes BH1, BH3; it builds the test
  plugin Tests\Plugins\RowProbe and the kit's sample Shapes with pwsh and dotnet); graphics [BakeTest.render.*] (.look, .data, .parts, .pose,
  .state, .own, .share, .gpu, .ops, .import: each a Unity process of its own after 9 GB of free RAM, a group's bakes holding about 1 GB of textures: BD1-BD13,
  BB1, BB4, BB5, BU11, BU12, BE1r, BG1i, BH2, BH4, BV7), [BakeTest.play] (the app and the UI, port 17899: BI1, BI2, BY3-BY5); player
  [BakeCheck.player] (python -I Tools\bake_player_check.py: BA1 across two processes with the store folder moved away, BD1, BD12, BD14, BR9,
  BV6 and BW1-BW10 in the app player, BV9 with no player, port 17889; a time over its bar is WARN). C49 runs in BridgeCoreTest, BV1-BV5 in
  MosaicTest.render, BM1 and BF in Mono.save, BE0 and BE3 in Mono.scene, BY1 in ApiSurfaceTest, BY2 in ApiDocs, the kit's third sample in
  PluginKit.dist and PluginCheck.player.
    Phase 6.9: headless [ScriptTest] (in -Quick, alone outside the HeadlessBatch: its JX3 loads a test plugin;
  the compile JM4, JM5, the edits JE2, JE3, the rebuilds JB1-JB5, the playback JP1-JP8, JP11-JP14, the executor with no listener JX1-JX3, JX5, the
  script commands JS1-JS8, the generic commands JC1, JC5, JC7, JC8); graphics [ScriptTest.play] (the app, port 17919: JP9, JC2-JC4, JC6,
  JR1-JR3, JR6, JR7, JD3, JU1-JU5, JX4 the sample played by the app started with bridge.enabled false); player [ScriptCheck.player] (python -I Tools\script_player_check.py: JX6 a player with -noBridge, JR4, JR6, the
  recorded plays JR5, JD1, JD2 and the bars JW1-JW9 in the app player, with the test plugin Tests\ScriptProbe, port 17909; a time over its bar
  is WARN). C50 runs in BridgeCoreTest (with JP10, script.play refused inside a batch), JM1, JF in Mono.save, JE1, JM2, JM3, JF8, JF9 in Mono.scene; further scripts are recorded by hand
  with the check's --scripts and --expect (never a row).
    Phase 7.1: headless [ClothKernelTest] (in -Quick, a HeadlessBatch member: the kernel alone and on the targets'
  garments: EM2-EM9, EG1, EG2, EG4-EG10, EC1-EC5, EK1, EK3, EK6), [ClothTest] (in -Quick, a HeadlessBatch member: the runtime on BR-Chan and
  HERO107: EG3 and EC6 reported, EC7, EC8, EC10, EC10k, the jumps EJ1-EJ6, the order EO1-EO6, the ports ER1-ER3, ER5, ER5s, ER7, ER7p, the lifecycle EL1-EL8, EL10,
  EK7, EK9, EU2); graphics [ClothTest.render] (ER4, ER6, ER8, EV1 through MosaicTest's cloth rule), [ClothTest.play] (the app, port 17989: EK8, EC9,
  EC13, EL9); player [ClothCheck.player] (python -I Tools\cloth_player_check.py: EK2 three player processes, EK4 against a headless Editor
  BridgeServe on port 17978 started through unity_batch, EK5 the probe builds Builds\AppProbe72T16 / T64 when they exist, ED4, the bars
  EW1-EW14 in the app player with the test plugin Tests\ClothProbe, EW2 against the last build (-LastBuild) when that copy exists, EW14 with Burst's
  runtime switch --burst-disable-compilation; port 17979; a time over its bar is WARN). C51 runs in BridgeCoreTest, EM1 and ES in Mono.save, EU
  in Mono.scene, EY1 in ApiSurfaceTest, EC11 and EY4 in PluginLoaderTest.play and PluginCheck.player, EJ1-EJ3 in RagdollTest, UiOpsTest,
  TimelineTest, TimelineTest.play and ScriptTest.play. ScriptTest.play runs on D3D11 by its row ($RowGfx: three device losses in a week on
  D3D12); -Gfx overrides it. PlayerBuild.app's line carries the build report's burst lines (ED1).
    Phase 7.2: headless [DrapeKernelTest] (in -Quick, a HeadlessBatch member: the draping kernel DM1-DM18, DK4),
  [DrapeTest] (in -Quick, a HeadlessBatch member: the drape session, the field's progress and cancel, the tools, the garment operations, the
  re-settle, the coverage per vertex, the lifecycle, DK1, DK3, DK5, DU2, DU3, DU5, DU6, DI4R); graphics [DrapeTest.render] (DO3, DO6, DY4-DY6, DV1-DV3
  through MosaicTest's drape walk, DD12), [DrapeTest.play] (the tool and the panel through ui.input, port 17990); player [DrapeCheck.player]
  (python -I Tools\drape_player_check.py: DK2 three player processes and a headless Editor BridgeServe on port 17996, DW1-DW14 in the app player
  with the test plugin Tests\DrapeProbe, DW2 against the last build; port 17999). C52 runs in BridgeCoreTest, DS1-DS8 in Mono.save, DU1 and DU4
  in Mono.scene. -LastBuild <folder> (default Builds\AppPrev, a robocopy /XJ copy of the previous acceptance player made before a phase's first
  build) is the last build of BakeCheck.player, ScriptCheck.player, ClothCheck.player (EW2), DrapeCheck.player (DW2), UndressCheck.player
  (OW1, OS5) and TearLookCheck.player (QW9, QW2a, QS4); ClothCheck.player's
  EK5 reads the probe builds Builds\AppProbe72T16 / T64. Every run of ClothTest.render, MosaicTest.render and DrapeTest.render prints "short
  coverage moments: n of m" per walk of its report (the lead's rule after EV1-N1: a moment whose wide mosaic coverage leaves part of the dilated
  footprint uncovered, or reads under 0.6 of the walk's median coverage) on its line and in the summary's section, with the known view moments
  named; it changes no verdict.
    Phase 7.3: headless [UndressKernelTest] (in -Quick, a HeadlessBatch member: openings, stages, the tear
  report and the split choice, Detached, Weld and AttachPairs: OM1-OM4, OM7, OM9, OM11-OM13, OR5), [UndressTest] (in -Quick, a HeadlessBatch
  member: openings, the slide, the take-off, tears, cuts, holes, pieces, mending, grabs and the follow, the lifecycle, repeatability, the
  rehearsal OD10; every group in two variants, plain cloth.use and the panel's «Make cloth»; -Quick runs a fixed part, $UndressQuickGroups,
  the whole row runs with -Full and -Only); graphics [UndressTest.render] (OB0g, OB5, OB6, OB8g,
  OT10, the five walks OV1-OV5 through MosaicTest's undress judge, OV6, OV7), [UndressTest.play] (the section «Undress, tear, grab» and the tool's
  modes through ui.input, port 17960: OP1-OP12, OP10E); player [UndressCheck.player] (python -I Tools\undress_player_check.py: OW1-OW11 in the
  app player with the test plugin Tests\UndressProbe, OW1 against the last build, OR2 three player processes and a headless Editor BridgeServe
  on port 17966, OV1p the five walks in the player's real frames, OS5 a 7.3 file opened, dragged and saved by the last build (-LastBuild, 7.2's
  player) and read back, OB7's landing on the map illusion.hs2#10; port 17969) and [UndressRehearsal.player] (the same script with --rehearsal:
  OP13, the owner's trial steps 1-5 of 17.6 through ui.input on the trial outfit; port 17969). C53 runs in BridgeCoreTest, OM5, OS1-OS4, OS6,
  OS7 in Mono.save, OU1 and OU4 in Mono.scene.
    Phase 7.3a: headless [TearLookKernelTest] (in -Quick, a HeadlessBatch member: the tip key QE3k, QE3f, QI6k,
  QR3k) and [TearLookTest] (in -Quick, a HeadlessBatch member: the look stream, the look copy, the reach, 73f's files, the masks, the re-applied
  mark, the mend brush, the hole scale, the light path, damage sets, weak spots, the running tear, shots without a device; every group in two
  variants; -Quick runs a fixed part, $TearLookQuickGroups, the whole row runs with -Full and -Only); graphics [TearLookTest.render.look],
  [.shots] and [.walks] (TearLookTest.RunRender's groups read from the sources and split: the bake's look, the double-sided copy, the reveal,
  the wet film, the passes; shot holes; each walk QV<n> through Editor/MosaicTest_TearLook.cs in its own process; every line counts its groups
  against its report's headers), [TearLookTest.render.bench] (G's swatch bench TearLookSwatch.Run: one cut-out in every pass, the look's
  numbers QF1-QF7), [TearLookTest.swatch] (opt-in: the bench's images into $env:HS2N_SWATCH_IMAGES, a folder outside the project),
  [TearLookTest.play] (the section «Tear look», «Damage», the tool's «Mend» and «Weak spots», the Ragdoll panel's shot holes through ui.input,
  port 17977: QP1-QP10); player [TearLookCheck.player] (python -I Tools\tearlook_player_check.py with the test plugin Tests\TearLookProbe: QR1,
  QR4 in three player processes and a headless Editor on port 17959, QW2-QW10 and QG10 in the app player, QW9 / QW2a and QS4 against the last
  build, QV1p the five walks in real frames; port 17950) and [TearLookRehearsal.player] (the same script with --rehearsal: QP11, the owner's
  trial steps 1-6 of 17.8 through ui.input on the trial outfit; port 17950). C54 runs in BridgeCoreTest, DocTests_TearLook73a in Mono.save,
  SceneTests_TearLook73a in Mono.scene.
    Phase 7.4: headless [ChainKernelTest] (in -Quick, a HeadlessBatch member: the chain kernel on synthetic chains,
  fields and garments) and [ChainTest] (in -Quick, a HeadlessBatch member: hair physics at run time on BR-Chan, HERO107 and the
  chain-rich variant; since 7.4a -Quick runs a fixed part, $ChainQuickGroups, as ClothTest and DrapeTest do, $ClothQuickGroups and $DrapeQuickGroups:
  the lead's ruling of 2026-11-24; -Full and -Only without -Quick run every group); full [ChainKernelTest.field] (the skinned field against the posed field, IT5-IT8 in the Editor), [ChainBench] (the census
  sample parts and synthetic rigs, no character, no image), [ChainTest.census] (IL1 over the 668 census parts; Cache/chain/census_parts.txt a
  development input) and [ChainTest.metric] (IX1-IX7 and the acceptance line IA1: chain points inside the body and the clothes, the HS2 chains
  against hair physics); graphics [ChainTest.render] (the mosaic walks IV1-IV5 and IV6, images in memory only) and [ChainTest.play] (port 18021:
  IQ1c-IQ6c, IQ9c through the bridge's ui.input on the chain-rich variant, IW5p); player [ChainCheck.player] (python -I Tools\chain_player_check.py
  with the test plugin Tests\ChainProbe: IT1-IT9, IV1p, IR2, IR4 against a headless Editor on port 18005, IR5, IS4 against the last build; port
  18022), [ChainRehearsal.player] (--rehearsal: the owner's trial steps 1-8 of 19.9 through ui.input; port 18023) and [ChainCheck.timing] (opt-in:
  the time rows as medians of 7, alternating with the last build). The player rows run the player of -AppDir (default Builds\App). C55 runs in
  BridgeCoreTest, IS1-IS3, IS5-IS9 in Mono.save, U74 in UiPanelsTest.play.
    Phase 7.4a: player [PlayerBuild.appdev] (-Full: the development player into -AppDevDir, default Builds\AppDev) [AllocCheck.devplayer] (-Full: RW7c and
  IT1c, the allocations counted in that development player; RagdollCheck.player's RW7 and ChainCheck.player's IT1a heap form are INFO); graphics
  [MapRenderTest.hand] (the review's hand checks 9 and 10: a map mirror through a sub-window viewport, SpeedTree billboards after a reload; renders in
  memory only); full [UiPanelsTest.hc1] (-Full: the review's hand check 1, the UserData move's copy after Options closed, in Editor play on its own data
  root Spike\out\ui_options_copy). The other hand checks are groups of existing rows: HC2, HC3, FE6b in UiEscTest.play, HC4, HC5 in TimelineTest.play,
  HC6 in UiListsV12Test.play, HC7 in UiPanelsTest.play, HC8 in UiShellTest.play.
  Before the first row the offline compile check (Tools\offline_compile.py) runs once; a tree that does not compile is a
  note in the summary and a warning on the console (the first Unity row's compile failure stops the suite as before);
  every row then passes -SkipOfflineCompile to unity_batch.
  A graphics card run that crashes natively is resumed after the crashed card (that card is reported as a crash; add
  it to "skip" in Tools\targets.json if it keeps crashing).
  Result per test: PASS / FAIL / WARN from the exit code and the report's summary line (README_tests.md lists the
  rules). The script exits 1 when any test FAILed.
    Inputs a public checkout may lack (Phase 5.4): the test targets come from Tools\targets.json
  when it exists, else from the committed Tools\targets.example.json (the same members with no cards; copy it to
  targets.json and name your cards). A row may declare development inputs (Row ... -DevInputs <paths relative to the
  project; wildcards allowed>): files the developer's machine has and a public checkout does not (recorded game
  measurements, baselines, the test targets). When one of them is absent the row is not started and reports WARN
  "development input absent: <path>"; the summary counts those rows on a line of their own. With every input present a
  row runs as before.

  Areas ("verification"): every row carries one or more area tags. -Area <a,b> keeps the rows of
  the group selection (-Quick / default / -Full) that carry one of the areas; -Changed <git revision or range> maps the
  changed paths to areas and rows through Tools\test_areas.json (a shared part - shader mapping, shared HLSL, the
  catalog, motion stages - also adds the areas chara-render and cards-full); -Only filters further. -List prints the rows
  that would run (tags, group, the last known minutes from Spike\out\tests\*\summary.md) and starts nothing.

.EXAMPLE
  pwsh -File Tools\run_tests.ps1               # headless + graphics + player groups
  pwsh -File Tools\run_tests.ps1 -Quick        # headless group + the plain-Mono suites in the background
  pwsh -File Tools\run_tests.ps1 -Quick -NoMono   # headless group only (SceneModelTest at the default fuzz size)
  pwsh -File Tools\run_tests.ps1 -Full         # everything, including the full card import / render passes
  pwsh -File Tools\run_tests.ps1 -Only LookTest,ShapeMapTest.*
  pwsh -File Tools\run_tests.ps1 -Full -Area items,maps -List
  pwsh -File Tools\run_tests.ps1 -Full -Changed HEAD -List      # the working tree against HEAD
  pwsh -File Tools\run_tests.ps1 -Changed HEAD~3..HEAD -List    # a commit range; one commit: -Changed <hash>^!
#>
[CmdletBinding()]
param(
    [switch]$Quick,
    [switch]$Full,
    [string[]]$Only,
    # Area selection (Tools\README_tests.md "Areas"): rows carrying one of these tags.
    [string[]]$Area,
    # git revision (working tree against it, untracked files included) or range (A..B, A...B, <rev>^!) whose changed
    # paths select areas and rows through Tools\test_areas.json.
    [string]$Changed,
    # Print the selected rows and start nothing.
    [switch]$List,
    [int]$RenderTimeoutMin = 180,
    # Testing aids for the full-group card runs: only the cards of this list file (paths relative to the card
    # directory, one per line), and extra CardImportTest arguments (e.g. -norepair).
    [string]$CardList,
    [string[]]$ImportArgs = @(),
    # No plain-Mono background job (the mono rows are not selected; SceneModelTest runs its default fuzz size in Unity).
    [switch]$NoMono,
    # No offline compile check before the first row.
    [switch]$NoOfflineCompile,
    # No HeadlessBatch: every member row runs in its own Unity process as before.
    [switch]$NoBatch,
    # The batch process's least limit (minutes); each process gets max(this, the largest own -TimeoutMin of the members it
    # still has to run + 10); a member's own limit is its row's -TimeoutMin.
    [int]$BatchTimeoutMin = 60,
    # The graphics API of the graphics rows (re-running a row that lost the device): d3d11 or d3d12; default Unity's (D3D12).
    [ValidateSet('d3d11', 'd3d12')][string]$Gfx,
    # A lock file taken around every graphics Unity job and every player run (created exclusively, removed when the process
    # ends); -InputLock: a lock file that must be absent too. A run waits at most -LockWaitMin for both, else its row FAILs.
    [string]$GpuLock,
    [string]$InputLock,
    [int]$LockWaitMin = 60,
    # The last build (Phase 7.2, ZQ50): the folder of a copy of the previous acceptance player, made (robocopy /XJ) before a phase's first build
    # and deleted at its end; relative to the project or absolute. BakeCheck.player (BW8, YI1b-YI3), ScriptCheck.player (JW7f), ClothCheck.player
    # (EW2) and DrapeCheck.player (DW2) compare with its HS2Next.exe; when the folder holds none they say "no last build" as before.
    [string]$LastBuild = 'Builds\AppPrev',
    # The app player the player rows run (Phase 7.4, the lead's ruling of 2026-11-17 19:2x: a phase's acceptance player is built under its own
    # name, Builds\AppProbe74T, until the owner's Builds\App is replaced at its end): relative to the project or absolute; each player row's line names it
    [string]$AppDir = 'Builds\App',
    # Phase 7.4a: the development player of the allocation checks (PlayerBuild.appdev builds it, AllocCheck.devplayer runs on it); relative to the project
    [string]$AppDevDir = 'Builds\AppDev',
    # Phase 7.4a: the folder PlayerBuild.dist assembles into (package_dist.ps1 -Dist; the bare-exe rows run a copy of <it>\HS2Next); relative to the project or absolute.
    # (Not named -DistDir: PowerShell names ignore case and the script sets $DistDir below.)
    [string]$DistOut = 'Builds\Dist',
    # Phase 7.4a: the runner's own checks with no Unity and no row (time budgets, the -Quick part check, ...); SUMMARY line, exit 0 / 1
    [switch]$SelfTest,
    # Phase 7.4a: stop the suite after so many Unity jobs in a row ended with the same environment exit (198 the licence, 125 unity_batch's
    # stall stop or wait timeout); the rest is "not run: environment" and the runner exits 3. 0 = never stop.
    [int]$EnvStopAfter = 3
)

$ErrorActionPreference = 'Stop'
# The release policy: every Unity, player and Mono process this suite starts runs the
# official behaviour, whatever local private modules the developer's machine has turned on.
$env:HS2NEXT_PRIVATE_OFF = '1'
# No process this suite starts loads a plugin from <project>\Plugins or a player's Plugins folder: the plugin rows name
# their own staged folder (-pluginsDir, or an explicit load in the test host), and PluginCheck.player clears the switch
# for the one player it starts (its acceptance uses the default discovery next to the exe).
$env:HS2NEXT_NO_PLUGINS = '1'
# A player's data root (Phase 5.3): no process of this suite inherits a stray HS2NEXT_DATA_ROOT; the bare-exe scripts set it for
# each player they start, every other player row passes -settings, -cacheDir and -userData itself.
Remove-Item Env:HS2NEXT_DATA_ROOT -ErrorAction SilentlyContinue
$Project = Split-Path -Parent $PSScriptRoot
$Batch = Join-Path $PSScriptRoot 'unity_batch.ps1'
$TestsOut = Join-Path $Project 'Spike\out\tests'
# The run id (Phase 7.4a): yyyyMMdd-HHmm as before; when that minute's folder exists, yyyyMMdd-HHmmss (before, a second run started in the same
# minute overwrote the first one's reports). A run that writes (not -List, not -SelfTest) takes its folder at once: the folder, then runner.txt in it
# created exclusively, so two runs started together never share one. Readers of run ids take both forms (Get-LastDurations, Tools\suite_ledger.py).
function New-RunStamp([string]$testsDir, [bool]$reserve, [datetime]$now) {
    for ($i = 0; $i -lt 60; $i++) {
        $t = $now.AddSeconds($i)
        foreach ($s in @(@($(if ($i -eq 0) { $t.ToString('yyyyMMdd-HHmm') })) + $t.ToString('yyyyMMdd-HHmmss'))) {
            if (-not $s) { continue }
            $d = Join-Path $testsDir $s
            if (Test-Path -LiteralPath (Join-Path $d 'runner.txt')) { continue }
            if (-not $reserve) { if (Test-Path -LiteralPath $d) { continue } else { return $s } }
            if ((Test-Path -LiteralPath $d) -and @(Get-ChildItem -LiteralPath $d -Force -ErrorAction SilentlyContinue).Count) { continue }   # an earlier run's folder
            try {
                [void][IO.Directory]::CreateDirectory($d)
                $fs = [IO.File]::Open((Join-Path $d 'runner.txt'), [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
                try { $b = [Text.UTF8Encoding]::new($false).GetBytes("run_tests $s PID $PID started $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss'))`n"); $fs.Write($b, 0, $b.Length) } finally { $fs.Close() }
                return $s
            } catch { continue }   # another run took it first
        }
    }
    throw "no free run id under $testsDir"
}
$Stamp = New-RunStamp $TestsOut (-not ($List -or $SelfTest)) (Get-Date)
$OutDir = Join-Path $TestsOut $Stamp
$SpikeOut = Join-Path $Project 'Spike\out'
# the last build's exe (-LastBuild): the player rows pass it as --baseline-exe when it exists
$LastBuildExe = Join-Path $(if ([IO.Path]::IsPathRooted($LastBuild)) { $LastBuild } else { Join-Path $Project $LastBuild }) 'HS2Next.exe'
function Split-List($v) { @($v | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
if ($Only) { $Only = Split-List $Only }
if ($Area) { $Area = Split-List $Area }

# ------------------------------------------------------------------ configuration from the project
$settingsFile = Join-Path $Project 'Config\settings.local.json'
$GameRoot = $null
# The cache folder the Editor rows use (the settings' cacheDir, else <project>\Cache): the zipmod scan writes its list cache
# (Cache\modlists-*.tsv) there, which the census steps of LooseTextureTest and the ThumbGuardTest rows read.
$CacheDir = Join-Path $Project 'Cache'
if (Test-Path $settingsFile) {
    $s = Get-Content -Raw $settingsFile | ConvertFrom-Json
    if ($s.hs2Root) { $GameRoot = [IO.Path]::GetFullPath([IO.Path]::Combine($Project, $s.hs2Root)) }
    if ($s.cacheDir) { $CacheDir = [IO.Path]::GetFullPath([IO.Path]::Combine($Project, $s.cacheDir)) }
}
# The test targets: Tools\targets.json (local; git-ignored in a public checkout), else the committed Tools\targets.example.json
# (the same members, no cards). The rows whose Editor tests read targets.json itself declare it as a development input.
$TargetsFile = Join-Path $PSScriptRoot 'targets.json'
if (-not (Test-Path -LiteralPath $TargetsFile)) { $TargetsFile = Join-Path $PSScriptRoot 'targets.example.json' }
$Targets = if (Test-Path -LiteralPath $TargetsFile) { Get-Content -Raw -LiteralPath $TargetsFile | ConvertFrom-Json } else { $null }
if (-not $Targets) { $Targets = [pscustomobject]@{ visual = [pscustomobject]@{ female = ''; male = '' }; cards = [pscustomobject]@{ female = ''; male = '' }; skip = @() }; $TargetsFile = $null }
# Vanilla shader names: Tools\survey\shader_census.tsv rows of vanilla bundle groups (labels without "mod_"):
# 'chara' for the character bundles (chara_*), else 'studio' (studio items and maps: fitted since Phases 3.1/3.2 but not part
# of a card's character contract, so CardImportTest WARNs on them and FAILs only on 'chara').
# A public checkout has no census (a development input): every unfitted shader then counts as a mod shader (a note says so).
$VanillaShaders = @{}
$census = Join-Path $PSScriptRoot 'survey\shader_census.tsv'
if (Test-Path $census) {
    foreach ($l in Get-Content $census -Encoding UTF8) {
        $f = $l -split "`t"
        if ($f.Count -ge 3 -and $f[0] -notlike 'mod_*') {
            if ($f[0] -like 'chara*') { $VanillaShaders[$f[2]] = 'chara' }
            elseif (-not $VanillaShaders.ContainsKey($f[2])) { $VanillaShaders[$f[2]] = 'studio' }
        }
    }
}

# ------------------------------------------------------------------ helpers
$Results = [System.Collections.Generic.List[object]]::new()
$Notes = [System.Collections.Generic.List[string]]::new()

$CompileFailed = $false
# ---- the environment stop (Phase 7.4a): an exit that never comes from a test - 198 (the Unity licence, Tools\unity_batch.ps1) and 125 (unity_batch's
# stall stop, lock or free-RAM wait timeout) - ending -EnvStopAfter Unity jobs in a row with the same code stops the suite: the rows after it are
# not run ("NOT RUN", "not run: environment"), the summary says why and the runner exits 3. Before, an expired licence wrote a FAIL line per row.
$EnvExitClass = @{ 198 = 'the Unity licence: start Unity Hub once so that it refreshes the licence, then run again'; 125 = "unity_batch's stall stop, lock wait or free-RAM wait" }
$EnvRun = @{ Code = 0; InRow = 0; Ids = [System.Collections.Generic.List[string]]::new() }   # (not 'Count': a hashtable's own property wins)
$EnvStop = $null
function Register-JobExit([int]$exitCode, [string]$jobId) {
    if ($EnvExitClass.ContainsKey($exitCode)) {
        if ($EnvRun.Code -ne $exitCode) { $EnvRun.Code = $exitCode; $EnvRun.InRow = 0; $EnvRun.Ids.Clear() }
        $EnvRun.InRow++; $EnvRun.Ids.Add($jobId)
        if ($EnvStopAfter -gt 0 -and $EnvRun.InRow -ge $EnvStopAfter -and -not $script:EnvStop) {
            $script:EnvStop = "exit $exitCode ($($EnvExitClass[$exitCode])) ended $($EnvRun.InRow) Unity jobs in a row: $($EnvRun.Ids -join ', ')"
            Write-Host "[run_tests] environment stop: $script:EnvStop" -ForegroundColor Red
        }
    } else { $EnvRun.Code = 0; $EnvRun.InRow = 0; $EnvRun.Ids.Clear() }
}
function Want([string]$id) {
    if ($script:CompileFailed -or $script:EnvStop) { return $false }
    if (-not $Only) { return $true }
    foreach ($p in $Only) { if ($id -like $p) { return $true } }
    return $false
}

function Rel([string]$p) { $p.Substring($Project.Length).TrimStart('\') }

# ---- the GPU lock (-GpuLock <file>, -InputLock <file>): before every graphics Unity job and every player run the runner waits
# (at most -LockWaitMin) until both files are absent, creates the GPU lock exclusively (one line: the runner, the row, its PID,
# the start and the expected end) and removes it when that process ends, also on failure. The rows whose script takes the
# same locks itself (MakerSession.player, PerfCheck.player, ModSweep.player, AllCards.player) run without the runner's lock. Without -GpuLock
# nothing is locked.
$LockError = $null
# $true when the error of creating a lock file means the file exists (another process created it first)
function Test-LockExists($err, [string]$path) {
    $ie = $err.Exception.GetBaseException()
    return (($ie -is [IO.IOException]) -and (($ie.HResult -band 0xFFFF) -eq 80)) -or (Test-Path -LiteralPath $path)
}
# Waits at most $waitMin (default -LockWaitMin); $false when that passed or the lock file cannot be created ($LockError says why).
function Enter-GpuLock([string]$id, [int]$timeoutMin, [double]$waitMin = $LockWaitMin) {
    if (-not $GpuLock) { return $true }
    $script:LockError = $null
    $t0 = Get-Date
    while ($true) {
        $held = @(@($GpuLock, $InputLock) | Where-Object { $_ -and (Test-Path -LiteralPath $_) })
        if ($held.Count -eq 0) {
            try {
                $fs = [IO.File]::Open($GpuLock, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
                try {
                    $now = Get-Date
                    $b = [Text.UTF8Encoding]::new($false).GetBytes(("run_tests {0} {1} PID {2} start {3} expected end {4}`n" -f $Stamp, $id, $PID,
                        $now.ToString('yyyy-MM-dd HH:mm:ss'), $now.AddMinutes($timeoutMin).ToString('yyyy-MM-dd HH:mm:ss')))
                    $fs.Write($b, 0, $b.Length)
                } finally { $fs.Close() }
                return $true
            } catch {     # another process created it first: wait again
                if (-not (Test-LockExists $_ $GpuLock)) { $script:LockError = "cannot create the GPU lock ${GpuLock}: $($_.Exception.GetBaseException().Message)"; return $false }
            }
        }
        if (((Get-Date) - $t0).TotalMinutes -ge $waitMin) { return $false }
        Start-Sleep -Seconds 15
    }
}
function Exit-GpuLock { if ($GpuLock) { Remove-Item -LiteralPath $GpuLock -Force -ErrorAction SilentlyContinue } }

# The windowed rows (Phase 5.3: the bare exe takes the focus) also create the input lock: the GPU lock first (both files absent),
# then the input lock exclusively; when another process created it in between, the GPU lock is given back and the wait goes on.
# Returns $true when the locks are held (or no -GpuLock was given), $false after -LockWaitMin.
function Enter-WindowedLocks([string]$id, [int]$timeoutMin) {
    if (-not $GpuLock) { return $true }
    $t0 = Get-Date
    while ($true) {
        $left = $LockWaitMin - ((Get-Date) - $t0).TotalMinutes
        if ($left -le 0) { return $false }
        if (-not (Enter-GpuLock $id $timeoutMin $left)) { return $false }
        if (-not $InputLock) { return $true }
        try {
            $fs = [IO.File]::Open($InputLock, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
            try {
                $now = Get-Date
                $b = [Text.UTF8Encoding]::new($false).GetBytes(("run_tests {0} {1} PID {2} start {3} expected end {4} (windowed player)`n" -f $Stamp, $id, $PID,
                    $now.ToString('yyyy-MM-dd HH:mm:ss'), $now.AddMinutes($timeoutMin).ToString('yyyy-MM-dd HH:mm:ss')))
                $fs.Write($b, 0, $b.Length)
            } finally { $fs.Close() }
            return $true
        } catch {
            Exit-GpuLock
            if (-not (Test-LockExists $_ $InputLock)) { $script:LockError = "cannot create the input lock ${InputLock}: $($_.Exception.GetBaseException().Message)"; return $false }
            Start-Sleep -Seconds 15
        }
    }
}
function Exit-WindowedLocks {
    if ($InputLock -and $GpuLock) { Remove-Item -LiteralPath $InputLock -Force -ErrorAction SilentlyContinue }
    Exit-GpuLock
}

# The game gate (Tools\session_gate.json, a local file naming the owner's game processes; Phase 5.2): the names of the gate's
# processes that run now (none without the file).
$GateNames = @()
$gateFile = Join-Path $PSScriptRoot 'session_gate.json'
if (Test-Path -LiteralPath $gateFile) { try { $GateNames = @((Get-Content -Raw -LiteralPath $gateFile | ConvertFrom-Json).processes | Where-Object { $_ }) } catch { } }
function Get-GameRunning {
    if ($GateNames.Count -eq 0) { return @() }
    return @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $n = $_.Name; @($GateNames | Where-Object { $n -like "$_*" }).Count -gt 0 } | ForEach-Object { $_.Name } | Sort-Object -Unique)
}

# The PIDs listening on TCP <port> (IPv4 and IPv6), read from GetExtendedTcpTable's listener class (Phase 7.4a, as Tools\player_checks.py's
# tcp_listener_rows): the class selects the rows, so no state column is read. Get-NetTCPConnection -State Listen and netstat read a state column
# that this kind of machine can report wrongly: a TIME_WAIT left by the previous row was taken for a listener ("not run: port 17322 busy").
function Get-TcpListenerPids([int]$port) {
    if (-not ('HS2NextTcpListeners' -as [type])) {
        Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class HS2NextTcpListeners
{
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int tableClass, uint reserved);
    // (port, pid) of every TCP listener; TCP_TABLE_OWNER_PID_LISTENER = 3; AF_INET 2 (rows of 24 bytes), AF_INET6 23 (rows of 56 bytes)
    public static int[][] Rows()
    {
        var rows = new List<int[]>();
        foreach (int family in new[] { 2, 23 })
        {
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, 3, 0);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                size += 4096;
                IntPtr buf = Marshal.AllocHGlobal(size);
                try
                {
                    uint rc = GetExtendedTcpTable(buf, ref size, false, family, 3, 0);
                    if (rc == 122) continue;   // ERROR_INSUFFICIENT_BUFFER: the table grew
                    if (rc != 0) throw new InvalidOperationException("GetExtendedTcpTable: " + rc);
                    int n = Marshal.ReadInt32(buf), rowSize = family == 2 ? 24 : 56, portAt = family == 2 ? 8 : 20, pidAt = family == 2 ? 20 : 52;
                    for (int i = 0; i < n; i++)
                    {
                        IntPtr r = IntPtr.Add(buf, 4 + i * rowSize);
                        int p = Marshal.ReadInt32(r, portAt) & 0xFFFF;
                        rows.Add(new[] { ((p & 0xFF) << 8) | (p >> 8), Marshal.ReadInt32(r, pidAt) });
                    }
                    break;
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        return rows.ToArray();
    }
}
'@
    }
    return @([HS2NextTcpListeners]::Rows() | Where-Object { $_[0] -eq $port } | ForEach-Object { $_[1] } | Sort-Object -Unique)
}
# True when nothing listens on <port> (the bare-exe rows use the product port 17322); waits up to $maxMin.
function Wait-PortFree([int]$port, [double]$maxMin) {
    $t0 = Get-Date
    while ($true) {
        $l = @(Get-TcpListenerPids $port)
        if ($l.Count -eq 0) { return $true }
        if (((Get-Date) - $t0).TotalMinutes -ge $maxMin) { return $false }
        Write-Host ("[run_tests] port {0} is in use (pid {1}); waiting" -f $port, ($l -join ', '))
        Start-Sleep -Seconds 20
    }
}

# ---- the end-stall guard (Phase 5.3): a Unity row whose report is complete and
# whose Unity process neither exits nor writes its report or its log for $EndStallMin minutes is stopped by PID (tree). The
# watcher is a thread job beside unity_batch.ps1: it finds the row's Unity.exe by its -logFile, reads the report (written
# after the row's start, a summary line as Read-Summary knows them, not the play rows' provisional "did not finish" line) and
# writes <out>\<id>.endstall.txt when it stops the process; Invoke-Unity then keeps the report's verdict (the exit code of the
# stopped process does not count) and the row's line says "WARN end stall <m> min (stopped)". The HeadlessBatch processes
# (several reports per process) keep their own limits.
$EndStallMin = 3
$UnityLogDir = if ($env:HS2N_LOG_DIR) { $env:HS2N_LOG_DIR } else { Join-Path $env:SystemDrive 'tmp\hs2next_logs' }
$EndStalls = @{}
$EndStallWatch = {
    param([string]$reportPath, [datetime]$before, [string]$logPath, [string]$marker, [double]$stallMin, [double]$limitMin)
    $t0 = Get-Date
    $pid0 = $null
    $sumRe = '(\d+) PASS, (\d+) FAIL|^RESULT: (PASS|FAIL)|(\d+) passed, (\d+) failed|RESULT \S+: (\d+) sets, (\d+) FAIL|(\d+) of (\d+) spec counts match|^test targets: (PASS|FAIL)|^cards (\d+), resolved (\d+), missing (\d+)'
    while (((Get-Date) - $t0).TotalMinutes -lt $limitMin) {
        Start-Sleep -Seconds 15
        if (-not $pid0) {
            $u = @(Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($logPath) })
            if ($u.Count -gt 0) { $pid0 = $u[0].ProcessId }
            continue
        }
        if (-not (Get-Process -Id $pid0 -ErrorAction SilentlyContinue)) { return }
        if (-not (Test-Path -LiteralPath $reportPath)) { continue }
        $rw = (Get-Item -LiteralPath $reportPath).LastWriteTimeUtc
        if ($rw -le $before) { continue }
        $now = (Get-Date).ToUniversalTime()
        if (($now - $rw).TotalMinutes -lt $stallMin) { continue }
        $lw = if (Test-Path -LiteralPath $logPath) { (Get-Item -LiteralPath $logPath).LastWriteTimeUtc } else { $rw }
        if (($now - $lw).TotalMinutes -lt $stallMin) { continue }
        $text = @(Get-Content -LiteralPath $reportPath -Encoding UTF8 -ErrorAction SilentlyContinue)
        if (@($text | Where-Object { $_ -match 'did not finish' }).Count -gt 0) { continue }
        if (@($text | Where-Object { $_ -match $sumRe }).Count -eq 0) { continue }
        $last = @(Get-Content -LiteralPath $logPath -Tail 1 -ErrorAction SilentlyContinue) -join ''
        $min = ($now - $rw).TotalMinutes
        & taskkill.exe /PID $pid0 /T /F 2>&1 | Out-Null
        [IO.File]::WriteAllText($marker, ($min.ToString('F1', [Globalization.CultureInfo]::InvariantCulture) + "`t$pid0`t$last"), [Text.UTF8Encoding]::new($false))
        return
    }
}

# The graphics API of a row that lost the device twice in a week ("its Row line gets the API"); -Gfx overrides it.
# Phase 7.1: ScriptTest.play lost the device on D3D12 on 2026-11-08 15:33 and twice on 2026-11-10 (the lead's ruling of 02:23).
$RowGfx = @{ 'ScriptTest.play' = 'd3d11' }

# Runs one Unity job; returns @{ Code; Minutes; Report (copied path or $null) }. $noQuit: unity_batch -NoQuit (the method
# ends Unity itself, e.g. a play-mode test through Editor/PlayModeHarness.cs). A graphics job runs with -Gfx's API and under
# -GpuLock; exit 126 = the lock stayed held for -LockWaitMin (the job did not start).
function Invoke-Unity([string]$id, [string]$method, [string[]]$methodArgs, [bool]$graphics, [string]$report, [int]$timeoutMin = 90, [bool]$noQuit = $false) {
    $reportPath = if ($report) { Join-Path $Project $report } else { $null }
    $before = if ($reportPath -and (Test-Path $reportPath)) { (Get-Item $reportPath).LastWriteTimeUtc } else { [datetime]::MinValue }
    $t0 = Get-Date
    $console = Join-Path $OutDir ("{0}.console.txt" -f ($id -replace '[^A-Za-z0-9_.-]', '_'))
    $logName = "suite_${Stamp}_" + ($id -replace '[^A-Za-z0-9_.-]', '_')
    Write-Host ("[run_tests] {0} {1,-26} {2} {3}" -f (Get-Date -Format 'HH:mm:ss'), $id, $method, ($methodArgs -join ' '))
    # the offline compile check ran once before the first row
    # StallMin 0: this runner watches its rows itself (the end-stall guard above keeps a complete report's verdict)
    $p = @{ Method = $method; MethodArgs = $methodArgs; LogName = $logName; Tail = 15; TimeoutMin = $timeoutMin; SkipOfflineCompile = $true; StallMin = 0 }
    if (-not $graphics) { $p.NoGraphics = $true }
    if ($noQuit) { $p.NoQuit = $true }
    if ($graphics) {
        $api = if ($Gfx) { $Gfx } elseif ($RowGfx.ContainsKey($id)) { $RowGfx[$id] } else { $null }
        if ($api) { $p.Gfx = $api }
    }
    $locked = $false
    if ($graphics -and $GpuLock) {
        if (-not (Enter-GpuLock $id $timeoutMin)) {
            "$(if ($LockError) { $LockError } else { "the GPU lock ($GpuLock$(if ($InputLock) { " / $InputLock" })) stayed held for $LockWaitMin min" }): the job did not start" | Out-File -FilePath $console -Encoding utf8
            return @{ Code = 126; Minutes = ((Get-Date) - $t0).TotalMinutes; Report = $null; Console = $console }
        }
        $locked = $true
    }
    # the end-stall guard beside the job (rows with a report)
    $stallMarker = Join-Path $OutDir ("{0}.endstall.txt" -f ($id -replace '[^A-Za-z0-9_.-]', '_'))
    Remove-Item -LiteralPath $stallMarker -Force -ErrorAction SilentlyContinue
    $watch = $null
    try {
        if ($reportPath) {
            $watch = Start-ThreadJob -ScriptBlock $EndStallWatch -ArgumentList $reportPath, $before, (Join-Path $UnityLogDir "$logName.log"), $stallMarker,
                $EndStallMin, ($timeoutMin + 10)
        }
        & $Batch @p *>&1 | Out-File -FilePath $console -Encoding utf8
        $code = $LASTEXITCODE
    } finally {
        if ($locked) { Exit-GpuLock }
        if ($watch) { Stop-Job -Job $watch -ErrorAction SilentlyContinue; Remove-Job -Job $watch -Force -ErrorAction SilentlyContinue }
    }
    $stall = $null
    if (Test-Path -LiteralPath $stallMarker) {
        $f = @((Get-Content -LiteralPath $stallMarker -Raw -Encoding UTF8) -split "`t")
        $stall = $f[0]
        $script:EndStalls[$id] = $stall
        $Notes.Add(("{0}: end stall - the report was complete and the Unity process (pid {1}) neither exited nor wrote its report or log for {2} min; stopped by the runner (exit {3} ignored; the report's verdict kept; the log's last line: {4})" -f $id,
            $f[1], $stall, $code, $(if ($f.Count -ge 3) { $f[2].Trim() } else { '?' })))
        Write-Host ("[run_tests] {0}: end stall {1} min after the complete report: Unity stopped by PID {2}" -f $id, $stall, $f[1]) -ForegroundColor Yellow
        $code = 0
    }
    Register-JobExit $code $id
    $min = ((Get-Date) - $t0).TotalMinutes
    if ($code -ne 0 -and (Select-String -LiteralPath $console -Pattern 'error CS\d+' -Quiet)) {
        Write-Host "[run_tests] compile errors (see $console): stopping the suite" -ForegroundColor Red
        $script:CompileFailed = $true
    }
    $copied = $null
    if ($reportPath -and (Test-Path $reportPath) -and (Get-Item $reportPath).LastWriteTimeUtc -gt $before) {
        $copied = Join-Path $OutDir ("{0}__{1}" -f ($id -replace '[^A-Za-z0-9_.-]', '_'), (Split-Path -Leaf $reportPath))
        Copy-Item -LiteralPath $reportPath -Destination $copied -Force
    }
    return @{ Code = $code; Minutes = $min; Report = $copied; Console = $console }
}

# Deletes a folder tree without following links: every reparse point under it (a junction such as a player's abdata link to
# the HS2 install) is unlinked first (the link only), then the tree is removed.
function Remove-TreeSafe([string]$dir) {
    if (-not (Test-Path -LiteralPath $dir)) { return }
    $item = Get-Item -LiteralPath $dir -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { [IO.Directory]::Delete($item.FullName); return }
    $links = @(Get-ChildItem -LiteralPath $dir -Recurse -Force -Attributes ReparsePoint -ErrorAction SilentlyContinue | Sort-Object { $_.FullName.Length } -Descending)
    foreach ($l in $links) { if ($l.PSIsContainer) { [IO.Directory]::Delete($l.FullName) } else { [IO.File]::Delete($l.FullName) } }
    Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue
}

function Add-Result([string]$id, [string]$result, [double]$minutes, [string]$numbers, [string]$report) {
    # the end-stall guard's stops of this row's Unity processes (Invoke-Unity ids = the row id or the row id + '.<part>')
    $st = @($script:EndStalls.Keys | Where-Object { $_ -eq $id -or $_.StartsWith("$id.") } | Sort-Object | ForEach-Object { $script:EndStalls[$_] })
    foreach ($m in $st) { $numbers += "; WARN end stall $m min (stopped)" }
    # a player row's line names the app player of the run (-AppDir, Phase 7.4)
    if (@($Rows | Where-Object { $_.Group -eq 'player' -and ($id -eq $_.Id -or $id.StartsWith($_.Id + '.')) }).Count -gt 0) {
        # the development player's rows (Phase 7.4a) name -AppDevDir, the others the app player of -AppDir
        $numbers += $(if ($id -in 'PlayerBuild.appdev', 'AllocCheck.devplayer') { "; app $AppDevDir" } else { "; app $AppDir" })
    }
    $Results.Add([pscustomobject]@{ Test = $id; Result = $result; Minutes = $minutes; Numbers = $numbers; Report = $report })
    $color = switch ($result) { 'PASS' { 'Green' } 'WARN' { 'Yellow' } 'NOT RUN' { 'DarkYellow' } default { 'Red' } }
    Write-Host ("[run_tests]          {0,-26} {1} ({2:N1} min) {3}" -f $id, $result, $minutes, $numbers) -ForegroundColor $color
}

# ---- short coverage moments (Phase 7.2, the lead's rule after EV1-N1: ClothTest.render 20261110-1206 drew 30 of 62 cells of the wide mosaic pass at one
# moment of 36). Every run of these rows prints, per walk of its report, "short coverage moments: n of m": a moment whose (b) coverage leaves part of the
# dilated footprint uncovered (uncovered px > 0) or reads under 0.6 of the walk's median coverage (the median the middle value of the sorted coverages,
# as R's short.py). Walks are the per-moment lines "<walk> mNN: ... coverage N px, uncovered N px" (EV1 of ClothTest.render, RV of MosaicTest.render,
# DV of DrapeTest.render; a line with no walk name takes the last "== <group>" header). Known view moments (the lead's list: a walk's view where the
# member is small, not a short pass) are named with their listed coverage; a short moment not on the list, or a listed one whose coverage differs, goes
# to the lead with the run id (a note in the summary). The print changes no verdict.
$ShortCoverageRows = @('ClothTest.render', 'MosaicTest.render', 'DrapeTest.render')
$KnownViewMoments = @{
    # row|walk|moment = coverage px (the lead's list, 2026-11-10: MosaicTest.render 20261110-1224, the walk's view; read by the lead 12:37)
    'MosaicTest.render|RV3 (b) BR-Chan active|m06' = 4200
}
$ShortCoverage = [System.Collections.Generic.List[object]]::new()
function Get-ShortCoverage([string]$id, [string]$file) {
    $walks = [ordered]@{}
    if (-not $file -or -not (Test-Path -LiteralPath $file)) { return @() }
    $hdr = ''
    foreach ($l in Get-Content -LiteralPath $file -Encoding UTF8) {
        $l = $l.TrimStart([char]0xFEFF)
        if ($l -match '^== (\S+)') { $hdr = $Matches[1]; continue }
        if ($l -match '^\s*(?<w>EV1 \w+|RV\w*[^:]*?|DV\w*[^:]*?|)\s*m(?<i>\d\d)[: ].*?coverage (?<c>\d+) px, uncovered (?<u>\d+) px') {
            $w = $Matches['w'].Trim(); if (-not $w) { $w = if ($hdr) { $hdr } else { '(walk)' } }
            if (-not $walks.Contains($w)) { $walks[$w] = [System.Collections.Generic.List[object]]::new() }
            $walks[$w].Add([pscustomobject]@{ I = [int]$Matches['i']; C = [long]$Matches['c']; U = [long]$Matches['u'] })
        }
    }
    $out = @()
    foreach ($w in $walks.Keys) {
        $ms = $walks[$w]
        $cs = @($ms | ForEach-Object { $_.C } | Sort-Object)
        $med = $cs[[int][math]::Floor($cs.Count / 2)]
        $short = @($ms | Where-Object { $_.U -gt 0 -or $_.C -lt 0.6 * $med })
        $named = @(); $unknown = @(); $differs = @()
        foreach ($s in $short) {
            $key = '{0}|{1}|m{2:00}' -f $id, $w, $s.I
            if ($KnownViewMoments.ContainsKey($key)) {
                $named += ('m{0:00} {1}/{2} (known view moment, listed {3} px)' -f $s.I, $s.C, $s.U, $KnownViewMoments[$key])
                if ($KnownViewMoments[$key] -ne $s.C) { $differs += ('{0} m{1:00} {2} px (listed {3})' -f $w, $s.I, $s.C, $KnownViewMoments[$key]) }
            } else {
                $unknown += ('m{0:00} {1}/{2}' -f $s.I, $s.C, $s.U)
            }
        }
        $out += [pscustomobject]@{ Row = $id; Walk = $w; Short = $short.Count; Moments = $ms.Count; Min = $cs[0]; Max = $cs[-1]; Median = $med
            Text = ('{0}: short coverage moments: {1} of {2} (coverage {3}..{4} px, median {5}){6}' -f $w, $short.Count, $ms.Count, $cs[0], $cs[-1], $med,
                $(if ($short.Count) { ' ' + ((@($unknown) + @($named)) -join ', ') } else { '' }))
            Unknown = $unknown; Differs = $differs }
    }
    return $out
}
function Add-ShortCoverage([string]$id) {
    if ($id -notin $ShortCoverageRows) { return }
    $r = $Results | Where-Object { $_.Test -eq $id } | Select-Object -Last 1
    if (-not $r) { return }
    $walks = @(Get-ShortCoverage $id $r.Report)
    if ($walks.Count -eq 0) { $r.Numbers += '; short coverage moments: no per-moment coverage lines in the report'; return }
    $r.Numbers += '; ' + (($walks | ForEach-Object { '{0} {1} of {2}' -f $_.Walk, $_.Short, $_.Moments }) -join ', ') + ' short coverage moments'
    foreach ($w in $walks) {
        $ShortCoverage.Add($w)
        Write-Host ("[run_tests]          {0}: {1}" -f $id, $w.Text) -ForegroundColor $(if (@($w.Unknown).Count -or @($w.Differs).Count) { 'Yellow' } else { 'Gray' })
        if (@($w.Unknown).Count) { $Notes.Add("$id, $($w.Walk): short coverage moment(s) not on the known list ($(@($w.Unknown) -join ', ')): to the lead with the run id $Stamp (EV1-N1's rule)") }
        if (@($w.Differs).Count) { $Notes.Add("$id`: a known view moment's coverage differs from its listed value ($(@($w.Differs) -join ', ')): to the lead with the run id $Stamp") }
    }
}

# Generic report parsing: the first summary-like line. Returns @{ Result; Line }.
function Read-Summary([string]$file) {
    if (-not $file) { return @{ Result = 'FAIL'; Line = 'no report written' } }
    $lines = Get-Content -LiteralPath $file -Encoding UTF8
    foreach ($l in $lines) {
        if ($l -match '(\d+) PASS, (\d+) FAIL') { return @{ Result = $(if ([int]$Matches[2] -eq 0) { 'PASS' } else { 'FAIL' }); Line = $l.Trim() } }
        if ($l -match '^RESULT: (PASS|FAIL)') { return @{ Result = $Matches[1]; Line = $l.Trim() } }
        if ($l -match '(\d+) passed, (\d+) failed') { return @{ Result = $(if ([int]$Matches[2] -eq 0) { 'PASS' } else { 'FAIL' }); Line = $l.Trim() } }
        if ($l -match 'RESULT \S+: (\d+) sets, (\d+) FAIL') { return @{ Result = $(if ([int]$Matches[2] -eq 0) { 'PASS' } else { 'FAIL' }); Line = $l.Trim() } }
        if ($l -match '(\d+) of (\d+) spec counts match') { return @{ Result = $(if ($Matches[1] -eq $Matches[2]) { 'PASS' } else { 'FAIL' }); Line = $l.Trim() } }
        if ($l -match '^test targets: (PASS|FAIL)') { return @{ Result = $Matches[1]; Line = $l.Trim() } }
        # CardResolveTest: FAIL when no card was read; WARN when parts are missing or a file did not load (the folder may
        # hold coordinates / autosaves)
        if ($l -match '^cards (\d+), resolved (\d+), missing (\d+)(?:, load failures (\d+))?') {
            $res = if ([int]$Matches[1] -eq 0) { 'FAIL' } elseif ([int]$Matches[3] -gt 0 -or ($Matches[4] -and [int]$Matches[4] -gt 0)) { 'WARN' } else { 'PASS' }
            return @{ Result = $res; Line = $l.Trim() }
        }
    }
    return @{ Result = 'FAIL'; Line = 'no summary line found' }
}

# Combines exit code and report summary.
function Judge($run, $sum) {
    if ($run.Code -ne 0) { return 'FAIL' }
    return $sum.Result
}

function Invoke-Simple([string]$id, [string]$method, [string[]]$a, [bool]$graphics, [string]$report, [bool]$noQuit = $false, [int]$timeoutMin = 90) {
    if (-not (Want $id)) { return }
    $r = Invoke-Unity $id $method $a $graphics $report $timeoutMin $noQuit
    $sum = Read-Summary $r.Report
    $res = Judge $r $sum
    $line = $sum.Line
    if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
    Add-Result $id $res $r.Minutes $line $r.Report
}

# ---- the thumbnail census for the ThumbGuardTest rows (v0.3 trial 2, package G; Phase 5.2 made it a diagnostic): the
# per-suite thumbnail guard step (the clothes / accessories / part censuses with --record-guard and Tools\texguard_repair.py
# before the clothes play rows) is gone - the catalog's texture check patches every bundle at its open (Phase 5.2,
# 6.6). The census of every Maker list's thumbnails stays as the expectation of the ThumbGuardTest
# rows that compare with it (ThumbGuardTest.census, ThumbGuardTest.play): Tools\survey\thumb_guard_census.py --lzma-ref
# <out>\thumbguard_all\lzma_ref.tsv --workers 6 (headers only, no --record-guard, nothing repaired; about 20 s) runs once per
# suite before the first of them; its defects.tsv / lzma_ref.tsv are their -census / -lzmaRef inputs.
$ThumbGuardAll = Join-Path $OutDir 'thumbguard_all'
$ThumbCensus = $null
function Invoke-ThumbCensus {
    if ($script:ThumbCensus) { return $script:ThumbCensus }
    $script:ThumbCensus = @{ Ok = $false; Text = '' }
    $mc = @(Get-ChildItem $CacheDir -Filter 'modlists-*.tsv' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1)
    if (-not $GameRoot -or $mc.Count -eq 0) { $script:ThumbCensus.Text = 'no hs2Root in Config\settings.local.json or no modlists-*.tsv in the cache folder (a zipmod scan writes it)'; return $script:ThumbCensus }
    Write-Host ("[run_tests] {0} {1,-26} thumb_guard_census.py --lzma-ref (the expectation of the ThumbGuardTest rows)" -f (Get-Date -Format 'HH:mm:ss'), 'ThumbCensus')
    $t = Invoke-Tool 'ThumbCensus' 'python' @('-I', (Join-Path $PSScriptRoot 'survey\thumb_guard_census.py'), '--hs2', $GameRoot, '--modcache', $mc[0].FullName,
        '--out', $ThumbGuardAll, '--lzma-ref', (Join-Path $ThumbGuardAll 'lzma_ref.tsv'), '--workers', '6') 10
    $c = @($t.Lines)
    $code = $t.Code
    $c | Out-File (Join-Path $OutDir 'ThumbCensus.console.txt') -Encoding utf8
    # the count lines ("<class>`t<first class>`t(<any class>)") of the classes that occur in this install
    $found = @($c | ForEach-Object { if ($_ -match "^(malformed bundle|mip < 1|block size|all)\t(\d+)\t") { "$($Matches[1]) $($Matches[2])" } }) -join ', '
    $script:ThumbCensus.Ok = ($code -eq 0) -and (Test-Path -LiteralPath (Join-Path $ThumbGuardAll 'defects.tsv'))
    $script:ThumbCensus.Text = if ($code -eq 0) { "census: $found" } else { "thumb_guard_census.py exit $code (ThumbCensus.console.txt)" }
    return $script:ThumbCensus
}

# A ThumbGuardTest row that compares with the census: the census first (once per suite); without its defects.tsv the test
# would skip the comparison, so the row FAILs instead.
function Invoke-ThumbGuardRow([string]$id, [string]$method, [string[]]$a, [bool]$graphics, [string]$report, [bool]$noQuit, [int]$timeoutMin) {
    $cen = Invoke-ThumbCensus
    if (-not $cen.Ok) { Add-Result $id 'FAIL' 0 "no thumbnail census of this suite: $($cen.Text)" $null; return }
    Invoke-Simple $id $method $a $graphics $report $noQuit $timeoutMin
    $last = $Results | Where-Object { $_.Test -eq $id } | Select-Object -Last 1
    if ($last) { $last.Numbers += "; $($cen.Text)" }
}

# ---- HeadlessBatch (Phase 5.2): the edit-mode headless rows of the selection run in one
# Unity process (Editor/HeadlessBatch.cs) when two or more are selected; each member keeps its own result line, minutes and
# report. Members: group headless, a method row (no -Run block) or a -Run row listed in $BatchRunRows, not -NoQuit (the play
# rows), not -OptIn, not in $BatchExclude. The batch runs where the first member's row is; a member that dies with the
# process is run alone; a member past its own limit is FAIL (exit 124) as alone; a process whose managed heap grew past
# HeadlessBatch's -recycleMB (2000 MB) ends with a recycle line and the batch continues in a fresh process. Hygiene
# (Editor/TestHygiene.cs) FAILs a member that leaves a GameObject, a callback, a registry entry or a switch behind (named
# in its line). -NoBatch: every member in its own process as before.
# Not members: LeakCheck (no Unity), ThumbGuardTest (alone as before), and the 11 Maker build rows, which slow down 1.3x as the
# 2nd member of a process and 2-3x by the 9th (native state that grows with each Maker build and only a process restart
# bounds; L0c of Phase 5.2). Phase 6.8: BakeTest runs alone too: it loads the test plugins RowProbe and Shapes, whose assemblies
# BridgeCoreTest's C37 has already loaded from its own folder in the same process, and an assembly of the same name cannot be
# loaded twice in one process (plugin.assemblyCollision; -Quick 20261108-0506: 330 / 6 in the batch, 396 / 0 alone). Phase 6.9: ScriptTest
# runs alone for the same reason (its JX3 loads the test plugin HistoryProbe, staged by BridgeCoreTest's C37 or by itself).
$BatchExclude = @('LeakCheck', 'ThumbGuardTest', 'MakerCoreTest', 'MakerUnitTest', 'MakerEditTest', 'MakerFaceTest', 'MakerBodyTest',
    'MakerHairTest', 'AssetRedirectTest', 'MakerClothesTest', 'MakerAccessoriesTest', 'MakerFileTest', 'MakerSchemaTest', 'BakeTest', 'ScriptTest')
# -Run rows whose Unity part can be a member: id -> @{ Method; Args; Report; Pre = the step the runner runs before the batch
# (returns an error text or $null); Alone = the row run on its own after the batch when Pre failed (Phase 5.4: a first run on an
# empty cache has no zipmod list cache before the batch, and the batch's first catalog writes it) }
$BatchRunRows = @{
    'LooseTextureTest' = @{ Method = 'LooseTextureTest.Run'; Args = @('-c2Stride', '10'); Report = 'Spike\out\maker\loose_texture_report.txt'; Pre = { Invoke-LooseCensus }
        Alone = { Invoke-LooseRow 'LooseTextureTest' @('-c2Stride', '10') } }
}
function Is-BatchMember($row) {
    if ($NoBatch -or $row.Group -ne 'headless' -or $row.NoQuit -or $row.OptIn -or $row.Id -in $BatchExclude) { return $false }
    if ($row.Run) { return $BatchRunRows.ContainsKey($row.Id) }
    return [bool]$row.Method
}
$BatchDone = $false
function Invoke-HeadlessBatch([object[]]$members) {
    $script:BatchDone = $true
    $dir = Join-Path $OutDir 'batch'
    New-Item -ItemType Directory -Force $dir | Out-Null
    $plan = Join-Path $dir 'plan.tsv'; $progress = Join-Path $dir 'batch_progress.tsv'
    $lines = @("# id`tmethod`treport`ttimeoutMin`toptions`targs...")
    $preFail = @{}
    foreach ($m in $members) {
        $method = $m.Method; $report = $m.Report; $margs = @($m.MethodArgs)
        if ($m.Run) {
            $b = $BatchRunRows[$m.Id]; $method = $b.Method; $report = $b.Report; $margs = @($b.Args)
            $err = & $b.Pre
            if ($err) { $preFail[$m.Id] = $err; continue }
        }
        # SceneModelTest leaves the appearance fuzz out while Mono.scene runs the default size beside it (LQ16)
        $opt = if ($m.Id -eq 'SceneModelTest' -and $MonoScene) { 'env=HS2N_APPEARANCE_FUZZ=off' } else { '-' }
        $lines += (@($m.Id, $method, $report, $m.TimeoutMin, $opt) + $margs) -join "`t"
    }
    [IO.File]::WriteAllLines($plan, [string[]]$lines, [Text.UTF8Encoding]::new($false))
    $t0 = Get-Date; $procs = 0; $recycles = 0; $alone = @(); $batchEnv = 0
    for ($attempt = 1; $attempt -le 12; $attempt++) {
        $procs++
        $console = Join-Path $OutDir "HeadlessBatch.$attempt.console.txt"
        # the process limit: never below the own limit of a member it still has to run (+ 10 min), so that limit stays reachable
        # inside the batch; each member stays bounded by HeadlessBatch's own watchdog
        $doneIds = @(Get-Content -LiteralPath $progress -Encoding UTF8 -ErrorAction SilentlyContinue | Where-Object { $_ -match "^(end|timeout)`t" } | ForEach-Object { ($_ -split "`t")[1] })
        $left = @($members | Where-Object { -not $preFail.ContainsKey($_.Id) -and $_.Id -notin $doneIds })
        $maxLeft = if ($left.Count) { [int](($left | Measure-Object -Property TimeoutMin -Maximum).Maximum) } else { 0 }
        $procLimit = [Math]::Max($BatchTimeoutMin, $maxLeft + 10)
        Write-Host ("[run_tests] {0} {1,-26} HeadlessBatch.Run ({2} members, process {3}, limit {4} min)" -f (Get-Date -Format 'HH:mm:ss'), 'HeadlessBatch', ($lines.Count - 1), $attempt, $procLimit)
        & $Batch -Method 'HeadlessBatch.Run' -MethodArgs @('-plan', $plan, '-out', $dir, '-resume', $progress) -NoGraphics -TimeoutMin $procLimit `
            -LogName "suite_${Stamp}_HeadlessBatch_$attempt" -Tail 15 -SkipOfflineCompile -StallMin 0 *>&1 | Out-File -FilePath $console -Encoding utf8
        $batchCode = $LASTEXITCODE
        Register-JobExit $batchCode "HeadlessBatch.$attempt"
        if ($batchCode -ne 0 -and (Select-String -LiteralPath $console -Pattern 'error CS\d+' -Quiet)) { $script:CompileFailed = $true; break }
        $pl = @(Get-Content -LiteralPath $progress -Encoding UTF8 -ErrorAction SilentlyContinue)
        # an environment exit before any member began (the licence, a lock or free-RAM wait): no member ran; their lines say so (below)
        if ($EnvExitClass.ContainsKey($batchCode) -and -not ($pl | Where-Object { $_ -like "begin`t*" })) { $batchEnv = $batchCode; break }
        if ($pl | Where-Object { $_ -like "done`t*" }) { break }
        $last = @($pl | Select-Object -Last 1) -join ''
        if ($last -like "recycle`t*") { $recycles++; continue }
        # the member that was running when the process ended (begun, never ended): run alone, recorded as its end line
        $ended = @($pl | Where-Object { $_ -match "^(end|timeout)`t" } | ForEach-Object { ($_ -split "`t")[1] })
        $dead = @($pl | Where-Object { $_ -match "^begin`t" } | ForEach-Object { ($_ -split "`t")[1] } | Where-Object { $_ -notin $ended })
        foreach ($d in $dead) {
            $m = $members | Where-Object { $_.Id -eq $d } | Select-Object -First 1
            $method = if ($m.Run) { $BatchRunRows[$m.Id].Method } else { $m.Method }
            $report = if ($m.Run) { $BatchRunRows[$m.Id].Report } else { $m.Report }
            $margs = if ($m.Run) { @($BatchRunRows[$m.Id].Args) } else { @($m.MethodArgs) }
            $keepFuzz = $env:HS2N_APPEARANCE_FUZZ
            if ($d -eq 'SceneModelTest' -and $MonoScene) { $env:HS2N_APPEARANCE_FUZZ = 'off' }
            try { $r = Invoke-Unity $d $method $margs $false $report $m.TimeoutMin $false }
            finally { if ($null -eq $keepFuzz) { Remove-Item Env:HS2N_APPEARANCE_FUZZ -ErrorAction SilentlyContinue } else { $env:HS2N_APPEARANCE_FUZZ = $keepFuzz } }
            $alone += $d
            Add-Content -LiteralPath $progress -Encoding utf8 -Value ("end`t{0}`t{1}`t{2}`t{3}`t-`tdied with the batch process; run alone" -f $d, $r.Code,
                ($r.Minutes * 60).ToString('F1', [Globalization.CultureInfo]::InvariantCulture), $(if ($r.Report) { 'ALONE:' + $r.Report } else { '-' }))
        }
        if ($dead.Count -eq 0 -and $last -notlike "timeout`t*") { $Notes.Add("HeadlessBatch: process $attempt ended without done, recycle or a dead member (see HeadlessBatch.$attempt.console.txt)"); break }
    }
    # one result line per member, in the runner's order
    $ends = @{}
    foreach ($l in @(Get-Content -LiteralPath $progress -Encoding UTF8 -ErrorAction SilentlyContinue)) {
        $f = $l -split "`t"
        if ($f[0] -eq 'end') { $ends[$f[1]] = $f } elseif ($f[0] -eq 'timeout') { $ends[$f[1]] = @('timeout', $f[1], '124', $f[2], '-', 'ok', 'own time limit passed') }
    }
    foreach ($m in $members) {
        if ($preFail.ContainsKey($m.Id)) {
            # its step before the batch failed: run the row alone now when it has a way to (its step runs again first), else FAIL
            $alone1 = $BatchRunRows[$m.Id].Alone
            if ($alone1) {
                $Notes.Add("$($m.Id): its step before the batch failed ($($preFail[$m.Id])); run alone after the batch")
                & $alone1
            } else { Add-Result $m.Id 'FAIL' 0 $preFail[$m.Id] $null }
            continue
        }
        $e = $ends[$m.Id]
        if (-not $e -and $batchEnv) { Add-Result $m.Id 'NOT RUN' 0 "not run: environment - the batch process exited $batchEnv ($($EnvExitClass[$batchEnv])) before its first member" $null; continue }
        if (-not $e) { Add-Result $m.Id 'FAIL' 0 'not run: the batch ended before this member' $null; continue }
        $code = [int]$e[2]; $min = [double]::Parse($e[3], [Globalization.CultureInfo]::InvariantCulture) / 60
        $rep = if ($e[4] -like 'ALONE:*') { $e[4].Substring(6) } elseif ($e[4] -ne '-') { Join-Path $dir $e[4] } else { $null }
        if ($rep -and $e[4] -notlike 'ALONE:*') { $copy = Join-Path $OutDir $e[4]; Copy-Item -LiteralPath $rep -Destination $copy -Force; $rep = $copy }
        $sum = Read-Summary $rep
        $res = Judge @{ Code = $code } $sum
        $line = $sum.Line; if ($code -ne 0) { $line = "exit $code; $line" }
        if ($e[5] -like 'FAIL*') { $res = 'FAIL'; $line += "; hygiene $($e[5])" }
        if ($e.Count -ge 7 -and $e[6] -like '*run alone*') { $line += '; run alone (the batch process died in it)' }
        if ($m.Id -eq 'SceneModelTest' -and $MonoScene) { $line += '; appearance fuzz off (Mono.scene runs it at 2,000 x 200)' }
        Add-Result $m.Id $res $min $line $rep
    }
    $Notes.Add(("HeadlessBatch: {0} members in {1} process(es) ({2} recycles), wall {3:N1} min{4}" -f $members.Count, $procs, $recycles,
        ((Get-Date) - $t0).TotalMinutes, $(if ($alone.Count) { "; run alone after the process died: $($alone -join ', ')" } else { '' })))
}

# LooseTextureTest's census step (Phase 4.2 package L, GB10): Tools/survey/loose_png_census.py (a few seconds once cached)
# writes Cache/survey/loose_png/refs.tsv, the reference list the test checks the catalog against. Returns an error text or $null.
function Invoke-LooseCensus {
    $mc = @(Get-ChildItem $CacheDir -Filter 'modlists-*.tsv' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1)
    if (-not $GameRoot -or $mc.Count -eq 0) { return 'no hs2Root in Config\settings.local.json or no modlists-*.tsv in the cache folder (a zipmod scan writes it)' }
    # --cache (Phase 7.4a): the census keeps its result in its out folder and answers from it while its key holds (the script, the census modules,
    # the modlists file's stamp, the install's list files); a cold file cache cost 5.9 and 6.6 min of a -Quick. Its last line says cached or computed.
    $t = Invoke-Tool 'LooseTextureTest.census' 'python' @('-I', (Join-Path $PSScriptRoot 'survey\loose_png_census.py'), '--hs2', $GameRoot, '--modcache', $mc[0].FullName,
        '--out', (Join-Path $Project 'Cache\survey\loose_png'), '--cache') 20
    $out = @($t.Lines)
    $code = $t.Code
    $out | Out-File (Join-Path $OutDir 'LooseTextureTest.census.console.txt') -Encoding utf8
    $how = @($out | Where-Object { $_ -match '^\[loose_png_census\] (cached|computed)' } | Select-Object -Last 1) -join ''
    if ($how) { $Notes.Add('LooseTextureTest census: ' + ($how -replace '^\[loose_png_census\] ', '')) }
    if ($code -ne 0) { return "loose_png_census.py exit $code" }
    return $null
}

# ---- CardImportTest report parsing
function Read-Import([string]$file) {
    $o = [ordered]@{ cards = 0; ok = 0; failed = 0; nonCards = 0; crashes = 0; skipped = 0; males = 0; mipAsserts = 0; guard = 0; otherErrors = 0
        stepErrors = 0; nonFinite = 0; setupFail = 0; stages = 0; stepsRun = 0; stageExceptions = 0; nonFiniteValues = 0; motionLines = 0
        shaders = @{}; guardCards = [System.Collections.Generic.List[string]]::new(); failLines = @() }
    if (-not $file) { return $o }
    $lines = Get-Content -LiteralPath $file -Encoding UTF8
    $inShaders = $false; $card = $null; $inSummary = $false
    foreach ($l in $lines) {
        if ($l -eq 'summary') { $inSummary = $true; continue }
        if ($inSummary) {
            if ($l -match '^  cards\s+(\d+)$') { $o.cards = [int]$Matches[1] }
            elseif ($l -match '^  ok\s+(\d+)$') { $o.ok = [int]$Matches[1] }
            elseif ($l -match '^  male cards \(sex 0, male path\)\s+(\d+)') { $o.males = [int]$Matches[1] }
            elseif ($l -match '^  failed\s+(\d+)$') { $o.failed = [int]$Matches[1] }
            elseif ($l -match '^    (.+?)\s+(\d+)$') {
                $cls = $Matches[1].Trim(); $cnt = [int]$Matches[2]   # (later -match / -like calls overwrite $Matches)
                $o.failLines += "$cls x$cnt"
                if ($cls -like 'card load: *' -and $cls -notlike '*HS2/AIS chara payload*') { $o.nonCards += $cnt }
                if ($cls -like 'native crash (skipped)*') { $o.skipped += $cnt }
            }
            elseif ($l -match '^  cards with texture mip assertions\s+(\d+)') { $o.mipAsserts = [int]$Matches[1] }
            elseif ($l -match '^  cards with the texture guard engaged\s+(\d+)') { $o.guard = [int]$Matches[1] }
            elseif ($l -match '^  cards with other logged errors\s+(\d+)') { $o.otherErrors = [int]$Matches[1] }
            elseif ($l -match '^  cards with motion setup failures\s+(\d+)') { $o.setupFail = [int]$Matches[1] }
            elseif ($l -match '^  cards with motion step errors\s+(\d+)') { $o.stepErrors = [int]$Matches[1] }
            elseif ($l -match '^  cards with non-finite bones\s+(\d+)') { $o.nonFinite = [int]$Matches[1] }
            elseif ($l -match '^  motion stages attached \(total\)\s+(\d+)') { $o.stages = [int]$Matches[1] }
            elseif ($l -match '^  motion steps run \(total\)\s+(\d+)') { $o.stepsRun = [long]$Matches[1] }
            elseif ($l -match '^  motion stage exceptions \(total\)\s+(\d+)') { $o.stageExceptions = [long]$Matches[1] }
            elseif ($l -match '^  non-finite values \(total\)\s+(\d+)') { $o.nonFiniteValues = [long]$Matches[1] }
        }
        if ($l -like '   motion: *') { $o.motionLines++ }
        if ($l -like 'shaders without a fitted URP replacement*') { $inShaders = $true; $inSummary = $false; continue }
        if ($inShaders) {
            if ($l.Trim() -eq '') { $inShaders = $false; continue }
            if ($l -match '^  (.+?)\s+(\d+)\s+(\d+)$') { $o.shaders[$Matches[1]] = @([int]$Matches[2], [int]$Matches[3]) }
            continue
        }
        if ($l -match '^== (.+?)  (\d+ ms|-  FAILED)') { $card = $Matches[1] }
        if ($card -and $l -like '*MISSING content texture.badmip*' -and -not $o.guardCards.Contains($card)) { $o.guardCards.Add($card) }
    }
    return $o
}

function Merge-Import($a, $b) {
    foreach ($k in 'cards', 'ok', 'failed', 'nonCards', 'crashes', 'skipped', 'males', 'mipAsserts', 'guard', 'otherErrors', 'stepErrors', 'nonFinite', 'setupFail',
                   'stages', 'stepsRun', 'stageExceptions', 'nonFiniteValues', 'motionLines') { $a[$k] += $b[$k] }
    foreach ($kv in $b.shaders.GetEnumerator()) {
        if ($a.shaders.ContainsKey($kv.Key)) { $a.shaders[$kv.Key] = @(($a.shaders[$kv.Key][0] + $kv.Value[0]), ($a.shaders[$kv.Key][1] + $kv.Value[1])) }
        else { $a.shaders[$kv.Key] = $kv.Value }
    }
    foreach ($c in $b.guardCards) { if (-not $a.guardCards.Contains($c)) { $a.guardCards.Add($c) } }
    $a.failLines += $b.failLines
    return $a
}

function Judge-Import($o, [int]$code) {
    $real = $o.failed - $o.nonCards - $o.crashes - $o.skipped
    $vChara = @($o.shaders.Keys | Where-Object { $VanillaShaders[$_] -eq 'chara' })
    $vStudio = @($o.shaders.Keys | Where-Object { $VanillaShaders[$_] -eq 'studio' })
    $res = 'PASS'
    if ($code -ne 0 -or $real -gt 0 -or $o.crashes -gt 0 -or $o.stepErrors -gt 0 -or $o.nonFinite -gt 0 -or $o.setupFail -gt 0 -or $o.stageExceptions -gt 0 -or
        $o.nonFiniteValues -gt 0 -or $vChara.Count -gt 0 -or $o.cards -eq 0) { $res = 'FAIL' }
    elseif ($o.skipped -gt 0 -or $o.mipAsserts -gt 0 -or $vStudio.Count -gt 0) { $res = 'WARN' }
    $txt = "cards $($o.cards), ok $($o.ok), failed $($o.failed) (non-character files $($o.nonCards), native crashes $($o.crashes), skipped by list $($o.skipped)), " +
           "guard engaged $($o.guard), mip asserts $($o.mipAsserts), step errors $($o.stepErrors), non-finite $($o.nonFinite), " +
           "motion: $($o.motionLines) cards, stages $($o.stages), steps $($o.stepsRun), stage exceptions $($o.stageExceptions), non-finite values $($o.nonFiniteValues), " +
           "unfitted shaders $($o.shaders.Count) (vanilla chara $($vChara.Count), vanilla studio/map $($vStudio.Count), mod $($o.shaders.Count - $vChara.Count - $vStudio.Count))"
    return @{ Result = $res; Text = $txt }
}

# Ordered card list as CardImportTest sees it (recursive *.png, '/' separators, ordinal order).
function Get-CardList([string]$dir) {
    $l = [System.Collections.Generic.List[string]]::new()
    foreach ($f in Get-ChildItem -LiteralPath $dir -Recurse -File -Filter '*.png') {
        if ($f.Extension -ne '.png') { continue }
        $l.Add($f.FullName.Substring($dir.Length).TrimStart('\', '/').Replace('\', '/'))
    }
    $l.Sort([System.StringComparer]::Ordinal)
    return , $l
}

function Write-Lines([string]$path, $lines) { [IO.File]::WriteAllLines($path, [string[]]@($lines), [Text.UTF8Encoding]::new($false)) }

# CardImportTest over a card directory; graphics runs resume after a native crash. (The row's selection decides; the row
# AllCards.render calls it twice with its own result ids.) A render run compiles its shader variants before their first draw
# (-syncShaders, Editor/BatchShaderCompile.cs).
function Invoke-CardImport([string]$id, [string]$sexRel, [bool]$render, [string[]]$extra = @()) {
    if (-not $GameRoot) { Add-Result $id 'FAIL' 0 'no game root (Config\settings.local.json)' $null; return }
    $dir = Join-Path $GameRoot ("UserData\" + $sexRel.Replace('/', '\'))
    $all = Get-CardList $dir
    $list = $null
    if ($CardList) {
        $want = [System.Collections.Generic.HashSet[string]]::new([string[]]@(Get-Content -LiteralPath $CardList -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ }), [System.StringComparer]::Ordinal)
        $all = [System.Collections.Generic.List[string]]@($all | Where-Object { $want.Contains($_) })
        $list = Join-Path $OutDir "$id.cards.txt"
        Write-Lines $list $all
    }
    $skipRel = @($Targets.skip | Where-Object { $_ -like "$sexRel/*" } | ForEach-Object { $_.Substring($sexRel.Length + 1) })
    $skipFile = Join-Path $OutDir "$id.skip.txt"
    Write-Lines $skipFile $skipRel
    $baseArgs = @('-cards', $dir, '-skip', $skipFile)
    $baseArgs += $(if ($render) { @('-render', '-syncShaders') } else { @('-step', '30') })
    $baseArgs += $extra
    $baseArgs += $ImportArgs
    $total = $null; $minutes = 0.0; $crashed = [System.Collections.Generic.List[string]]::new(); $lastCode = 0
    $part = 0
    # the card in progress (CardImportTest writes it before each card); one left by an earlier run names no card of this run
    $cur = Join-Path $SpikeOut 'chara\import_current.txt'
    Remove-Item -LiteralPath $cur -Force -ErrorAction SilentlyContinue
    while ($true) {
        $part++
        $a = $baseArgs
        if ($list) { $a += @('-list', $list) }
        $r = Invoke-Unity "$id.part$part" 'CardImportTest.Run' $a $render 'Spike\out\chara\import_report.txt' $(if ($render) { $RenderTimeoutMin } else { 90 })
        $minutes += $r.Minutes; $lastCode = $r.Code
        $o = Read-Import $r.Report
        $total = if ($total) { Merge-Import $total $o } else { $o }
        if ($r.Code -eq 0 -or -not $render -or -not (Test-Path $cur) -or $part -ge 25) { break }
        # native crash: count the card, skip it and resume with the cards after it
        $c = (Get-Content -LiteralPath $cur -Encoding UTF8 | Select-Object -First 1).Trim()
        Remove-Item -LiteralPath $cur -Force
        $crashed.Add("$sexRel/$c")
        $total.cards += 1; $total.failed += 1; $total.crashes += 1
        $total.failLines += "native crash: $c"
        Write-Lines $skipFile (@(Get-Content -LiteralPath $skipFile -Encoding UTF8) + $c)
        $idx = $all.IndexOf($c)
        $rest = if ($idx -ge 0) { $all.GetRange($idx + 1, $all.Count - $idx - 1) } else { @() }
        if ($rest.Count -eq 0) { $lastCode = 0; break }
        $list = Join-Path $OutDir "$id.remaining$part.txt"
        Write-Lines $list $rest
        $lastCode = 0
    }
    $j = Judge-Import $total $lastCode
    $txt = $j.Text
    if ($crashed.Count -gt 0) { $txt += "; crashed: " + ($crashed -join ', '); $Notes.Add("$id crashed on: " + ($crashed -join ', ')) }
    $Results.Add([pscustomobject]@{ Test = $id; Result = $j.Result; Minutes = $minutes; Numbers = $txt; Report = $null; Import = $total })
    $color = switch ($j.Result) { 'PASS' { 'Green' } 'WARN' { 'Yellow' } default { 'Red' } }
    Write-Host ("[run_tests]          {0,-26} {1} ({2:N1} min) {3}" -f $id, $j.Result, $minutes, $txt) -ForegroundColor $color
}

# ------------------------------------------------------------------ player helpers (Phase 2.5)
# Built players run as separate processes, started directly (no Unity mutex is needed, but one at a time), with the
# project's settings and cache given absolutely (in a player relative paths resolve against the player folder, and an
# empty cache means a cold zipmod scan of minutes). Outputs under Spike\out\player\. Ports: 17397 (-bridgeAccept), 17399
# (player_checks.py), 17394 (plugin_player_check.py); 17398 is the Editor play test's, 17322 the interactive default, 17321
# HS2's bridge.
$PlayerOut = Join-Path $SpikeOut 'player'
$AppDirFull = if ([IO.Path]::IsPathRooted($AppDir)) { $AppDir } else { Join-Path $Project $AppDir }
$AppExe = Join-Path $AppDirFull 'HS2Next.exe'
$AppDevDirFull = if ([IO.Path]::IsPathRooted($AppDevDir)) { $AppDevDir } else { Join-Path $Project $AppDevDir }
$AppDevExe = Join-Path $AppDevDirFull 'HS2Next.exe'
$SmokeExe = Join-Path $Project 'Builds\Smoke\HS2Next.exe'
$PlayerCache = $CacheDir

function Quote-Arg([string]$a) { if ($a -match '[\s"]') { '"' + ($a -replace '"', '\"') + '"' } else { $a } }

# Waits until $gb of physical memory is free (a player may run beside another agent's Unity or player); $false after $maxMin.
function Wait-FreeRam([double]$gb = 8, [int]$maxMin = 30) {
    $t0 = Get-Date
    while ($true) {
        $free = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
        if ($free -ge $gb) { return $true }
        if (((Get-Date) - $t0).TotalMinutes -ge $maxMin) { return $false }
        Write-Host ("[run_tests] free RAM {0:N1} GB < {1} GB, waiting" -f $free, $gb)
        Start-Sleep -Seconds 20
    }
}

# Starts $exe with $argv (quoted where needed) and waits up to $timeoutMin; on a timeout stops that process and its children
# by PID (taskkill /T; never by name). stdout / stderr go to <test id>.console.txt. Returns @{ Code (124 = timeout); Minutes; Console; Start }.
# $gameGate (Phase 5.3, the bare-exe rows): while the process runs, a process of the game gate (Tools\session_gate.json) stops it
# by PID (tree) and the result is Code 3 ("aborted by the game gate").
function Invoke-Process([string]$id, [string]$exe, [string[]]$argv, [int]$timeoutMin, [bool]$lock = $true, [bool]$gameGate = $false) {
    $safe = $id -replace '[^A-Za-z0-9_.-]', '_'
    $console = Join-Path $OutDir "$safe.console.txt"
    $errFile = Join-Path $OutDir "$safe.stderr.txt"
    Write-Host ("[run_tests] {0} {1,-26} {2} {3}" -f (Get-Date -Format 'HH:mm:ss'), $id, $exe, ($argv -join ' '))
    $t0 = Get-Date
    # a player run takes the GPU lock (-GpuLock) unless its script takes the lock itself ($lock false); exit 126 = held too long
    $locked = $false
    if ($lock -and $GpuLock) {
        if (-not (Enter-GpuLock $id $timeoutMin)) {
            "$(if ($LockError) { $LockError } else { "the GPU lock ($GpuLock$(if ($InputLock) { " / $InputLock" })) stayed held for $LockWaitMin min" }): the run did not start" | Out-File -FilePath $console -Encoding utf8
            return @{ Code = 126; Minutes = ((Get-Date) - $t0).TotalMinutes; Console = $console; Start = $t0 }
        }
        $locked = $true
    }
    try {
        $p = Start-Process -FilePath $exe -ArgumentList ((@($argv | ForEach-Object { Quote-Arg $_ })) -join ' ') -WorkingDirectory $Project -PassThru -NoNewWindow `
            -RedirectStandardOutput $console -RedirectStandardError $errFile
        $null = $p.Handle   # keeps the exit code readable after the exit
        $code = 124
        $exited = $false
        if ($gameGate) {
            $deadline = (Get-Date).AddMinutes($timeoutMin)
            while ((Get-Date) -lt $deadline) {
                if ($p.WaitForExit(10000)) { $exited = $true; break }
                $g = Get-GameRunning
                if ($g.Count) {
                    Write-Host "[run_tests] $id`: the game gate ($($g -join ', ')): stopping pid $($p.Id) and its children" -ForegroundColor Yellow
                    & taskkill.exe /PID $p.Id /T /F 2>&1 | Out-Null
                    $null = $p.WaitForExit(30000)
                    $code = 3
                    break
                }
            }
        } else { $exited = $p.WaitForExit([int]($timeoutMin * 60000)) }
        if ($exited) { $code = $p.ExitCode }
        elseif ($code -eq 3) { }
        else {
            Write-Host "[run_tests] $id`: no exit within $timeoutMin min, stopping pid $($p.Id) and its children" -ForegroundColor Red
            & taskkill.exe /PID $p.Id /T /F 2>&1 | Out-Null
            $null = $p.WaitForExit(30000)
        }
    } finally { if ($locked) { Exit-GpuLock } }
    if ((Test-Path $errFile) -and (Get-Item $errFile).Length -gt 0) { Add-Content -LiteralPath $console -Value (Get-Content -LiteralPath $errFile) }
    Remove-Item -LiteralPath $errFile -ErrorAction SilentlyContinue
    return @{ Code = $code; Minutes = ((Get-Date) - $t0).TotalMinutes; Console = $console; Start = $t0 }
}

# Bounds the runner's own short helpers (the python censuses, scans and checks): starts $exe with $argv in the project folder
# and waits up to $timeoutMin; on a timeout stops that process and its children by PID (taskkill /T) and the code is 124.
# No GPU lock, no game gate. Returns @{ Code; Lines (stdout then stderr, decoded as the console decodes a pipeline);
# Out (stdout only) }; a stop adds a last line to Lines.
function Invoke-Tool([string]$name, [string]$exe, [string[]]$argv, [int]$timeoutMin) {
    $safe = $name -replace '[^A-Za-z0-9_.-]', '_'
    $outFile = Join-Path $OutDir "$safe.tool.out.txt"
    $errFile = Join-Path $OutDir "$safe.tool.err.txt"
    # a quoted argument's trailing backslashes are doubled, so they do not escape the closing quote
    $argLine = (@($argv | ForEach-Object { $q = Quote-Arg $_; if ($q.StartsWith('"')) { $q -replace '(\\+)"$', '$1$1"' } else { $q } })) -join ' '
    $p = Start-Process -FilePath $exe -ArgumentList $argLine -WorkingDirectory $Project -PassThru -NoNewWindow `
        -RedirectStandardOutput $outFile -RedirectStandardError $errFile
    $null = $p.Handle   # keeps the exit code readable after the exit
    if ($p.WaitForExit([int]($timeoutMin * 60000))) { $code = $p.ExitCode }
    else {
        Write-Host "[run_tests] ${name}: no exit within $timeoutMin min, stopping pid $($p.Id) and its children" -ForegroundColor Red
        & taskkill.exe /PID $p.Id /T /F 2>&1 | Out-Null
        $null = $p.WaitForExit(30000)
        $code = 124
    }
    $enc = [Console]::OutputEncoding
    $out = if (Test-Path -LiteralPath $outFile) { @([IO.File]::ReadAllLines($outFile, $enc)) } else { @() }
    $err = if (Test-Path -LiteralPath $errFile) { @([IO.File]::ReadAllLines($errFile, $enc)) } else { @() }
    $lines = @($out) + @($err)
    if ($code -eq 124) { $lines += "[run_tests] $name stopped after $timeoutMin min (exit 124)" }
    Remove-Item -LiteralPath $outFile, $errFile -ErrorAction SilentlyContinue
    return @{ Code = $code; Lines = [string[]]$lines; Out = [string[]]$out }
}

# Copies a player's report next to the summary; returns the copy, or $null when the report is absent or older than $since
# (a report left by an earlier run).
function Copy-PlayerReport([string]$id, [string]$file, [datetime]$since = [datetime]::MinValue) {
    if (-not (Test-Path $file) -or ($since -gt [datetime]::MinValue -and (Get-Item -LiteralPath $file).LastWriteTime -lt $since.AddSeconds(-5))) { return $null }
    $copied = Join-Path $OutDir ("{0}__{1}" -f ($id -replace '[^A-Za-z0-9_.-]', '_'), (Split-Path -Leaf $file))
    Copy-Item -LiteralPath $file -Destination $copied -Force
    return $copied
}

# A player build through unity_batch (PlayerBuild.Build / BuildApp): FAIL on a non-zero exit or a FAIL report (failed build or
# packed-asset check); WARN when the build left tracked files of the project modified (the URP assets, the scenes, the shader set).
# $app (the app player, Phase 5.4): also FAIL when the shader programs after URP stripping exceed $ProgramCap (
# the last accepted count x 1.05; 19,438 with the four emission combinations of URP/Lit in the shader set)
# or when the full-file binary scan of the build (Tools\dist\binary_scan.py --all-files: a path, the project folder or a private
# token in an assembly built here or in a data file, a vendor file over its baseline) does not pass.
$ProgramCap = 20410
# The limit of a player build: 1-2 min with the project's shader cache, far longer in a fresh clone, whose first build compiles
# every shader variant (Phase 5.4: the test checkout's first app build had 110 of the shaders after 17 min).
$PlayerBuildTimeoutMin = 120
function Invoke-PlayerBuild([string]$id, [string]$method, [string]$report, [bool]$app = $false, [string[]]$margs = @()) {
    $r = Invoke-Unity $id $method $margs $true $report $PlayerBuildTimeoutMin
    $res = 'FAIL'; $txt = "exit $($r.Code); no report"
    if ($r.Report) {
        $lines = Get-Content -LiteralPath $r.Report -Encoding UTF8
        $ok = ($lines | Select-Object -First 1) -eq 'RESULT: PASS'
        $build = @($lines | Where-Object { $_ -match '^result ' } | Select-Object -First 1) -join ''
        $packed = @($lines | Where-Object { $_ -match '^packed-asset check: ' } | Select-Object -First 1) -join ''
        $fails = @($lines | Where-Object { $_ -like 'FAIL *' })
        $res = if ($r.Code -eq 0 -and $ok) { 'PASS' } else { 'FAIL' }
        $txt = "exit $($r.Code); $($lines[0]); $build; $packed" + $(if ($fails.Count) { '; ' + ($fails -join '; ') } else { '' })
        # Phase 5.3 (DP1, DP4, the program counts per API): the build.json line, the player settings line, the programs
        $dp = @($lines | Where-Object { $_ -match '^(build file |player: |shader programs: |shader programs for compiler platform )' } | ForEach-Object { $_.Trim() })
        if ($dp.Count) { $txt += '; ' + ($dp -join '; ') }
        # Phase 7.1 (ED1): the Burst AOT lines - the setting, a locked step folder cleared, the library and its targets (or its absence)
        $bl = @($lines | Where-Object { $_ -match '^burst: (AOT |step folders cleared|library |no library)' } | ForEach-Object { $_.Trim() })
        if ($bl.Count) { $txt += '; ' + ($bl -join '; ') }
        if ($app -and $res -eq 'PASS') {
            $pl = @($lines | Where-Object { $_ -match '^shader programs: .*-> (\d+) after scriptable' } | Select-Object -First 1) -join ''
            if ($pl -match '-> (\d+) after scriptable') {
                $n = [int]$Matches[1]
                if ($n -gt $ProgramCap) { $res = 'FAIL'; $txt += "; FAIL programs $n over the cap $ProgramCap" } else { $txt += "; programs $n within the cap $ProgramCap" }
            } else { $res = 'FAIL'; $txt += '; FAIL no shader program count in the report' }
        }
    }
    if ($app -and $res -eq 'PASS') {
        $scanOut = Join-Path $OutDir 'PlayerBuild.app__binary_scan.txt'
        $t = Invoke-Tool 'PlayerBuild.app.binary_scan' 'python' @('-I', (Join-Path $PSScriptRoot 'dist\binary_scan.py'), '--tree', $AppDirFull, '--all-files', '--out', $scanOut) 15
        $scan = @($t.Lines)
        $sc = $t.Code
        $sl = @($scan | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -First 1) -join ''
        $txt += "; binary scan --all-files exit ${sc}: $(if ($sl) { $sl } else { 'no SUMMARY line' })"
        if ($sc -ne 0) { $res = 'FAIL' }
    }
    $dirty = @()
    if ($res -eq 'PASS' -and (Get-Command git -ErrorAction SilentlyContinue)) {
        $dirty = @(& git -C $Project status --porcelain -- 'Assets/HS2Next/Settings' 'Assets/HS2Next/Settings/Measure/MeasureURP.asset' 'Assets/UniversalRenderPipelineGlobalSettings.asset' `
            'Assets/DefaultVolumeProfile.asset' 'Assets/HS2Next/Scenes' 'Assets/HS2Next/Resources/HS2NextShaders.shadervariants' 2>$null)
        if ($dirty.Count -gt 0) { $res = 'WARN'; $txt += "; the build left tracked files modified: " + (($dirty | ForEach-Object { $_.Trim() }) -join ', ') }
    }
    Add-Result $id $res $r.Minutes $txt $r.Report
    return $res
}

# ------------------------------------------------------------------ the row table
# Area tags (README_tests.md "Areas"). A new area is one more name here; a new row is one Row line in its group's place:
#   Row '<id>' <headless|graphics|player|full> '<area,area>' '<Class>.Run' @(<args>) '<report under the project>' [-Graphics] [-NoQuit] [-TimeoutMin N]
# (graphics: on for the graphics group, -Graphics elsewhere) or, for a row with its own logic, Row '<id>' <group> '<areas>' -Run { ... }.
# -DevInputs '<path>,<path>' (Phase 5.4): what the row reads that only the developer's machine has - the test targets
# (Tools/targets.json), recorded game measurements (Tools/compare_*.json, Cache/compare, Cache/shapemeasure/<set>_samples.csv / _bones.csv), the S1 baselines
# (Cache/maker/baseline) and census texts of Tools/survey. The -Quick rows' declarations were measured: a -Quick of the exported
# tree without these files, then with only targets.json. A row that only skips a part without
# its input (an internal WARN line: ItemTest M2 / M5, ItemMotionTest N1, RouteTest R3 / R12, BridgeCoreTest C5 / C15 / C35)
# declares nothing and runs.
$AreaTags = [ordered]@{
    'infra'        = 'the test machinery: targets, runner, game paths'
    'content'      = 'catalog, zipmod and Studio lists, content ids, card extension data'
    'save'         = 'save format: containers, documents, JSON layer'
    'import'       = 'HS2 card / coordinate import and building from documents'
    'scene'        = 'scene model and scene runtime'
    'pose'         = 'pose files, FK writer, pose import'
    'motion'       = 'motion stages: animation, look, expression, dynamic bones, joint correction'
    'chara-build'  = 'character assembly (headless builds, shape maps)'
    'chara-render' = 'character rendering (graphics runs with characters)'
    'cards-full'   = 'the all-card rows (-Full only)'
    'items'        = 'Studio items: appearance, motion, item commands'
    'maps'         = 'Studio maps (Phase 3.2)'
    'effects'      = 'Studio lights, cameras, screen effects, sky, ambient, sound frame (Phase 3.3)'
    'shaders'      = 'fitted URP shaders and the shader mapping'
    'bridge'       = 'automation bridge, app core commands, acceptance'
    'player'       = 'built players'
    'compare'      = 'HS2 comparisons (recorded dumps, game measurements)'
    'ui'           = 'the Studio UI, its operations layer and the character state realization (Phase 3.5)'
    'capture'      = 'screenshots, the pixel cap, background / frame images (Phase 3.6)'
    'routes'       = 'routes, the scene clock and the global pause (Phase 3.6)'
    'maker'        = 'the Maker core: character snapshots, baselines, edit units, lists (Phase 4.0)'
    'publication'  = 'the publication guard: export manifest, leak check, the binary scan of the builds'
    'plugins'      = 'the plugin loader, the plugin Api, the sample sequencer and the test plugins (Phase 5.1)'
    'setup'        = 'first run, settings, data roots and migration, the distribution package and the bare exe (Phase 5.3)'
    'api'          = 'the frozen public contract: the Api assemblies, the command surface, the plugin manifest schema (Tools/api)'
    'timeline'     = 'Timeline, runtime overrides and frame recording (Phase 6.2)'
    'advancedPose' = 'advanced pose: bone corrections, jiggle values, blend-shape overrides, their tab and handles (Phase 6.3)'
    'materials'    = 'material edits: the arrays of characters, items and the map, textures, shaders, the Materials view, hair bone adjustments (Phase 6.4)'
    'constraints'  = 'constraints: the list, the ordered motion pass, driven bones, the override paths of bones and IK targets, the panel and section (Phase 6.5)'
    'wet'          = 'wet and stains: the block, the rig, the composite and the film, drops, puddles and their mirrors, the commands and the panel (Phase 6.6)'
    'tools'        = 'the viewport tool input and the map query, with what plugins see of them (Phase 6.6)'
    'ragdoll'      = 'ragdolls: the physics world, the body, its stages, ground from the map query, props, shots and effects, the tool, the panel, the commands, the character stage port (Phase 6.7)'
    'bake'         = 'Chara to Item and the Cutter: bakes, their blobs and store, generated item rows, cuts and markers, the importer of old bakes, the commands, the panels and the tool (Phase 6.8)'
    'script'       = 'scene scripts: the format, the scene member and the store, roles, compile and playback, the executor with no listener, the generic and the script commands, record, the panel (Phase 6.9)'
    'cloth'        = 'cloth and hair: the kernel (particles and constraints, the body field, the ports), the runtime part, its stages and mesh copies, the jump rule, the cloth blocks and the garment store, the cloth and hair commands, ICloth (Phase 7.1); the drape tools: the edit solve, the brushes, the drape session, the field progress and cancel, garment operations, body masks and coverage, the re-settle, the drape commands, the Drape panel and tool (Phase 7.2)'
}
$Rows = [System.Collections.Generic.List[object]]::new()
function Row {
    param([Parameter(Position = 0)][string]$Id, [Parameter(Position = 1)][string]$Group, [Parameter(Position = 2)][string]$Tags,
          [Parameter(Position = 3)][string]$Method, [Parameter(Position = 4)][string[]]$MethodArgs = @(), [Parameter(Position = 5)][string]$Report,
          [switch]$Graphics, [switch]$NoQuit, [int]$TimeoutMin = 90, [scriptblock]$Run,
          # opt-in: the row runs only when -Only names it exactly (no wildcard); no group, area or -Changed selects it
          [switch]$OptIn,
          # whole suite only: the row runs in a -Full without -Area / -Changed narrowing (or when -Only names it exactly)
          [switch]$WholeSuite,
          # result ids of this row when they differ from the row id (for -List durations), e.g. 'ItemTest.corpus.*'
          [string]$ResultIds,
          # group mono: the suite of Tools\mono_tests.ps1 the row runs (in the background job, not through Unity)
          [string]$MonoSuite,
          # development inputs (Phase 5.4, PQ13): paths relative to the project ('/' or '\', wildcards allowed) the row reads
          # and a public checkout lacks; one absent = the row is not started and reports WARN
          [string[]]$DevInputs = @())
    if ($Group -notin 'headless', 'graphics', 'player', 'full', 'mono') { throw "row ${Id}: unknown group '$Group'" }
    if (($Group -eq 'mono') -ne [bool]$MonoSuite) { throw "row ${Id}: -MonoSuite belongs to the mono group (and the mono group needs it)" }
    $t = @(Split-List $Tags)
    if ($t.Count -eq 0) { throw "row ${Id}: no area tag" }
    foreach ($x in $t) { if (-not $AreaTags.Contains($x)) { throw "row ${Id}: unknown area '$x' (known: $($AreaTags.Keys -join ', '))" } }
    if (-not $Run -and -not $Method -and -not $MonoSuite) { throw "row ${Id}: neither a method nor -Run" }
    if ($Rows | Where-Object { $_.Id -eq $Id }) { throw "row ${Id}: defined twice" }
    $Rows.Add([pscustomobject]@{ Id = $Id; Group = $Group; Tags = $t; Method = $Method; MethodArgs = $MethodArgs; Report = $Report
        Graphics = ($Graphics.IsPresent -or $Group -eq 'graphics'); NoQuit = $NoQuit.IsPresent; TimeoutMin = $TimeoutMin; Run = $Run; OptIn = $OptIn.IsPresent
        WholeSuite = $WholeSuite.IsPresent; ResultIds = $(if ($ResultIds) { $ResultIds } else { $Id }); MonoSuite = $MonoSuite
        DevInputs = @(Split-List $DevInputs) })
}

# The development inputs of a row that are absent in this checkout (none: the row runs).
function Get-AbsentDevInputs($row) {
    @(@($row.DevInputs) | Where-Object { $_ } | Where-Object {
        @(Get-Item -Path (Join-Path $Project ($_ -replace '/', '\')) -Force -ErrorAction SilentlyContinue).Count -eq 0 })
}

# The Maker rows' -Quick splits (Phase 5.2 package Q; a decision: on only when a measured -Quick exceeds 15 min): with
# $true the -Quick runs of MakerClothesTest leave out WT9 (the census of every vanilla clothes row), MakerHairTest HT10 (the
# hair facts census) and MakerUnitTest builds the female visual target only; every other mode runs them whole.
$MakerQuickSplits = $true
function Quick-Split([string[]]$a) { if ($Quick -and $MakerQuickSplits) { return , $a } else { return , @() } }

# ---- headless group
# Phase 4.6 (integrator T; the -Quick limit of 25 min): PoseFileTest.corpus and StudioListTest (corpus-like: every
# pose file / every list row of the install), CardImportTest (CardImport.* cover it), CharaDocBuildTest (CharaDocBuildTest.all
# covers it), MakerEditTest.fuzz (MakerEditTest.fuzzfull covers it) and MaterialEditorShaderTest (6.7 min: fresh card builds and
# their shader compiles) stay in their places but in the full group, so only -Full runs them (a -Quick took 37.1 min
# with them, 67 rows; without them about 24 min expected)
# LeakCheck (Phase 4.6 package P): no Unity - python -I Tools\leak_check.py over the tracked files that
# Tools\export_manifest.json exports (hard: absolute and user-profile paths, e-mail addresses, the private tokens of the
# git-ignored Config\leak_tokens.local.txt, unclassified paths; soft classes counted); PASS = exit 0. First, so a compile
# failure of a Unity row never skips it.
Row 'LeakCheck'           headless 'publication,plugins' -Run {
    $t0 = Get-Date
    $rep = Join-Path $Project 'Spike\out\leak\leak_report.txt'
    $t = Invoke-Tool 'LeakCheck' 'python' @('-I', (Join-Path $PSScriptRoot 'leak_check.py'), '--out', $rep) 10
    $out = @($t.Lines)
    $code = $t.Code
    $out | Out-File (Join-Path $OutDir 'LeakCheck.console.txt') -Encoding utf8
    $line = @($out | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -First 1) -join ''
    # exit 2 is a setup error with no SUMMARY (Phase 7.4a: -Quick 20261117-2145 said only "exit 2; no SUMMARY line" for a manifest pattern
    # without its reason in 'why'): the tool's own line names it
    if (-not $line) { $line = @($out | Where-Object { $_ -like 'leak_check: *' } | Select-Object -First 1) -join '' }
    if (-not $line) { $line = 'no SUMMARY line' }
    if ($code -ne 0) { $line = "exit $code$(if ($code -eq 2) { ' (a setup error: the manifest, the allow-list, the token file or git)' }); $line" }
    $copied = $null
    if ((Test-Path -LiteralPath $rep) -and (Get-Item -LiteralPath $rep).LastWriteTime -ge $t0) {
        $copied = Join-Path $OutDir 'LeakCheck__leak_report.txt'; Copy-Item -LiteralPath $rep -Destination $copied -Force
    }
    Add-Result 'LeakCheck' $(if ($code -eq 0) { 'PASS' } else { 'FAIL' }) ((Get-Date) - $t0).TotalMinutes $line $copied
}
# ApiDocs (Phase 6.1; package A's script): no Unity - python -I Tools\offline_compile.py
# --doc Spike\out\api\doc --asm-only -q compiles HS2Next.Api and HS2Next.Api.Unity from the last Unity compile's response files
# with -doc: and fails on any missing doc comment (CS1591) or parameter comment (CS1573), listing them. PASS = exit 0 and both
# XML lines (exit 1: a compile error or a missing comment; exit 2: no Library\Bee or no Unity install); key numbers the two XML
# lines (size, members by kind, CS1591, CS1573). A few seconds.
Row 'ApiDocs'             headless 'api,plugins,publication,bake,cloth' -Run {
    $t0 = Get-Date
    $t = Invoke-Tool 'ApiDocs' 'python' @('-I', (Join-Path $PSScriptRoot 'offline_compile.py'), '--doc', (Join-Path $Project 'Spike\out\api\doc'), '--asm-only', '-q') 10
    $out = @($t.Lines)
    $code = $t.Code
    $console = Join-Path $OutDir 'ApiDocs.console.txt'
    $out | Out-File $console -Encoding utf8
    $xml = @($out | Where-Object { $_ -match '^\[offline_compile\] HS2Next\.Api(\.Unity)?: XML ' } | ForEach-Object { $_ -replace '^\[offline_compile\] ', '' -replace ': XML \S+, ', ': XML ' })
    $line = if ($xml.Count) { $xml -join '; ' } else { @($out | Where-Object { $_.Trim() } | Select-Object -Last 1) -join '' }
    if ($code -ne 0) { $line = "exit $code; $line" }
    Add-Result 'ApiDocs' $(if ($code -eq 0 -and $xml.Count -eq 2) { 'PASS' } else { 'FAIL' }) ((Get-Date) - $t0).TotalMinutes $line $console
}
Row 'TestTargets'         headless 'infra'                       'TestTargets.Run' @() 'Spike\out\tests\targets_report.txt' -DevInputs 'Tools/targets.json'
# TestKitTest (Phase 7.4a package M): TK1 the -only filter TestOnly on made-up ids; TK2 the statics AppSettings.Finish and KinematicsSettings.ApplyToRuntime set start at the default settings' values (the list read against the source, a self-test). Seconds.
Row 'TestKitTest'         headless 'infra'                       'TestKitTest.Run' @() 'Spike\out\testkit\testkit_report.txt'
Row 'ContentIdTest'       headless 'content'                     'ContentIdTest.Run' @() 'Spike\out\content\contentid.txt'
Row 'SaveFormatTest'      headless 'save,materials,constraints,wet,ragdoll,bake,script,cloth' 'SaveFormatTest.Run' @() 'Spike\out\save\saveformat_report.txt'
Row 'ImportTest'          headless 'import,save'                 'ImportTest.Run' @() 'Spike\out\import\import_report.txt' -DevInputs 'Tools/targets.json'
Row 'SceneModelTest'      headless 'scene,save,materials,constraints,wet,ragdoll,bake,script,cloth' 'SceneModelTest.Run' @() 'Spike\out\scene\scene_model_report.txt'
Row 'PoseFileTest'        headless 'pose'                        'PoseFileTest.Run' @() 'Spike\out\pose\posefile_report.txt'
Row 'PoseFileTest.corpus' full     'pose'                        'PoseFileTest.RunCorpus' @() 'Spike\out\pose\pose_corpus_report.txt'
Row 'ZipmodListTest'      headless 'content'                     'ZipmodListTest.Run' @() 'Spike\out\content\zipmod_lists.txt'
Row 'StudioListTest'      full     'content,items,maps'          'StudioListTest.Run' @() 'Spike\out\content\studio_lists.txt'
Row 'CardExtTest'         headless 'content,import'              'CardExtTest.Run' @() 'Spike\out\content\card_ext.txt'
Row 'CardResolveTest'     headless 'content,chara-build'         'CardResolveTest.Run' @('-limit', '30') 'Spike\out\chara\resolve.txt'
Row 'CardImportTest'      full     'chara-build,motion,shaders,content' -Run {
    $r = Invoke-Unity 'CardImportTest' 'CardImportTest.Run' @('-limit', '60', '-step', '30') $false 'Spike\out\chara\import_report.txt'
    $o = Read-Import $r.Report
    $j = Judge-Import $o $r.Code
    $Results.Add([pscustomobject]@{ Test = 'CardImportTest'; Result = $j.Result; Minutes = $r.Minutes; Numbers = $j.Text; Report = $r.Report; Import = $o })
    Write-Host ("[run_tests]          {0,-26} {1} ({2:N1} min) {3}" -f 'CardImportTest', $j.Result, $r.Minutes, $j.Text)
}
Row 'JointCorrectionTest' headless 'motion'                      'JointCorrectionTest.Run' @() 'Spike\out\motion\correct_report.txt'
Row 'LookTest'            headless 'motion'                      'LookTest.Run' @() 'Spike\out\motion\look_report.txt'
Row 'ExpressionTest'      headless 'motion'                      'ExpressionTest.Run' @() 'Spike\out\motion\face_report.txt'
Row 'DynamicBoneTest'     headless 'motion,cloth'                'DynamicBoneTest.Run' @() 'Spike\out\motion\dynbone_report.txt'
Row 'AnimationTest'       headless 'motion'                      'AnimationTest.Run' @() 'Spike\out\motion\anim_report.txt'
Row 'SceneRuntimeTest'    headless 'scene,items,chara-build,save' 'SceneRuntimeTest.Run' @() 'Spike\out\scene\scene_runtime_report.txt' -DevInputs 'Tools/targets.json'
Row 'ItemMotionTest'      headless 'items,motion'                'HS2Next.Scenes.Runtime.Tests.ItemMotionTest.Run' @() 'Spike\out\items\item_motion_report.txt' -DevInputs 'Tools/targets.json'
Row 'ItemMotionTest.play' headless 'items,motion'                'HS2Next.Scenes.Runtime.Tests.ItemMotionTest.RunPlay' @() 'Spike\out\items\item_motion_play_report.txt' -NoQuit -TimeoutMin 20 -DevInputs 'Tools/targets.json'
Row 'ItemTest'            headless 'items,shaders'               'ItemTest.Run' @() 'Spike\out\items\item_report.txt'
Row 'MapTest'             headless 'maps,shaders'                'MapTest.Run' @() 'Spike\out\maps\map_report.txt'
Row 'MapTest.play'        headless 'maps,scene,bridge'           'MapTest.RunPlay' @() 'Spike\out\maps\map_play_report.txt' -NoQuit -TimeoutMin 60
Row 'LightCameraTest'     headless 'effects,scene'               'LightCameraTest.Run' @() 'Spike\out\effects\light_camera_report.txt'
Row 'CharaDocBuildTest'   full     'import,chara-build'          'CharaDocBuildTest.Run' @() 'Spike\out\import\docbuild_report.txt' -DevInputs 'Tools/targets.json'
Row 'FkWriterTest'        headless 'pose,motion'                 'FkWriterTest.Run' @() 'Spike\out\pose\fk_report.txt' -DevInputs 'Tools/targets.json'
Row 'IkSolverTest'        headless 'motion,pose'                 'IkSolverTest.Run' @() 'Spike\out\pose\ik_solver_report.txt' -DevInputs 'Tools/targets.json'
# PoseImportTest: I3 (the plan of every pose file) runs in the full row PoseImportTest.corpus (Phase 5.2, LQ16)
Row 'PoseImportTest'      headless 'pose,import,scene'           'PoseImportTest.Run' @('-skip', 'I3') 'Spike\out\pose\pose_import_report.txt' -DevInputs 'Tools/targets.json,Tools/compare_poses.json'
Row 'PoseImportTest.corpus' full   'pose,import,scene'           'PoseImportTest.Run' @('-only', 'I3') 'Spike\out\pose\pose_import_report.txt' -TimeoutMin 30
Row 'IkDriverTest'        headless 'motion,pose,scene'           'IkDriverTest.Run' @() 'Spike\out\pose\ik_driver_report.txt' -DevInputs 'Tools/targets.json,Tools/compare_poses.json'
Row 'UiOpsTest'           headless 'ui,scene,bridge,cloth'       'UiOpsTest.Run' @() 'Spike\out\ui_ops\ui_ops_report.txt' -DevInputs 'Tools/targets.json'
Row 'PauseTest'           headless 'routes,motion,scene,bridge'  'PauseTest.Run' @() 'Spike\out\pause\pause_report.txt' -DevInputs 'Tools/targets.json'
# PausedEditTest (after 1.1.0, package C
# 11.6): a character built / reshaped / posed / moved while the scene is paused settles at once (E1-E10), the placement carry
# of a running add away from the origin (W1-W3), the character's own pause / time scale 0 (M1), the per-character switch
# state.nippleThroughClothes (N1-N7); headless edit mode through SceneRuntime.Tick, a HeadlessBatch member (it restores its
# switches); about 0.4 min of checks
Row 'PausedEditTest'      headless 'routes,motion,scene,chara-build,save,ui' 'PausedEditTest.Run' @() 'Spike\out\pause\paused_edit_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
Row 'RouteTest'           headless 'routes,scene,bridge'         'RouteTest.Run' @() 'Spike\out\routes\route_report.txt'
Row 'CharaStateTest'      headless 'ui,chara-build,scene'        'CharaStateTest.Run' @() 'Spike\out\chara_state\chara_state_report.txt' -DevInputs 'Tools/targets.json'
Row 'UiCoreTest'          headless 'ui'                          'UiCoreTest.Run' @() 'Spike\out\ui\ui_core_report.txt'
Row 'UiShellTest.play'    headless 'ui,bridge'                   'UiShellTest.Run' @() 'Spike\out\ui\ui_shell_report.txt' -NoQuit -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# UiPanelsTest.hc1 (Phase 7.4a package C, the review's hand check 1): Editor play with the UI (-nographics) in its own data root Spike\out\ui_options_copy\root
# (the launch override's dataRoot, as SetupTest): Options > UserData «Change…» with «copy my files there», Options closed in the same frame as OK -> the result
# toast, userData in the sandbox's settings file, the seeded files at the destination. -Full only (and -Only), about 1 min (checks 3 s).
Row 'UiPanelsTest.hc1'    full     'ui,setup'                    'UiPanelsTest.RunOptionsCopy' @() 'Spike\out\ui\ui_options_copy_report.txt' -NoQuit -TimeoutMin 10
# After 1.1.0 (4.30): UiListsV12Test.play (package L, headless play with the UI, port 17651, about
# 4 min): FS the favourites store, RB delete refusals, P the pose browser, M6 / CB the Costume tab's kept view state, C the
# character browser, L the list browsers and the view timings, K the coordinate dialog, W narrow sidebars, Z the recycle-bin
# clean-up - every delete runs on its sandbox Spike\out\ui_lists_v12\sandbox (emptied at the start) and the test takes its
# own recycled sandbox files out of the recycle bin again. PoseThumbTest (package P, -NoQuit: T8's next-session half; about
# 2 min) the stick-figure pose thumbnails T1-T6, T8 (-all: every pose file of the install), cache Spike\out\pose_thumbs.
# PoseBrowserWidthTest.play (package P, headless play with the UI, port 17652, under 1 min): the pose browser at 372 / 300 /
# 247 px in ja and en.
Row 'UiListsV12Test.play' headless 'ui'                          'UiListsV12Test.Run' @() 'Spike\out\ui\ui_lists_v12_report.txt' -NoQuit -TimeoutMin 25 -DevInputs 'Tools/targets.json'
Row 'PoseThumbTest'       headless 'pose,ui'                     'PoseThumbTest.Run' @() 'Spike\out\pose_thumbs\pose_thumb_report.txt' -NoQuit -TimeoutMin 15
Row 'PoseThumbTest.all'   full     'pose,ui'                     'PoseThumbTest.Run' @('-all') 'Spike\out\pose_thumbs\pose_thumb_report.txt' -NoQuit -TimeoutMin 20
Row 'PoseBrowserWidthTest.play' headless 'ui'                    'PoseBrowserWidthTest.Run' @() 'Spike\out\ui\pose_width_report.txt' -NoQuit -TimeoutMin 15
Row 'CompareTest'         headless 'compare,motion,pose,chara-build' 'CompareTest.Run' @() 'Spike\out\compare\compare_report.txt' -DevInputs 'Cache/compare'
foreach ($set in 'female_body', 'female_face', 'male_body', 'male_face') {
    Row "ShapeMapTest.$set" headless 'chara-build,compare'       'ShapeMapTest.Run' @('-set', $set, '-label', "suite_$set") "Spike\out\shape\runs\suite_$set.txt" -DevInputs "Cache/shapemeasure/${set}_samples.csv,Cache/shapemeasure/${set}_bones.csv"
}
Row 'ShapeMapTest.oor'    headless 'chara-build,compare'       'ShapeMapTest.Run' @('-set', 'female_body_oor+female_face_oor+male_body_oor+male_face_oor', '-label', 'suite_oor') 'Spike\out\shape\runs\suite_oor.txt' -DevInputs 'Cache/shapemeasure/female_body_oor_samples.csv,Cache/shapemeasure/female_body_oor_bones.csv,Cache/shapemeasure/female_face_oor_samples.csv,Cache/shapemeasure/female_face_oor_bones.csv,Cache/shapemeasure/male_body_oor_samples.csv,Cache/shapemeasure/male_body_oor_bones.csv,Cache/shapemeasure/male_face_oor_samples.csv,Cache/shapemeasure/male_face_oor_bones.csv'
Row 'BridgeTest'          headless 'bridge'                      'HS2Next.Bridge.Tests.BridgeTest.Run' @() 'Spike\out\bridge\bridge_report.txt'
Row 'BridgeTest.play'     headless 'bridge'                      'HS2Next.Bridge.Tests.BridgePlayCycleTest.Run' @() 'Spike\out\bridge\bridge_play_cycle_report.txt' -NoQuit -TimeoutMin 20
Row 'MakerCoreTest'       headless 'maker,chara-build'           'MakerCoreTest.RunS1' @() 'Spike\out\maker\maker_s1_report.txt' -DevInputs 'Tools/targets.json,Cache/maker/baseline'
Row 'MakerUnitTest'       headless 'maker,chara-build'           'MakerUnitTest.RunU' (Quick-Split @('-visual', 'female')) 'Spike\out\maker\maker_u_report.txt' -DevInputs 'Tools/targets.json'
Row 'MakerListTest'       headless 'maker,content'               'MakerListTest.Run' @() 'Spike\out\maker\maker_lists_report.txt'
Row 'MakerEditTest'       headless 'maker,scene,chara-build'     'MakerEditTest.RunS2' @() 'Spike\out\maker\maker_s2_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
Row 'MakerEditTest.fuzz'  full     'maker,scene'                 'MakerEditTest.RunFuzz' @() 'Spike\out\maker\maker_fuzz_report.txt' -TimeoutMin 60
Row 'MakerFaceTest'       headless 'maker,chara-build'           'MakerFaceTest.Run' @() 'Spike\out\maker\maker_face_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
Row 'MakerBodyTest'       headless 'maker,chara-build'           'MakerBodyTest.Run' @() 'Spike\out\maker\maker_body_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
Row 'MakerHairTest'       headless 'maker,chara-build'           'MakerHairTest.Run' (Quick-Split @('-skip', 'HT10')) 'Spike\out\maker\maker_hair_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# MakerHairTest.fuzzvanilla (Phase 4.3 package A; opt-in): the realization fuzz with HairUnit.MeshOnEveryHair off (vanilla's
# prefab useMesh; the named switch keeps edit = fresh build too); report maker_fuzz_report_vanillamesh.txt
Row 'MakerHairTest.fuzzvanilla' headless 'maker,scene'          'MakerHairTest.RunFuzzVanillaMesh' @() 'Spike\out\maker\maker_fuzz_report_vanillamesh.txt' -OptIn -TimeoutMin 60
# Phase 4.4: the zipmod set and Sideloader's per-asset redirect (package R; the sweeps AR11 / AR12
# and the costs RU3 are the -Full row AssetRedirectTest.sweep) and the clothes units (package A, UM and WT1-WT12)
Row 'AssetRedirectTest'   headless 'content,chara-build,maker'   'AssetRedirectTest.Run' @('-only', 'AR1+AR2+AR3+AR4+AR5+AR6+AR7+AR8+AR9+AR10+RU1') 'Spike\out\maker\asset_redirect_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json,Tools/survey/redirect_step0_census.txt'
Row 'MakerClothesTest'    headless 'maker,chara-build'           'MakerClothesTest.Run' (Quick-Split @('-skip', 'WT9')) 'Spike\out\maker\maker_clothes_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# Phase 4.5: the accessory units (package A: UM, XT1-XT6, XT8-XT12; XT7 is CharaStateTest S11)
Row 'MakerAccessoriesTest' headless 'maker,chara-build'          'MakerAccessoriesTest.Run' @() 'Spike\out\maker\maker_accessories_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# Phase 4.6: the save options, the coordinate save, the load flags and the card path (package A: VT1-VT3, VT6-VT8, VT10,
# VT11) and the schema-driven acceptance row (package E: every Edit-tab row through the bridge = one entry, undo = the documents)
Row 'MakerFileTest'        headless 'maker,save,scene'           'MakerFileTest.Run' @() 'Spike\out\maker\maker_file_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
Row 'MakerSchemaTest'      headless 'maker,bridge,ui'            'MakerSchemaTest.Run' @() 'Spike\out\maker\maker_schema_report.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# Phase 5.M: the release policy of the official build (package P: PT1-PT5 = MX7; every
# process this suite starts runs with HS2NEXT_PRIVATE_OFF=1), the H animation rows listed and played on the clothed SFW
# targets (package N: HA1-HA6, numbers only) and the mosaic set, methods (a) / (b) headless (package R: MX1-MX6, MX8-MX12)
# PolicyTest in the full group (5.M integrator T, a decision): a -Quick took 27.5 min (target 25); LeakCheck keeps
# the policy classes in -Quick, PT1-PT5 change only with the build hooks, the documents or the export manifest
Row 'PolicyTest'           full     'publication,maker,chara-build,content,plugins' 'PolicyTest.Run' @() 'Spike\out\policy\policy_report.txt' -TimeoutMin 20
Row 'HAnimeTest'           headless 'motion,ui,scene,pose'       'HAnimeTest.Run' @() 'Spike\out\motion\hanime_report.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
Row 'MosaicTest'           headless 'maker,chara-build,shaders,advancedPose,materials,constraints' 'MosaicTest.Run' @() 'Spike\out\maker\mosaic_report.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# Phase 5.2 package G: group 647158, the accessories as Studio items (GA1-GA5)
Row 'AccessoryItemsTest'   headless 'items,content,ui'           'AccessoryItemsTest.Run' @() 'Spike\out\items\accessory_items_report.txt' -TimeoutMin 15
# HAnimeTest.corpus (5.M package N; -Full only): every listed H row's controllers, override, states, sway lines and option
# items loaded without a character, bundles released every 200 rows; data failures of the installed lists are known
# classes with a maximum count
Row 'HAnimeTest.corpus'    full     'motion'                     'HAnimeTest.RunCorpus' @() 'Spike\out\motion\hanime_corpus_report.txt' -TimeoutMin 30
# v0.3 trial 2 (package G, the head-type list crash): the thumbnail header check before the upload, headless - the defect
# classes on synthetic headers, every list row's thumbnail bundle and header in the original and the repaired copies;
# the comparison with the census (and the LZMA decoder against Python's lzma) is the full row ThumbGuardTest.census
# (Phase 5.2, LQ16: the census runs once per suite before it, Invoke-ThumbCensus). The headers row itself is in the full group
# since the 5.2 integration (a decision: a -Quick took 16.1 min; the path it guarded is the catalog's texture
# check now, which -Quick covers through TC1 in Mono.content)
Row 'ThumbGuardTest'       full     'maker,ui,content'           'ThumbGuardTest.RunHeaders' @() 'Spike\out\maker\thumb_guard_headers_report.txt' -TimeoutMin 15
Row 'ThumbGuardTest.census' full   'maker,ui,content' -Run {
    Invoke-ThumbGuardRow 'ThumbGuardTest.census' 'ThumbGuardTest.RunHeaders' @('-census', (Join-Path $ThumbGuardAll 'defects.tsv'), '-lzmaRef', (Join-Path $ThumbGuardAll 'lzma_ref.tsv')) $false 'Spike\out\maker\thumb_guard_headers_report.txt' $false 15
}
# Phase 4.4 package M: MaterialEditor's shader names resolve through its registry (the plugin's names and the zipmods'
# declarations), never through the shaders loaded in the process (MS1-MS3)
Row 'MaterialEditorShaderTest' full 'chara-build,content'    'MaterialEditorShaderTest.Run' @() 'Spike\out\maker\material_editor_shader_report.txt' -TimeoutMin 20
# MaterialEditTest.full (Phase 6.4; -Full and impact runs only, not -Quick): the same host: ML2-ML6, ML8-ML11, ML13-ML15 and MV1's
# draft (R), MI2, MI3, MI5, MI7, MI8, MIQ, MVS, MT4's merge and MVE (I; MVE writes Spike\out\maker\material_shaders_editor.json, the Editor's side of
# MaterialEditCheck.player), MT1-MT3, MT5-MT8 (C), MJ2, MJ4 (U); -only picks groups. About 3 min
Row 'MaterialEditTest.full' full 'materials,chara-build,items,scene,save' 'MaterialEditTest.RunFull' @() 'Spike\out\maker\material_edit_full_report.txt' -TimeoutMin 25 -DevInputs 'Tools/targets.json'
# LooseTextureTest (Phase 4.2 package L, GB10): the loose-PNG census (Tools/survey/loose_png_census.py, a few seconds once
# cached) writes Cache/survey/loose_png/refs.tsv, then the catalog is checked against it (C1-C8). Phase 5.2 (LQ16): the
# headless row loads every 10th census reference in C2 (-c2Stride 10; a HeadlessBatch member with the census step before the
# batch); the full row LooseTextureTest.all loads them all.
function Invoke-LooseRow([string]$id, [string[]]$a) {
    $t0 = Get-Date
    $err = Invoke-LooseCensus
    if ($err) { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes $err $null; return }
    $r = Invoke-Unity $id 'LooseTextureTest.Run' $a $false 'Spike\out\maker\loose_texture_report.txt'
    $sum = Read-Summary $r.Report
    $line = $sum.Line; if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
    Add-Result $id (Judge $r $sum) ((Get-Date) - $t0).TotalMinutes $line $r.Report
}
Row 'LooseTextureTest'    headless 'content,maker' -Run { Invoke-LooseRow 'LooseTextureTest' @('-c2Stride', '10') }
Row 'LooseTextureTest.all' full    'content,maker' -Run { Invoke-LooseRow 'LooseTextureTest.all' @() }
# BridgeCoreTest: since Phase 5.1 also group C37 (the plugin loader in a test host, the command-layer checks CK2-CK5 and the
# engine-side points PX1-PX6); -c37Stage makes the check run Tools\plugins.ps1 -Build all -Stage Spike\out\plugins\core
# inside the Unity process, after Unity compiled the Api (the plugin build refuses an Api DLL older than its sources).
# Phase 6.1 (the spec's "C38" is C40: C38 and C39 were taken): the staging then rebuilds the 5.1
# set (the plugins declaring apiVersion 1.0) with -ApiDir Tests\Plugins\fixtures\api10 over it, so C37's PL5 table is a load
# of 1.0-built plugins on the 1.1 host (KX4a); group C40 (Editor/BridgeCoreTest_Plugins61.cs: KC1-KC5, KR2-KR7, KD1-KD6,
# KD8, KX4a; Editor/BridgeCoreTest_BodyParts.cs: KB1-KB6, KB8-KB11) loads the same folder with HistoryProbe, BodyProbe,
# FormProbe and the kit's samples; -c40 KC1+KB3 picks parts.
# Phase 6.2 (package O): group C41 (Editor/BridgeCoreTest_Overrides62.cs) loads the OverrideProbe
# from the same folder - TX4 a plugin's runtime override slots against the Timeline owner's slots (priorities -1 / 0 / 1), IsWinning,
# List, ReleaseAll, the refusals, plugin.list / plugin.disable / plugin.enable; TX3 Set(x, y, z) over 10,000 calls (median,
# no allocation); -c41 TX4 picks a part
# Phase 6.3 (package C): group C42 (Editor/BridgeCoreTest_AdvancedPose63.cs) - AC1 every argument,
# reply and error of the 12 pose.* commands, AC2 their registration and the promoted bones.dump and chara.bones, AC3 the Api
# listings unchanged; -only C42 picks it
Row 'BridgeCoreTest'      headless 'bridge,scene,items,maps,chara-build,motion,pose,effects,ui,plugins,timeline,advancedPose,materials,constraints,wet,tools,ragdoll,bake,script,cloth' 'BridgeCoreTest.Run' @('-c37Stage') 'Spike\out\bridge\bridge_core_report.txt' -DevInputs 'Tools/targets.json'
# CommandsDoc (Phase 5.1 package C; -Full only): BridgeHelpDump.Run writes the help dump of every command
# (Spike\out\bridge\help_dump.json, about 2 min with the Unity start), then python -I Tools\gen_commands_md.py --check compares
# Reference/COMMANDS.md with what the dump gives (exit 1: the reference is stale - regenerate it without --check and commit it)
Row 'CommandsDoc'         full     'bridge,ragdoll,bake,script,cloth'   -DevInputs 'Tools/targets.json' -Run {
    $id = 'CommandsDoc'
    $t0 = Get-Date
    $r = Invoke-Unity $id 'BridgeHelpDump.Run' @() $false 'Spike\out\bridge\help_dump_report.txt' 20
    $first = if ($r.Report) { @(Get-Content -LiteralPath $r.Report -Encoding UTF8 | Select-Object -First 1) -join '' } else { 'no report written' }
    if ($r.Code -ne 0 -or $first -notlike 'SUMMARY: PASS*') { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes "help dump: exit $($r.Code); $first" $r.Report; return }
    $t = Invoke-Tool 'CommandsDoc.check' 'python' @('-I', (Join-Path $PSScriptRoot 'gen_commands_md.py'), '--check') 5
    $out = @($t.Lines)
    $code = $t.Code
    $out | Out-File (Join-Path $OutDir 'CommandsDoc.check.console.txt') -Encoding utf8
    $msg = @($out | Where-Object { $_.Trim() } | Select-Object -Last 1) -join ''
    $res = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
    Add-Result $id $res ((Get-Date) - $t0).TotalMinutes ("$($first -replace '^SUMMARY: ', 'help dump ')" + "; gen_commands_md.py --check exit $code" + $(if ($msg) { ": $msg" } else { '' })) $r.Report
}
# ApiSurfaceTest (Phase 5.4 package A): the public contract against its listing Tools/api/*.surface.* - the public surface of
# HS2Next.Api and HS2Next.Api.Unity, the bridge protocol and every command not flagged experimental (help texts left out),
# the plugin manifest schema measured on the parser; MAJOR / MINOR / INFO classes against the Api version (AZ1-AZ5 of the
# freeze). Builds its command registry without an app: no game install, no catalog, no development input. About 5 s inside the
# HeadlessBatch.
Row 'ApiSurfaceTest'      headless 'api,bridge,plugins,tools,ragdoll,bake,script,cloth' 'ApiSurfaceTest.Run' @() 'Spike\out\api\api_surface_report.txt' -TimeoutMin 10
# TimelineTest (Phase 6.2; packages O and P): headless edit mode with ManualStepping on BR-Chan,
# HERO107, a vanilla item and a light; the parts are partial files of the class found by name (Headless_<part>): TO3-TO8 the
# runtime override layer's channels, release, rebuild and the save-capture exclusions (Editor/TimelineTest_Overrides.cs), TM2-TM4
# the timeline.* commands, timed commands and the authoring suspension, TA1 the three compositions' round trip with the tick
# measured while they play, TA6 the save during playback, TA7 the bake (Editor/TimelineTest_Playback.cs); -only TO3+TM2 picks
# groups. A HeadlessBatch member; about 1.3 min alone
Row 'TimelineTest'        headless 'timeline,scene,save,bridge,motion,cloth' 'TimelineTest.Run' @() 'Spike\out\timeline\timeline_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# AdvancedPoseTest (Phase 6.3; packages M and J): headless edit mode on BR-Chan and HERO107; the parts
# are partial files of the class found by name (Headless_<part>): AB1-AB16 the bone corrections, AO1 the order pinned
# (Editor/AdvancedPoseTest_Bones*.cs, _Order.cs), AJ1-AJ5 the jiggle values, AL1-AL5 the blend-shape overrides (_Jiggle.cs, _Blend.cs);
# -only AB1+AJ2 picks groups. The method Recon is by hand, no row; ReconPlay is the opt-in row AdvancedPoseTest.recon. A HeadlessBatch
# member; about 0.4 min in the batch
Row 'AdvancedPoseTest'    headless 'advancedPose,motion,scene,save,bridge' 'AdvancedPoseTest.Run' @() 'Spike\out\advancedpose\advancedpose_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# ModifierOrderTest (Phase 6.3a; package M): headless edit mode on BR-Chan and the local list of modifier
# cards (Cache/compare_mods/cards.json, not in git; the checks that need it WARN without it): FM1 the stages, FM2 and FM3 every class of
# channel and bind independence, FM4 the other writers, FM5 the mouth width bone, FM6 heels, FM7 corrections, FM8 a probe, FM9 settle and
# pause, FM10 a slider edit, suppression and removal, FM11 thumbnails, FM12 Timeline, FI12 the stale finding, FM15R the old pass's time on
# a stopwatch; -only FM1+FM6 picks groups. A HeadlessBatch member; about 0.5 min
Row 'ModifierOrderTest'   headless 'motion,advancedPose,maker'   'ModifierOrderTest.Run' @() 'Spike\out\advancedpose\modifier_order_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# MaterialEditTest (Phase 6.4; packages R and I): headless edit mode on BR-Chan through AppCore.ForTests: ML1
# character, hair, clothes, accessory x float, colour, texture, shader, renderer Enabled, keyword; MI1 the item, the same: set, the value on
# the material, undo, redo, save, scene.new, load. Items are synthetic, images generated in the test. The other packages add partial files
# (Editor/MaterialEditTest_*.cs); -only ML1+MI1 picks groups. A HeadlessBatch member; about 0.5 min
Row 'MaterialEditTest'    headless 'materials,chara-build,items,scene,save' 'MaterialEditTest.Run' @() 'Spike\out\maker\material_edit_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# ConstraintTest (Phase 6.5; packages O, E, C, U): headless edit mode on BR-Chan and HERO107 through AppCore.ForTests, frames by
# hand: the order CO1-CO3, CO15, CO16, the override paths CL1-CL6, the rebuilds CB1-CB5, CB9-CB11, the graph on the engine CG11, the arithmetic on the engine
# CM9, the clean model CD1-CD3, CD5, CD6, CX2, CX4, CX5, CW3 (0 B), CW5, CW6. Parts are partial files found by name (Editor/ConstraintTest_*.cs, Headless_<part>);
# -only CO2+CL1 picks groups, -report <path> keeps a run apart. A HeadlessBatch member; about 0.5 min
Row 'ConstraintTest'      headless 'constraints,motion,scene,save,bridge,ragdoll' 'ConstraintTest.Run' @() 'Spike\out\constraints\constraint_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# WetTest (Phase 6.6; packages S, W, M, C): headless edit mode, no device: WF9 (the PNG encoder the app uses), WG7 (the map query's mesh and collider
# paths), WR5 (the commands with no device), WB12, WB13, WB13a (the rig's clock and its capture). Parts are partial files found by name (Editor/WetTest_*.cs, Headless_<part>); -only
# WF9+WG7 picks groups, -report <path> keeps a run apart. A HeadlessBatch member; about 0.5 min
Row 'WetTest'             headless 'wet,scene,save,bridge,ragdoll' 'WetTest.Run' @() 'Spike\out\wet\wet_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# RagdollTest (Phase 6.7; packages P, G, F): headless edit mode, the world in a preview scene (RagdollWorld.MakeScene), BR-Chan and HERO107, frames by hand: the
# arithmetic RM2-RM5, RM8, the physics RP1-RP14, the order RO, the clock RK2-RK8, the rebuilds RB, the file RF8, RF10, RE6, RE7, the shots RD1-RD4, RD8, RD9, RD11, RW6, ground and props RL0, RL7,
# RP15. Parts are partial files found by name (Editor/RagdollTest_*.cs, Headless_<part>); -only RM2+RP1 picks groups, -report <path> keeps a run apart. A HeadlessBatch member; about 1.5 min (the
# common text's budget: over it the slow groups go to a row RagdollTest.full)
Row 'RagdollTest'         headless 'ragdoll,motion,scene,save,bridge,cloth' 'RagdollTest.Run' @() 'Spike\out\ragdoll\ragdoll_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# BakeTest (Phase 6.8; packages P, X, A, C, I): headless edit mode (AppCore.ForTests hosts, frames by hand) on BR-Chan and HERO107: the arithmetic BM2-BM7,
# the rebuilds BB2, BB3, BB6, the cuts BU1-BU10 and the markers XM, the generated rows BR1-BR8, BR10, BV8 (part Headless_Rows builds Tests\Plugins\RowProbe and Samples\PluginKit\Shapes with
# Tools\plugins.ps1: pwsh and dotnet on the PATH), the commands BE1-BE4, the old bakes BH1 and BH3 (the old bakes' folder UserData\CharaToItem of the HS2 install read in place, never written; copies in the test's scratch). Parts are
# partial files found by name (Editor/BakeTest*.cs, Headless_<part>); -only BM2+BU1 picks groups, -report <path> keeps a run apart. Not a HeadlessBatch member (see $BatchExclude:
# its test plugins' assemblies are BridgeCoreTest's C37's too); about 0.5 min alone (the common text's budget of about 1 min: over it the slow groups go to a row BakeTest.full).
# The spec's area 'studio' is 'content' here
Row 'BakeTest'            headless 'bake,save,scene,items,content,plugins,bridge' 'BakeTest.Run' @() 'Spike\out\bake\bake_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# ScriptTest (Phase 6.9; packages P, X, G, C): headless edit mode (AppCore.ForTests hosts, frames by hand; JX1-JX3 also AppCore.ForTestsAsApp, the
# host the app's bridge stage starts) on BR-Chan and HERO107: the compile JM4, JM5, the edits JE2, JE3, the rebuilds JB1-JB5, the playback JP1-JP8, JP11-JP14, the executor with no listener JX1-JX3, JX5
# (JX1's control listens on port 17903 for a moment; JX3 loads the test plugin HistoryProbe from BridgeCoreTest's C37 folder, or stages it with Tools\plugins.ps1: pwsh and dotnet on
# the PATH), the script commands JS1-JS8, the generic commands JC1, JC5, JC7, JC8. Parts are partial files found by name (Editor/ScriptTest*.cs, Headless_<part>); -only JP1+JX2 picks
# groups, -report <path> keeps a run apart. Not a HeadlessBatch member (see $BatchExclude: a test plugin); the common text's budget about 1 min
Row 'ScriptTest'          headless 'script,save,scene,timeline,bridge' 'ScriptTest.Run' @() 'Spike\out\script\script_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# The -Quick parts of the long cloth rows (Phase 7.3 UndressTest, 7.3a TearLookTest; Phase 7.4a ChainTest, ClothTest, DrapeTest, the lead's ruling of
# 2026-11-24 on the per-group seconds of the reports of the -Quick runs 20261114-2130 .. 20261117-2145 and the impact run 20261118-1101): with -Quick
# (plain or with -Changed) such a row runs '-only <its list>'; -Full, -Full -Changed and -Only without -Quick run every group. Each list keeps one group or
# more per subject, both ways of making cloth (the Undress and TearLook groups run both variants inside each group), every identity, bit-equality and
# repeatability group and every save / load group; the moved groups are report-only or measurement groups and second groups of a subject.
# $QuickSplitGroups (row id -> its list) feeds the check after the rows (every listed group has a "== <id>" header in the row's report, else a note:
# a typo or a renamed group would drop out of -Quick in silence) and -List's "[-only: n groups]".
$QuickSplitGroups = [ordered]@{}
function Quick-Only([string]$rowId, [string]$groupList) {
    $script:QuickSplitGroups[$rowId] = $groupList
    if ($Quick) { return , @('-only', $groupList) } else { return , @() }
}
# Time budgets (Phase 7.4a): Tools\test_budgets.json (written by Tools\suite_ledger.py --write-budgets; development-only, not in the export) holds
# per row the median minutes of its last passing results per class ('quick': runs with -Quick, whose rows may run a part of their groups; 'other').
# A row over max(median x factor, median + minMinutes) gets a line "over budget: <row>, <seconds> s, budget <seconds> s" in summary.md; a budget
# never changes a verdict. Without the file the summary says "no budget table" and nothing else happens. Returns @{ Head; Lines }.
function Get-OverBudget([string]$budgetFile, [object[]]$rowResults, [bool]$quickRun) {
    if (-not (Test-Path -LiteralPath $budgetFile)) {
        return @{ Head = "Budgets: no budget table ($(Split-Path -Leaf $budgetFile) is absent; Tools\suite_ledger.py --write-budgets writes it)"; Lines = @() }
    }
    try { $b = Get-Content -Raw -LiteralPath $budgetFile -Encoding UTF8 | ConvertFrom-Json }
    catch { return @{ Head = "Budgets: the budget table does not parse ($($_.Exception.Message)); no budget checked"; Lines = @() } }
    $cls = if ($quickRun) { 'quick' } else { 'other' }
    $factor = if ($b.factor) { [double]$b.factor } else { 1.5 }
    $floor = if ($null -ne $b.minMinutes) { [double]$b.minMinutes } else { 1.0 }
    $table = $b.$cls
    $lines = @(); $known = 0
    foreach ($r in $rowResults) {
        if (-not $table -or -not $table.PSObject.Properties[$r.Test] -or $r.Minutes -le 0) { continue }
        $known++
        $med = [double]$table.($r.Test)
        $limit = [Math]::Max($med * $factor, $med + $floor)
        if ($r.Minutes -gt $limit) {
            $lines += ('over budget: {0}, {1:F0} s, budget {2:F0} s (median {3:F1} min x {4} or + {5} min; {6})' -f $r.Test, ($r.Minutes * 60), ($limit * 60), $med, $factor, $floor, $r.Result)
        }
    }
    return @{ Head = ("Budgets: {0} ({1}; class {2}, factor {3}, at least + {4} min): {5} of {6} rows with a budget over it" -f (Split-Path -Leaf $budgetFile), $(if ($b.runs) { $b.runs } else { '?' }), $cls, $factor, $floor, $lines.Count, $known)
        Lines = $lines }
}
# The licence lines of a run (Phase 7.4a): Tools\unity_batch.ps1 prints "[unity_batch] licence failure: ..." (exit 198) or "[unity_batch] licence
# warning: ..." (the job ran, the token was not refreshed) into each job's console; the summary counts them over the run's consoles, also when every
# row passed. Returns the summary line.
function Get-LicenceLine([string]$runDir) {
    $jobs = 0; $fail = 0; $warn = 0; $texts = [System.Collections.Generic.List[string]]::new()
    foreach ($f in @(Get-ChildItem -LiteralPath $runDir -Filter '*.console.txt' -File -ErrorAction SilentlyContinue)) {
        $c = @(Select-String -LiteralPath $f.FullName -Pattern '^\[unity_batch\] (\d{2}:\d{2}:\d{2} start:|licence (failure|warning): )' -ErrorAction SilentlyContinue)
        $jobs += @($c | Where-Object { $_.Line -match ' start:' }).Count
        foreach ($m in @($c | Where-Object { $_.Line -match '^\[unity_batch\] licence ' })) {
            if ($m.Line -like '*licence failure:*') { $fail++ } else { $warn++ }
            $t = ($m.Line -replace '^\[unity_batch\] licence (failure|warning): ', '' -replace '^Unity exited \d+; ', '' -replace ' \((the job ran|start Unity Hub)[^)]*\)$', '' -replace '\. Remedy: .*$', '')
            if (-not $texts.Contains($t)) { $texts.Add($t) }
        }
    }
    if ($fail + $warn -eq 0) { return "Licence: no licence line in the $jobs Unity job(s) of this run" }
    return ("Licence: {0} failure(s) (exit 198) and {1} warning(s) in {2} Unity job(s): {3}. Start Unity Hub once so that it refreshes the licence{4}" -f $fail, $warn, $jobs,
        ($texts -join ' | '), $(if ($fail) { ', then run again' } else { ' before an unattended run (the jobs ran)' }))
}
# The counts of the result words for the summary's head (Phase 7.4a): NOT RUN apart; with a NOT RUN row the run is incomplete (exit 3).
function Get-ResultLine([object[]]$rowResults) {
    $n = @{}
    foreach ($w in 'PASS', 'FAIL', 'WARN', 'NOT RUN') { $n[$w] = @($rowResults | Where-Object { $_.Result -eq $w }).Count }
    $line = 'Result: {0} PASS, {1} FAIL, {2} WARN' -f $n['PASS'], $n['FAIL'], $n['WARN']
    if ($n['NOT RUN']) { return "$line, $($n['NOT RUN']) NOT RUN - INCOMPLETE: rows were not run after an environment exit (the runner exits 3)" }
    return $line
}
# The last backup (Phase 7.4a): the newest HS2Next_<yyyyMMdd-HHmmss>.tar.zst named in the progress log (the developer's backup script writes them; the log
# records each with its HEAD); the note gives its age in days and the commits since (git rev-list --count <its HEAD>..HEAD, else the commits after
# its time). Never fails a run. Returns the note.
function Get-BackupNote([string]$progressFile, [string]$repo) {
    if (-not (Test-Path -LiteralPath $progressFile)) { return "last backup: none found (no $(Split-Path -Leaf $progressFile))" }
    $text = [IO.File]::ReadAllText($progressFile)
    $ms = [regex]::Matches($text, 'HS2Next_(\d{8}-\d{6})\.tar\.zst')
    if ($ms.Count -eq 0) { return "last backup: none found in $(Split-Path -Leaf $progressFile)" }
    $best = $ms | Sort-Object { $_.Groups[1].Value } | Select-Object -Last 1
    $when = [datetime]::ParseExact($best.Groups[1].Value, 'yyyyMMdd-HHmmss', [Globalization.CultureInfo]::InvariantCulture)
    $days = ((Get-Date) - $when).TotalDays
    $near = $text.Substring($best.Index, [Math]::Min(400, $text.Length - $best.Index))
    $head = if ($near -match 'HEAD ([0-9a-f]{7,40})\b') { $Matches[1] } else { $null }
    $commits = $null; $how = ''
    if (Get-Command git -ErrorAction SilentlyContinue) {
        if ($head) {
            $n = @(& git -C $repo rev-list --count "$head..HEAD" 2>$null) -join ''
            if ($LASTEXITCODE -eq 0 -and $n -match '^\d+$') { $commits = [int]$n; $how = " (since its HEAD $head)" }
        }
        if ($null -eq $commits) {
            $n = @(& git -C $repo rev-list --count HEAD "--since=$($when.ToString('yyyy-MM-dd HH:mm:ss'))" 2>$null) -join ''
            if ($LASTEXITCODE -eq 0 -and $n -match '^\d+$') { $commits = [int]$n; $how = ' (commits after its time)' }
        }
    }
    return ("last backup: {0}, {1:F1} days and {2} commits ago{3}" -f $best.Value, $days, $(if ($null -ne $commits) { $commits } else { '?' }), $how)
}
# The listed groups of a -Quick part against the "== <id>" headers of a report: @{ Listed = n; Absent = the listed ids without a header }.
function Test-QuickPart([string]$groupList, [string]$reportFile) {
    $listed = @(Split-List ($groupList -replace '\+', ','))
    $heads = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($l in [IO.File]::ReadLines($reportFile)) { if ($l -match '^﻿?== (\S+)') { [void]$heads.Add($Matches[1]) } }
    return @{ Listed = $listed.Count; Absent = @($listed | Where-Object { -not $heads.Contains($_) }) }
}
# ClothTest: EW5 and EW6 (self-collision's and the layers' share of a settle step, measured; ClothCheck.player's EW rows time them) run with -Full only
$ClothQuickGroups = 'ER2,EU2,ER3,ER1,EJ6,EJ5,ER9,EO2,EO3,ER7,ER7p,EJ4,EO7,EG3,EC6,ER5s,EL7,EL8,EL4,EL6,EL10,ER5,EL2,EL1,EL5,EO1,EK7,EC10,EO4,EO5,EO6,EL3,EC7,EC8,EK9,EC10k'
# DrapeTest: DJ2 (a re-settle to Chair_A, reported), DJ3 (resettleAuto), DJ4 («Let it fall» = 7.1's settle, its creep reported), DO4 (avoidOthers, DN8
# reported), DD15 (DD3's gesture through the API) and DL2-DL6, DL8 (a held drag cancelled by six more paths; DL1 and DL7 stay) run with -Full only
$DrapeQuickGroups = 'DI4R,DF1,DF2,DF3,DD1,DD1x,DD4,DJ1,DK1,DK3,DK5,DO1,DO2,DO5,DD6,DD8,DY1,DY2,DY3,DL1,DL7,DU2,DU3,DU5,DU6,DD2,DD14,DD3,DD7,DD9,DD10,DJ5,DO7,DF5,DF6'
# ChainTest: IJ4 (the carry rule against a twin at three rates, 56 s), IC1 (R's read of the skinned fields), IG2 and IG6 (a draped top, a 7.3a hole as
# surfaces) and IM2 (the census samples against the HS2 chain; ChainBench's IB1 keeps the fit in -Full) run with -Full only
$ChainQuickGroups = 'IM6m,IE3,IM6,IO2,IO5,IO6,IJ1,IO4d,IL5,IL2,IL2c,IJ5,IO7,IU6,IC7,IW3,IW4,IW6,IR1,IR3,IG1,IG8,IG4,IG3,IM9g,IM7,IO1,IO4,IO8,IO3,IS5r,IS6r,IU2,IE8,IP2r,IP3r,IP7r,IL4r,IC4,IC6,IU4,IC5,IM5,IG7,IU8r,IJ2,IJ3,IU3,IU7,IU9'
# ClothKernelTest (Phase 7.1; package K): headless, the kernel assembly HS2Next.Cloth on synthetic meshes and on the targets' garments (BR-Chan's
# top, the p90 body suit Cybor#0 dressed on her, the fields of BR-Chan Idle_00 / Chair_A and HERO107 Idle_00): EM2-EM9, EG1, EG2, EG4-EG10, EC1-EC5, EK1, EK3, EK6; the header prints
# BurstCompiler.IsEnabled and the probe job's managed flag (the kernel's jobs compile synchronously: the Editor runs Burst code). Parts are partial files found by name
# (Editor/ClothKernelTest*.cs); -only EM2+EK1 picks groups, -report <path> keeps a run apart. A HeadlessBatch member; about 1.5 min alone (77 s in the method under load)
Row 'ClothKernelTest'     headless 'cloth,motion' 'ClothKernelTest.Run' @() 'Spike\out\cloth\cloth_kernel_report.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# ClothTest (Phase 7.1, 16.1; package R): headless edit mode (AppCore.ForTests hosts, frames by hand) on BR-Chan and HERO107: EG3 (the three Z5 garments' settles, reported; WARN at the
# cap), EC6 (the fitted shapes, reported), EC7 (a preview-scene ragdoll), EC8, EC10, EC10k, the jumps EJ1-EJ6, the order EO1-EO6, the ports and copies ER1-ER3, ER5, ER5s, ER7, ER7p, the lifecycle
# EL1-EL8, EL10, EK7, EK9 (a settle runs from the inputs of the frame it is requested in), EU2. Parts are partial files found by name (Editor/ClothTest*.cs, Headless_<part>); -only ER1+EJ4 picks groups, -report <path> keeps a run apart. A HeadlessBatch member
Row 'ClothTest'           headless 'cloth,motion,scene,save,bridge' 'ClothTest.Run' (Quick-Only 'ClothTest' $ClothQuickGroups) 'Spike\out\cloth\cloth_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# DrapeKernelTest (Phase 7.2; package K): headless, the draping parts of the kernel assembly HS2Next.Cloth on synthetic meshes and on BR-Chan's
# garments: DM1-DM18 (DM1 / DK4: 7.1's EK1 settle gives its drape with every new flag off), DMX's measurements of the Editor's JIT; the header prints BurstCompiler.IsEnabled and the
# probe job's managed flag. Parts are partial files found by name (Editor/DrapeKernelTest*.cs); -only DM1+DM5 picks groups, -report <path> keeps a run apart. A HeadlessBatch member;
# about 20 s in the method
Row 'DrapeKernelTest'     headless 'cloth' 'DrapeKernelTest.Run' @() 'Spike\out\drape\drape_kernel_report.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# DrapeTest (Phase 7.2, 17.1; package R): headless edit mode (AppCore.ForTests hosts, frames by hand, Burst jobs awaited by real time) on BR-Chan and HERO107: the field's progress and
# cancel DF1-DF3, DF5, DF6, the session and its tools DD1-DD10, DD14, the garment operations DO1, DO2, DO4, DO5, DO7, the re-settle DJ1-DJ5, the coverage per vertex DY1-DY3, the
# lifecycle DL1-DL8, DK1, DK3, DK5, DU2, DU3, DU5, DU6, and DI4R (the masks hook on characters without masks). Parts are partial files found by name (Editor/DrapeTest*.cs, Headless_<part>);
# -only DD1+DF1 picks groups, -report <path> keeps a run apart. A HeadlessBatch member
Row 'DrapeTest'           headless 'cloth,scene,save,bridge' 'DrapeTest.Run' (Quick-Only 'DrapeTest' $DrapeQuickGroups) 'Spike\out\drape\drape_report.txt' -TimeoutMin 40 -DevInputs 'Tools/targets.json'
# UndressKernelTest (Phase 7.3; package K, R2's OM12 / OM13): headless, the undressing, tearing and grabbing parts of the kernel assembly
# HS2Next.Cloth on synthetic meshes and on the targets' garments: OM1-OM4, OM7, OM9, OM11, OM12, OM13, OR5 and the OMX measurements; every run prints Burst's state and a probe
# job's managed flag. Parts are partial files found by name (Editor/UndressKernelTest*.cs); -only OM1+OM7 picks groups, -report <path> keeps a run apart. A HeadlessBatch member
Row 'UndressKernelTest'   headless 'cloth' 'UndressKernelTest.Run' @() 'Spike\out\undress\undress_kernel_report.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# UndressTest (Phase 7.3, 17.1; package R): headless edit mode (AppCore.ForTests hosts, frames by hand, Burst jobs awaited by real time) on BR-Chan, HERO107 and the trial outfit
# of 17.6: openings OD1-OD9, OD11, OD13-OD15, the slide, the take-off OB0-OB4, OB8-OB12, the clothing states OC1-OC4, tears, cuts, holes, pieces and mending OM6, OM6S, OM8, OM10,
# OT1-OT15, grabs and the follow OG1-OG14, OI8, the lifecycle OL1-OL8, edits OU1-OU3, OU5, repeatability OR1, OR3, OR4, the headless OW prints (OW2H, OW5H-OW9H) and the
# rehearsal OD10. Every group runs in two variants (plain cloth.use at the origin; the panel's «Make cloth» with her root at (0, 10, 0)). Parts are partial files found by name
# (Editor/UndressTest*.cs, Headless_<part>); -only OD1+OB1 picks groups, -report <path> keeps a run apart. A HeadlessBatch member.
# Its -Quick part (Phase 7.3 integrator T, the lead's ruling 2026-11-11 14:14; MakerQuickSplits' form): the whole row is about 20 minutes in one process, so -Quick runs
# a fixed list of groups, one or two per subject - openings OD1; the slide OD2 and the panel's 5 cm button OD6; the take-off OB0 (its transaction); the
# stretch tear OT2; the stroke OT5; the cut line OT6; the closed cut that makes a piece OT8; the hole OT7; mending OT9; a torn save and load OT11; the grab OG1; the
# follow OG2; the lifecycle's load OL7; the history walk OU1 (about 3.6 minutes of groups). Phase 7.4a (the lead's ruling of 2026-11-24): OD4 (the slide above the
# head), OB1 (the headless take-off of the bottom), OB8 (a piece's take-off) and OG3 (a grab to an item) run with -Full only. -Full and -Only without -Quick run
# every group (88 in this row's report and 23 in the render row's, run 20261116-0146)
$UndressQuickGroups = 'OD1,OD2,OD6,OB0,OT2,OT5,OT6,OT7,OT8,OT9,OT11,OG1,OG2,OL7,OU1'
function Undress-QuickSplit { return , (Quick-Only 'UndressTest' $UndressQuickGroups) }
Row 'UndressTest'         headless 'cloth,scene,save,bridge' 'UndressTest.Run' (Undress-QuickSplit) 'Spike\out\undress\undress_report.txt' -TimeoutMin 60 -DevInputs 'Tools/targets.json'
# TearLookKernelTest (Phase 7.3a; package K): headless, the kernel's tip key on synthetic sheets and OR5's pull: QE3k, QE3f (the tips' factor),
# QI6k / QI6f (TearRuns off = 7.3's step-end report bit for bit), QR3k / QR3f (the running pull six times one digest); every run prints Burst's state. -only QE3k+QR3k picks
# groups, -report <path> keeps a run apart. A HeadlessBatch member; 21 result lines in 7 groups (K's run of record, 56f1052f)
Row 'TearLookKernelTest'  headless 'cloth' 'TearLookKernelTest.Run' @() 'Spike\out\tearlook\tearlook_kernel_report.txt' -TimeoutMin 20
# TearLookTest (Phase 7.3a, 17.1; packages R, R2, R3, Re): headless edit mode (AppCore.ForTests hosts, frames by hand, Burst jobs awaited by real time) on BR-Chan, HERO107 and
# the trial outfit of 17.8: the look stream QM1, the look copy QM7, the reach QM8, a garment without tear state QI3, the masks without a look QI8, the re-applied mark QU6 and
# its control QU6c, the bake's look record QB1j, 73f's files QS2 (Cache\fixtures73a, written by the 73f player), the «Mend» brush QM5, the hole scale QL8s, the light path QLP1,
# damage sets QD1, QD2, QD4-QD11, QE1, QE2, QE4 (its headless part), QE5, QR2, weak spots QD3, the running tear QE3 (report), QR3, QI6, shots without a device QG4h, and the
# prints QW4p, QW7, QW8, QD2R, QD9, QD11. Every group runs in two variants (plain cloth.use at the origin; the panel's «Make cloth» with her root at (0, 10, 0)). The parts are
# partial files of UndressTest found by name (Editor/TearLookTest*.cs, LookH_<part>; 7.3's harness); -only QM1+QD5 picks groups, -report <path> keeps a run apart. A
# HeadlessBatch member.
# Its -Quick part (Phase 7.3a integrator T; UndressQuickGroups' form): one or two short groups a subject - the stream QM1 and the identity QI3; the look copy QM7; the reach
# QM8; 73f's files QS2; the masks QI8; the re-applied mark QU6; the bake's record QB1j; the «Mend» brush QM5; the hole scale QL8s; the light path QLP1; one click one entry QD4
# and the seed QD5; the running tear's identity QI6 and its repeatability QR3; shots without a device QG4h. -Full and -Only without -Quick run every group
$TearLookQuickGroups = 'QM1,QI3,QM7,QM8,QS2,QI8,QU6,QB1j,QM5,QL8s,QLP1,QD4,QD5,QI6,QR3,QG4h'
function TearLook-QuickSplit { return , (Quick-Only 'TearLookTest' $TearLookQuickGroups) }
Row 'TearLookTest'        headless 'cloth,scene,save,bridge' 'TearLookTest.Run' (TearLook-QuickSplit) 'Spike\out\tearlook\tearlook_report.txt' -TimeoutMin 90 -DevInputs 'Tools/targets.json'
# ChainKernelTest (Phase 7.4; package K): headless, the chain kernel (HS2Next.Cloth: ChainSolver, SkinnedField, GarmentSurface, ClothWind,
# BodyField's weights) on synthetic chains, fields and garments, no character: IM1, IM3 (and IM3s), IM4, IM8, IL3, IL6, IC3, IC8, IW1, IW2, IR1, IJ0 and the kernel's own
# checks (the best fit, the garment contact, the carry rule, KG the garments' coverage, KS the exact skips); every run prints Burst's state. -only IM1+IC3 picks groups,
# -report <path> keeps a run apart. A HeadlessBatch member (K's run of record: 29 result lines, 4 s)
Row 'ChainKernelTest'     headless 'cloth,motion' 'ChainKernelTest.Run' @() 'Spike\out\chain\chain_kernel_report.txt' -TimeoutMin 20
# ChainTest (Phase 7.4, 19.1; package R): headless edit mode (AppCore.ForTests hosts, frames by hand, Burst jobs and field bakes awaited by real time) on BR-Chan, HERO107 and
# the chain-rich variant (BR-Chan with the pleated skirt illusion.hs2#4 and the back hair «Straight2»): IM2, IM5-IM7, IM9g, IL2, IL2c, IL4r, IL5, IC1 (R's read), IC4-IC7, IG1-IG8,
# IW3, IW4, IW6, IJ1-IJ5, IO1-IO8, IP2r, IP3r, IP7r, IS5r, IS6r, IU2-IU9, IR1, IR3, IE3, IE8. The parts are partial files found by name (Editor/ChainTest*.cs, Headless_<part>);
# -only IL2+IJ1 picks groups, -report <path> keeps a run apart. A HeadlessBatch member. -Quick runs $ChainQuickGroups (Phase 7.4a: 50 of the 55 groups, about
# 1.0 min; IJ4, IC1, IG2, IG6 and IM2 with -Full only); -Full and -Only without -Quick run the whole row (about 2.5 min)
Row 'ChainTest'           headless 'cloth,motion,scene,save' 'ChainTest.Run' (Quick-Only 'ChainTest' $ChainQuickGroups) 'Spike\out\chain\chain_report.txt' -TimeoutMin 40 -DevInputs 'Tools/targets.json'
# ChainKernelTest.field (Phase 7.4, 19.1; package K): headless, the clothed targets and the chain-rich variant in plain animations: the skinned field against the posed field
# (IC1), the per-node query against the nearest-vertex form (IC2), the weighted bake's grid (IC0), the bake time and memory (IT6, IT8), the Burst query (IT7) and the
# garments' skinning and hash (IT5): Editor reads; the player's are ChainCheck.player's. About 1 min
Row 'ChainKernelTest.field' full  'cloth,motion' 'ChainKernelTest.RunField' @() 'Spike\out\chain\chain_field_report.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# ChainBench (Phase 7.4, 19.1, 19.6; package K): headless, the product kernel on the 78 census sample components built from the install's bundles at run time (nothing extracted
# is committed) and on synthetic rigs, no character: IB1-IB7, IM5v. No image (the row never passes -images; images are written only by hand under 19.6's rule and the guard
# of the lead's ruling 5). About 0.5 min
Row 'ChainBench'          full     'cloth'                       'ChainBench.Run' @() 'Spike\out\chain\chain_bench_report.txt' -TimeoutMin 20
# ChainTest.census (Phase 7.4, 19.1 IL1; package R): headless, the neighbour rule over the 668 census parts built from the install's bundles: ring / bundle / none against
# S0-1b's 170 / 305 / 193 (pairs and constraints printed); its part list Cache/chain/census_parts.txt is a development input (Tools/chain_census_parts.py writes it)
Row 'ChainTest.census'    full     'cloth'                       'ChainTest.RunCensus' @() 'Spike\out\chain\chain_census_report.txt' -TimeoutMin 30 -DevInputs 'Cache/chain/census_parts.txt'
# ChainTest.metric (Phase 7.4, 4.2, 19.3; package T): headless, the acceptance metric as its own code path (a posed body field baked at each moment, the garments skinned on
# the CPU; never the solver's SkinnedField, GarmentSurface or ChainSurfaces): the HS2 chains first, then every chain part under hair physics, in one process, on BR-Chan,
# HERO107 and the chain-rich variant over Idle_00, dance_00 and Chair_A (12 moments each after 60 frames) and the two still poses: IX1-IX7 and the line IA1 (Editor/
# ChainTest_Metric.cs). About 5 min
Row 'ChainTest.metric'    full     'cloth'                       'ChainTest.RunMetric' @() 'Spike\out\chain\chain_metric_report.txt' -TimeoutMin 40 -DevInputs 'Tools/targets.json'

# ---- mono group (-Quick): the plain-Mono suites of Tools\mono_tests.ps1 in two background jobs beside the Unity rows
# (Mono.scene alone, the others one after the other); Mono.scene carries the appearance fuzz at 2,000 x 200 while the
# Unity row SceneModelTest runs it at the smoke size
Row 'Mono.scene'          mono 'scene,save,maker,timeline,advancedPose,materials,constraints,wet,ragdoll,bake,script,cloth' -MonoSuite scene
Row 'Mono.ui'             mono 'ui,setup,advancedPose,materials,constraints,wet,ragdoll,bake,script,cloth' -MonoSuite ui
Row 'Mono.maker'          mono 'maker,content'                   -MonoSuite maker
Row 'Mono.save'           mono 'save,timeline,advancedPose,materials,constraints,wet,ragdoll,bake,script,cloth' -MonoSuite save
Row 'Mono.pose'           mono 'pose'                            -MonoSuite pose
Row 'Mono.bridge'         mono 'bridge,setup'                    -MonoSuite bridge
Row 'Mono.content'        mono 'content,setup'                   -MonoSuite content
Row 'Mono.plugins'        mono 'plugins,constraints,tools,ragdoll,cloth' -MonoSuite plugins

# ---- the all-card row of -Full (group full) runs before the graphics group (its walk also fills the texture check's verdict
# cache; table order = run order).
# AllCards (Phase 5.2 package Q): every file of the card folders (984: 957 character cards, 27
# other files counted) and then the coordinates, one shared build per card - ImportTest's per-file import (A2 / A3 / A6),
# CharaDocBuildTest's P1 against the S1 baseline, S1 + G1 (MakerCoreTest.all), CardImport's statistics on the same build (+ 30
# motion steps), the S2 pair (MakerEditTest.all), the loose-PNG references (LooseTextureTest.cards) and every coordinate worn on
# its visual target (CoordApply.all). It replaced those rows and CardImport.female / .male (+ .doc) in -Full (AX10: 85 of 86
# numbers equal on one commit); they stay as opt-in rows below. The walk runs in parts, each its own Unity process (-out
# <part folder>): the cards 200 at a time (-from / -limit; a part's S2 chain starts from the previous card of the sex and each
# sex's cyclic pair runs after its last card, so the pairs add up to 957), then the coordinates' import, female and male parts
# (-coordsOnly -coordPart) - in one process the per-card cost grows with the Unity native state (an impact run:
# 62.3 min in one process against about 40 in parts). An impact -Full (-Area / -Changed) wears every third coordinate
# (-coordEvery 3, AX4), the whole suite all of them. The key numbers are summed over the parts (S1, G1, S2, import, P1,
# coordinates, the minutes per step); the A1 counts and the A5 census of the import are summed and judged with
# ImportTest.full's pins; the CardImport-format statistics of both card folders are merged and judged as the
# CardImport rows were (a vanilla character shader without a fitted replacement FAILs, a vanilla Studio / map shader or a mip
# assertion WARNs) and feed the summary's shader and patched-texture tables. A native crash (AX6): Spike\out\allcards\
# allcards_current.txt names the file in progress - the part resumes at the next file and the crashed file runs alone (-only);
# the row FAILs naming it.
function Read-AllCardsPart([string]$rep) {
    $o = @{ Summary = $null; Pass = 0; Fail = 0; S1 = @(0, 0, 0, 0, 0, 0); G1 = @(0, 0, 0, 0); S2 = @(0, 0, 0, 0, 0); Import = @(0, 0); P1 = @(0, 0, 0, 0, 0, 0)
        Coords = @(0, 0); Steps = [ordered]@{}; FailLines = @(); Census = @(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0); CensusSeen = $false }
    if (-not $rep -or -not (Test-Path -LiteralPath $rep)) { return $o }
    foreach ($l in Get-Content -LiteralPath $rep -Encoding UTF8) {
        if ($l -match '^SUMMARY: (\d+) PASS, (\d+) FAIL') { $o.Summary = $l.Trim(); $o.Pass = [int]$Matches[1]; $o.Fail = [int]$Matches[2] }
        if ($l -like 'FAIL *') { $o.FailLines += $l.Trim() }
        if ($l -match 'S1: snapshot = baseline.*?(\d+) equal, (\d+) differ, (\d+) without a baseline, (\d+) failed, (\d+) not character cards, of (\d+) files') {
            $o.S1 = @(1..6 | ForEach-Object { [int]$Matches[$_] }) }
        if ($l -match 'G1: .*?cards failing (\d+) of (\d+); slots (\d+), .*dead \(owned, not drawn\) (\d+)') { $o.G1 = @(1..4 | ForEach-Object { [int]$Matches[$_] }) }
        if ($l -match 'S2: morph.*?(\d+) equal, (\d+) differ, (\d+) failed of (\d+) pairs; rebuilt by rule (\d+)') { $o.S2 = @(1..5 | ForEach-Object { [int]$Matches[$_] }) }
        if ($l -match 'import: every file .*?(\d+) passed, (\d+) failed') { $o.Import = @([int]$Matches[1], [int]$Matches[2]) }
        if ($l -match 'P1: .*?(\d+) passed, (\d+) failed; cards (\d+), compared (\d+).*?rows (\d+), rows that differ (\d+)') { $o.P1 = @(1..6 | ForEach-Object { [int]$Matches[$_] }) }
        if ($l -match 'coordinates: every coordinate .*?(\d+) passed, (\d+) failed') { $o.Coords = @([int]$Matches[1], [int]$Matches[2]) }
        if ($l -match 'import census: character cards (\d+) female, (\d+) male; coordinates (\d+); rejected character cards (-?\d+), coordinates (-?\d+); accessory\.type120 cards (\d+), coordinates (\d+); coord\.sex (\d+) / (\d+) / (\d+); float\.negativeZero vanilla (\d+)') {
            $o.Census = @(1..11 | ForEach-Object { [long]$Matches[$_] }); $o.CensusSeen = $true }
        if ($l -match '^minutes per step: (.*); wall') {
            foreach ($kv in $Matches[1] -split ', ') { if ($kv -match '^(.+) ([\d.]+)$') { $o.Steps[$Matches[1]] = [double]::Parse($Matches[2], [Globalization.CultureInfo]::InvariantCulture) } }
        }
    }
    return $o
}
Row 'AllCards'              full 'cards-full,maker,import,chara-build' -TimeoutMin 150 -Run {
    $id = 'AllCards'
    $t0 = Get-Date
    $coord = if ($WholeSuite) { @() } else { @('-coordEvery', '3') }
    $cur = Join-Path $SpikeOut 'allcards\allcards_current.txt'
    Remove-Item -LiteralPath $cur -Force -ErrorAction SilentlyContinue
    $files = 0
    if ($GameRoot) { foreach ($sx in $Targets.cards.female, $Targets.cards.male) { $files += (Get-CardList (Join-Path $GameRoot ("UserData\" + ([string]$sx).Replace('/', '\')))).Count } }
    if ($files -eq 0) { Add-Result $id 'FAIL' 0 'no card files (Config\settings.local.json hs2Root, Tools\targets.json cards)' $null; return }
    $plan = @()
    for ($f = 0; $f -lt $files; $f += 200) { $plan += , @("cards_$f", $f, [Math]::Min(200, $files - $f), @('-from', "$f", '-limit', "$([Math]::Min(200, $files - $f))", '-noCoords')) }
    foreach ($cp in 'import', 'female', 'male') { $plan += , @("coords_$cp", -1, 0, (@('-coordsOnly', '-coordPart', $cp) + $coord)) }
    $parts = @(); $min = 0.0; $res = 'PASS'; $crashes = @(); $imp = @{}
    foreach ($p in $plan) {
        $tag = $p[0]; $dir = Join-Path $OutDir "AllCards.$tag"
        $r = Invoke-Unity "$id.$tag" 'AllCardsTest.Run' (@($p[3]) + @('-out', $dir)) $false $null 90
        $min += $r.Minutes
        $o = Read-AllCardsPart (Join-Path $dir 'allcards_report.txt')
        if ($r.Code -ne 0 -or -not $o.Summary -or $o.Fail -gt 0) { $res = 'FAIL' }
        $parts += , @($tag, $r.Code, $o, $r.Minutes)
        # AX6: a native crash inside a card part resumes after the crashed file, which then runs alone
        $end = $p[1] + $p[2]
        for ($k = 1; $r.Code -ne 0 -and $p[1] -ge 0 -and (Test-Path -LiteralPath $cur) -and $k -le 5; $k++) {
            $c = @((Get-Content -LiteralPath $cur -Encoding UTF8 | Select-Object -First 1) -split "`t")
            Remove-Item -LiteralPath $cur -Force
            $idx = [int]$c[0]; $rel = if ($c.Count -ge 2) { $c[1] } else { '?' }
            $crashes += "file $idx ($rel)"
            $Notes.Add("AllCards crashed natively at file $idx ($rel) in part $tag; resumed at file $($idx + 1)")
            $ra = Invoke-Unity "$id.$tag.alone$k" 'AllCardsTest.Run' @('-only', $rel, '-out', (Join-Path $OutDir "AllCards.$tag.alone$k")) $false $null 30
            $min += $ra.Minutes
            if ($idx + 1 -ge $end) { break }
            $rdir = Join-Path $OutDir "AllCards.$tag.resume$k"
            $r = Invoke-Unity "$id.$tag.resume$k" 'AllCardsTest.Run' @('-from', "$($idx + 1)", '-limit', "$($end - $idx - 1)", '-noCoords', '-out', $rdir) $false $null 90
            $min += $r.Minutes
            $parts += , @("$tag.resume$k", $r.Code, (Read-AllCardsPart (Join-Path $rdir 'allcards_report.txt')), $r.Minutes)
        }
        foreach ($sx in 'female', 'male') {
            $src = Join-Path $dir "allcards_cardimport_$sx.txt"
            if (-not (Test-Path -LiteralPath $src)) { continue }
            $o2 = Read-Import $src
            if ($o2.cards -eq 0) { continue }
            $imp[$sx] = if ($imp[$sx]) { Merge-Import $imp[$sx] $o2 } else { $o2 }
        }
    }
    # the sums over the parts
    $s1 = @(0, 0, 0, 0, 0, 0); $g1 = @(0, 0, 0, 0); $s2 = @(0, 0, 0, 0, 0); $ip = @(0, 0); $p1 = @(0, 0, 0, 0, 0, 0); $co = @(0, 0); $steps = [ordered]@{}
    foreach ($q in $parts) {
        $o = $q[2]
        for ($i = 0; $i -lt 6; $i++) { $s1[$i] += $o.S1[$i]; $p1[$i] += $o.P1[$i] }
        for ($i = 0; $i -lt 4; $i++) { $g1[$i] += $o.G1[$i] }
        for ($i = 0; $i -lt 5; $i++) { $s2[$i] += $o.S2[$i] }
        $ip[0] += $o.Import[0]; $ip[1] += $o.Import[1]; $co[0] += $o.Coords[0]; $co[1] += $o.Coords[1]
        foreach ($kv in $o.Steps.GetEnumerator()) { $steps[$kv.Key] = [double]$steps[$kv.Key] + $kv.Value }
    }
    $pf = @($parts | Where-Object { $_[1] -ne 0 -or $_[2].Fail -gt 0 -or -not $_[2].Summary } | ForEach-Object { "$($_[0]): exit $($_[1]); $(if ($_[2].Summary) { $_[2].Summary } else { 'no report' })" + $(if ($_[2].FailLines.Count) { ' - ' + ($_[2].FailLines -join ' / ') } else { '' }) })
    $line = "$($parts.Count) parts ($files card files; $(if ($WholeSuite) { 'every coordinate' } else { 'coordinates every third (impact run)' })); " +
        "S1 $($s1[0]) equal, $($s1[1]) differ, $($s1[2]) without a baseline, $($s1[3]) failed, $($s1[4]) not character cards, of $($s1[5]) files; " +
        "G1 failing $($g1[0]) of $($g1[1]), slots $($g1[2]), dead $($g1[3]); S2 $($s2[0]) equal, $($s2[1]) differ, $($s2[2]) failed of $($s2[3]) pairs ($($s2[4]) by rule); " +
        "import $($ip[0]) passed, $($ip[1]) failed; P1 $($p1[0]) passed, $($p1[1]) failed, cards $($p1[2]), compared $($p1[3]), rows $($p1[4]), rows that differ $($p1[5]); " +
        "coordinates $($co[0]) passed, $($co[1]) failed; minutes per step " + (($steps.GetEnumerator() | ForEach-Object { "$($_.Key) {0:N1}" -f $_.Value }) -join ', ') +
        "; part minutes " + (($parts | ForEach-Object { "$($_[0]) {0:N1}" -f $_[3] }) -join ', ')
    if ($s1[1] -gt 0 -or $s1[2] -gt 0 -or $s1[3] -gt 0 -or $s2[1] -gt 0 -or $s2[2] -gt 0 -or $ip[1] -gt 0 -or $p1[1] -gt 0 -or $co[1] -gt 0 -or $g1[0] -gt 0) { $res = 'FAIL' }
    if ($pf.Count) { $line += '; failing parts: ' + ($pf -join ' | ') }
    if ($crashes.Count) { $res = 'FAIL'; $line += '; native crashes: ' + ($crashes -join ', ') }
    # the A1 counts and the A5 census of the import, summed over the parts
    $cs = @(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
    foreach ($q in $parts) { for ($i = 0; $i -lt 11; $i++) { $cs[$i] += $q[2].Census[$i] } }
    $line += "; A1 / A5 census: character cards $($cs[0]) + $($cs[1]), coordinates $($cs[2]), rejected $($cs[3]) / $($cs[4]), type120 $($cs[5]) / $($cs[6]), coord.sex $($cs[7]) / $($cs[8]) / $($cs[9]), negativeZero $($cs[10])"
    if ($crashes.Count -eq 0) {
        # the pins of ImportTest.End (full)
        $miss = @()
        $unseen = @($parts | Where-Object { -not $_[2].CensusSeen } | ForEach-Object { $_[0] })
        if ($unseen.Count) { $miss += 'no census line in ' + ($unseen -join ', ') }
        if ($cs[0] -ne 859 -or $cs[1] -ne 98) { $miss += "character cards $($cs[0]) + $($cs[1]) (859 + 98)" }
        if ($cs[2] -ne 1123) { $miss += "coordinates $($cs[2]) (1123)" }
        if ($cs[3] -ne 0 -or $cs[4] -ne 0) { $miss += "rejected $($cs[3]) / $($cs[4]) (0 / 0)" }
        if ($cs[5] -ne 3 -or $cs[6] -ne 39) { $miss += "accessory.type120 $($cs[5]) / $($cs[6]) (3 / 39)" }
        if ($cs[7] -ne 616 -or $cs[8] -ne 397 -or $cs[9] -ne 110) { $miss += "coord.sex $($cs[7]) / $($cs[8]) / $($cs[9]) (616 / 397 / 110)" }
        if ($cs[10] -lt 899) { $miss += "float.negativeZero $($cs[10]) (>= 899)" }
        if ($miss.Count) { $res = 'FAIL'; $line += '; A1 / A5 census FAIL: ' + ($miss -join ', ') }
    }
    else { $line += '; A1 / A5 census not judged (native crash)' }
    $merged = $null
    foreach ($sx in 'female', 'male') {
        if (-not $imp[$sx]) { continue }
        $j = Judge-Import $imp[$sx] 0
        $line += "; CardImport.${sx}: $($j.Text)"
        if ($j.Result -eq 'FAIL') { $res = 'FAIL' } elseif ($j.Result -eq 'WARN' -and $res -eq 'PASS') { $res = 'WARN' }
        $merged = if ($merged) { Merge-Import $merged $imp[$sx] } else { $imp[$sx] }
    }
    $Results.Add([pscustomobject]@{ Test = $id; Result = $res; Minutes = ((Get-Date) - $t0).TotalMinutes; Numbers = $line; Report = $null; Import = $merged })
    $color = switch ($res) { 'PASS' { 'Green' } 'WARN' { 'Yellow' } default { 'Red' } }
    Write-Host ("[run_tests]          {0,-26} {1} ({2:N1} min) {3}" -f $id, $res, ((Get-Date) - $t0).TotalMinutes, $line) -ForegroundColor $color
}
# The CardImport rows (every card headless, 30 motion steps; .doc: through the importer and the document build): opt-in since
# Phase 5.2 (AllCards covers them; since the card path left the tests both are document builds)
Row 'CardImport.female'     full 'cards-full' -OptIn             -Run { Invoke-CardImport 'CardImport.female' $Targets.cards.female $false }
Row 'CardImport.male'       full 'cards-full' -OptIn             -Run { Invoke-CardImport 'CardImport.male' $Targets.cards.male $false }
Row 'CardImport.female.doc' full 'cards-full' -OptIn             -Run { Invoke-CardImport 'CardImport.female.doc' $Targets.cards.female $false @('-source', 'document') }
Row 'CardImport.male.doc'   full 'cards-full' -OptIn             -Run { Invoke-CardImport 'CardImport.male.doc' $Targets.cards.male $false @('-source', 'document') }

# ---- the pre-upload texture check (Phase 5.2 package C; headless, -Full): the checks that
# replaced the thumbnail guard step and the TextureRepair row (TC1 is Mono.content). TextureCheckTest.parity (TC2): the check's
# patch of every bundle of the repair index against Tools\texguard_repair.py's copy, texture by texture (-cross <dir> of
# texguard_repair.py --cross-check is a manual extra: every object byte-equal); .load (TC3): every patch / patch-grey bundle
# opened through the catalog and every Texture2D loaded (0 mip assertions, 0 size errors); .cards (TC5): the guard-engaged
# cards with the repaired copies off = their S1 baselines; .cache (TC6): the verdict cache; .quarantine: the crash quarantine
# in one process (QC1-QC4; the real crash and the start after it, -phase crash / after, are a manual pair); .mesh: the
# truncated meshes completed, every prefab of the effects pack loads; .cost (TC7): the first checks, then a second session
# from the verdict cache (>= 99 %)
# Phase 7.4a: no row rebuilds the Python side's copies (Cache\texguard, about 6.9 GB; Tools\texguard_repair.py --force by hand). Without the index or
# with indexed copies gone the row is not started: WARN "not run: Cache/texguard missing (...)" with the command, instead of a FAIL per bundle.
function Get-TexguardGap([string]$dir) {
    $idx = Join-Path $dir 'repaired.tsv'
    if (-not (Test-Path -LiteralPath $idx)) { return 'no repaired.tsv' }
    $lines = @(Get-Content -LiteralPath $idx -Encoding UTF8 | Where-Object { $_ -and -not $_.StartsWith('#') })
    if ($lines.Count -eq 0) { return 'repaired.tsv lists no copy' }
    $gone = @($lines | Where-Object { $f = @($_ -split "`t"); $f.Count -lt 2 -or -not $f[1] -or -not (Test-Path -LiteralPath (Join-Path $dir ($f[1] -replace '/', '\'))) })
    if ($gone.Count) { return "$($gone.Count) of $($lines.Count) indexed copies absent" }
    return $null
}
Row 'TextureCheckTest.parity' full 'content' -Run {
    $gap = Get-TexguardGap (Join-Path $CacheDir 'texguard')
    if ($gap) { Add-Result 'TextureCheckTest.parity' 'WARN' 0 "not run: Cache/texguard missing ($gap); run python -I Tools\texguard_repair.py --force by hand (it rebuilds the copies, about 6.9 GB)" $null; return }
    Invoke-Simple 'TextureCheckTest.parity' 'TextureCheckTest.RunParity' @() $false 'Spike\out\texcheck\texcheck_parity_report.txt' $false 30
}
Row 'TextureCheckTest.load'   full 'content,items,maps'          'TextureCheckTest.RunLoad' @() 'Spike\out\texcheck\texcheck_load_report.txt' -TimeoutMin 45
Row 'TextureCheckTest.cards'  full 'content,chara-build,maker'   'TextureCheckTest.RunCards' @() 'Spike\out\texcheck\texcheck_cards_report.txt' -TimeoutMin 30
Row 'TextureCheckTest.cache'  full 'content'                     'TextureCheckTest.RunCache' @() 'Spike\out\texcheck\texcheck_cache_report.txt' -TimeoutMin 15
Row 'TextureCheckTest.quarantine' full 'content'                 'TextureCheckTest.RunQuarantine' @() 'Spike\out\texcheck\texcheck_quarantine_unit_report.txt' -TimeoutMin 15
Row 'TextureCheckTest.mesh'   full 'content,items'               'TextureCheckTest.RunMesh' @() 'Spike\out\texcheck\texcheck_mesh_report.txt' -TimeoutMin 15
Row 'TextureCheckTest.cost'   full 'content' -Run {
    $id = 'TextureCheckTest.cost'
    $t0 = Get-Date
    $r1 = Invoke-Unity "$id.first" 'TextureCheckTest.RunCost' @() $false 'Spike\out\texcheck\texcheck_cost_report.txt' 20
    $s1 = Read-Summary $r1.Report
    $r2 = Invoke-Unity "$id.cached" 'TextureCheckTest.RunCost' @('-expect', 'cached') $false 'Spike\out\texcheck\texcheck_cost_report.txt' 20
    $s2 = Read-Summary $r2.Report
    $res = if ((Judge $r1 $s1) -eq 'PASS' -and (Judge $r2 $s2) -eq 'PASS') { 'PASS' } else { 'FAIL' }
    Add-Result $id $res ((Get-Date) - $t0).TotalMinutes ("first session: $(if ($r1.Code) { "exit $($r1.Code); " })$($s1.Line); second (from the cache): $(if ($r2.Code) { "exit $($r2.Code); " })$($s2.Line)") $r2.Report
}

# ---- bundle ownership, the LRU and the byte budget (Phase 5.2 package O; -Full): BO2-BO7,
# BOL, BOP, BOS, BOD headless (BO6: the S1 set built twice, once with a budget of 0, an eviction and an unload between every card);
# .maps: BOM in play mode (headless, -NoQuit): a replaced map releases its owner and counts as a destroyed realization. BO1 is
# Mono.content; BO8 / BO9 are AssetRedirectTest and ThumbGuardTest.
Row 'BundleOwnershipTest'      full 'content,maker,chara-build,items' 'BundleOwnershipTest.Run' @() 'Spike\out\bundles\bundle_ownership_report.txt' -TimeoutMin 30
Row 'BundleOwnershipTest.maps' full 'content,maps'               'BundleOwnershipTest.RunMaps' @() 'Spike\out\bundles\bundle_maps_report.txt' -NoQuit -TimeoutMin 20

# ---- graphics group (not with -Quick). The render and capture rows pass -syncShaders (Editor/BatchShaderCompile.cs: in that
# process shader variants compile before their first draw instead of drawing the Editor's placeholder; Phase 5.2, l.663);
# the .timing rows never do (their medians are warm and must not include the compile).
Row 'CharaRenderTest'     graphics 'chara-render,shaders' -DevInputs 'Tools/targets.json' -Run {
    $r = Invoke-Unity 'CharaRenderTest' 'CharaRenderTest.Run' @('-targets', '-urp', '-diff', '-syncShaders') $true 'Spike\out\chara\render_report_targets.txt'
    $res = 'FAIL'; $txt = "exit $($r.Code); no report"
    if ($r.Report) {
        $lines = Get-Content -LiteralPath $r.Report -Encoding UTF8
        $built = @($lines | Where-Object { $_ -match '^== .+: built in' }).Count
        $failed = @($lines | Where-Object { $_ -match 'BUILD FAILED' }).Count
        $fb = @{}
        foreach ($l in $lines) {
            if ($l -match '^   fallback \(URP/Lit\) shaders: (.+)$' -and $Matches[1] -ne 'none') {
                foreach ($e in $Matches[1] -split ', ') { if ($e -match '^(.+) x(\d+)$') { $fb[$Matches[1]] = 1 + [int]($fb[$Matches[1]]) } }
            }
        }
        $vanilla = @($fb.Keys | Where-Object { $VanillaShaders[$_] -eq 'chara' })
        $res = if ($r.Code -ne 0 -or $failed -gt 0 -or $built -lt @($Targets.visual.PSObject.Properties).Count -or $vanilla.Count -gt 0) { 'FAIL' } elseif ($fb.Count -gt 0) { 'WARN' } else { 'PASS' }
        $txt = "cards built $built, build failures $failed, unfitted (URP/Lit fallback) shaders $($fb.Count)" + $(if ($fb.Count) { ': ' + ($fb.Keys -join ', ') } else { '' })
    }
    Add-Result 'CharaRenderTest' $res $r.Minutes $txt $r.Report
}
Row 'RenderPipelineTest'       graphics 'shaders,chara-render,items,maps,player' 'RenderPipelineTest.Run' @('-syncShaders') 'Spike\out\render\render_pipeline_report.txt' -NoQuit -TimeoutMin 30
Row 'LookTest.render'          graphics 'motion,chara-render'    'LookTest.Run' @('-render', '-syncShaders') 'Spike\out\motion\look_report.txt'
Row 'ExpressionTest.render'    graphics 'motion,chara-render'    'ExpressionTest.Run' @('-render', '-syncShaders') 'Spike\out\motion\face_report.txt'
Row 'AnimationTest.render'     graphics 'motion,chara-render'    'AnimationTest.Run' @('-render', '-syncShaders') 'Spike\out\motion\anim_report.txt'
Row 'SaveFormatTest.render'    graphics 'save,chara-render'      'SaveFormatTest.RunGraphics' @('-syncShaders') 'Spike\out\save\saveformat_graphics_report.txt'
Row 'SceneRuntimeTest.render'  graphics 'scene,chara-render'     'SceneRuntimeTest.RunRender' @('-syncShaders') 'Spike\out\scene\scene_runtime_render_report.txt'
Row 'ItemTest.render'          graphics 'items,shaders'          'ItemTest.RunRender' @('-syncShaders') 'Spike\out\items\item_render_report.txt'
Row 'CharaDocBuildTest.render' graphics 'import,chara-render'    'CharaDocBuildTest.RunRender' @('-syncShaders') 'Spike\out\import\docbuild_render_report.txt' -DevInputs 'Tools/targets.json'
Row 'SceneRuntimeTest.play'    graphics 'scene,maps,chara-build' 'SceneRuntimeTest.RunPlay' @() 'Spike\out\scene\scene_runtime_play_report.txt' -NoQuit
Row 'MapShaderTest'            graphics 'maps,shaders'           'MapShaderTest.Run' @() 'Spike\out\maps\map_shader_report.txt'
Row 'MapShaderTest.probe'      graphics 'maps,shaders'           'MapShaderTest.RunProbe' @() 'Spike\out\maps\map_shader_probe.txt' -NoQuit -TimeoutMin 30
Row 'ModShaderTest'            graphics 'shaders'                'ModShaderTest.Run' @() 'Spike\out\modshaders\mod_shader_report.txt' -TimeoutMin 30
Row 'MapRenderTest'            graphics 'maps,shaders'           'MapRenderTest.Run' @('-syncShaders') 'Spike\out\maps\map_render_report.txt' -NoQuit -TimeoutMin 40
# MapRenderTest.hand (Phase 7.4a package C, the review's hand checks 9 and 10): Editor play with the app's URP asset, maps without characters, renders read
# back into memory only (no image file): HC9 map 29's mirror through a camera whose viewport is a sub-rectangle of its target against the full-window view
# of the same pose (inside the mirror's footprint mean |d| <= 2 and <= 1 % of pixels over 24; a mirrors-not-rendered control must exceed that), HC10 map 0's
# SpeedTree billboards after a second load asked for while the first one unloads (counts, live mapped materials, the billboards-only view; hiding them as
# the control). About 1 min (checks 9 s).
Row 'MapRenderTest.hand'       graphics 'maps,shaders'           'MapRenderHandTest.Run' @('-syncShaders') 'Spike\out\maps\map_hand_report.txt' -NoQuit -TimeoutMin 20
Row 'EffectsTest'              graphics 'effects'                'EffectsTest.Run' @() 'Spike\out\effects\effects_report.txt'
Row 'EffectsTest.render'       graphics 'effects,player'         'EffectsTest.RunRender' @('-syncShaders') 'Spike\out\effects\effects_render_report.txt' -NoQuit -TimeoutMin 30
Row 'EffectsTest.play'         graphics 'effects,maps,save'      'EffectsTest.RunPlay' @() 'Spike\out\effects\effects_play_report.txt' -NoQuit -TimeoutMin 30
Row 'DofTest.render'           graphics 'effects,shaders'        'DofTest.RunRender' @('-syncShaders') 'Spike\out\effects\dof_report.txt' -TimeoutMin 20
Row 'SceneTexturesTest.render' graphics 'effects,shaders,maps,chara-render' 'SceneTexturesTest.RunRender' @('-syncShaders') 'Spike\out\effects\scene_textures_report.txt' -TimeoutMin 20
Row 'SceneTexturesTest.play'   graphics 'effects,maps,items,shaders' 'SceneTexturesTest.RunPlay' @() 'Spike\out\effects\scene_textures_play_report.txt' -NoQuit -TimeoutMin 30
Row 'SkyAmbientTest'           graphics 'effects,shaders'        'SkyAmbientTest.Run' @() 'Spike\out\effects\sky_ambient_report.txt' -TimeoutMin 20
Row 'SkyAmbientTest.render'    graphics 'effects,shaders,chara-render' 'SkyAmbientTest.RunRender' @('-syncShaders') 'Spike\out\effects\sky_ambient_render_report.txt' -TimeoutMin 20
Row 'SkyAmbientTest.play'      graphics 'effects,maps'           'SkyAmbientTest.RunPlay' @() 'Spike\out\effects\sky_ambient_play_report.txt' -NoQuit -TimeoutMin 30
# StreakProbe.check (after 1.1.0, package R): the visual targets built and drawn Built-in (HS2's
# chara light biases) and URP (the app's chara light biases), shadows on / off: the self-shadow streaks along the edge loops
# within Built-in's plus a margin, the contact shadows' IoU / leak; images under Spike\out\streaks\check, judged by numbers;
# about 2.5 min
Row 'StreakProbe.check'        graphics 'effects,chara-render'   'StreakProbe.RunCheck' @('-syncShaders') 'Spike\out\streaks\check\streak_check.txt' -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# MeReportTest.play (Phase 5.R package N): Editor play with the UI, port 17623 - NG1-NG4, the
# me.shaderUnavailable finding of MaterialEditor swaps HS2Next cannot draw (the vanilla skin kept, the inspector badge and line)
Row 'MeReportTest.play'        graphics 'chara-build,ui,effects,materials' 'MeReportTest.RunPlay' @() 'Spike\out\mereport\me_report_play.txt' -NoQuit -TimeoutMin 20
Row 'BridgeAcceptance.play'    graphics 'bridge,maps,items,chara-render,shaders,scene,save,effects,pose' 'BridgeTest.RunPlay' @() 'Spike\out\bridge\bridge_play_report.txt' -NoQuit -TimeoutMin 30
Row 'BridgeAcceptance.play.ui' graphics 'ui,bridge,routes,capture' 'BridgeTest.RunPlayUi' @() 'Spike\out\bridge\bridge_play_ui1_report.txt' -NoQuit -TimeoutMin 35
Row 'UiPanelsTest.play'        graphics 'ui,bake'                'UiPanelsTest.Run' @() 'Spike\out\ui\ui_panels_report.txt' -NoQuit -TimeoutMin 30
Row 'MakerListTest.thumbs'     graphics 'maker,ui'               'MakerListTest.Thumbs' @() 'Spike\out\maker\maker_thumbs_report.txt' -NoQuit -TimeoutMin 20
# v0.3 trial 2 (package G): ThumbGuardTest.play - Darkruler 2B's 512 x 511 DXT5 head thumbnail refused by its header without
# the guard's records and loaded from the repaired copy with them, every block-size thumbnail of the census loaded without an
# RGBA32 fallback; .clash - two thumbnail bundles with one internal name (unloading one leaves the other readable);
# ThumbScroll.play - TS: every thumbnail list of every Maker page scrolled to its end through ui.* for both SFW targets,
# every thumbnail from its bundle (-thumbDiskCache off), nothing pending, no fallback / failed read / mip assert / device loss
Row 'ThumbGuardTest.play'      graphics 'maker,ui' -Run {
    Invoke-ThumbGuardRow 'ThumbGuardTest.play' 'ThumbGuardTest.RunPlay' @('-census', (Join-Path $ThumbGuardAll 'defects.tsv')) $true 'Spike\out\maker\thumb_guard_play_report.txt' $true 15
}
Row 'ThumbGuardTest.clash'     graphics 'maker,ui'               'ThumbGuardTest.RunClash' @() 'Spike\out\maker\thumb_guard_clash_report.txt' -NoQuit -TimeoutMin 10
# (ThumbScroll.play runs in the whole suite only since Phase 5.2: an impact -Full keeps ThumbScroll.player)
Row 'ThumbScroll.play'         graphics 'maker,ui,bridge'        'BridgeTest.RunPlayThumbs' @('-thumbDiskCache', 'off') 'Spike\out\bridge\bridge_play_ts_report.txt' -NoQuit -TimeoutMin 30 -WholeSuite
Row 'MakerEditTest.leak'       graphics 'maker,scene'            'MakerEditTest.RunLeak' @() 'Spike\out\maker\maker_leak_report.txt' -TimeoutMin 40
Row 'MakerEditTest.timing'     graphics 'maker,scene'            'MakerEditTest.RunTiming' @() 'Spike\out\maker\maker_timing_report.txt' -TimeoutMin 30
Row 'MakerAcceptTest.s3'      graphics 'maker,chara-render'     'MakerAcceptTest.RunS3' @('-syncShaders') 'Spike\out\maker\maker_s3_report.txt' -TimeoutMin 40
Row 'MakerAcceptTest.timing'  graphics 'maker'                  'MakerAcceptTest.RunT' @() 'Spike\out\maker\maker_t_report.txt' -TimeoutMin 30
# MakerFaceTest.render and .timing run in separate Unity processes (one process running both lost its D3D12 device, 887a0005)
Row 'MakerFaceTest.render'   graphics 'maker,chara-render'     'MakerFaceTest.RunRender' @('-syncShaders') 'Spike\out\maker\maker_face_render_report.txt' -TimeoutMin 30
Row 'MakerFaceTest.timing'   graphics 'maker'                  'MakerFaceTest.RunTiming' @() 'Spike\out\maker\maker_face_timing_report.txt' -TimeoutMin 30
# MakerBodyTest.render and .timing likewise (Phase 4.2); .timing runs its edit-mode part, then (-play, -NoQuit) the play-mode
# part of UB2 in the same process: the row reads both reports (maker_body_timing_report.txt, maker_body_timing_play_report.txt)
Row 'MakerBodyTest.render'   graphics 'maker,chara-render'     'MakerBodyTest.RunRender' @('-syncShaders') 'Spike\out\maker\maker_body_render_report.txt' -TimeoutMin 30
Row 'MakerBodyTest.timing'   graphics 'maker' -Run {
    $id = 'MakerBodyTest.timing'
    $editRep = Join-Path $Project 'Spike\out\maker\maker_body_timing_report.txt'
    $t0 = (Get-Date).ToUniversalTime()
    $r = Invoke-Unity $id 'MakerBodyTest.RunTiming' @('-play') $true 'Spike\out\maker\maker_body_timing_play_report.txt' 40 $true
    $play = Read-Summary $r.Report
    $edit = @{ Result = 'FAIL'; Line = 'no edit-mode report written' }
    if ((Test-Path $editRep) -and (Get-Item $editRep).LastWriteTimeUtc -gt $t0) {
        $copy = Join-Path $OutDir ('{0}__{1}' -f $id, (Split-Path -Leaf $editRep))
        Copy-Item -LiteralPath $editRep -Destination $copy -Force
        $edit = Read-Summary $copy
    }
    $res = Judge $r $play
    if ($edit.Result -ne 'PASS') { $res = 'FAIL' }
    $line = "edit: $($edit.Line); play: $($play.Line)"; if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
    Add-Result $id $res $r.Minutes $line $r.Report
}
# MakerHairTest.render and .timing likewise, each in its own Unity process (Phase 4.3)
Row 'MakerHairTest.render'   graphics 'maker,chara-render'     'MakerHairTest.RunRender' @('-syncShaders') 'Spike\out\maker\maker_hair_render_report.txt' -TimeoutMin 30
Row 'MakerHairTest.timing'   graphics 'maker'                  'MakerHairTest.RunTiming' @() 'Spike\out\maker\maker_hair_timing_report.txt' -TimeoutMin 30
# MakerClothesTest.render and .timing likewise, each in its own Unity process (Phase 4.4)
Row 'MakerClothesTest.render' graphics 'maker,chara-render'    'MakerClothesTest.RunRender' @('-syncShaders') 'Spike\out\maker\maker_clothes_render_report.txt' -TimeoutMin 30
Row 'MakerClothesTest.timing' graphics 'maker'                 'MakerClothesTest.RunTiming' @() 'Spike\out\maker\maker_clothes_timing_report.txt' -TimeoutMin 30
# MakerAccessoriesTest.render and .timing likewise, each in its own Unity process (Phase 4.5)
Row 'MakerAccessoriesTest.render' graphics 'maker,chara-render' 'MakerAccessoriesTest.RunRender' @('-syncShaders') 'Spike\out\maker\maker_accessories_render_report.txt' -TimeoutMin 30
Row 'MakerAccessoriesTest.timing' graphics 'maker'             'MakerAccessoriesTest.RunTiming' @() 'Spike\out\maker\maker_accessories_timing_report.txt' -TimeoutMin 30
# MakerFileTest.render and .timing likewise, each in its own Unity process (Phase 4.6 package A: VT4 / VT5, VU1-VU4)
Row 'MakerFileTest.render'   graphics 'maker,chara-render,save' 'MakerFileTest.RunRender' @('-syncShaders') 'Spike\out\maker\maker_file_render_report.txt' -TimeoutMin 30
Row 'MakerFileTest.timing'   graphics 'maker'                  'MakerFileTest.RunTiming' @() 'Spike\out\maker\maker_file_timing_report.txt' -TimeoutMin 30
# MosaicTest.render and .timing (5.M package R), each in its own Unity process (a render and a timing suite never share
# one): MR1-MR5 keep every image in memory (code-made marker textures judged by pixel counts; nothing is written), MR6
# the costs of methods (a) and (b)
Row 'MosaicTest.render'    graphics 'chara-render,shaders,effects,capture,materials,wet,ragdoll,bake' 'MosaicTest.RunRender' @('-syncShaders') 'Spike\out\maker\mosaic_render_report.txt' -TimeoutMin 30
# MosaicTest.render.sweep (Phase 6.4 package R; opt-in, about 4 min, GPU lock): MO6all, the body skin on every shader a material
# edit can pick, at its default queue and at 5000, three angles: the members draw and 0 marker pixels show in a mask fixed with the card's own skin. Images
# stay in memory. A shader that joins the candidates (MaterialShaders) is covered by this row and not by the default MosaicTest.render: run it after adding
# one. -budgetMin N sets when the angles drop. It writes the same report as MosaicTest.render
Row 'MosaicTest.render.sweep' graphics 'materials,chara-render,shaders' 'MosaicTest.RunRender' @('-syncShaders', '-only', 'MO6all') 'Spike\out\maker\mosaic_render_report.txt' -OptIn -TimeoutMin 30
# MosaicTest.render.first (Phase 6.7 package F, opt-in, under a minute, GPU lock): RVF, the first render of a process, on its own: the default row has renders before it. -rvFirst plain, footprint, nobody or
# wide picks what the first render is (unity_batch by hand for the others); F's numbers are, the player's in RagdollCheck.player's FIRST
Row 'MosaicTest.render.first' graphics 'ragdoll,chara-render' 'MosaicTest.RunRender' @('-syncShaders', '-only', 'RVF', '-rvFirst', 'plain') 'Spike\out\maker\mosaic_render_report.txt' -OptIn -TimeoutMin 10
Row 'MosaicTest.timing'    graphics 'chara-render,effects'       'MosaicTest.RunTiming' @() 'Spike\out\maker\mosaic_timing_report.txt' -TimeoutMin 30
# LooseTextureTest.quit (Phase 4.2 package L; opt-in): play mode with web requests, loose reads and asset loads / opens of the
# Maker thumbnails in flight, then the session ends - the quit release must leave nothing in flight (the 4.2 shutdown hang).
# Pass: exit 0 within 5 min, 0 FAIL, and the Unity log holds "[thumbs] quit (" (its path is in the runner's console)
Row 'LooseTextureTest.quit'   graphics 'ui,maker' -OptIn -Run {
    $id = 'LooseTextureTest.quit'
    $r = Invoke-Unity $id 'LooseTextureTest.RunQuit' @() $true 'Spike\out\maker\loose_quit_report.txt' 5 $true
    $sum = Read-Summary $r.Report
    $log = $null
    if (Test-Path $r.Console) { $m = Select-String -LiteralPath $r.Console -Pattern '\[unity_batch\] last \d+ lines of (.+)$' | Select-Object -First 1; if ($m) { $log = $m.Matches[0].Groups[1].Value.Trim() } }
    $quit = $log -and (Test-Path $log) -and (Select-String -LiteralPath $log -SimpleMatch '[thumbs] quit (' -Quiet)
    $res = Judge $r $sum
    if (-not $quit) { $res = 'FAIL' }
    $line = $sum.Line + $(if ($quit) { '; "[thumbs] quit (" logged' } else { '; no "[thumbs] quit (" line in the log' })
    if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
    Add-Result $id $res $r.Minutes $line $r.Report
}
Row 'GizmoTest.render'         graphics 'ui,shaders'             'GizmoTest.Run' @('-syncShaders') 'Spike\out\ui\gizmo_report.txt' -NoQuit -TimeoutMin 20
Row 'CaptureTest.render'       graphics 'capture,effects,scene,player' 'CaptureTest.RunRender' @('-syncShaders') 'Spike\out\capture\capture_render_report.txt' -NoQuit -TimeoutMin 30
Row 'BackgroundTest.render'    graphics 'capture,effects,ui'     'BackgroundTest.RunRender' @('-syncShaders') 'Spike\out\capture\background_render_report.txt' -NoQuit -TimeoutMin 30
Row 'PauseTest.play'           graphics 'routes,effects,maps,ui,motion' 'PauseTest.RunPlay' @() 'Spike\out\pause\pause_play_report.txt' -NoQuit -TimeoutMin 30
Row 'RouteTest.play'           graphics 'routes,ui'              'RouteTest.RunPlay' @() 'Spike\out\routes\route_play_report.txt' -NoQuit -TimeoutMin 20
Row 'BridgeAcceptance.play.routes' graphics 'routes,bridge,capture' 'BridgeTest.RunPlayRoutes' @() 'Spike\out\bridge\bridge_play_rt1_report.txt' -NoQuit -TimeoutMin 20
# PluginLoaderTest.play (Phase 5.1 packages L and S): play mode with the UI, port 17398, -pluginsDir
# Spike\out\plugins\play (the sample and the probes; -stage re-stages it from the current builds inside the Unity process):
# T3A, PL13 UI registration, the sample's SQ5-SQ11 over HTTP, PL14 leak rows, then a second session without a domain reload (T3B)
Row 'PluginLoaderTest.play'    graphics 'plugins,ui,bridge,tools,ragdoll,cloth' 'PluginLoaderTest.Run' @('-stage') 'Spike\out\plugins\plugin_loader_play_report.txt' -NoQuit -TimeoutMin 20
# SetupTest.play (Phase 5.3 package F): Editor play with the UI, port 17398, on a fresh data root
# under Spike\out\setup (the launch override's dataRoot: the project's settings file is never written) - FR5 (skip: the Studio
# without HS2 content, the banner, setup.json skipped; -setup reopens the guide), SG1 (the settings page keeps unknown members,
# comments and order; a command-line value is locked), SG2 (an unknown key: the log line, the toast, app.settings.unknownKeys)
Row 'SetupTest.play'           graphics 'setup,ui,bridge'        'SetupTest.Run' @() 'Spike\out\setup\setup_play_report.txt' -NoQuit -TimeoutMin 20
# TimelineTest.play (Phase 6.2; packages U and W): Editor play with the app and the UI, port
# 17398; the parts are partial files found by name (Play_<part>): TU1-TU11 the Timeline panel through ui.* (the bottom region,
# New Timeline, the add-track menu, Key, key drags, eases, delete, undo / redo, play / pause / stop / Stop and keep this pose,
# scrubbing, the overridden mark, the camera controller and the gizmo rule, the strings in three languages;
# Editor/TimelineTest_Play.cs) and TW1-TW5 the frame recording (record.* on bones9 and camera_dof, the PNG headers read as numbers,
# record.json's step, the capture events of kind Record, the global pause and scene.step, one Timeline pass, the recorder's late
# point without the bridge; Editor/TimelineTest_Record.cs). The recordings go under Spike\out\timeline\play_out
Row 'TimelineTest.play'        graphics 'timeline,ui,capture,bridge,cloth' 'TimelineTest.RunPlay' @() 'Spike\out\timeline\timeline_play_report.txt' -NoQuit -TimeoutMin 25 -DevInputs 'Tools/targets.json'
# AdvancedPoseTest.play (Phase 6.3, 10.3; packages M and U): Editor play with the app and the UI, port
# 17398; the parts are partial files found by name (Play_<part>): AO2 card modifiers and corrections on unbound and bound bones,
# hand-stepped characters, AO3 a clip-bound channel, AO4 heels, the hips offset and the neck patterns, all in real frames
# (Editor/AdvancedPoseTest_Order.cs); AU1-AU9 the Advanced pose tab, the bone handle and the pick through ui.* (Editor/AdvancedPoseTest_Play.cs);
# Phase 6.3a: FM3P the bind's second read of the defaults, FM5P the mouth width bone on modifier cards, FM13 no write between steps
# (part Play_N_ModifierOrder, real frames)
Row 'AdvancedPoseTest.play'    graphics 'advancedPose,ui,motion,bridge' 'AdvancedPoseTest.RunPlay' @() 'Spike\out\advancedpose\advancedpose_play_report.txt' -NoQuit -TimeoutMin 25 -DevInputs 'Tools/targets.json'
# UiEscTest.play (Phase 6.3a; package E): Editor play with the app and the UI, port 17398: FE1 a number
# field's label drag, FE2 every handle kind, FE3 every value row, FE4 the sites with their own Esc, FE5 Esc with no drag, FI13 a hair
# bundle's and an accessory set's handle on a corrected transform; -only FE1+FE2 picks groups; about 1 min
Row 'UiEscTest.play'           graphics 'ui'                     'UiEscTest.Run' @() 'Spike\out\ui\ui_esc_report.txt' -NoQuit -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# MaterialEditTest.play (Phase 6.4; packages I, U and R): Editor play with the app and the UI, port 17410: maps
# load only in play mode, so the map groups live here (MI4, MI6 with MT7's map half, MI9, MI10, MIQ, MW4 on the largest vanilla map), with the
# Materials view (MU1-MU11, MW3, MO7, MJU), Esc during a drag on every row and target (ML7), a drag that reloads the part under the pointer (ML12), MO3's map half
# and MT9 (a sampler variant of a decoded image equal to it pixel for pixel on every mip level, read back from the GPU). Groups join through PlayGroups;
# -only MU7+ML7 picks them; -only MW4 -mw4 "<ref>" -mw4LoadSec 600 (and -only MU8 likewise) measures another map by hand. About 5 min
Row 'MaterialEditTest.play'    graphics 'materials,ui,items,maps' 'MaterialEditTest.RunPlay' @() 'Spike\out\maker\material_edit_play_report.txt' -NoQuit -TimeoutMin 25 -DevInputs 'Tools/targets.json'
# ConstraintTest.play (Phase 6.5; packages O and U): Editor play with the app and the UI, port 17829, real frames: CO0 (the pass
# against no pass, bit for bit), CO4-CO14, CO17-CO19, CX2P; the panel, the section, the marks and the popup through ui.*: CU1-CU11, CD4. Parts are partial files found by
# name (Play_<part>); -only CO4+CU2 picks groups, -report <path> keeps a run apart. About 9 min
Row 'ConstraintTest.play'      graphics 'constraints,ui,motion,bridge,timeline,ragdoll' 'ConstraintTest.RunPlay' @() 'Spike\out\constraints\constraint_play_report.txt' -NoQuit -TimeoutMin 25 -DevInputs 'Tools/targets.json'
# WetTest.render (Phase 6.6; packages R, W, C): edit mode inside the production URP asset, BR-Chan and HERO107, images in memory and judged by numbers,
# no picture is written: the drawing WD0-WD7, WD9, the mirror WO1-WO7, WO9-WO11, the rebuilds WB1-WB9, WB11, WB11a, WB14, WB15, the rig WR0, WD8, WD8a, WD8b, WD10, the file WF7, WF8, WF9b,
# the commands with a bake WR1r-WR3r, WE1r. WB5 stages the body probe under Spike\out\wet\plugins. Parts are found by name (Render_<part>); -only WD1+WB2 picks groups, -report
# <path> keeps a run apart. WD3's spill reports by WARN (bar 0.01 % of a garment's pixels). About 1 min
Row 'WetTest.render'      graphics 'wet,shaders,chara-render,capture,ragdoll' 'WetTest.RunRender' @('-syncShaders') 'Spike\out\wet\wet_render_report.txt' -TimeoutMin 25 -DevInputs 'Tools/targets.json'
# WetTest.play (Phase 6.6; packages U, M, W, R, C): Editor play with the app and the UI, port 17859, real frames: the tool input WI1-WI7 and the panel WY10,
# WY11 through ui.input, the map query WG1-WG6, WG10 on real maps, the floors WG8, WG9, WO8, WR4r. Parts are found by name (Play_<part>); -only WI1+WG1 picks groups, -report <path>
# keeps a run apart; -only WG6 -wg6 <map ref> -wg6LoadSec 700 runs the largest map. About 2.5 min
Row 'WetTest.play'        graphics 'wet,tools,ui,bridge'         'WetTest.RunPlay' @() 'Spike\out\wet\wet_play_report.txt' -NoQuit -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# RagdollTest.render (Phase 6.7; package F): edit mode inside the production URP asset, images in memory and judged by numbers, no picture is written: RD7 the splats on
# the ground, RD10 a shot's stain, RD12 the effects in a capture and in a puddle's mirror, RD8t the Editor's reading of RW8's load. -only RD7+RD12 picks groups, -report <path> keeps a run apart. About 1 min
Row 'RagdollTest.render'  graphics 'ragdoll,capture,shaders,chara-render' 'RagdollTest.RunRender' @('-syncShaders') 'Spike\out\ragdoll\ragdoll_render_report.txt' -TimeoutMin 15 -DevInputs 'Tools/targets.json'
# RagdollTest.play (Phase 6.7; packages P, G, U): Editor play with the app and the UI, port 17879, real frames and real maps: RK1 in a local scene, the ground RL1-RL3, RL5, RL6,
# RL8, RL9, RB8, RP15d, the tool RI1-RI9 through ui.input, the panel RY11+. Parts are found by name (Play_<part>); -only RK1+RL1 picks groups, -report <path> keeps a run apart. About 3 min. Never with -noUi: a row of the
# UI waits 240 s in silence for a host that does not come. The row takes the last run's layout.json away first, so that RY11 reads the path of a panel not yet registered
Row 'RagdollTest.play'    graphics 'ragdoll,tools,ui,bridge' -DevInputs 'Tools/targets.json' -Run {
    Remove-Item -LiteralPath (Join-Path $Project 'Spike\out\ragdoll\play_userdata\config\layout.json') -Force -ErrorAction SilentlyContinue
    Invoke-Simple 'RagdollTest.play' 'RagdollTest.RunPlay' @() $true 'Spike\out\ragdoll\ragdoll_play_report.txt' $true 25
}
# BakeTest.render.* (Phase 6.8; packages P, X, C, I): edit mode inside the production URP asset, BR-Chan and HERO107, images in memory and judged by numbers, no
# picture is written. A group's bakes hold about 1 GB of textures, so the groups run in Unity processes of their own, one after the other, each after 9 GB of free RAM, each writing
# Spike\out\bake\bake_render_report_<part>.txt: .look BD1, BD5, BB1; .data BD3, BD4, BD11; .parts BD6, BD13, BD7, BD8; .pose BB4, BB5; .state BD2, BD9, BD10; .own BD15 (the own mesh route); .share BB3 (textures shared by blob); .gpu BD12 (Step 0's sample of 150
# item rows: the group stops under 9 GB of free RAM with the numbered WARN BD12W1); .ops BE1r, BG1i, BU12, BU11 (the Editor's cut times; the accepted ones are BakeCheck.player's BW5), YC1 (6.10: CutPlan.Finish waits); .import
# BH2, BH4, BV7, BH3 (the old bakes' folder read in place). -Only 'BakeTest.render.*' runs them all; by hand: BakeTest.RunRender -syncShaders -only <groups> -report <path>
# (the groups' parameter is not named $only: PowerShell's dynamic scope would hand it to Want, which reads the runner's -Only)
function Invoke-BakeRender([string]$id, [string]$groups) {
    $rel = 'Spike\out\bake\bake_render_report_' + $id.Substring('BakeTest.render.'.Length) + '.txt'
    if (-not (Wait-FreeRam 9)) { Add-Result $id 'FAIL' 30 'less than 9 GB of free RAM for 30 min' $null; return }
    Invoke-Simple $id 'BakeTest.RunRender' @('-syncShaders', '-only', $groups, '-report', (Join-Path $Project $rel)) $true $rel $false 25
}
Row 'BakeTest.render.look'   graphics 'bake,capture,shaders,chara-render' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.look' 'BD1+BD5+BB1' }
Row 'BakeTest.render.data'   graphics 'bake,capture,shaders,chara-render,materials' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.data' 'BD3+BD4+BD11' }
Row 'BakeTest.render.parts'  graphics 'bake,capture,chara-render' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.parts' 'BD6+BD13+BD7+BD8' }
Row 'BakeTest.render.pose'   graphics 'bake,motion,chara-render' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.pose' 'BB4+BB5' }
Row 'BakeTest.render.state'  graphics 'bake,chara-render,wet,ragdoll' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.state' 'BD2+BD9+BD10' }
Row 'BakeTest.render.own'    graphics 'bake,chara-render' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.own' 'BD15' }
Row 'BakeTest.render.share'  graphics 'bake,chara-render' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.share' 'BB3' }
Row 'BakeTest.render.gpu'    graphics 'bake,items,capture' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.gpu' 'BD12' }
Row 'BakeTest.render.ops'    graphics 'bake,bridge,chara-render' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.ops' 'BE1r+BG1i+BU12+BU11+YC1' }
Row 'BakeTest.render.import' graphics 'bake,import,shaders' -DevInputs 'Tools/targets.json' -Run { Invoke-BakeRender 'BakeTest.render.import' 'BH2+BH4+BV7+BH3' }
# BakeTest.play (Phase 6.8; package U): Editor play with the app and the UI, port 17899, real frames: the CutTool BI1, the markers in the view and not in a capture
# BI2, the strings BY3, the lazy panels and the sections BY4, the store's list BY5 through ui.*. Parts are found by name (Play_<part>, Editor/BakeTest_Ui.cs); -only BI1+BY5 picks groups
Row 'BakeTest.play'       graphics 'bake,tools,ui,bridge'        'BakeTest.RunPlay' @() 'Spike\out\bake\bake_play_report.txt' -NoQuit -TimeoutMin 25 -DevInputs 'Tools/targets.json'
# ScriptTest.play (Phase 6.9; packages P, X, G, U): Editor play, the app started by the parts that need it on port 17919 (the UI on), real frames, BR-Chan and
# HERO107, images in memory, recorded frames counted and deleted: JP9 the failures, JC2-JC4, JC6 the generic commands, JR1, JR2 the skin in a capture, JX5r the app with bridge.enabled false,
# JR3 a recorded play, JR7 a stop during a recorded play stops its recording, JR6 the mosaic rule on a moving member through the capture paths, JD3 save and load (printed, not acceptance), JE2s, JP8s, JU1-JU5 the panel. Parts are found
# by name (Play_<part>, Editor/ScriptTest*.cs); -only JR1+JC2 picks groups, -report <path> keeps a run apart
Row 'ScriptTest.play'     graphics 'script,timeline,capture,tools,ui,cloth' 'ScriptTest.RunPlay' @() 'Spike\out\script\script_play_report.txt' -NoQuit -TimeoutMin 45 -DevInputs 'Tools/targets.json'
# ClothTest.render (Phase 7.1; package R): graphics edit mode, images in memory: ER4 drawn = data (a draped garment against a plain mesh holding the
# CPU-skinned drape), ER6 the bake of a drape, ER8 the wet film on a draped garment, EV1 the mosaic rule with cloth (Editor/MosaicTest_Cloth.cs: HERO107's top as cloth, a draped and a live garment, marker and positive
# control per moment), through CaptureService.RenderSync on the host view camera (Editor/ClothTest_Render.cs); -only ER4+EV1 picks groups
Row 'ClothTest.render'    graphics 'cloth,capture,chara-render' 'ClothTest.RunRender' @('-syncShaders') 'Spike\out\cloth\cloth_render_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# ClothTest.play (Phase 7.1, 16.1; package R): Editor play with the app on port 17989, real frames: EK8 the live clock (a pause holds, scene.step equals recorded frames, a running frame
# over maxSubsteps drops the rest), EC9 the map floor through the map query on the maps that load, EC13 the live floor following a map load and a map move, EL9 a scene with cloth saved and loaded in the app (Editor/ClothTest_Play.cs)
Row 'ClothTest.play'      graphics 'cloth,bridge' 'ClothTest.RunPlay' @() 'Spike\out\cloth\cloth_play_report.txt' -NoQuit -TimeoutMin 40 -DevInputs 'Tools/targets.json'
# DrapeTest.render (Phase 7.2; package R): graphics edit mode, images in memory only and judged by numbers: DO3 double-sided seen from behind, DO6
# the bake of a drape as drawn, DY4-DY6 the coverage textures and their pixels, DV1-DV3 the mosaic rule on drapes that expose the body (Editor/MosaicTest_Drape.cs: the walk with a
# marker and a positive control per moment; its short coverage moments per walk), DD12's captures (Editor/DrapeTest_Render.cs); -only DY4+DV1 picks groups
Row 'DrapeTest.render'    graphics 'cloth,capture,chara-render' 'DrapeTest.RunRender' @('-syncShaders') 'Spike\out\drape\drape_render_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# DrapeTest.play (Phase 7.2; package U): Editor play with the app and the UI, port 17990, real frames, BR-Chan and HERO107 with the idle row standing
# still: DF4 (with the panel's appearance and the section), DF6, DD11, DD3, DD4, DD5, DU3, DD12, DD13, DW14, DD10, DO7 through ui.input and ui.state. Parts Play_U1..U6
# (Editor/DrapeTest_Play.cs); -only DD3+DD11 picks groups, -report <path> keeps a run apart. About 1 min. The row takes the last run's layout.json away first (as RagdollTest.play),
# else DF4 reads the panel registered at start in the region the last run left it in
Row 'DrapeTest.play'      graphics 'cloth,ui,bridge' -DevInputs 'Tools/targets.json' -Run {
    Remove-Item -LiteralPath (Join-Path $Project 'Spike\out\drape\play_userdata\config\layout.json') -Force -ErrorAction SilentlyContinue
    Invoke-Simple 'DrapeTest.play' 'DrapeTest.RunPlay' @() $true 'Spike\out\drape\drape_play_report.txt' $true 30
}
# UndressTest.render (Phase 7.3; package R): graphics edit mode, images in memory only and judged by numbers: OB0g the take-off's bake
# inside one transaction, OB5 the item's mesh equals the copy at stage D, OB6 a torn garment's bake, OB8g a piece's item, OT10 coverage after a hole, the five walks OV1-OV5 of
# 15.5 (Editor/MosaicTest_Undress.cs: a marker and a positive control per moment, moments judged as visible, covered or marker only), OV6, OV7; both variants in every group
# (Editor/UndressTest_Render.cs, UndressTest_Piece.cs; Render_<part>); -only OV1+OV2 picks groups. About 8 min
Row 'UndressTest.render'  graphics 'cloth,capture,chara-render' 'UndressTest.RunRender' @('-syncShaders') 'Spike\out\undress\undress_render_report.txt' -TimeoutMin 30 -DevInputs 'Tools/targets.json'
# UndressTest.play (Phase 7.3; package U): Editor play with the app and the UI, port 17960, real frames, BR-Chan (and HERO107) added through
# the UI path with the defaults: the section «Undress, tear, grab» and the drape tool's modes through ui.input and ui.state: OP1-OP12, OP10E, OD6 (UI), OC2 (UI), OW11 (UI)
# (Editor/UndressTest_Play.cs); -only OP1+OP2 picks groups, -report <path> keeps a run apart. About 2 min of play. The row takes the last run's layout.json away first
Row 'UndressTest.play'    graphics 'cloth,ui,bridge' -DevInputs 'Tools/targets.json' -Run {
    Remove-Item -LiteralPath (Join-Path $Project 'Spike\out\undress\play_userdata\config\layout.json') -Force -ErrorAction SilentlyContinue
    Invoke-Simple 'UndressTest.play' 'UndressTest.RunPlay' @() $true 'Spike\out\undress\undress_play_report.txt' $true 40
}
# TearLookTest.render.* (Phase 7.3a; packages R, R2, Re, G): graphics edit mode inside the production URP asset (-syncShaders), images in memory
# only and judged by numbers, each part in a Unity process of its own and the walks one a process (a describe-only render keeps its targets until its process ends: ON17).
# TearLookTest.RunRender's groups (the parts LookR_<part> of Editor/TearLookTest*.cs and Editor/MosaicTest_TearLook*.cs, partial files of UndressTest) are read from the
# sources when the row runs and split:
#   .look   every group outside TearLookTest_Shots.cs that is not a walk (QV<n>), a probe (QPR<n>: report only, run by name) or opt-in (QW10p): QB1, QL7L, QL7, QN14 (report),
#           QLP2, QL8 and the render groups added after them (QB2, QB3, QL6, QL1h, QL5, QE4 drawn, ...)
#   .shots  the groups of TearLookTest_Shots.cs' LookR_ parts but the opt-in QW10p: QG1-QG10, QG8b, QG8m, QU4, QG9, QB4, QGL, QW5 (print)
#   .walks  every walk QV<n> (Editor/MosaicTest_TearLook.cs: a marker and a positive control a moment) in its own process, result lines TearLookTest.render.walks.QV<n>
#   .bench  G's swatch bench TearLookSwatch.Run with its default groups (no -images; ID needs -idprobe and IDT -idtorn): QL1-QL4, QL9, QLE, QF1-QF7, QF6S, M2's line
# A RunRender line counts the groups it named against the "== <id>" headers of its report ("groups n of n printed"); a group named and not printed is a FAIL. Every RunRender
# process also prints the device lines of the parts LookR_A1_Bake and LookR_V1_Walks. -Only 'TearLookTest.render.*' runs them all; by hand: TearLookTest.RunRender -syncShaders
# -only <groups> -report <path> (the helpers' parameters are not named $only: PowerShell's dynamic scope would hand them to Want, which reads the runner's -Only)
function Get-LookRenderGroups {
    $o = @{ Look = [System.Collections.Generic.List[string]]::new(); Shots = [System.Collections.Generic.List[string]]::new()
        Walks = [System.Collections.Generic.List[string]]::new(); Left = [System.Collections.Generic.List[string]]::new() }
    $ed = Join-Path $Project 'Assets\HS2Next\Editor'
    $files = @(Get-ChildItem -LiteralPath $ed -Filter 'TearLookTest*.cs' -File) + @(Get-ChildItem -LiteralPath $ed -Filter 'MosaicTest_TearLook*.cs' -File)
    foreach ($f in ($files | Sort-Object Name)) {
        $part = ''
        foreach ($l in [IO.File]::ReadAllLines($f.FullName)) {
            if ($l -match 'static\s+void\s+(Look[HR]_\w+)\s*\(') { $part = $Matches[1]; continue }
            if ($part -notlike 'LookR_*') { continue }
            foreach ($m in [regex]::Matches($l, 'Group\("([A-Za-z0-9]+)"')) {
                $g = $m.Groups[1].Value
                if ($o.Look.Contains($g) -or $o.Shots.Contains($g) -or $o.Walks.Contains($g) -or $o.Left.Contains($g)) { continue }
                if ($g -match '^QPR\d' -or $g -eq 'QW10p') { $o.Left.Add($g) }
                elseif ($g -match '^QV\d+$') { $o.Walks.Add($g) }
                elseif ($f.Name -eq 'TearLookTest_Shots.cs') { $o.Shots.Add($g) }
                else { $o.Look.Add($g) }
            }
        }
    }
    return $o
}
function Invoke-LookRender([string]$id, [string[]]$groups, [string]$rel, [int]$timeoutMin) {
    if (@($groups).Count -eq 0) { Add-Result $id 'FAIL' 0 'no render group found in Editor/TearLookTest*.cs or MosaicTest_TearLook*.cs' $null; return }
    if (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null; return }
    $r = Invoke-Unity $id 'TearLookTest.RunRender' @('-syncShaders', '-only', ($groups -join '+'), '-report', (Join-Path $Project $rel)) $true $rel $timeoutMin $false
    $sum = Read-Summary $r.Report
    $res = Judge $r $sum
    $line = $sum.Line
    if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
    $heads = @()
    if ($r.Report -and (Test-Path -LiteralPath $r.Report)) {
        $heads = @(Get-Content -LiteralPath $r.Report -Encoding UTF8 | ForEach-Object { $_.TrimStart([char]0xFEFF) } | Where-Object { $_ -match '^== \S' } | ForEach-Object { ($_ -split ' ', 3)[1] })
    }
    $missing = @($groups | Where-Object { $_ -notin $heads })
    $line += "; groups $(@($groups).Count - $missing.Count) of $(@($groups).Count) printed ($($groups -join ','))"
    if ($missing.Count) { $res = 'FAIL'; $line += "; NOT PRINTED: $($missing -join ',')" }
    Add-Result $id $res $r.Minutes $line $r.Report
}
Row 'TearLookTest.render.look'  graphics 'cloth,capture,chara-render,shaders' -DevInputs 'Tools/targets.json' -Run {
    $lg = Get-LookRenderGroups
    Invoke-LookRender 'TearLookTest.render.look' $lg.Look 'Spike\out\tearlook\tearlook_render_report.txt' 45
}
Row 'TearLookTest.render.shots' graphics 'cloth,capture,chara-render,shaders' -DevInputs 'Tools/targets.json' -Run {
    $lg = Get-LookRenderGroups
    Invoke-LookRender 'TearLookTest.render.shots' $lg.Shots 'Spike\out\tearlook\tearlook_render_shots_report.txt' 45
}
Row 'TearLookTest.render.walks' graphics 'cloth,capture,chara-render,shaders' -ResultIds 'TearLookTest.render.walks.*' -DevInputs 'Tools/targets.json' -Run {
    $lg = Get-LookRenderGroups
    if ($lg.Walks.Count -eq 0) { Add-Result 'TearLookTest.render.walks' 'FAIL' 0 'no walk (QV<n>) found in Editor/MosaicTest_TearLook*.cs or TearLookTest*.cs' $null }
    foreach ($w in $lg.Walks) { Invoke-LookRender "TearLookTest.render.walks.$w" @($w) "Spike\out\tearlook\tearlook_render_report_$w.txt" 20 }
}
Row 'TearLookTest.render.bench' graphics 'cloth,capture,chara-render,shaders' -Run {
    Invoke-Simple 'TearLookTest.render.bench' 'TearLookSwatch.Run' @('-syncShaders') $true 'Spike\out\tearlook\swatch_report.txt' $false 30
}
# TearLookTest.swatch (Phase 7.3a, 17.7; package G; opt-in, report only): the swatch bench's images (TearLookSwatch.Run -only IMG -images <folder>): the swatch sheet alone on a
# flat background with a synthetic weave or an outer garment's material of 17.7's list, never a character. The images go to the folder the environment variable
# HS2N_SWATCH_IMAGES names, which must lie outside the project (17.7: not in the repository, not committed, deleted when the work ends); unset or inside the project: FAIL
Row 'TearLookTest.swatch' graphics 'shaders' -OptIn -Run {
    $id = 'TearLookTest.swatch'
    $img = $env:HS2N_SWATCH_IMAGES
    $full = if ($img) { [IO.Path]::GetFullPath($img) } else { $null }
    if (-not $full) { Add-Result $id 'FAIL' 0 'HS2N_SWATCH_IMAGES is not set (a folder outside the project for the swatch images, spec 17.7)' $null }
    elseif ($full.StartsWith([IO.Path]::GetFullPath($Project).TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { Add-Result $id 'FAIL' 0 "HS2N_SWATCH_IMAGES lies inside the project ($full): spec 17.7 keeps the images outside it" $null }
    else {
        New-Item -ItemType Directory -Force -Path $full | Out-Null
        Invoke-Simple $id 'TearLookSwatch.Run' @('-syncShaders', '-only', 'IMG', '-images', $full, '-report', (Join-Path $Project 'Spike\out\tearlook\swatch_images_report.txt')) $true 'Spike\out\tearlook\swatch_images_report.txt' $false 20
    }
}
# TearLookTest.play (Phase 7.3a, 17.1; package U): Editor play with the app and the UI, port 17977, real frames, BR-Chan added through the UI path with the defaults: the
# section «Tear look», «Damage» and «Quick tear», the tool's «Mend», «Weak spots» and small «Cut» click, the Ragdoll panel's shot holes, through ui.input and ui.state: QP1-QP10,
# QPD, QPF, QU3 and the «Quick tear» clicks' way timed (print) (Editor/TearLookTest_Play.cs, class TearLookPlay); -only QP3+QP7 picks groups, -report <path> keeps a run apart.
# About 2 min of play. The row takes the last run's layout.json away first
Row 'TearLookTest.play'   graphics 'cloth,ui,bridge' -DevInputs 'Tools/targets.json' -Run {
    Remove-Item -LiteralPath (Join-Path $Project 'Spike\out\tearlook\play_userdata\config\layout.json') -Force -ErrorAction SilentlyContinue
    Invoke-Simple 'TearLookTest.play' 'TearLookPlay.Run' @() $true 'Spike\out\tearlook\tearlook_play_report.txt' $true 40
}
# ChainTest.render (Phase 7.4, 19.4; package T): graphics edit mode (-syncShaders), images in memory only: the walks IV1-IV5 (36 moments each, 7.3's OV method: at least 30
# judged with at least 18 v, markers 0, a positive control in each line) on the chain-rich variant (inner bottom and pantyhose off by state, accessories inactive) in both
# variants (hair.use at the origin; the State tab switch's op per part at (0, 10, 0)), and IV6 (the mosaic set's bytes with and without hair physics). Parts ChainR_ of
# UndressTest (Editor/ChainTest_Render.cs). The mosaic code is not edited. About 15 min
Row 'ChainTest.render'    graphics 'cloth,capture,chara-render' -DevInputs 'Tools/targets.json' -Run {
    Invoke-Simple 'ChainTest.render' 'ChainTest.RunRender' @('-syncShaders') $true 'Spike\out\chain\chain_render_report.txt' $false 60
}
# ChainTest.play (Phase 7.4, 19.7, IW5; package T): Editor play with the app and the UI, port 18021, real frames, BR-Chan added through the UI path with the defaults and
# the chain-rich items: IQ1c-IQ6c and IQ9c through the bridge's ui.input / ui.action on the heaviest chains (U74 in UiPanelsTest.play runs IQ1-IQ9 on BR-Chan's own),
# IW5p (a timed hair.wind ramp in real frames) (Editor/ChainTest_Play.cs, class ChainPlay); -only IQ1c+IW5p picks groups. The row takes the last run's layout.json away first
Row 'ChainTest.play'      graphics 'cloth,ui,bridge' -DevInputs 'Tools/targets.json' -Run {
    Remove-Item -LiteralPath (Join-Path $Project 'Spike\out\chain\play_userdata\config\layout.json') -Force -ErrorAction SilentlyContinue
    Invoke-Simple 'ChainTest.play' 'ChainTest.RunPlay' @() $true 'Spike\out\chain\chain_play_report.txt' $true 40
}
# UpdateCheck.play (after 1.0.0; about 3 min): python -I Tools\update_check_test.py - a local
# release server on 127.0.0.1:17641, then BridgeServe with the UI on bridge port 17642, refused when busy (-ui -updateCheck
# -updateCheckUrl; the script starts it through unity_batch, which takes the Unity lock): the dialog at start for a newer
# release, Skip this version, by hand the latest / HTTP 403 / no server, the request headers. Never reaches GitHub; the
# project's UserData\config\update_check.json is moved aside for the run and put back.
# Report Spike\out\update_check\report.txt (last line "RESULT: PASS|FAIL (n failed)"); exit 0 pass, 1 fail.
Row 'UpdateCheck.play' graphics 'setup,ui' -Run {
    $id = 'UpdateCheck.play'
    $script = Join-Path $PSScriptRoot 'update_check_test.py'
    $rep = Join-Path $Project 'Spike\out\update_check\report.txt'
    if (Test-Path -LiteralPath $rep) { Remove-Item -LiteralPath $rep -Force }
    $p = Invoke-Process $id 'python' @('-I', $script) 25
    $last = if (Test-Path -LiteralPath $rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_ -like 'RESULT:*' } | Select-Object -Last 1) -join '' } else { '' }
    Add-Result $id $(if ($p.Code -eq 0) { 'PASS' } else { 'FAIL' }) $p.Minutes ("exit $($p.Code); " + $(if ($last) { $last } else { 'no report' })) $(if (Test-Path -LiteralPath $rep) { $rep } else { $null })
}

# ---- player group (Phase 2.5; not with -Quick)
# -AppDir (Phase 7.4): the app player goes to that folder (PlayerBuild -buildOut; a folder relative to the project, its report beside it as <folder>.build_report.txt)
Row 'PlayerBuild.app' player 'player,shaders,setup' -Run {
    if ([IO.Path]::IsPathRooted($AppDir)) { Add-Result 'PlayerBuild.app' 'FAIL' 0 "-AppDir ${AppDir}: give the folder relative to the project" $null; return }
    $ab = if ($AppDir.TrimEnd('\') -eq 'Builds\App') { @() } else { @('-buildOut', $AppExe) }
    $null = Invoke-PlayerBuild 'PlayerBuild.app' 'PlayerBuild.BuildApp' "$($AppDir.TrimEnd('\')).build_report.txt" $true $ab
}

# PlayerBuild.appdev (Phase 7.4a package M): the app player as a development build (PlayerBuild.BuildAppDevelopment, BuildOptions.Development; the
# method refuses Builds\App, Builds\AppPrev and Builds\Dist) into -AppDevDir (default Builds\AppDev): a release player has no allocation counter,
# AllocCheck.devplayer runs on this one. Its report is <folder>.build_report.txt beside it; not the release player, so no program cap or binary scan.
# Whole -Full only (or -Only); about 2-4 min incremental.
Row 'PlayerBuild.appdev' player 'player,setup' -WholeSuite -Run {
    if ([IO.Path]::IsPathRooted($AppDevDir)) { Add-Result 'PlayerBuild.appdev' 'FAIL' 0 "-AppDevDir ${AppDevDir}: give the folder relative to the project" $null; return }
    if ($AppDevDir.TrimEnd('\') -in 'Builds\App', 'Builds\AppPrev', 'Builds\Dist') { Add-Result 'PlayerBuild.appdev' 'FAIL' 0 "-AppDevDir ${AppDevDir}: a development build never goes there" $null; return }
    $null = Invoke-PlayerBuild 'PlayerBuild.appdev' 'PlayerBuild.BuildAppDevelopment' "$($AppDevDir.TrimEnd('\')).build_report.txt" $false @('-buildOut', $AppDevExe)
}

# ---- Phase 5.3: the distribution package and the bare exe.
# PlayerBuild.dist (package B's script): & Tools\package_dist.ps1 without -Zip assembles Builds\Dist\HS2Next from the tested
# Builds\App (the allow-list copied file by file, build.json rewritten to kind distribution, the package texts added) and checks
# it: DP2 (the copies hash-equal the app build, no link, no run-time folder), DP3 (leak_check --tree 0 hard; since Phase 5.4 the
# binary scan with --all-files: a pdb / source / game / path / profile / e-mail / token hit in an assembly built here or a data
# file fails, a vendor file passes within its baseline), DP4 (the build.json values). Exit 0 / 1; report
# Builds\Dist\package_report.txt (first line RESULT: PASS | FAIL). The zip is the release run's (-Zip), never this row's.
$DistRoot = if ([IO.Path]::IsPathRooted($DistOut)) { $DistOut } else { Join-Path $Project $DistOut }
$DistDir = Join-Path $DistRoot 'HS2Next'
Row 'PlayerBuild.dist' player 'player,setup,publication' -Run {
    $id = 'PlayerBuild.dist'
    $t0 = Get-Date
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 "no app player ($AppDir\HS2Next.exe): run PlayerBuild.app" $null; return }
    $console = Join-Path $OutDir 'PlayerBuild.dist.console.txt'
    Write-Host ("[run_tests] {0} {1,-26} Tools\package_dist.ps1" -f (Get-Date -Format 'HH:mm:ss'), $id)
    # the app player of the run (-AppDir) is what gets packaged, into -DistOut (Phase 7.4a: the row packaged Builds\App whatever -AppDir said)
    & (Join-Path $PSScriptRoot 'package_dist.ps1') -App $AppDirFull -Dist $DistRoot *>&1 | ForEach-Object { "$_" } | Out-File -FilePath $console -Encoding utf8
    $code = $LASTEXITCODE
    $rep = Copy-PlayerReport $id (Join-Path $DistRoot 'package_report.txt') $t0
    $lines = if ($rep -and (Get-Item -LiteralPath $rep).LastWriteTime -ge $t0.AddSeconds(-5)) { @(Get-Content -LiteralPath $rep -Encoding UTF8) } else { @() }
    $first = if ($lines.Count) { $lines[0] } else { 'no report written' }
    $res = if ($code -eq 0 -and $first -eq 'RESULT: PASS') { 'PASS' } else { 'FAIL' }
    # Phase 6.1 (package K): the plugin kit (KT1), the XML pair (KT7) and the READMEs' plugin sections (KT6)
    $key = @($lines | Where-Object { $_ -like 'FAIL *' -or $_ -like 'build.json of the app build:*' -or $_ -like 'staged tree:*' -or $_ -like 'binaries hash-equal*' -or
        $_ -like 'plugin kit:*' -or $_ -like 'XML documentation in*' -or $_ -like 'README plugin sections*' } | ForEach-Object { $_.Trim() })
    foreach ($k in 'leak check', 'binary string scan') {
        $l = @($lines | Where-Object { $_ -like "${k}*" } | Select-Object -First 1) -join ''
        if ($l -match 'SUMMARY: ([^;(]+)') { $key += "${k}: $($Matches[1].Trim())" }
    }
    Add-Result $id $res ((Get-Date) - $t0).TotalMinutes ("exit $code; $first" + $(if ($key.Count) { '; ' + ($key -join '; ') } else { '' })) $rep
}

# PluginKit.dist (Phase 6.1; package K's script): the plugin kit as a user gets it -
# python -I Tools\pluginkit_check.py packages the tested Builds\App with package_dist.ps1 -Zip -AllowDirty into its own
# <out>\dist (never Builds\Dist or Builds\Public), checks the zip's entries (PluginKit/**, both XML files), extracts it outside
# the repository (<TEMP>\hs2next_pluginkit\extract, removed after a passing run), KT2 one `dotnet build` in the extracted
# PluginKit with no argument and an empty NUGET_PACKAGES (0 warnings), KT3 Hello's and HelloUi's DLLs reference exactly netstandard 2.1.0.0
# and HS2Next.Api 1.0.0.0 (Shapes also HS2Next.Api.Unity 1.0.0.0 and UnityEngine.CoreModule; Phase 6.8), KT5 no build output names the repository, KT4 the kit's out\<guid>\ copied into the extracted
# Plugins\ and the extracted exe started -batchmode on port 17388 with its own data root and HS2NEXT_NO_PLUGINS removed: the three
# samples loaded (Shapes' five rows listed by item.search), hello.greet answers, HelloUi's 2 forms counted, app.quit exit 0. The runner takes the GPU lock around it
# and stops it when the game gate's process appears (exit 3: WARN). Report <out>\pluginkit_report.txt, first and last line
# "SUMMARY: N PASS, M FAIL"; key numbers the build time and the DLL sizes. About 1.5-3 min.
Row 'PluginKit.dist' player 'plugins,publication,player,ragdoll,bake' -Run {
    $id = 'PluginKit.dist'
    $script = Join-Path $PSScriptRoot 'pluginkit_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'pluginkit'
        $p = Invoke-Process $id 'python' @('-I', $script, '--project', $Project, '--app', $AppDirFull, '--out', $out, '--port', '17388', '--timeout-min', '12') 15 $true $true
        $rep = Copy-PlayerReport $id (Join-Path $out 'pluginkit_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error / refused)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -like 'FAIL *' } | Select-Object -First 4 | ForEach-Object { $_.Trim() })
        $kt = @($lines | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^dotnet build [\d.]+ s; DLL sizes' } | Select-Object -First 1)
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($fl.Count) { '; ' + ($fl -join '; ') } else { '' }) +
            $(if ($kt.Count) { '; ' + ($kt -join '; ') } else { '' })) $rep
    }
}

# The bare-exe rows (package F's scripts): a plain copy of Builds\Dist\HS2Next (the script copies it under its output; the staged
# folder never runs in place) started WITHOUT arguments on the product port 17322, windowed. The runner waits at most 10 min until
# nothing listens on 17322 (else WARN "not run: port 17322 busy"), waits for the game gate, holds the GPU lock and the input lock
# around the script (with -GpuLock / -InputLock) and stops the script's process tree by PID when a game process appears (WARN,
# "aborted by the game gate"). The script sets HS2NEXT_DATA_ROOT for each player it starts (a bare exe without it would write into
# the owner's per-user folder), copies the per-user Player.log into its output after each exit and stops only its own players.
# Contract (Tools\README_tests.md "Player runs"): python -I Tools\<script> --dist <dist>
# --project <project> --out <out> [--port 17322] [--timeout-min N] [...]; report <out>\<report> with the first and last line
# "SUMMARY: N PASS, M FAIL" and one "PASS | FAIL <id> <text>" line per check; exit 0 pass, 1 a check failed, 2 setup error /
# refused, 3 aborted by the game gate.
function Invoke-BareExeRow([string]$id, [string]$scriptName, [string[]]$extra, [string]$outName, [string]$reportName, [int]$timeoutMin) {
    $t0 = Get-Date
    $script = Join-Path $PSScriptRoot $scriptName
    if (-not (Test-Path -LiteralPath $script)) { Add-Result $id 'FAIL' 0 "Tools\$scriptName is missing" $null; return }
    if (-not (Test-Path -LiteralPath (Join-Path $DistDir 'HS2Next.exe'))) { Add-Result $id 'FAIL' 0 'no distribution folder (Builds\Dist\HS2Next): run PlayerBuild.dist' $null; return }
    $tg = Get-Date
    while ((Get-GameRunning).Count -and ((Get-Date) - $tg).TotalMinutes -lt 30) { Write-Host "[run_tests] $id`: the game gate holds (waiting)"; Start-Sleep -Seconds 30 }
    if ((Get-GameRunning).Count) { Add-Result $id 'WARN' ((Get-Date) - $t0).TotalMinutes 'not run: a process of the game gate ran for 30 min' $null; return }
    if (-not (Wait-PortFree 17322 10)) { Add-Result $id 'WARN' ((Get-Date) - $t0).TotalMinutes 'not run: port 17322 busy' $null; return }
    if (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes 'less than 8 GB of free RAM for 30 min' $null; return }
    $out = Join-Path $PlayerOut $outName
    Remove-TreeSafe $out
    New-Item -ItemType Directory -Force $out | Out-Null
    if (-not (Enter-WindowedLocks $id $timeoutMin)) { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes "exit 126; $(if ($LockError) { $LockError } else { "the GPU / input locks stayed held for $LockWaitMin min" })" $null; return }
    try {
        if (-not (Wait-PortFree 17322 0)) { Add-Result $id 'WARN' ((Get-Date) - $t0).TotalMinutes 'not run: port 17322 busy' $null; return }
        $p = Invoke-Process $id 'python' (@('-I', $script, '--dist', $DistDir, '--project', $Project, '--out', $out, '--port', '17322', '--timeout-min', "$($timeoutMin - 2)") + $extra) $timeoutMin $false $true
    } finally { Exit-WindowedLocks }
    $rep = Copy-PlayerReport $id (Join-Path $out $reportName) $p.Start
    $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
    $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
    $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
    if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
    $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error / refused)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
    $fl = @($lines | Where-Object { $_ -like 'FAIL *' } | Select-Object -First 4 | ForEach-Object { $_.Trim() })
    $key = @($lines | Where-Object { $_ -match '^(PASS|FAIL|INFO|WARN)\s+(SU4|FR8|TK6|UP7|UP8)\b' } | Select-Object -First 6 | ForEach-Object { ($_.Trim() -split '\s+', 2)[1] })
    Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($fl.Count) { '; ' + ($fl -join '; ') } else { '' }) +
        $(if ($key.Count) { '; ' + ($key -join '; ') } else { '' })) $rep
}
# PlayerBuild.noargs (A1; UP7, UP8, TK6, QT1): run (1) no arguments, HS2NEXT_DATA_ROOT=<out>\データ root\ holding only
# Config\settings.local.json (hs2Root, the project's cache, bridge.allowQuit): endpoint.json naming the PID with tokenRequired,
# 401 without the token, ping.appReady with it, exactly the documented folders under the root, nothing next to the exe,
# app.paths mode override, app.quit exit 0; run (2) portable.txt beside the copied exe: the folders next to it
Row 'PlayerBuild.noargs' player 'player,setup,bridge' -Run { Invoke-BareExeRow 'PlayerBuild.noargs' 'noargs_check.py' @() 'noargs' 'noargs_report.txt' 12 }
# FirstRun.player (A2; FR4, FR6, FR7, QT1): the guide walked over ui.* on an empty override root with a planted legacy UserData
# next to the copied exe (the migration offer and copy), quit on page 3 and resumed, the project's cache chosen on page 4, the
# Studio reached, the written files checked, File > Quit
Row 'FirstRun.player' player 'player,setup,ui' -Run { Invoke-BareExeRow 'FirstRun.player' 'firstrun_check.py' @('--cache', 'warm') 'firstrun' 'firstrun_report.txt' 12 }
# FirstRun.cold (opt-in; A6: FR8, SU4): the same walk with the default (empty) cache under the root - the cold index with the
# progress page; bounded 22 min
Row 'FirstRun.cold' player 'player,setup,ui' -OptIn -Run { Invoke-BareExeRow 'FirstRun.cold' 'firstrun_check.py' @('--cache', 'cold') 'firstrun_cold' 'firstrun_report.txt' 22 }

# PlayerSmoke: the smoke player is a second, small build (about 0.7 min incremental) because the app player has no smoke
# scene (Phase 5.3 removes the smoke scene from release builds); then the -smoke run (exit 0 / 1 / 2, smoke_report.txt).
Row 'PlayerSmoke' player 'player,chara-render' -DevInputs 'Tools/targets.json' -Run {
    $t0 = Get-Date
    $b = Invoke-PlayerBuild 'PlayerSmoke.build' 'PlayerBuild.Build' 'Builds\Smoke.build_report.txt'
    if ($b -eq 'FAIL') { Add-Result 'PlayerSmoke' 'FAIL' ((Get-Date) - $t0).TotalMinutes 'the smoke build failed (PlayerSmoke.build)' $null }
    elseif (-not (Test-Path $settingsFile)) { Add-Result 'PlayerSmoke' 'FAIL' 0 'no Config\settings.local.json' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result 'PlayerSmoke' 'FAIL' ((Get-Date) - $t0).TotalMinutes 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'smoke'
        Remove-TreeSafe $out
        New-Item -ItemType Directory -Force $out | Out-Null
        $p = Invoke-Process 'PlayerSmoke' $SmokeExe @('-batchmode', '-smoke', $out, '-settings', $settingsFile, '-cacheDir', $PlayerCache,
            '-logFile', (Join-Path $out 'player.log')) 15
        $rep = Copy-PlayerReport 'PlayerSmoke' (Join-Path $out 'smoke_report.txt') $p.Start
        $sum = Read-Summary $rep
        $res = if ($p.Code -ne 0) { 'FAIL' } else { $sum.Result }
        $render = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_ -like 'render front:*' } | ForEach-Object { ($_ -split ' -> ')[1] }) -join '' } else { '' }
        Add-Result 'PlayerSmoke' $res ((Get-Date) - $t0).TotalMinutes ("run exit $($p.Code)$(if ($p.Code -eq 124) { ' (timeout)' }); $($sum.Line)" + $(if ($render) { "; front $render" } else { '' })) $rep
    }
}

# BridgeAcceptance.player: the app player runs the acceptance against its own bridge (Runtime/App/PlayerAcceptance.cs) and
# compares its T5 shots with those of BridgeAcceptance.play (Spike\out\bridge\out\shots, written by the graphics group).
Row 'BridgeAcceptance.player' player 'player,bridge,maps,items,chara-render,effects,pose' -DevInputs 'Tools/targets.json' -Run {
    $id = 'BridgeAcceptance.player'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $settingsFile)) { Add-Result $id 'FAIL' 0 'no Config\settings.local.json' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'accept'
        Remove-TreeSafe $out
        New-Item -ItemType Directory -Force $out | Out-Null
        $card = ([string]$Targets.visual.female) -replace '^chara/female/', ''
        $p = Invoke-Process $id $AppExe @('-batchmode', '-bridgeAccept', $out, '-acceptTimeoutSec', '900', '-acceptCard', $card,
            '-acceptCompare', (Join-Path $SpikeOut 'bridge\out\shots'), '-settings', $settingsFile, '-cacheDir', $PlayerCache,
            '-userData', (Join-Path $out 'userdata'), '-bridgeOutputDir', (Join-Path $out 'out'), '-bridgePort', '17397',
            '-logFile', (Join-Path $out 'player.log')) 20
        $rep = Copy-PlayerReport $id (Join-Path $out 'bridge_accept_report.txt') $p.Start
        $sum = Read-Summary $rep
        $res = if ($p.Code -ne 0) { 'FAIL' } else { $sum.Result }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 3 { ' (watchdog)' } 124 { ' (no exit: stopped)' } default { ' (crash?)' } }
        $extra = @()
        if ($rep) {
            $lines = Get-Content -LiteralPath $rep -Encoding UTF8
            $ready = @($lines | ForEach-Object { if ($_ -match '^   app Ready ([\d.]+) s after the process start') { "ready $($Matches[1]) s after the process start" } })
            $par = @($lines | ForEach-Object { if ($_ -match 'render parity (parity_\S+) vs .*?: \d+x\d+, (\d+) of') { "$($Matches[1]) $($Matches[2]) px differ" } })
            $extra = @($ready) + $(if ($par.Count) { 'T5: ' + ($par -join ', ') } else { @() })
        }
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; $($sum.Line)" + $(if ($extra.Count) { '; ' + ($extra -join '; ') } else { '' })) $rep
    }
}

# BridgeAcceptance.player.ui: the same player acceptance with the Studio UI on (-ui), so UI1 (Phase 3.5)
# runs after IK1 in the player; own output folder and port.
Row 'BridgeAcceptance.player.ui' player 'player,bridge,ui,routes,capture' -DevInputs 'Tools/targets.json' -Run {
    $id = 'BridgeAcceptance.player.ui'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $settingsFile)) { Add-Result $id 'FAIL' 0 'no Config\settings.local.json' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'accept_ui'
        Remove-TreeSafe $out
        New-Item -ItemType Directory -Force $out | Out-Null
        $card = ([string]$Targets.visual.female) -replace '^chara/female/', ''
        $p = Invoke-Process $id $AppExe @('-batchmode', '-ui', '-bridgeAccept', $out, '-acceptTimeoutSec', '900', '-acceptCard', $card,
            '-acceptCompare', (Join-Path $SpikeOut 'bridge\out\shots'), '-settings', $settingsFile, '-cacheDir', $PlayerCache,
            '-userData', (Join-Path $out 'userdata'), '-bridgeOutputDir', (Join-Path $out 'out'), '-bridgePort', '17393',
            '-logFile', (Join-Path $out 'player.log')) 20
        $rep = Copy-PlayerReport $id (Join-Path $out 'bridge_accept_report.txt') $p.Start
        $sum = Read-Summary $rep
        $res = if ($p.Code -ne 0) { 'FAIL' } else { $sum.Result }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 3 { ' (watchdog)' } 124 { ' (no exit: stopped)' } default { ' (crash?)' } }
        $ui1 = ''
        if ($rep) {
            $lines = Get-Content -LiteralPath $rep -Encoding UTF8
            $skip = @($lines | Where-Object { $_ -match 'UI[1-9] skipped' })
            if ($skip.Count) { $res = 'FAIL'; $ui1 = '; UI1 / UI2 / UI3 / UI4 / UI5 / UI6 / UI7 / UI8 / UI9 was skipped (the UI did not start)' }
        }
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; $($sum.Line)$ui1") $rep
    }
}

# ThumbScroll.player (v0.3 trial 2, package G): TS in the app player with the UI (-acceptOnly TS: every thumbnail list of
# every Maker page scrolled to its end for both SFW targets, every thumbnail from its bundle) - the run that crashed the
# trial's player (access violation in the upload of a 512 x 511 DXT5 thumbnail) before the header check; own folder and port.
Row 'ThumbScroll.player' player 'maker,ui,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'ThumbScroll.player'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $settingsFile)) { Add-Result $id 'FAIL' 0 'no Config\settings.local.json' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'ts'
        Remove-TreeSafe $out
        New-Item -ItemType Directory -Force $out | Out-Null
        $card = ([string]$Targets.visual.female) -replace '^chara/female/', ''
        $p = Invoke-Process $id $AppExe @('-batchmode', '-ui', '-bridgeAccept', $out, '-acceptOnly', 'TS', '-acceptTimeoutSec', '1800', '-acceptCard', $card,
            '-thumbDiskCache', 'off', '-settings', $settingsFile, '-cacheDir', $PlayerCache,
            '-userData', (Join-Path $out 'userdata'), '-bridgeOutputDir', (Join-Path $out 'out'), '-bridgePort', '17391',
            '-logFile', (Join-Path $out 'player.log')) 35
        $rep = Copy-PlayerReport $id (Join-Path $out 'bridge_accept_report.txt') $p.Start
        $sum = Read-Summary $rep
        $res = if ($p.Code -ne 0) { 'FAIL' } else { $sum.Result }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 3 { ' (watchdog)' } 124 { ' (no exit: stopped)' } default { ' (crash?)' } }
        $extra = @()
        if ($rep) {
            $lines = Get-Content -LiteralPath $rep -Encoding UTF8
            $extra += @($lines | ForEach-Object { if ($_ -match '^\s+TS\.(female|male): (\d+) lists, (\d+) cells, (\d+) wheel events') { "$($Matches[1]) $($Matches[2]) lists / $($Matches[3]) cells / $($Matches[4]) wheels" } })
            $th = @($lines | Where-Object { $_ -match 'TS: ui\.state thumbs at the end: ' } | Select-Object -Last 1) -join ''
            foreach ($k in 'pending', 'fromBundles', 'guardSkipped', 'headerRejected', 'openBundles') { if ($th -match ('"' + $k + '":(\d+)')) { $extra += "$k $($Matches[1])" } }
            if (@($lines | Where-Object { $_ -match 'TS skipped' }).Count) { $res = 'FAIL'; $extra += 'TS was skipped (the UI did not start)' }
        }
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; $($sum.Line)" + $(if ($extra.Count) { '; ' + ($extra -join ', ') } else { '' })) $rep
    }
}

# BridgeChecks.player: package Q's external checks against the app player (bridge prep T1 / T4 / T7 / T8). Contract:
# python -I Tools\player_checks.py --exe <exe> --project <project> --out <out> [--port] [--timeout-min]; report
# <out>\player_checks_report.txt whose last line is "SUMMARY: N PASS, M FAIL"; exit 0 pass, 1 fail, 2 setup error.
Row 'BridgeChecks.player' player 'player,bridge' -Run {
    $id = 'BridgeChecks.player'
    $script = Join-Path $PSScriptRoot 'player_checks.py'
    if (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\player_checks.py is missing' $null }
    elseif (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'checks'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17399', '--timeout-min', '20') 25
        $rep = Copy-PlayerReport $id (Join-Path $out 'player_checks_report.txt') $p.Start
        $last = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -Last 1) -join '' } else { '' }
        $res = 'FAIL'
        if ($p.Code -eq 0 -and $last -match 'SUMMARY: (\d+) PASS, (\d+) FAIL') { $res = if ([int]$Matches[2] -eq 0) { 'PASS' } else { 'FAIL' } }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 124 { ' (no exit: stopped)' } default { '' } }
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' })) $rep
    }
}

# PluginCheck.player (Phase 5.1; package S's script): the sample sequencer in the app player
# by the default discovery next to the exe - python -I Tools\plugin_player_check.py builds the sample (Tools\plugins.ps1),
# stages it into Builds\App\Plugins\stp3.sample.sequencer\ (plain file copies), starts the player without -pluginsDir and
# with HS2NEXT_NO_PLUGINS cleared for that process only (port 17394), runs PA1-PA9 over HTTP and removes exactly the files it
# staged. Exit 0 pass, 1 a check failed, 2 setup error (no exe / settings / fixture, the port taken, a plugin outside the test
# set in Builds\App\Plugins\, the owner's game running). Report <out>\plugin_player_check_report.txt, first and last line
# "SUMMARY: N PASS, M FAIL"; the key numbers add PA8's measurement line (PM1-PM5).
# Phase 6.1 (package K's script): the Sequencer is built against the Api 1.0.0 reference
# assemblies (--api-dir Tests\Plugins\fixtures\api10: a 1.0 plugin on the 1.x host, KX4b) and the kit's Hello and HelloUi
# against the player's own Api; PA1 lists the three loaded, PK1 / PK2 call the kit samples, KD9 disables and enables the
# Sequencer at run time (counts back, seq.get equal); the key numbers add the PK1, PK2 and KD9 verdicts. Phase 6.8: the kit's
# third sample Shapes loads beside them (PA1 counts it) and PK3 reads its five rows and builds its torus with its eight FK bones.
Row 'PluginCheck.player' player 'player,plugins,tools,ragdoll,bake,cloth' -Run {
    $id = 'PluginCheck.player'
    $script = Join-Path $PSScriptRoot 'plugin_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'plugins'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17394', '--timeout-min', '20',
            '--api-dir', (Join-Path $Project 'Tests\Plugins\fixtures\api10')) 25
        $rep = Copy-PlayerReport $id (Join-Path $out 'plugin_player_check_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = if ($lines.Count) { $lines[-1] } else { '' }
        $res = 'FAIL'
        if ($p.Code -eq 0 -and $last -match 'SUMMARY: (\d+) PASS, (\d+) FAIL') { $res = if ([int]$Matches[2] -eq 0) { 'PASS' } else { 'FAIL' } }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 124 { ' (no exit: stopped)' } default { '' } }
        $pm = @($lines | Where-Object { $_ -match '^PA8\s' } | ForEach-Object { ($_ -replace '^PA8\s+\S+\s+', '') }) -join ''
        $k61 = @($lines | Where-Object { $_ -match '^(PK1|PK2|PK3|KD9)\s+\S+' } | ForEach-Object { ($_ -split '\s+', 3)[0..1] -join ' ' })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($pm) { "; PA8 $pm" } else { '' }) +
            $(if ($k61.Count) { '; ' + ($k61 -join ', ') } else { '' })) $rep
    }
}

# TimelineCheck.player (Phase 6.2; package W's script): python -I Tools\timeline_player_check.py
# starts the app player itself (-batchmode, the UI off, port 17387, its own UserData and output under <out>), builds the
# compositions of Tests\Timeline\compositions on the visual targets through the bridge and checks over HTTP: TP1 bones9 playing,
# timeline.status {perf} over 600 frames, median <= 479 us (the bar of TA2); TP2 app.perf frame times playing and stopped
# (information); TW6 300 frames 1280 x 720 at 30 fps (the PNG headers read as numbers, record.json's step; ms per frame); TW7 one
# pass of walk (360 frames, stoppedBy "pass"); TW8 record.stop with 4 frames pending (the reply after the files); TA1 and TA6 of
# walk in the player; QUIT app.quit. The recorded frames are removed after their checks (record.json kept). The runner holds the
# GPU lock; the script polls the game gate itself and stops its player by PID (exit 3 = WARN). Report
# <out>\timeline_player_report.txt, first and last line "SUMMARY: N PASS, M FAIL"; exit 0 / 1 / 2 / 3; about 3 min
Row 'TimelineCheck.player' player 'player,timeline,capture' -DevInputs 'Tools/targets.json' -Run {
    $id = 'TimelineCheck.player'
    $script = Join-Path $PSScriptRoot 'timeline_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\timeline_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'timeline'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17387', '--timeout-min', '20') 25
        $rep = Copy-PlayerReport $id (Join-Path $out 'timeline_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $tp1 = @($lines | Where-Object { $_ -match '^TP1\s' } | ForEach-Object { if ($_ -match 'median (\S+) us \(bar [^)]*\), p95 (\S+) us, max (\S+) us') { "TP1 median $($Matches[1]) us, p95 $($Matches[2]), max $($Matches[3])" } }) -join ''
        $tw6 = @($lines | Where-Object { $_ -match '^TW6\s' } | ForEach-Object { if ($_ -match '([\d.]+) ms per frame') { "TW6 $($Matches[1]) ms per frame" } }) -join ''
        $key = @($tp1, $tw6 | Where-Object { $_ })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($key.Count) { '; ' + ($key -join '; ') } else { '' })) $rep
    }
}

# AdvancedPoseCheck.player (Phase 6.3, 10.2; packages M and J): python -I
# Tools\advancedpose_player_check.py starts the app player itself (-batchmode, the UI off, port 17389, its own UserData and output
# under <out>) and checks over HTTP in real frames: AT1 1, 8 and 64 corrected bones, the sum of the phases -100, 450, 950 (app.perf
# {motion}; bar 0.5 ms at 64; since Phase 6.3a phase -100 is the real restore in every mode); AT2 no stage and no timing left after a
# clear; AT3 16 blend overrides, phase 610 (bar 0.1 ms) and pose.chains.set as information; FM15 (Phase 6.3a) the card with the most
# modifiers of the local list, phases 120 + 960 (bar 0.2 ms, WARN without the list); AO2 corrections against a twin of one card; AA1 set,
# save, scene.new, load; 0 exceptions in the
# log. A budget over its bar is WARN, not FAIL (the row says WARN, the numbers stay in the key numbers). The runner holds the GPU
# lock; the script polls the game gate itself and stops its player by PID (exit 3 = WARN). Report
# <out>\advancedpose_player_report.txt, first and last line "SUMMARY: N PASS, M FAIL", line 2 "WARN: K (ids)"; exit 0 / 1 / 2 / 3;
# about 1.2 min
Row 'AdvancedPoseCheck.player' player 'advancedPose,player,motion' -DevInputs 'Tools/targets.json' -Run {
    $id = 'AdvancedPoseCheck.player'
    $script = Join-Path $PSScriptRoot 'advancedpose_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\advancedpose_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'advancedpose'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17389', '--timeout-min', '20') 25
        $rep = Copy-PlayerReport $id (Join-Path $out 'advancedpose_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $at1 = @($lines | Where-Object { $_ -match '^AT1\s' } | ForEach-Object { if ($_ -match '64 bones ([\d.]+) ms') { "AT1 64 bones $($Matches[1]) ms" } }) -join ''
        $at3 = @($lines | Where-Object { $_ -match '^AT3\s' } | ForEach-Object { if ($_ -match 'phase 610 median ([\d.]+) ms') { "AT3 phase 610 $($Matches[1]) ms" } }) -join ''
        $fm15 = @($lines | Where-Object { $_ -match '^FM15\s' } | ForEach-Object { if ($_ -match 'phases 120 \+ 960 ([\d.]+) ms') { "FM15 phases 120 + 960 $($Matches[1]) ms" } }) -join ''
        $key = @($at1, $at3, $fm15 | Where-Object { $_ })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($key.Count) { '; ' + ($key -join '; ') } else { '' })) $rep
    }
}

# MaterialEditCheck.player (Phase 6.4, 14.2; packages I and U): python -I Tools\material_edit_player_check.py
# starts the app player itself (-batchmode, the UI off, port 17403, its own UserData and output under <out>) and checks over HTTP in real
# frames: MV1 the candidate list against the Editor's, MV2 keywords and a render probe in memory, MV3 URP/Lit refused, MV4 five shaders' property
# lists, MV5 edit, swap, save and load; MW1 a drag step on a character object, an item and the map (bars 2 ms median, 4 ms p95), MW2 a commit
# (10 ms), MW5 a colour track over 16 edits (0.05 ms a frame), MW6 a 4,096 px PNG, MW7 the pass as an upper bound of the build's cost; MJ3 a hair
# bone's step (16 ms); a round trip of every target with a map; 0 exceptions in the log. A budget over its bar is WARN, not FAIL. It reads
# Spike\out\maker\material_shaders_editor.json, which MaterialEditTest.full writes: run that row first, else MV1, MV2's first line and MV4 are WARN.
# It imports its scaffold from Tools\advancedpose_player_check.py. The runner holds the GPU lock; the script polls the game gate itself and stops
# its player by PID (exit 3 = WARN). Report <out>\material_edit_player_report.txt, first and last line "SUMMARY: N PASS, M FAIL", line 2
# "WARN: K (ids)"; exit 0 / 1 / 2 / 3; about 3 min
Row 'MaterialEditCheck.player' player 'materials,player,shaders' -DevInputs 'Tools/targets.json' -Run {
    $id = 'MaterialEditCheck.player'
    $script = Join-Path $PSScriptRoot 'material_edit_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\material_edit_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'materialedit'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17403', '--timeout-min', '20') 25
        $rep = Copy-PlayerReport $id (Join-Path $out 'material_edit_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $mw = @($lines | Where-Object { $_ -match '^(MW[0-9]\w*|MJ3)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($mw.Count) { '; ' + ($mw -join '; ') } else { '' })) $rep
    }
}

# ConstraintCheck.player (Phase 6.5, 15.3; package O): python -I Tools\constraint_player_check.py starts the app player itself
# (-batchmode, the UI off, port 17828, its own UserData and output under <out>) and checks over HTTP in real frames: CW5 an empty list; CW1 8 constraints on BR-Chan
# and HERO107 (0.10 ms median, 0.25 ms p95), CW4 the pass beside the characters' steps (0.05 ms, an upper bound), CW2 64 constraints (0.50 ms, 1.0 ms), CW7 the three
# stages with 16 driven bones (0.1 ms); the chain across two characters, a round trip of each target kind, 0 exceptions in the log. A time over its bar is WARN, not FAIL:
# the lead decides. The runner holds the GPU lock; the script polls the game gate itself and stops its player by PID (exit 3 = WARN). Report
# <out>\constraint_player_report.txt, first and last line "SUMMARY: N PASS, M FAIL", line 2 "WARN: K (ids)"; exit 0 / 1 / 2 / 3; about 3 min
Row 'ConstraintCheck.player' player 'constraints,player,motion' -DevInputs 'Tools/targets.json' -Run {
    $id = 'ConstraintCheck.player'
    $script = Join-Path $PSScriptRoot 'constraint_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\constraint_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'constraints'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17828', '--timeout-min', '20') 25
        $rep = Copy-PlayerReport $id (Join-Path $out 'constraint_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $cw = @($lines | Where-Object { $_ -match '^CW[0-9]\w*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($cw.Count) { '; ' + ($cw -join '; ') } else { '' })) $rep
    }
}

# WetCheck.player (Phase 6.6, 15.3; package T): python -I Tools\wet_player_check.py starts the app player itself, three times, each with its own UserData and
# output under <out>: a batch player with no plugin (port 17849: a stain's trip, WB10 on a garment whose mesh cannot be read, the map query's source, the new shaders in the log),
# a windowed player at 1920 x 1080 with the test plugin Tests\WetProbe (port 17858: WW1-WW8, WW10-WW13: times the bridge cannot see and frames with the frame cap off) and a UI
# player with the probe (port 17848: WW9, a recording through FrameRecorder, the Screenshot dialog, the largest capture with a stain). A time over its bar is WARN, not FAIL: the
# lead decides. The frames a recording and a capture write are read as numbers and deleted by the script. The runner holds the GPU lock; the script polls the game gate itself and
# stops its players by PID (exit 3 = WARN). Report <out>\wet_player_report.txt, first and last line "SUMMARY: N PASS, M FAIL", line 2 "WARN: K (ids)"; exit 0 / 1 / 2 / 3; about 4 min
Row 'WetCheck.player' player 'wet,player,shaders,tools' -DevInputs 'Tools/targets.json' -Run {
    $id = 'WetCheck.player'
    $script = Join-Path $PSScriptRoot 'wet_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\wet_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'wet'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17849', '--timeout-min', '30') 35
        $rep = Copy-PlayerReport $id (Join-Path $out 'wet_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $ww = @($lines | Where-Object { $_ -match '^WW[0-9]\w*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($ww.Count) { '; ' + ($ww -join '; ') } else { '' })) $rep
    }
}

# RagdollCheck.player (Phase 6.7, 17.3; package T): python -I Tools\ragdoll_player_check.py starts the app player itself, several times, each with its own UserData and
# output under <out>: a batch player with no plugin (port 17869: the trip of a body at rest and a body in a fall, the commands over HTTP, obstacles' absence of a probe), batch players with the test plugins
# Tests\RagdollProbe and Tests\WetProbe (port 17868: RK1 across processes, the first render after a build), windowed players at 1920 x 1080 with them (port 17878: RW1-RW12, RL4 on the 50 maps, the obstacles,
# RV6, RD6). RD13 reads the build's report, RV8 searches the new files. A time over its bar is WARN, not FAIL: the lead decides. Images stay in the player's memory. The runner holds the GPU lock; the
# script polls the game gate itself and stops its players by PID (exit 3 = WARN). Report <out>\ragdoll_player_report.txt, first and last line "SUMMARY: N PASS, M FAIL", line 2 "WARN: K (ids)"; exit 0 / 1 / 2 / 3
Row 'RagdollCheck.player' player 'ragdoll,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'RagdollCheck.player'
    $script = Join-Path $PSScriptRoot 'ragdoll_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\ragdoll_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'ragdoll'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17869', '--timeout-min', '60') 65
        $rep = Copy-PlayerReport $id (Join-Path $out 'ragdoll_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $rw = @($lines | Where-Object { $_ -match '^RW[0-9]\w*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($rw.Count) { '; ' + ($rw -join '; ') } else { '' })) $rep
    }
}

# BakeCheck.player (Phase 6.8, 17.3, 17.5; package T): python -I Tools\bake_player_check.py starts the app player itself, five times, windowed at 1920 x 1080 with
# -noUi, each with its own UserData and output under <out>, on port 17889, with the test plugins Tests\BakeProbe and Tests\WetProbe built against the player's own Managed folder (and the kit's sample
# Shapes where BR9 needs it): S BA1's scene (a whole bake of each target, a part bake, two pieces) rendered and saved, BD1 at bake time, BD14 in the player, BR9 with the sample; L a fresh process with
# S's store folder moved away: BA1's load, renders and blobs, BR9 without the sample; W the times, sizes and memory BW1-BW10 (nothing else may run; BW10 imports a copy of the old bakes' folder,
# the originals hashed before and after) and BR9 again; O1 and O2, before and after W, the last build -LastBuild (Builds\AppPrev, when it holds HS2Next.exe) for BW8's frame with no bake and bundle item build over
# HTTP; G BD12 on Step 0's item rows; V BV6
# in a capture, a screenshot, a recorded frame, the scene thumbnail and a puddle's mirror; I0, I1 (the last build) and I (this build) the identity of Phase 6.10 (
# one process against BakeJob.Legacy, YI1b, YI2, YI3 against the last build's fixtures); W's stages YB, YR, YU printed. BV9 searches the new files with no player. A time over its bar is WARN, not FAIL: the lead decides. Images
# stay in the player's memory. The runner holds the GPU lock; the script polls the game gate itself and stops its players by PID (exit 3 = WARN). Report <out>\bake_player_report.txt, first and last
# line "SUMMARY: N PASS, M FAIL", line 2 "WARN: K (ids)"; exit 0 / 1 / 2 / 3
Row 'BakeCheck.player' player 'bake,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'BakeCheck.player'
    $script = Join-Path $PSScriptRoot 'bake_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\bake_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'bake'
        # BW8 and session I against the last build (6.8's ruling Q3): -LastBuild (Builds\AppPrev), a copy of the previous acceptance player made before this phase's first build
        $base = $LastBuildExe
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17889', '--timeout-min', '100')
        if (Test-Path -LiteralPath $base) { $pa += @('--baseline-exe', $base) }
        $p = Invoke-Process $id 'python' $pa 105
        $rep = Copy-PlayerReport $id (Join-Path $out 'bake_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $bw = @($lines | Where-Object { $_ -match '^BW[0-9]\w*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($bw.Count) { '; ' + ($bw -join '; ') } else { '' })) $rep
    }
}

# ScriptCheck.player (Phase 6.9, 17.3, 17.5; package T): python -I Tools\script_player_check.py starts the app player itself, several times, each with
# -settings, -userData <its folder under <out>>, -cacheDir and -logFile, with the test plugin Tests\ScriptProbe built against the player's own Managed folder: N a player with -noBridge
# (JX6: JX2's four timed commands and JX4's play of the sample run in the process, the log's "in-process (no listener)"; JW4 off), its run told to the probe by a job file and read from its
# result file; R windowed at 1920 x 1080, port 17909: JR4 (JR1 on recorded frames and at the screen's rate), JR6 (a) walked by obj.moveTo ((b) is not judged in a player: the
# wide pass's coverage view is Editor-only, so (b) stands on ScriptTest.play's JR6; one INFO line per path); D windowed: the sample (and the scripts given with
# --scripts) imported, cast to BR-Chan and HERO107, recorded at 1280 x 720 and 30 fps (frames counted, hashed and deleted: JR5's count), played again without a reload (JD2) and after save
# and load (JD1) with digests at seven times; JW1-JW9 (JW4 on, JW7 against the last build -LastBuild with -noBridge when that copy is there, sessions O1 and O2). A time over its bar is WARN, not FAIL:
# the lead decides. Images stay in the player's memory. The runner holds the GPU lock; the script polls the game gate itself and stops its players by PID (exit 3 = WARN). Report
# <out>\script_player_report.txt, first and last line "SUMMARY: N PASS, M FAIL", line 2 "WARN: K (ids)"; exit 0 / 1 / 2 / 3. Further scripts with their expected failures are recorded
# by hand with --scripts and --expect; never by this row
Row 'ScriptCheck.player' player 'script,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'ScriptCheck.player'
    $script = Join-Path $PSScriptRoot 'script_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\script_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'script'
        # JW7 against the last build: -LastBuild (Builds\AppPrev), a copy of the previous acceptance player made before this phase's first build
        $base = $LastBuildExe
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17909', '--timeout-min', '80')
        if (Test-Path -LiteralPath $base) { $pa += @('--baseline-exe', $base) }
        $p = Invoke-Process $id 'python' $pa 85
        $rep = Copy-PlayerReport $id (Join-Path $out 'script_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $jw = @($lines | Where-Object { $_ -match '^JW[0-9]\w*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($jw.Count) { '; ' + ($jw -join '; ') } else { '' })) $rep
    }
}

# ClothCheck.player (Phase 7.1, 16.3; package T): python -I Tools\cloth_player_check.py - the app player started by the script, sessions one at a
# time, judged over HTTP on port 17979: E a headless Editor BridgeServe (Burst JIT; port 17978, through unity_batch) and K1-K3 three player processes run one settle of BR-Chan's
# top (600 steps from her Idle_00 pose, physics and look off, no floor) and save it: the drape blob's SHA-256 - EK2 the three processes (and two settles in each), EK4 the Editor against the
# player once bones.dump agrees on both sides; K16 / K64 the probe builds Builds\AppProbe72T16 / T64 (CpuTargetsX64 16 / 64) when they exist - EK5; B windowed 1920 x 1080, -noUi,
# the test plugin Tests\ClothProbe (and C's Tests\Plugins\ClothProbe for EY4p: ICloth in the player), the frame cap off, illusion.hs2#10, both targets: ED4, EW1, EW3-EW13, EY4p;
# M the same player with --burst-disable-compilation: ED4's managed side
# and EW14; O1 / O2 the last build -LastBuild (Builds\AppPrev: a copy of the app player before this phase's first integrated build) with Tests\WetProbe's frames-only build, before and
# after B: EW2. The free RAM and the CPU load are printed at the start of every timing session. A time over its bar is WARN, not FAIL
Row 'ClothCheck.player' player 'cloth,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'ClothCheck.player'
    $script = Join-Path $PSScriptRoot 'cloth_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\cloth_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'cloth'
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17979', '--editor-port', '17978', '--timeout-min', '110')
        # EW2 against the last build: -LastBuild (Builds\AppPrev), a copy of the app player made before this phase's first integrated build
        $base = $LastBuildExe
        if (Test-Path -LiteralPath $base) { $pa += @('--baseline-exe', $base) }
        # EK5: the probe builds with CpuTargetsX64 16 (SSE4) and 64 (AVX2), when they exist
        foreach ($t in '16', '64') {
            $pe = Join-Path $Project "Builds\AppProbe72T$t\HS2Next.exe"
            if (Test-Path -LiteralPath $pe) { $pa += @("--probe-exe$t", $pe) }
        }
        $p = Invoke-Process $id 'python' $pa 115
        $rep = Copy-PlayerReport $id (Join-Path $out 'cloth_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $ew = @($lines | Where-Object { $_ -match '^(EW[0-9]+|EK[245]|ED4|EY4p)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($ew.Count) { '; ' + ($ew -join '; ') } else { '' })) $rep
    }
}

# DrapeCheck.player (Phase 7.2, 17.3; package T): python -I Tools\drape_player_check.py - the app player started by the script, sessions one at a
# time, judged over HTTP on port 17999: E a headless Editor BridgeServe (Burst JIT; port 17996, through unity_batch) and K1-K3 three player processes run DK1's drag of BR-Chan's top
# (S0-2's forward pull as one cloth.drag with bone points, physics and look off, Idle_00 at time 0 and speed 0, no floor) and save it: the drape blob's SHA-256 - DK2 the three processes
# (and two drags in each), the Editor's JIT against the player's AOT once bones.dump agrees on both sides; O1 / O2 the last build -LastBuild (Builds\AppPrev) and OF this build with
# Tests\WetProbe's frames-only build: DW2; B windowed 1920 x 1080, -noUi, the test plugin Tests\DrapeProbe, the frame cap off, illusion.hs2#10, both targets: DW1, DW4, DW6-DW13;
# U the same windowed with the UI and the drape tool driven through ui.input: DW3 (a drag through the tool), DW5 (push and freeze strokes, the tool's own frame function timed),
# DW14 (the hover). The free RAM and the CPU load are printed at the start of every timing session. A time over its bar is WARN, not FAIL. Images stay in the player's memory
Row 'DrapeCheck.player' player 'cloth,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'DrapeCheck.player'
    $script = Join-Path $PSScriptRoot 'drape_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\drape_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'drape'
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17999', '--editor-port', '17996', '--timeout-min', '90')
        # DW2 against the last build: -LastBuild (Builds\AppPrev), a copy of the app player made before this phase's first integrated build
        if (Test-Path -LiteralPath $LastBuildExe) { $pa += @('--baseline-exe', $LastBuildExe) }
        $p = Invoke-Process $id 'python' $pa 95
        $rep = Copy-PlayerReport $id (Join-Path $out 'drape_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $dw = @($lines | Where-Object { $_ -match '^(DW[0-9]+\w*|DK2\w*)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($dw.Count) { '; ' + ($dw -join '; ') } else { '' })) $rep
    }
}

# UndressCheck.player (Phase 7.3, 17.3; package T): python -I Tools\undress_player_check.py - the app player started by the script, sessions one at
# a time, judged over HTTP on port 17969: E a headless Editor BridgeServe (Burst JIT; port 17966, through unity_batch) and K1-K3 three player processes run OR1's slide and tear of
# BR-Chan's garments (physics and look off, Idle_00 at time 0 and speed 0, no floor) and save them: the drape blobs' SHA-256 with the tear log - OR2; O1 / O2 the last build
# -LastBuild (Builds\AppPrev) and OF this build with Tests\WetProbe's frames-only build: OW1; B windowed 1920 x 1080, -noUi, the test plugin Tests\UndressProbe, the frame cap
# off, illusion.hs2#10, both targets: OW2, OW4-OW10, OB7's landing on the map, then OV1p (the five walks of 15.5 in real frames); U the same windowed with the UI and the
# section driven through ui.input: OW3, OW11; S OS5 (a 7.3 file with a tear and a grab, opened, dragged and saved by the last build, then read by this one). The free RAM and
# the CPU load are printed at the start of every timing session. A time over its bar is WARN, not FAIL. Images stay in the player's memory
Row 'UndressCheck.player' player 'cloth,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'UndressCheck.player'
    $script = Join-Path $PSScriptRoot 'undress_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\undress_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'undress'
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17969', '--editor-port', '17966', '--timeout-min', '110')
        # OW1 and OS5 against the last build: -LastBuild (Builds\AppPrev), a copy of the app player made before this phase's first integrated build
        if (Test-Path -LiteralPath $LastBuildExe) { $pa += @('--baseline-exe', $LastBuildExe) }
        $p = Invoke-Process $id 'python' $pa 115
        $rep = Copy-PlayerReport $id (Join-Path $out 'undress_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $ow = @($lines | Where-Object { $_ -match '^(OW[0-9]+\w*|OR2\w*|OS5\w*|OB7\w*|OV1p\w*)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($ow.Count) { '; ' + ($ow -join '; ') } else { '' })) $rep
    }
}

# UndressRehearsal.player (Phase 7.3, 17.6; package T): python -I Tools\undress_player_check.py --rehearsal - OP13, the owner's trial steps 1-5
# once in the app player (windowed 1920 x 1080 with the UI, the owner's mods present) on the trial outfit of 17.6 worn by BR-Chan, through ui.input and ui.state only: each
# step's visible change measured as 12 does (a step that changes nothing is a FAIL line and goes to the lead); port 17969. WARN "development input absent" when a mod is missing
Row 'UndressRehearsal.player' player 'cloth,ui,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'UndressRehearsal.player'
    $script = Join-Path $PSScriptRoot 'undress_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\undress_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'undress_rehearsal'
        $p = Invoke-Process $id 'python' @('-I', $script, '--rehearsal', '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17969', '--timeout-min', '40') 45
        $rep = Copy-PlayerReport $id (Join-Path $out 'undress_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $op = @($lines | Where-Object { $_ -match '^OP13\w*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($op.Count) { '; ' + ($op -join '; ') } else { '' })) $rep
    }
}

# TearLookCheck.player (Phase 7.3a, 17.3; package T): python -I Tools\tearlook_player_check.py - the app player started by the script, sessions one
# at a time, judged over HTTP on port 17950: K1-K3 three -batchmode players with the test plugin Tests\TearLookProbe and E a headless Editor BridgeServe (port 17959, through
# unity_batch, the probe through -pluginsDir): QR4 (a heavy damage set's log, section 7 and holes; a tearRuns drag's drape) and QR1 (channel 6's SHA-256); O1 / O2 the last build
# -LastBuild (Builds\AppPrev, the 73f player) and OF this build with Tests\WetProbe's frames-only build: QW9 and QW2a; B windowed 1920 x 1080, -noUi, the probe, the frame cap
# off: QW3, QW4 (the derivation against the rebuild), QW8, QW5, QW6, QW10 with QG10 (a burst on a running ragdoll), then QV1p (the five walks of
# 12.2 in real frames, both variants); P the same on Builds\AppProbe73aT (frame timing stats on) when it exists: QW2b / QW2c (GPU at Z6's view; QW2a is the frame
# time at Z6's view against the last build); U the same with the UI: QW7 («Quick tear» at 85 % through the panel); S QS4 (a 7.3a file opened, dragged and saved by the last build and
# read back; T0's nine 73f files in Cache\fixtures73a opened and saved by this one). The free RAM and the CPU load over the minute before are printed at every timing session; a
# time over its bar is WARN, a time read while the other processes' CPU is over 15 % is a WARN "under load, not judged". Images stay in the player's memory
Row 'TearLookCheck.player' player 'cloth,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'TearLookCheck.player'
    $script = Join-Path $PSScriptRoot 'tearlook_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\tearlook_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'tearlook'
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17950', '--editor-port', '17959', '--timeout-min', '150')
        # QW9, QW2a and QS4 against the last build: -LastBuild (Builds\AppPrev), a copy of the app player made before this phase's first integrated build
        if (Test-Path -LiteralPath $LastBuildExe) { $pa += @('--baseline-exe', $LastBuildExe) }
        # QW2b / QW2c: a probe player of the same tree with frame timing stats on (Builds\AppProbe73aT; the release players have the setting off)
        $probeExe = Join-Path $Project 'Builds\AppProbe73aT\HS2Next.exe'
        if (Test-Path -LiteralPath $probeExe) { $pa += @('--probe-exe', $probeExe) }
        $p = Invoke-Process $id 'python' $pa 155
        $rep = Copy-PlayerReport $id (Join-Path $out 'tearlook_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $qw = @($lines | Where-Object { $_ -match '^(QW[0-9]+\w*|QR[14]\w*|QS4\w*|QG10\w*|QV1p\w*)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($qw.Count) { '; ' + ($qw -join '; ') } else { '' })) $rep
    }
}

# TearLookRehearsal.player (Phase 7.3a, 17.8; package T): python -I Tools\tearlook_player_check.py --rehearsal - QP11, the owner's trial steps 1-6 of
# 17.8 once in the app player (windowed 1920 x 1080 with the UI, the owner's mods present) on the trial outfit worn by BR-Chan, through ui.input and ui.state only, the probe for
# reads: each press's visible change measured (a step that changes nothing is a FAIL line QP11.<n> and goes to the lead); port 17950. WARN "development input absent" when a mod
# of the outfit is missing
Row 'TearLookRehearsal.player' player 'cloth,ui,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'TearLookRehearsal.player'
    $script = Join-Path $PSScriptRoot 'tearlook_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\tearlook_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'tearlook_rehearsal'
        $p = Invoke-Process $id 'python' @('-I', $script, '--rehearsal', '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17950', '--timeout-min', '45') 50
        $rep = Copy-PlayerReport $id (Join-Path $out 'tearlook_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $op = @($lines | Where-Object { $_ -match '^QP11\S*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($op.Count) { '; ' + ($op -join '; ') } else { '' })) $rep
    }
}

# ChainCheck.player (Phase 7.4, 19.1, 19.5; package T): python -I Tools\chain_player_check.py with the test plugin Tests\ChainProbe - the app player started by the script,
# sessions one at a time, judged over HTTP on port 18022: K1-K3 three -batchmode players and E a headless Editor BridgeServe (port 18005, through unity_batch): IR2 / IR4
# (chain-rich, every chain part under hair physics, 600 scene steps: the particles' bits); O the last build -LastBuild (Builds\AppPrev) against this one, alternating: IT1b;
# B windowed 1920 x 1080, -noUi, the probe and Tests\ClothProbe: IT1a, IT2-IT9 (stage 810 a frame by app.perf; IT2 <= 0.50 ms, IT3 <= 0.30, IT4 <= 2.3; IT9 against ZQ6's
# share), IR5; V windowed with the UI: IV1p (the five walks in real frames, both variants, images in memory); S IS4 (both orders with the last build). The free RAM and the
# CPU load over the minute before are printed at every timing session; a time over its bar is WARN, a time under load is a WARN "under load, not judged"
Row 'ChainCheck.player'   player 'cloth,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'ChainCheck.player'
    $script = Join-Path $PSScriptRoot 'chain_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 "no app player ($AppExe): run PlayerBuild.app" $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\chain_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'chain'
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '18022', '--editor-port', '18005', '--timeout-min', '180')
        if (Test-Path -LiteralPath $LastBuildExe) { $pa += @('--baseline-exe', $LastBuildExe) }
        $p = Invoke-Process $id 'python' $pa 185
        $rep = Copy-PlayerReport $id (Join-Path $out 'chain_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $it = @($lines | Where-Object { $_ -match '^(IT[0-9]\w*|IR[245]\w*|IS4\w*|IV1p\w*)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($it.Count) { '; ' + ($it -join '; ') } else { '' })) $rep
    }
}
# ChainRehearsal.player (Phase 7.4, 19.9; package T): python -I Tools\chain_player_check.py --rehearsal - the owner's trial steps 1-8 of 19.9 once in the app player
# (windowed 1920 x 1080 with the UI) on BR-Chan with «Straight2» and the pleated skirt, through ui.input and ui.state only (the probe for reads): each press's visible change
# within about 1 s (a step whose effect does not show is a FAIL line CR<step><x> and goes to the lead); port 18023
Row 'ChainRehearsal.player' player 'cloth,ui,player' -DevInputs 'Tools/targets.json' -Run {
    $id = 'ChainRehearsal.player'
    $script = Join-Path $PSScriptRoot 'chain_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 "no app player ($AppExe): run PlayerBuild.app" $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\chain_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'chain_rehearsal'
        $p = Invoke-Process $id 'python' @('-I', $script, '--rehearsal', '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '18023', '--timeout-min', '60') 65
        $rep = Copy-PlayerReport $id (Join-Path $out 'chain_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $fl = @($lines | Where-Object { $_ -match '^\S+\s+FAIL\s' } | Select-Object -First 4 | ForEach-Object { ($_ -split '\s+', 3)[0] })
        $cr = @($lines | Where-Object { $_ -match '^CR\S*\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) + $(if ($fl.Count) { '; FAIL ' + ($fl -join ', ') } else { '' }) +
            $(if ($cr.Count) { '; ' + ($cr -join '; ') } else { '' })) $rep
    }
}

# ChainCheck.timing (Phase 7.4, 19.5; package T; opt-in, the lead's ruling of 2026-11-17 19:2x): the time rows of ChainCheck.player alone for a quiet machine (step 7 of the
# integration): python -I Tools\chain_player_check.py --only O,B --rounds 7 --pairs 7 - IT1b alternating seven pairs with the last build -LastBuild, IT2-IT9 as medians of
# seven rounds, the load over the minute before printed at each; port 18022
Row 'ChainCheck.timing'   player 'cloth,player' -OptIn -DevInputs 'Tools/targets.json' -Run {
    $id = 'ChainCheck.timing'
    $script = Join-Path $PSScriptRoot 'chain_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 "no app player ($AppExe): run PlayerBuild.app" $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\chain_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'chain_timing'
        $pa = @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '18022', '--editor-port', '18005', '--timeout-min', '240', '--only', 'O,B', '--rounds', '7', '--pairs', '7')
        if (Test-Path -LiteralPath $LastBuildExe) { $pa += @('--baseline-exe', $LastBuildExe) }
        $p = Invoke-Process $id 'python' $pa 245
        $rep = Copy-PlayerReport $id (Join-Path $out 'chain_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $warnLine = @($lines | Where-Object { $_ -like 'WARN: *' } | Select-Object -First 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        if ($res -eq 'PASS' -and $warnLine -notmatch '^WARN: 0\b') { $res = 'WARN' }
        $it = @($lines | Where-Object { $_ -match '^(IT[0-9]\w*|LOAD\w*)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[2]; if ($s.Length -gt 90) { $s.Substring(0, 90) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code); " + $(if ($last) { $last } else { 'no report' }) + $(if ($warnLine -and $warnLine -notmatch '^WARN: 0\b') { "; $warnLine" } else { '' }) +
            $(if ($it.Count) { '; ' + ($it -join '; ') } else { '' })) $rep
    }
}

# AllocCheck.devplayer (Phase 7.4a package M; the lead's ruling): python -I Tools\alloc_player_check.py --exe <-AppDevDir>\HS2Next.exe runs the counted
# allocation checks in the development player: RW7c (Tools\ragdoll_player_check.py --only RW7c: a live control of Tests\ProbeKit's counter,
# RagdollPart.Tick 0 allocations over 1,000 frames, real frames with a body at most the median without one, the +10 control seen in both) and IT1c
# (Tools\chain_player_check.py --only IT1c: ClothPart.Apply + LateApply 0 allocations over 100,000 calls with a live control), each in a windowed
# session (1920 x 1080, -noUi) on ports 18031 / 18032. RagdollCheck.player's RW7 and ChainCheck.player's IT1a heap form are INFO lines since 7.4a.
# Report Spike\out\player\alloc\alloc_player_report.txt (first and last line "SUMMARY: N PASS, M FAIL"). Whole -Full only (or -Only); about 2 min.
Row 'AllocCheck.devplayer' player 'ragdoll,cloth,player' -WholeSuite -DevInputs 'Tools/targets.json' -Run {
    $id = 'AllocCheck.devplayer'
    $t0 = Get-Date
    $script = Join-Path $PSScriptRoot 'alloc_player_check.py'
    if (-not (Test-Path $AppDevExe)) { Add-Result $id 'FAIL' 0 "no development player ($AppDevDir\HS2Next.exe): run PlayerBuild.appdev" $null }
    elseif (-not (Test-Path $script)) { Add-Result $id 'FAIL' 0 'Tools\alloc_player_check.py is missing' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    elseif (-not (Enter-WindowedLocks $id 20)) { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes "exit 126; $(if ($LockError) { $LockError } else { "the GPU / input locks stayed held for $LockWaitMin min" })" $null }
    else {
        $out = Join-Path $PlayerOut 'alloc'
        try { $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppDevExe, '--project', $Project, '--out', $out, '--timeout-min', '15') 35 $false }
        finally { Exit-WindowedLocks }
        $rep = Copy-PlayerReport $id (Join-Path $out 'alloc_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        if ($res -eq 'PASS' -and -not ($last -match 'SUMMARY: (\d+) PASS, 0 FAIL')) { $res = 'FAIL' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed)' } 2 { ' (setup error)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $cl = @($lines | Where-Object { $_ -match '^(RW7c|IT1c|SETUP)\s' } | ForEach-Object { $x = $_ -split '\s+', 3; $s = $x[0] + ' ' + $x[1] + ' ' + $x[2]; if ($s.Length -gt 110) { $s.Substring(0, 110) } else { $s } })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($cl.Count) { '; ' + ($cl -join '; ') } else { '' })) $rep
    }
}

# MapPlayerCheck.player: the map shader targets in the app player (Tools/map_player_check.py, Phase 3.2 package B): SpeedTree7,
# the HS2Next map shaders, Terrain Lit and the skyboxes resolve (every maps-block slot on its target), captures for viewing.
Row 'MapPlayerCheck.player' player 'player,maps,shaders' -Run {
    $id = 'MapPlayerCheck.player'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'maps'
        Remove-TreeSafe $out
        $p = Invoke-Process $id 'python' @('-I', (Join-Path $PSScriptRoot 'map_player_check.py'), '--exe', $AppExe, '--out', $out, '--port', '17398') 25
        $rep = Copy-PlayerReport $id (Join-Path $out 'map_player_report.txt') $p.Start
        $sum = Read-Summary $rep
        $res = if ($p.Code -ne 0) { 'FAIL' } else { $sum.Result }
        Add-Result $id $res $p.Minutes ("exit $($p.Code); $($sum.Line)") $rep
    }
}

# EffectsPlayerCheck.player: the screen effects in the app player (Tools/effects_player_check.py, Phase 3.3 package B): the
# renderer's post-processing, the shipped template profile, the base grade, each effect changing a map-10 capture.
Row 'EffectsPlayerCheck.player' player 'player,effects' -Run {
    $id = 'EffectsPlayerCheck.player'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'effects'
        Remove-TreeSafe $out
        $epcArgs = @('-I', (Join-Path $PSScriptRoot 'effects_player_check.py'), '--exe', $AppExe, '--out', $out, '--port', '17398')
        # the Editor's run of the same cases (effects_player_check.py --url against BridgeServe, --out Spike\out\effects\editor_ref):
        # with it the player's effects are compared with the Editor's (same sign, mean within 8 / 255; Phase 5.R A3)
        $epcRef = Join-Path $SpikeOut 'effects\editor_ref\effects_stats.json'
        if (Test-Path $epcRef) { $epcArgs += @('--ref', $epcRef) }
        $p = Invoke-Process $id 'python' $epcArgs 20
        $rep = Copy-PlayerReport $id (Join-Path $out 'effects_player_report.txt') $p.Start
        $sum = Read-Summary $rep
        $res = if ($p.Code -ne 0) { 'FAIL' } else { $sum.Result }
        Add-Result $id $res $p.Minutes ("exit $($p.Code); $($sum.Line)") $rep
    }
}

# CapturePlayerCheck.player: screenshots in the app player (Tools/capture_player_check.py, Phase 3.6 package C): F11 and
# Shift+F11 through ui.input with the Studio UI (the fit size, <UserData>/cap), R-M1 GPU memory of 4K / 16.6 Mpix / 8K renders.
Row 'CapturePlayerCheck.player' player 'player,capture' -Run {
    $id = 'CapturePlayerCheck.player'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'capture'
        Remove-TreeSafe $out
        $p = Invoke-Process $id 'python' @('-I', (Join-Path $PSScriptRoot 'capture_player_check.py'), '--exe', $AppExe, '--out', $out, '--port', '17398') 30
        $rep = Copy-PlayerReport $id (Join-Path $out 'capture_player_report.txt') $p.Start
        $sum = Read-Summary $rep
        $res = if ($p.Code -ne 0) { 'FAIL' } else { $sum.Result }
        Add-Result $id $res $p.Minutes ("exit $($p.Code); $($sum.Line)") $rep
    }
}

# ---- Phase 5.2 player rows whose scripts take the GPU / input locks themselves (Tools\maker_session.py's helpers: the lock
# folder HS2NEXT_LOCK_DIR, the game gate of the local Tools\session_gate.json): the runner starts them without its -GpuLock
# (a lock it held would make them refuse with exit 2). Port 17396 (MakerSession.player, PerfCheck.player, AllCards.player;
# they never run together), 17392 (ModSweep.player).
# MakerSession.player (package K; opt-in, 65-75 min): python -I Tools\maker_session.py drives
# the app player over the bridge for 60 minutes (two SFW targets edited through every Maker list, their own coordinate
# re-applied, Studio item churn with undo / redo, a map per cycle, scene save / new / load and a character re-added every
# third cycle) under the game gate, the GPU / input locks, free RAM and a 75-min wall bound; samples the process's GPU memory
# (Windows counters), the working set, content.stats, app.perf and frame times every 30 s. Report <out>\summary.txt, first
# and last line "SUMMARY: <status>; <minutes> of 60 min, <n> cycle(s) done; KS1 ..., KS8 ..."; exit 0 pass, 1 a KS check
# failed or the run stopped (memory guard, device loss, error), 2 setup error / refused, 3 aborted by the game gate (WARN:
# repeat later).
Row 'MakerSession.player' player 'player,maker,ui,content' -OptIn -Run {
    $id = 'MakerSession.player'
    $script = Join-Path $PSScriptRoot 'maker_session.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $SpikeOut ('session\' + (Get-Date -Format 'yyyyMMdd-HHmm'))
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17396', '--minutes', '60', '--wall-min', '75') 80 $false
        $rep = Copy-PlayerReport $id (Join-Path $out 'summary.txt') $p.Start
        $first = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Select-Object -First 1) -join '' } else { '' }
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a KS check failed or the run stopped)' } 2 { ' (setup error / refused)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($first) { $first } else { 'no summary' })) $rep
    }
}

# PerfCheck.player (package K; opt-in, about 10 min with PF9): python -I
# Tools\perf_player_check.py - PF1 part-change frame times (cold / warm / hovered, a mod head), PF2 the first redirected load,
# PF4 a list scroll, PF5 the hair part switch, PF6 the first draw-type switch, PF8 the LUT bake and frame timing, PF9 GPU memory
# of the 20 largest maps, UUA the UnloadUnusedAssets cost with 0 / 2 / 4 characters. A missed target is a measurement (MISSED,
# recorded), not a failure. Report <out>\perf_player_check_report.txt, first and last line "SUMMARY: N MET, M MISSED,
# K INFO, S SKIP, F FAIL"; exit 0 no FAIL, 1 a check failed, 2 setup error / refused, 3 aborted by the game gate.
Row 'PerfCheck.player' player 'player,maker,content' -OptIn -Run {
    $id = 'PerfCheck.player'
    $script = Join-Path $PSScriptRoot 'perf_player_check.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'perf'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17396', '--only', 'PF1,PF2,PF4,PF5,PF6,PF8,PF9,UUA', '--timeout-min', '25') 30 $false
        $rep = Copy-PlayerReport $id (Join-Path $out 'perf_player_check_report.txt') $p.Start
        $last = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -Last 1) -join '' } else { '' }
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        Add-Result $id $res $p.Minutes ("exit $($p.Code); " + $(if ($last) { $last } else { 'no report' })) $rep
    }
}

# Startup.player (Phase 5.3 package P; opt-in, about 3-5 min): python -I Tools\startup_check.py -
# SU1 warm starts (batch and with the UI) to ping.appReady, SU2 the cold start of a fresh copy of the player folder, SU3 the app's
# own stages, SU5 the first UI frame, the phases of each start and QUIT (app.quit exit 0 within 10 s); the app player with
# -batchmode, the project's settings and cache, its own UserData per start, port 17611. The runner holds the GPU and input locks
# (the script takes none); the script applies the game gate. Report <out>\startup_check_report.txt, first and last line
# "SUMMARY: N MET, M MISSED, K INFO, F FAIL" (a missed target is a measurement, not a failure); exit 0 no FAIL, 1 a start
# failed, 2 setup error / refused, 3 aborted by the game gate (WARN).
Row 'Startup.player' player 'player,setup' -OptIn -Run {
    $id = 'Startup.player'
    $t0 = Get-Date
    $script = Join-Path $PSScriptRoot 'startup_check.py'
    if (-not (Test-Path -LiteralPath $script)) { Add-Result $id 'FAIL' 0 'Tools\startup_check.py is missing' $null }
    elseif (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    elseif (-not (Enter-WindowedLocks $id 20)) { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes "exit 126; $(if ($LockError) { $LockError } else { "the GPU / input locks stayed held for $LockWaitMin min" })" $null }
    else {
        $out = Join-Path $PlayerOut 'startup'
        try { $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17611') 20 $false }
        finally { Exit-WindowedLocks }
        $rep = Copy-PlayerReport $id (Join-Path $out 'startup_check_report.txt') $(if ($p) { $p.Start } else { $t0 })
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $last = @($lines | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a start failed)' } 2 { ' (setup error / refused)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $su = @($lines | Where-Object { $_ -match '^(SU\d|QUIT)\s+(MET|MISSED|INFO|FAIL)\b' } | ForEach-Object { $_.Trim() })
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($su.Count) { '; ' + ($su -join '; ') } else { '' })) $rep
    }
}

# ModSweep.player (package W; whole suite only, about 1 min per row): the Studio item rows that
# once ended an Editor process (Tools\mod_sweep_player_rows.txt, a tracked list: the effects pack's truncated meshes and the
# load-count crashes; the item corpus's crash list is empty since the 5.2 fixes) added one by one in a fresh app player with item.add, deleted, app.quit (python -I
# Tools\mod_sweep_player.py; the game gate, the GPU / input locks, the System log's nvlddmkm events per row). Report
# Spike\out\modsweep\player\mod_sweep_player_report.txt ("RESULT rows=N added=N refused=N died=N hung=N ..." and the last
# line "SUMMARY: N PASS, M FAIL"); exit 0 no row ended a player, 1 some row did, 2 setup error, 3 aborted by the game gate
# (WARN: repeat later) (WARN when the row list is absent: nothing to add).
Row 'ModSweep.player' player 'player,items,content' -WholeSuite -Run {
    $id = 'ModSweep.player'
    $rows = Join-Path $PSScriptRoot 'mod_sweep_player_rows.txt'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Test-Path -LiteralPath $rows)) { Add-Result $id 'WARN' 0 'no Tools\mod_sweep_player_rows.txt: no row to add' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $SpikeOut 'modsweep\player'
        $p = Invoke-Process $id 'python' @('-I', (Join-Path $PSScriptRoot 'mod_sweep_player.py'), '--rows', $rows, '--exe', $AppExe, '--out', $out, '--port', '17392') 40 $false
        $rep = Copy-PlayerReport $id (Join-Path $out 'mod_sweep_player_report.txt') $p.Start
        $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
        $result = @($lines | Where-Object { $_ -like 'RESULT *' } | Select-Object -Last 1) -join ''
        $last = if ($lines.Count) { $lines[-1] } else { '' }
        $res = 'FAIL'
        if ($p.Code -eq 0 -and $last -match 'SUMMARY: (\d+) PASS, (\d+) FAIL') { $res = if ([int]$Matches[2] -eq 0) { 'PASS' } else { 'FAIL' } }
        elseif ($p.Code -eq 3) { $res = 'WARN' }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a row ended a player)' } 2 { ' (setup error / refused)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($result) { "$result; " } else { '' }) + $(if ($last) { $last } else { 'no report' })) $rep
    }
}

# AllCards.player (package K for package Q, l.531 / l.532; whole suite only, about 15-25 min):
# python -I Tools\allcards_player.py builds every file of the card folders (Tools\targets.json cards: the 957 cards and 27
# non-character files) once in the app player, graphics with the UI off, through scene.new / chara.load cycles with the drawn
# materials of the five part sets read in the same request; counts failures by class, managed exceptions, native crashes (the
# walk resumes at the next file in a new player, at most 5 restarts), device loss, the slots drawn with the URP/Lit fallback
# (unfitted shaders), the textures the texture check patched / refused, and the build times. No image; card files by count /
# walk index only. Takes the GPU and input locks itself and applies the game gate. Report <out>\allcards_player_report.txt,
# first and last line "SUMMARY: N PASS, M FAIL" (AP1-AP4 checks, AP5-AP7 info), or "SUMMARY: refused: ..." when refused; exit 0 pass, 1 a check failed or the run
# stopped, 2 setup error / refused, 3 aborted by the game gate (WARN).
Row 'AllCards.player' player 'player,cards-full,chara-render,content' -WholeSuite -Run {
    $id = 'AllCards.player'
    $script = Join-Path $PSScriptRoot 'allcards_player.py'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $PlayerOut 'allcards'
        $p = Invoke-Process $id 'python' @('-I', $script, '--exe', $AppExe, '--project', $Project, '--out', $out, '--port', '17396', '--timeout-min', '45') 55 $false
        $rep = Copy-PlayerReport $id (Join-Path $out 'allcards_player_report.txt') $p.Start
        $last = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -Last 1) -join '' } else { '' }
        $res = switch ($p.Code) { 0 { 'PASS' } 3 { 'WARN' } default { 'FAIL' } }
        $why = switch ($p.Code) { 0 { '' } 1 { ' (a check failed or the run stopped)' } 2 { ' (setup error / refused)' } 3 { ' (aborted by the game gate: repeat later)' } 124 { ' (no exit: stopped)' } default { '' } }
        $extra = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_ -match '^AP[1-7] ' } | ForEach-Object { ($_ -split ' ', 3)[2] }) -join '; ' } else { '' }
        Add-Result $id $res $p.Minutes ("exit $($p.Code)$why; " + $(if ($last) { $last } else { 'no report' }) + $(if ($extra) { '; ' + $extra } else { '' })) $rep
    }
}

# ModSweep.playerHeader (package W; whole suite only, about 5 min): the Studio item rows of every
# bundle whose UnityFS header names a Unity release type other than f (python -I Tools\mod_sweep_report.py header-rows: the scan
# cache only, about 15 s; 459 rows on the reference install), added in turn in one app player (python -I Tools\mod_sweep_player.py
# --one-player: a fresh player after a death, one new UserData per pass, so the crash quarantine refuses a bundle after its first
# death; the script takes the GPU / input locks and the game gate itself). Report Spike\out\modsweep\player_header\
# mod_sweep_player_report.txt ("RESULT rows=N added=N refused=N died=N ... firstDeaths=N repeatDeaths=N quitDeaths=N players=N");
# PASS no death, WARN only first-use deaths that the quarantine then refused (the known one is an open item), WARN when
# aborted by the game gate (exit 3: repeat later), FAIL otherwise (a death after the first use, a device loss, a setup error, no exit).
Row 'ModSweep.playerHeader' player 'player,items,content' -WholeSuite -Run {
    $id = 'ModSweep.playerHeader'
    if (-not (Test-Path $AppExe)) { Add-Result $id 'FAIL' 0 'no app player (Builds\App\HS2Next.exe): run PlayerBuild.app' $null }
    elseif (-not (Wait-FreeRam)) { Add-Result $id 'FAIL' 30 'less than 8 GB of free RAM for 30 min' $null }
    else {
        $out = Join-Path $SpikeOut 'modsweep\player_header'
        New-Item -ItemType Directory -Force $out | Out-Null
        $rowsFile = Join-Path $out 'header_rows.txt'
        $h = Invoke-Process "$id.rows" 'python' @('-I', (Join-Path $PSScriptRoot 'mod_sweep_report.py'), 'header-rows', '--out', $rowsFile) 5 $false
        if ($h.Code -ne 0 -or -not (Test-Path -LiteralPath $rowsFile)) { Add-Result $id 'FAIL' $h.Minutes "header-rows exit $($h.Code)" $null }
        else {
            $p = Invoke-Process $id 'python' @('-I', (Join-Path $PSScriptRoot 'mod_sweep_player.py'), '--one-player', '--rows', $rowsFile, '--exe', $AppExe, '--out', $out, '--port', '17392') 30 $false
            $rep = Copy-PlayerReport $id (Join-Path $out 'mod_sweep_player_report.txt') $p.Start
            $lines = if ($rep) { @(Get-Content -LiteralPath $rep -Encoding UTF8 | Where-Object { $_.Trim() }) } else { @() }
            $result = @($lines | Where-Object { $_ -like 'RESULT *' } | Select-Object -Last 1) -join ''
            $kv = @{}; foreach ($m in [regex]::Matches($result, '(\w+)=(\d+)')) { $kv[$m.Groups[1].Value] = [int]$m.Groups[2].Value }
            $res = if ($p.Code -eq 0) { 'PASS' }
                   elseif ($p.Code -eq 3) { 'WARN' }
                   elseif ($p.Code -eq 1 -and $kv['firstDeaths'] -gt 0 -and $kv['repeatDeaths'] -eq 0 -and $kv['quitDeaths'] -eq 0 -and $kv['deviceLoss'] -eq 0) { 'WARN' }
                   else { 'FAIL' }
            $why = if ($p.Code -eq 3) { ' (aborted by the game gate: repeat later)' } elseif ($res -eq 'WARN') { ' (first-use deaths, quarantined afterwards)' } else { '' }
            Add-Result $id $res ($h.Minutes + $p.Minutes) ("exit $($p.Code)$why; " + $(if ($result) { $result } else { 'no report' })) $rep
        }
    }
}

# ---- full group (-Full only). The corpus rows carry only 'cards-full' (ItemTest.corpus: 'items'), so a change selects
# them only when Tools\test_areas.json gives it cards-full (characters, import, card data, shared parts).
# Phase 5.2 (AX10 = 85 of 86 numbers equal on one commit): the all-card rows AllCards
# replaced stay as opt-in rows for targeted runs (ImportTest.full, CharaDocBuildTest.all, MakerCoreTest.all, MakerEditTest.all,
# CoordApply.all, LooseTextureTest.cards; CardImport.* above); MakerEditTest.fuzzfull runs in the whole suite only (AX3)
Row 'ImportTest.full'       full 'cards-full'             'ImportTest.RunFull' @() 'Spike\out\import\import_report_full.txt' -OptIn
Row 'CharaDocBuildTest.all' full 'cards-full'                    'CharaDocBuildTest.Run' @('-all') 'Spike\out\import\docbuild_report.txt' -OptIn -TimeoutMin 60 -DevInputs 'Tools/targets.json'
# Phase 4.0: the S1 baselines of every card (missing ones written, existing ones kept; re-take with
# -overwrite by hand after a deliberate delta) and S1 on every card
Row 'MakerCoreTest.baseline' full 'maker'                        'MakerCoreTest.RunBaseline' @('-all') 'Spike\out\maker\maker_baseline_report.txt' -TimeoutMin 150
Row 'MakerCoreTest.all'     full 'cards-full,maker'              'MakerCoreTest.RunS1' @('-all') 'Spike\out\maker\maker_s1_report.txt' -OptIn -TimeoutMin 150
# Phase 4.0 package C: S2 on every card (957 pairs within sex, cyclic) and the realization fuzz at its -Full size (200 x 60)
Row 'MakerEditTest.all'     full 'cards-full,maker'              'MakerEditTest.RunS2' @('-all') 'Spike\out\maker\maker_s2_report.txt' -OptIn -TimeoutMin 240
Row 'MakerEditTest.fuzzfull' full 'maker'                        'MakerEditTest.RunFuzz' @('-full') 'Spike\out\maker\maker_fuzz_report.txt' -WholeSuite -TimeoutMin 240
# Phase 4.6 package A: every .hs2n* file under the project's UserData, Spike\out and Cache read by the frozen reader (no error,
# no warning); CoordApply.all: every installed coordinate card (female onto BR-Chan, male onto HERO107) worn in mode All = a
# fresh build of the merged documents, saved as .hs2ncoord and reloaded byte-equal (bundles released every 10 files)
Row 'MakerFileTest.userfiles' full 'save,maker'                   'MakerFileTest.RunUserFiles' @() 'Spike\out\maker\maker_file_userfiles_report.txt' -TimeoutMin 30
Row 'CoordApply.all'        full 'cards-full,maker'              'MakerFileTest.RunCoordApply' @() 'Spike\out\maker\maker_file_coordapply_report.txt' -OptIn -TimeoutMin 60
# Phase 4.2 package L (GB10): the character cards whose slots use a loose-PNG texture (Spike/out/maker/loose_cards.txt), and
# S1 against the stored baselines with every difference explained as a loose texture slot or the Y10 bust gravity (the check
# before an S1 re-take of either cause; equal baselines give 0 differences)
Row 'LooseTextureTest.cards' full 'cards-full,maker'           'LooseTextureTest.RunCards' @() 'Spike\out\maker\loose_cards_report.txt' -OptIn -TimeoutMin 30
Row 'LooseTextureTest.s1explain' full 'cards-full,maker'       'LooseTextureTest.RunS1Explain' @('-all') 'Spike\out\maker\loose_s1_explain_report.txt' -OptIn -TimeoutMin 90
# Phase 4.3 package A (10 item 6; opt-in): S1's build path on every card against the stored
# baselines, every differing line classified (mesh, deco, rendHair-empty; other = FAIL) - the check before the 4.3 re-take
Row 'MakerHairTest.s1explain' full 'cards-full,maker'          'MakerHairTest.RunS1Explain' @('-all') 'Spike\out\maker\maker_hair_s1explain_report.txt' -OptIn -TimeoutMin 90
# Phase 4.4 (10 item 7; opt-in): the checks before an S1 re-take of the redirect. The redirect's
# explain builds every card with the redirect on and compares it with a snapshot of the same tree with both switches off
# (written first into Cache\maker\s1off by MakerCoreTest.RunBaseline -all -dir ... -sideloader off): every differing line
# classified (redirect.body, .bodyUncensor, .hairCopy, .kimono, .modCopy; other = FAIL), the lines that differ from the S1
# baselines with the switches off counted apart; the clothes explain compares the switches-off build with the S1 baselines
# (clothes.break, clothes.state; other = FAIL)
Row 'AssetRedirectTest.s1explain' full 'cards-full,maker' -OptIn -Run {
    $id = 'AssetRedirectTest.s1explain'
    $off = Join-Path $Project 'Cache\maker\s1off'
    $t0 = Get-Date
    $r0 = Invoke-Unity "$id.off" 'MakerCoreTest.RunBaseline' @('-all', '-overwrite', '-dir', $off, '-sideloader', 'off') $false 'Spike\out\maker\maker_baseline_report.txt' 150
    $s0 = Read-Summary $r0.Report
    if ((Judge $r0 $s0) -ne 'PASS') { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes "the switches-off snapshots: exit $($r0.Code); $($s0.Line)" $r0.Report; return }
    $r = Invoke-Unity $id 'AssetRedirectTest.RunS1Explain' @('-all', '-offDir', $off) $false 'Spike\out\maker\asset_redirect_s1explain_report.txt' 150
    $sum = Read-Summary $r.Report
    $line = "switches-off snapshots: $($s0.Line); explain: $($sum.Line)"; if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
    Add-Result $id (Judge $r $sum) ((Get-Date) - $t0).TotalMinutes $line $r.Report
}
Row 'MakerClothesTest.s1explain' full 'cards-full,maker'       'MakerClothesTest.RunS1Explain' @('-all') 'Spike\out\maker\maker_clothes_s1explain_report.txt' -OptIn -TimeoutMin 120
# Phase 4.5 (9.2, 10 item 7; opt-in): S1's build path on every card against the stored baselines,
# every differing line classified (acc.hairType, acc.alpha4, acc.visibility; other = FAIL) - the check before the 4.5 re-take
Row 'MakerAccessoriesTest.s1explain' full 'cards-full,maker'   'MakerAccessoriesTest.RunS1Explain' @('-all') 'Spike\out\maker\maker_accessories_s1explain_report.txt' -OptIn -TimeoutMin 120
# Phase 5.M (integrator T; opt-in): S1's build path on every card against the stored baselines, every differing line
# classified (mosaic.material, mosaic.mesh, policy.meMosaicSkip, policy.extSummary, policy.uncensorOff; other = FAIL) -
# the check before the 5.M re-take; the classes per card in maker\mosaic_s1explain_cards.tsv
Row 'MosaicExplainTest.s1explain' full 'cards-full,maker'      'MosaicExplainTest.RunS1Explain' @('-all') 'Spike\out\maker\mosaic_s1explain_report.txt' -OptIn -TimeoutMin 120
# Phase 5.2 package S (ST5; opt-in): ModShaderS1Explain - the S1 snapshots of the visual targets + 20, the cards whose
# MaterialEditor edits name a replaced shader (-me) and the -only cards against their baselines, every differing line
# classified (shader.tail, me.keywords; other = FAIL with the tokens before => after) - the check before the 5.2 re-take
Row 'ModShaderTest.s1explain' full 'cards-full,maker,shaders'  'ModShaderS1Explain.Run' @('-me') 'Spike\out\modshaders\mod_shader_s1explain_report.txt' -OptIn -TimeoutMin 60
# Phase 6.3a package M (FM14; opt-in): the census of a card's bone modifiers in real frames, -nographics: every
# card with modifiers built twice, modifiers off and on, in the same order; per modifier and channel on = off with the modifier composed
# (1e-4, 0.01 deg) on the rows 19/0/0, dance_00, 19/0/0, Chair_A, 19/0/0, and on a sample Chair_A and attack_01 as first binds and a scene
# save and load. Exceptions: Tools/modifier_known.json, each with a reason and a count (empty). About 38 min; the row's first line SUMMARY
Row 'AdvancedPoseTest.recon' full 'motion,advancedPose'        'AdvancedPoseTest.ReconPlay' @() 'Spike\out\advancedpose\recon_play.txt' -NoQuit -OptIn -TimeoutMin 60 -DevInputs 'Tools/targets.json'
# Phase 6.4 (opt-in, once at the end of a phase that touches the arrays): MaterialEditTest.corpus, one process, files by
# hash, numbers only, on the 477 files with items: MY1 the import against Cache\maker\me_corpus_7b8c37c.tsv (the record on 1.2.0's import code, never
# taken again), MY2 one edit of each kind on every array leaves the documents equal but for that member, MY3 what the items of the 164 cards do
# now and each stored original against the baseline, MY4 the hair class on the cards with hair modifiers, MY5 two coordinates wearing one part, in both
# orders (the folder's order reaches one). -suite keeps the process open after a failed group. About 15 min
Row 'MaterialEditTest.corpus' full 'materials,cards-full'      'MaterialEditTest.RunCorpus' @('-suite') 'Spike\out\maker\material_edit_corpus_report.txt' -OptIn -TimeoutMin 45 -DevInputs 'Tools/targets.json,Cache/maker/me_corpus_7b8c37c.tsv'
# MaterialEditTest.values (Phase 6.4 package R; opt-in): on every installed character card with items the value items leave through the value pass and
# come back, and after each step the node equals a fresh build of the same documents, 0 rebuilds; -limit N, -from N, -hash a+b. About 3.5 min
Row 'MaterialEditTest.values' full 'materials,cards-full'      'MaterialEditTest.RunValues' @() 'Spike\out\maker\material_edit_values_report.txt' -OptIn -TimeoutMin 20 -DevInputs 'Tools/targets.json'
# Phase 4.4 (packages R / R2): AR11 loads every asset name of every redirectable path through the rule, AR12 opens every serving
# copy of the census's 5 CAB-sharing paths at once (the CAB rewrite), RU3 measures the costs (its upgrade of a version 6 scan
# cache reads every zipmod manifest: about 5 min of the row); headless only (a graphics device once lost itself on a bad-mip
# mod texture in the sweep); in -Full instead of -Quick (a decision)
Row 'AssetRedirectTest.sweep' full 'content,chara-build'         'AssetRedirectTest.Run' @('-only', 'AR11+AR12+RU3') 'Spike\out\maker\asset_redirect_report.txt' -TimeoutMin 60
# Why a corpus chunk must not be retried ('' = retry or done): compile errors, exit 126 (the GPU lock stayed held: the
# job did not start), or a Unity lock or free-RAM wait timeout (exit 125 with unity_batch's mutex, lock-file or free-RAM
# wait line: no Unity started). A 125 stall stop is retried: the map or bundle in flight is recorded and skipped on the
# rerun.
function Get-CorpusHalt($r) {
    if ($script:CompileFailed) { return 'compile errors' }
    if ($r.Code -eq 126) { return 'exit 126' }
    if ($r.Code -eq 125 -and $r.Console -and (Test-Path -LiteralPath $r.Console) -and
        (Select-String -LiteralPath $r.Console -Pattern '\[unity_batch\] (runner mutex|lock|free RAM) wait timeout' -Quiet)) {
        return 'the Unity lock or free-RAM wait timed out'
    }
    return ''
}
# The rows after a corpus chunk's range: the N of its report's "rows after this chunk: N" line (0 without a report or
# without the line).
function Get-CorpusRest($r) {
    if (-not $r.Report -or -not (Test-Path -LiteralPath $r.Report)) { return 0 }
    $m = @(Select-String -LiteralPath $r.Report -Pattern 'rows after this chunk: (\d+)' -Encoding UTF8 | Select-Object -Last 1)
    if ($m.Count -eq 0) { return 0 }
    return [int]$m[0].Matches[0].Groups[1].Value
}
# MapTest.corpus: every map row (684) loaded and unloaded in play mode, in chunks of 100 maps
# per Editor process (-nographics); a map whose bundle crashes or stalls Unity is recorded by the test and skipped on the
# rerun; a Unity lock or free-RAM wait timeout or compile errors stop the row (the remaining chunks FAIL "not run").
# Each chunk's report prints the rows after its range; the last chunk (.6) is WARN "N rows after the last chunk not
# tested" when rows remain after it (a FAIL stays FAIL).
Row 'MapTest.corpus'        full 'maps' -ResultIds 'MapTest.corpus.*' -Run {
    $halt = ''
    for ($chunk = 0; $chunk -lt 7; $chunk++) {
        $id = "MapTest.corpus.$chunk"
        if ($halt) { Add-Result $id 'FAIL' 0 "not run: $halt" $null; continue }
        $rep = "Spike\out\maps\map_corpus_report_$chunk.txt"
        $a = @('-from', "$($chunk * 100)", '-limit', '100', '-tag', "$chunk")
        $min = 0.0
        for ($try = 1; $try -le 4; $try++) {
            $r = Invoke-Unity $id 'MapTest.RunCorpus' $a $false $rep 180 $true
            $min += $r.Minutes
            $halt = Get-CorpusHalt $r
            if ($halt -or $r.Code -eq 0 -or $r.Code -eq 1 -or $r.Code -eq 124) { break }
            $kind = if ($r.Code -eq 125) { 'stalled' } else { 'crashed' }
            Write-Host "[run_tests] $id $kind (exit $($r.Code)); rerun $($try + 1) skips the recorded map"
        }
        $sum = Read-Summary $r.Report
        $line = $sum.Line; if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
        if ($halt) { $line = "$halt; $line" }
        $res = Judge $r $sum
        if ($chunk -eq 6) {
            $rest = Get-CorpusRest $r
            if ($rest -gt 0) { $line += "; WARN $rest rows after the last chunk not tested"; if ($res -eq 'PASS') { $res = 'WARN' } }
        }
        Add-Result $id $res $min $line $r.Report
    }
}
Row 'ItemTest.corpus'       full 'items' -ResultIds 'ItemTest.corpus.*' -Run {
    # M9 in chunks of 5,000 rows (the Editor's asset-path table crashes natively after some 10,000 bundle loads in one
    # process); a row whose bundle crashes or stalls Unity is recorded by the test and skipped on the rerun; a Unity lock
    # or free-RAM wait timeout or compile errors stop the row (the remaining chunks FAIL "not run"). Each chunk's report
    # prints the rows after its range; the last chunk (.5) is WARN "N rows after the last chunk not tested" when rows
    # remain after it (a FAIL stays FAIL).
    # ItemTest.corpus.total sums the chunks' "corpus totals:" lines: the fallback rows of all chunks against the known
    # missing prefabs of the whole list. PASS equal; WARN when the shortfall is no more than the crash-skipped known rows,
    # or when the list is longer than the six chunks (30,000 rows); FAIL otherwise or when a chunk has no such line. The
    # text names the known missing prefabs that load (a stale expectation file; each chunk FAILs its own check for them).
    $totList = 0; $totKnown = 0; $totOk = 0; $totCrashKnown = 0; $totLoaded = 0; $noTotals = @(); $noExpect = @()
    $totRe = 'corpus totals: list (\d+), known missing in list (\d+), from \d+, rows \d+, fallback ok (\d+), crash-skipped \d+, crash-skipped known (\d+)(?:, known loaded (\d+))?'
    $halt = ''
    for ($chunk = 0; $chunk -lt 6; $chunk++) {
        $id = "ItemTest.corpus.$chunk"
        if ($halt) { Add-Result $id 'FAIL' 0 "not run: $halt" $null; $noTotals += $chunk; continue }
        $rep = "Spike\out\items\item_corpus_report_$chunk.txt"
        $a = @('-from', "$($chunk * 5000)", '-limit', '5000', '-tag', "$chunk")
        $min = 0.0
        for ($try = 1; $try -le 4; $try++) {
            $r = Invoke-Unity $id 'ItemTest.RunCorpus' $a $false $rep 60
            $min += $r.Minutes
            $halt = Get-CorpusHalt $r
            if ($halt -or $r.Code -eq 0 -or $r.Code -eq 1 -or $r.Code -eq 124) { break }
            $kind = if ($r.Code -eq 125) { 'stalled' } else { 'crashed' }
            Write-Host "[run_tests] $id $kind (exit $($r.Code)); rerun $($try + 1) skips the recorded bundle"
        }
        $sum = Read-Summary $r.Report
        $line = $sum.Line; if ($r.Code -ne 0) { $line = "exit $($r.Code); $line" }
        if ($halt) { $line = "$halt; $line" }
        $cres = Judge $r $sum
        if ($chunk -eq 5) {
            $rest = Get-CorpusRest $r
            if ($rest -gt 0) { $line += "; WARN $rest rows after the last chunk not tested"; if ($cres -eq 'PASS') { $cres = 'WARN' } }
        }
        Add-Result $id $cres $min $line $r.Report
        $repLines = if ($r.Report -and (Test-Path -LiteralPath $r.Report)) { @(Get-Content -LiteralPath $r.Report -Encoding UTF8) } else { @() }
        $tl = @($repLines | Where-Object { $_ -match $totRe } | Select-Object -Last 1)
        if ($tl.Count -and $tl[0] -match $totRe) {
            $totList = [int]$Matches[1]; $totKnown = [int]$Matches[2]; $totOk += [int]$Matches[3]; $totCrashKnown += [int]$Matches[4]
            if ($Matches[5]) { $totLoaded += [int]$Matches[5] }
        }
        elseif (@($repLines | Where-Object { $_ -match 'expectation file absent' }).Count) { $noExpect += $chunk }
        else { $noTotals += $chunk }
    }
    if ($noTotals.Count) { $res = 'FAIL'; $text = "no 'corpus totals' line in chunk(s) $($noTotals -join ', ')" }
    elseif ($noExpect.Count) { $res = 'WARN'; $text = "expectation file absent in chunk(s) $($noExpect -join ', '): M9 skipped" }
    else {
        $deficit = $totKnown - $totOk
        $res = if ($deficit -eq 0) { 'PASS' } elseif ($deficit -gt 0 -and $deficit -le $totCrashKnown) { 'WARN' } else { 'FAIL' }
        $text = "fallback ok $totOk of $totKnown known missing prefabs in the list (crash-skipped known $totCrashKnown); list $totList rows"
        if ($totLoaded -gt 0) { $text += "; $totLoaded known missing prefabs load (the expectation file is stale)" }
        if ($totList -gt 30000) {
            if ($res -eq 'PASS') { $res = 'WARN' }
            $text += '; the six chunks cover 30,000 rows: the rest of the list was not run'
        }
    }
    Add-Result 'ItemTest.corpus.total' $res 0 $text $null
}
# ModSweepTest (Phase 5.2 package W; opt-in, a night run of hours): the mod-wide sweep.
# Tools\mod_sweep_report.py worklist writes the work list of every list row of the zipmod set into Spike\out\modsweep\<stamp>
# (SW1: its counts = Tools\survey\zipmod_content_census.txt); headless Unity processes of ModSweepTest.Run (each at most 4,000
# bundle loads: the Editor dies natively after about 10,000 opens in one process) resume until `status` says done, a row left
# in flight by a dead chunk process running alone next (bound 6 min: crash, or a load-count crash); then `report` writes
# report.tsv and summary.txt (the item / map classes from the newest corpus rows files, the HS2 evidence of
# Tools\survey\mod_sweep_hs2.tsv). PASS: the work list complete (SW1), every row done, no FAIL line among SW2 / SW4 / SW6 and
# SW7 PASS or OPEN (OPEN: the graphics pass or the player pass is not folded in). The committed copy of the summary
# (Tools\survey\mod_sweep_summary.txt) is written by hand (`report --summary`).
Row 'ModSweepTest'          full 'content,maker,items,maps' -OptIn -Run {
    $id = 'ModSweepTest'
    $t0 = Get-Date
    $tool = Join-Path $PSScriptRoot 'mod_sweep_report.py'
    $dir = Join-Path $SpikeOut "modsweep\$Stamp"
    $t = Invoke-Tool 'ModSweepTest.worklist' 'python' @('-I', $tool, 'worklist', '--dir', $dir) 30
    $wl = @($t.Lines)
    $code = $t.Code
    $wl | Out-File (Join-Path $OutDir 'ModSweepTest.worklist.console.txt') -Encoding utf8
    $sw1 = @($wl | Where-Object { $_ -match 'SW1' } | Select-Object -Last 1) -join ''
    if ($code -ne 0) { Add-Result $id 'FAIL' ((Get-Date) - $t0).TotalMinutes "worklist exit $code; $sw1" $null; return }
    $procs = 0; $iso = 0; $lastSt = ''; $same = 0; $stop = ''
    while ($true) {
        if (((Get-Date) - $t0).TotalMinutes -gt 600) { $stop = 'the wall bound (600 min)'; break }
        if ($procs -ge 60) { $stop = '60 processes'; break }
        $t = Invoke-Tool 'ModSweepTest.status' 'python' @('-I', $tool, 'status', '--dir', $dir) 5
        if ($t.Code -eq 124) { $stop = 'mod_sweep_report status timed out'; break }
        $st = @($t.Out) -join ' '
        if ($st -like 'done*') { break }
        if ($st -eq $lastSt) { $same++ } else { $same = 0 }
        if ($same -ge 3) { $stop = "no progress in three processes ($st)"; break }
        $lastSt = $st
        # a row left by a dead chunk process runs alone next (the short bound); otherwise a chunk
        $curF = Join-Path $dir 'current.txt'
        $mode = if (Test-Path -LiteralPath $curF) { @((Get-Content -LiteralPath $curF -Raw) -split "`t")[1] } else { '' }
        $to = 60
        if ($mode -eq 'chunk') { $to = 6; $iso++ }
        $r = Invoke-Unity "$id.$procs" 'ModSweepTest.Run' @('-dir', $dir) $false $null $to
        $procs++
        if ($script:CompileFailed) { $stop = 'compile errors'; break }
        if ($r.Code -eq 2) { $stop = 'a setup error (exit 2)'; break }
        if ($r.Code -eq 125) { $stop = 'the Unity lock or free-RAM wait timed out'; break }
    }
    $rp = @((Invoke-Tool 'ModSweepTest.report' 'python' @('-I', $tool, 'report', '--dir', $dir) 30).Lines)
    $rp | Out-File (Join-Path $OutDir 'ModSweepTest.report.console.txt') -Encoding utf8
    $sumF = Join-Path $dir 'summary.txt'
    $copied = $null
    if (Test-Path -LiteralPath $sumF) { $copied = Join-Path $OutDir 'ModSweepTest__summary.txt'; Copy-Item -LiteralPath $sumF -Destination $copied -Force }
    $lines = if ($copied) { @(Get-Content -LiteralPath $copied -Encoding UTF8) } else { @() }
    $sw7 = @($lines | Where-Object { $_ -match '^(PASS|FAIL|OPEN) SW7 ' } | Select-Object -First 1) -join ''
    $bad = @($lines | Where-Object { $_ -match '^FAIL SW\d' })
    $res = if (-not $stop -and $sw7 -match '^(PASS|OPEN) ' -and $bad.Count -eq 0) { 'PASS' } else { 'FAIL' }
    $txt = "$procs processes ($iso isolation runs)$(if ($stop) { "; stopped: $stop" }); $sw1; $(if ($sw7) { $sw7 } else { 'no SW7 line' })" +
        $(if ($bad.Count) { '; ' + ($bad -join '; ') } else { '' })
    Add-Result $id $res ((Get-Date) - $t0).TotalMinutes $txt $copied
}
# AllCards.render (Phase 5.2 AX5; the CardRender.female / .male rows before 5.2): CardImportTest -render over every card with a
# graphics device (document builds since the card path left the tests; the views and the creators' RT hashes stay in memory,
# nothing is written), the skip list of Tools\targets.json; a native crash resumes after the crashed card
Row 'AllCards.render'       full 'cards-full' -Graphics -ResultIds 'AllCards.render.*' -Run {
    Invoke-CardImport 'AllCards.render.female' $Targets.cards.female $true
    Invoke-CardImport 'AllCards.render.male' $Targets.cards.male $true
}

# ------------------------------------------------------------------ self-test (Phase 7.4a: no Unity, no row; writes only a temp folder it removes)
if ($SelfTest) {
    $st = @{ Pass = 0; Fail = 0 }
    function Say-SelfTest([bool]$ok, [string]$what) {
        if ($ok) { $st.Pass++ } else { $st.Fail++ }
        Write-Host ("{0} {1}" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $what)
    }
    $stDir = Join-Path ([IO.Path]::GetTempPath()) ('hs2n_runner_selftest_' + [guid]::NewGuid().ToString('N').Substring(0, 8))
    New-Item -ItemType Directory -Force $stDir | Out-Null
    try {
        # time budgets: the exported tree has no Tools\test_budgets.json (development-only); then the summary says so and nothing else happens
        $res = @([pscustomobject]@{ Test = 'A'; Result = 'PASS'; Minutes = 3.2 }, [pscustomobject]@{ Test = 'B'; Result = 'FAIL'; Minutes = 1.1 },
                 [pscustomobject]@{ Test = 'C'; Result = 'PASS'; Minutes = 9.0 }, [pscustomobject]@{ Test = 'D'; Result = 'WARN'; Minutes = 0 })
        $ob = Get-OverBudget (Join-Path $stDir 'test_budgets.json') $res $true
        Say-SelfTest ($ob.Head -like 'Budgets: no budget table*' -and @($ob.Lines).Count -eq 0) "budgets: no table -> '$($ob.Head)' and no line"
        $bf = Join-Path $stDir 'budgets.json'
        [IO.File]::WriteAllText($bf, '{"runs": "x .. y", "factor": 1.5, "minMinutes": 1.0, "quick": {"A": 2.0, "B": 0.2, "D": 0.1}, "other": {"A": 10.0}}')
        $ob = Get-OverBudget $bf $res $true
        Say-SelfTest (@($ob.Lines).Count -eq 1 -and $ob.Lines[0] -like 'over budget: A, 192 s, budget 180 s*' -and $ob.Head -like '*1 of 2 rows with a budget*') "budgets: A 3.2 min over 2.0 x 1.5, B 1.1 min within 0.2 + 1.0, C without a budget, D not started -> $(@($ob.Lines) -join ' / ')"
        $ob = Get-OverBudget $bf $res $false
        Say-SelfTest (@($ob.Lines).Count -eq 0 -and $ob.Head -like '*class other*') "budgets: a run without -Quick reads the class 'other' (A 3.2 within 10 x 1.5)"
        [IO.File]::WriteAllText($bf, '{"quick": ')
        $ob = Get-OverBudget $bf $res $true
        Say-SelfTest ($ob.Head -like '*does not parse*' -and @($ob.Lines).Count -eq 0) "budgets: a broken table is named and checks nothing"
        # the -Quick part check: a listed group without a '== <id>' header is named (the first line with a BOM, as some reports start)
        $rf = Join-Path $stDir 'report.txt'
        [IO.File]::WriteAllText($rf, "== OD1 the first group`n   (1.0 s)`n== OD2 the second`n== OD2 its other variant`n", [Text.UTF8Encoding]::new($true))
        $qc = Test-QuickPart 'OD1,OD2+OX9' $rf
        Say-SelfTest ($qc.Listed -eq 3 -and @($qc.Absent).Count -eq 1 -and $qc.Absent[0] -eq 'OX9') "quick part: 'OD1,OD2+OX9' against the headers OD1, OD2 -> listed $($qc.Listed), absent $(@($qc.Absent) -join ',')"
        $keep = $Quick
        $script:Quick = [switch]$true
        $qa = Quick-Only 'SelfTestRow' 'G1,G2'    # (one array, as a Row argument receives it)
        $script:Quick = [switch]$false
        $qb = @(Quick-Only 'SelfTestRow' 'G1,G2' | ForEach-Object { $_ })
        $script:Quick = $keep
        $QuickSplitGroups.Remove('SelfTestRow')
        Say-SelfTest ($qa.Count -eq 2 -and $qa[0] -eq '-only' -and $qa[1] -eq 'G1,G2' -and $qb.Count -eq 0) "quick part: -only <list> with -Quick, nothing without it"
        $split = @($QuickSplitGroups.Keys | Sort-Object)
        Say-SelfTest (($split -join ',') -eq 'ChainTest,ClothTest,DrapeTest,TearLookTest,UndressTest') "quick part: the split rows are $($split -join ', ')"
        # the environment stop: three Unity jobs in a row with the same environment exit stop the suite; another code in between resets the count
        $seqs = @(
            @{ Codes = @(198, 198, 198); Stop = 3; What = '198 198 198' },
            @{ Codes = @(198, 125, 198, 198); Stop = 0; What = '198 125 198 198' },
            @{ Codes = @(198, 198, 0, 198, 198); Stop = 0; What = '198 198 0 198 198' },
            @{ Codes = @(1, 125, 125, 125, 1); Stop = 4; What = '1 125 125 125 1' },
            @{ Codes = @(1, 1, 1, 124, 124, 124); Stop = 0; What = 'test exits 1 and timeouts 124 never stop' })
        foreach ($q in $seqs) {
            $script:EnvStop = $null; $EnvRun.Code = 0; $EnvRun.InRow = 0; $EnvRun.Ids.Clear()
            $at = 0
            for ($k = 0; $k -lt $q.Codes.Count; $k++) { Register-JobExit $q.Codes[$k] "job$($k + 1)" *> $null; if ($script:EnvStop -and -not $at) { $at = $k + 1 } }
            Say-SelfTest ($at -eq $q.Stop) "environment stop: $($q.What) -> $(if ($at) { "stop at job $at" } else { 'no stop' })"
        }
        $keepAfter = $EnvStopAfter; $script:EnvStopAfter = 0
        $script:EnvStop = $null; $EnvRun.Code = 0; $EnvRun.InRow = 0; $EnvRun.Ids.Clear()
        1..5 | ForEach-Object { Register-JobExit 198 "job$_" *> $null }
        Say-SelfTest (-not $script:EnvStop) "environment stop: -EnvStopAfter 0 never stops (five 198 in a row)"
        $script:EnvStopAfter = $keepAfter; $script:EnvStop = $null; $EnvRun.Code = 0; $EnvRun.InRow = 0; $EnvRun.Ids.Clear()
        $script:EnvStop = 'x'; $w1 = Want 'AnyRow'; $script:EnvStop = $null; $w2 = Want 'AnyRow'
        Say-SelfTest (-not $w1 -and $w2) "environment stop: no row is wanted after the stop (Want $w1), again once it is cleared (Want $w2)"
        # the result line: NOT RUN counted apart, and a run with one is incomplete
        $rl = Get-ResultLine @([pscustomobject]@{ Result = 'PASS' }, [pscustomobject]@{ Result = 'NOT RUN' }, [pscustomobject]@{ Result = 'NOT RUN' }, [pscustomobject]@{ Result = 'WARN' })
        $rl2 = Get-ResultLine @([pscustomobject]@{ Result = 'PASS' }, [pscustomobject]@{ Result = 'FAIL' })
        Say-SelfTest ($rl -like 'Result: 1 PASS, 0 FAIL, 1 WARN, 2 NOT RUN - INCOMPLETE:*' -and $rl2 -eq 'Result: 1 PASS, 1 FAIL, 0 WARN') "result line: '$rl' / '$rl2'"
        # the licence line of a run's consoles: failures, warnings and the job count
        $cd = Join-Path $stDir 'consoles'; New-Item -ItemType Directory -Force $cd | Out-Null
        [IO.File]::WriteAllLines((Join-Path $cd 'A.console.txt'), [string[]]@('[unity_batch] 01:02:03 start: -batchmode', "[unity_batch] licence failure: Unity exited 198; [Licensing::Module] Error: 'com.unity.editor.headless' was not found. Remedy: start Unity Hub once so that it refreshes the licence, then run again"))
        [IO.File]::WriteAllLines((Join-Path $cd 'B.console.txt'), [string[]]@('[unity_batch] 01:02:09 start: -batchmode', '[unity_batch] licence warning: [Licensing::Module] Error: Access token is unavailable; failed to update (the job ran; start Unity Hub once before an unattended run so that it refreshes the licence)'))
        [IO.File]::WriteAllLines((Join-Path $cd 'C.console.txt'), [string[]]@('[unity_batch] 01:03:00 start: -batchmode', '[unity_batch] 01:04:00 exit 0 (1.0 min)'))
        $ll = Get-LicenceLine $cd
        Say-SelfTest ($ll -like 'Licence: 1 failure(s) (exit 198) and 1 warning(s) in 3 Unity job(s):*was not found*Access token is unavailable; failed to update*then run again') "licence line: $ll"
        Get-ChildItem -LiteralPath $cd -File | Remove-Item -Force
        [IO.File]::WriteAllLines((Join-Path $cd 'C.console.txt'), [string[]]@('[unity_batch] 01:03:00 start: -batchmode'))
        $ll = Get-LicenceLine $cd
        Say-SelfTest ($ll -eq 'Licence: no licence line in the 1 Unity job(s) of this run') "licence line without licence lines: $ll"
        Get-ChildItem -LiteralPath $cd -File | Remove-Item -Force; [IO.Directory]::Delete($cd)
        # the last backup's note: the newest archive named in the progress file, its age and the commits since its HEAD
        $pf = Join-Path $stDir 'progress_log.md'
        $headNow = if (Get-Command git -ErrorAction SilentlyContinue) { @(& git -C $Project rev-parse --short=8 HEAD 2>$null) -join '' } else { '' }
        $old = (Get-Date).AddDays(-2).ToString('yyyyMMdd-HHmmss'); $older = (Get-Date).AddDays(-9).ToString('yyyyMMdd-HHmmss')
        [IO.File]::WriteAllText($pf, "a backup `HS2Next_$older.tar.zst` (HEAD 0000000), then `HS2Next_$old.tar.zst` (712 MB, HEAD $headNow) and text")
        $bn = Get-BackupNote $pf $Project
        Say-SelfTest ($bn -like "last backup: HS2Next_$old.tar.zst, 2.0 days and * commits ago*" -and ($headNow -eq '' -or $bn -like "*0 commits ago (since its HEAD $headNow)")) "backup note: $bn"
        [IO.File]::WriteAllText($pf, 'no archive named here')
        $bn = Get-BackupNote $pf $Project
        Say-SelfTest ($bn -eq 'last backup: none found in progress_log.md') "backup note without an archive: $bn"
        $bn = Get-BackupNote (Join-Path $stDir 'absent.md') $Project
        Say-SelfTest ($bn -eq 'last backup: none found (no absent.md)') "backup note without the file: $bn"
        # the run id: the minute form while that minute is free, then the second form; an earlier run's folder is never taken; -List takes none
        $td = Join-Path $stDir 'tests'; New-Item -ItemType Directory -Force $td | Out-Null
        $now = [datetime]::new(2026, 1, 2, 3, 4, 5)
        $r1 = New-RunStamp $td $true $now; $r2 = New-RunStamp $td $true $now; $r3 = New-RunStamp $td $true $now
        Say-SelfTest ($r1 -eq '20260102-0304' -and $r2 -eq '20260102-030405' -and $r3 -eq '20260102-030406' -and (Test-Path (Join-Path $td "$r2\runner.txt"))) "run id: three runs in one second -> $r1, $r2, $r3 (each with its runner.txt)"
        New-Item -ItemType Directory -Force (Join-Path $td '20260102-0305') | Out-Null; [IO.File]::WriteAllText((Join-Path $td '20260102-0305\summary.md'), 'an earlier run')
        $r4 = New-RunStamp $td $true $now.AddMinutes(1)
        Say-SelfTest ($r4 -eq '20260102-030505') "run id: an earlier run's folder of that minute (no runner.txt) is kept -> $r4"
        $r5 = New-RunStamp $td $false $now.AddMinutes(2)
        Say-SelfTest ($r5 -eq '20260102-0306' -and -not (Test-Path (Join-Path $td $r5))) "run id: -List and -SelfTest take no folder -> $r5"
        Say-SelfTest ((@($r1, $r2, $r4) | Where-Object { $_ -match '^\d{8}-\d{4}(\d{2})?$' }).Count -eq 3) "run id: both forms match the readers' pattern ^\d{8}-\d{4}(\d{2})?$"
        Get-ChildItem -LiteralPath $td -Recurse -File -Force | Remove-Item -Force
        Get-ChildItem -LiteralPath $td -Directory -Force | ForEach-Object { [IO.Directory]::Delete($_.FullName) }
        [IO.Directory]::Delete($td)
        # the texture check's copies (TextureCheckTest.parity is not started without them)
        $tg = Join-Path $stDir 'texguard'; New-Item -ItemType Directory -Force (Join-Path $tg 'bundles') | Out-Null
        $g1 = Get-TexguardGap $tg
        [IO.File]::WriteAllLines((Join-Path $tg 'repaired.tsv'), [string[]]@("# cache key`trepaired file", "a!x.unity3d`tbundles/a_2.unity3d`tL`tt=1`t1:2", "b!y.unity3d`tbundles/b_2.unity3d`tL`tt=1`t1:2"))
        [IO.File]::WriteAllText((Join-Path $tg 'bundles\a_2.unity3d'), 'x')
        $g2 = Get-TexguardGap $tg
        [IO.File]::WriteAllText((Join-Path $tg 'bundles\b_2.unity3d'), 'x')
        $g3 = Get-TexguardGap $tg
        Say-SelfTest ($g1 -eq 'no repaired.tsv' -and $g2 -eq '1 of 2 indexed copies absent' -and $null -eq $g3) "texguard: '$g1' / '$g2' / complete -> $(if ($null -eq $g3) { 'started' } else { $g3 })"
        Get-ChildItem -LiteralPath $tg -Recurse -File | Remove-Item -Force; [IO.Directory]::Delete((Join-Path $tg 'bundles')); [IO.Directory]::Delete($tg)
        # the port reader: a listener of this process is read; after it closes, the connection it served (TIME_WAIT on that port) is not a listener
        $port = 18101   # package Q's port of Phase 7.4a; a free one when it is taken
        if (@(Get-TcpListenerPids $port).Count) { $port = 18191 }
        $srv = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $port)
        $srv.Start()
        try {
            $seen = @(Get-TcpListenerPids $port)
            $cli = [Net.Sockets.TcpClient]::new(); $cli.Connect([Net.IPAddress]::Loopback, $port)
            $acc = $srv.AcceptTcpClient(); $acc.Close()   # the server side closes first: its end of the connection stays in TIME_WAIT
            Start-Sleep -Milliseconds 200; $cli.Close()
        } finally { $srv.Stop() }
        Start-Sleep -Milliseconds 300
        $tw = @(Get-NetTCPConnection -LocalPort $port -ErrorAction SilentlyContinue | Where-Object { $_.State -ne 'Listen' })
        $after = @(Get-TcpListenerPids $port)
        Say-SelfTest ($seen -contains $PID) "port reader: the listener on $port is read with this process's pid ($($seen -join ', '))"
        Say-SelfTest ($after.Count -eq 0 -and (Wait-PortFree $port 0)) "port reader: after the listener stopped, nothing listens on $port and Wait-PortFree says free (connections left on the port: $($tw.Count), states $(@($tw | ForEach-Object { $_.State } | Sort-Object -Unique) -join ', '))"
    } finally {
        Get-ChildItem -LiteralPath $stDir -File -Force -ErrorAction SilentlyContinue | ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue }
        try { [IO.Directory]::Delete($stDir) } catch { Write-Host "[run_tests] could not remove $stDir" }
    }
    Write-Host ("SUMMARY: {0} PASS, {1} FAIL" -f $st.Pass, $st.Fail)
    exit $(if ($st.Fail -gt 0) { 1 } else { 0 })
}

# ------------------------------------------------------------------ selection
# Group selection: headless always; graphics and player unless -Quick; full with -Full (its graphics rows not with -Quick).
function In-Mode($row) {
    $named = [bool]($Only | Where-Object { $_ -eq $row.Id })
    if ($row.OptIn -and -not $named) { return $false }
    # whole suite only: a -Full without -Area / -Changed narrowing (or a path that selects every row), or -Only naming it
    if ($row.WholeSuite -and -not $named -and -not $WholeSuite) { return $false }
    switch ($row.Group) {
        'headless' { return $true }
        'graphics' { return (-not $Quick) }
        'player' { return (-not $Quick) }
        'full' { return ($Full.IsPresent -and -not ($Quick -and $row.Graphics)) }
        # mono: with -Quick, or in any mode when -Only names Mono rows; never with -NoMono
        'mono' { return (-not $NoMono) -and ($Quick -or [bool]($Only | Where-Object { $_ -like 'Mono*' -and $row.Id -like $_ })) }
    }
    return $false
}

# Glob -> regex: '**/' any folders (or none), '**' anything, '*' and '?' within one folder; case-insensitive.
function Convert-Glob([string]$g) {
    $sb = [System.Text.StringBuilder]::new('^')
    $i = 0
    while ($i -lt $g.Length) {
        $c = $g[$i]
        if ($c -eq '*' -and $i + 1 -lt $g.Length -and $g[$i + 1] -eq '*') {
            if ($i + 2 -lt $g.Length -and $g[$i + 2] -eq '/') { [void]$sb.Append('(?:.*/)?'); $i += 3 } else { [void]$sb.Append('.*'); $i += 2 }
            continue
        }
        if ($c -eq '*') { [void]$sb.Append('[^/]*') }
        elseif ($c -eq '?') { [void]$sb.Append('[^/]') }
        else { [void]$sb.Append([regex]::Escape([string]$c)) }
        $i++
    }
    [void]$sb.Append('$')
    return [regex]::new($sb.ToString(), 'IgnoreCase')
}

# Changed paths (relative to the project, '/' separated) of a git revision or range.
function Get-ChangedPaths([string]$spec) {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw '-Changed needs git' }
    $isRange = $spec -match '\.\.|\^!|\^@|\^-'
    $paths = @(& git -C $Project diff --name-only --no-renames --relative $spec 2>$null)
    if ($LASTEXITCODE -ne 0) { throw "-Changed ${spec}: git diff failed (not a revision or range?)" }
    if (-not $isRange) {
        # a single revision: the working tree against it, untracked files included
        $paths += @(& git -C $Project ls-files --others --exclude-standard 2>$null)
    }
    return @($paths | ForEach-Object { "$_".Trim() } | Where-Object { $_ } | Sort-Object -Unique)
}

# Maps paths to areas / row patterns through Tools\test_areas.json. Returns @{ Areas; Rows; All; Files (per path); Unmapped; Shared }.
function Resolve-Changed([string[]]$paths) {
    $file = Join-Path $PSScriptRoot 'test_areas.json'
    $cfg = Get-Content -Raw -LiteralPath $file -Encoding UTF8 | ConvertFrom-Json
    $entries = @()
    foreach ($e in $cfg.paths) {
        foreach ($a in @($e.areas)) { if ($a -and -not $AreaTags.Contains($a)) { throw "test_areas.json: unknown area '$a' in '$($e.glob)'" } }
        $entries += [pscustomobject]@{ Glob = $e.glob; Re = (Convert-Glob $e.glob); Areas = @($e.areas | Where-Object { $_ }); Rows = @($e.rows | Where-Object { $_ })
            Shared = [bool]$e.shared; All = [bool]$e.all; Ignore = [bool]$e.ignore; Unignore = [bool]$e.unignore }
    }
    $sharedAdds = @($cfg.sharedAdds)
    foreach ($a in $sharedAdds) { if (-not $AreaTags.Contains($a)) { throw "test_areas.json: unknown sharedAdds area '$a'" } }
    $o = @{ Areas = [System.Collections.Generic.SortedSet[string]]::new(); Rows = [System.Collections.Generic.List[string]]::new(); All = $false
        Files = [System.Collections.Generic.List[object]]::new(); Unmapped = [System.Collections.Generic.List[string]]::new()
        Shared = [System.Collections.Generic.List[string]]::new(); Ignored = 0; Folders = 0 }
    foreach ($p0 in $paths) {
        $p = $p0.Replace('\', '/')
        if ($p.EndsWith('.meta')) {
            $p = $p.Substring(0, $p.Length - 5)
            # a folder's .meta (the folder exists, or it is gone and the name has no extension): known, no area, not listed
            $abs = Join-Path $Project $p
            if ((Test-Path -LiteralPath $abs -PathType Container) -or (-not (Test-Path -LiteralPath $abs) -and -not [IO.Path]::HasExtension($p))) { $o.Folders++; continue }
        }
        $hits = @($entries | Where-Object { $_.Re.IsMatch($p) })
        if ($hits.Count -eq 0) { $o.Unmapped.Add($p0); $o.Files.Add([pscustomobject]@{ Path = $p0; Areas = @(); Rows = @(); Shared = $false; All = $false; Unmapped = $true }); continue }
        # an entry with "unignore" wins over the ignore rules (Phase 7.4a: Reference/COMMANDS.md and Reference/PLUGINS*.md are read by rows, but
        # '**/*.md' made every change of them select nothing); the ignore entries then add nothing
        if (($hits | Where-Object { $_.Ignore }) -and -not ($hits | Where-Object { $_.Unignore })) { $o.Ignored++; continue }
        $hits = @($hits | Where-Object { -not $_.Ignore })
        $fa = [System.Collections.Generic.SortedSet[string]]::new(); $fr = @(); $sh = $false; $all = $false
        foreach ($h in $hits) {
            foreach ($a in $h.Areas) { [void]$fa.Add($a) }
            $fr += $h.Rows
            if ($h.Shared) { $sh = $true }
            if ($h.All) { $all = $true }
        }
        if ($sh) { foreach ($a in $sharedAdds) { [void]$fa.Add($a) }; $o.Shared.Add($p0) }
        if ($all) { $o.All = $true }
        foreach ($a in $fa) { [void]$o.Areas.Add($a) }
        foreach ($r in $fr) { if (-not $o.Rows.Contains($r)) { $o.Rows.Add($r) } }
        $o.Files.Add([pscustomobject]@{ Path = $p0; Areas = @($fa); Rows = @($fr | Select-Object -Unique); Shared = $sh; All = $all; Unmapped = $false })
    }
    return $o
}

$SelAreas = [System.Collections.Generic.SortedSet[string]]::new()
$SelRows = [System.Collections.Generic.List[string]]::new()
$SelAll = $false
$SelActive = [bool]$Area -or [bool]$Changed
$ChangedInfo = $null
# set below once -Changed is resolved: a -Full that is not narrowed by -Area / -Changed (or whose changes select every row)
$WholeSuite = $false
foreach ($a in @($Area)) {
    if (-not $a) { continue }
    if (-not $AreaTags.Contains($a)) { throw "-Area: unknown area '$a' (known: $($AreaTags.Keys -join ', '))" }
    [void]$SelAreas.Add($a)
}
if ($Changed) {
    $cp = Get-ChangedPaths $Changed
    $ChangedInfo = Resolve-Changed $cp
    $ChangedInfo.PathCount = $cp.Count
    foreach ($a in $ChangedInfo.Areas) { [void]$SelAreas.Add($a) }
    foreach ($r in $ChangedInfo.Rows) { $SelRows.Add($r) }
    if ($ChangedInfo.All) { $SelAll = $true }
}
$WholeSuite = $Full.IsPresent -and (-not $SelActive -or $SelAll)

# Why a row is in the area selection ('' = not selected).
function Selection-Reason($row) {
    if (-not $SelActive -or $SelAll) { return 'all' }
    $hit = @($row.Tags | Where-Object { $SelAreas.Contains($_) })
    if ($hit.Count) { return ($hit -join ',') }
    foreach ($p in $SelRows) { if ($row.Id -like $p) { return "row $p" } }
    return ''
}

$Selected = @($Rows | Where-Object { (In-Mode $_) -and (Selection-Reason $_) -and (Want $_.Id) })
$OutsideMode = @($Rows | Where-Object { -not (In-Mode $_) -and $SelActive -and (Selection-Reason $_) -and (Want $_.Id) })
# Development inputs (Phase 5.4, PQ13): a selected row whose declared input is absent is not started; it reports WARN
# "development input absent: <path>" at its place in the table, and the summary counts these rows on a line of their own.
$DevAbsent = [ordered]@{}
foreach ($row in $Selected) { $miss = @(Get-AbsentDevInputs $row); if ($miss.Count) { $DevAbsent[$row.Id] = $miss } }
function Add-DevAbsent($row) { Add-Result $row.Id 'WARN' 0 ('development input absent: ' + ($DevAbsent[$row.Id] -join ', ')) $null }

$selText = @()
if ($Area) { $selText += "-Area $($Area -join ',')" }
if ($Changed) {
    $selText += "-Changed $Changed ($($ChangedInfo.PathCount) paths, $($ChangedInfo.Ignored) documentation" +
        $(if ($ChangedInfo.Folders) { ", $($ChangedInfo.Folders) folder metas" } else { '' }) +
        $(if ($ChangedInfo.Unmapped.Count) { ", $($ChangedInfo.Unmapped.Count) unmapped" } else { '' }) + ')'
}

# Last known minutes per row from the newest summaries that list it (rows with several results: their sum). Run ids are yyyyMMdd-HHmm, or
# yyyyMMdd-HHmmss when a run of that minute exists (Phase 7.4a). Phase 7.4a: the runs of this run's class answer first (-Quick runs for a -Quick:
# its rows may run a part of their groups; the other runs otherwise), then the others.
function Get-LastDurations {
    $d = @{}
    if (-not (Test-Path $TestsOut)) { return $d }
    $sums = @(Get-ChildItem -LiteralPath $TestsOut -Directory | Where-Object { $_.Name -match '^\d{8}-\d{4}(\d{2})?$' } | Sort-Object Name -Descending)
    $parsed = @()
    foreach ($s in $sums) {
        $f = Join-Path $s.FullName 'summary.md'
        if (-not (Test-Path $f)) { continue }
        $tab = @{}; $isQuick = $false
        foreach ($l in Get-Content -LiteralPath $f -Encoding UTF8) {
            if ($l -match '^Mode: (.*)$') { $isQuick = $Matches[1] -match '(^|\s)-Quick(\s|;|$)' }
            elseif ($l -match '^\| (.+?) \| (PASS|FAIL|WARN) \| ([\d.]+) \|') { $tab[$Matches[1]] = @([double]$Matches[3], $Matches[2]) }
        }
        $parsed += [pscustomobject]@{ Name = $s.Name; Quick = $isQuick; Tab = $tab }
    }
    foreach ($sameClass in @($true, $false)) {
        foreach ($s in $parsed) {
            if (($s.Quick -eq [bool]$Quick) -ne $sameClass) { continue }
            $tab = $s.Tab
            foreach ($row in $Rows) {
                if ($d.ContainsKey($row.Id)) { continue }
                $m = @($tab.Keys | Where-Object { $_ -like $row.ResultIds })
                if ($m.Count -eq 0) { continue }
                $min = ($m | ForEach-Object { $tab[$_][0] } | Measure-Object -Sum).Sum
                $res = if ($m | Where-Object { $tab[$_][1] -eq 'FAIL' }) { 'FAIL' } elseif ($m | Where-Object { $tab[$_][1] -eq 'WARN' }) { 'WARN' } else { 'PASS' }
                $d[$row.Id] = [pscustomobject]@{ Minutes = $min; Stamp = $s.Name; Result = $res }
            }
        }
    }
    return $d
}

function Write-Selection {
    $mode = if ($Quick -and $Full) { '-Quick -Full' } elseif ($Quick) { '-Quick' } elseif ($Full) { '-Full' } else { 'default' }
    Write-Host ("[run_tests] mode {0}{1}{2}" -f $mode, $(if ($selText) { '; ' + ($selText -join '; ') } else { '' }), $(if ($Only) { "; -Only $($Only -join ',')" } else { '' }))
    if ($ChangedInfo) {
        $files = $ChangedInfo.Files
        $show = if ($files.Count -le 30) { $files } else { @($files | Where-Object { $_.Unmapped -or $_.Shared -or $_.All }) }
        foreach ($f in $show) {
            $what = if ($f.Unmapped) { 'UNMAPPED (add a glob to Tools\test_areas.json)' } else {
                @($(if ($f.All) { 'all rows' }) ) + @($f.Areas) + @($f.Rows | ForEach-Object { "row $_" }) -join ', ' }
            if (-not $what) { $what = '(known, no area)' }
            Write-Host ("  {0} -> {1}{2}" -f $f.Path, $what, $(if ($f.Shared) { '  [shared part]' } else { '' }))
        }
        if ($files.Count -gt 30) { Write-Host "  ($($files.Count - $show.Count) more paths not shown: no shared part, all mapped)" }
        Write-Host ("  areas: {0}{1}{2}" -f $(if ($SelAreas.Count) { ($SelAreas -join ', ') } else { 'none' }),
            $(if ($SelRows.Count) { "; rows: $($SelRows -join ', ')" } else { '' }),
            $(if ($ChangedInfo.Shared.Count) { "; shared-part rule fired (paths: $($ChangedInfo.Shared.Count)): + chara-render, cards-full" } else { '' }))
        if ($SelAll) { Write-Host '  a path selects every row (Packages / ProjectSettings)' }
    }
}

if ($List) {
    Write-Selection
    $dur = Get-LastDurations
    Write-Host ''
    Write-Host ("{0,-26} {1,-9} {2,-50} {3,7}  {4}" -f 'test', 'group', 'areas', 'last', 'last run')
    $total = 0.0; $unknown = @(); $monoJob = @{ scene = 0.0; rest = 0.0 }
    foreach ($row in $Selected) {
        $d = $dur[$row.Id]
        # the mono rows run in two background jobs beside the Unity rows: their minutes are not part of the total
        if ($d -and $row.Group -eq 'mono') { $monoJob[$(if ($row.MonoSuite -eq 'scene') { 'scene' } else { 'rest' })] += $d.Minutes }
        elseif ($d) { $total += $d.Minutes }
        else { $unknown += $row.Id }
        $why = Selection-Reason $row
        $tags = ($row.Tags -join ',') + $(if ($why -like 'row *') { " ($why)" } else { '' })
        # a row whose arguments pick groups (a -Quick part, or a fixed '-only' of the row): how many
        $ma = @($row.MethodArgs)
        $oi = [array]::IndexOf([string[]]$ma, '-only')
        if ($oi -ge 0 -and $oi + 1 -lt $ma.Count) { $tags += " [-only: $(@(Split-List ($ma[$oi + 1] -replace '\+', ',')).Count) groups]" }
        Write-Host ("{0,-26} {1,-9} {2,-50} {3,7}  {4}" -f $row.Id, $row.Group, $tags, $(if ($d) { '{0:N1}' -f $d.Minutes } else { '-' }),
            $(if ($d) { "$($d.Stamp) $($d.Result)" } else { '' }))
        if ($DevAbsent.Contains($row.Id)) { Write-Host ("{0,-26} WARN, not started here: development input absent: {1}" -f '', ($DevAbsent[$row.Id] -join ', ')) -ForegroundColor Yellow }
    }
    if ($DevAbsent.Count) { Write-Host ("[run_tests] development inputs absent: {0} of these rows would report WARN and not start" -f $DevAbsent.Count) -ForegroundColor Yellow }
    if (-not $TargetsFile -or (Split-Path -Leaf $TargetsFile) -ne 'targets.json') { Write-Host ("[run_tests] test targets: {0}" -f $(if ($TargetsFile) { 'Tools\targets.example.json (no Tools\targets.json)' } else { 'none (no Tools\targets.json, no Tools\targets.example.json)' })) -ForegroundColor Yellow }
    $monoRows = @($Selected | Where-Object { $_.Group -eq 'mono' })
    Write-Host ("[run_tests] {0} rows; last known total {1:N1} min{2}{3}" -f $Selected.Count, $total,
        $(if ($monoRows.Count) { " of Unity / player rows; the $($monoRows.Count) mono rows run in the background (last known: scene job {0:N1} min, other job {1:N1} min)" -f $monoJob.scene, $monoJob.rest } else { '' }),
        $(if ($unknown.Count) { " (no duration yet: $($unknown -join ', '))" } else { '' }))
    $bm = @($Selected | Where-Object { Is-BatchMember $_ })
    if ($bm.Count -ge 2) { Write-Host ("[run_tests] HeadlessBatch: {0} of these rows run in one Unity process (their last minutes above come from batched or single runs)" -f $bm.Count) }
    if ($OutsideMode.Count) {
        Write-Host ("[run_tests] also selected by area but outside this mode: {0}" -f (($OutsideMode | ForEach-Object {
            "$($_.Id) [$($_.Group)$(if ($_.Group -eq 'full' -and $_.Graphics) { ', not with -Quick' })]" }) -join ', '))
    }
    exit 0
}

if ($SelActive) { Write-Selection }
if ($Selected.Count -eq 0) {
    Write-Host '[run_tests] no row selected; nothing to run' -ForegroundColor Yellow
    # the run's folder holds only its runner.txt: give the id back
    Remove-Item -LiteralPath (Join-Path $OutDir 'runner.txt') -Force -ErrorAction SilentlyContinue
    try { [IO.Directory]::Delete($OutDir) } catch { }
    exit 0
}
if ($OutsideMode.Count) { Write-Host ("[run_tests] selected by area but outside this mode (not run): {0}" -f (($OutsideMode | ForEach-Object { $_.Id }) -join ', ')) -ForegroundColor Yellow }

# ------------------------------------------------------------------ run
New-Item -ItemType Directory -Force $OutDir | Out-Null
if (-not $Quick) { New-Item -ItemType Directory -Force $PlayerOut | Out-Null }
$suiteStart = Get-Date
# the tree of the run (Phase 7.4a): HEAD and the number of changed paths at the start, the summary's "Git:" line (Tools\suite_ledger.py
# reads it to tell a re-run on the same tree from one after a fix)
$GitLine = $null
if (Get-Command git -ErrorAction SilentlyContinue) {
    $gh = @(& git -C $Project rev-parse --short=8 HEAD 2>$null) -join ''
    if ($LASTEXITCODE -eq 0 -and $gh) { $GitLine = "HEAD $gh, $(@(& git -C $Project status --porcelain 2>$null).Count) changed paths at the start" }
}
# the display driver's resets so far (System log, nvlddmkm event 153): the summary's graphics line counts the new ones
$DriverResetsBefore = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'nvlddmkm'; Id = 153 } -ErrorAction SilentlyContinue).Count

# Offline compile check, once (unity_batch would otherwise run it before every row): a warning and a note, never a stop.
# (Not for the mono rows, LeakCheck and ApiDocs alone: they start no Unity.)
if (-not $NoOfflineCompile -and @($Selected | Where-Object { $_.Group -ne 'mono' -and $_.Id -notin @('LeakCheck', 'ApiDocs') }).Count -gt 0) {
    $oc = Join-Path $PSScriptRoot 'offline_compile.py'
    if ((Test-Path $oc) -and (Get-Command python -ErrorAction SilentlyContinue)) {
        Write-Host ("[run_tests] {0} offline compile check (Tools\offline_compile.py)" -f (Get-Date -Format 'HH:mm:ss'))
        $ocT = Invoke-Tool 'offline_compile' 'python' @('-I', $oc, '-q') 15
        $ocOut = @($ocT.Lines)
        $ocCode = $ocT.Code
        $ocOut | Out-File (Join-Path $OutDir 'offline_compile.console.txt') -Encoding utf8
        $ocLast = @($ocOut | Select-Object -Last 1) -join ''
        if ($ocCode -eq 0) { Write-Host "[run_tests]          $ocLast" }
        else {
            Write-Host "[run_tests] WARNING: offline compile exit $ocCode ($ocLast); see offline_compile.console.txt" -ForegroundColor Yellow
            $Notes.Add("offline compile check: exit $ocCode, $ocLast (offline_compile.console.txt)")
        }
    }
}

# The plain-Mono suites: two background jobs (Mono.scene alone; the others one after the other), started before the
# Unity rows and collected after them. Each job runs Tools\mono_tests.ps1 -Suite <suite> and returns per suite the exit
# code, the minutes and the console file. The jobs never see the fuzz switch (it is set only around SceneModelTest).
$MonoSel = @($Selected | Where-Object { $_.Group -eq 'mono' -and -not $DevAbsent.Contains($_.Id) })
$MonoJobs = @()
$MonoScene = [bool]($MonoSel | Where-Object { $_.MonoSuite -eq 'scene' })
if ($MonoSel.Count) {
    $jobBody = {
        param([string]$tools, [string]$outDir, [string[]]$suites)
        if ($env:HS2N_APPEARANCE_FUZZ -in 'smoke', 'off') { Remove-Item Env:HS2N_APPEARANCE_FUZZ }
        foreach ($s in $suites) {
            $t0 = Get-Date
            $console = Join-Path $outDir "Mono.$s.console.txt"
            $code = -1
            try {
                & (Join-Path $tools 'mono_tests.ps1') -Suite $s *>&1 | ForEach-Object { "$_" } | Out-File -FilePath $console -Encoding utf8
                $code = $LASTEXITCODE
            } catch { Add-Content -LiteralPath $console -Value ("mono_tests.ps1 threw: " + $_) -Encoding utf8 }
            # the Python self-tests of the suite's area (Phase 5.3): TK5 with the bridge suite, UP9 with the content suite
            $self = @()
            $py = @()
            if ($s -eq 'bridge') { $py = @(, @('TK5', 'hs2n_bridge.py', '--self-test')) }
            elseif ($s -eq 'content') { $py = @(@('UP9', 'player_launch_audit.py'), @('UP9 self-test', 'player_launch_audit.py', '--self-test')) }
            foreach ($c in $py) {
                $out = @(& python -I (Join-Path $tools $c[1]) @($c | Select-Object -Skip 2) 2>&1 | ForEach-Object { "$_" })
                $pc = $LASTEXITCODE
                Add-Content -LiteralPath $console -Value (@("", "== $($c[0]): python -I Tools\$($c[1]) $(@($c | Select-Object -Skip 2) -join ' ') (exit $pc)") + $out) -Encoding utf8
                $sl = @($out | Where-Object { $_ -like 'SUMMARY: *' } | Select-Object -Last 1) -join ''
                $self += [pscustomobject]@{ Name = $c[0]; Code = $pc; Summary = $(if ($sl) { $sl } else { 'no SUMMARY line' }) }
            }
            [pscustomobject]@{ Suite = $s; Code = $code; Minutes = ((Get-Date) - $t0).TotalMinutes; Console = $console; SelfTests = $self }
        }
    }
    $sceneSuites = @($MonoSel | Where-Object { $_.MonoSuite -eq 'scene' } | ForEach-Object { $_.MonoSuite })
    $restSuites = @($MonoSel | Where-Object { $_.MonoSuite -ne 'scene' } | ForEach-Object { $_.MonoSuite })
    foreach ($set in @(, $sceneSuites) + @(, $restSuites)) {
        if ($set.Count -eq 0) { continue }
        Write-Host ("[run_tests] {0} {1,-26} background job: mono_tests.ps1 -Suite {2}" -f (Get-Date -Format 'HH:mm:ss'), ('Mono.' + ($set -join '/')), ($set -join ', '))
        $MonoJobs += Start-Job -Name ('hs2n_mono_' + ($set -join '_')) -ScriptBlock $jobBody -ArgumentList $PSScriptRoot, $OutDir, $set
    }
}

# HeadlessBatch: the members run as one batch at the place of the first member (two or more members selected; one member
# selected = its own process as before)
$BatchMembers = @($Selected | Where-Object { (Is-BatchMember $_) -and -not $DevAbsent.Contains($_.Id) })
if ($BatchMembers.Count -lt 2) { $BatchMembers = @() }
$BatchIds = @($BatchMembers | ForEach-Object { $_.Id })
# Every row started here must leave a result line (Phase 6.8, the impact run 20261108-0829: ten -Run rows returned with none,
# silently): a started row with no result of its id, of its id's parts (<id>.*) or of its -ResultIds is a FAIL "no result".
# A part counts only when no other row owns it: not another row's id, not a part of a longer row id (AllCards.render.female
# belongs to AllCards.render, not AllCards), not a match of another row's -ResultIds.
$Started = [System.Collections.Generic.List[object]]::new()
function Test-ResultOwnedElsewhere($row, [string]$test) {
    foreach ($o in $Rows) {
        if ($o.Id -eq $row.Id) { continue }
        if ($test -eq $o.Id) { return $true }
        if ($o.Id.Length -gt $row.Id.Length -and $test -like "$($o.Id).*") { return $true }
        foreach ($p in @(Split-List $o.ResultIds)) { if ($test -like $p) { return $true } }
    }
    return $false
}
function Test-RowHasResult($row) {
    $pats = @(Split-List $row.ResultIds)
    foreach ($r in $Results) {
        if ($r.Test -eq $row.Id) { return $true }
        foreach ($p in $pats) { if ($r.Test -like $p) { return $true } }
        if ($r.Test -like "$($row.Id).*" -and -not (Test-ResultOwnedElsewhere $row $r.Test)) { return $true }
    }
    return $false
}
$NotRunCompile = [System.Collections.Generic.List[string]]::new()
$EnvStopAt = -1   # the index in $Started of the row during which the environment stop came
foreach ($row in $Selected) {
    if ($row.Group -eq 'mono') { continue }   # (the background jobs)
    if ($DevAbsent.Contains($row.Id)) { Add-DevAbsent $row; continue }   # (not started: a development input is absent)
    if ($EnvStop) { Add-Result $row.Id 'NOT RUN' 0 "not run: environment - $EnvStop" $null; continue }   # (after the environment stop)
    if (-not (Want $row.Id)) { $NotRunCompile.Add($row.Id); continue }   # (after a compile failure)
    $Started.Add($row)
    if ($BatchIds.Count -and $row.Id -in $BatchIds) {
        if (-not $BatchDone) {
            # a runner fault inside the batch becomes a FAIL line; its members without a result get the 'no result' line below
            try { Invoke-HeadlessBatch $BatchMembers }
            catch {
                $msg = "runner error: " + $_.Exception.Message + " (at line " + $_.InvocationInfo.ScriptLineNumber + ")"
                Write-Host "[run_tests] HeadlessBatch: $msg" -ForegroundColor Red
                $Notes.Add("HeadlessBatch: $msg")
                Add-Result 'HeadlessBatch' 'FAIL' 0 $msg $null
            }
        }
        if ($EnvStop -and $EnvStopAt -lt 0) { $EnvStopAt = $Started.Count - 1 }
        continue
    }
    # SceneModelTest leaves the appearance fuzz out while Mono.scene runs the default size beside it (Phase 5.2, LQ16)
    $fuzzOff = $row.Id -eq 'SceneModelTest' -and $MonoScene
    $keepFuzz = $env:HS2N_APPEARANCE_FUZZ
    if ($fuzzOff) { $env:HS2N_APPEARANCE_FUZZ = 'off' }
    try {
        if ($row.Run) { & $row.Run }
        else { Invoke-Simple $row.Id $row.Method $row.MethodArgs $row.Graphics $row.Report $row.NoQuit $row.TimeoutMin }
        Add-ShortCoverage $row.Id
    }
    catch {
        # a runner fault in one row becomes its FAIL line; the suite goes on to the next row and the summary
        $msg = "runner error: " + $_.Exception.Message + " (at line " + $_.InvocationInfo.ScriptLineNumber + ")"
        Write-Host "[run_tests] $($row.Id): $msg" -ForegroundColor Red
        $Notes.Add("$($row.Id): $msg")
        Add-Result $row.Id 'FAIL' 0 $msg $null
    }
    finally {
        if ($fuzzOff) {
            if ($null -eq $keepFuzz) { Remove-Item Env:HS2N_APPEARANCE_FUZZ -ErrorAction SilentlyContinue } else { $env:HS2N_APPEARANCE_FUZZ = $keepFuzz }
            $last = $Results | Where-Object { $_.Test -eq 'SceneModelTest' } | Select-Object -Last 1
            if ($last) { $last.Numbers += '; appearance fuzz off (Mono.scene runs it at 2,000 x 200)' }
        }
    }
    if ($EnvStop -and $EnvStopAt -lt 0) { $EnvStopAt = $Started.Count - 1 }
}
if ($NotRunCompile.Count) { $Notes.Add("compile errors: the suite stopped; not run: $($NotRunCompile -join ', ')") }
for ($si = 0; $si -lt $Started.Count; $si++) {
    $row = $Started[$si]
    if (-not (Test-RowHasResult $row) -and $EnvStopAt -ge 0 -and $si -ge $EnvStopAt) {
        # a row whose own Unity jobs stopped at the environment stop (its later parts were not started)
        Add-Result $row.Id 'NOT RUN' 0 "not run: environment - $EnvStop" $null
    }
    elseif (-not (Test-RowHasResult $row)) {
        Add-Result $row.Id 'FAIL' 0 'no result: the row was selected and started but returned without a result line (a runner fault; see its console)' $null
    }
}

# The mono rows: wait for the jobs (at most 60 min after the Unity rows), then one result row per suite.
if ($MonoJobs.Count) {
    Write-Host ("[run_tests] {0} waiting for the mono background jobs" -f (Get-Date -Format 'HH:mm:ss'))
    $null = Wait-Job -Job $MonoJobs -Timeout 3600
    $monoOut = @{}
    foreach ($j in $MonoJobs) {
        if ($j.State -eq 'Running') { Stop-Job -Job $j }
        foreach ($o in @(Receive-Job -Job $j -ErrorAction SilentlyContinue)) { if ($o -and $o.PSObject.Properties['Suite']) { $monoOut[$o.Suite] = $o } }
        Remove-Job -Job $j -Force
    }
    foreach ($row in $MonoSel) {
        $o = $monoOut[$row.MonoSuite]
        if (-not $o) { Add-Result $row.Id 'FAIL' 0 'no result from the background job (timeout after 60 min or the job failed)' $null; continue }
        $lines = if (Test-Path -LiteralPath $o.Console) { @(Get-Content -LiteralPath $o.Console -Encoding UTF8) } else { @() }
        # a suite that runs its test exe more than once (plugins: the loader's namespace, then the sample's) writes one TOTAL
        # line per run: the key number is their sum with each run's line
        $tots = @($lines | Where-Object { $_ -match '^TOTAL passed \d+, failed \d+' })
        $tot = if ($tots.Count -gt 1) {
            $np = 0; $nf = 0
            foreach ($t in $tots) { if ($t -match '^TOTAL passed (\d+), failed (\d+)') { $np += [int]$Matches[1]; $nf += [int]$Matches[2] } }
            "TOTAL passed $np, failed $nf ($($tots.Count) runs: " + (($tots | ForEach-Object { $_ -replace '^TOTAL ', '' }) -join '; ') + ')'
        } else { @($tots | Select-Object -Last 1) -join '' }
        $res = 'FAIL'
        if ($o.Code -eq 0 -and $tot -match '^TOTAL passed \d+, failed 0\b') { $res = 'PASS' }
        $txt = if ($tot) { $tot } elseif ($lines | Where-Object { $_ -like 'BUILD FAILED*' }) { (@($lines | Where-Object { $_ -like 'BUILD FAILED*' }) | Select-Object -First 1) } else { 'no TOTAL line' }
        if ($o.Code -ne 0) { $txt = "exit $($o.Code); $txt" }
        # the Python self-tests of the suite (Phase 5.3: TK5, UP9): their SUMMARY lines; a non-zero exit fails the row
        foreach ($st in @($o.SelfTests)) {
            if (-not $st) { continue }
            $txt += "; $($st.Name): $($st.Summary)$(if ($st.Code -ne 0) { " (exit $($st.Code))" })"
            if ($st.Code -ne 0) { $res = 'FAIL' }
        }
        Add-Result $row.Id $res $o.Minutes $txt $o.Console
    }
}
foreach ($row in @($Selected | Where-Object { $_.Group -eq 'mono' -and $DevAbsent.Contains($_.Id) })) { Add-DevAbsent $row }

# The -Quick parts (Phase 7.4a): every group a split row's list names has a "== <id>" header in that row's report; the count goes on the row's
# line and a missing one into the notes (a typo, a renamed group or a run that ended early). It changes no verdict.
if ($Quick) {
    foreach ($qid in @($QuickSplitGroups.Keys)) {
        $qr = $Results | Where-Object { $_.Test -eq $qid } | Select-Object -Last 1
        if (-not $qr -or -not $qr.Report -or -not (Test-Path -LiteralPath $qr.Report)) { continue }
        $qc = Test-QuickPart $QuickSplitGroups[$qid] $qr.Report
        $qr.Numbers += "; -Quick part: $($qc.Listed - $qc.Absent.Count) of $($qc.Listed) listed groups in the report"
        if ($qc.Absent.Count) { $Notes.Add("${qid}: its -Quick list names group(s) with no '== <id>' header in the report: $($qc.Absent -join ', ') (a typo, a renamed group or a run that ended early; the lists are in Tools\run_tests.ps1)") }
    }
}

# ------------------------------------------------------------------ summary
$sb = [System.Text.StringBuilder]::new()
[void]$sb.AppendLine("# HS2Next test suite $Stamp")
[void]$sb.AppendLine()
$mode = @(); if ($Quick) { $mode += '-Quick' }; if ($Full) { $mode += '-Full' }; $mode += $selText; if ($Only) { $mode += "-Only $($Only -join ',')" }
[void]$sb.AppendLine("Mode: $(if ($mode) { $mode -join ' ' } else { 'default (headless + graphics + player)' }); wall time $([math]::Round(((Get-Date) - $suiteStart).TotalMinutes, 1)) min; reports copied next to this file.")
if ($GitLine) { [void]$sb.AppendLine(); [void]$sb.AppendLine("Git: $GitLine") }
# the counts of the result words (Phase 7.4a): NOT RUN apart; a run with a NOT RUN row is incomplete (exit 3), never green
[void]$sb.AppendLine()
[void]$sb.AppendLine((Get-ResultLine @($Results)))
# the graphics API, the device losses of this suite's Unity logs (887a0005 / 887a0006 / device removed) and the driver resets
# (Phase 5.2). A row that lost the device: re-run it with -Only (the same API, then -Gfx d3d11),
# both bounded, under the input lock; two losses of one row in one week -> its Row line gets the API.
$logDir = if ($env:HS2N_LOG_DIR) { $env:HS2N_LOG_DIR } else { Join-Path $env:SystemDrive 'tmp\hs2next_logs' }
$lost = @(Get-ChildItem -LiteralPath $logDir -Filter "suite_${Stamp}_*.log" -ErrorAction SilentlyContinue |
    Where-Object { Select-String -LiteralPath $_.FullName -Pattern '887a0005|887a0006|device removed|DXGI_ERROR_DEVICE_REMOVED' -Quiet } |
    ForEach-Object { $_.BaseName.Substring("suite_${Stamp}_".Length) })
$resets = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'nvlddmkm'; Id = 153 } -ErrorAction SilentlyContinue).Count - $DriverResetsBefore
[void]$sb.AppendLine()
[void]$sb.AppendLine("Graphics: $(if ($Gfx) { $Gfx.ToUpper() + ' (-Gfx)' } else { 'D3D12 (Unity default)' + $(if ($RowGfx.Count) { '; by their rows: ' + (($RowGfx.Keys | Sort-Object | ForEach-Object { "$_ $($RowGfx[$_].ToUpper())" }) -join ', ') } else { '' }) }), device losses $($lost.Count)$(if ($lost.Count) { ' (rows ' + ($lost -join ', ') + ')' }), driver resets $resets")
# Phase 7.4a: the licence lines of the run's Unity jobs (also when every row passed) and the environment stop
[void]$sb.AppendLine()
[void]$sb.AppendLine((Get-LicenceLine $OutDir))
if ($EnvStop) {
    [void]$sb.AppendLine()
    [void]$sb.AppendLine("Environment stop: $EnvStop; the rows after it were not run (NOT RUN: $(@($Results | Where-Object { $_.Result -eq 'NOT RUN' }).Count)); the runner exits 3")
}
# the inputs of a public checkout (Phase 5.4): which targets file, the rows not started for an absent development input
[void]$sb.AppendLine()
[void]$sb.AppendLine("Test targets: $(if (-not $TargetsFile) { 'none (no Tools\targets.json, no Tools\targets.example.json)' } elseif ((Split-Path -Leaf $TargetsFile) -eq 'targets.json') { 'Tools\targets.json' } else { 'Tools\targets.example.json (no Tools\targets.json)' }); development inputs absent: $($DevAbsent.Count) row(s) WARN, not started$(if ($DevAbsent.Count) { ' - ' + (($DevAbsent.Keys | ForEach-Object { "$_ ($($DevAbsent[$_] -join ', '))" }) -join '; ') })")
if ($ChangedInfo) {
    [void]$sb.AppendLine()
    [void]$sb.AppendLine("Areas from -Changed: $(if ($SelAreas.Count) { $SelAreas -join ', ' } else { 'none' })$(if ($SelRows.Count) { "; rows $($SelRows -join ', ')" })$(if ($ChangedInfo.Shared.Count) { '; shared-part rule fired' })$(if ($ChangedInfo.Unmapped.Count) { "; unmapped paths: $($ChangedInfo.Unmapped -join ', ')" })")
}
if ($OutsideMode.Count) { [void]$sb.AppendLine(); [void]$sb.AppendLine("Selected by area but outside this mode (not run): $(($OutsideMode | ForEach-Object { $_.Id }) -join ', ')") }
[void]$sb.AppendLine()
[void]$sb.AppendLine('| Test | Result | Minutes | Key numbers |')
[void]$sb.AppendLine('|---|---|---:|---|')
foreach ($r in $Results) { [void]$sb.AppendLine("| $($r.Test) | $($r.Result) | $([math]::Round($r.Minutes, 1)) | $($r.Numbers -replace '\|', '/') |") }
# the time budgets (Phase 7.4a; no verdict)
$ob = Get-OverBudget (Join-Path $PSScriptRoot 'test_budgets.json') @($Results) ([bool]$Quick)
[void]$sb.AppendLine()
[void]$sb.AppendLine($ob.Head)
foreach ($l in $ob.Lines) { [void]$sb.AppendLine("- $l") }
foreach ($l in $ob.Lines) { Write-Host "[run_tests] $l" -ForegroundColor Yellow }
$imports = @($Results | Where-Object { $_.PSObject.Properties['Import'] -and $_.Import })
if ($imports.Count -gt 0) {
    $shaders = @{}; $guardCards = [System.Collections.Generic.List[string]]::new()
    foreach ($r in $imports) {
        foreach ($kv in $r.Import.shaders.GetEnumerator()) {
            $key = $kv.Key
            if (-not $shaders.ContainsKey($key)) { $shaders[$key] = @{} }
            $shaders[$key][$r.Test] = $kv.Value
        }
        foreach ($c in $r.Import.guardCards) { $guardCards.Add("$($r.Test): $c") }
    }
    [void]$sb.AppendLine()
    [void]$sb.AppendLine('## Shaders without a fitted URP replacement (materials / cards per run)')
    [void]$sb.AppendLine()
    if ($shaders.Count -eq 0) { [void]$sb.AppendLine('none') }
    else {
        [void]$sb.AppendLine('| Shader | Origin | Runs |')
        [void]$sb.AppendLine('|---|---|---|')
        foreach ($k in ($shaders.Keys | Sort-Object)) {
            $runs = ($shaders[$k].GetEnumerator() | Sort-Object Key | ForEach-Object { "$($_.Key) $($_.Value[0])/$($_.Value[1])" }) -join '; '
            $origin = switch ($VanillaShaders[$k]) { 'chara' { 'vanilla chara' } 'studio' { 'vanilla studio/map' } default { 'mod only' } }
            [void]$sb.AppendLine("| $k | $origin | $runs |")
        }
    }
    [void]$sb.AppendLine()
    [void]$sb.AppendLine('## Cards with patched textures (texture.badmip: the texture check or the guard)')
    [void]$sb.AppendLine()
    if ($guardCards.Count -eq 0) { [void]$sb.AppendLine('none') } else { foreach ($c in $guardCards) { [void]$sb.AppendLine("- $c") } }
    $fl = @($imports | ForEach-Object { $t = $_.Test; $_.Import.failLines | ForEach-Object { "${t}: $_" } })
    if ($fl.Count -gt 0) {
        [void]$sb.AppendLine()
        [void]$sb.AppendLine('## Import failures by class')
        [void]$sb.AppendLine()
        foreach ($l in $fl) { [void]$sb.AppendLine("- $l") }
    }
}
if ($VanillaShaders.Count -eq 0 -and @($Results | Where-Object { $_.Test -like 'CardImport*' -or $_.Test -like 'AllCards*' -or $_.Test -eq 'CharaRenderTest' }).Count) {
    $Notes.Add('no Tools\survey\shader_census.tsv (a development input): unfitted shaders were not split into vanilla and mod shaders, so a vanilla character shader without a fitted replacement did not FAIL a row')
}
if ($ShortCoverage.Count -gt 0) {
    [void]$sb.AppendLine()
    [void]$sb.AppendLine('## Short coverage moments (EV1-N1; uncovered > 0 or coverage < 0.6 x the walk''s median; no verdict)')
    [void]$sb.AppendLine()
    foreach ($w in $ShortCoverage) { [void]$sb.AppendLine("- $($w.Row) $($w.Text)") }
}
if ($Notes.Count -gt 0) {
    [void]$sb.AppendLine()
    [void]$sb.AppendLine('## Notes')
    [void]$sb.AppendLine()
    foreach ($n in $Notes) { [void]$sb.AppendLine("- $n") }
}
[IO.File]::WriteAllText((Join-Path $OutDir 'summary.md'), $sb.ToString(), [Text.UTF8Encoding]::new($false))

Write-Host ''
Write-Host ("{0,-26} {1,-5} {2,7}  {3}" -f 'test', 'res', 'min', 'key numbers')
foreach ($r in $Results) {
    $n = if ($r.Numbers.Length -gt 150) { $r.Numbers.Substring(0, 147) + '...' } else { $r.Numbers }
    Write-Host ("{0,-26} {1,-5} {2,7:N1}  {3}" -f $r.Test, $r.Result, $r.Minutes, $n)
}
$failCount = @($Results | Where-Object { $_.Result -eq 'FAIL' }).Count
Write-Host ("[run_tests] graphics: {0}, device losses {1}{2}, driver resets {3}" -f $(if ($Gfx) { $Gfx.ToUpper() } else { 'D3D12' }), $lost.Count,
    $(if ($lost.Count) { ' (' + ($lost -join ', ') + ')' } else { '' }), $resets)
if ($DevAbsent.Count) { Write-Host ("[run_tests] development inputs absent: {0} row(s) WARN, not started ({1})" -f $DevAbsent.Count, ($DevAbsent.Keys -join ', ')) -ForegroundColor Yellow }
$notRunCount = @($Results | Where-Object { $_.Result -eq 'NOT RUN' }).Count
Write-Host ("[run_tests] {0} tests, {1} FAIL{2}; summary: {3}" -f $Results.Count, $failCount, $(if ($notRunCount) { ", $notRunCount NOT RUN (the run is incomplete)" } else { '' }), (Rel (Join-Path $OutDir 'summary.md')))
# exit 3: an incomplete run (Phase 7.4a): an environment stop, or rows NOT RUN for an environment exit; never green, whatever else passed
if ($EnvStop -or $notRunCount) { Write-Host "[run_tests] incomplete: $(if ($EnvStop) { "environment stop: $EnvStop" } else { "$notRunCount row(s) NOT RUN" }) (exit 3)" -ForegroundColor Red; exit 3 }
exit $(if ($failCount -gt 0) { 1 } else { 0 })
