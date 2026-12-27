# life.py : what may move in the painted world, and how far.
#   out/story.png     rgba. The Story painting with only the sky where the Titan stands (he is drawn from his own piece, so that he can
#                     breathe); its alpha is 1 where something stands before the sky: leaves, roofs, eaves. All open sky is 0.
#   out/sound.png     the Sound Folio painting without its painted birds (real ones fly there)
#   out/eyes.png      384 x 256: his lids shut (alpha: when, on the way down, the lid gets there), and his eyes turned down to the player
#   out/life_<v>.png  512 x 288 rgba: leaves that stir, water that runs, cloth that lifts, flames that flicker
#   out/drift.r8      6 x 256 x 256: how freely the clouds may drift in each direction (0 near every outline, and low over the hills)
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *; from dome import pushpull
st=lambda a,b,v:np.clip((v-a)/(b-a),0,1); ss=lambda t:t*t*(3-2*t); X0,Y0,CW,CH=1370,40,1888,1260; part=sys.argv[1:] or ['story','sound','eyes','masks','drift']; W4,H4=3840,2160
G=lambda a,s:cv2.GaussianBlur(a,(0,0),s); D=lambda m:cv2.distanceTransform(m.astype(np.uint8),cv2.DIST_L2,5)
def far4(v): L=View(v).layers(); return cv2.resize(L['far'].astype(np.uint8),(W4,H4),interpolation=cv2.INTER_NEAREST)>0
def birds(im,sky,box,most=70):                                              # small dark marks on open sky
    x0,y0,x1,y1=[int(q*k) for q,k in zip(box,(W4,H4,W4,H4))]; c=im[y0:y1,x0:x1]; g=cv2.cvtColor(c.astype(np.uint8),6).astype(np.float32); dark=((G(g,14)-g)>13)&sky[y0:y1,x0:x1]; dark=cv2.morphologyEx(dark.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5)))
    n,l,s,_=cv2.connectedComponentsWithStats(dark); m=np.zeros(im.shape[:2],bool); hit=0
    for i in range(1,n):
        if s[i,2]<=most and s[i,3]<=most and s[i,4]>=12 and g[l==i].min()<150: m[y0:y1,x0:x1]|=l==i; hit+=1
    return cv2.dilate(m.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(13,13)))>0,hit
def heal(im,m,grain=True):                                                  # the sky goes on under them, with the paper's own tooth
    f=pushpull(im,(~m).astype(np.float32)) if im.shape[0]*im.shape[1]<4e6 else im.copy()
    if grain: t=im-G(im,5); f=np.where(m[...,None],f+np.roll(t,(97,131),(0,1))*(~np.roll(m,(97,131),(0,1)))[...,None],im)
    return f
