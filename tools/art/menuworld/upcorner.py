# upcorner.py guide|lay : the corner over the Story painting's upper edge (third bay of the loggia, its wall, the house next door under its eaves). Only the turn between the Story
#   and the Sound looks up there, close by. guide: the page as an eye in that turn sees it, and which of it no painting ever showed; lay: the finished picture back onto the page
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools'); sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light')
from page import *
EYE=dict(eye=[8.06,3.41,-7.315],yaw=92.5,pitch=-29,fov=42,ar=2/3); W_,H_=1024,1536
def rays(w=W_,h=H_,e=EYE):
    B=basis(e); k=np.tan(np.radians(e['fov'])/2); xx,yy=np.meshgrid((np.arange(w)+.5)/w*2-1,1-(np.arange(h)+.5)/h*2); return np.stack([xx*k*e['ar'],yy*k,np.ones_like(xx)],-1).reshape(-1,3)@B.T
def cast(S,q,w=W_,h=H_,e=EYE):
    d=rays(w,h,e); o=np.repeat(np.array([e['eye']],np.float32),len(d),0); r=S.run(o,d.astype(np.float32),output=1); p=r['primID'].astype(int); ok=p>=0; t=q['uv'][q['tri']]*[int(q['size']),int(q['height'])]-.5; uv=np.zeros((len(d),2),np.float32); a=t[p[ok]]; u,v=r['u'][ok][:,None],r['v'][ok][:,None]; uv[ok]=a[:,0]*(1-u-v)+a[:,1]*u+a[:,2]*v
    X=o+d*np.where(ok,r['tfar'],0)[:,None]; return uv.reshape(h,w,2),ok.reshape(h,w),X.reshape(h,w,3),p.reshape(h,w)
def painted(S,X,name='story',edge=.012):
    V=View(name); u,v,z=V.project(X.reshape(-1,3).astype(np.float64)); m=(z>0)&(u>edge)&(u<1-edge)&(v>edge)&(v<1-edge); D=X.reshape(-1,3)-V.e; L=np.linalg.norm(D,axis=1); f=np.flatnonzero(m); r=S.run(np.repeat(np.array([V.e],np.float32),len(f),0),(D[f]/L[f,None]).astype(np.float32),dists=(L[f]-.03).astype(np.float32),query='OCCLUDED'); m[f[r!=-1]]=False; return m.reshape(X.shape[:2])
