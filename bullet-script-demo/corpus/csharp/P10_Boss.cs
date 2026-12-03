namespace Corpus;

public static class P10_Boss
{
    public static void Build(PatternBuilder b)
    {
        double baseSpeed = 2;
        double gap = 500;
        int orb = b.Bullet("orb", baseSpeed, 8, 4000, "orb_small");
        int fast = b.Bullet("fast_orb", baseSpeed * 1.5, 6, 3000, "orb_small");
        int center = b.Point("center", 0, 0);
        int left = b.Point("left", -50, 0);
        double clock = 0;

        for (int i = 0; i < 5; i++)
            b.Spawn(orb, left, 60 + i * (60.0 / 5), clock);

        clock += gap;
        for (int i = 0; i < 24; i++)
            b.Spawn(orb, center, i * (360.0 / 24), clock);

        clock += gap * 2;
        for (int i = 0; i <= 7; i++)
            b.Spawn(fast, center, i * 45, clock + i * 100);
        for (int w = 0; w <= 3; w++)
        {
            int count = 8 + w * 4;
            for (int i = 0; i < count; i++)
                b.Spawn(orb, center, w * 9 + i * (360.0 / count), clock + 1000 + w * 250);
        }
    }
}
