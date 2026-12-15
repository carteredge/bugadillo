using Bugadillo.Core.Files;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Bugadillo.Core.Settings;

// A YAML settings file read as a tree, so keys the app doesn't know survive a rewrite. Keys are dotted paths
// ("saving.autoSave"). Comments don't survive: YamlDotNet doesn't keep them. A file that can't be parsed reads as
// empty and is never written over, so a typo can't cost the user the rest of the file.
public sealed class YamlSettingsFile
{
    private readonly YamlMappingNode root;
    private readonly SemaphoreSlim saving = new(1, 1);

    private YamlSettingsFile(string path, YamlMappingNode root, string? error)
    {
        Path = path;
        this.root = root;
        Error = error;
    }

    public string Path { get; }

    public string? Error { get; }

    public bool Exists => File.Exists(Path);

    public static async Task<YamlSettingsFile> LoadAsync(string path)
    {
        if (!File.Exists(path))
        {
            return new YamlSettingsFile(path, new YamlMappingNode(), null);
        }

        try
        {
            var content = await TextFile.ReadAsync(path);
            return Parse(path, content.Text);
        }
        catch (IOException exception)
        {
            return new YamlSettingsFile(path, new YamlMappingNode(), $"'{path}' couldn't be read: {exception.Message}");
        }
        catch (UnauthorizedAccessException exception)
        {
            return new YamlSettingsFile(path, new YamlMappingNode(), $"'{path}' couldn't be read: {exception.Message}");
        }
    }

    public static YamlSettingsFile Parse(string path, string text)
    {
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(text));
            if (stream.Documents.Count == 0)
            {
                return new YamlSettingsFile(path, new YamlMappingNode(), null);
            }

            return stream.Documents[0].RootNode is YamlMappingNode mapping
                ? new YamlSettingsFile(path, mapping, null)
                : new YamlSettingsFile(path, new YamlMappingNode(), $"'{path}' isn't a YAML mapping, so its settings are ignored.");
        }
        catch (YamlException exception)
        {
            return new YamlSettingsFile(path, new YamlMappingNode(), $"'{path}' isn't valid YAML, so its settings are ignored: {exception.Message}");
        }
    }

    public string? Get(string key) => Find(key) is YamlScalarNode scalar ? scalar.Value : null;

    public IReadOnlyList<string> GetList(string key) =>
        Find(key) is YamlSequenceNode sequence
            ? sequence.Children.OfType<YamlScalarNode>().Select(item => item.Value).OfType<string>().ToList()
            : [];

    public void Set(string key, string value) => SetNode(key, new YamlScalarNode(value));

    public void SetList(string key, IEnumerable<string> values) =>
        SetNode(key, new YamlSequenceNode(values.Select(value => new YamlScalarNode(value))));

    // Removes the key, and any sections it leaves empty.
    public void Remove(string key)
    {
        var names = key.Split('.');
        var chain = new List<YamlMappingNode> { root };
        foreach (var name in names[..^1])
        {
            if (!chain[^1].Children.TryGetValue(new YamlScalarNode(name), out var child) || child is not YamlMappingNode section)
            {
                return;
            }

            chain.Add(section);
        }

        chain[^1].Children.Remove(new YamlScalarNode(names[^1]));
        for (var depth = chain.Count - 1; depth > 0 && chain[depth].Children.Count == 0; depth--)
        {
            chain[depth - 1].Children.Remove(new YamlScalarNode(names[depth - 1]));
        }
    }

    public async Task SaveAsync()
    {
        if (Error is not null)
        {
            throw new InvalidOperationException($"'{Path}' wasn't read correctly, so it isn't written over.");
        }

        // Saves run one at a time, so a slower earlier save can't land after a later one.
        await saving.WaitAsync();
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            await TextFile.WriteAsync(Path, ToText(), LineEnding.Lf, byteOrderMark: false);
        }
        finally
        {
            saving.Release();
        }
    }

    public string ToText()
    {
        var writer = new StringWriter();
        new YamlStream(new YamlDocument(root)).Save(writer, assignAnchors: false);

        // YamlDotNet writes the system's line endings whatever the writer asks for.
        var text = LineEndings.ToLf(writer.ToString()).TrimEnd();
        return text.EndsWith("...", StringComparison.Ordinal) ? text[..^3].TrimEnd() + "\n" : text + "\n";
    }

    private YamlNode? Find(string key)
    {
        YamlNode? node = root;
        foreach (var name in key.Split('.'))
        {
            if (node is not YamlMappingNode mapping || !mapping.Children.TryGetValue(new YamlScalarNode(name), out node))
            {
                return null;
            }
        }

        return node;
    }

    private void SetNode(string key, YamlNode value)
    {
        var names = key.Split('.');
        var mapping = root;
        foreach (var name in names[..^1])
        {
            var nameNode = new YamlScalarNode(name);
            if (!mapping.Children.TryGetValue(nameNode, out var child) || child is not YamlMappingNode section)
            {
                section = new YamlMappingNode();
                mapping.Children[nameNode] = section;
            }

            mapping = section;
        }

        mapping.Children[new YamlScalarNode(names[^1])] = value;
    }
}
