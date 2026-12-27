# sillends.py (after.py, after ivyfoot) : three ends of the loggia that no painting saw well. The last sill's top gets the clean stone of the second one, with the Story painting's joint in the Story
#   painting's place; the second pier's side towards the lane becomes one wall, as clear on the far half as on the near one; and under the Story painting's own frame the ivy on the last pier hangs on
#   as that painting would have drawn it: leaf by leaf in the picture, not thrown along the wall
from masonry import *
ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1))
G=lambda q,s:cv2.GaussianBlur(q.astype(np.float32),(0,0),s)
def top(A,pg):
    PM=560; S=Plane(pg,1,3.05,2.92,5.62,-8.35,-7.79,PM,tol=.004); s=S.read(A); D=Plane(pg,1,3.05,9.22,11.92,-8.35,-7.79,PM,tol=.004); d=D.read(A); x,z=D.A,D.B; at=lambda X:look(s,((X-S.a0)*PM-.5).astype(np.float32),((S.b1-z)*PM-.5).astype(np.float32))
    a,b=at(x-6.30),at(x-6.68); base=(9.795+(-7.80-z[:,:1])/.55*.36-D.a0)*PM; W_=44; J=np.arange(W_)[None]-W_/2; c=np.abs(G(a,2)-G(b,2)).mean(-1); c=look(c,(base+J).astype(np.float32),(np.arange(len(c))[:,None]+0*J).astype(np.float32),1); r=seam(c.T)[:,None]-W_/2+base; k=np.clip((np.arange(d.shape[1])[None]-r)/10.+.5,0,1)[...,None]; n=a*(1-k)+b*k      # the seam runs along the pier's own shade, so that no stain is seen twice
    V=View('story'); im=cv2.imread(R+'up/story.png').astype(np.float32); m=(x>10.55)&(x<11.05)&(z>-7.93)&(z<-7.83); u,v,_=V.project(np.stack([x[m],np.full(m.sum(),3.05),z[m]],-1)); t=np.median(sample(im,u,v),0); f=np.clip(t/np.median(n[m],0),.8,1.2); print('sillends: the last sill, tone',f.round(2)); n=n*(1+(f-1)*ss(9.4,10.3,x)[...,None])
    n=n*(1-.30*np.exp(-np.maximum(z+8.35,0)/.03)*0-.22*np.exp(-np.maximum(11.92-x,0)/.03))[...,None]; D.write(A,np.clip(n,0,255).astype(np.float32),np.ones(x.shape,np.float32))
def side(A,pg):
    PM=700; P=Plane(pg,0,2.92,-8.35,-7.85,3.05,4.37,PM,tol=.004); e=P.read(A); z,y=P.A,P.B; yel=(e[...,1]+e[...,2])/2-e[...,0]; leaf=ss(66,92,yel)*(e[...,1]>e[...,2]*.80)*ss(3.80,3.70,y); leaf=G(cv2.morphologyEx((leaf>.4).astype(np.uint8),cv2.MORPH_CLOSE,np.ones((25,25),np.uint8)),4); up=(y<4.27)&(y>3.62); f=[]
    for k,a,b in((leaf<.05)&up,(-8.30,-8.17),(-8.12,-7.92)),((leaf>.8)&(y<3.45),(-8.32,-8.17),(-8.12,-7.95)): f.append(np.clip(np.median(e[k&(z>a[0])&(z<a[1])],0)/np.maximum(np.median(e[k&(z>b[0])&(z<b[1])],0),1),.82,1.22))
    print('sillends: the second pier, side to the lane',[q.round(2).tolist() for q in f]); n=e*(f[0]*(1-leaf[...,None])+f[1]*leaf[...,None]); h=n-G(n,1.8); n=n+h*(.55+.75*leaf[...,None]); s=ss(-8.180,-8.140,z)[...,None]; n=e*(1-s)+n*s; P.write(A,np.clip(n,0,255).astype(np.float32),((y<4.29)&(z>-8.2)).astype(np.float32))
