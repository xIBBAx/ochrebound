# The ten ways between the five views, by the engine's own formulas (OrbitBlend, OrbitPath): how far, how fast, how long.
import numpy as np, sys
V={'Wander':(7.42,3.806867,-9.,0,0,45.86),'Story':(8.3,3.3,-7.3,68,-15,50),'Options':(7.42,4.2,-8.85,-6,55,47),'Sound':(6.7,4.0,-7.4,-52,-34,52),'Films':(7.2,3.8,-9.6,-112,-2,48.5)}
N=list(V); P=np.array([V[n] for n in N],float); BR,FA=6.4,150.; dt=1/2000.
def pos(e,l):
    s=e@P[:,:3]; a=l@P[:,3:5]; f=np.degrees(2*np.arctan(np.exp(l@np.log(np.tan(np.radians(P[:,5]/2)))))); return s,a,f      # no bends authored: the way points are the middles, so P is linear in the weights
def run(i,j,stop=None,k=None):
    turn=np.hypot(*(P[j,3:5]-P[i,3:5])); w=min(BR,FA/(.2240418*turn)); x=np.zeros((4,5)); x[:,i]=1; T=np.zeros(5); T[j]=1; out=[]; t=0
    pace=np.array([w]*3); to=w
    while t<4:
        out.append((t,*np.concatenate([pos(x[2],x[3])[0],pos(x[2],x[3])[1],[pos(x[2],x[3])[2]]]),x[3,j]))
        if stop is not None and abs(t-stop)<dt/2: T=np.zeros(5); T[k]=1; to=min(BR,FA/(.2240418*max(1e-3,np.hypot(*(P[k,3:5]-np.array(out[-1][4:6]))))))
        h=9*dt; e=np.exp(-h); p1,p2,p3=pace-to; H=to*dt+(p3*(1-e)+p2*(1-e*(1+h))+p1*(1-e*(1+h+h*h/2)))/9; pace=np.array([to+e*p1,to+e*(p2+h*p1),to+e*(p3+h*p2+h*h/2*p1)])
        d=x-T; E=np.exp(-H); x=T+E*np.stack([d[0],d[1]+H*d[0],d[2]+H*d[1]+H*H/2*d[0],d[3]+H*d[2]+H*H/2*d[1]+H**3/6*d[0]]); t+=dt
    return w,np.array(out)
if __name__=='__main__':
    print('| Way | Turn (deg) | Eye moves (m) | Pace (1/s) | Half way (s) | 95 % (s) | 99 % (s) | Peak turn (deg/s) | Peak eye speed (m/s) | Peak look acceleration (deg/s2) |'); print('|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|')
    for i in range(5):
        for j in range(i+1,5):
            w,o=run(i,j); a=np.unwrap(np.radians(o[:,4:6]),axis=0)*57.29578; v=np.gradient(a,dt,axis=0); s=np.hypot(*v.T); ac=np.hypot(*np.gradient(v,dt,axis=0)[5:-5].T); e=np.linalg.norm(np.gradient(o[:,1:4],dt,axis=0),axis=1); at=lambda q:o[np.argmax(o[:,7]>=q),0]
            print(f'| {N[i]} and {N[j]} | {np.hypot(*(P[j,3:5]-P[i,3:5])):.1f} | {np.linalg.norm(P[j,:3]-P[i,:3]):.2f} | {w:.2f} | {at(.5):.2f} | {at(.95):.2f} | {at(.99):.2f} | {s.max():.0f} | {e.max():.2f} | {ac.max():.0f} |')
    # C2 across every interruption: the largest jump of each derivative over one step, against the same without a change of mind
    worst=[0]*4
    for i in range(5):
        for j in range(5):
            if j==i: continue
            for k in range(5):
                if k==j: continue
                for stop in (.1,.25,.45,.7):
                    _,o=run(i,j,stop,k); n=int(round(stop/dt)); w=o[max(0,n-60):n+60]
                    y=w[:,4:6]; d1=np.diff(y,axis=0)/dt; d2=np.diff(d1,axis=0)/dt; worst[0]=max(worst[0],np.abs(np.diff(d1,axis=0)).max()); worst[1]=max(worst[1],np.abs(np.diff(d2,axis=0)).max())
                    y=w[:,1:4]; d1=np.diff(y,axis=0)/dt; d2=np.diff(d1,axis=0)/dt; worst[2]=max(worst[2],np.abs(np.diff(d1,axis=0)).max()); worst[3]=max(worst[3],np.abs(np.diff(d2,axis=0)).max())
    print('interrupted at .10 .25 .45 .70 s, every i, j, k: largest step (1/2000 s) of look speed %.3f deg/s, look acceleration %.3f deg/s2, eye speed %.5f m/s, eye acceleration %.4f m/s2'%tuple(worst))
