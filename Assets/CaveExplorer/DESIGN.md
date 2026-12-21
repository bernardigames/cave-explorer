# Cave Explorer • The drowned workings

One Unity unit is one metre. North is +Z and east is +X. All coordinates are world space. Place each cave at the origin at unit scale. Use `CaveMeshGenerator.Levels` in scene order. The cave prefab contains the shell, formations, architecture and static colliders. Instantiate the regular discoveries and the door separately at their specified positions and Y rotations.

## Route index

| Scene | Spawn feet (X, Y, Z) | Yaw | Level Exit (X, Y, Z) | Direct distance | Regular + exit | Max floor slope |
| --- | --- | ---: | --- | ---: | ---: | ---: |
| Level1_LimestoneHollows | (1, 0.08, −4) | −35° | (0, 0, 46) | 50.01 m | 5 + 1 | 25.66° |
| Level2_SunkenFloodways | (−17, 0.08, −4) | 12° | (2, 0, 52) | 59.14 m | 5 + 1 | 19.97° |
| Level3_CrystalAbyss | (24, 0.08, −3) | −25° | (−24, 0, 51) | 72.25 m | 5 + 1 | 11.87° |
| Level4_ForgottenCatacombs | (−28, 0.08, 4) | 90° | (23, 0, 48) | 67.36 m | 5 + 1 | 11.24° |
| Level5_DeepSanctum | (0, 0.08, −5) | 0° | (0, 0, 60) | 65.00 m | 5 + 1 | 12.99° |

The five levels contain 25 distinct regular discoveries and five exits. Each regular site has a unique ID, title, caption, prefab and set of mesh assets. Only the exit door repeats.

Each northern threshold faces south (yaw 0°, local −Z). The exit discovery radius is 4.5 m. Register it as **Level Exit** with a level-specific ID and the exit flag enabled. Unlock it after all regular discoveries. The solid root collider stays in place when the leaf swings ajar. Space activates the passage inside the runtime interaction radius.

`Art/Prefabs/LevelExitDoor.prefab` has a root BoxCollider, fixed `VoussoirsAndJambs` and `IncisedFlutes`, hinged `DoorLeaf` containing `OakSlabs` and `StrapHingesAndPull`, a removable `LockBar`, and `UnlockGlowAnchor` at local (0, 3.39, −0.76). The scene builder supplies the runtime components. Use `Art/Prefabs/Levels/CaveSystem_LevelN.prefab` for N = 1…5. The original `Art/Prefabs/CaveSystem.prefab` shares the Level 1 meshes.

## 1 • The Limestone Hollows

The west descent leads to the organ and survey station. Search the central spur for the barrels, then take the eastern drift to the hoist. Both ascents lead to the north hall.

Spawn the player's feet at **(1, 0.08, −4)** facing northwest (yaw −35°). With a centre-pivot player and a centred 1.8 m capsule, the scene builder starts at **(1, 1.03, −4)** with 0.05 m of clearance. Use radius 0.35, step offset 0.45 and slope limit 45°. The camp is visible to the left before its trigger fires.

~~~text
                            Level Exit
                                 |
                            North hall
                             /      \
                            /        \
                           / Barrels  \
                          /      |     \
 Survey post ——— Organ ————— Junction ————— East fork ——— Hoist
                          \            /
                           \          /
                            \        /
                           Camp • Entry
                                 ↑
                               Spawn
~~~

### Navigation

The table uses (X, Z) in metres. Path waypoints follow the sweep used to build the floor. The nominal tunnel diameter is 6.10 m before rock displacement. The vault rises from a scalloped spring line into domes. Roof peaks vary with surface noise.

| Chamber | Centre | Nominal radius | Crown height |
| --- | --- | ---: | ---: |
| Entry | (0, 0) | 7 | 6.8 |
| Organ | (−21, 16) | 8 | 9.0 |
| East fork | (21, 16) | 8 | 8.4 |
| North hall | (0, 38) | 8 | 9.4 |
| Barrel alcove | (0, 24) | 4 | 5.3 |
| Survey alcove | (−35, 19) | 4.6 | 5.6 |
| Hoist alcove | (35, 19) | 4.2 | 5.0 |

