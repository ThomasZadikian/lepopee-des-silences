# No’Ooluth · Appuis, hauteurs et choix d’itinéraire

Référence de départ `feature/introduction` à `9098f682`. Les identifiants des lieux, les 42 repères provisoires, les sprites, le récit, la vitesse, le cadrage et les sauvegardes restent compatibles. Conserver [les intentions de l’acte II](noooluth-reprise-astra.md). L’arrivée reste en accalmie avec le tutoriel de carte. L’objectif après l’enlèvement reste « Trouver un abri ».

## Ce que change la première passe

Les 34 raccords restent bidirectionnels et ouverts. Le nombre de cycles indépendants du graphe des plaques reste de quatre (34 − 31 + 1). Les sentiers internes ajoutent des alternatives locales. La prochaine évolution devrait modifier les décisions entre les lieux, particulièrement sur la longue boucle du nord.

| Climat comparé à l’accalmie | Plaques dont le sol change avant | Après | Lecture |
| --- | ---: | ---: | --- |
| Gel | 6 | 6 | D2 retrouve un sol continu de rive à rive autour de l’îlot. |
| Sécheresse | 6 | 6 | D1 et E1 perdent des fentes invisibles entre les polygones. |
| Orage | 5 | 6 | En A2 la terrasse basse est réellement noyée. Le belvédère demeure accessible. |
| Obscurité | 2 | 3 | F3 gagne une boucle au pied des corolles. |
| Transition | 4 | 5 | E2 gagne une traverse le long des graviers au reflux. |

Comptage par différence symétrique des unions de sols locaux, obstacles et rayons bloquants soustraits. Les étages, les liaisons et la couleur sont exclus. Un changement de surface ne garantit pas une nouvelle stratégie. Les variantes d’observation seules existent encore sur A3, F4, I2 et E3.

- Les masques locaux sont dans `apps/game-desktop/assets/noooluth-regional`. La géographie commune et les trajets de la capitale sont dans `assets/noooluth/world.json`. L’escalier est et le contournement ouest de la fontaine ont été recentrés sur le sol.
- Le champ `waterBlocksGround` vaut vrai uniquement pour une eau intégralement bloquante. Les gués restent décrits à la main. Le tablier marqué `deck` en I2 passe entre les deux hauteurs. Une découpe qui couvre le torse s’atténue en conservant la peinture du sol. Contrôler visuellement les raccords du torse sous l’arche et les bords de feuillage sur GPU.
- Pour chaque nouveau trajet temporaire, conserver un identifiant unique dans la plaque et ajouter ses points en coordonnées locales. Le registre produit le tracé fermé dans les autres phases. Une route fermée inconnue reste masquée. Tester ensuite la carte, la mini-carte et le retour depuis une archive.
- La recherche de chemin indexe les secteurs et les polygones. Les cellules intérieures de 32 unités ne mémorisent un résultat que si elles sont exemptes de bord. Toute frontière conserve le test polygonal de Godot. L’index ne contraint ni le pas ni les coordonnées du joueur.
- Le chargement de la liste de sauvegardes partage une vérification de disponibilité de la région. La sélection revalide le fichier. Les anciens pieds invalides cherchent un appui proche sur la plaque avant le recours à l’entrée. Un changement en jeu attend le départ de l’appui condamné.
- Les demandes de textures en cours passent au décor suivant. Une sortie consomme les demandes restantes. Mesurer le temps de sortie sur disque lent car la récupération finale peut attendre le chargeur.

## Reproduction dans Godot .NET 4.8

Compiler `apps/game-desktop/InfiniteWay.csproj` avec le SDK .NET 10 du dépôt et importer les ressources. Dans le dossier du client, lancer Godot .NET en mode sans affichage avec chaque option après `--`.

