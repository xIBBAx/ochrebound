# after.py [name ...] (after fill.py, before surfaces.py) : what has to be right to the pixel is laid on the finished page, each part in a file of its own. out/_a_fill.png -> out/_a_done.png
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from eye import *
import importlib
PARTS=['carry','floor','things','wall','lantern','masonry','arris','ivyfoot','sillends','soffit','aqueduct','front','springing','upcorner','storycrown','heads','inside','bare']                                                          # in this order; each has run(A,pg,q): the page (changed in place), its places (plane.Page), the solid
if __name__=='__main__':
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}; pg=Page(); A=cv2.imread(R+'out/_a_fill.png')[...,:3].copy()
    for n in sys.argv[1:] or PARTS:
        if n=='upcorner': cv2.imwrite(R+'out/_a_front.png',A)            # (so that the last part can be done again by itself: upcorner.py again)
        print('--',n,flush=True); importlib.import_module(n).run(A,pg,q)
    cv2.imwrite(R+'out/_a_done.png',A)
