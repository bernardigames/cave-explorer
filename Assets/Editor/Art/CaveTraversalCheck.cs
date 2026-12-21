using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CaveExplorer.Editor.CaveMeshGenerator;
using Object = UnityEngine.Object;

namespace CaveExplorer.Editor
{
    public static class CaveTraversalCheck
    {
        // One continuous walk per cave. The controller starts only once and backtracks from spurs.
        static (float x, float z)[] Route(int number) => number switch
        {
            1 => new (float,float)[]{(-1,0),(-9,6),(-13,12),(-21,16),(-22,20),(-26,20),(-28,19),(-32,19),
                (-28,19),(-26,20),(-22,20),(-21,16),(-10,19),(0,17),(0,22),(0,17),(11,19),(21,16),
                (22,19),(28,19),(31.5f,19),(28,19),(22,19),(21,16),(17,25),(9,32),(3.6f,36),(3.5f,40),(0,43),(0,44)},
            2 => new (float,float)[]{(-15,3),(-17,10),(-18,7.5f),(-23,9),(-27,12),(-23,9),(-18,7.5f),(-17,10),
                (-10,18),(-15,23),(-13,29),(-4,24),(4,19),(1,9),(11,6),(16,14),(20,18),
                (17,26),(17,34),(9,37),(-2,40),(2,45),(2,50)},
            3 => new (float,float)[]{(20,4),(20.7f,9.5f),(14,14),(9,10),(5,5),(9,10),(14,14),(12,19),(4,20),
                (7,28),(13,29),(16,31),(13,29),(7,28),(4,20),(1,18),(-5,17),(-10,21),(-16,17),(-18.8f,18.7f),
                (-22,23),(-18,30),(-23,39),(-24,49)},
            4 => new (float,float)[]{(-16,4),(-21,12),(-17,18),(-17,24),(-9,24),(-6,24),(0,24),
                (0,4),(11,4),(16,4),(11,4),(0,4),(0,24),(0,40),(-12,40),(0,40),(8,36),(14,37),
                (15.5f,37),(19,37),(22,37),(23,43),(23,46)},
            5 => new (float,float)[]{(0,5),(-9,9),(-18,10),(-22,19),(-18,26),(-22,32),(-18,31),(-12,29),
                (0,35),(3.7f,26),(3.7f,21),(3.7f,17),(0,13),(0,5),(9,8),(18,10),(24,18),(19,26),(22,32),
                (15,41),(9,44),(7,44),(4,44),(3.65f,48),(0,52),(0,58)},
            _ => throw new ArgumentOutOfRangeException(nameof(number))
        };

        static void Require(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }

        static GameObject Place(string path, Vector3 position, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(asset, "Missing " + path);
            var go = Object.Instantiate(asset, position, Quaternion.Euler(0,yaw,0));
            foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
            {
                var m = renderer.sharedMaterial;
                Require(m && m.shader && m.shader.name == "Universal Render Pipeline/Lit" &&
                    m.GetTexture("_BaseMap") && m.GetTexture("_BumpMap") && m.GetTexture("_MetallicGlossMap"),
                    "Invalid PBR material " + path + "/" + renderer.name);
            }
            return go;
        }

        static float CheckShell(GameObject cave)
        {
            // Weld the separate floor, wall and ceiling buffers at exactly equal positions.
            var ids = new Dictionary<Vector3,int>();
            var edges = new Dictionary<(int,int),int>();
            float slope = 0;
            void Count(int a, int b)
            {
                var key = a < b ? (a,b) : (b,a);
                edges.TryGetValue(key,out int n);
                edges[key] = n+1;
            }
            foreach (string part in new[]{"WalkableFloor","LimestoneWalls","Vault"})
            {
                var obj = cave.transform.Find(part);
                var mesh = obj.GetComponent<MeshFilter>().sharedMesh;
                Require(obj.GetComponent<MeshCollider>().sharedMesh == mesh,"Collider mismatch " + part);
                var v = mesh.vertices;
                var t = mesh.triangles;
                var map = new int[v.Length];
                for (int i=0; i<v.Length; i++)
                {
                    if (!ids.TryGetValue(v[i],out int id)) ids.Add(v[i],id = ids.Count);
                    map[i] = id;
                }
                for (int i=0; i<t.Length; i+=3)
                {
                    int a = t[i], b = t[i+1], c = t[i+2];
                    Count(map[a],map[b]); Count(map[b],map[c]); Count(map[c],map[a]);
                    if (part != "WalkableFloor") continue;
                    var normal = Vector3.Cross(v[b]-v[a],v[c]-v[a]);
                    Require(normal.y>0,"Inverted floor triangle");
                    slope = Mathf.Max(slope,Vector3.Angle(normal,Vector3.up));
                }
            }
            int bad = 0;
            foreach (var count in edges.Values) if (count != 2) bad++;
            Require(bad == 0, bad + " open/non-manifold shell edges");
            Require(slope < 30, "Floor slope " + slope);
            return slope;
        }

