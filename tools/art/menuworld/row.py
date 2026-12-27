# row.py west|atlas : the row of houses beside the aqueduct, painted front on (two pictures), on its walls, its eaves and its quay.
#   west  : into the west painting, on the true shapes: from there the Sound and Films paintings take it (houses.py, filmsout.py)
#   atlas : onto the walls themselves (after plate.py)
# in: up/row.png up/row2.png (front on, eyes below), grey/shell.npz, up/west_first.png   out: up/west.png | out/_a_*.png
import sys, shutil; what=sys.argv[1]; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
EYES=dict(row=[-4.6,3.7,-9.0],row2=[-19,3.7,-9.0])
for k_,e in EYES.items(): N[k_]=dict(eye=e,yaw=0,pitch=0,fov=60,ar=1.5)
q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v3,uv,nr,tri,grp,isl,mt=[q[k] for k in('v','uv','n','tri','group','island','mat')]; ms=[str(x) for x in q['mats']]; card=np.array([m=='card' for m in ms])[mt]
T=v3[tri].astype(np.float64); keep=(grp>=1)&~q['low']&~card&(T[...,0].min(1)<4.5); T=T[keep]; w_,h_=1536,1024; DEP={}; TR={}; IM={}
for k_ in EYES:                                                             # what stands foremost, front on
    V=View(k_); d=np.full((h_,w_),1e4,np.float32); r=V.rays(w_,h_)
    for t in T:
        u,v,z=V.project(t)
        if (z<.3).any() or u.max()<0 or u.min()>1 or v.max()<0 or v.min()>1: continue
        x0,x1=int(max(np.floor(u.min()*w_)-1,0)),int(min(np.ceil(u.max()*w_)+1,w_)); y0,y1=int(max(np.floor(v.min()*h_)-1,0)),int(min(np.ceil(v.max()*h_)+1,h_))
        if x1<=x0 or y1<=y0: continue
        m=np.zeros((y1-y0,x1-x0),np.uint8); cv2.fillConvexPoly(m,np.round(np.c_[u*w_-.5-x0,v*h_-.5-y0]).astype(np.int32),1); n=np.cross(t[1]-t[0],t[2]-t[0])
        if np.linalg.norm(n)<1e-9: continue
        rr=r[y0:y1,x0:x1]; de=rr@n; z_=((t[0]-V.e)@n)/np.where(np.abs(de)<1e-9,1e-9,de); s=d[y0:y1,x0:x1]; p=(m>0)&(z_>.3)&(z_<s)&(np.abs(de)>1e-6); s[p]=z_[p]
    DEP[k_]=d; im_=cv2.imread(R+f'up/{k_}.png'); IM[k_]={(i,j):cv2.resize(im_,(im_.shape[1]>>i,im_.shape[0]>>j),interpolation=cv2.INTER_AREA).astype(np.float32) for i in range(5) for j in range(5)}; V.d=d      # MENU360 G4: also smaller, each way by itself: a wall seen along the street packs ten of these pixels into one
    i=1/d; l=np.zeros_like(i); l[:,1:-1]=np.abs(i[:,2:]+i[:,:-2]-2*i[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(i[2:]+i[:-2]-2*i[1:-1])); xx=np.minimum(np.arange(w_),np.arange(w_)[::-1])[None]; TR[k_]=(np.clip((cv2.distanceTransform((l<.0016).astype(np.uint8),cv2.DIST_L2,5)-1)/2,0,1)*np.clip(xx/12.,0,1)).astype(np.float32)
VW={k_:View(k_) for k_ in EYES}; ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1))
def onto(P):                                                                # MENU360 G4: where on the two pictures a place of the houses is to be found: their eaves stand where the west painting has them
    x,y,z=P[...,0],P[...,1],P[...,2]; X,Y=x.copy(),y.copy(); no=np.zeros(x.shape,bool); up=y>4.
    a=(x>-20.62)&(x<-12.6)&(y>7.0); w=(x>-20.6)&(x<-12.95)&(np.abs(z-.3)<.03); X=np.where(w,x-.07,X); Y=np.where(w&up,4+(y-4)*(8.64-4)/(8.95-4),Y); no|=a&(np.abs(z-.1)<.03)|w&(y>8.95)       # the tall house: its wall reaches up to the painted eave; the eave itself is the west painting's own
    a=(x<=-20.6)&(x>-31.5)&(z>.05)&up; Y=np.where(a,y+(.03+.0313*(-20.6-x))*np.clip((y-4)/3.6,0,1),Y)                                                                                   # the one beyond it: its eave sinks a little along the street
    return np.stack([X,Y,z],-1),no
