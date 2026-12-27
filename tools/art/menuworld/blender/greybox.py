# greybox.py -- <out dir> <view[,view]> [w h] : clay + depth of the loggia world, in Unity coordinates (x right, y up, z ahead)
import bpy, sys, json, math, os, random
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; views=a[1].split(','); H=int(a[2]) if len(a)>2 else 1080
here=os.path.dirname(os.path.abspath(__file__)); N=json.load(open(here+'/nodes.json')); N.update(json.load(open(here+'/bridges.json')) if os.path.exists(here+'/bridges.json') else {})
bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; random.seed(7)
PEYE=(6.7,4.0,-7.4); K=1.                                          # the eye the aqueduct was painted from, and how far off a piece stands (1: where it was first blocked out). From
def U(x,y,z): x,y,z=[e+(v-e)*K for v,e in zip((x,y,z),PEYE)]; return (x,z,y)      # that eye a piece looks the same at any K; from every other place it is a building of its own
def mat(n,c,e=0):
    m=bpy.data.materials.new(n); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=.9
    if e: b.inputs['Emission Color'].default_value=(*c,1); b.inputs['Emission Strength'].default_value=e
    return m
M=dict(stone=mat('stone',(.72,.58,.40)),plaster=mat('plaster',(.86,.76,.60)),wood=mat('wood',(.30,.16,.08)),cob=mat('cob',(.46,.40,.36)),tile=mat('tile',(.62,.24,.12)),dark=mat('dark',(.10,.08,.09)),
 paper=mat('paper',(.93,.88,.74)),brass=mat('brass',(.75,.50,.15)),ink=mat('ink',(.05,.08,.22)),screen=mat('screen',(1,.86,.58),1.6),titan=mat('titan',(.42,.52,.66)),hill=mat('hill',(.45,.58,.70)),leaf=mat('leaf',(.25,.36,.12)),water=mat('water',(.25,.42,.50)),cloth=mat('cloth',(.68,.22,.13)))
near=bpy.data.collections.new('near'); far=bpy.data.collections.new('far'); S.collection.children.link(near); S.collection.children.link(far)
def add(me,name,m,col):
    o=bpy.data.objects.new(name,me); me.materials.append(M[m]); col.objects.link(o); return o
def box(x0,x1,y0,y1,z0,z1,m,col=near,name='b'):
    v=[U(x,y,z) for x in(x0,x1) for y in(y0,y1) for z in(z0,z1)]
    f=[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); me.update(); me.validate()
    o=add(me,name,m,col); return o
def cyl(x,y0,y1,z,r,m,col=near,r2=None,seg=20,dx=0.):
    r2=r if r2 is None else r2; v=[];f=[]
    for i in range(seg):
        t=2*math.pi*i/seg; v+= [U(x+r*math.cos(t),y0,z+r*math.sin(t)),U(x+dx+r2*math.cos(t),y1,z+r2*math.sin(t))]
    for i in range(seg): j=(i+1)%seg; f.append((2*i,2*j,2*j+1,2*i+1))
    f.append(tuple(2*i+1 for i in range(seg))); f.append(tuple(2*i for i in reversed(range(seg))))
    me=bpy.data.meshes.new('c'); me.from_pydata(v,[],f); me.update(); return add(me,'c',m,col)
def ball(x,y,z,rx,ry,rz,m,col=near,sub=3):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub,radius=1,location=U(x,y,z)); o=bpy.context.object; o.scale=(rx,rz,ry); o.data.materials.append(M[m])
    for c in list(o.users_collection): c.objects.unlink(o)
    col.objects.link(o); bpy.ops.object.shade_smooth(); return o
def archwall(axis,a0,a1,spring,top,p0,p1,m,col=near,rise=None,seg=18):
    """wall piece filling between an arch (a0..a1 at spring, half-ellipse of rise) and `top`, thick p0..p1 across the other axis"""
    c=(a0+a1)/2; r=(a1-a0)/2; rise=r if rise is None else rise; P=[(c-r*math.cos(math.pi*i/seg),spring+rise*math.sin(math.pi*i/seg)) for i in range(seg+1)]
    v=[];f=[]
    for (u,y) in P:
        for (yy,p) in((y,p0),(top,p0),(y,p1),(top,p1)): v.append(U(u,yy,p) if axis=='x' else U(p,yy,u))
    for i in range(seg):
        k=4*i;n=k+4; f+=[(k,n,n+1,k+1),(k+2,k+3,n+3,n+2),(k,k+2,n+2,n),(k+1,n+1,n+3,k+3)]
    me=bpy.data.meshes.new('a'); me.from_pydata(v,[],f); me.update(); return add(me,'a',m,col)
