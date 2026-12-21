using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Object = UnityEngine.Object;

namespace CaveExplorer.Editor
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static partial class CaveMeshGenerator
    {
        public const string Prefabs = CaveArtGenerator.Root + "/Prefabs/";
        public static readonly Vector3 SpawnFeet = new(1, .08f, -4);
        // Each path is a sweep of a disc along a bent centreline. Positive field = interior.
        static readonly Vector2[][] Paths = {
            new Vector2[]{new(0,0),new(-9,6),new(-13,12),new(-21,16)},
            new Vector2[]{new(0,0),new(10,5),new(14,12),new(21,16)},
            new Vector2[]{new(-21,16),new(-17,26),new(-9,30),new(0,38)},
            new Vector2[]{new(21,16),new(17,25),new(9,32),new(0,38)},
            new Vector2[]{new(-21,16),new(-10,19),new(0,17),new(11,19),new(21,16)},
            new Vector2[]{new(0,17),new(0,24)},
            new Vector2[]{new(-21,16),new(-28,19),new(-35,19)},
            new Vector2[]{new(21,16),new(28,19),new(38,19)},
            Path((0,38),(0,46))
        };
        static readonly (Vector2 center, float radius, float height)[] Rooms = {
            (new(0,0),7,6.8f),(new(-21,16),8,9),(new(21,16),8,8.4f),(new(0,38),8,9.4f),
            (new(0,24),4,5.3f),(new(-35,19),4.6f,5.6f),(new(35,19),4.2f,5)
        };
        public static readonly LevelSpec[] Levels = CreateLevels();
        // Retain the original Level 1 views for legacy editor tools.
        public static readonly (string prefab, Vector3 position, float radius)[] Sites =
            Array.ConvertAll(Levels[0].Discoveries, s => (s.Id, s.Position, s.Radius));
        public static readonly (string title, string description)[] Captions =
            Array.ConvertAll(Levels[0].Discoveries, s => (s.Title, s.Caption));
        static System.Random random;
        static float R(float a, float b) => Lerp(a, b, (float)random.NextDouble());
        static Vector3 P(float x, float y, float z) => new(x, y, z);
        static readonly Vector3 Up = Vector3.up, Right = Vector3.right, Fwd = Vector3.forward;
        static float Noise(float x, float z, float scale) => 2 * PerlinNoise(121 + x * scale, 97 + z * scale) - 1;
        static float TunnelDistance(LevelSpec level, Vector2 p)
        {
            float d = float.PositiveInfinity;
            foreach (var path in level.Tunnels)
                for (int j = 1; j < path.Length; j++)
                {
                    Vector2 a = path[j - 1], dir = path[j] - a;
                    float t = Clamp01(Vector2.Dot(p - a, dir) / dir.sqrMagnitude);
                    d = Min(d, (p - a - t * dir).magnitude);
                }
            return d;
        }

        static float Field(LevelSpec level, Vector2 p)
        {
            float d = level.PassageRadius - TunnelDistance(level,p);
            foreach (var room in level.Chambers) d = Max(d, room.radius - (p - room.center).magnitude);
            d += .58f * Noise(p.x, p.y, .17f) + .26f * Noise(p.x, p.y, .53f);
            // Stop the shell behind the arch. Keep its face clear of the back wall's relief.
            return Min(d, level.ExitPosition.z + .72f - p.y);
        }

        static float Ground(LevelSpec level, Vector2 p)
        {
            float fade = SmoothStep(0, 1, (Vector2.Distance(p, XZ(level.ExitPosition)) - 3) / 2);
            float bed = 0;
            foreach (var site in level.Discoveries)
            {
                float r = Vector2.Distance(p, new Vector2(site.Position.x, site.Position.z));
                if (site.IsPool)
                {
                    float basin = Vector2.Scale(p - XZ(site.Position), new Vector2(.83f, 1)).magnitude;
                    bed = -.29f * SmoothStep(0, 1, (2.45f - basin) / 1.4f);
                }
                if (site.IsHoist)
                    bed = -.32f * SmoothStep(0, 1, (1.14f - r) / 1.07f);
                fade = Min(fade, SmoothStep(0, 1, (r - 3.6f) / 1.8f));
            }
            fade = Min(fade, SmoothStep(0, 1, (p.magnitude - 4) / 2));
            if (level.LevelNumber != 1)
                fade = Min(fade, SmoothStep(0, 1, (Vector2.Distance(p, XZ(level.SpawnFeet)) - 2) / 2));
            if (level.LevelNumber == 2)
            {
                float depth = ChannelDepth(p);
                bed -= depth;
                fade *= .55f * Clamp01(1 - depth * 5);
            }
            return fade * (.24f * Noise(p.x, p.y, .083f) + .068f * Noise(p.x, p.y, .37f) + .025f * Noise(p.x, p.y, .96f))
                + bed;
        }
        static float Vault(LevelSpec level, Vector2 p, float depth)
        {
            float top = level.LevelNumber == 3 ? 8.5f : 4.7f;
            foreach (var room in level.Chambers)
            {
                float t = (p - room.center).magnitude / room.radius;
                top = Max(top, Lerp(room.height, 4.55f, t * t));
            }
            float rock = .52f * Noise(p.x, p.y, .29f) + .29f * Noise(p.x, p.y, .81f) + .14f * Noise(p.x, p.y, 1.73f);
            return Lerp(level.LevelNumber == 3 ? 7.25f : 4.08f, top, Sqrt(Clamp01(depth / 2.4f))) + rock * .7f;
        }

        class Geometry
        {
            internal readonly List<Vector3> v = new();
            internal readonly List<Vector2> uv = new();
            internal readonly List<int> tri = new();
            internal int Add(Vector3 p, Vector2 tex)
            {
                v.Add(p); uv.Add(tex); return v.Count - 1;
            }
            internal void Face(int a, int b, int c)
            {
                tri.Add(a); tri.Add(b); tri.Add(c);
            }
            internal void Quad(int a, int b, int c, int d)
            {
                Face(a, b, c); Face(a, c, d);
            }
            internal void Facet()
            {
                var positions = v.ToArray();
                var coords = uv.ToArray();
                v.Clear(); uv.Clear();
                for (int i = 0; i < tri.Count; i++) tri[i] = Add(positions[tri[i]], coords[tri[i]]);
            }
            internal Mesh Save(string name)
            {
                string path = CaveArtGenerator.Root + "/Meshes/" + name + ".asset";
                var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!m) { m = new Mesh { name = name }; AssetDatabase.CreateAsset(m, path); }
                m.Clear();
                m.indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
                m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                EditorUtility.SetDirty(m);
                return m;
            }
        }

        static void Part(GameObject parent, string name, Geometry geo, int material, bool collide = false, bool facet = false,
            string variant = null, Color? tint = null)
        {
            if (facet) geo.Facet();
            var mesh = geo.Save(parent.name + "_" + name);
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            string path = CaveArtGenerator.Root + "/Materials/" + CaveArtGenerator.Names[material] + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) throw new InvalidOperationException("Missing " + path);
            if (variant != null)
            {
                string variantPath = CaveArtGenerator.Root + "/Materials/" + variant + ".mat";
                var copy = AssetDatabase.LoadAssetAtPath<Material>(variantPath);
                if (!copy)
                {
                    copy = new Material(mat);
                    AssetDatabase.CreateAsset(copy,variantPath);
                }
                copy.CopyPropertiesFromMaterial(mat);
                copy.SetColor("_BaseColor",tint ?? Color.white);
                EditorUtility.SetDirty(copy);
                mat = copy;
            }
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            if (material == 4 || material == 7) renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (collide) child.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void Shell(GameObject root, LevelSpec level)
        {
            var floor = new Geometry();
            var ceiling = new Geometry();
            var wall = new Geometry();
            // Clip each grid triangle once, sharing identical intersection indices across neighbours.
            const int W = 353, H = 301;
            var pos = new Vector2[W * H];
            var value = new float[W * H];
            var indices = new Dictionary<(int, int), int>();
            var border = new SortedDictionary<int, int>();
            for (int i = 0; i < pos.Length; i++)
            {
                pos[i] = new Vector2(i % W - 176, i / W - 44) * .25f;
                float d = Field(level, pos[i]);
                value[i] = Sign(d) * Max(.035f, Abs(d));
            }
            int Vertex(int a, int b)
            {
                if (a > b) (a, b) = (b, a);
                if (indices.TryGetValue((a, b), out int index)) return index;
                var p = a == b ? pos[a] : Vector2.Lerp(pos[a], pos[b], value[a] / (value[a] - value[b]));
                index = floor.Add(P(p.x, Ground(level, p), p.y), p / 2.6f);
                ceiling.Add(P(p.x, Vault(level, p, a == b ? value[a] : 0), p.y), p / 3.7f);
                indices.Add((a, b), index);
                return index;
            }
            int[] poly = new int[4], corners = new int[3];
            void Clip(int a, int b, int c)
            {
                corners[0] = a; corners[1] = b; corners[2] = c;
                int count = 0, exit = -1, enter = -1;
                for (int i = 0; i < 3; i++)
                {
                    int j = corners[i], k = corners[(i + 1) % 3];
                    bool inside = value[j] > 0;
                    if (inside) poly[count++] = Vertex(j, j);
                    if (inside == (value[k] > 0)) continue;
                    int t = Vertex(j, k);
                    poly[count++] = t;
                    if (inside) exit = t; else enter = t;
                }
                if (exit >= 0) border.Add(exit, enter);
                for (int i = 2; i < count; i++)
                {
                    floor.Face(poly[0], poly[i - 1], poly[i]);
                    ceiling.Face(poly[0], poly[i], poly[i - 1]);
                }
            }
            for (int y = 0; y < H - 1; y++)
                for (int x = 0; x < W - 1; x++)
                {
                    int i = x + y * W;
                    Clip(i, i + W, i + 1); Clip(i + 1, i + W, i + W + 1);
                }

            // Trace all boundary loops, including rock islands. The end rows share exact shell positions.
            while (border.Count > 0)
            {
                int first = 0;
                foreach (var key in border.Keys) { first = key; break; }
                int current = first, previous = -1;
                float length = 0;
                const int bands = 18;
                while (true)
                {
                    Vector3 a = floor.v[current], b = ceiling.v[current];
                    int start = wall.v.Count;
                    for (int j = 0; j <= bands; j++)
                    {
                        float t = j / (float)bands;
                        Vector3 p = j == bands ? b : Vector3.Lerp(a, b, t);
                        if (j > 0 && j < bands)
                        {
                            float s = p.y + .19f * Noise(a.x, a.z, .31f);
                            float f = Sin(PI * t);
                            p.x += f * (.36f * Noise(a.x + s, a.z - s, .65f) + .095f * Sin(8 * s));
                            p.z += f * (.36f * Noise(a.x - s, a.z + s, .72f) + .09f * Cos(7 * s));
                        }
                        wall.Add(p, new Vector2(length, p.y) / 3.6f);
                        int v = start + j;
                        if (previous >= 0 && j > 0) wall.Quad(previous + j - 1, previous + j, v, v - 1);
                    }
                    if (previous >= 0 && current == first) break;
                    int next = border[current];
                    length += Vector3.Distance(a, floor.v[next]);
                    border.Remove(current);
                    previous = start;
                    current = next;
                }
            }
            if (level.LevelNumber == 2) Floodwater(root, floor);
            Part(root, "WalkableFloor", floor, 1, true);
            Part(root, "LimestoneWalls", wall, 0, true);
            Part(root, "Vault", ceiling, 0, true);
        }


        // Loft along a local Y axis. Rings carry physical elevations and radii.
        static void Loft(Geometry g, Vector3 origin, Quaternion q, int sides, (float y, float r)[] rings,
                         float rough = 0, float stretch = 1, bool timber = false)
        {
            int start = g.v.Count;
            float seed = R(1, 100), radius = 0;
            foreach (var ring in rings) radius = Max(radius, ring.r);
            for (int j = 0; j < rings.Length; j++)
            {
                var (y, r) = rings[j];
                float perimeter = 0;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = (i % sides) * PI * 2 / sides;
                    float x = Cos(angle), z = Sin(angle);
                    if (timber)
                    {
                        const float b = .79f;
                        (x, z) = (i % 8) switch
                        {
                            0 => (1f, b),
                            1 => (b, 1f),
                            2 => (-b, 1f),
                            3 => (-1f, b),
                            4 => (-1f, -b),
                            5 => (-b, -1f),
                            6 => (b, -1f),
                            _ => (1f, -b)
                        };
                    }
                    float ripple = rough * (.55f * Sin(3 * angle + seed) + .33f * Cos(5 * angle + y + seed)
                                       + Noise(2 * x + y + seed, 2 * z - y, .81f));
                    float w = r * (1 + ripple);
                    var p = P(w * x + rough * r * Sin(y + seed) * .43f, y + rough * r * .34f * Sin(4 * angle + seed), w * z * stretch);
                    Vector3 point = origin + q * p;
                    if (timber && i > 0) perimeter += Vector3.Distance(point, g.v[g.v.Count - 1]);
                    float u = timber ? perimeter : (float)i / sides * Max(.3f, 6 * radius);
                    g.Add(point, new Vector2(u, y));
                    int v = g.v.Count - 1;
                    if (i > 0 && j > 0) g.Quad(v - sides - 2, v - 1, v, v - sides - 1);
                }
            }
            // Split cap edges to keep the cut ends flat and UV mapped.
            for (int end = 0; end <= 1; end++)
            {
                int row = end * (rings.Length - 1);
                int center = g.Add(origin + q * (Up * rings[row].y), Vector2.zero);
                for (int i = 0; i <= sides; i++)
                {
                    Vector3 point = g.v[start + row * (sides + 1) + i];
                    Vector3 local = Quaternion.Inverse(q) * (point - origin);
                    int v = g.Add(point, new Vector2(local.x, local.z));
                    if (i > 0)
                    {
                        if (end == 0) g.Face(center, v - 1, v);
                        else g.Face(center, v, v - 1);
                    }
                }
            }
        }
        static void Rod(Geometry g, Vector3 a, Vector3 b, float radius, int sides = 10, float taper = 1)
        {
            Loft(g, a, Quaternion.FromToRotation(Up, b - a), sides, new[] { (0f, radius), ((b - a).magnitude, radius * taper) });
        }
        static void Beam(Geometry g, Vector3 center, Vector3 size, float yaw = 0, float roll = 0, float pitch = 0)
        {
            Quaternion q = Quaternion.Euler(pitch, yaw, roll);
            Loft(g, center, q, 8, new[] { (-size.y * .5f, size.x * .5f), (size.y * .5f, size.x * .5f) }, 0, size.z / size.x, true);
        }
        static void Boulder(Geometry g, Vector3 p, float r, float h)
        {
            Loft(g, p, Quaternion.Euler(R(-12, 12), R(0, 360), R(-12, 12)), random.Next(6, 11),
                new[] { (-h * .32f, r * .66f), (h * .13f, r), (h * .68f, r * R(.65f, 1)), (h, r * R(.22f, .55f)) },
                R(.14f, .31f), R(.62f, 1.22f));
        }
        static void Dripstone(Geometry g, Vector3 p, float r, float h, bool inverted)
        {
            var profile = new (float, float)[10];
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                profile[i] = (h * t - .11f, r * (.026f + Pow(1 - t, R(1.2f, 2.2f)) * (1 + .076f * Sin(t * 27))));
            }
            Loft(g, p, Quaternion.Euler(inverted ? 180 : 0, R(0, 360), R(-7, 7)), 13, profile, .17f);
        }

        static void Formations(GameObject root, LevelSpec level)
        {
            var hangs = new Geometry();
            var rocks = new Geometry();
            var shingle = new Geometry();
            var columns = new Geometry();
            for (int i = 0; i < 3900; i++)
            {
                var p = new Vector2(R(-40, 40), R(-7, level.LevelNumber == 1 ? 44 : level.ExitPosition.z));
                float d = Field(level, p);
                if (d < .24f || Vector2.Distance(p, XZ(level.ExitPosition)) < 3) continue;
                float top = Vault(level, p, d);
                if (d > 1 && top > 5.1f && R(0, 1) < .19f)
                {
                    int count = random.Next(2, 7);
                    for (int j = 0; j < count; j++)
                    {
                        var a = p + new Vector2(R(-.6f, .6f), R(-.6f, .6f));
                        float depth = Field(level, a);
                        if (depth < .8f) continue;
                        float y = Vault(level, a, depth);
                        float h = Min(y - 3.6f, R(.65f, 2.8f));
                        if (h > .45f) Dripstone(hangs, P(a.x, y + .18f, a.y), h * R(.09f, .2f), h, true);
                    }
                }
                bool clear = true;
                foreach (var site in level.Discoveries)
                    if (Vector2.Distance(p, new Vector2(site.Position.x, site.Position.z)) < 3.9f) clear = false;
                if (!clear || d > 1.05f) continue;
                if (level.LevelNumber == 3 && TunnelDistance(level,p) < 1.62f) continue;
                Vector3 basePos = P(p.x, Ground(level, p) - .06f, p.y);
                float width = Min(.83f, 1.24f - d);
                if (width > .34f && R(0, 1) < .55f)
                {
                    if (R(0, 1) < .4f) Dripstone(rocks, basePos, width * .66f, R(.67f, 2.55f), false);
                    else Boulder(rocks, basePos, width, R(.4f, 1.37f));
                }
                for (int j = 0; j < 3; j++)
                {
                    float r = R(.055f, .23f);
                    var at = p + new Vector2(R(-.5f, .5f), R(-.5f, .5f));
                    Boulder(shingle, P(at.x, Ground(level, at) - .012f, at.y), r, r * R(.45f, 1.15f));
                }
            }
            foreach (var p in level.Columns)
            {
                float h = Vault(level, p, Field(level, p)) + .7f;
                float w = R(.67f, 1.12f);
                Loft(columns, P(p.x, -.3f, p.y), Quaternion.identity, 19, new[]{(0f,1.55f*w),(.8f,w),(h*.31f,.69f*w),
                    (h*.53f,.58f*w),(h*.73f,.82f*w),(h-.83f,1.25f*w),(h,1.87f*w)}, .23f);
            }
            Part(root, "CalciteDraperies", hangs, 0, true);
            Part(root, "StalagmitesAndTalus", rocks, 0, true, true);
            Part(root, "Shingle", shingle, 1, false, true);
            Part(root, "FlowstoneColumns", columns, 0, true);
        }

        static void Torch(GameObject root, bool wall)
        {
            var wood = new Geometry();
            var iron = new Geometry();
            var coals = new Geometry();
            var basePos = wall ? P(0, -.21f, .147f) : Vector3.zero;
            Quaternion q = Quaternion.Euler(wall ? 30 : 0, 0, 0);
            float h = wall ? .82f : 1.45f;
            Vector3 T(float y, float x = 0, float z = 0) => basePos + q * P(x, y, z);
            if (wall)
            {
                Beam(iron, P(0, 0, .026f), P(.205f, .41f, .052f));
                foreach (float y in new[] { -.145f, .145f })
                    foreach (float x in new[] { -.063f, .063f }) Rod(iron, P(x, y, .047f), P(x, y, .069f), .016f, 6);
                Rod(iron, P(0, -.13f, .04f), T(.32f), .032f, 8);
                Rod(iron, P(0, .07f, .04f), T(.32f), .036f, 8);
                Rod(iron, T(.26f), T(.38f), .063f, 12);
            }
            Loft(wood, basePos, q, 14, new[] { (0f, .034f), (.15f, .048f), (h * .71f, .041f), (h, .055f) }, .065f);
            foreach (float y in new[] { .055f, h - .19f, h - .085f })
                Rod(iron, T(y), T(y + .041f), .056f, 16);
            Loft(iron, T(h - .09f), q, 16, new[] { (0f, .061f), (.055f, .097f), (.12f, .116f) });
            for (int i = 0; i < 9; i++)
            {
                float a = 2 * PI * i / 9, b = 2 * PI * (i + 1) / 9;
                Vector3 Rail(float t, float r, float y) => T(y, r * Cos(t), r * Sin(t));
                Rod(iron, Rail(a, .101f, h), Rail(a, .157f, h + .213f), .012f, 6);
                Rod(iron, Rail(a, .154f, h + .193f), Rail(b, .154f, h + .193f), .014f, 7);
            }
            Loft(coals, T(h), q, 13, new[] { (0f, .086f), (.152f, .118f), (.205f, .072f) }, .12f);
            for (int i = 0; i < 12; i++)
                Boulder(coals, T(h + .172f, R(-.067f, .067f), R(-.064f, .064f)), R(.022f, .048f), R(.034f, .075f));
            Part(root, "SplitOak", wood, 2);
            Part(root, "WroughtCage", iron, 3, false, true);
            Part(root, "HotCoals", coals, 9, false, true);
            // The torch's own point light sits inside the cage/coals; letting these meshes cast
            // shadows projects giant wagon-wheel shadows across the cave. Rocks keep their shadows.
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (string name in new[] { "LightAnchor", "FlameAnchor" })
            {
                var anchor = new GameObject(name).transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = T(h + .205f) + Up * (name == "LightAnchor" ? .043f : 0);
            }
        }


        static void Camp(GameObject root)
        {
            var wood = new Geometry();
            var iron = new Geometry();
            var debris = new Geometry();
            Beam(wood, P(-1.3f, 1.37f, 1.08f), P(.23f, 2.88f, .24f), 0, 6);
            Beam(wood, P(.86f, .68f, 1.14f), P(.24f, 1.69f, .23f), 0, -29);
            Beam(wood, P(.01f, 2.02f, 1.1f), P(.28f, 3.97f, .25f), 0, 64);
            Beam(wood, P(-.91f, 2.09f, 1.1f), P(.16f, 1.19f, .18f), 0, -46);
            for (int i = 0; i < 13; i++)
                Beam(debris, P(R(-1.5f, 1.55f), R(.021f, .06f), R(-1.75f, .65f)), P(.15f, R(.56f, 1.8f), .06f), R(-60, 60), 0, 90);
            void Crate(Vector3 p)
            {
                for (int i = -2; i <= 2; i++)
                {
                    float u = .156f * i;
                    Beam(wood, p + P(u, .389f, 0), P(.15f, .75f, .052f), 0, 0, 90);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Beam(wood, p + P(u, 0, s * .365f), P(.15f, .74f, .05f));
                        Beam(wood, p + P(s * .365f, 0, u), P(.15f, .74f, .05f), 90);
                    }
                }
                foreach (int s in new[] { -1, 1 })
                {
                    Beam(wood, p + P(0, 0, .411f * s), P(.09f, .91f, .04f), 0, 44);
                    foreach (int t in new[] { -1, 1 })
                    {
                        Beam(wood, p + P(0, .311f * t, .412f * s), P(.09f, .84f, .041f), 0, 90);
                        Beam(wood, p + P(.412f * s, .311f * t, 0), P(.09f, .84f, .041f), 90, 90);
                        Beam(iron, p + P(.331f * t, 0, .441f * s), P(.046f, .812f, .023f));
                        foreach (float y in new[] { -.31f, .31f })
                            Rod(iron, p + P(.331f * t, y, .45f * s), p + P(.331f * t, y, .464f * s), .014f, 7);
                    }
                }
            }
            Crate(P(-.83f, .392f, -.27f));
            Crate(P(-1.78f, .392f, -.11f));
            Crate(P(-1.41f, 1.212f, -.17f));
            // Hurricane lantern with a wire bail, chimney and empty glass guard.
            Vector3 l = P(-.61f, .81f, -.29f);
            Loft(iron, l, Quaternion.identity, 16, new[] { (0f, .118f), (.045f, .126f), (.093f, .072f) });
            Loft(iron, l, Quaternion.identity, 16, new[] { (.302f, .117f), (.35f, .073f), (.411f, .052f) });
            for (int i = 0; i < 8; i++)
            {
                Vector3 u = P(.096f * Cos(i * PI / 4), 0, .096f * Sin(i * PI / 4));
                Rod(iron, l + u + Up * .06f, l + u + Up * .32f, .006f);
                Vector3 Handle(int n) => l + P(.146f * Cos(n * PI / 8), .34f + .19f * Sin(n * PI / 8), 0);
                Rod(iron, Handle(i), Handle(i + 1), .008f);
            }
            var head = P(.69f, 1.046f, .32f);
            Rod(wood, P(.28f, 0, -.51f), head + Up * .07f, .039f);
            Loft(iron, head, Quaternion.Euler(0, -15, 88), 8, new[] { (-.43f, .009f), (-.2f, .048f), (0f, .075f), (.21f, .041f), (.28f, .043f) }, 0, .72f);
            Rod(iron, head + P(.4f, 0, .1f), head + P(.54f, -.11f, .13f), .018f, 6, .09f);
            Part(root, "PitPropsAndPackingCases", wood, 2, true, true);
            Part(root, "LanternPickAndStraps", iron, 3, false, true);
            Part(root, "SplinteredBoards", debris, 2, false, true);
        }

        static void Crystal(GameObject root)
        {
            var rock = new Geometry();
            var prisms = new Geometry();
            foreach (var p in new[] { P(0, 0, .6f), P(-1.72f, 0, 1.33f), P(.8f, 0, -1.36f), P(-1.41f, 0, -.95f) })
            {
                Boulder(rock, p, .88f, .44f);
                for (int i = 0; i < 16; i++)
                {
                    float a = R(0, 360), offset = R(.01f, .72f);
                    var rot = Quaternion.Euler(0, a, 0);
                    float h = R(1.55f, 3.33f) * (1 - offset);
                    float r = h * R(.071f, .15f);
                    Loft(prisms, p + rot * (Fwd * offset) + Up * .09f, rot * Quaternion.Euler(56 * offset, 0, 0), 6,
                        new[] { (0f, r * .87f), (h * .72f, r), (h * .81f, r * .9f), (h, r * .025f) }, .042f);
                }
            }
            Part(root, "Vug", rock, 0, true, true);
            Part(root, "TwinnedQuartz", prisms, 4, true, true);
        }

        static void Pool(GameObject root)
        {
            // Fit the hanging straws to the vault at the pool's actual position.
            var level = Array.Find(Levels, l => Array.Exists(l.Discoveries, d => d.IsPool));
            var center = XZ(Array.Find(level.Discoveries, d => d.IsPool).Position);
            var water = new Geometry();
            var rim = new Geometry();
            var drops = new Geometry();
            water.Add(P(0, -.067f, 0), Vector2.zero);
            for (int i = 0; i <= 88; i++)
            {
                float a = (i % 88) * PI / 44;
                var p = P(3.02f * Cos(a), -.067f, 2.51f * Sin(a));
                int v = water.Add(p, new Vector2(p.x, p.z) * .35f);
                if (i > 0) water.Face(0, v, v - 1);
                if (i % 2 == 1 && R(0, 1) < .88f)
                {
                    float r = R(.12f, .43f);
                    Boulder(rim, p * .94f, r, r * R(.55f, 1.52f));
                }
                if (i % 4 == 0)
                {
                    Vector2 world = center + XZ(p) * .69f;
                    float top = Vault(level, world, Field(level, world)) + .23f;
                    float h = Min(top - 3.5f, R(1.35f, 3.5f));
                    Dripstone(drops, P(p.x * .69f, top, p.z * .69f), R(.16f, .43f), h, true);
                }
            }
            Part(root, "BlackWater", water, 7);
            Part(root, "Travertine", rim, 0, false, true);
            Part(root, "SodaStraws", drops, 0, true);
        }

        static void Shrine(GameObject root)
        {
            var basalt = new Geometry();
            var tracery = new Geometry();
            var rubble = new Geometry();
            void Pillar(Vector3 p, float h, float r)
            {
                Loft(basalt, p, Quaternion.Euler(0, 22.5f, 0), 8,
                    new[]{(-.08f,r*1.43f),(.19f,r*1.44f),(.31f,r*1.13f),(.44f,r),
                        (.51f,r*.92f),(h-.48f,r*.79f),(h-.36f,r*.93f),(h-.22f,r*.95f),(h,r*.71f)}, .043f);
                for (int j = 0; j < 3; j++)
                    Loft(tracery, p + Up * (.52f + .08f * j), Quaternion.Euler(0, 22.5f, 0), 8, new[] { (0f, .96f * r), (.041f, .96f * r) });
                // Nested diamond relief and vertical sight line face the south approach.
                for (int j = 0; j < 3; j++)
                {
                    float w = (.64f - .17f * j) * r;
                    Vector3 C(int i) => p + P(w * Sin(i * PI / 2), h * .59f + 1.56f * w * Cos(i * PI / 2), -.815f * r);
                    for (int i = 0; i < 4; i++) Rod(tracery, C(i), C(i + 1), .026f, 5);
                }
                Rod(tracery, p + P(0, .78f, -.85f * r), p + P(0, h - .5f, -.774f * r), .022f, 5);
            }
            Pillar(P(0, 0, .49f), 4.6f, .89f);
            foreach (float x in new[] { -2.3f, 2.3f })
            {
                Pillar(P(x, 0, .66f), R(2.7f, 3.5f), .46f);
                Pillar(P(x * .91f, 0, -1.82f), x < 0 ? 1.73f : 2.89f, .39f);
            }
            Beam(basalt, P(0, .34f, -1.27f), P(1.37f, .68f, .76f));
            Beam(basalt, P(0, .75f, -1.27f), P(1.85f, .18f, .98f));
            for (int i = 0; i < 31; i++)
                Boulder(rubble, P(R(-2.8f, 2.8f), -.042f, R(-2.6f, 1.5f)), R(.11f, .32f), R(.08f, .26f));
            Part(root, "GateOfFive", basalt, 5, true, true);
            Part(root, "IncisedSeal", tracery, 0, false, true);
            Part(root, "Spalls", rubble, 5, false, true);
        }

        static void Fungi(GameObject root)
        {
            var stems = new Geometry();
            var caps = new Geometry();
            var beds = new Geometry();
            for (int j = 0; j < 9; j++)
            {
                Vector3 p = P(R(-2.1f, 2.1f), 0, R(-1.25f, 1.8f));
                Boulder(beds, p, .52f, .19f);
                for (int i = 0; i < 10; i++)
                {
                    var a = p + P(R(-.59f, .59f), .01f, R(-.56f, .56f));
                    float h = R(.17f, .74f), w = h * R(.25f, .49f);
                    Quaternion q = Quaternion.Euler(R(-18, 18), R(0, 360), R(-15, 15));
                    Loft(stems, a, q, 9, new[] { (-.06f, w * .34f), (h * .23f, w * .19f), (h * .76f, w * .12f), (h, w * .21f) }, .09f);
                    Loft(caps, a + q * (Up * h), q, 17, new[]{(-w*.12f,w*.24f),(0f,w),(.23f*w,w*.86f),
                        (.47f*w,w*.56f),(.57f*w,.24f*w)}, .068f);
                    for (int k = 0; k < 12; k++)
                    {
                        float angle = k * PI / 6;
                        Rod(stems, a + q * P(0, h - .13f * w, 0), a + q * P(.91f * w * Cos(angle), h - .018f * w, .91f * w * Sin(angle)), .021f * w, 4);
                    }
                }
            }
            Part(root, "Mycelium", beds, 0, false, true);
            Part(root, "StipesAndGills", stems, 6);
            Part(root, "GhostCaps", caps, 8);
        }

        static void Bones(GameObject root)
        {
            var bone = new Geometry();
            var ground = new Geometry();
            for (int i = 0; i < 16; i++)
            {
                float x = (i - 7.5f) * .31f;
                float y = .094f + .15f * Cos(x);
                Vector3 p = P(x, y, .18f * Sin(x * 1.3f));
                Loft(bone, p, Quaternion.Euler(0, 0, 90), 9, new[] { (-.16f, .17f), (-.09f, .13f), (.1f, .114f), (.16f, .18f) }, .11f);
                Rod(bone, p, p + P(-.09f, .29f, 0), .092f, 8, .28f);
                if (i < 2 || i > 13) continue;
                foreach (float side in new[] { -1f, 1f })
                {
                    float w = 1.04f + .33f * Cos(x * 1.4f);
                    int n = (i == 5 || i == 11) && side < 0 ? 5 : random.Next(8, 12);
                    Vector3 Rib(int j)
                    {
                        float t = j * .235f;
                        return p + P(-.24f * t, w * (1 - Cos(t)) * .79f, side * w * Sin(t));
                    }
                    // Sweep a continuous oval cross section so the ribs taper without joint seams.
                    int first = bone.v.Count;
                    for (int j = 0; j <= n; j++)
                    {
                        Vector3 tangent = (Rib(j + 1) - Rib(j - 1)).normalized;
                        Vector3 radial = Vector3.Cross(Right, tangent).normalized;
                        Vector3 lateral = Vector3.Cross(tangent, radial);
                        float r = .089f - .0046f * j;
                        for (int k = 0; k <= 10; k++)
                        {
                            float a = k % 10 * PI / 5;
                            var point = Rib(j) + r * (lateral * Cos(a) + radial * Sin(a) * .78f);
                            int v = bone.Add(point, new Vector2(k * .046f, j * .23f));
                            if (j > 0 && k > 0) bone.Quad(v - 12, v - 1, v, v - 11);
                        }
                    }
                    for (int k = 1; k < 9; k++)
                    {
                        bone.Face(first, first + k, first + k + 1);
                        int end = first + n * 11;
                        bone.Face(end, end + k + 1, end + k);
                    }
                }
            }
            for (int i = 0; i < 13; i++)
            {
                Vector3 p = P(R(-2.3f, 2.3f), .011f, R(-1.7f, 1.78f));
                Loft(bone, p, Quaternion.Euler(87, R(0, 360), 0), 9,
                    new[] { (0f, .105f), (.14f, .056f), (.56f, .046f), (.68f, .104f), (.77f, .079f) }, .14f);
                Boulder(ground, p + Right * .34f, .47f, .126f);
            }
            Part(root, "Leviathan", bone, 6, true);
            Part(root, "Silt", ground, 1);
        }

        static void Mine(GameObject root)
        {
            var ties = new Geometry();
            var steel = new Geometry();
            var cart = new Geometry();
            var slide = new Geometry();
            var ore = new Geometry();
            for (int i = 0; i < 21; i++) Beam(ties, P(-4.9f + i * .45f, .026f, 0), P(.18f, .135f, 1.74f), R(-3, 3));
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * .54f;
                foreach (float y in new[] { .11f, .208f })
                    Beam(steel, P(-.37f, y, z), P(9.45f, .035f, .11f));
                Beam(steel, P(-.37f, .16f, z), P(9.45f, .088f, .044f));
                for (int i = 0; i < 19; i++)
                    Rod(steel, P(-4.9f + i * .45f, .084f, z + .086f * s), P(-4.9f + i * .45f, .15f, z + .086f * s), .026f, 6);
                foreach (float x in new[] { -.65f, .65f })
                {
                    Loft(cart, P(x, .466f, z), Quaternion.Euler(s * 90, 0, 0), 22,
                        new[] { (-.084f, .265f), (-.057f, .265f), (-.05f, .241f), (.065f, .241f), (.079f, .186f), (.098f, .094f), (.14f, .075f) });
                    Rod(cart, P(x, .466f, 0), P(x, .466f, z), .063f, 12);
                }
                Beam(cart, P(0, 1.103f, .594f * s), P(1.99f, .91f, .057f), 0, 0, s * 12);
                Beam(cart, P(s * .95f, 1.103f, 0), P(.06f, .91f, 1.35f), 0, -s * 12);
                Beam(cart, P(0, 1.55f, .684f * s), P(2.17f, .088f, .106f));
                Beam(cart, P(s * 1.04f, 1.55f, 0), P(.107f, .088f, 1.37f));
                foreach (float x in new[] { -.84f, 0, .84f })
                {
                    Beam(cart, P(x, 1.1f, .636f * s), P(.068f, .92f, .046f), 0, 0, s * 12);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = P(x, .78f + i * .21f, s * (.582f + .045f * i));
                        Rod(cart, p, p + Fwd * s * .04f, .023f, 8);
                    }
                }
            }
            Beam(cart, P(0, .627f, 0), P(1.98f, .17f, 1.03f));
            Beam(cart, P(0, 1.34f, 0), P(1.83f, .097f, 1.16f));
            for (int i = 0; i < 52; i++) Boulder(ore, P(R(-.84f, .84f), 1.42f, R(-.49f, .49f)), R(.12f, .29f), R(.13f, .33f));
            for (int i = 0; i < 68; i++)
            {
                float x = 2.1f + (i % 4) * .88f;
                float z = -2.32f + ((i / 4) % 6) * .92f;
                int layer = i / 24;
                if (layer > i % 4) continue;
                Boulder(slide, P(x + R(-.24f, .24f), layer * .88f - .08f, z + R(-.24f, .24f)),
                    R(.72f, 1.15f), R(1.08f, 1.48f));
            }
            Part(root, "Sleepers", ties, 2, false, true);
            Part(root, "RailsAndDogs", steel, 3, false, true);
            Part(root, "HopperAndWheels", cart, 3, true, true);
            Part(root, "Magnetite", ore, 5, false, true);
            Part(root, "CaveIn", slide, 0, true, true);
        }

        static void SavePrefab(string name, Action<GameObject> build, bool discovery = false, string pathOverride = null)
        {
            var root = new GameObject(name);
            try
            {
                build(root);
                string path = pathOverride ?? (Prefabs + (discovery ? "Discoveries/" : "") + name + ".prefab");
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved) throw new InvalidOperationException("Failed to generate " + path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        public static void GenerateAll()
        {
            if (!AssetDatabase.IsValidFolder(Prefabs + "Levels"))
                AssetDatabase.CreateFolder(Prefabs.TrimEnd('/'), "Levels");
            System.Random propRandom = null;
            foreach (var level in Levels)
            {
                random = new System.Random(47020 + level.LevelNumber);
                string name = "CaveSystem_Level" + level.LevelNumber;
                SavePrefab(name, root =>
                {
                    if (level.LevelNumber == 1) root.name = "CaveSystem";
                    Shell(root, level);
                    Formations(root, level);
                    Dress(root, level);
                    if (level.LevelNumber == 1)
                    {
                        propRandom = random;
                        PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "CaveSystem.prefab", out bool saved);
                        if (!saved) throw new InvalidOperationException("Cannot save Level 1 alias");
                        root.name = name;
                    }
                }, pathOverride: level.CavePrefabPath);
                Debug.Log("Generated " + level.DisplayName);
            }
            SavePrefab("LevelExitDoor", Door);
            random = propRandom;
            SavePrefab("Torch_GroundPole", root => Torch(root, false));
            SavePrefab("Torch_WallMount", root => Torch(root, true));
            foreach (var level in Levels)
            {
                int seed = 1000 * level.LevelNumber;
                foreach (var site in level.Discoveries)
                {
                    random = new System.Random(++seed);
                    SavePrefab(site.Id, site.Build, true);
                }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
