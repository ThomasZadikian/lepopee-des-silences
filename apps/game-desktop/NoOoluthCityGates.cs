using Godot;

internal static class NoOoluthCityGates
{
    internal sealed record Gate(string Route,string Resident,Vector2 Foot,Vector2 Approach,Vector2 Outward,Rect2 Barrier);
    // Keep an inner band of walkable paving between the sentry and the
    // boundary. Collision spans each entire geographical seam, not just
    // the sprite. All three are solid at either height until the briefing.
    internal static readonly Gate[] All=[
        new("joint-t2-city","arthur",new(7970,8222),new(8050,8222),Vector2.Left,new(7860,7400,75,1575)),
        new("joint-city-t8","selane",new(10425,8200),new(10345,8200),Vector2.Right,new(10465,7400,80,1575)),
        new("joint-t9-city","chef",new(9200,7525),new(9200,7615),Vector2.Up,new(7800,7415,2800,75))];
    internal static bool Blocks(Vector2 p)=>All.Any(g=>g.Barrier.HasPoint(p));
    internal static bool ClosedRoute(string id)=>All.Any(g=>g.Route==id);
    internal static bool InCity(Vector2 p)=>new Rect2(7800,7400,2800,3055).HasPoint(p);
    internal static void Verify(NoOoluthRegionalClimate registry)
    {
        foreach(string state in NoOoluthRegionalClimate.States)
        {
            var t=registry.Load(state);
            bool original=t.CityExitGuardsEnabled;
            try
            {
                t.CityExitGuardsEnabled=false;
                foreach(var c in t.Connections.Where(c=>c.From=="city"||c.To=="city"))
                    if(!t.Segment(new(c.Start,NoOoluthTerrain.Ground),c.End,out _,1.3f))throw new Exception("Jonction normale non traversable "+state+" / "+c.From+"-"+c.To);
                t.CityExitGuardsEnabled=true;
                foreach(var gate in All)
                {
                    if(!t.Can(gate.Foot)||!t.Can(gate.Approach)||t.Region(gate.Foot).RegionId!="city"||t.Region(gate.Approach).RegionId!="city")throw new Exception("Sentinelle ou approche hors sol "+state+" "+gate.Route);
                    var block=gate.Barrier.GetCenter();
                    if(t.Can(block)||t.Can(block,NoOoluthTerrain.Upper))throw new Exception("Sortie perméable "+state);
                    foreach(var c in t.Connections.Where(c=>c.From=="city"||c.To=="city").Where(c=>c.From!="city-annex"&&c.To!="city-annex"))
                        if(t.Segment(new(c.Start,NoOoluthTerrain.Ground),c.End,out _,1.3f))throw new Exception("Sortie franchissable "+state);
                }
                // The southern annex stays accessible.
                var annex=t.Connections.Single(c=>c.From=="city"&&c.To=="city-annex");
                if(!t.Segment(new(annex.Start,NoOoluthTerrain.Ground),annex.End,out _,1.3f))throw new Exception("Annexe accidentellement fermée");
            }
            finally{t.CityExitGuardsEnabled=original;}
        }
        GD.Print("NOOOLUTH_CITY_GATES_OK : trois sorties, six climats, annexe libre.");
    }
}
