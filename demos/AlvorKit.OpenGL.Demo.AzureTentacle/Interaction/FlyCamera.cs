namespace AlvorKit;

/// <summary>Tracks a Minecraft-style free camera for inspecting the static GLB model.</summary>
public class FlyCamera(Vec3 initialPosition, float initialYaw, float initialPitch)
{
    private const float MoveSpeed = 2.4f;
    private const float FastMoveSpeed = 7.0f;
    private const float MouseSensitivity = 0.0022f;
    private const float MaxPitch = (MathF.PI * 0.5f) - 0.02f;

    private Vec3 position = initialPosition;
    private float yaw = initialYaw;
    private float pitch = Math.Clamp(initialPitch, -MaxPitch, MaxPitch);
    private bool needsCursorSeed = true;

    /// <summary>Updates look and movement only while the camera controls are captured.</summary>
    public void Update(Vec2 lookDelta, Vec2 moveInput, float verticalInput, bool boost, float elapsedSeconds, bool mouseTracking)
    {
        if (!mouseTracking)
        {
            ResetMouseTracking();
            return;
        }

        UpdateLook(lookDelta);
        UpdatePosition(moveInput, verticalInput, boost, elapsedSeconds);
    }

    /// <summary>Forces the next mouse-look update to seed its cursor position instead of applying a delta.</summary>
    public void ResetMouseTracking() => needsCursorSeed = true;

    /// <summary>Creates a right-handed view matrix for the current camera state.</summary>
    public Mat4 CreateViewMatrix() => Mat4.LookTo(position, Forward(), Vec3.UnitY);

    private void UpdateLook(Vec2 lookDelta)
    {
        if (needsCursorSeed)
        {
            needsCursorSeed = false;
            return;
        }

        yaw += lookDelta.X * MouseSensitivity;
        pitch = Math.Clamp(pitch - lookDelta.Y * MouseSensitivity, -MaxPitch, MaxPitch);
    }

    private void UpdatePosition(Vec2 moveInput, float verticalInput, bool boost, float elapsedSeconds)
    {
        var forward = ForwardOnGround();
        var right = Right();
        var movement =
            forward * (-moveInput.Y) +
            right * moveInput.X +
            Vec3.UnitY * verticalInput;

        if (movement.LengthSquared <= 0f)
            return;

        var speed = boost ? FastMoveSpeed : MoveSpeed;
        position += Vec3.Normalize(movement) * speed * MathF.Max(0f, elapsedSeconds);
    }

    private Vec3 Forward()
    {
        var yawSin = MathF.Sin(yaw);
        var yawCos = MathF.Cos(yaw);
        var pitchSin = MathF.Sin(pitch);
        var pitchCos = MathF.Cos(pitch);
        return Vec3.Normalize((yawSin * pitchCos, pitchSin, -yawCos * pitchCos));
    }

    private Vec3 ForwardOnGround()
    {
        var yawSin = MathF.Sin(yaw);
        var yawCos = MathF.Cos(yaw);
        return Vec3.Normalize((yawSin, 0f, -yawCos));
    }

    private Vec3 Right()
    {
        var yawSin = MathF.Sin(yaw);
        var yawCos = MathF.Cos(yaw);
        return Vec3.Normalize((yawCos, 0f, yawSin));
    }
}
