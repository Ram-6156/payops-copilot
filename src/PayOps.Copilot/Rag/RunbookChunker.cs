namespace PayOps.Copilot.Rag;

public static class RunbookChunker
{
    /// <summary>One chunk per "## " section, prefixed with the document title so each chunk stands alone.</summary>
    public static List<RunbookChunk> Chunk(string source, string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var title = lines.FirstOrDefault(l => l.StartsWith("# "))?[2..].Trim() ?? source;
        var chunks = new List<RunbookChunk>();
        string? heading = null;
        var body = new List<string>();

        void Flush()
        {
            var text = string.Join('\n', body).Trim();
            if (heading is not null && text.Length > 0) chunks.Add(new RunbookChunk(source, heading, $"{title} - {heading}\n{text}"));
            body.Clear();
        }

        foreach (var line in lines)
        {
            if (line.StartsWith("## ")) { Flush(); heading = line[3..].Trim(); }
            else if (!line.StartsWith("# ")) body.Add(line);
        }
        Flush();
        return chunks;
    }
}
