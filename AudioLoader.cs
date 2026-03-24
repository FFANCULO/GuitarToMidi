using NAudio.Wave;

namespace GuitarToMidi;

public static class AudioLoader
{
    private const int TargetSampleRate = 16000;

    /// <summary>
    /// Loads any audio file NAudio supports (wav, mp3, aiff, etc.),
    /// converts to mono 16kHz, and returns the samples as float[].
    /// </summary>
    public static (float[] Samples, int SampleRate) Load(string filePath)
    {
        using var reader = new AudioFileReader(filePath);

        // Resample to 16kHz if needed
        ISampleProvider source = reader;
        if (reader.WaveFormat.SampleRate != TargetSampleRate)
        {
            var resampler = new MediaFoundationResampler(reader, TargetSampleRate);
            resampler.ResamplerQuality = 60; // max quality
            source = resampler.ToSampleProvider();
        }

        // Convert to mono if stereo
        if (source.WaveFormat.Channels > 1)
            source = source.ToMono();

        // Read all samples
        var samples = new List<float>();
        var buffer = new float[TargetSampleRate]; // 1 second chunks
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < read; i++)
                samples.Add(buffer[i]);
        }

        return (samples.ToArray(), TargetSampleRate);
    }
}
