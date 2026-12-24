using SoulsFormats;
using System.Numerics;
partial class Program
{
    static List<string> spawnDump = new() { "Арена;Точка;X;Y;Z;Запасная точка" };
    static Vector3[] Ring(Arena d, int t, int count = 8)
    {
        var ring = d.Geometry;
        var fwd = Vector3.Normalize(new Vector3(d.Center.X - d.Start.X, 0, d.Center.Z - d.Start.Z));
        var side = new Vector3(-fwd.Z, 0, fwd.X);
        return Enumerable.Range(0, count).Select(k =>
        {
            float rad = MathF.PI * k / (count / 2);
            var p = d.Start + fwd * (ring.Length * MathF.Cos(rad)) + side * (ring.Width * MathF.Sin(rad));
            p.Y = ring.Height + (p.Z-ring.OriginZ)*ring.Slope;
            return p;
        }).ToArray();
    }
    static int Zone(Arena d, int i) => d.SpawnBase + ArenaOffset.Zones + i % 8;
    static void AddZones(MSBE a, Arena d, int t, Vector3[] points)
    {
        var template = Map(hub).Regions.Others.Single(x => x.EntityID == regionTemplate);
        const int count = 8;
        for (int k = 0; k < count; k++)
        {
            var r = (MSBE.Region.Other)template.DeepCopy();
            r.EntityID = (uint)Zone(d, k);
            if (d.AshTier>0) r.RegionID=a.Regions.GetEntries().Max(x=>x.RegionID)+1;
            r.Name = "GB_Spawn_" + k;
            r.Position = points[k];
            r.Rotation = Turn(d.Start - r.Position);
            r.Shape = new MSB.Shape.Sphere(4.2f);
            a.Regions.Others.Add(r);
            spawnDump.Add($"{t + 1};{k + 1};{r.Position.X:F2};{r.Position.Y:F2};{r.Position.Z:F2};{(k + 1) % count + 1}");
        }
    }
    static void PlaceFighter(int id, int zone) => I(2004,41,id,B(1),zone,-1);
    static void PositionWave(EMEVD s, Arena d, int w, int[] group)
    {
        New(s, d.Base + ArenaOffset.Position + w, false);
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
                PlaceFighter(id,Zone(d,point));
                I(1000, 3, B(1));
                PlaceFighter(id,Zone(d,point+1));
            }));
        }
        I(1001, 1, 2);
        Flag(spawnSignal + w - 1, 0);
        Stop();
    }
}
