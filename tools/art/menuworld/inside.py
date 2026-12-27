# inside.py : the arcade's inner side and the corner beside the film, as one sees them from inside the room. Only the ways off the film (the children's room) look at them squarely: the Films painting sees them
#   along the wall, and its leaves lay drawn out along it. Two pictures, one after the other: 'front' (the arcade, straight on), then 'corner' (both walls at once, so that the ivy is one plant round the corner).
#   guide NAME [PAGE.png]: the page as that eye sees it, and which of it the paintings only ever brushed; settle NAME: the finished picture brought onto the page's own lines; try NAME...: laid on the lit page
#   for a look (out/_in_try.png); run (after.py, last but the column heads): laid on the page
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools'); sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light')
from page import *
import upcorner as U, os
W_,H_=1536,1024; ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
PLATES=dict(front=dict(eye=[2.75,4.25,-12.55],yaw=0.,pitch=1.,fov=58,ar=3/2),corner=dict(eye=[3.0,4.25,-12.8],yaw=-24.,pitch=1.5,fov=57,ar=3/2))
# how far each picture is believed, over the room (what lies past it was painted well already): 1 .. 0 along x
REACH=dict(front=(3.15,3.6),corner=(3.15,3.6))
def thin(x,y): a,b=np.gradient(x,axis=1),np.gradient(x,axis=0); c,d=np.gradient(y,axis=1),np.gradient(y,axis=0); e=a*a+b*b+c*c+d*d; dt=np.abs(a*d-b*c); return np.sqrt(np.maximum((e-np.sqrt(np.maximum(e*e-4*dt*dt,0)))/2,0))
def brushed(S,X,ok,names=('films','sound','options','story')):
    """how well any of the paintings knows what this eye sees: their pixels for one of its own, in the direction that has fewest"""
    best=np.zeros(ok.shape,np.float32)
    for n in names:
        V=View(n); u,v,z=V.project(X.reshape(-1,3).astype(np.float64)); m=U.painted(S,X,n)&ok; best=np.maximum(best,np.where(m,thin((u*3840).reshape(ok.shape),(v*2160).reshape(ok.shape)),0))
    return best
def rimless(m,Z,on,far=.15,r=6):
    """a surface (m) without its last pixels wherever something else stands well before it or well behind: there lie the painter's line, up to five pixels beside the solid's edge, and what shows past it. on: how far off the surface itself would be at every pixel"""
    g=~m&(np.abs(Z-on)>far); return m&(cv2.dilate(g.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)))==0)