| Option | Vérification |
| --- | --- |
| `--noooluth-regional-smoke` | Six masques, 204 couples raccord/climat dans les deux sens, appuis des tracés annoncés tous les trois pixels au plus, échantillonnage de l’index face aux polygones, trois trajets temporaires aller-retour, 42 repères et étages. |
| Même exécution | Départ simulé sur une terrasse bientôt noyée, départ à pied vers la rive, puis les 30 couples ordonnés de climats sur un seul appui stable des crêtes via le préchargement. |
| `--noooluth-smoke` | Traversée continue des 31 plaques en accalmie et retour à l’entrée. |
| `--noooluth-cartography-smoke`, `--noooluth-resume-smoke`, `--noooluth-opening-smoke`, `--title-smoke` | Carte sur données de test, découverte, reprise avec inventaire, migration, enlèvement et archives locales de test. |
| `--noooluth-regional-route-smoke`, `--faille-flow-smoke` | Contournement au pied du massif et arrivée depuis le prologue. |

Les contrôles de terrain et du tri sont logiques. La comparaison de temps sur cette machine porte sur un parcours automatique du moteur en mode sans affichage. La preuve régionale initiale prenait environ 72 s, puis 18 à 20 s avec l’index, puis 28 s en incluant les bascules asynchrones et le contrôle étendu des routes. Ces exécutions ne mesurent ni les FPS ni la VRAM.

Pour la validation visuelle, utiliser `--noooluth-preview --developer --noooluth-at=marsh-2 --noooluth-regional=frost`. Essayer aussi `crags-2` en orage, `roots-2` aux deux étages, `red-3` de nuit et `massif-2` au reflux. Comparer les modes normal et `--reduced-motion`. Ne pas confondre l’ordre de F8 avec le calendrier du récit.

## Proposition de carte à valider

Conserver la distance entre l’arrivée et l’abri. Après l’enlèvement, ouvrir un premier choix visuel entre une berge humide et une saillie sèche. Sur le trajet direct, viser une décision dès 15 à 25 s et un abri en moins de 90 s, à mesurer en playtest. Le premier retour doit permettre de reconnaître une racine ou une ligne de crue avant d’ouvrir la carte.

Tester d’abord une seule extension. Utiliser une nouvelle plaque ou redécouper le relief concerné après avoir vérifié les raccords. Les coordonnées indiquent l’origine d’une emprise possible dans le plan actuel, sans autoriser la marche dans les reliefs existants.

| Priorité | Emprise proposée | Ce que le joueur peut décider | Repli |
| --- | --- | --- | --- |
| 1 · Bassin suspendu | (2600, 5920), T1 vers T4 | Au gel, couper en diagonale sur le lac. En accalmie, observer la rive opposée depuis une corniche. En crue, suivre les racines hautes vers D1. | Corniche permanente vers T1, itinéraire existant par D1. |
| 2 · Lit des ammonites | (2600, 2960), D2 vers T3 | En sécheresse, remonter l’affluent. Au reflux, atteindre seulement la première terrasse et voir la suite. | Voie haute par D3, sorties de berge de part et d’autre du lit. |
| 3 · Voûte vivante | (10400, 5920), T8 vers T9 | Dans le noir, traverser les frondes repliées sous le massif. En crue, remonter vers E3. | Vire stable vers T8. Aucun accès au sommet ni au Palais. |

Avant toute ouverture, calculer les composantes reliées à une sortie permanente sur les deux hauteurs. Un pied sec peut rester sur une île isolée. Interdire la validation de la nouvelle phase dans ce cas, conserver le retour par le trajet courant et retester en mouvement. Éprouver les 30 bascules depuis chaque accès, îlot, rampe et zone inondable, avec sauvegarde et reprise intermédiaires. Le contrôle actuel du seul appui ne suffit pas pour ces extensions.

L’anticipation se lit d’abord dans le comportement de la faune et les signes physiques. Les habitants introduiront leurs prévisions glissantes à sept jours et l’action locale limitée de leurs machines. Le calendrier, le repos, la survie, les rencontres et les récompenses restent à concevoir avec Thomas.
