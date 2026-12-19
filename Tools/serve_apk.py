import argparse
import datetime
import html
import http.server
import os
import socket
import socketserver
from pathlib import Path

BUILDS_DIR = Path(__file__).resolve().parent.parent / "Builds"
MARKER_PATH = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "UI" / "AR_Origin_Marker.png"


def get_lan_ip() -> str:
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
            s.connect(("8.8.8.8", 80))
            return s.getsockname()[0]
    except OSError:
        return "127.0.0.1"


class ApkDownloadHandler(http.server.BaseHTTPRequestHandler):
    def do_GET(self) -> None:
        clean_path = self.path.split("?", 1)[0]

        if clean_path in ("/", "/index.html"):
            self._serve_index()
            return

        if clean_path == "/marker":
            self._serve_marker_page()
            return

        if clean_path == "/marker.png" and MARKER_PATH.is_file():
            data = MARKER_PATH.read_bytes()
            self.send_response(200)
            self.send_header("Content-Type", "image/png")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)
            return

        if clean_path.startswith("/download/"):
            filename = Path(clean_path[len("/download/"):]).name
            apk_path = BUILDS_DIR / filename
            if apk_path.is_file() and apk_path.suffix.lower() == ".apk":
                self._serve_apk(apk_path)
                return

        self.send_error(404, "Fichier introuvable")

    def _serve_index(self) -> None:
        apks = sorted(
            BUILDS_DIR.glob("*.apk"),
            key=lambda p: p.stat().st_mtime,
            reverse=True,
        )[:1]

        cards = []
        for apk in apks:
            stat = apk.stat()
            size_mb = stat.st_size / (1024 * 1024)
            mtime = datetime.datetime.fromtimestamp(stat.st_mtime).strftime("%d/%m/%Y %H:%M")
            safe_name = html.escape(apk.name)
            cards.append(
                f"""
                <div class="card">
                    <div class="name">{safe_name}</div>
                    <div class="meta">{size_mb:.2f} Mo &bull; compilé le {mtime}</div>
                    <a class="btn" href="/download/{safe_name}">Télécharger l'APK</a>
                </div>
                """
            )

        body_html = "\n".join(cards) if cards else '<p class="empty">Aucun APK trouvé dans Builds/.</p>'
        page = f"""<!doctype html>
<html lang="fr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>WildShot AR — Téléchargement APK</title>
<style>
  body {{ font-family: system-ui, -apple-system, sans-serif; background: #0b111c; color: #f1f5f9; margin: 0; padding: 24px; }}
  .wrap {{ max-width: 520px; margin: 0 auto; }}
  h1 {{ font-size: 1.5rem; margin-bottom: 6px; color: #38bdf8; }}
  p.sub {{ color: #94a3b8; margin-top: 0; margin-bottom: 24px; font-size: 0.95rem; }}
  .card {{ background: #152033; border: 1px solid #243652; border-radius: 16px; padding: 20px; margin-bottom: 16px; }}
  .name {{ font-size: 1.1rem; font-weight: 700; word-break: break-all; }}
  .meta {{ color: #94a3b8; font-size: 0.9rem; margin: 6px 0 18px; }}
  .btn {{ display: block; text-align: center; background: #22c55e; color: #052e16; font-weight: 800; font-size: 1.1rem;
          text-decoration: none; padding: 16px; border-radius: 12px; }}
  .btn:active {{ opacity: 0.85; }}
  .note {{ margin-top: 20px; font-size: 0.85rem; color: #94a3b8; line-height: 1.5; }}
</style>
</head>
<body>
  <div class="wrap">
    <h1>WildShot AR (Android)</h1>
    <p class="sub">Serveur local de téléchargement APK</p>
    {body_html}
    <div class="note">
      Après le téléchargement, ouvrez le fichier <code>.apk</code> dans vos notifications Android
      et autorisez l'installation depuis votre navigateur si demandé.<br><br>
      <strong>Calibrage AR précis (Multi-pièces) :</strong>
      <a href="/marker" style="color:#38bdf8;font-weight:700;">Afficher le Marqueur AR de calibrage</a>
      (à afficher sur votre écran PC ou imprimer, puis viser 1 seconde avec chaque téléphone).
    </div>
  </div>
</body>
</html>
"""
        data = page.encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def _serve_marker_page(self) -> None:
        page = """<!doctype html>
<html lang="fr">
<head>
<meta charset="utf-8">
<title>WildShot AR — Marqueur de Calibrage AR</title>
<style>
  body { font-family: system-ui, sans-serif; background: #ffffff; color: #0f172a; text-align: center; padding: 24px; }
  img { width: 320px; height: 320px; border: 2px solid #0f172a; margin: 18px auto; display: block; image-rendering: pixelated; }
  p { max-width: 560px; margin: 0 auto 12px; color: #334155; }
</style>
</head>
<body>
  <h1>WildShot AR — Marqueur de Calibrage</h1>
  <p>Visez ce marqueur ~1 seconde avec chaque smartphone Android (à l'écran ou imprimé ~20 cm × 20 cm). Les deux téléphones partageront instantanément le même repère 3D dans toute la maison !</p>
  <img src="/marker.png" alt="AR Origin Marker">
  <p><a href="/">← Retour aux APK</a></p>
</body>
</html>"""
        data = page.encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def _serve_apk(self, apk_path: Path) -> None:
        size = apk_path.stat().st_size
        self.send_response(200)
        self.send_header("Content-Type", "application/vnd.android.package-archive")
        self.send_header("Content-Disposition", f'attachment; filename="{apk_path.name}"')
        self.send_header("Content-Length", str(size))
        self.end_headers()

        with apk_path.open("rb") as f:
            while True:
                chunk = f.read(64 * 1024)
                if not chunk:
                    break
                try:
                    self.wfile.write(chunk)
                except BrokenPipeError:
                    break


class ThreadedTCPServer(socketserver.ThreadingMixIn, socketserver.TCPServer):
    allow_reuse_address = True
    daemon_threads = True


def main() -> None:
    parser = argparse.ArgumentParser(description="Local HTTP server to download Android APKs.")
    parser.add_argument("--port", type=int, default=8080, help="Port to listen on (default: 8080)")
    args = parser.parse_args()

    lan_ip = get_lan_ip()
    with ThreadedTCPServer(("0.0.0.0", args.port), ApkDownloadHandler) as httpd:
        print(f"APK server running on http://{lan_ip}:{args.port}/ (serving {BUILDS_DIR})", flush=True)
        httpd.serve_forever()


if __name__ == "__main__":
    main()
