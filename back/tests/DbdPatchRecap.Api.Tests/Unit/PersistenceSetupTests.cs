using DbdPatchRecap.Infrastructure.Persistence;
using Npgsql;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class PersistenceSetupTests
{
    [Theory]
    [InlineData("Host=db;Database=dbd_recap", GssEncryptionMode.Disable)]
    [InlineData("Host=db;Database=dbd_recap;GSS Encryption Mode=Prefer", GssEncryptionMode.Disable)]
    [InlineData("Host=db;Database=dbd_recap;GSS Encryption Mode=Require", GssEncryptionMode.Require)]
    public void Gss_encryption_is_disabled_unless_required(string connectionString, GssEncryptionMode expected) =>
        Assert.Equal(expected, new NpgsqlConnectionStringBuilder(PersistenceSetup.Normalize(connectionString)).GssEncryptionMode);

    [Fact]
    public void Normalization_keeps_the_other_settings()
    {
        var normalized = new NpgsqlConnectionStringBuilder(
            PersistenceSetup.Normalize("Host=db;Port=5433;Database=dbd_recap;Username=dbd_recap_api"));

        Assert.Equal(("db", 5433, "dbd_recap", "dbd_recap_api"),
            (normalized.Host, normalized.Port, normalized.Database, normalized.Username));
    }
}
