RootLoop.Run<TextureCubeState>(new GlfwOpenGLHost(), new EngineShortcutsSetup());

namespace AlvorKit
{
    /// <summary>Draws the textured cube demo with <see cref="RootInputActions"/> camera movement and a tiny HUD.</summary>
    [Root]
    internal class TextureCubeState(
        Log log,
        RootFiles files,
        RootInput input,
        RootInputActions actions,
        RootGl gl,
        IGraphics2DBackend graphics,
        RootScreen screen,
        RootBackbuffer backbuffer,
        RootCanvas canvas,
        RootQuadIndexBuffer quadIndexBuffer,
        RootPositionColorTextureProgram3D positionColorTextureProgram3D,
        RootCube cube,
        RootPngs pngs,
        RootSprites sprites,
        RootRoboto roboto,
        RootText text,
        RootScale scale,
        RootMetrics metrics) : State
    {
        private readonly Camera3D camera = new();
        private readonly Perspective3D perspective = new();
        private Texture texture = null!;
        private GlVertexArrayHandle vao;
        private int count;
        private bool paused;
        private DemoInput controls;

        /// <summary>Loads the texture, uploads cube vertices, registers input actions, and shows the window.</summary>
        public override void Load()
        {
            using var stream = files.OpenRead("Noise.png");
            var image = pngs.Read(stream);
            texture = new Texture2D(graphics, (Vec2u)image.Size)
            {
                PixelsMipmap = image.Pixels.Span,
                MagFilter = TextureFilter.Nearest,
                MinFilter = TextureFilter.NearestMipmapLinear,
            };

            PositionColorTextureVertex[] vertices =
            [
                .. VertexQuad(cube.Front.Quad, 1),
                .. VertexQuad(cube.Back.Quad, 1),
                .. VertexQuad(cube.Top.Quad, 0.8f),
                .. VertexQuad(cube.Bottom.Quad, 0.8f),
                .. VertexQuad(cube.Left.Quad, 0.5f),
                .. VertexQuad(cube.Right.Quad, 0.5f),
            ];

            vao = gl.GenVertexArray();
            gl.BindVertexArray(vao);
            gl.BindBuffer(GlBufferTarget.ArrayBuffer, gl.GenBuffer());
            gl.BindBuffer(GlBufferTarget.ElementArrayBuffer, quadIndexBuffer.Id);
            gl.BufferData(GlBufferTarget.ArrayBuffer, vertices.AsSpan(), GlBufferUsage.StaticDraw);
            positionColorTextureProgram3D.SetAttributes();
            gl.UnbindBuffer(GlBufferTarget.ArrayBuffer);
            gl.UnbindVertexArray();

            camera.Offset = (0, 0, 10);
            quadIndexBuffer.EnsureCapacity(vertices.Length);
            count = quadIndexBuffer.IndexCount(vertices.Length);

            actions.DefineContext("Demo", InputPriority.Gameplay);
            controls = new(
                actions.DefineDigital("Demo", "Pause", "Pause", InputBinding.Key(Keys.Escape), InputBinding.Gamepad(GamepadButtons.Start)),
                actions.DefineDigital("Demo", "ZoomIn", "Scale Up", InputBinding.Key(Keys.Equal)),
                actions.DefineDigital("Demo", "ZoomOut", "Scale Down", InputBinding.Key(Keys.Minus)),
                actions.DefineVector2("Demo", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left)),
                actions.DefineAxis("Demo", "Vertical", "Up / Down", InputBinding.Axis(Keys.LeftControl, Keys.Space)),
                actions.DefineVector2(
                    "Demo", "Look", "Look", "Demo", 0, InputActionOptions.DefaultLook,
                    InputBinding.MouseDelta(), InputBinding.Stick(GamepadStick.Right)),
                actions.DefineDigital("Demo", "ThrowException", "Test Exception", InputBinding.Key(Keys.T, InputModifierMask.Control | InputModifierMask.Shift)));

            screen.IsVisible = true;
        }

        /// <summary>Logs exit.</summary>
        public override void Unload() => log.Info("Exiting...");

