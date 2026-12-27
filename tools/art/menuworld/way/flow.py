# flow.py [today|new|w,v0,g ...] : how fast each of the 20 turns really goes past the eye. For every frame at 72 a second: where what one sees was a frame ago (rays on the solid), in screen widths a second (the middle of the picture, and the fastest tenth of it), beside the head's own degrees a second
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/view2'); sys.argv=[sys.argv[0]]+sys.argv[1:]
import numpy as np
A=sys.argv[1:] or ['today','new']; sys.argv=sys.argv[:1]
from sharp import *
import lags
G=(48,27); gx,gy=np.meshgrid((np.arange(G[0])+.5)/G[0]*2-1,1-(np.arange(G[1])+.5)/G[1]*2); B_={k:v+(0,0) for k,v in BEND.items()}; P=poses.P
import os
if os.environ.get('IN'):                                                # the ways off the film in the children's room (MenuCameraRig.Stand)
    P[0]=(1.9,3.93,-12.35,-90,0,47.38)
    for i,c in enumerate([(8.2,4.3,-8.4),(6.2,4.3,-9.9),(9.4,4.0,-8.4),(5.0,4.3,-10.3)],1): B_[(0,i)]=tuple(np.array(c)-(P[0,:3]+P[i,:3])/2)+(0,0)
def lens(l): return np.exp(l@np.log(np.tan(np.radians(P[:,5]/2))))
def track(i,j,law):
    turn=np.hypot(*(P[j,3:5]-P[i,3:5])); o=[]
    if law=='today': return [(t,e,l) for k,(t,e,l) in enumerate(poses.before(i,j,dt=1/720)) if k%10==0]
    w,c=(lags.WEIGHT,lags.CRUISE) if law=='new' else (law[0],law[1:]); b=lags.Blend(5,i,w).go(j,lags.seconds(lags.size(P[i],P[j]),c)); t=0.; o.append((0.,b.eye.copy(),b.look.copy()))
    while b.look[j]<1-1e-4: b.step(1/72); t+=1/72; o.append((t,b.eye.copy(),b.look.copy()))
    return o
def flow(S,o):
    r=[]; last=None
    for t,e,l in o:
        x,a=poses.at(e,l,B_); B=basis(dict(yaw=a[0],pitch=a[1])); k=lens(l); d=np.stack([gx*k*16/9,gy*k,np.ones_like(gx)],-1).reshape(-1,3)@B.T
        if last is not None:
            x0,B0,k0,X=last; q=(X-x)@B; ok=q[:,2]>.02; u=q[ok,0]/q[ok,2]/k/(16/9)/2-gx.ravel()[ok]/2; v=(q[ok,1]/q[ok,2]/k-gy.ravel()[ok])/2*9/16; f=np.hypot(u,v)*72; r.append((np.median(f),np.percentile(f,90)))
        h=S.run(np.repeat(x[None].astype(np.float32),len(d),0),d.astype(np.float32),output=1); z=np.where(h['primID'].astype(int)>=0,h['tfar'],200.); z=np.minimum(z,200.); last=(x,B,k,x+d*z[:,None])
    return np.array(r)
if __name__=='__main__':
    S,_=solid(np.load(R+'grey/shell.npz'))
    for law in A:
        if ',' in law: law=tuple(float(v) for v in law.split(','))
        print('law',law); T=[]
        for i in range(5):
            for j in range(5):
                if i==j or (os.environ.get('IN') and 0 not in (i,j)): continue
                turn=np.hypot(*(P[j,3:5]-P[i,3:5])); o=track(i,j,law); l=np.array([q[2][j] for q in o]); t=np.array([q[0] for q in o]); s=np.gradient(l,t)*turn; f=flow(S,o); T.append((turn,t[np.argmax(l>=.95)],t[np.argmax(l>=1-1/turn)],s.max(),f[:,0].max(),f[:,1].max(),np.median(f[(l[1:]>.1)&(l[1:]<.9),0]))); print('%-7s %-7s %5.1f deg  95%% %.2f s  within a degree %.2f s  peak %5.1f deg/s  the picture: %.2f widths/s at its fastest, %.2f in the middle of the turn (fastest tenth %.2f)'%(NAMES[i],NAMES[j],turn,T[-1][1],T[-1][2],T[-1][3],T[-1][4],T[-1][6],T[-1][5]))
        T=np.array(T); print('   from %.2f to %.2f s, %.0f to %.0f deg/s, picture %.2f to %.2f widths/s (spread %.2f)'%(T[:,2].min(),T[:,2].max(),T[:,3].min(),T[:,3].max(),T[:,4].min(),T[:,4].max(),T[:,4].std()/T[:,4].mean()))
