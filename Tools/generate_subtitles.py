#!/usr/bin/env python3
"""
Narzędzie transkrypcji napisów komentatora dla Unity 6 FPS (faster-whisper).

Użycie:
  python Tools/generate_subtitles.py
  python Tools/generate_subtitles.py --files Assets/Sounds/komentator.mp3 Assets/Sounds/another_wave.mp3
  python Tools/generate_subtitles.py --dir Assets/Sounds --model small --force

Domyślnie:
- Skanuje pliki głosowe komentatora w Assets/Sounds (pomijając efekty SFX typu sfx_*, pistol*, wooden_trap*).
- Nie nadpisuje wpisów z ustawionym "locked": true (chyba że podano --force).
- Zapisuje wynik do Assets/Resources/AnnouncerSubtitles.json w formacie zgodnym z Unity JsonUtility.
"""

import argparse
import json
import os
import re
import sys
from pathlib import Path
from typing import Dict, List

DEFAULT_CONTEXT_PROMPT = (
    "Arena announcer commentary for a fast-paced zombie FPS survival game: "
    "Ladies and gentlemen, round one, another wave incoming, supply crate, arena gods, "
    "floor trap, taking heavy hits, contender, bleeding out, spectacular, unbelievable, carnage."
)

SFX_IGNORE_PREFIXES = (
    "sfx_",
    "pistol",
    "rifle",
    "wooden_trap",
    "player_footstep",
    "player_land",
)


def is_announcer_candidate(path: Path) -> bool:
    if path.suffix.lower() not in (".mp3", ".wav", ".ogg"):
        return False
    stem = path.stem.lower()
    for prefix in SFX_IGNORE_PREFIXES:
        if stem.startswith(prefix):
            return False
    return True


def clean_transcript(text: str) -> str:
    text = re.sub(r"\s+", " ", text).strip()
    text = text.replace(" - ", " — ")
    if text and text[-1] not in ".!?":
        text += "!"
    return text


def load_audio_16k_mono(path: Path):
    """Dekoduje plik audio (.mp3/.wav/.ogg) przez PyAV do tablicy float32 16kHz mono (kompatybilne z PyAV 14–16+)."""
    import av
    import numpy as np

    chunks = []
    with av.open(str(path)) as container:
        resampler = av.audio.resampler.AudioResampler(format="fltp", layout="mono", rate=16000)
        for frame in container.decode(audio=0):
            for resampled in resampler.resample(frame):
                chunks.append(resampled.to_ndarray().reshape(-1))
        for resampled in resampler.resample(None):
            chunks.append(resampled.to_ndarray().reshape(-1))

    if not chunks:
        return np.zeros(0, dtype=np.float32)
    return np.concatenate(chunks).astype(np.float32)


def load_existing(json_path: Path) -> Dict[str, dict]:
    if not json_path.exists():
        return {}
    try:
        data = json.loads(json_path.read_text(encoding="utf-8"))
        return {e["clipName"]: e for e in data.get("entries", []) if "clipName" in e}
    except Exception as exc:
        print(f"[WARN] Nie udało się odczytać {json_path}: {exc}", file=sys.stderr)
        return {}


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate Unity announcer subtitles via faster-whisper.")
    parser.add_argument("--dir", default="Assets/Sounds", help="Folder do skanowania (domyślnie Assets/Sounds).")
    parser.add_argument("--files", nargs="*", help="Konkretne pliki audio do transkrypcji.")
    parser.add_argument("--output", default="Assets/Resources/AnnouncerSubtitles.json", help="Ścieżka wyjściowego JSON.")
    parser.add_argument("--model", default="base.en", help="Model faster-whisper (np. tiny.en, base.en, small.en, small).")
    parser.add_argument("--language", default="en", help="Kod języka (np. en, pl) lub 'auto'.")
    parser.add_argument("--force", action="store_true", help="Nadpisz nawet wpisy z locked=true.")
    args = parser.parse_args()

    try:
        from faster_whisper import WhisperModel
    except ImportError:
        print("[ERROR] Brak biblioteki faster-whisper. Zainstaluj: python -m pip install faster-whisper", file=sys.stderr)
        return 1

    root = Path.cwd()
    targets: List[Path] = []
    if args.files:
        for f in args.files:
            p = Path(f)
            if p.exists():
                targets.append(p)
            else:
                print(f"[WARN] Pominięto nieistniejący plik: {f}", file=sys.stderr)
    else:
        scan_dir = root / args.dir
        if scan_dir.exists():
            for p in sorted(scan_dir.rglob("*")):
                if p.is_file() and is_announcer_candidate(p):
                    targets.append(p)

    if not targets:
        print("[INFO] Nie znaleziono plików audio komentatora do transkrypcji.")
        return 0

    out_path = root / args.output
    out_path.parent.mkdir(parents=True, exist_ok=True)
    existing = load_existing(out_path)

    print(f"[INFO] Ładowanie modelu faster-whisper '{args.model}' (CPU int8)...")
    model = WhisperModel(args.model, device="cpu", compute_type="int8")

    lang = None if args.language.lower() == "auto" else args.language

    for audio_path in targets:
        clip_name = audio_path.stem
        rel_path = os.path.relpath(audio_path, root).replace("\\", "/")
        prev = existing.get(clip_name)

        audio_np = load_audio_16k_mono(audio_path)
        segments, _info = model.transcribe(
            audio_np,
            language=lang,
            initial_prompt=DEFAULT_CONTEXT_PROMPT,
            beam_size=5,
            vad_filter=False,
        )
        raw_text = " ".join(seg.text.strip() for seg in segments).strip()
        cleaned = clean_transcript(raw_text)

        if prev and prev.get("locked", False) and not args.force:
            prev["detectedText"] = raw_text
            prev["filePath"] = rel_path
            print(f"[LOCKED] {clip_name}: detected='{raw_text}' | kept='{prev.get('subtitleText', '')}'")
        else:
            existing[clip_name] = {
                "clipName": clip_name,
                "filePath": rel_path,
                "detectedText": raw_text,
                "subtitleText": cleaned,
                "locked": prev.get("locked", False) if prev else False,
            }
            print(f"[OK] {clip_name}: detected='{raw_text}' -> subtitle='{cleaned}'")

    ordered = [existing[k] for k in sorted(existing.keys(), key=str.lower)]
    payload = {"entries": ordered}
    out_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[DONE] Zapisano {len(ordered)} wpisów do {args.output}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