        /// <summary>Updates pause state, camera movement, UI scale, and the demo exception trigger.</summary>
        public override void Update(double time)
        {
            if (controls.Pause.WasPressed)
                paused = !paused;

            input.Track = !paused;
            input.CursorMode = paused ? CursorMode.Normal : CursorMode.Disabled;

            if (!paused)
            {
                var speed = (float)(time * 10);
                var move = controls.Move.Value;
                camera.Offset += camera.Front * (-move.Y * speed);
                camera.Offset += camera.Right * (move.X * speed);
                camera.Offset.Y += controls.Vertical.Value * speed;
                camera.Rotate(-controls.Look.Value / 300f);
                camera.PreventBackFlipsAndFrontFlips();
            }

            if (scale.Numerator > scale.Denominator && controls.ZoomOut.WasRepeated)
                scale.Numerator--;

            if (scale.Numerator < scale.Denominator * 4 && controls.ZoomIn.WasRepeated)
                scale.Numerator++;

            if (controls.ThrowException.WasPressed)
                throw new Exception("This is an example exception!");
        }

        /// <summary>Computes camera matrices and draws the textured cube with depth test and back-face culling.</summary>
        public override void Render()
        {
            camera.ComputeVectors();
            perspective.ComputeMatrix(canvas.Size, camera);

            backbuffer.Clear();
            gl.Viewport(canvas.Size);
            gl.Enable(GlEnableCap.DepthTest);
            gl.DepthFunc(GlDepthFunction.Less);
            gl.Enable(GlEnableCap.CullFace);
            gl.CullFace(GlTriangleFace.Back);

            gl.UseProgram(positionColorTextureProgram3D.Id);
            positionColorTextureProgram3D.View = perspective.View;
            positionColorTextureProgram3D.Projection = perspective.Projection;
            texture.Bind(positionColorTextureProgram3D.SamplerTexture);
            gl.BindVertexArray(vao);
            gl.DrawElements(GlPrimitiveType.Triangles, count, GlDrawElementsType.UnsignedInt, 0);
            gl.UnbindVertexArray();
            texture.Unbind(positionColorTextureProgram3D.SamplerTexture);
            gl.UnuseProgram();

            gl.ResetCullFace();
            gl.Disable(GlEnableCap.CullFace);
            gl.ResetDepthFunc();
            gl.Disable(GlEnableCap.DepthTest);
            gl.ResetViewport();
        }

        /// <summary>Draws the FPS HUD, camera debug text, and pause overlay.</summary>
        public override void Draw()
        {
            var topLeft = new Vec2(scale[25], scale[25]);
            var font = roboto[scale[27]];
            sprites.Batch.Write(
                font,
                text.Format("Frame: {0}. {1:F3} ms ({2} FPS)", metrics.Frame.Ticks, metrics.FrameWindow.Average, metrics.FrameWindow.Ticks),
                topLeft);
            sprites.Batch.Write(font, text.Format("Position: {0:F3}", camera.Offset), topLeft + (0, font.Metrics.Height));
            sprites.Batch.Write(font, text.Format("Rotation: {0:F3}", camera.Rotation), topLeft + (0, font.Metrics.Height * 2));

            if (paused)
                sprites.Batch.Draw((0, 0), canvas.Size, (0.3f, 0.3f, 0.3f, 0.3f));
        }

        private static PositionColorTextureVertex[] VertexQuad(Quad3 quad, float shadow) =>
        [
            new(quad.TopLeft, new Vec3(1, 0, 0) * shadow, (0, 0)),
            new(quad.TopRight, new Vec3(0, 1, 0) * shadow, (1, 0)),
            new(quad.BottomLeft, new Vec3(0, 0, 1) * shadow, (0, 1)),
            new(quad.BottomRight, new Vec3(1, 1, 1) * shadow, (1, 1)),
        ];

        private readonly record struct DemoInput(
            DigitalAction Pause,
            DigitalAction ZoomIn,
            DigitalAction ZoomOut,
            Vector2Action Move,
            AxisAction Vertical,
            Vector2Action Look,
            DigitalAction ThrowException);
    }
}
