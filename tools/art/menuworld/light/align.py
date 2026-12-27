# align.py : where a wall of the world ends and the painter drew no edge, or drew it a hand's breadth further on, a step in the lamps' light would show as a ruled line across his picture. As each painted
#   view sees it, the light near every such step is spread to wherever the paint goes on alike, and stops where the paint stops: a joint bilateral filter, the painting for its guide, never past the edge of a
#   thing that stands clear of what is behind it. Called by lampmap.py; alone: align.py OUT.jpg view [channel] shows before and after.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light'); sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/view2'); from page import *; import rp, json
VIEWS=['story','options','sound','films']; W2,H2=1920,1080; REACH=46; SOFT=20.; TINT=13.
def see(view,S,q,Pw,I,N):
    n=json.load(open(R+'blender/nodes.json'))[view]; pose=[n['yaw'],n['pitch'],*n['eye'],n['fov']]; y0=0
    yaw,pit,x,y,z,fov=pose; B=basis(dict(yaw=yaw,pitch=pit)); k=np.tan(np.radians(fov)/2); xx,yy=np.meshgrid((np.arange(W2)+.5)/W2*2-1,1-(np.arange(H2)+.5)/H2*2); d=np.stack([xx*k*16/9,yy*k,np.ones_like(xx)],-1).reshape(-1,3)@B.T; o=np.repeat(np.array([[x,y,z]],np.float32),len(d),0)
    r=S.run(o,d.astype(np.float32),output=1); p=r['primID']; h=p>=0; t=q['uv'][q['tri']]*[I.shape[1],I.shape[0]]-.5; uv=np.zeros((len(d),2),np.float32); a=t[p[h]]; u,v=r['u'][h][:,None],r['v'][h][:,None]; uv[h]=a[:,0]*(1-u-v)+a[:,1]*u+a[:,2]*v
    X=o+d*r['tfar'][:,None]; X[~h]=1e4; isl=np.full(len(d),-1); isl[h]=q['island'][q['tri'][p[h],0]]; f=lambda a:a.reshape((H2,W2)+a.shape[1:]); return f(uv),f(h),f(X.astype(np.float32)),f(isl),dict(eye=np.array([x,y,z]),B=B,k=k)
def at(A,x,y):
    x0,y0=np.minimum(np.floor(x).astype(int),A.shape[1]-2),np.minimum(np.floor(y).astype(int),A.shape[0]-2); u,v=(x-x0)[:,None].astype(np.float32),(y-y0)[:,None].astype(np.float32); return (A[y0,x0]*(1-u)+A[y0,x0+1]*u)*(1-v)+(A[y0+1,x0]*(1-u)+A[y0+1,x0+1]*u)*v
def inked(on,g):
    """how surely the painter drew the edges that run through the pixels `on`: across each, the paint's own step, taken as a mean along the edge (0 nothing, 1 a drawn edge)"""
    k=(25,25); b=lambda a:cv2.boxFilter(a.astype(np.float64),-1,k,normalize=False,borderType=cv2.BORDER_CONSTANT); Y,X=np.mgrid[0:H2,0:W2].astype(np.float64); n=np.maximum(b(on),1); mx,my=b(on*X)/n,b(on*Y)/n; xx,yy,xy=b(on*X*X)/n-mx*mx,b(on*Y*Y)/n-my*my,b(on*X*Y)/n-mx*my
    y,x=np.nonzero(on); th=.5*np.arctan2(2*xy[y,x],xx[y,x]-yy[y,x]); t=np.stack([np.cos(th),np.sin(th)],-1); a=np.stack([-t[:,1],t[:,0]],-1); prof=np.zeros((len(y),17,3),np.float32)
    for i,o in enumerate(range(-8,9)):
        for l in range(-14,15,2): qx,qy=x+a[:,0]*o+t[:,0]*l,y+a[:,1]*o+t[:,1]*l; prof[:,i]+=at(g,np.clip(qx,0,W2-1),np.clip(qy,0,H2-1))/15
    e=np.sqrt(((prof[:,3:]-prof[:,:-3])**2).sum(-1)).max(1); r=np.zeros((H2,W2),np.float32); r[y,x]=np.clip((e-6)/7,0,1); return r
