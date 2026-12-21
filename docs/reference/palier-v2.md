# Le Palier · direction artistique V2

Le Palier est identifié par `room.palier`. Le jeu charge les textures retenues sous [assets/palier](../../apps/game-client/src/assets/palier). La référence de production historique est le **lot de quatre archives** en V2 : `node verifier.cjs` renvoie « 235 fichiers vérifiés, 0 erreur(s) », y compris après `node build.cjs`. Le HTML du prototype, sa copie de Three.js, ses planches et les originaux ne sont pas inclus dans le client.

- **Exploration :** le [tableau peint du Palier](../../apps/game-client/src/assets/palace-maps/palier-painted.webp) suit [la charte des pièces peintes](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles). Marbre sombre, bibliothèques et bureaux à gauche, salons et végétation à droite, pupitre et Tome au fond. Les groupes de mobilier restent asymétriques et dégagent l’axe central. Le pupitre et le Tome sont des éléments séparés ; la caméra conserve son angle en suivi et en vue d’ensemble (**V**).
- **Sorties :** Couloirs à gauche et Méditation à droite sont les destinations prévues. Dans la carte libre actuelle, le clic rejoint une position d’approche ; la porte dessinée ne déclare pas de passage actif. Le futur état des vantaux et l’accès décidé par le moteur restent distincts.
- **Combat :** conserver la version V2 harmonisée par ASTRA, intégrée sous `assets/palier/archives.webp` (1774 × 887), sans recadrage déformant. Le fichier `reserve/Couloirs/archives.webp` appartient à une autre pièce. Les HUD, cibles et rangs restent ceux du jeu. Le pupitre et le Tome ne doivent jamais apparaître dans une rencontre ordinaire.
- **Tome Ouvert :** c’est le livre qu’utilise Him’Lit dans le Hall. Le rendu associe le pupitre indépendant, les poses du livre, un feuillet et les effets d’encre. Les actions visuelles se synchronisent sur le moteur ; la boucle du prototype n’est pas une logique de combat.
- **Bestiaire :** le Porteur de Plateau réemploie le matériel du Hall ; les visuels dédiés du Copiste aveugle, de la Page inachevée et de l’Écho de politesse se chargent à partir de leurs clés de Catalogue, jamais d’un nom traduit ou d’un rang.


## Cinématique d’arrivée

Une **mini-cinématique** est une scène jouée dans le moteur du jeu. L’arrivée au Palier est désormais une **cinématique** montée, distincte de la carte d’exploration. Elle utilise le film V2 depuis l’intérieur des archives (13,8 s, 1080p60) : le Tome est déjà ouvert, l’encre s’ajoute à la page sans la tourner, puis la caméra revient vers l’équipe. Il n’y a ni narration superposée ni dialogue gravé dans la vidéo.

Après une transition confirmée par le moteur vers le Palier, le passage de porte précède la cinématique. La vidéo est servie par le client avec une URL d’asset versionnée. En mouvements réduits ou si le média n’est pas lisible, le joueur voit un plan fixe du Tome et le bouton **Continuer** ; la carte d’exploration n’est pas lancée en parallèle. Lorsqu’on reprend une sauvegarde déjà dans le Palier, la scène ne se rejoue pas. La lueur verte représente la vitalité restaurée côté moteur au premier passage depuis le Hall, sans gain de mana ; elle ne déclenche aucun soin supplémentaire.

Une fois la scène terminée ou passée, le dialogue reprend l’interface commune et son historique. L’ordre est Porteur, Mina, Thomas, Mané, Porteur. Les répliques sont volontairement provisoires. Les annonces de lois et de climat restent distinctes et attendent la fin du dialogue.
