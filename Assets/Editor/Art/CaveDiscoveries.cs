using UnityEngine;
using static UnityEngine.Mathf;

namespace CaveExplorer.Editor
{
    public static partial class CaveMeshGenerator
    {
        // All set pieces face local -Z. Keep grain along the length of a cut board.
        static void Plank(Geometry g, Vector3 a, Vector3 b, float width, float depth)
        {
            var delta = b - a;
            Loft(g, a, Quaternion.FromToRotation(Up, delta), 8,
                new[] { (0f, width * .5f), (delta.magnitude, width * .5f) }, 0, depth / width, true);
        }

        // Elliptical forged stock in the local XY plane. Partial sweeps taper into a hook.
        static void Hoop(Geometry g, Vector3 center, Quaternion q, float rx, float ry, float wire,
            float start = 0, float sweep = 360, int count = 40)
        {
            const int sides = 8;
            for (int i = 0; i <= count; i++)
            {
                float t = (float)i / count;
                float a = (start + sweep * t) * Deg2Rad;
                var p = P(rx * Cos(a), ry * Sin(a), 0);
                var normal = P(ry * Cos(a), rx * Sin(a), 0).normalized;
                float r = sweep == 360 ? wire : wire * (1 - .91f * t * t);
                for (int j = 0; j <= sides; j++)
                {
                    float b = 2 * PI * j / sides;
                    int v = g.Add(center + q * (p + r * (normal * Cos(b) + Fwd * Sin(b))),
                        new(t * PI * (rx + ry), b * r));
                    if (i > 0 && j > 0) g.Quad(v - sides - 2, v - 1, v, v - sides - 1);
                }
            }
        }

        static void Survey(GameObject root)
        {
            var oak = new Geometry();
            var iron = new Geometry();
            var paper = new Geometry();
            var c = P(-.64f, 0, -.21f);
            for (int i = 0; i < 3; i++)
            {
                var dir = Quaternion.Euler(0, i * 120 + 12, 0) * Fwd;
                var leg = c + dir * .69f;
                var head = c + dir * .16f + Up * 1.29f;
                Plank(oak, leg, head, .086f, .081f);
                Rod(iron, leg - .04f * Up, Vector3.Lerp(leg, head, .17f), .038f, 10, 1.75f);
                Rod(iron, head, Vector3.Lerp(leg, head, .87f), .065f);
                Rod(iron, head, c + Up * 1.43f + dir * .135f, .024f);
            }
            Loft(iron, c, Quaternion.identity, 40, new[]{(1.24f,.21f),(1.3f,.23f),(1.33f,.1f),
                (1.4f,.09f),(1.41f,.21f),(1.46f,.21f),(1.48f,.155f)});
            var axis = Quaternion.Euler(-7, 58, 0);
            var pivot = c + Up * 1.72f;
            foreach (int s in new[]{-1,1})
            {
                var end = pivot + axis * Right * (.12f * s);
                Rod(iron, end - .25f * Up, end, .037f, 12, .7f);
                Rod(iron, pivot, end + axis * Right * (.065f * s), .048f);
                Hoop(iron, end, axis * Quaternion.Euler(0,90,0), .163f,.163f,.016f);
            }
            Loft(iron, pivot, axis * Quaternion.Euler(90,0,0), 24, new[]{(-.36f,.086f),(-.32f,.09f),
                (-.31f,.077f),(-.11f,.074f),(-.09f,.085f),(.08f,.085f),(.11f,.048f),(.28f,.033f),(.29f,.05f),(.33f,.05f)});
            for (int i=0; i<5; i++) Beam(oak,P(.86f,.86f,.18f*i),P(1.24f,.084f,.174f));
            foreach (int s in new[]{-1,1})
            {
                float x = .86f + .48f*s;
                for (int j=0; j<2; j++) Plank(oak,P(x,-.04f,j*.73f),P(x,.84f,.1f+j*.53f),.09f,.09f);
                Beam(oak,P(x,.77f,.36f),P(.12f,.11f,.85f));
            }
            Beam(oak,P(.86f,.26f,.36f),P(1.05f,.1f,.09f));
            Beam(paper,P(.82f,.91f,.35f),P(.76f,.012f,.49f),-12);
            Rod(paper,P(1.25f,.95f,.1f),P(1.22f,.95f,.66f),.041f,16);
            Hoop(iron,P(.87f,.919f,.397f),Quaternion.Euler(90,0,0),.048f,.048f,.0027f);
            Rod(iron,P(.54f,.93f,.19f),P(.95f,.93f,.53f),.009f);
            Rod(iron,P(.54f,.93f,.19f),P(.67f,.93f,.57f),.009f);
            Part(root,"TripodAndFieldTable",oak,2,true,true);
            Part(root,"TransitAndDividers",iron,3,true);
            Part(root,"Charts",paper,6,false,true);
        }

