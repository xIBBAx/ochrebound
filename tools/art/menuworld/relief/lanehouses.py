# lanehouses.py : the houses beyond the lane, built out of their own pictures (housefront.py, corner.py): openings that go in, shutters on their hinges, sills, stones, pots, leaves, tiles
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/relief')
from kit import *; from find import *; from roof import *
F=json.load(open(R+'relief/fronts.json')); SOUND=np.array([6.7,4.,-7.4])
def wall(h): f=F[h]; return Wall(h,cv2.imread(R+f'relief/front_{h}.png'),f['d'],f['x0'],f['y1'],(0,0,f['z']))
def mask(h,n,w=None):
    m=cv2.imread(R+f'relief/masks/{h}_{n}.png',0)>127; w=F[h]and int(round((F[h]['x1']-F[h]['x0'])*F[h]['d'])); return m if m.shape[1]>=w else np.pad(m,((0,0),(0,w-m.shape[1])))      # (asked on a narrower picture)
def kept(name,make):
    """what takes long is made once (delete relief/clean_*.png to have it made again)"""
    f=R+f'relief/clean_{name}.png'
    if not os.path.exists(f): cv2.imwrite(f,make())
    return cv2.imread(f).astype(np.float32)
P=lambda *k:Polygon(k)
def behind(im,off,ob,zone,seed):
    """plain wall behind what comes off it; in the zone what the painter began there (bricks) goes on"""
    a=plain(im,off,ob,seed=seed)[0]; b=wallclean(im,off,ob,fine=False)[0]; k=np.clip(G(zone.astype(np.float32),5.),0,1)[...,None]; return (a*(1-k)+b*k).clip(0,255).astype(np.uint8)
def rect(x0,y0,x1,y1): return Box(x0,y0,x1,y1)
def even(im,cut,rows,gap,reach):
    """where two pictures of one wall meet at a column: what they differ by in tone runs out on both sides instead of ending in a line"""
    o=im.copy(); a,b=rows; l,r=np.median(im[a:b,cut-gap-26:cut-gap],1),np.median(im[a:b,cut+gap:cut+gap+26],1); d=np.stack([nd.gaussian_filter1d(nd.median_filter(r[:,c]-l[:,c],61,mode='nearest'),24,mode='nearest') for c in range(3)],-1); x=np.arange(im.shape[1]); s_=np.where(x<cut,.5*np.exp(-np.maximum(cut-gap-x,0)/reach),-.5*np.exp(-np.maximum(x-cut-gap,0)/reach)); mid=np.abs(x-cut)<gap; s_[mid]=np.interp(x[mid],[cut-gap,cut+gap],[.5,-.5]); e=ss(0,30,np.arange(b-a))*ss(0,30,np.arange(b-a)[::-1]); o[a:b]=im[a:b]+(d*e[:,None])[:,None]*s_[None,:,None]; return o.clip(0,255)
STREET=7.61                                                                 # how high the street's own picture reaches: below it, from x 0 on, the tall house is built out of that picture (tools/street/scene.py, paper)
CUT=600; NEXT=('f1','f2','f3','f4','f5','f6','f9'); ROW=lambda n:cv2.imread(R+f'relief/masks/corner_{n}.png',0)>127
def orange(M):
    """the orange house, and the wall beside it as far as the paper stall (corner.py): one wall to the corner of the light plaster, one creeper all over it"""
    F['orange'].update(x1=.10,y1=8.93-44/190.7); W=Wall('orange',cv2.imread(R+'relief/front_corner.png')[44:44+1392,:801],190.7,-4.10,8.93-44/190.7,(0,0,.06)); h,w=W.h,W.w; yy,xx=np.mgrid[0:h,0:w]; im=W.img; K=lambda n:mask('orange',n)&(xx<CUT); C=lambda n:ROW(n)[44:44+h,:w]
    rg=(yy>60)&(yy<470)&(xx>196)|(yy>85)&(yy<206)&(xx<396)|(yy>372)&(yy<700)&(xx>320)&(xx<470); rg&=~((yy>228)&(yy<520)&(xx>36)&(xx<368)); rg&=xx<CUT; r5=(xx>=CUT)&(yy>8)&(yy<652)&~((xx>752)&(yy>300)); fl=pale(im,rg&(yy<300)&(xx>75),yolk=700)
    for n in NEXT+('f7','f8'): fl|=C(n)
    f=foliage(im,rg|r5,fl,hole=240); f=cv2.morphologyEx(u8(f),cv2.MORPH_CLOSE,disc(3))>0; sprig=foliage(im,(yy>900)&(yy<965)&(xx>15)&(xx<208)); moss=foliage(im,(yy>950)&(yy<1365)&(xx<210)&~((yy<1130)&((xx<55)|(xx>90))),amax=13)
    foot=foliage(im,(yy>1168)&(yy<1284)&(xx>525)&(xx<758),amax=12,hole=60); shut=cv2.dilate(u8(K('shl')|K('shr')),disc(7))>0; ob=np.zeros((h,w),bool); seam=(np.abs(xx-CUT)<20)&(yy>40)&(yy<656)|(np.abs(xx-CUT)<12)&(yy>708)&(yy<736); tiles=(xx>=533)&(xx<757)&(yy>654)&(yy<714)
    for n in('lintel','sill','brl','brr','surround','leafdoor','slab','frieze1','frieze2','steps'): ob|=K(n)
    ob|=(yy>228)&(yy<516)&(xx>99)&(xx<304)|(yy<62)|tiles|(xx>=757)|(xx>578)&(xx<724)&(yy>728)&(yy<1026); W.clean=kept('orange',lambda:behind(im,f|shut|sprig|foot|seam,ob|(xx>CUT-6)&(yy>1000),inside(P((372,300),(400,322),(430,290),(560,286),(604,300),(604,345),(530,360),(536,414),(500,425),(496,440),(484,470),(448,462),(424,420),(376,414)),h,w),seed=3)); pot=K('pot')|K('flowers'); pane=kept('orange_pane',lambda:clean(im,pot&(yy<513)|(yy>400)&(yy<513)&(xx>139)&(xx<266),grow=2,fine=False))
    W.clean=even(W.clean,CUT,(60,652),18,70.)
    # the window: stones round it, the glass a hand's breadth back, shutters on their hinges, a sill on two brackets
    solid(M,W,polys(K('lintel'),1.),.07); solid(M,W,rect(119,265,137.5,514),.05); solid(M,W,rect(265.5,265,285,514),.05); o=quad((137.5,266),(265.5,266),(265.5,513.5),(137.5,513.5)); recess(M,W,o,o,.17,.05,img=pane,wall=W.clean)
    for n,hx,s in(('shl',119,-1),('shr',286,1)):
        m=K(n)&((xx<120) if s<0 else (xx>285)); p=max(polys(m,1.2),key=lambda q:q.area); f_=lambda x,y,hx=hx,s=s:.050+np.maximum(s*(x-(W.x0+hx/W.d)),0)*.19; solid(M,W,p,f_,lambda x,y,f_=f_:f_(x,y)-.035,rearface=True,back=.12); cast(W,m,.075,shut,k=.55,dx=.10,dy=.55,soft=.30)
    for b in((104,297,131,319),(104,461,131,481),(275,296,302,319),(275,461,302,481)): solid(M,W,rect(*b),.092,.050,back=.1)
    solid(M,W,polys(K('sill'),1.),.17); solid(M,W,polys(K('brl'),1.),.12); solid(M,W,polys(K('brr'),1.),.12)
    tube(M,W,K('pot')&(yy>479),.03,1.,.13,step=5,n=11); leaves(M,W,K('flowers'),.02,.17,size=21,seed=2,rest=.02,stir=.004,under=.40)
    solid(M,W,polys(K('frieze1'),1.2),.012,back=.1); solid(M,W,P((534,659),(586,658),(600,657),(757,656.5),(757,711.5),(700,709.5),(640,707.5),(600,706),(534,708)),.012,back=.1)
    cast(W,f,.07,cv2.dilate(u8(f),disc(9))>0,k=.34)
    for n in('brick1','brick2','brick3'): patch(M,W,polys(K(n)|cv2.morphologyEx(u8(K(n)),cv2.MORPH_CLOSE,disc(4))>0,1.2,300),.022)
    patch(M,W,P((378,348),(400,340),(418,322),(430,306),(470,300),(512,296),(530,300),(560,302),(590,310),(588,326),(560,330),(530,334),(514,345),(512,352),(506,360),(512,372),(520,385),(512,400),(496,409),(487,412),(486,430),(480,434),(482,446),(474,456),(456,454),(441,444),(441,434),(432,428),(432,411),(392,409),(384,400),(390,388),(384,372),(378,362)),.022)
    st=P((287,965),(262,966),(250,985),(236,995),(225,1002),(222,1028),(200,1034),(172,1036),(162,1052),(174,1066),(172,1082),(170,1098),(148,1098),(140,1118),(128,1128),(112,1122),(100,1118),(84,1118),(80,1140),(82,1200),(86,1240),(84,1288),(287,1288)); patch(M,W,[q for q in polys(inside(st,h,w)&~(cv2.morphologyEx(u8(K('isle')),cv2.MORPH_CLOSE,disc(3))>0),1.1,300)],.020)
    patch(M,W,P((525,1102),(540,1108),(556,1112),(575,1120),(593,1118),(616,1113),(622,1107),(630,1105),(636,1115),(655,1118),(676,1116),(700,1119),(716,1112),(722,1100),(727,1086),(741,1084),(755,1086),(757,1120),(757,1252),(560,1252),(525,1252)),.020)
    # the door in its stone arch, its knob, the threshold and the step
    so=orient(Polygon(arch(289.5,521.5,1290,830,116,18))); op=arch(335,484,1275,836,73,16); solid(M,W,Polygon(np.array(so.exterior.coords)[:-1]).difference(Polygon(op).buffer(0)),.055); recess(M,W,op,op,.17,.055); dome(M,W,363.5,1051,11.5,-.17,.07)
    X=lambda x:W.x0+x/W.d; Y=lambda y:W.y1-y/W.d; boxed(M,W,X(295),X(515),Y(1302),Y(1277),0,.10,(296,1283,514,1301),(296,1275,514,1283)); boxed(M,W,X(257),X(757),Y(1362),Y(1306),0,.135,(258,1319,756,1354),(258,1303,756,1318))
    # the narrow window beside the door: lintel and sill stand out, the louvred shutters are shut and hang on irons
    solid(M,W,big(C('lintel')),.065); solid(M,W,big(C('sill')),.13); recess(M,W,quad((601.5,768),(702.5,768),(702.5,1001),(601.5,1001)),quad((601.5,768),(702.5,768),(702.5,1001),(601.5,1001)),.06,wall=W.clean)
    for a_,b_ in((602.5,649.8),(652.2,702)): solid(M,W,rect(a_,769,b_,999),.030,.0,back=.12)
    for b_ in((697,791,708,806),(690,971,708,984),(602,791,610,806),(602,968,612,984)): solid(M,W,rect(*b_),.046,.024,back=.1)
    solid(M,W,P((757,250),(760,300),(756,420),(759,560),(755,650),(758,760),(758,1296),(782,1296),(782,250)),.050,back=.15); leaves(M,W,foot,.012,.075,size=26,seed=6,under=.5,stir=.003)
    # the creeper: one mass over the whole wall; where the painting was cut (column CUT) its cut leaves and flowers are left out and whole ones hang there
    near=lambda x,y:np.maximum(ss(-.34,-.07,x),0); Lb=cells(im,f,30,3,whole=fl); cut=(np.abs(xx-CUT)<=2); low=lambda x,y:y<8.42; leaves(M,W,f,.03,.24,size=30,seed=3,under=.46,stir=.010,whole=fl,label=Lb,hold=(near,.062),drop=cut,pick=low)
    L_=Lb[0]; ar=np.bincount(L_.ravel()); at=lambda x,y:int(L_[int(y),int(x)]); f2,f3,f4,f6=at(690,150),at(700,215),at(667,285),at(650,416); lum=nd.mean(im@np.float32([.114,.587,.299]),L_,np.arange(len(ar))); cx=nd.mean(xx,L_,np.arange(len(ar))); fw=set(np.unique(L_[fl])); tc=set(np.unique(L_[cut|(xx>=790)])); good=[i for i in range(1,len(ar)) if 330<ar[i]<1500 and i not in fw and i not in tc and lum[i]>62 and 420<cx[i]<745]; print('leaves to take from',len(good),'flowers',f2,f3,f4,f6)
    rn=np.random.default_rng(12); pl=[(CUT+rn.uniform(-15,15),y,.13+.08*rn.random()) for y in np.arange(66,392,11.5)]+[(CUT+rn.uniform(-26,26),y,.20+.05*rn.random()) for y in np.arange(80,360,34)]+[(CUT+rn.uniform(-4,14),y,.10+.05*rn.random()) for y in(452,470,488)]; strew(M,W,L_,good,pl,seed=8,stir=.010); strew(M,W,L_,[f3],[(604,172,.262,f3,.94),(592,246,.272,f4,.98),(607,436,.20,f2,.86),(588,110,.25,f2,.80)],seed=9,stir=.010,turn=60)
    leaves(M,W,sprig,.015,.06,size=20,seed=4,under=0); leaves(M,W,moss,.01,.055,size=24,seed=5,under=.55,stir=.002)
    n=panel(M,W,Box(0,(W.y1-8.39)*W.d,w,h).difference(Box(782,(W.y1-STREET)*W.d,w+9,h+9))); L=wall('lilac'); L.O=np.array([0,0,.06]); L.name='orange'; ln=wave(L.img,42,88); X_=eave(M,L,L.img,ln,32,(90,105),[(500,530,102,117),(560,590,102,117),(1100,1130,102,117),(1290,1322,102,117),(945,975,102,117)],-4.38,-.86,over=.33,lift=8.36-7.38,shift=-960.,courses=4); return W
