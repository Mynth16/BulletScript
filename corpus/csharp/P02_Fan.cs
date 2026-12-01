namespace Corpus;

public static class P02_Fan
{
    public static void Build(PatternBuilder b)
    {
        int orb = b.Bullet("orb", 2.5, 8, 5000, "orb_small");
        int left = b.Point("left", -50, 0);

        int count = 7;
        double spread = 90;
        for (int i = 0; i < count; i++)
            b.Spawn(orb, left, 45 + i * (spread / count), 0);
    }
}
