# springing.py (after.py) : the face mend.py closed beside the tiles, over the pier's cap: the painter's own stones wherever the Sound painting shows them, and behind the tiles the same bond going on in their shade
from eye import *
def run(A,pg,q):
    i=[k for k in range(int(pg.isl.max())+1) if pg.st[k+1]>pg.st[k] and (lambda P:np.abs(P[:,0]+1.475).max()<1e-3 and abs(P[:,1].min()-7.45)<2e-3 and abs(P[:,1].max()-8.6)<2e-3 and P[:,2].max()<-7.0)(pg.v[pg.order[pg.st[k]:pg.st[k+1]]])]; assert len(i)==1,('the piece that mend.py added',i); i=i[0]; T=Texels(pg,i)
    V=View('sound'); im=cv2.imread(R+'out/sound.png')[...,:3].astype(np.float32); h,w=im.shape[:2]; sh=T.X.shape[:2]; u,v,z=[a.reshape(sh) for a in V.project(T.X.reshape(-1,3))]; D=V.depth(); d=cv2.resize(np.where(D['near_a']>.5,D['near'],1e9).astype(np.float32),(w,h),interpolation=cv2.INTER_NEAREST)
    x,y=(u*w-.5).astype(np.float32),(v*h-.5).astype(np.float32); on=(np.abs(cv2.remap(d,x,y,cv2.INTER_NEAREST)-z)<.03).astype(np.uint8); on=cv2.erode(cv2.morphologyEx(on,cv2.MORPH_CLOSE,np.ones((5,5),np.uint8)),np.ones((3,3),np.uint8)).astype(np.float32)      # (his lower eaves hang before it: seen from where he stood they are that, and so they are here)
    new=pushpull(cv2.remap(im,x,y,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE),on); lay(A,T,new); print('springing: %.0f%% of the new face is the painter\'s own'%(100*on.mean()))
    return new
if __name__=='__main__':
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; A=np.zeros((6144,8192,3),np.uint8); cv2.imwrite(R+'look/spr2.png',run(A,Page(),q))
