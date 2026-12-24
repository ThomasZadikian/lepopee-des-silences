using Godot;

// Mise en scène des dialogues importants sur la carte active. Aucun sprite
// dupliqué : les acteurs existants changent de place sous le fondu opaque.
public partial class Camp
{
    sealed record ConversationMark(string Id,Vector2 Foot);
    const float StageClose=.24f, StageBlack=.10f, StageOpen=.34f;
    string stagedConversation="";
    readonly Dictionary<string,Vector2> conversationFeet=[];
    Vector2 conversationFocus, savedConversationPos;
    int savedConversationRow;
    bool savedConversationFlip, savedConversationFollow, closingConversation, acceptedConversation, stageChanged;
    float stageClock, stageSavedZoom;
    bool stageTransition;
    ColorRect? conversationVeil;
    bool ConversationActive=>stagedConversation!="";
    bool ConversationPlaced=>conversationFeet.Count>0;
    static readonly ConversationMark[] HizumiMarks=[
        new("porteur",new(888,448)),new("mane",new(968,448))];
    static readonly ConversationMark[] SiblingsMarks=[
        new("porteur",new(824,752)),new("mane",new(792,656)),
        new("mina",new(736,704)),new("thomas",new(880,704))];

    void BeginConversationStage(string id)
    {
        if(ConversationActive)throw new InvalidOperationException("Conversation déjà mise en scène.");
        stagedConversation=id;savedConversationPos=pos;savedConversationRow=row;savedConversationFlip=flip;
        savedConversationFollow=follow;stageSavedZoom=zoom;zoomSince=-1;
        route.Clear();pending=null;noticeTime=0;
        StartConversationFade(false);
    }

    void StartConversationFade(bool closing)
    {
        closingConversation=closing;stageClock=0;stageChanged=false;stageTransition=true;
        notebookButton.Hide();notebookButton.Disabled=true;
        if(conversationVeil==null)
        {
            var layer=new CanvasLayer{Layer=20};AddChild(layer);
            conversationVeil=new ColorRect{Color=Colors.Black,Size=extent,
                MouseFilter=Control.MouseFilterEnum.Ignore,Modulate=new Color(1,1,1,0)};
            layer.AddChild(conversationVeil);
        }
        conversationVeil.Show();
    }

    void TickConversationFade(float dt)
    {
        stageClock+=dt;
        if(stageClock>=StageClose&&!stageChanged)
        {
            stageChanged=true;
            if(closingConversation)RestoreConversationStage();
            else PlaceConversationStage();
        }
        float opacity=stageClock<StageClose?Mathf.SmoothStep(0,1,stageClock/StageClose):
            1-Mathf.SmoothStep(0,1,(stageClock-StageClose-StageBlack)/StageOpen);
        conversationVeil!.Modulate=new Color(1,1,1,Mathf.Clamp(opacity,0,1));
        if(stageClock<StageClose+StageBlack+StageOpen)return;
        stageTransition=false;conversationVeil.Hide();
        if(closingConversation)
        {
            string ended=stagedConversation;stagedConversation="";
            notebookButton.Show();notebookButton.Disabled=false;
            if(acceptedConversation)
            {
                Save(showNotice:false);
                Say(ended=="hizumi"?"Hizumi a rejoint le groupe":"Mina et Satyr ont rejoint le groupe");
            }
        }
        else pageTime=0;
    }

    void PlaceConversationStage()
    {
        var marks=stagedConversation=="hizumi"?HizumiMarks:SiblingsMarks;
        foreach(var mark in marks)
        {
            if(!grid.Can(mark.Foot))throw new InvalidOperationException("Position de dialogue impraticable : "+mark.Id);
            conversationFeet.Add(mark.Id,mark.Foot);
        }
        var center=marks.Select(m=>m.Foot).Aggregate(Vector2.Zero,(a,b)=>a+b)/marks.Length;
        conversationFocus=center+new Vector2(0,72);
        pos=conversationFeet["porteur"];Face(center-pos);
        zoom=reducedTutorialMotion?1:Math.Max(stageSavedZoom,1.48f);
    }

    void EndConversationStage(bool accepted)
    {
        if(stageTransition)return;
        acceptedConversation=accepted;
        StartConversationFade(true);
    }

    void RestoreConversationStage()
    {
        // En cas d'annulation, rétablir exactement la position précédente.
        // Après la dernière réplique, le Porteur reste sur son nouvel appui.
        if(acceptedConversation)
        {
            if(stagedConversation=="hizumi"&&phase==1)phase=2;
            if(stagedConversation=="siblings"&&phase==2)phase=3;
        }
        else{pos=savedConversationPos;row=savedConversationRow;flip=savedConversationFlip;}
        conversationFeet.Clear();
        dialog="";pages.Clear();
        follow=savedConversationFollow;zoom=follow?FollowZoom:1;zoomSince=-1;
    }

    bool TryConversationPose(Actor a,out Vector2 foot,out int direction,out bool mirror)
    {
        direction=a.Row;mirror=a.Flip;
        if(!conversationFeet.TryGetValue(a.Id,out foot))return false;
        var center=conversationFeet.Values.Aggregate(Vector2.Zero,(x,y)=>x+y)/conversationFeet.Count;
        (direction,mirror)=Facing(center-foot);
        return true;
    }

    void PreviewCompanionConversation(string id)
    {
        if(id is not ("hizumi" or "siblings"))throw new ArgumentException("Conversation inconnue.");
        phase=id=="hizumi"?1:2;pos=sites[id].Stand;Layout();
        // L'aperçu emploie la même interaction et le même dialogue que le jeu.
        _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
        if(!ConversationActive)throw new InvalidOperationException("Aperçu de rencontre indisponible.");
    }

