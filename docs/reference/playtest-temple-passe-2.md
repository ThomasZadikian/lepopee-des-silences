# Corrections de lisibilité du prologue (deuxième passe)

Décisions du 30 décembre, après les captures du test joueur :

- Les observations du foyer éteint et du tableau sont des découvertes
  facultatives (0,5 % d'expérience par membre présent au moment de la lecture
  confirmée). Pas de quête ajoutée, pas de réattribution à la relecture.
- Une loupe et un repère d'Art réutilisables rendent les éléments visibles,
  sans révéler les objets dont la découverte dépend du Voile.
- Les passages connus, réellement ouverts, ont une flèche orientée suivant
  le chemin praticable, à l'intérieur de leur zone de déclenchement. Les
  passages cachés ou fermés par le scénario ne sont pas annoncés.
- Les quêtes ouvertes sont automatiquement suivies à leur acquisition.
  La liste du HUD défile (trois lignes à la fois) et le journal propose un
  filtre Suivies. La préférence de désuivi et l'objectif cartographique
  sélectionné sont conservés. Les anciens formats de suivi restent lisibles.
- Les effets de combat utilisent un contraste, une taille et une durée de
  pose d'impact renforcés sur les assets existants, sans accélérer les actions
  ni changer leurs contacts, dégâts, coûts ou résultats.

## Maçonnerie

Les captures ont été rapprochées des peintures du jeu : le jambage de la
galerie laissait une bande praticable juste devant la profondeur de son
masque. L'empreinte a été élargie jusqu'à l'appui réel, tout en préservant
l'unique traverse sous l'arcade. La rampe droite de l'escalier des lentilles
était un unique plan au Z du dernier poteau. La peinture de cette rampe est
désormais découpée en six plans de profondeur locale, avec empreintes des
poteaux et du garde-corps. La descente effective après déplacement du rocher
est inchangée. À l'atelier des sceaux, le faux passage est condamné par cinq
éléments de ruines existants, ancrés et solides, sans créer de nouvelle sortie.

Assertions réelles : GALLERY_MASONRY_CONTACT_OK, LENTILLES_STAIR_MASONRY_OK,
WORKSHOP_RUBBLE_SEAL_OK. La validation graphique définitive reste le test
joueur de l'exécutable Windows.
