# Vérification et livraison

Référence d’exploitation et de contribution pour **Le tome des silences - Infinite way**. Avant de modifier le jeu, vérifier la branche et le SHA visés, le diff déjà présent et les tests qui vérifient le comportement actuel.

## Lancer le jeu sous Windows

Prérequis : Git, Windows PowerShell 5.1, Docker Desktop démarré, SDK .NET conforme à [`global.json`](../../global.json) (10.0.400, dernier correctif de cette série autorisé), Node.js 24 et npm. La CI verrouille une version Node précise dans [le workflow client](../../.github/workflows/_frontend.yml).

Dans un clone de travail propre, depuis la racine :

```powershell
git fetch origin
git switch develop
git pull --ff-only origin develop
.\scripts\dev\start-dev.ps1
```

Si le pull rapide est refusé ou que le worktree contient des changements, examiner la divergence : **pas de reset forcé, de checkout en écrasant les changements, ni de push forcé**.

Le [lanceur PowerShell](../../scripts/dev/start-dev.ps1) vérifie que les ports UI/API sont libres, installe les dépendances npm du lockfile, démarre et attend les trois Postgres de [`docker-compose.dev.yml`](../../docker-compose.dev.yml), configure les accès locaux, lance les trois API, attend leurs endpoints de vie, puis démarre Vite. Les API font les migrations EF au démarrage en environnement `Development`; Catalog applique l'initialisation demandée par le script et valide l’intégrité du contenu. Employer les paramètres du lanceur plutôt que mélanger une session configurée manuellement avec ses URL et sa chaîne de connexion.

