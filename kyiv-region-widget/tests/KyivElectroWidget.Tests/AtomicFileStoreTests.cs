using System.Text.Json;
using KyivElectroWidget.Core.Services;
using Xunit;

namespace KyivElectroWidget.Tests;

public sealed class AtomicFileStoreTests
{
    private sealed record SampleConfig(string ActiveRegion, string Queue);

    [Fact]
    public void ReadWithBackupFallback_RecoversAndSelfHeals_WhenPrimaryCorruptedByPowerLoss()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"electrowidget-atomic-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string targetPath = Path.Combine(tempDir, "settings.json");

        try
        {
            // First valid write + second valid write (creates .bak with v1 and primary with v2)
            AtomicFileStore.WriteAllTextAtomic(targetPath, JsonSerializer.Serialize(new SampleConfig("kyiv", "5.1")));
            AtomicFileStore.WriteAllTextAtomic(targetPath, JsonSerializer.Serialize(new SampleConfig("lviv", "2.2")));
            Assert.True(File.Exists($"{targetPath}.bak"));

            // Simulate sudden PC blackout truncating primary file with NUL bytes
            File.WriteAllBytes(targetPath, new byte[64]);

            var recovered = AtomicFileStore.ReadWithBackupFallback(
                targetPath,
                raw => JsonSerializer.Deserialize<SampleConfig>(raw));

            Assert.NotNull(recovered);
            Assert.Equal("kyiv", recovered!.ActiveRegion);
            Assert.Equal("5.1", recovered.Queue);

            // Verify primary file was self-healed from backup
            string healedText = File.ReadAllText(targetPath);
            Assert.Contains("5.1", healedText);
        }
        finally
        {
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup contention
            }
        }
    }
}
