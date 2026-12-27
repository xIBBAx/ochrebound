# poses along every way with bends : json list
import sys,json,numpy as np; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools','/mnt/d/ochrebound-handoff/menu360/tools/way']; import ways_table as T, lags
N=T.N; P=T.P
def at(e,l,B):
    x=np.zeros(3); a=np.zeros(2)
    for i in range(5):
        x+=e[i]**2*P[i,:3]; a+=l[i]**2*P[i,3:5]
        for j in range(i+1,5):
            b=B.get((i,j),(0,0,0,0,0)); x+=2*e[i]*e[j]*((P[i,:3]+P[j,:3])/2+np.array(b[:3])); a+=2*l[i]*l[j]*((P[i,3:5]+P[j,3:5])/2+np.array(b[3:]))
    return x,a
def weights(i,j,dt=1/1000):                                               # (t, the eye's weights, the look's) of a turn as the game takes it
    b=lags.Blend(5,i).go(j,lags.seconds(lags.size(P[i],P[j]))); o=[]; t=0.
    while t<4.5: o.append((t,b.eye.copy(),b.look.copy())); b.step(dt); t+=dt
    return o
def before(i,j,dt=1/1000):                                                # (as it was until 25 December: lags alone, their rate held to 150 deg/s)
    turn=np.hypot(*(P[j,3:5]-P[i,3:5])); w=min(6.4,150/(.2240418*turn)); x=np.zeros((4,5)); x[:,i]=1; T_=np.zeros(5); T_[j]=1; o=[]; t=0
    while t<3:
        o.append((t,x[2].copy(),x[3].copy())); H=w*dt; d=x-T_; E=np.exp(-H); x=T_+E*np.stack([d[0],d[1]+H*d[0],d[2]+H*d[1]+H*H/2*d[0],d[3]+H*d[2]+H*H/2*d[1]+H**3/6*d[0]]); t+=dt
    return o
def ways(B,step=.06):
    out=[]
    for i in range(5):
        for j in range(5):
            if i==j: continue
            last=-1
            for t,e,l in weights(i,j):
                if t<last+step: continue
                last=t; x,a=at(e,l,B); f=np.degrees(2*np.arctan(np.exp(l@np.log(np.tan(np.radians(P[:,5]/2)))))); out.append((N[i],N[j],round(t,3),*map(float,x),*map(float,a),float(f)))
                if l[j]>.995: break
    return out
if __name__=='__main__':
    B={}
    for s in sys.argv[2:]:
        k,v=s.split('='); B[(N.index(k.split('-')[0]),N.index(k.split('-')[1]))]=tuple(float(q) for q in v.split(',')) 
    json.dump(ways(B),open(sys.argv[1],'w'))