def lights(a0,a1,spring,rise,top,zf,zb,m,seg=16):                    # an arch in a wall whose faces lean: zf, zb give the front and the back at every step along it
    c=(a0+a1)/2; r=(a1-a0)/2; v=[]; f=[]
    for i in range(seg+1):
        u=c-r*math.cos(math.pi*i/seg); y=spring+rise*math.sin(math.pi*i/seg)
        for (yy,p) in((y,zb(u)),(top,zb(u)),(y,zf(u)),(top,zf(u))): v.append(U(u,yy,p))
    for i in range(seg):
        k=4*i;n=k+4; f+=[(k,n,n+1,k+1),(k+2,k+3,n+3,n+2),(k,k+2,n+2,n)]
    me=bpy.data.meshes.new('a'); me.from_pydata(v,[],f); me.update(); return add(me,'a',m,near)
def prism(axis,a0,a1,prof,m,col=near,name='p'):                      # a profile [(z or x, y) ...] drawn out from a0 to a1 along x or z
    n=len(prof); v=[U(a,y,q) if axis=='x' else U(q,y,a) for a in(a0,a1) for q,y in prof]; f=[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)]
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); me.update(); me.validate(); return add(me,name,m,col)
def slab(q,y0,y1,m,col=near,name='slab'):                            # a flat piece with the outline q [(x, z) ...]
    n=len(q); v=[U(x,y,z) for y in(y0,y1) for x,z in q]; f=[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)]
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); me.update(); me.validate(); return add(me,name,m,col)
def lathe(c,a,L,ts,rs,m,seg=20,name='lathe',col=near):                # rings round a leaning axis: c the foot, a the way up, L how long, rs the radius at every share ts of it
    a=Vector(a).normalized(); u=a.cross(Vector((0,0,1))).normalized(); w=a.cross(u); v=[]; f=[]
    for t,r in zip(ts,rs):
        for i in range(seg): k=2*math.pi*i/seg; p=Vector(c)+a*(L*t)+u*(r*math.cos(k))+w*(r*math.sin(k)); v.append(U(*p))
    for j in range(len(ts)-1):
        for i in range(seg): n=(i+1)%seg; f.append((j*seg+i,j*seg+n,(j+1)*seg+n,(j+1)*seg+i))
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); me.update(); return add(me,name,m,col)
# ---- the loggia the viewer stands in
bay,cw=2.70,.45; cx=[7.42+(bay+cw)*i for i in(-2,-1,0,1)]         # bay centres
FL,SILL,SP,WT=2.15,3.05,4.55,7.4; zi,zo=-8.35,-7.85
x0,x1=cx[0]-bay/2-cw,cx[-1]+bay/2+cw
box(x0,x1,FL-.3,FL,-16,zo,'stone')
for c in cx:
    box(c-bay/2,c+bay/2,FL,SILL-.10,zi,zo,'stone'); box(c-bay/2,c+bay/2,SILL-.10,SILL,-8.62,zo+.06,'plaster')
    if c<10: archwall('x',c-bay/2,c+bay/2,SP,WT,zi,zo,'plaster')
# the last bay is a window of three lights: two columns carry it (as the Story painting has it, solved from the painting itself)
def lean(u): return min(1,max(0,min((u-9.22)/.5,(11.92-u)/.5)))
def wf(u): return zo-.20*lean(u)
def wb(u): t=max(0,min(1,(u-11.80)/.12)); return -8.335+.235*t
for a0 in(9.22,10.22,11.22): lights(a0,a0+.7,5.40,.35,WT,wf,wb,'plaster')
for cx_ in(10.07,11.07):
    box(cx_-.15,cx_+.15,4.775,WT,-8.335,-8.05,'plaster'); cx_<11 and box(cx_-.18,cx_+.14,4.63,4.775,-8.39,-7.937,'stone')
    for y0_,y1_,r0_,r1_ in((3.05,3.11,.147,.147),(3.11,3.14,.128,.118),(3.14,4.39,.111,.111),(4.39,4.43,.135,.135),(4.43,4.63,.116,.172))[:6 if cx_<11 else 5]: cyl(cx_,y0_,y1_,-8.223,r0_,'stone',r2=r1_,seg=24).name='shaft'      # MENU360 G3: the second column's slab and leaves come from traced.json, as the Story painting has them
