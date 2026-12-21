using System;
using UnityEngine;

namespace CaveExplorer.Editor
{
    public static partial class CaveMeshGenerator
    {
        public const string ExitPrefabPath = Prefabs + "LevelExitDoor.prefab";

        public readonly struct DiscoverySpec
        {
            public readonly string Id, Title, Caption, PrefabPath;
            public readonly Vector3 Position;
            public readonly float Yaw, Radius;
            internal readonly Action<GameObject> Build;
            internal readonly bool IsPool, IsHoist;

            internal DiscoverySpec(string id, string title, string caption, Action<GameObject> build,
                Vector3 position, float yaw, float radius)
            {
                Id = id;
                Title = title;
                Caption = caption;
                Build = build;
                IsPool = build == Pool;
                IsHoist = build == Hoist;
                Position = position;
                Yaw = yaw;
                Radius = radius;
                PrefabPath = Prefabs + "Discoveries/" + id + ".prefab";
            }
        }

        public sealed class LevelSpec
        {
            public readonly int LevelNumber;
            public readonly string SceneName, DisplayName, CavePrefabPath;
            public readonly Vector3 SpawnFeet, ExitPosition;
            public readonly float SpawnYaw, ExitYaw, ExitDiscoveryRadius = 4.5f;
            public readonly Color FogColor, AmbientColor;
            public readonly float FogDensity;
            public readonly Vector3[] ReflectionProbePositions;
            public readonly DiscoverySpec[] Discoveries;
            internal readonly Vector2[][] Tunnels;
            internal readonly (Vector2 center, float radius, float height)[] Chambers;
            internal readonly Vector2[] Columns;
            internal readonly float PassageRadius;

            internal LevelSpec(int number, string scene, string title, Vector3 spawn, float yaw, Vector3 exit,
                Color fog, float density, Color ambient, Vector3[] probes, DiscoverySpec[] discoveries,
                float radius, Vector2[][] paths, (Vector2, float, float)[] rooms, Vector2[] columns)
            {
                LevelNumber = number;
                SceneName = "Level" + number + "_" + scene;
                DisplayName = title;
                CavePrefabPath = Prefabs + "Levels/CaveSystem_Level" + number + ".prefab";
                SpawnFeet = spawn;
                SpawnYaw = yaw;
                ExitPosition = exit;
                ExitYaw = 0; // All threshold approaches finish heading north.
                FogColor = fog;
                FogDensity = density;
                AmbientColor = ambient;
                ReflectionProbePositions = probes;
                Discoveries = discoveries;
                PassageRadius = radius;
                Tunnels = paths;
                Chambers = rooms;
                Columns = columns;
                if (Vector3.Distance(spawn, exit) < 30) throw new ArgumentException(title + " exit too close");
            }
        }

        static Vector2[] Path(params (float x, float z)[] points) =>
            Array.ConvertAll(points, p => new Vector2(p.x, p.z));

