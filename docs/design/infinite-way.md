# Infinite Way

Lancer `.\scripts\dev\start-dev.ps1`, se connecter, choisir un personnage puis **Nouvelle traversée** depuis le seuil.

- Le Hall ouvre la traversée. Dans chaque pièce, seules les branches reliées au nœud atteint peuvent être choisies. Les chemins convergent vers les portes proposées par le Catalogue. Le moteur valide les liaisons et sauvegarde le nœud courant et l’état des événements.
- Les rencontres du Catalogue, dont le Majordome du Hall, gardent leurs dialogues et leurs conséquences. Objets, récompenses, marchands, lois, malédictions et combats utilisent les services existants.
- La grille est réservée au combat tactique. La position d’un nœud à l’écran n’influe pas sur l’arène. L’Atelier teste un terrain personnalisé via un nœud de combat facultatif puis un nœud de sortie, sans progression permanente.
- **Animations** règle les effets du graphe. Le graphe reste utilisable sans WebGL.
- Les anciennes parties d’exploration sur grille ne sont pas reprises. Démarrer avec des bases de développement propres pour ne pas conserver ces parties. Le lanceur ne réinitialise pas les données et le schéma historique n’est pas écrasé.