if 'story' in part:
    p4=cv2.imread(R+'up/story.png').astype(np.float32); T=cv2.imread(R+'out/titan_raw.png',-1).astype(np.float32); al=T[...,3]/255; tc=T[...,:3]; p=p4[Y0:Y0+CH,X0:X0+CW]
    s=cv2.SIFT_create(9000); gs=cv2.imread(R+'up/sky_t_x.png'); ka,da=s.detectAndCompute(cv2.cvtColor(p.astype(np.uint8),6),None); kb,db=s.detectAndCompute(cv2.cvtColor(gs,6),None); g=[x for x,y in cv2.BFMatcher().knnMatch(da,db,k=2) if x.distance<.75*y.distance]
    A,i=cv2.estimateAffinePartial2D(np.float32([kb[x.trainIdx].pt for x in g]),np.float32([ka[x.queryIdx].pt for x in g]),ransacReprojThreshold=4); gen=cv2.warpAffine(gs,A,(CW,CH),flags=cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); print('sky registered',A.round(3).tolist(),int(i.sum()))
    fa=far4('story')[Y0:Y0+CH,X0:X0+CW]; warm=G(p[...,2]-p[...,0],1.5); leaf=cv2.resize(cv2.imread(R+'cond/story_leaf.png',0),(W4,H4))[Y0:Y0+CH,X0:X0+CW]
    him=D(al<.02)<16; bd,n=birds(p4,cv2.erode(far4('story').astype(np.uint8),np.ones((9,9)))>0,(.40,.18,.70,.60)); bd=bd[Y0:Y0+CH,X0:X0+CW]; print('birds',n)
    solid0=(~fa)|(leaf>8)|(warm>38); solid0&=~(him&(D(leaf<9)>40)&fa&(D(fa)>30)); known=(D(~solid0)>9)&~him&~bd
    d=pushpull(p-gen,known.astype(np.float32)); S=np.where(known[...,None],p,gen+d); k=G(known.astype(np.float32),2.5)[...,None]; S=p*np.where(known[...,None],k,0)+(gen+d)*(1-np.where(known[...,None],k,0))
    # the mist about his chest lies thicker to one side: how much of him the painting shows, place by place, and then his own colour from it
    S[bd]=pushpull(S,(~bd).astype(np.float32))[bd]; vis=((D(~solid0)>5)&(al>.05)&~bd).astype(np.float32); q=al[...,None]*(tc-S); w=lambda a:G((a*vis[...,None]).sum(-1).astype(np.float32),26); F=w(q*(p-S))/np.maximum(w(q*q),1); ok=(G(vis,26)>.12)&(w(q*q)>60)
    F=G(pushpull(np.repeat(np.clip(F,.12,1)[...,None],3,2),ok.astype(np.float32))[...,0],18); F=1-(1-np.clip(F*1.02,0,1))*ss(st(560,760,np.arange(CH)))[:,None]; print('mist: he shows by',F[[700,800,900,1000,1100]][:,[150,400,900,1500]].round(2).tolist())
    al=al*F; own_=np.clip((p-(1-al[...,None])*S)/np.maximum(al,.2)[...,None],0,255); k=(G(((D(~solid0)>9)&~bd).astype(np.float32),3)*ss(st(.2,.4,al))*ss(st(560,640,np.arange(CH)))[:,None])[...,None]; tc=tc*(1-k)+own_*k; cv2.imwrite(R+'out/titan.png',np.clip(np.dstack([tc,al*255])+.5,0,255).astype(np.uint8))
    bg=tc*al[...,None]+S*(1-al[...,None]); e=G(np.abs(p-bg).max(-1),.8); rim=np.minimum(D(leaf<9),D(fa)); t=ss(st(5,26,rim)); him_=T[...,3]>8; own=(cv2.dilate(him_.astype(np.uint8),np.ones((11,11)))>0)&(cv2.dilate((~him_).astype(np.uint8),np.ones((11,11)))>0)&(np.arange(CH)[:,None]<900)     # far from any leaf or eave there is nothing before him; along his own outline a hair's breadth is his
    solid=ss(st(0,20,e-14-46*t-60*(own&(rim>4)&(warm<60)))); solid[rim>46]=0; solid[own&(rim>4)&(warm<60)]=0; solid[bd]=0
    deep=(D(~fa)>14)&(leaf<9); solid[deep]=1                                                              # well inside a house there is no doubt
    lone=cv2.connectedComponentsWithStats((solid>.4).astype(np.uint8)); keep=np.zeros(lone[0],bool); anchor=np.unique(lone[1][(~fa)|(leaf>128)]); keep[anchor]=True; keep[0]=True; solid*=keep[lone[1]]
    print('solid %.1f%%; he shows over %.1f%%'%(100*solid.mean(),100*(al*(1-solid)).mean()))
    c=p*solid[...,None]+S*(1-solid[...,None]); lf=cv2.resize(cv2.imread(R+'cond/story_leaf.png',0),(W4,H4)); open_=ss(st(1,5,D(far4('story')&(lf<9)))); land=np.ones((H4,W4),np.uint8); land[:Y0+CH]=0; SKY=[(2080,1383),(2094,1383),(2094,1406),(2117,1408),(2117,1357),(2109,1354),(2135,1325),(2136,1313),(2137,1325),(2164,1357),(2162,1360),(2162,1391),(2225,1384),(2224,1370),(2223,1368),(2232,1362),(2244,1369),(2243,1372),(2246,1398),(2280,1396),(2360,1398),(2360,1300),(2552,1300),(2552,1422),(2585,1438),(2585,1413),(2582,1411),(2590,1402),(2603,1411),(2600,1413),(2601,1442),(2616,1438),(2644,1443),(2641,1390),(2635,1387),(2646,1375),(2655,1345),(2664,1311),(2680,1345),(2692,1372),(2701,1387),(2697,1390),(2700,1424),(2720,1422),(2726,1411),(2748,1411),(2748,1404),(2751,1404),(2752,1412),(2768,1410),(2800,1400)]     # the roofs of the town past the gate; the pale hills over them are air
    land[Y0+CH:,2080:2801]=0; cv2.fillPoly(land,[np.int32(SKY+[(2800,H4),(2080,H4)])],1); open_*=1-G(land.astype(np.float32),.8); out=np.dstack([p4,255*(1-open_)]).astype(np.float32); edge=out[Y0:Y0+CH,X0:X0+CW,3].copy()/255; out[Y0:Y0+CH,X0:X0+CW,:3]=c; fr=np.minimum(np.minimum(np.arange(CW),np.arange(CW)[::-1])[None],np.minimum(np.arange(CH),np.arange(CH)[::-1])[:,None]); fr=ss(st(0,24,fr)); a=solid*fr+edge*(1-fr); out[Y0:Y0+CH,X0:X0+CW,3]=a*255
    cv2.imwrite(R+'out/story.png',np.clip(out+.5,0,255).astype(np.uint8)); air=p4.copy(); air[Y0:Y0+CH,X0:X0+CW]=p*solid[...,None]+S*(1-solid[...,None]); cv2.imwrite(R+'up/story_sky.png',np.clip(air+.5,0,255).astype(np.uint8))
    back=c*(1-(al*(1-solid))[...,None])+tc*(al*(1-solid))[...,None]; er=np.abs(back-p).max(-1); er[bd]=0; print('put together again: mean %.2f, 99th %.1f, over 24 levels %.2f%%'%(er.mean(),np.percentile(er,99),100*(er>24).mean()))
    cv2.imwrite(R+'shots/_life_story.jpg',np.vstack([np.hstack([p,back]),np.hstack([c,np.dstack([solid*255]*3)])])[::2,::2],[1,90]); del p4,out,air
