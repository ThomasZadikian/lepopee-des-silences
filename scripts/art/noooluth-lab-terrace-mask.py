#!/usr/bin/env python3
"""Authored exposure matte for the approved 1672×941 laboratory plate.
R = outdoor colour/exposure; G = open air/floor for precipitation;
B = distant sky/canopy, not the terrace or its furniture.
The matte is deliberately independent of the approved painting and collision."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'apps/game-desktop/assets/noooluth-lab/terrace-exposure.png'
SIZE=(1672,941)
SCALE=3
def plane():
    return Image.new('L',(SIZE[0]*SCALE,SIZE[1]*SCALE))
def paint(im,pts,value=255):
    ImageDraw.Draw(im).polygon([(round(x*SCALE),round(y*SCALE)) for x,y in pts], fill=value)
# Inner side of the carved arch, sky, outer balcony and stone floor.
exterior=[(991,0),(985,28),(972,40),(947,54),(915,78),(892,105),
 (880,141),(874,180),(874,215),(880,249),(890,284),(896,335),
 (889,373),(880,400),(869,416),(941,425),(1097,441),(1170,438),
 (1178,413),(1206,411),(1270,432),(1340,454),(1360,431),(1405,426),
 (1432,463),(1449,481),(1495,481),(1502,428),(1519,411),(1554,409),
 (1580,402),(1598,405),(1640,418),(1672,413),(1672,0)]
# Trace the cavern roof separately; its stone silhouette, projecting into sky, is
# not outdoor air. Preserve it and the arch from the weather filter.
roof=[(991,0),(1672,0),(1672,75),(1655,65),(1641,49),(1634,17),
 (1619,34),(1613,72),(1600,87),(1593,75),(1585,43),(1576,20),
 (1455,0),(1393,0),(1360,17),(1348,0),(1336,0),(1318,32),(1302,4),
 (1288,59),(1274,28),(1264,97),(1251,94),(1238,65),(1228,25),
 (1199,0),(1183,25),(1172,39),(1163,28),(1154,57),(1144,48),
 (1136,13),(1119,40),(1109,78),(1089,40),(1080,22),(1070,64),
 (1057,56),(1041,85),(1033,61),(1025,83),(1018,114),(1010,95),
 (1003,58),(986,76),(976,85),(966,106),(959,123),(949,89),(939,74),
 (930,81),(918,97),(904,105),(895,119),(888,130),(892,105),(915,78),
 (947,54),(972,40),(985,28)]
sky=[(874,0),(1672,0),(1672,310),(1620,286),(1586,278),(1537,265),
 (1474,251),(1415,237),(1360,228),(1292,217),(1220,208),(1156,204),
 (1089,206),(1038,215),(983,217),(935,239),(888,250)]
# Protect the *complete* painted foreground silhouettes. The conservative
# rectangles/polygons leave small dry halos, preferable to streaks across brass.
objects=[
 [(1177,158),(1178,145),(1251,113),(1432,53),(1455,64),(1460,87),
  (1351,140),(1334,193),(1330,225),(1374,302),(1361,328),(1190,328),
  (1188,298),(1229,237),(1254,192),(1184,184)],
 [(999,267),(1011,242),(1055,242),(1069,267),(1072,346),(994,346)],
 [(1412,314),(1424,268),(1448,266),(1472,274),(1487,312),(1527,318),
  (1533,388),(1412,391)],
 [(1545,353),(1592,348),(1596,396),(1543,396)],
 [(951,183),(983,181),(989,231),(953,234)],
 [(1154,178),(1181,177),(1185,229),(1153,232)],
 [(1396,204),(1426,202),(1433,259),(1396,263)],
 [(1555,223),(1597,220),(1604,289),(1554,289)],
 [(873,212),(911,209),(940,250),(923,358),(890,369),(877,333)],
 [(1460,245),(1514,244),(1508,311),(1474,310)],
 [(1593,282),(1672,287),(1672,412),(1600,404),(1582,357)],
 [(1170,411),(1195,405),(1380,466),(1390,492),(1356,526),(1168,477)]]
r,g,b=plane(),plane(),plane()
paint(r,exterior);paint(r,roof,0)
paint(b,sky);paint(b,roof,0)
# Precipitation not permitted under the arch nor on furniture, wall lamps etc.
g=r.copy()
for obj in objects:paint(g,obj,0);paint(b,obj,0)
# Intersect sky with exposure, avoiding its nominal strip inside the arch.
from PIL import ImageChops
b=ImageChops.multiply(b,r)
r,g,b=[p.resize(SIZE,Image.Resampling.LANCZOS) for p in (r,g,b)]
Image.merge('RGB',(r,g,b)).save(OUT,optimize=True)
print(OUT)
