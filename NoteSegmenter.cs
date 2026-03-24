namespace GuitarToMidi;

public record DetectedNote(
    double StartTime,
    double EndTime,
    int MidiNote,
    int Velocity,
    double FrequencyHz,
    string NoteName);

public static class NoteSegmenter
{
    /// <summary>
    /// Groups CREPE pitch frames between onsets into discrete notes.
    /// Uses median pitch per segment for stability, RMS for velocity.
    /// </summary>
    public static List<DetectedNote> Segment(
        double[] onsetTimes,
        double[] pitchTimes,
        double[] frequencies,
        double[] confidences,
        float[] audio,
        int sampleRate,
        double confidenceThreshold = 0.5,
        double silenceThresholdDb = -40)
    {
        var notes = new List<DetectedNote>();
        double duration = (double)audio.Length / sampleRate;

        if (onsetTimes.Length == 0)
            return notes;

        // Build segment boundaries: onset[0]..onset[1], onset[1]..onset[2], ..., onset[n-1]..end
        var boundaries = new List<double>(onsetTimes) { duration };

        for (int i = 0; i < boundaries.Count - 1; i++)
        {
            double segStart = boundaries[i];
            double segEnd = boundaries[i + 1];

            // Collect pitch frames within this segment that pass confidence threshold
            var segFreqs = new List<double>();
            for (int f = 0; f < pitchTimes.Length; f++)
            {
                if (pitchTimes[f] >= segStart && pitchTimes[f] < segEnd
                    && confidences[f] >= confidenceThreshold
                    && frequencies[f] > 20) // ignore sub-bass noise
                {
                    segFreqs.Add(frequencies[f]);
                }
            }

            if (segFreqs.Count == 0)
                continue;

            // Median frequency for stability against outliers
            double medianFreq = Median(segFreqs);
            int midiNote = FreqToMidi(medianFreq);

            if (midiNote < 0 || midiNote > 127)
                continue;

            // RMS amplitude → velocity
            int startSample = (int)(segStart * sampleRate);
            int endSample = Math.Min((int)(segEnd * sampleRate), audio.Length);
            double rmsDb = ComputeRmsDb(audio, startSample, endSample);

            if (rmsDb < silenceThresholdDb)
                continue;

            // Map RMS dB to MIDI velocity (1-127)
            // Guitar DI typical range: -60dB to -6dB
            int velocity = (int)Math.Clamp((rmsDb + 60) / 54 * 127, 1, 127);
            string noteName = MidiToNoteName(midiNote);

            notes.Add(new DetectedNote(segStart, segEnd, midiNote, velocity, medianFreq, noteName));
        }

        return notes;
    }

    private static int FreqToMidi(double freq)
    {
        return (int)Math.Round(69 + 12 * Math.Log2(freq / 440.0));
    }

    private static string MidiToNoteName(int midi)
    {
        string[] names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
        int octave = midi / 12 - 1;
        int note = midi % 12;
        return $"{names[note]}{octave}";
    }

    private static double ComputeRmsDb(float[] audio, int start, int end)
    {
        if (start >= end) return -100;
        double sum = 0;
        for (int i = start; i < end; i++)
            sum += (double)audio[i] * audio[i];
        double rms = Math.Sqrt(sum / (end - start));
        return 20 * Math.Log10(Math.Max(rms, 1e-10));
    }

    private static double Median(List<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        int mid = sorted.Count / 2;
        return sorted.Count % 2 == 0
            ? (sorted[mid - 1] + sorted[mid]) / 2.0
            : sorted[mid];
    }
}
