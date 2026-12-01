namespace Corpus;

public static class P04_Spiral
{
    public static void Build(PatternBuilder b)
    {
        int orb = b.Bullet("orb", 2, 8, 5000, "orb_small");
        int center = b.Point("center", 0, 0);

        for (int i = 0; i <= 47; i++)
            b.Spawn(orb, center, i * 7.5, i * 50);
    }
}
