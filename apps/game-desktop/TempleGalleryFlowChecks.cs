using Godot;

public partial class TempleGallery
{
    void VerifyGalleryFlow()
    {
        try
        {
            void Require(bool good,string fact){if(!good)throw new InvalidOperationException(fact);}
            NativePrologueTravel.VerifyBag(GetTree());
            Require(connected&&!transitioning&&!dialog.Visible&&NativeProfile.Inventory.TemplePresented&&
                NativeProfile.Inventory.PriestessPending&&blessingAura.Visible,"inventaire, aura et présentation du vestibule transmis");
            string stage=NativePrologueTravel.Stage(GetTree());
            if(stage=="gallery-after-temple")
            {
                Require(foot==entrance&&!galleryVeil.Unlocked&&!galleryVeil.Active&&!returnBubble.Visible&&galleryPassages.Any(p=>p.Node.Visible),
                    "entrée sud sans retour automatique ni déverrouillage prématuré");
                // Run all authored geometry and occlusion proofs in the actual
                // connected scene, then physically enter the side room.
                Verify();
                NativePrologueTravel.UpdateProofBag(GetTree());
                Require(foot==entrance,"fin du parcours de vérification près de l'entrée");
                Go(west);for(int i=0;i<1800&&path.Count>0;i++)Tick(.05f,false);
                Require(foot.DistanceTo(west)<20&&!transitioning,"accès à l’annexe sans changement de carte");
                // Real book, objective and shared menu all retain their context.
                notebook.VerifyDiscoveries(true,true);notebook.VerifyCompanionNotes(true);
                NativePrologueTravel.SetStage(GetTree(),"lentilles-after-gallery");
                Go(stairs,RouteEnd.Stair);
                for(int i=0;i<1800&&!transitioning;i++)Tick(.05f,false);
                Require(transitioning,"descente par le véritable escalier");
                return;
            }
            if(stage=="gallery-after-lentilles")
            {
                Require(foot==NativePrologueTravel.GalleryLensReturn&&galleryVeil.Unlocked&&NativeProfile.Inventory.Collected(NativePrologueInventory.LensRedSite),
                    "retour au pied de l’escalier, Arts et pierre conservés");
                Go(west);for(int i=0;i<1800&&path.Count>0;i++)Tick(.05f,false);
                Require(foot.DistanceTo(west)<20,"retour à l’annexe ouest");
                Layout(0,0);quickGalleryArts.VerifyKeyboardPalette("mina");Layout(0,0);
                Require(quickGalleryArts.Projected&&quickGalleryArts.Caster.Visible,"Palette et Télékinésie disponibles dans la galerie.");
                quickGalleryArts.CancelContext();Layout(0,0);
                galleryVeil.Advance(10);notebook.VerifyVeilCommand();Layout(0,0);
                Require(galleryVeil.Active&&veilGround.Visible&&veilTint.Visible&&blessingAura.Visible,"Voile local et aura visibles après déverrouillage");
                notebook.VerifyVeilCommand();Layout(0,0);
                Require(!galleryVeil.Active&&!veilGround.Visible,"désactivation du Voile sans perte de la bénédiction");
                NativePrologueTravel.UpdateProofBag(GetTree());
                var save=Checkpoint();
                NativePrologueTravel.VerifyCheckpoint(save);
                var temporary=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"iw-gallery-resume-{Guid.NewGuid():N}.json");
                Require(NativePrologueSave.Write(save,temporary),"sauvegarde réelle dans la salle ouest");
                GetTree().Root.SetMeta("prologue_gallery_save",temporary);
                GetTree().Root.SetMeta("prologue_gallery_position",foot);
                NativePrologueTravel.SetStage(GetTree(),"title-after-gallery");
                GD.Print("TEMPLE_GALLERY_ENTRY_OK : vestibule → galerie, annexes, carnet et effets persistants.");
                // The normal Menu and its real option, not a direct fixture teleport.
                menuButton.EmitSignal(Button.SignalName.Pressed);
                Require(dialog.Visible&&paused&&dialogChoices.Any(b=>b.Text=="Retour au menu"),"menu commun disponible dans la galerie");
                letterTime=999;RefreshDialog();dialogChoices.Single(b=>b.Text=="Retour au menu").EmitSignal(Button.SignalName.Pressed);
                return;
            }
            Require(stage=="gallery-after-title"&&foot==GetTree().Root.GetMeta("prologue_gallery_position").AsVector2()&&
                foot.DistanceTo(west)<20&&galleryVeil.Unlocked&&!galleryVeil.Active,
                "Reprendre au titre revient exactement dans l'annexe ouest et conserve les Arts");
            GD.Print("TEMPLE_GALLERY_RESUME_OK : reprise depuis le titre à la position exacte dans la salle ouest.");
            NativePrologueTravel.SetStage(GetTree(),"temple-after-gallery");
            // Automatic walking through the south end of the corridor:
            // no teleport action or separate preview map.
            Go(returnPoint);
            for(int i=0;i<1800&&!transitioning;i++)Tick(.05f,false);
            Require(transitioning&&ExplorationPassageSequence.InReach(foot,returnPoint,Grid),"retour par le vrai passage sud");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
