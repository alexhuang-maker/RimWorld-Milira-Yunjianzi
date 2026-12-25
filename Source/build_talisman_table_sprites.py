from pathlib import Path
from shutil import copyfile

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "ArtSource" / "Yangfu" / "TableViews" / "Packed"
OUT = ROOT / "Content" / "Textures" / "Yunjianzi" / "Building"
OUT.mkdir(parents=True, exist_ok=True)

# All four camera views are painted independently. North operates from the south.
for facing in ("north", "east", "south", "west"):
    copyfile(SOURCE / f"{facing}.png", OUT / f"TalismanTable_{facing}.png")
copyfile(SOURCE / "north.png", OUT / "TalismanTable.png")
