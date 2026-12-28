using Godot;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats.Tactical;
using System.Text.Json;

internal static class ExperienceProof
{
    static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }

    internal static void Verify()
    {
        var rules=new ExperienceRules([1000,2000,3500],new Dictionary<string,int>{{"test",25}});
        string[] grades=["Common","Uncommon","Rare","Epic","Legendary","Chromatic"];
        decimal[] factors=[1,1.25m,1.75m,2.25m,2.75m,3.25m];
        for(int level=1;level<=7;level++)
        for(int i=0;i<grades.Length;i++)
            Check(rules.Enemy("test",level,grades[i])==Math.Round(25*(1+.15m*(level-1))*factors[i],MidpointRounding.AwayFromZero),
                "Rareté ou niveau incorrect.");
        Check(rules.Enemy("test",3,"Rare")==57&&rules.Enemy("test",7,"Legendary")==131&&
            rules.Victory(180,45)==234&&rules.Victory(180,-3)==180,"Arrondi ou plafond incorrect.");
        var bag=new NativePrologueInventory();
        var xp=bag.Experience;
        xp.Discover("first",DiscoveryKind.Quest,["porteur"],985);
        xp.Discover("second",DiscoveryKind.Quest,["mina"],3000);
        xp.Discover("third",DiscoveryKind.Quest,["thomas"],1000);
        var secret=xp.Discover("lake.chest",DiscoveryKind.SeasonalSecret,["porteur","mina","thomas","mina"]);
        Check(secret.Select(x=>x.Amount).SequenceEqual([40,140,80])&&xp.Read("porteur").Remainder==25&&
            xp.Read("porteur").Available==1&&xp.Read("mina").Available==2&&xp.Read("mane").Total==0,
            "Partage, surplus ou personnage absent incorrect.");
        var before=bag.Export();
        var save=JsonSerializer.Deserialize<NativePrologueInventory.Snapshot>(JsonSerializer.Serialize(before))!;
        var restored=NativePrologueInventory.Restore(save);
        Check(NativePrologueInventory.Equivalent(before,restored.Export())&&
            restored.Experience.Discover("lake.chest",DiscoveryKind.SeasonalSecret,["mane","porteur"]).Count==0,
            "Secret attribué deux fois au retour de saison.");
        Check(NativePrologueInventory.Restore(save with { Experience=null }).Experience.Read("mina").Total==0,
            "Ancienne sauvegarde refusée.");
        var bad=save.Experience!.Heroes[0] with {Available=99};
        Check(!NativePrologueInventory.Valid(save with{Experience=save.Experience with {Heroes=[bad]}}),"Solde impossible accepté.");
        var tree=HeroTalentTrees.For("character.player.self")!;
        var selection=tree.Rings[0].First(t=>t.Requires.Count==0).Talent.Key;
        xp.SelectTalents("porteur",[selection],false);
        Check(xp.Read("porteur").Available==0&&xp.Read("porteur").Total==1025,"Coût du talent.");
        try{xp.SelectTalents("porteur",[],true);throw new Exception("Changement en combat.");}catch(ConflictException){}
        try{new JourneyExperience().SelectTalents("porteur",[selection],false);throw new Exception("Talent gratuit.");}catch(ConflictException){}
        var spent=NativePrologueInventory.Restore(bag.Export());
        Check(spent.Experience.Read("porteur").Talents.Single()==selection,"Talent perdu à la reprise.");
        spent.IntroduceArtsFromStory();
        var built=PrologueFollyEncounter.Start("Test",DateTimeOffset.UtcNow,spent);
        Check(built.PlayerSnapshot!.Characters.First().TalentKeys.SequenceEqual([selection])&&
            built.RequireActiveTacticalCombat().PorteurTalentProgression.Level==2,"Investissement absent du combat.");
        xp.SelectTalents("porteur",[],false);
        Check(xp.Read("porteur").Available==1,"Point non restitué.");
        var lone=new NativePrologueInventory();
        lone.Collect(NativePrologueInventory.CrystalSites[0],["porteur"]);
        Check(lone.Experience.Read("porteur").Total==10&&lone.Experience.Read("mina").Total==0,"Recrutement anticipé.");
        foreach(string key in new[]{"porteur","mane","thomas","mina"})
        {
            var full=new JourneyExperience();
            full.Discover("end",DiscoveryKind.Quest,[key],100000);
            var plan=full.PlanTalents(key);
            Check(plan.Level==1&&plan.Hero.Available==8,"Niveau attribué sans investissement.");
            while(plan.Hero.Available>0&&plan.Choices.Length>0)
            {
                var choice=plan.Choices.First();
                var next=full.PlanTalents(key,[..plan.Hero.Talents,choice.Talent.Key]);
                Check(next.Hero.Available==plan.Hero.Available-1&&next.Level==1+next.Hero.Talents.Length,
                    "Coût du final ou niveau de combat incorrect.");
                plan=next;
            }
            Check(plan.Hero.Talents.Contains(HeroTalentTrees.For(plan.Hero.Owner)!.Capstone!.Key)
                &&full.Read(key).Talents.Length==0,"Parcours incomplet ou modifié avant validation.");
        }
        GD.Print("JOURNEY_XP_OK");
        VerifyContributions();
    }

    static void VerifyContributions()
    {
        var start=PrologueFollyEncounter.Preview().View;
        var team=start.Allies.Select(u=>u.Combatant).ToDictionary(c=>c.SourceDefinitionKey);
        Guid hero=team["character.player.self"].Id,priest=team["character.mane"].Id,
             sage=team["character.thomas"].Id,mina=team["character.mina"].Id;
        var enemy=start.Enemies.First().Combatant.Id;
        var end=start with {Status="Completed",Enemies=start.Enemies.Select(e=>e with{
            Combatant=e.Combatant with{CurrentVitality=0}}).ToArray()};
        var rewards=new JourneyExperience();
        var meter=new CombatExperience(start);
        TacticalCombatEventDto scan=new("Skill",sage,"Satyr",CombatArts.AnalyseSkill,"Analyse",enemy,[]);
        meter.Observe([new("Skill",hero,"Porteur",null,null,enemy,[new(enemy,32,false)]),
            new("Item",mina,"Mina",null,null,hero,[new(hero,0,false)]),scan,scan,
            new("Skill",priest,"Hizumi",null,null,hero,[new(hero,0,false,GuardGranted:12)]),
            new("Skill",enemy,"Veilleur",null,null,hero,[new(hero,23,false,GuardAbsorbed:12)]),
            new("Skill",priest,"Hizumi",null,null,hero,[new(hero,-23,false)])],end);
        foreach(var status in new[]{"Failed","Fled","Active"})
            Check(meter.Commit(rewards,"trial",end with{Status=status}).Count==0,"Récompense sans victoire.");
        var preview=meter.Preview(rewards,"trial",end);
        Check(rewards.Export()==null&&preview.Count==4&&preview.All(p=>p.BaseAmount==60&&p.NextCost==1000),
            "Aperçu de victoire invalide ou appliqué prématurément.");
        var gains=meter.Commit(rewards,"trial",end);
        Check(gains.Select(g=>g.Amount).SequenceEqual(preview.Select(g=>g.Amount))&&
            meter.Preview(rewards,"trial",end).Count==0,"Aperçu différent du gain enregistré.");
        Check(gains.Count==4&&rewards.Read("porteur").Total==78&&rewards.Read("mane").Total==78&&
            rewards.Read("thomas").Total==66&&rewards.Read("mina").Total==60&&
            meter.Commit(rewards,"trial",end).Count==0,"Attribution ou plafond incorrect.");
        var down=start with {Allies=start.Allies.Select(u=>u.Combatant.Id==mina?
            u with{Combatant=u.Combatant with{CurrentVitality=0}}:u).ToArray()};
        var ko=new CombatExperience(down);
        var outcome=end with {Allies=down.Allies.Select(u=>u.Combatant.Id==hero?
            u with{Combatant=u.Combatant with{CurrentVitality=0}}:u).ToArray()};
        ko.Observe([new("Skill",hero,"Porteur",null,null,enemy,[new(enemy,32,false)])],outcome);
        var final=ko.Commit(new JourneyExperience(),"test.ko",outcome);
        Check(final.Count==3&&!final.Any(g=>g.Owner=="character.mina")&&
            final.Single(g=>g.Owner=="character.player.self").Amount==78,"Éligibilité après K.O.");
        var ticks=new CombatExperience(start);
        ticks.Observe([new("Tick",enemy,"Veilleur",null,null,enemy,
            [new(enemy,32,false,PeriodicEffect:new("Feu",[mina]))])],end);
        Check(ticks.Commit(new JourneyExperience(),"test.periodic",end)
            .Single(g=>g.Owner=="character.mina").Amount==78,"Crédit de dégâts périodiques.");
        GD.Print("CONTRIBUTION_XP_OK");
    }
}

