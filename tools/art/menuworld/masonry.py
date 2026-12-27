# masonry.py (after.py) : the loggia's worked stone and plaster where no painting ever drew it: the third pier's capital as one plastered block with inked, worn edges, a dark underside and its shade on the pier;
#   the window's second column to its edges from the Story painting (blender/traced.json) and the wall, beams and pier behind it clean
from paint import *
BL=(5.56,6.13,4.37,4.55,-8.41,-7.79); PIER=(5.62,6.07,-8.35,-7.85)
_N={}
def noise(X,f,seed=0):                                                    # a soft, even wander in space, 0..1: the hand that drew the line
    if seed not in _N: _N[seed]=np.random.default_rng(seed).random((24,24,24)).astype(np.float32)
    n=_N[seed]; q=X*f; i=np.floor(q).astype(int); t=q-i; t=t*t*(3-2*t); o=0
    for a in(0,1):
        for b in(0,1):
            for c in(0,1): o=o+n[(i[...,0]+a)%24,(i[...,1]+b)%24,(i[...,2]+c)%24]*np.where(a,t[...,0],1-t[...,0])*np.where(b,t[...,1],1-t[...,1])*np.where(c,t[...,2],1-t[...,2])
    return o
def edges(X,n,c,box):                                                     # a block's rim: worn light just inside, inked on the arris itself, by a hand that wavers
    k=[a for a in range(3) if a!=int(np.abs(n).argmax())]; d=np.min([np.minimum(X[...,a]-box[2*a],box[2*a+1]-X[...,a]) for a in k],0); d=np.maximum(d+(noise(X,24,1)-.5)*.009+(noise(X,85,2)-.5)*.004,0)
    c=c*(1+.06*np.exp(-((d-.011)/.007)**2))[...,None]; return c*(1-np.float32([.74,.70,.62])*((.55+.45*noise(X,13,6))*np.exp(-(d/.0034)**2))[...,None])
def med(A,pg,ax,val,lo,hi):                                               # the light on a face: the colour in the middle of what is drawn there
    o=[]
    for i in range(pg.isl.max()+1):
        if pg.tg[i]!=0 or pg.st[i+1]-pg.st[i]<3: continue
        a,b=bounds(pg,i)
        if abs(a[ax]-val)<.004 and abs(b[ax]-val)<.004 and (b>np.array(lo)).all() and (a<np.array(hi)).all(): T=Texels(pg,i,0); m=((T.X>np.array(lo)-1e-3)&(T.X<np.array(hi)+1e-3)).all(-1); o.append(A[T.sl][m].reshape(-1,3))
    return np.median(np.concatenate(o),0).astype(np.float32) if o and sum(map(len,o)) else None
