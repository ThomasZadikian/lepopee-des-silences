using Godot;
using Gallery=NoOoluthProgress.Gallery;

internal sealed partial class ExplorerNotebook
{
    void RenderGalleries(NoOoluthProgress p,bool showHeader)
    {
        var notes=p.GalleryNotes;
        bool done=notes.HasFlag(Gallery.Compared);
        Color ochre=new("774828"),ivory=new("f1dfbf");
        Label Left(string words,int y,int size,Color color,bool title=false)
        {
            var label=Write(journal,words,new(114,y),new(y<230?284:538,30),size,color);
            label.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
            if(title)label.AddThemeFontOverride("font",headings);
            return label;
        }
        if(showHeader)Left("EXPÉDITION   /   CRUE",194,17,ochre);
        Left("La ville vue d’en haut",237,38,Ink,true);
        void Row(int y,bool read,string title,string entry,string clue)
        {
            var heading=Left((read?"◆   ":"◇   ")+title,y,25,Ink,true);
            Left(read?entry:clue,ExpeditionDescriptionY(heading),18,ochre);
        }
        Row(304,notes.HasFlag(Gallery.Mooring),"Les Pilotis","Le fil d’argent court vers la Voûte.",
            "Chercher l’amarre à l’ouest de la cloche.");
        Row(392,notes.HasFlag(Gallery.Drift),"Les bois pris au piège","Trois tours de fil retiennent le bois flotté.",
            "En crue, remonter la Voûte vers le Flanc est.");
        Row(480,notes.HasFlag(Gallery.Outlook),"Le poste oriental","Les pilotis font un coude au-dessus du puits.",
            "À l’ouest des tuyaux, chercher le fanion ocre.");
        Row(568,notes.HasFlag(Gallery.Steps)||p.Draft.HasFlag(NoOoluthProgress.Station.Plate),"La hauteur du fil",
            notes.HasFlag(Gallery.Steps)?"Les nœuds sont au pied des maisons.":"Le cuivre donne l’horizontale du relevé.",
            "Lire la plaque du massif ou les Cent Marches.");
        Row(656,done,"La table de Moteno","Le trait passe sous le laboratoire.",
            "Au rez-de-chaussée, à gauche du planétaire.");
        Write(journal,done?"Les galeries basses":"Le fil d’argent",new(837,218),new(555,66),39,Gold)
            .AddThemeFontOverride("font",headings);
        if(notes.HasFlag(Gallery.Outlook))
        {
            var image=TextureAt(journal,GD.Load<Texture2D>(NoOoluth.GalleryPlate),new(838,309),new(536,268));
            image.Name="TownSketch";
            if(done)
            {
                bool trace=true;
                var layer=new Control{Size=image.Size,MouseFilter=Control.MouseFilterEnum.Ignore};
                layer.Draw+=()=>NoOoluth.DrawGalleryLine(layer,layer.Size,NoOoluth.GalleryLine.Galleries);
                image.AddChild(layer);
                var toggle=Styled("Masquer le tracé",new(842,722),new(275,52),19);
                toggle.Name="TraceGalleries";
                toggle.Pressed+=()=>{trace=!trace;layer.Visible=trace;toggle.Text=trace?"Masquer le tracé":"Afficher le tracé";};
                journal.AddChild(toggle);
            }
        }
        else Write(journal,"« Tu vois les fenêtres dans l’eau ? »\n\n« Oui. Mais les petites lumières, tout en bas… elles n’ont pas de reflet. »",
            new(840,335),new(525,244),24,ivory);
        string hint=done?"« Au dernier nœud, elle lâchait ma main. On était chez nous. »  — Moteno":
            p.CanTraceGalleries?"Le dessin est à l’échelle. Le comparer aux relevés du bureau de Moteno, en ville.":
            "Au reflux, les bois se dispersent. Rejoindre l’abri le plus proche ou rentrer par les chemins permanents. Les croquis restent ici.";
        Write(journal,hint,new(840,598),new(534,150),21,ivory);
    }
}
