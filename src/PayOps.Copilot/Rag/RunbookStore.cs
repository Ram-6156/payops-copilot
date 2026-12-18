using Microsoft.Extensions.AI;
using Npgsql;
using Pgvector;

namespace PayOps.Copilot.Rag;

/// <summary>Runbook sections and their embeddings in Postgres (pgvector). Table: created in the AddCopilot migration.</summary>
public class RunbookStore(NpgsqlDataSource dataSource, IEmbeddingGenerator<string, Embedding<float>> embedder)
{
    // nomic-embed-text is trained with these task prefixes; retrieval is noticeably worse without them.
    private const string DocumentPrefix = "search_document: ";
    private const string QueryPrefix = "search_query: ";

    // Raw SQL on purpose: the table has a vector column, which the shared EF model can't hold (tests run it on SQLite).
    private const string DeleteAllSql = "DELETE FROM runbook_chunks";
    private const string InsertSql = "INSERT INTO runbook_chunks (source, heading, content, embedding) VALUES ($1, $2, $3, $4)";
    private const string NearestSql =
        "SELECT source, heading, content, 1 - (embedding <=> $1) FROM runbook_chunks ORDER BY embedding <=> $1 LIMIT $2";

    public async Task<int> IngestAsync(string runbooksDirectory, CancellationToken ct = default)
    {
        var chunks = Directory.GetFiles(runbooksDirectory, "*.md")
            .OrderBy(f => f)
            .SelectMany(f => RunbookChunker.Chunk(Path.GetFileName(f), File.ReadAllText(f)))
            .ToList();
        if (chunks.Count == 0) throw new InvalidOperationException($"No runbooks found in {runbooksDirectory}.");

        var embeddings = await embedder.GenerateAsync(chunks.Select(c => DocumentPrefix + c.Content), cancellationToken: ct);

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await using (var delete = new NpgsqlCommand(DeleteAllSql, conn, tx))
            await delete.ExecuteNonQueryAsync(ct);

        // One command reused for every row: only the parameter values change.
        await using var insert = new NpgsqlCommand(InsertSql, conn, tx);
        for (var p = 0; p < 4; p++) insert.Parameters.Add(new NpgsqlParameter()); // $1..$4
        for (var i = 0; i < chunks.Count; i++)
        {
            insert.Parameters[0].Value = chunks[i].Source;
            insert.Parameters[1].Value = chunks[i].Heading;
            insert.Parameters[2].Value = chunks[i].Content;
            insert.Parameters[3].Value = new Vector(embeddings[i].Vector);
            await insert.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
        return chunks.Count;
    }

    public virtual async Task<List<RunbookHit>> SearchAsync(string query, int take = 3, CancellationToken ct = default)
    {
        var embedding = await embedder.GenerateVectorAsync(QueryPrefix + query, cancellationToken: ct);
        await using var cmd = dataSource.CreateCommand(NearestSql);
        cmd.Parameters.AddWithValue(new Vector(embedding));
        cmd.Parameters.AddWithValue(take);

        var hits = new List<RunbookHit>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            hits.Add(new RunbookHit(reader.GetString(0), reader.GetString(1), reader.GetString(2), Math.Round(reader.GetDouble(3), 3)));
        return hits;
    }
}
