# paint.py : what the parts of after.py share: a painting laid on the things it shows, to their very edges, and the room behind those things made clean
from eye import *
import sheets,floor as terracotta
KIND=('wood','brass','dark')
def tone(sh,s): return sh-cv2.GaussianBlur(sh,(0,0),max(s,1.5))
def spread(c,k,s):                                                        # the light: what is known, softly, carried on into what is not
    k=k.astype(np.float32); a=cv2.GaussianBlur(k,(0,0),s); b=cv2.GaussianBlur(c*k[...,None],(0,0),s)/np.maximum(a,1e-4)[...,None]; return cv2.GaussianBlur(pushpull(b,np.clip(a*3,0,1)*(a>.02)),(0,0),s)
def rimgap(T):                                                            # metres to the piece's own edge: the painter inks every edge
    m=np.zeros(T.X.shape[:2],np.uint8); h=cv2.convexHull((T.U-[T.sl[1].start,T.sl[0].start]).astype(np.float32)); cv2.fillConvexPoly(m,np.round(h*16).astype(np.int32),1,cv2.LINE_8,4); return cv2.distanceTransform(np.pad(m,1),cv2.DIST_L2,5)[1:-1,1:-1]/T.dens
def seen_by(name,pg,q,ids):                                                # the painting with the things in place, and the same place without them
    own=np.zeros(pg.isl.max()+2,np.uint8); E=Eye(name,pg,q); t=q['tri']
    for k,I in enumerate(ids): own[I]=k+1
    k=own[pg.isl[t[:,0]]]==0; N=Eye(name,pg,{**q,'tri':t[k],'group':q['group'][k]},picture=False); L=own[E.I]; L[E.I<0]=0; return E,N,own,L,cv2.distanceTransform((L==0).astype(np.uint8),cv2.DIST_L2,5)
def things(A,pg,E,L,ids,KIND=KIND):
    step=np.zeros(L.shape,bool)
    for a_,s_ in((0,1),(0,-1),(1,1),(1,-1)): step|=np.roll(E.Z,s_,a_)-E.Z>.03
    dx=np.zeros(L.shape,np.float32); dy=dx.copy(); m=L>0; d=cv2.GaussianBlur(cv2.distanceTransform((m&~step).astype(np.uint8),cv2.DIST_L2,5),(0,0),1.2); gx,gy=cv2.Sobel(d,cv2.CV_32F,1,0,ksize=3),cv2.Sobel(d,cv2.CV_32F,0,1,ksize=3); g=np.maximum(np.hypot(gx,gy),1e-3); s=np.clip(4-d,0,4)*m; dx=gx/g*s; dy=gy/g*s
    body={}
    for k,I in enumerate(ids):
        for m_ in KIND:
            J=[i for i in I if pg.ms[pg.tm[i]]==m_]; c=np.isin(E.I,J) if J else None
            if J and c.any(): body[(k,m_)]=np.median(E.im[c][::20],0)
        print('thing',k,len(I),'pieces')
    for k,I in enumerate(ids):
        for i in I:
            T=Texels(pg,i); x,y,z,ok=E.at(T.X); f=E.read(x+look(dx,x,y,1),y+look(dy,x,y,1)); w=ok.astype(np.float32); m_=pg.ms[pg.tm[i]]; col=body.get((k,m_),np.float32([40,55,80]))
            if w.mean()>.985: lay(A,T,f); continue
            if m_=='wood':                                                # what was not painted: the same board runs on
                e=T.P-T.P.mean(0); a=np.linalg.svd(e,full_matrices=False)[2][0]; a=np.eye(3)[np.abs(a).argmax()] if np.abs(a).max()>.9 else a; b=np.cross(T.n,a); b/=np.linalg.norm(b); o=T.P@b; sh=sheets.wood(T.X@a,T.X@b-o.min(),max(np.ptp(o),.05),T.dens,(0,2,4)[i%3],(i*.37)%2.); new=tone(sh,.05*T.dens)*.8; ink=(1-.62*np.exp(-(rimgap(T)/.0045)**2))[...,None]
            else: new=np.zeros_like(f); ink=1.
            if w.mean()>.02:
                light=spread(f,cv2.erode(w,np.ones((3,3),np.uint8))>0,max(.02*T.dens,1.5)) if w.mean()>.1 else pushpull(f,w); r=cv2.GaussianBlur(w,(0,0),2); r=np.where(ok,np.clip(r*2-1,0,1),0)[...,None] if m_=='wood' else w[...,None]; lay(A,T,f*r+(light+new)*ink*(1-r) if m_=='wood' else pushpull(f,w))
            else: lay(A,T,(col*(.62 if abs(T.n[1])<.7 else .8)+new)*ink)
