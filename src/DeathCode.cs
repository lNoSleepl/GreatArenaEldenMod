// Byte-aligned persistent event flags. Each byte is symmetric under bit reversal.
internal static class DeathCode
{
    // Written by the local death watcher before settlement, never by network signals.
    public static readonly byte[] Fall = {0x99,0x5A,0xC3,0x66};
    public const int First = 11100832;
    public static readonly byte[] Stamp = {0xA5,0x66,0xBD,0xDB,0x42,0x81,0x5A,0xE7,0x99,0xC3,0x24,0x7E};
}
