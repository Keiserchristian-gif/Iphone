"""Kommandozeile: `scan2cad convert <auftrag.json>`."""
import argparse
import json
import sys
import traceback

from scan2cad import __version__
from scan2cad.pipeline import error_result, run_job


def _emit(result: dict) -> int:
    sys.stdout.write(json.dumps(result, ensure_ascii=False) + "\n")
    sys.stdout.flush()
    return 0 if result["ok"] else 1


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="scan2cad")
    parser.add_argument("--version", action="version", version=__version__)
    sub = parser.add_subparsers(dest="command", required=True)
    conv = sub.add_parser("convert", help="Auftrag (JSON-Datei) ausführen")
    conv.add_argument("job", help="Pfad der Auftragsdatei")
    args = parser.parse_args(argv)

    try:
        with open(args.job, encoding="utf-8") as fh:
            job = json.load(fh)
    except (OSError, ValueError) as exc:
        return _emit(error_result(
            "invalid_job", f"Der Auftrag konnte nicht gelesen werden: {exc}"))

    try:
        return _emit(run_job(job))
    except Exception:  # unerwartet: Traceback nur auf stderr
        traceback.print_exc(file=sys.stderr)
        return _emit(error_result(
            "internal_error", "Unerwarteter Fehler in der Engine. Details auf stderr."))


if __name__ == "__main__":
    sys.exit(main())
