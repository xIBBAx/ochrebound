# loggia.py : what stands out of, or sits back in, the loggia's own walls: the coats of plaster and the bricks under them, ivy and vines leaf by leaf, moss on the ledge.
#   python tools/relief/loggia.py [part ..] -> out/loggia_model.pkl ; join.py puts it on one sheet with the lane.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/relief')
from flats import *; from flats import _shell; from find import *; from coats import *
import pickle
RIGHT=dict(U=(0,0,1),V=(0,1,0),N=(1,0,0)); LEFT=dict(U=(0,0,-1),V=(0,1,0),N=(-1,0,0)); ROOM=dict(U=(1,0,0),V=(0,1,0),N=(0,0,-1)); STREET=dict(U=(-1,0,0),V=(0,1,0),N=(0,0,1)); TOP=dict(U=(1,0,0),V=(0,0,1),N=(0,1,0))
def kept(name,make):
    f=R+f'relief/clean_{name}.png'
    if not os.path.exists(f): cv2.imwrite(f,make())
    return cv2.imread(f).astype(np.float32)
def trace(img,pts,step=13,rad=None,reach=26,smooth=1.6):
    """a twig: hand-set places, and between them the way of the darkest ink -> places every so many px with the twig's own half width"""
    from skimage.graph import route_through_array
    L=cv2.cvtColor(np.clip(img,0,255).astype(np.uint8),cv2.COLOR_BGR2LAB)[...,0].astype(np.float32); s_=G(L,1.6); c=np.exp((s_-G(L,14.))/9.)+.05; w=np.zeros(L.shape,np.uint8); cv2.polylines(w,[np.array(pts,np.int32)],False,1,reach); c=np.where(w>0,c,1e3); P=[]
    for a,b in zip(pts[:-1],pts[1:]): q,_=route_through_array(c,(int(np.clip(a[1],0,L.shape[0]-1)),int(np.clip(a[0],0,L.shape[1]-1))),(int(np.clip(b[1],0,L.shape[0]-1)),int(np.clip(b[0],0,L.shape[1]-1))),fully_connected=True,geometric=True); P+=q[:-1]
    P=np.array(P,float)[:,::-1]+.5; P=np.stack([nd.gaussian_filter1d(P[:,k_],4.,mode='nearest') for k_ in(0,1)],-1); l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; n=max(3,int(l[-1]/step)+1); t=np.linspace(0,l[-1],n); P=np.stack([np.interp(t,l,P[:,k_]) for k_ in(0,1)],-1); return P,(rad if rad else 3.)
def vine(M,W,pts,off,rad,mask=None,taper=(1.,1.),wave=.4,seed=1,n=7,img=None,ends=(1,1)):
    """a twig as a round stem that runs a little off the wall; returns its strip, so that the wall behind can be painted clean"""
    P,r=trace(W.img if img is None else img,pts,rad=rad); k=len(P); rng=np.random.default_rng(seed); t=np.linspace(0,1,k); rr=r*(taper[0]+(taper[1]-taper[0])*t); o=off*(1+wave*nd.gaussian_filter1d(rng.normal(0,1,k),2.)*1.8); z=np.zeros((W.h,W.w),np.uint8); cv2.polylines(z,[np.round(P*8).astype(np.int32)],False,1,int(np.ceil(r*2+4)),cv2.LINE_8,3); l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; e=np.ones(k)
    if ends[0]: e*=ss(0,min(60.,l[-1]*.3),l)
    if ends[1]: e*=ss(0,min(60.,l[-1]*.3),l[-1]-l)                       # it comes out of the leaves or the wall and ends thin
    rr=rr*(.30+.70*e); o=np.maximum(o,rr/W.d*.8)*(.15+.85*e); return (P,rr,o),z>0
def lay(M,W,v,n=7): P,rr,o=v; limb(M,W,np.c_[P,rr,o],n=n,img=twigpaint(W.img,P,rr))
def shaded(W,m,off,k=.22,grow=9,**q):
    """on a wall away from the light a breath of shade under the leaf; on one the sun lies on (SUNLIT) the painter's own way: the leaf's shape, down and away from the street"""
    cast(W,m,off,cv2.dilate(u8(m),disc(grow))>0,k=k,**q)
