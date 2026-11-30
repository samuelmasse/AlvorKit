import Lighting;

struct VsIn
{
    [[vk::location(0)]] float3 position : POSITION;
    [[vk::location(1)]] float3 normal : NORMAL;
};

struct VsOut
{
    float4 position : SV_Position;
    float3 normal : NORMAL;
};

struct DiamondPush
{
    column_major float4x4 mvp;
    float4 glowColor;
};

[[vk::push_constant]]
DiamondPush pc;

[shader("vertex")]
VsOut vertexMain(VsIn input)
{
    VsOut output;
    output.position = mul(pc.mvp, float4(input.position, 1.0));
    output.normal = input.normal;
    return output;
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    float3 n = normalize(input.normal);
    float facet = 0.55 + 0.45 * saturate(dot(n, normalize(float3(0.4, 0.8, 0.6))));
    return float4(pc.glowColor.rgb * facet + float3(0.18, 0.22, 0.28), 1.0);
}
