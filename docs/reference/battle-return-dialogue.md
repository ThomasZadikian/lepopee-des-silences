# Reprise après une rencontre

Le retour d'un combat réel réutilise le checkpoint de la rencontre, avec
ses coordonnées exactes et l'inventaire validé par le moteur. Il ne déclenche
pas la marche scénarisée qui accompagne le franchissement des portes.
Le voile de chargement reste disponible si la ressource doit être chargée :
il ne déplace ni le Porteur ni son checkpoint. Les scènes narratives
authored (loup, Salamandre, dialogue du Fantôme) restent conservées.

Le Fantôme de la chambre retirée avait une scène de dialogue invisible :
l'overlay créé masqué recevait ses textes via Present, mais aucun Show.
Le verrou de déplacement était actif, sans indications ni véritable surface
cliquable à l'écran. Le dialogue est désormais montré à chaque page, paginé
par la règle commune, puis la notification finale rend la main au joueur.
Une victoire sauvegardée mais dont la breloque n'a pas encore été ramassée
reprend cette scène ; le reçu de victoire et la récompense restent uniques.

Le scénario natif ghost-quest-smoke vérifie le chargement réel au retour
(même pendant les tests), l'appui exact, l'absence de marche d'entrée, la
visibilité des pages, le clic et Entrée via le moteur d'input, la reprise sur
checkpoint avant attribution, puis la récompense et la marche rendue.
