using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using Unit = Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;

internal static class BattleReplayChecks
{
    internal static void Verify()
    {
        var before=SideBattleSession.Start("melee").View;
        var ally=before.Allies.First();
        var victim=before.Enemies.First();
        var id=ally.Combatant.Id;
        var enemy=victim.Combatant.Id;
        var move=TacticalCombatEventDto.Move(id,ally.Combatant.DisplayName,SideBattleRank.Middle,SideBattleRank.Front);
        var impact=new TacticalCombatEventDto("Skill",enemy,victim.Combatant.DisplayName,"test","Test",id,
            [new(id,12,false,GuardAbsorbed:3,GuardGranted:4)],RankChanges:[new(id,"middle","back")],
            HallSconcesExtinguishedBy:id,SentinelSeal:new(enemy,["front","middle"],"back"));
        var summoned=victim with { Combatant=victim.Combatant with { Id=Guid.NewGuid(),CurrentVitality=15 } };
        var spawn=impact with { Impacts=[],RankChanges=null,HallSconcesExtinguishedBy=null,SentinelSeal=null,SpawnedId=summoned.Combatant.Id };
        var after=before with {
            Allies=before.Allies.Select(u=>u.Combatant.Id==id?u with { Rank="back",Combatant=u.Combatant with {
                CurrentVitality=u.Combatant.CurrentVitality-12,Guard=1 }}:u).ToArray(),
            Enemies=[..before.Enemies,summoned],HallSconcesExtinguished=true,
            SentinelSeals=[impact.SentinelSeal!] };
        var replay=BattleReplay.Open(after,[move,impact,spawn]);
        Unit Find(Guid key)=>replay.Units.Single(u=>u.Combatant.Id==key);
        if(Find(id).Rank!="front"||Find(id).Combatant.CurrentVitality!=ally.Combatant.CurrentVitality||
            replay.Units.Any(u=>u.Combatant.Id==summoned.Combatant.Id)||replay.Sconces||replay.Seals.Count!=0)
            throw new Exception("Le début de la relecture contient déjà la fin du tour.");
        replay.Contact(move); replay.Finish(move,after,[]);
        if(Find(id).Rank!="middle")throw new Exception("Le déplacement ne survit pas à la fin de son animation.");
        replay.Contact(impact);
        if(Find(id).Combatant.CurrentVitality!=ally.Combatant.CurrentVitality-12||
           Find(id).Combatant.Guard!=1||Find(id).Rank!="middle"||!replay.Sconces||replay.Seals.Count!=1)
            throw new Exception("L’impact doit mettre à jour l'état affiché sans précipiter le déplacement.");
        replay.Finish(impact,after,[spawn]);
        if(Find(id).Rank!="back")throw new Exception("Le changement de rang imposé a été perdu.");
        replay.Contact(spawn);replay.Finish(spawn,after,[]);
        if(Find(summoned.Combatant.Id).Combatant.CurrentVitality!=15)
            throw new Exception("Le renfort doit devenir visible à son événement.");
        var release=impact with { SkillKey="skill.hall.sentinel.seal.release",Impacts=[],RankChanges=null,SentinelSeal=null,GroundRanks=["front","middle"] };
        replay.Contact(release);replay.Finish(release,after,[]);
        if(replay.Seals.Count!=0)throw new Exception("Le sceau doit disparaître à la libération, même sans cible.");
        var resume=BattleReplay.Open(after,[]);
        if(!resume.Sconces||resume.Seals.Count!=1||resume.Units.Count!=after.Allies.Count+after.Enemies.Count)
            throw new Exception("Une reprise sans événement doit conserver le dernier état réel.");
        Godot.GD.Print("SIDE_BATTLE_REPLAY_OK");
    }
}
