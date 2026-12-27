# paving.py (after lane.py) : one paving, from the west end of the lane to where the Story painting takes over. The stretch under the loggia (x 1.9 to
#   13.1) is drawn sharp and close; the pictures that showed the lane beyond it were painted from far off, each with its own stones, its own kerb and
#   its own water. Now the good stretch is laid on, eastwards and westwards, cut along the joints between its stones (never the same cut twice, puddles and
#   leaves only where they were painted), the channel runs dead straight, and only the light changes slowly on the way to the far picture's.
# in: out/_a_{col,ok}.png   out: the same two; out/_paving.jpg      --dry: only the picture
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from plane import *; from dome import pushpull
PM=190.; X0,X1,Z0,Z1=-26.,33.,-8.30,-.10; dry='--dry' in sys.argv; rng=np.random.default_rng(5)
G=lambda q,s:cv2.GaussianBlur(q,(0,0),s); ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((np.asarray(x,np.float32)-a)/(b-a),0,1))
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); pg=Page(); mid=int(pg.tg[[i for i in range(len(pg.tm)) if pg.ms[pg.tm[i]]=='stone'][0]]) if 0 else 1
P0=Plane(pg,1,-.8,X0,X1,Z0,Z1,PM,tol=.03,group=0,mats=('cob','water')); P1=Plane(pg,1,-.8,X0,X1,Z0,Z1,PM,tol=.03,group=1,mats=('cob','water'))
P0.L.sort(key=lambda s:pg.ms[pg.tm[s[0]]]!='cob'); E=P0.read(A).astype(np.float32); on=P0.on.copy(); o1=P1.read(A); m=P1.on&~on; E[m]=o1[m]; on|=P1.on; del o1; h,w=E.shape[:2]; X=X0+(np.arange(w)+.5)/PM; Z=Z1-(np.arange(h)+.5)/PM; cx=lambda x:int(round((x-X0)*PM)); cz=lambda z:int(round((Z1-z)*PM)); print('lane read, %.0f%% of it there'%(100*on.mean()))
# --- the kerbs and the water: where they run in the good stretch and in the far picture
def edges(a,b):                                                           # five lines of the channel, robust means over a..b: far kerb top/bottom, near kerb top/bottom
    s=G(E[:,cx(a):cx(b)],1.2); blue=(s[...,0]-s[...,2]).mean(1); r=np.arange(h); c=(Z<-3.3)&(Z>-4.7); return r,blue
r,bl=edges(2.5,12.5); wet=np.flatnonzero((bl>8)&(Z<-3.5)&(Z>-4.5)); print('good stretch: water from z %.3f to %.3f'%(Z[wet[0]],Z[wet[-1]]))
GOOD=dict(ft=-3.44,fb=float(Z[wet[0]]),nt=float(Z[wet[-1]]),nb=float(Z[wet[-1]])-.17); FAR=dict(ft=-2.99,fb=-3.62,nt=-4.41,nb=-4.89)
XA,XB=1.9,13.1                                                             # the good stretch
# --- the good stretch without its puddles and leaves
S0=E[:,cx(XA-.4):cx(XB+.4)].copy(); sw=S0.shape[1]; hsv=cv2.cvtColor(np.clip(S0,0,255).astype(np.uint8),cv2.COLOR_BGR2HSV); H_,S_,V_=[hsv[...,k].astype(np.float32) for k in range(3)]
kerb=(Z<GOOD['ft']+.05)&(Z>GOOD['nb']-.05); pud=(G(S0[...,0]-S0[...,2],3)>16)&(G(S0.mean(-1),3)>150)|(G(S0.mean(-1),3)>196); leaf=(S_>178)&(V_>165)&(H_>12)&(H_<28); leaf=cv2.morphologyEx(leaf.astype(np.uint8),cv2.MORPH_OPEN,np.ones((5,5)))>0
def big(m,least,grow): n,l,s,_=cv2.connectedComponentsWithStats(cv2.morphologyEx(m.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((41,41)))); return cv2.dilate(np.isin(l,1+np.flatnonzero(s[1:,4]>=least)).astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(grow,grow)))>0
odd=big(pud&~kerb[:,None],700,61)|big(leaf&~kerb[:,None],200,31); print('puddles and leaves cover %.1f%% of the good stretch'%(100*odd.mean()))
def joints(q):                                                             # 0..1: the dark line, or the moss, between two stones
    l=q.mean(-1).astype(np.float32); d=np.clip((G(l,11)-l-5)/12.,0,1); s=(q.max(-1)-q.min(-1)).astype(np.float32); return np.maximum(d,np.clip((s-62)/30.,0,1)*np.clip((150-l)/30.,0,1))
def cut(a,b,fixa,fixb):                                                    # where a and b both lie: 1 where a is to stay. The cut runs along the joints of either; across a stone it is dear
    f=lambda q:cv2.resize(q.astype(np.float32),None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA); ma=(f(fixb)<.5).astype(np.uint8)*255; mb=(f(fixa)<.5).astype(np.uint8)*255
    j=np.maximum(f(cv2.dilate(joints(a),np.ones((3,3)))),f(cv2.dilate(joints(b),np.ones((3,3))))); s=70*(1-np.clip(j*1.3,0,1)); d=f((G(a.astype(np.float32),3)-G(b.astype(np.float32),3)).mean(-1)); A_=np.dstack([128+s,128+d*.35,np.full_like(s,128)]).astype(np.float32); B_=np.dstack([128-s,128-d*.35,np.full_like(s,128)]).astype(np.float32)
    r=cv2.detail_GraphCutSeamFinder('COST_COLOR').find([A_,B_],[(0,0),(0,0)],[ma,mb]); r=[x.get() if hasattr(x,'get') else x for x in r]
    o=cv2.resize((r[0]>0).astype(np.float32),(a.shape[1],a.shape[0]),interpolation=cv2.INTER_LINEAR); return G(np.where(fixa,1,np.where(fixb,0,o)).astype(np.float32),1.4)
