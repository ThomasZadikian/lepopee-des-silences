# Infinite Way : exploration libre

**Notes du jalon exploration libre.** Le jalon de base est intégré à
`develop` ; le chapitre de nettoyage ci-dessous concerne `feature/prologue`.

## Le Hall et le Palier sans carte à nœuds

- Une nouvelle traversée démarre en exploration libre sur cette branche. Les
  anciennes parties à nœuds restent sauvegardées mais ne sont pas converties
  ni jouables sous ce nouveau mode. Les quatre héros retrouvent leur position
  à la reprise d’une traversée libre.
- Le Veilleur est facultatif. On peut l’observer, le contourner ou l’affronter
  et obtenir son butin normal. Le feu du Hall ne rend des PV et du mana
  qu’une seule fois, sans relever les héros K.O.
- Le chemin court passe par le registre et le poste : signer puis présenter
  le laissez-passer donne accès au duel de Him’Lit. Le combat ne démarre que
  sur confirmation à portée de la porte. Après la défaite prévue par
  l’histoire, la cinématique mène au Palier et le groupe récupère ses PV,
  sans gain de mana ni récompense de victoire. Une fois au Palier, le duel
  reste enregistré comme terminé et ne redevient pas disponible à la reprise.
- Le Palier conserve son décor. On peut marcher jusqu’au Tome ou aux portes
  et reprendre la même traversée sur place. Les portes du Palier ne sont pas
  encore des sorties actives.

- Le Plateau fêlé redevient accessible en parlant volontairement à la
  servante dans le Hall libre. Ses quatre choix sont conservés et la
  décision reste relisible. Les Éclats promis sont crédités au Palier,
  pas au moment du choix.

- Le butin du Veilleur laissé au sol parce que la besace est pleine
  reste récupérable. On peut le ramasser ou échanger un objet à portée.

- Le Hall contient de deux à cinq caches d’Éclats facultatives, aux mêmes
  endroits après reprise. Chaque cache rapporte 15 Éclats du Palais, sans
  prendre de place dans la besace.

- Les habitants et les décors liés à l’humeur du Palais sont de nouveau
  visibles dans le Hall et le Palier libres, y compris après reprise.
  Leur présence est décorative et ne bloque pas la marche.

- Le Hall et le Palier libres retrouvent les choix de l’Écho. Les repères
  s’examinent volontairement ; les décisions restent lisibles à la reprise
  et les récits qui se terminent au Palier rendent le souvenir habituel. En
  humeur de Deuil, l’Écho indique quand examiner un repère du Hall. En Fête,
  le choix du pli apparaît dès le retour du feu de camp, sans devoir examiner
  un autre repère.

- Le Comptoir du Hall se visite à nouveau depuis sa carriole. Consulter et
  repartir ne consomment rien. Le Reste de thé peut être acheté et un
  consommable éligible revendu, à raison d’un échange par salle. Après une
  coupure, la reprise confirme le même règlement sans doubler le débit
  ni remettre l’article deux fois.

## Encore en cours

Le défi alternatif du poste, les autres interactions avec les habitants, le
ramassage des autres objets et les activités du Palier ne font pas
partie de ce premier passage jouable.

## Accueil Nocturne IV

- L’écran titre reprend la façade originale de la cinématique d’arrivée au Palais et les lavis Nocturne IV. Le titre officiel s’affiche sans sous-titre. **Découvrir Le Palais** permet de reprendre une traversée spatiale existante ou d’ouvrir le prologue au Camp des fouilles. **Infinity Way** est visible mais en construction.
- Changer de menu n’altère aucune sauvegarde. Le Camp et le Temple n’ouvrent pas l’ancienne cinématique du Palais.
- **Noctis Memoria** accompagne l’accueil en boucle, à faible volume, avec un bouton pour la couper. Sa partition est rangée dans le dossier `Partition`.
- Les noms affichés des protagonistes deviennent **Hizumi Mastore**, **Satyr Rastre** et **Mina Rastre**. Le Porteur conserve le prénom choisi et porte le nom **Hisore**.

## Pièces peintes · branche d’amélioration de l’exploration

