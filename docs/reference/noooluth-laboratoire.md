# Observatoire de Moteno — première intégration jouable

Le laboratoire se trouve à gauche de la fontaine, dans l'annexe de la cité. Après le réveil de Mina, Moteno travaille dans le laboratoire (il n'est plus dupliqué dans la population extérieure). Trois assistants distincts : Yselle (calculs), Néran (cartes et relevés), Soria (optique et filtres). Chaque assistant dispose d'un portrait aquarelle original et d'un atlas 2176 × 640 de cinq orientations, huit poses de marche et appui normalisé (17 cellules par ligne : repos et 16 échantillons de marche). Déplacements courts entre postes, sans traverser les personnages ni les meubles.

Architecture : trois plateaux 1672 × 941, coordonnées de jeu propres à chaque niveau, 16 passes sémantiques ; silhouettes peintes réutilisées dans les plans de profondeur à l'appui, collision distincte, seuils et escaliers raccordés dans les deux sens. Aucun faux passage en façade aux étages. RDC : bureau et planétaire interactif, escalier droite vers la terrasse, gauche vers le sous-sol, porte sud de la cité. Étage : atelier d'optique et terrasse avec télescope interactif, escalier retour à droite. Sous-sol : chambre et réserves, éclairage artificiel exclusivement. Matières locales (bois, pierre, verre, engrenages et cuivre en petites quantités), sans Art ni mécanisme magique.

Le planétaire affiche sept cadrans dont les arcs représentent les 24 heures de chaque prochain jour, calculés depuis le vrai `NoOoluthAstronomy.Forecast()` (168 heures), pas une série fixe. L'interaction affiche les sept lignes horaires du panneau existant. Les filtres et le télescope disposent d'observations simples en attendant leur scène définitive. Les six états météorologiques teintent les fenêtres, l'extérieur et les personnages ; précipitations à l'étage extérieur, pas au sous-sol. L'horloge existante continue dans le bâtiment quand le joueur explore.

Le héros peut entrer au clavier ou en cliquant sur la porte ; seuils automatiques ; dialogues natifs avec portraits ; sauvegarde position/floor indépendante des coordonnées extérieures et de l'hôtel. Les anciens fichiers sans `LabFloor` restent valides. La visite du laboratoire ne résout **pas** le futur briefing, ne donne pas le kit d'explorateur et ne lève pas les verrous de sortie de la ville. Le scénario sera ajouté selon la prochaine validation de Thomas.

Preuve `--noooluth-lab-smoke` : accès et collisions, circulation entre niveaux, huit poses des assistants, quatre habitants, approche au clic et portraits, planétaire, télescope, six climats, vraie archive manuelle temporaire au sous-sol et reprise de la scène native ; retour en ville et garde encore actif. Validations de régression de la ville, marché, hôtel, arrivée/rêve et reprise générale.

### Calendrier des saisons

La variante illustrée A validée remplace le tableau horaire. Le titre est « Calendrier des saisons ». Les sept médaillons futurs suivent `ForecastSeasons()` : les sept prochaines phases climatiques distinctes consécutives du modèle astronomique, sans rotation forcée ni données textuelles incrustées ; chaque climat réutilise sa propre peinture. Le médaillon de gauche utilise l'état réellement appliqué à la carte. Les sept cadrans du laboratoire suivent cette même liste. La consultation est modale, ne fait pas avancer l'horloge et en ressort par Fermer ou Échap. Les six états jouables, les appuis de secours, les cartes et leurs transitions existantes ne changent pas ici.

### Règles du temps validées

