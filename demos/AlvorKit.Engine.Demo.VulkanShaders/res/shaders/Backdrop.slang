import Lighting;

struct VsOut
{
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

struct BackdropParams
{
    float4 horizonColor;
    float4 zenithColor;
    float4 timeAndUnused;
};

[[vk::push_constant]]
BackdropParams pc;

[shader("vertex")]
VsOut vertexMain(uint vertexId : SV_VertexID)
{
    // Fullscreen triangle covering clip space [-1, 1] without a vertex buffer.
    float2 pos = float2((vertexId == 1) ? 3.0 : -1.0, (vertexId == 2) ? 3.0 : -1.0);
    VsOut output;
    output.position = float4(pos, 0.9999, 1.0);
    output.uv = pos * 0.5 + 0.5;
    return output;
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    float3 color = EvaluateBackdrop(input.uv, pc.timeAndUnused.x, pc.horizonColor.rgb, pc.zenithColor.rgb);
    return float4(color, 1.0);
}
