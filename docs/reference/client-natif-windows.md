# Client natif d’Infinite Way pour Windows

L’exécutable Godot .NET Windows x64 est le seul point d’entrée joueur retenu. Le [client web a été retiré](decommission-web.md) ; l’historique reste la référence de parité et les ressources utiles sont conservées dans le paquet commun. La livraison native n’éteint pas les environnements historiques. Le prologue s’arrête au Temple : pas de raccordement au Hall, pas de nouveau scénario ni d’activation du mode Infinity Way en construction.

## Contrats à préserver

- **Présentation.** Porteur seul quand c’est la règle de la scène, caméra V, cartes peintes, occlusion selon les appuis, ratios des figures et palette Nocturne. Bulles compactes au-dessus de l’objet ou du PNJ, uniquement pour une interaction présente ; activation équivalente à la souris ou au clavier. Dialogue au premier plan sur fond encre translucide, filet laiton, portrait lié à la réplique quand il existe, écriture progressive. Un premier appui révèle le texte ; l’appui suivant avance. Ne valider un état de quête qu’après le dialogue. Les rencontres des compagnons adoptent la [convention de mise en scène des conversations](gothique-des-veilles.md) : fondu, placement face à face ou en cercle et reprise en direct sur la même carte.
- **Scénario.** Écran titre, clairière (introduction, combat tutoriel et sortie Est), Camp, recrutement dans l’ordre réel, puis Temple. Ne pas inventer de passage vers le Hall. Les laboratoires restent hors parcours normal. L'introduction et les mises en scène de transition se jouent dans le moteur avec les ressources actives ; les enregistrements de validation ne sont jamais embarqués comme ressources vidéo.
- **Autorité.** Référencer les bibliothèques domaine existantes ; les scènes Godot affichent leurs décisions sans seconde formule de dégâts. La géométrie Hall/Palier est embarquée directement depuis les JSON contractuels et chargée avec le parseur utilisé par le moteur.
- **Combat.** Reprendre les vrais combattants, raretés, rangs et légalité du ciblage, ordre de jeu, talents, effets, gardes, scripts et récompenses. Conserver les cinématiques et le moment de leurs dialogues.
- **Sauvegardes.** Les [archives natives](sauvegardes-natives.md) séparent l’auto des enregistrements manuels libres (Menu → Sauvegarder ou F5 en exploration sûre). L’ancienne sauvegarde locale est copiée sans modifier l’original ; le format reste versionné et validé, les écritures atomiques et la copie précédente indépendante. Aucun import de données Web ni recréation de récompenses.
- **Parcours non joignables.** Ne pas réactiver le Comptoir ni d’autres événements inactifs au motif qu’une définition existe. Les dossiers de combat, Carnet/Atlas, états du Palais et interactions Hall/Palier restent dans le périmètre de parité là où réellement accessibles.

### Passages du prologue

Les seuils autorisés déclenchent leur traversée par marche souris/clavier, dans un rayon local de 58 unités lorsque la ligne de sol au seuil est réellement franchissable. Le seuil des Lentilles demeure la bande du bas de l'escalier. Les portes scénarisées et l'éboulement ne sont pas contournables. Le joueur peut cliquer le passage pour le rejoindre, mais aucun choix de confirmation n'est requis. La scène sortante est suspendue pendant la courte marche scénarisée du Porteur seul. Les appuis suivent le masque existant ; les scènes narratives d'arrivée ne sont pas rejouées lors d'un retour. Une marche d'arrivée non narrative finit à l'ancre prévue et rend le contrôle après relâchement d'une direction éventuellement maintenue. Ni le compteur de rencontres, ni les Arts, ni le contenu de la sauvegarde ne sont modifiés par ces quelques pas scénarisés.

Le voile de chargement nomme la pièce et est dessiné avant le chargement. Le PackedScene et les textures dynamiques identifiées dans sa définition sont préparés par ResourceLoader en tâche de fond ; le cache est retenu jusqu'à l'instanciation seulement. L'affichage indique également le chargement pendant le travail synchrone restant de la scène, sans garantir une transition instantanée. Un contrôle -- --passage-visual-smoke exerce le chargement réel, la marche du Porteur seul et la reprise clavier, à distinguer des tests de parcours synchrones.

## Périmètre et validation

| Partie | Portage natif et preuve attendue |
|---|---|
| Prologue | Parcours Titre → Clairière → Camp → Temple → menu ; atrium en 16 groupes, passage déjà ouvert et stèle facultative, retour sans run serveur. Scènes et parcours couverts par des tests automatisés du moteur. |
| Windows | ZIP autonome. Le contrôle CI prévu lance l’exécutable exporté sans le navigateur ; l’affichage et les contrôles doivent être validés en plus sur un PC cible. |
| Palais | Hall et Palier conservés en laboratoires de géométrie, sans raccordement au prologue et sans prétendre livrer leurs événements ou leurs combats. |
| Combat | La [scène de profil](../../apps/game-desktop/COMBAT-TRAINING.md) utilise les gestionnaires C# et la projection historique. Le loup et les entraînements fonctionnent en mémoire. Les cinématiques spécifiques et la progression du Palais restent à raccorder. |
| Écrans | Fenêtres et bulles du prologue ; ne pas assimiler le carnet du prologue à une reprise complète de l’inventaire, des talents, de l’Atlas et de l’historique. |
| Sauvegardes | Les reprises du prologue et d’un entraînement doivent être vérifiées séparément. Les comptes, reçus et anciennes traversées web ne sont pas importés par le seul changement de lanceur. |

