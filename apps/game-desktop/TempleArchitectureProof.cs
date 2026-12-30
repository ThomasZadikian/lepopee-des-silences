using Godot;

public partial class TempleGallery
{
    void VerifyGalleryMasonry()
    {
        // Screenshot back-projected to the authored world: the old far
        // jambage ended just below y=943; the sprite could disappear at 950.
        Vector2 contact=new(1114,950),outside=new(1192,950);
        if(Grid.Can(contact)||!Grid.Can(outside)||ExplorationMovement.Clear(outside,contact,Grid.Can)
            ||Grid.Path(archEast,archWest).Length==0)
            throw new InvalidOperationException("Jambage de la galerie franchissable ou ouverture perdue.");
        GD.Print("GALLERY_MASONRY_CONTACT_OK : aucune station derrière le jambage, arcade réelle conservée.");
    }
}

public partial class TempleLentilles
{
    void VerifyStairMasonry()
    {
        // Exact projected stone supports, including the bottom landing post.
        foreach(var point in new Vector2[]{new(422,1017),new(550,1155),new(680,1290)})
            if(scenery.Grid.Can(point))throw new Exception("Balustrade traversable : "+point);
        // The entire right balustrade used to have the depth of its last
        // post: its top occluded the hero's head on the upper stair.
        var rails=world.GetChildren().OfType<Polygon2D>()
            .Where(n=>n.Name.ToString().StartsWith("rail-escalier-",StringComparison.Ordinal)).ToArray();
        if(rails.Length<5||rails.Select(n=>n.ZIndex).Distinct().Count()!=rails.Length)
            throw new Exception("Profondeur locale de l'escalier absente.");
        foreach(var point in new Vector2[]{new(408,1092),new(535,1230)})
        {
            if(!scenery.Grid.Can(point))throw new Exception("Marche obstruée : "+point);
            int actor=TempleAtriumScenery.Depth(point.Y)+1;
            var head=point-new Vector2(0,83);
            if(rails.Any(n=>n.ZIndex>actor&&Geometry2D.IsPointInPolygon(head,n.Polygon)))
                throw new Exception("Le rail proche masque encore le visage sur la marche : "+point);
        }
        if(scenery.Grid.Path(rockStand,exit).Length==0)throw new Exception("Les vrais escaliers doivent rester praticables une fois le rocher déplacé.");
        GD.Print("LENTILLES_STAIR_MASONRY_OK : six plans locaux, appuis pleins et escalier réel traversable.");
    }
}

public partial class TempleAnnex
{
    void VerifySealedWorkshop()
    {
        if(link.Id!="atelier")return;
        var pile=scenery.Pieces.Where(p=>p.Id.StartsWith("eboulement-",StringComparison.Ordinal)).ToArray();
        if(pile.Length!=5||pile.Any(p=>p.Radius.X<=0||!p.Sprite.Visible||p.Sprite.ZIndex!=TempleAtriumScenery.Depth(p.Foot.Y)))
            throw new Exception("L'éboulement de l'atelier doit être dessiné et bloquant.");
        Vector2 approach=new(2150,682),mouth=new(2180,530);
        if(!Grid.Can(approach)||Grid.Path(foot,approach).Length==0||Grid.Can(mouth)||ExplorationMovement.Clear(approach,mouth,Grid.Can)
            ||TempleAnnexLinks.From(link.Key).Any())
            throw new Exception("L'atelier doit rester un cul-de-sac visible sans fausse issue.");
        GD.Print("WORKSHOP_RUBBLE_SEAL_OK : cinq éléments peints et solides, aucune fausse issue.");
    }
}
