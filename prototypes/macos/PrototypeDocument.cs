using Editor.Core.Editing;
using Editor.Core.Model;

namespace Jilo.MacPrototype;

internal sealed class PrototypeDocument(Document initial)
{
    private Document opened = initial;
    private Document? copied;

    public string? Path { get; private set; }

    public EditorSession Open(string file)
    {
        string fullPath = System.IO.Path.GetFullPath(file);
        var session = new EditorSession(ProjectFile.Peek(fullPath));
        Path = fullPath;
        opened = session.Document;
        copied = null;
        return session;
    }

    public void SaveCopy(string target, Document document)
    {
        target = System.IO.Path.GetFullPath(target);
        string name = System.IO.Path.GetFileName(target);
        string directory = System.IO.Path.GetDirectoryName(target)!;
        // Keep case variants of occupied names consistent across file systems.
        if (string.Equals(target, Path, StringComparison.OrdinalIgnoreCase) ||
            Directory.EnumerateFileSystemEntries(directory).Any(entry =>
                string.Equals(System.IO.Path.GetFileName(entry), name, StringComparison.OrdinalIgnoreCase)))
            throw new IOException($"'{name}' is already in use. Choose another name.");

        // Copy stages the complete document beside its destination and publishes it without overwrite.
        // The final move still rejects a file created after the name check.
        ProjectFile.Copy(Path ?? target, target, document);
        copied = document;
    }

    public bool IsModified(Document document)
    {
        if (ReferenceEquals(document, opened) || ReferenceEquals(document, copied)) return false;
        string content = document.Serialize();
        return content != opened.Serialize() && (copied is null || content != copied.Serialize());
    }
}
