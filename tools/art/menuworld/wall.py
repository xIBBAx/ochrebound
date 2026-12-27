# wall.py (after.py) : the low wall under the sills and the sills' front edges, from the picture that was painted squarely on to them (up/sill.png), where the
#   mid-turn stills (patch.py's FORCE) had left blurred patches. West of x 3.5 the Films painting shows the wall, and the two meet along the plaster's own marks.
from eye import *
X0,X1=3.62,8.76                                                           # what the picture shows clear of the leaves at its left edge
LOW=np.array([(3.7,47),(4.0,50),(4.35,56),(5.07,60),(5.75,66),(6.0,72),(6.5,80),(7.0,90),(7.45,97),(8.2,104),(8.85,108)],float)      # the dark line under the slab as the painter drew it: mm under y 3.07, on the slab's own front
def reach(x):                                                             # any place along the loggia to a place the picture shows, a bay and three quarters off, never side by side with itself
    x=np.where(x<X0,x+4.55,x); x=np.where(x>8.40,np.where(x>8.80,x-4.9,x-1.9),x); return np.where(x>X1,x-1.9,x)
def run(A,pg,q):
    V=View('sill'); im=cv2.imread(R+'up/sill.png').astype(np.float32); S=np.array([im.shape[1],im.shape[0]]); G=lambda a,s:cv2.GaussianBlur(a,(0,0),s)
    def at(x,y,z): P=np.stack([x,y,np.full_like(x,z)],-1); u,v,_=V.project(P); return look(im,(u*S[0]-.5),(v*S[1]-.5))
    F=View('films'); fi=cv2.imread(R+'up/films.png').astype(np.float32); fs=np.array([fi.shape[1],fi.shape[0]])
    def films(x,y,z): u,v,d=F.project(np.stack([x,y,np.full_like(x,z)],-1)); return look(fi,u*fs[0]-.5,v*fs[1]-.5),(u>.004)&(u<.996)&(v<.996)
    med=lambda a:np.median(a.reshape(-1,3),0); gx,gy=np.meshgrid(np.arange(3.05,3.35,.004),np.arange(2.45,2.8,.004)); hx,hy=np.meshgrid(np.arange(3.70,4.0,.004),np.arange(2.62,2.85,.004)); gain=med(films(gx,gy,-8.35)[0])/med(at(hx,hy,-8.35)); print('sill picture to the Films painting',gain.round(2))
    # the wall
    P=Plane(pg,2,-8.35,2.92,11.92,2.15,2.95,430); top=3.07-np.interp(6.2+(reach(P.A)-6.2)/1.1047,LOW[:,0],LOW[:,1])/1000; top=4.35+(top-4.35)*1.1047-.012; y=(2.15+(P.B-2.15)*(top-2.15)/.8).astype(np.float32); st=lambda t:(lambda k:k*k*(3-2*k))(np.clip(t,0,1)); u,_,_=V.project(np.stack([P.A,y,np.full_like(P.A,-8.35)],-1)); w=st((u-.004)/.02)*np.maximum(st((P.A-3.53)/.03),st((2.70-P.B)/.03))      # as painted, but for the leaves at the picture's edge
    new=np.clip((at(reach(P.A).astype(np.float32),y,-8.35)*(1-w[...,None])+at(P.A,y,-8.35)*w[...,None]*(P.A<8.40)[...,None]+at(reach(P.A).astype(np.float32),y,-8.35)*(w*(P.A>=8.40))[...,None])*gain,0,255)
    f,ok=films(P.A,P.B,-8.35); edge=np.where(ok,P.A,0).max(1)[:,None]; j1=int((3.52-2.92)*430); x_=P.A[:,:j1]; cost=np.abs(G(new[:,:j1].astype(np.float32),1.5)-G(f[:,:j1],1.5)).sum(-1)+1e5*((x_>edge-.02)|(x_<edge-.28)); cut=seam(cost.T); new=np.where((np.arange(P.w)[None]<cut[:,None])[...,None],f,new)
    d=2.95-P.B; new=new*((1-.42*np.exp(-(d/.28)**1.5))*(1-.25*np.exp(-(P.B-2.15)/.07)))[...,None]      # under a slab that stands out a foot, and where it meets the floor
    dim=np.array([.74,.71,.74],np.float32); new*=1-(1-dim)*st((P.A-4.7)/1.7)[...,None]                             # east of there no film wall lights it: the shade the Options painting gives this side of the sill
    pier=np.zeros((P.h,P.w),bool)
    for a_ in(5.62,8.77): pier|=(P.A>a_-.002)&(P.A<a_+.452)
    P.write(A,new.astype(np.float32),np.where(pier,st((2.93-P.B)/.20),1.).astype(np.float32))      # a pier goes on up: its own paint takes over
    # the slab's front, its worn upper rim included
    P=Plane(pg,2,-8.62,2.92,11.92,2.95,3.05,900); x=np.where(P.A<3.82,P.A+4.35,reach(P.A)).astype(np.float32); lo=3.07-np.interp(x[0],LOW[:,0],LOW[:,1])/1000; t=(P.B-2.95)/.10; ys=lo+.003+t*.083; new=at(x,ys.astype(np.float32),-8.62); O=View('options'); oi=cv2.imread(R+'up/options.png').astype(np.float32); u,v,_=O.project(np.stack([P.A,P.B,np.full_like(P.A,-8.62)],-1)); own=look(oi,u*oi.shape[1]-.5,v*oi.shape[0]-.5); see=np.clip(np.minimum(np.minimum(u,1-u)*1.78,1-v)/.02,0,1)*np.clip((P.A-6.12)/.1,0,1); r=slice(int(.3*P.h),int(.8*P.h)); L=lambda a,k:pushpull(cv2.resize(a*k[...,None],(P.w//40,1),interpolation=cv2.INTER_AREA)/np.maximum(cv2.resize(k,(P.w//40,1),interpolation=cv2.INTER_AREA),1e-3)[...,None],(cv2.resize(k,(P.w//40,1),interpolation=cv2.INTER_AREA)>.3).astype(np.float32))
    k=(see>.9).astype(np.float32); to=np.median(own[r][see[r]>.95].reshape(-1,3),0); a=G(cv2.resize(new[r],(P.w//30,1),interpolation=cv2.INTER_AREA),6); a=cv2.resize(a,(P.w,1)); c=G(cv2.resize(own[r]*k[r][...,None],(P.w//30,1),interpolation=cv2.INTER_AREA),4)+to*.02; c/=G(cv2.resize(k[r],(P.w//30,1),interpolation=cv2.INTER_AREA),4)[...,None]+.02; c=cv2.resize(c,(P.w,1)); far=np.clip((6.07-P.A)/2.5,0,1)[...,None]; far=np.where(P.A[...,None]<5.9,np.maximum(far,.75),0); m_=np.median(new,(0,1)); new=np.minimum(new,m_*1.35); new=np.clip(new*((c/np.maximum(a,1))*(1-far)+gain*.97*far),0,255); print('slab front to the Options painting',(to/np.median(a.reshape(-1,3),0)).round(2))
    P.write(A,(new*(1-see[...,None])+own*see[...,None]).astype(np.float32),np.ones((P.h,P.w),np.float32)); front=to
    # the slab's ends against the piers, and its underside: the front's own stone, further from the light
    for i in inside(pg,(2.4,2.94,-8.63),(12.4,3.06,-7.78),('plaster','stone')):
        T=Texels(pg,i)
        if abs(T.n[0])>.9: k_=.75 if T.P[0,0]<5.9 else 0.; lay(A,T,np.clip(at(np.clip(6.3+(T.X[...,2]+8.62),6.15,8.1).astype(np.float32),(2.990+(T.X[...,1]-2.95)*.8).astype(np.float32),-8.62)*(front/np.median(a.reshape(-1,3),0)*(1-k_)+gain*k_)*.88,0,255))
        elif T.n[1]>.9 or (T.n[1]<-.9 and T.P[:,1].max()<2.96): lay(A,T,np.broadcast_to(front*.55,T.X.shape).astype(np.float32))