if 'sound' in part:
    im=cv2.imread(R+'up/sound.png').astype(np.float32); f=cv2.erode(far4('sound').astype(np.uint8),np.ones((25,25)))>0; x0,y0,x1,y1=int(.53*W4),int(.11*H4),int(.68*W4),int(.28*H4); m,n=birds(im,f,(.54,.12,.675,.27)); c=im[y0:y1,x0:x1]; im[y0:y1,x0:x1]=heal(c,m[y0:y1,x0:x1]); cv2.imwrite(R+'out/sound.png',np.clip(im+.5,0,255).astype(np.uint8)); print('sound birds',n); cv2.imwrite(R+'shots/_life_sound.jpg',np.vstack([c,im[y0:y1,x0:x1]])); del im
if 'eyes' in part:
    T=cv2.imread(R+'out/titan.png',-1)[...,:3].astype(np.float32); bx,by=500,226; q=720/1254
    get=lambda n:cv2.resize(cv2.imread(R+f'out/_titan_{n}.png').astype(np.float32),(720,720),interpolation=cv2.INTER_AREA)[by-60:by-60+128,bx-390:bx-390+384]
    o=T[by:by+128,bx:bx+384]; shut,down=get('shut'),get('down')
    # the eyes on the 1254 px sheet: middle, half size, tilt (deg)
    E=[((317,424),(92,72),-14,-.42,.52),((697,402),(122,84),4,-.66,.24)]; yy,xx=np.mgrid[0:128,0:384].astype(np.float32); X=(xx+bx-390)/q; Y=(yy+by-60)/q; M=np.zeros((128,384),np.float32); order=np.ones((128,384),np.float32); iris=np.zeros((128,384),np.float32)
    for (cx,cy),(hx,hy),t,lo,hi in E:
        t=np.radians(t); u=((X-cx)*np.cos(t)+(Y-cy)*np.sin(t))/hx; v=(-(X-cx)*np.sin(t)+(Y-cy)*np.cos(t))/hy; m=ss(st(1.0,.72,np.sqrt(np.abs(u)**2.6+np.abs(v)**2.6))); M=np.maximum(M,m); order=np.where(m>0,np.clip((v-lo+.22*u*u)/(hi-lo),0,1),order); iris=np.maximum(iris,ss(st(.62,.1,np.hypot(u/.8,(v-.12)/.55))))
    def fit(a):                                                             # its broad light is the painting's; only the lids are new
        w=(M<.02).astype(np.float32); d=G((o-a)*w[...,None],14)/np.maximum(G(w,14),1e-3)[...,None]; return o*(1-M[...,None])+(a+d)*M[...,None]
    shut,down=fit(shut),fit(down); out=np.vstack([np.dstack([shut,order*255]),np.dstack([down,iris*255])]); cv2.imwrite(R+'out/eyes.png',np.clip(out+.5,0,255).astype(np.uint8))
    mid=[shut*ss(st(-.12,.12,l-order))[...,None]+o*(1-ss(st(-.12,.12,l-order)))[...,None] for l in(.35,.6)]; cv2.imwrite(R+'shots/_life_eyes.png',cv2.resize(np.vstack([np.hstack([o,mid[0]]),np.hstack([mid[1],shut]),np.hstack([down,np.dstack([order*255]*3)])]),None,fx=2.4,fy=2.4,interpolation=cv2.INTER_CUBIC))
