# bake.py [atlas] [cube] [seen] : from the finished paintings to what the engine draws
#   out/atlas.png  8192x4096 rgba  every near, mid and ext surface (alpha: the oak's card)
#   out/sky_<px|nx|py|ny|pz|nz>.png 2048  the far world from the hub (Unity cube faces)
#   out/seen.npy   4 x 540 x 960 float16  1/depth of what each view painting shows; under the live street, of what stands behind it
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
import gc
os.makedirs(R+'out',exist_ok=True); what=sys.argv[1:] or ['seen','cube','atlas']; SRC=NODES+BRIDGES+FACES; HUB=np.array(N['wander']['eye'])
VW={v:View(v) for v in SRC}
def pushpull(img,w):                                                      # fill what is not painted from what is, coarse to fine
    H,W=w.shape
    if min(H,W)<=2: return np.broadcast_to((img*w[...,None]).sum((0,1))/max(w.sum(),1e-6),img.shape).astype(np.float32)
    h,k=(H+1)//2,(W+1)//2; a=cv2.resize(img*w[...,None],(k,h),interpolation=cv2.INTER_AREA); b=cv2.resize(w,(k,h),interpolation=cv2.INTER_AREA); c=a/np.maximum(b,1e-6)[...,None]; c=c.reshape(h,k,-1)
    lo=pushpull(c,np.minimum(b*2,1)); up=cv2.resize(lo,(W,H),interpolation=cv2.INTER_LINEAR).reshape(img.shape); return (img*w[...,None]+up*(1-w[...,None])).astype(np.float32)
IM={}
for v in NODES+BRIDGES: IM[v]=cv2.imread(R+f'up/{v}.png')                      # at their full size: a page that is softer than the paintings gives itself away
def gloom(v,shape):
    """the three-light window in the Story painting: its dark openings are wider than the built ones, so their gloom would lie on the stone beside them"""
    if v!='story': return np.zeros(shape,bool)
    h,w=shape; z=VW[v].depth()['near']; P=VW[v].points(np.where(z>1e3,1e3,z)); g=cv2.cvtColor(cv2.resize(IM[v],(w,h),interpolation=cv2.INTER_AREA),cv2.COLOR_BGR2GRAY).astype(np.float32); m=((cv2.GaussianBlur(g,(0,0),1.2)<74)&VW[v].layers()['near']&(P[...,0]>9.2)&(P[...,0]<12.4)&(P[...,1]>4.3)&(P[...,2]>-8.6)&(P[...,2]<-7.8)).astype(np.uint8)
    m=cv2.morphologyEx(m,cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9))); return cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(17,17)))>0
LV={}
def shown(v,u,vv,fine=None):                                                # a painting at (u,v); fine: how many of its points fall on one of ours (then it is read from a smaller one, so nothing flickers)
    if fine is None: return sample(IM[v],u,vv).astype(np.float32)
    if v not in LV: LV[v]=[IM[v]]+[cv2.resize(IM[v],None,fx=.5**k,fy=.5**k,interpolation=cv2.INTER_AREA) for k in(1,2,3)]
    l=np.clip(np.log2(np.maximum(fine,1e-3)),0,3); out=np.zeros(u.shape+(3,),np.float32)
    for k in range(4):
        w=np.clip(1-np.abs(l-k),0,1)
        if (w>0).any(): i=np.nonzero(w>0); out[i]+=w[i][:,None]*sample(LV[v][k],u[i],vv[i],cv2.INTER_CUBIC if k==0 else cv2.INTER_LINEAR)
    return out
LOOSE=(((4.30,2.15,-12.2),(5.66,3.95,-10.78)),((1.97,2.15,-11.25),(2.97,2.6,-10.74)),((2.34,5.13,-13.61),(2.73,6.45,-13.14)))      # the lens, the stool, the hanging lamp: what stands behind them must not keep their outline
def loose(v,z):
    P=VW[v].points(np.where(z>1e4,1e4,z)); m=np.zeros(z.shape,bool)
    for a_,b_ in LOOSE: m|=((P>np.array(a_)-.03)&(P<np.array(b_)+.03)).all(-1)
    return m
