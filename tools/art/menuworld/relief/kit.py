# kit.py : from the picture of a wall seen square on to the things that stand on it. The front of a thing is the paint it always had; its sides carry the same paint
#   round the edge (the band just inside the outline, turned over), shaded by the way they face; openings go back into the wall and show their inner sides; what is
#   round is round; leaves hang one before the other. Everything is laid out in the wall's own picture (px), in metres off the wall.
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools']
import numpy as np, cv2, shapely, shapely.affinity, json, struct, os
import mapbox_earcut as ec
from shapely.geometry import Polygon, MultiPolygon, box as Box
from shapely.geometry.polygon import orient
from shapely.ops import unary_union
from scipy import ndimage as nd
from skimage.segmentation import watershed
R='/mnt/d/ochrebound-handoff/menu360/'; G=lambda a,s:cv2.GaussianBlur(a,(0,0),s); ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1)); disc=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)); u8=lambda m:np.asarray(m).astype(np.uint8)
SUN=np.array([-.50,.80])                                                    # where the light in these pictures comes from, on the wall: from the left and above

def shade(n,low=.50,gain=.55):
    """how a side that faces that way (x right, y up) is lit: blue, green, red"""
    t=low+gain*np.clip(np.asarray(n)@SUN,0,1); return np.stack([t+.07*(1-t),t,t+.04*(1-t)],-1)
def polys(mask,tol=.8,least=30):
    """the outlines of a mask, the pixels' outer edges, holes and all"""
    c,h=cv2.findContours(u8(mask),cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE); o=[]
    for i,a in enumerate(c):
        if h[0][i][3]>=0 or len(a)<4: continue
        hs=[]; j=h[0][i][2]
        while j>=0:
            if len(c[j])>=4: hs.append(c[j][:,0]+.5)
            j=h[0][j][0]
        p=Polygon(a[:,0]+.5,hs).buffer(0).buffer(.5,join_style='mitre').simplify(tol)
        o+=[q for q in(p.geoms if hasattr(p,'geoms') else [p]) if q.area>=least]
    return o
def inside(poly,h,w,grow=0.):
    m=np.zeros((h,w),np.uint8); p=poly.buffer(grow) if grow else poly
    for q in(p.geoms if hasattr(p,'geoms') else [p]):
        if q.is_empty: continue
        cv2.fillPoly(m,[np.round((np.array(q.exterior.coords)-.5)*16).astype(np.int32)]+[np.round((np.array(r.coords)-.5)*16).astype(np.int32) for r in q.interiors],1,cv2.LINE_8,4)
    return m>0
def bleed(img,mask):
    """the colours of the nearest place inside, all over"""
    if mask.all() or not mask.any(): return img.astype(np.float32)
    i=nd.distance_transform_edt(~mask,return_distances=False,return_indices=True); return img[i[0],i[1]].astype(np.float32)
def tri(p):
    rs=[np.array(p.exterior.coords)[:-1]]+[np.array(r.coords)[:-1] for r in p.interiors]; V=np.concatenate(rs); return V,np.asarray(ec.triangulate_float64(V,np.cumsum([len(r) for r in rs]).astype(np.uint32))).reshape(-1,3)

def bits(W,p):
    """a face of a wall that bends (W.split: the rows where it does) in flat bits"""
    sp=getattr(W,'split',None)
    if sp is None: return [p]
    a,b=p.bounds[1],p.bounds[3]; c=[a-1]+sorted(y for y in sp if a<y<b)+[b+1]; o=[]
    for y0,y1 in zip(c[:-1],c[1:]):
        q=p.intersection(Box(p.bounds[0]-1,y0,p.bounds[2]+1,y1)); o+=[g for g in(q.geoms if hasattr(q,'geoms') else [q]) if g.geom_type=='Polygon' and g.area>1e-6]
    return o
def bent(W,r):
    """an outline with a corner wherever it crosses such a line"""
    sp=getattr(W,'split',None)
    if sp is None: return r
    o=[r[0]]
    for a,b in zip(r[:-1],r[1:]):
        t=sorted((y-a[1])/(b[1]-a[1]) for y in sp if min(a[1],b[1])+1e-6<y<max(a[1],b[1])-1e-6) if abs(b[1]-a[1])>1e-9 else []
        o+=[a+(b-a)*k for k in t]+[b]
    return np.array(o)
class Wall:
    """px of the picture -> metres on the wall (x right, y up) -> the world; off: metres off the wall, towards the eye"""
    def __init__(s,name,img,d,x0,y1,O,U=(1,0,0),V=(0,1,0),N=(0,0,-1),group='beyond'): s.name,s.img,s.d,s.x0,s.y1,s.group=name,img.astype(np.float32),float(d),x0,y1,group; s.O,s.U,s.V,s.N=[np.array(k,float) for k in(O,U,V,N)]; s.h,s.w=img.shape[:2]; s.clean=s.img.copy(); s.dark=np.ones((s.h,s.w,3),np.float32); s.holes=[]
    def m(s,P): P=np.asarray(P,float); return np.stack([s.x0+P[...,0]/s.d,s.y1-P[...,1]/s.d],-1)
    def px(s,x,y): return np.array([(x-s.x0)*s.d,(s.y1-y)*s.d])
    def world(s,P,off): q=s.m(P); return s.O+q[...,:1]*s.U+q[...,1:]*s.V+np.broadcast_to(np.asarray(off,float),q.shape[:-1])[...,None]*s.N

