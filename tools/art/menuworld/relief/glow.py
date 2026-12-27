# glow.py : what the lamps give to everything that stands out from a wall or sits back in it, traced on its own shapes (as tools/light/bake.py does for the page).
#   charts(M)   every part gets a place of its own on the lamps' map (join.py calls this before it writes the corners down): walls and sides laid out flat, small things small
#   glow.py [rays]   traces them and puts them above the page's own map: out/light.png = these rows, then out/light_page.png (lampmap.py)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/light','/mnt/d/ochrebound-handoff/menu360/tools/relief','/mnt/d/ochrebound-handoff/menu360/tools']
import numpy as np, cv2, time
R='/mnt/d/ochrebound-handoff/menu360/'; WIDE,HIGH,PAGE=2048,512,1536; FAR=('leg','tall','tallside','orange','lilac','second','gable','further')     # what stands across the lane: no lamp of the room's reaches it but a breath of light on the bridge's leg
DENSE={0:84.,1:44.}; FEW={'leg':24.}; NONE=(3.,3.)                                       # texels to the metre: walls and sides, leaves
def scale(p):
    E,V,T=p['p'],p['v'],p['t']; a,b=E[T[:,1]]-E[T[:,0]],E[T[:,2]]-E[T[:,0]]; A2=np.abs(a[:,0]*b[:,1]-a[:,1]*b[:,0]).sum(); c,d=V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]; A3=np.linalg.norm(np.cross(c,d),axis=1).sum(); return np.sqrt(A3/A2) if A2>1e-9 and A3>0 else 0.
def charts(M):
    """p['l']: every corner's place on the map, in texels; p['c']: the chart (x, y, w, h), None where one dark texel under the open sky does for all"""
    todo=[]
    for p in M.parts:
        wall=p['wall']
        if p['g'] in('beyond','legs'): p['l']=np.tile(NONE,(len(p['v']),1)); p['c']=None; continue      # (the long aqueduct is as far from the lamps as the houses are)
        D=FEW.get(wall,DENSE[p['k']]); s=scale(p)*D
        if s<=0: p['l']=np.tile(NONE,(len(p['v']),1)); p['c']=None; continue
        lo,hi=p['p'].min(0),p['p'].max(0); w,h=np.maximum(np.ceil((hi-lo)*s).astype(int)+1,2); turn=h>w; todo.append((p,s,lo,(h,w) if turn else (w,h),turn))
    todo.sort(key=lambda k:(-k[3][1],-k[3][0])); sky=np.zeros(WIDE,int); sky[:8]=8; most=8
    for p,s,lo,(w,h),turn in todo:
        W=w+3; top=np.lib.stride_tricks.sliding_window_view(sky,W).max(1); x=int(np.argmin(top)); y=int(top[x]); sky[x:x+W]=y+h+3; most=max(most,y+h+3); e=(p['p']-lo)*s; e=e[:,::-1] if turn else e; p['l']=e+[x+1.5,y+1.5]; p['c']=(x+1,y+1,w,h)
    if most>HIGH: raise Exception(f'the map would need {most} rows')
    print('lamps\' map',len(todo),'charts,',most,'of',HIGH,'rows'); return most
def where(p): l=p['l']; return np.c_[l[:,0]/WIDE,1-l[:,1]/(HIGH+PAGE)]
def rows(M):
    """for every texel the place it stands for, the way it faces, whose it is, and where its paint lies on the sheet"""
    P=np.zeros((HIGH,WIDE,3),np.float32); N=np.zeros((HIGH,WIDE,3),np.float32); I=np.full((HIGH,WIDE),-1,np.int32); C=np.zeros((HIGH,WIDE,2),np.float32); S=M.sheet.shape
    for n,p in enumerate(M.parts):
        if p['c'] is None: continue
        x0,y0,w,h=p['c']; best=np.full((h+2,w+2),1.01); X0,Y0=x0-1,y0-1; L=p['l']-.5-[X0,Y0]; U=M.uv(p)*[S[1],S[0]]; V=p['v']
        for t in p['t']:
            a,b,c=L[t]; lo=np.maximum(np.floor(np.minimum(np.minimum(a,b),c)-1).astype(int),0); hi=np.minimum(np.ceil(np.maximum(np.maximum(a,b),c)+1).astype(int)+1,[w+2,h+2])
            if (hi<=lo).any(): continue
            yy,xx=np.mgrid[lo[1]:hi[1],lo[0]:hi[0]]; e1,e2=b-a,c-a; det=e1[0]*e2[1]-e1[1]*e2[0]
            if abs(det)<1e-9: continue
            dx,dy=xx-a[0],yy-a[1]; u=(dx*e2[1]-dy*e2[0])/det; v=(dy*e1[0]-dx*e1[1])/det; k=np.clip(np.stack([1-u-v,u,v],-1),0,1); k/=k.sum(-1,keepdims=True); q=k@L[t]; d=np.hypot(q[...,0]-xx,q[...,1]-yy); B=best[lo[1]:hi[1],lo[0]:hi[0]]; m=d<B
            if not m.any(): continue
            B[m]=d[m]; sl=(slice(Y0+lo[1],Y0+hi[1]),slice(X0+lo[0],X0+hi[0])); P[sl][m]=(k@V[t])[m]; f=np.cross(V[t[1]]-V[t[0]],V[t[2]]-V[t[0]]); f=f/max(np.linalg.norm(f),1e-12); N[sl][m]=f; I[sl][m]=n; C[sl][m]=(k@U[t])[m]
    return P,N,I,C
