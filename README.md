# Le tome des silences - Infinite way

Roguelite narratif pour **Windows x64**. Le jeu est un projet distinct du livre *Le Regard d’Élise*, même s’il réemploie l’univers du Palais. L’adresse GitHub et les identifiants techniques `Leds.*` ne changent pas.

## Jouer

1. Extraire entièrement le ZIP Windows du jeu.
2. Ouvrir `InfiniteWay.exe`. Garder `InfiniteWay.pck` et le dossier `data_InfiniteWay_windows_x86_64` à côté de l’exécutable.
3. Choisir **Découvrir Le Palais**. Le parcours du premier jalon va du Camp des fouilles au Temple.

Le jeu ne lance plus de navigateur et ce parcours n’a pas besoin de Node.js, de Docker, d’un serveur de jeu ni du SDK .NET. Le Hall et le Palier sont conservés sans raccordement au prologue. **Infinity Way** reste en construction. Voir [le périmètre et les limites du portage](docs/reference/client-natif-windows.md).

Depuis un clone de développement, lancer le même exécutable avec :

```powershell
.\scripts\dev\start-game.ps1
# ou, si le ZIP a été extrait ailleurs :
.\scripts\dev\start-game.ps1 -GameDirectory 'C:\Jeux\Infinite Way'
```

## Tester une modification depuis VS Code

Installe le SDK indiqué dans `global.json` et Godot **4.8 stable .NET**. Sur Windows, définis la variable d’environnement utilisateur `GODOT4_MONO` avec le chemin de l’exécutable Godot se terminant par `_console.exe`, puis redémarre VS Code. Un exécutable `godot-mono` ou `godot` compatible dans le PATH convient aussi.

Ouvre le dépôt dans VS Code, puis **Ctrl+Maj+P → Tâches : exécuter une tâche → Infinite Way : lancer le jeu natif**. La tâche importe les ressources, compile les sources de ton dossier de travail et lance le jeu, sans serveur ni export. Utilise `git pull --ff-only` pour récupérer les modifications distantes avant de relancer. Ferme le jeu avant de relancer la tâche.

Chaque push sur `develop` conserve le ZIP Windows testé dans **Actions → CI** ; utilisez uniquement une exécution dont le contrôle global `build` a réussi. Les branches candidates `feature/introduction` et `feature/native-godot`, si elles existent, conservent leur construction Windows séparée dans **Actions → Windows desktop candidate**. Ce ZIP n’est pas requis pour les essais locaux.

## Développer et vérifier

Pour compiler, utiliser Godot **4.8 .NET** avec ses modèles d’export et le SDK demandé dans [global.json](global.json). Le parcours, l’export et le lancement du binaire sont décrits dans [Vérification et livraison](docs/reference/verification-et-livraison.md).

| Dossier | Responsabilité |
| --- | --- |
| `apps/game-desktop` | Lanceur Godot .NET, écrans, ressources et export Windows |
| `packages/palace-content` | Géométrie commune et sources artistiques conservées hors de l’exécutable |
| `services/game-engine` | Traversées, règles et simulation de combat |
| `services/player` | Comptes, sessions, personnages, équipement et progression |
| `services/catalog` | Définitions et contenu versionné |

Commencer par le [portail documentaire](docs/README.md) et les [règles de travail du dépôt](AGENTS.md). Le client navigateur est retiré de cette branche. Voir [le retrait du client web](docs/reference/decommission-web.md) pour l’archive, l’inventaire et les données conservées.

## Licence

Le code est sous [AGPL-3.0-only](LICENSE). Les noms, l’univers narratif, les personnages, les textes et les éléments créatifs sont traités séparément dans la [notice](NOTICE.md).