x=11.92; box(x,x+cw,FL,WT,-8.10,zo,'stone'); box(x-.06,x+cw,4.23,4.55,-8.15,zo+.06,'stone')
for i in range(len(cx)):
    x=cx[0]-bay/2-cw+(bay+cw)*i; box(x,x+cw,FL,SP-.18,zi,zo,'stone'); box(x-.06,x+cw+.06,SP-.18,SP,zi-.06,zo+.06,'plaster'); box(x,x+cw,SP,WT,zi,zo,'plaster')
box(x0,x1,WT,WT+.35,-16,zo+.35,'tile')                              # eaves
for i in range(11): z=-15.6+i*.72; box(x0,x1,6.45,6.70,z,z+.2,'wood')  # ceiling beams
box(x0,x1,6.70,6.8,-16,zi,'wood')
box(x0-.4,x0,FL,WT,-16,zi,'plaster'); box(x1,x1+.4,FL,WT,-16,zo,'plaster'); box(x0,x1,FL,WT,-16.4,-16,'plaster')
# film wall: an arched niche on the left end wall, plaster lit by the lantern
zc=-12.35; box(x0-.02,x0+.02,FL+.55,FL+3.0,zc-1.95,zc+1.95,'screen',name='screen')
box(x0,x0+.35,FL,WT,zc-2.6,zc-2.2,'stone'); box(x0,x0+.35,FL,WT,zc+2.2,zc+2.6,'stone'); archwall('z',zc-2.2,zc+2.2,FL+2.5,WT,x0,x0+.35,'stone',rise=1.4)
# the table, the magic lantern, the stool and the hanging lamp, measured off the finished painting
for o in json.load(open(here+'/traced.json')):                         # MENU360 G2: in the outlines the painter gave them, each corner on its own plane (traced on up/films.png); pieces are flat and convex, in metres
    v=[];f=[]
    for p in o['polys']: f.append(tuple(range(len(v),len(v)+len(p)))); v+=[U(*c) for c in p]
    me=bpy.data.meshes.new('traced'); me.from_pydata(v,[],f); me.update(); add(me,'traced',o['mat'],near)
