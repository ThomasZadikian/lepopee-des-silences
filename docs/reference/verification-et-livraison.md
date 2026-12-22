# Vérification et livraison

Référence d’exploitation et de contribution pour **Le tome des silences - Infinite way**. Avant de modifier le jeu, vérifier la branche et le SHA visés, le diff déjà présent et les tests qui vérifient le comportement actuel.

## Lancer le jeu sous Windows

Pour jouer : extraire le ZIP Windows x64 et ouvrir `InfiniteWay.exe`. Conserver le PCK et le dossier du runtime .NET à côté de l’exécutable. Aucun navigateur, Node.js, Docker ou SDK n’est requis pour jouer au prologue.

Pour développer : installer Godot **4.8 .NET**, ses modèles d’export Windows et le SDK demandé par [global.json](../../global.json). Depuis un clone de travail propre, dans la branche convenue :

```powershell
.\apps\game-desktop\scripts\verify-native.ps1 -Godot 'C:\Outils\Godot\Godot_v4.8-stable_mono_win64_console.exe' -ExportWindows
.\scripts\dev\start-game.ps1
```

Le script de vérification importe les scènes, compile le C# et lance les scénarios automatisés dans Godot. L’export place l’exécutable, le PCK et le runtime dans `apps/game-desktop/release`. La CI lance aussi le **binaire Windows exporté** et vérifie que le titre, le parcours Camp → Temple et les entraînements atteignent leurs marqueurs de test. Vérifier également l’affichage et les contrôles du binaire sur le matériel cible : une exécution sans affichage n’est pas une validation visuelle.

Le Hall et le Palier ne sont pas raccordés au prologue. Les entraînements et les laboratoires sont distincts du parcours joueur. Les [critères du portage](client-natif-windows.md) distinguent ce qui est livré de la parité restant à atteindre.

### Outils web historiques, hors distribution joueur

Le [lanceur web de développement](../../scripts/dev/start-dev.ps1), les API et leurs tests sont conservés comme références de parité et outils internes. Leur utilisation explicite requiert Docker Desktop, Node.js 24 et le SDK .NET du dépôt. Le navigateur n’est pas un point d’entrée de l’exécutable.

- [Arrêt de la pile locale](../../scripts/dev/stop-dev.ps1) : arrête les processus et les conteneurs sans effacer les volumes.
- [Réinitialisation de la base de développement](../../scripts/dev/reset-dev-db.ps1) : destructive ; seulement sur demande explicite.
- Examiner toute divergence de branche avant d’intervenir : pas de reset forcé, de checkout écrasant des changements ni de push forcé.

## Reproduire les contrôles

Depuis la racine, pour une modification de parcours ou de combat :

```sh
dotnet test services/game-engine/Leds.GameEngine.slnx
dotnet test services/player/Leds.Player.slnx
dotnet test services/catalog/Leds.Catalog.slnx
```

Pour la comparaison avec le client web historique :

```sh
cd apps/game-client
npm ci --ignore-scripts
npm run typecheck
npm run test:coverage
npm run build
```

Leur exécution locale ne remplace pas l’ensemble de la [CI](../../.github/workflows/ci.yml). Le workflow appelle les checks des trois API, des briques partagées, du client historique, de la cohérence EF, du lanceur de développement et du nouveau binaire Windows. Il importe les rapports dans SonarCloud et agrège les résultats sous `build`. [Security](../../.github/workflows/security.yml) est un workflow distinct : tests de dépendances, audit et CodeQL. Ne jamais dire « CI verte » pour une branche ou un SHA dont les checks n’ont pas tourné.

- [.NET](../../scripts/ci/test-dotnet-component.sh) : 80 % minimum **par composant** sur les lignes, branches et méthodes, avec cible interne de 85 % non bloquante. Les rapports sont sous `artifacts/test-results/<composant>` et `artifacts/coverage/<composant>`. Pour reproduire exactement un job, prendre dans [`ci.yml`](../../.github/workflows/ci.yml) ses trois arguments et exécuter `dotnet tool restore` avant le script.
- [Client](../../apps/game-client/vite.config.ts) : 80 % sur les lignes, branches, fonctions et instructions ; sortie sous `apps/game-client/coverage`. Les métriques Sonar sont distinctes : [le workflow Sonar](../../.github/workflows/_sonarcloud.yml) attend le Quality Gate configuré à distance, dont le seuil n’est pas défini par les seuils locaux. Une analyse non lancée ou un jeton manquant n’est pas un résultat vert.
- [Hygiène](../../scripts/ci/verify-test-hygiene.sh) : pas de tests concentrés/désactivés (`.only`, `.skip`, `.todo`, `[Fact(Skip=...)]`, etc.) dans les sources des projets, les scénarios Playwright et les tests des scripts de développement. Tester chaque comportement de production ajouté. Si un essai est uniquement temporaire, l’écarter du changement livré ; ne pas élargir une exclusion ou masquer une régression pour faire monter le taux.
- [Migrations EF](../../.github/workflows/_migration-consistency.yml) : tout changement de modèle doit être accompagné de sa migration et de son snapshot cohérent. Pour le jeu, tester également les cas frontières (chemin bloqué, cible inatteignable, changement de rang, plusieurs ennemis, victoire/défaite). Les changements de rendu se jugent aussi sur une run réelle : test de logique seul ≠ validation visuelle.

