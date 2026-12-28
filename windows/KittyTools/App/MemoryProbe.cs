namespace KittyTools;

internal static class MemoryProbe
{
    public static bool Requested => false;
    public static void Watch(object _) { }
    public static double PrivateWorkingSetMb() => 0;
    public static void Run() { }
}
