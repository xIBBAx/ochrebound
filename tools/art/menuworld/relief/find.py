# find.py : what in a front picture is leaves, by its colour, with the painter's ink round it; and walls painted clean where things come off them
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/relief','/mnt/d/ochrebound-handoff/menu360/tools']
from kit import *
def labs(img): q=cv2.cvtColor(np.clip(G(img.astype(np.float32),.6),0,255).astype(np.uint8),cv2.COLOR_BGR2LAB).astype(int); return q[...,0],q[...,1]-128,q[...,2]-128
def sift(m,least,hole=0,conn=8):
    n,l,st,_=cv2.connectedComponentsWithStats(u8(m),connectivity=conn); m=(st[:,4]>=least)[l]&m
    if hole: n,l,st,_=cv2.connectedComponentsWithStats(u8(~m),connectivity=4); m|=(st[:,4]<hole)[l]&~m
    return m
def foliage(img,region=None,flowers=None,amax=9,lmax=150,bmin=10,ink=74,grow=3,least=40,hole=60,stem=16):
    """leaves are the one thing here that is not red (Lab a), the ink round them and the twigs they hang on are what is dark next to them. region: bool; flowers: bool"""
    L,a,b=labs(img); rg=np.ones(L.shape,bool) if region is None else region; s=(a<amax)&(L<lmax)&(b>bmin)&rg; s=cv2.morphologyEx(u8(s),cv2.MORPH_OPEN,np.ones((2,2),np.uint8))>0; s=sift(s,least)
    dark=(L<ink)&(a<stem+4)&rg
    for _ in range(grow): s|=(cv2.dilate(u8(s),disc(1))>0)&dark
    tw=sift((L<ink+14)&(a<stem)&(b>4)&rg|s,least)                            # twigs: dark lines that run from leaf to leaf
    s|=tw
    if flowers is not None: s|=flowers&rg
    s=cv2.morphologyEx(u8(s),cv2.MORPH_CLOSE,disc(1))>0; return sift(s,least,hole)&rg
def pale(img,region,lmin=152,amax=17,bmax=31,close=4,least=60,grow=2,yolk=700):
    """white petals and what they hold"""
    L,a,b=labs(img); m=(L>lmin)&(a<amax)&(b<bmax)&(b>-1)&region; m=cv2.morphologyEx(u8(m),cv2.MORPH_CLOSE,disc(close))>0; m=sift(m,least,yolk); return (cv2.dilate(u8(m),disc(grow))>0)&region
