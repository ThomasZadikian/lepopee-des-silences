extends Node2D
# Éléments indépendants du fond aquarellé, dans les plans 3, 5, 12 et 14.
const C=preload("res://assets/noooluth-bassin/paths.gd")
const LOTUS=preload("res://assets/noooluth-bassin/lotus.webp")
const FERNS=preload("res://assets/noooluth-bassin/frondes.webp")
const GREEN=Color("78f8d7")
const AMBER=Color("ffb446")
const BLUE=Color("67dafe")
const LEAF=[Rect2(18,158,593,369),Rect2(637,168,600,347)]
const ROCK=Rect2(14,778,604,353)
const BLOOM=Rect2(647,734,584,395)
const BLADE=[Rect2(22,201,597,230),Rect2(637,198,614,239)]
const BUD=Rect2(166,634,316,528)
const TUFT=Rect2(621,719,613,410)
const FANS=[[Vector2(439,456),-.39],[Vector2(815,674),-2.25],[Vector2(1045,289),.6],[Vector2(1196,380),-1.6]]
# Render-only bridge: C# owns movement, collision, saves and weather.
var role:int
var gate_index:int=-1
var pos=Vector2.ZERO
var phase_alpha=0.0
var reduced=false
var progress=[0.0,0.0]
var reverse=[0,0]
var notes=0
var temporary_floor=false
func update_state(foot:Vector2,time:float,phase:float,reduced_motion:bool,opening,backwards,observations:int,temporary:bool):
	pos=foot
	t=time
	phase_alpha=phase
	modulate.a=phase
	reduced=reduced_motion
	progress=opening
	reverse=backwards
	notes=observations
	temporary_floor=temporary
	if phase>0:
		if role==3:
			for i in swimming.size():pose_newt(swimming[i],i)
		elif role==12:
			for i in 7:pose_moth(i)
	queue_redraw()
var haze:GradientTexture2D
var t=0.0
var ripples=[]
var last=Vector2.INF
const SWIMMERS=[[Vector2(674,362),Vector2(145,37),62,0.0,.38],[Vector2(680,363),Vector2(151,38),39,.31,.38],[Vector2(684,350),Vector2(135,30),30,.55,.38],[Vector2(886,512),Vector2(114,58),57,1.3,-.48],[Vector2(884,509),Vector2(91,62),34,1.0,-.48],[Vector2(879,470),Vector2(57,26),26,2.1,.78],[Vector2(877,470),Vector2(63,24),23,2.6,.78]]
var swimming=[]
var water_masks:Array[PackedVector2Array]=[]
func add_water_mask(poly:PackedVector2Array):
	water_masks.append(poly)
func wet(point:Vector2)->bool:
	for poly in water_masks:
		if Geometry2D.is_point_in_polygon(point,poly):return true
	return false
func supported_swim(point:Vector2,offset:Vector2)->Vector2:
	# Clamp avoidance along its true segment so a frightened creature cannot
	# jump across a bank. Nominal curves are verified against all four masks.
	var safe=point
	for i in range(1,9):
		var candidate=point+offset*(i/8.0)
		if not wet(candidate):break
		safe=candidate
	return safe
func verify_water_tracks()->bool:
	for spec in SWIMMERS:
		for i in 720:
			var a=i*TAU/720.0
			var p=spec[0]+Vector2(cos(a),sin(a))*spec[1]
			if not wet(p):return false
			for j in 8:
				if not wet(supported_swim(p,Vector2.from_angle(j*TAU/8.0)*27)):return false
	return true
func _ready():
	texture_filter=CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	haze=GradientTexture2D.new()
	haze.fill=GradientTexture2D.FILL_RADIAL
	haze.fill_from=Vector2(.5,.5)
	haze.fill_to=Vector2(.5,0)
	haze.width=128
	haze.height=128
	var grad=Gradient.new()
	grad.offsets=PackedFloat32Array([0,.27,.68,1])
	grad.colors=PackedColorArray([Color.WHITE,Color(1,1,1,.48),Color(1,1,1,.095),Color(1,1,1,0)])
	haze.gradient=grad
	if role==3:
		# Nage organique sur deux courbes fermées. Les plus jeunes restent dans la pouponnière.
		for spec in SWIMMERS:
			swimming.append(spec)
func sprite(sheet:Texture2D,r:Rect2,p:Vector2,size:Vector2,angle:=0.0,tint:=Color.WHITE,pivot:=Vector2(.5,.5)):
	draw_set_transform(p,angle)
	draw_texture_rect_region(sheet,Rect2(-size*pivot,size),r,tint)
	draw_set_transform(Vector2.ZERO)
func halo(p:Vector2,r:Vector2,col:Color,a:float):
	draw_texture_rect(haze,Rect2(p-r*.5,r),false,Color(col,a))
