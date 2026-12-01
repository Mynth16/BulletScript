namespace Corpus;

public static class P05_Pulses
{
    public static void Build(PatternBuilder b)
    {
        int orb = b.Bullet("orb", 2, 8, 5000, "orb_small");
        int center = b.Point("center", 0, 0);

        for (int n = 0; n <= 4; n++)
            for (int i = 0; i < 16; i++)
                b.Spawn(orb, center, (n % 2) * 11.25 + i * (360.0 / 16), n * 800);
    }
}
