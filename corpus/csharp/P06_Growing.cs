namespace Corpus;

public static class P06_Growing
{
    public static void Build(PatternBuilder b)
    {
        int orb = b.Bullet("orb", 2, 8, 4000, "orb_small");
        int center = b.Point("center", 0, 0);

        for (int i = 1; i <= 5; i++)
        {
            int count = i * 6;
            for (int k = 0; k < count; k++)
                b.Spawn(orb, center, k * (360.0 / count), i * 200);
        }
    }
}
