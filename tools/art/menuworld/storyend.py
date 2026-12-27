# storyend.py (storyfar.py) : where the house next door ends. The Story painting carries its wall on to the far gate, with roofs, shutters, a barrel and a corner stone,
#   all of it within two degrees of the street's own direction; the house itself ends at x 18.565. What lay past that line hung on the sky before the Titan as soon as the
#   eye moved, and by night it was cut to pieces even at rest. Now the house ends where it ends, with its own line of ink, and past it the street's paving goes on to the gate.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
W,H=3840,2160; ZF=-7.679; XE=18.565; YL=-.8; V=View('story')
def px(P): u,v,_=V.project(np.asarray(P,np.float64)); return np.stack([u*W,v*H],-1)
_n=N['story']; _t=np.tan(np.radians(_n['fov'])/2); _y,_p=np.radians(_n['yaw']),np.radians(_n['pitch'])
_B=np.array([[np.cos(_y),0,np.sin(_y)],[0,1,0],[-np.sin(_y),0,np.cos(_y)]])@np.array([[1,0,0],[0,np.cos(_p),-np.sin(_p)],[0,np.sin(_p),np.cos(_p)]])
def lane(x,y):                                                            # the lane's x and z under a pixel (centres at .5)
    d=np.stack([(2*x/W-1)*_t*W/H,(1-2*y/H)*_t,np.ones_like(x)],-1)@_B.T; k=(YL-V.e[1])/np.where(d[...,1]<-1e-6,d[...,1],np.nan); return V.e[0]+d[...,0]*k,V.e[2]+d[...,2]*k
END=px([(XE,y,ZF) for y in np.arange(8.40,YL-.001,-.05)])                  # the line the house ends on, downwards
xe=lambda y:np.interp(y,END[:,1],END[:,0])
BOT=min(float(px((XE,YL,ZF))[1]),H-0.)                                  # its foot stands below the picture's frame
# the old things' left outline on the paving, downwards: gate, barrel, grass, corner stone, grass, the wall's own foot
LEFT=[(2799,1744),(2801,1752),(2803,1772),(2803,1784),(2788,1788),(2786,1800),(2786,1842),(2790,1862),(2800,1872),(2826,1876),(2829,1886),(2812,1890),(2806,1905),(2804,1945),(2812,1953),(2812,1986),(2838,1996),(2850,2003),(2893,2005),(2911,2004),(2914,2020),(2927,2050),(2941,2079),(2944,2092),(2949,2120),(2954,2160)]
CUT=2005                                                                  # the joint between two rows of stones under which nothing stood any more but the wall's foot
# the lane right of the channel, painted anew as one pavement (gen/farlane: the copies laid here before stood twice side by side); FAR brings that picture on to the painting's pixels
FAR=np.array([[1.0001298459, 0.0004921987, 0.5300484649], [0.0003072486, 1.0027355528, -1.3486938754], [3.917e-07, 1.4838e-06, 1.0]])
def seam(C):
    """column by column the row where two pictures differ least, no more than one step from column to column"""
    D=C.copy(); h,w=D.shape
    for x in range(1,w): p=D[:,x-1]; D[:,x]+=np.minimum(np.minimum(np.r_[1e9,p[:-1]],p),np.r_[p[1:],1e9])
    y=np.zeros(w,int); y[-1]=D[:,-1].argmin()
    for x in range(w-2,-1,-1): a=max(y[x+1]-1,0); y[x]=a+D[a:y[x+1]+2,x].argmin()
    return y
