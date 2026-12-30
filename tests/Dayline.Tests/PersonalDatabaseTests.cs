using Dayline.Local;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Dayline.Tests;

public class PersonalDatabaseTests
{
    [Fact]
    public void MigratesOnceAndSeparatesAccounts()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "Dayline.sln"), "");
            var bin = root.CreateSubdirectory("src/client/bin").FullName;
            var owner = Guid.NewGuid();
            var old = root.CreateSubdirectory($"Dayline/{owner:N}");
            using var db = new SqliteConnection($"Data Source={old.FullName}/personal.db;Pooling=False");
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE sample(id INTEGER); INSERT INTO sample VALUES(1)";
            cmd.ExecuteNonQuery();
            var file = PersonalDatabase.Prepare(owner, bin, root.FullName);
            Assert.Equal(Path.Combine(root.FullName, "data", owner.ToString("N"), "personal.db"), file);
            cmd.CommandText = "DELETE FROM sample";
            cmd.ExecuteNonQuery();
            Assert.Equal(file, PersonalDatabase.Prepare(owner, bin, root.FullName));
            using var copy = new SqliteConnection($"Data Source={file};Pooling=False");
            copy.Open();
            using var read = copy.CreateCommand();
            read.CommandText = "SELECT id FROM sample";
            Assert.Equal(1L, read.ExecuteScalar());
            Assert.False(File.Exists(PersonalDatabase.Prepare(Guid.Empty, bin, root.FullName)));
        }
        finally { root.Delete(true); }
    }
}