def paint(P,eye=None):                                                      # colour and how sure, for points on faces that look at us. eye: (view, w, h) of the picture it is for, or texels per metre
    Q,no=onto(P)
    if isinstance(eye,tuple): T_,w0,h0=eye; u0,v0,_=T_.project(P); a,b,_=T_.project(P+np.array([.02,0,0])); c,d,_=T_.project(P+np.array([0,.02,0])); per=(np.hypot((a-u0)*w0,(b-v0)*h0)/.02,np.hypot((c-u0)*w0,(d-v0)*h0)/.02)
    else: per=(np.full(P.shape[:-1],eye),)*2
    P=Q
    num=np.zeros(P.shape[:-1]+(3,),np.float32); den=np.zeros(P.shape[:-1],np.float32)
    for k_ in EYES:
        u,v,z=VW[k_].project(P); ok=(u>0)&(u<1)&(v>0)&(v<1); dd=sample(DEP[k_],u,v,cv2.INTER_NEAREST); a=np.where(ok&(np.abs(dd-z)<.05),sample(TR[k_],u,v),0); side=ss(-12.5,-12.2,P[...,0]); a=a*(side if k_=='row' else 1-side); a=np.where(no,0,a).astype(np.float32); own=IM[k_][0,0].shape[1]/(2*VW[k_].t*VW[k_].ar*np.maximum(z,.3)); lx,ly=[np.clip(np.log2(np.maximum(own/np.maximum(p_,1e-3),1)),0,3.999) for p_ in per]
        for (i,j),im_ in IM[k_].items():
            q_=np.clip(1-np.abs(lx-i),0,1)*np.clip(1-np.abs(ly-j),0,1)*a; f=q_>1e-4
            if f.any(): num[f]+=q_[f][:,None]*sample(im_,u[f][None],v[f][None],cv2.INTER_CUBIC)[0]
        den+=a
    return num/np.maximum(den,1e-4)[...,None],np.clip(den,0,1)
