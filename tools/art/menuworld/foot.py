# foot.py (after sills.py) : where the wall under the sills meets the floor, and the sills' own front edges.
#   the floor    the pictures drew the foot of the wall a hand's breadth out onto the tiles: there the floor goes on with its own tiles, from the rows
#                before it, joint on joint, into the shade the sill throws
#   the edges    a sill's front edge was painted from above, so it is a comb of drawn-out strokes: one edge now, from the stretch that was seen
#                squarely, its worn upper rim laid straight, along all four
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from plane import *
pg=Page(); A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); K=cv2.imread(R+'out/_a_fine.png',0); G=lambda q,s:cv2.GaussianBlur(q,(0,0),s); dry='--dry' in sys.argv
PM=300; F=Plane(pg,1,2.15,-.65,12.35,-10.3,-8.35,PM); T=F.read(A); ok=F.read(C,True)>128; gray=lambda q:q@np.float32([.114,.587,.299])
hp=lambda q:np.clip(gray(q)-G(gray(q),14),-60,12); J=G(hp(T),1.5); band=int(.17*PM); top=int(.20*PM); new=T.copy(); wt=np.zeros((F.h,F.w),np.float32); acc=np.zeros_like(T); aw=np.zeros((F.h,F.w),np.float32); BL=int(.9*PM); lead=int(.25*PM); say=[]
low=G(T,18)
sun=(gray(T)>gray(low[int(.30*PM):int(.42*PM)]).mean(0)[None]+22)&ok                                              # tiles in the sun do not belong in the wall's shade
hot=(T[...,2]>205)&(gray(T)>gray(G(T,60))+28)&ok; hot=cv2.morphologyEx(hot[:int(.62*PM)].astype(np.uint8),cv2.MORPH_OPEN,np.ones((5,5),np.uint8)); hot[:int(.40*PM)]=0; sm=cv2.dilate(hot,np.ones((13,13),np.uint8)); print('sun taken out of',int(sm.sum()),'px'); T0=T.copy(); T0[:int(.62*PM)]=cv2.inpaint(T[:int(.62*PM)].clip(0,255).astype(np.uint8),sm,7,cv2.INPAINT_TELEA); low0=G(T0,18)
for x0 in range(0,F.w,BL):
    a,b=max(x0-lead,0),min(x0+BL+lead,F.w); see=slice(band,band+int(.34*PM)); ref=J[see,a:b]; rk=ok[see,a:b]; best=None      # what is seen just before the band
    if rk.mean()<.5: continue
    for dz in (range(106,127,2) if F.a0+x0/PM<5.4 else range(80,107,2)):                                                    # one row of tiles back: the pitch was measured in the unrolled floor
        for dx in range(-int(.75*PM),int(.75*PM)+1,2):
            if a+dx<0 or b+dx>F.w: continue
            m=J[see.start+dz:see.stop+dz:2,a+dx:b+dx:2]; k=ok[see.start+dz:see.stop+dz:2,a+dx:b+dx:2]&rk[::2,::2]
            if k.mean()<.5: continue
            r_=ref[::2,::2]; c=float((m*r_*k).sum()/np.sqrt(((m*m*k).sum()+1)*((r_*r_*k).sum()+1)))-1.5*float(sun[dz:dz+int(.3*PM),a+dx:b+dx].mean())-.06*(abs(dx)<.2*PM)-.4*bool(sun[dz:dz+int(.3*PM),a+dx:b+dx].sum()>40)-.5*float((~ok[dz:dz+band,a+dx:b+dx]).mean())
            if best is None or c>best[0]: best=(c,dz,dx)
    if best is None: continue
    c,dz,dx=best; h=int(.36*PM); src=T0[dz:dz+h,a+dx:b+dx]; sl_=low0[dz:dz+h,a+dx:b+dx]; want=low[band+int(.08*PM):band+int(.16*PM),a:b].mean(0,keepdims=True); s=src-sl_*.9+want*.9
    w=np.minimum(np.clip(np.arange(b-a)/max(lead,1),0,1) if a>0 else 1.,np.clip((b-a-1-np.arange(b-a))/max(lead,1),0,1) if b<F.w else 1.); w=np.broadcast_to(np.where(np.asarray(w)>.5,1.,1e-3) if np.ndim(w) else w,(b-a,)).astype(np.float32)[None]+1e-4
    acc[:h,a:b]+=s*w[...,None]; aw[:h,a:b]+=np.repeat(w,h,0); say.append((round(F.a0+x0/PM,1),round(c,2),dz,dx))
