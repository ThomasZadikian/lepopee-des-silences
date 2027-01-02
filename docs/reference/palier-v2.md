# Le Palier · direction artistique V2

> **Archive de l’ancien Palais.** Le contenu spécifique Hall/Palier de ce document est retiré de la campagne active. Les principes génériques réutilisables restent valides lorsqu’ils ne sont pas remplacés par la DA actuelle. Voir [le décommissionnement](../technical/decommission-palais.md).

> Référence de l’ancien client web. Les liens de code pointent vers son historique ; ces comportements ne sont pas tous portés dans Godot.

Le Palier est identifié par `room.palier`. Le jeu charge les textures retenues sous [assets/palier](https://github.com/ThomasZadikian/lepopee-des-silences/tree/85f0aa289290e8e826cecb720a42b0a007755c64/apps/game-client/src/assets/palier). La référence de production historique est le **lot de quatre archives** en V2 : `node verifier.cjs` renvoie « 235 fichiers vérifiés, 0 erreur(s) », y compris après `node build.cjs`. Le HTML du prototype, sa copie de Three.js, ses planches et les originaux ne sont pas inclus dans le client.

- **Exploration :** le [tableau peint du Palier](../../apps/game-desktop/assets/palace/palier-painted.webp) suit [la charte des pièces peintes](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles). Marbre sombre, bibliothèques et bureaux à gauche, salons et végétation à droite, pupitre et Tome au fond. Les groupes de mobilier restent asymétriques et dégagent l’axe central. Le pupitre et le Tome sont des éléments séparés ; la caméra conserve son angle en suivi et en vue d’ensemble (**V**).
- **Sorties :** Couloirs à gauche et Méditation à droite sont les destinations prévues. Dans la carte libre actuelle, le clic rejoint une position d’approche ; la porte dessinée ne déclare pas de passage actif. Le futur état des vantaux et l’accès décidé par le moteur restent distincts.
- **Combat :** conserver la version V2 harmonisée par ASTRA, intégrée sous `assets/palier/archives.webp` (1774 × 887), sans recadrage déformant. Le fichier `reserve/Couloirs/archives.webp` appartient à une autre pièce. Les HUD, cibles et rangs restent ceux du jeu. Le pupitre et le Tome ne doivent jamais apparaître dans une rencontre ordinaire.
- **Tome Ouvert :** c’est le livre qu’utilise Him’Lit dans le Hall. Le rendu associe le pupitre indépendant, les poses du livre, un feuillet et les effets d’encre. Les actions visuelles se synchronisent sur le moteur ; la boucle du prototype n’est pas une logique de combat.
- **Bestiaire :** le Porteur de Plateau réemploie le matériel du Hall ; les visuels dédiés du Copiste aveugle, de la Page inachevée et de l’Écho de politesse se chargent à partir de leurs clés de Catalogue, jamais d’un nom traduit ou d’un rang.


## Passage depuis le Hall et ancienne cinématique

La [conclusion du duel de Him’Lit](../sfd/125-himlit-au-seuil.md) et le passage de porte restent lus par le client. Après confirmation du déplacement côté moteur, le joueur rejoint directement le tableau peint du Palier. La reprise d’une sauvegarde déjà au Palier ouvre ce même tableau, sans film supplémentaire.

Le [film d’arrivée V2](https://github.com/ThomasZadikian/lepopee-des-silences/blob/0014fb9566075d6034e4b19cbb01e99317d62489/apps/game-client/src/assets/cinematics/palier-arrival-v2.mp4) et son plan fixe restent dans l’historique de production. Ils ne sont plus raccordés au jeu. Les [anciennes découpes du diorama](https://github.com/ThomasZadikian/lepopee-des-silences/tree/0014fb9566075d6034e4b19cbb01e99317d62489/apps/game-client/src/assets/palier) sont également historiques : ne pas les confondre avec `archives.webp`, les images du Tome, les portraits ou la géométrie spatiale encore utilisés.
