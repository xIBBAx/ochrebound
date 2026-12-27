# sidewall.py : the tall house's side wall (x 3.70) painted anew for the house as it stands now. Its corner is open (paper stall, balcony), so door, windows and creeper move back along it.
#   in: out/_wall_e.png as walls.py lays it on the page, relief/masks/side_*.png (SAM). out: relief/side_clean.png (bare wall, y 7.61 .. 1.475), relief/side_img.png (with all that hangs on it), relief/side_top.png (y 8.9 .. 7.61, for the
#   pane above), relief/masks/sided_*.png (outlines in the new places)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/relief']
import ast
from kit import *; from find import *
S=1488/4.94; TOP=8.9; SIDE=7.61; FOOT=1.475; UP=int(round((TOP-SIDE)*S)); MK=lambda n:cv2.imread(R+f'relief/masks/side_{n}.png',0)>127
SHIFT=dict(door=(369,0),bars=(201,0),shut=(362,196),vine=(464,0)); H=int(round((SIDE-FOOT)*S)); W_=1488
def box(b,h=H,up=0): yy,xx=np.mgrid[0:h,0:W_]; return (xx>=b[0])&(xx<b[2])&(yy>=b[1]+up)&(yy<b[3]+up)
SUR=dict(door=[(306,1095,639,1790),(331,1058,619,1097),(277,1040,664,1059),(298,1790,645,1900),(303,1766,639,1792)],bars=[(940,1090,1197,1392)],shut=[(274,163,547,575)])       # surrounds and what goes with them (px)
OBJ=dict(door=('canopy','brl','brr','plate'),bars=('sill2',),shut=('sill1','shl','shr'))
if __name__=='__main__':
    t=ast.parse(open(R+'tools/walls.py').read()); fn=[n for n in t.body if isinstance(n,ast.FunctionDef) and n.name=='agree'][0]; exec(compile(ast.Module([fn],[]),'agree','exec')); p=agree(cv2.imread(R+'out/_wall_e.png').astype(np.float32)); r0=int(round((11.6-TOP)*S)); big=p[r0:r0+UP+H].astype(np.float32); h=big.shape[0]; src=big[UP:]; yy,xx=np.mgrid[0:h,0:W_]; f=MK('vine')
    from masks import ask
    m=ask(src.clip(0,255).astype(np.uint8),dict(bush=(0,1640,275,1846,[(60,1800),(120,1760),(200,1790),(235,1810)],[(280,1700),(20,1650)]),trunk=(2,1560,104,1846,[(48,1650),(60,1700),(52,1765),(72,1815)],[(120,1740),(20,1760),(150,1800)])),pad=60,least=200); bush,trunk=m['bush'],m['trunk']
    vine=(f&(np.mgrid[0:H,0:W_][1]<215))|bush|trunk; n,l,st,_=cv2.connectedComponentsWithStats(u8(vine)); keep=np.zeros(n,bool)
    for i in range(1,n): keep[i]=st[i,4]>380 and not(st[i,2]>3.*st[i,3])
    vine=keep[l]&vine; flw=MK('flowers')&vine
    # bare wall: everything that hangs there, its shade and the coarse bricks at the far end off
    g=lambda b:box(b,h,UP); full=np.zeros((h,W_),bool); full[UP:]=cv2.dilate(u8(vine|(f&(np.mgrid[0:H,0:W_][1]<300))),disc(23))>0; off=g((236,926,740,1900))|g((876,1056,1268,1512))|g((236,146,606,690))|full|g((0,600,300,940))|g((0,-UP,216,206))|(xx<200)|g((905,-UP,1488,345))
    foot=yy>UP+1700; wd=np.zeros((h,W_),bool); wd[UP:]=cv2.dilate(u8(f&(np.mgrid[0:H,0:W_][1]>600)),disc(5))>0; s=clean(big.clip(0,255).astype(np.uint8),wd,grow=2,fine=False).astype(np.float32); ob=(yy>UP+1640)|g((1256,626,1488,806))|g((1226,1286,1444,1534))|(yy<int(.25*S))
    b=plain(np.where(foot[...,None],s[UP+1690][None],s),off&~foot,ob,seed=5)[0].astype(np.float32); b=np.where((off&~foot)[...,None],b,s); m_=760; ix=np.where(np.arange(W_)<m_,np.minimum(2*m_-np.arange(W_),W_-1),np.arange(W_)); k=np.clip((yy-UP-1688)/14.,0,1)[...,None]*(xx<m_)[...,None]; b=b*(1-k)+s[:,ix]*k
    # one neat hole in the plaster stays where the coarse bricks were: the lower one, turned over
    q=s[UP+1262:UP+1556,1206:1466][:,::-1]; qh,qw=q.shape[:2]; yq,xq=np.mgrid[0:qh,0:qw]; a=np.clip(np.minimum.reduce([xq,qw-1-xq,yq,qh-1-yq])/26.,0,1); a=(a*a*(3-2*a))[...,None]; X0,Y0=1080,UP+95; z=b[Y0:Y0+qh,X0:X0+qw]; q=q+(G(z,40.)-G(q,40.)); b[Y0:Y0+qh,X0:X0+qw]=z*(1-a)+q*a
    top=b[:UP]; b=b[UP:]; cv2.imwrite(R+'relief/side_top.png',top.clip(0,255).astype(np.uint8)); cv2.imwrite(R+'relief/side_clean.png',b.clip(0,255).astype(np.uint8)); cv2.imwrite(R+'relief/side_src.png',src.clip(0,255).astype(np.uint8)); o=b.copy()
    mv=lambda im,n,fl=cv2.INTER_LINEAR:cv2.warpAffine(im,np.float32([[1,0,SHIFT[n][0]],[0,1,SHIFT[n][1]]]),(W_,H),flags=fl,borderMode=cv2.BORDER_CONSTANT)
    for n in('shut','bars','door'):
        a=np.zeros((H,W_),bool)
        for q in SUR[n]: a|=box(q)
        for q in OBJ[n]: a|=MK(q)
        a=np.clip(G(cv2.dilate(u8(a),disc(1)).astype(np.float32),.9),0,1); a=mv(a,n)[...,None]; o=o*(1-a)+mv(src,n)*a
    for n,g_ in(('canopy','door'),('brl','door'),('brr','door'),('plate','door'),('pot','bars'),('plant','bars'),('sill2','bars'),('shl','shut'),('shr','shut'),('sill1','shut')): cv2.imwrite(R+f'relief/masks/sided_{n}.png',mv(u8(MK(n))*255,g_))
    # the creeper: what the corner cut through is made whole by its own other half; every spray hangs on a twig
    v=src.copy(); vm=vine.copy(); L=cells(src,vm,36,41,whole=flw)[0]; edge=set(np.unique(L[:,:3]))-{0}; cut=np.isin(L,list(edge))&(np.mgrid[0:H,0:W_][1]<96); n,l,st,_=cv2.connectedComponentsWithStats(u8(cv2.dilate(u8(vm),disc(1)))); main=np.isin(l,[i for i in range(1,n) if st[i,3]>250 or st[i,0]<4]); ym,xm=np.nonzero(main&vm); rng=np.random.default_rng(3); draw=np.zeros((H,W_),np.uint8)
    for i in range(1,n):
        if st[i,3]>250 or st[i,0]<4: continue
        ys,xs=np.nonzero(l==i); j=np.argmin((xs-0)**2*1.+(ys.max()-ys)**2*.6); x0,y0=xs[j]+3,ys[j]-2; d=(xm-x0)**2+((ym-y0-22)*1.2)**2; e=np.argmin(d); x1,y1=xm[e],ym[e]; t=np.linspace(0,1,14)[:,None]; c=np.array([(x0+x1)/2+rng.uniform(-5,5),max(y0,y1)+6]); P_=((1-t)**2)*np.array([x0,y0])+2*t*(1-t)*c+t*t*np.array([x1,y1]); cv2.polylines(draw,[(P_*8).round().astype(np.int32)],False,255,3,cv2.LINE_AA,3)
    tw=draw.astype(np.float32)[...,None]/255*(~vm)[...,None]; v=v*(1-tw)+np.float32([30,46,66])*tw; vm|=draw>120; full=np.zeros((H,W_,3),np.float32); fm=np.zeros((H,W_),bool); ff=fm.copy(); x=SHIFT['vine'][0]; full[:,x:x+300]=v[:,:300]; fm[:,x:x+300]=vm[:,:300]; ff[:,x:x+300]=flw[:,:300]; full[:,x-96:x]=v[:,:96][:,::-1]; fm[:,x-96:x]=cut[:,:96][:,::-1]; ff[:,x-96:x]=(cut&flw)[:,:96][:,::-1]
    a=np.clip(G(fm.astype(np.float32),.7)*1.1,0,1)[...,None]; full=bleed(full,fm); o=o*(1-a)+full*a; tr=np.zeros((H,W_),bool); tr[:,x:x+300]=trunk[:,:300]; [cv2.imwrite(R+f'relief/masks/sided_{n}.png',u8(q)*255) for n,q in(('vine',fm),('flowers',ff),('trunk',tr))]
    w=f&(np.mgrid[0:H,0:W_][1]>820)&(np.mgrid[0:H,0:W_][0]>1640); a=np.clip(G(w.astype(np.float32),.7)*1.1,0,1)[...,None]; o=o*(1-a)+src*a; cv2.imwrite(R+'relief/masks/sided_weeds.png',u8(w)*255)
    cv2.imwrite(R+'relief/side_img.png',o.clip(0,255).astype(np.uint8)); cv2.imwrite('/tmp/w/side_new.jpg',cv2.resize(np.vstack([np.hstack([top,top]),np.hstack([b,o])]),None,fx=.62,fy=.62,interpolation=cv2.INTER_AREA).clip(0,255).astype(np.uint8),[1,90])
