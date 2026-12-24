namespace SotfChristmas;

/// <summary>
/// Renders three carols as a soft music box into a WAV file. The tunes are in the public domain
/// (Silent Night 1818, Jingle Bells 1857, Deck the Halls: traditional) and the recording is made here, so nothing is licensed.
/// </summary>
public static class CarolSynth
{
    private const int Rate = 32000;

    // "note+octave:beats", chords one letter per half bar
    public sealed record Carol(string Name, float Bpm, float BeatsPerChord, string Notes, string Chords);

    public static readonly Carol[] Carols =
    {
        new("Silent Night", 84f, 3f,
            "G4:1.5 A4:.5 G4:1 E4:3 G4:1.5 A4:.5 G4:1 E4:3 D5:2 D5:1 B4:3 C5:2 C5:1 G4:3 " +
            "A4:2 A4:1 C5:1.5 B4:.5 A4:1 G4:1.5 A4:.5 G4:1 E4:3 A4:2 A4:1 C5:1.5 B4:.5 A4:1 G4:1.5 A4:.5 G4:1 E4:3 " +
            "D5:2 D5:1 F5:1.5 D5:.5 B4:1 C5:3 E5:3 C5:1 G4:1 E4:1 G4:1.5 F4:.5 D4:1 C4:6",
            "CCCC GGCC FFCC FFCC GGCC CGCC"),
        new("Jingle Bells", 150f, 4f,
            "E4:1 E4:1 E4:2 E4:1 E4:1 E4:2 E4:1 G4:1 C4:1.5 D4:.5 E4:4 " +
            "F4:1 F4:1 F4:1.5 F4:.5 F4:1 E4:1 E4:1 E4:.5 E4:.5 E4:1 D4:1 D4:1 E4:1 D4:2 G4:2 " +
            "E4:1 E4:1 E4:2 E4:1 E4:1 E4:2 E4:1 G4:1 C4:1.5 D4:.5 E4:4 " +
            "F4:1 F4:1 F4:1.5 F4:.5 F4:1 E4:1 E4:1 E4:.5 E4:.5 G4:1 G4:1 F4:1 D4:1 C4:4",
            "CCCC FCGG CCCC FCGC"),
        new("Deck the Halls", 132f, 2f,
            "G5:1.5 F5:.5 E5:1 D5:1 C5:1 D5:1 E5:1 C5:1 D5:.5 E5:.5 F5:.5 D5:.5 E5:1.5 D5:.5 C5:1 B4:1 C5:2 " +
            "G5:1.5 F5:.5 E5:1 D5:1 C5:1 D5:1 E5:1 C5:1 D5:.5 E5:.5 F5:.5 D5:.5 E5:1.5 D5:.5 C5:1 B4:1 C5:2 " +
            "D5:1.5 E5:.5 F5:1 D5:1 E5:1.5 F5:.5 G5:1 D5:1 E5:.5 F#5:.5 G5:1 A5:.5 B5:.5 C6:1 B5:1 A5:1 G5:2 " +
            "G5:1.5 F5:.5 E5:1 D5:1 C5:1 D5:1 E5:1 C5:1 A5:.5 A5:.5 A5:.5 A5:.5 G5:1.5 F5:.5 E5:1 D5:1 C5:2",
            "CCCC GCGC CCCC GCGC GGCG CCGG CCCC FCGC"),
    };

    public static void Render(string file)
    {
        const float gap = 2.5f;
        float seconds = Carols.Sum(c => Parse(c.Notes).Sum(n => n.beats) * 60f / c.Bpm + gap) + 2f;
        var mix = new float[(int)(seconds * Rate)];
        float at = 0.5f;
        foreach (var carol in Carols)
        {
            float beat = 60f / carol.Bpm, t = at;
            foreach (var (midi, beats) in Parse(carol.Notes))
            {
                Pluck(mix, t, midi + 12, 0.30f);
                t += beats * beat;
            }
            float end = t;
            t = at;
            foreach (char chord in carol.Chords.Where(char.IsLetter))
            {
                int root = chord switch { 'C' => 48, 'F' => 53, _ => 43 };
                float step = beat * carol.BeatsPerChord / 3f;
                Pluck(mix, t, root + 12, 0.13f);
                Pluck(mix, t + step, root + 16, 0.08f);
                Pluck(mix, t + step * 2f, root + 19, 0.08f);
                t += beat * carol.BeatsPerChord;
            }
            at = end + gap;
        }
        Write(file, mix);
    }

    public static List<(int midi, float beats)> Parse(string notes) =>
        notes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n =>
        {
            var parts = n.Split(':');
            int octave = parts[0][^1] - '0';
            int semitone = "C D EF G A B".IndexOf(parts[0][0]) + (parts[0].Contains('#') ? 1 : 0);
            return (12 * (octave + 1) + semitone, float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        }).ToList();

    private static void Pluck(float[] mix, float start, int midi, float level)
    {
        double w = 2.0 * Math.PI * 440.0 * Math.Pow(2.0, (midi - 69) / 12.0) / Rate;
        int from = (int)(start * Rate), length = (int)(2.2f * Rate);
        for (int i = 0; i < length && from + i < mix.Length; i++)
        {
            double t = i / (double)Rate;
            double attack = Math.Min(1.0, t / 0.004);
            double s = Math.Sin(w * i) * Math.Exp(-2.6 * t) + 0.35 * Math.Sin(2.0 * w * i) * Math.Exp(-4.5 * t) + 0.12 * Math.Sin(5.4 * w * i) * Math.Exp(-14.0 * t);
            mix[from + i] += (float)(s * attack * level * Math.Min(1.0, (length - i) / (0.1 * Rate)));
        }
    }

    private static void Write(string file, float[] mix)
    {
        float scale = 0.8f / Math.Max(0.01f, mix.Max(Math.Abs));
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var tmp = file + ".tmp"; // a half-written file must never look finished
        using (var w = new BinaryWriter(File.Create(tmp)))
        {
            int bytes = mix.Length * 2;
            w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data"u8); w.Write(bytes);
            foreach (var s in mix) w.Write((short)(s * scale * short.MaxValue));
        }
        File.Move(tmp, file, true);
    }
}
