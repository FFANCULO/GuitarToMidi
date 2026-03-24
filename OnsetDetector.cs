namespace GuitarToMidi;

public static class OnsetDetector
{
    /// <summary>
    /// Detects note onsets using spectral flux (energy difference between adjacent frames).
    /// Returns onset times in seconds.
    /// </summary>
    public static double[] Detect(float[] audio, int sampleRate,
        int frameSize = 1024, int hopSize = 512,
        double threshold = 1.5, double minOnsetGapMs = 50)
    {
        int minOnsetGapFrames = (int)(minOnsetGapMs / 1000.0 * sampleRate / hopSize);
        var energies = ComputeFrameEnergies(audio, frameSize, hopSize);
        var flux = ComputeSpectralFlux(energies);

        // Adaptive threshold: median + threshold * stddev
        double median = Median(flux);
        double stddev = StdDev(flux, median);
        double adaptiveThreshold = median + threshold * stddev;

        var onsetFrames = new List<int>();
        int lastOnset = -minOnsetGapFrames;

        for (int i = 1; i < flux.Length; i++)
        {
            if (flux[i] > adaptiveThreshold && i - lastOnset >= minOnsetGapFrames)
            {
                // Peak picking: must be local maximum
                bool isPeak = (i == flux.Length - 1 || flux[i] >= flux[i + 1])
                           && flux[i] > flux[i - 1];
                if (isPeak)
                {
                    onsetFrames.Add(i);
                    lastOnset = i;
                }
            }
        }

        return onsetFrames.Select(f => (double)f * hopSize / sampleRate).ToArray();
    }

    private static double[] ComputeFrameEnergies(float[] audio, int frameSize, int hopSize)
    {
        int numFrames = (audio.Length - frameSize) / hopSize + 1;
        var energies = new double[numFrames];

        for (int i = 0; i < numFrames; i++)
        {
            int offset = i * hopSize;
            double sum = 0;
            for (int j = 0; j < frameSize && offset + j < audio.Length; j++)
            {
                double s = audio[offset + j];
                sum += s * s;
            }
            energies[i] = sum / frameSize;
        }

        return energies;
    }

    private static double[] ComputeSpectralFlux(double[] energies)
    {
        var flux = new double[energies.Length];
        for (int i = 1; i < energies.Length; i++)
        {
            double diff = energies[i] - energies[i - 1];
            flux[i] = Math.Max(0, diff); // half-wave rectification
        }
        return flux;
    }

    private static double Median(double[] values)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 0
            ? (sorted[mid - 1] + sorted[mid]) / 2.0
            : sorted[mid];
    }

    private static double StdDev(double[] values, double mean)
    {
        double sum = values.Sum(v => (v - mean) * (v - mean));
        return Math.Sqrt(sum / values.Length);
    }
}