def shutter(M,W,m,hx,side,off=.050,rise=.19,thick=.035,zone=None):
    """a shutter laid back against the wall: thick, off the wall at its hinge (hx, px) and further off at its free edge"""
    p=max(polys(m,1.2),key=lambda q:q.area); f=lambda x,y:off+np.maximum(side*(x-(W.x0+hx/W.d)),0)*rise; solid(M,W,p,f,lambda x,y:f(x,y)-thick,rearface=True,back=.12); cast(W,m,.075,zone,k=.55,dx=.10,dy=.55,soft=.30)
def big(m,tol=1.,grow=0): p=polys(cv2.morphologyEx(u8(m),cv2.MORPH_CLOSE,disc(3))>0,tol,120); p=max(p,key=lambda q:q.area); p=Polygon(p.exterior); return p.buffer(grow,join_style='mitre') if grow else p
def boards(W,box,deep,n=2):
    """a plank seen from above: the paint of its front edge, board by board"""
    x0,y0,x1,y1=box; f=W.img[y0:y1,x0:x1]; h=max(6,int(deep*W.d)); o=np.zeros((h,f.shape[1],3),np.float32); w=h/n
    for i in range(n):
        a,b=int(i*w),int((i+1)*w); g=np.roll(f,i*137,1); g=np.concatenate([g,g[::-1]],0); o[a:b]=g[np.arange(b-a)%len(g)]*(1.06 if i%2 else 1.); o[a:a+1]*=.45
    return o
