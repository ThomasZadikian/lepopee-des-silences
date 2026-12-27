extends RefCounted

# Les positions du dessin, des appuis et des seuils proviennent des mêmes lignes.
# Les deux extrémités de chaque ligne sont praticables avant l’ouverture.
const LINES=[
	[Vector2(360,464),Vector2(412,467),Vector2(462,447),Vector2(505,422),Vector2(561,419),Vector2(608,437),Vector2(648,462),Vector2(691,488),Vector2(724,520),Vector2(731,554),Vector2(722,588),Vector2(736,620),Vector2(772,649),Vector2(814,675),Vector2(845,704),Vector2(860,740)],
	[Vector2(996,224),Vector2(1007,260),Vector2(1036,287),Vector2(1086,304),Vector2(1138,316),Vector2(1178,339),Vector2(1196,373),Vector2(1192,404),Vector2(1176,450)],
	[Vector2(691,488),Vector2(740,471),Vector2(780,446),Vector2(816,421),Vector2(864,408)],
	[Vector2(1496,403),Vector2(1450,412),Vector2(1406,427),Vector2(1360,430),Vector2(1328,454),Vector2(1270,458),Vector2(1218,455),Vector2(1176,450)]
]
const SITES=[Vector2(864,408),Vector2(1138,316)]
const ENDS=[[Vector2(360,464),Vector2(860,740)],[Vector2(996,224),Vector2(1176,450)]]