| Passage | Centreline from first chamber to last |
| --- | --- |
| West descent | Entry → (−9, 6) → (−13, 12) → Organ |
| East descent | Entry → (10, 5) → (14, 12) → East fork |
| West ascent | Organ → (−17, 26) → (−9, 30) → North hall |
| East ascent | East fork → (17, 25) → (9, 32) → North hall |
| Crosscut | Organ → (−10, 19) → (0, 17) → (11, 19) → East fork |
| Barrel spur | (0, 17) → (0, 24) |
| Survey spur | Organ → (−28, 19) → (−35, 19). Skirt the organ via (−22, 20) and (−26, 20). |
| Haulage drift | East fork → (28, 19) → (38, 19). Turn east at (22, 19). |
| Exit recess | North hall → (0, 46) via (3.5, 40) and (0, 43). |

### Discoveries

For all five levels, the ID is the filename stem under `Assets/CaveExplorer/Art/Prefabs/Discoveries/`. Positions and trigger radii are in metres. The level tables exclude the exit.

| ID / prefab stem | Title | Position (X, Y, Z) | Yaw | Radius | Caption |
| --- | --- | --- | ---: | ---: | --- |
| CollapsedMinersCamp | Collapsed Miner's Camp | (-3.5, 0, -1.5) | 0° | 4.5 | A pick still leans against the broken frame. The lantern has been stripped of its wick. |
| SurveyorsTheodolitePost | Surveyor's Theodolite Post | (-35, 0, 19) | -90° | 4 | The crosshairs line up with a white scar on the opposite wall. Someone circled it twice on the chart. |
| CalcifiedDripstoneOrgan | Calcified Dripstone Organ | (-24, 0, 14) | -120° | 5 | Water runs down the longest pipe in silence. The short ones sing with every drop. |
| RustedPulleyHoist | Rusted Pulley Hoist | (35, 0, 19) | 90° | 4.5 | The hook hangs just above the lip. The chain is polished for another hundred links. |
| ShatteredSupplyBarrels | Shattered Supply Barrels | (0, 0, 24) | 0° | 3.8 | Salt clings to the broken staves. A crowbar lies where the last hoop gave way. |

## 2 • The Sunken Floodways

Visit the western pool, then follow the flooded channel to the grounded skiff. The eastern loop reaches the sluice and the broken aqueduct. The bell marks the northern junction.

Nominal passage radius is 2.85 m. Each row follows one centreline in (X, Z). Shared waypoints are intersections.

| Sweep | Waypoints |
| ---: | --- |
| 1 | (-17,-4) → (-15,3) → (-17,10) → (-23,9) → (-30,13) |
| 2 | (-17,10) → (-10,18) → (-15,23) → (-13,29) → (-5,34) → (-2,40) |
| 3 | (-17,10) → (-8,7) → (1,9) → (11,6) → (16,14) → (21,18) → (17,26) → (17,34) → (9,37) → (-2,40) |
| 4 | (1,9) → (4,19) → (-4,24) → (-13,29) |
| 5 | (-2,40) → (2,45) → (2,52) |

| Chamber centre (X, Z) | Radius | Crown |
| --- | ---: | ---: |
| (-17, -2) | 5 | 6 |
| (-17, 10) | 6 | 7 |
| (-30, 13) | 5 | 7.4 |
| (1, 9) | 6 | 8 |
| (-13, 29) | 7 | 9 |
| (21, 18) | 8 | 10 |
| (17, 34) | 6 | 7 |
| (-2, 40) | 7 | 8 |

