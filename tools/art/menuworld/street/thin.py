# thin.py : fewer triangles, the same shape: meshoptimizer 0.22 (its own C++ source, compiled beside the cache) through ctypes. Everything is measured in the painting's pixels
import ctypes as C,os,numpy as np
L=C.CDLL(os.path.expanduser('~/.cache/ochre_w/mo/lib/libmeshopt.so')); Z=C.c_size_t; F=C.c_float
L.meshopt_simplifyWithAttributes.restype=Z; L.meshopt_simplifyWithAttributes.argtypes=[C.c_void_p,C.c_void_p,Z,C.c_void_p,Z,Z,C.c_void_p,Z,C.c_void_p,Z,C.c_void_p,Z,F,C.c_uint,C.POINTER(F)]
L.meshopt_simplifyScale.restype=F; L.meshopt_simplifyScale.argtypes=[C.c_void_p,Z,Z]
L.meshopt_optimizeVertexCache.argtypes=[C.c_void_p,C.c_void_p,Z,Z]; L.meshopt_optimizeVertexFetch.restype=Z; L.meshopt_optimizeVertexFetch.argtypes=[C.c_void_p,C.c_void_p,Z,C.c_void_p,Z,Z]
LOCK,SPARSE,ABS,PRUNE=1,2,4,8
p_=lambda a:a.ctypes.data_as(C.c_void_p)
def weld(V,T,digits=1e4):
    """corners that are the same in everything become one -> (which old corner each new one is, triangles)"""
    q=np.round(V*digits).astype(np.int64); _,i,j=np.unique(q,axis=0,return_index=True,return_inverse=True); j=j.ravel(); t=j[T]; k=(t[:,0]!=t[:,1])&(t[:,1]!=t[:,2])&(t[:,2]!=t[:,0]); return i,t[k],k
def thin(X,A,wt,T,err=.45,lock=None,opt=ABS|PRUNE):
    """X: where the corners stand (px), A: what else they carry, wt: how many px one unit of it is worth; T: triangles -> triangles that keep to it within err px (corners are never moved, only left out)"""
    if len(T)<3: return T
    used,inv=np.unique(T,return_inverse=True); t=inv.reshape(-1,3); X=np.ascontiguousarray((X[used]-X[used].mean(0)).astype(np.float32)); A=np.ascontiguousarray(np.asarray(A)[used].astype(np.float32)); I=np.ascontiguousarray(t.astype(np.uint32)).ravel(); o=np.zeros(len(I),np.uint32); s=L.meshopt_simplifyScale(p_(X),len(X),12); w=np.ascontiguousarray((np.asarray(wt,float)/max(s,1e-6)).astype(np.float32)); lk=None if lock is None else np.ascontiguousarray(lock[used].astype(np.uint8)); e=F(0)
    n=L.meshopt_simplifyWithAttributes(p_(o),p_(I),len(I),p_(X),len(X),12,p_(A),A.shape[1]*4,p_(w),A.shape[1],None if lk is None else p_(lk),0,err,opt,C.byref(e)); return used[o[:n].astype(np.int64)].reshape(-1,3)
def ordered(T,n):
    I=np.ascontiguousarray(T.astype(np.uint32)).ravel(); o=np.zeros_like(I); L.meshopt_optimizeVertexCache(p_(o),p_(I),len(I),n); return o.reshape(-1,3).astype(np.int64)
