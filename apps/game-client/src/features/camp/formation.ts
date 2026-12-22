import {companions,distance,path,type Point,type Companion,type Site} from './camp';

export type Follower = Point & {id:Companion['id']; row:number; flip:boolean; step:number};
export function createFormation(){
  const members: Follower[]=[];
  const queues: Point[][]=[];
  const has=(site:Site)=>companions.some(p=>p.site.id===site.id && members.some(m=>m.id===p.id));
  function recruit(site:Site,player:Point){
    if(has(site)) return;
    for(const c of companions.filter(p=>p.site.id===site.id)){
      const target=members.at(-1) ?? player;
      queues.push(path(c,target));
      members.push({id:c.id,x:c.x,y:c.y,row:0,flip:false,step:0});
    }
  }
  // Each follower retraces its predecessor's bends, even beside the fire.
  function advance(player:Point,dt:number){
    let changed=false;
    members.forEach((member,index)=>{
      const queue=queues[index]!;
      const target=members[index-1] ?? player;
      if(distance(queue.at(-1) ?? member,target)>=6) queue.push({x:target.x,y:target.y});
      const length=queue.reduce((sum,p,i)=>sum+distance(queue[i-1] ?? member,p),0);
      let budget=Math.min(dt*218,length-72);
      const start={x:member.x,y:member.y};
      while(queue.length && budget>0.001){
        const point=queue[0]!,gap=distance(member,point);
        const step=Math.min(budget,gap);
        if(gap){
          member.x+=(point.x-member.x)*step/gap;
          member.y+=(point.y-member.y)*step/gap;
        }
        budget-=step;
        if(step===gap) queue.shift();
      }
      const dx=member.x-start.x,dy=member.y-start.y;
      if(dx||dy){
        member.row=[0,1,2,4,3][Math.round(Math.atan2(Math.abs(dx),dy)*4/Math.PI)]!;
        member.flip=dx<0;
        member.step+=Math.hypot(dx,dy);
        changed=true;
      }else if(member.step){member.step=0;changed=true;}
    });
    return changed;
  }
  return {members,has,recruit,advance,get ready(){return members.length===companions.length;}};
}
