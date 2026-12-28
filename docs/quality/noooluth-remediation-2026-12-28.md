# No’Ooluth — remédiation de l'audit visuel du 28 décembre 2026

Base de travail : `cf9b0de21344b76bdee22193d1986a0b9eaf28e8` (lot 6 d’ASTRA). La branche de remédiation ne modifie ni les seuils d'expérience ni les récompenses ni les sauvegardes du lot 6. Les 16 groupes de rendu, 34 plaques, 38 jonctions permanentes et 12 passages climatiques demeurent le contrat.

## Décisions de qualité et couverture

| Ref | Traitement | Vérification / réserve |
| --- | --- | --- |
| A01 | H/H2 et T9/H : repeinture localisée commune aux deux plaques, avec chemin central et portes conservés. | Recomposition des peintures aux mêmes coordonnées, six climats ; vérifier en mouvement natif les coupes et les objets au bord. |
| A02 | Oréanes : profil complet existant, nouvelle planche de douze silhouettes directionnelles. Huit directions, cycle discret calé sur la marche. Plus de maillage sur leur cou ni leurs pattes. | 21 cellules et marges alpha, appuis logiques, mouvement réduit, pivots, taille projetée ; validation optique de pleine animation encore requise. |
| A03 | Givre et sécheresse : rehausser l'effet pour les plaques qui utilisent la peinture d'accalmie, compléter sept masques d'eau visuelle indépendants de la physique (T1, H, H2, D3 et bassin sec). | Résolution des six états ; fonds saisonniers déjà peints préservés. Pas de promesse de 204 peintures uniques. Vérifier les différences de palette en jeu. |
| A04 | D1/T4, D3/T3 : redessiner et raccorder la même berge, garder les routes ; retouche de la culée saisonnière calm-2 sans changer son alpha. | 228 vues statiques, premier essai écarté pour proximité d'un chemin. Les différences de palette bassin/ammonites/voûte reposent aussi sur la météo runtime. |
| A05 | G3 sécheresse : empreinte du tronc tombé corrigée sur le contact au sol, sans bloquer sa couronne. | 7 contacts bloqués, 4 voisinages et 4 tracés libres. |
| A06 | Bassin sec : poche d'eau résiduelle en masque visuel seul. | Water physique inchangé ; effet et route restent distincts. |
| A07 | Ancres, coupes et tabliers : classer les signaux ; conserver les premiers plans et cimes intentionnels, aucun déplacement arbitraire. | 54 signaux examinés ; contrôle sur six climats. |
| A08 | 14 contradictions apparentes : priorités des deux overlays climatiques légitimes. | Alpha opaque, chevauchement voulu, contrôle sur 14 points. |
| A09 | Trajet des Léviathins du bassin déplacé vers l'eau profonde commune aux deux saisons actives. | Appuis et courbes vérifiés ; pas de changement des masques de navigation. |
| A10 | Sept salamandres nocturnes : deux orbites resserrées, fuite limitée à la surface d'eau réelle. | Quatre variantes du bassin, échantillonnage des chemins et des directions de fuite. |
| A11 | Pause des menus : conserver les silhouettes et l'horloge de groupe ; apparition/disparition par fondu. Le terrain reste prioritaire si l'appui disparaît. | Scène réelle et simulation, présence intermédiaire, budget et streaming. |
| A12 | Culling des animaux selon silhouette projetée et hauteur, appuis d'aigrettes réajustés, ombres de l'Oréane par orientation, bob synthétique des Vélocères retiré. | Échelle du cuirassé endormi conservée (obstacle narratif). Observer les sorties de cadre aériennes. |
| A13 | Camp : empreintes de personnes elliptiques distinctes du rayon d'interaction, clic et clavier, patrouille qui cède. | Approches, retraite d'ancienne superposition, rayon d'interaction ; parcours du prologue. |
| A14 | Silas et Anselme : deux atlas complets, 5 vues originales et reflets pour 8 directions, appuis communs. | 90 cellules assemblées et 40 dessins distincts ; test des orientations et des marches. |
| A15 | Lentilles et Folie : micro-poches apparentes reliées par chemin continu en pas de 2 unités. | Pas de modification injustifiée. |
| A16 | Acte I : peinture validée non retrouvée ; garder le lancement existant en direct. | Non livré ; à arbitrer séparément avec Thomas, pas d'image de substitution imposée. |
| A17 | Vitrages complets du laboratoire : 4 au rez-de-chaussée, 4 à l'étage. | Polygones distincts, contrôle de masque. |
| A18 | Terrasse : masque RGB de l'extérieur, de la pluie hors des instruments et du ciel ; même matière des coupes et de la peinture. | Instruments protégés, sol et ciel traités, éclairage des acteurs cohérent ; recette native visuelle. |
| A19 | Planétaire : point derrière la projection et socle physique cohérents. | Test explicite, pas de collision factice. |
| A20 | Hôtel : teintes du lieu appliquées aux habitants, compagnons, dormeurs et mobilier, halos des vitrages. | Contrôles de profondeur et des états météorologiques. |
| A21 | Althéa/Véra : identités de référence différenciées par coiffure et accessoires. | Portraits et charsets approuvés conservés ; aucune nouvelle identité imposée. |
| A22 | Arènes Folie/Grotte : retirer la duplication opaque au profit d'une base cohérente, calques indépendants préservés ; premier plan de la clairière devant les acteurs. | Contrôle aux extrêmes de caméra, parcours natif ; validation graphique cible. |
| A23 | Référentiel lumière et caméra unifié ; rêve de Mina garde la peinture, le colosse et la présentation validée. | Retouches sur la projection réelle. |
| A24 | Ciblage combat : priorité à l'alpha de la pose visible, fallback accessible et définitions serveur conservées. | Tests ciblés sur silhouettes et ordre de rendu. |
| A25 | Obscurité et faune fondées sur le climat local de secteur, pas sur le climat global pendant un état mixte. | Test obscurité locale + nouveau climat ; transitions sûres et calendrier inchangés. |

## Contrat de recette

Les comparatifs sont des planches composées des ressources réelles du jeu, pas des captures GPU. Les tests Godot sans affichage vérifient les trajets, les invariants de profondeur (calcul, ordre relatif), le chargement, l'XP, les sauvegardes et les systèmes de jeu. Ils ne mesurent pas la beauté du résultat, le shader compilé/rendu sur la carte graphique cible, le rythme perçu ni les FPS. Le binaire Windows produit par le workflow candidat doit ensuite être parcouru visuellement sur les six états.

Tests principaux : `experience-smoke`, `desktop-flow-smoke`, `noooluth-regional-smoke`, `noooluth-ecology-smoke`, `noooluth-basin-smoke`, `noooluth-traversals-smoke`, `noooluth-lab-smoke`, `noooluth-town-smoke`, `noooluth-hotel-smoke`, `training-smoke`. Les marqueurs de non-régression sont également inscrits dans la suite générale/fixtures et le candidat Windows. Le lot 6 est inclus dans la suite générale et n'est pas remplacé par le chantier visuel.