        static void Organ(GameObject root)
        {
            var pipes = new Geometry();
            var foot = new Geometry();
            for (int i=-5;i<=5;i++)
            {
                float h = 6.45f - .85f*Abs(i) + R(-.25f,.18f);
                var p = P(.44f*i,0,.52f-.039f*i*i);
                Boulder(foot,p,.65f,R(.5f,1.05f));
                Loft(pipes,p,Quaternion.identity,25,new[]{(-.12f,.51f),(.55f,.43f),(h*.33f,.29f),
                    (h*.76f,.22f),(h*.93f,.18f),(h,.052f)},.16f);
                for (int j=0;j<8;j++)
                {
                    float a = j*PI/4;
                    float tip = h*R(.47f,.97f);
                    Loft(pipes,p + P(.22f*Cos(a),0,.22f*Sin(a)),Quaternion.identity,10,
                        new[]{(0f,.26f),(.49f,.16f),(tip*.72f,.081f),(tip,.013f)},.12f);
                }
                if (Abs(i)<=3) Dripstone(pipes,p+Up*9,.43f,8.7f-h,true);
            }
            Part(root,"FlowstoneApron",foot,0,true,true);
            Part(root,"CalciteFlutes",pipes,6,true,false,"TravertineIvory",new Color(.84f,.79f,.66f));
        }

        static void Hoist(GameObject root)
        {
            var frame = new Geometry();
            var winch = new Geometry();
            var chain = new Geometry();
            var pit = new Geometry();
            for (int i=0;i<24;i++)
            {
                float a = i*PI/12;
                Boulder(pit,P(.94f*Cos(a),0,.77f*Sin(a)),R(.2f,.38f),R(.22f,.5f));
            }
            Loft(pit,Vector3.zero,Quaternion.identity,32,new[]{(-.47f,1.09f),(.31f,.92f),(.29f,.7f),(-.39f,.568f)},.06f,.84f);
            foreach (int s in new[]{-1,1})
            {
                float x=1.3f*s;
                for (int j=-1;j<=1;j+=2)
                {
                    var top=P(x,3.17f,0);
                    var leg=P(x,-.1f,j*1.05f);
                    Plank(frame,leg,top,.2f,.22f);
                    Plank(winch,Vector3.Lerp(leg,top,.05f),Vector3.Lerp(leg,top,.09f),.215f,.235f);
                }
                Beam(frame,P(x,1.18f,0),P(.19f,.19f,1.62f));
                Rod(winch,P(x-.2f,3,0),P(x+.2f,3,0),.074f);
            }
            Beam(frame,P(0,3.19f,0),P(3.28f,.29f,.28f));
            Rod(winch,P(-1.6f,2.86f,0),P(1.64f,2.86f,0),.084f);
            var wheel=P(0,2.86f,0);
            for(int j=-1;j<=1;j+=2)
                Hoop(winch,wheel+Right*(j*.07f),Quaternion.Euler(0,90,0),.45f,.45f,.048f);
            for(int i=0;i<8;i++)
                Rod(winch,wheel,wheel+Quaternion.Euler(i*45,0,0)*Fwd*.46f,.036f);
            Rod(winch,P(1.61f,2.86f,0),P(1.61f,2.43f,.23f),.044f);
            Rod(frame,P(1.61f,2.43f,.23f),P(1.92f,2.43f,.23f),.058f);
            for(int i=0;i<15;i++)
                Hoop(chain,P(0,2.88f-i*.116f,-.45f),Quaternion.Euler(0,90*(i%2),0),.05f,.084f,.016f,0,360,16);
            Rod(chain,P(0,1.23f,-.45f),P(-.135f,.99f,-.45f),.041f);
            Hoop(chain,P(.01f,.93f,-.45f),Quaternion.identity,.16f,.17f,.044f,155,239);
            Part(root,"Headframe",frame,2,true,true);
            Part(root,"SheaveAndCrank",winch,3,true);
            Part(root,"LinksAndHook",chain,3);
            Part(root,"ShaftLip",pit,0,true,true);
        }

        static void Barrels(GameObject root)
        {
            var oak = new Geometry();
            var metal = new Geometry();
            void Cask(Vector3 p,Quaternion q,bool split)
            {
                for (int i=0;i<20;i++)
                {
                    var turn=q*Quaternion.Euler(0,18*i,0);
                    float h = split && i>5 && i<14 ? R(.22f,.7f) : R(1.12f,1.17f);
                    Vector3 Stave(float y) => p + turn*P(0,y,.376f+.064f*Sin(y*PI/1.16f));
                    for(int j=0;j<5;j++)
                    {
                        var a=Stave(h*j/5);
                        var b=Stave(h*(j+1)/5);
                        Loft(oak,a,Quaternion.FromToRotation(q*Up,b-a)*turn,8,
                            new[]{(0f,.068f),((b-a).magnitude+.003f,.065f)},0,.28f,true);
                    }
                }
                foreach(float y in new[]{.09f,.19f,.83f,1.06f})
                {
                    if(split && y>.2f) continue;
                    float r=.393f+.064f*Sin(y*PI/1.16f);
                    for(int i=-1;i<=1;i++) Hoop(metal,p+q*Up*(y+i*.017f),q*Quaternion.Euler(90,0,0),r,r,.012f);
                }
                Loft(oak,p,q,24,new[]{(.01f,.38f),(.05f,.38f)});
            }
            Cask(P(-.61f,0,.21f),Quaternion.identity,true);
            Cask(P(.51f,.445f,.67f),Quaternion.Euler(-90,18,0),false);
            Hoop(metal,P(-.21f,.034f,-.86f),Quaternion.Euler(90,0,0),.47f,.39f,.027f);
            for(int i=0;i<8;i++) Beam(oak,P(R(-1.24f,1.2f),.036f+i*.007f,R(-1.32f,-.52f)),P(.133f,.046f,R(.37f,1.13f)),R(-56,56));
            Rod(metal,P(.03f,.13f,-.99f),P(1.15f,.13f,-.67f),.026f,8);
            Hoop(metal,P(1.15f,.13f,-.57f),Quaternion.Euler(90,0,0),.119f,.1f,.029f,-90,158);
            var salt = new Geometry();
            for(int i=0;i<42;i++)
                Boulder(salt,P(R(-.93f,-.34f),.029f,R(-.65f,-.18f)),R(.022f,.083f),R(.024f,.09f));
            Part(root,"RockSalt",salt,6,false,true);
            Part(root,"SplitStaves",oak,2,true,true);
            Part(root,"BandsAndPryBar",metal,3);
        }