def clean(img,mask,grow=3,pad=.6,most=420,fine=True):
    """the wall as it goes on behind: hole by hole, the big ones first from afar and then again from close by"""
    from lama import fill
    out=img.astype(np.uint8).copy(); m=cv2.dilate(u8(mask),disc(grow))>0; n,l,st,_=cv2.connectedComponentsWithStats(u8(cv2.dilate(u8(m),disc(6))),connectivity=8); o=sorted(range(1,n),key=lambda i:-st[i,4])
    for i in o:
        k=(l==i)&m; x,y,w,h=st[i,:4]
        if max(w,h)<=most: out=fill(out,k,pad=pad,grow=0); continue
        f=max(w,h)/most; sm=cv2.resize(out,None,fx=1/f,fy=1/f,interpolation=cv2.INTER_AREA); ks=cv2.resize(k.astype(np.float32),(sm.shape[1],sm.shape[0]),interpolation=cv2.INTER_AREA)>.02; n_=max(sm.shape[:2])+48; ty,tx=(n_-sm.shape[0])//2,(n_-sm.shape[1])//2; bd=(ty,n_-sm.shape[0]-ty,tx,n_-sm.shape[1]-tx); a=fill(cv2.copyMakeBorder(sm,*bd,cv2.BORDER_REFLECT_101),cv2.copyMakeBorder(u8(ks),*bd,cv2.BORDER_REFLECT_101)>0,pad=pad,grow=0)[ty:ty+sm.shape[0],tx:tx+sm.shape[1]]; a=cv2.resize(a,(out.shape[1],out.shape[0]),interpolation=cv2.INTER_CUBIC); out=np.where(k[...,None],a,out).astype(np.uint8)
        pass                                # the big shapes are there; now its own grain, tile by tile, each on what the last one left
        t=most*2//3
        if not fine: continue
        for y0 in range(max(y-20,0),min(y+h+20,out.shape[0]),t):
            for x0 in range(max(x-20,0),min(x+w+20,out.shape[1]),t):
                q=np.zeros_like(k); q[y0:y0+t,x0:x0+t]=k[y0:y0+t,x0:x0+t]
                if q.sum()<200: continue
                # a net of the coarse picture stays as a guide: only blots between its threads are painted anew
                yy,xx=np.mgrid[0:k.shape[0],0:k.shape[1]]; net=((yy//22+xx//22)%2==0); q1=q&net; out=fill(out,q1,pad=.35,grow=0); q2=q&~net; out=fill(out,q2,pad=.35,grow=0)
    return out
def wallclean(img,off,notwall,grow=5,**k):
    """clean, with whatever is not plain wall hidden as well, so that nothing but wall is carried on behind; laid in only where something comes off (off)"""
    m=off|notwall; c=clean(img,m,grow=grow,**k); z=cv2.dilate(u8(off),disc(grow))>0; w=np.clip(G(z.astype(np.float32),1.5)*2-.0,0,1); w=np.where(z,1.,w*0+np.clip(G(z.astype(np.float32),1.5),0,1)); return (img*(1-w[...,None])+c*w[...,None]).clip(0,255).astype(np.uint8),c
def bricks(img,region,amin=24,close=5,least=260,hole=900,tol=1.1,lmax=175):
    """where the plaster has come off and the red bricks show, their mortar with them -> outlines"""
    L,a,b=labs(G(img,1.2)); m=(a>=amin)&(L<lmax)&region; m=cv2.morphologyEx(u8(m),cv2.MORPH_CLOSE,disc(close))>0; m=cv2.morphologyEx(u8(m),cv2.MORPH_OPEN,disc(3))>0; m=sift(m&region,least,hole); m=G(cv2.dilate(u8(m),disc(2)).astype(np.float32),1.6)>.5; return polys(m&region,tol,least),m&region

def spread(v,w):
    """values known where w: carried softly over all the rest (small pictures first, then the next larger one)"""
    v=v.astype(np.float32); w=w.astype(np.float32); ls=[(v*w[...,None],w)]
    while min(ls[-1][1].shape)>3: a,b=ls[-1]; s_=(max(1,(a.shape[1]+1)//2),max(1,(a.shape[0]+1)//2)); ls.append((cv2.resize(a,s_,interpolation=cv2.INTER_AREA).reshape(s_[1],s_[0],-1),cv2.resize(b,s_,interpolation=cv2.INTER_AREA).reshape(s_[1],s_[0])))
    a,b=ls[-1]; o=a.sum((0,1),keepdims=True)/max(b.sum(),1e-4)*np.ones_like(a); o=np.where(b[...,None]>1e-4,a/np.maximum(b,1e-4)[...,None],o)
    for a,b in ls[-2::-1]: up=cv2.resize(o.astype(np.float32),(a.shape[1],a.shape[0]),interpolation=cv2.INTER_CUBIC).reshape(a.shape); k=np.clip(b*1.,0,1)[...,None]; o=np.where(b[...,None]>1e-4,a/np.maximum(b,1e-4)[...,None],0)*k+up*(1-k)
    return o
def plain(img,off,notwall,grow=5,seed=1,block=112,lap=30,sig=9.,meet=60.,calm=.8):
    """the wall behind what comes off it, as plain wall: its broad colour carried in from all round the hole, and its own grain, cracks and clouds laid over that from places
    where nothing hangs (blocks with soft edges, turned over at will). off, notwall: bool"""
    im=img.astype(np.float32); h,w=off.shape; bad=cv2.dilate(u8(off|notwall),disc(grow))>0; good=~bad; low=np.zeros_like(im); left=np.ones((h,w),np.float32)
    for s in(10,22,48,100,210,420):                                  # the nearest wall there is says most
        f=max(1,int(s//10)); g_=cv2.resize(good.astype(np.float32),(max(8,w//f),max(8,h//f)),interpolation=cv2.INTER_AREA); c_=cv2.resize(im*good[...,None],(g_.shape[1],g_.shape[0]),interpolation=cv2.INTER_AREA); a=G(g_,s/f); c=G(c_,s/f)/np.maximum(a,1e-4)[...,None]; a=cv2.resize(a,(w,h)); c=cv2.resize(c,(w,h)); k=left*np.clip((a-.04)/.22,0,1); low+=c*k[...,None]; left-=k
        if s==420: low+=c*left[...,None]
    g1=good.astype(np.float32); res=im-G(im*g1[...,None],sig)/np.maximum(G(g1,sig),.02)[...,None]; rng=np.random.default_rng(seed); ok=cv2.erode(u8(good),np.ones((block,block),np.uint8),anchor=(0,0),borderType=cv2.BORDER_CONSTANT,borderValue=0)>0; ok[h-block:]=False; ok[:,w-block:]=False; src=np.argwhere(ok)
    if len(src)<8: raise SystemExit('no bare wall to take the grain from')
    dev=np.abs(res).mean(-1); ii=cv2.integral(dev); act=np.array([ii[y+block,x+block]-ii[y,x+block]-ii[y+block,x]+ii[y,x] for y,x in src[rng.integers(0,len(src),600)]])/block**2; lim=np.quantile(act,calm); acc=np.zeros_like(im); ws=np.zeros((h,w),np.float32); r=np.minimum(np.arange(block)+.5,block-np.arange(block)-.5)/lap; r=np.clip(r,0,1); r=r*r*(3-2*r); win=np.outer(r,r).astype(np.float32); st=block-lap
    for y0 in range(-lap,h,st):
        for x0 in range(-lap,w,st):
            ya,yb,xa,xb=max(y0,0),min(y0+block,h),max(x0,0),min(x0+block,w)
            if yb<=ya or xb<=xa or not bad[ya:yb,xa:xb].any(): continue
            for _ in range(12):
                sy,sx=src[rng.integers(0,len(src))]; q=(ii[sy+block,sx+block]-ii[sy,sx+block]-ii[sy+block,sx]+ii[sy,sx])/block**2
                if q<lim: break
            t=res[sy:sy+block,sx:sx+block]; t=t[:,::-1] if rng.random()<.5 else t; acc[ya:yb,xa:xb]+=(t*win[...,None])[ya-y0:yb-y0,xa-x0:xb-x0]; ws[ya:yb,xa:xb]+=win[ya-y0:yb-y0,xa-x0:xb-x0]**2
    out=low+acc/np.sqrt(np.maximum(ws,.05))[...,None]
    if meet:                                                                # its tone meets the wall's all round the hole: no pale rim, no dark one
        g_=good.astype(np.float32); k_=np.maximum(G(g_,4.),1e-3)[...,None]; ring=good&(cv2.dilate(u8(~good),disc(9))>0); d=(G(im*g_[...,None],4.)-G(out*g_[...,None],4.))/k_; d=np.clip(d,-meet,meet)
        if ring.sum()>30: d=spread(d,ring); out=out+d*np.where(bad,1.,0.)[...,None]
    z=cv2.dilate(u8(off),disc(grow))>0; k=np.where(z,1.,np.clip(G(z.astype(np.float32),2.),0,1))[...,None]; return np.clip(im*(1-k)+out*k,0,255).astype(np.uint8),out
def local(v,good,s=45.):
    """a value of the plain wall round every place"""
    g=good.astype(np.float32); f=4; h,w=v.shape; k=(max(4,w//f),max(4,h//f)); a=cv2.resize(g,k,interpolation=cv2.INTER_AREA); c=cv2.resize(v.astype(np.float32)*g,k,interpolation=cv2.INTER_AREA); a,c=G(a,s/f)+1e-4,G(c,s/f)+1e-4*float(np.median(v[good])); return cv2.resize(c/a,(w,h))
def sprigs(img,region,da=4.5,dl=13,least=70,hole=260,grow=5,near=None,reach=9,yel=99):
    """single leaves on a warm wall: less red than the wall is just there, and the ink round them. near: strips where twigs run -> also what is dark there. -> leaves, twigs"""
    L,a,b=labs(img); m0=np.abs(a-np.median(a[region]))<5; m0&=np.abs(L-G(L.astype(np.float32),25.))<9; A,B,Y=(local(k,m0&region) for k in(a,L,b)); a1,b1=G(a.astype(np.float32),.8),G(b.astype(np.float32),.8); s=((a1<A-da)|((b1>Y+yel)&(a1<A-1)))&region&(L<B+22); s=cv2.morphologyEx(u8(s),cv2.MORPH_OPEN,np.ones((2,2),np.uint8))>0; s=sift(s,least//2); dark=(L<B-dl)&region
    for _ in range(grow): s|=(cv2.dilate(u8(s),disc(1))>0)&dark
    s=cv2.morphologyEx(u8(s),cv2.MORPH_CLOSE,disc(2))>0; s=sift(s,least,hole)&region; t=np.zeros_like(s)
    if near is not None: t=(cv2.dilate(u8(near),disc(reach))>0)&(L<B-dl*.7)
    return s,t