## Projet natif

Le projet sous apps/game-desktop utilise Godot 4.8 .NET, SDK .NET 10 et le moteur de rendu Compatibility. Les domaines GameEngine et Player sont des références projet, pas des copies. Le projet n’a plus de dépendance au client web ; il ne lance ni Node ni navigateur. Les ressources d’origine sont disponibles dans [palace-content](../../packages/palace-content).

Depuis apps/game-desktop, importer le projet en mode headless, compiler InfiniteWay.csproj puis lancer les tests avec le moteur :

    godot --headless --editor --import --path .
    dotnet build InfiniteWay.csproj
    godot --headless --path . -- --title-smoke
    godot --headless --path . -- --camp-smoke
    godot --headless --path . res://TempleScene.tscn -- --temple-smoke
    godot --headless --path . -- --palace-smoke
    godot --headless --path . -- --training-smoke
    godot --headless --path . -- --prologue-smoke

Le préréglage Windows Desktop exporte le jeu avec les fichiers EXE, PCK et le dossier du runtime .NET. Les ateliers temporaires --hall-paint et --palier-paint vérifient le rendu de référence et la navigation par masque ; pas de combat ni de progression d’une traversée dans ces deux ateliers. L’atelier isolé --training exerce les commandes du vrai moteur tactique sans déclencher le parcours scénarisé.

La [livraison Windows](verification-et-livraison.md) produit un ZIP de la révision testée et un SHA-256 dans Actions, sans publier un site ou une release publique.

## Combat unique

La référence validée est [SideBattle et TacticalCombat](combat-natif.md). Les ateliers, le duel de la clairière et les futurs combats de campagne passent exclusivement par cette scène et le domaine C#. Aucune seconde scène de combat jouable ni renderer de secours. Les transports de campagne conservent leurs responsabilités de persistance ; le Palais reste non raccordé au récit.

### Camp : déplacement parmi les habitants et animation de marche

La séparation des personnages est locale aux déplacements libres du Porteur : le sol peint garde son masque d'origine et les personnages présents ajoutent des empreintes elliptiques discrètes (20 × 13 unités), indépendantes des cercles d'interaction de 64 unités. Le clavier utilise le déplacement balayé et la déflexion existants ; le chemin souris valide ses segments avec les mêmes empreintes. Silas suspend sa patrouille s'il risque de pénétrer dans l'appui du Porteur. Les anciennes reprises déjà superposées permettent de reculer hors de l'appui. Les placements narratifs, chemins d'arrivée et cercles de conversation conservent leurs marques d'origine et ne redeviennent pas des obstacles pendant la mise en scène.

Anselme et Silas utilisent chacun une planche 2D dédiée de cinq directions et huit échantillons de marche (quatre dessins distincts par direction), sélectionnés selon la distance et l'orientation réelles. Appuis à 140/138 px, cellule 160 × 148, échelle mondiale d'origine et tri de profondeur conservés. Les personnages immobiles conservent leurs planches d'origine ; aucune pose de marche n'est synthétisée en étirant ou faisant pivoter la figure. `CampMobileCharsets.Verify` vérifie les véritables pixels, cellules, appuis et diversité de poses ; `CampPeopleMovement.VerifyPersonSeparation` ajoute les contrôles de clavier, chemin, interaction et reprise dans `--camp-smoke`. La conformité visuelle en mouvement reste à contrôler avec le vrai moteur graphique.

## Fenêtre Horizon (2 janvier 2027, branche candidate)

L’affichage démarre en fenêtre maximisée par le système, dans la zone de travail disponible (la barre des tâches reste accessible). Le mode plein écran est sélectionnable dans Paramètres → Affichage et confort, ou par F11 pendant le jeu ; le choix est persistant et indépendant des sauvegardes. Le retour au mode fenêtré est maximisé. La fenêtre restaurée a une taille de référence de 1600 × 900 plutôt qu’un plein 1920 × 1080 auquel s’ajouterait la décoration Windows. Le canevas logique et le ratio 16:9 restent inchangés ; Godot adapte son échelle à la surface disponible, et le plein écran utilise la résolution du moniteur. `HORIZON_DISPLAY_MODE_OK` contrôle les réglages natifs et leur persistance ; la couverture réelle de la barre des tâches sur le poste joueur nécessite encore la recette Windows graphique.