WT={v:1. for v in NODES}; WT.update({v:.12 for v in BRIDGES}); WT.update({v:.0004 for v in FACES})      # the views first; between them the paintings made for the way; the hub's faces last
def broken(s,near):                                                      # where a surface ends: 1/depth is a straight line across any flat thing
    l=np.zeros_like(s); l[:,1:-1]=np.abs(s[:,2:]+s[:,:-2]-2*s[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(s[2:]+s[:-2]-2*s[1:-1])); return (l>.012*np.maximum(s,.02))&near
MS={}
for v in SRC:                                                            # trust: away from silhouettes, the frame and the live street
    L=VW[v].layers(); MS[v]={}
    for k in('near','ext','far'):
        H_,W_=L[k].shape; m=np.zeros((H_+2,W_+2),np.uint8); g=L[k].copy()
        if v in FACES: g&=cv2.resize(cv2.imread(R+f'paint/{v}_ok.png',0),(W_,H_),interpolation=cv2.INTER_AREA)>250
        m[1:-1,1:-1]=g; d=cv2.distanceTransform(m,cv2.DIST_L2,5)[1:-1,1:-1]; z=VW[v].depth()[k]; z=np.where(z>1e5,1e4,z); away=(z>18)&(k!='far')      # so far off every eye sees it alike: the paint is good to its very edge
        w=(np.where(away,np.clip((d-1.5)/3,0,1),np.clip((d-4)/6,0,1)) if k!='far' else np.clip((d-14)/18,0,1)).astype(np.float32)
        e=(np.abs(cv2.Laplacian(z,cv2.CV_32F))>.06*np.minimum(z,1e4)).astype(np.uint8) if k!='far' else np.zeros_like(m[1:-1,1:-1]); d=cv2.distanceTransform(1-e,cv2.DIST_L2,5); w*=np.where(away,np.clip((d-.5)/2,0,1),np.clip((d-1.5)/4,0,1))
        if k!='far': d=cv2.distanceTransform(1-broken((1/np.maximum(z,1e-3)).astype(np.float32),g).astype(np.uint8),cv2.DIST_L2,5); w*=np.where(away,np.clip((d-1.5)/3,0,1),np.clip((d-4)/6,0,1))
        if v not in FACES and k=='near':
            o_=loose(v,z)
            if o_.any(): w=w*(o_|(cv2.dilate(o_.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(33,33)))==0))
        if v not in('west','sound') and k=='near': w=w*rebuilt(VW[v].points(z))
        w=w*same(v,w.shape)
        if k=='near': gl_=gloom(v,w.shape); w=w*~gl_; (print('gloom on the window stone %.2f%%'%(100*gl_.mean())) if gl_.any() else None)
        if v=='story' and k=='near': w=w*~ledge(VW[v])                    # it paints the ledge's outer face where the sill's top lies
        if k=='far': w=w*~fringe(v,w.shape,4)                               # tiles and ivy that stand out before the sky are not the sky
        if v not in FACES: yy=np.minimum(np.arange(H_),np.arange(H_)[::-1])[:,None]; xx=np.minimum(np.arange(W_),np.arange(W_)[::-1])[None]; w*=np.clip(np.minimum(yy,xx)/40.,0,1)
        MS[v][k]=w.astype(np.float32)
def gather(P,n,layer,tol=.012,dens=None):
    num=np.zeros(P.shape[:-1]+(3,),np.float32); den=np.zeros(P.shape[:-1],np.float32); tr=np.zeros_like(den); gather.px=px=np.zeros_like(den)      # tr: the best trust any of them has here; px: the most picture points a metre
    for v in SRC:
        w=VW[v]; u,vv,z,ok=visible(w,layer,P,tol=tol); a=np.where(ok,sample(MS[v][layer],u,vv),0); q=quality(w,P,n) if n is not None else np.full(a.shape,1/w.t)
        W=(a*np.maximum(q,1e-3)**7*WT[v]).astype(np.float32); k=W>0; tr=np.maximum(tr,a); np.maximum(px,np.where(a>.3,q*IM[v].shape[0]/2,0),out=px)
        if k.any(): num+=W[...,None]*shown(v,u,vv,None if dens is None or n is None else q*IM[v].shape[0]/2/dens); den+=W
    return num,den,tr