def feat(q): q=q.astype(np.float32); l=q.mean(-1); return np.dstack([G(joints(q),3)*170,(G(l,2)-G(l,40))*1.0,G(q[...,2]-q[...,0],6)*.8]).astype(np.float32)
def mend(I,bad,rows,reach=.55):                                            # each odd thing gives way to a piece of the same paving from elsewhere in it
    I=I.copy(); n,l,s,_=cv2.connectedComponentsWithStats((bad&rows[:,None]).astype(np.uint8)); f=.25; sm=lambda q:cv2.resize(q,None,fx=f,fy=f,interpolation=cv2.INTER_AREA)
    for i in np.argsort(-s[1:,4])+1:
        g=int(reach*PM); x0,y0,x1,y1=max(s[i,0]-g,0),s[i,1]-g,min(s[i,0]+s[i,2]+g,I.shape[1]),s[i,1]+s[i,3]+g; rr=np.flatnonzero(rows); y0,y1=max(y0,rr[0]),min(y1,rr[-1]+1); hole=l[y0:y1,x0:x1]==i; keep=~cv2.dilate(hole.astype(np.uint8),np.ones((9,9)))>0; band=I[rr[0]:rr[-1]+1]; q=sm(feat(band)); t=sm(feat(I[y0:y1,x0:x1])); mk=(sm((~hole).astype(np.float32))>.98).astype(np.float32); d=cv2.distanceTransform((mk<.5).astype(np.uint8)^1,cv2.DIST_L2,3)
        e=cv2.matchTemplate(q,t,cv2.TM_SQDIFF,mask=np.repeat(mk[...,None],3,2)); bb=sm(((bad)[rr[0]:rr[-1]+1]).astype(np.float32)); cost=cv2.matchTemplate(bb,sm(hole.astype(np.float32)),cv2.TM_CCORR); hh=cv2.matchTemplate(bb,np.ones(t.shape[:2],np.float32),cv2.TM_CCORR); e=e/mk.sum()+cost*2000+hh*4.; oy,ox=np.unravel_index(int(e.argmin()),e.shape); oy=int(oy/f)+rr[0]; ox=int(ox/f); oy=min(oy,rr[-1]+1-(y1-y0)); ox=min(ox,I.shape[1]-(x1-x0)); b=I[oy:oy+y1-y0,ox:ox+x1-x0].astype(np.float32); a=I[y0:y1,x0:x1].astype(np.float32); w_=(~hole).astype(np.float32); D=G((a-b)*w_[...,None],30)/np.maximum(G(w_,30),.02)[...,None]; b=np.clip(b+D*.9,0,255)
        rim=np.zeros(hole.shape,bool); rim[:3]=rim[-3:]=True; rim[:,:3]=rim[:,-3:]=True; k=cut(a,b,rim&~hole,cv2.dilate(hole.astype(np.uint8),np.ones((7,7)))>0)[...,None]; I[y0:y1,x0:x1]=a*k+b*(1-k)
    return I
