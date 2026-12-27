# heat.py : which surfaces the menu really shows, and how closely. Rays along every turn (grey/ways.txt), at home; each hit remembers where in the atlas it fell and how many screen points (1080 high) a metre of it covers.
#   blender -b --factory-startup -P blender/heat.py      out: grey/heat.npz (uv, island, fineness, turn, second)      read by tools/worst.py
import sys,os,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R='/mnt/d/ochrebound-handoff/menu360/'; q=np.load(R+'grey/shell.npz'); v,uv,n,t,g,isl,mt=[q[k] for k in('v','uv','n','tri','group','island','mat')]; ms=np.array([str(x) for x in q['mats']]); tm=ms[mt]; keep=tm!='card'; T=t[keep]; V=v[T].astype(np.float64); UV=uv[T].astype(np.float64); I=isl[T[:,0]]; N=n[T[:,0]]
bv=BVHTree.FromPolygons([tuple(p) for p in v],[tuple(x) for x in T],epsilon=0.0); W,H=128,72; out=[]; lines=[l.split() for l in open(R+'grey/ways.txt')][::2]; turns=sorted({(l[0],l[1]) for l in lines})
for p in lines:
    s,x,y,z,yaw,pit,fov=[float(k) for k in p[2:]]; yw,pt=math.radians(yaw),math.radians(pit); B=np.array([[math.cos(yw),0,math.sin(yw)],[0,1,0],[-math.sin(yw),0,math.cos(yw)]])@np.array([[1,0,0],[0,math.cos(pt),-math.sin(pt)],[0,math.sin(pt),math.cos(pt)]]); th=math.tan(math.radians(fov)/2); e=Vector((x,y,z)); k_=turns.index((p[0],p[1]))
    X,Y=np.meshgrid(((np.arange(W)+.5)/W*2-1)*th*16/9,(1-(np.arange(H)+.5)/H*2)*th); D=(np.stack([X,Y,np.ones_like(X)],-1)@B.T).reshape(-1,3)
    for d in D:
        h=bv.ray_cast(e,Vector(d))
        if h[0] is None: continue
        i=h[2]; a,b,c=V[i]; P=np.array(h[0]); v0,v1,v2=b-a,c-a,P-a; d00,d01,d11,d20,d21=v0@v0,v0@v1,v1@v1,v2@v0,v2@v1; de=d00*d11-d01*d01
        if abs(de)<1e-14: continue
        w1=(d11*d20-d01*d21)/de; w2=(d00*d21-d01*d20)/de; u_=UV[i][0]*(1-w1-w2)+UV[i][1]*w1+UV[i][2]*w2; dist=h[3]/np.linalg.norm(d); out.append((u_[0],u_[1],I[i],540/th/max(dist,.05),k_,s,abs(N[i]@d)/np.linalg.norm(d)))
o=np.array(out,np.float32); np.savez_compressed(R+'grey/heat.npz',o=o,turns=np.array([a+' '+b for a,b in turns])); print('hits',len(o))