SUNLIT=dict(k=.20,dx=-.55,dy=.75,soft=.10,tone=(.42,1.,.92))
def litleaf(img,rg,least=60,hole=60,grow=4,lmax=212):
    """leaves the sun lies on are as light as the plaster behind them, but yellower and less red; and the ink round them"""
    L,a,b=labs(img); m=(b>39)&(a<14)&(b-a>28)&(L<lmax)&rg; m=cv2.morphologyEx(u8(m),cv2.MORPH_OPEN,np.ones((2,2),np.uint8))>0; m=sift(m,least//2)
    for _ in range(grow): m|=(cv2.dilate(u8(m),disc(1))>0)&(L<150)&(a<18)&rg
    return sift(cv2.morphologyEx(u8(m),cv2.MORPH_CLOSE,disc(2))>0,least,hole)&rg
def pier2(M):
    """the pier between the second and the third arch: three coats of plaster, bricks where they are gone; ivy from the ledge has begun to climb it"""
    d=800.; A=flat('p2r',[666,667,668],d,(6.07,0,0),x0=-8.35,x1=-7.85,y0=2.70,y1=4.37,**RIGHT); B=flat('p2f',[669,670,671,672],d,(0,0,-8.35),x0=5.62,x1=6.07,y0=2.15,y1=4.37,**ROOM)
    ya,xa=np.mgrid[0:A.h,0:A.w]; yb,xb=np.mgrid[0:B.h,0:B.w]; foot=1055; D=(.007,.014,.030)
    la=levels(A.img,{0:[(150,90),(120,350),(60,395),(250,150),(200,60),(30,60),(330,60)],1:[(60,230),(55,180),(250,420),[(60,600),(150,700)],(300,560),(380,600),(380,300),(30,520)],2:[(100,900),(60,850),(150,960),(330,780),(380,830),(385,1000),(240,850),(150,1030)],3:[(260,900),(230,960),(320,960),(250,1025),(300,1020),(25,360)]},zone=ya<foot)
    lb=levels(B.img,{0:[(60,250),(100,330),(30,60),(120,40),(300,30)],1:[(280,300),(100,600),(250,550),(330,400),(60,700),(250,200)],2:[(200,900),(330,700),(250,800),(150,990),(300,1000)],3:[[(200,112),(355,118)],[(230,90),(232,132)],(330,140),(300,90),[(44,884),(50,930),(40,992)]]},zone=yb<1050)
    # the bricks go round the corner: the painter's own, turned over once more
    q=P_((0,66),(13,63),(25,70),(30,84),(44,92),(40,104),(48,118),(36,128),(33,146),(20,152),(14,164),(0,162)); m=inside(q,A.h,A.w); w_=60; br=B.img[56:172,B.w-w_:][:,::-1]; A.img[56:172,:w_]=np.where(m[56:172,:w_,None],br*np.float32([1.10,1.14,1.12]),A.img[56:172,:w_]); la[m]=3; e=(cv2.dilate(u8(m),disc(2))>0)&~(cv2.erode(u8(m),disc(1))>0); A.img=np.where(e[...,None],A.img*.52,A.img)
    mo=foliage(A.img,(ya>970)&(ya<foot)&(xa<190),amax=10,hole=60,least=60); A.clean=kept('p2r',lambda:plain(A.img,mo,la==3,seed=31)[0]); A.clean=np.where((la==3)[...,None]|e[...,None],A.img,A.clean); corner(M,B,A,lb,la,D,isle=3000); panel(M,A,A.outer); panel(M,B,B.outer)
def mauve(img,leaf,rg,reach=34):
    """the painter's own leaf shades on a sunlit wall: where the leaves are taken off, half of such a shade would stay behind as a smear, so they go too and are laid anew with the leaves"""
    L,a,b=labs(img); w=rg&~(cv2.dilate(u8(leaf),disc(4))>0); q=w&(L>205)&(b>24)
    if q.sum()<200: return np.zeros(leaf.shape,bool)
    B=local(b,q); K=local(L,q); m=(b<B-4.5)&(L<K-5)&(L>120)&rg&(cv2.dilate(u8(leaf),disc(reach))>0); return sift(cv2.morphologyEx(u8(m),cv2.MORPH_CLOSE,disc(3))>0,60,200)
def thick(m,r=2,grow=4):
    """without the painter's bare lines: only what is somewhere as broad as a leaf"""
    c=cv2.morphologyEx(u8(m),cv2.MORPH_OPEN,disc(r))>0; return (cv2.dilate(u8(c),disc(grow))>0)&m
def core(m,r): return cv2.erode(u8(m),disc(r))>0
def those(L,n,hit,ids,share=.15,least=20):
    """of the leaves of a mass those that hang on these pieces, at least in part"""
    ok=np.isin(hit,ids); a=np.bincount(L.ravel(),minlength=n+1); b=np.bincount(L[ok],minlength=n+1); k=(b>share*np.maximum(a,1))&(a>=least); k[0]=False; lut=np.zeros(n+1,np.int32); lut[k]=np.arange(1,k.sum()+1); return lut[L],int(k.sum())
SLABEDGE=[(2.6,3.06,-8.66),(3.7,3.06,-8.66),(3.7,2.1,-8.66),(2.6,2.1,-8.66)]; OVERCAP=[(3.02,4.62,-8.5),(3.02,4.62,-7.8),(2.96,3.6,-7.8),(2.96,3.6,-8.5)]; BYPIER0=[(-.21,4.1,-7.86),(-.21,4.1,-7.2),(-.21,2.96,-7.2),(-.21,2.96,-7.86)]
def pier0(M):
    """the pier in the far corner: a bush on the ledge beside it, a sprig that comes down over its head, bricks to the room"""
    E=Shown('p0leaves','films',(3250,440,3600,1480),291.,curtains=[BYPIER0],far=7.85); E0=Shown('x','films',(3250,440,3600,1480),291.); yy,xx=np.mgrid[0:E.h,0:E.w]; f=thick(sift((foliage(E.img,None,amax=8,lmax=205,bmin=24,hole=40,least=60)|litleaf(E.img,xx>=0))&~(((xx>226)&(yy>350)&(yy<690))|((xx>240)&(yy>690)&(yy<850))|((xx>244)&(yy<102))),60,60)); L,n=those(*cells(E.img,f,34,71),E0.hit,[57,60,63,66,69,72,75,648,651,652,653,52,53]); L2,n2=cells(E.img,f&(xx>205)&(yy>845),30,72); o=(L2>0)&(L==0); L[o]=L2[o]+n; n+=n2; f=L>0
    st=[vine(M,E,p,o,r,seed=70+i) for i,(p,o,r) in enumerate((([(80,92),(130,122),(160,180),(178,205)],.05,2.2),([(88,440),(118,478),(122,540),(130,575),(120,600)],.05,1.8),([(180,652),(190,700),(216,735),(212,775),(182,812),(160,870),(170,930)],.07,2.6),([(68,765),(90,805),(130,845),(160,880)],.07,2.4)))]
    for v,_ in st: lay(M,E,v,6)
    cut=yy<3; leaves(M,E,f,.03,.20,size=34,seed=73,under=.62,stir=.006,tilt=.26,label=(L,n),drop=cut,umask=core(f,5)&np.isin(E0.hit,[57,60,63,66,69,648,651]))
    W=flat('p0r',[648],500.,(-.23,0,0),x0=-8.35,x1=-7.85,y0=2.95,y1=4.37,**RIGHT); a=seen_by(W,'films'); y,x=np.mgrid[0:W.h,0:W.w]; W.img=np.where((x<229)[...,None],a,0).astype(np.float32); g=foliage(W.img,(x<229)&(y<664),amax=9,lmax=212,bmin=22,hole=40,least=30)|litleaf(W.img,(x<229)&(y<664),30); W.clean=kept('p0r',lambda:plain(W.img,cv2.dilate(u8(g|mauve(W.img,g,(x<229)&(y<655)&(x>8))),disc(3))|u8(x>=226),(y>655)|(x<8),block=70,lap=22,seed=74)[0]); shaded(W,g,.05,grow=34,**SUNLIT); panel(M,W)
    F=flat('p0f',[649],500.,(0,0,-8.35),x0=-.68,x1=-.23,y0=2.15,y1=4.37,**ROOM); y,x=np.mgrid[0:F.h,0:F.w]; lv=levels(F.img,{0:[(100,100),(150,600),(60,800),(20,150),(200,420)],1:[[(140,240),(60,290),(40,350),(25,420)],[(170,265),(130,300),(100,350)],[(100,240),(180,260)],[(10,320),(90,320)]]},zone=(y<480)&(y>190)); g=foliage(F.img,(x>150)&(y<240),amax=8,lmax=190,bmin=20,least=40); F.clean=kept('p0f',lambda:plain(F.img,cv2.dilate(u8(g),disc(3))|u8((x>108)&(y>640)&(y<800)),(lv>0)|(y>930),block=70,lap=22,seed=75)[0]); build(M,F,nest(lv),(.020,),skip=lambda px,py:(px<.6)|(px>F.w-.6)); panel(M,F); leaves(M,F,g,.02,.05,size=40,seed=76,under=0,stir=.003)
    C=flat('cap0',[651],500.,(-.17,0,0),x0=-8.41,x1=-7.79,y0=4.37,y1=4.55,**RIGHT); a=seen_by(C,'films'); y,x=np.mgrid[0:C.h,0:C.w]; C.img=np.where((x<255)[...,None],a,C.img); g=thick(foliage(C.img,(x<255)&(y<C.h-5)&(x>4),amax=9,lmax=212,bmin=22,least=30)|litleaf(C.img,(x<255)&(y<C.h-5)&(x>4),30)); C.clean=kept('cap0',lambda:plain(C.img,cv2.dilate(u8(g),disc(3))|u8(x>=250),y<0,block=40,lap=14,seed=77)[0]); panel(M,C)
def pier1(M):
    """the pier between the first and the second arch: a vine on its face, a bush on the ledge, a sprig over its head and one that hangs from the ledge"""
    E=Shown('p1leaves','films',(3560,300,3840,2080),515.,curtains=[SLABEDGE,OVERCAP],far=4.80); E0=Shown('x','films',(3560,300,3840,2080),515.); yy_=np.mgrid[0:E.h,0:E.w][0]; xx_=np.mgrid[0:E.h,0:E.w][1]; f=thick(foliage(E.img,None,amax=8,lmax=205,bmin=24,hole=40,least=60))&~((xx_<34)&(yy_>380)&(yy_<1192)); cut=np.zeros(f.shape,bool); cut[:,-3:]=True; L,n=those(*cells(E.img,f,58,81),E0.hit,[118,121,124,127,657,658,660,661,662,663,109,110,111,112,103]); f=L>0
    st=[vine(M,E,p,o,r,seed=80+i) for i,(p,o,r) in enumerate((([(104,140),(150,185),(178,250),(200,330),(210,400),(222,460),(222,500),(205,560),(188,610),(150,655),(108,692),(92,725),(75,770)],.05,4.),([(188,610),(196,650),(184,690),(180,715)],.05,3.),([(280,1372),(235,1378),(160,1392),(75,1420),(42,1460),(30,1530),(30,1590),(20,1640),(12,1690)],.05,5.),([(160,895),(185,985),(205,1055),(222,1120)],.10,3.5),([(118,1005),(180,1040),(222,1110)],.10,3.),([(5,1215),(60,1235),(110,1262)],.10,3.)))]
    for v,_ in st: lay(M,E,v,7)
    leaves(M,E,f,.03,.24,size=58,seed=82,under=.62,stir=.007,tilt=.26,label=(L,n),drop=cut,umask=core(f,9)&(yy_>900))
    d=700.; S=flat('p1r',[657],d,(2.92,0,0),x0=-8.35,x1=-7.85,y0=2.95,y1=4.37,**RIGHT); y,x=np.mgrid[0:S.h,0:S.w]; g=thick(foliage(S.img,(y<930),amax=8,lmax=205,bmin=24,hole=60,least=80)); S.clean=kept('p1r',lambda:plain(S.img,((cv2.dilate(u8(g),disc(4))>0)&(y>44))|((x<156)&(y>44)),(y<44)|(y>920)|((x>300)&(y>640)),block=90,lap=28,seed=83)[0]); q_=cv2.cvtColor(np.clip(S.img,0,255).astype(np.uint8),cv2.COLOR_BGR2LAB)[...,0]; lit=(x<98)&(y>60)&(y<420)&~(cv2.dilate(u8(g),disc(5))>0); lit&=q_>np.percentile(q_[lit],45); k_=np.median(S.img[lit],0)/np.median(S.clean[(y>60)&(y<420)],0); S.clean[:46]=alongrows(S.clean[:46],np.broadcast_to((x[:46]>165)&(x[:46]<338),(46,S.w))); W_=ss(44,110,y+0.)[...,None]; S.clean=np.clip(S.clean*(1+(k_-1)*.85*W_),0,255); shaded(S,g,.07,**SUNLIT); panel(M,S)
    big=[i for i,o in enumerate(nd.find_objects(L,n),1) if o is not None and o[0].start>960 and o[0].stop<1345 and o[1].stop<276 and 700<(L[o]==i).sum()<6000]; rng=np.random.default_rng(86); room=g&(x>118)&(y<925)&(y>430); dt=nd.distance_transform_edt(room); q=np.argwhere(room); q=q[rng.permutation(len(q))]; pl=[]
    for v,u in q:                                                           # the rest of the bush, which his picture no longer shows: whole leaves of the same bush where the page has some, the thick of it nearer
        if all((v-b_)**2+(u-a_)**2>27**2 for a_,b_,*_ in pl): t=min(dt[v,u]/60.,1.); pl.append((float(u),float(v),.03+.20*np.sqrt(t)*rng.uniform(.55,1.)))
    pl=sorted(pl,key=lambda k:k[2]); strew(M,S,L,big,[(u,v,o*.45) for u,v,o in pl if o>.07],seed=88,stir=.004,img=E.img,d=515.,tone=.62); strew(M,S,L,big,pl,seed=87,stir=.007,img=E.img,d=515.)
    F=flat('p1f',[658],d,(0,0,-8.35),x0=2.47,x1=2.92,y0=2.15,y1=4.37,**ROOM); y,x=np.mgrid[0:F.h,0:F.w]; g=sprigs(F.img,(x>22)&(x<300)&(y>60)&(y<1040))[0]
    st=[vine(M,F,p,o,r,seed=60+i) for i,(p,o,r) in enumerate((([(265,10),(250,60),(240,100),(225,150),(205,200),(180,250),(178,300),(185,340),(205,390),(225,440),(232,480),(225,540),(200,580),(185,620),(170,680),(165,740),(170,800),(165,850),(150,900),(129,931),(95,962),(76,990),(50,1034),(22,1079),(6,1107)],.014,5.),([(168,835),(195,860),(235,855)],.02,3.)))]; tw=np.any([z for _,z in st],0); t2=sprigs(F.img,(x>2)&(x<312)&(y>4)&(y<1140),near=tw)[1]; F.clean=kept('p1f',lambda:plain(F.img,(cv2.dilate(u8(g|tw|t2),disc(3))>0)|((x<22)&(y>850)&(y<1075))|((x>50)&(x<95)&(y>890)&(y<960)),(x<4),block=90,lap=28,seed=61)[0]); shaded(F,g|tw,.03,k=.24); panel(M,F,res=.7)
    for v,_ in st: lay(M,F,v)
    leaves(M,F,g,.02,.055,size=52,seed=62,under=0,stir=.004,tilt=.28)
    C=flat('cap1',[660],600.,(2.98,0,0),x0=-8.41,x1=-7.79,y0=4.37,y1=4.55,**RIGHT); y,x=np.mgrid[0:C.h,0:C.w]; g=thick(foliage(C.img,(y<C.h-7)&(x>4),amax=9,lmax=212,bmin=22,least=40),3); C.clean=kept('cap1',lambda:plain(C.img,cv2.dilate(u8(g),disc(4)),y<0,block=44,lap=14,seed=63)[0]); panel(M,C)
def pieced(im,ok,h,w,seed,b,lap,sig,calm=1.):
    """the finer half of a wall's paint (all that is smaller than sig), taken from where ok says and laid together from blocks with soft edges, turned over at will. calm: so many of the blocks, those with the least in them"""
    im=im.astype(np.float32); g=ok.astype(np.float32); res=im-G(im*g[...,None],sig)/np.maximum(G(g,sig),.02)[...,None]; e=cv2.erode(u8(ok),np.ones((b,b),np.uint8),anchor=(0,0),borderType=cv2.BORDER_CONSTANT,borderValue=0)>0; e[im.shape[0]-b+1:]=False; e[:,im.shape[1]-b+1:]=False; src=np.argwhere(e)[::7]
    if len(src)<1: raise SystemExit('pieced: nowhere bare')
    if calm<1: a=np.array([np.quantile(np.abs(res[j:j+b,i:i+b]).max(-1),.995) for j,i in src]); src=src[a<=np.quantile(a,calm)]
    rng=np.random.default_rng(seed); r=np.clip(np.minimum(np.arange(b)+.5,b-np.arange(b)-.5)/lap,0,1); r=r*r*(3-2*r); win=np.outer(r,r).astype(np.float32); H,W_=h+2*b,w+2*b; acc=np.zeros((H,W_,3),np.float32); ws=np.zeros((H,W_),np.float32)
    for y in range(0,H-b+1,b-lap):
        for x in range(0,W_-b+1,b-lap):
            j,i=src[rng.integers(len(src))]; t=res[j:j+b,i:i+b]; t=t[::-1] if rng.random()<.5 else t; t=t[:,::-1] if rng.random()<.5 else t; acc[y:y+b,x:x+b]+=t*win[...,None]; ws[y:y+b,x:x+b]+=win
    return (acc/np.maximum(ws,1e-3)[...,None])[b:b+h,b:b+w]
def sunline(h,w,pts,seed,rough=2.5):
    """the curve where the sun ends on an underside (x, y px): how far each place lies inside it"""
    P=np.array(pts,float); x=np.arange(w)+.5; y=nd.gaussian_filter1d(np.interp(x,P[:,0],P[:,1]),7.); n=nd.gaussian_filter1d(np.random.default_rng(seed).normal(0,1,w+80),5.)[40:40+w]; y+=n/np.abs(n).max()*rough; g=np.gradient(y,x); return ((np.arange(h)[:,None]+.5-y[None])/np.sqrt(1+g[None]**2)).astype(np.float32)
LINE1=[(0,1850),(14,1828),(76,1704),(124,1635),(172,1566),(231,1490),(250,1466)]; LINE2=[(0,1875),(17,1852),(103,1763),(186,1647),(247,1545),(250,1541)]
def grains():
    a3=cv2.resize(cv2.imread(R+'relief/clean_arch3.png'),None,fx=5/6,fy=5/6,interpolation=cv2.INTER_AREA); m=np.zeros(a3.shape[:2],bool)
    for x0,y0,x1,y1 in((8,1884,206,2086),(16,1284,148,1660),(150,760,238,1190)): m[int(y0*5/6):int(y1*5/6),int(x0*5/6):int(x1*5/6)]=True
    return a3,m
def spread(c,m,s):
    """the broad colour of the places m says, carried on over all the rest, however far it is"""
    m=m.astype(np.float32); h,w=m.shape; q=cv2.resize(m,(w//8,h//8),interpolation=cv2.INTER_AREA); cq=cv2.resize(c*m[...,None],(w//8,h//8),interpolation=cv2.INTER_AREA); a,b=G(c*m[...,None],s),G(m,s)
    for k,t in((3,1e-3),(10,1e-6)): a=a+t*cv2.resize(cv2.GaussianBlur(cq,(0,0),s*k/8,borderType=cv2.BORDER_REPLICATE),(w,h)); b=b+t*cv2.resize(cv2.GaussianBlur(q,(0,0),s*k/8,borderType=cv2.BORDER_REPLICATE),(w,h))
    return a/np.maximum(b,1e-12)[...,None]
def lit(c,d,sun_m,sh_m,rim_=(70,152,240),wide=8.,s_=60.):
    """an underside's broad light: his sun and his shade on it, each carried on over its own part, and the orange edge he draws between them"""
    f=lambda m,s:spread(c,m,s); s=ss(-1.8,1.8,d)[...,None]; x=np.arange(c.shape[1])[None]; r=np.exp(-np.maximum(-d-2,0)/wide)*np.clip(.70+.30*np.sin(x/19.+1.),0,1)*.75; b=f(sh_m,s_*1.2); return f(sun_m,s_)*s+(b*(1-r[...,None])+np.float32(rim_)*r[...,None])*(1-s),s
def second(raw):
    """the second arch's: over the crown his picture ran soft, and each facet had a tone of its own"""
    im=raw.astype(np.float32); h,w=im.shape[:2]; yy,xx=np.mgrid[0:h,0:w]; d=sunline(h,w,LINE2,6,1.); a3,m=grains()
    chip=np.zeros((h,w),bool); chip[1165:1325,15:140]=True; sh=((yy>1662)&(yy<1762)&(d<-14)&(d>-90)&(xx>20))|((yy>1075)&(yy<1520)&~chip&(xx>10)&(xx<240)); L,s=lit(im,d,(yy>1662)&(yy<1790)&(d>12),sh,s_=45.); low=lambda q:G(q,30.)
    soft=im-low(im)+L if 0 else L; k=(ss(1300,1420,yy)*(1-ss(1652,1712,yy)))[...,None]; seam=im.copy()
    for y in(1294,):                                              # his own facets further up: only their steps
        a,b=[cv2.GaussianBlur(im[p:q].mean(0)[None],(0,0),25.)[0] for p,q in((y+3,y+25),(y-25,y-3))]; seam[:y]=im[:y]*(1+(np.clip(a/np.maximum(b,1),.6,1.6)-1)[None]*np.exp(-(y-np.arange(y))/150.)[:,None,None])
    own=pieced(im,(yy>1300)&(yy<1520)&(xx>8)&(xx<242),h,w,212,100,36,30.); out=seam*(1-k)+(L+own)*k; g=pieced(a3,m,h,w,211,60,20,7.,.5); g_=((1-ss(1652,1712,yy))*ss(1059,1062,yy))[...,None]; out=out+g*.7*g_*(out.mean(-1)/150.)[...,None]
    e=42; n=((1-ss(e-12,e,xx))*ss(1880,1900,yy))[...,None]; t=out.copy(); t[:,:e]=out[:,2*e-1:e-1:-1]; return out*(1-n)+t*n      # scraps of leaves on the very edge
def first(raw,two):
    """the first arch's: his light on it, and the second's plaster"""
    h,w=raw.shape[:2]; yy,xx=np.mgrid[0:h,0:w]; c=raw.astype(np.float32); d=sunline(h,w,LINE1,5); d2=sunline(h,w,LINE2,6); L,s=lit(c,d,(d>14)&(yy<2100)&(yy>1500)&(xx>8),((yy>1085)&(yy<1420)&(d<-20))|((xx>14)&(xx<62)&(yy<1775)&(yy>1690)&(d<-10)&(d>-70)))
    dim=(d2<-20)&(yy>1062)&(yy<1640)&(xx>6); dim[1165:1325,10:145]=False; a3,m=grains()
    big=pieced(two,(d2>12)&(yy>1660)&(yy<2095)&(xx>12),h,w,301,84,30,30.)*s+pieced(two,dim,h,w,302,92,34,34.)*1.5*(1-s); return L+big+pieced(a3,m,h,w,303,60,20,7.,.5)*(.55*s+.8*(1-s))
def soffits(M):
    """the undersides of the first two arches: the leaves painted on them hang from the piers now; the first one gets the part beyond its crown it never had"""
    A=Curve('arch1',1.12,[57,60,63,66,69,72,75,78,81,84,87]+[None]*7,500.); a=seen_by(A,'films'); y,x=np.mgrid[0:A.h,0:A.w]; k=((A.y1-(y+.5)/A.d)/A.lk).astype(int); A.img=np.where(((k<8)&(x<229))[...,None],a,A.img); far=k>10; tw=A.img[::-1].copy(); A.img=np.where(far[...,None],tw,A.img); g=foliage(A.img,None,amax=9,lmax=212,bmin=20,hole=40,least=40)|litleaf(A.img,x>=0,40); fg=((k>=6)&(k<11)&(x>95+(8-k)*10))|((k<8)&(x>=226))|(k>=8)&(k<11); fg|=fg[::-1]; mv=mauve(A.img,g,(k<4)&(x<229)); mv|=mv[::-1]; raw=kept('arch1',lambda:plain(A.img,(cv2.dilate(u8(g|mv),disc(4))>0)|fg,x<6,block=80,lap=26,seed=91,calm=.25)[0])
    B=Curve('arch2',4.27,[118,121,124,127,130,133,136,139,142]+[None]*9,500.); y,x=np.mgrid[0:B.h,0:B.w]; k=((B.y1-(y+.5)/B.d)/B.lk).astype(int); on=k<9; g=foliage(B.img,on&(x<190)&(k<3),amax=9,lmax=212,bmin=20,hole=40,least=40); y0=int(B.h-9*B.lk*B.d); lv=levels(B.img,{0:[(200,y0+40),(60,y0+30),(200,y0+300),(20,y0+200),(120,y0+290),(30,y0+90),(150,y0+110),(150,y0+240)],1:[[(55,y0+150),(95,y0+175),(80,y0+215)]]},zone=on&(y<y0+260)&(y>y0+100)); two=second(kept('arch2',lambda:plain(B.img,cv2.dilate(u8(g),disc(4))>0,(lv>0)|~on|(x<5),block=80,lap=26,seed=92)[0]))
    A.clean=first(raw,two)
    for n_,l in enumerate(([(250,1392),(214,1404),(186,1378),(148,1390),(128,1374)],[(0,1286),(38,1304),(66,1288),(92,1297)],[(186,1378),(172,1336),(178,1302)])): A.clean,_=crack(A.clean,l,seed=95+n_,deep=.5)
    panel(M,A,res=.8); B.img=two.copy(); B.clean=two; build(M,B,nest(lv),(.012,)); y_=B.h-9*B.lk*B.d; panel(M,B,Box(0,y_,B.w,B.h),res=.8)
    # the old half of it goes on from the crown: two millimetres of the new one run on behind it, so that no light stands in the seam
    c=np.repeat(B.clean[int(np.ceil(y_))+1:int(np.ceil(y_))+2],8,0); it=M.item(c); V=np.array([(0,y_+1),(B.w,y_+1),(B.w,y_-2),(0,y_-2)],float); M.add(B,0,B.world(V,-.0006),it,V*[1,0]+[0,4],np.array([(0,1,2),(0,2,3)]),flat=True)
def crack(img,pts,wide=1.1,deep=.66,seed=1,ends=(0,1)):
    """one more of the painter's broken lines, where his picture stopped short: brown ink, now thin, now broad, and thin where it ends"""
    P=np.array(pts,float); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; t=np.arange(0,L[-1]+.5,1.); rng=np.random.default_rng(seed); nz=lambda s_:(lambda q:q/max(np.abs(q).max(),1e-6))(nd.gaussian_filter1d(rng.normal(0,1,len(t)),s_,mode='nearest')); f=np.clip(np.minimum(t,L[-1]-t)/6.,0,1); Q=np.stack([np.interp(t,L,P[:,k])+nz(4.)*2.4*f for k in(0,1)],-1); r=wide*(.95+.55*nz(5.)); r*=np.where(t<14,ss(0,14,t) if ends[0] else 1.,1.)*np.where(L[-1]-t<18,ss(0,18,L[-1]-t) if ends[1] else 1.,1.)*.9+.1
    h,w=img.shape[:2]; k=np.zeros((h,w),np.float32)
    for (x,y),q in zip(Q,r):
        x0,x1,y0,y1=max(int(x)-5,0),min(int(x)+6,w),max(int(y)-5,0),min(int(y)+6,h)
        if x0<x1 and y0<y1: yy,xx=np.mgrid[y0:y1,x0:x1]; k[y0:y1,x0:x1]=np.maximum(k[y0:y1,x0:x1],np.clip(q+.6-np.hypot(xx+.5-x,yy+.5-y),0,1))
    return img*(1-deep*k[...,None]*np.float32([1.,.88,.70])),Q[::4]
def arch3(M):
    """the underside of the third arch, right over the head: its coats of plaster and the bricks at its two feet"""
    ids=[231,238,244,249,254,258,262,266,270,274,278,282,286,291,296,303,310,317]; W=Curve('arch3',7.42,ids,600.); y,x=np.mgrid[0:W.h,0:W.w]; bare=(x>=246)|((y>=139)&(y<284))|((y>=704)&(y<849))|(y>2456); im=W.img.copy()
    im=kept('arch3',lambda:plain(im,bare,(y<26)|((x<100)&(y>26)&(y<118))|((x>176)&(y>584)&(y<704))|((x<104)&(y>2085)&(y<2210))|((x<52)&(y>2085)&(y<2440)),grow=3,block=96,lap=30,seed=131)[0]).astype(np.float32)
    # where his picture stops in the middle of a hole the bricks go on as far as the hole does
    hole=[(246,578),(251,600),(245,622),(252,650),(246,676),(250,700),(236,713),(224,706),(208,723),(192,713),(182,698)]; tail=[(24,2438),(20,2456),(13,2472),(9,2480),(0,2489)]; mk=np.zeros((W.h,W.w),np.uint8); cv2.fillPoly(mk,[np.array(hole+[(200,600)],np.int32),np.array(tail+[(0,2438)],np.int32)],1); mk=mk>0; yy,xx=np.nonzero(mk&bare); ys=np.where(yy>2400,2*2456-yy-1,np.where(yy>=704,2*704-yy-1,yy)); xs=np.where((xx>=246)&(yy<760),2*246-xx-1,xx); im[yy,xx]=im[ys,xs]
    walls=[]
    for i,l in enumerate(([(249,1878),(275,1900),(300,1903)],[(246,2128),(272,2120),(300,2126)],[(246,452),(270,436),(290,442)],hole,tail,[(240,395),(262,404),(300,392)],[(238,2190),(262,2177),(300,2171)],[(80,2495),(54,2511),(24,2506),(0,2514)])): im,q=crack(im,l,seed=132+i,ends=(0,1 if i==2 else 0)); walls.append(q)
    walls.pop(2)
    lv=levels(im,{0:[(30,2030),(55,2060),(150,2200),(200,2160),(270,2150),(120,2120)],
        1:[(60,1100),(60,1200),(80,1400),(80,1600),(80,1800),(150,1950),(200,2040),(280,2000),(40,1040),(100,1240),(180,2400),(200,2480),(150,2525),(40,2530),(220,2290),(280,2300),(280,2215),(180,2330),(150,90),(200,60),(230,25),(280,60),(60,160),(120,160),(30,140),(120,100),(200,200),(270,200),(60,240),(150,260),(230,270),(40,300),(100,320),(200,340),(280,330),(40,370),(100,390),(200,395),(20,350),(15,385)],
        2:[(20,450),(100,440),(160,430),(200,440),(280,520),(280,416),(100,650),(60,560),(20,900),(100,770),(150,900),(180,1000),(180,1150),(220,1250),(280,1100),(280,860),(210,1350),(215,1450),(280,1500),(225,1760),(225,1820),(280,1800),(20,700),(285,640),(80,2380),(70,2430),(50,2470)],
        3:[(40,20),(100,20),(150,22),(40,50),(60,65),(20,85),(90,55),[(205,610),(232,690)],(215,660),(20,2140),(60,2130),(85,2110),(20,2250),(12,2400),(6,2462)]},walls=walls,med=9)
    W.img=im; W.clean=im; build(M,W,nest(lv,least=260),(.007,.014,.030),skip=lambda px,py:(px<.6)|(px>W.w-.6)|(py<.6)|(py>W.h-.6)); panel(M,W)
def ledge(M):
    """the ledge and the low wall under it: no printed leaves; bricks under the plaster, the vines of the wall"""
    d=300.
    for nm,ids,x0,x1 in(('slab0',[52],-.23,2.47),('slab1',[108,109,110],2.92,5.62)):
        W=flat(nm,ids,d,(0,3.05,0),x0=x0,x1=x1,y0=-8.62,y1=-7.79,**TOP); g=foliage(W.img,None,amax=6,lmax=215,bmin=22,hole=40,least=60); W.clean=kept(nm,lambda:plain(W.img,cv2.dilate(u8(g),disc(6)),W.img[...,0]<-1,block=90,lap=28,seed=101)[0]); panel(M,W)
    for nm,ids,x0,x1 in(('edge0',[53],-.23,2.47),('edge1',[111,112],2.92,5.62)):
        W=flat(nm,ids,d,(0,0,-8.62),x0=x0,x1=x1,y0=2.95,y1=3.05,**ROOM); y,x=np.mgrid[0:W.h,0:W.w]; g=foliage(W.img,None,amax=6,lmax=200,bmin=20,hole=40,least=20)|((x<420)&(nm=='edge1')); W.clean=kept(nm,lambda:plain(W.img,cv2.dilate(u8(g),disc(3)),y<0,block=26,lap=9,seed=102)[0]); panel(M,W)
    A=flat('low0',[49],d,(0,0,-8.35),x0=-.23,x1=2.47,y0=2.15,y1=2.95,**ROOM); y,x=np.mgrid[0:A.h,0:A.w]; g=sprigs(A.img,(x>660)&(y>14),least=30)[0]; mo=foliage(A.img,(x<330)&(y>150),amax=8,lmax=190,bmin=22,least=120); st=[vine(M,A,p,o,r,seed=104+i) for i,(p,o,r) in enumerate((([(808,52),(780,85),(760,120),(735,165),(708,205),(700,238)],.02,2.6),([(765,100),(735,98)],.02,2.)))]; tw=np.any([z for _,z in st],0); t2=sprigs(A.img,(x>660)&(y>6),least=30,near=tw,reach=5)[1]; A.clean=kept('low0',lambda:plain(A.img,cv2.dilate(u8(g|tw|t2|mo),disc(3)),(y<40),block=60,lap=20,seed=103)[0]); shaded(A,g|tw,.03,k=.24); panel(M,A)
    for v,_ in st: lay(M,A,v,6)
    leaves(M,A,g,.02,.055,size=30,seed=105,under=0,stir=.003,tilt=.28); leaves(M,A,mo,.004,.05,size=16,seed=106,under=.5,stir=.0,tilt=.3)
    B=flat('low1',[102,103],d,(0,0,-8.35),x0=2.92,x1=5.62,y0=2.15,y1=2.95,**ROOM); y,x=np.mgrid[0:B.h,0:B.w]; g=sprigs(B.img,(x>540)&(y>90),least=40)[0]; st=[vine(M,B,[(675,125),(655,165),(632,195),(620,238)],.02,2.4,seed=108)]; lv=levels(B.img,{0:[(100,100),(300,60),(400,150),(560,100),(700,60),(110,200),(330,232),(480,230)],1:[[(215,165),(268,170)],[(175,200),(230,205),(290,205)],(320,205)]},zone=(y>140)&(x>130)&(x<345)); B.clean=kept('low1',lambda:plain(B.img,(cv2.dilate(u8(g|st[0][1]),disc(3))>0)|((x<135)&(y<42)),(lv>0)|((y<30)&(x>=135)),block=70,lap=22,seed=107)[0]); shaded(B,g|st[0][1],.03,k=.24); build(M,B,nest(lv),(.020,),skip=lambda px,py:py>B.h-.6); panel(M,B); lay(M,B,st[0][0],6); leaves(M,B,g,.02,.05,size=30,seed=109,under=0,stir=.003,tilt=.28)
    C=flat('low2',list(range(178,188)),d,(0,0,-8.35),x0=6.07,x1=8.77,y0=2.15,y1=2.95,**ROOM); y,x=np.mgrid[0:C.h,0:C.w]; lv=levels(C.img,{0:[(60,120),(300,60),(400,200),(600,120),(690,60),(560,230),(60,215)],1:[[(185,155),(230,160)],[(130,205),(180,205),(240,205)],[(755,155),(790,160)],[(720,205),(790,205)],[(120,235),(230,235)]]},zone=(y>130)&((x<290)|(x>690))); build(M,C,nest(lv),(.020,),skip=lambda px,py:(py>C.h-.6)|(px>C.w-.6)); panel(M,C)
def pier3(M):
    """the pier to the right of the third arch: bricks where its plaster has gone, on the side to the arch and, round the corner, on the side to the room"""
    d=700.; A=flat('p3l',[687,688,689],d,(8.77,0,0),x0=7.85,x1=8.35,y0=2.70,y1=4.37,**LEFT); B=flat('p3f',[690,691,692,693],d,(0,0,-8.35),x0=8.77,x1=9.22,y0=2.15,y1=4.37,**ROOM); ya,xa=np.mgrid[0:A.h,0:A.w]; yb,xb=np.mgrid[0:B.h,0:B.w]; D=(.007,.030)
    la=levels(A.img,{0:[(60,100),(40,250),(120,60),(100,450),(60,600),(200,780),(40,800),(60,700),(300,700)],1:[(250,200),(200,330),(280,120),(300,400)],2:[(250,570),(150,610),(170,660),(300,500),(330,575),(230,600),[(110,660),(240,660)],[(170,605),(300,605)],[(200,560),(250,560)],[(290,490),(340,560)],[(200,640),(200,610)],[(165,860),(190,900)],[(4,115),(14,140)]]},zone=ya<922)
    g=sprigs(A.img,(ya>725)&(ya<922)&(xa>180),yel=9)[0]; line=(np.abs(ya-387)<4)|(np.abs(ya-773)<3); A.clean=kept('p3l',lambda:plain(A.img,(cv2.dilate(u8(g),disc(3))>0)|(line&(la<2))|((xa>252)&(ya>735)&(ya<908)),(la>1)|(ya>918),grow=3,block=80,lap=26,seed=111)[0])
    lb=levels(B.img,{0:[(30,900),(300,880),(160,1100),(60,1200),(250,1300),(20,830),(200,1500)],1:[(1,1)],2:[[(140,850),(230,860)],[(90,900),(180,905),(230,900)],(190,810),[(70,935),(140,940)],[(180,945),(300,945)],[(30,1450),(110,1445)]]},zone=((yb>790)&(yb<958))|((yb>1405)&(xb<140)&(yb<1515))); lb[lb==1]=0
    gb=sprigs(B.img,(yb>778)&(yb<860)&(xb<110),yel=9)[0]; B.clean=kept('p3f',lambda:plain(B.img,(yb<784)|(cv2.dilate(u8(gb),disc(3))>0),(lb>0),block=90,lap=28,seed=112)[0]); corner2(M,A,B,la,lb,D); panel(M,A,A.outer); panel(M,B,B.outer,res=.8); L,n=cells(A.img,g,60,113); leaves(M,A,g,.02,.06,size=60,seed=113,under=0,stir=.004,tilt=.28,label=(L,n))
def corner2(M,F,S,lf,ls,D): corner(M,F,S,lf,ls,D)
def heads(M):
    """the heads of the second pier: chips in their plaster"""
    F=flat('cap2f',[679],700.,(0,0,-8.41),x0=5.56,x1=6.13,y0=4.37,y1=4.55,**ROOM); S=flat('cap2r',[677],700.,(6.13,0,0),x0=-8.41,x1=-7.79,y0=4.37,y1=4.55,**RIGHT); lf=levels(F.img,{0:[(350,100),(390,112),(330,92)],1:[(150,60),(300,30),(390,40),(60,80),(200,110)]}); ls=levels(S.img,{0:[(300,60),(420,40),(230,90),(280,90)],1:[(90,60),(30,30),(160,100),(370,100),(150,20)]})
    for W in(F,S): W.clean=W.img.copy()
    corner(M,F,S,lf,ls,(.005,)); panel(M,F,F.outer); panel(M,S,S.outer)
def pilaster(M):
    """the wall over the film's niche and the pilaster beside it, one plane, painted anew from the painting that shows it best, its sprigs before it"""
    from view import Eye
    c0=402; W=flat('pil',[895],277.,(-.33,0,0),x0=-10.15-c0/277.,x1=-9.75,y0=2.15,y1=6.72,**RIGHT); W.img=seen_by(W,'films'); W.eye=Eye('films').e; y,x=np.mgrid[0:W.h,0:W.w]; x=x-c0
    ids=[919,921,923,925,927,929,930]; o=unary_union([outline(W,ids),Box(c0,0,W.w,W.h)]).intersection(Box(0,0,W.w,W.h)); o=max(o.geoms,key=lambda g:g.area) if hasattr(o,'geoms') else o; on=inside(o,W.h,W.w)
    rows=[(-18,3,18,26),(-28,24,-10,40),(0,34,75,125),(-52,145,111,206),(20,205,50,262),(-15,232,15,272),(36,345,111,414),(54,414,80,450)]; near_=np.zeros((W.h,W.w),bool)
    for a_,b_,c_,d_ in rows: near_|=(x>=a_)&(x<c_)&(y>=b_)&(y<d_)
    beam=((x>-148)&(x<-55)&(y<78))|((x>-375)&(x<-248)&(y<82))|((x>70)&(y<82))|(y<9); f=foliage(W.img,near_&~beam,amax=8,lmax=175,bmin=18,hole=30,least=40); f|=foliage(W.img,(x>-18)&(x<18)&(y>3)&(y<26),amax=8,lmax=175,bmin=14,least=20)
    st=[vine(M,W,[(c0+a_,b_) for a_,b_ in p],o_,r,seed=120+i,ends=e) for i,(p,o_,r,e) in enumerate((([(16,4),(30,22),(36,45),(52,62),(62,85),(68,108),(82,130),(92,150),(106,164)],.04,2.3,(1,0)),([(-80,206),(-72,216),(-45,218),(-30,209),(-18,218),(-8,224),(10,217),(28,207),(36,195),(46,180)],.035,2.0,(1,1)),([(-38,157),(-20,157),(0,162),(12,163),(32,168),(46,174)],.03,1.3,(1,1)),([(33,197),(30,214),(35,230)],.03,1.5,(1,1)),([(110,356),(92,364),(80,378),(72,398)],.035,2.2,(0,1)),([(84,372),(66,379),(48,382)],.03,1.2,(1,1)),([(20,46),(38,56),(52,64)],.04,2.0,(1,1))))]; tw=np.any([z for _,z in st],0)
    ghost=((x>-24)&(x<4)&(y>131)&(y<152))|((x>-84)&(x<-58)&(y>192)&(y<222)); lv=levels(W.img,{0:[(c0-60,330),(c0-75,380),(c0-5,350),(c0-10,415),(c0-45,410)],1:[[(c0-48,362),(c0-20,372)],[(c0-40,378),(c0-15,392)]]},zone=(x>-70)&(x<-4)&(y>345)&(y<408))
    off=u8(cv2.dilate(u8(f|tw),disc(3))>0)|u8(beam|ghost); W.clean=kept('pil',lambda:plain(W.img,off,(lv>0)|~(cv2.erode(u8(on),disc(9))>0)&(x<0)|(y>1230)|((x>66)&(y>392)&(y<520))|(x>102),block=60,lap=20,seed=121)[0]); shaded(W,f|tw,.05,dx=-.25)
    build(M,W,nest(lv,least=200),(.010,)); panel(M,W,o); ray(W)
    for v,_ in st: lay(M,W,v,6)
    leaves(M,W,f,.03,.09,size=30,seed=122,under=0,stir=.006,tilt=.26)
def leg(M):
    """the foot of the bridge that stands beside the first house, seen through the first arch: the masonry of its fellow, and the creeper of its own, whole leaves now, that turns round its edge to the street (it is the bridge's, and goes along with the room)"""
    d=280.; W=flat('leg',[1837,1599,1600,2282],d,(-1.475,0,0),x0=-7.78,x1=-7.02,y0=-.82,y1=8.60,**RIGHT); own=W.img.copy(); B=flat('x',[1838,1601],d,(-1.475,0,0),x0=-1.70,x1=-.20,y0=-.82,y1=8.60,**RIGHT); y,x=np.mgrid[0:W.h,0:W.w]; r0=int(np.ceil((8.60-7.45)*d))+2; a=B.img.copy(); a[:r0]=a[2*r0-1:r0-1:-1]; a0=B.w-W.w-6; W.img=a[:,a0:a0+W.w]; W.clean=W.img.copy()
    zone=(x>70)&(x<190)&(y>r0+20)&(y<W.h-150); f=foliage(own,zone,amax=8,lmax=205,bmin=22,hole=40,least=60)|litleaf(own,zone); L,n=cells(own,f,46,141); cut=(x>183)|(x<74); shade_=f&~cut; shaded(W,shade_,.06,k=.30,dx=.3,dy=.6); panel(M,W); K=Wall('leg',own,d,W.x0,W.y1,W.O,U=W.U,V=W.V,N=W.N,group='loggia'); leaves(M,K,f,.02,.12,size=46,seed=142,under=.5,stir=.006,tilt=.28,label=(L,n),drop=cut,umask=core(shade_,3)&(x<176))
    ok=[i for i,o in enumerate(nd.find_objects(L,n),1) if o is not None and o[1].stop<184 and o[1].start>74 and 500<(L[o]==i).sum()<2600]; rng=np.random.default_rng(143); rows=np.flatnonzero(f[:,150:184].any(1)); pl=[]
    for v in rows[::9]: pl.append((float(W.w-rng.uniform(-6,34)),float(v+rng.normal(0,5)),rng.uniform(.02,.13)))
    print('leg: leaves',n,'whole',len(ok),'strewn',len(pl)); strew(M,K,L,ok,pl,seed=144,stir=.006,tilt=.3)
def slab2(M):
    """the ivy that has come in over the edge of the ledge, beside the compass: it lies on the stone, leaf by leaf"""
    from view import Eye
    W=flat('slab2',[210,211],500.,(0,3.05,0),x0=6.07,x1=6.745,y0=-8.62,y1=-7.79,**TOP); y,x=np.mgrid[0:W.h,0:W.w]; W.eye=Eye('options').e; disk=np.hypot(x-276,y-214)<94; rg=(x<245)&(y<235)&~disk; f=foliage(W.img,rg,amax=8,lmax=205,bmin=22,hole=40,least=60)|litleaf(W.img,rg,40); f=thick(f,3,5); st=[vine(M,W,p,o,r,seed=150+i) for i,(p,o,r) in enumerate((([(70,30),(110,25),(140,40),(165,25),(188,8)],.010,2.2),([(62,120),(75,150),(70,185),(80,212),(105,220),(125,228)],.010,2.2),([(118,50),(130,75),(125,100)],.008,1.6)))]; tw=np.any([z for _,z in st],0); g=foliage(W.img,rg,amax=12,lmax=205,bmin=18,least=20)
    W.clean=kept('slab2',lambda:plain(W.img,cv2.dilate(u8(f|tw|g),disc(3))&u8(~disk),disk,block=60,lap=20,seed=151)[0]); shaded(W,f|tw,.022,k=.26,dx=.7,dy=.9,soft=.2); W.d=W.w/.677; panel(M,W); ray(W)
    for v,_ in st: lay(M,W,v,6)
    leaves(M,W,f,.010,.032,size=62,seed=152,under=0,stir=.0015,tilt=.12)
def edge2(M):
    """the ledge's own edge to the room, where a scrap of its upper side had been left on it"""
    W=flat('edge2',[216],600.,(0,0,-8.62),x0=6.745,x1=7.0825,y0=2.95,y1=3.05,**ROOM); y,x=np.mgrid[0:W.h,0:W.w]; L,a_,b_=labs(W.img); m=np.zeros((W.h,W.w),bool); cv2.imwrite('/tmp/w/edge2.png',W.img.clip(0,255).astype(np.uint8)); m[:,int(.115*W.w):int(.42*W.w)]=(L>local(L,(x>.5*W.w)&(y>8),60.)+14)[:,int(.115*W.w):int(.42*W.w)]; W.clean=kept('edge2',lambda:clean(W.img,cv2.dilate(u8(m),disc(4)),grow=2)); panel(M,W)
def floor(M):
    """the tiles by the low wall under the first arch, where the vine before them had been left on the floor: whole tiles again, their fellows two joints on"""
    d=270.; W=flat('floor',[36,38],d,(0,2.15,0),x0=-.68,x1=4.21,y0=-9.8926,y1=-7.85,**TOP); im=W.img.copy(); y,x=np.mgrid[0:W.h,0:W.w]
    def lay_(box,dx,soft=3.):
        x0,y0,x1,y1=box; k=np.zeros((W.h,W.w),np.float32); k[y0:y1,x0:x1]=1; k=np.clip(G(k,soft)*1.0,0,1)[...,None]; src=np.roll(im,-dx,1); im[:]=im*(1-k)+src*k
    lay_((702,128,842,400),277); lay_((566,140,702,258),277); m=(x>=854)&(x<885)&(y>388)&(y<560); k=np.clip(G(m.astype(np.float32),1.2),0,1)[...,None]; mir=im[:,np.clip(2*885-np.arange(W.w),0,W.w-1)]; im[:]=im*(1-k)+mir*k
    z=np.zeros((W.h,W.w),bool)
    for a_,b_,c_,e_ in((198,300,236,342),(208,238,224,258),(394,303,408,318)): z[b_:e_,a_:c_]=True
    W.img=im; W.clean=kept('floor',lambda:clean(im,z,grow=2)); W.d=W.w/(4.2165+.68); panel(M,W)      # it ends 2.5 mm under the next tile, never short of it (rounded to whole pixels it ended 4.9 mm before it, and the sky showed)
def P_(*k): return Polygon(k)
def arcade(M):
    """the wall over the first two arches, to the room: ivy leaf by leaf, the vine that comes down to the first pier, bricks where the plaster has gone"""
    I=[i for i in near(2,-8.35,(-1,4.55,-99),(6.07,7.5,99)) if info()[i][1][0]<6.08]; W=flat('arcade',I,300,(0,0,-8.35),x0=-.68,x1=6.07,y0=4.55,y1=6.72,**ROOM); yy,xx=np.mgrid[0:W.h,0:W.w]; u=outline(W,I).intersection(Box(0,0,W.w,W.h)); u=max(u.geoms,key=lambda g:g.area) if hasattr(u,'geoms') else u; on=cv2.erode(u8(inside(u,W.h,W.w)),disc(2))>0
    ivy=foliage(W.img,(yy>78)&((xx<668)&(yy<262)|(xx<330))&on&~((xx>560)&(xx<640)&(yy>150)&(yy<225)),amax=8,lmax=192,bmin=22,hole=80,least=90); leaf=foliage(W.img,(xx>630)&(xx<1095)&(yy>78)&~((xx>640)&(xx<838)&(yy>150)&(yy<245))&on,amax=8,lmax=192,bmin=24,hole=20,least=60)
    st=[vine(M,W,p,o,r,seed=i) for i,(p,o,r) in enumerate((([(640,98),(700,100),(770,118),(822,142),(850,172),(885,192),(912,220),(940,248),(965,272),(975,300),(1005,328),(1008,355)],.018,3.2),([(1005,328),(1005,350),(1000,370)],.02,2.6),([(948,390),(975,405),(990,430),(1003,470),(1015,510),(1025,548),(1035,595),(1046,648)],.016,3.6),([(1003,470),(1008,440),(1022,410),(1045,400),(1068,395)],.02,2.4),([(968,272),(975,250),(985,238)],.02,2.2),([(500,160),(530,180),(560,212),(600,232),(625,240)],.02,2.4),([(75,420),(100,390),(120,360)],.02,2.6)))]; tw=np.any([z for _,z in st],0)
    lv=levels(W.img,{0:[(500,215),(850,300),(1000,200),(1130,300),(1450,215),(1290,140),(1700,120),(1500,120),(690,130),(800,250),(1240,250),(700,240)],1:[[(690,192),(815,194)],[(750,170),(752,228)],(720,190),(790,190),(770,215),[(1190,90),(1260,120),(1350,140)],[(1270,130),(1320,170)],[(1240,70),(1250,100)],(1210,55),[(1620,95),(1520,140)],[(1590,120),(1540,170)],(1640,85),(1560,170)]},zone=(yy>30)&(xx>640))
    W.clean=kept('arcade',lambda:plain(W.img,ivy|leaf|tw,(lv>0)|(yy<84)|~on,seed=41)[0]); shaded(W,ivy,.07); shaded(W,leaf|tw,.028,k=.24); build(M,W,nest(lv),(.020,)); panel(M,W,u)
    for v,_ in st: lay(M,W,v)
    cut=(cv2.erode(u8(inside(u,W.h,W.w)),disc(4))==0)&(yy>90)&(xx>40)                 # (what the arch's edge cuts in two hangs as a whole leaf from pier0 and pier1)
    leaves(M,W,ivy,.02,.17,size=52,seed=41,under=.44,stir=.006,tilt=.24,drop=cut); leaves(M,W,leaf,.022,.06,size=34,seed=42,under=0,stir=.005,tilt=.28,drop=cut)
def endwall(M):
    """the wall at the far end beside the film: the ivy that hangs from the beams, the bricks under the broken plaster"""
    from view import Eye
    E=Eye('films'); F=cv2.imread(R+'out/films.png').astype(np.float32); d=277.; W=flat('end',[877],d,(-.68,0,0),x0=-12.175,x1=-8.35,y0=2.15,y1=6.70,**RIGHT); yy,xx=np.mgrid[0:W.h,0:W.w]; p=E.at(W.world(np.stack([xx+.5,yy+.5],-1).reshape(-1,2).astype(float),0.)).reshape(W.h,W.w,3); a=cv2.remap(F,(p[...,0]-.5).astype(np.float32),(p[...,1]-.5).astype(np.float32),cv2.INTER_CUBIC).clip(0,255); X=W.x0+xx/d; k=ss(-9.755,-9.735,X)[...,None]; W.img=W.img*(1-k)+a*k; c0=int(round((-9.80-W.x0)*d)); x_=xx-c0; W.eye=E.e
    beam=((yy<80)&(x_>168)&(x_<290))|((yy<84)&(x_>372))|((x_>374)&(yy>570)&(yy<662)); ledge=(x_>342)&(yy>1014)|(x_>372)&(yy>1050); rg=((yy<862)|(yy>1160)&(x_>262)&(x_<372))&(x_>16)&~beam; f=foliage(W.img,rg,amax=8,lmax=165,hole=60); L,a_,b_=labs(W.img); sun=(x_>136)&(x_<262)&(yy>470)&(yy<748)&((L<158)&(b_>22)); f|=sift(cv2.morphologyEx(u8(sun),cv2.MORPH_CLOSE,disc(2))>0,40,60); lit=np.array([(95,330),(180,290),(195,180),(305,170),(310,262),(255,262),(300,330),(300,385),(270,420),(270,530),(215,560),(200,620),(170,670),(135,670),(150,560),(190,480),(180,400),(140,420),(125,400),(128,345)],float)*.455+[c0+100,440]; lit=inside(Polygon(lit),W.h,W.w); f|=litleaf(W.img,lit,20,80)
    st=[vine(M,W,[(c0+x,y) for x,y in q],o,r,seed=50+i) for i,(q,o,r) in enumerate((([(20,347),(70,345),(110,325),(140,300),(180,300)],.05,2.6),([(200,372),(205,420),(200,480),(198,560),(205,610),(203,660),(182,705)],.07,2.2),([(312,290),(325,340),(360,385),(385,410)],.05,3.6),([(272,262),(262,300),(230,318)],.05,3.0),([(362,690),(370,750),(385,800),(400,836)],.03,2.6),([(30,160),(60,152),(110,146),(150,152)],.05,2.4)))]; tw=np.any([z for _,z in st],0)
    lv=levels(W.img,{0:[(c0+100,800),(c0+60,900),(c0+240,900),(c0+300,1000),(c0+200,1000),(c0+300,560),(c0+40,600),(c0+60,250),(c0+330,1100),(c0+260,520),(c0+215,330)],1:[[(c0+40,1015),(c0+100,1020)],[(c0+40,1060),(c0+80,1062),(c0+120,1065)],[(c0+60,1108),(c0+150,1112),(c0+190,1130)],[(c0+100,1150),(c0+230,1150)],[(c0+140,1190),(c0+200,1195)],[(c0+92,1030),(c0+95,1090)],[(c0+230,380),(c0+300,380),(c0+305,430)],[(c0+240,420),(c0+320,425)],[(c0+260,465),(c0+320,480)]]},zone=(x_>19)&(yy<1215)&(yy>350)&(x_<345))
    vis=(x_>16)&~beam&~ledge; W.clean=kept('end',lambda:behind(W.img,((cv2.dilate(u8(f|tw),disc(3))>0)|beam|((x_>383)&(yy<1040)))&(x_>8),(lv>0)|(x_<30)|ledge|(yy>1236),(x_>225)&(x_<345)&(yy>352)&(yy<500),51)); shaded(W,((f&(yy<900))|tw)&~lit,.10,k=.20,dx=-.2); shaded(W,f&(yy>1100),.03); W.dark*=(1-.30*np.exp(-(W.w-xx-.5)/9.))[...,None]; build(M,W,nest(lv),(.020,)); panel(M,W); ray(W)
    for v,_ in st: lay(M,W,v)
    ff=f&(yy<900); L,n=cells(W.img,ff,30,51); rng=np.random.default_rng(57); leaves(M,W,ff|(beam&(yy<700)),.03,.21,size=30,seed=51,under=.46,stir=.010,tilt=.26,label=(L,n)); leaves(M,W,f&(yy>1100),.01,.06,size=26,seed=52,under=.5,stir=.003)
    top=[i for i,o in enumerate(nd.find_objects(L),1) if o is not None and o[0].start<330 and o[1].start>c0+90 and 420<(L[o]==i).sum()<1500]; pl=[(x+rng.normal(0,5),y+rng.normal(0,5),rng.uniform(.05,.20)) for y in range(4,92,17) for x in range(c0+160+(y//17%2)*10,c0+300,20)]+[(x+rng.normal(0,4),y+rng.normal(0,5),rng.uniform(.05,.20)) for y in range(4,96,17) for x in range(c0+372,W.w+6,18)]+[(x+rng.normal(0,4),y+rng.normal(0,5),rng.uniform(.04,.12)) for y in range(566,668,18) for x in range(c0+372,W.w+4,18)]; strew(M,W,L,top,pl,seed=58,tilt=.26,stir=.010)
def behind(im,off,ob,zone,seed):
    """plain wall behind what comes off it; in the zone what the painter began there (bricks) goes on"""
    a=plain(im,off,ob,seed=seed)[0]; b=wallclean(im,off,ob&~zone,fine=False)[0]; k=np.clip(G(zone.astype(np.float32),5.),0,1)[...,None]; return (a*(1-k)+b*k).clip(0,255).astype(np.uint8)
def ray(W):
    """from here on what stands off this wall is moved towards the painter's eye and not straight out, so that he still sees each leaf where he drew it"""
    w0=W.world
    def world(P,off): X=w0(P,0.); o=np.broadcast_to(np.asarray(off,float),X.shape[:-1])[...,None]; e=W.eye-X; return X+e*o/np.maximum((e@W.N)[...,None],.2)
    W.world=world
def corner(M,F,S,lf,ls,D,isle=0):
    """two faces that meet at an upright corner (the right edge of F is the left edge of S): where one has lost its plaster the other ends that much earlier"""
    ef,es=at_edge(lf,F.w-1,D),at_edge(ls,0,D); y=lambda W,v:(W.y1-v)*W.d; m=lambda W,L:[(W.y1-a/W.d,W.y1-b/W.d,t) for a,b,t in L]
    F.outer=stepped(F.w,F.h,right=[(y(F,a),y(F,b),t) for a,b,t in m(S,es)],d=F.d); S.outer=stepped(S.w,S.h,left=[(y(S,a),y(S,b),t) for a,b,t in m(F,ef)],d=S.d); eF,eS=F.w-max(D)*F.d-1.,max(D)*S.d+1.
    onF=lambda px,py:(py<.6)|(px<.6)|_on(F.outer,px,py,lambda q:q>eF-.5,F); onS=lambda px,py:(py<.6)|(px>S.w-.6)|_on(S.outer,px,py,lambda q:q<eS+.5,S); build(M,F,nest(lf,isle=isle),D,F.outer,onF); build(M,S,nest(ls,isle=isle),D,S.outer,onS)
def _on(outer,px,py,where,W):
    """is a place of an outline on the face's own end? (then there is no side: the other face goes on from there)"""
    b=outer.exterior; return np.array([where(x) and b.distance(shapely.Point(x,y_))<.35 for x,y_ in zip(px,py)])
# ---- the long aqueduct (relief group 'legs': drawn with it, carried with the room as it is) ---------------------------------------------------
class ShownK(Shown):
    """Shown, on a larger copy of a window of the painting: img, its corner (bx, by) in the painting, k times its size"""
    def __init__(s,name,eye,img,bx,by,k,d,curtains=(),group='loggia',near_=14,soft=9.,far=60.):
        import embreex.rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh; from view import Eye
        s.E=Eye(eye); s.bx,s.by,s.k=bx,by,k; Wall.__init__(s,name,img.astype(np.float32),d,0.,img.shape[0]/d,(0,0,0),group=group); T,isl=_shell(); T=np.concatenate([T]+[np.float32([[c[0],c[1],c[2]],[c[0],c[2],c[3]]]) for c in curtains]); sc=rs.EmbreeScene(); TriangleMesh(sc,T)
        yy,xx=np.mgrid[0:s.h,0:s.w]; r=s.ray(np.stack([xx+.5,yy+.5],-1).reshape(-1,2)); h=sc.run(np.repeat(s.E.e[None],len(r),0).astype(np.float32),r.astype(np.float32),output=1); p=h['primID'].astype(int)
        t=np.minimum(np.where(p>=0,h['tfar'],60.),far).reshape(s.h,s.w).astype(np.float32); s.hit=np.where(p<0,-1,np.r_[isl,np.repeat(-2-np.arange(len(curtains)),2)][np.maximum(p,0)]).reshape(s.h,s.w); s.t=t; s.ts=G(cv2.erode(t,disc(near_)),soft)
    def ray(s,P): P=np.asarray(P,float); r=s.E.ray(P[...,0]/s.k+s.bx,P[...,1]/s.k+s.by); return r/np.linalg.norm(r,axis=-1)[...,None]
AQPIC=('up/aq_first_x2.png',740,880,2)          # the Sound painting before the houses were put in (over their roofs the same as the last one, to the pixel), twice its size (tools/upscale.py), and where its corner lies
AQA=[1858,1860,1862,1864,1866,1868,1870,1872,1874,1876,1878,1880,1882,1883,1884,1885,1886,1887,1904,1906,1908,1910,1912,1913,1914,1915,1916,1917,1918,2102]       # its face over the arches, x -40.15 .. -17.40
AQB=[1890,1892,1894,1896,1898,1900,1902,1923,1925,1927,1929,1931,1933,1935,1937,1939,1941,1943,1944,1945,1946,1947,1948,1949,1950,1971,1973,1975,1976,1977,1978,1979,1980,1981,1982,2105,2107]      # and x -65.68 .. -40.15
AQTOP=[(-65.7,22.30,6.52),(-14.0,22.30,6.52),(-14.0,24.2,6.52),(-65.7,24.2,6.52)]            # what grows on the parapet's top stands against the sky about where its face is
AQHANG=[(-65.7,21.2,6.27),(-14.0,21.2,6.27),(-14.0,13.5,6.27),(-65.7,13.5,6.27)]             # and what falls from it hangs from the cornice's edge, not on the stone under it
def sharp(W,ids,E,pic,clean_,sc,I0,bx,by,k,away,grow=2,soft=1.6):
    """what the painting shows of this wall, from its larger copy; where the bridge hid it from the painter, or his sky lies over its edge, the page's own stone stays. away: places of the picture not to be read"""
    yy,xx=np.mgrid[0:W.h,0:W.w]; X=W.world(np.stack([xx+.5,yy+.5],-1).reshape(-1,2).astype(float),0.); r=X-E.e; L=np.linalg.norm(r,axis=1); r=r/L[:,None]
    h=sc.run(np.repeat(E.e[None],len(r),0).astype(np.float32),r.astype(np.float32),output=1); p=h['primID'].astype(int); ok=(p>=0)&(np.isin(I0[np.maximum(p,0)],ids)|(np.abs(h['tfar']-L)<.03))
    q=E.at(X); u=((q[:,0]-bx)*k-.5).reshape(W.h,W.w).astype(np.float32); v=((q[:,1]-by)*k-.5).reshape(W.h,W.w).astype(np.float32); ok=ok.reshape(W.h,W.w)&(u>4)&(v>4)&(u<pic.shape[1]-5)&(v<pic.shape[0]-5)&W.has
    ok&=cv2.remap(u8(away)*255,u,v,cv2.INTER_LINEAR,borderValue=255)<60
    w=np.clip(G(cv2.erode(u8(ok|~W.has),disc(grow)).astype(np.float32),soft),0,1)[...,None]      # (pulled back from what hid it, not from the stone's own edge)
    a=cv2.remap(pic,u,v,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); b=cv2.remap(clean_,u,v,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32)
    W.img=(W.img*(1-w)+a*w).clip(0,255); W.clean=(W.clean*(1-w)+b*w).clip(0,255); W.uv=(u,v); W.seen=w[...,0]
    for nm in('img','clean'):                                              # sky on the stone, either way (the page had it at the top edge too): the stone next to it goes on there
        c=getattr(W,nm); Lc,ac,bc=labs(c); sk=W.has&(Lc>172)&(bc<3)&(ac<6); sk=cv2.dilate(u8(sk),disc(1))>0
        if sk.any(): setattr(W,nm,np.where(sk[...,None],G(bleed(c,W.has&~sk),1.),c))
    return W
def panels(M,W,u,cut):
    """the face over the arches as a band across the top and, under it, each pier's own piece: no sheet for the empty arches"""
    c=(W.y1-cut)*W.d; top=u.intersection(Box(0,0,W.w,c)); low=u.intersection(Box(0,c,W.w,W.h)); n=panel(M,W,top) if not top.is_empty else 0
    for g in(low.geoms if hasattr(low,'geoms') else [low]):
        if g.geom_type=='Polygon' and g.area>40: n+=panel(M,W,g)
    return n
def aqueduct(M):
    """the long aqueduct behind the houses, x -65.7 .. -14.4: its face, cornice and parapet as the Sound painting draws them, twice its size (the page had them
       at a third of that, in strips that did not meet); the ivy that hangs from the parapet leaf by leaf, off the stone, and the stone painted clean behind it
       (before, the painted ivy stayed on the cornice and its fringe stood over the sky: from the children's room, two of each)"""
    import embreex.rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh
    from view import Eye
    E=Eye('sound'); f,bx,by,k=AQPIC; pic=cv2.imread(R+f).astype(np.float32)
    q=np.load(R+'grey/shell.npz'); g=q['group']; sc=rs.EmbreeScene(); TriangleMesh(sc,q['v'][q['tri'][g==0]].astype(np.float32)); I0=q['island'][q['tri'][g==0][:,0]]
    K=ShownK('aqivy','sound',pic,bx,by,k,110.,curtains=[AQTOP,AQHANG],group='legs'); H,Wd=K.h,K.w; yy,xx=np.mgrid[0:H,0:Wd]
    walls=AQA+AQB+[2082,2083,2084,2085,2086,2087,2092,2093,2094]; T0,I_=_shell(); s0=rs.EmbreeScene(); TriangleMesh(s0,T0); r=K.ray(np.stack([xx+.5,yy+.5],-1).reshape(-1,2)); h0=s0.run(np.repeat(E.e[None],len(r),0).astype(np.float32),r.astype(np.float32),output=1); p0=h0['primID'].astype(int)
    hit0=np.where(p0<0,-1,I_[np.maximum(p0,0)]).reshape(H,Wd); t0=np.where(p0<0,1e4,h0['tfar']).reshape(H,Wd)                 # what the painter saw there, without the curtains
    rays=K.ray(np.stack([xx+.5,yy+.5],-1)); hx=K.E.e+rays*K.t[...,None]; inx=(hx[...,0]>-65.18)&(hx[...,0]<-14.4)               # where each place of the picture lies in the world (with the curtains)
    tp=(6.58-E.e[2])/np.maximum(rays[...,2],1e-3)                                                                                  # how far the aqueduct's face would be along that ray
    rgW=np.isin(hit0,walls)&inx; rgS=(hit0<0)&(K.hit==-2)&inx; near=(hit0>=0)&~np.isin(hit0,walls)&(t0<tp-3.)                   # its walls; the sky over its parapet; what stands before it (the bridge)
    away=(cv2.dilate(u8(near),disc(7))>0)|((hit0<0)&(K.hit!=-3))                                                                 # not to be read for the stone: the bridge's ink round it, and the sky
    Lp,ap,bp=labs(pic); over=rgS&((bp>20)|(Lp<150))&(Lp<240)                                                                       # over the sky: whatever is not sky
    f_=foliage(pic,rgW,amax=4,lmax=168,bmin=18,hole=40,least=30)|thick(litleaf(pic,rgW,least=24,hole=40,lmax=232),2,3)|over; f_=sift(f_,30,40)&(rgW|rgS)
    ol=(ap<4)&(bp>5)&(Lp<176)&rgW&(cv2.dilate(u8(f_),disc(25))>0); ol=sift(cv2.morphologyEx(u8(ol),cv2.MORPH_OPEN,disc(1))>0,40,60)       # the mass's shaded inside, olive, only beside its leaves (shaded stone is redder)
    f_=sift(f_|ol,30,60)&(rgW|rgS); blob=(cv2.morphologyEx(u8(f_),cv2.MORPH_CLOSE,disc(7))>0)|(cv2.dilate(u8(f_),disc(3))>0); blob=sift(blob,60,900)&(rgW|rgS)
    cl=kept('aq_x2',lambda:clean(pic,blob,grow=2,pad=.6)).astype(np.float32)                                                     # the painting without its ivy (LaMa, mass by mass)
    ROOM_=dict(U=(1,0,0),V=(0,1,0),N=(0,0,-1)); UNDER=dict(U=(1,0,0),V=(0,0,1),N=(0,-1,0)); out=[]
    for nm,ids,d,O,x0,x1,y0,y1,how,cut in(('aqfa',AQA,48.,(0,0,6.58),-40.15,-17.40,11.91,20.56,ROOM_,17.5),('aqfb',AQB,40.,(0,0,6.58),-65.68,-40.15,11.91,20.56,ROOM_,17.5),
                                          ('aqca',[2085,2086],64.,(0,0,6.31),-39.78,-14.37,20.56,21.2,ROOM_,None),('aqcb',[2087],48.,(0,0,6.31),-65.20,-39.78,20.56,21.2,ROOM_,None),
                                          ('aqua',[2083,2084],64.,(0,20.56,0),-39.78,-14.37,6.31,6.58,UNDER,None),('aqub',[2082],48.,(0,20.56,0),-65.20,-39.78,6.31,6.58,UNDER,None),
                                          ('aqpa',[2092,2093],64.,(0,0,6.58),-39.92,-14.55,21.2,22.4,ROOM_,None),('aqpb',[2094],48.,(0,0,6.58),-65.29,-39.92,21.2,22.4,ROOM_,None)):
        e=1.5/d; W_=flat(nm,ids,d,O,x0=x0-e,x1=x1+e,y0=y0-e,y1=y1+e,**how); W_.group='legs'; sharp(W_,ids,E,pic,cl,sc,I0,bx,by,k,away)      # (a pixel and a half to spare all round: rounded to whole pixels, the picture would end short of the stone and open a seam)
        m=(cv2.remap(u8(f_)*255,*W_.uv,cv2.INTER_LINEAR)>100)&(W_.seen>.5); shaded(W_,m,.10,k=.18,grow=4)
        u=outline(W_,ids).intersection(Box(0,0,W_.w,W_.h)); (panels(M,W_,u,cut) if cut else panel(M,W_,u)); out.append(W_)
    lf=thick(f_,2,3)                                                                                                               # (a leaf is somewhere five pixels broad: no bare line of the painter's)
    n=leaves(M,K,lf,.02,.14,size=13,seed=181,under=.46,stir=.004,tilt=.24,drop=~inx)
    print('aqueduct:',' '.join(f'{W_.name} {W_.w}x{W_.h} seen {100*(W_.seen[W_.has]>.5).mean():.0f}%' for W_ in out),'| ivy px',int(f_.sum()),'leaves',n)
LEGS=((-30.65,(1856,),(1857,),64.),(-43.90,(1888,1919),(1889,1920),48.),(-57.15,(1921,1951),(1922,1952),38.),(-70.40,(1953,1983),(1954,1984),32.),(-83.64,(1985,2015),(1986,2016),27.),(-96.89,(2017,2047),(2018,2048),23.),(-110.14,(2049,2079),(2050,2080),20.))      # where each stands (its right side, m), its side's and its front's pieces, texels a metre
def ashlar(a,b,d,scale=1.17):
    """the stone sheet as fill.py lays it on them (courses of .7 m): a, b metres across and down"""
    def make():
        src=open(R+'tools/fill.py').read(); ns=dict(cv2=cv2,np=np); take=lambda n: src[src.index('def '+n+'('):].split('\ndef ')[0].split('\nSHEET')[0].split('\nR=')[0]
        for n in('cut','level','joints','ring'): exec(take(n),ns)
        i=cv2.imread(R+'up/sheet_stone.png'); return np.clip(ns['ring'](ns['joints'](ns['level'](i,.55)),520),0,255).astype(np.uint8)
    i=kept('ashlar',make).astype(np.float32); mp_=6.6/cv2.imread(R+'up/sheet_stone.png').shape[0]*scale; f=min(1.,mp_*d); q=cv2.resize(i,None,fx=f,fy=f,interpolation=cv2.INTER_AREA) if f<1 else i; h,w=q.shape[:2]; q=np.pad(q,((3,3),(3,3),(0,0)),'wrap')
    return cv2.remap(q,((a/(i.shape[1]*mp_))%1*w-.5+3).astype(np.float32),((b/(i.shape[0]*mp_))%1*h-.5+3).astype(np.float32),cv2.INTER_CUBIC)
def legs(M):
    """the long aqueduct's legs, from their feet to the spring of the arches"""
    out=[]
    for n,(x,side_,front_,d) in enumerate(LEGS):
        for nm,ids,O,u0,u1,how in((f'legs{n}s',side_,(x,0,0),6.58,10.26,RIGHT),(f'legs{n}f',front_,(0,0,6.58),x-1.84,x,ROOM)):
            W=flat(nm,list(ids),d,O,x0=u0,x1=u1,y0=-5.20,y1=12.46,**how); W.group='legs'; yy,xx=np.mgrid[0:W.h,0:W.w]; a=W.x0+(xx+.5)/d; y=W.y1-(yy+.5)/d; at=x if how is RIGHT else 6.58
            st=ashlar(a+at*7.31,-y+1.,d); lo=lambda c:G(c,.55*d,borderType=cv2.BORDER_REPLICATE) if False else cv2.GaussianBlur(c.astype(np.float32),(0,0),.55*d,borderType=cv2.BORDER_REPLICATE); k=lo(W.img)/np.maximum(lo(st),1.); W.old=W.img.copy(); W.img=(st*k).clip(0,255).astype(np.float32); W.clean=W.img.copy(); panel(M,W); out.append(W)
    print('legs:',' '.join(f'{W.name} {W.w}x{W.h}' for W in out),'%.2f M texels'%(sum(W.w*W.h for W in out)/1e6)); return out
PARTS=dict(legs=legs,pier2=pier2,arcade=arcade,endwall=endwall,pier0=pier0,pier1=pier1,soffits=soffits,arch3=arch3,ledge=ledge,pier3=pier3,heads=heads,pilaster=pilaster,leg=leg,slab2=slab2,edge2=edge2,floor=floor,aqueduct=aqueduct)
if __name__=='__main__':
    import time,relief_pieces as RP; t=time.time(); M=Model(); [PARTS[k](M) for k in(sys.argv[1:] or PARTS)]; pickle.dump((M.items,M.parts),open(R+'out/loggia_model.pkl','wb')); print('built',round(time.time()-t,1),'s',len(M.items),'pieces'); M.pack(4096); I=RP.loggia(); write(M,lambda P,g:RP.light(P,I),'relief_log')
