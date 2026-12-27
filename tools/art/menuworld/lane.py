# lane.py (after quay.py) : the lane under the loggia is one lane. The Options painting shows its middle, the picture painted over the game's own
#   wider look down at it (m_ow) carries the same stones on past that painting's frame; further off it is what the other paintings show. They are
#   joined stone by stone, along the path where they differ least, and over some metres the far ones are drawn to the middle's own light.
# in: out/_a_{col,ok,fine}.png up/options.png up/m_ow.png   out: the same three; out/_lane.jpg
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *; from dome import pushpull
PM=190.; X0,X1,Z0,Z1=-4.,17.,-7.85,-.08; dry='--dry' in sys.argv
q=np.load(R+'grey/shell.npz'); W=int(q['size']);H=int(q['height']); v,uv,n,t,gr,isl,mt=[q[k] for k in('v','uv','n','tri','group','island','mat')]; ms=[str(x) for x in q['mats']]
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tm=np.zeros(isl.max()+1,int); tm[isl[t[:,0]]]=mt
h,w=int((Z1-Z0)*PM),int((X1-X0)*PM); zz,xx=np.mgrid[0:h,0:w].astype(np.float32); X=X0+(xx+.5)/PM; Z=Z1-(zz+.5)/PM; TOP=[]
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3 or ms[tm[i]] not in('cob','water') or abs(n[idx[0]][1])<.7: continue
    P=v[idx].astype(np.float64)
    if not -.85<P[:,1].mean()<-.7 or P[:,0].max()<X0 or P[:,0].min()>X1 or P[:,2].min()>Z1: continue
    TOP.append((i,P,uv[idx]*[W,H]-.5,ms[tm[i]]))
TOP.sort(key=lambda s:s[3]!='cob')                                        # the water lies over the stones
def rect(img):
    out=np.zeros((h,w)+img.shape[2:],np.float32)
    for i,P,U,m in TOP:
        a=(X>=P[:,0].min())&(X<=P[:,0].max())&(Z>=P[:,2].min())&(Z<=P[:,2].max())
        if not a.any(): continue
        r=np.nonzero(a.any(1))[0]; c=np.nonzero(a.any(0))[0]; s=(slice(r[0],r[-1]+1),slice(c[0],c[-1]+1)); K,*_=np.linalg.lstsq(np.c_[P[:,0],P[:,2],np.ones(len(P))],U,rcond=None); p=np.stack([X[s],Z[s],np.ones_like(X[s])],-1)@K; out[s]=cv2.remap(img,p[...,0].astype(np.float32),p[...,1].astype(np.float32),cv2.INTER_LINEAR if img.ndim>2 else cv2.INTER_NEAREST)
    return out
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); K_=cv2.imread(R+'out/_a_fine.png',0)
B=rect(A); Bk=rect(C)>128; water=(Z<-3.6)&(Z>-4.4); Q=np.stack([X,np.where(water,-.78,-.8),Z],-1)
G=lambda q,s:cv2.GaussianBlur(q,(0,0),s); st_=lambda a,b,x:np.clip((x-a)/(b-a),0,1)
def shown(k,frame):                                                      # a picture unrolled, and how surely it shows each spot
    V=View(k); u,vv,z,ok=visible(V,'near',Q,tol=.03); im=cv2.imread(R+f'up/{k}.png').astype(np.float32); c=sample(im,u,vv,cv2.INTER_CUBIC); e=np.minimum(np.minimum(u,1-u)*1.6,np.minimum(vv,1-vv)); ok&=e>frame; ok=cv2.morphologyEx(ok.astype(np.uint8),cv2.MORPH_OPEN,np.ones((9,9))); return c,cv2.erode(ok,np.ones((15,15)),borderType=cv2.BORDER_REPLICATE)>0
