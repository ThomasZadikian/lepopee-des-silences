# Infinite Way : le prologue passe à l’exécutable Windows

## Pour jouer

- Le prologue se lance depuis `InfiniteWay.exe`, sans navigateur, serveur web, Docker ni SDK .NET à installer.
- Le titre, sa façade et la musique *Noctis Memoria* sont repris. **Découvrir Le Palais** permet de poursuivre du Camp au vestibule du Temple. Le mode Infinity Way reste en construction.
- Le Camp et le Temple reprennent les fenêtres de dialogue Nocturne et leurs bulles d’interaction. Le Carnet des explorateurs en double page présente les membres déjà recrutés.
- La sauvegarde locale reprend le prologue dans la bonne carte, avec le nom du Porteur et l’état du Temple. L’ancienne sauvegarde native du Camp est reprise en lecture sans être écrasée ; les données web restent intactes.

## Livraison

- Le lanceur de jeu et le pipeline de livraison de cette branche ciblent le ZIP Windows x64. La livraison automatique des images web est retirée de cette branche ; aucune instance existante ni sauvegarde de compte n’est arrêtée ou effacée par ces changements.
- Le Hall et le Palier, leurs ressources et leurs ateliers restent hors du parcours du prologue. Aucun embranchement ne les raccorde à la sortie du Temple.
- Les combats d’entraînement sont des ateliers du vrai moteur tactique. La progression du Palais, les techniques et combats scénarisés, les comptes et les sauvegardes historiques web ne sont pas déclarés migrés dans ce jalon.

## Retrait du client web

- Le client Vue, son lanceur, son image de conteneur et ses vérifications navigateur ne font plus partie de cette branche.
- Géométrie, illustrations, planches et médias réutilisables conservés hors du client web, sans les réintroduire dans le parcours du prologue.
- Les services, migrations, données de comptes historiques et volumes restent intacts. Un retrait du code n’arrête aucun déploiement.
