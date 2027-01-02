using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>Authoritative Art register and resolution. A failed or cancelled
/// selection changes neither mana nor the per-caster invocation allowance.</summary>
internal static class CombatArtActions
{
    internal sealed record Resolved(TacticalCombatEventDto Event, IReadOnlyList<Combatant> Targets);

    internal static bool IsNegative(Combatant holder, Domain.Combats.Tactical.TacticalCombat battle, CombatStatusEffect effect) =>
        effect.Kind is StatusEffectKind.DamageOverTime or StatusEffectKind.Stun or StatusEffectKind.Silence ||
        CombatStatusPresentation.FromSnapshot(NonVitalityStatusSnapshot.FromEffect(
            effect,holder,battle.StatusClockFor(holder.Id.Value))).Polarity=="Debuff";

    private static bool CanSoothe(Domain.Combats.Tactical.TacticalCombat battle,Combatant target) =>
        !target.IsDefeated&&(CombatArts.NegativeStatus(target,e=>IsNegative(target,battle,e))!=null||
                            !battle.HealingBlocked&&target.CurrentVitality<target.MaxVitality);

    private static IReadOnlyList<Combatant> Targets(Run run,Domain.Combats.Tactical.TacticalCombat battle,
        Combatant actor,CharacterArtDefinition art) => art.CombatSkillKey switch
    {
        CombatArts.VeilSkill => battle.Allies.Where(t=>!t.IsDefeated).ToArray(),
        CombatArts.AnalyseSkill => battle.Enemies.Where(t=>!t.IsDefeated&&
            !Domain.Combats.Tactical.TacticalCombat.IsHallHimlit(t)).ToArray(),
        CombatArts.TelekinesisSkill => battle.Enemies.Where(t=>battle.LegalTelekinesisDirections(t).Count>0).ToArray(),
        CombatArts.SoothingSkill => battle.Allies.Where(t=>CanSoothe(battle,t)).ToArray(),
        _ => []
    };

    private static string? Restriction(Run run,Domain.Combats.Tactical.TacticalCombat battle,
        Combatant actor,CharacterArtDefinition art)
    {
        if(!run.ArtsIntroduced)return "Les Arts ne sont pas encore accessibles.";
        if(actor.IsDefeated||actor.Side!=CombatantSide.Player||battle.Status!=CombatStatus.Active||
            battle.ActiveCombatantId!=actor.Id.Value||battle.TurnStateOf(actor.Id.Value).HasActed)
            return "Ce combattant n’a plus la main.";
        if(actor.IsActivationBlocked)return "Ce combattant ne peut pas utiliser d’Art.";
        if(battle.NextActionRestrictedToBasicAttack)return "Loi de l’Éloge Funèbre : seule l’attaque de base est disponible.";
        if(CombatArts.HasUsed(battle,actor))return "Un Art a déjà été utilisé par ce personnage dans ce combat.";
        if(!CharacterArts.CanUseInCombat(art,actor.SourceDefinitionKey,run.ArtsIntroduced,actor.Mana,art.CombatManaCost,[]))
            return "Mana insuffisant.";
        return null;
    }

    internal static IReadOnlyList<CombatArtRuntimeDto> Project(Run? run,Domain.Combats.Tactical.TacticalCombat battle, Combatant actor)
    {
        if(actor.Side!=CombatantSide.Player||run==null)return [];
        return CharacterArts.For(actor.SourceDefinitionKey).Where(art=>CharacterArts.IsCombatArtKey(art.CombatSkillKey)).Select(art=>
        {
            var reason=Restriction(run,battle,actor,art);
            var targets=reason is null?Targets(run,battle,actor,art):[];
            if(targets.Count==0&&reason is null)reason="Aucune cible valide.";
            var direction=art.CombatSkillKey==CombatArts.TelekinesisSkill
                ? targets.ToDictionary(t=>t.Id.Value,t=>battle.LegalTelekinesisDirections(t)) : null;
            var previews=art.CombatSkillKey==CombatArts.SoothingSkill
                ? targets.Select(t=>new TacticalTargetPreviewDto(t.Id.Value,"Heal",
                    battle.HealingBlocked?0:CombatArts.SoothingHeal(t),EffectiveManaCost:art.CombatManaCost)).ToArray():null;
            return new CombatArtRuntimeDto(art.CombatSkillKey!,art.CombatName??art.Name,battle.UsesCampaignBalance&&art.CombatSkillKey==CombatArts.AnalyseSkill?art.CombatDescription.Replace("5 points","50 points"):art.CombatDescription,art.CombatManaCost,
                art.CombatSkillKey==CombatArts.VeilSkill?"AllAllies":art.CombatSkillKey==CombatArts.AnalyseSkill?"AllEnemies":art.CombatSkillKey==CombatArts.SoothingSkill?"SingleAlly":"SingleEnemy",
                targets.Select(t=>t.Id.Value).ToArray(),reason,direction,previews);
        }).ToArray();
    }