T,Tk=shown('options',.012); M,Mk=shown('m_ow',.008); rim=Z>-4.30; Tk&=rim; Mk&=rim; print('Options shows %.0f%%, the wider picture %.0f%%'%(100*Tk.mean(),100*Mk.mean()))
# the wider picture to the painting's own colours: stones by stones, water by water; and to its very joints
def feat(q): q=q.reshape(-1,3)/255.; r,g,b=q.T; return np.c_[np.ones(len(q)),r,g,b,r*r,g*g,b*b,r*g,g*b,r*b]
gray=lambda q:cv2.cvtColor(np.clip(q,0,255).astype(np.uint8),cv2.COLOR_BGR2GRAY); both=Tk&Mk; dis=cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM); hp=lambda q,k:np.clip((G(q.mean(-1)*k,1.5)-G(q.mean(-1)*k,30))*2+128,0,255).astype(np.uint8); F=dis.calc(hp(T,both),hp(M,both),None); k=(both&(np.hypot(F[...,0],F[...,1])<24)).astype(np.float32); s=40.; g_=G(k,s); F=G(F*k[...,None],s)/np.maximum(g_,1e-3)[...,None]; F=pushpull(F,(g_>.2).astype(np.float32)); F=G(F,20); print('the same stones lie apart by cm: median %.1f p95 %.1f'%tuple(np.percentile(np.hypot(F[...,0],F[...,1])[both],[50,95])/PM*100)); M=cv2.remap(M,xx+F[...,0],zz+F[...,1],cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); Mk=cv2.remap(Mk.astype(np.uint8),xx+F[...,0],zz+F[...,1],cv2.INTER_NEAREST)>0; Mk=cv2.erode(Mk.astype(np.uint8),np.ones((5,5)),borderType=cv2.BORDER_REPLICATE)>0
for nm,zone in(('stones',~water),('water',water)):
    k=both&zone&Mk; a,b=G(M,4)[k][::37],G(T,4)[k][::37]; g_=np.ones(len(a),bool)
    for _ in range(6): m,*_=np.linalg.lstsq(np.r_[feat(a[g_]),np.eye(10)*np.sqrt(g_.sum())*.02],np.r_[b[g_]/255.,np.eye(10,3,-1)*np.sqrt(g_.sum())*.02],rcond=None); e=np.abs(feat(a)@m*255-b).mean(1); g_=e<np.percentile(e,80)
    M[zone]=np.clip(feat(M[zone])@m*255,0,255); print(nm,'%.1f -> %.1f of 255'%(np.abs(a-b).mean(),e.mean()))
def join(P_,Pk,O_,Ok,ring,nm,reach=0.):                                     # P_ over O_: the cheapest way round, tone taken over at the join
    d=cv2.distanceTransform(np.pad(Pk.astype(np.uint8),1),cv2.DIST_L2,5)[1:-1,1:-1]; d=np.where(Pk,d,0); hh,ww=h//4,w//4; g4=lambda q:cv2.resize(q.astype(np.float32),(ww,hh),interpolation=cv2.INTER_AREA); core=(d>ring)|(Pk&~Ok); k=(Pk&Ok).astype(np.float32); b=G(k,45); D=G((P_-O_)*k[...,None],45)/np.maximum(b,1e-3)[...,None]; D=pushpull(D,(b>.25).astype(np.float32)); D=G(D,20)
    own=np.asarray((lambda r:r.get() if hasattr(r,'get') else r)(cv2.detail_GraphCutSeamFinder('COST_COLOR_GRAD').find([g4(np.where(Pk[...,None],P_,O_)),g4(np.where(Ok[...,None],O_+D,P_))],[(0,0),(0,0)],[(g4(Pk)>.99).astype(np.uint8)*255,(g4(core)<.5).astype(np.uint8)*255])[0])).reshape(hh,ww)>0
    own=(G(cv2.resize(own.astype(np.float32),(w,h),interpolation=cv2.INTER_LINEAR),3)>.5)&Pk; a=np.clip(cv2.distanceTransform(own.astype(np.uint8),cv2.DIST_L2,5)/5.,0,1); a=np.where(own,a,0)[...,None].astype(np.float32)
    far=cv2.distanceTransform((~own).astype(np.uint8),cv2.DIST_L2,5)/PM; f=np.exp(-(far/reach)**2)[...,None].astype(np.float32) if reach else 1.; j=(far>0)&(far<.05)&Ok&Pk; print(nm,'joined; along the join they differ by %.1f of 255'%np.abs(P_-O_-D).mean(-1)[j].mean() if j.any() else nm); return P_*a+(O_+D*f)*(1-a),own|Ok,a[...,0]
N_,Nk,_=join(T,Tk,M,Mk,int(.45*PM),'painting over wider')
# the kerb between stones and water is one straight work: the far pictures' kerb is brought to the line of the near one, and lets go of it over some metres
warm=lambda q,rows:G((q[...,2]-q[...,0]).astype(np.float32),2.)[rows]
move=np.zeros((h,w),np.float32)
for nm,z0,z1,wz in(('far kerb',-4.0,-3.15,st_(-4.10,-3.95,Z)*st_(-2.4,-3.0,Z)),('near kerb',-4.85,-4.22,st_(-4.10,-4.25,Z)*st_(-5.7,-5.0,Z))):
    band=(Z<z1)&(Z>z0); rows=np.nonzero(band.any(1))[0]
    def line(q,ok): c=warm(q,rows); c[~ok[rows]]=-1e3; c=cv2.blur(c,(61,1)); return rows[0]+c.argmax(0).astype(np.float32),ok[rows].mean(0)>.97
    kn,on=line(N_,Nk); kb,ob=line(B,Bk); cols=np.nonzero(on&(X[0]>1.))[0]; shift=np.zeros(w,np.float32)
    if len(cols):
        for edge,way in((cols[0],-1),(cols[-1],1)):
            near=slice(max(edge-60,0),edge+60) if way<0 else slice(edge-60,edge+60); d=float(np.median(kb[near][ob[near]])-np.median(kn[near][on[near]])) if ob[near].any() and on[near].any() else 0.; d=0. if abs(d)>.2*PM else d; far=np.abs(np.arange(w)-edge)/PM; shift+=d*np.exp(-(far/2.2)**2); print(nm,'at x %.1f was off by %.1f cm'%(X[0,edge],d/PM*100))
    move+=shift[None]*wz.astype(np.float32)
