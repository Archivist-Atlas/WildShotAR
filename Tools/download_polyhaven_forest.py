"""
Downloads CC0 photorealistic forest 3D models & PBR textures from Poly Haven's public API:
- 3D FBX Models: fern_02, grass_medium_02, grass_bermuda_01, shrub_03, rock_moss_set_01
- Tree PBR Textures (1K): fir_tree_01 (bark + twig diff/alpha/normal), pine_tree_01 (bark + twig diff/alpha/normal)
- Terrain PBR Textures (1K): forrest_ground_01, grass_ground
Automatically merges Diffuse + Alpha maps into clean Unity-ready RGBA PNGs (with color dilation on transparent pixels to prevent black mipmap fringes!).
"""
import json
import urllib.request
from pathlib import Path
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Forest3D"
MODELS_DIR = ROOT / "Models"
TEX_DIR = ROOT / "Textures"
TMP_DIR = Path(__file__).resolve().parent.parent / "Library" / "PolyHavenCache"

HEADERS = {"User-Agent": "ARFPS-Unity6-ForestBuilder/1.0"}


def fetch_json(url: str) -> dict:
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=25) as r:
        return json.loads(r.read().decode("utf-8"))


def download_file(url: str, dest: Path) -> Path:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 1000:
        print(f"  [cached] {dest.name} ({dest.stat().st_size // 1024} KB)")
        return dest
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=60) as r:
        data = r.read()
    dest.write_bytes(data)
    print(f"  [saved]  {dest.name} ({len(data) // 1024} KB)")
    return dest


def merge_diff_and_alpha(diff_path: Path, alpha_path: Path, out_rgba_path: Path, max_size: int = 1024) -> None:
    """Combines RGB diffuse + grayscale alpha into RGBA PNG with edge color dilation for crisp Unity Alpha Clipping."""
    rgb = Image.open(diff_path).convert("RGB")
    alpha = Image.open(alpha_path).convert("L")
    if rgb.size != alpha.size:
        alpha = alpha.resize(rgb.size, Image.Resampling.BILINEAR)
    if rgb.width > max_size or rgb.height > max_size:
        rgb = rgb.resize((max_size, max_size), Image.Resampling.LANCZOS)
        alpha = alpha.resize((max_size, max_size), Image.Resampling.LANCZOS)

    # Dilate valid leaf RGB slightly into transparent region so bilinear mipmaps stay lush green (zero dark outlines!)
    blurred = rgb.filter(ImageFilter.GaussianBlur(radius=4))
    mask_keep = alpha.point(lambda p: 255 if p > 40 else 0)
    clean_rgb = Image.composite(rgb, blurred, mask_keep)

    rgba = clean_rgb.convert("RGBA")
    rgba.putalpha(alpha)
    out_rgba_path.parent.mkdir(parents=True, exist_ok=True)
    rgba.save(out_rgba_path, "PNG", optimize=True)
    print(f"  [merged] {out_rgba_path.name} ({rgba.width}x{rgba.height}, {out_rgba_path.stat().st_size // 1024} KB)")


