global using SFMS.Application;
global using static SFMS.Application.Rules;
global using Xunit;

namespace SFMS.Tests;

public class RulesTests
{
    [Theory]
    [InlineData(0, 0, "Paid")]
    [InlineData(1500, 0, "Unpaid")]
    [InlineData(1500, 1000, "Partially Paid")]
    [InlineData(1500, 1500, "Paid")]
    public void InvoiceState(int net, int paid, string status)
    {
        Assert.Equal(status, Status(net, paid));
        Assert.Equal(status, Display(status, Today));
        Assert.Equal(status == "Paid" ? status : "Overdue", Display(status, Today.AddDays(-1)));
    }

    [Theory]
    [InlineData("Percentage", 10, 100, 10)]
    [InlineData("Percentage", 100, 250, 250)]
    [InlineData("Fixed", 100, 350, 100)]
    public void Discounts(string type, int value, int balance, int amount) =>
        Assert.Equal(amount, DiscountAmount(type, value, balance));

    [Fact]
    public void RoundCents() => Assert.Equal(0.01m, DiscountAmount("Percentage", 50, 0.01m));

    [Theory]
    [InlineData("Percentage", 101)]
    [InlineData("Fixed", 11)]
    [InlineData("Fixed", 0)]
    [InlineData("Fixed", -1)]
    [InlineData("Other", 1)]
    public void RejectInvalidDiscount(string type, int value) =>
        Assert.Throws<Fault>(() => DiscountAmount(type, value, 10));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.222)]
    [InlineData(11)]
    public void RejectInvalidPayment(double amount) =>
        Assert.Throws<Fault>(() => Money((decimal)amount, 10));

    [Theory]
    [InlineData("12345678")]
    [InlineData("abcdefgh")]
    [InlineData("short1")]
    public void WeakPassword(string value) =>
        Assert.Throws<Fault>(() => Accounts.CheckPassword(value));

    [Fact]
    public void ReasonRequired() => Assert.Throws<Fault>(() => Text("   "));

    [Fact]
    public void NormalizedReference() =>
        Assert.Equal("AB123", Text(" ab123 ", 100).ToUpperInvariant());
}
