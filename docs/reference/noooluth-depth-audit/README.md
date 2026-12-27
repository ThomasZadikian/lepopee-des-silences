# Audit profondeur / collisions No'Ooluth — d5234da
Lecture uniquement, aucune modification du projet.

**Conclusion : l'architecture 16 couches est réelle et les chemins passent les tests, mais les éléments ne sont pas individuellement certifiés.** La peinture entière est le fond, les coupes reprennent les pixels de cette même plaque, les props indépendants sont de vrais alphas. Ainsi le volume d'illustration n'est pas seize plans séparés par plaque.

## Inventaire complet
49 secteurs géographiques, 34 plaques jouables (capitale incluse), 15 plaques décoratives dont relais technique. 28 registres, 79 entrées authored (dont deux techniques), 3 autres variantes nocturnes du bassin. Six états mondiaux. La matrice de 204 lignes couvre 34 plaques × 6 climats : 77 configurations authored, 85 réemploient leur état calm (teinte runtime), 42 correspondent à 7 secteurs sans registre. Les 79 variantes ont blockingRadius=0 sur tous les props; 201 props des calques de profondeur 7/9/10/12/13 possèdent un pied libre selon le masque du propre niveau parmi les 77 entrées jouables authored. Comprend beaucoup de fougères légitimement traversables; inspecter surtout objets rigides. 12 traversées supplémentaires dont 7 plaques alpha techniques. Contrôle géométrique statique des intersections de secteurs par grille 15px : aucun cas où un obstacle explicite de la plaque A était contournable via plaque B (hors overlays additionnels, échantillonnage non exhaustif).

## Preuves
NoOoluthTerrain.cs:11–13,487–505 : groupes distincts, ordre absolu fond/sol/eau/flore basse/premier plan, profondeur liée à Y pour 7–12 et 14. Personnage groupe 11 + hauteur réelle. Ground/upper indépendants, rampes seules autorisent changement de niveau.
NoOoluthTerrain.cs:625–680 : fond = Peinture intégrale; cuts = polygones avec UV de la même texture, sans alpha indépendant de la silhouette; props = véritables sprites alpha, parfois animés. Ombres de contact, lumière et particules réelles; les coupes et props devant le torse deviennent partiellement translucides (854–869).
NoOoluthTerrain.cs:115–124 : collision calculée séparément sur les polygones du sol et obstacles, éventuellement pieds rigides à rayon. NoOoluth.cs:418 : déplacement par échantillonnage du pied tous les 1,3 pixels, sans volume réel du corps.
Planche plates.jpg : huit plaques réelles (vert=sol praticable, rouge=obstacle, jaune=coupe) : Canopée calme, Canopée 3 sèche, Racines 2 calme, Bassin orage, Massif 2 orage, Voûte vivante calme, Rouge 2 orage, Marais 2 gel. Contours principaux soigneusement alignés; arches/ponts réels, crues et gel changent le sol. Tablier à Z=150, au-dessus du héros ground, au-dessous du héros upper; test natif le confirme.

## Défauts et risques
- P1 — Des obstacles peints ont des masques mais aucun cut recouvrant leur silhouette. Massif 2 orage : obstacles (1584.3,750.2), (1486.9,853.4), (829.9,1047.8), etc. contour rouge sans coupe coïncidente, voir planche. Certains simples cailloux n'ont pas besoin de cut; pour les roches hautes c'est un défaut à vérifier devant/derrière. Marais 2 gel : troncs (604,307.5) et (2336.6,178.9) dont coupe de la canopée est distincte du contour rouge au pied; la partie du tronc non détourée reste dessinée derrière le joueur.
- P1 — Props rigides traversables : Racines 2 calme/orage/nuit : forest-fern-tree.webp, pied (2254,231), 200×202.14, upper, layer12, radius=0 et pied libre dans masque upper. Racines 3 (2523.5,227.5), 210×212.25; Voûte vivante (1813,252), 165×166.77. Tous états par variantes/réemplois. Vérifier tronc et ajouter empreinte de collision si rigide; laisser fougères souples traversables. Racines 2 forest-tree.webp 390×393.93, layer10, pied (2723,794.5), radius=0 mais pied non confirmé praticable.
- P1 — Une seule coupe peut reproduire plusieurs surfaces à la profondeur d'une seule ancre, y compris pixels de fond dans les branches ajourées. Le bassin a zéro cut dans ses 6 états et 34 props alpha; besoin de contrôle de berge, ne pas considérer automatiquement comme un défaut, grande partie du fond est inaccessible.
- P2 — Z quantifié par y/6, décalage +2 acteur contre +1 tronc, donc ordre peut basculer trop tôt de quelques pixels. Vérifier poses à −24, −12, −6, 0, +6, +12 et +24 px autour des pieds; découper proprement hauteur des troncs/ponts. Les props non collidables et le point seul du pied sont une politique à expliciter, sinon chevauchements visuels.
- P2 — Les contrôles existants valident profondeur du pont, pas la silhouette ou chaque objet. Le simple nom de 16 groupes ne constitue pas un contrôle artistique.