- Une saison prédite couvre une journée de 24 h, soit **75 minutes réelles** en exploration contrôlable. 06:00 à 18:00 = 37 min 30 ; 18:00 à 06:00 = 37 min 30. Aube et crépuscule sont des transitions progressives du filtre, non des géométries supplémentaires. L'Obscurité demeure un climat distinct de la nuit quotidienne.
- `NoOoluthSeasonClock` convertit `SeasonElapsed` en heure et phase. `SeasonDay` et `SeasonElapsed` sont persistés ; les anciennes archives démarrent à 06:00. Menus, conversations, rêves et cinématiques ne consomment pas le temps d'exploration. La géographie et ses routes climatiques restent inchangées jusqu'à l'aube suivante ; les appuis de sécurité et le préchauffage existants restent actifs.
- Les indices `AstralHour`/`AstralSeconds` sont des échantillons de la simulation historique, non l'heure affichée. À chaque aube, on passe à la phase suivante calculée du modèle. La prévision publique représente sept journées/saisons, jamais une rotation fixe. Le récit de la première arrivée (orage, rêve de Mina, retour à l'accalmie) garde son exception scénarisée.
- Un repos ordinaire à l'hôtel fait passer exactement une saison et retourne à 06:00 de la journée suivante, quelle que soit l'heure de départ. Le réveil rétablit les PV/PM maximaux des membres présents, y compris les K.O., sans altérer inventaire, équipement ou Hizumi absente ; le premier repos scénarisé soigne aussi. Rester aux abris 2/6/12 h fait simplement avancer l'heure affichée, avec changement de saison uniquement si l'aube est franchie.
- HUD : cadran de 24 h, heure, aube/jour/crépuscule/nuit ; prochain médaillon peint visible après découverte de la cité. Le filtre bleu nocturne est séparé du HUD et respecte la lanterne et les pigments bioluminescents. Les vitrages de l'hôtel/laboratoire et la terrasse reçoivent la même progression lumineuse sans changer de carte.

### Corrections de cohérence des intérieurs (audit visuel)

Le laboratoire conserve les peintures approuvées et les collisions/accès
existants. Chaque niveau habité a quatre découpes de vitrage et ses sources
de lumière incidente (le sous-sol reste sans lumière naturelle). Pour
l'observatoire, `assets/noooluth-lab/terrace-exposure.png` est une matte
d’exposition à la même résolution que le plateau, distincte du dessin et des
masques de déplacement : canal rouge = extérieur éclairé par les astres,
vert = air/sol exposé aux précipitations (hors instruments), bleu = lointain.
Elle se reproduit par `scripts/art/noooluth-lab-terrace-mask.py` (Pillow).
Le shader `NoOoluthTerraceNight.gdshader` utilise désormais les six états,
les phases horaires et le mouvement réduit ; **le fond et ses neuf coupes de
profondeur partagent le même matériau**. Les vitres utilisent leur shader
dédié. Aucun voile rectangulaire ne couvre le télescope ni le mur du
laboratoire ; les particules animées n'apparaissent que dans les zones
exposées. Les acteurs extérieurs reçoivent une teinte calculée d'après
l'exposition de leur pied, sans faire varier leurs appuis. Les astres restent
ceux peints dans le visuel approuvé, assombris à la nuit, et ne sont pas une
nouvelle simulation de leur trajectoire.

Le contrôle natif de profondeur vérifie les quatre vitres par niveau,
l'absence de vitrage au sous-sol, le matériau commun des coupes et le masque
d'exposition aux pieds et aux instruments. Pour le calendrier du RDC,
le point (835,400) correspond à la projection haute de son dessin : un
comparable personnage à cet appui doit se trouver derrière la coupe triée
au pied 630, le socle (835,550) reste non praticable et la saillie avant
à y665 passe devant. Ne pas élargir automatiquement un collider à la
silhouette haute d'un meuble. Les tests de parcours et d'interactions
préexistants ne sont pas remplacés par ces invariants.

Hôtel : le modèle de teinte du Porteur est partagé par les résidents,
compagnons de conversation, dormeurs et mobilier, calculé à leur propre
position et non à celle du héros. Les huit vitres de l'étage ont chacune
une source incidente ; aube, crépuscule et nuit suivent la saison réelle.
Cette retouche ne change ni les résidents, ni leurs dialogues, ni
leurs déplacements, ni les proportions du mobilier. Althéa et Véra
conservent leurs identités approuvées (longue tresse et livre contre
tresse courte et sac) ; la similitude de leur palette ne justifie pas
une nouvelle identité sans proposition artistique.