def arch(A,pg,x0,x1,keep):                                                # one arch of the loggia, its under side and the room's wall over it, without the beams and black strokes a soft still left there; west of `keep` the Films painting drew it
    S=[]
    for i in range(pg.isl.max()+1):
        if pg.tg[i]!=0 or pg.st[i+1]-pg.st[i]<3 or pg.ms[pg.tm[i]]!='plaster': continue
        a,b=bounds(pg,i)
        if a[0]>x0-.005 and b[0]<x1+.005 and a[1]>4.54 and b[1]<6.05 and a[2]>-8.36 and b[2]<-7.84 and np.ptp([a[2],b[2]])>.3 and abs(pg.n[pg.order[pg.st[i]]][2])<.3: S.append((a[0],i,a,b))
    S.sort(); at=0.; L=[]; line=[]
    for x,i,a,b in S:                                                     # unrolled: how far along the curve
        up=pg.n[pg.order[pg.st[i]]][0]>0; p=(a[0],a[1] if up else b[1]); r=(b[0],b[1] if up else a[1]); l=np.hypot(r[0]-p[0],r[1]-p[1]); L.append((i,at,l,p,r)); line+=[p,r]; at+=l
    T_=[Texels(pg,i,2) for i,*_ in L]; m=np.array([np.median(A[T.sl].reshape(-1,3),0) for T in T_]); xs=np.array([(p[0]+r[0])/2 for _,_,_,p,r in L]); k=np.array([1.]*len(L)); k[(xs>keep+.35)&(xs<x1-.70)]=.05; lum=[np.poly1d(np.polyfit(xs,m[:,c],3,w=k)) for c in range(3)]
    for (i,a_,l,p,r),T in zip(L,T_):
        X=T.X; u=a_+np.hypot(X[...,0]-p[0],X[...,1]-p[1]); w=np.clip((X[...,0]-keep)/.25,0,1)[...,None]; c=np.stack([f(X[...,0]) for f in lum],-1)+tone(sheets.plaster(np.stack([u,X[...,2]*0+X[...,2],X[...,2]],-1),(0,0,1),T.dens,(.7,.2)),.12*T.dens); d=np.minimum(X[...,2]+8.35,-7.85-X[...,2]); d=np.maximum(d+(noise(X,24,1)-.5)*.010,0); c=c*(1-np.float32([.6,.55,.5])*np.exp(-(d/.006)**2)[...,None]); lay(A,T,A[T.sl]*(1-w)+c*w)
    pm=500; P=Plane(pg,2,-8.35,x0,x1+.45,4.55,7.4,pm,tol=.004); e=P.read(A); y,x=P.B,P.A; g=np.zeros((P.h,P.w),np.uint8); cv2.polylines(g,[np.round((np.array(line)-[x0,7.4])*[pm,-pm]).astype(np.int32)],False,1,1); d=cv2.distanceTransform(1-g,cv2.DIST_L2,5)/pm; X=np.stack([x,y,np.full_like(x,-8.35)],-1)
    bright=e[...,2]>172; know=P.on&(y<5.62)&bright; L_=spread(cv2.medianBlur(e.clip(0,255).astype(np.uint8),21).astype(np.float32),cv2.erode(know.astype(np.uint8),np.ones((9,9),np.uint8))>0,70); L_=L_*(1-.42*np.exp(-np.maximum(6.45-y,0)/.22))[...,None]*np.where(y>6.45,.8,1)[...,None]
    c=L_+tone(sheets.plaster(X,(0,0,1),pm,(3.1,.6)),.14*pm)*1.05; dn=np.maximum(d+(noise(X,24,1)-.5)*.010,0); c=c*(1+.10*np.exp(-((dn-.022)/.014)**2))[...,None]*(1-np.float32([.66,.62,.55])*np.exp(-(dn/.0065)**2)[...,None])
    st=lambda t:(lambda k:k*k*(3-2*k))(np.clip(t,0,1)); w=st((x-keep)/.25)*np.maximum(np.maximum(st((y-np.where(x<x1,4.98,5.22))/.12),st((.09-d)/.04)*(x<x1)),st((5.50-np.abs(x-0))/9)*0); P.write(A,c.astype(np.float32),w.astype(np.float32)); print('arch',x0,x1,len(S),'pieces of its under side')
