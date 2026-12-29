using Godot;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

internal static class MinaDreamProof
{
    internal static void Verify()
    {
        var bag=new NativePrologueInventory();
        var before=bag.Export();
        var session=new MinaDreamBattleSession(bag);
        var initial=session.View;
        var mina=initial.Allies.Single().Combatant;
        if(mina.AttackPower!=12||mina.MagicAttack!=8||mina.MaxVitality!=85||mina.MaxMana!=85||
            mina.Defense!=7||mina.MagicDefense!=8||mina.Speed!=13||mina.Focus!=5||mina.Guard!=0)
            throw new Exception("Le profil de départ de Mina doit changer uniquement ses deux attaques.");
        var enemy=initial.Enemies.Single();
        var e=enemy.Combatant;
        if(initial.Allies.Single().Combatant.SourceDefinitionKey!="character.mina"||enemy.Level!=17||enemy.Rank!="middle"||
            e.Rarity!="Legendary"||e.MaxVitality!=8500||e.MaxMana!=2200||e.Guard!=75||e.AttackPower!=145||
            e.Defense!=100||e.MagicAttack!=175||e.MagicDefense!=135||e.Speed!=140||e.Focus!=5||
            e.NaturalEmotionalRegister!="darkness"||e.Skills.Count!=1)
            throw new Exception("Fiche exacte de l'Œil ou solitude de Mina non respectée.");
        var skill=e.Skills.Single();
        if(skill.DisplayName!="Regard infini"||skill.Cooldown!=6||skill.ManaCost!=0)
            throw new Exception("Regard infini : coût ou recharge incorrect.");
        session.MoveMinaBack();session.MoveEyeForward();
        if(session.View.Allies.Single().Rank!="back"||session.View.Enemies.Single().Rank!="front")
            throw new Exception("Rangs du prélude incorrects.");
        var attack=session.Attack();
        if(attack.Visual!=TacticalActionVisual.MinaBear||initial.Allies.Single().BasicAttack?.Category!="Physical"||session.View.Allies.Single().Rank!="back"||session.View.Enemies.Single().Rank!="front")
            throw new Exception("L’attaque de base de Mina doit être physique, même dans le rêve.");
        int hp=session.View.Allies.Single().Combatant.CurrentVitality;
        var gaze=session.Gaze();
        var end=session.View;
        if(end.Status!="ScriptedDefeat"||end.Allies.Single().Combatant.CurrentVitality!=hp||
            !end.Allies.Single().Combatant.StatusEffects.Any(s=>s.Key==MinaDreamEye.Illusion)||
            end.Enemies.Single().Combatant.Mana!=2200||end.Enemies.Single().SkillCooldowns.GetValueOrDefault(MinaDreamEye.GazeKey)!=6||
            end.CanFlee||gaze.Impacts.Any(i=>i.VitalityDelta!=0))
            throw new Exception("Illusion infinie : défaite non létale, immobilisation ou recharge incorrecte.");
        if(!System.Text.Json.JsonSerializer.Serialize(before).Equals(System.Text.Json.JsonSerializer.Serialize(bag.Export()),StringComparison.Ordinal))
            throw new Exception("Le rêve a modifié la progression réelle.");
        GD.Print("MINA_DREAM_COMBAT_OK : fiche exacte, mouvement, attaque, illusion sans dégâts et défaite scénarisée.");
    }
}
