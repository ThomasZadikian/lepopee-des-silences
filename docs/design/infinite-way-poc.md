# Infinite Way : POC

## Essayer

Sur la branche `feature/infinite-way`, depuis la racine du dépôt sous Windows :

```powershell
.\scripts\dev\start-dev.ps1
```

Ouvrir http://localhost:5173/infinite-way ou utiliser **Infinite Way · Prototype** sur l’écran du seuil. Le lien direct ne nécessite pas de compte. Le client et le Game Engine doivent tourner en mode développement. Rien ne se déploie sur les environnements du jeu à partir de ce POC.

## Ce que teste la carte

- Six pistes initiales, deux détours pour chaque piste, trois jonctions partagées, puis deux façons de rejoindre la même arrivée. Les 48 itinéraires sont valides et il n’y a pas de retour arrière au cours d’une traversée.
- Les cartes annoncent ce qu’on risque sans révéler l’événement exact. Le choix précédent reste lisible sur la carte et dans le journal.
- La graine stabilise les événements. « Rejouer cette graine » permet de comparer deux choix dans des conditions reproductibles ; « Autre graine » renouvelle les événements au deuxième niveau.
- Exemple : **Archives → S’abriter → Courtier** et **Comptoir → S’abriter → Courtier** traversent la même jonction. Le premier trajet permet de démasquer son mensonge ; le second de payer pour l’information.
- Les fragments, indices et marques sont les trois seuls états de cette expérience. Aucune condition ne rend une traversée impossible. Le texte final reflète une partie de l’historique.

La carte utilise Vue et le Game Engine .NET existants. Un calcul côté serveur réutilise le générateur aléatoire déterministe des salles, sur un flux distinct. Le serveur reconstruit le trajet à partir de la graine et des nœuds choisis et refuse les transitions invalides. Pas de nouvelle base de données, pas de modification des runs ni des sauvegardes. Pas de grille 3D ni de combat dans cette première expérience : l’objet du test est le choix de chemin.