GAIN=R+'out/_row_gain.npy'; tone=lambda c,g:c*g[0]+g[1]
if what=='west':
    if not os.path.exists(R+'up/west_first.png'): shutil.copy(R+'up/west.png',R+'up/west_first.png')
    a=cv2.imread(R+'up/west_first.png').astype(np.float32); Hh,Ww=a.shape[:2]; V=View('west'); L=V.layers(); D=V.depth(); r=V.rays(Ww,Hh); o=a.copy(); uu,vv=np.meshgrid((np.arange(Ww)+.5)/Ww,(np.arange(Hh)+.5)/Hh); K=np.zeros((Hh,Ww),np.float32); C=np.zeros_like(a)
    for lay in('ext','near'):
        z=np.minimum(D[lay],1e4); s=(1/z).astype(np.float32); l=np.zeros_like(s); l[:,1:-1]=np.abs(s[:,2:]+s[:,:-2]-2*s[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(s[2:]+s[:-2]-2*s[1:-1])); own=L[lay]&(l<=.012*np.maximum(s,.02)); t=np.clip((cv2.distanceTransform(own.astype(np.uint8),cv2.DIST_L2,5)-1.)/2,0,1)
        # the true depth on a plane at picture resolution: from the ray, not from the coarse map
        P0=V.e+r*sample(z,uu,vv,cv2.INTER_NEAREST)[...,None]
        for pl in(-.14,-.1,-.08,.03,.06,.1,.3):
            m=(np.abs(P0[...,2]-pl)<.02)&(P0[...,0]<.3)&(P0[...,0]>-27.2)&(P0[...,1]<11)&(P0[...,1]>-1.1)&((pl!=-.1)|(P0[...,1]>1))
            if m.sum()<50: continue
            P=V.e+r[m]*((pl-V.e[2])/r[m][:,2])[:,None]; c,k=paint(P[None],(V,Ww,Hh)); k=k[0]*sample(t,uu[m][None],vv[m][None])[0]; b=k>K[m]; i=np.flatnonzero(m.ravel())[b]; K.ravel()[i]=k[b]; C.reshape(-1,3)[i]=c[0][b]
    K=np.clip(cv2.GaussianBlur(K,(0,0),1.3)*2-1,0,1)*(K>0)                                              # MENU360 G4: no steps along its rim
    m=K>.95; sm=lambda x:cv2.GaussianBlur(x*m[...,None].astype(np.float32),(0,0),25)/np.maximum(cv2.GaussianBlur(m.astype(np.float32),(0,0),25),1e-3)[...,None]; p,w=sm(C)[m][::37],sm(a)[m][::37]
    g=np.array([[np.std(w[:,j])/np.std(p[:,j]) for j in range(3)]]); g=np.clip(g,.8,1.25)[0]; g=np.stack([g,np.median(w,0)-np.median(p,0)*g]); np.save(GAIN,g); print('tone b g r: gain',g[0].round(3),'and',g[1].round(1),'| off by before %.1f after %.1f'%(np.abs(p-w).mean(),np.abs(tone(p,g)-w).mean()),'| laid on %.1f%% of the west painting'%(100*(K>.5).mean()))
    # MENU360 G4: the bits of wall they could not see (behind an eave) take on the tone of the wall around them
    P0=V.e+r*sample(np.minimum(D['ext'],1e4),uu,vv,cv2.INTER_NEAREST)[...,None]; wall=(np.abs(P0[...,2]-.3)<.03)&(P0[...,0]>-27)&(P0[...,0]<-4.1)&(P0[...,1]<8.9)&sample(L['ext'].astype(np.float32),uu,vv,cv2.INTER_NEAREST).astype(bool); wall=cv2.GaussianBlur(wall.astype(np.float32),(0,0),1.2)>.5; k_=(K>.9)&wall; b_=lambda x:cv2.GaussianBlur(x,(0,0),24); kk=k_.astype(np.float32); d_=b_((tone(C,g)-a)*kk[...,None])/np.maximum(b_(kk),.004)[...,None]*np.clip(b_(kk)*25,0,1)[...,None]
    a=a+d_*(cv2.GaussianBlur((wall&~k_).astype(np.float32),(0,0),1.2)*(wall&~k_))[...,None]
    o=a*(1-K[...,None])+tone(C,g)*K[...,None]; cv2.imwrite(R+'up/west.png',np.clip(o+.5,0,255).astype(np.uint8)); cv2.imwrite('/tmp/rw.jpg',cv2.resize(np.vstack([a[int(.35*Hh):],np.clip(o,0,255)[int(.35*Hh):]]),None,fx=.6,fy=.6,interpolation=cv2.INTER_AREA))
else:
    g=np.load(GAIN); A=cv2.imread(R+'out/_a_col.png'); Ck=cv2.imread(R+'out/_a_ok.png',0); Kf=cv2.imread(R+'out/_a_fine.png',0); order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tg=np.zeros(isl.max()+1,int); tg[isl[tri[:,0]]]=grp; hit=0
    for i in range(isl.max()+1):
        idx=order[st[i]:st[i+1]]
        if len(idx)<3 or tg[i]<1 or abs(nr[idx[0]][2])<.99: continue
        P=v3[idx].astype(np.float64); z=P[:,2].mean()
        if np.ptp(P[:,2])>.01 or min(abs(z-pl) for pl in(-.14,-.1,-.08,.03,.06,.1,.3))>.012 or P[:,0].min()>.6 or P[:,0].max()<-27.2: continue
        U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+2,[W-1,H-1]); xx,yy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); X=np.stack([np.clip(xx,U[:,0].min(),U[:,0].max()),np.clip(yy,U[:,1].min(),U[:,1].max()),np.ones(xx.shape)],-1)@M
        c,k=paint(X,1/max(np.sqrt(np.linalg.norm(M[0])*np.linalg.norm(M[1])),1e-9)); k=k*(ss(.55,.1,X[...,0]) if abs(z-.06)<.012 else 1); s=(slice(y0,y1+1),slice(x0,x1+1)); have=Ck[s]>0; k=np.where(have,k,(k>.05).astype(np.float32)); A[s]=np.clip(A[s]*(1-k[...,None])+tone(c,g)*k[...,None]+.5,0,255).astype(np.uint8); Ck[s]=np.where(k>.05,255,Ck[s]); Kf[s]=np.where(k>.5,255,Kf[s]); hit+=int((k>.5).sum())
    cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',Ck); cv2.imwrite(R+'out/_a_fine.png',Kf); print('row: laid on',hit,'texels')
