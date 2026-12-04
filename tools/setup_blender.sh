#!/usr/bin/env bash
# Creates .venv (Python 3.13) with bpy==5.3.0 + pytest; verifies Rigify ships with it. Idempotent.
set -euo pipefail
cd "$(dirname "$0")/.."

PY=.venv/bin/python
if [ -x "$PY" ] && "$PY" -c "import bpy" 2>/dev/null; then
  echo "bpy already installed in .venv, skipping install"
else
  [ -x .venv/bin/python ] || /usr/bin/python3.13 -m venv .venv
  .venv/bin/pip install --quiet bpy==5.3.0 pytest==8.4.2
fi
.venv/bin/pip install --quiet pytest==8.4.2

RIGIFY=$(compgen -G ".venv/lib/python3.13/site-packages/bpy/*/scripts/addons_core/rigify" | head -n1 || true)
if [ -z "$RIGIFY" ] || [ ! -d "$RIGIFY" ]; then
  echo "ERROR: addons_core/rigify not found inside installed bpy package" >&2
  exit 1
fi
echo "bpy $("$PY" -c 'import bpy; print(bpy.app.version_string)'), rigify: $RIGIFY"