| ID / prefab stem | Title | Position (X, Y, Z) | Yaw | Radius | Caption |
| --- | --- | --- | ---: | ---: | --- |
| SubterraneanPool | Subterranean Pool | (-30, 0, 13) | 0° | 5 | Every drop from the ceiling sounds twice. The second echo comes from below the water. |
| SunkenRowboat | Sunken Rowboat | (-16, -0.16, 29) | -65° | 4.5 | The bow points upstream. Silt fills the boat almost to the seats. |
| FloodedSluiceGate | Flooded Sluice Gate | (24, -0.17, 18) | 90° | 5 | A single pebble holds the wheel fast. Water threads through the teeth of the gate. |
| DrownedBellBuoy | Drowned Bell Buoy | (-5, -0.16, 40) | -75° | 4 | A high-water mark cuts across the bell. The clapper still hangs a finger’s breadth above the flood. |
| SubmergedAqueductArches | Submerged Aqueduct Arches | (14, -0.16, 36) | -60° | 5 | A ribbon of lime follows the empty conduit and breaks off in midair. |

## 3 • The Crystal Abyss

The geode opens toward the first bend. The assay bench and broken lens occupy separate spurs. Follow the westward fracture through the grotto to the chimes.

Nominal passage radius is 2.12 m. Each row follows one centreline in (X, Z). Shared waypoints are intersections.

| Sweep | Waypoints |
| ---: | --- |
| 1 | (24,-3) → (20,4) → (22,10) → (14,14) → (12,19) → (4,20) |
| 2 | (14,14) → (9,10) → (4,2) |
| 3 | (4,20) → (7,28) → (13,29) → (18,34) |
| 4 | (4,20) → (-5,17) → (-10,21) → (-17,16) → (-22,23) → (-18,30) → (-24,39) → (-24,51) |

| Chamber centre (X, Z) | Radius | Crown |
| --- | ---: | ---: |
| (24, -3) | 4 | 8 |
| (22, 10) | 6 | 12 |
| (4, 2) | 5 | 8 |
| (4, 20) | 9 | 17 |
| (18, 34) | 6 | 11 |
| (-17, 16) | 6 | 14 |
| (-24, 39) | 8 | 16 |

| ID / prefab stem | Title | Position (X, Y, Z) | Yaw | Radius | Caption |
| --- | --- | --- | ---: | ---: | --- |
| CrystalGrotto | The Crystal Grotto | (-19, 0, 14) | 117° | 5 | Purple quartz splits the rock along a pale blue fault. A second glimmer answers from deep inside each shard. |
| PrismaticGeodeCavity | Prismatic Geode Cavity | (25, 0, 10) | 70° | 5 | The black rind split cleanly. Inside, violet teeth crowd around a pocket of cold air. |
| ShatteredLensPedestal | Shattered Lens Pedestal | (18, 0, 34) | 32° | 4.5 | A narrow beam crosses the dust. It splits into three where the lens broke. |
| CrystallineChimeArch | Crystalline Chime Arch | (-27, 0, 39) | -90° | 5 | A draught stirs the hanging needles. One clear note follows you down the passage. |
| MineralAssayBench | Mineral Assay Bench | (4, 0, 2) | 190° | 4 | The samples run from pale to dark. The last slot holds only a smear of purple powder. |

## 4 • The Forgotten Catacombs

The forge stands off the main haulage line. Follow the rails east to the cart. The bone pit lies west of the sarcophagus, and the collapsed niche occupies the northwestern dead end.

Nominal passage radius is 2.62 m. Each row follows one centreline in (X, Z). Shared waypoints are intersections.

| Sweep | Waypoints |
| ---: | --- |
| 1 | (-28,4) → (-16,4) → (0,4) → (19,4) |
| 2 | (-16,4) → (-21,12) → (-17,18) → (-17,24) → (0,24) → (17,24) |
| 3 | (0,4) → (0,24) → (0,40) → (-15,40) |
| 4 | (11,4) → (15,12) → (13,17) → (17,24) → (23,30) → (22,37) → (23,43) → (23,48) |
| 5 | (0,40) → (8,36) → (14,37) → (22,37) |

