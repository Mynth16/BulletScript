namespace Corpus;

public static class P01_Ring
{
    public static void Build(PatternBuilder b)
    {
        int orb = b.Bullet("orb", 2, 8, 5000, "orb_small");
        int center = b.Point("center", 0, 0);

        int count = 24;
        for (int i = 0; i < count; i++)
            b.Spawn(orb, center, i * (360.0 / count), 0);
    }
}
