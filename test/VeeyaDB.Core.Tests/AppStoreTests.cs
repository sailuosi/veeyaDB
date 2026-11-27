using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class AppStoreTests
{
    [Fact]
    public void Saves_connection_and_reopens_query()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
        try
        {
            var store = new AppStore(file);
            store.Initialize();
            var profile = new ConnectionProfile
            {
                Name = "本地",
                Kind = DatabaseKind.Sqlite,
                FilePath = "demo.db",
                Password = "secret"
            };
            store.SaveConnection(profile, 0);
            var document = new QueryDocument
            {
                SqlText = "SELECT 1",
                IsOpen = true,
                Title = "试查",
                ConnectionId = profile.Id,
                DatabaseName = "demo"
            };
            store.SaveDocument(document);

            var loaded = store.ListConnections().Single();
            Assert.Equal("secret", loaded.Password);
            Assert.Equal(DBCash.DynamicStart, loaded.Slot);
            var open = store.ListOpenDocuments().Single();
            Assert.Equal("SELECT 1", open.SqlText);
            Assert.Equal("试查", open.Title);
            Assert.Equal(profile.Id, open.ConnectionId);
            Assert.Equal("demo", open.DatabaseName);

            store.DeleteDocument(document.Id);
            Assert.Empty(store.ListScripts());
        }
        finally
        {
            SqliteCleanup.Delete(file);
        }
    }

    [Fact]
    public void Deletes_connection()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
        try
        {
            var store = new AppStore(file);
            store.Initialize();
            var profile = new ConnectionProfile
            {
                Name = "待删",
                Kind = DatabaseKind.Sqlite,
                FilePath = "gone.db"
            };
            store.SaveConnection(profile, 0);
            Assert.Single(store.ListConnections());

            store.DeleteConnection(profile.Id);
            Assert.Empty(store.ListConnections());
        }
        finally
        {
            SqliteCleanup.Delete(file);
        }
    }
}

file static class SqliteCleanup
{
    public static void Delete(string file)
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }
}
