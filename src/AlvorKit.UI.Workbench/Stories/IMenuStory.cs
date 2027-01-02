namespace AlvorKit;

/// <summary>Describes one mountable, deterministically verifiable UI story hosted by <see cref="WorkbenchHost"/>.</summary>
public interface IMenuStory
{
    /// <summary>Gets the stable slash-delimited story identifier, such as <c>Gallery/MainMenu</c>.</summary>
    string Id { get; }

    /// <summary>Gets the display category grouping this story in the workbench sidebar.</summary>
    string Category { get; }

    /// <summary>Gets whether this story belongs to the visual reference gallery run by <c>gallery</c>.</summary>
    bool IsReferenceGallery { get; }

    /// <summary>Gets whether any scrollable container in this story must fit its content without scrolling.</summary>
    bool ExpectNoScrollOverflow => false;

    /// <summary>Mounts the story's UI nodes into <see cref="WorkbenchStoryContext.Slot"/>.</summary>
    void Mount(WorkbenchStoryContext context);

    /// <summary>Runs optional deterministic post-mount interactions before final capture and auditing.</summary>
    void Play(WorkbenchDriver driver);
}
