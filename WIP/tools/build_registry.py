import sys, os, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
out = sys.argv[1]
mods = [m for m in ["visual_rows", "audio_rows"] if os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)), m + ".py"))]
lines = ["# KLEOS placeholder registry. One row per placeholder; tab-separated. Edit here or in KLEOS > Placeholders > Registry Window.",
         "# Drop the final file at the path (any listed extension; a folder of files = random variations) and it is used automatically.",
         "id\tcategory\timpact\tused_in\tpath\tstand_in\tspec\tprompt"]
seen = set()
for m in mods:
    mod = importlib.import_module(m)
    for (i, cat, imp, used, ext, stand, spec, prompt) in mod.rows:
        assert i not in seen, i
        seen.add(i)
        path = "Assets/_Project/Resources/Replace/" + mod.FOLDER[cat] + "/" + i + ext
        cells = [i, cat, str(imp), used, path, stand, spec, prompt]
        lines.append("\t".join(c.replace("\t", " ").replace("\n", " ") for c in cells))
open(out, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print(len(seen), "rows")
