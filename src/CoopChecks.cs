using SoulsFormats;
using Event = SoulsFormats.EMEVD.Event;
partial class Program
{
    static void CheckSharedPositions(Event moves, Arena d, int w)
    {
        var ins = moves.Instructions;
        for (int slot = 0; slot < 8; slot++)
        for (int mask = 0; mask < 1 << d.Waves[w - 1].Length; mask++)
        {
            var sent = new HashSet<int>();
            Dictionary<int, int> Simulate(bool guest)
            {
                var flags = new HashSet<int>(sent) { spawnSignal + w - 1 };
                var coords = new Dictionary<int, int>();
                int j = 0;
                bool ready = false;
                for (int k = 0; k < ins.Count; k++)
                {
                    var i = ins[k];
                    var a = i.ArgData;
                    switch ((i.Bank, i.ID))
                    {
                        case (1003, 105):
                            if (guest)
                                k = ins.FindIndex(b => b.Bank == 1014 && b.ID == a[0]);
                            break;
                        case (2003, 17):
                            Check(!guest, "Guest RNG");
                            flags.Add(Int(a) + slot);
                            break;
                        case (1003, 1):
                            if (flags.Contains(Int(a, 4)) == (a[1] == 1))
                                k += a[0];
                            break;
                        case (1003, 5):
                            if (guest)
                                k += a[0];
                            break;
                        case (1003, 202):
                            if ((mask & (1 << j++)) == 0)
                                k += a[0];
                            break;
                        case (2003, 69):
                            Check(!guest, "Guest write");
                            sent.Add(Int(a, 4));
                            flags.Add(Int(a, 4));
                            break;
                        case (3, 0):
                            if (a[0] == 255)
                                ready |= flags.Contains(Int(a, 4));
                            break;
                        case (0, 0):
                            Check(ready, "No formation");
                            break;
                        case (1000, 3):
                            k += a[0];
                            break;
                        case (2004, 28):
                            Check(!guest, "Guest authority");
                            break;
                        case (2004, 41):
                            coords.Add(Int(a), Int(a, 8));
                            break;
                    }
                }
                return coords;
            }
            var host = Simulate(false);
            var peer = Simulate(true);
            Check(host.Count == d.Waves[w - 1].Length && host.SequenceEqual(peer), "Different placements");
            int idx = 0;
            foreach (int region in host.Values)
            {
                Check(region == Zone(d, slot + 3 * idx + ((mask >> idx) & 1)), "Wrong fallback");
                idx++;
            }
        }
    }
}
