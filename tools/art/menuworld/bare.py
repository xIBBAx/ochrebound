# bare.py (after.py, last) : what the magic lantern, its table and the stool hide from the painter: the foot of the end wall, the corner, the pilaster, the floor. Whoever comes back from the film in the children's room walks
#   round them and sees it. It had been filled in softly, and the lantern stood on the wall behind itself like a ghost. One picture of the corner with the things taken away, laid only where they stood; the floor changes over
#   from tile to tile, never inside one, and is dark round the feet that stand on it.  guide: the page as that eye sees it, without the things; settle: the finished picture onto the page's own lines
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools'); sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light')
from page import *
import upcorner as U
W_,H_=1536,1024; EYE=dict(eye=[6.4,4.0,-10.0],yaw=-129.,pitch=12.,fov=31,ar=1.5); ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def things(pg):
    from eye import inside
    from lantern import BOX
    return [inside(pg,a,b,('wood','brass','dark')) for a,b in BOX]
def empty(q,I):                                                           # the solid without them
    k=~np.isin(q['island'][q['tri'][:,0]],I); return {**q,**{n:q[n][k] for n in('tri','group','page','mat','low','spur','yard')}}
def open_to(S,e,X,gap=.02):                                               # is each of these places open to that eye?
    D=X-e; L=np.linalg.norm(D,axis=1); return S.run(np.repeat(np.asarray(e,np.float32)[None],len(X),0),(D/L[:,None]).astype(np.float32),dists=(L-gap).astype(np.float32),query='OCCLUDED')==-1
def known(S,X,ok,edge=.012):
    V=View('films'); u,v,z=V.project(X.reshape(-1,3).astype(np.float64)); m=(z>0)&(u>edge)&(u<1-edge)&(v>edge)&(v<1-edge)&ok.ravel(); f=np.flatnonzero(m); m[f]=open_to(S,V.e,X.reshape(-1,3)[f],.03); return m.reshape(ok.shape)
def membrane(d,k,f=4):
    """what is known (k) of a slow difference d goes on over what is not, as a skin stretched from edge to edge: no step where the one meets the other. (The light in the air before the lens is painted on the wall behind it, too.)"""
    from scipy.sparse import coo_matrix; from scipy.sparse.linalg import spsolve
    h,w=k.shape[0]//f,k.shape[1]//f; a=cv2.resize(k.astype(np.float32),(w,h),interpolation=cv2.INTER_AREA); b=cv2.resize(d*k[...,None],(w,h),interpolation=cv2.INTER_AREA)/np.maximum(a,1e-3)[...,None]; fix=a>.6; n=np.full((h,w),-1); yy,xx=np.nonzero(~fix); n[yy,xx]=np.arange(len(yy)); r,c,v=[],[],[]; B=np.zeros((len(yy),3)); g=np.zeros(len(yy))
    for dy,dx in((0,1),(0,-1),(1,0),(-1,0)):
        y,x=yy+dy,xx+dx; ok=(y>=0)&(y<h)&(x>=0)&(x<w); g+=ok; q=np.flatnonzero(ok); m=n[y[q],x[q]]; i_=m>=0; r+=[q[i_]]; c+=[m[i_]]; v+=[np.full(i_.sum(),-1.)]; z=q[~i_]; B[z]+=b[y[z],x[z]]
    r+=[np.arange(len(yy))]; c+=[np.arange(len(yy))]; v+=[g+1e-6]; M=coo_matrix((np.concatenate(v),(np.concatenate(r),np.concatenate(c))),shape=(len(yy),)*2).tocsc(); o=b.copy(); o[yy,xx]=np.stack([spsolve(M,B[:,t]) for t in range(3)],-1); return cv2.resize(o.astype(np.float32),(k.shape[1],k.shape[0]),interpolation=cv2.INTER_CUBIC)