far_rows=(Z>GOOD['ft']+.02); near_rows=(Z<GOOD['nb']-.02)&(Z>-6.45)
if '--again' in sys.argv: D_=np.load(R+'out/_paving_dry.npy')
else: D_=mend(S0,odd,far_rows); D_=mend(D_,odd,near_rows)
cv2.imwrite(R+'out/_paving_dry.jpg',np.vstack([S0,np.where(odd[...,None],S0*.4,S0),D_]).clip(0,255).astype(np.uint8)[::2,::2],[1,90]); np.save(R+'out/_paving_dry.npy',D_.astype(np.float32))
if 'dryonly' in sys.argv: sys.exit()
# --- the five lines of the channel in the good stretch, followed column by column along the paint (the best path, not the first blue thing met), and made dead straight
xs_=XA-.4+(np.arange(sw)+.5)/PM; warm=G(D_[...,2]-D_[...,0],1.); lum=G(D_.mean(-1),1.); box=lambda q,n:cv2.blur(q,(9,n)); above=lambda q,n:np.roll(box(q,n),n//2+1,0); below=lambda q,n:np.roll(box(q,n),-(n//2+1),0)
def track(score,top,bot,stiff=1.5):                                        # the best row for every column between the lines top and bot (rows, one per column)
    st=3; js=np.arange(0,sw,st); H=int(np.ceil((bot-top).max()))+1; sc=np.stack([score[np.clip((top[j]+np.arange(H)).astype(int),0,h-1),j] for j in js],1); sc[np.arange(H)[:,None]>(bot-top)[js][None]]=-1e4; off=top[js]; D=sc[:,0].copy(); back=np.zeros((H,len(js)),np.int16); r=np.arange(H)
    for n in range(1,len(js)):
        best=np.full(H,-1e9); arg=np.zeros(H,int); dt=off[n]-off[n-1]
        for d in(-2,-1,0,1,2):
            q=np.clip(np.round(r+dt+d).astype(int),0,H-1); v=D[q]-stiff*abs(d); m=v>best; best[m]=v[m]; arg[m]=q[m]
        D=best+sc[:,n]; back[:,n]=arg
    k=int(D.argmax()); o=np.zeros(len(js))
    for n in range(len(js)-1,-1,-1): o[n]=k+off[n]; k=back[k,n]
    o=np.interp(np.arange(sw),js,o).astype(np.float32); return G(np.pad(o,120,'reflect',reflect_type='odd')[None],22)[0,120:-120]
c_=lambda z:np.full(sw,float((Z1-z)*PM),np.float32); q=lambda m:m*PM
rfb=track(above(warm,9)-below(warm,9),c_(-3.42),c_(-3.86)); rnt=track(below(warm,9)-above(warm,9),c_(-4.05),c_(-4.45)); rft=track(below(warm,11)-above(warm,11)+(G(lum,8)-lum)*1.5,rfb-q(.38),rfb-q(.20)); rfm=track(above(lum,7)-below(lum,7),rfb-q(.20),rfb-q(.07)); rnb=track(above(warm,7)-below(warm,7)+(G(lum,8)-lum)*1.5,rnt+q(.150),rnt+q(.225),2.5)
g_=(xs_>1.7)&(xs_<12.1); K=('ft','fm','fb','nt','nb'); src=np.stack([rft,rfm,rfb,rnt,rnb]); base=np.median(src[:,g_],1); print('the channel (z):',' '.join('%s %.3f (+-%.3f)'%(k,Z1-b/PM,np.ptp(v[g_])/2/PM) for k,b,v in zip(K,base,src)))
r=np.arange(h,dtype=np.float32); mp=np.stack([np.interp(r,np.r_[0,base,base[-1]+q(2.0),h+200],np.r_[0,src[:,j],base[-1]+q(2.0),h+200]) for j in range(sw)],1).astype(np.float32); S_=cv2.remap(D_,np.repeat(np.arange(sw,dtype=np.float32)[None],h,0),mp,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
cv2.imwrite(R+'out/_paving_straight.jpg',np.clip(S_,0,255).astype(np.uint8)[::2,::2],[1,90])
# --- strips laid end to end out of the straight stretch
bf,bm,bb,bt,bn=base; sx=lambda x:int(round((x-(XA-.4))*PM)); JOIN=1.3
def chain(r0,r1,xa,xb,hi,phase,wash=None):                                 # rows r0..r1 of the straight stretch from xa to xb (metres), piece after piece, each cut into the last along the joints; wash: rows of water, there they melt
    n=cx(xb)-cx(xa); o=np.zeros((r1-r0,n,3),np.float32); pos=0; i=0; J=int(JOIN*PM)
    while pos<n:
        a=sx(1.7+phase[i%len(phase)]); l=min(sx(hi)-a,n-pos); b=S_[r0:r1,a:a+l]
        if pos==0: o[:,:l]=b
        else:
            j=min(J,l); u=o[:,pos:pos+j]; v=b[:,:j]; fa=np.zeros(u.shape[:2],bool); fb=fa.copy(); fa[:,:6]=True; fb[:,-6:]=True; k=cut(u,v,fa,fb)
            if wash: k[wash[0]:wash[1]]=ss(j,0,np.arange(j))[None]
            o[:,pos:pos+j]=u*k[...,None]+v*(1-k[...,None]); o[:,pos+j:pos+l]=b[:,j:]
        if pos+l>=n: break
        pos+=l-J; i+=1
    return o
def across(top,bot,ov):                                                   # two strips one below the other: bot's first ov rows lie over top's last, cut along the joints
    a=top[-ov:]; b=bot[:ov]; fa=np.zeros(a.shape[:2],bool); fb=fa.copy(); fa[:3]=True; fb[-3:]=True; k=np.concatenate([cut(a[:,i:i+1900],b[:,i:i+1900],fa[:,i:i+1900],fb[:,i:i+1900]) for i in range(0,a.shape[1],1900)],1)[...,None]; return np.vstack([top[:-ov],a*k+b*(1-k),bot[ov:]])
f0,f1,n0,n1=0,int(round(bf)),int(round(bn)),int(round(bn))+int(1.98*PM); W0,W1,E0,E1=X0,3.2,8.9,X1
def side(xa,xb,ph):
    far=across(chain(f0,int(.80*PM),xa,xb,12.9,[4.9+.5*k for k in ph[0]]),chain(int(.46*PM),f1,xa,xb,12.35,ph[0]),int(.34*PM)); t0=int(bt)-2; mid=np.vstack([chain(f1,t0,xa,xb,12.1,ph[1],(int(bb)-f1+1,t0-f1)),chain(t0,n0,xa,xb,8.3,[k*.8 for k in ph[1][::-1]])]); near=chain(n0,n1,xa,xb,12.8,ph[2]); q=np.vstack([far,mid,near]); k=3
    while q.shape[0]<h+60: s=chain(n0+4,n1,xa,xb,12.8,ph[k%len(ph)]); q=across(q,s,int(.34*PM)); k+=1
    return q[:h]
west=side(W0,W1,[(.5,0.,1.2),(0.,.8,.3),(1.1,.4,0.),(3.1,.2,1.9),(.9,2.2,0.)]); east=side(E0,E1,[(0.,.7,.2),(.3,1.,0.),(.6,0.,1.3),(2.6,.1,1.4),(1.6,.5,.9)])
N=np.zeros((h,w,3),np.float32); N[:,cx(W0):cx(W0)+west.shape[1]]=west; N[:,cx(E0):cx(E0)+east.shape[1]]=east[:,:w-cx(E0)]
# --- eastwards the channel's lines run over, slowly, into the far picture's (its kerbs are broader)
FARL=np.array([(Z1-z)*PM for z in(-2.99,-3.42,-3.65,-4.41,-4.89)]); s_=ss(13.6,28.4,X); T_=base[:,None]*(1-s_)+FARL[:,None]*s_; j0=cx(13.5); mp=np.stack([np.interp(r,np.r_[0,T_[:,j],T_[-1,j]+(h+400-base[-1])],np.r_[0,base,h+400]) for j in range(j0,w)],1).astype(np.float32); N[:,j0:]=cv2.remap(N[:,j0:],np.repeat(np.arange(w-j0,dtype=np.float32)[None],h,0),mp,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
# --- eastwards the joints close: from far off the painter draws whole, plain stones with thin brown lines between them. Each stone grows over the moss round it until it meets its neighbour, and takes a tint of its own as the painted ones have
def stones(q,ok,bridge=11):                                               # every stone a number (0: none), chips left out
    m=((G(joints(q),.8)<.34)&ok).astype(np.uint8); m=cv2.morphologyEx(m,cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(bridge,bridge))); n,l,s,_=cv2.connectedComponentsWithStats(m,connectivity=4); s[0,4]=0; return n,np.where(s[l,4]>=420,l,0)
def close(q,ok,wide,much,tint,seed):                                      # wide: what is left of a joint on either side of its middle, in points, per column; much: 0..1 per column, how far the rest goes; tint: the stones' colours to choose from
    n,l=stones(q,ok); g=np.random.default_rng(seed); _,lab=cv2.distanceTransformWithLabels((l==0).astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); ys,xs=np.nonzero(l>0); at=np.zeros(lab.max()+1,np.int64); at[lab[ys,xs]]=np.arange(len(ys)); k=at[lab]; ny,nx=ys[k].astype(np.float32),xs[k].astype(np.float32); own=l[ys[k],xs[k]]; del lab,at,k
    e=np.zeros(l.shape,bool); e[:,1:]|=own[:,1:]!=own[:,:-1]; e[1:]|=own[1:]!=own[:-1]; db=cv2.distanceTransform((~e).astype(np.uint8),cv2.DIST_L2,5)
    yy,xx=np.mgrid[0:q.shape[0],0:q.shape[1]].astype(np.float32); dx,dy=nx-xx,ny-yy; d=np.hypot(dx,dy); r=(np.minimum(d,13.)*1.+6.)/np.maximum(d,1e-3); inn=cv2.remap(q,np.where(d>0,nx+dx*r,xx),np.where(d>0,ny+dy*r,yy),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
    free=np.clip(d/2.,0,1)*ss(-.8,.8,db-wide[None]); free=G(free.astype(np.float32),.7)*ok; o=q*(1-free[...,None])+inn*free[...,None]
    sm=G(o,2.4); a=(.55*much)[None,:,None]; o=o*(1-a)+sm*a                                                     # plainer stone
    t=tint[g.integers(0,len(tint),n+1)]*(1+g.normal(0,.03,(n+1,1))); t[0]=1; t=G(t[own].astype(np.float32),1.2); o*=1+(t-1)*(much*.85)[None,:,None]
    wob=G(g.normal(0,1,q.shape[:2]).astype(np.float32),7); wob/=wob.std(); w_=(np.minimum(wide,3.2)*.95)[None]*(1+.22*wob); line=(1-ss(w_*.55,w_*1.35,db))*(much[None]**.7)*np.clip(.88+.12*wob,.5,1); soft=.22*np.exp(-(db/5.5)**2)*much[None]; o*=(1-soft)[...,None]
    return o,line*ok,own
TINT=np.array([[1.02,1.14,1.14],[.96,1.07,1.13],[1.01,1.03,1.02],[1.01,1.07,1.10],[.96,.97,.98],[1.25,1.15,1.06],[1.13,1.11,1.07],[.95,1.09,1.15],[1.06,1.03,1.01],[1.20,1.10,1.03],[1.11,1.06,1.03],[.94,.99,1.02],[.87,.99,1.06],[1.,.96,.94],[1.16,1.08,1.01],[1.20,1.19,1.13],[1.06,1.13,1.13],[.94,.88,.86],[.85,.88,.94],[.93,1.06,1.12],[1.02,.95,.94],[.99,.98,.98],[.88,.88,.88]],np.float32); TINT/=TINT.mean(0)      # medians of 23 painted stones (x 30.5 to 32.5) against their mean
jj=slice(cx(14.2),w); xj=X[jj]; pz=(np.arange(h)[:,None]<T_[0][None,jj]-1)|(np.arange(h)[:,None]>T_[4][None,jj]+1); wide=12.-10.1*ss(14.4,22.5,xj); much=ss(15.,24.,xj); o,line,_=close(N[:,jj],pz,wide,much,TINT,11); N[:,jj]=np.where(pz[...,None],o,N[:,jj]); LINE=np.zeros((h,w),np.float32); LINE[:,jj]=line; del o,line,_
# --- there the kerbs are laid in slabs of their own (the good stretch's are 16 to 19 cm wide: pulled to the far picture's 45 they had shown a grain like wood)
SL=cv2.imread(R+'up/sheet_slab.png').astype(np.float32); SL=cv2.resize(SL,None,fx=3.0*PM/SL.shape[1],fy=3.0*PM/SL.shape[1],interpolation=cv2.INTER_AREA); SL=SL/G(SL,24); SL=1+(SL-1)*2.2
def slabs(top,bot,xa,xb,l0,l1,sd,base,face=None):                         # top, bot: rows, one per column; l0, l1: how long the slabs are at either end; face: rows down to which the same slabs show their side
    g=np.random.default_rng(sd); ja,jb=cx(xa),cx(xb); e=[xa]; tone=[]
    while e[-1]<xb: e.append(e[-1]+(l0+(l1-l0)*(e[-1]-xa)/(xb-xa))*g.uniform(.74,1.24))
    e=np.array(e); r0=int(min(top[ja],top[jb-1]))-3; r1=int(max((face if face is not None else bot)[ja:jb]))+4; rr=np.arange(r0,r1,dtype=np.float32)[:,None]; js=np.arange(ja,jb); t,b=top[js][None],bot[js][None]; u=(rr-t)/np.maximum(b-t,1); lean=g.uniform(-.020,.020,len(e)); bow=G(g.normal(0,1,(r1-r0,jb-ja)).astype(np.float32),5); bow/=bow.std()
    xs=X[js][None]+np.repeat(np.zeros_like(rr),len(js),1)+bow*.0022; q=xs-np.clip(u,0,1)*0; k=np.clip(np.searchsorted(e,X[js],'right')-1,0,len(e)-2); el=e[k][None]+lean[k][None]*np.clip(u,0,1.6); er=e[k+1][None]+lean[k+1][None]*np.clip(u,0,1.6); d=np.minimum(np.abs(xs-el),np.abs(er-xs)); left=xs-el
    ox,oy=g.integers(0,SL.shape[1]-1,len(e)),g.integers(0,SL.shape[0]-1,len(e)); m=SL[(rr.astype(int)-r0+oy[k][None])%SL.shape[0],((js-ja)[None]+ox[k][None])%SL.shape[1]]; m=G(m,.6)
    tn=g.normal(0,1,(len(e),1)).astype(np.float32)*np.array([[.030,.040,.045]],np.float32)+g.normal(0,1,(len(e),3)).astype(np.float32)*.008+1; c=base[None,None]*m*tn[k][None]; grain=G(g.normal(0,1,(r1-r0,jb-ja)).astype(np.float32),1.1); c*=(1+grain/grain.std()*.018)[...,None]
    edge=np.minimum((rr-t)/PM,(b-rr)/PM); worn=np.minimum(d,edge+bow*.003); c*=(1+.10*np.exp(-((worn-.026)/.012)**2)-.24*np.exp(-np.maximum(worn,0)/.012))[...,None]           # the arris catches the light, the joint keeps it out
    if face is not None:
        f=face[js][None]; dn=ss(-1.5,1.5,rr-b); low=np.clip((rr-b)/np.maximum(f-b,1),0,1); sd_=np.array([.56,.52,.50],np.float32)*(1-.34*low[...,None]**1.5); c=c*(1-dn[...,None])+base[None,None]*m*tn[k][None]*sd_*dn[...,None]; line=np.exp(-((rr-b)/1.6)**2); c*=(1-.30*line)[...,None]
    ink=np.maximum(1-ss(.004,.0125,d+bow*.0016),0); rim=np.maximum(np.exp(-((rr-t)/2.0)**2),np.exp(-((rr-(face[js][None] if face is not None else b))/2.0)**2)); a=np.clip(np.maximum(ink,rim*.8),0,1)[...,None]*.88; c=c*(1-a)+np.array([34,50,72],np.float32)*a
    bt=(face if face is not None else bot)[js][None]; k_=np.clip(rr-t+1,0,1)*np.clip(bt-rr+1,0,1); k_*=ss(xa,xa+.02,X[js])[None]; return r0,r1,ja,jb,c,k_
KX=14.15
for a_ in((T_[3],T_[4],KX,X1-.3,.92,1.95,41,np.array([128,168,206],np.float32),None),(T_[0],T_[1],KX-.4,X1-.3,.95,2.05,57,np.array([124,164,204],np.float32),T_[2])):
    i0,i1,j0_,j1_,c_s,k_s=slabs(*a_); N[i0:i1,j0_:j1_]=N[i0:i1,j0_:j1_]*(1-k_s[...,None])+c_s*k_s[...,None]
# --- the light: the laid stones keep their own stone and take the place's tone. East it goes over slowly from the shade under the loggia to the far picture's sun
def soft(q,m,sx_,sz_):                                                    # broad colour of q where m, normalised
    f=8; a=cv2.resize(q*m[...,None],None,fx=1/f,fy=1/f,interpolation=cv2.INTER_AREA); b=cv2.resize(m,None,fx=1/f,fy=1/f,interpolation=cv2.INTER_AREA); g=lambda v:cv2.GaussianBlur(v,(0,0),sigmaX=sx_*PM/f,sigmaY=sz_*PM/f,borderType=cv2.BORDER_REPLICATE)
    return cv2.resize(g(a)/np.maximum(g(b),1e-3)[...,None],(w,h),interpolation=cv2.INTER_LINEAR)
r_=np.arange(h)[:,None]; zone=dict(far=(r_<T_[0][None]).astype(np.float32),near=(r_>T_[4][None]).astype(np.float32)); hv=cv2.cvtColor(np.clip(E,0,255).astype(np.uint8),cv2.COLOR_BGR2HSV); wetE=((G(E[...,0]-E[...,2],3)>16)&(G(E.mean(-1),3)>150))|(G(E.mean(-1),3)>205)|((hv[...,1]>178)&(hv[...,2]>165)); wetE=cv2.dilate(wetE.astype(np.uint8),np.ones((25,25)))>0; wetE&=(r_<T_[0][None]-4)|(r_>T_[4][None]+4)
foot=(r_<np.interp(X,[-1.4,-1.0,-.3,1.5,3.,4.,5.,6.4,6.5],[0,60,86,86,76,54,36,26,0])[None]); pier=(X[None]>-3.6)&(X[None]<-1.25)&(Z[:,None]>-2.0)
have=np.zeros((h,w),np.float32); have[:,:cx(W0)+west.shape[1]]=1; have[:,cx(E0):]=1; oe=(on&~wetE&~foot&~pier).astype(np.float32); O=N.copy(); s2=ss(12.4,25.2,X)
for k in zone:
    z_=zone[k]; e=soft(E,z_*oe,1.9,.42); fe_=soft(E,z_*oe*(X[None]>30.95),1.9,.42); n_=soft(N,z_*have,1.9,.42); a,b=e[:,cx(12.0)],fe_[:,cx(32.0)]; t=e.copy(); j=slice(cx(12.4),w); t[:,j]=a[:,None]*(1-s2[None,j,None])+b[:,None]*s2[None,j,None]
    lw=X<1.; g=t[:,lw]; l=g.mean(-1,keepdims=True); t[:,lw]=l+(g-l)*(1-.22*ss(1.,-1.5,X[lw]))[None,:,None]; O+= (t-n_)*z_[...,None]*have[...,None]
def plain(a_,b_):                                                       # the far picture's own stone in a band of the kerb: no grass, no joints
    k=(r_>T_[a_][None]+4)&(r_<T_[b_][None]-4)&(XX_>31.1)&(XX_<32.9)&on; v=E[k]; l=v.mean(-1); g=(v[:,1]<v[:,2]*.93)&(l>np.percentile(l,35)); return np.median(v[g],0)
XX_=X[None]
for i,(a_,b_) in enumerate(((0,1),(1,2),(2,3),(3,4))):                     # the kerbs' faces and the water: only along the lane
    m=((r_>=T_[a_][None])&(r_<=T_[b_][None])).astype(np.float32); f1d=lambda q,o:(lambda u,v:cv2.GaussianBlur(u,(0,0),1.5*PM,borderType=cv2.BORDER_REPLICATE)/np.maximum(cv2.GaussianBlur(v,(0,0),1.5*PM,borderType=cv2.BORDER_REPLICATE),1e-3))((q*(m*o)[...,None]).sum(0)[None],np.repeat((m*o).sum(0)[None,:,None],3,2))[0]
    e=f1d(E,on.astype(np.float32)); n_=f1d(N,have); t=e.copy(); j=slice(cx(11.),w); t[j]=e[cx(11.)][None]*(1-s2[j,None])+(f1d(E,on.astype(np.float32)*(X[None]>30.95))[cx(32.0)] if (a_,b_)==(2,3) else plain(a_,b_))[None]*s2[j,None]; O+=(t-n_)[None]*m[...,None]*have[...,None]
N=np.clip(O,0,255); del O
# --- eastwards the moss goes out of the joints and they grow lighter: from far off the painter draws them thin, brown and clean
j=slice(cx(14.5),w); pv=((r_<T_[0][None]-3)|(r_>T_[4][None]+3)); q=N[:,j]; jm=G(joints(q),.8)*pv[:,j]; fj=slice(cx(30.9),cx(32.8)); fq=E[:,fj]; jf=joints(fq)*pv[:,fj]*on[:,fj]*~wetE[:,fj]; fs=(jf<.05)&pv[:,fj]&on[:,fj]&~wetE[:,fj]
rj=np.median(fq[jf>.7],0)/np.maximum(np.median(fq[fs],0),1); print('joints of the far picture against its stones',rj.round(2),'of the laid paving',(np.median(q[jm>.7],0)/np.maximum(np.median(q[(jm<.05)&pv[:,j]],0),1)).round(2))
f=4; dn=lambda v:cv2.resize(v,None,fx=1/f,fy=1/f,interpolation=cv2.INTER_AREA); wk=(1-np.clip(jm*1.4,0,1))*pv[:,j]; tone=G(dn(q*wk[...,None]),9)/np.maximum(G(dn(wk.astype(np.float32)),9),.02)[...,None]; tone=cv2.resize(tone,(q.shape[1],h),interpolation=cv2.INTER_LINEAR); a_=(jm*.80*ss(14.8,24.5,X[j])[None])[...,None]; q=q*(1-a_)+np.clip(tone*np.maximum(rj,.62),0,255)*a_; a_=(LINE[:,j]*.90)[...,None]; N[:,j]=q*(1-a_)+np.clip(tone*np.array([.44,.50,.58],np.float32),0,255)*a_; del tone,wk,jm,q
# --- joined to what stays: the stretch under the loggia, the far picture in the east, the far lane in the west
L=E.copy(); laid=np.zeros((h,w),np.float32)
def join(x0,x1,rows,left,keep=None,take=None,wash=False):                 # rows: mask; left: the laid paving lies left of the join. keep: what must stay, take: what must go
    j0,j1=cx(x0),cx(x1); rr=np.flatnonzero(rows[:,j0:j1].any(1)); rs=slice(rr[0],rr[-1]+1); e=L[rs,j0:j1]; n_=N[rs,j0:j1]; fe=np.zeros(e.shape[:2],bool); fn=fe.copy(); (fn if left else fe)[:,:6]=True; (fe if left else fn)[:,-6:]=True
    if keep is not None: q=keep[rs,j0:j1]; fe|=q; fn&=~q
    if take is not None: q=take[rs,j0:j1]; fn|=q; fe&=~q
    k=1-cut(e,n_,fe,fn) if not wash else np.repeat((ss(j1-j0,0,np.arange(j1-j0)) if left else ss(0,j1-j0,np.arange(j1-j0)))[None],e.shape[0],0); m=np.zeros((h,w),np.float32); m[rs,j0:j1]=k; return m,j0,j1
def lay(x0,x1,jw,je,rows,wash=False,**a):                                  # from x0 to x1: jw, je the joins at its west and east end (metres long)
    m=np.zeros((h,w),np.float32); m[:,cx(x0):cx(x1)]=1
    if jw: q,a0,a1=join(x0,x0+jw,rows,False,wash=wash,**({} if je else a)); m[:,a0:a1]=q[:,a0:a1]
    if je: q,a0,a1=join(x1-je,x1,rows,True,wash=wash,**a); m[:,a0:a1]=q[:,a0:a1]
    laid[:]=np.maximum(laid,m*rows)
FR=r_<=T_[0][None]; NR=r_>T_[4][None]; WET=(r_>T_[2][None]+1)&(r_<T_[3][None]-1); KF=(r_>T_[0][None])&(r_<=T_[2][None]+1); KN=(r_>=T_[3][None]-1)&(r_<=T_[4][None]); XX=X[None]; ZZ=Z[:,None]
stay=(XX>-1.49)&(ZZ>-2.0)&(XX<6.6)&((XX<.4)|(cv2.dilate(foot.astype(np.uint8),np.ones((7,7)))>0))|(XX>-3.3)&(XX<=-1.49)&(ZZ<-1.70)&(ZZ>-1.99); under=(XX>-3.3)&(XX<-1.49)&(ZZ>=-1.70)     # the grass round the bridge pier's foot stays; the join runs under the pier
lay(-25.6,1.95,1.4,5.7,FR,keep=stay&(XX>-3.2),take=(XX<-.95)&(ZZ<-2.07)); lay(-25.6,2.9,1.4,2.6,NR,take=(XX<2.3)&(r_<T_[4][None]+.10*PM)); lay(11.0,20.,1.5,None,FR); lay(20.,30.9,None,2.4,FR); lay(8.8,20.,4.0,None,NR,take=(XX>9.7)&(r_<T_[4][None]+.11*PM)); lay(20.,31.2,None,2.4,NR)
for z_ in(KF,KN): lay(-25.6,3.1,1.2,1.3,z_); lay(8.9,30.6,1.2,1.7,z_)
lay(-25.6,3.1,1.6,1.5,WET,wash=True); lay(8.9,31.6,1.5,3.6,WET,wash=True)
# the light on either side of a join is made to agree: what is left of the difference along it runs out over half a metre into the laid side
dif=np.zeros((h,w,3),np.float32); wt=np.zeros((h,w),np.float32); clean=(on&~cv2.dilate((wetE|under).astype(np.uint8),np.ones((9,9))).astype(bool)).astype(np.float32); B9=lambda q,s:cv2.GaussianBlur(q,(0,0),s)
rim=((laid>.03)&(laid<.97)).astype(np.float32); rim=cv2.dilate(rim,np.ones((41,41)))*clean*(r_[:,:]<h-1)
for z_ in(FR,NR,KF,KN):
    zz=z_.astype(np.float32); m=rim*zz*(1 if z_ is FR or z_ is NR else (XX<14.)); f=4; dn=lambda q:cv2.resize(q,None,fx=1/f,fy=1/f,interpolation=cv2.INTER_AREA); sg=.30*PM/f; u=B9(dn((E-N)*m[...,None]),sg); v=B9(dn(m),sg); far_=np.clip(v/.10,0,1); d=u/np.maximum(v,1e-3)[...,None]*(far_*far_*(3-2*far_))[...,None]; dif+=cv2.resize(d,(w,h),interpolation=cv2.INTER_LINEAR)*zz[...,None]
L=E*(1-laid[...,None])+np.clip(N+dif,0,255)*laid[...,None]; del dif,wt
# --- grass at the foot of the wall, and leaves: the painting's own, set down anew
def sprites(mask,least,most,pad):
    n,l,s,_=cv2.connectedComponentsWithStats(mask.astype(np.uint8)); o=[]
    for i in range(1,n):
        if least<=s[i,4]<=most: x0,y0,x1,y1=max(s[i,0]-pad,0),max(s[i,1]-pad,0),min(s[i,0]+s[i,2]+pad,w),min(s[i,1]+s[i,3]+pad,h); o.append((E[y0:y1,x0:x1].copy(),G((l[y0:y1,x0:x1]==i).astype(np.float32),1.1),X[x0],Z[y0]))
    return o
H1,S1,V1=[hv[...,k].astype(np.float32) for k in range(3)]; gr=(H1>19)&(H1<54)&(S1>98)&(V1<205)&on; gr=G(cv2.morphologyEx(cv2.morphologyEx(gr.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5))),cv2.MORPH_OPEN,np.ones((3,3))).astype(np.float32),1.2); tuft=[]
for a_,b_,z_ in((-.80,-.40,-.56),(-.26,.44,-.62),(.72,1.44,-.56),(1.80,2.34,-.54),(2.72,3.36,-.54),(3.34,4.02,-.50),(4.0,4.4,-.44),(5.86,6.98,-.30),(13.7,14.45,-.42)):
    y1=cz(z_); m=gr[:y1,cx(a_):cx(b_)].copy(); n_=m.shape[1]; m*=np.minimum(ss(0,9,np.arange(n_)),ss(n_-1,n_-10,np.arange(n_)))[None]; ys=np.flatnonzero(m.max(1)>.4); y0,y1=ys[0],ys[-1]+3; tuft.append((E[y0:y1,cx(a_):cx(b_)].copy(),m[y0:y1]))
lf=cv2.morphologyEx(((S1>165)&(V1>160)&(H1>11)&(H1<27)&(XX>.2)&(XX<14.)&((r_<T_[0][None]-20)|(r_>T_[4][None]+60))).astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5))); fallen=[q[:2] for q in sprites(cv2.morphologyEx(lf,cv2.MORPH_OPEN,np.ones((3,3)))>0,260,4200,4)]; print('tufts',len(tuft),'leaves',len(fallen))
hh=max(max(q[0].shape[0] for q in tuft),max(q[0].shape[0] for q in fallen))+4; pal=lambda q:np.pad(q[0]*q[1][...,None]+np.array([200,60,200])*(1-q[1][...,None]),((0,hh-q[0].shape[0]),(0,6),(0,0))); cv2.imwrite(R+'out/_paving_bits.png',np.vstack([np.pad(t,((0,4),(0,2400-t.shape[1]),(0,0))) for t in(np.hstack([pal(q) for q in tuft]),np.hstack([pal(q) for q in fallen]))]).clip(0,255).astype(np.uint8))
def stamp(q,m,x,z,ang=0.,k=1.,shade=.35,drop=(3,4),top=False):              # one of them at x,z (its middle; or its upper edge when top)
    H_,W_=q.shape[:2]; d=int(np.hypot(H_,W_)*k)+14 if ang or k!=1. else 0
    if d: M=cv2.getRotationMatrix2D((W_/2-.5,H_/2-.5),ang,k); M[:,2]+=[d/2-W_/2,d/2-H_/2]; q=cv2.warpAffine(q,M,(d,d),flags=cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); m=np.clip(cv2.warpAffine(m,M,(d,d),flags=cv2.INTER_LINEAR),0,1)
    q=np.pad(q,((8,12),(8,12),(0,0)),'edge'); m=np.pad(m,((8,12),(8,12))); H_,W_=m.shape; j=cx(x)-W_//2; i=cz(z)-(8 if top else H_//2); i0,i1,j0,j1=max(i,0),min(i+H_,h),max(j,0),min(j+W_,w)
    if i1<=i0 or j1<=j0: return
    sl=(slice(i0,i1),slice(j0,j1)); s0=(slice(i0-i,i1-i),slice(j0-j,j1-j)); sh=G(np.roll(m,drop,(1,0)),2.6)[s0][...,None]*shade; a=m[s0][...,None]; L[sl]=(L[sl]*(1-sh))*(1-a)+q[s0]*a; laid[sl]=np.maximum(laid[sl],np.maximum(a,np.minimum(sh*3,1))[...,0])
