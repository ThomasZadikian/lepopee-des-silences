using Godot;

internal static class NoOoluthTraversalProof
{
    static void Require(bool good,string message){if(!good)throw new InvalidOperationException(message);}
    // Sweep the actual recorded polyline, holding height until a true ramp.
    // An A* detour through a permanent route does not count as this shortcut.
    static bool Sweep(NoOoluthTerrain terrain,Vector2[] points,out string error)
    {
        error="";
        foreach(var height in new[]{NoOoluthTerrain.Ground,NoOoluthTerrain.Upper})
        {
            if(!terrain.Can(points[0],height))continue;
            var pose=new NoOoluthTerrain.Pose(points[0],height);bool valid=true;
            foreach(var next in points.Skip(1))
            {
                if(!terrain.Segment(pose,next,out var end,1.3f)){error=$"{pose.Foot}/{pose.Height} → {next}";valid=false;break;}
                pose=end;
            }
            if(valid)return true;
        }
        return false;
    }
    internal static void Verify(NoOoluthRegionalClimate registry)
    {
        NoOoluthAstronomy.Verify();NoOoluthShelters.Verify(registry);
        var passages=registry.Traversals.Passages;
        Require(passages.Length==12,"Douze traversées exclusives requises, présentes : "+passages.Length);
        foreach(var state in NoOoluthRegionalClimate.States)
        {
            var terrain=registry.Load(state);
            Require(terrain.PlayableSectors.Length==34&&terrain.Connections.Length==38,"Le réseau permanent ne change pas.");
            Require(passages.Count(p=>p.Climate==state)==2,"Deux traversées par climat.");
            VerifyOverlayPriority(terrain,state);
            foreach(var p in passages)
            {
                var route=terrain.Routes.Single(r=>r.Id==p.RouteId);
                bool active=state==p.Climate;
                Require(route.State==(active?NoOoluthCartography.Access.Temporary:NoOoluthCartography.Access.Closed),"Carte incohérente : "+p.Id+"/"+state);
                if(!active)
                {
                    Require(!terrain.NavigableSectors.Any(s=>p.OverlayIds.Contains(s.Id)),"Plaque temporaire présente hors climat.");
                    bool blocked=false;
                    for(int i=1;i<route.Points.Length&&!blocked;i++)
                    {
                        var a=route.Points[i-1];var b=route.Points[i];int n=Math.Max(1,Mathf.CeilToInt(a.DistanceTo(b)/5));
                        for(int j=0;j<=n;j++){var q=a.Lerp(b,j/(float)n);if(!terrain.Can(q)&&!terrain.Can(q,NoOoluthTerrain.Upper)){blocked=true;break;}}
                    }
                    Require(blocked,$"Traversée {p.Id} physiquement ouverte hors climat {state}.");

                    continue;
                }
                Require(Sweep(terrain,route.Points,out var error),$"Traversée {p.Id} aller : {error}");
                Require(Sweep(terrain,route.Points.Reverse().ToArray(),out error),$"Traversée {p.Id} retour : {error}");
                GD.Print($"NOOOLUTH_EXCLUSIVE_PASSAGE_OK {p.Id} {state}");
            }
        }
        VerifyOccupied(registry);
        GD.Print("NOOOLUTH_TWELVE_TRAVERSALS_OK : 34 plaques, 38 permanentes, 12 exclusivités, passage réel dans les deux sens.");
    }
    // The alpha-painted shortcuts intentionally replace older terrain under
    // their walkable footprint. Rejecting all overlapping base obstacles
    // would break these fourteen audited support points.
    static void VerifyOverlayPriority(NoOoluthTerrain terrain,string state)
    {
        (string id,Vector2[] points) check=state switch
        {
            "frost"=>("passage-frost-2",[new(2672,2850),new(2640,2882),new(2448,3160),new(2416,3192)]),
            "transition"=>("passage-transition-2",[new(12582,5634),new(12614,5634),new(12646,5634),
                new(12582,5666),new(12614,5666),new(12646,5666),new(12614,5698),new(12646,5698),
                new(14480,8016),new(14512,8016)]),
            _=>("",[])
        };
        if(check.points.Length==0)return;
        var overlay=terrain.NavigableSectors.Single(s=>s.Id==check.id);
        foreach(var q in check.points)
            Require(overlay.Exact(q,NoOoluthTerrain.Ground)&&terrain.Can(q)&&terrain.Region(q).Id==overlay.Id,
                $"Appui recouvert par une traversée peinte invalidé : {state}/{q}.");
        GD.Print($"NOOOLUTH_OVERLAY_PRIORITY_OK {state}: {check.points.Length} appuis.");
    }
    static void VerifyOccupied(NoOoluthRegionalClimate registry)
    {
        var p=registry.Traversals.Passages.Single(p=>p.Id=="frost-1");
        var old=registry.Load("frost");var target=registry.Load("storm");
        var witness=p.Points.FirstOrDefault(q=>old.Can(q)&&!target.Can(q));
        Require(witness!=Vector2.Zero,"Point exclusif sur le miroir gelé.");
        var ids=registry.Traversals.OccupiedHold(old,witness,NoOoluthTerrain.Ground,old.NavigableSectors.Where(s=>s.Bounds.HasPoint(witness)&&s.Can(witness,NoOoluthTerrain.Ground)).Select(s=>s.Id));
        var mixed=registry.Load("storm",0,ids.ToDictionary(id=>id,_=>"frost"));
        Require(mixed.Can(witness)&&mixed.Routes.Single(r=>r.Id==p.RouteId).State==NoOoluthCartography.Access.Temporary&&
            mixed.PlayableSectors.Single(s=>s.Id=="canopy-2").ClimateKey=="storm","Tenir un appui exclusif sans geler le reste de la région.");
        Require(Sweep(mixed,p.Points,out _)&&Sweep(mixed,p.Points.Reverse().ToArray(),out _),"Repli des deux côtés d'une traversée retenue.");
        GD.Print("NOOOLUTH_OCCUPIED_TRAVERSAL_OK");
    }

}