def run(A,pg,q):
    # the capital
    side={(0,1):med(A,pg,0,6.07,(6.,3.5,-8.3),(6.2,4.2,-7.9)),(2,-1):med(A,pg,2,-8.35,(5.65,3.5,-8.4),(6.05,4.2,-8.3)),(2,1):med(A,pg,2,-7.85,(5.65,3.5,-7.9),(6.05,4.2,-7.8)),(0,-1):med(A,pg,0,5.62,(5.6,3.5,-8.3),(5.7,4.2,-7.9))}; ref=next(v for v in side.values() if v is not None); print('light on the pier',{k:None if v is None else v.round().tolist() for k,v in side.items()})
    pm=1400; E_=Plane(pg,0,6.07,-8.35,-7.85,2.70,4.37,pm); Ee=E_.read(A); F_=Plane(pg,2,-8.35,5.62,6.07,3.26,4.37,pm,tol=.004); Fe=F_.read(A)
    def drawn(P,e,al,a0,y0,up,base):                                      # a strip of the pier's own drawn plaster turned on its side: al runs up the pier, up across it
        c=look(e,((a0+up-P.a0)*pm-.5).astype(np.float32),((P.b1-(y0+al))*pm-.5).astype(np.float32)); return c*(base/np.median(e[int((P.b1-y0-.6)*pm):int((P.b1-y0)*pm),int((a0-P.a0)*pm):int((a0-P.a0+.18)*pm)].reshape(-1,3),0))
    for i in inside(pg,(BL[0],BL[2],BL[4]),(BL[1],BL[3],BL[5])):
        T=Texels(pg,i); X=T.X; ax=int(np.abs(T.n).argmax()); at=X[...,ax].mean(); h=np.clip(X[...,1]-BL[2],0,.18)
        if ax==1:
            low=at<4.4; c=ref*(np.float32([.50,.52,.58]) if low else 1.06)+tone(sheets.plaster(X,T.n,T.dens,(.3,.9)),.10*T.dens)*.7
            if low: g=np.maximum(np.maximum(PIER[0]-X[...,0],X[...,0]-PIER[1]),np.maximum(PIER[2]-X[...,2],X[...,2]-PIER[3])); c=c*(1-.45*np.exp(-np.maximum(g,0)/.018))[...,None]
        else:
            east=at>(BL[2*ax]+BL[2*ax+1])/2; b=side.get((ax,1 if east else -1)); b=ref if b is None else b; l=np.clip(X[...,2]-BL[4] if ax==0 else X[...,0]-BL[0],0,.62)
            c=drawn(E_,Ee,l,-8.29,3.55,h,b*1.05) if (ax==0 and east) else drawn(F_,Fe,np.clip(l,0,.58),5.80,3.50,h,b*1.05) if (ax==2 and not east) else drawn(E_,Ee,l,-8.10,3.36,h,b*1.05); c=c*(.90+.16*h/.18)[...,None]
        lay(A,T,edges(X,T.n,c,BL))
    # the pier just under it, and its foot by the street: the shade that belongs to the block, no drawing of some other moulding, no violet wedge
    for P,e,ax in((E_,Ee,0),(F_,Fe,2)):
        y=P.B; bad=y>4.315
        if ax==0: bad=bad|((P.A>-7.882-(3.32-y)*.28)&(y<3.33)&(y>3.05))
        X=np.stack([np.full_like(y,6.07),y,P.A] if ax==0 else [P.A,y,np.full_like(y,-8.35)],-1); know=~cv2.dilate(bad.astype(np.uint8),np.ones((21,21),np.uint8)).astype(bool)&((y>3.06) if ax==0 else True); L_=spread(cv2.medianBlur(e.clip(0,255).astype(np.uint8),31).astype(np.float32),know,40); w=np.clip(cv2.GaussianBlur(bad.astype(np.float32),(0,0),16)*1.6-.3,0,1)*(y>3.04)
        new=tone(sheets.plaster(X,(1,0,0) if ax==0 else (0,0,1),pm,(2.2,1.3)),.10*pm)*.9+L_; c=e*(1-w[...,None])+new*w[...,None]; c=c*(1-.50*np.exp(-np.maximum(4.37-y,0)/.030))[...,None]; P.write(A,c.astype(np.float32),np.clip(np.maximum(w*1.5,np.exp(-np.maximum(4.37-y,0)/.04)*3),0,1).astype(np.float32)*(y>3.05))
    for i in range(pg.isl.max()+1):                                       # over it: where the pier stands on the block
        if pg.tg[i]!=0 or pg.st[i+1]-pg.st[i]<3 or pg.ms[pg.tm[i]]!='plaster': continue
        a,b=bounds(pg,i)
        if a[0]<5.55 or b[0]>6.14 or a[2]<-8.36 or b[2]>-7.84 or abs(a[1]-4.55)>.01 or b[1]-a[1]<.1: continue
        T=Texels(pg,i,2); y=T.X[...,1]; bad=y<4.78                         # (dark smudges stood at 4.65 to 4.76, left there by a capital painted higher than ours)
        if bad.all(): continue
        cur=A[T.sl].astype(np.float32); own=(y>4.80).mean()>.2; L_=spread(cur,y>4.80,max(.05*T.dens,3)) if own else cur; w=(np.clip((4.82-y)/.06,0,1)*own)[...,None]      # (a piece that ends at 4.78 has no clean paint of its own above the smudges, and never had smudges: only the shade at its foot)
        c=cur*(1-w)+(tone(sheets.plaster(T.X,T.n,T.dens,(2.2,1.3)),.10*T.dens)*.9+L_)*w; lay(A,T,c*(1-.45*np.exp(-np.maximum(y-4.55,0)/.012))[...,None])
    arch(A,pg,2.92,5.62,3.40)
    # the window's second column
    ids=[sorted(inside(pg,(10.84,3.04,-8.45),(11.28,4.80,-7.90),('stone',)))]; E,N,own,L,far=seen_by('story',pg,q,ids); things(A,pg,E,L,ids,('stone',)); behind(A,pg,E,N,own,far,ids,(9.3,2.9,-16.5),(12.3,7.5,-7.8))
