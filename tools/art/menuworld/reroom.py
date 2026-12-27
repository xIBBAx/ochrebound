# reroom.py (after mend.py, once) : the page was laid out for the turns from the street. The ways off the film in the children's room look squarely at faces that those turns only ever brush, and they had a
#   thumb's breadth of page. They get a finer place now, where pieces lay that no eye ever meets (view2/unseen.py: out/_unseen.npy). Those shrink to a stamp each. And the niche round the film gets the side it
#   never had: one looked past the pilaster at the wall behind it. grey/shell.npz -> grey/shell.npz (the old one: grey/shell_before_room.npz). Labels in 'moved': 10.. = moved here, 60 = stamps, 61 = new.
#   'sheet': pieces with the same number (0 ..) lie side by side on the page as one sheet (sheet.py)
import sys,shutil; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
Q=dict(np.load(R+'grey/shell.npz'))
if 'roomed' in Q: print('done already'); sys.exit()
shutil.copyfile(R+'grey/shell.npz',R+'grey/shell_before_room.npz'); C=np.load(R+'out/_unseen.npy'); W,H=int(Q['size']),int(Q['height']); mats=[str(m) for m in Q['mats']]; TOP=6.72
v,uv,n,isl,tri=Q['v'].astype(np.float64),Q['uv'].astype(np.float64)*[W,H]-.5,Q['n'],Q['island'].copy(),Q['tri'].copy(); was=Q['uv_was'].astype(np.float64)*[W,H]-.5; old=uv.copy(); lab=Q['moved'].astype(int).copy(); sheet=np.full(len(v),-1); per={k:Q[k] for k in('group','page','mat','low','spur','yard')}
def add(P,u,w,nn,i,l):                                                    # vertices
    global v,uv,old,was,n,isl,lab,sheet
    k=len(v); P=np.atleast_2d(P); m=len(P); v=np.concatenate([v,P]); uv=np.concatenate([uv,np.atleast_2d(u)]); old=np.concatenate([old,np.atleast_2d(u)]); was=np.concatenate([was,np.atleast_2d(w)]); n=np.concatenate([n,np.repeat(np.asarray(nn,np.float32)[None],m,0)]); isl=np.concatenate([isl,np.full(m,i,isl.dtype)]); lab=np.concatenate([lab,np.full(m,l)]); sheet=np.concatenate([sheet,np.full(m,-1)]); return np.arange(k,k+m)
def tris(T,like):
    global tri
    tri=np.concatenate([tri,np.asarray(T,tri.dtype)]); 
    for k in per: per[k]=np.concatenate([per[k],np.repeat(per[k][like:like+1],len(T),0)])
def pieces(axis,at,lo,hi,sign=0,tol=.004,wide=0.):
    """islands in one plane (axis = at) whose box lies in lo..hi"""
    o=[]
    for i in np.unique(isl[tri[per['group'][:len(tri)]<2]]):
        k=np.flatnonzero(isl==i); a,b=v[k].min(0),v[k].max(0)
        if np.abs(v[k,axis]-at).max()<tol and abs(n[k[0]][axis])>.9 and (b-a).max()>wide and (a>=np.array(lo)-1e-3).all() and (b<=np.array(hi)+1e-3).all(): o.append(int(i))
    return o
# 1. the niche's right side
nx=int(isl.max())+1; j=int(np.flatnonzero(isl[tri[:,0]]==895)[0]); z=-10.15; P=np.array([[-.68,2.15,z],[-.33,2.15,z],[-.33,4.65,z],[-.68,4.65,z]]); JAMB=nx; k=add(P,np.zeros((4,2)),np.zeros((4,2)),(0,0,1),nx,61); tris([[k[0],k[2],k[1]],[k[0],k[3],k[2]]],j); nx+=1
c=np.cross(v[tri[-1,1]]-v[tri[-1,0]],v[tri[-1,2]]-v[tri[-1,0]]); tri[-2:]=tri[-2:] if c[2]<0 else tri[-2:,::-1]      # wound to face the film, as the pilaster's front faces the room
# 2. the wall over the arch: cut where the ceiling hides it
box=lambda x0,x1:pieces(2,-8.35,(x0,4.55,-9),(x1,7.41,-8),-1)
def cut(i):
    """island i below TOP becomes a piece of its own; what lies above keeps its old place"""
    global tri,per,nx
    T=np.flatnonzero(isl[tri[:,0]]==i); new=nx; nx+=1; out=[]
    for t in T:
        a=tri[t]; p=v[a]; u=uv[a]; w=was[a]; below=[]; above=[]
        for e in range(3):
            f=(e+1)%3; A,B=(p[e],u[e],w[e]),(p[f],u[f],w[f]); (below if p[e][1]<=TOP else above).append(A)
            if (p[e][1]-TOP)*(p[f][1]-TOP)<0: s=(TOP-p[e][1])/(p[f][1]-p[e][1]); M=tuple(A[q_]+(B[q_]-A[q_])*s for q_ in range(3)); below.append(M); above.append(M)
        out.append((t,below,above))
    keep=np.ones(len(tri),bool)
    for t,below,above in out:
        keep[t]=False
        for poly,ii,l in((below,new,0),(above,i,-1)):
            if len(poly)<3: continue
            k=add(np.array([a[0] for a in poly]),np.array([a[1] for a in poly]),np.array([a[2] for a in poly]),n[tri[t,0]],ii,l); tris([[k[0],k[m],k[m+1]] for m in range(1,len(poly)-1)],t)
    keep=np.concatenate([keep,np.ones(len(tri)-len(keep),bool)]); tri=tri[keep]; per={k:q_[keep] for k,q_ in per.items()}; return new
