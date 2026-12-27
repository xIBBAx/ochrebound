# lags.py : the turn's own motion, as OrbitBlend.cs has it (the way the wish travels, and the four lags behind it), for the tools that ask where the camera is at any moment of a turn
import numpy as np
WEIGHT=10.; CRUISE=(72.,.12)                                             # the head's weight (1/s); how fast the wish travels (deg/s): so much, and so much more for every degree there is to turn
def size(a,b): a,b=np.asarray(a,float),np.asarray(b,float); return float(np.sqrt(((b[3:5]-a[3:5])**2).sum()+100*((b[:3]-a[:3])**2).sum()))            # of a turn, from one row (x y z yaw pitch ..) to another: its degrees, and ten for every metre there is to walk
def seconds(turn,law=None): c=law or CRUISE; return turn/(c[0]+c[1]*turn)
class Blend:
    """weights on the views; go(view, seconds) any time; step(dt), exact for any dt"""
    def __init__(s,n,start,weight=None): s.n=n; s.w=weight or WEIGHT; s.x=np.zeros((4,n)); s.x[:,start]=1; s.feed=s.x[0].copy(); s.to=start; s.left=0.; s.slope=np.zeros(n)
    def go(s,view,secs): s.feed=s.x[3].copy(); s.to=view; g=np.zeros(s.n); g[view]=1; s.left=secs; s.slope=(g-s.feed)/secs if secs>0 else np.zeros(s.n); s.feed=s.feed if secs>0 else g; return s
    def _run(s,dt,slope):
        H=s.w*dt; E=np.exp(-H); k=np.arange(1,5)[:,None]; d=s.x-(s.feed-k*slope/s.w); u=s.feed+slope*dt; f=[1,H,H*H/2,H**3/6]; s.x=np.stack([u-(i+1)*slope/s.w+E*sum(f[m]*d[i-m] for m in range(i+1)) for i in range(4)]); s.feed=u
    def step(s,dt):
        if s.left>0:
            a=min(dt,s.left); s._run(a,s.slope); s.left-=a; dt-=a
            if s.left<=1e-12: s.left=0.; s.feed=np.eye(s.n)[s.to]
        if dt>0: s._run(dt,np.zeros(s.n))
        return s
    @property
    def eye(s): return s.x[2]
    @property
    def look(s): return s.x[3]
if __name__=='__main__':                                                 # its own proof: frame-rate free, and never outside the views
    a=Blend(5,0).go(2,.6); b=Blend(5,0).go(2,.6)
    for k in range(200):
        a.step(1/60); b.step(1/120); b.step(1/120)
        if k==20: a.go(4,.9); b.go(4,.9)
    print('two half steps against one:',np.abs(a.x-b.x).max(),' sum',a.look.sum(),' least',a.x.min())
