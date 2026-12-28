# Combat de profil dans Godot

Référence de comparaison web : `85f0aa289290e8e826cecb720a42b0a007755c64`, dossier `apps/game-client/src/features/side-battle`. Le jeu charge les ressources localement. Le projet .NET référence directement GameEngine.Application.

## Lancer

Depuis ce dossier, avec Godot 4.8 .NET et le SDK .NET 10, importer les ressources puis compiler avec `dotnet build InfiniteWay.csproj`.

| Commande | Parcours |
| --- | --- |
| `godot -- --clearing-intro-preview` | Cinématique manuelle, bond, combat puis retour à la clairière et Camp |
| `godot -- --clearing-duel` | Rencontre du loup, sans cinématique |
| `godot -- --training --battle-preset=lavis-analyse` | Hall, quatre héros et Sentinelle du Seuil de niveau 5, branche Bastion |
| `godot -- --training --battle-preset=grand-mannequin` | Trois alliés et trois ennemis, caméra large |
| `godot -- --training --battle-preset=talent-rafale` | Techniques du Porteur |

Les options `--reduced-motion` et `--battle-autoplay` s’ajoutent après le séparateur. La lecture automatique sert à la capture. Elle ne constitue pas un test d’équilibrage. Le Grand mannequin utilise la configuration renforcée du jeu. La clairière utilise la fiche initiale du Porteur et un profil provisoire de loup.

Pour reproduire la séquence de référence dans le Hall, sélectionner Perce-nuit avec T puis Entrée. Comparer les cibles avec les flèches et confirmer le Porteur de Plateau. Faire attendre Mina avec P. Au tour de Satyr, ouvrir les Arts avec R, choisir Analyse et viser la Sentinelle. Entrée ouvre ses talents, Échap revient à la fiche puis au combat. Faire attendre Hizumi pour observer la préparation du Sceau. D ouvre les rangs à la décision suivante. Cet entraînement est indépendant de la sauvegarde de campagne.

A sélectionne Attaque. Clic sur les figurines ou touche numérique pour cibler ; la Garde de base reste dans le domaine, mais n’est pas proposée dans le menu fidèle à la référence web. T ouvre les techniques, O les objets, D le déplacement et P l’attente. Hors ciblage, cliquer sur une figurine pour ouvrir sa fiche. Échap passe une annonce, annule un choix ou ouvre le menu. Le journal est consultable pendant les décisions. Le bilan des dégâts est réservé au lancement explicite avec `--developer` (par exemple `godot -- --training --developer` ou `InfiniteWay.exe -- --developer`) ; il est absent du parcours joueur et des verdicts ordinaires.

## Architecture

- `SideBattle.tscn` reçoit les instantanés `TacticalCombatRuntimeDto`. `SideBattle.cs` déroule les événements dans leur ordre et récupère le résultat du moteur après la dernière animation. Les PV interpolés à l’écran ne servent jamais à valider un ordre.
- `SideBattleSession` utilise les gestionnaires du Game Engine pour les techniques, les objets, la contre-garde, le changement de rang, la fuite et la fin de tour. Le dépôt en mémoire est réservé aux traversées d’essai. La résolution des entraînements est partagée avec le moteur et ne produit aucun butin de campagne.
- Pour une traversée spatiale, le propriétaire de la carte appelle `BattleScreen.CreateForSession` avec une `SpatialBattleSession`, le décor (Hall ou Palier) et le titre, avant ajout dans l’arbre, puis écoute `Finished`. Il conserve la responsabilité de la sauvegarde, du retour à la carte, des séquences scénarisées et des récompenses. Fournir le contexte de traversée, le combat en cours et les événements initiaux. Le transport sait adresser les tours du Hall et le duel Him’Lit. Il conserve l’identifiant d’une requête sans réponse et interdit les commandes absentes du contrat spatial. Cette interface a été exercée sur doublure. Les cartes du Palais restent des laboratoires dans le client natif.
- `BattleProjection` reprend les sièges, la profondeur, les deux caméras et les dimensions de `rankBoard.ts`, `formation.ts`, `fighterVisualScale.ts` et `illustratedCombat.ts`. Les dimensions sont celles du cadre projeté, avant déformation, dans un viewport logique de 1 672 × 941. Le loup n’existait pas sur le web. Son cadre à cette résolution reste large de 190 unités pour un rapport 3:2. Les étiquettes évitent les figurines indépendamment de la projection.
- `BattlePaint` lit le manifeste des atlas originaux et charge les textures nécessaires à l’action. Les figurines identiques déjà présentes dans training sont réutilisées. Les effets communs utilisent l’ancre, la cadence et la phase du manifeste. Les chorégraphies spécialisées de chaque sort et les compositions Three.js n’ont pas toutes d’équivalent natif.

## Vérification et limites

