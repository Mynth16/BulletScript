namespace Corpus;

public static class P03_SpeedRings
{
    public static void Build(PatternBuilder b)
    {
        int orb = b.Bullet("orb", 2, 8, 5000, "orb_small");
        int center = b.Point("center", 0, 0);

        for (int r = 0; r <= 3; r++)
            for (int i = 0; i < 24; i++)
                b.Spawn(orb, center, i * (360.0 / 24), r * 150, 1.5 + r * 0.75);
    }
}
