# east.py -- <out.blend/npz prefix> <eye x y z yaw pitch fov> [render] : the street past its painted end, 61 m on (Unity coordinates)
# The same recipe as greybox.py: plain masses the paint is laid on. Not part of the hub: this stands at its own place on the street.
import bpy, sys, math, json
import numpy as np
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; ex,ey,ez,yaw,pitch,fov=map(float,a[1:7])
bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; U=lambda x,y,z:(x,z,y)
def mat(n,c):
    m=bpy.data.materials.new(n); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=.9; return m
M=dict(stone=mat('stone',(.72,.58,.40)),plaster=mat('plaster',(.86,.72,.52)),rose=mat('rose',(.84,.60,.47)),wood=mat('wood',(.30,.16,.08)),tile=mat('tile',(.62,.24,.12)),dark=mat('dark',(.10,.08,.09)),cob=mat('cob',(.50,.42,.40)),leaf=mat('leaf',(.30,.36,.12)),cloth=mat('cloth',(.68,.22,.13)),hill=mat('hill',(.55,.66,.78)))
C=bpy.data.collections.new('east'); S.collection.children.link(C)
def mesh(v,f,m):
    me=bpy.data.meshes.new('b'); me.from_pydata(v,[],f); me.update(); me.validate(); me.materials.append(M[m]); o=bpy.data.objects.new('b',me); C.objects.link(o); return o
def box(x0,x1,y0,y1,z0,z1,m): return mesh([U(x,y,z) for x in(x0,x1) for y in(y0,y1) for z in(z0,z1)],[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],m)
def gable(x0,x1,y,h,z0,z1,m):                                             # a ridge along the street
    zm=(z0+z1)/2; return mesh([U(x0,y,z0),U(x0,y,z1),U(x0,y+h,zm),U(x1,y,z0),U(x1,y,z1),U(x1,y+h,zm)],[(0,1,2),(3,5,4),(0,2,5,3),(1,4,5,2),(0,3,4,1)],m)
def arch(axis,a0,a1,spring,top,p0,p1,m,rise=None,seg=16):
    c=(a0+a1)/2; r=(a1-a0)/2; rise=r if rise is None else rise; P=[(c-r*math.cos(math.pi*i/seg),spring+rise*math.sin(math.pi*i/seg)) for i in range(seg+1)]; v=[];f=[]
    for u,y in P:
        for yy,p in((y,p0),(top,p0),(y,p1),(top,p1)): v.append(U(u,yy,p) if axis=='x' else U(p,yy,u))
    for i in range(seg): k=4*i;n=k+4; f+=[(k,n,n+1,k+1),(k+2,k+3,n+3,n+2),(k,k+2,n+2,n),(k+1,n+1,n+3,k+3)]
    return mesh(v,f,m)