U_=[[cut(i) for i in box(a,b)] for a,b in((-.69,.445),(.43,1.80),(1.78,2.93))]
# 3. new places: name, islands, (first axis, second axis: world directions running right and down on the page), texels a metre, corner on the page
X_,Y_,Z_=np.eye(3); one=lambda *a:pieces(*a); low=one(2,-8.35,(-.24,2.14,-9),(2.48,2.96,-8),-1); p0=one(2,-8.35,(-.69,2.14,-9),(-.22,4.38,-8),-1); p1=one(2,-8.35,(2.46,2.14,-9),(2.93,4.38,-8),-1); top=one(1,3.05,(-.24,3,-8.7),(2.48,3.1,-7.7),1); edge=one(2,-8.62,(-.24,2.9,-8.7),(2.48,3.1,-8.6),-1)
c0=one(2,-8.41,(-.75,4.3,-8.5),(-.1,4.6,-8.3),-1); c1=one(2,-8.41,(2.4,4.3,-8.5),(3.0,4.6,-8.3),-1); u0=one(1,4.37,(-.75,4.3,-8.5),(-.1,4.6,-7.7),0,.004,.6); u1=one(1,4.37,(2.4,4.3,-8.5),(3.0,4.6,-7.7),0,.004,.6)
G=[('upper 1',U_[0],X_,-Y_,240,(2998,2494)),('upper 2',U_[1],X_,-Y_,240,(3832,1984)),('upper 3',U_[2],X_,-Y_,240,(4608,2448)),('low wall',low,X_,-Y_,240,(3832,2984)),('pier 0',p0,X_,-Y_,240,(485,2702)),('pier 1',p1,X_,-Y_,240,(600,2702)),('niche side',[JAMB],X_,-Y_,218,(715,2702)),
   ('slab top',top,Z_,X_,232,(7368,2612)),('slab edge',edge,-Y_,X_,232,(7576,2612)),('cap 0',c0,X_,-Y_,240,(4608,2975)),('cap 1',c1,X_,-Y_,240,(4760,2975)),('under 0',u0,X_,Z_,235,(4608,3026)),('under 1',u1,X_,Z_,235,(4760,3026))]
RECT=[(2992,2488,344,536),(3824,1976,384,328),(4600,2440,320,736),(3824,2976,728,224),(480,2696,320,560),(7360,2608,272,640),(2048,3136,128,680),(5696,3136,384,312)]
for m,(name,I,a,b,D,at) in enumerate(G):
    assert I,name
    k=np.concatenate([np.flatnonzero(isl==i) for i in I]); 
    if name.startswith('upper'): k=k[v[k,1]<=TOP+1e-6]
    p,q_=v[k]@a,v[k]@b; uv[k]=np.stack([(p-p.min())*D+at[0],(q_-q_.min())*D+at[1]],-1); lab[k]=np.where(lab[k]==61,61,10+m); sheet[k]=m; s=(np.ptp(p)*D,np.ptp(q_)*D); r=[r for r in RECT if r[0]<=at[0] and r[1]<=at[1] and at[0]+s[0]<=r[0]+r[2]-3 and at[1]+s[1]<=r[1]+r[3]-3]; assert r,(name,s); print('%-10s %2d pieces %4d x %3d at %s'%(name,len(I),*s,at))