Lancer `scripts/verify-native.ps1`. Les valeurs attendues de `SideBattleChecks` ont été relevées en exécutant les fonctions TypeScript de référence en 1 600 × 900. Les 13 sièges couvrent un duel, un groupe de quatre contre trois et une configuration avec boss. Le contrôle porte sur les coordonnées au sol et les dimensions projetées. Il ne prouve pas une identité pixel par pixel des deux moteurs graphiques.

Les contrôles exercent aussi les quatre dispositions historiques, une cible périmée, les dégâts de base, la contre-garde, la présence de Rafale, un consommable injecté pour le test, le rechargement du combat en mémoire, une réponse perdue puis rejouée, le passage du loup au verdict, le retour jouable à la clairière et l’arrivée à l’entrée ouest du Camp.

Les raccordements ci-dessous étendent ces contrôles au replay scénarisé, à la persistance et aux récompenses dans des parcours isolés. La validation visuelle exhaustive et la connexion à la progression réelle de campagne restent distinctes. L’exécution native ne dépend pas du client web retiré.

## Raccordements natifs supplémentaires

- `BattleReplay` reconstruit l'état de début à partir des événements autoritaires : PV/Garde/capacité, effets, rangs et renforts ; le HUD ne devient décisionnel qu’après réconciliation avec le dernier instantané. Le déplacement interpole les appuis de toute la formation. Les unités vaincues disparaissent du terrain, y compris les alliés.
- Les plaques de combat historiques du Hall (vitraux) et du Palier (archives V2) sont copiées à l'identique depuis les ressources archivées, avec les proportions originales. L'extinction des appliques et les sceaux suivent les événements, y compris la libération d'un rang vide. La poussière est un effet natif séparé ; aucune reconstruction Three.js du décor.
- Les 102 recettes/158 modules d'atlas sont validés ; les choix d'effets (soins, blocages, esquives, critiques, détonations, contrecoups, renforts) suivent les DTO, les cadences historiques et les impacts. Les boucles d'état Frénésie, Miniature et les marques de sceau restent actives selon les états du moteur. La chorégraphie exacte de chaque technique, ses trajectoires spécialisées et effets visuels dans chaque salle restent à contrôler sur les séquences réelles.
- Les cinq événements de réécriture de Him'Lit sont rejoués dans la vue, avec blocage du dialogue pour validation, portrait canonique, dossier masqué et verdict distinguant la défaite scénarisée. Le moteur décide des dégâts, rangs et issue. Le propriétaire de la carte devra confirmer les cinématiques d'entrée et sortie historiques lorsque le Hall sera effectivement raccordé au récit.
- `NativeCampaignSession` accepte les combats normaux, utilise les commandes et la résolution du Game Engine, conserve le combat et les offres dans une sauvegarde transactionnelle. Le verdict ouvre le choix de butin et une sélection réussie est persistée avant le retour, sans double attribution. La consommation du crédit durable du compte Player et les Catalog/Profile gateways du vrai parcours devront être fournis par son propriétaire. Les tests emploient un emplacement temporaire et un catalogue de contrôle, pas un ancien compte ou les récompenses du loup.
- `-- --native-campaign-smoke` vérifie la reprise active, le butin et son idempotence ainsi que le passage véritable par les boutons de l'interface. Les lanceurs de vérification et le contrôle de l'EXE exigent les marqueurs de réécriture, de replay, de timing, d'atlas et de campagne. Une vérification Linux locale ne remplace pas le passage CI Windows.

### Planches de personnages
Le rendu combat utilise les 13 planches originales du dossier web `hall-pixel`, copiées sans retouche depuis `85f0aa289`. `BattleCharsets` reprend la cadence de `hallPixelMotion.ts` : 16 cellules 192 × 144, ancre (96,132), facteur propre à chaque figurine, anticipation et impact logique à 54 % du mouvement, réactions de 350 ms déclenchées par les impacts confirmés. Les illustrations en pied ne remplacent plus ces planches ; elles restent utilisées pour les portraits et les figures dépourvues de planche dédiée. Le loup, absent de l'ancien client, conserve les poses de la clairière ; le Tome utilise ses textures et mouvements séparés. Les contrôles natifs exigent `SIDE_BATTLE_CHARSETS_OK`.

Pour comparer le rendu aux captures du Hall à quatre héros et trois ennemis : `godot -- --training --battle-preset=charset-reference-hall`. La composition et les sept charsets correspondent à la référence visuelle ; les statistiques de contrôle ne changent aucune fiche de campagne. Ce combat de développement est isolé du scénario et n'octroie aucune récompense.

### Bestiaire du prologue et Arts
`godot -- --prologue-enemies-preview` ouvre un combat isolé de quatre protagonistes contre le Veilleur et la Particule, sans modifier la sauvegarde actuelle. Les quatre Arts y sont débloqués; `R` ouvre leur liste. Les actions suivent la même chaîne de commandes que le combat de la clairière. `--battle-autoplay` montre les animations ennemies; `--reduced-motion` réduit le mouvement. Les sprites utilisent les 16 cellules et les appuis du registre commun. La plaque de décor est réservée à cette démonstration, pas à une nouvelle carte exploratoire.
