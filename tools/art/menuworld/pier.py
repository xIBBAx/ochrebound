# pier.py west|sound : the bridge's far pier, painted whole from the eye of both pictures (so a pure turn), put into them: the pier, its foot, and the shade it throws on the paving and the quay
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
to=sys.argv[1]; V=View('pier'); T=View(to); f=R+f'up/{to}.png'; b=cv2.imread(f).astype(np.float32); h,w=b.shape[:2]; im=cv2.imread(R+'up/pier.png').astype(np.float32); H,W=im.shape[:2]
P=np.load('/mnt/d/ochrebound-handoff/menu360/grey/pier_P.npy'); X,Y,Z=[P[...,i] for i in range(3)]; ph,pw=X.shape
on=(X>-3.32)&(X<-1.28)&(Z>-1.9)&(Z<0)&(Y<9.2)&(np.abs(P).sum(-1)>0); d=np.hypot(np.maximum(np.maximum(-3.285-X,X+1.315),0),np.maximum(-1.86-Z,0)); by=(Y<-.0)&(Y>-1.2)&(Z<.1)&(d<.95)&~on
k=on.astype(np.float32); hard=cv2.GaussianBlur(cv2.erode(k,np.ones((3,3))),(0,0),1.2); top=np.clip((9.0-Y)/1.6,0,1); hard*=np.where(on,top,1); soft=np.where(by,np.clip((.95-d)/.6,0,1),0).astype(np.float32); soft=cv2.GaussianBlur(np.maximum(soft,k*(Y<.1)),(0,0),4); m=np.clip(np.maximum(hard,soft),0,1)
u,v,z=V.project(T.e+T.rays(w,h)*100.); a=sample(im,u,v,cv2.INTER_CUBIC); inn=np.clip(np.minimum(np.minimum(u,1-u),np.minimum(v,1-v))/.03,0,1)*(z>0); mm=sample(m,u,v)*inn; a0=mm[...,None]
o=b*(1-a0)+a*a0; cv2.imwrite(f,np.clip(o+.5,0,255).astype(np.uint8)); y,x=np.nonzero(mm>.02); print(to,'pier covers %.1f%%'%(100*(mm>.5).mean())); cv2.imwrite(f'/tmp/pier_{to}.jpg',o[max(y.min()-60,0):y.max()+60,max(x.min()-300,0):x.max()+300],[1,90])
# over the capital the old picture had the next roof run into the stone: there the pier's own courses go on, up into the arch
b=cv2.imread(f).astype(np.float32); r=T.rays(w,h); s=(-1.475-T.e[0])/np.where(np.abs(r[...,0])<1e-6,1e-6,r[...,0]); X=T.e+r*s[...,None]; y,z=X[...,1],X[...,2]; d=T.depth()['near']; uu,vv=np.meshgrid((np.arange(w)+.5)/w,(np.arange(h)+.5)/h); own=(s>0)&(z>-1.75)&(z<-.17)&(y>7.2)&(y<9)
D=sample(d,uu,vv,cv2.INTER_NEAREST); own&=np.abs(D-s)<.07; line=7.64+(z+1.7)*.78; k=(own&(y<line+.05)).astype(np.float32)
if k.sum()>200:
    u,v,_=V.project(X-np.array([0,1.93,0])); c=sample(im,u,v,cv2.INTER_CUBIC); ref=own&(y>line+.12)&(y<line+.75); src=c[k>0].mean(0); g=(b[ref].mean(0)/np.maximum(src,1)) if ref.sum()>200 else np.ones(3); g=np.clip(1+(g-1)*.7,.8,1.2); low=np.clip(1-(y-7.33)/.16,0,1)[...,None]*.18      # a little dark where it rises from the capital's top
    e=cv2.distanceTransform(k.astype(np.uint8),cv2.DIST_L2,5); a=np.where(y>line-.10,np.clip((line+.05-y)/.10,0,1),1)*k; a=cv2.GaussianBlur(a.astype(np.float32),(0,0),1.1)*own; a=a[...,None]; o=b*(1-a)+c*g*(1-low)*a; cv2.imwrite(f,np.clip(o+.5,0,255).astype(np.uint8)); yy,xx=np.nonzero(k); print(to,'over the capital: tone',g.round(2)); cv2.imwrite(f'/tmp/pier_{to}.jpg',o[max(yy.min()-300,0):yy.max()+300,max(xx.min()-400,0):xx.max()+400],[1,90])
