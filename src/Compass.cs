partial class Program
{
    const string compassPath="menu/01_000_fe.gfx";
    static void HideCompass()
    {
        var hud=File.ReadAllBytes(Get(compassPath));
        // PlaceObject2: flags, depth 45, Compass_Ani, MATRIX, instance name.
        // Keep the named clip for scripts. A zero-scale parent hides all markers
        // even when the child timeline fades in or the HUD is toggled.
        ReadOnlySpan<byte> clip=[0x26,45,0,0xD5,1,0x17,0xFF,0x5F,0,.. "PersonalCompass\0"u8];
        int start=hud.AsSpan().IndexOf(clip);
        Check(start>=6 && start==hud.AsSpan().LastIndexOf(clip) &&
            BitConverter.ToUInt16(hud,start-6)==(26<<6)+63 && BitConverter.ToInt32(hud,start-4)==clip.Length,"Compass placement");
        // HasScale, 10 bits for each scale, no skew or translation.
        new byte[]{0xA8,0,0,0}.CopyTo(hud,start+5);
        Directory.CreateDirectory(target+"menu");
        File.WriteAllBytes(target+compassPath,hud);
    }
}