class Model:
    def __init__(s): s.items=[]; s.parts=[]
    def item(s,rgb,a=None,res=1.):
        """a picture of its own on the sheet; what points at it goes on counting in its first pixels"""
        rgb=np.clip(rgb,0,255).astype(np.float32); h,w=rgb.shape[:2]; a=np.full((h,w),255,np.float32) if a is None else np.clip(a,0,1).astype(np.float32)*255; t=np.dstack([rgb,a]); k=(1.,1.)
        if res<.999: W_,H_=max(4,int(round(w*res))),max(4,int(round(h*res))); t=cv2.resize(t,(W_,H_),interpolation=cv2.INTER_AREA); k=(W_/w,H_/h)
        s.items.append((np.clip(t+.5,0,255).astype(np.uint8),k)); return len(s.items)-1
    def add(s,W,kind,V,item,P,T,off=None,stir=0.,phase=0.,sort=0.,flat=False):
        """V the world, P where on the item's picture; kind 0 solid, 1 leaves (they are drawn in the order of sort: what lies deepest first)"""
        V=np.asarray(V,float).reshape(-1,3); n=len(V); s.parts.append(dict(g=W.group,k=kind,v=V,i=item,p=np.asarray(P,float).reshape(-1,2),t=np.asarray(T,int).reshape(-1,3),st=np.broadcast_to(np.asarray(stir,float),n).copy(),ph=np.broadcast_to(np.asarray(phase,float),n).copy(),sort=sort,wall=W.name,flat=flat))
    def pack(s,W=4096,pad=6,most=16384):
        o=sorted(range(len(s.items)),key=lambda i:(-s.items[i][0].shape[0],-s.items[i][0].shape[1])); sky=np.zeros(W//4+1,int); at={}      # the skyline, in blocks of four
        for i in o:
            h,w=s.items[i][0].shape[:2]; bw,bh=-(-(w+2*pad)//4),-(-(h+2*pad)//4); n=W//4
            if bw>n: raise Exception(f'a piece {w} wide')
            top=np.lib.stride_tricks.sliding_window_view(sky[:n],bw).max(1); x=int(np.argmin(top)); y=int(top[x]); sky[x:x+bw]=y+bh; at[i]=(x*4,y*4)
        H=int(sky.max())*4; H=-(-H//256)*256
        if H>most: raise Exception(f'the sheet would be {H} high')
        S=np.zeros((H,W,4),np.uint8)
        for i,(x,y) in at.items(): t=s.items[i][0]; b=cv2.copyMakeBorder(t,pad,pad,pad,pad,cv2.BORDER_REPLICATE); S[y:y+b.shape[0],x:x+b.shape[1]]=b[:H-y]
        s.at,s.sheet,s.pad=at,S,pad; return S
    def uv(s,part): x,y=s.at[part['i']]; k=s.items[part['i']][1]; H,W=s.sheet.shape[:2]; return np.stack([(x+s.pad+part['p'][:,0]*k[0])/W,(y+s.pad+part['p'][:,1]*k[1])/H],-1)

# ---- what things are made of -------------------------------------------------------------------------------------------------------
def crop(W,poly,pad=4,img=None,tone=None,core=1):
    x0,y0,x1,y1=poly.bounds; x0,y0=int(np.floor(x0))-pad,int(np.floor(y0))-pad; x1,y1=int(np.ceil(x1))+pad,int(np.ceil(y1))+pad; im=W.img if img is None else img
    ys,xs=np.clip(np.arange(y0,y1),0,W.h-1),np.clip(np.arange(x0,x1),0,W.w-1); c=im[np.ix_(ys,xs)]; m=inside(shapely.affinity.translate(poly,-x0,-y0),y1-y0,x1-x0); e=cv2.erode(u8(m),disc(core))>0 if core else m; e=e if e.sum()>8 else m; c=bleed(c,e); return (c*tone if tone is not None else c),m,x0,y0
def ringed(p):
    p=orient(p,1.); return [np.array(p.exterior.coords)]+[np.array(r.coords) for r in p.interiors]
def band(img,mask,ring,deep,inset=1.5,back=.30,low=.50,gain=.55,flip=1.,tone=None,even=False):
    """the sides of an outline laid flat: along it, and from the front edge back. Paint: from the edge inwards (flip 1) or outwards (-1), there and back again if the thing is narrow."""
    a,b=ring[:-1],ring[1:]; e=b-a; L=np.linalg.norm(e,axis=1); k=L>1e-6; S=np.r_[0,np.cumsum(L)]; w=max(2,int(np.ceil(S[-1]))); h=max(2,int(np.ceil(np.max(deep)))+1); t=(np.arange(w)+.5)*S[-1]/w; i=np.clip(np.searchsorted(S,t,side='right')-1,0,len(a)-1); f=(t-S[i])/np.maximum(L[i],1e-9); P=a[i]+e[i]*f[:,None]; n=np.stack([e[:,1],-e[:,0]],-1)/np.maximum(L,1e-9)[:,None]; n=n[i]
    if w>12: n=np.stack([nd.gaussian_filter1d(n[:,c],1.5,mode='wrap') for c in(0,1)],-1); n/=np.maximum(np.linalg.norm(n,axis=1),1e-6)[:,None]
    J=np.arange(h+2); Q=P[None]-flip*n[None]*(inset+J)[:,None,None]; H_,W_=img.shape[:2]; ix=np.clip(np.floor(Q).astype(int),0,[W_-1,H_-1]); ok=mask[ix[...,1],ix[...,0]] if mask is not None else np.ones(Q.shape[:2],bool); ok[:2]=True; run=np.where(ok.all(0),h+2,np.argmin(ok,0)).astype(float); run=np.maximum(run-1.5,2.)      # so far it goes in before it comes out on the other side
    if even and w>6: r_=nd.percentile_filter(run,60,size=min(31,w//2*2+1),mode='nearest'); run=np.maximum(nd.gaussian_filter1d(np.maximum(r_,np.minimum(run,r_*1.3)),4.,mode='nearest'),3.)      # neighbours turn back together, or a side is all streaks
    j=np.arange(h)[:,None]; per=2*run[None]; q=j%per; q=np.where(q>run[None],per-q,q); Q=P[None]-flip*n[None]*(inset+q)[...,None]; c=cv2.remap(img,(Q[...,0]-.5).astype(np.float32),(Q[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
    up=n*[1,-1]*(1 if flip>0 else -1); c=c*shade(up,low,gain)[None]*(1-back*(j/max(h-1,1))**1.5)[...,None]; return (c*tone if tone is not None else c),S*w/max(S[-1],1e-9),w,h
def sides(M,W,p,front,rear,img=None,mask=None,kind=0,res=1.,flip=1.,inset=1.5,back=.30,low=.50,gain=.55,tone=None,most=1400,skip=None,flat=False,even=False):
    """all the way round an outline (px), from front (metres off the wall, at each place) back to rear"""
    im=W.img if img is None else img; f=lambda k,P:np.asarray(k(*W.m(P).T) if callable(k) else np.full(len(P),float(k)))
    for r in ringed(p):
        r=bent(W,r); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(r,axis=0),axis=1))]; cut=[0]
        for i in range(1,len(r)):
            if L[i]-L[cut[-1]]>most: cut.append(i-1 if i-1>cut[-1] else i)
        if cut[-1]!=len(r)-1: cut.append(len(r)-1)
        if skip is not None: s_=np.asarray(skip(r[:,0],r[:,1])); e_=s_[:-1]&s_[1:]; cut=sorted(set(cut)|{i for i in range(1,len(r)-1) if e_[i-1]!=e_[i]})
        for a,b in zip(cut[:-1],cut[1:]):
            if skip is not None and e_[a:b].all(): continue
            q=r[a:b+1]; d0,d1=f(front,q),f(rear,q); deep=np.abs(d0-d1)*W.d; c,S,w,h=band(im,mask,q,deep,inset,back,low,gain,flip,tone,even); it=M.item(c,res=res); n=len(q); V=np.r_[W.world(q,d0),W.world(q,d1)]; P=np.r_[np.c_[S,np.zeros(n)+.5],np.c_[S,np.maximum(deep,1.)]]; i=np.arange(n-1); M.add(W,kind,V,it,P,np.r_[np.c_[i,i+1,n+i+1],np.c_[i,n+i+1,n+i]],flat=flat)
def face(M,W,p,off,img=None,res=1.,tone=None,kind=0,dim=None):
    """the front of a thing: its outline filled, with the paint it has"""
    c,m,x0,y0=crop(W,p,img=img,tone=tone)
    if dim is not None: c=c*dim(c.shape,x0,y0)
    it=M.item(c,res=res)
    for b in bits(W,p): V,T=tri(b); d=off(*W.m(V).T) if callable(off) else off; M.add(W,kind,W.world(V,d),it,V-[x0,y0],T)
    return it
def solid(M,W,p,off,rear=0.,img=None,res=1.,low=.50,gain=.55,back=.30,tone=None,rearface=False):
    """a flat thing with its sides: a sill, a lintel, a shutter, a stone"""
    for q in(p if isinstance(p,(list,tuple)) else [p]):
        im=W.img if img is None else img; m=inside(q,W.h,W.w); face(M,W,q,off,img,res,tone); sides(M,W,q,off,rear,im,m,res=res,low=low,gain=gain,back=back,tone=tone)
        if rearface: face(M,W,q,rear,img,min(res,.5),tone=.28)
def quad(*P): return np.array(P,float)
def arch(xl,xr,yb,ys,rise,n=14):
    """an opening with a round head, from the foot of its left side up and over to the foot of its right side (px, y down)"""
    t=np.linspace(np.pi,0,n+1); c,r=(xl+xr)/2,(xr-xl)/2; return np.r_[[[xl,yb]],np.stack([c+r*np.cos(t),ys-rise*np.sin(t)],-1),[[xr,yb]]]
def recess(M,W,open_,pane,deep,front=0.,img=None,wall=None,res=1.,dim=.80,edge=.10,low=.42,gain=.62,floor=True,tone=None,hole=True):
    """an opening: open_ on the wall and pane at its back, the same number of places on both, the same way round. Where the two differ by more than a hair the painter showed that inner
    side, and it keeps his paint; the others take the wall's own round the edge."""
    im=W.img if img is None else img; wl=W.clean if wall is None else wall; A,B=np.asarray(open_,float),np.asarray(pane,float); n=len(A); po=orient(Polygon(A),1.)
    if hole: W.holes.append(po)
    if Polygon(A).exterior.is_ccw is False: A,B=A[::-1],B[::-1]
    mo=inside(po,W.h,W.w); ga=np.linalg.norm(A-B,axis=1)
    for i in range(n):
        j=(i+1)%n; a,b,c,d=A[i],A[j],B[j],B[i]
        if np.linalg.norm(b-a)<1e-3: continue
        if max(ga[i],ga[j])>2.:                                              # the painter's own inner side
            dp=(front+deep)*W.d; e_=(b-a)/np.linalg.norm(b-a); g_=max(abs(np.dot(q_-a,[-e_[1],e_[0]])) for q_ in(c,d))
            if g_<.55*dp:                                                  # he showed only a sliver of it: too little to be drawn out over the whole depth, so the wall goes on round the edge in the tone he gave that side
                L_=int(max(np.linalg.norm(b-a),3)); t_=np.linspace(.2,.8,5); s_=(np.arange(L_)+.5)/L_; P0=a+(b-a)*s_[:,None]; P1=d+(c-d)*s_[:,None]; Q_=P0[None]*(1-t_)[:,None,None]+P1[None]*t_[:,None,None]; own=np.median(cv2.remap(im,(Q_[...,0]-.5).astype(np.float32),(Q_[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32).reshape(-1,3),0)
                r=quad(a,b); c_,S,w,h=band(wl,~mo,r,np.array([dp,dp]),1.5,.35,low,gain,-1.,tone); c_=c_*np.clip(own/np.maximum(np.median(c_.reshape(-1,3),0),1),.62,1.25); M.add(W,0,np.r_[W.world(r,front),W.world(quad(c,d),-deep)],M.item(c_,res=res),quad((0,.5),(w,.5),(w,dp),(0,dp)),[[0,1,2],[0,2,3]]); continue
            q=Polygon([a,b,c,d]); q=q if q.is_valid else q.convex_hull; cr,m,x0,y0=crop(W,q.buffer(.01),img=im,tone=tone); M.add(W,0,np.r_[W.world(quad(a,b),front),W.world(quad(c,d),-deep)],M.item(cr,res=res),quad(a,b,c,d)-[x0,y0],[[0,1,2],[0,2,3]])
        else:
            r=quad(a,b); dp=(front+deep)*W.d; e=(b-a)/np.linalg.norm(b-a); c_,S,w,h=band(wl,~mo,r,np.array([dp,dp]),1.5,.35,low,gain,-1.,tone); M.add(W,0,np.r_[W.world(r,front),W.world(quad(c,d),-deep)],M.item(c_,res=res),quad((0,.5),(w,.5),(w,dp),(0,dp)),[[0,1,2],[0,2,3]])
    if floor:
        p=Polygon(B); p=p if p.is_valid else p.buffer(0); cr,m,x0,y0=crop(W,p,img=im,tone=tone)
        if dim<1:                                                         # the wall's own thickness keeps light from the back of the opening: above, and on the side the light comes from
            h,w=cr.shape[:2]; yy,xx=np.mgrid[0:h,0:w]; bx=p.bounds; k=edge*W.d; up=np.exp(-np.maximum(yy+y0-bx[1],0)/k); lf=np.exp(-np.maximum(xx+x0-bx[0],0)/(k*.7)); cr=cr*(1-(1-dim)*np.clip(1.25*up+.8*lf,0,1.35))[...,None]
        V,T=tri(orient(p,1.)); M.add(W,0,W.world(V,-deep),M.item(cr,res=res),V-[x0,y0],T)
def patch(M,W,p,deep,edge=None,res=1.,dim=.86,skip=None):
    """where the plaster has come off: what is under it lies a finger's breadth back, and the plaster shows its own broken edge"""
    for q in(p if isinstance(p,(list,tuple)) else [p]):
        W.holes.append(q); m=inside(q,W.h,W.w); c,_,x0,y0=crop(W,q,img=W.clean*W.dark,core=0); h,w=m.shape; near=np.exp(-nd.distance_transform_edt(m)/(deep*W.d*.9+.5)); ys,xs=np.clip(np.arange(y0,y0+c.shape[0]),0,h-1),np.clip(np.arange(x0,x0+c.shape[1]),0,w-1); c=c*(1-(1-dim)*near[np.ix_(ys,xs)])[...,None]
        V,T=tri(q); M.add(W,0,W.world(V,-deep),M.item(c,res=res),V-[x0,y0],T); sides(M,W,q,0.,-deep,W.clean,~m,flip=-1.,inset=2.5,back=.15,low=.60,gain=.55,skip=skip)
def tube(M,W,mask,rest=0.,flat=1.,most=.33,step=8,n=9,res=1.,axis=0,taper=None,dark=.42,img=None,kind=0,core=.94,centre=None,smooth=.8):
    """what is round about an axis that stands upright (axis 0) or lies (1): each course of it is half an ellipse on the wall, or a whole round standing off it (centre: metres off the wall
    of its axis, a number or by the row). Past the point where the front paint would be drawn out it is turned over."""
    im=W.img if img is None else img; m=mask if axis==0 else mask.T; im_=im if axis==0 else im.transpose(1,0,2); ys=np.flatnonzero(m.any(1)); ys=np.unique(np.r_[np.arange(ys[0],ys[-1],step),ys[-1]]); l=np.array([np.flatnonzero(m[y])[[0,-1]]+[0,1] for y in ys],float)
    if len(ys)>5: l=np.stack([nd.gaussian_filter1d(l[:,k],smooth,mode='nearest') for k in(0,1)],-1)
    yy=ys+.5; yy[0]-=.5; yy[-1]+=.5; c,r=l.mean(1),(l[:,1]-l[:,0])/2; x0,x1=int(l.min())-4,int(l.max())+5; y0,y1=ys[0]-4,ys[-1]+5; H_,W_=m.shape; iy,ix=np.clip(np.arange(y0,y1),0,H_-1),np.clip(np.arange(x0,x1),0,W_-1)
    k=cv2.erode(u8(m[np.ix_(iy,ix)]),disc(1))>0; cr=bleed(im_[np.ix_(iy,ix)],k); side=np.abs((ix[None]-np.interp(iy,yy,c)[:,None])/np.maximum(np.interp(iy,yy,r)[:,None],1)); cr=cr*(1-dark*ss(.55,1.,side)*.6)[...,None]
    cen=None if centre is None else np.asarray(centre(yy) if callable(centre) else np.full(len(yy),float(centre)))
    def turn(ph,pic):
        p0=np.radians(56); q=np.where(np.abs(ph)>np.pi/2,np.sign(ph)*(np.pi-np.abs(ph)),ph); w=np.where(np.abs(q)<p0,np.sin(q),np.sign(q)*(np.sin(p0)+np.cos(p0)*(np.abs(q)-p0))); w=np.where(np.abs(w)>core,np.sign(w)*(2*core-np.abs(w)),w)
        X=c[:,None]+r[:,None]*np.sin(ph)[None]; off=(rest+np.minimum(r/W.d*flat,most)[:,None]*np.cos(ph)[None]) if cen is None else cen[:,None]+np.minimum(r/W.d*flat,most)[:,None]*np.cos(ph)[None]; U=c[:,None]+r[:,None]*w[None]; k_=len(ph); Y=np.repeat(yy[:,None],k_,1); P=np.stack([X,Y],-1); Q=np.stack([U-x0,Y-y0],-1); t=[]; N=len(ys)
        for a in range(N-1):
            for b in range(k_-1): o=a*k_+b; t+=[(o,o+1,o+k_+1),(o,o+k_+1,o+k_)]
        if axis==1: P=P[...,::-1]; Q=Q[...,::-1]; pic=pic.transpose(1,0,2)
        M.add(W,kind,W.world(P.reshape(-1,2),off.reshape(-1)),M.item(pic,res=res),Q.reshape(-1,2),t)
    turn(np.linspace(-np.pi/2,np.pi/2,n),cr)
    if cen is not None: turn(np.linspace(np.pi/2,np.pi*1.5,n),cr*np.array([.50,.46,.47]))
    return dict(y=yy,c=c,r=r)
def limb(M,W,pts,img=None,mask=None,n=8,res=1.,kind=0,dark=.42):
    """a branch, a pipe, a rail: round along a line of places (x px, y px, radius px, metres off the wall of its middle)"""
    im=W.img if img is None else img; p=np.array(pts,float); t=np.gradient(p[:,:2],axis=0); t/=np.maximum(np.linalg.norm(t,axis=1),1e-6)[:,None]; nn=np.stack([-t[:,1],t[:,0]],-1); x0,y0=(np.floor((p[:,:2]-p[:,2:3]).min(0))-4).astype(int); x1,y1=(np.ceil((p[:,:2]+p[:,2:3]).max(0))+5).astype(int); iy,ix=np.clip(np.arange(y0,y1),0,W.h-1),np.clip(np.arange(x0,x1),0,W.w-1); c=im[np.ix_(iy,ix)]
    band_=np.zeros((y1-y0,x1-x0),np.uint8)
    for a,b in zip(p[:-1],p[1:]): cv2.line(band_,tuple(int(k) for k in a[:2]-[x0,y0]),tuple(int(k) for k in b[:2]-[x0,y0]),1,max(1,int(round(a[2]+b[2]-1))))
    k=band_>0
    if mask is not None and (k&mask[np.ix_(iy,ix)]).sum()>12: k&=mask[np.ix_(iy,ix)]
    c=bleed(c,k); m=len(p); e_=np.clip(nd.distance_transform_edt(band_>0)/max(1.,float(np.median(p[:,2]))),0,1)[...,None]
    for ph,tone in((np.linspace(-np.pi/2,np.pi/2,n),1.-.14*(1-e_)),(np.linspace(np.pi/2,np.pi*1.5,n),(.86-.36*e_)*np.array([1.,.95,.96]))):      # it turns away from the light bit by bit
        q=np.where(np.abs(ph)>np.pi/2,np.pi-ph,ph); w=np.sin(q)*.86; P=p[:,None,:2]+nn[:,None]*(p[:,2:3]*np.sin(ph)[None])[...,None]; off=p[:,3:4]+p[:,2:3]/W.d*np.cos(ph)[None]; Q=p[:,None,:2]+nn[:,None]*(p[:,2:3]*w[None])[...,None]-[x0,y0]; T=[]
        for a in range(m-1):
            for b in range(n-1): o=a*n+b; T+=[(o,o+1,o+n+1),(o,o+n+1,o+n)]
        M.add(W,kind,W.world(P.reshape(-1,2),off.reshape(-1)),M.item(c*tone,res=res),Q.reshape(-1,2),T)
def twigpaint(img,P,rad,grow=3):
    """the picture with one twig painted anew along its own line: the colour of its middle, a little darker to its sides"""
    im=np.clip(img,0,255).astype(np.float32); o=im.copy(); h,w=im.shape[:2]; P=np.asarray(P,float); rad=np.broadcast_to(np.asarray(rad,float),len(P)); x0,y0=np.maximum((P-rad.max()-grow-2).min(0).astype(int),0); x1,y1=np.minimum((P+rad.max()+grow+3).max(0).astype(int),[w,h])
    if x1-x0<2 or y1-y0<2: return o
    S=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; t=np.arange(0,max(S[-1],1),1.); Q=np.stack([np.interp(t,S,P[:,k]) for k in(0,1)],-1); r=np.interp(t,S,rad); T=np.gradient(Q,axis=0); T/=np.maximum(np.linalg.norm(T,axis=1),1e-6)[:,None]; nn=np.stack([-T[:,1],T[:,0]],-1); u=np.linspace(-.8,.8,7); c=cv2.remap(im,(Q[:,0:1]+nn[:,0:1]*r[:,None]*u-.5).astype(np.float32),(Q[:,1:]+nn[:,1:]*r[:,None]*u-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); l=c@np.float32([.114,.587,.299]); i=np.argsort(l,axis=1)[:,3:6]; c=np.take_along_axis(c,i[...,None],1).mean(1); c=np.stack([nd.gaussian_filter1d(c[:,k],5.,mode='nearest') for k in range(3)],-1)
    yy,xx=np.mgrid[y0:y1,x0:x1]; from scipy.spatial import cKDTree; d,j=cKDTree(Q).query(np.stack([xx+.5,yy+.5],-1).reshape(-1,2)); d=d.reshape(yy.shape); j=j.reshape(yy.shape); k=d<r[j]+grow; q=np.clip(d/np.maximum(r[j],1),0,1.2); o[y0:y1,x0:x1][k]=(c[j]*(1.08-.42*q**2)[...,None])[k]; return o
def cells(img,mask,size,seed=1,least=.16,whole=None):
    """the leaves of a mass, one by one: the painter drew ink round each, so the ground between two bright places parts them. whole: what stays in one piece (flowers)"""
    y,x=np.nonzero(mask); b=(slice(max(y.min()-4,0),y.max()+5),slice(max(x.min()-4,0),x.max()+5)); c=img[b].astype(np.float32); m=mask[b]
    lum=c@np.float32([.10,.62,.28])+.35*(c[...,1]-c[...,0]); k=G(lum,size*.085)-G(lum*m,size*.8)/np.maximum(G(m.astype(np.float32),size*.8),1e-3); s=np.where(m,G(k,size*.10),-1e3)
    pk=(s==nd.maximum_filter(s,footprint=disc(max(2,int(size*.30)))>0))&m; mk,n=nd.label(pk); mk=mk.astype(np.int32); wh=None
    if whole is not None and whole[b].any():
        w_=whole[b]&m; mk[w_]=0; dt=G(nd.distance_transform_edt(w_).astype(np.float32),1.5); pk=(dt==nd.maximum_filter(dt,footprint=disc(max(3,int(size*.45)))>0))&(dt>size*.12); l2,n2=nd.label(pk); wh=watershed(-dt,l2,mask=w_); mk=np.where(wh>0,wh+n,mk).astype(np.int32); n+=n2
    L=watershed(-k,mk,mask=m).astype(np.int32)
    if wh is not None: L=np.where(wh>0,mk,L)
    l3,n3=nd.label(m&(L==0)); L=np.where(l3>0,l3+n,L); n+=n3                 # a leaf by itself that had no bright place
    a=np.bincount(L.ravel(),minlength=n+1); small=np.flatnonzero((a<least*size*size)&(np.arange(n+1)>0)&(a>0))
    for i in sorted(small,key=lambda i:a[i]):                               # crumbs go to the neighbour they touch most
        z=L==i; y,x=np.nonzero(z); q=(slice(max(y.min()-2,0),y.max()+3),slice(max(x.min()-2,0),x.max()+3)); rim=(cv2.dilate(u8(z[q]),disc(1))>0)&~z[q]; nb=L[q][rim]; nb=nb[nb>0]
        if len(nb): L[q][z[q]]=np.bincount(nb).argmax()
    F=np.zeros(mask.shape,np.int32); F[b]=L; u=np.unique(F); u=u[u>0]; lut=np.zeros(F.max()+1,np.int32); lut[u]=np.arange(1,len(u)+1); return lut[F],len(u)
def rimmed(c,z,rim=3,ink=.80):
    """a leaf's own colours without the wall's: where its rim is lighter than what lies just inside, some of the wall has run into it; there its own colour goes on, darker, as the painter's ink is"""
    e=cv2.erode(u8(z),disc(rim))>0
    if e.sum()<.18*z.sum(): e=cv2.erode(u8(z),disc(max(1,rim-2)))>0
    if e.sum()<6: return c
    ci=bleed(c,e); w=np.float32([.114,.587,.299]); k=ss(0.,14.,(c-ci)@w)*(~e); return c*(1-k[...,None])+ci*ink*k[...,None]
def leaves(M,W,mask,lo,hi,size=40,seed=1,tilt=.22,under=.42,stir=.006,res=1.,img=None,puff=1.,rest=None,soft=.7,front=None,jit=.35,least=.16,bulge=.10,floor=None,label=None,whole=None,hold=None,pick=None,drop=None,umask=None):
    """a mass of leaves: each a card at a place, a slant and a depth of its own, bright ones to the front, and behind them the shaded inside of the mass. lo, hi: metres off the wall at its rim and in its thick.
    pick(x,y): only leaves whose middle lies there (the rest belongs to the next wall); drop: no leaf that touches these pixels (cut ones); umask: where the inside of the mass may be"""
    im=W.img if img is None else img; rng=np.random.default_rng(seed); L,n=(cells(im,mask,size,seed,least=least,whole=whole) if label is None else label); lum=im@np.float32([.114,.587,.299]); din=nd.distance_transform_edt(mask); thick=max(np.percentile(din[mask],96),1.); ob=nd.find_objects(L,n); lm=lum[mask]; l0,l1=np.percentile(lm,12),np.percentile(lm,88); got=0
    keep=(lambda P,o,h=0.:o) if hold is None else (lambda P,o,h=0.:(lambda w:o*(1-w)+(hold[1]+.006*h)*w)(np.clip(hold[0](*W.m(P).T),0,1)))      # (held flat they still lie one over the other)
    if under:                                                              # the inside: the same mass, a leaf's breadth on, in its own shade
        k=cv2.erode(u8(mask if umask is None else mask&umask),disc(2))>0; q_=cv2.cvtColor(np.clip(im,0,255).astype(np.uint8),cv2.COLOR_BGR2LAB).astype(int); green=mask&(q_[...,1]-128<6)&(q_[...,2]-128>9)&(q_[...,0]<150)&(q_[...,0]>28); green=green if green.sum()>200 else mask; bl=bleed(im,cv2.erode(u8(green),disc(1))>0 if cv2.erode(u8(green),disc(1)).sum()>200 else green)
        for p in polys(k,1.6,size*size*.25):
            c,m,x0,y0=crop(W,p,pad=6,img=bl); s=int(size*.55); r=np.roll(np.roll(c,s,1),-int(s*.7),0); rm=np.roll(np.roll(m,s,1),-int(s*.7),0)&m; q=np.where(rm[...,None],r,c); q=G(q,1.2); g=q@np.float32([.114,.587,.299]); q=(q*.85+g[...,None]*.15)*[under*1.12,under*1.06,under*.92]
            a=np.clip(G(m.astype(np.float32),1.),0,1); h,w=m.shape; b=16; gx=np.unique(np.r_[np.arange(0,w,b),w]); gy=np.unique(np.r_[np.arange(0,h,b),h]); X,Y=np.meshgrid(gx,gy); P=np.stack([X+x0,Y+y0],-1).astype(float); dd=din[np.clip(Y+y0,0,W.h-1).astype(int),np.clip(X+x0,0,W.w-1).astype(int)]; base=(rest if rest is not None else 0.)+lo*.25+(hi-lo)*.30*np.sqrt(np.clip(dd/thick,0,1)); base=base if floor is None else np.maximum(base,floor); t=[]
            for i in range(len(gy)-1):
                for j in range(len(gx)-1):
                    if not m[gy[i]:gy[i+1],gx[j]:gx[j+1]].any(): continue
                    o=i*len(gx)+j; t+=[(o,o+1,o+len(gx)+1),(o,o+len(gx)+1,o+len(gx))]
            M.add(W,1,W.world(P.reshape(-1,2),keep(P.reshape(-1,2),base.reshape(-1))),M.item(q,a,res=min(res,.6)),np.stack([X,Y],-1).reshape(-1,2),t,stir=stir*.3,phase=seed*1.7,sort=float(base.mean())-1.)
    for i in range(1,n+1):
        o=ob[i-1]
        if o is None: continue
        y0,y1,x0,x1=o[0].start-3,o[0].stop+3,o[1].start-3,o[1].stop+3; iy,ix=np.clip(np.arange(y0,y1),0,W.h-1),np.clip(np.arange(x0,x1),0,W.w-1); z=(L[np.ix_(iy,ix)]==i)
        z[iy!=np.arange(y0,y1)]=False; z[:,ix!=np.arange(x0,x1)]=False; ar=z.sum()
        if ar<6 or(drop is not None and drop[np.ix_(iy,ix)][z].any()): continue
        if pick is not None: yy,xx=np.nonzero(z); m_=W.m([[xx.mean()+x0,yy.mean()+y0]])[0]
        if pick is not None and not pick(*m_): continue
        ze=cv2.erode(u8(z),disc(1))>0; c=rimmed(bleed(im[np.ix_(iy,ix)],ze if ze.sum()>.3*ar else z),z); a=G(cv2.dilate(u8(z),disc(1)).astype(np.float32),soft); a=np.clip(a*1.25,0,1); a[[0,-1]]=0; a[:,[0,-1]]=0; yy,xx=np.nonzero(z); cx,cy=xx.mean(),yy.mean(); br=np.clip((lum[np.ix_(iy,ix)][z].mean()-l0)/max(l1-l0,1),0,1); dd=np.clip(din[np.ix_(iy,ix)][z].mean()/thick,0,1); h=np.clip((.55*np.sqrt(dd)+.45*br)*(1-jit)+jit*rng.random(),0,1); d=(rest if rest is not None else 0.)+lo+(hi-lo)*h**puff
        if front is not None: d=max(d,front(*W.m([[cx+x0,cy+y0]])[0]))
        hx,hy=(x1-x0)/2/W.d,(y1-y0)/2/W.d; sx,sy=rng.normal(0,tilt,2); sx,sy=np.clip(sx,-.5,.5),np.clip(sy-.10,-.5,.5); u=np.linspace(0,1,3); X,Y=np.meshgrid(u*(x1-x0),u*(y1-y0)); dx,dy=(X-cx)/W.d,(cy-Y)/W.d; r2=((X-cx)/max((x1-x0)/2,1))**2+((Y-cy)/max((y1-y0)/2,1))**2; off=d+sx*dx-sy*dy+bulge*min(hx,hy)*2*(1-r2); off=np.maximum(off,(rest or 0.)+.004)
        if lo<0 and under: off=np.maximum(off,(rest or 0.)+lo*.25+(hi-lo)*.30*np.sqrt(np.clip(din[np.ix_(iy,ix)].max()/thick,0,1))+.012)      # (a bush that stands free: no part of a leaf behind its own dark inside)
        t=[];
        for p in range(2):
            for q in range(2): k=p*3+q; t+=[(k,k+1,k+4),(k,k+4,k+3)]
        P_=np.stack([X+x0,Y+y0],-1).reshape(-1,2).astype(float); M.add(W,1,W.world(P_,keep(P_,off.reshape(-1),h)),M.item(c,a,res=res),np.stack([X,Y],-1).reshape(-1,2),t,stir=stir*(.4+.6*h)*(1 if hold is None else 1-np.clip(hold[0](*W.m([[cx+x0,cy+y0]])[0]),0,1)),phase=rng.random()*6.28,sort=float(d)); got+=1
    return got
def strew(M,W,L,ids,places,seed=1,tilt=.22,stir=.006,img=None,soft=.7,bulge=.10,size=(.9,1.12),turn=28.,hold=None,d=None,tone=1.):
    """whole leaves and flowers once more in other places: where a mass was cut and has to go on. ids: the leaves (numbers in L) to take from; places: (x px, y px, metres off the wall[, which one[, how large]])"""
    im=W.img if img is None else img; rng=np.random.default_rng(seed); ob=nd.find_objects(L); H_,W_=im.shape[:2]; f_=1. if d is None else W.d/d      # (img, d: a picture of another wall and its px per metre)
    for p in places:
        i=int(p[3]) if len(p)>3 and p[3] else int(rng.choice(ids)); o=ob[i-1]; y0,y1,x0,x1=o[0].start-3,o[0].stop+3,o[1].start-3,o[1].stop+3; iy,ix=np.clip(np.arange(y0,y1),0,H_-1),np.clip(np.arange(x0,x1),0,W_-1); z=(L[np.ix_(iy,ix)]==i); z[iy!=np.arange(y0,y1)]=False; z[:,ix!=np.arange(x0,x1)]=False
        ze=cv2.erode(u8(z),disc(1))>0; c=rimmed(bleed(im[np.ix_(iy,ix)],ze if ze.sum()>.3*z.sum() else z),z); a=np.clip(G(cv2.dilate(u8(z),disc(1)).astype(np.float32),soft)*1.25,0,1); a[[0,-1]]=0; a[:,[0,-1]]=0; yy,xx=np.nonzero(z); cx,cy=xx.mean(),yy.mean(); k=(p[4] if len(p)>4 else rng.uniform(*size))*f_; t=np.radians(p[5]+rng.uniform(-turn,turn)*.3 if len(p)>5 else rng.uniform(-turn,turn)); u=np.linspace(0,1,3); X,Y=np.meshgrid(u*(x1-x0),u*(y1-y0)); dx,dy=(X-cx)*k,(Y-cy)*k; P=np.stack([p[0]+dx*np.cos(t)-dy*np.sin(t),p[1]+dx*np.sin(t)+dy*np.cos(t)],-1).reshape(-1,2); hx,hy=(x1-x0)/2/W.d*f_,(y1-y0)/2/W.d*f_; sx,sy=np.clip(rng.normal(0,tilt,2),-.45,.45); r2=((X-cx)/max((x1-x0)/2,1))**2+((Y-cy)/max((y1-y0)/2,1))**2; off=p[2]+(sx*dx-sy*-dy)/W.d+bulge*min(hx,hy)*2*(1-r2); off=np.maximum(off,.004).reshape(-1)
        if hold is not None: w=np.clip(hold[0](*W.m(P).T),0,1); off=off*(1-w)+hold[1]*w
        T=[q for a_ in range(2) for b_ in range(2) for q in((a_*3+b_,a_*3+b_+1,a_*3+b_+4),(a_*3+b_,a_*3+b_+4,a_*3+b_+3))]; M.add(W,1,W.world(P,off),M.item(c*tone,a),np.stack([X,Y],-1).reshape(-1,2),T,stir=stir,phase=rng.random()*6.28,sort=float(p[2]))
def cloth(M,W,mask,off,wave=.03,seed=1,step=14,res=1.,img=None,stir=.02,pin='top'):
    """a cloth on its line: one sheet with folds, held at the top"""
    im=W.img if img is None else img; rng=np.random.default_rng(seed)
    for p in polys(mask,1.,80):
        c,m,x0,y0=crop(W,p,img=im); h,w=m.shape; a=np.clip(G(m.astype(np.float32),.7)*1.15,0,1); a[[0,-1]]=0; a[:,[0,-1]]=0; gx=np.unique(np.r_[np.arange(0,w,step),w]); gy=np.unique(np.r_[np.arange(0,h,step),h]); X,Y=np.meshgrid(gx,gy); v=Y/h; f=rng.uniform(1.4,2.3); ph=rng.uniform(0,6.28); q=X/w*np.pi*2*f+ph+v*rng.uniform(-.8,.8); o=off+wave*(np.sin(q)*(.35+.65*v)+.4*np.sin(2.3*q+1.))+wave*.9*np.sin(v*2.6+ph)*v; t=[]; n=len(gx)
        for i in range(len(gy)-1):
            for j in range(n-1):
                if m[gy[i]:gy[i+1],gx[j]:gx[j+1]].any(): k=i*n+j; t+=[(k,k+1,k+n+1),(k,k+n+1,k+n)]
        M.add(W,1,W.world(np.stack([X+x0,Y+y0],-1).reshape(-1,2).astype(float),o.reshape(-1)),M.item(c,a,res=res),np.stack([X,Y],-1).reshape(-1,2),t,stir=(stir*v**1.3).reshape(-1),phase=ph,sort=off)
def boxed(M,W,x0,x1,y0,y1,d0,d1,front,top=None,end=None,under=None,tone=1.):
    """a block given in metres, its faces painted from places in the picture (px: left, top, right, bottom); ends and underside from its front if nothing better is known"""
    def pic(r):
        if isinstance(r,np.ndarray): return r
        r=[int(round(k)) for k in r]; return W.img[np.ix_(np.clip(np.arange(r[1],max(r[3],r[1]+2)),0,W.h-1),np.clip(np.arange(r[0],max(r[2],r[0]+2)),0,W.w-1))]
    def put(c,A,k=1.): h,w=c.shape[:2]; V=np.array([W.O+a[0]*W.U+a[1]*W.V+a[2]*W.N for a in A]); M.add(W,0,V,M.item(c*np.asarray(k)*tone),quad((0,0),(w,0),(w,h),(0,h)),[[0,1,2],[0,2,3]])
    f=pic(front); put(f,[(x0,y1,d1),(x1,y1,d1),(x1,y0,d1),(x0,y0,d1)]); t=pic(top) if top is not None else f[:max(4,f.shape[0]//2)][::-1]; put(t,[(x0,y1,d0),(x1,y1,d0),(x1,y1,d1),(x0,y1,d1)],1. if top is not None else 1.06)
    n=max(4,min(int((d1-d0)*W.d),f.shape[1])); e=pic(end) if end is not None else f[:,-n:][:,::-1]; g=pic(end) if end is not None else f[:,:n][:,::-1]; g=g[:,::-1] if end is not None else g; put(e,[(x1,y1,d1),(x1,y1,d0),(x1,y0,d0),(x1,y0,d1)],shade([1,0])); put(g,[(x0,y1,d0),(x0,y1,d1),(x0,y0,d1),(x0,y0,d0)],shade([-1,0])); u=pic(under) if under is not None else f[-max(4,f.shape[0]//2):][::-1]; put(u,[(x0,y0,d1),(x1,y0,d1),(x1,y0,d0),(x0,y0,d0)],shade([0,-1]))
def panel(M,W,outer=None,res=1.,img=None,off=0.):
    """the wall itself, with its openings cut out of it, painted clean behind whatever stands off it"""
    o=Box(0,0,W.w,W.h) if outer is None else outer; h=unary_union([k.buffer(0) for k in W.holes]) if W.holes else None; p=o.difference(h) if h is not None else o; c=(W.clean if img is None else img)*W.dark
    x0,y0,x1,y1=[int(round(k)) for k in o.bounds]; it=M.item(c[y0:y1,x0:x1],res=res); n=0
    for q in(p.geoms if hasattr(p,'geoms') else [p]):
        if q.area<4: continue
        for b in bits(W,q): V,T=tri(b); M.add(W,0,W.world(V,off),it,V-[x0,y0],T,flat=True); n+=len(T)
    return n
def cast(W,mask,off,zone=None,k=.30,dx=.35,dy=.60,soft=.28,tone=(.62,1.,.93)):
    """the soft shade a thing standing that far off lays on the wall behind it; only where the wall was painted anew (zone), for elsewhere the painter's own shade is there already. tone: how much of it blue, green and red lose
    (measured in the Films painting: a leaf's shade on a sunlit wall leaves .93 of the blue, .83 of the green, .85 of the red)"""
    d=off*W.d; s=G(cv2.warpAffine(mask.astype(np.float32),np.float32([[1,0,dx*d],[0,1,dy*d]]),(W.w,W.h)),max(1.,soft*d)); t=1-k*s[...,None]*np.float32(tone); z=1. if zone is None else np.clip(G(zone.astype(np.float32),2.),0,1)[...,None]; W.dark=np.minimum(W.dark,1-(1-t)*z)

def dome(M,W,cx,cy,r,rest,h,n=10,m=4,res=1.):
    """a knob"""
    p=shapely.Point(cx,cy).buffer(r); c,_,x0,y0=crop(W,p); V=[(cx,cy)]; o=[rest+h]; a=np.linspace(0,2*np.pi,n,endpoint=False); T=[]
    for i in range(1,m+1): f=i/m*np.pi/2; V+=[(cx+r*np.sin(f)*np.cos(t),cy+r*np.sin(f)*np.sin(t)) for t in a]; o+=[rest+h*np.cos(f)]*n
    T+=[(0,1+i,1+(i+1)%n) for i in range(n)]
    for i in range(m-1): T+=[q for j in range(n) for q in((1+i*n+j,1+i*n+n+j,1+i*n+n+(j+1)%n),(1+i*n+j,1+i*n+n+(j+1)%n,1+i*n+(j+1)%n))]
    V=np.array(V); M.add(W,0,W.world(V,np.array(o)),M.item(c,res=res),(V-[cx,cy])*.94+[cx-x0,cy-y0],T)

def alongrows(c,k):
    """what is missing is carried on along its row (boards, courses): from one side to the other; rows with nothing in them take the nearest"""
    o=c.copy(); x=np.arange(c.shape[1]); full=np.zeros(c.shape[0],bool)
    for y in range(c.shape[0]):
        i=np.flatnonzero(k[y]); 
        if len(i)<4: continue
        full[y]=True; j=np.flatnonzero(~k[y])
        for q in range(3): o[y,j,q]=np.interp(j,i,c[y,i,q])
    if full.any() and not full.all(): n=np.abs(np.arange(len(full))[:,None]-np.flatnonzero(full)[None]).argmin(1); o=o[np.flatnonzero(full)[n]]
    return o
def shot(M,W,A,E,img,d=200.,tone=1.,kind=0,n=1,keep=None,rows=False):
    """a flat piece given by its four corners in the world, painted with what a painting (its eye E, its picture) shows there; keep: a mask of that painting that may be used, the rest is carried on from it"""
    A=np.asarray(A,float); w=max(3,int(round(max(np.linalg.norm(A[1]-A[0]),np.linalg.norm(A[2]-A[3]))*d))); h=max(3,int(round(max(np.linalg.norm(A[3]-A[0]),np.linalg.norm(A[2]-A[1]))*d))); u,v=np.meshgrid((np.arange(w)+.5)/w,(np.arange(h)+.5)/h); X=(A[0]*(1-u)[...,None]+A[1]*u[...,None])*(1-v)[...,None]+(A[3]*(1-u)[...,None]+A[2]*u[...,None])*v[...,None]; q=E.at(X); c=cv2.remap(img,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
    if keep is not None:
        k=cv2.remap(u8(keep)*255,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR)>127; c=(alongrows(c,k) if rows else bleed(c,k)) if k.sum()>6 else c
    M.add(W,kind,A,M.item(c*np.asarray(tone,np.float32)),quad((0,0),(w,0),(w,h),(0,h)),[[0,1,2],[0,2,3]]); return c

# ---- light, files ------------------------------------------------------------------------------------------------------------------
def soaked(S):
    """where nothing lies the colour of what lies nearest goes on (the alpha stays nought): the sheet's smaller sizes then never pull a dark rim in"""
    a=(S[...,3]>0).astype(np.float32); c=S[...,:3].astype(np.float32); ls=[(c*a[...,None],a)]
    while min(ls[-1][1].shape)>4: q,w=ls[-1]; s_=(max(1,q.shape[1]//2),max(1,q.shape[0]//2)); ls.append((cv2.resize(q,s_,interpolation=cv2.INTER_AREA),cv2.resize(w,s_,interpolation=cv2.INTER_AREA)))
    o=ls[-1][0]/np.maximum(ls[-1][1],1e-4)[...,None]
    for q,w in ls[-2::-1]: up=cv2.resize(o,(q.shape[1],q.shape[0]),interpolation=cv2.INTER_LINEAR); k=np.clip(w,0,1)[...,None]; o=q+up*(1-k)
    out=S.copy(); e=S[...,3]==0; out[e,:3]=np.clip(o[e]+.5,0,255).astype(np.uint8); return out
def write(M,light,name):
    """light(world, group) -> where on the lamps' map, for parts that have no place of their own there (glow.py); out/<name>.png (rgba) and out/<name>.bin: beyond, beyond_leaves, loggia, loggia_leaves, legs, legs_leaves (the long aqueduct's: drawn with it, carried with the room)"""
    S=M.sheet; H,W=S.shape[:2]; cv2.imwrite(R+f'out/{name}.png',soaked(S)); f=open(R+f'out/{name}.bin','wb'); ks=[(g,k) for g in('beyond','loggia','legs') for k in(0,1)]; f.write(struct.pack('<i',len(ks))); z={}
    for g,k in ks:
        ps=[p for p in M.parts if p['g']==g and p['k']==k]; ps=sorted(ps,key=lambda p:p['sort']) if k else ps; v,u,l,t,b,o=[],[],[],[],0,[]
        for p in ps: v.append(p['v']); u.append(M.uv(p)); l.append(np.c_[(np.c_[p['l'][:,0]/2048,1-p['l'][:,1]/2048] if 'l' in p else light(p['v'],g)),p['st'],p['ph']]); t.append(p['t']+b); o.append(np.full(len(p['t']),p['flat'])); b+=len(p['v'])
        v,u,l,t=[(np.concatenate(a) if a else np.zeros((0,c))) for a,c in((v,3),(u,2),(l,4),(t,3))]; nm=g+('_leaves' if k else ''); uu=u.copy(); uu[:,1]=1-uu[:,1]; f.write(struct.pack('<16sii',nm.encode(),len(v),t.size)); f.write(v.astype('<f4').tobytes()); f.write(uu.astype('<f4').tobytes()); f.write(l.astype('<f4').tobytes()); f.write(t.astype('<i4').tobytes()); z[nm+'_v'],z[nm+'_u'],z[nm+'_t'],z[nm+'_o']=v.astype(np.float32),u.astype(np.float32),t.astype(np.int32),np.concatenate(o) if o else np.zeros(0,bool); print('%-16s %6d corners %6d triangles'%(nm,len(v),len(t)))
    f.close(); np.savez(R+f'out/{name}.npz',**z); print('sheet',W,'x',H,'%.0f%% full'%(100*(S[...,3]>0).mean()),len(M.items),'pieces')