- Le Hall et le Palier reprennent la présentation du Camp des fouilles : un décor peint à angle fixe, un suivi de l’équipe et une vue d’ensemble accessible avec **V**.
- Ce format devient la [référence des nouvelles pièces](../reference/gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles). Le décor fixe reste peint ; les portes animées et autres éléments mobiles en sont séparés. La présentation ne change ni les conditions d’accès ni les fonds de combat.
- La profondeur des cartes peintes se lit mieux en déplacement : mobilier et pilier du Hall au premier plan, reflets froids sous l’arcade du Palier, feu et brume au Camp, rayon et jambages au Temple. Les calques lumineux ne dérivent pas en vue d’ensemble ou en mouvement réduit. Ni les chemins ni les interactions ne changent.
- En vue d’ensemble uniquement, les personnages et les habitants s’affinent vers le fond et reprennent une taille stable en suivi. Leurs pieds restent au même endroit et les décors continuent de masquer les silhouettes qui passent derrière.
- Le départ au Camp des fouilles se fait à l’aube. La lumière froide du ciel laisse place à des lueurs rosées sur la crête et près des ruines ; le feu de camp reste visible, sans changement de parcours.

### Camp des fouilles : un décor plus fluide

- Les tentes, les mâts et le mobilier restent ancrés au sol : ils ne s’étirent plus quand le Porteur se déplace. La forêt et les branches au premier plan conservent leur parallaxe, y compris en vue d’ensemble.
- Les teintes fixes du décor sont préparées dans les textures, sans filtre à recalculer en jeu. Le feu et les halos restent animés. La toile ne s’éclaircit pour laisser voir le Porteur que lorsqu’il se trouve à proximité et derrière elle.
- Les 16 couches et les 187 éléments indépendants sont conservés, ainsi que les passages devant ou derrière le décor, les collisions et les interactions.

- Les ombres du mobilier sont regroupées sur une seule image mise en cache. En suivi, le jeu ne dessine pas les objets fixes suffisamment loin du cadre ; ils réapparaissent avant d’entrer à l’écran. Le voile atmosphérique conserve son aspect et ses mouvements, mais son mélange avec le décor ne couvre plus toute la carte.

- Les fenêtres de discussion du Camp et du Temple sont plus larges et moins hautes. Les répliques courtes ne réservent plus trois lignes, et le dialogue d’Anselme se place au centre comme les autres. Le fond laisse davantage voir le décor. Le texte reste lisible et les longues répliques gardent leur découpage en trois lignes par page. Les dialogues de combat ne changent pas.

- Le bouton **Menu** remplace la commande de caméra dans le Camp et le Temple. Il permet de reprendre la scène ou de revenir au menu des traversées. La touche **V** reste disponible et révèle toujours les cristaux du Camp en vue rapprochée.

- L’arrivée au Camp affiche un voile de chargement le temps de préparer les décors et les sprites en mémoire. La carte et ses commandes deviennent accessibles ensuite, sans attente fixe. Une ressource manquante ou trop lente ne bloque pas la traversée. Cette préparation concerne l’entrée dans le Camp, pas les performances de la carte une fois affichée.

- Le **Carnet des explorateurs** est de nouveau accessible à l’accueil, au Camp et dans le Temple. Il ouvre les fiches d’équipe et les statistiques du profil sans quitter ni réinitialiser le prologue. Le bouton **Menu** reste séparé.

- Le Camp accueille quinze accessoires peints supplémentaires : balisage en bois et chanvre de part et d’autre des marches du Temple, matériel de fouille et objets de vie sous les tentes. Le balisage est décoratif : le chemin, les interactions et les conditions d’entrée du Temple ne changent pas. Le tamis est posé près du carré de fouille, avec une ombre au pied du meuble.


## Nettoyage technique · prologue

- Retrait des anciens médias non raccordés : ouverture du Palais, ancien lecteur d’arrivée au Palier, décor historique du Palier et ressources des Horizons v1. Les originaux restent dans l’historique Git. Le Palier peint, le Tome, les deux cinématiques de Him’Lit, le franchissement, le feu de camp et le ramassage restent branchés.
- Suppression des panneaux d’événement, de combat et de gestion de traversée remplacés, de leurs anciennes commandes client et des tests propres aux écrans retirés. Les tests de transition, de sauvegarde et de compatibilité actifs sont conservés.
- Retrait du mini-combat d’origine et des types auxiliaires sans consommateur. Pas de modification des règles tactiques, des migrations ou des sauvegardes. Le laboratoire du Hall, l’île des développeurs et les outils de production restent disponibles.
