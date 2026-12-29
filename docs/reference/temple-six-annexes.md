# Six annexes du temple — structure uniquement
Les six cartes d'architecture peintes et leurs décors physiques sont indépendants des événements et du scénario principal. Les nouvelles pièces s'insèrent dans les arches existantes ; les portes de retour rejoignent les mêmes seuils, en dehors du rayon de franchissement. Aucun objet ramassable, monstre, PNJ, événement, découverte, récompense ou XP n'est attribué par ces annexes.

| ID stable | Salle | Parent | Seuil parent | Arrivée retour |
|---|---|---|---|---|
| annexe-bibliotheque | Bibliothèque du temple | gallery | 400,496 | 400,672 |
| annexe-quartiers | Quartiers des prêtresses | gallery | 624,496 | 640,640 |
| annexe-culte | Sanctuaire ancien | temple | 2040,576 | 2040,696 |
| annexe-atelier | Atelier des sceaux | lentilles | 800,544 | 800,664 |
| annexe-reserves | Réserves souterraines | lentilles | 1432,456 | 1488,608 |
| annexe-chambre-cachee | Chambre retirée | folie | 1416,440 | 1456,576 |

Chaque carte utilise le contrat de rendu existant `TempleAtriumScenery` : 16 groupes effectivement matérialisés, sol et architecture adjacents, pièces modulaires ancrées au pied, collision de l'appui et profondeur par Y, occlusion polygonale du pilier peint dans l'atelier. Décors à taille humaine ; avant-plan indépendant et mouvement réduit respecté. La chambre retirée réutilise la lumière mobile de la Folie (six particules bleues, lanterne, contact doux, sans ombres projetées dures), et ne porte aucun repère de passage dans la Folie. À l'étage, l'apprentissage des Arts et le récit restent inchangés ; les accès du sous-sol sont possibles après la présentation des Arts. Les salles gardent la bande sonore du prologue.

Les cartes sont dans `apps/game-desktop/assets/temple/annexes` : une plaque WebP par pièce, JSON de géométrie, zones de collision et props, avec ouvertures peintes en composition runtime sur les cartes parentes. Les six scènes Godot sont distinctes et réutilisent `TempleAnnex.cs`. Le registre `TempleAnnexLinks` fixe les ID, layouts 8–13, points d'entrée et rappel ; le jeu conserve les sauvegardes historiques, dispositions 0–7. Reprise avec Carnet, Arts, sauvegarde manuelle et automatique, commandes clavier/souris, animation de passage et chargement préchauffé communs.

## Prochain remplissage
- Tous les éléments existants sont décoratifs. Ne pas traiter les caisses/reliefs comme du butin sans événement explicitement authoré.
- Utiliser des ancres distinctes des seuils, des empreintes solides et des points d'arrivée. La large zone centrale reste disponible pour la conception.
- Aucun script de boss ou de récompense spécifique n'a été défini, y compris dans la chambre retirée.

## Vérification
`godot --headless --path apps/game-desktop res://TempleAnnexProof.tscn -- --annex-flow-smoke`
Contrôle six véritables parcours parent → annexe → rechargement de la position sauvegardée → parent, mouvement clavier et chemin natif, collision, profondeur, 16 groupes et inventaire intact. Exécuter également `--reduced-motion`. Le test est intégré dans verify-native.ps1. Les anciens flux du vestibule, galerie, Lentilles, Folie et Salamandre ont également été exercés. Exécutable Windows et capture graphique native restent à vérifier séparément.

## Référence artistique
Plaques générées individuellement avec ImageGen à partir des peintures de référence existantes : même perspective orthographique oblique, pierre mauve/ocre, aquarelle clair-obscur, grain peint, architecture haute et sol libre raccordé au bord inférieur. Décors muraux spécifiques : étagères de la bibliothèque, niches des lits, frise du sanctuaire, niches de gravure et lampes de l'atelier, rayonnages des réserves, niches et bioluminescence de la chambre retirée. Le mobilier modulaire et les lumières restent séparés de la plaque.
