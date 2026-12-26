using Godot;

public partial class NoOoluth
{
    void VerifyPassage()
    {
        var bank=terrain.PlayableById[BasinId];
        for(int x=908;x<=1540;x++)
            CheckClimate(bank.Can(bank.Origin+NoOoluthColossus.Shore(x)*BasinScale,NoOoluthTerrain.Ground),"Fuite hors de la berge à "+x);
        pose=new(BasinAt(646,720),NoOoluthTerrain.Ground);
        CheckClimate(terrain.Can(Foot,Height),"Départ de la démo hors sol");
        List<string> phases=[];
        PassagePhase+=phases.Add;
        Layout(0,0);Layout(0,.05f);
        var creature=colossus??throw new InvalidOperationException("Survol absent");
        CheckClimate(scenery.PassageBound(true),"Lac et végétation non liés au survol");
        cartography.OpenMap();
        var elapsed=creature.Seconds;
        Layout(0,.06f);
        CheckClimate(creature.Seconds==elapsed,"Temps écoulé sous la carte");
        cartography.CloseMap();
        var start=Foot;
        TestWalk(BasinAt(868,758));
        CheckClimate(Foot.DistanceTo(start)>300&&colossus==creature,"Exploration interrompue");
        for(int i=0;i<580;i++)AdvancePassage(.1f);
        CheckClimate(colossus==null&&scenery.PassageBound(false)&&phases.SequenceEqual(new[]{"approche","envol","ombre","regard","retrait","lumiere","fin"}),"Repères du passage "+string.Join(",",phases));
        witnessed=false;
        AdvancePassage(.01f);
        CheckClimate(colossus!=null&&ApplyClimate(NoOoluthWeather.Climate.Frost),"Passage au gel indisponible");
        Layout(0,.05f);
        CheckClimate(colossus==null&&phases.Last()=="interrompu"&&terrain.Can(Foot,Height),"Survol non libéré au gel");
        PassagePhase-=phases.Add;
        GD.Print("NOOOLUTH_PASSAGE_OK : berge, pause, marche, 7 phases, fin unique et interruption au gel.");
    }
}
