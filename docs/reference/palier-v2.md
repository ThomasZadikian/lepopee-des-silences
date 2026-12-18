# Le Palier · direction artistique V2

Le Palier est identifié par `room.palier`. Le jeu charge les textures retenues sous [assets/palier](../../apps/game-client/src/assets/palier). La référence est le **lot de quatre archives** en V2 : `node verifier.cjs` renvoie « 235 fichiers vérifiés, 0 erreur(s) », y compris après `node build.cjs`. Le HTML du prototype, sa copie de Three.js, ses planches et les originaux ne sont pas inclus dans le client.

- **Exploration :** îlot en marbre sombre, huit marches à l’entrée, bibliothèques et bureaux à gauche, salons et végétation à droite, Tome au centre du fond. En WebGL, le mobilier forme des groupes asymétriques sur les côtés, avec des profondeurs et des angles différents. L’axe du Tome et les paliers des portes restent dégagés. Les calques illustrés servent au repli sans WebGL ; le module texturé sert à la rotation. Ne pas monter simultanément la scène statique et la scène animée.
- **Sorties :** Couloirs à gauche et Méditation à droite. Les voies latérales ne donnent accès qu’à leur porte ; le centre peut rejoindre les deux. Une porte n’est ouverte visuellement que si le graphe du moteur l’autorise. L’état d’une animation ne déverrouille rien. Les trajets et les marqueurs ne sont pas peints dans le décor.
- **Combat :** conserver la version V2 harmonisée par ASTRA, intégrée sous `assets/palier/archives.webp` (1774 × 887), sans recadrage déformant. Le fichier `reserve/Couloirs/archives.webp` appartient à une autre pièce. Les HUD, cibles et rangs restent ceux du jeu. Le pupitre et le Tome ne doivent jamais apparaître dans une rencontre ordinaire.
- **Tome Ouvert :** c’est le livre qu’utilise Him’Lit dans le Hall. Le rendu associe le pupitre indépendant, les poses du livre, un feuillet et les effets d’encre. Les actions visuelles se synchronisent sur le moteur ; la boucle du prototype n’est pas une logique de combat.
- **Bestiaire :** le Porteur de Plateau réemploie le matériel du Hall ; les visuels dédiés du Copiste aveugle, de la Page inachevée et de l’Écho de politesse se chargent à partir de leurs clés de Catalogue, jamais d’un nom traduit ou d’un rang.


## Mini-cinématique d’arrivée

Une **mini-cinématique** est une scène jouée dans le diorama du jeu. Le terme **cinématique** est réservé aux séquences 2D montées. L’entrée du Palier reste une mini-cinématique : l’animatique 2D proposée n’est ni intégrée ni empaquetée dans le client.

Après une transition confirmée par le moteur vers le Palier, le passage de porte précède la vue d’ensemble, le plan sur le Tome aux pages d’origine, l’arc de caméra vers le groupe et le retour à l’exploration. La mini-cinématique n’affiche aucune narration superposée, même sans WebGL ou en mouvement réduit. Lorsqu’on reprend une sauvegarde déjà dans le Palier, la scène ne se rejoue pas. La lueur verte représente la vitalité restaurée côté moteur au premier passage depuis le Hall, sans gain de mana ; elle ne déclenche aucun soin supplémentaire.

Une fois la scène terminée ou passée, le dialogue reprend l’interface commune et son historique. L’ordre est Porteur, Mina, Thomas, Mané, Porteur. Les répliques sont volontairement provisoires. Les annonces de lois et de climat restent distinctes et attendent la fin du dialogue.
