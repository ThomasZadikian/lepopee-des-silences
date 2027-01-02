using Godot;

// Run native scene transitions, including the actual host movement and return.
public partial class TempleAnnexProof : Node
{
    public override void _Ready()=>CallDeferred(nameof(Begin));
    void Begin()=>Run(GetTree());
    static Vector2 Foot(Node? node)=>node switch
    {
        TempleScene t=>t.AnnexTestFoot,TempleGallery g=>g.AnnexTestFoot,TempleLentilles l=>l.AnnexTestFoot,
        TempleFolie f=>f.AnnexTestFoot,TempleFern f=>f.AnnexTestFoot,_=>throw new Exception("Salle parente incorrecte.")
    };
    static async void Run(SceneTree tree)
    {
        try
        {
            foreach(var l in TempleAnnexLinks.All)
            {
                if(NativePrologueTravel.ScenePath(l.Key)!=l.ScenePath||!ResourceLoader.Exists(l.ScenePath,"PackedScene"))
                    throw new Exception("Routage invalide : "+l.Key);
                NativeProfile.Name="Contrôle";
                NativeProfile.Inventory=new NativePrologueInventory();
                NativeProfile.Inventory.MarkTemplePresented();
                if(l.Parent is "lentilles" or "folie" or "faille")
                {
                    NativeProfile.Inventory.IntroduceArtsFromStory();
                    if(l.Parent is "folie" or "faille")
                    {
                        NativeProfile.Inventory.ObserveLensRock();if(!NativeProfile.Inventory.MoveLensRock())throw new Exception("Précondition de déplacement du rocher.");
                        NativeProfile.Inventory.FolieEncounters.MarkPresented();
                    }
                }
                if(l.Parent=="faille")
                {
                    var bag=NativeProfile.Inventory;
                    // Existing eleven-room completion must survive the new post-temple area.
                    if(NativePrologueInventory.TempleRoomKeys.Length!=11)throw new Exception("Le compteur du temple a changé.");
                    foreach(var key in NativePrologueInventory.TempleRoomKeys)bag.VisitTempleRoom(key);
                    if(!bag.TempleExplorationComplete)throw new Exception("Ancienne quête 11/11.");
                    bag.Grotto.Present();bag.Grotto.Begin();bag.Grotto.Complete();bag.Grotto.FinishAftermath();
                    if(!bag.CompleteFernIntro())throw new Exception("Précondition de Faille.");
                }
                var checkpoint=NativePrologueTravel.Destination(l.Parent,l.Return,4,2);
                // Start in actual parent at the exact safe return anchor
                // to isolate side travel from unrelated first-entry cutscenes.
                NativePrologueTravel.Pass(tree,checkpoint);
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                if(tree.CurrentScene?.SceneFilePath!=NativePrologueTravel.ScenePath(l.Parent)||Foot(tree.CurrentScene)!=l.Return)
                    throw new Exception("Point parental invalide : "+l.Id);
                switch(tree.CurrentScene)
                {
                    case TempleScene host:host.VerifyAnnexEnter(l);break;
                    case TempleGallery host:host.VerifyAnnexEnter(l);break;
                    case TempleLentilles host:host.VerifyAnnexEnter(l);break;
                    case TempleFolie host:host.VerifyAnnexEnter(l);break;
                    case TempleFern host:host.VerifyAnnexEnter(l);break;
                    default:throw new Exception("Salle parente introuvable.");
                }
                var expected=NativePrologueInventory.Restore(NativeProfile.Inventory.Export());
                expected.VisitTempleRoom(l.Key);
                var before=expected.Export();
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                if(tree.CurrentScene is not TempleAnnex room||room.RoomId!=l.Id||room.SceneFilePath!=l.ScenePath)
                    throw new Exception("Mauvaise annexe : "+l.Id);
                if(!NativePrologueInventory.Equivalent(before,NativeProfile.Inventory.Export()))
                    throw new Exception("La visite d’annexe doit seulement mettre à jour le compteur des salles.");
                var saved=room.VerifyRoom();
                if(l.Id=="quartiers")await room.VerifyPrayerDiscovery();
                NativePrologueTravel.Pass(tree,NativePrologueTravel.PrepareResume(saved)??throw new Exception("Reprise indisponible."));
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                if(tree.CurrentScene is not TempleAnnex resumed||resumed.RoomId!=l.Id)throw new Exception("Mauvaise annexe reprise.");
                resumed.VerifyResumedAndReturn(saved);
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                if(Foot(tree.CurrentScene)!=l.Return||tree.CurrentScene?.SceneFilePath!=NativePrologueTravel.ScenePath(l.Parent)||
                    !CampDomainProof.EquivalentAfterWalking(before,NativeProfile.Inventory.Export()))
                    throw new Exception("Retour d'annexe incorrect ou progression modifiée : "+l.Id);
                GD.Print("TEMPLE_ANNEX_ROUNDTRIP_OK : "+l.Id);
                if(l.Parent=="faille")
                {
                    if(!NativeProfile.Inventory.TempleExplorationComplete||NativeProfile.Inventory.TempleRoomsVisited!=11)throw new Exception("Ancien 11/11 altéré.");
                    GD.Print("FERN_NORTH_COMPAT_OK : retour, ancienne quête 11/11 et éboulement préservés.");
                }
            }
            GD.Print("TEMPLE_ANNEX_ROUTES_OK : sept salles, quatorze passages réels, sauvegardes et inventaire préservés.");
            tree.Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());tree.Quit(1);}
    }
}
