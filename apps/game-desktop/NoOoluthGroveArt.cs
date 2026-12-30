using Piece=FieldPiece;
using Godot;
using Grove=NoOoluthProgress.Grove;

public partial class NoOoluth
{
    readonly Dictionary<Grove,Node2D> grovePlants=[];
    AudioStreamPlayer rustle=null!;
    Texture2D husk=null!;
    static readonly Piece[] OpenLeaves=[Piece.Fan,Piece.Heart,Piece.Blade],FoldedLeaves=[Piece.FanBud,Piece.HeartBud,Piece.BladeBud];
    void BuildGrove()
    {
        rustle=new AudioStreamPlayer{Bus=GameAudio.Effects,Stream=GD.Load<AudioStreamWav>("res://assets/audio/cues/foliage.wav"),VolumeDb=-13};
        AddChild(rustle);
        foreach(var (mark,at,_) in GroveSites)
        {
            var plant=new Node2D{TextureFilter=TextureFilterEnum.LinearWithMipmaps,Name="Membrane"+mark,Position=at,Visible=false,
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
            if(plant.Visible)plant.QueueRedraw();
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
        var ink=new Color("341826");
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
            FieldArt.Paint(c,Piece.Foliage,root+new Vector2(0,7),110,48,.9f,tint:new Color("af9164"));
            float height=i==1?148:124;
            float sway=.034f*Mathf.Sin(t*1.6f+i);
            var light=frost?new Color(.83f,1.26f,1.51f):dark?new Color(1.23f,1.18f,1.12f):Colors.White;
            if(close<1)FieldArt.Paint(c,OpenLeaves[i],root,119,height,.94f,sway,new Color(light,1-close));
            if(close>0)FieldArt.Paint(c,FoldedLeaves[i],root,93,height-9,.94f,sway,new Color(light,close));
            for(int j=0;j<=rank;j++)
                FieldArt.Cord(c,root+new Vector2(-7,-12-j*7),root+new Vector2(8,-16-j*7),5,new Color(1.8f,2,2));
            if(frost||site==Grove.Pollen&&i==1)
                FieldArt.Paint(c,Piece.Pollen,bud,90,64,tint:rim);
            if(site==Grove.Pollen||dark)
                for(int j=0;j<7;j++)
                {
                    float d=Mathf.PosMod(j*.145f+t*.34f,1);
                    c.DrawCircle(bud+new Vector2(23*Mathf.Sin(j*5+d*3),-63+115*d),2+j%2,new Color(rim,1-d*.74f));
                }
        }
        if(site==Grove.Wave)
        {
            if(sky==NoOoluthWeather.Climate.Drought)FieldArt.Paint(c,Piece.Pods,new(74,10),94,47);
            float tilt=play&&liftedBranch?-.8f:0;
            FieldArt.Paint(c,Piece.Fork,new Vector2(-128,22)+Vector2.Right.Rotated(tilt)*70,152,74,.68f,tilt+.25f);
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
            FieldArt.Paint(c,Piece.Print,new(-61,24),57,53,angle:-.35f);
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
