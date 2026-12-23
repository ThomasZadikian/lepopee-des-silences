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

## Prologue · aperçu isolé de la clairière

- La clairière retrouve sa voûte peinte et la trouée du matin à droite. Deux branches de chêne encadrent la recherche. La caméra suit le Porteur en plan large et accompagne le regard vers le loup après le zoom. Les 17 groupes associent le sous-bois à 43 placements dont les deux grands arbres indépendants, les plantes médicinales et le feuillage de premier plan.
- Cinématique temps réel : fondu lent, parcours de recherche à travers la clairière, silences et regards dans les différentes directions, cinq dialogues à validation manuelle (dont « Je crois me souvenir que c’était par ici. » avant le zoom), découverte avec icône d’herbe transparente, cueillette, confrontation et attaque. Une demande de combat est émise à la fin, une seule fois. La mise en scène laisse le temps de lire la blessure du loup avant le bond.
- Huit poses de marche du loup, déclenchées selon la distance parcourue. À l’arrêt, il protège sa patte avant de montrer les crocs au grondement. Deux poses distinctes accompagnent le repli et le bond.
- La lumière de la lanterne suit le Porteur. Les ombres restent au sol pendant les sauts. La poussière dans les rayons se raréfie pendant le face-à-face. Un frémissement de fougère annonce le loup et une projection de terre marque son bond. Ajouter `--reduced-motion` aux arguments de l’aperçu pour figer l’ambiance et désactiver particules et parallaxe. Voir [le guide de réemploi](../reference/clairiere-ambiance.md).
- Cet aperçu ne modifie pas encore le parcours Titre → Camp → Temple, les sauvegardes, ni les mécaniques des combats. Le bond ouvre la scène de combat commune. Le Porteur utilise sa fiche de départ. Le loup reste provisoire. Le ciblage, les changements de rang, la garde, le passage de tour et le journal sont disponibles. Aucune récompense, sauvegarde ou progression de campagne.
- Combat de profil Godot. Reprise des rangs et dimensions du client web, portraits, initiative, fiches, menus, atlas peints et bilan des dégâts. Le combat de la clairière et les entraînements utilisent les commandes du Game Engine. Le raccord des traversées persistantes du Palais reste à valider.
- Lancement dans Godot .NET : `-- --clearing-intro-preview` ; contrôle automatisé `-- --clearing-intro-smoke`. Le mode `-- --clearing-intro-autoplay` joue les dialogues et le duel automatiquement. Ajouter `--clearing-wide` pour voir la recherche à 1×.
