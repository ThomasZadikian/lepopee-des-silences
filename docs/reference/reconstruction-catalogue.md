# Reconstruction du Catalogue

Le lanceur local ouvre les pièces explicitement raccordées, sans réimporter le catalogue historique.
Le Hall conserve son jeu de données publié. Le Palier reprend uniquement la pièce et le bestiaire documentés ci-dessous. La structure des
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
  Le pack historique n’est jamais chargé en bloc.
- Le moteur compose des groupes de 1 à 3 résidents distincts ; le Veilleur n’est
  jamais seul. Les anciennes fiches du Hall restent stockées, mais ne participent
  plus au tirage lorsque le bestiaire reconstruit est présent. Rareté et talents
  suivent les règles de la campagne, pas les réglages de l’atelier. Les nœuds
  n’ont plus de classe de danger ni de bonus liés à cette classe.
- Huit étapes de graphe précèdent la porte dans les nouvelles traversées. Elle mène au Palier si celui-ci est publié, y compris au retour dans le Hall ; seul le premier passage déclenche le duel. Un Repos est
  tiré parmi les deuxième à quatrième rangées ; la Halte du seuil et le
  Comptoir sont hors graphe. Le premier passage enchaîne le
  [duel scénarisé de Him’Lit](../sfd/125-himlit-au-seuil.md), sa conclusion
  et la salle suivante, sans victoire ni butin. Une nouvelle instance donne
  +2 % de caractéristiques aux nouveaux ennemis par salle franchie, sans
  nouvel ajout lors d’une reprise. **Attaque** fonctionne sans équipement
  ni sort attribué. Aucun événement Présence n’est tiré sur le graphe.
  Le [kit de départ du Palais](../sfd/040-progression-et-equipement.md) est
  équipé en Commun à l’ouverture d’une nouvelle traversée normale ; ses
  paliers et l’Éclat de forge sont publiés à part de l’ancien catalogue.

## Le Palier

- Le Palier (`room.palier`) suit le Hall après la conclusion scénarisée, sans gain de butin. Au premier passage, l’équipe retrouve tous ses PV sans récupérer de mana. Un Repos facultatif est accessible dès l’entrée ; le Comptoir conserve le fonctionnement commun.
- Les rencontres ordinaires utilisent le Copiste aveugle, la Page inachevée, l’Écho de politesse et le Porteur de Plateau. Les trois premières fiches reprennent leurs valeurs historiques sans rééquilibrage ; la dernière réutilise la définition existante.
- La porte des Couloirs et celle de Méditation restent fermées tant que leur destination n’est pas raccordée. Le retour temporaire au Hall évite une impasse de traversée. Le Tome est présent visuellement, sans rencontre jouable ni génération de règles à partir de la maquette. Voir la [référence artistique V2](palier-v2.md).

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

### Stock du Comptoir du Hall

La carriole ne lit plus la table historique `reward.item.default`. Son seul article à l’achat est le Reste de thé, s’il est disponible dans le Catalogue. La vente de consommables admissibles ne dépend pas du stock. Les anciennes définitions ne sont pas purgées, et les autres usages de la table hors du Hall ne changent pas. Voir [Marchand du Hall](../sfd/040-progression-et-equipement.md#marchand-du-hall).
