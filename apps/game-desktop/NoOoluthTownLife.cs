using Godot;

public partial class NoOoluth
{
    // Guards/merchants keep their real duties. Other residents occasionally
    // take short walks, stop, meet a neighbour and then go their separate ways.
    const float TownHearing=325, TownMeeting=210, TownRoam=260;
    readonly Random townRandom=new(4183);
    readonly Dictionary<string,int> townExchangeCounts=[];
    readonly Dictionary<string,string> townLastExchange=[];
    readonly Dictionary<string,float> townChatterCooldowns=[];
    AmbientConversation<TownActor>? townExchange;
    float townChatterDelay=.6f,townSocialClock;
    int townExchangeSequence;
    static readonly string[][] TownOverheard=[
        ["J’ai entendu dire que le givre bloque certains passages.","Certes, mais il en libère d’autres. Ce monde est vraiment bien fait."],
        ["La rivière semblait infranchissable hier.","Attends le prochain gel. Il arrive que l’eau devienne un chemin."],
        ["Les racines ont encore changé de forme.","Depuis la sécheresse, certains passages sont accessibles à pied."],
        ["Les troupeaux quittent les bassins.","Ils sentent les changements des astres bien avant nous."],
        ["As-tu vérifié les prévisions ?","Oui, mais au-delà d’une semaine, mieux vaut rester prudent."],
        ["La forêt a tremblé cette nuit.","No’Ooluth est passé au-dessus des arbres. On l’entend de loin."],
        ["Je vais réparer le toit avant le prochain orage.","Bonne idée. Les rafales emportent tout ce qui n’est pas fixé."],
        ["Les étrangers cherchaient leur amie.","J’espère qu’ils la retrouveront. Il existe des abris dans la jungle."],
        ["Tu as vu les trois soleils ce matin ?","Oui. Profitons de l’accalmie avant qu’ils ne se séparent."],
        ["Les astrologues ont encore travaillé toute la nuit.","Sans leurs observations, nous ne pourrions pas sortir de la cité."],
        ["Les réserves ont bien tenu cette fois.","Heureusement. Préparons-en d’autres avant les prochains froids."],
        ["Cette lumière est si douce aujourd’hui.","J’aimerais qu’elle dure encore un peu."]
    ];
    bool TownMobile(TownActor a)=>a.Gate==null&&!a.Spec.Merchant;
    bool TownCanChatter(TownActor a)=>a.Spec.AmbientChatter&&a.Gate==null&&a!=townPending;
    bool TownHears(TownActor a)=>Height==NoOoluthTerrain.Ground&&Foot.DistanceTo(a.Pose.Foot)<=TownHearing;
    void UpdateTownFootprints(TownActor? omit=null,TownActor? other=null)
      =>terrain.CityResidentFootprints=townActors.Where(a=>a!=omit&&a!=other).Select(a=>a.Pose.Foot).ToArray();
    bool TownGround(TownActor a,Vector2 p)
    {
        if(p.DistanceTo(a.Home)>TownRoam||terrain.Region(p).RegionId!="city"||terrain.Ramp(p)||!terrain.Can(p)||
           p.DistanceTo(NoOoluthHotelLayout.CityDoor)<105||p.DistanceTo(NoOoluthLabLocation.DoorFoot)<65||
           NoOoluthCityGates.All.Any(g=>p.DistanceTo(g.Approach)<120))return false;
        return townActors.All(n=>n==a||n.Pose.Foot.DistanceTo(p)>60)&&
            p.DistanceTo(Foot)>52&&new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down}.All(d=>terrain.Can(p+d*15));
    }
    bool TownClearWalk(TownActor a,Vector2 dest)
    {
        // Test the whole swept route incl. clearance. This avoids walking
        // through decor or occupying the player's path as actors cross.
        int n=Math.Max(1,Mathf.CeilToInt(a.Pose.Foot.DistanceTo(dest)/9));
        for(int i=1;i<=n;i++)if(!TownGround(a,a.Pose.Foot.Lerp(dest,i/(float)n)))return false;
        return true;
    }
    Vector2? TownNextDestination(TownActor a)
    {
        // Neighbours attract at intervals, but do not become permanent pairs.
        // All destinations, including a meeting spot, are legal floor samples.
        var neighbours=townActors.Where(b=>b!=a&&TownCanChatter(b)&&b.Pose.Foot.DistanceTo(a.Pose.Foot)<430)
            .OrderBy(b=>b.Pose.Foot.DistanceSquaredTo(a.Pose.Foot)).ToArray();
        if(neighbours.Length>0&&townRandom.NextDouble()<.48)
        {
            var b=neighbours[townRandom.Next(Math.Min(2,neighbours.Length))];
            var away=(a.Pose.Foot-b.Pose.Foot).Normalized();
            foreach(float angle in new[]{0f,.5f,-.5f,1f,-1f,1.8f,-1.8f})
            {
                var p=b.Pose.Foot+away.Rotated(angle)*108;
                if(p.DistanceTo(a.Pose.Foot)>28&&TownClearWalk(a,p))return p;
            }
        }
        for(int i=0;i<24;i++)
        {
            var p=a.Home+Vector2.Right.Rotated((float)townRandom.NextDouble()*Mathf.Tau)*(45+(float)townRandom.NextDouble()*205);
            if(p.DistanceTo(a.Pose.Foot)>45&&TownClearWalk(a,p))return p;
        }
        return null;
    }
    bool TownCanConverse(TownActor a,TownActor b)
    {
        if(!TownCanChatter(a)||!TownCanChatter(b)||!TownHears(a)||!TownHears(b))return false;
        float distance=a.Pose.Foot.DistanceTo(b.Pose.Foot);
        if(distance<61||distance>TownMeeting||a.Moving||b.Moving)return false;
        // Don't hear exchanges between residents on opposite sides of walls.
        UpdateTownFootprints(a,b);
        try{return terrain.Segment(a.Pose,b.Pose.Foot,out var end,6)&&end.Height==NoOoluthTerrain.Ground;}
        finally{UpdateTownFootprints();}
    }
    void StopTownExchange(float delay=5)
    {
        if(townExchange is {} exchange)
        {
            // Resuming on their own schedules is important: the actors must
            // not spend the whole day facing one another.
            foreach(var a in new[]{exchange.First,exchange.Second})a.Wait=1.1f+(float)townRandom.NextDouble()*1.7f;
            townChatterCooldowns[PairKey(exchange.First,exchange.Second)]=townSocialClock+25;
            townExchange=null;
            townChatterDelay=Math.Max(townChatterDelay,delay);
            hud?.QueueRedraw();
        }
    }
    static string PairKey(TownActor a,TownActor b)=>string.CompareOrdinal(a.Spec.Key,b.Spec.Key)<0?a.Spec.Key+":"+b.Spec.Key:b.Spec.Key+":"+a.Spec.Key;
    void StartTownExchange(TownActor a,TownActor b)
    {
        var key=PairKey(a,b);
        int count=townExchangeCounts.GetValueOrDefault(key);
        // A rotating set of authored exchanges, with pair history to avoid
        // repeating the same snippet when the player returns to a group.
        int sequence=townExchangeSequence++;
        string[] lines=TownOverheard[sequence%TownOverheard.Length];
        // In addition to common rumours, professions and current weather
        // change what people might be talking about.
        if(sequence>0&&sequence%3==1)
        {
            if(a.Spec.Merchant||b.Spec.Merchant)
                lines=["Comment tiennent tes réserves ?","Je les rentre dès que les astres s’agitent. Rien ne se conserve dehors."];
            else if(a.Spec.Key is "moteno" or "corven"||b.Spec.Key is "moteno" or "corven")
                lines=["Vos relevés sont-ils concordants ?","Pour les prochains jours, oui. Après, il faudra observer de nouveau."];
            else lines=currentClimate switch
            {
                NoOoluthWeather.Climate.Frost=>["Le givre gagne les rives.","Les passages changent. Ne te fie pas à ton ancien trajet."],
                NoOoluthWeather.Climate.Drought=>["Le niveau de l’eau a beaucoup baissé.","Ces bassins cachent des chemins quand ils s’assèchent."],
                NoOoluthWeather.Climate.Storm=>["Entends-tu les rafales, au-delà de la montagne ?","Laissons passer cet orage avant de reprendre les chemins."],
                NoOoluthWeather.Climate.Darkness=>["La lumière a encore décliné.","Reste près des abris quand les astres disparaissent."],
                NoOoluthWeather.Climate.Transition=>["Le ciel change de nouveau.","Gardons un œil sur les prévisions."],
                _=>lines
            };
        }
        if(townLastExchange.GetValueOrDefault(key)==lines[0])
            lines=TownOverheard[(sequence+1)%TownOverheard.Length];
        townExchangeCounts[key]=count+1;townLastExchange[key]=lines[0];
        if(count%2==1)(a,b)=(b,a);
        a.Destination=b.Destination=null;a.Moving=b.Moving=false;
        a.Facing=(b.Pose.Foot-a.Pose.Foot).Normalized();b.Facing=-a.Facing;
        townExchange=new(a,b,lines);hud.QueueRedraw();
    }
    void TickTownLife(float dt)
    {
        if(!TownActive||!CanExplore||arts.IsOpen||townPending!=null)
        {
            StopTownExchange();foreach(var a in townActors)a.Moving=false;return;
        }
        if(dt<=0)return;
        townSocialClock+=dt;townChatterDelay=Math.Max(0,townChatterDelay-dt);
        if(townExchange is {} exchange)
        {
            if(!TownHears(exchange.First)||!TownHears(exchange.Second)){StopTownExchange();}
            else
            {
                exchange.Advance(dt);
                if(exchange.Finished)StopTownExchange(8);
            }
        }
        // Local simulation only; far-away residents resume when the camera
        // approaches rather than spending CPU on imperceptible motion.
        foreach(var a in townActors)
        {
            a.Moving=false;
            if(a.Spec.NotesPatrol)
            {
                TickNotesPatrol(a,dt);
                continue;
            }
            if(!TownMobile(a)||townExchange?.Includes(a)==true||a==townPending||a.Pose.Foot.DistanceTo(Foot)>1000)continue;
            if(a.Wait>0){a.Wait-=dt;continue;}
            UpdateTownFootprints(a);
            try
            {
                if(a.Destination==null)
                {
                    a.Destination=TownNextDestination(a);
                    if(a.Destination==null){a.Wait=2.5f+(float)townRandom.NextDouble()*4;continue;}
                }
                var dest=a.Destination.Value;
                var step=a.Pose.Foot.MoveToward(dest,a.Speed*dt);
                if(!TownGround(a,step)||!terrain.Segment(a.Pose,step,out var next,3)||next.Height!=NoOoluthTerrain.Ground)
                {
                    a.Destination=null;a.Wait=2+(float)townRandom.NextDouble()*3;continue;
                }
                var motion=next.Foot-a.Pose.Foot;
                if(motion.LengthSquared()>.0001f)
                {a.Stride+=motion.Length();a.Facing=motion.Normalized();a.Pose=next;a.Moving=true;}
                if(a.Pose.Foot.DistanceTo(dest)<1)
                {a.Destination=null;a.Wait=4+(float)townRandom.NextDouble()*8;a.Moving=false;}
            }
            finally{UpdateTownFootprints();}
        }
        if(townExchange!=null||townChatterDelay>0)return;
        // One heard conversation at a time, even with multiple possible pairs.
        var pairs=(from a in townActors from b in townActors
                   where string.CompareOrdinal(a.Spec.Key,b.Spec.Key)<0&&TownCanConverse(a,b)
                   &&townChatterCooldowns.GetValueOrDefault(PairKey(a,b))<=townSocialClock
                   orderby townExchangeCounts.GetValueOrDefault(PairKey(a,b)), Foot.DistanceTo((a.Pose.Foot+b.Pose.Foot)*.5f)
                   select (a,b)).ToArray();
        if(pairs.Length>0)StartTownExchange(pairs[0].a,pairs[0].b);
        else townChatterDelay=.45f;
    }
    void DrawTownSpeech()
    {
        if(!TownActive||!CanExplore||arts.IsOpen||townExchange?.VisibleText is not {} text||!TownHears(townExchange.Speaker))return;
        var head=world.GetGlobalTransformWithCanvas()* (townExchange.Speaker.Pose.Foot-new Vector2(0,Cell*.88f));
        if(new Rect2(Vector2.Zero,viewport).HasPoint(head))AmbientSpeechBubble.Draw(hud,head,viewport,text);
    }
}

