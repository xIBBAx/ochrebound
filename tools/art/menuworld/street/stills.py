# stills.py : the street front with the stalls' still pictures laid on, but none of the frames that move over them -> street/still.png (what the walls and tables behind the people are painted with)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
from strow import *
if __name__=='__main__':
    S,who=sheets()
    for i,(n,(l,t,w,h)) in enumerate(STALLS.items()): over(S,cv2.imread(A+f'flipbooks/{n}/base.png',-1),l,t,PPU/FP)
    cv2.imwrite(R+'street/still.png',flat(S))
