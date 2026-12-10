# Essai visuel du Hall · HD-2D

Depuis une traversée dans le Hall, ajoute `?rendu=hd2d` à l’adresse de la partie puis recharge la page. Pour revenir au rendu habituel, retire ce paramètre. Le rendu par défaut, le décor des autres pièces et les sauvegardes ne sont pas modifiés.

- **Exploration** : le décor procédural reçoit une température plus chaude dans les hautes lumières, des ombres bleutées, une diffusion douce et une mise au point liée à la profondeur. Les figurines gardent leurs contours au premier plan.
- **Combat du Hall** : la même composition colorée et la profondeur s’appliquent au décor avant de dessiner les unités. Le texte, les cibles et les menus restent au premier plan et ne passent pas dans le filtre.
- **Prototypes, pas sprites définitifs** : les figurines demeurent des modèles générés par code, avec une trame de pixels fixe dans ce rendu. Aucun dessin de référence ou asset tiers n’est embarqué.
- **Coût et repli** : l’exploration réemploie le tampon de décor existant ; le combat ajoute une composition à résolution réduite (58 % par côté). Le mode SVG reste le repli normal si WebGL est indisponible. Le réglage d’animations réduites reste indépendant.
