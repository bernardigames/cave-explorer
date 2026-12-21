using UnityEngine;
using static UnityEngine.Mathf;

namespace CaveExplorer.Editor
{
    public static partial class CaveMeshGenerator
    {
        static Vector2 XZ(Vector3 v) => new(v.x, v.z);

        // Two feeders widen into shallow channels where the flood has reached the ruins.
        static readonly Vector2[][] Channels = {
            Path((-16,29),(-13,29),(-4,24),(4,19),(1,9),(11,6),(16,14),(21,18),(24,18)),
            Path((21,18),(17,26),(17,31))
        };

        static float ChannelDepth(Vector2 p)
        {
            float distance = float.PositiveInfinity;
            foreach (var channel in Channels)
                for (int i = 1; i < channel.Length; i++)
                {
                    var v = channel[i] - channel[i-1];
                    var d = p - channel[i-1];
                    distance = Min(distance, (d - v * Clamp01(Vector2.Dot(d,v) / v.sqrMagnitude)).magnitude);
                }
            distance = Min(distance, Vector2.Distance(p, new(-16,29)) - 1.9f,
                Vector2.Distance(p, new(24,18)) - 2.25f);
            // Two shallow backwaters around the fallen conduit and warning bell.
            distance = Min(distance, Vector2.Distance(p, new(14,36)) - 2.45f,
                Vector2.Distance(p, new(-5,40)) - 1.35f);
            return .2f * SmoothStep(0, 1, (1.56f - distance) / 1.23f);
        }

        static void Floodwater(GameObject root, Geometry floor)
        {
            var water = new Geometry();
            // Extend just under each sloping bank. The floor clips the shore naturally.
            for (int i = 0; i < floor.tri.Count; i += 3)
            {
                var a = floor.v[floor.tri[i]];
                var b = floor.v[floor.tri[i+1]];
                var c = floor.v[floor.tri[i+2]];
                if (Min(a.y, b.y, c.y) >= -.043f || ChannelDepth(XZ(a)) == 0) continue;
                int Surface(Vector3 p) => water.Add(P(p.x,-.043f,p.z), XZ(p) * .35f);
                water.Face(Surface(a), Surface(b), Surface(c));
            }
            Part(root, "FloodChannels", water, 7);
        }