def lilac(M):
    W=wall('lilac'); h,w=W.h,W.w; yy,xx=np.mgrid[0:h,0:w]; im=W.img; K=lambda n:mask('lilac',n)
    cl=K('c1')|K('c2')|K('c3')|K('c4')|K('c5')|K('c6'); shut=cv2.dilate(u8(K('shl2')|K('shr2')|K('shl3')|K('shr3')),disc(7))>0
    path=np.array([(28,507),(85,513),(155,523),(245,541),(340,549),(447,556),(510,558),(637,555),(750,549),(840,535),(960,509),(1046,491)],float); line=np.zeros((h,w),np.uint8); cv2.polylines(line,[path.round().astype(np.int32)],False,1,11); L=labs(im)[0]; rope=(line>0)&(L<92); pegs=np.zeros((h,w),bool)
    for b in((143,500,168,534),(233,516,257,550),(329,530,350,562),(437,536,459,569),(500,540,520,572),(628,535,649,568),(829,514,849,550),(1020,488,1053,531)): pegs[b[1]:b[3],b[0]:b[2]]|=L[b[1]:b[3],b[0]:b[2]]<112
    rope=cv2.morphologyEx(u8((rope|pegs)&~cl),cv2.MORPH_CLOSE,disc(2))>0; hook=K('hook')
    solid_=cl|rope|hook|K('bench')|K('bowl')
    yel=lambda r,least=20:sift((labs(im)[2]>24)&r,least,200); r1=(yy>790)&(yy<1085)&(xx<585)&~K('bowl'); bush=foliage(im,r1,amax=6,hole=200)|yel(r1); r2=(yy>300)&(yy<945)&(xx>876)&(xx<1342)&~cl&~((xx>1286)&(yy<520))&~((xx<1040)&(yy>748)); crown=foliage(im,r2,amax=6,hole=200)|yel(r2); r3=(yy<1195)&(((xx>425)&(xx<640)&(yy>1068))|((xx>805)&(xx<940)&(yy>1146))|((xx>950)&(xx<1212)&(yy>1050)))&~K('bowl')&~K('trunk'); low=foliage(im,r3,amax=6,hole=80)|yel(r3); r4=(yy>1140)&(xx>1290)&~K('bench')&~((xx>1545)&(xx<1590)); grass=foliage(im,r4,amax=5,hole=30,least=30)
    trunk=K('trunk')|((yy>1150)&(yy<1181)&(xx>1086)&(xx<1140)&(L<150)); off=solid_|bush|crown|low|trunk|shut|rope|(yy>484)&(yy<536)&(xx>1012)&(xx<1058)|(yy>1036)&(yy<1190)&(xx>1246)&(xx<1296)|(yy>1036)&(yy<1190)&(xx>1540)&(xx<1588)
    ob=(yy<118)|(yy>1183); 
    for n in('l1','s1','l2','s2','l3','s3','l4','s4','l5','s5'): ob|=K(n)
    for b in((100,186,238,295),(655,230,776,460),(1355,234,1478,484),(853,826,1024,1014),(1348,766,1500,888)): ob|=(xx>b[0])&(xx<b[2])&(yy>b[1])&(yy<b[3])
    W.clean=kept('lilac',lambda:plain(im,off,ob,seed=5)[0])
    # windows
    for n,d_ in(('l1',.05),('s1',.13),('l2',.06),('s2',.15),('l3',.06),('s3',.15),('l4',.06),('s4',.14)): solid(M,W,big(K(n)),d_)
    recess(M,W,quad((107,189),(232,189),(232,291),(107,291)),quad((138,200),(231,199),(231,291),(140,291)),.18,wall=W.clean); recess(M,W,quad((656,231),(773,231),(772,459),(655,459)),quad((690,241),(772,241),(771,458),(688,458)),.19,wall=W.clean)
    recess(M,W,quad((1360,236),(1473,236),(1473,481),(1360,481)),quad((1370,250),(1457,250),(1457,479),(1370,479)),.16,wall=W.clean); recess(M,W,quad((859,829),(1017,829),(1017,1012),(856,1012)),quad((895,834),(1016,834),(1016,1010),(892,1010)),.20,wall=W.clean)
    for m,x,sd in((K('shl2'),656,-1),(K('shr2'),771,1),(K('shl3'),1360,-1),(K('shr3'),1473,1)): shutter(M,W,m,x,sd,zone=shut)
    # the small barred one: stones round it, iron before the dark
    solid(M,W,big(K('l5')),.055); solid(M,W,big(K('s5')),.12); solid(M,W,rect(1349,768,1375.5,884.5),.045); solid(M,W,rect(1472.5,768,1498,884.5),.045); br=[rect(1405.2,769,1410,884),rect(1439.2,769,1444,884),rect(1376,804,1472,808.8),rect(1376,846,1472,850.8)]; bm=np.zeros((h,w),bool)
    for b in br: bm|=inside(b,h,w,2.)
    pn=cv2.inpaint(np.clip(im[760:895,1366:1482],0,255).astype(np.uint8),u8(bm[760:895,1366:1482]),4,cv2.INPAINT_TELEA); q=im.copy(); q[760:895,1366:1482]=pn; o=quad((1375.5,768.5),(1472.5,768.5),(1472.5,884),(1375.5,884)); recess(M,W,o,o,.17,.045,img=q,wall=im)
    for i,b in enumerate(br): solid(M,W,b,-.030-.018*(i>1),-.052-.018*(i>1),back=.1)
    for rg in((yy>150)&(yy<285)&(xx>990)&(xx<1180),(yy>380)&(yy<500)&(xx>295)&(xx<465),(yy>595)&(yy<735)&(xx>1555)): patch(M,W,bricks(W.clean,rg,amin=20,close=6)[0],.020)
    stones=P((560,1002),(600,1004),(636,972),(680,968),(700,985),(712,1005),(726,1010),(724,1026),(690,1046),(724,1056),(740,1040),(770,1012),(800,1014),(830,1032),(848,1044),(846,1076),(832,1098),(834,1130),(800,1168),(780,1172),(730,1174),(630,1150),(648,1106),(620,1090),(616,1056),(560,1040),(538,1030)); patch(M,W,stones,.018); patch(M,W,P((690,966),(700,945),(726,930),(766,926),(790,932),(794,950),(812,956),(806,970),(782,970),(766,976),(742,984),(724,1002),(712,1000)),.018)
    # the washing: a line between an iron arm and the tree, cloths that hang free
    cloth(M,W,rope,.305,wave=.0,step=22,stir=.008,seed=2); solid(M,W,big(hook,.8),.315,.290,rearface=True); boxed(M,W,W.x0+58/W.d,W.x0+74/W.d,W.y1-527/W.d,W.y1-511/W.d,0,.30,(56,512,76,528))
    for i,n in enumerate(('c1','c2','c3','c4','c5','c6')): cloth(M,W,K(n),.285+.025*(i%2),wave=.032,seed=11+i,stir=.030); cast(W,K(n),.30,cv2.dilate(u8(cl),disc(8))>0,k=.40,dx=.12,dy=.22,soft=.16)
    # the tree, the great bowl and what grows in it, the bench
    t_=trunk&(yy>752); tube(M,W,t_&(xx>1085)&(xx<1165),centre=.19,step=9,smooth=1.6)
    for q in([(1112,768,17,.19),(1106,742,13,.20),(1088,722,8,.23),(1060,701,6,.27),(1046,692,5,.30)],[(1114,768,16,.19),(1112,735,11,.18),(1110,700,9,.17),(1106,676,8,.16)],[(1118,766,14,.19),(1126,738,8,.23),(1144,718,7,.28),(1166,697,5,.33)],[(1148,882,8,.19),(1160,868,6,.22),(1172,850,5,.26),(1181,825,4,.30)],[(1118,968,9,.19),(1134,948,7,.22),(1154,930,5,.25)]): limb(M,W,q,mask=trunk,n=7)
    leaves(M,W,crown,.10,.50,size=34,seed=21,under=.46,stir=.016,rest=.03); leaves(M,W,bush,.10,.40,size=36,seed=22,under=.46,stir=.012,rest=.02); leaves(M,W,low,.02,.20,size=26,seed=23,under=.46,stir=.006); leaves(M,W,grass,.01,.07,size=16,seed=24,under=0,stir=.003)
    tube(M,W,cv2.morphologyEx(u8(K('bowl')),cv2.MORPH_CLOSE,disc(4))>0,.0,1.,.33,step=8,n=15)
    X=lambda x:W.x0+x/W.d; Y=lambda y:W.y1-y/W.d; boxed(M,W,X(1216.5),X(1614),Y(1073),Y(1040),.05,.35,(1217,1044,1613,1073),boards(W,(1220,1046,1610,1070),.30),under=boards(W,(1220,1046,1610,1070),.30))
    for d0,tn in((.315,1.),(.075,.62)):
        for q in(P((1254,1072),(1292,1072),(1295,1186),(1249,1186)),P((1547,1070),(1580,1070),(1583,1185),(1552,1185)),P((1326,1073),(1344,1073),(1289,1147),(1284,1130)),P((1506,1070),(1524,1070),(1552,1106),(1552,1122))): solid(M,W,q,d0,d0-.045,tone=tn,rearface=True)
    cast(W,bush|crown,.10,cv2.dilate(u8(bush|crown|trunk|low),disc(9))>0,k=.30); cast(W,K('bench')&(yy<1076),.20,None,k=.30,dx=.1,dy=.35,soft=.25)
    panel(M,W,Box(0,(W.y1-7.16)*W.d,w,h)); ln=wave(im,42,88); eave(M,W,im,ln,32,(90,105),[(500,530,102,117),(560,590,102,117),(945,975,102,117),(1100,1130,102,117),(1290,1322,102,117)]+[(a,a+30,102,117) for a in(120,250,380,690,820,1440,1570)],-12.97,-4.10+.02,over=.36,eye=SOUND,courses=5); return W
