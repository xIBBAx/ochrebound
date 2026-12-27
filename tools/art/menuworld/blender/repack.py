# repack.py -- <greybox.blend> <shell.npz> : room on the pages goes to the cells that are really drawn from them, and the shade where things meet.
#   1  every turn between two views is walked in steps, at the street's start and further along it. A cell the two paintings of a turn show is
#      drawn from them; what is left is drawn from the page. Those cells get their place by how near they are really seen, the rest a smaller one.
#   2  shade.npz: how much of the open air each spot of a cell sees within .6 m (0..1), on a grid of its own
import bpy, sys, json, math, os
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; here=os.path.dirname(os.path.abspath(__file__)); N=json.load(open(here+'/nodes.json')); rng=np.random.default_rng(5)
q=dict(np.load(a[1])); SIZE=int(q['size']); H=int(q['height']); SH=SIZE//2; v,uv,nr,isl,tri=q['v'].astype(np.float64),q['uv'],q['n'],q['island'],q['tri']; K=int(isl.max())+1
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(K+1)); I=[order[st[i]:st[i+1]] for i in range(K)]; g=np.zeros(K,int); g[isl[tri[:,0]]]=q['group']; page=np.zeros(K,int); page[isl[tri[:,0]]]=q['page']
C=[v[i] for i in I]; n0=np.array([nr[i[0]] for i in I]); mats=[str(m) for m in q['mats']]; mt=np.zeros(K,int); mt[isl[tri[:,0]]]=q['mat']; card=np.array([mats[m]=='card' for m in mt])
D0=np.zeros(K)                                                            # pixels a metre each cell has now
for i in range(K): U=uv[I[i]]*[SIZE,H]; e=np.linalg.norm(np.roll(U,-1,0)-U,axis=1); f=np.linalg.norm(np.roll(C[i],-1,0)-C[i],axis=1); k=f.argmax(); D0[i]=e[k]/f[k]
def tree(ids):
    vv=[];ff=[]
    for i in ids: b=len(vv); vv+=[tuple(p) for p in C[i]]; ff.append(tuple(range(b,b+len(C[i]))))
    return BVHTree.FromPolygons(vv,ff,epsilon=0.),np.array(ids)
stay=(g==2); ROOM=tree(np.nonzero(~stay)[0]); EXT=tree(np.nonzero(stay)[0])
def basis(y,p):
    y,p=np.radians(y),np.radians(p); return np.array([[np.cos(y),0,np.sin(y)],[0,1,0],[-np.sin(y),0,np.cos(y)]])@np.array([[1,0,0],[0,np.cos(p),-np.sin(p)],[0,np.sin(p),np.cos(p)]])
RAYS=os.path.dirname(a[1])+'/rays.npz'; V=['wander','story','options','sound','films']; NW,NH=176,99; need=np.full(K,1e9); hits=np.zeros(K); open_=np.zeros(K); HH=60
def hit(e,d,dx):                                                          # what a ray meets: the room, which goes along, or the street's own houses, which stay
    r=ROOM[0].ray_cast(Vector(e),Vector(d)); x=EXT[0].ray_cast(Vector((e[0]+dx,e[1],e[2])),Vector(d)); zr=r[3] if r[0] is not None else 1e9; zx=x[3] if x[0] is not None else 1e9
    return (None,0) if min(zr,zx)>1e8 else (int(ROOM[1][r[2]]),zr) if zr<zx else (int(EXT[1][x[2]]),zx)
import glob
z_=[np.load(f) for f in sorted(glob.glob(os.path.dirname(a[1])+'/rays_*.npz'))]; assert z_ and all(len(z['need'])==K for z in z_),'rays.py has to run on this very shell first'      # rays.py: which cells the turns show from the page, and from how near
need=np.min([z['need'] for z in z_],0); hits=np.sum([z['hits'] for z in z_],0); open_=np.sum([z['open_'] for z in z_],0)
old=1./np.maximum(D0,1e-6); lo0=np.array([np.median(D0[page==p]) for p in(0,1)]); size=np.zeros(K)
for p in(0,1):                                                            # the measure each cell was packed by, times how much it matters
    k=page==p; rho=float(q['density']) if p==0 else None
    m=1/D0[k]; o=open_[k]>2; r=np.median((need[k][o]/m[o])) if o.any() else 1.; want=np.where(o,need[k]/r,m*1.0); want=np.clip(want,m*.42,m*2.6); want=np.where(o,want,m*2.4); want=np.where((hits[k]==0),m*2.0,want); want=np.where(card[k],np.minimum(want,m),want); size[k]=want; print('page',p,'cells',int(k.sum()),'from the page',int(o.sum()))