# the niche's vault, unrolled from its crown down
# (its last two on that side were never built: one looked through them at the wall behind)
VAULT=[]
for z0,y0,z1,y1 in((-10.283,5.129,-10.183,4.893),(-10.183,4.893,-10.15,4.65)):
    z0,y0,z1,y1=[c_[np.argmin(np.abs(c_-w_))] for c_,w_ in((v[:,2],z0),(v[:,1],y0),(v[:,2],z1),(v[:,1],y1))]; nn=np.array([0,z1-z0,y0-y1]); nn/=np.linalg.norm(nn)      # (on the very corners of the pieces beside them)
    k=add(np.array([[-.68,y0,z0],[-.33,y0,z0],[-.33,y1,z1],[-.68,y1,z1]]),np.zeros((4,2)),np.zeros((4,2)),nn,nx,61); f=[[k[0],k[1],k[2]],[k[0],k[2],k[3]]]; c=np.cross(v[f[0][1]]-v[f[0][0]],v[f[0][2]]-v[f[0][0]]); tris(f if c@nn<0 else [t_[::-1] for t_ in f],int(np.flatnonzero(isl[tri[:,0]]==895)[0])); VAULT.append(nx); nx+=1
F=[int(i) for i in np.unique(isl[tri]) if per['group'][np.flatnonzero(isl[tri[:,0]]==i)[0]]==0 and (lambda P,N_:P[:,0].min()>-.69 and P[:,0].max()<-.32 and P[:,2].min()>-12.36 and P[:,2].max()<-10.14 and P[:,1].min()>4.6 and P[:,1].max()<6.06 and N_[1]>.02 and abs(N_[0])<.05)(v[isl==i],n[np.flatnonzero(isl==i)[0]])]
F.sort(key=lambda i:v[isl==i][:,2].mean()); D=214; run=0.
for i in F:
    k=np.flatnonzero(isl==i); a=v[k]; e=np.stack([a[:,2],a[:,1]],-1); s0=e[np.argmin(e[:,0])]; d=np.linalg.norm(e-s0,axis=1); uv[k]=np.stack([(a[:,0]+.68)*D+2056,(run+d)*D+3144],-1); lab[k]=np.where(lab[k]==61,61,10+len(G)); sheet[k]=len(G); run+=d.max()
print('niche vault %d pieces, %d x %d'%(len(F),.35*D,run*D)); assert run*D<668
# 4. what lay there and is never met: a stamp each
N_=[(x-3,y-3,x+w+3,y+h+3) for x,y,w,h in RECT]; st=[]; cnt=np.zeros(int(isl.max())+1); cnt[:len(C)]=C
used=np.zeros((H,W),bool)
for i in np.unique(isl[tri]):
    T=tri[isl[tri[:,0]]==i]; k=np.unique(T)
    if (lab[k]>=10).any(): continue
    a,b=uv[k].min(0),uv[k].max(0)
    if any(a[0]<r[2] and b[0]>r[0] and a[1]<r[3] and b[1]>r[1] for r in N_):
        # its triangles really reach into the place?
        hit=False
        for t in T:
            for r in N_:
                m=np.zeros((r[3]-r[1],r[2]-r[0]),np.uint8); cv2.fillConvexPoly(m,np.round(uv[t]-[r[0],r[1]]).astype(np.int32),1); hit|=bool(m.any())
        if hit:
            assert cnt[i]==0,('seen piece in the way',i,a,b,cnt[i]); st.append(int(i))
print(len(st),'pieces become stamps')
for m,i in enumerate(st):
    k=np.flatnonzero(isl==i); a,b=uv[k].min(0),uv[k].max(0); s=16/max((b-a).max(),1e-6); at=np.array([5702+(m%14)*26,3142+(m//14)*26]); uv[k]=(uv[k]-a)*s+at; lab[k]=60; assert at[1]+20<3136+312
Q['v']=v.astype(np.float32); Q['uv']=((uv+.5)/[W,H]).astype(np.float32); Q['uv_was']=((was+.5)/[W,H]).astype(np.float32); Q['uv_page']=((old+.5)/[W,H]).astype(np.float32); Q['n']=n.astype(np.float32); Q['island']=isl; Q['tri']=tri; Q.update(per); Q['moved']=lab.astype(np.int8); Q['sheet']=sheet.astype(np.int8); Q['roomed']=np.array(1); np.savez_compressed(R+'grey/shell.npz',**Q); print('pieces',int(isl.max())+1,'triangles',len(tri),'vertices',len(v))