if 'masks' in part:
    w,h=1024,576; U,Vv=np.meshgrid((np.arange(w)+.5)/w,(np.arange(h)+.5)/h)
    def poly(pts,top=None,most=1,soft=2.):                                  # inside the outline; with `top` the weight grows from that line down
        m=np.zeros((h,w),np.float32); cv2.fillPoly(m,[np.int32(np.array(pts)*[w,h]*16)],1,cv2.LINE_AA,4); m=G(m,soft)*(m>0) if soft else m
        if top is not None: (a,b),(c,d),n=top; L=np.hypot(c-a,(d-b)*9/16); s=((c-a)*(Vv-b)*9/16-(U-a)*(d-b)*9/16)/L; m=m*ss(st(0,n,s))
        return m*most
    disc=lambda x,y,r,k=1:k*np.exp(-(((U-x)*16/9)**2+(Vv-y)**2)/(r*r))
    def channel(v):                                                         # where the painter's water runs: between the far kerb's foot and the near kerb's edge (water.py), and nothing that hangs or lies before it
        import water; x=np.r_[np.arange(-30,30,.05),np.arange(30,109,.25)]; fm,fb,nt=water.lines(x); q=View(v); m=np.zeros((H4,W4),np.uint8); L=[]
        for z,y in((fm,-.95),(nt,-.80)): a_,b_,c_=q.project(np.stack([x,np.full(len(x),y),z],-1)); L.append((np.stack([a_*W4,b_*H4],-1),(c_>.2)&(np.abs(a_-.5)<.8)&(np.abs(b_-.5)<.8)))
        k=L[0][1]&L[1][1]; cv2.fillPoly(m,[np.int32(np.r_[L[0][0][k],L[1][0][k][::-1]]*16)],1,cv2.LINE_8,4); im=cv2.imread(R+f'out/{v}.png')[...,:3].astype(np.float32)
        if v=='story': m[1853:1882]=0; m[:1756]=0                             # the slab one crosses it by, and the haze past it
        else: warm=(G(im[...,2]-im[...,0],2.)>6).astype(np.uint8); warm=cv2.morphologyEx(warm,cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(19,19))); m&=cv2.dilate(warm,np.ones((9,9)))^1
        return G(cv2.erode(m,np.ones((7,7))).astype(np.float32),3.)
    def pools(v):                                                           # the puddles on the lane: blue, or white and grey all through, where the ground is lane. 0 at the rim, whole some way in
        import water; V=View(v); z=V.depth(); H_,W_=z['near'].shape; a=np.minimum(z['near'],z['ext']); p=V.e+V.rays(W_,H_)*np.where(np.isfinite(a),a,1e4)[...,None]; x,y,q=p[...,0],p[...,1],p[...,2]
        fm,_,nt=water.lines(np.clip(x,-60,110).ravel()); fm,nt=fm.reshape(x.shape),nt.reshape(x.shape); lane=(np.abs(y+.80)<.05)&(q<-.25)&(q>-7.7)&~((q<fm+.18)&(q>nt-.10))
        i=cv2.resize(cv2.imread(R+f'out/{v}.png')[...,:3],(W_,H_),interpolation=cv2.INTER_AREA).astype(np.float32)/255; hi,lo=i.max(-1),i.min(-1); k=(np.maximum(ss(st(.10,.20,i[...,0]-i[...,2])),ss(st(.74,.88,hi))*ss(st(.24,.13,hi-lo)))*lane>.5).astype(np.uint8)
        e=lambda n:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(n,n)); k=cv2.morphologyEx(cv2.morphologyEx(k,cv2.MORPH_CLOSE,e(5)),cv2.MORPH_OPEN,e(7 if v=='options' else 3)); n_,l,s_,_=cv2.connectedComponentsWithStats(k); k=(s_[l,4]>(900 if v=='options' else 60))&(l>0)
        d=cv2.distanceTransform(k.astype(np.uint8),cv2.DIST_L2,5); print(v,'puddles',int((s_[1:,4]>(900 if v=='options' else 60)).sum())); return cv2.resize(ss(st(.5,9.,d)).astype(np.float32),(w,h),interpolation=cv2.INTER_AREA)
    LIFE={
     # (the street is real now, its oak, its cloths and its lamps with it: of this painting only the ivy on the house beside the room is left to stir)
     'story':dict(leaf=[(.76,.45,.92,1,1)],cut=[],water=1,cloth=[],glow=[]),
     'options':dict(leaf=[(0,.27,.19,.57,1)],cut=[],water=1,
       cloth=[([(.812,.455),(.86,.48),(.915,.60),(.90,.68),(.84,.57)],((.94,.66),(.86,.80),.24),.4)],glow=[]),
     'sound':dict(leaf=[(0,0,1,1,1)],cut=[(.45,.30,.515,.47),(.79,.77,.88,.95),(.86,.5,1,.98)],water=0,
       cloth=[([(.779,.695),(.838,.69),(.886,.95),(.826,.953)],((.779,.70),(.838,.694),.14),1),([(.385,.372),(.43,.355),(.468,.322),(.468,.36),(.44,.385),(.40,.392)],((.385,.368),(.468,.318),.03),.6),([(.546,.352),(.59,.375),(.585,.398),(.55,.392)],((.544,.35),(.592,.375),.03),.6),([(.507,.385),(.53,.405),(.527,.432),(.508,.418)],((.507,.385),(.53,.4),.03),.6),([(.765,.84),(.80,.85),(.83,.96),(.80,.99),(.775,.95)],None,.35),([(.91,.885),(.98,.905),(.985,.97),(.92,.96)],None,.45)],glow=[]),
     'films':dict(leaf=[(.65,.0,1,1,1)],cut=[],water=0,cloth=[([(x0-.004,y0),(x1+.004,y0),(x1+.004,y1),(x0-.004,y1)],((x0,y0),(x1,y0),.07),.8) for x0,x1,y0,y1 in((.026,.062,.487,.582),(.066,.10,.505,.598),(.103,.148,.518,.627),(.157,.19,.52,.602),(.19,.215,.512,.572),(.214,.242,.50,.58))],glow=[(.325,.237,.035,.8)])}
    sheet=[]
    for v,q in LIFE.items():
        im=cv2.resize(cv2.imread(R+f'out/{v}.png')[...,:3],(w,h),interpolation=cv2.INTER_AREA); hs=cv2.cvtColor(im,cv2.COLOR_BGR2HSV).astype(np.float32); green=((hs[...,0]>21)&(hs[...,0]<70)&(hs[...,1]>88)&(hs[...,2]>40)).astype(np.float32); box=np.zeros((h,w),np.float32)
        for x0,y0,x1,y1,k in q['leaf']: box[int(y0*h):int(y1*h),int(x0*w):int(x1*w)]=k
        for x0,y0,x1,y1 in q['cut']: box[int(y0*h):int(y1*h),int(x0*w):int(x1*w)]=0
        if v=='options': green=((hs[...,0]>18)&(hs[...,0]<75)&(hs[...,1]>60)&(hs[...,2]<140)).astype(np.float32)
        g=green*box; g=(G(g,4)>.30).astype(np.float32); leaf=ss(np.clip(G(cv2.dilate(g,np.ones((3,3))),5.5)*1.15-.05,0,1))*G(cv2.erode(box,np.ones((9,9))),4)
        wat=np.zeros((h,w),np.float32); clo=wat.copy(); glo=wat.copy()
        if q['water']: wat=np.maximum(cv2.resize(channel(v),(w,h),interpolation=cv2.INTER_AREA),pools(v))
        if v=='sound':                                                      # it sees no water; what stands in its place are its hills, before which no cloud goes by (up/sound_sky.png, in 1920 x 1080)
            rid=[(0,985),(40,984),(90,977),(130,984),(170,995),(210,1000),(245,1010),(300,1028),(350,1036),(400,1036),(450,1026),(480,1024),(520,1026),(600,1034),(700,1030),(790,1040),(850,1038),(900,1027),(1000,1032),(1050,1022),(1090,1012),(1130,990),(1170,965),(1200,955),(1250,948),(1300,932),(1340,930),(1370,935),(1400,922),(1440,900),(1475,862),(1500,838),(1540,818),(1570,810),(1605,818),(1640,780),(1675,745),(1730,700),(1790,660),(1850,630),(1890,598),(1920,590)]
            cv2.fillPoly(wat,[np.int32(np.array(rid+[(1920,1080),(0,1080)])*[w/1920,h/1080]*16)],1,cv2.LINE_AA,4)
        for pts,top,k in q['cloth']: clo=np.maximum(clo,poly(pts,top,k,3.))
        for x,y,r,k in q['glow']: glo=np.maximum(glo,disc(x,y,r,k))
        leaf*=1-np.clip(clo*2,0,1); edge=ss(st(0,.03,np.minimum(np.minimum(U,1-U),np.minimum(Vv,1-Vv))))
        o=np.dstack([clo*edge,wat,leaf*edge,glo]); o=cv2.resize(o.astype(np.float32),(512,288),interpolation=cv2.INTER_AREA); cv2.imwrite(R+f'out/life_{v}.png',np.clip(o*255+.5,0,255).astype(np.uint8))        # b cloth, g water, r leaves, a glow
        t=np.clip(im*.45+np.dstack([clo*200,wat*200,leaf*200])+glo[...,None]*[0,140,200],0,255).astype(np.uint8); sheet.append(t); print(v,'leaves %.1f%% water %.1f%% cloth %.1f%%'%(100*(leaf>.2).mean(),100*(wat>.2).mean(),100*(clo>.1).mean()))
    cv2.imwrite(R+'shots/_life_masks.jpg',np.vstack([np.hstack(sheet[:2]),np.hstack(sheet[2:])]),[1,88])
