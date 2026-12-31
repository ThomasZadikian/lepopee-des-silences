using Godot;

public partial class Camp
{
    // These are ground-contact ellipses, not the visible height of the sprite.
    // Keep them smaller than the shared two-metre circular interaction zone.
    const float PersonRadiusX=20f,PersonRadiusY=13f;
    float silasClock;
    bool silasYielding;
    static float PersonDistanceSquared(Vector2 point,Vector2 center)
        =>((point-center)/new Vector2(PersonRadiusX,PersonRadiusY)).LengthSquared();
    bool PersonPresent(Actor a)=>a.Art.Sprite.Visible&&Available(sites[a.Site]);
    bool CanWalkAmongPeople(Vector2 from,Vector2 point)
    {
        if(!grid.Can(point))return false;
        foreach(var a in actors)
        {
            if(!PersonPresent(a))continue;
            var center=InteractionFoot(a);
            float end=PersonDistanceSquared(point,center);
            if(end>=1)continue;
            // Older saves or a scripted scene may already put two people
            // on the same spot. Permit retreat, never approach further.
            float start=PersonDistanceSquared(from,center);
            if(start<1&&end>start+1e-6f)continue;
            return false;
        }
        return true;
    }
    bool ClearAmongPeople(Vector2 from,Vector2 to)
        =>ExplorationMovement.Clear(from,to,p=>CanWalkAmongPeople(from,p));
    Vector2[] PersonAwarePath(Vector2 from,Vector2 to)
    {
        if(!CanWalkAmongPeople(from,to))return [];
        var path=grid.Path(from,to,ClearAmongPeople);
        // CampGrid snaps the endpoints to the static grid; validate those
        // links too so a nearby moving resident cannot be crossed.
        var previous=from;
        foreach(var step in path)
        {
            if(!ClearAmongPeople(previous,step))return [];
            previous=step;
        }
        return path;
    }
    static float SilasProgress(float time)
    {
        float phase=(time%16f+16f)%16f;
        var t=Mathf.Clamp((phase%8-1)/4,0,1);
        return phase>=8?1-t:t;
    }
    // Keep the four-second traversal clear of the stair's newly authored rope
    // and stone footprints. The old diagonal entered both obstructions.
    static readonly Vector2 SilasPatrolOffset=new(130,-35);
    Vector2 SilasFoot(float time,Actor silas)=>silas.Fixed+SilasPatrolOffset*SilasProgress(time);
    bool SilasWalkingAt(float time)
    {
        float phase=(time%16f+16f)%16f;
        return phase%8>1&&phase%8<5;
    }
    void UpdateCampPeople(float dt)
    {
        // Silas yields instead of moving his collision body onto the hero.
        // The entire patrol clock pauses, keeping stride and silhouette sane.
        var silas=actors.Single(a=>a.Id=="silas");
        var next=SilasFoot(silasClock+dt,silas);
        var current=SilasFoot(silasClock,silas);
        silasYielding=PersonDistanceSquared(pos,next)<1&&PersonDistanceSquared(pos,next)<=PersonDistanceSquared(pos,current);
        if(!silasYielding)silasClock+=dt;
    }
    void VerifyPersonSeparation()
    {
        var saved=pos;
        foreach(var id in new[]{"anselme","silas","nora","basile"})
        {
            var actor=actors.Single(a=>a.Id==id);
            if(!PersonPresent(actor))throw new Exception("PNJ non présent : "+id);
            var center=InteractionFoot(actor);
            foreach(var at in InteractionApproach.Ring(center,InteractionApproach.Radius-1,16)
                .Where(at=>grid.Can(at)&&grid.Can(center)&&ExplorationMovement.Clear(at,center,grid.Can)))
                if(!CanInteractAt(sites[actor.Site],at))throw new Exception("Contact E dans une direction valide refusé : "+id);
            var approach=new[]{Vector2.Left,Vector2.Right,Vector2.Up,Vector2.Down}.Select(d=>center+d*48).First(p=>grid.Can(p)&&CanWalkAmongPeople(p,p));
            if(CanWalkAmongPeople(approach,center))throw new Exception("Le corps du PNJ est traversable : "+id);
            var before=PersonDistanceSquared(approach,center);
            var end=ExplorationMovement.Move(approach,center-approach,48,p=>CanWalkAmongPeople(approach,p));
            if(PersonDistanceSquared(end,center)<1||PersonDistanceSquared(end,center)>=before)throw new Exception("Arrêt de proximité invalide : "+id);
            if(InteractionDistance(sites[actor.Site],end)>=NpcInteractionRadius)throw new Exception("Interaction bloquée par le corps : "+id);
            if(PersonAwarePath(approach,center).Length!=0)throw new Exception("Le clic peut traverser le PNJ : "+id);
            var escape=center+(approach-center).Normalized()*2;
            if(grid.Can(escape)&&!CanWalkAmongPeople(center,escape))throw new Exception("Reprise ancienne bloquée dans un PNJ : "+id);
        }
        var s=actors.Single(a=>a.Id=="silas");
        // Check the whole walking loop, including the character's own contact
        // ellipse: no motion through the steps or the rope, in either direction.
        for(int i=0;i<=320;i++)
        {
            var p=SilasFoot(i*.05f,s);
            if(!grid.Can(p)||InteractionApproach.Ring(p,PersonRadiusY,8).Any(a=>!grid.Can(a)))
                throw new Exception("Patrouille de Silas sur un appui interdit : "+p);
        }
        float old=silasClock;
        silasClock=2f;pos=SilasFoot(silasClock+.05f,s)+new Vector2(1,0);
        UpdateCampPeople(.05f);
        if(silasClock!=2f)throw new Exception("Silas ne cède pas le passage au Porteur.");
        silasClock=old;silasYielding=false;pos=saved;Layout();
        GD.Print("CAMP_PERSON_SEPARATION_OK : appuis, clavier, clic, rayon et ancienne reprise.");
    }
}
