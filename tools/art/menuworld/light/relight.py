# relight.py : one light on the page. What was painted between the menu's own pictures was painted in no particular light: a pier as bright towards the room as towards the open lane. The traced
#   light (bake.py) says how bright every place ought to be, the menu's own pictures say how this painter answers light (how much brighter he paints twice the light), and the paint in
#   between is taken that way: broadly, wall by wall, so that nothing steps where one piece of the page ends; and in the corners, where one thing stands on another, it gets the shade that is
#   missing, never twice what is painted there already. The five pictures themselves are left alone. out/_a_done.png -> out/_a_lit.png, grey/light_gain.npz
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light'); from page import *
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4); srgb=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,1e-9)**(1/2.4)-.055); LW=np.array([.2126,.7152,.0722],np.float32); HUE=np.array([.96,1.07,.89],np.float32)      # blue, green, red: his shade goes warm. From light to dark on one wall the red falls least (measured on the pictures' plaster and stone: red ^ .90, green ^ 1.07, blue ^ .96 to 1.04)
ROOM=dict(broad=.85,fine=.75,lo=.58,hi=1.32,sun=.5); OUT=dict(broad=.0,fine=.70,lo=.72,hi=1.10,sun=0.)      # how far the paint is taken: the loggia; the lane and the houses, whose sun is painted where the painter wanted it
SV=np.array([np.sin(np.radians(-22.))*np.cos(np.radians(45.)),np.sin(np.radians(45.)),np.cos(np.radians(-22.))*np.cos(np.radians(45.))],np.float32); PM=64.
def nb(X,W,s):                                                            # soft inside its own shape only (s in pixels)
    f=max(1,int(s/2.5)); hh,ww=max(X.shape[0]//f,1),max(X.shape[1]//f,1); a,b=X*W,W
    if f>1: a,b=[cv2.resize(k,(ww,hh),interpolation=cv2.INTER_AREA) for k in(a,b)]
    a,b=[cv2.GaussianBlur(k,(0,0),max(s/f,.3),borderType=cv2.BORDER_CONSTANT) for k in(a,b)]; r=a/np.maximum(b,1e-4); return cv2.resize(r,(X.shape[1],X.shape[0]),interpolation=cv2.INTER_LINEAR) if f>1 else r
def fit(L,E,tr,M,mats):
    F={}; k0=tr&(L>.004); X=np.log(E+.01)
    for m in range(len(mats)):
        k=k0&(M==m)
        if k.sum()<9000: continue
        x,y=X[k],np.log(L[k]); g,a=np.polyfit(x,y,1)
        for _ in range(4): r=y-a-g*x; s=np.median(np.abs(r))*1.5+.05; w=1/(1+(r/s)**2); g,a=np.polyfit(x,y,1,w=np.sqrt(w))
        g=float(np.clip(g,.55,.95)); F[mats[m]]=(g,float(np.median(y-g*x)))
    return F
def gain(A,d,b,wz):
    h_,w_=d['I'].shape; S0=cv2.resize(cv2.imread(R+'out/_s_col.png')[...,:3],(w_,h_),interpolation=cv2.INTER_AREA).astype(np.float32); A0=cv2.resize(A,(w_,h_),interpolation=cv2.INTER_AREA).astype(np.float32); kept=cv2.GaussianBlur(np.abs(S0-A0).max(-1),(0,0),1.5)<9      # what a later hand has painted over is no longer the picture's own
    I,P,mt,grp,Nn=d['I'],d['P'],d['mat'],d['group'],d['N']; mats=[str(m) for m in d['mats']]; h,w=I.shape; K=len(mt); on=I>=0; ii=np.where(on,I,0); nd=np.maximum(Nn@SV,0)[ii]; a=lin(cv2.resize(A,(w,h),interpolation=cv2.INTER_AREA)[...,::-1].astype(np.float32)/255).astype(np.float32); L=(a@LW).astype(np.float32); env=b['env'].astype(np.float32)@LW; sun=b['sun'].astype(np.float32)*nd; own=wz['share'].astype(np.float32)*kept; own=np.maximum(own,cv2.imread(R+'out/_up_own.png',0)[:h_,:w_].astype(np.float32)/255) if os.path.exists(R+'out/_up_own.png') else own;      # (the corner over the Story painting was finished in the page's own light: upcorner.py)
    M=mt[ii]
    F=fit(L,env+.5*sun,on&(own>.6)&(grp[ii]<2),M,mats); print({k:tuple(round(x,2) for x in v) for k,v in F.items()}); F['stone']=F['plaster']; G=np.ones((h,w),np.float32); T=np.zeros((h,w),np.float32)
    ys,xs=np.nonzero(on); i_=I[ys,xs]; o=np.argsort(i_,kind='stable'); st=np.searchsorted(i_[o],np.arange(K+1)); keys={}
    for i in range(K):                                                    # walls: every piece of the page that lies in one plane, and is the same kind of thing
        n=Nn[i]; ax=int(np.argmax(np.abs(n))) if np.linalg.norm(n)>.5 else -1
        if st[i+1]-st[i]<12 or grp[i]>1 or ax<0 or abs(n[ax])<.9995: continue
        j=o[st[i]]; at=float(P[ys[j],xs[j],ax]); room=mats[mt[i]] in('plaster','stone','wood','tile','dark') and P[ys[o[st[i]:st[i+1]]],xs[o[st[i]:st[i+1]]],2].mean()<-7.84 and at<13. if ax!=0 else P[ys[j],xs[j],2]<-7.6 and at<12.8
        mk='wall' if mats[mt[i]] in('plaster','stone') else mats[mt[i]]; keys.setdefault((ax,int(np.sign(n[ax])),round(at/.012),mk,bool(room)),[]).append(i)
    for (ax,sg,_,mk,room),L_ in keys.items():
        t=np.concatenate([o[st[i]:st[i+1]] for i in L_]); Y,X=ys[t],xs[t]; p=P[Y,X]; u_,v_=[k for k in range(3) if k!=ax]; u,v=p[:,u_],p[:,v_]; u0,v0=u.min(),v.min(); W_,H_=int((u.max()-u0)*PM)+3,int((v.max()-v0)*PM)+3
        if W_*H_>3e7: continue
        U,V=((u-u0)*PM+1).astype(np.float32),((v-v0)*PM+1).astype(np.float32); f=(np.round(V).astype(int)*W_+np.round(U).astype(int)); c=np.bincount(f,minlength=W_*H_).astype(np.float32); spl=lambda k:(np.bincount(f,weights=k,minlength=W_*H_)/np.maximum(c,1)).reshape(H_,W_).astype(np.float32)
        at=_*.012; far=ax==0 and (at>=10. or at<0) or np.median(p[:,0])>=9.4; Q=dict(ROOM if room else OUT); Q['broad']*=ax!=1 and not far and mk!='wood'                                   # on a floor or a sill the sun lies where the painter laid it; the end walls and the Story side are the paintings' own
        g_,a_=F.get(mk if mk!='wall' else 'plaster',F['plaster']); 
        if room and ax==2 and sg<0 and mk=='wall': g_,a_=.85,float(np.log(.262)-.85*np.log(.294))      # the side towards the room: as the Films painting has it on the pier it shows
        e=(env+Q['sun']*sun)[Y,X]; k=(c>0).reshape(H_,W_).astype(np.float32); l=spl(np.log(np.maximum(L[Y,X],.003))); e=np.log(nb(spl(e),k,1.2)+.01); ow=spl(own[Y,X])
        solid_=nb(k,np.ones_like(k),1.) ; lb,eb=nb(l,k,.24*PM),nb(e,k,.24*PM); ls,es=nb(l,k,.03*PM),nb(e,k,.02*PM); r=lb-a_-g_*eb
        if (mk if mk!='wall' else 'plaster') not in F: r=r-np.median(r[k>0])
        want=g_*(es-eb); have=np.minimum(ls-lb,0); extra=np.minimum(want-have,0)*(want<-.03)
        free=1-np.clip(nb(cv2.dilate((ow>.35).astype(np.float32),np.ones((3,3),np.uint8)),np.ones_like(k),.08*PM)*1.8,0,1); lg=np.clip(-Q['broad']*r+Q['fine']*extra,np.log(Q['lo']),np.log(Q['hi']))*free
        take=lambda z_:cv2.remap(z_.astype(np.float32),U.reshape(1,-1)[:,:] if len(U)<32000 else U[None],V[None],cv2.INTER_LINEAR)[0] if len(U)<32000 else np.concatenate([cv2.remap(z_.astype(np.float32),U[None,s:s+30000],V[None,s:s+30000],cv2.INTER_LINEAR)[0] for s in range(0,len(U),30000)])
        W2=nb(k,np.ones_like(k),.8); lg2=nb(lg,k,.8); G[Y,X]=np.exp(take(lg2)); T[Y,X]=take(r)
    return G,T,F
def apply(A,G,I):
    """onto the page at its full size: soft between its texels, and carried a little past every piece's edge"""
    h,w=I.shape; on=(I>=0); g=np.where(on,np.log(np.maximum(G,.05)),0).astype(np.float32); k=on.astype(np.float32)
    for _ in range(3): a=cv2.blur(g*k,(3,3)); b=cv2.blur(k,(3,3)); n=(k<.5)&(b>.01); g=np.where(n,a/np.maximum(b,1e-6),g); k=np.where(n,1,k)
    H,W=A.shape[:2]; out=A.copy()
    for y0 in range(0,H,512):
        y1=min(y0+512,H); yy,xx=np.mgrid[y0:y1,0:W].astype(np.float32); m=np.exp(cv2.remap(g,(xx+.5)*w/W-.5,(yy+.5)*h/H-.5,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)); c=A[y0:y1].astype(np.float32)/255; ch=np.abs(m-1)>.004
        if ch.any(): z=srgb(lin(c)*m[...,None]**HUE); out[y0:y1]=np.where(ch[...,None],np.clip(z*255+.5,0,255),A[y0:y1]).astype(np.uint8)
    return out
if __name__=='__main__':
    import time; t0=time.time(); d=np.load(R+'grey/light_page.npz'); b=np.load(R+'grey/light_bake.npz'); wz=np.load(R+'grey/light_whose.npz'); A=cv2.imread(R+'out/_a_done.png')[...,:3]; G,T,F=gain(A,d,b,wz); on=d['I']>=0; print('gain pct',np.percentile(G[on],[1,10,25,50,75,90,99]).round(2),round(time.time()-t0,1),'s'); np.savez_compressed(R+'grey/light_gain.npz',gain=G.astype(np.float16),res=T.astype(np.float16))
    if len(sys.argv)<2: cv2.imwrite(R+'out/_a_lit.png',apply(A,G,d['I'])); print('page lit',round(time.time()-t0,1),'s')
