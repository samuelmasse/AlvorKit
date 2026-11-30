module Lighting;

/// Evaluates hemisphere ambient + Lambert diffuse + Blinn-Phong specular + Fresnel rim shading.
public float3 EvaluateLitSurface(
    float3 worldPos,
    float3 worldNormal,
    float3 albedo,
    float3 cameraPos,
    float3 lightDir,
    float3 rimColor)
{
    float3 n = normalize(worldNormal);
    float3 l = normalize(lightDir);
    float3 v = normalize(cameraPos - worldPos);
    float3 h = normalize(l + v);

    float ndl = max(dot(n, l), 0.0);
    float ndh = max(dot(n, h), 0.0);
    float fresnel = pow(1.0 - max(dot(n, v), 0.0), 3.0);

    float3 hemiAmbient = lerp(float3(0.08, 0.10, 0.16), float3(0.20, 0.25, 0.34), n.y * 0.5 + 0.5);
    float3 diffuse = albedo * (hemiAmbient + ndl * 0.92);
    float3 specular = float3(1.0, 0.98, 0.94) * pow(ndh, 48.0) * 0.55;
    float3 rim = rimColor * fresnel * 0.65;

    return diffuse + specular + rim;
}

/// Evaluates an atmospheric backdrop gradient with a soft radial horizon glow.
public float3 EvaluateBackdrop(float2 uv, float time, float3 horizonColor, float3 zenithColor)
{
    float vertical = saturate(uv.y);
    float3 sky = lerp(horizonColor, zenithColor, pow(vertical, 0.72));

    float2 centered = uv - float2(0.5 + sin(time * 0.4) * 0.06, 0.42);
    float radial = exp(-dot(centered, centered) * 6.5);
    float3 glow = lerp(horizonColor, float3(0.75, 0.88, 1.0), 0.45) * radial * 0.32;

    float vignette = 1.0 - smoothstep(0.45, 1.05, length(uv - float2(0.5, 0.5)) * 1.25);
    return (sky + glow) * lerp(0.72, 1.0, vignette);
}
