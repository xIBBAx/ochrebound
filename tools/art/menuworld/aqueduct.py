# aqueduct.py (a part of after.py) : the bridge's far pier in its own painting, to its very corners; the long aqueduct in the Sound painting, also where the row of houses now stands before it
#   (the first Sound painting, before the houses were put in, drew it whole); the houses' roofs and the tall one's side, tiles up to the ridge
from paint import *
def push(E,m,s=6.):                                               # how far a look has to step aside so that it does not catch the outline's ink or what stands behind it
    step=np.zeros(m.shape,bool)
    for a_,s_ in((0,1),(0,-1),(1,1),(1,-1)): step|=(np.abs(np.roll(E.Z,s_,a_)-E.Z)>.02*np.minimum(E.Z,1e4)+.03)
    k=np.ones((3,3),np.uint8); ok=m&(cv2.dilate(step.astype(np.uint8),k)==0); d=cv2.GaussianBlur(cv2.distanceTransform(ok.astype(np.uint8),cv2.DIST_L2,5),(0,0),1.); gx,gy=cv2.Sobel(d,cv2.CV_32F,1,0,ksize=3),cv2.Sobel(d,cv2.CV_32F,0,1,ksize=3); g=np.maximum(np.hypot(gx,gy),1e-3); t=np.clip(s-d,0,s)*m; return gx/g*t,gy/g*t
def soft_read(E,x,y,gx,gy):                                               # one texel here takes in several points of the picture: all of them, or thin joints break up into dots
    n,m=[int(np.clip(np.ceil(np.percentile(np.hypot(*g),90)),1,6)) for g in(gx,gy)]; o=0
    for p in((np.arange(n)+.5)/n-.5):
        for r in((np.arange(m)+.5)/m-.5): o=o+E.read(x+gx[0]*p+gy[0]*r,y+gx[1]*p+gy[1]*r).astype(np.float32)
    return o/(n*m)
def lay_all(A,pg,E,ids,rim=120,carry=.6,fill=True,least=.25,where=None,sky=False):
    m=np.isin(E.I,ids); dx,dy=push(E,m); n=0
    for i in ids:
        T=Texels(pg,i); x,y,z,ok=E.at(T.X); fe=np.minimum(np.minimum(x,E.w-x),np.minimum(y,E.h-y)); ok&=fe>6
        if where is not None: ok&=where(T.X)
        if ok.mean()<.004 and not callable(fill): continue
        gx=[np.gradient(k,axis=1) for k in(x,y)]; gy=[np.gradient(k,axis=0) for k in(x,y)]; fine=np.abs(gx[0]*gy[1]-gx[1]*gy[0])/np.sqrt(np.maximum(gx[0]**2+gx[1]**2+gy[0]**2+gy[1]**2,1e-9)); w=ok*np.clip((fe-6)/rim,0,1)*np.clip((fine-least)/.2,0,1); f=soft_read(E,np.clip(x+look(dx,x,y,1),0,E.w-1),np.clip(y+look(dy,x,y,1),0,E.h-1),gx,gy); cur=A[T.sl].astype(np.float32); n+=1
        if sky:                                                          # day sky the picture shows past a slab's painted top is no part of the slab: its own paint goes on there
            b_=ok&(f[...,0]>205)&(f[...,0]-f[...,2]>18); b_=cv2.dilate(b_.astype(np.uint8),np.ones((5,5),np.uint8))>0; k_=(w>.5)&~b_
            if b_.any() and k_.mean()>.05: f=np.where(b_[...,None],pushpull(f,k_.astype(np.float32)),f)
            c_=cv2.dilate(((cur[...,0]>195)&(cur[...,0]-cur[...,2]>14)).astype(np.uint8),np.ones((5,5),np.uint8))>0
            if c_.any() and k_.mean()>.05: cur=np.where(c_[...,None],pushpull(f,k_.astype(np.float32)),cur)
        if callable(fill): c_=fill(T,f,w); cur=cur if c_ is None else c_
        elif fill or w.mean()>.985: cur=pushpull(f,(w>.6).astype(np.float32)) if (w>.6).mean()>.1 else cur
        else:                                                            # past what the painting shows, the light on the page is brought to its own, fading out with the distance
            k_=(w>.5).astype(np.float32); s_=max(.25*T.dens,3)
            if k_.mean()>.02: b=lambda c:(cv2.GaussianBlur(c*k_[...,None],(0,0),s_)+.5); r=np.clip(b(f)/b(cur),.6,1.6); r=spread(r,k_>0,s_); far_=cv2.distanceTransform((k_==0).astype(np.uint8),cv2.DIST_L2,5)/T.dens; cur=cur*(1+(r-1)*np.exp(-(far_/carry)**2)[...,None])
        w=np.where(ok,np.minimum(w,cv2.GaussianBlur((w>0).astype(np.float32),(0,0),1.)*2-1),0); w=np.clip(w,0,1)[...,None]; lay(A,T,cur*(1-w)+f*w)
    return n
