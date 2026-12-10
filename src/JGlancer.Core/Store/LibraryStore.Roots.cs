using JGlancer.Core.Model;
using Microsoft.Data.Sqlite;

namespace JGlancer.Core.Store;

public sealed partial class LibraryStore
{
    /// <summary>
    /// Adds a library root and its top folder row. Never touches files. <paramref name="path"/> is absolute and
    /// canonical. Throws <see cref="RootAlreadyExistsException"/>, or <see cref="RootOverlapsException"/> when it lies
    /// inside a root, or contains one and <paramref name="absorbContained"/> is false. With it, the roots inside become
    /// part of the new one (<see cref="Absorb"/>, W-134), all in one transaction.
    /// </summary>
    public Task<RootFolder> AddRootAsync(
        string path, string? volumeId = null, bool isRecursive = true, bool isWatched = true, DateTimeOffset? now = null, bool absorbContained = false)
    {
        var normalized = LibraryPaths.Normalize(path);
        var addedAt = UnixMilliseconds.From(now ?? DateTimeOffset.UtcNow);
        return WriteAsync(connection =>
        {
            var contained = new List<RootRow>();
            foreach (var existing in Sql.Rows(connection, $"SELECT {RootRow.Columns} FROM root_folder ORDER BY id", RootRow.Read))
            {
                if (string.Equals(existing.Path, normalized, LibraryPaths.Comparison))
                {
                    throw new RootAlreadyExistsException(normalized);
                }
                if (LibraryPaths.IsSameOrInside(normalized, existing.Path))
                {
                    throw new RootOverlapsException(normalized, existing.Path);
                }
                if (LibraryPaths.IsSameOrInside(existing.Path, normalized))
                {
                    if (!absorbContained)
                    {
                        throw new RootOverlapsException(normalized, existing.Path);
                    }
                    contained.Add(existing);
                }
            }
            var id = Sql.Long(connection, """
                INSERT INTO root_folder (path, volume_uuid, is_recursive, is_watched, added_at)
                VALUES (@path, @volume, @recursive, @watched, @added) RETURNING id
                """, ("@path", normalized), ("@volume", volumeId), ("@recursive", isRecursive), ("@watched", isWatched), ("@added", addedAt)) ?? 0;
            Sql.Execute(connection, "INSERT INTO folder (root_id, parent_id, rel_path, name, state) VALUES (@root, NULL, '', @name, 0)",
                ("@root", id), ("@name", LibraryPaths.RootName(normalized)));
            foreach (var inner in contained)
            {
                Absorb(connection, id, normalized, inner);
            }
            return new RootFolder(id, normalized, volumeId, isRecursive, isWatched, UnixMilliseconds.ToDate(addedAt));
        });
    }

    /// <summary>
    /// Makes root <paramref name="inner"/>, which lies inside <paramref name="rootPath"/>, part of root
    /// <paramref name="rootId"/>: its folder rows move there under their new paths (its top folder becomes an ordinary
    /// folder), so its files keep their ids and with them their flags, albums, details and thumbnails; then the old
    /// root goes (and its folder icon with it).
    /// </summary>
    private static void Absorb(SqliteConnection connection, long rootId, string rootPath, RootRow inner)
    {
        var prefix = LibraryPaths.Relative(inner.Path, rootPath) ?? throw new ArgumentException($"{inner.Path} is not inside {rootPath}", nameof(inner));
        var parent = EnsureFolder(connection, rootId, LibraryPaths.ParentOf(prefix));
        Sql.Execute(connection, """
            UPDATE folder SET
              root_id = @root,
              rel_path = CASE WHEN rel_path = '' THEN @prefix ELSE @prefix || '/' || rel_path END,
              name = CASE WHEN parent_id IS NULL THEN @name ELSE name END,
              parent_id = CASE WHEN parent_id IS NULL THEN @parent ELSE parent_id END
            WHERE root_id = @inner
            """, ("@root", rootId), ("@prefix", prefix), ("@name", LibraryPaths.NameOf(prefix)), ("@parent", parent.Id), ("@inner", inner.Id));
        Sql.Execute(connection, "DELETE FROM root_folder WHERE id = @inner", ("@inner", inner.Id));
    }

    /// <summary>All roots, in the order they were added.</summary>
    public Task<IReadOnlyList<RootFolder>> RootsAsync() => ReadAsync<IReadOnlyList<RootFolder>>(connection =>
        Sql.Rows(connection, $"SELECT {RootRow.Columns} FROM root_folder ORDER BY id", r => RootRow.Read(r).ToModel()));

    /// <summary>One root; throws <see cref="RootNotFoundException"/>.</summary>
    public Task<RootFolder> RootAsync(long id) => ReadAsync(connection => RootRecord(connection, id).ToModel());

    /// <summary>Removes a root with all its folder and asset rows. Files on disk are untouched.</summary>
    public Task RemoveRootAsync(long id) => WriteAsync(connection =>
    {
        Sql.Execute(connection, "DELETE FROM root_folder WHERE id = @id", ("@id", id));
    });

    internal static RootRow RootRecord(SqliteConnection connection, long id) =>
        Sql.Rows(connection, $"SELECT {RootRow.Columns} FROM root_folder WHERE id = @id", RootRow.Read, ("@id", id)).FirstOrDefault()
        ?? throw new RootNotFoundException(id);
}
