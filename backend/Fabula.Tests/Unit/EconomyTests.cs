using Fabula.Api.Data;
using Fabula.Api.Economy;
using Fabula.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fabula.Tests.Unit;

public class EconomyTests
{
    private static readonly EconomySettings Settings = new(
        10, 30, 50, 150,
        new Dictionary<CefrLevel, int> { [CefrLevel.A1] = 10, [CefrLevel.A2] = 12, [CefrLevel.B1] = 15, [CefrLevel.B2] = 18, [CefrLevel.C] = 20 },
        5,
        new Dictionary<int, int> { [3] = 10, [7] = 30, [14] = 40, [30] = 150, [100] = 500 },
        20, 50, "Europe/Kyiv",
        40, 5, 3, 15, 5, 70, 1, 50, 7, 4);

    private static (WalletService Wallet, FabulaDbContext Db) CreateWallet()
    {
        var options = new DbContextOptionsBuilder<FabulaDbContext>().UseNpgsql("Host=unused").Options;
        var db = new FabulaDbContext(options);
        return (new WalletService(db, Settings), db);
    }

    private static User NewUser(int balance = 0) => new()
    {
        Email = "user@test.local",
        Username = "user",
        PasswordHash = "hash",
        DisplayName = "User",
        CrystalBalance = balance
    };

    [Theory]
    [InlineData(0, true)]
    [InlineData(5, false)]
    [InlineData(10, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void ChoicePrice_IsFreeOrWithinLimits(int price, bool valid)
    {
        Assert.Equal(valid, Settings.IsValidChoicePrice(price));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(49, false)]
    [InlineData(150, true)]
    [InlineData(151, false)]
    public void StoryPrice_IsFreeOrWithinLimits(int price, bool valid)
    {
        Assert.Equal(valid, Settings.IsValidStoryPrice(price));
    }

    [Fact]
    public void TrySpend_WithoutEnoughCrystals_ChangesNothing()
    {
        var (wallet, db) = CreateWallet();
        var user = NewUser(balance: 15);

        Assert.False(wallet.TrySpend(user, 20, TransactionReason.PaidChoice));
        Assert.Equal(15, user.CrystalBalance);
        Assert.Empty(db.ChangeTracker.Entries<Transaction>());
    }

    [Fact]
    public void TrySpend_WritesTransactionRow()
    {
        var (wallet, db) = CreateWallet();
        var user = NewUser(balance: 25);

        Assert.True(wallet.TrySpend(user, 20, TransactionReason.PaidChoice));
        Assert.Equal(5, user.CrystalBalance);
        var transaction = Assert.Single(db.ChangeTracker.Entries<Transaction>()).Entity;
        Assert.Equal(-20, transaction.Amount);
        Assert.Equal(TransactionReason.PaidChoice, transaction.Reason);
    }

    [Fact]
    public void Refresh_NextDay_KeepsStreak()
    {
        var today = new DateOnly(2026, 11, 28);
        var streak = new Streak { CurrentDays = 4, LastActiveDate = today.AddDays(-1) };

        WalletService.Refresh(streak, today);

        Assert.Equal(4, streak.CurrentDays);
        Assert.Equal(0, streak.RescuableDays);
    }

    [Fact]
    public void Refresh_OneMissedDay_ResetsButAllowsRescueToday()
    {
        var today = new DateOnly(2026, 11, 28);
        var streak = new Streak { CurrentDays = 6, LastActiveDate = today.AddDays(-2) };

        WalletService.Refresh(streak, today);

        Assert.Equal(0, streak.CurrentDays);
        Assert.Equal(6, streak.RescuableDays);
        Assert.Equal(today, streak.RescuableUntil);
    }

    [Fact]
    public void Refresh_TwoMissedDays_ResetsWithoutRescue()
    {
        var today = new DateOnly(2026, 11, 28);
        var streak = new Streak { CurrentDays = 6, LastActiveDate = today.AddDays(-3) };

        WalletService.Refresh(streak, today);

        Assert.Equal(0, streak.CurrentDays);
        Assert.Equal(0, streak.RescuableDays);
    }

    [Fact]
    public void Refresh_RescueChanceExpiresNextDay()
    {
        var today = new DateOnly(2026, 11, 28);
        var streak = new Streak { RescuableDays = 6, RescuableUntil = today.AddDays(-1) };

        WalletService.Refresh(streak, today);

        Assert.Equal(0, streak.RescuableDays);
        Assert.Null(streak.RescuableUntil);
    }

    [Fact]
    public void RecordActivity_GivesDailyGoalOncePerDay()
    {
        var (wallet, _) = CreateWallet();
        var user = NewUser();
        var streak = new Streak();

        var first = wallet.RecordActivity(user, streak);
        var second = wallet.RecordActivity(user, streak);

        Assert.Equal([new Reward(TransactionReason.DailyGoal, 5)], first);
        Assert.Empty(second);
        Assert.Equal(1, streak.CurrentDays);
        Assert.Equal(5, user.CrystalBalance);
    }

    [Fact]
    public void RecordActivity_SeventhDay_AddsStreakBonus()
    {
        var (wallet, _) = CreateWallet();
        var user = NewUser();
        var streak = new Streak { CurrentDays = 6, LongestDays = 6, LastActiveDate = wallet.Today().AddDays(-1) };

        var rewards = wallet.RecordActivity(user, streak);

        Assert.Contains(new Reward(TransactionReason.StreakBonus, 30), rewards);
        Assert.Equal(7, streak.CurrentDays);
        Assert.Equal(7, streak.LongestDays);
        Assert.Equal(35, user.CrystalBalance);
    }

    [Fact]
    public void Rescue_RestoresStreakForPrice()
    {
        var (wallet, _) = CreateWallet();
        var user = NewUser(balance: 50);
        var today = wallet.Today();
        var streak = new Streak { CurrentDays = 0, RescuableDays = 6, RescuableUntil = today, LastActiveDate = today.AddDays(-2) };

        Assert.True(wallet.CanRescue(streak));
        var rewards = wallet.Rescue(user, streak);

        Assert.Equal(6, streak.CurrentDays);
        Assert.Equal(today.AddDays(-1), streak.LastActiveDate);
        Assert.Equal(30, user.CrystalBalance);
        Assert.Empty(rewards);
        Assert.False(wallet.CanRescue(streak));
    }
}
