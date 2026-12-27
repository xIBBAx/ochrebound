# cullst.py : of the standing street, what no eye of the menu can ever see. Every triangle is looked for from every place along the street, along all twenty ways, at the share w of standing that the turn has there
#   -> street/seen_<stretch>.npy (one bool for each triangle, parts in their own order); NP=8 processes
import sys,os,time,pickle; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street','/mnt/d/ochrebound-handoff/menu360/tools/way','/mnt/d/ochrebound-handoff/menu360/tools']
import numpy as np,cv2,multiprocessing as mp
from embreex import rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh
R='/mnt/d/ochrebound-handoff/menu360/'; NAMES=('paper','garden','works','bakery','well','stairs','wall'); PPU=219.2941; HUB=7.42; END=47.74
BENDS={('Wander','Story'):(-.5,0,1.),('Story','Options'):(-.7,0,1.2),('Story','Films'):(-.5,0,.8),('Sound','Films'):(2.2,0,0),('Wander','Sound'):(.5,0,.6),('Options','Sound'):(.8,0,.4)}
ss_=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x,float)-a)/(b-a),0,1))
STAND=(.10,.75)                                                                # the share of the turn over which the street stands up (MenuStreet)
def grid(n,inset=.04):
    b=[((i+1/3)/n,(j+1/3)/n) for i in range(n) for j in range(n-i)]; b=np.array([(1-u-v,u,v) for u,v in b]); return b/b.sum(1,keepdims=True)
def opaque(pic,q,tri):
    """is the paint whole all over each triangle (q: its corners in the picture's pixels)"""
    a=cv2.erode(pic[...,3],np.ones((3,3),np.uint8)); h,w=a.shape; c=q[tri]; u,v=c[:,1]-c[:,0],c[:,2]-c[:,0]; e=np.abs(u[:,0]*v[:,1]-u[:,1]*v[:,0])/2; ok=np.ones(len(tri),bool)
    for lo,hi,n in((0,60,4),(60,900,9),(900,1e12,34)):
        k=np.flatnonzero((e>=lo)&(e<hi))
        for s in range(0,len(k),20000): z=k[s:s+20000]; p=(grid(n)@c[z]); x=np.clip(p[...,0].astype(int),0,w-1); y=np.clip(p[...,1].astype(int),0,h-1); ok[z]&=(a[y,x]>=255).all(1); p=c[z]; x=np.clip(p[...,0].astype(int),0,w-1); y=np.clip(p[...,1].astype(int),0,h-1); ok[z]&=(pic[y,x,3]>=250).all(1)
    return ok
def load(names=NAMES):
    row=np.load('/tmp/w/street_bare.npy',mmap_mode='r') if os.path.exists('/tmp/w/street_bare.npy') else cv2.imread(R+'street/bare.png',-1); G=[]
    for n in names:
        M=pickle.load(open(R+f'street/made_{n}.pkl','rb'))['M']; V=[];O=[];T=[];F=[];P=[];at=0; al={}
        for j,p in enumerate(M.parts):
            v=p['v']; V.append(np.c_[v[:,0],v[:,1],np.zeros(len(v))]); O.append(np.c_[p['dx'],p['dy'],v[:,2]]); t=np.asarray(p['t'],int); live=p['i']<0; fade=p['sh'][0]<0
            if live: x0,y0=np.maximum(np.floor(p['p'].min(0)).astype(int)-3,0); x1,y1=np.ceil(p['p'].max(0)).astype(int)+4; op=opaque(np.asarray(row[y0:y1,x0:x1]),p['p']-[x0,y0],t)
            else: pic,k=M.items[p['i']]; op=opaque(pic,p['p']*np.asarray(k),t)
            T.append(t+at); at+=len(v); F.append(np.c_[np.full(len(t),j),np.full(len(t),live),np.full(len(t),fade),np.full(len(t),p['k']>0),np.full(len(t),bool(p.get('night'))),op])
        G.append(dict(n=n,M=M,V=np.concatenate(V),O=np.concatenate(O),T=np.concatenate(T),F=np.concatenate(F).astype(int)))
    return G
def eyes(step=.05):
    """(x from the hub, y, z, w) along the twenty ways, and the four views at rest: as few as stand for all"""
    import poses,ways_table as W
    N=W.N; B={(N.index(a),N.index(b)):(*v,0,0) for (a,b),v in BENDS.items()}; B.update({(j,i):v for (i,j),v in list(B.items())}); L=[]
    for i in range(5):
        for j in range(5):
            if i!=j:
                for q,(t,e,l) in enumerate(poses.weights(i,j)):
                    if q%int(step*1000)==0: x,a=poses.at(e,l,B); L.append((x[0]-HUB,x[1],x[2],float(ss_(*STAND,1-l[0]))))
    L=np.array(L); L=L[L[:,3]>.02]; k=[int(np.argmax(L[:,3]))]; q=L*[1,1,1,1.2]; d=np.linalg.norm(q-q[k[0]],axis=1)
    while d.max()>.42 and len(k)<60: i=int(np.argmax(d)); k.append(i); d=np.minimum(d,np.linalg.norm(q-q[i],axis=1))
    return L[k]
