using Godot;
using Sea=NoOoluthProgress.Sea;
using Trace=NoOoluthProgress.Trace;

internal sealed partial class ExplorerNotebook
{
    // Font metrics (including glyph fallback) differ across operating systems.
    // Use the actual title extent, not a hard-coded offset, on every expedition spread.
    static int ExpeditionDescriptionY(Label heading)
    {
        heading.SetMeta("ExpeditionEntryHeading",true);
        return (int)heading.Position.Y+Math.Max(40,Mathf.CeilToInt(heading.GetMinimumSize().Y)+5);
    }
    void VerifyExpeditionLeftLayout()
    {
        var labels=journal.GetChildren().OfType<Label>().Where(l=>l.Position.X==114).OrderBy(l=>l.Position.Y).ToArray();
        for(int i=0;i<labels.Length;i++)
        {
            var label=labels[i];
            float limit=i+1<labels.Length?labels[i+1].Position.Y:751;
            float margin=label.HasMeta("ExpeditionEntryHeading")?4:0;
            if(label.Position.Y+label.GetMinimumSize().Y+margin>limit)
                throw new Exception($"Débordement sur le carnet : {label.Text} / {label.GetMinimumSize()} / limite {limit}");
        }
    }

    int seaOffset=1;
    bool seaMismatch;
    void FocusSea(string name)=>journal.GetNode<Button>(name).GrabFocus();
    void RenderSea(NoOoluthProgress p,bool showHeader)
    {
        Color ochre=new("774828"),ivory=new("f1dfbf");
        Label Left(string words,int y,int size,Color color,bool title=false)
        {
            var line=Write(journal,words,new(114,y),new(y<230?284:538,30),size,color);
            line.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
            if(title)line.AddThemeFontOverride("font",headings);
            return line;
        }
        if(showHeader)Left("EXPÉDITION   /   SÉCHERESSE",194,17,ochre);
        Left("La mer au-dessus des arbres",237,35,Ink,true);
        void Entry(int y,string title,bool seen,string ink,string clue)
        {
            var heading=Left((seen?"◆   ":"◇   ")+title,y,25,Ink,true);
            Left(seen?ink:clue,ExpeditionDescriptionY(heading),18,ochre);
        }
        Entry(304,"La faille respirante",p.Rubbings.HasFlag(Sea.Rift),
            "Sous la poudre, un filet blanc résiste au vent.","Au Flanc ouest, remonter la faille à sec.");
        Entry(392,"Les fossiles des Crêtes",p.SurveyMarks.HasFlag(NoOoluthProgress.Survey.Fossil),
            "La craie traverse une empreinte et une coquille.","Chercher une empreinte au nord de la faille.");
        Entry(480,"L’escalier des coquilles",p.Rubbings.HasFlag(Sea.Stair),
            "Chaque marche coupe la spirale un peu plus bas.","À sec, descendre la gorge vers les ammonites.");
        Entry(568,"Le Lit des ammonites",p.Shore.HasFlag(Trace.Spiral),
            "Le burin s’arrête là où la spirale se poursuit.","Examiner la pierre sur la rive ouest du Lit.");
        Entry(656,"Le Bassin suspendu",p.Shore.HasFlag(Trace.Scale),
            "Le dernier trait donne l’échelle du dessin.","Lire le pilier au nord du Bassin ou lever la règle.");
        Write(journal,p.SeaMatched?"À la hauteur des cimes":"Deux bords de papier",new(837,218),new(555,66),39,Gold)
            .AddThemeFontOverride("font",headings);
        if(!p.CanCompareSea)
        {
            Write(journal,"« Tu dessines les pierres ? »\n\n« Les blancs entre les pierres. Si je retourne la feuille, ça ressemble à une côte. »",
                new(840,335),new(525,260),24,ivory);
            Write(journal,"Les eaux découvrent la faille et les marches en saison sèche. Les relevés se conservent d’une saison à l’autre.",
                new(840,610),new(536,152),21,Gold);
            return;
        }
        var art=GD.Load<Texture2D>(NoOoluth.SeaPlate);
        if(p.SeaMatched)
        {
            TextureAt(journal,art,new(838,309),new(536,268)).Name="SeaSketch";
            Write(journal,"La même veine traverse l’empreinte et la coquille. Si c’était une plage, la mer aurait passé au-dessus de nos têtes.",
                new(840,596),new(534,120),22,ivory);
            Write(journal,p.ShoreKnown?"Atlas · E · Rivage ancien enrichi":"Atlas · E · Rivage ancien",new(840,727),new(535,52),21,Gold);
            return;
        }
        var frame=new Control{Name="SeaSheets",Position=new(838,309),Size=new(536,268),ClipContents=true,MouseFilter=MouseFilterEnum.Ignore};
        journal.AddChild(frame);
        frame.Draw+=()=>
        {
            var half=new Vector2(268,268);
            Vector2 source=art.GetSize()*new Vector2(.5f,1);
            for(int i=0;i<2;i++)
            {
                var shift=new Vector2(268*i,32*i*seaOffset);
                frame.DrawTextureRectRegion(art,new(shift,half),new(new(source.X*i,0),source));
                // Two seams cross the fold. Their shapes remain readable without colour.
                foreach(int y in new[]{134,145})
                {
                    Vector2[] vein=[shift+new Vector2(0,y),shift+new Vector2(89,y-11),shift+new Vector2(167,y+10),shift+new Vector2(268,y)];
                    frame.DrawPolyline(vein,new Color("573710bf"),6,true);
                    frame.DrawPolyline(vein,new Color("fff7db"),2,true);
                }
            }
        };
        Write(journal,seaMismatch?"La veine se brise au pli. Suis les deux traits blancs jusque sur l’autre feuille.":
            "Déplace le feuillet de droite pour prolonger les deux traits de craie à travers le pli.",new(840,600),new(528,106),22,ivory);
        void ButtonAt(string name,string label,int x,int step)
        {
            var button=Styled(label,new(x,718),new(166,52),18);
            button.Name=name;button.Pressed+=()=>
            {
                seaMismatch=step==0&&seaOffset!=0;
                seaOffset=Math.Clamp(seaOffset+step,-2,2);
                if(step==0&&!seaMismatch&&p.ReadSea(Sea.Matched))inventoryChanged();
                Render();FocusSea(p.SeaMatched?"BackToTrails":name);
            };
            journal.AddChild(button);
        }
        ButtonAt("RaiseSheet","Monter",838,-1);
        ButtonAt("LowerSheet","Descendre",1022,1);
        ButtonAt("MatchSheets","Comparer",1206,0);
    }
}