        static void Skiff(GameObject root)
        {
            var hull = new Geometry();
            var nails = new Geometry();
            var silt = new Geometry();
            // Strakes flare out from a narrow keel, with a raised bow and a list to port.
            Vector3 Station(float t,float row,float side)
            {
                float z = side*(.41f+.054f*row)*(1-.97f*t*t);
                return P(t*(1.72f+.048f*row),-.14f+row*.119f+.29f*t*t+.12f*t+.21f*z,z);
            }
            foreach(int side in new[]{-1,1})
            {
                for(int i=-9;i<9;i++)
                {
                    for(int j=0;j<=5;j++)
                    {
                        if(side<0 && i>=-4 && i<=-2 && j>3) continue;
                        var a=Station(i/9f,j,side);
                        var b=Station((i+1)/9f,j,side);
                        var run=(b-a).normalized;
                        var q=Quaternion.LookRotation(Vector3.Cross(run,Up),run);
                        Loft(hull,a,q,8,new[]{(0f,.069f),((b-a).magnitude+.018f,.069f)},0,j==5?.64f:.32f,true);
                        if(i%3==0) Rod(nails,a-Fwd*.04f,a+Fwd*.04f,.013f,7);
                    }
                }
                for(int i=-3;i<=3;i++)
                {
                    float t=i*.22f;
                    if(side==-1 && i==-1) continue;
                    Plank(hull,Station(t,0,side),Station(t,5,side)-side*.043f*Fwd,.06f,.067f);
                }
            }
            foreach(float t in new[]{-.54f,.09f,.56f})
                Beam(hull,P(t*1.91f,.297f+.29f*t*t+.12f*t,0),P(.26f,.055f,1.2f*(1-t*t)),0,0,-12);
            for(int i=-6;i<7;i++) Boulder(silt,P(i*.241f,-.078f,0),.45f*(1-i*i*.016f),.23f);
            Rod(hull,P(-.85f,.36f,.41f),P(.47f,.35f,-.65f),.033f);
            Rod(hull,P(.63f,.125f,-.74f),P(1.34f,.075f,-1.14f),.037f,12,1.5f);
            Beam(hull,P(1.38f,.072f,-1.17f),P(.64f,.046f,.19f),30);
            Part(root,"ClinkerHullAndOar",hull,2,true,true);
            Part(root,"Rivets",nails,3);
            Part(root,"RiverSilt",silt,1,true,true);
        }

        static void Sluice(GameObject root)
        {
            var blocks = new Geometry();
            var gate = new Geometry();
            var wheel = new Geometry();
            foreach(int side in new[]{-1,1})
            {
                float x=side*1.44f;
                for(int i=0;i<7;i++) Beam(blocks,P(x,.19f+.39f*i,.36f),P(.66f,.385f,1.02f),R(-2,2));
                Beam(blocks,P(x,2.77f,.36f),P(.79f,.18f,1.12f));
                Beam(blocks,P(x,.17f,-.73f),P(.46f,.52f,1.71f),0,0,-12);
                Beam(gate,P(side*1.15f,1.37f,-.14f),P(.14f,2.74f,.16f));
            }
            Beam(blocks,P(0,2.53f,.35f),P(2.89f,.36f,.81f));
            for(int i=-7;i<=7;i++) Beam(gate,P(i*.15f,1.17f,.09f),P(.083f,2.31f,.136f));
            foreach(float y in new[]{.3f,1.38f,2.19f}) Beam(gate,P(0,y,0),P(2.4f,.123f,.12f));
            var c=P(.14f,1.22f,-.64f);
            Rod(wheel,c-Fwd*.47f,c+Fwd*.89f,.13f,18);
            foreach(int s in new[]{-1,1})
            {
                var axle=c+Fwd*(s*.266f);
                Hoop(wheel,axle,Quaternion.identity,1.03f,1.03f,.057f,0,360,64);
                for(int i=0;i<12;i++)
                {
                    var turn=Quaternion.Euler(0,0,i*30);
                    Rod(wheel,axle,axle+turn*Up*1.04f,.042f);
                    if(s>0 && i!=4) Beam(wheel,c+turn*Up*1.01f,P(.071f,.36f,.64f),0,i*30+18);
                }
            }
            Part(root,"Cutwater",blocks,5,true,true);
            Part(root,"Grille",gate,3,true,true);
            Part(root,"PaddleWheel",wheel,3,true);
        }

