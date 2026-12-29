# Affinités élémentaires — contrat v2

## Joueur

| Élément | Code stable | Signe |
|---|---|---|
| Neutre | neutral | · |
| Feu | fire | ▲ |
| Eau | water | ◉ |
| Glace | ice | ❄ |
| Foudre | lightning | ϟ |
| Terre | earth | ◆ |
| Vent | wind | ≈ |
| Lumière | light | ✦ |
| Ténèbres | darkness | ● |

L'élément et la catégorie d'un sort (physique / magique) sont indépendants. Les valeurs de puissance
fournies par Thomas restent des **puissances de base**, avant attaque, défense, affinité et critique.
Les attaques normales, y compris celle magique de Hizumi et celle physique d'Ourson, restent neutres
et peuvent être critiques. La guérison et les effets périodiques gardent leurs propres règles
(critique, durée, protections) ; le Poison reste neutre, 7 % des PV max sur cinq tours.
Les sorts de soin n'appliquent pas de multiplicateur de faiblesse à la cible soignée.

En l'absence de règle explicite, ×1. Faiblesse ×1,5, résistance ×0,75.
Pas d'immunité inhérente à un élément. Les talents qui rendent une cible temporairement
intouchable (Disparition du Veilleur, Tunnel du Lithophage) conservent leurs règles propres.
Les effets ciblés de protection, la garde, les esquives et les coups ratés ne sont pas des immunités élémentaires.

## Bestiaire actuel, source unique des profils

| Espèce | Élément descriptif | Faiblesses | Résistances |
|---|---|---|---|
| Loup blessé | Neutre | Feu | Aucune |
| Porcelaire | Terre | Foudre | Terre |
| Mue | Neutre | Feu | Vent |
| Lithophage | Terre | Eau, Glace | Terre |
| Veilleur du prologue | Ténèbres | Lumière | Ténèbres |
| Particule | Lumière | Foudre | Lumière |
| Salamandre géante | Feu | Eau, Glace | Feu |
| Guette-vase | Eau | Foudre, Glace | Eau |
| L'Œil | Ténèbres | Aucune déterminée | Aucune déterminée |

Les héros sont neutres par défaut. Les raretés, niveaux et variantes ne modifient pas les profils.
L'identité ne détermine pas automatiquement les affinités : pas de cercle global imposé.
Les créatures de décor qui n'ont pas encore de combat ne reçoivent pas de statistiques arbitraires.

## Techniques actuelles

Perce-nuit, gerbe de flamme et aura brûlante : Feu. Jet de porcelaine, jet de pierre et surgissement :
Terre (physique). Filaments/Fils de la Mue, analyse offensive de Satyr et attaques d'Ourson : Neutre.
Compassion offensive, Pitié et Jugement : Lumière. Regard infini : Ténèbres (effet scénarisé,
ne devient pas un dégât). Arts, soins et autres actions utilitaires : leur fonctionnement ne dépend
pas des résistances. Altération ajoute une faiblesse temporaire choisie tout en neutralisant les
techniques de la cible pendant les trois tours existants, sans effacer le profil de l'espèce.
L'attaque neutre de soutien de Satyr conserve son bonus spécifique de +50 % sans le présenter comme
une affinité élémentaire.

## Intégration et compatibilité

- `ElementalCombatRules` contient la liste active, les profils d'espèce par clé stable et la classification
  des techniques existantes par identifiant. Une nouvelle technique peut déclarer directement son
  élément actif. L'ancien code d'une technique n'est jamais réinterprété par position dans un enum.
- La version de matrice `elemental-affinity-2.0.0` est utilisée par les véritables combats Godot,
  les aperçus et l'atelier ; elle contient 81 paires neutres, les exceptions appartenant au bestiaire.
  Le moteur de calcul partagé, le DTO et les prévisions résolvent le même profil.
- Les sept codes émotionnels d'origine ne font plus partie du vocabulaire affiché ou sélectionnable
  dans les nouveaux combats. Les champs et ordinaux historiques subsistent pour lire les données
  des anciennes versions du Palais/Hall jusqu'à leur décommissionnement demandé ultérieurement.
  Les anciens contenus narratifs ne sont pas renommés. Les techniques héritées sans équivalent
  physique/élémentaire explicite ont une affinité neutre dans la campagne v2.
- Les anciennes sauvegardes natives d'un combat issu du prologue, de la clairière ou de l'atelier
  remplacent uniquement la matrice lors du chargement. Les identifiants, ressources, XP, équipements,
  adversaires et état du tour restent identiques. Les anciennes archives serveur conservent leur
  matrice versionnée à des fins de relecture, sans devenir la règle de la nouvelle campagne.
- Les équipements actuels de la jungle et du prologue ne portent aucun ancien bonus de registre ;
  leurs statistiques et effets restent inchangés. Les effets de l'ancien Palais demeurent lisibles dans
  les archives et seront réévalués lors de sa reconstruction ; pas de conversion arbitraire de l'ancien
  bonus Mémoire/Silence en un élément sans rapport. Le Grain du chœur historique conserve son
  comportement de coût pour les techniques Ténèbres en v2.
- L'analyse révèle les éléments/affinités dans la fiche d'un adversaire connu, sans changer l'Art Analyse
  permanent. Les impacts affichent Faiblesse élémentaire/Résistance élémentaire (distinctes de l’état de boss Faiblesse) ; les protections temporaires sont affichées
  comme Intouchable, pas comme une immunité élémentaire.