| Chamber centre (X, Z) | Radius | Crown |
| --- | ---: | ---: |
| (-28, 4) | 4 | 5 |
| (-16, 4) | 6 | 6 |
| (19, 4) | 6 | 6 |
| (-17, 24) | 7 | 7 |
| (0, 24) | 7 | 9 |
| (-15, 40) | 6 | 6 |
| (22, 37) | 7 | 8 |

| ID / prefab stem | Title | Position (X, Y, Z) | Yaw | Radius | Caption |
| --- | --- | --- | ---: | ---: | --- |
| BonePit | The Bone Pit | (-20, 0, 24) | 90° | 4.5 | The ribs rise from the silt like the frames of a ship. Whatever died here was too large for these passages. |
| MineCartAndRails | Abandoned Mine Cart & Rails | (19, 0, 4) | 0° | 5 | Ore still fills the hopper. Beyond it the rails vanish beneath a recent slide. |
| CollapsedOssuaryNiche | Collapsed Ossuary Niche | (-15, 0, 40) | -90° | 4.5 | The shelf fell long ago. Someone set the urns upright again among the bones. |
| StoneSarcophagus | Stone Sarcophagus | (3, 0, 24) | 90° | 4.5 | Dust blankets the lid except for a crescent swept clean where it turned. |
| ForgottenSmithyAnvil | Forgotten Smithy Anvil | (-16, 0, 7) | 0° | 4 | The forge is cold. A pair of tongs still grips the end of an unfinished nail. |

## 5 • The Deep Sanctum

The western circuit links the fungi and the orrery. The eastern circuit leads to the obsidian altar. The central aisle passes the monolith shrine and meets both circuits at the watchers.

Nominal passage radius is 3.35 m. Each row follows one centreline in (X, Z). Shared waypoints are intersections.

| Sweep | Waypoints |
| ---: | --- |
| 1 | (0,-5) → (0,8) → (0,22) → (0,35) → (0,46) → (0,60) |
| 2 | (0,5) → (-9,9) → (-18,10) → (-22,19) → (-18,26) → (-22,32) → (-13,40) → (0,46) |
| 3 | (0,5) → (9,8) → (18,10) → (24,18) → (19,26) → (22,32) → (15,41) → (0,46) |
| 4 | (-18,10) → (-11,19) → (0,22) → (12,18) → (18,10) |
| 5 | (-22,32) → (-12,29) → (0,35) → (13,29) → (22,32) |

| Chamber centre (X, Z) | Radius | Crown |
| --- | ---: | ---: |
| (0, -3) | 6 | 8 |
| (-18, 10) | 7 | 8 |
| (18, 10) | 7 | 11 |
| (0, 22) | 10 | 15 |
| (-22, 32) | 8 | 9 |
| (22, 32) | 8 | 14 |
| (0, 46) | 11 | 18 |

| ID / prefab stem | Title | Position (X, Y, Z) | Yaw | Radius | Caption |
| --- | --- | --- | ---: | ---: | --- |
| AncientMonolithShrine | Ancient Monolith Shrine | (0, 0, 22) | 0° | 5.5 | The same hollow diamond marks every pillar. The stone beneath it has been rubbed smooth by hands. |
| FungalHollow | Fungal Hollow | (-21, 0, 10) | 54° | 4 | Green caps crowd the wet stone. The smallest ones glow in the cracks where no light reaches. |
| SunkenSundialOrrery | Sunken Sundial Orrery | (-25, 0, 32) | -90° | 4.5 | The rings count out the hours of a day. No sunlight has ever reached this floor. |
| ObsidianSpireAltar | Obsidian Spire Altar | (25, 0, 32) | 90° | 4.5 | The bowls hold flakes of black glass. Each one reflects the spire upside down. |
| WatcherStatues | The Watcher Statues | (0, 0, 46) | 0° | 5 | Two empty hoods incline toward the hollow in the steps. The stone there is worn to a shine. |

## Editor assembly

