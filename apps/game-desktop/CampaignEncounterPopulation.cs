using Leds.GameEngine.Domain.Combats.Tactical;

// Population definitions are separate from step meter, battle transaction,
// actual enemy stats and art. Legacy snapshots still store formation index
// or exact upcoming species/branch/rarity; never reroll on load.
internal static class CampaignEncounterPopulation
{
    internal sealed record Formation(int Weight,string[] Species);
    static readonly Formation[] folly=
    [
        new(40,[PrologueEnemySkills.WatcherKey,PrologueEnemySkills.ParticleKey]),
        new(25,[PrologueEnemySkills.WatcherKey]),
        new(25,[PrologueEnemySkills.ParticleKey,PrologueEnemySkills.ParticleKey]),
        new(10,[PrologueEnemySkills.WatcherKey,PrologueEnemySkills.ParticleKey,PrologueEnemySkills.ParticleKey])
    ];
    internal static IReadOnlyList<string> Folie(int index)=>index>=0&&index<folly.Length
        ?folly[index].Species:throw new ArgumentOutOfRangeException(nameof(index));
    internal static int FormationCount=>folly.Length;
    internal static int DrawFolie(Func<int,int,int> roll)
    {
        int value=roll(0,folly.Sum(f=>f.Weight));
        for(int i=0;i<folly.Length;i++){value-=folly[i].Weight;if(value<0)return i;}
        throw new InvalidOperationException("Tirage de formation invalide.");
    }

    internal sealed record AnnexZone(string Room,string[] Population,EncounterDistance? Distance=null)
    {
        internal string Main=>Population[0];
        internal EncounterDistance Meter=>Distance??EncounterDistance.Standard;
    }
    static readonly IReadOnlyDictionary<string,AnnexZone> annexes=new[]
    {
        new AnnexZone("annexe-bibliotheque",[AnnexEnemySkills.Porcelain,AnnexEnemySkills.Mue,AnnexEnemySkills.Lithophage]),
        new AnnexZone("annexe-quartiers",[AnnexEnemySkills.Mue,AnnexEnemySkills.Porcelain]),
        new AnnexZone("annexe-culte",[AnnexEnemySkills.Lithophage,AnnexEnemySkills.Mue]),
        // Small optional cave, not a mandatory combat during the Faille story.
        new AnnexZone("annexe-faille-nord",[PrologueEnemySkills.ParticleKey],new(12,18,EncounterDistance.DefaultUnits))
    }.ToDictionary(z=>z.Room,StringComparer.Ordinal);
    internal static AnnexZone? Annex(string room)=>annexes.GetValueOrDefault(room);
    internal static int AnnexCount=>annexes.Count;
}
