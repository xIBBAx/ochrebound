# film.py : the film's own answer to light (the ACES reference look, Stephen Hill's fit), taken apart so that added light can be laid under a finished painting: out = film(open(paint) + light), and with no light the paint, to the bit
import numpy as np
IN=np.array([[.59719,.35458,.04823],[.07600,.90834,.01566],[.02840,.13383,.83777]],np.float32); OUT=np.array([[1.60475,-.53108,-.07367],[-.10208,1.10813,-.00605],[-.00327,-.07276,1.07602]],np.float32); OUTI=np.linalg.inv(OUT).astype(np.float32)
fit=lambda v:(v*(v+.0245786)-.000090537)/(v*(.983729*v+.4329510)+.238081)
def inv(y): a=1-.983729*y; b=.0245786-.4329510*y; c=-.000090537-.238081*y; return (-b+np.sqrt(np.maximum(b*b-4*a*c,0)))/(2*a)
def film(c,light):                                                        # both linear, rgb last
    x=np.clip(c@OUTI.T,0,.97); y=inv(x); d=fit(np.maximum(y+light@IN.T,0))-x; return c+d@OUT.T
if __name__=='__main__': c=np.random.default_rng(0).random((5,3)).astype(np.float32); print(np.abs(film(c,np.zeros_like(c))-c).max(),OUTI.round(5).tolist()); g=np.linspace(0,.96,9); print(np.abs(fit(inv(g))-g).max())
