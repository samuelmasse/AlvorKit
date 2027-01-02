namespace AlvorKit;

/// <summary>Isolated per-story injector scope discarded on story switch or hot reload.</summary>
[WorkbenchStory]
public class WorkbenchStoryScope : InjectorScope<WorkbenchStoryAttribute>;
