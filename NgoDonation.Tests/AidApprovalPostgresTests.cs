using System.Data.Common;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Implementations;
using NgoDonation.Services.Interfaces;
using NgoDonation.Web.Controllers;
using NgoDonation.Web.Controllers.Api;
using Npgsql;

namespace NgoDonation.Tests;

public class AidApprovalPostgresTests
{
    internal const string ConnectionVariable = "NGO_APPROVAL_TEST_POSTGRES";

    [PostgresApprovalFact]
    public async Task ConcurrentMvcAndApiApprovals_DebitOnceAndAuditTheWinningAdmin()
    {
        var database = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable)!)
        {
            Database = $"ngo_approval_test_{Guid.NewGuid():N}",
            Pooling = false
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(database.ConnectionString).Options;
        await using var setup = new AppDbContext(options);
        await setup.Database.EnsureCreatedAsync();

        try
        {
            var role = new Role { RoleName = "SystemAdmin" };
            var admin = new User { FullName = "Approving Admin", Email = "winner@example.test", Role = role };
            var competitor = new User { FullName = "Other Admin", Email = "competitor@example.test", Role = role };
            var requester = new User
            {
                FullName = "Requesting Volunteer", Email = "requester@example.test",
                Role = new Role { RoleName = "Volunteer" }
            };
            var beneficiary = new Beneficiary { FullName = "Test Beneficiary", Phone = "5550100" };
            var aid = new AidDistribution
            {
                AidType = "Cash Aid", Quantity = 50, Date = DateTime.UtcNow,
                Beneficiary = beneficiary, User = requester
            };
            setup.AddRange(admin, competitor, aid, new InventoryItem { ItemName = "Cash", CurrentStock = 100 });
            await setup.SaveChangesAsync();

            var stockRead = new PauseBeforeStockRead();
            var competingOptions = new DbContextOptionsBuilder<AppDbContext>(options).AddInterceptors(stockRead).Options;
            await using var apiDb = new AppDbContext(competingOptions);
            await using var mvcDb = new AppDbContext(options);
            var sms = new Mock<ISmsService>();
            sms.Setup(service => service.SendAsync(It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);

            var apiController = new AidApiController(apiDb, sms.Object, new AidDistributionService(apiDb))
            {
                ControllerContext = ContextFor(competitor.UserId)
            };
            var mvcContext = ContextFor(admin.UserId);
            var tempData = new Mock<ITempDataProvider>();
            tempData.Setup(provider => provider.LoadTempData(mvcContext.HttpContext)).Returns(new Dictionary<string, object>());
            var mvcController = new AidController(mvcDb, sms.Object, Mock.Of<IEmailService>(), new AidDistributionService(mvcDb))
            {
                ControllerContext = mvcContext,
                TempData = new TempDataDictionary(mvcContext.HttpContext, tempData.Object)
            };

            // The API has read the pending request. Let MVC commit before the API reads the reduced stock.
            var competingApproval = apiController.ApproveAid(aid.AidId);
            try
            {
                await stockRead.Started.Task.WaitAsync(TimeSpan.FromSeconds(15));
                Assert.IsType<RedirectToActionResult>(await mvcController.Approve(aid.AidId));
                Assert.NotNull(mvcController.TempData["Success"]);
            }
            finally
            {
                stockRead.Resume.TrySetResult();
                await competingApproval.WaitAsync(TimeSpan.FromSeconds(15));
            }
            Assert.IsType<ConflictObjectResult>(await competingApproval);

            await using var verification = new AppDbContext(options);
            var savedAid = await verification.AidDistributions.SingleAsync();
            Assert.True(savedAid.IsApproved);
            Assert.Equal(requester.UserId, savedAid.UserId);
            Assert.Equal(50, (await verification.Inventory.SingleAsync()).CurrentStock);

            var expense = await verification.FinancialLedgers.SingleAsync();
            Assert.Equal(TransactionType.Expense, expense.TransactionType);
            Assert.Equal(50m, expense.Amount);
            Assert.Equal(admin.UserId, expense.UserId);

            var updates = await verification.AuditLogs.Where(log => log.Action == "UPDATE").ToListAsync();
            Assert.Equal(2, updates.Count);
            Assert.All(updates, log => Assert.Equal(admin.UserId, log.UserId));
            var audit = Assert.Single(updates, log => log.TableName == nameof(AidDistribution));
            using var before = JsonDocument.Parse(audit.OldValues!);
            using var after = JsonDocument.Parse(audit.NewValues!);
            Assert.False(before.RootElement.GetProperty(nameof(AidDistribution.IsApproved)).GetBoolean());
            Assert.True(after.RootElement.GetProperty(nameof(AidDistribution.IsApproved)).GetBoolean());
            Assert.Equal(aid.AidId, after.RootElement.GetProperty(nameof(AidDistribution.AidId)).GetInt32());
            sms.Verify(service => service.SendAsync(beneficiary.Phone, It.IsAny<string>()), Times.Once);
        }
        finally
        {
            await setup.Database.EnsureDeletedAsync();
        }
    }

    private static ControllerContext ContextFor(int userId) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("UserId", userId.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Role, "SystemAdmin")
            }, "Test"))
        }
    };

    private sealed class PauseBeforeStockRead : DbCommandInterceptor
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM \"Inventory\"", StringComparison.Ordinal) && Started.TrySetResult())
                await Resume.Task.WaitAsync(cancellationToken);

            return result;
        }
    }
}

public sealed class PostgresApprovalFactAttribute : FactAttribute
{
    public PostgresApprovalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(AidApprovalPostgresTests.ConnectionVariable)))
            Skip = $"Set {AidApprovalPostgresTests.ConnectionVariable} to run the PostgreSQL approval test.";
    }
}
