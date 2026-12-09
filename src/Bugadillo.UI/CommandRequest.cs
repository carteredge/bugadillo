namespace Bugadillo.UI;

// A command to run, by its name in Commands, with what the editor needs for it (such as a table size).
public sealed record CommandRequest(string Command, object? Arguments = null);

public sealed record TableSize(int Rows, int Columns);