def download_fbx_model(slug: str, has_alpha: bool = True) -> None:
    print(f"\n=== Poly Haven 3D Model: {slug} ===")
    meta = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    fbx_entry = meta["fbx"]["1k"]["fbx"]
    download_file(fbx_entry["url"], MODELS_DIR / f"{slug}.fbx")

    # Download clean 1k JPG diffuse & normal + PNG alpha (skip heavy EXRs for mobile!)
    diff_url = None
    alpha_url = None
    nor_url = None

    for key in ("Diffuse", "diff"):
        if key in meta and "1k" in meta[key]:
            d1k = meta[key]["1k"]
            diff_url = (d1k.get("jpg") or d1k.get("png"))["url"]
            break

    if has_alpha:
        for key in ("Alpha", "alpha"):
            if key in meta and "1k" in meta[key]:
                a1k = meta[key]["1k"]
                alpha_url = (a1k.get("png") or a1k.get("jpg"))["url"]
                break

    if "nor_gl" in meta and "1k" in meta["nor_gl"]:
        n1k = meta["nor_gl"]["1k"]
        if "jpg" in n1k:
            nor_url = n1k["jpg"]["url"]
        elif "png" in n1k:
            nor_url = n1k["png"]["url"]

    if diff_url and alpha_url:
        d_tmp = download_file(diff_url, TMP_DIR / f"{slug}_diff.jpg")
        a_tmp = download_file(alpha_url, TMP_DIR / f"{slug}_alpha.png")
        merge_diff_and_alpha(d_tmp, a_tmp, TEX_DIR / f"{slug}_albedo_rgba.png", max_size=1024)
    elif diff_url:
        download_file(diff_url, TEX_DIR / f"{slug}_diff.jpg")

    if nor_url:
        ext = ".png" if nor_url.endswith(".png") else ".jpg"
        download_file(nor_url, TEX_DIR / f"{slug}_nor_gl{ext}")


def download_tree_textures(slug: str) -> None:
    print(f"\n=== Poly Haven Tree PBR Textures: {slug} ===")
    meta = fetch_json(f"https://api.polyhaven.com/files/{slug}")

    # Bark diffuse + normal (1K JPG)
    download_file(meta["bark_diff"]["1k"]["jpg"]["url"], TEX_DIR / f"{slug}_bark_diff.jpg")
    download_file(meta["bark_nor_gl"]["1k"]["jpg"]["url"], TEX_DIR / f"{slug}_bark_nor_gl.jpg")

    # Twig diffuse + alpha -> RGBA PNG, plus normal (1K JPG)
    td = download_file(meta["twig_diff"]["1k"]["jpg"]["url"], TMP_DIR / f"{slug}_twig_diff.jpg")
    ta = download_file(meta["twig_alpha"]["1k"]["png"]["url"], TMP_DIR / f"{slug}_twig_alpha.png")
    merge_diff_and_alpha(td, ta, TEX_DIR / f"{slug}_twig_rgba.png", max_size=1024)
    download_file(meta["twig_nor_gl"]["1k"]["jpg"]["url"], TEX_DIR / f"{slug}_twig_nor_gl.jpg")


def download_ground_texture(slug: str) -> None:
    print(f"\n=== Poly Haven Ground PBR Texture: {slug} ===")
    meta = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    download_file(meta["Diffuse"]["1k"]["jpg"]["url"], TEX_DIR / f"{slug}_diff.jpg")
    if "nor_gl" in meta and "1k" in meta["nor_gl"]:
        n1k = meta["nor_gl"]["1k"]
        nurl = (n1k.get("jpg") or n1k.get("png"))["url"]
        ext = ".png" if nurl.endswith(".png") else ".jpg"
        download_file(nurl, TEX_DIR / f"{slug}_nor_gl{ext}")


def main() -> None:
    MODELS_DIR.mkdir(parents=True, exist_ok=True)
    TEX_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Real scanned 3D FBX ground vegetation & mossy rocks
    download_fbx_model("fern_02", has_alpha=True)
    download_fbx_model("grass_medium_02", has_alpha=True)
    download_fbx_model("grass_bermuda_01", has_alpha=True)
    download_fbx_model("shrub_03", has_alpha=True)
    download_fbx_model("rock_moss_set_01", has_alpha=False)

    # 2. Real scanned Fir & Pine bark + foliage needle PBR textures
    download_tree_textures("fir_tree_01")
    download_tree_textures("pine_tree_01")

    # 3. Real scanned seamless forest floor & grass meadow PBR textures
    download_ground_texture("forrest_ground_01")
    download_ground_texture("grass_ground")

    print("\nALL POLY HAVEN CC0 FOREST ASSETS READY!")


if __name__ == "__main__":
    main()