| Composant | Vérification locale |
| --- | --- |
| Client | [localhost:5173](http://localhost:5173/) |
| Game Engine | [localhost:5187/health/live](http://localhost:5187/health/live), Postgres sur `127.0.0.1:5432` |
| Player | [localhost:5189/health/live](http://localhost:5189/health/live), Postgres sur `127.0.0.1:5433` |
| Catalog | [localhost:5193/health/live](http://localhost:5193/health/live), Postgres sur `127.0.0.1:5434` |

- [`stop-dev.ps1`](../../scripts/dev/stop-dev.ps1) arrête les processus et les conteneurs ; il n’efface pas les volumes. [`reset-dev-db.ps1`](../../scripts/dev/reset-dev-db.ps1) efface **les trois volumes de développement** après confirmation. Ne l’utiliser que sur demande explicite ; l’absence d’exigence de rétrocompatibilité ne vaut pas permission de supprimer une base.
- Avec ce lanceur, un compte Developer ou Administrator voit **DevTools** en exploration et en combat, dans l’Île ou dans une traversée normale. L’ancien Atelier de cartes n’est pas disponible. Saisir le jeton local affiché par le lanceur dans le panneau DevTools. Ne pas publier ce jeton ni le traiter comme un identifiant de session. La disponibilité de la route et les conditions d’accès sont dans le [routeur](../../apps/game-client/src/app/router/index.ts) et les [endpoints DevTools](../../services/game-engine/src/Leds.GameEngine.Api/DevTools).
- **Avancer de plusieurs salles** dans DevTools saute les événements en suivant un chemin jusqu’à la sortie. La limite de 10 s’applique à une commande, pas à la traversée. Le panneau affiche le nombre réellement franchi et la raison d’un arrêt (combat, butin, résolution en cours ou absence de chemin vers la sortie).
- Si le téléchargement de Postgres expire avant la réception des en-têtes, diagnostiquer Docker Desktop, son contexte et son proxy avant de conclure à un problème de seed ou de remplacer l’image. À l’inverse, « Catalog integrity validation failed » se produit après connexion : examiner les paramètres de seed et les premières erreurs dans la fenêtre Catalog. Si un port est pris, vérifier d’abord que l’ancienne instance est arrêtée.
- Un `/health/live` vert ne prouve pas qu’une run est jouable. En cas de changement fonctionnel, parcourir au moins connexion/sélection, entrée dans le Hall, déplacement jusqu’à un repère, interaction explicite, combat normal, passage au Palier puis reprise à la dernière position enregistrée. Relever ce qui a réellement été testé, y compris les conditions de navigateur et le SHA.

## Reproduire les contrôles

Depuis la racine, pour une modification de parcours ou de combat :

```sh
dotnet test services/game-engine/Leds.GameEngine.slnx
dotnet test services/player/Leds.Player.slnx
dotnet test services/catalog/Leds.Catalog.slnx
```

Côté client :

```sh
cd apps/game-client
npm ci --ignore-scripts
npm run typecheck
npm run test:coverage
npm run build
```

Leur exécution locale ne remplace pas l’ensemble de la [CI](../../.github/workflows/ci.yml). Le workflow appelle les checks des trois API, des briques partagées, du client, de la cohérence EF et du lanceur Windows. Il importe les rapports dans SonarCloud et agrège les résultats sous `build`. [Security](../../.github/workflows/security.yml) est un workflow distinct : tests de dépendances, audit et CodeQL. Ne jamais dire « CI verte » pour une branche ou un SHA dont les checks n’ont pas tourné.

- [.NET](../../scripts/ci/test-dotnet-component.sh) : 80 % minimum **par composant** sur les lignes, branches et méthodes, avec cible interne de 85 % non bloquante. Les rapports sont sous `artifacts/test-results/<composant>` et `artifacts/coverage/<composant>`. Pour reproduire exactement un job, prendre dans [`ci.yml`](../../.github/workflows/ci.yml) ses trois arguments et exécuter `dotnet tool restore` avant le script.
- [Client](../../apps/game-client/vite.config.ts) : 80 % sur les lignes, branches, fonctions et instructions ; sortie sous `apps/game-client/coverage`. Les métriques Sonar sont distinctes : [le workflow Sonar](../../.github/workflows/_sonarcloud.yml) attend le Quality Gate configuré à distance, dont le seuil n’est pas défini par les seuils locaux. Une analyse non lancée ou un jeton manquant n’est pas un résultat vert.
- [Hygiène](../../scripts/ci/verify-test-hygiene.sh) : pas de tests concentrés/désactivés (`.only`, `.skip`, `.todo`, `[Fact(Skip=...)]`, etc.) dans les sources des projets, les scénarios Playwright et les tests des scripts de développement. Tester chaque comportement de production ajouté. Si un essai est uniquement temporaire, l’écarter du changement livré ; ne pas élargir une exclusion ou masquer une régression pour faire monter le taux.
- [Migrations EF](../../.github/workflows/_migration-consistency.yml) : tout changement de modèle doit être accompagné de sa migration et de son snapshot cohérent. Pour le jeu, tester également les cas frontières (chemin bloqué, cible inatteignable, changement de rang, plusieurs ennemis, victoire/défaite). Les changements de rendu se jugent aussi sur une run réelle : test de logique seul ≠ validation visuelle.

## Comparer deux configurations de talents

Depuis le Hall, prépare les talents dans le Carnet, puis lance **Île des développeurs** avec la même composition adverse, les mêmes raretés, niveaux et profils. Garde l’équipement identique et n’utilise pas d’action DevTools qui modifie les PV ou les statuts. Joue plusieurs rencontres par configuration, avec un plan d’actions comparable, puis exporte les deux relevés via **Voir les dégâts** au verdict.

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

## Ce que les workflows prévoient actuellement

**Attention : cette configuration comporte encore des déclencheurs automatiques, contrairement à la règle de travail ci-dessus.** La lecture des fichiers d’une branche ne prouve pas que le workflow actif ou l’environnement GitHub correspondant est en place. Vérifier la branche par défaut, les déclencheurs réellement actifs et les protections d’environnement avant toute promotion demandée ; ne pas livrer en supposant qu’un push sur `develop` est sans effet.

1. [CI](../../.github/workflows/ci.yml) filtre actuellement les pushes et PR sur `develop` et `main`. Il propose un lancement manuel. Un push seul sur `feature/infinite-way` n’est pas dans cette liste. Le déclencheur du [workflow Security](../../.github/workflows/security.yml) est distinct.
2. [Release](../../.github/workflows/release.yml) écoute la fin de CI pour `develop`, puis filtre sur le succès et le dépôt source. La release produit des images OCI, un manifeste de révision et les trois bundles de migration EF.
3. [Deploy](../../.github/workflows/deploy.yml) définit un lancement manuel (SHA, identifiant du run Release, environnement) **et** un déclenchement après Release réussie sur `develop`, en ciblant alors `integration`. Les options déclarées sont `integration`, `preproduction` et `beta` ; elles ne certifient pas l’existence de ces environnements.
4. Le [workflow Compose](../../.github/workflows/_deploy-compose.yml) vérifie la correspondance du SHA, prépare une configuration protégée, applique d’abord les migrations, lance les images par digest et teste les quatre endpoints de vie derrière Caddy. Son retour à la version précédente restaure **les images**, pas les migrations de base. La définition Compose est [dans `deploy/compose.yml`](../../deploy/compose.yml). Ne jamais déduire d’une release ou d’une CI qu’une base a été migrée ou qu’un déploiement a réussi.
