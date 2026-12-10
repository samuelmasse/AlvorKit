namespace AlvorKit;

/// <summary>Reads the persisted state of one known AlvorSense session.</summary>
/// <param name="Id">Session id selected by the start command.</param>
internal record AlvorSenseStatusCommand(string Id) : AlvorSenseCommand;