        static void Door(GameObject root)
        {
            // Local -Z faces the player. The recessed leaf swings about the west pintles.
            var arch = new Geometry();
            var wood = new Geometry();
            var iron = new Geometry();
            var bolt = new Geometry();
            var carving = new Geometry();
            const float spring = 2.14f;
            Vector3 Arc(float a, float r, float z) => P(r * Cos(a), spring + r * Sin(a), z);
            void Wedge(float a, float b, float inside, float outside, float front, float back)
            {
                var ring = new[]{ Arc(a,inside,front), Arc(b,inside,front), Arc(b,outside,front), Arc(a,outside,front) };
                void Plane(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
                {
                    var u = (q-p).normalized;
                    var v = Vector3.Cross(Vector3.Cross(u,r-p).normalized,u);
                    int V(Vector3 x) => arch.Add(x, new(Vector3.Dot(x,u),Vector3.Dot(x,v)));
                    arch.Quad(V(p),V(q),V(r),V(s));
                }
                var dz = Fwd * (back-front);
                Plane(ring[0],ring[1],ring[2],ring[3]);
                Plane(ring[3]+dz,ring[2]+dz,ring[1]+dz,ring[0]+dz);
                for (int i=0; i<4; i++)
                {
                    var p = ring[i];
                    var q = ring[(i+1)%4];
                    Plane(q,p,p+dz,q+dz);
                }
            }
            for (int i=0; i<15; i++)
            {
                float a = i * PI / 15, b = (i+1)*PI / 15;
                bool key = i == 7;
                Wedge(a+.003f,b-.003f,key ? .895f : .97f,key ? 1.63f : R(1.47f,1.51f),
                    key ? -.56f : R(-.46f,-.425f),.74f);
                Wedge(a,b,.925f,1.02f,-.37f,.44f);
                Wedge(a,b,1.425f,1.56f,-.49f,-.38f);
                if (key) continue;
                for (int j=0; j<3; j++)
                {
                    float angle = (a+b)*.5f + (j-1)*.036f;
                    Rod(carving, Arc(angle,1.12f,-.451f), Arc(angle,1.34f,-.451f), .013f, 6);
                }
            }
            void Diamond(Geometry mesh, Vector3 p, float r, float gauge)
            {
                Vector3 Corner(int i) => p + P(r*Sin(i*PI/2),1.55f*r*Cos(i*PI/2),0);
                for (int i=0; i<4; i++) Rod(mesh,Corner(i),Corner(i+1),gauge,8);
            }
            Diamond(carving,P(0,3.39f,-.56f),.15f,.023f);
            Diamond(carving,P(0,3.39f,-.56f),.08f,.016f);
            foreach (float s in new[]{-1f,1f})
            {
                for (int j=0; j<6; j++)
                    Beam(arch,P(1.23f*s,.18f+j*.355f,.145f),P(R(.57f,.61f),.347f,R(1.14f,1.19f)));
                Beam(arch,P(1.23f*s,.085f,.09f),P(.78f,.36f,1.29f));
                Beam(arch,P(1.23f*s,2.08f,.09f),P(.72f,.156f,1.26f));
                Beam(arch,P(1.23f*s,1.15f,-.446f),P(.32f,1.76f,.14f));
                for (int j=0; j<3; j++)
                    Beam(carving,P(1.23f*s+(j-1)*.082f,1.15f,-.515f),P(.026f,1.6f,.026f));
                Beam(bolt,P(s*.81f,1.28f,-.266f),P(.138f,.53f,.56f));
                foreach (float y in new[]{1.078f,1.483f})
                    Rod(bolt,P(s*.81f,y,-.54f),P(s*.81f,y,-.58f),.039f,8);
            }
            for (int j=0; j<12; j++)
            {
                float x = (j-5.5f)*.16f;
                float h = spring + Sqrt(1-x*x);
                Beam(wood,P(x,h*.5f-.03f,.141f),P(.157f,h+.05f,.21f));
            }
            Beam(wood,P(0,1.46f,.275f),P(1.82f,2.95f,.1f));
            foreach (float y in new[]{.29f,.79f,1.85f,2.32f})
            {
                Beam(iron,P(-.04f,y,.006f),P(.115f,1.79f,.081f),0,90);
                Rod(iron,P(-.903f,y-.105f,-.018f),P(-.903f,y+.105f,-.018f),.069f,14);
                for (int i=-5; i<=5; i++)
                    Rod(iron,P(.159f*i,y,-.029f),P(.159f*i,y,-.067f),.03f,9,.73f);
            }
            Beam(iron,P(.53f,1.57f,-.002f),P(.174f,.246f,.109f));
            Rod(iron,P(.53f,1.625f,-.04f),P(.53f,1.625f,-.155f),.041f,12);
            Vector3 Ring(int j) => P(.53f+.102f*Sin(j*PI/10),1.528f+.102f*Cos(j*PI/10),-.135f);
            for (int i=0; i<20; i++) Rod(iron,Ring(i),Ring(i+1),.019f,9);
            Beam(bolt,P(0,1.28f,-.314f),P(.195f,2.16f,.172f),0,90);
            Beam(bolt,P(0,1.28f,-.433f),P(.355f,.355f,.091f),0,45);
            Diamond(bolt,P(0,1.28f,-.49f),.115f,.021f);
            Rod(bolt,P(0,1.28f,-.473f),P(0,1.28f,-.532f),.049f,8);
            Part(root,"VoussoirsAndJambs",arch,5,true,true);
            Part(root,"IncisedFlutes",carving,0);
            var patina = new Color(.39f,.51f,.61f);
            Part(root,"LockBar",bolt,3,false,true,"ForgedIron",patina);
            var leaf = new GameObject("DoorLeaf");
            leaf.transform.SetParent(root.transform,false);
            leaf.transform.localPosition = P(-.91f,0,0);
            Part(leaf,"OakSlabs",wood,2,false,true,"BogOak",new Color(.52f,.57f,.61f));
            Part(leaf,"StrapHingesAndPull",iron,3,false,true,"ForgedIron",patina);
            foreach (Transform part in leaf.transform) part.localPosition = Right*.91f;
            var anchor = new GameObject("UnlockGlowAnchor").transform;
            anchor.SetParent(root.transform,false);
            anchor.localPosition = P(0,3.39f,-.76f);
            var barrier = root.AddComponent<BoxCollider>();
            barrier.center = P(0,1.49f,.045f);
            barrier.size = P(1.97f,3.08f,.69f);
        }

        static void Dress(GameObject root, LevelSpec level)
        {
            if (level.LevelNumber == 3 || level.LevelNumber == 5)
            {
                var quartz = new Geometry();
                var veins = new Geometry();
                foreach (var room in level.Chambers)
                {
                    if (level.LevelNumber == 5 && room.height < 11) continue;
                    for (int j=0; j<60; j++)
                    {
                        float a = R(0,2*PI);
                        var radial = new Vector2(Cos(a),Sin(a));
                        var p = room.center + radial*(room.radius-.91f);
                        // Leave natural breaks at tunnel mouths.
                        float depth = Field(level,p);
                        if (depth > 1.4f || depth < .52f || TunnelDistance(level,p) < 1.75f) continue;
                        var foot = P(p.x,Ground(level,p)-.22f,p.y);
                        float height = R(.42f,.98f)*Vault(level,p,depth);
                        float r = R(.13f,.46f);
                        var tilt = Quaternion.Euler(-radial.y*9,0,radial.x*9);
                        Loft(quartz,foot,tilt,6,new[]{(0f,r),(.72f*height,r),(.83f*height,.88f*r),(height,.008f)},.042f);
                        // Trace a thin, asymmetric inclusion around the prism, under the translucent facets.
                        var last = foot;
                        float angle = a + PI;
                        for (int k=0; k<8; k++)
                        {
                            angle += R(-.65f,.35f);
                            float u = (k + 1) * .082f;
                            var next = foot + tilt * P(Cos(angle)*r*.82f,height*u,Sin(angle)*r*.82f);
                            Rod(veins,last,next,R(.007f,.021f),6,.75f);
                            last = next;
                        }
                    }
                }
                Part(root,"PrismaticFaults",quartz,4,true,true);
                Part(root,"CalciteSeams",veins,6,false,true,"MilkQuartz",new Color(.35f,.57f,.82f));
            }
            if (level.LevelNumber == 4)
            {
                var pit = new Geometry();
                var rails = new Geometry();
                for (int j=0; j<25; j++)
                {
                    float x = -15+j*.72f;
                    Beam(pit,P(x,.015f,4),P(.161f,.15f,1.67f),R(-3,3));
                    if (j%5 != 0) continue;
                    foreach (float s in new[]{-1f,1f})
                    {
                        Beam(pit,P(x,1.56f,4+s*1.82f),P(.26f,3.68f,.25f),0,0,-s*4);
                        Beam(pit,P(x,2.87f,4+s*1.35f),P(.17f,1.22f,.17f),0,0,-s*48);
                    }
                    Beam(pit,P(x,3.44f,4),P(.27f,4.33f,.31f),0,0,90);
                }
                foreach (float s in new[]{-1f,1f})
                {
                    Beam(rails,P(-6.39f,.127f,4+s*.54f),P(17.58f,.12f,.087f));
                    Beam(rails,P(0,.12f,8)+Right*(s*.54f),P(.09f,.13f,8));
                }
                for (int i=1; i<=11; i++) Beam(pit,P(0,.02f,4+i*.7f),P(1.65f,.127f,.167f));
                Part(root,"HaulageFrames",pit,2,true,true);
                Part(root,"CrossingFrogs",rails,3,false,true);
            }
            if (level.LevelNumber == 4 || level.LevelNumber == 5)
            {
                bool temple = level.LevelNumber == 5;
                var ashlar = new Geometry();
                foreach (int z in temple ? new[]{22,46} : new[]{24,37})
                {
                    float cx = !temple && z==37 ? 22 : 0;
                    foreach (float side in new[]{-1f,1f})
                    {
                        float x = cx + side*(temple ? 5.4f : 4.55f);
                        for (int j=-1; j<=1; j++)
                        {
                            if (!temple && j == 0) continue;
                            float h = temple ? 7 : 3.85f;
                            var foot = P(x,0,z+j*(temple ? 4 : 3));
                            Loft(ashlar,foot,Quaternion.Euler(0,22.5f,0),8,new[]{
                                (-.35f,.86f),(.29f,.86f),(.51f,.59f),(.62f,.62f),(h-.52f,.46f),
                                (h-.44f,.59f),(h-.22f,.59f),(h,.77f)},.025f);
                            Beam(ashlar,foot+Up*(h+.22f),P(1.45f,.49f,temple ? 3.98f : 2.98f));
                            if (!temple)
                                for (int k=0; k<4; k++)
                                    Beam(ashlar,foot+P(side*.61f,.38f+k*.78f,0),P(1.25f,.19f,3));
                        }
                    }
                }
                Part(root,temple ? "SanctumColonnades" : "BurialLoculi",ashlar,5,true,true);
            }
        }
    }
}
