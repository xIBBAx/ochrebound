# soffit.py (part of after.py) : the inside of the loggia's arches, unrolled: up the picture runs the way along the arch from its western springing, across it the depth of the wall.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from masonry import *
ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1))
G=lambda q,s:cv2.GaussianBlur(q.astype(np.float32),(0,0),s)
XC=(1.12,4.27,7.42,10.57); RAD=1.35
class Arch:
    def __init__(s,pg,bay,pm,z0=-8.36,z1=-7.84,s0=0.,s1=np.pi*RAD):
        s.pg,s.xc,s.PM,s.z0,s.s1=pg,XC[bay],pm,z0,s1; s.h,s.w=int((s1-s0)*pm),int((z1-z0)*pm); yy,xx=np.mgrid[0:s.h,0:s.w].astype(np.float32); s.S=s1-(yy+.5)/pm; s.Z=z0+(xx+.5)/pm; s.L=[]
        for i in range(pg.isl.max()+1):
            if pg.st[i+1]-pg.st[i]<3 or pg.tg[i]!=0 or pg.ms[pg.tm[i]] not in('plaster','stone'): continue
            idx=pg.order[pg.st[i]:pg.st[i+1]]; n=pg.n[idx[0]].astype(np.float64)
            if abs(n[2])>.05: continue
            P=pg.v[idx].astype(np.float64)
            if P[:,1].min()<4.545 or abs(P[:,0]-s.xc).max()>RAD+.03 or P[:,2].min()<-8.37 or P[:,2].max()>-7.83 or np.abs(np.hypot(P[:,0]-s.xc,P[:,1]-4.55)-RAD).max()>.03: continue
            s.L.append((i,P,pg.uv[idx]*[pg.W,pg.H]-.5,n/np.linalg.norm(n)))
        s.L.sort(key=lambda k:np.arctan2(k[1][:,1].mean()-4.55,s.xc-k[1][:,0].mean()))
    def at(s,X): return np.arctan2(X[...,1]-4.55,s.xc-X[...,0])*RAD,X[...,2]      # (along the arch, z)
    def spots(s,P,n):
        t=s.S/RAD; d=np.stack([-np.cos(t),np.sin(t)],-1); D=((P[:,:2]-[s.xc,4.55])@n[:2]).mean(); r=D/np.where(np.abs(d@n[:2])<1e-6,1e-6,d@n[:2]); return np.stack([s.xc+d[...,0]*r,4.55+d[...,1]*r,s.Z],-1),s.at(P)
    def read(s,img):
        out=np.zeros((s.h,s.w,3),np.float32); s.on=np.zeros((s.h,s.w),bool); s.who=np.full((s.h,s.w),-1,np.int32)
        for i,P,U,n in s.L:
            X,(a,z)=s.spots(P,n); m=(s.S>=a.min()-1e-4)&(s.S<=a.max()+1e-4)&(s.Z>=z.min())&(s.Z<=z.max())
            if not m.any(): continue
            C=P.mean(0); K,*_=np.linalg.lstsq(np.c_[P-C,np.ones(len(P))],U,rcond=None); u=np.concatenate([X-C,np.ones(X.shape[:2]+(1,))],-1)@K; o=cv2.remap(img,u[...,0].astype(np.float32),u[...,1].astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); out[m]=o[m]; s.on|=m; s.who[m]=i
        return out
    def write(s,A,new,w):
        for i,P,U,n in s.L:
            T=Texels(s.pg,i,3); a,z=s.at(T.X); x,y=((z-s.z0)*s.PM-.5).astype(np.float32),((s.s1-a)*s.PM-.5).astype(np.float32); lv=max(s.PM/T.dens,1); g=lambda k:cv2.GaussianBlur(k,(0,0),.45*lv) if lv>1.3 else k
            k=cv2.remap(g(w.astype(np.float32)),x,y,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)*(y>-.5)*((y<s.h-.5)|(s.s1-s.h/s.PM<.01))
            if k.max()<.003: continue
            lay(A,T,cv2.remap(g(new.astype(np.float32)),x,y,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE),k)
