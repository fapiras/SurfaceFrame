import argparse, pathlib, yaml, os, tempfile, shutil
parser = argparse.ArgumentParser(description="Prepara una copia della dashboard con vista Surface Frame.")
parser.add_argument("source", type=pathlib.Path)
parser.add_argument("output", type=pathlib.Path)
args = parser.parse_args()
source = args.source.resolve(strict=True)
output = args.output.resolve()
if source == output or output.exists():
    raise SystemExit("Scegli un file di destinazione nuovo, distinto dalla sorgente.")
raw = source.read_text(encoding="utf-8-sig")
try:
    doc = yaml.safe_load(raw)
except yaml.YAMLError as exc:
    raise SystemExit(f"Dashboard YAML non valida: {exc}")
if not isinstance(doc, dict) or not isinstance(doc.get("views"), list):
    raise SystemExit("Dashboard senza elenco views.")
if any(isinstance(v, dict) and v.get("path") == "surface-frame" for v in doc["views"]):
    raise SystemExit("La vista surface-frame è già presente.")
view = pathlib.Path(__file__).with_name("surface-frame-view.yaml").read_text(encoding="utf-8-sig")
parsed_view = yaml.safe_load(view)
if not isinstance(parsed_view, dict) or parsed_view.get("path") != "surface-frame":
    raise SystemExit("Vista Surface Frame non valida.")
lines = view.splitlines()
insert = "\n".join(("  - " if i == 0 else "    ") + line for i, line in enumerate(lines))
merged = raw.rstrip() + "\n" + insert + "\n"
checked = yaml.safe_load(merged)
if checked.get("views", [])[:-1] != doc["views"] or checked["views"][-1] != parsed_view:
    raise SystemExit("Verifica del merge fallita.")
output.parent.mkdir(parents=True, exist_ok=True)
with output.open("x", encoding="utf-8", newline="\n") as f:
    f.write(merged)
print(f"Copia creata: {output}")