def part(f):                                                              # what the four views already paint of this face
    F=VW[f]; z=F.depth(); L=F.layers(); h,w=z['near'].shape; out=np.zeros((h,w,3),np.float32); cov=np.zeros((h,w),np.float32)
    for k in('near','ext','far'):
        d=np.where(z[k]>1e4,4000.,z[k]); P=F.points(d); num=np.zeros_like(out); den=np.zeros_like(cov)
        for v in NODES:
            V=VW[v]; u,vv,zz=V.project(P); ok=(zz>.02)&(u>0)&(u<1)&(vv>0)&(vv<1); q=V.depth()[k]; q=np.where(q>1e4,4000,q); ok&=np.abs(sample(q,u,vv,cv2.INTER_NEAREST)-zz)<(.02*zz+.012 if k!='far' else .25*zz); a=np.where(ok,sample(MS[v][k],u,vv),0).astype(np.float32); num+=a[...,None]*sample(IM[v],u,vv); den+=a
        m=L[k]; out[m]=(num/np.maximum(den,1e-6)[...,None])[m]; cov[m]=np.minimum(den,1)[m]
    return out,cov
for f in FACES:                                                          # a face is the paint between the views: its broad colour follows theirs
    raw=cv2.imread(R+f'paint/{f}.png'); p=cv2.resize(raw,(1080,1080),interpolation=cv2.INTER_AREA).astype(np.float32); a,m=part(f); L=VW[f].layers(); ok=cv2.resize(cv2.imread(R+f'paint/{f}_ok.png',0),(1080,1080),interpolation=cv2.INTER_AREA)>250; m=(m>.6)&ok
    out=np.zeros_like(p)
    for g in(L['near'],L['ext'],L['far']):
        k=(m&g).astype(np.float32); b=cv2.GaussianBlur(k,(0,0),12); d=cv2.GaussianBlur((a-p)*k[...,None],(0,0),12)/np.maximum(b,1e-3)[...,None]; w=((b>.3)&g).astype(np.float32)
        if w.sum()<400: continue
        s=pushpull(d,w); far=cv2.distanceTransform((w<.5).astype(np.uint8),cv2.DIST_L2,5); s*=np.exp(-far/300.)[...,None]; out[g]=s[g]
    out=np.clip(cv2.GaussianBlur(out,(0,0),4),-60,60); q=cv2.resize(cv2.imread(R+f'up/{f}.png') if os.path.exists(R+f'up/{f}.png') else raw,(1880,1880),interpolation=cv2.INTER_AREA).astype(np.float32); IM[f]=np.clip(q+cv2.resize(out,(1880,1880)),0,255); print(f,'seen by the views %.0f%%, colour pull rms %.1f'%(100*m.mean(),np.sqrt((out**2).mean())),flush=True)
