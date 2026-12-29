using Piece=FieldPiece;
using Godot;
using Study=NoOoluthProgress.FieldStudy;

internal sealed partial class ExplorerNotebook
{
    void RenderStudies(NoOoluthProgress progress,bool single)
    {
        var marks=progress.Studies;
        bool gauge=marks.HasFlag(Study.Gauge),chalk=marks.HasFlag(Study.Chalk),leaf=marks.HasFlag(Study.Leaf);
        Color ochre=new("774828"),ivory=new("f1dfbf");
        void Left(string text,int y,int size,Color ink,bool title=false)
        {
            var label=Write(journal,text,new(114,y),new(y<230?284:538,36),size,ink);
            if(title)label.AddThemeFontOverride("font",headings);
            label.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
        }
        if(single)Left("RELEVÉS   /   NO’OOLUTH",194,17,ochre);
        Left("Croquis de voyage",237,42,Ink,true);
        if(gauge)
        {
            Left("Les Vannes",318,28,Ink,true);
            Left("Trois mains sur la règle des gardiens.",366,21,ochre);
            Left("À la Transition, chercher la première marche",406,20,ochre);
            Left("au nord, vers le Lit des ammonites.",439,20,ochre);
            var rule=new Control{TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,Name="GaugeDrawing",Position=new(114,476),MouseFilter=Control.MouseFilterEnum.Ignore};
            rule.Draw+=()=>
            {
                FieldArt.Paint(rule,Piece.Sketch,new(89,96),173,181);
                FieldArt.Paint(rule,Piece.Staff,new(218,96),102,178);
                FieldArt.Paint(rule,Piece.Palms,new(381,59),179,103);
                FieldArt.Paint(rule,Piece.Steps,new(383,143),115,90);
            };
            journal.AddChild(rule);
            Left("« À toi de prendre la relève. »",679,21,ochre);
        }
        else Left("Satyr a laissé cette page libre.",355,22,ochre);
        if(!chalk&&!leaf)
        {
            Write(journal,"À hauteur d’enfant",new(837,230),new(555,68),39,Gold).AddThemeFontOverride("font",headings);
            Write(journal,"« Et si la dernière main était celle de quelqu’un qui apprenait à lire l’eau ? »\n\n— Mina",new(840,355),new(526,260),24,ivory);
            return;
        }
        Write(journal,chalk&&leaf?"Une même échancrure":"La feuille absente",new(837,230),new(555,68),37,Gold).AddThemeFontOverride("font",headings);
        var sketch=new Control{TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,Name="LeafDrawing",Position=new(1104,435),MouseFilter=Control.MouseFilterEnum.Ignore};
        sketch.Draw+=()=>
        {
            if(chalk)FieldArt.Paint(sketch,Piece.Imprint,new(leaf?-111:0,3),237,253);
            if(leaf)FieldArt.Paint(sketch,Piece.Leaf,new(chalk?112:0,3),231,253);
        };
        journal.AddChild(sketch);
        string note=chalk&&leaf?"Du Vent rouge aux Membranes, la même nervure se brise au même endroit. Même le vide a gardé sa forme.":
            chalk?"Les spores ont laissé un creux blanc dans la craie. Chercher son contour sur le revers d’une feuille, parmi les Membranes.":
            "La feuille a le bord fendu. Que reste-t-il de sa forme là où le vent pousse le pollen, vers les Crêtes ?";
        Write(journal,note+"\n— Satyr",new(840,595),new(530,170),22,ivory).Name="LeafReading";
    }
}
