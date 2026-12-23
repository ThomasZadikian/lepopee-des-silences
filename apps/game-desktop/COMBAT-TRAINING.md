# Combat de profil dans Godot

Référence de comparaison web : `85f0aa289290e8e826cecb720a42b0a007755c64`, dossier `apps/game-client/src/features/side-battle`. Le jeu charge les ressources localement. Le projet .NET référence directement GameEngine.Application.

## Lancer

Depuis ce dossier, avec Godot 4.8 .NET et le SDK .NET 10, importer les ressources puis compiler avec `dotnet build InfiniteWay.csproj`.

| Commande | Parcours |
| --- | --- |
| `godot -- --clearing-intro-preview` | Cinématique manuelle, bond puis combat |
| `godot -- --clearing-duel` | Rencontre du loup, sans cinématique |
| `godot -- --training --battle-preset=grand-mannequin` | Trois alliés et trois ennemis, caméra large |
| `godot -- --training --battle-preset=talent-rafale` | Techniques du Porteur |

Les options `--reduced-motion` et `--battle-autoplay` s’ajoutent après le séparateur. La lecture automatique sert à la capture. Elle ne constitue pas un test d’équilibrage. Le Grand mannequin utilise la configuration renforcée du jeu. La clairière utilise la fiche initiale du Porteur et un profil provisoire de loup.

A sélectionne Attaque. Clic ou touche numérique pour cibler. G active Garde, T ouvre les techniques, O les objets, D le déplacement et P l’attente. Hors ciblage, cliquer sur une figurine pour ouvrir sa fiche. Échap passe une annonce, annule un choix ou ouvre le menu. Le journal et le bilan des dégâts sont consultables pendant les décisions.

## Architecture

- `SideBattle.tscn` reçoit les instantanés `TacticalCombatRuntimeDto`. `SideBattle.cs` déroule les événements dans leur ordre et récupère le résultat du moteur après la dernière animation. Les PV interpolés à l’écran ne servent jamais à valider un ordre.
- `SideBattleSession` utilise les gestionnaires du Game Engine pour les techniques, les objets, la contre-garde, le changement de rang, la fuite et la fin de tour. Le dépôt en mémoire est réservé aux traversées d’essai. La résolution des entraînements est partagée avec le moteur et ne produit aucun butin de campagne.
- Pour une traversée spatiale, le propriétaire de la carte instancie `SideBattle.tscn`, passe une `SpatialBattleSession` à `Bind` avant ajout dans l’arbre et écoute `Finished`. Il conserve la responsabilité de la sauvegarde, du retour à la carte, des séquences scénarisées et des récompenses. Fournir le contexte de traversée, le combat en cours et les événements initiaux. Le transport sait adresser les tours du Hall et le duel Him’Lit. Il conserve l’identifiant d’une requête sans réponse et interdit les commandes absentes du contrat spatial. Cette interface a été exercée sur doublure. Les cartes du Palais restent des laboratoires dans le client natif.
- `BattleProjection` reprend les sièges, la profondeur, les deux caméras et les dimensions de `rankBoard.ts`, `formation.ts`, `fighterVisualScale.ts` et `illustratedCombat.ts`. Les dimensions sont celles du cadre projeté, avant déformation, dans un viewport logique de 1 672 × 941. Le loup n’existait pas sur le web. Son cadre à cette résolution reste large de 190 unités pour un rapport 3:2. Les étiquettes évitent les figurines indépendamment de la projection.
- `BattlePaint` lit le manifeste des atlas originaux et charge les textures nécessaires à l’action. Les figurines identiques déjà présentes dans training sont réutilisées. Les effets communs utilisent l’ancre, la cadence et la phase du manifeste. Les chorégraphies spécialisées de chaque sort et les compositions Three.js n’ont pas toutes d’équivalent natif.

## Vérification et limites

Lancer `scripts/verify-native.ps1`. Les valeurs attendues de `SideBattleChecks` ont été relevées en exécutant les fonctions TypeScript de référence en 1 600 × 900. Les 13 sièges couvrent un duel, un groupe de quatre contre trois et une configuration avec boss. Le contrôle porte sur les coordonnées au sol et les dimensions projetées. Il ne prouve pas une identité pixel par pixel des deux moteurs graphiques.

Les contrôles exercent aussi les quatre dispositions historiques, une cible périmée, les dégâts de base, la contre-garde, la présence de Rafale, un consommable injecté pour le test, le rechargement du combat en mémoire, une réponse perdue puis rejouée, le passage du loup au verdict et le retour au titre.

Restent à porter ou valider en situation de campagne les dialogues et défaites scénarisés, les effets particuliers des héros et boss, les fonds animés, la reprise durable, la résolution des gains et les régressions visuelles pour toutes les tailles d’écran. L’exécution native ne dépend pas du client web retiré.