import os; DBG=os.environ.get("DBG"); TILES=[None]; LAST=[None]
def tiles(T,f,w):                                                        # what no picture shows of an eave seen from its end: the sheet's tiles (.23 m wide), lying back as the painted ones do, over the same gutter board, in the light the painted part has
    k=(w>.6).astype(np.float32)
    end=abs(T.n[0])>.9 and T.P[:,1].min()>5
    if DBG: print("   t",T.n.round(1),T.P.min(0).round(2),T.P.max(0).round(2),"k %.3f"%k.mean(),int(k.sum()),LAST[0] is None)
    if not end or (k.mean()<.05 and LAST[0] is None): return pushpull(f,k) if k.sum()>60 else None
    if TILES[0] is None: TILES[0]=cv2.imread(R+'up/sheet_tile.png').astype(np.float32)
    sh=TILES[0]; mp=3.2/sh.shape[0]*1.35; low=T.P[:,1].min(); h=T.X[...,1]-np.interp(T.X[...,2],*np.array(sorted({(round(float(z),3),float(T.P[np.abs(T.P[:,2]-z)<.01][:,1].min())) for z in T.P[:,2]})).T); p=look(np.pad(sh,((0,8),(0,8),(0,0)),'wrap'),((T.X[...,2]/mp)%sh.shape[1]),((-T.X[...,1]*2.4/mp)%sh.shape[0]),cv2.INTER_LINEAR); p=p*(1-.75*np.clip((.13-h)/.02,0,1))[...,None]*(1-.35*np.clip((.03-h)/.02,0,1))[...,None]
    s_=max(.3*T.dens,3)
    if k.mean()<.05: return p*LAST[0]
    b=lambda c:cv2.GaussianBlur(c*k[...,None],(0,0),s_)+.5; r=np.clip(b(f)/b(p),.5,1.5); LAST[0]=np.median(r[k>0],0); return p*spread(r,k>0,s_)
def box_of(pg,lo,hi,group,mats): return inside(pg,lo,hi,mats,group)
def run(A,pg,q):
    # the bridge: arch, ledge, belfry with its cap and rafters (not the bell); and the corner of the tall house beside it with the small roof
    own=box_of(pg,(-4.6,7.2,-11.2),(-.5,18,1.),0,('stone','plaster','tile','wood')); E=Eye('sound',pg,q,picture='out/sound.png',groups=(0,2)); print('bridge and belfry',lay_all(A,pg,E,own,fill=False,sky=True),'of',len(own))
    beside=box_of(pg,(-4.4,1.3,-.15),(4.3,12,6.4),2,('plaster','tile')); print('beside it',lay_all(A,pg,E,beside,fill=False,least=.1,sky=True,where=lambda X:(X[...,0]<-.62)&(X[...,1]>8.3)))
    pier=box_of(pg,(-3.5,-.85,-2.05),(-1.2,7.46,.0),0,('stone',)); E=Eye('pier',pg,q,picture='up/pier.png',groups=(0,2),wh=(3072,2048)); print('pier',lay_all(A,pg,E,pier,fill=False,where=lambda X:X[...,1]<7.335),'of',len(pier))
    long=box_of(pg,(-125,3,6.0),(-13,30,11),0,('stone','plaster')); E=Eye('sound',pg,q,picture='up/sound_first.png',groups=(0,)); print('long aqueduct',lay_all(A,pg,E,long,fill=False,carry=1.5),'of',len(long))
    roofs=box_of(pg,(-70,5,.05),(-4.05,10,6.4),2,('tile',)); side=[i for i in box_of(pg,(-70,-1.1,.25),(-4.05,10,6.1),2,('plaster',)) if abs(pg.n[pg.order[pg.st[i]]][0])>.9]
    roofs=sorted(roofs,key=lambda i:float(pg.v[pg.order[pg.st[i]:pg.st[i+1]]][:,2].mean()))            # from the front to the back: what no picture shows takes its light from the piece before it
    # each from the picture that draws it whole; what no picture shows of a tile roof goes on in its own colours
    E=Eye('west',pg,q,picture='up/west.png',groups=(0,2),wh=(3072,2048)); print('roofs, far view',lay_all(A,pg,E,roofs+side,least=.03,fill=tiles)); E=Eye('sound',pg,q,picture='out/sound.png',groups=(0,2)); print('roofs, near view',lay_all(A,pg,E,roofs+side,fill=False,carry=9.,least=.03))
