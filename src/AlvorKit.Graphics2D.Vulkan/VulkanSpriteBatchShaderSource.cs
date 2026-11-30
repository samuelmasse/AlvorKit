namespace AlvorKit;

/// <summary>Provides the built-in Slang shader source for Vulkan two-dimensional sprite batching.</summary>
internal static class VulkanSpriteBatchShaderSource
{
    /// <summary>Maximum number of textures bound in one sprite batch descriptor set.</summary>
    internal const int TextureSlots = 16;

    /// <summary>Returns the Slang module source defining <c>vertexMain</c> and <c>fragmentMain</c>.</summary>
    internal static string Source() =>
        """
        struct VsIn
        {
            [[vk::location(0)]] float2 position : POSITION;
            [[vk::location(1)]] float4 color : COLOR;
            [[vk::location(2)]] float2 texCoord : TEXCOORD0;
            [[vk::location(3)]] float texIndex : TEXCOORD1;
        };

        struct VsOut
        {
            float4 position : SV_Position;
            float4 color : COLOR;
            float2 texCoord : TEXCOORD0;
            nointerpolation float texIndex : TEXCOORD1;
        };

        [[vk::binding(0, 0)]]
        Sampler2D texSamplers[16];

        [shader("vertex")]
        VsOut vertexMain(VsIn input)
        {
            VsOut output;
            output.position = float4(input.position, 0.0, 1.0);
            output.color = input.color;
            output.texCoord = input.texCoord;
            output.texIndex = input.texIndex;
            return output;
        }

        [shader("fragment")]
        float4 fragmentMain(VsOut input) : SV_Target
        {
            int idx = int(input.texIndex);
            float4 texColor = float4(1.0, 1.0, 1.0, 1.0);
            switch (idx)
            {
                case 0: texColor = texSamplers[0].Sample(input.texCoord); break;
                case 1: texColor = texSamplers[1].Sample(input.texCoord); break;
                case 2: texColor = texSamplers[2].Sample(input.texCoord); break;
                case 3: texColor = texSamplers[3].Sample(input.texCoord); break;
                case 4: texColor = texSamplers[4].Sample(input.texCoord); break;
                case 5: texColor = texSamplers[5].Sample(input.texCoord); break;
                case 6: texColor = texSamplers[6].Sample(input.texCoord); break;
                case 7: texColor = texSamplers[7].Sample(input.texCoord); break;
                case 8: texColor = texSamplers[8].Sample(input.texCoord); break;
                case 9: texColor = texSamplers[9].Sample(input.texCoord); break;
                case 10: texColor = texSamplers[10].Sample(input.texCoord); break;
                case 11: texColor = texSamplers[11].Sample(input.texCoord); break;
                case 12: texColor = texSamplers[12].Sample(input.texCoord); break;
                case 13: texColor = texSamplers[13].Sample(input.texCoord); break;
                case 14: texColor = texSamplers[14].Sample(input.texCoord); break;
                case 15: texColor = texSamplers[15].Sample(input.texCoord); break;
            }
            return texColor * input.color;
        }
        """;
}
