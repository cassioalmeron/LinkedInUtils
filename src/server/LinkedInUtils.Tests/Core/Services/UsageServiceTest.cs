using LinkedInUtils.Core;
using LinkedInUtils.Core.Dtos;
using LinkedInUtils.Core.Models;
using LinkedInUtils.Core.Services;
using LinkedInUtils.Tests.Mocks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LinkedInUtils.Tests.Core.Services;

[TestClass]
public class UsageServiceTest
{
    [TestMethod]
    public async Task UsageServiceTest_Totals_count_calls_and_failures_and_sum_tokens_and_cost_treating_nulls_as_zero()
    {
        await using var context = new SeedableDbContext();
        await context.SeedAsync(
            NewRow(inputTokens: 1000, outputTokens: 200, cost: 0.0008m),
            NewRow(inputTokens: 500, outputTokens: 100, cost: null),
            NewRow(inputTokens: null, outputTokens: null, cost: null, succeeded: false, error: "Invalid API key"));
        var service = new UsageService(context);

        var usage = await service.GetUsageAsync(30);

        Assert.AreEqual(3, usage.Totals.Calls);
        Assert.AreEqual(1, usage.Totals.Failed);
        Assert.AreEqual(1500, usage.Totals.InputTokens);
        Assert.AreEqual(300, usage.Totals.OutputTokens);
        Assert.AreEqual(0.0008m, usage.Totals.Cost);
    }

    [TestMethod]
    public async Task UsageServiceTest_An_empty_period_returns_zero_totals_and_no_recent_calls()
    {
        await using var context = new SeedableDbContext();
        var service = new UsageService(context);

        var usage = await service.GetUsageAsync(30);

        Assert.AreEqual(new UsageTotalsDto(0, 0, 0, 0, 0m), usage.Totals);
        Assert.IsEmpty(usage.Recent);
    }

    [TestMethod]
    public async Task UsageServiceTest_Rows_older_than_the_period_are_left_out_of_totals_and_recent()
    {
        await using var context = new SeedableDbContext();
        await context.SeedAsync(
            NewRow(inputTokens: 100, outputTokens: 10, cost: 0.1m, createdAt: DateTime.UtcNow.AddDays(-2)),
            NewRow(inputTokens: 50, outputTokens: 5, cost: 0.2m, createdAt: DateTime.UtcNow.AddHours(-1)));
        var service = new UsageService(context);

        var usage = await service.GetUsageAsync(1);

        Assert.AreEqual(1, usage.Totals.Calls);
        Assert.AreEqual(50, usage.Totals.InputTokens);
        Assert.AreEqual(0.2m, usage.Totals.Cost);
        Assert.HasCount(1, usage.Recent);
        Assert.AreEqual(usage.To.AddDays(-1), usage.From);
    }

    [TestMethod]
    public async Task UsageServiceTest_Recent_holds_only_the_50_newest_calls_while_totals_cover_all_of_them()
    {
        await using var context = new SeedableDbContext();
        var rows = Enumerable.Range(1, 60)
            .Select(i => NewRow(createdAt: DateTime.UtcNow.AddMinutes(-i)))
            .ToArray();
        await context.SeedAsync(rows);
        var service = new UsageService(context);

        var usage = await service.GetUsageAsync(30);

        Assert.HasCount(50, usage.Recent);
        Assert.AreEqual(60, usage.Totals.Calls);
    }

