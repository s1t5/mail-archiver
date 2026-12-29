using MailArchiver.Models;
using MailArchiver.Services;
using MailArchiver.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace MailArchiver.Tests.Services.Smtp;

[Collection(TestDbFixture.CollectionName)]
public class SmtpDeliveryCleanupTests
{
    private readonly TestDbFixture _fixture;

    public SmtpDeliveryCleanupTests(TestDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CleanupSmtpDeliveriesAsync_DeletesOldRowsAndKeepsRecent()
    {
        var marker = Guid.NewGuid().ToString("N");
        await using var db = _fixture.CreateContext();
        var old = new SmtpDelivery
        {
            ReceivedAt = DateTime.UtcNow.AddDays(-60),
            EnvelopeFrom = $"sender@{marker}.test.local",
            EnvelopeTo = $"old@{marker}.test.local",
            Result = SmtpDeliveryResult.Unmapped
        };
        var young = new SmtpDelivery
        {
            ReceivedAt = DateTime.UtcNow.AddDays(-1),
            EnvelopeFrom = $"sender@{marker}.test.local",
            EnvelopeTo = $"young@{marker}.test.local",
            Result = SmtpDeliveryResult.Unmapped
        };
        db.SmtpDeliveries.AddRange(old, young);
        await db.SaveChangesAsync();
        var oldId = old.Id;
        var youngId = young.Id;

        var services = new ServiceCollection();
        services.AddSingleton(db);
        services.AddSingleton<IOptions<SmtpIngestOptions>>(
            Options.Create(new SmtpIngestOptions { DeliveryLogRetentionDays = 30 }));
        using var provider = services.BuildServiceProvider();
        var maintenance = new DatabaseMaintenanceService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<DatabaseMaintenanceService>.Instance,
            new ConfigurationBuilder().Build());

        try
        {
            await maintenance.CleanupSmtpDeliveriesAsync(provider);

            await using var verify = _fixture.CreateContext();
            Assert.False(await verify.SmtpDeliveries.AnyAsync(d => d.Id == oldId));
            Assert.True(await verify.SmtpDeliveries.AnyAsync(d => d.Id == youngId));
        }
        finally
        {
            await using var cleanup = _fixture.CreateContext();
            await cleanup.SmtpDeliveries.Where(d => d.Id == youngId).ExecuteDeleteAsync();
        }
    }
}
