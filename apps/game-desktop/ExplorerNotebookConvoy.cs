using Piece=FieldPiece;
using Godot;
using Convoy=NoOoluthProgress.Convoy;

internal sealed partial class ExplorerNotebook
{
    void RenderConvoy(NoOoluthProgress p,bool showHeader)
    {
        Color ochre=new("774828"),ivory=new("f1dfbf");
        Label Left(string words,int y,int size,Color color,bool title=false)
        {
            var label=Write(journal,words,new(114,y),new(y<230?284:538,30),size,color);
            if(title)label.AddThemeFontOverride("font",headings);
            label.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
            return label;
        }
        if(showHeader)Left("EXPÉDITION   /   OBSCURITÉ",194,17,ochre);
        Left("Le convoi des salamandres",237,35,Ink,true);
        void Row(int y,bool read,string title,string entry,string clue)
        {
            var heading=Left((read?"◆   ":"◇   ")+title,y,26,Ink,true);
            Left(read?entry:clue,ExpeditionDescriptionY(heading),19,ochre);
        }
        Row(310,p.ConvoyNotes.HasFlag(Convoy.Wake),"Les Terrasses","Les petits avancent par vagues vers le nord.",
            "Pendant l’Obscurité, guetter les sillages au nord de la flaque.");
        Row(417,p.ConvoyNotes.HasFlag(Convoy.Cleft),"La Voûte vivante","Les derniers points bleus s’éteignent au ras du sol.",
            "À la sortie de la piste humide, attendre près de la fissure.");
        Row(524,p.ConvoyNotes.HasFlag(Convoy.Wings),"Les Cent Marches","Les papillons sortent au-dessus des racines.",
            "Suivre la galerie des ailes vers l’ouest.");
        Row(631,p.NurserySeen,"Le Bassin suspendu","Les petits brillent sous les grandes feuilles.",
            "Une autre nuit, observer la pouponnière par le passage de l’ouest.");
        Write(journal,p.RecognizedYoung?"Un air de famille":"À la lueur des ailes",new(837,218),new(555,66),39,Gold)
            .AddThemeFontOverride("font",headings);
        if(p.ConvoyKnown)
            TextureAt(journal,GD.Load<Texture2D>(NoOoluth.ConvoyPlate),new(838,309),new(536,268)).Name="ConvoySketch";
        else Write(journal,"« Tu as vu les traces ? »\n\n« J’ai surtout vu ce qui manque. Les ailes ressortent de l’autre côté. Où passent les petites pattes ? »",
            new(840,331),new(522,245),23,ivory);
        if(p.ConvoyNotes.HasFlag(Convoy.Wake)||p.NurserySeen)
        {
            var pulses=new Control{TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,Name="Pulsations",Position=new(843,601),Size=new(128,32),MouseFilter=Control.MouseFilterEnum.Ignore};
            pulses.Draw+=()=>
            {
                FieldArt.Paint(pulses,Piece.Moth,new(0,15),40,30);
                var light=new Color("a5e8df");
                pulses.DrawCircle(new(32,14),5,light);pulses.DrawCircle(new(53,14),5,light);
                pulses.DrawLine(new(72,14),new(119,14),light,8,true);
            };
            journal.AddChild(pulses);
            Write(journal,"Deux éclats brefs, un long.",new(990,598),new(382,40),21,Gold);
        }
        string words=p.RecognizedYoung?"« Les petits du Bassin font pareil ! Peut-être des cousins… Mais entre les deux, je n’ai vu que de la pierre. »  — Mina":
            p.ConvoyKnown?"Comparer ce rythme à celui des petits du Bassin. On peut y revenir lors d’une autre Obscurité.":
            "Les relevés restent dans le carnet quand la lumière revient. Chaque passage peut être observé en premier.";
        Write(journal,words,new(840,653),new(534,135),21,ivory).Name="ConvoyReading";
    }
}
