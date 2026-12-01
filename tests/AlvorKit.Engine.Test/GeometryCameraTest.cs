namespace AlvorKit;

[TestClass]
public sealed class GeometryCameraTest
{
    /// <summary>The root cube exposes the six unit-cube faces in stable order.</summary>
    [TestMethod]
    public void RootCube_Faces_ReturnUnitCubeFaces()
    {
        var cube = new RootCube();

        Assert.AreEqual(6, cube.Faces.Length);
        Assert.AreEqual(new Vec3(0, 0, 1), cube.Front.Normal);
        Assert.AreEqual(new Vec3(0, 0, -1), cube.Back.Normal);
        Assert.AreEqual(new Vec3(0, 1, 0), cube.Top.Normal);
        Assert.AreEqual(new Vec3(0, -1, 0), cube.Bottom.Normal);
        Assert.AreEqual(new Vec3(-1, 0, 0), cube.Left.Normal);
        Assert.AreEqual(cube.Front, cube.Faces[0]);
        Assert.AreEqual(cube.Right, cube.Faces[5]);
        Assert.AreEqual(new Vec3(0, 1, 1), cube.Front.Quad.TopLeft);
        Assert.AreEqual(new Box3(Vec3.Zero, Vec3.One), cube.Front.Quad.Bounds.Including(cube.Back.Quad.Bounds));
    }

    /// <summary>Root scale derives an adjustable rational scale from monitor scale.</summary>
    [TestMethod]
    public void RootScale_Indexer_ScalesIntegerValues()
    {
        var scale = new RootScale(new(new(new FakeWindowHost { MonitorScale = 1.5f })));

        Assert.AreEqual(1.5f, scale.Scale);
        Assert.AreEqual(15, scale[10]);
        scale.Numerator = 3;
        scale.Denominator = 2;
        Assert.AreEqual(9, scale[6]);
    }

    /// <summary>Camera rotation wraps angles and computes orthogonal direction vectors.</summary>
    [TestMethod]
    public void Camera3D_RotateAndComputeVectors_UpdateDirections()
    {
        var camera = new Camera3D();

        camera.Rotate(new Vec2(0.25f, 0.5f));
        camera.ComputeVectors();

        Assert.AreEqual(0.25f, camera.Rotation.X, 0.0001f);
        Assert.AreNotEqual(default, camera.LookAt);
        Assert.AreNotEqual(default, camera.Up);
        Assert.AreNotEqual(default, camera.Right);
        Assert.AreNotEqual(default, camera.Front);
    }

    /// <summary>Camera rotation wraps positive, negative, and exact multi-turn deltas.</summary>
    [TestMethod]
    public void Camera3D_Rotate_WrapsAngles()
    {
        var camera = new Camera3D();

        camera.Rotate((4 * float.Tau + 0.25f, -3 * float.Tau - 0.25f, 2 * float.Tau));

        Assert.AreEqual(0.25f, camera.Rotation.X, 0.0001f);
        Assert.AreEqual(float.Tau - 0.25f, camera.Rotation.Y, 0.0001f);
        Assert.AreEqual(0, camera.Rotation.Z, 0.0001f);
    }

    /// <summary>Camera pitch clamping prevents rotations through the vertical poles.</summary>
    [TestMethod]
    public void Camera3D_PreventBackFlipsAndFrontFlips_ClampsPitch()
    {
        var camera = new Camera3D
        {
            Rotation = (0, float.Pi, 0),
        };

        camera.PreventBackFlipsAndFrontFlips();

        Assert.AreEqual(1.5f * float.Pi, camera.Rotation.Y, 0.0001f);

        camera.Rotation = (0, float.Pi / 2, 0);
        camera.PreventBackFlipsAndFrontFlips();

        Assert.AreEqual(89.9f * float.Pi / 180f, camera.Rotation.Y, 0.0001f);
    }

