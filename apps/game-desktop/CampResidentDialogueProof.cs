using Godot;
using System.Text.Json;

public partial class Camp
{
    // Navigate the ordinary E/Enter/Escape interaction, not a bespoke test window.
    void VerifyResidentDialogues()
    {
        int initialPhase=phase;
        var initialPos=pos;
        var initialName=NativeProfile.Name;
        float initialSilasClock=silasClock;
        string initialObjective=ObjectiveText;
        string initialBag=JsonSerializer.Serialize(NativeProfile.Inventory.Export());
        try
        {
            foreach(var id in new[]{"iria","silas","nora"})
            {
                NativeProfile.Name="Éloïse";
                var resident=data.GetProperty("residents").EnumerateArray().Single(r=>Str(r,"id")==id);
                var script=data.GetProperty(id+"Dialogue").EnumerateArray().ToArray();
                var expected=script.SelectMany(line=>
                {
                    bool hero=Str(line,"speaker")=="porteur";
                    return NativeUi.Paginate(NativeProfile.Dialogue(Str(line,"text"))).Select(text=>
                        new Page(hero?"Porteur":Str(resident,"name"),text,
                            hero?Str(data.GetProperty("portraits"),"porteur"):Str(resident,"portrait")));
                }).ToArray();
                if(script.Length!=(id=="nora"?6:5)||expected.Length<5||!expected.Any(p=>p.Text.Contains("Éloïse"))||
                   !expected.Any(p=>p.Name=="Porteur")||!expected.Any(p=>p.Name==Str(resident,"name"))||
                   expected.Any(p=>string.IsNullOrWhiteSpace(p.Text)||p.Text.Contains("[[PLAYER]]")||
                       p.Text.Split('\n').Length>3||p.Portrait==null||!ResourceLoader.Exists(p.Portrait)))
                    throw new Exception("Contrat de texte/portrait du Camp : "+id);
                var actor=actors.Single(a=>a.Id==id);
                silasClock=id=="silas"?4.8f:initialSilasClock;
                Layout();
                var candidates=new[]{Vector2.Left,Vector2.Right,Vector2.Up,Vector2.Down};
                bool found=false;
                foreach(var direction in candidates)
                {
                    var point=InteractionFoot(actor)+direction*48;
                    if(!grid.Can(point))continue;
                    pos=point;Layout();
                    if(Nearby()?.Id==id){found=true;break;}
                }
                if(!found)throw new Exception("Appui d’interaction absent : "+id);
                void Open()
                {
                    _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
                    if(dialog!=id||ConversationActive||!pages.SequenceEqual(expected))
                        throw new Exception("Dialogue incomplet ou absent : "+id);
                }
                Open();
                _Input(new InputEventKey{Keycode=Key.Escape,Pressed=true});
                if(dialog!=""||pages.Count!=0||phase!=initialPhase)throw new Exception("Annulation incorrecte : "+id);
                Open();
                for(int i=0;i<expected.Length;i++)
                {
                    if(page!=i)throw new Exception("Page perdue : "+id);
                    pageTime=999;
                    _Input(new InputEventKey{Keycode=Key.Enter,Pressed=true});
                }
                if(dialog!=""||pages.Count!=0||phase!=initialPhase||ObjectiveText!=initialObjective||
                   JsonSerializer.Serialize(NativeProfile.Inventory.Export())!=initialBag)
                    throw new Exception("Conversation optionnelle modifiant la progression : "+id);
                Open();Dismiss(); // replay after completion
                GD.Print($"CAMP_RESIDENT_DIALOGUE_OK : {id}, phase {phase}, {expected.Length} pages, portraits, nom, annulation et reprise.");
            }
        }
        finally
        {
            NativeProfile.Name=initialName;pos=initialPos;silasClock=initialSilasClock;
            Dismiss();Layout();
        }
    }
}
