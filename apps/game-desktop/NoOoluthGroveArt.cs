using Godot;
using Grove=NoOoluthProgress.Grove;

public partial class NoOoluth
{
    readonly Dictionary<Grove,Node2D> grovePlants=[];
    AudioStreamPlayer rustle=null!;
    Texture2D flower=null!,husk=null!;
    void BuildGrove()
    {
        rustle=new AudioStreamPlayer{Stream=GD.Load<AudioStreamWav>("res://assets/audio/cues/foliage.wav"),VolumeDb=-13};
        AddChild(rustle);
        foreach(var (mark,at,_) in GroveSites)
        {
            var plant=new Node2D{Name="Membrane"+mark,Position=at,Visible=false,
                ZIndex=NoOoluthScenery.ActorDepth(GroundAt(at))-1};
            grovePlants[mark]=plant;world.AddChild(plant);
            plant.Draw+=()=>PaintGrove(plant,mark);
        }
    }
    void RefreshGrove()
    {
        var sim=scenery.Ecology;
        bool watch=Performing&&waveSite is Grove.Clearing or Grove.Thicket;
        float phase=watch?Mathf.Clamp(waveElapsed/(3*waveBeat),0,1):0;
        sim.GroveReveal=watch?(reduced?1:Mathf.SmoothStep(0,.82f,phase)):0;
        if(watch&&waveSite==Grove.Clearing&&nearApproach&&!reduced)sim.GroveFlight=flightStart+Mathf.SmoothStep(0,1,phase);
        foreach(var (mark,plant) in grovePlants)
        {
            plant.Visible=InGrove&&Foot.DistanceSquaredTo(plant.Position)<1600*1600;
            if(plant.Visible)
            {
                flower??=GD.Load<Texture2D>("res://assets/noooluth/props/forest-red-flower.webp");
                plant.QueueRedraw();
            }
        }
    }
    float flightStart;
    void DrawGroveHint()
    {
        if(!InGrove||!CanExplore||pendingClimate!=null||basinNoticeTimer>0)return;
        foreach(var (mark,at,verb) in GroveSites)
        {
            if(!GroveNear(mark,at))continue;
            string label=mark==Grove.Wave&&HasBranchArt?"Incliner la branche · Télékinésie":
                mark==Grove.Clearing&&ReadyHusk?"Ramasser l’enveloppe intacte":verb;
            NativeUi.DrawBubble(hud,new((hud.Size.X-486)/2,hud.Size.Y-128),486,"E · "+label);
            return;
        }
    }
    void DrawWaveSequence()
    {
        bool demo=waveSite==Grove.Wave;
        string line=demo?string.Join("    ›    ",WaveOrder.Take(waveStep+1).Select(i=>Petals[i])):
            nearApproach?"Les feuilles se referment…":"Ne bouge plus…";
        NativeUi.DrawBubble(hud,new((hud.Size.X-490)/2,hud.Size.Y-113),490,line);
    }
    void PaintGrove(Node2D c,Grove site)
    {
        var sky=currentClimate;
        bool frost=sky==NoOoluthWeather.Climate.Frost,dark=sky==NoOoluthWeather.Climate.Darkness;
        bool play=Performing&&waveSite==site;
        float t=reduced?0:clock;
        var rim=frost?new Color("d7fcff"):dark?new Color("b1ffe6"):new Color("ffe6ab");
        var ink=new Color("341826");var sap=new Color("c48852");
        void Stem(Vector2 a,Vector2 b,float w)
        {
            c.DrawLine(a,b,ink,w+4,true);c.DrawLine(a,b,sap,w,true);
        }
        // Three silhouettes and a matching set of notches carry the cue without colour or sound.
        float rush=scenery.Ecology.Seconds-(float)scenery.Ecology.LastGroveRush;
        float progress=play?waveElapsed/waveBeat:
            site==Grove.Thicket&&rush<3?rush/.65f:Mathf.PosMod(t,8)-2;
        for(int i=0;i<3;i++)
        {
            int rank=Array.IndexOf(WaveOrder,i);
            float onset=progress-rank;
            float close=reduced?(play&&waveStep==rank?1:0):Mathf.SmoothStep(0,.35f,onset)*
                (1-Mathf.SmoothStep(3.1f,3.8f,progress-(sky==NoOoluthWeather.Climate.Transition?2-rank:rank)*.28f));
            var root=new Vector2((i-1)*108,2);
            var bud=root+new Vector2(9*(i-1),-70-(i==1?34:0));
            c.DrawTextureRect(flower,new Rect2(root-new Vector2(60,55),new(120,74)),false,new Color(.75f,.63f,.55f,.81f));
            Stem(root,bud,6);
            for(int j=0;j<=rank;j++)c.DrawLine(root+new Vector2(-9,-12-j*9),root+new Vector2(8,-16-j*9),rim,4,true);
            float width=(1-.71f*close)*(i==0?47:35);
            var bottom=bud+new Vector2(0,14);
            for(int leaf=-2;leaf<=2;leaf++)
            {
                float side=leaf*.5f;
                float height=i switch{0=>38-7*Mathf.Abs(leaf),1=>leaf==0?30:Mathf.Abs(leaf)==1?53:34,_=>61-18*Mathf.Abs(leaf)};
                var tip=bud+new Vector2(width*side+4*Mathf.Sin(t*1.6f+i),-height+close*17);
                var bend=bottom.Lerp(tip,.57f)+new Vector2(3*leaf,0);
                var half=new Vector2(width*.36f,0);
                c.DrawColoredPolygon([bottom,bend-half,tip,bend+half],ink);
                c.DrawColoredPolygon([bottom,bend-half*.84f,tip+Vector2.Down*3,bend+half*.84f],
                    new Color(leaf%2==0?"d45840":"973336").Lerp(rim,close*.68f+(dark?.2f:0)));
                c.DrawLine(bottom,tip,rim,dark?2.8f:1.6f,true);
            }
            if(frost||site==Grove.Pollen&&i==1)
                c.DrawPolyline([bud+new Vector2(-21,-9),bud+new Vector2(0,-17),bud+new Vector2(19,-6)],rim,4,true);
            if(site==Grove.Pollen||dark)
                for(int j=0;j<7;j++)
                {
                    float d=Mathf.PosMod(j*.145f+t*.34f,1);
                    c.DrawCircle(bud+new Vector2(23*Mathf.Sin(j*5+d*3),-63+115*d),2+j%2,new Color(rim,1-d*.74f));
                }
        }
        if(sky==NoOoluthWeather.Climate.Drought&&site==Grove.Wave)
        {
            for(int i=0;i<3;i++)
            {
                var a=new Vector2(32+i*27,18-i*5);
                c.DrawColoredPolygon([a,a+new Vector2(13,-11),a+new Vector2(26,-8),a+new Vector2(10,4)],sap);
                c.DrawLine(a,a+new Vector2(23,-7),rim,2,true);
            }
        }
        if(site==Grove.Wave)
        {
            var end=play&&liftedBranch?new Vector2(-6,-94):new Vector2(-14,17);
            Stem(new(-120,25),end,6);Stem(end,end+new Vector2(28,-19),3);
        }
        if(site==Grove.Thicket&&dark)
        {
            float retreat=scenery.Ecology.GroveReveal;
            for(int j=0;j<4;j++)
            {
                var eye=new Vector2(-226+j*11-54*retreat,-93-14*retreat+Mathf.Abs(j-1.5f)*3);
                c.DrawCircle(eye,6,ink);c.DrawCircle(eye,3,new Color(rim,1-retreat*.88f));
            }
        }
        if(site==Grove.Clearing||site==Grove.Pollen)
        {
            var at=new Vector2(-61,24);
            c.DrawArc(at,17,.4f,3.9f,16,ink,6,true);c.DrawArc(at,17,.4f,3.9f,16,rim,2,true);
            for(int i=-1;i<=1;i++)c.DrawCircle(at+new Vector2(i*12,-21),5,ink);
        }
        if(site==Grove.Clearing&&!inventory.Collected(NativePrologueInventory.HuskSite)&&
            (ReadyHusk||NativeProfile.NoOoluth.Folds.HasFlag(Grove.Clearing)||play&&waveStep>=2))
        {
            husk??=HuskIcon();
            float drop=play&&!reduced?Mathf.Clamp((progress-2)*.8f,0,1):1;
            var at=new Vector2(62,-77+drop*96);
            c.DrawSetTransform(at,.39f);
            c.DrawTextureRect(husk,new Rect2(-14,-28,28,56),false);
        }
    }
    bool liftedBranch;
}