if 'seen' in what:                                                        # 1/depth of what each view surely shows (NONE along every outline); and the least and most of it close by
    NONE=9.; o=[];sp=[];A2=[];B2=[]; disc=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1))
    for v in NODES:
        V=VW[v]; z=V.depth(); L=V.layers(); s=np.where(L['near'],1/np.maximum(z['near'],1e-3),np.where(L['ext'],1/np.maximum(z['ext'],1e-3),1e-4)).astype(np.float32); solid=L['near']|L['ext']
        leaf=getattr(V,'leaf',np.zeros_like(solid)); u8=lambda m:m.astype(np.uint8)
        edge=(broken(s,solid)|(cv2.morphologyEx(u8(solid),cv2.MORPH_GRADIENT,np.ones((3,3),np.uint8))>0)); near=edge&~(cv2.dilate(u8(leaf),disc(4))>0)
        sure=s.copy(); sure[solid&(cv2.dilate(u8(near),disc(5))>0)&~leaf]=NONE; sure[(cv2.dilate(u8(solid|L['live']),disc(14))>0)&~solid]=NONE
        over=fringe(v,s.shape,3)&~solid; sure[over]=NONE
        if v=='sound':                                                    # a creeper hangs out past its wall: seen only from where it was painted, or it would hang in the sky
            p_=cv2.resize(cv2.imread(R+'out/sound.png'),(s.shape[1],s.shape[0]),interpolation=cv2.INTER_AREA).astype(int); o_=(~solid)&(p_[...,0]<165)&(p_[...,0]<p_[...,2]+8)&(np.arange(s.shape[1])[None]<.88*s.shape[1]); over|=(cv2.dilate(u8(o_),disc(6))>0)&~solid; sure[over]=NONE; print('hanging past the walls %.2f%%'%(100*over.mean()))
        gl_=gloom(v,s.shape); sure[gl_]=NONE
        lo=cv2.erode(s,disc(16)); hi=cv2.dilate(s,disc(16)); h,w=s.shape; card=fringe(v,s.shape,2); lo=np.where(card,np.maximum(lo,.02),lo); lo=lo[:h//4*4,:w//4*4].reshape(h//4,4,w//4,4); lo=np.where((card[:h//4*4,:w//4*4].reshape(h//4,4,w//4,4)).any((1,3)),np.maximum(lo.min((1,3)),.02),lo.min((1,3)));      # not even on the painter's own spot does the sky show what its cards show
        hi=hi[:h//4*4,:w//4*4].reshape(h//4,4,w//4,4).max((1,3))
        # elsewhere along the street: the room (near) and the far world only. The street's own things, its people and the giant stand where they stand
        n_=L['near']; q_=z['near']; s2=np.where(n_,1/np.maximum(q_,1e-3),1e-4).astype(np.float32); gone=L['ext']|L['live']
        if v=='story': gone=np.zeros_like(gone)                          # its page has the whole distance on it (storyfar.py): whatever stood before that is not taken from there
        e2=(broken(s2,n_)|(cv2.morphologyEx(u8(n_),cv2.MORPH_GRADIENT,np.ones((3,3),np.uint8))>0)); sure2=s2.copy(); sure2[n_&(cv2.dilate(u8(e2),disc(5))>0)]=NONE; sure2[((cv2.dilate(u8(n_ if v=='story' else n_|L['ext']|L['live']),disc(14))>0)|gone|over)&~n_]=NONE
        sure2[gl_]=NONE; gone=gone|card; big=np.where(n_,s2,9.).astype(np.float32); small=np.where(n_,s2,0.).astype(np.float32); lo2=cv2.erode(big,disc(16)); hi2=cv2.dilate(small,disc(16)); fr=cv2.erode(u8(~gone),disc(16))>0; seefar=(cv2.dilate(u8(~n_&~gone),disc(16))>0)&fr; lo2=np.where(seefar,1e-4,lo2)
        lo2=lo2[:h//4*4,:w//4*4].reshape(h//4,4,w//4,4); hi2=hi2[:h//4*4,:w//4*4].reshape(h//4,4,w//4,4).max((1,3)); f2=seefar[:h//4*4,:w//4*4].reshape(h//4,4,w//4,4).all((1,3)); g2=np.where(lo2>1e-3,lo2,9.).min((1,3)); lo2=np.where(f2,1e-4,g2); A2.append(sure2[::2,::2][:540,:960]); B2.append(np.stack([lo2,hi2],-1))
        o.append(sure[::2,::2][:540,:960]); sp.append(np.stack([lo,hi],-1)); print('seen',v,'sure %.0f%%, outlines %.0f%%'%(100*(o[-1]<NONE).mean(),100*((o[-1]==NONE)).mean()))
    np.save(R+'out/seen.npy',np.array(o+A2,np.float16)); np.save(R+'out/span.npy',np.array(sp+B2,np.float16))
if 'cube' in what:
    # Unity cube faces: direction for (s right, t down) on each
    D={'px':lambda s,t:(1+0*s,-t,-s),'nx':lambda s,t:(-1+0*s,-t,s),'py':lambda s,t:(s,1+0*s,t),'ny':lambda s,t:(s,-1+0*s,-t),'pz':lambda s,t:(s,-t,1+0*s),'nz':lambda s,t:(-s,-t,-1+0*s)}
    S=2048; g=((np.arange(S)+.5)/S*2-1).astype(np.float32); s,t=np.meshgrid(g,g); res={};wt={}
    l0=json.load(open(R+'out/l0.json')) if os.path.exists(R+'out/l0.json') else None
    for f,fn in D.items():
        d=np.stack(fn(s,t),-1).astype(np.float32); V=VW['face_'+f]; u,vv,_=V.project(HUB+d*1.0); z=sample(V.depth()['far'],u,vv,cv2.INTER_NEAREST); z=np.where(z>1e4,4000,z)       # planar depth = depth along the face axis
        P=HUB+d*z[...,None]; num=np.zeros((S,S,3),np.float32); den=np.zeros((S,S),np.float32)
        for v in SRC:
            w=VW[v]; u,vv,zz=w.project(P); ok=(zz>.02)&(u>0)&(u<1)&(vv>0)&(vv<1); a=np.where(ok,sample(MS[v]['far'],u,vv),0).astype(np.float32)
            dz=sample(np.where(w.depth()['far']>1e4,4000,w.depth()['far']),u,vv,cv2.INTER_NEAREST); a*=np.abs(dz-zz)<.25*zz        # the same thing, not something behind it
            a=a*(1 if v in NODES else .02)
            if (a>0).any(): num+=a[...,None]*sample(IM[v],u,vv); den+=a
        res[f]=num/np.maximum(den,1e-9)[...,None]; wt[f]=np.clip(den*50,0,1); print('cube',f,'painted %.0f%%'%(100*(wt[f]>.5).mean()))
        np.save(R+f'out/_c_{f}.npy',np.concatenate([res[f],wt[f][...,None]*255],-1).astype(np.float16)); del num,den,P; gc.collect(); res[f]=wt[f]=None
if 'atlas' in what:
    q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v3,uv,nr,tri,grp,isl=q['v'],q['uv'],q['n'],q['tri'],q['group'],q['island']; names=['near','mid','ext']; mats=list(q['mats']); mt=q['mat']
    A=np.zeros((H,W,3),np.uint8); C=np.zeros((H,W),np.uint8); G=np.zeros((H,W),np.uint8); K=np.zeros((H,W),np.uint8)       # colour, trust, material+1, how fine the paint is here (128: as fine as the atlas)
    order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tisl=isl[tri[:,0]]; tg=np.zeros(isl.max()+1,int); tm=np.zeros(isl.max()+1,int); tg[tisl]=grp; tm[tisl]=mt; buf=[];nb=0
    def flush():
        global buf,nb
        for layer in('near','ext'):
            b=[x for x in buf if x[4]==layer]
            if not b: continue
            P=np.concatenate([x[0] for x in b]); n=np.concatenate([np.broadcast_to(x[1],x[0].shape) for x in b]); DN=np.concatenate([np.full(len(x[2]),x[6],np.float32) for x in b]); num,den,tr=gather(P,n,layer,dens=DN); col=num/np.maximum(den,1e-37)[...,None]; yy=np.concatenate([x[2] for x in b]); xx=np.concatenate([x[3] for x in b]); k=(tr>.05)&(den>0)
            A[yy[k],xx[k]]=np.clip(col[k]+.5,0,255).astype(np.uint8); C[yy[k],xx[k]]=255; G[yy,xx]=np.concatenate([np.full(len(x[2]),x[5]+1,np.uint8) for x in b]); K[yy,xx]=np.clip(gather.px/DN*128,0,255).astype(np.uint8)
        buf=[];nb=0
    for i in range(isl.max()+1):
        idx=order[st[i]:st[i+1]]
        if len(idx)<3: continue
        U=uv[idx]*[W,H]-.5; P=v3[idx].astype(np.float64); M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.floor(U.min(0)).astype(int)-2; x1,y1=np.ceil(U.max(0)).astype(int)+2; x0,y0=max(x0,0),max(y0,0); x1,y1=min(x1,W-1),min(y1,H-1)
        xx,yy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); xx,yy=xx.ravel(),yy.ravel(); X=np.c_[np.clip(xx,U[:,0].min(),U[:,0].max()),np.clip(yy,U[:,1].min(),U[:,1].max()),np.ones(len(xx))]@M
        buf.append((X.astype(np.float32),nr[idx[0]],yy,xx,'ext' if names[tg[i]]=='ext' else 'near',tm[i],1/max(np.linalg.norm(M[0]),1e-9))); nb+=len(xx)
        if nb>1500000: flush()
    flush()
    PM=150; mlist=[('wall_e',0,(1,0,0),3.7,(.06,5.0),(1.4,11.6),(0,655,60)),('wall_n',2,(0,0,-1),.06,(-4.1,-1.0),(1.4,8.4),(60,846,0))]        # picture, axis, facing, plane, along, height, crop (columns, first row)
    for name,ax,nn,at_,(u0,u1),(y0_,y1_),(cx0,cx1,ry) in mlist:
        pic=cv2.imread(R+f'concepts/out/{name}.png').astype(np.float32); Wp=int(round((u1-u0)*PM)); Hp=int(round((y1_-y0_)*PM)); hh=int(round((cx1-cx0)*Hp/Wp)); pic=pic[ry:ry+hh,cx0:cx1]; assert pic.shape[0]>=hh-2,(name,pic.shape,hh); pic=cv2.resize(pic,(Wp,Hp),interpolation=cv2.INTER_CUBIC)
        uu=u0+(np.arange(Wp)+.5)/PM; hy=y1_-(np.arange(Hp)+.5)/PM; UU,HY=np.meshgrid(uu,hy); X=np.stack([np.full_like(UU,at_),HY,UU],-1) if ax==0 else np.stack([UU,HY,np.full_like(UU,at_)],-1)
        num,den,tr=gather(X.astype(np.float32),np.broadcast_to(np.array(nn,np.float32),X.shape),'ext'); got=((tr>.35)&(den>0)).astype(np.uint8); got=cv2.morphologyEx(got,cv2.MORPH_OPEN,np.ones((25,25),np.uint8)); f=np.clip(cv2.distanceTransform(got,cv2.DIST_L2,5)/(.5*PM),0,1); f=f*f*(3-2*f); see=num/np.maximum(den,1e-37)[...,None]
        k=(f>.6).astype(np.float32)
        if k.sum()>4000: lowp=lambda q:cv2.GaussianBlur(q*k[...,None],(0,0),50)/np.maximum(cv2.GaussianBlur(k,(0,0),50),1e-3)[...,None]; b_=cv2.GaussianBlur(k,(0,0),50); D=pushpull(lowp(see-pic),(b_>.2).astype(np.float32)); D=cv2.GaussianBlur(D,(0,0),40); pic=np.clip(pic+np.clip(D,-45,45),0,255)
        fin=np.where(f[...,None]>0,see*f[...,None]+pic*(1-f[...,None]),pic); cv2.imwrite(R+f'out/_{name}.jpg',np.hstack([np.where(got[...,None]>0,see,0),fin]),[1,88]); cv2.imwrite(R+f'out/_{name}.png',np.clip(fin+.5,0,255).astype(np.uint8)); print(name,'the views show %.0f%% of it'%(100*got.mean()))      # walls.py puts it into the atlas
    print('atlas painted %.1f%% of used'%(100*(C>0).sum()/(G>0).sum()))
    cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C); cv2.imwrite(R+'out/_a_mat.png',G); cv2.imwrite(R+'out/_a_fine.png',K)