    [TestMethod]
    public async Task UsageServiceTest_Recent_is_ordered_newest_first()
    {
        await using var context = new SeedableDbContext();
        await context.SeedAsync(
            NewRow(model: "oldest", createdAt: DateTime.UtcNow.AddHours(-3)),
            NewRow(model: "newest", createdAt: DateTime.UtcNow.AddHours(-1)),
            NewRow(model: "middle", createdAt: DateTime.UtcNow.AddHours(-2)));
        var service = new UsageService(context);

        var usage = await service.GetUsageAsync(30);

        CollectionAssert.AreEqual(
            new[] { "newest", "middle", "oldest" },
            usage.Recent.Select(c => c.Model).ToArray());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-5)]
    [DataRow(366)]
    public async Task UsageServiceTest_Days_outside_1_to_365_throw_a_LinkedInUtilsException(int days)
    {
        await using var context = new SeedableDbContext();
        var service = new UsageService(context);

        var exception = await Assert.ThrowsExactlyAsync<LinkedInUtilsException>(() => service.GetUsageAsync(days));

        StringAssert.Contains(exception.Message, "between 1 and 365");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(365)]
    public async Task UsageServiceTest_The_boundary_values_1_and_365_are_accepted(int days)
    {
        await using var context = new SeedableDbContext();
        var service = new UsageService(context);

        var usage = await service.GetUsageAsync(days);

        Assert.AreEqual(0, usage.Totals.Calls);
    }

    [TestMethod]
    public void UsageServiceTest_List_items_carry_no_text_observations_or_comment()
    {
        var properties = typeof(CommentGenerationDto).GetProperties().Select(p => p.Name).ToArray();

        CollectionAssert.DoesNotContain(properties, "Text");
        CollectionAssert.DoesNotContain(properties, "Observations");
        CollectionAssert.DoesNotContain(properties, "Comment");
    }

    [TestMethod]
    public async Task UsageServiceTest_Detail_returns_the_input_and_the_output_of_the_call()
    {
        await using var context = new SeedableDbContext();
        var row = NewRow(inputTokens: 10, outputTokens: 2, cost: 0.5m, tone: "Friendly");
        row.Text = "The post";
        row.Observations = "Mention my book";
        row.Comment = "Nice post!";
        await context.SeedAsync(row);
        var service = new UsageService(context);

        var detail = await service.GetByIdAsync(row.Id);

        Assert.IsNotNull(detail);
        Assert.AreEqual(row.Id, detail.Id);
        Assert.AreEqual("Friendly", detail.Tone);
        Assert.AreEqual("The post", detail.Text);
        Assert.AreEqual("Mention my book", detail.Observations);
        Assert.AreEqual("Nice post!", detail.Comment);
        Assert.AreEqual(10, detail.InputTokens);
        Assert.AreEqual(0.5m, detail.Cost);
    }

    [TestMethod]
    public async Task UsageServiceTest_Detail_of_a_missing_id_is_null()
    {
        await using var context = new SeedableDbContext();
        var service = new UsageService(context);

        var detail = await service.GetByIdAsync(999);

        Assert.IsNull(detail);
    }

    private static CommentGeneration NewRow(
        string model = "gpt-3.5-turbo",
        string? tone = null,
        int? inputTokens = 10,
        int? outputTokens = 1,
        decimal? cost = 0.01m,
        bool succeeded = true,
        string? error = null,
        DateTime? createdAt = null) =>
        new()
        {
            Model = model,
            Tone = tone,
            Text = "Post",
            Comment = succeeded ? "Comment" : null,
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            Cost = cost,
            DurationMs = 100,
            Succeeded = succeeded,
            ErrorMessage = error,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };

    // The DbContext stamps CreatedAt on insert, so rows from the past are written through an
    // interceptor that restores the CreatedAt each seeded row was built with.
    private sealed class SeedableDbContext : TestDbContext
    {
        private readonly RestoreCreatedAtInterceptor _interceptor = new();

        public async Task SeedAsync(params CommentGeneration[] rows)
        {
            foreach (var row in rows)
                _interceptor.Requested[row] = row.CreatedAt;

            CommentGenerations.AddRange(rows);
            await SaveChangesAsync();
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.AddInterceptors(_interceptor);
        }
    }

    private sealed class RestoreCreatedAtInterceptor : SaveChangesInterceptor
    {
        public Dictionary<CommentGeneration, DateTime> Requested { get; } = new(ReferenceEqualityComparer.Instance);

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            foreach (var entry in eventData.Context!.ChangeTracker.Entries<CommentGeneration>())
                if (entry.State == EntityState.Added && Requested.TryGetValue(entry.Entity, out var createdAt))
                    entry.Entity.CreatedAt = createdAt;

            return ValueTask.FromResult(result);
        }
    }
}