## Validation réelle Godot (binaire existant disponible, sans rebuild, pas de capture visuelle des acteurs pixel par pixel)
Regional-smoke : NOOOLUTH_REGIONAL_CLIMATE_OK six états, 28 zones adaptées, 62 découvertes, 38 raccords chaque état; 30 changements de climat orientés; NOOOLUTH_FLOOD_DECK_OK et collision index/exact, itinéraires locaux, accès climatiques.
Traversals-smoke : NOOOLUTH_TWELVE_TRAVERSALS_OK : 34 plaques, 38 permanentes, 12 exclusivités, passage réel dans les deux sens.
Basin-smoke : voir log : quatre variantes de nuit, six états, évacuation et rechargement, canal et retour nocturne vérifiés.

## Corrections recommandées
1. Imposer un contrat par objet rigide : texture alpha séparée ou coupe finement détourée, ancre au contact réel, taille normalisée, empreinte de collision au niveau approprié; distinction rigide/fougère souple/décor au sol/lumière. Ne pas détourer tous les éléments en rectangles.
2. Priorité Racines 2/3 et Voûte vivante (ponts, niveaux, arbres), Marais 2 gel (troncs), Massif 2 orage (obstacles isolés), Canopée, puis Rouge, Crêtes, Bassin, transitions. Tester tous états réellement authored et repli.
3. Mettre un parcours visuel de diagnostic par carte (tour de chaque objet, caméra stable, passage devant, derrière et sous les arches). Tests automatisés des empreintes, ancrages, profondeur et masques, interactions avec climats et reprises.
4. Ne pas prétendre avoir 16 plans indépendants dans chaque tuile ni remplir artificiellement les seize couches; garantir contrat d'asset et comportement observé. Ne déclarer chaque secteur conforme qu'avec preuve de rendu.

Fichiers : matrix.csv (204 configurations), walkable-props.csv (candidats, pas erreurs systématiques), obstacles-without-cut.csv (heuristique de recoupement par sommets, pas preuve automatique), plates.jpg (8 vues réellement inspectées), logs natifs.

## Passe visuelle élargie
Les quatre planches all-1.jpg à all-4.jpg ont été inspectées : 89 configurations réellement disponibles (79 variantes, 3 nuits complémentaires, 7 plaques de base). Il s'agit d'une vue d'ensemble des plaques et contours, pas de captures du joueur sur chaque objet. Remarques supplémentaires :
- Marais 1/2/3 : le problème de séparation tronc/couronne se répète, y compris arbre central à la lisière du lac (marsh-calm et dry) et les trois arbres de marsh-3.
- Bassin sec : le grand squelette qui émerge du sol a un obstacle mais aucune coupe; il mérite une vraie couche de profondeur propre, contrairement aux fonds aquatiques infranchissables. La logique de cette zone a été testée, pas l'occlusion du squelette.
- Rouge (1 à 4) : plusieurs massifs végétaux au milieu de parcours ont des contours d'obstacle sans découpe, malgré une hauteur visuelle importante. Crêtes 3 : beaucoup plus d'obstacles que coupes, essentiellement petits cailloux, priorité moindre.
- Canopée 4 et Massif 3 : gros rocher oblique et arbres de la falaise à vérifier; les limites générales sont correctement alignées. Les transitions t3/t4 ont chemins additionnels selon climat et les grands ponts des Racines et Voûte sont cohérents visuellement, hors interactions des props alpha. 

## Correctif du 26 décembre
Les trois cas fern-tree de Racines 2, Racines 3 et Voûte vivante ont été corrigés dans leurs douze variantes : contact au tronc distinct du pied graphique, empreinte strictement au niveau supérieur. Voir [trunk-fix.md](trunk-fix.md). Les six climats ont été validés par les 18 contrôles natifs. Les autres constats (notamment squelette du bassin sec, troncs peints des marais, rochers et massifs sans détourage suffisant) demeurent à traiter. Les CSV ci-dessus constituent l'état initial de l'audit, pas une liste de défauts tous confirmés/corrigés.

## Seconde passe
Voir [phase2.md](phase2.md) pour les corrections supplémentaires de silhouettes des marais, massif, canopée, rouge et squelette du bassin ainsi que les appuis des accessoires rigides. Les anomalies initiales listées ci-dessus constituent désormais l'état de référence avant correction, pas le verdict de la nouvelle version. Le corpus de matrices reste la photographie de l'audit initial.
