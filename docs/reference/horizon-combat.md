# Horizon — contrat d'interface de combat native

Horizon est la référence graphique validée le 1er janvier 2027 : [arène](horizon/normal.jpg), [fiche des talents](horizon/talents.jpg). Ces images sont des **maquettes**, pas des captures Godot ni des données du catalogue. Elles servent à la comparaison optique des écrans d'acceptation. Le client natif conserve une seule scène `SideBattle` et le moteur `TacticalCombat`.

## Architecture

- `HorizonLayout`: repère graphique 1920 × 1080 traduit une seule fois dans le canvas historique 1672 × 941 (`canvas_items`, aspect conservé). Fenêtre par défaut 1920 × 1080. L'exploration, les autres menus, la sauvegarde et leurs coordonnées ne sont pas migrés. Le renderer utilise la résolution réelle de la fenêtre.
- `HorizonLayout.Project`: taille visuelle de l'arène, pieds, slots et rangs du DTO, ratios d'origine du `BattleProjection`, repères au sol partagés. Les actions et la caméra réutilisent les `Frame` ; le rêve Mina conserve sa projection scénarisée.
- `SideBattleHorizon`: HUD en coordonnées écran, ordre actuel/prévision du moteur, fiches d'équipe, mini-jauges du seul acteur, puces d'état/charges/durée, listes/fiche ciblage. Le `BattleReplay` fournit les ressources aux étapes de l'action. Les icônes de Satyr sont dérivées des planches peintes existantes ; les autres clés utilisent le référentiel commun, avec fallback par élément. Les objets réutilisent `ExpeditionUi.Icon`. Les animations, ombres, VFX et lectures de dégâts restent celles du moteur commun.
- `SideBattleControls.Choice`: distingue cible affichée et centre protocole autorisé ; `AffectedTargetsByCenter` est produit par `SideBattleTargeting.ResolveTargets`, aucune approximation du client. `PreviewInitiativeOrder` partage exactement le tri de reconstruction du domaine sans muter le combat. Les zones de carte et le lanceur ne sont pas soumises au choix du sort ; action unique via clic/Entrée, annulation sans coût. Les étapes requises (registre, Télékinésie, tutoriel) restent distinctes.
- `HorizonDialog` + `SideBattleHorizonDialogs`: CanvasLayer 100, fond opaque, barrière plein cadre, onglets accessibles selon connaissance réelle, restauration du panneau/ciblage à la fermeture. Lecture des états via `StatusDescription`, données de fiche via DTO existants. Le dossier guidé de la clairière utilise exactement le même panneau Essentiel / Statistiques / Talents. La pédagogie est une liste de leçons de données et un pied de fiche guidé ; les anciens dessins de la fiche et de l’atlas ont été retirés. Les onglets et la fermeture restent verrouillés durant la lecture guidée, sans consommer d’action. Le compteur de dégâts reste développeur uniquement.

- Lisibilité : les libellés de tour, rang et acteur reposent sur un fond discret ; la légende générale des états est supprimée. Les retours d’impact conservent les deltas moteur et affichent des chiffres et libellés courts (Faible, Résisté), chacun sur un fond sombre ajusté à sa ligne, sans grand cadre ni nom redondant sauf regroupement détaché.

## Vérification

```sh
cd apps/game-desktop
godot --headless --editor --import --path .
dotnet build InfiniteWay.csproj
godot --headless --path . -- --horizon-proof-smoke
godot --headless --path . -- --training-smoke
godot --headless --path . -- --clearing-intro-smoke
```

La preuve Horizon monte un combat jetable dans le client, avec 4 altérations sur un ennemi, 4 altérations + 4 bonus sur un autre, 2+2 sur Mina et six entrées de talents fictives. Elles ne sont jamais injectées dans le catalogue, les sauvegardes ou la campagne. Les `HORIZON_*_OK` valident le tracé natif, les hitboxes de puces, la distinction centre/cibles, la fermeture sans action, la couche et les onglets. Ils ne constituent pas une capture du renderer. Le scénario est couvert par le workflow Windows.

Pour inspecter graphiquement, sur un ordinateur avec écran ou serveur d'affichage :

```sh
godot --path . --resolution 1920x1080 -- --horizon-capture=/chemin/vers/captures
```

Le vrai renderer sauvegarde les écrans du scénario (normal, talents, objets, zone, lanceur, fiches). En mode headless, aucune image de jeu n'est produite ; le marqueur `HORIZON_RENDER_UNAVAILABLE` le signale explicitement. Comparer les captures 1920×1080 aux maquettes, puis vérifier aussi 1280×720 et 2560×1440. Contrat : mêmes ancrages d'interface, aucune fenêtre sous un sprite, effets/états visibles sans débordement, aucun raccourci de combat ne traverse une fenêtre, aucune double dépense de ressource.