## Comparer deux configurations de talents

Dans le client historique de référence, depuis le Hall, prépare les talents dans le Carnet, puis lance **Île des développeurs** avec la même composition adverse, les mêmes raretés, niveaux et profils. Garde l’équipement identique et n’utilise pas d’action DevTools qui modifie les PV ou les statuts. Joue plusieurs rencontres par configuration, avec un plan d’actions comparable, puis exporte les deux relevés via **Voir les dégâts** au verdict.

```sh
node scripts/dev/compare-damage-meters.mjs reference.json variante.json
node --test scripts/dev/tests/compare-damage-meters.test.mjs
```

Le comparateur indique les totaux d’équipe et par nom de héros, le différentiel de PV par manche, et signale les rencontres non terminées, partielles ou aux conditions différentes. Vérifie aussi le nombre de manches nécessaires, les critiques, les soins nécessaires et l’issue du combat avant de conclure. Deux combats seuls ne suffisent pas à lisser les jets ni les choix de l’IA.

## Git, promotion et branches

- Pour jouer au jalon livré, utiliser `develop`. Pour intervenir sur Infinite Way, dériver une branche de travail de `develop` ou reprendre une branche active explicitement désignée. Avant de modifier ou publier, constater SHA local/distant, base et état du worktree. Privilégier un seul flux de travail ; si une tâche doit partir en parallèle d’un développement non intégré, la dériver de la branche qui contient ce développement, avec un worktree distinct si nécessaire. Préserver les développements effectifs et ne pas modifier une branche sans rapport avec le travail.
- Ne pas ouvrir de PR, pousser, fusionner ou déployer vers `develop` ou `main` par automatisme. Attendre la demande explicite ; ne pas créer une branche `integration` au motif que le workflow connaît un environnement du même nom.
- Après une PR **effectivement fusionnée dans `develop`**, supprimer la branche source seulement si elle appartient à `ThomasZadikian/lepopee-des-silences`, si sa tête distante correspond toujours à la tête effectivement intégrée de la PR, et si aucune autre PR ouverte ne l’utilise (comme source ou cible). Lors d’un squash/rebase, utiliser le SHA de tête enregistré de la PR, pas supposer qu’il est identique au SHA de fusion. Vérifier toutes les conditions au moment de la suppression. Ne jamais supprimer `develop`, `main` ni une branche d’archive ; si la preuve manque, conserver la branche.
- Dans un compte rendu, séparer **changement publié/PR fusionnée**, **CI/Sonar/Security sur tel SHA**, et **déploiement** (environnement + SHA + vérification). Aucune de ces étapes ne prouve à elle seule les autres.

## Vérification et distribution

1. [CI](../../.github/workflows/ci.yml) couvre les PR et pushes sur `develop` et `main`. Le binaire Windows autonome rejoint le contrôle agrégé `build`. Les vérifications du client historique, des API, de Sonar et d’EF demeurent en place.
2. [Windows desktop candidate](../../.github/workflows/release.yml) peut être lancé manuellement ou après un succès de CI sur `develop`. Sur la révision testée, il exécute [la vérification Windows](../../.github/workflows/_native-windows.yml), puis conserve un ZIP et son SHA-256 comme artefact Actions. Cela ne crée ni tag ni release publique.
3. L’ancien enchaînement automatique Release → Deploy web est retiré de cette configuration. Le workflow natif, qui porte un autre nom, ne publie ni images OCI ni manifeste consommable par Compose, ne lance aucune migration et ne touche aucun déploiement. La configuration et les sauvegardes historiques restent disponibles pour une opération explicitement autorisée.

La lecture des fichiers d’une branche ne prouve ni leur promotion dans la branche par défaut, ni l’arrêt d’un environnement web existant, ni un résultat de CI. Vérifier ces états séparément.

Un push sur `feature/native-godot` déclenche le candidat Windows de ce commit. L’artefact n’est retenu qu’après les vérifications, sans publication web ni fusion automatique. Pour itérer sans attendre ce candidat, utilise la tâche VS Code **Infinite Way : lancer le jeu natif**.
