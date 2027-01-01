using Godot;
using static ExpeditionUi;

internal sealed partial class ExplorerNotebook
{
    internal Control PauseView(Control host,Action resume)
    {
        var c=Region(host,0,0,1672,941);
        Wash(c,0,0,1672,941,"0c081837");
        var shade=GD.Load<Texture2D>("res://assets/combat-tome/indigo.webp");
        Pic(c,shade,0,0,458,742,true).Modulate=new Color(1,1,1,.85f);
        Wash(c,0,0,458,742,"100d2090");
        L(c,"Le Tome des Silences",65,48,355,51,28,Brass);
        L(c,"Pause",62,99,350,98,68);
        int y=222;
        void Link(string label,int target)
        {
            var b=B(c,label,60,y,344,63,()=>
            {
                if(!host.Visible||IsOpen)return;
                resume();
                if(target==QuestsPage)questSelected=null;
                OpenTo(target,fromPause:true);
            },29);
            b.Name="Pause-"+target;y+=73;
        }
        Link("Équipe",0);Link("Équipement",2);Link("Inventaire",3);
        if(readQuests!=null)
        {
            Link("Quêtes",QuestsPage);
            var all=readQuests();string id=inventory().Quests.EffectiveActive(all);
            if(all.FirstOrDefault(e=>e.Id==id&&e.Open) is {} quest)
            {
                Panel(c,1140,58,468,279);
                L(c,"QUÊTE SUIVIE",1164,76,399,39,17,Brass);
                L(c,quest.Title,1164,112,414,82,30,Ivory,false,true);
                L(c,quest.Objective,1164,195,414,122,19,Mute,false,true);
            }
        }
        Link("Archives",DiscoveriesPage);Link("Commandes",ControlsPage);
        // Keep the real common Arts command accessible by mouse after removing
        // the redundant top navigation. Resume first, then execute its signal.
        if(inventory().ArtsIntroduced&&launcher.GetParent().FindChild("HorizonArtsAction",false,false) is Button arts)
        {
            var b=B(c,"Arts",60,y,344,63,()=>
            {
                if(!host.Visible||IsOpen)return;
                resume();
                Callable.From(()=>{if(GodotObject.IsInstanceValid(arts)&&!arts.Disabled)arts.EmitSignal(Button.SignalName.Pressed);}).CallDeferred();
            },29);b.Name="Pause-Arts";
        }
        Wash(c,0,742,1672,199,"110e21ec");Wash(c,0,742,1672,1,"d7ad705c");
        int x=65;
        foreach(var entry in entries())
        {
            Pic(c,Portrait(entry,"face"),x,762,87,87);
            L(c,entry.Name,x+105,759,269,51,26,Brass);
            L(c,$"{entry.Vitality}/{entry.Stats.MaxVitality} PV    {entry.Mana}/{entry.Stats.Mana} PM",x+105,810,270,36,19);
            x+=386;
        }
        return c;
    }
}
