"""Score excerpts from a user-opened audio file using UPF's EffnetDiscogs model."""
import json
from pathlib import Path
import subprocess
import sys

import numpy as np
from essentia.standard import TensorflowPredictEffnetDiscogs


def main():
    runtime = Path(sys.prefix).parent
    labels = json.loads((runtime / "discogs-effnet-bs64-1.json").read_text())["classes"]
    model = TensorflowPredictEffnetDiscogs(
        graphFilename=str(runtime / "discogs-effnet-bs64-1.pb"),
        output="PartitionedCall:0", lastBatchMode="same", lastPatchMode="repeat")
    path = subprocess.check_output(["wslpath", "-u", sys.argv[1]], text=True).rstrip("\n")
    duration = float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries",
        "format=duration", "-of", "default=nw=1:nk=1", path], text=True))
    offsets = [0] if duration <= 24 else [max(0, duration*f-12) for f in (0.2, 0.5, 0.8)]
    sections = []
    for start in offsets:
        raw = subprocess.check_output(["ffmpeg", "-nostdin", "-v", "error", "-ss", str(start),
            "-i", path, "-t", "24", "-vn", "-ac", "1", "-ar", "16000", "-f", "f32le", "-"])
        signal = np.frombuffer(raw, dtype="<f4")
        if len(signal) >= 16000 and np.max(np.abs(signal)) > 0.001:
            sections.append(np.asarray(model(signal)).mean(axis=0))
    scores = np.mean(sections, axis=0) if sections else []
    ranked = sorted(zip(labels, scores), key=lambda pair: pair[1], reverse=True)
    print(json.dumps([{"style": style, "score": float(score)} for style, score in ranked[:8]
                      if np.isfinite(score) and score >= 0.1]))


if __name__ == "__main__":
    main()
