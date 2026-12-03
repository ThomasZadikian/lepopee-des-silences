# Infinite Way : projection du Palais

## Essayer

Sur la branche `feature/infinite-way`, depuis la racine du dépôt sous Windows :

```powershell
.\scripts\dev\start-dev.ps1
```

Ouvrir http://localhost:5173/infinite-way ou cliquer sur **Infinite Way · Prototype** au seuil. Le lien direct ne nécessite pas de compte. Le client et le Game Engine doivent tourner en mode développement. Aucun déploiement n’est nécessaire.

## La carte

- Six pistes, dix-huit détours, six premières jonctions, neuf galeries, quatre secondes jonctions, deux dernières approches et l’arrivée. Les 432 itinéraires de points peuvent aboutir ; les réponses dans les événements s’y ajoutent.
- Chaque point traversé est un événement. On réutilise le répartiteur et les résolveurs **Objet, Mémoire, Repos, Marchand, PNJ, Malédiction** de la carte actuelle : intitulés, descriptions et choix du moteur, y compris les réponses requises avant de poursuivre. Les conséquences sont adaptées aux trois ressources du POC (fragments, indices, marques), pas aux sauvegardes. Le combat et le butin complet de la traversée normale ne font pas partie de cette itération.
- Le serveur utilise le générateur déterministe des salles, reconstruit le trajet et refuse les transitions invalides. « Rejouer cette graine » permet de comparer deux choix à carte identique ; « Autre graine » renouvelle les événements au deuxième niveau.
- Exemple : **Archives → S’abriter → Courtier** et **Comptoir → S’abriter → Courtier** traversent la même jonction. Le premier trajet permet de démasquer son mensonge ; le second de payer pour l’information.
- La projection du Palais est générée en Three.js : terrasses, arches, escaliers suspendus, lanternes et brume, sans image ni modèle importé. La carte et ses boutons restent en HTML/SVG ; si WebGL est indisponible, la projection bascule sur une silhouette fixe et le jeu reste utilisable. La projection respecte la préférence de réduction des animations.

Le POC n’écrit ni dans les runs ni dans les sauvegardes. Il ne modifie pas le Hall normal.
