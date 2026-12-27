# view.py : a painting's eye, and where a point of the world falls in it
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools']
from lib import *
class Eye:
    def __init__(s,name=None,eye=None,yaw=0,pitch=0,fov=50,w=3840,h=2160):
        if name: n=N[name]; eye,yaw,pitch,fov=n['eye'],n['yaw'],n['pitch'],n['fov']
        s.e=np.array(eye,float); s.w,s.h=w,h; y,p=np.radians(yaw),np.radians(pitch); s.f=np.array([np.sin(y)*np.cos(p),-np.sin(p),np.cos(y)*np.cos(p)]); s.r=np.array([np.cos(y),0,-np.sin(y)]); s.u=np.cross(s.f,s.r); s.k=h/2/np.tan(np.radians(fov)/2)
    def at(s,P):
        d=np.asarray(P,float)-s.e; z=d@s.f; return np.stack([s.w/2+(d@s.r)/z*s.k,s.h/2-(d@s.u)/z*s.k,z],-1)
    def ray(s,px,py): px=np.asarray(px,float); return s.f+((px-s.w/2)/s.k)[...,None]*s.r-((np.asarray(py,float)-s.h/2)/s.k)[...,None]*s.u
