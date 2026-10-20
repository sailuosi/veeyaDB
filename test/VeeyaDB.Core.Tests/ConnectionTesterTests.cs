using VeeyaDB.Basis;
using VeeyaDB.Core;

namespace VeeyaDB.Core.Tests;

public class ConnectionTesterTests
{
    [Fact]
    public async Task Sqlite_temp_file_connects()
    {
        var path = Path.Combine(Path.GetTempPath(), "veeya-test-" + Guid.NewGuid().ToString("N") + ".db");
        await File.WriteAllBytesAsync(path, []);
        try
        {
            var result = await ConnectionTester.TryAsync(new ConnectionProfile
            {
                Kind = DatabaseKind.Sqlite,
                Name = "test",
                FilePath = path
            }, CancellationToken.None);

            Assert.True(result.Succeeded, result.Message);
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch
            {
                // 临时文件清理失败可忽略。
            }
        }
    }

    [Fact]
    public async Task Rejects_sqlite_without_path()
    {
        var result = await ConnectionTester.TryAsync(new ConnectionProfile
        {
            Kind = DatabaseKind.Sqlite
        }, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("路径", result.Message);
    }
}
