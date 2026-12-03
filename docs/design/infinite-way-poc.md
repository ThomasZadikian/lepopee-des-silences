# Infinite Way : projection du Palais

## Essayer

Sur la branche `feature/infinite-way`, depuis la racine du dépôt sous Windows :

```powershell
.\scripts\dev\start-dev.ps1
```

Ouvrir http://localhost:5173/infinite-way ou cliquer sur **Infinite Way · Prototype** au seuil. Le lien direct ne nécessite pas de compte. Le client et le Game Engine doivent tourner en mode développement. Aucun déploiement n’est nécessaire.

## Carte V2 : arborescence longue

- Six pistes, dix-huit détours, six premières jonctions, neuf galeries, quatre secondes jonctions, deux dernières approches et l’arrivée. Les 432 itinéraires de points peuvent aboutir ; les réponses dans les événements s’y ajoutent.
- Chaque point traversé est un événement. On réutilise le répartiteur et les résolveurs **Objet, Mémoire, Repos, Marchand, PNJ, Malédiction** de la carte actuelle : intitulés, descriptions et choix du moteur, y compris les réponses requises avant de poursuivre. Les conséquences sont adaptées aux trois ressources du POC (fragments, indices, marques), pas aux sauvegardes. Le combat et le butin complet de la traversée normale ne font pas partie de cette itération.
- Le serveur utilise le générateur déterministe des salles, reconstruit le trajet et refuse les transitions invalides. « Rejouer cette graine » permet de comparer deux choix à carte identique ; « Autre graine » renouvelle les événements au deuxième niveau.
- Exemple : **Archives → S’abriter → Courtier** et **Comptoir → S’abriter → Courtier** traversent la même jonction. Le premier trajet permet de démasquer son mensonge ; le second de payer pour l’information.
- La projection du Palais est générée en Three.js : terrasses, arches, escaliers suspendus, lanternes et brume, sans image ni modèle importé. La carte et ses boutons restent en HTML/SVG ; si WebGL est indisponible, la projection bascule sur une silhouette fixe et le jeu reste utilisable. La projection respecte la préférence de réduction des animations.

Le POC n’écrit ni dans les runs ni dans les sauvegardes. Il ne modifie pas le Hall normal.

## V3 : le Hall pilote

`/infinite-way` ouvre maintenant une seule pièce, le Hall, avec 8 points : l’entrée, 3 façons d’entrer, 3 rencontres ou découvertes et une sortie commune. Chaque ouverture mène à deux événements du deuxième niveau. Les six combinaisons peuvent sortir et l’on joue deux événements par traversée. **Arborescence V2** reste en accès depuis le Hall et permet de retrouver la carte précédente.

- Majordome → thé ou registre ; tapis → thé ou Veilleur ; salon → registre ou Veilleur.
- Le texte d’accueil, la rupture et les réponses viennent du dialogue du Majordome dans Catalog. La règle du tapis vient du Hall. Le thé utilise les montants des pools existants : le POC simule une vitalité initiale de 85 et applique le soin ou les dégâts au joueur de cette traversée, jamais à son compte. Le salon, le registre et le Veilleur sont des adaptations courtes au format du prototype.
- Le plateau et les miniatures sont procéduraux (Three.js), avec des libellés accessibles. **Animations : oui/non** mémorise une préférence locale. Sans animation, le chemin choisi reste visible. Sans WebGL, le plateau dégradé et les choix restent utilisables.
- Le pilote n’intègre pas de combat ni de progression entre pièces. Le Hall normal et ses sauvegardes sont inchangés.
