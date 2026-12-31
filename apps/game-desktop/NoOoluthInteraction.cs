using Godot;

public partial class NoOoluth
{
    // Same radius as all other rooms; elevation and the live seasonal
    // collision surface remain mandatory, including on bridges and ramps.
    bool ForestContact(Vector2 at,string level=NoOoluthTerrain.Ground)
        =>Height==level&&InteractionApproach.Within(Foot,at)&&ForestContactPath(at,level);
    bool ForestContactPath(Vector2 at,string level)
        =>Height==level&&terrain.Segment(pose,at,out var end,2)&&end.Height==level;
    bool ForestLookoutContact(Vector2 at,string level)
    {
        if(Height!=level||!InteractionApproach.Within(Foot,at))return false;
        if(terrain.Can(at,level))return ForestContactPath(at,level);
        // A camera point may be painted just beyond the walkable ledge. Use
        // only its existing recovered approach on the same elevation.
        var approach=terrain.RecoverPose(new(at,level),Foot);
        return approach.Height==level&&approach.Foot.DistanceTo(at)<=InteractionApproach.Radius&&ForestContactPath(approach.Foot,level);
    }

    enum UrbanContact { None, Lab, Hotel, Citizen }
    UrbanContact NearestUrbanContact()
    {
        var local=TownNear();
        if(local!=null&&chosenContact==local)return UrbanContact.Citizen;
        var contacts=new List<(UrbanContact Kind,Vector2 At)>();
        if(LabDoorNear)contacts.Add((UrbanContact.Lab,NoOoluthLabLocation.DoorFoot));
        if(HotelDoorNear)contacts.Add((UrbanContact.Hotel,NoOoluthHotelLayout.CityDoor));
        if(local!=null)contacts.Add((UrbanContact.Citizen,local.Pose.Foot));
        return contacts.OrderBy(c=>Foot.DistanceSquaredTo(c.At)).FirstOrDefault().Kind;
    }
    bool UseNearbyWorldContact()
    {
        // The HUD and E resolve the same nearest urban contact. Deliberate
        // Tab selection and selected contextual Arts retain their priority.
        switch(NearestUrbanContact())
        {
            case UrbanContact.Lab: EnterLab(0,NoOoluthLabLayout.Entry);return true;
            case UrbanContact.Hotel: EnterHotel(0,NoOoluthHotelLayout.Entry);return true;
            case UrbanContact.Citizen when TownNear() is {} citizen: StartTownTalk(citizen);return true;
        }
        var contacts=new List<(Vector2 At,Func<bool> Use,int Priority)>();
        void Add(Vector2 at,bool available,Func<bool> use,int priority=1){if(available)contacts.Add((at,use,priority));}
        void Site(Vector2 at,bool available,Func<Vector2?,bool> use,int priority=1)=>Add(at,available,()=>use(at),priority);
        Add(NoOoluthStoryBarriers.SleeperApproach,SleeperNear,()=>{ShowSleepingAnimal();return true;});
        if(BasinObservation is {} basin)Add(basin.At,true,ObserveBasin);
        foreach(var site in ShoreSites)Site(site.At,InReach(site),ObserveShore);
        Site(Molt,MarshActive&&NearMarsh(Molt),ObserveHunter);
        Site(Lookout,MarshActive&&!NativeProfile.NoOoluth.HunterGone&&NearMarsh(Lookout),ObserveHunter);
        var shelter=ShelterNear();
        if(CalfVisible&&shelter==null)
            foreach(var (mark,at,_) in CalfSites)Site(at,CalfNear(mark,at),ReadCalfTrail);
        if(SurveyOutside&&shelter==null)
            foreach(var (_,at,_) in SurveySites)Site(at,SurveyNear(at),ReadSurvey);
        if(InGrove)
            foreach(var (mark,at,_) in GroveSites)Site(at,GroveNear(mark,at),ReadGrove,at==BranchAt&&HasBranchArt?0:1);
        if(SeasonGuidanceUnlocked)
        {
            foreach(var (mark,at,level,_) in BellSites)Site(at,AtBell(mark,at,level),ReadBell,at==WinchAt&&LiftStriker?0:1);
            foreach(var (_,at,_) in WindSites)Site(at,AtWindSite(at),InspectStation);
        }
        if(SeaOutside)
            foreach(var (_,at,route,_) in SeaSites)Site(at,SurveyNear(at)&&TemporaryCrossingOpen(terrain,route),InspectSea);
        if(GalleryOutside)
            foreach(var (mark,at,_) in GallerySites)Site(at,SurveyNear(at)&&GalleryExposed(mark),InspectGallery);
        if(ConvoyOutside)
            foreach(var (mark,at,_) in ConvoySites)Site(at,SurveyNear(at)&&ConvoyRoute(terrain,mark),InspectConvoy);
        if(FieldOpen)
            foreach(var (site,at,_) in Waysides)Site(at,AtWayside(site,at),InspectWayside,at==PumpAt&&LiftFloat?0:1);
        if(shelter!=null)Add(NoOoluthShelters.At(shelter,terrain),true,()=>{OpenRest(shelter);return true;});
        if(BelvedereNear is {Belvedere:{} point} lookout)Add(lookout.Origin+point,true,()=>{ToggleContemplation();return true;});
        return contacts.OrderBy(c=>c.Priority).ThenBy(c=>Foot.DistanceSquaredTo(c.At)).Any(c=>c.Use());
    }
}
