using SoulsFormats;
using System.Numerics;
partial class Program
{
    static List<string> spawnDump = new() { "Арена;Точка;X;Y;Z;Запасная точка" };
    static Vector3[] Ring(Arena d, int t, int count = 8)
    {
        float[] length = [12.5f, 11.5f, 10.7f, 10.3f, 12f, 10.0f, 11.0f, 14.0f], width = [12f, 12.5f, 10.6f, 8.8f, 12.8f, 10.0f, 11.0f, 14.0f];
        var fwd = Vector3.Normalize(new Vector3(d.Center.X - d.Start.X, 0, d.Center.Z - d.Start.Z));
        var side = new Vector3(-fwd.Z, 0, fwd.X);
        return Enumerable.Range(0, count).Select(k =>
        {
            float rad = MathF.PI * k / (count / 2);
            var p = d.Start + fwd * (length[t] * MathF.Cos(rad)) + side * (width[t] * MathF.Sin(rad));
            p.Y = d.AshTier > 0 ? d.Start.Y : t switch
            {
                0 => 431.28f,
                1 => -1735.12f,
                2 => 65.49f,
                3 => -505.08f,
                4 => 52.32f - (p.Z - 478) * 0.055f,
                5 => 35.1f + (p.Z + 44) * 0.213f,
                6 => 149.82f,
                7 => -105.72f,
                _ => throw new ArgumentOutOfRangeException(nameof(t))
            };
            return p;
        }).ToArray();
    }
    static int Zone(Arena d, int i) => d.Base + 4800 + i % 8;
    static void AddZones(MSBE a, Arena d, int t, Vector3[] points)
    {
        var template = Map(hub).Regions.Others.Single(x => x.EntityID == 11102766);
        for (int k = 0; k < 8; k++)
        {
            var r = (MSBE.Region.Other)template.DeepCopy();
            r.EntityID = (uint)Zone(d, k);
            r.Name = "GB_Spawn_" + k;
            r.Position = points[k];
            r.Rotation = Turn(d.Start - r.Position);
            r.Shape = new MSB.Shape.Sphere(4.2f);
            a.Regions.Others.Add(r);
            spawnDump.Add($"{t + 1};{k + 1};{r.Position.X:F2};{r.Position.Y:F2};{r.Position.Z:F2};{(k + 1) % 8 + 1}");
        }
    }
    static void PositionWave(EMEVD s, Arena d, int w, int[] group)
    {
        New(s, d.Base + 2430 + w, false);
        IfFlag(spawnSignal + w - 1);
        ChooseRoster(w, false);
        Reset(randomSlot, randomSlot + 7);
        I(2003, 17, randomSlot, randomSlot + 7, B(1));
        ForRoster(d, w, group, (id, _) => Enable(id, 1));
        for (int k = 0; k < 8; k++)
        {
            WhenSet(randomSlot + k, () => ForRoster(d, w, group, (id, j) =>
            {
                int point = k + j * 3;
                I(1003, 202, B(2), B(1), 10000, Zone(d, point), 1);
                I(2004, 41, id, B(1), Zone(d, point), -1);
                I(1000, 3, B(1));
                I(2004, 41, id, B(1), Zone(d, point + 1), -1);
            }));
        }
        I(1001, 1, 2);
        Flag(spawnSignal + w - 1, 0);
        Stop();
    }
}
