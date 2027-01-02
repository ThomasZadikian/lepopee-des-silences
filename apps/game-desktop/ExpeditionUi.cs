using Godot;
using Leds.Catalog.Domain.Items;
using Leds.GameEngine.Domain.Runs;

// Shared catalogue presentation for the notebook and all four stalls.
internal static class ExpeditionUi
{
    internal static void Clear(Control parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    internal static readonly Color Brass=new("f2cf92"),Ivory=new("fff0da"),Mute=new("c8bfce"),
        Gain=new("92e1bb"),Loss=new("ffa59b");
    static readonly Font Display=GD.Load<Font>("res://assets/notebook/Cormorant-Bold.ttf");
    internal static Control Region(Control parent,float x,float y,float width,float height)
    {
        var c=new Control{Position=new(x,y),Size=new(width,height),MouseFilter=Control.MouseFilterEnum.Ignore};
        parent.AddChild(c);return c;
    }
    internal static void Wash(Control c,float x,float y,float w,float h,string color="110e20df")
    {
        c.AddChild(new ColorRect{Position=new(x,y),Size=new(w,h),Color=new(color),MouseFilter=Control.MouseFilterEnum.Ignore});
    }
    internal static TextureRect Pic(Control c,Texture2D? art,float x,float y,float w,float h,bool fill=false)
    {
        var p=new TextureRect{Position=new(x,y),Size=new(w,h),Texture=art,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=fill?TextureRect.StretchModeEnum.KeepAspectCovered:TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter=Control.MouseFilterEnum.Ignore};
        c.AddChild(p);return p;
    }
    // A single visual vocabulary for equipment compatibility. Fits is also
    // used by the inventory and the actual equip/transfer commands.
    static ShaderMaterial? unavailablePortrait;
    static ShaderMaterial UnavailablePortrait()=>unavailablePortrait??=new ShaderMaterial
    {
        Shader=new Shader{Code="shader_type canvas_item; void fragment() { COLOR.rgb = vec3(dot(COLOR.rgb, vec3(0.299, 0.587, 0.114))) * 0.68; }"}
    };
    internal static TextureRect EquipmentPortrait(Control tile,ExplorerNotebook.Entry hero,
        ForestEquipmentDefinition? definition,float x,float y,float size)
    {
        var face=Pic(tile,GD.Load<Texture2D>($"res://assets/notebook/{hero.Key}-face.webp"),x,y,size,size);
        face.Name="EquipmentFace-"+hero.Key;
        if(definition==null){tile.TooltipText=hero.Name;return face;}
        bool fits=definition.Fits(hero.Key);
        if(!fits)face.Material=UnavailablePortrait();
        tile.TooltipText=hero.Name+" · "+(fits?"Peut équiper cette pièce":"Ne peut pas équiper cette pièce");
        float badge=Math.Min(22,size*.38f);
        Wash(tile,x+size-badge,y+size-badge,badge,badge,"151022f0");
        L(tile,fits?"✓":"×",x+size-badge,y+size-badge,badge,badge,17,fits?Gain:Loss,true);
        return face;
    }
    internal static Dictionary<ExplorerNotebook.Entry,Button> EquipmentCompatibilityStrip(Control parent,
        ForestEquipmentDefinition definition,IReadOnlyList<ExplorerNotebook.Entry> party,float x,float y,float width,
        float height,Action<ExplorerNotebook.Entry>? select=null)
    {
        var buttons=new Dictionary<ExplorerNotebook.Entry,Button>();
        float pitch=width/Math.Max(4,party.Count),tileWidth=pitch-5;
        float faceSize=Math.Min(48,height-10);
        for(int i=0;i<party.Count;i++)
        {
            var hero=party[i];
            bool fits=definition.Fits(hero.Key);
            Control tile;
            if(select!=null)
            {
                var b=B(parent,"",x+i*pitch,y,tileWidth,height,()=>{if(definition.Fits(hero.Key))select(hero);});
                b.Disabled=!fits;buttons.Add(hero,b);tile=b;
            }
            else
            {
                tile=Region(parent,x+i*pitch,y,tileWidth,height);
                tile.MouseFilter=Control.MouseFilterEnum.Pass;
                Wash(tile,0,0,tileWidth,height,"ad93664c");Wash(tile,1,1,tileWidth-2,height-2,"181326ef");
            }
            tile.Name="EquipmentCompatibility-"+hero.Key;
            EquipmentPortrait(tile,hero,definition,4,(height-faceSize)/2,faceSize);
            L(tile,hero.Name.Split(' ')[0],faceSize+9,0,tileWidth-faceSize-12,height,18,fits?Ivory:Mute,true);
        }
        return buttons;
    }
    internal static void Indigo(Control c)
    {
        Pic(c,GD.Load<Texture2D>("res://assets/noooluth/panoramas/city.webp"),0,0,1672,941,true);
        Pic(c,GD.Load<Texture2D>("res://assets/combat-tome/indigo.webp"),0,0,1672,941,true).Modulate=new Color(1,1,1,.75f);
        Wash(c,0,0,1672,941,"0c091cb0");
        Wash(c,65,123,1542,1,"c79c6166");Wash(c,65,869,1542,1,"c79c6166");
    }
    internal static Label L(Control c,string text,float x,float y,float w,float h,int font=21,Color? ink=null,bool center=false,bool wrap=false)
    {
        var l=new Label{Position=new(x,y),Size=new(w,h),Text=text,ClipText=true,MouseFilter=Control.MouseFilterEnum.Ignore,
            HorizontalAlignment=center?HorizontalAlignment.Center:HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
            AutowrapMode=wrap?TextServer.AutowrapMode.WordSmart:TextServer.AutowrapMode.Off,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis};
        l.AddThemeFontSizeOverride("font_size",NativeTypography.FromLegacy(font));l.AddThemeColorOverride("font_color",ink??Ivory);
        if(font>=28)l.AddThemeFontOverride("font",Display);
        c.AddChild(l);return l;
    }
    internal static Button B(Control c,string text,float x,float y,float w,float h,Action? action,int size=21)
    {
        var b=new Button{Position=new(x,y),Size=new(w,h),CustomMinimumSize=new(w,h),Text=text,ClipText=true,
            TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis};
        b.AddThemeFontSizeOverride("font_size",NativeTypography.FromLegacy(size));
        if(size>=24)b.AddThemeFontOverride("font",Display);
        if(action!=null)b.Pressed+=action;
        Paint(b,false);c.AddChild(b);return b;
    }
    internal static void Paint(Button b,bool on,Color? rim=null,bool primary=false)
    {
        var ink=primary?new Color("28172a"):on?Brass:Ivory;
        b.AddThemeColorOverride("font_color",ink);
        foreach(var mode in new[]{"hover","focus","pressed","normal","disabled","hover_pressed"})
        {
            bool live=mode is "hover" or "focus" or "pressed" or "hover_pressed";
            var style=new StyleBoxFlat{BgColor=new(mode=="focus"?"00000000":mode=="disabled"?"211c2caa":
                primary?live?"ffdf9c":"e5bc7e":live?"47334afa":on?"50362de0":"161223bf"),
                BorderColor=live||on?Brass:rim??new Color("a181624c")};
            style.SetBorderWidthAll(live||on?2:1);style.SetCornerRadiusAll(3);
            style.ContentMarginLeft=style.ContentMarginRight=5;style.ContentMarginTop=style.ContentMarginBottom=0;
            b.AddThemeStyleboxOverride(mode,style);
            b.AddThemeColorOverride(mode=="normal"?"font_color":"font_"+mode+"_color",mode=="disabled"?Mute:ink);
        }
    }
    internal static (ScrollContainer Scroll,GridContainer Grid) Grid(Control c,int cols,float x,float y,float w,float h,int gap=8)
    {
        var sc=new ScrollContainer{Position=new(x,y),Size=new(w,h),HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,FollowFocus=true};
        var grid=new GridContainer{Columns=cols};
        grid.AddThemeConstantOverride("h_separation",gap);grid.AddThemeConstantOverride("v_separation",gap);
        c.AddChild(sc);sc.AddChild(grid);return(sc,grid);
    }
    internal static void Panel(Control c,float x,float y,float w,float h)
    {
        Wash(c,x,y,w,h,"b9986666");Wash(c,x+1,y+1,w-2,h-2,"100d1ffa");
        Wash(c,x+7,y+7,w-14,1,"c79c6133");L(c,"✦",x+w-34,y+10,29,25,17,Brass);
    }
    internal static void Compare(Control c,NativePrologueInventory.Fitting comparison,string hero,float x,float y,float w)
    {
        L(c,"EFFET SUR "+hero.ToUpperInvariant(),x,y,w,30,17,Brass);
        y+=34;
        if(comparison.Changes.Length==0)L(c,"Caractéristiques inchangées",x,y,w,32,20,Mute);
        foreach(var s in comparison.Changes)
        {
            int diff=s.After-s.Before;
            Wash(c,x,y+34,w,1,"bd976744");
            L(c,s.Name,x,y,w-245,34);L(c,s.Before.ToString(),x+w-246,y,60,34,21,Mute,true);
            L(c,"→",x+w-185,y,35,34,22,Brass,true);L(c,s.After.ToString(),x+w-148,y,60,34,22,Ivory,true);
            L(c,diff.ToString("+0;-0"),x+w-80,y,80,34,22,diff>0?Gain:Loss,true);
            y+=36;
        }
        if(comparison.Clips)L(c,CapNotice(comparison),x,y,w,34,18,Loss);
        if(comparison.Special!=null)L(c,comparison.Special,x,y+(comparison.Clips?34:0),w,34,17,Loss);
    }
    internal static string CapNotice(NativePrologueInventory.Fitting f)=>
        $"Perte immédiate de {string.Join(" et ",new[]{f.LostHp>0?$"{f.LostHp} PV":null,f.LostMp>0?$"{f.LostMp} PM":null}.Where(t=>t!=null))}";
    internal static Color EquipmentRarity(string? rarity)=>new(rarity?.ToLowerInvariant() switch
    {
        "uncommon"=>"72d595","rare"=>"81bae9","epic"=>"c49ce9","legendary"=>"ffb36b",
        "chromatic"=>"ead1fa",_=>"b8afbb"
    });
    internal static string EquipmentRarityName(string rarity)=>rarity.ToLowerInvariant() switch
    {
        "uncommon"=>"Non commune","rare"=>"Rare","epic"=>"Épique","legendary"=>"Légendaire","chromatic"=>"Chromatique",_=>"Commune"
    };
    internal static string SlotName(ForestSlot slot)=>slot switch
    {
        ForestSlot.MainWeapon=>"Arme",ForestSlot.Head=>"Tête",ForestSlot.Neck=>"Cou",ForestSlot.Cape=>"Cape",
        ForestSlot.Wrist=>"Brassards",ForestSlot.Hand=>"Mains",ForestSlot.Legs=>"Jambes",ForestSlot.Feet=>"Pieds",
        ForestSlot.Ring=>"Anneau",ForestSlot.Torso=>"Torse",ForestSlot.Belt=>"Ceinture",_=>"Bijou"
    };
    internal static Texture2D? Icon(string key)
    {
        if(NoOoluthEquipment.Find(key) is {} def)return GD.Load<Texture2D>($"res://assets/noooluth-equipment/{def.IconKey}.png");
        return key switch
        {
            NativePrologueInventory.PinKey=>NoOoluth.BasketIcon(),
            NoOoluthEquipment.HuskKey=>NoOoluth.HuskIcon(),
            HotelFinds.AppleKey=>GD.Load<Texture2D>("res://assets/noooluth-hotel/apple.png"),
            LuminescentMushroom.Key=>GD.Load<Texture2D>("res://assets/temple/annexes/faille-nord/champignon.webp"),
            TempleLibraryFinds.HemlockKey=>GD.Load<Texture2D>("res://assets/noooluth/fieldwork/leaf.webp"),
            ClearingEncounter.HerbKey or ExpeditionFinds.ManaHerbKey=>GD.Load<Texture2D>("res://assets/clairiere/medicinale-violette.webp"),
            NativePrologueInventory.PencilKey=>GD.Load<Texture2D>("res://assets/temple/atrium/crayon-alex.webp"),
            EngravedStones.RedKey=>GD.Load<Texture2D>("res://assets/temple/atrium/pierre-rouge.webp"),
            EngravedStones.BlueKey=>GD.Load<Texture2D>("res://assets/temple/atrium/pierre-bleue.webp"),
            EngravedStones.GreenKey=>GD.Load<Texture2D>("res://assets/temple/lentilles/pierre-verte.webp"),
            FolieFinds.FragmentKey or FolieFinds.OldKey=>FolieFindArt.Texture(key),
            FernFinds.OldRingKey=>GD.Load<Texture2D>("res://assets/temple/faille/vieille-bague.webp"),
            _=>CampItemArt.Crystal()
        };
    }
    internal static string Effect(RunItem item)=>item.DefinitionKey switch
    {
        NativePrologueInventory.PinKey=>"Composant d’entretien",
        NoOoluthEquipment.HuskKey=>"Matériau rare · À montrer à Arthur",
        HotelFinds.AppleKey=>HotelFinds.AppleEffect,
        TempleLibraryFinds.HemlockKey=>TempleLibraryFinds.HemlockEffect,
        LuminescentMushroom.Key=>LuminescentMushroom.EffectLabel,
        ExpeditionFinds.ManaHerbKey=>ExpeditionFinds.ManaHerbEffect,
        NativePrologueInventory.PencilKey=>"Objet de découverte",
        _=>FolieFinds.EffectLabel(item)??EngravedStones.EffectLabel(item)??
            (item.EffectType==RunItemEffectType.Heal?$"Restaure {item.EffectAmount} PV":"Aucun effet")
    };
}
