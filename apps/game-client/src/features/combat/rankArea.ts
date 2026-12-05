/** Les clés du Catalogue décrivent désormais des zones par rang, sans grille. */
export function rankAreaLabel(shape?: string): string {
  switch (shape) {
    case 'Cross': return 'Même rang';
    case 'Diamond': return 'Rang visé et rangs voisins';
    case 'Map': return 'Toute l’arène';
    default: return 'Cible unique';
  }
}
