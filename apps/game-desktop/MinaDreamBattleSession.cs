using Leds.Catalog.Domain.Npcs;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Order=SideBattleSession.Order;

// Independent dream simulation uses the normal tactical aggregate and replay DTOs.
// It is never attached to the real Run or its inventory.
internal sealed class MinaDreamBattleSession : IBattleSession
{
    readonly TacticalCombat fight;
    readonly Combatant mina,eye;
    int beat;
    public TacticalCombatRuntimeDto View {get;private set;}
    public IReadOnlyList<TacticalCombatEventDto> Opening=>[];
    internal MinaDreamBattleSession(NativePrologueInventory inventory)
    {
        var stats=HallStarterRoster.Create().Single(e=>e.Slug=="mina").Stats;
        int maxHp=inventory.MaxVitalityFor("mina");int maxMana=stats.Mana;
        mina=Combatant.Create(CombatantId.New(),"character.mina","Mina Omoncul",CombatantSide.Player,"Protagonist",
            maxHp,Math.Max(1,inventory.VitalityFor("mina")),stats.StartingGuard,stats.StartingGuard,inventory.ManaFor("mina"),0,
            MinaCombatKit.Skills([]),attackPower:stats.AttackPower,defense:stats.Defense,speed:stats.Speed,focus:stats.Focus,
            maxMana:maxMana,magicAttack:stats.MagicAttack,magicDefense:stats.MagicDefense,sourceDefinitionKey:"character.mina",
            naturalEmotionalType:EmotionalType.Folie);
        eye=MinaDreamEye.Create();
        var matrix=EmotionalAffinityMatrixSnapshot.Create("mina-dream-neutral",
            from a in Enum.GetValues<EmotionalType>() from d in Enum.GetValues<EmotionalType>()
            select new EmotionalAffinityRuleSnapshot(a,d,DamageEffectiveness.Neutral,1));
        fight=TacticalCombat.Create(CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(mina,new SideBattlePosition(SideBattleRank.Middle,0))],[(eye,new SideBattlePosition(SideBattleRank.Middle,0))],
            DateTime.UtcNow,emotionalAffinityMatrix:matrix);
        View=Project();
    }
    TacticalCombatRuntimeDto Project()
    {
        var v=TacticalCombatRuntimeDto.FromDomain(fight);
        // No player command, no consumable, no manual escape during a narrative duel.
        return v with {CanFlee=false,Allies=v.Allies.Select(u=>u with {
            LegalMoveRanks=[],BasicAttack=u.BasicAttack is {} a?a with {UnavailableReason="Combat scénarisé",LegalTargetIds=[]}:null,
            BasicGuard=u.BasicGuard is {} g?g with {UnavailableReason="Combat scénarisé",LegalTargetIds=[]}:null
        }).ToArray()};
    }
    TacticalCombatEventDto Move(Combatant actor,SideBattleRank rank,int expected)
    {
        if(beat!=expected)throw new InvalidOperationException("Ordre du rêve invalide.");
        var previous=fight.RankOf(actor);fight.StageMinaDreamRank(actor,rank);beat++;View=Project();
        return TacticalCombatEventDto.Move(actor.Id.Value,actor.DisplayName,rank,previous);
    }
    internal TacticalCombatEventDto MoveMinaBack()=>Move(mina,SideBattleRank.Back,0);
    internal TacticalCombatEventDto MoveEyeForward()=>Move(eye,SideBattleRank.Front,1);
    internal TacticalCombatEventDto Attack()
    {
        if(beat!=2)throw new InvalidOperationException("Ordre du rêve invalide.");
        var skill=TacticalBasicAttack.For(mina);
        var before=TacticalImpactRecorder.Capture([eye],true,fight);
        var resolution=new CombatSkillEffectResolver().Resolve(fight,mina,skill,[eye]);
        var impact=TacticalImpactRecorder.Diff(before,[eye],resolution.LogEntries,fight);
        beat++;View=Project();
        return TacticalCombatEventDto.Skill(mina.Id.Value,mina.DisplayName,skill.Key,skill.DisplayName,eye.Id.Value,impact,visual:TacticalActionVisual.ForSkill(skill,actor:mina));
    }
    internal TacticalCombatEventDto Gaze()
    {
        if(beat!=3)throw new InvalidOperationException("Ordre du rêve invalide.");
        var before=TacticalImpactRecorder.Capture([mina],true,fight);
        fight.ResolveMinaDreamGaze();
        var impact=TacticalImpactRecorder.Diff(before,[mina],[],fight);
        beat++;View=Project();
        return TacticalCombatEventDto.Skill(eye.Id.Value,eye.DisplayName,MinaDreamEye.GazeKey,"Regard infini",mina.Id.Value,impact,visual:"regard-infini") with {Automatic=true};
    }
    public Task<TacticalCombatResponse> Send(Order command)=>throw new InvalidOperationException("Combat entièrement scénarisé.");
}
