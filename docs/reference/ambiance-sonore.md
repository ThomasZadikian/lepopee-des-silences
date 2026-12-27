# Bruitages et ambiance d’exploration

La banque audio est originale et générée localement par synthèse procédurale (aucun échantillon ni morceau musical externe) : [script reproductible](../../apps/game-desktop/scripts/generate-soundscape.py), [ressources](../../apps/game-desktop/assets/audio/). Le thème de l’écran titre n’est pas modifié.

## Convention commune

- **Matière du sol** : une matière par zone de sol navigable, attachée à la peinture en coordonnées de carte, indépendante du calque de profondeur, de la caméra et de la couleur du pixel. La matière par défaut couvre la carte ; les polygones de surface normalisés la remplacent localement (dernier polygone prioritaire). Le masque de collision reste l’autorité du déplacement. Les ponts des Canaux et les pierres de traversée de la Faille reprennent directement les définitions de leur géométrie.
- **Banque réutilisable** : terre, herbe/feuilles, gravier, pierre, pierre humide, bois, quatre variantes chacune. Le pas est sélectionné à la véritable position du pied ; la cadence dépend de la distance parcourue, pas du nombre de frames ni des touches pressées. Une immobilité ou une téléportation n’émet pas de pas. L’échantillon suivant et sa hauteur varient légèrement. Le bois est disponible pour les futurs sols en bois ; aucune plate-forme fictive n’est ajoutée.
- **Sources d’ambiance** : fond stéréo léger, sources ponctuelles et linéaires mono positionnées dans la carte (le long des cours d'eau, près des projecteurs et de la sortie du corridor). L’auditeur suit le Porteur sans dépendre de la vue. La distance et la direction modulent les sons. Le feu possède une boucle prête à être employée lorsqu'un feu est réellement allumé ; pas de crépitement dans un foyer éteint.
- **Mixage** : bus distincts Foley, FoleyGrotte (réverbération discrète) et Ambiance ; chargement et arrêt liés à la vie de la scène, fondu d’entrée. Les boucles WAV sont importées par Godot, les sources sont synthétiques et non enregistrées. Les volumes sont des valeurs initiales de direction sonore, à confirmer à l’écoute en jeu. `InfiniteWay.exe -- --mute-sfx` permet un lancement sans cette couche pour les diagnostics.
- **Événements** : les prises d’objet confirmées par l’inventaire, les Arts effectivement déclenchés, la bénédiction, la végétation, la salamandre entrant dans l’eau, le loup, l’éboulement et l’ouverture de la porte utilisent les mêmes effets génériques. Les combats du prologue réutilisent les effets de contact et d’invocation sur le replay réel ; pas de changement des règles du moteur.

## Ajouter une carte

1. Déclarer son profil dans [soundscapes.json](../../apps/game-desktop/assets/audio/soundscapes.json) : étendue, matériau par défaut, pas de marche en unités de carte, intérieur/extérieur, fond, polygones supplémentaires éventuels et sources locales. Le placement des matières se valide en regardant le décor peint et ses zones réellement accessibles.
2. Appeler `ExplorationSoundscape.Attach(this, "clé-de-carte", () => pied)` dans la scène. Toutes les sources locales emploient ces mêmes unités et suivent le pied réel, pas une position de caméra.
3. Déclencher `ExplorationSoundscape.Cue(this, "pickup")` (ou un autre effet) après la validation de l'événement ; ne pas l'émettre à chaque frame ni sur un simple survol.
4. Tester les variantes et la matière à chaque seuil pertinent, l’arrêt, le changement de carte, et les transitions entre matières via le parcours réel. Le contrôle `EXPLORATION_SOUND_BANK_OK` vérifie les ressources importées dans le moteur, les profils et les appuis de traversée, ainsi que l’absence de pas au repos ou lors d’un saut de position.

Les réglages d’ambiances ne modifient ni les collisions, ni les sauvegardes, ni la fréquence des combats. Ils ne constituent pas une validation finale de qualité acoustique sur un casque ou des enceintes physiques.