        static void Bell(GameObject root)
        {
            var support = new Geometry();
            var bronze = new Geometry();
            var yoke = new Geometry();
            Loft(support,P(-.86f,0,.1f),Quaternion.identity,8,new[]{(-.13f,.65f),(.36f,.62f),
                (.45f,.44f),(2.37f,.31f),(2.42f,.43f),(2.65f,.42f),(2.79f,.26f)},.047f);
            Beam(yoke,P(-.14f,2.37f,.1f),P(2.15f,.19f,.21f));
            Plank(yoke,P(-.87f,1.43f,.1f),P(-.09f,2.36f,.1f),.135f,.15f);
            var c=P(.43f,0,.1f);
            for(int i=0;i<4;i++) Hoop(yoke,c+Up*(2.26f-i*.136f),Quaternion.Euler(0,i*90,0),.072f,.106f,.022f);
            // Return up the inside of the skirt so the mouth is genuinely hollow.
            Loft(bronze,c+Up*1.79f,Quaternion.Euler(180,0,0),48,new[]{(-.06f,.101f),(.006f,.115f),
                (.067f,.32f),(.16f,.39f),(.21f,.411f),(.27f,.399f),(.73f,.479f),
                (.95f,.57f),(1.08f,.69f),(1.14f,.71f),(1.16f,.622f),(.96f,.495f),(.29f,.32f),(.16f,.23f)});
            foreach(float y in new[]{.77f,.81f,1.45f})
            {
                float r=y>1?.413f:.61f-(y-.77f)*.89f;
                Hoop(bronze,c+Up*y,Quaternion.Euler(90,0,0),r,r,.019f);
            }
            Rod(yoke,c+Up*1.69f,c+Up*.28f,.041f);
            Loft(yoke,c,Quaternion.identity,16,new[]{(.17f,.05f),(.26f,.124f),(.36f,.115f),(.41f,.053f)});
            Part(root,"Stanchion",support,5,true,true);
            Part(root,"WarningBell",bronze,3,true);
            Part(root,"YokeAndClapper",yoke,3);
        }

        static void Aqueduct(GameObject root)
        {
            var courses = new Geometry();
            var fallen = new Geometry();
            foreach(float x in new[]{-2f,.06f,2.12f})
            {
                int count=x>2?2:5;
                for(int i=0;i<count;i++) Beam(courses,P(x,i*.34f+.12f,0),P(i==0?.84f:.57f,.336f,.86f),R(-3,3));
                if(count==5) Beam(courses,P(x,1.67f,0),P(.72f,.17f,1.02f));
            }
            foreach(float x in new[]{-.97f,1.09f})
            {
                for(int i=0;i<13;i++)
                {
                    if(x>0 && i<8) continue;
                    float angle=(i+.5f)*180/13;
                    var q=Quaternion.Euler(0,0,angle);
                    var p=P(x,1.71f,0)+q*Right*.74f;
                    Loft(courses,p,q*Quaternion.Euler(0,0,-90),8,new[]{(0f,.091f),(.35f,.134f)},0,3.95f,true);
                }
            }
            // The ruin breaks off over the spring of the second arch.
            for(int i=0;i<5;i++)
            {
                float x=-2.14f+.61f*i;
                Beam(courses,P(x,2.81f,0),P(.603f,.24f,1));
                Beam(courses,P(.536f,2.55f,0),P(.44f,.34f,.79f),0,12);
            foreach(int s in new[]{-1,1}) Beam(courses,P(x,3.08f,s*.39f),P(.603f,.32f,.207f),R(-2,2));
            }
            Beam(courses,P(.536f,2.55f,0),P(.44f,.34f,.79f),0,12);
            foreach(int s in new[]{-1,1}) Beam(courses,P(-.97f+s*.85f,2.32f,0),P(.51f,.74f,.78f));
            for(int i=0;i<13;i++) Beam(fallen,P(R(.65f,2.44f),R(.02f,.21f),R(-1.32f,1.18f)),
                P(.49f,.34f,.72f),R(-60,60),R(-42,42),R(-20,20));
            Part(root,"SpandrelsAndTrough",courses,5,true,true);
            Part(root,"FallenMasonry",fallen,0,true,true);
        }

        static void Shard(Geometry g, Vector3 basePoint, Vector3 axis, float r)
        {
            float h=axis.magnitude;
            Loft(g,basePoint,Quaternion.FromToRotation(Up,axis)*Quaternion.Euler(0,R(0,60),0),6,
                new[]{(0f,.82f*r),(.66f*h,r),(.78f*h,.86f*r),(h,.013f*r)},.064f);
        }

