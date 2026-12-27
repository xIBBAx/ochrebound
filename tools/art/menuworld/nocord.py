# nocord.py : the painter gave the magic lantern an electric flex; the quarter has no sockets
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
import cv2,numpy as np
from lama import *
R='/mnt/d/ochrebound-handoff/menu360/'; i=cv2.imread(R+'up/films.png'); m=np.zeros(i.shape[:2],np.uint8)
cv2.polylines(m,[np.array([(700,1722),(722,1704),(752,1702),(800,1714),(842,1706),(866,1672),(884,1644),(906,1634)])],False,255,30)
cv2.imwrite(R+'exp/films_cord.png',i[1500:1900,560:1060]); o=fill(i,m>0,pad=.6,grow=3); cv2.imwrite(R+'up/films.png',o); cv2.imwrite(R+'out/films.png',o); cv2.imwrite(R+'out/_z.jpg',np.concatenate([i[1500:1900,560:1060],o[1500:1900,560:1060]],1))
