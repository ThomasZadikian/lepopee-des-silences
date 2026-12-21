# Prototype · Le vestibule du temple

**Statut :** exemple jouable non canonique. Aucun personnage, texte, lieu ou mécanisme de cette scène n’est approuvé pour le scénario. La proposition montre comment intégrer une nouvelle salle selon [la charte des tableaux peints des Veilles](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles).

## Lancer l’exemple

Depuis le client, activer `VITE_TEMPLE_PREVIEW=1` dans l’environnement de Vite et redémarrer le client. Avec une incarnation sélectionnée : Découvrir Le Palais → Nouvelle traversée → réunir les quatre héros au Camp des fouilles → rejoindre les ruines → Franchir le seuil. Dans le temple, cliquer au sol ou sur les deux éléments interactifs. La touche **V** et le bouton de caméra basculent entre le suivi et la vue d’ensemble. **E** interagit à proximité, **Échap** ferme le panneau ou arrête la marche.

Examiner le relief de gauche, puis retrouver à la porte le signe qui y est indiqué. L’ouverture anime les deux vantaux, indépendants du fond ; le passage n’est praticable qu’une fois la porte ouverte. L’essai s’arrête au seuil. Fermer ramène au menu. Rien n’est écrit dans la sauvegarde ; c’est une scène de prologue locale, pas une nouvelle salle du Catalogue. Une nouvelle visite recommence l’essai. Sans le drapeau, le parcours du camp conserve sa sortie d’origine.

## Séparation des calques

Le WebP contient les murs, l’arche et le sol. Les vantaux encastrés, le groupe (charsets existants du camp) et la lumière du Porteur sont rendus séparément. Le Porteur seul est visible en marche ; le groupe complet apparaît pendant l’interaction de la porte, puis se retire à sa fermeture. Le cadrage fixe ne change pas les coordonnées du sol ni le masque de marche. Ce masque local est utilisé par le même A* que le camp ; il ne remplace pas un futur profil serveur si la salle est raccordée à une traversée persistante.

Test du flux : `VITE_TEMPLE_PREVIEW=1` et `npm run test:e2e -- temple-preview.spec.mjs` depuis le client. Le test utilise les fixtures d’authentification et contrôle l’absence de mutation de run.