if 'drift' in part:
    n=256; g=((np.arange(n)+.5)/n*2-1).astype(np.float32); sg,tg=np.meshgrid(g,g); DF={'px':lambda s,t:(1+0*s,-t,-s),'nx':lambda s,t:(-1+0*s,-t,s),'py':lambda s,t:(s,1+0*s,t),'ny':lambda s,t:(s,-1+0*s,-t),'pz':lambda s,t:(s,-t,1+0*s),'nz':lambda s,t:(-s,-t,-1+0*s)}; MS={}; hills={'sound':[(.875,.52,1,1),(.09,.88,.16,1)],'story':[],'films':[(.9,.45,.95,1)]}
    for v in('story','sound','films'):
        f=View(v).layers()['far'].copy(); hh,ww=f.shape; f=~View(v).layers()['near'] if v=='story' else f      # (behind the street the page has the whole sky now)
        for x0,y0,x1,y1 in hills[v]: f[int(y0*hh):int(y1*hh),int(x0*ww):int(x1*ww)]=False
        m=np.zeros((hh+2,ww+2),np.uint8); m[1:-1,1:-1]=f; d=cv2.distanceTransform(np.pad(f,1,mode='edge').astype(np.uint8),cv2.DIST_L2,5)[1:-1,1:-1]; deg=2*np.degrees(np.arctan(View(v).t))/hh; MS[v]=ss(st(.7,5.5,d*deg)).astype(np.float32)
    F=[]
    for f,fn in DF.items():
        d=np.stack(fn(sg,tg),-1).astype(np.float32); el=np.degrees(np.arctan2(d[...,1],np.hypot(d[...,0],d[...,2]))); k=ss(st(9.5,21,el)).astype(np.float32)
        for v,m in MS.items(): V=View(v); u,q,z=V.project(V.e+d*1e5); ok=(z>0)&(u>0)&(u<1)&(q>0)&(q<1); k=np.minimum(k,np.where(ok,sample(m,u,q),1))
        F.append(k)
    b=np.stack(F); open(R+'out/drift.r8','wb').write(np.clip(b*255+.5,0,255).astype(np.uint8).tobytes()); cv2.imwrite(R+'shots/_life_drift.png',np.hstack([x*255 for x in F])); print('drift: free over %.0f%% of the upper half'%(100*(b[[0,1,4,5]][:,:128]>.5).mean()))
