# things.py (after.py) : the book, the compass and the ink pot on the middle sill, painted to their very edges from the Options painting they were fitted to
#   (blender/things.json), and clean stone round and behind them: along every outline the engine shows the page, not the painting.
from eye import *
import sills_sheet as sheets
BOX=((6.35,3.045,-8.60),(8.10,3.20,-7.85)); KIND=('paper','wood','brass','ink')
def run(A,pg,q):
    E=Eye('options',pg,q,box=((5.2,2.9,-9.),(9.3,4.4,-7.6))); ids=inside(pg,*BOX,KIND); cx=lambda i:sum(bounds(pg,i))[0]/2
    name={i:(1 if cx(i)<7.27 else 2) if pg.ms[pg.tm[i]]=='paper' else {'wood':3,'brass':4,'ink':5}[pg.ms[pg.tm[i]]] for i in ids}; lut=np.zeros(pg.isl.max()+2,np.uint8)
    for i,k in name.items(): lut[i]=k
    L=lut[E.I]; L[E.I<0]=0; dx=np.zeros(L.shape,np.float32); dy=dx.copy(); every=(L>0).astype(np.uint8); far=cv2.distanceTransform(1-every,cv2.DIST_L2,5)
    step=np.zeros(L.shape,bool)                                           # where one thing ends in front of another or of the stone (not where two pieces only meet)
    for a_,s_ in((0,1),(0,-1),(1,1),(1,-1)): step|=np.roll(E.Z,s_,a_)-E.Z>.006
    for k in range(1,6):                                                  # a hair inside each outline: the ink line itself, never the stone past it
        m=L==k; d=cv2.GaussianBlur(cv2.distanceTransform((m&~step).astype(np.uint8),cv2.DIST_L2,5) if not step[m].all() else m.astype(np.float32),(0,0),1.5); gx,gy=cv2.Sobel(d,cv2.CV_32F,1,0,ksize=3),cv2.Sobel(d,cv2.CV_32F,0,1,ksize=3); g=np.maximum(np.hypot(gx,gy),1e-3); s=np.clip(5-d,0,5)*m; dx+=gx/g*s; dy+=gy/g*s
    front={}                                                              # the edges of the sheets, seen from the front: what the sides that nobody painted get as well
    for i in ids:
        T=Texels(pg,i); x,y,z,ok=E.at(T.X); f=E.read(x+look(dx,x,y,1),y+look(dy,x,y,1)); w=ok.astype(np.float32); k=name[i]
        if T.n[2]<-.9 and k<4: front.setdefault(k,[]).append((T,f,w))
        if w.mean()>.02: lay(A,T,np.where(ok[...,None],f,pushpull(f,w)))
        T.ok=w.mean()>.02; name[i]=(k,T)
    body={k:np.median(np.concatenate([E.im[L==k][::50]]),0) for k in range(1,6) if (L==k).any()}
    for i in ids:
        k,T=name[i]
        if T.ok: continue
        if k<4 and abs(T.n[0])>.9 and front.get(k):                       # leaves of paper, a leather edge: they run round the corner
            F,f,w=front[k][0]; a=T.X[...,2]-T.P[:,2].min(); lo,hi=F.P[:,0].min(),F.P[:,0].max(); s=lo+.01+np.abs((a%(2*(hi-lo-.02)))-(hi-lo-.02)); M,*_=np.linalg.lstsq(np.c_[F.P[:,:2],np.ones(len(F.P))],F.U,rcond=None); u=np.stack([s,T.X[...,1],np.ones_like(s)],-1)@M; lay(A,T,look(np.where(w[...,None]>0,f,pushpull(f,w)),(u[...,0]-F.sl[1].start),(u[...,1]-F.sl[0].start)))
        else: lay(A,T,np.broadcast_to(body.get(k,np.float32([60,60,70]))*.8,T.X.shape).astype(np.float32))
    # the stone: as painted where it is clear of them; close to them and behind them our own sheet of it in the light that lies round it, and the shade where they stand on it
    foot=np.zeros((900,1900),np.uint8); FX=lambda X:((X[...,0]-6.30)*1000,(-7.75-X[...,2])*1000)
    for i in ids:
        P=Texels(pg,i).P
        if P[:,1].max()-P[:,1].min()<1e-3: u,v=FX(P); cv2.fillConvexPoly(foot,cv2.convexHull(np.round(np.c_[u,v]).astype(np.int32)),1)
    gap=cv2.distanceTransform(1-foot,cv2.DIST_L2,5)/1000.
    for i in range(pg.isl.max()+1):
        if pg.tg[i]!=0 or pg.st[i+1]-pg.st[i]<3 or pg.ms[pg.tm[i]]!='plaster': continue
        a,b=bounds(pg,i)
        if abs(a[1]-3.05)>.004 or abs(b[1]-3.05)>.004 or a[0]>8.8 or b[0]<6.05 or a[2]<-8.7 or b[2]>-7.7: continue
        T=Texels(pg,i,0); x,y,z,ok=E.at(T.X); clear=ok&(look(far,x,y,1)>9)&(x>30)&(x<E.w-30)&(y>30)&(y<E.h-30); u,v=FX(T.X); near=(look(gap,u,v,1)<.10)&~clear
        if not near.any(): continue
        own=A[T.sl].astype(np.float32); good=E.read(x,y); sh=sheets.stone(T.X,T.dens); keep=clear.astype(np.float32); low=cv2.GaussianBlur(good*keep[...,None],(0,0),.006*T.dens)/np.maximum(cv2.GaussianBlur(keep,(0,0),.006*T.dens),1e-3)[...,None]; _,lab=cv2.distanceTransformWithLabels((~clear).astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); at_=np.zeros(lab.max()+1,int); at_[lab[clear]]=np.flatnonzero(clear); light=cv2.GaussianBlur(low.reshape(-1,3)[at_[lab]],(0,0),2)      # the light on it is that of the nearest stone in sight, so a shadow's edge runs on
        base=cv2.GaussianBlur(sh,(0,0),max(.03*T.dens,2)); new=sh-base+light
        w=cv2.GaussianBlur(near.astype(np.float32),(0,0),2.5); w=np.where(clear,np.minimum(w*2,1)*w,1.)*(near|(w>.02)); d=look(gap,u,v,1); new=new*(1-.42*np.exp(-np.maximum(d,0)/.0045))[...,None]; lay(A,T,np.where(clear[...,None],good,own)*(1-w[...,None])+new*w[...,None],np.maximum(w,(near|clear).astype(np.float32)))
        print('stone',i,'behind the things %.0f%%'%(100*near.mean()))
