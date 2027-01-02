namespace AlvorKit;

/// <summary>Delegate-backed <see cref="IMenuStory"/> convenience implementation for concise story authoring.</summary>
/// <param name="id">Stable slash-delimited story identifier.</param>
/// <param name="category">Display category grouping this story.</param>
/// <param name="isReferenceGallery">Whether this story is included in reference gallery sweeps.</param>
/// <param name="mount">Callback mounting the story's UI subtree.</param>
/// <param name="play">Optional callback executing post-mount deterministic interactions.</param>
/// <param name="expectNoScrollOverflow">Whether scrollable containers in this story must fit without scrolling.</param>
public class MenuStory(
    string id,
    string category,
    bool isReferenceGallery,
    Action<WorkbenchStoryContext> mount,
    Action<WorkbenchDriver>? play,
    bool expectNoScrollOverflow) : IMenuStory
{
    /// <inheritdoc />
    public string Id => id;

    /// <inheritdoc />
    public string Category => category;

    /// <inheritdoc />
    public bool IsReferenceGallery => isReferenceGallery;

    /// <inheritdoc />
    public bool ExpectNoScrollOverflow => expectNoScrollOverflow;

    /// <summary>Creates a story with a post-mount play hook and default scroll auditing.</summary>
    public MenuStory(
        string id,
        string category,
        bool isReferenceGallery,
        Action<WorkbenchStoryContext> mount,
        Action<WorkbenchDriver>? play)
        : this(id, category, isReferenceGallery, mount, play, false) { }

    /// <summary>Creates a story without a post-mount play hook.</summary>
    public MenuStory(string id, string category, bool isReferenceGallery, Action<WorkbenchStoryContext> mount)
        : this(id, category, isReferenceGallery, mount, null, false) { }

    /// <summary>Creates a story without a post-mount play hook and explicit no-scroll expectation.</summary>
    public MenuStory(
        string id,
        string category,
        bool isReferenceGallery,
        bool expectNoScrollOverflow,
        Action<WorkbenchStoryContext> mount)
        : this(id, category, isReferenceGallery, mount, null, expectNoScrollOverflow) { }

    /// <summary>Creates a non-gallery story without a post-mount play hook.</summary>
    public MenuStory(string id, string category, Action<WorkbenchStoryContext> mount)
        : this(id, category, false, mount, null, false) { }

    /// <summary>Creates a non-gallery story with a post-mount play hook.</summary>
    public MenuStory(string id, string category, Action<WorkbenchStoryContext> mount, Action<WorkbenchDriver> play)
        : this(id, category, false, mount, play, false) { }

    /// <inheritdoc />
    public void Mount(WorkbenchStoryContext context) => mount(context);

    /// <inheritdoc />
    public void Play(WorkbenchDriver driver) => play?.Invoke(driver);
}
