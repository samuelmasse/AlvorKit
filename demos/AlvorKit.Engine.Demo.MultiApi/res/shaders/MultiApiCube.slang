struct VsIn
{
    [[vk::location(0)]] float3 position : POSITION;
    [[vk::location(1)]] float3 color : COLOR;
    [[vk::location(2)]] float2 texCoord : TEXCOORD0;
};

struct VsOut
{
    float4 position : SV_Position;
    float3 color : COLOR;
    float2 texCoord : TEXCOORD0;
};

struct PushConstants
{
    column_major float4x4 mvp;
    float4 accent;
};

[[vk::push_constant]]
PushConstants pc;

[[vk::binding(0, 0)]]
Sampler2D cubeTexture;

[shader("vertex")]
VsOut vertexMain(VsIn input)
{
    VsOut output;
    output.position = mul(pc.mvp, float4(input.position, 1.0));
    output.color = input.color;
    output.texCoord = input.texCoord;
    return output;
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    float4 sampled = cubeTexture.Sample(input.texCoord);
    float3 tinted = lerp(input.color, pc.accent.rgb, 0.35);
    return float4(sampled.rgb * tinted, 1.0);
}