        static void Geode(GameObject root)
        {
            var rind = new Geometry();
            var lining = new Geometry();
            var teeth = new Geometry();
            void Half(Vector3 p, Quaternion q, float r)
            {
                Loft(rind,p,q,27,new[]{(-.98f*r,.22f*r),(-.81f*r,.64f*r),(-.47f*r,.94f*r),
                    (-.1f*r,r),(.05f*r,.95f*r),(.043f*r,.8f*r),(-.11f*r,.78f*r),
                    (-.5f*r,.61f*r),(-.68f*r,.28f*r)},.115f);
                Loft(lining,p,q,30,new[]{(-.73f*r,.19f*r),(-.49f*r,.66f*r),(-.06f*r,.84f*r),
                    (.028f*r,.82f*r),(.025f*r,.748f*r),(-.48f*r,.56f*r),(-.64f*r,.18f*r)},.056f);
                for(int i=0;i<170;i++)
                {
                    float a=i*2.39996f, t=Sqrt((i+.5f)/170);
                    var radial=P(Cos(a),0,Sin(a));
                    var start=radial*(t*.775f)-Up*(.7f*Sqrt(1-t*t));
                    var dir=(Up*R(.36f,1)-radial*t).normalized;
                    Shard(teeth,p+q*start*r,q*dir*R(.14f,.39f)*r,R(.048f,.103f)*r);
                }
            }
            Half(P(-.5f,1.24f,.01f),Quaternion.Euler(-66,-19,0),1.46f);
            Half(P(1.16f,.38f,-.68f),Quaternion.Euler(-28,39,0),.88f);
            Part(root,"BasaltRind",rind,0,true,true);
            Part(root,"AgateLace",lining,6,false,true);
            Part(root,"DruzyInterior",teeth,4,false,true);
        }

        static void Lens(GameObject root)
        {
            var stone = new Geometry();
            var bezel = new Geometry();
            var glass = new Geometry();
            Loft(stone,Vector3.zero,Quaternion.Euler(0,15,0),12,new[]{(-.08f,.91f),(.16f,.91f),
                (.22f,.75f),(.32f,.72f),(.4f,.46f),(1.15f,.33f),(1.26f,.51f),(1.33f,.51f),(1.42f,.65f),(1.49f,.61f)},.026f);
            var c=P(0,2.16f,0);
            Hoop(bezel,c,Quaternion.identity,.79f,.79f,.057f,0,360,64);
            for(int i=0;i<18;i++)
            {
                var q=Quaternion.Euler(0,0,i*20);
                if (i>=2 && i<7 || i==10 || i==16)
                {
                    Shard(glass,P(R(-.73f,.62f),.078f,-.9f),P(R(-.44f,.38f),.03f,R(-.47f,-.13f)),.103f);
                    continue;
                }
                var p=c+q*Up*.754f;
                Loft(glass,p,q*Quaternion.Euler(0,0,180),5,
                    new[]{(0f,.131f),(.25f,.084f),(R(.35f,.71f),.008f)},.045f,1.62f);
            }
            foreach(int s in new[]{-1,1}) Plank(bezel,P(.4f*s,1.45f,0),c+P(.76f*s,-.06f,0),.075f,.13f);
            Part(root,"FlaredPedestal",stone,5,true,true);
            Part(root,"LensMount",bezel,3,true);
            Part(root,"FracturedOptic",glass,4,false,true);
        }

        static void Chimes(GameObject root)
        {
            var basalt = new Geometry();
            var needles = new Geometry();
            var vein = new Geometry();
            foreach(int s in new[]{-1,1})
            {
                var p=P(s*1.87f,0,0);
                Loft(basalt,p,Quaternion.Euler(0,0,s*7),12,new[]{(-.18f,.91f),(.68f,.79f),
                    (1.7f,.51f),(2.31f,.38f),(3.08f,.61f),(3.78f,.39f)},.23f);
                for(int j=0;j<9;j++) Boulder(basalt,p+P(R(-.62f,.58f),0,R(-.42f,.46f)),R(.23f,.5f),R(.32f,1.41f));
            }
            for(int i=-7;i<=7;i++)
            {
                var p=P(i*.218f,3.82f-.014f*i*i,0);
                Boulder(basalt,p,.55f,.63f);
                Boulder(vein,p-Up*.135f,.33f,.23f);
                for(int j=0;j<3;j++)
                {
                    float h=j==0?1.87f+.83f*Sin(i*.9f):R(.3f,1.7f);
                    Shard(needles,p+P(R(-.06f,.06f),.035f,.24f*(j-1)),P(.023f*i,-h,R(-.067f,.067f)),R(.05f,.102f));
                }
            }
            Part(root,"FaultBridge",basalt,0,true,true);
            Part(root,"QuartzSockets",vein,6,false,true,"MilkQuartz",new Color(.35f,.57f,.82f));
            Part(root,"PendantChimes",needles,4,true,true);
        }

        static void Assay(GameObject root)
        {
            var bench = new Geometry();
            var slab = new Geometry();
            var tools = new Geometry();
            var gems = new Geometry();
            for(int i=-2;i<=2;i++) Beam(bench,P(0,.87f,i*.212f),P(2.56f,.12f,.207f));
            foreach(int s in new[]{-1,1})
            {
                for(int j=-1;j<=1;j+=2) Plank(bench,P(s*1.14f,-.1f,j*.48f),P(s*.87f,.84f,j*.35f),.153f,.14f);
                Beam(bench,P(s*.9f,.765f,0),P(.19f,.13f,1.08f));
                Plank(bench,P(s*1.03f,.22f,.36f),P(0,.81f,.36f),.12f,.084f);
            }
            Beam(slab,P(-.43f,.994f,0),P(1.55f,.128f,.93f));
            for(int i=-3;i<=3;i++) Beam(bench,P(-.43f+i*.234f,1.11f,.11f),P(.026f,.115f,.62f));
            foreach(float z in new[]{-.21f,.42f}) Beam(bench,P(-.43f,1.11f,z),P(1.46f,.13f,.04f));
            for(int i=0;i<5;i++)
                for(int j=0;j<4;j++)
                    Shard(gems,P(-1.011f+i*.234f,1.06f,-.13f+j*.146f),P(R(-.05f,.05f),R(.14f,.26f)+i*.062f,.04f),.077f);
            Rod(bench,P(.44f,.979f,-.41f),P(.93f,.979f,.24f),.036f,12,.82f);
            Loft(tools,P(.93f,1,.24f),Quaternion.Euler(36,0,-90),8,
                new[]{(-.23f,.009f),(-.046f,.064f),(.095f,.061f),(.16f,.077f)},0,1,true);
            for(int i=0;i<8;i++) Boulder(slab,P(R(.52f,1.04f),0,R(-.7f,-.31f)),R(.08f,.17f),R(.06f,.18f));
            Part(root,"SpecimenRack",bench,2,true,true);
            Part(root,"AssaySlab",slab,5,true,true);
            Part(root,"GradedSamples",gems,4,false,true);
            Part(root,"RockHammer",tools,3,false,true);
        }