def quilt(e,box,ov,step,src,seed,lp,tries=5000,side='left'):              # a strip that has no paint of its own gets the grain, the flakes and the cracks of other places of the same plaster, each piece chosen
    y0,y1,x0,x1=box; H,W=e.shape[:2]; known=np.ones((H,W),bool); known[y0:y1,x0:x1]=False      # to go on from what is there, joined along the least visible line; the light on the strip is that of the paint beside it
    L=G(e,lp); D=e-L; Lx=spread(e,known,lp); out=D.copy(); rng=np.random.default_rng(seed); ok=cv2.integral((~src).astype(np.uint8)); bx0=x0-(ov if side=='left' else 0); by0=y0-(ov if side=='top' else 0); done=np.zeros((H,W),bool); done[known]=True
    along=range(by0,y1,step) if side=='left' else range(bx0,x1,step)
    for q in along:
        r=(q,min(q+step+ov,y1),bx0,x1) if side=='left' else (by0,y1,q,min(q+step+ov,x1)); h,w=r[1]-r[0],r[3]-r[2]
        if h<8 or w<8: continue
        m=done[r[0]:r[1],r[2]:r[3]]; t=out[r[0]:r[1],r[2]:r[3]]; best=[]; f=3; ms=m[::f,::f]; ts=t[::f,::f]
        for sy,sx in zip(rng.integers(0,H-h,tries),rng.integers(0,W-w,tries)):
            if ok[sy+h,sx+w]-ok[sy,sx+w]-ok[sy+h,sx]+ok[sy,sx]>0: continue
            best.append((float((((D[sy:sy+h:f,sx:sx+w:f]-ts)**2).sum(-1)*ms).sum()),sy,sx))
        best.sort(); c,sy,sx=best[0]; p=D[sy:sy+h,sx:sx+w]; er=((p-t)**2).sum(-1); er=G(er,1.)+1.; k=np.ones((h,w),np.float32)
        if side=='left': path=seam(er[:,:ov].T); k*=np.clip((np.arange(w)[None]-path[:,None])/3.+.5,0,1)
        else: path=seam(er[:ov]); k*=np.clip((np.arange(h)[:,None]-path[None])/3.+.5,0,1)
        if q>along.start:
            if side=='left': path=seam(er[:ov]); k*=np.clip((np.arange(h)[:,None]-path[None])/3.+.5,0,1)
            else: path=seam(er[:,:ov].T); k*=np.clip((np.arange(w)[None]-path[:,None])/3.+.5,0,1)
        k=np.where(m,k,1)[...,None]; out[r[0]:r[1],r[2]:r[3]]=t*(1-k)+p*k; done[r[0]:r[1],r[2]:r[3]]=True
    z=np.zeros((H,W),np.float32); z[y0:y1,x0:x1]=1; z=G(cv2.dilate(z,np.ones((ov,ov),np.uint8)),ov*.35); return np.clip(out+L*(1-z[...,None])+Lx*z[...,None],0,255),np.abs(out-D).max(-1)>.5
def level(e,a,rows,far=.13):                                              # where one flat stretch of the arch ends and the next begins the paint had stepped: both sides come to meet
    pm=a.PM
    for r in rows:
        y=int(round((a.s1-r)*pm)); w=int(.035*pm); f=int(far*pm)
        if y-f<0 or y+f>e.shape[0]: continue
        up=np.log(np.maximum(np.median(e[y-w-3:y-3],0),6)); dn=np.log(np.maximum(np.median(e[y+3:y+w+3],0),6)); d=cv2.GaussianBlur((up-dn).astype(np.float32)[None],(0,0),.05*pm)[0]; d=np.clip(d,-.25,.25)
        k=np.clip(1-np.arange(f)/f,0,1)**1.5; e[y-f:y]*=np.exp(-d[None]*.5*k[::-1,None,None]); e[y:y+f]*=np.exp(d[None]*.5*k[:,None,None])
    return e
