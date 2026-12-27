# Désenchevêtrement des plans — seconde passe
Après la demande du 26 décembre, traiter les défauts constatés sans reconstruire les peintures ni supprimer de chemins.

- Marais 1–3, Massif 2–3 et Canopée 4 : 23 silhouettes de bois et de pierre repérées sur leurs images et 65 coupes nouvelles dans 16 variantes physiques. Appuis historiques conservés. Les coupes suivent troncs, racines et roches, pas les rectangles de la plaque.
- Rouge 2 : 4 rochers individualisés par contour dessiné sur la plate réelle; contact corrigé sur le rocher moussu au lieu du pavé plat. Rouge 3 / 4 : deux groupes de rochers et plantes détourés ; empreinte basse séparée de la silhouette. Sept variantes physiques, six cas dans chaque climat.
- Bassin sec : les os du grand squelette sont désormais détourés séparément (30 coupes). Les interstices majeurs et cavités du crâne ne sont pas remplis. L'empreinte au sol et deux tracés locaux ont été ajustés. L'emplacement et les pigments du squelette n'ont pas changé.
- Accessoires rigides : ancrage et rayon de collision des fossiles et cycas au contact réel, deux empreintes individuelles pour les gros rochers alpha du bassin; les petites pierres plates restent décoratives. Le fossile de T3 était sur le tracé, il est désormais au bord de la voie. 45 ancrages d'arbres périphériques recalés sans élargir les collisions.
- Les portraits et atlas des habitants sont individualisés selon [le contrat des résidents](../noooluth-residents.md).

## Preuves natives
`--noooluth-regional-smoke` intègre 36 contrôles des rochers rouges, 24 paires d'appuis de part et d'autre d'une coupe des marais, massifs et Canopée 4, six contrôles des contacts d'accessoires rigides et les 18 contrôles de troncs déjà existants. Les positions d'essai retenues sont choisies par le moteur sur une surface réelle, et le contournement vérifié par son pathfinder sur la carte locale. Les 38 raccordements, 62 découvertes, six climats et 30 changements restent testés.
`--noooluth-painted-depth-capture` et `--noooluth-red-depth-capture` enregistrent les véritables images à chaque pose légale; les captures illustrent la même silhouette devant/derrière et la légère transparence prévue quand le personnage est masqué.
`--noooluth-basin-smoke` contrôle également les os du bassin, les interstices et le retour en zone, y compris les quatre masques nocturnes.

Le succès de ces preuves est un contrôle des corrections et des chemins existants, pas une certification pixel par pixel de chaque élément de chaque plaque. Les grandes couronnes historiques et végétaux souples restent les catégories où une nouvelle anomalie observée devra être traitée sur indication précise.