def build(NR=160):
    import bake as B; from lampmap import LAMP,SCREEN,smooth; from page import solid,rs,TriangleMesh; import join as J, relief_pieces as RP
    from multiprocessing import get_context
    t0=time.time(); M=J.both(); J.smaller(M); M.pack(8192); charts(M); P,N,I,C=rows(M); on=I>=0; print('texels',int(on.sum()),round(time.time()-t0,1),'s',flush=True)
    q=np.load(R+'grey/shell.npz'); isl=q['island'][q['tri'][:,0]]; keep=~np.isin(isl,RP.gone()); Ts=q['v'][q['tri'][keep]].astype(np.float32); solids=[p for p in M.parts if p['k']==0]; Tr=np.concatenate([p['v'][p['t']] for p in solids]).astype(np.float32); T=np.concatenate([Ts,Tr])
    d=np.load(R+'grey/light_page.npz'); b=np.load(R+'grey/light_bake.npz'); h,w=d['I'].shape; assert (h,w)==(PAGE,WIDE); K=int(d['I'].max())+1
    tm=np.concatenate([(q['uv'][q['tri'][keep]]*[w,h]),np.concatenate([p['l'][p['t']] for p in solids])+[0,PAGE]]).astype(np.float32); far=np.concatenate([np.full(len(p['t']),p['c'] is None) for p in solids])
    sheet=cv2.resize(M.sheet[...,:3],None,fx=.25,fy=.25,interpolation=cv2.INTER_AREA); paint=B.lin(cv2.remap(sheet,(C[...,0]*.25-.5).astype(np.float32),(C[...,1]*.25-.5).astype(np.float32),cv2.INTER_LINEAR)[...,::-1].astype(np.float32)/255).astype(np.float32); dark=np.array([.42,.33,.24],np.float32); paint[~on]=dark      # the lane's walls: one warm grey for all
    A=B.lin(cv2.resize(cv2.imread(R+'out/_a_done.png'),(w,h),interpolation=cv2.INTER_AREA)[...,::-1].astype(np.float32)/255).astype(np.float32); G0=B.G0
    def scene():
        s=rs.EmbreeScene(); TriangleMesh(s,T.reshape(-1,3,3)); return s
    s=scene(); eyes=q['eyes'].astype(np.float32); rng=np.random.default_rng(2); turned=0      # which side of a part the eyes see: that one is lit
    ids=I[on]; o=np.argsort(ids,kind='stable'); yx=np.argwhere(on)[o]; ids=ids[o]; st=np.r_[0,np.flatnonzero(np.diff(ids))+1,len(ids)]
    for a_,e_ in zip(st[:-1],st[1:]):
        k=yx[rng.integers(a_,e_,24)]; c=P[k[:,0],k[:,1]]; nn=N[k[:,0],k[:,1]]; see=[]
        for sg in(1.,-1.):
            O=np.repeat(c+nn*sg*3e-3,len(eyes),0); D=np.tile(eyes,(len(c),1))-O; Ln=np.linalg.norm(D,axis=1); f=(D*np.repeat(nn,len(eyes),0)).sum(1)*sg>0; hit=np.ones(len(O),bool)
            if f.any(): hit[f]=s.run(O[f].astype(np.float32),(D[f]/Ln[f,None]).astype(np.float32),dists=(Ln[f]-.02).astype(np.float32),query='OCCLUDED')!=-1
            see.append(int((~hit).sum()))
        if see[1]>see[0]: j=yx[a_:e_]; N[j[:,0],j[:,1]]*=-1; turned+=1
    print('parts',len(st)-1,'turned round',turned,round(time.time()-t0,1),'s',flush=True)
    # one page for the tracer: the room's own, and these rows below it. Every texel is its own piece here, for each may face its own way
    num=np.full((HIGH,WIDE),-1,np.int32); num[on]=np.arange(int(on.sum()))+K; G0['P']=np.concatenate([d['P'],P]); G0['I']=np.concatenate([d['I'],num]); G0['N']=np.concatenate([d['N'],N[on]]); G0['paint']=np.concatenate([A,paint]); G0['tm']=tm
    G0['sky']=B.lin(np.array([[.42,.60,.88],[.80,.86,.93]],np.float32)).astype(np.float32); G0['lamp']=np.zeros((PAGE+HIGH,WIDE,4),np.float32); G0['lamp'][:PAGE]=b['lamp']
    def start(): B.G['s']=scene()
    ys,xs=np.nonzero(on); ys=ys+PAGE; CH=30000
    def run(kind,nr):
        t=time.time(); jobs=[(kind,ys[i:i+CH],xs[i:i+CH],i+7,nr) for i in range(0,len(ys),CH)]
        with get_context('fork').Pool(9,initializer=start) as pool: res=list(pool.imap_unordered(B.job,jobs))
        print(kind,nr,round(time.time()-t,1),'s',flush=True); return res
    e=np.zeros((HIGH,WIDE,4),np.float32); f=np.zeros((HIGH,WIDE,4),np.float32); ao=np.ones((HIGH,WIDE),np.float32); env=np.zeros((HIGH,WIDE,3),np.float32)
    for _,y,x,r in run('lamp',64): e[y-PAGE,x]=r
    G0['lamp'][PAGE:]=e
    for _,y,x,(a_,_,c_,l_) in run('gather',NR): ao[y-PAGE,x]=a_; env[y-PAGE,x]=c_; f[y-PAGE,x]=l_
    np.savez(R+'grey/light_relief.npz',P=P,N=N,I=I,lamp=e,lampb=f,ao=ao.astype(np.float16),env=env.astype(np.float16)); print('traced',round(time.time()-t0,1),'s',flush=True); lay()
