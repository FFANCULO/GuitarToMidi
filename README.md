# GuitarToMidi

Converts monophonic guitar audio to MIDI using the CREPE neural pitch detection model running via ONNX Runtime in C#. No Python required at runtime.

## How It Works

1. **Audio Loading** — NAudio loads any common audio format (wav, mp3, aiff, etc.) and resamples to 16kHz mono
2. **Pitch Detection** — CREPE CNN model runs via ONNX Runtime, producing per-frame pitch estimates at 10ms resolution with confidence scores
3. **Onset Detection** — Energy-based onset detector with adaptive thresholding identifies note boundaries
4. **Note Segmentation** — Pitch frames between onsets are grouped into discrete notes using median pitch (for stability) and RMS amplitude (for velocity)
5. **MIDI Export** — Notes are written to a standard MIDI file via DryWetMidi

## Prerequisites

- .NET 10 SDK
- CREPE ONNX model file (see below)

## Getting the CREPE Model

Download a pre-exported ONNX model from the [onnxcrepe](https://github.com/yqzhishen/onnxcrepe) project. The model files are in the `assets/` directory of that repo.

| Model | Size | Accuracy |
|-------|------|----------|
| `full.onnx` | ~82MB | Best — use this for maximum accuracy |
| `large.onnx` | ~20MB | Very good |
| `medium.onnx` | ~5MB | Good |
| `small.onnx` | ~1.3MB | Decent |
| `tiny.onnx` | ~330KB | Fast but less accurate |

Place the `.onnx` file either:
- In the working directory where you run the tool, or
- Next to the compiled executable, or
- Specify the path explicitly with `--model`

## Building

```
cd C:\Users\peter\source\repos\GuitarToMidi
dotnet build
```

## Usage

```
GuitarToMidi <input-audio> [options]
```

### Basic Examples

```bash
# Simplest usage — outputs mymelody.mid alongside the input
dotnet run -- mymelody.wav

# Specify output file and tempo
dotnet run -- mymelody.wav -o output.mid -t 100

# Use a specific model file
dotnet run -- mymelody.wav --model C:\models\full.onnx
```

### Options

| Option | Default | Description |
|--------|---------|-------------|
| `-o, --output <file>` | `<input>.mid` | Output MIDI file path |
| `-m, --model <file>` | `full.onnx` | Path to CREPE ONNX model |
| `-c, --confidence <0-1>` | `0.5` | Pitch confidence threshold — higher values reject uncertain pitches |
| `-s, --silence <dB>` | `-40` | Silence threshold in dB — segments quieter than this are ignored |
| `-t, --tempo <bpm>` | `120` | MIDI file tempo in BPM |
| `--onset-threshold <val>` | `1.5` | Onset detection sensitivity — **lower = more sensitive** (detects more note starts) |
| `--min-onset-gap <ms>` | `50` | Minimum time between detected onsets in milliseconds |

### Tuning for Your Playing Style

**Fast picked passages** — Lower the onset threshold and minimum gap:
```bash
dotnet run -- shred.wav --onset-threshold 1.0 --min-onset-gap 30
```

**Legato / smooth lines** — Raise the onset threshold so hammer-ons and pull-offs don't trigger new notes:
```bash
dotnet run -- legato.wav --onset-threshold 2.0 --min-onset-gap 80
```

**Noisy recording** — Raise both confidence and silence thresholds to filter out garbage:
```bash
dotnet run -- noisy.wav -c 0.7 -s -30
```

**Clean DI signal** — Lower confidence threshold to catch every note:
```bash
dotnet run -- clean_di.wav -c 0.3 -s -50
```

## Output

The tool prints a note-by-note summary table:

```
Note  | Start    | End      | Vel | Freq Hz
------+----------+----------+-----+--------
E4    |   0.120s |   0.450s |  95 |   329.6
G4    |   0.450s |   0.780s |  88 |   392.0
A4    |   0.780s |   1.200s | 102 |   440.0
```

## Best Results

- **Use a clean DI signal** — no distortion, no reverb, no effects
- **Monophonic only** — one note at a time, no chords
- **Close-mic or direct input** — minimise room ambience
- **Moderate tempo** — very fast passages may need onset threshold tuning
- Guitar range (E2–E6) sits comfortably within CREPE's detection range (C1–B7)

## Dependencies

| Package | Purpose |
|---------|---------|
| `Microsoft.ML.OnnxRuntime` | Runs the CREPE CNN model |
| `NAudio` | Audio file loading and resampling |
| `Melanchall.DryWetMidi` | MIDI file creation |
