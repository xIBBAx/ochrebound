# soundfix.py (after bunting.py) : two things in the Sound painting that the rest of the world knows nothing of. The half window that looks out over the awning
#   beside the pergola's post, with a grey patch at the corner: the wall there is plain plaster (the page's own wall has none either, walls.py). And
#   the banner's tassels: the banner is a cloth of its own that moves before the awning, and they stayed behind on it.
# in/out: up/sound.png      --dry: only the picture /tmp/sf.jpg
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
im=cv2.imread(R+'up/sound.png').astype(np.float32); H,W=im.shape[:2]; assert W==3840
V=View('sound'); X0,Y0=3137,1228; pt=lambda P:np.round((np.array(P,float)/1.6+[X0,Y0])*16).astype(np.int32); G=lambda a,s:cv2.GaussianBlur(a,(0,0),s); x0,y0,x1,y1=3100,1200,3700,2100; c=im[y0:y1,x0:x1].copy(); sat=(c[...,2]-c[...,0])/np.maximum(c[...,2],1)
def poly(P): m=np.zeros((H,W),np.uint8); cv2.fillPoly(m,[pt(P)],255,cv2.LINE_AA,4); return m[y0:y1,x0:x1].astype(np.float32)/255
# 1  the window: the wall's own plaster from three metres higher up, along the wall
box=poly([(404,858),(590,856),(602,900),(694,904),(772,1062),(700,1062),(600,1040),(455,1012),(436,930)]); red=cv2.morphologyEx((sat>.66).astype(np.uint8),cv2.MORPH_OPEN,np.ones((3,3))); n,l,s,_=cv2.connectedComponentsWithStats(red); lintel=poly([(404,850),(590,850),(590,930),(404,930)])>.5; red=np.isin(l,1+np.flatnonzero(s[1:,4]>4000))&~lintel; keep=cv2.dilate(red.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9)))
m=np.where(keep>0,0,box); yy,xx=np.mgrid[y0:y1,x0:x1].astype(np.float64); D=np.stack([((xx+.5)/W*2-1)*V.t*V.ar,(1-(yy+.5)/H*2)*V.t,np.ones_like(xx)],-1)@V.B.T; k=(3.7-V.e[0])/np.where(np.abs(D[...,0])<1e-6,1e-6,D[...,0]); P=V.e+D*k[...,None]
q=P.copy(); q[...,1]+=3.05; q[...,2]-=.15; u,v,z=V.project(q); new=cv2.remap(im,(u*W-.5).astype(np.float32),(v*H-.5).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
rim=(cv2.dilate((m>.5).astype(np.uint8),np.ones((25,25)))>0)&(m<.02)&(keep==0)&(P[...,2]>2.5)&(P[...,2]<4.9)&(sat<.5)&(c.mean(-1)>150); d=np.median(c[rim],0)-np.median(new[(m>.5)&(P[...,2]<4.9)],0); print('plaster: %d px, tone moved by'%int((m>.5).sum()),d.round(1)); w=G(m,1.6)[...,None]; w=np.where(keep[...,None]>0,0,w); c=c*(1-w)+np.clip(new+d,0,255)*w
# 2  the tassels: the awning's own cloth. Everything under the hem that is neither cloth nor leaf
hem=np.interp(xx[0],[3170,3385],[2019,2026]); f=(xx>3150)&(xx<3398)&(yy>hem[None]+.5)&(yy<2064); dark=(sat>.74)&(c.max(-1)<150); med=np.median(c[f&dark],0); leaf=(c[...,1]>.62*c[...,2])&(sat>.55)&(c[...,2]>95); leaf=cv2.morphologyEx(leaf.astype(np.uint8),cv2.MORPH_OPEN,np.ones((5,5)))>0; leaf&=xx<3216
odd=f&(np.abs(c-med).max(-1)>26)&~leaf; odd=cv2.morphologyEx(odd.astype(np.uint8),cv2.MORPH_OPEN,np.ones((2,2))); tas=cv2.dilate(odd,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9)))&f.astype(np.uint8)&~cv2.dilate(leaf.astype(np.uint8),np.ones((3,3))); print('tassels: %d px'%int(tas.sum()),'cloth',med.round())
hole=f&(tas>0); src=np.clip(c,0,255).astype(np.uint8); up=((yy<=hem[None]+.5)&(xx>3150)&(xx<3410)).astype(np.uint8); o=cv2.inpaint(src,cv2.dilate(hole.astype(np.uint8),np.ones((1,1)))|(up&(yy>hem[None]-14)),7,cv2.INPAINT_TELEA).astype(np.float32)      # the banner itself lends nothing
g_=np.random.default_rng(4).normal(0,1,tas.shape).astype(np.float32); g_=G(g_,1.0); g_/=g_.std(); g2=np.random.default_rng(5).normal(0,1,tas.shape).astype(np.float32); g2=cv2.GaussianBlur(g2,(0,0),sigmaX=5,sigmaY=1.2); g2/=g2.std(); a=G(hole.astype(np.float32),.8)[...,None]; a=np.where((yy<=hem[None]-.5)[...,None],0,a); o=o*(1+(.07*g_+.05*g2)[...,None]); c=c*(1-a)+o*a
cv2.imwrite('/tmp/sf.jpg',np.hstack([im[y0:y1,x0:x1],np.clip(c,0,255)]).astype(np.uint8),[1,92])
if '--dry' not in sys.argv: im[y0:y1,x0:x1]=c; cv2.imwrite(R+'up/sound.png',np.clip(im+.5,0,255).astype(np.uint8))