print('floor: rows found again',say); N_=acc/np.maximum(aw,1e-4)[...,None]; has=aw>.0005
dd=(np.arange(F.h)+.5)/PM; deep=np.interp(F.A[0],[5.45,5.55,6.0,6.9,7.0],[0,.31,.30,.20,0])                         # where a sheet of shade was dragged further out
h=int(.36*PM); cost=np.abs(N_[band:h]-T[band:h]).sum(-1)*np.where(has[band:h],1,1e3)+2+1e4*(dd[band:h,None]<deep[None]); r=seam(cost)+band; m=(np.arange(F.h)[:,None]<r[None])&has; m|=(~ok)&has; w=G(m.astype(np.float32),1.6)*has
shade=(1-.42*np.exp(-dd/.075))[:,None,None]; shade[dd>.45]=1; N_=(N_*w[...,None]+T*(1-w[...,None]))*shade; w=np.maximum(w,(dd[:,None]<.45).astype(np.float32)*has)
F.write(A,N_,w.astype(np.float32),((C,255),))
Z=np.vstack([T[:int(.6*PM)],F.read(A)[:int(.6*PM)]]); cv2.imwrite(R+'out/_foot.jpg',np.vstack([Z[:,:F.w//2],Z[:,F.w//2:]]).astype(np.uint8),[1,92])
# the front edges
PE=900; lips=[Plane(pg,2,-8.62,a,b,2.95,3.05,PE) for a,b in((-.23,2.47),(2.92,5.62),(6.07,8.77),(9.22,11.92))]; LA=[q.read(A) for q in lips]; LK=[(q.read(C,True)>128)&q.on for q in lips]
def lit(q): return (q-128.)
hh=LA[1].shape[0]; X=lambda x,i:int(round((x-lips[i].a0)*PE)); a0,b0=X(4.30,1),X(5.60,1); S=LA[1][:,a0:b0].copy(); sk=LK[1][:,a0:b0]
low_=lambda q,k,s_:G(q*k[...,None].astype(np.float32),s_)/np.maximum(G(k.astype(np.float32),s_),1e-3)[...,None]
S=S-low_(S,sk,40); bot=int(np.where(sk.mean(1)>.97)[0].max())-1; f0=6
for i in range(bot+1,hh): S[i]=np.roll(S[f0+(i-bot-1)%(bot-f0)],int(.23*PE),0)*.9                                    # the last finger's breadth was not seen: more of the same plaster
S[:f0]=np.roll(S[f0:2*f0],int(.31*PE),1)
E=X(7.60,2); D=LA[2]; n=np.zeros((hh,E,3),np.float32); w0=b0-a0; fe=int(.10*PE); pos=[E-w0,E-2*w0+fe]; nw=np.zeros((1,E),np.float32)
for p0 in pos:
    ww=np.minimum(np.clip(np.arange(w0)/fe,0,1) if p0>0 else 1,np.clip((w0-1-np.arange(w0))/fe,0,1) if p0+w0<E else 1).astype(np.float32); s0=max(-p0,0); n[:,p0+s0:p0+w0]+=S[:,s0:]*ww[None,s0:,None]; nw[:,p0+s0:p0+w0]+=ww[None,s0:]
n/=np.sqrt(np.maximum(nw**2,1e-3))[...,None]; mid=slice(int(.35*hh),int(.60*hh)); tone=lambda i,a,b:np.median(LA[i][mid,X(a,i):X(b,i)].reshape(-1,3),0); t1=tone(2,7.62,8.1); t0=.6*tone(2,6.6,7.3)+.4*t1
u=np.linspace(0,1,E)[None,:,None]; n+=t0*(1-u)+t1*u
rng=np.random.default_rng(7); wob=cv2.GaussianBlur(rng.standard_normal((1,E)).astype(np.float32),(0,0),28); wob/=wob.std(); rim=np.clip(5.5+1.8*wob-np.arange(hh)[:,None],0,1.5)/1.5; dy=(np.arange(hh)+.5)/hh
n=n*(1+.30*rim[...,None])*(1-.20*np.clip((dy-.72)/.28,0,1)**1.5)[:,None,None]
# (its colour meets the Options painting's own edge, which lies in the room's shade)
W=np.zeros((hh,D.shape[1]),np.float32); W[:,:E]=np.clip((E-1-np.arange(E))/(.05*PE),0,1); full=D.copy(); full[:,:E]=n; 
if W.any(): lips[2].write(A,np.clip(full,0,255),W,((C,255),))
cv2.imwrite(R+'out/_lip.jpg',np.vstack([np.vstack([q,np.zeros((6,q.shape[1],3))]) for q in LA+[lips[2].read(A)]]).astype(np.uint8),[1,92])
if not dry: cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C)
