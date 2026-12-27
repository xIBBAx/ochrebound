# figures.py : who is at work in the street, cut out of the resting picture of each stall. The loops hold only what differs from that picture, so without it a worker who keeps still has no body.
#   Where the resting picture is not the empty street the standing one is painted with, somebody is: there it goes on being drawn (MenuStreet.cs, Figures); all else of it fades as the street stands up.
#   A figure painted sharply is outlined by SAM 2.1, one that is only a soft shape under what moves by that difference, inside a rough line (KEEP); what is a thing of the stall and not of the figure is left out (NOT).
#   -> out/figures.txt : stall | x y x y .. | a b c .. (corners as parts of the picture from its bottom left corner, and the triangles between them; Editor/MenuWorldBuilder.cs, Figures), look/people/figures.jpg
import sys,os; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street','/mnt/d/ochrebound-handoff/menu360/tools/relief']
from actors import *
import scipy.ndimage as nd
from people import WHO,Seer
from shapely.geometry import Polygon
from kit import tri
PPU,TOP,X0=219.2941,8.4807,-.8595
SHARP=dict(woman='press',smith='smith',baker='baker',potter='potter',reader='reader',comma='comma')
KEEP=dict(press=[[(60,60),(250,60),(250,260),(215,300),(215,400),(140,400),(140,260),(60,260)],[(498,132),(600,132),(600,240),(498,240)]],smith=[[(452,222),(562,222),(562,271),(452,271)]],carpenter=[[(330,180),(520,180),(520,300),(330,300)],[(350,385),(385,385),(385,460),(350,460)]],scribe=[[(310,150),(500,150),(500,468),(310,468)]],binder=[[(280,120),(560,120),(560,370),(280,370)]],
 baker=[[(335,185),(418,185),(418,238),(335,238)]],reader=[[(385,178),(500,178),(500,285),(385,285)]])      # (the light on the wall beside her is the wall's)
def paper(n):
    """the empty street in that stall's own pixels"""
    p=cv2.imread(R+'street/day.png',-1); l,t,w,h=STALLS[n]; q=PPU/FP; X,Y=np.meshgrid(np.arange(w),np.arange(h)); return cv2.remap(cv2.GaussianBlur(p,(0,0),.45),((l-X0)*PPU+(X+.5)*q-.5).astype(np.float32),((TOP-t)*PPU+(Y+.5)*q-.5).astype(np.float32),cv2.INTER_LINEAR).astype(np.float32)
def differs(n):
    b=base(n).astype(np.float32); g=paper(n); return b,g,np.abs(cv2.GaussianBlur(b[...,:3],(0,0),1.)-cv2.GaussianBlur(g[...,:3],(0,0),1.)).max(-1)*(b[...,3]>250)
E_=lambda k:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*k+1,2*k+1))
def sam(S,who,n,b,g):
    _,bx,inn,out=WHO[who]; h,w=b.shape[:2]; a=b[...,3:]/255; im=(b[...,:3]*a+g[...,:3]*(1-a)).clip(0,255).astype(np.uint8); s=max(h,w); q=np.zeros((s,s,3),np.uint8); q[:h,:w]=im; P=lambda L:[tuple(float(v) for v in px(n,*p)) for p in L]; m=S(q,(*px(n,bx[0],bx[3]),*px(n,bx[2],bx[1])),P(inn),P(out)); return m[:h,:w]>0
def mask(S,n):
    b,g,d=differs(n); h,w=d.shape; o=np.zeros((h,w),bool); soft=cv2.morphologyEx((d>10).astype(np.uint8),cv2.MORPH_CLOSE,E_(3))>0
    for who,st in SHARP.items():
        if st==n: m=sam(S,who,n,b,g); o|=cv2.dilate(m.astype(np.uint8),E_(1))>0
    if n in KEEP:
        k=np.zeros((h,w),np.uint8)
        for q in KEEP[n]: cv2.fillPoly(k,[np.int32(q)],1)
        o|=soft&(k>0)
    o=cv2.morphologyEx(o.astype(np.uint8),cv2.MORPH_CLOSE,E_(2)); o=cv2.morphologyEx(o,cv2.MORPH_OPEN,E_(1)); c,L,s,_=cv2.connectedComponentsWithStats(o); o=np.isin(L,[i for i in range(1,c) if s[i,4]>120]); o=nd.binary_fill_holes(o)&(b[...,3]>200); return b,g,d,o
def lines(m,tol=.7):
    c,_=cv2.findContours(m.astype(np.uint8),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE); o=[]
    for q in c:
        p=cv2.approxPolyDP(q,tol,True).reshape(-1,2)+.5
        if len(p)>3: o.append(p)
    return o
def mesh(L):
    V,T,k=[],[],0
    for q in L:
        p=Polygon(q); p=p if p.is_valid else max(getattr(p.buffer(0),'geoms',[p.buffer(0)]),key=lambda z:z.area); v,t=tri(p); a=v[t]; u=a[:,1]-a[:,0]; w=a[:,2]-a[:,0]; ar=abs(u[:,0]*w[:,1]-u[:,1]*w[:,0]).sum()/2; assert abs(ar-p.area)<.004*p.area,(ar,p.area); V.append(v); T.append(np.asarray(t)+k); k+=len(v)
    return np.concatenate(V),np.concatenate(T)
if __name__=='__main__':
    S=Seer(int(os.environ.get('THREADS','5'))); r=[]; T=[]
    for n in STALLS:
        b,g,d,m=mask(S,n); L=lines(m); h,w=m.shape; V,t=mesh(L); T.append(f'{n} | '+' '.join('%.5f %.5f'%(x/w,1-y/h) for x,y in V)+' | '+' '.join(str(i) for i in t.ravel())); a=b[...,3:]/255; v=b[...,:3].copy(); v[~m]=v[~m]*.25+np.float32([90,40,90])*.75; v=v.clip(0,255).astype(np.uint8); [cv2.polylines(v,[np.int32(q*8)],True,(0,255,255),1,cv2.LINE_AA,3) for q in L]; y,x=np.nonzero(m); y0,y1,x0,x1=max(y.min()-12,0),y.max()+13,max(x.min()-12,0),x.max()+13; v=v[y0:y1,x0:x1]; s=min(880/v.shape[1],640/v.shape[0]); v=cv2.resize(v,None,fx=s,fy=s,interpolation=cv2.INTER_CUBIC); cv2.putText(v,n,(6,22),0,.7,(255,255,255),2); r.append(cv2.copyMakeBorder(v,0,644-v.shape[0],0,884-v.shape[1],cv2.BORDER_CONSTANT)); print(n,'%d outlines, %d corners, %.1f %%'%(len(L),sum(len(q) for q in L),100*m.mean()))
    open(R+'out/figures.txt','w').write('\n'.join(T)+'\n'); cv2.imwrite(R+'look/people/figures.jpg',np.vstack([np.hstack(r[i:i+3]) for i in(0,3,6)]),[1,88]); print(os.path.getsize(R+'out/figures.txt'),'bytes')
