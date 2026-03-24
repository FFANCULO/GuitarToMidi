using GuitarToMidi;

if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine("""
        GuitarToMidi - Monophonic guitar audio to MIDI converter

        Usage: GuitarToMidi <input-audio> [options]

        Options:
          -o, --output <file>       Output MIDI file (default: <input>.mid)
          -m, --model <file>        Path to CREPE ONNX model (default: full.onnx)
          -c, --confidence <0-1>    Pitch confidence threshold (default: 0.5)
          -s, --silence <dB>        Silence threshold in dB (default: -40)
          -t, --tempo <bpm>         MIDI tempo in BPM (default: 120)
          --onset-threshold <val>   Onset detection sensitivity (default: 1.5, lower = more sensitive)
          --min-onset-gap <ms>      Minimum gap between onsets in ms (default: 50)
        """);
    return;
}

// Parse arguments
string inputFile = args[0];
string? outputFile = null;
string modelPath = "full.onnx";
double confidence = 0.5;
double silenceDb = -40;
int tempo = 120;
double onsetThreshold = 1.5;
double minOnsetGapMs = 50;

for (int i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "-o" or "--output":
            outputFile = args[++i]; break;
        case "-m" or "--model":
            modelPath = args[++i]; break;
        case "-c" or "--confidence":
            confidence = double.Parse(args[++i]); break;
        case "-s" or "--silence":
            silenceDb = double.Parse(args[++i]); break;
        case "-t" or "--tempo":
            tempo = int.Parse(args[++i]); break;
        case "--onset-threshold":
            onsetThreshold = double.Parse(args[++i]); break;
        case "--min-onset-gap":
            minOnsetGapMs = double.Parse(args[++i]); break;
    }
}

outputFile ??= Path.ChangeExtension(inputFile, ".mid");

if (!File.Exists(inputFile))
{
    Console.Error.WriteLine($"Input file not found: {inputFile}");
    return;
}

if (!File.Exists(modelPath))
{
    // Check next to the exe
    var exeDir = AppContext.BaseDirectory;
    var altPath = Path.Combine(exeDir, modelPath);
    if (File.Exists(altPath))
        modelPath = altPath;
    else
    {
        Console.Error.WriteLine($"CREPE model not found: {modelPath}");
        Console.Error.WriteLine("Download from: https://github.com/yqzhishen/onnxcrepe/tree/main/assets");
        return;
    }
}

// 1. Load audio
Console.WriteLine($"Loading: {inputFile}");
var (audio, sampleRate) = AudioLoader.Load(inputFile);
Console.WriteLine($"  {audio.Length / (double)sampleRate:F2}s, {sampleRate}Hz mono");

// 2. Pitch detection
Console.WriteLine($"Running CREPE pitch detection...");
using var crepe = new CrepeInference(modelPath);
var (times, frequencies, confidences) = crepe.Predict(audio, sampleRate);
Console.WriteLine($"  {times.Length} pitch frames");

// 3. Onset detection
Console.WriteLine("Detecting onsets...");
var onsets = OnsetDetector.Detect(audio, sampleRate,
    threshold: onsetThreshold, minOnsetGapMs: minOnsetGapMs);
Console.WriteLine($"  {onsets.Length} onsets");

// 4. Segment into notes
Console.WriteLine("Segmenting notes...");
var notes = NoteSegmenter.Segment(onsets, times, frequencies, confidences,
    audio, sampleRate, confidence, silenceDb);
Console.WriteLine($"  {notes.Count} notes extracted");

// 5. Write MIDI
Console.WriteLine($"Writing: {outputFile}");
MidiWriter.Write(notes, outputFile, tempo);

// Summary
Console.WriteLine();
Console.WriteLine("Note  | Start    | End      | Vel | Freq Hz");
Console.WriteLine("------+----------+----------+-----+--------");
foreach (var n in notes)
{
    Console.WriteLine(
        $"{n.NoteName,-5} | {n.StartTime,7:F3}s | {n.EndTime,7:F3}s | {n.Velocity,3} | {n.FrequencyHz,7:F1}");
}

Console.WriteLine();
Console.WriteLine("Done.");
