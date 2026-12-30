using Microsoft.Data.Sqlite;

namespace Dayline.Local;

public static class PersonalDatabase
{
    public static string Prepare(Guid owner) => Prepare(owner, AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    public static string Prepare(Guid owner, string executableDirectory, string localAppData)
    {
        var root = new DirectoryInfo(executableDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Dayline.sln")))
            root = root.Parent;

        var account = owner.ToString("N");
        var folder = Path.Combine(root?.FullName ?? executableDirectory, "data", account);
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, "personal.db");
        var legacy = Path.Combine(localAppData, "Dayline", account, "personal.db");
        if (File.Exists(target) || !File.Exists(legacy)) return target;

        // Snapshot the WAL as well. Publish only a complete database, never replace a newer one.
        var temporary = target + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var source = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = legacy, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
            using (var copy = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = temporary, Pooling = false }.ToString()))
            {
                source.Open();
                copy.Open();
                source.BackupDatabase(copy);
            }
            try { File.Move(temporary, target); }
            catch (IOException) when (File.Exists(target)) { }
        }
        finally { File.Delete(temporary); }
        return target;
    }
}
