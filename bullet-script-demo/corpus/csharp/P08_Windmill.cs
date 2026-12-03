namespace Corpus;

public static class P08_Windmill
{
    public static void Build(PatternBuilder b)
    {
        int orb = b.Bullet("orb", 3, 8, 4000, "orb_small");
        int center = b.Point("center", 0, 0);

        for (int i = 0; i <= 3; i++)
        {
            for (int wave = 0; wave <= 18; wave++)
                for (int arm = 0; arm <= 3; arm++)
                    b.Spawn(orb, center, wave * 10 + arm * 90, (i * 36 + wave) * 50);

            for (int wave = 1; wave <= 17; wave++)
                for (int arm = 0; arm <= 3; arm++)
                    b.Spawn(orb, center, (18 - wave) * 10 + arm * 90, (i * 36 + 18 + wave) * 50);
        }
    }
}
