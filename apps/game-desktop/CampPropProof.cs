using Godot;
using System.Text.Json;

public partial class Camp
{
    void VerifyPropGeometry(JsonElement[] authored)
    {
        foreach(var p in propGeometry.Placements.Values)
        {
            if(p.Collision is not {} shape)continue;
            var test=shape.Points.Aggregate(Vector2.Zero,(a,b)=>a+b)/shape.Points.Length;
            if(!shape.Blocks(test)||grid.Can(test))
                throw new InvalidOperationException("Empreinte de décor non bloquante : "+p.Id);
        }
        foreach(string id in new[]{"west/box","central-box","books","trunk","stone","rock","stone-41",
            "camp-kit/escalier-ouest-haut","camp-kit/escalier-est-bas","camp-kit/barriere-contrebas",
            "camp-kit/corde-ouest","camp-kit/corde-est"})
        {
            var p=propGeometry.Placements[id];
            if(p.Collision==null||grid.Can(p.Collision.Bounds.GetCenter()))
                throw new InvalidOperationException("Objet solide traversable : "+id);
        }
        // Terrain behind the tents is traversable, but the fabric structure
        // itself is solid. Player can skirt it with the same keyboard and click grid.
        foreach(var at in new[]{new Vector2(370,322),new(665,318),new(930,183),
            new(345,595),new(1345,507),new(1308,782)})
            if(!grid.Can(at)||grid.Path(pos,at).Length==0)
                throw new InvalidOperationException("Sol derrière un décor inaccessible : "+at);
        foreach(string id in new[]{"pavilion/tent","central/tent","ridge/tent","west/tent"})
        {
            var tent=propGeometry.Placements[id];
            if(grid.Can(tent.Collision!.Bounds.GetCenter()))throw new Exception("Tente traversable "+id);
            string prefix=id.Split('/')[0]+"/";
            foreach(var p in authored.Where(p=>Str(p,"id").StartsWith(prefix)&&p.TryGetProperty("depthParent",out _)))
                if(propGeometry.Placements[Str(p,"id")].Depth!=tent.Depth||B(p,"fabric"))
                    throw new Exception("Tente fermée découpée devant le Porteur : "+id);
        }
        foreach(string id in new[]{"camp-kit/corde-ouest","camp-kit/corde-est"})
        {
            var rail=propGeometry.Placements[id];var a=rail.Collision!.Points[0];var b=rail.Collision.Points[1];
            var midpoint=(a+b)*.5f;
            if(rail.Depth>=0||grid.Can(midpoint))throw new Exception("Corde sans barrière : "+id);
            var side=(b-a).Normalized().Orthogonal()*12;
            if(rail.Collision.Blocks(midpoint+side)||rail.Collision.Blocks(midpoint-side)
                ||ExplorationMovement.Clear(midpoint+side,midpoint-side,p=>!rail.Collision.Blocks(p)))
                throw new Exception("Collision balayée de corde incorrecte : "+id);
            if(grid.Path(pos,NativePrologueTravel.CampTemple).Length==0)throw new Exception("Escaliers bloqués par la corde : "+id);
        }
        foreach(string id in new[]{"tools/shovel","tools/pick","rope","rope-123"})
        {
            var low=propGeometry.Placements[id];
            if(low.Depth>=player.Art.Key||low.Size.Y>53)
                throw new Exception("Petit accessoire devant le personnage ou trop grand : "+id);
        }
        var blocked=propGeometry.Placements["west/tent"].Collision!.Bounds.GetCenter();
        var recovered=grid.Recover(blocked,pos,160);
        if(!grid.Can(recovered)||recovered==pos||recovered.DistanceTo(blocked)>160)
            throw new Exception("Ancienne sauvegarde dans une tente non récupérée.");
        // Verify reusable prop geometry follows placed coordinates and scale.
        using var sample=JsonDocument.Parse("""{"ground":[[[0,0],[300,0],[300,300],[0,300]]],"pieces":[{"id":"a","art":"box","x":80,"y":100,"w":40,"h":50,"key":0},{"id":"b","art":"box","x":200,"y":200,"w":80,"h":100,"key":0}]}""");
        var reusable=ScenePropGeometry.Read(sample.RootElement);
        if(reusable.Can(new(80,87))||reusable.Can(new(200,174))||!reusable.Can(new(135,145))
            ||reusable.Placements["a"].Depth>=reusable.Placements["b"].Depth)
            throw new Exception("Profil de caisse non réutilisable.");
        GD.Print("CAMP_PROP_GEOMETRY_OK : profils réutilisables, sol arrière, tentes fermées, pierres, caisses et cordes solides.");
    }
}
