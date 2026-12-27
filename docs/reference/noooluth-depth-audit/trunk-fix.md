# Correction ciblée des arbres rigides
Patch isolé trunk-contact.patch (14 fichiers) sur d5234da, sans modification du dépôt principal. Les douze manifestes physiques Racines 2 (3), Racines 3 (3), Voûte vivante (6) sont modifiés.

## Géométrie
Le sprite alpha forest-fern-tree.webp fait 280×283. Son pied actuel (bas de texture) est sous les feuilles et environ 20–27 px en avant du contact réel du tronc. La base rigide a été repérée à l'inspection de l'alpha coloré : polygone local texture (105,238), (114,225), (143,222), (160,236), (160,249), (140,252), (116,250). Au pied, les racines basses et feuilles restent libres; pas de rayon arbitraire, aucune obstruction sur le sol inférieur. Le vrai contact de profondeur correspond au pixel (135,247), converti en coordonnées locales selon l'échelle de chaque prop. La texture n'est ni déplacée ni agrandie. Les ombres de contact utilisent la même nouvelle ancre. Les props non modifiés utilisent exactement leur pied historique.
- Racines 2 : ancre (2250.43,205.29) contre pied texture (2254,231).
- Racines 3 : ancre (2519.75,200.5) contre pied texture (2523.5,227.5).
- Voûte vivante : ancre (1810.05,230.79) contre pied texture (1813,252); l'essentiel du tronc est déjà en dehors du sol haut, le polygone garantit le contact en bordure, les feuilles sur terrain restent praticables.
Preuves de l'inspection : tree.png et roots-2-calm-trunk.png, roots-3-calm-trunk.png, living-vault-calm-trunk.png (vert = bord upper, rouge = empreinte solide, bleu = ancien pied).
Le squelette du Bassin sec reste non corrigé. Sa silhouette est ajourée, plusieurs os recouvrent des portions de peinture. Il exige un véritable détourage rib par rib avec alpha, pas une découpe rectangulaire ou l'invention d'un contour approximatif.

## Tests
Build .NET isolé : 0 erreur. git apply --check du patch : OK. Contrôles natifs des trois arbres dans les six états, 18/18 : ancre bloquée upper, pied des frondes accessible upper et pas d'obstacle ground à l'ancre. NOOOLUTH_FLOOD_DECK_OK. Les preuves sont indépendantes de la correction capitale en cours (world.json d5234da restauré pour essai).
Voir trunk-regional-smoke.log pour le smoke régional complet.