func arc(p:Vector2,r:float,a:float,colour:Color):
	draw_set_transform(p,0,Vector2(1,.38))
	draw_arc(Vector2.ZERO,r,0,TAU,32,Color(colour,a),1.25,true)
	draw_set_transform(Vector2.ZERO)
func _draw():
	if phase_alpha<=0:
		if not ripples.is_empty():ripples.clear()
		last=Vector2.INF
		return
	match role:
		3:
			for j in swimming.size():swim(swimming[j],j)
			paths()
		5:
			if gate_index>=0:gate(gate_index)
		12:
			for j in 7:moth(j)
		14:
			for i in 2:
				if progress[i]>.95 and not (notes&(1<<i)):
					halo(C.SITES[i],Vector2(91,61),GREEN,.28+.15*sin(t*3))
			if not reduced:footprints()
func footprints():
	if temporary_floor and last.distance_to(pos)>14.0:
		last=pos
		ripples.append([last,t])
	for i in range(ripples.size()-1,-1,-1):
		var d=t-ripples[i][1]
		if d>1 or d<0:
			ripples.remove_at(i)
			continue
		var p=ripples[i][0]
		arc(p,7+d*24,.6*(1-d),GREEN)
		halo(p,Vector2(85,44),GREEN,.25*(1-d))
func paths():
	for n in [0,2,1,3]:
		var line=C.LINES[n]
		for i in line.size():
			if (n==2 and i==0) or (n==3 and i==line.size()-1):continue
			var p:Vector2=line[i]
			var f=float(i)/(line.size()-1)
			var channel=n if n<2 else 0
			if n==2:f=.53+f*.23
			if reverse[channel]:f=1-f
			var u=1.0 if n==3 else smoothstep(0,.27,progress[channel]-f*.68)
			var value=sin(73.7*i+27.1*n)
			var bob=sin(t*1.75+i*.7)*1.25 if not reduced else 0.
			var weight=1-smoothstep(0,51,pos.distance_to(p))
			p.y+=bob+weight*2.35
			var rock=n==1 or (n==0 and i==7) or (n==2 and i==4)
			var end=n in [0,1] and i in [0,line.size()-1]
			if end and n!=1:continue
			if n==1 and i==0:continue
			var width=(84.+value*9) if n!=3 else 65.+value*6
			if n==2 and i==4:width=112
			if n==1 and i==4:width=104
			var axis=Vector2(width,width*(.61 if rock else .59))
			var bright=Color(.19,.34,.45,.6).lerp(Color(.8,.96,1,1),u)
			if not rock:bright=bright.lerp(Color.WHITE,minf(.5,weight))
			if n!=3:
				halo(p,axis*1.95,GREEN if not rock else BLUE,.11+.2*u)
				if u<1 and u>.01:arc(p,21+26*u,.5*(1-u),GREEN)
			var z=lerpf(.6,1,u)
			var loc=p+Vector2(0,5*(1-u))
			var region=ROCK if rock else LEAF[i%2]
			var lean=.115*value if rock else .23*value+sin(t*.72+i)*.04
			sprite(LOTUS,region,loc+Vector2(1,7),axis*z,lean,Color(.01,.08,.14,.8))
			sprite(LOTUS,region,loc,axis*z,lean,bright)
			if u>.5 and ((n==0 and i in [3,9,13]) or (n==2 and i==4) or (n==1 and i in [2,4,7])):
				var bud=loc+Vector2(axis.x*.29,-axis.y*.31)
				var s=Vector2(25.,17.)*(1.55 if i==4 else .93)
				halo(bud,s*3.1,AMBER,.42+.14*sin(t*2+i))
				sprite(LOTUS,BLOOM,bud,s,0,Color(1,1,1,smoothstep(.5,.9,u)))
			if n in [0,2] and i%2==1:
				var d=loc+Vector2(value*30,32)
				sprite(LOTUS,LEAF[0],d,Vector2(19,12),.3,bright)
				sprite(LOTUS,LEAF[1],d+Vector2(17,4),Vector2(12,7),.2,bright)
