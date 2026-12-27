# world.py : grey/shell.npz -> out/world.bin, the meshes the editor builds (Unity coordinates, uv v up)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import struct
q=np.load(R+'grey/shell.npz'); out=[]
pg=q['page']; W,H=int(q['size']),int(q['height']); px=q['uv'].astype(np.float64)*[W,H]; vp=np.zeros(len(px),int); vp[q['tri'].ravel()]=np.repeat(pg,3)
SH=H*2//3; uv=np.where(vp[:,None]==0,px/[W,SH],(px-[0,SH])/[W,SH//2]).astype(np.float32); uv[:,1]=1-uv[:,1]      # page 0: the loggia; page 1: the street
def add(name,v,n,u,t): out.append((name,v.astype('<f4'),n.astype('<f4'),u.astype('<f4'),t.astype('<i4')))
def cut(a_,isl,where):
    """take away what lies in a region from some islands: where = {island: (plane axes, test(p2) -> True where it goes)}; new corners get position, normal and paint by barycentric weights"""
    import shapely, mapbox_earcut as me
    from shapely.geometry import Polygon
    V,N,U,T=a_; keep=[]; nv=[V];nn=[N];nu=[U]; n0=len(V)
    for j,tr in enumerate(T):
        w=where.get(int(isl[j]))
        if w is None: keep.append(tr); continue
        ax,box=w; P=V[tr][:,ax]; g=Polygon(P).difference(box)
        if g.is_empty: continue
        if g.equals(Polygon(P)) : keep.append(tr); continue
        A=np.c_[P,np.ones(3)]
        for part in (g.geoms if hasattr(g,'geoms') else [g]):
            if part.geom_type!='Polygon' or part.area<1e-8: continue
            c=np.asarray(part.exterior.coords)[:-1]; ids=me.triangulate_float64(c,np.array([len(c)],np.uint32)).reshape(-1,3)
            bc=np.linalg.solve(A.T,np.c_[c,np.ones(len(c))].T).T            # barycentric weights in the original triangle
            base=n0+sum(len(x) for x in nv[1:]); nv.append(bc@V[tr]); nn.append(bc@N[tr]); nu.append(bc@U[tr])
            for f3 in ids:
                q3=bc[f3]@V[tr]; s=np.sign(np.cross(q3[1]-q3[0],q3[2]-q3[0])@np.cross(V[tr][1]-V[tr][0],V[tr][2]-V[tr][0]))
                keep.append(base+(f3 if s>0 else f3[::-1]))
    return [np.concatenate(nv),np.concatenate(nn),np.concatenate(nu),np.array(keep,dtype=np.int64).reshape(-1,3)]
