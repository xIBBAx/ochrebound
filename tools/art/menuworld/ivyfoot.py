# ivyfoot.py (after.py) : under the last bay's sill, where the Story painting's frame ended and the loggia's outer wall went over into a brown smear: the wall's own courses run on, the last pier
#   keeps its stones, and the ivy grows on down (its own paint, a hand's length lower, cut into what is there along the cheapest way)
from masonry import *
ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1))
G=lambda q,s:cv2.GaussianBlur(q.astype(np.float32),(0,0),s)
def run(A,pg,q):
    PM=480; P=Plane(pg,2,-7.85,8.9,12.77,2.15,3.70,PM,tol=.004); e=P.read(A); x,y=P.A,P.B; h,w=x.shape; at=lambda X,Y,E=None: look(e if E is None else E,((X-P.a0)*PM-.5).astype(np.float32),((P.b1-Y)*PM-.5).astype(np.float32)); c=e.copy()
    # 1 the wall's courses: the good stretch, one stone further on (the joints fall where the wall's own fall)
    DX=1.775; new=at(x-DX,y); far=lambda E,x0,x1,y0,y1: np.median(E[(x>x0)&(x<x1)&(y>y0)&(y<y1)],0)
    lo=lambda E:G(E,.16*PM); t=(x>10.45)&(x<11.92); k=ss(11.00,11.14,x)*(x<11.92)*ss(2.955,2.945,y); c=c*(1-k[...,None])+new*k[...,None]
    # ... and in one tone: the far end of the good stretch had taken the ivy's yellow. Row by row its colour goes over evenly from the stones before it to the stones after it
    for y0,y1,xa,xb in((2.515,2.865,10.10,11.30),(2.15,2.475,10.62,11.25)):
        m=((y>y0+.02)&(y<y1-.02)); r=np.flatnonzero(m[:,0]); prof=cv2.GaussianBlur(np.median(c[r],0)[None].astype(np.float32),(0,0),.035*PM)[0]; X_=x[0]; ia,ib=int((xa-P.a0)*PM),int((xb-P.a0)*PM); pa,pb=np.median(prof[ia-30:ia+30],0),np.median(prof[ib-30:ib+30],0); t=np.clip((X_-xa)/(xb-xa),0,1)[:,None]; goal=pa*(1-t)+pb*t
        g=np.clip(goal/np.maximum(prof,1),.6,1.7); g[(X_<xa)|(X_>xb)]=1; g=cv2.GaussianBlur(g[None].astype(np.float32),(0,0),.012*PM)[0]; k=(ss(y0-.02,y0+.005,y)*ss(y1+.02,y1-.005,y))[...,None]; c=c*(1+(g[None]-1)*k)
    # 2 the shoot of ivy that lies on them, whole (from the painting as it was laid, not half through)
    raw=P.read(cv2.imread(R+'out/_s_col.png')); m=raw.max(-1)-raw.min(-1); yel=(raw[...,1]+raw[...,2])/2-raw[...,0]; leaf=ss(62,92,yel)*(raw[...,1]>raw[...,2]*.70); near=G(cv2.dilate((leaf>.5).astype(np.uint8),np.ones((7,7))),1.2); ink=near*ss(120,70,raw.mean(-1)); al=np.clip(np.maximum(G(leaf,.8),ink),0,1)*(x>11.44)*(x<11.92)*(y>2.70)*(y<2.90)*(raw.max(-1)>3)
    sh=G(np.roll(al,(int(.012*PM),int(-.010*PM)),(0,1)),.010*PM)*.30*(x<11.92); c=c*(1-sh[...,None]); c=c*(1-al[...,None])+raw*al[...,None]
    # 3 the pier and the end wall: what the painting shows of them, and lower down the same again
    low=2.672-(x-11.92)*.19; own=(x>=11.92)&(y>low); dn=.945; b=at(x,y+dn); ov=.11
    cost=np.abs(G(c,1.5)-G(b,1.5)).mean(-1)+22*np.abs(G(c,1.5).mean(-1)-G(b,1.5).mean(-1))/255; j0=int((11.92-P.a0)*PM); W_=w-j0; H_=int(ov*PM); C_=np.zeros((H_,W_),np.float32); top=((P.b1-low[0,j0:])*PM).astype(int)-H_
    for j in range(W_): C_[:,j]=cost[top[j]:top[j]+H_,j0+j]
    r=seam(C_)+top; yy=np.arange(h)[:,None]; k=np.zeros((h,w),np.float32); k[:,j0:]=np.clip((yy-r[None])/3.,0,1); c=c*(1-k[...,None])+b*k[...,None]
    # 4 the band where the sill's end hid the pier
    b=at(x,y+.165); k=ss(2.885,2.895,y)*ss(3.062,3.050,y)*(x>=11.92)*ss(12.56,12.50,x); c=c*(1-k[...,None])+b*k[...,None]
    # the pier stands before the wall: a line of shade in the corner, and all of it a little darker towards the lane
    c=c*(1-.34*np.exp(-np.maximum(11.92-x,0)/.018)*(x<11.92)*(y<2.95))[...,None]; f=1-.20*ss(2.75,2.15,y)*ss(11.7,12.0,x); c=c*f[...,None]
    P.write(A,np.clip(c,0,255).astype(np.float32),((x>10.36)&((y<3.066)|(x<11.92))).astype(np.float32)); print('ivyfoot: the wall under the last sill')