def settle(src,ref,w):
    """the finished picture onto the page as the same eye sees it: one turn of the whole, then what is left of it, softly, wherever the page is painted already (w)"""
    g=lambda i:cv2.createCLAHE(3,(8,8)).apply(cv2.cvtColor(i,cv2.COLOR_BGR2GRAY)); s=cv2.SIFT_create(9000,contrastThreshold=.01); ka,da=s.detectAndCompute(g(src),None); kb,db=s.detectAndCompute(g(ref),(w*255).astype(np.uint8))
    m=[a for a,b in cv2.BFMatcher().knnMatch(da,db,k=2) if a.distance<.8*b.distance]; A=np.float32([ka[i.queryIdx].pt for i in m]); B=np.float32([kb[i.trainIdx].pt for i in m]); k=np.linalg.norm(A-B,axis=1)<30; A,B=A[k],B[k]
    M,inl=cv2.findHomography(A,B,cv2.USAC_MAGSAC,3.); inl=inl.ravel()>0; h,w_=ref.shape[:2]; o=cv2.warpPerspective(src,M,(w_,h),flags=cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REPLICATE)
    r=B[inl]-cv2.perspectiveTransform(A[inl][None],M)[0]; print('settled on %d of %d marks, left over %.2f px'%(inl.sum(),len(A),np.median(np.linalg.norm(r,axis=1))))
    yy,xx=np.mgrid[0:h,0:w_].astype(np.float32); D=np.zeros((h//8,w_//8,2),np.float32); den=np.full((h//8,w_//8),1e-3,np.float32); gy,gx=np.mgrid[0:h//8,0:w_//8]*8.+4
    for (x,y),q in zip(B[inl],r):
        if np.abs(q).max()>6: continue
        k=np.exp(-((gx-x)**2+(gy-y)**2)/(2*70.**2)).astype(np.float32); D+=k[...,None]*q; den+=k
    D/=np.maximum(den,.4)[...,None]; D=cv2.resize(D,(w_,h),interpolation=cv2.INTER_CUBIC); return cv2.remap(o,xx-D[...,0],yy-D[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
def run(A,pg,q):
    """(after.py, last) onto the page: whatever the Story painting never showed of this corner, and a hand's breadth into what it did. What stays hidden from this eye too keeps its paint and takes the new tone."""
    from eye import Texels,pushpull
    ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); src=cv2.imread(R+'gen/upcorner/laid.png').astype(np.float32); ref=cv2.imread(R+'gen/upcorner/in.png').astype(np.float32); S,_=solid(q); uv,ok,X,p=cast(S,q); m=painted(S,X)&ok
    k=cv2.erode(m.astype(np.uint8),np.ones((9,9),np.uint8)).astype(np.float32); d=np.clip(ref-src,-40,40); a,b=[cv2.GaussianBlur(z,(0,0),26) for z in(d*k[...,None],k)]; low=pushpull(a/np.maximum(b,1e-3)[...,None],(b>.35).astype(np.float32)); low=cv2.GaussianBlur(low,(0,0),26); print('upcorner: the picture was off the page by',np.abs(low).mean((0,1)).round(1)); src=src+low
    share=np.load(R+'grey/light_whose.npz')['share'].astype(np.float32); N['upcorner']=EYE; V=View('upcorner'); VS=View('story'); own=np.zeros((A.shape[0]//4,A.shape[1]//4),np.uint8); tot=0; hidden=0
    for i in np.unique(pg.isl[q['tri'][np.unique(p[p>=0]),0]]):
        T=Texels(pg,i); Xf=T.X.reshape(-1,3); u,v,z=V.project(Xf); infr=(z>.05)&(u>.002)&(u<.998)&(v>.002)&(v<.998)
        if infr.sum()<16: continue
        def sees(e,f):                                                    # is this place open to that eye? (a finger's width before it)
            D=Xf[f]-e; L=np.linalg.norm(D,axis=1); r=S.run(np.repeat(np.array([e],np.float32),len(f),0),(D/L[:,None]).astype(np.float32),dists=(L-.02).astype(np.float32),query='OCCLUDED'); return r==-1
        vis=np.zeros(len(Xf),bool); f=np.flatnonzero(infr); vis[f]=sees(V.e,f); us,vs,zs=VS.project(Xf); e=np.minimum(np.minimum(us,1-us)*3840,np.minimum(vs,1-vs)*2160); st=np.zeros(len(Xf),np.float32); f=np.flatnonzero((zs>.05)&(e>0)); 
        if len(f): st[f]=sees(VS.e,f)*ss(70.,150.,e[f])
        sh=T.X.shape[:2]; st=st.reshape(sh)
        if min(sh)>2:                                                     # what the Story painting only saw along the wall it knows badly: there this picture, which looks at it squarely, knows better
            def thin(x,y): a,b=np.gradient(x.reshape(sh),axis=1),np.gradient(x.reshape(sh),axis=0); c,d_=np.gradient(y.reshape(sh),axis=1),np.gradient(y.reshape(sh),axis=0); e_=a*a+b*b+c*c+d_*d_; dt=np.abs(a*d_-b*c); return np.sqrt(np.maximum((e_-np.sqrt(np.maximum(e_*e_-4*dt*dt,0)))/2,0))
            st=st*ss(.40,.85,thin(us*3840,vs*2160)/np.maximum(thin(u*W_,v*H_),1e-6)).astype(np.float32)
        soft=lambda z_:cv2.GaussianBlur(z_.astype(np.float32),(0,0),.8); vis=vis.reshape(sh); w=soft(vis)*(1-st); w=np.where(vis,w,np.minimum(w,.5)); 
        if (w>.5).sum()<12: continue
        # each texel is as wide as several of the picture's pixels: sixteen looks at it
        x,y=(u*W_-.5).reshape(sh),(v*H_-.5).reshape(sh); gx=[np.gradient(z_,axis=1) if sh[1]>1 else z_*0 for z_ in(x,y)]; gy=[np.gradient(z_,axis=0) if sh[0]>1 else z_*0 for z_ in(x,y)]; new=np.zeros(sh+(3,),np.float32)
        for a_ in(-.375,-.125,.125,.375):
            for b_ in(-.375,-.125,.125,.375): new+=cv2.remap(src,(x+a_*gx[0]+b_*gy[0]).astype(np.float32),(y+a_*gx[1]+b_*gy[1]).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)/16
        old=A[T.sl].astype(np.float32); known=np.clip(w+st,0,1); dif=pushpull((new-old)*(w/np.maximum(w+st,1e-4))[...,None],(known>.6).astype(np.float32)); far=cv2.distanceTransform((w<=.5).astype(np.uint8),cv2.DIST_L2,5)/T.dens; sq=share[np.ix_(np.arange(T.sl[0].start,T.sl[0].stop)//4,np.arange(T.sl[1].start,T.sl[1].stop)//4)]; left=(1-known)*np.exp(-(far/.22)**2)*(1-np.clip(sq*2,0,1)); A[T.sl]=np.clip(old+(new-old)*w[...,None]+cv2.GaussianBlur(dif,(0,0),3)*left[...,None]+.5,0,255).astype(np.uint8)
        tot+=int((w>.5).sum()); hidden+=int((left>.5).sum()); yy,xx=np.nonzero(w>.5); own[(yy+T.sl[0].start)//4,(xx+T.sl[1].start)//4]=255
    cv2.imwrite(R+'out/_up_own.png',own); print('upcorner: %d texels laid, %d hidden from it and toned'%(tot,hidden))
if __name__=='__main__' and sys.argv[1]=='guide':
    q=np.load(R+'grey/shell.npz'); S,_=solid(q); uv,ok,X,p=cast(S,q); A=cv2.imread(R+(sys.argv[2] if len(sys.argv)>2 else 'out/_a_lit.png'))[...,:3]; c=cv2.remap(A,uv[...,0],uv[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); c[~ok]=(235,206,170); m=painted(S,X)&ok
    cv2.imwrite(R+'look/up_page.png',c); k=c.copy(); k[~m&ok]=k[~m&ok]*.5+np.array([200,0,200])*.5; cv2.imwrite(R+'look/up_mask.jpg',np.hstack([c,k])); print('unpainted %.1f%%, nothing solid %.1f%%'%(100*(~m&ok).mean(),100*(~ok).mean()))
if __name__=='__main__' and sys.argv[1]=='settle':
    q=np.load(R+'grey/shell.npz'); S,_=solid(q); uv,ok,X,p=cast(S,q); m=(painted(S,X)&ok).astype(np.uint8); ref=cv2.imread(R+'gen/upcorner/in.png'); o=settle(cv2.imread(R+'gen/upcorner/out.png'),ref,cv2.erode(m,np.ones((9,9)))); cv2.imwrite(R+'gen/upcorner/laid.png',o)
    a=cv2.addWeighted(o,.5,ref,.5,0); d=np.abs(cv2.cvtColor(o,cv2.COLOR_BGR2GRAY).astype(int)-cv2.cvtColor(ref,cv2.COLOR_BGR2GRAY)).astype(np.uint8); cv2.imwrite(R+'look/up_laid.jpg',np.hstack([ref,o,a,cv2.cvtColor(d,cv2.COLOR_GRAY2BGR)*2]))
if __name__=='__main__' and sys.argv[1]=='again':                          # this part alone, on the page as the part before it left it
    from eye import Page
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; A=cv2.imread(R+'out/_a_front.png')[...,:3].copy(); pg=Page(); run(A,pg,q); import importlib, after; [importlib.import_module(n).run(A,pg,q) for n in after.PARTS[after.PARTS.index('upcorner')+1:]]; cv2.imwrite(R+'out/_a_done.png',A)
