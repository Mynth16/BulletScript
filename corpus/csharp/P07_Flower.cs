namespace Corpus;

public static class P07_Flower
{
    public static void Build(PatternBuilder b)
    {
        int petals = 6;
        int rings = 4;
        int orb = b.Bullet("orb", 2, 8, 5000, "orb_small");
        int center = b.Point("center", 0, 0);

        for (int r = 0; r < rings; r++)
            for (int p = 0; p < petals; p++)
                for (int k = 0; k < 3; k++)
                    b.Spawn(orb, center, p * (360.0 / petals) + r * 10 + k * (24.0 / 3), r * 120, 1.5 + r * 0.5);
    }
}