    internal static Resolved Resolve(Run run,Domain.Combats.Tactical.TacticalCombat battle,Combatant actor,
        string key,Guid? selectedTarget,string? direction)
    {
        var art=CharacterArts.For(actor.SourceDefinitionKey).SingleOrDefault(a=>a.CombatSkillKey==key)
            ?? throw new ConflictException("Ce personnage ne maîtrise pas cet Art.");
        if(Restriction(run,battle,actor,art) is { } restriction)throw new ConflictException(restriction);

        var eligible=Targets(run,battle,actor,art);
        var target=key==CombatArts.VeilSkill
            ? (selectedTarget is null||eligible.Any(t=>t.Id.Value==selectedTarget)?actor:null)
            : key==CombatArts.AnalyseSkill&&selectedTarget is null?eligible.FirstOrDefault():eligible.FirstOrDefault(t=>t.Id.Value==selectedTarget);
        if(target==null||eligible.Count==0)throw new ConflictException("Aucune cible valide pour cet Art.");

        if(key==CombatArts.TelekinesisSkill)
        {
            if(direction is null||!battle.LegalTelekinesisDirections(target).Contains(direction,StringComparer.Ordinal))
                throw new ConflictException("Choisis un déplacement d’un rang valide.");
        }
        else if(direction!=null)throw new ConflictException("Cet Art ne demande pas de direction.");

        IReadOnlyList<Combatant> targets=key==CombatArts.VeilSkill?eligible:key==CombatArts.AnalyseSkill?[..eligible,actor]:[target];
        var before=TacticalImpactRecorder.Capture(targets,includeStateEffects:true,combat:battle);
        TacticalRankChangeDto[]? changes=null;
        switch(key)
        {
            case CombatArts.VeilSkill:
                CombatArts.ApplyVeil(battle,actor);
                break;
            case CombatArts.AnalyseSkill:
                foreach(var enemy in eligible)run.LearnAnalyzedEnemy(enemy.SourceDefinitionKey);
                actor.GainGuard(battle.UsesCampaignBalance?CampaignCombatBalance.AnalysisGuard:5);
                break;
            case CombatArts.TelekinesisSkill:
                var moved=battle.Telekinesis(target,direction!);
                if(moved==null)throw new ConflictException("Ce déplacement est impossible.");
                changes=[TacticalRankChangeDto.FromDomain(moved)];
                break;
            case CombatArts.SoothingSkill:
                CombatArts.Soothe(battle,target,e=>IsNegative(target,battle,e));
                break;
            default: throw new DomainException("Art inconnu.");
        }
        // Every possible rejection is above this point. Only a successful
        // invocation uses the character's shared one-Art allowance and Mana.
        actor.SpendMana(art.CombatManaCost);
        CombatArts.MarkUsed(battle,actor);
        var name=art.CombatName??art.Name;
        var impacts=TacticalImpactRecorder.Diff(before,targets,combat:battle);
        var visual=key==CombatArts.AnalyseSkill?"grimoire":"magic";
        return new(TacticalCombatEventDto.Skill(actor.Id.Value,actor.DisplayName,key,name,target.Id.Value,
            impacts,visual:visual) with{RankChanges=changes,ThreatenedTargetIds=(key==CombatArts.AnalyseSkill?eligible:targets).Select(t=>t.Id.Value).ToArray()},targets);
    }
}
