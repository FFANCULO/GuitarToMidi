using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace GuitarToMidi;

public sealed class CrepeInference : IDisposable
{
    private const int FrameSize = 1024;
    private const int DefaultHopSize = 160; // 10ms at 16kHz
    private const int NumBins = 360;
    private const double CentsOffset = 1997.3794084376191;
    private const double ReferenceFreqHz = 10.0;
    private const int WeightedWindowHalf = 4; // ±4 bins for weighted average

    private readonly InferenceSession _session;

    public CrepeInference(string modelPath)
    {
        var options = new SessionOptions();
        options.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL;
        _session = new InferenceSession(modelPath, options);
    }

    /// <summary>
    /// Runs CREPE pitch detection on audio samples (16kHz mono float[]).
    /// Returns per-frame results: time (seconds), frequency (Hz), confidence (0-1).
    /// </summary>
    public (double[] Times, double[] Frequencies, double[] Confidences) Predict(
        float[] audio, int sampleRate, int hopSize = DefaultHopSize)
    {
        var frames = ExtractFrames(audio, hopSize);
        int frameCount = frames.Count;

        var times = new double[frameCount];
        var frequencies = new double[frameCount];
        var confidences = new double[frameCount];

        // Process in batches for efficiency
        const int batchSize = 128;
        for (int batchStart = 0; batchStart < frameCount; batchStart += batchSize)
        {
            int currentBatch = Math.Min(batchSize, frameCount - batchStart);
            var inputTensor = new DenseTensor<float>(new[] { currentBatch, FrameSize });

            for (int i = 0; i < currentBatch; i++)
            {
                var frame = frames[batchStart + i];
                for (int j = 0; j < FrameSize; j++)
                    inputTensor[i, j] = frame[j];
            }

            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("frames", inputTensor)
            };

            using var results = _session.Run(inputs);
            var output = results.First().AsTensor<float>();

            for (int i = 0; i < currentBatch; i++)
            {
                int frameIndex = batchStart + i;
                times[frameIndex] = (double)frameIndex * hopSize / sampleRate;

                var activations = new float[NumBins];
                for (int b = 0; b < NumBins; b++)
                    activations[b] = output[i, b];

                (frequencies[frameIndex], confidences[frameIndex]) = DecodePitch(activations);
            }
        }

        return (times, frequencies, confidences);
    }

    private static List<float[]> ExtractFrames(float[] audio, int hopSize)
    {
        var frames = new List<float[]>();
        int halfFrame = FrameSize / 2;

        // Pad audio so first frame is centered at t=0
        var padded = new float[audio.Length + FrameSize];
        Array.Copy(audio, 0, padded, halfFrame, audio.Length);

        for (int center = 0; center < audio.Length; center += hopSize)
        {
            var frame = new float[FrameSize];
            Array.Copy(padded, center, frame, 0, FrameSize);
            frames.Add(frame);
        }

        return frames;
    }

    private static (double Frequency, double Confidence) DecodePitch(float[] activations)
    {
        // Find argmax
        int peakBin = 0;
        float peakVal = activations[0];
        for (int i = 1; i < NumBins; i++)
        {
            if (activations[i] > peakVal)
            {
                peakVal = activations[i];
                peakBin = i;
            }
        }

        double confidence = peakVal;

        // Weighted average of cents values around the peak
        int windowStart = Math.Max(0, peakBin - WeightedWindowHalf);
        int windowEnd = Math.Min(NumBins - 1, peakBin + WeightedWindowHalf);

        double weightedCents = 0;
        double weightSum = 0;

        for (int i = windowStart; i <= windowEnd; i++)
        {
            double cents = i * 20.0 + CentsOffset;
            double weight = activations[i];
            weightedCents += cents * weight;
            weightSum += weight;
        }

        if (weightSum < 1e-10)
            return (0.0, 0.0);

        double avgCents = weightedCents / weightSum;
        double frequency = ReferenceFreqHz * Math.Pow(2.0, avgCents / 1200.0);

        return (frequency, confidence);
    }

    public void Dispose() => _session.Dispose();
}