def second(M):
    W=wall('second'); h,w=W.h,W.w; yy,xx=np.mgrid[0:h,0:w]; im=W.img; K=lambda n:mask('second',n)
    shut=cv2.dilate(u8(K('shl1')|K('shr1')|K('shl2')|K('shr2')),disc(7))>0; bx=K('box1')|K('box2')
    f1=foliage(im,(yy>370)&(yy<472)&(xx>775)&(xx<1170)&~K('box1'),pale(im,(yy>370)&(yy<450)&(xx>835)&(xx<1160),lmin=150,yolk=80,least=20),amax=8,hole=160); f2=foliage(im,(yy>572)&(yy<1062)&(xx>455)&(xx<1424)&~K('box2')&~(((xx-1108)/262.)**2+((yy-1118)/186.)**2<1),amax=9,lmax=205,hole=260); f3=foliage(im,(yy>150)&(yy<480)&(xx<112),amax=8,hole=60); gr=foliage(im,(yy>1440)&(((xx<200)&(xx>40))|((xx>640)&(xx<800))),amax=5,least=30)
    off=shut|bx|f1|f2|f3|gr|K('h1')|K('h2')|K('h3')|K('pipe'); ob=(yy<104)
    for n in('l1','s1','l2','l3','s3'): ob|=K(n)
    for b in((378,150,542,414),(940,150,1110,442),(180,848,428,1120)): ob|=(xx>b[0])&(xx<b[2])&(yy>b[1])&(yy<b[3])
    st=cv2.morphologyEx(u8(K('arch')|K('jl')|K('jr')&(xx<1392)),cv2.MORPH_CLOSE,disc(6))>0; ob|=st|(xx>925)&(xx<1290)&(yy>1000); W.clean=kept('second',lambda:plain(im,off,ob,seed=7)[0])
    for n,d_ in(('l1',.06),('s1',.15),('l2',.06),('l3',.06),('s3',.15)): solid(M,W,big(K(n)),d_)
    recess(M,W,quad((383,155),(538,155),(538,411),(382,411)),quad((384,167),(537,167),(537,410),(383,410)),.17,wall=W.clean); recess(M,W,quad((946,156),(1104,156),(1104,440),(946,440)),quad((947,168),(1103,168),(1103,440),(947,440)),.17,wall=W.clean); recess(M,W,quad((183,851),(425,851),(420,1117),(183,1117)),quad((243,858),(422,858),(411,1115),(240,1115)),.22,wall=W.clean)
    for m,x,sd in((K('shl1'),383,-1),(K('shr1'),537,1),(K('shl2'),946,-1),(K('shr2'),1104,1)): shutter(M,W,m,x,sd,zone=shut)
    so=Polygon(max(polys(st,1.2,500),key=lambda q:q.area).exterior); op=arch(935,1282,1515,1100,106,16); solid(M,W,so.difference(Polygon(op).buffer(0)),.05); recess(M,W,op,arch(1012,1281,1515,1092,84,16),.30,.05); solid(M,W,big(K('handle')),-.22,-.30); patch(M,W,[q for q in bricks(W.clean,(yy>1210)&(yy<1465)&(xx>180)&(xx<715),amin=17,close=7,least=900)[0]],.020); X=lambda x:W.x0+x/W.d; Y=lambda y:W.y1-y/W.d; boxed(M,W,X(918),X(1290),1.42,Y(1514),0,.09,(922,1515,1288,1525))
    solid(M,W,big(K('box1')),.27,0); solid(M,W,big(K('box2')),.27,0); solid(M,W,big(K('h1')),.16,.145,rearface=True); solid(M,W,big(K('h2')),.16,.145,rearface=True); solid(M,W,big(K('h3')),.16,.145,rearface=True)
    leaves(M,W,f1,.05,.33,size=28,seed=31,under=.46,stir=.008,rest=.02); leaves(M,W,f2,.06,.45,size=38,seed=32,under=.46,stir=.012,rest=.02); leaves(M,W,f3,.02,.12,size=30,seed=33,under=.46,stir=.004,hold=(lambda x,y:ss(-20.40,-20.55,x),.01)); leaves(M,W,gr,.01,.08,size=22,seed=34,under=0)
    p=K('pipe'); tube(M,W,p&(yy>470)&(xx>1410),centre=.085,step=14,smooth=1.); limb(M,W,[(1386,382,14,.10),(1390,408,12,.10),(1404,430,12,.10),(1424,443,13,.10),(1435,462,14,.09),(1437,480,14,.085)],mask=p)
    cast(W,f2|f1|bx,.13,cv2.dilate(u8(f2|f1|f3|bx),disc(9))>0,k=.32)
    panel(M,W,Box(0,(W.y1-8.96)*W.d,w,h)); ln=wave(im,12,47); eave(M,W,im,ln,2,(50,71),[(a,b,73,100) for a,b in((34,70),(192,228),(304,332),(430,452),(618,650),(768,794),(886,912),(952,974),(1152,1180),(1280,1306),(1398,1426))],-20.9,-12.59,over=.36,eye=SOUND,lift=.07,ends=(True,False),courses=5,trim=(0.,1.)); return W
def gable(M):
    """the side of the second house over the lilac roof, as the Sound painting shows it: its small window in the sun, its eave round the corner, the hip"""
    from view import Eye
    E=Eye('sound'); S=cv2.imread(R+'out/sound.png').astype(np.float32); d=230.; W=Wall('gable',np.zeros((int(2.45*d),int(5.7*d),3),np.float32),d,.30,9.35,(-12.95,0,0),U=(0,0,1),V=(0,1,0),N=(1,0,0)); yy,xx=np.mgrid[0:W.h,0:W.w]; q=E.at(W.world(np.stack([xx+.5,yy+.5],-1).reshape(-1,2).astype(float),0.)).reshape(W.h,W.w,3); a=cv2.remap(S,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_CUBIC).clip(0,255); z,y=W.x0+(xx+.5)/d,W.y1-(yy+.5)/d
    ok=(z>.335)&(z<3.6)&(y>np.interp(z,[.3,.87,2.0,2.9,3.4,3.87],[7.62,7.95,8.56,9.02,9.18,9.4]))&(y<np.interp(z,[.3,1.3,4.],[8.93,8.98,9.02])); near=ok&~((z>.88)&(z<1.42)&(y>8.10)&(y<8.84)); t=cv2.imread(R+'relief/clean_second.png').astype(np.float32)[446:784,20:560]; t=cv2.resize(t,None,fx=d/190.7,fy=d/190.7,interpolation=cv2.INTER_CUBIC); iy=np.abs((np.arange(W.h)+t.shape[0])%(2*t.shape[0])-t.shape[0]).clip(0,t.shape[0]-1); ix=np.abs((np.arange(W.w)+t.shape[1])%(2*t.shape[1])-t.shape[1]).clip(0,t.shape[1]-1); t=t[np.ix_(iy,ix)]; low=alongrows(a,near); low=G(low,9.); k=np.clip(G(cv2.erode(u8(ok),disc(4)).astype(np.float32),3.),0,1)[...,None]; W.img=(a*k+(low+(t-G(t,14.))*1.1)*(1-k)).clip(0,255); W.clean=W.img.copy()
    P_=lambda z_,y_:((z_-W.x0)*d,(W.y1-y_)*d); recess(M,W,quad(P_(.972,8.755),P_(1.362,8.784),P_(1.348,8.232),P_(.980,8.226)),quad(P_(.990,8.690),P_(1.236,8.690),P_(1.224,8.232),P_(.990,8.226)),.20); solid(M,W,Polygon([P_(.912,8.222),P_(1.378,8.250),P_(1.340,8.140),P_(.925,8.126)]),.13); panel(M,W,Box(0,(9.35-9.0)*d,W.w,W.h))
    L=wall('second'); GY=(4+(9.40-71/190.7-4)*(7.7-.36)/7.7+.07)-(9.40-71/190.7); L.name='gable'; L.O=np.array([-12.95,0,0]); L.U=np.array([0,0,1.]); L.N=np.array([1.,0,0]); im=L.img; ln=wave(im,12,47); eave(M,L,im,ln,2,(50,71),[(a_,b_,73,100) for a_,b_ in((34,70),(192,228),(304,332),(430,452),(618,650),(768,794),(886,912),(952,974),(1152,1180))],-.06,6.3,over=.36,shift=140.,lift=GY,ends=(False,True),tone=1.06,courses=5,trim=(1.,0.))
    lip=L.y1-float(np.median(ln))/L.d+GY; tl=cv2.imread(R+'relief/front_lilac.png').astype(np.float32)[34:62,300:620]                       # the hip: a row of tiles laid over the edge where the two slopes meet
    for i in range(10):
        c0=np.array([-12.95+.35,lip+.035,.30-.35])+np.array([-1,.42,1.])*(.165*i); c1=c0+np.array([-1,.42,1.])*.21; ax=(c1-c0)/np.linalg.norm(c1-c0); sd=np.array([.7071,0,.7071]); up=np.cross(ax,sd); up=up*np.sign(up[1]); ph=np.linspace(-.1,np.pi+.1,8); ring=lambda c_,r_,l_:c_+(r_*np.cos(ph))[:,None]*sd+(r_*.9*np.sin(ph)+l_)[:,None]*up; V=np.r_[ring(c0,.108,.014),ring(c1,.100,.0)]; pc=tl[:,(i*31)%200:(i*31)%200+110]*(1.03 if i%2 else .95); it=M.item(pc); u=np.linspace(2,108,8); Q=np.r_[np.c_[u,np.full(8,26.)],np.c_[u,np.full(8,2.)]]; M.add(L,0,V,it,Q,[k_ for j in range(7) for k_ in((j,j+1,8+j+1),(j,8+j+1,8+j))])
        r_=ring(c0,.108,.014); r2=ring(c0,.090,.010); M.add(L,0,np.r_[r_,r2],M.item(pc[:8]*1.12),np.r_[np.c_[u,np.full(8,1.)],np.c_[u,np.full(8,6.)]],[k_ for j in range(7) for k_ in((j,j+1,8+j+1),(j,8+j+1,8+j))]); M.add(L,0,np.r_[c0[None]+up*.02,r2],M.item(pc*.30),np.r_[[[55,14]],Q[:8]],[(0,j+1,j+2) for j in range(7)])
    return W
