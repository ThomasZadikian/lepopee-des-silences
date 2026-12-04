# Infinite Way

Lancer `.\scripts\dev\start-dev.ps1`, se connecter, choisir un personnage puis **Nouvelle traversée** depuis le seuil.

- Le Hall ouvre la traversée. Dans chaque pièce, seules les branches reliées au nœud atteint peuvent être choisies. Les chemins convergent vers les portes proposées par le Catalogue. Le moteur valide les liaisons et sauvegarde le nœud courant et l’état des événements.
- Les rencontres du Catalogue, dont le Majordome du Hall, gardent leurs dialogues et leurs conséquences. Objets, récompenses, marchands, lois, malédictions et combats utilisent les services existants.
- La grille est réservée au combat tactique. La position d’un nœud à l’écran n’influe pas sur l’arène. L’Atelier teste un terrain personnalisé via un nœud de combat facultatif puis un nœud de sortie, sans progression permanente.
- **Animations** règle les effets du graphe. Le graphe reste utilisable sans WebGL.
- Les anciennes parties d’exploration sur grille ne sont pas reprises. Démarrer avec des bases de développement propres pour ne pas conserver ces parties. Le lanceur ne réinitialise pas les données et le schéma historique n’est pas écrasé.

## Prototype : Le Veilleur du Hall

Depuis le menu du Palais, cliquer sur **Tester le combat de profil** pour essayer le Hall sans démarrer ni abandonner une traversée. Le même bouton est disponible dans le Hall pendant une partie. Le test démarre avec le Pèlerin, la Sentinelle et la Scribe. Le Veilleur annonce sa cible ; protéger un allié ou briser l’élan du Veilleur réduit les dégâts. Le tour adverse se résout automatiquement. Rejouer après une victoire ou une défaite, ou revenir au graphe à tout moment avec **Retour au graphe** ou Échap.

Le prototype tourne côté client, sans sauvegarde, récompense ni progression. Il ne remplace pas le combat tactique des nœuds. Les figures et le décor de Constellation sont construits en Three.js avec cel shading, sans modèles ou textures importés. La trajectoire annonce la cible et l’aperçu indique les dégâts après protection ou interruption. Les touches 1, 2 et 3 sélectionnent l’attaque, l’action propre au personnage ou l’attente ; Entrée valide le bouton de cible au focus. Une scène dessinée en SVG prend le relais sans WebGL. Le réglage **Animations** du graphe s’applique aussi au test. L’accès au prototype est aussi présent dans le build de la branche Infinite Way, indépendamment du mode Vite.