if 'place' in part:                                                         # where the flying and falling things are (the room's axes, metres), and one fallen leaf cut from the Options painting
    L=[]; V=View('story'); d=lambda v,u,q:(lambda r:r/np.linalg.norm(r))(v.B@np.array([(2*u-1)*v.t*v.ar,(1-2*q)*v.t,1.])); at=lambda v,u,q,r:v.e+d(v,u,q)*r
    L.append(('giant',*at(V,.475,.235,150))); L.append(('giant2',*at(V,.625,.30,190))); L.append(('eye',*V.e)); V=View('sound'); L.append(('belfry',*at(V,.60,.175,46)))
    for i,(u,q) in enumerate(((.2615,.452),(.4475,.455))):
        z=V.depth(); h,w=z['near'].shape; y,x=int(q*h),int(u*w); a=np.minimum(z['near'],z['ext'])[y-3:y+4,x-3:x+4].min(); r=V.rays(w,h)[y,x]; p=V.e+r*(a-.08); L.append((f'drop{i}',*p))
    open(R+'out/life.txt','w').write('\n'.join(' '.join([n]+['%.4f'%v for v in t]) for n,*t in L)); print(open(R+'out/life.txt').read())
    im=cv2.imread(R+'up/options.png'); y0,y1,x0,x1=int(.166*H4),int(.216*H4),int(.303*W4),int(.349*W4); c=im[y0:y1,x0:x1].astype(np.float32); warm=c[...,2]-c[...,0]; a=ss(st(62,104,G(warm,.8))); n,l,s,_=cv2.connectedComponentsWithStats((a>.3).astype(np.uint8)); k=1+int(np.argmax(s[1:,4])); a*=cv2.dilate((l==k).astype(np.uint8),np.ones((5,5)))
    e=cv2.erode((a>.95).astype(np.uint8),np.ones((3,3))).astype(np.float32); col=pushpull(c,e); ys,xs=np.where(a>.3); b=(ys.min()-3,ys.max()+4,xs.min()-3,xs.max()+4); o=np.dstack([col,a*255])[b[0]:b[1],b[2]:b[3]]; print('leaf',o.shape); cv2.imwrite(R+'out/leaf.png',np.clip(cv2.resize(o,(256,128),interpolation=cv2.INTER_CUBIC)+.5,0,255).astype(np.uint8))
