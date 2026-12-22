# Prototype · Le vestibule du temple

**Statut :** exemple jouable non canonique. Aucun personnage, texte, lieu ou mécanisme de cette scène n’est approuvé pour le scénario. La proposition montre comment intégrer une nouvelle salle selon [la charte des tableaux peints des Veilles](gothique-des-veilles.md#exploration--les-tableaux-peints-des-veilles).

## Lancer l’exemple

Avec une incarnation sélectionnée : Découvrir Le Palais → Nouvelle traversée → rencontrer le Maître d’œuvre Basile au Camp des fouilles → recruter Hizumi, puis Satyr et Mina → faire le point avec Basile → rejoindre les ruines → **Entrer dans le temple**. Le prologue suit ce chemin par défaut, sans drapeau. Dans le temple, cliquer au sol ou sur les deux éléments interactifs. La carte s’affiche entière en arrivant au camp et au temple ; **V** ou le bouton de caméra permet de passer en suivi rapproché et de revenir à la vue d’ensemble. **E** interagit à proximité, **Échap** ferme le panneau ou arrête la marche.

Le panneau « Quête principale » suit la progression locale. Hizumi rejoint le groupe seulement après la validation de sa dernière réplique. Si le joueur consulte la fratrie avant son recrutement, Mina et Satyr réagissent sans entrer dans le groupe. Les échanges avec Basile ne font avancer l’objectif qu’après validation de la dernière page, ou fermeture explicite du panneau de retour. Échap ou un clic à l’extérieur ferme sans valider l’étape. À la sortie sud, Anselme bloque le passage, montre les notes et explique le suivi rapproché.

Au camp, deux cristaux dorés au sol ne se révèlent qu’en suivi rapproché. Ce sont des repères visuels : ils n’affectent ni le déplacement, ni l’inventaire, ni la sauvegarde.

Examiner le relief de gauche, puis retrouver à la porte le signe qui y est indiqué. L’ouverture anime les deux vantaux, indépendants du fond ; le passage n’est praticable qu’une fois la porte ouverte. L’essai s’arrête à la porte, sans sortie vers le Palais. Fermer ramène au menu. Rien n’est écrit dans la sauvegarde : ce n’est ni une nouvelle traversée serveur ni une salle du Catalogue. Une nouvelle visite recommence l’essai. L’ancien film d’arrivée demeure une ressource du jeu mais ne se joue pas ici. Le Hall reste hors prologue ; ses routes existantes restent disponibles pour les sauvegardes déjà créées et les contrôles.

## Séparation des calques

Le WebP contient les murs, l’arche et le sol. Les vantaux encastrés, le groupe (charsets existants du camp) et la lumière du Porteur sont rendus séparément. Le Porteur seul est visible en marche ; le groupe complet apparaît pendant l’interaction de la porte, puis se retire à sa fermeture. Le cadrage fixe ne change pas les coordonnées du sol ni le masque de marche. Ce masque local est utilisé par le même A* que le camp ; il ne remplace pas un futur profil serveur si la salle est raccordée à une traversée persistante.

Test du flux : `npm run test:e2e -- temple-preview.spec.mjs` depuis le client. Le test utilise les fixtures d’authentification et contrôle l’absence de mutation de run.