internal sealed partial class ExplorerNotebook
{
    internal static async void VerifyExperience(Control parent)
    {
        try
        {
            var bag=new NativePrologueInventory();
            bag.Experience.Discover("before",DiscoveryKind.Quest,["mane"],990);
            var open=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
            parent.AddChild(open);
            NativePrologueInventory? saved=null;
            var book=new ExplorerNotebook(open,()=>Party("Porteur",4,bag),
                ()=>saved=NativePrologueInventory.Restore(bag.Export()),inventory:()=>bag);
            parent.AddChild(book);
            async Task Frame()=>await parent.ToSignal(parent.GetTree(),SceneTree.SignalName.ProcessFrame);
            void Press(string prefix)=>book.details.FindChildren("*","Button",true,false).OfType<Button>()
                .First(b=>b.Name.ToString().StartsWith(prefix)&&!b.Disabled).EmitSignal(Button.SignalName.Pressed);
            bag.ObservePriestessInscription();
            await Frame();await Frame();
            if(!book.discovery.IsVisibleInTree()||book.pointOwner!="character.mane")throw new Exception("Notification absente.");
            open.EmitSignal(Button.SignalName.Pressed);
            await Frame();await Frame();
            if(book.page!=TalentsPage||book.selected!=1||book.discovery.Visible||book.details.Size.Y>580)
                throw new Exception($"Ouverture de la fiche du palier incorrecte ({book.page}, {book.selected}, {book.details.Size}).");
            Press("OpenTalents");Press("Choose-");
            if(bag.Experience.Read("mane").Available!=1||saved!=null)throw new Exception("Dépense sans confirmation.");
            Press("CommitTalents");
            if(saved?.Experience.Read("mane") is not {Available:0,Remainder:10,Talents.Length:1})
                throw new Exception("Choix de talent perdu à la reprise.");
            Press("OpenTalents");Press("ResetTalents");Press("CancelTalents");
            if(bag.Experience.Read("mane").Available!=0)throw new Exception("Annulation incorrecte.");
            Press("OpenTalents");Press("ResetTalents");Press("CommitTalents");
            if(saved.Experience.Read("mane").Available!=1)throw new Exception("Redistribution incorrecte.");
            saved.ObservePriestessInscription();
            if(saved.LatestDiscovery!=null||saved.Experience.Read("mane").Total!=1010)
                throw new Exception("Découverte répétée après rechargement.");
            GD.Print("NOTEBOOK_XP_OK");parent.GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());parent.GetTree().Quit(1);}
    }
}