- The generators live in `CaveExplorer.Editor`. Run `CaveArtGenerator.GenerateAll()` to rebuild all assets. A normal assembly can load the saved assets directly.
- Read `level.Discoveries` for the regular sites and `CaveMeshGenerator.ExitPrefabPath` for the door. Serialize each discovery’s Id, Title, Caption and Radius into the scene. Use each level’s FogColor, FogDensity, AmbientColor and ReflectionProbePositions.
- Batch verification from the project directory uses `env -u DBUS_SESSION_BUS_ADDRESS unity run . -- -nographics -executeMethod CaveExplorer.Editor.CaveTraversalCheck.Run`. Use `GenerateAndRun` to rebuild geometry first. Run `CaveSceneBuilder.BuildAllLevels()` after any roster or placement change to refresh all five scenes. The check also enforces five regular sites per level and rejects duplicate IDs, titles, captions, paths and shared discovery meshes. The test walks the saved assets, checks every floor triangle, welds shell seams by position, and tests the closed door with a 0.35 m radius, 1.8 m controller.
- Use dark ambient light and no skybox. Assign `CaveAtmosphereSetup.ProfilePath` as a global Volume's shared profile on Default. Enable HDR and post-processing on the base camera and include Default in its volume mask.
- The handheld torch uses warm point lighting. Place `Torch_GroundPole` at the ground hit with local Y up, or `Torch_WallMount` at the wall hit with local +Z along the surface normal. Both prefabs expose `FlameAnchor` over the coals and `LightAnchor` slightly higher. Runtime supplies fire particles and shadow-casting lights.
- The pool surface sits at Y = −0.067 over a gently sloped bed at Y = −0.29. Use a local reflection probe for reflected scenery if desired. The water uses URP Lit specular highlights. The crystal and cap emissions add no room lights.
- The PC pipeline uses per-pixel additional lights, an eight-light per-object limit and a 4096 shadow atlas. Each point shadow occupies six atlas tiles. Budget torch shadow resolutions and active range accordingly.


## Generated asset index

Paths are relative to `Assets/CaveExplorer/Art/`. All assets below are rebuilt by the editor menu **Cave Explorer → Generate Stage 1 Art**.

- `CaveVolumeProfile.asset` contains Tonemapping (ACES), Bloom, Color Adjustments, Vignette and Film Grain.
- `Textures/FlashlightCookie.png` is a linear, clamped grayscale spot cookie with matching alpha.
- Each material stem below produces `Materials/<stem>.mat` plus `Textures/<stem>_Albedo.png`, `Textures/<stem>_Normal.png` and `Textures/<stem>_MetallicSmoothness.png`. The packed red and alpha channels carry metallic and smoothness respectively.

`AgedWood`, `AncientStone`, `BiolumMushroom`, `CaveFloor_Gravel`, `CaveRock_Wet`, `CaveWater`, `Crystal_Amethyst`, `FossilBone`, `RustedIron`, `TorchFlame_Ember`.

Each row lists a prefab and its meshes. The mesh path is `Meshes/<prefab stem>_<part>.asset`.