        static void Ossuary(GameObject root)
        {
            var wall = new Geometry();
            var pottery = new Geometry();
            var remains = new Geometry();
            var recesses = new Geometry();
            for(int i=-2;i<=2;i++)
                for(int j=0;j<6-Max(0,i*2);j++)
                    Beam(wall,P(i*.79f,.24f+j*.48f,.52f),P(.78f,.472f,.46f),R(-2,2));
            foreach(int i in new[]{-1,0,1})
            {
                float h=i==1?.78f:2.94f;
                Loft(wall,P(i*1.72f,0,0),Quaternion.identity,8,new[]{(-.12f,.32f),(.28f,.34f),(.34f,.25f),
                    (h-.26f,.218f),(h-.18f,.31f),(h,.32f)},.041f);
            }
            for(int i=0;i<4;i++) Beam(wall,P(-.86f,.41f+i*.84f,0),P(1.84f,.16f,.93f));
            Beam(wall,P(.89f,.36f,0),P(1.72f,.18f,.98f));
            Beam(wall,P(1.12f,.6f,-.57f),P(1.76f,.19f,.81f),-16,-35);
            for(int i=0;i<12;i++) Boulder(wall,P(R(.31f,2.06f),.01f,R(-1.16f,-.32f)),R(.16f,.38f),R(.11f,.45f));
            foreach(var p in new[]{P(-1.13f,.49f,-.1f),P(-.58f,.49f,-.12f),P(-.8f,2.17f,-.08f),P(.53f,.45f,0)})
                Loft(pottery,p,Quaternion.identity,24,new[]{(0f,.17f),(.06f,.18f),(.13f,.144f),(.37f,.244f),
                    (.46f,.232f),(.52f,.144f),(.55f,.137f),(.57f,.185f),(.61f,.181f),(.62f,.134f),
                    (.57f,.109f),(.42f,.174f),(.25f,.13f)},.029f);
            for(int row=0;row<2;row++)
                for(int i=0;i<4-row;i++)
                {
                    var p=P(-1.31f+.146f*row+.298f*i,1.33f+.271f*row,-.23f);
                    var q=Quaternion.Euler(0,R(-21,21),0);
                    Loft(remains,p,q,16,new[]{(0f,.074f),(.058f,.093f),(.094f,.127f),(.194f,.132f),
                        (.246f,.104f),(.274f,.045f)},.06f,1.18f);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var eye=p+q*P(s*.056f,.141f,-.126f);
                        Rod(recesses,eye,eye-q*Fwd*.031f,.04f,12,.91f);
                        Hoop(remains,eye-q*Fwd*.027f,q,.043f,.037f,.009f,0,360,16);
                    }
                    Rod(recesses,p+q*P(0,.086f,-.132f),p+q*P(0,.086f,-.157f),.019f,3);
                    for(int j=-3;j<=3;j++) Beam(remains,p+q*P(j*.017f,.039f,-.106f),P(.015f,.031f,.032f));
                }
            for(int i=0;i<14;i++)
                Loft(remains,P(R(-1.6f,-.28f),.064f,R(-1.08f,-.49f)),Quaternion.Euler(90,R(0,180),0),9,
                    new[]{(0f,.044f),(.06f,.055f),(.1f,.026f),(.4f,.022f),(.45f,.056f),(.5f,.043f)},.13f);
            Part(root,"BrokenLoculi",wall,5,true,true);
            Part(root,"CineraryUrns",pottery,0,true);
            Part(root,"SkullsAndFemurs",remains,6);
            Part(root,"Orbits",recesses,0,false,false,"DeepRecess",new Color(.054f,.046f,.041f));
        }

