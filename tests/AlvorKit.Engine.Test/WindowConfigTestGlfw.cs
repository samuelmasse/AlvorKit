namespace AlvorKit;

/// <summary>Minimal configurable GLFW fake for testing window configuration across multi-monitor setups.</summary>
internal class WindowConfigTestGlfw : GlfwNoop
{
    private readonly GlfwMonitor[] monitors;
    private readonly GlfwVidMode[] videoModes;
    private readonly string[] monitorNames;
    private readonly Vec2i[] workPositions;
    private readonly Vec2i[] workSizes;
    private readonly nint[] namePointers;
    private readonly WindowFrameInsets frameInsets;
    private GlfwMonitor attachedMonitor;
    private nint framebufferSizeCallback;
    private Vec2i windowPosition;
    private Vec2i windowSize;
    private bool decorated = true;
    private bool maximized;
    private bool iconified;
    private int primaryIndex;

    internal GlfwWindow Window => new((nint)1);
    internal Vec2i WindowPosition { get => windowPosition; set => windowPosition = value; }
    internal Vec2i WindowSize { get => windowSize; set => windowSize = value; }
    internal bool Decorated => decorated;
    internal bool Maximized { get => maximized; set => maximized = value; }
    internal bool Iconified { get => iconified; set => iconified = value; }
    internal int PrimaryIndex { get => primaryIndex; set => primaryIndex = value; }
    internal GlfwMonitor AttachedMonitor => attachedMonitor;

    internal WindowConfigTestGlfw(
        WindowMonitorArea[] areas,
        WindowFrameInsets frameInsets,
        Vec2i initialPosition,
        Vec2i initialSize)
    {
        this.frameInsets = frameInsets;
        windowPosition = initialPosition;
        windowSize = initialSize;
        monitors = GC.AllocateArray<GlfwMonitor>(areas.Length, pinned: true);
        videoModes = GC.AllocateArray<GlfwVidMode>(areas.Length, pinned: true);
        monitorNames = new string[areas.Length];
        workPositions = new Vec2i[areas.Length];
        workSizes = new Vec2i[areas.Length];
        namePointers = new nint[areas.Length];

        for (var i = 0; i < areas.Length; i++)
        {
            monitors[i] = new((nint)(i + 10));
            videoModes[i] = new() { Width = areas[i].WorkSize.X, Height = areas[i].WorkSize.Y, RefreshRate = 60 };
            monitorNames[i] = areas[i].Name;
            workPositions[i] = areas[i].WorkPosition;
            workSizes[i] = areas[i].WorkSize;
            namePointers[i] = Marshal.StringToCoTaskMemUTF8(areas[i].Name);
        }
    }

    internal void FreeNames()
    {
        for (var i = 0; i < namePointers.Length; i++)
        {
            if (namePointers[i] != 0)
            {
                Marshal.FreeCoTaskMem(namePointers[i]);
                namePointers[i] = 0;
            }
        }
    }

    public override GlfwMonitor GetPrimaryMonitor() => monitors[primaryIndex];

    public override unsafe nint GetMonitors(out int count)
    {
        count = monitors.Length;

        fixed (GlfwMonitor* pointer = monitors)
            return (nint)pointer;
    }

    public override nint GetMonitorName(GlfwMonitor monitor)
    {
        var idx = FindIndex(monitor);
        return idx >= 0 ? namePointers[idx] : 0;
    }

    public override void GetMonitorWorkarea(GlfwMonitor monitor, out int xpos, out int ypos, out int width, out int height)
    {
        var idx = FindIndex(monitor);
        xpos = workPositions[idx].X;
        ypos = workPositions[idx].Y;
        width = workSizes[idx].X;
        height = workSizes[idx].Y;
    }

    public override void GetMonitorPos(GlfwMonitor monitor, out int xpos, out int ypos)
    {
        var idx = FindIndex(monitor);
        xpos = workPositions[idx].X;
        ypos = workPositions[idx].Y;
    }

    public override unsafe GlfwVidMode* GetVideoMode(GlfwMonitor monitor)
    {
        var idx = FindIndex(monitor);

        fixed (GlfwVidMode* pointer = videoModes)
            return pointer + idx;
    }

    public override void GetWindowPos(GlfwWindow window, out int xpos, out int ypos)
    {
        xpos = windowPosition.X;
        ypos = windowPosition.Y;
    }

    public override void SetWindowPos(GlfwWindow window, int xpos, int ypos) => windowPosition = (xpos, ypos);

    public override void GetWindowSize(GlfwWindow window, out int width, out int height)
    {
        width = windowSize.X;
        height = windowSize.Y;
    }

    public override void SetWindowSize(GlfwWindow window, int width, int height)
    {
        windowSize = (width, height);

        if (framebufferSizeCallback != 0)
            Marshal.GetDelegateForFunctionPointer<GlfwFramebufferSizeDelegate>(framebufferSizeCallback)(window, windowSize.X, windowSize.Y);
    }

    public override void GetFramebufferSize(GlfwWindow window, out int width, out int height)
    {
        width = windowSize.X;
        height = windowSize.Y;
    }

    public override void GetWindowFrameSize(GlfwWindow window, out int left, out int top, out int right, out int bottom)
    {
        left = frameInsets.Left;
        top = frameInsets.Top;
        right = frameInsets.Right;
        bottom = frameInsets.Bottom;
    }

    public override int GetWindowAttrib(GlfwWindow window, int attrib)
    {
        if (attrib == (int)GlfwWindowHint.Maximized)
            return maximized ? 1 : 0;

        if (attrib == (int)GlfwWindowHint.Iconified)
            return iconified ? 1 : 0;

        if (attrib == (int)GlfwWindowHint.Decorated)
            return decorated ? 1 : 0;

        return 0;
    }

    public override void SetWindowAttrib(GlfwWindow window, int attrib, int value)
    {
        if (attrib == (int)GlfwWindowHint.Decorated)
            decorated = value != 0;
    }

    public override GlfwMonitor GetWindowMonitor(GlfwWindow window) => attachedMonitor;

    public override void SetWindowMonitor(GlfwWindow window, GlfwMonitor monitor, int xpos, int ypos, int width, int height, int refreshRate)
    {
        attachedMonitor = monitor;
        windowPosition = (xpos, ypos);
        windowSize = (width, height);
    }

    public override nint SetFramebufferSizeCallback(GlfwWindow window, nint callback)
    {
        var previous = framebufferSizeCallback;
        framebufferSizeCallback = callback;
        return previous;
    }

    public override void MaximizeWindow(GlfwWindow window)
    {
        maximized = true;
        windowSize = workSizes[primaryIndex];

        if (framebufferSizeCallback != 0)
            Marshal.GetDelegateForFunctionPointer<GlfwFramebufferSizeDelegate>(framebufferSizeCallback)(window, windowSize.X, windowSize.Y);
    }

    public override void RestoreWindow(GlfwWindow window)
    {
        maximized = false;
        iconified = false;
    }

    public override void IconifyWindow(GlfwWindow window) => iconified = true;

    private int FindIndex(GlfwMonitor monitor)
    {
        for (var i = 0; i < monitors.Length; i++)
        {
            if (monitors[i] == monitor)
                return i;
        }

        return 0;
    }
}
