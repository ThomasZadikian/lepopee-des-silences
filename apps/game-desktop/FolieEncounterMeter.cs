/// <summary>Step-driven prologue encounters. Distance is in world pixels, not
/// viewport pixels, animation frames, key presses or wall-clock time.
/// A gameplay step represents 30 world units, independent of the drawn gait.</summary>
internal sealed class FolieEncounterMeter
{
    internal const float UnitsPerStep=EncounterDistance.DefaultUnits;
    internal const int MinSteps=EncounterDistance.DefaultMin,MaxSteps=EncounterDistance.DefaultMax;
    internal sealed record Snapshot(bool Presented,int ThresholdSteps,float Distance,int Completed,int Formation);
    readonly Func<int,int,int> roll;
    Snapshot? state;
    internal FolieEncounterMeter(Func<int,int,int>? random=null)=>roll=random??Random.Shared.Next;
    internal bool Presented=>state?.Presented==true;
    internal int ThresholdSteps=>state?.ThresholdSteps??0;
    internal float Distance=>state?.Distance??0;
    internal int Completed=>state?.Completed??0;
    internal int Formation=>state?.Formation??0;
    internal bool Pending=>Presented&&EncounterDistance.Standard.Pending(ThresholdSteps,Distance);

    internal void MarkPresented()
    {
        if(Presented)return;
        state=new(true,NewThreshold(),0,0,0);
    }

    /// <summary>Observe only distance actually traversed during player-controlled movement.
    /// A pending encounter cannot be rerolled through menu/reload or additional movement.</summary>
    internal bool ObserveMovement(float distanceWorld)
    {
        if(!float.IsFinite(distanceWorld)||distanceWorld<0)throw new ArgumentOutOfRangeException(nameof(distanceWorld));
        if(!Presented)return false;
        if(!Pending&&distanceWorld>0)
            state=state! with { Distance=EncounterDistance.Standard.Advance(ThresholdSteps,Distance,distanceWorld) };
        return Pending;
    }

    internal void Complete()
    {
        if(!Pending)throw new InvalidOperationException("Aucune rencontre en attente.");
        int next=CampaignEncounterPopulation.DrawFolie(roll);
        state=new(true,NewThreshold(),0,Completed+1,next);
    }

    internal void Escape()
    {
        if(!Pending)throw new InvalidOperationException("Aucune rencontre en attente.");
        state=state! with {ThresholdSteps=NewThreshold(),Distance=0};
    }
    int NewThreshold()=>EncounterDistance.Standard.Draw(roll);
    internal Snapshot? Export()=>state;
    internal static bool Valid(Snapshot? s)=>s is null||s.Presented&&EncounterDistance.Standard.Valid(s.ThresholdSteps,s.Distance)
        &&s.Completed>=0&&s.Completed<int.MaxValue&&s.Formation>=0&&s.Formation<CampaignEncounterPopulation.FormationCount&&(s.Completed!=0||s.Formation==0);
    internal void Restore(Snapshot? snapshot)
    {
        if(!Valid(snapshot))throw new InvalidDataException("Compteur de rencontres incompatible.");
        state=snapshot;
    }

    internal static void Verify()
    {
        int calls=0;
        var meter=new FolieEncounterMeter((a,b)=>{calls++;return a;});
        if(meter.ObserveMovement(9999)||meter.Export()!=null||calls!=0)throw new Exception("Le compteur est inactif avant la première entrée.");
        meter.MarkPresented();meter.MarkPresented();
        if(meter.ThresholdSteps!=MinSteps||meter.Formation!=0||calls!=1)throw new Exception("Seuil initial unique, formation de découverte.");
        float threshold=MinSteps*UnitsPerStep;
        if(meter.ObserveMovement(0)||meter.ObserveMovement(threshold-1)||meter.Pending)throw new Exception("Rencontre prématurée.");
        var restored=new FolieEncounterMeter((a,b)=>b-1);restored.Restore(meter.Export());
        if(!restored.ObserveMovement(1)||!restored.Pending||restored.Formation!=0)throw new Exception("Reprise avant seuil.");
        var waiting=restored.Export();restored.ObserveMovement(100);
        if(restored.Export()!=waiting)throw new Exception("Rencontre en attente modifiée.");
        var bag=new NativePrologueInventory();bag.FolieEncounters.Restore(waiting);
        bag.IntroduceArtsFromStory();
        bag.ObserveLensNote();bag.ReadLensNote();bag.ObserveLensRock();bag.MoveLensRock();
        var copy=NativePrologueInventory.Restore(bag.Export());
        if(!copy.FolieEncounters.Pending||!NativePrologueInventory.Equivalent(copy.Export(),bag.Export()))throw new Exception("Compteur perdu dans l’inventaire.");
        restored.Complete();
        if(restored.Pending||restored.Distance!=0||restored.Completed!=1||restored.ThresholdSteps!=MaxSteps||restored.Formation!=3)throw new Exception("Réarmement après victoire.");
        if(Valid(waiting! with {ThresholdSteps=0})||Valid(waiting with {Formation=4})||Valid(waiting with{Distance=float.NaN}))throw new Exception("Sauvegarde corrompue acceptée.");
        Godot.GD.Print("FOLIE_ENCOUNTER_METER_OK : 45–65 pas réels, seuil durable, rencontre identique en attente, remise à zéro après victoire.");
    }
}
