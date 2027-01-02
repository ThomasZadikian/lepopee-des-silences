# Mini-cartes peintes du prologue

Les seize planches sont des miniatures des décors aquarellés originaux aux coordonnées du monde, sans PNJ, butin, marqueur de quête, lumière horaire ou animation. Elles ne sont ni des cartes de collision ni des captures d'écran.

`HorizonLocalRadar` garde le masque réel de navigation (y compris les obstacles dynamiques) et projette une fenêtre locale de la peinture sous la boussole commune à la cartographie de No'Ooluth. La miniature est toujours orientée au nord. L'interface et ses changements de côté utilisent `HorizonExplorationLayout`.

Après une retouche des décors ou des dimensions d'une pièce, régénérer les planches depuis les fichiers JSON et les peintures originales : `python scripts/art/generate-prologue-minimaps.py`. Le script nécessite Pillow. Ne pas déplacer manuellement un repère de quête dans une planche : ces repères relèvent des systèmes de quête/exploration.
