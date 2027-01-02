namespace AlvorKit;

/// <summary>Provides atomic fluent layout combinator extensions for UI node mutators.</summary>
public static class UiLayoutExtensions
{
    extension<T>(EntMutator<T> mut) where T : IEntMut
    {
        /// <summary>Sets a fixed self-weighted size and clears any relative sizing.</summary>
        public EntMutator<T> FixedSizeV(Vec2 size) => mut
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0, 0))
            .SizeV(size);

        /// <summary>Fills the parent width with a fixed self-weighted height and clears any prior fixed width.</summary>
        public EntMutator<T> FillWidthV(float height) => mut
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1, 0))
            .SizeV((0, height));

        /// <summary>Fills the parent height with a fixed self-weighted width and clears any prior fixed height.</summary>
        public EntMutator<T> FillHeightV(float width) => mut
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((0, 1))
            .SizeV((width, 0));

        /// <summary>Configures proportional weighted sizing and clears any relative sizing.</summary>
        public EntMutator<T> FlexFillV() => mut
            .SizeWeightTypeV(SizeWeightType.Proportional)
            .SizeRelativeV((0, 0));

        /// <summary>Configures a non-interactive proportional spacer absorbing remaining weighted space.</summary>
        public EntMutator<T> Spacer() => mut
            .FlexFillV()
            .SizeV((0, 0))
            .IsSelectableV(false)
            .IsScrollableV(false)
            .IsFocusableV(false)
            .IsSilentFocusableV(false);
    }
}
