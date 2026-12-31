using System.Text.Json;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

namespace Jilo.MacPrototype;

internal static class DocumentCheck
{
    public static bool Run()
    {
        bool good = true;
        var workspace = Directory.CreateTempSubdirectory("jilo-document-");
        try
        {
            string source = Target("Boardroom.jilo");
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Boardroom.json"), source);
            string hash = Hash(source);
            var untitled = EditorSession.Empty();
            var file = new PrototypeDocument(untitled.Document);
            Check(file.Path is null && !file.IsModified(untitled.Document), "starts with a clean untitled document");

            var session = file.Open(source);
            var original = session.Document;
            Check(file.Path == source && !file.IsModified(original) &&
                Directory.EnumerateFileSystemEntries(workspace.FullName).SequenceEqual([source]), "opens Boardroom through Peek without side files");

            Edit("Boardroom with edits");
            var edited = session.Document;
            Edit("Boardroom after a second edit");
            var later = session.Document;
            session.Undo();
            Check(StayedEdited(), "tracks the edit with undo and redo available");

            string broken = Target("broken.jilo");
            File.WriteAllText(broken, "{");
            Check(Rejects(() => file.Open(broken)) && StayedEdited(), "invalid open preserves the document and history");
            Check(Rejects(() => file.Open(Target("missing.jilo"))) && StayedEdited(), "missing open preserves the document and history");

            Refuses(source, "original path");
            Refuses(Target("boardroom.jilo"), "case variant of original");

            string link = Target("link.jilo");
            File.CreateSymbolicLink(link, source);
            Refuses(link, "symbolic link to original");
            Check(new FileInfo(link).LinkTarget == source, "preserves the symbolic link to the original");

            string missing = Target("link-target.jilo");
            string dangling = Target("dangling.jilo");
            File.CreateSymbolicLink(dangling, missing);
            Refuses(dangling, "dangling symbolic link");
            Check(new FileInfo(dangling).LinkTarget == missing && !File.Exists(missing), "preserves the dangling link and absent target");

            string occupied = Target("Occupied.jilo");
            File.WriteAllText(occupied, "existing contents");
            string occupiedHash = Hash(occupied);
            Refuses(occupied, "occupied name");
            Refuses(Target("occupied.jilo"), "case variant of occupied name");
            Check(Hash(occupied) == occupiedHash, "preserves the occupied file");

            string denied = Directory.CreateDirectory(Target("read-only")).FullName;
            if (!OperatingSystem.IsWindows())
            {
                var permissions = File.GetUnixFileMode(denied);
                try
                {
                    File.SetUnixFileMode(denied, permissions & ~(UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite));
                    Refuses(Path.Combine(denied, "copy.jilo"), "unwritable directory");
                    Check(!Directory.EnumerateFileSystemEntries(denied).Any(), "failed write leaves no partial copy");
                }
                finally { File.SetUnixFileMode(denied, permissions); }
            }

            string destination = Target("Boardroom copy.jilo");
            file.SaveCopy(destination, session.Document);
            Check(file.Path == source && ReferenceEquals(session.Document, edited) && session.CanUndo && session.CanRedo &&
                !file.IsModified(session.Document) && !file.IsModified(original), "successful copy preserves the source path and both history directions");
            string copyHash = Hash(destination);
            Check(Rejects(() => file.SaveCopy(destination, later)) && Hash(destination) == copyHash &&
                !file.IsModified(edited) && file.IsModified(later), "failed repeat save preserves the existing copy and its clean state");

            var reopened = new PrototypeDocument(untitled.Document).Open(destination);
            Check(reopened.TextOf("room-name") == "Boardroom with edits" &&
                JsonNode.DeepEquals(JsonNode.Parse(reopened.Document.Serialize()), JsonNode.Parse(edited.Serialize())),
                "reopened copy preserves edits, IDs and links across the full document");
            Check(session.Redo() && ReferenceEquals(session.Document, later) && file.IsModified(session.Document) &&
                session.Undo() && ReferenceEquals(session.Document, edited) && !file.IsModified(session.Document) &&
                session.Undo() && ReferenceEquals(session.Document, original) && !file.IsModified(session.Document),
                "history traverses edits across both clean states");

            _ = file.Open(destination);
            Check(file.Path == destination && !file.IsModified(edited) && file.IsModified(original),
                "successful open resets clean states to the newly opened document");
            Check(Hash(source) == hash && Hash(occupied) == occupiedHash, "original and occupied destination hashes are unchanged");

            string numbered = Target("Numbered.jilo");
            var numberedData = JsonNode.Parse(File.ReadAllText(source))!;
            var button = numberedData["document"]!["pages"]![0]!["layers"]![2]!;
            button["objectId"] = 194;
            button["controlId"] = 903;
            File.WriteAllText(numbered, numberedData.ToJsonString());
            var numberedSession = file.Open(numbered);
            string numberedCopy = Target("Numbered copy.jilo");
            file.SaveCopy(numberedCopy, numberedSession.Document);
            var numberedResult = ProjectFile.Peek(numberedCopy);
            var numberedButton = numberedResult.Snapshot()["pages"]![0]!["layers"]![2]!;
            Check(JsonNode.DeepEquals(JsonNode.Parse(numberedResult.Serialize()), JsonNode.Parse(numberedSession.Document.Serialize())) &&
                numberedButton["objectId"]?.GetValue<int>() == 194 && numberedButton["controlId"]?.GetValue<int>() == 903,
                "reopened numbered variant preserves control and object IDs");

            string shared = Target("Concurrent copy.jilo");
            bool firstRejected = false, secondRejected = false;
            Parallel.Invoke(
                () => firstRejected = Rejects(() => new PrototypeDocument(original).SaveCopy(shared, edited)),
                () => secondRejected = Rejects(() => new PrototypeDocument(original).SaveCopy(shared, later)));
            Check(firstRejected != secondRejected && ProjectFile.Peek(shared).Serialize() ==
                (firstRejected ? later : edited).Serialize(), "concurrent saves publish a single complete copy");

            void Edit(string words)
            {
                session.BeginText("room-name");
                session.EndText(words);
            }

            bool StayedEdited() => file.Path == source && ReferenceEquals(session.Document, edited) &&
                session.CanUndo && session.CanRedo && file.IsModified(edited);

            void Refuses(string target, string what) =>
                Check(Rejects(() => file.SaveCopy(target, session.Document)) && StayedEdited() &&
                    Hash(source) == hash, $"refuses {what} and preserves the original and history");
        }
        catch (Exception ex)
        {
            Check(false, ex.ToString());
        }
        finally { workspace.Delete(recursive: true); }
        return good;

        string Target(string name) => Path.Combine(workspace.FullName, name);

        void Check(bool passed, string what)
        {
            good &= passed;
            Console.WriteLine($"{(passed ? "PASS" : "FAIL")} document: {what}");
        }
    }

    private static string Hash(string path) => ProjectFile.Hash(File.ReadAllBytes(path));

    private static bool Rejects(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return true; }
        return false;
    }
}