def run(A,pg,q):
    from eye import Texels,pushpull,bounds
    import sheets
    I=things(pg); every=sum(I,[]); full,_=solid(q); q0=empty(q,every); S,_=solid(q0); src=cv2.imread(R+'gen/inside/bare_laid.png').astype(np.float32); uv,ok,X,p=U.cast(S,q0,W_,H_,EYE); m=known(full,X,ok)
    V_=View('films'); us,vs,_z=V_.project(X.reshape(-1,3).astype(np.float64)); own_=cv2.remap(cv2.imread(R+'out/films.png')[...,:3].astype(np.float32),(us*3840-.5).reshape(H_,W_).astype(np.float32),(vs*2160-.5).reshape(H_,W_).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)      # what he painted there himself, not the page's copy of it: that had been shaded round the lantern
    k=cv2.erode(m.astype(np.uint8),np.ones((13,13),np.uint8)).astype(np.float32); d=np.clip(own_-src,-90,90); a_,b_=[cv2.GaussianBlur(z,(0,0),7) for z in(d*k[...,None],k)]; low=membrane(a_/np.maximum(b_,1e-3)[...,None],(k>0)&(b_>.3)); src=np.clip(src+low,0,255); print('bare: off the page by',np.round(low.reshape(-1,3).mean(0),1),'(blue green red)')
    f_=R+'out/_up_own.png'; own=cv2.imread(f_,0); N['bare']=EYE; V=View('bare'); VF=View('films'); tot=0
    G=np.zeros((1100,1300),np.uint8)                                      # where they stand on the floor, 250 texels a metre from (1.5, -13.5)
    for J in I[:2]:
        for i in J:
            P=pg.v[pg.order[pg.st[i]:pg.st[i+1]]]; P=P[P[:,1]<2.16]
            if len(P)>=2: cv2.polylines(G,[np.round((P[[P[:,0].argmin(),P[:,0].argmax()]][:,[0,2]]-[1.5,-13.5])*250).astype(np.int32)],False,1,3)
    gap=cv2.distanceTransform(1-G,cv2.DIST_L2,5)/250.
    for i in np.unique(pg.isl[q0['tri'][np.unique(p[p>=0]),0]]):
        T=Texels(pg,int(i)); Xf=T.X.reshape(-1,3); sh=T.X.shape[:2]; u,v,z=V.project(Xf); D=Xf-V.e; co=np.abs(D@T.n)/np.linalg.norm(D,axis=1); infr=(z>.05)&(u>.004)&(u<.996)&(v>.004)&(v<.996)&(co>.10)
        if infr.sum()<16 or min(sh)<=2: continue
        f=np.flatnonzero(infr); vis=np.zeros(len(Xf),bool); vis[f]=open_to(S,V.e,Xf[f]); us,vs,zs=VF.project(Xf); inf=(zs>.05)&(us>0)&(us<1)&(vs>0)&(vs<1); f=np.flatnonzero(inf); hid=np.zeros(len(Xf),bool); hid[f]=~open_to(full,VF.e,Xf[f])&open_to(S,VF.e,Xf[f]); hid=hid.reshape(sh)
        if (hid&vis.reshape(sh)).sum()<12: continue
        flat=abs(T.n[1])>.9 and abs(T.X[...,1].mean()-2.15)<.02; r=max(int(round(.022*T.dens)),2); el=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1))
        if flat:                                                          # whole tiles
            c=np.stack(sheets.cells(T.X[...,0],T.X[...,2]),-1); ids=np.floor(c).astype(int); ids=ids-ids.reshape(-1,2).min(0); key=ids[...,0]*1000+ids[...,1]; n=int(key.max())+1; big=np.bincount(key.ravel(),minlength=n); some=np.bincount(key.ravel(),hid.ravel().astype(float),minlength=n)/np.maximum(big,1); w=(some[key]>.03).astype(np.float32); w=cv2.GaussianBlur(w,(0,0),max(.004*T.dens,.7))
        else: w=1-ss(.05,.20,cv2.distanceTransform((~hid).astype(np.uint8),cv2.DIST_L2,5)/T.dens); w=cv2.GaussianBlur(np.maximum(w,hid).astype(np.float32),(0,0),1.)      # and softly into what he painted
        vs_=cv2.GaussianBlur(vis.reshape(sh).astype(np.float32),(0,0),.8); e=(np.minimum(np.minimum(u,1-u)*W_,np.minimum(v,1-v)*H_)).reshape(sh); w=w*np.where(vis.reshape(sh),vs_,0)*ss(4.,30.,e); w=w.astype(np.float32)
        x,y=(u*W_-.5).reshape(sh),(v*H_-.5).reshape(sh); gx=[np.gradient(z_,axis=1) for z_ in(x,y)]; gy=[np.gradient(z_,axis=0) for z_ in(x,y)]; new=np.zeros(sh+(3,),np.float32)
        for a_ in(-.375,-.125,.125,.375):
            for b_ in(-.375,-.125,.125,.375): new+=cv2.remap(src,(x+a_*gx[0]+b_*gy[0]).astype(np.float32),(y+a_*gx[1]+b_*gy[1]).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)/16
        if flat: d_=cv2.remap(gap,((T.X[...,0]-1.5)*250).astype(np.float32),((T.X[...,2]+13.5)*250).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT,borderValue=9.); new=new*(1-.45*np.exp(-d_/.02)-.16*np.exp(-d_/.09))[...,None]
        old=A[T.sl].astype(np.float32); A[T.sl]=np.clip(old+(new-old)*w[...,None]+.5,0,255).astype(np.uint8); tot+=int((w>.5).sum()); yy,xx=np.nonzero(w>.5); own[(yy+T.sl[0].start)//4,(xx+T.sl[1].start)//4]=255; print('  %d %s %.0f%%'%(i,T.mat,100*(w>.5).mean()),T.P.min(0).round(2),T.P.max(0).round(2))
    cv2.imwrite(f_,own); print('bare: %d texels laid'%tot)
if __name__=='__main__':
    from eye import Page
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; pg=Page(); full,_=solid(q); q0=empty(q,sum(things(pg)[:2],[])); S,_=solid(q0); uv,ok,X,p=U.cast(S,q0,W_,H_,EYE); m=known(full,X,ok)
    if sys.argv[1]=='guide':
        A=cv2.imread(R+(sys.argv[2] if len(sys.argv)>2 else 'out/_a_lit.png'))[...,:3]; c=cv2.remap(A,uv[...,0],uv[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); c[~ok]=(235,206,170); cv2.imwrite(R+'look/bare_in.png',c); o=c.copy(); o[~m]=o[~m]*.5+np.array([200,0,200])*.5; cv2.imwrite(R+'look/bare_mask.jpg',np.hstack([c,o]))
    if sys.argv[1]=='settle':
        ref=cv2.imread(R+'gen/inside/bare_in.png'); o=U.settle(cv2.imread(R+'gen/inside/bare_out.png'),ref,cv2.erode(m.astype(np.uint8),np.ones((9,9)))); cv2.imwrite(R+'gen/inside/bare_laid.png',o); a=cv2.addWeighted(o,.5,ref,.5,0); d=np.abs(cv2.cvtColor(o,cv2.COLOR_BGR2GRAY).astype(int)-cv2.cvtColor(ref,cv2.COLOR_BGR2GRAY)).astype(np.uint8); cv2.imwrite(R+'look/bare_laid.jpg',np.vstack([np.hstack([ref,o]),np.hstack([a,cv2.cvtColor(d,cv2.COLOR_GRAY2BGR)*2])]))
    if sys.argv[1]=='try': A=cv2.imread(R+sys.argv[2])[...,:3].copy(); run(A,pg,q); cv2.imwrite(R+'out/_bare_try.png',A,[cv2.IMWRITE_PNG_COMPRESSION,1])
