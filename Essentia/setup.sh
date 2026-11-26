set -eu
runtime="$HOME/.local/share/nyx-essentia"
mkdir -p "$runtime"
if ! command -v ffmpeg >/dev/null || ! python3 -m venv "$runtime/venv"; then
    sudo apt-get update
    sudo apt-get install -y ffmpeg python3-venv curl
fi
python3 -m venv "$runtime/venv"
"$runtime/venv/bin/pip" install --only-binary=:all: 'essentia-tensorflow==2.1b6.dev1438'
cd "$runtime"
for ext in pb json; do
    model="discogs-effnet-bs64-1.$ext"
    if [ ! -s "$model" ]; then
        "$runtime/venv/bin/python" -c 'import sys, urllib.request; urllib.request.urlretrieve("https://essentia.upf.edu/models/music-style-classification/discogs-effnet/"+sys.argv[1],sys.argv[1]+".part")' "$model"
        mv "$model.part" "$model"
    fi
done
"$runtime/venv/bin/python" - <<'PY'
import json
import numpy as np
from essentia.standard import TensorflowPredictEffnetDiscogs

with open("discogs-effnet-bs64-1.json") as metadata:
    classes = json.load(metadata)["classes"]
model = TensorflowPredictEffnetDiscogs(graphFilename="discogs-effnet-bs64-1.pb",
    output="PartitionedCall:0", lastBatchMode="same", lastPatchMode="repeat")
t = np.arange(4 * 16000, dtype=np.float32) / 16000
signal = (0.2 * np.sin(2 * np.pi * 440 * t)).astype(np.float32)
scores = np.asarray(model(signal))
if (len(classes) != 400 or scores.ndim != 2 or scores.shape[0] == 0
        or scores.shape[1] != len(classes) or not np.isfinite(scores).all()):
    raise RuntimeError("Discogs400 returned invalid predictions for the test signal")
print("Nyx Essentia verified: test audio produced 400 finite style scores per frame.")
PY