def work(a):
    k,wi,places,eye=a; global SC,PT,OW,SEEN,X
    for al in places:
        E=np.array([eye[0]+HUB+al,eye[1],eye[2]]); s=np.frombuffer(SEEN,np.uint8); z=np.flatnonzero(s[OW]==0)
        for c in range(0,len(z),400000):
            q=z[c:c+400000]; d=PT[wi][q].astype(np.float64)-E; l=np.linalg.norm(d,axis=1); r=SC[wi].run(np.repeat(E[None],len(q),0).astype(np.float32),(d/l[:,None]).astype(np.float32),dists=(l-.007).astype(np.float32),query='OCCLUDED'); s[OW[q[r<0]]]=1
    return k
if __name__=='__main__':
    t0=time.time(); G=load(); print('read %.0f s'%(time.time()-t0),{g['n']:len(g['T']) for g in G}); Ey=eyes(); LV=np.array([.25,.5,.75,1.]); lv=np.abs(Ey[:,3:4]-LV).argmin(1); print(len(Ey),'eyes for each place; w',np.bincount(lv)); of=np.cumsum([0]+[len(g['T']) for g in G]); vo=np.cumsum([0]+[len(g['V']) for g in G]); V=np.concatenate([g['V'] for g in G]); O=np.concatenate([g['O'] for g in G]); T=np.concatenate([g['T']+a for g,a in zip(G,vo)]); F=np.concatenate([g['F'] for g in G]); n=len(T)
    c=(V+O)[T]; ar=np.linalg.norm(np.cross(c[:,1]-c[:,0],c[:,2]-c[:,0]),axis=1)/2*PPU**2; pts=[];own=[]
    for lo,hi,b in((0,12,np.array([[1/3]*3])),(12,60,np.array([[1/3]*3,[.8,.1,.1],[.1,.8,.1],[.1,.1,.8]])),(60,1500,np.array([[1/3]*3,[.86,.07,.07],[.07,.86,.07],[.07,.07,.86],[.48,.48,.04],[.04,.48,.48],[.48,.04,.48]])),(1500,15000,grid(6)),(15000,1e12,grid(16))):
        k=np.flatnonzero((ar>=lo)&(ar<hi)); own.append(np.repeat(k,len(b))); pts.append((k,b))
    OW=np.concatenate(own).astype(np.int32); block=(F[:,2]==0)&(F[:,3]==0)&(F[:,4]==0)&(F[:,5]==1); SC=[];PT=[]
    for w in LV: X=V+O*w; s=rs.EmbreeScene(robust=True); TriangleMesh(s,X[T[block]].astype(np.float32)); s.run(np.zeros((1,3),np.float32),np.ones((1,3),np.float32)); SC.append(s); PT.append(np.concatenate([(b@X[T[k]]).reshape(-1,3) for k,b in pts]).astype(np.float32))
    print('%d triangles, %d of them hide, %d points; %.0f s'%(n,block.sum(),len(OW),time.time()-t0)); SEEN=mp.RawArray('B',n); s=np.frombuffer(SEEN,np.uint8); s[(F[:,2]==1)|(F[:,4]==1)]=1       # what fades and what is there by night only stays
    A=np.arange(0,END+1.9,2.); A[-1]=END; IN=[(-3.73,3.94,-11.34),(-4.13,4.0,-11.43),(-2.23,3.96,-10.42),(-.61,3.98,-9.16)]; jobs=[(900+i,3,[9.675],e) for i,e in enumerate(IN)]+[(i,int(lv[i]),A[o::4],Ey[i]) for o in(0,2,1,3) for i in np.random.default_rng(1).permutation(len(Ey))]; np_=int(os.environ.get('NP','8'))
    with mp.get_context('fork').Pool(np_) as P:
        for j,_ in enumerate(P.imap_unordered(work,jobs)):
            if j%30==29 or j==len(jobs)-1: print('  %d of %d: %.1f %% seen, %.0f s'%(j+1,len(jobs),100*s.mean(),time.time()-t0),flush=True)
    s=s.astype(bool)
    # a neighbour of something seen, if it is of any size, may show between two of its points
    for g,a,b in zip(G,of,of[1:]):
        t=g['T']; z=s[a:b]; big=ar[a:b]>60; e=np.sort(np.concatenate([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]]),1); key=e[:,0].astype(np.int64)*len(g['V'])+e[:,1]; o=np.argsort(key,kind='stable'); same=key[o][1:]==key[o][:-1]; i,j=o[1:][same]%len(t),o[:-1][same]%len(t); add=np.zeros(len(t),bool); add[i]|=z[j]; add[j]|=z[i]; r=z|(add&big); np.save(R+f'street/seen_{g["n"]}.npy',r); f=g['F']; q=lambda m:'%d of %d'%((r&m).sum(),m.sum()); print(g['n'],'kept',q(np.ones(len(t),bool)),'| live',q(f[:,1]==1),'| leaves',q(f[:,3]==1),'| pieces',q((f[:,1]==0)&(f[:,3]==0)),'| neighbours',int((r&~z).sum()))
    print('done %.0f s'%(time.time()-t0))