public partial class NoOoluth
{
    async Task VerifyTownAmbient(Func<string,Task> capture)
    {
        if(currentClimate!=NoOoluthWeather.Climate.Calm&&!ApplyClimate(NoOoluthWeather.Climate.Calm))
            throw new Exception("Retour au calme impossible.");
        var start=townActors.ToDictionary(a=>a.Spec.Key,a=>a.Pose.Foot);
        var fixedResidents=townActors.Where(a=>!TownMobile(a)).ToArray();
        // Real terrain, real citizens, no artificial pair placement. Search
        // actual local public paving, then simulate time as normal exploration.
        var candidates=(from a in townActors from b in townActors
                        where string.CompareOrdinal(a.Spec.Key,b.Spec.Key)<0&&TownCanChatter(a)&&TownCanChatter(b)
                        orderby a.Pose.Foot.DistanceSquaredTo(b.Pose.Foot)
                        select (a.Pose.Foot+b.Pose.Foot)*.5f).ToArray();
        bool walked=false,visible=false;
        foreach(var point in candidates.Take(15))
        {
            var stands=Enumerable.Range(0,16).Select(i=>point+Vector2.Right.Rotated(i*Mathf.Tau/16)*135)
                .Where(p=>terrain.Can(p)&&terrain.Region(p).RegionId=="city"&&!terrain.Ramp(p)).OrderBy(p=>p.DistanceSquaredTo(point)).ToArray();
            if(stands.Length==0)continue;
            pose=new(stands[0],NoOoluthTerrain.Ground);focus=Foot;StopMovement();UpdateProgress(false);Layout(0,0);
            for(int i=0;i<640&&townExchange==null;i++)
            {
                TickTownLife(.05f);
                walked|=townActors.Any(a=>a.Moving&&a.Stride>7&&ExplorationCharsets.Frame(a.Stride,true)>0);
                if(!terrain.Can(Foot,Height)||townActors.Any(a=>a.Spec.NotesPatrol?!InPatrolCity(a.Pose):a.Pose.Foot.DistanceTo(a.Home)>TownRoam+1)||
                   fixedResidents.Any(a=>a.Pose.Foot!=start[a.Spec.Key]))
                    throw new Exception("La promenade a modifié un garde, franchi sa zone ou bloqué le joueur.");
                foreach(var a in townActors)
                {
                    UpdateTownFootprints(a);
                    if(!terrain.Can(a.Pose.Foot)||townActors.Any(b=>a!=b&&a.Pose.Foot.DistanceTo(b.Pose.Foot)<59))
                        throw new Exception("Appui ou espacement de résident invalide : "+a.Spec.Key);
                }
                UpdateTownFootprints();
            }
            if(townExchange!=null){visible=true;break;}
        }
        if(!visible)throw new Exception("Aucune conversation spontanée près des habitants.");
        var first=townExchange!;
        if(!TownHears(first.First)||!TownHears(first.Second)||first.VisibleText==null||first.Turn!=0)throw new Exception("Premier échange invalide.");
        GD.Print($"NOOOLUTH_AMBIENT_PAIR {first.First.Spec.Key} / {first.Second.Spec.Key} à {Foot}");
        focus=Foot;Layout(0,0);await capture("bulle-01");
        TickTownLife(2.95f);
        if(first.VisibleText==null||first.Speaker!=first.First)throw new Exception("La première bulle ne reste pas trois secondes.");
        TickTownLife(.1f);
        if(first.VisibleText!=null)throw new Exception("Pas de respiration entre locuteurs.");
        TickTownLife(.31f);
        if(first.VisibleText==null||first.Speaker!=first.Second)throw new Exception("Réponse du second habitant absente.");
        Layout(0,0);await capture("bulle-02");
        var target=first.Second;
        var interaction=Enumerable.Range(0,16).Select(i=>target.Pose.Foot+Vector2.Right.Rotated(i*Mathf.Tau/16)*72)
            .FirstOrDefault(p=>terrain.Can(p)&&terrain.Region(p).RegionId=="city");
        if(interaction==Vector2.Zero)throw new Exception("Locuteur inaccessible.");
        pose=new(interaction,NoOoluthTerrain.Ground);focus=Foot;Layout(0,0);
        if(!TownClick(target.Pose.Foot-new Vector2(0,33))||!TownTalking||townSpeaker!=target||townExchange!=null||
            townLines!=target.Spec.Lines)throw new Exception("Le clic ne remplace pas l'échange par le dialogue habituel.");
        await capture("conversation-interrompue");while(TownTalking)AdvanceTownTalk();if(ShopOpen)CloseTownShop();
        // Observe another real exchange, and subsequent animated movement.
        bool different=false;
        for(int i=0;i<2400;i++)
        {
            TickTownLife(.05f);
            walked|=townActors.Any(a=>a.Moving&&a.Stride>7);
            if(townExchange is {} another&&!ReferenceEquals(another,first)&&another.VisibleText!=null&&another.VisibleText!=TownOverheard[0][0])
            {different=true;break;}
        }
        if(!different||!walked)throw new Exception("Les habitants ne reprennent pas vie ou les échanges ne varient pas.");
        // Modal overlays must not compete with ambient dialogue, and no
        // visible line may survive the user moving out of earshot.
        if(townExchange!=null)
        {
            menu.Show();TickTownLife(.05f);menu.Hide();
            if(townExchange!=null)throw new Exception("Le menu n’interrompt pas la parole ambiante.");
        }
        var outOfRange=townActors.First(a=>a.Gate!=null).Pose.Foot+new Vector2(72,0);
        if(!terrain.Can(outOfRange))outOfRange=NoOoluthLabLocation.DoorFoot;
        pose=new(outOfRange,NoOoluthTerrain.Ground);focus=Foot;TickTownLife(.05f);
        if(townExchange!=null&&!TownHears(townExchange.First))throw new Exception("Conversation visible à distance.");
        // Walking positions survive all six weather plate swaps whenever
        // their feet remain on legal floor. Gates and stall owners stay fixed.
        foreach(var climate in Enum.GetValues<NoOoluthWeather.Climate>())
        {
            var feet=townActors.ToDictionary(a=>a.Spec.Key,a=>a.Pose.Foot);
            if(climate!=currentClimate&&!ApplyClimate(climate))throw new Exception("Cycle météo de vie ambiante bloqué.");
            foreach(var a in townActors)
            {
                UpdateTownFootprints(a);
                if(!terrain.Can(a.Pose.Foot)||a.Pose.Foot.DistanceTo(feet[a.Spec.Key])>1)
                    throw new Exception("Téléportation de citoyen au changement de climat : "+a.Spec.Key);
            }
            UpdateTownFootprints();
            // The player stands on the public street; test independent
            // walking after each new climate, not just the static spawn.
            pose=new(NoOoluthLabLocation.DoorFoot,NoOoluthTerrain.Ground);focus=Foot;Layout(0,0);
            for(int i=0;i<100;i++)
            {
                TickTownLife(.05f);
                if(!terrain.Can(Foot,Height)||!terrain.CityExitGuardsEnabled)throw new Exception("Météo : collision du joueur ou sortie déverrouillée.");
            }
        }
        GD.Print("NOOOLUTH_TOWN_LIFE_OK : marche par véritables poses, appuis contrôlés, interlocuteurs alternés 3 s, variation, clic prioritaire et six climats.");
    }
}