good=[tuft[i] for i in(1,2,3,5,8)]; x=-25.2; last=-1
while x<28.3:
    i=int(rng.integers(len(good))); i=(i+1)%len(good) if i==last else i; last=i; q,m=good[i]
    if not -4.2<x<7.0: stamp(q,m,x,Z1+float(rng.uniform(.0,.42))*q.shape[0]/PM,k=1.,shade=.45,drop=(1,5),top=True)
    x+=float(rng.uniform(.55,2.3))
leaf_=[q for q in fallen if q[0].shape[1]>44 and q[1].sum()>420]; spots=[(-12.4,-1.7),(-10.9,-2.6),(-10.6,-2.35),(-8.2,-5.1),(-7.3,-1.2),(-6.1,-2.9),(-5.0,-5.4),(-4.6,-2.4),(-2.2,-2.75),(-1.6,-5.2),(-.6,-5.9),(13.9,-1.5),(14.7,-5.3),(15.6,-2.6),(16.0,-2.9),(17.3,-.8),(18.4,-5.9),(19.2,-2.2),(20.9,-1.2),(21.6,-5.2),(23.0,-2.4),(24.6,-5.7),(25.3,-.9),(26.8,-2.1)]
for n_,(x,z) in enumerate(spots): q,m=leaf_[int(rng.integers(len(leaf_)))]; stamp(q,m,x+float(rng.uniform(-.2,.2)),z+float(rng.uniform(-.12,.12)),float(rng.uniform(0,360)),float(rng.uniform(.82,1.02)))
np.save(R+'out/_paving_L.npy',L.astype(np.float32)); np.save(R+'out/_paving_k.npy',laid)
def view(q,n): cv2.imwrite(R+f'out/{n}.jpg',np.vstack([cv2.resize(np.clip(q[:,cx(a):cx(a)+int(15*PM)],0,255).astype(np.uint8),None,fx=.45,fy=.45,interpolation=cv2.INTER_AREA) for a in(-26.,-11.5,3.,18.)]),[1,90])
view(L,'_paving'); print('laid')
if not dry:
    C=cv2.imread(R+'out/_a_ok.png',0); k=np.clip(laid,0,1); L=np.clip(L,0,255)
    for P in(P0,P1): P.write(A,L,k,also=((C,255),))
    # past the house next door the Story painting's lane goes on to the left behind the house's end (storyend.py laid it there): a step to the side shows it
    from eye import Texels; import storyend as SE; SP,_=SE.paving(cv2.imread(R+'up/story.png').astype(np.float32),330); LF=np.array(SE.LEFT,float); LF=LF[np.r_[True,np.diff(LF[:,1])>0]]; n_=0
    for i in range(pg.isl.max()+1):
        if pg.st[i+1]-pg.st[i]<3 or pg.tg[i]!=0 or pg.ms[pg.tm[i]]!='cob': continue
        p=pg.v[pg.order[pg.st[i]:pg.st[i+1]]]
        if p[:,0].min()<18.5 or p[:,2].max()>-7.8 or abs(p[:,1].mean()+.8)>.03: continue
        t=Texels(pg,i); q=SE.px(t.X); a_=ss(2.,9.,q[...,0]-np.interp(q[...,1],LF[:,1],LF[:,0]))*ss(1744,1750,q[...,1])*(1-ss(2154,2159,q[...,1]))*(1-ss(300,326,q[...,0]-SE.xe(q[...,1])))*(t.X[...,0]>30.)
        if a_.max()<.5: continue
        new=cv2.remap(SP,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); A[t.sl]=np.clip(A[t.sl]*(1-a_[...,None])+new*a_[...,None]+.5,0,255).astype(np.uint8); c=C[t.sl].copy(); c[a_>.5]=255; C[t.sl]=c; n_+=int((a_>.5).sum())
    print('the lane past the house, behind its end:',n_,'texels')
    cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C); print('written')