def alone(src,m):
    """the picture with nothing in it but one surface (m): past its rim the paint goes on, turned back on itself"""
    h,w=m.shape; _,lb=cv2.distanceTransformWithLabels((~m).astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); o=np.flatnonzero(m.ravel()); of=np.zeros(lb.max()+1,int); of[lb.ravel()[o]]=o; Q=of[lb]; yy,xx=np.mgrid[0:h,0:w]; y,x=2*(Q//w)-yy,2*(Q%w)-xx; ok=(x>=0)&(x<w)&(y>=0)&(y<h); ok&=m[np.clip(y,0,h-1),np.clip(x,0,w-1)]; return src.reshape(-1,3)[np.where(ok,np.clip(y,0,h-1)*w+np.clip(x,0,w-1),Q)]
C0=(1.12,4.55,1.35); RIM={0:'arch',1:'arch',2:'arch',4:(-.23,),5:(2.47,2.92),6:(-.33,),13:(-.33,)}     # the arrises of each sheet (reroom.py's order): the arch, or an upright at x
def rims(A,pg,q,laid):
    """after both pictures: what neither could see is filled from beside it, and each arris is drawn along the solid's own edge, worn light and with a thin dark line, as on the third pier (arris.py)"""
    from eye import pushpull
    from sheet import Sheet
    from arris import rim
    for k,w in laid.items():
        T=Sheet(pg,q,k); c=A[T.sl].astype(np.float32); gap=T.own&(w<.5)
        if k!=13 and (w[T.own]>.5).mean()>.25 and gap.any(): f=pushpull(c,(w>.9).astype(np.float32)*T.own); g=cv2.GaussianBlur(gap.astype(np.float32),(0,0),1.)[...,None]; g=np.where(gap[...,None],np.maximum(g,.6),g*.0); c=c*(1-g)+f*g
        if k in RIM:
            x,y=T.X[...,0],T.X[...,1]
            if RIM[k]=='arch':                                          # the solid's arch is made of straight pieces: the way to the nearest of them
                P=np.unique(np.round(q['v'][(q['sheet']==k)&(np.abs(np.hypot(q['v'][:,0]-C0[0],q['v'][:,1]-C0[1])-C0[2])<4e-3)][:,:2].astype(np.float64),4),axis=0); P=P[np.argsort(np.arctan2(P[:,1]-C0[1],P[:,0]-C0[0]))]; d=np.full(x.shape,9.)
                for a_,b_ in zip(P[:-1],P[1:]): e=b_-a_; t=np.clip(((x-a_[0])*e[0]+(y-a_[1])*e[1])/(e@e),0,1); d=np.minimum(d,np.hypot(x-a_[0]-t*e[0],y-a_[1]-t*e[1]))
            else: d=np.min([np.abs(x-e) for e in RIM[k]],0)
            c=c*rim(np.maximum(d-.002,0),T.X,.50,.0046)
        A[T.sl]=np.clip(c+.5,0,255).astype(np.uint8); T.margin(A)
def outer(A,pg,q):
    """the first arch's left side, its last four centimetres to the street: the Films painting has sky and leaves there, its own edge lay a finger further in. The reveal's own paint goes on to the edge"""
    from eye import Texels
    from arris import rim
    n=0; v=q['v']; W,H=int(q['size']),int(q['height'])
    for i in np.unique(q['island'][q['tri'][q['group']==0]]):
        k=np.flatnonzero(q['island']==i); a,b=v[k].min(0),v[k].max(0); nn=q['n'][k[0]]
        if abs(nn[2])>.05 or a[0]<-.24 or b[0]>1.13 or a[1]<2.1 or b[1]>5.95 or a[2]<-8.43 or b[2]<-7.86 or b[2]>-7.78 or b[2]-a[2]<.4: continue
        T=Texels(pg,int(i)); M,*_=np.linalg.lstsq(np.c_[v[k],np.ones(len(k))].astype(np.float64),q['uv'][k]*[W,H]-.5,rcond=None); X=T.X.copy(); e=0.; z=X[...,2].copy(); z0=-7.887 if b[2]>-7.82 else -7.897; end=float(b[2]); X[...,2]=np.where(z>z0,2*z0-z,z)+e; o=(np.c_[X.reshape(-1,3),np.ones(X.shape[0]*X.shape[1])]@M).reshape(X.shape[:2]+(2,)).astype(np.float32); c=cv2.remap(A,o[...,0],o[...,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); w=np.clip((z-z0)/.008,0,1)[...,None]; c=A[T.sl]*(1-w)+c*w; c=c*rim(np.maximum(end-z,0),T.X,.42,.0046); A[T.sl]=np.clip(c+.5,0,255).astype(np.uint8); n+=1
    print('outer: %d pieces of the first arch carry their paint to the street'%n)
def lay_plate(A,pg,q,S,name,own=None,laid=None):
    from eye import Texels,pushpull
    from sheet import Sheet
    E=PLATES[name]; src=cv2.imread(R+f'gen/inside/{name}_laid.png').astype(np.float32); ref=cv2.imread(R+f'gen/inside/{name}_in.png').astype(np.float32); uv,ok,X,p=U.cast(S,q,W_,H_,E); best=brushed(S,X,ok); far=ss(REACH[name][0],REACH[name][1],X[...,0])
    # the picture's own tone, against the page wherever the page was painted well: only its slow part
    k=np.maximum(ss(1.0,1.8,best),far)*ok; k=cv2.erode(k.astype(np.float32),np.ones((9,9),np.uint8)); d=np.clip(ref-src,-60,60); a,b=[cv2.GaussianBlur(z,(0,0),30) for z in(d*k[...,None],k)]; low=pushpull(a/np.maximum(b,1e-3)[...,None],(b>.25).astype(np.float32)); low=cv2.GaussianBlur(low,(0,0),40); src=np.clip(src+low,0,255); Z=np.where(ok,np.linalg.norm(X-np.array(E['eye']),axis=-1),30.); ray=U.rays(W_,H_,E).reshape(H_,W_,3); ray=ray/np.linalg.norm(ray,axis=-1,keepdims=True); whose=np.where(ok,pg.isl[q['tri'][np.maximum(p,0),0]],-1); print(name,': off the page by',np.round(low.reshape(-1,3).mean(0),1),'(blue green red)')
    N['inside']=E; V=View('inside'); VF=View('films'); tot=0
    todo=[Sheet(pg,q,k) for k in range(int(q['sheet'].max())+1)]; done=np.unique(np.concatenate([t.isles for t in todo])); todo+=[Texels(pg,i) for i in np.setdiff1d(np.unique(pg.isl[q['tri'][np.unique(p[p>=0]),0]]),done)]
    for T in todo:
        Xf=T.X.reshape(-1,3); sh=T.X.shape[:2]; n_=T.N.reshape(-1,3) if hasattr(T,'N') else np.broadcast_to(T.n,Xf.shape)
        if min(sh)<=2 or n_[0,1]>.7 and Xf[:,1].max()<2.3 or Xf[:,2].min()>-7.6: continue       # not the floor (paving), and nothing outside
        u,v,z=V.project(Xf); D=Xf-V.e; L=np.linalg.norm(D,axis=1); co=np.abs((D*n_).sum(1))/L; infr=(z>.05)&(u>.003)&(u<.997)&(v>.003)&(v<.997)&(co>.12)
        if infr.sum()<16: continue
        def sees(e,f): D=Xf[f]-e; L=np.linalg.norm(D,axis=1); r=S.run(np.repeat(np.array([e],np.float32),len(f),0),(D/L[:,None]).astype(np.float32),dists=(L-.02).astype(np.float32),query='OCCLUDED'); return r==-1
        vis=np.zeros(len(Xf),bool); f=np.flatnonzero(infr); vis[f]=sees(V.e,f); st=np.zeros(len(Xf),np.float32); us,vs,zs=VF.project(Xf); e=np.minimum(np.minimum(us,1-us)*3840,np.minimum(vs,1-vs)*2160); f=np.flatnonzero((zs>.05)&(e>0))
        if len(f): st[f]=sees(VF.e,f)*ss(40.,110.,e[f])
        st=st.reshape(sh)*ss(.9,1.7,thin((us*3840).reshape(sh),(vs*2160).reshape(sh))/np.maximum(thin((u*W_).reshape(sh),(v*H_).reshape(sh)),1e-6)).astype(np.float32); vis=vis.reshape(sh)
        w=cv2.GaussianBlur(vis.astype(np.float32),(0,0),.8)*(1-st); w=np.where(vis,w,np.minimum(w,.5))*(1-ss(REACH[name][0],REACH[name][1],T.X[...,0])); e=np.minimum(np.minimum(u,1-u)*W_,np.minimum(v,1-v)*H_).reshape(sh); w=(w*ss(3.,26.,e)).astype(np.float32) if name=='corner' else w.astype(np.float32)
        if (w>.5).sum()<12: continue
        flat=np.abs(n_@n_[0]).min()>.9999; own_=(np.abs((X-Xf[0])@n_[0])<.004)&ok if flat else np.isin(whose,T.isles)
        if own_.sum()<40: continue
        if flat: c_=ray@n_[0]; on=np.clip(((Xf[0]-V.e)@n_[0])/np.where(np.abs(c_)<1e-6,1e-6,c_),-1,60)
        else: _,lb=cv2.distanceTransformWithLabels((~own_).astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); o_=np.flatnonzero(own_.ravel()); of=np.zeros(lb.max()+1,int); of[lb.ravel()[o_]]=o_; on=Z.ravel()[of[lb]]
        own_=rimless(own_,Z,on)
        if own_.sum()<40: continue
        mine=alone(src,own_)
        x,y=(u*W_-.5).reshape(sh),(v*H_-.5).reshape(sh); gx=[np.gradient(z_,axis=1) for z_ in(x,y)]; gy=[np.gradient(z_,axis=0) for z_ in(x,y)]; new=np.zeros(sh+(3,),np.float32)
        for a_ in(-.375,-.125,.125,.375):
            for b_ in(-.375,-.125,.125,.375): new+=cv2.remap(mine,(x+a_*gx[0]+b_*gy[0]).astype(np.float32),(y+a_*gx[1]+b_*gy[1]).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)/16
        old=A[T.sl].astype(np.float32); A[T.sl]=np.clip(old+(new-old)*w[...,None]+.5,0,255).astype(np.uint8); tot+=int((w>.5).sum())
        if hasattr(T,'margin'):
            T.margin(A)
            if laid is not None: laid[T.k]=1-(1-laid.get(T.k,np.zeros(sh,np.float32)))*(1-w)
        if own is not None: yy,xx=np.nonzero(w>.5); own[(yy+T.sl[0].start)//4,(xx+T.sl[1].start)//4]=255
    print(name,': %d texels laid'%tot)
def run(A,pg,q):
    S,_=solid(q); f=R+'out/_up_own.png'; own=cv2.imread(f,0)
    laid={}
    for n in PLATES: lay_plate(A,pg,q,S,n,own,laid)
    rims(A,pg,q,laid); outer(A,pg,q)
    cv2.imwrite(f,own)
if __name__=='__main__' and sys.argv[1]=='guide':
    n=sys.argv[2]; q=np.load(R+'grey/shell.npz'); S,_=solid(q); uv,ok,X,p=U.cast(S,q,W_,H_,PLATES[n]); A=cv2.imread(R+(sys.argv[3] if len(sys.argv)>3 else 'out/_a_lit.png'))[...,:3]; c=cv2.remap(A,uv[...,0],uv[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); c[~ok]=(235,206,170)
    best=brushed(S,X,ok); k=c.copy(); b=ok&(best<.9); k[b]=k[b]*.45+np.array([200,0,200])*.55; cv2.imwrite(R+'look/in_page.png',c); cv2.imwrite(R+'look/in_mask.jpg',np.hstack([c,k])); print('thin %.1f%%  open %.1f%%'%(100*b.mean(),100*(~ok).mean()))
if __name__=='__main__' and sys.argv[1]=='settle':
    n=sys.argv[2]; q=np.load(R+'grey/shell.npz'); S,_=solid(q); uv,ok,X,p=U.cast(S,q,W_,H_,PLATES[n]); ref=cv2.imread(R+f'gen/inside/{n}_in.png'); m=((brushed(S,X,ok)>.7)|(X[...,0]>3.2))&ok; o=U.settle(cv2.imread(R+f'gen/inside/{n}_out.png'),ref,cv2.erode(m.astype(np.uint8),np.ones((5,5)))); cv2.imwrite(R+f'gen/inside/{n}_laid.png',o)
    a=cv2.addWeighted(o,.5,ref,.5,0); d=np.abs(cv2.cvtColor(o,cv2.COLOR_BGR2GRAY).astype(int)-cv2.cvtColor(ref,cv2.COLOR_BGR2GRAY)).astype(np.uint8); cv2.imwrite(R+'look/in_laid.jpg',np.vstack([np.hstack([ref,o]),np.hstack([a,cv2.cvtColor(d,cv2.COLOR_GRAY2BGR)*2])]))
if __name__=='__main__' and sys.argv[1]=='try':
    from eye import Page
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; S,_=solid(q); A=cv2.imread(R+'out/_a_lit.png')[...,:3].copy(); pg=Page(); import carry; carry.run(A,pg,q); laid={}; [lay_plate(A,pg,q,S,n,None,laid) for n in sys.argv[2:]]; rims(A,pg,q,laid); outer(A,pg,q); cv2.imwrite(R+'out/_in_try.png',A,[cv2.IMWRITE_PNG_COMPRESSION,1])
