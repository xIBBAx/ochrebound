# regedge.py <view> <painting> : edge-to-edge registration for views with little texture. Point-to-line fit, robust, homography near identity.
import cv2, numpy as np, sys
R='/mnt/d/ochrebound-handoff/menu360/'; v,src=sys.argv[1],sys.argv[2]
z=np.load(R+f'cond/{v}.npz'); c=cv2.imread(R+f'cond/{v}.png'); p=cv2.imread(src); H,W=c.shape[:2]; ph,pw=p.shape[:2]; q=cv2.resize(p,(W,H),interpolation=cv2.INTER_AREA)
G=lambda i,s:cv2.GaussianBlur(cv2.cvtColor(i,cv2.COLOR_BGR2GRAY),(0,0),s)
gc=G(c,1.0); ec=cv2.Canny(gc,25,70); gp=G(q,1.2); ep=cv2.Canny(gp,40,110)
gx=cv2.Sobel(gc,cv2.CV_32F,1,0); gy=cv2.Sobel(gc,cv2.CV_32F,0,1); px=cv2.Sobel(gp,cv2.CV_32F,1,0); py=cv2.Sobel(gp,cv2.CV_32F,0,1)
ys,xs=np.nonzero(ec); k=(xs>6)&(xs<W-7)&(ys>6)&(ys<H-7); xs,ys=xs[k],ys[k]; n=np.stack([gx[ys,xs],gy[ys,xs]],1); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-6
P=np.stack([xs,ys],1).astype(np.float64); M=np.eye(3)       # blockout -> painting
def look(M,rad):
    h=np.c_[P,np.ones(len(P))]@M.T; Q=h[:,:2]/h[:,2:]; best=np.full(len(P),np.nan); 
    for s in sorted(np.arange(-rad,rad+.01,.5),key=abs):
        X=np.round(Q+n*s).astype(int); ok=(X[:,0]>=0)&(X[:,0]<W)&(X[:,1]>=0)&(X[:,1]<H)&np.isnan(best); i=np.nonzero(ok)[0]; x,y=X[i,0],X[i,1]
        g=np.stack([px[y,x],py[y,x]],1); g/=np.linalg.norm(g,axis=1,keepdims=True)+1e-6; hit=(ep[y,x]>0)&(np.abs((g*n[i]).sum(1))>.94); best[i[hit]]=s
    return Q,best
for it,rad in enumerate([8,8,6,5,4,4,3,3]):
    Q,s=look(M,rad); k=~np.isnan(s); x,y=P[k].T/1000; N_=n[k]; r=s[k]; w=1/(1+(r/1.5)**2)
    # small homography update: d = J dtheta, projected on the edge normal (px)
    J=np.stack([x*N_[:,0],y*N_[:,0],N_[:,0],x*N_[:,1],y*N_[:,1],N_[:,1],-(x*x*N_[:,0]+x*y*N_[:,1]),-(x*y*N_[:,0]+y*y*N_[:,1])],1)
    A=(J*w[:,None]).T@J+np.eye(8)*1e-3*len(x)/100; t=np.linalg.solve(A,(J*w[:,None]).T@r); D=np.array([[1+t[0]/1000,t[1]/1000,t[2]],[t[3]/1000,1+t[4]/1000,t[5]],[t[6]/1e6,t[7]/1e6,1]]); M=M@D
Q,s=look(np.eye(3),8); a=np.abs(s[~np.isnan(s)]); Q,s2=look(M,8); b=np.abs(s2[~np.isnan(s2)])
C=np.float64([[0,0,1],[W,0,1],[0,H,1],[W,H,1],[W/2,H/2,1]]); m=C@M.T; m=m[:,:2]/m[:,2:]-C[:,:2]
print(v,'edges',len(P),'found %.0f%%'%(100*len(b)/len(P)),'raw med %.2f p75 %.2f'%(np.median(a),np.percentile(a,75)),'fit med %.2f p75 %.2f'%(np.median(b),np.percentile(b,75)),'corner moves',np.round(m,2).tolist())
S1=np.diag([pw/W,ph/H,1.]); out=cv2.warpPerspective(p,S1@M@np.linalg.inv(S1),(pw,ph),flags=cv2.INTER_LANCZOS4|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_REPLICATE)
cv2.imwrite(R+f'paint/{v}.png',out); o=cv2.resize(out,(W,H),interpolation=cv2.INTER_AREA); o[ec>0]=(255,0,255); cv2.imwrite(R+f'paint/{v}_edges.jpg',o)
