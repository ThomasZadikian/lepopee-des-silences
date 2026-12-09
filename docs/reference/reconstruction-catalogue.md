# Reconstruction du Catalogue

La branche de travail démarre sans l’ancien contenu de jeu. Aucun ancien objet,
sort, ennemi, PNJ ou butin n’est injecté dans une base neuve. La structure des
services et le moteur, dont la topologie, les décors et les règles de combat,
sont conservés. Une base déjà peuplée n’est pas purgée : l'ancien contenu et les anciennes
sauvegardes ne sont ni effacés ni convertis.

## Suspension et contrôle de publication

- Côté Catalog et Game Engine, `CatalogContent:RunsEnabled` vaut `false` par défaut.
  En mode brouillon les collections de jeu peuvent être vides ; les définitions actives
  présentes continuent à subir les contrôles d’intégrité.
- `GET /api/v2/traversal-availability` sépare l’accès à une traversée normale
  (`enabled`) et au combat d’essai (`developerTrainingEnabled`). La campagne reste
  suspendue dans le catalogue vide. Le compte et les sondes de vie restent disponibles.
- **En développement**, en ouvrant l’Île avec un compte Developer ou Administrator,
  un combat d’essai distinct peut démarrer sans catalogue d’objets, de compétences,
  de pièces ni de bestiaire. Les ennemis et compétences de test ne constituent pas
  du contenu publié. L’accès exige DevTools sur le serveur et se limite au compte
  propriétaire du test. `CatalogContent:DeveloperTrainingEnabled=false` permet de
  désactiver ce mode local sans ouvrir ou fermer la campagne.
- Réouvrir uniquement après publication et test d’un premier Hall complet sur
  une base de test. Configurer les deux services ensemble. Le contrôle de publication
  strict doit réussir et le premier départ, un combat, un nœud sans combat, le butin
  et la reprise doivent être vérifiés. Ne pas réactiver une ancienne base comme
  substitut au nouveau catalogue.

## Rareté et acquisition

Les cinq rangs des futurs objets sont Commun (gris), Non commun (blanc),
Rare (bleu), Épique (violet), Légendaire (orange). Le libellé accompagne la
couleur. Ne plus attribuer `Unique` au nouveau contenu. La provenance est une
donnée d’acquisition, pas une déduction faite à partir du nom de la fiche.
Un objet existant sans origine connue ne doit pas recevoir un lieu fictif.

## Boucle de combat du Hall

L’atelier est le premier point de test des nouveaux ennemis. Activer leurs
types dans le configurateur ne les publie pas dans le Catalogue de campagne.

- `CatalogContent:PublishHallCombatLoop=true` dans **Catalog** prépare l’entrée
  `palais` → `room.halldentree` sans inventer d’objet, de PNJ ni d’adversaire.
  Après cinq combats et la résolution de leurs récompenses, la porte crée une
  nouvelle instance du Hall. Aucun objet ni sort de départ n’est requis :
  **Attaque** fait partie des actions du moteur et le snapshot normal accepte
  un personnage sans sorts équipés.
- En mode strict pour cette boucle, publier au moins un résident ordinaire
  rattaché au Hall qui peut apparaître seul. Si le Veilleur est publié, il
  respecte sa règle d’escorte. Les deux nouveaux profils de l’atelier ne sont
  pas publiés automatiquement. Les définitions effectivement publiées, y
  compris leurs éventuelles techniques, restent soumises à l’intégrité du Catalogue.
- N’ouvrir la boucle qu’avec `CatalogContent:RunsEnabled=true` dans **Catalog
  et Game Engine** sur la base de test voulue. Laisser le réglage à false
  pendant le premier passage des ennemis à l’atelier. Vérifier récompenses,
  sauvegarde/reprise, puis trois portes successives (0 %, +2 %, +4 %, +6 %
  selon les salles déjà franchies). Aucune migration destructive n’est requise.
