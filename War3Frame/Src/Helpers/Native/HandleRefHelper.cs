namespace War3Frame;

public static class HandleHelper
{
    public static void HandleAdd(JHandle handle)
    {
        if (handle is null || handle.Handle == 0)
            return;

        War3.AddHandleReference(handle.Handle);
    }

    public static void HandleRemove(JHandle handle)
    {
        if (handle is null || handle.Handle == 0)
            return;

        War3.SubHandleReference(handle.Handle);
    }
}