G=1.9                                                                     # the street
box(60.9,126,-1.1,G,-.02,.5,'stone')                                      # the viaduct goes on under it
for k in range(16): x=62.2+k*3.35; box(x,x+2.1,-1.05,.75,-.06,-.03,'dark') if x<112 else None
box(60.95,63.0,G,7.0,.04,1.2,'stone')                                     # the pier that ends the bricked gate, and a low garden wall set back
box(63.0,67.2,G,4.3,1.5,1.9,'plaster'); box(63.0,67.2,4.3,4.5,1.4,2.0,'tile'); box(60.95,67.2,G-.04,G+.02,.0,1.6,'cob')
def house(x0,x1,h,z,m,roof): box(x0,x1,G,h,z,z+5.5,m); (gable(x0-.3,x1+.3,h,roof,z-.5,z+6,'tile') if roof else box(x0-.15,x1+.15,h,h+.5,z-.15,z+5.6,'stone'))
def win(x,y,z,w=.8,hh=1.2): box(x,x+w,y,y+hh,z-.05,z+.01,'dark'); box(x-.12,x+w+.12,y-.16,y,z-.25,z,'stone')
house(67.2,72.6,7.4,.06,'plaster',1.6); win(68.4,5.0,.06); win(70.6,5.0,.06); box(69.0,70.2,G,4.0,-.0,.07,'wood'); box(67.6,71.9,4.1,4.2,-1.3,.06,'cloth')
arch('x',72.6,76.0,3.9,6.0,.3,3.6,'stone',1.5); box(72.5,76.1,6.0,6.35,.1,3.8,'tile')                    # an alley under an arch
house(76.0,82.4,8.6,.06,'rose',0); win(77.0,5.8,.06); win(79.0,5.8,.06); win(81.0,5.8,.06); box(77.2,79.8,3.9,4.0,-1.2,.06,'wood'); box(80.4,81.6,G,4.1,.0,.07,'wood')
house(82.4,88.0,6.9,.06,'plaster',1.5); win(83.6,4.6,.06); win(86.0,4.6,.06)
house(88.0,94.6,9.0,.06,'stone',1.7); win(89.2,6.2,.06); win(91.4,6.2,.06); win(93.2,6.2,.06)
box(96.0,102.0,-1,14.2,.02,6,'stone'); box(95.7,102.3,14.2,14.8,-.3,6.3,'stone'); gable(95.5,102.5,14.8,2.4,-.5,6.5,'tile')       # the gate tower, square to the lane
for wy in(11.4,): [box(95.93,96.0,wy,wy+1.6,z,z+.9,'dark') for z in(1.0,2.6,4.2)]
box(94.6,96.0,G,6.4,.3,5,'plaster')
arch('z',-6.4,-1.4,2.6,8.0,97.4,99.4,'stone',2.4); box(97.4,99.4,-1.1,8.0,-1.4,.02,'stone'); box(97.4,99.4,-1.1,8.0,-7.9,-6.4,'stone')         # the gate itself, over the lane
for i in range(8): box(97.3,99.5,8.0,8.7,-7.7+i*1.0,-7.1+i*1.0,'stone')
box(99.6,99.7,-1.1,8.0,-7.9,.02,'hill')                                   # and what is seen through it
import pickle
tr=[]                                                                     # every polygon, for the unwrap
for o in C.objects:
    M_=o.matrix_world; MN=M_.to_3x3().inverted().transposed()
    for f in o.data.polygons: n=MN@f.normal; tr.append((np.array([(p.x,p.z,p.y) for p in (M_@o.data.vertices[i].co for i in f.vertices)]),np.array((n.x,n.z,n.y)),o.data.materials[0].name))
pickle.dump(tr,open(out+'_polys.pkl','wb')); print('polys',len(tr))
w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.55,.72,.95,1); w.node_tree.nodes['Background'].inputs[1].default_value=.75
sun=bpy.data.lights.new('s','SUN'); sun.energy=4.2; sun.color=(1,.84,.60); sun.angle=.02; so=bpy.data.objects.new('s',sun); S.collection.objects.link(so); so.rotation_euler=(math.radians(48),0,math.radians(-140))
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); S.collection.objects.link(co); S.camera=co; cam.sensor_fit='VERTICAL'; cam.clip_start=.03; cam.clip_end=5000; cam.angle_y=math.radians(fov)
co.location=U(ex,ey,ez); co.rotation_euler=(math.pi/2-math.radians(pitch),0,-math.radians(yaw))
S.render.engine='CYCLES'; S.cycles.samples=16; S.cycles.use_denoising=True; S.render.film_transparent=True; S.render.resolution_percentage=100; S.view_settings.view_transform='Standard'; S.render.resolution_x,S.render.resolution_y=1920,1080
P=bpy.context.preferences.addons['cycles'].preferences
for t in('OPTIX','CUDA'):
    try: P.compute_device_type=t; P.get_devices(); [setattr(d,'use',d.type==t) for d in P.devices]; S.cycles.device='GPU'; S.cycles.denoiser='OPTIX' if t=='OPTIX' else 'OPENIMAGEDENOISE'; break
    except Exception as e: print(e)
S.view_layers[0].use_pass_z=True; im=S.render.image_settings; im.media_type='MULTI_LAYER_IMAGE' if hasattr(im,'media_type') else im.media_type; im.file_format='OPEN_EXR_MULTILAYER'; im.color_depth='32'; S.render.filepath=out+'.exr'; bpy.ops.render.render(write_still=True); print('done')