E=np.zeros((K,2)); QL=[]
for i in range(K): c=C[i]; e=c[1]-c[0]; k=1; 
for i in range(K):                                                        # flat on its own axes, as shell.py cut it: read back from its place on the page
    U=uv[I[i]]*[SIZE,H]; l=(U-U.min(0))/D0[i]; QL.append(l); E[i]=l.max(0)
def pack(rho,ids,S,T):                                                    # along a skyline, each piece lying or standing, wherever its top ends lowest: far less of the page stays empty than on shelves
    G=3; it=[]
    for i in ids: d=rho/size[i]; w,h=E[i]*d; w=max(2,math.ceil(w))+2*G; h=max(2,math.ceil(h))+2*G; it.append((max(w,h),min(w,h),w,h,i,d))
    if sum(t[2]*t[3] for t in it)>S*T: return None
    it.sort(key=lambda t:(-t[0],-t[1])); X=[0]; Y=[0]; Wd=[S]; out={}
    for _,_,w0,h0,i,d in it:
        best=None
        for r in((False,True) if w0!=h0 else (False,)):
            w,h=(h0,w0) if r else (w0,h0)
            if w>S: continue
            for k in range(len(X)):
                x=X[k]
                if x+w>S: break
                y=0; left=w; m=k; waste=0
                while left>0:
                    if Y[m]>y: waste+=(Y[m]-y)*(w-left); y=Y[m]
                    else: waste+=(y-Y[m])*min(left,Wd[m])
                    left-=Wd[m]; m+=1
                    if y+h>T: break
                if y+h>T: continue
                q_=(y+h,waste,x)
                if best is None or q_<best[0]: best=(q_,k,x,y,w,h,r)
        if best is None: return None
        _,k,x,y,w,h,r=best; out[i]=(x+G,y+G,r,d); end=x+w; m=k
        while m<len(X) and X[m]+Wd[m]<=end: m+=1
        if m<len(X) and X[m]<end: Wd[m]=X[m]+Wd[m]-end; X[m]=end
        X[k:m]=[x]; Y[k:m]=[y+h]; Wd[k:m]=[w]
        j=max(k-1,0)
        while j<min(k+2,len(X)-1):                                        # neighbours of one height are one
            if Y[j]==Y[j+1]: Wd[j]+=Wd[j+1]; del X[j+1],Y[j+1],Wd[j+1]
            else: j+=1
    return out
def fit(ids,S,T):
    lo=(S*T*.45/sum(float(E[i][0]*E[i][1])/size[i]**2 for i in ids))**.5; hi=lo*(1/.45)**.5; best=pack(lo,ids,S,T)
    while best is None: hi=lo; lo*=.85; best=pack(lo,ids,S,T)
    for _ in range(11):
        m=(lo+hi)/2; b_=pack(m,ids,S,T)
        if b_: lo,best=m,b_
        else: hi=m
    return best
at=fit(np.nonzero(page==0)[0],SIZE,SH); at.update({i:(x,y+SH,r,d) for i,(x,y,r,d) in fit(np.nonzero(page==1)[0],SIZE,SH//2).items()}); D1=np.array([at[i][3] for i in range(K)]); UV=np.zeros_like(uv)
for i in range(K):
    x,y,r,d=at[i]; t=QL[i]*d+.5
    if r: t=t[:,::-1]
    UV[I[i]]=(t+[x,y])/[SIZE,H]
for p in(0,1):
    k=(page==p)&(open_>2); print('page',p,'filled %.0f%%'%(100*sum(np.prod(E[i])*D1[i]**2 for i in np.nonzero(page==p)[0])/(SIZE*(SH if p==0 else SH//2))),'pixels a radian where it shows: before %d now %d (middle), worst tenth %d now %d'%(np.median(D0[k]*need[k]),np.median(D1[k]*need[k]),np.percentile(D0[k]*need[k],10),np.percentile(D1[k]*need[k],10)))
q['uv']=np.float32(UV); np.savez_compressed(a[1],**q); np.savez_compressed(os.path.dirname(a[1])+'/need.npz',open=open_,hits=hits,need=need,d0=D0,d1=D1)
