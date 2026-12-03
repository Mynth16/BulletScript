namespace Corpus;

public static class P09_TwoPhase
{
    public static void Build(PatternBuilder b)
    {
        double gap = 1000;
        int orb = b.Bullet("orb", 2, 8, 5000, "orb_small");
        int center = b.Point("center", 0, 0);
        double clock = 0;

        for (int i = 0; i < 24; i++)
            b.Spawn(orb, center, i * (360.0 / 24), clock);

        clock += gap;
        for (int i = 0; i <= 23; i++)
            b.Spawn(orb, center, i * 15, clock + i * 40);
    }
}