        static void Walk(LevelSpec level)
        {
            var cave = Place(level.CavePrefabPath,Vector3.zero,0);
            float slope = CheckShell(cave);
            float distance = Vector3.Distance(level.SpawnFeet,level.ExitPosition);
            Require(distance >= 30,"Exit too close");
            foreach (var d in level.Discoveries)
                Place(d.PrefabPath,d.Position,d.Yaw);
            var door = Place(ExitPrefabPath,level.ExitPosition,level.ExitYaw);
            var box = door.GetComponent<BoxCollider>();
            Require(box && box.enabled && !box.isTrigger && door.transform.Find("LockBar") &&
                door.transform.Find("DoorLeaf") && door.transform.Find("UnlockGlowAnchor"), "Door contract");
            var player = new GameObject("Traversal capsule");
            player.transform.position = level.SpawnFeet + Vector3.up*.95f;
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = .35f;
            cc.stepOffset = .45f;
            cc.slopeLimit = 30;
            cc.skinWidth = .04f;
            cc.minMoveDistance = 0;
            Physics.SyncTransforms();
            var reached = new HashSet<string>();
            int moves = 0;
            foreach (var (x,z) in Route(level.LevelNumber))
            {
                for (int step=0; ; step++)
                {
                    var p = player.transform.position;
                    foreach (var d in level.Discoveries)
                        if (Vector3.Distance(d.Position,p) < d.Radius) reached.Add(d.Id);
                    var delta = new Vector3(x-p.x,0,z-p.z);
                    if (delta.magnitude < .1f) break;
                    Require(step < 420 && p.y > .32f, $"Blocked at {p:F3} toward ({x},{z})");
                    cc.Move(.08f*delta.normalized + Vector3.down*.054f);
                    moves++;
                }
            }
            foreach (var d in level.Discoveries) Require(reached.Contains(d.Id),"Missed " + d.Id);
            Require(Vector3.Distance(player.transform.position,level.ExitPosition) < level.ExitDiscoveryRadius,"Missed exit");
            for (int i=0; i<45; i++) cc.Move(door.transform.forward*.08f + Vector3.down*.05f);
            var local = door.transform.InverseTransformPoint(player.transform.position);
            Require(local.z < -.45f && local.z > -.85f, "Sealed door collision failed " + local);
            Debug.Log($"TRAVERSAL PASS {level.SceneName} regular={reached.Count} exit=1 distance={distance:F2}m maxSlope={slope:F2}deg openEdges=0 moves={moves+45} lockedStop={local.z:F2}");
        }

        public static void GenerateAndRun()
        {
            CaveMeshGenerator.GenerateAll();
            Run();
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use -batchmode for isolated traversal");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var captions = new HashSet<string>();
            var meshes = new HashSet<Mesh>();
            int failures = 0;
            Require(Levels.Length == 5,"Expected five levels");
            foreach (var level in Levels)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                Require(level.Discoveries.Length == 5, level.SceneName + " needs exactly five regular sites");
                foreach (var d in level.Discoveries)
                {
                    Require(ids.Add(d.Id),"Duplicate ID " + d.Id);
                    Require(paths.Add(d.PrefabPath),"Duplicate path " + d.PrefabPath);
                    Require(titles.Add(d.Title),"Duplicate title " + d.Title);
                    Require(captions.Add(d.Caption),"Duplicate caption " + d.Caption);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(d.PrefabPath);
                    Require(prefab, "Missing " + d.PrefabPath);
                    var filters = prefab.GetComponentsInChildren<MeshFilter>();
                    Require(filters.Length > 0, "Empty discovery " + d.Id);
                    foreach (var f in filters)
                        Require(f.sharedMesh && f.sharedMesh.vertexCount > 0 && meshes.Add(f.sharedMesh),
                            "Empty or reused discovery mesh " + d.Id + "/" + f.name);
                }
                try { Walk(level); }
                catch (Exception e)
                {
                    failures++;
                    Debug.LogError($"TRAVERSAL FAIL {level.SceneName} {e}");
                }
            }
            Debug.Log($"ROSTER PASS paths={paths.Count} ids={ids.Count} titles={titles.Count} captions={captions.Count} meshes={meshes.Count}");
            Require(failures == 0, failures + " traversal failures");
        }
    }
}