def relaid(o,more):
    """the new pavement on the painting: from the channel's kerb to the house's end line, and past that line, where only an eye further left looks, stones of the same pavement from further on and nearer the channel, joined along the joints"""
    y0,y1,x0,x1=1740,H,2620,2990+max(int(more)-3,0); K=np.array([[1536/630,0,-2480*1536/630],[0,1024/420,-1740*1024/420],[0,0,1]]); N_=np.linalg.inv(FAR)@K; yy,xx=np.mgrid[y0:y1,x0:x1].astype(np.float64)+.5; r=yy[:,0]; e=xe(r)-5.; jj=np.arange(y1-y0)[:,None]; lx,lz=lane(xx,yy)
    P=cv2.GaussianBlur(cv2.imread(R+'gen/farlane/out.png').astype(np.float32),(0,0),.85)
    def at(q): u=N_@np.stack([q[...,0].ravel(),q[...,1].ravel(),np.ones(q[...,0].size)]); u=(u[:2]/u[2]).reshape(2,*lx.shape)-.5; return cv2.remap(P,u[0].astype(np.float32),u[1].astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
    new=at(np.stack([xx,yy],-1)); old=o[y0:y1,x0:x1]; side=lambda c:np.clip((xx-c)/2.+.5,0,1)
    a0,a1=1992-y0,2036-y0; C=((cv2.GaussianBlur(old[a0:a1],(0,0),.8)-cv2.GaussianBlur(new[a0:a1],(0,0),.8))**2).sum(-1); cut=a0+seam(C)
    m=np.clip((cut[None]-jj)/2.+.5,0,1)*np.clip((-4.86-lz)/np.maximum(np.abs(np.gradient(lz,axis=1)),1e-4)/2.+.5,0,1)*np.clip((yy-1744.5)/2.5,0,1)*(1-side(e[:,None]+8 if more<=3 else e[:,None]+1)); out=old*(1-m[...,None])+new*m[...,None]
    if more>3:
        end=lambda x:ZF-(x-XE)*(V.e[2]-ZF)/(XE-V.e[0]); tone=lambda i:cv2.GaussianBlur(i,(0,0),sigmaX=30,sigmaY=5)                      # z of the end line's ray over the lane
        x_=np.where(lx<45,38+(lx-30)*.8,lx+5.); x_=np.where(x_>97,194-x_,x_); z_=lz; k=np.zeros_like(lz)
        for _ in range(4): over=z_<end(x_)+.12; z_=np.where(over,z_+(-5.15-end(lx)-.9),z_); k+=over
        lap=(lz<end(lx)+.9)&(k==0); z_=np.where(lap,lz+(-5.15-end(lx)-.9),z_); q=px(np.stack([np.where(lap|(k>0),x_-1.7*np.maximum(k-1,0),lx),np.full_like(lx,YL),z_],-1)); far=at(q); far=far+(cv2.GaussianBlur(new,(0,0),sigmaX=1,sigmaY=5)*0)
        # row by row: the tone the pavement has just before the line, and the seam where the two differ least
        f=np.round(e-x0).astype(int); w=30; ref=np.stack([out[j,max(c-90,0):c-4].mean(0) for j,c in enumerate(f)]); got=np.stack([far[j,max(c-w,0):c+60].mean(0) for j,c in enumerate(f)]); d=np.stack([cv2.GaussianBlur((ref-got)[:,c][None].astype(np.float32),(0,0),9,borderType=cv2.BORDER_REPLICATE)[0] for c in range(3)],-1); far=far+d[:,None]
        C=np.stack([((cv2.GaussianBlur(out[j:j+1,c-w:c-3],(3,1),.7)-cv2.GaussianBlur(far[j:j+1,c-w:c-3],(3,1),.7))**2).sum(-1)[0] for j,c in enumerate(f)]); s=seam(C.T); line=(f-w+s+x0+.5)[:,None]; t=side(line)*np.clip((yy-1744.5)/2.5,0,1); t=t*np.clip((e[:,None]+5+more-xx)/2.+.5,0,1); out=out*(1-t[...,None])+far*t[...,None]
    o=o.copy(); o[y0:y1,x0:x1]=out; return o
def paving(O,more=3):
    """O: the painting (float). more: how far past the end line, in pixels (the page wants the lane that lies behind the house as well). Returns it with the lane's paving carried on over everything that stood on it left of the house's end line, and the mask of what was laid."""
    m=np.zeros((H,W),np.uint8); ys=np.arange(1744,BOT+1,2.); poly=LEFT+[(xe(y)+more,y) for y in ys[::-1]]; cv2.fillPoly(m,[np.int32(np.round(np.float32(poly)))],1); soft=cv2.GaussianBlur(cv2.dilate(m,np.ones((5,5),np.uint8)).astype(np.float32),(0,0),1.8)
    y0,y1,x0,x1=1740,H,2560,2990+max(int(more)-3,0); yy,xx=np.mgrid[y0:y1,x0:x1].astype(np.float64)+.5; lx,lz=lane(xx,yy); L=np.array([q for q in LEFT if q[1]>CUT],float); r=np.arange(y0,y1)+.5
    first=np.where(r<CUT,np.interp(r,[1744,1786,1800,1875,1888,1950,CUT],[2795,2782,2780,2788,2799,2800,2801]),np.interp(r,L[:,1],L[:,0])-7.); zl=np.array([lane(np.array([a]),np.array([q]))[1][0] for a,q in zip(first,r)])
    lo=-4.99; step=np.maximum(lo-zl-.06,.45); up=r<CUT                       # as much paving as there is between the channel's kerb and the first thing, row by row
    for g in(up,~up): step[g]=cv2.GaussianBlur(step[g].astype(np.float32)[None],(0,0),8,borderType=cv2.BORDER_REPLICATE)[0]
    step=step[:,None]; zl=zl[:,None]; k=np.ceil(np.maximum(zl-lz,0)/step); q=px(np.stack([lx,np.full_like(lx,YL),lz+k*step],-1))-.5
    new=cv2.remap(O,q[...,0].astype(np.float32),q[...,1].astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
    # far off the gate's shade lies across the lane at a slant: there each row goes on in its own tone, and only the stones' grain is moved over
    i=np.arange(y1-y0); f=first-x0; t=np.stack([O[y0+j,x0+int(c)-46:x0+int(c)-4].mean(0) for j,c in zip(i,f)]); t=cv2.GaussianBlur(t[:,None].astype(np.float32),(1,0),0,sigmaY=1.2)[:,0] if 0 else t; fine=new-cv2.GaussianBlur(new,(0,0),sigmaX=26,sigmaY=.6); far=(1-np.clip((r-1840)/60,0,1))[:,None,None]; far=far*far*(3-2*far); new=new*(1-far)+(t[:,None]+fine*.9)*far
    a=soft[y0:y1,x0:x1,None]; o=O.copy(); o[y0:y1,x0:x1]=O[y0:y1,x0:x1]*(1-a)+new*a
    return relaid(o,more),m
def front(O):
    """what the end line would cut in two moves over, whole, on to the house: the small window, the door's stone surround; and door and surround go down past the frame, where the painter had already set their foot"""
    ys=np.arange(H)+.5; e=xe(ys); D=np.interp(ys,[1290,1335,1500,1572,1602,1640,1790,1880,1980,2060,2080,2160],[0,e[1335]+5-2849.5,e[1500]+5-2856.5,6,4,0,e[1790]+8-2921,e[1880]+8-2928,e[1980]+8-2935,e[2060]+8-2939,e[2079]+8-2942,e[2079]+8-2942]); D=cv2.GaussianBlur(np.maximum(D,0).astype(np.float32)[None],(0,0),7)[0]
    y0,y1,x0,x1=1240,H,2780,3140; yy,xx=np.mgrid[y0:y1,x0:x1].astype(np.float32); t=np.clip((xx+.5-e[y0:y1,None])/150,0,1); f=1-t*t*(3-2*t); f=np.where(xx+.5<e[y0:y1,None]-12,0,f); o=O.copy(); o[y0:y1,x0:x1]=cv2.remap(O,(xx-D[y0:y1,None]*f).astype(np.float32),yy,cv2.INTER_CUBIC)
    # the foot
    top=2076; up=86; q=o.copy(); yy,xx=np.mgrid[top:H,2930:3060].astype(np.float32); s=np.minimum(yy-top,up)*0+up; sl=(e[top:H]-e[top-up:H-up])[:,None]*.86; n=cv2.remap(q,(xx-sl).astype(np.float32),(yy-s).astype(np.float32),cv2.INTER_CUBIC)
    # right edge of the door leaf, as it leans; to the right of it the painting stays
    r=np.interp(yy[:,0],[2070,2130,2160],[3013.5,3018.5,3021.])[:,None]; a=np.clip((r-xx)/4+.5,0,1)*np.clip((yy-top)/5,0,1)*(xx>e[top:H,None]-1.5); o[top:H,2930:3060]=q[top:H,2930:3060]*(1-a[...,None])+n*a[...,None]
    return o
def ink(O):
    """the end of the wall and the lower edge of its eave, in the painter's own line"""
    s=8; x0,y0,x1,y1=2700,630,2990,H; a=np.zeros(((y1-y0)*s//2,(x1-x0)*s//2),np.uint8); f=s//2; pts=lambda q:[np.int32(np.round((np.asarray(q)-[x0,y0])*f*16))]
    ys=np.arange(661,BOT+4,4.); w=lambda n,sd:cv2.GaussianBlur(np.random.default_rng(sd).normal(0,1,(1,n)).astype(np.float32),(0,0),7)[0]*2.0
    line=np.stack([xe(ys)+1.1+w(len(ys),3)*.35,ys],-1); cv2.polylines(a,pts(line),False,255,int(3.1*f),cv2.LINE_AA,4); cv2.polylines(a,pts([(2752.5,662.),(2765,661.8),(2776,661.2),(2788,660.4)]),False,255,int(3.4*f),cv2.LINE_AA,4)
    a=cv2.resize(a,(x1-x0,y1-y0),interpolation=cv2.INTER_AREA).astype(np.float32)/255; o=O.copy(); c=np.array([34,52,84],np.float32); k=(a*.86)[...,None]; o[y0:y1,x0:x1]=o[y0:y1,x0:x1]*(1-k)+c*k; return o
if __name__=='__main__':
    O=cv2.imread(R+'up/story.png').astype(np.float32); o=front(O); o,m=paving(o); o=ink(o); g=o.copy(); yy,xx=np.mgrid[0:H,0:W]; ab=(xx+.5<xe(yy+.5))&(yy<1746)&(yy>662); g[ab]=g[ab]*.25+np.array([235,205,190])*.75; x0,y0,x1,y1=2640,1240,3140,2160
    cv2.imwrite('/tmp/w/end.jpg',np.hstack([cv2.resize(np.clip(q[y0:y1,x0:x1],0,255).astype(np.uint8),None,fx=2,fy=2,interpolation=cv2.INTER_CUBIC) for q in(O,g)]),[1,92])