    /// <summary>Perspective computes view and projection matrices from a camera and canvas.</summary>
    [TestMethod]
    public void Perspective3D_ComputeMatrix_UpdatesMatrices()
    {
        var camera = new Camera3D
        {
            Offset = (1, 2, 3),
        };

        camera.ComputeVectors();

        var perspective = new Perspective3D
        {
            Fov = 80,
            Near = 0.2f,
            Far = 500,
        };

        perspective.ComputeMatrix((1920, 1080), camera);

        Assert.AreEqual(80, perspective.Fov);
        Assert.AreEqual(0.2f, perspective.Near);
        Assert.AreEqual(500, perspective.Far);
        Assert.AreNotEqual(default, perspective.View);
        Assert.AreNotEqual(default, perspective.Projection);
    }

    /// <summary>Built-in 3D shaders apply column-vector matrices in projection-view-vertex order.</summary>
    [TestMethod]
    public void RootPositionColorPrograms3D_VertexShaders_UseProjectionViewVertexOrder()
    {
        const string expected = "gl_Position = matProjection * matView * vec4(inPosition, 1.0);";

        StringAssert.Contains(RootPositionColorProgram3D.Vert, expected);
        StringAssert.Contains(RootPositionColorTextureProgram3D.Vert, expected);
    }

    /// <summary>Camera3D supports Z-up (+X forward, -Y right) basis and roll rotation.</summary>
    [TestMethod]
    public void Camera3D_ZUpBasis_ComputesRightHandedFrame()
    {
        var camera = new Camera3D(CameraBasis.ZUp);
        camera.ComputeVectors();

        Assert.AreEqual(new Vec3(1, 0, 0), camera.LookAt);
        Assert.AreEqual(new Vec3(0, -1, 0), camera.Right);
        Assert.AreEqual(new Vec3(0, 0, 1), camera.Up);

        camera.Rotation = (float.Pi / 2f, 0, 0);
        camera.ComputeVectors();

        Assert.AreEqual(0f, camera.LookAt.X, 0.0001f);
        Assert.AreEqual(1f, camera.LookAt.Y, 0.0001f);
        Assert.AreEqual(0f, camera.LookAt.Z, 0.0001f);
    }

    /// <summary>Perspective3D projects points in front of the camera and unprojects screen rays cleanly.</summary>
    [TestMethod]
    public void Perspective3D_TryProjectAndUnproject_RoundTripCenterRay()
    {
        var camera = new Camera3D(CameraBasis.ZUp) { Offset = (0, 0, 2) };
        camera.ComputeVectors();
        var perspective = new Perspective3D { Fov = 60f, Near = 0.1f, Far = 100f };
        Vec2 viewport = (800, 600);
        perspective.ComputeMatrix(viewport, camera);

        Assert.IsTrue(perspective.TryProject((10, 0, 2), viewport, out var center));
        Assert.AreEqual(400f, center.X, 0.1f);
        Assert.AreEqual(300f, center.Y, 0.1f);
        Assert.IsFalse(perspective.TryProject((-5, 0, 2), viewport, out _));

        var ray = perspective.Unproject(center, viewport);
        Assert.AreEqual(1f, ray.Direction.X, 0.001f);
        Assert.AreEqual(0f, ray.Direction.Y, 0.001f);
        Assert.AreEqual(0f, ray.Direction.Z, 0.001f);

        perspective.ComputeMatrix(viewport, camera, ProjectionDepthRange.ZeroToOne);
        Assert.IsTrue(perspective.TryProject((10, 0, 2), viewport, out var vkCenter));
        Assert.AreEqual(400f, vkCenter.X, 0.1f);
        Assert.AreEqual(300f, vkCenter.Y, 0.1f);

        var vkRay = perspective.Unproject(vkCenter, viewport);
        Assert.AreEqual(0.1f, vkRay.Origin.X, 0.001f);
        Assert.AreEqual(1f, vkRay.Direction.X, 0.001f);
        Assert.AreEqual(0f, vkRay.Direction.Y, 0.001f);
        Assert.AreEqual(0f, vkRay.Direction.Z, 0.001f);
    }
}