B=np.where((Bk)[...,None],cv2.remap(B,xx,zz+move,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE),B)
L,Lk,a=join(np.clip(N_,0,255),Nk,B,Bk,int(.5*PM),'both over the rest',2.6); L=np.clip(L,0,255); new=np.where(Nk|Bk,1,0)
# past the near pictures the channel is only known from far off, as a blur: the same water goes on there, from its own sharp stretch 5.6 m down the lane
blue=lambda q:(lambda f:np.clip(((f[...,0]-f[...,2])-6)/22,0,1))(G(q,1.6)); wet=(Z<-3.55)&(Z>-4.45); core_=(Z<-3.68)&(Z>-4.24); full=np.nonzero((Nk|~core_).all(0)&(X[0]>.5))[0]; print('near pictures show the channel whole from x',X[0,full[0]] if len(full) else None)
if len(full):
    # the channel is a hand wider there: its lower strip is the same water, let down to the kerb
    kerb=-4.335+.073*(lambda f:f*f*(3-2*f))(st_(.75,1.5,X)); x_e=full[0]+int(.15*PM); sh=int(5.6*PM); S_=np.roll(L,-sh,1); dn=np.roll(S_,int(.125*PM),0); wl=st_(-4.08,-4.17,Z)[...,None].astype(np.float32); S_=S_*(1-wl)+dn*wl; a_=np.where(xx<x_e,np.minimum(st_(-.014,.014,Z-kerb),st_(-3.69,-3.73,Z)),blue(L)*blue(S_)).astype(np.float32)*wet; soft=lambda q:G(q,int(.30*PM)); ref=(blue(L)*wet*(xx>x_e))[...,None].astype(np.float32); rs=(blue(S_)*wet)[...,None].astype(np.float32); lo=pushpull(soft(L*ref)/np.maximum(soft(ref),1e-3).reshape(h,w,1),(soft(ref)>.05).reshape(h,w).astype(np.float32)); ls=soft(S_*rs)/np.maximum(soft(rs),1e-3).reshape(h,w,1); tone=np.exp(-np.maximum(x_e-xx,0)/(2.5*PM))[...,None]; S2=S_-ls+lo*(1-.6*tone)+ls*.6*tone
    ov=int(.8*PM); e_=np.abs(L-S2).sum(-1); e_[~wet]=0; c=e_[:,x_e:x_e+ov].copy(); r=np.nonzero(wet[:,x_e])[0]; cum=c[r].copy()
    for k_ in range(1,len(r)): cum[k_]+=np.minimum(np.minimum(np.r_[1e9,cum[k_-1][:-1]],cum[k_-1]),np.r_[cum[k_-1][1:],1e9])
    path=np.zeros(h,np.float32); o_=int(cum[-1].argmin())
    for k_ in range(len(r)-1,-1,-1):
        path[r[k_]]=x_e+o_
        if k_: lo_=max(o_-1,0); o_=lo_+int(cum[k_-1][lo_:o_+2].argmin())
    left=G(((xx<path[:,None])&wet).astype(np.float32),2.); w_=(left*a_)[...,None]; L=L*(1-w_)+S2*w_; print('the channel goes on west of x %.1f with its own water'%X[0,x_e])
s=(1280,int(1280*h/w)); cv2.imwrite(R+'out/_lane.jpg',np.vstack([cv2.resize(x.astype(np.float32),s,interpolation=cv2.INTER_AREA) for x in(B,np.where(Tk[...,None],T,0),np.where(Mk[...,None],M,0),L*new[...,None],np.where(((a>0)&(a<.6))[...,None],0,L*new[...,None]))]),[1,90])
if not dry:
    LV=[np.dstack([L,new*255.]).astype(np.float32)]
    for _ in range(3): LV.append(cv2.resize(LV[-1],None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA))
    for i,P,U,m in TOP:
        K,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+3,[W,H]); uu,vv=np.meshgrid(np.arange(x0,x1),np.arange(y0,y1)); S=np.stack([np.clip(uu,U[:,0].min(),U[:,0].max()),np.clip(vv,U[:,1].min(),U[:,1].max()),np.ones(uu.shape)],-1)@K; dens=1/np.linalg.norm(K[0]); l=int(np.clip(round(np.log2(max(PM/dens,1))),0,3)); f=2.**-l; mx,my=((S[...,0]-X0)*PM*f-.5).astype(np.float32),((Z1-S[...,2])*PM*f-.5).astype(np.float32); o=cv2.remap(LV[l],mx,my,cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT); k=o[...,3]>250; sl=(slice(y0,y1),slice(x0,x1)); y=A[sl]; y[k]=np.clip(o[...,:3][k]+.5,0,255); z=C[sl]; z[k]=255; z[(o[...,3]<=250)&(S[...,0]>X0)&(S[...,0]<X1)&(z>0)&(o[...,3]>0)]=0
    cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C)