def behind(A,pg,E,N,own,far,ids,lo,hi,floor=False,soft=()):                       # lo, hi: only faces that reach into this box
    G=np.zeros((1000,1200),np.uint8)         # where they stand on the floor, 250 texels a metre from (1.5, -13)
    for I in ids[:2]:
        for i in I:
            P=pg.v[pg.order[pg.st[i]:pg.st[i+1]]]; P=P[P[:,1]<2.16]
            if len(P)>=2: cv2.polylines(G,[np.round((P[[P[:,0].argmin(),P[:,0].argmax()]][:,[0,2]]-[1.5,-13.5])*250).astype(np.int32)],False,1,3)
    gap=cv2.distanceTransform(1-G,cv2.DIST_L2,5)/250.
    for i in range(pg.isl.max()+1):
        if own[i] or pg.tg[i]!=0 or pg.st[i+1]-pg.st[i]<3: continue
        a,b=bounds(pg,i); m_=pg.ms[pg.tm[i]]; flat=abs(a[1]-2.15)<.02 and abs(b[1]-2.15)<.02
        if (b<np.array(lo)).any() or (a>np.array(hi)).any(): continue
        T=Texels(pg,i,2); x,y,z,ok=N.at(T.X); fd=look(far,x,y,1); hid=ok&(fd<=11); X=T.X; under=np.zeros_like(hid)
        if flat and floor: under=((X[...,0]>4.45)&(X[...,0]<5.22)&(X[...,2]>-12.2)&(X[...,2]<-11.15)|(look(gap,(X[...,0]-1.5)*250,(X[...,2]+13.5)*250,1)<.06)&(X[...,0]>4.2))&~(ok&(fd>11)); hid=hid&(X[...,0]<5.52)|under
        clear=ok&(fd>11)&(x>40)&(x<E.w-40)&(y>40)&(y<E.h-40)
        if hid.sum()<12 and clear.mean()<.02: continue
        # the painting itself, wherever it drew the face with at least half the page's own fineness (stills taken in between lie over it, soft, on beams and wall); fading out towards its frame
        gx=[np.gradient(k,axis=1) for k in(x,y)]; gy=[np.gradient(k,axis=0) for k in(x,y)]; fine=np.abs(gx[0]*gy[1]-gx[1]*gy[0])/np.sqrt(np.maximum(gx[0]**2+gx[1]**2+gy[0]**2+gy[1]**2,1e-9)); fe=np.minimum(np.minimum(x,E.w-x),np.minimum(y,E.h-y)); wf=clear*np.clip((fe-40)/160,0,1)*np.clip((fine-.3)/.25,0,1); wf=np.minimum(wf,cv2.GaussianBlur((ok&(z>0)).astype(np.float32),(0,0),1.5)); wf=wf*sheets.painted(X) if flat and floor else wf      # the floor changes over from tile to tile, never inside one
        cur=A[T.sl].astype(np.float32); f=E.read(np.clip(x,0,E.w-1),np.clip(y,0,E.h-1)); 
        for a_,b_ in soft: hid|=((X>np.array(a_))&(X<np.array(b_))).all(-1)&~clear
        if wf.mean()>.02 and (wf>.9).any() and (~clear&~hid).mean()>.02 and not flat:      # past the painting's frame the other picture's light is brought to it, fading out over half a metre
            g_=max(.09*T.dens,3); leaf_=cv2.dilate(((f[...,0]<.52*f[...,1])&(f[...,1]>.72*f[...,2])).astype(np.uint8),np.ones((9,9),np.uint8))>0; k_=((wf>.5)&~leaf_).astype(np.float32); k_=k_ if k_.mean()>.01 else (wf>.5).astype(np.float32); r_=np.clip((cv2.GaussianBlur(f*k_[...,None],(0,0),g_)+.5)/(cv2.GaussianBlur(cur*k_[...,None],(0,0),g_)+.5),.55,1.7); r_=spread(r_,k_>0,g_); far_=cv2.distanceTransform((k_==0).astype(np.uint8),cv2.DIST_L2,5)/T.dens; cur=cur*(1+(r_-1)*np.exp(-(far_/.45)**2)[...,None])
        src=cur*(1-wf[...,None])+f*wf[...,None]; A[T.sl]=np.clip(src+.5,0,255).astype(np.uint8); know=clear|(~hid&~ok) if flat and floor else clear
        if hid.sum()<12: continue
        if know.mean()<.01: know=~hid
        if know.mean()<.01: continue
        light=spread(np.where(clear[...,None],f,cur),cv2.erode(know.astype(np.uint8),np.ones((5,5),np.uint8))>0 if know.mean()>.1 else know,max(.10*T.dens,3))
        if flat and floor: r_,_=terracotta.ink(X,T.dens); r_=r_[...,::-1].astype(np.float32); new=light*r_/np.maximum(cv2.GaussianBlur(r_,(0,0),max(.35*T.dens,1.5)),.2); d=look(gap,(X[...,0]-1.5)*250,(X[...,2]+13.5)*250,1); new=new*(1-.45*np.exp(-d/.02))[...,None]
        elif m_ in('wood',):
            e=T.P-T.P.mean(0); a_=np.eye(3)[np.ptp(T.P,0).argmax()]; b_=np.cross(T.n,a_); o=T.P@b_; new=tone(sheets.wood(X@a_,X@b_-o.min(),max(np.ptp(o),.05),T.dens,1+2*(i%3),(i*.61)%2.),.05*T.dens)+light
        else: new=tone(sheets.plaster(X,T.n,T.dens,(1.7,.4)),.25*T.dens)*.8+light
        w=cv2.GaussianBlur(cv2.dilate(hid.astype(np.uint8),np.ones((3,3),np.uint8)).astype(np.float32),(0,0),2.2); w=np.where(hid,np.maximum(w,.0)*1.,w)[...,None]; w=np.clip(w*1.6-.3,0,1); lay(A,T,src*(1-w)+new*w)
        print('behind',i,m_,'%.1f%%'%(100*hid.mean()),a.round(2),b.round(2))
