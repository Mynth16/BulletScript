// Shared by every C# baseline pattern and excluded from the per-pattern LOC count.
// It is the C# equivalent of the runtime executor's spawn call: one Spawn() per bullet.
using System;
using System.Collections.Generic;

namespace Corpus;

public readonly record struct BulletDef(string Name, double Speed, double Size, double LifetimeMs, string Sprite);
public readonly record struct PointDef(string Name, double X, double Y);
public readonly record struct SpawnEvent(int BulletId, int PointId, double AngleDeg, double DelayMs, double Speed);

public sealed class PatternBuilder
{
    public List<BulletDef> Bullets { get; } = new();
    public List<PointDef> Points { get; } = new();
    public List<SpawnEvent> Events { get; } = new();

    public int Bullet(string name, double speed, double size, double lifetimeMs, string sprite)
    {
        Bullets.Add(new BulletDef(name, speed, size, lifetimeMs, sprite));
        return Bullets.Count - 1;
    }

    public int Point(string name, double x, double y)
    {
        Points.Add(new PointDef(name, x, y));
        return Points.Count - 1;
    }

    // angleDeg is Godot convention (0 = right, 90 = down). speed < 0 means "use the bullet's own speed".
    public void Spawn(int bullet, int point, double angleDeg, double delayMs, double speed = -1)
    {
        double a = angleDeg % 360.0;
        if (a < 0) a += 360.0;
        Events.Add(new SpawnEvent(bullet, point, a, delayMs, speed < 0 ? Bullets[bullet].Speed : speed));
    }
}