        static void Tomb(GameObject root)
        {
            var chest = new Geometry();
            var lid = new Geometry();
            var relief = new Geometry();
            Beam(chest,P(0,.086f,0),P(3.21f,.27f,1.52f));
            foreach(int s in new[]{-1,1})
            {
                Beam(chest,P(0,.631f,.548f*s),P(2.88f,.84f,.22f));
                Beam(chest,P(1.32f*s,.631f,0),P(.24f,.84f,1.29f));
                Beam(chest,P(0,1.019f,.557f*s),P(3,.118f,.31f));
                Beam(chest,P(1.34f*s,1.019f,0),P(.32f,.118f,1.39f));
                for(int i=-3;i<=3;i++)
                {
                    var p=P(.389f*i,.607f,.657f*s);
                    for(int k=0;k<4;k++)
                    {
                        Vector3 Corner(int n)=>p+P(.144f*Cos(n*PI/2),.29f*Sin(n*PI/2),0);
                        Plank(relief,Corner(k),Corner(k+1),.038f,.04f);
                    }
                }
            }
            // Separate, displaced lid sections leave a dark fracture through both mouldings.
            foreach(int s in new[]{-1,1})
            {
                var q=Quaternion.Euler(0,13+s*2,0);
                var p=P(.23f,1.21f,-.18f)+q*Right*(.791f*s);
                Beam(lid,p,P(1.542f,.263f,1.53f),13+s*2);
                Beam(lid,p+Up*.162f,P(1.478f,.139f,1.28f),13+s*2);
                for(int i=0;i<5;i++) Beam(relief,p+q*P(.116f*s,.238f,(i-2)*.167f),
                    P(1.12f-.093f*i,.06f,.078f),13+s*2);
            }
            Part(root,"HollowChest",chest,5,true,true);
            Part(root,"SplitLid",lid,0,true,true);
            Part(root,"FuneraryRelief",relief,5,false,true);
        }

        static void Smithy(GameObject root)
        {
            var hearth = new Geometry();
            var stump = new Geometry();
            var iron = new Geometry();
            var scale = new Geometry();
            var p=P(-.58f,0,-.41f);
            Loft(stump,p,Quaternion.identity,18,new[]{(-.11f,.51f),(.13f,.44f),(.61f,.38f),(.64f,.37f)},.085f);
            Loft(iron,p,Quaternion.identity,8,new[]{(.62f,.35f),(.712f,.35f),(.73f,.23f),(.87f,.145f),
                (.968f,.204f),(1.04f,.31f)},0,.61f,true);
            Beam(iron,p+P(.05f,1.093f,0),P(.94f,.148f,.331f));
            Loft(iron,p+P(-.36f,1.053f,0),Quaternion.Euler(0,0,90),18,
                new[]{(0f,.127f),(.135f,.117f),(.34f,.065f),(.55f,.012f)},0,1.16f);
            for(int i=0;i<3;i++) Beam(hearth,P(.76f,.139f+.26f*i,.49f),P(1.72f,.257f,1.35f));
            for(int i=0;i<5;i++)
            {
                Beam(hearth,P(.76f,.906f+.254f*i,1.03f),P(1.69f,.249f,.34f));
                foreach(int side in new[]{-1,1}) Beam(hearth,P(.76f+side*.68f,.906f+.254f*i,.54f),P(.33f,.248f,.98f));
            }
            Beam(hearth,P(.76f,2.17f,.54f),P(1.82f,.273f,1.46f));
            Loft(hearth,P(.76f,2.26f,.54f),Quaternion.identity,8,new[]{(0f,.821f),(.66f,.42f),(.87f,.393f)},.05f,.71f,true);
            for(int i=0;i<60;i++) Boulder(scale,P(R(.29f,1.23f),.8f,R(.05f,.82f)),R(.07f,.13f),R(.058f,.184f));
            foreach(int s in new[]{-1,1})
            {
                var jaw=P(.77f+s*.055f,.868f,.013f);
                Rod(iron,P(.77f-s*.126f,.837f,-.73f),jaw,.019f);
                Rod(iron,jaw,P(.77f+s*.014f,.867f,.103f),.021f);
            }
            Rod(iron,P(.77f,.821f,-.213f),P(.77f,.894f,-.213f),.033f);
            Rod(iron,P(.77f,.868f,.096f),P(.77f,.868f,.347f),.014f,7,.33f);
            Part(root,"ColdForge",hearth,5,true,true);
            Part(root,"AnvilBlock",stump,2,true,true);
            Part(root,"HornAndTongs",iron,3,true,true);
            Part(root,"Clinker",scale,0,false,true);
        }

        static void Orrery(GameObject root)
        {
            var dial = new Geometry();
            var bronze = new Geometry();
            var markers = new Geometry();
            Loft(dial,Vector3.zero,Quaternion.identity,64,new[]{(-.18f,1.83f),(.146f,1.83f),(.19f,1.67f),
                (.27f,1.64f),(.27f,1.41f),(.125f,1.38f),(.116f,.43f),(.45f,.29f)},.013f);
            for(int i=0;i<48;i++)
            {
                var q=Quaternion.Euler(0,i*7.5f,0);
                Beam(bronze,q*P(0,.277f,1.52f),P(.03f,.028f,i%4==0?.23f:.095f),i*7.5f);
            }
            var c=Up*1.56f;
            for(int i=0;i<3;i++)
            {
                float r=1.33f-i*.283f;
                var q=Quaternion.Euler(12+i*34,21-i*42,13*i);
                Hoop(dial,c,q,r,r,.076f,0,360,72);
                Hoop(bronze,c,q,r+.076f,r+.076f,.012f,0,360,72);
                var orb=c+q*Right*r;
                Loft(markers,orb,Quaternion.identity,16,new[]{(-.15f,.046f),(-.09f,.128f),
                    (0f,.153f),(.089f,.128f),(.15f,.043f)});
                Rod(bronze,c-q*Right*r,orb,.024f);
            }
            Rod(bronze,Up*.25f,c,.095f,18,.48f);
            Rod(bronze,c,P(.44f,3.32f,.55f),.117f,14,.028f);
            Part(root,"MeridianRings",dial,5,true,true);
            Part(root,"GnomonAndGraduations",bronze,3);
            Part(root,"Moons",markers,6);
        }