def beyond(M):
    """the roofs further down the lane: the lilac house's own eave, in their places"""
    L=wall('lilac'); L.name='further'; ln=wave(L.img,42,88)
    for x0,x1,lift,sh,e,r in((-31.45,-20.62,.54,1500.,(True,False),1.),(-40.35,-30.90,-.40,5200.,(True,True),.5),(-50.30,-35.90,.60,7300.,(True,True),.5)): eave(M,L,L.img,ln,32,(90,105),[],x0,x1,over=.36,lift=lift,shift=sh,ends=e,res=r,courses=3)
TILE_F=[-1.29,-1.04,-.77,-.52,-.27,0.,.27,.52,.76,1.01,1.26,1.52,1.76,2.01,2.25,2.49,2.74,2.98,3.22,3.46,3.68,3.90,4.14]; TILE_S=[-.19,.07,.34,.61,.88,1.18,1.47,1.77,2.08,2.38,2.68,2.97,3.24,3.52,3.82,4.13,4.44,4.76]; RAFT_F=[-1.10,-.42,.29,.96,1.61,2.23,2.87,3.49]; RAFT_S=[.52,1.33,2.18,3.05,3.98,4.92]
def tall(M):
    """the house over the street: its upper front and the side that looks along the square, laid out by the Sound painting's own eye; its deep eave as that painting has it, timber for timber, tile for tile"""
    from view import Eye
    from pagewall import onto
    E=Eye('sound'); S=cv2.imread(R+'out/sound.png').astype(np.float32); d=230.; Z=F['tall']['z']; top=11.41
    def pane(x0,x1,y0,y1,O,U,N,name): w_,h_=int(round((x1-x0)*d)),int(round((y1-y0)*d)); W=Wall(name,np.zeros((h_,w_,3),np.float32),d,x0,y1,O,U=U,N=N); yy,xx=np.mgrid[0:h_,0:w_]; q=E.at(W.world(np.stack([xx+.5,yy+.5],-1).reshape(-1,2),0.)).reshape(h_,w_,3); return W,cv2.remap(S,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).clip(0,255)
    A,a=pane(-.91,3.70,6.5,top+.01,(0,0,Z),(1,0,0),(0,0,-1),'tall'); B,b=pane(Z,5.0,6.5,top+.01,(3.70,0,0),(0,0,1),(1,0,0),'tallside'); pa,_=onto(A,[2184]); pb,_=onto(B,[2182]); yy,xx=np.mgrid[0:A.h,0:A.w]; Xa,Ya=A.x0+(xx+.5)/d,A.y1-(yy+.5)/d; mp=lambda i,c:cv2.remap(i,((Xa+4.10)*190.7-.5).astype(np.float32),((8.93-Ya)*190.7-.5).astype(np.float32),c,borderMode=cv2.BORDER_REPLICATE); kr=ss(3.15,2.95,Xa)[...,None]; pa=mp(cv2.imread(R+'relief/front_corner.png').astype(np.float32),cv2.INTER_CUBIC)*kr+pa*(1-kr); k=ss(8.55,8.75,Ya)[...,None]; A.img=a*k+pa*(1-k); yb,xb=np.mgrid[0:B.h,0:B.w]; T_=cv2.imread(R+'relief/side_top.png').astype(np.float32); st=1488/4.94; zb,hb=B.x0+(xb+.5)/d,B.y1-(yb+.5)/d; tp=cv2.remap(cv2.GaussianBlur(T_,(0,0),.55),((zb-.06)*st-.5).astype(np.float32),((8.9-hb)*st-.5).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); kb=(ss(8.62,8.35,hb)*ss(1.0,1.3,zb))[...,None]; B.img=pb*(1-kb)+tp*kb
    # what grows over it from the pergola, and the beam the pergola hangs on; at its left edge the painting has bits of the next roof and sky: plain wall there, and leaves over it
    fl=np.zeros((A.h,A.w),bool)
    for n in NEXT+('f10','f11','f12','f13','f14','f15','f16','f17'): fl|=mp(u8(ROW(n))*255,cv2.INTER_LINEAR)>110
    odd=(xx<78)&(yy>176)&(yy<706); rg=((xx<250)&(yy>330)&(yy<660)|(yy>622)&(yy<906)&(xx<660)&~((yy<745)&(xx>505)))&~odd&~((yy<618)&(xx>200)); f=foliage(A.img,rg,fl,lmax=205,hole=240)|fl|inside(P((0,706),(120,700),(180,760),(300,770),(330,800),(470,806),(590,812),(655,836),(650,860),(655,906),(0,906)),A.h,A.w); beam=P((480,757),(700,753),(900,749.5),(1060,748),(1060,801),(880,801),(600,808),(480,808)); more=[P((868,800),(903,800),(944,838),(938,846),(922,854)),P((945,800),(983,800),(983,1000),(945,1000)),P((1036,800),(1060,800),(1060,1000),(1036,1000))]
    more=[q_.intersection(Box(0,0,A.w,(A.y1-STREET)*d)) for q_ in more]      # the beam's posts end where the street's own pergola and posts begin (y 7.61): below it they hung before the pergola
    ob=inside(beam,A.h,A.w,4)|inside(rect(228,176,484,630),A.h,A.w)|inside(rect(668,176,914,630),A.h,A.w)|(yy<30)|(yy>800)|(xx>820)&(yy>90)&(yy<760)
    for q_ in more: ob|=inside(q_,A.h,A.w,4)
    A.clean=kept('tall',lambda:plain(A.img,f|odd,ob,seed=9)[0]); A.img=np.where((cv2.dilate(u8(odd),disc(3))>0)[...,None],A.clean,A.img)
    solid(M,A,beam,.115,back=.15); [solid(M,A,q_,.085,back=.15) for q_ in more]; hold=lambda x,y:ss(7.98,7.66,y); La=cells(A.img,f,36,17,whole=fl); climb=lambda x,y:x<.35 and y>8.62; leaves(M,A,f,.05,.30,size=36,seed=17,under=.46,stir=.010,whole=fl,label=La,hold=(hold,.062),pick=lambda x,y:(y>=8.42 or(x>.10 and y>7.60)) and not climb(x,y),umask=(yy>716)&(yy<840)); leaves(M,A,f,.015,.075,size=36,seed=19,under=0,stir=.004,tilt=.14,whole=fl,label=La,pick=climb)
    L_=La[0]; ar=np.bincount(L_.ravel()); lum=nd.mean(A.img@np.float32([.114,.587,.299]),L_,np.arange(len(ar))); cx,cy=nd.mean(xx,L_,np.arange(len(ar))),nd.mean(yy,L_,np.arange(len(ar))); fw=set(np.unique(L_[fl])); good=[i for i in range(1,len(ar)) if 300<ar[i]<1700 and i not in fw and lum[i]>70 and 95<cx[i]<470 and cy[i]<790]; print('leaves to take from',len(good)); rn=np.random.default_rng(21)
    way=lambda t:np.array([np.interp(t,[0,.35,.7,1],[58,44,66,128]),np.interp(t,[0,.35,.7,1],[716,600,500,430])]); pl=[(*(way(t)+rn.normal(0,[9,5])),.018+.030*(1-t)+.030*rn.random(),0,.60+.26*(1-t)*rn.random()+.08) for t in np.linspace(0,1,34)]+[(rn.uniform(26,110),rn.uniform(676,742),.10+.16*rn.random(),0,.95) for _ in range(20)]+[(rn.uniform(18,60),rn.uniform(672,726),.26+.10*rn.random(),0,.9) for _ in range(12)]; pl=[(max(q[0],24*q[4]+6),*q[1:]) for q in pl]; strew(M,A,L_,good,pl,seed=18,stir=.006,turn=45,tilt=.14); strew(M,A,L_,[int(L_[808,80])],[(56,704,.34,0,.80)],seed=19,stir=.010,turn=60)
    vine=(f|fl)&(yy<644)&(xx<290); cast(A,(f|fl)&~vine,.10,cv2.dilate(u8(f|odd),disc(9))>0,k=.24); cast(A,vine,.035,cv2.dilate(u8(f|odd),disc(9))>0,k=.22)
    # the eave: what the painter shows of each face goes on that face
    box=lambda p,q:[np.array([(p,q)[i][0],(p,q)[j][1],(p,q)[k][2]]) for i in(0,1) for j in(0,1) for k in(0,1)]; raf=[]
    for c in RAFT_F: raf.append(((c-.045,top-.09,Z-.46),(c+.045,top,Z)))
    for c in RAFT_S: raf.append(((3.70,top-.09,c-.045),(3.70+.52,top,c+.045)))
    wood=np.zeros(S.shape[:2],np.uint8); di=np.array([1,0,-1.])/np.sqrt(2); si=np.array([1,0,1.])/np.sqrt(2); C0=np.array([3.70,0,Z]); hip=[C0+di*r+si*t+[0,y,0] for r in(-.02,.68) for t in(-.055,.055) for y in(top-.10,top)]
    for pts in [box(*r) for r in raf]+[hip]: q=E.at(np.array(pts))[:,:2].astype(np.float32); cv2.fillConvexPoly(wood,cv2.convexHull(q).round().astype(np.int32),1)
    timber=(S[...,2]-S[...,0]>16)&(S[...,2]<196); timber=cv2.erode(u8(timber),disc(2))>0; clear=(cv2.dilate(wood,disc(5))==0)&timber; fasc=(cv2.dilate(wood,disc(1))==0)&timber; o=.57; ZE=4.97; xe,ze=3.70+o,Z-o; XL=-1.36; sh=lambda A_,**k:shot(M,A,A_,E,S,d,**k); under=sh([(XL,top,ze),(xe,top,ze),(3.70,top,Z),(XL,top,Z)],keep=clear,rows=True); sh([(xe,top,ZE),(xe,top,ze),(3.70,top,Z),(3.70,top,ZE)],keep=clear,rows=True)
    for (x0,y0,z0),(x1,y1,z1) in raf:
        if x1<3.8: sh([(x0,y1,z0),(x1,y1,z0),(x1,y0,z0),(x0,y0,z0)]); sh([(x0,y0,z0),(x1,y0,z0),(x1,y0,z1),(x0,y0,z1)]); c=sh([(x1,y1,z0),(x1,y1,z1),(x1,y0,z1),(x1,y0,z0)]); M.add(A,0,[(x0,y1,z0),(x0,y1,z1),(x0,y0,z1),(x0,y0,z0)],M.item(c*.85),quad((0,0),(c.shape[1],0),(c.shape[1],c.shape[0]),(0,c.shape[0])),[[0,1,2],[0,2,3]])
        else: sh([(x1,y1,z0),(x1,y1,z1),(x1,y0,z1),(x1,y0,z0)]); sh([(x0,y0,z0),(x1,y0,z0),(x1,y0,z1),(x0,y0,z1)]); c=sh([(x0,y1,z0),(x1,y1,z0),(x1,y0,z0),(x0,y0,z0)]); M.add(A,0,[(x0,y1,z1),(x1,y1,z1),(x1,y0,z1),(x0,y0,z1)],M.item(c*.85),quad((0,0),(c.shape[1],0),(c.shape[1],c.shape[0]),(0,c.shape[0])),[[0,1,2],[0,2,3]])
    H=lambda r,t,y:C0+di*r+si*t+np.array([0,y,0]); sh([H(.68,-.055,top),H(.68,.055,top),H(.68,.055,top-.10),H(.68,-.055,top-.10)]); sh([H(.68,-.055,top-.10),H(.68,.055,top-.10),H(0,.055,top-.10),H(0,-.055,top-.10)]); sh([H(.68,.055,top),H(0,.055,top),H(0,.055,top-.10),H(.68,.055,top-.10)]); sh([H(.68,-.055,top),H(0,-.055,top),H(0,-.055,top-.10),H(.68,-.055,top-.10)])
    fy0,fy1=top-.08,top+.005; sh([(XL,fy1,ze),(xe,fy1,ze),(xe,fy0,ze),(XL,fy0,ze)],keep=fasc,rows=True); sh([(xe,fy1,ze),(xe,fy1,ZE),(xe,fy0,ZE),(xe,fy0,ze)],keep=fasc,rows=True)
    for A_ in([(XL,fy0,ze),(xe,fy0,ze),(xe-.03,fy0,ze+.03),(XL,fy0,ze+.03)],[(xe,fy0,ZE),(xe,fy0,ze),(xe-.03,fy0,ze+.03),(xe-.03,fy0,ZE)]): sh(A_,tone=.6,keep=fasc,rows=True)
    def tile(c,U,N,pit,R_=.128,L=.46,big_=1.,flat=.82):
        """a rolled tile that lies on the board: its rim, the hollow under it, its back up the slope"""
        U,N=np.array(U,float),np.array(N,float); R_=R_*big_; r=R_*.76; Y=np.array([0,1.,0]); c=np.array(c,float); n=9; ph=np.linspace(np.pi,0,n); ring=lambda q,off:c+(q*np.cos(ph))[:,None]*U+(q*flat*np.sin(ph))[:,None]*Y+off*N; w_,h_=int(2.3*R_*300),int(1.2*R_*300); u,v=np.meshgrid((np.arange(w_)+.5)/w_*2.3*R_-1.15*R_,1.15*R_-(np.arange(h_)+.5)/h_*1.2*R_); X=c+u[...,None]*U+v[...,None]*flat*Y; q=E.at(X); pic=cv2.remap(S,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); rr=np.hypot(u,v); red=pic[...,2]-pic[...,0]; ok=(rr<R_*1.05)&(red>92)&(pic[...,2]>165); pic=bleed(pic,ok) if ok.sum()>30 else np.full_like(pic,(48,95,190)); it=M.item(pic); uv=lambda P:np.stack([((P-c)@U+1.15*R_)/(2.3*R_)*w_,(1.15*R_-(P-c)[:,1]/flat)/(1.2*R_)*h_],-1); st=lambda a,b:np.r_[np.c_[np.arange(a,a+n-1),np.arange(a+1,a+n),np.arange(b+1,b+n)],np.c_[np.arange(a,a+n-1),np.arange(b+1,b+n),np.arange(b,b+n-1)]]
        a_,b_=ring(R_,0.),ring(r,0.); M.add(A,0,np.r_[a_,b_],it,np.r_[uv(a_+0),uv(b_)],st(0,n)); back=ring(R_,-L)+[0,L*.36,0]; ua=uv(c+(ring(R_*.93,0.)-c)); M.add(A,0,np.r_[a_,back],it,np.r_[ua,ua],st(0,n)); rim=np.clip((rr-r)/(R_-r),0,1); M.items[it]=(np.dstack([np.clip(pic*(1-.72*ss(.80,1.,rim))[...,None]*(1-.35*ss(.18,0.,rim))[...,None]+.5,0,255).astype(np.uint8),np.full(pic.shape[:2],255,np.uint8)]),(1.,1.)); dk=M.item(np.clip(pic*.34+[14,18,30],0,255)); hol=ring(r,-.07); M.add(A,0,np.r_[b_,hol],dk,np.r_[uv(b_),uv(b_)],st(0,n)); M.add(A,0,np.r_[c[None]-.07*N,hol],dk,np.r_[uv(c[None]),uv(ring(r*.9,0.))],[(0,i+1,i+2) for i in range(n-1)])
    yo=11.50-.105
    for c in TILE_F: tile((c,yo,Z-.64),(1,0,0),(0,0,-1),.247)
    for c in TILE_S: tile((3.70+.67,yo,c),(0,0,1),(1,0,0),.30)
    tile((4.335,yo+.01,Z-.635),(.7071,0,.7071),(.7071,0,-.7071),.3,big_=1.22,L=.6)
    dkw=np.full((8,8,3),(34,42,66),np.float32); it=M.item(dkw)                 # behind and between them the bed they lie in, up to the slope
    for q in([(XL,top+.0,ze-.015),(xe+.03,top+.0,ze-.015),(xe+.03,yo+.085,ze+.02),(XL,yo+.085,ze+.02)],[(xe+.015,top,ZE),(xe+.015,top,ze-.03),(xe-.02,yo+.085,ze-.03),(xe-.02,yo+.085,ZE)]): M.add(A,0,q,it,quad((1,1),(7,1),(7,7),(1,7)),[[0,1,2],[0,2,3]])
    # windows: lintel and sill stand out, the shutters are shut and carry their irons
    up=lambda px,py,p:(lambda P:E.e+(P-E.e)*((Z-p-E.e[2])/(Z-E.e[2])))(A.world(quad((px,py)),0.)[0])
    def beam(l,t_,r,b,p):
        P0,P1=up(l,t_,p),up(r,b,p); x0,y1,x1,y0=P0[0],P0[1],P1[0],P1[1]; z0=Z-p; f=sh([(x0,y1,z0),(x1,y1,z0),(x1,y0,z0),(x0,y0,z0)]); e=sh([(x1,y1,z0),(x1,y1,Z),(x1,y0,Z),(x1,y0,z0)]); sh([(x0,y0,z0),(x1,y0,z0),(x1,y0,Z),(x0,y0,Z)]); h_,w_=e.shape[:2]; M.add(A,0,[(x0,y1,Z),(x0,y1,z0),(x0,y0,z0),(x0,y0,Z)],M.item(e[:,::-1]*.9),quad((0,0),(w_,0),(w_,h_),(0,h_)),[[0,1,2],[0,2,3]]); M.add(A,0,[(x0,y1,Z),(x1,y1,Z),(x1,y1,z0),(x0,y1,z0)],M.item(f[:12][::-1]*1.1),quad((0,0),(f.shape[1],0),(f.shape[1],12),(0,12)),[[0,1,2],[0,2,3]])
    for l,r,ll,lr,sl,sr,k_ in((257,453,239,466,236,467,0),(704,892,690,897,676,899,1)):
        solid(M,A,rect(l,244,r,583),.035,back=.1); beam(ll,191,lr,226,.095); beam(sl,582,sr,612,.095)
        for q in(((264,295,336,316),(377,297,456,320),(264,510,336,531),(378,509,455,531)) if k_==0 else ((704,298,780,317),(819,299,893,319),(705,506,775,526),(819,513,893,532))): solid(M,A,rect(*q),.062,.030,back=.1)
    # the bricks where the plaster is gone: at the corner they run round it
    z=np.zeros((A.h,A.w),bool); ra=(xx>820)&(yy>90)&(yy<745)|(xx>790)&(yy<100)&(yy>24)|(xx>780)&(yy>600)&(yy<745); B.clean=B.img.copy(); c_=.020*d; foot=(A.y1-STREET)*d; clipA=Box(0,0,A.w-c_,foot); clipB=Box(c_,0,B.w,foot)
    pa_=[q.intersection(clipA) for q in bricks(A.img,ra,amin=17,close=6,least=900,lmax=168)[0]]; yb,xb=np.mgrid[0:B.h,0:B.w]; pb_=[q.intersection(clipB) for q in bricks(B.img,(xb<200)&(yb>430)&(yb<1000)|(xb<125)&(yb>210)&(yb<345)|(xb>820)&(yb>120)&(yb<410)|(xb>720)&(yb>830),amin=17,close=7,least=700,lmax=200)[0]]
    f_=lambda ps:[g for q in ps for g in(q.geoms if hasattr(q,'geoms') else [q]) if g.area>200]
    patch(M,A,f_(pa_),.020,skip=lambda x,y:(x>A.w-c_-1.5)|(y>foot-1.5)); patch(M,B,f_(pb_),.020,skip=lambda x,y:(x<c_+1.5)|(y>foot-1.5)); panel(M,A,Box(0,0,A.w,A.h).difference(Box(-9,(A.y1-8.39)*d,(.10-A.x0)*d,A.h+9)).difference(Box((0-A.x0)*d,foot,A.w+9,A.h+9))); panel(M,B,Box(0,0,B.w,foot)); return A,B