sys.path.append(R+'tools/relief'); import relief_pieces as RP; gone=np.isin(q['island'][q['tri'][:,0]],RP.gone()); print('given up to walls with things on them:',int(gone.sum()),'triangles')      # (relief/)
ms=[str(x) for x in q['mats']]; ctr=q['v'][q['tri']].mean(1); card=np.array([m=='card' for m in ms])[q['mat']]; hub=(q['group']==2)&(card|(ctr[:,0]>77.5))      # the crown and the gate the Story painting was painted with: the street has its own oak and its own end
tm_=np.array(ms)[q['mat']]; lo_=lambda a,b_:((ctr>np.array(a))&(ctr<np.array(b_))).all(1); hub|=(q['group']==0)&(lo_((13.35,2.70,-7.72),(15.26,3.70,-7.0))&np.isin(tm_,('cloth','wood'))|lo_((13.28,3.58,-7.72),(13.60,4.22,-7.26))&np.isin(tm_,('dark','brass'))|lo_((13.28,4.60,-7.72),(15.30,6.70,-7.20))&np.isin(tm_,('stone','dark','wood'))|lo_((28.9,4.65,-8.2),(34.1,4.90,-7.7))&(tm_=='stone')|lo_((12.70,-1.02,-7.70),(18.60,-.28,-7.60))&(tm_=='stone'))      # the awning, the lantern and the balconies next door: pictures (hung.py), the block-out only kept their place; three sills of windows that the clean painting does not have (clean.py); the plinth of the first house: painted on its wall (front.py)
yard=q['yard']; hid=q['spur']      # the long aqueduct behind the houses: drawn with them, before the street's own things
# the quay's coping is painted as one stone a span high: the wall under it stands flush with its front, and its back edge rises under the bridge's piers,
# whose painted foot ends a finger's breadth above it
V_=q['v'].copy(); qy=np.zeros(len(V_),bool); qy[q['tri'][q['group']==1].ravel()]=True; V_[qy&(np.abs(V_[:,2]+.08)<.004)&(V_[:,1]<-.05),2]=-.14; V_[qy&(np.abs(V_[:,1]+.01)<.004)&(np.abs(V_[:,2])<.004),1]=.025; print('quay: flush',int((qy&(q['v'][:,2]!=V_[:,2])).sum()),'raised',int((qy&(q['v'][:,1]!=V_[:,1])).sum()))
for name,g,p in(('near',0,0),('front',0,1),('mid',1,1),('ext',2,1),('legs',0,1),('yard',2,1)):
    t=q['tri'][(q['group']==g)&(pg==p)&(~hub)&(~gone)&(hid if name=='legs' else ~hid)&(yard if name=='yard' else ~yard)]; idx,inv=np.unique(t,return_inverse=True); a_=[V_[idx],q['n'][idx],uv[idx],inv.reshape(-1,3)]
    if name=='legs':                                                      # one blind opening of the long aqueduct had no ceiling: the sky stood in it as a white wedge. Its back wall's own stones, turned forward
        x0,x1,y,z0,z1=-32.492,-30.652,20.56,6.584,7.32; back=lambda x,z:[(.16718+(x-x0)/(x1-x0)*(.17092-.16718))*W,(.98169+(z1-z)/3.56*(.99135-.98169))*H]; P_=np.array([[x0,y,z0],[x1,y,z0],[x1,y,z1],[x0,y,z1]]); u_=(np.array([back(x,z) for x,_,z in P_])-[0,SH])/[W,SH//2]; u_[:,1]=1-u_[:,1]; k_=t[0]; turn=np.sign(np.cross(q['v'][k_[1]]-q['v'][k_[0]],q['v'][k_[2]]-q['v'][k_[0]])@q['n'][k_[0]]); m_=np.cross(P_[1]-P_[0],P_[2]-P_[0])@[0,-1,0]; f_=[[0,1,2],[0,2,3]] if np.sign(m_)==turn else [[0,2,1],[0,3,2]]; b_=len(a_[0]); a_=[np.r_[a_[0],P_],np.r_[a_[1],np.tile([0.,-1.,0.],(4,1))],np.r_[a_[2],u_],np.r_[a_[3],np.array(f_)+b_]]; print('legs: the opening at x -31.6 has its ceiling')
    if name=='yard':                                                      # the paper stall has its own floor (x < 4.64, 1.72 m back) a hand's breadth lower: the yard's floor stops at it, and so does its front edge
        from shapely.geometry import box as bx_
        a_=cut(a_,q['island'][t[:,0]],{2274:((0,2),bx_(-9,-9,4.64,1.72)),2276:((0,1),bx_(-9,-9,4.64,99))}); print('yard cut at the paper stall:',len(a_[3]),'triangles')
    if name=='front':                                                     # the channel lies below its kerbs: a mesh of its own (water.py). The slab that stood for its water goes, and the lane is open along it
        import water; il=q['island'][t[:,0]]; wet=np.array([m=='water' for m in ms])[q['mat']][(q['group']==g)&(pg==p)&(~hub)&(~gone)&(~hid)&(~yard)]; a_[3]=a_[3][~wet]; lane=[int(i) for i in np.unique(il[~wet]) if np.ptp(V_[t[il==i].ravel(),1])<.004 and abs(V_[t[il==i].ravel(),1].mean()+.80)<.004 and V_[t[il==i].ravel(),2].min()<-4.41 and V_[t[il==i].ravel(),2].max()>-4.78]
        a_=cut(a_,il[~wet],{i:((0,2),water.hole()) for i in lane}); water.write(q,W,SH,H); print('the lane is open along the channel:',len(lane),'pieces,',int(wet.sum()),'triangles of the old water gone')
    add(name,*a_)
# the gate pier the High Parapet ends at: the bridge's own near pier, its paint and all, seen from its other side, and shorter by five of
# its courses (cut at the joints, y 1.38 and 3.915, so that the bond goes on)
def gate(at=52.3,lo=1.38,hi=3.915):
    t=q['tri']; c=q['v'][t].mean(1); k=(q['group']==0)&~hid&~hub&(c[:,0]>-3.6)&(c[:,0]<-.9)&(c[:,2]>-2.0)&(c[:,2]<0)&(c[:,1]<7.36); V=[];M=[];U=[];T=[]; d=hi-lo
    def put(P,n,u):
        b=len(V); 
        for a in P: V.append([at-(a[0]+2.30),a[1],a[2]]); M.append([-n[0],n[1],n[2]])
        U.extend(u); T.extend([(b,b+i+1,b+i) for i in range(1,len(P)-1)])                 # seen from the other side: turned round
    def part(P,u,y,s):                                                    # what of it lies above (s 1) or below (s -1) y
        A_,B_=[],[]
        for i in range(len(P)):
            a,b,ua,ub=P[i],P[(i+1)%len(P)],u[i],u[(i+1)%len(P)]; da,db=s*(a[1]-y),s*(b[1]-y)
            if da>=0: A_.append(a); B_.append(ua)
            if (da>=0)!=(db>=0): f=da/(da-db); A_.append(a+(b-a)*f); B_.append(ua+(ub-ua)*f)
        return np.array(A_),np.array(B_)
    for j in np.flatnonzero(k):
        P=q['v'][t[j]].astype(np.float64); u=uv[t[j]].astype(np.float64); n=q['n'][t[j][0]]
        A_,a_=part(P,u,min(lo,99),-1)
        if len(A_)>2: put(A_,n,a_)
        A_,a_=part(P,u,hi,1)
        if len(A_)>2:
            A_,a_=part(A_,a_,7.30,-1)
            if len(A_)>2: A_[:,1]-=d; put(A_,n,a_)
    V=np.array(V); print('gate pier',len(T),V.min(0).round(2),V.max(0).round(2)); add('terrace',V,np.array(M),np.array(U),np.array(T))
gate()
H=np.array(N['wander']['eye']); A,B=64,32; v=[];t=[]
for j in range(B+1):
    for i in range(A+1):
        a=2*np.pi*i/A; b=np.pi*j/B-np.pi/2; v.append(H+3000*np.array([np.cos(b)*np.sin(a),np.sin(b),np.cos(b)*np.cos(a)]))
for j in range(B):
    for i in range(A): p=j*(A+1)+i; t+=[(p,p+A+1,p+1),(p+1,p+A+1,p+A+2)]
v=np.array(v); add('sky',v,np.zeros_like(v),np.zeros((len(v),2)),np.array(t))
with open(R+'out/world.bin','wb') as f:
    f.write(struct.pack('<i',len(out)))
    for name,v,n,u,t in out:
        f.write(struct.pack('<16sii',name.encode(),len(v),t.size)); f.write(v.tobytes()); f.write(n.tobytes()); f.write(u.tobytes()); f.write(t.tobytes()); print(name,len(v),len(t),v.min(0).round(1),v.max(0).round(1))