        static LevelSpec[] CreateLevels()
        {
            return new LevelSpec[] {
                new(1, "LimestoneHollows", "The Limestone Hollows", SpawnFeet, -35, new(0,0,46),
                    new(.012f,.015f,.02f), .022f, new(.01f,.012f,.016f),
                    new Vector3[]{new(-24,2.5f,14)},
                    new DiscoverySpec[]{
                        new("CollapsedMinersCamp", "Collapsed Miner's Camp",
                            "A pick still leans against the broken frame. The lantern has been stripped of its wick.",
                            Camp, new(-3.5f, 0, -1.5f), 0, 4.5f),
                        new("SurveyorsTheodolitePost", "Surveyor's Theodolite Post",
                            "The crosshairs line up with a white scar on the opposite wall. Someone circled it twice on the chart.",
                            Survey, new(-35, 0, 19), -90, 4),
                        new("CalcifiedDripstoneOrgan", "Calcified Dripstone Organ",
                            "Water runs down the longest pipe in silence. The short ones sing with every drop.",
                            Organ, new(-24, 0, 14), -120, 5),
                        new("RustedPulleyHoist", "Rusted Pulley Hoist",
                            "The hook hangs just above the lip. The chain is polished for another hundred links.",
                            Hoist, new(35, 0, 19), 90, 4.5f),
                        new("ShatteredSupplyBarrels", "Shattered Supply Barrels",
                            "Salt clings to the broken staves. A crowbar lies where the last hoop gave way.",
                            Barrels, new(0, 0, 24), 0, 3.8f)
                    }, 3.05f, Paths, Rooms,
                    Path((4,-2),(-20,11),(20,21),(-5,36),(5,37))),

                new(2, "SunkenFloodways", "The Sunken Floodways", new(-17,.08f,-4), 12, new(2,0,52),
                    new(.008f,.027f,.032f), .031f, new(.008f,.017f,.019f),
                    new Vector3[]{new(-30,2.5f,13),new(-16,2.5f,29),new(24,2.5f,18)},
                    new DiscoverySpec[]{
                        new("SubterraneanPool", "Subterranean Pool",
                            "Every drop from the ceiling sounds twice. The second echo comes from below the water.",
                            Pool, new(-30, 0, 13), 0, 5),
                        new("SunkenRowboat", "Sunken Rowboat",
                            "The bow points upstream. Silt fills the boat almost to the seats.",
                            Skiff, new(-16, -0.16f, 29), -65, 4.5f),
                        new("FloodedSluiceGate", "Flooded Sluice Gate",
                            "A single pebble holds the wheel fast. Water threads through the teeth of the gate.",
                            Sluice, new(24, -0.17f, 18), 90, 5),
                        new("DrownedBellBuoy", "Drowned Bell Buoy",
                            "A high-water mark cuts across the bell. The clapper still hangs a finger’s breadth above the flood.",
                            Bell, new(-5, -0.16f, 40), -75, 4),
                        new("SubmergedAqueductArches", "Submerged Aqueduct Arches",
                            "A ribbon of lime follows the empty conduit and breaks off in midair.",
                            Aqueduct, new(14, -0.16f, 36), -60, 5)
                    }, 2.85f, new[]{
                        Path((-17,-4),(-15,3),(-17,10),(-23,9),(-30,13)),
                        Path((-17,10),(-10,18),(-15,23),(-13,29),(-5,34),(-2,40)),
                        Path((-17,10),(-8,7),(1,9),(11,6),(16,14),(21,18),(17,26),(17,34),(9,37),(-2,40)),
                        Path((1,9),(4,19),(-4,24),(-13,29)), Path((-2,40),(2,45),(2,52))
                    }, new (Vector2,float,float)[]{
                        (new(-17,-2),5,6),(new(-17,10),6,7),(new(-30,13),5,7.4f),(new(1,9),6,8),
                        (new(-13,29),7,9),(new(21,18),8,10),(new(17,34),6,7),(new(-2,40),7,8)
                    }, Path((-13,8),(4,6),(-10,32),(19,14),(21,34))),

                new(3, "CrystalAbyss", "The Crystal Abyss", new(24,.08f,-3), -25, new(-24,0,51),
                    new(.021f,.013f,.039f), .019f, new(.014f,.01f,.021f),
                    new Vector3[]{new(4,3,20),new(-24,3,39)},
                    new DiscoverySpec[]{
                        new("CrystalGrotto", "The Crystal Grotto",
                            "Purple quartz splits the rock along a pale blue fault. A second glimmer answers from deep inside each shard.",
                            Crystal, new(-19, 0, 14), 117, 5),
                        new("PrismaticGeodeCavity", "Prismatic Geode Cavity",
                            "The black rind split cleanly. Inside, violet teeth crowd around a pocket of cold air.",
                            Geode, new(25, 0, 10), 70, 5),
                        new("ShatteredLensPedestal", "Shattered Lens Pedestal",
                            "A narrow beam crosses the dust. It splits into three where the lens broke.",
                            Lens, new(18, 0, 34), 32, 4.5f),
                        new("CrystallineChimeArch", "Crystalline Chime Arch",
                            "A draught stirs the hanging needles. One clear note follows you down the passage.",
                            Chimes, new(-27, 0, 39), -90, 5),
                        new("MineralAssayBench", "Mineral Assay Bench",
                            "The samples run from pale to dark. The last slot holds only a smear of purple powder.",
                            Assay, new(4, 0, 2), 190, 4)
                    }, 2.12f, new[]{
                        Path((24,-3),(20,4),(22,10),(14,14),(12,19),(4,20)),
                        Path((14,14),(9,10),(4,2)), Path((4,20),(7,28),(13,29),(18,34)),
                        Path((4,20),(-5,17),(-10,21),(-17,16),(-22,23),(-18,30),(-24,39),(-24,51))
                    }, new (Vector2,float,float)[]{
                        (new(24,-3),4,8),(new(22,10),6,12),(new(4,2),5,8),(new(4,20),9,17),
                        (new(18,34),6,11),(new(-17,16),6,14),(new(-24,39),8,16)
                    }, Path((19,8),(8,16),(0,26),(15,35),(-13,14),(-20,42))),

                new(4, "ForgottenCatacombs", "The Forgotten Catacombs", new(-28,.08f,4), 90, new(23,0,48),
                    new(.027f,.019f,.014f), .026f, new(.017f,.013f,.009f),
                    new Vector3[]{new(0,2,24)},
                    new DiscoverySpec[]{
                        new("BonePit", "The Bone Pit",
                            "The ribs rise from the silt like the frames of a ship. Whatever died here was too large for these passages.",
                            Bones, new(-20, 0, 24), 90, 4.5f),
                        new("MineCartAndRails", "Abandoned Mine Cart & Rails",
                            "Ore still fills the hopper. Beyond it the rails vanish beneath a recent slide.",
                            Mine, new(19, 0, 4), 0, 5),
                        new("CollapsedOssuaryNiche", "Collapsed Ossuary Niche",
                            "The shelf fell long ago. Someone set the urns upright again among the bones.",
                            Ossuary, new(-15, 0, 40), -90, 4.5f),
                        new("StoneSarcophagus", "Stone Sarcophagus",
                            "Dust blankets the lid except for a crescent swept clean where it turned.",
                            Tomb, new(3, 0, 24), 90, 4.5f),
                        new("ForgottenSmithyAnvil", "Forgotten Smithy Anvil",
                            "The forge is cold. A pair of tongs still grips the end of an unfinished nail.",
                            Smithy, new(-16, 0, 7), 0, 4)
                    }, 2.62f, new[]{
                        Path((-28,4),(-16,4),(0,4),(19,4)), Path((-16,4),(-21,12),(-17,18),(-17,24),(0,24),(17,24)),
                        Path((0,4),(0,24),(0,40),(-15,40)), Path((11,4),(15,12),(13,17),(17,24),(23,30),(22,37),(23,43),(23,48)),
                        Path((0,40),(8,36),(14,37),(22,37))
                    }, new (Vector2,float,float)[]{
                        (new(-28,4),4,5),(new(-16,4),6,6),(new(19,4),6,6),(new(-17,24),7,7),
                        (new(0,24),7,9),(new(-15,40),6,6),(new(22,37),7,8)
                    }, Path((-13,2),(17,7),(-14,28),(-11,43),(18,35))),

                new(5, "DeepSanctum", "The Deep Sanctum", new(0,.08f,-5), 0, new(0,0,60),
                    new(.017f,.023f,.026f), .017f, new(.012f,.016f,.018f),
                    new Vector3[]{new(0,3,22),new(-25,2.5f,32),new(0,4,46)},
                    new DiscoverySpec[]{
                        new("AncientMonolithShrine", "Ancient Monolith Shrine",
                            "The same hollow diamond marks every pillar. The stone beneath it has been rubbed smooth by hands.",
                            Shrine, new(0, 0, 22), 0, 5.5f),
                        new("FungalHollow", "Fungal Hollow",
                            "Green caps crowd the wet stone. The smallest ones glow in the cracks where no light reaches.",
                            Fungi, new(-21, 0, 10), 54, 4),
                        new("SunkenSundialOrrery", "Sunken Sundial Orrery",
                            "The rings count out the hours of a day. No sunlight has ever reached this floor.",
                            Orrery, new(-25, 0, 32), -90, 4.5f),
                        new("ObsidianSpireAltar", "Obsidian Spire Altar",
                            "The bowls hold flakes of black glass. Each one reflects the spire upside down.",
                            Altar, new(25, 0, 32), 90, 4.5f),
                        new("WatcherStatues", "The Watcher Statues",
                            "Two empty hoods incline toward the hollow in the steps. The stone there is worn to a shine.",
                            Watchers, new(0, 0, 46), 0, 5)
                    }, 3.35f, new[]{
                        Path((0,-5),(0,8),(0,22),(0,35),(0,46),(0,60)),
                        Path((0,5),(-9,9),(-18,10),(-22,19),(-18,26),(-22,32),(-13,40),(0,46)),
                        Path((0,5),(9,8),(18,10),(24,18),(19,26),(22,32),(15,41),(0,46)),
                        Path((-18,10),(-11,19),(0,22),(12,18),(18,10)),
                        Path((-22,32),(-12,29),(0,35),(13,29),(22,32))
                    }, new (Vector2,float,float)[]{
                        (new(0,-3),6,8),(new(-18,10),7,8),(new(18,10),7,11),(new(0,22),10,15),
                        (new(-22,32),8,9),(new(22,32),8,14),(new(0,46),11,18)
                    }, Path((-16,6),(16,6),(-24,36),(26,36),(-7,50),(7,50)))
            };
        }
    }
}
