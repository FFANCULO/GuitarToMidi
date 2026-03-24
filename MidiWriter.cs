using Melanchall.DryWetMidi.Common;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;

namespace GuitarToMidi;

public static class MidiWriter
{
    /// <summary>
    /// Writes detected notes to a MIDI file.
    /// Uses clean electric guitar (program 27) as the instrument.
    /// </summary>
    public static void Write(List<DetectedNote> notes, string outputPath, int tempo = 120)
    {
        var midiFile = new MidiFile();
        var trackChunk = new TrackChunk();
        midiFile.Chunks.Add(trackChunk);

        using var notesManager = trackChunk.ManageNotes();
        var tempoMap = TempoMap.Create(Tempo.FromBeatsPerMinute(tempo));

        // Set instrument: clean electric guitar
        trackChunk.Events.Add(new ProgramChangeEvent((SevenBitNumber)27));

        foreach (var note in notes)
        {
            var startTime = TimeConverter.ConvertFrom(
                new MetricTimeSpan((long)(note.StartTime * 1_000_000)),
                tempoMap);

            var noteDuration = TimeConverter.ConvertFrom(
                new MetricTimeSpan((long)((note.EndTime - note.StartTime) * 1_000_000)),
                tempoMap);

            if (noteDuration < 1) noteDuration = 1;

            notesManager.Objects.Add(new Melanchall.DryWetMidi.Interaction.Note(
                (SevenBitNumber)note.MidiNote,
                noteDuration,
                startTime)
            {
                Velocity = (SevenBitNumber)note.Velocity
            });
        }

        notesManager.SaveChanges();

        // Set tempo
        using var tempoManager = midiFile.ManageTempoMap();
        tempoManager.SetTempo(0, Tempo.FromBeatsPerMinute(tempo));
        tempoManager.SaveChanges();

        midiFile.Write(outputPath, overwriteFile: true);
    }
}