def hang(A,pg):
    PM=480; W=Plane(pg,2,-7.85,10.6,12.77,2.15,2.95,PM,tol=.004); w=W.read(A); im=cv2.imread(R+'up/story.png').astype(np.float32); V=View('story'); H,L=im.shape[:2]; DX,DY=58.,360.
    yel=(im[...,1]+im[...,2])/2-im[...,0]; f=ss(.33,.45,yel/np.maximum(im.max(-1),24))*(im[...,1]>im[...,2]*.58); yy,xx=np.mgrid[0:H,0:L].astype(np.float32); box=((yy>1720)&(yy<2110)&(xx>3020)&(xx<np.interp(yy,[1720,1790,1830,1880,1930,2110],[3222,3222,3196,3200,3262,3262]))).astype(np.float32); f=f*box; near=G(cv2.dilate((f>.5).astype(np.uint8),np.ones((7,7))),1.2); ink=near*ss(120,64,im.mean(-1)); al=np.maximum(f,ink)*box; al=cv2.morphologyEx((al>.35).astype(np.uint8),cv2.MORPH_CLOSE,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(19,19))); n_,lb,st,_=cv2.connectedComponentsWithStats(al); big=1+int(st[1:,4].argmax()); al=G((lb==big).astype(np.float32),1.1)
    shade=G(np.roll(al,(26,34),(0,1)),13)*.34
    for i in range(pg.isl.max()+1):
        if pg.st[i+1]-pg.st[i]<3 or pg.tg[i]!=0: continue
        a,b=bounds(pg,i); end=abs(pg.n[pg.order[pg.st[i]]][0])>.9 and abs(a[0]-12.77)<.01 and b[2]>-7.70 and a[1]<2.7 and b[1]>2.7      # (the narrow end of the house next door)
        if not end and abs(pg.n[pg.order[pg.st[i]]][2])<.9 or b[0]<11.93 or a[0]>15 or b[2]>-7.6 or a[2]<-7.87 and not end or a[1]>2.7: continue
        T=Texels(pg,i); u,v,zz=V.project(T.X); x_,y_=u*L-.5,v*H-.5; on=(zz>.3)&(v>.93)&(v<1.30)&(T.X[...,0]>11.915)&(T.X[...,2]>-7.853)
        if not on.any(): continue
        c=A[T.sl].astype(np.float32); X,Y=T.X[...,0],T.X[...,1]; cut=2128+14*np.sin(x_/31.)+9*np.sin(x_/13.+1.); k=np.clip((y_-cut)/6.+.5,0,1)*on
        if not end and T.X[...,2].mean()<-7.8 and Y.max()>2.16:                       # the pier's own stones, in its shade
            bs=look(w,((X-1.20-W.a0)*PM-.5).astype(np.float32),((W.b1-np.clip(Y,2.152,2.94))*PM-.5).astype(np.float32),cv2.INTER_LINEAR)*np.float32([.80,.78,.77]); q=np.clip((y_-cut)/8.+.5,0,1)*(zz>.3)*(X>11.915); c=c*(1-q[...,None])+bs*q[...,None]
        if end: q=np.clip((y_-cut)/8.+.5,0,1)*on; e_=np.float32([110,140,190]); g=.94+.10*np.sin(Y*23.)*np.sin(Y*61.+1.); c=c*(1-q[...,None])+(e_*g[...,None])*np.float32([.93,.90,.90])*q[...,None]
        sx,sy=(x_-DX).astype(np.float32),(y_-DY).astype(np.float32); s_=look(shade,sx,sy,1)*k*ss(1.28,1.18,v); m_=look(al,sx,sy,1)*k*ss(1.30,1.24,v); c=c*(1-s_[...,None]*np.float32([.80,1.,1.06])); c=c*(1-m_[...,None])+look(im,sx,sy,1)*m_[...,None]; A[T.sl]=np.clip(c+.5,0,255).astype(np.uint8); print('sillends: ivy on piece',i,'%.0f%%'%(100*(m_>.5).mean()))
def run(A,pg,q): top(A,pg); side(A,pg); hang(A,pg)
