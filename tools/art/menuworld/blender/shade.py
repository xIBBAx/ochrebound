# shade.py -- <greybox.blend> <shell.npz> <out.npz> : how much of the open air every spot of every cell sees close by (contact shade), on a grid per cell
import bpy, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); dg=bpy.context.evaluated_depsgraph_get(); q=np.load(a[1]); v,uv,nr,isl,tri=q['v'].astype(np.float64),q['uv'],q['n'].astype(np.float64),q['island'],q['tri']; K=int(isl.max())+1; W,H=int(q['size']),int(q['height'])
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(K+1)); mt=np.zeros(K,int); mt[isl[tri[:,0]]]=q['mat']; g=np.zeros(K,int); g[isl[tri[:,0]]]=q['group']; mats=[str(m) for m in q['mats']]; eyes=q['eyes'].astype(np.float64)
vv=[];ff=[]
for cl in('near','mid','ext','yard'):
    for o in bpy.data.collections[cl].objects:
        if o.name.startswith('crown'): continue
        me=o.evaluated_get(dg).to_mesh(); M=o.matrix_world
        for f in me.polygons: b=len(vv); vv+=[tuple((p.x,p.z,p.y)) for p in (M@me.vertices[i].co for i in f.vertices)]; ff.append(tuple(range(b,b+len(f.vertices))))
T=BVHTree.FromPolygons(vv,ff,epsilon=0.); print('polygons',len(ff))
NR=40; k=np.arange(NR)+.5; ph=k*np.pi*(3-5**.5); r=np.sqrt(k/NR); DIR=np.stack([r*np.cos(ph),r*np.sin(ph),np.sqrt(1-r*r)],1)      # cosine about +z
def frame(n): u=np.cross(n,[0,1,0] if abs(n[1])<.9 else [1,0,0]); u/=np.linalg.norm(u); return np.stack([u,np.cross(n,u),n],0)
out=[];off=[];sh=[];n_=0;flip=0
for i in range(K):
    idx=order[st[i]:st[i+1]]; P=v[idx]; n=nr[idx[0]]; n=n/np.linalg.norm(n); off.append(n_); ctr=P.mean(0); U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); lo,hi=U.min(0),U.max(0); e=(hi-lo)*[np.linalg.norm(M[0]),np.linalg.norm(M[1])]
    if mats[mt[i]]=='card': sh.append((0,0)); continue
    s=None
    for sg in(1.,-1.):
        o=ctr+n*sg*2e-3
        for ey in eyes[::3]:
            d=ey-o; L=np.linalg.norm(d)
            if d@n*sg>0 and T.ray_cast(Vector(o),Vector(d/L),L)[0] is None: s=sg; break
        if s: break
    s=s or -1.; flip+=s<0; R=.6 if g[i]==0 else 1.2; step=.09 if g[i]==0 else .16; nx,ny=[int(np.clip(np.ceil(x/step),2,48)) for x in e]; B=DIR@frame(n*s); g_=np.zeros((ny,nx),np.float32); inn=np.minimum(.012/np.maximum(e,1e-6),.25)
    for y in range(ny):
        for x in range(nx):
            f=np.array([x/(nx-1),y/(ny-1)]); f=inn+(1-2*inn)*f; uvp=lo+(hi-lo)*f; p=np.array([uvp[0],uvp[1],1.])@M+n*s*4e-3; acc=0.
            for d in B:
                h=T.ray_cast(Vector(p),Vector(d),R)
                if h[0] is not None: acc+=1-h[3]/R
            g_[y,x]=1-acc/NR
    out.append(g_.ravel()); sh.append((ny,nx)); n_+=ny*nx
np.savez_compressed(a[2],a=np.concatenate(out),off=np.array(off),sh=np.array(sh)); print('spots',n_,'looking the other way',flip,'of',K,'open air: tenth %.2f middle %.2f'%tuple(np.percentile(np.concatenate(out),(10,50))))