box(9.6,11.8,FL,FL+2.8,-15.9,-15.2,'wood')                           # shelves
# the printer's things on the sill: ledger, ink, astrolabe
def tilt(o,r): o.rotation_euler=(0,0,r); return o
sx,sz=7.28,-8.24
for p0,p1 in((6.88,7.262),(7.292,7.678)): box(p0,p1,SILL,SILL+.045,sz-.27,-7.973,'paper')      # MENU360 G1: as painted
box(sx-.43,sx+.43,SILL-.0,SILL+.015,sz-.30,sz+.30,'wood'); box(6.863,7.698,SILL,SILL+.045,-7.973,-7.9615,'wood')      # the cover, and its far rim, which the painter shows behind the sheets: without it the book has no end from lower down
def loft(rings,m,col=near,name='l'):                                 # outlines [y, [(x, z) ...]] of equal count, one over the other, closed on top
    n=len(rings[0][1]); v=[U(x,y,z) for y,r in rings for x,z in r]; f=[(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(rings)-1) for i in range(n)]+[tuple((len(rings)-1)*n+i for i in range(n))]
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); me.update(); return add(me,name,m,col)
for o in json.load(open(here+'/things.json')).values(): loft(o['rings'],o['mat'])      # the compass and the ink pot in the outlines the painter gave them (traced on the Options painting)
# ---- the sunken lane and the near-side houses
mid=bpy.data.collections.new('mid'); S.collection.children.link(mid)
box(-82,110,-1.1,-.8,-7.85,-1.7,'cob'); box(-82,110,-1.1,-.8,-1.7,.6,'cob',mid); box(-82,110,-.83,-.78,-4.4,-3.6,'water')
box(18.57,110,-1.1,-.8,-14,-7.85,'cob')                               # the paving goes on to the feet of the houses that stand further back
box(x0,x1,-1,FL-.3,-9,zo,'stone')
def houses(xs,step):
    x=xs
    for i in range(9):
        w=random.uniform(4.5,8.5); h=random.uniform(7.5,12.5); f=random.uniform(-.25,.55)
        lo,hi=(x,x+w) if step>0 else (x-w,x)
        first=step>0 and i==0
        if step>0 and i: f=min(f,-.35-.06*(lo-18.57))                      # no eye on any way sees round the first house: nothing of theirs may stand out past it (the painting has none of it)
        box(lo,hi,-1,h,-16,zo+f-.1,'plaster')
        if first: slab([(lo-.2,-7.19),(18.72,-7.19),(18.46,-7.68),(18.46,-16),(lo-.2,-16)],h,h+.3,'tile'); box(18.30,18.46,7.93,h,-7.69,-7.37,'wood',name='bracket')      # the eave ends where the painted boards end, and on the bracket that carries it
        else: box(lo-.2,hi+.2,h,h+.3,-16,zo+f+(.15 if step>0 else .45),'tile')
        box(lo,hi,-1,-.3,zo+f-.1,zo+f-.04,'stone')                          # a plinth at the foot
        for k in range(1 if first else 0,int(w//2)):
            wx=lo+1+k*2; box(wx,wx+.8,h-3.0,h-1.6,zo+f-.12,zo+f-.02,'dark')
            if first or step<0: box(wx-.1,wx+.9,h-3.15,h-3.0,zo+f-.1,zo+f+.25,'stone')
        x=hi if step>0 else lo
houses(x1+.4,1); houses(x0-.4,-1)
# what hangs on the front of the first house: balcony, shutters, lantern, awning (solved from the Story painting on the plane of that front)
zf=-7.679
box(13.40,15.20,5.05,5.14,zf-.02,-7.33,'stone',name='balcony'); box(13.66,14.94,5.14,6.55,zf-.02,zf+.02,'dark',name='balcony')
for x_ in(13.46,14.24,14.98): prism('x',x_,x_+.14,[(zf-.02,5.05),(-7.36,5.05),(-7.37,4.98),(-7.46,4.93),(-7.55,4.86),(-7.60,4.74),(zf-.02,4.70)],'stone',name='bracket')
for x_ in(13.42,15.00): box(x_,x_+.18,5.16,6.45,-7.60,-7.52,'wood',name='shutter')
box(13.40,15.20,5.60,5.63,-7.365,-7.335,'dark',name='rail'); box(13.40,13.43,5.60,5.63,zf,-7.365,'dark',name='rail'); box(15.17,15.20,5.60,5.63,zf,-7.365,'dark',name='rail')
for k in range(15): x_=13.405+k*.1265; box(x_,x_+.016,5.14,5.60,-7.358,-7.342,'dark',name='rail')
for k in range(3):
    z_=-7.60+k*.078
    for x_ in(13.407,15.177): box(x_,x_+.016,5.14,5.60,z_,z_+.016,'dark',name='rail')
box(13.41,13.46,3.92,4.16,zf-.01,zf+.02,'dark',name='lantern'); box(13.425,13.445,4.095,4.12,zf,-7.36,'dark',name='lantern'); prism('x',13.427,13.443,[(zf+.02,3.95),(zf+.05,3.95),(-7.47,4.095),(-7.51,4.095)],'dark',name='lantern')
box(13.43,13.44,4.05,4.095,-7.405,-7.395,'dark',name='lantern'); cyl(13.435,3.69,3.94,-7.40,.062,'brass',r2=.088,seg=6); cyl(13.435,3.94,4.05,-7.40,.108,'dark',r2=.02,seg=6); cyl(13.435,3.64,3.69,-7.40,.02,'dark',r2=.066,seg=6)
prism('x',13.43,15.20,[(zf,3.62),(-7.36,3.44),(-7.06,3.23),(-7.045,3.09),(-7.06,3.09),(-7.08,3.205),(-7.36,3.41),(zf,3.585)],'cloth',name='awning'); box(13.40,15.23,3.17,3.215,-7.145,-7.10,'wood',name='awning')
for x_ in(13.44,15.13): prism('x',x_,x_+.055,[(zf+.04,2.80),(-7.105,3.165),(-7.105,3.215),(-7.14,3.215),(zf+.04,2.87)],'wood',name='awning'); box(x_-.01,x_+.065,2.77,3.65,zf-.02,zf+.045,'wood',name='awning')
# ---- the aqueduct spur: over the lane, then it turns away to the left at the belfry (never inside a 21:9 Wander frame)
ax0,ax1=-6.4,-4.2
# two works, not one: a bridge over the lane, whose far pier stands in the lane on a foot of its own, clear of the quay and of the houses;
K=.75
for z0,z1 in((-7.9,-6.9),(.2,2.2)): box(ax0,ax1,-1,8.6,z0,z1,'stone')
archwall('z',-6.9,.2,8.3,13.0,ax0,ax1,'stone'); box(ax0,ax1,8.6,13.0,.2,2.2,'stone')
box(ax0-.15,ax1+.15,13.0,13.35,-12,.05,'plaster'); box(ax0-.15,ax1+.15,13.0,13.35,.05,2.35,'plaster'); box(ax0,ax0+.35,13.35,14.0,-12,2.2,'stone'); box(ax1-.35,ax1,13.35,14.0,-12,2.2,'stone'); box(ax0+.35,ax1-.35,13.35,14.0,1.85,2.2,'stone'); box(ax0+.35,ax1-.35,13.35,13.7,-12,1.85,'water')
bx,bz=-5.3,1.2
for dx in(-1.5,1.1):
    for dz in(-1.5,1.1): box(bx+dx,bx+dx+.4,13.3,18.4,bz+dz,bz+dz+.4,'stone')
for x_,y_,p,q in((-3.7,12.75,-.42,.15),(-3.48,12.75,1.9,2.95),(-3.78,12.3,1.95,2.8)): box(ax1,x_,y_,13.3 if y_>12.5 else 12.75,p,q,'stone',name='corbel')      # what the belfry's outer posts stand on
px0,px1=[6.7+(x-6.7)*K for x in(ax0,ax1)]; pz=[[-7.4+(z+7.4)*K for z in q] for q in((-7.9,-6.9),(.2,2.2))]; py=4+(-1-4)*K; K=1.
# the belfry's roof is an open ring of slabs with the rafters inside; under it lies the beam, and the bell hangs from the beam, leaning a little as it was painted (all of it solved from the Sound painting: blender/bell.json)
for a0,a1,c0,c1 in((-3.575,-1.025,-2.225,-1.60),(-3.575,-1.025,-.22,.325),(-3.575,-3.08,-1.60,-.22),(-1.486,-1.025,-1.60,-.22)): box(a0,a1,14.80,15.25,c0,c1,'stone',name='ring')
def hip(a0,a1,c0,c1,y,top,m,name):                                     # four slopes to a point
    me=bpy.data.meshes.new(name); me.from_pydata([U(a0,y,c0),U(a1,y,c0),U(a1,y,c1),U(a0,y,c1),U(-2.30,top,-.95)],[],[(0,1,4),(1,2,4),(2,3,4),(3,0,4)]); me.update(); return add(me,name,m,near)
hip(-3.08,-1.486,-1.60,-.22,15.25,16.75,'wood','rafters'); hip(-3.595,-1.005,-2.245,.345,15.25,17.1,'tile','cap')
box(-2.504,-2.30,14.53,14.80,-1.914,.36,'wood',name='beam')
BELL=json.load(open(here+'/bell.json')); bc,ba,bl=BELL['c'],BELL['a'],BELL['L']; bt,br=BELL['t'],BELL['r']; rb=lambda t:next(r0+(r1-r0)*(t-t0)/(t1-t0) for t0,t1,r0,r1 in zip(bt,bt[1:],br,br[1:]) if t0<=t<=t1)
lathe(bc,ba,bl,bt,br,'brass',seg=22,name='bell'); lathe(bc,ba,bl,(0.,.015,.15,.40,.42),(rb(0.),rb(0.)*.915,rb(.15)*.86,rb(.40)*.84,.01),'dark',seg=22,name='bellin')
kx,ky,kz,kr=BELL['clapper']; cyl(kx,ky-kr,ky,kz,.03,'brass',r2=kr,seg=8).name='clapper'; cyl(kx,ky,ky+kr*1.1,kz,kr,'brass',r2=.02,seg=8).name='clapper'; cyl(kx,ky+kr,ky+.46,kz,.012,'dark',seg=5,dx=.09).name='clapper'
cx_,cy_,cz_=[bc[i]+ba[i]*bl for i in range(3)]; cyl(cx_,cy_-.03,14.53,cz_,.17,'dark',r2=.12,seg=8).name='crownloop'
for z0,z1 in pz: box(px0,px1,-.82,py,z0,z1,'stone',name='foot')          # down to the paving
def spread(xa,xb,ya,yb,za,zb,o0,o1,back):                           # a sloped course: wide below, narrow above
    q=[(xa-o0,ya,za-o0),(xb+o0,ya,za-o0),(xb+o0,ya,back),(xa-o0,ya,back),(xa-o1,yb,za-o1),(xb+o1,yb,za-o1),(xb+o1,yb,back),(xa-o1,yb,back)]
    me=bpy.data.meshes.new('spread'); me.from_pydata([U(*c) for c in q],[],[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]); me.update(); return add(me,'spread','stone',near)
z0,z1=pz[1]; box(px0-.2,px1+.2,-.82,-.16,z0-.2,-.09,'stone',name='foot'); spread(px0,px1,-.16,-.02,z0,z1,.2,.02,-.14)                   # the far one: a plinth with a sloped top, and a moulding under the arch, as painted
box(px0-.06,px1+.06,6.87,6.95,z0-.06,z1+.06,'stone',name='foot'); box(px0-.12,px1+.12,6.95,7.33,z0-.12,z1+.11,'stone',name='foot')
# where it comes ashore: the wall that carries its channel over the roof of the house by the lane, as the Sound painting has it, with one course of flat stones where the tiles meet it
box(px0,px1,8.6,10.75,-10.85,-7.02,'stone',name='foot'); box(px0-.06,px1+.06,8.70,8.84,-10.85,-6.96,'stone',name='foot')
# ... and the long aqueduct, which goes away behind the row of houses, wholly behind it, and ends in a tower of its own. 'spurlow': what the row hides of it at the start of the street
K=1.84
LOW=(8.6,8.0,8.0,6.5,7.7,5.6,5.6)
for k in range(7):
    b1=ax0-k*7.2; b0=b1-7.2; box(b0-1.0,b0,-1,LOW[k],.2,2.2,'stone',name='spurlow'); archwall('x',b0,b1-(1.0 if k else 0),8.3,13.0,.2,2.2,'stone').name='spur'
    if LOW[k]<8.6: box(b0-1.0,b0,LOW[k],8.6,.2,2.2,'stone',name='spur')
box(-60,-4.75,13.0,13.35,.05,.2,'plaster',name='spur'); box(-60,-4.75,13.0,13.35,.2,2.35,'plaster',name='spur'); box(-60,-4.85,13.35,14.0,.2,.55,'stone',name='spur')
box(ax0,-4.85,-1,13.0,.2,2.2,'stone',name='spurend'); box(-5.2,-4.85,13.35,14.0,.55,2.2,'stone',name='spurend'); box(-60,-4.85,13.35,14.0,1.85,2.2,'stone',name='spur')
K=1.
# ---- the street plane carried on past its painted edges (drawn behind L4, before L3)
ext=bpy.data.collections.new('ext'); S.collection.children.link(ext)
box(-.91,3.7,1.4,11.6,.06,5,'plaster',ext); box(-1.3,4.2,11.6,11.9,-.1,.06,'tile',ext); box(-1.3,4.2,11.6,11.9,.06,5.4,'tile',ext)
for wx in(.3,2.2): box(wx,wx+.75,8.9,10.4,-.0,.1,'dark',ext)
for b_ in((16.3,8.7,4.3,2.7),(14.0,8.3,2.2,1.5),(18.7,8.5,2.4,1.6)): ball(b_[0],b_[1],.5,b_[2],b_[3],.004,'leaf',ext).name='crown'     # a painted card, like every other plane
box(-82,110,-1.1,-.10,-.08,.0,'stone',mid,name='quay'); box(-82,110,-.10,-.01,-.14,.0,'stone',mid,name='quay')      # the wall, and a coping that stands proud of it
# the row of houses behind the aqueduct, wall to wall, measured off the west painting: wall from, to, up to; roof from, to
# (the first stands flush with the tall house beside it: the creeper runs from one to the other; the second goes on behind the pier)
box(-4.1,-.91,-1,8.4,.06,6,'plaster',ext)
for o in json.load(open(here+'/row.json')):                            # MENU360 G4: their walls and roofs, and the blind slots over the long aqueduct's legs, as tall as the paintings draw them (row.json, in metres; made by trace_row.py)
    v=[];f=[]
    for p in o['polys']: f.append(tuple(range(len(v),len(v)+len(p)))); v+=[U(*c) for c in p]
    me=bpy.data.meshes.new(o['name']); me.from_pydata(v,[],f); me.update(); add(me,o['name'],o['mat'],ext if o['col']=='ext' else near)
box(-82,-.95,-.012,1.5,-.08,.3,'stone',ext)                               # the bank they stand on, flush with the quay wall under it
box(-.95,.6,-.012,1.5,.03,.3,'stone',ext)                                 # and on behind the street's first plate, up to its first arch
# the yard beside the tall house: the same ground the street stands on, back to a low wall. Seen from further along the street only: at the start of it the street's own planes stand there
yard=bpy.data.collections.new('yard'); S.collection.children.link(yard); yard.hide_render=True
box(3.7,10.7,1.17,1.475,.02,5.0,'cob',yard,name='yard'); box(3.7,10.7,1.475,2.35,4.72,5.0,'stone',yard,name='yard'); box(3.7,10.7,2.35,2.45,4.66,5.06,'stone',yard,name='yard')      # on behind the grassy bank, which hides its end; its first 1.6 m are the walkway behind the children (MenuCameraRig.Walk)
box(78.35,84,-1,15,.1,6,'stone',ext); box(78.0,84.4,15,15.6,-.3,6.4,'tile',ext); box(84,130,-1,9,.1,6,'plaster',ext)
# ---- far: the Titan closing the street, hills
tx,ty,tz=106,0,20
ball(tx,18,tz,16,30,34,'titan',far); ball(tx-4,58,tz,13,19,14,'titan',far,4); ball(tx-15,60,tz,5,5,3.2,'titan',far)      # chest, head, nose
ball(tx-12,66,tz+5.5,4,2,4,'titan',far); ball(tx-12,66,tz-5.5,4,2,4,'titan',far)
for s in(-1,1): ball(tx-6,34,tz+s*30,13,13,13,'titan',far); ball(tx-20,12,tz+s*26,11,22,10,'titan',far)
for i in range(26):
    t=i/26*2*math.pi; ball(7+330*math.sin(t),-14,330*math.cos(t),70,34+26*random.random(),70,'hill',far,2)
# ---- light, camera, passes
w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.72,.95,1); w.node_tree.nodes['Background'].inputs[1].default_value=.75
sun=bpy.data.lights.new('s','SUN'); sun.energy=4.2; sun.color=(1,.84,.60); sun.angle=.02; so=bpy.data.objects.new('s',sun); S.collection.objects.link(so); so.rotation_euler=(math.radians(48),0,math.radians(-140))
lp=bpy.data.lights.new('l','AREA'); lp.energy=60; lp.color=(1,.8,.5); lp.size=2; lo=bpy.data.objects.new('l',lp); S.collection.objects.link(lo); lo.location=U(6,6,-13)
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); S.collection.objects.link(co); S.camera=co; cam.sensor_fit='VERTICAL'; cam.clip_start=.03; cam.clip_end=5000
S.render.engine='CYCLES'; S.cycles.samples=int(os.environ.get('SPP','16')); S.cycles.use_denoising=S.cycles.samples>4; S.render.film_transparent=True; S.render.resolution_percentage=100; S.view_settings.view_transform='Standard'
P=bpy.context.preferences.addons['cycles'].preferences
for t in('OPTIX','CUDA'):
    try: P.compute_device_type=t; P.get_devices(); [setattr(d,'use',d.type==t) for d in P.devices]; S.cycles.device='GPU'; S.cycles.denoiser='OPTIX' if t=='OPTIX' else 'OPENIMAGEDENOISE'; print('GPU',t); break
    except Exception as e: print('no',t,e)
S.view_layers[0].use_pass_z=True; im=S.render.image_settings
im.media_type='MULTI_LAYER_IMAGE' if hasattr(im,'media_type') else im.media_type; im.file_format='OPEN_EXR_MULTILAYER'; im.color_depth='32'
for v in views:
    n=N[v]; co.location=U(*n['eye']); co.rotation_euler=(math.pi/2-math.radians(n['pitch']),0,-math.radians(n['yaw'])); cam.angle_y=math.radians(n['fov'])
    S.render.resolution_y=H; S.render.resolution_x=int(round(H*n['ar']))
    for g in('near','far','ext'):
        near.hide_render=mid.hide_render=(g!='near'); far.hide_render=(g!='far'); ext.hide_render=(g!='ext'); S.render.filepath=f'{out}/{v}_{g}.exr'; bpy.ops.render.render(write_still=True)
near.hide_render=mid.hide_render=far.hide_render=ext.hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=out+'/greybox.blend')
