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

## Premier Hall jouable sur une base neuve : contrôle de livraison

- **Entrée et sortie.** Publier le monde actif `palais` avec `room.halldentree`
  comme entrée. Pour une vraie traversée, publier au moins une destination
  atteignable à la sortie (par exemple les Couloirs) et un contenu minimal
  cohérent pour y arriver. Le couloir de sortie générique n’est pas une fin de run.
- **Équipe capable de partir.** Un compte avec un personnage jouable, et un
  snapshot qui fournit des compétences de base valides. Le bootstrap brouillon
  crée un archétype vide ; le chemin normal n’accepte pas un snapshot sans
  compétences. Prévoir au minimum `skill.basic.strike` publiée et disponible
  chez le personnage (et la Garde si elle figure dans son kit). Aucune arme
  de départ ni arbre complet ne sont nécessaires pour ce premier palier.
- **Rencontres.** Publier le Veilleur (option Catalog `CatalogContent:PublishHallWatcher`)
  et au moins un autre résident ordinaire lié au Hall avec ses techniques actives.
  Le Porteur de Plateau **ou** la Sentinelle suffit comme premier compagnon ;
  les deux ne sont pas un verrou technique. Aucun boss n’est obligatoire en v0.1.
- **Choix non combattants.** Le contrôle strict exige au moins une définition
  active de compétence, d’ennemi, de PNJ et d’objet. Pour que le Hall corresponde
  à son interface, publier le Majordome (`npc.majordome`) avec son dialogue et
  un objet compatible avec le nœud Objet. Ce dernier demande encore explicitement
  `canon.item.lanterne` : publier la fiche voulue ou remplacer cette dépendance
  avant de rouvrir ; un objet arbitraire ne suffit pas. Repos et Souvenir ne
  nécessitent pas de nouvel inventaire ; le marchand a un secours, et une table
  de récompenses dédiée est utile pour un butin réel mais pas exigée pour une
  offre de combat (soins et choix de secours déjà présents).
- **Ouverture contrôlée.** Sur une base de test, appliquer le kit puis activer
  `CatalogContent:RunsEnabled=true` dans **Catalog et Game Engine**. Jouer départ,
  Repos/PNJ/Objet, combat (si possible Veilleur accompagné), récompense et sac,
  sauvegarde/reprise, puis une porte. Ne pas annoncer le Hall vérifié avant ce test.
