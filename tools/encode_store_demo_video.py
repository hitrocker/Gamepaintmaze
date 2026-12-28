#!/usr/bin/env python3
"""Encode StoreDemoVideoCapture JPEG frames into a Play Console demo MP4."""

from __future__ import annotations

import argparse
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_FRAMES = ROOT / "StoreAssets" / "Demo" / "frames"
DEFAULT_OUTPUT = ROOT / "StoreAssets" / "Demo" / "PaintMaze_play_console_demo.mp4"
FRAME_PATTERN = "frame_%06d.bmp"
CAPTURE_FPS = 15


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--frames",
        type=Path,
        default=DEFAULT_FRAMES,
        help="Directory containing frame_000000.bmp …",
    )
    parser.add_argument(
        "--output",
        type=Path,
        default=DEFAULT_OUTPUT,
        help="Output MP4 path",
    )
    parser.add_argument(
        "--fps",
        type=int,
        default=CAPTURE_FPS,
        help="Frame rate used during capture",
    )
    args = parser.parse_args()

    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        print(
            "ffmpeg not found on PATH. Install with: brew install ffmpeg",
            file=sys.stderr,
        )
        return 1

    frames_dir = args.frames.resolve()
    first = frames_dir / "frame_000000.bmp"
    if not first.is_file():
        print(f"Missing first frame: {first}", file=sys.stderr)
        return 1

    frame_count = len(sorted(frames_dir.glob("frame_*.bmp")))
    if frame_count < CAPTURE_FPS:
        print(
            f"Too few frames ({frame_count}) in {frames_dir}",
            file=sys.stderr,
        )
        return 1

    output = args.output.resolve()
    output.parent.mkdir(parents=True, exist_ok=True)

    # Unity WriteBitmap emits standard bottom-up BMPs that ffmpeg reads correctly.
    cmd = [
        ffmpeg,
        "-y",
        "-framerate",
        str(args.fps),
        "-i",
        str(frames_dir / FRAME_PATTERN),
        "-c:v",
        "libx264",
        "-pix_fmt",
        "yuv420p",
        "-crf",
        "23",
        "-movflags",
        "+faststart",
        str(output),
    ]
    print(" ".join(cmd))
    result = subprocess.run(cmd, check=False)
    if result.returncode != 0:
        return result.returncode

    size_mb = output.stat().st_size / (1024 * 1024)
    duration = frame_count / float(args.fps)
    print(
        f"Wrote {output} ({size_mb:.1f} MB, ~{duration:.1f}s, {frame_count} frames)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
