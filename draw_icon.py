"""Regenerate the V81.04 icon on Windows using the ALAN / TEAM GDI+ design."""
from pathlib import Path
import subprocess

if __name__ == "__main__":
    renderer = Path(__file__).resolve().parent / "thunderstore" / "icon.ps1"
    subprocess.run(["powershell.exe", "-NoProfile",
                    "-File", str(renderer)], check=True)
