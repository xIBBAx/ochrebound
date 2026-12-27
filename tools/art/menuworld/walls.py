# walls.py : the two west walls (out/_wall_*.png, made by bake.py) into the atlas, on every cell that lies on them
import sys; sys.argv=['x']; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); K=cv2.imread(R+'out/_a_fine.png',0); q=np.load(R+'grey/shell.npz'); W=int(q['size']);H=int(q['height']); v,uv,n,t,g,isl=[q[k] for k in('v','uv','n','tri','group','island')]
def agree(p):
    """the tall house's side wall as the Sound painting has it where that can be seen: no window over the awning, no iron anchor, and the bare bricks at the corner lower down"""
    S=p.shape[1]/4.94; px=lambda z,y:(int(round((z-.06)*S)),int(round((11.6-y)*S))); o=np.clip(p,0,255).astype(np.uint8)
    def patch(o,z0,z1,y0,y1,sz,sy,soft=.10):                              # the piece z0..z1, y0..y1 from so far away (sz, sy metres), healed in
        x0,ya=px(z0,y1); x1,yb=px(z1,y0); x1=min(x1,o.shape[1]-3); dx,dy=int(round(sz*S)),int(round(-sy*S)); src=o[ya+dy:yb+dy,x0+dx:x1+dx].copy(); m=np.zeros(src.shape[:2],np.uint8); b=int(soft*S*.25); m[b:-b,b:-b]=255; big=o.copy(); return cv2.seamlessClone(src,big,m,((x0+x1)//2,(ya+yb)//2),cv2.NORMAL_CLONE)
    o=patch(o,2.78,4.32,5.40,7.30,-1.10,+1.70); o=patch(o,3.92,4.48,7.20,8.55,-.62,.35); 
    b=cv2.imread(R+'up/brick_e.png'); b=cv2.resize(b,(int(round(1.94*S)),int(round(1.60*S))),interpolation=cv2.INTER_AREA); x0,ya=px(3.05,8.02); i0,i1,j0,j1=int(.23*S),int(1.52*S),int(.02*S),int(1.87*S)      # the bricks: the painting's own, squared up (rectf at 110 a metre, then upscale.py)
    m=np.zeros((i1-i0,j1-j0),np.uint8); m[int(.06*S):-int(.06*S),int(.06*S):-2]=255; o=cv2.seamlessClone(b[i0:i1,j0:j1].copy(),o,m,(x0+(j0+j1)//2,ya+(i0+i1)//2),cv2.NORMAL_CLONE); e=o.shape[1]-(x0+j1-4); o[ya+i0:ya+i1,-e:]=o[ya+i0:ya+i1,-2*e:-e][:,::-1]; return o.astype(np.float32)
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tg=np.zeros(isl.max()+1,int); tg[isl[t[:,0]]]=g
for name,ax,at_,(u0,u1),(y0_,y1_) in(('wall_e',0,3.7,(.06,5.0),(1.4,11.6)),('wall_n',2,.06,(-4.1,-1.0),(1.4,8.4))):
    pic=cv2.imread(R+f'out/_{name}.png'); pic=(cv2.imread(R+f'out/_{name}.jpg')[:,-int(round((u1-u0)*150)):] if pic is None else pic).astype(np.float32); hit=0; pic=agree(pic) if name=='wall_e' else pic; PY=[pic]+[cv2.resize(pic,None,fx=.5**k,fy=.5**k,interpolation=cv2.INTER_AREA) for k in(1,2,3)]
    for i in range(isl.max()+1):
        idx=order[st[i]:st[i+1]]
        if len(idx)<3 or tg[i]!=2 or abs(n[idx[0]][ax])<.99 or np.abs(v[idx][:,ax]-at_).max()>.02: continue
        P=v[idx].astype(np.float64); a=P[:,2-ax]
        if not(u0<a.mean()<u1 and y0_<P[:,1].mean()<y1_): continue
        U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+2,[W-1,H-1]); xx,yy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); X=np.c_[np.clip(xx.ravel(),U[:,0].min(),U[:,0].max()),np.clip(yy.ravel(),U[:,1].min(),U[:,1].max()),np.ones(xx.size)]@M
        a_,h_=X[:,2-ax],X[:,1]
        if name=='wall_n': k_=(.3+7.4)/(.06+7.4); a_,h_=6.7+(a_-6.7)*k_,4+(h_-4)*k_                                      # it was painted for a wall .24 m further back: out along the rays of the eye it was seen from
        k__=int(np.clip(np.round(np.log2(max(pic.shape[1]/(u1-u0)*np.linalg.norm(M[0]),1e-3))),0,3)); c_=sample(PY[k__],(a_-u0)/(u1-u0),(y1_-h_)/(y1_-y0_)); w_=np.clip(np.minimum((a_-u0)/.25,(y1_-h_)/.2),0,1); w_=np.where(C[yy.ravel(),xx.ravel()]>0,w_,1.)[:,None] if name=='wall_n' else 1.
        A[yy.ravel(),xx.ravel()]=np.clip(A[yy.ravel(),xx.ravel()]*(1-w_)+c_*w_+.5,0,255).astype(np.uint8); C[yy.ravel(),xx.ravel()]=255; K[yy.ravel(),xx.ravel()]=255; hit+=1
    print(name,'cells',hit,pic.shape)
cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C); cv2.imwrite(R+'out/_a_fine.png',K)
