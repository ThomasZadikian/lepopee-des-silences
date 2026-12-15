# Reconstruction du Catalogue

Le lanceur local ouvre la boucle de combat du Hall sans l’ancien contenu de jeu. Aucun ancien objet,
sort, ennemi, PNJ ou butin n’est injecté dans une base neuve. La structure des
services et le moteur, dont la topologie, les décors et les règles de combat,
sont conservés. Une base déjà peuplée n’est pas purgée : les anciennes définitions et les sauvegardes ne sont ni effacées ni converties. L’amorçage d’équipement part d’une liste fermée : les 13 pièces du Palais dans leurs 5 raretés et l’Éclat de forge. L’import de contenu externe ne peuple pas les définitions d’équipement.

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
- Le lanceur Windows active la campagne et ce premier palier dans **Catalog et
  Game Engine**. Pour un lancement manuel, exporter dans les deux services
  `CatalogContent__RunsEnabled=true` et `CatalogContent__PublishHallCombatLoop=true`.
  En dehors de ce lancement ou d’une configuration explicite, le mode brouillon
  reste le défaut. L’atelier local ne dépend pas de l’ouverture de la campagne.

## Rareté et acquisition

Les raretés d’objet utilisées sont Commun (gris), Non commun (vert), Rare
(bleu), Épique (violet), Légendaire (orange) et Chromatique (arc-en-ciel).
Le libellé accompagne la couleur. Ne plus attribuer `Unique` au nouveau
contenu. La provenance est une
donnée d’acquisition, pas une déduction faite à partir du nom de la fiche.
Un objet existant sans origine connue ne doit pas recevoir un lieu fictif.

## Boucle de combat du Hall

- `CatalogContent:PublishHallCombatLoop=true` dans **Catalog** publie l’entrée
  `palais` → `room.halldentree`, l’archétype nu du Porteur s’il manque,
  et les trois résidents : Porteur de Plateau, Sentinelle du Seuil et Veilleur.
  Le pack historique n’est pas chargé à cette étape.
- Le moteur compose des groupes de 1 à 3 résidents distincts ; le Veilleur n’est
  jamais seul. Les anciennes fiches du Hall restent stockées, mais ne participent
  plus au tirage lorsque le bestiaire reconstruit est présent. Rareté et talents
  suivent les règles de la campagne, pas les réglages de l’atelier. Les nœuds
  n’ont plus de classe de danger ni de bonus liés à cette classe.
- Quatre combats, puis un dernier choix (combat ou Repos sur les chemins concernés), puis **Retour au Hall** : une nouvelle instance donne +2 % des
  caractéristiques de base aux nouveaux ennemis, sans cumul supplémentaire
  lors d’une reprise. **Attaque** fonctionne sans équipement ni sort attribué.
  Aucun PNJ rencontré sur le graphe. Le [kit de départ du Palais](../sfd/040-progression-et-equipement.md) est équipé en commun à l’ouverture d’une nouvelle traversée normale ; ses paliers et l’Éclat de forge sont publiés à part de l’ancien catalogue.

### Butin des combats normaux

Un combat ne propose que les objets effectivement tirés dans les tables de ses
ennemis, sans minimum forcé, complément de la table générique ni soin ou baume
de secours. Il ne génère pas non plus de butin générique au sol. Une victoire
sans choix de butin revient au parcours via **Continuer**, sans attribuer de
récompense supplémentaire. Les gains garantis d’une rencontre restent distincts :
le [Majordome](../sfd/120-majordome-du-hall.md) conserve ses deux Éclats de forge
et son Reste de thé, affichés sous **Butin bonus**.

### Règles et achats

Les lois **Présentations, Reflet, Oubli partiel, Nom retenu, Témoin, Abondance,
Invitation, Impôt du Seuil, Prêteur, Chandelle et Sanctuaire** ne sont plus
publiées, tirées ni activées. Avec `CatalogContent:RunsEnabled=true`, le
Catalogue publie les [lois de campagne](../sfd/020-exploration-et-evenements.md#lois-ambiantes-dune-traversée)
au démarrage sans réinitialiser la base ni écraser les définitions existantes.
Le moteur tire la météo à l’entrée de chaque salle normale. Les dialogues conservent leurs choix et leur progression sans score de réputation ni blessures relationnelles des PNJ.

Le bilan de victoire affiche séparément les **Éclats du Palais** gagnés par
ennemi vaincu. Il s’agit du seul solde d’achat, crédité au compte sans passer
par la Besace. Les Éclats de forge du Palais restent réservés aux améliorations.
Aucun autre solde n’est utilisé, et aucun achat n’exige les anciens Éclats
de Him’Lit. Voir le [barème des victoires](../sfd/040-progression-et-equipement.md#éclats-du-palais-à-la-victoire).
