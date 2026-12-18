RootLoop.Run<Triangle3DState>(new GlfwOpenGLHost(), new EngineShortcutsSetup());

namespace AlvorKit
{
    /// <summary>Draws a 3D color triangle with <see cref="RootInputActions"/> free-camera movement and debug text.</summary>
    [Root]
    internal class Triangle3DState(
        RootInput input,
        RootInputActions actions,
        RootGl gl,
        RootScreen screen,
        RootBackbuffer backbuffer,
        RootCanvas canvas,
        RootPositionColorProgram3D positionColorProgram3D,
        RootSprites sprites,
        RootRoboto roboto,
        RootText text,
        RootScale scale) : State
    {
        private readonly Camera3D camera = new();
        private readonly Perspective3D perspective = new();
        private GlVertexArrayHandle vao;
        private bool paused;
        private DemoInput controls;

        /// <summary>Uploads the triangle vertices, registers input actions, initializes the camera, and shows the window.</summary>
        public override void Load()
        {
            PositionColorVertex[] vertices =
            [
                new((0.5f, -0.5f, 0.0f), (1.0f, 0.0f, 0.0f)),
                new((-0.5f, -0.5f, 0.0f), (0.0f, 1.0f, 0.0f)),
                new((0.0f, 0.5f, 0.0f), (0.0f, 0.0f, 1.0f)),
            ];

            vao = gl.GenVertexArray();
            gl.BindVertexArray(vao);
            gl.BindBuffer(GlBufferTarget.ArrayBuffer, gl.GenBuffer());
            gl.BufferData(GlBufferTarget.ArrayBuffer, vertices.AsSpan(), GlBufferUsage.StaticDraw);
            positionColorProgram3D.SetAttributes();
            gl.UnbindBuffer(GlBufferTarget.ArrayBuffer);
            gl.UnbindVertexArray();

            actions.DefineContext("Demo", InputPriority.Gameplay);
            controls = new(
                actions.DefineDigital("Demo", "Pause", "Pause", InputBinding.Key(Keys.Escape)),
                actions.DefineVector2("Demo", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left)),
                actions.DefineAxis("Demo", "Vertical", "Up / Down", InputBinding.Axis(Keys.LeftControl, Keys.Space)),
                actions.DefineVector2(
                    "Demo", "Look", "Look", "Demo", 0, InputActionOptions.DefaultLook,
                    InputBinding.MouseDelta(), InputBinding.Stick(GamepadStick.Right)),
                actions.DefineDigital("Demo", "ScaleDown", "Scale Down", InputBinding.Key(Keys.Minus)),
                actions.DefineDigital("Demo", "ScaleUp", "Scale Up", InputBinding.Key(Keys.Equal)));

            camera.Offset = (0, 0, 10);
            screen.IsVisible = true;
        }

        /// <summary>Moves and rotates the camera while unpaused, and lets Escape pause mouselook.</summary>
        public override void Update(double delta)
        {
            if (controls.Pause.WasPressed)
                paused = !paused;

            input.Track = !paused;
            input.CursorMode = paused ? CursorMode.Normal : CursorMode.Disabled;

            if (!paused)
            {
                var speed = (float)(delta * 10);
                var move = controls.Move.Value;
                camera.Offset += camera.Front * (-move.Y * speed);
                camera.Offset += camera.Right * (move.X * speed);
                camera.Offset.Y += controls.Vertical.Value * speed;
                camera.Rotate(-controls.Look.Value / 300f);
                camera.PreventBackFlipsAndFrontFlips();
            }

            if (controls.ScaleDown.WasRepeated && scale.Numerator > scale.Denominator)
                scale.Numerator--;

            if (controls.ScaleUp.WasRepeated && scale.Numerator < scale.Denominator * 4)
                scale.Numerator++;
        }

        /// <summary>Computes the camera matrices and renders the uploaded triangle.</summary>
        public override void Render()
        {
            camera.ComputeVectors();
            perspective.ComputeMatrix(canvas.Size, camera);

            backbuffer.Clear();
            gl.Viewport(canvas.Size);
            gl.UseProgram(positionColorProgram3D.Id);
            positionColorProgram3D.View = perspective.View;
            positionColorProgram3D.Projection = perspective.Projection;
            gl.BindVertexArray(vao);
            gl.DrawArrays(GlPrimitiveType.Triangles, 0, 3);
            gl.UnbindVertexArray();
            gl.UnuseProgram();
            gl.ResetViewport();
        }

        /// <summary>Draws camera debug text and a translucent pause overlay.</summary>
        public override void Draw()
        {
            var topLeft = new Vec2(scale[25], scale[25]);
            var font = roboto[scale[27]];
            sprites.Batch.Write(font, text.Format("Position: {0:F3}", camera.Offset), topLeft);
            sprites.Batch.Write(font, text.Format("Rotation: {0:F3}", camera.Rotation), topLeft + (0, font.Metrics.Height));

            if (paused)
                sprites.Batch.Draw((0, 0), canvas.Size, (0.3f, 0.3f, 0.3f, 0.3f));
        }

        private readonly record struct DemoInput(
            DigitalAction Pause,
            Vector2Action Move,
            AxisAction Vertical,
            Vector2Action Look,
            DigitalAction ScaleDown,
            DigitalAction ScaleUp);
    }
}
