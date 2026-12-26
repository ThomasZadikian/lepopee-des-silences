using Godot;
using static Godot.Mathf;

// Coordinates are in the two source paintings. Each section runs across a
// limb (x-left, y, x-right) or from the dorsal ridge to the underside (x, y-top, y-bottom).
internal sealed class NoOoluthOreane
{
    internal const string Views="res://assets/noooluth-ecology/species/oreanes-vues.webp";
    sealed record View(Vector2 Root,float Unit,Vector2 Neck,float Tail,Vector2[] Body,
        Vector2[] Hind,Vector2[] Fore,Vector2[] FarHind,Vector2[] FarFore);
    static Vector2[] Strip(bool vertical,int[] a)
    {
        var uv=new Vector2[a.Length/3*2];
        for(int i=0;i<a.Length/3;i++)
        {
            int k=a[3*i],lo=a[3*i+1],hi=a[3*i+2];
            uv[2*i]=vertical?new(k,lo):new(lo,k);
            uv[2*i+1]=vertical?new(k,hi):new(hi,k);
        }
        return uv;
    }
    static Vector2[] Back(params int[] a)=>Strip(true,a);
    static Vector2[] Leg(params int[] a)=>Strip(false,a);
    static readonly View Side=new(new(220,290),1,new(131,125),314,
        [new(24,18),new(24,77), new(62,18),new(60,77), new(116,18),new(82,81),
            new(155,35),new(94,90), new(160,77),new(96,102), new(161,99),new(97,113),
            new(162,122),new(98,126), new(163,116),new(110,154), new(164,94),new(126,183),
            new(175,76),new(135,206), new(181,74),new(146,220), new(195,74),new(159,227),
            ..Back(205,74,232, 230,74,241, 252,74,238, 266,74,234, 291,89,231, 309,104,231,
                330,114,249, 367,115,256, 409,154,256, 452,160,250, 504,163,242)],
        Leg(161,280,304, 178,267,314, 203,263,311, 227,268,309, 245,275,316, 266,280,321, 295,275,325),
        Leg(157,178,198, 180,159,209, 205,157,207, 228,172,209, 251,173,212, 269,173,213, 295,165,216),
        Leg(207,227,266, 229,229,266, 251,232,265, 268,230,266, 295,219,268),
        Leg(192,127,162, 220,126,168, 244,125,167, 266,124,165, 295,119,165));
    static readonly View SouthWest=new(new(878,512),.51f,new(768,184),1012,
        [new(612,0),new(612,131), new(677,0),new(673,131), new(772,0),new(694,136),
            new(820,0),new(705,145), new(829,76),new(705,156), new(830,132),new(704,168),
            new(830,181),new(704,183), new(838,128),new(704,221), new(849,112),new(710,281),
            new(860,105),new(724,323), new(879,101),new(774,378), new(890,96),new(805,403),
            new(901,100),new(840,414), new(914,105),new(874,417),
            ..Back(931,118,413, 947,119,401, 995,120,387, 1024,176,393, 1060,195,429,
                1111,212,428, 1170,216,413, 1253,218,360)],
        Leg(280,986,1004, 319,956,1028, 382,946,1022, 414,958,1030, 457,978,1047, 518,963,1055),
        Leg(276,838,862, 314,798,889, 373,802,885, 419,809,881, 468,796,867, 538,779,867),
        Leg(361,890,943, 409,880,945, 451,878,944, 492,872,949),
        Leg(290,732,757, 353,717,792, 411,719,790, 459,714,786, 511,707,790));
    static readonly View South=new(new(308,516),.51f,new(309,248),0,
        Back(158,108,344, 186,114,353, 204,101,381, 233,0,399, 262,0,408, 289,0,415, 310,0,416,
            337,0,412, 369,0,405, 390,0,399, 412,112,382, 432,108,347, 457,117,322),
        Leg(315,194,228, 388,179,229, 457,176,234, 509,178,235),
        Leg(282,239,261, 319,208,280, 390,222,286, 466,235,291, 538,220,305),
        Leg(315,386,419, 388,387,439, 457,386,441, 509,384,439),
        Leg(282,359,379, 319,344,404, 390,335,393, 466,325,382, 538,312,395));
    static readonly View NorthWest=new(new(853,1082),.469f,new(764,803),971,
        Back(675,543,714, 704,543,788, 729,543,863, 768,543,927, 819,543,969, 849,655,991, 890,673,1009,
            936,678,1026, 972,704,1044, 1010,735,1082, 1047,770,1119, 1094,932,1174, 1150,995,1190, 1244,1020,1221),
        Leg(868,848,904, 918,815,920, 992,828,903, 1054,835,904, 1143,816,909),
        Leg(824,748,770, 882,707,778, 954,714,790, 1016,716,789, 1077,710,791),
        Leg(978,937,982, 1022,927,979, 1052,929,996, 1099,914,1001),
        Leg(936,809,845, 989,811,842, 1057,801,842));
    static readonly View North=new(new(314,1117),.46f,new(313,744),0,
        Back(166,676,934, 200,667,956, 224,680,977, 255,543,1005, 283,543,1012, 315,543,1020, 354,543,1012,
            382,543,997, 412,667,986, 438,689,948, 461,690,924),
        Leg(873,214,242, 924,180,254, 997,191,258, 1059,184,257, 1144,174,258),
        Leg(955,224,266, 1022,223,267, 1106,225,279),
        Leg(873,389,412, 924,379,447, 997,368,440, 1059,373,446, 1144,368,459),
        Leg(955,354,400, 1022,357,404, 1106,346,405));
    static readonly Vector2[] RearTail=Leg(907,272,355, 962,251,380, 1010,264,369, 1040,274,355,
        1075,280,350, 1112,281,346, 1150,279,341, 1174,246,335, 1201,210,327, 1246,192,292);
    readonly NoOoluthSkin trunk,tail;
    readonly NoOoluthSkin[] legs;
    readonly Texture2D side,angles;
    View? view;
    internal NoOoluthOreane(Node2D parent,Texture2D profile,Texture2D views)
    {
        side=profile;angles=views;
        legs=new NoOoluthSkin[4];
        legs[2]=new(parent,"PostérieureLointaine");legs[3]=new(parent,"AntérieureLointaine");
        trunk=new(parent,"Échine");
        legs[0]=new(parent,"Postérieure");legs[1]=new(parent,"Antérieure");
        tail=new(parent,"Queue");
    }
    void Bind(View v)
    {
        view=v;
        var source=v==Side?side:angles;
        trunk.Bind(source,v.Body);
        legs[0].Bind(source,v.Hind);legs[1].Bind(source,v.Fore);
        legs[2].Bind(source,v.FarHind);legs[3].Bind(source,v.FarFore);
        tail.Mesh.Visible=v==North;
        if(v==North)tail.Bind(source,RearTail);
        for(int i=0;i<4;i++)
        {
            // In frontal views both of the closest legs belong to the same pair.
            bool behind=v==North?i%2==1:v==South?i%2==0:i>=2;
            legs[i].Mesh.ShowBehindParent=false;
            legs[i].Mesh.GetParent().MoveChild(legs[i].Mesh,behind?0:-1);
        }
        tail.Mesh.GetParent().MoveChild(tail.Mesh,-1);
    }
    internal void Pose(NoOoluthEcology.Sample a)
    {
        var gait=a.Stride!;
        var v=a.Frame switch{1 or 3=>SouthWest,2=>South,5 or 7=>NorthWest,6=>North,_=>Side};
        if(v!=view)Bind(v);
        float sign=a.Frame is 0 or 1 or 7?-1:1;
        float unit=v.Unit*a.Width/463;
        var scale=new Vector2(sign*unit,unit);
        float phase=gait.Phase*Tau,drive=gait.Effort,time=gait.Time;
        float nod=Sin(phase*2-.45f)*drive;
        float graze=SmoothStep(0,1,gait.Grazing)*(.87f+.13f*Sin(time*2.7f));
        Vector2 shift=new(Sin(phase)*drive*(v==Side?1.6f:4),1.85f*nod+.88f*Sin(time*1.65f)+graze*2);
        shift/=v.Unit;
        for(int i=0;i<trunk.Points.Length;i++)
        {
            var p=trunk.Rest[i];
            float neck=SmoothStep(0,1,(v.Neck.Y-p.Y)*v.Unit/92);
            // The first seven sections follow the spine around the bend.
            // Rotate both sides together to keep the muzzle and crest rigid.
            if(v==Side||v==SouthWest)neck=1-SmoothStep(3,6,i/2);
            else if(v==NorthWest)neck*=1-SmoothStep(0,65,(p.X-v.Neck.X)*v.Unit);
            if(v==South||v==North)
                p+=new Vector2(6*Sin(phase-.65f)*drive,4*nod+(v==South?99:30)*graze)*neck;
            else
            {
                float bow=v==Side?.58f:v==SouthWest?.48f:.21f;
                float angle=neck*(.045f*Sin(phase-.75f)*drive+.015f*Sin(time*1.85f)-bow*graze);
                p=v.Neck+(p-v.Neck).Rotated(angle);
            }
            if(v.Tail>0)
            {
                float u=Clamp((trunk.Rest[i].X-v.Tail)/(trunk.Rest[^1].X-v.Tail),0,1);
                p.Y+=u*u*(8*Sin(phase-u*2.8f)*drive+5*Sin(time*1.4f-u*3))/v.Unit;
            }
            trunk.Points[i]=(p-v.Root+shift)*scale;
        }
        trunk.Apply();
        if(v==North)
        {
            for(int i=0;i<tail.Points.Length;i++)
            {
                float u=Clamp((RearTail[i].Y-930)/307,0,1);
                var sweep=Vector2.Right*(u*u*(22*Sin(phase-3*u)*drive+11*Sin(time-2*u)));
                tail.Points[i]=(RearTail[i]-v.Root+shift+sweep)*scale;
            }
            tail.Apply();
        }
        for(int j=0;j<4;j++)Plant(legs[j],v,scale,shift,gait.Offset(j)/scale,j%2==0);
    }

    // Solve the bend from the hip, ankle and two bone lengths in the plane
    // of the painted limb. Keep the sole rigid from the ankle down.
    static void Plant(NoOoluthSkin skin,View v,Vector2 scale,Vector2 shift,Vector2 offset,bool hind)
    {
        var uv=skin.Rest;
        Vector2 hip=(uv[0]+uv[1])*.5f,sole=(uv[^2]+uv[^1])*.5f;
        Vector2 ankle=hip.Lerp(sole,.82f);
        var chord=ankle+offset-hip-shift;
        float length=(ankle-hip).Length();
        float bend=Sqrt(Max(0,length*length-chord.LengthSquared()))*.32f;
        float lateral=v==North||v==South?.13f:1;
        var knee=(hind?Vector2.Left:Vector2.Right)*(bend*lateral);
        for(int i=0;i<uv.Length;i++)
        {
            float u=Clamp((uv[i].Y-hip.Y)/(ankle.Y-hip.Y),0,1);
            skin.Points[i]=(uv[i]-v.Root+shift.Lerp(offset,u)+knee*(1-Abs(u*2-1)))*scale;
        }
        skin.Apply();
    }
}
