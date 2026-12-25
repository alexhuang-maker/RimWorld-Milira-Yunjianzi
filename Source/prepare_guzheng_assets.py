"""Keep the old build entry point, using the same 1x2 atlas layout as the game."""
from pathlib import Path
from subprocess import run


if __name__ == "__main__":
    exporter = Path(__file__).resolve().parents[1] / "Tools" / "Export-CultivationSprites.ps1"
    run(["pwsh", "-NoProfile", "-File", str(exporter), "-Only", "Guzheng"], check=True)