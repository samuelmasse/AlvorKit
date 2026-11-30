import Lighting;

struct VsIn
{
    [[vk::location(0)]] float3 position : POSITION;
    [[vk::location(1)]] float3 normal : NORMAL;
    [[vk::location(2)]] float3 color : COLOR;
};

struct VsOut
{
    float4 position : SV_Position;
    float3 worldPos : TEXCOORD0;
    float3 worldNormal : TEXCOORD1;
    float3 color : COLOR;
};

struct CubeUniforms
{
    column_major float4x4 mvp;
    column_major float4x4 model;
    float4 cameraPos;
    float4 lightDir;
    float4 rimColor;
};

[[vk::binding(0, 0)]]
ConstantBuffer<CubeUniforms> uniforms;

[shader("vertex")]
VsOut vertexMain(VsIn input)
{
    float4 world = mul(uniforms.model, float4(input.position, 1.0));
    VsOut output;
    output.position = mul(uniforms.mvp, float4(input.position, 1.0));
    output.worldPos = world.xyz;
    output.worldNormal = mul((float3x3)uniforms.model, input.normal);
    output.color = input.color;
    return output;
}

[shader("fragment")]
float4 fragmentMain(VsOut input) : SV_Target
{
    float3 lit = EvaluateLitSurface(
        input.worldPos,
        input.worldNormal,
        input.color,
        uniforms.cameraPos.xyz,
        uniforms.lightDir.xyz,
        uniforms.rimColor.rgb);
    return float4(lit, 1.0);
}
