# eastface.py : the faces at the street's far end which the first painting saw only in part, each made whole in its own plane
#   A second painting looks from the other end of the way the menu's eye takes there (blender/eastend2.json). Laid on the first by the paint both
#   show, toned like it, it gives what the first eye could not see; what neither saw is filled from the face itself. One scale, no squares.
from eastsee import *; import lama
def smooth(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def feather(ok,r): return smooth(0,r,cv2.distanceTransform(ok.astype(np.uint8),cv2.DIST_L2,5)-1.5)
BORROW={37:[(((1,7.62,9.1),(2,4.3,6.1)),False,(0,.59,-1.2)),(((1,7.62,9.1),(2,4.3,6.1)),False,(0,.79,-1.6)),(((1,7.3,7.62),(2,4.5,6.1)),True,(0,-.018,-1.5)),(((1,7.3,7.62),(2,4.5,6.1)),False,(0,0,-2.1))],
        31:[(((1,6.55,7.4),(2,3.85,5.6)),True,(0,0,-2.3)),(((1,6.55,7.4),(2,3.85,5.6)),True,(0,0,-3.0))],
        141:[(((1,8.9,10.8),(2,-.5,6.1)),False,(-20.8,-1.7,0)),(((1,8.9,10.8),(2,4.3,6.1)),False,(-20.8,-1.11,-1.2))],
        146:[(((1,8.6,11.6),(2,4.9,6.1)),False,(0,0,-5.06))],
        17:[(((0,62.6,63.0),(1,1.9,4.3)),True,(1.35,0,0)),(((0,62.6,63.0),(1,1.9,4.3)),True,(1.35,.6,0)),(((0,62.6,63.0),(1,1.9,4.3)),True,(2.0,.8,0))]}      # wall: (where, over what is known too, which way to the piece that goes there)
BORROW_FROM={141:37}
CROWN=10**6; COURSES=cv2.imread('/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/Panel4/L4.png')
STAND=[(np.array(q,float),np.array([0,0,-1.])) for q in ([(61.9,-1.1,0),(61.9,1.90,0),(97.4,1.90,0),(97.4,-1.1,0)],[(30,-1.1,0),(30,6.4,0),(61.93,6.4,0),(61.93,-1.1,0)])]      # the bridge the row stands on, the street's own wall
def second(polys,look,I,things=None):
    """the second painting on the first: moved by the flow between the two where both see the same wall, colours of the first. things: what stands out
       from the walls (eastsolid.py): it is taken off the second too, where each stands from there"""
    E2=json.load(open(R+'blender/eastend2.json')); V=Eye(E2['eye'],E2['yaw'],E2['pitch'],E2['fov'],E2['ar']); w,h=3840,2160; J=cv2.imread(R+'up/eastend2_x.png').astype(np.float32); C=[(p[0].astype(float),p[1]) for p in polys]; C.append(STAND[0]); Z,K=raster(C,V,w,h); hit=(K>=0)&(K<len(polys))
    X=V.e+V.rays(w,h)*np.where(hit,Z,1)[...,None]; ok=np.zeros((h,w),bool); G=np.zeros((h,w,3),np.float32); N_=np.array([c[1]/np.linalg.norm(c[1]) for c in C])
    for y in range(0,h,240):
        s=slice(y,y+240); o,a,b=look(X[s].reshape(-1,3)); o=o.reshape(hit[s].shape)&hit[s]; ok[s]=o; G[s]=cv2.remap(I,(a*3840-.5).astype(np.float32).reshape(o.shape),(b*2160-.5).astype(np.float32).reshape(o.shape),cv2.INTER_LINEAR)
    edge=np.zeros((h,w),np.uint8); edge[:,1:]|=(K[:,1:]!=K[:,:-1]); edge[1:]|=(K[1:]!=K[:-1]); ok&=cv2.dilate(edge,np.ones((5,5),np.uint8))==0
    half=lambda a:cv2.resize(a,(w//2,h//2),interpolation=cv2.INTER_AREA); g=lambda a:cv2.cvtColor(np.clip(half(a),0,255).astype(np.uint8),cv2.COLOR_BGR2GRAY); m=half(ok.astype(np.float32))
    D=np.zeros((h//2,w//2,2),np.float32); yy,xx=np.mgrid[0:h//2,0:w//2].astype(np.float32); dis=cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM); A=g(G); B0=g(J)
    for r in(60,30,16):                                                     # coarse to fine; only a smooth field is believed
        B=cv2.remap(B0,xx+D[...,0],yy+D[...,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); mix=np.where(m>.6,A,B).astype(np.uint8); f=dis.calc(mix,B,None); c=(m>.6)*np.exp(-np.linalg.norm(f,axis=2)**2/(2*9.**2)).astype(np.float32); W=cv2.GaussianBlur(c,(0,0),r)+1e-4; D+=np.dstack([cv2.GaussianBlur(f[...,k]*c,(0,0),r)/W for k in(0,1)])*(cv2.GaussianBlur(c,(0,0),r)/W)[...,None]
    D=cv2.resize(D,(w,h),interpolation=cv2.INTER_CUBIC)*2; yy,xx=np.mgrid[0:h,0:w].astype(np.float32); print('  the second painting moved by median %.1f, at most %.1f px of 3840'%(np.median(np.linalg.norm(D[ok],axis=1)),np.linalg.norm(D[ok],axis=1).max()),'seen by both %.0f%%'%(100*ok[hit].mean()))
    if things is not None: import eastsolid; bare_=cv2.remap(eastsolid.bare(J.astype(np.uint8),V,things).astype(np.float32),xx+D[...,0],yy+D[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
    J=cv2.remap(J,xx+D[...,0],yy+D[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); m=ok.astype(np.float32); f=lambda a,r:cv2.resize(cv2.GaussianBlur(cv2.resize(a,(960,540),interpolation=cv2.INTER_AREA),(0,0),r/4),(w,h),interpolation=cv2.INTER_LINEAR); gain=1.; tot=np.ones_like(J)
    for r in(220,70): W=f(m,r); W2=W/(W+.02); q=np.dstack([f(G[...,k]*m,r)/np.maximum(f(J[...,k]*tot[...,k]*m,r),.5) for k in range(3)]); tot*=1+(np.clip(q,.6,1.6)-1)*W2[...,None]
    J=np.clip(J*tot,0,255); print('  left between the two: %.1f of 255'%np.abs(J-G)[ok].mean())
    if things is not None: J=np.clip(bare_*tot,0,255)
    sk=((J[...,0]-J[...,2]>-6)&(J[...,1]>120)).astype(np.uint8); nb,lab=cv2.connectedComponents(sk); out_=np.unique(lab[(~hit)&(sk>0)]); bad=np.isin(lab,out_[out_>0])&hit; bad=cv2.dilate(bad.astype(np.uint8),np.ones((5,5),np.uint8))>0; print('  sky painted inside an outline: %d px'%bad.sum()); Z=Z.copy(); Z[bad]=-1; return V,J,Z,K      # no sky on a wall
def seen_from(C):
    """how much each cell can be seen, and how sharp, from wherever along the street the menu's eye may stand"""
    V5=dict(W=((7.42,3.806867,-9),0,0,45.86),S=((8.30,3.30,-7.30),68,-15,50),O=((7.42,4.20,-8.85),-6,55,47),U=((6.70,4.00,-7.40),-52,-34,52),F=((7.20,3.80,-9.60),-112,-2,48.5)); C=list(C)+STAND; px_=np.zeros(len(C),np.int64); ppm=np.zeros(len(C))
    for at in(55.164,46.3,36.2,27.2):
        for a,b in('SS','WS','OS','US','FS'):
            for t in((1,) if a==b else (.15,.4,.6,.8,.92)):
                q=lambda k:V5[a][k]*(1-t)+V5[b][k]*t; e=np.array(V5[a][0])*(1-t)+np.array(V5[b][0])*t+[at-7.42,0,0]
                if q(1)<-5: continue
                for dy in((0,) if t<.99 else (0,.12)):
                    V=Eye(e+[0,dy,0],q(1),q(2),q(3)+5); Z,I=raster(C,V,1920,1080); k,c=np.unique(I[I>=0],return_counts=True); px_[k]+=c; d=np.full(len(C),1e9); np.minimum.at(d,I[I>=0],Z[I>=0]); ppm[k]=np.maximum(ppm[k],2160/(2*np.tan(np.radians(q(3))/2)*d[k]))
    return px_[:-2],ppm[:-2]
def whole(cells,wall,good,polys,look,I,V1,first=None,things=None):
    C=[(c[0],c[1]) for c in cells]; px_,ppm=seen_from(C); ctr=np.array([c[0].mean(0) for c in cells]); V2,J,Z2,K2=second(polys,look,I if first is None else first,things); F={}; out={}; img={}
    for i,c in enumerate(cells): F.setdefault((wall[i],c[2],tuple(np.round(c[1],2))),[]).append(i)
    tot=[0,0]; F_=F
    def beside(V,r):                                                          # what lies within r px (of 3840) of the pier's outline
        w,h=1920,1080; K=raster([(p[0].astype(float),p[1]) for p in polys],V,w,h)[1]; m=cv2.dilate(((K>=7)&(K<=12)).astype(np.uint8),np.ones((r,r),np.uint8))>0
        def q(X): a,b,z=V.project(X.reshape(-1,3)); return m[np.clip((b*h).astype(int),0,h-1),np.clip((a*w).astype(int),0,w-1)].reshape(X.shape[:2])&(z>0).reshape(X.shape[:2])
        return q
    by1,by2=beside(V1,25),beside(V2,41)
    def sheet_(take,n,u,v,o):
        key=(wall[take[0]],cells[take[0]][2],tuple(np.round(n,2))); ids=F_[key] if isinstance(F_[key],np.ndarray) else np.array(F_[key]); s_=[i for i in take if px_[i]>3]
        r=min(ppm[s_].max()*1.05 if s_ else 40.,215.); r=min(r,90.) if n[1]<-.5 else r
        yield from one(take,ids,key,n,u,v,o,r)
    def one(take,ids,key,n,u,v,o,r):
        q=lambda P:np.c_[(P-o)@u,(P-o)@v]; Q=np.concatenate([q(cells[i][0]) for i in take]); lo,hi=Q.min(0),Q.max(0); W=max(int(np.ceil((hi[0]-lo[0])*r)),4); H=max(int(np.ceil((hi[1]-lo[1])*r)),4)
        if W>2140: r*=2140/W; W=2140; H=max(int(np.ceil((hi[1]-lo[1])*r)),4)
        pad=8; xx,yy=np.meshgrid(lo[0]+(np.arange(-pad,W+pad)+.5)/r,hi[1]-(np.arange(-pad,H+pad)+.5)/r); X=o+xx[...,None]*u+yy[...,None]*v; S=X.shape[:2]
        inside=np.zeros(S,np.uint8)                                        # the face itself, not the air beside it
        for i in ids: cv2.fillConvexPoly(inside,np.round(((q(cells[i][0])-[lo[0],hi[1]])*[r,-r]+pad-.5)*16).astype(np.int32),1,cv2.LINE_8,4)
        inside=inside>0
        def known(X,inside):                                                 # what the first painting and the second say about these points of the wall
            t=X.reshape(-1,3); ok1,a,b=look(t); ok1=(ok1&((V1.e-X[0,0])@n>.02)).reshape(S)&inside; c1=cv2.remap(I,(a*3840-.5).astype(np.float32).reshape(S),(b*2160-.5).astype(np.float32).reshape(S),cv2.INTER_CUBIC)
            a,b,z=V2.project(t); x_=np.clip((a*3840).astype(int),0,3839); y_=np.clip((b*2160).astype(int),0,2159); ok2=((z>.1)&(a>.002)&(a<.998)&(b>.002)&(b<.998)&(np.abs(Z2[y_,x_]-z)<.01*z+.02)&((V2.e-X[0,0])@n>.02)).reshape(S)&inside; c2=cv2.remap(J,(a*3840-.5).astype(np.float32).reshape(S),(b*2160-.5).astype(np.float32).reshape(S),cv2.INTER_CUBIC); return ok1,c1,ok2,c2
        def mixed(ok1,c1,ok2,c2):
            k3=np.ones((3,3),np.uint8); ok1=cv2.erode(cv2.morphologyEx(ok1.astype(np.uint8),cv2.MORPH_CLOSE,k3),np.ones((5,5),np.uint8))>0; ok2=cv2.erode(cv2.morphologyEx(ok2.astype(np.uint8),cv2.MORPH_CLOSE,k3),np.ones((7,7),np.uint8))>0       # the ink round a thing in front stays with that thing
            w1=feather(ok1,.10*r); w2=np.maximum(feather(ok2,.06*r),ok2*.02)*(1-w1); w1=np.where(ok2,w1,ok1*1.); s=w1+w2; return (c1*w1[...,None]+c2*w2[...,None])/np.maximum(s,1e-4)[...,None],(s<1e-3)
        ok1,c1,ok2,c2=known(X,inside)
        if key[0]>=CROWN:                                                     # the bridge's string courses, off the street's own wall (x 60.5..61.9, y 1.24..1.76), at their own size
            along=X[...,0]-61.875 if abs(n[2])>.5 else X[...,2]+.015; up_=np.clip(X[...,1]-7.0,0,.52) if abs(n[1])<.5 else np.full(S,.335); K_=8192/37.36
            c2=cv2.remap(COURSES,((60.52+np.clip(along,0,1.38)-40.95)*K_-.5).astype(np.float32),((8.48-1.245-up_)*K_-.5).astype(np.float32),cv2.INTER_CUBIC).astype(np.float32)*(1. if abs(n[1])<.5 else .55); ok1[:]=False; ok2=inside.copy()
        elif key[0]>=240 and abs(n[2])>.9 and X[...,1].min()>7.2:
            t=np.stack([np.full(S,97.4),X[...,1]-.76,-2.2-(X[...,0]-97.3)*.95],-1).reshape(-1,3); a,b,z=V2.project(t); c2=cv2.remap(J,(a*3840-.5).astype(np.float32).reshape(S),(b*2160-.5).astype(np.float32).reshape(S),cv2.INTER_CUBIC)*np.array([.70,.62,.60]); ok1[:]=False; ok2=inside.copy()
        if key[0]==239: ok1[:]=False
        if key[0] in(13,17,19,23,31,37): ok1&=~by1(X); ok2&=~by2(X)            # hard beside the pier both paintings still show the pier
        if key[0]==11: e_=np.clip((X[...,0]-61.93)/.05,0,1)[...,None]; ink=.45+.55*e_**.7; c1=c1*ink; c2=c2*ink      # the joint where it meets the street's wall
        c,miss=mixed(ok1,c1,ok2,c2)
        if 140<=key[0]<=165: sk=cv2.dilate(((c[...,0]-c[...,2]>-10)&(c[...,1]>95)&~miss).astype(np.uint8),np.ones((7,7),np.uint8))>0; miss=miss|sk      # no sky on the tower: its blocks reach a hand's breadth past the paint in places
        if key[0]==146 and X[...,1].max()>10:                                # the tower's first window is half behind the parapet for both: its neighbour is the same window, one bay (1.57 m) on
            m_=((X[...,2]>3.70)&(X[...,2]<5.40)&(X[...,1]>10.6)&(X[...,1]<13.42)).astype(np.float32); t=(X-np.array([0,0,1.57])).reshape(-1,3); a,b,z=V2.project(t); x_=np.clip((a*3840).astype(int),0,3839); y_=np.clip((b*2160).astype(int),0,2159); ok_=cv2.erode((np.abs(Z2[y_,x_]-z)<.01*z+.02).reshape(S).astype(np.uint8),np.ones((7,7),np.uint8))>0
            c_=cv2.remap(J,(a*3840-.5).astype(np.float32).reshape(S),(b*2160-.5).astype(np.float32).reshape(S),cv2.INTER_CUBIC); w_=np.where(miss&ok_,(m_>0)*1.,smooth(.0,1.,cv2.GaussianBlur(cv2.erode(m_,np.ones((7,7),np.uint8)),(0,0),2.))*ok_)[...,None]; c=c*(1-w_)+c_*w_; miss=miss&~(ok_&(m_>0))
        for zone,force,go in BORROW.get(key[0],()):                            # a piece of the same wall (or of its twin) a step further on, where neither painting looked
            at=inside&np.logical_and.reduce([(X[...,k_]>=lo_)&(X[...,k_]<=hi_) for k_,lo_,hi_ in zone]); need=at&(miss|force); go=np.array(go,float)
            if need.sum()<30: continue
            X_=X+go; src=int(BORROW_FROM.get(key[0],key[0])); P_=polys[src][0]; m_=np.zeros(S,np.uint8); cv2.fillConvexPoly(m_,np.round(((np.c_[(P_-go-o)@u,(P_-go-o)@v]-[lo[0],hi[1]])*[r,-r]+pad-.5)*16).astype(np.int32),1,cv2.LINE_8,4); cd,md=mixed(*known(X_,m_>0)); give=~md
            band=cv2.dilate(need.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*int(.22*r)+1,)*2))>0; have=~miss&~(at&force)&inside; A_=np.where(have[...,None],c,cd); D_=np.where(give[...,None],cd,c); m1=(have&(~need)); m2=(give&band)
            both=m1&m2
            ring=both|(have&give&band)
            if ring.sum()>200 and key[0]!=31: g_=np.clip((c[ring].mean(0)+4)/(cd[ring].mean(0)+4),.85,1.18); cd=cd*g_; D_=np.where(give[...,None],cd,c)
            if both.sum()>50:
                q_=cv2.detail_GraphCutSeamFinder('COST_COLOR_GRAD').find([A_.astype(np.float32),D_.astype(np.float32)],[(0,0),(0,0)],[m1.astype(np.uint8)*255,m2.astype(np.uint8)*255]); own=np.asarray(q_[0].get() if hasattr(q_[0],'get') else q_[0])>0; use=m2&~own
            else: use=m2&need
            w_=cv2.GaussianBlur(use.astype(np.float32),(0,0),1.2)*(give&inside); w_=np.where(~have&give,1.,w_)*(m2|both); w_=np.where(have,w_,(give&(need|m2))*1.); c=c*(1-w_[...,None])+cd*w_[...,None]; miss=(miss|(at&force))&~(w_>.5); print('  borrowed for',key[0],'%.2f of the need'%(1-(miss&need).sum()/need.sum()))
        yield_=dict(key=key,take=take,r=r,lo=lo,hi=hi,W=W,H=H,c=c,miss=miss&inside,air=~inside,q=q,n=n,px=int(px_[take].sum()),o=o,u=u,v=v,X=X,pad=pad); tot[0]+=W*H; tot[1]+=(miss&inside).sum()
        yield yield_
    for key,ids in F.items():
        ids=np.array(ids); see=ids[(px_[ids]>3)&~good[ids]]
        if not len(see): continue
        near=[i for i in ids if not good[i] and (key[0]==17 or np.linalg.norm(ctr[see]-ctr[i],axis=1).min()<.62)]; n=cells[near[0]][1]; u,v=cells[near[0]][3:]; o=cells[near[0]][0][0]; box=lambda w:(lambda q:np.r_[q.min(0),q.max(0)])(np.concatenate([np.c_[(cells[i][0]-o)@u,(cells[i][0]-o)@v] for i in w])); mid=np.c_[(ctr-o)@u,(ctr-o)@v]
        def parts(w):                                                       # one sheet of paint, or two where that spares paint nobody sees
            B=box(w); full=(B[2]-B[0]+.1)*(B[3]-B[1]+.1); best=None
            for k in(0,1):
                for t in np.unique(np.round(mid[w,k],2))[:-1]: l=[i for i in w if mid[i,k]<=t+.006]; r_=[i for i in w if mid[i,k]>t+.006]; c=sum((b[2]-b[0]+.1)*(b[3]-b[1]+.1) for b in(box(l),box(r_))) if l and r_ else 1e9; best=(c,l,r_) if best is None or c<best[0] else best
            return parts(best[1])+parts(best[2]) if best and best[0]<full*.8 and full>.6 else [w]
        for take in parts(near): yield from sheet_(take,n,u,v,o)
    print('  faces made whole: %.2f M texels, neither painting saw %.1f%% of them'%(tot[0]/1e6,100*tot[1]/max(tot[0],1)))

def finish(f):
    """no bare paint: a small gap grows shut from its own sides, a large one is painted on from the face round it"""
    c=np.clip(f['c'],0,255).astype(np.uint8); miss=f['miss']; air=f['air']; no=miss|air; H,W=no.shape
    if no.all(): c[:]=(110,150,190); print('   nothing known of',f['key'],W,H); return c
    lab=cv2.distanceTransformWithLabels(no.astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL)[1]; ys,xs=np.nonzero(~no); idx=np.zeros(lab.max()+1,np.int64); idx[lab[ys,xs]]=np.arange(len(ys)); k=idx[lab]; near=c[ys[k],xs[k]]; o=c.copy(); o[no]=near[no]
    soft=cv2.GaussianBlur(o,(0,0),4); t=np.clip(cv2.distanceTransform(no.astype(np.uint8),cv2.DIST_L2,5)/10.,0,1)[...,None]; o=np.where(no[...,None],o*(1-t)+soft*t,o).astype(np.uint8)
    if miss.sum()>1500 and f["px"]>1500:
        s=max(H,W,64); q=cv2.copyMakeBorder(o,(s-H)//2,s-H-(s-H)//2,(s-W)//2,s-W-(s-W)//2,cv2.BORDER_REFLECT_101 if min(H,W)>s//2+1 else cv2.BORDER_REPLICATE); m=cv2.copyMakeBorder(miss.astype(np.uint8),(s-H)//2,s-H-(s-H)//2,(s-W)//2,s-W-(s-W)//2,cv2.BORDER_CONSTANT,value=0)>0; o2=lama.fill(q,m,pad=1.,grow=3)[(s-H)//2:(s-H)//2+H,(s-W)//2:(s-W)//2+W]; g=cv2.GaussianBlur((miss).astype(np.float32),(0,0),2)[...,None]; o=np.where(miss[...,None],o2,o)
    return o
def pack(full,IM):
    """the faces under the rest of the sheet, on shelves; every piece already has a rim of its own paint"""
    W=full.shape[1]; at={}; y=full.shape[0]+8; x=4; h=0; put=[]
    for n,im in sorted(IM.items(),key=lambda q:-q[1].shape[0]):
        if im.shape[1]>W-8: raise SystemExit('too wide '+n)
        if x+im.shape[1]>W-4: x=4; y+=h+4; h=0
        put.append((n,im,x,y)); at[n]=(x,y); x+=im.shape[1]+4; h=max(h,im.shape[0])
    H=int(np.ceil((y+h+8)/64)*64); o=np.zeros((H,W,4),np.uint8); o[...,3]=255; o[:full.shape[0]]=full
    for n,im,x,y in put: o[y:y+im.shape[0],x:x+W][:,:im.shape[1],:im.shape[2]]=im      # (what has an outline of its own brings it along)
    print('  sheet %dx%d, of it %d lines for %d faces, %.0f%% used'%(W,H,H-full.shape[0],len(IM),100*sum(i.shape[0]*i.shape[1] for i in IM.values())/((H-full.shape[0])*W))); return o,at
