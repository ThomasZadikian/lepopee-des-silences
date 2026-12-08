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
- `GET /api/v2/traversal-availability` indique si les départs sont autorisés et donne
  le motif en cas de fermeture. Les routes de traversée et de bac à sable refusent
  alors les requêtes avec `503` avant tout traitement. Le compte et les sondes de vie
  restent disponibles.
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