func gate(j:int):
	var at:Vector2=FANS[j][0]
	var angle=FANS[j][1]
	var n=0 if j<2 else 1
	var far=(j%2==1)!=(reverse[n]!=0)
	var u=smoothstep(.21 if far else 0.,.985 if far else .77,progress[n])
	for s in [-1,1]:
		var anchor=at+Vector2(0,s*49).rotated(angle)
		halo(anchor,Vector2(100,65),GREEN,.26)
		sprite(FERNS,TUFT,anchor-Vector2(0,7),Vector2(69,45))
		# Rachis articulé. Le bout s’enroule avant que les pennes ne se rabattent.
		var pts=PackedVector2Array([anchor])
		var dirs=[]
		for h in 17:
			var q=h/16.0
			var rot=angle+s*(-1.32+.59*q+smoothstep(.0,.86,u)*1.46+4.85*pow(q,1.75)*smoothstep(0,.99,u+q*.17))
			rot+=.031*sin(t*1.6-h*.12+j)
			dirs.append(rot)
			pts.append(pts[-1]+Vector2.from_angle(rot)*(5.45-2.95*u))
		draw_polyline(pts,Color("031921"),5,true)
		draw_polyline(pts,Color("51b3a1"),2,true)
		for h in range(1,17,2):
			var q=h/16.
			var fold=smoothstep(.04,.94,u+q*.11)
			var size=(35+12*sin(q*PI)-25*q)*lerpf(1,.46,fold)
			for side in [-1,1]:
				var tilt=dirs[h]+side*(.98-.61*fold)+.27
				var tint=Color(.74,.97,1).lerp(Color(.34,.72,.69),fold)
				sprite(FERNS,BLADE[(h+j)%2],pts[h],Vector2(size,size*.38),tilt,tint,Vector2(.036,.83))
		halo(pts[-1],Vector2(44,40),GREEN,.46)
		draw_circle(pts[-1],2.65,Color("adffdf"))
		if u>.32:sprite(FERNS,BUD,anchor+Vector2(0,-13),Vector2(26,41),.14*s,Color(1,1,1,smoothstep(.32,.97,u)))
func pose_newt(spec,i:int):
	var origin:Vector2=spec[0]
	var extent:Vector2=spec[1]
	var size:float=spec[2]*1.25
	var phase=t*spec[4]+spec[3]
	var a=Vector2(cos(phase),sin(phase))*extent
	var p=origin+a
	var dist=pos.distance_to(p)
	var startle=1-smoothstep(25,112,dist)
	var flee=(p-pos).normalized()*startle*27
	p=supported_swim(p,flee)
	var heading=(Vector2(-sin(phase),cos(phase))*extent*signf(spec[4])+flee).angle()
	var beat=sin(t*6.8+spec[3]*7)
	var rig=get_child(i)
	var depth=.73+.10*sin(phase*3)
	var tint=Color(1.13,1.15,1.11,depth+.2)
	rig.position=p
	rig.rotation=heading+(.0 if reduced else .044*beat)
	rig.modulate=tint
	rig.call("Animate",size,t*6.8+spec[3]*7,reduced)
	if i>=5:rig.call("LightSpots",t,reduced)
func swim(spec,i:int):
	var rig=get_child(i)
	var p:Vector2=rig.position
	var size:float=spec[2]*1.25
	var startle=1-smoothstep(25,112,pos.distance_to(p))
	var forward=Vector2.from_angle(rig.rotation)
	halo(p,Vector2(1.7,.98)*size,BLUE,.22)
	if not reduced:
		for j in 3:
			var age=fposmod(t*1.4+j*.333+spec[3],1.)
			var trail=p-forward*(.4+age*.9)*size
			arc(trail,size*(.09+.3*age),(.35+.15*startle)*(1-age),BLUE)
	halo(p+forward*(size*.31),Vector2(size*.62,size*.5),AMBER,.27)
func pose_moth(i:int):
	var ratio=progress[1]
	var centre:Vector2
	if i<4:
		var dep=C.ENDS[1][1 if i>=2 else 0]
		centre=dep.lerp(Vector2(1138,316),smoothstep(.0,.98,ratio))
	else:centre=Vector2(1298,390) if i<6 else Vector2(835,651)
	var p=centre+Vector2(44*cos(t*(.88+.06*i)+i*4.3),22*sin(t*1.7+i*2.75)-28+sin(5.2*t+i)*3)
	var near=1-smoothstep(30,115,pos.distance_to(p))
	p+=(p-pos).normalized()*near*32
	var rig=get_child(i)
	var r=moth_scale(i)
	rig.position=p
	var vx=-44*(.88+.06*i)*sin(t*(.88+.06*i)+i*4.3)
	rig.rotation=.014*vx+.12*sin(t*1.4+i)
	rig.call("Animate",36.*r,t*(13+i*.55)+i*1.9,reduced)
func moth_scale(i:int)->float:
	return (1.0 if i%2==0 else .7)*(1.36 if i==1 else 1.0)
func moth(i:int):
	var p:Vector2=get_child(i).position
	var wings=0.0 if reduced else sin(t*(13+i*.55)+i*1.9)
	var r=moth_scale(i)
	halo(p,Vector2(68,64)*r,AMBER,.27+.1*wings)
	if not reduced:
		for j in 4:
			var q=fposmod(.7*t+i*.7+j*.25,1)
			draw_circle(p+Vector2(9*cos(j*2.7),19+15*q),1.4*(1-q),Color(1,.81,.39,1.-q))