def spread(L,guide,h,X,isl,N):
    """L (H,W,c) the light as this view sees it. Returns it spread, and how much of that each pixel is to take."""
    nn=N[np.maximum(isl,0)]; step=np.zeros((H2,W2),np.float32); cut=np.zeros((H2,W2),np.uint8)
    for ax in(0,1):
        a=(slice(None,-1),slice(None)) if ax==0 else (slice(None),slice(None,-1)); b=(slice(1,None),slice(None)) if ax==0 else (slice(None),slice(1,None)); D=X[b]-X[a]; off=np.minimum(np.abs((D*nn[a]).sum(-1)),np.abs((D*nn[b]).sum(-1))); far=(off>.10)|(h[a]!=h[b]); cut[a]|=far; cut[b]|=far
        j=np.where((isl[a]!=isl[b])&~far,np.abs(L[b]-L[a]).max(-1),0); step[a]=np.maximum(step[a],j); step[b]=np.maximum(step[b],j)
    on=step>.03
    if not on.any(): return L,np.zeros((H2,W2),np.float32)
    g=cv2.cvtColor(np.clip(cv2.GaussianBlur(guide,(0,0),1.3),0,255).astype(np.float32)/255,cv2.COLOR_BGR2LAB); drawn=inked(on,cv2.cvtColor(np.clip(cv2.GaussianBlur(guide,(0,0),.7),0,255).astype(np.float32)/255,cv2.COLOR_BGR2LAB)); drawn[(np.abs(X[...,0]-12.77)<.04)&(np.abs(X[...,2]+7.765)<.12)]=0; step=step*(1-drawn)      # where the painter drew this very edge the step is right; the corner of the house next door he never drew at all: bricks and ivy run over it
    box=lambda a:cv2.boxFilter(a.astype(np.float32),-1,(17,17),normalize=False,borderType=cv2.BORDER_CONSTANT); step=np.where(on,box(step*on)/np.maximum(box(on),1),0)                       # the same along the edge, not pixel by pixel
    d,lab=cv2.distanceTransformWithLabels((~on).astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); big=np.zeros(lab.max()+1,np.float32); big[lab[on]]=step[on]; m=np.clip((REACH-d)/(REACH*.6),0,1); m=m*m*(3-2*m)*np.clip((cv2.GaussianBlur(big[lab],(0,0),3)-.02)/.05,0,1); m[~h]=0
    cut=cv2.dilate(cut,np.ones((2,2),np.uint8)); yy,xx=np.nonzero(m>.01); gp=g[yy,xx]; s=np.zeros((len(yy),L.shape[2]),np.float32); w=np.zeros(len(yy),np.float32); rng=np.random.default_rng(3)
    n=220; i=np.arange(n)+.5; rad=REACH*np.sqrt(i/n); th=i*2.399963; T=[(0.,0.)]+list(zip(rad*np.cos(th),rad*np.sin(th)))
    for dx,dy in T:
        qx,qy=np.round(xx+dx).astype(int),np.round(yy+dy).astype(int); ok=(qx>=0)&(qx<W2)&(qy>=0)&(qy<H2); qx,qy=np.clip(qx,0,W2-1),np.clip(qy,0,H2-1); ok&=h[qy,qx]; k_=max(int(np.ceil(np.hypot(dx,dy)/2.8)),1)
        for t in range(1,k_):                                             # past the edge of something that stands clear nothing is taken
            f=t/k_; ok&=cut[np.clip(np.round(yy+dy*f).astype(int),0,H2-1),np.clip(np.round(xx+dx*f).astype(int),0,W2-1)]==0
        e=np.exp(-(dx*dx+dy*dy)/(2*SOFT*SOFT))*np.exp(-((g[qy,qx]-gp)**2).sum(-1)/(2*TINT*TINT))*ok; s+=L[qy,qx]*e[:,None]; w+=e
    o=L.copy(); o[yy,xx]=np.where(w[:,None]>1e-4,s/np.maximum(w,1e-4)[:,None],L[yy,xx]); return o,m
def align(C,Pw,I,N,only=None,say=True):
    """C (h,w,c): the light on the page as it is coded, a little past every piece's edge already. Every texel takes what the paintings that see it ask of it, the one that sees it largest the most."""
    q=np.load(R+'grey/shell.npz'); S,_=solid(q); sm=np.zeros_like(C); sw=np.zeros(I.shape,np.float32); mx=np.zeros(I.shape,np.float32); yy,xx=np.nonzero(I>=0); P3=Pw[yy,xx].astype(np.float64); keep={}
    for v in(only or VIEWS):
        uv,h,X,isl,V=see(v,S,q,Pw,I,N); L=cv2.remap(C,uv[...,0],uv[...,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).reshape(H2,W2,-1); G=cv2.resize(cv2.imread(R+f'out/{v}.png')[...,:3],(W2,H2),interpolation=cv2.INTER_AREA).astype(np.float32); o,m=spread(L,G,h,X,isl,N); keep[v]=(L,o,m,G)
        D=P3-V['eye']; c=D@V['B']; z=c[:,2]; px=(c[:,0]/np.maximum(z,1e-3)/(V['k']*16/9)+1)*W2/2-.5; py=(1-c[:,1]/np.maximum(z,1e-3)/V['k'])*H2/2-.5; ok=(z>.05)&(px>-3)&(py>-3)&(px<W2+2)&(py<H2+2); cx,cy=np.clip(px,0,W2-1),np.clip(py,0,H2-1); jx,jy=np.round(cx).astype(int),np.round(cy).astype(int)
        there=np.zeros(len(z),bool)                                       # the texel is seen if its own piece shows within two pixels of where it falls
        for a in(-2,0,2):
            for b in(-2,0,2): there|=isl[np.clip(jy+a,0,H2-1),np.clip(jx+b,0,W2-1)]==I[yy,xx]
        ok&=there; mm=m[jy,jx]*ok; val=at(o,cx,cy); size=1/np.maximum(z,.3)**2
        sm[yy,xx]+=val*(mm*size)[:,None]; sw[yy,xx]+=mm*size; mx[yy,xx]=np.maximum(mx[yy,xx],mm)
        if say: print('  aligned to',v,': %.1f %% of the picture, %d texels'%(100*(m>.01).mean(),int((mm>.01).sum())),flush=True)
    a=sm/np.maximum(sw,1e-9)[...,None]; return np.where(sw[...,None]>0,C*(1-mx[...,None])+a*mx[...,None],C),keep
