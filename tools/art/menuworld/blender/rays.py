# rays.py -- <shell.npz> <part> <parts> : which cells of the solid the turns really show from the page, and from how near. The camera's own ways (grey/ways.txt, um/ways.cs), all twenty of them,
#   at three places along the street. Runs in parts side by side; repack.py puts them together. -> grey/rays_<part>.npz
import sys, json, os
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index('--')+1:]; here=os.path.dirname(os.path.abspath(__file__)); N=json.load(open(here+'/nodes.json')); part,parts=int(a[1]),int(a[2]); rng=np.random.default_rng(5+part)
q=dict(np.load(a[0])); v,nr,isl,tri=q['v'].astype(np.float64),q['n'],q['island'],q['tri']; K=int(isl.max())+1; order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(K+1)); I=[order[st[i]:st[i+1]] for i in range(K)]; g=np.zeros(K,int); g[isl[tri[:,0]]]=q['group']
C=[v[i] for i in I]; n0=np.array([nr[i[0]] for i in I]); mats=[str(m) for m in q['mats']]; mt=np.zeros(K,int); mt[isl[tri[:,0]]]=q['mat']
power=np.array([.12 if mats[m] in('cob','water') else .5 for m in mt])     # a wall seen at a slant may be coarser along the slant; a paved floor may not: its joints run across it, and at the far end they are what one sees
def tree(ids):
    vv=[];ff=[]
    for i in ids: b=len(vv); vv+=[tuple(p) for p in C[i]]; ff.append(tuple(range(b,b+len(C[i]))))
    return BVHTree.FromPolygons(vv,ff,epsilon=0.),np.array(ids)
stay=(g==2); ROOM=tree(np.nonzero(~stay)[0]); EXT=tree(np.nonzero(stay)[0])
def basis(y,p):
    y,p=np.radians(y),np.radians(p); return np.array([[np.cos(y),0,np.sin(y)],[0,1,0],[-np.sin(y),0,np.cos(y)]])@np.array([[1,0,0],[0,np.cos(p),-np.sin(p)],[0,np.sin(p),np.cos(p)]])
V=['wander','story','options','sound','films']; NW,NH=150,84; need=np.full(K,1e9); hits=np.zeros(K); open_=np.zeros(K); Q=[dict(e=np.array(N[w]['eye']),b=basis(N[w]['yaw'],N[w]['pitch']),t=np.tan(np.radians(N[w]['fov'])/2)) for w in V]
def hit(e,d,dx):                                                          # what a ray meets: the room, which goes along, or the street's own houses, which stay
    r=ROOM[0].ray_cast(Vector(e),Vector(d)); x=EXT[0].ray_cast(Vector((e[0]+dx,e[1],e[2])),Vector(d)); zr=r[3] if r[0] is not None else 1e9; zx=x[3] if x[0] is not None else 1e9
    return (None,0) if min(zr,zx)>1e8 else (int(ROOM[1][r[2]]),zr) if zr<zx else (int(EXT[1][x[2]]),zx)
W={}
for l in open(os.path.dirname(a[0])+'/ways.txt'):
    f=l.split(); W.setdefault((f[0].lower(),f[1].lower()),[]).append([float(k) for k in f[2:]])
J=[]
for (p,r),L in sorted(W.items()):
    L=np.array(L); far=np.abs(L[:,4]-L[-1,4])+np.abs(L[:,5]-L[-1,5]); L=L[:max(4,int((far>1.).sum())+1)]                       # until it is as good as there
    for s in np.linspace(0,len(L)-1,6 if part else 6).round().astype(int): J+=[(dx,V.index(p),V.index(r),L[s]) for dx in(0.,9.,22.)]
J=J[part::parts]
for k,(dx,i,j,l) in enumerate(J):
    e=l[1:4]; M=basis(l[4],l[5]); t=np.tan(np.radians(l[6])/2)*1.10; X,Y=np.meshgrid(((np.arange(NW)+rng.random())/NW*2-1)*t*16/9,((np.arange(NH)+rng.random())/NH*2-1)*t); D=(np.stack([X,Y,np.ones_like(X)],-1)@M.T).reshape(-1,3); D/=np.linalg.norm(D,axis=1)[:,None]
    for r in D:
        c,z=hit(e,r,dx)
        if c is None or z<.05: continue
        P=e+r*z; cosv=abs(float(r@n0[c])); ask=z/max(cosv,.15)**power[c]; hits[c]+=1; seen=False
        if not(dx and stay[c]):                                           # (away from its start the street's houses have no painting)
            for w in(i,j):
                if w==0: continue
                o=Q[w]; d=P-o['e']; L=np.linalg.norm(d); q_=d@o['b']; tq=o['t']
                if q_[2]<.05 or abs(q_[1])>tq*q_[2] or abs(q_[0])>tq*q_[2]*16/9: continue
                if abs(float(d@n0[c]))/L/L/tq < .3*cosv/z/t: continue
                u,zo=hit(o['e'],d/L,dx)
                if u is not None and abs(zo-L)<.02+.004*L: seen=True; break
        if not seen: open_[c]+=1; need[c]=min(need[c],ask) if open_[c]>2 else need[c]
    if k%20==0: print('part',part,k,'of',len(J),flush=True)
np.savez(os.path.dirname(a[0])+f'/rays_{part}.npz',need=need,hits=hits,open_=open_)