def swell(M,W,m,off,step=6,img=None,res=1.,sort=.2):
    """a thing whose front is no plane: laid over a net of places that each stand their own way off the wall (off: of px)"""
    im=W.img if img is None else img
    for p in polys(m,1.,200):
        c,k,x0,y0=crop(W,p,img=im); h,w=k.shape; a=np.clip(G(k.astype(np.float32),.7)*1.15,0,1); a[[0,-1]]=0; a[:,[0,-1]]=0; gx=np.unique(np.r_[np.arange(0,w,step),w]); gy=np.unique(np.r_[np.arange(0,h,step),h]); X,Y=np.meshgrid(gx,gy); o=off(X+x0,Y+y0); n=len(gx); t=[]
        for i in range(len(gy)-1):
            for j in range(n-1):
                if k[gy[i]:gy[i+1],gx[j]:gx[j+1]].any(): q=i*n+j; t+=[(q,q+1,q+n+1),(q,q+n+1,q+n)]
        M.add(W,1,W.world(np.stack([X+x0,Y+y0],-1).reshape(-1,2).astype(float),o.reshape(-1)),M.item(c,a,res=res),np.stack([X,Y],-1).reshape(-1,2),t,sort=sort)
def side(M):
    """the same house along the square: its door under a small roof, a barred window, a shuttered one, a creeper (tools/relief/sidewall.py paints the wall). The corner itself is open: there the paper stall and its balcony stand (tools/street)"""
    from sidewall import SHIFT,SUR
    d=1488/4.94; W=Wall('side',cv2.imread(R+'relief/side_img.png').astype(np.float32),d,.06,STREET,(3.70,0,0),U=(0,0,1),N=(1,0,0)); W.clean=cv2.imread(R+'relief/side_clean.png').astype(np.float32); h,w=W.h,W.w; yy,xx=np.mgrid[0:h,0:w]; K=lambda n:cv2.imread(R+f'relief/masks/sided_{n}.png',0)>127; X=lambda x:W.x0+x/d; Y=lambda y:W.y1-y/d
    def r(n,x0,y0,x1,y1): a,b=SHIFT[n]; return x0+a,y0+b,x1+a,y1+b
    Q=lambda n,*b:(lambda q:quad((q[0],q[1]),(q[2],q[1]),(q[2],q[3]),(q[0],q[3])))(r(n,*b)); B=lambda n,*b:rect(*r(n,*b)); plank=lambda b,deep,n=2:boards(W,[int(k) for k in b],deep,n)
    # the door
    op=(356,1097,592,1768); solid(M,W,B('door',*SUR['door'][0]).union(B('door',*SUR['door'][1])).difference(B('door',*op)),.05); recess(M,W,Q('door',*op),Q('door',*op),.13,.05,wall=W.img); solid(M,W,big(K('plate')),-.115,-.13); b=r('door',300,1766,642,1791); boxed(M,W,X(b[0]),X(b[2]),Y(b[3]),Y(b[1]),-.13,.12,(b[0]+4,b[1]+2,b[2]-4,b[3]-2),(b[0]+4,b[1]+2,b[2]-4,b[1]+16)); b=r('door',298,1791,646,1847); boxed(M,W,X(b[0]),X(b[2]),1.40,Y(b[1]),0,.31,(b[0]+3,b[1]+3,b[2]-3,b[3]),(b[0]+6,b[1]+3,b[2]-6,b[1]+24))
    # its roof: two courses of rolled tiles on a board, two brackets
    dx=SHIFT['door'][0]; low=[(261,330),(329,396),(397,460),(480,544),(545,611),(612,679)]; upp=[(275,341),(343,401),(403,461),(480,536),(541,601),(603,667)]; tl=[(288,328),(350,394),(408,456),(484,532),(551,596),(612,650)]; bl=[(282,328),(340,398),(401,459),(482,537),(547,602),(610,662)]
    def lift(x,y):
        x=x-dx; o=np.full(x.shape,.0); ln=lambda a,b,t:a+(b-a)*t
        for (a0,a1),(b0,b1),y0,y1,s_ in[(p,q,952,1001,.030) for p,q in zip(tl,upp)]+[(p,q,983,1047,0.) for p,q in zip(bl,low)]:
            t=np.clip((y-y0)/(y1-y0),0,1); l_,r_=ln(a0,b0,t),ln(a1,b1,t); u=(x-(l_+r_)/2)/((r_-l_)/2); ed=y1-9*(1-np.clip(1-u*u,0,1))*0; k=(np.abs(u)<1)&(y>=y0-9)&(y<=ed); o=np.where(k,np.maximum(o,.052*np.sqrt(np.clip(1-u*u,0,1))+s_),o)
        return .05+.37*np.clip((y-952)/(1040-952),0,1)**1.05+o
    roof_=K('canopy'); swell(M,W,roof_,lift,5); b=r('door',277,1040,664,1059); un=plank((b[0]+6,b[1]+4,b[2]-6,b[3]-2),.34,3)*.62; boxed(M,W,X(b[0]),X(b[2]),Y(b[3]),Y(b[1])+.012,.0,.385,(b[0]+3,b[1]+2,b[2]-3,b[3]-1),under=un)
    for x_,xt in((dx+266,dx+291),(dx+674,dx+648)):                                              # its two ends: under the tiles the dark of the wood
        q=np.r_[W.world(quad((xt,957),(x_,1044)),0.),W.world(quad((x_,1044)),.40),W.world(quad((xt,957)),.05)]; c=np.full((40,60,3),(30,48,86),np.float32)*(1+.25*np.random.default_rng(int(x_)).normal(0,.25,(40,60,1))).astype(np.float32); M.add(W,0,q,M.item(c),quad((1,1),(1,39),(59,39),(9,1)),[[0,1,2],[0,2,3],[2,1,0],[3,2,0]])
    for n in('brl','brr'): p=big(K(n)); y0,y1=p.bounds[1],p.bounds[3]; f=lambda x,y,y0=y0,y1=y1:.075+.235*np.clip((Y(y1)-y)/(Y(y1)-Y(y0))*-1+0,0,1) if False else .075+.235*np.clip((y-Y(y1))/(Y(y0)-Y(y1)),0,1); solid(M,W,p,f,lambda x,y:np.maximum(f(x,y)-.085,0))
    # the barred window
    op=(979,1131,1160,1387); out=B('bars',*SUR['bars'][0]); solid(M,W,out.difference(B('bars',*op)),.045); solid(M,W,big(K('sill2')),.135); o=r('bars',*op); bars=[(k,1131,k+9,1387) for k in(1013,1064,1115)]; cross=[(979,k,1160,k+8) for k in(1187,1260,1330)]; bm=np.zeros((h,w),bool)
    for q in bars+cross: bm|=inside(B('bars',*q),h,w,3.)
    pp=K('pot')|K('plant'); off=(bm|(cv2.dilate(u8(pp),disc(4))>0))&inside(B('bars',*op),h,w); ys=slice(int(o[1])-6,int(o[3])+6); xs=slice(int(o[0])-6,int(o[2])+6); q_=W.img.copy(); q_[ys,xs]=cv2.inpaint(q_[ys,xs].clip(0,255).astype(np.uint8),u8(off[ys,xs]),5,cv2.INPAINT_TELEA); recess(M,W,Q('bars',*op),Q('bars',*op),.17,.045,img=q_,wall=W.img); iron=W.img.copy(); L=labs(iron)[0]; bl_=cv2.dilate(u8(pp),disc(3))>0; iron=np.where(bl_[...,None],np.float32([44,52,66]),iron)
    for i,q in enumerate(bars+cross): solid(M,W,B('bars',*q),-.030-.016*(i>2),-.052-.016*(i>2),img=iron,back=.1)
    tube(M,W,cv2.morphologyEx(u8(K('pot')),cv2.MORPH_CLOSE,disc(3))>0,centre=.055,flat=.62,step=6,n=9); leaves(M,W,K('plant'),-.02,.13,size=16,seed=51,under=.40,stir=.006,rest=.03)
    # the shuttered one: closed, its two leaves in the opening, the irons on them
    op=(313,211,512,574); solid(M,W,B('shut',*SUR['shut'][0]).difference(B('shut',*op)),.045); dk=W.img*.30; recess(M,W,Q('shut',*op),Q('shut',*op),.09,.045,img=dk,wall=W.img); solid(M,W,big(K('sill1')),.135)
    for n in('shl','shr'): solid(M,W,big(K(n)),.004,-.034,back=.12)
    for a,b_ in((302,398),(424,520)):
        for y0,y1 in((255,284),(494,522)): solid(M,W,B('shut',a,y0,b_,y1),.020,.002,back=.1)
    # bricks, the foot stones, what grows
    ob=lambda x,y:np.zeros_like(x,bool); clear=~inside(unary_union([B('door',*SUR['door'][0]).buffer(6),out.buffer(6),B('shut',*SUR['shut'][0]).buffer(6)]),h,w); ps=[q.difference(unary_union([B('door',*SUR['door'][0]),out,B('shut',*SUR['shut'][0]),big(K('sill2')),big(K('sill1'))]).buffer(1.5)) for q in bricks(W.clean,(xx>464)&(yy<1690),amin=17,close=7,least=700,lmax=200)[0]]; patch(M,W,[g for q in ps for g in(q.geoms if hasattr(q,'geoms') else [q]) if g.area>200],.020)
    fy=[1706]+list(1706+2.*np.sin(np.arange(1,31)*1.7)); foot=P(*[(464+i*(w-464)/30.,fy[i]) for i in range(31)],(w,h),(464,h)); dr=B('door',298,1095,646,1900); solid(M,W,[q for q in foot.difference(dr).geoms if q.area>30],.034,img=W.clean)
    v,fl,tr=K('vine'),K('flowers'),K('trunk'); tr=cv2.morphologyEx(u8(tr),cv2.MORPH_CLOSE,disc(7)); _,l_,s_,_=cv2.connectedComponentsWithStats(tr); tr=l_==1+np.argmax(s_[1:,4]); lum_=W.img@np.float32([.114,.587,.299]); L_=cells(W.img,v&~tr,36,43,whole=fl); lum=nd.mean(W.img@np.float32([.114,.587,.299]),L_[0],np.arange(L_[0].max()+1)); ar=np.bincount(L_[0].ravel()); cut=set(np.unique(L_[0][:,460:468]))|{0}; L0=np.where(np.isin(L_[0],list(cut))|(xx<464),0,L_[0]); vv=(v&~tr)&(L0>0); hold=lambda x,y:ss(1.72,1.62,x)*(y<4.4); st_=[]
    for y in range(1560,90,-64): c=(yy[:,464:540]>y-32)&(yy[:,464:540]<y+32)&v[:,464:540]&(lum_[:,464:540]<88); xs_=np.nonzero(c)[1]; st_.append((464+(np.median(xs_) if len(xs_)>12 else st_[-1][0]-464),y))
    st_=np.array(st_,float); st_[:,0]=nd.gaussian_filter1d(st_[:,0],.8,mode='nearest'); t_=np.linspace(0,1,len(st_)); limb(M,W,[(x,y,7.5-5.2*q,.045-.02*q) for (x,y),q in zip(st_,t_)],mask=tr,n=6)
    tube(M,W,tr,.02,1.,.05,step=9,n=7); leaves(M,W,vv,.03,.20,size=36,seed=43,under=.46,stir=.010,whole=fl,label=(L0,*L_[1:]),hold=(hold,.05))
    cx,cy=nd.mean(xx,L_[0],np.arange(len(ar))),nd.mean(yy,L_[0],np.arange(len(ar))); fw=set(np.unique(L_[0][fl])); good=[i for i in range(1,len(ar)) if 260<ar[i]<1500 and i not in cut and i not in fw and lum[i]>60 and cx[i]>474]; gf=[i for i in fw if i not in cut and 300<ar[i]<1500 and cx[i]>474]; rn=np.random.default_rng(44); pl=[(464+rn.uniform(-64,26),rn.uniform(110,980),.03+.09*rn.random(),0,rn.uniform(.72,1.)) for _ in range(46)]; strew(M,W,L_[0],good,pl,seed=45,stir=.008,turn=55); strew(M,W,L_[0],gf,[(464+rn.uniform(-50,10),q+rn.uniform(-26,26),.10+.05*rn.random(),0,.85) for q in(170,330,470,640,800,930)],seed=46,stir=.008,turn=40)
    leaves(M,W,K('weeds'),.04,.12,size=22,seed=47,under=.3,stir=.004)
    cast(W,v,.10,None,k=.26); cast(W,roof_,.30,None,k=.42,dx=.35,dy=.62,soft=.16); cast(W,K('sill1')|K('sill2'),.13,None,k=.42,dx=.1,dy=.5,soft=.22); s_=inside(unary_union([B('door',*SUR['door'][0]),out,B('shut',*SUR['shut'][0])]),h,w); cast(W,s_,.05,None,k=.34,dx=.5,dy=.4,soft=.35); cast(W,yy>1706,.03,None,k=.2,dx=0,dy=-.6,soft=.5)
    panel(M,W,Box(0,0,w,h).difference(Box(-9,-9,(1.25-W.x0)*d,(W.y1-4.32)*d)).difference(Box(-9,(W.y1-4.32)*d-1,(1.60-W.x0)*d,h+9)))
    # Near the Sound page the stall and its balcony stand on that painter's rays (MenuStreet.cs), and their back walls end half a metre short of the corner: behind them the same plaster goes on round it
    for z,y0,y1 in((1.37,4.30,8.30),(1.68,2.85,4.44)):
        i=np.abs(np.arange(int((W.y1-y1)*d),int((W.y1-y0)*d))); c=W.clean[i][:,int((z-W.x0)*d):int((z-W.x0+.95)*d)][:,::-1]*.93; panel(M,Wall('corner',c,d,3.70-c.shape[1]/d,y1,(0,0,z)))
    return W
if __name__=='__main__':
    import time; t=time.time(); M=Model(); [globals()[k](M) for k in(sys.argv[1:] or ('orange','lilac','second','gable','tall','beyond','side'))]; import pickle; pickle.dump((M.items,M.parts),open('/mnt/d/ochrebound-handoff/menu360/out/lane_model.pkl','wb')); print('built',round(time.time()-t,1),'s'); M.pack(4096); import relief_pieces as RP; write(M,lambda P,g:RP.light(P,(2197,2198,2201,2250,2184,2182,2181,2248,2249)),'relief'); print(round(time.time()-t,1),'s')
