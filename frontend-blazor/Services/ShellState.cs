namespace BusQueue.Client.Services;

/// <summary>Shared shell state for the enterprise sidebar (mobile toggle).</summary>
public static class ShellState
{
    public static bool SidebarOpen { get; private set; }
    public static event Action? Changed;

    public static void ToggleSidebar()
    {
        SidebarOpen = !SidebarOpen;
        Changed?.Invoke();
    }

    public static void CloseSidebar()
    {
        if (!SidebarOpen) return;
        SidebarOpen = false;
        Changed?.Invoke();
    }
}