def own(A,pg):                                                            # the arch over whoever stands at the parapet
    a=Arch(pg,2,1000); e=a.read(A); S,Z,pm=a.S,a.Z,a.PM; at=lambda s_,z_:look(e,((z_-a.z0)*pm-.5).astype(np.float32),((a.s1-s_)*pm-.5).astype(np.float32)); X=np.stack([S,Z,0*S],-1); mix=lambda p,q,w:p*(1-w[...,None])+q*w[...,None]; end=a.s1; h,w_=S.shape; W=np.zeros(S.shape,np.float32)
    # two layers of plaster met in a ruled line: the lower one ends in a broken edge, as they all do here
    l=3.572+.026*(noise(X*[0,1,0],14,7)-.5)*2+.011*(noise(X*[0,1,0],45,8)-.5)*2; lo=at(np.minimum(S,2*3.550-S),Z); hi=at(np.maximum(S,2*3.572-S),Z); near=ss(3.44,3.48,S)*ss(3.72,3.68,S); n=np.where((S<l)[...,None],lo,hi); d=S-l; n=n*(1-.40*(.35+.65*noise(X,30,4))*np.exp(-(d/.0019)**2)-.10*np.exp(-np.maximum(d,0)/.012)*(d>0))[...,None]*(1+.07*np.exp(-((d+.007)/.004)**2))[...,None]; e=mix(e,n,near); W=np.maximum(W,near)
    # the last centimetres along the outer edge had been put on in straight pieces, and at the foot stood a line and a smudge of a capital painted higher than ours
    bad=(Z>-7.918)|((Z>-7.945)&(S>3.85))|(S<.115)|(S>4.19)|((S>3.2)&(S<3.9)); red=(e[...,2]-e[...,0]*1.0>118)&(e[...,1]<150); src=~(bad|cv2.dilate(red.astype(np.uint8),np.ones((9,9)))>0)&(Z>-8.32)
    y=lambda s_:int(round((end-s_)*pm)); x=lambda z_:int(round((z_-a.z0)*pm)); e,w=quilt(e,(y(.114),h,0,w_),34,210,src,2,70,side='top'); W=np.maximum(W,w); e,w=quilt(e,(0,h,x(-7.918),w_),30,190,src,5,60); W=np.maximum(W,w)
    b=G(((e[...,2]-e[...,0]>118)&(e[...,1]<150)).astype(np.float32),1.6); k=(1-np.abs(2*b-1))*ss(-7.945,-7.938,Z)*ss(-7.900,-7.906,Z)*ss(2.80,2.86,S)*ss(3.32,3.26,S); e=e*(1-.55*k*(.6+.4*noise(X,40,9)))[...,None]; W=np.maximum(W,np.clip(k*2,0,1))      # the bricks end under their own inked edge
    e=e*(1-.42*np.exp(-S/.020)-.30*np.exp(-np.maximum(end-S,0)/.020))[...,None]; e=e*(1-.34*np.exp(-np.maximum(-7.85-Z,0)/.0035))[...,None]; W=np.maximum(W,np.clip(np.exp(-S/.020)*3+np.exp(-np.maximum(end-S,0)/.020)*3+np.exp(-np.maximum(-7.85-Z,0)/.0035)*3,0,1))
    a.write(A,np.clip(e,0,255),np.clip(G(cv2.dilate(W,np.ones((7,7),np.uint8)),1.5),0,1))