    // Test de la vraie séquence de recrutement (incluant le contrôle du
    // fondu, l'annulation, les sprites visibles et le dernier appui).
    void VerifyConversationStage(string id)
    {
        int initialPhase=phase;
        var initialPos=pos;bool initialFollow=follow;
        Interact(sites[id]);
        if(!stageTransition||ConversationPlaced||phase!=initialPhase)throw new Exception("Le fondu doit précéder les placements.");
        void FinishFade()
        {
            for(int i=0;i<30&&stageTransition;i++)
            {
                var oldPage=page;
                _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
                _Input(new InputEventKey{Keycode=Key.V,Pressed=true});
                _Input(new InputEventKey{Keycode=Key.C,Pressed=true});
                _Input(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=true,Position=new(900,480)});
                if(page!=oldPage||notebook.IsOpen||follow!=initialFollow)throw new Exception("Commande acceptée pendant le fondu.");
                _Process(.05);
            }
            if(stageTransition)throw new Exception("Fondu bloqué.");
        }
        FinishFade();
        int expected=id=="hizumi"?2:4;
        if(conversationFeet.Count!=expected||phase!=initialPhase||dialog!=id||page!=0||
           actors.Count(a=>a.Hero&&a.Art.Sprite.Visible&&conversationFeet.ContainsKey(a.Id))!=expected-1||
           conversationFeet.Values.Any(p=>!grid.Can(p))||conversationFeet.Values.Distinct().Count()!=expected)
            throw new Exception("Participants ou disposition de dialogue incorrects.");
        foreach(var a in actors.Where(a=>a.Hero&&conversationFeet.ContainsKey(a.Id)))
        {
            TryConversationPose(a,out var foot,out int r,out bool mirrored);
            if(a.Art.Key!=Order(foot.Y)||((AtlasTexture)a.Art.Sprite.Texture).Region.Position.Y!=128*r||a.Art.Sprite.FlipH!=mirrored)
                throw new Exception("Ancrage ou regard incorrect : "+a.Id);
        }
        if(id=="siblings")
        {
            var script=data.GetProperty("siblings").EnumerateArray().ToArray();
            var expectedPages=script.SelectMany(line=>
            {
                var speaker=Str(line,"speaker");
                return NativeUi.Paginate(NativeProfile.Dialogue(Str(line,"text"))).Select(text=>
                    new Page(Str(data.GetProperty("speakers"),speaker),text,Str(data.GetProperty("portraits"),speaker)));
            }).ToArray();
            if(script.Length<22||!pages.SequenceEqual(expectedPages)||
               !pages.Any(p=>p.Name=="Mina Rastre")||!pages.Any(p=>p.Name=="Satyr Rastre")||
               !pages.Any(p=>p.Name=="Hizumi Mastore")||
               !string.Join(" ",pages.Select(p=>p.Text.Replace('\n',' '))).Contains("origines mêmes")||
               !Str(script[^1],"text").StartsWith("Retournons voir Basile.",StringComparison.Ordinal))
                throw new Exception("Dialogue de recrutement incomplet.");
        }
        Dismiss();FinishFade();
        if(ConversationActive||dialog!=""||phase!=initialPhase||pos!=initialPos||follow!=initialFollow)
            throw new Exception("Annulation d'une conversation avec progression ou déplacement.");
        Interact(sites[id]);FinishFade();
        while(!stageTransition)
        {
            if(phase!=initialPhase)throw new Exception("Recrutement avant la dernière réplique.");
            pageTime=999;Advance();
        }
        FinishFade();
        if(phase!=initialPhase+1||ConversationActive||dialog!=""||!notebookButton.Visible||
            actors.Any(a=>a.Hero&&a.Site==id&&a.Art.Sprite.Visible))
            throw new Exception("Validation ou retour au Porteur seul incorrect.");
        if(id=="siblings")
        {
            var roster=ExplorerNotebook.Party(NativeProfile.DisplayName,phase);
            if(!roster.Select(e=>e.Key).SequenceEqual(new[]{"porteur","mane","thomas","mina"})||
               roster[2].Name!="Satyr Rastre"||roster[3].Name!="Mina Rastre"||
               ObjectiveText!="Aller voir Basile"||notice!="Mina et Satyr ont rejoint le groupe"||
               actors.Any(a=>a.Hero&&a.Art.Sprite.Visible)||follow!=initialFollow||
               Math.Abs(zoom-(follow?FollowZoom:1))>.001f||!grid.Can(pos))
                throw new Exception("Équipe, notification, objectif ou caméra après recrutement incohérents.");
            // Le vrai Carnet est accessible avant la prochaine interaction avec Basile.
            notebook.Verify(4);
            var at=pos;
            var walk=new InputEventKey{Keycode=Key.Right,PhysicalKeycode=Key.Right,Pressed=true};
            Input.ParseInputEvent(walk);Input.FlushBufferedEvents();
            try{_Process(.05);}
            finally{walk.Pressed=false;Input.ParseInputEvent(walk);Input.FlushBufferedEvents();}
            if(pos.X<=at.X||!grid.Can(pos)||!player.Art.Sprite.Visible||dialog!="")
                throw new Exception("Le Porteur ne reprend pas le contrôle après le recrutement.");
            GD.Print("CAMP_PARTY_RECRUITED_OK : équipe complète, objectif Basile, notification et exploration libre.");
        }
        GD.Print("CAMP_CONVERSATION_STAGE_OK "+id+" : fondu, regards, participants, annulation et recrutement.");
    }
}
