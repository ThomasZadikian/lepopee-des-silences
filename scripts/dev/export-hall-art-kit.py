#!/usr/bin/env python3
"""Exporte les références du casting Hall sans aspirer le bestiaire de réserve."""
import argparse
import json
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

ROOT = Path(__file__).resolve().parents[2] / "apps/game-client/src"
BRIEF = """# Infinite Way : références pour sprites du Hall

Seuls les personnages listés dans Inventaire.md sont à traiter. Les portraits
sont des références d’identité ; le PNG du Porteur est la référence de style.
Ne pas redessiner le Porteur, ni ajouter le double spectral au sprite permanent de Mina.

Pour chaque autre entrée : PNG RGBA transparent de 192 × 128 px au nom de la
clé, cellules 64 × 64 sans gouttière, S · SE · E en haut, N · SW · W en bas.
Pivot (32,60) dans chaque cellule, coordonnées depuis le coin supérieur gauche.
Laisser les bords transparents, sans fond ni effets du moteur. Respecter les
créatures flottantes et vérifier les silhouettes à taille réelle. Aucune pose
de marche ou de frappe ni aucun modèle 3D demandé dans ce lot.
"""


def export_hall_kit(destination: Path) -> None:
    cast = json.loads((ROOT / "features/side-battle/characterCast.json").read_text(encoding="utf-8"))
    hall = {key: entry for key, entry in cast.items() if entry["scope"] == "hall"}
    paths = {key: ROOT / "assets" / entry["portrait"] for key, entry in hall.items()}
    reference = ROOT / "assets/character-sprites/porteur.png"
    for path in [*paths.values(), reference]:
        if not path.is_file():
            raise FileNotFoundError(path)

    inventory = ["# Casting de production du Hall", "", "| Clé | Personnage | Rôle |", "|---|---|---|"]
    inventory.extend(f"| `{key}` | {entry['name']} | {entry['reason']} |" for key, entry in hall.items())
    with ZipFile(destination, "x", compression=ZIP_DEFLATED) as kit:
        for key, path in paths.items():
            kit.write(path, f"portraits/{key}{path.suffix}")
        kit.write(reference, "reference-style/porteur.png")
        kit.writestr("Inventaire.md", "\n".join(inventory) + "\n")
        kit.writestr("Brief.md", BRIEF)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("zip", type=Path, help="Fichier ZIP de destination (ne doit pas exister)")
    export_hall_kit(parser.parse_args().zip)
