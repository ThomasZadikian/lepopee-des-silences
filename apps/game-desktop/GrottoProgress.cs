/// <summary>Single authored encounter, independent from the random Folie
/// meter. Pending is durable before combat, victory commits the event once.</summary>
internal sealed class GrottoProgress
{
    internal enum EncounterState { Unseen, Pending, Resolved }
    internal sealed record Snapshot(bool Presented,bool RunesObserved,bool RunesAnalyzed,EncounterState Encounter,bool AftermathComplete=false);
    internal bool Presented {get;private set;}
    internal bool RunesObserved {get;private set;}
    internal bool RunesAnalyzed {get;private set;}
    internal EncounterState Encounter {get;private set;}
    internal bool Pending=>Encounter==EncounterState.Pending;
    internal bool Resolved=>Encounter==EncounterState.Resolved;
    internal bool AftermathComplete {get;private set;}
    internal bool AftermathPending=>Resolved&&!AftermathComplete;
    internal bool DoorUnlocked=>AftermathComplete;
    internal bool PlantTriggered=>Encounter!=EncounterState.Unseen;
    internal void Present()=>Presented=true;
    internal void ObserveRunes(){if(Presented)RunesObserved=true;}
    internal bool Analyze()
    {
        if(!Presented||!RunesObserved||RunesAnalyzed)return false;
        RunesAnalyzed=true;return true;
    }
    internal bool Begin()
    {
        if(!Presented||PlantTriggered)return false;
        Encounter=EncounterState.Pending;return true;
    }
    internal void Escape()
    {
        if(!Pending)throw new InvalidOperationException("Rencontre non déclenchée.");
        Encounter=EncounterState.Unseen;
    }
    internal bool Complete()
    {
        if(!Pending)return false;
        Encounter=EncounterState.Resolved;return true;
    }
    internal bool FinishAftermath()
    {
        if(!AftermathPending)return false;
        AftermathComplete=true;return true;
    }
    internal Snapshot? Export()=>Presented?new(Presented,RunesObserved,RunesAnalyzed,Encounter,AftermathComplete):null;
    internal static bool Valid(Snapshot? s)=>s is null||s.Presented&&(!s.RunesAnalyzed||s.RunesObserved)&&Enum.IsDefined(s.Encounter)&&(!s.AftermathComplete||s.Encounter==EncounterState.Resolved);
    internal void Restore(Snapshot? s)
    {
        if(!Valid(s))throw new InvalidDataException("Progression de la grotte invalide.");
        Presented=s?.Presented??false;RunesObserved=s?.RunesObserved??false;RunesAnalyzed=s?.RunesAnalyzed??false;
        Encounter=s?.Encounter??EncounterState.Unseen;AftermathComplete=s?.AftermathComplete??false;
    }
}