| Prefab | Mesh parts |
| --- | --- |
| `Prefabs/CaveSystem.prefab` | `CalciteDraperies`, `FlowstoneColumns`, `LimestoneWalls`, `Shingle`, `StalagmitesAndTalus`, `Vault`, `WalkableFloor` |
| `Prefabs/Discoveries/CollapsedMinersCamp.prefab` | `LanternPickAndStraps`, `PitPropsAndPackingCases`, `SplinteredBoards` |
| `Prefabs/Discoveries/SurveyorsTheodolitePost.prefab` | `Charts`, `TransitAndDividers`, `TripodAndFieldTable` |
| `Prefabs/Discoveries/CalcifiedDripstoneOrgan.prefab` | `CalciteFlutes`, `FlowstoneApron` |
| `Prefabs/Discoveries/RustedPulleyHoist.prefab` | `Headframe`, `LinksAndHook`, `ShaftLip`, `SheaveAndCrank` |
| `Prefabs/Discoveries/ShatteredSupplyBarrels.prefab` | `BandsAndPryBar`, `RockSalt`, `SplitStaves` |
| `Prefabs/Discoveries/SubterraneanPool.prefab` | `BlackWater`, `SodaStraws`, `Travertine` |
| `Prefabs/Discoveries/SunkenRowboat.prefab` | `ClinkerHullAndOar`, `RiverSilt`, `Rivets` |
| `Prefabs/Discoveries/FloodedSluiceGate.prefab` | `Cutwater`, `Grille`, `PaddleWheel` |
| `Prefabs/Discoveries/DrownedBellBuoy.prefab` | `Stanchion`, `WarningBell`, `YokeAndClapper` |
| `Prefabs/Discoveries/SubmergedAqueductArches.prefab` | `FallenMasonry`, `SpandrelsAndTrough` |
| `Prefabs/Discoveries/CrystalGrotto.prefab` | `TwinnedQuartz`, `Vug` |
| `Prefabs/Discoveries/PrismaticGeodeCavity.prefab` | `AgateLace`, `BasaltRind`, `DruzyInterior` |
| `Prefabs/Discoveries/ShatteredLensPedestal.prefab` | `FlaredPedestal`, `FracturedOptic`, `LensMount` |
| `Prefabs/Discoveries/CrystallineChimeArch.prefab` | `FaultBridge`, `PendantChimes`, `QuartzSockets` |
| `Prefabs/Discoveries/MineralAssayBench.prefab` | `AssaySlab`, `GradedSamples`, `RockHammer`, `SpecimenRack` |
| `Prefabs/Discoveries/BonePit.prefab` | `Leviathan`, `Silt` |
| `Prefabs/Discoveries/MineCartAndRails.prefab` | `CaveIn`, `HopperAndWheels`, `Magnetite`, `RailsAndDogs`, `Sleepers` |
| `Prefabs/Discoveries/CollapsedOssuaryNiche.prefab` | `BrokenLoculi`, `CineraryUrns`, `Orbits`, `SkullsAndFemurs` |
| `Prefabs/Discoveries/StoneSarcophagus.prefab` | `FuneraryRelief`, `HollowChest`, `SplitLid` |
| `Prefabs/Discoveries/ForgottenSmithyAnvil.prefab` | `AnvilBlock`, `Clinker`, `ColdForge`, `HornAndTongs` |
| `Prefabs/Discoveries/AncientMonolithShrine.prefab` | `GateOfFive`, `IncisedSeal`, `Spalls` |
| `Prefabs/Discoveries/FungalHollow.prefab` | `GhostCaps`, `Mycelium`, `StipesAndGills` |
| `Prefabs/Discoveries/SunkenSundialOrrery.prefab` | `GnomonAndGraduations`, `MeridianRings`, `Moons` |
| `Prefabs/Discoveries/ObsidianSpireAltar.prefab` | `LibationBowls`, `ObsidianBlades`, `VolcanicPlinth` |
| `Prefabs/Discoveries/WatcherStatues.prefab` | `FoldedMantles`, `InclinedCowls`, `RecessedDais`, `VeiledFaces` |
| `Prefabs/Torch_GroundPole.prefab` | `HotCoals`, `SplitOak`, `WroughtCage` |
| `Prefabs/Torch_WallMount.prefab` | `HotCoals`, `SplitOak`, `WroughtCage` |

Level 2 adds `FloodChannels`. Levels 3 and 5 add `PrismaticFaults` and `CalciteSeams`. Level 4 adds `HaulageFrames`, `CrossingFrogs` and `BurialLoculi`. Level 5 adds `SanctumColonnades`.

The arch uses `AncientStone` with wet rock inlays. `BogOak` and `ForgedIron` reuse the PBR maps of `AgedWood` and `RustedIron` with cooler, darker tints. `MilkQuartz` shares the porous texture set of `FossilBone`. `TravertineIvory` gives the organ its mineral crust. `Obsidian` and `DeepRecess` tint the wet rock maps for the spire and deep carvings. These variants are built during mesh generation.
