namespace AlvorKit;

/// <summary>Pure API-agnostic scene state and cube geometry shared identically by the OpenGL and Vulkan renderers.</summary>
[Root]
internal class MultiApiScene(string apiLabel)
{
    private static readonly (string Name, Vec4 Clear, Vec3 Accent)[] Themes =
    [
        ("Cobalt", (0.06f, 0.08f, 0.13f, 1.0f), (0.35f, 0.72f, 1.0f)),
        ("Ember", (0.12f, 0.06f, 0.07f, 1.0f), (1.0f, 0.55f, 0.30f)),
        ("Emerald", (0.05f, 0.11f, 0.09f, 1.0f), (0.35f, 0.95f, 0.65f)),
    ];

    private float angle = 0.55f;
    private float spinSpeed = 0.85f;
    private int themeIndex;
    private bool paused;

    /// <summary>Gets the active graphics backend display label.</summary>
    internal string ApiLabel => apiLabel;

    /// <summary>Gets the current cube rotation angle in radians.</summary>
    internal float Angle => angle;

    /// <summary>Gets the active spin speed multiplier.</summary>
    internal float SpinSpeed => spinSpeed;

    /// <summary>Gets whether cube animation is paused.</summary>
    internal bool IsPaused => paused;

    /// <summary>Gets the current color theme name.</summary>
    internal string ThemeName => Themes[themeIndex].Name;

    /// <summary>Gets the background clear color for the active theme.</summary>
    internal Vec4 ClearColor => Themes[themeIndex].Clear;

    /// <summary>Gets the accent tint applied to cube faces.</summary>
    internal Vec3 AccentTint => Themes[themeIndex].Accent;

    /// <summary>Advances animation time when unpaused.</summary>
    internal void Update(double delta)
    {
        if (!paused)
            angle += (float)(delta * spinSpeed);
    }

    /// <summary>Toggles paused state.</summary>
    internal void TogglePause() => paused = !paused;

    /// <summary>Cycles spin speed between slow, normal, and fast.</summary>
    internal void CycleSpeed() => spinSpeed = spinSpeed < 0.6f ? 0.85f : spinSpeed < 1.3f ? 1.8f : 0.35f;

    /// <summary>Cycles the active color theme.</summary>
    internal void NextTheme() => themeIndex = (themeIndex + 1) % Themes.Length;

    /// <summary>Computes the model-view-projection matrix for the requested clip-space depth range.</summary>
    internal Mat4 ComputeMvp(Vec2u canvasSize, ProjectionDepthRange depthRange)
    {
        var camera = new Camera3D
        {
            Offset = (0f, 1.5f, 3.8f),
            Rotation = (0f, -0.36f, 0f),
        };
        camera.ComputeVectors();

        var perspective = new Perspective3D();
        perspective.ComputeMatrix(canvasSize, camera, depthRange);

        var model = Mat4.CreateRotationY(angle) * Mat4.CreateRotationX(angle * 0.55f);
        return perspective.Projection * perspective.View * model;
    }

    /// <summary>Builds the 24 shared cube vertices with per-face base colors.</summary>
    internal static MultiApiVertex[] BuildCubeVertices(RootCube cube) =>
    [
        .. Face(cube.Front.Quad, (1.0f, 0.45f, 0.40f)),
        .. Face(cube.Back.Quad, (0.35f, 0.85f, 0.65f)),
        .. Face(cube.Top.Quad, (0.45f, 0.72f, 1.0f)),
        .. Face(cube.Bottom.Quad, (0.85f, 0.65f, 0.30f)),
        .. Face(cube.Left.Quad, (0.85f, 0.45f, 0.95f)),
        .. Face(cube.Right.Quad, (0.98f, 0.88f, 0.38f)),
    ];

    /// <summary>Builds the 36 CCW triangle indices for the 6 cube faces.</summary>
    internal static uint[] BuildCubeIndices()
    {
        var result = new uint[36];
        uint v = 0;

        for (var i = 0; i < result.Length; i += 6)
        {
            result[i] = v + 2;
            result[i + 1] = v + 3;
            result[i + 2] = v + 1;
            result[i + 3] = v + 1;
            result[i + 4] = v;
            result[i + 5] = v + 2;
            v += 4;
        }

        return result;
    }

    /// <summary>Creates a shared procedural checker texture via the active <see cref="IGraphics2DBackend"/>.</summary>
    internal static Texture2D CreateCheckerTexture(IGraphics2DBackend graphics)
    {
        const uint size = 64;
        var pixels = new Vec4u8[size * size];

        for (uint y = 0; y < size; y++)
        {
            for (uint x = 0; x < size; x++)
            {
                var cell = ((x / 8) + (y / 8)) % 2 == 0;
                var border = x < 3 || y < 3 || x >= size - 3 || y >= size - 3;
                pixels[y * size + x] = border
                    ? new Vec4u8(245, 248, 255, 255)
                    : cell ? new Vec4u8(230, 236, 248, 255) : new Vec4u8(135, 152, 180, 255);
            }
        }

        return new(graphics, (size, size))
        {
            PixelsMipmap = pixels,
            MinFilter = TextureFilter.LinearMipmapLinear,
            MagFilter = TextureFilter.Nearest,
            WrapS = TextureWrap.Repeat,
            WrapT = TextureWrap.Repeat,
        };
    }

    private static MultiApiVertex[] Face(Quad3 quad, Vec3 color) =>
    [
        new(quad.TopLeft, color, (0f, 0f)),
        new(quad.TopRight, color, (1f, 0f)),
        new(quad.BottomLeft, color, (0f, 1f)),
        new(quad.BottomRight, color, (1f, 1f)),
    ];
}

/// <summary>Shared interleaved 3D cube vertex consumed by both OpenGL and Vulkan renderers.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct MultiApiVertex(Vec3 Position, Vec3 Color, Vec2 TexCoord);

/// <summary>Backend-specific 3D renderer contract for the MultiApi demo.</summary>
internal interface IMultiApiRenderer : IDisposable
{
    /// <summary>Uploads cube geometry and builds API-native pipelines using the shared texture.</summary>
    void Load(RootCube cube, Texture2D texture);

    /// <summary>Clears the backbuffer and draws the spinning cube for the current frame.</summary>
    void Render(MultiApiScene scene, Vec2u canvasSize);
}
