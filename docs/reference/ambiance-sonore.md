# Bruitages et ambiance d’exploration

La banque audio est originale et générée localement par synthèse procédurale (aucun échantillon ni morceau musical externe) : [script reproductible](../../apps/game-desktop/scripts/generate-soundscape.py), [ressources](../../apps/game-desktop/assets/audio/). Le thème de l’écran titre n’est pas modifié.

## Convention commune

- **Matière du sol** : une matière par zone de sol navigable, attachée à la peinture en coordonnées de carte, indépendante du calque de profondeur, de la caméra et de la couleur du pixel. La matière par défaut couvre la carte ; les polygones de surface normalisés la remplacent localement (dernier polygone prioritaire). Le masque de collision reste l’autorité du déplacement. Les ponts des Canaux et les pierres de traversée de la Faille reprennent directement les définitions de leur géométrie.
- **Banque réutilisable** : terre, herbe/feuilles, gravier, pierre, pierre humide, bois, quatre variantes chacune. Le pas est sélectionné à la véritable position du pied ; la cadence dépend de la distance parcourue, pas du nombre de frames ni des touches pressées. Une immobilité ou une téléportation n’émet pas de pas. L’échantillon suivant et sa hauteur varient légèrement. Le bois est disponible pour les futurs sols en bois ; aucune plate-forme fictive n’est ajoutée.
- **Sources d’ambiance** : pas de fond de bruit continu. La passe de test du Camp a révélé un souffle désagréable provenant des boucles procédurales forestière, souterraine, d'eau, de vent et de magie (bandes de bruit aléatoire ajoutées à chaque échantillon). Ces fonds et émetteurs ont été désactivés dans les dix profils ; les ressources restent dans la banque pour un éventuel travail de remplacement. Seuls les sons d’événements et les pas subsistent à l'exploration. Le passage du colosse dispose de son propre son contextuel sur le canal Ambiances. Le moteur de sources locales reste disponible pour de futurs sons explicitement validés.
- **Mixage** : réglages persistants et indépendants pour le volume général, les musiques, les ambiances, les effets sonores et les bruits de pas (35 % par défaut, soit environ −9 dB supplémentaires). La réverbération intérieure transite par des bus distincts reliés à leur catégorie (FoleyGrotte → Foley et PasGrotte → Pas). Le thème du titre et le lecteur de campagne partagent le bus Musique ; les effets du monde utilisent Foley, sauf les événements environnementaux identifiés. Le menu Audio est accessible depuis la pause du prologue, et les paramètres complets depuis le titre et No’Ooluth. Les anciens fichiers de préférences conservent leur volume général et reçoivent les nouvelles valeurs par défaut. Les réglages prennent effet après validation et l’annulation ne les modifie pas. `InfiniteWay.exe -- --mute-sfx` permet un lancement sans la couche de bruitages du prologue pour les diagnostics.
- **Événements** : les prises d’objet confirmées par l’inventaire, les Arts effectivement déclenchés, la bénédiction, la végétation, la salamandre entrant dans l’eau, le loup, l’éboulement et l’ouverture de la porte utilisent les mêmes effets génériques. Les combats du prologue réutilisent les effets de contact et d’invocation sur le replay réel ; pas de changement des règles du moteur.

## Ajouter une carte

1. Déclarer son profil dans [soundscapes.json](../../apps/game-desktop/assets/audio/soundscapes.json) : étendue, matériau par défaut, pas de marche en unités de carte, intérieur/extérieur, polygones supplémentaires éventuels et sources locales explicitement validées (liste vide tant que les nouveaux sons d’ambiance ne sont pas validés). Le placement des matières se valide en regardant le décor peint et ses zones réellement accessibles.
2. Appeler `ExplorationSoundscape.Attach(this, "clé-de-carte", () => pied)` dans la scène. Toutes les sources locales emploient ces mêmes unités et suivent le pied réel, pas une position de caméra.
3. Déclencher `ExplorationSoundscape.Cue(this, "pickup")` (ou un autre effet) après la validation de l'événement ; ne pas l'émettre à chaque frame ni sur un simple survol.
4. Tester les variantes et la matière à chaque seuil pertinent, l’arrêt, le changement de carte, et les transitions entre matières via le parcours réel. Le contrôle `EXPLORATION_SOUND_BANK_OK` vérifie les ressources importées dans le moteur, les profils et les appuis de traversée, ainsi que l’absence de pas au repos ou lors d’un saut de position.

Les réglages d’ambiances ne modifient ni les collisions, ni les sauvegardes, ni la fréquence des combats. Ils ne constituent pas une validation finale de qualité acoustique sur un casque ou des enceintes physiques.

## Musiques validées du prologue et des combats

Décision de Thomas du 28 décembre 2026 : trois thèmes communs aux combats, un thème d'exploration propre à la première partie du prologue. Sources originales approuvées, converties en Ogg Vorbis stéréo :

| Morceau | Usage | Durée / boucle |
| --- | --- | --- |
| Dans la lumière des ombres — définitive | Clairière, camp, temple (vestibule, galerie, lentilles, Folie, grotte de la Salamandre y compris son épilogue) | 137,8 s, boucle ; retrait du silence final et fondu d'entrée de 45 ms |
| Au-delà de la peur | Tous les combats du lecteur SideBattle | 70,4 s, vraie boucle originale |
| Le triomphe des veilleurs — longue | Victoire confirmée | 60,8 s, lecture unique |
| Quand le monde se tait | Échec confirmé | 39,2 s, lecture unique |

`CampaignMusic` est un autoload Godot comportant un lecteur unique sur le bus Musique. Les volumes général et musique s’appliquent en cascade sans modifier individuellement les bruitages ni les ambiances. Le lecteur conserve l'avancement sonore entre les cartes du prologue, mémorise la position avant combat et la reprend au retour. La sortie de la grotte vers la Faille des fougères arrête le thème régional. Une reprise depuis le titre sélectionne le bon contexte de carte sans restaurer une position musicale issue d'une autre partie. Le thème du titre reste indépendant et inchangé musicalement, et utilise le même canal de volume Musique.

`SideBattle` informe le lecteur au début de la rencontre puis à l'arrivée du verdict moteur après le replay. `Completed` et `Failed` déclenchent une seule fois les thèmes respectifs dans les rencontres réelles ; la sélection du butin ne les relance pas. Échappée, prévisualisations et défaites scénarisées (Mina, Him'Lit) ne produisent pas de fanfare de victoire ou défaite. Le morceau courant s'arrête à la sortie du combat et la scène suivante décide de la reprise musicale. `CAMPAIGN_MUSIC_OK` contrôle les quatre ressources importées, les boucles, l'unicité de lecture, la reprise, la frontière de la grotte et les verdicts.