        static void Altar(GameObject root)
        {
            var baseStone = new Geometry();
            var glass = new Geometry();
            var cups = new Geometry();
            Loft(baseStone,Vector3.zero,Quaternion.identity,9,new[]{(-.11f,1.39f),(.26f,1.34f),
                (.37f,1.19f),(.44f,1.19f),(.55f,.99f)},.049f);
            Loft(glass,Up*.39f,Quaternion.Euler(-3,13,-4),7,new[]{(0f,.76f),(.72f,.84f),(2.91f,.48f),
                (3.86f,.36f),(4.53f,.043f)},.16f,.78f);
            for(int i=0;i<11;i++)
            {
                var q=Quaternion.Euler(0,i*32.72f,0);
                Shard(glass,Up*.28f+q*Fwd*.68f,Up*R(.62f,2.14f)+q*Fwd*R(.21f,.78f),R(.137f,.317f));
            }
            foreach(int s in new[]{-1,1})
            {
                var p=P(s*1.68f,0,-.79f);
                Loft(cups,p,Quaternion.identity,24,new[]{(-.13f,.45f),(.16f,.437f),(.21f,.32f),
                    (.3f,.23f),(.64f,.17f),(.72f,.29f),(.9f,.53f),(1.024f,.55f),
                    (1.036f,.458f),(.929f,.428f),(.783f,.14f)},.015f);
                for(int i=0;i<14;i++) Shard(glass,p+P(R(-.18f,.18f),.852f,R(-.18f,.18f)),
                    P(R(-.11f,.11f),R(.097f,.206f),R(-.117f,.117f)),.064f);
            }
            Part(root,"VolcanicPlinth",baseStone,0,true,true);
            Part(root,"ObsidianBlades",glass,0,true,true,"Obsidian",new Color(.185f,.162f,.229f));
            Part(root,"LibationBowls",cups,5,true);
        }

        static void Watchers(GameObject root)
        {
            var dais = new Geometry();
            var robes = new Geometry();
            var hoods = new Geometry();
            var shadows = new Geometry();
            Loft(dais,Vector3.zero,Quaternion.identity,36,new[]{(-.11f,2.69f),(.12f,2.68f),(.135f,2.41f),
                (.25f,2.37f),(.26f,1.2f),(.09f,1.16f)},.015f,.666f);
            foreach(int s in new[]{-1,1})
            {
                var p=P(s*1.79f,.22f,.17f);
                var q=Quaternion.Euler(0,s*31,0);
                Vector3 At(float x,float y,float z)=>p+q*P(x,y,z);
                Loft(dais,p,q,8,new[]{(-.16f,.85f),(.26f,.85f),(.38f,.73f),(.437f,.77f)},.029f);
                Loft(robes,p,q,27,new[]{(.41f,.73f),(.71f,.692f),(1.4f,.47f),(2.21f,.412f),
                    (2.72f,.55f),(3.025f,.68f),(3.17f,.48f),(3.39f,.265f)},.073f,.82f);
                for(int i=-7;i<=7;i++)
                {
                    var turn=q*Quaternion.Euler(0,i*24,0);
                    Loft(robes,p-turn*Fwd*.335f,turn*Quaternion.Euler(7,0,0),9,
                        new[]{(.38f,.174f),(.62f,.189f),(1.33f,.106f),(2.2f,.041f)},.094f,1.35f);
                }
                foreach(int arm in new[]{-1,1})
                {
                    var elbow=At(arm*.54f,2.19f,-.172f);
                    var hand=At(arm*.082f,2.47f,-.608f);
                    Rod(robes,At(arm*.425f,2.975f,0),elbow,.234f,13,1.21f);
                    Rod(robes,elbow,hand,.269f,14,.69f);
                    Rod(hoods,hand,At(arm*.032f,2.585f,-.64f),.119f,11,.68f);
                    Rod(hoods,At(arm*.43f,3.16f,-.17f),At(0,2.755f,-.48f),.117f,11,.49f);
                }
                // Sweep the cowl forward, turn the carved lip back into the face cavity.
                var tilt=q*Quaternion.Euler(-107,0,0);
                var head=At(0,3.51f,-.069f);
                Loft(hoods,head,tilt,24,new[]{(-.51f,.109f),(-.378f,.348f),(-.137f,.504f),
                    (.219f,.48f),(.527f,.432f),(.585f,.385f),(.546f,.316f),(.271f,.29f),(.135f,.19f)},.06f,1.36f);
                Loft(shadows,head,tilt,16,new[]{(.121f,.179f),(.27f,.305f),(.361f,.236f),(.423f,.119f)},.078f,1.37f);
            }
            Part(root,"RecessedDais",dais,0,true,true);
            Part(root,"FoldedMantles",robes,5,true);
            Part(root,"InclinedCowls",hoods,5,true);
            Part(root,"VeiledFaces",shadows,0,false,false,"DeepRecess",new Color(.054f,.046f,.041f));
        }
    }
}
