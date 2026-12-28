namespace AlvorKit;

/// <summary>Executes immediate GPU image-to-image region copies between <see cref="VulkanTextureBackend"/> images.</summary>
internal static unsafe class VulkanTextureCopy
{
    /// <summary>Copies level-zero regions from <paramref name="source"/> into cleared <paramref name="destination"/>.</summary>
    internal static void CopyRegions(
        VkLayer layer,
        VulkanImmediateSubmitter submitter,
        VulkanTextureBackend source,
        VulkanTextureBackend destination,
        ReadOnlySpan<TextureCopyRegion> regions)
    {
        var copies = new VkImageCopy[regions.Length];

        for (var i = 0; i < regions.Length; i++)
        {
            var r = regions[i];
            copies[i] = new()
            {
                SrcSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
                SrcOffset = new() { X = (int)r.SourceOrigin.X, Y = (int)r.SourceOrigin.Y, Z = 0 },
                DstSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
                DstOffset = new() { X = (int)r.DestinationOrigin.X, Y = (int)r.DestinationOrigin.Y, Z = 0 },
                Extent = new() { Width = r.Size.X, Height = r.Size.Y, Depth = 1 },
            };
        }

        var vk = layer.Vk;
        var srcImg = source.Image;
        var dstImg = destination.Image;
        var dstMips = destination.MipLevels;

        submitter.Submit(cmd =>
        {
            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                srcImg,
                VkImageLayout.ShaderReadOnlyOptimal,
                VkImageLayout.TransferSrcOptimal,
                0,
                1,
                VkImageAspectFlags.Color);

            VulkanImmediateSubmitter.TransitionImageLayout(
                vk,
                cmd,
                dstImg,
                VkImageLayout.Undefined,
                VkImageLayout.TransferDstOptimal,
                dstMips,
                VkImageAspectFlags.Color);

            var clearColor = default(VkClearColorValue);
            var range = new VkImageSubresourceRange
            {
                AspectMask = VkImageAspectFlags.Color,
                BaseMipLevel = 0,
                LevelCount = dstMips,
                BaseArrayLayer = 0,
                LayerCount = 1,
            };
            vk.CmdClearColorImage(cmd, dstImg, VkImageLayout.TransferDstOptimal, &clearColor, 1, &range);

            fixed (VkImageCopy* pCopies = copies)
            {
                vk.CmdCopyImage(
                    cmd, srcImg, VkImageLayout.TransferSrcOptimal,
                    dstImg, VkImageLayout.TransferDstOptimal, (uint)copies.Length, pCopies);
            }

            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                srcImg,
                VkImageLayout.TransferSrcOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                0,
                1,
                VkImageAspectFlags.Color);

            VulkanImmediateSubmitter.TransitionImageLayout(
                vk,
                cmd,
                dstImg,
                VkImageLayout.TransferDstOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                dstMips,
                VkImageAspectFlags.Color);
        });
    }
}