def lay():
    """from the traced light to the map as the shader reads it (lampmap.py's own steps, for these rows)"""
    from lampmap import LAMP,SCREEN,smooth
    z_=np.load(R+'grey/light_relief.npz'); P,I,e4,f4,ao,env=z_['P'],z_['I'],z_['lamp'],z_['lampb'],z_['ao'].astype(np.float32),z_['env'].astype(np.float32); on=I>=0; b=np.load(R+'grey/light_bake.npz'); pg=np.load(R+'grey/light_page.npz')['I']>=0; G=np.zeros(I.shape+(4,),np.float32)
    for l,L in enumerate(LAMP):
        f=np.minimum(f4[...,l],np.percentile(b['lampb'][...,l][pg],99.95)); f=smooth(f,I,6); e=smooth(e4[...,l],I,1); g=e+f; g[~on]=0
        if l==1:
            s=on&(P[...,0]>-.72)&(P[...,0]<-.64)&(np.abs(z_['N'][...,0])>.9); z,y=P[...,2],P[...,1]; out=np.hypot(np.maximum(np.maximum(SCREEN['z'][0]-z,z-SCREEN['z'][1]),0),np.maximum(np.maximum(SCREEN['y'][0]-y,y-SCREEN['y'][1]),0)); r=np.where(out<=0,1,.55*np.exp(-out/.028)+.10*np.exp(-(out/.22)**2)); zc,yc=np.mean(SCREEN['z']),np.mean(SCREEN['y']); v=.09+.91/(1+((z-zc)/1.25)**2+((y-yc)/.86)**2)**1.6; g=np.where(s,g+SCREEN['k']*r*v/L['k'],g)
        G[...,l]=np.sqrt(np.clip(g/L['most'],0,1)); print(l,'most reached %.2f of %.2f'%(np.percentile(g[on],99.99),L['most']),'median lit',round(float(np.median(g[on&(g>.01)])),3) if (on&(g>.01)).any() else 0)
    air=np.clip(smooth(env@np.array([.2126,.7152,.0722],np.float32),I,6)/.36,0,1)*np.clip(ao*1.15,0,1); code=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,1e-9)**(1/2.4)-.055); inside=(P[...,2]<-7.60)&(P[...,1]>0)
    C=np.dstack([code(np.where(inside,air,1)),code(np.clip(G[...,1]**2+G[...,2]**2,0,1)),code(G[...,0]**2),G[...,3]]).astype(np.float32); near=on.astype(np.uint8)
    for _ in range(3): d_=cv2.dilate(near,np.ones((3,3),np.uint8)); m=(d_>0)&(near==0); w=cv2.blur(near.astype(np.float32),(3,3)); c_=np.dstack([cv2.blur(C[...,k]*near,(3,3)) for k in range(4)]); C[m]=(c_/np.maximum(w,1e-3)[...,None])[m]; near=d_
    C[near==0]=[1,0,0,0]; C[:8,:8]=[1,0,0,0]; top=np.clip(C*255+.5,0,255).astype(np.uint8); page=cv2.imread(R+'out/light_page.png',-1); assert page.shape==(PAGE,WIDE,4); cv2.imwrite(R+'out/light.png',np.concatenate([top,page])); print('out/light.png',(HIGH+PAGE,WIDE))
if __name__=='__main__': lay() if 'lay' in sys.argv else build(int(sys.argv[1]) if len(sys.argv)>1 else 160)
