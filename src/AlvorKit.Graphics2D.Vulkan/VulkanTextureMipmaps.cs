namespace AlvorKit;

/// <summary>Computes mip counts and records Vulkan linear blit chains for 2D color textures.</summary>
internal static unsafe class VulkanTextureMipmaps
{
    /// <summary>Computes the full mipmap chain length for a 2D texture of <paramref name="dimensions"/>.</summary>
    internal static uint ComputeLevels(Vec2u dimensions) =>
        (uint)Math.Floor(Math.Log2(Math.Max(1u, Math.Max(dimensions.X, dimensions.Y)))) + 1u;

    /// <summary>Generates levels 1 through <paramref name="mipLevels"/> - 1 and transitions all levels to shader-read layout.</summary>
    internal static void Generate(Vk vk, VkCommandBuffer cmd, VkImage img, Vec2u baseSize, uint mipLevels)
    {
        var mipWidth = (int)baseSize.X;
        var mipHeight = (int)baseSize.Y;

        for (uint level = 1; level < mipLevels; level++)
        {
            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                img,
                VkImageLayout.TransferDstOptimal,
                VkImageLayout.TransferSrcOptimal,
                level - 1,
                1,
                VkImageAspectFlags.Color);

            var nextWidth = Math.Max(1, mipWidth / 2);
            var nextHeight = Math.Max(1, mipHeight / 2);

            var blit = new VkImageBlit
            {
                SrcSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = level - 1, BaseArrayLayer = 0, LayerCount = 1 },
                DstSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = level, BaseArrayLayer = 0, LayerCount = 1 },
            };
            blit.SrcOffsets[0] = new() { X = 0, Y = 0, Z = 0 };
            blit.SrcOffsets[1] = new() { X = mipWidth, Y = mipHeight, Z = 1 };
            blit.DstOffsets[0] = new() { X = 0, Y = 0, Z = 0 };
            blit.DstOffsets[1] = new() { X = nextWidth, Y = nextHeight, Z = 1 };

            vk.CmdBlitImage(
                cmd,
                img,
                VkImageLayout.TransferSrcOptimal,
                img,
                VkImageLayout.TransferDstOptimal,
                1,
                &blit,
                VkFilter.Linear);

            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                img,
                VkImageLayout.TransferSrcOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                level - 1,
                1,
                VkImageAspectFlags.Color);

            mipWidth = nextWidth;
            mipHeight = nextHeight;
        }

        VulkanImmediateSubmitter.TransitionImageLayoutRange(
            vk,
            cmd,
            img,
            VkImageLayout.TransferDstOptimal,
            VkImageLayout.ShaderReadOnlyOptimal,
            mipLevels - 1,
            1,
            VkImageAspectFlags.Color);
    }
}