def next_(A,pg):                                                          # the next one to the west: its near half is in the Films painting's right margin, and stopped being that painting at the painting's frame
    u_=Arch(pg,1,700,s0=1.2,s1=3.45); o=u_.read(A); n=level(o.copy(),u_,[.2356*k for k in range(7,14)]); u_.write(A,np.clip(n,0,255),((np.abs(n-o).max(-1)>.4)&u_.on).astype(np.float32)); a=Arch(pg,1,800,s1=1.9); e=a.read(A); S,Z,pm=a.S,a.Z,a.PM; X=np.stack([S,Z,0*S],-1); V=View('films'); Q=np.zeros(S.shape+(3,),np.float64); t=S/RAD; Q[...,0]=a.xc-RAD*np.cos(t); Q[...,1]=4.55+RAD*np.sin(t); Q[...,2]=Z; u,v,z=V.project(Q); inn=np.minimum((1-u)*1.7778,v); k=ss(.040,.014,inn)*ss(1.72,1.50,S)      # 1 where that painting ends
    med=lambda m:np.median(e[m],0); yel=e[...,2]-e[...,0]; box=lambda s0,s1_,z0,z1:(S>s0)&(S<s1_)&(Z>z0)&(Z<z1); lit=np.percentile(e[box(.38,.60,-8.26,-8.19)],62,axis=0); dim=med(box(.80,.96,-8.32,-8.24)); up=med(box(1.62,1.88,-8.30,-7.90)); print('soffit: lit',lit.round(),'in shade',dim.round(),'further up',up.round())
    b=Z+8.35; line=.490+1.06*b+.50*b*b+.016*(noise(X,7,5)-.5)*2+.006*(noise(X,26,6)-.5)*2; d=S-line                     # the edge of the sun goes on as he drew it: soft, with his orange rim
    sh=ss(-.004,.010,d); shade=dim+(up-dim)*ss(1.0,1.6,S)[...,None]; c=lit*(1-sh[...,None])+shade*sh[...,None]; rim_=np.exp(-((d+.012)/.013)**2)[...,None]; c=c*(1-rim_)+c*np.float32([.70,.86,1.0])*rim_; c=c*(1+.05*(G(np.random.default_rng(4).normal(0,1,S.shape),26)*26*1.8))[...,None]
    q=sheets.plaster(np.stack([Z*1.+.0,S,0*S],-1),(0,0,1),pm,(9.35,3.1)).astype(np.float32); c=c*np.clip(1+tone(q,.12*pm)/np.maximum(G(q,.12*pm),20)*.95,.45,1.25)
    c=c*(1-.38*np.exp(-np.maximum(-7.85-Z,0)/.004)-.30*np.exp(-np.maximum(Z+8.35,0)/.0035))[...,None]; c=c*(1-.42*np.exp(-S/.020))[...,None]
    # the ivy that hangs across that frame keeps its leaves whole, and two more hang where it left off
    y2=(e[...,1]+e[...,2])/2-e[...,0]; leaf=ss(.44,.54,y2/np.maximum(e.max(-1),24))*(S<.55); leaf=np.maximum(leaf,cv2.dilate((leaf>.5).astype(np.uint8),np.ones((5,5),np.uint8))*ss(125,80,e.mean(-1))); leaf=G(cv2.morphologyEx((leaf>.4).astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5),np.uint8)),.8); k=k*(1-leaf*ss(.010,.016,inn)); o=e*(1-k[...,None])+c*k[...,None]; h,w=S.shape; q=lambda x_,y_:(int((x_/1500-.01+.01)*pm),int(h-(930-y_)/1500*pm))
    for (x0,y0,x1,y1),(dx,dy),fl in(((214,676,334,806),(88,52),1),((80,498,242,650),(188,262),1),((214,676,334,806),(168,118),0)):
        (a0,b0),(a1,b1)=q(x0,y0),q(x1,y1); d0,d1=int(dx/1500*pm),int(dy/1500*pm); p=e[b0:b1,a0:a1].copy(); m=leaf[b0:b1,a0:a1].copy(); g=np.minimum(np.minimum(np.arange(m.shape[1])[None],np.arange(m.shape[1])[None,::-1]),np.minimum(np.arange(m.shape[0])[:,None],np.arange(m.shape[0])[::-1,None])); m=m*np.clip(g/2.,0,1)
        if fl: n_,lb,st,_=cv2.connectedComponentsWithStats((m>.4).astype(np.uint8)); m=m*(cv2.dilate((lb==1+int(np.argmax(st[1:,4]))).astype(np.uint8),np.ones((3,3)))>0)
        ty,tx=b0+d1,a0+d0; hh=min(m.shape[0],h-ty); ww=min(m.shape[1],w-tx)
        if hh<4 or ww<4: continue
        full=np.zeros((h,w),np.float32); full[ty:ty+hh,tx:tx+ww]=m[:hh,:ww]; sd=G(cv2.warpAffine(full,np.float32([[1,0,-int(.008*pm)],[0,1,int(.010*pm)]]),(w,h)),.004*pm)*.38; o=o*(1-sd[...,None]*np.float32([.55,.80,.90])); pic=np.zeros((h,w,3),np.float32); pic[ty:ty+hh,tx:tx+ww]=p[:hh,:ww]; o=o*(1-full[...,None])+pic*full[...,None]; k=np.maximum(k,np.maximum(full,sd))
    a.write(A,np.clip(o,0,255),(k>.004).astype(np.float32))
def run(A,pg,q): own(A,pg); next_(A,pg)
if __name__=='__main__':                                                  # soffit.py PAGEFILE OUT.jpg [px per m]: all four, side by side
    pg=Page(); A=cv2.imread(sys.argv[1])[...,:3]; pm=float(sys.argv[3]) if len(sys.argv)>3 else 420; o=[]
    for b in range(4):
        a=Arch(pg,b,pm); e=a.read(A); e[~a.on]=(60,0,60); e=np.ascontiguousarray(e.clip(0,255).astype(np.uint8)); e=cv2.copyMakeBorder(e,4,4,44,6,cv2.BORDER_CONSTANT); print(b,[(i,pg.ms[pg.tm[i]],round(float(a.at(P)[0].min()),2),round(float(a.at(P)[0].max()),2)) for i,P,U,n in a.L][:4],len(a.L))
        for t in np.arange(0,4.3,.2): y=int(4+(a.s1-t)*pm); cv2.putText(e,'%.1f'%t,(2,y+4),0,.42,(255,255,255),1); cv2.line(e,(38,y),(43,y),(255,255,255),1)
        o.append(e)
    cv2.imwrite(sys.argv[2],np.hstack(o),[1,94])
